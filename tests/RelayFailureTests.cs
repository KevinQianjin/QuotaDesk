using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private static void HandoffFailureRules(string temp)
        {
            string original="保留\nfirst\r\nsecond\r\n末尾";
            Check(RelayText.ReplaceUnique(original,"first\nsecond","a\nb")=="保留\na\r\nb\r\n末尾","Windows multiline patches preserve surrounding mixed line endings");
            Check(RelayText.ReplaceUnique("one\ntwo\n","one\r\ntwo","a\r\nb")=="a\nb\n","LF originals retain LF even with CRLF in the reply");
            Reject(()=>RelayText.ReplaceUnique("a\r\nb\na\nb","a\nb","x"),"equivalent matches in different line endings remain ambiguous");
            Reject(()=>RelayText.ReplaceUnique("ababa","aba","x"),"overlapping matches remain ambiguous");
            Reject(()=>RelayText.ReplaceUnique("a  b","a b","x"),"spacing differences are not silently accepted");
            string dir=Directory.CreateDirectory(Path.Combine(temp,"relay-failure")).FullName;
            var project=Project(dir);project.Auto=true;project.Apply=false;project.Verify=project.Reproduce=null;
            project.Rates.RemoveAll(r=>r.Service!=Services.DeepSeek);
            string source=Path.Combine(project.Root,"work.txt");File.WriteAllText(source,original);
            var meter=new MeterTransport();
            using(var hub=new RelayController(Path.Combine(dir,"state"),s=>new Connection("fixture","fixture"),()=>null,()=>null,s=>null,meter))
            {
                hub.Store.Put(project);RelayController.Snapshot(project,hub.Store);
                Action run=()=>hub.Runner.Run(project,RelayFiles.Packet(project,hub.Store),"test",CancellationToken.None).GetAwaiter().GetResult();
                meter.Text="an invalid answer with PRIVATE_FIXTURE_TEXT";Reject(run,"invalid model JSON rejected");
                var r=hub.Store.Entries(project.Job).Last();
                Check(r.Status=="失敗" && r.Cost>0 && r.Detail.Contains("JSON") && !r.Detail.Contains("PRIVATE_FIXTURE_TEXT") &&
                    !hub.Store.Get(project.Id).Progress.Contains("PRIVATE_FIXTURE_TEXT"),"specific parse failure saved without raw model content");
                meter.FinishReason="length";meter.Text="{";
                Reject(run,"reported output limit stops an incomplete revision");
                r=hub.Store.Entries(project.Job).Last();
                Check(r.Reason.Contains("輸出上限") && !File.Exists(hub.Runner.Manifest(project)),"explicit truncation recorded and incomplete draft discarded");
                meter.FinishReason="stop";meter.Text=RelayJson.Encode(new {files=new object[0]});
                Reject(run,"empty edit list has its own reason");
                var last=hub.Store.Entries(project.Job).Last();
                Check(last.Detail.Contains("沒有列出") && last.Error==r.Error && meter.Calls==3 && File.ReadAllText(source)==original,"three failures retain cost and leave the original intact");
                Reject(run,"existing three-failure limit holds across detailed diagnostics");
                Check(meter.Calls==3,"blocked retry made no network request");
                hub.Store.Resolve(last,null);var seen=hub.Store.Entries(project.Job).Last();
                Check(seen.Failed && seen.StatusLabel.Contains("失敗") && seen.Detail==last.Detail && seen.Cost==last.Cost,"acknowledgment preserves the failure reason and cost");
                meter.Text=RelayJson.Encode(new {files=new[]{new {path="work.txt",before="first\nsecond",after="edited\nlines"}}});
                run();
                var draft=RelayJson.Load<RelayDraft>(hub.Runner.Manifest(project));
                Check(File.ReadAllText(Path.Combine(draft.Folder,"work.txt"))==original.Replace("first\r\nsecond","edited\r\nlines") &&
                    File.ReadAllText(source)==original && meter.Calls==4,"normal handoff accepts Windows line endings only in its working copy");
                hub.Runner.Discard(project);
                var stale=hub.Store.Get(project.Id).Copy();
                hub.Pause(project.Id);
                Check(!hub.Store.Get(project.Id).Paid && !hub.Store.Get(project.Id).Auto && !hub.Store.Get(project.Id).AllowGateway,"pause disables all paid entry points for the selected job");
                Reject(()=>hub.AcceptReview(stale),"an already open review cannot undo a pause");
                Reject(()=>hub.Store.Reserve(stale,stale.Rates[0],"QuotaDesk","接手修訂",10,10),"pausing forbids a new reservation");
                var reloaded=new RelayStore(hub.Store.Home);
                Check(!reloaded.Get(project.Id).Paid && reloaded.Get(project.Id).PausedAt>0 && reloaded.Entries(project.Job).Count==4,"pause, previous charges and diagnostics survive restart");
            }
        }

        private static void HandoffLedgerUi(string temp,string screenshots)
        {
            string dir=Directory.CreateDirectory(Path.Combine(temp,"legacy-ledger")).FullName;
            var p=Project(dir);p.Name="整理月底報告";p.Goal="核對報告數字";p.SourceStopped=true;p.Auto=true;
            p.Rates.RemoveAll(r=>r.Service!=Services.DeepSeek);
            File.WriteAllText(Path.Combine(p.Root,"work.txt"),"核對報告");
            var meter=new MeterTransport();
            using(var hub=new RelayController(Path.Combine(dir,"state"),s=>new Connection("example","fixture"),()=>null,()=>null,s=>null,meter))
            {
                hub.Store.Put(p);Directory.CreateDirectory(hub.Store.JobDir(p.Job));
                var time=DateTime.UtcNow.AddMinutes(-5);
                int i=0;
                foreach(decimal amount in new[]{.20m,.16m,.12m})
                {
                    // This data predates receipt.Detail and the pause timestamp.
                    var id=Guid.NewGuid().ToString("N");
                    RelayJson.Save(Path.Combine(hub.Store.JobDir(p.Job),id+".receipt"),new {Id=id,Project=p.Id,Job=p.Job,
                        Source="QuotaDesk",Step="接手修訂",Service=Services.DeepSeek,Model="deep-fixture",Time=time.AddMinutes(i).Ticks,
                        Cost=amount,Reserved=.5m,Currency="CNY",Status=i==0?"已處理":"失敗",Error="修訂無法驗證",Attempt=i+1});
                    i++;
                }
                var rows=hub.Store.Entries(p.Job);
                Check(rows[0].StatusLabel=="失敗（已標記處理）" && rows[0].Reason.Contains("沒有保存詳細原因") && RelayStore.Held(rows)==.48m,"old receipt data is readable with an explicit limit on historical diagnosis");
                using(var home=new RelayWorkbench(hub))
                {
                    home.Show();Application.DoEvents();
                    Check(home.Controls.Find("HomeFailure",true)[0].Visible && home.Controls.Find("HomePausePaid",true)[0].Visible &&
                        HasText(home,"0.48 / 預算 5.00 CNY"),"the simple page shows the cost and actions for a failed handoff");
                    Btn(home,"查看交接流程").PerformClick();
                    var board=(RelayFlowBoard)home.Controls.Find("WorkflowBoard",true).Single();
                    Check(HasText(board,"舊版交接帳目") && HasText(board,"0.12 CNY") && !HasText(board,"草稿待確認"),"legacy receipts remain inspectable without inferred stages");
                    Btn(board,"返回工作").PerformClick();
                    InDialog<RelayReviewForm>(()=>Btn(home,"繼續交接").PerformClick(),review=>{
                        var method=(ComboBox)review.Controls.Find("HandoffMethod",true)[0];
                        Until(()=>review.Controls.Find("HandoffConfirm",true)[0].Enabled,"free review after failed paid work");
                        Check(method.SelectedIndex==0 && review.Controls.Find("HandoffConfirm",true)[0].Text=="免費匯出","opening the same failed handoff defaults to free export");
                        Btn(review,"取消").PerformClick();
                    });
                    Btn(home,"進階設定").PerformClick();
                    var tabs=Descendants(home).OfType<TabControl>().Single();tabs.SelectedIndex=3;Application.DoEvents();
                    var ledger=Descendants(tabs.SelectedTab).OfType<ListBox>().Single();
                    Check(ledger.Items.Count==3 && HasText(tabs.SelectedTab,"預留 0.00 / 預算 5.00 CNY"),"settled failures have no current reservation");
                    ledger.SelectedIndex=2;
                    var back=(Button)home.Controls.Find("BackToHandoff",true)[0];
                    var pause=(Button)home.Controls.Find("LedgerPausePaid",true)[0];
                    Check(back.Visible && pause.Visible && back.PointToScreen(System.Drawing.Point.Empty).Y<ledger.PointToScreen(System.Drawing.Point.Empty).Y,"back and pause are available above the receipts");
                    SaveDialogShot(home,screenshots,"QuotaDesk-ledger");
                    pause.PerformClick();
                    Check(!hub.Store.Get(p.Id).Paid && !pause.Visible && hub.Store.Entries(p.Job).Sum(r=>r.Cost)==.48m,"pausing from the ledger immediately updates the actual job and leaves its total intact");
                    back.PerformClick();Application.DoEvents();
                    Check(!tabs.Visible && !home.Controls.Find("HomePausePaid",true)[0].Visible && HasText(home,"已暫停付費") && meter.Calls==0,"return from the ledger without a paid request");
                }
            }
        }
    }
}
