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
        private static QuotaPoint Reading(DateTime time, decimal value, DateTime? reset = null, decimal? paid = null)
        {
            return new QuotaPoint
            {
                Time = time,
                Amount = value,
                Reset = reset,
                Paid = paid
            };
        }

        private static void QuotaToolsRules(string dir)
        {
            var now = new DateTime(2026, 12, 2, 14, 0, 0, DateTimeKind.Utc);
            var target = new QuotaTarget(Services.Codex, "5 小時", "%");
            var settings = new RecordStore(Path.Combine(dir, "tools-options.json"));
            var o = DisplayOptions.Defaults(false);
            Check(o.CanAsk && o.CanDiagnose && o.CanReplay && !o.FocusMode && !o.Duets, "old settings load the five documented defaults");
            for (int mask = 0; mask < 32; mask++)
            {
                o.Ask = (mask & 1) != 0;
                o.Diagnostics = (mask & 2) != 0;
                o.Replay = (mask & 4) != 0;
                o.FocusMode = (mask & 8) != 0;
                o.Duets = (mask & 16) != 0;
                o.DuetFirst = Scholar.Newton;
                o.DuetSecond = Scholar.Bean;
                settings.Save(new Records { Display = o.Copy() });
                var saved = settings.Load().Display;
                int result = (saved.CanAsk ? 1 : 0) + (saved.CanDiagnose ? 2 : 0) + (saved.CanReplay ? 4 : 0) + (saved.FocusMode ? 8 : 0) + (saved.Duets ? 16 : 0);
                Check(result == mask && saved.FirstActor == Scholar.Newton && saved.SecondActor == Scholar.Bean, "toggle combination " + mask + " survives restart");
            }

            string root = Path.Combine(dir, "sample-history");
            var journal = new QuotaHistory(root, true);
            var s = journal.Observe(target, "profile", Reading(now.AddDays(-2), 51), now);
            journal.Observe(target, "profile", Reading(now.AddMinutes(-20), 40, now.AddMinutes(-5)), now);
            journal.Observe(target, "profile", Reading(now.AddMinutes(-20), 40, now.AddMinutes(-5)), now);
            journal.Observe(target, "profile", Reading(now.AddMinutes(-2), 89, now.AddHours(5)), now);
            journal.Observe(target, "profile", Reading(now.AddMinutes(-2), 90, now.AddHours(5)), now);
            journal.Observe(target, "profile", Reading(now.AddHours(-1), 10), now);
            var day = journal.Range(s, now.AddDays(-1), now);
            var week = journal.Range(s, now.AddDays(-7), now);
            Check(day.Count == 2 && week.Count == 3 && day.Last().Amount == 90 && QuotaPoint.Change(target, day[0], day[1]) == "新週期回報" && !QuotaHistory.Connected(day[0], day[1]), "true report clock, correction, reset and 24h/7d filtering");
            var old = week[0];
            Check(!QuotaHistory.Connected(old, day[0]), "no interpolation over missing reports");
            var cash = new QuotaTarget(Services.DeepSeek, "CNY 可用餘額", "CNY");
            Check(QuotaPoint.Change(cash, Reading(now, 7, null, 4), Reading(now.AddMinutes(5), 11, null, 8)) == "儲值餘額增加", "cash component identifies a balance increase");
            var copy = new QuotaHistory(root, true);
            var same = copy.Observe(target, "profile", Reading(now.AddMinutes(-2), 90, now.AddHours(5)), now);
            Check(copy.Range(same, now.AddDays(-7), now).Count == 3, "restart reads persistent samples and suppresses duplicate cached data");
            var file = Directory.GetFiles(root, "*.qdh", SearchOption.AllDirectories).First(n => n.Contains("20261202"));
            using (var f = new FileStream(file, FileMode.Append))
            {
                f.WriteByte(123);
            }

            copy.Observe(target, "profile", Reading(now.AddMinutes(-1), 80), now);
            Check(new FileInfo(file).Length % 49 == 0, "partial append recovers without losing a prior sample");
            copy.SetRecording(false);
            long before = new FileInfo(file).Length;
            copy.Observe(target, "profile", Reading(now, 75), now);
            Check(copy.Range(same, now.AddDays(-7), now).Count == 0 && new FileInfo(file).Length == before && same.Previous.Amount == 80, "replay off stops disk writes while the in-memory comparison continues");
            copy.SetRecording(true);
            copy.Observe(target, "profile", Reading(now.AddMinutes(2), 73), now.AddMinutes(2));
            Check(copy.Range(same, now.AddDays(-7), now.AddMinutes(2)).Last().BreakBefore, "re-enabled recording begins a separate chart segment");
            var different = copy.Observe(target, "other profile", Reading(now, 18), now);
            Check(different.Previous == null && copy.Range(different, now.AddDays(-7), now).Count == 1, "account changes isolate histories");
            var storage = Path.Combine(dir, "work-samples.json");
            var work = new WorkSession(storage);
            o.FocusMode = true;
            o.Replay = false;
            o.LowPercent = 45;
            work.Enable(true, now);
            for (int run = 0; run < 3; run++)
            {
                DateTime start = now.AddHours(run * 2);
                var model = new QuotaSeries(target, "work")
                {
                    Current = Reading(start, 50)
                };
                Check(work.Start(new[] { model }, 60, o, start), "start an independent focus session");
                int warnings = 0;
                for (int step = 1; step <= 6; step++)
                {
                    model.Current = Reading(start.AddMinutes(step * 10), 50 - step * 2);
                    if (work.Observe(model, o))
                        warnings++;
                    if (step == 3)
                    {
                        work = new WorkSession(storage);
                        work.Enable(true, model.Current.Time);
                    }
                }

                Check(warnings == 1 && work.Active.Items.Single().Warned && work.Expire(start.AddHours(1)), "one threshold notification survives a restarted session and completion");
            }

            var compare = new QuotaSeries(target, "work")
            {
                Current = Reading(now.AddHours(8), 50)
            };
            Check(work.Estimate(compare, 60, now.AddHours(8)).Contains("12.00～12.00") && work.Estimate(compare, 45, now.AddHours(8)).Contains("0/3"), "only comparable completed sessions contribute to the estimate");
            work.Start(new[] { compare }, 60, o, now.AddHours(8));
            compare.Current = Reading(now.AddHours(9), 40);
            work.Observe(compare, o);
            work.Expire(now.AddHours(9));
            Check(work.Estimate(compare, 60, now.AddHours(9)).Contains("最近 3 次"), "a gap is excluded from work estimates");
            work.Start(new[] { compare }, 60, o, now.AddHours(9));
            work.Enable(false, now.AddHours(9));
            Check(work.Active == null, "disabling focus ends its active session");
            var pair = new TheatreCue();
            var reset = now.AddMinutes(2);
            pair.Observe(QuotaMood.Low, reset, now, now, false, true, false);
            pair.Observe(QuotaMood.Waiting, reset, now, reset, false, true, false);
            pair.Observe(QuotaMood.High, null, now, reset, false, true, false);
            Check(pair.DuetProgress < 0 && pair.Mood == QuotaMood.Waiting, "a deadline and stale report never celebrate");
            pair.Observe(QuotaMood.High, reset.AddDays(1), reset, reset, false, true, false);
            Check(pair.DuetProgress >= 0 && !pair.DuetMoves && pair.NextFrameMs > 100, "independent still duet on a newly confirmed cycle");
            pair.Observe(QuotaMood.High, reset.AddDays(1), reset, reset, false, false, false);
            Check(pair.DuetProgress < 0, "turning off the duet clears it immediately");
        }

        private static void OpenToolMenu(Control source, string title)
        {
            var menu = source.ContextMenuStrip;
            menu.Show(source, new Point(2, 2));
            menu.Items.Cast<ToolStripItem>().Single(i => i.Text == title).PerformClick();
            menu.Close();
        }

        private static void QuotaToolsDesktop(string dir)
        {
            var store = new RecordStore(Path.Combine(dir, "tools-ui.json"));
            var data = new Records
            {
                Display = DisplayOptions.Defaults(false)
            };
            var now = DateTime.UtcNow;
            data.Display.Replay = false;
            data.Display.Ask = false;
            data.Display.Diagnostics = false;
            data.Display.Floating = true;
            data.Display.FloatPlacement = DisplayOptions.ClockPlacement;
            data.Display.FloatCharacter = Scholar.Turing;
            var sample = new ManualSnapshot
            {
                RecordedUtc = now.AddMinutes(-12),
                Rows = new List<QuotaRow>
                {
                    QuotaRow.FromInput("5 小時", "62", "%", now.AddHours(1)),
                    QuotaRow.FromInput("每週", "88", "%", now.AddDays(3))
                }
            };
            data.Manual[Services.Codex] = sample;
            store.Save(data);
            using (var icon = LoadIcon())
            using (var form = TestDashboard(store, new MemoryVault(), new BalanceApi(new TestTransport()), icon))
            {
                form.Show();
                Application.DoEvents();
                var card = Descendants(form).OfType<ServiceCard>().Single(c => c.Name == Services.Codex);
                Func<QuotaRing> ring = () => card.Dials.First().Ring;
                var more = Btn(card, "⋯");
                Action settings = () => Btn(form, "顯示設定").PerformClick();
                Action<DisplayForm, bool> toggles = (dialog, apply) =>
                {
                    var tabs = Descendants(dialog).OfType<TabControl>().Single();
                    tabs.SelectedTab = tabs.TabPages.Cast<TabPage>().Single(t => t.Text == "額度工具");
                    foreach (var name in new[] { "Ask", "Diagnostics", "Replay", "FocusMode", "Duets" })
                        ((CheckBox)dialog.Controls.Find(name, true).Single()).Checked = true;
                    ((ComboBox)dialog.Controls.Find("DuetFirst", true).Single()).SelectedIndex = (int)Scholar.Oppenheimer;
                    ((ComboBox)dialog.Controls.Find("DuetSecond", true).Single()).SelectedIndex = (int)Scholar.Turing;
                    Btn(dialog, apply ? "套用" : "取消").PerformClick();
                };
                InDialog<DisplayForm>(settings, d => toggles(d, false));
                Check(!store.Load().Display.CanReplay && !Directory.Exists(store.Sidecar("history")), "cancelled switches neither write history nor alter configuration");
                InDialog<DisplayForm>(settings, d => toggles(d, true));
                Check(store.Load().Display.Duets && Directory.Exists(store.Sidecar("history")), "tools apply without requiring a restart");
                sample.RecordedUtc = now.AddMinutes(-2);
                sample.Rows[0].Amount = 54;
                card.SetManual(sample, true);
                InDialog<AskQuotaForm>(() => OpenToolMenu(ring(), "問這個額度…"), dialog =>
                {
                    var answer = dialog.Controls.Find("QuotaAnswer", true).Single();
                    Check(answer.Text.Contains("8.00 個百分點"), "ask uses real per-window differences");
                    ((ComboBox)dialog.Controls.Find("QuotaQuestion", true).Single()).SelectedIndex = 2;
                    Check(answer.Text.Contains("重設"), "ask supplies reported reset");
                    Btn(dialog, "關閉").PerformClick();
                });
                var number = card.Dials.First().Controls.Cast<Control>().Single(c => c.Text == "54.00%");
                Until(() => ring().ShownPercentage == 54, "live ring finishes its own transition before historical scrubbing");
                InDialog<ReplayForm>(() => typeof(Control).GetMethod("OnClick", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(number, new object[] { EventArgs.Empty }), dialog =>
                {
                    var slider = (TrackBar)dialog.Controls.Find("ReplayTime", true).Single();
                    Check(slider.Maximum == 1, "two real observations are available");
                    slider.Value = 0;
                    Check(dialog.Controls.Find("ReplayValue", true).Single().Text == "62.00%" && ring().ShownPercentage == 54, "scrubbing changes only the historical ring · " + dialog.Controls.Find("ReplayValue", true).Single().Text + " / " + ring().ShownPercentage);
                    ((ComboBox)dialog.Controls.Find("ReplayRange", true).Single()).SelectedIndex = 1;
                    Btn(dialog, "關閉").PerformClick();
                });
                InDialog<SyncDiagnosticForm>(() => OpenToolMenu(more, "同步診斷…"), dialog =>
                {
                    Check(dialog.Controls.Find("Diagnostic1", true).Single().Text.Contains(LocalTime.Display(sample.RecordedUtc)), "diagnostics shows report time without turning a repaint into a check");
                    Check(dialog.Controls.Find("Diagnostic3",true).Single().Text.Length>0,"diagnostics gives next check separately from source freshness");
                    Btn(dialog, "關閉").PerformClick();
                });
                InDialog<WorkForm>(() => OpenToolMenu(more, "開工模式…"), dialog =>
                {
                    var choices = (CheckedListBox)dialog.Controls.Find("WorkQuotas", true).Single();
                    Check(choices.CheckedItems.Count == 2, "starting from Codex selects both of its windows");
                    Btn(dialog, "開始工作").PerformClick();
                });
                var floating = Application.OpenForms.OfType<FloatingForm>().Single();
                var clockPortrait = PrivateField<NotifyIcon>(PrivateField<ClockIcons>(form, "clockIcons"), "portrait");
                Check(!clockPortrait.Visible && floating.Controls.OfType<ScholarStage>().Single().Character == Scholar.Turing,
                    "work mode transfers the single character from the clock to the work strip");
                var glyphs = Descendants(floating).OfType<FloatingGlyph>().ToList();
                Check(floating.Visible && glyphs.Count == 2 && glyphs.Select(g => g.Name).Distinct().Count() == 2 && glyphs.Any(g => g.AccessibleName.Contains("每週")), "focus float has two independently named glyphs of the same service");
                var boundary = DateTime.UtcNow.AddSeconds(-5);
                sample.RecordedUtc = boundary.AddMinutes(-2);
                sample.Rows[0].ResetUtc = boundary;
                sample.Rows[0].Amount = 10;
                card.SetManual(sample, true, "Codex 本機回報");
                Check(ring().Actor == null && ring().Timing.Mood == QuotaMood.Waiting && ring().Timing.DuetProgress < 0, "duet waits on its own even with solo portraits off");
                sample.RecordedUtc = DateTime.UtcNow;
                sample.Rows[0].ResetUtc = sample.RecordedUtc.AddHours(5);
                sample.Rows[0].Amount = 91;
                card.SetManual(sample, true, "Codex 本機回報");
                Check(ring().Timing.DuetProgress >= 0 && ring().Percentage == 91 && card.Dials.Last().Ring.Timing.DuetProgress < 0, "only the replenished live quota receives its duo");
                Until(() => ring().Timing.DuetProgress < 0, "the duet returns to the ordinary ring");
                card.SetManual(sample, true, "Codex 本機回報");
                Check(ring().Timing.DuetProgress < 0, "unchanged source cannot repeat a duet");
                InDialog<DisplayForm>(settings, dialog =>
                {
                    foreach (var name in new[] { "Ask", "Diagnostics", "Replay", "FocusMode", "Duets" })
                        ((CheckBox)dialog.Controls.Find(name, true).Single()).Checked = false;
                    Btn(dialog, "套用").PerformClick();
                });
                Check(clockPortrait.Visible && clockPortrait.Text.Contains("圖靈"),
                    "ending work returns the single character to the clock");
                Check(!floating.Visible && !more.ContextMenuStrip.Items.Cast<ToolStripItem>().Single(i => i.Text == "開工模式…").Available && !ring().ContextMenuStrip.Items.Cast<ToolStripItem>().Single(i => i.Text == "問這個額度…").Available,
                    "turning the features off closes the temporary float and removes their entry points");
            }
        }
    }
}
