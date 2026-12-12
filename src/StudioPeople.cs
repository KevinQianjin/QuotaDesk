using System;

namespace QuotaDesk
{
    // Joint positions and accessories share the same local coordinate system as the chair.
    // Keeping the rig procedural avoids inflating full-body animation clips on first paint.
    internal static class StudioPeople
    {
        private const int Gold=0xffbd53,Ivory=0xffefce,Navy=0x20395a,Ink=0x21182a,Skin=0xffbd87;
        private static readonly int[] Tunics={0x67419e,0xb6c4d0,0x1d8574,0x915236,0x187d54,0xf79c26};
        private static readonly int[] Scarves={0xe68e3d,0xca3629,0x9ac149,0x4a889e,0xf7c766,0x343c47};
        internal static void Draw(StudioRenderer r,StudioPose pose,int index,double clock,StudioPoint boss,int appearance=-1)
        {
            bool chief=index<0;
            int who=chief?6:appearance<0?index:appearance;
            int coat=chief?Navy:Tunics[who],trim=chief?Gold:Scarves[who];
            bool robot=who>=5,walking=pose.Action=="步行",talk=pose.Action=="發言" || pose.Action=="傳遞文件",guide=pose.Action=="主管指導";
            bool pleased=pose.Action=="已回報",error=pose.Action=="需處理" || pose.Action=="提出異議",thinking=pose.Action=="思考",read=pose.Action=="驗核" || pose.Action=="查閱筆記";
            bool typing=pose.Action=="打字",agree=pose.Action=="收到指導";
            double sip=pose.Action=="等候" && clock>0?Math.Max(0,Math.Min(1,(1.39-Math.Abs((clock+who*.51)%11-4.2))*1.38)):0;
            sip=sip*sip*(3-2*sip);
            double t=clock+who*.49,beat=Math.Sin(t*3.9),step=pose.Stride,stand=pose.Stand;
            double lift=stand*.163+Math.Abs(step)*.038;
            double pulse=clock>0?.012*Math.Sin(3*t):0;
            double lean=typing?.074:read?.052:thinking?.037:0;
            var baseFrame=new StudioFrame(pose.Position,pose.Yaw);
            r.Shadow(baseFrame,.066,.045,.93,.81,.40);
            double turn=-.12*sip;
            if(talk || agree){
                var to=boss.Minus(pose.Position);
                turn=Math.Max(-.46,Math.Min(.46,StudioTrip.Angle(Math.Atan2(to.X,to.Z)-pose.Yaw)));
            }
            var body=baseFrame.Offset(0,lift+pulse,lean);
            var head=new StudioFrame(body.At(0,(chief?1.525:1.426)+(agree?.049*beat:talk?.016*beat:0),lean*.52),pose.Yaw+turn+(clock>0?.04*beat:0));
            for(int sign=-1;sign<=1;sign+=2){
                var hip=body.At(sign*.131,.60,0);
                var knee=baseFrame.At(sign*.143,.498-.109*stand,.302*(1-stand)+step*sign*.13);
                var shoe=baseFrame.At(sign*.149,.142+Math.Max(0,-step*sign)*.11+.082*(1-stand),.36*(1-stand)+.063+step*sign*.226);
                r.Link(hip,knee,.20,.20,Navy,false);
                r.Link(knee,shoe,.161,.16,robot?0x596572:0x754532,false);
                r.Cushion(new StudioFrame(shoe,pose.Yaw),0,0,0,.212,.20,.294,robot?coat:0x643924);
                r.Cushion(new StudioFrame(shoe,pose.Yaw),0,-.083,.003,.22,.058,.299,0x30262a);
            }
            r.Cushion(body,0,.824,0,.512,.592,.366,coat);
            r.Cylinder(body,0,.709,0,.542,.079,.405,robot?Navy:0x683a2c);
            r.Cushion(body,0,.711,.206,.112,.082,.028,Gold);
            r.Oval(body,0,1.076,0,.574,.181,.429,trim);
            r.Link(body.At(-.218,1.072,.121),body.At(-.027,.995,.208),.074,.055,trim,true);
            r.Link(body.At(.218,1.072,.121),body.At(.027,.995,.208),.074,.055,trim,true);
            r.Oval(body,0,1.012,.221,.083,.094,.038,Gold);
            for(int i=0;i<3;i++)r.Oval(body,0,.934-.074*i,.193,.031,.031,.024,Gold);
            if(chief)Star(r,body.Offset(.148,.941,.183),.067);
            if(robot)Robot(r,head,chief,pleased || guide,error,t,clock>0);
            else Person(r,head,who,pleased || agree,talk,error,thinking,t,clock>0);
            bool file=pose.Folder;
            double reachZ=file?.34+pose.Insert*(StudioFloor.DockOffset-.649-.34):.416;
            double fileY=file?1.04-pose.Lower*.256:1.019;
            for(int sign=-1;sign<=1;sign+=2){
                var shoulder=body.At(sign*.253,1.006,0);
                var elbow=body.At(sign*.334,.828,.149);
                var hand=body.At(sign*.244,.871,.344);
                if(stand>0){
                    double swing=-sign*step*.211;
                    hand=StudioPoint.Between(hand,body.At(sign*.334,.553,.068+swing),stand);
                    elbow=StudioPoint.Between(elbow,body.At(sign*.335,.766,swing*.51),stand);
                }
                bool wave=(talk || guide || pleased && (clock>0 || index%3==0) || error) && sign==(talk?-1:1);
                if(typing){
                    hand=body.At(sign*(.151+.034*beat),.906+.024*Math.Sin(t*19+sign*1.7),.551+.04*Math.Cos(t*12+sign));
                    elbow=body.At(sign*.313,.895,.285);
                }else if(sip>0 && sign<0){
                    hand=StudioPoint.Between(hand,CupPosition(body,sip).Add(-.094,.076,0),Math.Min(1,3*sip));
                    elbow=StudioPoint.Between(shoulder,hand,.48).Add(-.077,-.115,0);
                }else if(thinking && sign==1){
                    hand=body.At(.122,1.164,.285);elbow=body.At(.337,.946,.335);
                }else if(wave){
                    elbow=body.At(sign*.416,.982,.147);
                    hand=body.At(sign*((talk || guide?.59:.44)+.039*beat),(talk || guide?1.181:1.306)+.054*beat,.245);
                }else if(read || file || (pose.Reach>0 && sign>0)){
                    hand=file || read?body.At(sign*.204,fileY-lift-.045,reachZ):body.At(.176,.789-lift,.456);
                    if(pose.Action=="開櫃" && sign>0)hand=body.At(-.18,.788-lift,.782-.376*pose.Drawer);
                    elbow=StudioPoint.Between(shoulder,hand,.56).Add(sign*.085,-.098,0);
                }else if(!walking && pose.Action=="等候" && clock>0 && sign<0){
                    hand=hand.Add(0,.016*beat,.015*beat);
                }
                int sleeve=who==1?0x9dabbd:coat;
                r.Oval(body,sign*.263,1.02,0,.187,.189,.208,sleeve);
                r.Link(shoulder,elbow,.165,.151,sleeve,true);
                r.Oval(new StudioFrame(elbow,0),0,0,0,.14,.143,.138,robot?0x394753:sleeve);
                r.Link(elbow,hand,.136,.138,sleeve,false);
                r.Link(StudioPoint.Between(elbow,hand,.65),StudioPoint.Between(elbow,hand,.79),.151,.151,who==4?0xae6431:Gold,false);
                if(!r.Fast) {
                    r.Link(StudioPoint.Between(elbow,hand,.78),StudioPoint.Between(elbow,hand,.83),.154,.154,Ivory,false);
                    r.Link(StudioPoint.Between(elbow,hand,.59),StudioPoint.Between(elbow,hand,.62),.149,.149,0x433850,false);
                }
                if(chief){
                    r.Cushion(body,sign*.273,1.097,0,.215,.082,.228,Gold);
                    for(int i=0;i<4;i++)r.Cylinder(body,sign*(.239+.036*i),1.04,.078,.029,.116,.031,Gold);
                }
                var palm=new StudioFrame(hand,pose.Yaw);
                int glove=robot?Ivory:who==1?0xd4dce4:Skin;
                r.Oval(palm,0,0,0,.147,.149,.152,glove);
                r.Oval(palm,-sign*.06,.032,.041,.065,.083,.066,glove);
                if(wave)for(int j=0;j<4;j++){
                    var tip=palm.At((j-1.5)*.047,.126-Math.Abs(j-1.5)*.021,.022);
                    r.Link(palm.At((j-1.5)*.03,.015,0),tip,.043,.04,glove,false);
                    r.Oval(new StudioFrame(tip,0),0,0,0,.043,.043,.043,glove);
                }
            }
            if(index>=0 && pose.Action!="轉身" && pose.Stand==0 && pose.Action!="入座" && pose.Action!="起身"){
                var held=CupPosition(baseFrame,sip);
                StudioFurniture.Cup(r,new StudioFrame(held,pose.Yaw),0,0,0,StudioFurniture.Coats[index%6]);
            }
            if(file || read){
                var sheet=baseFrame.Offset(0,fileY,reachZ);
                r.Box(sheet,0,0,0,.392,.233,.04,file?0xf8ba56:Ivory);
                r.Box(sheet,-.087,.126,0,.141,.043,.039,file?0xf2a63e:0xb0bec3);
                for(int j=0;j<3;j++)r.Box(sheet,-.013,.052-j*.042,.023,.236-j*.04,.012,.01,file?0xb57535:0x78928a);
            }
        }
        private static StudioPoint CupPosition(StudioFrame frame,double sip)
        {
            return frame.At(-.47+.361*sip,.810+.269*sip,.713-.257*sip);
        }
        private static void Star(StudioRenderer r,StudioFrame f,double radius)
        {
            for(int i=0;i<5;i++){
                double a=i*Math.PI*.4;
                r.Link(f.At(0,0,0),f.At(Math.Sin(a)*radius,Math.Cos(a)*radius,.007),radius*.58,radius*.27,Gold,true);
            }
            r.Oval(f,0,0,.023,radius*.79,radius*.79,radius*.33,0xffec87);
        }
        private static void Robot(StudioRenderer r,StudioFrame f,bool boss,bool happy,bool error,double t,bool moving)
        {
            int shell=boss?Ivory:0xffae22;
            int housing=boss?Navy:0x505766;
            r.Cushion(f,0,0,0,boss?.91:.793,.635,.637,shell);
            r.Cushion(f,0,-.014,.202,boss?.826:.754,.494,.324,housing);
            r.Cushion(f,0,-.014,.251,boss?.791:.719,.455,.297,0x102030);
            for(int s=-1;s<=1;s+=2){
                r.Oval(f,s*(boss?.435:.393),-.013,.025,.139,.33,.307,housing);
                r.Oval(f,s*(boss?.481:.429),-.013,.025,.086,.22,.224,Gold);
                if(!boss){
                    r.Oval(f,s*.192,0,.362,.349,.356,.141,0x87602d);
                    r.Oval(f,s*.192,0,.386,.302,.315,.135,0x172235);
                }
                double x=s*(boss?.167:.192),z=boss?.411:.463;
                int glow=error?0xff9971:0x88fffc;
                if(happy || moving && t%3.31<.155){
                    for(int j=-3;j<3;j++)
                        r.Link(f.At(x+j*.024,.049-.008*j*j,z),f.At(x+(j+1)*.024,.049-.008*(j+1)*(j+1),z),.032,.031,glow,false);
                }else{
                    r.Oval(f,x,0,z,.099,.166,.029,0x36cfd8);
                    r.Oval(f,x,.014,z+.012,.066,.121,.02,0xbbffff);
                    r.Oval(f,x-.015,.067,z+.023,.038,.031,.018,0xf4ffff);
                }
                if(boss)r.Oval(f,s*.262,-.084,.396,.071,.026,.02,0xffae9a);
            }
            if(!boss){
                r.Cushion(f,0,.302,0,.40,.077,.346,housing);
                r.Link(f.At(.25,.274,0),f.At(.32,.479,0),.029,.029,housing,false);
                r.Oval(f,.32,.479,0,.091,.088,.088,0xff7b32);
                return;
            }
            r.Cylinder(f,0,-.277,0,.878,.065,.685,Gold);
            r.Cylinder(f,0,.29,0,.91,.144,.777,Navy);
            r.Oval(f,0,.249,.251,.905,.079,.654,Navy);
            r.Oval(f,0,.234,.266,.89,.04,.663,Gold);
            r.Cylinder(f,0,.333,0,.929,.047,.783,Gold);
            r.Oval(f,0,.413,-.023,1.06,.267,.887,Ivory);
            r.Oval(f,0,.359,.375,.249,.248,.068,Navy);
            r.Oval(f,0,.359,.399,.207,.202,.060,0x385074);
            Star(r,f.Offset(0,.365,.42),.102);
        }
        private static void Person(StudioRenderer r,StudioFrame f,int who,bool happy,bool talk,bool error,bool thinking,double t,bool moving)
        {
            int hair=who==2?0x8e4522:who==3?0x714137:0x3b2433;
            int hood=who==4?0x167d51:who==3?0x71412b:who==1?0xa4adb9:hair;
            int skin=who==3?0xe89c69:Skin;
            r.Oval(f,0,.042,-.044,.895,.871,.81,hood);
            r.Oval(f,0,-.025,.094,.791,.687,.64,skin);
            for(int s=-1;s<=1;s+=2){
                r.Oval(f,s*.365,-.077,.119,.126,.151,.103,skin);
                r.Oval(f,s*.392,-.078,.154,.061,.071,.029,0xe18069);
                double x=s*.158;
                if(happy || moving && t%3.42<.137){
                    for(int n=-3;n<3;n++)r.Link(f.At(x+n*.021,.002-n*n*.006,.393-s*n*.008),f.At(x+(n+1)*.021,.002-(n+1)*(n+1)*.006,.393-s*(n+1)*.008),.024,.024,Ink,false);
                }else{
                    r.Oval(f,x,-.033,.381,.127,.168,.065,0x311a20);
                    r.Oval(f,x,-.054,.403,.083,.102,.036,0x773c20);
                    r.Oval(f,x,-.024,.414,.076,.108,.027,Ink);
                    r.Oval(f,x-.016,.009,.431,.039,.041,.021,0xffffed);
                    r.Oval(f,x+.022,-.063,.426,.018,.019,.019,0xffcf83);
                }
                r.Oval(f,s*.232,-.13,.33,.116,.053,.036,0xff927c);
                if(!r.Fast)for(int j=0;j<3;j++)
                    r.Oval(f,s*(.205+j*.023),-.126+.006*(j%2),.347-j*.003,.009,.01,.01,0xc66649);
                r.Link(f.At(s*.102,.093,.38),f.At(s*.219,error?.129:thinking?.116:.079,.344),.032,.031,hair,true);
            }
            double m=talk?.074+.033*Math.Sin(t*20):happy?.078:.033;
            if(m<.046 && !error){
                for(int i=-3;i<3;i++)
                    r.Link(f.At(i*.02,-.181+.004*i*i,.389),f.At((i+1)*.02,-.181+.004*(i+1)*(i+1),.389),.018,.019,0x6d3028,false);
            }else r.Oval(f,0,-.171,.389,.112,m,.041,0x642733);
            if(m>.049)r.Oval(f,0,-.186,.407,.072,m*.43,.018,0xff8f86);
            r.Oval(f,0,-.103,.413,.046,.035,.028,0xe39160);
            if(who==1){
                r.Oval(f,0,.24,-.011,.921,.563,.836,0xc3d1db);
                r.Cushion(f,0,.237,.336,.762,.214,.184,0xd3dee4);
                for(int j=-3;j<=3;j++)r.Cushion(f,j*.084,.223,.422,.042,.115,.033,0x394259);
                for(int s=-1;s<=1;s+=2){
                    r.Cushion(f,s*.375,-.018,.187,.119,.341,.171,0x95a2b4);
                    r.Oval(f,s*.365,-.043,.269,.041,.051,.025,Gold);
                }
                r.Oval(f,0,.5,0,.138,.082,.146,Gold);
                r.Leaf(f.At(0,.514,0),f.At(.246,.674,-.079),.173,.154,0xd54332);
            }else if(who==3){
                r.Oval(f,0,.26,0,.941,.512,.799,0x7e5035);
                for(int s=-1;s<=1;s+=2){
                    r.Oval(f,s*.316,.437,0,.235,.226,.142,0x70472e);
                    r.Oval(f,s*.314,.445,.056,.144,.121,.062,0xc3825d);
                    r.Oval(f,s*.15,.309,.353,.053,.058,.039,Ink);
                    for(int j=0;j<4;j++)r.Oval(f,s*(.266-.063*j),-.207-.051*j,.29,.151,.217,.121,0x624139);
                }
                r.Oval(f,0,.219,.369,.246,.169,.121,0xf2c38d);
                r.Oval(f,0,.254,.444,.093,.067,.036,Ink);
            }else{
                if(who==4){
                    r.Oval(f,0,.208,-.085,.929,.572,.861,hood);
                    r.Taper(f,0,.413,-.101,.68,.359,.647,hood,true);
                }
                for(int s=-1;s<=1;s+=2){
                    r.Oval(f,s*.323,.021,.219,.137,.325,.182,hair);
                    if(who==2)r.Oval(f,s*.323,-.25,-.144,.194,.543,.31,hair);
                    if(who==4)r.Oval(f,s*.389,.024,.125,.122,.505,.287,hood);
                }
                for(int i=-2;i<=2;i++){
                    double x=i*.124;
                    r.Leaf(f.At(x+.076,who==0?.209:.319,.216),f.At(x-.066,.099-.032*Math.Abs(i),.362-.019*i*i),.212,.137,hair);
                }
                if(who==0){
                    r.Oval(f,0,.218,-.032,1.254,.107,1.08,0x4c3378);
                    r.Oval(f,0,.251,-.036,1.205,.077,1.03,0x7b51ae);
                    r.Taper(f,0,.532,-.048,.859,.629,.803,0x654796,true);
                    r.Taper(f,0,.335,-.043,.757,.095,.703,0xe89437,false);
                    r.Cushion(f,0,.33,.329,.167,.124,.039,Gold);
                    r.Cushion(f,0,.33,.351,.113,.072,.024,0x754787);
                    r.Oval(f,0,.207,-.032,1.255,.038,1.079,0xb77739);
                    r.Oval(f,0,.220,-.032,1.255,.034,1.079,0x643dab);
                    Star(r,f.Offset(-.147,.551,.148),.073);
                    Star(r,f.Offset(.523,.222,.29),.072);
                }else if(who==2){
                    r.Oval(f,.196,.218,.251,.321,.249,.184,hair);
                    Star(r,f.Offset(.281,.116,.337),.087);
                }
            }
        }
    }
}
