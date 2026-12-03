using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace QuotaDesk
{
    // The overview lays out in client pixels. Measuring and painting in the same units
    // avoids applying the system's DPI multiplier again to text in an already fitted cell.
    internal sealed class OverviewFonts : IDisposable
    {
        private readonly Dictionary<Tuple<Font, int>, Font> sizes = new Dictionary<Tuple<Font, int>, Font>();

        public Font At(Font face, float pixels)
        {
            int height = Math.Max(1, (int)Math.Round(pixels));
            var key = Tuple.Create(face, height);
            Font result;
            if (!sizes.TryGetValue(key, out result))
            {
                result = new Font(face.FontFamily, height, face.Style, GraphicsUnit.Pixel);
                sizes.Add(key, result);
            }
            return result;
        }

        public static TextFormatFlags Flags(bool wrap)
        {
            return TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding |
                (wrap ? TextFormatFlags.WordBreak : TextFormatFlags.SingleLine);
        }

        public static Size Measure(string text, Font font, int width, bool wrap)
        {
            if (string.IsNullOrEmpty(text)) return Size.Empty;
            return TextRenderer.MeasureText(text, font, new Size(wrap ? Math.Max(1, width) : int.MaxValue, int.MaxValue), Flags(wrap));
        }

        public Font Fit(string text, Font face, float pixels, Size box, bool wrap)
        {
            int low = 1, high = Math.Max(1, (int)Math.Round(pixels));
            var largest = At(face, high);
            Size need = Measure(text, largest, box.Width, wrap);
            if (need.Width <= box.Width && need.Height <= box.Height) return largest;
            while (low < high)
            {
                int mid = (low + high + 1) / 2;
                need = Measure(text, At(face, mid), box.Width, wrap);
                if (need.Width <= box.Width && need.Height <= box.Height) low = mid;
                else high = mid - 1;
            }
            return At(face, low);
        }

        public void Dispose()
        {
            foreach (Font font in sizes.Values) font.Dispose();
            sizes.Clear();
        }
    }

    internal sealed class OverviewLabel : Label
    {
        private readonly TextRole role;
        private readonly bool centered, wrap;
        private OverviewFonts fonts;
        private float pixels;

        public OverviewLabel(string text, TextRole role, Color color, bool centered = false, bool wrap = false)
        {
            this.role = role; this.centered = centered; this.wrap = wrap;
            AutoSize = false; AutoEllipsis = false; UseMnemonic = false; TabStop = false;
            Text = text; ForeColor = color; BackColor = Color.Transparent;
            TextAlign = centered ? ContentAlignment.MiddleCenter : ContentAlignment.MiddleLeft;
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        private Size TextBox { get { return new Size(Math.Max(1, Width - 4), Math.Max(1, Height - 2)); } }

        public void Place(OverviewFonts metrics, Rectangle bounds, float requestedPixels)
        {
            fonts = metrics; pixels = requestedPixels; Bounds = bounds;
            FitText();
        }

        private void FitText()
        {
            if (fonts != null) Font = fonts.Fit(Text, InterfaceTypeface.Current.For(role), pixels, TextBox, wrap);
        }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); FitText(); }

        protected override void OnPaintBackground(PaintEventArgs e)
        {if(!GlassMaterial.Slice(e.Graphics,this))base.OnPaintBackground(e);}
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 3 || Height < 2 || Text.Length == 0) return;
            Size box = TextBox;
            int textHeight = OverviewFonts.Measure(Text, Font, box.Width, wrap).Height;
            var bounds = new Rectangle(2, Math.Max(0, (Height - textHeight) / 2), box.Width, Math.Min(Height, textHeight));
            TextRenderer.DrawText(e.Graphics, Text, Font, bounds, ForeColor, OverviewFonts.Flags(wrap) |
                (centered ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left));
        }
    }
}
