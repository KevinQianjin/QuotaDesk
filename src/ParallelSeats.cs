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
        // The two readers share one project lease. Both prompts are frozen before
        // either starts and no worker in this group can write to the workspace.
        internal async Task ReadTogether(DiscussionPlan a,DiscussionPlan b,CancellationToken external)
        {
            if(a.Project.Id!=b.Project.Id || a.Project.Job!=b.Project.Job || a.Id==b.Id ||
                a.Seats[0].Service==b.Seats[0].Service)throw new RelayRefused("並行分工已變更。");
            string id=a.Project.Id;
            CancellationTokenSource cancel;
            lock(busy){cancel=Enter(id);discussions.Add(id,a.Project.Job);}
            using(external.Register(cancel.Cancel)){
                try{
                    foreach(var plan in new[]{a,b}){
                        if(!plan.Single || plan.RoomPhase==null || plan.RoomWriter || plan.LocalTarget!=null ||
                            plan.WorkFolder==null || plan.Share || plan.Produce)throw new RelayRefused("並行工作只接受獨立的唯讀任務。");
                        var current=PreviewDiscussion(id,plan.Topic,plan.Seats,1,false,null,plan.Excerpt,plan.ReturnTo,true,false,plan.Id,true,null,true,plan.RoomPhase,false,plan.RoomContext,plan.RoleKey);
                        if(current.Stamp!=plan.Stamp || Cards.Read(plan.Project,false).Turns.Any(t=>t.Discussion==plan.Id))
                            throw new RelayRefused("工作內容已變更或席位已經送出。");
                        if(plan.PaidCalls>0)AllowDeepSeek(plan.Project);
                    }
                    var tasks=new[]{a,b}.Select(x=>Task.Run(()=>Speak(x,0,"",new Dictionary<DiscussionSeat,string>(),null,cancel.Token),cancel.Token)).ToArray();
                    await Task.WhenAll(tasks).ConfigureAwait(false);
                }finally{lock(busy){discussions.Remove(id);Leave(id,cancel);}}
            }
        }
    }

    internal sealed partial class CrewDirector
    {
        private static void Promote(CrewState state)
        {
            if(state.Partner==null)return;
            state.InFlight=state.Partner;state.Partner=null;
            state.InFlightGuidance=0;state.InFlightTarget=null;state.Status="需處理";state.Detail="核對另一位並行成員的回覆。";
        }
        private void TakePair(RelayProject p,string first)
        {
            foreach(var id in new[]{first,Read(p).Partner}){
                if(id==null || Read(p).InFlight!=id)return;
                var done=hub.Cards.Read(p,false).Turns.LastOrDefault(t=>t.Discussion==id);
                if(done==null || done.State!="已完成")throw new RelayRefused(done==null?"尚未確認並行工作。":done.Note);
                CommitStep(p,id,done);
            }
        }
        internal void SavePending(RelayProject p)
        {
            lock(gate){
                if(cancel!=null || !hub.BeginReview(p.Id))throw new RelayRefused("工作正在執行。");
                try{
                    var state=Read(p);var record=hub.Cards.Read(p,false);
                    var turn=record.Turns.LastOrDefault(t=>t.Discussion==state.InFlight);
                    if(turn==null || turn.State!="待存檔" || state.InFlightTarget==null)throw new RelayRefused("沒有待存檔的正文。");
                    if(!HasResult(p,state,turn)){
                        var folder=hub.Documents.WorkFolder(p,true);
                        if(!string.Equals(folder,state.Folder,StringComparison.OrdinalIgnoreCase))throw new RelayRefused("工作資料夾已改變，請從原回覆另存。");
                        string target=WorkspaceDocuments.Available(folder,Path.GetFileName(state.InFlightTarget));
                        Update(p,s=>s.InFlightTarget=target);
                        hub.Documents.Create(p,target,hub.Cards.FullReply(p,turn),turn.Id,state.Delivered);
                    }
                    lock(hub.Store.Gate){
                        record=hub.Cards.Read(p,false);turn=record.Turns.Last(t=>t.Id==turn.Id);
                        turn.State="已完成";turn.Note="已存到本機 · 沿用原回覆";record.Journal.Finish(turn,true);hub.Cards.Save(record);
                    }
                    CommitStep(p,state.InFlight,turn);
                }finally{hub.EndReview(p.Id);}
            }
        }
    }
}
