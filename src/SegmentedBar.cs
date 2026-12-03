using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class SegmentedBar : Panel
    {
        private sealed class Option : RadioButton
        {
            internal Option(string value)
            {
                Text=AccessibleName=value;AutoSize=false;Font=Ui.Bold;Margin=Padding.Empty;
                Cursor=Cursors.Hand;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;if(!((SegmentedBar)Parent).PaintRail(g,this))g.Clear(Parent.BackColor);
                var r=new Rectangle(1,1,Math.Max(1,Width-3),Math.Max(1,Height-3));
                if(Checked)
                {
                    using(var path=Ui.Rounded(r,Math.Min(12,r.Height/2)))
                    using(var fill=new SolidBrush(SystemInformation.HighContrast?SystemColors.Highlight:Ui.Card))
                    using(var edge=new Pen(Ui.Line)){g.FillPath(fill,path);g.DrawPath(edge,path);}
                }
                var color=Checked && SystemInformation.HighContrast?SystemColors.HighlightText:Enabled?(Checked?Ui.Ink:Ui.Muted):SystemColors.GrayText;
                TextRenderer.DrawText(g,Text,Font,ClientRectangle,color,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
                if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(r,-4,-4),color,Parent.BackColor);
            }
        }
        private readonly Option[] options;
        internal event Action Changed;
        internal int SelectedIndex
        {
            get{return Array.FindIndex(options,b=>b.Checked);}
            set{if(value>=0 && value<options.Length)options[value].Checked=true;}
        }
        internal SegmentedBar(string name,params string[] labels)
        {
            Name=name;AccessibleRole=AccessibleRole.Grouping;Dock=DockStyle.Fill;DoubleBuffered=true;Margin=new Padding(0,4,0,4);
            BackColor=Ui.Pale;options=new Option[labels.Length];
            for(int i=0;i<labels.Length;i++)
            {
                var item=new Option(labels[i]){Name=name+i};options[i]=item;Controls.Add(item);
                item.CheckedChanged+=(s,e)=>{item.Invalidate();if(item.Checked && Changed!=null)Changed();};
            }
            SelectedIndex=0;
        }
        private bool PaintRail(Graphics g,Control target)
        {
            if(Width<6 || Height<6 || !GlassMaterial.Background(g,target))return false;
            var state=g.Save();if(target!=this)g.TranslateTransform(-target.Left,-target.Top);
            g.SmoothingMode=SmoothingMode.AntiAlias;GlassMaterial.Sheet(g,new RectangleF(.8f,.8f,Width-1.6f,Height-2.4f),Math.Min(15,Height/2));
            g.Restore(state);return true;
        }
        protected override void OnPaintBackground(PaintEventArgs e){if(!PaintRail(e.Graphics,this))base.OnPaintBackground(e);}
        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);if(options==null || options.Length==0)return;
            for(int i=0;i<options.Length;i++)if(options[i]!=null)
            {
                int a=3+(Width-6)*i/options.Length,b=3+(Width-6)*(i+1)/options.Length;
                options[i].SetBounds(a,2,Math.Max(1,b-a),Math.Max(1,Height-4));
            }
            if(Width<6 || Height<6)return;
            using(var p=Ui.Rounded(new Rectangle(0,0,Width,Height),Math.Min(15,Height/2)))
            {var previous=Region;Region=new Region(p);if(previous!=null)previous.Dispose();}
        }
    }
}
