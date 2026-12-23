using System;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed partial class Dashboard
    {
        [DataContract]
        private sealed class MonitorPosition
        {
            [DataMember] public int X,Y,W,H,FullWidth,FullHeight;
            [DataMember] public bool Compact;
        }

        private Form monitorWindow;
        private GlassBrowser monitorView;
        private ToolStripMenuItem monitorEntry;
        private bool monitorBalloon,monitorCompact;
        private Size monitorFullSize;
        private Icon monitorIcon;
        private System.Windows.Forms.Timer monitorClock;
        private FileSystemWatcher monitorLocalWatch,monitorHookWatch;
        private long monitorChange;
        private MonitorAlerts monitorAlerts=new MonitorAlerts();
        private DateTime badgeUntil,monitorNextNotice;
        private string badgeKind,monitorAlertId;
        private int monitorVersion;
        private MonitorPrefs PreferencesForMonitor {get{return inspectorOptions!=null && inspectorOptions.Monitor!=null?
            inspectorOptions.Monitor:new MonitorPrefs();}}

        private string MonitorTitle {get{return CurrentDisplay().Language=="zh-TW"?"監測中心":"Model Monitor";}}

        private void StartMonitor()
        {
            if(monitorEntry!=null)return;
            monitorEntry=new ToolStripMenuItem(MonitorTitle,null,(s,e)=>OpenMonitor());
            trayMenu.Items.Insert(1,monitorEntry);
            // Monitoring is independent of the dashboard WebView, including
            // when launched directly and when an unrelated dialog is open.
            monitorClock=new System.Windows.Forms.Timer{Interval=650};
            monitorClock.Tick+=(s,e)=>{
                if(closing || resourcesDisposed)return;
                try{MonitorTick();}catch(Exception){inspectorError="read";}
            };
            StartPartners();
            EnterInspector();
        }
        private void StopMonitor()
        {
            if(monitorClock!=null){monitorClock.Dispose();monitorClock=null;}
            StopPartners();
            LeaveInspector();
            if(monitorWindow!=null && !monitorWindow.IsDisposed){
                RememberWindow(monitorWindow);monitorWindow.Dispose();
            }
            monitorView=null;monitorWindow=null;
            if(monitorIcon!=null){monitorIcon.Dispose();monitorIcon=null;}
            if(monitorEntry!=null && !trayMenu.IsDisposed)trayMenu.Items.Remove(monitorEntry);
            if(monitorEntry!=null)monitorEntry.Dispose();
            monitorEntry=null;
        }
        private string MonitorBoundsFile {get{return Path.Combine(InspectorDirectory,"window.json");}}
        private void RememberWindow(Form window)
        {
            var bounds=window.WindowState==FormWindowState.Normal?window.Bounds:window.RestoreBounds;
            try{
                InspectorHook.RequireSafe(MonitorBoundsFile);
                LocalFiles.Save(MonitorBoundsFile,new MonitorPosition{X=bounds.X,Y=bounds.Y,W=bounds.Width,H=bounds.Height,
                    Compact=monitorCompact,FullWidth=monitorFullSize.Width,FullHeight=monitorFullSize.Height});
            }catch(Exception){ /* The last position is optional. */ }
        }
        private void SizeMonitor(Form window,Rectangle area,Point origin,Size desired)
        {
            double scale=GlassWidget.WindowScale(window);
            window.MinimumSize=Size.Empty;
            window.MaximizeBox=!monitorCompact;
            window.MinimumSize=new Size(Math.Min(area.Width,(int)((monitorCompact?308:360)*scale)),
                Math.Min(area.Height,(int)((monitorCompact?238:514)*scale)));
            if(desired.Width>0 && desired.Height>0){
                window.Size=new Size(Math.Min(desired.Width,area.Width),Math.Min(desired.Height,area.Height));
            }else window.ClientSize=new Size((int)((monitorCompact?342:490)*scale),(int)((monitorCompact?208:612)*scale));
            window.Size=new Size(Math.Min(window.Width,area.Width),Math.Min(window.Height,area.Height));
            window.Location=FloatingForm.FitToScreen(origin,window.Size,area);
        }

        private void SwitchMonitorSize()
        {
            var window=monitorWindow;
            if(window==null || window.IsDisposed)return;
            if(window.WindowState!=FormWindowState.Normal)window.WindowState=FormWindowState.Normal;
            if(!monitorCompact)monitorFullSize=window.Size;
            monitorCompact=!monitorCompact;
            SizeMonitor(window,Screen.FromControl(window).WorkingArea,window.Location,monitorCompact?Size.Empty:monitorFullSize);
        }

        internal void OpenMonitor(){ShowCenter("all");}
        internal void ShowCenter(string provider,string detail=null)
        {
            centerProvider=provider;centerDetail=detail;centerOpen++;
            if(closing || resourcesDisposed)return;
            if(!writable){Reveal();return;}
            StartMonitor();
            if(monitorWindow!=null && !monitorWindow.IsDisposed){
                if(monitorWindow.WindowState==FormWindowState.Minimized)monitorWindow.WindowState=FormWindowState.Normal;
                if(detail!=null && monitorCompact)SwitchMonitorSize();
                monitorWindow.Show();monitorWindow.Activate();PresentMonitor();return;
            }
            if(monitorIcon==null && Environment.OSVersion.Platform==PlatformID.Win32NT){
                try{
                    var path=Path.Combine(Application.StartupPath,"Tools","AntigravityCheck.exe");
                    if(File.Exists(path))monitorIcon=System.Drawing.Icon.ExtractAssociatedIcon(path);
                }
                catch(Exception){ /* The main icon remains available for custom builds. */ }
            }
            var window=new Form{Text=MonitorTitle+" · "+Program.DisplayVersion,
                Icon=monitorIcon??Icon,BackColor=Ui.Dark?Color.FromArgb(17,32,62):Color.FromArgb(232,243,255),
                StartPosition=FormStartPosition.Manual,AutoScaleMode=AutoScaleMode.None,ShowInTaskbar=true};
            monitorWindow=window;
            MonitorPosition saved=null;
            try{InspectorHook.RequireSafe(MonitorBoundsFile);saved=LocalFiles.Load<MonitorPosition>(MonitorBoundsFile);}catch(Exception){}
            var area=saved==null?Screen.FromControl(this).WorkingArea:Screen.FromPoint(new Point(saved.X,saved.Y)).WorkingArea;
            window.Location=area.Location;
            monitorCompact=saved!=null && saved.Compact && detail==null;
            monitorFullSize=saved==null?Size.Empty:new Size(saved.FullWidth,saved.FullHeight);
            SizeMonitor(window,area,saved==null?area.Location:new Point(saved.X,saved.Y),
                saved==null?Size.Empty:new Size(saved.W,saved.H));
            if(saved==null)window.Location=new Point(area.Left+(area.Width-window.Width)/2,area.Top+(area.Height-window.Height)/2);
            window.TopMost=PreferencesForMonitor.pin;
            var view=new GlassBrowser(false,(action,value,extra,project)=>{
                if(closing || window.IsDisposed || window!=monitorWindow)return;
                if(action=="ready"){PresentMonitor();return;}
                if(action=="inspect")window.BeginInvoke((Action)(()=>{
                    if(!closing && window==monitorWindow && window.Enabled && !window.IsDisposed){
                        CenterCommand(value,extra,false);PresentMonitor();
                    }
                }));
            },ex=>{
                if(window==monitorWindow && !closing){
                    window.Close();
                    DashboardTip(4000,MonitorTitle,Loc.English?"Check Microsoft Edge WebView2 Runtime.":"請檢查 Microsoft Edge WebView2 執行階段。",ToolTipIcon.Warning);
                }
            });
            monitorView=view;window.Controls.Add(view);
            window.Shown+=(s,e)=>{Ui.StyleTitleBar(window);view.Start(store.DirectoryPath);};
            // WebView2 performs normal resizing. Only resuming a hidden window needs a new snapshot.
            bool minimized=false;
            window.Resize+=(s,e)=>{
                if(window.IsDisposed || !view.Loaded || minimized==(window.WindowState==FormWindowState.Minimized))return;
                minimized=window.WindowState==FormWindowState.Minimized;
                view.SetIdle(minimized);
                if(!minimized)PresentMonitor();
            };
            window.FormClosed+=(s,e)=>{
                RememberWindow(window);
                if(monitorWindow==window){monitorWindow=null;monitorView=null;}
            };
            window.Show();window.Activate();RefreshInspector(true);
        }
        private void PresentMonitor()
        {
            if(page=="monitor")glassDirty=true;
            if(monitorView==null || monitorView.IsDisposed || !monitorView.Loaded ||
               monitorWindow.WindowState==FormWindowState.Minimized || closing)return;
            if(Math.Abs(monitorWindow.Opacity-layout.opacity/100.0)>.005)monitorWindow.Opacity=layout.opacity/100.0;
            if(monitorWindow.TopMost!=PreferencesForMonitor.pin)monitorWindow.TopMost=PreferencesForMonitor.pin;
            var title=MonitorTitle+" · "+Program.DisplayVersion;
            if(monitorWindow.Text!=title)monitorWindow.Text=title;
            var d=CurrentDisplay();
            monitorView.UpdateState(new{center=CenterSnapshot(false),dark=Ui.WindowsDark("AppsUseLightTheme"),
                pref=new{theme=d.Theme??"",lang=d.Language??"en",font=d.Typeface??"",motion=d.MotionEnabled,
                    glass=d.GlassFinish??(d.GlassEnabled?"balanced":"lite")}});
        }
        private FileSystemWatcher WatchInspector(string dir,string pattern,bool recursive)
        {
            if(!InspectorHook.SafePath(dir) || !Directory.Exists(dir))return null;
            FileSystemWatcher watcher=null;
            try{
                watcher=new FileSystemWatcher(dir,pattern){IncludeSubdirectories=recursive,
                    NotifyFilter=NotifyFilters.LastWrite|NotifyFilters.Size|NotifyFilters.FileName};
                FileSystemEventHandler signal=(s,e)=>Interlocked.Exchange(ref monitorChange,1);
                watcher.Changed+=signal;watcher.Created+=signal;watcher.Deleted+=signal;
                watcher.Renamed+=(s,e)=>Interlocked.Exchange(ref monitorChange,1);
                watcher.EnableRaisingEvents=true;
                return watcher;
            }catch(Exception){if(watcher!=null)watcher.Dispose();return null;}
        }
        private void WatchMonitorSources()
        {
            if(inspectorOptions.Folder!=null && monitorLocalWatch==null)
                monitorLocalWatch=WatchInspector(inspectorOptions.Folder,"rollout-*.jsonl",true);
            if(inspectorOptions.Hooks && monitorHookWatch==null)
                monitorHookWatch=WatchInspector(InspectorDirectory,InspectorHook.Cache,false);
        }
        private void MonitorTick()
        {
            var now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            TickPartners(now);
            if(monitorSignal!=null && !monitorSignal.Fresh(now)){
                monitorSignal=null;PresentMonitor();UpdateMonitorWidget();
            }
            if(badgeKind!=null && DateTime.UtcNow>=badgeUntil){
                badgeKind=null;monitorAlertId=null;PresentMonitor();UpdateMonitorWidget();
            }
            if(inspectorOptions==null || !inspectorOptions.Active){
                if(badgeKind==null && !PartnersActive())monitorClock.Stop();
                return;
            }
            bool timed=DateTime.UtcNow>=inspectorNext;
            if(inspectorJob==null && (Interlocked.Exchange(ref monitorChange,0)!=0 || timed))RefreshInspector(true);
            if(DateTime.UtcNow<monitorNextNotice)return;
            var notice=monitorAlerts.Take(PreferencesForMonitor,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            if(notice!=null)MonitorNotification(notice.kind,notice.id,false);
        }
        private void UpdateMonitorWidget()
        {
            if(!closing && widget!=null && widget.Visible)widget.Present(GlassState(true));
        }
        private object MonitorBadge()
        {
            if(inspectorOptions==null || !PreferencesForMonitor.widget ||
                (!inspectorOptions.Hooks && inspectorOptions.Folder==null))return null;
            var r=inspectorItems.FirstOrDefault();
            string state=inspectorOptions.Paused?"paused":inspectorError!=null?"offline":MonitorRules.State(r);
            var prefs=PreferencesForMonitor;
            if(state=="conflict" && (prefs.level==0 || !prefs.alerts.Contains("conflict")))state="empty";
            return new{state=state,signal=monitorSignal,
                    context=MonitorRules.WidgetContext(inspectorItems,inspectorOptions.Summaries && prefs.widgetTitle),
                    parameters=r==null?null:r.parameters,link=r==null?null:r.link,
                    startParameters=MonitorRules.StartParameters(monitorSignal,prefs,inspectorItems),kind=badgeKind,level=prefs.level,at=r==null?0:r.at,
                model=r==null?null:r.request??r.turnModel,effort=r==null?null:r.effort};
        }
        [DllImport("shell32.dll")]
        private static extern int SHQueryUserNotificationState(out int state);
        private static bool MonitorFullScreen()
        {
            try{
                int state;
                return SHQueryUserNotificationState(out state)==0 && (state==2 || state==3 || state==4);
            }catch(Exception){return false;}
        }
        private void MonitorNotification(string kind,string id,bool test,Partner partner=null)
        {
            var prefs=partner==null?PreferencesForMonitor:partner.Prefs;
            if(!test && (prefs.level==0 || prefs.Muted(DateTime.Now) || (prefs.fullscreen && MonitorFullScreen())))return;
            var row=(partner==null?inspectorItems:partner.rows).FirstOrDefault(x=>x.id==id);
            if(partner==null){badgeKind=kind;monitorAlertId=id;badgeUntil=DateTime.UtcNow.AddSeconds(25);}
            else{partner.alert=kind;partner.alertId=id;partner.until=ActivityJournal.Now+25000;}
            monitorClock.Start();UpdateMonitorWidget();PresentMonitor();
            if(prefs.level<2)return;
            int i=Array.IndexOf(MonitorPrefs.Types,kind);
            var labels=Loc.English?
                new[]{"Request sources disagree","Outside expected settings","Request model changed","Lower effort","Higher effort","Effort changed","Context window shrank","Lower reasoning token count","Longer response time","Source unavailable","Source restored","Request incomplete","Retry","Cache hits decreased","More errors","Subagent activity","Slower first response","Shorter thinking field"}:
                new[]{"請求來源有差異","與預期設定不同","請求型號變更","思考強度降低","思考強度提高","思考模式變更","上下文容量縮小","推理 Token 變少","回覆耗時增加","資料來源無法使用","資料來源已恢復","請求未完成","重試","快取命中率下降","錯誤率升高","子代理活動","首次回應變慢","思考欄位字數持續減少"};
            string label=test?(Loc.English?"Test notification":"測試通知"):labels[i];
            if(row!=null && row.effortSource=="model-tier" && (kind=="down" || kind=="up" || kind=="change"))
                label=Loc.English?"Model tier changed":"模型檔位變化";
            string details=row==null?(Loc.English?"Open Model Monitor for details.":"開啟監測中心查看詳情。"):
                String.Join(" · ",new[]{row.request??row.turnModel,row.effort,row.thread.Substring(0,6)}.Where(x=>x!=null));
            balloonTarget=partner==null?"Codex":partner.name;balloonRow=id;
            monitorBalloon=true;monitorNextNotice=DateTime.UtcNow.AddSeconds(5);
            tray.ShowBalloonTip(5000,balloonTarget+" · "+label,details,kind=="conflict"?ToolTipIcon.Warning:ToolTipIcon.Info);
            if(prefs.level==3 && prefs.volume>0 && prefs.tone>0)PlayMonitorTone(prefs.tone,prefs.volume);
        }
        private static void PlayMonitorTone(int tone,int volume)
        {
            // Render a short local chime. Do not change the system mixer.
            Task.Run(()=>{
                try{
                    using(var stream=new MemoryStream())
                    using(var writer=new BinaryWriter(stream)){
                        const int rate=16000,count=6400;
                        writer.Write(0x46464952);writer.Write(36+2*count);writer.Write(0x45564157);
                        writer.Write(0x20746D66);writer.Write(16);writer.Write((short)1);writer.Write((short)1);
                        writer.Write(rate);writer.Write(rate*2);writer.Write((short)2);writer.Write((short)16);
                        writer.Write(0x61746164);writer.Write(count*2);
                        for(int n=0;n<count;n++){
                            double hz=tone==1?660:n<3200?550:825;
                            double envelope=Math.Sin(Math.PI*(tone==1?n:n%3200)/(tone==1?count:3200));
                            writer.Write((short)(volume*120*envelope*Math.Sin(2*Math.PI*hz*n/rate)));
                        }
                        stream.Position=0;
                        using(var player=new System.Media.SoundPlayer(stream))player.PlaySync();
                    }
                }catch(Exception){}
            });
        }
    }
}
