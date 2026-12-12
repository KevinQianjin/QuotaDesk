using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class CardTargetOption : RadioButton
    {
        internal CardTargetOption(string service)
        {
            Text=service;
            Name="Target"+service;
            AccessibleName=Loc.T("交給 ")+service;
            Appearance=Appearance.Button;
            Dock=DockStyle.Fill;
            AutoSize=false;
            UseMnemonic=false;
            Font=Ui.Bold;
            Cursor=Cursors.Hand;
            Margin=new Padding(3,4,3,4);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,true);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            if(Width<4 || Height<4)return;
            var g=e.Graphics;
            g.Clear(Ui.BackgroundOf(this));
            g.SmoothingMode=SmoothingMode.AntiAlias;
            Color accent=Ui.Accent(Text);
            Color fill=Checked?Ui.Blend(Ui.Card,accent,.12f):Ui.Card;
            Color border=Checked?accent:Ui.Line;
            Color ink=Enabled?Ui.Ink:Ui.Muted;
            if(SystemInformation.HighContrast)
            {
                fill=Checked?SystemColors.Highlight:SystemColors.Window;
                ink=Checked?SystemColors.HighlightText:SystemColors.WindowText;
                border=ink;
            }
            using(var path=Ui.Rounded(new RectangleF(1,1,Width-2,Height-2),(Height-2)/2f))
            using(var brush=new SolidBrush(fill))
            using(var pen=new Pen(border,Checked?2:1))
            {g.FillPath(brush,path);g.DrawPath(pen,path);}

            var flags=TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
            int label=TextRenderer.MeasureText(g,Text,Font,Size.Empty,TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width+5;
            int icon=Math.Min(Height-12,Font.Height+5);
            bool showIcon=icon>5 && Width>=icon+label+22;
            int group=label+(showIcon?icon+7:0);
            int left=Math.Max(5,(Width-group)/2);
            if(showIcon)
            {
                var mark=QuotaRing.Mark(Text);
                if(mark!=null)g.DrawImage(mark,new Rectangle(left,(Height-icon)/2,icon,icon));
                left+=icon+7;
            }
            TextRenderer.DrawText(g,Text,Font,new Rectangle(left,1,Math.Max(1,Width-left-5),Height-2),ink,flags);
            if(Checked && Width>group+48)
            {
                int x=Width-22,y=Height/2;
                using(var pen=new Pen(SystemInformation.HighContrast?ink:accent,2f))
                    g.DrawLines(pen,new[]{new Point(x,y),new Point(x+3,y+3),new Point(x+9,y-4)});
            }
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-5,-5),ink,fill);
        }
        protected override void OnCheckedChanged(EventArgs e){base.OnCheckedChanged(e);Invalidate();}
    }
}
