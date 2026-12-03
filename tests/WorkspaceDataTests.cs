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
        [System.Runtime.InteropServices.DllImport("libc",EntryPoint="symlink")]
        private static extern int DataFixtureLink(string target,string link);
        private static string DataFixture(string at,string name,string contents)
        {
            string file=Path.GetFullPath(Path.Combine(at,name));Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file,contents);return file;
        }
        private static void WorkspaceDataRules(string temp)
        {
            string at=Directory.CreateDirectory(Path.Combine(temp,"protected-data")).FullName;
            var settings=new RecordStore(Path.Combine(at,"data","records.json"));settings.Save(new Records());
            var ag=new AntigravitySetup(settings.DirectoryPath,DataFixture(at,"cli/settings.json","{\"other\":true}"));ag.Enable();
            var p=Project(at);p.Verify=p.Reproduce=null;p.ShareContext=true;p.Context="私下的對話";p.Evidence="本機檢查通過";
            string original=DataFixture(p.Root,"work.txt","這是檔案\n## 選取的工作紀錄\n仍屬於檔案正文");
            string replay=DataFixture(settings.Sidecar("history"),"20261202/"+new string('a',64)+".qdh","fixture");
            string work=DataFixture(settings.DirectoryPath,Path.GetFileName(settings.Sidecar("work.json")),"{}");
            var transport=new MeterTransport();
            using(var hub=new RelayController(settings.Sidecar("workspace"),s=>null,()=>null,()=>null,s=>null,transport,settings,ag))
            {
                int disconnected=0;hub.DataFiles.ForgetConnections=()=>disconnected++;var store=hub.Store;
                store.Put(p);var other=hub.AddFolder(Directory.CreateDirectory(Path.Combine(at,"OTHER")).FullName);
                Check(hub.AddFolder(other.Root).Id==other.Id && store.Listed().Count==2,"adding the same manual folder reuses its project");
                var stale=other.Copy();hub.SetListed(other.Id,false);
                Check(store.Listed(true).Single().Id==other.Id && !store.Get(other.Id).Watch && Directory.Exists(other.Root),"removal changes only the project list and pauses its job");
                stale.Paid=true;Reject(()=>store.Put(stale),"a stale editor cannot undo removal");
                hub.SetListed(other.Id,true);hub.SelectListed(other.Id);
                Check(!store.Get(other.Id).Paid && new RelayStore(store.Home).Listed().First().Id==other.Id,"restoring stays free and the recent selection persists");
                var sections=new List<RelayPacketPart>();var raw=RelayFiles.Packet(p,store,true,sections);
                Check(sections.Count==4 && sections.Last().Body==File.ReadAllText(original) && raw.Contains(sections.Last().Body),"headings inside a file do not create extra preview sections");
                p.DiffOnly=true;RelayFiles.BaseText(store,p,"work.txt",File.ReadAllText(original));File.AppendAllText(original,"\n新內容");
                sections.Clear();raw=RelayFiles.Packet(p,store,true,sections);
                Check(sections.Last().Kind=="檔案差異" && sections.Last().Body.Contains("+新內容") && raw.Contains(sections.Last().Body),"formatted diff and serialized packet come from the same comparison");
                p.DiffOnly=false;
                string baselineTemp=DataFixture(Path.Combine(store.JobDir(p.Job),"base"),"base."+Guid.NewGuid().ToString("N")+".tmp","partial baseline");
                var abandoned=hub.DataFiles.Plan(DataScope.History,null);
                Check(abandoned.Selected.Any(f=>f.Path==baselineTemp),"a short atomic baseline temporary name remains identifiable for cleanup");
                var draft=RelayFiles.Copy(p,store,CancellationToken.None);p.Draft=draft.Folder;store.Put(p);
                Directory.CreateDirectory(Path.Combine(draft.Folder,"empty"));
                Check(store.Listed().First().Id==p.Id,"a draft awaiting review is recommended first");
                var completed=hub.AddFolder(Directory.CreateDirectory(Path.Combine(at,"finished")).FullName);
                store.Archive(completed);string archived=Path.Combine(store.JobDir(completed.Job),"completed.record");
                string receipt=DataFixture(store.JobDir(p.Job),Guid.NewGuid().ToString("N")+".receipt","{}");
                string otherReceipt=DataFixture(store.JobDir(other.Job),Guid.NewGuid().ToString("N")+".receipt","{}");
                string unknown=DataFixture(store.Home,"my-notes.txt","我的私人筆記");
                string invalid=DataFixture(at,"QuotaDesk-"+p.Job+"-"+Guid.NewGuid().ToString("N")+"/.quotadesk-owner","not managed");
                string temporary=DataFixture(store.Home,"projects.json."+Guid.NewGuid().ToString("N")+".tmp","temporary");
                string export=DataFixture(at,"exports/handoff.md","交接");
                string changed=DataFixture(at,"exports/edited.md","另存");
                string existing=DataFixture(at,"exports/old.md","自行保管");
                hub.DataFiles.TrackExport(p,export,true);hub.DataFiles.TrackExport(p,changed,true);hub.DataFiles.TrackExport(p,existing,false);
                File.AppendAllText(changed,"我已編輯");
                string link=null;
                if(Environment.OSVersion.Platform==PlatformID.Unix)
                {
                    link=Path.Combine(store.JobDir(p.Job),"base",new string('b',64)+".txt");
                    Check(DataFixtureLink(original,link)==0,"create a redirected file fixture");
                }
                var all=hub.DataFiles.Plan(DataScope.Reset,p.Id);
                if(link!=null)Check(!all.Items.ContainsKey(link),"a link to original content is excluded even under the program baseline directory");
                Check(all.Items.ContainsKey(export) && all.Items[changed].Retain && !all.Items.ContainsKey(original) && !all.Items.ContainsKey(existing) &&
                    !all.Items.ContainsKey(unknown) && !all.Items.ContainsKey(invalid),"inventory limits external ownership and protects edited exports and other files");
                Check(all.Items.ContainsKey(replay) && all.Items.ContainsKey(work) && all.Items.ContainsKey(ag.Folder+Path.DirectorySeparatorChar+AntigravitySetup.HelperName),"inventory covers quota playback, settings and the receiver");
                var history=hub.DataFiles.Plan(DataScope.History,null);
                Check(history.Selected.Any(f=>f.Path==archived) && history.Selected.Any(f=>f.Path==temporary) && history.Selected.All(f=>f.Path!=receipt && f.Path!=export),"history scope excludes active jobs and exports");
                Check(hub.BeginReview(p.Id),"open a simulated review");Reject(()=>hub.DataFiles.Clear(history),"no cleanup while someone reviews a packet");
                hub.EndReview(p.Id);
                var pending=store.Reserve(p,p.Rates[0],"QuotaDesk","fixture",10,20);
                Reject(()=>hub.DataFiles.Clear(history),"in-flight accounting cannot be erased by a simultaneous cleanup");
                store.Finish(pending,"失敗","測試");hub.DataFiles.Clear(history);
                Check(!File.Exists(archived) && !File.Exists(temporary) && File.Exists(receipt) && File.Exists(replay) && File.Exists(otherReceipt),"history cleanup preserves active data");
                Check(hub.DataFiles.Plan(DataScope.Project,"absent").Selected.Count==0,"an unknown project cannot include unassigned global data");
                var projectPlan=hub.DataFiles.Plan(DataScope.Project,p.Id);
                File.AppendAllText(export,"由使用者更新");Reject(()=>hub.DataFiles.Clear(projectPlan),"a file modified after preview invalidates the confirmation");
                Check(File.Exists(receipt) && Directory.Exists(draft.Folder) && File.ReadAllText(export).Contains("使用者更新"),"stale selection is rejected before deleting anything");
                string owned=Path.Combine(at,"exports","fresh.md");hub.DataFiles.SaveHandoff(p,owned,"初稿");hub.DataFiles.SaveHandoff(p,owned,"再次匯出");
                hub.DataFiles.SaveHandoff(p,existing,"使用者選擇覆寫既有檔案");
                Check(File.ReadAllText(owned)=="再次匯出" && !hub.DataFiles.Plan(DataScope.Project,p.Id).Items.ContainsKey(existing),"repeat exports retain ownership, overwriting someone else's file confers none");
                hub.DataFiles.Clear(hub.DataFiles.Plan(DataScope.Project,p.Id));var fresh=store.Get(p.Id);
                Check(fresh.Job!=p.Job && fresh.Root==p.Root && fresh.Files.Length==0 && fresh.Draft==null && !fresh.Paid && !fresh.Watch && !fresh.Auto,"clearing one project resets its handoff state and requires fresh authorization");
                Check(!File.Exists(owned) && !Directory.Exists(draft.Folder) && !File.Exists(receipt) && File.Exists(otherReceipt) && File.Exists(original) &&
                    File.Exists(export) && File.Exists(changed) && File.Exists(existing),"only approved copies, exports and this project's receipts are erased");
                Reject(()=>store.Put(p),"an old editor cannot restore a cleared job or its permissions");
                Check(new RelayStore(store.Home).Get(p.Id).Job==fresh.Job && disconnected==0 && ag.IsActive(ag.Current()),"per-project changes survive startup without disconnecting platforms");
                var paid=store.Get(other.Id);paid.Paid=paid.Auto=paid.Watch=true;store.Put(paid);
                hub.DataFiles.ForgetConnections=()=>{throw new IOException("fixture failure");};
                Reject(()=>hub.DataFiles.Clear(hub.DataFiles.Plan(DataScope.Reset,null)),"failure in complete reset is reported");
                var failedReset=new RelayStore(store.Home).Get(other.Id);
                Check(failedReset!=null && !failedReset.Paid && !failedReset.Watch && !failedReset.Auto,"partial reset retains a durably paused project index");
                hub.DataFiles.ForgetConnections=()=>disconnected++;
                var eligible=hub.DataFiles.Plan(DataScope.Reset,null);hub.PrepareReset();
                Check(!hub.BeginReview(p.Id),"no new review after reset is confirmed");
                hub.DataFiles.Clear(eligible);
                Check(disconnected==1 && !File.Exists(settings.FilePath) && !File.Exists(replay) && !File.Exists(work) && !File.Exists(Path.Combine(store.Home,"projects.json")) &&
                    !File.Exists(Path.Combine(ag.Folder,AntigravitySetup.HelperName)) && new RelayStore(store.Home).Projects().Count==0,"all confirmed generated data and saved connections are cleared");
                if(link!=null){Check(File.Exists(link) && File.ReadAllText(link)==File.ReadAllText(original),"clearing app data never follows redirected baselines");File.Delete(link);}
                Check(File.Exists(ag.SettingsPath) && File.ReadAllText(ag.SettingsPath).Contains("other") && !File.ReadAllText(ag.SettingsPath).Contains(AntigravitySetup.HelperName) &&
                    File.Exists(original) && File.Exists(unknown) && File.Exists(invalid) && File.Exists(export) && File.Exists(existing) && transport.Calls==0,"complete reset restores the CLI setting and preserves independent user files without network calls");
            }
        }
        private static void WorkspaceDataUi(string temp,string screenshots)
        {
            string at=Directory.CreateDirectory(Path.Combine(temp,"workspace-ui")).FullName;
            var records=new RecordStore(Path.Combine(at,"local","records.json"));records.Save(new Records());
            using(var hub=new RelayController(records.Sidecar("workspace"),s=>null,()=>null,()=>null,s=>null,new MeterTransport(),records))
            {
                var project=hub.AddFolder(Directory.CreateDirectory(Path.Combine(at,"每月報告")).FullName);
                var other=hub.AddFolder(Directory.CreateDirectory(Path.Combine(at,"客戶資料整理")).FullName);
                hub.SelectListed(project.Id);
                string file=DataFixture(at,"月報交接單.md","核對本月資料並更新摘要");hub.DataFiles.TrackExport(project,file,true);
                hub.CloseForReset=work=>{throw new Exception("UI browsing must not trigger cleanup");};
                using(var home=new RelayWorkbench(hub))
                {
                    home.Show();Application.DoEvents();
                    InDialog<RelayProjectPicker>(()=>Btn(home,"工作專案").PerformClick(),dialog=>{
                        var list=(ListView)dialog.Controls.Find("ProjectList",true).Single();
                        Until(()=>list.Items.Count==2,"project shortcuts open a populated local chooser");
                        Check(list.Items[0].SubItems[1].Text.Contains("推薦") && list.Items[0].Text=="每月報告","recommendation includes the reason beside the project");
                        SaveDialogShot(dialog,screenshots,"QuotaDesk-projects");
                        list.SelectedItems.Clear();list.Items[1].Selected=true;Btn(dialog,"開啟專案").PerformClick();
                    });
                    Check(HasText(home,"客戶資料整理") && hub.Store.Listed().First().Id==other.Id,"opening a project updates the home and remembers the selection");
                    InDialog<QuotaDataFilesForm>(()=>Btn(home,"查看程式檔案").PerformClick(),dialog=>{
                        var rows=(ListView)dialog.Controls.Find("ProgramFiles",true).Single();
                        Until(()=>rows.VirtualListSize>=3,"viewing program files populates paths, purpose and size");
                        var clear=(Button)dialog.Controls.Find("ClearProgramFiles",true).Single();
                        Check(!clear.Visible && rows.Columns.Count==4 && File.Exists(file),"the read-only shortcut never starts deletion");
                        SaveDialogShot(dialog,screenshots,"QuotaDesk-files");dialog.Close();
                    });
                    InDialog<QuotaDataFilesForm>(()=>Btn(home,"清理程式檔案").PerformClick(),dialog=>{
                        var modes=Descendants(dialog).OfType<ComboBox>().Single();var clear=(Button)dialog.Controls.Find("ClearProgramFiles",true).Single();
                        Check(modes.SelectedIndex==1 && modes.Items.Count==4,"cleanup opens on the least destructive scope");
                        modes.SelectedIndex=3;Until(()=>clear.Enabled && clear.Text.Contains("重設"),"full reset explicitly appears after inventory");
                        Check(HasText(dialog,"金鑰") && HasText(dialog,"原始專案"),"full reset states credential and original file effects");dialog.Close();
                    });
                    Check(File.Exists(file) && File.Exists(records.FilePath),"closing without confirmation keeps data");
                }
            }
        }
    }
}
