using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static class StudioFurniture
    {
        internal static readonly int[] Coats={0x8768b8,0xbd6852,0x238575,0xaa7454,0x4b927f,0xec9d44};
        private const int Oak=0xc38354,Brass=0xe0ad59,Paper=0xffefd5,Metal=0x32464a;
        private static readonly StudioFrame World=new StudioFrame(new StudioPoint(),0);
        internal static void Room(StudioRenderer r,StudioFloor floor,CrewState state,int selected,bool dark,string font=null)
        {
            int light=state.Lighting==0?(dark?3:1):state.Lighting;r.Lighting=light;
            r.ClearGradient(light==1?0xb7d8ea:light==2?0xce8478:0x142036,light==1?0xffedd6:light==2?0xffca91:0x354155);
            double left=floor.Left,right=floor.Right,back=StudioFloor.Back,front=StudioFloor.Front;
            double w=right-left,c=(right+left)/2,extra=r.InFront?6:0;
            r.Box(World,c,-.17,.01,w+.12,.25,front-back+.14,0x394951);
            r.Box(World,c,-.064,.01,w+extra*2,.14,front-back+extra*2,0x9b6446);
            r.TextureMode=2;
            int[] wood={0xd59a68,0xe4aa77,0xe5b685,0xd99e70,0xe5ae79};
            for(int j=0;j<(front+extra-back)/.385;j++){
                double z=back+j*.385,x=left-extra;
                for(int k=0;x<right+extra;k++){
                    double end=Math.Min(right+extra,x+(k==0?1.31+j%3*.67:2.73));
                    r.FloorPatch(x+.004,end-.003,z+.003,z+.382,.018,wood[(j*3+k*2)%wood.Length]);
                    x=end;
                }
            }
            double rug=Math.Max(3.4,floor.TableSpan+.87);
            r.TextureMode=1;
            if(!r.Preview){
                r.Mat(0,1.08,rug,4.96,.020,2.46,0x273d42);
                r.Mat(0,1.08,rug-.04,4.92,.021,2.44,0x948260);
                r.Mat(0,1.08,rug-.10,4.86,.022,2.42,0x385961);
                r.Mat(0,1.08,rug-.24,4.72,.023,2.35,0x879388);
            }
            r.Mat(0,1.08,rug-.27,4.69,.024,2.33,0x476870);
            r.TextureMode=0;
            r.FloorLight(floor.BoardX-floor.BoardWidth*.5);
            r.Shadow(floor.Cabinet,.12,.16,2.65,2.32,.52);
            r.Shadow(floor.Boss,.46,1.37,3.12,2.38,.62);
            r.Shadow(World,0,.84,rug+.6,3.11,.47);
            if(r.BackWallVisible)Gallery(r,floor,state,light,extra,font??Ui.Body.FontFamily.Name);
            if(r.SideWallVisible)ArchiveWall(r,floor,light);
            r.Shadow(World,0,.52,rug+1.3,3.12,.54);
            r.Shadow(floor.Boss,0,.9,3.43,2.55,.51);
            Table(r,floor,false);Table(r,floor,true);
            Desk(r,floor.Boss,false,true);
            for(int i=0;i<floor.Seats.Length;i++){
                Desk(r,floor.Seats[i],i==selected || state.Partner!=null && i==state.Next+1,false);
                if(state.Reports.Any(report=>report.Seat==i))PaperStack(r,floor.Seats[i].Offset(.554,.83,1.013),i,state.Verdict=="退回" && state.Members[i].Reviewer);
            }
            CabinetBody(r,floor.Cabinet);
        }
        private static void ArchiveWall(StudioRenderer r,StudioFloor floor,int light)
        {
            var f=new StudioFrame(new StudioPoint(floor.Right,0,0),-Math.PI/2);
            r.Box(f,.27,1.69,0,7.82,3.38,.11,0xc69065);
            r.Box(f,.27,.425,.073,7.82,.85,.086,0x285758);
            for(double x=-3.51;x<4.15;x+=.235)r.Box(f,x,.422,.121,.014,.822,.02,0x1f4145);
            r.Box(f,.27,.854,.113,7.82,.046,.102,Brass);
            r.Box(f,.27,.083,.127,7.82,.126,.079,0x213e45);
            r.Box(f,.74,1.93,.084,2.96,1.142,.122,0x754327);
            r.Box(f,.74,1.93,.151,2.91,1.09,.028,Brass);
            r.Box(f,.74,1.93,.17,2.85,1.032,.019,Paper);
            r.Panel(f.At(-.595,2.372,.187),f.At(2.075,2.372,.187),f.At(-.595,1.488,.187),StudioMaterials.Window(light));
            for(int i=0;i<2;i++){
                double x=.74+(i==0?-1:1)*1.94;
                r.Box(f,x,1.92,.13,.15,.66,.09,Metal);
                r.Cylinder(f,x,1.95,.199,.146,.538,.153,0xffe9ac);
                r.Cylinder(f,x,2.217,.199,.16,.045,.16,Brass);
                r.Cylinder(f,x,1.684,.199,.16,.045,.16,Brass);
            }
        }
        private static void Gallery(StudioRenderer r,StudioFloor floor,CrewState state,int light,double extra,string font)
        {
            double back=StudioFloor.Back,left=floor.Left-extra,right=floor.Right+extra;
            double bw=floor.BoardWidth,edge=floor.BoardX-bw*.5-.34,top=3.35;
            r.Box(World,(right+left)*.5,2.3,back,right-left,extra>0?5.4:2.2,.13,0xbf8d66);
            double windowLeft=Math.Max(left,edge-Math.Max(10.55,edge-floor.Left+2.65));
            r.Panel(World.At(windowLeft,top,back+.09),World.At(edge,top,back+.09),World.At(windowLeft,.06,back+.09),StudioMaterials.Window(light));
            for(double x=edge;x>=windowLeft;x-=2.20){
                r.Box(World,x,top/2,back+.12,.039,top,.057,0x8a735e);
                r.Box(World,x-.018,top/2,back+.149,.014,top,.011,0xffe9b0);
            }
            r.Box(World,(left+edge)/2,.1,back+.14,edge-left,.2,.24,0x875434);
            r.Box(World,(left+edge)/2,.21,back+.15,edge-left,.04,.30,0xffedc6);
            if(r.InFront){
                for(int i=0;i<6;i++)r.Box(World,(left+right)/2,top+.077+.113*i,back+.28,right-left,.106,.018,0xc68d62+i*0x010201);
            }
            r.Box(World,(right+edge)/2,top/2,back+.11,right-edge,top,.085,0x56352e);
            for(double x=edge+.045;x<right-.02;x+=.119){
                r.Box(World,x,top/2,back+.177,.083,top,.068,0xb2774a);
                r.Box(World,x-.037,top/2,back+.215,.013,top,.009,0xde9d63);
            }
            r.Box(World,(left+right)/2,top+.18,back+.13,right-left,.37,.27,0xbb855b);
            r.Box(World,(left+right)/2,top,back+.23,right-left,.058,.19,0xe19c56);
            r.Box(World,(left+right)/2,top-.024,back+.26,right-left,.035,.19,0xfffbd2);
            r.Box(World,(left+right)/2,top-.018,back+.361,right-left,.026,.04,0xfff7b3);
            r.Box(World,edge+.026,top/2,back+.25,.036,top,.035,0xffdd8a);
            var board=new StudioFrame(new StudioPoint(floor.BoardX,floor.BoardY,back+.274),0);
            r.ObjectId=-3;
            double bh=bw*.435;
            r.Cushion(board,0,0,0,bw+.21,bh+.18,.14,0x442d2a);
            r.Box(board,0,0,.069,bw+.095,bh+.09,.037,Brass);
            r.Box(board,0,0,.091,bw+.053,bh+.051,.028,0x1b3038);
            using(var label=Board(state,font))
                r.Panel(board.At(-bw/2,bh/2,.108),board.At(bw/2,bh/2,.108),board.At(-bw/2,-bh/2,.108),label);
            r.ObjectId=-5;
            // A reading nook beyond the cabinet fills the wider aspect ratios.
            for(int i=0;i<3 && extra>0;i++){
                double y=.76+i*.91,x=floor.Right+1.29;
                r.Box(World,x,y,back+.34,2.49,.085,.49,0xc48655);
                r.Box(World,x,y-.062,back+.49,2.40,.024,.024,0xffe3a2);
                for(int j=0;j<6;j++)r.Box(World,x-.92+j*.151,y+.283,back+.35,.135,.48-(j%3)*.042,.32,new[]{Paper,0x497676,Oak,0x975735,0x374755,0xddb76b}[(j+i*2)%6]);
                if(i!=1)Plant(r,World.Offset(x+.52,y+.05,back+.35),.68);
                else{
                    r.Oval(World,x+.54,y+.275,back+.36,.393,.473,.36,Paper);
                    r.Cylinder(World,x+.54,y+.531,back+.36,.166,.173,.166,Paper);
                }
            }
            r.ObjectId=StudioRenderer.Scenery;
            var tree=World.Offset(floor.Left+.39,.02,back+.58);
            Tree(r,tree,1.04);
            if(edge-floor.Left>4.5)Tree(r,World.Offset(edge-.32,.02,back+.36),.74);
        }
        private static Bitmap Board(CrewState state,string font)
        {
            var b=new Bitmap(1160,504,PixelFormat.Format32bppRgb);
            using(var g=Graphics.FromImage(b))using(var title=new Font(font,42,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var body=new Font(font,31,FontStyle.Regular,GraphicsUnit.Pixel))
            using(var background=new LinearGradientBrush(new Rectangle(0,0,b.Width,b.Height),Color.FromArgb(22,50,70),Color.FromArgb(25,86,93),30)){
                g.FillRectangle(background,0,0,b.Width,b.Height);g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(2,2);
                var white=Color.FromArgb(255,250,230);var mint=Color.FromArgb(152,235,213);
                bool graph;
                using(var style=new StringFormat{Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap,LineAlignment=StringAlignment.Center})
                using(var chalk=new SolidBrush(white))using(var tint=new SolidBrush(mint)){
                long round=state.Status=="已完成"?Math.Max(1,state.Round-1):state.Round;
                string label=Loc.English?"ROUND "+round+"  ·  "+Loc.T(state.Status):Loc.T("第 ")+round+Loc.T(" 輪  ·  ")+state.Status;
                graph=g.MeasureString(label,body).Width<=327;
                g.DrawString(label,body,tint,new RectangleF(22,15,graph?329:532,55),style);
                string agenda=string.IsNullOrWhiteSpace(state.Goal)?Loc.T("會議議程"):state.Goal.Split('\n')[0];
                if(!string.IsNullOrEmpty(state.Delivered))agenda=System.IO.Path.GetFileNameWithoutExtension(state.Delivered);
                g.DrawString(agenda,title,chalk,new RectangleF(22,76,532,69),style);
                var m=state.Members[Math.Max(0,Math.Min(state.Next,state.Members.Length-1))];
                string stage=state.Partner!=null && state.Next+1<state.Members.Length?m.Service+" ＋ "+state.Members[state.Next+1].Service:
                    state.Verdict=="退回"?Loc.T("退回修正 · ")+state.Feedback:state.Status=="已完成" && state.Verdict=="通過"?Loc.T("已驗收 · ")+state.Proof:m.Service+" · "+Loc.T(m.Role);
                g.DrawString(stage,body,chalk,new RectangleF(22,146,532,60),style);
                }
                int n=state.Members.Length;
                for(int i=0;i<n;i++)using(var brush=new SolidBrush(state.Status=="已完成"?mint:i==state.Next || state.Partner!=null && i==state.Next+1?Color.FromArgb(255,202,114):i<state.Next?mint:Color.FromArgb(99,147,152)))
                    g.FillRectangle(brush,30+i*520/n,218,520/n-9,9);
                if(graph)using(var line=new Pen(mint,4)){
                    g.DrawLines(line,new[]{new Point(373,52),new Point(412,34),new Point(452,47),new Point(496,22),new Point(540,32)});
                    foreach(var q in new[]{new Point(373,52),new Point(412,34),new Point(452,47),new Point(496,22),new Point(540,32)})
                        g.FillEllipse(Brushes.Bisque,q.X-6,q.Y-6,12,12);
                }
            }
            return b;
        }
        // Sweep a rounded profile along the arc. Both end caps are semicircles.
        private static StudioPoint[] Outline(StudioFloor floor,bool boss,double radius)
        {
            int steps=boss?12:52;
            var points=new System.Collections.Generic.List<StudioPoint>();
            Func<double,StudioFrame> at=t=>boss?floor.Boss.Offset(t*.63,0,0):floor.AtAngle(t*floor.Arc);
            for(int k=0;k<2;k++){
                int side=k==0?1:-1;
                for(int j=0;j<steps;j++)points.Add(at(side*(2.0*j/steps-1)).At(0,0,StudioFloor.DeskOffset+side*radius));
                for(int j=0;j<=16;j++){
                    double a=Math.PI*j/16;
                    points.Add(at(side).At(side*radius*Math.Sin(a),0,StudioFloor.DeskOffset+side*radius*Math.Cos(a)));
                }
            }
            return points.ToArray();
        }
        private static void Table(StudioRenderer r,StudioFloor floor,bool boss)
        {
            var heights=new[]{.035,.090,.127,.616,.645,.675,.699,.747,.791,.805};
            var radii=new[]{.357,.369,.397,.397,.397,.422,.461,.478,.478,.456};
            int[] tones={0x543b30,Brass,0xa56641,0x743f24,0xffc974,0xfff0bc,0x985835,0xbf8050,0xeabe8d};
            var row=Outline(floor,boss,radii[0]);
            r.ObjectId=boss?-1:StudioRenderer.Scenery;
            for(int j=1;j<heights.Length;j++){
                var next=Outline(floor,boss,radii[j]);
                r.TextureMode=j==3?3:0;
                for(int i=0;i<row.Length;i++){
                    int k=(i+1)%row.Length;
                    var a=row[i].Add(0,heights[j-1],0);var b=row[k].Add(0,heights[j-1],0);
                    var c=next[k].Add(0,heights[j],0);var d=next[i].Add(0,heights[j],0);
                    var dir=b.Minus(a).Unit();
                    double shade=.85+.17*dir.X+.21*dir.Z;
                    r.Face(a,b,c,d,tones[j-1],j>=5 && j<=6?1.22:j==3?shade*.91:shade);
                    if(j==3){
                        int count=Math.Max(1,(int)Math.Round(b.Minus(a).Length/.091));
                        for(int n=0;n<count;n++){
                            var p=StudioPoint.Between(a,b,(n+.5)/count);
                            r.Link(p,p.Add(0,.488,0),.046,.046,0xb87c50,false);
                        }
                    }
                }
                row=next;
            }
            // Bridge the front and rear edges in pairs rather than filling the concave outline as a fan.
            int half=row.Length/2,steps=half-17;double h=heights[heights.Length-1];
            for(int i=0;i<steps;i++)r.Face(row[i].Add(0,h,0),row[i+1].Add(0,h,0),row[half+steps-i-1].Add(0,h,0),row[half+steps-i].Add(0,h,0),boss?0xe3ae72:0xffe4bf);
            foreach(int j in new[]{steps,steps+half}){
                var center=StudioPoint.Between(row[j],row[j+16],.5).Add(0,h,0);
                for(int i=j;i<j+16;i++)r.Face(center,row[i].Add(0,h,0),row[i+1].Add(0,h,0),center,boss?0xe3ae72:0xffe4bf);
            }
        }
        internal static void PaperStack(StudioRenderer r,StudioFrame f,int index,bool revision)
        {
            r.ObjectId=-10-index;
            r.Box(f,0,0,0,.294,.026,.35,revision?0xd96749:0xbf8949);
            r.Box(f,0,.023,0,.267,.017,.317,0xfffaed);
            for(int line=0;line<4;line++)r.Box(f,-.015,.034,-.087+.052*line,line==3?.102:.181,.005,.012,line==0?0x319d8d:0x99aab0);
            r.ObjectId=StudioRenderer.Scenery;
        }
        private static void Desk(StudioRenderer r,StudioFrame f,bool selected,bool supervisor)
        {
            r.ObjectId=supervisor?-1:StudioRenderer.Scenery;
            r.Shadow(f,.052,.83,1.22,1.17,.51,.811);
            if(supervisor)r.ObjectId=-5;
            if(selected)r.Cushion(f,0,.819,.818,.92,.023,.63,0x64eacc);
            r.Cushion(f,0,.836,.818,.83,.028,.56,supervisor?0x283e54:0x425c5a);
            r.Cushion(f,0,.859,.692,.67,.037,.27,0x9d998e);
            for(int row=0;row<3;row++)for(int col=0;col<10;col++)
                r.Box(f,-.274+col*.061,.881,.621+row*.069,.049,.012,.045,0x384649);
            // A low easel, tilted away from the keyboard, keeps faces and gestures visible.
            var a=f.At(-.337,.861,.868);var b=f.At(.337,.861,.868);
            var c=f.At(.337,1.075,1.011);var d=f.At(-.337,1.075,1.011);
            r.Face(a,b,c,d,0x2c4146);
            r.Face(a.Add(0,0,.016),b.Add(0,0,.016),c.Add(0,0,.016),d.Add(0,0,.016),0x64787a);
            r.Link(d,c,.032,.032,0xb0bbad,false);
            r.Link(f.At(-.24,.861,1.09),f.At(-.24,1.028,.989),.035,.035,Metal,false);
            r.Link(f.At(.24,.861,1.09),f.At(.24,1.028,.989),.035,.035,Metal,false);
            r.Oval(f,0,.956,.966,.085,.052,.028,selected?0x7bffda:Paper);
            if(supervisor){
                r.ObjectId=-1;
                Cup(r,f,-.66,.818,1.024,0x1d4251);
                var lamp=f.Offset(.69,.807,.95);
                r.Shadow(lamp,0,0,.59,.45,.35,.818);
                r.Cylinder(lamp,0,.031,0,.307,.06,.307,Brass);
                r.Cylinder(lamp,0,.274,0,.035,.47,.035,Brass);
                r.Oval(lamp,0,.463,0,.217,.16,.217,0xffface);
                r.Taper(lamp,0,.571,0,.45,.166,.45,Brass,false);
                r.Cylinder(lamp,0,.493,0,.456,.029,.456,0xffe5a0);
                r.Oval(lamp,0,.657,0,.072,.052,.072,0xffd780);
                r.Cushion(f,.486,.838,1.185,.329,.064,.232,0x94552c);
                r.Cushion(f,.486,.843,1.188,.312,.036,.238,Paper);
                r.Box(f,.578,.875,1.185,.021,.008,.238,Brass);
            }
        }
        internal static void Cup(StudioRenderer r,StudioFrame f,double x,double y,double z,int color)
        {
            r.Cylinder(f,x,y+.085,z,.16,.17,.16,color);
            r.Cylinder(f,x,y+.167,z,.165,.018,.165,0xffdeb0);
            r.Cylinder(f,x,y+.178,z,.137,.007,.137,0x573526);
            r.Oval(f,x-.093,y+.101,z,.082,.107,.039,color);
        }
        internal static void Chair(StudioRenderer r,StudioFrame f,double slide,int color)
        {
            f=f.Offset(0,0,-StudioFloor.ChairTravel*slide);
            r.Shadow(f,0,0,1.28,1.02,.56);
            r.Cylinder(f,0,.083,0,.58,.075,.58,0x434953);
            r.Cylinder(f,0,.114,0,.545,.025,.545,Brass);
            r.Cylinder(f,0,.28,0,.116,.32,.116,Metal);
            int fabric=r.ObjectId==-1?0x253f54:StudioRenderer.Blend(0x196064,color,.16);
            r.Cushion(f,0,.43,-.05,.76,.18,.68,fabric);
            r.Cushion(f,0,.86,-.333,.816,1.0,.155,Brass);
            r.Cushion(f,0,.865,-.303,.785,.976,.194,fabric);
            foreach(int side in new[]{-1,1}){
                r.Cylinder(f,side*.357,.532,.052,.044,.281,.044,Brass);
                r.Cushion(f,side*.357,.682,-.014,.087,.072,.43,fabric);
            }
        }
        private static void Tree(StudioRenderer r,StudioFrame f,double s)
        {
            r.Shadow(f,.08,.14,1.67*s,1.34*s,.47);
            r.Cylinder(f,0,.31*s,0,.74*s,.62*s,.74*s,0xdab991);
            r.Cylinder(f,0,.056*s,0,.764*s,.077*s,.764*s,Brass);
            r.Cylinder(f,0,.567*s,0,.765*s,.034*s,.765*s,Brass);
            r.Cylinder(f,0,.622*s,0,.69*s,.025*s,.69*s,0x543424);
            r.Link(f.At(0,.62*s,0),f.At(.12*s,2.6*s,0),.11*s,.11*s,0x845330,true);
            var rng=new Random(201);
            int[] leaves={0x3f743f,0x79a447,0x557e42,0x94b63b,0xbac75e};
            for(int i=0;i<18;i++){
                double a=i*2.41,h=1.46+.104*i,t=.77-.018*i;
                var hub=f.At(Math.Sin(a)*s*t,h*s,.4*Math.Cos(a)*s);
                r.Link(f.At(.08*s,(h-.72)*s,0),hub,.037*s,.035*s,0x755336,true);
                for(int j=0;j<(r.Fast?4:11);j++){
                    var p=hub.Add((rng.NextDouble()-.5)*.45*s,(rng.NextDouble()-.5)*.36*s,(rng.NextDouble()-.5)*.32*s);
                    r.Leaf(p,p.Add((rng.NextDouble()-.5)*.49*s,.078*s,.15*s),.159*s,.083*s,leaves[rng.Next(5)]);
                }
            }
        }
        private static void CabinetBody(StudioRenderer r,StudioFrame f)
        {
            r.ObjectId=-2;r.Shadow(f,.10,.12,1.89,1.43,.61);
            foreach(double x in new[]{-.47,.47})foreach(double z in new[]{-.27,.27})r.Cylinder(f,x,.087,z,.093,.132,.093,Metal);
            r.Box(f,0,.751,0,1.24,1.24,.78,0x153c42);r.Box(f,0,1.402,0,1.33,.08,.85,Oak);
            foreach(int sign in new[]{-1,1})r.Box(f,sign*.59,.75,.401,.033,1.16,.026,0x42675e);
            r.Box(f,0,.74,.394,1.13,1.18,.020,0x364d4b);
            DrawerFace(r,f,.355,.42);DrawerFace(r,f,1.10,.42);
            r.Box(f,-.23,1.462,-.06,.43,.045,.28,0x998866);r.Box(f,-.22,1.50,-.07,.4,.033,.27,Paper);
            Plant(r,f.Offset(.34,1.445,-.10),.40);r.ObjectId=StudioRenderer.Scenery;
        }
        private static void DrawerFace(StudioRenderer r,StudioFrame f,double y,double z)
        {
            r.Box(f,0,y,z,1.097,.338,.044,0x326064);
            r.Box(f,-.32,y+.037,z+.029,.20,.081,.016,Brass);r.Box(f,-.32,y+.037,z+.039,.158,.045,.009,Paper);
            foreach(int sign in new[]{-1,1}){
                r.Cylinder(f,.19+sign*.105,y+.038,z+.044,.037,.037,.065,Brass);
                r.Oval(f,-.32+sign*.085,y+.037,z+.042,.013,.013,.009,Metal);
            }
            r.Link(f.At(.085,y+.039,z+.064),f.At(.295,y+.039,z+.064),.029,.031,Brass,false);
            r.Box(f,-.32,y+.042,z+.045,.102,.006,.003,0x82735c);
            r.Box(f,-.321,y+.027,z+.045,.066,.005,.003,0x82735c);
        }
        internal static void Drawer(StudioRenderer r,StudioFrame f,double amount,bool filed)
        {
            r.ObjectId=-2;double z=.42+amount*.38;
            if(amount>.02){
                r.Box(f,0,.59,z-.196,1.06,.055,.405,0x536a60);
                foreach(double x in new[]{-.506,.506})r.Box(f,x,.672,z-.194,.03,.17,.40,0x829589);
                for(int i=0;i<4;i++)r.Box(f,-.22+i*.106,.70,z-.063-i*.072,.53,.183,.026,i%2==0?0xccb27b:0xe3cd9d);
                if(filed)r.Box(f,0,.805,z-.151,.34,.229,.035,0xe4b568);
            }
            DrawerFace(r,f,.725,z);r.ObjectId=StudioRenderer.Scenery;
        }
        private static void Plant(StudioRenderer r,StudioFrame f,double size)
        {
            r.Cylinder(f,0,.19*size,0,.46*size,.37*size,.46*size,0xe7d1aa);
            r.Cylinder(f,0,.368*size,0,.49*size,.063*size,.49*size,0xf2d6ad);
            r.Cylinder(f,0,.402*size,0,.397*size,.011*size,.397*size,0x61574a);
            for(int i=0;i<9;i++){
                double a=i*2.40,x=Math.Cos(a)*size,z=Math.Sin(a)*size,top=(.83+.18*Math.Sin(i*3.7))*size;
                r.Link(f.At(0,.39*size,0),f.At(x*.21,top,z*.21),.027*size,.027*size,0x678361,false);
                var stem=f.At(x*.14,top-.09*size,z*.14);var tip=f.At(x*.36,top+.043*size,z*.36);
                r.Leaf(stem,tip,.137*size,.046*size,i%2==0?0x729a80:0x5b8979);
                r.Link(stem,StudioPoint.Between(stem,tip,.84).Add(0,.009*size,0),.009*size,.009*size,0x91a781,true);

            }
        }
    }
}
