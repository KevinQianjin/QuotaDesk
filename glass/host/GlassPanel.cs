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
        private readonly GlassBrowser web;
        private readonly Timer sync=new Timer{Interval=700};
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
            if(form is CrewSetup || form is CardModelDialog || form is SeatAppearance || form is KeyEditor)FitDialog();
            web.Bounds=form.ClientRectangle;
            form.Controls.Add(web);
            web.BringToFront();
            sync.Tick+=(s,e)=>Update();
            form.Shown+=(s,e)=>{
                if(ended)return;
                web.BringToFront();web.Start(Root);
            };
            form.FormClosed+=(s,e)=>Stop();
            form.Disposed+=(s,e)=>Stop();
        }
        private void FitDialog()
        {
            var area=Screen.FromControl(form.Owner??form).WorkingArea;
            bool team=form is CrewSetup;
            var desired=team?new Size(920,655):form is SeatAppearance?new Size(650,490):form is KeyEditor?new Size(510,454):new Size(565,444);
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
            ended=true;sync.Dispose();
            var fields=presenter as GlassFields;
            if(fields!=null && !form.IsDisposed && !form.Disposing)fields.Restore();
        }
        private void Fallback()
        {
            Stop();
            if(!form.IsDisposed && !web.IsDisposed){form.Controls.Remove(web);web.Dispose();}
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
            }catch(Exception){Fallback();}
        }
        private void Receive(string action,string command,string extra,string unused)
        {
            if(ended || !form.IsHandleCreated)return;
            if(action=="ready"){web.Focus();Update();if(!ended && !(form is SeatAppearance) && !(form is GlassActions))sync.Start();return;}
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
