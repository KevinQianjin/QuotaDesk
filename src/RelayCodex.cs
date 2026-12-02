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
        public override string ToString() { return Title+" · "+Directory; }
    }

    // Only documented, read-only App Server calls are issued by this session.
    internal sealed class RelayCodex : IDisposable
    {
        private readonly Process process;
        private readonly CancellationTokenSource deadline;
        private readonly StreamWriter writer;
        private readonly CancellationTokenRegistration registration;
        private int sequence;
        internal RelayCodex(string executable,string profile,CancellationToken cancel,Action<string> diagnostic=null)
        {
            if (string.IsNullOrEmpty(executable)) throw new IOException("未找到官方 codex.exe，可匯入 Markdown。");
            var start=new ProcessStartInfo(executable,"app-server") { UseShellExecute=false, CreateNoWindow=true,
                RedirectStandardInput=true, RedirectStandardOutput=true, RedirectStandardError=true, StandardOutputEncoding=Encoding.UTF8 };
            if (!string.IsNullOrWhiteSpace(profile)) start.EnvironmentVariables["CODEX_HOME"]=profile;
            process=Process.Start(start);
            deadline=CancellationTokenSource.CreateLinkedTokenSource(cancel); deadline.CancelAfter(45000);
            registration=deadline.Token.Register(()=>{
                try { if (!process.HasExited) process.Kill(); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
            });
            try
            {
                process.ErrorDataReceived+=(s,e)=>{if(diagnostic!=null && e.Data!=null)diagnostic(e.Data);}; process.BeginErrorReadLine();
                writer=CodexAccountUsage.ProtocolWriter(process);
                Call("initialize",new { clientInfo=new { name="quotadesk",title="QuotaDesk",version=Program.Build.ToString(3) },capabilities=new {} });
                writer.WriteLine("{\"method\":\"initialized\"}");
            }
            catch { Dispose(); throw; }
        }
        private object Call(string method,object args)
        {
            int id=++sequence;
            writer.WriteLine(RelayJson.Encode(new { id,method,@params=args }));
            for (;;)
            {
                deadline.Token.ThrowIfCancellationRequested();
                string line=process.StandardOutput.ReadLine();
                if (line==null || line.Length>RelayJson.MaxBytes) throw new IOException("Codex CLI 未完成 "+method+"，請重新連接或匯入 Markdown。");
                var obj=RelayJson.Decode<object>(line);
                if (RelayJson.Count(obj,"id")!=id) continue;
                if (RelayJson.Get(obj,"error")!=null) throw new InvalidDataException("此版本的 Codex 未能讀取 "+method+"。");
                return RelayJson.Get(obj,"result");
            }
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
        internal RelayThread Read(string id)
        {
            id=ThreadId(id);
            var meta=Call("thread/read",new { threadId=id });
            var thread=RelayJson.Get(meta,"thread"); var t=ThreadItem(thread);
            object[] turns;
            try { turns=RelayJson.List(Call("thread/turns/list",new { threadId=id,limit=5,sortDirection="desc",itemsView="full" }),"data").Reverse().ToArray(); }
            catch (InvalidDataException)
            { turns=RelayJson.List(RelayJson.Get(Call("thread/read",new { threadId=id,includeTurns=true }),"thread"),"turns"); }
            return ReadTurns(t,turns);
        }
        internal static RelayThread ReadTurns(RelayThread t,object[] turns)
        {
            var history=new StringBuilder();
            foreach (var turn in turns.Skip(Math.Max(0,turns.Length-5)))
            {
                foreach (var item in RelayJson.List(turn,"items"))
                {
                    string type=RelayJson.Str(item,"type"), text="";
                    if (type=="agentMessage") text=RelayJson.Str(item,"text");
                    else if (type=="userMessage") text=string.Join("\n",RelayJson.List(item,"content").Where(c=>RelayJson.Str(c,"type")=="text").Select(c=>RelayJson.Str(c,"text")));
                    else if (type=="commandExecution") text=RelayJson.Str(item,"command")+" · exit "+Convert.ToString(RelayJson.Get(item,"exitCode"))+"\n"+RelayJson.Str(item,"aggregatedOutput");
                    else if (type=="fileChange") text=string.Join("\n",RelayJson.List(item,"changes").Select(c=>RelayJson.Str(c,"path")));
                    if (text.Length>0) history.AppendLine(type+" · "+RelayJson.Short(text,2400));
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
            return t;
        }
        public void Dispose()
        {
            try { if (writer!=null) writer.Dispose(); process.StandardInput.Close(); if (!process.WaitForExit(1500)) {process.Kill();process.WaitForExit(1000);} }
            catch (InvalidOperationException) {} catch (IOException) {} catch (System.ComponentModel.Win32Exception) {}
            finally { registration.Dispose(); deadline.Dispose(); process.Dispose(); }
        }
    }
}
