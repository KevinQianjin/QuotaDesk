using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private static void FittedSettings()
        {
            var original = InterfaceTypeface.Current;
            var installed = InterfaceTypeface.ForPicker(null).Where(f => f.Key != null && f.Available)
                .OrderByDescending(f => f.For(TextRole.Bold).Height).First();
            try
            {
                foreach (var face in new[] { original, installed }.Distinct())
                {
                    InterfaceTypeface.Use(face.Key);
                    CheckSettingsFit();
                }
            }
            finally { InterfaceTypeface.Use(original.Key); }
        }

        private static void CheckSettingsFit()
        {
            using (var dialog = new DisplayForm(DisplayOptions.Defaults(false)))
            {
                dialog.Show();
                var cards = DisplayList(dialog);
                Check(cards.Items[Services.Codex].Checked && !cards.Items[Services.Gemini].Checked,
                    "initial scaling preserves both checked and hidden cards");
                cards.Items[Services.Codex].Checked = false;
                cards.Items[Services.Gemini].Checked = true;
                var draftCards = cards.CheckedItems.Cast<ListViewItem>().Select(item => item.Name).ToArray();
                var tabs = Descendants(dialog).OfType<TabControl>().Single();
                var look = (Button)dialog.Controls.Find("AppearanceLook", true).Single();
                var limits = (Button)dialog.Controls.Find("AppearanceLimits", true).Single();
                foreach (float dpi in new[] { 1f, 1.25f, 1.5f, 1.75f, 2f })
                {
                    foreach (var size in new[] { new Size(1920, 1080), new Size(1366, 728), new Size(826, 566) })
                    {
                        var work = new Rectangle(Point.Empty, size);
                        dialog.FitToWorkArea(work, dpi, work);
                        tabs.SelectedIndex = 1;
                        Application.DoEvents();
                        if (look.Visible) look.PerformClick();
                        Check(cards.CheckedItems.Cast<ListViewItem>().Select(item => item.Name).SequenceEqual(draftCards),
                            "resizing preserves unsaved card visibility choices");
                        Check(work.Contains(dialog.Bounds), "settings stay inside the available monitor at " + dpi + " / " + size);
                        var sample = dialog.Controls.Find("TypefacePreview", true).Single();
                        var theme = (ComboBox)dialog.Controls.Find("Theme", true).Single();
                        var face = (ComboBox)dialog.Controls.Find("Typeface", true).Single();
                        Check(theme.Visible && face.Visible && sample.Visible && LeftTop(theme).Y + theme.Height <= LeftTop(face).Y &&
                            LeftTop(face).Y + face.Height <= LeftTop(sample).Y, "native selectors clear each other and the font sample");
                        var motion = dialog.Controls.Find("Motion", true).Single();
                        Check(LeftTop(sample).Y + sample.Height <= LeftTop(motion).Y && LeftTop(motion).Y + motion.Height <=
                            LeftTop(tabs.SelectedTab).Y + tabs.SelectedTab.ClientSize.Height, "the sample and animation switch are fully visible");
                        if (limits.Visible) limits.PerformClick();
                        var entries = Descendants(tabs.SelectedTab).OfType<NumericUpDown>().ToArray();
                        Check(entries.Length == 6 && entries.All(n => n.Visible && n.Height >= n.PreferredHeight &&
                            n.Parent.ClientRectangle.Contains(n.Bounds) && tabs.SelectedTab.ClientRectangle.Contains(
                            tabs.SelectedTab.RectangleToClient(n.RectangleToScreen(n.ClientRectangle)))),
                            "all numeric editors retain their native height inside the thresholds page at " + dpi + " / " + size);
                        var lower = entries.Where(n => n.AccessibleName.EndsWith("偏低")).OrderBy(n => LeftTop(n).Y).ToArray();
                        Check(lower.Zip(lower.Skip(1), (a, b) => LeftTop(a).Y + a.Height < LeftTop(b).Y).All(clear => clear),
                            "thresholds occupy separate rows at every supported scale");
                        var footer = Btn(dialog, "套用");
                        var back = Btn(dialog, "取消");
                        Check(dialog.ClientRectangle.Contains(dialog.RectangleToClient(footer.RectangleToScreen(footer.ClientRectangle))) &&
                            LeftTop(back).X + back.Width <= LeftTop(footer).X && footer.Height >= footer.Font.Height,
                            "both footer buttons remain reachable and legible");
                        tabs.SelectedIndex = 2;
                        ((ComboBox)dialog.Controls.Find("FloatPlacement", true).Single()).SelectedIndex = 3;
                        Application.DoEvents();
                        var character = (ComboBox)dialog.Controls.Find("FloatCharacter", true).Single();
                        var floatTheme = (ComboBox)dialog.Controls.Find("FloatTheme", true).Single();
                        Check(character.Visible && LeftTop(character).Y + character.Height <= LeftTop(floatTheme).Y,
                            "the portrait and theme selectors each have their own row");
                    }
                }
            }
        }

        private static Point LeftTop(Control control) { return control.PointToScreen(Point.Empty); }

        private static void FloatingPortraits(string dir)
        {
            var store = new RecordStore(Path.Combine(dir, "float-portrait.json"));
            var state = new Records { Display = DisplayOptions.Defaults(false) };
            state.Display.Floating = true;
            state.Display.Motion = false;
            state.Display.Hidden = state.Display.Order.Where(id => id != Services.Codex).ToList();
            state.Manual[Services.Codex] = new ManualSnapshot { RecordedUtc = DateTime.UtcNow, Rows = new List<QuotaRow> {
                QuotaRow.FromInput("每週", "7", "%", DateTime.UtcNow.AddDays(2)) } };
            store.Save(state);
            var invalid = state.Display.Copy();
            invalid.FloatCharacter = (Scholar)80;
            invalid.Normalize();
            Check(!invalid.FloatCharacter.HasValue && !store.Load().Display.FloatCharacter.HasValue, "old and unrecognized portrait preferences default to off");
            var wire = new TestTransport();
            using (var icon = LoadIcon())
            using (var dashboard = TestDashboard(store, new MemoryVault(), new BalanceApi(wire), icon))
            {
                dashboard.Show(); Application.DoEvents();
                var strip = Application.OpenForms.OfType<FloatingForm>().Single();
                Action settings = () => Btn(dashboard, "顯示設定").PerformClick();
                Check(strip.Controls.OfType<ScholarStage>().Count() == 0, "the original graph-only floating strip is the default");
                int originalWidth = strip.Width;
                InDialog<DisplayForm>(settings, dialog =>
                {
                    var mode = Placement(dialog);
                    var picker = (ComboBox)dialog.Controls.Find("FloatCharacter", true).Single();
                    Check(picker.Items.Count == ScholarArt.Names.Length + 1 && picker.SelectedIndex == 0, "one picker offers off and all six actors");
                    foreach (Scholar who in Enum.GetValues(typeof(Scholar)))
                    {
                        picker.SelectedIndex = (int)who + 1;
                        var person = strip.Controls.OfType<ScholarStage>().Single();
                        Check(person.Character == who && person.Mood == QuotaMood.Low && !person.Playing &&
                            strip.Controls.OfType<FloatingGlyph>().Single().Right <= person.Left && strip.Width > originalWidth,
                            "each character replaces the same portrait and keeps the quota glyph visible");
                    }
                    mode.SelectedIndex = 2;
                    var manager = PrivateField<ClockIcons>(dashboard, "clockIcons");
                    var trayPerson = PrivateField<NotifyIcon>(manager, "portrait");
                    Check(trayPerson.Visible && trayPerson.Text.Contains("圖靈") && trayPerson.Icon != null && !strip.Visible,
                        "clock mode displays the single chosen portrait beside the quota notification icons");
                    picker.SelectedIndex = 0;
                    Check(!trayPerson.Visible && trayPerson.Icon == null && ServiceIcons(dashboard)[Services.Codex].Visible,
                        "turning the portrait off releases only its notification icon");
                    mode.SelectedIndex = 3;
                    picker.SelectedIndex = 1 + (int)Scholar.Newton;
                    Btn(dialog, "取消").PerformClick();
                });
                Check(strip.Visible && !strip.Docked && strip.Width == originalWidth && !strip.Controls.OfType<ScholarStage>().Any() &&
                    !store.Load().Display.FloatCharacter.HasValue, "cancel rolls back the preview, position and original width");
                InDialog<DisplayForm>(settings, dialog =>
                {
                    Placement(dialog).SelectedIndex = 3;
                    ((ComboBox)dialog.Controls.Find("FloatCharacter", true).Single()).SelectedIndex = (int)Scholar.Einstein + 1;
                    Btn(dialog, "套用").PerformClick();
                });
                Check(strip.Docked && strip.Controls.OfType<ScholarStage>().Single().Character == Scholar.Einstein &&
                    store.Load().Display.Copy().FloatCharacter == Scholar.Einstein, "an explicitly selected first enum value survives save and copy");
            }
            using (var icon = LoadIcon())
            using (var dashboard = TestDashboard(store, new MemoryVault(), new BalanceApi(wire), icon))
            {
                dashboard.Show(); Application.DoEvents();
                var strip = Application.OpenForms.OfType<FloatingForm>().Single();
                Check(strip.Controls.OfType<ScholarStage>().Single().Character == Scholar.Einstein, "the saved companion reappears on restart");
                InDialog<DisplayForm>(() => Btn(dashboard, "顯示設定").PerformClick(), dialog =>
                {
                    Placement(dialog);
                    var picker = (ComboBox)dialog.Controls.Find("FloatCharacter", true).Single();
                    Check(picker.SelectedIndex == (int)Scholar.Einstein + 1, "the reopened editor selects the saved character");
                    picker.SelectedIndex = 0;
                    Btn(dialog, "套用").PerformClick();
                });
                Check(strip.Visible && !strip.Controls.OfType<ScholarStage>().Any() && store.Load().Display.FloatCharacter == null &&
                    wire.Calls == 0, "turning off persists while quota display continues without additional service queries");
            }
        }
    }
}
