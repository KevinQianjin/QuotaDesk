using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class OverviewPanel : Panel
    {
        // Two consecutive Google cards can share a surface. All other cards keep the chosen reading order.
        private sealed class Band
        {
            public ServiceCard Left, Right;
            public Surface First, Second;
            public OverviewLabel Heading;
            public Panel Divider, Middle;
            public int LeftWidth, RightWidth, Chrome, Weight;
            public ServiceCard.ChromeSize Shared;
        }

        private readonly OverviewFonts fonts = new OverviewFonts();
        private readonly Dictionary<string, ServiceCard> cards;
        private readonly List<Band> bands = new List<Band>();
        private readonly Panel hidden = new Panel { Visible = false };
        private readonly Surface masthead = new Surface { Frosted=true, Dock = DockStyle.None, CornerRadius = 23, BackColor = Ui.Card };
        private readonly OverviewLabel title = new OverviewLabel(Loc.T("額度總覽"), TextRole.Large, Ui.Ink), footer;
        private readonly OverviewLabel summary = new OverviewLabel("", TextRole.Small, Ui.Muted) { Name = "OverviewSummary" };
        private readonly OverviewLabel empty = new OverviewLabel(Loc.T("目前沒有顯示卡片。可在「設定 → 一般 → 額度卡片與排序」選擇服務。"), TextRole.Body, Ui.Muted, true, true);
        private readonly Button refresh, settings, workButton, studioButton,crewButton;
        private readonly PictureBox icon;
        private Dictionary<QuotaTarget, TheatreCue> cues = new Dictionary<QuotaTarget, TheatreCue>();
        private readonly List<QuotaRing> playing = new List<QuotaRing>();
        private readonly Timer theatreTimer = new Timer { Interval = TheatreCue.FrameMs };
        internal int NextClockMs { get; private set; }
        private string[] visibleIds;
        private DisplayOptions display;
        private bool ready, arranging;
        internal event Action<DateTime> StatusChanged;

        internal List<GlanceReading> Glance(DateTime now)
        {
            return visibleIds == null ? new List<GlanceReading>() : visibleIds.Select(id => cards[id].Glance(now)).ToList();
        }

        public OverviewPanel(Icon appIcon, Button refresh, Button settings, OverviewLabel footer, Dictionary<string, ServiceCard> cards, Button workButton = null, Button studioButton = null,Button crewButton=null)
        {
            this.crewButton=crewButton;this.workButton=workButton;this.studioButton=studioButton;
            this.refresh = refresh; this.settings = settings; this.footer = footer; this.cards = cards;
            Dock = DockStyle.Fill; DoubleBuffered = true; BackColor = Ui.Page;
            foreach (var button in new[] { refresh, settings }) { button.AutoSize = false; button.Margin = button.Padding = Padding.Empty; }
            icon = new PictureBox { Image = appIcon.ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom, TabStop = false, BackColor = Ui.Card };
            icon.BackColor=title.BackColor=summary.BackColor=Color.Transparent;
            ((SoftButton)refresh).SetColors(ButtonTone.Secondary); ((SoftButton)settings).SetColors(ButtonTone.Quiet);
            theatreTimer.Tick += (s,e) => AdvanceTheatre();
            masthead.Controls.AddRange(new Control[] { icon, title, summary, settings, refresh });
            Controls.AddRange(new Control[] { masthead, footer, empty, hidden });
            foreach(var button in new[]{workButton,studioButton,crewButton}.Where(b=>b!=null))
            { button.AutoSize=false;button.Padding=Padding.Empty;((SoftButton)button).Pill=true;Controls.Add(button); }
            foreach (var card in cards.Values) { hidden.Controls.Add(card); card.ContentChanged += Reflow; }
            if(studioButton!=null && workButton==null && crewButton==null)
            {
                masthead.Controls.Add(studioButton);((SoftButton)studioButton).Pill=false;
            }
            icon.Visible=false;
            ready = true;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {if(!GlassMaterial.Background(e.Graphics,this))base.OnPaintBackground(e);}
        private Surface SurfaceFor(ServiceCard card)
        {
            var surface = new Surface { Dock = DockStyle.None, CornerRadius = 23 };
            Controls.Add(surface); surface.Controls.Add(card);
            return surface;
        }

        public void SetOrder(DisplayOptions options)
        {
            display = options;
            var ids = options.Order.Where(id => !options.Hidden.Contains(id)).ToArray();
            if (visibleIds != null && ids.SequenceEqual(visibleIds)) { Reflow(); return; }
            visibleIds = ids;
            SuspendLayout();
            try
            {
                foreach (var card in cards.Values) if (card.Parent != hidden) hidden.Controls.Add(card);
                foreach (var row in bands)
                {
                    row.First.Dispose();
                    if (row.Second != null) row.Second.Dispose();
                }
                bands.Clear();
                for (int i = 0; i < ids.Length; i += 2)
                {
                    var band = new Band { Left = cards[ids[i]] };
                    band.First = SurfaceFor(band.Left);
                    if (i + 1 < ids.Length)
                    {
                        band.Right = cards[ids[i + 1]];
                        bool google = (ids[i] == Services.Gemini && ids[i+1] == Services.Antigravity) ||
                            (ids[i+1] == Services.Gemini && ids[i] == Services.Antigravity);
                        if (google)
                        {
                            band.Heading = new OverviewLabel("Google Gemini", TextRole.Heading, Ui.Ink);
                            band.Divider = new Panel { BackColor = Ui.Line }; band.Middle = new Panel { BackColor = Ui.Line };
                            band.First.Controls.AddRange(new Control[] { band.Right, band.Heading, band.Divider, band.Middle });
                        }
                        else band.Second = SurfaceFor(band.Right);
                    }
                    bands.Add(band);
                }
                empty.Visible = bands.Count == 0;
            }
            finally { ResumeLayout(false); }
            Reflow();
        }

        private bool covered,animateRings;
        internal void SetMotion(bool animate)
        {
            animateRings=animate;
            foreach(var card in cards.Values)card.SetMotion(animate && !covered);
        }
        internal void SetCovered(bool value)
        {
            if(covered==value || IsDisposed || Disposing)return;
            covered=value;SetMotion(animateRings);
            if(value)theatreTimer.Stop();
            else{UpdateClock(DateTime.UtcNow);Invalidate(true);}
        }
        internal void ResetTheatre()
        {
            theatreTimer.Stop(); playing.Clear(); cues.Clear();
            foreach (var card in cards.Values)
                foreach (var dial in card.Dials)
                {
                    dial.Ring.SetActor(Scholar.Einstein, null);
                    dial.Ring.SetDuet(null, 0, 0);
                }
        }

        private void Greet(QuotaRing ring)
        {
            if (display.Theatre == TheatreMode.Off || ring.Actor == null) return;
            ring.Actor.Greet(ring.Character, display.Theatre >= TheatreMode.Animated && Ui.AllowsMotion());
            ring.UpdateReply(); ring.Invalidate();
            if (!playing.Contains(ring)) playing.Add(ring);
            ScheduleTheatre();
        }

        private void ScheduleTheatre()
        {
            if (covered || playing.Count == 0) { theatreTimer.Stop(); return; }
            // A still reply needs only one wake-up when its bubble expires.
            int delay = playing.Min(r => r.Timing == null ? 1 : Math.Max(1, r.Timing.NextFrameMs));
            if (theatreTimer.Interval != delay) theatreTimer.Interval = delay;
            theatreTimer.Start();
        }
        private void AdvanceTheatre()
        {
            if (!Visible || (FindForm() != null && FindForm().WindowState == FormWindowState.Minimized))
            { ResetTheatre(); return; }
            bool systemMotion = Ui.AllowsMotion();
            bool motion = display.Theatre >= TheatreMode.Animated && systemMotion;
            for (int i = playing.Count-1; i >= 0; i--)
            {
                var ring = playing[i];
                if (ring.IsDisposed || ring.Timing == null)
                {
                    playing.RemoveAt(i);
                    continue;
                }

                if (!motion)
                    ring.Timing.ReduceMotion();
                if (!systemMotion || !display.MotionEnabled || display.Theatre == TheatreMode.Still)
                    ring.Timing.StillDuet();
                ring.UpdateReply(); ring.Invalidate();
                if (ring.Timing.NextFrameMs == 0)
                    playing.RemoveAt(i);
            }
            ScheduleTheatre();
        }

        private void UpdateTheatre(DateTime now)
        {
            bool solo = display.Theatre != TheatreMode.Off;
            if (!solo && !display.Duets)
            {
                if (cues.Count != 0) ResetTheatre();
                return;
            }
            var form = FindForm();
            bool onScreen = Visible && Enabled && IsHandleCreated && (form == null || form.WindowState != FormWindowState.Minimized);
            bool systemMotion = onScreen && Ui.AllowsMotion(), motion = display.Theatre >= TheatreMode.Animated && systemMotion;
            var current = new Dictionary<QuotaTarget, TheatreCue>();
            playing.Clear();
            foreach (string id in visibleIds)
            {
                var card = cards[id];
                foreach (var dial in card.Dials)
                {
                    var ring = dial.Ring; var target = ring.Target;
                    if (target == null || dial.Disabled || (!dial.Amount.HasValue && !(dial.ResetUtc <= now)))
                    {
                        ring.SetActor(Scholar.Einstein, null);
                        ring.SetDuet(null, 0, 0);
                        continue;
                    }
                    TheatreCue cue;
                    if (!cues.TryGetValue(target, out cue) || cue.SourceScope != card.SourceScope)
                        cue = new TheatreCue
                        {
                            SourceScope = card.SourceScope
                        };
                    bool duet = display.Duets && onScreen && dial.Unit == "%" && card.SourceScope != null && card.SourceScope != "manual";
                    cue.Observe(TheatreCue.Classify(display, dial.Unit, dial.Amount, dial.ResetUtc <= now, false),
                        dial.ResetUtc, card.ReportTime, now, motion, duet && dial.Amount > 0, systemMotion && display.Theatre != TheatreMode.Still && display.MotionEnabled);
                    cue.Idle = motion && display.Theatre == TheatreMode.Continuous;
                    current.Add(target, cue);
                    ring.SetActor(display.CharacterForQuota(target), solo ? cue : null, solo ? (Action<QuotaRing>)Greet : null);
                    ring.SetDuet(duet ? cue : null, display.FirstActor, display.SecondActor);
                    if (cue.NextFrameMs > 0) { ring.Invalidate(); playing.Add(ring); }
                }
            }
            cues = current; ScheduleTheatre();
        }

        private static int SplitWidth(int available, int first, int second)
        {
            if (Math.Max(first, second) <= 4) return available / 2;
            double left = Math.Sqrt(Math.Max(1, first)), right = Math.Sqrt(Math.Max(1, second));
            return (int)Math.Round(available * Math.Min(.68, Math.Max(.32, left / (left + right))));
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Reflow(); }
        protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); Reflow(); }
        private void Reflow() { UpdateClock(DateTime.UtcNow); }

        public void UpdateClock(DateTime now)
        {
            if (!ready || arranging || display == null || IsDisposed || Disposing) return;
            int low = 0;
            QuotaDial soonest = null;
            string service = null;
            // A clock icon can show a service whose dashboard card is hidden.
            NextClockMs = 30000;
            foreach (var card in cards.Values)
            {
                card.UpdateClock(display, now);
                foreach (var dial in card.Dials)
                {
                    if (dial.Disabled || !dial.ResetUtc.HasValue || dial.ResetUtc <= now) continue;
                    var delay = (dial.ResetUtc.Value - now).TotalMilliseconds;
                    if (delay > 600000) delay -= 600000;
                    if (delay < NextClockMs) NextClockMs = Math.Max(50, (int)Math.Ceiling(delay));
                }
            }
            foreach (var id in visibleIds)
            {
                var card = cards[id];
                foreach (var dial in card.Dials)
                {
                    if (dial.IsLow) low++;
                    if (!dial.Disabled && dial.ResetUtc.HasValue && dial.ResetUtc.Value > now &&
                        (soonest == null || dial.ResetUtc.Value < soonest.ResetUtc.Value))
                    { soonest = dial; service = Services.Caption(id); }
                }
            }
            var parts = new List<string>(2);
            if (low > 0) parts.Add(low + Loc.T(" 項額度偏低"));
            if (soonest != null && Loc.English) parts.Add("Next reset in "+LocalTime.Remaining(soonest.ResetUtc.Value,now)+"  ·  "+service);
            else if (soonest != null) parts.Add(Loc.T("下次重設　") + service + (service.EndsWith(soonest.Caption??"",StringComparison.OrdinalIgnoreCase)?"":" / " + soonest.Caption) + "　" + LocalTime.Remaining(soonest.ResetUtc.Value, now) + "後");
            summary.Text = string.Join("　·　", parts); summary.Visible = parts.Count > 0;
            if(!covered)UpdateTheatre(now);
            if (!covered && IsHandleCreated && Visible) using (var g = CreateGraphics()) Arrange(g.DpiX);
            if (StatusChanged != null) StatusChanged(now);
        }

        internal void ApplyAppearance()
        {
            BackColor = Ui.Page; masthead.BackColor=Ui.Card;icon.BackColor=title.BackColor=summary.BackColor=Color.Transparent;
            title.ForeColor = Ui.Ink; summary.ForeColor = empty.ForeColor = Ui.Muted;
            ((SoftButton)refresh).SetColors(ButtonTone.Secondary); ((SoftButton)settings).SetColors(ButtonTone.Quiet);
            if(studioButton!=null)((SoftButton)studioButton).SetColors(ButtonTone.Primary);
            foreach (var card in cards.Values) card.ApplyAppearance();
            foreach (var row in bands)
            {
                row.First.BackColor = Ui.Card;
                if (row.Second != null) row.Second.BackColor = Ui.Card;
                if (row.Heading != null) { row.Heading.ForeColor = Ui.Ink; row.Divider.BackColor = row.Middle.BackColor = Ui.Line; }
            }
            Invalidate(true);
        }

        internal void Arrange(float dpi)
        {
            if (!ready || arranging || ClientSize.Width < 1 || ClientSize.Height < 1) return;
            arranging = true; SuspendLayout();
            try
            {
                int w = ClientSize.Width, h = ClientSize.Height, count = bands.Count;
                int entries = bands.Sum(r => r.Left.Count + (r.Right == null ? 0 : r.Right.Count));
                float designHeight = (count <= 2 ? 330 : 450) + 62 * (float)Math.Sqrt(Math.Max(1, entries));
                float s = Math.Max(.1f, Math.Min(dpi / 96f, Math.Min(w / 820f, h / designHeight)));
                bool spacious=h>=720*s && w>=900*s && count<=2 && entries<=6;
                int margin = (int)Math.Ceiling((spacious?24:18) * s), gap = (int)Math.Ceiling((spacious?16:12) * s);
                int px = (int)Math.Ceiling((spacious?20:14) * s), py = (int)Math.Ceiling((spacious?10:7) * s);
                int upper = (int)Math.Ceiling((spacious?18:10) * s), mastHeight = (int)Math.Ceiling((spacious?74:62) * s);
                bool topAction=studioButton!=null && studioButton.Parent==masthead;
                int head=upper+mastHeight+gap,foot=(int)Math.Ceiling((!topAction && studioButton!=null && h>=520*s?(spacious?60:43):32)*s);
                float headerScale=Math.Max(.73f,s);
                mastHeight=Math.Max(mastHeight,40);
                head=upper+mastHeight+gap;
                int bw = (int)Math.Ceiling(101 * headerScale), bh = (int)Math.Ceiling((spacious?40:35) * headerScale);
                int width = w - 2 * margin;
                masthead.SetBounds(margin, upper, width, mastHeight);
                int titleX=px, actionWidth=topAction?(int)Math.Ceiling(142*headerScale)+gap:0;
                int buttonX=width-px-2*bw-gap-actionWidth;
                int titleWidth = buttonX - gap - titleX, titleH = summary.Text.Length == 0 ? mastHeight : (int)Math.Ceiling(33 * headerScale);
                int titleY = summary.Text.Length == 0 ? 0 : (int)Math.Ceiling((spacious?7:3) * s);
                title.Place(fonts, new Rectangle(titleX, titleY, titleWidth, titleH), 27 * headerScale);
                summary.Place(fonts, new Rectangle(titleX, titleY + titleH, titleWidth, Math.Max(0, mastHeight - 2 * titleY - titleH)), 12 * headerScale);
                int by=(mastHeight-bh)/2;
                refresh.SetBounds(buttonX,by,bw,bh);settings.SetBounds(buttonX+bw+gap,by,bw,bh);
                if(topAction){
                    studioButton.SetBounds(width-px-actionWidth+gap,by,actionWidth-gap,bh);
                    studioButton.Font=fonts.Fit(studioButton.Text,Ui.Bold,Math.Max(12,14*headerScale),new Size(studioButton.Width-8,bh-4),false);
                }
                foreach(var command in new[]{settings,refresh})
                    command.Font=fonts.Fit(command.Text,Ui.Bold,Math.Max(11,14*headerScale),new Size(bw-6,bh-4),false);
                int edge=w-margin;
                foreach(var button in new[]{workButton,studioButton,crewButton}.Where(b=>b!=null))
                {
                    if(topAction && button==studioButton)continue;
                    button.Font=fonts.At(Ui.Bold,14*s);
                    int size=TextRenderer.MeasureText(button.Text,button.Font).Width+2*px;
                    int navHeight=Math.Min(foot-1,(int)Math.Ceiling((spacious?40:34)*s));
                    edge-=size;button.SetBounds(edge,h-foot+(foot-navHeight)/2,size,navHeight);edge-=gap;
                }
                footer.Place(fonts,new Rectangle(margin,h-foot,Math.Max(1,edge-margin),foot),12*s);
                if (count == 0) { empty.Place(fonts, new Rectangle(margin, head, width, Math.Max(1,h-head-foot)), 16 * s); return; }

                int groupTitle = (int)Math.Ceiling(33 * s), groupPad = groupTitle + (int)Math.Ceiling(5 * s) + 1;
                foreach (var row in bands)
                {
                    int available = width - (row.Heading == null ? gap : 1);
                    row.LeftWidth = row.Right == null ? width : SplitWidth(available, row.Left.Count, row.Right.Count);
                    row.RightWidth = row.Right == null ? 0 : available - row.LeftWidth;
                    int inner = row.LeftWidth - 2 * px;
                    row.Shared = row.Left.MeasureChrome(inner, s, fonts); row.Weight = row.Left.PreferredRows(inner, s);
                    if (row.Right != null)
                    {
                        inner = row.RightWidth - 2 * px;
                        row.Shared.Include(row.Right.MeasureChrome(inner, s, fonts));
                        row.Weight = Math.Max(row.Weight, row.Right.PreferredRows(inner, s));
                    }
                    row.Chrome = row.Shared.Total + 2 * py + (row.Heading == null ? 0 : groupPad);
                }
                int room = Math.Max(0, h - head - foot - gap * (count - 1) - bands.Sum(b => b.Chrome));
                int basic = Math.Min((int)Math.Ceiling(88 * s), room / (2 * count));
                int extra = room - basic * count, weight = bands.Sum(b => b.Weight), y = head;
                foreach (var row in bands)
                {
                    int share = (int)((long)extra * row.Weight / weight), height = row.Chrome + basic + share;
                    extra -= share; weight -= row.Weight;
                    int top = py + (row.Heading == null ? 0 : groupPad), cardHeight = height - top - py;
                    row.First.SetBounds(margin, y, row.Heading == null ? row.LeftWidth : width, height);
                    row.Left.Arrange(new Rectangle(px, top, row.LeftWidth - 2 * px, cardHeight), s, fonts, row.Shared);
                    if (row.Heading != null)
                    {
                        row.Heading.Place(fonts, new Rectangle(px, py, width - 2 * px, groupTitle), 20 * s);
                        row.Divider.SetBounds(px, py + groupTitle, width - 2 * px, 1);
                        row.Middle.SetBounds(row.LeftWidth, top, 1, cardHeight);
                        row.Right.Arrange(new Rectangle(row.LeftWidth + px + 1, top, row.RightWidth - 2 * px, cardHeight), s, fonts, row.Shared);
                    }
                    else if (row.Second != null)
                    {
                        row.Second.SetBounds(margin + row.LeftWidth + gap, y, row.RightWidth, height);
                        row.Right.Arrange(new Rectangle(px, top, row.RightWidth - 2 * px, cardHeight), s, fonts, row.Shared);
                    }
                    var dials = row.Right == null ? row.Left.Dials : row.Left.Dials.Concat(row.Right.Dials);
                    foreach (var line in dials.GroupBy(d => new { d.Top, d.Height }))
                    {
                        int common = line.Min(d => d.ValueTop);
                        foreach (var dial in line) dial.AlignValue(common);
                    }
                    y += height + gap;
                }
            }
            finally { ResumeLayout(false); arranging = false; }
        }

        protected override void Dispose(bool disposing)
        {
            ready = false;
            if (disposing && icon != null && icon.Image != null) { icon.Image.Dispose(); icon.Image = null; }
            base.Dispose(disposing);
            if (disposing) { theatreTimer.Dispose(); fonts.Dispose(); }
        }
    }
}
