using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Row=QuotaDesk.InspectorMatch.Record;

namespace QuotaDesk
{
    internal sealed partial class Dashboard
    {
        [DataContract]
        private sealed class CenterLayout
        {
            [DataMember] public string[] order={"Codex","Antigravity","DeepSeek"};
            [DataMember] public int opacity=100;
            public bool Valid(){
                return order!=null && order.Length>=1 && order.Length<=3 && order.Distinct().Count()==order.Length &&
                    order.All(x=>x=="Codex" || x=="DeepSeek" || x=="Antigravity") && opacity>=55 && opacity<=100;
            }
        }
        private sealed class Partner
        {
            internal readonly string name,dir;
            internal readonly bool google;
            internal ActivityAccess access=new ActivityAccess();
            internal MonitorPrefs Prefs { get {return access.prefs;} }
            internal Row[] rows=new Row[0];
            internal InspectorMatch.StartSignal signal;
            internal MonitorAlerts notices=new MonitorAlerts();
            internal string error,alert,alertId,setup;
            internal bool busy,received;
            internal long until,next,started;
            internal int changed,version;
            internal AntigravityReader reader=new AntigravityReader();
            internal AntigravityReader.Stats stats;
            internal FileSystemWatcher[] watches=new FileSystemWatcher[0];
            internal ConcurrentQueue<ActivityDatum> pending=new ConcurrentQueue<ActivityDatum>();
            internal CancellationTokenSource stop=new CancellationTokenSource();
            internal Partner(string provider,string path){
                name=provider;dir=Path.Combine(path,name);google=name=="Antigravity";
                try{access=ActivityAccess.Read(dir);}catch(Exception){error="settings";}
                if(access.prefs==null || !access.prefs.Valid()){
                    access.prefs=new MonitorPrefs();
                    access.prefs.alerts=access.prefs.alerts.Concat(new[]{"error","cache","errors","first"}).ToArray();
                }
            }
            internal InspectorSetup Hooks {get{return new InspectorSetup(dir,Path.Combine(AntigravityReader.Home,"config"),true);}}
            private FileSystemWatcher Watch(string path,string pattern,bool tree){
                if(!Directory.Exists(path) || !InspectorHook.SafePath(path))return null;
                try{
                    var watch=new FileSystemWatcher(path,pattern){IncludeSubdirectories=tree,NotifyFilter=NotifyFilters.LastWrite|NotifyFilters.FileName|NotifyFilters.Size};
                    FileSystemEventHandler change=(s,e)=>Interlocked.Exchange(ref changed,1);
                    watch.Changed+=change;watch.Created+=change;watch.Deleted+=change;
                    watch.Renamed+=(s,e)=>Interlocked.Exchange(ref changed,1);
                    watch.EnableRaisingEvents=true;return watch;
                }catch(Exception){return null;}
            }
            internal void Reset(bool close){
                if(google)MonitorCall.Antigravity=null;else MonitorCall.DeepSeek=null;
                stop.Cancel();stop.Dispose();
                foreach(var watch in watches)watch.Dispose();
                if(close)return;
                stop=new CancellationTokenSource();
                started=ActivityJournal.Now;busy=false;version++;next=0;signal=null;rows=new Row[0];
                reader=new AntigravityReader(access.behavior,google?dir:null,access.days);stats=null;received=false;alert=alertId=null;notices=new MonitorAlerts();
                var queue=pending=new ConcurrentQueue<ActivityDatum>();
                var paths=new System.Collections.Generic.List<FileSystemWatcher>();
                if(access.Active){
                    if(access.local){
                        Action<ActivityDatum> add=eventData=>{if(queue.Count<512)queue.Enqueue(eventData);};
                        if(google)MonitorCall.Antigravity=add;else MonitorCall.DeepSeek=add;
                    }
                    if(google){
                        if(access.local)foreach(string client in AntigravityReader.Clients)
                            paths.Add(Watch(Path.Combine(AntigravityReader.Home,client,"brain"),"transcript.jsonl",true));
                        if(access.hooks || access.statusLine)paths.Add(Watch(dir,ActivityJournal.Cache,false));
                    }
                }
                watches=paths.Where(x=>x!=null).ToArray();
            }
            internal object Snapshot(object keys=null){
                var config=google?Hooks:null;
                return new{platform=name,keys=keys,summaries=access.summaries,local=access.local,hooks=access.hooks,behavior=access.behavior,paused=access.paused,days=access.days,
                    statusLine=access.statusLine,folder=google?AntigravityReader.Home:null,cache=dir,file=google?config.FileName:null,
                    snippet=google && access.hooks?config.Snippet:null,setup=setup??"absent",received=received,error=error,busy=busy,version=version,
                    prefs=Prefs,alert=alert,alertId=alertId,rows=rows,signal=signal,stats=stats};
            }
            internal object Badge(){
                if(!Prefs.widget || (!access.local && !access.hooks))return null;
                var r=rows.FirstOrDefault();
                var state=access.paused?"paused":error!=null?"offline":MonitorRules.State(r);
                if(state=="conflict" && (Prefs.level==0 || !Prefs.alerts.Contains("conflict")))state="empty";
                return new{state=state,signal=signal,
                    context=MonitorRules.WidgetContext(rows,google && access.summaries && Prefs.widgetTitle),
                    parameters=r==null?null:r.parameters,link=r==null?null:r.link,
                    startParameters=MonitorRules.StartParameters(signal,Prefs,rows),kind=alert,level=Prefs.level,at=r==null?0:r.at,
                    model=r==null?null:r.request??r.turnModel,effort=r==null?null:r.effort};
            }
        }
        private Partner agMonitor,dsMonitor;
        private Form monitorOwner;
        private string centerProvider="all",centerDetail,balloonTarget,balloonRow;
        private int centerOpen;
        private CenterLayout layout=new CenterLayout();
        private string LayoutPath {get{return Path.Combine(InspectorDirectory,"layout.json");}}
        private object CenterSnapshot(bool embedded){
            return new{embedded=embedded,layout=layout,compact=!embedded && monitorCompact,open=embedded?0:centerOpen,
                provider=embedded?"all":centerProvider,detail=embedded?null:centerDetail,
                Codex=InspectorSnapshot(),Antigravity=agMonitor.Snapshot(),DeepSeek=dsMonitor.Snapshot(lookupKeys==null?null:lookupKeys.Snapshot())};
        }
        private object PartnerBadges(){
            return agMonitor==null?null:new{Antigravity=agMonitor.Badge(),DeepSeek=dsMonitor.Badge()};
        }
        private void StartPartners(){
            try{
                InspectorHook.RequireSafe(LayoutPath);
                var saved=LocalFiles.Load<CenterLayout>(LayoutPath);
                if(saved!=null && saved.Valid())layout=saved;
            }catch(Exception){}
            agMonitor=new Partner("Antigravity",InspectorDirectory);
            dsMonitor=new Partner("DeepSeek",InspectorDirectory);
            foreach(var p in new[]{agMonitor,dsMonitor}){
                p.Reset(false);
                if(p.error==null && (p.access.Active || p.access.hooks))ReadPartner(p);
            }
        }
        private void StopPartners(){
            if(agMonitor==null)return;
            agMonitor.Reset(true);dsMonitor.Reset(true);agMonitor=dsMonitor=null;
        }
        private bool PartnersActive(){
            return agMonitor!=null && (agMonitor.access.Active || dsMonitor.access.Active || agMonitor.alert!=null || dsMonitor.alert!=null);
        }
        private async void ReadPartner(Partner partner){
            var p=partner;
            if(p.busy || closing || resourcesDisposed)return;
            p.busy=true;
            var token=p.stop.Token;
            var reader=p.reader;var queue=p.pending;var a=p.access;
            var start=p.started;
            var local=new ActivityDatum[0];
            InspectorMatch.StartSignal signal=null;
            string install=null,problem=null;
            bool received=false;
            try{
                var rows=await Task.Run(()=>{
                    if(p.google && (a.hooks || File.Exists(Path.Combine(p.dir,"QuotaDesk.AntigravityHook.exe"))))install=p.Hooks.Status();
                    if(!a.Active)return new Row[0];
                    if(p.google && a.local){
                        var anchors=a.hooks?ActivityJournal.Read(p.dir,a,ActivityJournal.Now):null;
                        local=reader.Collect(AntigravityReader.Home,token,anchors);
                        if(reader.Last.files==0 && reader.Last.skipped>0)problem="folder";
                    }
                    ActivityDatum item;
                    while(queue.TryDequeue(out item)){
                        token.ThrowIfCancellationRequested();
                        ActivityJournal.Append(p.dir,item,token);
                    }
                    long now=ActivityJournal.Now;
                    var events=ActivityJournal.Read(p.dir,a,now);
                    received=a.hooks && events.Any(e=>e.origin=="ag-hook" && e.state=="post");
                    AntigravityLinks links=null;
                    if(p.google && a.local && a.hooks){
                        try{links=AntigravityLinks.Load(p.dir,events);}
                        catch(Exception){reader.Last.cacheError=true;}
                    }
                    var items=PartnerMatch.Build(local.Concat(events),a,now,start,out signal,links);
                    if(p.google && a.local){
                        if(a.summaries)reader.Last.summaries=AntigravitySummary.Apply(AntigravityReader.Home,items,token);
                        if(links!=null){
                            if(reader.Last.pending>0)links.NotSaved();
                            else try{links.Commit(p.dir,items,events,a,token);}
                            catch(OperationCanceledException){throw;}
                            catch(Exception){links.NotSaved();reader.Last.cacheError=true;}
                        }
                        reader.Last.Coverage(local,events,items,a,now);
                    }
                    return items;
                },token);
                if(token.IsCancellationRequested || closing || resourcesDisposed)return;
                p.setup=install;p.error=problem;p.received=received;p.rows=rows;p.stats=reader.Last;
                if(p.google)p.signal=signal!=null && signal.Fresh(ActivityJournal.Now)?signal:null;
                MonitorRules.Analyze(p.rows,p.Prefs,p.access.behavior);
                p.notices.Update(p.rows,problem!=null || (a.hooks && (install=="changed" || install=="blocked")),p.Prefs,ActivityJournal.Now);
            }catch(OperationCanceledException){}
            catch(Exception){
                if(!token.IsCancellationRequested){
                    p.error="read";p.signal=null;
                    p.notices.Update(p.rows,true,p.Prefs,ActivityJournal.Now);
                }
            }finally{
                if(!token.IsCancellationRequested && !closing && !resourcesDisposed){
                    // A post hook may be flushed before the transcript. Retry
                    // locally for a few seconds even if a file change was lost.
                    long now=ActivityJournal.Now;
                    var awaiting=p.google && a.local && a.hooks && p.rows.Any(r=>r.origin=="ag-hook" &&
                        r.link==null && r.at>now-5000 && (r.pairReason=="tail" || r.pairReason=="noLocal" || r.pairReason=="scanning"));
                    p.busy=false;p.next=now+(p.stats!=null && p.stats.pending>0?250:awaiting?750:10000);
                    PresentMonitor();UpdateMonitorWidget();
                }
            }
        }
        private void TickPartners(long now){
            if(agMonitor==null)return;
            foreach(var p in new[]{agMonitor,dsMonitor}){
                bool dirty=false;
                if(p.alert!=null && now>=p.until){p.alert=p.alertId=null;dirty=true;}
                if(!p.google){
                    var start=MonitorCall.RecentApiStart(now);
                    if(p.signal!=start){p.signal=start;dirty=true;}
                }
                if(p.signal!=null && !p.signal.Fresh(now)){p.signal=null;dirty=true;}
                if(dirty){PresentMonitor();UpdateMonitorWidget();}
                if(!p.access.Active)continue;
                if(!p.busy && (Interlocked.Exchange(ref p.changed,0)!=0 || now>=p.next || !p.pending.IsEmpty))ReadPartner(p);
                if(DateTime.UtcNow<monitorNextNotice)continue;
                var notice=p.notices.Take(p.Prefs,now);
                if(notice!=null)MonitorNotification(notice.kind,notice.id,false,p);
            }
        }
        private void CenterCommand(string raw,string value,bool embedded){
            if(!writable || agMonitor==null || raw==null || value==null || value.Length>8192)return;
            monitorOwner=embedded?this:monitorWindow;
            try{
                if(raw=="pop"){
                    if(new[]{"Codex","Antigravity","DeepSeek","all"}.Contains(value)){
                        ShowCenter(value);if(monitorCompact)SwitchMonitorSize();
                    }
                    return;
                }
                if(raw=="layout"){
                    var updated=new JavaScriptSerializer().Deserialize<CenterLayout>(value);
                    if(updated!=null && updated.Valid()){
                        InspectorHook.RequireSafe(LayoutPath);
                        LocalFiles.Save(LayoutPath,updated);layout=updated;
                    }
                    return;
                }
                var split=raw.Split('|');
                if(split.Length==1){if(raw!="compact" || !embedded)InspectorCommand(raw,value);return;}
                if(split.Length!=2)return;
                var p=split[0]=="Antigravity"?agMonitor:split[0]=="DeepSeek"?dsMonitor:null;
                if(p!=null && !p.google && split[1].StartsWith("key",StringComparison.Ordinal))LookupCommand(split[1],value);
                else if(p!=null)PartnerCommand(p,split[1],value);
            }catch(Exception){
                MessageBox.Show(monitorOwner,Loc.English?"Could not save monitor preferences.":"無法儲存監測偏好。",MonitorTitle);
            }finally{monitorOwner=null;glassDirty=true;}
        }
        private void PartnerCommand(Partner p,string command,string value){
            var a=p.access;
            var next=new ActivityAccess{days=a.days,behavior=a.behavior,local=a.local,hooks=a.hooks,paused=a.paused,prefs=a.prefs,statusLine=a.statusLine,summaries=a.summaries};
            try{
                switch(command){
                case "source":
                    if(value=="disconnect"){next.summaries=false;next.local=next.hooks=next.statusLine=next.paused=false;break;}
                    if(!new[]{"local","both","hooks"}.Contains(value) || (!p.google && value!="local"))return;
                    next.local=value!="hooks";if(!next.local)next.summaries=false;next.hooks=value!="local";next.paused=false;
                    string doc=p.google?
                        (next.local?"Read recent transcript metadata and CLI settings, and cache step counts, model labels, usage and read positions locally? Sources under "+AntigravityReader.Home+"? ":"")+
                        (next.hooks?"Allow approved Antigravity hooks to store metadata across conversations? Installation is separate. ":""):
                        "Record request settings, returned model and usage for future DeepSeek API calls made by QuotaDesk? No additional requests.";
                    string zh=p.google?
                        (next.local?"唯讀檢查桌面版、CLI、IDE 的近期步驟和 CLI 設定，並在本機快取步數、型號、用量與讀取進度？\n"+AntigravityReader.Home+"\n":"")+
                        (next.hooks?"允許 Antigravity Hooks 跨對話保存模型中繼資料？安裝需另行確認。":""):
                        "記錄之後由 QuotaDesk 發出的 DeepSeek API 請求設定、回傳型號及用量？不會額外發送請求。";
                    if(!ApproveInspector(doc+"\nNo prompts, answers or keys are stored.\n"+p.dir,zh+"\n不保存提示詞、回答或金鑰。\n"+p.dir))return;
                    break;
                case "summaries":
                    if(!p.google || !a.local || (value!="true" && value!="false"))return;
                    if(value=="true" && !ApproveInspector(
                        "Read local Antigravity conversation titles, project labels, parent links and activity in memory? Titles stay in memory. Only hashed project and workspace IDs are cached. No database writes or network requests.",
                        "在記憶體中唯讀檢視 Antigravity 對話標題、專案名稱、父子關係和活動狀態？標題只在記憶體顯示，快取僅保存專案與工作區的雜湊識別碼。不寫入資料庫，也不連網。"))return;
                    next.summaries=value=="true";break;
                case "refresh":ReadPartner(p);return;
                case "test":if(p.Prefs.level>0)MonitorNotification("test",null,true,p);return;
                case "dismiss":p.alert=p.alertId=null;UpdateMonitorWidget();return;
                case "preferences":
                    var updated=new JavaScriptSerializer().Deserialize<MonitorPrefs>(value);
                    if(updated==null || !updated.Valid())return;
                    if(!a.summaries)updated.widgetTitle=false;
                    next.prefs=updated;break;
                case "days":
                    int days;if(!int.TryParse(value,out days) || !new[]{1,3,7,14,30}.Contains(days))return;
                    next.days=days;break;
                case "pause":case "behavior":case "statusLine":
                    if((value!="true" && value!="false") || (!a.hooks && !a.local))return;
                    if(command=="pause")next.paused=value=="true";
                    else if(command=="behavior")next.behavior=value=="true";
                    else{
                        if(!p.google)return;
                        next.statusLine=value=="true";
                    }
                    break;
                case "install":
                    if(!p.google || !a.hooks || !a.Active)return;
                    bool existing=p.Hooks.Status()=="existing";
                    if(!ApproveInspector((existing?"Install receiver only and preserve your hooks file? Merge the shown entry manually.":"Install this receiver and create user-level PreInvocation and PostInvocation hooks? They run across local sessions, including while QuotaDesk is closed.")+"\n"+p.Hooks.FileName+"\n"+p.dir,
                        (existing?"僅安裝接收器並保留自訂設定？請手動合併顯示的項目。":"安裝接收器並建立使用者層級的呼叫前後 Hooks？適用各本機工作階段，關閉 QuotaDesk 後仍可能執行。")+"\n"+p.Hooks.FileName+"\n"+p.dir))return;
                    p.Hooks.Install(existing);ReadPartner(p);return;
                case "remove":
                    if(!p.google || !ApproveInspector("Remove only the unchanged QuotaDesk hooks?","僅移除未被修改的 QuotaDesk Hooks？"))return;
                    p.Hooks.Remove();next.hooks=false;break;
                case "clear":
                    if(!ApproveInspector("Clear this monitor cache? Original transcripts remain untouched.","清除此監測快取？保留原始紀錄。"))return;
                    break;
                default:return;
                }
                if(!next.summaries && next.prefs.widgetTitle)next.prefs=next.prefs.WithoutTitle();
                using(ActivityJournal.Lock(p.dir)){
                    LocalFiles.Save(Path.Combine(p.dir,"access.json"),next);
                    if(command!="preferences")p.stop.Cancel();
                    if(p.google && (command=="clear" || command=="days" || command=="behavior" || !next.local))
                        AntigravityReader.Clear(p.dir);
                    if(p.google && (command=="clear" || !next.local || !next.hooks || command=="days")){
                        var receipts=Path.Combine(p.dir,AntigravityLinks.FileName);
                        InspectorHook.RequireSafe(receipts);File.Delete(receipts);
                    }
                    string cache=Path.Combine(p.dir,ActivityJournal.Cache);
                    if(command=="clear"){File.Delete(cache);p.stop.Cancel();}
                    else if(File.Exists(cache) && (command=="days" || (p.google &&
                        (command=="behavior" || command=="source" || command=="remove" || command=="summaries")))){
                        var remaining=ActivityJournal.Read(p.dir,next,ActivityJournal.Now);
                        if(p.google)remaining=remaining.Select(AntigravityLinks.Original).ToArray();
                        LocalFiles.Save(cache,remaining);
                    }
                }
                p.access=next;p.error=null;
                if(command=="preferences"){
                    p.notices=new MonitorAlerts();p.alert=p.alertId=null;
                    MonitorRules.Analyze(p.rows,p.Prefs,next.behavior);p.notices.Update(p.rows,false,p.Prefs,ActivityJournal.Now);
                }else{
                    p.Reset(false);ReadPartner(p);
                    if(next.Active)monitorClock.Start();
                }
                UpdateMonitorWidget();
            }catch(Exception){p.error=command=="install" || command=="remove"?"install":"settings";}
        }
    }
}
