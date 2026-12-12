using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Threading.Tasks;

namespace QuotaDesk
{
    internal sealed class CrewScene : Control
    {
        private sealed class Hit {internal RectangleF Area;internal int Seat;internal string Turn;}
        private readonly List<Hit> hits=new List<Hit>();
        private readonly Queue<CrewReport> deliveries=new Queue<CrewReport>();
        private readonly HashSet<string> seen=new HashSet<string>();
        private readonly Timer frames=new Timer{Interval=28};
        private readonly Stopwatch watch=new Stopwatch();
        private readonly Func<double> clock;
        private readonly ToolTip help=new ToolTip();
        private StudioFloor floor;
        private StudioRenderer renderer;
        private CrewState state;
        private CrewReport delivering;
        private StudioTrip trip;
        private double guideUntil=-1,handOffUntil=-1;
        private int fromSeat,toSeat;
        internal event Action<int> PaperOpened;
        internal event Action ProjectScreen;
        private double since,yaw=0,pitch=.38,zoom=1;
        private int selection=-1,documents,canvasW,canvasH;
        private bool building,bossView,archiveView,focus,labels=true,running,motion=true,suspended,dragging,moved,roomDirty=true;
        private System.Threading.CancellationTokenSource detailRender;
        internal bool RenderingDetail{get{return detailRender!=null;}}
        private void CancelDetail(){if(detailRender!=null)detailRender.Cancel();}
        private string pulse,pulseId,staticSignature;
        private Bitmap lastPicture;
        private Func<StudioPoint,PointF> projection;
        private int projectGeneration,viewportGeneration;
        private bool frameDue=true,refining,previewFrame,previewQueued;
        private int publishedViewport=-1;
        private int[] visibleMap;
        private Rectangle frameRect;
        internal int PresentedFrames{get;private set;}
        internal bool HasPicture{get{return lastPicture!=null;}}
        internal bool CurrentPicture{get{return HasPicture && publishedViewport==viewportGeneration;}}
        internal bool Ready{get{return !settle.Enabled && !refining && !previewFrame && !roomDirty && failure==null && CurrentPicture;}}
        private CardLiveReply live;
        internal void ShowLive(CardLiveReply value){if(live==value)return;live=value;Invalidate();}
        private Point drag;
        internal event Action<int> SeatSelected;
        internal event Action CabinetOpened;
        internal event Action<string> ReplyOpened;
        internal event Action BossSelected,AgendaOpened,LibraryOpened;
        private int quality=4;
        private readonly Timer settle=new Timer {Interval=110};
        private int slowFrames,fastFrames,toolbarHeight;
        private string bubbleSource,bubbleText;
        internal int ToolbarHeight{set{if(toolbarHeight!=value){toolbarHeight=value;Invalidate();}}}
        private double adaptive=1.42;
        private bool follow;
        internal bool FollowSpeaker
        {
            get{return follow;}
            set{if(value==follow)return;follow=value;if(value)bossView=archiveView=false;CameraChanged();}
        }
        internal static Size Resolution(int width,int height,int mode,double automatic,bool moving)
        {
            // Limit both axes AND the sample scale. Never allocate a 4K depth buffer for a small panel.
            int limit=moving?960:mode==2?1280:mode==1?2560:mode==3?3840:mode==4?2560:1920;
            double sampling=moving?.80:mode==2?.9:mode==1?1.55:mode==3?2.0:mode==4?automatic:1.0;
            double scale=Math.Min(sampling,Math.Min((double)limit/width,limit*9.0/(16*height)));
            return new Size(Math.Max(1,(int)Math.Round(width*scale)),Math.Max(1,(int)Math.Round(height*scale)));
        }
        private void ObserveTime(double elapsed)
        {
            if(clock!=null || quality!=4 || dragging || !running || !motion)return;
            slowFrames=elapsed>32?slowFrames+1:0;
            fastFrames=elapsed<19?fastFrames+1:0;
            if(slowFrames>=7 || fastFrames>=100){
                double next=Math.Min(1.42,Math.Max(.65,adaptive+(slowFrames>=7?-.17:.08)));
                slowFrames=fastFrames=0;
                if(Math.Abs(next-adaptive)>.01){adaptive=next;Invalidate();}
            }
        }
        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            CancelDetail();viewportGeneration++;
            if(clock==null && !IsDisposed && Width>0 && Height>0 && !suspended){
                settle.Stop();settle.Start();
                // Coalesce the nested layouts and overlap the first low-cost
                // render with the parent's paint, before WM_PAINT reaches us.
                if(!previewQueued && IsHandleCreated && Visible){
                    previewQueued=true;
                    BeginInvoke((Action)(()=>{
                        previewQueued=false;
                        if(!IsDisposed && Visible && settle.Enabled)RequestFrame();
                    }));
                }
            }
        }
        private bool appDark;
        internal void RefreshLight()
        {
            bool dark=Ui.WindowsDark("AppsUseLightTheme");
            if(dark!=appDark){appDark=dark;CameraChanged();}
        }
        internal int Quality{set{if(quality!=value){quality=value;slowFrames=fastFrames=0;adaptive=1.42;frames.Interval=quality==2?64:28;CameraChanged();}}}
        internal bool Motion
        {
            get{return motion;}
            set{if(motion==value)return;motion=value;if(!value){ResetDeliveries();guideUntil=handOffUntil=-1;}roomDirty=true;Animate();Invalidate();}
        }
        internal bool Suspended
        {
            set{if(suspended==value)return;suspended=value;if(value){settle.Stop();CancelDetail();}Animate();if(!value)Invalidate();}
        }
        internal CrewScene():this(null){}
        internal CrewScene(Func<double> externalClock)
        {
            clock=externalClock;appDark=Ui.WindowsDark("AppsUseLightTheme");Name="CrewScene";AccessibleName=Loc.T("協作指揮室 3D 場景");AccessibleRole=AccessibleRole.Graphic;Dock=DockStyle.Fill;TabStop=true;
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.Selectable,true);
            settle.Tick+=(s,e)=>{settle.Stop();Invalidate();};
            frames.Tick+=(s,e)=>{Advance();frameDue=true;RequestFrame();};
            VisibleChanged+=(s,e)=>Animate();help.SetToolTip(this,Loc.T("水平或上下拖曳旋轉 · 滾輪縮放 · 點主管寫指示 · 點會議螢幕看議程 · 點氣泡閱讀全文 · 點書架或按 M 查閱記憶"));
        }
        private double Now{get{return clock!=null?clock():watch.Elapsed.TotalSeconds;}}
        internal double TripDuration{get{return trip==null?0:trip.Duration;}}
        internal string DeliveryAction{get{return trip==null?null:trip.Sample(Now-since).Action;}}
        internal bool FocusWork{get{return focus;}set{if(focus!=value || (bossView || archiveView) && value){focus=value;bossView=archiveView=false;CameraChanged();}}}
        internal bool Labels{get{return labels;}set{labels=value;Invalidate();}}
        internal void Home(){focus=false;Camera(0);}
        internal void Camera(int view)
        {
            follow=false;bossView=view==4;archiveView=view==5;if(bossView || archiveView)focus=false;
            yaw=archiveView?-.96:bossView?.21:view==1?1.16:view==2?.001:view==3?.16:0;
            pitch=archiveView?.42:bossView?.23:view==1?.34:view==2?1.50:view==3?.30:.38;zoom=1;CameraChanged();
        }
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if(dragging && !Capture){dragging=false;CameraChanged();}
        }
        private void CameraChanged(){CancelDetail();viewportGeneration++;roomDirty=true;Invalidate();}
        internal void SelectSeat(int seat){if(selection!=seat){selection=seat;roomDirty=true;Invalidate();}}
        internal void Activity(string id,string kind){if(pulseId==id && pulse==kind)return;pulseId=id;pulse=kind;frameDue=true;Invalidate();}
        private void ResetDeliveries(){deliveries.Clear();delivering=null;trip=null;roomDirty=true;}
        internal void Bind(CrewState next,int count,bool active,bool initial)
        {
            if(initial){CancelDetail();handOffUntil=-1;projectGeneration++;hits.Clear();lastPicture=null;bubbleSource=bubbleText=null;visibleMap=null;live=null;guideUntil=-1;ResetDeliveries();seen.Clear();pulse=null;pulseId=null;}
            state=next;documents=count;running=active;roomDirty=true;
            if(next!=null && (floor==null || floor.Seats.Length!=next.Members.Length)){ResetDeliveries();floor=new StudioFloor(next.Members.Length);CameraChanged();}
            var current=new HashSet<string>();
            if(next!=null)foreach(var report in next.Reports){
                string key=report.Turn+"|"+report.File;current.Add(key);
                if(seen.Add(key) && !initial && motion && report.Seat>=0 && report.Seat<floor.Seats.Length){
                    if(File.Exists(report.File))deliveries.Enqueue(report);
                    else if(report.Seat!=next.Next && next.Status!="已完成" && active){
                        fromSeat=report.Seat;toSeat=next.Next;handOffUntil=Now+1.35;
                    }
                }
            }
            seen.IntersectWith(current);Animate();Invalidate();
        }
        internal void BossDirected()
        {
            if(!Motion || suspended || !Visible)return;
            guideUntil=Now+2.0;roomDirty=true;Animate();Invalidate();
        }
        internal void DeliverBoss(string file)
        {
            if(!Motion || !File.Exists(file))return;
            deliveries.Enqueue(new CrewReport{Seat=-1,File=file});Animate();Invalidate();
        }
        private void StartDelivery()
        {
            while(trip==null && deliveries.Count>0 && floor!=null){
                var report=deliveries.Dequeue();if(!File.Exists(report.File))continue;
                var path=floor.Route(report.Seat);if(path.Count<2)continue;
                delivering=report;trip=new StudioTrip(floor.Home(report.Seat),path);since=Now;roomDirty=true;
            }
        }
        private void Advance()
        {
            if(handOffUntil>=0 && Now>=handOffUntil){handOffUntil=-1;roomDirty=true;Animate();}
            if(guideUntil>=0 && Now>=guideUntil){guideUntil=-1;roomDirty=true;Animate();}
            if(trip!=null && Now-since>=trip.Duration){trip=null;delivering=null;roomDirty=true;Animate();}
        }
        private void Animate()
        {
            bool visible=Visible && !suspended && !IsDisposed && motion;
            if(visible)StartDelivery();
            bool live=visible && (running || trip!=null || guideUntil>=0 || handOffUntil>=0);
            if(live)watch.Start();else watch.Stop();
            frames.Enabled=live && clock==null;
        }
        internal string Pose(int i)
        {
            if(delivering!=null && delivering.Seat==i){string a=DeliveryAction;return a=="打字"?a:"歸檔";}
            // Poses are animation identifiers. Translate only the visible captions.
            if(i<0)return guideUntil>=0?"主管指導":"主管";
            if(state==null)return "等候";
            if(state.Partner!=null && i==state.Next+1 && running)return "思考";
            if(state.Verdict=="退回" && i==state.Members.Length-1 && i!=state.Next)return "提出異議";
            if(handOffUntil>=0 && i==fromSeat)return "傳遞文件";
            if(guideUntil>=0 && (!running || i!=state.Next))return "收到指導";
            if(i==state.Next && (state.Status=="需處理" || state.Status=="已停止" || state.Status=="已暫停"))return state.Status;
            if(i==state.Next && running && state.InFlight!=null){
                if(pulseId==state.InFlight && pulse=="reading")return "查閱筆記";
                if(pulseId==state.InFlight && pulse=="typing")return "打字";
                if(pulseId==state.InFlight && pulse=="speaking")return "發言";
                if(pulseId==state.InFlight && pulse=="thinking")return "思考";
                if(state.Members[i].Role.Contains("驗") || state.Members[i].Role.Contains("核"))return "驗核";
                return "思考";
            }
            return state.Reports.Any(r=>r.Seat==i)?"已回報":"等候";
        }
        private StudioPose Actor(int i)
        {return delivering!=null && delivering.Seat==i?trip.Sample(Now-since):StudioPose.Seated(floor.Home(i),Pose(i));}
        private bool Moving(int i)
        {
            if(delivering!=null && delivering.Seat==i || guideUntil>=0 || handOffUntil>=0 && i==fromSeat)return true;
            if(motion && running && state.Partner!=null && i==state.Next+1)return true;
            return motion && running && i>=0 && (i==state.Next || quality!=2 && i==(state.Next+1)%state.Members.Length);
        }
        private static void DrawActor(StudioRenderer target,StudioFloor plan,int i,StudioPose pose,double time,int avatar)
        {
            target.ObjectId=i;
            StudioFurniture.Chair(target,plan.Home(i),pose.Chair,i<0?0x8a7554:StudioRenderer.Blend(StudioFurniture.Coats[i%6],0x49565b,.36));
            if(i>=0 && (pose.Stand>0 || pose.Action=="起身" || pose.Action=="入座"))
                StudioFurniture.Cup(target,plan.Home(i),-.47,.810,.713,StudioFurniture.Coats[i%6]);
            StudioPeople.Draw(target,pose,i,time,plan.Boss.Origin,avatar);
        }
        // Keep a single render in flight. Resize and animation requests only set
        // the desired state; no backlog of intermediate surfaces is allocated.
        private void RequestFrame()
        {
            if(building || suspended || state==null || floor==null || Width<8 || Height<8 || IsDisposed)return;
            bool preview=settle.Enabled || dragging && moved;
            Size size=Resolution(Width,Height,quality,adaptive,preview);
            if(settle.Enabled && (size.Width>680 || size.Height>384))
                size=FitFrame(size,new Size(680,384)).Size;
            string signature=Ui.Dark+"/"+Ui.Body.Name+"/"+(int)Ui.Body.SizeInPoints+"/"+preview;
            bool rebuild=roomDirty || !CurrentPicture || renderer==null || canvasW!=size.Width || canvasH!=size.Height || staticSignature!=signature;
            if(!roomDirty && failure!=null && staticSignature==signature)return;
            if(clock==null && !rebuild && (!frameDue || preview))return;
            Prepare(size.Width,size.Height,signature,rebuild,preview);
        }
        private async void Prepare(int w,int h,string signature,bool rebuild,bool preview)
        {
            building=true;roomDirty=false;frameDue=false;refining=rebuild;
            var plan=floor;var team=state;var previous=renderer;
            bool reuse=previous!=null && canvasW==w && canvasH==h;
            int project=projectGeneration,viewport=viewportGeneration;
            double angle=yaw,elevation=pitch,magnification=zoom,time=motion?Now:0;
            bool track=follow,close=focus,supervisor=bossView,archive=archiveView,fast=quality==2 || preview,dark=appDark;
            int highlight=running?team.Next:team.Reports.Count>0?team.Reports.Last().Seat:selection;
            string font=Ui.Body.FontFamily.Name;
            var stationary=new List<Tuple<int,StudioPose,int>>();
            var animated=new List<Tuple<int,StudioPose,int>>();
            for(int i=-1;i<plan.Seats.Length;i++){
                bool moving=Moving(i);
                if(rebuild || moving)(moving?animated:stationary).Add(Tuple.Create(i,Actor(i),i<0?-1:team.Members[i].Appearance(i)));
            }
            var packet=trip==null?new StudioPose():trip.Sample(Now-since);
            bool passing=handOffUntil>=0 && trip==null && fromSeat<plan.Seats.Length && toSeat<plan.Seats.Length;
            int from=fromSeat,to=toSeat;
            double u=Math.Max(0,Math.Min(1,1-(handOffUntil-Now)/1.35));u=u*u*(3-2*u);
            double elapsed=0;
            // A drag or restore may start while the previous viewport is being
            // refined. Stop stale work between layers, retaining the last preview.
            if(rebuild && !preview && clock==null)detailRender=new System.Threading.CancellationTokenSource();
            var token=detailRender==null?System.Threading.CancellationToken.None:detailRender.Token;
            Func<StudioRenderer> draw=()=>{
                token.ThrowIfCancellationRequested();
                var target=reuse?previous:new StudioRenderer(w,h,plan,angle,elevation,magnification,close);
                try{
                    target.RenderToken=token;
                    if(rebuild){
                        if(reuse)target.SetView(plan,angle,elevation,magnification,close);
                        if(track && !archive && !supervisor && highlight>=0 && highlight<plan.Seats.Length)
                            target.CenterOn(plan.Home(highlight).At(0,1.18,.38),magnification*.82);
                        if(archive)target.CenterOn(plan.Cabinet.At(0,.88,.64),magnification*.87);
                        if(supervisor)target.CenterOn(plan.Boss.At(0,1.00,.30),magnification);
                        target.Fast=fast;target.Preview=preview;
                        StudioFurniture.Room(target,plan,team,highlight,dark,font);
                        foreach(var actor in stationary)DrawActor(target,plan,actor.Item1,actor.Item2,0,actor.Item3);
                        if(!preview)target.Finish();
                        token.ThrowIfCancellationRequested();
                        if(!preview || clock!=null)target.SaveRoom();
                    }
                    long started=Stopwatch.GetTimestamp();
                    if(!rebuild)target.BeginFrame();
                    StudioFurniture.Drawer(target,plan.Cabinet,packet.Drawer,packet.Placed>.5);
                    foreach(var actor in animated)DrawActor(target,plan,actor.Item1,actor.Item2,time,actor.Item3);
                    if(passing){
                        var a=plan.Home(from);var b=plan.Home(to);
                        var position=StudioPoint.Between(a.At(.48,.91,1.012),b.At(.52,.91,1.012),u).Add(0,.29*Math.Sin(Math.PI*u),0);
                        StudioFurniture.PaperStack(target,new StudioFrame(position,a.Yaw+(b.Yaw-a.Yaw)*u),from,false);
                    }
                    target.Image();
                    elapsed=1000.0*(Stopwatch.GetTimestamp()-started)/Stopwatch.Frequency;
                    return target;
                }catch{if(!reuse)target.Dispose();throw;}
            };
            try{
                // Deterministic offscreen exports have an external clock, no event loop.
                var next=clock==null?await Task.Run(draw):draw();
                if(IsDisposed || Disposing || project!=projectGeneration || viewport!=viewportGeneration){
                    if(!reuse)next.Dispose();
                    roomDirty=true;return;
                }
                var picture=next.Publish(out visibleMap);
                renderer=next;projection=next.CaptureProjection();canvasW=w;canvasH=h;staticSignature=signature;
                lastPicture=picture;publishedViewport=viewport;previewFrame=preview;PresentedFrames++;failure=null;
                if(!reuse && previous!=null)previous.Dispose();
                if(!preview)ObserveTime(elapsed);
            }catch(OperationCanceledException){
                roomDirty=true;
            }catch(Exception ex){
                failure=ex.Message;staticSignature=signature;
            }finally{
                if(detailRender!=null){detailRender.Dispose();detailRender=null;}
                building=false;refining=false;
                if(IsDisposed || Disposing){if(previous!=null)previous.Dispose();}
                else if(clock==null && !suspended)Invalidate();
            }
        }
        private string failure;
        internal static Rectangle FitFrame(Size source,Size area)
        {
            if(source.Width<1 || source.Height<1 || area.Width<1 || area.Height<1)return Rectangle.Empty;
            double k=Math.Min((double)area.Width/source.Width,(double)area.Height/source.Height);
            int w=Math.Max(1,(int)Math.Round(source.Width*k)),h=Math.Max(1,(int)Math.Round(source.Height*k));
            return new Rectangle((area.Width-w)/2,(area.Height-h)/2,w,h);
        }
        protected override void OnHandleDestroyed(EventArgs e){previewQueued=false;base.OnHandleDestroyed(e);}
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);var g=e.Graphics;
            if(state==null || floor==null || Width<8 || Height<8){g.Clear(Ui.Card);return;}
            if(!suspended){Advance();RequestFrame();}
            if(lastPicture==null){
                hits.Clear();g.Clear(Ui.Card);
                TextRenderer.DrawText(g,failure==null?Loc.T("正在準備會議室…"):Loc.T("無法顯示會議室 · ")+failure,Ui.Body,ClientRectangle,Ui.Muted,
                    TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);return;
            }
            frameRect=FitFrame(lastPicture.Size,ClientSize);
            if(frameRect!=ClientRectangle)g.Clear(Ui.Card);
            if(lastPicture.Size==frameRect.Size)g.DrawImageUnscaled(lastPicture,frameRect.Location);
            else{
                g.InterpolationMode=lastPicture.Width>Width && !dragging && !settle.Enabled && (!running || !motion || quality==3)?
                    InterpolationMode.HighQualityBicubic:InterpolationMode.Bilinear;
                g.PixelOffsetMode=PixelOffsetMode.Half;g.DrawImage(lastPicture,frameRect);
            }
            if(!roomDirty && CurrentPicture)Overlay(g);else hits.Clear();
        }
        private PointF P(StudioPoint p){var v=projection(p);return new PointF(frameRect.X+v.X*frameRect.Width/canvasW,frameRect.Y+v.Y*frameRect.Height/canvasH);}
        private void Overlay(Graphics g)
        {
            hits.Clear();if(!labels || Width<85 || Height<45)return;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            var taken=new List<RectangleF>();
            if(toolbarHeight>0)taken.Add(new RectangleF(0,0,Width,toolbarHeight+2));
            var latest=running && live!=null && live.Discussion!=null && live.Discussion==state.InFlight?
                new CrewReport{Seat=state.Next,Text=live.Text,Turn=live.Turn}:state.Reports.LastOrDefault();
            if(latest!=null && latest.Seat>=0 && latest.Seat<floor.Seats.Length){
                var actor=Actor(latest.Seat);
                var head=P(actor.Position.Add(0,2.04+actor.Stand*.17,0));
                if(!bossView && !archiveView && (delivering==null || delivering.Seat!=latest.Seat))Bubble(g,head,latest,taken);
            }
            if(Height-toolbarHeight<180*g.DpiX/96f)return;
            if(!bossView && delivering==null && !archiveView){
                var archive=P(floor.Cabinet.At(0,-.18,.42));
                Nameplate(g,archive,Loc.T("檔案櫃  ")+documents,StudioRenderer.ColorOf(0x32695e),-2,taken);
            }
            if(!bossView && !archiveView && !focus && Width>=740)
                Nameplate(g,P(new StudioPoint(floor.Right+1.29,.5,StudioFloor.Back+.4)),Loc.T("記憶  M"),StudioRenderer.ColorOf(0x4f5c83),-5,taken);
            if(!bossView && !archiveView && !focus && Width>=630 && state.Reports.Count>0)
                Nameplate(g,P(new StudioPoint(floor.BoardX,floor.BoardY-.84,StudioFloor.Back+.28)),Loc.T("投影  P"),StudioRenderer.ColorOf(0x345067),-4,taken);
            if(!bossView && !archiveView && state.Partner!=null && running && state.Next+1<state.Members.Length && Width>=480)
                Nameplate(g,P(floor.Home(state.Next+1).At(0,.35,1.33)),state.Members[state.Next+1].Service+Loc.T(" · 並行"),StudioRenderer.ColorOf(0x316e91),state.Next+1,taken);
            if(!focus && !archiveView && Width>=470)Nameplate(g,P(Actor(-1).Position.Add(.34,-.12,1.34)),guideUntil>=0?Loc.T("已送出指導"):Loc.T("你 · 主管"),StudioRenderer.ColorOf(0x976827),-1,taken);
            int active=delivering!=null?delivering.Seat:running?state.Next:-1;
            if(active<0 || active>=floor.Seats.Length || bossView)return;
            var pos=Actor(active);
            string caption=state.Members[active].Service+" · "+Loc.T(delivering==null?Pose(active):pos.Action);
            var anchor=delivering==null?floor.Home(active).At(0,.359,1.32):pos.Position.Add(0,-.179,.12);
            if(delivering==null && (latest!=null && latest.Seat==active || Width<630*g.DpiX/96))return;
            Nameplate(g,P(anchor),caption,StudioRenderer.ColorOf(0x23766f),active,taken);
        }
        private RectangleF Place(PointF point,float width,float height,List<RectangleF> taken)
        {
            width=Math.Max(1,Math.Min(width,Width-8));float left=Math.Max(4,Math.Min(Width-width-4,point.X-width/2));
            float y=Math.Max(4,Math.Min(Height-height-4,point.Y-height/2));
            var box=new RectangleF(left,y,width,height);
            if(box.Height>Height-4 || taken.Any(r=>r.IntersectsWith(box)))return RectangleF.Empty;
            taken.Add(box);return box;
        }
        private void Nameplate(Graphics g,PointF point,string text,Color c,int seat,List<RectangleF> taken)
        {
            if(point.X<0 || point.X>Width || point.Y<0 || point.Y>Height+22)return;
            var font=Ui.Small;var sz=TextRenderer.MeasureText(g,text,font);
            float unit=g.DpiX/96f;
            var r=Place(point,Math.Min(sz.Width+23*unit,Width*.42f),sz.Height+9*unit,taken);
            if(r.IsEmpty)return;
            using(var path=Rounded(r,r.Height/2))using(var b=new SolidBrush(Color.FromArgb(232,c)))
            using(var pen=new Pen(Color.FromArgb(133,Color.White))){g.FillPath(b,path);g.DrawPath(pen,path);}
            TextRenderer.DrawText(g,text,font,Rectangle.Round(r),Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            hits.Add(new Hit{Area=r,Seat=seat});
        }
        private void Bubble(Graphics g,PointF head,CrewReport report,List<RectangleF> taken)
        {
            if(bubbleSource!=report.Text){
                bubbleSource=report.Text;
                bubbleText=ReplyDocument.Parse(RelayJson.Short((report.Text??"").Trim(),420)).Text.Trim();
            }
            string body=bubbleText??"";
            if(body.Length==0)return;
            float unit=g.DpiX/96f;
            bool narrow=Width<550*unit || Height-toolbarHeight<310*unit;
            if(narrow){
                int h=Ui.Small.Height+(int)Math.Ceiling(14*unit);
                if(Height-toolbarHeight<2*h+10)return;
                var shortBox=Place(new PointF(Width/2f,toolbarHeight+6+h/2f),Math.Min(Width-16,510*unit),h,taken);
                if(shortBox.IsEmpty)return;
                string excerpt=state.Members[report.Seat].Service+"  ·  "+body.Replace('\n',' ').Replace('\r',' ').Trim();
                using(var panel=Rounded(shortBox,h/2f))using(var paint=new SolidBrush(Color.FromArgb(241,Ui.Card)))g.FillPath(paint,panel);
                var textRect=Rectangle.Round(shortBox);textRect.Inflate(-(int)(12*unit),0);
                TextRenderer.DrawText(g,excerpt,Ui.Small,textRect,Ui.Ink,TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
                hits.Add(new Hit{Area=shortBox,Seat=report.Seat,Turn=report.Turn});return;
            }
            int pad=(int)Math.Ceiling((narrow?8:14)*unit);
            var author=state.Members[report.Seat];
            string title=author.Service+" · "+Loc.T(author.Role);
            var ink=Ui.Dark?Color.White:StudioRenderer.ColorOf(0x16304a);
            int maxWidth=(int)(narrow?Width-16:Math.Min(Width*.56,516*unit));
            int width=Math.Min(maxWidth,Math.Max((int)(254*unit),Math.Max(TextRenderer.MeasureText(g,title,Ui.Bold).Width+(int)(82*unit),
                TextRenderer.MeasureText(g,body,Ui.Body,new Size(10000,10000),TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix).Width)+pad*2));
            int line=TextRenderer.MeasureText(g,Loc.T("額度 Ag"),Ui.Body).Height;
            int header=TextRenderer.MeasureText(g,Loc.T("模型 Ag"),Ui.Bold).Height;
            const TextFormatFlags flags=TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.TextBoxControl;
            int space=width-2*pad;
            if(space<1)return;
            int natural=Math.Max(line,TextRenderer.MeasureText(g,body,Ui.Body,new Size(space,int.MaxValue),flags).Height);
            int rows=narrow?1:Height>620*unit?5:Height>440*unit?3:2;
            while(rows>1 && 2*pad+header+Math.Min(natural,line*rows)+20*unit>Math.Min(head.Y,Height*.34))rows--;
            int height=2*pad+header+Math.Min(natural,line*rows)+(int)Math.Ceiling(9*unit);
            if(height>Height-12)height=header+pad;
            float x=head.X;
            if(!narrow && Math.Abs(yaw)<.22){
                float edge=P(new StudioPoint(floor.BoardX-floor.BoardWidth/2,2.2,StudioFloor.Back)).X;
                x=Math.Min(x,edge-width*.5f-17*unit);
            }
            float y=Math.Max(height*.5f+8*unit,Math.Min(Height*.235f,head.Y-height*.5f-12*unit));
            if(!narrow && head.X>x+width*.5f+12*unit && Height>340*unit){
                // A speaker sitting directly under the agenda gets a lower bubble.
                x=head.X;y=Height-height*.5f-16*unit;
            }
            y=Math.Max(y,toolbarHeight+height*.5f+6*unit);
            var r=Place(new PointF(x,y),width,height,taken);if(r.IsEmpty)return;
            float tail=Math.Max(r.Left+23*unit,Math.Min(r.Right-23*unit,head.X));
            using(var bg=new SolidBrush(Ui.Dark?Color.FromArgb(244,29,42,58):Color.FromArgb(244,255,255,255)))
            using(var shade=new SolidBrush(Color.FromArgb(31,15,32,44)))
            using(var border=new Pen(Color.FromArgb(175,Color.White),1.3f*unit))
            using(var path=Rounded(r,19*unit)){
                var under=r;under.Offset(0,4*unit);
                using(var s=Rounded(under,19*unit))g.FillPath(shade,s);
                g.FillPath(bg,path);g.DrawPath(border,path);
                if(!narrow && head.Y<r.Top){
                    g.FillPolygon(bg,new[]{new PointF(tail-10*unit,r.Top+1),new PointF(tail,r.Top-11*unit),new PointF(tail+10*unit,r.Top+1)});
                }
                if(!narrow && head.Y>r.Bottom){
                    float tip=Math.Max(tail-14*unit,Math.Min(tail+14*unit,head.X));
                    g.FillPolygon(bg,new[]{new PointF(tail-11*unit,r.Bottom-1),new PointF(tip,r.Bottom+13*unit),new PointF(tail+11*unit,r.Bottom-1)});
                }
            }
            var area=Rectangle.Round(r);area.Inflate(-pad,-pad);
            int link=CommandStrip.TextWidth(g,Loc.T("全文  ›"),Ui.Small)+(int)(8*unit);
            var top=new Rectangle(area.X,area.Y,Math.Max(1,area.Width-link),header);
            TextRenderer.DrawText(g,title,Ui.Bold,top,ink,TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g,Loc.T("全文  ›"),Ui.Small,new Rectangle(top.Right,top.Top,link,header),Ui.Dark?Color.Aquamarine:StudioRenderer.ColorOf(0x14756e),
                TextFormatFlags.SingleLine|TextFormatFlags.Right|TextFormatFlags.VerticalCenter);
            area.Y+=header+(int)(5*unit);area.Height=Math.Max(0,(int)r.Bottom-pad-area.Y);
            if(area.Height>=line)TextRenderer.DrawText(g,body,Ui.Body,area,ink,rows==1?TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis:flags);
            hits.Add(new Hit{Area=r,Seat=report.Seat,Turn=report.Turn});
        }
        private static GraphicsPath Rounded(RectangleF r,float n)
        {var p=new GraphicsPath();n=Math.Min(n,Math.Min(r.Width,r.Height)/2);float d=n*2;p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
        private int ObjectAt(Point p)
        {
            if(!Ready || !frameRect.Contains(p) || visibleMap==null)return StudioRenderer.Scenery;
            return visibleMap[((p.Y-frameRect.Y)*canvasH/frameRect.Height)*canvasW+(p.X-frameRect.X)*canvasW/frameRect.Width];
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;Focus();drag=e.Location;dragging=true;moved=false;Capture=true;}
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if(dragging){int dx=e.X-drag.X,dy=e.Y-drag.Y;
                if(moved || Math.Abs(dx)+Math.Abs(dy)>3){moved=true;follow=false;yaw+=dx*.008;pitch=Math.Max(.16,Math.Min(1.53,pitch+dy*.006));drag=e.Location;CameraChanged();}}
            else Cursor=hits.Any(h=>h.Area.Contains(e.Location)) || ObjectAt(e.Location)!=StudioRenderer.Scenery?Cursors.Hand:Cursors.SizeAll;
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);if(!dragging)return;dragging=false;Capture=false;if(moved){CameraChanged();return;}
            var hit=hits.LastOrDefault(h=>h.Area.Contains(e.Location));int id=hit==null?ObjectAt(e.Location):hit.Seat;
            if(hit!=null && hit.Turn!=null){if(ReplyOpened!=null)ReplyOpened(hit.Turn);}
            else if(id<=-10 && PaperOpened!=null)PaperOpened(-10-id);
            else if(id==-2){if(CabinetOpened!=null)CabinetOpened();}
            else if(id==-1){if(BossSelected!=null)BossSelected();}
            else if(id==-3){if(AgendaOpened!=null)AgendaOpened();}
            else if(id==-5){if(LibraryOpened!=null)LibraryOpened();}
            else if(id==-4){if(ProjectScreen!=null)ProjectScreen();}
            else if(id>=0 && SeatSelected!=null)SeatSelected(id);
        }
        protected override void OnMouseWheel(MouseEventArgs e){base.OnMouseWheel(e);zoom=Math.Min(2.25,Math.Max(.70,zoom+Math.Sign(e.Delta)*.12));CameraChanged();}
        protected override bool IsInputKey(Keys key){return key==Keys.Left || key==Keys.Right || key==Keys.Up || key==Keys.Down || base.IsInputKey(key);}
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);switch(e.KeyCode){case Keys.M:if(LibraryOpened!=null)LibraryOpened();return;case Keys.P:if(ProjectScreen!=null)ProjectScreen();return;case Keys.B:if(BossSelected!=null)BossSelected();return;case Keys.G:if(AgendaOpened!=null)AgendaOpened();return;case Keys.Left:yaw-=.15;break;case Keys.Right:yaw+=.15;break;
                case Keys.Up:pitch=Math.Min(1.53,pitch+.12);break;case Keys.Down:pitch=Math.Max(.16,pitch-.12);break;case Keys.Home:Home();return;default:return;}
            CameraChanged();
        }
        protected override void Dispose(bool disposing){if(disposing){CancelDetail();frames.Dispose();settle.Dispose();help.Dispose();if(renderer!=null && !building)renderer.Dispose();}base.Dispose(disposing);}
    }
}
