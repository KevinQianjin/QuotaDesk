using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal interface IGlassPanel
    {
        object ReadPanel();
        void HandlePanel(string action,PanelInput input);
    }

    internal sealed class PanelInput
    {
        public int x{get;set;}
        public int y{get;set;}
        public int w{get;set;}
        public int h{get;set;}
        public int top{get;set;}
        public int bottom{get;set;}
        public int index{get;set;}
        public string id{get;set;}
        public string text{get;set;}
        public string name{get;set;}
        public bool on{get;set;}
        public int seat{get;set;}
        public string goal{get;set;}
        public string role{get;set;}
        public string task{get;set;}
        public string service{get;set;}
        public string criteria{get;set;}
        public int rounds{get;set;}
        public bool writes{get;set;}
        public bool review{get;set;}
        public bool locked{get;set;}
        public bool continuous{get;set;}
        public bool accept{get;set;}
        public bool parallel{get;set;}
        public bool autoReview{get;set;}
        public bool share{get;set;}
        public bool extend{get;set;}
        public bool carry{get;set;}
        public bool restart{get;set;}
        public bool clear{get;set;}
    }

    // Each dialog owns its own bridge. It can operate only the active dialog,
    // never route arbitrary dashboard commands or extract credentials.
    internal sealed class GlassPanel
    {
        internal static string Root;
        internal static Func<DisplayOptions> Preferences;
        private readonly Form form;
        private readonly IGlassPanel presenter;
        private GlassBrowser web;
        private readonly Timer sync=new Timer{Interval=1200};
        private readonly Timer paintTimeout=new Timer{Interval=5000};
        private readonly Loading loading;
        private readonly System.Diagnostics.Stopwatch watch=System.Diagnostics.Stopwatch.StartNew();
        private bool painted,statePosted;
        private readonly List<Control> hidden=new List<Control>();
        // A native exit remains usable even if the renderer never loads.
        internal sealed class Loading : FlowLayoutPanel
        {
            internal readonly Label Message=new Label{AutoSize=true,ForeColor=Ui.Ink};
            private readonly FlowLayoutPanel actions=new FlowLayoutPanel{AutoSize=true,WrapContents=true};
            internal Loading(Form owner,Action retry,Action fallback)
            {
                BackColor=Ui.Page;Dock=DockStyle.Fill;AutoScroll=true;
                FlowDirection=FlowDirection.TopDown;Padding=new Padding(18);WrapContents=false;
                Controls.Add(new Label{Text=owner.Text,AutoSize=true,Font=Ui.Heading,ForeColor=Ui.Ink});
                Controls.Add(Message);
                Controls.Add(Ui.Button(Loc.English?"Close":"關閉",false,(s,e)=>owner.Close()));
                actions.Controls.Add(Ui.Button(Loc.English?"Retry":"重試",true,(s,e)=>retry()));
                actions.Controls.Add(Ui.Button(Loc.English?"Classic view":"相容介面",false,(s,e)=>fallback()));
                Controls.Add(actions);ShowProgress(null);
            }
            internal string Diagnostic {get;set;}
            internal void ShowProgress(string diagnostic){
                Message.Text=diagnostic??(Loc.English?"Loading…":"載入中…");
                actions.Visible=diagnostic!=null;
            }
        }
        private bool busy,ended;
        private int revision;
        private string error="";
        private readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=1048576,RecursionLimit=12};
        private static int modalDepth;
        internal static event Action ModalChange;
        internal static bool HasDialog{get{return modalDepth>0;}}
        internal static void Attach(Form form)
        {
            if(!GlassMaterial.ModernShell || Root==null || !form.TopLevel || form is Dashboard ||
                form is GroupWorkspace || form is CrewRoom || form is GlassWidget || form is FloatingForm)return;
            modalDepth++;
            if(ModalChange!=null)ModalChange();
            bool counted=true;
            Action restore=()=>{
                if(!counted)return;
                counted=false;modalDepth=Math.Max(0,modalDepth-1);
                if(ModalChange!=null)ModalChange();
            };
            form.FormClosed+=(s,e)=>restore();
            form.Disposed+=(s,e)=>restore();
            var presenter=form as IGlassPanel;
            if(presenter==null)presenter=GlassFields.TryCreate(form);
            if(presenter==null)return;
            new GlassPanel(form,presenter);
        }
        private GlassPanel(Form owner,IGlassPanel controller)
        {
            form=owner;presenter=controller;
            web=new GlassBrowser(false,Receive,ex=>Fallback());
            if(form is CrewSetup || form is CardModelDialog || form is SeatAppearance || form is KeyEditor || form is GlassActions || form is RelayWorkbench)FitDialog();
            web.Dock=DockStyle.None;web.Bounds=form.ClientRectangle;
            form.Controls.Add(web);
            web.BringToFront();
            form.ClientSizeChanged+=FitWeb;
            form.DpiChanged+=(s,e)=>{if(!ended)form.BeginInvoke((Action)(()=>FitWeb(null,e)));};
            if(form is RelayWorkbench){
                loading=new Loading(form,Retry,Fallback);
                form.Controls.Add(loading);loading.BringToFront();
                form.KeyPreview=true;
                form.KeyDown+=(s,e)=>{
                    if(!ended && e.KeyCode==Keys.Escape && (!painted || !web.ContainsFocus)){
                        e.SuppressKeyPress=true;form.Close();
                    }
                };
                paintTimeout.Tick+=(s,e)=>{
                    paintTimeout.Stop();
                    if(!painted)ReportLoad(!web.Loaded?"WebView2":!statePosted?
                        (Loc.English?"Waiting for data":"等待資料"):(Loc.English?"Waiting for a frame":"等待畫面"));
                };
            }
            sync.Tick+=(s,e)=>Update();
            form.Shown+=(s,e)=>{
                if(ended)return;
                FitWeb(null,e);web.BringToFront();
                if(loading!=null){loading.BringToFront();paintTimeout.Start();}
                web.Start(Root);
            };
            form.FormClosed+=(s,e)=>Stop();
            form.Disposed+=(s,e)=>Stop();
        }
        private void FitWeb(object sender,EventArgs e)
        {
            if(ended || form.IsDisposed || web.IsDisposed || form.WindowState==FormWindowState.Minimized)return;
            web.Bounds=form.ClientRectangle;
        }
        private void ReportLoad(string stage)
        {
            var target=((RelayWorkbench)form).InitialTool??"fields";
            loading.Diagnostic=target+" · "+stage+" · "+watch.ElapsedMilliseconds+" ms";
            loading.Message.MaximumSize=new Size(Math.Max(160,form.ClientSize.Width-loading.Padding.Horizontal-20),0);
            loading.ShowProgress(loading.Diagnostic);loading.BringToFront();
        }
        private void Retry()
        {
            if(ended || painted)return;
            statePosted=false;loading.ShowProgress(null);watch.Restart();paintTimeout.Start();
            revision++;
            // Rebuild only the renderer. The session still owns its original
            // draft and request state. No command is replayed.
            web.Dispose();
            web=new GlassBrowser(false,Receive,ex=>Fallback()){Dock=DockStyle.None,Bounds=form.ClientRectangle};
            form.Controls.Add(web);web.BringToFront();loading.BringToFront();
            web.Start(Root);
        }
        internal static Size LogicalSize(Form form)
        {
            if(form is GlassActions)return ((GlassActions)form).PreferredExtent;
            if(form is RelayWorkbench)return new Size(760,574);
            if(form is CrewSetup)return new Size(920,655);
            if(form is SeatAppearance)return new Size(650,490);
            return form is KeyEditor?new Size(510,454):new Size(565,444);
        }
        private void FitDialog()
        {
            var area=Screen.FromControl(form.Owner??form).WorkingArea;
            bool team=form is CrewSetup;
            var desired=LogicalSize(form);
            double scale=GlassWidget.WindowScale(form);
            var border=form.Size-form.ClientSize;
            int w=Math.Min(area.Width-16,(int)Math.Ceiling(desired.Width*scale)+border.Width);
            int h=Math.Min(area.Height-16,(int)Math.Ceiling(desired.Height*scale)+border.Height);
            form.MinimumSize=new Size(Math.Min(w,(int)((team?380:320)*scale)+border.Width),
                Math.Min(h,(int)((team?330:275)*scale)+border.Height));
            form.Size=new Size(w,h);
        }
        private void Stop()
        {
            if(ended)return;
            ended=true;sync.Dispose();paintTimeout.Dispose();
            form.ClientSizeChanged-=FitWeb;
            if(loading!=null && !loading.IsDisposed)loading.Dispose();
            var fields=presenter as GlassFields;
            if(fields!=null && !form.IsDisposed && !form.Disposing)fields.Restore();
        }
        private void Fallback()
        {
            if(ended)return;
            Stop();
            if(!form.IsDisposed && !web.IsDisposed){form.Controls.Remove(web);web.Dispose();}
            foreach(var c in hidden)if(!c.IsDisposed)c.Show();
            var task=form as RelayWorkbench;
            if(task!=null && !form.IsDisposed)task.RestoreTool();
        }
        private void Update()
        {
            if(ended || !web.Loaded || busy || !form.Visible || form.IsDisposed || !form.Enabled)return;
            try{
                var d=Preferences();
                web.UpdateState(new{
                    pref=new{theme=d.Theme??"",lang=Loc.English?"en":"zh-TW",font=d.Typeface??"",
                        motion=d.MotionEnabled,glass=d.GlassFinish??(d.GlassEnabled?"balanced":"lite")},
                    dark=Ui.Dark,panel=new{title=form.Text,revision=revision,error=error,data=presenter.ReadPanel()}
                });
                statePosted=true;
                var task=form as RelayWorkbench;
                var team=form as CrewSetup;
                var models=form as CardModelDialog;
                sync.Enabled=task!=null?task.LiveTool:team!=null?team.GlassPlanning:models!=null?models.GlassLoading:presenter is GlassFields;
                if(loading!=null && !painted)loading.BringToFront();
                else if(task!=null)task.PresentTool(web);
            }catch(Exception){Fallback();}
        }
        private void Receive(string action,string command,string extra,string unused)
        {
            if(ended || !form.IsHandleCreated)return;
            if(action=="ready"){
                if(loading==null)web.Focus();
                Update();
                return;
            }
            if(action=="painted"){
                if(painted)return;
                paintTimeout.Stop();
                if(loading!=null){
                    var target=((RelayWorkbench)form).InitialTool;
                    int controls;
                    int.TryParse(extra,out controls);
                    if(target!=null && (command!=target || controls<1)){
                        ReportLoad(command==target?(Loc.English?"No controls rendered":"畫面未顯示控制項"):
                            (Loc.English?"Unexpected page":"頁面不符"));
                        return;
                    }
                    // Keep the first-frame measurement only for the lifetime of this dialog.
                    loading.Diagnostic=(target??"fields")+" · "+controls+" · "+watch.ElapsedMilliseconds+" ms";
                }
                painted=true;
                if(form is GlassActions){
                    foreach(Control c in form.Controls)if(c!=web && c.Visible){hidden.Add(c);c.Hide();}
                }
                if(loading!=null){
                    loading.Hide();((RelayWorkbench)form).PresentTool(web);web.Focus();
                    System.Diagnostics.Trace.WriteLine("Work panel "+loading.Diagnostic);
                }
                return;
            }
            if(action!="panel" || busy || !form.Enabled)return;
            form.BeginInvoke((Action)(()=>{
                if(ended || busy || form.IsDisposed || !form.Enabled || !form.Visible)return;
                busy=true;error="";
                try{
                    if(command=="cancel"){form.Close();return;}
                    var args=json.Deserialize<PanelInput>(extra);
                    if(args!=null)presenter.HandlePanel(command,args);
                }catch(Exception ex){error=Loc.Notice(RelayFiles.Scrub(ex.Message));}
                finally{busy=false;if(command!="place"){revision++;Update();}}
            }));
        }
    }
}
