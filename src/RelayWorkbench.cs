using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class RevisionReviewForm : Form { }

    internal sealed partial class RelayWorkbench : Form
    {
        private readonly RelayController hub;
        private readonly ComboBox jobs=Choice(), source=Choice();
        private readonly TextBox name=Field(), goal=Field(true), files=Field(true), context=Field(true), verify=Field(), reproduce=Field();
        private readonly CheckBox watch=Switch(Loc.T("監看工作進度")), share=Switch(Loc.T("交接時附上工作紀錄與驗證摘要")), diffs=Switch(Loc.T("只傳工作起點以後的差異"));
        private readonly Label path=Ui.Label("",Ui.Small,Ui.Muted), state=Ui.Label("",Ui.Small,Ui.Ink);
        private readonly TabControl tabs=new TabControl { Dock=DockStyle.Fill };
        private readonly Timer timer=new Timer { Interval=1500 };
        private readonly ContextMenuStrip jobMenu=new ContextMenuStrip();
        private Button backToHome,closeHome;
        private long loadedPause;
        private string loadedJob;
        private string id;
        private bool loading;
        private RelayProject Current { get { return id==null?null:hub.Store.Get(id); } }
        private static ComboBox Choice() { return new ComboBox { Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList }; }
        private static TextBox Field(bool multi=false) { return new TextBox { Dock=DockStyle.Fill,Multiline=multi,ScrollBars=multi?ScrollBars.Vertical:ScrollBars.None,BackColor=Ui.Card,ForeColor=Ui.Ink }; }
        private static CheckBox Switch(string title) { return new SettingsSwitch { Text=title,AccessibleName=title }; }
        private static NumericUpDown Number(decimal max,int digits,decimal value)
        { return new NumericUpDown { Dock=DockStyle.Fill,Minimum=0,Maximum=max,DecimalPlaces=digits,Value=value,ThousandsSeparator=true }; }
        private static TableLayoutPanel Grid(int cols,params int[] heights)
        {
            var g=Ui.Table(cols,heights.Length);
            for (int i=0;i<cols;i++) Ui.Col(g,-1);
            foreach(int h in heights) Ui.Row(g,h);
            return g;
        }
        private TableLayoutPanel Page(string title,params int[] heights)
        {
            var tab=new TabPage(title) { BackColor=Ui.Card,ForeColor=Ui.Ink,Padding=new Padding(10) };
            var g=Grid(1,heights);tab.Controls.Add(g);tabs.TabPages.Add(tab);return g;
        }
        private void Safe(Action action)
        {
            try { action(); }
            catch(Exception ex) { MessageBox.Show(this,Loc.Notice(ex.Message),Loc.T("目前工作"),MessageBoxButtons.OK,MessageBoxIcon.Information); }
        }
        private Button Button(string title,Action action,bool primary=false)
        {
            var b=Ui.Button(title,primary,(s,e)=>Safe(action)); b.Dock=DockStyle.Fill;b.AutoSize=false;b.Padding=Padding.Empty;b.Margin=new Padding(2);
            return b;
        }
        private static TableLayoutPanel Line(params Control[] controls)
        {
            var l=Grid(controls.Length,-1);
            for(int i=0;i<controls.Length;i++) l.Controls.Add(controls[i],i,0);return l;
        }
        private static TableLayoutPanel Caption(string title,Control c)
        {
            var l=Ui.Table(2,1);Ui.Col(l,140);Ui.Col(l,-1);Ui.Row(l,-1);l.Controls.Add(Ui.Label(title,Ui.Body,Ui.Ink),0,0);l.Controls.Add(c,1,0);return l;
        }
        internal RelayWorkbench(RelayController controller,Func<string,IWin32Window,Task> connectAccount=null,bool embedded=false)
        {
            hub=controller;connect=connectAccount;
            Ui.ConfigureForm(this,Loc.T("工作交接"),new Size(640,370),true);
            MinimumSize=new Size(540,390);StartPosition=FormStartPosition.CenterParent;
            var main=Grid(1,42,-1,44);main.Padding=new Padding(12);
            var top=Ui.Table(3,1);Ui.Col(top,135);Ui.Col(top,-1);Ui.Col(top,140);Ui.Row(top,-1);
            backToHome=Button(Loc.T("返回交接"),()=>ShowAdvanced(false));backToHome.Name="BackToHandoff";
            Button manage=null;
            manage=Button(Loc.T("管理工作 ▾"),()=>{jobMenu.Items[1].Enabled=Current!=null;Ui.ShowMenu(manage,jobMenu);});manage.AccessibleName=Loc.T("管理工作");
            jobMenu.Items.Add(Loc.T("新增專案"),null,(s,e)=>Safe(NewProject));
            var nextJob=jobMenu.Items.Add(Loc.T("下一項工作"),null,(s,e)=>Safe(NextJob));
            jobMenu.Opening+=(s,e)=>nextJob.Enabled=Current!=null;Ui.StyleMenu(jobMenu);
            top.Controls.Add(backToHome,0,0);top.Controls.Add(jobs,1,0);top.Controls.Add(manage,2,0);
            main.Controls.Add(top,0,0);main.Controls.Add(tabs,0,1);
            main.Controls.Add(Line(state,Button(Loc.T("儲存設定"),()=>{Save();ShowAdvanced(false);},true)),0,2);Controls.Add(main);
            BuildProgress();BuildProject();BuildRates();BuildLedger();BuildStorage();
            jobs.SelectedIndexChanged+=(s,e)=>{ if(!loading && jobs.SelectedItem!=null) SelectProject(((RelayProject)jobs.SelectedItem).Id); };
            tabs.SelectedIndexChanged+=(s,e)=>Safe(RefreshStatus);
            timer.Tick+=(s,e)=>{
                if(advanced.Visible)Safe(RefreshStatus);
                else if(home.Visible && !reading && Current!=null && Current.Updated!=lastHomeUpdate)Safe(ShowHomeJob);
            };
            LayoutHome(main);Reload(null);
            if(embedded){jobs.Visible=false;closeHome.Visible=false;timer.Enabled=false;VisibleChanged+=(s,e)=>timer.Enabled=Visible;}
            else timer.Start();
        }
        internal event Action<string> ProjectChanged;
        internal void SelectWork(RelayProject project)
        {
            string selected=project==null?null:project.Id;
            if(id==selected && (project==null || loadedJob==project.Job))return;
            SelectProject(selected);ShowAdvanced(false);
        }
        private void Reload(string preferred)
        {
            loading=true;jobs.Items.Clear();
            foreach(var p in hub.Store.Listed())jobs.Items.Add(p);
            foreach(var p in hub.Store.Projects().Where(x=>x.Closed && !x.HiddenFromList))jobs.Items.Add(p);
            int i=jobs.Items.Cast<RelayProject>().ToList().FindIndex(p=>p.Id==preferred);
            jobs.SelectedIndex=jobs.Items.Count>0?Math.Max(0,i):-1;loading=false;
            SelectProject(jobs.SelectedItem==null?null:((RelayProject)jobs.SelectedItem).Id);
        }
        private void NewProject()
        {
            using(var dialog=new FolderBrowserDialog { Description=Loc.T("選擇實際工作目錄或 Worktree") })
            {
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                var p=hub.AddFolder(dialog.SelectedPath);Reload(p.Id);tabs.SelectedIndex=1;
            }
        }
        private void NextJob()
        {
            var p=Editable(true);
            if(!p.Closed && MessageBox.Show(this,Loc.T("封存目前進度與費用，沿用這個專案的設定開始另一項工作？"),Loc.T("下一項工作"),MessageBoxButtons.OKCancel)!=DialogResult.OK) return;
            if(!p.Closed) hub.Store.Archive(p);
            p=p.Copy();
            p.Job=Guid.NewGuid().ToString("N"); p.Closed=false;p.ReviewThreadFiles=false;p.SkippedFiles=new string[0];p.Thread=null;p.Context="";p.Goal="";p.Evidence="";p.Progress="";p.Draft=null;
            p.QuotaNotice=p.QuotaNoticeKey=p.Notice=p.LastQuotaEvent=p.LastRunKey=p.ThreadMarker=p.SourceCheckpoint=null;p.SourceStopped=false;p.Auto=false;p.PausedAt=0;p.Tokens.Clear();p.FileVersions.Clear();
            hub.Store.Put(p,true);Reload(p.Id);tabs.SelectedIndex=1;hub.Configure();
        }
        private RelayProject Editable(bool closed=false)
        {
            var p=Current;
            if(p==null || p.HiddenFromList)throw new RelayRefused("請先在「工作專案」選擇專案。");
            if(p.Job!=loadedJob){Reload(p.Id);throw new RelayRefused("這個專案已切換到另一項工作，畫面已重新整理。");}
            if(hub.Busy(p.Id)) throw new RelayRefused("工作正在處理，請稍候。");
            if(p.Closed && !closed) throw new RelayRefused("本項工作已封存，請選「下一項工作」。");
            return p.Copy();
        }
        private void SelectProject(string selected)
        {
            id=selected;var p=Current??new RelayProject();loadedJob=p.Job;
            name.Text=p.Name;path.Text=p.Root;goal.Text=p.Goal;files.Lines=p.Files;context.Text=p.Context;
            source.SelectedIndex=p.OriginalProvider==Services.Codex?0:p.OriginalProvider==Services.Antigravity?1:2;
            watch.Checked=p.Watch;share.Checked=p.ShareContext;diffs.Checked=p.DiffOnly;verify.Text=p.Verify;reproduce.Text=p.Reproduce;
            LoadRates(p);LoadStorage(p);RefreshStatus();ShowHomeJob();
            if(ProjectChanged!=null)ProjectChanged(selected);
        }
        private void Save(bool prepareReview=false)
        {
            var p=Editable();
            string oldProvider=p.OriginalProvider;
            p.Name=name.Text.Trim();p.Goal=goal.Text.Trim();p.OriginalProvider=source.SelectedIndex==0?Services.Codex:source.SelectedIndex==1?Services.Antigravity:Loc.T("手動");
            p.Files=files.Lines.Where(x=>!string.IsNullOrWhiteSpace(x)).Select(x=>RelayFiles.Relative(x.Trim())).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if(p.Name.Length==0 || p.Goal.Length>12000 || p.Files.Length>100) throw new IOException("請填寫專案名稱，並選擇 100 個以內的檔案。");
            p.ShareContext=share.Checked;p.DiffOnly=diffs.Checked;p.Watch=watch.Checked;p.Verify=verify.Text.Trim();p.Reproduce=reproduce.Text.Trim();
            // Do not replace new externally observed history with an untouched text box.
            if (context.Modified || string.IsNullOrEmpty(p.Thread)) p.Context=RelayFiles.Scrub(context.Text);
            if(oldProvider!=p.OriginalProvider || context.Modified || !p.Files.SequenceEqual(Current.Files,StringComparer.OrdinalIgnoreCase)) { p.SourceCheckpoint=null;p.SourceStopped=false; }
            if(p.OriginalProvider!=Services.Codex) {p.Thread=null;p.ReviewThreadFiles=false;p.SkippedFiles=new string[0];}
            if(paid.Checked && !p.Paid && loadedPause!=p.PausedAt)
            {LoadRates(p);throw new RelayRefused("這項工作已在其他視窗暫停付費。請核對設定後再儲存。");}
            ReadRates(p);
            if(p.Auto && p.Paid && p.OriginalProvider!="手動") {p.Watch=true;watch.Checked=true;}
            ReadStorage(p);var checkpointFiles=p.FileVersions;
            if(!prepareReview)RelayController.Snapshot(p,hub.Store);
            if(p.OriginalProvider==Services.Antigravity && p.SourceStopped && (checkpointFiles.Count!=p.FileVersions.Count ||
                p.FileVersions.Any(f=>!checkpointFiles.ContainsKey(f.Key) || checkpointFiles[f.Key]!=f.Value))) {p.SourceStopped=false;p.SourceCheckpoint=null;}
            hub.Store.Put(p);hub.Configure();context.Modified=false;state.Text=hub.GatewayProblem??Loc.T("已儲存這個專案的設定。");
        }
        private void BuildProject()
        {
            var g=Page(Loc.T("專案"),35,34,32,-38,36,-62,35,35);
            g.Controls.Add(Caption(Loc.T("專案名稱"),name),0,0);g.Controls.Add(path,0,1);
            g.Controls.Add(Ui.Label(Loc.T("工作目標"),Ui.Bold,Ui.Ink),0,2);g.Controls.Add(goal,0,3);
            g.Controls.Add(Line(Ui.Label(Loc.T("工作檔案"),Ui.Bold,Ui.Ink),Button(Loc.T("從 Codex 對話帶入"),()=>Link(true)),Button(Loc.T("手動選檔…"),AddFiles)),0,4);
            g.Controls.Add(files,0,5);g.Controls.Add(Line(watch,diffs),0,6);
            source.Items.AddRange(new[]{"Codex","Antigravity",Loc.T("手動／其他工具")});g.Controls.Add(Caption(Loc.T("工作來源"),source),0,7);
        }
        private void AddFiles()
        {
            var p=Editable();
            using(var d=new OpenFileDialog { InitialDirectory=p.Root,Multiselect=true,Title=Loc.T("可傳送的工作檔案") })
            {
                if(d.ShowDialog(this)!=DialogResult.OK) return;
                string root=RelayFiles.Root(p.Root)+Path.DirectorySeparatorChar;
                var add=d.FileNames.Select(f=>{ if(!f.StartsWith(root,StringComparison.OrdinalIgnoreCase)) throw new IOException("請從目前專案選擇。");return RelayFiles.Relative(f.Substring(root.Length)); }).ToList();
                files.Lines=files.Lines.Where(x=>x.Length>0).Union(add,StringComparer.OrdinalIgnoreCase).ToArray();
            }
        }
        private void BuildProgress()
        {
            var g=Page(Loc.T("進度"),40,35,-1,38,42,42);
            g.Controls.Add(Line(Button(Loc.T("選 Codex 對話"),()=>Link(true)),Button(Loc.T("貼上對話連結"),()=>Link(false)),Button(Loc.T("匯入 Markdown"),Import)),0,0);
            g.Controls.Add(Line(Ui.Label(Loc.T("交接紀錄，可貼上回覆或拖入 Markdown"),Ui.Bold,Ui.Ink),Button(Loc.T("進度與下一步"),()=>{
                var p=Current;if(p==null)throw new IOException("請先新增專案。");
                string next=p.Draft!=null?Loc.T("開啟修訂草稿，檢查差異及驗證結果。"):!p.Paid?Loc.T("按「匯出交接單」存到本機，或選「現在交接」讓模型接手。"):
                    !p.SourceStopped?Loc.T("等候來源停筆，或查看最新工作紀錄。"):Loc.T("可預覽交接內容並接續工作。");
                ShowText(Loc.T("進度與下一步"),p.Name+"\n"+p.Goal+"\n\n"+p.Progress+"\n"+next+Loc.T("\n\n本機驗證\n")+p.Evidence+Loc.T("\n\n來源紀錄\n")+p.Context);
            })),0,1);
            context.MaxLength=64000;g.Controls.Add(context,0,2);context.AllowDrop=true;
            context.DragEnter+=(s,e)=>{ if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy; };
            context.DragDrop+=(s,e)=>Safe(()=>ImportFile(((string[])e.Data.GetData(DataFormats.FileDrop)).Single()));
            g.Controls.Add(Line(share,Button(Loc.T("確認 Antigravity 已停筆"),()=>{
                Save();var p=Editable();
                if(p.OriginalProvider!=Services.Antigravity)throw new IOException("先在「專案」選擇 Antigravity 工作來源。");
                RelayController.Snapshot(p,hub.Store);p.SourceStopped=true;p.SourceCheckpoint=Guid.NewGuid().ToString("N");
                p.Progress=Loc.T("已記下本次停筆，等待官方額度回報。");hub.Store.Put(p);hub.Configure();hub.Tick();
            })),0,3);
            g.Controls.Add(Line(Button(Loc.T("匯出交接單"),()=>ReviewCurrent(true)),Button(Loc.T("現在交接"),()=>ReviewCurrent(false),true)),0,4);
            g.Controls.Add(Line(Button(Loc.T("查看修訂草稿"),Draft),Button(Loc.T("暫停本項工作"),Pause),Button(Loc.T("驗證命令…"),Commands)),0,5);
        }
        private void Import()
        {
            using(var d=new OpenFileDialog { Filter=Loc.T("Markdown 或文字|*.md;*.txt|所有檔案|*.*") }) if(d.ShowDialog(this)==DialogResult.OK) ImportFile(d.FileName);
        }
        private void ImportFile(string file)
        {
            if(new FileInfo(file).Length>256*1024) throw new IOException("請選取 256 KB 以內的摘要。");
            if(source.SelectedIndex==0)source.SelectedIndex=2;
            context.Text=RelayFiles.Scrub(RelayFiles.Content(file));context.Modified=true;Save();
        }
        private void Pause()
        {
            if(Current==null || Current.Closed)return;
            hub.Pause(id);LoadRates(Current);ShowHomeJob();RefreshStatus();
            Status(Loc.T("已暫停後續付費呼叫。可以免費匯出交接單。"));
        }
        private void Commands()
        {
            using(var d=new Form())
            {
                var p=Editable();var g=QuotaToolUi.Layout(d,Loc.T("本機驗證命令"),new Size(650,296),45,43,43,-1,40);
                g.Controls.Add(Ui.Label(Loc.T("僅填寫你信任的本機測試命令，會在工作副本以目前 Windows 帳戶執行。"),Ui.Small,Ui.Ink),0,0);
                var r=Field();r.Text=reproduce.Text;var v=Field();v.Text=verify.Text;
                g.Controls.Add(Caption(Loc.T("重現失敗（選填）"),r),0,1);g.Controls.Add(Caption(Loc.T("完整驗證"),v),0,2);
                g.Controls.Add(Ui.Label(p.Root,Ui.Small,Ui.Muted),0,3);
                g.Controls.Add(Button(Loc.T("儲存命令"),()=>d.DialogResult=DialogResult.OK,true),0,4);
                if(d.ShowDialog(this)==DialogResult.OK){reproduce.Text=r.Text;verify.Text=v.Text;Save();}
            }
        }
        private void Draft()
        {
            var p=Editable();
            if(!hub.BeginReview(p.Id))throw new RelayRefused("這項工作正在處理或另一個視窗正在檢查草稿。");
            try{InspectDraft(this,hub,p);}finally{hub.EndReview(p.Id);}
        }
        internal static void InspectDraft(IWin32Window owner,RelayController hub,RelayProject p)
        {
            var manifest=hub.Runner.Manifest(p);var d=RelayJson.Load<RelayDraft>(manifest);
            if(d==null)throw new IOException("尚無修訂草稿。");
            if(d.Applying!=null) RelayFiles.Recover(p,d,manifest);
            using(var dialog=new RevisionReviewForm())
            {
                var grid=QuotaToolUi.Layout(dialog,Loc.T("修訂草稿"),new Size(720,480),42,-1,43);
                grid.Controls.Add(Ui.Label(d.Verified?Loc.T("本機驗證通過"):Loc.T("待驗證"),Ui.Bold,Ui.Ink),0,0);
                var summary=Field(true);summary.ReadOnly=true;
                summary.Text=d.Summary+Environment.NewLine+d.Verification+Environment.NewLine+string.Join(Environment.NewLine,d.After.Keys.Select(rel=>
                    rel+Environment.NewLine+RelayFiles.Difference(RelayFiles.Content(RelayFiles.At(p.Root,rel)),RelayFiles.Content(RelayFiles.At(d.Folder,rel)))));
                grid.Controls.Add(summary,0,1);
                Func<string,Action,bool,Button> option=(caption,action,primary)=>{
                    var button=Ui.Button(caption,primary,(s,e)=>{try{action();}catch(Exception ex){MessageBox.Show(dialog,ex.Message,Loc.T("修訂草稿"));}});
                    button.AutoSize=false;button.Dock=DockStyle.Fill;button.Padding=Padding.Empty;return button;
                };
                grid.Controls.Add(Line(option(Loc.T("另存修訂檔…"),()=>{
                    using(var f=new FolderBrowserDialog()) if(f.ShowDialog(dialog)==DialogResult.OK)
                    {
                        foreach(var rel in d.After.Keys)
                        {
                            string dest=RelayFiles.At(f.SelectedPath,rel);
                            if(File.Exists(dest)) throw new IOException("目的地已有 "+rel+Loc.T("，請選空白資料夾。"));
                        }
                        foreach(var rel in d.After.Keys)
                        {
                            string dest=RelayFiles.At(f.SelectedPath,rel);Directory.CreateDirectory(Path.GetDirectoryName(dest));File.Copy(RelayFiles.At(d.Folder,rel),dest);hub.DataFiles.TrackExport(p,dest,true);
                        }
                        hub.Runner.Discard(p,Loc.T("修訂已另存。"));hub.Runner.Record(p,Loc.T("修訂已另存。"));dialog.Close();
                    }
                },false),option(Loc.T("套用到原專案"),()=>{hub.Runner.Deliver(p,true);dialog.Close();},true),
                option(Loc.T("捨棄草稿"),()=>{ if(MessageBox.Show(dialog,Loc.T("捨棄此工作副本？"),Loc.T("修訂草稿"),MessageBoxButtons.OKCancel)==DialogResult.OK){hub.Runner.Discard(p);dialog.Close();} },false)),0,2);
                dialog.ShowDialog(owner);
            }
        }
        private string Input(string title,string initial,bool multi)
        {
            using(var d=new Form())
            {
                var g=QuotaToolUi.Layout(d,title,new Size(490,multi?330:170),-1,40);
                var t=Field(multi);t.Text=initial;g.Controls.Add(t,0,0);g.Controls.Add(Button(Loc.T("確定"),()=>d.DialogResult=DialogResult.OK,true),0,1);
                return d.ShowDialog(this)==DialogResult.OK?t.Text:null;
            }
        }
        private void ShowText(string title,string value)
        {
            using(var d=new Form())
            {
                var g=QuotaToolUi.Layout(d,title,new Size(660,430),-1,40);var t=Field(true);t.ReadOnly=true;t.Text=value;g.Controls.Add(t,0,0);
                g.Controls.Add(Button(Loc.T("關閉"),d.Close),0,1);d.ShowDialog(this);
            }
        }
        protected override void Dispose(bool disposing) { if(disposing){closed.Cancel();timer.Dispose();jobMenu.Dispose();sourcesMenu.Dispose();}base.Dispose(disposing); }
    }
}
