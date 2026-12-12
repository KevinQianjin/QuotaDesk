using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace QuotaDesk
{
    internal static partial class ScholarArt
    {
        private static readonly string[,] replies = {
            { "靈感來了！", "換個角度？", "借支粉筆！" },
            { "接住蘋果！", "抬頭看看！", "記下軌跡！" },
            { "我算到了！", "猜下一項？", "一起驗算！" },
            { "泰迪，你看！", "噓，是祕密！", "我有辦法！" },
            { "向你致意！", "看看星光。", "記在這頁。" },
            { "紙帶跑通了！", "猜下一位？", "寫段指令！" }
        };
        internal static int RepliesPerCharacter { get { return replies.GetLength(1); } }
        internal static string ReplyText(Scholar who, int index) { return Loc.T(replies[(int)who, index]); }

        internal static void DrawReply(Graphics g, RectangleF area, Size viewport, Font font, Scholar who,
            int index, float progress, bool animate, bool compact)
        {
            if (area.Width < 2 || area.Height < 2) return;
            // The greeting borrows the actor's happy, curious and writing poses, independently of the real quota mood.
            int col = index == 0 ? 2 : index == 1 ? 1 : 3;
            float swing = animate ? Sin(Math.PI * Smooth(progress, 0, .52f)) : 0;
            float mix = animate ? Smooth(progress, .04f, .28f) : 1;
            var state = g.Save();
            g.TranslateTransform(area.X, area.Y);
            g.ScaleTransform(area.Width / 100f, area.Height / 100f);
            g.TranslateTransform(50, 97 - 3 * swing);
            g.RotateTransform((who == Scholar.Oppenheimer ? 6 : -4) * swing);
            g.TranslateTransform(-50, -97);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            var sheet = Sheet(who);
            if (mix < 1) Pose(g, sheet, col, 0, compact, 1 - mix);
            if (mix > 0) Pose(g, sheet, col, 1, compact, mix);
            g.Restore(state);
            DrawSpeech(g, area, viewport, font, who, ReplyText(who, index));
        }

        private static void DrawSpeech(Graphics g, RectangleF actor, Size viewport, Font font, Scholar who, string words)
        {
            if (viewport.Width < 12 || viewport.Height < 9) return;
            using (var layout = new StringFormat(StringFormat.GenericTypographic))
            {
                layout.Alignment = layout.LineAlignment = StringAlignment.Center;
                layout.FormatFlags |= StringFormatFlags.NoWrap;
                var measure = g.MeasureString(words, font, PointF.Empty, layout);
                float height = Math.Min(viewport.Height * .37f, (float)Math.Ceiling(measure.Height) + 4);
                float preferred = measure.Width + height + 10;
                bool showWords = preferred <= viewport.Width - 2 && height >= measure.Height;
                float width = showWords ? preferred : Math.Min(viewport.Width - 2, height * 1.35f);
                float anchor = actor.Left + actor.Width * .58f;
                float x = Math.Max(1, Math.Min(viewport.Width - width - 1, anchor - width * .55f));
                float y = Math.Max(1, actor.Top - height - 4);
                var box = new RectangleF(x, y, width, height);
                float tip = Math.Max(x + width * .23f, Math.Min(x + width * .77f, anchor));
                var tail = new[] { new PointF(tip - 3, box.Bottom - 2), new PointF(tip + 1, box.Bottom + 3), new PointF(tip + 4, box.Bottom - 2) };
                using (var surface = new SolidBrush(Ui.ColorPair(0xFFF6E0, 0x3E3541)))
                using (var border = new Pen(Ui.ColorPair(0xAE8343, 0xD9B780), 1))
                using (var ink = new SolidBrush(Ui.ColorPair(0x493722, 0xFFEDD1)))
                using (var path = Ui.Rounded(box, height * .45f))
                {
                    g.FillPath(surface, path); g.DrawPath(border, path);
                    g.FillPolygon(surface, tail); g.DrawLines(border, tail);
                    float mark = Math.Min(15, height * .64f);
                    float markX = showWords ? x + height * .53f : x + width / 2;
                    DrawEmblem(g, who, markX, y + height / 2, mark, ink.Color);
                    if (showWords)
                    {
                        var textBox = new RectangleF(x + height, y, width - height - 4, height);
                        g.DrawString(words, font, ink, textBox, layout);
                    }
                }
            }
        }

        private static void DrawEmblem(Graphics g, Scholar who, float x, float y, float size, Color color)
        {
            var state = g.Save();
            g.TranslateTransform(x, y); g.ScaleTransform(size / 16, size / 16);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(color, 1.35f))
            using (var ink = new SolidBrush(color))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                switch (who)
                {
                    case Scholar.Einstein:
                        g.DrawEllipse(pen,-7,-2.8f,14,5.6f); g.RotateTransform(60);
                        g.DrawEllipse(pen,-7,-2.8f,14,5.6f); g.RotateTransform(60);
                        g.DrawEllipse(pen,-7,-2.8f,14,5.6f); g.FillEllipse(ink,-1.3f,-1.3f,2.6f,2.6f); break;
                    case Scholar.Newton:
                        g.FillEllipse(ink,-6,-3.8f,8,10); g.FillEllipse(ink,-2,-3.8f,8,10);
                        g.DrawLine(pen,0,-3,2,-7); g.DrawLine(pen,2,-6.5f,5,-6.5f); break;
                    case Scholar.Gauss:
                        for (int row = 0; row < 3; row++)
                            for (int dot = 0; dot <= row; dot++)
                                g.FillEllipse(ink, 5 * dot - 2.5f * row - 1.6f, 5 * row - 6.6f, 3.2f, 3.2f);
                        break;
                    case Scholar.Bean:
                        g.FillEllipse(ink,-7,-6,5,5); g.FillEllipse(ink,2,-6,5,5);
                        g.DrawEllipse(pen,-5.5f,-4,11,10); g.FillEllipse(ink,-1.7f,.5f,3.4f,2.6f); break;
                    case Scholar.Oppenheimer:
                        g.FillPolygon(ink,new[] {new PointF(-5,1),new PointF(-3.6f,-5),new PointF(0,-4),new PointF(3,-5),new PointF(5,1)});
                        g.DrawBezier(pen,-7,1,-5,4,4,4,7,1); break;
                    case Scholar.Turing:
                        g.DrawRectangle(pen,-7,-4.5f,14,9);
                        for (int i = -4; i <= 4; i += 4) g.FillEllipse(ink,i-1,i==0?0:-2.5f,2.2f,2.2f);
                        break;
                }
            }
            g.Restore(state);
        }
    }
}
