using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private static object DiscoveryTurn(string root,bool recent)
        {
            if(!recent) return new {id="earlier",status="completed",items=new object[]{
                new {type="fileChange",status="completed",changes=new object[]{
                    new {path="草稿.md",kind=new {type="update",move_path="報告.md"}},
                    new {path="損壞.txt",kind=new {type="add"}},new {path="封面.pdf",kind=new {type="add"}},
                    new {path="../outside.md",kind=new {type="add"}},new {path=".env",kind=new {type="update"}},
                    new {path="個人.txt",kind=new {type="delete"}}}}}};
            return new {id="recent",status="completed",items=new object[]{
                new {type="userMessage",content=new object[]{new {type="text",text="整理本月報告，核對摘要與數據。"}}},
                new {type="commandExecution",status="completed",exitCode=0,cwd=root,command="read",
                    commandActions=new[]{new {type="read",path="資料.csv"}},aggregatedOutput="private tool output · 個人.txt"},
                new {type="agentMessage",text="已更新 [報告](報告.md#L3)，下一步可以參考 [附註](附註.md)。"},
                new {type="commandExecution",status="failed",exitCode=1,cwd=root,commandActions=new[]{new {type="read",path="個人.txt"}}}}};
        }

        private static void HandoffTextRules(string temp)
        {
            string dir=Directory.CreateDirectory(Path.Combine(temp,"handoff-codecs")).FullName;
            string file=Path.Combine(dir,"資料.txt");
            foreach(var encoding in new Encoding[]{new UTF8Encoding(false,true),new UTF8Encoding(true,true),
                new UnicodeEncoding(false,true,true),new UnicodeEncoding(true,true,true),new UTF32Encoding(false,true,true),new UTF32Encoding(true,true,true)})
            {
                File.WriteAllBytes(file,encoding.GetPreamble().Concat(encoding.GetBytes("本月資料")).ToArray());
                Check(RelayFiles.Content(file)=="本月資料","detect Unicode with the original BOM policy");
                RelayFiles.Change(file,"下月資料");
                Check(File.ReadAllBytes(file).SequenceEqual(encoding.GetPreamble().Concat(encoding.GetBytes("下月資料"))),"edits retain encoding and BOM");
            }
            var prior=Thread.CurrentThread.CurrentCulture;
            try
            {
                foreach(var code in new[]{950,936})
                {
                    Encoding enc;
                    try{enc=Encoding.GetEncoding(code);}catch(NotSupportedException){if(Environment.OSVersion.Platform==PlatformID.Win32NT)throw;continue;}
                    Thread.CurrentThread.CurrentCulture=new CultureInfo(code==950?"zh-TW":"zh-CN");
                    File.WriteAllBytes(file,enc.GetBytes("本月資料"));
                    string original=enc.GetString(File.ReadAllBytes(file));
                    Check(RelayFiles.Content(file)==original,"read Chinese Windows code page "+code);
                    RelayFiles.Change(file,"更新");Check(File.ReadAllBytes(file).SequenceEqual(enc.GetBytes("更新")),"preserve Chinese code page "+code);
                }
            }
            finally{Thread.CurrentThread.CurrentCulture=prior;}
            File.WriteAllBytes(file,new byte[]{0xef,0xbb,0xbf,0xe6});
            try{RelayFiles.Content(file);throw new Exception("Invalid UTF-8 accepted.");}
            catch(IOException err){Check(err.Message.Contains("資料.txt") && err.Message.Contains("編碼"),"malformed UTF-8 has local actionable wording");}
        }

        private static void SaveDialogShot(Form dialog,string folder,string name)
        {
            if(folder==null)return;
            Directory.CreateDirectory(folder);
            dialog.Refresh();Application.DoEvents();
            if(Environment.OSVersion.Platform!=PlatformID.Win32NT)
            {
                using(var bitmap=new Bitmap(dialog.ClientSize.Width,dialog.ClientSize.Height))
                using(var g=Graphics.FromImage(bitmap))
                {
                    g.CopyFromScreen(dialog.PointToScreen(Point.Empty),Point.Empty,bitmap.Size);
                    bitmap.Save(Path.Combine(folder,name+".png"),ImageFormat.Png);
                }
                return;
            }
            using(var bitmap=new Bitmap(dialog.Width,dialog.Height))
            {
                dialog.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
                Point origin=dialog.TopLevel?dialog.PointToScreen(Point.Empty):dialog.Location;
                using(var inside=bitmap.Clone(new Rectangle(origin.X-dialog.Left,origin.Y-dialog.Top,dialog.ClientSize.Width,dialog.ClientSize.Height),PixelFormat.Format24bppRgb))
                    inside.Save(Path.Combine(folder,name+".png"),ImageFormat.Png);
            }
        }

        private static void SimpleHandoff(string temp,string screenshots)
        {
            string dir=Directory.CreateDirectory(Path.Combine(temp,"one-confirmation")).FullName;
            string root=Directory.CreateDirectory(Path.Combine(dir,"reports")).FullName;
            const string report="# 十一月工作報告\n\n## 本月進度\n完成 18 件需求，另有 2 件等待客戶確認。\n\n## 待核對事項\n請比對資料表中的完成件數，更新報告摘要。";
            File.WriteAllText(Path.Combine(root,"報告.md"),report);
            File.WriteAllText(Path.Combine(root,"資料.csv"),"input-from-data-file");
            File.WriteAllText(Path.Combine(root,"附註.md"),"only-a-mention");
            File.WriteAllText(Path.Combine(root,"個人.txt"),"unrelated");
            File.WriteAllText(Path.Combine(root,"封面.pdf"),"%PDF");File.WriteAllBytes(Path.Combine(root,"損壞.txt"),new byte[]{0xef,0xbb,0xbf,0xe6});
            string cli=ExampleCli(dir,root,"discovery");
            var transport=new MeterTransport{Text=RelayJson.Encode(new {summary="已核對摘要",files=new[]{new {path="報告.md",content="本月報告已核對。"}}})};
            var state=Path.Combine(dir,"state");
            bool connected=false;string confirmedBody=null;
            using(var hub=new RelayController(state,s=>s==Services.DeepSeek && connected?new Connection("example","local-fixture"):null,()=>cli,()=>null,s=>null,transport))
            {
                var page=hub.Browse(null,"交接",CancellationToken.None);
                Check(page.Threads.Single().Id==ExampleThread && page.Next=="page-two" &&
                    hub.Browse(page.Next,"交接",CancellationToken.None).Threads.Count==0,"search and pagination are account scoped");
                var thread=hub.Discover(ExampleThread,CancellationToken.None);var candidates=thread.Suggestions.Files;
                Check(thread.Suggestions.Turns==2 && thread.Goal.Contains("本月報告") && thread.Terminal,"discover uses earlier pages and latest goal");
                Check(!thread.Messages.Contains("private tool output") && thread.History.Contains("private tool output"),"only conversation text is shareable");
                Check(candidates.Count==5 && candidates.Single(f=>f.Path=="報告.md").Use==(CodexUse.Mention|CodexUse.Changed) &&
                    candidates.Single(f=>f.Path=="資料.csv").Use==CodexUse.Read,"rename, read and references are deduplicated and scoped to the thread");
                Check(candidates.Count(f=>f.Problem!=null)==2 && candidates.Single(f=>f.Path=="附註.md").Use==CodexUse.Mention,"bad files are individual exclusions");
                using(var home=new RelayWorkbench(hub,(service,owner)=>{connected=true;return System.Threading.Tasks.Task.FromResult(0);}))
                {
                    home.Show();Application.DoEvents();
                    var browse=(Button)home.Controls.Find("BrowseCodex",true).Single();
                    var resume=(Button)home.Controls.Find("ResumeHandoff",true).Single();
                    Check(browse.Visible && !resume.Visible && !Descendants(home).OfType<TabControl>().Single().Visible,"first use starts with the conversation action");
                    SaveDialogShot(home,screenshots,"QuotaDesk-home");
                    Btn(home,"進階設定").PerformClick();Check(Descendants(home).OfType<TabControl>().Single().Visible,"advanced workspace options are reachable");
                    Btn(home,"返回交接").PerformClick();
                    InDialog<RelayThreadPicker>(()=>browse.PerformClick(),picker=>{
                        var list=(ListView)picker.Controls.Find("CodexThreads",true).Single();
                        Until(()=>list.Items.Count==1,"recent local conversation appears");
                        list.Items[0].Selected=true;((Button)picker.Controls.Find("ChooseThread",true).Single()).PerformClick();
                    });
                    bool reviewed=false;
                    InDialog<RelayReviewForm>(()=>Until(()=>reviewed,"selected thread opens its confirmation directly"),review=>{
                        reviewed=true;
                        var confirm=(Button)review.Controls.Find("HandoffConfirm",true).Single();
                        Until(()=>confirm.Enabled,"free export is ready without a key");
                        var items=(ListView)review.Controls.Find("HandoffFiles",true).Single();
                        Check(items.CheckedItems.Count==2 && review.Packet.Contains("input-from-data-file") && !review.Packet.Contains("only-a-mention"),"only strong supported file evidence is checked");
                        var index=(ListBox)review.Controls.Find("PreviewContents",true).Single();
                        var reader=(RichTextBox)review.Controls.Find("FormattedHandoff",true).Single();
                        var share=(CheckBox)review.Controls.Find("HandoffShare",true).Single();
                        Check(Descendants(review).OfType<TabControl>().Single().SelectedTab.Text=="交接預覽" && reader.Text.Contains("工作目標") && reader.Text.Contains("報告.md"),"formatted contents open first with the actual selected paths");
                        index.SelectedIndex=index.FindStringExact("資料.csv");
                        Check(reader.Text.Contains("input-from-data-file") && reader.Text.Contains("檔案全文"),"a file selection shows its body even before paying");
                        share.Checked=false;
                        Check(!reader.Text.Contains("input-from-data-file") && !confirm.Enabled,"a change immediately clears stale text and approval");
                        Until(()=>confirm.Enabled && index.FindStringExact("隨附的對話")==-1 && !review.Packet.Contains("已更新 [報告]"),"omitted context is absent in preview and serialized packet");
                        share.Checked=true;Until(()=>confirm.Enabled && index.FindStringExact("隨附的對話")>=0,"optional conversation can be restored");
                        index.SelectedIndex=0;SaveDialogShot(review,screenshots,"QuotaDesk-review");
                        var pages=Descendants(review).OfType<TabControl>().Single();
                        pages.SelectedIndex=1;Application.DoEvents();
                        items.Items.Cast<ListViewItem>().Single(i=>i.Text=="損壞.txt").Checked=true;
                        items.Items.Cast<ListViewItem>().Single(i=>i.Text=="資料.csv").Checked=false;
                        Until(()=>confirm.Enabled && !review.Packet.Contains("input-from-data-file"),"unchecking changes the actual outgoing packet");
                        pages.SelectedIndex=0;Application.DoEvents();
                        Check(transport.Calls==0 && !hub.Store.Projects().Single().Paid && !review.Send,"opening and previewing have no paid side effects");
                        var method=(ComboBox)review.Controls.Find("HandoffMethod",true).Single();
                        method.SelectedIndex=1;Until(()=>confirm.Enabled && confirm.Text.StartsWith("連接"),"account setup is available in the same step");
                        confirm.PerformClick();
                        Until(()=>confirm.Enabled && confirm.Text=="確認付費交接","connection returns to review without sending");
                        Check(transport.Calls==0 && !hub.Store.Projects().Single().Paid,"connecting a simulated account does not authorize work");
                        Check(index.FindStringExact("資料.csv")==-1 && index.FindStringExact("模型指示")>=0 && reader.Text.Contains("1 個工作檔案"),"paid contents reflect the current selection and include the model rules");
                        SaveDialogShot(review,screenshots,"QuotaDesk-2.16.0-DeepSeek");
                        index.SelectedIndex=index.FindStringExact("報告.md");
                        Check(reader.Text.Contains("完成 18 件需求") && reader.Text.Contains("SHA-256"),"a selected work file has a readable body and its source hash");
                        SaveDialogShot(review,screenshots,"QuotaDesk-2.16.0-file");
                        index.SelectedIndex=index.FindStringExact("模型指示");
                        Check(reader.Text.Contains(RelayRunner.HandoffInstruction),"instruction preview matches the outbound system prompt");
                        confirmedBody=review.Packet;
                        var current=hub.Store.Projects().Single();
                        Check(current.Files.Length==0 && current.ReviewThreadFiles && hub.Store.Entries(current.Job).Count==0,"local link does not authorize candidate paths");
                        confirm.PerformClick();
                    });
                    Until(()=>hub.Store.Projects().Single().Draft!=null && !hub.Busy(hub.Store.Projects().Single().Id),"explicit handoff returns a local reviewable draft");
                    var sent=RelayJson.List(transport.LastRequest,"messages");
                    Check(sent.Length==2 && RelayJson.Str(sent[1],"content")==confirmedBody && RelayJson.Str(sent[0],"content")==RelayRunner.HandoffInstruction,"what the user reviewed equals both outbound messages byte for byte");
                    var result=hub.Store.Projects().Single();
                    Check(result.Files.SequenceEqual(new[]{"報告.md"}) && result.SkippedFiles.Contains("資料.csv") && transport.Calls==1 &&
                        !result.Apply && !result.Auto && File.ReadAllText(Path.Combine(root,"報告.md"))==report,"one confirmation sends only selected files and retains the original");
                }
            }
        }
    }
}
