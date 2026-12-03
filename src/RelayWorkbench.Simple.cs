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
        private readonly ComboBox homeJobs=Choice();
        private Button resume,choose,settingsButton;
        private TableLayoutPanel choices;
        private bool reading,updatingHome;

        private void LayoutHome(Control editor)
        {
            advanced=editor;
            var grid=Grid(1,46,-1,50);grid.Name="SimpleWorkbench";grid.Padding=new Padding(18);
            var middle=Grid(1,-1,48,58,46,-1);middle.Padding=new Padding(10);middle.BackColor=Ui.Card;
            middle.Controls.Add(homeTitle,0,1);middle.Controls.Add(homeInfo,0,2);
            resume=Button("繼續交接",()=>ReviewCurrent(false),true);resume.Name="ResumeHandoff";
            choose=Button("選 Codex 對話",()=>Link(true),true);choose.Name="BrowseCodex";
            choices=Line(choose,resume);middle.Controls.Add(choices,0,3);
            homeJobs.AccessibleName="已儲存的工作";
            homeJobs.SelectedIndexChanged+=(s,e)=>{
                var p=homeJobs.SelectedItem as RelayProject;
                if(!updatingHome && !reading && p!=null && p.Id!=id)Reload(p.Id);
            };
            grid.Controls.Add(homeJobs,0,0);grid.Controls.Add(middle,0,1);
            var actions=Ui.Table(3,1);Ui.Col(actions,-1);Ui.Col(actions,130);Ui.Col(actions,85);Ui.Row(actions,-1);
            settingsButton=Button("進階設定",()=>ShowAdvanced(true));settingsButton.Name="AdvancedWorkbench";
            actions.Controls.Add(settingsButton,1,0);actions.Controls.Add(Button("關閉",Close),2,0);
            grid.Controls.Add(actions,0,2);Controls.Add(grid);home=grid;ShowAdvanced(false);
        }
        private void ShowAdvanced(bool value)
        {
            advanced.Visible=value;home.Visible=!value;
            if(value)
            {
                advanced.BringToFront();
                if(IsHandleCreated)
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
            updatingHome=true;
            try
            {
                homeJobs.Items.Clear();
                foreach(var p in jobs.Items.Cast<RelayProject>().Where(p=>!p.Closed))homeJobs.Items.Add(p);
                homeJobs.SelectedIndex=homeJobs.Items.Cast<RelayProject>().ToList().FindIndex(p=>p.Id==id);
                bool multiple=homeJobs.Items.Count>1;
                homeJobs.Visible=multiple;
                ((TableLayoutPanel)home).RowStyles[0].Height=multiple?Math.Max(38,homeJobs.PreferredHeight+8):0;
                var current=Current;
                bool hasCurrent=current!=null && !current.Closed;
                resume.Visible=hasCurrent;
                resume.Text=hasCurrent && current.Draft!=null?"查看修訂草稿":"繼續交接";
                choices.SetColumnSpan(choose,hasCurrent?1:2);
                ((SoftButton)choose).SetColors(hasCurrent?ButtonTone.Secondary:ButtonTone.Primary);
                homeTitle.Text=hasCurrent?current.Name:"從哪段對話繼續？";
                homeInfo.Text=hasCurrent?(string.IsNullOrEmpty(current.Goal)?current.Progress:current.Goal):"選一段對話，自動整理裡面用過的檔案。";
            }
            finally{updatingHome=false;}
        }
        private void Status(string message){state.Text=message;homeInfo.Text=message;}
        private void WorkProblem(Exception ex)
        {
            if(IsDisposed || closed.IsCancellationRequested)return;
            string msg=ex is OperationCanceledException?"讀取已結束，可重新選擇對話。":ex.Message;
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
                else {selected=Input("本機 Codex 對話連結或識別碼","",false);if(string.IsNullOrWhiteSpace(selected))return;}
                reading=true;string originalId=id;var token=closed.Token;
                Status("正在整理所選對話用過的檔案…");
                var t=await Task.Run(()=>hub.Discover(selected,token),token);
                if(IsDisposed || id!=originalId)return;
                var project=ForThread(t);
                if(advanced.Visible && project.Id==id){Save(true);project=Editable();}
                hub.Link(project,t);Reload(project.Id);ShowAdvanced(false);
                await Review(project.Id,t,false);
            }
            catch(Exception ex){WorkProblem(ex);}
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
        private async Task Review(string projectId,RelayThread t,bool forceFree)
        {
            if(!hub.BeginReview(projectId))throw new RelayRefused("工作正在更新，請稍後再試。");
            bool send;string body;RelayProject chosen;
            try
            {
                var p=hub.Store.Get(projectId).Copy();
                if(p.Closed || p.Id!=id)return;
                if(t==null && p.OriginalProvider==Services.Codex && !string.IsNullOrEmpty(p.Thread))
                {
                    var token=closed.Token;
                    Status("正在整理這段對話的檔案…");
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
                using(var form=new RelayReviewForm(hub,p,candidates,connect,forceFree))
                {
                    if(form.ShowDialog(this)!=DialogResult.OK)return;
                    send=form.Send;body=form.Packet;chosen=form.Selection;
                }
                if(!send)
                {
                    using(var d=new SaveFileDialog{FileName="handoff.md",Filter="Markdown|*.md"})
                    {
                        if(d.ShowDialog(this)!=DialogResult.OK)return;
                        File.WriteAllText(d.FileName,body,new System.Text.UTF8Encoding(true));Status("已匯出交接單。");
                    }
                    return;
                }
                hub.AcceptReview(chosen);
            }
            finally{hub.EndReview(projectId);}
            Reload(projectId);Status("正在交接…");
            await hub.Start(projectId,body,true);
            if(!IsDisposed){Reload(projectId);Status(hub.Store.Get(projectId).Progress);}
        }
    }
}
