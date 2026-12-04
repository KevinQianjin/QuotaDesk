using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static class StudioFurniture
    {
        internal static readonly int[] Coats={0x417b80,0xca744c,0x7082a5,0x997899,0x74936c,0xbb985d};
        private const int Oak=0xd5ab79,Edge=0xe9c79b,Metal=0x405960,Brass=0xc6a268,Paper=0xf1e9d4;
        private static readonly StudioFrame World=new StudioFrame(new StudioPoint(),0);

        internal static void Room(StudioRenderer r,StudioFloor floor,CrewState state,int selected,bool dark)
        {
            r.Clear(dark);
            double left=floor.Left,right=floor.Right,back=StudioFloor.Back,front=StudioFloor.Front,w=right-left,c=(right+left)/2;
            r.Box(World,c,-.17,.01,w+.12,.25,front-back+.14,0x5e7776);
            r.Box(World,c,-.062,.01,w,.14,front-back,0xbba48b);
            int[] boards=dark?new[]{0x9b8872,0xa49079,0xab967f}:new[]{0xe0c6a5,0xddbf9c,0xe5cbad};
            for(int row=0;row<14;row++){
                double z=back+(row+.5)*(front-back)/14,p=left;int segment=0;
                while(p<right-.008){
                    double end=Math.Min(right,p+(segment==0?1.05+(row%3)*.63:2.22));
                    double half=(front-back)/28-.005;
                    int tint=boards[(row*7+segment)%boards.Length];
                    r.FloorPatch(p+.005,end-.005,z-half,z+half,.018,tint);
                    if(end-p>.68){
                        double lineZ=z+Math.Sin(row+segment*2.15)*half*.75;
                        r.FloorPatch(p+.16,end-.29,lineZ,lineZ+.009,.019,StudioRenderer.Blend(tint,0x947d64,.09));
                    }
                    p=end;segment++;
                }
            }
            if(r.LeftWallVisible){
                r.Box(World,left,.41,(back+front)/2,.105,.82,front-back,0xb7b8a1);
                r.Box(World,left,.84,(back+front)/2,.16,.075,front-back+.05,Edge);
            }
            if(r.BackWallVisible){
                r.Box(World,c,1.31,back,w+.05,2.68,.14,dark?0x687574:0xc3c7b6);
                r.Box(World,c,.32,back+.080,w,.65,.05,0xa2b2a1);
                r.Box(World,c,.68,back+.095,w,.055,.10,0x9caa92);
                for(double x=left+.10;x<right-.05;x+=.68)r.Box(World,x,.33,back+.113,.026,.62,.022,0xbfc5ac);
                r.Box(World,c,.079,back+.12,w,.14,.083,0x7e9384);
                r.Box(World,c,2.64,back,w+.09,.09,.22,Edge);
                double bw=Math.Min(3.1,w*.43),boardX=right-bw*.5-.53;
                double windowX=(left+boardX-bw*.5)*.5,windowW=Math.Max(1.10,boardX-bw*.5-left-.71);
                Window(r,windowX,back+.099,windowW,dark);
                var board=new StudioFrame(new StudioPoint(boardX,1.62,back+.14),0);
                r.Box(board,0,0,0,bw+.15,1.29,.10,Oak);
                r.Box(board,0,0,.058,bw+.035,1.17,.024,0x345552);
                using(var label=Board(state)){
                    r.Panel(board.At(-bw/2,.554,.073),board.At(bw/2,.554,.073),board.At(-bw/2,-.554,.073),label);
                }
                // The current board, monitor backs and shelf remain visible when the camera moves around the room.
                r.Box(World,windowX,.86,back+.18,windowW+.23,.08,.30,Oak);
                var sill=World.Offset(windowX+windowW*.30,.91,back+.21);
                r.Box(sill,0,.016,0,.33,.032,.17,0x9b735e);
                r.Box(sill,-.012,.052,.004,.31,.035,.16,0xd6c7a0);
                r.Box(sill,.014,.081,.007,.34,.023,.17,0x829690);
                WallLamp(r,World.Offset(boardX,2.39,back+.09));
            }
            Plant(r,World.Offset(right-.51,0,2.42),.94);
            if(floor.Seats.Length>1)Desk(r,floor.Boss,0xb79056,false,true);
            for(int i=0;i<floor.Seats.Length;i++)Desk(r,floor.Seats[i],Coats[i],i==selected,false);
            CabinetBody(r,floor.Cabinet);
        }
        private static Bitmap Board(CrewState state)
        {
            var b=new Bitmap(600,238,PixelFormat.Format32bppRgb);
            using(var g=Graphics.FromImage(b))using(var title=new Font(Ui.Bold.FontFamily,33,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var body=new Font(Ui.Body.FontFamily,29,FontStyle.Regular,GraphicsUnit.Pixel)){
                g.Clear(Color.FromArgb(47,78,75));g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var pen=new Pen(Color.FromArgb(114,146,131),2))g.DrawLine(pen,24,110,574,110);
                var pale=Color.FromArgb(249,242,218);var mint=Color.FromArgb(200,225,202);
                var flags=TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine;
                TextRenderer.DrawText(g,string.IsNullOrWhiteSpace(state.Goal)?"專案目標":state.Goal,title,new Rectangle(21,15,558,83),pale,flags);
                var m=state.Members.Length>0?state.Members[Math.Max(0,Math.Min(state.Next,state.Members.Length-1))]:null;
                TextRenderer.DrawText(g,"第 "+state.Round+" 輪"+(m==null?"":"  ·  "+m.Role),body,new Rectangle(21,120,558,47),mint,flags);
                if(m!=null)TextRenderer.DrawText(g,m.Task,body,new Rectangle(21,171,558,45),pale,flags);
            }return b;
        }
        private static void Window(StudioRenderer r,double x,double z,double w,bool dark)
        {
            var f=new StudioFrame(new StudioPoint(x,1.68,z),0);
            r.Box(f,0,0,0,w+.12,1.53,.08,Metal);
            r.Box(f,0,0,.048,w,1.41,.023,dark?0x7795a0:0xb9d5d5);
            r.Oval(f,-w*.22,.27,.074,.36,.36,.014,dark?0xf2d9b3:0xffe7af);
            // Distant hills, then a small skyline behind the timber window frame.
            for(int i=0;i<8;i++){
                double cell=w/8,center=-w*.5+cell*(i+.5),height=.22+.25*(1+Math.Sin(i*2.36))*.5;
                r.Box(f,center,-.70+height/2,.078,cell*.86,height,.014,dark?0x718f94:0x9fbab3);
                r.Box(f,center-cell*.18,-.70+height+.035,.078,cell*.37,.07,.014,dark?0x718f94:0x9fbab3);
            }
            for(int i=0;i<5;i++){
                double cell=w/5,center=-w*.5+cell*(i+.5);
                r.Oval(f,center,-.61,.092,cell*.90,.13+.16*Math.Abs(Math.Sin(i*2)),.020,dark?0x648086:0x8eaea0);
            }
            for(int i=0;i<4;i++)r.Box(f,(i/3.0-.5)*w,0,.108,.035,1.45,.045,0xe0d4b6);
            r.Box(f,0,.17,.11,w,.031,.045,0xe0d4b6);
            r.Box(f,0,.74,.10,w+.10,.065,.11,Edge);
        }
        private static void WallLamp(StudioRenderer r,StudioFrame f)
        {
            r.Box(f,0,0,.04,.27,.082,.062,Metal);
            r.Link(f.At(0,0,.055),f.At(0,.027,.24),.042,.042,Brass,false);
            r.Box(f,0,.031,.242,.79,.075,.105,Brass);
            r.Box(f,0,-.011,.242,.70,.015,.093,0xffefd1);
        }
        private static void Desk(StudioRenderer r,StudioFrame f,int accent,bool selected,bool supervisor)
        {
            double z=StudioFloor.DeskOffset;
            r.ObjectId=StudioRenderer.Scenery;
            r.Shadow(f,.13,z+.10,2.10,1.43,.26);
            foreach(double x in new[]{-.68,.68})foreach(double dz in new[]{-.24,.24}){
                r.Link(f.At(x,.06,z+dz),f.At(x*.94,.70,z+dz*.90),.068,.068,Metal,false);
                r.Cylinder(f,x,.031,z+dz,.093,.035,.093,0x546265);
            }
            r.Box(f,0,.663,z,1.44,.075,.48,0x71695b);
            r.Box(f,0,.711,z,StudioFloor.DeskWidth,.079,StudioFloor.DeskDepth,Edge);
            r.Box(f,0,.751,z,StudioFloor.DeskWidth-.016,.017,StudioFloor.DeskDepth-.014,Oak);
            r.Box(f,.015,.768,.687,.94,.014,.34,0x52706a);
            r.Box(f,-.045,.783,.62,.54,.026,.158,0xd8d5c6);
            for(int row=0;row<3;row++)for(int col=0;col<10;col++)
                r.Box(f,-.272+col*.05,.800,.57+row*.048,.039,.009,.030,0x677477);
            r.Oval(f,.35,.795,.64,.093,.052,.145,0xe4e0d5);
            r.Box(f,0,.779,1.051,.39,.034,.19,Metal);
            r.Box(f,0,.915,1.063,.073,.25,.056,0x7f8e8d);
            r.Box(f,0,1.161,1.042,.83,.49,.053,0x31434b);
            r.Box(f,0,1.16,1.012,.758,.412,.012,0x30494e);
            r.Box(f,-.247,1.16,1.002,.162,.383,.008,accent);
            double[] lines={.32,.21,.27,.18};
            for(int i=0;i<4;i++)r.Box(f,-.083+lines[i]/2,1.295-i*.077,.998,lines[i],.018,.008,i==0?0xc2d8c8:0x829e9c);
            r.Box(f,0,1.173,1.074,.17,.043,.008,accent);
            r.Cylinder(f,-.62,.84,.88,.124,.15,.124,supervisor?Brass:accent);
            r.Cylinder(f,-.62,.918,.88,.099,.009,.099,0x554338);
            r.Oval(f,-.697,.852,.88,.077,.077,.034,accent);
            r.Box(f,.61,.778,.92,.245,.033,.29,supervisor?0x795345:accent);
            r.Box(f,.61,.801,.92,.225,.014,.27,Paper);
            r.Link(f.At(.54,.819,.85),f.At(.67,.819,1.01),.021,.021,Metal,false);
            // The task lamp sits behind the notebook, entirely within the existing desktop.
            r.Cylinder(f,.66,.784,1.10,.155,.041,.141,Metal);
            r.Link(f.At(.66,.801,1.10),f.At(.72,1.04,1.11),.024,.024,Brass,false);
            r.Link(f.At(.72,1.04,1.11),f.At(.60,1.091,1.06),.024,.024,Brass,false);
            r.Oval(f,.582,1.072,1.045,.149,.077,.114,accent);
            r.Oval(f,.582,1.042,1.039,.124,.021,.091,0xf6d9a5);
            if(selected)r.Box(f,0,.70,z-.366,.48,.035,.016,accent);
        }
        internal static void Chair(StudioRenderer r,StudioFrame f,double slide,int color)
        {
            f=f.Offset(0,0,-StudioFloor.ChairTravel*slide);
            r.Cylinder(f,0,.25,-.045,.069,.38,.069,Metal);
            for(int i=0;i<5;i++){
                double a=i*2*Math.PI/5,x=Math.Sin(a)*.274,z=Math.Cos(a)*.274-.045;
                r.Link(f.At(0,.135,-.045),f.At(x,.079,z),.049,.049,0x637471,false);
                r.Oval(f,x,.055,z,.074,.066,.067,0x39484d);
            }
            r.Box(f,0,.444,0,.55,.092,.50,0x354e52);
            r.Oval(f,0,.502,0,.58,.14,.52,color);
            r.Link(f.At(0,.44,-.20),f.At(0,.86,-.285),.07,.06,Metal,false);
            r.Oval(f,0,.815,-.255,.54,.50,.125,color);
            for(int k=-1;k<=1;k+=2){
                r.Box(f,k*.259,.591,-.017,.035,.25,.04,Metal);
                r.Box(f,k*.259,.719,-.004,.066,.047,.235,0x435859);
            }
        }
        private static void CabinetBody(StudioRenderer r,StudioFrame f)
        {
            r.ObjectId=-2;r.Shadow(f,.10,.12,1.89,1.43,.38);
            foreach(double x in new[]{-.47,.47})foreach(double z in new[]{-.27,.27})r.Cylinder(f,x,.087,z,.093,.132,.093,Metal);
            r.Box(f,0,.751,0,1.24,1.24,.78,0x567c70);r.Box(f,0,1.402,0,1.33,.08,.85,Edge);
            r.Box(f,0,.74,.394,1.13,1.18,.020,0x364d4b);
            DrawerFace(r,f,.355,.42);DrawerFace(r,f,1.10,.42);
            r.Box(f,-.23,1.462,-.06,.43,.045,.28,0x998866);r.Box(f,-.22,1.50,-.07,.4,.033,.27,Paper);
            Plant(r,f.Offset(.34,1.445,-.10),.40);r.ObjectId=StudioRenderer.Scenery;
        }
        private static void DrawerFace(StudioRenderer r,StudioFrame f,double y,double z)
        {
            r.Box(f,0,y,z,1.097,.338,.044,0x83a293);
            r.Box(f,-.32,y+.037,z+.029,.20,.081,.016,Brass);r.Box(f,-.32,y+.037,z+.039,.158,.045,.009,Paper);
            r.Box(f,.19,y+.031,z+.046,.26,.039,.065,Metal);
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
            r.Cylinder(f,0,.19*size,0,.46*size,.37*size,.46*size,0xb57e60);
            r.Cylinder(f,0,.368*size,0,.49*size,.063*size,.49*size,0xd6a381);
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
