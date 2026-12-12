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
        public string Id,Source,Target,Model,Message,Quote,Reply,State,Flow,Note,TransferNote,Revision,Discussion,Phase,ContinueTo,ContinueModel,Effort,ContinueEffort;
        public bool OpensDiscussion,Artifact,GroupFinal,Solo;
        public bool WorkspaceTurn {get;set;}
        public string Assignment {get;set;}
        public string WorkRoute,DocumentName,CodexThreadId,CodexTurnId,CodexDirectory,BlockingReceipt,FinishReason;
        public string ReplyHash;
        public int ReplyBytes;
        public long Time;
        public bool SealedReply {get;set;}
        public bool Edit;
        public override string ToString(){return Target+"  ·  "+Loc.T(Edit?"修訂":"問答")+"  ·  "+Message;}
    }
    internal sealed class CardRequest
    {
        public string Target,Model,Effort,Message,Quote,SummaryTurnId;
        internal string OmitDiscussion;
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
        public Dictionary<string,string> EffortChoices=new Dictionary<string,string>();
        public GroupSettings Group;
        public CrewState Crew;
        public WorkJournal Journal=new WorkJournal();
        public string AutoScope,GroupInput,GroupQuoteTurn;
    }
    internal sealed class CardLiveReply
    {
        internal string Job,Turn,Discussion,Text;
    }
    internal sealed class CardPreview
    {
        internal RelayProject Project;
        internal CardRequest Request;
        internal string Source,Body,Instruction,SourceSession,Session,Stamp,Scope,Fallback,FallbackSession;
        internal bool WorkspaceWrite,ContinueLong,Ephemeral,Temporary;
        internal string RoleKey,Policy;
        internal string LocalDocumentInstruction;
        internal Action<string> Activity,LiveText;
        internal Action<string,string,string> NativeReceipt;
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
        internal const string Question="Answer the user's follow-up directly, in their language. Use the supplied task history and file excerpts as reference. Keep short answers direct. For substantive replies, give the conclusion, supporting evidence and next step in the user\u0027s language. Preserve code, lists and tables. Do not edit files or invoke tools.";
        internal readonly RelayStore Store;
        private long generation;
        private readonly HashSet<string> opened=new HashSet<string>();
        private readonly Dictionary<string,long> jobVersions=new Dictionary<string,long>();
        internal long VersionFor(string job)
        {
            lock(Store.Gate){long value;return job!=null && jobVersions.TryGetValue(job,out value)?value:0;}
        }
        internal TaskCardRecords(RelayStore store){Store=store;}
        internal long Version{get{return System.Threading.Interlocked.Read(ref generation);}}
        internal static string Hash(string value){return RelayJson.Hash(Encoding.UTF8.GetBytes(value));}
        internal static bool AnswerFile(string name)
        {return name!=null && name.Length==71 && name.EndsWith(".answer",StringComparison.Ordinal) && name.Substring(0,64).All(c=>(c>='a' && c<='f') || (c>='0' && c<='9'));}
        internal TaskCardRecord ReadIndex(RelayProject p)
        {
            // Read both encrypted records in a single SQLite snapshot before checking retention.
            var state=MemoryDatabase.Load<TaskCardRecord>(Path.Combine(Store.JobDir(p.Job),Record),p.Job);
            if(state!=null && state.Job!=p.Job)throw new MemoryStoreException(Path.Combine(Store.JobDir(p.Job),Record),"identity",0,"任務卡識別不符。");
            if(state!=null && (state.Journal.DiscardOnExit || state.Journal.Days>0)){
                lock(Store.Gate)if(!opened.Contains(p.Job)){
                    state=MemoryDatabase.Load<TaskCardRecord>(Path.Combine(Store.JobDir(p.Job),Record),p.Job);
                    if(state==null || state.Job!=p.Job)throw new IOException("工作已變更。");
                    var old=state.Turns.Where(t=>t.ReplyHash!=null).Select(t=>t.ReplyHash).ToArray();int count=state.Turns.Count;
                    state.Journal.FilterTranscript(state,true);
                    if(state.Turns.Count!=count || state.Journal.DiscardOnExit){
                        Save(state);
                        foreach(var h in old.Except(state.Turns.Select(t=>t.ReplyHash)))if(AnswerFile(h+".answer"))File.Delete(Path.Combine(Store.JobDir(p.Job),h+".answer"));
                    }
                    opened.Add(p.Job);
                }
            }
            return state;
        }
        internal TaskCardRecord Read(RelayProject p,bool full=true)
        {
            lock(Store.Gate)
            {
                var state=ReadIndex(p);
                if(state!=null)
                {
                    if(full)foreach(var t in state.Turns.Where(t=>t.ReplyHash!=null))t.Reply=FullReply(p,t);
                    return state;
                }
                var flow=Store.Flows.Read(p);
                string owner=flow!=null && flow.Receipts.Count>0 && TaskRoutes.ServicesList.Contains(flow.Service)?flow.Service:p.OriginalProvider;
                if(!TaskRoutes.ServicesList.Contains(owner))owner=Services.Codex;
                state=new TaskCardRecord{Job=p.Job,Owner=owner,CodexThread=p.OriginalProvider==Services.Codex?p.Thread:null};
                var profile=PersonalBook.Read(Store);
                state.Journal.Privacy=profile.DefaultPrivacy;state.Journal.Recent=profile.DefaultRecent;state.Journal.Capture=profile.DefaultCapture;
                Seed(state,flow);
                return state;
            }
        }
        internal string FullReply(RelayProject p,CardTurn turn)
        {
            if(turn.ReplyHash==null)return turn.Reply;
            string name=turn.ReplyHash+".answer";if(!AnswerFile(name))throw new IOException("回覆檔案識別不符。");
            var info=new FileInfo(Path.Combine(Store.JobDir(p.Job),name));
            if(info.Exists && info.Length<=17*1024*1024){
                var bytes=File.ReadAllBytes(info.FullName);
                if(turn.SealedReply || bytes.Length!=turn.ReplyBytes)bytes=MemoryDatabase.Open(bytes,p.Job+turn.ReplyHash);
                if(bytes.Length==turn.ReplyBytes && RelayJson.Hash(bytes)==turn.ReplyHash)return RelayJson.Utf8.GetString(bytes);
            }
            return turn.Reply+"\n〔全文檔案已清除或變更〕";
        }
        internal static void Seed(TaskCardRecord card,RelayFlow flow)
        {
            if(flow==null || flow.Id==card.LegacyFlow || flow.Receipts.Count==0 || !TaskRoutes.ServicesList.Contains(flow.Service))return;
            card.LegacyFlow=flow.Id;card.Owner=flow.Service;
            card.Turns.Add(new CardTurn{Id=flow.Id,Source=flow.Source,Target=flow.Service,Time=flow.Started,Flow=flow.Id,Edit=true,
                Message=flow.Goal,Reply=flow.Summary??flow.ReplySummary,State=flow.Ended?"已記錄":"交接中",Note=flow.Last.Text});
        }
        private static void Trim(TaskCardRecord card,int count)
        {
            foreach(var t in card.Turns.Take(count).Where(t=>t.Time>=card.Journal.Since && !string.IsNullOrEmpty(t.Reply))){
                if(!card.Journal.Samples.Any(sample=>sample.Turn==t.Id))
                    card.Journal.Add(t.Target+" · "+t.Phase+"　"+RelayJson.Short(t.Reply,190));
            }
            card.Turns.RemoveRange(0,count);
        }
        internal void Save(TaskCardRecord card)
        {
            lock(Store.Gate)
            {
                var originals=new Dictionary<CardTurn,string>();
                var dir=Store.JobDir(card.Job);
                var resources=new HashSet<string>(card.Turns.Where(t=>t.ReplyHash!=null).Select(t=>t.ReplyHash));
                try
                {
                    foreach(var turn in card.Turns.Where(t=>t.Reply!=null && t.Reply.Length>32000))
                    {
                        byte[] content=RelayJson.Utf8.GetBytes(turn.Reply);
                        if(content.Length>16*1024*1024)throw new IOException("單則回覆超過 16 MB 的本機上限。");
                        string hash=RelayJson.Hash(content);string path=Path.Combine(dir,hash+".answer");
                        if(!File.Exists(path) || new FileInfo(path).Length==content.Length){
                            var sealedBytes=MemoryDatabase.Seal(content,card.Job+hash);
                            LocalFiles.Write(path,dest=>dest.Write(sealedBytes,0,sealedBytes.Length));
                        }
                        turn.SealedReply=true;
                        originals.Add(turn,turn.Reply);turn.ReplyHash=hash;turn.ReplyBytes=content.Length;
                        turn.Reply=RelayJson.Short(turn.Reply,6000);resources.Add(hash);
                    }
                    // An index-only save after upgrading must also protect any legacy, external replies.
                    foreach(var turn in card.Turns.Where(t=>t.ReplyHash!=null && !t.SealedReply)){
                        string name=turn.ReplyHash+".answer";if(!AnswerFile(name))throw new IOException("回覆檔案識別不符。");
                        string path=Path.Combine(dir,name);
                        if(!File.Exists(path))continue;
                        if(new FileInfo(path).Length==turn.ReplyBytes && turn.ReplyBytes<=16*1024*1024){
                            var raw=File.ReadAllBytes(path);
                            if(RelayJson.Hash(raw)!=turn.ReplyHash)continue;
                            var encrypted=MemoryDatabase.Seal(raw,card.Job+turn.ReplyHash);
                            LocalFiles.Write(path,dest=>dest.Write(encrypted,0,encrypted.Length));
                        }
                        turn.SealedReply=true;
                    }
                    var journal=card.Journal;
                    journal.FilterTranscript(card,false);
                    journal.HiddenTurns.RemoveAll(id=>!card.Turns.Any(t=>t.Id==id));
                    if(card.Turns.Count>80)Trim(card,card.Turns.Count-80);
                    int bytes=0;long external=0;
                    for(int i=card.Turns.Count-1;i>=0;i--)
                    {
                        bytes+=Encoding.UTF8.GetByteCount(RelayJson.Encode(card.Turns[i]))+1;external+=card.Turns[i].ReplyBytes;
                        // Never evict the result still being committed because of a small custom quota.
                        if(bytes<=HistoryBytes && (i==card.Turns.Count-1 || external<=Math.Max(1,Math.Min(64,journal.MaxMb))*1024L*1024))continue;
                        Trim(card,i+1);break;
                    }
                    MemoryDatabase.Save(Path.Combine(dir,Record),card.Job,card);
                }
                finally{foreach(var pair in originals)pair.Key.Reply=pair.Value;}
                resources.ExceptWith(card.Turns.Select(t=>t.ReplyHash));
                foreach(string hash in resources)if(AnswerFile(hash+".answer"))File.Delete(Path.Combine(dir,hash+".answer"));
                opened.Add(card.Job);
                jobVersions[card.Job]=System.Threading.Interlocked.Increment(ref generation);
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
            state.Journal.CheckService(request.Target);
            request=request.Copy();request.Model=CardModels.ModelId(request.Model);
            request.Effort=CardModels.CheckEffort(request.Target,request.Model,request.Effort);
            if(string.IsNullOrWhiteSpace(request.Message) || request.Message.Length>6000)throw new RelayRefused("請輸入 1 到 6,000 字的下一步。");
            if(RelayFiles.HasCredential(request.Message) || RelayFiles.HasCredential(request.Quote??""))throw new RelayRefused("內容含有疑似憑證，請先移除。");
            if(request.Edit && p.Files.Length==0)throw new RelayRefused("請先在交接畫面或「專案」選擇可修訂的檔案。");
            var draft=TaskCardDrafts.Active(p,Store);
            var scoped=p.Copy();if(!state.Journal.Recent)scoped.ShareContext=false;
            var message=new StringBuilder(RelayFiles.Packet(scoped,Store,true,sections));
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
            var recent=state.Turns.Where(t=>state.Journal.Visible(t) && (request.OmitDiscussion==null || t.Discussion!=request.OmitDiscussion) && (request.SummaryTurnId==null || t.Id!=request.SummaryTurnId) && (!string.IsNullOrEmpty(t.Reply) || t.State=="已記錄")).Reverse().Take(12).Reverse().ToArray();
            foreach(var t in recent)
                message.AppendLine(t.Target+" · "+RelayJson.Short(t.Message,950)).AppendLine(RelayJson.Short(t.Reply,2400)).AppendLine(RelayJson.Short(t.Note,400));
            if(!string.IsNullOrEmpty(request.SummaryTurnId))
            {
                var summary=state.Turns.LastOrDefault(t=>t.Id==request.SummaryTurnId && t.Discussion!=null && (t.GroupFinal || t.Phase=="討論總結") && t.State=="已完成");
                if(summary==null || string.IsNullOrWhiteSpace(summary.Reply))throw new RelayRefused("這份討論總結已不在任務卡，請重新選擇。");
                message.AppendLine("\n## 跟進的討論總結").AppendLine(summary.Target+" · "+CardModels.Label(summary.Model)).AppendLine(summary.Reply);
            }
            if(!string.IsNullOrWhiteSpace(request.Quote))message.AppendLine("\n## 使用者選取的段落").AppendLine(RelayJson.Short(request.Quote,4000));
            var recall=state.Journal.Context(Store,request.Message,null);
            if(recall.Length>0)message.AppendLine("\n## 記憶（參考資料）").AppendLine(recall);
            message.AppendLine("\n## 本輪要求").AppendLine(request.Message.Trim());
            var result=new CardPreview{Project=p.Copy(),Request=request.Copy(),Source=state.Owner,Body=RelayFiles.Scrub(message.ToString()),
                Policy=state.Journal.Sharing,Instruction=request.Edit?RelayRunner.HandoffInstruction:Question,Scope=Scope(p),IncludedTurns=recent.Length,IncludesDraft=draft!=null,
                SourceSession=Session(state,state.Owner),Session=!state.Journal.Recent || request.Target==Services.Codex && state.Journal.Privacy!=WorkJournal.Keep?null:Session(state,request.Target)};
            if(Encoding.UTF8.GetByteCount(result.Body)>645*1024)throw new RelayRefused("本輪內容過大，請減少勾選的檔案。");
            if(request.Target==Services.DeepSeek)
                result.Rate=CardModels.Rate(p,Services.DeepSeek,request.Model);
            string next;
            if(state.AutoScope==result.Scope && state.AutoTo.TryGetValue(request.Target,out next) && next!=request.Target &&
                TaskRoutes.Allowed(request.Target,next) && TaskRoutes.Allowed(state.Owner,next) &&
                (state.Journal.Privacy!=WorkJournal.Strict || next!=Services.Antigravity))result.Fallback=next;
            result.FallbackSession=!state.Journal.Recent || result.Fallback==Services.Codex && state.Journal.Privacy!=WorkJournal.Keep?null:Session(state,result.Fallback);
            result.Stamp=Hash(RelayJson.Encode(new {result.Policy,result.Source,result.SourceSession,result.Session,result.Scope,result.Instruction,result.Body,result.Fallback,result.FallbackSession,request.Target,request.Model,request.Effort,request.SummaryTurnId,result.Rate,p.PausedAt}));
            return result;
        }
    }
}
