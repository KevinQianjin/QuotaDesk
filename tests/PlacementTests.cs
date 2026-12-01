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
        private static T PrivateField<T>(object value, string name)
        {
            return (T)value.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(value);
        }

        private static Dictionary<string, NotifyIcon> ServiceIcons(Dashboard form)
        {
            return PrivateField<Dictionary<string, NotifyIcon>>(PrivateField<ClockIcons>(form, "clockIcons"), "icons");
        }

        private static ComboBox Placement(DisplayForm dialog)
        {
            Descendants(dialog).OfType<TabControl>().Single().SelectedIndex = 2;
            return (ComboBox)dialog.Controls.Find("FloatPlacement", true)[0];
        }

        private static byte[] IconPixels(Icon icon)
        {
            using (var bitmap = icon.ToBitmap())
            using (var stream = new MemoryStream())
            {
                bitmap.Save(stream,System.Drawing.Imaging.ImageFormat.Png);
                return stream.ToArray();
            }
        }

        private static void PlacementDesktop(string dir)
        {
            var store = new RecordStore(Path.Combine(dir, "places.json"));
            var state = new Records { Display = DisplayOptions.Defaults(false) };
            var now = DateTime.UtcNow;
            state.Display.Floating = true; state.Display.FloatX = 54; state.Display.FloatY = 67; state.Display.Motion = false;
            state.Manual[Services.Codex] = new ManualSnapshot { RecordedUtc = now, Rows = new List<QuotaRow> {
                QuotaRow.FromInput("每週","18.75","%", now.AddDays(4)) } };
            state.Manual[Services.Gemini] = new ManualSnapshot { RecordedUtc = now, Rows = new List<QuotaRow> {
                QuotaRow.FromInput("聊天","10","%", now.AddMinutes(20)) } };
            store.Save(state);
            var transport = new TestTransport();
            using (var appIcon = LoadIcon())
            using (var form = TestDashboard(store, new MemoryVault(), new BalanceApi(transport), appIcon))
            {
                form.Show(); Application.DoEvents();
                var strip = Application.OpenForms.OfType<FloatingForm>().Single();
                Check(strip.Visible && !strip.Docked && strip.Location == new Point(54,67), "old enabled display settings restore the free window");
                InDialog<DisplayForm>(() => Btn(form,"顯示設定").PerformClick(), dialog =>
                {
                    var placement = Placement(dialog);
                    Check(placement.Items.Count == 4 && placement.SelectedIndex == 1, "all four placement modes are exposed in settings");
                    var slider = (TrackBar)dialog.Controls.Find("FloatTransparency",true)[0];
                    slider.Value = 100;
                    placement.SelectedIndex = 2;
                    var icons = ServiceIcons(form);
                    Check(icons.Values.Count(i => i.Visible) == 4, "fully transparent strip settings do not hide native clock icons");
                    placement.SelectedIndex = 1; slider.Value = 12; placement.SelectedIndex = 2;
                    Check(!strip.Visible && icons.Values.Count(i => i.Visible) == 4 &&
                        icons[Services.Codex].Text.Contains("18.75%") && icons[Services.Codex].ContextMenuStrip != null,
                        "clock mode uses real, individual notification icons with a precise tooltip and menu");
                    using (var bitmap = icons[Services.Codex].Icon.ToBitmap())
                        Check(bitmap.Width >= 16 && bitmap.GetPixel(0,0).A == 0, "native service icon has a transparent canvas");
                    Check(!dialog.Controls.Find("FloatTransparency",true)[0].Visible, "Windows clock background is separate from floating transparency");
                    ((CheckBox)dialog.Controls.Find("ClockFollow",true)[0]).Checked = false;
                    foreach (var box in Descendants(dialog).OfType<CheckBox>().Where(c => c.Name.StartsWith("Clock_")))
                        box.Checked = box.Name == "Clock_" + Services.Gemini || box.Name == "Clock_" + Services.Codex;
                    Check(icons.Values.Count(i => i.Visible) == 2 && icons[Services.Gemini].Visible &&
                        ((GlanceReading)icons[Services.Gemini].Tag).State == GlanceState.Low &&
                        !VisibleCards(form).Contains(Services.Gemini), "clock service selection and thresholds also work for hidden dashboard cards");
                    Btn(dialog,"套用").PerformClick();
                });
                var group = ServiceIcons(form); var codex = group[Services.Codex];
                var before = codex.Icon; var panel = Descendants(form).OfType<OverviewPanel>().Single();
                var pixels = IconPixels(before);
                panel.UpdateClock(now.AddMinutes(1));
                Check(codex.Icon == before, "an unchanged graphic keeps its native icon handle");
                var card = Descendants(form).OfType<ServiceCard>().Single(c => c.Name == Services.Codex);
                state.Manual[Services.Codex].Rows[0].Amount = 52.35m; card.SetManual(state.Manual[Services.Codex],true);
                Check(codex == group[Services.Codex] && codex.Icon != before && !IconPixels(codex.Icon).SequenceEqual(pixels) && codex.Text.Contains("52.35%") &&
                    ((GlanceReading)codex.Tag).Percent == 52.35m, "new quota replaces the image in the same notification slot");
                form.Close(); Application.DoEvents();
                Check(!form.Visible && !strip.Visible && codex.Visible && PrivateField<System.Windows.Forms.Timer>(form,"clockTimer").Enabled,
                    "clock icons still receive updates and reset countdowns with the dashboard in the tray");
                panel.UpdateClock(now.AddMinutes(21));
                Check(((GlanceReading)group[Services.Gemini].Tag).State == GlanceState.Waiting, "hidden service expires in the notification area");
                typeof(NotifyIcon).GetMethod("OnMouseClick",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(codex,
                    new object[] { new MouseEventArgs(MouseButtons.Left,1,0,0,0) });
                Check(form.Visible, "single clicking a clock icon opens the overview");
                var settings = codex.ContextMenuStrip.Items.OfType<ToolStripMenuItem>().Single(i => i.Text == "懸浮窗設定…");
                InDialog<DisplayForm>(() => settings.PerformClick(), dialog =>
                {
                    foreach (var box in Descendants(dialog).OfType<CheckBox>().Where(c => c.Name.StartsWith("Clock_"))) box.Checked = false;
                    Check(!group.Values.Any(i => i.Visible) && PrivateField<NotifyIcon>(form,"tray").Visible,
                        "clearing all selected clock services leaves the main settings icon available");
                    var placement = Placement(dialog); placement.SelectedIndex = 3;
                    Check(strip.Visible && strip.Docked && !group.Values.Any(i => i.Visible), "docked preview releases all service notification icons");
                    Btn(dialog,"取消").PerformClick();
                });
                var saved = store.Load().Display;
                Check(!strip.Visible && codex.Visible && saved.AtClock && saved.ClockServices.Count == 2 && saved.FloatX == 54,
                    "cancel restores the clock selection without moving the previous free window");
                InDialog<DisplayForm>(() => settings.PerformClick(), dialog =>
                {
                    Placement(dialog).SelectedIndex = 0; Btn(dialog,"套用").PerformClick();
                });
                var toggle = codex.ContextMenuStrip.Items.OfType<ToolStripMenuItem>().Single(i => i.Text == "顯示懸浮窗");
                Check(!group.Values.Any(i => i.Visible) && !strip.Visible && !store.Load().Display.Floating &&
                    PrivateField<NotifyIcon>(form,"tray").Visible, "off removes the quota icons and preserves the main recovery icon");
                toggle.PerformClick(); Check(codex.Visible && store.Load().Display.AtClock, "tray toggle restores the last mode");
            }
            using (var appIcon = LoadIcon())
            using (var form = TestDashboard(store,new MemoryVault(),new BalanceApi(transport),appIcon))
            {
                form.Show(); Application.DoEvents();
                var group = ServiceIcons(form);
                Check(!Application.OpenForms.OfType<FloatingForm>().Any() && group.Values.Count(i=>i.Visible)==2 &&
                    group[Services.Gemini].Visible, "clock-only mode and selected services survive restart");
                InDialog<DisplayForm>(() => Btn(form,"顯示設定").PerformClick(), dialog =>
                {
                    Placement(dialog).SelectedIndex = 3;
                    ((ComboBox)dialog.Controls.Find("FloatTheme",true)[0]).SelectedIndex = 2;
                    ((TrackBar)dialog.Controls.Find("FloatTransparency",true)[0]).Value = 38;
                    Btn(dialog,"套用").PerformClick();
                });
                var strip = Application.OpenForms.OfType<FloatingForm>().Single();
                var area = Screen.PrimaryScreen.WorkingArea;
                Check(strip.Visible && strip.Docked && area.Contains(strip.Bounds) && area.Right - strip.Right < 20 &&
                    area.Bottom - strip.Bottom < 150 && strip.DarkAppearance && Math.Abs(strip.Opacity-.62)<.005,
                    "docked strip anchors at bottom right with its chosen theme and transparency");
                form.Close(); var anchor = strip.Location;
                var glyph = strip.Controls.OfType<FloatingGlyph>().First();
                foreach (var evt in new[] { "OnMouseDown", "OnMouseMove", "OnMouseUp" })
                    typeof(Control).GetMethod(evt,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(glyph,
                        new object[] { new MouseEventArgs(MouseButtons.Left,1,evt == "OnMouseMove" ? 40 : 10,10,0) });
                Check(form.Visible && strip.Location == anchor && store.Load().Display.FloatX == 54,
                    "docked single click reveals dashboard and dragging cannot overwrite free coordinates");
                int right = strip.Right, previousWidth = strip.Width;
                InDialog<DisplayForm>(() => Btn(form,"顯示設定").PerformClick(), dialog =>
                {
                    foreach (ListViewItem item in DisplayList(dialog).Items) item.Checked = item.Name == Services.Codex;
                    Btn(dialog,"套用").PerformClick();
                });
                Check(strip.Width < previousWidth && strip.Right == right && strip.Controls.OfType<FloatingGlyph>().Count() == 1,
                    "changing visible cards resizes the dock to the left of its fixed right edge");
            }
            using (var appIcon = LoadIcon())
            using (var form = TestDashboard(store,new MemoryVault(),new BalanceApi(transport),appIcon))
            {
                form.Show(); Application.DoEvents();
                var strip = Application.OpenForms.OfType<FloatingForm>().Single();
                Check(strip.Visible && strip.Docked && strip.DarkAppearance && Math.Abs(strip.Opacity-.62)<.005, "docked placement survives restart");
                InDialog<DisplayForm>(() => Btn(form,"顯示設定").PerformClick(), dialog =>
                {
                    Placement(dialog).SelectedIndex=1; Btn(dialog,"套用").PerformClick();
                });
                Check(strip.Visible && !strip.Docked && strip.Location == new Point(54,67) && transport.Calls == 0,
                    "switching to free restores its saved position without new balance requests");
            }
        }
    }
}
