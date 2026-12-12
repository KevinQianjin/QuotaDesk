using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class FloatingSettings : Panel
    {
        private readonly ComboBox position, theme, character;
        private TheatreMode actorMode;
        private bool actorTalk;
        private readonly TrackBar transparency;
        private readonly CheckBox follow;
        private readonly List<CheckBox> services = new List<CheckBox>();
        private HashSet<string> dashboardServices;
        private string lastPlacement;
        private bool syncing;
        internal event Action PreviewChanged;

        internal FloatingSettings(DisplayOptions current)
        {
            Dock = DockStyle.Fill; Margin = Padding.Empty; lastPlacement = current.FloatPlacement;
            dashboardServices = new HashSet<string>(current.Order.Except(current.Hidden));
            var root = Ui.Table(1, 3); Ui.Col(root, -100); Ui.Row(root, 41); Ui.Row(root, 41); Ui.Row(root, -1); Controls.Add(root);
            var selector = Ui.Table(2, 1); Ui.Col(selector, -42); Ui.Col(selector, -58); Ui.Row(selector, -1);
            selector.Controls.Add(Ui.Label(Loc.T("顯示位置"), Ui.Bold, Ui.Ink), 0, 0);
            position = Choice("FloatPlacement", Loc.T("顯示位置"), Loc.T("關閉"), Loc.T("自由浮動"), Loc.T("時鐘旁（放進工作列）"), Loc.T("工作列上方"));
            position.SelectedIndex = !current.Floating ? 0 : current.AtClock ? 2 : lastPlacement == DisplayOptions.DockPlacement ? 3 : 1;
            selector.Controls.Add(position, 1, 0); root.Controls.Add(selector, 0, 0);

            var portraits = Ui.Table(2, 1);
            Ui.Col(portraits, -42); Ui.Col(portraits, -58); Ui.Row(portraits, -1);
            actorMode = current.FloatingMode;
            actorTalk = current.FloatTalk != false;
            portraits.Controls.Add(Ui.Button(Loc.T("人物演出設定…"), false, (s, e) => {
                using (var dialog = new Form())
                {
                    var grid = QuotaToolUi.Layout(dialog, Loc.T("懸浮窗人物"), new Size(370, 217), 34, 43, -1, 40);
                    grid.Controls.Add(Ui.Label(Loc.T("懸浮窗人物模式"), Ui.Bold, Ui.Ink), 0, 0);
                    var modes = Choice("FloatMode", Loc.T("人物模式"), Loc.T("關閉"), Loc.T("只顯示靜態表情"), Loc.T("只在事件時播放"), Loc.T("持續動作"));
                    modes.SelectedIndex = (int)actorMode;
                    grid.Controls.Add(modes, 0, 1);
                    var talk = new SettingsSwitch { Text = Loc.T("點人物查看目前狀態"), Checked = actorTalk };
                    grid.Controls.Add(talk, 0, 2);
                    grid.Controls.Add(Ui.Button(Loc.T("套用預覽"), true, (a,b) => { dialog.DialogResult = DialogResult.OK; }), 0, 3);
                    if (dialog.ShowDialog(this) == DialogResult.OK) { actorMode = (TheatreMode)modes.SelectedIndex; actorTalk = talk.Checked; Changed(); }
                }
            }), 0, 0);
            character = Choice("FloatCharacter", Loc.T("懸浮窗人物"), Loc.T("關閉"));
            character.Items.AddRange(ScholarArt.Names);
            character.SelectedIndex = current.FloatCharacter.HasValue ? 1 + (int)current.FloatCharacter.Value : 0;
            portraits.Controls.Add(character, 1, 0);
            root.Controls.Add(portraits, 0, 1);

            var body = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty }; root.Controls.Add(body, 0, 2);
            var strip = Ui.Table(2, 6); Ui.Col(strip, -42); Ui.Col(strip, -58);
            foreach (int h in new[] { 38, 26, 33, 26, 46, -1 }) Ui.Row(strip, h);
            body.Controls.Add(strip);
            strip.Controls.Add(Ui.Label(Loc.T("懸浮窗主題"), Ui.Body, Ui.Ink), 0, 0);
            theme = Choice("FloatTheme", Loc.T("懸浮窗主題"), Loc.T("跟隨總覽"), Loc.T("淺色"), Loc.T("深色"));
            theme.SelectedIndex = current.FloatTheme == "dark" ? 2 : current.FloatTheme == "light" ? 1 : 0;
            strip.Controls.Add(theme, 1, 0);
            strip.Controls.Add(Ui.Label(Loc.T("透明度"), Ui.Body, Ui.Ink), 0, 1);
            var value = Ui.Label(current.Transparency + "%", Ui.Bold, Ui.Ink); value.TextAlign = ContentAlignment.MiddleRight;
            strip.Controls.Add(value, 1, 1);
            transparency = new TrackBar { Name = "FloatTransparency", AccessibleName = Loc.T("懸浮窗透明度"), Maximum = 100,
                SmallChange = 1, LargeChange = 10, Value = current.Transparency, TickStyle = TickStyle.None,
                AutoSize = false, Dock = DockStyle.Fill, BackColor = Ui.Card, Margin = Padding.Empty };
            strip.Controls.Add(transparency, 0, 2); strip.SetColumnSpan(transparency, 2);
            strip.Controls.Add(Ui.Label(Loc.T("不透明"), Ui.Small, Ui.Muted), 0, 3);
            var clear = Ui.Label(Loc.T("完全透明"), Ui.Small, Ui.Muted); clear.TextAlign = ContentAlignment.MiddleRight; strip.Controls.Add(clear, 1, 3);
            var gestures = Ui.Label("", Ui.Small, Ui.Muted);
            strip.Controls.Add(gestures, 0, 4); strip.SetColumnSpan(gestures, 2);
            var legend = Ui.Label(Loc.T("圓弧表示剩餘比例，綠點表示有可用餘額，琥珀色表示偏低。虛線表示等候資料，空心點表示額度用盡。紅色菱形表示需要查看回報。"), Ui.Small, Ui.Muted);
            legend.TextAlign = ContentAlignment.TopLeft; strip.Controls.Add(legend, 0, 5); strip.SetColumnSpan(legend, 2);

            var clock = Ui.Table(2, 5); Ui.Col(clock, -50); Ui.Col(clock, -50);
            foreach (int h in new[] { 42, 32, 32, 32, -1 }) Ui.Row(clock, h);
            body.Controls.Add(clock);
            follow = new SettingsSwitch { Name = "ClockFollow", Text = Loc.T("跟隨總覽勾選的服務"), Checked = current.ClockServices == null, Dock = DockStyle.Fill, Font = Ui.Bold };
            clock.Controls.Add(follow, 0, 0); clock.SetColumnSpan(follow, 2);
            foreach (string id in current.Order)
            {
                var check = new CheckBox { Name = "Clock_" + id, Tag = id, Text = Services.Caption(id), Dock = DockStyle.Fill,
                    Enabled = !follow.Checked, Checked = follow.Checked ? dashboardServices.Contains(id) : current.ClockServices.Contains(id) };
                clock.Controls.Add(check, services.Count % 2, 1 + services.Count / 2); services.Add(check);
                check.CheckedChanged += (s,e) => Changed();
            }
            var help = Ui.Label(Loc.T("需要常駐時，可將服務圖示從工作列的隱藏區拖到時鐘旁。滑鼠移上可看額度，點一下可開啟總覽。"), Ui.Small, Ui.Muted);
            clock.Controls.Add(help, 0, 4); clock.SetColumnSpan(help, 2);
            var off = Ui.Label(Loc.T("選「時鐘旁」會在 Windows 工作列顯示服務圖示。選「工作列上方」會將整排圖示固定在螢幕右下角。"), Ui.Small, Ui.Muted);
            off.TextAlign = ContentAlignment.TopLeft; body.Controls.Add(off);

            Action layout = () =>
            {
                int index = position.SelectedIndex;
                strip.Visible = index == 1 || index == 3; clock.Visible = index == 2; off.Visible = index == 0;
                if (index != 0) lastPlacement = index == 2 ? DisplayOptions.ClockPlacement : index == 3 ? DisplayOptions.DockPlacement : null;
                gestures.Text = index == 3 ? Loc.T("固定在主螢幕工作列上方。滑鼠移上可看額度，點一下開啟總覽。") :
                    Loc.T("拖曳可移動，滑鼠移上可看額度，連按兩下開啟總覽。");
            };
            layout();
            position.SelectedIndexChanged += (s,e) => { layout(); Changed(); };
            follow.CheckedChanged += (s,e) => { SetServices(); Changed(); };
            character.SelectedIndexChanged += (s,e) => Changed();
            theme.SelectedIndexChanged += (s,e) => Changed();
            transparency.ValueChanged += (s,e) => { value.Text = transparency.Value + "%"; Changed(); };
        }

        private static ComboBox Choice(string name, string label, params string[] choices)
        {
            var box = new SettingsChoice { Name = name, AccessibleName = label, DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top };
            box.Items.AddRange(choices); return box;
        }

        private void Changed() { if (!syncing && PreviewChanged != null) PreviewChanged(); }

        private void SetServices()
        {
            syncing = true;
            try
            {
                foreach (var check in services)
                {
                    check.Enabled = !follow.Checked;
                    if (follow.Checked) check.Checked = dashboardServices.Contains((string)check.Tag);
                }
            }
            finally { syncing = false; }
        }

        internal void SetDashboardServices(IEnumerable<string> ids)
        {
            var next = new HashSet<string>(ids);
            if (dashboardServices.SetEquals(next)) return;
            dashboardServices = next;
            if (follow.Checked) { SetServices(); Changed(); }
        }

        internal void ReadInto(DisplayOptions options)
        {
            options.Floating = position.SelectedIndex != 0; options.FloatPlacement = lastPlacement;
            options.FloatTheme = theme.SelectedIndex == 2 ? "dark" : theme.SelectedIndex == 1 ? "light" : null;
            options.FloatCharacter = character.SelectedIndex > 0 ? (Scholar?)(character.SelectedIndex - 1) : null;
            options.FloatMode = actorMode; options.FloatTalk = actorTalk;
            options.FloatTransparency = transparency.Value;
            options.ClockServices = follow.Checked ? null : services.Where(c => c.Checked).Select(c => (string)c.Tag).ToList();
        }

        internal void FocusPosition() { position.Focus(); }
    }
}
