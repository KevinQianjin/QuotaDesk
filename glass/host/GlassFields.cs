using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace QuotaDesk
{
    // A dialog keeps its validation, local data and event handlers. Only visible,
    // supported controls get opaque, dialog-local IDs. Commands never name methods.
    internal sealed class GlassFields : IGlassPanel
    {
        private readonly Form form;
        private readonly Dictionary<Control,string> keys=new Dictionary<Control,string>();
        private readonly Dictionary<string,Control> visible=new Dictionary<string,Control>();
        private readonly Dictionary<Control,Control> mounted=new Dictionary<Control,Control>();
        private int next;
        internal static IGlassPanel TryCreate(Form owner){return new GlassFields(owner);}
        internal GlassFields(Form owner){form=owner;}
        private static bool Native(Control control)
        {
            var text=control as TextBox;
            return (text!=null && (text.UseSystemPasswordChar || text.PasswordChar!='\0')) ||
                control is DataGridView || control is TreeView || control is ReplayPlot ||
                control is TypefacePreview || control is PictureBox || control is ScholarStage ||
                control is System.Windows.Forms.WebBrowser;
        }
        private sealed class Field
        {
            public string id{get;set;}
            public string type{get;set;}
            public string text{get;set;}
            public string label{get;set;}
            public bool disabled{get;set;}
            public bool primary{get;set;}
            public bool on{get;set;}
            public int index{get;set;}
            public int max{get;set;}
            public string[] items{get;set;}
            public int[] selected{get;set;}
            public int[] checks{get;set;}
            public List<Field> children{get;set;}
        }

        private IEnumerable<Control> Children(Control c)
        {
            var list=c.Controls.Cast<Control>().Where(v=>!(v is GlassBrowser) && !(v is GlassPanel.Loading) && !mounted.ContainsValue(v));
            var grid=c as TableLayoutPanel;
            if(grid!=null)return list.OrderBy(v=>grid.GetRow(v)).ThenBy(v=>grid.GetColumn(v));
            return list.OrderBy(v=>v.Top).ThenBy(v=>v.Left);
        }
        private Field FieldOf(Control source)
        {
            if(!source.Visible || source.IsDisposed)return null;
            Control c;
            if(!mounted.TryGetValue(source,out c))c=source;
            if(c.IsDisposed)return null;
            string key;
            if(!keys.TryGetValue(c,out key))keys[c]=key=(++next).ToString(CultureInfo.InvariantCulture);
            visible[key]=c;
            var f=new Field{id=key,label=c.AccessibleName??"",disabled=!source.Enabled || !c.Enabled};
            if(Native(c)){
                // The original password HWND stays native. Never copy its value
                // or masked text into the renderer or a diagnostic message.
                f.type="native";f.max=c is TextBox?42:c is PictureBox?56:c is TypefacePreview?76:248;return f;
            }
            var text=c as TextBoxBase;
            var check=c as CheckBox;
            var radio=c as RadioButton;
            var combo=c as ComboBox;
            var list=c as ListBox;
            var details=c as ListView;
            var date=c as DateTimePicker;
            var number=c as NumericUpDown;
            var bar=c as TrackBar;
            var tabs=c as TabControl;
            if(c is LinkLabel || c is Button || c is Label && c.Cursor==Cursors.Hand){
                f.type="button";f.text=String.IsNullOrEmpty(c.Text)?c.AccessibleName??c.Name:c.Text;
                f.primary=c==form.AcceptButton as Control || c.BackColor==Ui.Pine;
            }else if(c is Label){
                if(String.IsNullOrWhiteSpace(c.Text))return null;
                f.type=c.Font.Bold?"heading":"label";f.text=c.Text;
            }else if(check!=null || radio!=null){
                f.type=check!=null?"switch":"option";f.text=c.Text;
                f.on=check!=null?check.Checked:radio.Checked;
            }else if(combo!=null){
                f.type=combo.DropDownStyle==ComboBoxStyle.DropDownList?"choice":"combo";f.text=combo.Text;
                f.items=combo.Items.Cast<object>().Select(combo.GetItemText).ToArray();f.index=combo.SelectedIndex;
            }else if(text!=null){
                f.type=text.ReadOnly?"read":text.Multiline?"area":"input";f.max=text.MaxLength;f.text=text.Text;
            }else if(number!=null || bar!=null){
                f.type=bar==null?"number":"range";
                f.text=bar==null?number.Value.ToString(CultureInfo.InvariantCulture):bar.Value.ToString();
                f.items=bar==null?new[]{number.Minimum,number.Maximum,number.Increment}.Select(n=>n.ToString(CultureInfo.InvariantCulture)).ToArray():
                    new[]{bar.Minimum.ToString(),bar.Maximum.ToString(),"1"};
            }else if(date!=null){
                f.type="date";f.text=date.Value.ToString("yyyy-MM-dd'T'HH:mm",CultureInfo.InvariantCulture);
            }else if(list!=null){
                f.type=form is CommandCenter?"commands":"list";
                f.items=list.Items.Cast<object>().Select(list.GetItemText).ToArray();
                f.selected=list.SelectedIndices.Cast<int>().ToArray();
                var checkedList=list as CheckedListBox;
                if(checkedList!=null)f.checks=checkedList.CheckedIndices.Cast<int>().ToArray();
            }else if(details!=null){
                f.type="list";
                f.items=details.Items.Cast<ListViewItem>().Select(row=>String.Join("   ·   ",row.SubItems.Cast<ListViewItem.ListViewSubItem>().Select(i=>i.Text))).ToArray();
                f.selected=details.SelectedIndices.Cast<int>().ToArray();
                if(details.CheckBoxes)f.checks=details.CheckedIndices.Cast<int>().ToArray();
            }else if(tabs!=null){
                f.type="tabs";f.index=tabs.SelectedIndex;f.items=tabs.TabPages.Cast<TabPage>().Select(i=>i.Text).ToArray();
                f.children=tabs.SelectedTab==null?new List<Field>():Children(tabs.SelectedTab).Select(FieldOf).Where(v=>v!=null).ToList();
            }else if(c is ProgressBar){
                f.type="label";var progress=(ProgressBar)c;f.text=progress.Value+" / "+progress.Maximum;
            }else{
                f.type=c is CommandStrip || c is FlowLayoutPanel || c is SegmentedBar?"line":c is Surface?"card":"group";
                f.children=Children(c).Select(FieldOf).Where(v=>v!=null).ToList();
                if(f.children.Count==0)return null;
                if(f.type=="group" && f.children.Count==1)return f.children[0];
                if(f.children.All(v=>v.type=="button" || v.type=="option"))f.type="line";
            }
            return f;
        }
        public object ReadPanel()
        {
            visible.Clear();
            foreach(var old in keys.Keys.Where(c=>c.IsDisposed).ToArray())keys.Remove(old);
            var nodes=Children(form).Select(FieldOf).Where(f=>f!=null).ToList();
            foreach(var pair in mounted)if(!pair.Value.IsDisposed && !pair.Key.Visible)pair.Value.Hide();
            return new{kind="fields",fields=nodes};
        }
        // The control is retained by the form and participates in normal native
        // focus, validation and disposal. Only its placeholder crosses the bridge.
        private void Place(Control c,PanelInput a)
        {
            if(!Native(c))return;
            if(!mounted.ContainsValue(c)){
                var parent=c.Parent;
                var proxy=new Panel{Dock=c.Dock,Bounds=c.Bounds,Margin=c.Margin,TabIndex=c.TabIndex,Enabled=c.Enabled};
                var grid=parent as TableLayoutPanel;
                var pos=grid==null?new TableLayoutPanelCellPosition():grid.GetPositionFromControl(c);
                int index=parent.Controls.GetChildIndex(c);
                int columns=grid==null?1:grid.GetColumnSpan(c),rows=grid==null?1:grid.GetRowSpan(c);
                parent.Controls.Remove(c);
                if(grid!=null && pos.Column>=0 && pos.Row>=0){
                    grid.Controls.Add(proxy,pos.Column,pos.Row);
                    grid.SetColumnSpan(proxy,columns);grid.SetRowSpan(proxy,rows);
                }else parent.Controls.Add(proxy);
                parent.Controls.SetChildIndex(proxy,index);
                mounted[proxy]=c;
                c.Dock=DockStyle.None;c.Anchor=AnchorStyles.Top|AnchorStyles.Left;form.Controls.Add(c);
            }
            if(a.w<=0 || a.h<=0 || a.w>16000 || a.h>16000){c.Hide();return;}
            var box=new Rectangle(a.x,a.y,a.w,a.h);
            var clip=Rectangle.Intersect(form.ClientRectangle,Rectangle.FromLTRB(a.x,Math.Max(a.y,a.top),box.Right,Math.Min(box.Bottom,a.bottom)));
            if(clip.Width<1 || clip.Height<1){c.Hide();return;}
            clip.Offset(-box.X,-box.Y);
            c.Bounds=box;
            var old=c.Region;c.Region=new Region(clip);if(old!=null)old.Dispose();
            c.Show();c.BringToFront();
        }
        internal void RaiseNative()
        {
            foreach(var c in mounted.Values)if(!c.IsDisposed && c.Visible)c.BringToFront();
        }
        internal void Restore()
        {
            foreach(var pair in mounted){
                var placeholder=pair.Key;var c=pair.Value;
                var parent=placeholder.Parent;
                if(placeholder.IsDisposed || c.IsDisposed || parent==null || parent.IsDisposed)continue;
                var grid=parent as TableLayoutPanel;
                var pos=grid==null?new TableLayoutPanelCellPosition():grid.GetPositionFromControl(placeholder);
                int index=parent.Controls.GetChildIndex(placeholder);
                int columns=grid==null?1:grid.GetColumnSpan(placeholder),rows=grid==null?1:grid.GetRowSpan(placeholder);
                parent.Controls.Remove(placeholder);
                form.Controls.Remove(c);
                var old=c.Region;c.Region=null;if(old!=null)old.Dispose();
                c.Bounds=placeholder.Bounds;c.Dock=placeholder.Dock;
                if(grid!=null && pos.Row>=0 && pos.Column>=0){
                    grid.Controls.Add(c,pos.Column,pos.Row);
                    grid.SetColumnSpan(c,columns);grid.SetRowSpan(c,rows);
                }else parent.Controls.Add(c);
                parent.Controls.SetChildIndex(c,index);c.Show();
                placeholder.Dispose();
            }
            mounted.Clear();
        }
        private static void Raise(Control c,string name)
        {
            var method=c.GetType().GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic,null,new[]{typeof(EventArgs)},null);
            if(method!=null)method.Invoke(c,new object[]{EventArgs.Empty});
        }
        public void HandlePanel(string action,PanelInput a)
        {
            Control c;
            if(a.id==null || !visible.TryGetValue(a.id,out c) || c.IsDisposed)return;
            if(action=="place"){Place(c,a);return;}
            if(!c.Visible || !c.Enabled || Native(c))return;
            var list=c as ListBox;var details=c as ListView;var combo=c as ComboBox;
            var text=c as TextBoxBase;var numeric=c as NumericUpDown;var bar=c as TrackBar;
            int i=a.index;
            switch(action){
                case "click":
                    if(c is IButtonControl)((IButtonControl)c).PerformClick();
                    else if(c is Label && c.Cursor==Cursors.Hand)Raise(c,"OnClick");
                    break;
                case "toggle":
                    if(c is CheckBox)((CheckBox)c).Checked=a.on;
                    else if(c is RadioButton)((RadioButton)c).Checked=true;
                    break;
                case "pick":
                    if(combo!=null && i>=0 && i<combo.Items.Count){
                        combo.SelectedIndex=i;Raise(c,"OnSelectionChangeCommitted");
                    }else if(c is TabControl && i>=0 && i<((TabControl)c).TabCount)((TabControl)c).SelectedIndex=i;
                    break;
                case "select":case "activate":case "check":
                    if(list!=null && i>=0 && i<list.Items.Count){
                        if(action=="check" && c is CheckedListBox)((CheckedListBox)c).SetItemChecked(i,a.on);
                        else if(list.SelectionMode!=SelectionMode.None){
                            if(list.SelectionMode==SelectionMode.One || action=="activate")list.SelectedIndex=i;
                            else list.SetSelected(i,!list.GetSelected(i));
                        }
                    }else if(details!=null && i>=0 && i<details.Items.Count){
                        if(action=="check" && details.CheckBoxes)details.Items[i].Checked=a.on;
                        else{
                            if(!details.MultiSelect || !a.on)details.SelectedIndices.Clear();
                            details.Items[i].Selected=true;
                        }
                    }else return;
                    if(action=="activate")Raise(c,"OnDoubleClick");
                    break;
                case "edit":
                    if(a.text==null)return;
                    if(text!=null && !text.ReadOnly && (text.MaxLength==0 || a.text.Length<=text.MaxLength))text.Text=a.text;
                    else if(combo!=null && combo.DropDownStyle!=ComboBoxStyle.DropDownList && (combo.MaxLength==0 || a.text.Length<=combo.MaxLength))combo.Text=a.text;
                    else if(numeric!=null){
                        decimal v;if(decimal.TryParse(a.text,NumberStyles.Number,CultureInfo.InvariantCulture,out v))numeric.Value=Math.Max(numeric.Minimum,Math.Min(v,numeric.Maximum));
                    }else if(bar!=null){
                        int v;if(int.TryParse(a.text,out v))bar.Value=Math.Max(bar.Minimum,Math.Min(v,bar.Maximum));
                    }else if(c is DateTimePicker){
                        DateTime v;if(DateTime.TryParseExact(a.text,"yyyy-MM-dd'T'HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out v))((DateTimePicker)c).Value=v;
                    }
                    break;
            }
        }
    }
}
