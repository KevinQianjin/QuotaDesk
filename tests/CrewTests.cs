using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private static void CrewRules(string temp)
        {
            var dir=Directory.CreateDirectory(Path.Combine(temp,"crew-engine")).FullName;var p=FlowProject(dir);
            p.Files=new string[0];var api=new CardApiFixture{Answer="驗核項目及下一步。"};string cli=ExampleCli(dir,p.Root,"card");
            var fx=Path.GetDirectoryName(cli);File.WriteAllText(Path.Combine(fx,"card-reply"),"正式交付內容。");
            using(var h=new RelayController(Path.Combine(dir,"state"),s=>new Connection("fixture","local"),()=>cli,()=>null,s=>null,api,null,null,()=>cli)){
                h.Store.Put(p);var director=new CrewDirector(h);var plan=CrewState.Defaults(true);
                plan.Goal="幫我建立「交接紀要」.docx";plan.Members=new[]{
                    new CrewMember{Service=Services.DeepSeek,Role="構想",Task="整理需求"},
                    new CrewMember{Service=Services.Codex,Role="交付",Task="建立 Word 文件",Writes=true},
                    new CrewMember{Service=Services.DeepSeek,Role="驗核者",Task="檢查文件"}};
                director.Configure(p,plan);var held=new TaskCompletionSource<bool>();api.Wait=held;
                var first=director.Start(p);Check(SpinWait.SpinUntil(()=>{lock(api.Packets)return api.Packets.Count==1;},10000),"first paid seat dispatched");
                foreach(string guide in new[]{"保留專案代號","使用繁體中文","補上負責人","核對資源分配"})director.Guide(p,guide);director.Pause();held.SetResult(true);first.GetAwaiter().GetResult();
                var state=director.Read(p);Check(state.Status=="已暫停" && state.Round==1 && state.Next==1 && state.Reports.Count==1,"pause drains exactly one active seat");
                director.Start(p).GetAwaiter().GetResult();state=director.Read(p);
                Check(state.Status=="已完成" && state.Reports.Count==3 && state.Round==2,"finite collaboration finishes the assigned seats in order: "+state.Status+" "+state.Detail);
                Check(File.Exists(state.Delivered) && RelayFiles.Content(state.Delivered,true).Contains("正式交付") && state.Reports[1].File==state.Delivered,"verified native file appears as a receipt for its actual executor");
                Check(api.Packets.Last().Contains("核對資源分配") && api.Packets.Last().Contains("保留專案代號") && director.Read(p).PendingGuidance.Count==0 && api.Packets.Last().Contains("正式交付") && api.Packets.Last().Contains("驗核者"),"verifier receives current supervisor directions and the saved document content");
                Check(h.Cards.Read(p,false).Group==null && new CrewDirector(h).Read(p).Reports.Count==3,"room survives restart without changing solo workspace settings");
                plan.Goal="整理接下來的工作";plan.Continuous=true;plan.Members=plan.Members.Take(2).ToArray();director.Configure(p,plan);
                File.WriteAllText(Path.Combine(fx,"native-file"),"track");
                var loop=director.Start(p);
                Check(SpinWait.SpinUntil(()=>director.Read(p).Round>=4 || loop.IsCompleted,20000) && !loop.IsCompleted,"continuous plan advances past three rounds without intervention");
                director.Stop();loop.GetAwaiter().GetResult();state=director.Read(p);
                Check(!director.Running && state.Status=="已停止","stop cancels the run and leaves no background scheduling");
                var observed=h.Documents.List(p).FirstOrDefault(f=>Path.GetFileName(f.Path)=="native-codex.txt");
                Check(observed!=null && observed.Observed,"the cabinet tracks a native tool's real output without claiming cleanup ownership");
                plan.Continuous=false;director.Configure(p,plan);api.Code=(System.Net.HttpStatusCode)429;int before=api.Packets.Count;
                director.Start(p).GetAwaiter().GetResult();state=director.Read(p);
                Check(state.Status=="需處理" && state.InFlight!=null && before+1==api.Packets.Count,"provider refusal leaves a durable pending step and stops the team");
                Reject(()=>new CrewDirector(h).Start(p).GetAwaiter().GetResult(),"reopening cannot automatically replay a failed or unknown paid dispatch");
                director.Resolve(p,false);Check(director.Read(p).InFlight==null && director.Read(p).Next==0,"user can explicitly approve a retry after reviewing the result");
                var tiny=h.Store.Get(p.Id).Copy();tiny.Budget=0;h.Store.Put(tiny);api.Code=System.Net.HttpStatusCode.OK;
                before=api.Packets.Count;director.Start(tiny).GetAwaiter().GetResult();
                Check(api.Packets.Count==before && director.Read(p).Status=="需處理","project budget exhaustion halts before another paid request");
            }
        }

        private static void CrewDesktop(string temp,string shots)
        {
            var dir=Directory.CreateDirectory(Path.Combine(temp,"crew-desktop")).FullName;var p=FlowProject(dir);
            p.Name="月報編輯室";p.Files=new string[0];string cli=ExampleCli(dir,p.Root,"card");
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(cli),"agy-reply"),"月報可分成本月成果、待解問題及下月安排三段。");
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(cli),"card-reply"),"本月工作紀要\n\n本月成果\n完成工作盤點及日程核對。\n\n下月安排\n逐項確認負責人與交付日期。");
            var api=new CardApiFixture{Answer="已核對月報中的工作項目與交付日期，可交給主管審閱。"};
            using(var h=new RelayController(Path.Combine(dir,"state"),s=>new Connection("fixture","local"),()=>cli,()=>null,s=>null,api,null,null,()=>cli))
            using(var room=new CrewRoom(h,null,true)){
                h.Store.Put(p);h.Store.Index.LastCrewProject=p.Id;var cfg=CrewState.Defaults(true);cfg.Goal="幫我建立「本月工作紀要」.docx";
                var director=new CrewDirector(h);director.Configure(p,cfg);room.Show();Application.DoEvents();
                var scene=(CrewScene)room.Controls.Find("CrewScene",true).Single();var pages=(SegmentedBar)room.Controls.Find("CrewPages",true).Single();
                var editor=(Button)room.Controls.Find("CrewConfigure",true).Single();
                InDialog<CrewSetup>(editor.PerformClick,d=>{
                    Check(d.Controls.Find("CrewRoster",true).Single() is ListBox && ((ListBox)d.Controls.Find("CrewRoster",true).Single()).Items.Count==3,"each configured role has a model seat in the room setup");
                    SaveDialogShot(d,shots,"QuotaDesk-2.24.0-crew-setup");d.Close();});
                var held=new TaskCompletionSource<bool>();api.Wait=held;var run=room.StartApproved(p);
                Until(()=>{lock(api.Packets)return api.Packets.Count==1;},"verifier is in progress after the document has been written");
                var live=director.Read(p);Check(live.Reports.Any(x=>x.File!=null && File.Exists(x.File)),"the archival animation follows a committed document");
                Until(()=>scene.Pose(2)=="驗核","assigned verifier uses the reading pose while the API is pending");
                h.PublishRoomActivity(p.Id,live.InFlight,"thinking");Until(()=>scene.Pose(2)=="思考","reasoning activity moves the hand to the chin");
                h.PublishRoomActivity(p.Id,live.InFlight,"typing");Until(()=>scene.Pose(2)=="打字","a file change switches to typing");
                h.PublishRoomActivity(p.Id,live.InFlight,"speaking");Until(()=>scene.Pose(2)=="發言","an actual response event switches to speaking");
                var timer=new System.Diagnostics.Stopwatch();timer.Start();
                var frameDir=Environment.GetEnvironmentVariable("QUOTADESK_CAPTURE_MOTION");
                if(shots!=null && !string.IsNullOrEmpty(frameDir)){
                    Directory.CreateDirectory(frameDir);
                    for(int i=0;i<28;i++){while(timer.ElapsedMilliseconds<i*120){Application.DoEvents();Thread.Sleep(8);}Application.DoEvents();
                        using(var bmp=new Bitmap(scene.Width,scene.Height)){scene.DrawToBitmap(bmp,scene.ClientRectangle);bmp.Save(Path.Combine(frameDir,i.ToString("D2")+".png"),System.Drawing.Imaging.ImageFormat.Png);}}
                }
                held.SetResult(true);Until(()=>run.IsCompleted,"scene run completes");Until(()=>room.Controls.Find("CrewStart",true).Single().Text=="新一輪協作","completed room updates its actions");
                var reports=(ListBox)room.Controls.Find("CrewReports",true).Single();Check(reports.Items.Count==3,"three role responses are recorded");
                var motion=(CheckBox)room.Controls.Find("CrewMotion",true).Single();motion.Checked=false;Check(!scene.Motion && director.Read(p).Motion==false,"motion can be disabled independently of event updates");
                SaveDialogShot(room,shots,"QuotaDesk-2.24.0-crew");
                Action<int,bool> clickScene=(seat,bubble)=>{
                    scene.Refresh();Application.DoEvents();var flags=BindingFlags.NonPublic|BindingFlags.Instance;
                    var all=(System.Collections.IEnumerable)typeof(CrewScene).GetField("hits",flags).GetValue(scene);
                    var hit=all.Cast<object>().Last(o=>bubble?(string)o.GetType().GetField("Turn",flags).GetValue(o)!=null:(int)o.GetType().GetField("Seat",flags).GetValue(o)==seat);
                    var area=(RectangleF)hit.GetType().GetField("Area",flags).GetValue(hit);var e=new MouseEventArgs(MouseButtons.Left,1,(int)(area.X+area.Width/2),(int)(area.Y+area.Height/2),0);
                    typeof(CrewScene).GetMethod("OnMouseDown",flags).Invoke(scene,new object[]{e});typeof(CrewScene).GetMethod("OnMouseUp",flags).Invoke(scene,new object[]{e});
                };
                InDialog<DocumentReader>(()=>clickScene(0,true),d=>{Check(d.Controls.Find("ReadingArticle",true).Single().Text.Contains("主管審閱"),"speech bubble opens the full actual model response");d.Close();});
                clickScene(-2,false);Check(pages.SelectedIndex==2 && ((ListView)room.Controls.Find("LocalDocumentList",true).Single()).Items.Count==1,"the 3D cabinet opens the real document list");
                SaveDialogShot(room,shots,"QuotaDesk-2.24.0-crew-files");
                var entry=(TextBox)room.Controls.Find("CrewDirective",true).Single();entry.Text="請在下輪補上日期";
                ((Button)room.Controls.Find("CrewGuide",true).Single()).PerformClick();Check(director.Read(p).Directive=="請在下輪補上日期","the supervisor can steer from the cabinet page");
                room.Close();
            }
        }
    }
}
