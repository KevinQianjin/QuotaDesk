using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Reflection;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class QuotaRing : Control
    {
        private static readonly Dictionary<string, Bitmap> marks = new Dictionary<string, Bitmap>();
        private readonly string service;
        private readonly decimal? percentage;
        private readonly bool split, empty;
        public bool Low { get; set; }
        internal decimal? ShownPercentage { get; private set; }
        internal decimal? Percentage { get { return percentage; } }
        private decimal? start;
        private float highlight;
        public QuotaRing(string service, decimal? percentage, bool split, bool empty)
        {
            this.service = service; this.percentage = percentage; this.split = split; this.empty = empty;
            ShownPercentage = percentage;
            Margin = Padding.Empty; BackColor = Ui.Card;
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint, true);
            AccessibleRole = AccessibleRole.Graphic; AccessibleName = service + " 額度圓環"; TabStop = false;
        }

        internal void StartFrom(QuotaRing previous) { start = previous.ShownPercentage; }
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
            Color accent = Low ? Ui.Warning : Ui.Accent(service);
            Color unused = split && percentage.HasValue ? Ui.ColorPair(0xACCEE9, 0x43556F) : Ui.ColorPair(0xE2E9F1, 0x37445A);
            var core = circle; core.Inflate(-stroke * .85f, -stroke * .85f);
            using (var fill = new SolidBrush(Ui.ColorPair(0xF7F9FC, 0x222F43))) g.FillEllipse(fill, core);
            if (highlight > 0) using (var glow = new SolidBrush(Color.FromArgb((int)(54 * highlight), accent))) g.FillEllipse(glow, core);
            using (var track = new Pen(unused, empty ? stroke * .50f : stroke))
            {
                if (empty) { track.DashPattern = new[] { 1.0f, 1.05f }; track.DashCap = DashCap.Round; }
                g.DrawEllipse(track, circle);
            }
            if (ShownPercentage.HasValue && ShownPercentage.Value > 0)
            {
                Color light = service == Services.Antigravity ? Color.FromArgb(82, 201, 172) :
                    service == Services.Gemini ? Color.FromArgb(131, 109, 237) :
                    service == Services.DeepSeek || service == Services.Kimi ? Color.FromArgb(92, 144, 250) : Color.FromArgb(153, 145, 249);
                if (Low) light = Ui.ColorPair(0xE6A350, 0xFFD098);
                using (var gradient = new LinearGradientBrush(circle, light, accent, 56))
                using (var pen = new Pen(gradient, stroke))
                {
                    if (!split) pen.StartCap = pen.EndCap = LineCap.Round;
                    if (ShownPercentage >= 100) g.DrawEllipse(pen, circle);
                    else g.DrawArc(pen, circle, -90, (float)(ShownPercentage.Value * 3.6m));
                }
            }
            var mark = Mark(service);
            float max = diameter * (service == Services.Codex ? .50f : .425f);
            float size = Math.Min(max / mark.Width, max / mark.Height);
            float w = mark.Width * size, h = mark.Height * size;
            g.DrawImage(mark, new RectangleF((Width-w)/2, (Height-h)/2, w, h));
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
        internal string Caption { get { return caption; } }
        internal string Unit { get { return unit; } }
        internal decimal? Amount { get { return remaining; } }
        internal string ValueText { get { return number.Text; } }
        private bool transitioning;

        internal bool StartChange(QuotaDial previous)
        {
            var before = previous.Amount;
            if (!remaining.HasValue || !before.HasValue || (remaining == before && ring.Percentage == previous.ring.Percentage)) return false;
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
            number = new OverviewLabel(value, Ui.Number, empty ? Ui.Muted : Ui.Ink, true);
            nameLabel = new OverviewLabel(name, Ui.Bold, Ui.Ink, true, true);
            detailLabel = new OverviewLabel(detail, Ui.Small, Ui.Muted, true, true);
            Controls.AddRange(new Control[] { ring, number, nameLabel, detailLabel });
            string accessible = service + " · " + name + "  " + value;
            ring.AccessibleDescription = accessible; tips.SetToolTip(nameLabel, name); tips.SetToolTip(number, value);
            tips.SetToolTip(detailLabel, detail); tips.SetToolTip(ring, split ?
                (service == Services.Kimi ? "深藍代表現金餘額，淺藍代表代金券餘額。" : "深藍代表儲值餘額，淺藍代表贈送餘額。") : accessible);
        }

        internal void ApplyAppearance()
        {
            BackColor = ring.BackColor = Ui.Card;
            nameLabel.ForeColor = Ui.Ink; detailLabel.ForeColor = Ui.Muted;
            number.ForeColor = IsLow ? Ui.Warning : empty ? Ui.Muted : Ui.Ink;
            ring.Invalidate();
        }

        internal void UpdateClock(DisplayOptions options, DateTime now)
        {
            bool elapsed = ResetUtc.HasValue && ResetUtc.Value <= now;
            bool low = !elapsed && !Disabled && options.IsLow(unit, remaining);
            if (low != IsLow)
            {
                IsLow = low; nameLabel.Text = low ? caption + " · 偏低" : caption;
                ring.Low = low && unit == "%"; ApplyAppearance();
            }
            if (ResetUtc.HasValue)
            {
                string when = elapsed ? "已到重設時間，待更新" : LocalTime.Remaining(ResetUtc.Value, now)
                    .Replace("分鐘", "分").Replace(" ", "") + "後重設";
                detailLabel.Text = when + " · " + ResetUtc.Value.ToLocalTime().ToString("MM/dd HH:mm", CultureInfo.InvariantCulture);
            }
        }

        private int CaptionHeight(OverviewLabel label, Font font, float scale)
        {
            if (label.Text.Length == 0) return 0;
            int height = OverviewFonts.Measure(label.Text, font, Width - 4, true).Height;
            return Math.Min((int)Math.Ceiling(58 * scale), height + 3);
        }

        public void Arrange(Rectangle cell, float scale, OverviewFonts fonts)
        {
            Bounds = cell;
            if (Width < 1 || Height < 1) return;
            float density = Math.Min(scale, Math.Min(Width / 116f, Height / 120f));
            int gap = Math.Max(1, (int)Math.Round(4 * density));
            int valueHeight = Math.Max(1, (int)Math.Ceiling(33 * density));
            int nameHeight = CaptionHeight(nameLabel, fonts.At(Ui.Bold, 14 * density), density);
            int detailHeight = ResetUtc.HasValue ? (int)Math.Ceiling(21 * density) :
                CaptionHeight(detailLabel, fonts.At(Ui.Small, 12 * density), density);
            int textHeight = valueHeight + nameHeight + detailHeight;
            // Even a long model name or amount must leave room for its ring.
            float share = Math.Min(1f, Height * .70f / Math.Max(1, textHeight));
            int minLine = Math.Min(6, (Height - 1) / 4);
            valueHeight = Math.Max(minLine, (int)Math.Round(valueHeight * share));
            nameHeight = nameHeight == 0 ? 0 : Math.Max(minLine, (int)Math.Round(nameHeight * share));
            detailHeight = detailHeight == 0 ? 0 : Math.Max(minLine, (int)Math.Round(detailHeight * share));
            textHeight = valueHeight + nameHeight + detailHeight;
            int diameter = Math.Max(0, Math.Min((int)Math.Round(148 * scale), Math.Min(Width - 4, Height - textHeight - gap)));
            int y = Math.Max(0, (Height - diameter - gap - textHeight) / 2);
            ring.SetBounds((Width - diameter) / 2, y, diameter, diameter); y += diameter + gap;
            number.Place(fonts, new Rectangle(0, y, Width, valueHeight), 28 * density); y += valueHeight;
            nameLabel.Place(fonts, new Rectangle(0, y, Width, nameHeight), 14 * density); y += nameHeight;
            detailLabel.Place(fonts, new Rectangle(0, y, Width, detailHeight), 12 * density);
        }

        public static QuotaDial Manual(string service, QuotaRow row, ToolTip tips)
        {
            string value = row.Amount.HasValue ? DisplayAmount(row.Amount.Value)
                + (row.Unit == "%" ? "%" : " " + row.Unit) : "—";
            string reset = row.ResetUtc.HasValue ? "重設 " + LocalTime.Display(row.ResetUtc.Value) : "";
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
            string detail = (service == Services.Kimi ? "現金 " : "儲值 ") + DisplayAmount(paid) +
                (service == Services.Kimi ? "  ·  代金券 " : "  ·  贈送 ") + DisplayAmount(gift);
            return new QuotaDial(service, DisplayAmount(total), money.Currency + " 可用餘額", detail, share, share.HasValue, false, tips)
                { remaining = total, unit = money.Currency };
        }
    }
}
