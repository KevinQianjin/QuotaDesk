using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    // The IDs live for one menu. Selecting an item reuses the original handler
    // and its permission checks, after the modal event loop has finished.
    internal sealed class GlassActions : Form, IGlassPanel
    {
        private readonly List<ToolStripMenuItem> items=new List<ToolStripMenuItem>();
        private readonly List<string> sections=new List<string>();
        private ToolStripMenuItem selected;
        internal Size PreferredExtent {get{return items.Count>8?new Size(560,560):new Size(420,Math.Min(560,Math.Max(235,138+items.Count*56)));}}
        private void Collect(ToolStripItemCollection list,string section)
        {
            foreach(var item in list.OfType<ToolStripMenuItem>()){
                if(item.IsDisposed || !item.Available || item.Name=="SearchCommands")continue;
                if(item.HasDropDownItems)
                    Collect(item.DropDownItems,section.Length==0?item.Text:section+" · "+item.Text);
                else{items.Add(item);sections.Add(section);}
            }
        }
        internal GlassActions(string title,ContextMenuStrip menu)
        {
            Collect(menu.Items,"");
            int length=items.Count;
            Ui.ConfigureForm(this,title,PreferredExtent);
            MinimizeBox=MaximizeBox=false;
            StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;
            // Keep the menu usable if the local web runtime cannot initialize.
            var list=new ListBox{Dock=DockStyle.Fill,HorizontalScrollbar=true};
            for(int i=0;i<length;i++)list.Items.Add(items[i].Text+(sections[i]==""?"":" · "+sections[i]));
            list.DoubleClick+=(s,e)=>SelectItem(list.SelectedIndex);
            Controls.Add(list);
        }
        internal static void Open(Control owner,ContextMenuStrip menu,string title)
        {
            ToolStripMenuItem item;
            using(var window=new GlassActions(title,menu)){
                if(window.items.Count==0 || window.ShowDialog(owner.FindForm()??owner)!=DialogResult.OK)return;
                item=window.selected;
            }
            if(!owner.IsDisposed && item!=null && !item.IsDisposed && item.Available && item.Enabled)item.PerformClick();
        }
        private void SelectItem(int i)
        {
            if(i<0 || i>=items.Count || items[i].IsDisposed || !items[i].Available || !items[i].Enabled)return;
            selected=items[i];DialogResult=DialogResult.OK;
        }
        object IGlassPanel.ReadPanel()
        {
            return new{kind="actions",entries=items.Select((item,i)=>new{
                index=i,command=item.Name,label=item.Text,section=sections[i],hint=item.ToolTipText??"",
                disabled=item.IsDisposed || !item.Enabled || !item.Available,tick=item.Checked
            }).ToArray()};
        }
        void IGlassPanel.HandlePanel(string action,PanelInput args)
        {if(action=="pick")SelectItem(args.index);}
    }
}
