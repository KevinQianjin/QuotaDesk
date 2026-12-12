using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private const string Diary="## 12 月 3 日日記\n今天我把零散的筆記整理成了第一份工作日記。\n\n## 今天完成的事\n* 在本機資料夾建立一份 **Word 文件**。\n* 把想保留的段落放在一起，明天可以直接接著寫。\n\n## 明天的計畫\n早上先打開這份日記，再記下新的發現。";
        private static void LocalWorkRules(string temp)
        {
            WorkspaceWrites(temp);
            string folder=Directory.CreateDirectory(Path.Combine(temp,"local-file-rules")).FullName;
            Check(LocalWorkspacePath.CloudPlaceholder(0x9000001Au) && LocalWorkspacePath.CloudPlaceholder(0x9000C01Au) && !LocalWorkspacePath.CloudPlaceholder(0xA000000Cu) && !LocalWorkspacePath.CloudPlaceholder(0xA0000003u),"OneDrive placeholder tags are distinguished from symlinks and junctions");
            var p=FlowProject(folder);var api=new CardApiFixture{Answer=Diary};
            string profile=Path.Combine(folder,"state"),word=Path.Combine(p.Root,"日記.docx");
            using(var hub=new RelayController(profile,s=>new Connection("fixture","local"),()=>null,()=>null,s=>null,api))
            {
                hub.Store.Put(p);var seat=new[]{new DiscussionSeat{Service=Services.DeepSeek}};
                var plan=hub.PreviewDiscussion(p.Id,"請存成 Word 文件",seat,1,false,null,null,null,true,true,null,true,word);
                Check(plan.Instruction(0).Contains("指定的 .docx") && !plan.Body.Contains(word) && !plan.FileDraft,"only local code knows the output path and writes the file");
                plan.LocalTarget=Path.Combine(p.Root,"other.docx");
                Reject(()=>hub.RunWorkspace(plan,true).GetAwaiter().GetResult(),"a post-preview target change cannot write another document");
                Check(api.Requests.Count==0 && !File.Exists(plan.LocalTarget),"invalid destination sends nothing");
                plan.LocalTarget=word;hub.RunWorkspace(plan,plan.Switching).GetAwaiter().GetResult();
                var entry=hub.Documents.List(p).Single();
                Check(entry.Path==word && entry.Turn==hub.Cards.Read(p).Turns.Last().Id && api.Requests.Count==1 && entry.Hash==RelayFiles.Digest(word),"accepted answer creates exactly one real file and associates it with its reply");
                Check(RelayFiles.Content(word).Contains("Word 文件") && !RelayFiles.Content(word).Contains("**") && new RelayStore(profile).Get(p.Id).OutputFolder==p.Root,"Word body is readable after reopening, and output directory persists");
                using(var stream=File.OpenRead(word))using(var zip=new ZipArchive(stream,ZipArchiveMode.Read))
                {
                    Check(zip.GetEntry("[Content_Types].xml")!=null && zip.GetEntry("_rels/.rels")!=null && zip.GetEntry("word/document.xml")!=null,"DOCX contains the required OPC parts");
                    var xml=new XmlDocument();using(var part=zip.GetEntry("word/document.xml").Open())xml.Load(part);
                    Check(xml.GetElementsByTagName("b","http://schemas.openxmlformats.org/wordprocessingml/2006/main").Count>0,"Word contains formatted bold runs");
                }
                Reject(()=>hub.Documents.Create(p,word,"禁止覆寫","different"),"a repeated file write cannot overwrite");
                Reject(()=>WorkspaceDocuments.Resolve(Path.Combine(p.Root,"..","escape.docx")),"parent path aliases are rejected");
                Reject(()=>hub.Documents.Rename(p,word,"../escape"),"file rename stays within its directory");
                Reject(()=>WorkspaceDocuments.Resolve(Path.Combine(p.Root,"run.cmd")),"document actions never launch scripts");

                var conflict=Path.Combine(p.Root,"衝突.txt");var hold=new TaskCompletionSource<bool>();api.Wait=hold;
                var waiting=hub.PreviewDiscussion(p.Id,"再寫一份",seat,1,false,null,null,null,true,true,null,true,conflict);
                var run=hub.RunWorkspace(waiting,waiting.Switching);
                Check(SpinWait.SpinUntil(()=>api.Requests.Count==2,TimeSpan.FromSeconds(5)),"second file request is in progress");
                File.WriteAllText(conflict,"其他人寫入的內容");hold.SetResult(true);run.GetAwaiter().GetResult();
                var last=hub.Cards.Read(p).Turns.Last();
                Check(File.ReadAllText(conflict)=="其他人寫入的內容" && last.Reply==Diary && last.Note.Contains("寫入未完成"),"destination collisions retain the answer and the other file");
                string retry=hub.Documents.Create(p,WorkspaceDocuments.Available(p.Root,"衝突.txt"),last.Reply,last.Id);
                Check(api.Requests.Count==2 && File.ReadAllText(retry).Contains("Word 文件"),"saving again uses the existing answer without an API call");
                string markdown=hub.Documents.Create(p,Path.Combine(p.Root,"草稿.md"),Diary,last.Id);
                var source=p.Copy();source.Files=new[]{Path.GetFileName(markdown)};hub.Store.Put(source);
                string renamed=hub.Documents.Rename(p,markdown,"筆記");
                Check(!File.Exists(markdown) && File.ReadAllText(renamed)==Diary && hub.Store.Get(p.Id).Files.Single()=="筆記.md","rename on disk updates working-file references and preserves original Markdown");
                var hash=RelayFiles.Digest(renamed);File.AppendAllText(renamed,"\n本機編輯");
                Reject(()=>hub.Documents.Delete(p,renamed,hash,f=>File.Delete(f)),"an external edit invalidates a deletion confirmation");
                string recycle=Path.Combine(folder,"test-recycle.md");
                hub.Documents.Delete(p,renamed,RelayFiles.Digest(renamed),f=>File.Move(f,recycle));
                Check(File.Exists(recycle) && !File.Exists(renamed) && hub.Store.Get(p.Id).Files.Length==0,"confirmed removal acts on one file and clears its workspace reference");
                if(Environment.OSVersion.Platform==PlatformID.Win32NT)
                {
                    string disposable=hub.Documents.Create(p,Path.Combine(p.Root,"回收測試.txt"),"本次測試建立",null);
                    hub.Documents.Delete(p,disposable,RelayFiles.Digest(disposable),WorkspaceDocuments.Recycle);
                    Check(!File.Exists(disposable) && hub.Documents.List(p).All(f=>f.Path!=disposable),"Windows Shell removes the selected disposable document from its original location");
                }
                var clear=hub.DataFiles.Plan(DataScope.WorkspaceEntry,p.Id);
                Check(clear.Selected.All(row=>row.Path!=word && row.Path!=retry),"removing a workspace excludes its on-disk deliverables");
                hub.DataFiles.Clear(clear);
                Check(hub.Store.Get(p.Id)==null && new RelayStore(profile).Get(p.Id)==null && File.Exists(word) && File.Exists(retry) && File.Exists(conflict),"deleted workspace is gone after restart and local documents remain");
                Check(WorkspaceDocuments.Requested("幫我把日記存成Word") && !WorkspaceDocuments.Requested("如何建立 Word 文件？") && WorkspaceDocuments.Suggested("請建立「12月3日日記」.docx","工作")=="12月3日日記.docx","explicit creation requests select the correct readable filename");
            }
        }

        private static void LocalDocumentDesktop(string temp,string shots)
        {
            FollowupAndReading(temp,shots);
            var figures=ReplyDocument.Parse("|項目|數量|\n|---|---|\n|一月|12|\n\n```text\nA ────── B\n```",true);
            using(var diagram=new ArticleFigures(figures))
            {
                diagram.Show();Application.DoEvents();var table=(DataGridView)diagram.Controls.Find("FigureTable",true).Single();
                Check(table.Visible && table.Columns.Count==2 && table.Rows[0].Cells[1].Value.ToString()=="12","table view preserves rows and real columns");
                ((ComboBox)diagram.Controls.Find("FigureList",true).Single()).SelectedIndex=1;var drawing=(RichTextBox)diagram.Controls.Find("FigureText",true).Single();
                Check(drawing.Visible && !drawing.WordWrap && drawing.Text=="A ────── B","aligned drawings keep their original spacing and never wrap");diagram.Close();
            }
            string folder=Directory.CreateDirectory(Path.Combine(temp,"local-desktop")).FullName;
            var p=FlowProject(folder);p.Files=new string[0];p.GroupWorkspace=true;p.Name="十二月工作日記";p.OutputFolder=p.Root;
            string cli=ExampleCli(folder,p.Root,"card");File.WriteAllText(Path.Combine(Path.GetDirectoryName(cli),"card-reply"),Diary);
            using(var hub=new RelayController(Path.Combine(folder,"state"),s=>null,()=>cli,()=>null,s=>null,new CardApiFixture(),null,null,()=>cli))
            using(var group=new GroupWorkspace(hub,null))
            {
                hub.Store.Put(p);hub.Store.Index.LastGroupProject=p.Id;hub.Store.Persist();
                group.Show();Application.DoEvents();
                ((ComboBox)group.Controls.Find("SoloProvider",true).Single()).SelectedItem=Services.Codex;
                var input=(TextBox)group.Controls.Find("GroupInput",true).Single();
                input.Text="幫我建立「12月3日日記」.docx";
                var send=(Button)group.Controls.Find("GroupStart",true).Single();Check(send.Text=="建立文件","normal composer identifies a local document request");
                send.PerformClick();
                var pages=(SegmentedBar)group.Controls.Find("GroupPages",true).Single();
                Until(()=>pages.SelectedIndex==0 && !hub.Busy(p.Id) && group.Controls.Find("OpenTurnFile",true).Any(b=>b.Text=="開啟 Word"),"creating a local document offers Word inline and preserves the current view");
                InDialog<LocalLocations>(()=>((Button)group.Controls.Find("TurnLocation",true).Single()).PerformClick(),sheet=>{
                    Check(sheet.Controls.Find("FullLocation",true).Single().Text==hub.Documents.List(p).Single().Path,"the saved reply opens the actual Word file location");
                    sheet.Close();
                });
                pages.SelectedIndex=1;Application.DoEvents();
                var list=(ListView)group.Controls.Find("LocalDocumentList",true).Single();
                Check(list.Items.Count==1 && list.SelectedItems[0].Text=="12月3日日記.docx","document displayed next to local file actions");
                SaveDialogShot(group,shots,"QuotaDesk-2.27.0-documents");
                if(!string.IsNullOrEmpty(shots))File.Copy(hub.Documents.List(p).Single().Path,Path.Combine(shots,"format-check.docx"),true);
                InDialog<DocumentReader>(((Button)group.Controls.Find("LocalRead",true).Single()).PerformClick,r=>{
                    var text=r.Controls.Find("ReadingArticle",true).Single();Check(text.Text.Contains("明天的計畫") && r.Controls.Find("ReaderLocation",true).Single().Text.EndsWith(".docx"),"details expose complete local contents and the actual path");r.Close();});
                pages.SelectedIndex=0;Application.DoEvents();
                Until(()=>group.Controls.Find("ReadArticle",true).Length>0,"completed local answer has a full reading action on returning from files");
                var read=(Button)group.Controls.Find("ReadArticle",true).Last();
                InDialog<DocumentReader>(read.PerformClick,r=>{Check(r.Controls.Find("ReaderSave",true).Length==1 && r.Controls.Find("ReaderOpen",true).Single().Visible,"existing answer opens with export and its matching disk document");
                    SaveDialogShot(r,shots,"QuotaDesk-2.27.0-article");r.Close();});
                var bounds=group.Size;
                group.Width=1400;Application.DoEvents();
                // A recycled message row may precede the user's row in the control collection.
                var body=group.Controls.Find("MessageText",true).OfType<RichTextBox>().Single(row=>row.Text.Contains("12 月 3 日日記"));
                float dpi;using(var g=group.CreateGraphics())dpi=g.DpiX/96f;
                Check(body.Width<=1020*dpi+1 && body.Width>=420*dpi,"maximized answers use the available reading column");
                if(shots!=null){
                    var layout=group.Controls.OfType<TableLayoutPanel>().Single();
                    if(Environment.OSVersion.Platform==PlatformID.Win32NT){layout.Dock=DockStyle.None;layout.Size=new Size(1400,800);Application.DoEvents();using(var bitmap=new Bitmap(layout.Width,layout.Height)){layout.DrawToBitmap(bitmap,layout.ClientRectangle);bitmap.Save(Path.Combine(shots,"QuotaDesk-2.27.0-wide.png"),System.Drawing.Imaging.ImageFormat.Png);}layout.Dock=DockStyle.Fill;}
                    else{group.Location=Screen.FromControl(group).WorkingArea.Location;Application.DoEvents();SaveDialogShot(group,shots,"QuotaDesk-2.27.0-wide");}
                }group.Size=bounds;Application.DoEvents();
                var manage=(Button)group.Controls.Find("GroupManage",true).Single();var newWork=(Button)group.Controls.Find("GroupNew",true).Single();
                Check(newWork.Width>newWork.Height && manage.Width>manage.Height,"workspace actions keep their button shape at current scale");
                pages.SelectedIndex=1;Application.DoEvents();list.ContextMenuStrip.Items[0].PerformClick();Application.DoEvents();
                Check(pages.SelectedIndex==0 && input.Text.Contains("12月3日日記.docx") && hub.Store.Get(p.Id).Files.Single()=="12月3日日記.docx" && send.Text=="送出修訂","existing local document becomes the actual input to a reviewed edit in the same workspace");
                group.Close();
            }
        }
    }
}
