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
        private readonly SegmentedBar pages=new SegmentedBar("CrewPages",Loc.T("場景"),Loc.T("紀錄"),Loc.T("檔案櫃"));
        private readonly ListBox seats=new ListBox{Name="CrewSeats",Dock=DockStyle.Fill,IntegralHeight=false,BorderStyle=BorderStyle.None};
        private readonly ListBox reports=new ListBox{Name="CrewReports",Dock=DockStyle.Fill,IntegralHeight=false,BorderStyle=BorderStyle.None};
        private readonly TextBox instruction=new TextBox{Name="CrewDirective",Dock=DockStyle.Fill,MaxLength=800};
        private readonly ToolStripMenuItem teamPanel=new ToolStripMenuItem(Loc.T("團隊與工作資料夾")){CheckOnClick=true};
        private readonly Label status=Ui.Label("",Ui.Bold,Ui.Ink),assignment=Ui.Label("",Ui.Body,Ui.Ink),lastGuide=Ui.Label("",Ui.Small,Ui.Muted);
        private readonly Button start,pause,stop,configure,folder,create,retry,changeSeat,reviewReport,skip,verify,read,guide;
        private readonly CheckBox motion=new CheckBox{Name="CrewMotion",Text=Loc.T("動態"),AutoSize=true};
        private readonly WorkspaceDocumentList files;
        private readonly Timer clock=new Timer{Interval=300};
        private RelayProject current;
        private CrewState state;
        private bool binding,wasRunning,disposed,showNotice;
        private readonly bool defaultMotion;
        private long version=-1;
        private string fileStamp;
        private CardTurn chargeTurn,limitedTurn;
        private readonly Button adjustLimit;
        private bool unsent;
        private string readingTurn,readingText;
        private Action fitRoom;
        private readonly RichTextBox article=new RichTextBox{Name="CrewFullText",ReadOnly=true,DetectUrls=false,Dock=DockStyle.Fill,ScrollBars=RichTextBoxScrollBars.Vertical,BorderStyle=BorderStyle.None};
        private readonly Panel articlePane=new Panel{Name="CrewReadingPane",Dock=DockStyle.Fill,Visible=false};
        private readonly string titleName="協作指揮室";
        private static TableLayoutPanel Row(params int[] columns){var table=Ui.Table(columns.Length,1);foreach(int c in columns)Ui.Col(table,c);Ui.Row(table,-1);return table;}
        private static Button B(string id,string label,bool primary,Action action){var b=WorkspaceFileUi.Button(id,label,primary,action);b.Dock=DockStyle.Fill;b.AutoSize=false;b.Padding=new Padding(3);b.Margin=new Padding(3);return b;}
        internal CrewRoom(RelayController controller,Action<string,string> editFile,bool allowMotion,bool embedded=false)
        {
            StudioMaterials.Warm();DoubleBuffered=true;hub=controller;defaultMotion=allowMotion;director=new CrewDirector(hub);edit=editFile;Name="CrewRoom";
            var grid=QuotaToolUi.Layout(this,Loc.T(titleName),new Size(1110,724),52,44,-1,39,45,42);grid.SuspendLayout();grid.Padding=new Padding(16,10,16,12);
            FormBorderStyle=FormBorderStyle.Sizable;MinimumSize=new Size(570,450);MaximizeBox=true;
            var head=Row(157,-1,90,100);head.Controls.Add(Ui.Label(titleName,Ui.Heading,Ui.Ink),0,0);head.Controls.Add(projects,1,0);
            create=B("CrewNewProject",Loc.T("新增專案"),false,()=>Guard(NewProject));head.Controls.Add(create,2,0);configure=B("CrewConfigure",Loc.T("分工設定"),false,()=>Guard(Setup));head.Controls.Add(configure,3,0);grid.Controls.Add(head,0,0);
            if(embedded){projects.Visible=create.Visible=false;head.GetControlFromPosition(0,0).Text="";grid.Padding=new Padding(4);}
            var toolbar=new CommandStrip{Name="SceneTools"};toolbar.Add(pages);toolbar.Add(status,66,true);status.AutoEllipsis=true;
            motion.Checked=allowMotion;scene.Motion=allowMotion;motion.Anchor=AnchorStyles.None;toolbar.Add(motion);var views=new ContextMenuStrip();
            string[] angles={Loc.T("全室"),Loc.T("側面"),Loc.T("俯視"),Loc.T("正面"),Loc.T("主管席"),Loc.T("檔案櫃")};
            for(int i=0;i<angles.Length;i++){int index=i;views.Items.Add(angles[i],null,(s,e)=>scene.Camera(index));}
            views.Items.Add(new ToolStripSeparator());
            var focusView=new ToolStripMenuItem(Loc.T("拉近工作區")){CheckOnClick=true};focusView.CheckedChanged+=(s,e)=>scene.FocusWork=focusView.Checked;views.Items.Add(focusView);
            var labels=new ToolStripMenuItem(Loc.T("顯示場景標籤")){CheckOnClick=true,Checked=true};labels.CheckedChanged+=(s,e)=>scene.Labels=labels.Checked;views.Items.Add(labels);
            var followView=new ToolStripMenuItem(Loc.English?"Follow speaker":"跟隨發言者"){CheckOnClick=true};
            followView.Click+=(s,e)=>scene.FollowSpeaker=followView.Checked;views.Items.Add(followView);
            views.Opening+=(s,e)=>{focusView.Checked=scene.FocusWork;labels.Checked=scene.Labels;followView.Checked=scene.FollowSpeaker;};
            Button camera=null;
            Action chooseCamera=()=>{
                focusView.Checked=scene.FocusWork;labels.Checked=scene.Labels;followView.Checked=scene.FollowSpeaker;
                Ui.ShowMenu(camera,views);
            };
            camera=B("CrewCamera",Loc.T("視角 ▾"),false,chooseCamera);
            camera.Disposed+=(s,e)=>views.Dispose();toolbar.Add(camera);grid.Controls.Add(toolbar,0,1);
            var body=Row(-1,238);body.Margin=Padding.Empty;grid.Controls.Add(body,0,2);
            var stage=new Surface{Padding=new Padding(5),Margin=new Padding(0,3,8,2),CornerRadius=18};body.Controls.Add(stage,0,0);stage.Controls.Add(scene);
            var log=Ui.Table(1,3);Ui.Col(log,-1);Ui.Row(log,40);Ui.Row(log,-1);Ui.Row(log,43);log.Padding=new Padding(12);log.Controls.Add(Ui.Label(Loc.T("協作紀錄"),Ui.Heading,Ui.Ink),0,0);log.Controls.Add(reports,0,1);
            read=B("CrewRead",Loc.T("閱讀完整回覆"),false,ReadSelected);log.Controls.Add(read,0,2);stage.Controls.Add(log);
            files=new WorkspaceDocumentList(hub,()=>current,()=>Guard(ChooseFolder),path=>{if(edit!=null && current!=null)edit(current.Id,path);},()=>Guard(Blank));
            stage.Controls.Add(files);
            var side=new Surface{Padding=new Padding(12),CornerRadius=17,Margin=new Padding(0,3,0,2)};body.Controls.Add(side,1,0);
            var info=Ui.Table(1,6);Ui.Col(info,-1);foreach(int n in new[]{37,-37,33,-63,40,36})Ui.Row(info,n);side.Controls.Add(info);
            info.Controls.Add(Ui.Label(Loc.T("團隊"),Ui.Heading,Ui.Ink),0,0);info.Controls.Add(seats,0,1);
            info.Controls.Add(Ui.Label(Loc.T("指派任務"),Ui.Bold,Ui.Ink),0,2);assignment.AutoEllipsis=true;info.Controls.Add(assignment,0,3);
            folder=B("CrewFolder",Loc.T("工作資料夾…"),false,()=>Guard(ChooseFolder));info.Controls.Add(folder,0,4);
            info.Controls.Add(B("CrewOpenFolder",Loc.T("前往本機位置"),false,()=>Guard(()=>WorkspaceDocuments.OpenFolder(hub.Documents.WorkFolder(EnsureProject(),true)))),0,5);
            lastGuide.AutoEllipsis=true;lastGuide.Cursor=Cursors.Hand;
            lastGuide.Click+=(s,e)=>{if(lastGuide.Text.Length>0)MessageBox.Show(this,lastGuide.Text,Loc.T(titleName));};grid.Controls.Add(lastGuide,0,3);
            var command=Row(76,-1,99);command.Controls.Add(Ui.Label(Loc.T("主管指導"),Ui.Bold,Ui.Ink),0,0);instruction.Anchor=AnchorStyles.Left|AnchorStyles.Right;instruction.BorderStyle=BorderStyle.None;instruction.BackColor=Ui.Card;command.Controls.Add(instruction,1,0);
            guide=B("CrewGuide",Loc.T("發送指導"),false,()=>Guard(Guide));command.Controls.Add(guide,2,0);grid.Controls.Add(command,0,4);
            var bar=new CommandStrip{Name="CrewCommands"};grid.Controls.Add(bar,0,5);
            if(embedded){head.Visible=false;motion.Visible=false;}
            if(!embedded)bar.Add(B("CrewAppearance",Loc.T("選擇人物"),false,()=>Guard(ChangeAppearance)));
            var articleGrid=Ui.Table(1,3);Ui.Col(articleGrid,-1);Ui.Row(articleGrid,38);Ui.Row(articleGrid,-1);Ui.Row(articleGrid,46);
            articleGrid.Controls.Add(Ui.Label(Loc.T("完整發言"),Ui.Heading,Ui.Ink),0,0);articleGrid.Controls.Add(article,0,1);
            articleGrid.Controls.Add(B("CloseCrewReading",Loc.T("返回場景"),false,CloseArticle),0,2);articlePane.Controls.Add(articleGrid);side.Controls.Add(articlePane);
            retry=B("CrewRetry",Loc.T("重試此步"),false,()=>Guard(()=>Resolve(false)));skip=B("CrewSkip",Loc.T("略過此步"),false,()=>Guard(()=>Resolve(true)));
            stop=B("CrewStop",Loc.T("立即停止"),false,()=>{director.Stop();status.Text=Loc.T("正在停止");});pause=B("CrewPause",Loc.T("本步後暫停"),false,()=>{director.Pause();status.Text=Loc.T("本步完成後暫停");});
            start=B("CrewStart",Loc.T("開始協作"),true,()=>Guard(Begin));
            verify=B("CrewVerify",Loc.T("核對原回覆"),true,VerifyPending);
            adjustLimit=B("CrewOutputLimit",Loc.T("調整輸出上限"),true,()=>Guard(()=>{
                var p=current;var turn=limitedTurn;if(p==null || turn==null)return;
                using(var dialog=new OutputLimit(hub,p,turn,true)){
                    if(dialog.ShowDialog(this)==DialogResult.Retry)RetrySeat(p.Id,p.Job,turn.Discussion);
                }
                RefreshState(true);
            }));bar.Add(adjustLimit);
            changeSeat=B("CrewChangeSeat",Loc.T("更換模型"),false,()=>Guard(Setup));
            reviewReport=B("ReviewDelivery",Loc.T("查看驗核"),false,()=>Guard(()=>ReviewLatest()));
            bar.Add(reviewReport);bar.Add(verify);bar.Add(retry);bar.Add(changeSeat);bar.Add(skip);bar.Add(stop);bar.Add(pause);bar.Add(start,80,false,true);
            pages.Changed+=()=>{CloseArticle();int page=pages.SelectedIndex;scene.Visible=page==0;log.Visible=page==1;files.Visible=page==2;
                if(page==2)files.RefreshFiles(null);};
            teamPanel.CheckedChanged+=(s,e)=>{if(fitRoom!=null)fitRoom();};
            views.Items.Add(teamPanel);
            views.Items.Add(Loc.T("投影最新成果  ·  P"),null,(s,e)=>Guard(ProjectLatest));
            scene.PaperOpened+=index=>Guard(()=>{
                var report=state.Reports.LastOrDefault(r=>r.Seat==index);
                if(report==null || current==null)return;
                if(report.File!=null && File.Exists(report.File))WorkspaceFileUi.ReadFile(this,hub,current,report.File);
                else OpenArticle(report.Turn);
            });
            scene.ProjectScreen+=()=>Guard(ProjectLatest);
            scene.LibraryOpened+=()=>Guard(()=>OpenMemory(null));
            bool fitting=false,toolsShown=!embedded;
            if(embedded){
                toolbar.BackColor=Ui.Card;
                toolbar.Visible=false;
                toolbar.SizeChanged+=(s,e)=>scene.ToolbarHeight=toolbar.Visible?toolbar.Height:0;
                toolbar.VisibleChanged+=(s,e)=>scene.ToolbarHeight=toolbar.Visible?toolbar.Height:0;
                toolbar.Dock=DockStyle.Top;
                stage.Controls.Add(toolbar);toolbar.BringToFront();
                // Overlay the toolbar. Showing it must not resize the scene under the pointer.
                Action<bool> reveal=visible=>{
#if LIQUID
                    if(GlassMaterial.ModernShell && projected)visible=false;
#endif
                    if(toolsShown==visible)return;
                    toolsShown=visible;toolbar.Visible=visible;if(visible && fitRoom!=null)fitRoom();
                    if(visible)toolbar.BringToFront();
                };
                revealTools=()=>{
#if LIQUID
                    if(GlassMaterial.ModernShell){chooseCamera();return;}
#endif
                    reveal(true);camera.Focus();
                };
                scene.MouseMove+=(s,e)=>{if(e.Y<=Math.Max(30,Ui.Body.Height*2) && e.Button==MouseButtons.None)reveal(true);};
                clock.Tick+=(s,e)=>{
                    if(pages.SelectedIndex!=0 || views.Visible || toolbar.ContainsFocus || readingTurn!=null){
                        reveal(true);return;
                    }
                    var point=stage.PointToClient(Cursor.Position);
                    reveal(stage.ClientRectangle.Contains(point) && point.Y<=(toolsShown?toolbar.Height+15:Math.Max(32,Ui.Body.Height*2)));
                };
                pages.Changed+=()=>{
                    if(pages.SelectedIndex!=0){
                        grid.Controls.Add(toolbar,0,1);toolbar.Dock=DockStyle.Fill;reveal(true);
                    }else{
                        toolbar.Dock=DockStyle.Top;stage.Controls.Add(toolbar);toolbar.BringToFront();
                    }
                };
            }
            Action fit=()=>{
                if(fitting || !IsHandleCreated)return;fitting=true;grid.SuspendLayout();
                try{
                    using(var g=CreateGraphics()){
                        float scale=g.DpiX/96f;bool narrow=grid.Width<790*scale;
                        // The workspace canvas already frames the room. In a short
                        // window keep the stage inset, but avoid a second outer gutter.
                        bool small=embedded && grid.Height<500*scale;
                        if(embedded)grid.Padding=small?Padding.Empty:new Padding(4);
                        int width=Math.Max(1,grid.ClientSize.Width-grid.Padding.Horizontal);
                        bool reading=readingTurn!=null;
                        command.ColumnStyles[0].Width=CommandStrip.TextWidth(g,command.GetControlFromPosition(0,0).Text,Ui.Bold)+18*scale;
                        command.ColumnStyles[2].Width=CommandStrip.TextWidth(g,guide.Text,guide.Font)+36*scale;
                        side.Visible=reading || teamPanel.Checked && !narrow && pages.SelectedIndex!=2;
                        if(embedded)stage.Margin=small && !side.Visible?Padding.Empty:new Padding(0,3,8,2);
                        body.ColumnStyles[1].Width=reading?(narrow?Math.Max(1,body.Width):(int)Math.Min(body.Width*.44,510*scale)):side.Visible?(int)(238*scale):0;
                        teamPanel.Enabled=!narrow && pages.SelectedIndex!=2;
                        head.ColumnStyles[0].Width=narrow || embedded?0:(int)(155*scale);head.GetControlFromPosition(0,0).Visible=!narrow && !embedded;
                        head.ColumnStyles[2].Width=CommandStrip.TextWidth(g,create.Text,create.Font)+24*scale;
                        head.ColumnStyles[3].Width=CommandStrip.TextWidth(g,configure.Text,configure.Font)+24*scale;
                        grid.RowStyles[0].Height=embedded?0:Math.Max((int)(44*scale),projects.PreferredHeight+12*scale);
                        if(embedded && pages.SelectedIndex==0){
                            grid.RowStyles[1].Height=0;
                            if(toolsShown)toolbar.Height=toolbar.RequiredHeight(Math.Max(1,stage.ClientSize.Width-stage.Padding.Horizontal))+(int)(6*scale);
                        }else grid.RowStyles[1].Height=toolbar.RequiredHeight(width)+6*scale;
                        grid.RowStyles[5].Height=bar.RequiredHeight(width)+6*scale;
                        if(embedded){
                            bool advisory=showNotice || state!=null && (state.Status=="需處理" || state.Status.StartsWith("待") || state.Status=="已完成" || !wasRunning && state.InFlight!=null);
                            bool showGuide=!projected && (!small || advisory);
                            lastGuide.Visible=showGuide;
                            grid.RowStyles[3].Height=showGuide?Math.Max(lastGuide.Font.Height+7,30*scale):0;
                            grid.RowStyles[4].Height=projected?0:Math.Max(guide.Font.Height+12,42*scale);
                            if(projected)grid.RowStyles[5].Height=0;
                        }
                    }
                }finally{grid.ResumeLayout(true);fitting=false;}
            };
            simplify=value=>{
                if(!embedded)return;
                pages.Visible=!value;bar.Visible=command.Visible=!value;
                if(value){pages.SelectedIndex=0;scene.Visible=true;log.Visible=files.Visible=false;}
                fit();
            };
            fitRoom=fit;toolbar.MetricsChanged+=fit;grid.SizeChanged+=(s,e)=>fit();pages.Changed+=fit;bar.MetricsChanged+=fit;
            scene.SeatSelected+=i=>{SelectMember(i);ShowAssignment();if(state!=null && i>=0 && i<state.Members.Length)Guard(()=>ShowSeat(i));};
            scene.CabinetOpened+=()=>{if(OpenFiles!=null)OpenFiles();else pages.SelectedIndex=2;};scene.BossSelected+=()=>{if(projected && FocusDirective!=null)FocusDirective();else instruction.Focus();};scene.AgendaOpened+=ShowAgenda;scene.ReplyOpened+=id=>Guard(()=>{
                var report=state.Reports.LastOrDefault(r=>r.Turn==id);
                if(report!=null && (report.Decision=="退回" || report.Decision=="待補資料"))InspectReview(report);
                else OpenArticle(id);
            });
            seats.SelectedIndexChanged+=(s,e)=>ShowAssignment();reports.DoubleClick+=(s,e)=>ReadSelected();reports.SelectedIndexChanged+=(s,e)=>read.Enabled=reports.SelectedItem!=null;
            motion.CheckedChanged+=(s,e)=>{scene.Motion=motion.Checked;if(!binding && current!=null)director.SetMotion(current,motion.Checked);};
            instruction.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Guard(Guide);}};
            projects.SelectedIndexChanged+=(s,e)=>{if(!binding && !director.Running)Choose(projects.SelectedItem as RelayProject);};
            hub.RoomActivity+=Activity;clock.Tick+=(s,e)=>Guard(()=>{RefreshWhenChanged();var sample=current==null?null:hub.LiveReply(current.Id);scene.ShowLive(sample);if(readingTurn!=null)UpdateArticle(sample);});
            VisibleChanged+=(s,e)=>RefreshVisibility();Resize+=(s,e)=>RefreshVisibility();
            grid.ResumeLayout(false);log.Visible=files.Visible=false;Load+=(s,e)=>{if(!embedded)LoadProjects(hub.Store.Index.LastCrewProject);fit();};VisibleChanged+=(s,e)=>fit();
            FormClosing+=(s,e)=>{if(director.Running && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}else director.Stop();};
        }
        private Action revealTools;
        internal void ShowTools(){if(revealTools!=null)revealTools();}
        internal void PresentLive(CardLiveReply sample)
        {
            if(!IsDisposed && current!=null && current.Job==sample.Job && Visible){
                scene.ShowLive(sample);if(readingTurn==sample.Turn)UpdateArticle(sample);
            }
        }
        internal void RefreshVisibility()
        {
            var owner=TopLevelControl as Form;
            bool paused=!Visible || WindowState==FormWindowState.Minimized || owner!=null && owner.WindowState==FormWindowState.Minimized;
            clock.Enabled=!paused;scene.Suspended=paused;
        }
        internal void RefreshLight(){scene.RefreshLight();}
        internal Func<RelayProject,TaskCardRecord> WorkspaceRecord;
        internal Func<TaskCardRecord,IList<RelayExport>,CrewState> WorkspaceProjection;
        internal Action OpenFiles,FocusDirective;
        internal Action<int> EditSeat;
        internal Action<string> ShowMemory;
        private Action queuedTeam;
        internal Action<CrewMember> Talk;
        internal Func<bool> AttachSelected;
        internal Func<string> QuotedText;
        private bool presenting;
        private void ProjectLatest()
        {
            if(current==null)return;
            var live=hub.LiveReply(current.Id);
            var report=state.Reports.LastOrDefault();
            if(live!=null && live.Job==current.Job)OpenArticle(live.Turn);
            else if(report!=null)OpenArticle(report.Turn);
            else if(state.InFlight!=null)OpenArticle(state.InFlight);
            else{ShowAgenda();return;}
            presenting=true;
        }
        internal void ShowAgenda()
        {
            if(state==null)return;
            var order=state.Members.Select((m,i)=>(i+1)+". "+Loc.T(m.Role)+" · "+m.Service+"\n"+Loc.T(m.Task));
            var text=(string.IsNullOrWhiteSpace(state.Goal)?Loc.T("尚未設定目標"):state.Goal)+"\n\n"+Loc.Phase("第 "+state.Round+" 輪")+" · "+Loc.T(state.Status)+"\n\n"+string.Join("\n\n",order);
            text+="\n\n"+Loc.Notice(state.Detail)+"\n"+Loc.Notice(state.Alert)+"\n"+state.Criteria;
            if(!string.IsNullOrEmpty(state.Verdict))text+=Loc.T("\n\n驗核結果　")+Loc.T(state.Verdict)+"　"+state.Proof+"\n"+state.Feedback;
            if(!string.IsNullOrEmpty(state.Delivered))text+=Loc.T("\n\n交付文件　")+Path.GetFileName(state.Delivered);
            using(var sheet=new DocumentReader(Loc.T("會議議程"),text,false,null,null){Text=Loc.T("會議議程")})sheet.ShowDialog(this);
        }
        internal void ShowDirective(){scene.BossDirected();}
        internal void FileFromSupervisor(string path){scene.DeliverBoss(path);}
        private bool projected;
        private Action<bool> simplify;
        internal void ReloadScene(){RefreshState(true);}
        internal bool EditTeam(string goal=null,bool suggest=false,int index=-1,CrewMember[] preset=null){return EditSettings(current,goal,suggest,index,preset);}
        internal bool Projected{get{return projected;}}
        internal void SendGuide(string value){director.Guide(EnsureProject(),value);scene.BossDirected();RefreshState(false);}
        internal bool StartWithGuidance(string value)
        {
            var p=EnsureProject();if(director.Running){SendGuide(value);return true;}
            if(state.InFlight!=null){status.Text=Loc.T("請先處理中斷的席位。");return false;}
            if(state.Status=="已完成" || state.Status=="已略過"){status.Text=Loc.T("請按「新一輪協作」開始。");return false;}
            if(!ConfirmRun(p,value))return false;
            scene.BossDirected();return true;
        }
        internal void PickPerson(){Guard(ChangeAppearance);}
        internal void ChangeMotion(bool value)
        {
            var p=EnsureProject();director.SetMotion(p,value);
            binding=true;try{motion.Checked=value;}finally{binding=false;}
            RefreshState(false);
        }
        internal void ChangeLighting(int value){director.SetLighting(EnsureProject(),value);RefreshState(false);}
        internal void ChangeQuality(int value){director.SetQuality(EnsureProject(),value);RefreshState(false);}
        internal bool InSession {get{return director.Running;}}
        internal event Action<string> ProjectChanged;
        internal void SelectWork(RelayProject project)
        {
            if(current!=null && project!=null && current.Id==project.Id && current.Job==project.Job)return;
            if(director.Running)throw new RelayRefused("請先暫停目前的協作，再切換專案。");
            Choose(project);
        }
        private void Activity(string project,string run,string kind){if(disposed || !IsHandleCreated)return;try{BeginInvoke((Action)(()=>{if(!disposed && current!=null && current.Id==project)scene.Activity(run,kind);}));}catch(InvalidOperationException){}}
        private void Guard(Action work){try{work();}catch(OperationCanceledException){}catch(Exception ex){if(!disposed){status.Text=Loc.Notice(RelayFiles.Scrub(ex.Message));MessageBox.Show(this,status.Text,Loc.T(titleName));}}}
        private void LoadProjects(string preferred)
        {binding=true;try{projects.Items.Clear();projects.Items.Add("新的協作專案");foreach(var p in hub.Store.Listed())projects.Items.Add(p);
            var found=projects.Items.OfType<RelayProject>().FirstOrDefault(p=>p.Id==preferred);projects.SelectedIndex=found==null?0:projects.Items.IndexOf(found);}
            finally{binding=false;}Choose(projects.SelectedItem as RelayProject);}
        private void Choose(RelayProject p){CloseArticle();current=p;version=-1;fileStamp=null;pages.SelectedIndex=0;instruction.Clear();RefreshState(true);
            if(p!=null && hub.Store.Index.LastCrewProject!=p.Id){lock(hub.Store.Gate){hub.Store.Index.LastCrewProject=p.Id;hub.Store.Persist();}}}
        private static RelayProject NewRecord()
        {return new RelayProject{Name="協作專案",OriginalProvider="協作指揮室",GroupWorkspace=true,LastOpened=DateTime.UtcNow.Ticks};}
        private void StoreProject(RelayProject p)
        {p.Root=Path.Combine(hub.Store.JobDir(p.Job),"group-files");Directory.CreateDirectory(p.Root);hub.Store.Put(p);LoadProjects(p.Id);if(ProjectChanged!=null)ProjectChanged(p.Id);}
        private RelayProject EnsureProject(){if(current==null)StoreProject(NewRecord());return current;}
        private void NewProject(){if(!director.Running)EditSettings(null);}
        private void Setup(){EditSettings(current);}
        private bool EditSettings(RelayProject existing,string goal=null,bool suggest=false,int index=-1,CrewMember[] preset=null)
        {
            var p=existing??NewRecord();var initial=existing==null?CrewState.Defaults(hub.Api.ConnectedRegion(Services.DeepSeek).HasValue):director.Read(p);
            if(string.IsNullOrWhiteSpace(initial.Goal) && projected && state!=null && state.Members.Length>=2){
                initial.Members=RoleCatalog.Portable(state.Members);
                for(int i=0;i<initial.Members.Length;i++){
                    var m=initial.Members[i];
                    m.Role=i==0?"觀點提出者":i==1?"執行者":i==initial.Members.Length-1?"驗核者":"研究員";
                    m.Task=RoleCatalog.Tasks[m.Role];m.Writes=RoleCatalog.Writer(m.Role);m.Verify=m.Role=="驗核者";
                }
            }
            if(string.IsNullOrWhiteSpace(initial.Goal) && hub.Cards.Read(p,false).Journal.Privacy==WorkJournal.Strict){
                foreach(var m in initial.Members.Where(m=>m.Service==Services.Antigravity && !m.Locked)){
                    m.Service=Services.Codex;m.Model=m.Effort=null;
                }
            }
            if(initial.Goal==CrewState.Unassigned)initial.Goal="";
            if(!string.IsNullOrWhiteSpace(goal) && (string.IsNullOrWhiteSpace(initial.Goal) || suggest))initial.Goal=CrewState.TextCheck(goal,1400,Loc.T("專案目標"));
            using(var d=new CrewSetup(hub,p,initial)){
                if(preset!=null)d.ApplyTemplate(preset);else if(suggest)d.Suggest();d.SelectSeat(index);
                if(d.ShowDialog(this)!=DialogResult.OK)return false;
                if(existing==null){p.Name=RelayJson.Short(d.Settings.Goal.Split('\n')[0],45);StoreProject(p);}
                var config=d.Settings;bool restart=d.Restart,carry=d.Carry,clear=d.ClearInstructions,autoReview=d.AutomaticReview;
                Action apply=()=>{
                    if(director.Read(p).InFlight!=null && queuedTeam!=null)throw new RelayRefused("工作已中斷，請核對原回覆後再調整分工。");
                    director.Configure(p,config,restart,carry,clear);hub.SetAutoReview(p,autoReview);current=hub.Store.Get(p.Id);RefreshState(true);
                };
                if(director.Running){
                    queuedTeam=apply;director.Pause();status.Text=Loc.T("本步完成後套用分工並暫停，請核對下一步。");
                }else apply();
                return true;
            }
        }
        private void ChooseFolder()
        {if(director.Running)throw new RelayRefused("請先暫停協作，再更換資料夾。");var p=EnsureProject();using(var d=new FolderBrowserDialog{Description=Loc.T("選擇這個團隊的本機工作資料夾"),SelectedPath=hub.Documents.WorkFolder(p,true)})
            if(d.ShowDialog(this)==DialogResult.OK){hub.Documents.SetWorkFolder(p,d.SelectedPath);current=hub.Store.Get(p.Id);fileStamp=null;RefreshState(false);}}
        private void Blank()
        {var p=EnsureProject();if(director.Running || !hub.BeginReview(p.Id))throw new RelayRefused("請先暫停工作，再手動建立文件。");
            try{string path=WorkspaceDocuments.Available(hub.Documents.WorkFolder(p,true),"空白文件.docx");hub.Documents.CreateBlank(p,path,null);scene.DeliverBoss(path);files.RefreshFiles(path);fileStamp=null;RefreshState(false);}finally{hub.EndReview(p.Id);}}
        private void Guide(){SendGuide(instruction.Text);instruction.Clear();}
        internal void OpenPendingSeat(string projectId,string expected)
        {
            if(director.Running && (current==null || current.Id!=projectId))throw new RelayRefused("另一項協作正在執行。");
            var p=hub.Store.Get(projectId);if(p==null || p.Closed || p.HiddenFromList)return;
            if(current==null || current.Id!=projectId)LoadProjects(projectId);else RefreshState(true);
            if(state!=null && state.InFlight==expected && state.Next<seats.Items.Count){pages.SelectedIndex=0;teamPanel.Checked=true;SelectMember(state.Next);if(verify.Visible && !unsent)verify.Focus();else retry.Focus();}
        }
        internal void RetrySeat(string id,string expectedJob,string expectedStep)
        {
            if(current==null || current.Id!=id || current.Job!=expectedJob || director.Running || expectedStep==null ||
                director.Read(current).InFlight!=expectedStep)throw new RelayRefused("這個步驟已更新，請查看目前進度。");
            director.Resolve(current,false);RefreshState(true);
            if(state.Status=="待接續")StartApproved(current);
        }
        internal void VerifySeat(){VerifyPending();}
        private async void VerifyPending()
        {
            if(current==null || director.Running)return;var p=current;
            if(chargeTurn!=null){var open=ChargeReview.For(hub,p,chargeTurn.Id);if(open!=null)open(this);RefreshState(true);return;}
            try{var task=director.CheckPending(p);status.Text=Loc.T("正在核對原回覆…");RefreshState(false);await task;}
            catch(Exception ex){if(!disposed)MessageBox.Show(this,Loc.Notice(RelayFiles.Scrub(ex.Message)),Loc.T("核對原回覆"));}
            finally{if(!disposed)RefreshState(true);}
        }
        private void Resolve(bool skipStep)
        {
            if(current==null || state==null || state.InFlight==null)return;
            if(!skipStep && retry.Text=="只重存檔案"){director.SavePending(current);RefreshState(false);return;}
            bool resume=unsent && !skipStep;director.Resolve(current,skipStep);RefreshState(false);
            if(resume && state.Status=="待接續"){StartApproved(current);return;}
            if(state.Status=="待接續"){status.Text=skipStep?Loc.T("已略過。按「繼續協作」接續。"):Loc.T("已選擇重試。按「繼續協作」執行這一步。");start.Focus();}
        }
        private void Begin()
        {if(current==null && !EditSettings(null))return;var p=current;var s=director.Read(p);if(string.IsNullOrWhiteSpace(s.Goal) || s.Status=="已完成" || s.Status=="已略過"){if(!EditSettings(p))return;s=director.Read(p);}
            ConfirmRun(p,null);
        }
        private bool ConfirmRun(RelayProject p,string proposed)
        {
            bool attach=AttachSelected!=null && AttachSelected();
            string quote=QuotedText==null?null:QuotedText();
            if(director.Read(p).Goal==CrewState.Unassigned && string.IsNullOrWhiteSpace(proposed)){
                if(!EditSettings(p) || director.Read(p).Goal==CrewState.Unassigned){status.Text=Loc.T("請先輸入工作目標。");return false;}
            }
            var brief=director.Prepare(p,proposed,attach,quote);
            using(var d=new DiscussionConfirmDialog(null,hub.Store,false,brief))
                if(d.ShowDialog(this)!=DialogResult.OK)return false;
            var task=director.Start(p,proposed,brief.Fingerprint,attach,quote);RefreshState(false);Observe(task);return true;
        }
        internal Task StartApproved(RelayProject p){var run=director.Start(p);RefreshState(false);Observe(run);return run;}
        private async void Observe(Task task){try{await task;}catch(Exception ex){if(!disposed)status.Text=Loc.Notice(RelayFiles.Scrub(ex.Message));}finally{if(!disposed){
                if(queuedTeam!=null){var edit=queuedTeam;try{Guard(edit);}finally{queuedTeam=null;}}
                RefreshState(false);
            }}}
        private void ChangeAppearance()
        {
            var p=EnsureProject();var team=director.Read(p).Members;
            using(var pick=new SeatAppearance(team,Math.Max(0,seats.SelectedIndex)))
                if(pick.ShowDialog(this)==DialogResult.OK){
                    director.SetAppearances(p,team,pick.Changes());
                    SelectMember(pick.Seat);RefreshState(false);
                }
        }
        private void OpenMemory(string slot)
        {
            if(ShowMemory!=null){ShowMemory(slot);return;}
            var p=EnsureProject();if(director.Running || hub.Busy(p.Id))throw new RelayRefused("請先暫停，再查看記憶。");
            using(var book=new MemoryForm(hub,p,slot))book.ShowDialog(this);
        }
        private void ShowSeat(int index)
        {
            var member=state.Members[index];
            string model=string.IsNullOrWhiteSpace(member.Model)?Loc.T("預設型號"):member.Model;
            string text=member.Service+"  ·  "+model+"\n"+Loc.T(scene.Pose(index))+"\n\n"+(string.IsNullOrWhiteSpace(member.Task)?state.Goal:Loc.T(member.Task));
            var latest=state.Reports.LastOrDefault(r=>r.Seat==index);
            if(latest!=null)text+=Loc.T("\n\n最近回報\n")+latest.Text;
            using(var sheet=new Form{MinimumSize=new Size(430,320)}){
                var grid=QuotaToolUi.Layout(sheet,member.Role,new Size(675,445),44,-1,97);
                grid.Controls.Add(Ui.Label(member.Role,Ui.Heading,Ui.Ink),0,0);
                grid.Controls.Add(new RichTextBox{ReadOnly=true,BorderStyle=BorderStyle.None,Font=Ui.Body,BackColor=Ui.Card,ForeColor=Ui.Ink,Text=text,DetectUrls=false,Dock=DockStyle.Fill},0,1);
                var strip=new CommandStrip();grid.Controls.Add(strip,0,2);
                strip.Add(B("EditSeatRole",Loc.T("編輯分工"),true,()=>{sheet.Close();if(EditSeat!=null)EditSeat(index);else EditSettings(current,null,false,index);}));
                if(!director.Running)strip.Add(B("SeatMemory",Loc.T("查看記憶"),false,()=>{sheet.Close();OpenMemory(member.Slot);}));
                if(latest!=null)strip.Add(B("SeatReply",Loc.T("完整發言"),false,()=>{sheet.Close();OpenArticle(latest.Turn);}));
                if(Talk!=null && !director.Running && current!=null && !hub.Busy(current.Id))
                    strip.Add(B("SeatTalk",Loc.T("切換至單獨交談"),true,()=>{sheet.Close();Talk(member);}));
                strip.Add(B("SeatBack",Loc.T("返回"),false,sheet.Close));
                Action layout=()=>{if(strip.Width>0)grid.RowStyles[2].Height=strip.RequiredHeight(strip.Width)+8;};
                sheet.Shown+=(s,e)=>layout();strip.SizeChanged+=(s,e)=>layout();
                sheet.ShowDialog(this);
            }
        }
        private void CloseArticle()
        {presenting=false;readingTurn=readingText=null;articlePane.Visible=false;if(fitRoom!=null)fitRoom();}
        private void OpenArticle(string id)
        {
            if(current==null)return;presenting=false;readingTurn=id;readingText=null;
            UpdateArticle(hub.LiveReply(current.Id));articlePane.Visible=true;articlePane.BringToFront();fitRoom();article.Focus();
        }
        private void UpdateArticle(CardLiveReply live)
        {
            if(readingTurn==null || current==null)return;
            if(presenting && state!=null){
                var report=state.Reports.LastOrDefault();
                string latest=live!=null && live.Job==current.Job?live.Turn:report!=null?report.Turn:null;
                if(latest!=null && latest!=readingTurn){readingTurn=latest;readingText=null;}
            }
            bool partial=live!=null && live.Turn==readingTurn && live.Job==current.Job;
            if(!partial && readingText!=null && article.Tag==null)return;
            var turn=partial?null:hub.Cards.Read(current,false).Turns.LastOrDefault(t=>t.Id==readingTurn);
            string text=partial?live.Text:turn==null?(state.InFlight==readingTurn?Loc.T("等候第一則回覆…"):Loc.T("找不到這則發言。")):hub.Cards.FullReply(current,turn);
            if(!partial && turn!=null && string.IsNullOrWhiteSpace(text))text=turn.Note??Loc.T("等待完整發言");
            article.Tag=partial?(object)live:null;
            if(text==readingText)return;readingText=text;
            var doc=ReplyDocument.Parse(CrewDirector.DisplayVerdict(text)??"");doc.Show(article,0,doc.Text);article.Select(0,0);
        }
        internal void ReviewLatest()
        {
            var report=state.Reports.LastOrDefault(r=>r.Decision!=null);
            if(report!=null)InspectReview(report);
        }
        private void InspectReview(CrewReport report)
        {
            if(current==null)return;
            bool edit=!director.Running && state.Status=="待修正" && state.InFlight==null &&
                state.Reports.LastOrDefault(r=>r.Decision=="退回")==report && state.Members[state.Next].Writes;
            if(!CrewReview.Inspect(this,hub,current,report,edit))return;
            var now=director.Read(current);
            if(now.Status!="待修正" || now.WriterTurn!=report.Writer || now.InFlight!=null)
                throw new RelayRefused("交付版本或進度已變更，請重新確認。");
            ConfirmRun(current,null);
        }
        private void ReadSelected(){var r=reports.SelectedItem as CrewReport;if(r!=null)Guard(()=>{
            if(r.Decision!=null)InspectReview(r);else WorkspaceFileUi.ReadReply(this,hub,current,r.Turn);
        });}
        private void SelectMember(int index)
        {
            if(index<0 || index>=seats.Items.Count)return;
            // The team panel starts collapsed. Create the native list before changing
            // a nonzero selection, including recovery on a narrow window.
            if(!seats.IsHandleCreated)seats.CreateControl();
            seats.BeginUpdate();
            try{seats.SelectedIndex=index;}finally{seats.EndUpdate();}
        }
        private void ShowAssignment(){int index=seats.SelectedIndex;scene.SelectSeat(index);assignment.Text=state==null || index<0 || index>=state.Members.Length?"":Loc.T(state.Members[index].Task)+"\n\n"+Loc.T(scene.Pose(index));}
        private bool readingIndex;
        private async void RefreshWhenChanged()
        {
            var p=current;
            if(readingIndex || p==null || disposed)return;
            try{
                long stamp=hub.Cards.VersionFor(p.Job);
                if(stamp==version){RefreshState(false);return;}
                readingIndex=true;
                var updated=await Task.Run(()=>hub.Cards.ReadIndex(p));
                if(!disposed && current==p && stamp==hub.Cards.VersionFor(p.Job))RefreshState(false,updated,stamp);
            }catch(Exception ex){if(!disposed)status.Text=Loc.Notice(RelayFiles.Scrub(ex.Message));}
            finally{readingIndex=false;}
        }
        private void RefreshState(bool initial,TaskCardRecord snapshot=null,long snapshotVersion=-1)
        {
            bool active=director.Running;long v=current==null?0:hub.Cards.VersionFor(current.Job);
            if(snapshotVersion>=0 && snapshotVersion!=v)return;
            if(!initial && wasRunning==active && version==v && fileStamp!=null)return;
            wasRunning=active;version=v;
            var docs=current==null?new List<RelayExport>():hub.Documents.List(current);
            var record=current==null?null:snapshot??(WorkspaceRecord==null?hub.Cards.Read(current,false):WorkspaceRecord(current));
            var display=WorkspaceProjection==null?null:WorkspaceProjection(record,docs);
            projected=display!=null;
            state=display??(record==null?null:record.Crew)??CrewState.Defaults(hub.Api.ConnectedRegion(Services.DeepSeek).HasValue);
            if(projected)active=current!=null && hub.ActiveWorkspace(current.Id)!=null;
            simplify(projected);
            scene.Quality=state.Quality;
            if(initial){binding=true;try{motion.Checked=state.Motion??defaultMotion;}finally{binding=false;}}
            string key=string.Join("|",docs.Select(x=>x.Path+x.Stamp));
            if(files.Visible && fileStamp!=key)files.RefreshFiles(null);fileStamp=key;scene.Bind(state,docs.Count,active,initial);
            var text=state.Members.Select(m=>Loc.T(m.Role)+"  ·  "+m.Service).ToArray();int selected=seats.SelectedIndex;
            if(!seats.Items.Cast<string>().SequenceEqual(text)){seats.Items.Clear();seats.Items.AddRange(text);SelectMember(Math.Max(0,Math.Min(selected,text.Length-1)));}
            bool pending=!active && state.InFlight!=null;status.Text=pending?Loc.Phase(state.Phase())+Loc.T(" · 待核對"):Loc.T(state.Status)+"  ·  "+Loc.Phase("第 "+(state.Status=="已完成"?Math.Max(1,state.Round-1):state.Round)+" 輪");
            lastGuide.Text=state.Status=="需處理" || pending?Loc.Notice(state.Detail):!string.IsNullOrWhiteSpace(state.Directive)?(state.PendingGuidance.Count>0?Loc.T("待傳達指導 · "):Loc.T("主管指導 · "))+state.Directive:string.IsNullOrWhiteSpace(state.Goal)?Loc.T("請在「分工設定」填寫目標及指派角色。"):Loc.T("專案目標 · ")+state.Goal;
            var latest=state.History.Concat(state.Reports).Reverse().ToArray();
            if(!reports.Items.Cast<CrewReport>().Select(r=>r.Turn+r.File).SequenceEqual(latest.Select(r=>r.Turn+r.File))){
                string prior=(reports.SelectedItem as CrewReport??new CrewReport()).Turn;reports.BeginUpdate();try{reports.Items.Clear();reports.Items.AddRange(latest);
                    if(latest.Length>0)reports.SelectedIndex=Math.Max(0,Array.FindIndex(latest,r=>r.Turn==prior));}finally{reports.EndUpdate();}}
            start.Enabled=!active && !pending;start.Text=state.Status=="已完成" || state.Status=="已略過"?Loc.T("新一輪協作"):state.Round>1 || state.Next>0 || state.Status=="已暫停" || state.Status=="待接續"?Loc.T("繼續協作"):Loc.T("開始協作");
            pause.Enabled=stop.Enabled=active;configure.Enabled=projects.Enabled=folder.Enabled=create.Enabled=!active;skip.Visible=retry.Visible=pending;
            var receipt=pending && record!=null?record.Turns.LastOrDefault(t=>t.Discussion==state.InFlight):null;
            reviewReport.Visible=!pending && !active && state.Reports.Any(r=>r.Decision!=null);
            changeSeat.Visible=pending && state.Partner==null && (receipt==null || receipt.State!="待存檔");
            limitedTurn=receipt!=null && receipt.FinishReason=="length"?receipt:null;adjustLimit.Visible=limitedTurn!=null;
            string note=receipt==null?"":receipt.Note??"";
            unsent=pending && receipt!=null && state.Members[state.Next].Service==receipt.Target && (note.Contains("上次請求尚待核對") || note.Contains("目前預算不足以預留下一筆費用"));
            retry.Text=receipt!=null && receipt.State=="待存檔"?Loc.T("只重存檔案"):unsent?Loc.T("繼續此步"):Loc.T("重試此步");
            chargeTurn=hub.Store.PendingCharge(current,receipt)!=null?receipt:null;
            verify.Text=chargeTurn==null?Loc.T("核對原回覆"):Loc.T("核對上筆費用");retry.Enabled=true;
            verify.Visible=chargeTurn!=null || pending && receipt!=null && receipt.Target==Services.Codex && !string.IsNullOrEmpty(receipt.CodexTurnId);
            start.Visible=!pending && !active;pause.Visible=stop.Visible=active;files.CanCreate=!active;
            if(pending && !verify.Visible && (string.IsNullOrWhiteSpace(state.Detail) || state.Detail.Contains("未確認完成")))lastGuide.Text=Loc.T("先查看檔案櫃。仍缺少成果可選「重試此步」，再按「繼續協作」。");
            if(unsent)lastGuide.Text=Loc.T("這一步先前尚未送出。按「繼續此步」接著工作，費用可稍後核對。");
            else if(chargeTurn!=null)lastGuide.Text=Loc.T("上筆費用可稍後核對。要接續請選「重試此步」，再按「繼續協作」。");
            else if(pending && receipt!=null && (receipt.Note??"").Contains("上次請求尚待核對"))lastGuide.Text=Loc.T("可選「重試此步」，再按「繼續協作」。");
            showNotice=pending || !string.IsNullOrEmpty(state.Alert);
            if(!pending && current!=null){
                var saved=hub.Store.Get(current.Id);
                if(saved!=null && !string.IsNullOrEmpty(saved.QuotaNotice)){
                    showNotice=true;lastGuide.Text=Loc.Notice(saved.QuotaNotice)+(string.IsNullOrWhiteSpace(state.Directive)?"":"  ·  "+state.Directive);
                }
            }
            if(!string.IsNullOrEmpty(state.Alert))lastGuide.Text=Loc.Notice(state.Alert);
            if(!pending && (state.Status.StartsWith("待") && state.Status!="待接續" || state.Status=="已略過"))lastGuide.Text=Loc.Notice(state.Detail);
            if(receipt!=null && receipt.State=="待存檔")lastGuide.Text=Loc.Notice(receipt.Note);
            if(!active && !pending && state.Status=="已完成" && state.Delivered!=null)
                lastGuide.Text=Path.GetFileName(state.Delivered)+"   ·   "+(state.Verdict=="通過"?Loc.T("內容已驗收   ·   ")+state.Proof:Loc.T("已交付，尚未驗收"));
            read.Enabled=reports.SelectedItem!=null;ShowAssignment();if(fitRoom!=null)fitRoom();
        }
        protected override void Dispose(bool disposing){if(disposing && !disposed){disposed=true;hub.RoomActivity-=Activity;director.Stop();clock.Dispose();}base.Dispose(disposing);}
    }
}
