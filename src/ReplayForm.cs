using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class ReplayPlot : Control
    {
        internal List<QuotaPoint> Points = new List<QuotaPoint>();
        internal DateTime From, To;
        internal int Selected;
        internal QuotaTarget Target;
        internal event Action<int> Pick;
        private struct TracePoint
        {
            public int Index;
            public bool Break, Mark;
        }

        private readonly List<TracePoint> trace = new List<TracePoint>();
        private List<QuotaPoint> cached;
        private int cachedWidth;
        private decimal min, max;
        internal ReplayPlot()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            AccessibleName = Loc.T("真實回報時間走勢");
            AccessibleRole = AccessibleRole.Chart;
        }

        private RectangleF Plot
        {
            get
            {
                return new RectangleF(10, 8, Math.Max(1, Width - 20), Math.Max(1, Height - 34));
            }
        }

        private void PrepareTrace()
        {
            if (cached == Points && cachedWidth == Width)
                return;
            cached = Points;
            cachedWidth = Width;
            trace.Clear();
            if (Points.Count == 0)
                return;
            min = Target.Unit == "%" ? 0 : Points.Min(p => p.Amount);
            max = Target.Unit == "%" ? 100 : Points.Max(p => p.Amount);
            if (max == min)
            {
                if (min > 0)
                    min = Math.Max(0, min - 1);
                else
                    max = min + 1;
            }

            int first = 0, low = 0, high = 0, column = -1;
            bool cut = true, mark = false;
            // Keep extrema within each horizontal pixel. The slider still visits every report.
            Action<int> flush = last =>
            {
                foreach (int i in new[] { first, low, high, last }.Distinct().OrderBy(i => i))
                    trace.Add(new TracePoint { Index = i, Break = i == first && cut, Mark = i == first && mark });
            };
            double span = (To - From).TotalSeconds;
            float width = Plot.Width;
            for (int i = 0; i < Points.Count; i++)
            {
                var p = Points[i];
                var previous = i == 0 ? null : Points[i - 1];
                bool marked = QuotaPoint.Change(Target, previous, p).Length > 0;
                bool disconnected = !QuotaHistory.Connected(previous, p) || marked;
                int x = (int)(width * (p.Time - From).TotalSeconds / span);
                if (x != column || disconnected)
                {
                    if (i > 0)
                        flush(i - 1);
                    column = x;
                    first = low = high = i;
                    cut = disconnected;
                    mark = marked;
                }
                else
                {
                    if (p.Amount < Points[low].Amount)
                        low = i;
                    if (p.Amount > Points[high].Amount)
                        high = i;
                }
            }

            flush(Points.Count - 1);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || Points.Count == 0 || Pick == null)
                return;
            var plot = Plot;
            var ticks = From.Ticks + (long)((To.Ticks - From.Ticks) * Math.Max(0, Math.Min(1, (e.X - plot.Left) / plot.Width)));
            int nearest = Points.BinarySearch(new QuotaPoint { Time = new DateTime(ticks, DateTimeKind.Utc) }, Comparer<QuotaPoint>.Create((a, b) => a.Time.CompareTo(b.Time)));
            if (nearest < 0)
            {
                nearest = ~nearest;
                if (nearest == Points.Count || (nearest > 0 && ticks - Points[nearest - 1].Time.Ticks < Points[nearest].Time.Ticks - ticks))
                    nearest--;
            }

            Pick(nearest);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var box = Plot;
            g.Clear(Ui.Card);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var guide = new Pen(Ui.Line))
                for (int i = 0; i < 3; i++)
                    g.DrawLine(guide, box.Left, box.Top + box.Height * i / 2, box.Right, box.Top + box.Height * i / 2);
            TextRenderer.DrawText(g, From.ToLocalTime().ToString("MM/dd HH:mm"), Ui.Small, new Point(5, (int)box.Bottom + 2), Ui.Muted);
            TextRenderer.DrawText(g, To.ToLocalTime().ToString("MM/dd HH:mm"), Ui.Small, new Rectangle(0, (int)box.Bottom + 2, Width - 5, 24), Ui.Muted, TextFormatFlags.Right);
            if (Points.Count == 0)
                return;
            PrepareTrace();
            Func<QuotaPoint, PointF> xy = p => new PointF(box.Left + box.Width * (float)((p.Time - From).TotalSeconds / (To - From).TotalSeconds),
                box.Bottom - box.Height * (float)((p.Amount - min) / (max - min)));
            var color = Ui.Accent(Target.Service);
            using (var line = new Pen(color, 1.7f))
            using (var dot = new SolidBrush(color))
            using (var marker = new SolidBrush(Ui.Warning))
            {
                PointF previous = PointF.Empty;
                foreach (var item in trace)
                {
                    var at = xy(Points[item.Index]);
                    if (!item.Break)
                        g.DrawLine(line, previous, at);
                    if (item.Mark)
                        g.FillPolygon(marker, new[] { new PointF(at.X, at.Y - 4), new PointF(at.X + 4, at.Y), new PointF(at.X, at.Y + 4), new PointF(at.X - 4, at.Y) });
                    else
                        g.FillEllipse(dot, at.X - 1.8f, at.Y - 1.8f, 3.6f, 3.6f);
                    previous = at;
                }

                if (Selected >= 0 && Selected < Points.Count)
                {
                    var at = xy(Points[Selected]);
                    using (var ring = new Pen(Ui.Ink, 2))
                        g.DrawEllipse(ring, at.X - 5, at.Y - 5, 10, 10);
                }
            }
        }
    }

    internal sealed class ReplayForm : Form
    {
        private readonly QuotaHistory history;
        private readonly QuotaSeries series;
        private readonly DisplayOptions options;
        private readonly DateTime now;
        private readonly ComboBox period = new ComboBox
        {
            Name = "ReplayRange",
            AccessibleName = Loc.T("回放範圍"),
            DropDownStyle = ComboBoxStyle.DropDownList,
            Dock = DockStyle.Right,
            Width = 128
        };
        private readonly TrackBar slider = new TrackBar
        {
            Name = "ReplayTime",
            AccessibleName = Loc.T("依時間選擇實際回報"),
            Dock = DockStyle.Fill,
            TickStyle = TickStyle.None
        };
        private readonly ReplayPlot plot = new ReplayPlot();
        private readonly Panel scene = Ui.Table(1, 1);
        private readonly Label amount = Ui.Label("", Ui.Number, Ui.Ink), detail = Ui.Label("", Ui.Small, Ui.Muted);
        private QuotaRing ring;
        internal ReplayForm(QuotaHistory history, QuotaSeries series, QuotaTarget target, DisplayOptions options, DateTime now)
        {
            this.history = history;
            this.series = series;
            this.options = options;
            this.now = now;
            plot.Target = target;
            var grid = QuotaToolUi.Layout(this, Loc.T("額度回放"), new Size(590, 458), 40, 113, -1, 36, 36, 38);
            var top = Ui.Table(2, 1);
            Ui.Col(top, -72);
            Ui.Col(top, -28);
            Ui.Row(top, -1);
            top.Controls.Add(Ui.Label(target.ToString(), Ui.Title, Ui.Ink), 0, 0);
            period.Items.AddRange(new[] { Loc.T("最近 24 小時"), Loc.T("最近 7 天") });
            top.Controls.Add(period, 1, 0);
            grid.Controls.Add(top, 0, 0);
            var item = Ui.Table(2, 2);
            Ui.Col(item, 175);
            Ui.Col(item, -100);
            Ui.Row(item, -1);
            Ui.Row(item, -1);
            item.Controls.Add(scene, 0, 0);
            item.SetRowSpan(scene, 2);
            amount.Name = "ReplayValue";
            detail.Name = "ReplayDate";
            item.Controls.Add(amount, 1, 0);
            item.Controls.Add(detail, 1, 1);
            grid.Controls.Add(item, 0, 1);
            grid.Controls.Add(plot, 0, 2);
            grid.Controls.Add(slider, 0, 3);
            grid.Controls.Add(Ui.Label(Loc.T("圓點代表實際回報，菱形標出新週期或餘額增加。間隔超過 15 分鐘會留白。"), Ui.Small, Ui.Muted), 0, 4);
            grid.Controls.Add(QuotaToolUi.CloseButton(this), 0, 5);
            slider.ValueChanged += (s, e) => ShowPoint();
            plot.Pick += i => slider.Value = i;
            period.SelectedIndexChanged += (s, e) => LoadRange();
            period.SelectedIndex = 0;
        }

        private void LoadRange()
        {
            plot.From = now.AddDays(period.SelectedIndex == 0 ? -1 : -7);
            plot.To = now;
            plot.Points = history.Range(series, plot.From, plot.To);
            slider.Maximum = Math.Max(0, plot.Points.Count - 1);
            slider.Enabled = plot.Points.Count > 1;
            slider.Value = slider.Maximum;
            ShowPoint();
        }

        private void ShowPoint()
        {
            if (ring != null)
            {
                ring.Dispose();
                ring = null;
            }

            plot.Selected = slider.Value;
            plot.Invalidate();
            if (plot.Points.Count == 0)
            {
                amount.Text = Loc.T("尚無回報");
                detail.Text = history.Problem ?? Loc.T("開啟回放後，收到的額度會記錄在這台電腦。");
                return;
            }

            var p = plot.Points[slider.Value];
            var target = plot.Target;
            bool percent = target.Unit == "%";
            bool split = !percent && p.Amount > 0 && p.Paid >= 0 && p.Paid <= p.Amount;
            decimal? arc = percent ? p.Amount : split ? 100 * (p.Paid / p.Amount) : null;
            ring = new QuotaRing(target.Service == Services.Other ? Services.Antigravity : target.Service, arc, split, false)
            {
                Dock = DockStyle.Fill,
                Target = target
            };
            scene.Controls.Add(ring);
            var mood = TheatreCue.Classify(options, target.Unit, p.Amount, p.Reset <= p.Time, false);
            ring.Low = mood == QuotaMood.Low;
            ring.Waiting = mood == QuotaMood.Waiting;
            if (options.Theatre != TheatreMode.Off)
            {
                var cue = new TheatreCue();
                cue.Observe(mood, p.Reset, p.Time, p.Time, false);
                ring.SetActor(options.CharacterForQuota(target), cue);
                ring.TabStop = false;
            }

            string change = QuotaPoint.Change(target, slider.Value == 0 ? null : plot.Points[slider.Value - 1], p);
            amount.Text = QuotaPoint.Value(p.Amount, target.Unit);
            detail.Text = LocalTime.Display(p.Time) + "  ·  " + (slider.Value + 1) + " / " + plot.Points.Count + (change.Length == 0 ? "" : "\n" + change);
        }
    }
}
