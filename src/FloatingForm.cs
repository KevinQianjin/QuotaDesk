using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal enum GlanceState { Waiting, Ready, Low, Empty, Attention }

    internal sealed class GlanceReading
    {
        public string Id, Key, Title, Value, Detail;
        public decimal? Percent;
        public GlanceState State;
        internal QuotaMood ReportMood;
        internal QuotaMood Mood
        {
            get
            {
                if (State == GlanceState.Low || State == GlanceState.Empty) return QuotaMood.Low;
                return State == GlanceState.Attention ? QuotaMood.Unknown : ReportMood;
            }
        }
        private static readonly QuotaMood[] priority = { QuotaMood.Low, QuotaMood.Waiting, QuotaMood.Working, QuotaMood.High };
        internal static QuotaMood CombinedMood(IEnumerable<QuotaMood> moods)
        {
            var present = new HashSet<QuotaMood>(moods);
            return priority.FirstOrDefault(present.Contains);
        }
        internal string Tooltip
        {
            get
            {
                return (Title ?? Services.Caption(Id)) + "  " + Value + Environment.NewLine + Detail;
            }
        }
    }

    internal sealed class FloatingGlyph : Control
    {
        internal GlanceReading Reading { get; private set; }
        internal decimal? ShownPercent { get; private set; }
        private decimal? startPercent;
        private bool changing, dark;
        private Color surface;
        private float pulse;

        internal FloatingGlyph(string id)
        {
            Name = id; AccessibleRole = AccessibleRole.Graphic; AccessibleName = Services.Caption(id);
            TabStop = false; Cursor = Cursors.SizeAll;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw | ControlStyles.StandardDoubleClick | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        internal void SetTheme(bool darkMode, Color background)
        { dark = darkMode; surface = background; Invalidate(); }

        internal bool SetReading(GlanceReading next, bool animate)
        {
            var old = Reading;
            bool changed = old != null && (old.Percent != next.Percent || old.State != next.State || old.Value != next.Value);
            Reading = next;
            AccessibleDescription = next.Value + "  " + next.Detail;
            if (changed && animate) changing = true;
            else if (!animate || old == null) { changing = false; ShownPercent = next.Percent; pulse = 0; }
            if (changed || old == null || !animate) Invalidate();
            return changed && animate;
        }
        internal void BeginFrame() { startPercent = ShownPercent; }
        internal void Frame(float t)
        {
            if (!changing) return;
            ShownPercent = startPercent.HasValue && Reading.Percent.HasValue ?
                startPercent.Value + (Reading.Percent.Value - startPercent.Value) * (decimal)t : Reading.Percent;
            pulse = 1f - t; changing = t < 1f; Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Reading != null && Width >= 4 && Height >= 4)
                DrawStatus(e.Graphics, Math.Min(Width, Height), Reading, ShownPercent, dark, surface, pulse);
        }

        internal static void DrawStatus(Graphics g, float d, GlanceReading reading, decimal? percent, bool dark, Color surface, float pulse)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float stroke = d * .082f, inset = stroke / 2 + d * .042f;
            var ring = new RectangleF(inset, inset, d - inset * 2, d - inset * 2);
            Color accent = Ui.Accent(reading.Id, dark);
            Color amber = Ui.ColorPair(0xAC630C, 0xFFC36C, dark);
            Color track = Ui.ColorPair(0xD9E0E8, 0x465267, dark);
            Color disc = Ui.ColorPair(0xF0F3F8, 0x2A3547, dark);
            using (var fill = new SolidBrush(Ui.Blend(disc, accent, pulse * .28f))) g.FillEllipse(fill, ring);
            bool unknown = reading.State == GlanceState.Waiting || (reading.State == GlanceState.Attention && !reading.Percent.HasValue);
            if (percent.HasValue || unknown)
            {
                using (var pen = new Pen(track, unknown ? stroke * .68f : stroke))
                {
                    if (unknown) { pen.DashPattern = new[] { 1f, 1.8f }; pen.DashCap = DashCap.Round; }
                    g.DrawEllipse(pen, ring);
                }
            }
            if (percent > 0)
            {
                using (var pen = new Pen(reading.State == GlanceState.Low ? amber : accent, stroke))
                {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    if (percent >= 100) g.DrawEllipse(pen, ring);
                    else g.DrawArc(pen, ring, -90, (float)(percent.Value * 3.6m));
                }
            }

            bool other = reading.Id == Services.Other;
            var logo = QuotaRing.Mark(other ? Services.Antigravity : reading.Id);
            float max = d * (reading.Id == Services.Codex ? .71f : other ? .49f : .59f);
            float scale = max / Math.Max(logo.Width, logo.Height), w = logo.Width * scale, h = logo.Height * scale;
            var mark = new RectangleF((d-w)/2, (d-h)/2, w, h);
            if (other) { mark.Offset(-d*.07f, -d*.07f); g.DrawImage(logo, mark); mark.Offset(d*.14f, d*.14f); }
            g.DrawImage(logo, mark);

            if (reading.State == GlanceState.Waiting || (reading.State == GlanceState.Ready && reading.Percent.HasValue)) return;
            // The mark encodes an amount-only balance without inventing a percentage.
            float r = d * .119f, x = d * .81f, y = d * .81f;
            var bounds = new RectangleF(x-r, y-r, 2*r, 2*r);
            using (var cutout = new SolidBrush(surface))
                g.FillEllipse(cutout, x - r - 1, y - r - 1, 2*r + 2, 2*r + 2);
            if (reading.State == GlanceState.Empty)
            {
                using (var pen = new Pen(Ui.ColorPair(0x667588, 0xABB7C8, dark), Math.Max(1f, d * .048f))) g.DrawEllipse(pen, bounds);
                return;
            }
            bool issue = reading.State == GlanceState.Attention;
            Color status = issue ? Ui.ColorPair(0xBA453E, 0xFF9187, dark) : reading.State == GlanceState.Low ? amber : Ui.ColorPair(0x20836C, 0x64D8AE, dark);
            using (var brush = new SolidBrush(status))
            {
                if (issue) g.FillPolygon(brush, new[] { new PointF(x,y-r), new PointF(x+r,y), new PointF(x,y+r), new PointF(x-r,y) });
                else g.FillEllipse(brush, bounds);
            }
        }
    }

    internal sealed class FloatingForm : Form
    {
        private readonly List<FloatingGlyph> glyphs = new List<FloatingGlyph>();
        private readonly ContextMenuStrip menu = new ContextMenuStrip { ShowImageMargin = false };
        private readonly ToolTip tips = new ToolTip { InitialDelay = 350, ShowAlways = true };
        private readonly ValueMotion motion;
        private readonly Action reveal;
        private ScholarStage portrait;
        private readonly ToolStripItem closeItem;
        private string theme;
        private bool actorTalk = true;
        internal void Alert(string message) { if (Visible) tips.Show(message, this, Width / 2, -8, 3000); }
        private bool dark, pressed, dragging;
        private Point dragStart, dragOrigin;
        private float scale = 1f;
        internal event Action<Point> MovedByUser;
        internal bool DarkAppearance { get { return dark; } }
        internal bool Docked { get; private set; }
        protected override bool ShowWithoutActivation { get { return true; } }

        public FloatingForm(Icon icon, Action reveal, Action settings, Action disable)
        {
            this.reveal = reveal; Name = "FloatingQuota"; Text = Loc.T("額度速覽"); AccessibleName = Text; Icon = icon;
            FormBorderStyle = FormBorderStyle.None; MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None; StartPosition = FormStartPosition.Manual; TopMost = true; DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.StandardDoubleClick, true); Cursor = Cursors.SizeAll;
            menu.Items.Add(Loc.T("開啟總覽"), null, (s,e) => reveal());
            menu.Items.Add(Loc.T("懸浮窗設定…"), null, (s,e) => settings());
            menu.Items.Add(new ToolStripSeparator());
            closeItem = menu.Items.Add(Loc.T("關閉懸浮窗"), null, (s, e) => disable());
            BindPointer(this);
            motion = new ValueMotion(t => { foreach (var glyph in glyphs) glyph.Frame(t); });
            FormClosing += (s,e) => { if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; disable(); } };
            HandleCreated += (s,e) => { using (var g = CreateGraphics()) scale = g.DpiX / 96f; };
            RefreshTheme();
        }
        internal void Workbench(Action open)
        { menu.Items.Insert(1,new ToolStripMenuItem(Loc.T("目前工作…"),null,(s,e)=>open())); }
        internal void SetWork(bool working)
        {
            closeItem.Text = working ? Loc.T("結束本次工作") : Loc.T("關閉懸浮窗");
        }

        internal void SetAppearance(string choice, int transparency)
        {
            theme = choice; RefreshTheme();
            double opacity = (100 - Math.Max(0, Math.Min(100, transparency))) / 100.0;
            if (Math.Abs(Opacity - opacity) > .0001) Opacity = opacity;
        }

        internal void RefreshTheme()
        {
            bool next = theme == null ? Ui.Dark : theme == "dark";
            Color background = Ui.ColorPair(0xFBFCFE, 0x1B2331, next);
            if (next == dark && BackColor == background && Ui.Body.Equals(menu.Font)) return;
            dark = next; BackColor = background;
            Ui.StyleMenu(menu, dark);
            if (portrait != null) portrait.BackColor = background;
            foreach (var glyph in glyphs) glyph.SetTheme(dark, background);
            Invalidate(true);
        }

        internal void SetDocked(bool docked)
        {
            if (Docked == docked) return;
            Docked = docked; dragging = pressed = false;
            Cursor = docked ? Cursors.Hand : Cursors.SizeAll;
            if (portrait != null) portrait.Cursor = Cursor;
            foreach (var glyph in glyphs) glyph.Cursor = Cursor;
        }

        private void BindPointer(Control target)
        {
            target.ContextMenuStrip = menu;
            target.MouseDown += (s,e) =>
            {
                if (e.Button != MouseButtons.Left || Docked) return;
                if (e.Clicks == 2) { reveal(); return; }
                pressed = true; dragStart = target.PointToScreen(e.Location); dragOrigin = Location; target.Capture = true;
            };
            target.MouseMove += (s,e) =>
            {
                if (!pressed) return;
                Point at = target.PointToScreen(e.Location);
                int dx = at.X - dragStart.X, dy = at.Y - dragStart.Y;
                if (!dragging && Math.Abs(dx) < Math.Max(2, SystemInformation.DragSize.Width / 2) &&
                    Math.Abs(dy) < Math.Max(2, SystemInformation.DragSize.Height / 2)) return;
                dragging = true; Location = new Point(dragOrigin.X + dx, dragOrigin.Y + dy);
            };
            target.MouseUp += (s,e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                if (target == portrait && actorTalk && !dragging && (Docked || pressed)) {
                    var reading = glyphs.Select(g => g.Reading).OrderBy(r => r.Mood == QuotaMood.Low ? 0 : 1).FirstOrDefault();
                    Alert(reading == null ? portrait.AccessibleName : reading.Tooltip);
                } else if (Docked) reveal();
                if (pressed) { ReleasePointer(); target.Capture = false; }
            };
            target.MouseCaptureChanged += (s,e) => { if (!target.Capture && pressed) ReleasePointer(); };
        }

        private void ReleasePointer()
        {
            pressed = false;
            if (!dragging) return;
            dragging = false; Location = FitToScreen(Location, Size, Screen.FromRectangle(Bounds).WorkingArea);
            if (MovedByUser != null) MovedByUser(Location);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            if (key == Keys.Enter) { reveal(); return true; }
            if (key == Keys.Apps || key == (Keys.Shift | Keys.F10)) { menu.Show(this, new Point(Width / 2, Height)); return true; }
            return base.ProcessCmdKey(ref msg, key);
        }

        internal void Present(List<GlanceReading> readings, bool animate, Scholar? character = null, TheatreMode actorMode = TheatreMode.Animated, bool talk = true)
        {
            if (!IsHandleCreated) CreateHandle();
            actorTalk = talk;
            if (actorMode == TheatreMode.Off) character = null;
            if (!animate) motion.Stop();
            var byId = glyphs.ToDictionary(g => g.Name); glyphs.Clear();
            bool start = false;
            foreach (var reading in readings)
            {
                FloatingGlyph glyph;
                string key = reading.Key ?? reading.Id;
                if (!byId.TryGetValue(key, out glyph))
                {
                    glyph = new FloatingGlyph(reading.Id)
                    {
                        Name = key,
                        AccessibleName = reading.Title ?? Services.Caption(reading.Id),
                        Cursor = Cursor
                    };
                    glyph.SetTheme(dark, BackColor);
                    BindPointer(glyph);
                    Controls.Add(glyph);
                }
                else
                    byId.Remove(key);
                start |= glyph.SetReading(reading, animate && Visible); glyphs.Add(glyph);
                string tip = reading.Tooltip;
                if (tips.GetToolTip(glyph) != tip) tips.SetToolTip(glyph, tip);
            }
            foreach (var old in byId.Values) { tips.SetToolTip(old, null); old.Dispose(); }
            if (character.HasValue)
            {
                bool created = portrait == null;
                if (created)
                {
                    portrait = new ScholarStage(true) { BackColor = BackColor, Cursor = Cursor };
                    BindPointer(portrait);
                    Controls.Add(portrait);
                }
                var mood = GlanceReading.CombinedMood(readings.Select(r => r.Mood));
                bool changed = !created && portrait.Character == character.Value && portrait.Mood != mood;
                portrait.Present(character.Value, mood, actorMode >= TheatreMode.Animated && Ui.AllowsMotion(), changed && Visible, actorMode == TheatreMode.Continuous);
            }
            else if (portrait != null)
            {
                portrait.Dispose();
                portrait = null;
            }
            var screen = (Docked ? Screen.PrimaryScreen : Screen.FromControl(this)).WorkingArea;
            int count = Math.Max(1, glyphs.Count + (portrait == null ? 0 : 1));
            float s = Math.Min(scale, screen.Width / (float)(10 + 28 * count + 4 * (count-1)));
            int tile = Math.Max(1, (int)Math.Round(28*s)), gap = (int)Math.Round(4*s);
            int px = (int)Math.Round(5*s), py = (int)Math.Round(3*s);
            var size = new Size(tile * count + gap * (count-1) + 2*px, tile + 2*py);
            if (ClientSize != size)
            {
                ClientSize = size;
                using (var shape = Ui.Rounded(new RectangleF(0, 0, Width, Height), Height / 2f))
                {
                    var prior = Region; Region = new Region(shape); if (prior != null) prior.Dispose();
                }
            }
            for (int i = 0; i < glyphs.Count; i++) glyphs[i].SetBounds(px + i*(tile+gap), py, tile, tile);
            if (portrait != null) portrait.SetBounds(px + glyphs.Count * (tile + gap), py, tile, tile);
            AccessibleDescription = glyphs.Count == 0 ? Loc.T("尚未選擇卡片。右鍵開啟設定。") :
                Docked ? Loc.T("固定在工作列上方，點一下開啟總覽。") : Loc.T("拖曳可移動，連按兩下開啟總覽。");
            if (Docked) AnchorToTaskbar();
            else if (!dragging && Visible) Location = FitToScreen(Location, Size, screen);
            if (start) { foreach (var glyph in glyphs) glyph.BeginFrame(); motion.Start(); }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Width < 3 || Height < 3) return;
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Ui.Rounded(new RectangleF(.65f,.65f,Width-1.3f,Height-1.3f),Height/2f))
            using (var pen = new Pen(Ui.ColorPair(0xC7D0DD, 0x46536A, dark), Math.Max(1f, scale))) g.DrawPath(pen, path);
            if (glyphs.Count == 0 && portrait == null)
            {
                float a = Math.Max(2, Height*.105f);
                using (var brush = new SolidBrush(Ui.ColorPair(0x8493A7, 0x9BA9BD, dark)))
                    for (int i = 0; i < 4; i++) g.FillEllipse(brush, Width/2f + (i%2-1)*a*1.6f, Height/2f + (i/2-1)*a*1.6f, a, a);
            }
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible && motion != null) motion.Stop();
            if (!Visible && portrait != null) portrait.Settle();
        }

        internal void RestorePosition(DisplayOptions options, Screen origin)
        {
            if (Docked) { AnchorToTaskbar(); return; }
            var p = new Point(origin.WorkingArea.Right - Width - 12, origin.WorkingArea.Top + 12);
            if (options.FloatX.HasValue && options.FloatY.HasValue) p = new Point(options.FloatX.Value, options.FloatY.Value);
            Location = FitToScreen(p, Size, Screen.FromPoint(p).WorkingArea);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct AppBarData
        {
            public uint Size;
            public IntPtr Window;
            public uint Callback, Edge;
            public int Left, Top, Right, Bottom;
            public IntPtr Parameter;
        }
        [DllImport("shell32.dll")] private static extern UIntPtr SHAppBarMessage(uint message, ref AppBarData data);

        internal static Point DockPosition(Rectangle work, Size size, int inset)
        {
            return FitToScreen(new Point(work.Right - size.Width - inset, work.Bottom - size.Height - inset), size, work);
        }

        private void AnchorToTaskbar()
        {
            var primary = Screen.PrimaryScreen;
            var work = primary.WorkingArea;
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                // Auto-hide may report the entire screen as the work area. Allow room for the expanded bottom bar.
                var bar = new AppBarData { Size = (uint)Marshal.SizeOf(typeof(AppBarData)) };
                if (SHAppBarMessage(5, ref bar) != UIntPtr.Zero && bar.Edge == 3 && bar.Bottom > bar.Top)
                {
                    int bottom = primary.Bounds.Bottom - (bar.Bottom - bar.Top);
                    if (bottom > work.Top && bottom < work.Bottom) work.Height = bottom - work.Top;
                }
            }
            Point point = DockPosition(work, Size, Math.Max(2, (int)Math.Round(4 * scale)));
            if (Location != point) Location = point;
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (Docked && Visible && (m.Msg == 0x1A || m.Msg == 0x7E || m.Msg == 0x2E0))
                AnchorToTaskbar(); // Work area, display topology or DPI changed.
        }
        internal static Point FitToScreen(Point p, Size size, Rectangle area)
        {
            return new Point(Math.Max(area.Left, Math.Min(p.X, area.Right - size.Width)),
                Math.Max(area.Top, Math.Min(p.Y, area.Bottom - size.Height)));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { motion.Dispose(); tips.Dispose(); menu.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
