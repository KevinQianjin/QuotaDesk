using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal enum WorkspaceView { Conversation, Files, Drafts, Studio, Handoff }

    internal sealed partial class GroupWorkspace
    {
        private TableLayoutPanel chatRows;
        private Panel viewHost;
        private CrewRoom crewPage;
        private RelayWorkbench handoffPage;
        private readonly bool sceneMotion;
        private TaskCompletionSource<bool> pendingPreview;
        private bool selectingView;

        internal void Navigate(WorkspaceView view)
        {
            if(routing || loadFailure!=null && view!=WorkspaceView.Conversation)return;
            bool assets=view==WorkspaceView.Drafts || view==WorkspaceView.Files;
            routing=true;
            try{
                if(pendingPreview!=null)pendingPreview.TrySetResult(false);
                activeView=view;
                if(assets)resultView.SelectedIndex=view==WorkspaceView.Drafts?1:0;
                if(view!=WorkspaceView.Handoff)workView.SelectedIndex=assets?2:view==WorkspaceView.Studio?1:0;
                showView();
            }finally{routing=false;}
        }
        internal void ShowHandoff(){Navigate(WorkspaceView.Handoff);}
        private void OpenTurnFile(string id)
        {
            var p=Current;if(p==null)return;
            var file=hub.Documents.List(p).FirstOrDefault(f=>f.Turn==id);
            if(file==null)throw new System.IO.IOException(Loc.T("這份文件已移除。"));
            WorkspaceDocuments.Open(hub.Documents.PathFor(p,file.Path));
        }

        private static void Embed(Control host,Form view)
        {
            view.TopLevel=false;view.FormBorderStyle=FormBorderStyle.None;view.MinimumSize=Size.Empty;
            view.Dock=DockStyle.Fill;host.Controls.Add(view);
        }

        private void FromChild(string id)
        {
            if(selectingView || id==projectId)return;
            if(preparing || crewPage!=null && crewPage.InSession){
                selectingView=true;try{if(handoffPage!=null)handoffPage.SelectWork(Current);}finally{selectingView=false;}
                throw new RelayRefused("目前的席位正在執行。暫停協作後即可切換專案。");
            }
            Choose(id==null?null:hub.Store.Get(id));
        }

        private void OpenView(WorkspaceView page)
        {
            if(selectingView)return;
            selectingView=true;
            try{
                if(page==WorkspaceView.Studio){
                    if(crewPage==null || crewPage.IsDisposed){
                        crewPage=new CrewRoom(hub,(project,path)=>{Navigate(WorkspaceView.Conversation);EditProjectDocument(project,path);},sceneMotion,true);
                        crewPage.WorkspaceRecord=ViewRecord;crewPage.WorkspaceProjection=WorkspaceScene;crewPage.FocusDirective=()=>input.Focus();
                        crewPage.EditSeat=i=>Guard(()=>ConfigureTeam(false,i));
                        crewPage.ShowMemory=slot=>Guard(()=>MemoryCenter(slot,false));
                        crewPage.OpenFiles=()=>Navigate(WorkspaceView.Files);
                        crewPage.AttachSelected=()=>share;crewPage.QuotedText=()=>quote;
                        crewPage.Talk=member=>{
                            settings.Solo=member.Seat();settings.Smart=false;settings.Single=true;settings.Roles=false;share=false;
                            settings.Produce=settings.LocalDocument=false;
                            SetMode();SaveInput();Navigate(WorkspaceView.Conversation);
                            status.Text=Loc.T("已選擇 ")+member.Service+Loc.T("。送出前可預覽共享內容。");input.Focus();
                        };
                        Embed(viewHost,crewPage);crewPage.ProjectChanged+=FromChild;
                    }
                    if(handoffPage!=null)handoffPage.Hide();
                    crewPage.SelectWork(Current);crewPage.Show();crewPage.BringToFront();
                }else if(page==WorkspaceView.Handoff){
                    if(handoffPage==null || handoffPage.IsDisposed){
                        handoffPage=new RelayWorkbench(hub,connect,true);
                        handoffPage.FixTurn=id=>Guard(()=>FixTurn(id));Embed(viewHost,handoffPage);handoffPage.ProjectChanged+=FromChild;
                    }
                    if(crewPage!=null)crewPage.Hide();
                    handoffPage.SelectWork(Current);handoffPage.Show();handoffPage.BringToFront();
                }
            }finally{selectingView=false;}
        }

        private void TakeResult(string project,string turn)
        {
            if(project!=projectId)return;
            ShowHandoff();handoffPage.TakeGroupResult(project,turn);
        }

        private void OpenSeat(string project,string turn)
        {
            if(project!=projectId)return;
            settings.Smart=false;settings.Single=false;settings.Roles=true;SetMode();Navigate(WorkspaceView.Studio);crewPage.ReloadScene();crewPage.OpenPendingSeat(project,turn);
        }

        private void FixTurn(string id)
        {
            var p=Current;if(p==null)return;
            var record=hub.Cards.Read(p,false);
            var turn=record.Turns.Find(t=>t.Id==id);if(turn==null)return;
            bool crew=record.Crew!=null && record.Crew.InFlight!=null && record.Crew.InFlight==turn.Discussion;
            if(turn.State=="待存檔"){
                if(crew)new CrewDirector(hub).SavePending(p);
                else{
                    if(!hub.BeginReview(p.Id))throw new RelayRefused("請等這項工作完成再存檔。");
                    try{
                        if(!hub.Documents.List(p).Any(x=>x.Turn==id && File.Exists(x.Path))){
                            var path=WorkspaceFileUi.Destination(this,p,turn.DocumentName??WorkspaceDocuments.Suggested(turn.Message,p.Name));
                            if(path==null)return;
                            hub.Documents.Create(p,path,hub.Cards.FullReply(p,turn),id);
                        }
                        lock(hub.Store.Gate){
                            record=hub.Cards.Read(p,false);turn=record.Turns.Find(t=>t.Id==id);
                            turn.State="已完成";turn.Note=Loc.T("已存到本機 · 沿用原回覆");
                            record.Journal.Finish(turn,true);hub.Cards.Save(record);
                        }
                    }finally{hub.EndReview(p.Id);}
                }
                historyStamp=null;RefreshWork(true);return;
            }
            if(turn.BlockingReceipt!=null){
                var charge=ChargeReview.For(hub,p,id);if(charge!=null){charge(this);RefreshWork(true);return;}
            }
            if(turn.FinishReason=="length"){
                using(var d=new OutputLimit(hub,p,turn,crew)){
                    var result=d.ShowDialog(this);
                    if(result==DialogResult.Retry && crew){OpenSeat(p.Id,turn.Discussion);crewPage.RetrySeat(p.Id,p.Job,turn.Discussion);}
                }
                RefreshWork(true);return;
            }
            if(crew){OpenSeat(p.Id,turn.Discussion);if(turn.Target==Services.Codex && turn.CodexTurnId!=null)crewPage.VerifySeat();return;}
            if(turn.Target==Services.Codex && turn.CodexTurnId!=null){ReadOriginal(p,turn);return;}
            if(!TaskRoutes.ServicesList.Contains(turn.Target))return;
            using(var d=new CardModelDialog(hub,p,turn.Target,turn.Edit,turn.Model,turn.Effort)){
                if(d.ShowDialog(this)!=DialogResult.OK)return;
                lock(hub.Store.Gate){
                    var latest=Current;if(latest==null || latest.Job!=p.Job || hub.Busy(p.Id))throw new RelayRefused("這項工作正在更新。");
                    var next=hub.Cards.Read(latest,false);next.ModelChoices[turn.Target]=d.SelectedId;next.EffortChoices[turn.Target]=d.SelectedEffort;
                    foreach(var seat in settings.Seats.Concat(new[]{settings.Solo,settings.Summary}).Where(s=>s!=null && s.Service==turn.Target)){
                        seat.Model=d.SelectedId;seat.Effort=d.SelectedEffort;
                    }
                    next.Group=settings;hub.Cards.Save(next);
                }
            }
            RefreshWork(true);
        }
        private async void ReadOriginal(RelayProject p,CardTurn turn)
        {
            if(!hub.BeginReview(p.Id))return;
            try{
                status.Text=Loc.T("正在讀取 Codex 已接受的原回覆…");
                string reply=await Task.Run(()=>hub.OriginalReply(p,turn));
                if(!IsDisposed && projectId==p.Id && job==p.Job)using(var reader=new DocumentReader(Loc.T("Codex 原回覆"),reply,false,null,null))reader.ShowDialog(this);
            }catch(Exception ex){if(!IsDisposed)status.Text=Loc.T(RelayFiles.Scrub(ex.Message));}
            finally{hub.EndReview(p.Id);}
        }
        private async Task<bool> PreviewTransfer(DiscussionPlan plan,bool inspect,CrewPreparation brief=null)
        {
            if(pendingPreview!=null)return false;
            var result=new TaskCompletionSource<bool>();pendingPreview=result;
            try{
                using(var sheet=new DiscussionConfirmDialog(plan,hub.Store,inspect,brief)){
#if LIQUID
                    if(GlassActive){
                        var start=(Button)sheet.Controls.Find("DiscussionStart",true)[0];
                        glassApproval=new GlassApproval {
                            key=Guid.NewGuid().ToString("N"),title=start.Text,inspect=inspect,
                            text=sheet.Controls.Find("DiscussionSchedule",true)[0].Text+"\n\n"+sheet.Controls.Find("DiscussionPacket",true)[0].Text
                        };
                        try{return await result.Task;}finally{glassApproval=null;}
                    }
#endif
                    Embed(this,sheet);
                    foreach(string id in new[]{"DiscussionStart","DiscussionBack"}){
                        var button=(Button)sheet.Controls.Find(id,true)[0];
                        bool confirm=button.DialogResult==DialogResult.OK;
                        button.DialogResult=DialogResult.None;button.Click+=(s,e)=>result.TrySetResult(confirm);
                    }
                    sheet.FormClosed+=(s,e)=>result.TrySetResult(false);
                    sheet.BringToFront();sheet.Show();sheet.Focus();
                    return await result.Task;
                }
            }finally{pendingPreview=null;}
        }
    }
}
