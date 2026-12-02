using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class ScholarStage : Control
    {
        private readonly bool preview;
        private readonly Timer timer = new Timer { Interval = 32 };
        private readonly Stopwatch elapsed = new Stopwatch();
        private readonly ToolTip tip = new ToolTip();
        private readonly OverviewFonts fonts = new OverviewFonts();
        private string source = "";
        private bool initialized;
        internal Scholar Character { get; private set; }
        internal QuotaMood Mood { get; private set; }
        internal bool Playing { get { return timer.Enabled; } }

        internal ScholarStage(bool preview)
        {
            this.preview = preview;
            Name = preview ? "TheatrePreview" : "TheatreStage"; TabStop = false;
            AccessibleRole = AccessibleRole.Graphic; BackColor = preview ? Ui.Card : Ui.HeaderFill;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw, true);
            timer.Tick += (s, e) =>
            {
                var form = FindForm();
                if (!Visible || (form != null && form.WindowState == FormWindowState.Minimized) ||
                    elapsed.ElapsedMilliseconds >= TheatreDirector.DurationMs || !Ui.AllowsMotion()) Settle();
                else Invalidate();
            };
        }

        internal void Present(Scholar character, QuotaMood mood, string caption, bool allowMotion, bool play)
        {
            bool changed = !initialized || Character != character || Mood != mood || source != caption;
            initialized = true; Character = character; Mood = mood; source = caption;
            if (changed)
            {
                AccessibleName = ScholarArt.Names[(int)character] + " · " + ScholarArt.MoodText(mood) +
                    (caption.Length == 0 ? "" : " · " + caption);
                tip.SetToolTip(this, AccessibleName);
            }
            if (play && allowMotion && Visible && IsHandleCreated)
            { elapsed.Restart(); timer.Start(); Invalidate(); }
            else if (changed || !allowMotion) Settle();
            if (changed) Invalidate();
        }
        internal void Settle()
        {
            if (!timer.Enabled) return;
            timer.Stop(); elapsed.Reset(); Invalidate();
        }
        protected override void OnVisibleChanged(EventArgs e)
        { base.OnVisibleChanged(e); if (!Visible && timer != null) Settle(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 3 || Height < 3) return;
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            Color accent = Mood == QuotaMood.Low ? Color.FromArgb(255, 194, 137) :
                Mood == QuotaMood.High ? Color.FromArgb(158, 232, 195) :
                Mood == QuotaMood.Waiting ? Color.FromArgb(234, 205, 153) : Color.FromArgb(183, 203, 250);
            Color surface = Ui.Blend(Ui.HeaderFill, accent, .095f);
            using (var path = Ui.Rounded(new RectangleF(.5f, .5f, Width - 1, Height - 1), Math.Min(14, Height * .19f)))
            using (var brush = new SolidBrush(surface))
            using (var border = new Pen(Ui.Blend(surface, accent, .22f)))
            { g.FillPath(brush, path); g.DrawPath(border, path); }
            int pad = Math.Max(2, (int)(Height * (preview ? .045f : .055f)));
            int captionH = preview ? Math.Min(45, Height / 4) : 0;
            int artW = preview ? Width - 2 * pad : Math.Min((int)(Height * 1.43f), (int)(Width * .49f));
            var art = new Rectangle(pad, pad, Math.Max(1, artW), Math.Max(1, Height - 2 * pad - captionH));
            float progress = Playing ? Math.Min(1f, (float)elapsed.Elapsed.TotalMilliseconds / TheatreDirector.DurationMs) : -1;
            ScholarArt.Draw(g, art, Character, Mood, progress);
            var words = preview ? new Rectangle(pad, Height - captionH - pad, Width - 2 * pad, captionH) :
                new Rectangle(art.Right, pad, Math.Max(1, Width - art.Right - pad), Height - 2 * pad);
            string label = preview ? ScholarArt.Names[(int)Character] : ScholarArt.MoodText(Mood);
            string detail = preview ? ScholarArt.MoodText(Mood) : source;
            int half = words.Height / 2;
            var upper = new Rectangle(words.X, words.Y, words.Width, detail.Length == 0 ? words.Height : half);
            var lower = new Rectangle(words.X, words.Y + half, words.Width, words.Height - half);
            var flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding |
                TextFormatFlags.EndEllipsis | (preview ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left);
            var first = fonts.At(Ui.Bold, Math.Min(preview ? 19 : 17, Math.Max(5, half * .69f)));
            var second = fonts.At(Ui.Small, Math.Min(preview ? 15 : 13, Math.Max(5, half * .57f)));
            TextRenderer.DrawText(g, label, first, upper, accent, flags | (detail.Length == 0 ? TextFormatFlags.VerticalCenter : TextFormatFlags.Bottom));
            if (detail.Length > 0) TextRenderer.DrawText(g, detail, second, lower, Color.White, flags | TextFormatFlags.Top);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { timer.Dispose(); tip.Dispose(); fonts.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
