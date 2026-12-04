using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private static void FreshAntigravityCard(string temp)
        {
            var dir=Directory.CreateDirectory(Path.Combine(temp,"native-source")).FullName;
            var prior=FlowProject(dir);prior.Name=new DirectoryInfo(prior.Root).Name;
            string cli=ExampleCli(dir,prior.Root,"card");var http=new CardApiFixture();
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(cli),"card-reply"),"先核對月報中的完成件數。");
            using(var hub=new RelayController(Path.Combine(dir,"state"),s=>null,()=>cli,()=>null,s=>null,http,null,null,()=>cli))
            using(var home=new RelayWorkbench(hub))
            {
                home.Show();Application.DoEvents();
                Check(home.Controls.Find("BrowseCodex",true)[0].Visible && home.Controls.Find("BrowseAntigravity",true)[0].Visible,"both native origins are visible on first use");
                hub.Store.Put(prior);
                System.Threading.Tasks.Task opening=null;
                InDialog<RelayReviewForm>(()=>{opening=home.OpenAntigravityProject(prior.Root);},dialog=>{
                    var goal=(TextBox)dialog.Controls.Find("HandoffGoal",true)[0];
                    var ok=(Button)dialog.Controls.Find("HandoffConfirm",true)[0];
                    goal.Text="請建議月報的下一步";
                    Until(()=>ok.Enabled && dialog.CardSelection!=null,"folder-based native handoff previews with a goal alone");
                    Check(dialog.CardSelection.Source==Services.Antigravity && dialog.CardSelection.Request.Target==Services.Codex &&
                        !dialog.CardSelection.Request.Edit && dialog.Selection.Files.Length==0 && ok.Text.Contains("Codex"),
                        "Antigravity folder starts a direct Codex question without attaching the directory");
                    var sections=(ListBox)dialog.Controls.Find("PreviewContents",true)[0];sections.SelectedIndex=sections.FindStringExact("模型指示");
                    Check(dialog.Controls.Find("FormattedHandoff",true)[0].Text.Contains(TaskCardRecords.Question),"initial review shows the actual question instruction");
                    ok.PerformClick();
                });
                Until(()=>opening!=null && opening.IsCompleted,"Antigravity source action finishes");opening.GetAwaiter().GetResult();
                var current=hub.Store.Projects().Single(p=>p.OriginalProvider==Services.Antigravity);
                Check(current.Id!=prior.Id && hub.Store.Get(prior.Id).OriginalProvider==Services.Codex && hub.Cards.Read(current).Owner==Services.Codex &&
                    !current.Paid && http.Packets.Count==0,"a direct native handoff needs no API key and preserves another project in the same folder");
                home.OpenAntigravityProject(prior.Root).GetAwaiter().GetResult();
                Check(hub.Store.Projects().Count()==2 && hub.Cards.Read(current).Turns.Count==1,"reopening the Antigravity folder reuses its card without sending");
                using(var projects=new RelayProjectPicker(hub,current.Id))
                {
                    projects.Show();Application.DoEvents();var list=(ListView)projects.Controls.Find("ProjectList",true)[0];
                    Check(list.Items.Cast<ListViewItem>().Any(i=>i.Text.EndsWith(" · Codex")) && list.Items.Cast<ListViewItem>().Any(i=>i.Text.EndsWith(" · Antigravity")),
                        "same-name projects from different tools are distinguished in the project list");
                }
            }
        }
        private static void ReadLongConversation()
        {
            CheckReplyFormatting();
            var now=DateTime.Now.Date.AddHours(12);
            var turns=Enumerable.Range(0,20).Select(i=>new CardTurn{Target=Services.Codex,Message="核對第 "+i+" 項",State="已完成",Note="已回覆",
                Time=now.AddDays(i<10?-1:0).AddMinutes(i).ToUniversalTime().Ticks,Reply=string.Join("\n",Enumerable.Repeat("這是用來核對的完整說明。",70))}).ToList();
            using(var form=new Form{ClientSize=new System.Drawing.Size(650,380)})
            using(var history=new CardConversation(id=>{}))
            {
                form.Controls.Add(history);form.Show();Application.DoEvents();
                history.Bind(turns,"",false,new System.Collections.Generic.HashSet<string>(),null,true);
                var scroll=Descendants(history).OfType<VScrollBar>().Single();
                Check(scroll.Visible && scroll.Value>0 && Descendants(history).Count(c=>c.Name=="ReplyBubble")<turns.Count,
                    "long conversations open on the latest reply with native controls only for the visible rows");
                Check(Descendants(history).OfType<RichTextBox>().Any(b=>ReplyDocument.Normalize(b.Text)==turns.Last().Reply),"latest long answer opens in full at its beginning");
                scroll.Value=0;Application.DoEvents();
                var excerpt=Descendants(history).OfType<RichTextBox>().Select(b=>b.Text).First(s=>s.Contains("完整說明"));
                Check(excerpt.Split('\n').Length>=18 && excerpt.Length<turns[0].Reply.Length,"earlier replies show a longer readable excerpt");
                var days=history.Transcript.Split('\n').Count(line=>line.EndsWith(" 日"));
                Check(days==2 && history.Controls.Find("ConversationDay",true).Length==1,"date markers follow local days");
                var more=Descendants(history).OfType<Button>().First(b=>b.Name=="ReadFull");
                var forms=Application.OpenForms.Count;more.PerformClick();Application.DoEvents();
                Check(Application.OpenForms.Count==forms && Descendants(history).OfType<RichTextBox>().Any(body=>body.Text.Replace("\r\n","\n")==turns[0].Reply) &&
                    Descendants(history).OfType<Button>().Any(b=>b.Text=="收合"),"long replies expand inline with selectable text");
                turns[19].Reply="已補充資料。";
                history.Bind(turns,"",false,new System.Collections.Generic.HashSet<string>(),null,false);
                Check(scroll.Value==0 && history.Transcript.Contains("已補充資料。"),"incoming replies do not displace someone reading earlier messages");
                var error=new CardTurn{Time=DateTime.UtcNow.Ticks,Target=Services.Antigravity,Message="你好",State="需處理",
                    Note="Antigravity 未確認完成。\nError: --print took --mode as its prompt.\n最後一行也要讀得到。"};
                history.Bind(new[]{error},"",false,new System.Collections.Generic.HashSet<string>(),null,true);
                var details=Descendants(history).OfType<Button>().Single(b=>b.Name=="ReadFull");
                Check(details.Text=="查看完整錯誤","even a short failed turn exposes full diagnostic details");
                InDialog<Form>(details.PerformClick,d=>{Check(Descendants(d).OfType<RichTextBox>().Single().Text.Contains("最後一行也要讀得到"),"diagnostic tail remains selectable");d.Close();});
            }
        }

        private static void CaptureDarkCard(RelayController hub,string shots,string message,string conversation)
        {
            bool wasDark=Ui.Dark;
            try
            {
                Ui.UseTheme("dark");
                using(var dark=new RelayWorkbench(hub))
                {
                    dark.Show();Application.DoEvents();((Button)dark.Controls.Find("OpenTaskCard",true)[0]).PerformClick();
                    ((RadioButton)dark.Controls.Find("TargetAntigravity",true)[0]).PerformClick();
                    ((ComboBox)dark.Controls.Find("CardKind",true)[0]).SelectedIndex=1;
                    var input=(TextBox)dark.Controls.Find("CardMessage",true)[0];input.Text=message;input.Focus();
                    var history=(CardConversation)dark.Controls.Find("CardHistory",true)[0];
                    Check(history.Transcript==conversation && history.BackColor==Ui.Page && dark.Controls.Find("ReplyDraft",true).Length==1,
                        "dark mode shows the same project, instructions and contextual draft");
                    SaveDialogShot(dark,shots,"QuotaDesk-2.26.0-task-dark");
                }
            }
            finally{Ui.UseTheme(wasDark?"dark":"light");}
        }
        private static void TaskCardDesktop(string temp,string shots)
        {
            WorkbenchRoutes(temp,shots);CrewDesktop(temp,shots);GroupDesktop(temp,shots);ReadLongConversation();FreshAntigravityCard(temp);DiscussionDesktop(temp,shots);
            var dir=Directory.CreateDirectory(Path.Combine(temp,"card-ui")).FullName;var p=FlowProject(dir);var http=new CardApiFixture();
            string cli=ExampleCli(dir,p.Root,"card"),nativeFile=Path.Combine(Path.GetDirectoryName(cli),"card-reply");
            File.WriteAllText(nativeFile,EditText(p.Files[0],"18 件","21 件"));
            using(var hub=new RelayController(Path.Combine(dir,"state"),s=>new Connection("local-fixture","fixture"),()=>cli,()=>null,s=>null,http,null,null,()=>cli))
            {
                hub.Store.Put(p);
                using(var view=new RelayWorkbench(hub))
                {
                    view.Show();Application.DoEvents();
                    InDialog<RelayReviewForm>(()=>Btn(view,"繼續交接").PerformClick(),dialog=>{
                        var shortcut=(Button)dialog.Controls.Find("HandoffNativeShortcut",true)[0];
                        Until(()=>shortcut.Visible && shortcut.Enabled,"partner is directly visible on the first Codex handoff");
                        shortcut.PerformClick();var ok=(Button)dialog.Controls.Find("HandoffConfirm",true)[0];
                        Until(()=>ok.Enabled && dialog.CardSelection!=null && dialog.CardSelection.Request.Target==Services.Antigravity,"first native handoff offers the actual Antigravity packet");
                        var firstModel=(Button)dialog.Controls.Find("HandoffModel",true)[0];
                        InDialog<CardModelDialog>(firstModel.PerformClick,d=>{
                            Until(()=>d.Controls.Find("ModelUseSuggestion",true)[0].Enabled,"first handoff reads CLI recommendations");
                            ((Button)d.Controls.Find("ModelUseSuggestion",true)[0]).PerformClick();((Button)d.Controls.Find("ModelApply",true)[0]).PerformClick();
                        });
                        Until(()=>ok.Enabled && dialog.CardSelection!=null && dialog.CardSelection.Request.Model=="gemini-sample-high","model from the initial picker reaches the approved request");
                        ok.PerformClick();
                    });
                    var card=(TaskCardView)view.Controls.Find("TaskCardView",true)[0];
                    var history=(CardConversation)card.Controls.Find("CardHistory",true)[0];
                    var codex=(RadioButton)card.Controls.Find("TargetCodex",true)[0];
                    var agy=(RadioButton)card.Controls.Find("TargetAntigravity",true)[0];
                    var deep=(RadioButton)card.Controls.Find("TargetDeepSeek",true)[0];
                    var route=card.Controls.Find("CardDirection",true)[0];
                    var composer=(TextBox)card.Controls.Find("CardMessage",true)[0];
                    var kind=(ComboBox)card.Controls.Find("CardKind",true)[0];
                    var send=(Button)card.Controls.Find("CardSend",true)[0];
                    var more=(Button)card.Controls.Find("CardMore",true)[0];
                    Until(()=>card.Visible && !hub.Busy(p.Id) && history.Transcript.Contains("已更新月報") && agy.Checked && codex.Enabled && deep.Enabled,"native first handoff lands on the same card");
                    deep.PerformClick();kind.SelectedIndex=1;
                    var model=(Button)card.Controls.Find("CardModel",true)[0];
                    InDialog<CardModelDialog>(model.PerformClick,d=>{
                        Until(()=>d.Controls.Find("ModelUseSuggestion",true)[0].Enabled,"DeepSeek picker shows a suggestion");
                        ((Button)d.Controls.Find("ModelUseSuggestion",true)[0]).PerformClick();
                        Check(d.Controls.Find("ModelPricing",true)[0].Text.Contains("deepseek-v4-pro"),"recommended model and estimated price are visible before confirming");
                        SaveDialogShot(d,shots,"QuotaDesk-2.26.0-models");((Button)d.Controls.Find("ModelApply",true)[0]).PerformClick();
                    });
                    Check(model.AccessibleDescription.Contains("deepseek-v4-pro") && http.Packets.Count==0,"choosing a model in the composer never dispatches");
                    agy.PerformClick();kind.SelectedIndex=0;
                    Check(!model.AccessibleDescription.Contains("deepseek-v4-pro"),"provider choices are independent");
                    var normal=view.Size;view.Size=view.MinimumSize;Application.DoEvents();
                    foreach(var choice in new[]{codex,agy,deep})
                        Check(choice.Visible && choice.Enabled && choice.Width>TextRenderer.MeasureText(choice.Text,choice.Font).Width &&
                            card.ClientRectangle.Contains(card.PointToClient(choice.PointToScreen(new System.Drawing.Point(choice.Width-2,choice.Height-2)))),"service option fits the compact window: "+choice.Text);
                    view.Size=normal;Application.DoEvents();
                    foreach(int dpi in new[]{120,144})
                    {
                        card.Arrange(dpi);Application.DoEvents();
                        var tray=card.Controls.Find("CardComposer",true)[0];
                        Check(history.Bottom<=tray.Top && codex.PointToScreen(System.Drawing.Point.Empty).Y<composer.PointToScreen(System.Drawing.Point.Empty).Y &&
                            new[]{(Control)codex,agy,deep,composer,kind,send}.All(c=>tray.RectangleToScreen(tray.ClientRectangle).Contains(c.RectangleToScreen(c.ClientRectangle))),
                            "tool selection, entry and submit fit together at DPI "+dpi);
                    }
                    using(var g=card.CreateGraphics())card.Arrange(g.DpiX);
                    more.PerformClick();Check(more.ContextMenuStrip.Visible && more.ContextMenuStrip.Items["CardOptions"].Available && more.ContextMenuStrip.Items["CardFlow"].Available,
                        "tools stay accessible from a single menu");more.ContextMenuStrip.Close();
                    codex.PerformClick();Check(route.Text.Contains("Antigravity  →  Codex") && send.Enabled && send.Text=="預覽交接","clicking Codex shows the exact direction and permits the visible goal as instruction");
                    InDialog<CardConfirmDialog>(send.PerformClick,d=>{
                        Check(((CardTransferSummary)d.Controls.Find("CardSummary",true)[0]).SummaryText.Contains(p.Goal) && !d.Controls.Find("CardDoc",true)[0].Visible,"empty cross-tool composition carries the goal into a local summary");
                        ((Button)d.Controls.Find("CardPreviewBack",true)[0]).PerformClick();
                    });
                    Check(hub.Cards.Read(p).Turns.Count==1 && http.Packets.Count==0,"return from a preview never starts a provider");
                    composer.Text="這 21 件是怎麼算出來的？";File.WriteAllText(nativeFile,"產品組 12 件，加上營運組 9 件，共 21 件。");
                    Until(()=>view.Enabled && send.CanSelect && send.Enabled,"composer re-enabled after returning from the first preview");
                    InDialog<CardConfirmDialog>(send.PerformClick,d=>((Button)d.Controls.Find("ConfirmCardTurn",true)[0]).PerformClick());
                    Until(()=>!hub.Busy(p.Id) && agy.Enabled && codex.Checked && history.Transcript.Contains("共 21 件"),"Antigravity directly hands a question to Codex");
                    agy.PerformClick();kind.SelectedIndex=1;composer.Text="把兩組的明細補進月報。";
                    Descendants(history).OfType<VScrollBar>().Single().Value=0;Application.DoEvents();
                    Check(history.Controls.Find("ConversationDay",true).Length==1 && history.Controls.Find("ReplyDraft",true).Length==1 && !card.Controls.Find("CardContext",true)[0].Visible,
                        "one day marker, a draft on its own reply and no duplicate global action");
                    var draftLink=history.Controls.Find("ReplyDraft",true).Single();var timeLabel=draftLink.Parent.Controls["Time"];
                    var replyBody=draftLink.Parent.Controls["MessageText"];
                    var timeSize=TextRenderer.MeasureText(timeLabel.Text,timeLabel.Font,new System.Drawing.Size(timeLabel.Width,int.MaxValue),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.TextBoxControl);
                    Check(timeLabel.Size.Height>=timeSize.Height && timeLabel.Bottom<=replyBody.Top && replyBody.Bottom<=draftLink.Top &&
                        draftLink.Parent.ClientRectangle.Contains(draftLink.Bounds) && draftLink.Width>=TextRenderer.MeasureText(draftLink.Text,draftLink.Font).Width,
                        "timestamp and body are fully above the readable draft footer on Windows");
                    SaveDialogShot(view,shots,"QuotaDesk-2.26.0-task");
                    CaptureDarkCard(hub,shots,composer.Text,history.Transcript);
                    File.WriteAllText(nativeFile,EditText(p.Files[0],"數字待核對。","產品 12 件、營運 9 件。"));
                    InDialog<CardConfirmDialog>(send.PerformClick,d=>{
                        Check(d.Controls.Find("ConfirmDirection",true)[0].Text.Contains("Codex  →  Antigravity") && ((CardTransferSummary)d.Controls.Find("CardSummary",true)[0]).SummaryText.Contains(p.Files[0]) && ((CardTransferSummary)d.Controls.Find("CardSummary",true)[0]).SummaryText.Contains("最近 2 筆任務紀錄") && ((CardTransferSummary)d.Controls.Find("CardSummary",true)[0]).SummaryText.Contains("目前草稿"),"approval names both endpoints, history, pending draft and selected files");
                        Check(d.Controls.Find("ConfirmLogoCodex",true).Length==1 && d.Controls.Find("ConfirmLogoAntigravity",true).Length==1,"approval has both actual route marks");
                        var detail=(Button)d.Controls.Find("CardPreviewDetails",true)[0];
                        detail.PerformClick();
                        var raw=d.Controls.Find("CardDoc",true)[0];Check(raw.Visible && raw.Text.Contains(RelayRunner.HandoffInstruction) && raw.Text.Contains("目前草稿") && raw.Text.Contains(ExampleThread),"one detail toggle shows actual instructions, draft and bound session");
                        detail.PerformClick();SaveDialogShot(d,shots,"QuotaDesk-2.26.0-approval");
                        ((Button)d.Controls.Find("ConfirmCardTurn",true)[0]).PerformClick();
                    });
                    Until(()=>!hub.Busy(p.Id) && agy.Checked && deep.Enabled && codex.Enabled && history.Transcript.Contains("已更新月報 · 產品 12 件、營運 9 件。"),"Codex directly hands the same draft back to Antigravity");
                    Check(http.Packets.Count==0 && hub.Cards.Read(p).Turns.Take(3).All(t=>t.Source!=Services.DeepSeek && t.Target!=Services.DeepSeek),
                        "the native round trip never calls DeepSeek");
                    codex.PerformClick();kind.SelectedIndex=0;composer.Focus();
                    var turns=hub.Cards.Read(p).Turns;var first=turns[0].Revision;var latest=turns[2].Revision;
                    Check(first!=null && latest!=null && first!=latest,"successive edits persist their own revision");
                    var bottom=Descendants(history).OfType<VScrollBar>().Single();bottom.Value=Math.Max(0,bottom.Maximum-bottom.LargeChange+1);Application.DoEvents();
                    InDialog<CardVersionDialog>(()=>Descendants(history).OfType<Button>().Single(b=>(string)b.Tag==latest).PerformClick(),d=>{
                        Check(d.Controls.Find("CardVersionDiff",true)[0].Text.Contains("+產品 12 件"),"contextual draft comparison shows the real change");
                        d.Close();
                    });
                    var scroll=Descendants(history).OfType<VScrollBar>().Single();scroll.Value=0;Application.DoEvents();
                    InDialog<CardVersionDialog>(()=>Descendants(history).OfType<Button>().Single(b=>(string)b.Tag==first).PerformClick(),d=>{
                        Check(d.Controls.Find("CardVersionDiff",true)[0].Text.Contains("21 件") && !d.Controls.Find("ReviewCurrentVersion",true)[0].Enabled,
                            "opening the first reply shows its older draft without offering to apply a different draft");d.Close();
                    });
                    Check(scroll.Value==0,"re-reading an older draft keeps the reading position");
                    deep.PerformClick();composer.Text="請核對這份草稿。";
                    InDialog<CardConfirmDialog>(send.PerformClick,d=>((Button)d.Controls.Find("ConfirmCardTurn",true)[0]).PerformClick());
                    Until(()=>!hub.Busy(p.Id) && deep.Checked && agy.Enabled && history.Transcript.Contains(http.Answer),"DeepSeek remains reachable in the same selector");
                    agy.PerformClick();composer.Text="再說明一次這些數字的來源。";File.WriteAllText(nativeFile,"來源是結案統計。");
                    InDialog<CardConfirmDialog>(send.PerformClick,d=>((Button)d.Controls.Find("ConfirmCardTurn",true)[0]).PerformClick());
                    Until(()=>!hub.Busy(p.Id) && agy.Checked && history.Transcript.Contains("來源是結案統計。"),"DeepSeek directly hands back to Antigravity");
                    Check(http.Packets.Count==1 && File.ReadAllText(Path.Combine(p.Root,p.Files[0])).Contains("18 件"),"only the explicit API turn is billed and original files stay untouched");view.Close();
                }
            }
        }
    }
}
