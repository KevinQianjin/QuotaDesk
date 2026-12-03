using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class CrewScene : Control
    {
        private struct V
        {
            internal float X,Y,Z;
            internal V(double x,double y,double z){X=(float)x;Y=(float)y;Z=(float)z;}
            internal V Add(double x,double y,double z){return new V(X+x,Y+y,Z+z);}
        }
        private sealed class Hit { internal RectangleF Area;internal int Seat;internal string Turn; }
        private readonly List<Hit> hits=new List<Hit>();
        private readonly Queue<CrewReport> deliveries=new Queue<CrewReport>();
        private readonly HashSet<string> seen=new HashSet<string>();
        private readonly Timer frames=new Timer{Interval=50};
        private readonly System.Diagnostics.Stopwatch watch=System.Diagnostics.Stopwatch.StartNew();
        private static readonly Color[] accents={Color.FromArgb(63,126,153),Color.FromArgb(211,126,64),Color.FromArgb(88,141,116),Color.FromArgb(136,111,172),Color.FromArgb(158,103,127),Color.FromArgb(87,128,190)};
        private static readonly V cabinet=new V(3.15,0,-1.6);
        private CrewState state;
        private CrewReport delivering;
        private double since,yaw=.18,zoom=1;
        private int selection=-1,documents;
        private string pulse,pulseId;
        private bool running,motion=true,dragging,moved;
        private Point drag;
        private float unit,cx,cy;
        private readonly ToolTip help=new ToolTip();
        internal event Action<int> SeatSelected;
        internal event Action CabinetOpened;
        internal event Action<string> ReplyOpened;
        internal event Action BossSelected;
        internal bool Motion{get{return motion;}set{motion=value;if(!value){deliveries.Clear();delivering=null;}Animate();Invalidate();}}

        internal CrewScene()
        {
            Name="CrewScene";AccessibleName="協作指揮室 3D 場景";AccessibleRole=AccessibleRole.Graphic;Dock=DockStyle.Fill;TabStop=true;
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.Selectable,true);
            frames.Tick+=(s,e)=>{if(delivering!=null && watch.Elapsed.TotalSeconds-since>=3.4)delivering=null;NextDelivery();Animate();Invalidate();};
            VisibleChanged+=(s,e)=>{NextDelivery();Animate();};help.SetToolTip(this,"拖曳旋轉 · 滾輪縮放 · 點人物查看任務 · 點氣泡閱讀全文");
        }
        internal void Home(){yaw=.18;zoom=1;Invalidate();}
        internal void SelectSeat(int seat){selection=seat;Invalidate();}
        internal void Activity(string id,string kind){pulseId=id;pulse=kind;Invalidate();}
        internal void Bind(CrewState next,int count,bool active,bool initial)
        {
            state=next;documents=count;running=active;
            if(initial){seen.Clear();deliveries.Clear();delivering=null;pulse=null;pulseId=null;}
            var reports=next==null?new List<CrewReport>():next.Reports;
            var current=new HashSet<string>();
            foreach(var report in reports){string key=report.Turn+"|"+report.File;current.Add(key);
                if(seen.Add(key) && !initial && report.File!=null && Motion)deliveries.Enqueue(report);}
            seen.IntersectWith(current);NextDelivery();Animate();Invalidate();
        }
        internal void DeliverBoss(string file){if(!Motion || !System.IO.File.Exists(file))return;deliveries.Enqueue(new CrewReport{Seat=-1,File=file});NextDelivery();Animate();}
        private double Trip{get{return delivering==null?0:Math.Min(1,Math.Max(0,(watch.Elapsed.TotalSeconds-since-.48)/2.92));}}
        private V Walking(V home){double step=Math.Min(1,Math.Min(Trip*2.7,(1-Trip)*2.7));var dest=cabinet.Add(-.53,0,.49);return new V(home.X+(dest.X-home.X)*step,0,home.Z+(dest.Z-home.Z)*step);}
        private void NextDelivery()
        {if(Visible && delivering==null && deliveries.Count>0){delivering=deliveries.Dequeue();since=watch.Elapsed.TotalSeconds;}}
        private void Animate(){frames.Enabled=Visible && motion && (running || delivering!=null || deliveries.Count>0) && !IsDisposed;}
        internal string Pose(int i)
        {
            if(delivering!=null && delivering.Seat==i)return watch.Elapsed.TotalSeconds-since<.48?"打字":"歸檔";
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
        private V Desk(int i,int count)
        {
            // Arrange individual stations around the open side of the floor, leaving the archive to the east.
            double angle=(153-i*(count==2?118:218.0/Math.Max(1,count-1)))*Math.PI/180;
            return new V(Math.Cos(angle)*2.65,0,Math.Sin(angle)*1.95);
        }
        private float Depth(V p){return (float)(p.X*Math.Sin(yaw)+p.Z*Math.Cos(yaw));}
        private PointF P(V p)
        {
            double d=Depth(p),x=p.X*Math.Cos(yaw)-p.Z*Math.Sin(yaw),scale=unit*16/(16-d*.48);
            return new PointF(cx+(float)(x*scale),cy+(float)((d*.48-p.Y*.89)*scale));
        }
        private PointF[] Poly(params V[] points){return points.Select(P).ToArray();}
        private static Color Mix(Color a,Color b,double v){return Color.FromArgb((int)(a.R+(b.R-a.R)*v),(int)(a.G+(b.G-a.G)*v),(int)(a.B+(b.B-a.B)*v));}
        private void Fill(Graphics g,Color c,params V[] shape){using(var b=new SolidBrush(c))g.FillPolygon(b,Poly(shape));}
        private void Line(Graphics g,Color color,float width,V a,V b){using(var pen=new Pen(color,Math.Max(1,width))){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawLine(pen,P(a),P(b));}}
        private void Box(Graphics g,V center,double w,double h,double l,Color top)
        {
            V[] bottom={center.Add(-w/2,0,-l/2),center.Add(w/2,0,-l/2),center.Add(w/2,0,l/2),center.Add(-w/2,0,l/2)};
            V[] up=bottom.Select(p=>p.Add(0,h,0)).ToArray();
            foreach(int i in Enumerable.Range(0,4).OrderBy(k=>Depth(bottom[k])+Depth(bottom[(k+1)%4]))){
                int j=(i+1)%4;Fill(g,Mix(top,Color.FromArgb(35,48,62),i%2==0?.22:.33),bottom[i],bottom[j],up[j],up[i]);}
            Fill(g,top,up);
        }
        private void Ball(Graphics g,V at,float radius,Color color)
        {var p=P(at);float r=unit*radius;using(var b=new SolidBrush(color))g.FillEllipse(b,p.X-r,p.Y-r*1.06f,r*2,r*2.12f);}
        private void Room(Graphics g)
        {
            bool dark=Ui.Dark;Color surface=dark?Color.FromArgb(57,69,77):Color.FromArgb(225,229,222);
            Fill(g,Color.FromArgb(30,64,79,78),new V(-4.36,-.34,-2.83),new V(4.42,-.34,-2.83),new V(4.42,-.34,3.12),new V(-4.36,-.34,3.12));
            Box(g,new V(0,-.22,0),8.6,.22,5.85,surface);
            Color grid=Color.FromArgb(dark?35:42,dark?Color.White:Color.FromArgb(94,119,117));
            for(int n=-4;n<=4;n++)Line(g,grid,1,new V(n,0,-2.85),new V(n,0,2.85));
            for(int n=-2;n<=2;n++)Line(g,grid,1,new V(-4.2,0,n),new V(4.2,0,n));
        }
        private void Table(Graphics g,V p,Color c)
        {
            var foot=P(p.Add(.08,0,.12));using(var shade=new SolidBrush(Color.FromArgb(34,54,62,56)))g.FillEllipse(shade,foot.X-unit*.64f,foot.Y-unit*.18f,unit*1.32f,unit*.39f);
            Color wood=Ui.Dark?Color.FromArgb(110,102,91):Color.FromArgb(205,180,144);
            foreach(double x in new[]{-.38,.38})foreach(double z in new[]{-.20,.20})Box(g,p.Add(x,0,z),.075,.44,.075,Mix(wood,Color.Black,.21));
            Box(g,p.Add(0,.44,0),1.06,.105,.65,wood);
            Box(g,p.Add(0,.545,.13),.32,.022,.14,Color.FromArgb(56,72,83));
            Box(g,p.Add(0,.552,-.09),.075,.12,.075,Color.FromArgb(69,83,90));
            Box(g,p.Add(0,.64,-.09),.46,.26,.046,Color.FromArgb(54,72,82));
            Fill(g,Mix(c,Color.White,.55),p.Add(-.2,.67,-.062),p.Add(.2,.67,-.062),p.Add(.2,.87,-.062),p.Add(-.2,.87,-.062));
        }
        private void Cabinet(Graphics g)
        {
            Color c=Ui.Dark?Color.FromArgb(102,134,133):Color.FromArgb(137,166,158);
            Box(g,cabinet,1.02,1.28,.75,c);
            double drawer=delivering==null?0:Math.Max(0,1-Math.Abs(Trip-.50)*6)*.34;
            for(int j=0;j<3;j++){double front=.394+(j==1?drawer:0);if(j==1 && drawer>.01)Box(g,cabinet.Add(0,.51,front-drawer*.47),.83,.06,drawer,Color.FromArgb(84,110,105));
                Box(g,cabinet.Add(0,.08+j*.39,front),.87,.32,.065,Mix(c,Color.White,.12));Box(g,cabinet.Add(0,.24+j*.39,front+.046),.28,.038,.044,Color.FromArgb(69,85,85));}
            if(drawer>.16){double slide=Math.Max(0,Math.Min(1,(Trip-.4)*5));Box(g,cabinet.Add(-.40*(1-slide),.64,.74-.28*slide),.32,.029,.23,Color.FromArgb(250,236,186));}
            Box(g,cabinet.Add(-.13,1.28,.02),.44,.045,.32,Color.FromArgb(225,203,147));
            var center=P(cabinet.Add(0,.65,0));hits.Add(new Hit{Area=new RectangleF(center.X-unit*.56f,center.Y-unit*.74f,unit*1.12f,unit*1.49f),Seat=-2});
        }
        private void Person(Graphics g,V p,Color accent,string pose,double t,bool boss)
        {
            Color skin=Color.FromArgb(226,180,144),ink=Color.FromArgb(57,63,68);
            double swing=pose=="歸檔"?Math.Sin(t*13)*.15:0,lean=pose=="思考"?.065:0;
            var shadow=P(p.Add(.04,0,.04));using(var shade=new SolidBrush(Color.FromArgb(42,45,53,49)))g.FillEllipse(shade,shadow.X-unit*.22f,shadow.Y-unit*.066f,unit*.48f,unit*.14f);
            V hips=p.Add(0,.38,0),leftFoot=p.Add(-.095,.045,swing),rightFoot=p.Add(.095,.045,-swing);
            Line(g,ink,unit*.096f,hips.Add(-.075,0,0),leftFoot);Line(g,ink,unit*.096f,hips.Add(.075,0,0),rightFoot);
            Ball(g,leftFoot.Add(0,0,.045),.062f,ink);Ball(g,rightFoot.Add(0,0,.045),.062f,ink);
            V chest=p.Add(0,.59,lean);Line(g,accent,unit*.29f,hips,chest);
            V head=p.Add(lean,.855,lean+.02);Ball(g,head,.16f,skin);Ball(g,head.Add(0,.074,-.048),.132f,boss?Color.FromArgb(110,98,83):ink);
            V face=head.Add(0,-.025,.128);Ball(g,face.Add(-.052,.024,0),.015f,ink);Ball(g,face.Add(.045,.024,0),.015f,ink);
            Line(g,Mix(accent,Color.White,.59),unit*.035f,chest.Add(-.075,.006,.118),chest.Add(.051,-.07,.13));
            V shoulder=chest.Add(.13,.013,0),left=chest.Add(-.13,.013,0),rightHand=p.Add(.17,.37,.08),leftHand=p.Add(-.16,.38,.08);
            if(pose=="思考")rightHand=head.Add(.09,-.09,.10);
            if(pose=="打字"){rightHand=p.Add(.16,.50+Math.Sin(t*12)*.035,-.23);leftHand=p.Add(-.14,.50-Math.Sin(t*12)*.035,-.23);}
            if(pose=="驗核" || pose=="歸檔" && Trip<.50){leftHand=p.Add(-.12,.56,.20);rightHand=p.Add(.14,.59,.17);Box(g,p.Add(0,.53,.18),.26,.19,.032,Color.FromArgb(248,239,204));}
            if(pose=="發言")rightHand=p.Add(.30,.71+Math.Sin(t*4)*.045,.10);
            if(pose=="已回報"){rightHand=p.Add(.21,.54,.16);leftHand=p.Add(-.16,.40,.07);}
            if(pose=="需處理")rightHand=head.Add(.14,.03,0);
            if(pose=="已暫停"){rightHand=p.Add(-.04,.49,.15);leftHand=p.Add(.05,.5,.15);}
            if(pose=="已停止"){rightHand=p.Add(.12,.26,.04);leftHand=p.Add(-.12,.26,.04);}
            if(pose=="驗核"){V focus=rightHand.Add(.04,.13,.09);var glass=P(focus);float radius=unit*.063f;using(var pen=new Pen(ink,Math.Max(1,unit*.022f)))g.DrawEllipse(pen,glass.X-radius,glass.Y-radius,radius*2,radius*2);Line(g,ink,unit*.028f,rightHand,focus);}
            if(pose=="需處理")Ball(g,head.Add(.22,.17,0),.062f,Color.FromArgb(206,111,68));
            if(boss && pose!="歸檔")rightHand=p.Add(.26,.71+Math.Sin(t*3)*.045,.05);
            Line(g,accent,unit*.095f,shoulder,rightHand);Line(g,accent,unit*.095f,left,leftHand);
            Ball(g,rightHand,.050f,skin);Ball(g,leftHand,.050f,skin);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);if(Width<2 || Height<2)return;
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;hits.Clear();
            Color bg1=Ui.Dark?Color.FromArgb(36,45,55):Color.FromArgb(235,240,238),bg2=Ui.Dark?Color.FromArgb(30,35,43):Color.FromArgb(249,246,239);
            using(var brush=new LinearGradientBrush(ClientRectangle,bg1,bg2,68f))g.FillRectangle(brush,ClientRectangle);
            if(state==null || state.Members==null)return;
            unit=(float)(Math.Min(Width/10.5,Height/5.45)*zoom);cx=Width*.5f;cy=Height*.57f;
            Room(g);var items=new List<Tuple<float,Action>>();var labelItems=new List<Action>();var taken=new List<RectangleF>();var replies=new List<Tuple<PointF,CrewReport,Color>>();
            var boss=new V(-.55,0,-.65);bool bossWalk=delivering!=null && delivering.Seat==-1;V supervisor=bossWalk?Walking(boss):boss;
            Box(g,boss,.76,.06,.64,Color.FromArgb(216,188,127));items.Add(Tuple.Create(Depth(supervisor),(Action)(()=>Person(g,supervisor.Add(0,.06,0),Color.FromArgb(168,129,64),bossWalk?"歸檔":"主管",motion?watch.Elapsed.TotalSeconds:0,true))));
            items.Add(Tuple.Create(Depth(cabinet),(Action)(()=>Cabinet(g))));
            double t=motion?watch.Elapsed.TotalSeconds:0;
            for(int i=0;i<state.Members.Length;i++){
                int seat=i;V desk=Desk(i,state.Members.Length);var member=state.Members[i];Color c=accents[i%accents.Length];string pose=Pose(i);
                items.Add(Tuple.Create(Depth(desk),(Action)(()=>Table(g,desk,c))));
                V home=desk.Add(-.05,0,.49),person=home;
                if(pose=="歸檔")person=Walking(home);
                V actor=person;items.Add(Tuple.Create(Depth(actor),(Action)(()=>Person(g,actor,c,pose,t+seat,false))));
                var report=state.Reports.LastOrDefault(r=>r.Seat==seat);
                labelItems.Add(()=>{
                    var ap=P(actor.Add(0,.55,0));hits.Add(new Hit{Area=new RectangleF(ap.X-unit*.35f,ap.Y-unit*.57f,unit*.70f,unit*1.15f),Seat=seat});
                    var point=P(desk.Add(0,0,.82));Nameplate(g,point,member.Role+" · "+member.Service,c,seat,taken);
                    if(report!=null && (seat==selection || report==state.Reports.LastOrDefault()))replies.Add(Tuple.Create(P(actor.Add(0,1.09,0)),report,c));
                    else if(seat==state.Next && (running || pose=="需處理" || pose=="已停止" || pose=="已暫停"))Nameplate(g,P(actor.Add(0,1.22,0)),pose+(running?"…":""),c,seat,taken);
                });
            }
            foreach(var obj in items.OrderBy(x=>x.Item1))obj.Item2();
            Nameplate(g,P(supervisor.Add(0,1.21,0)),"你 · 主管",Color.FromArgb(145,103,38),-1,taken);
            Nameplate(g,P(cabinet.Add(0,1.59,0)),"檔案櫃  "+documents,Color.FromArgb(66,102,89),-2,taken);
            foreach(var label in labelItems)label();
            var visible=replies.OrderBy(r=>r.Item1.X).ToList();
            if(Width<450 && visible.Count>1)visible=new List<Tuple<PointF,CrewReport,Color>>{visible.LastOrDefault(r=>r.Item2.Seat==selection)??visible.Last()};
            for(int i=0;i<visible.Count;i++){
                var reply=visible[i];float x=visible.Count==1?reply.Item1.X:Width*(i==0?.26f:.74f);
                Bubble(g,new PointF(x,Ui.Small.Height+18),reply.Item1,reply.Item2,reply.Item3,taken);
            }
        }
        private RectangleF Place(PointF point,float width,float height,List<RectangleF> taken)
        {
            width=Math.Min(width,Width-6);var r=new RectangleF(Math.Max(3,Math.Min(Width-width-3,point.X-width/2)),Math.Max(3,Math.Min(Height-height-3,point.Y-height/2)),width,height);
            for(int i=0;i<6 && taken.Any(v=>v.IntersectsWith(r));i++){
                float y=point.Y-height/2+(i%2==0?-1:1)*(i/2+1)*(height+3);r.Y=Math.Max(3,Math.Min(Height-height-3,y));}
            taken.Add(r);return r;
        }
        private void Nameplate(Graphics g,PointF point,string text,Color c,int seat,List<RectangleF> taken)
        {
            var font=Ui.Small;var sz=TextRenderer.MeasureText(text,font);
            var r=Place(point,Math.Min(Math.Max(55,sz.Width+17),Width*.42f),font.Height+9,taken);
            using(var path=Rounded(r,8))using(var b=new SolidBrush(seat==selection?Mix(c,Color.White,.78):Ui.Dark?Color.FromArgb(244,48,58,66):Color.FromArgb(245,255,255,251)))
            using(var pen=new Pen(seat==selection?c:Color.FromArgb(90,c))){g.FillPath(b,path);g.DrawPath(pen,path);}
            TextRenderer.DrawText(g,text,font,Rectangle.Round(r),seat==selection||!Ui.Dark?Color.FromArgb(43,57,58):Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            hits.Add(new Hit{Area=r,Seat=seat});
        }
        private void Bubble(Graphics g,PointF point,PointF speaker,CrewReport report,Color c,List<RectangleF> taken)
        {
            var font=Ui.Small;string body=RelayJson.Short((report.Text??"").Replace("\n"," ").Trim(),64);if(body.Length==0)return;
            float w=Math.Min(220,Math.Max(104,Width*.29f));var r=Place(point,w,font.Height*2+13,taken);
            float tailX=Math.Max(r.Left+16,Math.Min(r.Right-16,speaker.X));
            using(var connector=new Pen(Color.FromArgb(78,c),1.3f)){connector.DashStyle=DashStyle.Dot;g.DrawLine(connector,new PointF(tailX,r.Bottom+5),speaker);}
            using(var fill=new SolidBrush(Ui.Dark?Color.FromArgb(64,72,87):Color.White))
            using(var path=Rounded(r,13))using(var pen=new Pen(Color.FromArgb(160,c),1.3f)){
                g.FillPath(fill,path);g.DrawPath(pen,path);
                var tail=new[]{new PointF(tailX-8,r.Bottom-1),new PointF(tailX,r.Bottom+6),new PointF(tailX+8,r.Bottom-1)};g.FillPolygon(fill,tail);g.DrawLines(pen,tail);}
            var area=Rectangle.Round(r);area.Inflate(-9,-4);TextRenderer.DrawText(g,body,font,area,Ui.Dark?Color.White:Color.FromArgb(43,55,62),TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            hits.Add(new Hit{Area=r,Seat=report.Seat,Turn=report.Turn});
        }
        private static GraphicsPath Rounded(RectangleF r,float n)
        {var p=new GraphicsPath();n=Math.Min(n,Math.Min(r.Width,r.Height)/2);float d=n*2;p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;Focus();drag=e.Location;dragging=true;moved=false;Capture=true;}
        protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(dragging){int dx=e.X-drag.X;if(moved || Math.Abs(dx)>3){moved=true;yaw+=dx*.009;drag=e.Location;Invalidate();}}else Cursor=hits.Any(h=>h.Area.Contains(e.Location))?Cursors.Hand:Cursors.SizeWE;}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);if(!dragging)return;dragging=false;Capture=false;if(moved)return;var h=hits.LastOrDefault(x=>x.Area.Contains(e.Location));if(h==null)return;
            if(h.Turn!=null){if(ReplyOpened!=null)ReplyOpened(h.Turn);}else if(h.Seat==-2){if(CabinetOpened!=null)CabinetOpened();}else if(h.Seat==-1){if(BossSelected!=null)BossSelected();}else if(SeatSelected!=null)SeatSelected(h.Seat);}
        protected override void OnMouseWheel(MouseEventArgs e){base.OnMouseWheel(e);zoom=Math.Min(1.65,Math.Max(.65,zoom+Math.Sign(e.Delta)*.1));Invalidate();}
        protected override bool IsInputKey(Keys key){return key==Keys.Left || key==Keys.Right || base.IsInputKey(key);}
        protected override void OnKeyDown(KeyEventArgs e){base.OnKeyDown(e);if(e.KeyCode==Keys.Left || e.KeyCode==Keys.Right){yaw+=e.KeyCode==Keys.Left?-.15:.15;Invalidate();}else if(e.KeyCode==Keys.Home)Home();}
        protected override void Dispose(bool disposing){if(disposing){frames.Dispose();help.Dispose();}base.Dispose(disposing);}
    }
}
