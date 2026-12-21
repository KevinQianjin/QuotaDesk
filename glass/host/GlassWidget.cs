using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace QuotaDesk
{
    internal sealed partial class Dashboard
    {
        private bool noComposition;
        private bool SyncGlassWidget(DisplayOptions options,bool focus)
        {
            if(awaitingGlass && !options.AtClock)return true;
            if(!GlassReady || widgetFailed)return false;
            if(floating!=null)floating.Hide();
            if(widget!=null && !focus && (!options.Floating || options.AtClock || options.Transparency>=100)){
                widget.Dispose();widget=null;
            }
            if(options.AtClock){
                if(widget!=null)widget.Hide();
                if(!focus)return false; // Windows owns the notification area.
                if(clockIcons==null)clockIcons=new ClockIcons(trayMenu,Reveal);
                PresentClockIcons(options,DateTime.UtcNow);
            }else if(clockIcons!=null)clockIcons.Hide();
            if(!glassOverlay && !GlassPanel.HasDialog && (options.Floating || focus) && options.Transparency<100){
                bool compose=!options.WidgetThrough && !noComposition && Environment.OSVersion.Platform==PlatformID.Win32NT;
                if(widget!=null && widget.Composed!=compose){widget.Dispose();widget=null;}
                if(widget==null){
                    widget=new GlassWidget(Icon,store.DirectoryPath,compose,()=>{
                        if(!closing && widget!=null)widget.Present(GlassState(true));
                    },next=>{
                        if(!closing && (next=="inspector" || next=="Antigravity" || next=="DeepSeek")){ShowCenter(next=="inspector"?"Codex":next);return;}
                        if(!closing){Reveal();if(next=="settings")glass.Post(new{category="widget"});GlassPage(next);}
                    },point=>{
                        if(editingDisplay){previewPosition=point;return;}
                        var change=CurrentDisplay().Copy();change.FloatX=point.X;change.FloatY=point.Y;PersistDisplay(change);
                    },()=>{
                        if(compose)noComposition=true;else widgetFailed=true;
                        if(widget!=null)widget.Dispose();
                        widget=null;if(!closing)SyncFloating();
                    });
                }
                var focusRows=FocusReadings();
                widget.Apply(options,Screen.FromControl(this),focusRows==null?0:focusRows.Length);
            }else if(widget!=null)widget.Hide();
            UpdateClockTimer();return true;
        }
    }

    internal sealed partial class GlassWidget : Form
    {
        private readonly GlassBrowser web;
        internal readonly bool Composed;
        private readonly Timer watch=new Timer{Interval=100};
        private readonly Action refresh;
        private readonly Action<string> open;
        private readonly Action<Point> moved;
        private DisplayOptions options;
        private Point anchor,origin,mouse;
        private bool dragging,docked,through;
        private int focusCount;
        private DateTime entered=DateTime.MinValue,left=DateTime.UtcNow;
        internal bool Expanded {get;private set;}
        internal bool Idle {get;private set;}
        [DllImport("user32.dll")]private static extern int GetWindowLong(IntPtr hwnd,int index);
        [DllImport("user32.dll")]private static extern int SetWindowLong(IntPtr hwnd,int index,int style);
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override CreateParams CreateParams{
            get{var p=base.CreateParams;p.ExStyle|=0x08000000|0x80;if(Composed)p.ExStyle|=0x00200000;return p;}
        }
        internal GlassWidget(Icon icon,string root,bool compose,Action update,Action<string> show,Action<Point> position,Action failure)
        {
            Composed=compose;refresh=update;open=show;moved=position;
            AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.None;
            ShowInTaskbar=false;TopMost=true;Icon=icon;StartPosition=FormStartPosition.Manual;
            web=new GlassBrowser(true,Route,ex=>failure());
            if(!Composed)Controls.Add(web);
            else{
                MouseDown+=(s,e)=>Forward(e.Button==MouseButtons.Left?CoreWebView2MouseEventKind.LeftButtonDown:CoreWebView2MouseEventKind.RightButtonDown,e.Location);
                MouseUp+=(s,e)=>Forward(e.Button==MouseButtons.Left?CoreWebView2MouseEventKind.LeftButtonUp:CoreWebView2MouseEventKind.RightButtonUp,e.Location);
                MouseMove+=(s,e)=>Forward(CoreWebView2MouseEventKind.Move,e.Location);
                MouseLeave+=(s,e)=>Forward(CoreWebView2MouseEventKind.Leave,Point.Empty);
            }
            Shown+=(s,e)=>web.Start(root,Composed?this:null);
            VisibleChanged+=(s,e)=>watch.Enabled=Visible;
            watch.Tick+=(s,e)=>CheckPointer();
            DpiChanged+=(s,e)=>{webScale=0;if(options!=null)BeginInvoke((Action)Arrange);};
            FormClosing+=(s,e)=>{if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}};
        }
        private void Forward(CoreWebView2MouseEventKind kind,Point where)
        {
            if(through || web.Composition==null || !web.Loaded)return;
            try{web.Composition.Mouse(kind,where);}
            catch(InvalidOperationException){}catch(COMException){}
        }
        internal void Present(object state){if(web.Loaded)web.UpdateState(state);}
        private void Route(string command,string value,string extra,string project)
        {
            if(command=="ready"){refresh();return;}
            if(command=="scale"){
                int n;
                if(int.TryParse(value,out n) && n>=750 && n<=6000 && n!=webScale){
                    webScale=n;BeginInvoke((Action)Arrange);
                }
                return;
            }
            if(through)return;
            if(command=="open" && (value=="home" || value=="settings" || value=="inspector" || value=="Antigravity" || value=="DeepSeek")){
                BeginInvoke((Action)(()=>open(value)));return;
            }
            if(command=="drag" && !docked && !dragging && MouseButtons==MouseButtons.Left){
                dragging=true;origin=anchor;mouse=Cursor.Position;
                watch.Interval=16;Expanded=false;Arrange();refresh();
            }
        }
        internal void Apply(DisplayOptions d,Screen screen,int count)
        {
            focusCount=count;
            bool reset=options==null || !Visible || options.FloatPlacement!=d.FloatPlacement ||
                options.FloatX!=d.FloatX || options.FloatY!=d.FloatY;
            options=d.Copy();docked=d.FloatPlacement=="dock" || d.AtClock;
            if(reset){
                anchor=d.FloatX.HasValue && d.FloatY.HasValue?new Point(d.FloatX.Value,d.FloatY.Value):
                    new Point(screen.WorkingArea.Right-32,screen.WorkingArea.Bottom-32);
            }
            through=d.WidgetThrough;
            if(through || d.WidgetNoHover)Expanded=false;

            Idle=false;left=DateTime.UtcNow;entered=DateTime.MinValue;
            if(!IsHandleCreated)CreateHandle();
            StyleBackdrop();Arrange();if(!Visible)Show();refresh();
        }
        private void Arrange()
        {
            if(IsDisposed)return;
            var area=Screen.FromPoint(anchor).WorkingArea;
            int count=focusCount>0?focusCount:options.Order.Count(i=>!options.Hidden.Contains(i));
            double scale=PixelRatio();
            var size=WidgetExtent(options.WidgetSize,count,options.FloatCharacter.HasValue &&
                options.FloatingMode!=TheatreMode.Off,options.WidgetVertical,Expanded,scale,area.Size);
            Point preferred=docked?FloatingForm.DockPosition(area,size,(int)(7*scale)):anchor;
            if(Expanded){
                var cursor=Cursor.Position;
                if(area.Contains(cursor) && Bounds.Contains(cursor)){
                    int pad=(int)(20*scale);
                    preferred.X=Math.Max(cursor.X+pad-size.Width,Math.Min(cursor.X-pad,preferred.X));
                    preferred.Y=Math.Max(cursor.Y+pad-size.Height,Math.Min(cursor.Y-pad,preferred.Y));
                }
            }
            var point=FloatingForm.FitToScreen(preferred,size,area);
            if(!Expanded)anchor=point;
            Bounds=new Rectangle(point,size);
            int d=Math.Max(1,Math.Min(Math.Min(Width,Height),Expanded?(int)(40*scale):Math.Min(Width,Height)));
            using(var path=new GraphicsPath()){
                path.AddArc(0,0,d,d,180,90);path.AddArc(Width-d,0,d,d,270,90);
                path.AddArc(Width-d,Height-d,d,d,0,90);path.AddArc(0,Height-d,d,d,90,90);
                path.CloseFigure();var old=Region;Region=new Region(path);if(old!=null)old.Dispose();
            }
        }
        private void CheckPointer()
        {
            var now=DateTime.UtcNow;var point=Cursor.Position;
            if(dragging){
                anchor=new Point(origin.X+point.X-mouse.X,origin.Y+point.Y-mouse.Y);
                Location=anchor;
                if(MouseButtons!=MouseButtons.Left){
                    dragging=false;watch.Interval=100;Arrange();moved(anchor);entered=DateTime.MinValue;
                }
                return;
            }
            bool inside=Bounds.Contains(point) && !through;
            if(inside && MouseButtons==MouseButtons.Left)return;
            if(inside){
                left=now;
                if(entered==DateTime.MinValue)entered=now;
            }else entered=DateTime.MinValue;
            bool expand=inside?!options.WidgetNoHover && (now-entered).TotalMilliseconds>460:Expanded && (now-left).TotalMilliseconds<280;
            bool idle=options.WidgetFade && (now-left).TotalSeconds>5;
            if(expand!=Expanded || Idle!=idle){
                Expanded=expand;Idle=idle;Arrange();OpacityForState();refresh();
            }
        }
        protected override void Dispose(bool disposing){if(disposing){watch.Dispose();if(Composed && web!=null)web.Dispose();}base.Dispose(disposing);}
    }
}
