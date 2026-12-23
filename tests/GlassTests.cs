#if LIQUID
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private static void WindowsGlassSmoke(Form owner,string dir,bool compact,object state,bool monitor=false)
        {
            Exception failure=null;
            using(var control=new GlassBrowser(compact,(a,b,c,d)=>{},ex=>failure=ex)){
                owner.Controls.Add(control);control.BringToFront();control.Start(dir);
                var stop=DateTime.UtcNow.AddSeconds(30);
                while(!control.Loaded && failure==null && DateTime.UtcNow<stop){
                    Application.DoEvents();System.Threading.Thread.Sleep(20);
                }
                if(failure!=null)throw failure;
                Check(control.Loaded,"WebView2 ready");
                if(compact)Check(control.DefaultBackgroundColor.A==0,"WebView2 has no opaque desktop cover");
                control.UpdateState(state);
                string count=null;
                do{
                    var selector=monitor?".cm-nav button":compact?".mini":".quota";
                    var result=control.CoreWebView2.ExecuteScriptAsync("document.querySelectorAll('"+selector+"').length");
                    while(!result.IsCompleted && DateTime.UtcNow<stop){Application.DoEvents();System.Threading.Thread.Sleep(20);}
                    if(!result.IsCompleted)break;
                    count=result.Result;
                    if(count=="3")break;
                    System.Threading.Thread.Sleep(70);
                }while(DateTime.UtcNow<stop);
                Check(count=="3",monitor?"WebView2 monitor":compact?"WebView2 widget":"WebView2 dashboard");
            }
        }
        private static void CheckWorkWindow(RelayWorkbench dialog,string command)
        {
            IGlassPanel pane=dialog;
            var json=new JavaScriptSerializer();
            string payload=json.Serialize(pane.ReadPanel());
            Check(payload.Contains("\"route\":\""+command+"\"") && payload.Contains("\"kind\":\"workTool\""),"dedicated "+command);
            if(Environment.OSVersion.Platform!=PlatformID.Win32NT)return;
            var web=dialog.Controls.OfType<GlassBrowser>().Single();
            var cover=dialog.Controls.OfType<GlassPanel.Loading>().Single();
            var stop=DateTime.UtcNow.AddSeconds(25);
            while(!web.IsDisposed && (cover.Visible || !web.Loaded) && DateTime.UtcNow<stop){
                Application.DoEvents();System.Threading.Thread.Sleep(20);
            }
            Check(!web.IsDisposed && web.Loaded && !cover.Visible,"work page first paint "+command);
            Check(cover.Diagnostic!=null && cover.Diagnostic.StartsWith(command+" · ") && cover.Diagnostic.EndsWith(" ms"),"work panel paint measurement");
            var inspect=web.CoreWebView2.ExecuteScriptAsync(
                "!!document.querySelector('.workTool-page .panel-card') && !!document.querySelector('.workTool-page .panel-bar button') && document.querySelector('.workTool-page h2').innerText==="+json.Serialize(dialog.Text));
            while(!inspect.IsCompleted && DateTime.UtcNow<stop){Application.DoEvents();System.Threading.Thread.Sleep(20);}
            Check(inspect.IsCompleted && inspect.Result=="true","real controls and title "+command);
        }
        private static void GlassContract(string dir)
        {
            DesktopContract(dir);
            InspectorContract(dir);
            var metadata=System.Diagnostics.FileVersionInfo.GetVersionInfo(typeof(Program).Assembly.Location);
            Check(metadata.ProductVersion==Program.DisplayVersion && metadata.FileVersion==Program.Build.ToString(),
                "product version and Windows file version match the assembly");
            Check(Program.WindowTitle==(Loc.English?"QuotaDesk ":"額度總覽 ")+Program.DisplayVersion,
                "the native window and tray show the product version");
            const string origin="https://quotadesk.invalid/";
            foreach(string path in new[]{"index.html","app.css","app.js","Codex.png","DeepSeek.png","Kimi.png","Antigravity.png","Actor.Turing.png"}){
                var res=GlassBrowser.Resource(origin+path);
                Check(res!=null && typeof(Dashboard).Assembly.GetManifestResourceInfo(res)!=null,"bundled "+path);
            }
            foreach(string path in new[]{origin+"../secret",origin+"app.js?q=1","file:///C:/readme.txt","https://quotadesk.invalid.example/app.js","https://example.com/"})
                Check(GlassBrowser.Resource(path)==null,"reject untrusted resource");
            var json=new JavaScriptSerializer();
            using(var tip=new ToolTip())
            using(var dial=QuotaDial.Balance(Services.DeepSeek,new Money{Currency="CNY",Total="4.85",ToppedUp="4.85",Granted="0"},tip)){
                var d=DisplayOptions.Defaults(false);
                Check(!dial.Ring.Percentage.HasValue && !Dashboard.GlassPercent(d,dial).HasValue,"cash is not a percentage");
                d.ReferenceCny=10;
                Check(Dashboard.GlassPercent(d.Copy(),dial)==48.5m && dial.Gift==0,"explicit currency reference");
            }
            var large=new System.Drawing.Size(3000,1800);
            Check(GlassWidget.WidgetExtent(null,3,false,false,false,2,large)==new System.Drawing.Size(260,80),"3 compact services at 200%");
            Check(GlassWidget.WidgetExtent(null,3,false,false,true,2,large)==new System.Drawing.Size(584,380),"3 expanded services at 200%");
            Check(GlassWidget.WidgetExtent(3,4,true,true,false,1.5,large)==new System.Drawing.Size(81,408),"XL upright with actor at 150%");
            Check(GlassWidget.WidgetExtent(2,6,false,false,true,1.25,new System.Drawing.Size(320,200))==new System.Drawing.Size(320,200),"small monitor bounds");
            Check(GlassWidget.WidgetExtent(2,3,true,false,false,2,large)==new System.Drawing.Size(380,92),"three services with character at 200%");
            Check(GlassWidget.WidgetExtent(0,3,false,false,false,1,large)==new System.Drawing.Size(106,32),"small widget at 100%");
            using(var dialog=new Form()){
                var password=new TextBox{UseSystemPasswordChar=true,Text="PRIVATE-DUMMY",Top=50};
                var text=new TextBox{Text="visible input",Top=5};
                dialog.Controls.Add(password);dialog.Controls.Add(text);
                dialog.Show();Application.DoEvents();
                var fields=new GlassFields(dialog);
                var rendering=json.Serialize(fields.ReadPanel());
                Check(rendering.Contains("visible input") && rendering.Contains("native") && !rendering.Contains("PRIVATE-DUMMY"),"keep secrets out of dialog state");
                fields.HandlePanel("edit",new PanelInput{id="1",text="editable"});
                fields.HandlePanel("edit",new PanelInput{id="2",text="not allowed"});
                Check(password.Text=="PRIVATE-DUMMY" && text.Text=="editable","field editing scoped by control");
                fields.HandlePanel("place",new PanelInput{id="2",w=180,h=30,top=0,bottom=80});
                Check(!json.Serialize(fields.ReadPanel()).Contains("PRIVATE-DUMMY"),"native input remains isolated after mount");
                fields.Restore();
                Check(password.Parent==dialog && password.Text=="PRIVATE-DUMMY","native inputs are restored on close");
            }
            using(var key=new KeyEditor(Services.Kimi,false,false)){
                key.Show();Application.DoEvents();
                var input=Descendants(key).OfType<TextBox>().Single();
                input.Text="DUMMY-KIMI-CONTENT";
                var presenter=new GlassFields(key);
                var projected=json.Serialize(presenter.ReadPanel());
                Check(projected.Contains("native") && !projected.Contains(input.Text),"key editor keeps key inside native controls");
                var n=projected.IndexOf("\"type\":\"native\"",StringComparison.Ordinal);
                var start=projected.LastIndexOf("\"id\":\"",n,StringComparison.Ordinal)+6;
                string field=projected.Substring(start,projected.IndexOf('"',start)-start);
                var original=input.Parent;
                presenter.HandlePanel("place",new PanelInput{id=field,x=30,y=60,w=300,h=40,top=10,bottom=230});
                Check(input.Parent==key && input.Visible,"password slot mounted over webview");
                presenter.Restore();
                Check(input.Parent==original && key.NewKey=="DUMMY-KIMI-CONTENT","key editor control returned intact");
            }
            using(var menu=new ContextMenuStrip()){
                menu.Items.Add(new ToolStripMenuItem("camera A"){Enabled=false});
                menu.Items.Add(new ToolStripMenuItem("camera B"){Checked=true});
                using(var chooser=new GlassActions("View",menu)){
                    IGlassPanel panel=chooser;
                    Check(json.Serialize(panel.ReadPanel()).Contains("camera B"),"menu includes current view");
                    panel.HandlePanel("pick",new PanelInput{index=0});
                    Check(chooser.DialogResult==DialogResult.None,"menu cannot invoke a disabled action");
                    panel.HandlePanel("pick",new PanelInput{index=1});
                    Check(chooser.DialogResult==DialogResult.OK,"approved action selection");
                }
            }
            var store=new RecordStore(Path.Combine(dir,"glass.json"));
            var handler=new TestTransport();
            using(var icon=LoadIcon())
            using(var form=TestDashboard(store,new MemoryVault(),new BalanceApi(handler),icon)){
                // The monitor entry point owns a dispatcher without opening the
                // dashboard or starting its Shown handlers and provider traffic.
                const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
                var startMonitor=typeof(Dashboard).GetMethod("StartMonitor",flags);
                var entry=typeof(Dashboard).GetField("monitorEntry",flags);
                Check(form.Handle!=IntPtr.Zero && !form.Visible,"hidden dashboard dispatcher");
                startMonitor.Invoke(form,null);
                var initialEntry=entry.GetValue(form);
                startMonitor.Invoke(form,null);
                Check(initialEntry!=null && initialEntry==entry.GetValue(form) && handler.Calls==0 && !form.Visible,
                    "monitor starts once without opening the dashboard or polling balances");
                if(Environment.OSVersion.Platform==PlatformID.Win32NT){
                    form.OpenMonitor();
                    var field=typeof(Dashboard).GetField("monitorWindow",flags);
                    var win=(Form)field.GetValue(form);
                    form.OpenMonitor();
                    Check(win==field.GetValue(form) && win.Visible && win.ShowInTaskbar && win.Owner==null && !form.Visible,
                        "monitor launcher focuses one independent unowned taskbar window");
                    var toggle=typeof(Dashboard).GetMethod("SwitchMonitorSize",flags);
                    int full=win.Height;
                    toggle.Invoke(form,null);
                    Check(win.Height<full && !win.MaximizeBox,"compact native monitor");
                    toggle.Invoke(form,null);
                    Check(win.Height==full && win.MaximizeBox,"expand restores native monitor size");
                    win.Close();
                    Check(field.GetValue(form)==null && !form.Visible,"closing monitor does not reveal dashboard");
                }
                form.Show();Application.DoEvents();
                var method=typeof(Dashboard).GetMethod("GlassState",BindingFlags.NonPublic|BindingFlags.Instance);
                var change=typeof(Dashboard).GetMethod("ChangeGlass",BindingFlags.NonPublic|BindingFlags.Instance);
                Func<bool,string> state=mini=>json.Serialize(method.Invoke(form,new object[]{mini}));
                Check(state(false).Contains("\"cards\":[") && state(false).Contains("Codex"),"native dashboard projection");
                var route=typeof(Dashboard).GetField("page",flags);
                Check(state(false).Contains("\"center\":null"),"overview excludes the monitor timeline");
                route.SetValue(form,"monitor");
                var embedded=state(false);
                Check(embedded.Contains("\"embedded\":true") && embedded.Contains("\"Antigravity\":{") &&
                    embedded.Contains("\"DeepSeek\":{") && embedded.Contains("\"Codex\":{") && state(true).Contains("\"center\":null"),
                    "inline monitor has all three providers, widget excludes the timeline");
                typeof(Dashboard).GetMethod("UpdateGlassTitle",flags).Invoke(form,null);
                Check(form.Text.Contains("Monitor") || form.Text.Contains("監測中心"),"top-level monitor window title");
                route.SetValue(form,"home");
                var process=typeof(Dashboard).GetMethod("ProcessSheet",BindingFlags.NonPublic|BindingFlags.Instance);
                var request=typeof(Dashboard).GetNestedType("SheetRequest",BindingFlags.NonPublic);
                Func<string,object,string> run=(id,input)=>{
                    object arg=json.Deserialize(json.Serialize(input),request);
                    var job=(System.Threading.Tasks.Task<object>)process.Invoke(form,new object[]{id,arg});
                    return json.Serialize(job.GetAwaiter().GetResult());
                };
                Check(run(Services.Codex,new{op="info"}).Contains("connected"),"safe sync info");
                var rows=new[]{new{name="模型甲",amount="42.50",unit="%",reset="2027-03-04T08:15"}};
                Check(run(Services.Other,new{op="save",version="",rows=rows}).Contains("true"),"save manual quota");
                bool stale=false;
                try{run(Services.Antigravity,new{op="save",version="",rows=rows});}catch(ArgumentException){stale=true;}
                Check(stale,"reject changed records");
                var version=store.Load().Manual[Services.Antigravity].RecordedUtc.Ticks.ToString();
                run(Services.Antigravity,new{op="save",version=version,rows=new[]{new{name="Gemini",amount="0",unit="%"}}});
                Check(run(Services.Other,new{op="edit"}).Contains("42.50") && run(Services.Antigravity,new{op="edit"}).Contains("Gemini"),"preserve both Antigravity groups");
                bool protectedBalance=false;
                try{run(Services.DeepSeek,new{op="save",version="",rows=rows});}catch(ArgumentException){protectedBalance=true;}
                Check(protectedBalance,"no manual API overrides");
                version=store.Load().Manual[Services.Antigravity].RecordedUtc.Ticks.ToString();
                run(Services.Other,new{op="save",version=version,clear=true,rows=new object[0]});
                Check(store.Load().Manual[Services.Antigravity].Rows.Single().Name=="Gemini","clear only selected group");
                change.Invoke(form,new object[]{"pref","blur","false"});
                change.Invoke(form,new object[]{"pref","size","3"});
                Check(store.Load().Display.Copy().WidgetNoBlur && store.Load().Display.Copy().WidgetSize==3,"desktop tint fallback and XL persist");
                change.Invoke(form,new object[]{"pref","vertical","true"});
                change.Invoke(form,new object[]{"pref","glass","lite"});
                change.Invoke(form,new object[]{"visible",Services.Kimi,""});
                var widget=state(true);
                Check(!widget.Contains("Kimi") && widget.Contains("\"vertical\":true") && widget.Contains("\"glass\":\"lite\""),"widget projects only visible cards");
                Check(!widget.Contains(store.DirectoryPath) && !widget.Contains("apiKey"),"widget excludes private data");
                Check(store.Load().Display.Copy().WidgetVertical && handler.Calls==0,"persists without provider calls");
                var snapshot=typeof(Dashboard).GetMethod("InspectorSnapshot",BindingFlags.Instance|BindingFlags.NonPublic);
                var inspector=snapshot.Invoke(form,null);
                Check(!state(false).Contains("settings.json") && !state(false).Contains("snippet") &&
                    !widget.Contains("snippet") && !widget.Contains("samples.json"),"monitor settings excluded from other projections");
                Check(json.Serialize(inspector).Contains("\"level\":2") && json.Serialize(inspector).Contains("\"days\":7"),"monitor defaults reach WebView2");
                if(Environment.OSVersion.Platform==PlatformID.Win32NT){
                    WindowsGlassSmoke(form,dir,false,new{inspector=inspector,dark=false,
                        pref=new{theme="",lang="en",font="",motion=false,glass="lite"}},true);
                    foreach(bool small in new[]{false,true})
                        WindowsGlassSmoke(form,dir,small,method.Invoke(form,new object[]{small}));
                    bool failed=false;
                    using(var overlay=new GlassWidget(icon,dir,true,()=>{},v=>{},v=>{},()=>failed=true)){
                        overlay.Apply(store.Load().Display,Screen.FromControl(form),3);
                        var layer=(GlassBrowser)typeof(GlassWidget).GetField("web",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(overlay);
                        var stop=DateTime.UtcNow.AddSeconds(30);
                        while(!layer.Loaded && !failed && DateTime.UtcNow<stop){Application.DoEvents();System.Threading.Thread.Sleep(20);}
                        Check(!failed && layer.Loaded && layer.Composition!=null,"windowless DirectComposition widget");
                        overlay.Present(method.Invoke(form,new object[]{true}));
                        overlay.Hide();overlay.Show();Application.DoEvents();
                        Check(overlay.Region!=null && !overlay.Region.IsVisible(0,0),"transparent corner clipped");
                    }
                }
            }
            using(var hub=new RelayController(Path.Combine(dir,"glass-work"),s=>null,()=>null,()=>null,s=>null,new CardApiFixture()))
            using(var parent=new Form())
            using(var desk=new GroupWorkspace(hub,null)){
                parent.Width=1100;parent.Height=750;
                desk.TopLevel=false;desk.FormBorderStyle=FormBorderStyle.None;desk.Dock=DockStyle.Fill;
                parent.Controls.Add(desk);desk.GlassActive=true;parent.Show();desk.Show();Application.DoEvents();
                Func<string> work=()=>json.Serialize(desk.GlassSnapshot("work"));
                Check(work().Contains("\"loading\":false") && work().Contains("\"project\":\"\""),"empty desk");
                desk.RouteGlass("provider","Codex","","");
                desk.RouteGlass("draft","玻璃 · test","","");
                Check(work().Contains("\"service\":\"Codex\"") && work().Contains("玻璃"),"model and local draft");
                desk.RouteGlass("draft","bad","","not-this-project");
                Check(!work().Contains("bad"),"stale message ignored");
                desk.StoreGlassDraft();
                var p=hub.Store.Listed().Single();
                Check(work().Contains(p.Id),"draft stored under a real project");
                Check(!Descendants(desk).Single(c=>c.Name=="WorkHeader").Visible,"native controls outside projection hidden");
                var previousRoot=GlassPanel.Root;var previousPrefs=GlassPanel.Preferences;
                var modern=GlassMaterial.ModernShell;
                try{
                    if(Environment.OSVersion.Platform==PlatformID.Win32NT){
                        GlassPanel.Root=dir;GlassPanel.Preferences=()=>DisplayOptions.Defaults(false);GlassMaterial.ModernShell=true;
                    }
                    foreach(var command in new[]{"WorkLedger","WorkImport","WorkBudget"}){
                        InDialog<RelayWorkbench>(()=>desk.RunSetting(command),dialog=>{
                            CheckWorkWindow(dialog,command);
                            var presenter=(IGlassPanel)dialog;
                            if(command=="WorkBudget"){
                                bool refused=false;
                                try{presenter.HandlePanel("limits",new PanelInput{name=p.Job,text="10.00",index=0});}
                                catch(RelayRefused){refused=true;}
                                Check(refused,"invalid token limit");
                                refused=false;
                                try{presenter.HandlePanel("limits",new PanelInput{name="stale",text="10.00",index=8192});}
                                catch(RelayRefused){refused=true;}
                                Check(refused,"wrong job cannot change limits");
                                presenter.HandlePanel("limits",new PanelInput{name=p.Job,text="10.25",index=8192});
                                return;
                            }
                            dialog.DialogResult=DialogResult.Cancel;
                        });
                        Check(desk.GlassNavigation("work")==null && work().Contains("玻璃"),"preserve draft and page "+command);
                    }
                    p=hub.Store.Get(p.Id);
                    Check(p.Budget==10.25m && p.MaxOutput==8192 && !p.Paid && !p.Auto && !p.AllowGateway,"limits save does not grant access");
                }finally{
                    GlassPanel.Root=previousRoot;GlassPanel.Preferences=previousPrefs;GlassMaterial.ModernShell=modern;
                }
                using(var team=new CrewSetup(hub,p,CrewState.Defaults(false))){
                    IGlassPanel presentation=team;
                    var before=json.Serialize(presentation.ReadPanel());
                    Check(before.Contains("Antigravity") && before.Contains("Codex"),"team includes both members");
                    var a=new PanelInput{goal="A clear goal",seat=0,index=1,task="Review assumptions",role="Researcher",
                        service=Services.Antigravity,criteria="",rounds=2};
                    presentation.HandlePanel("seat",a);
                    var after=json.Serialize(presentation.ReadPanel());
                    Check(after.Contains("Review assumptions") && after.Contains("Researcher") && after.Contains("\"seat\":1") &&
                        after.Contains("A clear goal") && after.Contains("\"rounds\":2"),"role and draft retained across seat changes");
                    bool rejected=false;
                    try{presentation.HandlePanel("save",a);}catch(RelayRefused){rejected=true;}
                    Check(rejected,"reject stale seat actions");
                }
                using(var model=new CardModelDialog(hub,p,Services.Antigravity,false,null)){
                    IGlassPanel panel=model;
                    var a=new PanelInput{text="gemini-4-neon-low"};
                    panel.HandlePanel("custom",a);
                    Check(json.Serialize(panel.ReadPanel()).Contains(a.text),"the custom ID survives model loading");
                    panel.HandlePanel("apply",a);
                    Check(model.SelectedId==a.text && model.DialogResult==DialogResult.OK,"apply a custom Antigravity model");
                }
                desk.Navigate(WorkspaceView.Handoff);
                Check(desk.GlassNavigation("work")=="tool","handoff opens in a glass window");
                InDialog<Form>(()=>desk.ShowGlassTool(parent),d=>{
                    var handoff=Descendants(d).OfType<RelayWorkbench>().Single();
                    handoff.ShowSettings(3);
                    var pane=new GlassFields(d);
                    Check(json.Serialize(pane.ReadPanel()).Contains("tabs"),"usage tab projected in handoff");
                    d.DialogResult=DialogResult.Cancel;
                });
                Check(Descendants(desk).OfType<RelayWorkbench>().Any(v=>!v.IsDisposed),"handoff status retained");
                desk.Navigate(WorkspaceView.Drafts);
                Check(desk.GlassNavigation("work")=="tool","drafts open in a glass window");
                InDialog<Form>(()=>desk.ShowGlassTool(parent),d=>{
                    Check(Descendants(d).Any(v=>v.Name=="GroupExport"),"draft export action belongs to current dialog");
                    d.DialogResult=DialogResult.Cancel;
                });
                Check(Descendants(desk).Any(v=>v.Name=="GroupExport" && !v.IsDisposed),"draft controls restored");
                desk.Navigate(WorkspaceView.Conversation);
                desk.RouteGlass("file",Path.Combine(dir,"glass.json"),"delete",p.Id);
                Check(File.Exists(Path.Combine(dir,"glass.json")),"unregistered file blocked");
                desk.Navigate(WorkspaceView.Studio);Application.DoEvents();
                desk.PlaceGlassScene(parent,"20,110,980,500");
                Check(parent.Controls.OfType<CrewRoom>().Count()==1,"native 3D surface attached");
                desk.ReleaseGlassScene();desk.Navigate(WorkspaceView.Conversation);
                Check(!parent.Controls.OfType<CrewRoom>().Any(),"native 3D surface returned");
            }
        }
    }
}
#endif
