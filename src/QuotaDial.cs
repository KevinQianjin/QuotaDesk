using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Reflection;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal enum RingEffect { Value, Low, Due, Refilled }

    internal sealed class QuotaRing : Control
    {
        private static readonly Dictionary<string, Bitmap> marks = new Dictionary<string, Bitmap>();
        private readonly string service;
        private readonly decimal? percentage;
        private readonly bool split, empty;
        public bool Low { get; set; }
        internal bool Waiting, Soon;
        internal RingEffect Effect;
        internal decimal? ShownPercentage { get; private set; }
        internal decimal? Percentage { get { return percentage; } }
        private decimal? start;
        private float highlight;
        internal QuotaTarget Target { get; set; }
        internal Scholar Character { get; private set; }
        internal TheatreCue Actor { get; private set; }
        private TheatreCue duet;
        private Scholar first, second;
        private bool pairWaiting;
        internal TheatreCue Timing
        {
            get
            {
                return Actor ?? duet;
            }
        }

        internal void SetDuet(TheatreCue cue, Scholar lead, Scholar partner)
        {
            bool waiting = cue != null && cue.Mood == QuotaMood.Waiting;
            if (duet == cue && first == lead && second == partner && pairWaiting == waiting)
                return;
            duet = cue;
            first = lead;
            second = partner;
            pairWaiting = waiting;
            Invalidate();
        }
        private QuotaMood paintedMood;
        private string quotaDescription, spoken;
        private Action<QuotaRing> greet;
        private bool pressedActor, greetingKeyDown;
        private Point? pressedRing;
        internal void SetActor(Scholar character, TheatreCue cue, Action<QuotaRing> interact = null)
        {
            var mood = cue == null ? QuotaMood.Unknown : cue.Mood;
            greet = interact;
            if (Actor == cue && Character == character && paintedMood == mood) { UpdateReply(); return; }
            if (quotaDescription == null) quotaDescription = AccessibleDescription;
            Character = character; Actor = cue; paintedMood = mood;
            TabStop = cue != null;
            AccessibleRole = cue == null ? AccessibleRole.Graphic : AccessibleRole.PushButton;
            AccessibleName = cue == null || Target == null ? service + Loc.T(" 額度圓環") : Target + " · " + ScholarArt.Names[(int)character];
            if (cue != null) cue.SetCharacter(character);
            else { Cursor = Cursors.Default; pressedActor = greetingKeyDown = false; }
            UpdateReply(true);
            Invalidate();
        }
        internal void UpdateReply(bool force = false)
        {
            string reply = Actor == null ? null : Actor.Reply;
            if (!force && reply == spoken) return;
            spoken = reply;
            AccessibleDescription = Actor == null ? quotaDescription : quotaDescription + " · " + ScholarArt.Names[(int)Character] +
                " · " + ScholarArt.MoodText(paintedMood) + " · " + (reply ?? Loc.T("點人物或按 Enter、空白鍵互動"));
            Invalidate();
            if (IsHandleCreated) AccessibilityNotifyClients(AccessibleEvents.DescriptionChange, -1);
        }
        internal void Greet()
        {
            if (greet != null && Actor != null && Enabled && Visible) greet(this);
        }
        internal Action Details;
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); Cursor = Details!=null || ActorBounds.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            pressedActor = e.Button == MouseButtons.Left && ActorBounds.Contains(e.Location);
            pressedRing=!pressedActor && e.Button==MouseButtons.Left && ClientRectangle.Contains(e.Location)?(Point?)e.Location:null;
            if (pressedActor) Focus();
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            bool activate = pressedActor && e.Button == MouseButtons.Left && ActorBounds.Contains(e.Location);
            bool open=pressedRing.HasValue && Math.Abs(pressedRing.Value.X-e.X)<=SystemInformation.DragSize.Width &&
                Math.Abs(pressedRing.Value.Y-e.Y)<=SystemInformation.DragSize.Height;
            pressedActor = false;pressedRing=null;
            base.OnMouseUp(e);
            if (activate) Greet();
            else if(open && Details!=null && e.Button==MouseButtons.Left && ClientRectangle.Contains(e.Location) && !ActorBounds.Contains(e.Location))Details();
        }
        protected override bool IsInputKey(Keys keyData)
        { return Actor != null && (keyData == Keys.Space || keyData == Keys.Enter) || base.IsInputKey(keyData); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (Actor != null && (e.KeyData == Keys.Space || e.KeyData == Keys.Enter))
            {
                if (!greetingKeyDown) Greet();
                greetingKeyDown = true; e.Handled = true;
            }
            base.OnKeyDown(e);
        }
        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            if (greetingKeyDown && (e.KeyChar == ' ' || e.KeyChar == '\r')) e.Handled = true;
            base.OnKeyPress(e);
        }
        protected override void OnKeyUp(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) greetingKeyDown = false;
            base.OnKeyUp(e);
        }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { greetingKeyDown = false; base.OnLostFocus(e); Invalidate(); }
        private sealed class RingAccessibility : ControlAccessibleObject
        {
            private readonly QuotaRing ring;
            internal RingAccessibility(QuotaRing ring) : base(ring) { this.ring = ring; }
            public override string DefaultAction { get { return ring.Actor == null ? base.DefaultAction : Loc.T("與人物互動"); } }
            public override void DoDefaultAction() { if (ring.Actor != null) ring.Greet(); else base.DoDefaultAction(); }
        }
        protected override AccessibleObject CreateAccessibilityInstance() { return new RingAccessibility(this); }
        internal RectangleF ActorBounds
        {
            get
            {
                return Actor == null ? RectangleF.Empty : PortraitArea;
            }
        }

        private RectangleF PortraitArea
        {
            get
            {
                float diameter = Math.Min(Width, Height) - 2;
                if (diameter < 5)
                    return RectangleF.Empty;
                float left = Width*.5f + diameter*.245f;
                float size = Math.Min(diameter*.82f, Width-left-1);
                if (size < 3) return RectangleF.Empty;
                return new RectangleF(left,(Height+diameter)*.5f-size-1,size,size);
            }
        }
        public QuotaRing(string service, decimal? percentage, bool split, bool empty)
        {
            this.service = service; this.percentage = percentage; this.split = split; this.empty = empty;
            ShownPercentage = percentage;
            Margin = Padding.Empty; BackColor = Ui.Card;
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint, true);
            AccessibleRole = AccessibleRole.Graphic; AccessibleName = service + Loc.T(" 額度圓環"); TabStop = false;
        }

        internal void StartFrom(QuotaRing previous) { start = previous.ShownPercentage; }
        internal void StartClockTurn() { start = percentage; Effect = RingEffect.Due; }
        internal void SetProgress(float progress)
        {
            ShownPercentage = start.HasValue && percentage.HasValue ?
                start.Value + (percentage.Value - start.Value) * (decimal)progress : percentage;
            highlight = 1f - progress; Invalidate();
        }

        internal static Bitmap Mark(string service)
        {
            Bitmap existing;
            if (marks.TryGetValue(service, out existing)) return existing;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("QuotaDesk." + service + ".png"))
            using (var image = new Bitmap(stream)) marks.Add(service, existing = new Bitmap(image));
            return existing;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float diameter = Math.Min(Width, Height) - 2;
            if (diameter < 3) return;
            float stroke = diameter * .066f;
            var circle = new RectangleF((Width - diameter + stroke) / 2, (Height - diameter + stroke) / 2,
                diameter - stroke, diameter - stroke);
            Color accent = Waiting ? Ui.Muted : Low && !split ? Ui.Warning : Ui.Accent(service);
            Color unused = split && percentage.HasValue ? Ui.ColorPair(0xACCEE9, 0x43556F) : Ui.ColorPair(0xE2E9F1, 0x37445A);
            var core = circle; core.Inflate(-stroke * .85f, -stroke * .85f);
            using (var fill = new SolidBrush(Ui.ColorPair(0xF7F9FC, 0x222F43))) g.FillEllipse(fill, core);
            if (highlight > 0 && Effect == RingEffect.Value)
                using (var glow = new SolidBrush(Color.FromArgb((int)(54 * highlight), accent))) g.FillEllipse(glow, core);
            if (highlight > 0 && Effect == RingEffect.Low)
            {
                float pulse = (float)Math.Sin(Math.PI * highlight);
                using (var glow = new Pen(Color.FromArgb((int)(170 * pulse), Ui.Warning), Math.Max(1, stroke * .5f)))
                    g.DrawEllipse(glow, core);
            }
            using (var track = new Pen(unused, empty ? stroke * .50f : stroke))
            {
                if (empty) { track.DashPattern = new[] { 1.0f, 1.05f }; track.DashCap = DashCap.Round; }
                g.DrawEllipse(track, circle);
            }
            if (Low && (split || !percentage.HasValue))
            {
                var rim = circle; rim.Inflate(-stroke * .72f, -stroke * .72f);
                using (var warning = new Pen(Ui.Warning, Math.Max(1,stroke*.28f))) g.DrawEllipse(warning,rim);
            }
            if (ShownPercentage.HasValue && ShownPercentage.Value > 0)
            {
                Color light = service == Services.Antigravity ? Color.FromArgb(82, 201, 172) :
                    service == Services.Gemini ? Color.FromArgb(131, 109, 237) :
                    service == Services.DeepSeek || service == Services.Kimi ? Color.FromArgb(92, 144, 250) : Color.FromArgb(153, 145, 249);
                if (Low && !split) light = Ui.ColorPair(0xE6A350, 0xFFD098);
                if (Waiting) light = accent = Ui.Blend(unused, Ui.Muted, .40f);
                using (var gradient = new LinearGradientBrush(circle, light, accent, 56))
                using (var pen = new Pen(gradient, stroke))
                {
                    if (!split) pen.StartCap = pen.EndCap = LineCap.Round;
                    if (ShownPercentage >= 100) g.DrawEllipse(pen, circle);
                    else g.DrawArc(pen, circle, -90, (float)(ShownPercentage.Value * 3.6m));
                }
            }
            if (Effect == RingEffect.Refilled && highlight > 0 && ShownPercentage.HasValue)
            {
                double angle = ((double)ShownPercentage.Value * 3.6 - 90) * Math.PI / 180;
                float x = Width / 2f + (float)Math.Cos(angle) * circle.Width / 2f;
                float y = Height / 2f + (float)Math.Sin(angle) * circle.Height / 2f;
                float r = stroke * (.25f + .3f * highlight);
                using (var tip = new SolidBrush(Color.FromArgb((int)(240 * highlight), Color.White)))
                    g.FillEllipse(tip, x-r, y-r, 2*r, 2*r);
            }
            var mark = Mark(service);
            float max = diameter * (service == Services.Codex ? .50f : .425f);
            float size = Math.Min(max / mark.Width, max / mark.Height);
            float w = mark.Width * size, h = mark.Height * size;
            g.DrawImage(mark, new RectangleF((Width-w)/2, (Height-h)/2, w, h));
            if (Waiting || Soon)
            {
                float radius = Math.Max(2, diameter * .095f);
                float x = Width / 2f + diameter * .32f, y = Height / 2f - diameter * .32f;
                double angle = -Math.PI / 2 + (Waiting && Effect == RingEffect.Due ? 2 * Math.PI * (1 - highlight) : 0);
                using (var face = new SolidBrush(Ui.Card))
                using (var hand = new Pen(Waiting ? Ui.Muted : Ui.Accent(service), Math.Max(1, radius * .18f)))
                {
                    g.FillEllipse(face, x-radius, y-radius, 2*radius, 2*radius);
                    g.DrawEllipse(hand, x-radius, y-radius, 2*radius, 2*radius);
                    g.DrawLine(hand, x, y, x + (float)Math.Cos(angle)*radius*.68f, y + (float)Math.Sin(angle)*radius*.68f);
                    g.DrawLine(hand, x, y, x + radius*.42f, y + radius*.22f);
                }
            }
            if (duet != null && duet.DuetProgress >= 0 && (Actor == null || Actor.ReplyProgress < 0))
            {
                ScholarArt.DrawDuet(g, PortraitArea, ClientSize, Font, first, second, QuotaPoint.Value(percentage.GetValueOrDefault(), "%"), duet.DuetProgress, duet.DuetMoves);
                return;
            }

            if (duet != null && pairWaiting && Actor == null)
                ScholarArt.Draw(g, PortraitArea, first, QuotaMood.Waiting, -1, PortraitArea.Width < diameter * .53f);
            var actorArea = ActorBounds;
            if (!actorArea.IsEmpty)
            {
                bool compact = actorArea.Width < diameter*.53f;
                float reply = Actor.ReplyProgress;
                if (reply >= 0)
                    ScholarArt.DrawReply(g, actorArea, ClientSize, Font, Character, Actor.ReplyIndex, reply, Actor.ReplyMoves, compact);
                else if (Actor.Idle && Actor.Progress < 0) ScholarArt.DrawIdle(g, actorArea, Character, Actor.Mood, compact);
                else ScholarArt.Draw(g, actorArea, Character, Actor.Mood, Actor.Progress, compact);
                if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Round(actorArea), Ui.Ink, Ui.Card);
            }
        }
    }

    internal sealed class QuotaDial : Panel
    {
        private readonly QuotaRing ring;
        private readonly OverviewLabel number, nameLabel, detailLabel;
        private readonly string caption;
        private readonly bool empty;
        private string unit;
        private decimal? remaining;
        internal DateTime? ResetUtc { get; private set; }
        internal bool IsLow { get; private set; }
        internal bool Disabled { get { return caption.EndsWith("（已停用）", StringComparison.Ordinal); } }
        internal QuotaRing Ring { get { return ring; } }
        internal string WindowName { get { return Disabled ? caption.Substring(0, caption.Length - Loc.T("（已停用）").Length) : caption; } }
        internal string Caption { get { return caption; } }
        internal string Unit { get { return unit; } }
        internal decimal? Amount { get { return remaining; } }
        internal string ValueText { get { return number.Text; } }
        internal decimal? Paid { get; private set; }

        private Action<QuotaTarget> replay;
        internal void SetReplay(Action<QuotaTarget> action)
        {
            replay = action;
            number.Cursor = action == null ? Cursors.Default : Cursors.Hand;
            number.AccessibleDescription = action == null ? null : Loc.T("點擊查看額度回放，亦可從額度圈選單開啟。");
        }
        private bool transitioning;

        internal bool StartChange(QuotaDial previous, DateTime? reported, DateTime now)
        {
            if (Disabled || !remaining.HasValue || !previous.Amount.HasValue) return false;
            if (ring.Waiting)
            {
                if (previous.ring.Waiting) return false;
                ring.Effect = RingEffect.Due;
            }
            else if (TheatreCue.NextCycle(previous.ResetUtc, ResetUtc, reported, now)) ring.Effect = RingEffect.Refilled;
            else if (IsLow && !previous.IsLow) ring.Effect = RingEffect.Low;
            else if (remaining == previous.Amount && ring.Percentage == previous.ring.Percentage) return false;
            else ring.Effect = RingEffect.Value;
            transitioning = true; ring.StartFrom(previous.ring); return true;
        }

        internal void Advance(float progress)
        {
            if (!transitioning) return;
            ring.SetProgress(progress); transitioning = progress < 1f;
        }

        public QuotaDial(string service, string value, string name, string detail, decimal? percentage,
            bool split, bool empty, ToolTip tips)
        {
            BackColor = Ui.Card; Margin = Padding.Empty; caption = name; this.empty = empty;
            ring = new QuotaRing(service, percentage, split, empty);
            number = new OverviewLabel(value, TextRole.Number, empty ? Ui.Muted : Ui.Ink, true);
            number.Click += (s, e) =>
            {
                if (replay != null && ring.Target != null)
                    replay(ring.Target);
            };
            nameLabel = new OverviewLabel(name, TextRole.Bold, Ui.Ink, true, true);
            detailLabel = new OverviewLabel(detail, TextRole.Small, Ui.Muted, true, true);
            Controls.AddRange(new Control[] { ring, number, nameLabel, detailLabel });
            string accessible = service + " · " + name + "  " + value;
            ring.AccessibleDescription = accessible; tips.SetToolTip(nameLabel, name); tips.SetToolTip(number, value);
            tips.SetToolTip(detailLabel, detail); tips.SetToolTip(ring, split ?
                (service == Services.Kimi ? Loc.T("深藍代表現金餘額，淺藍代表代金券餘額。") : Loc.T("深藍代表儲值餘額，淺藍代表贈送餘額。")) : accessible);
        }

        internal void ApplyAppearance()
        {
            BackColor = ring.BackColor = Ui.Card;
            nameLabel.ForeColor = Ui.Ink; detailLabel.ForeColor = Ui.Muted;
            number.ForeColor = IsLow ? Ui.Warning : empty || ring.Waiting ? Ui.Muted : Ui.Ink;
            ring.Invalidate();
        }

        private bool clockInitialized;
        internal bool UpdateClock(DisplayOptions options, DateTime now, bool animate = false)
        {
            bool elapsed = !Disabled && ResetUtc.HasValue && ResetUtc.Value <= now;
            bool soon = !Disabled && !elapsed && ResetUtc.HasValue && ResetUtc.Value - now <= TimeSpan.FromMinutes(10);
            bool turn = clockInitialized && animate && !ring.Waiting && elapsed;
            clockInitialized = true;
            bool low = !elapsed && !Disabled && options.IsLow(unit, remaining);
            if (low != IsLow || elapsed != ring.Waiting || soon != ring.Soon)
            {
                IsLow = low; nameLabel.Text = low ? caption + Loc.T(" · ↓ 偏低") : caption;
                ring.Low = low; ring.Waiting = elapsed; ring.Soon = soon; ApplyAppearance();
            }
            if (Disabled && ResetUtc.HasValue) detailLabel.Text = Loc.T("重設 ") + LocalTime.Display(ResetUtc.Value);
            else if (ResetUtc.HasValue)
            {
                string when = elapsed ? Loc.T("已到重設時間，待回報") : LocalTime.Remaining(ResetUtc.Value, now)
                    .Replace("分鐘", "分").Replace(" ", "") + "後重設";
                if(Loc.English && !elapsed)when="Resets in "+LocalTime.Remaining(ResetUtc.Value,now);
                detailLabel.Text = when + " · " + ResetUtc.Value.ToLocalTime().ToString("MM/dd HH:mm", CultureInfo.InvariantCulture);
            }
            if (turn) { transitioning = true; ring.StartClockTurn(); }
            return turn;
        }

        private int CaptionHeight(string text, Font font, float scale)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            int height = OverviewFonts.Measure(text, font, Width - 4, true).Height;
            return Math.Min((int)Math.Ceiling(58 * scale), height + 3);
        }

        private int MinimumTextHeight(string text, Font font)
        {
            return string.IsNullOrEmpty(text) ? 0 :
                2 + OverviewFonts.Measure(text, font, Math.Max(1, Width - 4), true).Height;
        }

        // The full quota name stays in the tooltip, the details pane and the
        // accessible name. Keep both ends so variants with different suffixes
        // remain distinguishable even with Windows fallback fonts.
        private string FitCaption(string text, Font font, int height)
        {
            if (string.IsNullOrEmpty(text)) return "";
            int width = Math.Max(1, Width - 4);
            Func<string, bool> fits = value =>
            {
                Size size = OverviewFonts.Measure(value, font, width, true);
                return size.Width <= width && size.Height <= height - 2;
            };
            if (fits(text)) return text;
            int[] starts = StringInfo.ParseCombiningCharacters(text);
            int low = 1, high = starts.Length - 1;
            string result = "…";
            while (low <= high)
            {
                int keep = (low + high) / 2;
                string shorter = text.Substring(0, starts[(keep + 1) / 2]) + "…" +
                    (keep < 2 ? "" : text.Substring(starts[starts.Length - keep / 2]));
                if (fits(shorter)) { result = shorter; low = keep + 1; }
                else high = keep - 1;
            }
            return result;
        }

        public void Arrange(Rectangle cell, float scale, OverviewFonts fonts)
        {
            Bounds = cell;
            if (Width < 1 || Height < 1) return;
            float density = Math.Min(scale, Math.Min(Width / 116f, Height / 120f));
            ring.Font = fonts.At(Ui.Bold, Math.Max(6, 12 * density));
            int gap = Math.Max(1, (int)Math.Round(4 * density));
            int valueHeight = Math.Max(1, (int)Math.Ceiling(44 * density));
            string fullName = IsLow ? caption + Loc.T(" · ↓ 偏低") : caption;
            int nameHeight = CaptionHeight(fullName, fonts.At(Ui.Bold, 14 * density), density);
            int detailHeight = ResetUtc.HasValue ? (int)Math.Ceiling(21 * density) :
                CaptionHeight(detailLabel.Text, fonts.At(Ui.Small, 12 * density), density);
            int textHeight = valueHeight + nameHeight + detailHeight;
            // Even a long model name or amount must leave room for its ring.
            float share = Math.Min(1f, Height * .70f / Math.Max(1, textHeight));
            int minLine = Math.Min(6, (Height - 1) / 4);
            valueHeight = Math.Max(minLine, (int)Math.Round(valueHeight * share));
            nameHeight = nameHeight == 0 ? 0 : Math.Max(minLine, (int)Math.Round(nameHeight * share));
            detailHeight = detailHeight == 0 ? 0 : Math.Max(minLine, (int)Math.Round(detailHeight * share));
            // Windows may use a fallback CJK face whose smallest wrapped glyphs are taller than the nominal font.
            int minimumDetail = MinimumTextHeight(detailLabel.Text, fonts.At(Ui.Small, 1));
            int minimumValue = MinimumTextHeight(number.Text, fonts.At(Ui.Number, 1));
            // Reserve the ring, amount and reset line before measuring the visible
            // caption. An unabridged name can otherwise consume the reset line.
            int nameBudget = Height - gap - 5 - minimumDetail - minimumValue;
            int captionBox = Math.Min(nameHeight, nameBudget);
            Font captionFont = fonts.At(Ui.Bold, Math.Min(7, 14 * density));
            string visibleName = FitCaption(fullName, captionFont, captionBox);
            int minimumName = MinimumTextHeight(visibleName, fonts.At(Ui.Bold, 1));
            int spare = nameBudget - minimumName;
            if (spare >= 0 && (nameHeight < minimumName || detailHeight < minimumDetail || valueHeight < minimumValue))
            {
                int extraValue = Math.Max(0, valueHeight - minimumValue), extraName = Math.Max(0, nameHeight - minimumName);
                int extraDetail = Math.Max(0, detailHeight - minimumDetail);
                float fraction = Math.Min(1f, (float)spare / Math.Max(1, extraValue + extraName + extraDetail));
                valueHeight = minimumValue + (int)(extraValue * fraction);
                nameHeight = minimumName + (int)(extraName * fraction);
                detailHeight = minimumDetail + (int)(extraDetail * fraction);
            }
            textHeight = valueHeight + nameHeight + detailHeight;
            int diameter = Math.Max(0, Math.Min((int)Math.Round(148 * scale), Math.Min(Width - 4, Height - textHeight - gap)));
            int y = Math.Max(0, (Height - diameter - gap - textHeight) / 2);
            int surfaceWidth = ring.Actor == null ? diameter : Width;
            ring.SetBounds((Width - surfaceWidth) / 2, y, surfaceWidth, diameter); y += diameter + gap;
            number.Place(fonts, new Rectangle(0, y, Width, valueHeight), 35 * density); y += valueHeight;
            nameLabel.AccessibleName = fullName;
            nameLabel.Text = nameHeight < captionBox ? FitCaption(fullName, captionFont, nameHeight) : visibleName;
            nameLabel.Place(fonts, new Rectangle(0, y, Width, nameHeight), 14 * density); y += nameHeight;
            detailLabel.Place(fonts, new Rectangle(0, y, Width, detailHeight), 12 * density);
        }

        internal int ValueTop { get { return number.Top; } }

        internal void AlignValue(int top)
        {
            int delta = number.Top - top;
            if (delta <= 0) return;
            int gap = number.Top - ring.Bottom;
            int diameter = Math.Max(0, Math.Min(ring.Height, top - gap));
            int width = ring.Actor == null ? diameter : Width;
            ring.SetBounds((Width - width) / 2, Math.Max(0, top - gap - diameter), width, diameter);
            number.Top -= delta; nameLabel.Top -= delta; detailLabel.Top -= delta;
        }

        public static QuotaDial Manual(string service, QuotaRow row, ToolTip tips)
        {
            string value = row.Amount.HasValue ? DisplayAmount(row.Amount.Value)
                + (row.Unit == "%" ? "%" : " " + row.Unit) : "—";
            string reset = row.ResetUtc.HasValue ? Loc.T("重設 ") + LocalTime.Display(row.ResetUtc.Value) : "";
            return new QuotaDial(service, value, row.Name, reset, row.Unit == "%" ? row.Amount : null, false, !row.Amount.HasValue, tips)
                { remaining = row.Amount, unit = row.Unit, ResetUtc = row.ResetUtc };
        }
        internal static string DisplayAmount(decimal value)
        {
            return decimal.Round(value, 2, MidpointRounding.AwayFromZero).ToString("0.00", CultureInfo.InvariantCulture);
        }

        public static QuotaDial Balance(string service, Money money, ToolTip tips)
        {
            decimal total = decimal.Parse(money.Total, CultureInfo.InvariantCulture);
            decimal paid = decimal.Parse(money.ToppedUp, CultureInfo.InvariantCulture);
            decimal gift = decimal.Parse(money.Granted, CultureInfo.InvariantCulture);
            decimal? share = null;
            if (total > 0 && paid >= 0 && paid <= total && gift >= 0 && gift == total - paid)
                share = (paid / total) * 100;
            string detail = (service == Services.Kimi ? Loc.T("現金 ") : Loc.T("儲值 ")) + DisplayAmount(paid) +
                (service == Services.Kimi ? Loc.T("  ·  代金券 ") : Loc.T("  ·  贈送 ")) + DisplayAmount(gift);
            return new QuotaDial(service, DisplayAmount(total), money.Currency + Loc.T(" 可用餘額"), detail, share, share.HasValue, false, tips)
                {
                remaining = total,
                unit = money.Currency,
                Paid = paid
            };
        }
    }
}
