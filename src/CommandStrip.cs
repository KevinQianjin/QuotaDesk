using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    // WinForms buttons draw single-line captions. Wrap whole commands, using the same font and
    // device context that paints them, instead of squeezing their text into fixed table columns.
    internal sealed class CommandStrip : Panel
    {
        private sealed class Slot
        {
            internal Control Control;
            internal int Minimum,Width;
            internal bool Grow,End;
        }
        private readonly List<Slot> slots=new List<Slot>();
        private bool arranging;
        internal event Action MetricsChanged;
        internal CommandStrip(){DoubleBuffered=true;Dock=DockStyle.Fill;Margin=Padding.Empty;BackColor=Color.Transparent;}
        internal void Add(Control control,int minimum=0,bool grow=false,bool end=false)
        {
            slots.Add(new Slot{Control=control,Minimum=minimum,Grow=grow,End=end});
            control.Dock=DockStyle.None;control.Anchor=AnchorStyles.Top|AnchorStyles.Left;control.AutoSize=false;
            control.Margin=Padding.Empty;Controls.Add(control);
            control.TextChanged+=(s,e)=>Changed();control.FontChanged+=(s,e)=>Changed();control.VisibleChanged+=(s,e)=>Changed();
        }
        private void Changed(){if(IsDisposed || Disposing)return;PerformLayout();if(MetricsChanged!=null)MetricsChanged();}
        internal static int TextWidth(Graphics g,string label,Font font)
        {return TextRenderer.MeasureText(g,label??"",font,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix).Width;}
        private static int LabelWidth(Graphics g,Control c,int pad)
        {
            var check=c as CheckBox;if(check!=null)return Math.Max(check.GetPreferredSize(Size.Empty).Width,TextWidth(g,check.Text,check.Font)+2*pad);
            var segments=c as SegmentedBar;
            if(segments!=null)return 8+segments.Controls.Count*segments.Controls.Cast<Control>().Max(v=>TextWidth(g,v.Text,v.Font)+pad);
            var combo=c as ComboBox;
            if(combo!=null)return (combo.Items.Count==0?TextWidth(g,combo.Text,combo.Font):combo.Items.Cast<object>().Max(v=>TextWidth(g,combo.GetItemText(v),combo.Font)))+SystemInformation.VerticalScrollBarWidth+pad;
            return TextWidth(g,c.Text,c.Font)+pad;
        }
        internal int RequiredHeight(int width){return Arrange(Math.Max(1,width),false);}
        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);if(IsHandleCreated && !arranging && slots!=null && ClientSize.Width>0)Arrange(ClientSize.Width,true);
        }
        private int Arrange(int width,bool place)
        {
            if(arranging)return Height;
            arranging=true;
            try{
                using(var g=CreateGraphics()){
                    float scale=g.DpiX/96f;int gap=Math.Max(4,(int)Math.Ceiling((width>760*scale?9:6)*scale)),pad=(int)Math.Ceiling((width>760*scale?22:18)*scale);
                    int line=(int)Math.Ceiling((width>760*scale?37:33)*scale),y=0,used=0;
                    var row=new List<Slot>();
                    foreach(var slot in slots.Where(s=>s.Control.Visible)){
                        var c=slot.Control;int min=(int)Math.Ceiling(slot.Minimum*scale);var combo=c as ComboBox;
                        line=Math.Max(line,Math.Max(TextRenderer.MeasureText(g,"額Ag",c.Font).Height+gap*2,combo==null?0:combo.PreferredHeight+2));
                        slot.Width=Math.Min(width,Math.Max(min,LabelWidth(g,c,pad)));
                    }
                    foreach(var slot in slots.Where(s=>s.Control.Visible)){
                        int next=used+(row.Count==0?0:gap)+slot.Width;
                        if(row.Count>0 && next>width){
                            if(place)Place(row,width-used,y,line,gap);
                            row.Clear();used=0;y+=line+gap;
                        }
                        used+=(row.Count==0?0:gap)+slot.Width;row.Add(slot);
                    }
                    if(place)Place(row,width-used,y,line,gap);
                    return row.Count==0?0:y+line;
                }
            }finally{arranging=false;}
        }
        private static void Place(List<Slot> row,int extra,int y,int height,int gap)
        {
            int x=0;bool expanded=false;int remaining=row.Count(s=>s.Grow);bool grows=remaining>0;
            foreach(var slot in row){
                int w=slot.Width;
                if(slot.Grow){int share=extra/remaining;w+=share;extra-=share;remaining--;}
                else if(!grows && !expanded && slot.End){x+=extra;expanded=true;}
                var combo=slot.Control as ComboBox;int h=combo==null?height:combo.PreferredHeight;
                var bounds=new Rectangle(x,y+(height-h)/2,w,h);
                if(slot.Control.Bounds!=bounds)slot.Control.Bounds=bounds;
                x+=w+gap;
            }
        }
    }
}
