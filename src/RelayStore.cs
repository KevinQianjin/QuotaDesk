using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace QuotaDesk
{
    internal static class RelayJson
    {
        internal static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        internal const int MaxBytes = 4 * 1024 * 1024;
        internal static JavaScriptSerializer Codec() { return new JavaScriptSerializer { MaxJsonLength = MaxBytes, RecursionLimit = 64 }; }
        internal static string Encode(object v) { return Codec().Serialize(v); }
        internal static T Decode<T>(string text) { return Codec().Deserialize<T>(text); }
        internal static T Load<T>(string path) where T : class
        {
            byte[] bytes = LocalFiles.Read(path);
            return bytes == null ? null : Decode<T>(Utf8.GetString(bytes));
        }
        internal static void Save(string path, object value)
        {
            byte[] bytes = Utf8.GetBytes(Encode(value));
            if (bytes.Length > MaxBytes) throw new IOException("紀錄超出單檔上限。");
            LocalFiles.Write(path, s => s.Write(bytes,0,bytes.Length));
        }
        internal static string Hash(byte[] data)
        {
            using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(data)).Replace("-","").ToLowerInvariant();
        }
        internal static string Token()
        {
            var bytes = new byte[32];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+','-').Replace('/','_');
        }
        internal static string Short(string s,int size)
        {
            if(string.IsNullOrEmpty(s) || size<=0)return "";
            if(s.Length<=size)return s;
            return s.Substring(0,char.IsHighSurrogate(s[size-1])?size-1:size);
        }
        internal static IDictionary<string,object> Map(object obj) { return obj as IDictionary<string,object> ?? new Dictionary<string,object>(); }
        internal static object Get(object obj,string key) { object v; return Map(obj).TryGetValue(key,out v) ? v : null; }
        internal static string Str(object obj,string key) { return Get(obj,key) as string ?? ""; }
        internal static object[] List(object obj,string key)
        { var a = Get(obj,key) as System.Collections.IEnumerable; return a == null || a is string ? new object[0] : a.Cast<object>().ToArray(); }
        internal static long Count(object obj,string key,long fallback = -1)
        {
            long n;
            return long.TryParse(Convert.ToString(Get(obj,key),CultureInfo.InvariantCulture),out n) && n>=0 ? n : fallback;
        }
    }

    internal sealed class RelayRate
    {
        public string Service, Model, Currency;
        public decimal Input, Cached, Output, CacheWrite;
        internal bool Valid { get { return !string.IsNullOrWhiteSpace(Model) && (Currency=="CNY" || Currency=="USD") && Input>0 && Output>0 && Cached>=0 && CacheWrite>=0; } }
        internal decimal Estimate(long input,long cached,long written,long output)
        {
            return (Math.Max(0,input-cached-written)*Input + cached*Cached + written*(Input+CacheWrite) + output*Output)/1000000m;
        }
        internal decimal Reserve(int bytes,int maxOutput)
        {
            decimal high = Math.Max(Input+CacheWrite,Cached);
            return ((bytes+256m)*high + maxOutput*Output)/1000000m;
        }
        public override string ToString() { return Service + " · " + Model; }
    }

    internal sealed class RelayProject
    {
        public string Id = Guid.NewGuid().ToString("N"), Job = Guid.NewGuid().ToString("N");
        public string OutputFolder,WorkFolder;
        public string Root, Name, Goal, Thread, Context = "", Evidence = "", SourceStatus, Progress = "", Draft, LastRunKey;
        public string[] Files = new string[0];
        public bool ReviewThreadFiles;
        public string[] SkippedFiles=new string[0];
        public string Verify, Reproduce, Scratch = Path.GetTempPath(), Currency = "CNY";
        public long ScratchMb = 1024, Updated, PausedAt, LastOpened;
        public bool HiddenFromList,GroupWorkspace,AutoReview;
        public bool DiffOnly, Watch, Paid, Auto, Apply, Closed, AllowGateway, SourceStopped, ShareContext;
        public int Failures = 3, MaxOutput = 4096;
        public decimal Budget = 5;
        public List<RelayRate> Rates = new List<RelayRate>();
        public Dictionary<string,string> Tokens = new Dictionary<string,string>();
        public string ThreadMarker, OriginalProvider = Services.Codex;
        public Dictionary<string,string> FileVersions = new Dictionary<string,string>();
        public string Notice, LastQuotaEvent, SourceCheckpoint,QuotaNotice,QuotaNoticeKey;
        internal RelayProject Copy() { return RelayJson.Decode<RelayProject>(RelayJson.Encode(this)); }
        public override string ToString() { return Name ?? Root ?? "新工作"; }
    }
    internal sealed class RelayBalance
    {
        public string Service, Account, Currency, Note;
        public decimal Balance;
        public long Time;
    }
    internal sealed class RelayIndex
    {
        public string LastGroupProject,LastCrewProject;
        public List<RelayProject> Projects = new List<RelayProject>();
        public List<RelayBalance> Balances=new List<RelayBalance>();
        public List<RelayBalance> BalanceChanges=new List<RelayBalance>();
        public List<RelayExport> Exports=new List<RelayExport>();
        public int HistoryDays=30, HistoryMb=100, Port=19643;
    }
    internal sealed class RelayExport
    {
        public string Path,Hash,Job,Project,Turn;
        public bool Observed,Reviewed;
        public long Length,Stamp;
        internal RelayExport Copy(){return (RelayExport)MemberwiseClone();}
    }
    internal sealed class RelayReceipt
    {
        public string Id, Project, Job, Source, Step, Service, Model, Currency, Status, Error, RemoteId, Account;
        public string Detail;
        internal bool Failed { get {return Status=="失敗" || Status=="已處理";} }
        internal string StatusLabel { get {return Status=="已處理"?"失敗（已標記處理）":Status;} }
        internal string Reason { get {return !string.IsNullOrEmpty(Detail)?Detail:Error=="修訂無法驗證"?"舊版只記下「修訂無法驗證」，這筆帳目沒有保存詳細原因。":Error;} }
        public long Finished;
        public long Time, Input, Cached, CacheWrite, Output;
        public decimal Reserved, Cost;
        public RelayRate Rate;
        public int Attempt;
    }
    internal sealed class RelayRevisionProblem : IOException
    {
        internal RelayRevisionProblem(string message):base(message){}
    }
    internal sealed class RelayRefused : Exception
    {
        internal readonly int Code;
        internal string BlockingReceipt,FinishReason;
        internal static string Completion(Exception ex)
        {var refused=ex as RelayRefused;return refused==null?null:refused.FinishReason;}
        internal static RelayRefused Incomplete(string reason)
        {
            string code=string.IsNullOrWhiteSpace(reason)?"missing":RelayJson.Short(RelayFiles.Scrub(reason),64);
            string message=code=="length"?"DeepSeek 已達本輪輸出上限（length）。可調整上限後重試這一步。":
                code=="content_filter"?"平台已依內容政策停止本輪（content_filter）。請調整議題。":
                code=="missing"?"平台沒有提供本輪的完成原因，目前無法判定回覆是否完整。":
                "平台未完成本輪回覆。平台回報的完成原因為 "+code+"。";
            return new RelayRefused(message){FinishReason=code};
        }
        internal static string PendingReceipt(Exception ex)
        {
            var blocked=ex as RelayRefused;
            return blocked!=null && blocked.BlockingReceipt!=null?blocked.BlockingReceipt:ex.Data[typeof(RelayReceipt)] as string;
        }
        internal RelayRefused(string text,int code=409) : base(text) { Code=code; }
    }
    internal sealed class RelayStore
    {
        internal readonly string Home;
        internal readonly RelayFlows Flows;
        internal readonly TaskCardRecords Cards;
        internal readonly object Gate = new object();
        internal volatile bool ResetPending;
        internal RelayIndex Index;
        private readonly HashSet<string> inFlight = new HashSet<string>();
        internal RelayStore(string home)
        {
            Home = home;Flows=new RelayFlows(this);Cards=new TaskCardRecords(this);
            Index = RelayJson.Load<RelayIndex>(Path.Combine(home,"projects.json")) ?? new RelayIndex();
            if(Index.Exports==null)Index.Exports=new List<RelayExport>();
        }
        internal void Persist() { lock(Gate) RelayJson.Save(Path.Combine(Home,"projects.json"),Index); }
        internal RelayProject Get(string id) { lock(Gate) return Index.Projects.FirstOrDefault(p => p.Id==id); }
        internal List<RelayProject> Projects() { lock(Gate) return Index.Projects.Select(p=>p.Copy()).ToList(); }
        internal List<RelayProject> Listed(bool removed=false)
        {
            return Projects().Where(p=>!p.Closed && p.HiddenFromList==removed).OrderByDescending(p=>p.Draft!=null)
                .ThenByDescending(p=>p.LastOpened).ThenByDescending(p=>p.Updated).ThenBy(p=>p.Name).ToList();
        }
        internal void Put(RelayProject p,bool replaceJob=false)
        {
            lock(Gate)
            {
                var current=Get(p.Id);
                if(current!=null && p.Job!=current.Job && !replaceJob)throw new RelayRefused("這項工作已經封存或清理，請重新開啟專案。");
                if(current!=null && p.Job==current.Job && !object.ReferenceEquals(p,current))
                {
                    if(p.PausedAt<current.PausedAt)throw new RelayRefused("這項工作已暫停或移出清單，請重新開啟。");
                    p.Notice=current.Notice;p.LastQuotaEvent=current.LastQuotaEvent;
                    if(p.Job==current.Job){p.QuotaNotice=current.QuotaNotice;p.QuotaNoticeKey=current.QuotaNoticeKey;}
                }
                if (current==null) Index.Projects.Add(p);
                else Index.Projects[Index.Projects.IndexOf(current)]=p;
                try { Persist(); }
                catch { if (current==null) Index.Projects.Remove(p); else Index.Projects[Index.Projects.IndexOf(p)]=current; throw; }
            }
        }
        internal void Progress(RelayProject work)
        {
            lock(Gate)
            {
                var p=Get(work.Id);
                if(p==null || p.Job!=work.Job || p.Closed) throw new RelayRefused("工作已結束。");
                p.Progress=work.Progress;p.Updated=work.Updated;p.Context=work.Context;p.Thread=work.Thread;
                p.Evidence=work.Evidence;p.SourceStatus=work.SourceStatus;p.SourceStopped=work.SourceStopped;
                p.SourceCheckpoint=work.SourceCheckpoint;p.ThreadMarker=work.ThreadMarker;p.FileVersions=work.FileVersions;p.LastRunKey=work.LastRunKey;p.Draft=work.Draft;
                Persist();
            }
        }
        internal string[] TakeNotices()
        {
            lock(Gate)
            {
                var pending=Index.Projects.Where(p=>!string.IsNullOrEmpty(p.Notice)).ToList();
                var notes=pending.Select(p=>p.Name+" · "+p.Notice).ToArray();
                foreach(var p in pending) p.Notice=null;
                if(pending.Count>0) Persist();
                return notes;
            }
        }
        internal bool HasLiveRequest {get {lock(Gate)return inFlight.Count!=0;}}
        internal string JobDir(string job)
        {
            Guid validated;
            if (!Guid.TryParseExact(job,"N",out validated)) throw new InvalidDataException("工作編號無效。");
            return Path.Combine(Home,"jobs",validated.ToString("N"));
        }
        private string EntryPath(RelayReceipt r) { return Path.Combine(JobDir(r.Job),r.Id+".receipt"); }
        internal IList<RelayReceipt> Entries(string job)
        {
            lock(Gate)
            {
                string dir=JobDir(job);
                return Directory.Exists(dir) ? Directory.EnumerateFiles(dir,"*.receipt").Select(RelayJson.Load<RelayReceipt>).Where(r=>r!=null && r.Job==job)
                    .OrderBy(r=>r.Time).ToList() : new List<RelayReceipt>();
            }
        }
        internal static RelayReceipt LastHandoff(IEnumerable<RelayReceipt> rows)
        {
            return rows.LastOrDefault(r=>r.Source=="QuotaDesk" && r.Step=="接手修訂");
        }
        internal static decimal Held(IEnumerable<RelayReceipt> rows)
        { return rows.Sum(r=>r.Status=="已送出" || r.Status=="待核對" ? r.Reserved : r.Cost); }
        internal void Remind(RelayProject project,string key,string message)
        {
            lock(Gate){
                var p=Get(project.Id);
                if(p==null || p.Job!=project.Job || p.QuotaNoticeKey==key)return;
                p.QuotaNoticeKey=key;p.Notice=p.QuotaNotice=message;Persist();
            }
        }

        private bool BlocksLane(RelayReceipt r)
        {return r.Status=="待核對" || r.Status=="已送出" && !inFlight.Contains(r.Id);}

        internal List<RelayReceipt> RemovalReceipts(RelayProject project)
        {
            lock(Gate)return Entries(project.Job).Where(r=>r.Project==project.Id &&
                (r.Status=="已送出" || r.Status=="待核對")).ToList();
        }
        internal bool CanReview(RelayReceipt receipt)
        {lock(Gate)return !inFlight.Contains(receipt.Id) && BlocksLane(receipt);}

        internal RelayReceipt PendingCharge(RelayProject project,CardTurn turn)
        {
            if(project==null || turn==null || turn.Target!=Services.DeepSeek || turn.State!="需處理")return null;
            lock(Gate){
                var rows=Entries(project.Job).Where(r=>r.Project==project.Id && BlocksLane(r));
                if(!string.IsNullOrEmpty(turn.BlockingReceipt))return rows.FirstOrDefault(r=>r.Id==turn.BlockingReceipt);
                if((turn.Note??"").IndexOf("上次請求尚待核對",StringComparison.Ordinal)<0)return null;
                string step=turn.Discussion==null?"任務卡":turn.Solo?"單模型工作":turn.WorkRoute!=null?"多模型工作":"模型討論";
                return rows.LastOrDefault(r=>r.Time<=turn.Time && r.Step==step && r.Source=="QuotaDesk");
            }
        }

        internal RelayReceipt Reserve(RelayProject expected,RelayRate rate,string source,string step,int bytes,int max,string account=null,string scriptHash=null,bool confirmedCardRate=false)
        {
            lock(Gate)
            {
                if(ResetPending)throw new RelayRefused("程式即將重設，已停止新的付費請求。");
                var p = Get(expected.Id);
                if (p==null || p.Closed || p.HiddenFromList || !p.Paid || p.Job!=expected.Job || p.PausedAt!=expected.PausedAt) throw new RelayRefused("這項工作未啟用付費呼叫。",403);
                if(scriptHash!=null)
                {
                    string label;
                    if(!p.AllowGateway || !p.Tokens.TryGetValue(scriptHash,out label) || label!=source)
                        throw new RelayRefused("此腳本識別碼已停用。",403);
                }
                var activeRate = p.Rates.FirstOrDefault(a=>a.Service==rate.Service && a.Model==rate.Model);
                if(activeRate==null && confirmedCardRate && scriptHash==null && source=="QuotaDesk" && (step=="任務卡" || step=="模型討論" || step=="單模型工作" || step=="多模型工作") && rate.Service==Services.DeepSeek)
                    activeRate=CardModels.Rate(p,rate.Service,rate.Model);
                if (activeRate==null || RelayJson.Encode(activeRate)!=RelayJson.Encode(rate) || !rate.Valid || p.Currency!=rate.Currency)
                    throw new RelayRefused("請確認此模型的幣別與費率。");
                if (max<=0 || max>p.MaxOutput) throw new RelayRefused("輸出長度超過工作設定。");
                var rows = Entries(p.Job);
                var lane = rows.Where(r=>r.Source==source && r.Step==step).Reverse().ToList();
                var pending=lane.FirstOrDefault(BlocksLane);
                bool work=scriptHash==null && source=="QuotaDesk";
                if(pending!=null && !work)throw new RelayRefused("上次請求尚待核對。這一步尚未送出。請按「核對上筆費用」，對照官方帳單後再接續。"){BlockingReceipt=pending.Id};
                if (lane.Any(r=>inFlight.Contains(r.Id))) throw new RelayRefused("相同步驟已有一筆請求正在處理。");
                if (p.Failures>0 && lane.Count>=p.Failures && !string.IsNullOrEmpty(lane[0].Error) &&
                    lane.Take(p.Failures).All(r=>r.Status=="失敗" && r.Error==lane[0].Error))
                    throw new RelayRefused("此步驟已連續出現相同錯誤，請先處理再恢復。");
                decimal held=Held(rows.Where(r=>r.Currency==p.Currency));
                decimal amount=rate.Reserve(bytes,max);
                bool over=p.Budget<=0 || held+amount>p.Budget;
                if(over && !work)throw new RelayRefused("目前預算不足以預留下一筆費用。",402);
                if(work && (pending!=null || over)){
                    string warning=(pending!=null?"上筆用量待核對。":"")+(over?"已達工作預算提醒額。":"");
                    Remind(p,"usage/"+(pending==null?"":pending.Id)+"/"+over,warning+"本次工作繼續。");
                }
                var entry=new RelayReceipt { Id=Guid.NewGuid().ToString("N"), Project=p.Id, Job=p.Job, Time=DateTime.UtcNow.Ticks,
                    Account=account, Rate=rate, Attempt=lane.Count+1, Source=source, Step=step, Service=rate.Service, Model=rate.Model, Currency=rate.Currency, Status="已送出", Reserved=amount };
                RelayJson.Save(EntryPath(entry),entry);
                inFlight.Add(entry.Id);
                return entry;
            }
        }
        internal void Finish(RelayReceipt r,string status,string error)
        {
            lock(Gate)
            {
                try
                {
                    r.Finished=DateTime.UtcNow.Ticks;
                    r.Status=status; r.Error=error;
                    RelayJson.Save(EntryPath(r),r);
                    var p=Get(r.Project);
                    if (p!=null && p.Job==r.Job && p.Budget>0 && p.LastQuotaEvent!=r.Job && Held(Entries(r.Job).Where(x=>x.Currency==p.Currency))>=p.Budget*.8m)
                    { if(p.QuotaNotice==null)p.Notice=p.QuotaNotice="這項工作已用或預留 80% 預算。"; p.LastQuotaEvent=r.Job; Persist(); }
                }
                finally { inFlight.Remove(r.Id); }
            }
        }
        internal void Resolve(RelayReceipt r,decimal? billed)
        {
            lock(Gate)
            {
                var saved=RelayJson.Load<RelayReceipt>(EntryPath(r));
                if (saved==null || inFlight.Contains(r.Id)) throw new RelayRefused("請求仍在執行。");
                if (saved.Status=="失敗") { saved.Status="已處理"; }
                else if ((saved.Status=="已送出" || saved.Status=="待核對") && billed>=0)
                { saved.Cost=billed.Value; saved.Status="已核對"; }
                else throw new RelayRefused("這筆紀錄無需核對。");
                RelayJson.Save(EntryPath(saved),saved);
                var p=Get(saved.Project);
                if(p!=null && p.Job==saved.Job && (p.QuotaNoticeKey??"").StartsWith("usage/"+saved.Id+"/",StringComparison.Ordinal)){
                    var rows=Entries(p.Job);var remaining=rows.LastOrDefault(BlocksLane);
                    bool over=p.Budget<=0 || Held(rows.Where(x=>x.Currency==p.Currency))>p.Budget;
                    p.QuotaNoticeKey=null;p.QuotaNotice=(remaining!=null?"另有用量待核對。":"")+(over?"已達工作預算提醒額。":"");
                    p.Notice=null;Persist();
                }
            }
        }
        internal void Balance(string service,BalanceSnapshot sample)
        {
            if(sample==null || sample.Balances==null || string.IsNullOrEmpty(sample.ConnectionId)) return;
            lock(Gate)
            {
                if(ResetPending)return;
                foreach(var m in sample.Balances)
                {
                    decimal value;
                    if(!decimal.TryParse(m.Total,NumberStyles.Number,CultureInfo.InvariantCulture,out value))continue;
                    var b=Index.Balances.FirstOrDefault(x=>x.Service==service && x.Currency==m.Currency);
                    string note="已建立餘額基準。";
                    if(b!=null && b.Account==sample.ConnectionId)
                    {
                        if(b.Time>=sample.CheckedUtc.Ticks)continue;
                        decimal drop=b.Balance-value;
                        if(drop<0) note="餘額增加，重新建立比較基準。";
                        else
                        {
                            string jobs=Path.Combine(Home,"jobs");decimal known=0;bool uncertain=false;
                            if(Directory.Exists(jobs)) foreach(var dir in Directory.EnumerateDirectories(jobs))
                            {
                                if(Directory.GetLastWriteTimeUtc(dir).Ticks<b.Time)continue;
                                foreach(var r in Entries(Path.GetFileName(dir)).Where(x=>x.Service==service && x.Currency==m.Currency && x.Account==sample.ConnectionId))
                                {
                                    if(r.Status=="已送出" || r.Status=="待核對")uncertain=true;
                                    else if(r.Finished>b.Time && r.Finished<=sample.CheckedUtc.Ticks)known+=r.Cost;
                                }
                            }
                            note=string.Format("帳戶下降 {0:0.00} · 經手費用估算 {1:0.00} · 未歸因差額 {2:0.00}",drop,known,drop-known);
                            if(uncertain) note+="（有待核對請求）";
                            if(drop!=0 || known!=0) Index.BalanceChanges.Add(new RelayBalance { Service=service,Currency=m.Currency,Account=sample.ConnectionId,Time=sample.CheckedUtc.Ticks,Balance=value,Note=note });
                        }
                    }
                    if(b==null){b=new RelayBalance();Index.Balances.Add(b);}
                    Index.BalanceChanges.RemoveAll(x=>x.Time<DateTime.UtcNow.AddDays(-Index.HistoryDays).Ticks);
                    if(Index.BalanceChanges.Count>500) Index.BalanceChanges.RemoveRange(0,Index.BalanceChanges.Count-500);
                    b.Service=service;b.Currency=m.Currency;b.Account=sample.ConnectionId;b.Time=sample.CheckedUtc.Ticks;b.Balance=value;b.Note=note;
                }
                Persist();
            }
        }
        internal void Archive(RelayProject p)
        {
            lock(Gate)
            {
                if (!string.IsNullOrEmpty(p.Draft) || Entries(p.Job).Any(r=>r.Status=="已送出" || r.Status=="待核對"))
                    throw new RelayRefused("請先另存或套用草稿並核對未完成的費用。");
                string dir=JobDir(p.Job); Directory.CreateDirectory(dir);
                RelayJson.Save(Path.Combine(dir,"completed.record"),new { ProjectId=p.Id,p.Name,p.Goal,p.Evidence,p.Progress, End=DateTime.UtcNow.Ticks });
                p.Closed=true;p.Paid=p.Watch=p.Auto=p.AllowGateway=false;p.Context=p.Evidence="";p.Tokens.Clear();p.FileVersions.Clear(); Put(p); Clean();
            }
        }
        internal void Clean()
        {
            lock(Gate)
            {
                var dir=Path.Combine(Home,"jobs");
                if (!Directory.Exists(dir)) return;
                var active=new HashSet<string>(Index.Projects.Where(p=>!p.Closed).Select(p=>p.Job));
                var old=Directory.EnumerateDirectories(dir).Where(d=>!active.Contains(Path.GetFileName(d)) && File.Exists(Path.Combine(d,"completed.record")) &&
                    (File.GetAttributes(d)&FileAttributes.ReparsePoint)==0).OrderBy(d=>File.GetLastWriteTimeUtc(Path.Combine(d,"completed.record"))).ToList();
                var sizes=old.ToDictionary(d=>d,RelayRunner.Bytes);
                long total=sizes.Values.Sum(); DateTime cutoff=DateTime.UtcNow.AddDays(-Index.HistoryDays);
                foreach (var d in old)
                {
                    if (File.GetLastWriteTimeUtc(Path.Combine(d,"completed.record"))>=cutoff && total<=Index.HistoryMb*1024L*1024) break;
                    RelayFiles.RemoveDirectory(d); total-=sizes[d];
                }
            }
        }
    }
}
