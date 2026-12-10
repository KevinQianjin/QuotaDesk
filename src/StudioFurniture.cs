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
            // Bound woven carpet unifies the conference table and keeps the outside aisle legible.
            double rug=floor.TableSpan+.74;
            r.Mat(0,0,rug,3.67,.021,.29,0x596f70);
            r.Mat(0,0,rug-.046,3.624,.022,.277,0xb8ab86);
            r.Mat(0,0,rug-.071,3.599,.023,.267,dark?0x475d61:0x688083);
            r.Mat(floor.Boss.Origin.X+.34,floor.Boss.Origin.Z,1.98,1.86,.021,.23,0x555e66);
            r.Mat(floor.Boss.Origin.X+.34,floor.Boss.Origin.Z,1.90,1.78,.022,.21,0xae986c);
            r.Mat(floor.Boss.Origin.X+.34,floor.Boss.Origin.Z,1.86,1.74,.023,.20,0x586674);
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
                double bw=Math.Min(3.9,w*.44),boardX=right-bw*.5-.39;
                double windowX=(left+boardX-bw*.5)*.5,windowW=Math.Max(1.10,boardX-bw*.5-left-.71);
                Window(r,windowX,back+.099,windowW,dark);
                // Recessed acoustic slats flank an edge-lit glass presentation display.
                double edge=boardX-bw*.5-.24;
                r.Box(World,(right+edge)/2,1.36,back+.09,right-edge,2.50,.065,0x5b615b);
                for(double x=edge+.05;x<right-.04;x+=.134)
                    r.Box(World,x,1.36,back+.142,.065,2.49,.067,dark?0x827160:0xab8b6c);
                r.Box(World,(right+edge)/2,2.56,back+.21,right-edge-.12,.025,.025,0xf6d69a);
                var board=new StudioFrame(new StudioPoint(boardX,1.60,back+.25),0);
                r.ObjectId=-3;
                r.Box(board,0,0,0,bw+.16,1.42,.074,0x3c5153);
                r.Box(board,0,0,.047,bw+.065,1.34,.040,0x182c35);
                using(var label=Board(state))
                    r.Panel(board.At(-bw/2,.625,.072),board.At(bw/2,.625,.072),board.At(-bw/2,-.625,.072),label);
                r.Box(board,0,-.695,.039,bw-.26,.020,.04,0x9cc6ba);
                r.ObjectId=StudioRenderer.Scenery;
                // The current board, monitor backs and shelf remain visible when the camera moves around the room.
                r.Box(World,windowX,.86,back+.18,windowW+.23,.08,.30,Oak);
                var sill=World.Offset(windowX+windowW*.30,.91,back+.21);
                r.Box(sill,0,.016,0,.33,.032,.17,0x9b735e);
                r.Box(sill,-.012,.052,.004,.31,.035,.16,0xd6c7a0);
                r.Box(sill,.014,.081,.007,.34,.023,.17,0x829690);
                WallLamp(r,World.Offset(windowX,2.46,back+.13));
                r.Asset(World.Offset(windowX,.21,back+.24),"shelf_B_large_decorated","still",0,false,Math.Min(1.66,windowW*.53),.57,.34);
            }
            r.Asset(World.Offset(left+.85,.022,back+.46),"cabinet_medium_decorated","still",0,false,1.32,1.18,.59);
            Plant(r,World.Offset(right-.51,0,2.42),.94);
            Desk(r,floor.Boss,0xb79056,false,true);
            for(int i=0;i<floor.Seats.Length;i++)Desk(r,floor.Seats[i],Coats[i],i==selected,false);
            if(floor.Seats.Length>1)ConferenceTable(r,floor);
            CabinetBody(r,floor.Cabinet);
        }
        private static void ConferenceTable(StudioRenderer r,StudioFloor floor)
        {
            double span=floor.TableSpan;
            r.Box(World,0,.716,0,span,.084,1.62,0xb88f66);
            r.Mat(0,0,span-.012,1.612,.764,.10,0xe1c39a);
            r.Panel(World.At(-span/2+.09,.765,-.735),World.At(span/2-.09,.765,-.735),World.At(-span/2+.09,.765,.735),StudioMaterials.Oak);
            r.Mat(0,0,span-.26,.244,.767,.10,0xb89b6e);
            r.Mat(0,0,span-.29,.216,.768,.087,0x485c5c);
            for(int i=0;i<floor.Seats.Length;i+=2){
                double x=floor.Seats[i].Origin.X;
                r.Cylinder(World,x,.789,0,.201,.041,.201,0x34474c);
                r.Cylinder(World,x,.812,0,.168,.009,.168,0x8cb9b4);
                r.Cylinder(World,x,.819,0,.130,.010,.130,0x45565a);
                for(int j=0;j<6;j++){double a=j*Math.PI/3;r.Cylinder(World,x+.042*Math.Cos(a),.825,.042*Math.Sin(a),.012,.004,.012,0x283c40);}
            }
        }
        private static Bitmap Board(CrewState state)
        {
            var b=new Bitmap(660,244,PixelFormat.Format32bppRgb);
            using(var g=Graphics.FromImage(b))using(var title=new Font(Ui.Bold.FontFamily,37,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var body=new Font(Ui.Body.FontFamily,25,FontStyle.Regular,GraphicsUnit.Pixel))
            using(var small=new Font(Ui.Bold.FontFamily,20,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var background=new LinearGradientBrush(new Rectangle(0,0,660,244),Color.FromArgb(27,53,64),Color.FromArgb(40,75,75),22)){
                g.FillRectangle(background,0,0,660,244);g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var accent=new SolidBrush(Color.FromArgb(224,188,125)))g.FillRectangle(accent,0,0,8,244);
                using(var pen=new Pen(Color.FromArgb(94,127,126),1.6f))g.DrawLine(pen,29,142,631,142);
                var white=Color.FromArgb(249,247,235);var mint=Color.FromArgb(177,210,202);
                var flags=TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine;
                TextRenderer.DrawText(g,"會議議程",small,new Rectangle(24,14,380,36),mint,flags);
                TextRenderer.DrawText(g,"第 "+state.Round+" 輪",small,new Rectangle(446,14,187,36),white,flags|TextFormatFlags.Right);
                TextRenderer.DrawText(g,string.IsNullOrWhiteSpace(state.Goal)?"專案目標":state.Goal,title,new Rectangle(23,52,610,77),white,flags);
                var m=state.Members[Math.Max(0,Math.Min(state.Next,state.Members.Length-1))];
                TextRenderer.DrawText(g,m.Role+"  ·  "+m.Service,body,new Rectangle(24,150,610,42),white,flags);
                TextRenderer.DrawText(g,m.Task,small,new Rectangle(24,192,610,38),mint,flags);
            }return b;
        }
        private static void Window(StudioRenderer r,double x,double z,double w,bool dark)
        {
            var f=new StudioFrame(new StudioPoint(x,1.68,z),0);
            r.Box(f,0,0,0,w+.12,1.53,.08,Metal);
            r.Box(f,0,0,.048,w,1.41,.023,dark?0x7795a0:0xb9d5d5);
            r.Panel(f.At(-w/2,.70,.068),f.At(w/2,.70,.068),f.At(-w/2,-.70,.068),StudioMaterials.Window(dark));
            r.Box(f,0,-.73,.13,w+.19,.055,.26,Oak);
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
            r.Asset(f.Offset(0,.021,z),"table_medium","still",0,false,StudioFloor.DeskWidth,.736,StudioFloor.DeskDepth);
            double halfW=StudioFloor.DeskWidth*.5-.015,halfD=StudioFloor.DeskDepth*.5-.014;
            r.Panel(f.At(-halfW,.761,z-halfD),f.At(halfW,.761,z-halfD),f.At(-halfW,.761,z+halfD),StudioMaterials.Oak);
            r.Box(f,.015,.768,.687,.94,.014,.34,0x52706a);
            r.Box(f,-.028,.744,.476,.72,.046,.32,0x71695b);
            r.Box(f,-.045,.783,.445,.54,.026,.158,0xd8d5c6);
            for(int row=0;row<3;row++)for(int col=0;col<10;col++)
                r.Box(f,-.272+col*.05,.800,.395+row*.048,.039,.009,.030,0x677477);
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
            for(int i=0;i<5;i++)r.Box(f,.607,.810,.84+i*.032,.166-i%3*.019,.003,.003,0xb8b7a4);
            for(int i=0;i<4;i++)r.Cylinder(f,.499,.805,.813+i*.063,.016,.024,.015,Metal);
            // A slim cable and adjustable monitor hinge are visible from the reverse angle.
            r.Link(f.At(.075,.81,1.091),f.At(.18,.775,1.14),.014,.014,Metal,false);
            r.Oval(f,0,1.108,1.078,.125,.068,.045,0x6c7475);
            r.Link(f.At(.54,.819,.85),f.At(.67,.819,1.01),.021,.021,Metal,false);
            r.Asset(f.Offset(.61,.765,1.092),"lamp_table","still",0,false,.244,.411,.244);
            if(supervisor){
                // Navy desk blotter, brass rail and a two-sided enamel nameplate at the seat of the chair.
                r.Box(f,0,.682,z-.36,1.64,.052,.035,Brass);
                r.Box(f,0,.663,z+.36,1.61,.035,.026,0x273e51);
                r.ObjectId=-1;
                var sign=f.Offset(-.42,.766,1.08);
                r.Box(sign,0,.061,0,.34,.118,.048,0xbb9b5e);
                r.Box(sign,0,.061,.029,.304,.084,.012,0x344b5c);
                using(var plate=new Bitmap(200,58))using(var g=Graphics.FromImage(plate))using(var font=new Font(Ui.Bold.FontFamily,36,FontStyle.Bold,GraphicsUnit.Pixel)){
                    g.Clear(Color.FromArgb(52,75,92));
                    TextRenderer.DrawText(g,"主管",font,new Rectangle(0,0,200,58),Color.FromArgb(248,223,159),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
                    r.Panel(sign.At(-.145,.101,.036),sign.At(.145,.101,.036),sign.At(-.145,.021,.036),plate);
                }
                r.ObjectId=StudioRenderer.Scenery;
            }
            if(selected)r.Box(f,0,.70,z-.366,.48,.035,.016,accent);
        }
        internal static void Chair(StudioRenderer r,StudioFrame f,double slide,int color)
        {
            f=f.Offset(0,0,-StudioFloor.ChairTravel*slide);
            r.Asset(f.Offset(0,.022,-.045),"chair_A_wood","still",0,false,.61,.99,.62);
            r.Oval(f,0,.492,-.012,.49,.055,.43,color);
            if(r.ObjectId==-1){
                r.Box(f,0,.818,-.296,.575,.63,.083,0xb99a63);
                r.Box(f,0,.825,-.242,.535,.58,.099,0x344d63);
                foreach(int sign in new[]{-1,1})r.Box(f,sign*.29,.656,-.028,.077,.052,.365,Brass);
            }
        }
        private static void CabinetBody(StudioRenderer r,StudioFrame f)
        {
            r.ObjectId=-2;r.Shadow(f,.10,.12,1.89,1.43,.38);
            foreach(double x in new[]{-.47,.47})foreach(double z in new[]{-.27,.27})r.Cylinder(f,x,.087,z,.093,.132,.093,Metal);
            r.Box(f,0,.751,0,1.24,1.24,.78,0x567c70);r.Box(f,0,1.402,0,1.33,.08,.85,Edge);
            r.Panel(f.At(-.642,1.444,-.407),f.At(.642,1.444,-.407),f.At(-.642,1.444,.407),StudioMaterials.Oak);
            foreach(int sign in new[]{-1,1})r.Box(f,sign*.59,.75,.401,.033,1.16,.026,0x42675e);
            r.Box(f,0,.74,.394,1.13,1.18,.020,0x364d4b);
            DrawerFace(r,f,.355,.42);DrawerFace(r,f,1.10,.42);
            r.Box(f,-.23,1.462,-.06,.43,.045,.28,0x998866);r.Box(f,-.22,1.50,-.07,.4,.033,.27,Paper);
            Plant(r,f.Offset(.34,1.445,-.10),.40);r.ObjectId=StudioRenderer.Scenery;
        }
        private static void DrawerFace(StudioRenderer r,StudioFrame f,double y,double z)
        {
            r.Box(f,0,y,z,1.097,.338,.044,0x83a293);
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
