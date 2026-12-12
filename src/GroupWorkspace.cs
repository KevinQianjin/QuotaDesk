using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed partial class GroupWorkspace : Form
    {
        private readonly RelayController hub;
        private readonly Func<string,IWin32Window,Task> connect;
        private readonly ComboBox projects=Pick("GroupProjects","工作"),provider=Pick("SoloProvider","單模型工具"),versions=Pick("GroupVersions","成果版本");
        private readonly Label status=Ui.Label("",Ui.Small,Ui.Muted);
        private readonly TextBox input=new TextBox{Name="GroupInput",AccessibleName="這次想完成什麼",Multiline=true,MaxLength=6000,Dock=DockStyle.Fill,BorderStyle=BorderStyle.None};
        private readonly RichTextBox output=new RichTextBox{Name="GroupOutput",ReadOnly=true,DetectUrls=false,Dock=DockStyle.Fill,BorderStyle=BorderStyle.None};
        private readonly CardConversation history;
        private readonly Button older;
        private const int RecentTurns=8;
        private int historyLimit=RecentTurns;
        private bool showEarlier,updatingVersions;
        private long loadedVersion=-1;
        private int projectLoad;
        private bool openingHistory,refreshingIndex;
        private Button settingsButton;
        private TaskCardRecord viewState;
        private WorkspaceDocumentIntent pendingDocument;
        private string historyStamp,versionKey;
        private CardTurn priorContent;
        private readonly Button send,files,dropQuote,create,pauseWork;
        private readonly FolderShortcut folderLink=new FolderShortcut();
        internal RecordStore RecordLocation;
        private void StorageDetails()
        {
            using(var sheet=new LocalLocations(RecordLocation,hub,Current))sheet.ShowDialog(this);
        }
        private Button export,compare;
        private WorkspaceDocumentList documents;
        private Action createDocuments,createDrafts;
        private readonly ContextMenuStrip projectMenu=new ContextMenuStrip();
        private readonly SegmentedBar pages=new SegmentedBar("GroupPages","工作","成果庫");
        private readonly SegmentedBar workView=new SegmentedBar("WorkView","對話","3D 場景");
        private readonly SegmentedBar resultView=new SegmentedBar("ResultView","本機文件","定稿與草稿");
        private WorkspaceView activeView;
        private bool routing;
        private Action showView,fitWorkspace;
        private string resultStamp;
        private Action arrangeWelcome;
        private readonly Panel welcome=new Panel{Dock=DockStyle.Fill,BackColor=Ui.Card};
        private readonly Timer clock=new Timer{Interval=550};
        private readonly Dictionary<string,string> drafts=new Dictionary<string,string>();
        private GroupSettings settings=Defaults();
        private string projectId,job,lastView,quote,quoteId;
        private bool binding,preparing,share,outputDark;
        private string versionSource;
        private ReplyDocument versionPage;
        private RelayProject Current{get{return projectId==null?null:hub.Store.Get(projectId);}}

        private static ComboBox Pick(string name,string label)
        {return new SettingsChoice{Name=name,AccessibleName=label,DropDownStyle=ComboBoxStyle.DropDownList,Anchor=AnchorStyles.Left|AnchorStyles.Right};}
        private static Button ActionButton(string name,string caption,bool primary,Action action)
        {
            var button=DiscussionSetupDialog.DiscussionButton(caption,name,primary);button.Click+=(s,e)=>action();return button;
        }
        private static TableLayoutPanel Row(params int[] widths)
        {
            var row=Ui.Table(widths.Length,1);Ui.Row(row,-1);foreach(int w in widths)Ui.Col(row,w);return row;
        }
        private static GroupSettings Defaults()
        {return new GroupSettings{Solo=new DiscussionSeat{Service=Services.Codex},Seats=new[]{new DiscussionSeat{Service=Services.Codex},new DiscussionSeat{Service=Services.Antigravity}},Rounds=1};}

        internal GroupWorkspace(RelayController controller,Func<string,IWin32Window,Task> manage,Action<string,string> handoff=null,Action<string,string> crewStep=null,bool allowMotion=true)
        {
            DoubleBuffered=true;hub=controller;connect=manage;sceneMotion=allowMotion;
            if(handoff==null)handoff=TakeResult;if(crewStep==null)crewStep=OpenSeat;
            var grid=QuotaToolUi.Layout(this,"工作台",new Size(1060,756),62,50,0,-1,112);
            grid.SuspendLayout();grid.Padding=new Padding(25,15,25,19);
            MinimumSize=new Size(470,428);FormBorderStyle=FormBorderStyle.Sizable;
            var head=Row(94,-1,168,98);
            create=ActionButton("GroupNew","☰  專案",false,()=>Guard(ProjectMenu));head.Controls.Add(create,0,0);
            head.Controls.Add(projects,1,0);head.Controls.Add(pages,2,0);
            projects.Margin=new Padding(8,0,10,0);projects.Font=Ui.Bold;
            create.AccessibleName="工作歷史與新增工作";
            var manageWork=settingsButton=DiscussionSetupDialog.DiscussionButton("設定","GroupManage",false);manageWork.Click+=(s,e)=>MenuFor(manageWork);head.Controls.Add(manageWork,3,0);
            foreach(var b in new[]{create,manageWork}){b.Dock=DockStyle.None;b.Anchor=AnchorStyles.Left|AnchorStyles.Right;((SoftButton)b).Pill=false;}
            grid.Controls.Add(head,0,0);
            var tools=new CommandStrip{Name="WorkspaceTools"};
            tools.Add(workView);tools.Add(resultView);resultView.Visible=false;
            folderLink.Click+=(s,e)=>Guard(StorageDetails);tools.Add(folderLink,117,true);
            provider.AccessibleName="工作模型或團隊";
            provider.Items.Add("團隊");provider.Items.AddRange(TaskRoutes.ServicesList.Cast<object>().ToArray());provider.SelectedIndex=0;
            provider.Items.Add("智慧推薦");
            foreach(string template in RoleCatalog.Presets.Keys)provider.Items.Add(template);
            provider.Items.Add("我的團隊…");provider.Items.Add("自訂團隊…");provider.MaxDropDownItems=12;
            var roleButton=ActionButton("DirectTeam","成員與分工",false,()=>Guard(()=>ConfigureTeam(false)));
            tools.Add(roleButton);
            var memory=ActionButton("DirectMemory","記憶",false,()=>Guard(OpenMemory));tools.Add(memory);
            var findWork=ActionButton("FindJob","搜尋",false,()=>Guard(FindWork));
            var editions=ActionButton("WorkEditions","版本",false,()=>Guard(Editions));
            tools.Add(findWork);tools.Add(editions);findWork.Visible=editions.Visible=false;
            var back=ActionButton("BackToWork","返回工作",false,()=>Navigate(WorkspaceView.Conversation));tools.Add(back);back.Visible=false;
            grid.Controls.Add(tools,0,1);
            var canvas=new Surface{Name="WorkspaceCanvas",CornerRadius=22,Padding=new Padding(10),Margin=new Padding(0,0,0,8)};
            grid.Controls.Add(canvas,0,3);
            var chat=new Panel{Dock=DockStyle.Fill,BackColor=Ui.Card};
            chatRows=Ui.Table(1,2);Ui.Col(chatRows,-1);Ui.Row(chatRows,0);Ui.Row(chatRows,-1);chatRows.Margin=Padding.Empty;chat.Controls.Add(chatRows);
            viewHost=new Panel{Name="WorkViewHost",Dock=DockStyle.Fill,BackColor=Ui.Card,Visible=false};canvas.Controls.Add(viewHost);
            TableLayoutPanel results=null;
            createDocuments=()=>{
                if(documents!=null)return;
                documents=new WorkspaceDocumentList(hub,()=>Current,ChooseDocumentFolder,EditLocalFile,NewBlankFile);
                canvas.Controls.Add(documents);documents.CanCreate=!preparing && (projectId==null || !hub.Busy(projectId));
            };
            canvas.Controls.Add(chat);
            Action<string> follow=handoff==null?null:(Action<string>)(turn=>Guard(()=>handoff(projectId,turn)));
            history=new CardConversation(id=>Guard(()=>Inspect(id)),follow,null,Explain,id=>Guard(()=>{WorkspaceFileUi.ReadReply(this,hub,Current,id);if(documents!=null && documents.Visible)documents.RefreshFiles(null);historyStamp=null;RefreshWork(true);}));history.OnPaper();chatRows.Controls.Add(history,0,1);
            history.OpenFile=id=>Guard(()=>OpenTurnFile(id));
            history.ViewLocation=id=>Guard(()=>{
                var project=Current;if(project==null)return;
                var file=hub.Documents.List(project).FirstOrDefault(x=>x.Turn==id);
                if(file==null)throw new IOException("這份文件的紀錄已被移除。");
                using(var sheet=new LocalLocations(RecordLocation,hub,project,file.Path))sheet.ShowDialog(this);
            });
            history.LoadFull=id=>{var p=Current;var t=p==null?null:ViewRecord(p).Turns.Find(v=>v.Id==id);return t==null?null:hub.Cards.FullReply(p,t);};
            history.FixTurn=id=>Guard(()=>FixTurn(id));
            history.ChangeProvider=id=>Guard(()=>ReplaceModel(id));
            history.PendingChargeAction=id=>ChargeReview.For(hub,Current,id);
            if(crewStep!=null)history.PendingCrewAction=turnId=>{
                var p=Current;if(p==null)return null;var record=ViewRecord(p);
                var item=record.Turns.FirstOrDefault(t=>t.Id==turnId);
                if(item==null || record.Crew==null || record.Crew.InFlight==null || record.Crew.InFlight!=item.Discussion)return null;
                return ()=>crewStep(p.Id,item.Discussion);
            };
            older=ActionButton("EarlierTurns","載入較早的對話",false,()=>Guard(()=>{historyLimit+=RecentTurns;showEarlier=true;RefreshWork(true);}));
            older.Dock=DockStyle.Fill;older.Margin=Padding.Empty;older.Visible=false;chatRows.Controls.Add(older,0,0);
            welcome.Visible=false;chat.Controls.Add(welcome);
            createDrafts=()=>{
                if(results!=null)return;
                results=Ui.Table(1,2);Ui.Col(results,-1);Ui.Row(results,50);Ui.Row(results,-1);results.Padding=new Padding(10);
                canvas.Controls.Add(results);
                var actions=Row(-1,105,110);actions.Controls.Add(versions,0,0);
                compare=ActionButton("GroupCompare","查看差異",false,()=>Guard(()=>Inspect(SelectedVersion==null?null:SelectedVersion.Revision)));actions.Controls.Add(compare,1,0);
                export=ActionButton("GroupExport","存成文件…",false,()=>Guard(Export));actions.Controls.Add(export,2,0);results.Controls.Add(actions,0,0);
                var paper=new Panel{Dock=DockStyle.Fill,BackColor=Ui.Card,Padding=new Padding(12)};output.BackColor=Ui.Card;output.ForeColor=Ui.Ink;output.Font=Ui.Body;paper.Controls.Add(output);results.Controls.Add(paper,0,1);
                versions.SelectedIndexChanged+=(s,e)=>{if(!updatingVersions)ShowVersion();};
            };
            pages.Changed+=()=>{if(!routing)Navigate(pages.SelectedIndex==0?(workView.SelectedIndex==1?WorkspaceView.Studio:WorkspaceView.Conversation):
                resultView.SelectedIndex==0?WorkspaceView.Files:WorkspaceView.Drafts);};
            workView.Changed+=()=>{if(!routing)Navigate(workView.SelectedIndex==0?WorkspaceView.Conversation:WorkspaceView.Studio);};
            resultView.Changed+=()=>{if(!routing)Navigate(resultView.SelectedIndex==0?WorkspaceView.Files:WorkspaceView.Drafts);};
            showView=()=>{
                var v=activeView;bool assets=v==WorkspaceView.Files || v==WorkspaceView.Drafts;
                bool choosing=v==WorkspaceView.Handoff;
                workView.Visible=!assets && !choosing;
                folderLink.Visible=!choosing;
                roleButton.Visible=v==WorkspaceView.Studio;
                memory.Visible=v==WorkspaceView.Studio;
                resultView.Visible=assets;findWork.Visible=editions.Visible=assets;back.Visible=choosing;
                if(v==WorkspaceView.Drafts)createDrafts();
                if(v==WorkspaceView.Files)createDocuments();
                if(results!=null)results.Visible=v==WorkspaceView.Drafts;
                chat.Visible=v==WorkspaceView.Conversation;
                if(documents!=null)documents.Visible=v==WorkspaceView.Files;
                viewHost.Visible=v==WorkspaceView.Studio || choosing;
                if(crewPage!=null && v!=WorkspaceView.Studio)crewPage.Hide();
                if(handoffPage!=null && !choosing)handoffPage.Hide();
                if(viewHost.Visible){viewHost.BringToFront();Guard(()=>OpenView(v));if(v==WorkspaceView.Studio)RefreshWork(true);}
                else if(v==WorkspaceView.Files){documents.BringToFront();documents.RefreshFiles(null);}
                else if(v==WorkspaceView.Drafts){results.BringToFront();BindVersions();ShowVersion();}
                else {chat.BringToFront();RefreshWork(true);}
                if(fitWorkspace!=null)fitWorkspace();
            };
            var statusRow=Row(-1,0);
            status.Name="GroupStatus";status.AutoEllipsis=true;statusRow.Controls.Add(status,0,0);
            resolve=ActionButton("ResolveIssue","調整設定",false,()=>Guard(()=>{if(resolveAction!=null)resolveAction();}));
            resolve.Visible=false;statusRow.Controls.Add(resolve,1,0);grid.Controls.Add(statusRow,0,2);
            status.TextChanged+=(s,e)=>{resolveAction=null;resolve.Visible=false;status.ForeColor=Ui.Muted;};
            var well=new Surface{Name="GlassComposer",Frosted=true,CornerRadius=21,Padding=new Padding(14,9,14,7)};
            var composer=Ui.Table(1,2);Ui.Col(composer,-1);Ui.Row(composer,-1);Ui.Row(composer,42);
            input.Font=Ui.Body;input.ForeColor=Ui.Ink;input.BackColor=Ui.Card;input.Margin=new Padding(3,3,3,6);
            composer.Controls.Add(input,0,0);well.Controls.Add(composer);grid.Controls.Add(well,0,4);
            var footer=new CommandStrip{Name="WorkspaceCommands"};
            files=ActionButton("GroupFiles","＋",false,()=>Guard(AddMenu));files.AccessibleName="附加檔案、引用或匯入工作";
            footer.Add(files,38);footer.Add(provider,128);
            modelAction=ActionButton("ModeOptions","分工",false,()=>Guard(Configure));footer.Add(modelAction);
            var fill=new Panel{BackColor=Color.Transparent};footer.Add(fill,1,true);

            dropQuote=ActionButton("GroupDropQuote","移除引用",false,()=>{quote=quoteId=null;RefreshWork(true);});dropQuote.Visible=false;footer.Add(dropQuote);
            pauseWork=ActionButton("PauseWorkspace","暫停",false,()=>{var run=hub.ActiveWorkspace(projectId);if(run!=null)run.TogglePause();RefreshWork(true);});
            pauseWork.Visible=false;footer.Add(pauseWork);
            send=ActionButton("GroupStart","送出",true,Start);footer.Add(send,68,false,true);composer.Controls.Add(footer,0,1);
            projects.SelectedIndexChanged+=(s,e)=>{if(!binding)Guard(()=>Choose((projects.SelectedItem as RelayProject)));};
            input.KeyDown+=(s,e)=>{if(e.Control && e.KeyCode==Keys.Enter && send.Enabled && !preparing && (Current==null || !hub.Busy(projectId))){e.SuppressKeyPress=true;Start();}};
            input.TextChanged+=(s,e)=>{UpdateButtons();if(welcome.Visible && arrangeWelcome!=null)arrangeWelcome();};
            provider.SelectedIndexChanged+=(s,e)=>{
                if(binding || provider.SelectedIndex<0)return;
                string mode=provider.Text;
                if(provider.SelectedIndex>TaskRoutes.ServicesList.Length){
                    SetMode();
                    Guard(()=>PickPlan(mode));return;
                }
                settings.Smart=false;settings.Single=provider.SelectedIndex!=0;
                settings.Roles=!settings.Single;
                if(settings.Single){
                    var next=new DiscussionSeat{Service=provider.Text};var p=Current;
                    if(p!=null){var record=ViewRecord(p);record.ModelChoices.TryGetValue(next.Service,out next.Model);record.EffortChoices.TryGetValue(next.Service,out next.Effort);}
                    settings.Solo=next;
                }
                SetMode();RefreshWork(true);if(crewPage!=null)crewPage.ReloadScene();if(activeView==WorkspaceView.Studio)Navigate(activeView);
            };

            bool fitting=false;
            Action fit=()=>{
                if(!IsHandleCreated || grid.Width<1 || fitting)return;
                fitting=true;grid.SuspendLayout();
                try{
                    using(var graphics=CreateGraphics()){
                        float scale=graphics.DpiX/96f;Func<int,int> px=n=>(int)Math.Ceiling(n*scale);
                        bool narrow=grid.Width<px(720),documentPage=activeView!=WorkspaceView.Conversation && !(activeView==WorkspaceView.Studio && crewPage!=null && crewPage.Projected);
                        history.SetScale(scale);grid.Padding=new Padding(px(narrow?12:25),px(narrow?6:15),px(narrow?12:25),px(narrow?8:19));
                        int available=Math.Max(1,grid.ClientSize.Width-grid.Padding.Horizontal);
                        int headerW=Math.Max(CommandStrip.TextWidth(graphics,manageWork.Text,manageWork.Font),CommandStrip.TextWidth(graphics,create.Text,create.Font))+px(28);
                        head.ColumnStyles[0].Width=head.ColumnStyles[3].Width=Math.Max(px(73),headerW);
                        head.ColumnStyles[2].Width=Math.Max(px(131),2*(CommandStrip.TextWidth(graphics,"成果庫",Ui.Bold)+px(16))+px(12));
                        int line=Math.Max(px(35),Math.Max(projects.PreferredHeight,TextRenderer.MeasureText(graphics,"額Ag",manageWork.Font).Height)+px(10));
                        create.Height=manageWork.Height=line;grid.RowStyles[0].Height=line+px(narrow?6:12);
                        grid.RowStyles[1].Height=tools.RequiredHeight(available)+px(narrow?6:13);
                        canvas.Margin=new Padding(0,0,0,documentPage?0:px(narrow?6:10));
                        well.Visible=!documentPage;statusRow.Visible=(!documentPage || resolveAction!=null) && status.Text.Length>0;
                        statusRow.ColumnStyles[1].Width=resolveAction==null?0:CommandStrip.TextWidth(graphics,resolve.Text,resolve.Font)+px(36);
                        grid.RowStyles[2].Height=statusRow.Visible?Math.Max(resolveAction==null?px(26):line+px(6),status.Font.Height+px(6)):0;
                        if(!documentPage){
                            int commands=footer.RequiredHeight(Math.Max(1,available-well.Padding.Horizontal));
                            composer.RowStyles[1].Height=commands;
                            grid.RowStyles[4].Height=commands+well.Padding.Vertical+Math.Max(px(narrow?48:62),input.Font.Height*2+px(9));
                        }else grid.RowStyles[4].Height=0;
                    }
                }finally{grid.ResumeLayout(true);fitting=false;}
            };
            fitWorkspace=fit;status.TextChanged+=(s,e)=>fit();tools.MetricsChanged+=fit;footer.MetricsChanged+=fit;grid.SizeChanged+=(s,e)=>fit();VisibleChanged+=(s,e)=>fit();
            clock.Tick+=(s,e)=>TickWorkspace();
            EventHandler visibility=(s,e)=>{
                clock.Enabled=Visible && WindowState!=FormWindowState.Minimized;
                if(crewPage!=null && !crewPage.IsDisposed)crewPage.RefreshVisibility();
            };
            VisibleChanged+=visibility;Resize+=visibility;FormClosing+=(s,e)=>{
                if(pendingPreview!=null)pendingPreview.TrySetResult(false);
                if(!hub.Store.ResetPending)Guard(SaveInput);
                if(e.CloseReason==CloseReason.UserClosing && crewPage!=null && crewPage.InSession){e.Cancel=true;Hide();}
            };
            grid.ResumeLayout(false);
            Load+=(s,e)=>Guard(()=>{var list=hub.Store.Listed();
                var last=list.FirstOrDefault(p=>p.Id==hub.Store.Index.LastGroupProject)??list.FirstOrDefault(p=>p.Id==hub.Store.Index.LastCrewProject);
                Choose(last);fit();});
        }
        internal void RefreshAppearance(bool themeChanged)
        {
            if(crewPage!=null && !crewPage.IsDisposed)crewPage.RefreshLight();
            if(themeChanged)
            {
                var pairs=new[]{new[]{0xF4F6FA,0x131720},new[]{0xFFFFFF,0x202632},new[]{0xF0F4F9,0x2C3544},
                    new[]{0x172437,0xF5F7FB},new[]{0x56647A,0xBDC8DB},new[]{0x195DCC,0xB5D4FF},new[]{0xE4EEFF,0x263A58}};
                var map=pairs.ToDictionary(v=>Ui.ColorPair(v[0],v[1],!Ui.Dark).ToArgb(),v=>Ui.ColorPair(v[0],v[1]));
                Recolor(this,map);history.RefreshAppearance();ShowVersion();Ui.StyleTitleBar(this);
            }
            Invalidate(true);
        }
        private static void Recolor(Control parent,Dictionary<int,Color> palette)
        {
            foreach(Control child in parent.Controls)Recolor(child,palette);
            Color c;
            if(palette.TryGetValue(parent.BackColor.ToArgb(),out c))parent.BackColor=c;
            if(palette.TryGetValue(parent.ForeColor.ToArgb(),out c))parent.ForeColor=c;
            var button=parent as SoftButton;if(button!=null)button.RefreshTone();
        }
        protected override void OnPaintBackground(PaintEventArgs e)
        {if(!GlassMaterial.Background(e.Graphics,this))base.OnPaintBackground(e);}
        private void BuildWelcome()
        {
            var title=Ui.Label("這次想完成什麼？",Ui.Heading,Ui.Ink);title.Dock=DockStyle.None;title.TextAlign=ContentAlignment.MiddleCenter;
            var note=Ui.Label("輸入你的任務，或從下方選擇模型與團隊。",Ui.Body,Ui.Muted);note.Dock=DockStyle.None;note.TextAlign=ContentAlignment.MiddleCenter;
            welcome.Controls.Add(title);welcome.Controls.Add(note);
            var plan=ActionButton("SmartTeam","智慧推薦",false,()=>Guard(()=>{if(settings.Smart && input.TextLength==0)provider.DroppedDown=true;else PickPlan("智慧推薦");}));
            plan.Dock=DockStyle.None;plan.AutoSize=false;plan.Anchor=AnchorStyles.Top|AnchorStyles.Left;
            plan.AccessibleName="預覽本機推薦的團隊";
            welcome.Controls.Add(plan);
            var marks=TaskRoutes.ServicesList.Select(service=>new PictureBox{Image=QuotaRing.Mark(service),SizeMode=PictureBoxSizeMode.Zoom,AccessibleName=service}).ToArray();
            welcome.Controls.AddRange(marks);
            arrangeWelcome=()=>{
                var active=settings.Single?new[]{settings.Solo}:UsesRoles(viewState)?viewState.Crew.Members.Select(m=>m.Seat()).ToArray():settings.Seats;
                if(settings.Smart){
                    title.Text=input.TextLength==0?"今天想完成什麼？":"建議使用「"+TeamAdvisor.Kind(input.Text)+"」";
                    note.Text="先在本機建議角色與任務，確認後才開始。";
                    plan.Text=input.TextLength>0?"調整分工":"選擇團隊";
                }else{
                    title.Text="這次想完成什麼？";
                    note.Text=!settings.Single && input.TextLength>6 && !UsesRoles(viewState) && !IsLocal(DocumentIntent(input.Text))?
                        "建議使用「"+TeamAdvisor.Kind(input.Text)+"」。可先預覽分工。":"輸入你的任務，或從下方選擇模型與團隊。";
                    plan.Text="智慧推薦";
                }
                var names=active.Where(s=>s!=null).Select(s=>s.Service).Distinct().ToArray();
                if(settings.Smart && viewState!=null && viewState.Journal.Privacy==WorkJournal.Strict)
                    names=names.Where(s=>s!=Services.Antigravity).ToArray();
                foreach(var mark in marks)mark.Visible=names.Contains(mark.AccessibleName);
                var selected=marks.Where(mark=>names.Contains(mark.AccessibleName)).ToArray();
                int side=Math.Max(25,Math.Min(Math.Max(44,Ui.Body.Height*2),welcome.Height/5)),gap=12;
                int h=title.Font.Height+11,n=note.Font.Height+7,y=Math.Max(3,(welcome.Height-side-h-n-75)/2);
                for(int i=0;i<selected.Length;i++)selected[i].SetBounds((welcome.Width-(side+gap)*selected.Length+gap)/2+i*(side+gap),y,side,side);
                title.SetBounds(0,y+side+12,welcome.Width,h);note.SetBounds(0,title.Bottom+3,welcome.Width,n);
                int buttonWidth=Math.Max(154,TextRenderer.MeasureText("智慧推薦",plan.Font).Width+50),buttonHeight=Math.Max(38,plan.Font.Height+15);
                plan.Enabled=provider.Enabled;plan.Visible=welcome.Height>=note.Bottom+buttonHeight+20;
                plan.SetBounds(Math.Max(0,(welcome.Width-buttonWidth)/2),note.Bottom+12,buttonWidth,buttonHeight);
            };
            welcome.Resize+=(s,e)=>arrangeWelcome();
        }
        private void SetMode()
        {
            binding=true;
            try
            {
                if(settings.Seats==null || settings.Seats.Length<2){var initial=Defaults();settings.Seats=initial.Seats;settings.Rounds=1;}
                if(settings.Solo==null)settings.Solo=new DiscussionSeat{Service=Services.Codex};
                provider.SelectedItem=settings.Smart?"智慧推薦":settings.Single?settings.Solo.Service:"團隊";
                modelAction.Text=settings.Single?"型號":"分工";
            }
            finally{binding=false;}
        }
        private void Guard(Action action){try{action();}catch(Exception ex){if(!IsDisposed)ShowIssue(ex);}}
        private void Choose(RelayProject selected)
        {
            if(preparing || (crewPage!=null && crewPage.InSession && (selected==null || selected.Id!=projectId))){LoadProjects();return;}
            var priorPage=activeView;resultStamp=null;
            SaveInput();int load=++projectLoad;openingHistory=false;
            projectId=selected==null?null:selected.Id;job=selected==null?null:selected.Job;quote=quoteId=null;share=false;lastView=null;
            loadedVersion=-1;viewState=null;historyLimit=RecentTurns;preparedReplies=null;showEarlier=false;historyStamp=null;pendingDocument=null;priorContent=null;
            if(selected!=null){
                var file=new FileInfo(Path.Combine(hub.Store.JobDir(selected.Job),TaskCardRecords.Record));
                if(file.Exists && file.Length>=32*1024){
                    openingHistory=true;settingsButton.Enabled=provider.Enabled=pages.Enabled=workView.Enabled=files.Enabled=send.Enabled=false;
                    history.ClearForLoad();older.Visible=false;chatRows.RowStyles[0].Height=0;
                    input.Clear();welcome.Visible=false;history.Visible=true;LoadProjects();status.Text="正在載入最近的對話…";OpenLargeProject(selected,priorPage,load);return;
                }
            }
            BindProject(selected,priorPage,null);
        }
        private void BindProject(RelayProject selected,WorkspaceView priorPage,string typed)
        {
            var state=ViewRecord(selected);
            if(state!=null && state.GroupQuoteTurn!=null)
            {
                var quoted=state.Turns.FirstOrDefault(t=>state.Journal.Visible(t) && t.Id==state.GroupQuoteTurn && !string.IsNullOrWhiteSpace(t.Reply));
                if(quoted!=null){quoteId=quoted.Id;quote=RelayJson.Short(quoted.Reply,4000);}
            }
            settings=state==null || state.Group==null?Defaults():state.Group;storedSettings=RelayJson.Encode(settings);SetMode();
            string pending;input.Text=drafts.TryGetValue(job??"",out pending)?pending:state==null?"":state.GroupInput??"";
            if(!string.IsNullOrEmpty(typed))input.AppendText(typed);
            settingsButton.Enabled=pages.Enabled=workView.Enabled=true;
            LoadProjects();Remember();
            if(priorPage==WorkspaceView.Studio || priorPage==WorkspaceView.Handoff){OpenView(priorPage);RefreshWork(true);}
            else{Navigate(WorkspaceView.Conversation);input.Focus();}
        }
        private string storedSettings;
        private TaskCardRecord ViewRecord(RelayProject p)
        {
            if(p==null)return null;
            lock(hub.Store.Gate)
            {
                long version=hub.Cards.VersionFor(p.Job);
                if(viewState==null || viewState.Job!=p.Job || loadedVersion!=version){viewState=hub.Cards.Read(p,false);loadedVersion=version;}
                return viewState;
            }
        }
        private void SaveInput()
        {
            if(binding || settings==null || RelayFiles.HasCredential(input.Text))return;
            if(openingHistory){
                if(input.TextLength>0 && Current!=null){
                    lock(hub.Store.Gate){
                        var old=hub.Cards.Read(Current,false);old.GroupInput=(old.GroupInput??"")+input.Text;
                        hub.Cards.Save(old);drafts[job]=old.GroupInput;
                    }
                }
                return;
            }
            drafts[job??""]=input.Text;
            var p=Current;
            if(p==null && projectId!=null)return;
            if(p==null && !string.IsNullOrWhiteSpace(input.Text))p=EnsureProject();
            if(p==null || p.Job!=job)return;
            lock(hub.Store.Gate)
            {
                var state=ViewRecord(p);
                if((state.GroupInput??"")==input.Text && state.GroupQuoteTurn==quoteId && RelayJson.Encode(state.Group)==RelayJson.Encode(settings) && storedSettings==RelayJson.Encode(settings))return;
                state=hub.Cards.Read(p,false);state.GroupInput=input.Text;state.GroupQuoteTurn=quoteId;state.Group=settings;hub.Cards.Save(state);storedSettings=RelayJson.Encode(settings);
            }
        }
        private void Remember()
        {
            lock(hub.Store.Gate)
            {
                if(hub.Store.Index.LastGroupProject==projectId)return;
                hub.Store.Index.LastGroupProject=projectId;hub.Store.Persist();
            }
        }
        private void LoadProjects()
        {
            binding=true;
            try
            {
                projects.Items.Clear();projects.Items.Add("新的工作");
                foreach(var p in hub.Store.Listed())projects.Items.Add(p);
                var found=projects.Items.OfType<RelayProject>().FirstOrDefault(p=>p.Id==projectId);
                projects.SelectedIndex=found==null?0:projects.Items.IndexOf(found);
            }
            finally{binding=false;}
        }
        private RelayProject EnsureProject()
        {
            var current=Current;
            if(current!=null)
            {
                if(current.Job!=job || current.Closed || current.HiddenFromList)throw new RelayRefused("這項工作已關閉，請重新選擇。");
                return current.Copy();
            }
            var p=new RelayProject{GroupWorkspace=true,OriginalProvider="工作區",Name="多模型工作",LastOpened=DateTime.UtcNow.Ticks};
            string title=input.Text.Trim().Split('\n')[0].Trim();
            if(title.Length>0 && !RelayFiles.HasCredential(title))p.Name=RelayJson.Short(title,48);
            p.Root=Path.Combine(hub.Store.JobDir(p.Job),"group-files");Directory.CreateDirectory(p.Root);hub.Store.Put(p);
            projectId=p.Id;job=p.Job;drafts.Remove("");LoadProjects();Remember();return p.Copy();
        }
        internal void EditProjectDocument(string project,string path){if(preparing || Current!=null && hub.Busy(Current.Id))throw new RelayRefused("請等工作區本輪完成再編輯。");Choose(hub.Store.Get(project));EditLocalFile(path);}
        private void ChooseDocumentFolder()
        {
            var p=EnsureProject();if(hub.Busy(p.Id))throw new RelayRefused("請等本輪完成後再選擇文件資料夾。");
            using(var pick=new FolderBrowserDialog{Description="選擇這項工作的本機資料夾。執行工作的 CLI 可以在裡面讀寫檔案，建立的文件也會存到這裡。",SelectedPath=p.WorkFolder??WorkspaceFileUi.Folder(p)})
                if(pick.ShowDialog(this)==DialogResult.OK){hub.Documents.SetWorkFolder(p,pick.SelectedPath);settings.ChatOnly=false;RefreshWork(true);}
        }
        private void EditLocalFile(string file)
        {
            file=WorkspaceDocuments.Resolve(file);if(!File.Exists(file))throw new IOException("找不到這份本機文件。");
            var p=EnsureProject();string folder=Path.GetDirectoryName(file);
            string prefix=RelayFiles.Root(p.Root)+Path.DirectorySeparatorChar;
            bool inside=file.StartsWith(prefix,StringComparison.OrdinalIgnoreCase);
            string relative=inside?RelayFiles.Relative(file.Substring(prefix.Length)):Path.GetFileName(file);
            bool dedicated=p.Draft!=null || (!inside && (!p.GroupWorkspace || p.Files.Length!=0)) ||
                p.Files.Any(f=>!string.Equals(f,relative,StringComparison.OrdinalIgnoreCase));
            if(dedicated)
            {
                SaveInput();p=new RelayProject{GroupWorkspace=true,Name=Path.GetFileName(file),Root=folder,OutputFolder=folder,OriginalProvider="工作區",LastOpened=DateTime.UtcNow.Ticks};
                hub.Store.Put(p);Choose(p);relative=Path.GetFileName(file);inside=true;
            }
            if(!hub.BeginReview(p.Id))throw new IOException("請等本輪完成後再編輯文件。");
            try
            {
                p=hub.Store.Get(p.Id).Copy();if(!inside)p.Root=folder;
                p.Files=new[]{relative};p.DiffOnly=false;hub.Store.Put(p);
                settings.LocalDocument=false;settings.Produce=true;share=true;SetMode();Navigate(WorkspaceView.Conversation);
                if(input.TextLength==0)input.Text="請修改「"+Path.GetFileName(file)+"」："+Environment.NewLine;
                RefreshWork(true);input.Select(input.TextLength,0);input.Focus();
            }
            finally{hub.EndReview(p.Id);}
        }
        private void ProjectDetails(RelayProject p)
        {
            var saved=hub.Documents.List(p);var record=ViewRecord(p);
            string body="工作目標\n"+(string.IsNullOrWhiteSpace(p.Goal)?p.Name:p.Goal)+"\n\n工作目錄\n"+p.Root+
                "\n\n文件儲存位置\n"+(p.OutputFolder??hub.Documents.WorkFolder(p,false))+"\n\n工作紀錄位置\n"+hub.Store.JobDir(p.Job)+
                "\n\n對話與文件\n"+record.Turns.Count+" 則紀錄 · "+saved.Count+" 份本機文件";
            using(var d=new DocumentReader(p.Name,body,false,null,null))d.ShowDialog(this);
        }
        private void RenameWork(RelayProject p)
        {
            string name=WorkspaceFileUi.NameDialog(this,"重新命名工作",p.Name);if(name==null)return;
            if(RelayFiles.HasCredential(name))throw new IOException("請移除名稱中的憑證。");
            if(!hub.BeginReview(p.Id))throw new IOException("這項工作正在更新，請稍後再試。");
            try
            {
                lock(hub.Store.Gate){var current=Current;if(current==null || current.Job!=p.Job)throw new IOException("這項工作已變更。");
                    var next=current.Copy();next.Name=name;hub.Store.Put(next);}
                LoadProjects();
            }
            finally{hub.EndReview(p.Id);}
        }
        private void DeleteWork(RelayProject p)
        {
            using(var review=new WorkRemoval(hub,p))
                if(review.ShowDialog(this)!=DialogResult.OK)return;
            drafts.Remove(p.Job);input.Clear();projectId=job=null;Choose(null);
        }
        private void ChooseFiles()
        {
            if(preparing)return;
            var p=EnsureProject();if(!hub.BeginReview(p.Id))throw new RelayRefused("請等本輪工作完成再變更檔案。");
            try
            {
                using(var form=new Form())
                {
                    var grid=QuotaToolUi.Layout(form,"本輪工作檔案",new Size(590,380),45,-1,46);
                    var include=new SettingsSwitch{Name="GroupShare",Text="本輪附上勾選的工作檔案與專案內容",Checked=share,Dock=DockStyle.Fill};grid.Controls.Add(include,0,0);
                    var list=new CheckedListBox{Dock=DockStyle.Fill,CheckOnClick=true,IntegralHeight=false};
                    foreach(var f in p.Files)list.Items.Add(f,true);grid.Controls.Add(list,0,1);
                    var row=Row(125,-1,84,95);
                    row.Controls.Add(ActionButton("GroupAddFiles","加入檔案…",false,()=>{
                        try
                        {
                            using(var pick=new OpenFileDialog{Multiselect=true,CheckFileExists=true,InitialDirectory=p.Root})
                            {
                                if(pick.ShowDialog(form)!=DialogResult.OK)return;
                                string root=p.GroupWorkspace && p.Files.Length==0 && list.Items.Count==0?Path.GetDirectoryName(pick.FileNames[0]):p.Root;
                                root=RelayFiles.Root(root);string prefix=root+Path.DirectorySeparatorChar;
                                var additions=new List<string>();
                                foreach(var file in pick.FileNames)
                                {
                                    if(!file.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))throw new IOException("請選擇同一個專案資料夾內的檔案。");
                                    string rel=RelayFiles.Relative(file.Substring(prefix.Length));RelayFiles.At(root,rel);additions.Add(rel);
                                }
                                foreach(var rel in additions)if(!list.Items.Contains(rel))list.Items.Add(rel,true);
                                p.Root=root;include.Checked=true;
                            }
                        }
                        catch(Exception ex){MessageBox.Show(form,ex.Message,"工作檔案");}
                    }),0,0);
                    row.Controls.Add(ActionButton("GroupFilesCancel","取消",false,form.Close),2,0);
                    row.Controls.Add(ActionButton("GroupFilesApply","使用",true,()=>form.DialogResult=DialogResult.OK),3,0);
                    grid.Controls.Add(row,0,2);if(form.ShowDialog(this)!=DialogResult.OK)return;
                    var chosen=list.CheckedItems.Cast<string>().ToArray();if(chosen.Length>100)throw new IOException("每次最多選擇 100 個檔案。");
                    if(!chosen.SequenceEqual(p.Files) && p.Draft!=null)throw new RelayRefused("請先處理目前草稿再更換工作檔案。");
                    p.Files=chosen;hub.Store.Put(p);share=include.Checked;RefreshWork(true);
                }
            }
            finally{hub.EndReview(p.Id);}
        }
        private bool EditTeam(RelayProject p)
        {
            using(var dialog=new DiscussionSetupDialog(hub,p,input.Text,settings.Seats[0],null,false,settings,settings.Produce,true))
            {
                if(dialog.ShowDialog(this)!=DialogResult.OK)return false;
                settings.Seats=dialog.Seats;settings.Summary=dialog.Summary;settings.Rounds=dialog.Rounds;
                lock(hub.Store.Gate){var state=hub.Cards.Read(p);state.Group=settings;hub.Cards.Save(state);}
                RefreshWork(true);return true;
            }
        }
        private void Configure(){Guard(()=>{
            var p=EnsureProject();
            if(!settings.Single){if(settings.Smart && input.Text.Trim().Length>0)PickPlan("智慧推薦");else ConfigureTeam(false);return;}
            var seat=settings.Solo;
            using(var d=new CardModelDialog(hub,p,seat.Service,settings.Produce,seat.Model,seat.Effort))
                if(d.ShowDialog(this)==DialogResult.OK)
                {
                    seat.Model=d.SelectedId;seat.Effort=d.SelectedEffort;
                    lock(hub.Store.Gate)
                    {
                        var record=hub.Cards.Read(p,false);record.Group=settings;
                        record.ModelChoices[seat.Service]=seat.Model;record.EffortChoices[seat.Service]=seat.Effort;hub.Cards.Save(record);
                    }
                    RefreshWork(true);
                }
        });}
        private void Explain(string id)
        {
            var p=Current;if(p==null || hub.Busy(p.Id))return;
            var turn=ViewRecord(p).Turns.LastOrDefault(t=>t.Id==id);if(turn==null)return;
            quoteId=turn.Id;quote=RelayJson.Short(turn.Reply,4000);dropQuote.Visible=true;
            if(input.TextLength==0)input.Text="請詳細說明 "+turn.Target+" 這則回覆的依據，並舉一個例子。";
            RefreshWork(true);input.Focus();
        }
        private bool CanContinue(TaskCardRecord record)
        {
            if(settings.Smart || !UsesRoles(record) || input.Text.Trim().Length!=0 || record.Crew.InFlight!=null || record.Crew.Goal==CrewState.Unassigned)return false;
            string status=record.Crew.Status;
            return status=="尚未開始" || status=="已暫停" || status=="待接續" || status=="已停止";
        }
        private void Start()
        {
            if(!preparing && !openingHistory && Current!=null && !hub.Busy(Current.Id) && CanContinue(viewState)){
                Guard(()=>InStudio(room=>{if(room.StartWithGuidance(null)){quote=quoteId=null;SaveInput();}}));
                return;
            }
            Submit(false);
        }
        private async void Submit(bool inspectOnly)
        {
            var p=Current;
            if(p!=null && hub.Discussing(p.Id)){
                var run=hub.ActiveWorkspace(p.Id);
                if(!inspectOnly && run!=null && input.TextLength>0)Guard(()=>{run.Guide(input.Text);if(crewPage!=null)crewPage.ShowDirective();input.Clear();status.Text="指示將交給下一位模型。";});
                else if(!inspectOnly && crewPage!=null && crewPage.InSession && input.TextLength>0)Guard(()=>{crewPage.SendGuide(input.Text);input.Clear();});
                return;
            }
            if(preparing || openingHistory || string.IsNullOrWhiteSpace(input.Text))return;
            string message=input.Text.Trim();preparing=true;UpdateButtons();
            try
            {
                if(RelayFiles.HasCredential(message))throw new RelayRefused("指示含疑似憑證，請先移除。");
                p=EnsureProject();
                if(p.GroupWorkspace && p.Name=="多模型工作" && !ViewRecord(p).Turns.Any())
                {p.Name=RelayJson.Short(message.Split('\n')[0].Trim(),48);hub.Store.Put(p);LoadProjects();}
                var request=DocumentIntent(message);
                if(settings.Smart && !IsLocal(request)){
                    preparing=false;
                    ReviewSuggestion(p,message,inspectOnly);
                    return;
                }
                if(UsesRoles(ViewRecord(p)) && !IsLocal(request)){
                    if(WorkspaceDocuments.Requested(message) && !ViewRecord(p).Crew.Members.Any(m=>m.Writes)){
                        ShowIssue(new RelayRefused("團隊目前是唯讀的。請先指定可建立文件的執行者。"));
                        return;
                    }
                    if(inspectOnly){
                        bool withFiles=share;string selectedText=quote;
                        var brief=await Task.Run(()=>new CrewDirector(hub).Prepare(p,message,withFiles,selectedText));
                        if(!IsDisposed && job==p.Job)await PreviewTransfer(null,true,brief);
                    }else{
                        Navigate(WorkspaceView.Studio);
                        if(crewPage.StartWithGuidance(message)){input.Clear();quote=quoteId=null;SaveInput();}
                    }
                    return;
                }
                var config=settings;bool attach=share;string cite=quote,target=null;
                var intent=request;
                if(intent!=null)
                {
                    if(inspectOnly && IsLocal(intent))return;
                    target=Destination(p,intent.Name);
                    if(target==null)return;
                    if(IsLocal(intent))
                    {
                        string body=intent.Previous && priorContent!=null && intent.Body==null && !intent.Blank?hub.Cards.FullReply(p,priorContent):intent.Body;
                        await WriteLocal(p,target,message,body,intent.Blank,intent.Body!=null);
                        return;
                    }
                }
                var seats=config.Single?new[]{config.Solo}:config.Seats;
                var plan=await Task.Run(()=>hub.PreviewDiscussion(p.Id,message,seats,config.Single?1:config.Rounds,attach,
                    config.Single?null:config.Summary,cite,null,true,config.Produce || target!=null,null,config.Single,target,!config.ChatOnly && (!attach || !config.Produce || target!=null)));
                if(IsDisposed || job!=p.Job)return;
                if(inspectOnly){await PreviewTransfer(plan,true);return;}
                bool confirmed=false;
                if(plan.Switching)
                {
                    confirmed=await PreviewTransfer(plan,false);
                    if(!confirmed)return;
                }
                if(plan.PaidCalls>0 && !hub.Api.ConnectedRegion(Services.DeepSeek).HasValue)
                {
                    if(connect==null)throw new RelayRefused("請先在 DeepSeek 額度卡連接金鑰。");
                    await connect(Services.DeepSeek,this);if(IsDisposed || !hub.Api.ConnectedRegion(Services.DeepSeek).HasValue)return;
                }
                var run=hub.RunWorkspace(plan,confirmed);
                if(!run.IsFaulted && input.Text.Trim()==message){input.Clear();quote=quoteId=null;SaveInput();}
                preparing=false;RefreshWork(true);await run;
                if(!IsDisposed && job==p.Job)RefreshWork(true);
            }
            catch(OperationCanceledException){if(!IsDisposed)status.Text="已停止本輪工作。";}
            catch(Exception ex){if(!IsDisposed)ShowIssue(ex);}
            finally{preparing=false;if(!IsDisposed)UpdateButtons();}
        }
        private WorkspaceDocumentIntent DocumentIntent(string text)
        {
            var p=Current;
            if(settings.ChatOnly && !settings.LocalDocument)return null;
            if(!settings.LocalDocument && share && settings.Produce && p!=null && p.Files.Length>0)return null;
            return WorkspaceDocumentIntent.Resolve(text,p==null?"工作文件":p.Name,settings.LocalDocument,pendingDocument);
        }
        private bool IsLocal(WorkspaceDocumentIntent intent)
        {return intent!=null && (intent.Blank || intent.Body!=null || intent.Previous && priorContent!=null);}
        private string Destination(RelayProject p,string name)
        {
            string folder=p.OutputFolder??hub.Documents.WorkFolder(p,true);
            if(!Directory.Exists(folder))return WorkspaceFileUi.Destination(this,p,name);
            return WorkspaceDocuments.Available(folder,name);
        }
        private async void NewBlankFile()
        {
            if(preparing)return;
            preparing=true;UpdateButtons();
            try
            {
                var p=EnsureProject();if(hub.Busy(p.Id))throw new RelayRefused("請等目前這輪完成後再建立文件。");
                string target=Destination(p,"空白文件.docx");
                if(target!=null)await WriteLocal(p,target,null,null,true);
            }
            catch(Exception ex){if(!IsDisposed)MessageBox.Show(this,ex.Message,"新增空白文件");}
            finally{preparing=false;if(!IsDisposed)UpdateButtons();}
        }
        private async Task WriteLocal(RelayProject p,string target,string message,string body,bool blank,bool literal=false)
        {
            if(!hub.BeginReview(p.Id))throw new RelayRefused("這項工作正在使用中，請稍後再試。");
            string receipt=message==null?null:Guid.NewGuid().ToString("N");
            string warning=null;
            try
            {
                await Task.Run(()=>{
                    if(blank)hub.Documents.CreateBlank(p,target,receipt);
                    else if(literal)hub.Documents.CreateLiteral(p,target,body,receipt);
                    else hub.Documents.Create(p,target,body,receipt);
                    if(receipt==null)return;
                    try
                    {
                        lock(hub.Store.Gate)
                        {
                            var card=hub.Cards.Read(p,false);
                            card.Turns.Add(new CardTurn{Id=receipt,Source=card.Owner,Target="QuotaDesk",Message=message,
                                Time=DateTime.UtcNow.Ticks,State="已記錄",Note="已在本機建立 · "+Path.GetFileName(target)});
                            hub.Cards.Save(card);
                        }
                    }
                    catch(IOException ex){warning="文件已儲存，但工作紀錄寫入失敗。"+ex.Message;}
                    catch(UnauthorizedAccessException ex){warning="文件已儲存，但無法更新工作紀錄。"+ex.Message;}
                });
            }
            finally{hub.EndReview(p.Id);}
            if(IsDisposed || job!=p.Job)return;
            if(message!=null && input.Text.Trim()==message){input.Clear();quote=quoteId=null;SaveInput();}
            if(crewPage!=null && activeView==WorkspaceView.Studio)crewPage.FileFromSupervisor(target);
            RefreshWork(true);if(activeView==WorkspaceView.Files)documents.RefreshFiles(target);
            if(warning!=null)MessageBox.Show(this,warning,"已建立文件");
        }
        private DiscussionSeat Resolved(DiscussionSeat choice,RelayProject p)
        {
            if(choice.Service!=Services.DeepSeek)return choice;
            return new DiscussionSeat{Service=choice.Service,Model=choice.Model,Effort=choice.Effort,Rate=CardModels.Rate(p??new RelayProject(),choice.Service,choice.Model)};
        }
        private bool switchPending,paid;
        private readonly Button modelAction;
        private void UpdateButtons()
        {
            if(send==null || openingHistory)return;
            var p=Current;bool busy=p!=null && hub.Busy(p.Id),running=busy && hub.Discussing(p.Id);
            files.Enabled=projects.Enabled=provider.Enabled=modelAction.Enabled=!preparing && !busy;
            if(documents!=null)documents.CanCreate=!preparing && !busy;
            if(crewPage!=null && crewPage.InSession)projects.Enabled=provider.Enabled=files.Enabled=modelAction.Enabled=false;
            create.Enabled=projects.Enabled;
            dropQuote.Visible=quoteId!=null;dropQuote.Enabled=!preparing && !busy;
            bool resume=CanContinue(viewState);
            bool ready=!preparing && !busy && (!string.IsNullOrWhiteSpace(input.Text) || resume);
            bool revision=share && settings.Produce && !settings.LocalDocument && p!=null && p.Files.Length>0;
            var intent=DocumentIntent(input.Text);bool direct=IsLocal(intent);
            var active=hub.ActiveWorkspace(projectId);
            pauseWork.Visible=active!=null && (active.CanGuide || active.Paused);
            pauseWork.Text=active!=null && active.Paused?"繼續":"暫停";
            send.Enabled=running?(active!=null?active.CanGuide:crewPage!=null && crewPage.InSession) && input.TextLength>0:ready;
            send.Text=running?"補充指示":settings.Smart && !direct?"查看建議":resume?(viewState.Crew.Status=="尚未開始"?"預覽並開始":"繼續工作"):direct?(intent.Blank?"建立空白文件":"儲存文件"):UsesRoles(viewState)?"預覽團隊…":switchPending?"確認交接…":intent!=null?(paid?"付費建立":"建立文件"):paid?"付費送出":revision?"送出修訂":"開始";
        }
        private void RefreshWork(bool force)
        {
            if(openingHistory)return;
            var p=Current;
            if(projectId!=null && p==null){Choose(null);return;}
            if(p!=null && (p.Closed || p.HiddenFromList || p.Job!=job)){Choose(null);return;}
            bool busy=p!=null && hub.Busy(p.Id);clock.Interval=busy?160:550;
            string stamp=job+"/"+hub.Cards.VersionFor(job)+"/"+busy+"/"+(p==null?"":p.Draft)+"/"+historyLimit;
            if(!force && stamp==lastView)return;bool switched=lastView==null;lastView=stamp;
            var record=ViewRecord(p);
            var turns=record==null?new List<CardTurn>():record.Turns;
            if(activeView==WorkspaceView.Conversation && historyStamp!=stamp)
            {
                var eligible=record==null?turns:turns.Where(t=>record.Journal.Visible(t)).ToList();
                pendingDocument=WorkspaceDocumentIntent.Pending(eligible);
                priorContent=eligible.LastOrDefault(t=>t.State=="已完成" && !string.IsNullOrWhiteSpace(t.Reply) &&
                    (t.Note??"").IndexOf("等待補充內容",StringComparison.Ordinal)<0 && !WorkspaceDocumentIntent.RefusesFile(t.Reply));
                var recent=turns.Skip(Math.Max(0,turns.Count-historyLimit)).ToList();
                var saved=recent.Any(t=>t.Revision!=null)?new HashSet<string>(TaskCardDrafts.Versions(p,hub.Store).Select(f=>Path.GetFileName(f).Substring(5,32))):new HashSet<string>();
                bool paged=turns.Count>recent.Count;
                history.FullHistory=paged || turns.Any(t=>t.ReplyHash!=null)?(Func<IList<CardTurn>>)(()=>hub.Cards.Read(p).Turns):null;
                older.Visible=paged;chatRows.RowStyles[0].Height=paged?Math.Max(Ui.Body.Height,TextRenderer.MeasureText(older.Text,older.Font).Height)+14:0;
                history.SetFiles(p==null?new RelayExport[0]:hub.Documents.List(p).ToArray());
                history.Bind(recent,turns.Count==0?"寫下目標，讓模型一起討論或製作成果。":"",busy,saved,null,switched,showEarlier,preparedReplies);preparedReplies=null;
                showEarlier=false;historyStamp=stamp;
            }
            bool empty=turns.Count==0;history.Visible=!empty;welcome.Visible=empty;if(empty){if(arrangeWelcome==null)BuildWelcome();arrangeWelcome();welcome.BringToFront();}else chatRows.BringToFront();
            if(activeView==WorkspaceView.Files)documents.RefreshFiles(null);
            var seats=(settings.Single?new[]{settings.Solo}:settings.Seats).Select(s=>Resolved(s,p)).ToArray();
            var chair=settings.Single || settings.Summary==null?seats[0]:Resolved(settings.Summary,p);
            string previous=p==null?null:RelayController.PriorRecipients(record,p);
            switchPending=previous!=null && previous!=RelayController.Recipients(seats,chair,settings.Single);
            int calls=settings.Single?1:seats.Length*settings.Rounds+1;
            int paidCount=settings.Single?(seats[0].Rate==null?0:1):seats.Count(s=>s.Rate!=null)*settings.Rounds+(chair.Rate==null?0:1);
            paid=paidCount>0;
            string usage=(settings.Single?seats[0].Label:settings.Rounds+" 輪 · 最多 "+calls+" 次呼叫")+(paid?"  ·  DeepSeek 付費 "+(settings.ContinueLong?"最多 "+(paidCount*3):paidCount.ToString())+" 次 · 預算提醒額 "+(p==null?"5.00 CNY":p.Budget.ToString("0.00")+" "+p.Currency):"  ·  CLI 帳戶額度");
            var last=turns.LastOrDefault();
            status.Text=busy && last!=null?last.Target+" 正在"+(last.Phase=="回覆"?"回覆":last.Phase):quoteId!=null?"已引用回覆":paid?"本輪使用付費 API":"";
            if(settings.Smart && !busy){status.Text="智慧推薦  ·  先檢查分工與授權，再決定是否開始。";}
            else if(!busy && UsesRoles(record)){
                var team=record.Crew;status.Text=team.Status+"  ·  "+(team.Status=="已完成"?team.Detail:team.Phase());
                usage=string.Join("、",team.Members.Select(m=>m.ToString()));
            }
            status.AccessibleDescription=usage;
            if(p!=null && !string.IsNullOrEmpty(p.QuotaNotice)){status.Text=p.QuotaNotice+(status.Text.Length==0?"":"  ·  "+status.Text);status.AccessibleDescription=status.Text;}
            folderLink.SetFolder(p==null?Path.Combine(hub.Store.Home,"work-files"):p.OutputFolder??p.WorkFolder??Path.Combine(hub.Store.Home,"work-files",p.Job),
                p==null || p.OutputFolder==null && p.WorkFolder==null);
            files.Text=p!=null && share?"＋ "+p.Files.Length:"＋";
            if(activeView==WorkspaceView.Drafts)BindVersions();
            UpdateButtons();
        }
        private void BindVersions()
        {
            var p=Current;var record=ViewRecord(p);
            string stamp=job+"/"+hub.Cards.VersionFor(job);
            if(resultStamp==stamp)return;resultStamp=stamp;
            var turns=record==null?new List<CardTurn>():record.Turns;
            var selected=versions.SelectedIndex==0?null:SelectedVersion;updatingVersions=true;versions.BeginUpdate();
            try
            {
                versions.Items.Clear();
                foreach(var t in turns.Where(t=>t.Artifact && t.State=="已完成").Reverse())versions.Items.Add(new VersionItem{Turn=t});
                var match=versions.Items.Cast<VersionItem>().FirstOrDefault(item=>selected!=null && item.Turn.Id==selected.Id);
                if(versions.Items.Count>0)versions.SelectedIndex=match==null?0:versions.Items.IndexOf(match);
            }
            finally{versions.EndUpdate();updatingVersions=false;}
            ShowVersion();
        }
        private sealed class VersionItem
        {
            internal CardTurn Turn;
            public override string ToString(){return new DateTime(Turn.Time,DateTimeKind.Utc).ToLocalTime().ToString("MM/dd HH:mm")+" · "+Turn.Target+" · "+Turn.Phase;}
        }
        private CardTurn SelectedVersion{get{var item=versions.SelectedItem as VersionItem;return item==null?null:item.Turn;}}
        private void ShowVersion()
        {
            if(activeView!=WorkspaceView.Drafts || compare==null)return;
            var t=SelectedVersion;compare.Enabled=t!=null && t.Revision!=null;export.Enabled=t!=null;
            string key=t==null?null:t.Id+"/"+t.ReplyHash;
            string source=t==null?"選「一起做出成果」後，每一輪的最終成稿會保存在這裡。":t.ReplyHash==null?t.Reply:key==versionKey?versionSource:hub.Cards.FullReply(Current,t);
            versionKey=key;
            if(versionPage==null || versionSource!=source || outputDark!=Ui.Dark)
            {
                if(versionPage==null || versionSource!=source)versionPage=ReplyDocument.Parse(source);
                versionSource=source;outputDark=Ui.Dark;versionPage.Show(output,0,versionPage.Text);
            }
        }
        private void Inspect(string revision)
        {
            var p=Current;if(p==null)return;
            TaskCardView.BrowseVersions(this,hub,p,revision,()=>{
                if(!hub.BeginReview(p.Id))throw new RelayRefused("請等目前工作結束再套用。");
                try{RelayWorkbench.InspectDraft(this,hub,p);}finally{hub.EndReview(p.Id);}
            });
        }
        private void Export()
        {
            var t=SelectedVersion;var p=Current;if(t==null || p==null)return;
            string target=WorkspaceFileUi.Destination(this,p,WorkspaceDocuments.Suggested(t.Message,p.Name));
            if(target!=null){hub.Documents.Create(p,target,hub.Cards.FullReply(p,t),t.Id);Navigate(WorkspaceView.Files);documents.RefreshFiles(target);}
        }
        protected override void Dispose(bool disposing){if(disposing){if(versions.Parent==null)versions.Dispose();if(output.Parent==null)output.Dispose();if(pendingPreview!=null)pendingPreview.TrySetResult(false);clock.Dispose();projectMenu.Dispose();}base.Dispose(disposing);}
    }
}
