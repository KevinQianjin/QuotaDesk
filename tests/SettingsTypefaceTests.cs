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
        private static void TypefaceRules(string dir)
        {
            string path = Path.Combine(dir, "settings-fonts.json");
            var store = new RecordStore(path);
            var previous = DisplayOptions.Defaults(false);
            previous.Theme = "dark";
            previous.ShowDeepSeekUsd = true;
            store.Save(new Records { Display = previous });
            Check(!File.ReadAllText(path).Contains("Typeface"), "the default layout remains compatible with records without a font field");
            var data = store.Load();
            Check(data.Display.Typeface == null && data.Display.ShowDeepSeekUsd, "existing display options retain their typeface and currency defaults");
            data.Display.Typeface = "unknown-family";
            data.Display.Normalize();
            Check(data.Display.Typeface == null && data.Display.Theme == "dark", "an unrecognized font only resets typography");
            data.Display.Typeface = "PMingLiU";
            store.Save(data);
            Check(store.Load().Display.Copy().Typeface == "PMingLiU", "a known family key survives saving, copying and moving machines");
            var choices = InterfaceTypeface.ForPicker(null);
            Check(choices.First().Key == null && choices.Any(c => c.Key == "system") && choices.All(c => c.Available), "font choices include both defaults and available families");
            var saved = InterfaceTypeface.Find("PMingLiU");
            Check(InterfaceTypeface.ForPicker(saved.Key).Contains(saved), "a saved preference remains visible if its font is removed");
            if (!saved.Available)
                Check(saved.For(TextRole.Number) == choices.First().For(TextRole.Number) && saved.ToString().Contains("未安裝"), "a missing family is labelled and renders the default samples");
        }

        private static void TypefaceDesktop(string dir)
        {
            var store = new RecordStore(Path.Combine(dir, "typeface-ui.json"));
            var data = new Records { Display = DisplayOptions.Defaults(false) };
            data.Manual[Services.Codex] = new ManualSnapshot { RecordedUtc = DateTime.UtcNow, Rows = new List<QuotaRow> {
                QuotaRow.FromInput("每週", "76.50", "%", null) } };
            store.Save(data);
            var original = InterfaceTypeface.Find(null);
            var options = InterfaceTypeface.ForPicker(null);
            var chosen = options.FirstOrDefault(f => f.Key != null && f.Key != "system" &&
                f.For(TextRole.Body).Name != original.For(TextRole.Body).Name) ?? InterfaceTypeface.Find("system");
            using (var icon = LoadIcon())
            {
                using (var dashboard = TestDashboard(store, new MemoryVault(), new BalanceApi(new TestTransport()), icon))
                {
                    dashboard.Show();
                    Application.DoEvents();
                    Action settings = () => Btn(dashboard, "顯示設定").PerformClick();
                    InDialog<DisplayForm>(settings, dialog =>
                    {
                        var links = Descendants(dialog).OfType<SettingsNavItem>().OrderBy(nav => nav.TabIndex).ToArray();
                        var tabs = Descendants(dialog).OfType<TabControl>().Single();
                        Check(links.Count(item=>item.Visible)==3 && links[0].Checked, "only three common categories appear on the default settings page");
                        var more=(Button)dialog.Controls.Find("MoreSettings",true).Single();
                        more.PerformClick();
                        var menu=PrivateField<ContextMenuStrip>(Descendants(dialog).OfType<SettingsShell>().Single(),"extra");
                        Check(menu.Visible && menu.Items.Count==2, "the compact menu contains both additional settings categories");
                        menu.Items[1].PerformClick();menu.Close();
                        Check(tabs.SelectedTab.Text=="額度工具" && more.Text.Contains("額度工具"), "advanced tools can be opened from More");
                        links[0].PerformClick();
                        dialog.ClientSize = new Size(824, 514);
                        Application.DoEvents();
                        Check(links[0].Left == links[1].Left && links[1].Top > links[0].Top, "wide settings use the side rail");
                        var brand = Descendants(dialog).OfType<Label>().Single(c => c.Text == "QuotaDesk");
                        Check(brand.Visible && !brand.AutoEllipsis && brand.Width >= brand.GetPreferredSize(Size.Empty).Width,
                            "the side rail accommodates the complete brand in the current typeface");
                        links[1].PerformClick();
                        Check(tabs.SelectedTab.Text == "外觀與提示" && links[1].Checked, "clicking a category shows its original settings page");
                        var processKey = typeof(DisplayForm).GetMethod("ProcessCmdKey", BindingFlags.NonPublic | BindingFlags.Instance);
                        processKey.Invoke(dialog, new object[] { new Message(), Keys.Control | Keys.Tab });
                        Check(links[2].Checked && tabs.SelectedTab.Text == "懸浮窗", "Control-Tab moves to the next category");
                        processKey.Invoke(dialog, new object[] { new Message(), Keys.Control | Keys.Shift | Keys.Tab });
                        dialog.ClientSize = new Size(650, 455);
                        Application.DoEvents();
                        Check(links[0].Top == links[1].Top && links[0].Right <= links[1].Left, "compact settings keep all categories in one row");
                        var page = tabs.SelectedTab;
                        var thresholdSection = (Button)dialog.Controls.Find("AppearanceLimits", true).Single();
                        if (thresholdSection.Visible) thresholdSection.PerformClick();
                        var fields = Descendants(page).OfType<NumericUpDown>().ToList();
                        Check(fields.Count == 6 && fields.All(field => field.Visible && field.Height > 0 &&
                            page.ClientRectangle.Contains(page.RectangleToClient(field.RectangleToScreen(field.ClientRectangle)))),
                            "all six quota threshold fields fit the compact appearance page");
                        if (thresholdSection.Visible) ((Button)dialog.Controls.Find("AppearanceLook", true).Single()).PerformClick();
                        var picker = (ComboBox)dialog.Controls.Find("Typeface", true).Single();
                        picker.Focus();
                        picker.DroppedDown = true;
                        Application.DoEvents();
                        Check(picker.DroppedDown && picker.AccessibleName == "介面字體", "the font chooser opens the native accessible list");
                        picker.SelectedItem = chosen;
                        picker.DroppedDown = false;
                        var preview = (TypefacePreview)dialog.Controls.Find("TypefacePreview", true).Single();
                        Check(preview.Face == chosen && InterfaceTypeface.Current == original &&
                            preview.AccessibleDescription.Contains("86.00%"), "the live sample changes while the dashboard retains its current font");
                        Btn(dialog, "取消").PerformClick();
                    });
                    Check(store.Load().Display.Typeface == null && InterfaceTypeface.Current == original, "cancel discards the font draft");
                    InDialog<DisplayForm>(settings, dialog =>
                    {
                        ((SettingsNavItem)dialog.Controls.Find("Section1", true).Single()).PerformClick();
                        ((ComboBox)dialog.Controls.Find("Typeface", true).Single()).SelectedItem = chosen;
                        Btn(dialog, "套用").PerformClick();
                    });
                    Application.DoEvents();
                    string family = chosen.For(TextRole.Body).Name;
                    var amount = Descendants(dashboard).OfType<OverviewLabel>().Single(c => c.Text == "76.50%");
                    Check(store.Load().Display.Typeface == chosen.Key && dashboard.Font.Name == family && amount.Font.Name == family,
                        "apply persists and updates the visible quota amount without restarting");
                    Check(Btn(dashboard, "顯示設定").Font.Name == family && dashboard.Controls.Find("Footer", true).Single().Font.Name == family,
                        "header controls and the fitted footer follow the selected family");
                }
                InterfaceTypeface.Use(null);
                using (var reopened = TestDashboard(store, new MemoryVault(), new BalanceApi(new TestTransport()), icon))
                {
                    reopened.Show();
                    Application.DoEvents();
                    Check(InterfaceTypeface.Current == chosen && reopened.Font.Name == chosen.For(TextRole.Body).Name, "startup restores the saved typeface");
                    InDialog<DisplayForm>(() => Btn(reopened, "顯示設定").PerformClick(), dialog =>
                    {
                        ((SettingsNavItem)dialog.Controls.Find("Section1", true).Single()).PerformClick();
                        var picker = (ComboBox)dialog.Controls.Find("Typeface", true).Single();
                        Check(picker.SelectedItem == chosen, "the next settings editor opens with the persisted family");
                        picker.SelectedItem = original;
                        Btn(dialog, "套用").PerformClick();
                    });
                    Check(store.Load().Display.Typeface == null && InterfaceTypeface.Current == original, "choosing QuotaDesk defaults restores the original roles");
                }
            }
        }
    }
}
