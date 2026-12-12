using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace QuotaDesk
{
    internal sealed partial class CrewState
    {
        public bool AutoAccept,Parallel,Skipped,ShareNative,ContinueLong;
        public string Partner,Criteria="",Verdict="",Feedback="",ProofHash,ProofPath,WriterTurn,Proof="",LastRoundKey,Alert="";
        public int Edits,Repeated;
        internal bool NeedsDocument{get{return WorkspaceDocuments.Requested(Goal);}}
        internal void ClearRun()
        {
            Skipped=false;Partner=ProofHash=ProofPath=WriterTurn=LastRoundKey=null;
            Verdict=Feedback=Proof=Alert="";Edits=Repeated=InFlightGuidance=0;
        }
    }
    internal sealed class CrewPreparation
    {
        internal string Schedule,Packet,Fingerprint,Context;
    }
    internal sealed class CrewDispatch
    {
        internal DiscussionPlan Plan;
        internal WorkspaceDocumentIntent Intent;
        internal string Hash,Path,Coverage;
        internal int Sent;
        internal bool Direct;
    }
    internal sealed partial class CrewDirector
    {
        private static void Enqueue(CrewState state,string text)
        {
            if(string.IsNullOrWhiteSpace(text))return;
            text=CrewState.TextCheck(text,800,"指導");
            if(state.PendingGuidance.Sum(t=>t.Length+1)+text.Length>3450)throw new RelayRefused("待傳達指導已滿，請待下一步接收。");
            state.Directive=text;state.PendingGuidance.Add(text);state.Instructions.Add(text);
            if(state.Instructions.Count>16)state.Instructions.RemoveAt(0);
        }

        // Both preview and dispatch use this exact builder. Only committed outputs of the current job
        // can become automatic evidence. Native files require a separate affirmative sharing choice.
        private CrewDispatch BuildSeat(RelayProject p,CrewState state,string folder,int index,string context)
        {
            var member=state.Members[index];string id=Guid.NewGuid().ToString("N");
            string phase="第 "+state.Round+" 輪 · "+member.Role;
            var job=new CrewDispatch{Coverage="發言紀錄"};
            string request=WorkspaceDocuments.Requested(state.Directive)?state.Directive:state.Goal;
            bool revise=state.Verdict=="退回" && member.Writes;
            var intent=member.Writes && (state.Delivered==null || revise)?WorkspaceDocumentIntent.Resolve(request,p.Name,false,null):null;
            if(revise && state.Delivered!=null && intent==null)intent=new WorkspaceDocumentIntent{Name=Path.GetFileName(state.Delivered)};
            job.Intent=intent;
            job.Direct=!revise && intent!=null && (intent.Blank || intent.Body!=null) && string.IsNullOrWhiteSpace(state.Directive);
            string target=intent==null?null:WorkspaceDocuments.Available(folder,intent.Name);
            string topic="專案目標\n"+state.Goal+"\n\n你的角色\n"+member.Role+"\n\n指派給你的任務\n"+member.Task;
            string directions=Directions(state,out job.Sent);
            if(directions.Length>0)topic+="\n\n主管指導（最後一則優先）\n"+directions;
            if(!string.IsNullOrWhiteSpace(state.Criteria))topic+="\n\n驗收要求\n"+state.Criteria;
            if(member.Reviewer)topic+="\n\n先核對交付物與目標。第一行只用 [PASS]、[REVISE] 或 [NEEDS_INPUT] 表示通過、退回或缺資料，再列出證據和須修正處。每一處問題都用「」引用一段可唯一定位的原文。只有摘要時不得聲稱已檢查全文。";
            if(revise)topic+="\n\n請根據驗核意見交付完整修訂稿，保留已通過內容。\n"+RelayJson.Short(state.Feedback,550);
            string excerpts=null;
            if(state.Delivered!=null && (member.Reviewer || member.Writes)){
                var file=hub.Documents.List(p).FirstOrDefault(f=>string.Equals(f.Path,state.Delivered,StringComparison.OrdinalIgnoreCase) && f.Turn==state.WriterTurn);
                if(file==null || !File.Exists(file.Path))throw new RelayRefused("交付檔案已移動或刪除，請先查看檔案櫃。");
                if(file.Observed && !state.ShareNative)job.Coverage="僅摘要，未授權傳送 CLI 文件";
                else{
                    string path=hub.Documents.PathFor(p,file.Path);
                    if(RelayFiles.Digest(path)!=file.Hash)throw new RelayRefused("交付版本已變更。請先確認本機文件，再重新交付。");
                    job.Path=path;job.Hash=file.Hash;
                    var content=RelayFiles.Content(path,true);
                    bool partial=content.Length>120000 || RelayFiles.HasCredential(content);
                    job.Coverage=partial?"節錄或遮蔽":"全文";
                    excerpts="交付文件（"+job.Coverage+"） · "+Path.GetFileName(path)+" · SHA256 "+file.Hash+"\n"+RelayJson.Short(RelayFiles.Scrub(content),120000);
                    if(RelayFiles.Digest(path)!=file.Hash)throw new RelayRefused("文件讀取期間有變動，請重新核對。");
                }
                topic+="\n本次驗核資料　"+job.Coverage;
            }
            if(topic.Length>6000)throw new RelayRefused("本輪任務與主管指導較長，請縮短任務後再確認。");
            job.Plan=hub.PreviewDiscussion(p.Id,topic,new[]{member.Seat()},1,false,null,excerpts,null,true,target!=null,id,true,target,true,phase,member.Writes,context,member.Slot);
            job.Plan.EditionParent=state.Delivered;
            job.Plan.Assignment=member.Role+"　"+member.Task+(job.Sent>0?"\n主管指導　"+directions:"");
            return job;
        }
        private static bool Pair(CrewState s)
        {
            if(!s.Parallel || s.Partner!=null || s.Next+1>=s.Members.Length)return false;
            var a=s.Members[s.Next];var b=s.Members[s.Next+1];
            return !a.Writes && !b.Writes && !a.Reviewer && !b.Reviewer && a.Service!=b.Service;
        }
        internal CrewPreparation Prepare(RelayProject p,string directive,bool attach=false,string quote=null)
        {
            p=hub.Store.Get(p.Id);var s=Read(p);s.Validate();
            if(s.Goal==CrewState.Unassigned)s.Goal=CrewState.TextCheck(directive,1400,"專案目標");
            else Enqueue(s,directive);
            if(WorkspaceDocuments.Requested(s.Directive) && !s.Members.Any(m=>m.Writes))throw new RelayRefused("這次需要文件。請先指定可寫入的執行者。");
            string context="";
            if(attach && p.Files.Length>0){
                var scoped=p.Copy();scoped.ShareContext=false;scoped.Goal=s.Goal;
                context=RelayFiles.Packet(scoped,hub.Store,true);
            }
            if(!string.IsNullOrWhiteSpace(quote)){
                if(RelayFiles.HasCredential(quote))throw new RelayRefused("請先移除引用內的憑證。");
                context+="\n## 主管引用\n"+RelayFiles.Scrub(RelayJson.Short(quote,4000));
            }
            string folder=hub.Documents.WorkFolder(p,s.Members[s.Next].Writes && (s.NeedsDocument || WorkspaceDocuments.Requested(s.Directive)));
            var policy=hub.Cards.Read(p,false).Journal;
            foreach(var member in s.Members)policy.CheckService(member.Service);
            var seats=s.Members.Select((m,i)=>(i+1)+"   "+Loc.T(m.Role)+"   ·   "+m.Service+"   "+CardModels.Label(m.Model)+CardModels.EffortLabel(m.Effort)+(m.Writes?Loc.T("   可寫入"):m.Reviewer?Loc.T("   驗核"):Loc.T("   唯讀"))+"\n     "+Loc.T(m.Task));
            string scope=s.Continuous?Loc.T("持續到你停止"):s.AutoAccept?Loc.T("通過即結束，最多修訂 ")+s.Rounds+Loc.T(" 次"):Loc.English?s.Rounds+(s.Rounds==1?" round":" rounds"):"共 "+s.Rounds+" 輪";
            string format=s.NeedsDocument || WorkspaceDocuments.Requested(s.Directive)?Loc.T("\n預計交付　")+WorkspaceDocuments.Suggested(WorkspaceDocuments.Requested(s.Directive)?s.Directive:s.Goal,p.Name):"";
            string schedule=s.Goal+format+"\n\n"+string.Join("\n\n",seats)+"\n\n"+scope+(s.Parallel?Loc.T(" · 獨立唯讀席並行"):Loc.T(" · 逐席執行"))+
                Loc.T("\n工作資料夾　")+folder+Loc.T("\n下一步　")+Loc.Phase(s.Phase())+(p.AutoReview?Loc.T("\n已啟用本機存檔核對與自動審核。"):"")+
                "\n"+Loc.Sharing(policy.Sharing)+Loc.T("\n各席會收到本次協作的先前發言，執行、驗核席會收到交付正文。")+
                (s.ShareNative?Loc.T("包含本輪 CLI 產生的受支援文件。"):Loc.T("CLI 直接寫出的文件只提供摘要。"));
            if(s.Members.Any(m=>m.Service==Services.DeepSeek)){
                int paid=s.Members.Count(m=>m.Service==Services.DeepSeek);
                schedule+=Loc.T("\nDeepSeek 每完整輪 ")+paid+Loc.T(" 席，按 API 用量計費，預算提醒額 ")+p.Budget.ToString("0.00")+" "+p.Currency+(s.ContinueLong?Loc.T("。每席截斷可再請求最多兩次。"):"。");
            }
            if(context.Length>0)schedule+=Loc.T("\n本次到暫停或結束前，所有模型席會收到下方已確認的附件或引用。");
            if(attach && p.Files.Length>0)schedule+=Loc.T("\n參考檔案　")+string.Join("、",p.Files);
            string packet="";
            foreach(int i in Enumerable.Range(s.Next,Pair(s)?2:1)){
                var step=BuildSeat(p,s,folder,i,context);var plan=step.Plan;
                packet+=s.Members[i].Role+" · "+s.Members[i].Service+"\n"+(step.Direct?"直接在本機建立文件，不呼叫模型":plan.Instruction(0)+"\n\n"+plan.Body)+"\n"+plan.LocalTarget+"\n\n";
            }
            if(context.Length>0 && !packet.Contains(context))packet+="\n後續模型會收到\n"+context;
            return new CrewPreparation{Schedule=schedule,Packet=packet,Context=context,Fingerprint=TaskCardRecords.Hash(RelayJson.Encode(new{p.Job,scope=TaskCardRecords.Scope(p),p.AutoReview,schedule,packet,context,s.Next,s.Round,s.Members,s.Criteria,s.Status,s.InFlight,s.Delivered,s.ContinueLong}))};
        }
        internal static string DisplayVerdict(string reply)
        {
            string line=(reply??"").TrimStart();
            foreach(var pair in new[]{new[]{"[PASS]","通過"},new[]{"[REVISE]","退回修改"},new[]{"[NEEDS_INPUT]","待補資料"}})
                if(line.StartsWith(pair[0],StringComparison.OrdinalIgnoreCase)){
                    string body=line.Substring(pair[0].Length).TrimStart();
                    return Loc.T(pair[1])+(body.Length==0?"":"　"+body);
                }
            return reply;
        }
        private static string VerdictOf(string answer)
        {
            var first=(answer??"").TrimStart().Split('\n')[0].Trim('*',' ','#','\r');
            if(Regex.IsMatch(first,@"^\[NEEDS_INPUT\]|^(資料不足|需要補充|待補資料)",RegexOptions.IgnoreCase))return "待補資料";
            if(Regex.IsMatch(first,@"^\[REVISE\]|退回|不通過|未通過|未達標|驗核失敗|需要修改|^REJECT\b|^FAIL\b",RegexOptions.IgnoreCase))return "退回";
            if(Regex.IsMatch(first,@"^\[PASS\]|^(?:驗核|驗收|審核)?通過(?:$|[，。 ：])",RegexOptions.IgnoreCase))return "通過";
            return "未判定";
        }
        private static void RecordOutcome(CrewState s,CardTurn turn,string role)
        {
            int seat=s.Next;bool review=s.Members[seat].Reviewer;
            if(s.Members[seat].Writes && (s.Delivered==null || s.WriterTurn==turn.Id)){
                s.Verdict="";s.Feedback="";s.WriterTurn=turn.Id;
            }
            if(review){
                string verdict=VerdictOf(turn.Reply);
                if((s.AutoAccept || s.Delivered!=null) && verdict=="未判定")verdict="待補資料";
                if(verdict=="通過" && (s.Delivered!=null && (s.Proof!="全文" || s.ProofPath!=s.Delivered || RelayFiles.Digest(s.Delivered)!=s.ProofHash) || s.AutoAccept && !(turn.Reply??"").TrimStart().StartsWith("[PASS]",StringComparison.Ordinal)))
                    verdict="待補資料";
                if(s.Reports.Count>0)s.Reports.Last().Decision=verdict;
                if(s.Verdict!="退回" || verdict=="退回"){
                    s.Verdict=verdict;s.Feedback=RelayJson.Short(turn.Reply??"",1200);
                }
            }
            s.Advance();s.Detail=role+"已回覆";
            bool end=s.Next==0;
            if(end && s.Continuous){
                var fingerprint=TaskCardRecords.Hash(string.Join("\n",s.Reports.Skip(Math.Max(0,s.Reports.Count-s.Members.Length)).Select(r=>Regex.Replace(r.Text??"",@"\s",""))));
                s.Repeated=fingerprint==s.LastRoundKey?s.Repeated+1:0;s.LastRoundKey=fingerprint;
                s.Alert=s.Repeated>=2?"連續三輪回覆相同。可補充指導、調整方向或暫停。":"";
            }
            if(review && s.Verdict=="待補資料" && !s.Continuous){
                s.Next=seat;if(end)s.Round--;s.Status="待補資料";s.Detail="請補充資料或要求明確驗核結論。"+RelayJson.Short(s.Feedback,100);return;
            }
            if(!end)return;
            if(s.Skipped && !s.Continuous){s.Status="已略過";s.Detail="有步驟已略過，未通過完整驗收。";return;}
            if(s.NeedsDocument && !File.Exists(s.Delivered)){s.Status="待交付";s.Detail="尚未取得要求的文件。";s.Next=Math.Max(0,Array.FindIndex(s.Members,m=>m.Writes));return;}
            if(s.Verdict=="退回"){
                int writer=Array.FindLastIndex(s.Members,m=>m.Writes);
                s.Next=Math.Max(0,writer);s.Detail="驗核退回 · "+RelayJson.Short(s.Feedback,120);
                if(s.Continuous || writer>=0 && (s.AutoAccept?s.Edits<s.Rounds:s.Round<=s.Rounds)){s.Edits++;s.Status="待接續";}
                else s.Status="待修正";
            }else if(s.AutoAccept && s.Verdict=="通過"){s.Status="已完成";s.Detail="內容驗收通過";}
            else if(s.AutoAccept){s.Status="待驗收";s.Detail="還沒有明確的驗收結果。";}
        }
        private static void Remember(TaskCardRecord card,CardTurn turn,RelayExport file)
        {
            var s=card.Crew;var journal=card.Journal;
            if(!journal.Capture)return;
            var report=s.Reports.LastOrDefault(r=>r.Turn==turn.Id);
            if(file!=null)journal.Artifact=Path.GetFileName(file.Path)+" · "+file.Hash.Substring(0,10);
            journal.Goal=s.Goal;journal.Open=s.Status=="已完成"?"":s.Status+"　"+s.Phase();
            if(report!=null){
                var m=s.Members[report.Seat];
                journal.Observe(turn,m.Slot,m.Role,file==null?null:Path.GetFileName(file.Path)+" · "+file.Hash.Substring(0,10),
                    s.Next==0 || s.Status=="已完成",s.Status=="已完成");
            }
            journal.Add(turn.Phase+" · "+turn.Target+"　"+RelayJson.Short(turn.Reply??"",170));
            if(report!=null && report.Decision!=null)journal.AddItem(new MemoryItem{Kind="驗收紀錄",Turn=turn.Id,
                Source=report.Phase,Text=report.Phase+" · "+report.Decision+" · "+report.Coverage+" "+journal.Artifact});
            if(report!=null && report.Decision=="退回")journal.AddItem(new MemoryItem{Kind="經驗",Turn=turn.Id,Private=true,Source=report.Phase+" · 退回原因",Text=WorkJournal.Extract(s.Feedback)});
            if(s.Verdict=="通過" || s.Verdict=="退回")journal.Mark(s.WriterTurn,s.Verdict=="通過",s.Edits);
        }
    }
}
