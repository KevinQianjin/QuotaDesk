using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace QuotaDesk
{
    internal sealed class CardNativeAnswer
    {
        internal string Session,Text;
    }
    internal sealed class CardQuotaEmpty : IOException
    {
        internal CardQuotaEmpty(string service):base(service+" 已回報可用額度耗盡。"){}
    }
    internal sealed partial class RelayCodex
    {
        private void Decline(object request)
        {
            // No external tools, approvals or credentials are provided by QuotaDesk.
            writer.WriteLine(RelayJson.Encode(new {id=RelayJson.Get(request,"id"),error=new {code=-32601,message="This task card does not provide external tools or approvals."}}));
        }
        internal string OpenCardThread(CardPreview preview,out bool writable)
        {
            string session=preview.Session;
            var config=new Dictionary<string,object>{{"features.shell_tool",false},{"features.unified_exec",false},
                {"features.apps",false},{"features.browser_use",false},{"web_search","disabled"},{"mcp_servers",new Dictionary<string,object>()}};
            if(preview.WorkspaceWrite){config.Remove("features.shell_tool");config.Remove("features.unified_exec");}
            var start=new Dictionary<string,object>{{"cwd",preview.Project.Root},{"sandbox",preview.WorkspaceWrite?"workspace-write":"read-only"},{"approvalPolicy","never"},{"config",config}};
            bool resume=!string.IsNullOrEmpty(session);
            if(resume)
            {
                var old=Read(session,false,true);
                if(!SameDir(old.Directory,preview.Project.Root) || !old.Terminal)
                    throw new RelayRefused("原 Codex 對話仍在工作或目錄不符。可以等它停筆，或在任務卡選「改用新對話」。");
                start.Add("threadId",ThreadId(session));start.Add("excludeTurns",true);
            }
            if(preview.Request.Model!=null)start.Add("model",preview.Request.Model);
            var result=Call(resume?"thread/resume":"thread/start",start);
            var policy=RelayJson.Get(result,"sandbox");
            string effective=RelayJson.Str(policy,"type");
            writable=preview.WorkspaceWrite && effective=="workspaceWrite";
            if(preview.WorkspaceWrite && !writable && effective!="readOnly")
                throw new RelayRefused("無法確認 Codex 的工作區權限。請核對官方 CLI 設定。");
            var thread=RelayJson.Get(result,"thread");string actual=ThreadId(RelayJson.Str(thread,"id"));
            if((resume && !string.Equals(actual,session,StringComparison.OrdinalIgnoreCase)) || !SameDir(RelayJson.Str(thread,"cwd"),preview.Project.Root))
                throw new IOException("Codex 回報的對話或目錄與選取的不符。");
            return actual;
        }
        internal CardNativeAnswer CardTurn(CardPreview preview,Action<string> accepted,Action<string> activity,CancellationToken token)
        {
            bool writable;string actual=OpenCardThread(preview,out writable);
            bool documentMode=preview.WorkspaceWrite && !writable;
            if(documentMode)activity("Codex 系統沙箱為唯讀。文件將由 QuotaDesk 儲存。");
            string input=(documentMode?preview.LocalDocumentInstruction:preview.Instruction)+"\n\n"+preview.Body;
            deadline.CancelAfter(TimeSpan.FromMinutes(5));
            var early=new List<object>();int earlyBytes=0;
            var turnArgs=new Dictionary<string,object>{{"threadId",actual},{"input",new[]{new {type="text",text=input}}},
                {"approvalPolicy","never"},{"sandboxPolicy",new {type="readOnly",networkAccess=false}}};
            if(writable)turnArgs["sandboxPolicy"]=new {type="workspaceWrite",writableRoots=new[]{preview.Project.Root},networkAccess=false,excludeTmpdirEnvVar=true,excludeSlashTmp=true};
            if(preview.Request.Model!=null)turnArgs.Add("model",preview.Request.Model);
            if(preview.Request.Effort!=null)turnArgs.Add("effort",CardModels.CheckEffort(Services.Codex,preview.Request.Model,preview.Request.Effort));
            var result=Call("turn/start",turnArgs,e=>{
                    if((earlyBytes+=RelayJson.Encode(e).Length)>RelayJson.MaxBytes)throw new IOException("Codex 的事件超過讀取上限。");
                    early.Add(e);
                });
            string turn=RelayJson.Str(RelayJson.Get(result,"turn"),"id");
            if(turn.Length==0)throw new IOException("Codex 未確認本輪識別碼。");
            accepted(actual);activity("Codex 已接手，等待本輪回覆。");
            var queue=new Queue<object>(early);string answer="";
            while(true)
            {
                token.ThrowIfCancellationRequested();deadline.Token.ThrowIfCancellationRequested();
                object msg;
                if(queue.Count>0)msg=queue.Dequeue();
                else
                {
                    string line=process.StandardOutput.ReadLine();
                    if(line==null || line.Length>RelayJson.MaxBytes)throw new IOException("Codex 未確認完成，請核對原對話。");
                    msg=RelayJson.Decode<object>(line);
                }
                if(RelayJson.Get(msg,"id")!=null){Decline(msg);continue;}
                var args=RelayJson.Get(msg,"params");string method=RelayJson.Str(msg,"method");
                if(RelayJson.Str(args,"threadId")!=actual)continue;
                if(preview.Activity!=null && RelayJson.Str(args,"turnId")==turn && method=="item/started"){
                    string kind=RelayJson.Str(RelayJson.Get(args,"item"),"type");
                    if(kind=="fileChange")preview.Activity("typing");else if(kind=="reasoning")preview.Activity("thinking");else if(kind=="agentMessage")preview.Activity("speaking");
                }
                if(method=="item/completed" && RelayJson.Str(args,"turnId")==turn)
                {
                    var item=RelayJson.Get(args,"item");
                    if(RelayJson.Str(item,"type")=="agentMessage")
                    {
                        string text=RelayJson.Str(item,"text");
                        if(text.Length>RelayJson.MaxBytes)throw new IOException("Codex 回覆過長。");
                        if(text.Length>0)answer=text;
                    }
                }
                if(method!="turn/completed")continue;
                var finished=RelayJson.Get(args,"turn");
                if(RelayJson.Str(finished,"id")!=turn)continue;
                var error=RelayJson.Get(finished,"error");var info=RelayJson.Get(error,"codexErrorInfo");
                if(object.Equals(info,"usageLimitExceeded") || RelayJson.Map(info).ContainsKey("usageLimitExceeded"))throw new CardQuotaEmpty(Services.Codex);
                if(RelayJson.Str(finished,"status")!="completed" || string.IsNullOrWhiteSpace(answer))
                    throw new IOException("Codex 未完成這一輪。"+RelayJson.Short(RelayFiles.Scrub(RelayJson.Str(error,"message")),320));
                return new CardNativeAnswer{Session=actual,Text=answer};
            }
        }
    }

    internal static class TaskAntigravity
    {
        internal static string Find()
        {
            var dirs=new[]{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"agy","bin")}.Concat(
                (Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator).Where(Path.IsPathRooted));
            foreach(string dir in dirs)
            {
                try{string exe=Path.Combine(dir.Trim('"'),"agy.exe");if(File.Exists(exe))return exe;}
                catch(ArgumentException){}
            }
            throw new IOException("找不到官方 Antigravity CLI。請安裝並在 Windows 終端機用 agy 登入一次。");
        }
        // Quote values for the Windows executable directly. The prompt travels over stdin.
        private static string Quote(string value)
        {
            var text=new StringBuilder("\"");int slash=0;
            foreach(char ch in value)
            {
                if(ch=='\\'){slash++;continue;}
                text.Append('\\',ch=='"'?slash*2+1:slash).Append(ch);slash=0;
            }
            return text.Append('\\',slash*2).Append('"').ToString();
        }
        internal static CardNativeAnswer Run(string exe,CardPreview preview,Action<string> accepted,Action<string> activity,CancellationToken cancel)
        {
            var blocked=new List<string>{"command(*)","unsandboxed(*)","read_url(*)","execute_url(*)","mcp(*)"};
            if(!preview.WorkspaceWrite)blocked.AddRange(new[]{"read_file(*)","write_file(*)"});
            var settings=new {toolPermission=preview.WorkspaceWrite?"request-review":"strict",permissions=new {deny=blocked.ToArray()}};
            string args="--mode "+(preview.WorkspaceWrite?"accept-edits":"plan")+" --sandbox --disable-slash-commands --input-format stream-json --output-format stream-json --settings "+Quote(RelayJson.Encode(settings));
            if(preview.Request.Model!=null)args+=" --model "+Quote(CardModels.ModelId(preview.Request.Model));
            if(preview.Request.Effort!=null)args+=" --effort "+Quote(CardModels.CheckEffort(Services.Antigravity,preview.Request.Model,preview.Request.Effort));
            if(!string.IsNullOrEmpty(preview.Session))args+=" --conversation "+RelayCodex.ThreadId(preview.Session);
            var start=new ProcessStartInfo(exe,args){WorkingDirectory=preview.Project.Root,UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
            using(var proc=new Process{StartInfo=start})
            using(var timer=CancellationTokenSource.CreateLinkedTokenSource(cancel))
            {
                var error=new StringBuilder();
                proc.ErrorDataReceived+=(s,e)=>{if(e.Data!=null)lock(error){if(error.Length<3000)error.AppendLine(RelayJson.Short(e.Data,500));}};
                proc.Start();
                try
                {
                    proc.BeginErrorReadLine();timer.CancelAfter(TimeSpan.FromMinutes(5));
                    using(timer.Token.Register(()=>{try{if(!proc.HasExited)proc.Kill();}catch(InvalidOperationException){}catch(Win32Exception){}}))
                    {
                        using(var w=CodexAccountUsage.ProtocolWriter(proc))
                        {
                            w.WriteLine(RelayJson.Encode(new {@event="user",message=new {content=new[]{new {type="text",text=preview.Instruction+"\n\n"+preview.Body}}}}));
                        }
                        proc.StandardInput.Close();
                        string session=null;CardNativeAnswer reply=null;bool responding=false;long size=0;
                        string line;
                        while((line=proc.StandardOutput.ReadLine())!=null)
                        {
                            timer.Token.ThrowIfCancellationRequested();
                            if((size+=line.Length)>8L*1024*1024)throw new IOException("Antigravity 事件超過讀取上限。");
                            var evt=RelayJson.Decode<object>(line);string kind=RelayJson.Str(evt,"event");
                            if(kind=="init")
                            {
                                session=RelayCodex.ThreadId(RelayJson.Str(evt,"conversation_id"));
                                if(!string.IsNullOrEmpty(preview.Session) && !session.Equals(preview.Session,StringComparison.OrdinalIgnoreCase))
                                    throw new IOException("Antigravity 未能恢復選取的對話。");
                                accepted(session);activity("Antigravity 已開啟本輪對話。");
                            }
                            else if(kind=="step_update")
                            {
                                var step=RelayJson.Get(evt,"step_update");
                                string stepType=RelayJson.Str(step,"step_type");
                                if(preview.Activity!=null && (stepType=="write_file" || stepType=="replace_file_content" || stepType=="file_edit"))preview.Activity("typing");
                                if(!responding && stepType=="agent_response"){responding=true;activity("正在接收 Antigravity 回覆。");if(preview.Activity!=null)preview.Activity("speaking");}
                            }
                            else if(kind=="result")
                            {
                                var result=RelayJson.Get(evt,"result");
                                if(RelayJson.Str(result,"status")!="SUCCESS")
                                {
                                    string code=RelayJson.Str(result,"error_code");
                                    if(code=="QUOTA_EXHAUSTED")throw new CardQuotaEmpty(Services.Antigravity);
                                    throw new IOException("Antigravity 未完成本輪。\n"+RelayJson.Short(RelayFiles.Scrub(RelayJson.Str(result,"error")),360));
                                }
                                string actual=RelayCodex.ThreadId(RelayJson.Str(result,"conversation_id"));
                                if(session!=actual || reply!=null)throw new IOException("Antigravity 回覆對話不一致。");
                                reply=new CardNativeAnswer{Session=actual,Text=RelayJson.Str(result,"response")};
                            }
                        }
                        proc.WaitForExit();timer.Token.ThrowIfCancellationRequested();
                        if(proc.ExitCode!=0 || reply==null || string.IsNullOrWhiteSpace(reply.Text))
                        {
                            string detail;lock(error)detail=RelayJson.Short(RelayFiles.Scrub(error.ToString()),360);
                            throw new IOException("Antigravity CLI 已結束，本輪未收到完整回覆。\n"+detail);
                        }
                        return reply;
                    }
                }
                finally{try{if(!proc.HasExited){proc.Kill();proc.WaitForExit(1000);}}catch(InvalidOperationException){}catch(Win32Exception){}}
            }
        }
    }
}
