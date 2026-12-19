using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed partial class RelayWorkbench
    {
        private readonly Func<string,IWin32Window,Task> connect;
        private readonly CancellationTokenSource closed=new CancellationTokenSource();
        private Control advanced,home;
        private readonly Label homeTitle=Ui.Label("",Ui.Heading,Ui.Ink),homeInfo=Ui.Label("",Ui.Body,Ui.Muted);
        private Button resume,choose,settingsButton,homePause,homeFailure,homeFlow;
        private RelayFlowBoard board;
        private TaskCardView taskCard;private Button openCard;
        private RelayReceipt recentFailure;
        private long lastHomeUpdate;
        private CommandStrip sources,choices;
        private Button otherSource;
        private readonly ContextMenuStrip sourcesMenu=new ContextMenuStrip();
        private bool reading;

        private void LayoutHome(Control editor)
        {
            advanced=editor;
            var grid=Grid(1,46,-1,50);grid.Name="SimpleWorkbench";grid.Padding=new Padding(18);
            var middle=Grid(1,-1,48,58,46,-1);middle.Padding=new Padding(10);middle.BackColor=Ui.Card;
            middle.Controls.Add(homeTitle,0,1);middle.Controls.Add(homeInfo,0,2);
            resume=Button(Loc.T("繼續交接"),()=>ReviewCurrent(false));resume.Name="ResumeHandoff";
            choose=Button(Loc.T("選 Codex 對話"),()=>Link(true),true);choose.Name="BrowseCodex";
            var ant=Button(Loc.T("選 Antigravity 專案"),PickAntigravity,true);ant.Name="BrowseAntigravity";
            homeFlow=Button(Loc.T("查看交接流程"),ShowFlow);homeFlow.Name="OpenFlow";
            openCard=Button(Loc.T("任務對話"),()=>ShowTaskCard(null),true);openCard.Name="OpenTaskCard";
            sources=new CommandStrip();sources.Add(choose,0,true);sources.Add(ant,0,true);choices=new CommandStrip();choices.Add(openCard,0,true);choices.Add(resume);choices.Add(homeFlow);
            var center=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};center.Controls.Add(sources);center.Controls.Add(choices);middle.Controls.Add(center,0,3);
            sourcesMenu.Items.Add(Loc.T("選 Codex 對話"),null,(s,e)=>Link(true));
            sourcesMenu.Items.Add(Loc.T("選 Antigravity 專案"),null,(s,e)=>Safe(PickAntigravity));Ui.StyleMenu(sourcesMenu);
            otherSource=Button(Loc.T("切換來源 ▾"),()=>Ui.ShowMenu(otherSource,sourcesMenu));
            var shortcuts=new CommandStrip();shortcuts.Add(Button(Loc.T("工作專案"),Projects));shortcuts.Add(otherSource);
            shortcuts.Add(Button(Loc.T("查看程式檔案"),()=>DataFiles(false)));shortcuts.Add(Button(Loc.T("清理程式檔案"),()=>DataFiles(true)));
            grid.Controls.Add(shortcuts,0,0);grid.Controls.Add(middle,0,1);
            var actions=new CommandStrip();
            settingsButton=Button(Loc.T("進階設定"),()=>ShowAdvanced(true));settingsButton.Name="AdvancedWorkbench";
            homePause=Button(Loc.T("暫停付費"),Pause);homePause.Name="HomePausePaid";
            homeFailure=Button(Loc.T("查看失敗原因"),()=>Details(recentFailure));homeFailure.Name="HomeFailure";
            closeHome=Button(Loc.T("關閉"),Close);
            actions.Add(homeFailure);actions.Add(homePause);
            actions.Add(settingsButton,0,false,true);actions.Add(closeHome);
            grid.Controls.Add(actions,0,2);Controls.Add(grid);home=grid;
            bool fitting=false;
            Action fit=()=>{
                if(!IsHandleCreated || !grid.Visible || fitting)return;fitting=true;
                try{
                    int w=Math.Max(1,grid.ClientSize.Width-grid.Padding.Horizontal);
                    grid.RowStyles[0].Height=shortcuts.RequiredHeight(w)+6;grid.RowStyles[2].Height=actions.RequiredHeight(w)+6;
                    int available=Math.Max(1,middle.ClientSize.Width-middle.Padding.Horizontal);
                    middle.RowStyles[3].Height=Math.Max(sources.RequiredHeight(available),choices.RequiredHeight(available))+8;
                }finally{fitting=false;}
            };
            foreach(var strip in new[]{shortcuts,actions,sources,choices})strip.MetricsChanged+=fit;
            grid.VisibleChanged+=(s,e)=>fit();grid.SizeChanged+=(s,e)=>fit();Load+=(s,e)=>fit();ShowAdvanced(false);
        }
        internal Action<string> FixTurn;
        internal void TakeGroupResult(string project,string turn)
        {
            Reload(project);ShowTaskCard(null);if(taskCard!=null)taskCard.FollowDiscussion(turn);
        }
        private void ShowTaskCard(string quote)
        {
            var p=Current;if(p==null || p.Closed)return;
            if(taskCard==null)
            {
                taskCard=new TaskCardView(hub,()=>{ShowAdvanced(false);Reload(id);},ShowFlow,()=>Safe(Draft),connect);
                taskCard.FixAction=FixTurn;Controls.Add(taskCard);
            }
            FitTask();if(board!=null)board.Visible=false;
            advanced.Visible=home.Visible=false;CancelButton=taskCard.Back;taskCard.Back.DialogResult=DialogResult.None;
            taskCard.Open(p.Id,quote);
        }
        private void FitTask()
        {
            if(!TopLevel || !IsHandleCreated)return;
            var area=Screen.FromControl(this).WorkingArea;
            float dpi;using(var g=CreateGraphics())dpi=g.DpiX/96f;
            Size=new Size(Math.Min(area.Width,Math.Max(Width,(int)(900*dpi))),Math.Min(area.Height,Math.Max(Height,(int)(676*dpi))));
            Location=FloatingForm.FitToScreen(Location,Size,area);
        }
        private void ShowFlow()
        {
            var p=Current;if(p==null)return;
            if(board==null)
            {
                board=new RelayFlowBoard(hub,()=>{ShowAdvanced(false);Reload(id);},()=>Safe(Draft),()=>Safe(Pause),ShowTaskCard);
                Controls.Add(board);
            }
            if(TopLevel && IsHandleCreated)
            {
                var area=Screen.FromControl(this).WorkingArea;
                Size=new Size(Math.Min(area.Width,Math.Max(Width,875)),Math.Min(area.Height,Math.Max(Height,575)));
                Location=FloatingForm.FitToScreen(Location,Size,area);
            }
            if(taskCard!=null)taskCard.Visible=false;
            advanced.Visible=home.Visible=false;CancelButton=board.Back;board.Back.DialogResult=DialogResult.None;
            board.Open(p.Id);
        }
        internal void OpenSection(string command)
        {
            if(command=="WorkImport"){ShowAdvanced(false);return;}
            Control content=command=="WorkLedger"?(Control)ledger:rates;
            while(content!=null && !(content is TabPage))content=content.Parent;
            if(content==null)return;
            lastLedgerRefresh=DateTime.MinValue;
            ShowAdvanced(true);tabs.SelectedTab=(TabPage)content;RefreshStatus();
        }
        internal void ShowSettings(int tab){ShowAdvanced(true);tabs.SelectedIndex=tab;}
        private void ShowAdvanced(bool value)
        {
            if(board!=null)board.Visible=false;
            if(taskCard!=null)taskCard.Visible=false;
            advanced.Visible=value;home.Visible=!value;CancelButton=value?backToHome:closeHome;
            if(value)backToHome.DialogResult=DialogResult.None;
            if(value)
            {
                advanced.BringToFront();
                if(TopLevel && IsHandleCreated)
                {
                    var area=Screen.FromControl(this).WorkingArea;
                    if(Width<780 || Height<560)Size=new Size(Math.Min(area.Width,Math.Max(Width,800)),Math.Min(area.Height,Math.Max(Height,610)));
                    Location=FloatingForm.FitToScreen(Location,Size,area);
                }
            }
            else{home.BringToFront();ShowHomeJob();}
        }
        private void ShowHomeJob()
        {
            if(home==null)return;
            var current=Current;
            bool hasCurrent=current!=null && !current.Closed && !current.HiddenFromList;
            lastHomeUpdate=hasCurrent?current.Updated:0;
            var rows=hasCurrent?hub.Store.Entries(current.Job):new List<RelayReceipt>();
            var last=RelayStore.LastHandoff(rows);
            recentFailure=last!=null && last.Failed?last:null;
            homeFailure.Visible=recentFailure!=null;
            homePause.Visible=hasCurrent && current.Paid;openCard.Enabled=hasCurrent;
            resume.Visible=homeFlow.Visible=hasCurrent;
            resume.Text=hasCurrent && current.Draft!=null?Loc.T("查看修訂草稿"):Loc.T("繼續交接");
            choices.Visible=otherSource.Visible=hasCurrent;sources.Visible=!hasCurrent;
            if(hasCurrent)choices.BringToFront();else sources.BringToFront();
            homeTitle.Text=hasCurrent?current.Name:Loc.T("從哪裡接續工作？");
            homeInfo.Text=hasCurrent?(string.IsNullOrEmpty(current.Goal)?Loc.Notice(current.Progress):current.Goal):Loc.T("選一段 Codex 對話，或開啟 Antigravity 的工作資料夾。");
            if(recentFailure!=null)homeInfo.Text=recentFailure.Service+Loc.T(" 上次交接失敗。")+Environment.NewLine+
                Loc.T("本工作估算 ")+rows.Where(r=>r.Currency==current.Currency).Sum(r=>r.Cost).ToString("0.00")+Loc.T(" / 預算 ")+current.Budget.ToString("0.00")+" "+current.Currency;
            if(hasCurrent && !current.Paid && current.PausedAt!=0)homeInfo.Text=Loc.T("已暫停付費。")+homeInfo.Text;
        }
        private void Status(string message){state.Text=Loc.Notice(message);homeInfo.Text=state.Text;}
        private void WorkProblem(Exception ex)
        {
            if(IsDisposed || closed.IsCancellationRequested)return;
            ShowHomeJob();
            string msg=ex is OperationCanceledException?(Current!=null && Current.PausedAt!=0 && !Current.Paid?Loc.T("已暫停後續付費呼叫。"):Loc.T("本次操作已取消。")):ex.Message;
            Status(msg);
        }
        private RelayProject ForThread(RelayThread t)
        {
            string root=RelayFiles.Root(t.Directory);
            var same=hub.Store.Projects().Where(p=>!p.Closed && RelayCodex.SameDir(p.Root,root)).ToList();
            var target=same.FirstOrDefault(p=>p.Thread==t.Id);
            if(target!=null)
            {
                if(hub.Busy(target.Id))throw new IOException("正在更新工作紀錄，請稍後再開。");
                if(target.HiddenFromList){hub.SetListed(target.Id,true);target=hub.Store.Get(target.Id).Copy();}
                return target;
            }
            return new RelayProject {Root=root,Name=string.IsNullOrWhiteSpace(t.Title)?new DirectoryInfo(root).Name:t.Title,ShareContext=true};
        }
        private async void Link(bool list)
        {
            if(reading)return;
            try
            {
                string selected;
                if(list)
                {
                    using(var d=new RelayThreadPicker(hub)){if(d.ShowDialog(this)!=DialogResult.OK)return;selected=d.Selected.Id;}
                }
                else {selected=Input(Loc.T("本機 Codex 對話連結或識別碼"),"",false);if(string.IsNullOrWhiteSpace(selected))return;}
                reading=true;string originalId=id;var token=closed.Token;
                Status(Loc.T("正在整理所選對話用過的檔案…"));
                var t=await Task.Run(()=>hub.Discover(selected,token),token);
                if(IsDisposed || id!=originalId)return;
                var project=ForThread(t);
                if(advanced.Visible && project.Id==id){Save(true);project=Editable();}
                project.LastOpened=DateTime.UtcNow.Ticks;hub.Link(project,t);Reload(project.Id);ShowAdvanced(false);
                await Review(project.Id,t,false);
            }
            catch(Exception ex){WorkProblem(ex);}
            finally{reading=false;}
        }
        private async void PickAntigravity()
        {
            if(reading)return;
            try
            {
                using(var folder=new FolderBrowserDialog{Description=Loc.T("選擇你在 Antigravity 使用的專案資料夾"),ShowNewFolderButton=false})
                {
                    if(folder.ShowDialog(this)!=DialogResult.OK)return;
                    await OpenAntigravityProject(folder.SelectedPath);
                }
            }
            catch(Exception ex){WorkProblem(ex);}
        }
        internal async Task OpenAntigravityProject(string folder)
        {
            if(reading)return;
            reading=true;
            try
            {
                var p=hub.AddFolder(folder,Services.Antigravity);Reload(p.Id);ShowAdvanced(false);
                if(p.Draft!=null || hub.Busy(p.Id) || hub.Cards.Read(p).Managed){ShowTaskCard(null);return;}
                await Review(p.Id,null,false,Services.Codex);
            }
            finally{reading=false;}
        }
        private async void ReviewCurrent(bool forceFree)
        {
            if(reading)return;
            if(Current==null){Link(true);return;}
            try
            {
                reading=true;
                if(advanced.Visible)Save(true);
                var p=Editable();
                if(p.Draft!=null && !forceFree){Draft();return;}
                await Review(p.Id,null,forceFree);
            }
            catch(Exception ex){WorkProblem(ex);}
            finally{reading=false;}
        }
        private async Task Review(string projectId,RelayThread t,bool forceFree,string preferredTarget=null)
        {
            if(!hub.BeginReview(projectId))throw new RelayRefused("工作正在更新，請稍後再試。");
            bool send;string body;RelayProject chosen;CardPreview card;
            try
            {
                var p=hub.Store.Get(projectId).Copy();
                if(p.Closed || p.Id!=id)return;
                if(t==null && p.OriginalProvider==Services.Codex && !string.IsNullOrEmpty(p.Thread))
                {
                    var token=closed.Token;
                    Status(Loc.T("正在整理這段對話的檔案…"));
                    t=await Task.Run(()=>hub.Discover(p.Thread,token),token);
                    if(IsDisposed || id!=p.Id)return;
                }
                if(t!=null)
                {
                    if(!RelayCodex.SameDir(t.Directory,p.Root) || p.Thread!=t.Id)throw new IOException("對話或工作目錄已變更，請重新選擇。");
                    p.ReviewThreadFiles=true;p.Context=t.Messages;p.SourceStopped=t.Terminal;p.ThreadMarker=t.Marker;
                    if(string.IsNullOrWhiteSpace(p.Goal))p.Goal=t.Goal??t.Title;
                }
                var candidates=t==null?new CodexFileSuggestions(p.Root):t.Suggestions;
                foreach(string file in p.Files)candidates.Add(file,null,CodexUse.Manual);
                using(var form=new RelayReviewForm(hub,p,candidates,connect,forceFree,preferredTarget))
                {
                    if(form.ShowDialog(this)!=DialogResult.OK)return;
                    send=form.Send;body=form.Packet;chosen=form.Selection;card=form.CardSelection;
                }
                if(!send && card==null)
                {
                    using(var d=new SaveFileDialog{FileName="handoff.md",Filter="Markdown|*.md"})
                    {
                        if(d.ShowDialog(this)!=DialogResult.OK)return;
                        hub.DataFiles.SaveHandoff(p,d.FileName,body);Status(Loc.T("已匯出交接單。"));
                    }
                    return;
                }
                hub.AcceptReview(chosen,card==null);
            }
            finally{hub.EndReview(projectId);}
            Reload(projectId);Status(Loc.T("正在交接…"));
            var operation=card==null?hub.Start(projectId,body,true):hub.SendCard(card);
            if(card==null)ShowFlow();else ShowTaskCard(null);
            await operation;
            if(!IsDisposed && id==projectId){Reload(projectId);Status(hub.Store.Get(projectId).Progress);}
        }
    }
}
