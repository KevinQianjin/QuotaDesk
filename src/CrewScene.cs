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
        private readonly Timer frames=new Timer{Interval=30};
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
        private string pulse,pulseId,staticSignature;
        private Bitmap lastPicture;
        private Func<StudioPoint,PointF> projection;
        private int projectGeneration;
        internal bool Ready{get{return !building && !roomDirty && failure==null && lastPicture!=null;}}
        private CardLiveReply live;
        internal void ShowLive(CardLiveReply value){if(live==value)return;live=value;Invalidate();}
        private Point drag;
        internal event Action<int> SeatSelected;
        internal event Action CabinetOpened;
        internal event Action<string> ReplyOpened;
        internal event Action BossSelected,AgendaOpened,LibraryOpened;
        private int quality;
        private bool appDark;
        internal void RefreshLight()
        {
            bool dark=Ui.WindowsDark("AppsUseLightTheme");
            if(dark!=appDark){appDark=dark;CameraChanged();}
        }
        internal int Quality{set{if(quality!=value){quality=value;frames.Interval=quality==2?64:30;CameraChanged();}}}
        internal bool Motion
        {
            get{return motion;}
            set{if(motion==value)return;motion=value;if(!value){ResetDeliveries();guideUntil=handOffUntil=-1;}roomDirty=true;Animate();Invalidate();}
        }
        internal bool Suspended
        {
            set{if(suspended==value)return;suspended=value;Animate();if(!value)Invalidate();}
        }
        internal CrewScene():this(null){}
        internal CrewScene(Func<double> externalClock)
        {
            clock=externalClock;appDark=Ui.WindowsDark("AppsUseLightTheme");Name="CrewScene";AccessibleName="協作指揮室 3D 場景";AccessibleRole=AccessibleRole.Graphic;Dock=DockStyle.Fill;TabStop=true;
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.Selectable,true);
            frames.Tick+=(s,e)=>{Advance();Invalidate();};
            VisibleChanged+=(s,e)=>Animate();help.SetToolTip(this,"水平或上下拖曳旋轉 · 滾輪縮放 · 點主管寫指示 · 點會議螢幕看議程 · 點氣泡閱讀全文 · 點書架或按 M 查閱記憶");
        }
        private double Now{get{return clock!=null?clock():watch.Elapsed.TotalSeconds;}}
        internal double TripDuration{get{return trip==null?0:trip.Duration;}}
        internal string DeliveryAction{get{return trip==null?null:trip.Sample(Now-since).Action;}}
        internal bool FocusWork{get{return focus;}set{if(focus!=value || (bossView || archiveView) && value){focus=value;bossView=archiveView=false;CameraChanged();}}}
        internal bool Labels{get{return labels;}set{labels=value;Invalidate();}}
        internal void Home(){focus=false;Camera(0);}
        internal void Camera(int view)
        {
            bossView=view==4;archiveView=view==5;if(bossView || archiveView)focus=false;
            yaw=archiveView?-.96:bossView?.21:view==1?1.16:view==2?.001:view==3?.16:0;
            pitch=archiveView?.42:bossView?.23:view==1?.34:view==2?1.50:view==3?.30:.38;zoom=1;CameraChanged();
        }
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if(dragging && !Capture){dragging=false;CameraChanged();}
        }
        private void CameraChanged(){roomDirty=true;Invalidate();}
        internal void SelectSeat(int seat){if(selection!=seat){selection=seat;roomDirty=true;Invalidate();}}
        internal void Activity(string id,string kind){if(pulseId==id && pulse==kind)return;pulseId=id;pulse=kind;Invalidate();}
        private void ResetDeliveries(){deliveries.Clear();delivering=null;trip=null;roomDirty=true;}
        internal void Bind(CrewState next,int count,bool active,bool initial)
        {
            if(initial){handOffUntil=-1;projectGeneration++;hits.Clear();lastPicture=null;live=null;guideUntil=-1;ResetDeliveries();seen.Clear();pulse=null;pulseId=null;}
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
        // Only one painter owns the depth and colour buffers. While it builds the next static
        // layer the UI displays the last committed bitmap. A burst of edits collapses to
        // the latest viewport and state, without queueing intermediate frames.
        private async void Prepare(int w,int h,string signature)
        {
            building=true;roomDirty=false;
            var plan=floor;var team=state;var previous=renderer;
            bool reuse=previous!=null && canvasW==w && canvasH==h;
            int sceneGeneration=projectGeneration;
            double angle=yaw,elevation=pitch,magnification=zoom;
            bool close=focus,supervisor=bossView,archive=archiveView,fast=quality==2 || dragging,dark=appDark;
            int highlight=running?team.Next:team.Reports.Count>0?team.Reports.Last().Seat:selection;
            string font=Ui.Body.FontFamily.Name;
            var actors=new List<Tuple<int,StudioPose,int>>();
            for(int i=-1;i<plan.Seats.Length;i++)if(!Moving(i))
                actors.Add(Tuple.Create(i,Actor(i),i<0?-1:team.Members[i].Appearance(i)));
            Func<StudioRenderer> draw=()=>{
                var target=reuse?previous:new StudioRenderer(w,h,plan,angle,elevation,magnification,close);
                try{
                    if(reuse)target.SetView(plan,angle,elevation,magnification,close);
                    if(archive)target.CenterOn(plan.Cabinet.At(0,.88,.64),magnification*.87);
                    if(supervisor)target.CenterOn(plan.Boss.At(0,1.00,.30),magnification);
                    target.Fast=fast;
                    StudioFurniture.Room(target,plan,team,highlight,dark,font);
                    foreach(var actor in actors)DrawActor(target,plan,actor.Item1,actor.Item2,0,actor.Item3);
                    target.Finish();target.SaveRoom();
                    return target;
                }catch{if(!reuse)target.Dispose();throw;}
            };
            try{
                // Offscreen exports have an external deterministic clock and no message loop.
                var next=clock==null?await Task.Run(draw):draw();
                if(IsDisposed || Disposing){if(!reuse)next.Dispose();return;}
                if(!reuse && previous!=null){lastPicture=null;previous.Dispose();}
                renderer=next;projection=next.CaptureProjection();canvasW=w;canvasH=h;staticSignature=signature;
                if(sceneGeneration!=projectGeneration)roomDirty=true;
                if(clock==null)Invalidate();
            }catch(Exception ex){
                failure=ex.Message;staticSignature=signature;
                if(!IsDisposed && clock==null)Invalidate();
            }finally{
                building=false;
                if(IsDisposed && previous!=null)previous.Dispose();
            }
        }
        private string failure;
        private void PaintFrame(Graphics g)
        {
            if(lastPicture==null){
                g.Clear(Ui.Card);
                TextRenderer.DrawText(g,failure==null?"正在準備會議室…":"無法顯示會議室 · "+failure,Ui.Body,ClientRectangle,Ui.Muted,
                    TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
                return;
            }
            if(lastPicture.Width==Width && lastPicture.Height==Height)g.DrawImageUnscaled(lastPicture,0,0);
            else{g.InterpolationMode=InterpolationMode.Bilinear;g.PixelOffsetMode=PixelOffsetMode.Half;g.DrawImage(lastPicture,ClientRectangle);}
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);if(Width<8 || Height<8 || suspended)return;
            if(state==null || floor==null){e.Graphics.Clear(Ui.Card);return;}
            Advance();
            double factor=dragging && moved?Math.Min(.83,Math.Min(805.0/Width,510.0/Height)):quality==1?Math.Min(1.6,Math.Min(1800.0/Width,1080.0/Height)):quality==2?Math.Min(.82,Math.Min(710.0/Width,490.0/Height)):Math.Min(1,Math.Min(1280.0/Width,800.0/Height));
            int w=Math.Max(1,(int)Math.Round(Width*factor)),h=Math.Max(1,(int)Math.Round(Height*factor));
            string signature=Ui.Dark+"/"+Ui.Body.Name+"/"+(int)Ui.Body.SizeInPoints;
            if(!building && (roomDirty || failure==null && (renderer==null || w!=canvasW || h!=canvasH || signature!=staticSignature))){
                failure=null;Prepare(w,h,signature);
            }
            var g=e.Graphics;
            if(building || failure!=null || renderer==null){
                PaintFrame(g);
                if(lastPicture==null)hits.Clear();else Overlay(g);
                return;
            }
            renderer.BeginFrame();var packet=trip==null?new StudioPose():trip.Sample(Now-since);
            StudioFurniture.Drawer(renderer,floor.Cabinet,packet.Drawer,packet.Placed>.5);
            for(int i=-1;i<floor.Seats.Length;i++)if(Moving(i))
                DrawActor(renderer,floor,i,Actor(i),motion?Now:0,i<0?-1:state.Members[i].Appearance(i));
            if(handOffUntil>=0 && trip==null && fromSeat<floor.Seats.Length && toSeat<floor.Seats.Length){
                double u=Math.Max(0,Math.Min(1,1-(handOffUntil-Now)/1.35));u=u*u*(3-2*u);
                var a=floor.Home(fromSeat);var b=floor.Home(toSeat);
                var position=StudioPoint.Between(a.At(.48,.91,1.012),b.At(.52,.91,1.012),u).Add(0,.29*Math.Sin(Math.PI*u),0);
                StudioFurniture.PaperStack(renderer,new StudioFrame(position,a.Yaw+(b.Yaw-a.Yaw)*u),fromSeat,false);
            }
            lastPicture=renderer.Image();PaintFrame(g);
            g.SmoothingMode=SmoothingMode.AntiAlias;Overlay(g);
        }
        private PointF P(StudioPoint p){var v=projection(p);return new PointF(v.X*Width/canvasW,v.Y*Height/canvasH);}
        private void Overlay(Graphics g)
        {
            hits.Clear();if(!labels || Width<85 || Height<45)return;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            var taken=new List<RectangleF>();
            var latest=running && live!=null && live.Discussion!=null && live.Discussion==state.InFlight?
                new CrewReport{Seat=state.Next,Text=live.Text,Turn=live.Turn}:state.Reports.LastOrDefault();
            if(latest!=null && latest.Seat>=0 && latest.Seat<floor.Seats.Length){
                var actor=Actor(latest.Seat);
                var head=P(actor.Position.Add(0,2.04+actor.Stand*.17,0));
                if(!bossView && !archiveView && (delivering==null || delivering.Seat!=latest.Seat))Bubble(g,head,latest,taken);
            }
            if(!bossView && delivering==null && !archiveView){
                var archive=P(floor.Cabinet.At(0,-.18,.42));
                Nameplate(g,archive,"檔案櫃  "+documents,StudioRenderer.ColorOf(0x32695e),-2,taken);
            }
            if(!bossView && !archiveView && !focus && Width>=740)
                Nameplate(g,P(new StudioPoint(floor.Right+1.29,.5,StudioFloor.Back+.4)),"記憶  M",StudioRenderer.ColorOf(0x4f5c83),-5,taken);
            if(!bossView && !archiveView && !focus && Width>=630 && state.Reports.Count>0)
                Nameplate(g,P(new StudioPoint(floor.BoardX,floor.BoardY-.84,StudioFloor.Back+.28)),"投影  P",StudioRenderer.ColorOf(0x345067),-4,taken);
            if(!bossView && !archiveView && state.Partner!=null && running && state.Next+1<state.Members.Length && Width>=480)
                Nameplate(g,P(floor.Home(state.Next+1).At(0,.35,1.33)),state.Members[state.Next+1].Service+" · 並行",StudioRenderer.ColorOf(0x316e91),state.Next+1,taken);
            if(!focus && !archiveView && Width>=470)Nameplate(g,P(Actor(-1).Position.Add(.34,-.12,1.34)),guideUntil>=0?"已送出指導":"你 · 主管",StudioRenderer.ColorOf(0x976827),-1,taken);
            int active=delivering!=null?delivering.Seat:running?state.Next:-1;
            if(active<0 || active>=floor.Seats.Length || bossView)return;
            var pos=Actor(active);
            string caption=state.Members[active].Service+" · "+(delivering==null?Pose(active):pos.Action);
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
            string body=RelayJson.Short((report.Text??"").Trim(),420);
            if(body.Length==0)return;
            float unit=g.DpiX/96f;
            bool narrow=Width<550*unit || Height<246*unit;
            int pad=(int)Math.Ceiling((narrow?8:14)*unit);
            var author=state.Members[report.Seat];
            string title=author.Service+" · "+author.Role;
            var ink=Ui.Dark?Color.White:StudioRenderer.ColorOf(0x16304a);
            int maxWidth=(int)(narrow?Width-16:Math.Min(Width*.56,434*unit));
            int width=Math.Min(maxWidth,Math.Max((int)(254*unit),Math.Max(TextRenderer.MeasureText(g,title,Ui.Bold).Width+(int)(82*unit),
                TextRenderer.MeasureText(g,body,Ui.Body,new Size(10000,10000),TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix).Width)+pad*2));
            int line=TextRenderer.MeasureText(g,"額度 Ag",Ui.Body).Height;
            int header=TextRenderer.MeasureText(g,"模型 Ag",Ui.Bold).Height;
            const TextFormatFlags flags=TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.TextBoxControl;
            int space=width-2*pad;
            if(space<1)return;
            int natural=Math.Max(line,TextRenderer.MeasureText(g,body,Ui.Body,new Size(space,int.MaxValue),flags).Height);
            int rows=narrow?1:Height>480*unit?3:2;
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
            if(narrow)y=height*.5f+5*unit;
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
            int link=(int)(56*unit);
            var top=new Rectangle(area.X,area.Y,Math.Max(1,area.Width-link),header);
            TextRenderer.DrawText(g,title,Ui.Bold,top,ink,TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g,"全文  ›",Ui.Small,new Rectangle(top.Right,top.Top,link,header),Ui.Dark?Color.Aquamarine:StudioRenderer.ColorOf(0x14756e),
                TextFormatFlags.SingleLine|TextFormatFlags.Right|TextFormatFlags.VerticalCenter);
            area.Y+=header+(int)(5*unit);area.Height=Math.Max(0,(int)r.Bottom-pad-area.Y);
            if(area.Height>=line)TextRenderer.DrawText(g,body,Ui.Body,area,ink,rows==1?TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis:flags);
            hits.Add(new Hit{Area=r,Seat=report.Seat,Turn=report.Turn});
        }
        private static GraphicsPath Rounded(RectangleF r,float n)
        {var p=new GraphicsPath();n=Math.Min(n,Math.Min(r.Width,r.Height)/2);float d=n*2;p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
        private int ObjectAt(Point p){return !Ready?StudioRenderer.Scenery:renderer.Pick(p.X*canvasW/Math.Max(1,Width),p.Y*canvasH/Math.Max(1,Height));}
        protected override void OnMouseDown(MouseEventArgs e)
        {base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;Focus();drag=e.Location;dragging=true;moved=false;Capture=true;}
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if(dragging){int dx=e.X-drag.X,dy=e.Y-drag.Y;
                if(moved || Math.Abs(dx)+Math.Abs(dy)>3){moved=true;yaw+=dx*.008;pitch=Math.Max(.16,Math.Min(1.53,pitch+dy*.006));drag=e.Location;CameraChanged();}}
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
        protected override void Dispose(bool disposing){if(disposing){frames.Dispose();help.Dispose();if(renderer!=null && !building)renderer.Dispose();}base.Dispose(disposing);}
    }
}
