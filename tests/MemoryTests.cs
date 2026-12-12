using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private static void MemoryRules(string temp)
        {
            var dir=Directory.CreateDirectory(Path.Combine(temp,"privacy")).FullName;var p=FlowProject(dir);p.Thread=ExampleThread;
            var api=new CardApiFixture();string exe=ExampleCli(dir,p.Root,"card"),fixture=Path.GetDirectoryName(exe);
            File.WriteAllText(Path.Combine(fixture,"card-reply"),"實際回覆。");
            using(var hub=new RelayController(Path.Combine(dir,"state"),s=>new Connection("fixture","local"),()=>exe,()=>null,s=>null,api,null,null,()=>exe)){
                hub.Store.Put(p);var record=hub.Cards.Read(p,false);
                var path=Path.Combine(hub.Store.JobDir(p.Job),TaskCardRecords.Record);
                var now=DateTime.UtcNow;
                record.Journal.Decisions="測試專案決策";record.Journal.Notes.Add("legacy");
                record.Turns.Add(new CardTurn{Id="abc",Time=now.AddDays(-8).Ticks,Target=Services.DeepSeek,State="已完成",Reply="不屬於今次的機密回覆",Message="舊訊息"});
                RelayJson.Save(path,record);
                Check(hub.Cards.Read(p,false).Journal.Decisions=="測試專案決策","read old plaintext before migration");
                hub.Cards.Save(record);
                var saved=Encoding.UTF8.GetString(File.ReadAllBytes(path));
                Check(saved.StartsWith("SQLite format 3") && !saved.Contains("測試專案決策") && !saved.Contains("機密回覆"),"SQLite card and journal are protected");
                record=new RelayStore(hub.Store.Home).Cards.Read(p,false);
                Check(record.Journal.Decisions=="測試專案決策" && record.Turns.Single().Id=="abc","reopen migrated project and journal");
                var mem=record.Journal;
                Check(!mem.UsePersonal && !mem.Share && mem.Privacy==WorkJournal.Prefer,"default local-first memory");
                mem.Recent=false;mem.Share=true;
                mem.AddItem(new MemoryItem{Kind="決議",Text="請保留來源"});
                mem.AddItem(new MemoryItem{Kind="私人",Text="不可傳送項目",Private=true});
                mem.AddItem(new MemoryItem{Kind="角色",Text="只給主筆",Slot="author"});
                PersonalBook.Change(hub.Store,b=>b.Items.Add(new MemoryItem{Kind="偏好",Text="繁體字優先"}));
                hub.Cards.Save(record);
                var seats=new[]{new DiscussionSeat{Service=Services.DeepSeek}};
                Func<string,DiscussionPlan> plan=slot=>hub.PreviewDiscussion(p.Id,"摘要",seats,1,false,null,null,null,true,false,null,true,null,false,null,false,null,slot);
                string body=plan(null).Body;
                Check(body.Contains("測試專案決策") && body.Contains("請保留來源") && !body.Contains("只給主筆") && !body.Contains("機密回覆") && !body.Contains("不可傳送") && !body.Contains("繁體字"),"scope gates recent and personal and slot");
                Check(plan("author").Body.Contains("只給主筆") && !plan("reviewer").Body.Contains("只給主筆"),"roles use stable slots");
                var before=plan(null);
                mem.UsePersonal=true;hub.Cards.Save(record);
                Check(plan(null).Body.Contains("繁體字優先"),"personal reuse enabled per project");
                Reject(()=>hub.RunDiscussion(before).GetAwaiter().GetResult(),"changing permissions invalidates prior preview");
                mem.Share=false;mem.UsePersonal=false;mem.Privacy=WorkJournal.Strict;
                hub.Cards.Save(record);
                Reject(()=>hub.PreviewDiscussion(p.Id,"test",new[]{new DiscussionSeat{Service=Services.Antigravity}},1,false,null,null,null,true,false,null,true),"strict never invokes Antigravity");
                Reject(()=>hub.PreviewCard(p.Id,new CardRequest{Message="hi",Target=Services.Antigravity}),"strict handoff blocked");
                int old=record.Turns.Count;string received=hub.IsolatedText(p,Services.DeepSeek,"獨立問題",false,CancellationToken.None).GetAwaiter().GetResult();
                Check(received==api.Answer && api.Packets.Single()=="獨立問題" && hub.Cards.Read(p,false).Turns.Count==old,"isolated API request has no history or saved response");
                Check(!Directory.GetFiles(hub.Store.JobDir(p.Job)).Any(file=>Encoding.UTF8.GetString(File.ReadAllBytes(file)).Contains("獨立問題")),"no isolated raw text on disk");
                int refresh=0;hub.TemporaryCodexFinished+=()=>refresh++;
                File.WriteAllText(Path.Combine(fixture,"no-ephemeral"),"1");
                Reject(()=>hub.IsolatedText(p,Services.Codex,"請勿送出",false,CancellationToken.None).GetAwaiter().GetResult(),"unconfirmed ephemeral mode fails before prompt");
                Check(!File.ReadAllText(Path.Combine(fixture,"codex-models")).Contains("turn/start"),"missing support sends no prompt");
                File.Delete(Path.Combine(fixture,"no-ephemeral"));
                Check(hub.IsolatedText(p,Services.Codex,"獨立問題",false,CancellationToken.None).GetAwaiter().GetResult()=="實際回覆。" && refresh>0,"isolated Codex call refreshes quota");
                var single=hub.PreviewDiscussion(p.Id,"工作模型",new[]{new DiscussionSeat{Service=Services.Codex}},1,false,null,null,null,true,false,null,true);
                hub.RunDiscussion(single).GetAwaiter().GetResult();
                Check(hub.Cards.Read(p,false).Turns.Last().CodexThreadId==null && !File.ReadAllText(Path.Combine(fixture,"codex-models")).Contains("thread/resume"),"ephemeral thread is not bound or reconciled");
                var previous=hub.Cards.Read(p,false);previous.Journal.Days=7;hub.Cards.Save(previous);
                Check(previous.Turns.All(t=>t.Id!="abc"),"retention trims old conversations");
                previous.Journal.DiscardOnExit=true;hub.Cards.Save(previous);
                Check(!new RelayStore(hub.Store.Home).Cards.Read(p,false).Turns.Any(),"restart can discard finished replies");
                var isolated=hub.Cards.Read(p,false);
                isolated.Journal.ClearLearned();isolated.Journal.DiscardOnExit=false;isolated.Journal.Days=0;
                isolated.Journal.Share=true;isolated.Journal.Recent=false;isolated.Journal.Completions=9;
                isolated.Journal.Organizer=Services.DeepSeek;
                isolated.Journal.AddItem(new MemoryItem{Kind="專案",Text="公開進度"});
                isolated.Journal.AddItem(new MemoryItem{Kind="私人",Text="不發送給整理模型",Private=true});
                isolated.Journal.AddItem(new MemoryItem{Kind="作者",Text="特殊角色內容",Slot="writer"});
                hub.Cards.Save(isolated);
                int packetCount=api.Packets.Count;
                hub.AutoDigest(p,CancellationToken.None).GetAwaiter().GetResult();
                Check(api.Packets.Count==packetCount,"no paid digest before the tenth completion");
                hub.RunDiscussion(plan(null)).GetAwaiter().GetResult();
                hub.AutoDigest(p,CancellationToken.None).GetAwaiter().GetResult();
                Check(api.Packets.Count==packetCount+2 && api.Packets.Last().Contains("公開進度") &&
                    !api.Packets.Last().Contains("不發送給整理模型") && !api.Packets.Last().Contains("特殊角色內容"),"one paid digest per ten completions excludes private and role content");
                var after=hub.Cards.Read(p,false);
                Check(after.Journal.Entries.Any(m=>m.Kind=="AI 整理" && m.Private && m.Evidence.Contains("公開進度")),"automatic digest remains local and reviewable");
                after.Journal.Reset("全新任務");after.Journal.Share=true;after.Journal.Recent=true;
                after.Journal.Entries.First().Pinned=true;after.Journal.Entries.First().Time=after.Journal.Since-1;
                after.Journal.AddItem(new MemoryItem{Kind="專案",Text="本專案最新要求"});
                hub.Cards.Save(after);
                Check(!plan(null).Body.Contains("公開進度") && plan(null).Body.Contains("本專案最新要求"),"prior goal pinned notes not disclosed after reset");
                after.Journal.ClearLearned();after.Journal.Recent=true;after.Journal.Share=true;
                string original="大型回覆內容"+new string('甲',42000);
                var longAnswer=new CardTurn{Id="before",Time=DateTime.UtcNow.Ticks,Reply=original,Message="舊提問",Target=Services.DeepSeek,State="已完成"};
                after.Turns.Add(longAnswer);hub.Cards.Save(after);
                string longPath=Path.Combine(hub.Store.JobDir(p.Job),longAnswer.ReplyHash+".answer");
                Check(!Encoding.UTF8.GetString(File.ReadAllBytes(longPath)).Contains("大型回覆內容") && hub.Cards.Read(p).Turns.Last().Reply==original,"long replies protected and read back");
                Check(plan(null).Body.Contains("大型回覆內容"),"recent explicit setting includes full latest reply");
                var migrate=hub.Cards.Read(p,false);migrate.Turns.Last().SealedReply=false;
                File.WriteAllText(longPath,original,new UTF8Encoding(false));
                hub.Cards.Save(migrate);
                Check(!Encoding.UTF8.GetString(File.ReadAllBytes(longPath)).Contains("大型回覆內容") && hub.Cards.Read(p).Turns.Last().Reply==original,
                    "index-only save encrypts pre-upgrade external answer");

                after.Journal.HideSource(longAnswer.Id);after.Journal.Notes.Add("舊版不應分享的摘要");hub.Cards.Save(after);
                Check(!plan(null).Body.Contains("大型回覆內容") && !plan(null).Body.Contains("舊版不應分享的摘要"),"hidden source stays out of recent context and legacy summaries");
                after.Journal.Capture=false;after.Journal.Recent=false;hub.Cards.Save(after);
                var director=new CrewDirector(hub);
                var team=new CrewState{Goal="兩席合作",Members=new[]{
                    new CrewMember{Service=Services.DeepSeek,Role="研究員",Task="提出證據"},
                    new CrewMember{Service=Services.DeepSeek,Role="編輯",Task="彙整結論"}}};
                director.Configure(p,team);api.Answers.Enqueue("本輪的證據摘錄");api.Answers.Enqueue("編輯回覆");
                director.Start(p).GetAwaiter().GetResult();
                var completed=hub.Cards.Read(p,false);
                Check(completed.Crew.Status=="已完成" && api.Packets.Last().Contains("本輪的證據摘錄") && !api.Packets.Last().Contains("大型回覆內容"),"team receives its prior steps without old chat history");
                Check(completed.Journal.Entries.Count==0 && completed.Journal.Samples.Count==0 && completed.Journal.Goal=="","capture off leaves only operational records");
                team.Members[1].Service=Services.Antigravity;
                director.Configure(p,team,true);packetCount=api.Packets.Count;
                Reject(()=>director.Start(p).GetAwaiter().GetResult(),"strict checks later seats before starting");
                Check(api.Packets.Count==packetCount,"no paid call before a blocked seat");
                var entry=new WorkJournal();
                for(int i=0;i<10;i++)entry.Observe(new CardTurn{Id="turn"+i,Time=now.Ticks,Target=Services.Codex,Phase="回覆",State="已完成",Message="以後用繁體中文",Reply=new string('甲',230)+"。待辦為修訂第 "+i+" 段。"},null,"專案",null,true,false);
                Check(entry.Entries.Any(e=>e.Kind=="建議保留" && e.Private) && entry.Entries.Any(e=>e.Kind=="階段") && entry.Entries.Any(e=>e.Text.Contains("待辦為修訂第 9 段")),"preference candidates require confirmation and tenth round summary includes tail decision");
                var savedModel=RoleCatalog.Template("文件製作",true,false);savedModel[0].Slot="slot";savedModel[0].Locked=true;
                Check(RoleCatalog.Merge(savedModel.ToList(),RoleCatalog.Template("自主工作",true,false))[0].Slot=="slot" && RoleCatalog.Portable(savedModel).All(m=>m.Slot==null),"locked seats survive templates without sharing slot ids");
                foreach(var preset in RoleCatalog.Presets.Keys){
                    var members=RoleCatalog.Template(preset,false,true);
                    Check(members.All(m=>m.Service==Services.Codex && !string.IsNullOrEmpty(m.Task)) && members.Length>=2,"strict no-key template "+preset);
                }
                PersonalBook.Change(hub.Store,b=>b.Templates.Add(new TeamTemplate{Name="標準小組",Seats=RoleCatalog.Portable(savedModel)}));
                Check(PersonalBook.Read(hub.Store).Templates.Single().Seats[0].Locked,"saved reusable roles exclude project content");
                Check(hub.DataFiles.Plan(DataScope.Reset,null).Selected.Any(x=>x.Path.EndsWith(PersonalBook.FileName)) && !hub.DataFiles.Plan(DataScope.Project,p.Id).Selected.Any(x=>x.Path.EndsWith(PersonalBook.FileName)),"personal store separate from project cleaning");
            }
        }

        private static void MemoryDesktop(string temp,string shots)
        {
            var folder=Directory.CreateDirectory(Path.Combine(temp,"memory-editor")).FullName;
            var p=FlowProject(folder);p.GroupWorkspace=true;p.Name="新品上市研究";
            using(var hub=new RelayController(Path.Combine(folder,"state"),s=>new Connection("fixture","local"),()=>null,()=>null,s=>null,new CardApiFixture())){
                hub.Store.Put(p);var record=hub.Cards.Read(p,false);
                var b=record.Journal;b.Goal="比較兩種上市策略，分析成本、時程與風險。";b.Artifact="市場分析報告 v1.2.docx";
                b.Preferences="使用繁體中文。附上資料來源與日期。";b.Decisions="先在香港試行，再根據成效評估擴展。";b.Open="補充第二季數據，再交給驗核者。";
                b.AddItem(new MemoryItem{Kind="主管筆記",Text="核對研究範圍與驗收標準",Pinned=true});
                b.AddItem(new MemoryItem{Kind="專案",Text="首輪訪談已整理，補齊一份資料來源。"});
                b.AddItem(new MemoryItem{Kind="AI 整理",Text="待確認的研究方向",Private=true});
                b.AddItem(new MemoryItem{Kind="研究員",Text="更新海外市場資料",Slot="s1"});
                hub.Cards.Save(record);
                using(var mem=new MemoryForm(hub,p,null)){
                    mem.StartPosition=FormStartPosition.Manual;mem.Location=new System.Drawing.Point(240,240);mem.Show();Application.DoEvents();
                    if(shots!=null)SaveDialogShot(mem,shots,"QuotaDesk-2.33.0-memory");
                    var link=mem.Controls.Find("Privacy",true).Single();
                    Check(link.Bottom<=link.Parent.ClientSize.Height && link.Right<=link.Parent.ClientSize.Width,"memory toolbar contains full buttons");
                    var bar=(SegmentedBar)mem.Controls.Find("MemoryPages",true).Single();
                    bar.SelectedIndex=1;Application.DoEvents();
                    Check(mem.Controls.Find("MemoryDetails",true)[0].Text.Contains("海外"),"role notes readable");
                    bar.SelectedIndex=0;var search=(TextBox)mem.Controls.Find("FindMemory",true).Single();search.Text="訪談";
                    Check(((ListBox)mem.Controls.Find("BookEntries",true)[0]).Items.Count==1,"search scans only current category");
                    InDialog<Form>(()=>((Button)mem.Controls.Find("Privacy",true)[0]).PerformClick(),view=>{
                        if(shots!=null)SaveDialogShot(view,shots,"QuotaDesk-2.33.0-privacy");
                        ((ComboBox)view.Controls.Find("NativePrivacy",true)[0]).SelectedIndex=1;
                        if(shots!=null)SaveDialogShot(view,shots,"QuotaDesk-2.33.0-strict");
                        ((CheckBox)view.Controls.Find("IncludeRecent",true)[0]).Checked=false;
                        ((Button)view.Controls.Find("PrivacySave",true)[0]).PerformClick();
                    });
                    Check(hub.Cards.Read(p,false).Journal.Privacy==WorkJournal.Strict && !hub.Cards.Read(p,false).Journal.Recent,"privacy controls persist");
                    mem.Close();
                }
                var initial=CrewState.Defaults(true);initial.Goal=b.Goal;initial.Members[0].Locked=true;
                using(var sheet=new CrewSetup(hub,p,initial)){
                    sheet.Show();Application.DoEvents();sheet.Suggest();Application.DoEvents();
                    var roster=(ListBox)sheet.Controls.Find("CrewRoster",true).Single();
                    Check(((CrewMember)roster.Items[0]).Role=="觀點提出者","AI suggestion respects lock");
                    sheet.SelectSeat(2);var role=(ComboBox)sheet.Controls.Find("CrewRole",true)[0];
                    Check(role.Items.Contains("專案經理") && role.Items.Contains("自訂角色"),"role library and free text");
                    role.Text="審閱協調員";sheet.SelectSeat(1);sheet.SelectSeat(2);Check(role.Text=="審閱協調員","custom role stored in selected seat");
                    var task=(TextBox)sheet.Controls.Find("CrewTask",true).Single();task.Text="";
                    role.SelectedItem="測試員";
                    typeof(ComboBox).GetMethod("OnSelectionChangeCommitted",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
                        .Invoke(role,new object[]{EventArgs.Empty});Application.DoEvents();
                    Check(task.Text==RoleCatalog.Tasks["測試員"] && !((CheckBox)sheet.Controls.Find("CrewWrites",true).Single()).Checked,"choosing read-only role revokes writer and sets task");
                    sheet.Close();
                }
            }
        }
    }
}
