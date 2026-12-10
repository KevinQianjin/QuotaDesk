using System;

namespace QuotaDesk
{
    internal static class StudioPeople
    {
        internal static void Draw(StudioRenderer r,StudioPose p,int index,double clock,StudioPoint boss,int appearance=-1)
        {
            int who=index<0?5:appearance<0?index:appearance;
            var f=new StudioFrame(p.Position,p.Yaw);double phase=clock*.42+who*.13;
            string clip;bool loop=true;
            switch(p.Action){
                case "打字":clip="type";phase=clock*1.55;break;
                case "思考":clip="think";break;
                case "驗核":clip="read";break;
                case "已暫停":clip="pause";break;
                case "需處理":clip="error";break;
                case "已回報":clip="done";break;
                case "主管指導":clip="done";phase=clock*.95;break;
                case "發言":clip="talk";phase=clock*.68;break;
                case "步行":clip=p.Folder?"carry":"walk";phase=p.WalkCycle;break;
                case "入座":case "起身":clip="rise";loop=false;phase=p.Stand;break;
                case "開櫃":case "放入檔案":case "關櫃":clip="file";loop=false;phase=p.Insert;break;
                case "轉身":clip="stand";break;
                default:clip="sit";break;
            }
            r.Shadow(f,.066,.045,.91,.75,.34);
            // Seated speakers acknowledge the supervisor without turning their seat away from their desk.
            if(p.Action=="發言"){
                var to=boss.Minus(p.Position);
                double delta=StudioTrip.Angle(Math.Atan2(to.X,to.Z)-p.Yaw);
                f=new StudioFrame(f.Origin,f.Yaw+Math.Max(-.25,Math.Min(.25,delta)));
            }
            r.Asset(f,index<0?"StudioCaptain":StudioCast.Ids[who],clip,phase,loop);
            if(p.Folder || p.Action=="驗核"){
                double y=p.Folder?.997-p.Lower*.245:1.01,z=p.Folder?.30+p.Insert*(StudioFloor.DockOffset-.649-.30):.34;
                r.Box(f,0,y,z,.34,.229,.035,p.Folder?0xe4b568:0xf5edda);
                r.Box(f,-.082,y+.121,z,.113,.036,.03,p.Folder?0xe1b876:0xbac9c7);
                if(!p.Folder)for(int j=0;j<3;j++)r.Box(f,-.013,y+.052-j*.04,z+.023,.212-j*.029,.012,.01,0x78928a);
            }
        }
    }
}
