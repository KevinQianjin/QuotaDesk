using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private static void GroupRules(string temp)
        {
            TurnRecovery(temp);LocalWorkRules(temp);
            string folder=Directory.CreateDirectory(Path.Combine(temp,"collaboration-fixtures")).FullName;
            var p=FlowProject(folder);string exe=ExampleCli(folder,p.Root,"card");
            string fixture=Path.GetDirectoryName(exe);File.WriteAllText(Path.Combine(fixture,"card-reply"),"第一版草稿與審閱意見。");
            var http=new CardApiFixture{Answer="依審閱意見完成的成稿。"};
            using(var hub=new RelayController(Path.Combine(folder,"state"),s=>new Connection("fixture","work"),()=>exe,()=>null,s=>null,http,null,null,()=>exe))
            {
                hub.Store.Put(p);var owner=hub.Cards.Read(p).Owner;
                var seats=new[]{new DiscussionSeat{Service=Services.Codex,Model="sample-pro",Effort="high"},
                    new DiscussionSeat{Service=Services.Antigravity,Model="gemini-sample-low",Effort="low"}};
                var chair=new DiscussionSeat{Service=Services.DeepSeek,Model="deepseek-v4-pro",Effort="max"};
                Check(hub.ListCardModels(Services.Codex,p,CancellationToken.None).Last().Efforts.SequenceEqual(new[]{"high"}) &&
                    hub.ListCardModels(Services.Antigravity,p,CancellationToken.None).First().Efforts.SequenceEqual(new[]{"low","high"}),"reasoning choices come from each installed CLI catalogue");
                Reject(()=>CardModels.CheckEffort(Services.DeepSeek,"custom","max"),"unknown API models inherit their own configuration");
                Reject(()=>CardModels.CheckEffort(Services.Antigravity,"gemini-sample-low","high"),"conflicting Antigravity slug and effort are rejected");
                var plan=hub.PreviewDiscussion(p.Id,"共同撰寫使用指南",seats,1,false,chair,null,null,true,true);
                Check(plan.Heading(0).Contains("撰寫") && plan.Heading(1).Contains("審閱") && plan.Heading(2)=="最終成稿" && !plan.Body.Contains("18 件"),"shared writing has author, review and final roles without project files by default");
                plan.Summarizer.Effort="low";
                Reject(()=>hub.RunDiscussion(plan).GetAwaiter().GetResult(),"an effort change invalidates group approval before dispatch");
                plan.Summarizer.Effort="max";hub.RunDiscussion(plan).GetAwaiter().GetResult();
                var record=hub.Cards.Read(p);var last=record.Turns.Last();var wire=http.Requests.Single();
                Check(File.ReadAllLines(Path.Combine(fixture,"codex-efforts")).Single()=="high" &&
                    File.ReadAllLines(Path.Combine(fixture,"agy-efforts")).Single()=="low" && RelayJson.Str(wire,"reasoning_effort")=="max" &&
                    RelayJson.Str(RelayJson.Get(wire,"thinking"),"type")=="enabled","all three adapters dispatch the reviewed strength on their official wire format");
                Check(record.Owner==owner && last.Artifact && last.GroupFinal && last.Reply==http.Answer && record.Group.Summary.Effort=="max","text artifact persists with team and owner");
                var follow=hub.PreviewDiscussion(p.Id,"再加一個例子",seats,1,false,chair,null,null,true,true);
                Check(follow.Body.Contains(http.Answer) && follow.Body.Contains("第一版草稿") && !follow.Body.Contains("18 件"),"follow-up includes the last conversation and its result without adding source files");
                var card=hub.PreviewCard(p.Id,new CardRequest{Target=Services.DeepSeek,Model="deepseek-v4-pro",Effort="off",Message="請說明"});
                hub.SendCard(card).GetAwaiter().GetResult();wire=http.Requests.Last();
                Check(RelayJson.Str(RelayJson.Get(wire,"thinking"),"type")=="disabled" && !RelayJson.Map(wire).ContainsKey("reasoning_effort"),"turning thinking off sends no override level");
                string original=File.ReadAllText(RelayFiles.At(p.Root,p.Files[0]));
                http.Answer=EditText(p.Files[0],"18 件","21 件");
                var filePlan=hub.PreviewDiscussion(p.Id,"共同修訂",seats,1,true,chair,null,null,true,true);
                Check(filePlan.FileDraft && filePlan.Instruction(2).Contains("JSON") && filePlan.Body.Contains("18 件"),"file revision requires sharing the actual scoped packet");
                hub.RunDiscussion(filePlan).GetAwaiter().GetResult();last=hub.Cards.Read(p).Turns.Last();
                Check(last.Revision!=null && last.State=="已完成" && File.ReadAllText(RelayFiles.At(p.Root,p.Files[0]))==original &&
                    TaskCardDrafts.Versions(p,hub.Store).Count==1,"group file production stages a version and preserves originals until apply");
                string longReply=new string('字',60000)+"全文結尾";
                record=hub.Cards.Read(p);record.Turns.Add(new CardTurn{Id=Guid.NewGuid().ToString("N"),Target=Services.DeepSeek,Time=DateTime.UtcNow.Ticks,Reply=longReply});
                hub.Cards.Save(record);
                var stored=hub.Cards.Read(p,false).Turns.Last();
                Check(stored.Reply.Length<longReply.Length && hub.Cards.Read(p).Turns.Last().Reply==longReply &&
                    hub.DataFiles.Plan(DataScope.Project,p.Id).Selected.Any(f=>f.Path.EndsWith(".answer")),"large answer survives reopening and belongs to program data cleanup");
            }
        }
        private static void InWorkspaceSheet(GroupWorkspace form,Action open,Action<DiscussionConfirmDialog> inspect)
        {
            open();DiscussionConfirmDialog sheet=null;
            Until(()=>{sheet=form.Controls.OfType<DiscussionConfirmDialog>().FirstOrDefault(s=>s.Visible);return sheet!=null;},"inline transfer opens in the workbench");
            Check(!sheet.TopLevel,"transfer preview is inline");inspect(sheet);Application.DoEvents();
        }
        private static void GroupDesktop(string temp,string shots)
        {
            RecoveryScreen(temp,shots);
            LocalDocumentDesktop(temp,shots);
            string folder=Directory.CreateDirectory(Path.Combine(temp,"group-ui")).FullName;
            var store=new RecordStore(Path.Combine(folder,"dashboard","records.json"));var sample=new Records{Display=DisplayOptions.Defaults(false)};
            sample.Display.Theme="light";var at=DateTime.UtcNow;
            sample.Manual[Services.Codex]=new ManualSnapshot{RecordedUtc=at,Rows=new List<QuotaRow>{QuotaRow.FromInput("每週","68.25","%",at.AddDays(3))}};
            sample.Manual[Services.Antigravity]=new ManualSnapshot{RecordedUtc=at,Rows=new List<QuotaRow>{QuotaRow.FromInput("Gemini","41.50","%",at.AddHours(2))}};store.Save(sample);
            var balance=new TestTransport{Reply=()=>TestTransport.Response(200,"{\"is_available\":true,\"balance_infos\":[{\"currency\":\"CNY\",\"total_balance\":\"24.80\",\"granted_balance\":\"4.80\",\"topped_up_balance\":\"20.00\"}]}")};
            using(var display=new DisplayForm(sample.Display))
            {
                display.Show();Application.DoEvents();var glass=(CheckBox)display.Controls.Find("GlassAppearance",true).Single();
                Check(glass.Checked && sample.Display.GlassEnabled,"old preferences enable the glass appearance");glass.Checked=false;Btn(display,"套用").PerformClick();
                Check(display.Selection!=null && !display.Selection.Copy().GlassEnabled,"appearance switch saves and copies an explicit solid preference");
                GlassMaterial.Configure(false);Check(!GlassMaterial.Enabled,"solid paint path overrides the system preference");GlassMaterial.Configure(true);
            }
            using(var icon=LoadIcon())
            using(var dashboard=TestDashboard(store,new MemoryVault{Secret=new Connection("demo","test")},new BalanceApi(balance),icon,SetupAt(Path.Combine(folder,"cli")),
                new MemoryVault{Secret=new Connection("demo","moon")},new TestTransport{ExpectedUrl=ChinaBalance,Reply=()=>TestTransport.Response(200,MoonshotGood)}))
            {
                dashboard.Show();Application.DoEvents();
                var group=(Button)dashboard.Controls.Find("OpenStudio",true).Single();
                Check(group.Visible && group.Text=="進入工作台" && !Application.OpenForms.OfType<GroupWorkspace>().Any(),"quota overview has one workbench entry");
                SaveDialogShot(dashboard,shots,"QuotaDesk-2.26.0-overview");
                group.PerformClick();Application.DoEvents();var window=Application.OpenForms.OfType<GroupWorkspace>().Single();
                ((RadioButton)window.Controls.Find("GroupPages3",true).Single()).Checked=true;Application.DoEvents();
                var room=Descendants(window).OfType<CrewRoom>().Single();
                Check(!room.TopLevel && room.Visible,"scene is part of the current workbench");
                window.ShowHandoff();Application.DoEvents();var intake=Descendants(window).OfType<RelayWorkbench>().Single();
                Check(intake.Visible && !intake.TopLevel && !room.Visible,"handoff opens in the same window");
                ((RadioButton)window.Controls.Find("GroupPages0",true).Single()).Checked=true;
                Check(window.Controls.Find("GroupInput",true).Single().Visible && !intake.Visible,"return to workspace in place");
                window.Close();
                dashboard.Hide();
            }
            var p=FlowProject(folder);string exe=ExampleCli(folder,p.Root,"card");
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(exe),"card-reply"),"## 結論\n先安排 **三位使用者** 試用。\n\n## 依據\n先收集操作紀錄，可找出最費時的步驟。\n\n## 下一步\n* 建立三項驗收任務\n* 記錄每項的完成時間");
            var http=new CardApiFixture();
            using(var hub=new RelayController(Path.Combine(folder,"work"),s=>new Connection("fixture","solo"),()=>exe,()=>null,s=>null,http,null,null,()=>exe))
            {
                using(var group=new GroupWorkspace(hub,null))
                {
                    group.Show();Application.DoEvents();var input=(TextBox)group.Controls.Find("GroupInput",true)[0];
                    var send=(Button)group.Controls.Find("GroupStart",true)[0];var mode=(ComboBox)group.Controls.Find("GroupPurpose",true)[0];
                    var normal=group.ClientSize;group.ClientSize=new System.Drawing.Size(480,380);Application.DoEvents();
                    var participant=group.Controls.Find("GroupConfigure",true)[0];var task=group.Controls.Find("GroupInput",true)[0];
                    Check(participant.Visible && task.PointToScreen(System.Drawing.Point.Empty).Y<send.PointToScreen(System.Drawing.Point.Empty).Y && group.RectangleToScreen(group.ClientRectangle).Contains(send.RectangleToScreen(send.ClientRectangle)),"compact group layout keeps the prompt and primary action on screen");
                    group.ClientSize=normal;Application.DoEvents();
                    Check(hub.Store.Projects().Count==0 && !send.Enabled,"an empty workspace is immediately usable and creates no project until used");
                    input.Text="為新版額度面板寫一份試用計畫";mode.SelectedIndex=1;
                    Check(send.Text=="送出" && http.Requests.Count==0,"first team is ready to send directly");
                    SaveDialogShot(group,shots,"QuotaDesk-2.26.0-welcome");send.PerformClick();
                    Until(()=>hub.Store.Projects().Count==1 && !hub.Busy(hub.Store.Projects()[0].Id) && ((ComboBox)group.Controls.Find("GroupVersions",true)[0]).Items.Count==1,"fresh standalone workspace completes a version");
                    var proj=hub.Store.Projects().Single();
                    var pages=(SegmentedBar)group.Controls.Find("GroupPages",true).Single();pages.SelectedIndex=1;Application.DoEvents();
                    var article=(RichTextBox)group.Controls.Find("GroupOutput",true).Single();
                    Check(article.Text.Contains("三位使用者") && !article.Text.Contains("**") && !article.Text.Contains("##") && hub.Cards.Read(proj).Turns.Last().Reply.Contains("**"),"published version renders Markdown and retains its original for handoffs");
                    SaveDialogShot(group,shots,"QuotaDesk-2.26.0-reading");pages.SelectedIndex=0;
                    var explain=(Button)group.Controls.Find("ExplainReply",true).Last();explain.PerformClick();
                    Check(input.Text.Contains("詳細說明") && hub.Cards.Read(proj).Turns.Count==3,"detail action only prepares an editable follow-up");
                    SaveDialogShot(group,shots,"QuotaDesk-2.26.0-workspace");
                    var preview=(Button)group.Controls.Find("GroupPreview",true)[0];
                    InWorkspaceSheet(group,preview.PerformClick,d=>{
                        Check(d.Controls.Find("DiscussionPacket",true)[0].Text.Contains("上次工作") && d.Controls.Find("DiscussionPacket",true)[0].Text.Contains("引用的回覆"),"follow-up clearly previews selected answer and previous work");
                        d.Close();
                    });
                    ((RadioButton)group.Controls.Find("GroupMode0",true)[0]).Checked=true;
                    ((ComboBox)group.Controls.Find("SoloProvider",true)[0]).SelectedItem=Services.DeepSeek;
                    Check(send.Text=="確認交接…","switch from team to single model requests a transfer");
                    InWorkspaceSheet(group,send.PerformClick,d=>{
                        Check(d.Text=="確認模型交接" && d.Controls.Find("DiscussionSchedule",true)[0].Text.Contains("上一輪") && http.Requests.Count==0,"transfer preview identifies both recipients without dispatch");
                        SaveDialogShot(d,shots,"QuotaDesk-2.26.0-switch");
                        ((Button)d.Controls.Find("DiscussionBack",true)[0]).PerformClick();
                    });
                    Check(http.Requests.Count==0 && hub.Cards.Read(proj).Turns.Count==3 && input.Text.Contains("詳細說明"),"cancel preserves composer and old owner");
                    mode.SelectedIndex=0;
                    InWorkspaceSheet(group,send.PerformClick,d=>((Button)d.Controls.Find("DiscussionStart",true)[0]).PerformClick());
                    Until(()=>!hub.Busy(proj.Id) && hub.Cards.Read(proj).Turns.Count==4 && send.Text=="付費送出","approved switch finishes one single-model call");
                    input.Text="請接著列出完成條件。";send.PerformClick();
                    Until(()=>http.Requests.Count==2 && !hub.Busy(proj.Id) && hub.Cards.Read(proj).Turns.Count==5,"same single model continues directly without a handoff dialog");
                    Check(http.Packets.Last().Contains("上次工作") && hub.Cards.Read(proj).Turns.Last().Solo,"solo and group stay in the same work history");
                    var current=new DiscussionSeat{Service=Services.DeepSeek,Model="deepseek-flash",Effort="low"};
                    var same=hub.PreviewDiscussion(proj.Id,"延伸這個任務",new[]{current},1,false,null,null,null,true,false,null,true);
                    Check(!same.Switching && same.Calls==1 && same.PaidCalls==1,"changing only reasoning or selecting the effective default model does not create a handoff");
                    current.Model="deepseek-v4-pro";
                    var changed=hub.PreviewDiscussion(proj.Id,"改用另一型號",new[]{current},1,false,null,null,null,true,false,null,true);
                    Check(changed.Switching && changed.Route.Contains("deepseek-v4-pro") && changed.PreviousRoute.Contains("deepseek-flash"),"a different concrete model at the same provider requires a reviewed transfer");
                    Reject(()=>hub.RunWorkspace(changed,false).GetAwaiter().GetResult(),"unconfirmed recipient switch makes no call");
                    Check(http.Requests.Count==2,"refused switch leaves the ledger and calls unchanged");
                    input.Text="請詳細說明第二項。";SaveDialogShot(group,shots,"QuotaDesk-2.26.0-solo");
                    bool previousDark=Ui.Dark;Ui.UseTheme("dark");group.RefreshAppearance(!previousDark);Application.DoEvents();
                    try{SaveDialogShot(group,shots,"QuotaDesk-2.26.0-workspace-dark");}
                    finally{Ui.UseTheme(previousDark?"dark":"light");group.RefreshAppearance(!previousDark);}
                    group.Close();
                }
                using(var reopened=new GroupWorkspace(hub,null))
                {
                    reopened.Show();Application.DoEvents();
                    Check(((ComboBox)reopened.Controls.Find("GroupProjects",true)[0]).SelectedItem is RelayProject &&
                        ((RadioButton)reopened.Controls.Find("GroupMode0",true)[0]).Checked && ((ComboBox)reopened.Controls.Find("GroupVersions",true)[0]).Items.Count==1 && reopened.Controls.Find("GroupInput",true)[0].Text.Contains("詳細說明"),"reopening restores chosen job, result and unsubmitted text");
                }
            }
        }
    }
}
