using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace QuotaDesk
{
    internal static partial class ScholarArt
    {
        internal static void DrawDuet(Graphics g, RectangleF right, Size viewport, Font font, Scholar lead, Scholar partner, string value, float progress, bool animate)
        {
            if (right.Width < 4 || viewport.Height < 6)
                return;
            float t = animate ? Math.Max(0, Math.Min(1, progress)) : 1;
            float size = right.Width * .91f;
            float lift = (float)Math.Sin(Math.PI * Smooth(t, 0, .44f)) * size * .06f;
            var left = new RectangleF(viewport.Width - right.Right, right.Bottom - size - lift, size, size);
            var other = new RectangleF(right.Right - size, right.Bottom - size, size, size);
            Draw(g, left, lead, QuotaMood.High, animate && t < .45f ? t / .45f : -1, size < 40);
            Draw(g, other, partner, QuotaMood.High, animate && t > .42f && t < .88f ? (t - .42f) / .46f : -1, size < 40);
            using (var fmt = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                FormatFlags = StringFormatFlags.NoWrap
            })
            {
                var text = g.MeasureString(value, font);
                float w = Math.Min(viewport.Width - 2, text.Width + 16), h = Math.Min(viewport.Height - 2, text.Height + 4);
                if (w < 8 || h < 5)
                    return;
                float pass = Smooth(t, .15f, .65f), cx = left.Left + size * .62f + (other.Left + size * .42f - left.Left - size * .62f) * pass;
                var paper = new RectangleF(Math.Max(1, Math.Min(viewport.Width - w - 1, cx - w / 2)), Math.Max(1, right.Top - h - 1), w, h);
                using (var path = Ui.Rounded(paper, 3))
                using (var fill = new SolidBrush(Ui.ColorPair(0xFFF3D2, 0x453726)))
                using (var edge = new Pen(Ui.ColorPair(0xB18A49, 0xCEAE70)))
                using (var ink = new SolidBrush(Ui.ColorPair(0x493923, 0xFFEABA)))
                {
                    g.FillPath(fill, path);
                    g.DrawPath(edge, path);
                    for (int i = 1; i < 4; i++)
                    {
                        float y = paper.Top + h * i / 4;
                        g.FillEllipse(ink, paper.Left + 2, y - 1, 2, 2);
                        g.FillEllipse(ink, paper.Right - 4, y - 1, 2, 2);
                    }

                    if (t > .44f || !animate)
                        g.DrawString(value, font, ink, paper, fmt);
                }
            }
        }
    }
}
