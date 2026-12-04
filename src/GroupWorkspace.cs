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
        private readonly ComboBox projects=Pick("GroupProjects","工作"),provider=Pick("SoloProvider","單模型工具"),purpose=Pick("GroupPurpose","本輪用途"),versions=Pick("GroupVersions","成果版本");
        private readonly Label status=Ui.Label("",Ui.Small,Ui.Muted);
        private readonly TextBox input=new TextBox{Name="GroupInput",AccessibleName="這次想完成什麼",Multiline=true,MaxLength=6000,Dock=DockStyle.Fill,BorderStyle=BorderStyle.None};
        private readonly RichTextBox output=new RichTextBox{Name="GroupOutput",ReadOnly=true,DetectUrls=false,Dock=DockStyle.Fill,BorderStyle=BorderStyle.None};
        private readonly CardConversation history;
        private readonly Button older;
        private readonly WorkspaceSidebar sidebar;
        private const int RecentTurns=8;
        private int historyLimit=RecentTurns;
        private bool showEarlier,updatingVersions;
        private long loadedVersion=-1;
        private TaskCardRecord viewState;
        private WorkspaceDocumentIntent pendingDocument;
        private string historyStamp,versionKey;
        private CardTurn priorContent;
        private readonly Button send,files,configure,export,compare,dropQuote,preview,create;
        private readonly WorkspaceDocumentList documents;
        private readonly ContextMenuStrip projectMenu=new ContextMenuStrip();
        private readonly SegmentedBar mode=new SegmentedBar("GroupMode","單模型","多模型"),pages=new SegmentedBar("GroupPages","對話","成果","文件","指揮室","交接");
        private Action arrangeWelcome;
        private readonly Panel welcome=new Panel{Dock=DockStyle.Fill,BackColor=Ui.Card};
        private readonly Label participants=Ui.Label("",Ui.Small,Ui.Muted);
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
            var grid=QuotaToolUi.Layout(this,"工作台",new Size(940,704),62,56,-1,29,112);
            grid.Padding=new Padding(25,15,25,19);
            MinimumSize=new Size(450,415);FormBorderStyle=FormBorderStyle.Sizable;
            var head=Row(168,-1,100,98);
            var title=Ui.Label("工作台",Ui.Heading,Ui.Ink);head.Controls.Add(title,0,0);
            head.Controls.Add(projects,1,0);create=ActionButton("GroupNew","新增工作",false,()=>Choose(null));head.Controls.Add(create,2,0);
            var manageWork=DiscussionSetupDialog.DiscussionButton("管理工作","GroupManage",false);manageWork.Click+=(s,e)=>MenuFor(manageWork);head.Controls.Add(manageWork,3,0);
            foreach(var b in new[]{create,manageWork}){b.Dock=DockStyle.None;b.Anchor=AnchorStyles.Left|AnchorStyles.Right;((SoftButton)b).Pill=false;}
            grid.Controls.Add(head,0,0);
            var tools=new CommandStrip{Name="WorkspaceTools"};
            tools.Add(pages,225);
            var section=Pick("WorkspaceSection","工作台分頁");section.Items.AddRange(new object[]{"對話","成果","文件","指揮室","交接"});section.SelectedIndex=0;
            tools.Add(section,90);section.Visible=false;
            section.SelectedIndexChanged+=(s,e)=>pages.SelectedIndex=section.SelectedIndex;
            tools.Add(mode,134);mode.SelectedIndex=1;
            provider.Items.AddRange(TaskRoutes.ServicesList.Cast<object>().ToArray());provider.SelectedIndex=0;provider.Visible=false;
            tools.Add(provider,112,true);tools.Add(participants,112,true);
            configure=ActionButton("GroupConfigure","參與模型",false,Configure);tools.Add(configure);
            grid.Controls.Add(tools,0,1);
            var canvas=new Surface{Name="WorkspaceCanvas",CornerRadius=24,Padding=new Padding(9)};
            var bodyGrid=Row(-1,0);bodyGrid.Margin=Padding.Empty;grid.Controls.Add(bodyGrid,0,2);bodyGrid.Controls.Add(canvas,0,0);
            sidebar=new WorkspaceSidebar(()=>Guard(()=>WorkspaceDocuments.OpenFolder(hub.Documents.WorkFolder(EnsureProject(),true))),()=>Guard(ChooseDocumentFolder),file=>Guard(()=>WorkspaceFileUi.ReadFile(this,hub,Current,file)));
            var rail=new Surface{Padding=new Padding(6),CornerRadius=17,Margin=new Padding(12,0,0,0)};rail.Controls.Add(sidebar);bodyGrid.Controls.Add(rail,1,0);rail.Visible=false;
            var chat=new Panel{Dock=DockStyle.Fill,BackColor=Ui.Card};
            chatRows=Ui.Table(1,2);Ui.Col(chatRows,-1);Ui.Row(chatRows,0);Ui.Row(chatRows,-1);chatRows.Margin=Padding.Empty;chat.Controls.Add(chatRows);
            viewHost=new Panel{Name="WorkViewHost",Dock=DockStyle.Fill,BackColor=Ui.Card,Visible=false};canvas.Controls.Add(viewHost);
            var results=Ui.Table(1,2);Ui.Col(results,-1);Ui.Row(results,50);Ui.Row(results,-1);results.Padding=new Padding(10);
            documents=new WorkspaceDocumentList(hub,()=>Current,ChooseDocumentFolder,EditLocalFile,NewBlankFile);documents.Visible=false;
            canvas.Controls.Add(documents);canvas.Controls.Add(results);canvas.Controls.Add(chat);
            Action<string> follow=handoff==null?null:(Action<string>)(turn=>Guard(()=>handoff(projectId,turn)));
            history=new CardConversation(id=>Guard(()=>Inspect(id)),follow,null,Explain,id=>Guard(()=>{WorkspaceFileUi.ReadReply(this,hub,Current,id);documents.RefreshFiles(null);}));history.OnPaper();chatRows.Controls.Add(history,0,1);
            history.FixTurn=id=>Guard(()=>FixTurn(id));
            history.PendingChargeAction=id=>ChargeReview.For(hub,Current,id);
            if(crewStep!=null)history.PendingCrewAction=turnId=>{
                var p=Current;if(p==null)return null;var record=hub.Cards.Read(p,false);
                var item=record.Turns.FirstOrDefault(t=>t.Id==turnId);
                if(item==null || record.Crew==null || record.Crew.InFlight==null || record.Crew.InFlight!=item.Discussion)return null;
                return ()=>crewStep(p.Id,item.Discussion);
            };
            older=ActionButton("EarlierTurns","載入較早的對話",false,()=>Guard(()=>{historyLimit+=RecentTurns;showEarlier=true;RefreshWork(true);}));
            older.Dock=DockStyle.Fill;older.Margin=Padding.Empty;older.Visible=false;chatRows.Controls.Add(older,0,0);
            BuildWelcome();chat.Controls.Add(welcome);
            var actions=Row(-1,105,110);actions.Controls.Add(versions,0,0);
            compare=ActionButton("GroupCompare","查看差異",false,()=>Guard(()=>Inspect(SelectedVersion==null?null:SelectedVersion.Revision)));actions.Controls.Add(compare,1,0);
            export=ActionButton("GroupExport","存成文件…",false,()=>Guard(Export));actions.Controls.Add(export,2,0);results.Controls.Add(actions,0,0);
            var paper=new Panel{Dock=DockStyle.Fill,BackColor=Ui.Card,Padding=new Padding(12)};output.BackColor=Ui.Card;output.ForeColor=Ui.Ink;output.Font=Ui.Body;paper.Controls.Add(output);results.Controls.Add(paper,0,1);
            versions.SelectedIndexChanged+=(s,e)=>{if(!updatingVersions)ShowVersion();};results.Visible=false;
            pages.Changed+=()=>{
                int page=pages.SelectedIndex;section.SelectedIndex=page;bool editing=page<=1;
                if(pendingPreview!=null)pendingPreview.TrySetResult(false);
                results.Visible=page==1;chat.Visible=page==0;documents.Visible=page==2;
                viewHost.Visible=page>=3;mode.Visible=configure.Visible=editing;
                provider.Visible=editing && settings.Single;participants.Visible=editing && !settings.Single;
                if(page>=3){viewHost.BringToFront();Guard(()=>OpenView(page));}
                else if(page==2){documents.RefreshFiles(null);documents.BringToFront();}
                else if(page==1){results.BringToFront();ShowVersion();}else chat.BringToFront();
            };
            status.Name="GroupStatus";grid.Controls.Add(status,0,3);
            var well=new Surface{Name="GlassComposer",Frosted=true,CornerRadius=21,Padding=new Padding(14,9,14,7)};
            var composer=Ui.Table(1,2);Ui.Col(composer,-1);Ui.Row(composer,-1);Ui.Row(composer,42);
            input.Font=Ui.Body;input.ForeColor=Ui.Ink;input.BackColor=Ui.Card;input.Margin=new Padding(3,3,3,6);
            composer.Controls.Add(input,0,0);well.Controls.Add(composer);grid.Controls.Add(well,0,4);
            var footer=new CommandStrip{Name="WorkspaceCommands"};
            purpose.Items.AddRange(new object[]{"討論問題","一起做出成果","建立本機文件"});purpose.SelectedIndex=0;footer.Add(purpose);
            files=ActionButton("GroupFiles","工作檔案",false,()=>Guard(ChooseFiles));footer.Add(files);
            preview=ActionButton("GroupPreview","看原文",false,()=>Submit(true));footer.Add(preview);
            dropQuote=ActionButton("GroupDropQuote","移除引用",false,()=>{quote=quoteId=null;RefreshWork(true);});dropQuote.Visible=false;footer.Add(dropQuote);
            send=ActionButton("GroupStart","送出",true,Start);footer.Add(send,68,false,true);composer.Controls.Add(footer,0,1);
            projects.SelectedIndexChanged+=(s,e)=>{if(!binding)Guard(()=>Choose((projects.SelectedItem as RelayProject)));};
            input.KeyDown+=(s,e)=>{if(e.Control && e.KeyCode==Keys.Enter && send.Enabled && !preparing && (Current==null || !hub.Busy(projectId))){e.SuppressKeyPress=true;Start();}};
            input.TextChanged+=(s,e)=>UpdateButtons();
            purpose.SelectedIndexChanged+=(s,e)=>{if(!binding){settings.Produce=purpose.SelectedIndex>0;settings.LocalDocument=purpose.SelectedIndex==2;UpdateButtons();}};
            provider.SelectedIndexChanged+=(s,e)=>{
                if(binding || !settings.Single || !TaskRoutes.ServicesList.Contains(provider.Text))return;
                var next=new DiscussionSeat{Service=provider.Text};var p=Current;
                if(p!=null){var record=hub.Cards.Read(p,false);record.ModelChoices.TryGetValue(next.Service,out next.Model);record.EffortChoices.TryGetValue(next.Service,out next.Effort);}
                settings.Solo=next;RefreshWork(true);
            };
            mode.Changed+=()=>{if(!binding){settings.Single=mode.SelectedIndex==0;SetMode();RefreshWork(true);}};
            bool fitting=false;
            Action fit=()=>{
                if(!IsHandleCreated || grid.Width<1 || fitting)return;
                fitting=true;grid.SuspendLayout();
                try{
                    using(var graphics=CreateGraphics()){
                        float scale=graphics.DpiX/96f;Func<int,int> px=n=>(int)Math.Ceiling(n*scale);
                        bool narrow=grid.Width<px(720),documentPage=pages.SelectedIndex>=2;
                        history.SetScale(scale);grid.Padding=new Padding(px(narrow?12:25),px(narrow?6:15),px(narrow?12:25),px(narrow?8:19));
                        int available=Math.Max(1,grid.ClientSize.Width-grid.Padding.Horizontal);
                        int navWidth=8+pages.Controls.Count*pages.Controls.Cast<Control>().Max(tab=>CommandStrip.TextWidth(graphics,tab.Text,tab.Font)+px(18));
                        bool compactNav=available<navWidth;section.Visible=compactNav;pages.Visible=!compactNav;
                        int headerW=Math.Max(CommandStrip.TextWidth(graphics,manageWork.Text,manageWork.Font),CommandStrip.TextWidth(graphics,create.Text,create.Font))+px(28);
                        head.ColumnStyles[0].Width=narrow?0:Math.Max(px(150),title.PreferredWidth+px(18));title.Visible=!narrow;
                        head.ColumnStyles[2].Width=head.ColumnStyles[3].Width=headerW;
                        int line=Math.Max(px(35),Math.Max(projects.PreferredHeight,TextRenderer.MeasureText(graphics,"額Ag",manageWork.Font).Height)+px(10));
                        create.Height=manageWork.Height=line;grid.RowStyles[0].Height=line+px(narrow?6:12);
                        grid.RowStyles[1].Height=tools.RequiredHeight(available)+px(8);
                        status.Visible=well.Visible=!documentPage;grid.RowStyles[3].Height=documentPage?0:Math.Max(px(28),status.Font.Height+px(8));
                        if(!documentPage){
                            int commands=footer.RequiredHeight(Math.Max(1,available-well.Padding.Horizontal));
                            composer.RowStyles[1].Height=commands;
                            grid.RowStyles[4].Height=commands+well.Padding.Vertical+Math.Max(px(49),input.Font.Height*2+px(9));
                        }else grid.RowStyles[4].Height=0;
                        bool wide=grid.Width>=px(1110) && !documentPage;
                        if(rail.Visible!=wide || (wide && bodyGrid.ColumnStyles[1].Width!=px(230))){
                            rail.Visible=wide;bodyGrid.ColumnStyles[1].Width=wide?px(230):0;if(wide)sidebar.Bind(Current,hub.Documents);
                        }
                    }
                }finally{grid.ResumeLayout(true);fitting=false;}
            };
            tools.MetricsChanged+=fit;footer.MetricsChanged+=fit;pages.Changed+=fit;grid.SizeChanged+=(s,e)=>fit();VisibleChanged+=(s,e)=>fit();
            clock.Tick+=(s,e)=>Guard(()=>{
                if(pages.SelectedIndex>=3){
                    bool idle=!preparing && (crewPage==null || !crewPage.InSession) && (Current==null || !hub.Busy(projectId));
                    projects.Enabled=create.Enabled=idle;clock.Interval=550;return;
                }
                RefreshWork(false);if(pages.SelectedIndex==0)history.ShowLive(hub.LiveReply(projectId));
            });
            VisibleChanged+=(s,e)=>clock.Enabled=Visible;FormClosing+=(s,e)=>{
                if(pendingPreview!=null)pendingPreview.TrySetResult(false);
                if(!hub.Store.ResetPending)Guard(SaveInput);
                if(e.CloseReason==CloseReason.UserClosing && crewPage!=null && crewPage.InSession){e.Cancel=true;Hide();}
            };
            Load+=(s,e)=>Guard(()=>{var list=hub.Store.Listed();
                var last=list.FirstOrDefault(p=>p.Id==hub.Store.Index.LastGroupProject)??list.FirstOrDefault(p=>p.Id==hub.Store.Index.LastCrewProject);
                Choose(last);fit();});
        }
        internal void RefreshAppearance(bool themeChanged)
        {
            if(themeChanged)
            {
                var pairs=new[]{new[]{0xF5F5F7,0x151619},new[]{0xFFFFFF,0x222327},new[]{0xF1F2F5,0x2D2F34},
                    new[]{0x202127,0xF5F5F7},new[]{0x595D68,0xBBC0CC},new[]{0x125BC6,0xB5D4FF},new[]{0xE4EEFF,0x263A58}};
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
            var note=Ui.Label("在下方寫下目標，開始這項工作。",Ui.Body,Ui.Muted);note.Dock=DockStyle.None;note.TextAlign=ContentAlignment.MiddleCenter;
            welcome.Controls.Add(title);welcome.Controls.Add(note);
            var marks=TaskRoutes.ServicesList.Select(service=>new PictureBox{Image=QuotaRing.Mark(service),SizeMode=PictureBoxSizeMode.Zoom,AccessibleName=service}).ToArray();
            welcome.Controls.AddRange(marks);
            arrangeWelcome=()=>{
                var active=settings.Single?new[]{settings.Solo}:settings.Seats;
                var names=active.Where(s=>s!=null).Select(s=>s.Service).Distinct().ToArray();
                foreach(var mark in marks)mark.Visible=names.Contains(mark.AccessibleName);
                var selected=marks.Where(mark=>names.Contains(mark.AccessibleName)).ToArray();
                int side=Math.Max(25,Math.Min(44,welcome.Height/5)),gap=12;
                int h=title.Font.Height+11,n=note.Font.Height+7,y=Math.Max(3,(welcome.Height-side-h-n-18)/2);
                for(int i=0;i<selected.Length;i++)selected[i].SetBounds((welcome.Width-(side+gap)*selected.Length+gap)/2+i*(side+gap),y,side,side);
                title.SetBounds(0,y+side+12,welcome.Width,h);note.SetBounds(0,title.Bottom+3,welcome.Width,n);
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
                mode.SelectedIndex=settings.Single?0:1;
                provider.Visible=pages.SelectedIndex<=1 && settings.Single;participants.Visible=pages.SelectedIndex<=1 && !settings.Single;provider.SelectedItem=settings.Solo.Service;
                configure.Text=settings.Single?"型號與推理":"參與模型";purpose.Items[0]=settings.Single?"問答":"討論問題";
                purpose.Items[1]=settings.Single?"撰寫成果":"一起做出成果";purpose.SelectedIndex=settings.LocalDocument?2:settings.Produce?1:0;
            }
            finally{binding=false;}
        }
        private void Guard(Action action){try{action();}catch(Exception ex){if(!IsDisposed)status.Text=RelayFiles.Scrub(ex.Message);}}
        private void Choose(RelayProject selected)
        {
            if(preparing || (crewPage!=null && crewPage.InSession && (selected==null || selected.Id!=projectId))){LoadProjects();return;}
            int priorPage=pages.SelectedIndex;
            SaveInput();
            projectId=selected==null?null:selected.Id;job=selected==null?null:selected.Job;quote=quoteId=null;share=false;lastView=null;
            loadedVersion=-1;viewState=null;historyLimit=RecentTurns;showEarlier=false;historyStamp=null;pendingDocument=null;priorContent=null;
            var state=ViewRecord(selected);
            if(state!=null && state.GroupQuoteTurn!=null)
            {
                var quoted=state.Turns.FirstOrDefault(t=>t.Id==state.GroupQuoteTurn && !string.IsNullOrWhiteSpace(t.Reply));
                if(quoted!=null){quoteId=quoted.Id;quote=RelayJson.Short(quoted.Reply,4000);}
            }
            settings=state==null || state.Group==null?Defaults():state.Group;storedSettings=RelayJson.Encode(settings);SetMode();
            string pending;input.Text=drafts.TryGetValue(job??"",out pending)?pending:state==null?"":state.GroupInput??"";
            LoadProjects();Remember();RefreshWork(true);
            if(priorPage>=3){OpenView(priorPage);}else{pages.SelectedIndex=0;input.Focus();}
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
        private void MenuFor(Control anchor)
        {
            var p=Current;while(projectMenu.Items.Count>0){var item=projectMenu.Items[0];projectMenu.Items.RemoveAt(0);item.Dispose();}Ui.StyleMenu(projectMenu);
            projectMenu.Items.Add("交給其他模型…",null,(s,e)=>ShowHandoff());
            projectMenu.Items.Add("編輯既有本機文件…",null,(s,e)=>Guard(()=>{using(var pick=new OpenFileDialog{Filter="工作文件 (*.docx;*.md;*.txt)|*.docx;*.md;*.txt",InitialDirectory=WorkspaceFileUi.Folder(Current)})if(pick.ShowDialog(this)==DialogResult.OK)EditLocalFile(pick.FileName);}));
            projectMenu.Items.Add("選擇本機工作資料夾…",null,(s,e)=>Guard(ChooseDocumentFolder));
            projectMenu.Items.Add("開啟本機工作資料夾",null,(s,e)=>Guard(()=>WorkspaceDocuments.OpenFolder(hub.Documents.WorkFolder(EnsureProject(),true))));
            var chatOnly=(ToolStripMenuItem)projectMenu.Items.Add("僅文字討論",null,(s,e)=>Guard(()=>{settings.ChatOnly=!settings.ChatOnly;SaveInput();RefreshWork(true);}));
            chatOnly.Checked=settings.ChatOnly;
            if(p!=null)
            {
                var review=(ToolStripMenuItem)projectMenu.Items.Add("自動審核操作",null,(s,e)=>Guard(()=>{hub.SetAutoReview(p,!p.AutoReview);RefreshWork(true);}));
                review.Name="AutoReviewWork";review.Checked=p.AutoReview;review.Enabled=!hub.Busy(p.Id);review.ToolTipText="核對工作文件與草稿，通過後套用選定的修訂。";
                projectMenu.Items.Add("查看工作詳情",null,(s,e)=>Guard(()=>ProjectDetails(p)));
                projectMenu.Items.Add("開啟工作資料夾",null,(s,e)=>Guard(()=>WorkspaceDocuments.OpenFolder(p.OutputFolder??p.Root)));
                projectMenu.Items.Add(new ToolStripSeparator());
                projectMenu.Items.Add("重新命名工作…",null,(s,e)=>Guard(()=>RenameWork(p))).Enabled=!hub.Busy(p.Id);
                projectMenu.Items.Add("刪除工作…",null,(s,e)=>Guard(()=>DeleteWork(p))).Enabled=!hub.Busy(p.Id);
            }
            anchor.ContextMenuStrip=projectMenu;projectMenu.Show(anchor,new Point(0,anchor.Height));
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
                settings.LocalDocument=false;settings.Produce=true;share=true;SetMode();pages.SelectedIndex=0;
                if(input.TextLength==0)input.Text="請修改「"+Path.GetFileName(file)+"」："+Environment.NewLine;
                RefreshWork(true);input.Select(input.TextLength,0);input.Focus();
            }
            finally{hub.EndReview(p.Id);}
        }
        private void ProjectDetails(RelayProject p)
        {
            var saved=hub.Documents.List(p);var record=ViewRecord(p);
            string body="工作目標\n"+(string.IsNullOrWhiteSpace(p.Goal)?p.Name:p.Goal)+"\n\n工作目錄\n"+p.Root+
                "\n\n文件儲存位置\n"+(p.OutputFolder??"尚未選擇")+"\n\n工作紀錄位置\n"+hub.Store.JobDir(p.Job)+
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
                settings.Seats=dialog.Seats;settings.Summary=dialog.Summary;settings.Rounds=dialog.Rounds;settings.Produce=purpose.SelectedIndex>0;
                lock(hub.Store.Gate){var state=hub.Cards.Read(p);state.Group=settings;hub.Cards.Save(state);}
                RefreshWork(true);return true;
            }
        }
        private void Configure(){Guard(()=>{
            var p=EnsureProject();
            if(!settings.Single){EditTeam(p);return;}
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
        private void Start(){Submit(false);}
        private async void Submit(bool inspectOnly)
        {
            var p=Current;
            if(p!=null && hub.Discussing(p.Id)){if(!inspectOnly)hub.StopDiscussion(p.Id,p.Job);return;}
            if(preparing || string.IsNullOrWhiteSpace(input.Text))return;
            string message=input.Text.Trim();preparing=true;UpdateButtons();
            try
            {
                if(RelayFiles.HasCredential(message))throw new RelayRefused("指示含疑似憑證，請先移除。");
                p=EnsureProject();
                if(p.GroupWorkspace && p.Name=="多模型工作" && !ViewRecord(p).Turns.Any())
                {p.Name=RelayJson.Short(message.Split('\n')[0].Trim(),48);hub.Store.Put(p);LoadProjects();}
                var config=settings;bool attach=share;string cite=quote,target=null;
                var intent=DocumentIntent(message);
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
                pages.SelectedIndex=0;preparing=false;RefreshWork(true);await run;
                if(!IsDisposed && job==p.Job)RefreshWork(true);
                if(!IsDisposed && job==p.Job)
                {
                    var final=ViewRecord(p).Turns.LastOrDefault(t=>t.Discussion==plan.Id);
                    var file=final==null?null:hub.Documents.List(p).FirstOrDefault(f=>f.Turn==final.Id && (target==null || string.Equals(f.Path,target,StringComparison.OrdinalIgnoreCase)));
                    if(file!=null){pages.SelectedIndex=2;documents.RefreshFiles(file.Path);}
                }
            }
            catch(OperationCanceledException){if(!IsDisposed)status.Text="已停止本輪工作。";}
            catch(Exception ex){if(!IsDisposed)status.Text=RelayFiles.Scrub(ex.Message);}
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
            RefreshWork(true);pages.SelectedIndex=2;documents.RefreshFiles(target);
            if(warning!=null)MessageBox.Show(this,warning,"已建立文件");
        }
        private DiscussionSeat Resolved(DiscussionSeat choice,RelayProject p)
        {
            if(choice.Service!=Services.DeepSeek)return choice;
            return new DiscussionSeat{Service=choice.Service,Model=choice.Model,Effort=choice.Effort,Rate=CardModels.Rate(p??new RelayProject(),choice.Service,choice.Model)};
        }
        private bool switchPending,paid;
        private void UpdateButtons()
        {
            if(send==null)return;
            var p=Current;bool busy=p!=null && hub.Busy(p.Id),running=busy && hub.Discussing(p.Id);
            configure.Enabled=files.Enabled=purpose.Enabled=projects.Enabled=mode.Enabled=provider.Enabled=!preparing && !busy;
            documents.CanCreate=!preparing && !busy;
            if(crewPage!=null && crewPage.InSession)projects.Enabled=false;
            create.Enabled=projects.Enabled;
            dropQuote.Visible=quoteId!=null;dropQuote.Enabled=!preparing && !busy;
            preview.Enabled=!preparing && !busy && !string.IsNullOrWhiteSpace(input.Text);
            bool revision=share && settings.Produce && !settings.LocalDocument && p!=null && p.Files.Length>0;
            var intent=DocumentIntent(input.Text);bool direct=IsLocal(intent);
            send.Enabled=running || preview.Enabled;preview.Enabled=preview.Enabled && !direct;
            send.Text=running?"停止本輪":direct?(intent.Blank?"建立空白文件":"儲存文件"):switchPending?"確認交接…":intent!=null?(paid?"付費建立":"建立文件"):paid?"付費送出":revision?"送出修訂":"送出";
        }
        private void RefreshWork(bool force)
        {
            var p=Current;
            if(projectId!=null && p==null){Choose(null);return;}
            if(p!=null && (p.Closed || p.HiddenFromList || p.Job!=job)){Choose(null);return;}
            bool busy=p!=null && hub.Busy(p.Id);clock.Interval=busy?160:550;
            string stamp=job+"/"+hub.Cards.VersionFor(job)+"/"+busy+"/"+(p==null?"":p.Draft)+"/"+historyLimit;
            if(!force && stamp==lastView)return;bool switched=lastView==null;lastView=stamp;
            var record=ViewRecord(p);
            var turns=record==null?new List<CardTurn>():record.Turns;
            if(historyStamp!=stamp)
            {
                pendingDocument=WorkspaceDocumentIntent.Pending(turns);
                priorContent=turns.LastOrDefault(t=>t.State=="已完成" && !string.IsNullOrWhiteSpace(t.Reply) &&
                    (t.Note??"").IndexOf("等待補充內容",StringComparison.Ordinal)<0 && !WorkspaceDocumentIntent.RefusesFile(t.Reply));
                var recent=turns.Skip(Math.Max(0,turns.Count-historyLimit)).ToList();
                var saved=recent.Any(t=>t.Revision!=null)?new HashSet<string>(TaskCardDrafts.Versions(p,hub.Store).Select(f=>Path.GetFileName(f).Substring(5,32))):new HashSet<string>();
                bool paged=turns.Count>recent.Count;
                history.FullHistory=paged || turns.Any(t=>t.ReplyHash!=null)?(Func<IList<CardTurn>>)(()=>hub.Cards.Read(p).Turns):null;
                older.Visible=paged;chatRows.RowStyles[0].Height=paged?Math.Max(Ui.Body.Height,TextRenderer.MeasureText(older.Text,older.Font).Height)+14:0;
                history.Bind(recent,turns.Count==0?"寫下目標，讓模型一起討論或製作成果。":"",busy,saved,null,switched,showEarlier);
                showEarlier=false;historyStamp=stamp;
            }
            bool empty=turns.Count==0;history.Visible=!empty;welcome.Visible=empty;if(empty){arrangeWelcome();welcome.BringToFront();}else chatRows.BringToFront();
            if(sidebar.Visible)sidebar.Bind(p,hub.Documents);
            if(pages.SelectedIndex==2)documents.RefreshFiles(null);
            var seats=(settings.Single?new[]{settings.Solo}:settings.Seats).Select(s=>Resolved(s,p)).ToArray();
            var chair=settings.Single || settings.Summary==null?seats[0]:Resolved(settings.Summary,p);
            string previous=p==null?null:RelayController.PriorRecipients(record,p);
            switchPending=previous!=null && previous!=RelayController.Recipients(seats,chair,settings.Single);
            int calls=settings.Single?1:seats.Length*settings.Rounds+1;
            int paidCount=settings.Single?(seats[0].Rate==null?0:1):seats.Count(s=>s.Rate!=null)*settings.Rounds+(chair.Rate==null?0:1);
            paid=paidCount>0;
            participants.Text=string.Join("  ·  ",settings.Seats.Select(s=>s.Service));
            string usage=(settings.Single?seats[0].Label:settings.Rounds+" 輪 · 最多 "+calls+" 次呼叫")+(paid?"  ·  DeepSeek 付費 "+paidCount+" 次 · 預算提醒額 "+(p==null?"5.00 CNY":p.Budget.ToString("0.00")+" "+p.Currency):"  ·  CLI 帳戶額度");
            var last=turns.LastOrDefault();
            status.Text=busy && last!=null?last.Target+"  ·  "+last.Phase+"  ·  "+last.State:
                usage+(share && p!=null?"  ·  "+p.Files.Length+" 個檔案":"")+(quoteId!=null?"  ·  已引用回覆":"");
            if(!busy){string folder=p==null?null:p.WorkFolder??hub.Documents.WorkFolder(p,false);status.Text=(settings.ChatOnly?"文字討論":p!=null && p.WorkFolder!=null?"本機工作 · "+Path.GetFileName(folder):"本機工作 · 專用資料夾")+"  ·  "+status.Text;
                status.AccessibleDescription=status.Text+(folder==null?"":" · "+folder);}else status.AccessibleDescription=status.Text;
            if(p!=null && !string.IsNullOrEmpty(p.QuotaNotice)){status.Text=p.QuotaNotice+"  ·  "+status.Text;status.AccessibleDescription=status.Text;}
            files.Text=p!=null && share?"檔案 ("+p.Files.Length+")":"工作檔案";
            var selected=versions.SelectedIndex==0?null:SelectedVersion;updatingVersions=true;versions.BeginUpdate();
            try
            {
                versions.Items.Clear();
                foreach(var t in turns.Where(t=>t.Artifact && t.State=="已完成").Reverse())versions.Items.Add(new VersionItem{Turn=t});
                var match=versions.Items.Cast<VersionItem>().FirstOrDefault(item=>selected!=null && item.Turn.Id==selected.Id);
                if(versions.Items.Count>0)versions.SelectedIndex=match==null?0:versions.Items.IndexOf(match);
            }
            finally{versions.EndUpdate();updatingVersions=false;}
            ShowVersion();UpdateButtons();
        }
        private sealed class VersionItem
        {
            internal CardTurn Turn;
            public override string ToString(){return new DateTime(Turn.Time,DateTimeKind.Utc).ToLocalTime().ToString("MM/dd HH:mm")+" · "+Turn.Target+" · "+Turn.Phase;}
        }
        private CardTurn SelectedVersion{get{var item=versions.SelectedItem as VersionItem;return item==null?null:item.Turn;}}
        private void ShowVersion()
        {
            var t=SelectedVersion;compare.Enabled=t!=null && t.Revision!=null;export.Enabled=t!=null;
            if(pages.SelectedIndex!=1)return;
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
            if(target!=null){hub.Documents.Create(p,target,hub.Cards.FullReply(p,t),t.Id);pages.SelectedIndex=2;documents.RefreshFiles(target);}
        }
        protected override void Dispose(bool disposing){if(disposing){if(pendingPreview!=null)pendingPreview.TrySetResult(false);clock.Dispose();projectMenu.Dispose();}base.Dispose(disposing);}
    }
}
