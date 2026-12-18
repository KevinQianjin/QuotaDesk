using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    // The menu and keyboard search use the same enabled commands and handlers.
    internal sealed class CommandCenter : Form
    {
        private sealed class Option
        {
            internal ToolStripMenuItem Item;
            internal string Section,Caption;
            public override string ToString(){return Caption+"   ·   "+Section;}
        }
        private readonly ListBox list=new ListBox{Name="CommandResults",Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,
            IntegralHeight=false,DrawMode=DrawMode.OwnerDrawFixed,BackColor=Ui.Card,ForeColor=Ui.Ink,Font=Ui.Body};
        private readonly TextBox query=new TextBox{Name="CommandQuery",Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,
            BackColor=Ui.Card,ForeColor=Ui.Ink,Font=Ui.Heading,AccessibleName=Loc.T("搜尋功能")};
        private readonly List<Option> options=new List<Option>();
        private readonly Label hint=Ui.Label("",Ui.Small,Ui.Muted);

        internal static IEnumerable<ToolStripMenuItem> Commands(ToolStripItemCollection items)
        {
            foreach(var node in items.OfType<ToolStripMenuItem>()){
                if(node.HasDropDownItems){foreach(var item in Commands(node.DropDownItems))yield return item;}
                else yield return node;
            }
        }
        internal static void Open(Form owner,ContextMenuStrip menu)
        {
#if LIQUID
            if(GlassMaterial.ModernShell && GlassPanel.Root!=null){
                GlassActions.Open(owner,menu,Loc.English?"Workspace commands":"工作台功能");return;
            }
#endif
            using(var window=new CommandCenter(menu)){
                if(window.ShowDialog(owner)!=DialogResult.OK || owner.IsDisposed)return;
                var selected=window.list.SelectedItem as Option;
                if(selected!=null && !selected.Item.IsDisposed && selected.Item.Enabled)selected.Item.PerformClick();
            }
        }
        private CommandCenter(ContextMenuStrip menu)
        {
            Name="CommandCenter";
            var grid=QuotaToolUi.Layout(this,Loc.T("搜尋功能   ·   Ctrl + K"),new Size(630,478),64,-1,44);
            var top=new Surface{CornerRadius=16,Padding=new Padding(17,11,17,5)};
            var results=new Surface{CornerRadius=16,Padding=new Padding(8)};
            top.Controls.Add(query);results.Controls.Add(list);
            grid.Controls.Add(top,0,0);grid.Controls.Add(results,0,1);grid.Controls.Add(hint,0,2);
            list.ItemHeight=Ui.Body.Height+24;list.DrawItem+=PaintItem;
            foreach(var section in menu.Items.OfType<ToolStripMenuItem>()){
                foreach(var item in Commands(section.DropDownItems)){
                    if(!item.Enabled || item.Name=="SearchCommands")continue;
                    var parent=item.OwnerItem;
                    string category=section.Text+(parent!=null && parent!=section?" · "+parent.Text:"");
                    options.Add(new Option{Section=category,Caption=item.Text.TrimEnd('…'),Item=item});
                }
            }
            query.TextChanged+=(s,e)=>Filter();
            list.DoubleClick+=(s,e)=>Choose();
            Shown+=(s,e)=>query.Focus();
            Filter();
        }
        private void Filter()
        {
            var terms=query.Text.Trim().Split(new[]{' ','　'},StringSplitOptions.RemoveEmptyEntries);
            list.BeginUpdate();list.Items.Clear();
            foreach(var option in options){
                string key=option+" "+option.Item.Name+" "+option.Item.ToolTipText;
                if(terms.All(t=>key.IndexOf(t,StringComparison.OrdinalIgnoreCase)>=0))list.Items.Add(option);
            }
            if(list.Items.Count!=0)list.SelectedIndex=0;
            list.EndUpdate();
            hint.Text=list.Items.Count==0?Loc.T("找不到這個功能。試試「角色」、「額度」或「記憶」。"):Loc.T("↑ ↓ 選擇     Enter 開啟     Esc 關閉");
        }
        private void PaintItem(object sender,DrawItemEventArgs e)
        {
            if(e.Index<0 || e.Index>=list.Items.Count)return;
            var entry=(Option)list.Items[e.Index];var r=Rectangle.Inflate(e.Bounds,-3,-2);
            bool active=(e.State&DrawItemState.Selected)!=0;
            using(var paint=new SolidBrush(active?Ui.ColorPair(0xE4EEFC,0x273F5B):Ui.Card))
            using(var path=Ui.Rounded(r,10))e.Graphics.FillPath(paint,path);
            var flags=TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix;
            int right=Math.Min(r.Width*2/5,TextRenderer.MeasureText(entry.Section,Ui.Small).Width+12);
            TextRenderer.DrawText(e.Graphics,(entry.Item.Checked?"✓  ":"")+entry.Caption,Ui.Body,new Rectangle(r.Left+12,r.Top,Math.Max(1,r.Width-34-right),r.Height),active?Ui.Pine:Ui.Ink,flags);
            TextRenderer.DrawText(e.Graphics,entry.Section,Ui.Small,new Rectangle(r.Right-right-12,r.Top,right,r.Height),Ui.Muted,flags|TextFormatFlags.Right);
        }
        private void Choose(){if(list.SelectedIndex>=0)DialogResult=DialogResult.OK;}
        protected override bool ProcessCmdKey(ref Message msg,Keys keys)
        {
            if(keys==Keys.Escape){Close();return true;}
            if(keys==Keys.Enter){Choose();return true;}
            if(keys==Keys.Up || keys==Keys.Down){
                if(list.Items.Count>0)list.SelectedIndex=Math.Max(0,Math.Min(list.Items.Count-1,list.SelectedIndex+(keys==Keys.Down?1:-1)));
                return true;
            }
            return base.ProcessCmdKey(ref msg,keys);
        }
    }
}
