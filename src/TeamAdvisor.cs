using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Drawing;
using System.Windows.Forms;

namespace QuotaDesk
{
    // The draft is local. It never opens a provider, changes the project or authorizes a tool.
    internal static class TeamAdvisor
    {
        internal static string Kind(string goal)
        {
            string text=goal??"";
            if(Regex.IsMatch(text,"辯論|爭論|正反方|debate",RegexOptions.IgnoreCase))return "深度辯論";
            if(Regex.IsMatch(text,@"程式|代碼|代码|除錯|軟[體件]|软件|修復|測試|\bbug\b|code|debug|refactor",RegexOptions.IgnoreCase))return "軟件開發";
            if(Regex.IsMatch(text,"研究|論文|文獻|论文|文献|分析|比較|比较|research|compare",RegexOptions.IgnoreCase))return "學術研究";
            if(WorkspaceDocuments.Requested(text) || Regex.IsMatch(text,"報告|文件|文档|文稿|文章|撰寫|report",RegexOptions.IgnoreCase))return "文件製作";
            return "自主工作";
        }
        internal static CrewState Draft(RelayProject p,TaskCardRecord card,string goal,bool paid,bool chatOnly)
        {
            goal=CrewState.TextCheck(goal,1400,"專案目標");
            var journal=card.Journal;bool strict=journal.Privacy==WorkJournal.Strict;
            var choices=TaskRoutes.ServicesList.Where(s=>(paid || s!=Services.DeepSeek) && (!strict || s!=Services.Antigravity)).ToArray();
            string kind=Kind(goal);
            string[] roles=kind=="深度辯論"?new[]{"觀點提出者","反方辯論者","總結者"}:
                kind=="軟件開發"?new[]{"架構師","工程師","測試員","驗核者"}:
                new[]{kind=="文件製作"?"編輯":kind=="自主工作"?"專案經理":"研究員","執行者","驗核者"};
            if(WorkspaceDocuments.Requested(goal) && kind=="深度辯論")roles=new[]{"觀點提出者","反方辯論者","執行者","驗核者"};
            bool allowWriter=!chatOnly && (WorkspaceDocuments.Requested(goal) ||
                kind=="軟件開發" && Regex.IsMatch(goal,"實作|修復|修复|修改|改寫|重構|implement|fix|refactor",RegexOptions.IgnoreCase));
            var best=journal.BestModel(goal,choices);
            var members=new List<CrewMember>();
            foreach(string role in roles){
                bool editor=RoleCatalog.Writer(role);
                bool verify=role=="驗核者";
                string service=editor?(best!=null?best.Service:Services.Codex):
                    verify && paid?Services.DeepSeek:members.Count==0 && !strict?Services.Antigravity:Services.Codex;
                string model=null,effort=null;
                card.ModelChoices.TryGetValue(service,out model);
                if(editor && best!=null && best.Model!=null && best.Model!=CardModels.Label(null))
                    model=CardModels.ModelId(best.Model);
                if(service==Services.DeepSeek){
                    try{model=CardModels.Rate(p,service,model).Model;}
                    catch(RelayRefused){model=CardModels.Rate(p,service,null).Model;}
                    string level=verify || editor?"high":"low";
                    if(CardModels.DeepSeekEfforts(model).Contains(level))effort=level;
                }else if(service==Services.Antigravity)effort=CardModels.AgyEffort(model);
                else if(model!=null){
                    string chosen;
                    if(card.ModelChoices.TryGetValue(service,out chosen) && model==chosen)card.EffortChoices.TryGetValue(service,out effort);
                }
                var seat=new CrewMember{Service=service,Model=model,Effort=CardModels.CheckEffort(service,model,effort),
                    Role=role,Task=RoleCatalog.Tasks[role],Writes=editor && allowWriter,Verify=verify};
                if(!allowWriter && editor)seat.Task="僅在回覆中撰寫完整成果，不建立或修改檔案。";
                members.Add(seat);
            }
            var result=members.ToArray();
            if(card.Crew!=null && card.Crew.Members!=null)result=RoleCatalog.Merge(card.Crew.Members.ToList(),result);
            if(result.Any(m=>!choices.Contains(m.Service) || chatOnly && m.Writes))
                throw new RelayRefused("已鎖定的成員與目前的隱私、連線或唯讀設定衝突。請先調整分工。");
            if(chatOnly && WorkspaceDocuments.Requested(goal))
                throw new RelayRefused("目前選擇僅文字討論。請先關閉此設定才能建立文件。");
            return new CrewState{Goal=goal,Members=result,Rounds=1};
        }
    }

