using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private static void Shortcut(Form window,Keys keys)
        {
            var action=window.GetType().GetMethod("ProcessCmdKey",BindingFlags.NonPublic|BindingFlags.Instance);
            Check((bool)action.Invoke(window,new object[]{new Message(),keys}),"shortcut handled "+keys);
        }
        private static void SimpleDeskDesktop(string temp,string shots)
        {
            var dir=Directory.CreateDirectory(Path.Combine(temp,"simple-ui")).FullName;
            var cache=new RecordStore(Path.Combine(dir,"overview","records.json"));
            var sample=new Records{Display=DisplayOptions.Defaults(false)};var now=DateTime.UtcNow;
            sample.Display.Theme="light";
            sample.Manual[Services.Codex]=new ManualSnapshot{RecordedUtc=now,Rows=new List<QuotaRow>{QuotaRow.FromInput("每週","68.25","%",now.AddDays(3))}};
            sample.Manual[Services.Antigravity]=new ManualSnapshot{RecordedUtc=now,Rows=new List<QuotaRow>{QuotaRow.FromInput("Gemini","41.50","%",now.AddHours(2))}};
            cache.Save(sample);
            var balance=new TestTransport{Reply=()=>TestTransport.Response(200,"{\"is_available\":true,\"balance_infos\":[{\"currency\":\"CNY\",\"total_balance\":\"24.80\",\"granted_balance\":\"4.80\",\"topped_up_balance\":\"20.00\"}]}")};
            using(var icon=LoadIcon())
            using(var home=TestDashboard(cache,new MemoryVault{Secret=new Connection("demo","test")},new BalanceApi(balance),icon,
                SetupAt(Path.Combine(dir,"cli")),new MemoryVault{Secret=new Connection("demo","moon")},new TestTransport{ExpectedUrl=ChinaBalance,Reply=()=>TestTransport.Response(200,MoonshotGood)})){
                home.Show();Application.DoEvents();
                var cards=Descendants(home).OfType<ServiceCard>().ToArray();
                var quota=cards.Single(c=>c.Name==Services.Codex);var target=cards.Single(c=>c.Name==Services.DeepSeek);
                Check(!cards.Any(c=>Descendants(c).OfType<Button>().Any(b=>b.Visible)),"overview keeps tools in context menus");
                Until(()=>HasText(target,"24.80"),"fixture balance rendered");
                SaveDialogShot(home,shots,"QuotaDesk-3.1.1-overview");
                var ring=quota.Dials.First().Ring;
                InDialog<Form>(()=>{
                    var click=new MouseEventArgs(MouseButtons.Left,1,ring.Width/2,ring.Height/2,0);
                    ActorInput(ring,"OnMouseDown",click);ActorInput(ring,"OnMouseUp",click);
                },sheet=>{
                    Check(sheet.Name=="QuotaDetails" && HasText(sheet,"68.25%"),"ring shows actual local quota");
                    sheet.Close();
                });
                InDialog<CommandCenter>(()=>Shortcut(home,Keys.Control|Keys.K),picker=>{
                    var q=picker.Controls.Find("CommandQuery",true).Single();
                    var list=(ListBox)picker.Controls.Find("CommandResults",true).Single();
                    q.Text="核對";Check(list.Items.Count==1 && list.Items[0].ToString().Contains("用量"),"find pending usage from dashboard");
                    q.Text="字體";Check(list.Items.Count==1,"find personalization from dashboard");Shortcut(picker,Keys.Escape);
                });
                InDialog<LocalLocations>(()=>InDialog<CommandCenter>(()=>Shortcut(home,Keys.Control|Keys.K),picker=>{
                    picker.Controls.Find("CommandQuery",true).Single().Text="儲存位置";
                    Shortcut(picker,Keys.Enter);
                }),sheet=>{
                    var types=(ListBox)sheet.Controls.Find("PlaceList",true).Single();
                    types.SelectedIndex=1;
                    Check(sheet.Controls.Find("FullLocation",true).Single().Text==cache.FilePath,"shows the actual settings file in this profile");
                    sheet.Close();
                });
                var title=quota.Controls.Find("CardTitle",true).Single();var destination=title.PointToClient(target.PointToScreen(new Point(50,20)));
                foreach(string method in new[]{"OnMouseDown","OnMouseMove","OnMouseUp"}){
                    Point point=method=="OnMouseDown"?new Point(10,10):destination;
                    typeof(Control).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(title,
                        new object[]{new MouseEventArgs(MouseButtons.Left,1,point.X,point.Y,0)});
                }
                var order=cache.Load().Display.Order;
                Check(order.IndexOf(Services.Codex)>order.IndexOf(Services.DeepSeek),"drag title persists card order");
                home.Hide();
            }
            var p=FlowProject(dir);p.GroupWorkspace=true;p.Name="研究計畫";p.Files=new string[0];
            var api=new CardApiFixture();string cli=ExampleCli(dir,p.Root,"card");
            using(var hub=new RelayController(Path.Combine(dir,"state"),s=>new Connection("fixture","local"),()=>cli,()=>null,s=>null,api,null,null,()=>cli))
            using(var desk=new GroupWorkspace(hub,null,allowMotion:false)){
                hub.Store.Put(p);hub.Store.Index.LastGroupProject=p.Id;
                var record=hub.Cards.Read(p,false);
                var goal="比較兩種研究方法，撰寫一份包含優缺點與建議的 Word 報告。";
                Check(TeamAdvisor.Kind(goal)=="學術研究" && TeamAdvisor.Kind("Fix bug in parser")=="軟件開發" &&
                    TeamAdvisor.Kind("整理成 Word 文件")=="文件製作" && TeamAdvisor.Kind("正反方辯論")=="深度辯論","local classification");
                Check(WorkspaceDocuments.Requested(goal) && !WorkspaceDocuments.Requested("請勿撰寫 Word 報告") && !WorkspaceDocuments.Requested("如何撰寫 Word 報告"),"distinguish explicit writing and questions");
                var plan=TeamAdvisor.Draft(p,record,goal,true,false);plan.Validate();
                Check(!TeamAdvisor.Draft(p,record,"討論如何減少浪費",true,false).Members.Any(m=>m.Writes),"a discussion by itself never suggests write permissions");
                for(int n=0;n<3;n++)record.Journal.Samples.Add(new ModelObservation{Ok=true,Service=Services.Codex,Model="fixture-model",Kind=WorkJournal.Kind(goal)});
                Check(TeamAdvisor.Draft(p,record,goal,false,false).Members.Single(m=>m.Writes).Model=="fixture-model","recommend a model from the current project's comparable results");
                Check(plan.Members.Length==3 && plan.Members.Count(m=>m.Writes)==1 && plan.Members.Last().Reviewer && !plan.Continuous,"suggest one bounded author and reviewer workflow");
                record.Journal.Privacy=WorkJournal.Strict;
                var strict=TeamAdvisor.Draft(p,record,"修復程式並做測試",false,true);
                Check(strict.Members.All(m=>m.Service==Services.Codex && !m.Writes),"offline, strict and text-only constraints");
                record.Crew=plan;plan.Members[0].Locked=true;
                Reject(()=>TeamAdvisor.Draft(p,record,goal,false,false),"strict mode refuses a conflicting lock");
                desk.Show();Application.DoEvents();
                var provider=(ComboBox)desk.Controls.Find("SoloProvider",true).Single();
                var entry=desk.Controls.Find("GroupInput",true).Single();
                var send=(Button)desk.Controls.Find("GroupStart",true).Single();
                Check(provider.Items.Contains("智慧推薦") && provider.Items.Contains("自訂團隊…") && RoleCatalog.Presets.Keys.All(k=>provider.Items.Contains(k)),"all single and group choices in one menu");
                var normal=desk.ClientSize;
                desk.ClientSize=new Size(480,380);Application.DoEvents();
                CommandCaptions((CommandStrip)desk.Controls.Find("WorkspaceCommands",true).Single());
                CommandCaptions((CommandStrip)desk.Controls.Find("WorkspaceTools",true).Single());
                desk.ClientSize=normal;Application.DoEvents();
                Check(desk.Bounds.Width<=Screen.FromControl(desk).WorkingArea.Width && desk.Bounds.Height<=Screen.FromControl(desk).WorkingArea.Height,"window fits the display work area");
                InDialog<LocalLocations>(()=>((Button)desk.Controls.Find("StorageShortcut",true).Single()).PerformClick(),sheet=>{
                    var types=(ListBox)sheet.Controls.Find("PlaceList",true).Single();
                    var path=sheet.Controls.Find("FullLocation",true).Single();
                    Check(path.Text==hub.Documents.WorkFolder(p,false),"displays a dedicated location before the first save");
                    types.SelectedIndex=2;
                    Check(path.Text==Path.Combine(hub.Store.JobDir(p.Job),TaskCardRecords.Record),"memory and working files have separate destinations");
                    sheet.ClientSize=new Size(545,370);Application.DoEvents();
                    CommandCaptions((CommandStrip)sheet.Controls.Find("LocationActions",true).Single());
                    sheet.Close();
                });
                entry.Text=goal;Application.DoEvents();
                var smart=desk.Controls.Find("SmartTeam",true).Single();
                Check(smart.Visible && smart.Height<smart.Parent.Height/3 && !smart.Parent.Controls.OfType<Label>().Any(l=>l.Bounds.IntersectsWith(smart.Bounds)),"welcome button stays below text");
                SaveDialogShot(desk,shots,"QuotaDesk-3.1.1-conversation");
                InDialog<Form>(()=>provider.SelectedItem="智慧推薦",panel=>{
                    Check(panel.Name=="SmartProposal" && HasText(panel,".docx") && HasText(panel,"驗核者") && HasText(panel,"唯讀") && HasText(panel,"可寫入"),"written permissions on proposal");
                    SaveDialogShot(panel,shots,"QuotaDesk-3.1.1-proposal");
                    ((Button)panel.Controls.Find("CancelPlan",true).Single()).PerformClick();
                });
                Check(entry.Text==goal && send.Text=="查看建議" && !hub.Busy(p.Id) && !api.Packets.Any(),"no dispatch or draft loss on cancellation");
                InDialog<CommandCenter>(()=>Shortcut(desk,Keys.Control|Keys.K),picker=>{
                    var q=picker.Controls.Find("CommandQuery",true).Single();
                    var list=(ListBox)picker.Controls.Find("CommandResults",true).Single();
                    q.Text="角色";Check(list.Items.Count>0,"command aliases match role editing");
                    q.Text="記憶";SaveDialogShot(picker,shots,"QuotaDesk-3.1.1-search");
                    Shortcut(picker,Keys.Escape);
                });
                InDialog<MemoryForm>(()=>desk.RunSetting("WorkspaceMemory"),memory=>{
                    var mode=(ComboBox)memory.Controls.Find("MemoryMode",true).Single();
                    InDialog<PrivateDiscussion>(()=>mode.SelectedIndex=2,privateChat=>privateChat.Close());
                    Check(mode.SelectedIndex==0 && !hub.Cards.Read(p,false).Journal.Share,"one-off window leaves next message isolated from project memory");
                    memory.Close();
                });
                InDialog<DiscussionConfirmDialog>(()=>InDialog<Form>(()=>send.PerformClick(),panel=>{
                    ((Button)panel.Controls.Find("AdoptPlan",true).Single()).PerformClick();
                }),confirm=>confirm.DialogResult=DialogResult.Cancel);
                Check(!api.Packets.Any() && !hub.Busy(p.Id) && hub.Cards.Read(p,false).Crew.Goal==goal,"saving a team previews the sharing packet without sending");
                Shortcut(desk,Keys.F6);Application.DoEvents();
                Check(desk.Controls.Find("SceneTools",true).Single().Visible,"hover controls have a keyboard alternative");
                desk.Navigate(WorkspaceView.Conversation);
                var a=hub.Store.Get(p.Id);var folder=Directory.CreateDirectory(Path.Combine(dir,"專案","研究成果")).FullName;
                hub.Documents.SetFolder(a,folder);
                var document=hub.Documents.Create(a,Path.Combine(folder,"研究報告.docx"),"兩種方法的結果與比較。","file-test");
                desk.Navigate(WorkspaceView.Files);Application.DoEvents();
                Check(desk.Controls.Find("SelectedFilePath",true).First(item=>item.Visible).Text==document,"the complete filename is displayed for the selected item");
                InDialog<LocalLocations>(()=>((Button)desk.Controls.Find("StorageShortcut",true).Single()).PerformClick(),sheet=>{
                    var types=(ListBox)sheet.Controls.Find("PlaceList",true).Single();var path=sheet.Controls.Find("FullLocation",true).Single();
                    Check(path.Text==folder,"custom save location");
                    types.SelectedIndex=1;Check(path.Text!=folder && path.Text==hub.Documents.WorkFolder(p,false),"save location can differ from the CLI folder");
                    types.SelectedIndex=0;SaveDialogShot(sheet,shots,"QuotaDesk-3.1.1-locations");sheet.Close();
                });
                desk.ClientSize=new Size(490,443);Application.DoEvents();
                CommandCaptions((CommandStrip)desk.Controls.Find("DocumentCommands",true).First(item=>item.Visible));
                var selectedPath=desk.Controls.Find("SelectedFilePath",true).First(item=>item.Visible);
                Check(selectedPath.Height>=Ui.Small.Height && selectedPath.Text==document,"the selected path remains available in a narrow document library");
                desk.Close();
            }
        }
    }
}
