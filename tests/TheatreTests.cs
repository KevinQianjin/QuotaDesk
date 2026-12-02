using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private static void TheatreRules(string dir)
        {
            var o = DisplayOptions.Defaults(false);
            Check(o.Theatre == TheatreMode.Off && o.Character == Scholar.Einstein && o.HighPercentThreshold == 70, "older records opt out of the theatre");
            Check(TheatreCue.Classify(o, "%", 20, false, false) == QuotaMood.Low &&
                TheatreCue.Classify(o, "%", 20.001m, false, false) == QuotaMood.Working &&
                TheatreCue.Classify(o, "%", 69.999m, false, false) == QuotaMood.Working &&
                TheatreCue.Classify(o, "%", 70, false, false) == QuotaMood.High, "unrounded inclusive mood boundaries");
            Check(TheatreCue.Classify(o, "USD", 400, false, false) == QuotaMood.Unknown &&
                TheatreCue.Classify(o, "次", 100, false, false) == QuotaMood.Unknown &&
                TheatreCue.Classify(o, "%", null, false, false) == QuotaMood.Unknown &&
                TheatreCue.Classify(o, "%", 90, true, false) == QuotaMood.Waiting &&
                TheatreCue.Classify(o, "%", 5, true, true) == QuotaMood.Unknown, "unknown, expired and disabled states remain distinct");
            o.LowCny = 5; o.HighCny = 30; o.HighUsd = 12;
            Check(TheatreCue.Classify(o, "CNY", 5, false, false) == QuotaMood.Low &&
                TheatreCue.Classify(o, "CNY", 12, false, false) == QuotaMood.Working &&
                TheatreCue.Classify(o, "USD", 12, false, false) == QuotaMood.High, "currency uses its own absolute amount thresholds");
            o.Theatre = TheatreMode.Still; o.Character = Scholar.Newton;
            o.Characters = new Dictionary<string, Scholar> { { Services.Codex, Scholar.Gauss } };
            var copy = o.Copy(); copy.Characters.Clear();
            Check(copy.CharacterFor(Services.Codex) == Scholar.Newton && o.CharacterFor(Services.Codex) == Scholar.Gauss, "editing an override leaves saved choices alone");
            var store = new RecordStore(Path.Combine(dir, "theatre-roundtrip.json"));
            store.Save(new Records { Display = o }); var loaded = store.Load().Display;
            Check(loaded.CharacterFor(Services.Codex) == Scholar.Gauss && loaded.CharacterFor(Services.Kimi) == Scholar.Newton &&
                loaded.Theatre == TheatreMode.Still && loaded.HighUsd == 12, "theatre options survive a restart");
            o.LowPercent = 80; o.HighPercent = 70; o.HighCny = 3; o.Character = (Scholar)60; o.Theatre = (TheatreMode)40;
            o.Characters["no-such-product"] = (Scholar)99; o.Normalize();
            Check(o.HighPercentThreshold > 80 && o.HighCny == 0 && o.Character == Scholar.Einstein && o.Theatre == TheatreMode.Off &&
                o.Characters.Count == 1, "malformed or overlapping settings have valid fallbacks");
            var now = DateTime.UtcNow;
            var end = now.AddMinutes(2);
            Func<string, QuotaMood, DateTime?, DateTime, TheatreCue> cue = (service, m, reset, stamp) =>
                new TheatreCue(service, "每週", "%", 0, m, reset, stamp);
            var first = new List<TheatreCue> { cue(Services.Codex, QuotaMood.Working, end, now), cue(Services.Antigravity, QuotaMood.Working, end, now) };
            var d = new TheatreDirector();
            Check(!d.Observe(first, now, true) && !d.Observe(first, now, true), "initial snapshot and reflow are silent");
            var batch = new List<TheatreCue> { cue(Services.Codex, QuotaMood.High, end, now), cue(Services.Antigravity, QuotaMood.Low, end, now) };
            Check(d.Observe(batch, now, true) && d.Selected.Service == Services.Antigravity && !d.Observe(batch, now, true), "a new low wins simultaneous changes and only plays once");
            batch[0] = cue(Services.Codex, QuotaMood.Working, end, now);
            Check(!d.Observe(batch, now.AddMilliseconds(70), true) && d.Selected.Mood == QuotaMood.Low, "asynchronous sibling refresh cannot interrupt a fresh low");
            var waiting = new List<TheatreCue> { cue(Services.Codex, QuotaMood.Waiting, end, now) };
            Check(d.Observe(waiting, end, true) && !d.Observe(waiting, end.AddSeconds(1), true), "the clock crossing plays once");
            var stale = new List<TheatreCue> { cue(Services.Codex, QuotaMood.High, null, now) };
            Check(!d.Observe(stale, end, true) && d.Selected.Mood == QuotaMood.Waiting,
                "a cached report from before expiry cannot trigger a celebration");
            var next = new List<TheatreCue> { cue(Services.Codex, QuotaMood.Working, end.AddDays(7), end) };
            Check(d.Observe(next, end, true) && !d.Observe(next, end.AddSeconds(1), true), "confirmed new period plays only once");
            d.Clear(); d.Observe(first, now, true);
            Check(d.Observe(next, end, true) && TheatreCue.NextCycle(end, end.AddDays(7), end, end) &&
                !TheatreCue.NextCycle(end, end.AddDays(7), now, end), "catch a missed reset with a new report even when the band is unchanged");
            d.Clear(); d.Observe(first, now, false);
            Check(!d.Observe(batch, now, false) && d.Selected.Mood == QuotaMood.Low, "reduced motion or static mode still selects the changed pose");
        }

        private static void TheatreDesktop(string dir)
        {
            var store = new RecordStore(Path.Combine(dir, "theatre-ui.json"));
            var now = DateTime.UtcNow;
            var sample = new ManualSnapshot { RecordedUtc = now, Rows = new List<QuotaRow> { QuotaRow.FromInput("每週", "44", "%", now.AddHours(1)) } };
            var data = new Records(); data.Manual[Services.Codex] = sample; store.Save(data);
            using (var icon = LoadIcon())
            using (var form = TestDashboard(store, new MemoryVault(), new BalanceApi(new TestTransport()), icon))
            {
                form.Show(); Application.DoEvents();
                var panel = Descendants(form).OfType<OverviewPanel>().Single();
                var stage = (ScholarStage)panel.Controls.Find("TheatreStage", true).Single();
                Check(!stage.Visible, "new installs keep the stage off");
                var before = File.ReadAllText(Path.Combine(dir, "theatre-ui.json"));
                Action open = () => Btn(form, "顯示設定").PerformClick();
                Action<DisplayForm> audition = dialog =>
                {
                    var tabs = Descendants(dialog).OfType<TabControl>().Single();
                    tabs.SelectedTab = tabs.TabPages.Cast<TabPage>().Single(tab => tab.Text == "額度小劇場");
                    var mode = (ComboBox)dialog.Controls.Find("TheatreMode", true).Single();
                    var scope = (ComboBox)dialog.Controls.Find("TheatreScope", true).Single();
                    var who = (ComboBox)dialog.Controls.Find("TheatreCharacter", true).Single();
                    mode.SelectedIndex = (int)TheatreMode.Still; who.SelectedIndex = (int)Scholar.Newton;
                    scope.SelectedIndex = 1 + Array.IndexOf(Services.DefaultOrder, Services.Codex); who.SelectedIndex = 1 + (int)Scholar.Gauss;
                    var preview = (ScholarStage)dialog.Controls.Find("TheatrePreview", true).Single();
                    foreach (var mood in new[] { QuotaMood.Low, QuotaMood.Working, QuotaMood.High, QuotaMood.Waiting })
                    {
                        ((Button)dialog.Controls.Find("Preview" + mood, true).Single()).PerformClick();
                        Check(preview.Mood == mood && preview.Character == Scholar.Gauss && !preview.Playing, "user can audition each static pose " + mood);
                    }
                };
                InDialog<DisplayForm>(open, dialog => { audition(dialog); Btn(dialog, "取消").PerformClick(); });
                Check(!stage.Visible && File.ReadAllText(Path.Combine(dir, "theatre-ui.json")) == before, "cancelling preview preserves settings and real data");
                InDialog<DisplayForm>(open, dialog => { audition(dialog); Btn(dialog, "套用").PerformClick(); });
                Check(stage.Visible && stage.Character == Scholar.Gauss && stage.Mood == QuotaMood.Working && stage.AccessibleName.Contains("Codex · 每週") &&
                    store.Load().Display.CharacterFor(Services.Kimi) == Scholar.Newton && !stage.Playing, "saved per-service role and window in dashboard header");
                var card = Descendants(panel).OfType<ServiceCard>().Single(c => c.Name == Services.Codex);
                card.SetMotion(true);
                sample.Rows[0].Amount = 15; sample.Rows[0].ResetUtc = DateTime.UtcNow.AddMilliseconds(1150); card.SetManual(sample, true);
                var dial = card.Dials.Single(); var ring = dial.Controls.OfType<QuotaRing>().Single();
                Check(stage.Mood == QuotaMood.Low && ring.Effect == RingEffect.Low && ring.Soon && dial.IsLow && !stage.Playing,
                    "static theatre and animated low ring operate independently");
                Until(() => stage.Mood == QuotaMood.Waiting, "deadline is observed without a service request");
                bool systemMotion = Ui.AllowsMotion();
                Check(ring.Waiting && !dial.IsLow && (ring.Effect == RingEffect.Due) == systemMotion && dial.ValueText == "15.00%" &&
                    HasText(card, "已到重設時間，待回報"), "expired value is retained and the clock respects system motion (" + ring.Effect + ", " + systemMotion + ")");
                sample.RecordedUtc = DateTime.UtcNow; sample.Rows[0].ResetUtc = sample.RecordedUtc.AddDays(7); sample.Rows[0].Amount = 85;
                card.SetManual(sample, true); ring = card.Dials.Single().Controls.OfType<QuotaRing>().Single();
                Check(stage.Mood == QuotaMood.High && !ring.Waiting &&
                    ring.Effect == (systemMotion ? RingEffect.Refilled : RingEffect.Value) && ring.ShownPercentage == (systemMotion ? 15 : 85),
                    "new cycle moves from the actual old amount to the actual new one");
                Until(() => ring.ShownPercentage == 85, "refill reaches its reported value");
                card.SetManual(sample, true);
                Check(stage.Mood == QuotaMood.High && !stage.Playing && card.Dials.Single().Controls.OfType<QuotaRing>().Single().Effect == RingEffect.Value,
                    "unchanged source does not replay the reset");
                InDialog<DisplayForm>(open, dialog => {
                    ((ComboBox)dialog.Controls.Find("TheatreMode", true).Single()).SelectedIndex = (int)TheatreMode.Animated;
                    ((CheckBox)dialog.Controls.Find("Motion", true).Single()).Checked = false;
                    Btn(dialog, "套用").PerformClick(); });
                sample.Rows[0].Amount = 50; card.SetManual(sample, true);
                Check(stage.Mood == QuotaMood.Working && stage.Playing == Ui.AllowsMotion() &&
                    card.Dials.Single().Controls.OfType<QuotaRing>().Single().ShownPercentage == 50,
                    "character animation is independent of the disabled ring and respects the OS");
                Until(() => !stage.Playing, "the 2.4-second performance returns to its resting pose");
                card.SetManual(sample, true);
                Check(!stage.Playing, "another identical report leaves the resting pose alone");
                sample.Rows[0].Amount = 80; card.SetManual(sample, true); form.Hide(); Application.DoEvents();
                Check(!stage.Playing, "hiding the dashboard releases its animation clock");
                form.Show(); Application.DoEvents();
                Check(stage.Mood == QuotaMood.High && !stage.Playing, "reopening adopts the current static pose");
                InDialog<DisplayForm>(open, dialog => {
                    ((ComboBox)dialog.Controls.Find("TheatreMode", true).Single()).SelectedIndex = 0;
                    Btn(dialog, "套用").PerformClick(); });
                Check(!stage.Visible && store.Load().Display.Theatre == TheatreMode.Off, "turning off the stage is persistent");
            }
        }
    }
}
