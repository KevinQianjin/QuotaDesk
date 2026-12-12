using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace QuotaDesk
{
    internal sealed partial class RelayController : IDisposable
    {
        internal readonly RelayStore Store;
        internal readonly RelayApi Api;
        internal readonly RelayRunner Runner;
        internal readonly QuotaDataFiles DataFiles;
        internal readonly WorkspaceDocuments Documents;
        internal Action<Action> CloseForReset;
        private volatile bool maintaining;
        private readonly Func<string> cli, profile;
        private readonly Func<string,DateTime?> depleted;
        private readonly CancellationTokenSource life=new CancellationTokenSource();
        private readonly HashSet<string> reviews=new HashSet<string>();
        private readonly Dictionary<string,CancellationTokenSource> busy=new Dictionary<string,CancellationTokenSource>();
        private readonly Dictionary<string,long> lastScan=new Dictionary<string,long>();
        private readonly Dictionary<string,string> stamps=new Dictionary<string,string>();
        private RelayGateway gateway;
        private FileSystemWatcher conversations;
        private string watchedHome;
        private long generation=1, lastClean;
        internal event Action<string> Notice;
        internal string GatewayProblem;
        internal string Address { get { return gateway==null?"未啟用":"http://127.0.0.1:"+gateway.Port+"/v1"; } }
        internal RelayController(string home,Func<string,Connection> keys,Func<string> cli,Func<string> profile,Func<string,DateTime?> depleted,System.Net.Http.HttpMessageHandler transport=null,RecordStore records=null,AntigravitySetup integration=null,Func<string> agyPath=null)
        {
            Store=new RelayStore(home);Documents=new WorkspaceDocuments(Store);Cards=Store.Cards;DataFiles=new QuotaDataFiles(this,records,integration); Api=new RelayApi(Store,keys,transport); Runner=new RelayRunner(Store,Api);
            this.cli=cli;this.profile=profile;this.depleted=depleted;antigravityCli=agyPath??TaskAntigravity.Find;
            foreach(var project in Store.Projects().Where(p=>!p.Closed)) Runner.Restore(project);
            Configure();
        }
        internal void Configure()
        {
            if(life.IsCancellationRequested) return;
            var projects=Store.Projects().Where(p=>!p.Closed && !p.HiddenFromList).ToList();
            bool need=projects.Any(p=>p.AllowGateway && p.Paid);
            if(gateway!=null && (!need || gateway.Port!=Store.Index.Port)) { gateway.Dispose();gateway=null; }
            GatewayProblem=null;
            if(need && gateway==null) try { gateway=new RelayGateway(Store,Api,Store.Index.Port); }
                catch(Exception ex) { GatewayProblem="本機入口未開啟 · "+ex.Message; }
            string path=null;
            if(projects.Any(p=>p.Watch && p.OriginalProvider==Services.Codex))
            {
                string root=profile();
                path=string.IsNullOrEmpty(root)?CodexUsage.DefaultFolder():Path.Combine(root,"sessions");
                if(!Directory.Exists(path)) path=null;
            }
            if(path!=watchedHome)
            {
                if(conversations!=null) { conversations.Dispose();conversations=null; }
                watchedHome=null;
                if(path!=null)
                {
                    conversations=new FileSystemWatcher(path,"*.jsonl") { IncludeSubdirectories=true,NotifyFilter=NotifyFilters.LastWrite|NotifyFilters.FileName };
                    conversations.Changed+=(s,e)=>Interlocked.Increment(ref generation);
                    conversations.Created+=(s,e)=>Interlocked.Increment(ref generation);
                    conversations.Error+=(s,e)=>Interlocked.Increment(ref generation);
                    conversations.EnableRaisingEvents=true;watchedHome=path;
                }
            }
        }
        internal bool BeginReview(string id) { lock(busy) return !maintaining && !Store.ResetPending && !busy.ContainsKey(id) && reviews.Add(id); }
        internal void EndReview(string id) { lock(busy) reviews.Remove(id); }
        internal void AcceptReview(RelayProject chosen,bool enablePaid=true)
        {
            lock(Store.Gate)
            {
                var current=Store.Get(chosen.Id);
                if(current==null || current.Closed || current.HiddenFromList || current.Job!=chosen.Job || current.Thread!=chosen.Thread || current.Draft!=null ||
                    !RelayCodex.SameDir(current.Root,chosen.Root))throw new RelayRefused("工作已變更，請重新開啟交接。");
                if(current.PausedAt!=chosen.PausedAt)throw new RelayRefused("這項工作已暫停付費。請重新開啟交接確認畫面。");
                if(current.Currency!=chosen.Currency && Store.Entries(current.Job).Count>0)throw new RelayRefused("此工作已經有帳目，請沿用原幣別。");
                var next=current.Copy();
                if(enablePaid && !next.Paid){next.Auto=false;next.AllowGateway=false;next.Apply=false;next.Paid=true;}
                next.SourceStopped=chosen.SourceStopped;next.ThreadMarker=chosen.ThreadMarker;next.SourceStatus=chosen.SourceStatus;
                next.ReviewThreadFiles=chosen.ReviewThreadFiles;next.Files=chosen.Files;
                next.SkippedFiles=chosen.SkippedFiles;next.Goal=chosen.Goal;next.ShareContext=chosen.ShareContext;
                next.Context=chosen.Context;next.Rates=chosen.Rates;next.Budget=chosen.Budget;next.Currency=chosen.Currency;
                Store.Put(next);
            }
        }
        internal void Pause(string id)
        {
            lock(Store.Gate)
            {
                var p=Store.Get(id);
                if(p==null || p.Closed)return;
                p.Auto=p.AllowGateway=p.Paid=false;
                p.PausedAt=Math.Max(DateTime.UtcNow.Ticks,p.PausedAt+1);p.Updated=p.PausedAt;
                Store.Persist();
            }
            Cancel(id);Configure();
        }
        internal RelayProject AddFolder(string directory,string source=null)
        {
            string root=RelayFiles.Root(directory);
            if(source!=null && source!=Services.Antigravity)throw new ArgumentException("無法從此工具開啟資料夾。","source");
            lock(Store.Gate)
            {
                var p=Store.Projects().Where(v=>!v.Closed && string.IsNullOrEmpty(v.Thread) && RelayCodex.SameDir(v.Root,root) &&
                    (source==null || v.OriginalProvider==source)).OrderBy(v=>v.HiddenFromList).ThenByDescending(v=>v.LastOpened).FirstOrDefault();
                if(p==null)p=new RelayProject{Root=root,Name=new DirectoryInfo(root).Name,OriginalProvider=source??"手動"};
                p.HiddenFromList=false;p.LastOpened=DateTime.UtcNow.Ticks;Store.Put(p);return p;
            }
        }
        internal void SetListed(string id,bool listed)
        {
            lock(Store.Gate)
            {
                var current=Store.Get(id);
                if(current==null || current.Closed)throw new IOException("專案已封存。");
                var p=current.Copy();p.HiddenFromList=!listed;
                if(!listed){p.Paid=p.Watch=p.Auto=p.AllowGateway=false;p.PausedAt=Math.Max(DateTime.UtcNow.Ticks,p.PausedAt+1);}
                p.Updated=DateTime.UtcNow.Ticks;Store.Put(p);
            }
            if(!listed)Cancel(id);Configure();
        }
        internal void SelectListed(string id)
        {
            lock(Store.Gate)
            {
                var current=Store.Get(id);
                if(current==null || current.HiddenFromList || current.Closed)throw new IOException("請從清單選擇可開啟的專案。");
                var p=current.Copy();p.LastOpened=DateTime.UtcNow.Ticks;Store.Put(p);
            }
        }
        internal void PrepareReset()
        {
            Maintain(()=>Store.ResetPending=true);
        }
        internal void Maintain(Action work)
        {
            lock(busy)
            {
                if(maintaining || busy.Count!=0 || reviews.Count!=0)throw new RelayRefused("工作正在更新或預覽，請在完成後清理。");
                maintaining=true;
            }
            try
            {
                lock(Store.Gate)
                {
                    if(Store.HasLiveRequest)throw new RelayRefused("付費請求仍在執行，完成後才能清理。");
                    work();
                }
            }
            finally{lock(busy)maintaining=false;}
        }
        internal bool InUse { get { lock(busy) return maintaining || busy.Count!=0 || reviews.Count!=0; } }
        internal bool Busy(string id) { lock(busy) return busy.ContainsKey(id); }
        internal void Cancel(string id) { lock(busy) { CancellationTokenSource c;if(busy.TryGetValue(id,out c)) c.Cancel(); } }
        private CancellationTokenSource Enter(string id)
        {
            lock(busy)
            {
                if(maintaining || Store.ResetPending || busy.ContainsKey(id) || reviews.Contains(id)) throw new RelayRefused("工作正在處理，請稍候。");
                return busy[id]=CancellationTokenSource.CreateLinkedTokenSource(life.Token);
            }
        }
        private void Leave(string id,CancellationTokenSource c) { lock(busy){lock(liveCards)liveCards.Remove(id);busy.Remove(id);}c.Dispose(); }
        internal static void Snapshot(RelayProject p,RelayStore store)
        {
            var versions=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(var file in p.Files)
            {
                string f=RelayFiles.At(p.Root,file);
                if(File.Exists(f) && new FileInfo(f).Length>32*1024*1024) throw new IOException("單一工作檔超過 32 MB。");
                versions[file]=RelayFiles.Digest(f);
                if(p.DiffOnly) RelayFiles.BaseText(store,p,file,RelayFiles.Content(f));
            }
            p.FileVersions=versions;
        }
        internal List<RelayThread> Find(string folder)
        {
            using(var rpc=new RelayCodex(cli(),profile(),life.Token)) return rpc.Find(folder);
        }
        internal RelayThreadPage Browse(string cursor,string search,CancellationToken token)
        {
            using(var cancel=CancellationTokenSource.CreateLinkedTokenSource(life.Token,token))
            using(var rpc=new RelayCodex(cli(),profile(),cancel.Token))return rpc.Browse(cursor,search);
        }
        internal RelayThread Discover(string id,CancellationToken token)
        {
            using(var cancel=CancellationTokenSource.CreateLinkedTokenSource(life.Token,token))
            using(var rpc=new RelayCodex(cli(),profile(),cancel.Token))return rpc.Read(id,true);
        }
        internal RelayThread Read(string id)
        {
            using(var rpc=new RelayCodex(cli(),profile(),life.Token)) return rpc.Read(id);
        }
        private static void TakeThread(RelayProject p,RelayThread t)
        {
            if(!RelayCodex.SameDir(t.Directory,p.Root)) throw new RelayRefused("實際工作目錄不同，請先選擇 "+t.Directory);
            p.Thread=t.Id;p.SourceStatus=t.Status;p.SourceStopped=t.Terminal;p.ThreadMarker=t.Marker;
            p.Context=p.ReviewThreadFiles?t.Messages:t.History;
        }
        internal void Link(RelayProject p,RelayThread t)
        {
            p.ReviewThreadFiles=true;
            if(string.IsNullOrWhiteSpace(p.Goal))p.Goal=string.IsNullOrWhiteSpace(t.Goal)?t.Title:t.Goal;
            TakeThread(p,t);p.OriginalProvider=Services.Codex;p.SourceCheckpoint=null;p.Updated=DateTime.UtcNow.Ticks;
            Store.Put(p);Configure();
        }
        internal async Task Start(string id,string reviewedPacket,bool userStopped)
        {
            var c=Enter(id);RelayFlow flow=null;
            try
            {
                var p=Store.Get(id).Copy();
                if(p.Draft==null)flow=Store.Flows.Begin(p);
                if(!string.IsNullOrWhiteSpace(p.Thread) && p.OriginalProvider==Services.Codex)
                {
                    var t=await Task.Run(()=>Read(p.Thread),c.Token); TakeThread(p,t);
                }
                else p.SourceStopped=userStopped;
                Snapshot(p,Store);
                string packet=RelayFiles.Packet(p,Store);
                if(reviewedPacket!=null && reviewedPacket!=packet) throw new RelayRefused("交接內容已變更，請重新預覽。");
                string checkpoint=!string.IsNullOrEmpty(p.Thread)?p.Thread+"/"+p.ThreadMarker:
                    !string.IsNullOrEmpty(p.SourceCheckpoint)?"agy/"+p.SourceCheckpoint:"manual/"+Guid.NewGuid().ToString("N");
                await Runner.Run(p,packet,checkpoint,c.Token,reviewedPacket!=null,flow);
                Signal(p.Progress);
                CompleteLegacyCard(p,flow);
            }
            catch(Exception ex){Store.Flows.Stop(flow,ex,c.IsCancellationRequested);throw;}
            finally { Leave(id,c); }
            RunQueued(id,flow==null?null:flow.Id);
        }
        private void Signal(string value) { var signal=Notice;if(signal!=null && !life.IsCancellationRequested) signal(value); }
        internal void Tick()
        {
            if(life.IsCancellationRequested || maintaining || Store.ResetPending)return;
            var now=DateTime.UtcNow;
            foreach (string message in Store.TakeNotices()) Signal(message);
            if(now.Ticks-Interlocked.Read(ref lastClean)>TimeSpan.FromHours(6).Ticks)
            { Interlocked.Exchange(ref lastClean,now.Ticks); try { Store.Clean(); } catch(IOException) { } }
            long gen=Interlocked.Read(ref generation);
            foreach(var p in Store.Projects().Where(v=>v.Watch && !v.Closed && !v.HiddenFromList))
            {
                lock(busy) if(busy.ContainsKey(p.Id) || reviews.Contains(p.Id))continue;
                DateTime? currentQuota=depleted(p.OriginalProvider);
                string stamp=(p.OriginalProvider==Services.Codex?gen:0)+"|"+currentQuota.GetValueOrDefault().Ticks+"|"+string.Join("|",p.Files.Select(f=>{
                    try { var info=new FileInfo(RelayFiles.At(p.Root,f));return info.Exists?info.LastWriteTimeUtc.Ticks+"/"+info.Length:"-"; }
                    catch(Exception) {return "?";}
                }));
                string old;long last;
                if(stamps.TryGetValue(p.Id,out old) && old==stamp && lastScan.TryGetValue(p.Id,out last) &&
                    now.Ticks-last<TimeSpan.FromMinutes(2).Ticks && !p.Progress.StartsWith("等待可用記憶體",StringComparison.Ordinal)) continue;
                stamps[p.Id]=stamp;lastScan[p.Id]=now.Ticks;
                Observe(p);
            }
        }
        private async void Observe(RelayProject p)
        {
            CardPreview automatic=null;string checkpoint=null;
            CancellationTokenSource c;
            try { c=Enter(p.Id); } catch(RelayRefused) { return; }
            try
            {
                await Task.Run(async ()=>{
                    var ownsCard=Store.Cards.Read(p);
                    if(ownsCard.Managed && (ownsCard.Owner!=p.OriginalProvider || ownsCard.AutoScope!=TaskCardRecords.Scope(p) || !ownsCard.AutoTo.ContainsKey(ownsCard.Owner)))return;
                    string before=RelayJson.Encode(p);
                    var previous=p.FileVersions;
                    Snapshot(p,Store);
                    if(p.OriginalProvider==Services.Antigravity && p.SourceStopped &&
                        (previous.Count!=p.FileVersions.Count || p.FileVersions.Any(v=>!previous.ContainsKey(v.Key) || previous[v.Key]!=v.Value)))
                    { p.SourceStopped=false;p.SourceCheckpoint=null;p.Progress="工作檔已變更，等待這次停筆。"; }
                    RelayThread thread=null;
                    if(p.OriginalProvider==Services.Codex)
                    {
                        using(var server=new RelayCodex(cli(),profile(),c.Token))
                        {
                            if(string.IsNullOrEmpty(p.Thread))
                            {
                                var found=server.Find(p.Root,true);
                                if(found.Count==1) p.Thread=found[0].Id;
                                else p.Progress=found.Count>1?"此目錄有多個對話，請在工作台選定一次。":"等待此目錄的 Codex 對話。";
                            }
                            if(!string.IsNullOrEmpty(p.Thread)) { thread=server.Read(p.Thread);TakeThread(p,thread); }
                        }
                    }
                    c.Token.ThrowIfCancellationRequested();
                    DateTime? exhausted=depleted(p.OriginalProvider);
                    bool reported=exhausted.HasValue && exhausted.Value>=DateTime.UtcNow.AddMinutes(-3) && exhausted.Value<=DateTime.UtcNow.AddSeconds(5);
                    // A terminal turn is proof of a checkpoint. An unrelated account-wide zero alone is not a reason to send files.
                    bool trigger=thread!=null && thread.Terminal && thread.UpdatedSeconds>=DateTimeOffset.UtcNow.AddMinutes(-5).ToUnixTimeSeconds() && thread.UpdatedSeconds<=DateTimeOffset.UtcNow.AddSeconds(5).ToUnixTimeSeconds() && (thread.Exhausted || reported);
                    if(p.OriginalProvider==Services.Antigravity) trigger=reported && p.SourceStopped && !string.IsNullOrEmpty(p.SourceCheckpoint);
                    string key=thread!=null?p.Thread+"/"+thread.Marker:"agy/"+p.SourceCheckpoint;
                    if(before!=RelayJson.Encode(p)) { p.Updated=DateTime.UtcNow.Ticks;Store.Progress(p); }
                    if(!trigger || p.Draft!=null)return;
                    if(ownsCard.Managed){automatic=ObserveCard(p,key);checkpoint=key;return;}
                    if(!p.Paid || !p.Auto || p.LastRunKey==key)return;
                    if(p.ReviewThreadFiles && thread!=null)
                    {
                        const string waiting="已達交接條件，請在「目前工作」按「繼續交接」確認對話檔案。";
                        if(p.Progress!=waiting){ Runner.Record(p,waiting);Signal(waiting); }
                        return;
                    }
                    if(RelayRunner.LowMemory()) { Runner.Record(p,"等待可用記憶體，已保存進度。");return; }
                    await Runner.Run(p,RelayFiles.Packet(p,Store),key,c.Token).ConfigureAwait(false);
                    Signal(p.Progress);
                },c.Token);
            }
            catch(Exception ex)
            {
                if(!c.IsCancellationRequested)
                {
                    var latest=Store.Get(p.Id);
                    string message=RelayJson.Short(ex.Message,380);
                    if(latest!=null && latest.Progress!=message) { try { Runner.Record(latest,message); } catch(IOException) {} Signal(message); }
                }
            }
            finally { Leave(p.Id,c); }
            if(automatic!=null)try{await SendCard(automatic,null,checkpoint).ConfigureAwait(false);Signal("已完成授權的任務交接。");}
                catch(Exception ex){Signal("自動交接已停止 · "+RelayFiles.Scrub(ex.Message));}
        }
        internal string Key(RelayProject p,string label)
        {
            if(string.IsNullOrWhiteSpace(label) || p.Tokens.Values.Contains(label.Trim())) throw new RelayRefused("請使用不同的腳本名稱。");
            string token=RelayJson.Token(); p.Tokens.Add(RelayJson.Hash(Encoding.UTF8.GetBytes(token)),label.Trim());
            Store.Put(p);return token;
        }
        public void Dispose()
        {
            life.Cancel();DropStandby();if(conversations!=null) conversations.Dispose(); if(gateway!=null) gateway.Dispose();
            Api.Dispose();
        }
    }
}
