using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class GroupWorkspace : Form
    {
        private readonly RelayController hub;
        private readonly Func<string,IWin32Window,Task> connect;
        private readonly ComboBox projects=Pick("GroupProjects","工作"),purpose=Pick("GroupPurpose","本輪用途"),versions=Pick("GroupVersions","成果版本");
        private readonly Label status=Ui.Label("",Ui.Small,Ui.Muted), team=Ui.Label("",Ui.Small,Ui.Muted);
        private readonly TextBox input=new TextBox{Name="GroupInput",AccessibleName="這次想完成什麼",Multiline=true,MaxLength=6000,Dock=DockStyle.Fill,BorderStyle=BorderStyle.None};
        private readonly RichTextBox output=new RichTextBox{Name="GroupOutput",ReadOnly=true,DetectUrls=false,Dock=DockStyle.Fill,BorderStyle=BorderStyle.None};
        private readonly CardConversation history;
        private readonly Button send,files,configure,export,compare,dropQuote;
        private readonly TabControl pages=new TabControl{Dock=DockStyle.Fill,Name="GroupPages"};
        private readonly Timer clock=new Timer{Interval=550};
        private readonly Dictionary<string,string> drafts=new Dictionary<string,string>();
        private GroupSettings settings=Defaults();
        private string projectId,job,lastView,quote,quoteId;
        private bool binding,preparing,share;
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
        {return new GroupSettings{Seats=new[]{new DiscussionSeat{Service=Services.Codex},new DiscussionSeat{Service=Services.Antigravity}},Rounds=1};}

        internal GroupWorkspace(RelayController controller,Func<string,IWin32Window,Task> manage,Action<string,string> handoff=null)
        {
            hub=controller;connect=manage;
            var grid=QuotaToolUi.Layout(this,"多模型工作區",new Size(850,650),54,46,-1,26,57,47);
            MinimumSize=new Size(450,350);FormBorderStyle=FormBorderStyle.Sizable;
            var head=Row(-1,-1,90);head.Controls.Add(Ui.Label("多模型工作區",Ui.Heading,Ui.Ink),0,0);
            head.Controls.Add(projects,1,0);var create=ActionButton("GroupNew","新工作",false,()=>Choose(null));head.Controls.Add(create,2,0);grid.Controls.Add(head,0,0);
            var tools=Row(147,-1,110,92);
            purpose.Items.AddRange(new object[]{"討論問題","一起做出成果"});purpose.SelectedIndex=0;tools.Controls.Add(purpose,0,0);
            team.Name="GroupTeam";tools.Controls.Add(team,1,0);
            configure=ActionButton("GroupConfigure","參與模型",false,Configure);tools.Controls.Add(configure,2,0);
            files=ActionButton("GroupFiles","工作檔案",false,()=>Guard(ChooseFiles));tools.Controls.Add(files,3,0);grid.Controls.Add(tools,0,1);
            var chat=new TabPage("工作對話"){Padding=new Padding(3),BackColor=Ui.Page};
            var artifacts=new TabPage("成果版本"){Padding=new Padding(8),BackColor=Ui.Page};
            pages.TabPages.AddRange(new[]{chat,artifacts});grid.Controls.Add(pages,0,2);
            Action<string> follow=handoff==null?null:(Action<string>)(turn=>Guard(()=>handoff(projectId,turn)));
            history=new CardConversation(id=>Guard(()=>Inspect(id)),follow,null,Explain);chat.Controls.Add(history);
            var results=Ui.Table(1,2);Ui.Col(results,-1);Ui.Row(results,44);Ui.Row(results,-1);artifacts.Controls.Add(results);
            var actions=Row(-1,105,110);actions.Controls.Add(versions,0,0);
            compare=ActionButton("GroupCompare","查看差異",false,()=>Guard(()=>Inspect(SelectedVersion==null?null:SelectedVersion.Revision)));actions.Controls.Add(compare,1,0);
            export=ActionButton("GroupExport","另存文字…",false,()=>Guard(Export));actions.Controls.Add(export,2,0);results.Controls.Add(actions,0,0);
            var paper=new Surface{CornerRadius=16,Padding=new Padding(15)};output.BackColor=Ui.Card;output.ForeColor=Ui.Ink;output.Font=Ui.Body;paper.Controls.Add(output);results.Controls.Add(paper,0,1);
            versions.SelectedIndexChanged+=(s,e)=>ShowVersion();status.Name="GroupStatus";grid.Controls.Add(status,0,3);
            var well=new Surface{CornerRadius=16,Padding=new Padding(12,7,12,7)};input.Font=Ui.Body;input.ForeColor=Ui.Ink;input.BackColor=Ui.Card;well.Controls.Add(input);grid.Controls.Add(well,0,4);
            var footer=Row(-1,105,155);var prompt=Ui.Label("Ctrl + Enter  預覽",Ui.Small,Ui.Muted);prompt.Name="GroupPrompt";footer.Controls.Add(prompt,0,0);
            dropQuote=ActionButton("GroupDropQuote","移除引用",false,()=>{quote=quoteId=null;RefreshWork(true);});dropQuote.Visible=false;footer.Controls.Add(dropQuote,1,0);
            send=ActionButton("GroupStart","預覽並開始",true,Start);footer.Controls.Add(send,2,0);grid.Controls.Add(footer,0,5);
            projects.SelectedIndexChanged+=(s,e)=>{if(!binding)Guard(()=>Choose((projects.SelectedItem as RelayProject)));};
            input.KeyDown+=(s,e)=>{if(e.Control && e.KeyCode==Keys.Enter && send.Enabled && !preparing && (Current==null || !hub.Busy(projectId))){e.SuppressKeyPress=true;Start();}};
            input.TextChanged+=(s,e)=>UpdateButtons();purpose.SelectedIndexChanged+=(s,e)=>{if(settings!=null)settings.Produce=purpose.SelectedIndex==1;};
            bool? compact=null;
            Action fit=()=>{
                if(!IsHandleCreated || grid.Width<1)return;
                float scale;using(var g=CreateGraphics())scale=g.DpiX/96f;
                bool narrow=grid.Width<Math.Max(640*scale,TextRenderer.MeasureText("多模型工作區",Ui.Heading).Width*4);
                history.SetScale(scale);
                if(compact==narrow)return;compact=narrow;
                head.SuspendLayout();tools.SuspendLayout();grid.SuspendLayout();
                try
                {
                    int line=Math.Max((int)Math.Ceiling(41*scale),projects.PreferredHeight+8);
                    grid.RowStyles[0].Height=narrow?line*2:Math.Max(line,(int)(54*scale));
                    grid.RowStyles[1].Height=narrow?line+Math.Max(team.Font.Height+7,(int)(24*scale)):Math.Max(line,(int)(46*scale));
                    head.RowCount=tools.RowCount=2;
                    if(head.RowStyles.Count==1){Ui.Row(head,0);Ui.Row(tools,0);}
                    head.RowStyles[1].Height=narrow?line:0;
                    head.SetColumnSpan(projects,1);head.SetCellPosition(projects,new TableLayoutPanelCellPosition(narrow?0:1,narrow?1:0));
                    head.SetColumnSpan(projects,narrow?3:1);head.SetColumnSpan(head.GetControlFromPosition(0,0),narrow?2:1);
                    tools.RowStyles[1].Height=narrow?team.Font.Height+7:0;
                    tools.SetColumnSpan(team,narrow?4:1);tools.SetCellPosition(team,new TableLayoutPanelCellPosition(narrow?0:1,narrow?1:0));
                }
                finally{head.ResumeLayout(true);tools.ResumeLayout(true);grid.ResumeLayout(true);}
            };
            ClientSizeChanged+=(s,e)=>fit();Shown+=(s,e)=>fit();
            clock.Tick+=(s,e)=>Guard(()=>RefreshWork(false));
            VisibleChanged+=(s,e)=>clock.Enabled=Visible;FormClosing+=(s,e)=>{if(!hub.Store.ResetPending)Guard(SaveInput);};
            Shown+=(s,e)=>Guard(()=>{var last=hub.Store.Index.LastGroupProject;Choose(hub.Store.Listed().FirstOrDefault(p=>p.Id==last));});
        }
        private void Guard(Action action){try{action();}catch(Exception ex){if(!IsDisposed)status.Text=RelayFiles.Scrub(ex.Message);}}
        private void Choose(RelayProject selected)
        {
            if(preparing)return;
            SaveInput();
            projectId=selected==null?null:selected.Id;job=selected==null?null:selected.Job;quote=quoteId=null;share=false;lastView=null;
            var state=selected==null?null:hub.Cards.Read(selected);
            if(state!=null && state.GroupQuoteTurn!=null)
            {
                var quoted=state.Turns.FirstOrDefault(t=>t.Id==state.GroupQuoteTurn && !string.IsNullOrWhiteSpace(t.Reply));
                if(quoted!=null){quoteId=quoted.Id;quote=RelayJson.Short(quoted.Reply,4000);}
            }
            settings=state==null || state.Group==null?Defaults():state.Group;purpose.SelectedIndex=settings.Produce?1:0;
            string pending;input.Text=drafts.TryGetValue(job??"",out pending)?pending:state==null?"":state.GroupInput??"";
            pages.SelectedIndex=0;LoadProjects();Remember();RefreshWork(true);input.Focus();
        }
        private void SaveInput()
        {
            if(binding || settings==null || RelayFiles.HasCredential(input.Text))return;
            drafts[job??""]=input.Text;
            var p=Current;
            if(p==null && !string.IsNullOrWhiteSpace(input.Text))p=EnsureProject();
            if(p==null || p.Job!=job)return;
            lock(hub.Store.Gate)
            {
                var state=hub.Cards.Read(p,false);
                if((state.GroupInput??"")!=input.Text || state.GroupQuoteTurn!=quoteId){state.GroupInput=input.Text;state.GroupQuoteTurn=quoteId;hub.Cards.Save(state);}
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
                settings=new GroupSettings{Seats=dialog.Seats,Summary=dialog.Summary,Rounds=dialog.Rounds,Produce=purpose.SelectedIndex==1};
                lock(hub.Store.Gate){var state=hub.Cards.Read(p);state.Group=settings;hub.Cards.Save(state);}
                RefreshWork(true);return true;
            }
        }
        private void Configure(){Guard(()=>EditTeam(EnsureProject()));}
        private void Explain(string id)
        {
            var p=Current;if(p==null || hub.Busy(p.Id))return;
            var turn=hub.Cards.Read(p).Turns.LastOrDefault(t=>t.Id==id);if(turn==null)return;
            quoteId=turn.Id;quote=RelayJson.Short(turn.Reply,4000);dropQuote.Visible=true;
            if(input.TextLength==0)input.Text="請詳細說明 "+turn.Target+" 這則回覆的依據，並舉一個例子。";
            status.Text="已引用 "+turn.Target+" 的回覆，可在預覽核對。";input.Focus();
        }
        private async void Start()
        {
            var p=Current;
            if(p!=null && hub.Discussing(p.Id)){hub.StopDiscussion(p.Id,p.Job);return;}
            if(preparing || string.IsNullOrWhiteSpace(input.Text))return;
            string message=input.Text.Trim();preparing=true;UpdateButtons();
            try
            {
                if(RelayFiles.HasCredential(message))throw new RelayRefused("指示含疑似憑證，請移除後預覽。");
                p=EnsureProject();
                do
                {
                    var config=settings;var attach=share;var cite=quote;
                    var plan=await Task.Run(()=>hub.PreviewDiscussion(p.Id,message,config.Seats,config.Rounds,attach,config.Summary,cite,null,true,config.Produce));
                    if(IsDisposed || projectId!=p.Id || job!=p.Job)return;
                    if(plan.PaidCalls>0 && !hub.Api.ConnectedRegion(Services.DeepSeek).HasValue)
                    {
                        if(connect==null)throw new RelayRefused("請先在 DeepSeek 額度卡連接金鑰。");
                        await connect(Services.DeepSeek,this);if(IsDisposed || !hub.Api.ConnectedRegion(Services.DeepSeek).HasValue)return;
                    }
                    using(var confirm=new DiscussionConfirmDialog(plan,hub.Store))
                    {
                        var choice=confirm.ShowDialog(this);
                        if(choice==DialogResult.Retry){if(!EditTeam(p))return;continue;}
                        if(choice!=DialogResult.OK)return;
                    }
                    var run=hub.RunDiscussion(plan);
                    if(!run.IsFaulted){input.Clear();quote=quoteId=null;SaveInput();}
                    pages.SelectedIndex=0;preparing=false;RefreshWork(true);
                    await run;break;
                }while(true);
            }
            catch(OperationCanceledException){if(!IsDisposed)status.Text="已停止本輪工作。";}
            catch(Exception ex){if(!IsDisposed)status.Text=RelayFiles.Scrub(ex.Message);}
            finally{preparing=false;if(!IsDisposed)UpdateButtons();}
        }
        private void UpdateButtons()
        {
            if(send==null)return;
            var p=Current;bool busy=p!=null && hub.Busy(p.Id),running=busy && hub.Discussing(p.Id);
            configure.Enabled=files.Enabled=purpose.Enabled=projects.Enabled=!preparing && !busy;dropQuote.Visible=quoteId!=null;dropQuote.Enabled=!preparing && !busy;
            send.Enabled=running || (!preparing && !busy && !string.IsNullOrWhiteSpace(input.Text));send.Text=running?"停止本輪":"預覽並開始";
        }
        private void RefreshWork(bool force)
        {
            var p=Current;
            if(p!=null && (p.Closed || p.HiddenFromList || p.Job!=job)){Choose(null);return;}
            bool busy=p!=null && hub.Busy(p.Id);
            string stamp=job+"/"+hub.Cards.Version+"/"+busy;
            if(!force && stamp==lastView)return;bool switched=lastView==null;lastView=stamp;
            var record=p==null?null:hub.Cards.Read(p);
            var turns=record==null?new List<CardTurn>():record.Turns.Where(t=>t.Discussion!=null).ToList();
            var saved=p==null?new HashSet<string>():new HashSet<string>(TaskCardDrafts.Versions(p,hub.Store).Select(f=>Path.GetFileName(f).Substring(5,32)));
            history.Bind(turns,turns.Count==0?"寫下目標，讓模型一起討論或製作成果。":"",busy,saved,null,switched);
            team.Text=string.Join("  ·  ",settings.Seats.Select(s=>s.Service))+"  ／  "+settings.Rounds+" 輪";
            var last=turns.LastOrDefault();
            status.Text=busy && last!=null?last.Target+"  ·  "+last.Phase+"  ·  "+last.State:
                quoteId!=null?"已引用所選回覆，可在預覽核對。":share && p!=null?"本輪附上 "+p.Files.Length+" 個檔案，可在預覽核對。":last==null?"這次想完成什麼？":last.Target+"  ·  "+last.Phase+"  ·  "+last.State;
            var selected=versions.SelectedIndex==0?null:SelectedVersion;versions.BeginUpdate();
            try
            {
                versions.Items.Clear();
                foreach(var t in turns.Where(t=>t.Artifact && t.State=="已完成").Reverse())versions.Items.Add(new VersionItem{Turn=t});
                var match=versions.Items.Cast<VersionItem>().FirstOrDefault(item=>selected!=null && item.Turn.Id==selected.Id);
                if(versions.Items.Count>0)versions.SelectedIndex=match==null?0:versions.Items.IndexOf(match);
            }
            finally{versions.EndUpdate();}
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
            var t=SelectedVersion;
            output.Text=t==null?"選「一起做出成果」後，每一輪的最終成稿會保存在這裡。":t.Reply;
            compare.Enabled=t!=null && t.Revision!=null;export.Enabled=t!=null;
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
            using(var dialog=new SaveFileDialog{FileName="協作成果.md",Filter="Markdown (*.md)|*.md|文字 (*.txt)|*.txt",OverwritePrompt=true})
                if(dialog.ShowDialog(this)==DialogResult.OK)
                {
                    bool created=!File.Exists(dialog.FileName);
                    byte[] bytes=RelayJson.Utf8.GetBytes(t.Reply);
                    LocalFiles.Write(dialog.FileName,stream=>stream.Write(bytes,0,bytes.Length),!created);
                    hub.DataFiles.TrackExport(p,dialog.FileName,created);
                }
        }
        protected override void Dispose(bool disposing){if(disposing)clock.Dispose();base.Dispose(disposing);}
    }
}
