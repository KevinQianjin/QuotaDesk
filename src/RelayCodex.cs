using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace QuotaDesk
{
    internal sealed class RelayThread
    {
        public string Id, Directory, Title, History, Status, Marker;
        public bool Terminal, Exhausted;
        public long UpdatedSeconds;
        internal string Messages, Goal;
        internal CodexFileSuggestions Suggestions;
        public override string ToString() { return Title+" · "+Directory; }
    }

    internal sealed class RelayThreadPage
    {
        internal List<RelayThread> Threads;
        internal string Next;
    }

    // Discovery is read-only. Starting a task-card turn requires an explicitly prepared handoff.
    internal sealed partial class RelayCodex : IDisposable
    {
        private readonly Process process;
        private readonly CancellationTokenSource deadline;
        private CancellationToken caller;
        private readonly StreamWriter writer;
        private readonly CancellationTokenRegistration registration;
        private int sequence;
        internal RelayCodex(string executable,string profile,CancellationToken cancel,Action<string> diagnostic=null,TimeSpan? idleTimeout=null)
        {
            if (string.IsNullOrEmpty(executable)) throw new IOException("未找到官方 codex.exe。可在 Codex 額度卡的「同步設定」指定 CLI，再回來選對話。");
            var start=new ProcessStartInfo(executable,"app-server") { UseShellExecute=false, CreateNoWindow=true,
                RedirectStandardInput=true, RedirectStandardOutput=true, RedirectStandardError=true, StandardOutputEncoding=Encoding.UTF8 };
            if (!string.IsNullOrWhiteSpace(profile)) start.EnvironmentVariables["CODEX_HOME"]=profile;
            turnIdle=idleTimeout??TimeSpan.FromMinutes(15);executablePath=executable;profilePath=profile;process=Process.Start(start);
            caller=cancel;deadline=CancellationTokenSource.CreateLinkedTokenSource(cancel); deadline.CancelAfter(45000);
            registration=deadline.Token.Register(()=>{
                try { if (!process.HasExited) process.Kill(); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
            });
            try
            {
                process.ErrorDataReceived+=(s,e)=>{if(e.Data!=null){RememberDiagnostic(e.Data);if(diagnostic!=null)diagnostic(e.Data);}}; process.BeginErrorReadLine();
                writer=CodexAccountUsage.ProtocolWriter(process);
                Call("initialize",new { clientInfo=new { name="quotadesk",title="QuotaDesk",version=Program.Build.ToString(3) },capabilities=new {} });
                writer.WriteLine("{\"method\":\"initialized\"}");
            }
            catch { Dispose(); throw; }
        }
        private object Call(string method,object args,Action<object> notification=null,int maxChars=RelayJson.MaxBytes)
        {
            int id=++sequence;
            writer.WriteLine(RelayJson.Encode(new { id,method,@params=args }));
            for (;;)
            {
                CheckDeadline(method);
                bool oversized;string line=ReadFrame(out oversized,maxChars);
                CheckDeadline(method);
                if(line==null)throw new IOException("Codex CLI 已中斷連線。請先核對原對話，再決定是否重送。\n"+method+" · CLI 未回傳結果。");
                if(oversized && method=="turn/start" && MethodPrefix(line).StartsWith("item/",StringComparison.Ordinal))continue;
                if(oversized)throw new IOException("Codex 回報的資料超過單筆讀取上限。\n"+method+" · 可在「更多 → 接手設定」改用新對話。");
                var codec=RelayJson.Codec();codec.MaxJsonLength=maxChars;var obj=codec.Deserialize<object>(line);
                if(RelayJson.Str(obj,"method").Length>0)
                {
                    if(RelayJson.Get(obj,"id")!=null)Decline(obj);
                    else if(notification!=null)notification(obj);
                    continue;
                }
                if (RelayJson.Count(obj,"id")!=id) continue;
                var error=RelayJson.Get(obj,"error");
                if(error!=null)throw new InvalidDataException("Codex 無法完成 "+method+"。\n"+RelayJson.Short(RelayFiles.Scrub(RelayJson.Str(error,"message")),560));
                return RelayJson.Get(obj,"result");
            }
        }
        private void CheckDeadline(string method)
        {
            caller.ThrowIfCancellationRequested();
            if(deadline.IsCancellationRequested)throw new TimeoutException("等待 Codex CLI 回覆逾時。請先核對原對話，再決定是否重送。\n"+method);
        }
        private static RelayThread ThreadItem(object thread)
        {
            string name=RelayJson.Str(thread,"name");
            return new RelayThread { Id=RelayJson.Str(thread,"id"), Directory=RelayJson.Str(thread,"cwd"),
                UpdatedSeconds=RelayJson.Count(thread,"updatedAt",0), Title=RelayJson.Short(name.Length==0?RelayJson.Str(thread,"preview"):name,100),
                Status=RelayJson.Str(RelayJson.Get(thread,"status"),"type") };
        }
        internal List<RelayThread> Find(string root,bool autoBind=false)
        {
            object reply;
            try { reply=Call("thread/list",new { cwd=root,limit=60,currentAccountOnly=true,sourceKinds=new[]{"cli","vscode","appServer","exec"} }); }
            catch (InvalidDataException) { if(autoBind) throw new IOException("請在進度頁選定目前帳戶的 Codex 對話。"); reply=Call("thread/list",new { cwd=root,limit=60 }); }
            return RelayJson.List(reply,"data").Select(ThreadItem).Where(t=>SameDir(t.Directory,root)).ToList();
        }
        internal RelayThreadPage Browse(string cursor,string search)
        {
            var reply=Call("thread/list",new {currentAccountOnly=true,sortKey="updated_at",sortDirection="desc",limit=40,cursor=cursor,
                searchTerm=string.IsNullOrWhiteSpace(search)?null:search.Trim(),sourceKinds=new[]{"cli","vscode","appServer","exec"}});
            return new RelayThreadPage {Threads=RelayJson.List(reply,"data").Select(ThreadItem).Where(t=>!string.IsNullOrWhiteSpace(t.Directory)).ToList(),Next=RelayJson.Str(reply,"nextCursor")};
        }
        internal static bool SameDir(string a,string b)
        {
            return !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b) &&
                string.Equals(Path.GetFullPath(a).TrimEnd('\\','/'),Path.GetFullPath(b).TrimEnd('\\','/'),StringComparison.OrdinalIgnoreCase);
        }
        internal static string ThreadId(string input)
        {
            Guid id; string value=(input??"").Trim();
            if (value.StartsWith("codex://threads/",StringComparison.OrdinalIgnoreCase)) value=value.Substring(16);
            if (!Guid.TryParse(value,out id)) throw new IOException("請貼上本機 Codex 對話連結或識別碼。");
            return id.ToString();
        }
        internal RelayThread Read(string id,bool discover=false,bool statusOnly=false)
        {
            id=ThreadId(id);
            var meta=Call("thread/read",new { threadId=id });
            var thread=RelayJson.Get(meta,"thread"); var t=ThreadItem(thread);
            if(t.Id!=id)throw new IOException("Codex 回報的對話識別碼不一致。");
            if(discover)t.Suggestions=new CodexFileSuggestions(t.Directory);
            object reply;
            try { reply=TurnPage(id,null,statusOnly); }
            catch (InvalidDataException)
            {
                var whole=RelayJson.Get(Call("thread/read",new { threadId=id,includeTurns=true }),"thread");
                if(RelayJson.Str(whole,"id")!=id || !SameDir(RelayJson.Str(whole,"cwd"),t.Directory))throw new IOException("對話的工作目錄已變更。");
                var turns=RelayJson.List(whole,"turns");
                if(discover)foreach(var turn in turns.Reverse()) t.Suggestions.Include(turn,deadline.Token);
                return ReadTurns(t,turns);
            }
            ReadTurns(t,RelayJson.List(reply,"data").Reverse().ToArray());
            if(!discover)return t;
            var cursors=new HashSet<string>();
            while(true)
            {
                foreach(var turn in RelayJson.List(reply,"data")) t.Suggestions.Include(turn,deadline.Token);
                string next=RelayJson.Str(reply,"nextCursor");
                if(next.Length==0)break;
                if(t.Suggestions.Turns>=1000 || t.Suggestions.Limited){t.Suggestions.Limited=true;break;}
                if(!cursors.Add(next)){t.Suggestions.Limited=true;break;}
                deadline.CancelAfter(45000);
                reply=TurnPage(id,next);
            }
            return t;
        }
        private object TurnPage(string id,string cursor,bool statusOnly=false)
        {
            return Call("thread/turns/list",new {threadId=id,limit=statusOnly?1:5,cursor=cursor,sortDirection="desc",itemsView=statusOnly?"notLoaded":"full"});
        }
        internal static RelayThread ReadTurns(RelayThread t,object[] turns)
        {
            var history=new StringBuilder();var messages=new StringBuilder();
            foreach (var turn in turns.Skip(Math.Max(0,turns.Length-5)))
            {
                foreach (var item in RelayJson.List(turn,"items"))
                {
                    string type=RelayJson.Str(item,"type"), text="";
                    if (type=="agentMessage") text=RelayJson.Str(item,"text");
                    else if (type=="userMessage") text=string.Join("\n",RelayJson.List(item,"content").Where(c=>RelayJson.Str(c,"type")=="text").Select(c=>RelayJson.Str(c,"text")));
                    else if (type=="commandExecution") text=RelayJson.Str(item,"command")+" · exit "+Convert.ToString(RelayJson.Get(item,"exitCode"))+"\n"+RelayJson.Str(item,"aggregatedOutput");
                    else if (type=="fileChange") text=string.Join("\n",RelayJson.List(item,"changes").Select(c=>RelayJson.Str(c,"path")));
                    if (text.Length>0)
                    {
                        var excerpt=type+" · "+RelayJson.Short(text,2400);
                        history.AppendLine(excerpt);
                        if(type=="userMessage" || type=="agentMessage")messages.AppendLine(excerpt);
                        if(type=="userMessage")t.Goal=RelayFiles.Scrub(RelayJson.Short(text.Trim(),480));
                    }
                }
            }
            var last=turns.LastOrDefault();
            string state=RelayJson.Str(last,"status");
            t.Terminal=(state=="completed" || state=="failed" || state=="interrupted") && t.Status!="active";
            var info=RelayJson.Get(RelayJson.Get(last,"error"),"codexErrorInfo");
            t.Exhausted=t.Terminal && (string.Equals(info as string,"usageLimitExceeded",StringComparison.OrdinalIgnoreCase) ||
                RelayJson.Map(info).ContainsKey("usageLimitExceeded"));
            t.Marker=RelayJson.Str(last,"id")+"/"+state;
            string content=history.ToString();
            t.History=RelayFiles.Scrub(content.Substring(Math.Max(0,content.Length-18000)));
            content=messages.ToString();t.Messages=RelayFiles.Scrub(content.Substring(Math.Max(0,content.Length-18000)));
            return t;
        }
        public void Dispose()
        {
            try { if (writer!=null) writer.Dispose(); process.StandardInput.Close(); if (!process.WaitForExit(1500)) {process.Kill();process.WaitForExit(1000);} }
            catch (InvalidOperationException) {} catch (IOException) {} catch (System.ComponentModel.Win32Exception) {}
            finally { activeCancellation.Dispose(); registration.Dispose(); deadline.Dispose(); process.Dispose(); }
        }
    }
}
