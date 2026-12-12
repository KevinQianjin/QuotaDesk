using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.IO;

namespace QuotaDesk
{
    internal sealed class WorkspaceSidebar : UserControl
    {
        private readonly Label path=Ui.Label("",Ui.Small,Ui.Muted);
        private readonly ListBox recent=new ListBox{Name="SidebarFiles",Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,IntegralHeight=false};
        private readonly ToolTip hint=new ToolTip();
        private readonly Button read;
        internal WorkspaceSidebar(Action open,Action choose,Action<string> view)
        {
            Name="WorkSidebar";Dock=DockStyle.Fill;BackColor=Ui.Card;Padding=new Padding(15,12,10,12);
            var grid=Ui.Table(1,6);Ui.Col(grid,-1);foreach(int h in new[]{37,52,43,43,-1,39})Ui.Row(grid,h);Controls.Add(grid);
            grid.Controls.Add(Ui.Label(Loc.T("工作資料夾"),Ui.Bold,Ui.Ink),0,0);path.AutoEllipsis=true;grid.Controls.Add(path,0,1);
            var links=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};
            links.Controls.Add(WorkspaceFileUi.Button("SidebarOpen",Loc.T("開啟"),false,open));
            links.Controls.Add(WorkspaceFileUi.Button("SidebarChoose",Loc.T("更換…"),false,choose));grid.Controls.Add(links,0,2);
            grid.Controls.Add(Ui.Label(Loc.T("最近文件"),Ui.Bold,Ui.Ink),0,3);
            recent.BackColor=Ui.Card;recent.ForeColor=Ui.Ink;recent.Font=Ui.Body;recent.HorizontalScrollbar=true;grid.Controls.Add(recent,0,4);
            Action selected=()=>{var file=recent.SelectedItem as FileItem;if(file!=null)view(file.Path);};
            recent.DoubleClick+=(s,e)=>selected();recent.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.Handled=true;selected();}};
            read=WorkspaceFileUi.Button("SidebarRead",Loc.T("閱讀文件"),false,selected);read.Anchor=AnchorStyles.Left;grid.Controls.Add(read,0,5);
            recent.SelectedIndexChanged+=(s,e)=>read.Enabled=recent.SelectedIndex>=0;read.Enabled=false;
        }
        internal void Bind(RelayProject p,WorkspaceDocuments documents)
        {
            string folder=p==null?Loc.T("開始工作後自動建立"):p.WorkFolder??documents.WorkFolder(p,false);
            if(path.Text!=folder){path.Text=folder;hint.SetToolTip(path,folder);}
            var files=p==null?new string[0]:documents.List(p).Take(8).Select(f=>f.Path).ToArray();
            if(recent.Items.Cast<FileItem>().Select(f=>f.Path).SequenceEqual(files))return;
            string last=recent.SelectedItem==null?null:((FileItem)recent.SelectedItem).Path;
            recent.BeginUpdate();try{recent.Items.Clear();foreach(string file in files)recent.Items.Add(new FileItem{Path=file});
                if(files.Length>0)recent.SelectedIndex=Math.Max(0,Array.IndexOf(files,last));}finally{recent.EndUpdate();}
        }
        private sealed class FileItem {internal string Path;public override string ToString(){return System.IO.Path.GetFileName(Path);}}
        protected override void Dispose(bool disposing){if(disposing)hint.Dispose();base.Dispose(disposing);}
    }
}
