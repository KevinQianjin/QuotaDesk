using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace QuotaDesk
{
    // One compact shortcut on the workbench. Always keep the path tail readable.
    internal sealed class FolderShortcut : Button
    {
        private string fullPath,caption;
        private readonly ToolTip tip=new ToolTip{AutoPopDelay=16000};
        internal FolderShortcut()
        {
            Name="StorageShortcut";Text="儲存位置";AccessibleName="查看本機儲存位置";
            Font=Ui.Small;Cursor=Cursors.Hand;DoubleBuffered=true;
            SetStyle(ControlStyles.ResizeRedraw|ControlStyles.UserPaint,true);
        }
        internal void SetFolder(string value,bool standard)
        {
            string title=standard?"工作台專用資料夾":Path.GetFileName(value.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar));
            if(fullPath==value && caption==title)return;
            caption=title;
            fullPath=value;AccessibleDescription=value;
            tip.SetToolTip(this,"儲存位置"+Environment.NewLine+value);Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            if(Width<6 || Height<6)return;
            var g=e.Graphics;
            if(!GlassMaterial.Slice(g,this))g.Clear(Ui.BackgroundOf(this));
            bool hover=ClientRectangle.Contains(PointToClient(Cursor.Position));
            var ink=hover?Ui.Pine:Ui.Muted;int unit=Math.Max(2,Font.Height/7);
            int pad=unit*4;
            var label=string.IsNullOrEmpty(caption)?Text:Text+"   ·   "+caption;
            var flags=TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter;
            int max=Math.Max(1,Width-2*pad-11*unit);
            if(max<Font.Height*13)label=Text;
            int w=Math.Min(max,TextRenderer.MeasureText(g,label,Font,Size.Empty,flags).Width+3);
            int x=Width-w-pad-10*unit,y=(Height-6*unit)/2;
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using(var pen=new Pen(ink,Math.Max(1.25f,unit*.58f))){
                g.DrawPolygon(pen,new[]{new Point(x,y),new Point(x+3*unit,y),new Point(x+4*unit,y+unit),
                    new Point(x+8*unit,y+unit),new Point(x+8*unit,y+6*unit),new Point(x,y+6*unit)});
            }
            var box=new Rectangle(x+10*unit,0,w,Height);
            TextRenderer.DrawText(g,label,Font,box,ink,flags|TextFormatFlags.EndEllipsis);
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,box);
        }
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);Invalidate();}
        protected override void Dispose(bool disposing){if(disposing)tip.Dispose();base.Dispose(disposing);}
    }

    // Nothing is created by inspecting a location. OutputFolder can differ from the CLI's WorkFolder.
    internal sealed class LocalLocations : Form
    {
        private sealed class Place
        {
            internal string Title,Value,Note;
            internal bool Directory;
            public override string ToString(){return Title;}
        }
        private readonly List<Place> entries=new List<Place>();
        private readonly ListBox list=new ListBox{Name="PlaceList",Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,IntegralHeight=false,
            BackColor=Ui.Card,ForeColor=Ui.Ink,Font=Ui.Body,DrawMode=DrawMode.OwnerDrawFixed,AccessibleName="資料種類"};
        private readonly RichTextBox path=PathField("FullLocation");
        internal static RichTextBox PathField(string name)
        {
            return new RichTextBox{Name=name,ReadOnly=true,BorderStyle=BorderStyle.None,Font=Ui.Body,Dock=DockStyle.Fill,
                DetectUrls=false,WordWrap=true,ScrollBars=RichTextBoxScrollBars.Vertical,BackColor=Ui.Card,ForeColor=Ui.Ink,AccessibleName="完整本機路徑"};
        }
        private void Add(string title,string value,string note,bool directory=true)
        {
            if(string.IsNullOrWhiteSpace(value))return;
            entries.Add(new Place{Title=title,Value=Path.GetFullPath(value),Note=note,Directory=directory});
        }
        internal LocalLocations(RecordStore settings,RelayController hub=null,RelayProject project=null,string selected=null)
        {
            Name="LocalLocations";FormBorderStyle=FormBorderStyle.Sizable;
            var grid=QuotaToolUi.Layout(this,"本機儲存位置",new Size(780,482),58,-1,40,54);
            MinimumSize=new Size(510,376);
            string workspace=hub!=null?hub.Store.Home:settings.Sidecar("workspace");
            if(project!=null && hub!=null){
                Add("所選文件",selected,"這是這份成果實際存放的位置。重新命名或另存後，請以文件清單為準。",false);
                string work=project.WorkFolder??hub.Documents.WorkFolder(project,false);
                string output=project.OutputFolder??work;
                Add("新文件儲存位置",output,"這是建立新文件時的預設資料夾。另存新檔時可自行指定位置。");
                Add("模型工作資料夾",work,"模型在這裡工作。成員是否有寫入權限取決於本輪分工與確認內容。");
                string job=hub.Store.JobDir(project.Job);
                Add("專案記憶",Path.Combine(job,TaskCardRecords.Record),"任務卡和專案記憶由 Windows 使用者帳戶加密。請從記憶中心管理。",false);
                Add("工作記錄與暫存",job,"此專案的長回覆、工作副本和用量紀錄。請使用程式內的清理功能。");
            }else Add("預設成果資料夾",Path.Combine(workspace,"work-files"),"每個專案有獨立子資料夾。自訂資料夾或另存的文件請到該工作的成果庫查看。");
            if(settings!=null){
                Add("額度與設定",settings.FilePath,"額度、顯示設定和連線識別碼。API 金鑰由 Windows 認證管理員保管。",false);
                Add("額度回放",settings.Sidecar("history"),"本機額度歷史，啟用回放並收到資料後才會建立。");
                Add("開工提醒",settings.Sidecar("work.json"),"目前的開工模式與提醒設定。",false);
            }
            Add("個人偏好與模板",Path.Combine(workspace,PersonalBook.FileName),"個人偏好和已儲存的團隊模板。請在程式內調整。",false);
            Add("工作索引",Path.Combine(workspace,"projects.json"),"工作清單與已登記的文件路徑。請勿手動編輯。",false);
            var heading=Ui.Label("本機儲存位置"+(project==null?"":"   ·   "+project.Name),Ui.Heading,Ui.Ink);
            heading.AutoEllipsis=true;grid.Controls.Add(heading,0,0);
            var content=Ui.Table(2,1);Ui.Row(content,-1);Ui.Col(content,-34);Ui.Col(content,-66);grid.Controls.Add(content,0,1);
            var left=new Surface{Padding=new Padding(9,12,9,12),Margin=new Padding(0,0,10,0)};
            var right=new Surface{Padding=new Padding(18,12,18,16)};
            left.Controls.Add(list);content.Controls.Add(left,0,0);content.Controls.Add(right,1,0);
            list.ItemHeight=Ui.Body.Height+16;list.DrawItem+=Draw;
            var info=Ui.Table(1,3);Ui.Col(info,-1);Ui.Row(info,42);Ui.Row(info,-48);Ui.Row(info,-52);right.Controls.Add(info);
            var kind=Ui.Label("",Ui.Bold,Ui.Pine);kind.AutoEllipsis=true;info.Controls.Add(kind,0,0);
            info.Controls.Add(path,0,1);
            var note=PathField("LocationHelp");note.Font=Ui.Small;info.Controls.Add(note,0,2);
            var feedback=Ui.Label("",Ui.Small,Ui.Muted);feedback.AutoEllipsis=true;grid.Controls.Add(feedback,0,2);
            var actions=new CommandStrip{Name="LocationActions"};grid.Controls.Add(actions,0,3);
            Action<Action> guard=action=>{try{action();}catch(Exception error){feedback.Text=RelayFiles.Scrub(error.Message);}};
            var show=WorkspaceFileUi.Button("ShowLocation","檔案總管中顯示",false,()=>guard(()=>{
                var place=entries[list.SelectedIndex];
                if(place.Directory)WorkspaceDocuments.OpenFolder(place.Value);
                else if(place.Value==selected)WorkspaceDocuments.Reveal(place.Value);
                else WorkspaceDocuments.OpenFolder(Path.GetDirectoryName(place.Value));
            }));
            actions.Add(show);
            actions.Add(WorkspaceFileUi.Button("CopyLocation","複製路徑",false,()=>guard(()=>{Clipboard.SetText(entries[list.SelectedIndex].Value);feedback.Text="已複製完整路徑";})));
            var done=WorkspaceFileUi.Button("LocationDone","完成",true,Close);actions.Add(done,92,false,true);CancelButton=done;
            list.SelectedIndexChanged+=(s,e)=>{
                if(list.SelectedIndex<0)return;
                var place=entries[list.SelectedIndex];
                kind.Text=place.Title;path.Text=place.Value;note.Text=place.Note;
                bool exists=place.Directory?Directory.Exists(place.Value):File.Exists(place.Value);
                show.Enabled=exists;
                feedback.Text=exists?(place.Directory?"資料夾  ·  可直接開啟":"檔案  ·  可顯示所在位置"):"目前找不到這個位置，可能尚未建立、已移動或無法存取。";
            };
            list.Items.AddRange(entries.ToArray());list.SelectedIndex=0;
            Action fit=()=>{
                if(!IsHandleCreated || actions.Width<1)return;
                grid.RowStyles[3].Height=actions.RequiredHeight(actions.Width)+10;
                grid.RowStyles[0].Height=Ui.Heading.Height+26;
                grid.RowStyles[2].Height=Ui.Small.Height+18;
                info.RowStyles[0].Height=Ui.Bold.Height+18;
            };
            Shown+=(s,e)=>{path.BackColor=note.BackColor=Ui.Card;path.ForeColor=Ui.Ink;fit();list.Focus();};
            actions.SizeChanged+=(s,e)=>fit();
        }
        private void Draw(object sender,DrawItemEventArgs e)
        {
            if(e.Index<0 || e.Index>=entries.Count)return;
            bool selected=(e.State&DrawItemState.Selected)!=0;
            var box=Rectangle.Inflate(e.Bounds,-2,-2);
            using(var fill=new SolidBrush(selected?Ui.ColorPair(0xE6F0FF,0x263D5B):Ui.Card))
            using(var outline=Ui.Rounded(box,9))e.Graphics.FillPath(fill,outline);
            TextRenderer.DrawText(e.Graphics,entries[e.Index].Title,selected?Ui.Bold:Ui.Body,Rectangle.Inflate(box,-8,0),
                selected?Ui.Pine:Ui.Ink,TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
        }
    }
}