    internal sealed partial class GroupWorkspace
    {
        private void Popup(Control anchor,Action<ToolStripItemCollection> createItems)
        {
            var menu=new ContextMenuStrip();Ui.StyleMenu(menu);createItems(menu.Items);
            if(menu.Items.Count==0){menu.Dispose();return;}
            menu.Closed+=(s,e)=>{if(IsHandleCreated && !IsDisposed)BeginInvoke((Action)menu.Dispose);else menu.Dispose();};
            menu.Show(anchor,new Point(0,anchor.Height));
        }
        private void ProjectMenu()
        {
            Popup(create,items=>{
                Setting(items,"NewWorkspace",Loc.T("新增工作"),()=>{Choose(null);Navigate(WorkspaceView.Conversation);});
                if(loadFailure==null)Setting(items,"FindProject",Loc.T("搜尋工作與文件…"),FindWork);
                if(loadFailure==null)Setting(items,"ImportProject",Loc.T("匯入對話或接手…"),ShowHandoff);
                var recent=hub.Store.Listed().Take(10).ToArray();
                if(recent.Length>0)items.Add(new ToolStripSeparator());
                foreach(var work in recent){
                    var item=Setting(items,"Recent"+work.Id,RelayJson.Short(work.Name,42).Replace("&","&&"),()=>Choose(hub.Store.Get(work.Id)));
                    item.Checked=projectId==work.Id;
                }
            });
        }
        private bool HasQuote()
        {
            var p=Current;if(p==null)return false;
            var record=ViewRecord(p);
            return record.Turns.Any(t=>record.Journal.Visible(t) && t.State=="已完成" && !string.IsNullOrWhiteSpace(t.Reply));
        }
        private void AddMenu()
        {
            Popup(files,items=>{
                Setting(items,"Attach",Loc.T("附加檔案…"),ChooseFiles);
                Setting(items,"Quote",Loc.T("引用先前回覆…"),PickQuote,HasQuote());
                Setting(items,"Import",Loc.T("從 Codex 或其他工作接手…"),ShowHandoff);
                Setting(items,"Blank",Loc.T("建立空白 Word"),NewBlankFile);
                Setting(items,"BeforeSend",Loc.T("預覽共享原文"),()=>Submit(true),input.Text.Trim().Length>0);
            });
        }
        private void PickQuote()
        {
            var p=Current;if(p==null)return;
            using(var dialog=new Form()){
                var grid=QuotaToolUi.Layout(dialog,"引用先前回覆",new Size(630,432),42,-1,47);
                var record=ViewRecord(p);
                var replies=record.Turns.Where(t=>record.Journal.Visible(t) && t.State=="已完成" && !string.IsNullOrWhiteSpace(t.Reply)).Reverse().ToArray();
                if(replies.Length==0)return;
                var list=MemoryForm.Choice("QuotePicker",replies.Select(t=>t.Target+"   "+RelayJson.Short(t.Reply.Replace("\n"," "),48)).ToArray());
                var body=new RichTextBox{Dock=DockStyle.Fill,Font=Ui.Body,BackColor=Ui.Card,ForeColor=Ui.Ink,BorderStyle=BorderStyle.None,DetectUrls=false,ReadOnly=true};
                Action load=()=>body.Text=RelayJson.Short(hub.Cards.FullReply(p,replies[list.SelectedIndex]),4000);
                list.SelectedIndexChanged+=(s,e)=>load();load();
                grid.Controls.Add(list,0,0);grid.Controls.Add(body,0,1);
                var actions=new CommandStrip();grid.Controls.Add(actions,0,2);
                actions.Add(ActionButton("CancelQuote",Loc.T("取消"),false,dialog.Close));
                actions.Add(ActionButton("UseQuote",Loc.T("引用上方內容"),true,()=>dialog.DialogResult=DialogResult.OK),112,false,true);
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                quote=body.Text;quoteId=replies[list.SelectedIndex].Id;RefreshWork(true);input.Focus();
            }
        }
        private void PickPlan(string mode)
        {
            if(mode=="智慧推薦"){
                if(settings.Smart && !string.IsNullOrWhiteSpace(input.Text)){
                    var work=EnsureProject();
                    ConfigureTeam(false,-1,Suggested(work,input.Text).Members);
                    return;
                }
                settings.Single=false;settings.Smart=true;SetMode();RefreshWork(true);
                if(crewPage!=null)crewPage.ReloadScene();
                if(activeView!=WorkspaceView.Conversation)Navigate(WorkspaceView.Conversation);
                if(input.Text.Trim().Length==0){input.Focus();return;}
                if(!IsLocal(DocumentIntent(input.Text)))ReviewSuggestion(EnsureProject(),input.Text);
                return;
            }
            if(mode=="自訂團隊…"){ConfigureTeam(false);return;}
            if(mode=="我的團隊…"){
                var book=PersonalBook.Read(hub.Store);
                Popup(provider,items=>{
                    foreach(var entry in book.Templates)Setting(items,"SavedTeam",entry.Name.Replace("&","&&"),()=>ConfigureTeam(false,-1,entry.Seats));
                    if(book.Templates.Count>0)items.Add(new ToolStripSeparator());
                    Setting(items,"CreateTeam",Loc.T("新增或管理團隊…"),()=>ConfigureTeam(false));
                });
                return;
            }
            if(RoleCatalog.Presets.ContainsKey(mode)){
                var current=Current;bool strict=current==null?PersonalBook.Read(hub.Store).DefaultPrivacy==WorkJournal.Strict:ViewRecord(current).Journal.Privacy==WorkJournal.Strict;
                ConfigureTeam(false,-1,RoleCatalog.Template(mode,hub.Api.ConnectedRegion(Services.DeepSeek).HasValue,strict));
            }
        }
        private CrewState Suggested(RelayProject work,string goal)
        {
            return TeamAdvisor.Draft(work,ViewRecord(work),goal,hub.Api.ConnectedRegion(Services.DeepSeek).HasValue,settings.ChatOnly);
        }
        private void ReviewSuggestion(RelayProject p,string goal,bool inspectOnly=false)
        {
            var plan=Suggested(p,goal);plan.Validate();
            bool setup=ViewRecord(p).Crew!=null && !string.IsNullOrWhiteSpace(ViewRecord(p).Crew.Goal);
            bool paidTeam=plan.Members.Any(m=>m.Service==Services.DeepSeek);
            string folder=hub.Documents.WorkFolder(p,false);
            using(var sheet=new Form{Name="SmartProposal",MinimumSize=new Size(460,350)}){
                var rows=QuotaToolUi.Layout(sheet,Loc.T("核對分工"),new Size(710,570),54,46,-1,58);
                rows.Controls.Add(Ui.Label(Loc.T("建議團隊  ·  ")+Loc.T(TeamAdvisor.Kind(goal)),Ui.Heading,Ui.Ink),0,0);
                string outputName=WorkspaceDocuments.Requested(goal)?WorkspaceDocuments.Suggested(goal,p.Name):Loc.T("文字成果");
                rows.Controls.Add(Ui.Label(plan.Members.Length+Loc.T(" 位成員   ·   ")+outputName+(paidTeam?Loc.T("   ·   DeepSeek 另計 API 用量"):""),Ui.Bold,Ui.Muted),0,1);
                var details=LocalLocations.PathField("ProposalDetails");details.AccessibleName=Loc.T("建議分工、權限與任務");
                var panel=new Surface{Padding=new Padding(20),CornerRadius=18,Margin=new Padding(0,2,0,10)};panel.Controls.Add(details);rows.Controls.Add(panel,0,2);
                string permissionNote=paidTeam?Loc.T("DeepSeek 會使用付費 API，請先確認本輪預覽。"):Loc.T("執行時會使用所選服務的額度。");
                Action<string,Font,Color> append=(value,font,color)=>{
                    details.Select(details.TextLength,0);details.SelectionFont=font;details.SelectionColor=color;details.SelectedText=value;
                };
                int step=0;
                foreach(var member in plan.Members){
                    append((++step).ToString("00")+"   "+Loc.T(member.Role)+"     ",Ui.Bold,Ui.Ink);
                    append(member.Service+"  ·  "+CardModels.Label(member.Model)+CardModels.EffortLabel(member.Effort),Ui.Body,Ui.Muted);
                    append((member.Writes?Loc.T("  ·  可寫入"):Loc.T("  ·  唯讀"))+(member.Locked?Loc.T("  ·  已鎖定"):"")+"\n",Ui.Bold,member.Writes?Ui.Warning:Ui.Pine);
                    append(Loc.T(member.Task)+"\n\n",Ui.Body,Ui.Ink);
                }
                append(Loc.T("共享與權限\n"),Ui.Bold,Ui.Pine);
                append(permissionNote+"\n",Ui.Body,Ui.Ink);
                append(Loc.Sharing(ViewRecord(p).Journal.Sharing)+"\n",Ui.Body,Ui.Ink);
                if(plan.Members.Any(m=>m.Writes))append(Loc.T("授權資料夾   ")+folder+"\n",Ui.Body,Ui.Ink);
                append("\n"+(inspectOnly?Loc.T("目前只預覽分工。儲存後才能核對共享原文。"):setup?Loc.T("目前已有團隊。請先核對要保留的分工。"):Loc.T("下一步會儲存這份分工，確認共享原文後才會執行。")),Ui.Small,Ui.Muted);
                details.Select(0,0);details.ScrollToCaret();
                var buttons=new CommandStrip();rows.Controls.Add(buttons,0,3);
                buttons.Add(ActionButton("CancelPlan",Loc.T("取消"),false,sheet.Close));
                buttons.Add(ActionButton("AdjustPlan",Loc.T("調整分工"),setup,()=>sheet.DialogResult=DialogResult.Retry));
                if(!setup && !inspectOnly)buttons.Add(ActionButton("AdoptPlan",Loc.T("儲存並預覽"),true,()=>sheet.DialogResult=DialogResult.OK),119,false,true);
                Action fit=()=>{
                    if(!buttons.IsHandleCreated || buttons.Width<=1)return;
                    rows.RowStyles[0].Height=Ui.Heading.Height+22;
                    rows.RowStyles[1].Height=Ui.Bold.Height*2+10;
                    rows.RowStyles[3].Height=buttons.RequiredHeight(buttons.Width)+14;
                };
                sheet.Shown+=(s,e)=>{fit();buttons.Controls[0].Focus();};buttons.SizeChanged+=(s,e)=>fit();
                var result=sheet.ShowDialog(this);
                if(result==DialogResult.Retry){ConfigureTeam(false,-1,plan.Members);return;}
                if(result!=DialogResult.OK)return;
            }
            if(Current==null || Current.Job!=p.Job || hub.Documents.WorkFolder(Current,false)!=folder)throw new RelayRefused("工作資料夾已變更，請重新確認。");
            foreach(var m in plan.Members)ViewRecord(p).Journal.CheckService(m.Service);
            new CrewDirector(hub).Configure(p,plan);
            settings.Smart=false;settings.Single=false;settings.Roles=true;SetMode();
            input.Clear();SaveInput();Navigate(WorkspaceView.Studio);crewPage.ReloadScene();
            if(crewPage.StartWithGuidance(null)){quoteId=quote=null;SaveInput();}
        }
    }
}
