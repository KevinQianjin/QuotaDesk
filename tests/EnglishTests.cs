using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private static void EnglishDesktop(string temp,string shots)
        {
            string dir=Directory.CreateDirectory(Path.Combine(temp,"english")).FullName;
            var cache=new RecordStore(Path.Combine(dir,"overview","records.json"));
            var sample=new Records{Display=DisplayOptions.Defaults(false)};var now=DateTime.UtcNow;
            Check(sample.Display.Language==null && Loc.English && Loc.T("設定")=="Settings","English by default");
            Check(Loc.Phase("第 2 輪 · 第 3 位發言")=="Round 2 · Speaker 3","discussion seat number");
            Check(Loc.Notice("上筆用量待核對。已達工作預算提醒額。本次工作繼續。")=="Previous usage pending review. Project budget alert reached. Work continues.","composed quota alert");
            Check(Loc.Notice("Codex 最近回報額度用盡，仍會送出本輪工作。").Contains("quota"),"quota warning with provider");
            Check(Loc.Assignment("執行者　使用者自訂任務\n主管指導　保留原文")=="Executor · 使用者自訂任務\nGuidance · 保留原文","assignment localizes known labels and preserves user text");
            Check(Loc.Notice("討論停在第 2 輪 · 執行者。").EndsWith("Round 2 · Executor."),"localized failure with context");
            Check(Loc.NextAction("請核對Codex 的上次回覆。")=="Review the last reply from Codex.","next action");
            Check(Loc.MemorySource("DeepSeek · 第 3 輪 · 執行者")=="DeepSeek · Round 3 · Executor","translated memory attribution");
            Check(Loc.NextAction("待接續　第 3 輪 · 執行者")=="Ready to resume · Round 3 · Executor","memory task progress");
            var comparison=Loc.Notice("帳戶下降 1.00 · 經手費用估算 1.10 · 未歸因差額 -0.10（有待核對請求）");
            Check(comparison.EndsWith("Unattributed -0.10 (requests pending)"),"account reconciliation preserves recorded amounts");
            var journal=new WorkJournal();
            journal.Samples.Add(new ModelObservation{Service="Codex",Kind="程式",Ok=true,Model="sample"});
            string scores=journal.Scores(new[]{new RelayReceipt{Service="DeepSeek",Model="sample",Currency="CNY",Status="待核對"}});
            Check(scores.Contains("Development") && scores.Contains("Pending") && !scores.Any(c=>c>='一' && c<='鿿'),"model statistics and usage");
            using(var captain=new CrewScene(()=>0)){
                captain.Bind(StudioTeam(3),0,false,true);captain.BossDirected();
                Check(captain.Pose(-1)=="主管指導" && Loc.T(captain.Pose(-1))=="Guidance","English preserves the director's gesture");
            }
            sample.Display.Theme="light";sample.Display.Language="zh-TW";cache.Save(sample);
            Check(cache.Load().Display.Copy().Language=="zh-TW","language preference saved and copied");
            sample.Display.Language=null;
            sample.Manual[Services.Codex]=new ManualSnapshot{RecordedUtc=now,Rows=new List<QuotaRow>{QuotaRow.FromInput("Weekly","68.25","%",now.AddDays(3))}};
            sample.Manual[Services.Antigravity]=new ManualSnapshot{RecordedUtc=now,Rows=new List<QuotaRow>{QuotaRow.FromInput("Gemini","41.50","%",now.AddHours(2))}};
            cache.Save(sample);
            var balance=new TestTransport{Reply=()=>TestTransport.Response(200,"{\"is_available\":true,\"balance_infos\":[{\"currency\":\"CNY\",\"total_balance\":\"24.80\",\"granted_balance\":\"4.80\",\"topped_up_balance\":\"20.00\"}]}")};
            using(var icon=LoadIcon())
            using(var home=TestDashboard(cache,new MemoryVault{Secret=new Connection("demo","test")},new BalanceApi(balance),icon,
                SetupAt(Path.Combine(dir,"cli")),new MemoryVault{Secret=new Connection("demo","moon")},new TestTransport{ExpectedUrl=ChinaBalance,Reply=()=>TestTransport.Response(200,MoonshotGood)})){
                home.Show();Application.DoEvents();
                Until(()=>HasText(home,"24.80") && HasText(home,"49.59"),"local fixture balances");
                Check(HasText(home,"Quota overview") && HasText(home,"Workspace"),"dashboard language");
                SaveDialogShot(home,shots,"overview");
                var full=home.ClientSize;
                home.ClientSize=new Size(606,590);Application.DoEvents();
                SaveDialogShot(home,shots,"overview-small");home.ClientSize=full;
                InDialog<Preferences>(()=>((Button)home.Controls.Find("DashboardSettings",true).Single()).PerformClick(),sheet=>{
                    Check(sheet.Language==null && HasText(sheet,"English"),"settings opened");
                    SaveDialogShot(sheet,shots,"settings");
                    ((SegmentedBar)sheet.Controls.Find("Language",true).Single()).SelectedIndex=1;
                    Check(sheet.Language=="zh-TW","traditional Chinese choice");sheet.DialogResult=DialogResult.Cancel;
                });
                Check(cache.Load().Display.Language==null,"cancel leaves language unchanged");home.Hide();
            }
            var p=FlowProject(dir);p.GroupWorkspace=true;p.Name="Launch brief";p.Files=new string[0];
            using(var hub=new RelayController(Path.Combine(dir,"state"),s=>new Connection("fixture","local"),()=>null,()=>null,s=>null,new CardApiFixture()))
            using(var desk=new GroupWorkspace(hub,null,allowMotion:false)){
                hub.Store.Put(p);hub.Store.Index.LastGroupProject=p.Id;
                var director=new CrewDirector(hub);var plan=CrewState.Defaults(true);plan.Goal=p.Name;
                director.Configure(p,plan);
                var state=hub.Cards.Read(p,false);
                state.Group=new GroupSettings{Roles=true,Seats=plan.Members.Select(m=>m.Seat()).ToArray(),Rounds=1,Solo=plan.Members[1].Seat()};
                string reply="# Friday launch brief\n\nThe product goes live on Friday. The team has confirmed the schedule and prepared the final checklist.\n\n## Before launch\n\n1. Confirm the release window with Engineering.\n2. Publish the guide and send the customer email.\n3. Review support coverage for the weekend.";
                state.Turns.Add(new CardTurn{Id="brief",Time=now.Ticks,Target=Services.Codex,State="已完成",Phase="第 1 輪 · 執行者",Message="Turn these notes into a one-page launch brief. Lead with the launch date.",Reply=reply});
                state.Crew.Reports.Add(new CrewReport{Seat=1,Turn="brief",Text="The brief is ready. I saved the checklist in the Word document.",Phase="第 1 輪 · 執行者",File="Launch brief.docx"});
                state.Crew.Status="已完成";state.Crew.Round=2;state.Crew.Detail="Launch brief saved.";
                hub.Cards.Save(state);
                hub.Documents.Create(p,Path.Combine(hub.Documents.WorkFolder(p,true),"Launch brief.docx"),reply,"brief");
                desk.Show();Application.DoEvents();
                var views=(SegmentedBar)desk.Controls.Find("WorkView",true).Single();
                var history=Descendants(desk).OfType<CardConversation>().Single();
                Check(history.Transcript.Contains("Friday launch brief") && HasText(desk,"Chat"),"transcript and localized navigation");
                var normal=desk.ClientSize;
                foreach(int width in new[]{510,640,778,905,1120,635,506}){
                    desk.ClientSize=new Size(width,Math.Max(480,width*2/3));Application.DoEvents();
                    var children=views.Parent.Controls.Cast<Control>().Where(c=>c.Visible).ToList();
                    Check(!children.Any(c=>children.Any(d=>d!=c && d.Bounds.IntersectsWith(c.Bounds))),"navigation reflow at "+width);
                    foreach(var strip in Descendants(desk).OfType<CommandStrip>().Where(c=>c.Visible))CommandCaptions(strip);
                }
                desk.ClientSize=new Size(630,690);Application.DoEvents();SaveDialogShot(desk,shots,"compact");
                desk.ClientSize=normal;Application.DoEvents();
                ((Button)desk.Controls.Find("DirectTeam",true).Single()).PerformClick();Application.DoEvents();
                Check(desk.Controls.Find("TeamSeat1",true).Single().Visible,"team sidebar");
                SaveDialogShot(desk,shots,"workspace");
                ((Button)desk.Controls.Find("TeamDone",true).Single()).PerformClick();
                views.SelectedIndex=1;Application.DoEvents();
                var scene=Descendants(desk).OfType<CrewScene>().First();
                Until(()=>scene.Ready,"studio rendered");SaveDialogShot(desk,shots,"studio");
                foreach(var size in new[]{new Size(520,398),new Size(755,510),new Size(1090,705)}){
                    desk.ClientSize=size;Application.DoEvents();
                    Until(()=>scene.Ready,"correct view after resizing");
                    var row=views.Parent.Controls.Cast<Control>().Where(c=>c.Visible).ToList();
                    Check(!row.Any(c=>row.Any(d=>d!=c && d.Bounds.IntersectsWith(c.Bounds))),"no compact navigation overlap at "+size);
                    foreach(var strip in Descendants(desk).OfType<CommandStrip>().Where(c=>c.Visible))CommandCaptions(strip);
                    if(size.Width==520){
                        Check(scene.Height>=desk.ClientSize.Height*.52,"usable compact studio at "+scene.Size);
                        SaveDialogShot(desk,shots,"studio-small");
                    }
                }
                desk.ClientSize=normal;Application.DoEvents();
                Shortcut(desk,Keys.F11);Application.DoEvents();
                Check(desk.FormBorderStyle==FormBorderStyle.None,"full screen");Shortcut(desk,Keys.Escape);
                Check(desk.FormBorderStyle==FormBorderStyle.Sizable,"restore window");
                views.SelectedIndex=2;Application.DoEvents();
                Check(desk.Controls.Find("LocalDocumentList",true).OfType<ListView>().First(x=>x.Visible).Items.Count==1,"saved file available");
                views.SelectedIndex=0;Application.DoEvents();
                Check(history.Transcript.Contains("Friday launch brief"),"navigation retains chat");
                desk.Close();
            }
            foreach(var v in new[]{new[]{0,1920},new[]{1,2560},new[]{2,1280},new[]{3,3840},new[]{4,2560}}){
                var size=CrewScene.Resolution(4096,2304,v[0],1.15,false);
                Check(size.Width==v[1] && size.Height==v[1]*9/16,"studio resolution cap");
            }
        }
    }
}
