using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed partial class CrewSetup : Form
    {
        private readonly RelayController hub;
        // Role names are editable. Keep the canonical key for role rules and for existing projects.
        private string SelectedRole
        {
            get { string value=role.Text.Trim();
                return RoleCatalog.Tasks.Keys.Concat(new[]{"自訂角色"}).FirstOrDefault(k=>Loc.T(k)==value)??value; }
        }
        private readonly RelayProject project;
        private readonly List<CrewMember> members;
        private readonly ListBox roster=new ListBox{Name="CrewRoster",Dock=DockStyle.Fill,IntegralHeight=false,BorderStyle=BorderStyle.None};
        private readonly TextBox goal=Field("CrewGoal",1400,true),task=Field("CrewTask",420,true);
        private readonly ComboBox service=new SettingsChoice{Name="CrewService",DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill};
        private readonly ComboBox role=new ComboBox{Name="CrewRole",DropDownStyle=ComboBoxStyle.DropDown,Dock=DockStyle.Fill,MaxLength=32};
        private readonly CheckBox writes=new CheckBox{Name="CrewWrites",Text=Loc.T("可在工作資料夾寫入"),Dock=DockStyle.Fill,AutoSize=true};
        private readonly CheckBox continuous=new CheckBox{Name="CrewContinuous",Text=Loc.T("持續討論"),AutoSize=true};
        private readonly NumericUpDown rounds=new NumericUpDown{Name="CrewRounds",Minimum=1,Maximum=100,Width=57};
        private readonly Label model=Ui.Label("",Ui.Small,Ui.Muted);
        private bool loading;
        private int current=-1;
        private readonly CheckBox autoReview=new CheckBox{Name="CrewAutoReview",Text=Loc.T("核對存檔及自動套用通過檢查的草稿"),AutoSize=true,Anchor=AnchorStyles.Left};
        internal bool AutomaticReview{get{return autoReview.Checked;}}
        internal CrewState Settings{get;private set;}
        private static TextBox Field(string name,int max,bool multi)
        {return new TextBox{Name=name,BackColor=Ui.Card,ForeColor=Ui.Ink,Multiline=multi,MaxLength=max,Dock=DockStyle.Fill,ScrollBars=multi?ScrollBars.Vertical:ScrollBars.None};}
        internal CrewSetup(RelayController controller,RelayProject p,CrewState initial)
        {
            hub=controller;project=p;members=RelayJson.Decode<CrewMember[]>(RelayJson.Encode(initial.Members)).ToList();
            strict=controller.Cards.Read(p,false).Journal.Privacy==WorkJournal.Strict;
            foreach(var m in members)if(m.Writes && m.Slot!=null)writers.Add(WriterKey(m));
            Name="CrewSetup";FormBorderStyle=FormBorderStyle.Sizable;MinimumSize=new Size(700,606);
            var grid=QuotaToolUi.Layout(this,Loc.T("成員與分工"),new Size(1010,770),45,78,-1,39,39,42,48);
            var top=new CommandStrip();grid.Controls.Add(top,0,0);top.Add(Ui.Label(Loc.T("專案目標"),Ui.Bold,Ui.Ink),100,true);
            var grant=WorkspaceFileUi.Button("AssignWriter",Loc.T("指定執行者"),false,()=>{
                if(current<0)return;writes.Checked=true;role.Text=Loc.T("執行者");task.Text=Loc.T("整合建議，建立並核對要求的交付文件。");Commit();
                summary.Text=Loc.T("已指定選取的成員，儲存分工後生效。");
            });
            Action refreshGrant=()=>grant.Visible=!members.Any(m=>m.Writes);
            top.Add(grant);goal.TextChanged+=(s,e)=>refreshGrant();roster.SelectedIndexChanged+=(s,e)=>refreshGrant();
            writes.CheckedChanged+=(s,e)=>{if(!loading && IsHandleCreated)BeginInvoke(refreshGrant);};
            var templates=WorkspaceFileUi.Button("CrewTemplates",Loc.T("團隊模板 ▾"),false,()=>{});
            templates.Click+=(s,e)=>Templates(templates);top.Add(templates);
            top.Add(WorkspaceFileUi.Button("SuggestTeam",Loc.T("建議分工"),false,Suggest));
            top.Add(WorkspaceFileUi.Button("PlanTasks",Loc.T("AI 拆解"),false,BreakDown));
            top.Add(WorkspaceFileUi.Button("WorkflowOptions",Loc.T("驗收與資料…"),false,Options));
            FormClosing+=(s,e)=>{if(planning)hub.Cancel(project.Id);};
            goal.Text=initial.Goal;goal.BorderStyle=BorderStyle.None;
            var brief=new Surface{Padding=new Padding(15,10,11,9),CornerRadius=14,Margin=new Padding(0,2,0,8)};
            brief.Controls.Add(goal);grid.Controls.Add(brief,0,1);
            var split=Ui.Table(2,1);Ui.Col(split,-34);Ui.Col(split,-66);Ui.Row(split,-1);grid.Controls.Add(split,0,2);
            var left=Ui.Table(1,3);Ui.Col(left,-1);Ui.Row(left,33);Ui.Row(left,-1);Ui.Row(left,43);left.Padding=new Padding(5,0,11,0);split.Controls.Add(left,0,0);
            left.Controls.Add(Ui.Label(Loc.T("執行順序"),Ui.Bold,Ui.Ink),0,0);
            roster.BackColor=Ui.Page;roster.ForeColor=Ui.Ink;roster.DrawMode=DrawMode.OwnerDrawFixed;
            roster.ItemHeight=Math.Max(55,Ui.Bold.Height+Ui.Small.Height+24);
            roster.DrawItem+=DrawMember;left.Controls.Add(roster,0,1);
            var changes=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};left.Controls.Add(changes,0,2);
            foreach(var button in new[]{Small("CrewAdd","＋",()=>Change(1)),Small("CrewRemove","－",()=>Change(-1)),Small("CrewUp","↑",()=>MoveSeat(-1)),Small("CrewDown","↓",()=>MoveSeat(1))})changes.Controls.Add(button);
            var surface=new Surface{Padding=new Padding(18,10,18,14),CornerRadius=18};split.Controls.Add(surface,1,0);
            var panel=Ui.Table(1,7);Ui.Col(panel,-1);foreach(int h in new[]{24,35,36,26,33,-1,38})Ui.Row(panel,h);surface.Controls.Add(panel);
            panel.Controls.Add(Ui.Label(Loc.T("模型"),Ui.Small,Ui.Muted),0,0);
            var tools=new CommandStrip();panel.Controls.Add(tools,0,1);
            service.Items.AddRange(TaskRoutes.ServicesList);tools.Add(service,100,true);
            tools.Add(WorkspaceFileUi.Button("CrewModel",Loc.T("型號與推理"),false,ChooseModel));
            tools.Add(WorkspaceFileUi.Button("CrewSeatAppearance",Loc.T("人物"),false,()=>{
                if(current<0)return;using(var picker=new SeatAppearance(members.ToArray(),current,true))
                    if(picker.ShowDialog(this)==DialogResult.OK)members[current].Avatar=picker.Avatar;
            }));
            Action fitTools=()=>{if(tools.IsHandleCreated)panel.RowStyles[1].Height=tools.RequiredHeight(Math.Max(1,tools.Width));};
            tools.SizeChanged+=(s,e)=>fitTools();VisibleChanged+=(s,e)=>fitTools();
            panel.Controls.Add(model,0,2);
            panel.Controls.Add(Ui.Label(Loc.T("角色與任務"),Ui.Small,Ui.Muted),0,3);
            role.Items.AddRange(RoleCatalog.Tasks.Keys.Concat(new[]{"自訂角色"}).Select(Loc.T).Cast<object>().ToArray());
            role.Name="CrewRole";role.AccessibleName=Loc.T("工作角色（可選或直接輸入）");role.MaxDropDownItems=12;
            role.SelectionChangeCommitted+=(s,e)=>{
                if(loading || !IsHandleCreated)return;
                int seat=current;
                BeginInvoke((Action)(()=>{if(!IsDisposed && current==seat)SetRole();}));
            };
            role.BackColor=Ui.Pale;role.ForeColor=Ui.Ink;role.FlatStyle=FlatStyle.Standard;panel.Controls.Add(role,0,4);
            var taskBox=new Panel{Dock=DockStyle.Fill,BackColor=Ui.Pale,Padding=new Padding(10,8,8,6)};
            task.BorderStyle=BorderStyle.None;task.BackColor=Ui.Pale;taskBox.Controls.Add(task);panel.Controls.Add(taskBox,0,5);
            var permissions=new CommandStrip();permissions.Add(writes);permissions.Add(reviewer);permissions.Add(locked);panel.Controls.Add(permissions,0,6);
            writes.CheckedChanged+=(s,e)=>{if(!loading && writes.Checked)reviewer.Checked=false;};
            reviewer.CheckedChanged+=(s,e)=>{if(!loading && reviewer.Checked)writes.Checked=false;};
            locked.CheckedChanged+=(s,e)=>{if(!loading)Commit();};
            role.TextChanged+=(s,e)=>{if(!loading){
                if(!RoleCatalog.Writer(SelectedRole))writes.Checked=false;
                reviewer.Checked=new CrewMember{Role=SelectedRole}.Reviewer;
            }};
            var limit=new CommandStrip();grid.Controls.Add(limit,0,3);
            var label=Ui.Label(Loc.T("執行輪數"),Ui.Small,Ui.Muted);limit.Add(label,82);limit.Add(rounds,68);limit.Add(continuous);limit.Add(accept);limit.Add(parallel);
            rounds.Value=Math.Max(1,Math.Min(100,initial.Rounds));continuous.Checked=initial.Continuous;rounds.Enabled=!continuous.Checked;
            continuous.CheckedChanged+=(s,e)=>{rounds.Enabled=!continuous.Checked;if(continuous.Checked)accept.Checked=false;};
            accept.CheckedChanged+=(s,e)=>{label.Text=accept.Checked?Loc.T("修訂上限"):Loc.T("執行輪數");if(accept.Checked)continuous.Checked=false;};
            accept.Checked=initial.AutoAccept;parallel.Checked=initial.Parallel;
            criteria=initial.Criteria;native=initial.ShareNative;extend=initial.ContinueLong;
            autoReview.Checked=p.AutoReview;grid.Controls.Add(autoReview,0,4);
            summary.Text=Loc.T("選中一位模型後，可請它拆解所有任務。儲存同一目標會保留進度。");summary.Dock=DockStyle.Fill;summary.AutoEllipsis=true;grid.Controls.Add(summary,0,5);
            Action resize=()=>{if(!IsHandleCreated)return;
                grid.RowStyles[0].Height=top.RequiredHeight(Math.Max(10,top.Width))+6;
                grid.RowStyles[3].Height=limit.RequiredHeight(Math.Max(10,limit.Width))+6;
                panel.RowStyles[6].Height=permissions.RequiredHeight(Math.Max(10,permissions.Width))+4;
                panel.RowStyles[0].Height=Ui.Small.Height+10;
                panel.RowStyles[2].Height=Ui.Small.Height+14;
                panel.RowStyles[3].Height=Ui.Small.Height+10;
                panel.RowStyles[4].Height=role.PreferredHeight+9;
                grid.RowStyles[4].Height=Math.Max(autoReview.PreferredSize.Height+8,Ui.Body.Height+14);
                grid.RowStyles[5].Height=Ui.Small.Height+20;
                grid.RowStyles[6].Height=Math.Max(46,Ui.Body.Height+25);
                left.RowStyles[0].Height=Ui.Bold.Height+14;
                if(panel.Height>0 && panel.Height<Ui.Body.Height*13){
                    grid.RowStyles[1].Height=Ui.Body.Height*2+23;
                }else grid.RowStyles[1].Height=Ui.Body.Height*2+42;
            };grid.SizeChanged+=(s,e)=>resize();top.MetricsChanged+=resize;Shown+=(s,e)=>resize();
            var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft};
            var ok=WorkspaceFileUi.Button("CrewSetupSave",Loc.T("儲存分工"),true,Save);bar.Controls.Add(ok);
            var back=WorkspaceFileUi.Button("CrewSetupCancel",Loc.T("取消"),false,Close);bar.Controls.Add(back);grid.Controls.Add(bar,0,6);CancelButton=back;
            service.SelectedIndexChanged+=(s,e)=>{if(!loading && current>=0){members[current].Model=members[current].Effort=null;model.Text=Loc.T("沿用工具預設");Commit();}};
            role.TextChanged+=(s,e)=>{if(!loading)Commit();};
            reviewer.CheckedChanged+=(s,e)=>{if(!loading)Commit();};
            writes.CheckedChanged+=(s,e)=>{if(!loading)Commit();};
            roster.SelectedIndexChanged+=(s,e)=>{if(!loading){Commit();LoadSeat(roster.SelectedIndex);}};
            Populate(Math.Max(0,Math.Min(members.Count-1,initial.Next)));
            refreshGrant();
            if(initial.InFlight!=null){
                var active=members[current];
                var choices=TaskRoutes.ServicesList.Where(s=>s!=active.Service && (s!=Services.DeepSeek || hub.Api.ConnectedRegion(s).HasValue)).ToArray();
                var preferred=hub.Cards.Read(p,false).Journal.Recommend(initial.Goal,choices,choices.FirstOrDefault());
                summary.Text=Loc.T("中斷席位　")+Loc.T(active.Role)+Loc.T("。可改用 ")+preferred+Loc.T("。儲存後再確認重試。");
            }
        }
        private void DrawMember(object sender,DrawItemEventArgs e)
        {
            if(e.Index<0 || e.Index>=roster.Items.Count)return;
            var member=(CrewMember)roster.Items[e.Index];
            var rect=Rectangle.Inflate(e.Bounds,-1,-3);
            if(rect.Width<72 || rect.Height<12)return;
            bool selected=(e.State&DrawItemState.Selected)!=0;
            var g=e.Graphics;var saved=g.Save();
            try{
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using(var page=new SolidBrush(Ui.Page))g.FillRectangle(page,e.Bounds);
                using(var path=Ui.Rounded(rect,12))
                using(var fill=new SolidBrush(selected?Ui.ColorPair(0xE4EFFF,0x253950):Ui.Card))
                using(var border=new Pen(selected?Ui.ColorPair(0x76A6EB,0x6597CE):Ui.Line)){
                    g.FillPath(fill,path);g.DrawPath(border,path);
                }
                int icon=Math.Min(rect.Height-12,Math.Max(24,Ui.Bold.Height+10));
                var mark=QuotaRing.Mark(member.Service);
                if(mark!=null)g.DrawImage(mark,new Rectangle(rect.Left+12,rect.Top+(rect.Height-icon)/2,icon,icon));
                int left=rect.Left+icon+22;
                var line=new Rectangle(left,rect.Top+(rect.Height-Ui.Bold.Height-Ui.Small.Height-3)/2,Math.Max(1,rect.Right-left-7),Ui.Bold.Height+2);
                var flags=TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis;
                TextRenderer.DrawText(g,(e.Index+1)+"   "+Loc.T(member.Role)+(member.Locked?Loc.T("  ·  已鎖定"):""),Ui.Bold,line,selected?Ui.Pine:Ui.Ink,flags);
                line.Y+=line.Height+1;line.Height=Ui.Small.Height+1;
                TextRenderer.DrawText(g,member.Service+(member.Writes?Loc.T("   ·   可寫入"):member.Reviewer?Loc.T("   ·   驗收"):Loc.T("   ·   唯讀")),Ui.Small,line,Ui.Muted,flags);
            }finally{g.Restore(saved);}
        }
        private static Button Small(string name,string text,Action click){var b=WorkspaceFileUi.Button(name,text,false,click);b.AutoSize=false;b.Size=new Size(31,31);b.Margin=new Padding(0,2,3,2);b.Padding=Padding.Empty;return b;}
        private void Commit()
        {if(current<0 || current>=members.Count)return;var m=members[current];m.Service=service.Text;m.Role=SelectedRole;if(Loc.T(m.Task)!=task.Text.Trim())m.Task=task.Text.Trim();m.Writes=writes.Checked;m.Verify=reviewer.Checked;m.Locked=locked.Checked;roster.Invalidate();}
        private void LoadSeat(int index)
        {
            if(index<0 || index>=members.Count)return;
            current=index;var m=members[index];loading=true;try{
                service.SelectedItem=m.Service;role.Text=Loc.T(m.Role);task.Text=Loc.T(m.Task);writes.Checked=m.Writes;reviewer.Checked=m.Reviewer;locked.Checked=m.Locked;model.Text=CardModels.Label(m.Model)+CardModels.EffortLabel(m.Effort);
            }finally{loading=false;}
        }
        private void Populate(int select)
        {loading=true;try{roster.Items.Clear();foreach(var m in members)roster.Items.Add(m);roster.SelectedIndex=select;}finally{loading=false;}LoadSeat(select);}
        private void Change(int direction)
        {
            Commit();if(direction>0 && members.Count<6){members.Add(new CrewMember{Service=hub.Api.ConnectedRegion(Services.DeepSeek).HasValue?Services.DeepSeek:Services.Codex,Role="驗核者",Task="核對具體交付物並提出下一步。"});Populate(members.Count-1);}
            else if(direction<0 && members.Count>2){members.RemoveAt(current);Populate(Math.Min(current,members.Count-1));}
        }
        private void MoveSeat(int delta)
        {Commit();int next=current+delta;if(next<0 || next>=members.Count)return;var m=members[current];members.RemoveAt(current);members.Insert(next,m);Populate(next);}
        private void ChooseModel()
        {Commit();var m=members[current];using(var d=new CardModelDialog(hub,project,m.Service,m.Writes,m.Model,m.Effort))if(d.ShowDialog(this)==DialogResult.OK){m.Model=d.SelectedId;m.Effort=d.SelectedEffort;LoadSeat(current);}}
        private void Save()
        {
            Commit();
            if(WorkspaceDocuments.Requested(goal.Text) && !members.Any(m=>m.Writes)){
                summary.Text=Loc.T("請先選取一位成員，再按上方「指定執行者」。");roster.Focus();return;
            }
            try{var cfg=new CrewState{Goal=string.IsNullOrWhiteSpace(goal.Text)?CrewState.Unassigned:goal.Text.Trim(),Members=members.ToArray(),Continuous=continuous.Checked,Rounds=(int)rounds.Value,AutoAccept=accept.Checked,Parallel=parallel.Checked,Criteria=criteria,ShareNative=native,ContinueLong=extend};cfg.Validate();
                foreach(var m in members)if(strict && m.Service==Services.Antigravity)throw new RelayRefused("嚴格模式不使用 Antigravity，請換模型或調整「對話與隱私」。");
                var grants=members.Where(m=>m.Writes && !writers.Contains(WriterKey(m))).Select(m=>m.Service+" · "+Loc.T(m.Role)).ToArray();
                if(grants.Length>0 && MessageBox.Show(this,Loc.T("允許下列成員在工作資料夾建立或修改檔案？\n\n")+string.Join("\n",grants)+"\n\n"+hub.Documents.WorkFolder(project,false),
                    Loc.T("確認工作權限"),MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
                Settings=cfg;DialogResult=DialogResult.OK;Close();}
            catch(Exception ex){MessageBox.Show(this,Loc.Notice(ex.Message),Loc.T("分工設定"));}
        }
    }
}
