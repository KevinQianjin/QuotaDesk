using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        // Exercise the actual room, delivery queue and document writer without spending API credit.
        // --alpine PATH [frames] exports offscreen stills and an optional 24 fps sequence.
        private static void Alpine(string temp,string folder,bool video)
        {
            Directory.CreateDirectory(folder);
            var project=FlowProject(temp);var store=new RelayStore(Path.Combine(temp,"mountain-desk"));store.Put(project);
            var documents=new WorkspaceDocuments(store);var team=StudioTeam(6);
            team.Members[0].Role="策劃";team.Members[1].Role="研究員";team.Members[2].Role="執行者";
            team.Members[2].Service=Services.Codex;team.Members[5].Role="驗核者";team.Next=2;
            team.Goal="本週工作報告";team.Lighting=1;
            double now=0;
            using(var room=new CrewScene(()=>now){Size=new Size(1280,720),Quality=1})
            using(var image=new Bitmap(room.Width,room.Height,PixelFormat.Format24bppRgb)){
                int serial=0;
                Action<string> snapshot=name=>{
                    room.DrawToBitmap(image,room.ClientRectangle);
                    if(!room.Ready)throw new Exception("Room did not finish drawing.");
                    if(name!=null)image.Save(Path.Combine(folder,name+".png"),ImageFormat.Png);
                };
                Action<double> clip=duration=>{
                    int frames=(int)Math.Ceiling(duration*24);double start=now;
                    if(video)for(int i=0;i<frames;i++){
                        now=start+duration*i/frames;snapshot(null);
                        image.Save(Path.Combine(folder,(serial++).ToString("D4")+".bmp"),ImageFormat.Bmp);
                    }
                    now=start+duration;
                };
                room.Bind(team,0,true,true);room.Activity(team.InFlight,"thinking");
                room.BossDirected();clip(.64);snapshot("guide");clip(1.5);snapshot("think");
                room.Camera(4);room.BossDirected();clip(.72);snapshot("captain");clip(1.41);room.Home();
                room.Activity(team.InFlight,"speaking");
                room.ShowLive(new CardLiveReply{Discussion=team.InFlight,Turn="demo",Text="我會整理本週成果，再交給驗核者。"});
                clip(.65);snapshot("day");clip(1.85);
                room.ShowLive(null);room.Activity(team.InFlight,"typing");clip(1.7);snapshot("typing");
                team.Next=5;team.Lighting=2;room.Bind(team,0,true,false);room.Activity(team.InFlight,"thinking");
                clip(.55);snapshot("sunset");clip(.86);room.Activity(team.InFlight,"typing");clip(1.12);
                string path=documents.Create(project,Path.Combine(documents.WorkFolder(project,true),"本週工作報告.docx"),
                    "本週工作報告\n\n本月成果、負責人和交付日期已核對。","demo-delivery");
                Check(File.Exists(path) && RelayFiles.Content(path,true).Contains("交付日期"),"showcase document saved and read back");
                team.Reports.Add(new CrewReport{Seat=5,Text="已核對並儲存本週工作報告。",File=path,Turn="demo-delivery",Phase="已交付"});
                team.InFlight=null;room.Bind(team,1,false,false);var trip=room.TripDuration;
                Check(trip>7,"filing began after confirmed save");
                clip(trip*.28);snapshot("walk");room.Camera(5);clip(trip*.225);snapshot("filing");clip(trip*.157);room.Home();clip(trip*.347);snapshot("return");
                Check(room.TripDuration==0,"returned from filing and sat down");
                team.Lighting=3;team.Status="已完成";room.Bind(team,1,false,false);
                room.BossDirected();clip(.76);snapshot("night");clip(1.45);
                room.Camera(2);room.Labels=false;snapshot("top");
            }
        }
    }
}
