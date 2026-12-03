using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace QuotaDesk
{
    internal enum FlowStage { Prepare, Model, Revision, Verify, Result }
    internal enum FlowState { Pending, Running, Done, Review, Skipped, Failed, Stopped, NotRun }

    internal sealed class FlowEvent
    {
        public FlowStage Stage;
        public FlowState State;
        public long Time;
        public string Text;
    }
    internal sealed class FlowChange
    {
        public string Path, Difference;
        internal static FlowChange Capture(string path,string before,string after,int remaining)
        {
            string text;
            try {text=RelayFiles.Scrub(RelayFiles.Difference(before,after));}
            catch(IOException) {text="此檔的重複行過多，請從草稿檢查整份修訂。";}
            int limit=Math.Min(10000,Math.Max(0,remaining));
            if(text.Length>limit)text=RelayJson.Short(text,limit)+"\n（差異預覽已節錄）";
            return new FlowChange{Path=path,Difference=text};
        }
    }
    internal sealed class FlowPacket
    {
        public string Run,Body,Instruction;
    }
    internal sealed class RelayFlow
    {
        public string Id,Job,Project,Source,Service,Model,Goal,ReplySummary,Summary,Report;
        public string[] Files;
        public long Started;
        public int Received;
        public bool Ended,HasPacket,StorageIssue;
        public List<string> Receipts=new List<string>();
        public List<FlowEvent> Events=new List<FlowEvent>();
        public List<FlowChange> Changes=new List<FlowChange>();
        internal FlowEvent Last {get{return Events.LastOrDefault();}}
        internal FlowEvent LastAt(FlowStage stage){return Events.LastOrDefault(e=>e.Stage==stage);}
        internal RelayFlow Copy(){return RelayJson.Decode<RelayFlow>(RelayJson.Encode(this));}
    }

    // Only the latest run per job is retained. Stream chunks update a counter in memory.
    internal sealed class RelayFlows
    {
        internal const string Record="workflow.record", PacketFile="workflow-packet.record";
        private readonly RelayStore store;
        private readonly Dictionary<string,RelayFlow> active=new Dictionary<string,RelayFlow>();
        private RelayFlow Live(string job){RelayFlow flow;return active.TryGetValue(job,out flow)?flow:null;}
        private long revision;
        internal long Version {get{return Interlocked.Read(ref revision);}}
        internal RelayFlows(RelayStore store){this.store=store;}
        internal void Forget(string job)
        {
            lock(store.Gate)
            {
                if(job==null)active.Clear();else active.Remove(job);
                Interlocked.Increment(ref revision);
            }
        }
        private string At(string job,string name){return Path.Combine(store.JobDir(job),name);}
        private void Persist(RelayFlow flow)
        {
            Interlocked.Increment(ref revision);
            try {RelayJson.Save(At(flow.Job,Record),flow);}
            catch(IOException){flow.StorageIssue=true;}
            catch(UnauthorizedAccessException){flow.StorageIssue=true;}
        }
        private static void Add(RelayFlow flow,FlowStage stage,FlowState state,string text)
        {
            flow.Events.Add(new FlowEvent{Stage=stage,State=state,Time=DateTime.UtcNow.Ticks,Text=RelayJson.Short(RelayFiles.Scrub(text),700)});
        }
        internal RelayFlow Begin(RelayProject project,string source=null,string target=null,string model=null)
        {
            var rate=project.Rates.FirstOrDefault(r=>r.Valid && r.Currency==project.Currency);
            var flow=new RelayFlow{Id=Guid.NewGuid().ToString("N"),Project=project.Id,Job=project.Job,Started=DateTime.UtcNow.Ticks,
                Goal=RelayFiles.Scrub(project.Goal),Source=source??project.OriginalProvider,Service=target??(rate==null?null:rate.Service),Model=model??(rate==null?null:rate.Model),
                Files=project.Files.ToArray()};
            lock(store.Gate)
            {
                Add(flow,FlowStage.Prepare,FlowState.Running,"核對交接內容與工作檔版本。");
                active[flow.Job]=flow;
                try{var old=At(flow.Job,PacketFile);if(File.Exists(old))File.Delete(old);}
                catch(IOException){flow.StorageIssue=true;}catch(UnauthorizedAccessException){flow.StorageIssue=true;}
                Persist(flow);return flow;
            }
        }
        internal void Step(RelayFlow flow,FlowStage stage,FlowState state,string text,bool end=false)
        {
            if(flow==null)return;
            lock(store.Gate)
            {
                if(flow!=Live(flow.Job) || flow.Ended)return;
                Add(flow,stage,state,text);flow.Ended=end;Persist(flow);
                if(end && !flow.StorageIssue)active.Remove(flow.Job);
            }
        }
        internal void Dispatch(RelayFlow flow,RelayReceipt receipt,string packet,string instruction=null)
        {
            if(flow==null)return;
            lock(store.Gate)
            {
                if(flow!=Live(flow.Job) || flow.Ended)return;
                if(receipt!=null){flow.Service=receipt.Service;flow.Model=receipt.Model;flow.Receipts.Add(receipt.Id);}
                flow.Received=0;flow.ReplySummary=null;
                if(!flow.HasPacket)
                {
                    try {RelayJson.Save(At(flow.Job,PacketFile),new FlowPacket{Run=flow.Id,Body=packet,Instruction=instruction??RelayRunner.HandoffInstruction});flow.HasPacket=true;}
                    catch(IOException){flow.StorageIssue=true;}catch(UnauthorizedAccessException){flow.StorageIssue=true;}
                }
                Step(flow,FlowStage.Model,FlowState.Running,receipt==null?flow.Service+" 已開始 CLI 請求。":receipt.Service+" · "+receipt.Model+" 已開始 API 請求，等待平台回應。");
            }
        }
        internal void ReplySummary(RelayFlow flow,string summary)
        {
            if(string.IsNullOrWhiteSpace(summary))return;
            lock(store.Gate)
            {
                if(flow!=Live(flow.Job) || flow.Ended)return;
                flow.ReplySummary=RelayJson.Short(RelayFiles.Scrub(summary),2000);
                Step(flow,FlowStage.Model,FlowState.Running,"已收到模型的回覆摘要，正在接收其餘內容。");
            }
        }
        internal void Count(RelayFlow flow,int characters){if(flow!=null)Interlocked.Exchange(ref flow.Received,characters);}
        internal int Received(RelayFlow snapshot){lock(store.Gate){var live=Live(snapshot.Job);return live!=null && live.Id==snapshot.Id?Volatile.Read(ref live.Received):snapshot.Received;}}
        internal void Revisions(RelayFlow flow,string summary,List<FlowChange> changes)
        {
            lock(store.Gate)
            {
                flow.Summary=summary;flow.Changes=changes;
                Step(flow,FlowStage.Revision,FlowState.Done,"已在工作副本建立 "+changes.Count+" 個檔案的修訂。");
            }
        }
        internal void Checked(RelayFlow flow,bool passed,string report,int code)
        {
            lock(store.Gate)
            {
                flow.Report=RelayJson.Short(RelayFiles.Scrub(report),12000);
                Step(flow,FlowStage.Verify,passed?FlowState.Done:FlowState.Failed,passed?"本機驗證通過。":"本機驗證未通過，結束代碼 "+code+"。");
            }
        }
        internal void Stop(RelayFlow flow,Exception error,bool cancelled)
        {
            if(flow==null)return;
            lock(store.Gate)
            {
                if(flow!=Live(flow.Job) || flow.Ended)return;
                string text=cancelled?"本次交接已停止。":error is System.Net.Http.HttpRequestException || error is OperationCanceledException?
                    "模型連線中斷或逾時，請查看這次的帳目。":error is RelayRefused || error is RelayRevisionProblem || (error is IOException && error.Message.Any(c=>c>=0x3400 && c<=0x9fff))?error.Message:"此步驟未能完成，請查看上次回應和帳目。";
                Step(flow,flow.Last.Stage,cancelled?FlowState.Stopped:FlowState.Failed,text,true);
            }
        }
        internal RelayFlow Read(RelayProject p)
        {
            if(p==null)return null;
            lock(store.Gate)
            {
                var live=Live(p.Job);
                if(live!=null && live.Project==p.Id)return live.Copy();
                var flow=RelayJson.Load<RelayFlow>(At(p.Job,Record));
                if(flow==null || flow.Project!=p.Id || flow.Job!=p.Job || flow.Last==null)return null;
                if(!flow.Ended)
                {
                    // A previous process disappeared before it could record the outcome.
                    Add(flow,flow.Last.Stage,FlowState.Stopped,"上次程式在此步驟結束。請核對帳目及已保存的草稿。");flow.Last.Time=0;flow.Ended=true;
                }
                return flow;
            }
        }
        internal FlowPacket Packet(RelayFlow flow)
        {
            if(flow==null || !flow.HasPacket)return null;
            lock(store.Gate)
            {
                var packet=RelayJson.Load<FlowPacket>(At(flow.Job,PacketFile));
                return packet!=null && packet.Run==flow.Id?packet:null;
            }
        }
        internal void Decision(RelayProject project,string run,string decision)
        {
            if(string.IsNullOrEmpty(run))return;
            lock(store.Gate)
            {
                var flow=Read(project);
                if(flow==null || flow.Id!=run)return;
                Add(flow,FlowStage.Result,FlowState.Done,decision);flow.Ended=true;Persist(flow);
                if(flow.StorageIssue)active[project.Job]=flow;else active.Remove(project.Job);
            }
        }
    }
}
