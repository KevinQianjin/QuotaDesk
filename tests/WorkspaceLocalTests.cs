using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private static void WorkspaceWrites(string temp)
        {
            string dir=Directory.CreateDirectory(Path.Combine(temp,"folder-writes")).FullName;
            var p=FlowProject(dir);var api=new CardApiFixture{Answer="本輪已處理。"};string cli=ExampleCli(dir,p.Root,"card");
            var fixtures=Path.GetDirectoryName(cli);File.WriteAllText(Path.Combine(fixtures,"card-reply"),"本輪已處理。");File.WriteAllText(Path.Combine(fixtures,"native-file"),"fixture");
            using(var hub=new RelayController(Path.Combine(dir,"state"),s=>new Connection("fixture","local"),()=>cli,()=>null,s=>null,api,null,null,()=>cli))
            {
                hub.Store.Put(p);string active=Directory.CreateDirectory(Path.Combine(dir,"我選的專案")).FullName;
                hub.Documents.SetWorkFolder(p,active);p=hub.Store.Get(p.Id);
                foreach(var service in new[]{Services.Codex,Services.Antigravity})
                {
                    var seat=new[]{new DiscussionSeat{Service=service}};
                    var plan=hub.PreviewDiscussion(p.Id,"請在本機工作",seat,1,false,null,null,null,true,false,null,true,null,true);
                    Check(plan.LocalWriter(0) && plan.WorkFolder==active && !plan.Instruction(0).Contains("Do not edit"),service+" normal workspace exposes real folder tools");
                    hub.RunWorkspace(plan,plan.Switching).GetAwaiter().GetResult();
                    string output=Path.Combine(active,service==Services.Codex?"native-codex.txt":"native-agy.txt");
                    Check(File.ReadAllText(output).Contains(service) && !File.Exists(Path.Combine(p.Root,Path.GetFileName(output))),service+" protocol fixture writes in the chosen folder");
                }
                var locked=Path.Combine(fixtures,"readonly-policy");File.WriteAllText(locked,"readOnly");
                File.WriteAllText(Path.Combine(fixtures,"card-reply"),"[CREATE_LOCAL_DOCUMENT]\n"+RelayJson.Encode(new {name="由程式儲存.md",content="測試正文",blank=false}));
                var limited=hub.PreviewDiscussion(p.Id,"將結論做成文件",new[]{new DiscussionSeat{Service=Services.Codex}},1,false,null,null,null,true,false,null,true,null,true);
                hub.RunWorkspace(limited,limited.Switching).GetAwaiter().GetResult();Check(File.ReadAllText(Path.Combine(active,"由程式儲存.md"))=="測試正文","Codex on a read-only Windows policy can deliver a document through QuotaDesk");File.Delete(locked);
                var deep=new[]{new DiscussionSeat{Service=Services.DeepSeek}};
                api.Answer="[CREATE_LOCAL_DOCUMENT]\n"+RelayJson.Encode(new {name="接續工作.md",content="第一段\n\n第二段",blank=false});
                var third=hub.PreviewDiscussion(p.Id,"接著幫我做就好",deep,1,false,null,null,null,true,false,null,true,null,true);
                hub.RunWorkspace(third,third.Switching).GetAwaiter().GetResult();
                Check(api.Requests.Count==1 && File.ReadAllText(Path.Combine(active,"接續工作.md"))=="第一段\n\n第二段","DeepSeek can create a document in ordinary conversation through the local writer");
                Reject(()=>hub.Documents.CreateFromAction(p,active,RelayJson.Encode(new {name="../outside.txt",content="x",blank=false}),null),"a document action is limited to a filename inside the chosen directory");
                var changed=hub.PreviewDiscussion(p.Id,"接著做",deep,1,false,null,null,null,true,false,null,true,null,true);
                hub.Documents.SetWorkFolder(p,dir);
                Reject(()=>hub.RunWorkspace(changed,true).GetAwaiter().GetResult(),"an already reviewed plan cannot silently write to a different folder");
                p=hub.Store.Get(p.Id);
                string requested=Path.Combine(dir,"拒絕不是正文.docx");api.Answer="這則回覆無法建立附件。可以在 Word 選擇新增。";
                var refusal=hub.PreviewDiscussion(p.Id,"幫我做一份 Word",deep,1,false,null,null,null,true,true,null,true,requested,true);
                hub.RunWorkspace(refusal,refusal.Switching).GetAwaiter().GetResult();
                Check(!File.Exists(requested) && hub.Cards.Read(p).Turns.Last().Note.Contains("等待補充"),"a model's file refusal is never written as the document body");
            }
        }
        private static void FollowupAndReading(string temp,string shots)
        {
            string dir=Directory.CreateDirectory(Path.Combine(temp,"empty-followup")).FullName;var p=FlowProject(dir);p.Files=new string[0];p.GroupWorkspace=true;
            var web=new CardApiFixture();string source="文章的第一段\n"+string.Join("\n",Enumerable.Range(1,2600).Select(i=>"第 "+i+" 段。這是核對全文的工作記錄和後續執行說明。"))+"\n這是最後一段的核對標記。";
            using(var hub=new RelayController(Path.Combine(dir,"data"),s=>null,()=>null,()=>null,s=>null,web))
            using(var group=new GroupWorkspace(hub,null))
            {
                hub.Store.Put(p);hub.Store.Index.LastGroupProject=p.Id;
                var state=hub.Cards.Read(p);state.Group=new GroupSettings{Single=true,Solo=new DiscussionSeat{Service=Services.DeepSeek}};
                for(int i=0;i<17;i++)state.Turns.Add(new CardTurn{Id=Guid.NewGuid().ToString("N"),Target=Services.Codex,Message="早期問題 "+i,Reply="早期回覆 "+i,State="已完成",Time=DateTime.UtcNow.AddMinutes(i-30).Ticks});
                state.Turns.Add(new CardTurn{Id=Guid.NewGuid().ToString("N"),Target=Services.Codex,Message="日記",Reply=source,State="已完成",Time=DateTime.UtcNow.AddMinutes(-3).Ticks});
                var longId=state.Turns.Last().Id;
                state.Turns.Add(new CardTurn{Id=Guid.NewGuid().ToString("N"),Target=Services.Codex,Message="幫我做一個Word",Reply="內容要寫什麼？",State="已完成",Time=DateTime.UtcNow.AddMinutes(-2).Ticks});
                state.Turns.Add(new CardTurn{Id=Guid.NewGuid().ToString("N"),Target=Services.Codex,Message="空白的",Reply="這則回覆無法建立附件。",State="已完成",Time=DateTime.UtcNow.AddMinutes(-1).Ticks});
                state.Turns.Add(new CardTurn{Id=Guid.NewGuid().ToString("N"),Target=Services.Codex,Message="為什麼無法建立",Reply="目前的工作環境是唯讀的。",State="已完成",Time=DateTime.UtcNow.Ticks});
                hub.Cards.Save(state);group.Show();Application.DoEvents();
                var input=(TextBox)group.Controls.Find("GroupInput",true).Single();var send=(Button)group.Controls.Find("GroupStart",true).Single();
                // Large histories are read asynchronously. Wait for the same local action before clicking.
                input.Text="空白的";Until(()=>send.Enabled && send.Text=="建立空白文件","short follow-up in a legacy read-only conversation bypasses the model and payment confirmation");send.PerformClick();
                var pages=(SegmentedBar)group.Controls.Find("WorkView",true).Single();Until(()=>pages.SelectedIndex==0 && hub.Documents.List(p).Count==1 && group.Controls.Find("OpenTurnFile",true).Length>0,"the normal follow-up keeps the blank Word accessible from the conversation");
                var blank=hub.Documents.List(p).Single().Path;
                Check(blank.EndsWith("空白文件.docx") && RelayFiles.Content(blank,true)=="" && web.Requests.Count==0,"blank Word on disk has no refusal, placeholder or model calls");
                if(!string.IsNullOrEmpty(shots)){Directory.CreateDirectory(shots);File.Copy(blank,Path.Combine(shots,"blank-check.docx"),true);}
                pages.SelectedIndex=2;Application.DoEvents();var addBlank=(Button)group.Controls.Find("NewBlankDocument",true).Single();Until(()=>addBlank.Enabled,"Files action is ready");addBlank.PerformClick();Until(()=>addBlank.Enabled && hub.Documents.List(p).Count==2,"Files button creates a second unique blank without setup");Application.DoEvents();
                pages.SelectedIndex=0;input.Text="幫我建立「備忘錄」.txt，內容如下：第一行\n第二行";send.PerformClick();Until(()=>pages.SelectedIndex==0 && hub.Documents.List(p).Count==3,"supplied text can be written directly");
                Check(File.ReadAllText(hub.Documents.List(p).First().Path)=="第一行"+Environment.NewLine+"第二行" && web.Requests.Count==0,"verbatim local save never invokes a provider");
                pages.SelectedIndex=0;var older=(Button)group.Controls.Find("EarlierTurns",true).Single();Check(older.Visible,"a long conversation offers earlier turns");
                while(older.Visible)older.PerformClick();
                Check(group.Controls.Find("MessageText",true).Any(b=>b.Text.Contains("早期問題 0")),"earliest turns are available on demand");
                var record=hub.Cards.Read(p,false);var full=record.Turns.Single(t=>t.Id==longId);
                Check(full.ReplyHash!=null && full.Reply.Length<source.Length,"long reply uses the sidecar path from older versions");
                var scroll=group.Controls.Find("CardHistory",true).Single().Controls.OfType<VScrollBar>().Single();scroll.Value=Math.Max(0,scroll.Maximum-scroll.LargeChange+1);
                var tail=new CardTurn{Id=Guid.NewGuid().ToString("N"),Target=Services.Codex,Time=DateTime.UtcNow.Ticks,Message="閱讀原稿",Reply=source,State="已完成"};
                record.Turns.Add(tail);hub.Cards.Save(record);
                Until(()=>group.Controls.Find("ReadArticle",true).OfType<Button>().Any(b=>object.Equals(b.Tag,tail.Id)),"latest long answer exposes the actual reading action");
                var readFull=group.Controls.Find("ReadArticle",true).OfType<Button>().Single(b=>object.Equals(b.Tag,tail.Id));
                InDialog<DocumentReader>(readFull.PerformClick,r=>{
                    var body=(RichTextBox)r.Controls.Find("ReadingArticle",true).Single();
                    Check(ReplyDocument.Normalize(body.Text)==source,"independent reader contains every paragraph of the actual long answer");
                    ((Button)r.Controls.Find("ReaderEdge",true).Single()).PerformClick();Check(body.SelectionStart==body.TextLength,"end command reaches the last character");
                    SaveDialogShot(r,shots,"QuotaDesk-2.27.0-fulltext");
                    ((Button)r.Controls.Find("ReaderCopy",true).Single()).PerformClick();Check(ReplyDocument.Normalize(Clipboard.GetText())==source,"copy full includes the final Unicode paragraph");r.Close();
                });
                float dpi;using(var g=group.CreateGraphics())dpi=g.DpiX/96f;
                var layout=group.Controls.OfType<TableLayoutPanel>().Single();var wide=new Size((int)(1260*dpi),(int)(780*dpi));group.ClientSize=wide;Application.DoEvents();
                if(layout.Width<wide.Width){layout.Dock=DockStyle.None;layout.Size=wide;Application.DoEvents();}
                var paper=group.Controls.Find("WorkspaceCanvas",true).Single();Check(paper.Width>layout.Width*.9,"wide workspace reserves the width for the conversation");
                layout.Dock=DockStyle.Fill;
                group.ClientSize=new Size((int)(700*dpi),(int)(560*dpi));Application.DoEvents();
                Check(paper.Width>layout.Width*.9,"narrow workspace keeps a single reading column");group.Close();
            }
        }
    }
}
