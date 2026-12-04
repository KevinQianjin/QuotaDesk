using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class CrewRoom : Form
    {
        private readonly RelayController hub;
        private readonly CrewDirector director;
        private readonly Action<string,string> edit;
        private readonly ComboBox projects=new SettingsChoice{Name="CrewProjects",DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill};
        private readonly CrewScene scene=new CrewScene();
        private readonly SegmentedBar pages=new SegmentedBar("CrewPages","場景","紀錄","檔案櫃");
        private readonly ListBox seats=new ListBox{Name="CrewSeats",Dock=DockStyle.Fill,IntegralHeight=false,BorderStyle=BorderStyle.None};
        private readonly ListBox reports=new ListBox{Name="CrewReports",Dock=DockStyle.Fill,IntegralHeight=false,BorderStyle=BorderStyle.None};
        private readonly TextBox instruction=new TextBox{Name="CrewDirective",Dock=DockStyle.Fill,MaxLength=800};
        private readonly Label status=Ui.Label("",Ui.Bold,Ui.Ink),assignment=Ui.Label("",Ui.Body,Ui.Ink),lastGuide=Ui.Label("",Ui.Small,Ui.Muted);
        private readonly Button start,pause,stop,configure,folder,create,retry,skip,read,guide;
        private readonly CheckBox motion=new CheckBox{Name="CrewMotion",Text="動態",AutoSize=true};
        private readonly WorkspaceDocumentList files;
        private readonly Timer clock=new Timer{Interval=300};
        private RelayProject current;
        private CrewState state;
        private bool binding,wasRunning,disposed;
        private readonly bool defaultMotion;
        private long version=-1;
        private string fileStamp;
        private readonly string titleName="協作指揮室";
        private static TableLayoutPanel Row(params int[] columns){var table=Ui.Table(columns.Length,1);foreach(int c in columns)Ui.Col(table,c);Ui.Row(table,-1);return table;}
        private static Button B(string id,string label,bool primary,Action action){var b=WorkspaceFileUi.Button(id,label,primary,action);b.Dock=DockStyle.Fill;b.AutoSize=false;b.Padding=new Padding(3);b.Margin=new Padding(3);return b;}
        internal CrewRoom(RelayController controller,Action<string,string> editFile,bool allowMotion)
        {
            hub=controller;defaultMotion=allowMotion;director=new CrewDirector(hub);edit=editFile;Name="CrewRoom";
            var grid=QuotaToolUi.Layout(this,titleName,new Size(1110,724),52,44,-1,39,45,42);grid.Padding=new Padding(16,10,16,12);
            FormBorderStyle=FormBorderStyle.Sizable;MinimumSize=new Size(570,450);MaximizeBox=true;
            var head=Row(157,-1,90,100);head.Controls.Add(Ui.Label(titleName,Ui.Heading,Ui.Ink),0,0);head.Controls.Add(projects,1,0);
            create=B("CrewNewProject","新增專案",false,()=>Guard(NewProject));head.Controls.Add(create,2,0);configure=B("CrewConfigure","分工設定",false,()=>Guard(Setup));head.Controls.Add(configure,3,0);grid.Controls.Add(head,0,0);
            var toolbar=Row(220,-1,65,84);toolbar.Controls.Add(pages,0,0);toolbar.Controls.Add(status,1,0);status.AutoEllipsis=true;
            motion.Checked=allowMotion;scene.Motion=allowMotion;motion.Anchor=AnchorStyles.None;toolbar.Controls.Add(motion,2,0);var views=new ContextMenuStrip();
            string[] angles={"全室","側面","俯視","正面"};
            for(int i=0;i<angles.Length;i++){int index=i;views.Items.Add(angles[i],null,(s,e)=>scene.Camera(index));}
            views.Items.Add(new ToolStripSeparator());
            var focusView=new ToolStripMenuItem("拉近工作區"){CheckOnClick=true};focusView.CheckedChanged+=(s,e)=>scene.FocusWork=focusView.Checked;views.Items.Add(focusView);
            var labels=new ToolStripMenuItem("顯示場景標籤"){CheckOnClick=true,Checked=true};labels.CheckedChanged+=(s,e)=>scene.Labels=labels.Checked;views.Items.Add(labels);
            views.Opening+=(s,e)=>{focusView.Checked=scene.FocusWork;labels.Checked=scene.Labels;};
            Button camera=null;camera=B("CrewCamera","視角 ▾",false,()=>views.Show(camera,new Point(0,camera.Height)));
            camera.Disposed+=(s,e)=>views.Dispose();toolbar.Controls.Add(camera,3,0);grid.Controls.Add(toolbar,0,1);
            var body=Row(-1,238);body.Margin=Padding.Empty;grid.Controls.Add(body,0,2);
            var stage=new Surface{Padding=new Padding(5),Margin=new Padding(0,3,8,2),CornerRadius=18};body.Controls.Add(stage,0,0);stage.Controls.Add(scene);
            var log=Ui.Table(1,3);Ui.Col(log,-1);Ui.Row(log,40);Ui.Row(log,-1);Ui.Row(log,43);log.Padding=new Padding(12);log.Controls.Add(Ui.Label("協作紀錄",Ui.Heading,Ui.Ink),0,0);log.Controls.Add(reports,0,1);
            read=B("CrewRead","閱讀完整回覆",false,ReadSelected);log.Controls.Add(read,0,2);stage.Controls.Add(log);
            files=new WorkspaceDocumentList(hub,()=>current,()=>Guard(ChooseFolder),path=>{if(edit!=null && current!=null)edit(current.Id,path);},()=>Guard(Blank));
            stage.Controls.Add(files);
            var side=new Surface{Padding=new Padding(12),CornerRadius=17,Margin=new Padding(0,3,0,2)};body.Controls.Add(side,1,0);
            var info=Ui.Table(1,6);Ui.Col(info,-1);foreach(int n in new[]{37,-37,33,-63,40,36})Ui.Row(info,n);side.Controls.Add(info);
            info.Controls.Add(Ui.Label("團隊",Ui.Heading,Ui.Ink),0,0);info.Controls.Add(seats,0,1);
            info.Controls.Add(Ui.Label("指派任務",Ui.Bold,Ui.Ink),0,2);assignment.AutoEllipsis=true;info.Controls.Add(assignment,0,3);
            folder=B("CrewFolder","工作資料夾…",false,()=>Guard(ChooseFolder));info.Controls.Add(folder,0,4);
            info.Controls.Add(B("CrewOpenFolder","前往本機位置",false,()=>Guard(()=>WorkspaceDocuments.OpenFolder(hub.Documents.WorkFolder(EnsureProject(),true)))),0,5);
            lastGuide.AutoEllipsis=true;grid.Controls.Add(lastGuide,0,3);
            var command=Row(76,-1,99);command.Controls.Add(Ui.Label("主管指導",Ui.Bold,Ui.Ink),0,0);instruction.Anchor=AnchorStyles.Left|AnchorStyles.Right;command.Controls.Add(instruction,1,0);
            guide=B("CrewGuide","發送指導",false,()=>Guard(Guide));command.Controls.Add(guide,2,0);grid.Controls.Add(command,0,4);
            var bar=Row(-1,87,88,101,100,105);grid.Controls.Add(bar,0,5);
            retry=B("CrewRetry","重試此步",false,()=>Guard(()=>Resolve(false)));skip=B("CrewSkip","略過此步",false,()=>Guard(()=>Resolve(true)));
            stop=B("CrewStop","立即停止",false,()=>{director.Stop();status.Text="正在停止";});pause=B("CrewPause","本步後暫停",false,()=>{director.Pause();status.Text="本步完成後暫停";});
            start=B("CrewStart","開始協作",true,()=>Guard(Begin));bar.Controls.Add(retry,1,0);bar.Controls.Add(skip,2,0);bar.Controls.Add(stop,3,0);bar.Controls.Add(pause,4,0);bar.Controls.Add(start,5,0);
            pages.Changed+=()=>{int page=pages.SelectedIndex;scene.Visible=page==0;log.Visible=page==1;files.Visible=page==2;
                if(page==2)files.RefreshFiles(null);};
            Action fit=()=>{bool shortWidth=grid.Width<790*(DeviceScale());side.Visible=pages.SelectedIndex!=2 && !shortWidth;body.ColumnStyles[1].Width=side.Visible?(int)(238*DeviceScale()):0;
                head.ColumnStyles[0].Width=shortWidth?0:(int)(155*DeviceScale());head.GetControlFromPosition(0,0).Visible=!shortWidth;};
            grid.SizeChanged+=(s,e)=>fit();pages.Changed+=fit;
            scene.SeatSelected+=i=>{if(i>=0 && i<seats.Items.Count)seats.SelectedIndex=i;ShowAssignment();if(!side.Visible && state!=null)MessageBox.Show(this,state.Members[i].Task,state.Members[i].ToString());};
            scene.CabinetOpened+=()=>pages.SelectedIndex=2;scene.BossSelected+=()=>instruction.Focus();scene.ReplyOpened+=id=>Guard(()=>WorkspaceFileUi.ReadReply(this,hub,current,id));
            seats.SelectedIndexChanged+=(s,e)=>ShowAssignment();reports.DoubleClick+=(s,e)=>ReadSelected();reports.SelectedIndexChanged+=(s,e)=>read.Enabled=reports.SelectedItem!=null;
            motion.CheckedChanged+=(s,e)=>{scene.Motion=motion.Checked;if(!binding && current!=null)director.SetMotion(current,motion.Checked);};
            instruction.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Guard(Guide);}};
            projects.SelectedIndexChanged+=(s,e)=>{if(!binding && !director.Running)Choose(projects.SelectedItem as RelayProject);};
            hub.RoomActivity+=Activity;clock.Tick+=(s,e)=>Guard(()=>RefreshState(false));Action visibility=()=>{bool paused=!Visible || WindowState==FormWindowState.Minimized;clock.Enabled=!paused;scene.Suspended=paused;};
            VisibleChanged+=(s,e)=>visibility();Resize+=(s,e)=>visibility();
            log.Visible=files.Visible=false;Shown+=(s,e)=>{LoadProjects(hub.Store.Index.LastCrewProject);fit();};
            FormClosing+=(s,e)=>{if(director.Running && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}else director.Stop();};
        }
        private float DeviceScale(){if(!IsHandleCreated)return 1;using(var g=CreateGraphics())return g.DpiX/96f;}
        private void Activity(string project,string run,string kind){if(disposed || !IsHandleCreated)return;try{BeginInvoke((Action)(()=>{if(!disposed && current!=null && current.Id==project)scene.Activity(run,kind);}));}catch(InvalidOperationException){}}
        private void Guard(Action work){try{work();}catch(OperationCanceledException){}catch(Exception ex){if(!disposed){status.Text=RelayFiles.Scrub(ex.Message);MessageBox.Show(this,status.Text,titleName);}}}
        private void LoadProjects(string preferred)
        {binding=true;try{projects.Items.Clear();projects.Items.Add("新的協作專案");foreach(var p in hub.Store.Listed())projects.Items.Add(p);
            var found=projects.Items.OfType<RelayProject>().FirstOrDefault(p=>p.Id==preferred);projects.SelectedIndex=found==null?0:projects.Items.IndexOf(found);}
            finally{binding=false;}Choose(projects.SelectedItem as RelayProject);}
        private void Choose(RelayProject p){current=p;version=-1;fileStamp=null;pages.SelectedIndex=0;instruction.Clear();RefreshState(true);
            if(p!=null && hub.Store.Index.LastCrewProject!=p.Id){lock(hub.Store.Gate){hub.Store.Index.LastCrewProject=p.Id;hub.Store.Persist();}}}
        private static RelayProject NewRecord()
        {return new RelayProject{Name="協作專案",OriginalProvider="協作指揮室",GroupWorkspace=true,LastOpened=DateTime.UtcNow.Ticks};}
        private void StoreProject(RelayProject p)
        {p.Root=Path.Combine(hub.Store.JobDir(p.Job),"group-files");Directory.CreateDirectory(p.Root);hub.Store.Put(p);LoadProjects(p.Id);}
        private RelayProject EnsureProject(){if(current==null)StoreProject(NewRecord());return current;}
        private void NewProject(){if(!director.Running)EditSettings(null);}
        private void Setup(){EditSettings(current);}
        private bool EditSettings(RelayProject existing)
        {
            var p=existing??NewRecord();var initial=existing==null?CrewState.Defaults(hub.Api.ConnectedRegion(Services.DeepSeek).HasValue):director.Read(p);
            using(var d=new CrewSetup(hub,p,initial)){
                if(d.ShowDialog(this)!=DialogResult.OK)return false;
                if(existing==null){p.Name=RelayJson.Short(d.Settings.Goal.Split('\n')[0],45);StoreProject(p);}
                director.Configure(p,d.Settings);RefreshState(true);return true;
            }
        }
        private void ChooseFolder()
        {if(director.Running)throw new RelayRefused("請先暫停協作，再更換資料夾。");var p=EnsureProject();using(var d=new FolderBrowserDialog{Description="選擇這個團隊的本機工作資料夾",SelectedPath=hub.Documents.WorkFolder(p,true)})
            if(d.ShowDialog(this)==DialogResult.OK){hub.Documents.SetWorkFolder(p,d.SelectedPath);current=hub.Store.Get(p.Id);fileStamp=null;RefreshState(false);}}
        private void Blank()
        {var p=EnsureProject();if(director.Running || !hub.BeginReview(p.Id))throw new RelayRefused("請先暫停工作，再手動建立文件。");
            try{string path=WorkspaceDocuments.Available(hub.Documents.WorkFolder(p,true),"空白文件.docx");hub.Documents.CreateBlank(p,path,null);scene.DeliverBoss(path);files.RefreshFiles(path);fileStamp=null;RefreshState(false);}finally{hub.EndReview(p.Id);}}
        private void Guide(){var p=EnsureProject();director.Guide(p,instruction.Text);instruction.Clear();RefreshState(false);}
        private void Resolve(bool skipStep){if(current==null)return;director.Resolve(current,skipStep);RefreshState(false);}
        private void Begin()
        {if(current==null && !EditSettings(null))return;var p=current;var s=director.Read(p);if(string.IsNullOrWhiteSpace(s.Goal) || s.Status=="已完成"){if(!EditSettings(p))return;s=director.Read(p);}
            var lineup=string.Join("\n",s.Members.Select(m=>m.Role+" · "+m.Service+"／"+CardModels.Label(m.Model)+(m.Writes?"（可寫入）":"（只讀）")));
            string scope=s.Continuous?"持續逐輪推進，直到你暫停或停止":"共 "+s.Rounds+" 輪";
            string prompt=s.Goal+"\n\n"+lineup+"\n\n"+scope+"。團隊共享本專案最近的對話及成果節錄。\n工作資料夾："+hub.Documents.WorkFolder(p,false);
            if(s.Members.Any(m=>m.Service==Services.DeepSeek))prompt+="\nDeepSeek 會使用專案預算，上限 "+p.Budget.ToString("0.00")+" "+p.Currency+"。";
            if(MessageBox.Show(this,prompt,"開始這次協作",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
            StartApproved(p);}
        internal Task StartApproved(RelayProject p){var run=director.Start(p);RefreshState(false);Observe(run);return run;}
        private async void Observe(Task task){try{await task;}catch(Exception ex){if(!disposed)status.Text=RelayFiles.Scrub(ex.Message);}finally{if(!disposed)RefreshState(false);}}
        private void ReadSelected(){var r=reports.SelectedItem as CrewReport;if(r!=null)Guard(()=>WorkspaceFileUi.ReadReply(this,hub,current,r.Turn));}
        private void ShowAssignment(){int index=seats.SelectedIndex;scene.SelectSeat(index);assignment.Text=state==null || index<0 || index>=state.Members.Length?"":state.Members[index].Task+"\n\n"+scene.Pose(index);}
        private void RefreshState(bool initial)
        {
            bool active=director.Running;long v=current==null?0:hub.Cards.VersionFor(current.Job);
            if(!initial && wasRunning==active && version==v && fileStamp!=null)return;
            wasRunning=active;version=v;state=current==null?CrewState.Defaults(false):director.Read(current);
            if(initial){binding=true;try{motion.Checked=state.Motion??defaultMotion;}finally{binding=false;}}
            var docs=current==null?new List<RelayExport>():hub.Documents.List(current);string key=string.Join("|",docs.Select(x=>x.Path+x.Stamp));
            if(files.Visible && fileStamp!=key)files.RefreshFiles(null);fileStamp=key;scene.Bind(state,docs.Count,active,initial);
            var text=state.Members.Select(m=>m.Role+"  ·  "+m.Service).ToArray();int selected=seats.SelectedIndex;
            if(!seats.Items.Cast<string>().SequenceEqual(text)){seats.Items.Clear();seats.Items.AddRange(text);seats.SelectedIndex=Math.Max(0,Math.Min(selected,text.Length-1));}
            bool pending=!active && state.InFlight!=null;status.Text=pending?"上一步待核對 · "+state.Members[state.Next].Role:state.Status+"  ·  第 "+(state.Status=="已完成"?Math.Max(1,state.Round-1):state.Round)+" 輪";
            lastGuide.Text=state.Status=="需處理" || pending?state.Detail:!string.IsNullOrWhiteSpace(state.Directive)?(state.PendingGuidance.Count>0?"待傳達指導 · ":"主管指導 · ")+state.Directive:string.IsNullOrWhiteSpace(state.Goal)?"請在「分工設定」填寫目標及指派角色。":"專案目標 · "+state.Goal;
            var latest=state.History.Concat(state.Reports).Reverse().ToArray();
            if(!reports.Items.Cast<CrewReport>().Select(r=>r.Turn+r.File).SequenceEqual(latest.Select(r=>r.Turn+r.File))){
                string prior=(reports.SelectedItem as CrewReport??new CrewReport()).Turn;reports.BeginUpdate();try{reports.Items.Clear();reports.Items.AddRange(latest);
                    if(latest.Length>0)reports.SelectedIndex=Math.Max(0,Array.FindIndex(latest,r=>r.Turn==prior));}finally{reports.EndUpdate();}}
            start.Enabled=!active && !pending;start.Text=state.Status=="已完成"?"新一輪協作":state.Round>1 || state.Next>0 || state.Status=="已暫停"?"繼續協作":"開始協作";
            pause.Enabled=stop.Enabled=active;configure.Enabled=projects.Enabled=folder.Enabled=create.Enabled=!active;skip.Visible=retry.Visible=pending;files.CanCreate=!active;
            read.Enabled=reports.SelectedItem!=null;ShowAssignment();
        }
        protected override void Dispose(bool disposing){if(disposing && !disposed){disposed=true;hub.RoomActivity-=Activity;director.Stop();clock.Dispose();}base.Dispose(disposing);}
    }
}
