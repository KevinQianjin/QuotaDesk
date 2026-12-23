using System;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed partial class Dashboard
    {
        private GlassBrowser glass;
        private GlassWidget widget;
        private bool widgetFailed,classicWork,awaitingGlass,glassOverlay;
        private Button backToGlass;
        private string page="home",lastGlassRevision;
        private bool glassDirty=true,lastActive,lastWorking,wasHidden;
        private DateTime glassCheck;
        private void GlassVisibility(object sender,EventArgs e)
        {
            if(closing || !GlassReady || classicWork)return;
            bool hidden=!Visible || WindowState==FormWindowState.Minimized;
            if(hidden==wasHidden)return;
            wasHidden=hidden;
            if(hidden){
                if(!glassOverlay && !GlassPanel.HasDialog && page!="settings" &&
                    (studio==null || studio.IsDisposed || (!studio.GlassHasInput && !studio.GlassBusy))){
                    glass.Hide();glass.SetIdle(true);
                }
            }else{
                glass.SetIdle(false);glass.Show();
                glassDirty=true;
                RefreshGlass(page);
            }
        }
        private void UpdateGlassTitle()
        {
            bool zh=CurrentDisplay().Language=="zh-TW";
            string title=page=="monitor"?(zh?"監測中心":"Model Monitor"):page=="settings"?(zh?"設定":"Settings"):page=="work"?(zh?"工作台":"Workspace"):
                page=="files"?(zh?"文件":"Files"):page=="studio"?(zh?"會議室":"Studio"):(zh?"額度總覽":"Overview");
            string caption=title+" · QuotaDesk "+Program.DisplayVersion;
            if(Text!=caption)Text=caption;
        }
        private readonly Timer glassClock=new Timer{Interval=750};
        private bool GlassReady {get{return glass!=null && glass.Loaded && !glass.IsDisposed;}}
        internal void InstallGlass()
        {
            if(!writable)return; // A damaged local record must still show the native recovery screen.
            GlassMaterial.ModernShell=true;
            GlassPanel.Root=store.DirectoryPath;
            GlassPanel.Preferences=()=>CurrentDisplay();
            Action hideWhileEditing=()=>{
                if(closing || IsDisposed || widget==null)return;
                if(GlassPanel.HasDialog)widget.Hide();
                else if(IsHandleCreated)BeginInvoke((Action)(()=>{if(!closing && !IsDisposed && !GlassPanel.HasDialog)SyncFloating();}));
            };
            GlassPanel.ModalChange+=hideWhileEditing;
            Disposed+=(s,e)=>{GlassPanel.ModalChange-=hideWhileEditing;GlassPanel.Preferences=null;GlassPanel.Root=null;};
            awaitingGlass=true;
            overview.StatusChanged+=now=>glassDirty=true;
            VisibleChanged+=GlassVisibility;Resize+=GlassVisibility;
            Activated+=(s,e)=>glassDirty=true;
            Shown+=(s,e)=>{
                try{
                    glass=new GlassBrowser(false,GlassCommand,GlassFailure);
                    Controls.Add(glass);glass.BringToFront();
                    glassClock.Tick+=(a,b)=>{
                        if(!GlassReady || closing || !Enabled)return;
                        try{
                            if(studio!=null && !studio.IsDisposed && !classicWork && studio.GlassActive && (page=="studio" || page=="work" || page=="files")){
                                if(studio.ShowDeferredPicker()){glassDirty=true;return;}
                                string next=studio.GlassNavigation(page);
                                if(next=="native"){AdvancedWorkspace();return;}
                                if(next=="tool"){
                                    studio.ReleaseGlassScene();studio.ShowGlassTool(this);
                                    if(!closing && GlassReady)GlassPage("work");
                                    return;
                                }
                                if(next!=null){GlassPage(next);return;}
                            }
                            RefreshGlass(null,true);
                        }catch(Exception ex){glass.Notice(Loc.Notice(RelayFiles.Scrub(ex.Message)));}
                    };
                    glass.Start(store.DirectoryPath);
                }catch(Exception ex){GlassFailure(ex);}
            };
            FormClosing+=(s,e)=>{
                if(!e.Cancel && studio!=null && !studio.IsDisposed && !studio.TopLevel){
                    studio.CancelGlassReview();studio.StoreGlassDraft();
                }
            };
        }
        private void GlassFailure(Exception ex)
        {
            if(closing)return;
            GlassMaterial.ModernShell=false;awaitingGlass=false;glassClock.Stop();
            System.Diagnostics.Trace.WriteLine("Glass host unavailable: "+ex.GetType().Name);
            if(glass!=null){glass.Dispose();glass=null;}
            if(widget!=null){widget.Dispose();widget=null;}
            if(studio!=null && !studio.IsDisposed && !studio.TopLevel){
                studio.CancelGlassReview();
                studio.GlassActive=false;studio.ReleaseGlassScene();studio.Hide();
                Controls.Remove(studio);studio.Dock=DockStyle.None;studio.TopLevel=true;
                studio.FormBorderStyle=FormBorderStyle.Sizable;
            }
            if(backToGlass!=null)backToGlass.Hide();
            Text=Program.WindowTitle;
            classicWork=false;overview.Show();overview.SetCovered(false);overview.BringToFront();SyncFloating();
            DashboardTip(4500,"QuotaDesk",Loc.English?"Classic view is active. Check Microsoft Edge WebView2 Runtime.":"目前使用經典介面。請檢查 Microsoft Edge WebView2 執行階段。",ToolTipIcon.Warning);
        }
        private void AttachStudio()
        {
            if(!studio.TopLevel)return;
            studio.Hide();studio.TopLevel=false;studio.FormBorderStyle=FormBorderStyle.None;
            studio.MinimumSize=Size.Empty;studio.Dock=DockStyle.Fill;
            Controls.Add(studio);studio.GlassActive=true;studio.Show();glass.BringToFront();
        }
        private void EnsureWorkspace()
        {
            if(studio!=null && !studio.IsDisposed){AttachStudio();return;}
            LoadRelay();
            studio=new GroupWorkspace(relay,(service,owner)=>ManageKey(service==Services.Kimi?kimi:deep,owner),
                allowMotion:CurrentDisplay().MotionEnabled && Ui.AllowsMotion());
            studio.RecordLocation=store;studio.ConnectionPage=ConnectionSettings;
            studio.DisplayPage=i=>ConfigureDisplay(false,null,i);
            AttachStudio();
        }
        private void AdvancedWorkspace()
        {
            EnsureWorkspace();
            if(studio.ReviewPending)return;
            studio.ReleaseGlassScene();
            if(backToGlass==null){
                backToGlass=new Button {Text=Loc.English?"‹   Back to QuotaDesk":"‹   返回 QuotaDesk",
                    Dock=DockStyle.Top,Height=Math.Max(42,Font.Height*2),FlatStyle=FlatStyle.Flat,
                    BackColor=Ui.Page,ForeColor=Ui.Ink};
                backToGlass.Click+=(s,e)=>GlassPage("work");Controls.Add(backToGlass);
            }
            classicWork=true;studio.GlassActive=false;glass.Hide();overview.Hide();
            backToGlass.Show();studio.Show();backToGlass.SendToBack();studio.BringToFront();studio.Focus();
        }
        private void GlassPage(string next)
        {
            if(next=="inspector"){ShowCenter("Codex");return;}
            if(!new[]{"home","work","files","settings","studio","monitor"}.Contains(next))return;
            if(studio!=null && !studio.IsDisposed && studio.ReviewPending){
                if(!classicWork && next=="work"){
                    studio.ReleaseGlassScene();page="work";glass.BringToFront();RefreshGlass(page);
                }
                return;
            }
            if(next=="studio" && page==next && !classicWork)return;
            if(next=="files" || next=="work" || next=="studio")EnsureWorkspace();
            if(studio!=null && !studio.IsDisposed){
                if(page!=next)studio.ClearDeferredPicker();
                studio.GlassActive=true;studio.ReleaseGlassScene();
                studio.Navigate(next=="studio"?WorkspaceView.Studio:WorkspaceView.Conversation);
            }
            if(backToGlass!=null)backToGlass.Hide();
            classicWork=false;page=next;
            glass.SetIdle(false);glass.Show();glass.BringToFront();glass.Focus();
            overview.SetCovered(true);RefreshGlass(next);
        }
        private GlanceReading[] FocusReadings(){
            return work.Active==null?null:FloatingReadings(DateTime.UtcNow).ToArray();
        }
        internal static decimal BalanceReference(DisplayOptions d,QuotaDial dial)
        {
            if(!dial.Paid.HasValue)return 0;
            return dial.Unit=="CNY"?d.ReferenceCny:dial.Unit=="USD"?d.ReferenceUsd:0;
        }
        internal static decimal? GlassPercent(DisplayOptions d,QuotaDial dial)
        {
            decimal basis=BalanceReference(d,dial);
            if(dial.Unit=="%")return dial.Amount;
            if(basis<=0 || !dial.Amount.HasValue)return null;
            return Math.Min(basis,Math.Max(0m,dial.Amount.Value))*100m/basis;
        }
        private object GlassState(bool mini)
        {
            var d=mini?(previewDisplay??CurrentDisplay()):CurrentDisplay();
            var now=DateTime.UtcNow;
            var focus=mini?FocusReadings():null;
            bool detail=!mini && (page=="work" || page=="files" || page=="studio") && studio!=null && !studio.IsDisposed;
            return new {
                desktop=mini?null:DesktopSnapshot(),
                pref=new{theme=d.Theme??"",lang=d.Language??"en",font=d.Typeface??"",motion=d.MotionEnabled,
                    glass=d.GlassFinish??(d.GlassEnabled?"balanced":"lite"),actors=d.Theatre!=TheatreMode.Off,usd=d.ShowDeepSeekUsd,low=d.PercentThreshold,referenceCny=d.ReferenceCny,referenceUsd=d.ReferenceUsd,
                    floating=d.Floating,placement=d.FloatPlacement??"",floatTheme=d.FloatTheme??"",
                    actor=d.FloatingMode==TheatreMode.Off?"":d.FloatCharacter.ToString(),opacity=100-d.Transparency,
                    size=d.WidgetSize??1,blur=!d.WidgetNoBlur,vertical=d.WidgetVertical,hover=!d.WidgetNoHover,hide=d.WidgetFade,through=d.WidgetThrough},
                dark=Ui.WindowsDark("AppsUseLightTheme"),busy=manualRefresh,writable=writable,folder=mini?"":store.DirectoryPath,
                working=work.Active!=null || (relay!=null && relay.InUse),
                expanded=mini && widget!=null && widget.Expanded,idle=mini && widget!=null && widget.Idle,
                cards=focus!=null?(object)focus.Select(x=>new{id=x.Id,title=x.Title,visible=true,state=x.State.ToString(),value=x.Value,pct=x.Percent}).ToArray():
                    d.Order.Where(id=>cards.ContainsKey(id) && (!mini || !d.Hidden.Contains(id))).Select(id=>{
                    var card=cards[id];var read=card.Glance(now);
                    return new{id=id,title=Services.Caption(id),visible=!d.Hidden.Contains(id),state=read.State.ToString(),
                        value=read.Value,pct=read.Percent??card.Dials.Where(x=>!x.Disabled && x.Paid.HasValue).Select(x=>GlassPercent(d,x)).FirstOrDefault(),
                        detail=read.Detail,connected=IsConnected(id),frequency=Services.Frequency(id),condition=mini?"":Services.RefreshCondition(id),
                        dials=card.Dials.Where(x=>!x.Disabled).Select(x=>new{label=x.Caption,unit=x.Unit,
                            key=x.Unit+"|"+(x.Paid.HasValue?"":x.WindowName)+"|"+(x.Ring.Target==null?0:x.Ring.Target.Occurrence),
                            amount=x.Amount,paid=x.Paid,gift=x.Gift,reference=BalanceReference(d,x),pct=GlassPercent(d,x),low=x.IsLow,
                            reset=x.ResetUtc.HasValue?(long?)new DateTimeOffset(x.ResetUtc.Value).ToUnixTimeMilliseconds():null,
                            actor=d.Theatre==TheatreMode.Off?null:(x.Ring.Target==null?d.CharacterFor(id):d.CharacterForQuota(x.Ring.Target)).ToString()}).ToArray()};
                }).ToArray(),
                monitor=mini?MonitorBadge():null,
                partners=mini?PartnerBadges():null,
                center=!mini && page=="monitor"?CenterSnapshot(true):null,
                work=detail?studio.GlassSnapshot(page):null
            };
        }
        private void RefreshGlass(string next,bool tick=false)
        {
            if(!GlassReady || closing || resourcesDisposed)return;
            bool live=!classicWork && Visible && WindowState!=FormWindowState.Minimized;
            bool workspace=live && (page=="work" || page=="studio" || page=="files") && studio!=null && !studio.IsDisposed;
            bool active=workspace && studio.GlassBusy;
            bool working=work.Active!=null || (relay!=null && relay.InUse);
            string revision=workspace?studio.GlassRevision:null;
            // Skip snapshot creation, file enumeration and serialization on idle ticks.
            // A slow backstop covers external file changes and system appearance.
            bool due=!tick || glassDirty || lastWorking!=working || DateTime.UtcNow>=glassCheck;
            if((live || next!=null && !wasHidden) && (due || active || lastActive || lastGlassRevision!=revision)){
                UpdateGlassTitle();
                glass.UpdateState(GlassState(false),next);
            }
            if(due && widget!=null && widget.Visible)widget.Present(GlassState(true));
            if(due && monitorEntry!=null && monitorEntry.Text!=MonitorTitle)monitorEntry.Text=MonitorTitle;
            if(due && monitorView!=null)PresentMonitor();
            if(due)glassCheck=DateTime.UtcNow.AddSeconds(page=="files"?5:30);
            lastGlassRevision=revision;lastWorking=working;lastActive=active;glassDirty=false;
            int interval=active?260:workspace?550:live || widget!=null && widget.Visible?750:3500;
            if(glassClock.Interval!=interval)glassClock.Interval=interval;
        }
        private void GlassCommand(string action,string value,string extra,string project)
        {
            if(closing || !Enabled || resourcesDisposed)return;
            if(action=="ready"){
                glassOverlay=false;awaitingGlass=false;StartMonitor();glassClock.Start();overview.SetCovered(true);overview.Hide();Ui.StyleTitleBar(this);SyncFloating();
                RefreshGlass(page);GlassVisibility(null,EventArgs.Empty);StartDesktopCheck();return;
            }
            if(!GlassReady || classicWork || !writable)return;
            // Defer native modal loops until after WebView2's message callback has unwound.
            BeginInvoke((Action)(()=>{
                if(closing || !GlassReady || !Enabled || classicWork || editingDisplay)return;
                try{
                    if(action=="overlay"){
                        glassOverlay=value=="true";SyncFloating();return;
                    }
                    if(studio!=null && !studio.IsDisposed && studio.ReviewPending && action!="confirm" && action!="cancel")return;
                    switch(action){
                        case "page":GlassPage(value);return;
                        case "popMonitor":
                            if(value=="Antigravity" || value=="DeepSeek")ShowCenter(value,value=="DeepSeek" && extra=="keys"?"keys":null);
                            return;
                        case "inspect":
                            if(page=="monitor"){CenterCommand(value,extra,true);PresentMonitor();}
                            break;
                        case "refresh":if(!manualRefresh)RequestRefresh();break;
                        case "account":if(value==Services.Codex)QueryCodexAccount();break;
                        case "sheet":if(cards.ContainsKey(value))SheetCommand(value,extra);return;
                        case "connect":
                            if(value==Services.DeepSeek || value==Services.Kimi)ConnectionSettings(value);
                            break;
                        case "options":
                            int section;
                            if(value=="all")OpenSettings(this);
                            else if(int.TryParse(value,out section) && section>=0 && section<5)ConfigureDisplay(false,null,section);
                            break;
                        case "desktop":DesktopCommand(value,extra);break;
                        case "location":WorkspaceDocuments.OpenFolder(store.DirectoryPath);break;
                        case "visible":case "move":case "pref":ChangeGlass(action,value,extra);break;
                        case "advanced":case "commands":
                            if(page!="work" && page!="studio" && page!="files")GlassPage("work");
                            if(studio!=null && !studio.IsDisposed)studio.RunSetting("SearchCommands");
                            break;
                        default:
                            if((page!="work" && page!="studio" && page!="files") || studio==null || studio.IsDisposed)return;
                            if(action=="studio"){
                                if(page=="studio")studio.PlaceGlassScene(this,value);
                                return;
                            }
                            studio.RouteGlass(action,value,extra,project);
                            if(action=="draft"){
                                glassDirty=true;
                                if(glassClock.Interval>145)glassClock.Interval=145;
                                return;
                            }
                            break;
                    }
                    RefreshGlass(null);
                }catch(Exception ex){if(GlassReady)glass.Notice(Loc.Notice(RelayFiles.Scrub(ex.Message)));}
            }));
        }
        private void ChangeGlass(string action,string key,string value)
        {
            var d=CurrentDisplay().Copy();bool on=value=="true";
            if(action=="visible"){
                if(!d.Order.Contains(key))return;
                if(!d.Hidden.Remove(key)){
                    if(d.Order.Count(i=>!d.Hidden.Contains(i))<=1){glass.Notice(Loc.English?"Keep at least one card visible.":"請至少保留一張卡片。");return;}
                    d.Hidden.Add(key);
                }
            }else if(action=="move"){
                int from=d.Order.IndexOf(key),to=from+(value=="up"?-1:1);
                if(from<0 || to<0 || to>=d.Order.Count)return;
                d.Order.RemoveAt(from);d.Order.Insert(to,key);
            }else{
                int n;
                switch(key){
                    case "theme":d.Theme=ThemeValue(value);break;
                    case "font":d.Typeface=InterfaceTypeface.Find(value).Key;break;
                    case "lang":d.Language=value=="zh-TW"?value:null;break;
                    case "motion":d.Motion=on;break;
                    case "glass":
                        d.GlassFinish=value=="liquid"?"liquid":value=="lite"?"lite":"balanced";d.Glass=value!="lite";break;
                    case "actors":d.Theatre=on?TheatreMode.Animated:TheatreMode.Off;break;
                    case "usd":d.ShowDeepSeekUsd=on;break;
                    case "referenceCny":case "referenceUsd":
                        decimal amount;
                        if(!decimal.TryParse(value,System.Globalization.NumberStyles.AllowDecimalPoint,System.Globalization.CultureInfo.InvariantCulture,out amount)
                            || amount<0 || amount>DisplayOptions.MaxMoneyThreshold || decimal.Round(amount,2)!=amount)return;
                        if(key=="referenceCny")d.ReferenceCny=amount;else d.ReferenceUsd=amount;
                        break;
                    case "floating":d.Floating=on;break;
                    case "placement":d.FloatPlacement=value=="dock" || value=="clock"?value:null;break;
                    case "floatTheme":d.FloatTheme=ThemeValue(value);break;
                    case "size":if(int.TryParse(value,out n) && n>=0 && n<=3)d.WidgetSize=n;break;
                    case "blur":d.WidgetNoBlur=!on;break;
                    case "vertical":d.WidgetVertical=on;break;
                    case "hide":d.WidgetFade=on;break;
                    case "hover":d.WidgetNoHover=!on;break;
                    case "through":d.WidgetThrough=on;break;
                    case "opacity":if(int.TryParse(value,out n))d.FloatTransparency=Math.Min(80,Math.Max(0,100-n));break;
                    case "actor":
                        Scholar who;d.FloatCharacter=Enum.TryParse(value,out who) && Enum.IsDefined(typeof(Scholar),who)?(Scholar?)who:null;
                        if(d.FloatCharacter!=null && d.FloatingMode==TheatreMode.Off)d.FloatMode=TheatreMode.Still;
                        break;
                    default:return;
                }
            }
            SaveDisplay(d);
            if(key=="lang" && CurrentDisplay().Language==d.Language && Loc.English!=(d.Language==null)){
                if((studio==null || studio.IsDisposed) && (relay==null || !relay.InUse)){ReloadLanguage=true;closing=true;Close();return;}
                glass.Notice(d.Language==null?"Restart from the tray to update native windows.":"從系統匣結束後重新啟動，即可更新原生視窗語言。");
            }
        }
        private static string ThemeValue(string v){return v=="light" || v=="dark"?v:null;}
    }
}
