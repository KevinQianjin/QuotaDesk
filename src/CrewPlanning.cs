using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed partial class RelayController
    {
        // One read-only planner invocation, scoped to a new empty directory. The response can
        // propose descriptions, never services, permissions, file paths or execution settings.
        internal async Task<string[]> PlanTasks(RelayProject project,DiscussionSeat manager,string goal,string[] roles)
        {
            var p=CardProject(project.Id);if(p.Job!=project.Job)throw new RelayRefused("工作已變更。");
            var seat=SelectSeat(p,manager);
            if(seat.Rate!=null)AllowDeepSeek(p);
            string body=CrewState.TextCheck(goal,1400,Loc.T("目標"))+"\n"+string.Join("\n",roles.Select((r,i)=>(i+1)+"　"+CrewState.TextCheck(r,32,Loc.T("角色"))));
            var cancel=Enter(project.Id);
            var scratch=new RelayDraft{Job=p.Job,Folder=Path.Combine(Path.GetTempPath(),"QuotaDesk-"+p.Job+"-"+Guid.NewGuid().ToString("N"))};
            try{
                return await Task.Run(async ()=>{
                    Directory.CreateDirectory(scratch.Folder);
                    File.WriteAllText(Path.Combine(scratch.Folder,".quotadesk-owner"),p.Job);
                    var copy=p.Copy();copy.Root=scratch.Folder;copy.Files=new string[0];copy.Goal=goal;
                    var flow=Store.Flows.Begin(copy,Loc.T("專案規劃"),seat.Service,seat.Model);
                    try{
                        var plan=new CardPreview{Project=copy,Rate=seat.Rate,Request=new CardRequest{Target=seat.Service,Model=seat.Model,Effort=seat.Effort},Body=body,
                            Instruction="你是專案經理。把目標按列出的席位順序拆成各自的具體任務。前面的研究可並行，執行者整合並交付，驗核者列明驗收準則。每項 420 字內。只回傳 JSON {\"tasks\":[\"任務一\",\"任務二\"]}，一席一項。不執行命令，不使用工具。"};
                        var result=await InvokeCard(plan,flow,Loc.T("拆分任務"),null,cancel.Token).ConfigureAwait(false);
                        string raw=result.Text.Trim();if(raw.StartsWith("```"))raw=raw.Substring(raw.IndexOf('\n')+1).TrimEnd('`',' ','\n','\r');
                        object data;
                        try{data=RelayJson.Decode<object>(raw);}catch(Exception){throw new RelayRefused("模型沒有提供可用的任務清單，已保留原分工。");}
                        var tasks=RelayJson.List(data,"tasks").Select(v=>CrewState.TextCheck(v as string,420,Loc.T("建議任務"))).ToArray();
                        if(tasks.Length!=roles.Length)throw new RelayRefused("建議的任務數與席位數不符，已保留原分工。");
                        Store.Flows.Step(flow,FlowStage.Result,FlowState.Done,Loc.T("任務草稿已建立，等待主管確認。"),true);
                        return tasks;
                    }catch(Exception ex){Store.Flows.Stop(flow,ex,cancel.IsCancellationRequested);throw;}
                },cancel.Token);
            }finally{try{if(Directory.Exists(scratch.Folder))RelayFiles.RemoveOwned(scratch);}finally{Leave(p.Id,cancel);}}
        }
    }

    internal sealed partial class CrewSetup
    {
        private readonly CheckBox parallel=new CheckBox{Name="ParallelReaders",Text=Loc.T("並行研究"),AutoSize=true};
        private readonly CheckBox accept=new CheckBox{Name="AutoAccept",Text=Loc.T("驗收通過即結束"),AutoSize=true};
        private readonly CheckBox reviewer=new CheckBox{Name="ReviewerRole",Text=Loc.T("驗核者"),AutoSize=true};
        private readonly Label summary=Ui.Label("",Ui.Small,Ui.Muted);
        private bool native,extend,planning;
        private string criteria;
        internal bool Carry,Restart,ClearInstructions;
        private void Options()
        {
            using(var sheet=new Form{MinimumSize=new Size(470,425)}){
                var grid=QuotaToolUi.Layout(sheet,Loc.T("驗收與資料範圍"),new Size(670,525),37,-1,40,40,40,40,40,49);
                var body=Field("AcceptanceCriteria",560,true);body.Text=criteria;
                grid.Controls.Add(Ui.Label(Loc.T("交付前要逐項確認的條件"),Ui.Bold,Ui.Ink),0,0);grid.Controls.Add(body,0,1);
                var exports=new CheckBox{Text=Loc.T("允許傳送本次 CLI 直接寫出的文件正文給執行與驗核席"),Checked=native,Dock=DockStyle.Fill};
                var more=new CheckBox{Text=Loc.T("DeepSeek 遇到長度限制可再付費續寫最多兩次"),Checked=extend,Dock=DockStyle.Fill};
                var share=new CheckBox{Text=Loc.T("更換目標後沿用原對話與專案記憶"),Checked=Carry,Dock=DockStyle.Fill};
                var begin=new CheckBox{Text=Loc.T("重設協作進度，從第一輪開始（保留已有檔案）"),Checked=Restart,Dock=DockStyle.Fill};
                var clear=new CheckBox{Name="ClearCrewGuidance",Text=Loc.T("清除先前的主管指導與待傳達指示，保留進度及對話"),Checked=ClearInstructions,Dock=DockStyle.Fill};
                grid.Controls.Add(clear,0,6);
                grid.Controls.Add(exports,0,2);grid.Controls.Add(more,0,3);grid.Controls.Add(share,0,4);grid.Controls.Add(begin,0,5);
                grid.Controls.Add(WorkspaceFileUi.Button("SaveCriteria",Loc.T("套用到分工草稿"),true,()=>{
                    if(RelayFiles.HasCredential(body.Text)){MessageBox.Show(sheet,Loc.T("請移除憑證。"));return;}
                    criteria=body.Text.Trim();native=exports.Checked;extend=more.Checked;Carry=share.Checked;Restart=begin.Checked;ClearInstructions=clear.Checked;sheet.Close();
                }),0,7);
                sheet.ShowDialog(this);
            }
        }
        internal void Suggest()
        {
            if(string.IsNullOrWhiteSpace(goal.Text)){goal.Focus();summary.Text=Loc.T("請先填寫目標。");return;}
            var journal=hub.Store.Get(project.Id)==null?new WorkJournal():hub.Cards.Read(project,false).Journal;
            var choices=TaskRoutes.ServicesList.Where(s=>s!=Services.DeepSeek || hub.Api.ConnectedRegion(s).HasValue).ToList();
            Commit();var original=members.ToList();
            if(strict)choices.Remove(Services.Antigravity);
            var pick=journal.BestModel(goal.Text,choices);
            string lead=pick==null?Services.Codex:pick.Service;
            string modelId=pick==null || pick.Model==CardModels.Label(null)?null:CardModels.ModelId(pick.Model);
            string other=choices.FirstOrDefault(s=>s!=lead)??lead;bool study=WorkJournal.Kind(goal.Text)=="研究" || goal.Text.Contains("比較") || goal.Text.Contains("分析");
            members.Clear();current=-1;
            if(study){
                members.Add(new CrewMember{Service=other,Role="研究員",Task="獨立整理可查證的資料、來源及資料日期，缺資料時標記。"});
                members.Add(new CrewMember{Service=lead,Role="反方分析",Task="獨立提出反例、衡量標準與限制，把結果交給執行者。"});
            }
            members.Add(new CrewMember{Service=lead,Model=modelId,Role="執行者",Task="整合研究並執行目標，交付完整成果，修正退回的項目。",Writes=true});
            members.Add(new CrewMember{Service=choices.LastOrDefault(x=>x!=lead)??lead,Role="驗核者",Task="檢查交付物，逐項比對驗收要求。指出有問題的段落與修正方法。",Verify=true});
            var draft=RoleCatalog.Merge(original,members.ToArray());members.Clear();members.AddRange(draft);
            accept.Checked=members.Last().Reviewer && members.Any(m=>m.Writes);parallel.Checked=study && choices.Count>1;rounds.Value=2;
            Populate(0);summary.Text=Loc.T("依任務類別和可用的本機紀錄建議。請確認模型已登入，或點「AI 拆解」細分任務。");
        }
        private async void BreakDown()
        {
            if(planning)return;
            try{
                Commit();
                if(hub.Store.Get(project.Id)==null)throw new RelayRefused("請先儲存分工，再從專案開啟 AI 拆解。");
                var selected=members[current];var roles=members.Select(m=>m.Role).ToArray();
                hub.Cards.Read(project,false).Journal.CheckService(selected.Service);
                var msg=Loc.T("由 ")+selected.Service+" · "+CardModels.Label(selected.Model)+Loc.T(" 規劃一次")+(selected.Service==Services.DeepSeek?Loc.T("（付費）"):"")+Loc.T("。只傳送下列目標和角色。確認後只會更新分工草稿。\n\n")+goal.Text+"\n\n"+string.Join("、",roles);
                if(MessageBox.Show(this,msg,Loc.T("AI 專案經理"),MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
                planning=true;summary.Text=Loc.T("規劃中…  關閉視窗可停止。");foreach(Control layer in Controls)if(layer is TableLayoutPanel)layer.Enabled=false;
                var tasks=await hub.PlanTasks(project,selected.Seat(),goal.Text,roles);
                if(IsDisposed || Disposing)return;
                for(int i=0;i<tasks.Length;i++)if(!members[i].Locked)members[i].Task=tasks[i];
                LoadSeat(current);summary.Text=Loc.T("模型已拆分任務。點選各席檢查，確認後再儲存。");
            }catch(Exception ex){if(!IsDisposed)summary.Text=Loc.Notice(RelayFiles.Scrub(ex.Message));}
            finally{planning=false;if(!IsDisposed)foreach(Control layer in Controls)if(layer is TableLayoutPanel)layer.Enabled=true;}
        }
    }
}
