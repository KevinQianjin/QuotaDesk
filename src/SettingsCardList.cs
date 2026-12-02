using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static class SettingsCardList
    {
        internal static void Style(ListView list)
        {
            if (SystemInformation.HighContrast)
                return;
            list.OwnerDraw = true;
            list.DrawColumnHeader += (s, e) =>
            {
                using (var fill = new SolidBrush(Ui.Pale))
                    e.Graphics.FillRectangle(fill, e.Bounds);
                var rect = Rectangle.Inflate(e.Bounds, -6, 0);
                TextRenderer.DrawText(e.Graphics, e.Header.Text, SettingsLayout.FontFor(list, Ui.Small), rect, Ui.Muted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            };
            list.DrawSubItem += (s, e) => DrawCell(list, e);
            list.ItemChecked += (s, e) =>
            {
                if (list.IsHandleCreated)
                    list.Invalidate(e.Item.Bounds);
            };
            list.ItemSelectionChanged += (s, e) => list.Invalidate(e.Item.Bounds);
        }

        private static void DrawCell(ListView list, DrawListViewSubItemEventArgs e)
        {
            var g = e.Graphics;
            var b = e.Bounds;
            if (b.Width < 2 || b.Height < 2)
                return;
            var saved = g.Save();
            g.SetClip(b);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var plain = new SolidBrush(Ui.Card))
                g.FillRectangle(plain, b);
            if (e.Item.Selected)
            {
                using (var path = Ui.Rounded(new RectangleF(0, b.Y + 1, list.ClientSize.Width - 1, b.Height - 2), 7 * SettingsLayout.ScaleFor(list, g)))
                using (var fill = new SolidBrush(Ui.ColorPair(0xE9ECF9, 0x35405B)))
                    g.FillPath(fill, path);
            }

            float scale = SettingsLayout.ScaleFor(list, g);
            int inset = (int)Math.Round(6 * scale);
            if (e.ColumnIndex == 0)
            {
                float h = Math.Min(b.Height - 4, 14 * scale), y = b.Top + (b.Height - h) / 2f, x = b.Left + 2 * scale;
                using (var path = Ui.Rounded(new RectangleF(x, y, h, h), 3 * scale))
                using (var fill = new SolidBrush(e.Item.Checked ? Ui.Pine : Ui.Card))
                using (var pen = new Pen(e.Item.Checked ? Ui.Pine : Ui.Muted))
                {
                    g.FillPath(fill, path);
                    g.DrawPath(pen, path);
                }

                if (e.Item.Checked)
                {
                    using (var tick = new Pen(Ui.Card, 1.6f * scale)
                    {
                        StartCap = LineCap.Round,
                        EndCap = LineCap.Round
                    })
                        g.DrawLines(tick, new[] { new PointF(x + h * .20f, y + h * .52f), new PointF(x + h * .43f, y + h * .73f), new PointF(x + h * .81f, y + h * .28f) });
                }

                string id = (string)e.Item.Tag;
                var logo = QuotaRing.Mark(id == Services.Other ? Services.Antigravity : id);
                float size = Math.Min(b.Height - 4, 19 * scale), ratio = size / Math.Max(logo.Width, logo.Height);
                float logoX = b.Left + 20 * scale, lw = logo.Width * ratio, lh = logo.Height * ratio;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(logo, logoX + (size - lw) / 2, b.Top + (b.Height - lh) / 2, lw, lh);
                inset = (int)Math.Ceiling(logoX + size + 6 * scale - b.Left);
            }

            var text = new Rectangle(b.Left + inset, b.Top, Math.Max(1, b.Width - inset - 3), b.Height);
            TextRenderer.DrawText(g, e.SubItem.Text, SettingsLayout.FontFor(list, e.ColumnIndex == 0 ? Ui.Body : Ui.Small), text, e.ColumnIndex == 0 ? Ui.Ink : Ui.Muted,
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            if (e.Item.Focused && list.Focused && e.ColumnIndex == 0)
                ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(b, -1, -2), Ui.Ink, Ui.Pale);
            g.Restore(saved);
        }
    }
}
