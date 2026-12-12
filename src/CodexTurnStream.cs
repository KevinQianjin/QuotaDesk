using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace QuotaDesk
{
    internal sealed partial class RelayCodex
    {
        private readonly string executablePath,profilePath;
        private string lastDiagnostic="";
        private readonly object diagnosticLock=new object();
        private readonly TimeSpan turnIdle;
        private static readonly Regex EnvelopeMethod=new Regex(@"^\s*\{\s*(?:""jsonrpc""\s*:\s*""2.0""\s*,\s*)?""method""\s*:\s*""([^""]+)""",RegexOptions.CultureInvariant);

        private void RememberDiagnostic(string line)
        {
            if(string.IsNullOrWhiteSpace(line))return;
            // Keep the lifecycle diagnostic only. Some CLI debug streams include entire prompts.
            var text=RelayJson.Short(RelayFiles.Scrub(line),400);
            if(!Regex.IsMatch(text,@"\b(error|fatal|panic|denied|timed? out|disconnected)\b",RegexOptions.IgnoreCase) ||
                text.IndexOf('{')>=0 || text.IndexOf("prompt",StringComparison.OrdinalIgnoreCase)>=0)return;
            lock(diagnosticLock)lastDiagnostic=text;
        }

        private string ExitDetail()
        {
            string why="";
            try{if(process.WaitForExit(120))why="（結束代碼 "+process.ExitCode+"）";}catch(InvalidOperationException){}
            lock(diagnosticLock)return why+(lastDiagnostic.Length==0?"":"\nCLI 診斷："+lastDiagnostic);
        }

        // Read available bytes directly from the pipe. StreamReader.ReadLine has no length bound,
        // and a character-by-character loop stalls large tool output and long history lookups.
        private readonly byte[] chunk=new byte[8192];
        private int offset,available;
        private string ReadFrame(out bool oversized,int maxBytes=RelayJson.MaxBytes)
        {
            oversized=false;
            using(var frame=new MemoryStream()){
                while(true){
                    if(offset==available){
                        available=process.StandardOutput.BaseStream.Read(chunk,0,chunk.Length);offset=0;
                        if(available==0){
                            if(frame.Length==0 && !oversized)return null;
                            break;
                        }
                    }
                    int end=Array.IndexOf(chunk,(byte)10,offset,available-offset);
                    int count=(end<0?available:end)-offset;
                    if(frame.Length==0 && !oversized && end>=0 && count<=maxBytes){
                        int start=offset;offset=end+1;return FrameText(chunk,start,count);
                    }
                    if(!oversized){
                        int keep=Math.Min(count,maxBytes-(int)frame.Length);
                        frame.Write(chunk,offset,keep);
                        if(keep<count){oversized=true;frame.SetLength(Math.Min(512,frame.Length));}
                    }
                    offset=end<0?available:end+1;if(end>=0)break;
                }
                if(oversized)return Encoding.ASCII.GetString(frame.GetBuffer(),0,(int)frame.Length);
                return FrameText(frame.GetBuffer(),0,(int)frame.Length);
            }
        }
        private static string FrameText(byte[] bytes,int at,int count)
        {
            if(count>0 && bytes[at+count-1]==13)count--;
            if(count>=3 && bytes[at]==0xef && bytes[at+1]==0xbb && bytes[at+2]==0xbf){at+=3;count-=3;}
            try{return RelayJson.Utf8.GetString(bytes,at,count);}
            catch(DecoderFallbackException ex){throw new InvalidDataException("Codex CLI 回報了不完整的 UTF-8 文字。請核對本輪原回覆。",ex);}
        }

        private static string MethodPrefix(string line)
        {var match=EnvelopeMethod.Match(line??"");return match.Success?match.Groups[1].Value:"";}

        private sealed class TurnAnswer
        {
            private string final,legacy,id,phase;
            private StringBuilder delta;
            private bool silent;
            private readonly Stopwatch pace=new Stopwatch();
            internal string Text{get{return final??legacy;}}
            internal void Message(object item)
            {
                if(RelayJson.Str(item,"type")!="agentMessage")return;
                var data=RelayJson.Str(item,"text");var p=RelayJson.Str(item,"phase");
                if(string.IsNullOrWhiteSpace(data) || RelayJson.Str(item,"delivery")=="async")return;
                Set(p,data);
            }
            private void Set(string itemPhase,string value){
                if(string.IsNullOrWhiteSpace(value))return;
                if(itemPhase=="final_answer")final=value;else if(itemPhase.Length==0)legacy=value;
            }
            internal void Started(object item)
            {
                id=null;delta=null;
                if(RelayJson.Str(item,"type")!="agentMessage" || RelayJson.Str(item,"delivery")=="async")return;
                phase=RelayJson.Str(item,"phase");
                if(phase.Length!=0 && phase!="final_answer")return;
                id=RelayJson.Str(item,"id");delta=new StringBuilder();pace.Reset();silent=false;
            }
            internal void Delta(object p,Action<string> preview)
            {
                if(delta==null || RelayJson.Str(p,"itemId")!=id)return;
                string part=RelayJson.Str(p,"delta");
                if(delta.Length+part.Length>RelayJson.MaxBytes){delta=null;return;}
                delta.Append(part);
                if(preview==null || silent || part.Length==0 || pace.IsRunning && pace.ElapsedMilliseconds<65)return;
                int start=0;while(start<delta.Length && char.IsWhiteSpace(delta[start]))start++;
                if(start==delta.Length)return;
                // Structured document actions and edit patches are interpreted only after completion.
                if(delta[start]=='[' || delta[start]=='{'){
                    silent=true;preview(Loc.T("Codex 正在整理工作成果…"));return;
                }
                int from=Math.Max(start,delta.Length-880);
                if(from>start && char.IsLowSurrogate(delta[from]))from++;
                string line=RelayFiles.Scrub(delta.ToString(from,delta.Length-from));
                preview((from>start?"…":"")+line);pace.Restart();
            }
            internal void CommitDelta(object item)
            {
                if(delta!=null && RelayJson.Str(item,"type")=="agentMessage" && RelayJson.Str(item,"id")==id && RelayJson.Str(item,"text").Length==0)
                    Set(RelayJson.Str(item,"phase").Length==0?phase:RelayJson.Str(item,"phase"),delta.ToString());
                Message(item);if(RelayJson.Str(item,"id")==id){delta=null;id=null;}
            }
            internal void Missed(){delta=null;}
        }

        private static void CheckTurnStatus(object turn,string fallback)
        {
            var status=RelayJson.Str(turn,"status");var error=RelayJson.Get(turn,"error");var info=RelayJson.Get(error,"codexErrorInfo");
            if(object.Equals(info,"usageLimitExceeded") || RelayJson.Map(info).ContainsKey("usageLimitExceeded"))throw new CardQuotaEmpty(Services.Codex);
            if(status=="completed")return;
            var message=RelayJson.Short(RelayFiles.Scrub(RelayJson.Str(error,"message")),600);
            if(message.Length==0)message=fallback;
            string label=status=="failed"?"Codex 回報這一輪失敗":status=="interrupted"?"Codex 回報這一輪已中斷":"Codex 尚未回報完成";
            throw new IOException(label+"（"+status+"）。"+(string.IsNullOrWhiteSpace(message)?"":"\n"+message));
        }

        // This connection issues only read requests. Check both the directory and the accepted turn id,
        // even when another client has added newer turns to the same thread.
        internal CardNativeAnswer SavedAnswer(string threadId,string turnId,string folder)
        {
            var thread=RelayJson.Get(Call("thread/read",new {threadId}),"thread");
            if(RelayJson.Str(thread,"id")!=threadId || !SameDir(folder,RelayJson.Str(thread,"cwd")))throw new IOException("官方對話的識別碼或工作資料夾不相符。");
            string cursor=null;var cursors=new HashSet<string>();object turn=null;
            for(int page=0;page<8;page++){
                var result=Call("thread/turns/list",new {threadId,cursor,limit=24,sortDirection="desc",itemsView="notLoaded"});
                turn=RelayJson.List(result,"data").FirstOrDefault(t=>RelayJson.Str(t,"id")==turnId);
                if(turn!=null)break;
                cursor=RelayJson.Str(result,"nextCursor");if(cursor.Length==0 || !cursors.Add(cursor))break;
            }
            if(turn==null)throw new IOException("官方紀錄中尚未找到這一輪。");
            CheckTurnStatus(turn,"");string pageStart=cursor;cursor=null;cursors.Clear();string legacy=null;
            for(int page=0;page<32;page++){
                object result;
                try{result=Call("thread/items/list",new {threadId,turnId,cursor,limit=5,sortDirection="desc",deferOutput=new {}});}
                catch(InvalidDataException ex){
                    if(!Regex.IsMatch(ex.Message,@"not supported|unsupported|method not found|unknown (?:method|variant)|not implemented",RegexOptions.IgnoreCase))throw;
                    return SavedTurnBody(threadId,turnId,pageStart);
                }
                foreach(var entry in RelayJson.List(result,"data")){
                    if(RelayJson.Str(entry,"turnId")!=turnId)continue;
                    var item=RelayJson.Get(entry,"item");if(RelayJson.Str(item,"type")!="agentMessage" || RelayJson.Str(item,"delivery")=="async")continue;
                    string text=RelayJson.Str(item,"text"),phase=RelayJson.Str(item,"phase");if(string.IsNullOrWhiteSpace(text))continue;
                    if(phase=="final_answer")return new CardNativeAnswer{Session=threadId,Text=text};
                    if(phase.Length==0 && legacy==null)legacy=text;
                }
                cursor=RelayJson.Str(result,"nextCursor");if(cursor.Length==0 || !cursors.Add(cursor))break;
            }
            if(legacy!=null)return new CardNativeAnswer{Session=threadId,Text=legacy};
            throw new IOException("官方紀錄顯示本輪已結束，目前讀不到完整答覆。");
        }

        // Older official releases expose turn bodies but have no item-level paging.
        // Walk metadata from the known page before asking for the body of one turn only.
        private CardNativeAnswer SavedTurnBody(string threadId,string turnId,string cursor)
        {
            var seen=new HashSet<string>();
            for(int i=0;i<24;i++){
                var meta=Call("thread/turns/list",new {threadId,cursor,limit=1,sortDirection="desc",itemsView="notLoaded"});
                if(RelayJson.List(meta,"data").Any(t=>RelayJson.Str(t,"id")==turnId)){
                    var response=Call("thread/turns/list",new {threadId,cursor,limit=1,sortDirection="desc",itemsView="full"},null,16*1024*1024);
                    var turn=RelayJson.List(response,"data").FirstOrDefault(t=>RelayJson.Str(t,"id")==turnId);
                    if(turn==null)break;
                    CheckTurnStatus(turn,"");var answer=new TurnAnswer();
                    foreach(var item in RelayJson.List(turn,"items"))answer.Message(item);
                    if(answer.Text==null)throw new IOException("官方紀錄中沒有本輪的完整答覆。");
                    return new CardNativeAnswer{Session=threadId,Text=answer.Text};
                }
                cursor=RelayJson.Str(meta,"nextCursor");if(cursor.Length==0 || !seen.Add(cursor))break;
            }
            throw new IOException("原對話的輪次清單已變動。請再核對一次原回覆。");
        }

        private CardNativeAnswer Reconcile(CardPreview preview,string thread,string turn,string reason,Action<string> activity,CancellationToken cancel)
        {
            cancel.ThrowIfCancellationRequested();
            if(preview.Ephemeral)throw new IOException("臨時對話無法從官方歷史補讀。請先核對本機成果，再決定是否重試。"+reason);
            activity("正在從 Codex 原對話核對本輪結果。");
            try{
                using(var reader=new RelayCodex(executablePath,profilePath,cancel))
                    return reader.SavedAnswer(thread,turn,preview.Project.Root);
            }
            catch(CardQuotaEmpty){throw;}
            catch(Exception ex){
                cancel.ThrowIfCancellationRequested();
                if(!(ex is IOException || ex is InvalidDataException || ex is TimeoutException || ex is Win32Exception || ex is ArgumentException || ex is InvalidOperationException))throw;
                throw new IOException(reason+"\n核對結果："+RelayJson.Short(RelayFiles.Scrub(ex.Message),600)+"\nCodex 對話："+thread+"\n本輪："+turn,ex);
            }
        }

        private CardNativeAnswer AwaitAnswer(CardPreview preview,string thread,string turn,Queue<object> early,Action<string> activity,CancellationToken cancel)
        {
            var answer=new TurnAnswer();string error="";bool missedMessage=false;
            deadline.CancelAfter(turnIdle);
            while(true){
                cancel.ThrowIfCancellationRequested();
                object msg;
                if(early.Count>0)msg=early.Dequeue();
                else{
                    bool oversized;string line;
                    try{line=ReadFrame(out oversized);}catch(IOException ex){return Reconcile(preview,thread,turn,"Codex 回報連線中斷。"+RelayFiles.Scrub(ex.Message),activity,cancel);}
                    cancel.ThrowIfCancellationRequested();
                    if(deadline.IsCancellationRequested || line==null){
                        string reason=deadline.IsCancellationRequested?"Codex 已有 15 分鐘沒有回報本輪進度。":"Codex CLI 的回報連線已結束"+ExitDetail()+"。";
                        return Reconcile(preview,thread,turn,reason+(error.Length==0?"":"\n"+error),activity,cancel);
                    }
                    if(oversized){
                        answer.Missed();string method=MethodPrefix(line);
                        if(method=="item/completed" || method=="item/agentMessage/delta")missedMessage=true;
                        if(method.StartsWith("item/",StringComparison.Ordinal) || method.StartsWith("codex/event/",StringComparison.Ordinal))continue;
                        return Reconcile(preview,thread,turn,"本輪收到超過單筆讀取上限的 CLI 回報。",activity,cancel);
                    }
                    try{msg=RelayJson.Decode<object>(line);}
                    catch(ArgumentException){return Reconcile(preview,thread,turn,"Codex CLI 的回報不是完整的 JSON 訊息。",activity,cancel);}
                }
                if(RelayJson.Get(msg,"id")!=null){if(RelayJson.Str(msg,"method").Length>0)Decline(msg);continue;}
                var args=RelayJson.Get(msg,"params");string methodName=RelayJson.Str(msg,"method");
                if(RelayJson.Str(args,"threadId")!=thread)continue;
                var finished=RelayJson.Get(args,"turn");
                bool same=RelayJson.Str(args,"turnId")==turn || RelayJson.Str(finished,"id")==turn;
                if(!same)continue;
                deadline.CancelAfter(turnIdle);
                var item=RelayJson.Get(args,"item");
                if(methodName=="error"){error=RelayJson.Short(RelayFiles.Scrub(RelayJson.Str(RelayJson.Get(args,"error"),"message")),560);continue;}
                if(methodName=="item/started"){
                    answer.Started(item);string kind=RelayJson.Str(item,"type");
                    if(preview.LiveText!=null){
                        if(kind=="reasoning")preview.LiveText(Loc.T("Codex 正在思考…"));
                        else if(kind=="fileChange" || kind=="commandExecution")preview.LiveText(Loc.T("Codex 正在處理工作檔案…"));
                    }
                    if(preview.Activity!=null){
                        if(kind=="fileChange")preview.Activity("typing");else if(kind=="reasoning")preview.Activity("thinking");else if(kind=="agentMessage")preview.Activity("speaking");
                    }
                }else if(methodName=="item/agentMessage/delta")answer.Delta(args,preview.LiveText);
                else if(methodName=="item/completed"){
                    answer.CommitDelta(item);
                    if(RelayJson.Str(item,"type")=="agentMessage" && RelayJson.Str(item,"phase")=="final_answer" && RelayJson.Str(item,"text").Length>0)missedMessage=false;
                }
                else if(methodName=="turn/completed"){
                    CheckTurnStatus(finished,error);
                    foreach(var saved in RelayJson.List(finished,"items")){
                        answer.Message(saved);
                        if(RelayJson.Str(saved,"type")=="agentMessage" && RelayJson.Str(saved,"phase")=="final_answer" && RelayJson.Str(saved,"delivery")!="async" && RelayJson.Str(saved,"text").Length>0)missedMessage=false;
                    }
                    if(answer.Text!=null && !missedMessage)return new CardNativeAnswer{Session=thread,Text=answer.Text};
                    return Reconcile(preview,thread,turn,"Codex 已回報完成，連線中缺少最後答覆。",activity,cancel);
                }
            }
        }
    }
}
