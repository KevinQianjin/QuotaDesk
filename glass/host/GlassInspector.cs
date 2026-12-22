using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed partial class Dashboard
    {
        private string InspectorDirectory { get {return Path.Combine(store.DirectoryPath,"Inspector");} }
        private string InspectorSessionsPath { get {return data.CodexFolder??CodexUsage.DefaultFolder();} }
        private InspectorSetup HookSetup()
        {
            return new InspectorSetup(InspectorDirectory,Path.GetDirectoryName(CodexUsage.DefaultFolder()));
        }
        private InspectorOptions inspectorOptions;
        private InspectorSessions inspectorReader;
        private CodexSummary.Status inspectorSummary;
        private InspectorMatch.Record[] inspectorItems=new InspectorMatch.Record[0];
        private CancellationTokenSource inspectorJob;
        private DateTime inspectorNext;
        private string inspectorError,inspectorSetup;
        private long inspectorLast,monitorStarted;
        private InspectorMatch.StartSignal monitorSignal;
        private bool inspectorHaveHooks,monitorGap;
        private object InspectorSnapshot()
        {
            var prefs=inspectorOptions??new InspectorOptions();
            var setup=HookSetup();
            return new{
                local=prefs.Folder!=null,hooks=prefs.Hooks,behavior=prefs.Behavior,days=prefs.RetainDays,
                prefs=PreferencesForMonitor,alert=badgeKind,alertId=monitorAlertId,version=monitorVersion,gap=monitorGap,
                platform="Codex",summaries=prefs.Summaries,summaryInfo=inspectorSummary,paused=prefs.Paused,folder=prefs.Folder??InspectorSessionsPath,cache=InspectorDirectory,
                file=setup.FileName,setup=inspectorSetup??"absent",snippet=prefs.Hooks?setup.Snippet:null,
                busy=inspectorJob!=null,last=inspectorLast,error=inspectorError,received=inspectorHaveHooks,rows=inspectorItems,signal=monitorSignal,compact=false
            };
        }

        private void LeaveInspector()
        {
            if(monitorLocalWatch!=null){monitorLocalWatch.Dispose();monitorLocalWatch=null;}
            if(monitorHookWatch!=null){monitorHookWatch.Dispose();monitorHookWatch=null;}
            monitorSignal=null;monitorAlerts=new MonitorAlerts();monitorGap=false;badgeKind=null;monitorAlertId=null;
            if(inspectorJob!=null)inspectorJob.Cancel();
            inspectorJob=null;inspectorReader=null;inspectorSummary=null;inspectorItems=new InspectorMatch.Record[0];
            inspectorHaveHooks=false;inspectorSetup=null;inspectorError=null;inspectorLast=0;
            inspectorNext=DateTime.MinValue;
        }
        private void EnterInspector()
        {
            LeaveInspector();
            monitorStarted=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            try{
                InspectorHook.RequireSafe(Path.Combine(InspectorDirectory,"settings.json"));
                inspectorOptions=InspectorOptions.Read(InspectorDirectory);
                if(inspectorOptions.Monitor!=null && !inspectorOptions.Monitor.Valid())inspectorOptions.Monitor=null;
                if(!inspectorOptions.Paused && (inspectorOptions.Hooks || inspectorOptions.Folder!=null) && !inspectorOptions.Active)
                    inspectorOptions.Paused=true;
                monitorClock.Enabled=inspectorOptions.Active || PartnersActive();
                RefreshInspector(true);
            }catch(Exception){inspectorOptions=null;inspectorError="settings";monitorClock.Enabled=PartnersActive();}
        }
        private async void RefreshInspector(bool force)
        {
            if(inspectorOptions==null || inspectorJob!=null || closing || resourcesDisposed)return;
            var prefs=inspectorOptions;
            if(!force && (DateTime.UtcNow<inspectorNext || !prefs.Active))return;
            string folder=prefs.Folder,dir=InspectorDirectory;
            var setup=HookSetup();
            if(!prefs.Active && !prefs.Hooks && !File.Exists(Path.Combine(dir,InspectorHook.Helper)))return;
            if(prefs.Active)WatchMonitorSources();
            if(inspectorReader==null)inspectorReader=new InspectorSessions(prefs.Summaries);
            var reader=inspectorReader;
            var job=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            var token=job.Token;
            inspectorJob=job;
            string error=null,install=null;
            var monitor=PreferencesForMonitor;
            bool received=false;
            var started=monitorStarted;
            InspectorMatch.StartSignal signal=null;
            CodexSummary.Status summary=null;
            try{
                var result=await Task.Run(()=>{
                    var entries=new List<InspectionEvent>();
                    HookSample[] hooks=new HookSample[0];
                    if(prefs.Hooks || File.Exists(Path.Combine(dir,InspectorHook.Helper)))install=setup.Status();
                    if(folder!=null && prefs.Active){
                        try{entries=reader.Collect(folder,token);}
                        catch(DirectoryNotFoundException){error="missing";}
                        catch(IOException){error="folder";}
                        catch(UnauthorizedAccessException){error="folder";}
                        catch(InvalidDataException){error="folder";}
                    }
                    token.ThrowIfCancellationRequested();
                    if(prefs.Hooks && prefs.Active){
                        try{hooks=InspectorHook.Read(dir,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),prefs.RetainDays);}
                        catch(Exception){error="samples";}
                        received=Array.Exists(hooks,h=>!h.Before);
                    }
                    long checkedAt=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    signal=InspectorMatch.RecentStart(prefs,entries,hooks,started,checkedAt);
                    long since=checkedAt-prefs.RetainDays*86400000L;
                    var rows=InspectorMatch.Build(prefs,entries,hooks).Where(r=>r.at>=since).ToArray();
                    if(prefs.Active && prefs.Summaries && folder!=null && error==null){
                        try{summary=reader.Summaries.Apply(folder,rows,entries,token);}
                        catch(OperationCanceledException){throw;}
                        catch(Exception){summary=new CodexSummary.Status{index="unavailable",database="unavailable"};}
                    }
                    MonitorRules.Analyze(rows,monitor,prefs.Behavior);
                    return rows;
                },token);
                if(!token.IsCancellationRequested && inspectorJob==job){
                    // Changing alert preferences doesn't restart an in-flight disk read.
                    monitor=PreferencesForMonitor;
                    if(prefs.Monitor!=inspectorOptions.Monitor)MonitorRules.Analyze(result,monitor,prefs.Behavior);
                    inspectorSummary=summary;inspectorError=error;inspectorItems=result;inspectorSetup=install;
                    inspectorLast=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();inspectorHaveHooks=received;
                    monitorSignal=signal!=null && signal.Fresh(inspectorLast)?signal:null;
                }
            }catch(OperationCanceledException){}
            catch(Exception){
                if(inspectorJob==job){
                    inspectorError="read";inspectorSummary=null;monitorSignal=null;inspectorItems=new InspectorMatch.Record[0];inspectorHaveHooks=false;
                }
            }
            finally{
                job.Dispose();
                if(inspectorJob==job){
                    inspectorJob=null;inspectorNext=DateTime.UtcNow.AddSeconds(10);
                    if(!closing && !resourcesDisposed && monitorEntry!=null){
                        var now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                        var eligible=inspectorItems.Where(r=>!r.child && r.exact && r.at<now-30000 && r.at>now-900000).Take(3).ToArray();
                        monitorGap=prefs.Active && prefs.Hooks && folder!=null && eligible.Length==3 &&
                            (eligible.All(r=>r.hook==null) || eligible.All(r=>r.local==null));
                        bool offline=inspectorError!=null || monitorGap || (prefs.Hooks && (install=="blocked" || install=="changed"));
                        if(prefs.Active)monitorAlerts.Update(inspectorItems,offline,monitor,now);
                        PresentMonitor();
                        UpdateMonitorWidget();
                    }
                }
            }
        }
        private bool ApproveInspector(string en,string zh)
        {
            return MessageBox.Show(monitorOwner??monitorWindow??this,Loc.English?en:zh,MonitorTitle,
                MessageBoxButtons.OKCancel,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)==DialogResult.OK;
        }
        private void InspectorCommand(string command,string value)
        {
            if(!writable || (monitorOwner==null && monitorWindow==null))return;
            if(command=="compact"){SwitchMonitorSize();return;}
            if(inspectorOptions==null){
                if(command=="refresh")EnterInspector();
                return;
            }
            var old=inspectorOptions;
            var prefs=old.Copy();
            var dir=InspectorDirectory;var setup=HookSetup();
            try{
                switch(command){
                case "refresh":RefreshInspector(true);return;
                case "test":
                    if(PreferencesForMonitor.level==0)return;
                    MonitorNotification("test",null,true);return;
                case "dismiss":badgeKind=null;monitorAlertId=null;UpdateMonitorWidget();return;
                case "preferences":
                    if(value.Length>8192)return;
                    var updated=new JavaScriptSerializer().Deserialize<MonitorPrefs>(value);
                    if(updated==null || !updated.Valid())return;
                    if(!prefs.Summaries)updated.widgetTitle=false;
                    prefs.Monitor=updated;break;
                case "summaries":
                    if(old.Folder==null || (value!="true" && value!="false"))return;
                    if(value=="true" && !ApproveInspector(
                        "Read conversation titles, project labels and agent relationships from local Codex sessions, session_index.jsonl and state_*.sqlite? These names stay in memory. The widget has a separate title switch.",
                        "唯讀檢視本機 Codex 工作階段、session_index.jsonl 和 state_*.sqlite 的對話標題、專案名稱及代理關係？名稱只保留在記憶體，懸浮窗標題需另外開啟。"))return;
                    prefs.Summaries=value=="true";break;
                case "days":
                    if(!new[]{"1","3","7","14","30"}.Contains(value))return;
                    prefs.Days=int.Parse(value);break;
                case "upgrade":
                    if(!prefs.Hooks || setup.Status()!="upgrade" ||
                       !ApproveInspector("Update the known QuotaDesk 4.1.1 hook receiver? Codex settings stay unchanged.",
                         "更新已識別的 QuotaDesk 4.1.1 Hooks 接收程式？Codex 設定會保留。"))return;
                    setup.Upgrade();break;
                case "source":
                    if(value!="local" && value!="both" && value!="hooks" && value!="disconnect" && value!="browse")return;
                    bool useLocal=value=="local" || value=="both" || value=="browse";
                    prefs.Hooks=value=="hooks" || value=="both" || (value=="browse" && old.Hooks);
                    prefs.Folder=useLocal?old.Folder??InspectorSessionsPath:null;
                    if(value=="browse"){
                        using(var picker=new FolderBrowserDialog{SelectedPath=InspectorSessionsPath,ShowNewFolderButton=false,
                            Description=Loc.English?"Choose the Codex sessions folder":"選擇 Codex 的 sessions 資料夾"}){
                            if(picker.ShowDialog(monitorOwner??monitorWindow??this)!=DialogResult.OK)return;
                            InspectorHook.RequireSafe(picker.SelectedPath);
                            prefs.Folder=CodexUsage.SessionsFolder(picker.SelectedPath);
                        }
                    }
                    if(prefs.Folder!=null){
                        InspectorHook.RequireSafe(prefs.Folder);
                        if(!String.Equals(Path.GetFileName(prefs.Folder),"sessions",StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException();
                    }
                    if(value!="disconnect"){
                        string en=(useLocal?"Read local Codex session metadata in this folder, including other Codex clients that share it?\n"+prefs.Folder+"\n\n":"")+
                            (prefs.Hooks?"Allow approved Codex hooks across sessions to store up to 512 metadata events locally? No prompts or answers are saved. Hooks run even when QuotaDesk is closed. Hook installation is a separate step.\n"+dir:"");
                        string zh=(useLocal?"唯讀存取此資料夾的 Codex 工作階段中繼資料？範圍包括共用資料夾的其他 Codex 用戶端。\n"+prefs.Folder+"\n\n":"")+
                            (prefs.Hooks?"允許已獲信任的 Codex Hooks 在本機保存最多 512 筆事件？涵蓋同一使用者的各工作階段，不保存提示詞及回覆內容。關閉 QuotaDesk 後仍會執行。安裝需另行確認。\n"+dir:"");
                        if(!ApproveInspector(en.Trim(),zh.Trim()))return;
                        if(old.Folder==null && !old.Hooks)prefs.Behavior=true;
                        prefs.Official=true;
                    }else{prefs.Official=false;prefs.Behavior=false;}
                    if(prefs.Folder!=old.Folder)prefs.Summaries=false;
                    prefs.Paused=false;
                    break;
                case "behavior":case "pause":
                    if((value!="true" && value!="false") || (old.Folder==null && !old.Hooks))return;
                    if(command=="behavior"){prefs.Behavior=value=="true";prefs.Official=true;}
                    if(command=="pause"){prefs.Paused=value=="true";prefs.Official=true;}
                    break;
                case "install":
                    if(!prefs.Hooks || !prefs.Active)return;
                    bool manual=setup.Status()=="existing";
                    if(!ApproveInspector((manual?"Install the helper only? Your existing hooks file will stay unchanged. Merge the displayed entries manually.":"Install the local helper and create this user hooks file if missing?")+
                        "\n"+setup.FileName+"\n"+Path.Combine(dir,InspectorHook.Helper)+"\n\nReview both commands in Codex Settings → Hooks. Follow your organization's policy.",
                        (manual?"僅安裝接收程式？現有設定檔將保留。請手動合併顯示的項目。":"安裝本機接收程式並在檔案不存在時建立以下使用者設定檔？")+
                        "\n"+setup.FileName+"\n"+Path.Combine(dir,InspectorHook.Helper)+"\n\n請遵守組織政策，並在 Codex 的「設定 → Hooks」審閱兩個指令。"))return;
                    setup.Install(manual);break;
                case "remove":
                    if(!ApproveInspector("Remove only the unchanged QuotaDesk hook configuration and helper?\n"+setup.FileName,
                       "僅移除內容未變更的 QuotaDesk Hooks 設定檔與接收程式？\n"+setup.FileName))return;
                    setup.Remove();prefs.Hooks=false;
                    if(prefs.Folder==null){prefs.Official=false;prefs.Behavior=false;prefs.Paused=false;}
                    break;
                case "clear":
                    if(!ApproveInspector("Clear cached hook events? Original Codex session files are untouched. Local history can appear again on refresh.",
                        "清除快取的 Hooks 事件？原始 Codex 工作階段檔不會變更，重新整理後本機記錄仍可顯示。"))return;
                    using(InspectorHook.Lock(dir))File.Delete(Path.Combine(dir,InspectorHook.Cache));
                    break;
                default:return;
                }
                if(!prefs.Summaries && prefs.Monitor!=null && prefs.Monitor.widgetTitle){
                    prefs.Monitor=prefs.Monitor.WithoutTitle();
                }
                using(InspectorHook.Lock(dir)){
                    if(command=="days" && File.Exists(Path.Combine(dir,InspectorHook.Cache)))
                        LocalFiles.Save(Path.Combine(dir,InspectorHook.Cache),InspectorHook.Read(dir,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),prefs.RetainDays));
                    LocalFiles.Save(Path.Combine(dir,"settings.json"),prefs);
                }
                monitorVersion++;glassDirty=true;
                if(command=="preferences"){
                    inspectorOptions=prefs;monitorAlerts=new MonitorAlerts();
                    badgeKind=null;monitorAlertId=null;
                    MonitorRules.Analyze(inspectorItems,prefs.Monitor,prefs.Behavior);
                    monitorAlerts.Update(inspectorItems,monitorGap || inspectorError!=null,prefs.Monitor,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                    Interlocked.Exchange(ref monitorChange,1);
                }else EnterInspector();
                UpdateMonitorWidget();
            }catch(Exception){
                inspectorError=command=="install" || command=="upgrade" || command=="remove"?"install":"settings";
            }
        }
    }
}
