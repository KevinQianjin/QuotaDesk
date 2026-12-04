using System;
using System.Collections.Concurrent;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        // A locally gated SSE response lets the real client/UI observe bytes before completion.
        private sealed class WorkflowStream : Stream
        {
            private readonly BlockingCollection<byte[]> chunks=new BlockingCollection<byte[]>();
            private byte[] current;private int offset;
            internal void Push(string text){chunks.Add(Encoding.UTF8.GetBytes(text));}
            internal void End(){chunks.CompleteAdding();}
            public override int Read(byte[] buffer,int index,int count)
            {
                if(current==null || offset==current.Length)
                {
                    if(!chunks.TryTake(out current,Timeout.Infinite))return 0;
                    offset=0;
                }
                int n=Math.Min(count,current.Length-offset);Buffer.BlockCopy(current,offset,buffer,index,n);offset+=n;return n;
            }
            public override Task<int> ReadAsync(byte[] b,int i,int n,CancellationToken ct)
            {return Task.Run(()=>Read(b,i,n),ct);}
            protected override void Dispose(bool disposing){if(disposing)End();base.Dispose(disposing);}
            public override bool CanRead{get{return true;}}public override bool CanWrite{get{return false;}}public override bool CanSeek{get{return false;}}
            public override long Length{get{throw new NotSupportedException();}}public override long Position{get{throw new NotSupportedException();}set{throw new NotSupportedException();}}
            public override void Flush(){}public override long Seek(long n,SeekOrigin o){throw new NotSupportedException();}
            public override void SetLength(long n){throw new NotSupportedException();}public override void Write(byte[] b,int i,int n){throw new NotSupportedException();}
        }
        private sealed class WorkflowTransport : HttpMessageHandler
        {
            internal readonly WorkflowStream Output=new WorkflowStream();
            internal readonly TaskCompletionSource<bool> Headers=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            internal int Calls;internal string Packet;
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken token)
            {
                var body=RelayJson.Decode<object>(await req.Content.ReadAsStringAsync().ConfigureAwait(false));
                Check(req.RequestUri.Host=="api.deepseek.com" && object.Equals(RelayJson.Get(body,"stream"),true) &&
                    object.Equals(RelayJson.Get(RelayJson.Get(body,"stream_options"),"include_usage"),true),"real handoff requests DeepSeek's metered stream");
                Packet=RelayJson.Str(RelayJson.List(body,"messages").Last(),"content");Interlocked.Increment(ref Calls);
                using(token.Register(()=>Headers.TrySetCanceled()))await Headers.Task.ConfigureAwait(false);
                var response=new HttpResponseMessage(HttpStatusCode.OK){Content=new StreamContent(Output)};
                response.Content.Headers.ContentType=new MediaTypeHeaderValue("text/event-stream");return response;
            }
            internal void Delta(string content,string hidden=null)
            {
                var chunk=new {id="fixture",choices=new[]{new {index=0,delta=new {content,reasoning_content=hidden}}}};
                Output.Push("data: "+RelayJson.Encode(chunk)+"\n\n");
            }
            internal void Complete(bool endMarker=true)
            {
                var final=new {id="fixture",choices=new[]{new {delta=new { },finish_reason="stop"}}};
                Output.Push("data: "+RelayJson.Encode(final)+"\n\n");
                Output.Push("data: "+RelayJson.Encode(new {choices=new object[0],usage=new {prompt_tokens=1980,completion_tokens=307}})+(endMarker?"\n\ndata: [DONE]\n\n":"\n\n"));
                Output.End();
            }
        }
        private static RelayProject FlowProject(string dir)
        {
            var p=Project(dir);p.Name="十一月營運月報";p.Goal="依結案統計核對本月完成件數，更新月報摘要。";
            p.OriginalProvider=Services.Codex;p.Verify=p.Reproduce=null;p.Auto=p.Apply=false;p.ShareContext=false;
            p.Rates.RemoveAll(r=>r.Service!=Services.DeepSeek);p.Rates[0].Model="deepseek-flash";
            p.Files=new[]{"月報.md","結案統計.csv"};p.Context="UNSHARED_FIXTURE";
            File.WriteAllText(Path.Combine(p.Root,p.Files[0]),"十一月營運月報\n本月完成 18 件需求。\n數字待核對。");
            File.WriteAllText(Path.Combine(p.Root,p.Files[1]),"項目,完成件數\n產品,12\n營運,9");
            return p;
        }
        private static void PickFlowPage(RelayFlowBoard board,string title)
        {
            var list=(ListBox)board.Controls.Find("FlowContents",true).Single();int i=list.FindStringExact(title);
            Check(i>=0,"workflow exposes "+title);list.SelectedIndex=i;Application.DoEvents();
        }
        private static void WorkflowUi(string temp,string shots)
        {
            var dir=Directory.CreateDirectory(Path.Combine(temp,"live-workflow")).FullName;
            var p=FlowProject(dir);var api=new WorkflowTransport();
            const string revised="十一月營運月報\n本月完成 21 件需求。\n已核對產品 12 件、營運 9 件。";
            string content=RelayJson.Encode(new {summary="已依結案統計更新十一月完成件數，並補上核對依據。",files=new[]{new {path=p.Files[0],content=revised}}});
            using(var hub=new RelayController(Path.Combine(dir,"state"),s=>new Connection("local-fixture","fixture"),()=>null,()=>null,s=>null,api))
            {
                hub.Store.Put(p);string approved=null;
                using(var work=new RelayWorkbench(hub))
                {
                    work.Show();Application.DoEvents();
                    InDialog<RelayReviewForm>(()=>Btn(work,"繼續交接").PerformClick(),form=>{
                        var ok=(Button)form.Controls.Find("HandoffConfirm",true).Single();
                        Until(()=>ok.Enabled && ok.Text.Contains("付費交接"),"real review accepts the selected source and model");
                        approved=form.Packet;ok.PerformClick();
                    });
                    try
                    {
                        Until(()=>api.Calls==1 && work.Controls.Find("WorkflowBoard",true).Any(c=>c.Visible),"paid confirmation opens the live flow automatically");
                        var board=(RelayFlowBoard)work.Controls.Find("WorkflowBoard",true).Single();
                        var reader=(RichTextBox)board.Controls.Find("FlowDetail",true).Single();
                        Until(()=>((ListBox)board.Controls.Find("FlowContents",true)[0]).FindStringExact("實際送出的文字")>=0,"dispatch is visible before HTTP headers");
                        var state=hub.Store.Flows.Read(p);
                        Check(state.Last.Stage==FlowStage.Model && !state.Ended && state.Changes.Count==0 && state.Receipts.Count==1,"waiting is observed, future model changes are not inferred");
                        PickFlowPage(board,"實際送出的文字");
                        Check(reader.Text.Replace("\r\n","\n")==approved.Replace("\r\n","\n") && approved==api.Packet && !approved.Contains(p.Context),"inspect the exact request while the API is pending");
                        SaveDialogShot(work,shots,"QuotaDesk-2.17.0-packet");
                        board.Controls.Find("FlowStepPrepare",true).OfType<Button>().Single().PerformClick();
                        reader.Select(3,5);
                        api.Headers.SetResult(true);api.Delta(null,"HIDDEN_PROVIDER_FIXTURE");api.Delta(content.Substring(0,content.Length/2));
                        Until(()=>((Label)board.Controls.Find("FlowActivity",true)[0]).Text.Contains("字元"),"only delivered answer text advances the live counter");
                        Check(hub.Store.Flows.Received(state)==content.Length/2 && reader.Text.Contains(p.Goal) && reader.SelectionStart==3 &&
                            reader.SelectionLength==5,"reading and selecting a pinned page is undisturbed while new bytes arrive");
                        Btn(board,"跟隨目前步驟").PerformClick();
                        Until(()=>reader.Text.Contains("已依結案統計") && reader.Text.Contains("DeepSeek 回覆摘要") && !reader.Text.Contains("HIDDEN_PROVIDER_FIXTURE"),
                            "the public model summary becomes readable before the stream finishes");
                        SaveDialogShot(work,shots,"QuotaDesk-2.17.0-live");
                        Btn(board,"返回工作").PerformClick();Check(api.Calls==1 && hub.Busy(p.Id),"leaving a flow neither stops nor reissues the job");
                        Btn(work,"查看交接流程").PerformClick();
                        api.Delta(content.Substring(content.Length/2));api.Complete();
                        Until(()=>!hub.Busy(p.Id) && hub.Store.Get(p.Id).Draft!=null && ((Label)board.Controls.Find("FlowStatus",true)[0]).Text=="草稿待確認","a complete metered stream produces a reviewable draft");
                        var done=hub.Store.Flows.Read(p);
                        Check(done.Ended && done.Received==content.Length && done.Last.State==FlowState.Review && done.LastAt(FlowStage.Verify).State==FlowState.Skipped &&
                            done.LastAt(FlowStage.Revision).State==FlowState.Done && api.Calls==1,"workflow distinguishes a draft from a verified or applied result");
                        Check(hub.Store.Entries(p.Job).Single().Input==1980 && hub.Store.Entries(p.Job).Single().Output==307,"usage-only terminal chunk is charged once");
                        board.Controls.Find("FlowStepRevision",true).OfType<Button>().Single().PerformClick();PickFlowPage(board,"月報.md");
                        Check(reader.Text.Contains("-本月完成 18") && reader.Text.Contains("+本月完成 21"),"clicking the actual changed file reveals a signed diff");
                        SaveDialogShot(work,shots,"QuotaDesk-2.17.0-changes");
                        board.Controls.Find("FlowStepResult",true).OfType<Button>().Single().PerformClick();
                        SaveDialogShot(work,shots,"QuotaDesk-2.17.0-result");
                        PickFlowPage(board,"事件時間軸");
                        Check(reader.Text.Contains("平台已回應") && reader.Text.Contains("未設定驗證命令") && !reader.Text.Contains("HIDDEN_PROVIDER_FIXTURE"),"the timeline shows actual stages and skips");
                        SaveDialogShot(work,shots,"QuotaDesk-2.17.0-events");
                        var restart=new RelayStore(hub.Store.Home);var retained=restart.Flows.Read(p);
                        Check(restart.Flows.Packet(retained).Body==api.Packet && retained.Id==done.Id && retained.Changes.Single().Path==p.Files[0] &&
                            !RelayJson.Encode(retained).Contains("HIDDEN_PROVIDER_FIXTURE"),"a restart preserves the real work record without provider reasoning or unrelated context");
                        Check(File.ReadAllText(Path.Combine(p.Root,p.Files[0])).Contains("18 件"),"inspection alone never applies a draft");
                        hub.Runner.Deliver(hub.Store.Get(p.Id).Copy(),true);
                        Until(()=>((Label)board.Controls.Find("FlowStatus",true)[0]).Text.Contains("已完成"),"a user decision is reflected live");
                        Check(hub.Store.Flows.Read(p).Last.Text.Contains("已套用") && File.ReadAllText(Path.Combine(p.Root,p.Files[0]))==revised,"application is only marked after original files are updated");
                        var owner=hub.DataFiles.Plan(DataScope.Project,p.Id);
                        Check(owner.Selected.Any(f=>Path.GetFileName(f.Path)==RelayFlows.Record) && owner.Selected.Any(f=>Path.GetFileName(f.Path)==RelayFlows.PacketFile),"both workflow artifacts belong to program-file cleanup");
                        hub.DataFiles.Clear(owner);
                        Check(!File.Exists(Path.Combine(hub.Store.JobDir(p.Job),RelayFlows.PacketFile)) && File.ReadAllText(Path.Combine(p.Root,p.Files[0]))==revised,"clearing a job removes the packet and preserves the original project");
                    }
                    finally{api.Headers.TrySetResult(true);api.Output.End();}
                }
            }
        }
        private static void WorkflowFailures(string temp)
        {
            Check(RelayApi.ReadSummary("{\"summary\":\"still writing")==null && RelayApi.ReadSummary("{\"files\":[{\"summary\":\"not a reply\"}],")==null &&
                RelayApi.ReadSummary("{\"summary\":\"two \\\"items\\\"\",")=="two \"items\"","only a complete top-level public summary is shown");
            var dir=Directory.CreateDirectory(Path.Combine(temp,"interrupted-workflow")).FullName;var p=FlowProject(dir);var api=new WorkflowTransport();
            using(var hub=new RelayController(Path.Combine(dir,"state"),s=>new Connection("local-fixture","fixture"),()=>null,()=>null,s=>null,api))
            {
                hub.Store.Put(p);api.Headers.SetResult(true);api.Delta("{\"files\":","DO_NOT_STORE");api.Output.End();
                Reject(()=>hub.Start(p.Id,null,true).GetAwaiter().GetResult(),"a truncated stream cannot create a draft");
                var flow=hub.Store.Flows.Read(p);var row=hub.Store.Entries(p.Job).Single();
                Check(flow.Ended && flow.Last.Stage==FlowStage.Model && flow.Last.State==FlowState.Failed && flow.LastAt(FlowStage.Verify)==null &&
                    !File.Exists(hub.Runner.Manifest(p)) && row.Status=="待核對" && api.Calls==1,"a lost stream retains the accounting hold without paid replay or invented stages");
                hub.Pause(p.Id);Reject(()=>hub.Start(p.Id,null,true).GetAwaiter().GetResult(),"paused job blocked");
                var denied=hub.Store.Flows.Read(p);
                Check(denied.Ended && denied.Receipts.Count==0 && !denied.HasPacket && hub.Store.Flows.Packet(denied)==null && api.Calls==1,"an unsent attempt cannot expose an older outgoing packet");
                var interrupted=hub.Store.Flows.Begin(p);
                var freshProcess=new RelayStore(hub.Store.Home).Flows.Read(p);
                Check(freshProcess.Id==interrupted.Id && freshProcess.Ended && freshProcess.Last.State==FlowState.Stopped && freshProcess.Last.Time==0,"opening an orphan record never invents completion or an interruption time");
                hub.Store.Flows.Stop(interrupted,new OperationCanceledException(),true);
            }
            dir=Directory.CreateDirectory(Path.Combine(temp,"metered-interruption")).FullName;p=FlowProject(dir);api=new WorkflowTransport();
            using(var hub=new RelayController(Path.Combine(dir,"state"),s=>new Connection("local-fixture","fixture"),()=>null,()=>null,s=>null,api)){
                hub.Store.Put(p);api.Headers.SetResult(true);api.Delta("未完成的正文");api.Complete(false);
                Reject(()=>hub.Start(p.Id,null,true).GetAwaiter().GetResult(),"a lost end marker cannot deliver the partial document");
                var receipt=hub.Store.Entries(p.Job).Single();
                Check(receipt.Status=="已核對" && receipt.Cost>0 && receipt.Output==307 && !File.Exists(hub.Runner.Manifest(p)) && api.Calls==1,"official final usage settles the charge independently of incomplete work, without paid replay");
            }
            dir=Directory.CreateDirectory(Path.Combine(temp,"paused-workflow")).FullName;p=FlowProject(dir);api=new WorkflowTransport();
            using(var hub=new RelayController(Path.Combine(dir,"state"),s=>new Connection("local-fixture","fixture"),()=>null,()=>null,s=>null,api))
            {
                hub.Store.Put(p);api.Headers.SetResult(true);api.Delta("{\"summary\":\"正在核對數量\",");
                var running=hub.Start(p.Id,null,true);
                try
                {
                    Check(SpinWait.SpinUntil(()=>{var active=hub.Store.Flows.Read(p);return active!=null && active.ReplySummary=="正在核對數量";},5000),
                        "the provider reply is visible while the request remains active");
                    hub.Pause(p.Id);
                    Check(SpinWait.SpinUntil(()=>running.IsCompleted,5000),"pausing interrupts a stream waiting for its next chunk");
                    Reject(()=>running.GetAwaiter().GetResult(),"paused stream is not delivered");
                    var stopped=hub.Store.Flows.Read(p);
                    Check(stopped.Ended && stopped.Last.State==FlowState.Stopped && stopped.LastAt(FlowStage.Revision)==null &&
                        hub.Store.Entries(p.Job).Single().Status=="待核對" && api.Calls==1 && !File.Exists(hub.Runner.Manifest(p)) &&
                        File.ReadAllText(Path.Combine(p.Root,p.Files[0])).Contains("18 件"),"pause records a stop and an accounting hold without modifying the source or replaying the request");
                }
                finally{api.Output.End();}
            }
        }
    }
}
