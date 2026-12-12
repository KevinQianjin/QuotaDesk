using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private static void DiscussionScenario(string temp)
        {
            string folder=Directory.CreateDirectory(Path.Combine(temp,"group-discussion")).FullName;
            var p=FlowProject(folder);p.Thread=ExampleThread;
            string exe=ExampleCli(folder,p.Root,"card"),fixtures=Path.GetDirectoryName(exe);
            File.WriteAllText(Path.Combine(fixtures,"card-reply"),"審閱發言。");
            var http=new CardApiFixture{Answer="API 完整發言。"};
            using(var hub=new RelayController(Path.Combine(folder,"state"),s=>new Connection("test-key","local"),()=>exe,()=>null,s=>null,http,null,null,()=>exe))
            {
                hub.Store.Put(p);KeepOfficial(hub,p);var owner=hub.Cards.Read(p).Owner;
                var seats=new[]{new DiscussionSeat{Service=Services.DeepSeek,Model="deepseek-flash"},
                    new DiscussionSeat{Service=Services.Antigravity,Model="gemini-sample-high"},new DiscussionSeat{Service=Services.Codex}};
                var plan=hub.PreviewDiscussion(p.Id,"是否應先做小規模試行？",seats,2,false);
                Check(plan.Calls==7 && plan.PaidCalls==3 && !plan.Body.Contains("18 件") && plan.Seats[1].Model==seats[1].Model,"preview exposes all calls including chair summary and shares only the topic by default");
                Check(hub.PreviewDiscussion(p.Id,"核對月報",seats,1,true).Body.Contains("18 件"),"project context only enters a discussion by opt-in");
                Check(http.Packets.Count==0 && hub.Cards.Read(p).Turns.Count==0,"preview spends nothing and writes no turn");
                Reject(()=>hub.PreviewDiscussion(p.Id,"題目",new[]{seats[0]},1,false),"discussion needs multiple participants");
                Reject(()=>hub.PreviewDiscussion(p.Id,"題目",new[]{seats[0],seats[0]},1,false),"duplicate models rejected");
                Reject(()=>hub.PreviewDiscussion(p.Id,"題目",seats,10,false),"unbounded round counts rejected");
                var changed=hub.PreviewDiscussion(p.Id,"題目",seats,1,false);changed.Seats[1].Model="different-model";
                Reject(()=>hub.RunDiscussion(changed).GetAwaiter().GetResult(),"consent binds all participating model IDs");
                hub.RunDiscussion(plan).GetAwaiter().GetResult();
                var state=hub.Cards.Read(p);var turns=state.Turns.Where(t=>t.Discussion==plan.Id).ToList();
                Check(turns.Count==7 && turns.All(t=>t.State=="已完成") && turns.Last().Phase=="討論總結" && turns.Count(t=>t.OpensDiscussion)==1,"bounded round robin ends in one chair summary");
                Check(turns.Select(t=>t.Target).SequenceEqual(new[]{Services.DeepSeek,Services.Antigravity,Services.Codex,Services.DeepSeek,Services.Antigravity,Services.Codex,Services.DeepSeek}),"turns are ordered across three official adapters");
                Check(http.Packets.Last().Contains("審閱發言。") && http.Packets.Last().Contains("API 完整發言。") && !http.Packets[0].Contains("18 件") &&
                    File.ReadAllText(Path.Combine(fixtures,"agy-inputs")).Contains("API 完整發言"),"later speakers receive previous visible contributions from other models");
                var lastCwd=File.ReadAllText(Path.Combine(fixtures,"last-rpc-cwd"));
                Check(!RelayCodex.SameDir(lastCwd,p.Root) && !Directory.Exists(lastCwd) && state.Owner==owner && state.CodexThread==ExampleThread && state.AgyThread==null,
                    "group sessions use a separate disposable workspace and preserve existing native conversations");
                Check(hub.Store.Entries(p.Job).Count(e=>e.Step=="模型討論")==3 && !hub.Discussing(p.Id),"only three confirmed paid seats are billed");
                Reject(()=>hub.RunDiscussion(plan).GetAwaiter().GetResult(),"a completed discussion approval cannot be replayed");
                var other=new[]{seats[0],new DiscussionSeat{Service=Services.DeepSeek,Model="deepseek-v4-pro"}};
                var same=hub.PreviewDiscussion(p.Id,"比較兩個方案",other,1,false);hub.RunDiscussion(same).GetAwaiter().GetResult();
                Check(http.Models.Skip(3).SequenceEqual(new[]{"deepseek-flash","deepseek-v4-pro","deepseek-flash"}),"two models from the same provider can debate as separate participants");
                int count=http.Packets.Count;
                var chair=new DiscussionSeat{Service=Services.DeepSeek,Model="deepseek-v4-pro"};
                var origin=new DiscussionSeat{Service=Services.Codex,Model="sample-pro"};var native=new[]{seats[2],seats[1]};
                var roundTrip=hub.PreviewDiscussion(p.Id,"檢視這則回覆",native,1,false,chair,"指定引用一段單模型回覆",origin);
                Check(roundTrip.PaidCalls==1 && roundTrip.Calls==3 && roundTrip.Speaker(2).Model==chair.Model && roundTrip.Body.Contains("指定引用"),"an outside model can summarize and its one paid call is shown");
                var staleChair=hub.PreviewDiscussion(p.Id,"題目",native,1,false,chair);staleChair.Summarizer.Model="deepseek-flash";
                Reject(()=>hub.RunDiscussion(staleChair).GetAwaiter().GetResult(),"changing only the summary model invalidates the original approval");
                http.Answer="獨立模型的總結："+new string('結',4500)+"全文結尾";hub.RunDiscussion(roundTrip).GetAwaiter().GetResult();
                var result=hub.Cards.Read(p).Turns.Last();
                Check(http.Models.Last()==chair.Model && http.Packets.Count==count+1 && result.ContinueTo==origin.Service && result.ContinueModel==origin.Model,
                    "summary dispatch is independent and remembers the originating single model");
                var follow=new CardRequest{Target=origin.Service,Model=origin.Model,SummaryTurnId=result.Id,Message="依共識繼續"};
                var next=hub.PreviewCard(p.Id,follow);Check(next.Body.Contains("跟進的討論總結") && next.Body.Contains("全文結尾") && next.Session==ExampleThread,"single follow-up carries the complete chosen summary and original bound session");
                hub.SendCard(next).GetAwaiter().GetResult();Check(hub.Cards.Read(p).Turns.Last().Discussion==null && http.Packets.Count==count+1,"returning to single mode executes exactly one requested turn");
                count=http.Packets.Count;
                http.Answer="[STOP_DISCUSSION] 本議題無法繼續。";
                Reject(()=>hub.RunDiscussion(hub.PreviewDiscussion(p.Id,"停止標記",other,2,false)).GetAwaiter().GetResult(),"a participant can decline the topic and end the deliberation");
                Check(http.Packets.Count==count+1 && hub.Cards.Read(p).Turns.Last().Note.Contains("參與者要求結束"),"declined prompts never advance to another speaker");
                http.Answer="測試";http.Refusal="declined";count=http.Packets.Count;
                Reject(()=>hub.RunDiscussion(hub.PreviewDiscussion(p.Id,"平台明確拒絕",other,2,false)).GetAwaiter().GetResult(),"a structured provider refusal ends the discussion even if other content is present");
                Check(http.Packets.Count==count+1 && hub.Cards.Read(p).Turns.Last().Note.Contains("內容政策"),"provider refusal never dispatches the same topic to the next model");
                http.Refusal=null;count=http.Packets.Count;http.Code=(HttpStatusCode)429;
                var fail=hub.PreviewDiscussion(p.Id,"一次失敗",other,2,false);
                Reject(()=>hub.RunDiscussion(fail).GetAwaiter().GetResult(),"rate limit stops the whole group");
                Check(http.Packets.Count==count+1 && hub.Cards.Read(p).Turns.Last().State=="需處理","429 never rotates participants or resends");
                http.Code=HttpStatusCode.OK;count=http.Packets.Count;var gate=new TaskCompletionSource<bool>();http.Wait=gate;
                var stopped=hub.PreviewDiscussion(p.Id,"中途停止",other,3,false);var run=hub.RunDiscussion(stopped);
                Check(SpinWait.SpinUntil(()=>{lock(http.Packets)return http.Packets.Count>count;},4500),"a discussion is live before stop");
                hub.StopDiscussion(p.Id,p.Job);
                try{Reject(()=>run.GetAwaiter().GetResult(),"cancelled discussion exits");}finally{gate.TrySetResult(true);}
                Check(http.Packets.Count==count+1 && !hub.Discussing(p.Id) && hub.Cards.Read(p).Turns.Last().State=="已停止","stop prevents all remaining turns and summary");
            }
        }

        private static void DiscussionDesktop(string temp,string shots)
        {
            string folder=Directory.CreateDirectory(Path.Combine(temp,"discussion-desktop")).FullName;
            var p=FlowProject(folder);var http=new CardApiFixture();string exe=ExampleCli(folder,p.Root,"card");
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(exe),"card-reply"),"先做小規模試行。");
            using(var hub=new RelayController(Path.Combine(folder,"state"),s=>new Connection("test-key","local"),()=>exe,()=>null,s=>null,http,null,null,()=>exe))
            using(var form=new Form{ClientSize=new System.Drawing.Size(810,570)})
            using(var view=new TaskCardView(hub,()=>{},()=>{},()=>{},null))
            {
                hub.Store.Put(p);form.Controls.Add(view);form.Show();view.Open(p.Id,null);Application.DoEvents();
                var open=(Button)view.Controls.Find("CardDiscussion",true)[0];var history=(CardConversation)view.Controls.Find("CardHistory",true)[0];
                // Modal previews are sequential; schedule the second interaction independently of the first dialog.
                using(var tick=new System.Windows.Forms.Timer{Interval=50})
                {
                    bool confirmed=false;Exception error=null;
                    tick.Tick+=(s,e)=>{
                        var confirm=Application.OpenForms.OfType<DiscussionConfirmDialog>().FirstOrDefault();if(confirm==null)return;
                        tick.Stop();
                        try
                        {
                            Check(confirm.Controls.Find("DiscussionSchedule",true)[0].Text.Contains("最多 3 次呼叫") && http.Packets.Count==0,"schedule and account costs shown before the first call");
                            Check(!confirm.Controls.Find("DiscussionPacket",true)[0].Text.Contains("18 件"),"default shared preview omits project files");
                            ((Button)confirm.Controls.Find("DiscussionStart",true)[0]).PerformClick();confirmed=true;
                        }
                        catch(Exception ex){error=ex;confirm.Close();}
                    };tick.Start();
                    InDialog<DiscussionSetupDialog>(open.PerformClick,d=>{
                        ((TextBox)d.Controls.Find("DiscussionTopic",true)[0]).Text="新功能應先公開測試，還是先做小規模試行？";
                        Check(d.Controls.Find("DiscussionCount",true)[0].Text.Contains("3 次"),"setup shows turn count and optional third seat");
                        ((ComboBox)d.Controls.Find("DiscussionChair",true)[0]).SelectedItem=Services.DeepSeek;
                        InDialog<CardModelDialog>(((Button)d.Controls.Find("DiscussionChairModel",true)[0]).PerformClick,picker=>{
                            var list=(ComboBox)picker.Controls.Find("ModelChoices",true)[0];
                            Until(()=>list.Items.Count>2,"summary seat reads its own model catalogue");
                            list.SelectedItem=list.Items.Cast<object>().OfType<CardModel>().Single(m=>m.Id=="deepseek-v4-pro");
                            ((Button)picker.Controls.Find("ModelApply",true)[0]).PerformClick();
                        });
                        SaveDialogShot(d,shots,"QuotaDesk-2.27.0-discussion");((Button)d.Controls.Find("DiscussionPreview",true)[0]).PerformClick();
                    });
                    Until(()=>error!=null || (confirmed && !hub.Busy(p.Id) && history.Transcript.Contains("討論總結") && history.Controls.Find("FollowDiscussion",true).Length>0),"live conversation ends with a visible summary");
                    if(error!=null)throw error;
                    Check(open.Text=="模型討論" && hub.Cards.Read(p).Turns.Count==3 && http.Models.SequenceEqual(new[]{"deepseek-v4-pro"}),"UI runs two CLI participants and an independently chosen paid summarizer");
                    ((Button)history.Controls.Find("FollowDiscussion",true)[0]).PerformClick();
                    var composer=(TextBox)view.Controls.Find("CardMessage",true)[0];composer.Text="請依共識繼續。";
                    Check(((RadioButton)view.Controls.Find("TargetCodex",true)[0]).Checked && view.Controls.Find("CardHint",true)[0].Text.Contains("總結"),"follow action selects the originating single model and attaches the summary");
                    InDialog<CardConfirmDialog>(((Button)view.Controls.Find("CardSend",true)[0]).PerformClick,d=>{
                        ((Button)d.Controls.Find("CardPreviewDetails",true)[0]).PerformClick();
                        Check(d.Controls.Find("CardDoc",true)[0].Text.Contains("跟進的討論總結"),"attached summary appears in single-turn preview before sending");
                        ((Button)d.Controls.Find("ConfirmCardTurn",true)[0]).PerformClick();
                    });
                    Until(()=>open.Enabled && !hub.Busy(p.Id) && hub.Cards.Read(p).Turns.Count==4 && hub.Cards.Read(p).Turns.Last().State=="已完成","single model continues working on the same card");
                    InDialog<DiscussionSetupDialog>(open.PerformClick,d=>{
                        Check(d.Controls.Find("DiscussionQuote",true)[0].Visible && !((CheckBox)d.Controls.Find("DiscussionQuote",true)[0]).Checked,"new debate from single mode can explicitly include the latest answer");
                        ((Button)d.Controls.Find("DiscussionCancel",true)[0]).PerformClick();
                    });
                    Check(http.Packets.Count==1 && hub.Cards.Read(p).Turns.Count==4,"opening another discussion does not send anything");
                }
            }
        }
    }
}
