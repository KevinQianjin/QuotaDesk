using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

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
        private double guideUntil=-1;
        private double since,yaw=.43,pitch=.55,zoom=1;
        private int selection=-1,documents,canvasW,canvasH;
        private bool viewDirty=true,bossView,focus,labels=true,running,motion=true,suspended,dragging,moved,roomDirty=true;
        private string pulse,pulseId,staticSignature;
        private CardLiveReply live;
        internal void ShowLive(CardLiveReply value){if(live==value)return;live=value;Invalidate();}
        private Point drag;
        internal event Action<int> SeatSelected;
        internal event Action CabinetOpened;
        internal event Action<string> ReplyOpened;
        internal event Action BossSelected,AgendaOpened;
        private int quality;
        internal int Quality{set{if(quality!=value){quality=value;CameraChanged();}}}
        internal bool Motion
        {
            get{return motion;}
            set{if(motion==value)return;motion=value;if(!value){ResetDeliveries();guideUntil=-1;}Animate();Invalidate();}
        }
        internal bool Suspended
        {
            set{if(suspended==value)return;suspended=value;Animate();if(!value)Invalidate();}
        }
        internal CrewScene():this(null){}
        internal CrewScene(Func<double> externalClock)
        {
            clock=externalClock;Name="CrewScene";AccessibleName="協作指揮室 3D 場景";AccessibleRole=AccessibleRole.Graphic;Dock=DockStyle.Fill;TabStop=true;
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.Selectable,true);
            frames.Tick+=(s,e)=>{Advance();Invalidate();};
            VisibleChanged+=(s,e)=>Animate();help.SetToolTip(this,"水平或上下拖曳旋轉 · 滾輪縮放 · 點主管寫指示 · 點會議螢幕看議程 · 點氣泡閱讀全文");
        }
        private double Now{get{return clock!=null?clock():watch.Elapsed.TotalSeconds;}}
        internal double TripDuration{get{return trip==null?0:trip.Duration;}}
        internal string DeliveryAction{get{return trip==null?null:trip.Sample(Now-since).Action;}}
        internal bool FocusWork{get{return focus;}set{if(focus!=value || bossView && value){focus=value;bossView=false;CameraChanged();}}}
        internal bool Labels{get{return labels;}set{labels=value;Invalidate();}}
        internal void Home(){focus=false;Camera(0);}
        internal void Camera(int view)
        {
            bossView=view==4;if(bossView)focus=false;
            yaw=bossView?.54:view==1?1.27:view==2?.001:view==3?0:.43;
            pitch=bossView?.38:view==1?.27:view==2?1.50:view==3?.33:.55;zoom=1;CameraChanged();
        }
        private void CameraChanged(){viewDirty=roomDirty=true;Invalidate();}
        internal void SelectSeat(int seat){if(selection!=seat){selection=seat;roomDirty=true;Invalidate();}}
        internal void Activity(string id,string kind){if(pulseId==id && pulse==kind)return;pulseId=id;pulse=kind;Invalidate();}
        private void ResetDeliveries(){deliveries.Clear();delivering=null;trip=null;roomDirty=true;}
        internal void Bind(CrewState next,int count,bool active,bool initial)
        {
            if(initial){guideUntil=-1;ResetDeliveries();seen.Clear();pulse=null;pulseId=null;}
            state=next;documents=count;running=active;roomDirty=true;
            if(next!=null && (floor==null || floor.Seats.Length!=next.Members.Length)){ResetDeliveries();floor=new StudioFloor(next.Members.Length);CameraChanged();}
            var current=new HashSet<string>();
            if(next!=null)foreach(var report in next.Reports){
                string key=report.Turn+"|"+report.File;current.Add(key);
                if(seen.Add(key) && !initial && motion && report.Seat>=0 && report.Seat<floor.Seats.Length && File.Exists(report.File))deliveries.Enqueue(report);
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
            if(guideUntil>=0 && Now>=guideUntil){guideUntil=-1;roomDirty=true;Animate();}
            if(trip!=null && Now-since>=trip.Duration){trip=null;delivering=null;roomDirty=true;Animate();}
        }
        private void Animate()
        {
            bool visible=Visible && !suspended && !IsDisposed && motion;
            if(visible)StartDelivery();
            bool live=visible && (running || trip!=null || guideUntil>=0);
            if(live)watch.Start();else watch.Stop();
            frames.Enabled=live && clock==null;
        }
        internal string Pose(int i)
        {
            if(delivering!=null && delivering.Seat==i){string a=DeliveryAction;return a=="打字"?a:"歸檔";}
            if(i<0)return guideUntil>=0?"主管指導":"主管";
            if(state==null)return "等候";
            if(i==state.Next && (state.Status=="需處理" || state.Status=="已停止" || state.Status=="已暫停"))return state.Status;
            if(i==state.Next && running && state.InFlight!=null){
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
        private bool Moving(int i){return delivering!=null && delivering.Seat==i || i<0 && guideUntil>=0 || motion && running && i>=0 && i==state.Next;}
        private void DrawActor(int i,StudioPose pose,double time)
        {
            renderer.ObjectId=i;StudioFurniture.Chair(renderer,floor.Home(i),pose.Chair,i<0?0x8a7554:StudioRenderer.Blend(StudioFurniture.Coats[i],0x49565b,.36));
            StudioPeople.Draw(renderer,pose,i,time,floor.Boss.Origin,i<0?-1:state.Members[i].Appearance(i));
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);if(Width<8 || Height<8 || suspended)return;
            if(state==null || floor==null){e.Graphics.Clear(Ui.Dark?Color.FromArgb(37,49,53):Color.FromArgb(238,239,230));return;}
            Advance();
            double factor=quality==1?Math.Min(1.4,Math.Min(1440.0/Width,960.0/Height)):quality==2?Math.Min(.82,Math.Min(710.0/Width,490.0/Height)):Math.Min(1,Math.Min(1060.0/Width,710.0/Height));
            int w=(int)Math.Round(Width*factor),h=(int)Math.Round(Height*factor);
            if(renderer==null || canvasW!=w || canvasH!=h){
                if(renderer!=null)renderer.Dispose();canvasW=w;canvasH=h;renderer=new StudioRenderer(w,h,floor,yaw,pitch,zoom,focus);roomDirty=true;viewDirty=false;
            }else if(viewDirty){renderer.SetView(floor,yaw,pitch,zoom,focus);viewDirty=false;}
            if(bossView)renderer.CenterOn(floor.Boss.At(0,.94,.30),zoom);
            string signature=Ui.Dark+"/"+(int)Ui.Body.SizeInPoints+"/"+(delivering==null?-3:delivering.Seat)+"/"+(running && motion?state.Next:-3);
            int first=focus && floor.Seats.Length==1?0:-1;
            if(roomDirty || staticSignature!=signature){
                StudioFurniture.Room(renderer,floor,state,selection,Ui.Dark);
                for(int i=first;i<floor.Seats.Length;i++)if(!Moving(i))DrawActor(i,Actor(i),0);
                renderer.SaveRoom();roomDirty=false;staticSignature=signature;
            }
            renderer.BeginFrame();var packet=trip==null?new StudioPose():trip.Sample(Now-since);
            StudioFurniture.Drawer(renderer,floor.Cabinet,packet.Drawer,packet.Placed>.5);
            for(int i=first;i<floor.Seats.Length;i++)if(Moving(i))DrawActor(i,Actor(i),motion?Now:0);
            var g=e.Graphics;g.InterpolationMode=InterpolationMode.HighQualityBilinear;g.PixelOffsetMode=PixelOffsetMode.Half;
            if(w==Width && h==Height)g.DrawImageUnscaled(renderer.Image(),0,0);else g.DrawImage(renderer.Image(),ClientRectangle);
            g.SmoothingMode=SmoothingMode.AntiAlias;Overlay(g);
        }
        private PointF P(StudioPoint p){var v=renderer.Point(p);return new PointF(v.X*Width/canvasW,v.Y*Height/canvasH);}
        private static Color Mix(Color a,Color b,double v){return Color.FromArgb((int)(a.R+(b.R-a.R)*v),(int)(a.G+(b.G-a.G)*v),(int)(a.B+(b.B-a.B)*v));}
        private void Overlay(Graphics g)
        {
            hits.Clear();if(!labels)return;var taken=new List<RectangleF>();var replies=new List<CrewReport>();
            var chosen=state.Reports.LastOrDefault(r=>r.Seat==selection);
            var latest=running && live!=null && live.Discussion!=null && live.Discussion==state.InFlight?new CrewReport{Seat=state.Next,Text=live.Text,Turn=live.Turn}:state.Reports.LastOrDefault();
            if(chosen!=null && chosen!=latest && (latest==null || chosen.Seat!=latest.Seat) && Width>900*g.DpiX/96f)replies.Add(chosen);
            if(latest!=null)replies.Add(latest);
            // Reserve the reading area first so that badges can never cover a speech bubble.
            for(int i=0;i<replies.Count;i++){
                var reply=replies[i];if(reply.Seat<0 || reply.Seat>=floor.Seats.Length)continue;
                var actor=Actor(reply.Seat);var head=P(actor.Position.Add(0,1.46+actor.Stand*.22,0));
                float x=replies.Count==1?Math.Max(Width*.23f,Math.Min(Width*.77f,head.X)):Width*(i==0?.25f:.75f);
                Bubble(g,new PointF(x,Ui.Small.Height+14),head,reply,StudioRenderer.ColorOf(StudioFurniture.Coats[reply.Seat]),taken);
            }
            var archive=P(floor.Cabinet.At(0,1.73,0));Nameplate(g,archive,"檔案櫃  "+documents,StudioRenderer.ColorOf(0x417467),-2,taken);
            if(!(focus && floor.Seats.Length==1) && Width>=500)Nameplate(g,P(Actor(-1).Position.Add(0,.04,.46)),guideUntil>=0?"主管 · 已送出指導":"你 · 主管",StudioRenderer.ColorOf(0x99713a),-1,taken);
            for(int i=0;i<floor.Seats.Length;i++){
                bool show=i==selection || running && state.Next==i || delivering!=null && delivering.Seat==i;
                if(!show)continue;
                var pos=Actor(i);string caption=state.Members[i].Role+" · "+(delivering!=null && delivering.Seat==i?pos.Action:running && state.Next==i?Pose(i):state.Members[i].Service);
                Nameplate(g,P(pos.Position.Add(0,.015,.38)),caption,StudioRenderer.ColorOf(StudioFurniture.Coats[i]),i,taken);
            }
        }
        private RectangleF Place(PointF point,float width,float height,List<RectangleF> taken)
        {
            width=Math.Max(1,Math.Min(width,Width-8));float left=Math.Max(4,Math.Min(Width-width-4,point.X-width/2));
            float y=Math.Max(4,Math.Min(Height-height-4,point.Y-height/2));
            for(int radius=0;radius<8;radius++)foreach(int direction in new[]{1,-1}){
                var box=new RectangleF(left,y+radius*(height+4)*direction,width,height);
                if(box.Y<2 || box.Bottom>Height-2 || taken.Any(r=>r.IntersectsWith(box)))continue;taken.Add(box);return box;
            }
            return RectangleF.Empty;
        }
        private void Nameplate(Graphics g,PointF point,string text,Color c,int seat,List<RectangleF> taken)
        {
            var font=Ui.Small;var sz=TextRenderer.MeasureText(text,font);
            var r=Place(point,Math.Min(Math.Max(55,sz.Width+17),Width*.42f),font.Height+9,taken);
            if(r.IsEmpty)return;
            using(var path=Rounded(r,8))using(var b=new SolidBrush(seat==selection?Mix(c,Color.White,.78):Ui.Dark?Color.FromArgb(244,48,58,66):Color.FromArgb(245,255,255,251)))
            using(var pen=new Pen(seat==selection?c:Color.FromArgb(90,c))){g.FillPath(b,path);g.DrawPath(pen,path);}
            TextRenderer.DrawText(g,text,font,Rectangle.Round(r),seat==selection||!Ui.Dark?Color.FromArgb(43,57,58):Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            hits.Add(new Hit{Area=r,Seat=seat});
        }
        private void Bubble(Graphics g,PointF point,PointF speaker,CrewReport report,Color c,List<RectangleF> taken)
        {
            var font=Ui.Body;string body=(report.Text??"").Trim();if(body.Length==0)return;
            float unit=g.DpiX/96f;bool narrow=Width<530*unit || Height<200*unit;
            float width=narrow?Width-14*unit:Math.Min(Width-16*unit,Math.Max(210*unit,Width*.35f));
            int padding=(int)Math.Ceiling(9*unit);
            int fontHeight=TextRenderer.MeasureText(g,"額度 Ag",font).Height;
            int lines=narrow?2:Height>470*unit?5:3;
            int headHeight=TextRenderer.MeasureText(g,"模型",Ui.Bold).Height;
            int textWidth=Math.Max(1,(int)width-2*padding);
            const TextFormatFlags flags=TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.TextBoxControl;
            string excerpt=RelayJson.Short(body,600);
            int natural=TextRenderer.MeasureText(g,excerpt,font,new Size(textWidth,int.MaxValue),flags).Height;
            int content=Math.Min(lines*fontHeight,natural);
            float height=Math.Min(Height-9,headHeight+content+2*padding+3);
            if(height<headHeight+padding)return;
            PointF anchor=narrow?new PointF(Width*.5f,Height-height*.5f-5):new PointF(point.X,height*.5f+6);
            var r=Place(anchor,width,height,taken);if(r.IsEmpty)return;
            float tailX=Math.Max(r.Left+16,Math.Min(r.Right-16,speaker.X));
            using(var fill=new SolidBrush(Ui.Dark?Color.FromArgb(52,61,72):Color.FromArgb(255,254,249)))
            using(var path=Rounded(r,12*unit))using(var pen=new Pen(Color.FromArgb(160,c),1.3f*unit)){
                if(!narrow)using(var connector=new Pen(Color.FromArgb(90,c),1.2f*unit)){connector.DashStyle=DashStyle.Dot;g.DrawLine(connector,new PointF(tailX,r.Bottom+7),speaker);}
                g.FillPath(fill,path);g.DrawPath(pen,path);
                if(!narrow){var tail=new[]{new PointF(tailX-7,r.Bottom-1),new PointF(tailX,r.Bottom+6),new PointF(tailX+7,r.Bottom-1)};g.FillPolygon(fill,tail);g.DrawLines(pen,tail);}
            }
            var area=Rectangle.Round(r);area.Inflate(-padding,-padding);
            var title=new Rectangle(area.X,area.Y,area.Width,headHeight);
            TextRenderer.DrawText(g,state.Members[report.Seat].Service+" · "+state.Members[report.Seat].Role,Ui.Bold,title,Ui.Dark?Color.White:StudioRenderer.ColorOf(0x344b52),TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
            area.Y+=headHeight+3;area.Height=Math.Max(1,area.Height-headHeight-3);
            TextRenderer.DrawText(g,excerpt,font,area,Ui.Dark?Color.White:Color.FromArgb(43,55,62),flags);
            hits.Add(new Hit{Area=r,Seat=report.Seat,Turn=report.Turn});
        }
        private static GraphicsPath Rounded(RectangleF r,float n)
        {var p=new GraphicsPath();n=Math.Min(n,Math.Min(r.Width,r.Height)/2);float d=n*2;p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
        private int ObjectAt(Point p){return renderer==null?StudioRenderer.Scenery:renderer.Pick(p.X*canvasW/Math.Max(1,Width),p.Y*canvasH/Math.Max(1,Height));}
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
            base.OnMouseUp(e);if(!dragging)return;dragging=false;Capture=false;if(moved)return;
            var hit=hits.LastOrDefault(h=>h.Area.Contains(e.Location));int id=hit==null?ObjectAt(e.Location):hit.Seat;
            if(hit!=null && hit.Turn!=null){if(ReplyOpened!=null)ReplyOpened(hit.Turn);}
            else if(id==-2){if(CabinetOpened!=null)CabinetOpened();}
            else if(id==-1){if(BossSelected!=null)BossSelected();}
            else if(id==-3){if(AgendaOpened!=null)AgendaOpened();}
            else if(id>=0 && SeatSelected!=null)SeatSelected(id);
        }
        protected override void OnMouseWheel(MouseEventArgs e){base.OnMouseWheel(e);zoom=Math.Min(2.25,Math.Max(.70,zoom+Math.Sign(e.Delta)*.12));CameraChanged();}
        protected override bool IsInputKey(Keys key){return key==Keys.Left || key==Keys.Right || key==Keys.Up || key==Keys.Down || base.IsInputKey(key);}
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);switch(e.KeyCode){case Keys.B:if(BossSelected!=null)BossSelected();return;case Keys.G:if(AgendaOpened!=null)AgendaOpened();return;case Keys.Left:yaw-=.15;break;case Keys.Right:yaw+=.15;break;
                case Keys.Up:pitch=Math.Min(1.53,pitch+.12);break;case Keys.Down:pitch=Math.Max(.16,pitch-.12);break;case Keys.Home:Home();return;default:return;}
            CameraChanged();
        }
        protected override void Dispose(bool disposing){if(disposing){frames.Dispose();help.Dispose();if(renderer!=null)renderer.Dispose();}base.Dispose(disposing);}
    }
}
