using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class WorkRemoval : Form
    {
        private readonly RelayController hub;
        private readonly RelayProject project;
        private readonly Label heading=Ui.Label("",Ui.Bold,Ui.Ink);
        private readonly ListBox issues=new ListBox{Name="RemovalItems",IntegralHeight=false,Dock=DockStyle.Fill};
        private readonly RichTextBox details=new RichTextBox{Name="RemovalDetails",Dock=DockStyle.Fill,ReadOnly=true,BorderStyle=BorderStyle.None,DetectUrls=false};
        private readonly Button resolve,remove;
        private readonly Timer timer=new Timer{Interval=1000};
        private DataFilePlan approved;
        private string stamp;
        private sealed class Issue
        {
            internal string Title,Body;
            internal RelayReceipt Receipt;
            internal bool Draft,Live;
            public override string ToString(){return Title;}
        }

        internal WorkRemoval(RelayController controller,RelayProject current)
        {
            hub=controller;project=current.Copy();Name="WorkRemoval";
            var grid=QuotaToolUi.Layout(this,Loc.T("刪除工作 · ")+current.Name,new Size(600,388),48,-45,-55,54);
            FormBorderStyle=FormBorderStyle.Sizable;MinimumSize=new Size(380,280);
            grid.Controls.Add(heading,0,0);grid.Controls.Add(issues,0,1);grid.Controls.Add(details,0,2);
            var bar=new CommandStrip();grid.Controls.Add(bar,0,3);
            resolve=WorkspaceFileUi.Button("ResolveRemoval",Loc.T("核對這筆費用"),true,()=>Act(Review));
            remove=WorkspaceFileUi.Button("ConfirmRemoval",Loc.T("確認刪除工作"),true,()=>Act(Delete));
            var cancel=WorkspaceFileUi.Button("CancelRemoval",Loc.T("取消"),false,()=>DialogResult=DialogResult.Cancel);
            bar.Add(cancel,0,false,true);bar.Add(resolve);bar.Add(remove);CancelButton=cancel;
            issues.SelectedIndexChanged+=(s,e)=>Selection();issues.DoubleClick+=(s,e)=>{if(resolve.Enabled && resolve.Visible)Act(Review);};
            Load+=(s,e)=>Act(()=>RefreshList(true));
            timer.Tick+=(s,e)=>Act(()=>RefreshList(false));VisibleChanged+=(s,e)=>timer.Enabled=Visible;
            Action fit=()=>{if(IsHandleCreated)grid.RowStyles[3].Height=bar.RequiredHeight(Math.Max(1,grid.Width-grid.Padding.Horizontal))+6;};
            bar.MetricsChanged+=fit;grid.SizeChanged+=(s,e)=>fit();VisibleChanged+=(s,e)=>fit();
        }

        private RelayProject Read()
        {
            var current=hub.Store.Get(project.Id);
            if(current==null || current.Job!=project.Job)throw new IOException("這項工作已經變更，請返回專案。");
            return current;
        }
        private void Act(Action action)
        {try{action();}catch(Exception ex){stamp=null;approved=null;remove.Enabled=false;details.Text=Loc.Notice(RelayFiles.Scrub(ex.Message));}}

        private void RefreshList(bool force)
        {
            var p=Read();var receipts=hub.Store.RemovalReceipts(p);
            var key=p.Draft+"|"+string.Join("|",receipts.Select(r=>r.Id+":"+hub.Store.CanReview(r)));
            if(!force && key==stamp)return;
            var selected=issues.SelectedItem as Issue;stamp=key;approved=null;
            issues.BeginUpdate();try{
                issues.Items.Clear();
                if(p.Draft!=null)issues.Items.Add(new Issue{Draft=true,Title=Loc.T("修訂草稿 · ")+p.Name,Body=Loc.T("查看原檔與修訂差異，再選擇套用、另存或捨棄這份草稿。")});
                foreach(var r in receipts){
                    bool live=!hub.Store.CanReview(r);
                    string time=new DateTime(r.Time,DateTimeKind.Utc).ToLocalTime().ToString("MM/dd HH:mm");
                    issues.Items.Add(new Issue{Receipt=r,Live=live,Title=time+"  "+r.Service+" · "+Loc.Phase(r.Step)+" · "+(live?Loc.T("執行中"):Loc.T("費用待核對")),
                        Body=r.Model+"  ·  "+r.Currency+"  ·  "+r.Id+"\n"+(live?Loc.T("等待這筆請求結束，清單會自動更新。"):Loc.T("核對官方帳單後填入這一筆的實際金額。這只影響刪除工作，其他工作可以繼續。"))});
                }
                if(issues.Items.Count>0){
                    int i=selected==null || selected.Receipt==null?-1:issues.Items.Cast<Issue>().ToList().FindIndex(x=>x.Receipt!=null && x.Receipt.Id==selected.Receipt.Id);
                    issues.SelectedIndex=Math.Max(0,i);
                }
            }finally{issues.EndUpdate();}
            bool ready=issues.Items.Count==0;
            if(ready)approved=hub.DataFiles.Plan(DataScope.WorkspaceEntry,p.Id);
            heading.Text=ready?Loc.T("確認刪除「")+p.Name+"」？":Loc.T("刪除「")+p.Name+Loc.T("」前，還有 ")+issues.Items.Count+Loc.T(" 項待處理");
            remove.Visible=remove.Enabled=ready;resolve.Visible=!ready;
            Selection();
            if(ready)details.Text=Loc.T("將移除 ")+approved.Selected.Count+Loc.T(" 筆程式紀錄，包括這項工作的對話與設定。已存到本機的文件會保留在原資料夾。");
        }
        private void Selection()
        {
            var item=issues.SelectedItem as Issue;
            if(item==null || resolve==null)return;
            details.Text=item.Body;resolve.Text=item.Draft?Loc.T("查看草稿差異"):item.Live?Loc.T("等待請求完成"):Loc.T("核對這筆費用");resolve.Enabled=!item.Live;
        }
        private void Review()
        {
            var issue=issues.SelectedItem as Issue;if(issue==null || issue.Live)return;
            var p=Read();timer.Stop();
            try{
                if(issue.Draft){
                    if(!hub.BeginReview(p.Id))throw new IOException("請等目前的操作完成，再查看草稿。");
                    try{RelayWorkbench.InspectDraft(this,hub,p);}finally{hub.EndReview(p.Id);}
                }else using(var review=new ChargeReview(hub.Store,p,null,issue.Receipt))review.ShowDialog(this);
                RefreshList(true);
            }finally{timer.Start();}
        }
        private void Delete()
        {
            Read();if(approved==null)return;
            hub.DataFiles.Clear(approved);timer.Stop();DialogResult=DialogResult.OK;
        }
        protected override void Dispose(bool disposing){if(disposing)timer.Dispose();base.Dispose(disposing);}
    }
}
