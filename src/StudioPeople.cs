using System;

namespace QuotaDesk
{
    internal static class StudioPeople
    {
        private static readonly int[] Skins={0xe3af85,0xc58b68,0xf0c5a0,0xb97d5f,0xe7b68e,0xd4a687,0xdeb58f};
        private static readonly int[] Hair={0xdcd8c8,0x8f7261,0xb7afa0,0x332a2d,0x514a46,0x4a3830,0x8d8b7f};
        private static readonly int[] Slacks={0x344b59,0x455362,0x464956,0x514957,0x4d534c,0x47515c,0x544c48};
        private const int Ink=0x343b40,Shirt=0xf0e4cc,Gold=0xe1b876;

        internal static void Draw(StudioRenderer r,StudioPose p,int index,double clock,StudioPoint boss,int appearance=-1)
        {
            bool chief=index<0;int variant=chief?6:appearance<0?index:appearance,coat=chief?0xb59058:StudioFurniture.Coats[index],skin=Skins[variant],hair=Hair[variant],pants=Slacks[variant];
            var body=new StudioFrame(p.Position,p.Yaw);
            string a=p.Action;bool typing=a=="打字",talking=a=="發言" || a=="主管";
            double stand=p.Stand,stride=p.Stride,step=Math.Abs(stride),breath=Math.Sin(clock*1.65+variant);
            double lean=typing?.063:a=="思考"?.044:a=="已停止"?-.030:0;
            double hip=.637+.218*stand+step*.025,shoulder=hip+.355+.006*breath-p.Reach*.088,upperZ=.012+lean+p.Reach*.15;
            double look=0;
            if(talking && !chief){
                var to=boss.Minus(p.Position);look=Math.Max(-.83,Math.Min(.83,StudioTrip.Angle(Math.Atan2(to.X,to.Z)-p.Yaw)));
            }
            var torso=new StudioFrame(body.At(0,0,upperZ),p.Yaw+look*.35);
            r.Shadow(body,.075,.056,.95,.80,.37);
            r.Oval(body,0,hip-.034,0,.332,.210,.252,pants);
            for(int sign=-1;sign<=1;sign+=2){
                double legWave=sign*stride;
                var top=body.At(sign*.094,hip-.032,-.012);
                var knee=body.At(sign*.125,.41+.092*Math.Max(0,legWave),.32*(1-stand)+(.06+.14*legWave)*stand);
                double lift=Math.Max(0,legWave)*step*.077,footZ=(1-stand)*.325+stand*(legWave*.231-.015);
                var ankle=body.At(sign*.13,.139+lift,footZ);
                r.Link(top,knee,.16,.164,pants,false);r.Oval(body,sign*.125,knee.Y, .32*(1-stand)+(.06+.14*legWave)*stand,.155,.146,.15,pants);
                r.Link(knee,ankle,.143,.14,pants,true);
                r.Oval(body,sign*.13,.068+lift,footZ+.046,.144,.093,.23,0x453d38);
                r.Oval(body,sign*.13,.083+lift,footZ+.05,.143,.090,.227,variant%2==0?0x78614e:0x52616a);
                r.Oval(body,sign*.13,.044+lift,footZ+.045,.152,.037,.237,0xd4c4a6);
            }
            // A tailored jacket, shirt panel and folded lapels share a moving chest frame.
            var hem=body.Offset(0,0,upperZ*.46);
            r.Coat(hem,hip,coat);
            var backStitch=StudioRenderer.Blend(coat,0x2e4140,.22);
            r.Link(hem.At(-.145,hip+.311,-.099),hem.At(0,hip+.279,-.140),.012,.011,backStitch,false);
            r.Link(hem.At(0,hip+.279,-.140),hem.At(.145,hip+.311,-.099),.012,.011,backStitch,false);
            r.Link(hem.At(0,hip+.276,-.14),hem.At(0,hip+.036,-.139),.008,.008,backStitch,false);
            r.Oval(torso,0,hip+.254,.111,.161,.280,.052,Shirt);
            for(int sign=-1;sign<=1;sign+=2){
                r.Link(torso.At(sign*.107,shoulder+.013,.082),torso.At(sign*.050,hip+.195,.142),.055,.032,StudioRenderer.Blend(coat,Shirt,.28),true);
                r.Link(torso.At(sign*.067,shoulder+.035,.084),torso.At(sign*.039,shoulder-.056,.132),.052,.026,Shirt,true);
            }
            for(int i=0;i<2;i++)r.Oval(torso,.018,hip+.14-i*.055,.135,.027,.027,.016,Gold);
            r.Box(torso,-.126,hip+.228,.116,.065,.012,.013,StudioRenderer.Blend(coat,Shirt,.35));
            r.Cylinder(torso,0,shoulder+.048,0,.138,.155,.133,skin);
            double headY=shoulder+.258+(a=="思考"?-.015:0)+p.Reach*-.035;
            var face=new StudioFrame(torso.At(a=="思考"?.018:0,headY,.014+lean*.22),p.Yaw+look+(a=="驗核"?-.11:0));
            Head(r,face,variant,skin,hair,talking,clock);
            if(!chief){
                int tie=variant==3?0x9b3435:variant==5?0x365d60:0x84745b;
                if(variant==1 || variant==2){
                    r.Oval(torso,0,shoulder-.025,.14,.082,.065,.034,Shirt);
                    for(int j=0;j<3;j++)r.Oval(torso,0,shoulder-.061-j*.029,.145,.103-j*.012,.042,.030,Shirt);
                }else{
                    r.Oval(torso,0,shoulder-.04,.143,.043,.036,.026,tie);
                    r.Leaf(torso.At(0,shoulder-.05,.14),torso.At(.005,hip+.15,.143),.051,.029,tie);
                }
            }
            double wave=typing?Math.Sin(clock*12.6):Math.Sin(clock*3.3);
            for(int sign=-1;sign<=1;sign+=2){
                double wx=sign*.181,wy=hip-.042,wz=.122,ex=sign*.203,ey=hip+.133,ez=.010;
                if(stand>.02){wz=.065-sign*stride*.16;wy=hip-.122;ex=sign*.222;ez=-.017-sign*stride*.059;}
                if(typing){wx=sign*.144;wy=.833+sign*wave*.017;wz=.567+sign*.023;ey=.802;ez=.224;}
                if(a=="思考" && sign==1){wx=.091;wy=headY-.135;wz=.176;ex=.235;ey=shoulder-.14;ez=.162;}
                if(a=="驗核"){wx=sign*.132;wy=shoulder-.078+(sign==1?wave*.011:0);wz=.308;ex=sign*.208;ey=hip+.093;ez=.13;}
                if(talking && sign==1){wx=.307;wy=shoulder+.037+wave*.041;wz=.207;ex=.27;ey=hip+.208;ez=.084;}
                if(a=="已回報" && sign==1){wx=.178;wy=hip+.116;wz=.273;ez=.11;}
                if(a=="已暫停"){wx=-sign*.111;wy=hip+.178;wz=.169;ex=sign*.224;ey=hip+.139;ez=.108;}
                if(a=="需處理" && sign==1){wx=.161;wy=headY+.014;wz=.091;ex=.27;ey=shoulder-.01;ez=.07;}
                if(a=="已停止"){wy=hip-.087;wz=.074;}
                if(p.Folder || p.Reach>0){
                    if(sign==-1 && (p.Folder || p.Insert>0)){
                        wx=-.106;wy=hip+.174-p.Lower*.245*p.Insert;wz=.215+p.Insert*(StudioFloor.DockOffset-.649-upperZ-.215);
                        ey=hip+.12;ez=.13+p.Insert*.16;
                    }else if(sign==1 && p.Reach>0){
                        // The hand first meets the closed handle, follows its travel and releases it after closing.
                        wx=.17;wy=wy+(.76-wy)*p.Reach;
                        double handle=StudioFloor.DockOffset-(.484+p.Drawer*.38)-upperZ;
                        wz=wz+(handle-wz)*p.Reach;ey=hip+.12;ez=.14+p.Reach*.16;
                    }
                }
                var shoulderPt=torso.At(sign*.165,shoulder-.006,0);var elbow=torso.At(ex,ey,ez);var wrist=torso.At(wx,wy,wz);
                r.Link(shoulderPt,elbow,.132,.133,coat,true);r.Oval(torso,ex,ey,ez,.103,.106,.104,coat);
                var cuff=StudioPoint.Between(elbow,wrist,.86);
                r.Link(elbow,cuff,.103,.106,coat,true);r.Link(cuff,wrist,.090,.088,Shirt,false);
                r.Oval(torso,wx,wy,wz+.011,.095,.08,.106,skin);
                r.Oval(torso,wx-sign*.037,wy+.016,wz+.029,.047,.047,.061,skin);
                if(typing)for(int k=0;k<3;k++)r.Oval(torso,wx+(k-1)*.020,wy-.012,wz+.061,.022,.028,.054,skin);
            }
            if(a=="驗核" || p.Folder){
                double z=p.Folder?.222+p.Insert*(StudioFloor.DockOffset-.649-upperZ-.222):.328,y=p.Folder?hip+.202-p.Lower*.252:shoulder-.057;
                r.Box(torso,0,y,z,.34,.229,.035,p.Folder?0xe4b568:Shirt);
                r.Box(torso,-.084,y+.121,z,.113,.036,.03,p.Folder?Gold:0xbac9c7);
                if(!p.Folder)for(int j=0;j<3;j++)r.Box(torso,-.013,y+.052-j*.04,z-.022,.212-j*.029,.012,.01,0x78928a);
            }
        }
        private static void Head(StudioRenderer r,StudioFrame f,int style,int skin,int hair,bool speaking,double t)
        {
            const int eye=0x342e2c;int shade=StudioRenderer.Blend(skin,0xa4664e,.36);
            r.Oval(f,0,0,0,.361,.408,.327,skin);
            for(int s=-1;s<=1;s+=2){
                r.Oval(f,s*.18,-.013,.002,.067,.101,.068,skin);r.Oval(f,s*.19,-.013,.023,.039,.055,.027,shade);
            }
            r.HairShell(f,hair);
            for(int j=0;j<7;j++){
                double x=(j-3)*.043,side=style%2==0?1:-1;
                double top=.155+.026*Math.Cos(j*.61),tip=.084+.024*Math.Cos(j*.70+style),outer=Math.Abs(x)/.15;
                r.Leaf(f.At(side*(x-.034),top,.108-outer*.044),f.At(side*(x+.047),tip,.166-outer*.060),
                    .076,.049,StudioRenderer.Blend(hair,0xcd9f7d,.048+(j%3)*.035));
            }
            if(style==2 || style==4){r.Oval(f,0,.137,-.169,.185,.172,.154,hair);r.Oval(f,-.135,-.007,-.073,.093,.22,.13,hair);}
            if(style==1 || style==5)r.Leaf(f.At(-.133,.095,.071),f.At(.063,.209,.054),.125,.085,StudioRenderer.Blend(hair,0xd2a77b,.09));
            for(int s=-1;s<=1;s+=2){
                r.Oval(f,s*.068,.015,.146,.062,.046,.027,0xf7ead5);
                r.Oval(f,s*.067,.015,.164,.027,.035,.013,eye);r.Oval(f,s*.067-.006,.022,.172,.009,.011,.009,0xfff8e6);
                r.Link(f.At(s*.043,.063,.151),f.At(s*.096,.067,.138),.016,.018,hair,false);
                r.Oval(f,s*.11,-.043,.124,.055,.027,.014,StudioRenderer.Blend(skin,0xb66e62,.30));
            }
            r.Oval(f,0,-.017,.168,.053,.067,.062,skin);
            r.Oval(f,0,-.093,.136,speaking?.067:.057,speaking?.027+.012*Math.Abs(Math.Sin(t*4)):.015,.023,0x945e51);
            if(style==0){
                // White swept locks and a two-part moustache keep the silhouette readable across the room.
                for(int side=-1;side<=1;side+=2){
                    for(int j=0;j<5;j++)r.Leaf(f.At(side*.135,.14-j*.028,-.04+j*.013),f.At(side*(.247+.012*Math.Sin(j)),.19-j*.052,-.08),.092,.064,hair);
                    r.Leaf(f.At(side*.008,-.055,.172),f.At(side*.086,-.078,.153),.041,.034,0xb5afa1);
                }
            }else if(style==1){
                for(int side=-1;side<=1;side+=2)for(int j=0;j<5;j++){
                    double y=.098-j*.066;r.Oval(f,side*(.160+.019*Math.Sin(j)),y,-.043,.119,.108,.139,hair);
                    r.Oval(f,side*.19,y+.016,.014,.058,.054,.045,StudioRenderer.Blend(hair,Shirt,.21));
                }
            }else if(style==2){
                r.Oval(f,0,.157,-.015,.400,.160,.353,0x394c50);
                r.Oval(f,0,.115,.040,.407,.055,.366,0x263b42);
            }else if(style==3){
                for(int s=-1;s<=1;s+=2)r.Link(f.At(s*.035,.069,.158),f.At(s*.119,.084,.131),.032,.027,hair,false);
                r.Oval(f,0,-.035,.188,.071,.077,.062,skin);
            }else if(style==4){
                r.Oval(f,0,.144,.009,.517,.039,.451,0xa28b70);r.Oval(f,0,.213,-.01,.328,.176,.308,0xae997e);
                r.Cylinder(f,0,.169,-.01,.327,.047,.301,0x5e5149);
            }else if(style==5){
                r.Leaf(f.At(-.126,.090,.100),f.At(.091,.195,.042),.131,.069,hair);
                for(int j=0;j<3;j++)r.Link(f.At(-.12+j*.03,.135,.111),f.At(.023+j*.03,.185,.079),.009,.011,StudioRenderer.Blend(hair,Shirt,.25),true);
            }
            if(style==6){
                for(int s=-1;s<=1;s+=2){
                    double cx=s*.069;
                    for(int n=0;n<10;n++){
                        double a=n*Math.PI/5,b=(n+1)*Math.PI/5;
                        r.Link(f.At(cx+Math.Cos(a)*.053,.018+Math.Sin(a)*.041,.166),f.At(cx+Math.Cos(b)*.053,.018+Math.Sin(b)*.041,.166),.010,.010,Ink,false);
                    }
                    r.Link(f.At(s*.12,.029,.163),f.At(s*.168,.035,.046),.011,.012,Ink,false);
                }
                r.Link(f.At(-.019,.022,.167),f.At(.019,.022,.167),.010,.010,Ink,false);
            }
        }
    }
}
