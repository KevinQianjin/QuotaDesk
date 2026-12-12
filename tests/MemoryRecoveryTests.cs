using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;

namespace QuotaDesk
{
    // Test-only helpers. The production assembly contains no SQL test entry points.
    internal sealed partial class MemoryDatabase
    {
        internal static void InterruptedSave(string source,string copy)
        {
            using(var writer=new MemoryDatabase(source,"fixture",ReadWrite)){
                writer.Run("PRAGMA cache_size=3");
                writer.Run("BEGIN IMMEDIATE");
                writer.Run("UPDATE books SET content=zeroblob(450000) WHERE id=1");
                // Simulate an abrupt exit after the cache spills and before
                // COMMIT. Closing the original handle rolls back the original.
                File.Copy(source,copy);
                File.Copy(source+"-journal",copy+"-journal");
            }
        }
        internal static void EditFixture(string path,string sql)
        {
            using(var db=new MemoryDatabase(path,"fixture",ReadWrite|Create))db.Run(sql);
        }
        internal static IDisposable ExclusiveLock(string path)
        {
            var db=new MemoryDatabase(path,"fixture",ReadWrite);
            db.Run("BEGIN EXCLUSIVE");return db;
        }
        internal static void ReadWithoutRecovery(string path,string context)
        {
            Snapshot<TaskCardRecord>(path,context,ReadOnly,30);
        }
    }
    internal static partial class Tests
    {
        private static MemoryStoreException RejectedMemory(Action read,string title)
        {
            try{read();}
            catch(MemoryStoreException problem){
                Check(problem.FilePath!=null && !string.IsNullOrEmpty(problem.Diagnostic) && !problem.Message.Contains("PRIVATE"),title);
                return problem;
            }
            throw new Exception(title+" unexpectedly succeeded");
        }
        private static void MemoryRecovery(string temp)
        {
            var dir=Directory.CreateDirectory(Path.Combine(temp,"記憶庫 testing")).FullName;
            string id=Guid.NewGuid().ToString("N"),file=Path.Combine(dir,"task-card.record"),copy=Path.Combine(dir,"interrupted.record");
            var first=new TaskCardRecord{Job=id,GroupInput="PRIVATE "+new string('中',130000)};
            first.Turns.Add(new CardTurn{Id="t-1",Message="old question",Reply="Saved before the interruption."});
            first.Journal.Decisions="Keep the prior result.";
            MemoryDatabase.Save(file,id,first);
            MemoryDatabase.InterruptedSave(file,copy);
            var before=RejectedMemory(()=>MemoryDatabase.ReadWithoutRecovery(copy,id),"read-only failure");
            Check((before.Code & 255)==8 && File.Exists(copy+"-journal"),"fixture has a hot journal");
            var loaded=MemoryDatabase.Load<TaskCardRecord>(copy,id);
            Check(loaded.Job==id && loaded.GroupInput==first.GroupInput && loaded.Journal.Decisions==first.Journal.Decisions &&
                loaded.Turns.Single().Reply==first.Turns[0].Reply,"recover the entire last commit, including memory and history");
            loaded.GroupInput="next";MemoryDatabase.Save(copy,id,loaded);
            Check(MemoryDatabase.Load<TaskCardRecord>(copy,id).GroupInput=="next","recovered store accepts new writes");
            var committed=File.ReadAllBytes(file);
            using(MemoryDatabase.ExclusiveLock(file)){
                var busy=RejectedMemory(()=>MemoryDatabase.Load<TaskCardRecord>(file,id),"locked store");
                Check((busy.Code & 255)==5 || (busy.Code & 255)==6,"busy is distinct from damage");
            }
            Check(MemoryDatabase.Load<TaskCardRecord>(file,id).GroupInput==first.GroupInput,"read after release");
            Check(RejectedMemory(()=>MemoryDatabase.Load<TaskCardRecord>(file,"different"),"different context").Diagnostic.Contains("decrypt"),"protected data can't be read under a different job");
            Check(committed.SequenceEqual(File.ReadAllBytes(file)),"lock conflict and failed decryption leave original bytes alone");

            var personal=Path.Combine(dir,PersonalBook.FileName);
            var book=new PersonalBook();book.Items.Add(new MemoryItem{Text=new string('甲',90000)});
            MemoryDatabase.Save(personal,"personal",book);
            var secondary=personal+".interrupted";
            MemoryDatabase.InterruptedSave(personal,secondary);
            Check(MemoryDatabase.Load<PersonalBook>(secondary,"personal").Items.Single().Text==book.Items.Single().Text,"recover preferences");
            var incomplete=Path.Combine(dir,"incomplete");
            File.Copy(file,incomplete);
            MemoryDatabase.EditFixture(incomplete,"DELETE FROM books WHERE id=2");
            var remaining=File.ReadAllBytes(incomplete);
            Check(RejectedMemory(()=>MemoryDatabase.Load<TaskCardRecord>(incomplete,id),"missing journal record").Diagnostic.Contains("missing-row"),"incomplete transaction not returned");
            RejectedMemory(()=>MemoryDatabase.Save(incomplete,id,first),"incomplete records cannot be replaced by a stale save");
            Check(remaining.SequenceEqual(File.ReadAllBytes(incomplete)),"no blank journal inserted");
            var empty=Path.Combine(dir,"empty");
            File.WriteAllBytes(empty,new byte[0]);
            RejectedMemory(()=>MemoryDatabase.Load<TaskCardRecord>(empty,id),"truncated store");
            RejectedMemory(()=>MemoryDatabase.Save(empty,id,first),"don't replace truncated files");
            Check(new FileInfo(empty).Length==0,"truncated file left intact");
            string other=Path.Combine(dir,"unknown");
            MemoryDatabase.EditFixture(other,"CREATE TABLE foreign_data (id INTEGER PRIMARY KEY)");
            var original=File.ReadAllBytes(other);
            Check(RejectedMemory(()=>MemoryDatabase.Load<TaskCardRecord>(other,id),"unknown database").Code==1,"incompatible table, not locked");
            RejectedMemory(()=>MemoryDatabase.Save(other,id,first),"no implicit schema creation");
            Check(original.SequenceEqual(File.ReadAllBytes(other)),"unknown database left intact");
            var orphan=Path.Combine(dir,"orphan");
            File.WriteAllBytes(orphan+"-journal",new byte[12]);
            RejectedMemory(()=>MemoryDatabase.Save(orphan,id,first),"no replacement over orphaned journal");
            Check(!File.Exists(orphan) && File.Exists(orphan+"-journal"),"sidecar left alone");
        }
        private static void MemoryRecoveryScreen(string temp,string shots)
        {
            var root=Directory.CreateDirectory(Path.Combine(temp,"workspace-issue")).FullName;
            using(var hub=new RelayController(Path.Combine(root,"store"),s=>null,()=>null,()=>null,s=>null,null)){
                var p=FlowProject(root);p.GroupWorkspace=true;p.OutputFolder=root;p.Name=Loc.English?"Team project":"協作專案";
                hub.Store.Put(p);hub.Store.Index.LastGroupProject=p.Id;
                var dir=Directory.CreateDirectory(hub.Store.JobDir(p.Job)).FullName;
                var file=Path.Combine(dir,TaskCardRecords.Record);
                MemoryDatabase.EditFixture(file,"CREATE TABLE other_data(id INTEGER PRIMARY KEY)");
                var original=File.ReadAllBytes(file);
                using(var desk=new GroupWorkspace(hub,null)){
                    desk.ClientSize=new Size(606,452);desk.Show();Application.DoEvents();
                    var retry=(Button)desk.Controls.Find("MemoryRetry",true).Single();
                    var message=desk.Controls.Find("MemoryDiagnostic",true).Single();
                    var input=(TextBox)desk.Controls.Find("GroupInput",true).Single();
                    var picker=(ComboBox)desk.Controls.Find("GroupProjects",true).Single();
                    var submit=(Button)desk.Controls.Find("GroupStart",true).Single();
                    Check(retry.Visible && picker.Enabled && !input.Visible && !submit.Enabled && message.Text.Contains("SQLite 1") &&
                        message.Text.Contains(file),"failed project is isolated with the correct file and code");
                    Check(message.Text.Contains(Loc.English?"database structure":"記憶庫結構"),"reason uses the chosen language");
                    Check(desk.Controls.Find("MemoryDocuments",true).Single().Visible,"saved documents can be reached independently");
                    foreach(var strip in Descendants(desk).OfType<CommandStrip>().Where(x=>x.Visible))CommandCaptions(strip);
                    SaveDialogShot(desk,shots,Loc.English?"memory-en":"memory");
                    ((Button)desk.Controls.Find("MemoryNew",true).Single()).PerformClick();Application.DoEvents();
                    Check(input.Visible && !retry.Visible && picker.SelectedIndex==0,"start another project without saving broken one");
                    picker.SelectedIndex=1;Application.DoEvents();
                    Check(retry.Visible && File.ReadAllBytes(file).SequenceEqual(original),"switching back cannot erase records");
                    // A replacement fixture simulates the original file becoming accessible again.
                    File.Move(file,file+".test-copy");
                    var card=new TaskCardRecord{Job=p.Job,GroupInput="previous draft",Group=new GroupSettings{Single=true,Solo=new DiscussionSeat{Service=Services.Codex}}};
                    card.Journal.Decisions=new string('A',50000);
                    card.Turns.Add(new CardTurn{Id="q",Time=DateTime.UtcNow.Ticks,State="已完成",Target=Services.Codex,Reply="kept answer",Message="request"});
                    MemoryDatabase.Save(file,p.Job,card);
                    retry.PerformClick();
                    Until(()=>!retry.Visible && input.Text=="previous draft" && input.Visible && submit.Enabled,"retry restores draft and controls");
                    Check(Descendants(desk).OfType<CardConversation>().Single().Transcript.Contains("kept answer"),"previous chat restored");
                    desk.Close();
                }
                hub.Store.Index.LastGroupProject=p.Id;
                var known=File.ReadAllBytes(file);
                using(var held=MemoryDatabase.ExclusiveLock(file))
                using(var desk=new GroupWorkspace(hub,null)){
                    desk.Show();
                    Until(()=>desk.Controls.Find("MemoryRetry",true).Any(c=>c.Visible),"large project lock reaches recovery UI");
                    var code=desk.Controls.Find("MemoryDiagnostic",true).Single().Text;
                    Check(code.Contains("SQLite 5") || code.Contains("SQLite 6"),"locked store has a specific reason");
                    desk.Close();
                }
                Check(known.SequenceEqual(File.ReadAllBytes(file)),"closing a failed project keeps saved settings and conversation");
            }
        }
    }
}
