using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class ScholarStage : Control
    {
        private readonly Timer timer = new Timer { Interval = 32 };
        private readonly Stopwatch elapsed = new Stopwatch();
        private readonly ToolTip tip = new ToolTip();
        private readonly OverviewFonts fonts = new OverviewFonts();
        private bool initialized, continuous;
        private readonly bool compact;
        internal Scholar Character { get; private set; }
        internal QuotaMood Mood { get; private set; }
        internal bool Playing { get { return timer.Enabled; } }

        internal ScholarStage(bool compact = false)
        {
            this.compact = compact;
            Name = compact ? "FloatingCharacter" : "TheatrePreview"; TabStop = false;
            AccessibleRole = AccessibleRole.Graphic; BackColor = Ui.Card;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw, true);
            timer.Tick += (s, e) =>
            {
                var form = FindForm();
                if (!Visible || (form != null && form.WindowState == FormWindowState.Minimized) ||
                    (!continuous && elapsed.ElapsedMilliseconds >= TheatreCue.DurationMs) || !Ui.AllowsMotion()) Settle();
                else Invalidate();
            };
        }

        internal void Present(Scholar character, QuotaMood mood, bool allowMotion, bool play, bool idle = false)
        {
            bool changed = !initialized || Character != character || Mood != mood;
            initialized = true; Character = character; Mood = mood;
            if (changed)
            {
                AccessibleName = ScholarArt.Names[(int)character] + " · " + ScholarArt.MoodText(mood);
                tip.SetToolTip(this, AccessibleName);
            }
            continuous = idle && allowMotion;
            if (play && allowMotion && Visible && IsHandleCreated)
            { elapsed.Restart(); timer.Start(); Invalidate(); }
            else if (continuous && Visible && IsHandleCreated) { if (!timer.Enabled) { elapsed.Reset(); timer.Start(); } }
            else if (changed || !allowMotion || !elapsed.IsRunning) Settle();
            timer.Interval = continuous && !play ? 100 : TheatreCue.FrameMs;
            if (changed) Invalidate();
        }
        internal void Settle()
        {
            if (!timer.Enabled) return;
            timer.Stop(); elapsed.Reset(); Invalidate();
        }
        protected override void OnVisibleChanged(EventArgs e)
        { base.OnVisibleChanged(e); if (timer==null) return; if (!Visible) Settle(); else if(continuous && Ui.AllowsMotion()) { elapsed.Reset(); timer.Interval=100;timer.Start(); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 3 || Height < 3) return;
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            bool idleFrame = continuous && Playing && (!elapsed.IsRunning || elapsed.ElapsedMilliseconds >= TheatreCue.DurationMs);
            if (compact)
            {
                float frame = Playing ? Math.Min(1f, (float)elapsed.Elapsed.TotalMilliseconds / TheatreCue.DurationMs) : -1;
                if (idleFrame) { ScholarArt.DrawIdle(g, ClientRectangle, Character, Mood, true); return; }
                ScholarArt.Draw(g, ClientRectangle, Character, Mood, frame, true);
                return;
            }
            Color accent = Mood == QuotaMood.Low ? Color.FromArgb(255, 194, 137) :
                Mood == QuotaMood.High ? Color.FromArgb(158, 232, 195) :
                Mood == QuotaMood.Waiting ? Color.FromArgb(234, 205, 153) : Color.FromArgb(183, 203, 250);
            Color surface = Ui.Blend(Ui.HeaderFill, accent, .095f);
            using (var path = Ui.Rounded(new RectangleF(.5f, .5f, Width - 1, Height - 1), Math.Min(14, Height * .19f)))
            using (var brush = new SolidBrush(surface))
            using (var border = new Pen(Ui.Blend(surface, accent, .22f)))
            { g.FillPath(brush, path); g.DrawPath(border, path); }
            int pad = Math.Max(2, (int)(Height * .045f));
            int captionH = Math.Min(45, Height / 4);
            int artW = Width - 2 * pad;
            var art = new Rectangle(pad, pad, Math.Max(1, artW), Math.Max(1, Height - 2 * pad - captionH));
            float progress = Playing ? Math.Min(1f, (float)elapsed.Elapsed.TotalMilliseconds / TheatreCue.DurationMs) : -1;
            if (idleFrame) ScholarArt.DrawIdle(g, art, Character, Mood, false);
            else ScholarArt.Draw(g, art, Character, Mood, progress);
            var words = new Rectangle(pad, Height - captionH - pad, Width - 2 * pad, captionH);
            string label = ScholarArt.Names[(int)Character], detail = ScholarArt.MoodText(Mood);
            int half = words.Height / 2;
            var upper = new Rectangle(words.X, words.Y, words.Width, half);
            var lower = new Rectangle(words.X, words.Y + half, words.Width, words.Height - half);
            var flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding |
                TextFormatFlags.EndEllipsis | TextFormatFlags.HorizontalCenter;
            var first = fonts.At(Ui.Bold, Math.Min(19, Math.Max(5, half * .69f)));
            var second = fonts.At(Ui.Small, Math.Min(15, Math.Max(5, half * .57f)));
            TextRenderer.DrawText(g, label, first, upper, accent, flags | TextFormatFlags.Bottom);
            TextRenderer.DrawText(g, detail, second, lower, Color.White, flags | TextFormatFlags.Top);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { timer.Dispose(); tip.Dispose(); fonts.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
