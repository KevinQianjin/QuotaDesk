using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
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
            foreach (Scholar person in Enum.GetValues(typeof(Scholar)))
            {
                var cue = new TheatreCue(); cue.Observe(QuotaMood.Low, end, now, now, true);
                var words = new HashSet<string>();
                for (int i = 0; i < ScholarArt.RepliesPerCharacter; i++)
                {
                    cue.Greet(person, true); words.Add(cue.Reply);
                    Check(cue.ReplyIndex == i && cue.ReplyMoves && cue.NextFrameMs == TheatreCue.FrameMs &&
                        cue.Mood == QuotaMood.Low && cue.Progress < 0, person + " greeting is independent of the quota");
                }
                cue.Greet(person, false);
                Check(words.Count == 3 && cue.ReplyIndex == 0 && !cue.ReplyMoves && cue.NextFrameMs > TheatreCue.FrameMs,
                    person + " cycles independently and a still reply sleeps until expiry");
                cue.SetCharacter(person == Scholar.Turing ? Scholar.Oppenheimer : Scholar.Turing);
                Check(cue.Reply == null, "changing characters dismisses the previous reply");
            }
        }

        private static void ActorInput(QuotaRing ring, string method, EventArgs args)
        {
            typeof(QuotaRing).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ring, new object[] { args });
        }
        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint="SendMessageW")]
        private static extern IntPtr SendPortraitMessage(IntPtr window, int message, IntPtr keys, IntPtr point);
        private static void TapPortrait(QuotaRing ring, MouseButtons button, bool startInside, bool endInside)
        {
            var area = ring.ActorBounds;
            var middle = new Point((int)(area.Left + area.Width / 2), (int)(area.Top + area.Height / 2));
            var down = startInside ? middle : Point.Empty; var up = endInside ? middle : Point.Empty;
            if (button == MouseButtons.Left && Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                SendPortraitMessage(ring.Handle, 0x0201, new IntPtr(1), new IntPtr(down.X | (down.Y << 16)));
                SendPortraitMessage(ring.Handle, 0x0202, IntPtr.Zero, new IntPtr(up.X | (up.Y << 16)));
                return;
            }
            ActorInput(ring, "OnMouseDown", new MouseEventArgs(button, 1, down.X, down.Y, 0));
            ActorInput(ring, "OnMouseUp", new MouseEventArgs(button, 1, up.X, up.Y, 0));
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
                var greeting = actor("5 小時"); var other = actor("每週"); string saved = File.ReadAllText(Path.Combine(dir,"theatre-ui.json"));
                TapPortrait(greeting, MouseButtons.Right, true, true);
                TapPortrait(greeting, MouseButtons.Left, false, true); TapPortrait(greeting, MouseButtons.Left, true, false);
                Check(greeting.Actor.Reply == null, "the menu, background and drag-off do not greet the actor");
                TapPortrait(greeting, MouseButtons.Left, true, true);
                Check(greeting.Actor.Reply == "泰迪，你看！" && !greeting.Actor.ReplyMoves && greeting.TabStop &&
                    greeting.AccessibleDescription.Contains(greeting.Actor.Reply) && other.Actor.Reply == null, "left click gives just this actor a static reply");
                ActorInput(greeting, "OnKeyDown", new KeyEventArgs(Keys.Space)); ActorInput(greeting, "OnKeyDown", new KeyEventArgs(Keys.Space));
                ActorInput(greeting, "OnKeyUp", new KeyEventArgs(Keys.Space));
                Check(greeting.Actor.ReplyIndex == 1, "holding Space greets once");
                ActorInput(greeting, "OnKeyDown", new KeyEventArgs(Keys.Enter)); ActorInput(greeting, "OnKeyUp", new KeyEventArgs(Keys.Enter));
                other.AccessibilityObject.DoDefaultAction();
                Check(greeting.Actor.ReplyIndex == 2 && other.Actor.Reply == "我算到了！" && other.AccessibilityObject.DefaultAction == "與人物互動",
                    "keyboard and accessibility activation can greet separate portraits simultaneously");
                sample.Rows.Reverse(); card.SetManual(sample,true);
                Check(actor("5 小時").Character == Scholar.Bean && actor("每週").Character == Scholar.Gauss, "assignments follow their windows through reordering");
                Check(actor("5 小時").Actor.ReplyIndex == 2 && actor("每週").Actor.ReplyIndex == 0 &&
                    actor("5 小時").ShownPercentage == 80 && saved == File.ReadAllText(Path.Combine(dir,"theatre-ui.json")),
                    "interaction follows its quota through redraw without writing data or changing the value");
                Until(() => actor("5 小時").Actor.Reply == null && !actor("5 小時").AccessibleDescription.Contains("我有辦法") &&
                    actor("每週").Actor.Reply == null, "both bubbles expire and restore the quota descriptions");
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
                    var scope = (ComboBox)dialog.Controls.Find("TheatreScope",true).Single();
                    var who = (ComboBox)dialog.Controls.Find("TheatreCharacter",true).Single();
                    scope.SelectedItem = "Codex · 每週"; who.SelectedItem = "奧本海默";
                    scope.SelectedItem = "Codex · 5 小時"; who.SelectedItem = "圖靈";
                    Btn(dialog,"套用").PerformClick();
                });
                var weekly = actor("每週"); var shortWindow = actor("5 小時");
                TapPortrait(weekly, MouseButtons.Left, true, true); TapPortrait(shortWindow, MouseButtons.Left, true, true);
                Check(weekly.Actor.Reply == "向你致意！" && shortWindow.Actor.Reply == "紙帶跑通了！" && weekly.Actor.ReplyMoves == Ui.AllowsMotion()
                    && store.Load().Display.CharacterForQuota(shortWindow.Target) == Scholar.Turing &&
                    store.Load().Display.CharacterForQuota(weekly.Target) == Scholar.Oppenheimer,
                    "the two new characters can be selected, greeted and reloaded on distinct model windows");
                InDialog<DisplayForm>(open, dialog => {
                    ((ComboBox)dialog.Controls.Find("TheatreMode", true).Single()).SelectedIndex = 0;
                    Btn(dialog, "套用").PerformClick(); });
                Check(actor("每週").Actor == null && !actor("每週").TabStop && store.Load().Display.Theatre == TheatreMode.Off,
                    "turning off the stage removes input, replies and keyboard stops");
            }
        }
    }
}
