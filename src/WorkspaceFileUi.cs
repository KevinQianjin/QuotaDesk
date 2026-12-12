using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static class WorkspaceFileUi
    {
        internal static string Folder(RelayProject project)
        {
            if(project!=null && Directory.Exists(project.OutputFolder))return project.OutputFolder;
            if(project!=null && !project.GroupWorkspace && Directory.Exists(project.Root))return project.Root;
            return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        }
        internal static string Destination(IWin32Window owner,RelayProject project,string suggested)
        {
            string ext=Path.GetExtension(suggested).ToLowerInvariant();
            using(var save=new SaveFileDialog{Title=Loc.T("建立本機文件"),Filter=Loc.T("Word 文件 (*.docx)|*.docx|Markdown (*.md)|*.md|純文字 (*.txt)|*.txt"),
                FilterIndex=ext==".md"?2:ext==".txt"?3:1,FileName=suggested,InitialDirectory=Folder(project),AddExtension=true,OverwritePrompt=false,RestoreDirectory=true})
            {
                while(save.ShowDialog(owner)==DialogResult.OK)
                {
                    try{return WorkspaceDocuments.CheckTarget(save.FileName);}
                    catch(IOException ex){MessageBox.Show(owner,ex.Message,Loc.T("選擇文件位置"));}
                }
                return null;
            }
        }
        internal static Button Button(string name,string text,bool primary,Action click)
        {
            var b=(SoftButton)Ui.Button(text,primary,(s,e)=>click());
            b.Name=name;b.AutoSize=true;b.Padding=new Padding(12,4,12,4);b.Margin=new Padding(0,2,8,2);b.Font=Ui.Body;
            return b;
        }
        internal static string NameDialog(IWin32Window owner,string caption,string initial)
        {
            using(var f=new Form())
            {
                var grid=QuotaToolUi.Layout(f,caption,new Size(440,165),36,-1,43);
                grid.Controls.Add(Ui.Label(caption,Ui.Bold,Ui.Ink),0,0);
                var field=new TextBox{Text=initial??"",Name="NewName",MaxLength=160,Font=Ui.Body,Anchor=AnchorStyles.Left|AnchorStyles.Right};grid.Controls.Add(field,0,1);
                var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false};
                var ok=Button("NameAccept",Loc.T("儲存"),true,()=>{if(field.Text.Trim().Length>0)f.DialogResult=DialogResult.OK;});var cancel=Button("NameCancel",Loc.T("取消"),false,f.Close);
                buttons.Controls.Add(ok);buttons.Controls.Add(cancel);grid.Controls.Add(buttons,0,2);f.AcceptButton=ok;f.CancelButton=cancel;
                f.Shown+=(s,e)=>{field.Focus();field.SelectAll();};return f.ShowDialog(owner)==DialogResult.OK?field.Text.Trim():null;
            }
        }
        internal static void ReadReply(IWin32Window owner,RelayController hub,RelayProject p,string turnId)
        {
            if(p==null)return;
            var turn=hub.Cards.Read(p,false).Turns.LastOrDefault(t=>t.Id==turnId);
            if(turn==null || string.IsNullOrEmpty(turn.Reply))throw new IOException("這則回覆已移除。");
            turn.Reply=hub.Cards.FullReply(p,turn);
            var saved=hub.Documents.List(p).FirstOrDefault(e=>e.Turn==turnId && File.Exists(e.Path));
            using(var reader=new DocumentReader(turn.Target+Loc.T(" 的回覆"),turn.Reply,true,saved==null?null:saved.Path,
                ()=>{string file=Destination(owner,p,WorkspaceDocuments.Suggested(turn.Message,p.Name));return file==null?null:hub.Documents.Create(p,file,turn.Reply,turn.Id);} ))
                reader.ShowDialog(owner);
        }
        internal static void ReadFile(IWin32Window owner,RelayController hub,RelayProject p,string file)
        {
            file=hub.Documents.PathFor(p,file);string body;
            try{body=RelayFiles.Content(file,true);}
            catch(Exception ex)
            {
                if(!(ex is IOException || ex is ArgumentException || ex is System.Xml.XmlException))throw;
                body=Loc.T("無法預覽這份文件。可用下方按鈕在本機開啟。\n\n")+ex.Message;
            }
            using(var reader=new DocumentReader(Path.GetFileName(file),body,Path.GetExtension(file).Equals(".md",StringComparison.OrdinalIgnoreCase),file,null))
                reader.ShowDialog(owner);
        }
    }

    internal sealed class DocumentReader : Form
    {
        internal DocumentReader(string title,string content,bool markdown,string path,Func<string> save)
        {
            var grid=QuotaToolUi.Layout(this,Loc.T("閱讀全文"),new Size(790,650),48,34,-1,66);
            FormBorderStyle=FormBorderStyle.Sizable;MaximizeBox=true;MinimumSize=new Size(405,330);grid.Padding=new Padding(18,10,18,8);
            var area=Screen.FromControl(this).WorkingArea;Size=new Size(Math.Min(1010,area.Width-12),Math.Min(790,area.Height-12));
            var header=Ui.Label(title,Ui.Heading,Ui.Ink);header.AutoEllipsis=true;grid.Controls.Add(header,0,0);
            var location=LocalLocations.PathField("ReaderLocation");location.Font=Ui.Small;
            location.Text=path??Loc.T("工作對話");grid.Controls.Add(location,0,1);
            var sheet=new Surface{Padding=new Padding(24,16,24,14),CornerRadius=16};grid.Controls.Add(sheet,0,2);
            var body=new RichTextBox{Name="ReadingArticle",AccessibleName=Loc.T("文件全文"),ReadOnly=true,Dock=DockStyle.Fill,DetectUrls=false,Font=Ui.Body,
                BorderStyle=BorderStyle.None,BackColor=Ui.Card,ForeColor=Ui.Ink,MaxLength=int.MaxValue,HideSelection=false,ScrollBars=RichTextBoxScrollBars.ForcedVertical};
            sheet.Controls.Add(body);
            var doc=markdown?ReplyDocument.Parse(content,true):ReplyDocument.Literal(content);doc.Show(body,0,doc.Text);
            Shown+=(s,e)=>{
                var work=Screen.FromControl(Owner??this).WorkingArea;
                var size=new Size(Math.Min(Width,work.Width),Math.Min(Height,work.Height));
                Bounds=new Rectangle(Math.Max(work.Left,Math.Min(Left,work.Right-size.Width)),Math.Max(work.Top,Math.Min(Top,work.Bottom-size.Height)),size.Width,size.Height);
                body.Focus();body.Select(0,0);
            };
            sheet.Resize+=(s,e)=>{int side=Math.Max(12,(sheet.ClientSize.Width-Ui.Body.Height*56)/2);sheet.Padding=new Padding(side,12,side,12);};
            var bar=new CommandStrip{Name="ReadingCommands"};grid.Controls.Add(bar,0,3);
            Action<Action> guard=action=>{try{action();}catch(Exception ex){MessageBox.Show(this,Loc.Notice(ex.Message),Loc.T("文件"));}};
            if(doc.Text.Length>1400){bool atEnd=false;Button edge=null;edge=WorkspaceFileUi.Button("ReaderEdge",Loc.T("到文末"),false,()=>{atEnd=!atEnd;body.Focus();body.Select(atEnd?body.TextLength:0,0);body.ScrollToCaret();edge.Text=atEnd?Loc.T("回開頭"):Loc.T("到文末");});bar.Add(edge);}
            bar.Add(WorkspaceFileUi.Button("ReaderCopy",Loc.T("複製全文"),false,()=>guard(()=>{if(doc.Text.Length>0)Clipboard.SetText(doc.Text);})));
            var open=WorkspaceFileUi.Button("ReaderOpen",Loc.T("開啟本機文件"),true,()=>guard(()=>WorkspaceDocuments.Open(path)));
            var show=WorkspaceFileUi.Button("ReaderReveal",Loc.T("顯示位置"),false,()=>guard(()=>WorkspaceDocuments.Reveal(path)));
            var copyPath=WorkspaceFileUi.Button("ReaderCopyPath",Loc.T("複製路徑"),false,()=>guard(()=>Clipboard.SetText(path)));
            if(save!=null)bar.Add(WorkspaceFileUi.Button("ReaderSave",Loc.T("存成文件…"),path==null,()=>guard(()=>{
                var created=save();if(created==null)return;path=created;location.Text=created;open.Visible=show.Visible=copyPath.Visible=true;
            })));
            if(doc.Blocks.Count>0)bar.Add(WorkspaceFileUi.Button("ReaderFigures",Loc.T("查看圖表"),false,()=>{using(var figures=new ArticleFigures(doc))figures.ShowDialog(this);}));
            bar.Add(open);bar.Add(show);bar.Add(copyPath);open.Visible=show.Visible=copyPath.Visible=path!=null;
            var close=WorkspaceFileUi.Button("ReaderClose",Loc.T("關閉"),false,Close);bar.Add(close,75,false,true);CancelButton=close;
            Action fit=()=>{
                if(!IsHandleCreated || bar.Width<1)return;
                grid.RowStyles[0].Height=header.Font.Height+17;
                grid.RowStyles[1].Height=Ui.Small.Height*(path==null?1:2)+10;
                grid.RowStyles[3].Height=bar.RequiredHeight(bar.Width)+12;
            };
            bar.MetricsChanged+=fit;bar.SizeChanged+=(s,e)=>fit();Shown+=(s,e)=>fit();
        }
    }

    internal sealed class WorkspaceDocumentList : UserControl
    {
        private readonly RelayController hub;
        private readonly Func<RelayProject> select;
        private readonly Action folderAction;
        private readonly ListView list=new ListView{Name="LocalDocumentList",View=View.Details,Dock=DockStyle.Fill,FullRowSelect=true,
            MultiSelect=false,HideSelection=false,ShowItemToolTips=true,BorderStyle=BorderStyle.None};
        private readonly Label location=Ui.Label("",Ui.Small,Ui.Muted),feedback=Ui.Label("",Ui.Small,Ui.Muted);
        private readonly Button read,open,reveal,more,addBlank,copyPath;
        private readonly RichTextBox selectedPath=LocalLocations.PathField("SelectedFilePath");
        internal bool CanCreate{set{addBlank.Enabled=value;}}
        private readonly Label previewTitle=Ui.Label("",Ui.Bold,Ui.Ink);
        private readonly RichTextBox preview=new RichTextBox{Name="LocalPreview",ReadOnly=true,BorderStyle=BorderStyle.None,DetectUrls=false,Dock=DockStyle.Fill,Font=Ui.Body,BackColor=Ui.Card,ForeColor=Ui.Ink};
        private string loaded;
        private bool bindingList;
        private readonly ContextMenuStrip menu=new ContextMenuStrip();
        private RelayExport Selected{get{return list.SelectedItems.Count==0?null:list.SelectedItems[0].Tag as RelayExport;}}
        internal WorkspaceDocumentList(RelayController controller,Func<RelayProject> current,Action chooseFolder,Action<string> edit,Action createEmpty)
        {
            Name="WorkspaceDocuments";Dock=DockStyle.Fill;BackColor=Ui.Card;hub=controller;select=current;folderAction=chooseFolder;
            var grid=Ui.Table(1,5);Ui.Col(grid,-1);Ui.Row(grid,55);Ui.Row(grid,-1);Ui.Row(grid,32);Ui.Row(grid,52);Ui.Row(grid,52);
            grid.Padding=new Padding(14,7,14,4);Controls.Add(grid);
            var head=Ui.Table(3,1);Ui.Col(head,-1);Ui.Col(head,120);Ui.Col(head,132);Ui.Row(head,-1);
            location.Name="DocumentFolder";location.AutoEllipsis=true;location.Cursor=Cursors.Hand;location.ForeColor=Ui.Pine;location.AccessibleName=Loc.T("開啟文件所在資料夾");
            location.Click+=(s,e)=>Guard(()=>{var p=select();if(p!=null)WorkspaceDocuments.OpenFolder(p.OutputFolder??hub.Documents.WorkFolder(p,true));});head.Controls.Add(location,0,0);
            var folder=WorkspaceFileUi.Button("ChooseOutputFolder",Loc.T("工作資料夾…"),false,()=>Guard(()=>{folderAction();RefreshFiles(null);}));folder.Anchor=AnchorStyles.Right;
            addBlank=WorkspaceFileUi.Button("NewBlankDocument",Loc.T("新增空白文件"),false,createEmpty);head.Controls.Add(addBlank,1,0);
            head.Controls.Add(folder,2,0);grid.Controls.Add(head,0,0);
            list.Font=Ui.Body;list.ForeColor=Ui.Ink;list.BackColor=Ui.Card;list.Columns.Add(Loc.T("文件名稱"));list.Columns.Add(Loc.T("格式"));list.Columns.Add(Loc.T("建立時間"));
            var content=Ui.Table(2,1);Ui.Col(content,-54);Ui.Col(content,-46);Ui.Row(content,-1);
            var card=new Surface{Padding=new Padding(14,12,14,12),Margin=new Padding(12,0,0,0)};
            var reading=Ui.Table(1,2);Ui.Col(reading,-1);Ui.Row(reading,38);Ui.Row(reading,-1);previewTitle.AutoEllipsis=true;
            reading.Controls.Add(previewTitle,0,0);reading.Controls.Add(preview,0,1);card.Controls.Add(reading);
            content.Controls.Add(list,0,0);content.Controls.Add(card,1,0);grid.Controls.Add(content,0,1);grid.Controls.Add(feedback,0,2);
            content.Resize+=(s,e)=>{bool wide=content.Width>Ui.Body.Height*34;card.Visible=wide;content.ColumnStyles[1].Width=wide?46:0;};
            var actions=new CommandStrip{Name="DocumentCommands"};grid.Controls.Add(actions,0,4);
            selectedPath.Font=Ui.Small;selectedPath.ForeColor=Ui.Ink;selectedPath.Margin=new Padding(0,2,0,2);
            grid.Controls.Add(selectedPath,0,3);feedback.AutoEllipsis=true;
            read=WorkspaceFileUi.Button("LocalRead",Loc.T("閱讀詳情"),true,()=>Guard(Read));
            open=WorkspaceFileUi.Button("LocalOpen",Loc.T("開啟文件"),false,()=>Guard(()=>WorkspaceDocuments.Open(PathForSelection())));
            reveal=WorkspaceFileUi.Button("LocalReveal",Loc.T("顯示位置"),false,()=>Guard(()=>WorkspaceDocuments.Reveal(PathForSelection())));
            more=WorkspaceFileUi.Button("LocalMore",Loc.T("更多"),false,()=>menu.Show(more,new Point(0,more.Height)));
            copyPath=WorkspaceFileUi.Button("LocalCopyPath",Loc.T("複製路徑"),false,()=>Guard(()=>{
                if(Selected==null)return;
                Clipboard.SetText(Selected.Path);feedback.Text=Loc.T("已複製這份文件的完整路徑");
            }));
            actions.Add(read);actions.Add(open);actions.Add(reveal);actions.Add(copyPath);actions.Add(more,64,false,true);
            Ui.StyleMenu(menu);menu.Items.Add(Loc.T("用模型編輯這份文件…"),null,(s,e)=>Guard(()=>edit(PathForSelection())));menu.Items.Add(Loc.T("版本與比較…"),null,(s,e)=>Guard(()=>DocumentEditions.Show(this,hub,select(),PathForSelection(),RefreshFiles)));menu.Items.Add(new ToolStripSeparator());menu.Items.Add(Loc.T("重新命名…"),null,(s,e)=>Guard(Rename));menu.Items.Add(Loc.T("刪除…"),null,(s,e)=>Guard(Delete));
            list.ContextMenuStrip=menu;menu.Opening+=(s,e)=>e.Cancel=Selected==null;
            list.SelectedIndexChanged+=(s,e)=>{if(!bindingList)Buttons();};list.DoubleClick+=(s,e)=>Guard(Read);
            list.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.F2){e.Handled=true;Guard(Rename);}else if(e.KeyCode==Keys.Delete){e.Handled=true;Guard(Delete);}else if(e.KeyCode==Keys.Enter){e.Handled=true;Guard(Read);}};
            list.Resize+=(s,e)=>{int w=Math.Max(0,list.ClientSize.Width-8);list.Columns[0].Width=w*53/100;list.Columns[1].Width=w*15/100;list.Columns[2].Width=w-w*53/100-w*15/100;};
            Action fit=()=>{
                if(!IsHandleCreated || actions.Width<1)return;
                head.ColumnStyles[1].Width=addBlank.PreferredSize.Width+12;
                head.ColumnStyles[2].Width=folder.PreferredSize.Width+12;
                grid.RowStyles[0].Height=Math.Max(folder.PreferredSize.Height,addBlank.PreferredSize.Height)+16;
                grid.RowStyles[2].Height=Ui.Small.Height+12;
                int lines=grid.Height>Ui.Body.Height*20?2:1;
                grid.RowStyles[3].Height=Ui.Small.Height*lines+13;
                grid.RowStyles[4].Height=actions.RequiredHeight(actions.Width)+8;
                reading.RowStyles[0].Height=Ui.Bold.Height+15;
            };
            actions.SizeChanged+=(s,e)=>fit();VisibleChanged+=(s,e)=>fit();grid.SizeChanged+=(s,e)=>fit();
            Buttons();
        }
        internal void RefreshFiles(string prefer)
        {
            var p=select();prefer=prefer??(Selected==null?null:Selected.Path);
            var rows=p==null?new System.Collections.Generic.List<RelayExport>():hub.Documents.List(p);
            bool same=rows.Count==list.Items.Count && rows.Zip(list.Items.Cast<ListViewItem>(),(a,b)=>{var old=(RelayExport)b.Tag;return a.Path==old.Path && a.Stamp==old.Stamp && a.Hash==old.Hash && a.Reviewed==old.Reviewed;}).All(x=>x);
            bindingList=true;list.BeginUpdate();
            try
            {
                if(!same){list.Items.Clear();
                foreach(var r in rows)list.Items.Add(new ListViewItem(new[]{Path.GetFileName(r.Path),Path.GetExtension(r.Path).TrimStart('.').ToUpperInvariant(),new DateTime(r.Stamp,DateTimeKind.Utc).ToLocalTime().ToString("yyyy/MM/dd HH:mm")}){Tag=r,ToolTipText=r.Path+(r.Reviewed?Loc.T("\n已核對存檔"):"")});}
                var first=list.Items.Cast<ListViewItem>().FirstOrDefault(x=>string.Equals(((RelayExport)x.Tag).Path,prefer,StringComparison.OrdinalIgnoreCase))??list.Items.Cast<ListViewItem>().FirstOrDefault();
                if(first!=null){first.Selected=true;first.Focused=true;}
            }
            finally{list.EndUpdate();bindingList=false;}
            location.Text=p==null?Loc.T("新工作將使用專用資料夾"):Loc.T("預設位置   ")+(p.OutputFolder??hub.Documents.WorkFolder(p,false));
            feedback.Text=rows.Count==0?Loc.T("尚無文件   ·   預設儲存位置"):Loc.T("預設儲存位置   ·   共 ")+rows.Count+Loc.T(" 份本機文件");
            Buttons();
        }
        private int previewRequest;
        private async void Buttons()
        {
            var item=Selected;read.Enabled=open.Enabled=reveal.Enabled=more.Enabled=copyPath.Enabled=item!=null;
            var p=select();
            selectedPath.Text=item==null?(p==null?Path.Combine(hub.Store.Home,"work-files"):p.OutputFolder??hub.Documents.WorkFolder(p,false)):item.Path;
            selectedPath.Select(0,0);selectedPath.ScrollToCaret();
            if(item!=null)feedback.Text=Loc.T("所選文件的完整路徑   ·   共 ")+list.Items.Count+Loc.T(" 份本機文件");
            if(item==null){previewRequest++;loaded=null;previewTitle.Text=Loc.T("文件預覽");preview.Clear();return;}
            var project=select();int request=previewRequest;
            try
            {
                var info=new FileInfo(item.Path);string stamp=item.Path+(info.Exists?info.LastWriteTimeUtc.Ticks:0);
                if(stamp==loaded)return;loaded=stamp;request=++previewRequest;previewTitle.Text=info.Name;
                if(!info.Exists || info.Length>1024*1024){preview.Text=info.Exists?Loc.T("按「閱讀詳情」查看完整文件。"):Loc.T("原位置找不到這份文件。");return;}
                preview.Clear();
                var doc=await System.Threading.Tasks.Task.Run(()=>{
                    var source=RelayJson.Short(RelayFiles.Content(hub.Documents.PathFor(project,item.Path),true),4500);
                    return info.Extension.Equals(".md",StringComparison.OrdinalIgnoreCase)?ReplyDocument.Parse(source):ReplyDocument.Literal(source);
                });
                if(!IsDisposed && request==previewRequest)doc.Show(preview,0,doc.Text);
            }
            catch(Exception ex){if(!IsDisposed && request==previewRequest)preview.Text=Loc.Notice(ex.Message);}
        }
        private string PathForSelection(){return hub.Documents.PathFor(select(),Selected.Path);}
        private void Read(){if(Selected!=null)WorkspaceFileUi.ReadFile(this,hub,select(),Selected.Path);}
        private void Guard(Action action){try{action();}catch(Exception ex){feedback.Text=Loc.Notice(ex.Message);feedback.AccessibleDescription=ex.Message;}}
        private void Rename()
        {
            var picked=Selected;var p=select();if(picked==null || p==null)return;
            var name=WorkspaceFileUi.NameDialog(this,Loc.T("重新命名文件"),Path.GetFileNameWithoutExtension(picked.Path));
            if(name!=null){string renamed=null;hub.Maintain(()=>renamed=hub.Documents.Rename(p,picked.Path,name));RefreshFiles(renamed);}
        }
        private void Delete()
        {
            var picked=Selected;var p=select();if(picked==null || p==null)return;
            string path=WorkspaceDocuments.Resolve(picked.Path),hash=RelayFiles.Digest(path);
            string prompt=hash=="-"?Loc.T("移除這筆已不存在的文件紀錄？"):Loc.T("將這份文件移至 Windows 資源回收筒？");
            if(MessageBox.Show(this,prompt+"\n\n"+path,Loc.T("刪除文件"),MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            hub.Maintain(()=>hub.Documents.Delete(p,path,hash,WorkspaceDocuments.Recycle));RefreshFiles(null);
        }
        protected override void Dispose(bool disposing){if(disposing)menu.Dispose();base.Dispose(disposing);}
    }
}
