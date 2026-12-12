using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private static void StudioRoutes()
        {
            for(int count=1;count<=6;count++){
                var floor=new StudioFloor(count);
                Check(floor.Seats.All(s=>s.Cos>.82),"default camera sees every face for "+count+" seats");
                Check(floor.Seats.All(s=>s.At(0,0,StudioFloor.DeskOffset).Z>s.Origin.Z),"devices sit in front of each seated actor");
                for(int seat=-1;seat<count;seat++){
                    var home=floor.Home(seat);var route=floor.Route(seat);string label=count+" seats / "+seat;
                    Check(route.Count>=2 && route[0].Minus(home.Origin).Length<.0001 && route.Last().Minus(floor.Dock).Length<.0001,"valid door-to-drawer route: "+label);
                    var obstacles=floor.Barriers(seat);
                    Check(route.Skip(1).Select((end,i)=>StudioFloor.Clear(route[i],end,obstacles)).All(valid=>valid),"entire swept path clears desks, rolled-back chairs and drawer: "+label);
                    var trip=new StudioTrip(home,route);var prev=trip.Sample(0);bool forward=true,clear=true,filed=false,returnedEmpty=true;
                    var stages=new List<string>();
                    for(double t=.015;t<trip.Duration;t+=.015){
                        var p=trip.Sample(t);var v=p.Position.Minus(prev.Position);
                        if(v.Length>.0001 && p.Action=="步行"){
                            forward=forward && (v.X*Math.Sin(p.Yaw)+v.Z*Math.Cos(p.Yaw))/v.Length>.995;
                            clear=clear && StudioFloor.Clear(prev.Position,p.Position,obstacles) && p.Chair>.99;
                        }
                        if(p.Placed>.5)filed=true;
                        if(filed && p.Folder)returnedEmpty=false;
                        if(stages.Count==0 || stages.Last()!=p.Action)stages.Add(p.Action);
                        prev=p;
                    }
                    var endPose=trip.Sample(trip.Duration);var monitor=home.At(0,1.15,1.04);var keyboard=home.At(0,.8,.62);
                    Check(forward && clear && filed && returnedEmpty && stages.Contains("開櫃") && stages.Contains("放入檔案") && stages.Contains("入座"),"forward walking, drawer handoff and empty-handed return: "+label);
                    Check(endPose.Position.Minus(home.Origin).Length<.00001 && Math.Abs(StudioTrip.Angle(endPose.Yaw-home.Yaw))<.00001 && endPose.Stand==0 && endPose.Chair==0 &&
                        (monitor.X-keyboard.X)*Math.Sin(endPose.Yaw)+(monitor.Z-keyboard.Z)*Math.Cos(endPose.Yaw)>.40,"chair, actor, keyboard and monitor share the final facing: "+label);
                }
            }
        }
        private static CrewState StudioTeam(int count)
        {
            string[] roles={"執行者","觀點提出者","驗核者","研究員","編輯","統籌"},services={Services.Codex,Services.Antigravity,Services.DeepSeek};
            return new CrewState{Goal="整理本週工作紀要",Status="進行中",InFlight="studio-work",Members=Enumerable.Range(0,count).Select(i=>
                new CrewMember{Role=roles[i],Task=i==0?"整理並儲存工作紀要":"核對本輪工作進度",Service=services[i%3],Writes=i==0}).ToArray()};
        }
        private static void StudioViews(string temp,string folder,bool sampleOnly)
        {
            Directory.CreateDirectory(folder);var project=FlowProject(temp);var store=new RelayStore(Path.Combine(temp,"studio-state"));store.Put(project);
            var documents=new WorkspaceDocuments(store);var model=StudioTeam(1);var scenes=new List<CrewScene>();double now=0;
            try{
                foreach(int view in new[]{3,1,2}){
                    var scene=new CrewScene(()=>now){Size=view==3?new Size(790,516):new Size(420,245)};
                    scene.Camera(view);scene.FocusWork=true;scene.Labels=view==3;scene.Bind(model,0,true,true);scene.SelectSeat(-1);scenes.Add(scene);
                }
                string path=documents.Create(project,Path.Combine(documents.WorkFolder(project,true),"工作紀要.docx"),"本週工作紀要\n\n文件已整理並核對。","studio-receipt");
                Check(File.Exists(path) && RelayFiles.Content(path,true).Contains("核對"),"sample is driven by a Word file committed by the local document writer");
                model.Reports.Add(new CrewReport{Seat=0,Text="工作紀要已存妥。",File=path,Turn="studio-receipt",Phase="已交付"});model.InFlight=null;
                foreach(var scene in scenes)scene.Bind(model,1,false,false);
                double duration=scenes[0].TripDuration;Check(duration>7 && scenes.All(s=>s.TripDuration==duration),"the three cameras share one complete delivery");
                // Deliberately draw a second overlapping box in both orders and use the same depth target as the scene.
                DepthPick();StudioQueue(path);
                var fullFloor=new StudioFloor(6);var agenda=StudioTeam(6);
                using(var rendering=new StudioRenderer(900,560,fullFloor,.43,.55,1)){
                    StudioFurniture.Room(rendering,fullFloor,agenda,-1,false);
                    double boardX=fullFloor.BoardX;
                    var projected=rendering.Point(new StudioPoint(boardX,fullFloor.BoardY,StudioFloor.Back+.382));
                    Check(rendering.Pick((int)projected.X,(int)projected.Y)==-3,"presentation screen surface opens the agenda at its projected pixel");
                }
                const int frames=225;
                using(var title=new Font(Ui.Bold.FontFamily,27,FontStyle.Bold,GraphicsUnit.Pixel))
                using(var body=new Font(Ui.Body.FontFamily,18,FontStyle.Regular,GraphicsUnit.Pixel))
                using(var small=new Font(Ui.Bold.FontFamily,15,FontStyle.Bold,GraphicsUnit.Pixel))
                using(var ink=new SolidBrush(Color.FromArgb(40,64,61)))using(var quiet=new SolidBrush(Color.FromArgb(77,99,93)))
                using(var active=new SolidBrush(Color.FromArgb(54,108,96)))using(var pale=new SolidBrush(Color.FromArgb(208,220,211))){
                    string[] steps={"打字","起身","走向檔案櫃","歸檔","回座","入座"};bool deposited=false;
                    for(int frame=0;frame<frames;frame++){
                        now=duration*frame/(frames-1);var s=scenes[0].DeliveryAction;
                        if(s=="放入檔案" || s=="關櫃")deposited=true;
                        if(sampleOnly && frame!=0 && frame!=76 && frame!=140 && frame!=224)continue;
                        using(var frameImage=new Bitmap(1280,720,PixelFormat.Format24bppRgb))using(var g=Graphics.FromImage(frameImage)){
                            g.Clear(Color.FromArgb(241,243,237));g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                            g.DrawString("協作指揮室",title,ink,24,13);g.DrawString("工作紀要.docx",body,quiet,1035,19);
                            g.DrawString("正面",small,quiet,27,73);g.DrawString("側面",small,quiet,833,73);g.DrawString("俯視",small,quiet,833,342);
                            for(int camera=0;camera<3;camera++){
                                var scene=scenes[camera];using(var shot=new Bitmap(scene.Width,scene.Height)){
                                    scene.DrawToBitmap(shot,scene.ClientRectangle);
                                    g.DrawImageUnscaled(shot,camera==0?24:834,camera==2?365:96);
                                }
                            }
                            int stage=s=="打字"?(deposited?5:0):s=="起身"?1:s=="入座"?5:s=="開櫃" || s=="放入檔案" || s=="關櫃"?3:deposited?4:2;
                            g.DrawString("交付進度",small,quiet,24,644);
                            for(int i=0;i<steps.Length;i++){
                                int x=132+i*184;g.FillRectangle(i<=stage?active:pale,x,641,168,3);
                                g.DrawString(steps[i],body,i==stage?ink:quiet,x,651);
                            }
                            frameImage.Save(Path.Combine(folder,frame.ToString("D3")+".png"),ImageFormat.Png);
                        }
                    }
                }
                var six=StudioTeam(6);six.Reports.Add(new CrewReport{Seat=0,Turn="studio-receipt",File=path,Text="工作紀要已存妥，請驗核者核對。"});
                using(var full=new CrewScene(()=>now){Size=new Size(1200,690)}){
                    full.Bind(six,1,false,true);full.SelectSeat(2);full.Home();
                    using(var b=new Bitmap(full.Width,full.Height)){full.DrawToBitmap(b,full.ClientRectangle);b.Save(Path.Combine(folder,"six.png"),ImageFormat.Png);}
                }
                using(var captain=new CrewScene(()=>now){Size=new Size(920,568)}){
                    captain.Bind(six,1,false,true);captain.Camera(4);captain.Labels=false;captain.BossDirected();now+=.65;
                    Check(captain.Pose(-1)=="主管指導","sending guidance raises the supervisor's hand");
                    using(var b=new Bitmap(captain.Width,captain.Height)){captain.DrawToBitmap(b,captain.ClientRectangle);b.Save(Path.Combine(folder,"captain.png"),ImageFormat.Png);}
                    now+=2;captain.Refresh();using(var b=new Bitmap(captain.Width,captain.Height))captain.DrawToBitmap(b,captain.ClientRectangle);
                    Check(captain.Pose(-1)=="主管","supervisor returns to idle when the gesture completes");
                    captain.Motion=false;captain.BossDirected();Check(captain.Pose(-1)=="主管","motion preference covers the supervisor gesture");
                }
                foreach(var scene in scenes){scene.Bind(model,1,false,false);Check(scene.TripDuration==0,"refresh cannot replay an already delivered report");}
            }finally{foreach(var scene in scenes)scene.Dispose();}
        }
        private static void StudioQueue(string file)
        {
            double now=0;var team=StudioTeam(2);
            using(var scene=new CrewScene(()=>now){Size=new Size(420,270)})
            using(var image=new Bitmap(420,270)){
                scene.Bind(team,0,false,true);
                team.Reports.Add(new CrewReport{Seat=0,File=file,Turn="save-A"});
                team.Reports.Add(new CrewReport{Seat=1,File=file,Turn="save-B"});
                team.Reports.Add(new CrewReport{Seat=1,File=file+".missing",Turn="unsaved"});
                scene.Bind(team,1,false,false);scene.Bind(team,1,false,false);
                Check(scene.Pose(0)=="打字" && scene.Pose(1)=="已回報","a burst of two verified saves admits only the first actor to the aisle");
                now+=scene.TripDuration+.02;scene.DrawToBitmap(image,scene.ClientRectangle);
                Check(scene.Pose(0)=="已回報" && scene.Pose(1)=="打字","the second actor leaves only after the first has sat down");
                now+=scene.TripDuration+.02;scene.DrawToBitmap(image,scene.ClientRectangle);
                Check(scene.TripDuration==0,"a missing file or repeated refresh cannot schedule another trip");
                scene.DeliverBoss(file);Check(scene.Pose(-1)=="打字" && scene.TripDuration>0,"local manual save is delivered by the supervisor");
                scene.Motion=false;scene.Motion=true;scene.Bind(team,1,false,false);
                Check(scene.TripDuration==0,"turning animation off clears only the visual queue");
            }
            using(var live=new CrewScene{Size=new Size(420,270)}){
                live.Bind(team,1,true,true);
                var timer=(Timer)typeof(CrewScene).GetField("frames",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(live);
                Check(timer.Enabled,"visible live work can animate");live.Suspended=true;Check(!timer.Enabled,"minimizing suspends the drawing timer");
                live.Suspended=false;Check(timer.Enabled,"restoring restarts drawing for live work");live.Visible=false;Check(!timer.Enabled,"hidden stage consumes no animation ticks");
            }
        }
        private static void DepthPick()
        {
            var floor=new StudioFloor(1);var near=new StudioFrame(new StudioPoint(0,.65,.25),0);var far=new StudioFrame(new StudioPoint(0,.65,-.3),0);
            using(var r=new StudioRenderer(330,220,floor,0,.18,1)){
                var center=r.Point(near.Origin);
                for(int order=0;order<2;order++){
                    r.Clear(false);for(int n=0;n<2;n++){bool front=n==order;r.ObjectId=front?4:2;r.Box(front?near:far,0,0,0,1,.88,.25,front?0x50917f:0x325871);}
                    Check(r.Pick((int)center.X,(int)center.Y)==4,"nearest surface is visible and clickable regardless of draw order");
                }
            }
        }
    }
}
