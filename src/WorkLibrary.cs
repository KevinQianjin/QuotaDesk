using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed partial class GroupWorkspace
    {
        private void ConfigureTeam(bool suggest,int index=-1,CrewMember[] preset=null)
        {
            if(openingHistory || preparing)return;
            var p=EnsureProject();
            if(hub.Busy(p.Id) && (crewPage==null || !crewPage.InSession))throw new RelayRefused("本輪完成後可調整分工。");
            var previous=activeView;
            InStudio(room=>{
                string goal=input.Text.Trim();
                if(room.EditTeam(goal,suggest,index,preset)){
                    settings.Smart=false;settings.Single=false;settings.Roles=true;
                    if(ViewRecord(p).Crew!=null && ViewRecord(p).Crew.Goal==goal)input.Clear();
                    SetMode();SaveInput();room.ReloadScene();Navigate(WorkspaceView.Studio);
                }else if(previous==WorkspaceView.Conversation)Navigate(previous);
            });
        }
        private void OpenMemory(){MemoryCenter(null,false);}
        private void MemoryCenter(string slot,bool privacy)
        {
            var p=EnsureProject();
            if(openingHistory || preparing || hub.Busy(p.Id) || crewPage!=null && crewPage.InSession)
                throw new RelayRefused("請先暫停工作再管理記憶。");
            if(privacy)MemoryForm.Privacy(this,hub,p);
            else using(var book=new MemoryForm(hub,p,slot))book.ShowDialog(this);
            var bookState=hub.Cards.Read(p,false);
            if(quoteId!=null && !bookState.Turns.Any(t=>t.Id==quoteId && bookState.Journal.Visible(t))){
                quote=quoteId=null;SaveInput();
            }
            pendingDocument=null;priorContent=null;historyStamp=null;preparedReplies=null;
            RefreshWork(true);
        }
        private void PrivateChat()
        {
            var p=EnsureProject();
            using(var view=new PrivateDiscussion(hub,p))view.ShowDialog(this);
        }
        private void ModelReport()
        {
            var p=EnsureProject();var memory=hub.Cards.Read(p,false).Journal;
            var choices=TaskRoutes.ServicesList.Where(s=>s!=Services.DeepSeek || hub.Api.ConnectedRegion(s).HasValue).ToArray();
            string goal=input.TextLength>0?input.Text:memory.Goal;
            var pick=memory.BestModel(goal,choices);
            string text=Loc.T(WorkJournal.Kind(goal))+(Loc.English?" · ":"工作　")+(pick==null?Loc.T("尚未累積足夠紀錄"):Loc.T("依紀錄推薦 ")+pick.Service+" · "+pick.Model)+"\n\n"+memory.Scores(hub.Store.Entries(p.Job));
            using(var sheet=new DocumentReader(Loc.T("模型表現"),text,false,null,null){Text=Loc.T("模型表現 · ")+p.Name})sheet.ShowDialog(this);
        }
        private void Editions()
        {
            var p=Current;if(p==null)return;
            DocumentEditions.Show(this,hub,p,null,path=>{Navigate(WorkspaceView.Files);documents.RefreshFiles(path);});
        }
        internal void FindWork()
        {
            if(openingHistory || preparing || crewPage!=null && crewPage.InSession || Current!=null && hub.Busy(Current.Id))return;
            var jobs=hub.Store.Listed().ToArray();var all=new List<Tuple<RelayProject,string,string>>();
            foreach(var p in jobs){
                all.Add(Tuple.Create(p,(string)null,p.Name));
                foreach(var file in hub.Documents.List(p))all.Add(Tuple.Create(p,file.Path,p.Name+"   /   "+Path.GetFileName(file.Path)));
            }
            using(var sheet=new Form{MinimumSize=new Size(468,336)}){
                var grid=QuotaToolUi.Layout(sheet,Loc.T("成果庫 · 搜尋所有工作"),new Size(706,521),34,41,-1,50);
                var search=new TextBox{Dock=DockStyle.Fill,Name="SearchLibrary"};var list=new ListBox{BorderStyle=BorderStyle.None,Dock=DockStyle.Fill,IntegralHeight=false,HorizontalScrollbar=true,BackColor=Ui.Card,ForeColor=Ui.Ink};
                grid.Controls.Add(Ui.Label(Loc.T("搜尋專案或文件名稱"),Ui.Bold,Ui.Ink),0,0);grid.Controls.Add(search,0,1);grid.Controls.Add(list,0,2);
                Action apply=()=>{
                    list.BeginUpdate();list.Items.Clear();
                    foreach(var entry in all.Where(e=>e.Item3.IndexOf(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0))list.Items.Add(entry);
                    if(list.Items.Count>0)list.SelectedIndex=0;
                    list.EndUpdate();
                };
                list.FormattingEnabled=true;list.Format+=(s,e)=>e.Value=((Tuple<RelayProject,string,string>)e.ListItem).Item3;
                search.TextChanged+=(s,e)=>apply();apply();
                Action choose=()=>{
                    var row=list.SelectedItem as Tuple<RelayProject,string,string>;if(row==null)return;
                    sheet.Close();Choose(row.Item1);Navigate(row.Item2==null?WorkspaceView.Conversation:WorkspaceView.Files);
                    if(row.Item2!=null)documents.RefreshFiles(row.Item2);
                };
                list.DoubleClick+=(s,e)=>Guard(choose);
                var select=WorkspaceFileUi.Button("OpenLibraryItem",Loc.T("查看選取項目"),true,()=>Guard(choose));sheet.AcceptButton=select;grid.Controls.Add(select,0,3);
                sheet.ShowDialog(this);
            }
        }
    }
}
