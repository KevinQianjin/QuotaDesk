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
        private static void PresentationRules()
        {
            var o = DisplayOptions.Defaults(false);
            Check(!o.Floating && o.MotionEnabled && o.Theme == null && o.PercentThreshold == 20 &&
                o.Transparency == 12 && o.FloatTheme == null, "legacy/default preferences");
            Check(o.IsLow("%", 20) && !o.IsLow("%", 20.00001m) && !o.IsLow("%", null) &&
                !o.IsLow("CNY", 0) && !o.IsLow("USD", -1) && !o.IsLow("次", 0), "raw thresholds by unit and unknowns");
            o.LowPercent = 0; o.LowCny = 7.8m; o.LowUsd = 1.5m; o.Motion = false; o.Floating = true; o.FloatX = -457;
            o.FloatTheme = "light"; o.FloatTransparency = 37;
            var c = o.Copy(); c.Hidden.Clear();
            Check(c.Floating && !c.MotionEnabled && c.FloatX == -457 && !c.IsLow("%", 0) && c.IsLow("CNY", 7.8m) &&
                !c.IsLow("USD", 1.501m) && c.IsLow("USD", -1) && o.Hidden.Count > 0 && c.FloatTheme == "light" &&
                c.Transparency == 37, "copy preserves independent units, coordinates, appearance and options");
            c.LowPercent = 101; c.LowCny = -3; c.Theme = "unknown"; c.FloatTheme = "bad"; c.FloatTransparency = 102; c.Normalize();
            Check(c.PercentThreshold == 20 && c.LowCny == 0 && c.Theme == null && c.FloatTheme == null && c.Transparency == 12,
                "out-of-range saved preferences recover");
            c.FloatPlacement = "unknown"; c.ClockServices = new List<string> { Services.Codex, "unknown", Services.Codex };
            c.Normalize();
            Check(c.FloatPlacement == null && c.ClockIds.SequenceEqual(new[] { Services.Codex }), "unknown placement falls back to free and invalid service IDs are filtered");
            var clockCopy = c.Copy(); clockCopy.ClockServices.Clear();
            Check(!clockCopy.ClockIds.Any() && c.ClockServices.Count == 1, "an explicit empty clock selection is preserved independently");
            var t = DateTime.UtcNow;
            Check(LocalTime.Age(t.AddMinutes(4), t) == "時間超前" && LocalTime.Age(t.AddSeconds(-59), t) == "剛剛" &&
                LocalTime.Age(t.AddMinutes(-8), t) == "8 分鐘前" && LocalTime.Age(t.AddDays(-2), t) == "2 天前", "ages use the reading timestamp");
            Check(LocalTime.Remaining(t, t) == "已到重設時間" && LocalTime.Remaining(t.AddSeconds(1), t) == "1 分鐘" &&
                LocalTime.Remaining(t.AddMinutes(61), t) == "1 小時 1 分" && LocalTime.Remaining(t.AddHours(27), t) == "1 天 3 小時", "countdowns across unit boundaries");
            var leftScreen = new Rectangle(-1280, 0, 1280, 1024);
            Check(FloatingForm.FitToScreen(new Point(-3000, 2000), new Size(300, 260), leftScreen) == new Point(-1280,764),
                "floating window stays reachable across monitors with negative coordinates");
            Check(FloatingForm.DockPosition(leftScreen,new Size(134,34),4) == new Point(-138,986), "docked alignment respects negative monitor origins");
        }

        private static void PresentationDesktop(string dir)
        {
            using (var glyph = new FloatingGlyph(Services.Codex))
            {
                glyph.SetReading(new GlanceReading { Percent = 25, Value = "25.00%", State = GlanceState.Ready }, false);
                var next = new GlanceReading { Percent = 75, Value = "75.00%", State = GlanceState.Ready };
                Check(glyph.SetReading(next,true), "changed graphic starts a transition");
                glyph.BeginFrame(); glyph.Frame(.5f);
                Check(glyph.ShownPercent == 50 && !glyph.SetReading(next,true), "unchanged data does not restart the moving arc");
                glyph.Frame(1);
                Check(glyph.ShownPercent == 75, "animated arc ends at the source percentage");
                glyph.SetReading(new GlanceReading { State = GlanceState.Waiting }, false);
                Check(glyph.ShownPercent == null, "disabling motion drops the old arc immediately");
            }
            var path = Path.Combine(dir, "presentation.json"); var store = new RecordStore(path);
            var t = DateTime.UtcNow.AddMinutes(-8);
            var state = new Records();
            state.Manual[Services.Codex] = new ManualSnapshot { RecordedUtc = t, Rows = new List<QuotaRow> {
                QuotaRow.FromInput("5 小時","14.75","%",t.AddMinutes(30)), QuotaRow.FromInput("每週","62","%",t.AddDays(3)) } };
            state.Manual[Services.Gemini] = new ManualSnapshot { RecordedUtc = t, Rows = new List<QuotaRow> { QuotaRow.FromInput("聊天","2","%",t.AddMinutes(11)) } };
            store.Save(state);
            var wire = new TestTransport(); var vault = new MemoryVault { Secret = new Connection("float-deep","sample-key") };
            using (var icon = LoadIcon())
            using (var form = TestDashboard(store, vault, new BalanceApi(wire), icon))
            {
                form.Show();
                Until(() => HasText(form,"11.50"), "presentation fixture connected");
                var overview = Descendants(form).OfType<OverviewPanel>().Single();
                var summary = form.Controls.Find("OverviewSummary", true)[0];
                overview.UpdateClock(t.AddMinutes(8));
                Check(summary.Text.Contains("1 項額度偏低") && summary.Text.Contains("Codex / 5 小時") && summary.Text.Contains("22 分鐘後") &&
                    HasText(form, "8 分鐘前") && !summary.Text.Contains("聊天"), "only visible quotas enter the overview");
                Check(!Application.OpenForms.OfType<FloatingForm>().Any(), "floating is opt-in");
                int calls = wire.Calls;
                InDialog<DisplayForm>(() => Btn(form,"顯示設定").PerformClick(), d =>
                {
                    Descendants(d).OfType<TabControl>().Single().SelectedIndex = 1;
                    ((ComboBox)d.Controls.Find("Theme",true)[0]).SelectedIndex = 2;
                    ((ComboBox)d.Controls.Find("FloatPlacement",true)[0]).SelectedIndex = 1;
                    ((CheckBox)d.Controls.Find("Motion",true)[0]).Checked = false;
                    var nums = Descendants(d).OfType<NumericUpDown>().ToList();
                    nums.Single(n => n.AccessibleName.Contains("CNY") && n.AccessibleName.EndsWith("偏低")).Value = 1;
                    nums.Single(n => n.AccessibleName.Contains("USD") && n.AccessibleName.EndsWith("偏低")).Value = .01m;
                    Descendants(d).OfType<TabControl>().Single().SelectedIndex = 2;
                    ((ComboBox)d.Controls.Find("FloatTheme",true)[0]).SelectedIndex = 1;
                    ((TrackBar)d.Controls.Find("FloatTransparency",true)[0]).Value = 37;
                    Btn(d,"套用").PerformClick();
                });
                var mini = Application.OpenForms.OfType<FloatingForm>().Single();
                var glyphs = mini.Controls.OfType<FloatingGlyph>().ToDictionary(g => g.Name);
                var codexGlyph = glyphs[Services.Codex]; var moneyGlyph = glyphs[Services.DeepSeek];
                Check(Ui.Dark && !mini.DarkAppearance && mini.BackColor != Ui.Card && mini.TopMost && !mini.ShowInTaskbar &&
                    mini.Visible && Math.Abs(mini.Opacity - .63) < .005, "floating theme and opacity are independent of the dashboard");
                Check(glyphs.Count == 4 && Descendants(mini).All(c => c is FloatingGlyph && c.Text.Length == 0) &&
                    !mini.Region.IsVisible(0,0) && mini.ClientSize.Height == codexGlyph.Height + 2*codexGlyph.Top &&
                    mini.ClientSize.Width < codexGlyph.Width * 5 && glyphs.Values.All(g => g.Top == codexGlyph.Top && mini.ClientRectangle.Contains(g.Bounds)),
                    "one compact, round-cornered, graphic-only row with no labels or buttons");
                Check(codexGlyph.Reading.Percent == 14.75m && codexGlyph.Reading.State == GlanceState.Low &&
                    moneyGlyph.Reading.Percent == null && moneyGlyph.Reading.State == GlanceState.Ready &&
                    moneyGlyph.AccessibleDescription.Contains("CNY 11.50") && !moneyGlyph.AccessibleDescription.Contains("USD") &&
                    glyphs[Services.Kimi].Reading.State == GlanceState.Waiting, "percent arcs and amount-only status dots reflect the visible source");
                var first = glyphs.Values.OrderBy(g => g.Left).Select(g => g.Name);
                Check(first.SequenceEqual(VisibleCards(form)) && summary.Text.Contains("1 項額度偏低"), "mini shares the saved main panel order");
                var ds = Descendants(form).OfType<ServiceCard>().Single(c => c.Name == Services.DeepSeek);
                Btn(ds,"⋯").ContextMenuStrip.Items.OfType<ToolStripMenuItem>().Single(i => i.Text == "顯示美元餘額").PerformClick();
                Check(moneyGlyph.Reading.State == GlanceState.Low && moneyGlyph.AccessibleDescription.Contains("USD 0.00") &&
                    summary.Text.Contains("2 項額度偏低") && store.Load().Display.Theme == "dark" &&
                    store.Load().Display.Floating && !store.Load().Display.MotionEnabled && store.Load().Display.LowUsd == .01m &&
                    store.Load().Display.FloatTheme == "light" && store.Load().Display.Transparency == 37,
                    "showing USD uses raw available balance and preserves motion, floating and thresholds");
                var before = File.ReadAllText(path);
                overview.UpdateClock(t.AddMinutes(31));
                Check(summary.Text.Contains("1 項額度偏低") && summary.Text.Contains("每週") && HasText(form,"已到重設時間，待回報") &&
                    codexGlyph.Reading.Percent == 62m && File.ReadAllText(path) == before && wire.Calls == calls, "expiry selects active window without replacing the source or querying the API");
                overview.UpdateClock(t.AddDays(4));
                Check(codexGlyph.Reading.Percent == null && codexGlyph.Reading.State == GlanceState.Waiting,
                    "expired data has no active progress arc");
                form.Close(); Application.DoEvents();
                Check(!form.Visible && mini.Visible, "floating stays up when dashboard goes to tray");
                mini.Location = new Point(100, 90);
                var grip = codexGlyph;
                foreach (var step in new[] { "OnMouseDown", "OnMouseMove", "OnMouseUp" })
                {
                    var p = step == "OnMouseMove" ? new Point(40,25) : new Point(10,10);
                    typeof(Control).GetMethod(step, BindingFlags.Instance | BindingFlags.NonPublic)
                        .Invoke(grip, new object[] { new MouseEventArgs(MouseButtons.Left,1,p.X,p.Y,0) });
                }
                Check(mini.Location == new Point(130,105) && store.Load().Display.FloatX == mini.Left &&
                    store.Load().Display.FloatY == mini.Top, "dragging a glyph moves the window and saves its location");
                typeof(Control).GetMethod("OnMouseDown",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(grip,
                    new object[] { new MouseEventArgs(MouseButtons.Left,2,8,8,0) }); Application.DoEvents();
                Check(form.Visible, "double clicking a glyph opens the overview");
                var card = Descendants(form).OfType<ServiceCard>().Single(c => c.Name == Services.Codex);
                card.SetMotion(true);
                var reading = state.Manual[Services.Codex]; reading.Rows[0].Amount = 32m;
                card.SetManual(reading, true);
                var arc = card.Dials.First().Controls.OfType<QuotaRing>().Single();
                Check(arc.ShownPercentage == 14.75m && HasText(card,"32.00%"), "animation starts at previous arc and displays the new figure immediately");
                Until(() => arc.ShownPercentage == 32m, "animation settles at the real amount");
                card.SetMotion(false); reading.Rows[0].Amount = 36m; card.SetManual(reading, true);
                Check(card.Dials.First().Controls.OfType<QuotaRing>().Single().ShownPercentage == 36m, "disabled animation paints the final arc immediately");
            }
            using (var icon = LoadIcon())
            using (var form = TestDashboard(store, vault, new BalanceApi(new TestTransport()), icon))
            {
                form.Show(); Application.DoEvents();
                var mini = Application.OpenForms.OfType<FloatingForm>().Single();
                Check(mini.Visible && mini.Left == store.Load().Display.FloatX && Ui.Dark && !mini.DarkAppearance &&
                    Math.Abs(mini.Opacity-.63) < .005, "restart restores floating position, independent theme and opacity");
                var before = File.ReadAllText(path);
                InDialog<DisplayForm>(() => MiniMenu(mini,"懸浮窗設定…").PerformClick(), d =>
                {
                    Check(Descendants(d).OfType<TabControl>().Single().SelectedTab.Text == "懸浮窗", "right click opens the floating settings directly");
                    var theme = (ComboBox)d.Controls.Find("FloatTheme",true)[0];
                    var slider = (TrackBar)d.Controls.Find("FloatTransparency",true)[0];
                    theme.SelectedIndex = 0; slider.Value = 0;
                    Check(Ui.Dark && mini.DarkAppearance && mini.Opacity == 1 && mini.Visible, "follow overview and fully opaque live preview");
                    slider.Value = 100; Check(!mini.Visible, "fully transparent preview releases the desktop");
                    slider.Value = 73; Check(mini.Visible && Math.Abs(mini.Opacity-.27) < .005, "slider restores the strip while adjusting");
                    Btn(d,"取消").PerformClick();
                });
                Check(!mini.DarkAppearance && Math.Abs(mini.Opacity-.63) < .005 && File.ReadAllText(path) == before,
                    "cancelling a live preview restores appearance without changing records");
                var ds = Descendants(form).OfType<ServiceCard>().Single(c => c.Name == Services.DeepSeek);
                var balance = store.Load().DeepSeek;
                ds.SetBalance(balance, true, false, "查詢逾時", true, false, false);
                Check(ds.Glance(t).State == GlanceState.Attention && ds.Glance(t).Percent == null,
                    "failed API query retains the reported amount and signals a source issue");
                balance.Available = false;
                ds.SetBalance(balance, true, false, null, true, false, false);
                Check(ds.Glance(t).State == GlanceState.Empty, "explicit insufficient funds is displayed as an empty balance");
                MiniMenu(mini,"關閉懸浮窗").PerformClick(); Application.DoEvents();
                Check(!mini.Visible && !store.Load().Display.Floating && form.Visible, "context menu persistently disables only the floating window");
                var tray = (ContextMenuStrip)typeof(Dashboard).GetField("trayMenu",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form);
                var toggle = tray.Items.OfType<ToolStripMenuItem>().Single(i => i.Text == "顯示懸浮窗");
                form.Close(); toggle.PerformClick(); Application.DoEvents();
                Check(!form.Visible && mini.Visible && toggle.Checked, "tray can restore floating separately");
                InDialog<DisplayForm>(() => MiniMenu(mini,"懸浮窗設定…").PerformClick(), d =>
                {
                    ((TrackBar)d.Controls.Find("FloatTransparency",true)[0]).Value = 100;
                    Btn(d,"套用").PerformClick();
                });
                Check(!form.Visible && !mini.Visible && store.Load().Display.Transparency == 100 && toggle.Checked,
                    "a fully transparent floating window stays enabled without intercepting clicks");
                var settings = tray.Items.OfType<ToolStripMenuItem>().Single(i => i.Text == "懸浮窗設定…");
                InDialog<DisplayForm>(() => settings.PerformClick(), d =>
                {
                    ((ComboBox)d.Controls.Find("FloatTheme",true)[0]).SelectedIndex = 2;
                    ((TrackBar)d.Controls.Find("FloatTransparency",true)[0]).Value = 0;
                    Btn(d,"套用").PerformClick();
                });
                Check(!form.Visible && mini.Visible && mini.DarkAppearance && mini.Opacity == 1 && store.Load().Display.FloatTheme == "dark",
                    "tray recovers full opacity without opening the dashboard");
                int allWidth = mini.Width;
                InDialog<DisplayForm>(() => settings.PerformClick(), d =>
                {
                    foreach (ListViewItem item in DisplayList(d).Items) item.Checked = item.Name == Services.Kimi;
                    Btn(d,"套用").PerformClick();
                });
                Check(mini.Width < allWidth / 2 && mini.Controls.OfType<FloatingGlyph>().Single().Name == Services.Kimi, "one service collapses to one glyph");
                InDialog<DisplayForm>(() => settings.PerformClick(), d =>
                {
                    foreach (ListViewItem item in DisplayList(d).Items) item.Checked = false;
                    Btn(d,"套用").PerformClick();
                });
                Check(mini.Visible && mini.Controls.Count == 0 && mini.ContextMenuStrip != null, "no cards give one neutral graphical handle");
                toggle.PerformClick();
                Check(!mini.Visible && !toggle.Checked, "tray disables the floating window");
            }
        }

        private static ToolStripMenuItem MiniMenu(FloatingForm form, string text)
        { return form.ContextMenuStrip.Items.OfType<ToolStripMenuItem>().Single(i => i.Text == text); }
    }
}
