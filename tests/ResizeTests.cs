using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private static void ResizeStress(string temp)
        {
            Check(CrewScene.FitFrame(new Size(600,200),new Size(900,900))==new Rectangle(0,300,900,300),"wide snapshot stays proportional");
            Check(CrewScene.FitFrame(new Size(400,800),new Size(900,400))==new Rectangle(350,0,200,400),"portrait snapshot stays proportional");
            var samples=new List<double>();var exact=new List<double>();
            var p=FlowProject(temp);p.GroupWorkspace=true;p.Name="Studio";
            using(var hub=new RelayController(Path.Combine(temp,"resize"),s=>null,()=>null,()=>null,s=>null,null))
            using(var desk=new GroupWorkspace(hub,null)){
                hub.Store.Put(p);hub.Store.Index.LastGroupProject=p.Id;
                var record=hub.Cards.Read(p,false);
                var state=StudioTeam(6);state.InFlight=null;state.Status="已暫停";state.Quality=4;
                state.Reports.Add(new CrewReport{Seat=0,Turn="note",Text="## Notes\nThe remaining tasks have been assigned. Open the full report to see the file list."});
                record.Crew=state;record.Group=new GroupSettings{Roles=true,Seats=state.Members.Select(m=>m.Seat()).ToArray(),Rounds=1,Solo=state.Members[0].Seat()};
                hub.Cards.Save(record);desk.ClientSize=new Size(570,458);desk.Show();Application.DoEvents();
                desk.Navigate(WorkspaceView.Studio);var scene=Descendants(desk).OfType<CrewScene>().Single();
                Until(()=>scene.Ready,"initial frame");
                bool windows=Environment.OSVersion.Platform==PlatformID.Win32NT;
                for(int i=0;i<40;i++){
                    var watch=Stopwatch.StartNew();int count=scene.PresentedFrames;
                    if(windows)desk.WindowState=i%2==0?FormWindowState.Maximized:FormWindowState.Normal;
                    else desk.ClientSize=i%2==0?new Size(1440,900):new Size(570,458);
                    Check(scene.HasPicture,"retained frame during transition "+i);
                    Until(()=>scene.CurrentPicture && scene.PresentedFrames>count,"new camera "+i);
                    samples.Add(watch.Elapsed.TotalMilliseconds);
                    Until(()=>scene.Ready,"full resolution "+i);
                    exact.Add(watch.Elapsed.TotalMilliseconds);
                    Check(scene.Height>desk.ClientSize.Height*.5,"stage stays usable at "+desk.ClientSize);
                    if(i<2)foreach(var strip in Descendants(desk).OfType<CommandStrip>().Where(c=>c.Visible))CommandCaptions(strip);
                }
                var interruptions=new List<double>();
                for(int i=0;i<5;i++){
                    if(windows)desk.WindowState=FormWindowState.Maximized;
                    else desk.ClientSize=new Size(1440,900);
                    Until(()=>scene.RenderingDetail || scene.Ready,"maximized detail pass");
                    var watch=Stopwatch.StartNew();
                    int count=scene.PresentedFrames;
                    if(windows)desk.WindowState=FormWindowState.Normal;
                    else desk.ClientSize=new Size(570,458);
                    Check(scene.HasPicture,"preserve last frame if the larger viewport is still rendering");
                    Until(()=>scene.CurrentPicture && scene.PresentedFrames>count,"new dimensions take priority");
                    interruptions.Add(watch.Elapsed.TotalMilliseconds);
                    Until(()=>scene.Ready,"restore after the interrupted render");
                }
                Console.WriteLine("STUDIO rapid_restore_count={0} first_render_max_ms={1:F1}",interruptions.Count,interruptions.Max());
                for(int i=0;i<20;i++){
                    desk.ClientSize=new Size(550+31*i,495+14*i);
                    Application.DoEvents();Check(scene.HasPicture,"continuous drag");
                }
                Until(()=>scene.Ready,"last size wins");
                Shortcut(desk,Keys.F11);Until(()=>scene.Ready,"full screen resizes");
                Shortcut(desk,Keys.Escape);Until(()=>scene.Ready,"restored from full screen");
                Console.WriteLine("STUDIO transitions=40 first_render_p95_ms={0:F1} first_render_median_ms={1:F1} full_p95_ms={2:F1}",P95(samples),samples.OrderBy(x=>x).ElementAt(19),P95(exact));
                desk.Close();
            }
        }
    }
}
