using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class CardTransferSummary : Panel
    {
        private sealed class Section : Surface
        {
            internal readonly Label Heading, Body;
            internal readonly TransferIcon Icon;
            internal Section(string title, string text, int symbol)
            {
                Icon = new TransferIcon(symbol);
                Heading = Ui.Label(title, Ui.Bold, Ui.Ink);
                Body = Ui.Label(text, Ui.Body, Ui.Ink);
                foreach (var label in new[] { Heading, Body })
                { label.Dock = DockStyle.None; label.AutoEllipsis = false; label.TextAlign = ContentAlignment.TopLeft; }
                Controls.AddRange(new Control[] { Icon, Heading, Body });
            }
            internal int Fit(int width, float s)
            {
                int pad = (int)Math.Ceiling(12*s), side = (int)Math.Ceiling(31*s), x = pad + side + pad;
                int room = Math.Max(1,width-x-pad), head = Heading.Font.Height + 3;
                int body = TextRenderer.MeasureText(Body.Text, Body.Font, new Size(room, int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl).Height + 4;
                Icon.SetBounds(pad, pad, side, side);
                Heading.SetBounds(x, pad, room, head);
                Body.SetBounds(x, pad+head+3, room, body);
                return pad*2 + head + 3 + body;
            }
        }

        // The small pictograms use the same pen weight at every Windows display scale.
        private sealed class TransferIcon : Control
        {
            private readonly int symbol;
            internal TransferIcon(int value) { symbol=value; DoubleBuffered=true; }
            protected override void OnPaint(PaintEventArgs e)
            {
                if(Width==0 || Height==0)return;
                var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
                g.ScaleTransform(Width/32f,Height/32f);
                Color accent=symbol==0?Ui.ColorPair(0x495BA0,0xB9C5FF):symbol==1?Ui.ColorPair(0x22736F,0x8ED7CD):Ui.ColorPair(0x51688A,0xB2CBEB);
                using(var bg=new SolidBrush(Ui.Blend(Ui.Card,accent,Ui.Dark?.17f:.11f)))g.FillEllipse(bg,0,0,32,32);
                using(var pen=new Pen(accent,1.6f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
                {
                    if(symbol==0)
                    {
                        g.DrawLines(pen,new[]{new Point(10,20),new Point(11,16),new Point(20,7),new Point(23,10),new Point(14,19),new Point(10,20)});
                        g.DrawLine(pen,10,24,22,24);
                    }
                    else if(symbol==1)
                    {
                        g.DrawLines(pen,new[]{new Point(9,11),new Point(15,11),new Point(17,13),new Point(24,13),new Point(24,22),new Point(9,22),new Point(9,11)});
                        g.DrawLine(pen,10,16,23,16);
                    }
                    else
                    {
                        g.DrawEllipse(pen,8,8,16,16);
                        g.DrawLines(pen,new[]{new Point(12,16),new Point(15,19),new Point(20,13)});
                    }
                }
            }
        }

        private readonly Panel sheet = new Panel();
        private readonly List<Section> sections = new List<Section>();
        private bool fitting;
        internal string SummaryText { get { return string.Join("\n\n",sections.Select(s=>s.Heading.Text+"\n"+s.Body.Text)); } }

        internal CardTransferSummary(CardPreview view)
        {
            Name="CardSummary"; AccessibleName="交接摘要";
            Dock=DockStyle.Fill; AutoScroll=true; Margin=new Padding(0,6,0,3);
            BackColor=sheet.BackColor=Ui.Page; Controls.Add(sheet);
            string request=view.Request.Message;
            if(!string.IsNullOrWhiteSpace(view.Request.Quote))request+=Loc.T("\n引用段落　")+view.Request.Quote;
            Add(Loc.T("你的指示"),request,0);
            var included=new List<string>();
            if(!string.IsNullOrWhiteSpace(view.Project.Goal))included.Add(Loc.T("工作目標"));
            if(view.IncludedTurns>0)included.Add(Loc.T("最近 ")+view.IncludedTurns+Loc.T(" 筆任務紀錄"));
            if(view.Project.ShareContext && !string.IsNullOrWhiteSpace(view.Project.Context))included.Add(Loc.T("已選對話"));
            if(view.Project.ShareContext && !string.IsNullOrWhiteSpace(view.Project.Evidence))included.Add(Loc.T("驗證紀錄"));
            if(view.IncludesDraft)included.Add(Loc.T("目前草稿"));
            if(view.Request.SummaryTurnId!=null)included.Add(Loc.T("選定的討論總結全文"));
            included.Add(view.Project.Files.Length+Loc.T(" 個工作檔")+(view.Project.DiffOnly && view.Project.Files.Length>0?Loc.T("的差異"):""));
            string contents=string.Join("、",included);
            if(view.Project.Files.Length>0)contents+="\n"+string.Join("\n",view.Project.Files.Select(f=>"•  "+f));
            Add(Loc.T("會送出的內容"),contents,1);
            string result=view.Request.Edit?Loc.T("修改先存成草稿，由你確認套用。"):Loc.T("回覆會留在這張任務卡。");
            if(view.Request.Target!=Services.DeepSeek)result+=" "+(view.Session==null?Loc.T("建立新的 "):Loc.T("沿用已連結的 "))+view.Request.Target+Loc.T(" 對話。");
            Add(Loc.T("送出後"),result,2);
            AccessibleDescription=SummaryText;
            SizeChanged+=(s,e)=>FitPage(); HandleCreated+=(s,e)=>FitPage();
        }
        private void Add(string title,string text,int symbol)
        {
            var part=new Section(title,text,symbol){Dock=DockStyle.None,CornerRadius=17};
            sections.Add(part);sheet.Controls.Add(part);
        }
        private void FitPage()
        {
            if(fitting || !IsHandleCreated || ClientSize.Width<60)return;
            fitting=true;
            try
            {
                float s;using(var g=CreateGraphics())s=g.DpiX/96f;
                int full=ClientSize.Width+(VerticalScroll.Visible?SystemInformation.VerticalScrollBarWidth:0);
                int h=FitSections(full,s);
                int width=h>ClientSize.Height?full-SystemInformation.VerticalScrollBarWidth:full;
                if(width!=full)h=FitSections(width,s);
                sheet.Size=new Size(Math.Max(1,width),h);
                AutoScrollMinSize=new Size(0,h);
            }
            finally{fitting=false;}
        }
        private int FitSections(int width,float s)
        {
            int y=0,gap=(int)Math.Ceiling(7*s);
            foreach(var section in sections)
            {
                int h=section.Fit(width,s);
                section.SetBounds(0,y,width,h);
                y+=h+gap;
            }
            return Math.Max(1,y-gap);
        }
    }
}
