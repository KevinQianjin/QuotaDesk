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
            var weekly = new QuotaTarget(Services.Codex, "每週", "%");
            var secondary = new QuotaTarget(Services.Codex, "每週", "%", 1);
            o.QuotaCharacters = new Dictionary<QuotaTarget, Scholar> {{weekly, Scholar.Bean}, {secondary, Scholar.Newton}};
            store.Save(new Records { Display = o }); loaded = store.Load().Display;
            Check(loaded.CharacterForQuota(new QuotaTarget(Services.Codex, "每週", "%")) == Scholar.Bean &&
                loaded.CharacterForQuota(secondary) == Scholar.Newton && loaded.CharacterForQuota(new QuotaTarget(Services.Codex, "5 小時", "%")) == Scholar.Gauss &&
                loaded.CharacterForQuota(new QuotaTarget(Services.Other, "每週", "%")) == Scholar.Einstein, "quota, occurrence, service and global inheritance survive reload");
            var editable = loaded.Copy(); editable.QuotaCharacters.Remove(weekly);
            Check(editable.CharacterForQuota(weekly) == Scholar.Gauss && loaded.CharacterForQuota(weekly) == Scholar.Bean, "removing a draft override restores service inheritance only in the draft");
            var first = new TheatreCue(); var second = new TheatreCue();
            first.Observe(QuotaMood.Working, end, now, now, true); second.Observe(QuotaMood.High, end, now, now, true);
            Check(first.Progress < 0 && second.Progress < 0, "initial observations are silent");
            first.Observe(QuotaMood.Low, end, now, now, true);
            second.Observe(QuotaMood.Working, end, now, now, true);
            Check(first.Progress >= 0 && second.Progress >= 0 && first.Mood == QuotaMood.Low && second.Mood == QuotaMood.Working, "two simultaneous quotas can act independently");
            first.Observe(QuotaMood.Waiting, end, now, end, false);
            first.Observe(QuotaMood.High, null, now, end, true);
            Check(first.Mood == QuotaMood.Waiting && first.Progress < 0, "an old report cannot end a waiting scene");
            first.Observe(QuotaMood.High, end.AddDays(7), end, end, true);
            Check(first.Mood == QuotaMood.High && first.Progress >= 0 && TheatreCue.NextCycle(end, end.AddDays(7), end, end), "a confirmed cycle starts a new performance");
            first.Observe(QuotaMood.High, end.AddDays(7), end, end, false);
            first.Observe(QuotaMood.High, end.AddDays(7), end, end, true);
            Check(first.Progress < 0, "repeated source and motion changes do not replay");
        }

        private static void TheatreDesktop(string dir)
        {
            var store = new RecordStore(Path.Combine(dir, "theatre-ui.json"));
            var now = DateTime.UtcNow;
            var sample = new ManualSnapshot { RecordedUtc = now, Rows = new List<QuotaRow> { QuotaRow.FromInput("每週", "44", "%", now.AddHours(1)) } };
            sample.Rows.Add(QuotaRow.FromInput("5 小時", "80", "%", now.AddHours(2)));
            var data = new Records(); data.Manual[Services.Codex] = sample; store.Save(data);
            using (var icon = LoadIcon())
            using (var form = TestDashboard(store, new MemoryVault(), new BalanceApi(new TestTransport()), icon))
            {
                form.Show(); Application.DoEvents();
                var panel = Descendants(form).OfType<OverviewPanel>().Single();
                var card = Descendants(panel).OfType<ServiceCard>().Single(c => c.Name == Services.Codex);
                Func<string, QuotaRing> actor = name => card.Dials.Single(d => d.Caption == name).Ring;
                Check(actor("每週").Actor == null && actor("5 小時").Actor == null, "new installs keep portraits off");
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
                    scope.SelectedItem = "Codex · 5 小時"; who.SelectedIndex = 1 + (int)Scholar.Bean;
                    scope.SelectedItem = "Codex · 每週";
                    var preview = (ScholarStage)dialog.Controls.Find("TheatrePreview", true).Single();
                    foreach (var mood in new[] { QuotaMood.Low, QuotaMood.Working, QuotaMood.High, QuotaMood.Waiting })
                    {
                        ((Button)dialog.Controls.Find("Preview" + mood, true).Single()).PerformClick();
                        Check(preview.Mood == mood && preview.Character == Scholar.Gauss && !preview.Playing, "user can audition each static pose " + mood);
                    }
                };
                InDialog<DisplayForm>(open, dialog => { audition(dialog); Btn(dialog, "取消").PerformClick(); });
                Check(actor("5 小時").Actor == null && File.ReadAllText(Path.Combine(dir, "theatre-ui.json")) == before, "cancelling preview preserves settings and real data");
                InDialog<DisplayForm>(open, dialog => { audition(dialog); Btn(dialog, "套用").PerformClick(); });
                Check(actor("每週").Character == Scholar.Gauss && actor("每週").Actor.Mood == QuotaMood.Working &&
                    actor("5 小時").Character == Scholar.Bean && actor("5 小時").Actor.Mood == QuotaMood.High &&
                    store.Load().Display.CharacterFor(Services.Kimi) == Scholar.Newton, "two quota rings show individually assigned and inherited portraits");
                sample.Rows.Reverse(); card.SetManual(sample,true);
                Check(actor("5 小時").Character == Scholar.Bean && actor("每週").Character == Scholar.Gauss, "assignments follow their windows through reordering");
                var shortcut = actor("5 小時");
                InDialog<DisplayForm>(() => {
                    shortcut.ContextMenuStrip.Show(shortcut, new System.Drawing.Point(3,3));
                    shortcut.ContextMenuStrip.Items[0].PerformClick();
                    shortcut.ContextMenuStrip.Close();
                }, dialog => {
                    var scopes = (ComboBox)dialog.Controls.Find("TheatreScope", true).Single();
                    Check(scopes.SelectedItem.ToString() == "Codex · 5 小時" &&
                        Descendants(dialog).OfType<TabControl>().Single().SelectedTab.Text == "額度小劇場", "ring shortcut opens the exact quota");
                    var who = (ComboBox)dialog.Controls.Find("TheatreCharacter", true).Single();
                    who.SelectedIndex = 0; Btn(dialog, "取消").PerformClick();
                });
                var hiddenWindow = sample.Rows[0]; sample.Rows.RemoveAt(0); card.SetManual(sample,true);
                InDialog<DisplayForm>(open, dialog => {
                    var scopes = (ComboBox)dialog.Controls.Find("TheatreScope", true).Single();
                    scopes.SelectedItem = "Codex · 5 小時";
                    Check(scopes.SelectedIndex > 0 && ((ComboBox)dialog.Controls.Find("TheatreCharacter",true).Single()).SelectedItem.ToString() == "憨豆先生",
                        "an absent quota retains its saved assignment in settings");
                    Btn(dialog,"取消").PerformClick();
                });
                sample.Rows.Add(hiddenWindow);
                card.SetManual(sample,true);
                Check(actor("5 小時").Character == Scholar.Bean, "returning quota recovers the prior role");
                card.SetMotion(true);
                sample.Rows[0].Amount = 15; sample.Rows[0].ResetUtc = DateTime.UtcNow.AddMilliseconds(1150); card.SetManual(sample, true);
                var dial = card.Dials.Single(d => d.Caption == "每週"); var ring = dial.Controls.OfType<QuotaRing>().Single();
                Check(actor("每週").Actor.Mood == QuotaMood.Low && ring.Effect == RingEffect.Low && ring.Soon && dial.IsLow && (actor("每週").Actor == null || actor("每週").Actor.Progress < 0),
                    "static theatre and animated low ring operate independently");
                Until(() => actor("每週").Actor.Mood == QuotaMood.Waiting, "deadline is observed without a service request");
                bool systemMotion = Ui.AllowsMotion();
                Check(ring.Waiting && !dial.IsLow && (ring.Effect == RingEffect.Due) == systemMotion && dial.ValueText == "15.00%" &&
                    HasText(card, "已到重設時間，待回報"), "expired value is retained and the clock respects system motion (" + ring.Effect + ", " + systemMotion + ")");
                sample.RecordedUtc = DateTime.UtcNow; sample.Rows[0].ResetUtc = sample.RecordedUtc.AddDays(7); sample.Rows[0].Amount = 85;
                card.SetManual(sample, true); ring = actor("每週");
                Check(actor("每週").Actor.Mood == QuotaMood.High && !ring.Waiting &&
                    ring.Effect == (systemMotion ? RingEffect.Refilled : RingEffect.Value) && ring.ShownPercentage == (systemMotion ? 15 : 85),
                    "new cycle moves from the actual old amount to the actual new one");
                Until(() => ring.ShownPercentage == 85, "refill reaches its reported value");
                card.SetManual(sample, true);
                Check(actor("每週").Actor.Mood == QuotaMood.High && (actor("每週").Actor == null || actor("每週").Actor.Progress < 0) && actor("每週").Effect == RingEffect.Value,
                    "unchanged source does not replay the reset");
                InDialog<DisplayForm>(open, dialog => {
                    ((ComboBox)dialog.Controls.Find("TheatreMode", true).Single()).SelectedIndex = (int)TheatreMode.Animated;
                    ((CheckBox)dialog.Controls.Find("Motion", true).Single()).Checked = false;
                    Btn(dialog, "套用").PerformClick(); });
                sample.Rows[0].Amount = 50; card.SetManual(sample, true);
                Check(actor("每週").Actor.Mood == QuotaMood.Working && (actor("每週").Actor.Progress >= 0) == Ui.AllowsMotion() &&
                    actor("每週").ShownPercentage == 50,
                    "character animation is independent of the disabled ring and respects the OS");
                Until(() => (actor("每週").Actor == null || actor("每週").Actor.Progress < 0), "the 2.4-second performance returns to its resting pose");
                card.SetManual(sample, true);
                Check((actor("每週").Actor == null || actor("每週").Actor.Progress < 0), "another identical report leaves the resting pose alone");
                sample.Rows[0].Amount = 80; card.SetManual(sample, true); form.Hide(); Application.DoEvents();
                Check((actor("每週").Actor == null || actor("每週").Actor.Progress < 0), "hiding the dashboard releases its animation clock");
                form.Show(); Application.DoEvents();
                Check(actor("每週").Actor.Mood == QuotaMood.High && (actor("每週").Actor == null || actor("每週").Actor.Progress < 0), "reopening adopts the current static pose");
                InDialog<DisplayForm>(open, dialog => {
                    ((ComboBox)dialog.Controls.Find("TheatreMode", true).Single()).SelectedIndex = 0;
                    Btn(dialog, "套用").PerformClick(); });
                Check(actor("每週").Actor == null && store.Load().Display.Theatre == TheatreMode.Off, "turning off the stage is persistent");
            }
        }
    }
}
