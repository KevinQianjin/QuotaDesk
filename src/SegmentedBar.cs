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
                Text=AccessibleName=Loc.T(value);AutoSize=false;Font=Ui.Bold;Margin=Padding.Empty;
                Cursor=Cursors.Hand;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                if(Parent==null || Width<6 || Height<6)return;
                var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;if(!((SegmentedBar)Parent).PaintRail(g,this))g.Clear(Parent.BackColor);
                var r=new Rectangle(1,1,Math.Max(1,Width-3),Math.Max(1,Height-3));
                if(Checked)
                {
                    using(var path=Ui.Rounded(r,Math.Min(12,r.Height/2)))
                    using(var fill=new SolidBrush(SystemInformation.HighContrast?SystemColors.Highlight:Ui.Card))
                    using(var edge=new Pen(Ui.Line)){g.FillPath(fill,path);g.DrawPath(edge,path);}
                }
                var color=Checked && SystemInformation.HighContrast?SystemColors.HighlightText:Enabled?(Checked?Ui.Ink:Ui.Muted):SystemColors.GrayText;
                var flags=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis;
                var bounds=Rectangle.Inflate(ClientRectangle,-3,-1);
                if(bounds.Width>0 && bounds.Height>0){
                    bool wrap=bounds.Height>=Font.Height*2 && CommandStrip.TextWidth(g,Text,Font)>bounds.Width;
                    TextRenderer.DrawText(g,Text,Font,bounds,color,flags|(wrap?TextFormatFlags.WordBreak:TextFormatFlags.SingleLine));
                }
                if(Focused && ShowFocusCues && r.Width>8 && r.Height>8)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(r,-4,-4),color,Parent.BackColor);
            }
        }
        private readonly Option[] options;
        private Size roundedSize;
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
            if(Width<6 || Height<6 || Array.IndexOf(options,null)>=0)return;
            int area=Width-6,available=area,slots=options.Length;
            int[] widths=new int[slots];
            // Keep equal segments unless a longer translated caption needs
            // the unused space around its shorter neighbours.
            int natural=0,largest=0;
            for(int i=0;i<slots;i++){
                var item=options[i];
                int desired=TextRenderer.MeasureText(item.Text,item.Font).Width+12;
                widths[i]=desired;natural+=desired;largest=Math.Max(largest,desired);
            }
            bool even=largest*slots<=area;int left=3;
            for(int i=0;i<slots;i++){
                int w=i==slots-1?available:even?available/(slots-i):
                    natural>area?widths[i]*area/natural:widths[i]+(area-natural)/slots;
                options[i].SetBounds(left,2,Math.Max(1,w),Math.Max(1,Height-4));
                left+=w;available-=w;
            }
            if(roundedSize==ClientSize)return;
            roundedSize=ClientSize;
            using(var p=Ui.Rounded(new Rectangle(0,0,Width,Height),Math.Min(15,Height/2)))
            {var previous=Region;Region=new Region(p);if(previous!=null)previous.Dispose();}
        }
    }
}
