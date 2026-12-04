using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class CrewSetup : Form
    {
        private readonly RelayController hub;
        private readonly RelayProject project;
        private readonly List<CrewMember> members;
        private readonly ListBox roster=new ListBox{Name="CrewRoster",Dock=DockStyle.Fill,IntegralHeight=false,BorderStyle=BorderStyle.None};
        private readonly TextBox goal=Field("CrewGoal",1400,true),task=Field("CrewTask",420,true);
        private readonly ComboBox service=new SettingsChoice{Name="CrewService",DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill};
        private readonly ComboBox role=new ComboBox{Name="CrewRole",DropDownStyle=ComboBoxStyle.DropDown,Dock=DockStyle.Fill,MaxLength=32};
        private readonly CheckBox writes=new CheckBox{Name="CrewWrites",Text="允許此角色在工作資料夾建立或修改文件",Dock=DockStyle.Fill,AutoSize=true};
        private readonly CheckBox continuous=new CheckBox{Name="CrewContinuous",Text="持續協作，直到我停止",AutoSize=true};
        private readonly NumericUpDown rounds=new NumericUpDown{Name="CrewRounds",Minimum=1,Maximum=100,Width=57};
        private readonly Label model=Ui.Label("",Ui.Small,Ui.Muted);
        private bool loading;
        private int current=-1;
        private readonly CheckBox autoReview=new CheckBox{Name="CrewAutoReview",Text="自動審核操作",AutoSize=true,Anchor=AnchorStyles.Left};
        internal bool AutomaticReview{get{return autoReview.Checked;}}
        internal CrewState Settings{get;private set;}
        private static TextBox Field(string name,int max,bool multi)
        {return new TextBox{Name=name,Multiline=multi,MaxLength=max,Dock=DockStyle.Fill,ScrollBars=multi?ScrollBars.Vertical:ScrollBars.None};}
        internal CrewSetup(RelayController controller,RelayProject p,CrewState initial)
        {
            hub=controller;project=p;members=RelayJson.Decode<CrewMember[]>(RelayJson.Encode(initial.Members)).ToList();
            Name="CrewSetup";FormBorderStyle=FormBorderStyle.Sizable;MinimumSize=new Size(530,495);
            var grid=QuotaToolUi.Layout(this,"分工設定",new Size(760,610),32,66,-1,42,36,45,48);
            grid.Controls.Add(Ui.Label("專案目標",Ui.Bold,Ui.Ink),0,0);goal.Text=initial.Goal;grid.Controls.Add(goal,0,1);
            var split=Ui.Table(2,1);Ui.Col(split,-34);Ui.Col(split,-66);Ui.Row(split,-1);grid.Controls.Add(split,0,2);
            var left=Ui.Table(1,3);Ui.Col(left,-1);Ui.Row(left,33);Ui.Row(left,-1);Ui.Row(left,43);left.Padding=new Padding(5,0,11,0);split.Controls.Add(left,0,0);
            left.Controls.Add(Ui.Label("執行順序",Ui.Bold,Ui.Ink),0,0);left.Controls.Add(roster,0,1);
            var changes=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};left.Controls.Add(changes,0,2);
            foreach(var button in new[]{Small("CrewAdd","＋",()=>Change(1)),Small("CrewRemove","－",()=>Change(-1)),Small("CrewUp","↑",()=>MoveSeat(-1)),Small("CrewDown","↓",()=>MoveSeat(1))})changes.Controls.Add(button);
            var surface=new Surface{Padding=new Padding(12),CornerRadius=16};split.Controls.Add(surface,1,0);
            var panel=Ui.Table(1,7);Ui.Col(panel,-1);foreach(int h in new[]{24,35,36,26,33,-1,38})Ui.Row(panel,h);surface.Controls.Add(panel);
            panel.Controls.Add(Ui.Label("模型",Ui.Small,Ui.Muted),0,0);
            var tools=new CommandStrip();panel.Controls.Add(tools,0,1);
            service.Items.AddRange(TaskRoutes.ServicesList);tools.Add(service,100,true);
            tools.Add(WorkspaceFileUi.Button("CrewModel","型號與推理",false,ChooseModel));
            tools.Add(WorkspaceFileUi.Button("CrewSeatAppearance","人物",false,()=>{
                if(current<0)return;using(var picker=new SeatAppearance(members.ToArray(),current,true))
                    if(picker.ShowDialog(this)==DialogResult.OK)members[current].Avatar=picker.Avatar;
            }));
            Action fitTools=()=>{if(tools.IsHandleCreated)panel.RowStyles[1].Height=tools.RequiredHeight(Math.Max(1,tools.Width));};
            tools.SizeChanged+=(s,e)=>fitTools();VisibleChanged+=(s,e)=>fitTools();
            panel.Controls.Add(model,0,2);
            panel.Controls.Add(Ui.Label("角色與任務",Ui.Small,Ui.Muted),0,3);
            role.Items.AddRange(new object[]{"觀點提出者","執行者","驗核者","資料整理者","反方審閱者","編輯"});panel.Controls.Add(role,0,4);panel.Controls.Add(task,0,5);panel.Controls.Add(writes,0,6);
            var limit=new FlowLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(0,7,0,0),WrapContents=false};grid.Controls.Add(limit,0,3);
            limit.Controls.Add(new Label{Text="執行輪數",AutoSize=true,Padding=new Padding(0,4,4,0)});limit.Controls.Add(rounds);limit.Controls.Add(continuous);
            rounds.Value=Math.Max(1,Math.Min(100,initial.Rounds));continuous.Checked=initial.Continuous;rounds.Enabled=!continuous.Checked;
            continuous.CheckedChanged+=(s,e)=>rounds.Enabled=!continuous.Checked;
            autoReview.Checked=p.AutoReview;grid.Controls.Add(autoReview,0,4);
            var hints=Ui.Label("工作預算提醒額 "+p.Budget.ToString("0.00")+" "+p.Currency+"。開啟自動審核後會核對本機文件，並套用通過檢查的選定草稿。",Ui.Small,Ui.Muted);grid.Controls.Add(hints,0,5);
            var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft};
            var ok=WorkspaceFileUi.Button("CrewSetupSave","儲存分工",true,Save);bar.Controls.Add(ok);
            var back=WorkspaceFileUi.Button("CrewSetupCancel","取消",false,Close);bar.Controls.Add(back);grid.Controls.Add(bar,0,6);CancelButton=back;
            service.SelectedIndexChanged+=(s,e)=>{if(!loading && current>=0){members[current].Model=members[current].Effort=null;model.Text="沿用工具預設";}};
            roster.SelectedIndexChanged+=(s,e)=>{if(!loading){Commit();LoadSeat(roster.SelectedIndex);}};
            Populate(0);
        }
        private static Button Small(string name,string text,Action click){var b=WorkspaceFileUi.Button(name,text,false,click);b.AutoSize=false;b.Size=new Size(31,31);b.Margin=new Padding(0,2,3,2);b.Padding=Padding.Empty;return b;}
        private void Commit()
        {if(current<0 || current>=members.Count)return;var m=members[current];m.Service=service.Text;m.Role=role.Text.Trim();m.Task=task.Text.Trim();m.Writes=writes.Checked;}
        private void LoadSeat(int index)
        {
            if(index<0 || index>=members.Count)return;
            current=index;var m=members[index];loading=true;try{
                service.SelectedItem=m.Service;role.Text=m.Role;task.Text=m.Task;writes.Checked=m.Writes;model.Text=CardModels.Label(m.Model)+CardModels.EffortLabel(m.Effort);
            }finally{loading=false;}
        }
        private void Populate(int select)
        {loading=true;try{roster.Items.Clear();foreach(var m in members)roster.Items.Add(m);roster.SelectedIndex=select;}finally{loading=false;}LoadSeat(select);}
        private void Change(int direction)
        {
            Commit();if(direction>0 && members.Count<6){members.Add(new CrewMember{Service=Services.DeepSeek,Role="驗核者",Task="核對具體交付物並提出下一步。"});Populate(members.Count-1);}
            else if(direction<0 && members.Count>2){members.RemoveAt(current);Populate(Math.Min(current,members.Count-1));}
        }
        private void MoveSeat(int delta)
        {Commit();int next=current+delta;if(next<0 || next>=members.Count)return;var m=members[current];members.RemoveAt(current);members.Insert(next,m);Populate(next);}
        private void ChooseModel()
        {Commit();var m=members[current];using(var d=new CardModelDialog(hub,project,m.Service,m.Writes,m.Model,m.Effort))if(d.ShowDialog(this)==DialogResult.OK){m.Model=d.SelectedId;m.Effort=d.SelectedEffort;LoadSeat(current);}}
        private void Save()
        {
            Commit();try{var cfg=new CrewState{Goal=goal.Text.Trim(),Members=members.ToArray(),Continuous=continuous.Checked,Rounds=(int)rounds.Value};cfg.Validate();Settings=cfg;DialogResult=DialogResult.OK;Close();}
            catch(Exception ex){MessageBox.Show(this,ex.Message,"分工設定");}
        }
    }
}
