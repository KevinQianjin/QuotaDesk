using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace QuotaDesk
{
    internal sealed class CrewMember
    {
        public string Service,Model,Effort,Role,Task,Avatar;
        internal int Appearance(int seat)
        {
            int index=StudioCast.Index(Avatar);
            return index<0?Math.Max(0,Math.Min(5,seat)):index;
        }
        public bool Writes;
        internal DiscussionSeat Seat(){return new DiscussionSeat{Service=Service,Model=Model,Effort=Effort};}
        public override string ToString(){return Role+" · "+Service;}
    }

    internal sealed class CrewReport
    {
        public int Seat;
        public string Turn,Phase,Text,File;
        public override string ToString(){return Phase+"  ·  "+RelayJson.Short(Text,62);}
    }

    internal sealed class CrewState
    {
        public CrewMember[] Members;
        public string Goal="",Status="尚未開始",Detail="",Directive="",InFlight,InFlightTarget,Folder,Delivered;
        public long Round=1;
        public int Next,Rounds=1,InFlightGuidance;
        public bool Continuous;
        public bool? Motion;
        public int Quality {get;set;}
        public List<string> Instructions=new List<string>(),PendingGuidance=new List<string>();
        public List<CrewReport> Reports=new List<CrewReport>(),History=new List<CrewReport>();

        internal static CrewState Defaults(bool withDeepSeek)
        {
            var members=new List<CrewMember>{
                new CrewMember{Service=Services.Antigravity,Role="觀點提出者",Task="提出方案，交代採用的理由與待解決問題。"},
                new CrewMember{Service=Services.Codex,Role="執行者",Task="在工作資料夾完成交付物，回報實際結果。",Writes=true}};
            if(withDeepSeek)members.Add(new CrewMember{Service=Services.DeepSeek,Role="驗核者",Task="比對目標與成果，列出通過項目和需要修正的地方。"});
            return new CrewState{Members=members.ToArray()};
        }

        internal void Validate()
        {
            if(Members==null || Members.Length<2 || Members.Length>6)throw new RelayRefused("請安排 2 到 6 個模型席位。");
            TextCheck(Goal,1400,"專案目標");
            if(Rounds<1 || Rounds>100)throw new RelayRefused("固定輪數可選 1 到 100。");
            foreach(var m in Members){
                if(m==null || !TaskRoutes.ServicesList.Contains(m.Service))throw new RelayRefused("請為每個席位選擇工具。");
                TextCheck(m.Role,32,"角色");TextCheck(m.Task,420,"任務");CardModels.ModelId(m.Model);CardModels.CheckEffort(m.Service,m.Model,m.Effort);
            }
        }

        internal static string TextCheck(string value,int limit,string label)
        {
            value=(value??"").Trim();
            if(value.Length==0 || value.Length>limit || RelayFiles.HasCredential(value))throw new RelayRefused(label+"請填寫 1 到 "+limit+" 字，並移除憑證。");
            return value;
        }

        internal string Phase(){return "第 "+Round+" 輪 · "+Members[Next].Role;}
        internal void Advance()
        {
            InFlight=InFlightTarget=null;InFlightGuidance=0;Next++;
            if(Next>=Members.Length){Next=0;Round++;}
            Status=!Continuous && Round>Rounds?"已完成":"待接續";
        }
    }

    // One coordinator belongs to the dashboard's command room. Each dispatch has a durable
    // identifier before the provider sees it, so reopening never silently replays a paid turn.
    internal sealed class CrewDirector
    {
        private readonly RelayController hub;
        private readonly object gate=new object();
        private CancellationTokenSource cancel;
        private bool pause;
        internal bool Running{get{lock(gate)return cancel!=null;}}
        internal CrewDirector(RelayController controller){hub=controller;}
        internal CrewState Read(RelayProject p)
        {return hub.Cards.Read(p,false).Crew??CrewState.Defaults(hub.Api.ConnectedRegion(Services.DeepSeek).HasValue);}

        private void Update(RelayProject p,Action<CrewState> edit)
        {
            lock(hub.Store.Gate){
                var current=hub.Store.Get(p.Id);
                if(current==null || current.Closed || current.HiddenFromList || current.Job!=p.Job || hub.Store.ResetPending)throw new RelayRefused("專案已關閉或變更。");
                var record=hub.Cards.Read(current,false);
                if(record.Crew==null)record.Crew=CrewState.Defaults(hub.Api.ConnectedRegion(Services.DeepSeek).HasValue);
                edit(record.Crew);hub.Cards.Save(record);
            }
        }

        internal void Configure(RelayProject p,CrewState settings)
        {
            settings.Validate();
            lock(gate){
                if(cancel!=null)throw new RelayRefused("暫停協作後即可重新分工。");
                Update(p,s=>{
                    if(s.Goal!=settings.Goal.Trim()){s.Directive="";s.Instructions.Clear();s.PendingGuidance.Clear();}
                    s.History.AddRange(s.Reports);if(s.History.Count>48)s.History.RemoveRange(0,s.History.Count-48);
                    s.Goal=settings.Goal.Trim();s.Members=settings.Members;s.Rounds=settings.Rounds;s.Continuous=settings.Continuous;
                    s.Round=1;s.Next=0;s.InFlight=s.InFlightTarget=null;s.Delivered=null;s.Reports.Clear();s.Status="尚未開始";s.Detail="";
                });
            }
        }

        internal void SetAppearances(RelayProject project,CrewMember[] expected,Dictionary<int,string> changes)
        {
            if(changes.Count==0)return;
            Update(project,s=>{
                foreach(var index in changes.Keys){
                    if(index>=s.Members.Length || s.Members[index].Service!=expected[index].Service || s.Members[index].Role!=expected[index].Role || s.Members[index].Model!=expected[index].Model)
                        throw new RelayRefused("席位分工已變更，請重新選擇人物。");
                }
                foreach(var pair in changes)s.Members[pair.Key].Avatar=pair.Value;
            });
        }
        internal void SetQuality(RelayProject p,int quality){Update(p,s=>s.Quality=Math.Max(0,Math.Min(2,quality)));}
        internal void SetMotion(RelayProject p,bool value){Update(p,s=>s.Motion=value);}

        internal void Guide(RelayProject p,string text)
        {
            text=CrewState.TextCheck(text,800,"指導");
            Update(p,s=>{s.Directive=text;s.PendingGuidance.Add(text);s.Instructions.Add(text);if(s.Instructions.Count>16)s.Instructions.RemoveAt(0);});
        }

        private void CommitStep(RelayProject p,string id,CardTurn turn)
        {
            var files=hub.Documents.List(p).Where(f=>f.Turn==turn.Id && File.Exists(f.Path)).ToList();
            Update(p,s=>{
                if(s.InFlight!=id)throw new RelayRefused("這個席位已經變更，請重新查看進度。");
                string target=s.InFlightTarget;
                if(target!=null && !files.Any(f=>string.Equals(f.Path,target,StringComparison.OrdinalIgnoreCase)))
                    throw new RelayRefused(turn.Note??"本步尚未產生要求的文件。");
                if(target!=null)s.Delivered=target;
                int sent=Math.Min(s.InFlightGuidance,s.PendingGuidance.Count);if(sent>0)s.PendingGuidance.RemoveRange(0,sent);
                string summary=RelayJson.Short(ReplyDocument.Normalize(turn.Reply),150),phase=s.Phase(),role=s.Members[s.Next].Role;
                if(files.Any(f=>f.Reviewed))summary="文件自動審核通過。"+summary;
                if(files.Count==0)s.Reports.Add(new CrewReport{Seat=s.Next,Turn=turn.Id,Phase=phase,Text=summary});
                else foreach(var file in files)s.Reports.Add(new CrewReport{Seat=s.Next,Turn=turn.Id,Phase=phase,Text=summary,File=file.Path});
                if(s.Reports.Count>48)s.Reports.RemoveRange(0,s.Reports.Count-48);
                s.Advance();s.Detail=role+"已完成";
            });
        }
        private bool HasResult(RelayProject p,CrewState state,CardTurn turn)
        {
            if(turn==null)return false;
            if(state.InFlightTarget==null && turn.State=="已完成")return true;
            return hub.Documents.List(p).Any(f=>f.Turn==turn.Id && File.Exists(f.Path) &&
                (state.InFlightTarget==null || string.Equals(f.Path,state.InFlightTarget,StringComparison.OrdinalIgnoreCase)));
        }
        internal void Resolve(RelayProject p,bool skip)
        {
            lock(gate){
                if(cancel!=null || hub.Busy(p.Id))return;
                var state=Read(p);if(state.InFlight==null)return;
                var turn=hub.Cards.Read(p,false).Turns.LastOrDefault(t=>t.Discussion==state.InFlight);
                if(HasResult(p,state,turn)){CommitStep(p,state.InFlight,turn);return;}
                Update(p,s=>{
                    if(s.InFlight!=state.InFlight)return;
                    if(skip)s.Advance();
                    else{s.InFlight=s.InFlightTarget=null;s.InFlightGuidance=0;s.Status="待接續";}
                    s.Detail="";
                });
            }
        }
        internal Task CheckPending(RelayProject p)
        {
            lock(gate){
                if(cancel!=null || !hub.BeginReview(p.Id))throw new RelayRefused("這項工作正在執行。");
                cancel=new CancellationTokenSource();var token=cancel.Token;
                return Task.Run(()=>{
                    try{
                        var state=Read(p);if(state.InFlight==null)return;
                        var turn=hub.Cards.Read(p,false).Turns.LastOrDefault(t=>t.Discussion==state.InFlight);
                        if(turn==null)throw new RelayRefused("尚無可核對的本輪回報。");
                        if(!HasResult(p,state,turn)){
                            if(turn.Target!=Services.Codex)throw new RelayRefused("這一步沒有 Codex 的本輪回報。");
                            hub.RestoreCrewReply(p,state,turn,token);
                            turn=hub.Cards.Read(p,false).Turns.Last(t=>t.Id==turn.Id);
                        }
                        token.ThrowIfCancellationRequested();CommitStep(p,state.InFlight,turn);
                    }catch(Exception ex){TryEnd(p,token.IsCancellationRequested?"已停止":"需處理",RelayJson.Short(RelayFiles.Scrub(ex.Message),1000));throw;}
                    finally{hub.EndReview(p.Id);lock(gate){cancel.Dispose();cancel=null;pause=false;}}
                });
            }
        }

        internal void Pause(){lock(gate)pause=true;}
        internal void Stop(){lock(gate){pause=true;if(cancel!=null)cancel.Cancel();}}

        internal Task Start(RelayProject p)
        {
            lock(gate){
                if(cancel!=null || hub.Busy(p.Id))throw new RelayRefused("這項工作正在執行。");
                var state=Read(p);state.Validate();
                if(state.InFlight!=null)throw new RelayRefused("上次停在執行中，請先核對紀錄，再選擇重試或略過該步。");
                if(state.Status=="已完成")throw new RelayRefused("本次協作已完成。可在分工設定開始新一輪專案。");
                if(state.Members.Any(m=>m.Service==Services.DeepSeek) && !hub.Api.ConnectedRegion(Services.DeepSeek).HasValue)throw new RelayRefused("請先在主頁連接 DeepSeek 金鑰，或在分工設定改用已連接的工具。");
                string folder=hub.Documents.WorkFolder(p,true);
                Update(p,s=>{s.Status="進行中";s.Detail="";s.Folder=folder;});
                cancel=new CancellationTokenSource();pause=false;var token=cancel.Token;
                return Task.Run(()=>Run(p,folder,token));
            }
        }

        private async Task Run(RelayProject p,string folder,CancellationToken token)
        {
            try{
                while(true){
                    token.ThrowIfCancellationRequested();
                    lock(gate){if(pause){Update(p,s=>s.Status="已暫停");return;}}
                    var current=hub.Store.Get(p.Id);
                    if(current==null || current.Job!=p.Job || current.HiddenFromList || current.Closed ||
                        !string.Equals(folder,hub.Documents.WorkFolder(current,false),StringComparison.OrdinalIgnoreCase))
                        throw new RelayRefused("工作專案或資料夾已變更，協作已暫停。");
                    var state=Read(current);if(state.Status=="已完成")return;
                    var member=state.Members[state.Next];
                    string id=Guid.NewGuid().ToString("N");string phase=state.Phase();
                    var intent=member.Writes && state.Delivered==null?WorkspaceDocumentIntent.Resolve(state.Goal,current.Name,false,null):null;
                    bool direct=intent!=null && (intent.Blank || intent.Body!=null) && string.IsNullOrWhiteSpace(state.Directive);
                    string target=intent==null?null:WorkspaceDocuments.Available(folder,intent.Name);
                    string topic="專案目標\n"+state.Goal+"\n\n你的角色\n"+member.Role+"\n\n指派給你的任務\n"+member.Task;
                    int sent;string directions=Directions(state,out sent);
                    if(directions.Length>0)topic+="\n\n主管最新指導（最近一則優先）\n"+directions;
                    string excerpts=Evidence(current,folder);
                    var plan=hub.PreviewDiscussion(current.Id,topic,new[]{member.Seat()},1,false,null,excerpts,null,true,target!=null,id,true,target,true,phase,member.Writes);
                    Update(p,s=>{s.InFlight=id;s.InFlightTarget=target;s.InFlightGuidance=direct?0:sent;s.Status="進行中";s.Detail=phase+" · "+member.Service;});
                    var before=member.Writes && target==null && member.Service!=Services.DeepSeek?hub.Documents.NativeSnapshot(folder):null;
                    token.ThrowIfCancellationRequested();
                    if(direct){
                        if(!hub.BeginReview(current.Id))throw new RelayRefused("工作正在使用中。");
                        try{
                            token.ThrowIfCancellationRequested();
                            hub.PublishRoomActivity(p.Id,id,"typing");
                            if(intent.Blank)hub.Documents.CreateBlank(current,target,id);else hub.Documents.CreateLiteral(current,target,intent.Body,id);
                            lock(hub.Store.Gate){
                                var record=hub.Cards.Read(current,false);
                                record.Turns.Add(new CardTurn{Id=id,Discussion=id,Phase=phase,Message=topic,Target="QuotaDesk",State="已完成",Time=DateTime.UtcNow.Ticks,
                                    Reply="已依"+member.Role+"的任務建立「"+Path.GetFileName(target)+"」。",Note="由本機建立，無模型呼叫。"});
                                hub.Cards.Save(record);
                            }
                        }finally{hub.EndReview(current.Id);}
                    }else{
                        await hub.RunDiscussion(plan,token).ConfigureAwait(false);
                    }
                    var completed=hub.Cards.Read(current,false).Turns.LastOrDefault(t=>t.Discussion==id);
                    if(completed==null || completed.State!="已完成")throw new RelayRefused("本步尚未確認完成。");
                    if(before!=null)hub.Documents.TrackNative(current,folder,before,completed.Id);
                    CommitStep(p,id,completed);
                    if(Read(p).Status=="已完成")return;
                    await Task.Delay(180,token).ConfigureAwait(false);
                }
            }catch(OperationCanceledException){TryEnd(p,"已停止","已取消後續呼叫。");}
            catch(Exception ex){TryEnd(p,token.IsCancellationRequested?"已停止":"需處理",RelayJson.Short(RelayFiles.Scrub(ex.Message),1000));}
            finally{lock(gate){cancel.Dispose();cancel=null;pause=false;}}
        }

        private void TryEnd(RelayProject p,string status,string detail)
        {
            if(hub.Store.ResetPending)return;
            var active=hub.Store.Get(p.Id);if(active==null || active.Closed || active.HiddenFromList || active.Job!=p.Job)return;
            Update(p,s=>{s.Status=status;s.Detail=detail;});
        }

        private static string Directions(CrewState state,out int sent)
        {
            bool pending=state.PendingGuidance.Count>0;
            var queue=pending?state.PendingGuidance.AsEnumerable():state.Instructions.AsEnumerable().Reverse();
            var batch=new List<string>();int size=0;
            foreach(string line in queue){if(size+line.Length+1>3450)break;batch.Add(line);size+=line.Length+1;}
            sent=pending?batch.Count:0;if(!pending)batch.Reverse();return string.Join("\n",batch);
        }

        private string Evidence(RelayProject p,string folder)
        {
            var parts=new List<string>();
            foreach(var file in hub.Documents.List(p).Where(f=>!f.Observed && string.Equals(Path.GetDirectoryName(f.Path),folder,StringComparison.OrdinalIgnoreCase)).Take(3)){
                try{string path=hub.Documents.PathFor(p,file.Path);var info=new FileInfo(path);
                    if(info.Exists && info.Length<=1024*1024)parts.Add(info.Name+"\n"+RelayJson.Short(RelayFiles.Content(path,true),1000));
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
            return parts.Count==0?null:"工作資料夾內最近的成果節錄\n"+string.Join("\n\n",parts);
        }
    }

    internal sealed partial class RelayController
    {
        internal event Action<string,string,string> RoomActivity;
        internal void PublishRoomActivity(string project,string run,string kind){var notify=RoomActivity;if(notify!=null)notify(project,run,kind);}
        internal void RemindQuota(RelayProject p,string service)
        {
            var sample=depleted==null?null:depleted(service);
            if(sample.HasValue)Store.Remind(p,"quota/"+service+"/"+sample.Value.Ticks,service+" 最近回報額度用盡，仍會送出本輪工作。");
        }
    }
}
