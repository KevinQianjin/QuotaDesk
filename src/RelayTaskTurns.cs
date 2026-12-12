using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace QuotaDesk
{
    internal sealed partial class RelayController
    {
        internal readonly TaskCardRecords Cards;
        private readonly Func<string> antigravityCli;
        private RelayProject CardProject(string id)
        {
            var p=Store.Get(id);
            if(p==null || p.HiddenFromList || p.Closed || Store.ResetPending)throw new RelayRefused("這項工作已關閉，請重新選擇。");
            return p.Copy();
        }
        internal CardPreview PreviewCard(string id,CardRequest request)
        {
            var p=CardProject(id);
            return Cards.Prepare(p,Cards.Read(p),request);
        }
        internal void CardOptions(string id,string job,string source,string next)
        {
            var block=Enter(id);
            try
            {
                lock(Store.Gate)
                {
                    var p=CardProject(id);var state=Cards.Read(p);
                    if(p.Job!=job || state.Owner!=source)throw new RelayRefused("目前工具已改變，請重新開啟設定。");
                    if(next!=null){TaskRoutes.Check(source,next);if(next==source)throw new RelayRefused("請選擇另一個接手工具。");}
                    if(state.AutoScope!=TaskCardRecords.Scope(p))state.AutoTo.Clear();
                    if(next==null)state.AutoTo.Remove(source);else state.AutoTo[source]=next;
                    state.AutoScope=TaskCardRecords.Scope(p);state.Managed=true;Cards.Save(state);
                    if(next!=null && source==p.OriginalProvider && p.Files.Length>0 && !string.IsNullOrWhiteSpace(p.Goal) &&
                        (source==Services.Antigravity || (source==Services.Codex && !string.IsNullOrEmpty(p.Thread) && state.CodexThread==p.Thread)))
                    {p.Watch=true;Store.Put(p);}
                }
            }
            finally{Leave(id,block);}
            Configure();
        }
        internal void BindCardSession(string id,string job,string target,string session)
        {
            var block=Enter(id);
            try
            {
                lock(Store.Gate)
                {
                    var p=CardProject(id);var state=Cards.Read(p);
                    if(p.Job!=job || (target!=Services.Codex && target!=Services.Antigravity))throw new RelayRefused("選取的工作已改變。");
                    TaskRoutes.Check(state.Owner,target);
                    string value=string.IsNullOrWhiteSpace(session)?null:RelayCodex.ThreadId(session);
                    if(target==Services.Codex)state.CodexThread=value;else state.AgyThread=value;
                    state.Managed=true;state.AutoTo.Clear();state.Queue=null;Cards.Save(state);
                }
            }
            finally{Leave(id,block);}
        }
        internal void CompleteLegacyCard(RelayProject p,RelayFlow flow)
        {
            if(flow==null)return;
            lock(Store.Gate)
            {
                var state=Cards.Read(p);
                if(state.LegacyFlow==flow.Id)
                {
                    var turn=state.Turns.FirstOrDefault(t=>t.Id==flow.Id);
                    if(turn!=null){turn.Reply=flow.Summary??flow.ReplySummary;turn.State="已記錄";turn.Note=flow.Last.Text;}
                }
                else TaskCardRecords.Seed(state,flow);
                Cards.Save(state);
            }
        }
        internal void QueueCard(string id,string job,CardRequest request,string replace)
        {
            lock(Store.Gate)
            {
                var p=CardProject(id);var card=Cards.Read(p);var flow=Store.Flows.Read(p);
                if(Discussing(id))throw new RelayRefused("模型討論進行中。結束後可以追問或交接。");
                if(p.Job!=job || flow==null || flow.Ended || !Busy(id))throw new RelayRefused("這一輪已結束，可從任務卡預覽並送出。");
                if((card.Queue==null?null:card.Queue.Id)!=replace)throw new RelayRefused("排隊的指示已變更。");
                if(request.Target!=flow.Service || !TaskRoutes.Allowed(card.Owner,request.Target))throw new RelayRefused("跨工具交接請等目前這一輪結束，再核對傳送內容。");
                if(string.IsNullOrWhiteSpace(request.Message) || request.Message.Length>6000 || RelayFiles.HasCredential(request.Message+request.Quote))
                    throw new RelayRefused("請輸入 1 到 6,000 字，並移除疑似憑證。");
                request=request.Copy();request.Model=CardModels.ModelId(request.Model);request.Effort=CardModels.CheckEffort(request.Target,request.Model,request.Effort);
                if(request.Target==Services.DeepSeek)CardModels.Rate(p,request.Target,request.Model);
                card.Queue=new CardQueue{Id=Guid.NewGuid().ToString("N"),Request=request.Copy(),Owner=flow.Service,Parent=flow.Id,Paused=p.PausedAt,Scope=TaskCardRecords.Scope(p),FilesStamp=TaskCardRecords.FileStamp(p)};
                Cards.Save(card);
            }
        }
        internal void DropQueue(string id,string job,string token)
        {
            lock(Store.Gate)
            {
                var p=CardProject(id);var state=Cards.Read(p);
                if(p.Job!=job || state.Queue==null || state.Queue.Id!=token)throw new RelayRefused("這條指示已開始或已被更改。");
                state.Queue=null;Cards.Save(state);
            }
        }
        private async void RunQueued(string id,string parent)
        {
            if(parent==null || life.IsCancellationRequested)return;
            try
            {
                var p=CardProject(id);var state=Cards.Read(p);var queue=state.Queue;
                if(queue==null || queue.Parent!=parent || queue.Paused!=p.PausedAt || state.Owner!=queue.Owner || TaskCardRecords.Scope(p)!=queue.Scope || TaskCardRecords.FileStamp(p)!=queue.FilesStamp)return;
                var preview=Cards.Prepare(p,state,queue.Request);
                await SendCard(preview,queue.Id).ConfigureAwait(false);
            }
            catch(Exception ex){Signal("待辦指示 · "+RelayFiles.Scrub(ex.Message));}
        }
        internal void SetAutoReview(RelayProject project,bool enabled)
        {
            lock(Store.Gate){
                var p=CardProject(project.Id);
                if(p.Job!=project.Job)throw new RelayRefused("專案已切換，請重新選擇。");
                if(p.AutoReview!=enabled){p.AutoReview=enabled;Store.Put(p);}
            }
        }
        private void AllowDeepSeek(RelayProject approved)
        {
            if(!Api.ConnectedRegion(Services.DeepSeek).HasValue)throw new RelayRefused("請先從 DeepSeek 額度卡連接 API 金鑰。");
            var p=CardProject(approved.Id);
            if(p.Job!=approved.Job || p.PausedAt!=approved.PausedAt)throw new RelayRefused("這次付費確認已失效。");
            if(!p.Paid){p.Auto=p.Apply=p.AllowGateway=false;p.Paid=true;}
            if(!p.Rates.Any(r=>r.Service==Services.DeepSeek && r.Valid && r.Currency==p.Currency))
                p.Rates.Add(RelayReviewForm.StandardRate(Services.DeepSeek,p.Currency));
            Store.Put(p);
        }
        internal async Task SendCard(CardPreview approved,string queueId=null,string observed=null)
        {
            string id=approved.Project.Id;var cancel=Enter(id);string completed=null;CardTurn turn=null;
            try
            {
                var p=CardProject(id);var state=Cards.Read(p);
                if(p.Job!=approved.Project.Job)throw new RelayRefused("專案已切換到下一項工作。");
                var current=Cards.Prepare(p,state,approved.Request);
                if(approved.Stamp!=current.Stamp)throw new RelayRefused("檔案、對話或接手設定已改變，請重新預覽。");
                if(queueId!=null && (state.Queue==null || state.Queue.Id!=queueId))throw new RelayRefused("排隊的指示已變更。");
                if(observed!=null && (state.LastObserved!=observed || state.AutoScope!=current.Scope || !state.AutoTo.ContainsKey(current.Source) || state.AutoTo[current.Source]!=current.Request.Target))
                    throw new RelayRefused("外部工作的自動交接授權已變更。");
                if(queueId!=null || observed!=null)current.Fallback=null;
                if(current.Request.Target==Services.DeepSeek || current.Fallback==Services.DeepSeek)
                {
                    AllowDeepSeek(current.Project);
                    p=CardProject(id);current=Cards.Prepare(p,state,approved.Request);
                    if(current.Stamp!=approved.Stamp)throw new RelayRefused("工作內容或接手設定已改變，請重新預覽。");
                    current.Fallback=queueId==null && observed==null?approved.Fallback:null;
                }
                lock(Store.Gate)
                {
                    state=Cards.Read(p);
                    if(queueId!=null)
                    {
                        if(state.Queue==null || state.Queue.Id!=queueId)throw new RelayRefused("排隊的指示已被撤回。");
                        state.Queue=null;
                    }
                    turn=new CardTurn{Id=Guid.NewGuid().ToString("N"),Source=current.Source,Target=current.Request.Target,Effort=current.Request.Effort,Model=current.Rate==null?current.Request.Model:current.Rate.Model,Message=current.Request.Message.Trim(),
                        Quote=RelayJson.Short(current.Request.Quote,4000),Edit=current.Request.Edit,Time=DateTime.UtcNow.Ticks,State="處理中"};
                    if(observed==null)
                    {
                        if(current.Request.Model==null)state.ModelChoices.Remove(current.Request.Target);
                        else state.ModelChoices[current.Request.Target]=current.Request.Model;
                        if(current.Request.Effort==null)state.EffortChoices.Remove(current.Request.Target);
                        else state.EffortChoices[current.Request.Target]=current.Request.Effort;
                    }
                    state.Managed=true;state.Turns.Add(turn);Cards.Save(state);
                }
                completed=await Task.Run(()=>ExecuteCard(current,turn,cancel.Token),cancel.Token).ConfigureAwait(false);
            }
            catch(Exception ex)
            {
                if(turn!=null)FinishCard(approved.Project,turn.Id,null,null,cancel.IsCancellationRequested?"已停止":"需處理",ex.Message,null,null,null,RelayRefused.PendingReceipt(ex),RelayRefused.Completion(ex));
                throw;
            }
            finally{Leave(id,cancel);}
            RunQueued(id,completed);
        }
        private void FinishCard(RelayProject p,string id,string owner,string session,string status,string note,string reply,string flow,string revision=null,string blockingReceipt=null,string finishReason=null)
        {
            lock(Store.Gate)
            {
                var latest=Store.Get(p.Id);if(latest==null || latest.Job!=p.Job)return;
                var rec=Cards.Read(latest,false);var turn=rec.Turns.LastOrDefault(t=>t.Id==id);if(turn==null)return;
                ClearLiveReply(p.Id,id);turn.State=status;
                if(blockingReceipt!=null)turn.BlockingReceipt=blockingReceipt;
                if(finishReason!=null)turn.FinishReason=finishReason;
                if(revision!=null)turn.Revision=revision;
                if(note!=null)turn.Note=RelayJson.Short(RelayFiles.Scrub(note),4000);
                if(status=="處理中" && note!=null)turn.TransferNote=turn.Note;
                if(reply!=null)turn.Reply=RelayFiles.Scrub(reply);
                if(flow!=null)turn.Flow=flow;
                if(owner!=null)
                {
                    turn.Target=owner;rec.Owner=owner;
                    if(owner==Services.Codex && session!=null)rec.CodexThread=session;
                    if(owner==Services.Antigravity)rec.AgyThread=session;
                }
                rec.Journal.Finish(turn,Store.Index.Exports.Any(x=>x.Turn==turn.Id && x.Job==latest.Job));
                Cards.Save(rec);
            }
        }
        private CardPreview ObserveCard(RelayProject p,string key)
        {
            lock(Store.Gate)
            {
                var card=Cards.Read(p);string target;
                if(!card.Managed || card.Owner!=p.OriginalProvider || card.LastObserved==key || card.AutoScope!=TaskCardRecords.Scope(p) ||
                    !card.AutoTo.TryGetValue(card.Owner,out target) || p.Files.Length==0 || string.IsNullOrWhiteSpace(p.Goal))return null;
                if(card.Owner==Services.Codex && (string.IsNullOrEmpty(card.CodexThread) || card.CodexThread!=p.Thread))return null;
                var preview=Cards.Prepare(p,card,new CardRequest{Target=target,Edit=true,Message=p.Goal});
                card.LastObserved=key;Cards.Save(card);return preview;
            }
        }
        private async Task<string> ExecuteCard(CardPreview preview,CardTurn turn,CancellationToken cancel)
        {
            string next=preview.Fallback;var p=preview.Project;bool first=true;
            while(true)
            {
                TaskRoutes.Check(preview.Source,preview.Request.Target);
                var flow=Store.Flows.Begin(p,preview.Source,preview.Request.Target,preview.Rate!=null?preview.Rate.Model:preview.Request.Model??preview.Request.Target+" CLI");
                try
                {
                    if(RelayRunner.LowMemory())throw new RelayRefused("可用記憶體偏低，請稍後再試。");
                    if(preview.Request.Target==Services.DeepSeek && preview.Request.Edit && p.AutoReview)
                        FinishCard(p,turn.Id,null,null,"處理中",null,null,flow.Id);
                    var currentProject=CardProject(p.Id);
                    if(first && currentProject.DiffOnly)Snapshot(currentProject,Store);
                    var current=Cards.Prepare(currentProject,Cards.Read(p),preview.Request);
                    if(current.Policy!=preview.Policy || current.Body!=preview.Body || current.SourceSession!=preview.SourceSession || current.Session!=preview.Session || current.Scope!=preview.Scope || current.Project.PausedAt!=p.PausedAt)
                        throw new RelayRefused("工作內容或付費設定已改變，請重新預覽。");
                    cancel.ThrowIfCancellationRequested();
                    if(first && preview.Source==Services.Codex && preview.Request.Target!=Services.Codex && !string.IsNullOrEmpty(preview.SourceSession))
                    {
                        RelayThread original;
                        using(var rpc=new RelayCodex(cli(),profile(),cancel))original=rpc.Read(preview.SourceSession,false,true);
                        if(!original.Terminal || !RelayCodex.SameDir(original.Directory,p.Root))throw new RelayRefused("請等原 Codex 對話停筆，再交接。");
                    }
                    Store.Flows.Step(flow,FlowStage.Prepare,FlowState.Done,"已核對本輪指示、工作版本與接手方向。");
                    Store.Flows.Step(flow,FlowStage.Model,FlowState.Running,"正在連接 "+preview.Request.Target+"。");
                    string service=preview.Request.Target;
                    RecordNativeReceipt(preview,p,turn.Id);
                    var response=await InvokeCard(preview,flow,"任務卡",binding=>{
                        lock(Store.Gate)
                        {
                            var record=Cards.Read(p);var active=record.Turns.Last(t=>t.Id==turn.Id);active.Flow=flow.Id;
                            if(service==Services.Codex)record.CodexThread=binding;else record.AgyThread=binding;
                            Cards.Save(record);
                        }
                    },cancel).ConfigureAwait(false);
                    string answer=response.Text,session=response.Session;
                    if(string.IsNullOrWhiteSpace(answer))throw new RelayRefused("接手工具回覆空白。");
                    Store.Flows.Step(flow,FlowStage.Model,FlowState.Done,"已收到 "+service+" 的本輪回覆。");
                    string summary=answer,revision=null;bool applied=false;cancel.ThrowIfCancellationRequested();
                    if(preview.Request.Edit)
                    {
                        summary=StageCardDraft(preview,flow,answer,cancel,out revision,out applied);
                        Store.Flows.Step(flow,FlowStage.Result,FlowState.Review,"新草稿已保存，可比較版本與選擇套用。",true);
                    }
                    else
                    {
                        Store.Flows.Step(flow,FlowStage.Revision,FlowState.Skipped,"本輪為問答。");
                        Store.Flows.Step(flow,FlowStage.Verify,FlowState.Skipped,"本輪沒有檔案修訂。");
                        Store.Flows.Step(flow,FlowStage.Result,FlowState.Done,"回覆已加入任務卡。",true);
                    }
                    FinishCard(p,turn.Id,service,session,"已完成",applied?"自動審核通過，已套用到原檔。":preview.Request.Edit?"草稿待確認":"已回覆",summary,flow.Id,revision);
                    return flow.Id;
                }
                catch(CardQuotaEmpty ex)
                {
                    Store.Flows.Stop(flow,ex,false);
                    if(!first || string.IsNullOrEmpty(next))throw;
                    TaskRoutes.Check(preview.Request.Target,next);TaskRoutes.Check(preview.Source,next);
                    var request=preview.Request.Copy();request.Target=next;request.Model=null;request.Effort=null;
                    var candidate=Cards.Prepare(CardProject(p.Id),Cards.Read(p),request);
                    if(candidate.Body!=preview.Body || candidate.Session!=preview.FallbackSession || candidate.Project.PausedAt!=p.PausedAt || candidate.Scope!=preview.Scope)
                        throw new RelayRefused("接手資料已變更，請重新確認自動交接。");
                    FinishCard(p,turn.Id,null,null,"處理中",ex.Message+" 已依設定轉交 "+next+"。",null,flow.Id);
                    lock(Store.Gate)
                    {
                        var record=Cards.Read(p);var active=record.Turns.Last(t=>t.Id==turn.Id);active.Target=next;active.Effort=null;
                        active.Model=candidate.Rate==null?candidate.Request.Model:candidate.Rate.Model;Cards.Save(record);
                    }
                    preview=candidate;first=false;
                }
                catch(Exception ex){Store.Flows.Stop(flow,ex,cancel.IsCancellationRequested);throw;}
            }
        }
        internal event Action<string> LiveChanged;
        private readonly Dictionary<string,CardLiveReply> liveCards=new Dictionary<string,CardLiveReply>();
        internal CardLiveReply LiveReply(string project)
        {
            CardLiveReply value;lock(liveCards)return project!=null && liveCards.TryGetValue(project,out value)?value:null;
        }
        private void ClearLiveReply(string project,string turn)
        {
            lock(liveCards){CardLiveReply value;if(liveCards.TryGetValue(project,out value) && value.Turn==turn)liveCards.Remove(project);}
        }
        private void RecordNativeReceipt(CardPreview preview,RelayProject project,string localId,string discussion=null)
        {
            if(preview.Request.Target!=Services.Codex)return;
            preview.LiveText=text=>{
                string value=preview.Request.Edit?Loc.T("Codex 正在撰寫修訂…"):text;
                lock(liveCards){
                    CardLiveReply prior;
                    if(liveCards.TryGetValue(project.Id,out prior) && prior.Turn==localId && prior.Text==value)return;
                    liveCards[project.Id]=new CardLiveReply{Turn=localId,Job=project.Job,Discussion=discussion,Text=value};
                }
                var changed=LiveChanged;if(changed!=null)changed(project.Id);
            };
            preview.NativeReceipt=(thread,turn,directory)=>{
                lock(Store.Gate){
                    var record=Cards.Read(project,false);var active=record.Turns.FirstOrDefault(t=>t.Id==localId);
                    if(active==null)return;
                    active.CodexThreadId=thread;active.CodexTurnId=turn;active.CodexDirectory=directory;Cards.Save(record);
                }
            };
        }
        internal event Action TemporaryCodexFinished;
        private async Task<CardNativeAnswer> InvokeCard(CardPreview preview,RelayFlow flow,string step,Action<string> bind,CancellationToken cancel)
        {
            string service=preview.Request.Target;
            var policy=Cards.Read(preview.Project,false).Journal;
            policy.CheckService(service);
            if(preview.Policy!=null && preview.Policy!=policy.Sharing)throw new RelayRefused("對話設定已變更，請重新預覽。");
            preview.Ephemeral=service==Services.Codex && (preview.Temporary || policy.Privacy!=WorkJournal.Keep);
            if(preview.Ephemeral || preview.Temporary || !policy.Recent)preview.Session=null;
            if(preview.Temporary && service==Services.Antigravity)throw new RelayRefused("無記憶對話只接受可確認臨時處理的服務。");
            string reuse=null;
            if(service==Services.Antigravity && policy.Recent && policy.ReuseAgy && preview.RoleKey!=null && !preview.Temporary){
                reuse=TaskCardRecords.Hash(RelayJson.Encode(new{policy.Epoch,preview.RoleKey,preview.Project.Root,preview.WorkspaceWrite,preview.Request.Model,preview.Request.Effort}));
                policy.Agy.TryGetValue(reuse,out preview.Session);
            }
            RemindQuota(preview.Project,service);
            if(service==Services.DeepSeek)
            {
                var wire=new object[]{new Dictionary<string,object>{{"role","system"},{"content",preview.Instruction}},
                    new Dictionary<string,object>{{"role","user"},{"content",preview.Body}}};
                string text="";
                for(int attempt=0;;attempt++)
                {
                    cancel.ThrowIfCancellationRequested();
                    RelayAnswer reply;
                    string label=attempt==0?step:step+" · 續寫 "+attempt;
                    try{reply=await Api.Send(preview.Project,preview.Rate,"QuotaDesk",label,wire,preview.Project.MaxOutput,null,cancel,null,flow,true,preview.Request.Effort).ConfigureAwait(false);}
                    catch(RelayRefused ex){if(ex.Code==402 && ex.Message==Services.DeepSeek+" HTTP 402")throw new CardQuotaEmpty(service);throw;}
                    if(reply.FinishReason=="stop"){
                        if(attempt>0 && string.IsNullOrWhiteSpace(reply.Content))throw RelayRefused.Incomplete("length");
                        return new CardNativeAnswer{Text=text+reply.Content};
                    }
                    if(!preview.ContinueLong || reply.FinishReason!="length" || attempt>=2 || string.IsNullOrWhiteSpace(reply.Content))
                        throw RelayRefused.Incomplete(reply.FinishReason);
                    text+=reply.Content;
                    wire=wire.Concat(new object[]{
                        new Dictionary<string,object>{{"role","assistant"},{"content",reply.Content}},
                        new Dictionary<string,object>{{"role","user"},{"content","上一段因輸出長度截斷。請接著最後一字繼續，保持原格式，不重複、不加開場白。"}}
                    }).ToArray();
                }
            }
            Action<string> accepted=session=>{
                Store.Flows.Dispatch(flow,null,preview.Body,preview.Instruction);
                if(bind!=null && !preview.Ephemeral)bind(session);
            };
            Action<string> activity=note=>Store.Flows.Step(flow,FlowStage.Model,FlowState.Running,note);
            if(service==Services.Codex){
                try{
                    if(preview.LiveText!=null)preview.LiveText(Loc.T("正在連接 Codex…"));
                    using(var rpc=await OpenCodex(cancel).ConfigureAwait(false)){
                        cancel.ThrowIfCancellationRequested();
                        return rpc.CardTurn(preview,accepted,activity,cancel);
                    }
                }
                finally{var notify=TemporaryCodexFinished;if(preview.Ephemeral && notify!=null)notify();}
            }
            var result=TaskAntigravity.Run(antigravityCli(),preview,accepted,activity,cancel);
            if(reuse!=null)lock(Store.Gate){
                var card=Cards.Read(preview.Project,false);
                if(card.Journal.Epoch==policy.Epoch && card.Journal.ReuseAgy){
                    if(card.Journal.Agy.Count>=6)card.Journal.Agy.Clear();
                    card.Journal.Agy[reuse]=result.Session;Cards.Save(card);
                }
            }
            return result;
        }
        private string StageCardDraft(CardPreview preview,RelayFlow flow,string answer,CancellationToken cancel,out string revision,out bool applied)
        {
            applied=false;var p=preview.Project;var previous=TaskCardDrafts.Active(p,Store);
            Store.Flows.Step(flow,FlowStage.Revision,FlowState.Running,"正在工作副本比對本輪修改。");
            var next=RelayFiles.Copy(p,Store,cancel);
            try
            {
                // Match changes against the version the user actually saw, while applying against the original.
                var original=next.Before;TaskCardDrafts.Overlay(p,previous,next);
                var fresh=Cards.Prepare(CardProject(p.Id),Cards.Read(p),preview.Request);
                if(fresh.Body!=preview.Body)throw new RelayRefused("原檔或草稿在接收回覆期間已改變，請重新預覽。");
                next.Before=p.Files.ToDictionary(f=>f,f=>RelayFiles.Digest(RelayFiles.At(next.Folder,f)),StringComparer.OrdinalIgnoreCase);
                var edits=new List<FlowChange>();RelayRunner.Changes(p,next,answer,edits);
                next.Before=original;TaskCardDrafts.Recount(p,next);
                if(next.After.Count==0)throw new RelayRefused("這份提案已回到原檔版本。可在「查看修訂草稿」捨棄目前的草稿。");
                Store.Flows.Revisions(flow,next.Summary,edits);next.FlowId=flow.Id;
                if(!string.IsNullOrWhiteSpace(p.Verify))
                {
                    Store.Flows.Step(flow,FlowStage.Verify,FlowState.Running,"正在副本執行本機驗證。");
                    string report;int code=RelayRunner.Test(p.Verify,next.Folder,p.ScratchMb*1024L*1024,cancel,out report);
                    next.Verified=code==0;next.Verification=report;Store.Flows.Checked(flow,next.Verified,report,code);
                }
                else if(p.AutoReview && next.After.Keys.All(f=>WorkspaceDocuments.Supported(f) && !string.IsNullOrWhiteSpace(RelayFiles.Content(RelayFiles.At(next.Folder,f),true)))){
                    next.Verified=true;next.Verification="已核對選定的文件、原檔版本與修訂後的正文。";Store.Flows.Checked(flow,true,next.Verification,0);
                }
                else{next.Verification="待人工確認。";Store.Flows.Step(flow,FlowStage.Verify,FlowState.Skipped,"未設定本機驗證。");}
                cancel.ThrowIfCancellationRequested();revision=TaskCardDrafts.Install(p,this,next,previous,preview.Request.Target);
                if(next.Verified && p.AutoReview){
                    lock(Store.Gate){
                        var latest=CardProject(p.Id);
                        if(latest.AutoReview && latest.Job==p.Job && TaskCardRecords.Scope(latest)==TaskCardRecords.Scope(p)){
                            cancel.ThrowIfCancellationRequested();Runner.Deliver(latest,false);applied=true;
                        }
                    }
                }
                return next.Summary;
            }
            finally{TaskCardDrafts.CleanWork(p,this,next);}
        }
        internal void SelectCardVersion(string id,string job,string file)
        {
            var cancel=Enter(id);
            try
            {
                var p=CardProject(id);if(p.Job!=job)throw new RelayRefused("專案已切換。");
                TaskCardDrafts.Restore(p,this,file,cancel.Token);
                Cards.Decision(p,null,"已選為目前草稿 · "+TaskCardDrafts.Load(p,Store,file).Summary);
            }
            finally{Leave(id,cancel);}
        }
    }
}
