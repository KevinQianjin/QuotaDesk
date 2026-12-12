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
        private void ConfigureTeam(bool suggest)
        {
            var p=EnsureProject();
            InStudio(room=>{
                string goal=input.Text.Trim();
                if(room.EditTeam(goal,suggest)){
                    settings.Single=false;settings.Roles=true;quote=quoteId=null;
                    if(ViewRecord(p).Crew.Goal==goal)input.Clear();
                    SetMode();SaveInput();room.ReloadScene();Navigate(WorkspaceView.Studio);
                }
            });
        }
        private void OpenMemory()
        {
            var p=EnsureProject();var data=hub.Cards.Read(p,false);var memory=data.Journal;
            using(var view=new Form{MinimumSize=new Size(545,480)}){
                var grid=QuotaToolUi.Layout(view,"專案記憶 · "+p.Name,new Size(730,606),44,-1,32,62,32,66,43,49);
                grid.Controls.Add(Ui.Label(string.IsNullOrWhiteSpace(memory.Goal)?p.Name:memory.Goal,Ui.Bold,Ui.Ink),0,0);
                var note=new RichTextBox{ReadOnly=true,DetectUrls=false,BackColor=Ui.Card,ForeColor=Ui.Ink,Font=Ui.Body,Dock=DockStyle.Fill,BorderStyle=BorderStyle.None};
                note.Text="待辦　"+memory.Open+"\n交付　"+memory.Artifact+"\n\n"+string.Join("\n\n",memory.Notes.AsEnumerable().Reverse());grid.Controls.Add(note,0,1);
                var prefs=new TextBox{Text=memory.Preferences,Multiline=true,MaxLength=700,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill};
                var decisions=new TextBox{Text=memory.Decisions,Multiline=true,MaxLength=1200,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill};
                grid.Controls.Add(Ui.Label("工作偏好",Ui.Body,Ui.Ink),0,2);grid.Controls.Add(prefs,0,3);
                grid.Controls.Add(Ui.Label("確認保留的決策",Ui.Body,Ui.Ink),0,4);grid.Controls.Add(decisions,0,5);
                var reuse=new CheckBox{Checked=memory.Share,Name="ShareMemory",Text="附上偏好、決策與最近四則紀要給後續工作模型",Dock=DockStyle.Fill};
                grid.Controls.Add(reuse,0,6);
                grid.Controls.Add(WorkspaceFileUi.Button("SaveMemory","儲存記憶",true,()=>Guard(()=>{
                    if(RelayFiles.HasCredential(prefs.Text+"\n"+decisions.Text))throw new RelayRefused("請先移除疑似憑證。");
                    lock(hub.Store.Gate){
                        if(Current==null || Current.Job!=p.Job)throw new RelayRefused("工作已變更。");
                        var next=hub.Cards.Read(p,false);next.Journal.Preferences=prefs.Text.Trim();
                        next.Journal.Decisions=decisions.Text.Trim();next.Journal.Share=reuse.Checked;hub.Cards.Save(next);
                    }
                    view.Close();
                })),0,7);
                view.ShowDialog(this);
            }
        }
        private void ModelReport()
        {
            var p=EnsureProject();var memory=hub.Cards.Read(p,false).Journal;
            var choices=TaskRoutes.ServicesList.Where(s=>s!=Services.DeepSeek || hub.Api.ConnectedRegion(s).HasValue).ToArray();
            string goal=input.TextLength>0?input.Text:memory.Goal;
            var pick=memory.BestModel(goal,choices);
            string text=WorkJournal.Kind(goal)+"工作　"+(pick==null?"尚未累積足夠紀錄":"依紀錄推薦 "+pick.Service+" · "+pick.Model)+"\n\n"+memory.Scores(hub.Store.Entries(p.Job));
            using(var sheet=new DocumentReader("模型表現",text,false,null,null){Text="模型表現 · "+p.Name})sheet.ShowDialog(this);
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
                var grid=QuotaToolUi.Layout(sheet,"成果庫 · 搜尋所有工作",new Size(706,521),34,41,-1,50);
                var search=new TextBox{Dock=DockStyle.Fill,Name="SearchLibrary"};var list=new ListBox{BorderStyle=BorderStyle.None,Dock=DockStyle.Fill,IntegralHeight=false,HorizontalScrollbar=true,BackColor=Ui.Card,ForeColor=Ui.Ink};
                grid.Controls.Add(Ui.Label("搜尋專案或文件名稱",Ui.Bold,Ui.Ink),0,0);grid.Controls.Add(search,0,1);grid.Controls.Add(list,0,2);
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
                var select=WorkspaceFileUi.Button("OpenLibraryItem","查看選取項目",true,()=>Guard(choose));sheet.AcceptButton=select;grid.Controls.Add(select,0,3);
                sheet.ShowDialog(this);
            }
        }
    }
}
