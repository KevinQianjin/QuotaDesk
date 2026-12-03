using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace QuotaDesk
{
    internal static class TaskRoutes
    {
        internal static readonly string[] ServicesList={Services.Codex,Services.Antigravity,Services.DeepSeek};
        internal static bool Allowed(string source,string target)
        {
            return ServicesList.Contains(source) && ServicesList.Contains(target);
        }
        internal static string[] From(string source){return ServicesList.Where(s=>Allowed(source,s)).ToArray();}
        internal static void Check(string source,string target)
        {
            if(!Allowed(source,target))throw new RelayRefused("此任務不支援 "+source+" → "+target+"。請重新選擇接手工具。");
        }
    }

    internal sealed class CardTurn
    {
        public string Id,Source,Target,Model,Message,Quote,Reply,State,Flow,Note,TransferNote,Revision,Discussion,Phase,ContinueTo,ContinueModel;
        public bool OpensDiscussion;
        public long Time;
        public bool Edit;
        public override string ToString(){return Target+"  ·  "+(Edit?"修訂":"問答")+"  ·  "+Message;}
    }
    internal sealed class CardRequest
    {
        public string Target,Model,Message,Quote,SummaryTurnId;
        public bool Edit;
        internal CardRequest Copy(){return (CardRequest)MemberwiseClone();}
    }
    internal sealed class CardQueue
    {
        public string Id,Scope,Parent,Owner,FilesStamp;
        public CardRequest Request;
        public long Paused;
    }
    internal sealed class TaskCardRecord
    {
        public string Job,Owner,CodexThread,AgyThread,LegacyFlow,LastObserved;
        public bool Managed;
        public CardQueue Queue;
        public List<CardTurn> Turns=new List<CardTurn>();
        public Dictionary<string,string> AutoTo=new Dictionary<string,string>();
        public Dictionary<string,string> ModelChoices=new Dictionary<string,string>();
        public string AutoScope;
    }
    internal sealed class CardPreview
    {
        internal RelayProject Project;
        internal CardRequest Request;
        internal string Source,Body,Instruction,SourceSession,Session,Stamp,Scope,Fallback,FallbackSession;
        internal RelayRate Rate;
        internal int IncludedTurns;
        internal bool IncludesDraft;
    }
    internal sealed class CardRevision
    {
        public string Id,Job,Project,Summary,Service;
        public long Time;
        public Dictionary<string,string> Before=new Dictionary<string,string>();
        public Dictionary<string,string> Content=new Dictionary<string,string>();
        public override string ToString(){return new DateTime(Time,DateTimeKind.Utc).ToLocalTime().ToString("MM/dd HH:mm")+"  ·  "+Summary;}
    }

    internal sealed class TaskCardRecords
    {
        internal const string Record="task-card.record";
        private const int HistoryBytes=3*1024*1024;
        internal const string Question="Answer the user's follow-up directly, in their language. Use the supplied task history and file excerpts as reference. Only answer the question. Do not edit files or invoke tools.";
        internal readonly RelayStore Store;
        private long generation;
        internal TaskCardRecords(RelayStore store){Store=store;}
        internal long Version{get{return System.Threading.Interlocked.Read(ref generation);}}
        internal static string Hash(string value){return RelayJson.Hash(Encoding.UTF8.GetBytes(value));}
        internal TaskCardRecord Read(RelayProject p)
        {
            lock(Store.Gate)
            {
                var state=RelayJson.Load<TaskCardRecord>(Path.Combine(Store.JobDir(p.Job),Record));
                if(state!=null && state.Job!=p.Job)throw new IOException("任務卡識別不符。");
                if(state!=null)return state;
                var flow=Store.Flows.Read(p);
                string owner=flow!=null && flow.Receipts.Count>0 && TaskRoutes.ServicesList.Contains(flow.Service)?flow.Service:p.OriginalProvider;
                if(!TaskRoutes.ServicesList.Contains(owner))owner=Services.Codex;
                state=new TaskCardRecord{Job=p.Job,Owner=owner,CodexThread=p.OriginalProvider==Services.Codex?p.Thread:null};
                Seed(state,flow);
                return state;
            }
        }
        internal static void Seed(TaskCardRecord card,RelayFlow flow)
        {
            if(flow==null || flow.Id==card.LegacyFlow || flow.Receipts.Count==0 || !TaskRoutes.ServicesList.Contains(flow.Service))return;
            card.LegacyFlow=flow.Id;card.Owner=flow.Service;
            card.Turns.Add(new CardTurn{Id=flow.Id,Source=flow.Source,Target=flow.Service,Time=flow.Started,Flow=flow.Id,Edit=true,
                Message=flow.Goal,Reply=flow.Summary??flow.ReplySummary,State=flow.Ended?"已記錄":"交接中",Note=flow.Last.Text});
        }
        internal void Save(TaskCardRecord card)
        {
            lock(Store.Gate)
            {
                if(card.Turns.Count>80)card.Turns.RemoveRange(0,card.Turns.Count-80);
                int bytes=0;
                for(int i=card.Turns.Count-1;i>=0;i--)
                {
                    bytes+=Encoding.UTF8.GetByteCount(RelayJson.Encode(card.Turns[i]))+1;
                    if(bytes<=HistoryBytes)continue;
                    card.Turns.RemoveRange(0,i+1);
                    break;
                }
                RelayJson.Save(Path.Combine(Store.JobDir(card.Job),Record),card);
                System.Threading.Interlocked.Increment(ref generation);
            }
        }
        internal void Decision(RelayProject p,string flow,string note)
        {
            lock(Store.Gate)
            {
                if(!File.Exists(Path.Combine(Store.JobDir(p.Job),Record)))return;
                var state=Read(p);var turn=state.Turns.LastOrDefault(t=>!string.IsNullOrEmpty(flow) && t.Flow==flow);
                if(turn==null)state.Turns.Add(new CardTurn{Id=Guid.NewGuid().ToString("N"),Source=state.Owner,Target=state.Owner,Time=DateTime.UtcNow.Ticks,
                    Message="草稿處理",State="已記錄",Note=note});
                else turn.Note=note;
                Save(state);
            }
        }
        internal static string FileStamp(RelayProject p)
        {return Hash(RelayJson.Encode(p.Files.Select(f=>new {file=f,hash=RelayFiles.Digest(RelayFiles.At(p.Root,f))}).ToArray()));}
        internal static string Scope(RelayProject p)
        {
            var rates=p.Rates.ToList();
            if(!rates.Any(r=>r.Service==Services.DeepSeek && r.Valid && r.Currency==p.Currency))rates.Add(RelayReviewForm.StandardRate(Services.DeepSeek,p.Currency));
            return Hash(RelayJson.Encode(new {p.Job,p.Root,p.Goal,p.Files,p.ShareContext,p.DiffOnly,p.Currency,p.Budget,p.PausedAt,p.MaxOutput,rates,p.Verify,p.Reproduce}));
        }
        private static string Session(TaskCardRecord state,string service)
        {return service==Services.Codex?state.CodexThread:service==Services.Antigravity?state.AgyThread:null;}
        internal CardPreview Prepare(RelayProject p,TaskCardRecord state,CardRequest request,List<RelayPacketPart> sections=null)
        {
            TaskRoutes.Check(state.Owner,request.Target);
            request=request.Copy();request.Model=CardModels.ModelId(request.Model);
            if(string.IsNullOrWhiteSpace(request.Message) || request.Message.Length>6000)throw new RelayRefused("請輸入 1 到 6,000 字的下一步。");
            if(RelayFiles.HasCredential(request.Message) || RelayFiles.HasCredential(request.Quote??""))throw new RelayRefused("內容含有疑似憑證，請先移除。");
            if(request.Edit && p.Files.Length==0)throw new RelayRefused("請先在交接畫面或「專案」選擇可修訂的檔案。");
            var draft=TaskCardDrafts.Active(p,Store);
            var message=new StringBuilder(RelayFiles.Packet(p,Store,true,sections));
            if(draft!=null)
            {
                message.AppendLine("\n## 目前草稿（尚未套用），以下版本優先於原檔");
                TaskCardDrafts.CheckBase(p,draft);
                foreach(var rel in draft.After.Keys)
                {
                    string path=RelayFiles.At(draft.Folder,rel);
                    if(RelayFiles.Digest(path)!=draft.After[rel])throw new IOException("草稿內容已變更，請重新檢查。");
                    string content=RelayFiles.Content(path);
                    if(RelayFiles.HasCredential(content))throw new IOException(rel+" 的草稿含有疑似憑證。");
                    message.AppendLine("### "+rel).AppendLine(p.DiffOnly?RelayFiles.Difference(RelayFiles.Content(RelayFiles.At(p.Root,rel)),content):content);
                }
            }
            message.AppendLine("\n## 任務進度");
            var recent=state.Turns.Where(t=>(request.SummaryTurnId==null || t.Id!=request.SummaryTurnId) && (!string.IsNullOrEmpty(t.Reply) || t.State=="已記錄")).Reverse().Take(12).Reverse().ToArray();
            foreach(var t in recent)
                message.AppendLine(t.Target+" · "+RelayJson.Short(t.Message,950)).AppendLine(RelayJson.Short(t.Reply,2400)).AppendLine(RelayJson.Short(t.Note,400));
            if(!string.IsNullOrEmpty(request.SummaryTurnId))
            {
                var summary=state.Turns.LastOrDefault(t=>t.Id==request.SummaryTurnId && t.Discussion!=null && t.Phase=="討論總結" && t.State=="已完成");
                if(summary==null || string.IsNullOrWhiteSpace(summary.Reply))throw new RelayRefused("這份討論總結已不在任務卡，請重新選擇。");
                message.AppendLine("\n## 跟進的討論總結").AppendLine(summary.Target+" · "+CardModels.Label(summary.Model)).AppendLine(summary.Reply);
            }
            if(!string.IsNullOrWhiteSpace(request.Quote))message.AppendLine("\n## 使用者選取的段落").AppendLine(RelayJson.Short(request.Quote,4000));
            message.AppendLine("\n## 本輪要求").AppendLine(request.Message.Trim());
            var result=new CardPreview{Project=p.Copy(),Request=request.Copy(),Source=state.Owner,Body=RelayFiles.Scrub(message.ToString()),
                Instruction=request.Edit?RelayRunner.HandoffInstruction:Question,Scope=Scope(p),IncludedTurns=recent.Length,IncludesDraft=draft!=null,
                SourceSession=Session(state,state.Owner),Session=Session(state,request.Target)};
            if(Encoding.UTF8.GetByteCount(result.Body)>645*1024)throw new RelayRefused("本輪內容過大，請減少勾選的檔案。");
            if(request.Target==Services.DeepSeek)
                result.Rate=CardModels.Rate(p,Services.DeepSeek,request.Model);
            string next;
            if(state.AutoScope==result.Scope && state.AutoTo.TryGetValue(request.Target,out next) && next!=request.Target &&
                TaskRoutes.Allowed(request.Target,next) && TaskRoutes.Allowed(state.Owner,next))result.Fallback=next;
            result.FallbackSession=Session(state,result.Fallback);
            result.Stamp=Hash(RelayJson.Encode(new {result.Source,result.SourceSession,result.Session,result.Scope,result.Instruction,result.Body,result.Fallback,result.FallbackSession,request.Target,request.Model,request.SummaryTurnId,result.Rate,p.PausedAt}));
            return result;
        }
    }
}
