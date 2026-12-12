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
        private static double Timed(Action action)
        {
            var watch=Stopwatch.StartNew();action();return watch.Elapsed.TotalMilliseconds;
        }

        private static double P95(List<double> samples)
        {
            return samples.OrderBy(x=>x).ElementAt((int)Math.Ceiling(samples.Count*.95)-1);
        }

        // Uses local fixtures and paints real controls. The video frame times exclude the timer's wait.
        private static void WorkbenchPerformance(string temp)
        {
            var p=FlowProject(temp);p.GroupWorkspace=true;
            using(var hub=new RelayController(Path.Combine(temp,"bench-records"),s=>null,()=>null,()=>null,s=>null,null)){
                hub.Store.Put(p);hub.Store.Index.LastGroupProject=p.Id;
                var record=hub.Cards.Read(p,false);record.Crew=StudioTeam(6);
                var body=string.Concat(Enumerable.Repeat("這是已完成的工作報告。包含模型觀點、實際結果與文件。\n\n",48));
                for(int i=0;i<75;i++)record.Turns.Add(new CardTurn{Id="m"+i,Time=DateTime.UtcNow.AddMinutes(-100+i).Ticks,Target=Services.Codex,State="已完成",Message="整理文件 "+i,Reply=body+"結尾 "+i,Artifact=i%3==0});
                hub.Cards.Save(record);
                var switches=new List<double>();var sceneOpens=new List<double>();var returns=new List<double>();var keys=new List<double>();var opens=new List<double>();var histories=new List<double>();
                for(int i=0;i<4;i++){
                    var start=Stopwatch.StartNew();
                    using(var desk=new GroupWorkspace(hub,null)){
                        desk.ClientSize=new Size(1000,700);desk.Show();Application.DoEvents();
                        var input=(TextBox)desk.Controls.Find("GroupInput",true)[0];input.Focus();input.AppendText("測");input.Update();
                        opens.Add(start.Elapsed.TotalMilliseconds);
                        for(int j=0;j<25;j++)keys.Add(Timed(()=>{input.AppendText("字");desk.Update();Application.DoEvents();}));
                        var conversation=Descendants(desk).OfType<CardConversation>().First();
                        Until(()=>conversation.FullHistory!=null,"history becomes readable");histories.Add(start.Elapsed.TotalMilliseconds);
                        var change=Stopwatch.StartNew();
                        desk.Navigate(WorkspaceView.Studio);Application.DoEvents();
                        switches.Add(change.Elapsed.TotalMilliseconds);var current=Descendants(desk).OfType<CrewScene>().Single();
                        Until(()=>current.Visible && current.Ready,"first 3D frame");
                        sceneOpens.Add(change.Elapsed.TotalMilliseconds);
                        desk.Navigate(WorkspaceView.Conversation);Application.DoEvents();
                        returns.Add(Timed(()=>{desk.Navigate(WorkspaceView.Studio);Application.DoEvents();}));
                        desk.Close();
                    }
                }
                Console.WriteLine("ROOM interactive_ms={0:F1} first_visible_ms={1:F1} return_median_ms={2:F1}",switches[0],sceneOpens[0],returns.OrderBy(x=>x).ElementAt(2));
                Console.WriteLine("WORKSPACE first_open_ms={0:F1} reopen_median_ms={1:F1} input_p95_ms={2:F1} first_history_and_25_edits_ms={3:F1}",opens[0],opens.Skip(1).OrderBy(x=>x).ElementAt(1),P95(keys),histories[0]);
            }
            double time=0;var frames=new List<double>();
            using(var host=new Form{ClientSize=new Size(820,520)})
            using(var scene=new CrewScene(()=>time)){
                host.Controls.Add(scene);scene.Bind(StudioTeam(6),0,true,true);host.Show();Application.DoEvents();
                for(int i=0;i<100;i++){time+=1.0/30;frames.Add(Timed(scene.Refresh));}
                Console.WriteLine("SCENE six_seats frame_mean_ms={0:F1} frame_p95_ms={1:F1} render_capacity_fps={2:F1}",frames.Average(),P95(frames),1000/frames.Average());
                host.Close();
            }
            using(var host=new Form{ClientSize=new Size(820,520)})
            using(var scene=new CrewScene()){
                host.Controls.Add(scene);scene.Bind(StudioTeam(6),0,true,true);host.Show();Application.DoEvents();
                Until(()=>scene.Ready,"live scene ready");int initial=scene.PresentedFrames;
                var wall=Stopwatch.StartNew();
                while(wall.Elapsed.TotalSeconds<3){Application.DoEvents();System.Threading.Thread.Sleep(1);}
                Console.WriteLine("SCENE six_seats displayed_fps={0:F1}",(scene.PresentedFrames-initial)/wall.Elapsed.TotalSeconds);
                host.Close();
            }
        }
    }
}
