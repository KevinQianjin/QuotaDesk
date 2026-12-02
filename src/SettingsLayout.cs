using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace QuotaDesk
{
    // Native editors, owner-drawn text and layout distances all use the same scale.
    // Keep the design metrics so repeatedly resizing never compounds rounding errors.
    internal sealed class SettingsLayout : IDisposable
    {
        private readonly List<Action<float>> resize = new List<Action<float>>();
        private readonly OverviewFonts fonts = new OverviewFonts();
        private bool initialized;
        internal float Scale { get; private set; }

        internal SettingsLayout(Form dialog)
        {
            Scale = 1;
            Capture(dialog);
        }

        private static int Pixels(int n, float scale) { return (int)Math.Round(n * scale); }
        private static Padding Scaled(Padding p, float scale)
        {
            return new Padding(Pixels(p.Left, scale), Pixels(p.Top, scale), Pixels(p.Right, scale), Pixels(p.Bottom, scale));
        }

        internal Font FitFont(Font design)
        {
            return fonts.At(design, design.SizeInPoints * (96f / 72f) * Scale);
        }

        internal static float ScaleFor(Control c, Graphics g)
        {
            var form = c.FindForm() as DisplayForm;
            return form != null && form.LayoutMetrics != null ? form.LayoutMetrics.Scale : g.DpiX / 96f;
        }

        internal static Font FontFor(Control c, Font design)
        {
            var form = c.FindForm() as DisplayForm;
            return form != null && form.LayoutMetrics != null ? form.LayoutMetrics.FitFont(design) : design;
        }

        private void Capture(Control c)
        {
            var margin = c.Margin;
            var padding = c.Padding;
            Font face = c.Parent == null || !c.Font.Equals(c.Parent.Font) ? c.Font : null;
            if (face != null || margin != Padding.Empty || padding != Padding.Empty)
                resize.Add(s =>
                {
                    if (face != null) c.Font = FitFont(face);
                    if (margin != Padding.Empty) c.Margin = Scaled(margin, s);
                    if (padding != Padding.Empty) c.Padding = Scaled(padding, s);
                });

            var grid = c as TableLayoutPanel;
            if (grid != null)
            {
                foreach (RowStyle row in grid.RowStyles)
                {
                    if (row.SizeType != SizeType.Absolute) continue;
                    float height = row.Height;
                    resize.Add(s => row.Height = (float)Math.Round(height * s));
                }
                foreach (ColumnStyle column in grid.ColumnStyles)
                {
                    if (column.SizeType != SizeType.Absolute) continue;
                    float width = column.Width;
                    resize.Add(s => column.Width = (float)Math.Round(width * s));
                }
            }
            if (c is Button && !c.AutoSize && c.Parent is FlowLayoutPanel)
            {
                Size size = c.Size;
                resize.Add(s => c.Size = new Size(Pixels(size.Width, s), Pixels(size.Height, s)));
            }
            // Native edit and list children manage their own geometry and typography.
            if (c is UpDownBase || c is ComboBox || c is ListView || c is TrackBar) return;
            foreach (Control child in c.Controls) Capture(child);
        }

        internal bool Fit(Size available, float systemScale)
        {
            float fit = Math.Min(systemScale, Math.Min(available.Width / 605f, available.Height / 449f));
            // Whole percentage steps avoid reflowing for each pixel while dragging an edge.
            float next = Math.Max(.25f, (float)Math.Floor(fit * 100f + .0001f) / 100f);
            if (initialized && next == Scale) return false;
            initialized = true;
            Scale = next;
            foreach (var apply in resize) apply(next);
            return true;
        }

        public void Dispose() { fonts.Dispose(); }
    }
}
