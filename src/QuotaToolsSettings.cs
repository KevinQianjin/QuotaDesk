using System;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class QuotaToolsSettings : Panel
    {
        private readonly CheckBox ask, diagnostics, replay, focus, duet;
        private readonly ComboBox first, second;
        internal QuotaToolsSettings(DisplayOptions options, Action workbench=null)
        {
            Dock = DockStyle.Fill;
            var grid = Ui.Table(2, 7);
            Ui.Col(grid, -34);
            Ui.Col(grid, -66);
            foreach (var height in new[] { 38, 38, 38, 38, 38, 40, -1 })
                Ui.Row(grid, height);
            ask = Switch(grid, 0, "Ask", Loc.T("問人物"), options.CanAsk, Loc.T("在額度圈按右鍵，詢問變化、來源與重設時間。"));
            diagnostics = Switch(grid, 1, "Diagnostics", Loc.T("同步診斷"), options.CanDiagnose, Loc.T("點卡片更新時間，查看最近檢查與資料回報。"));
            replay = Switch(grid, 2, "Replay", Loc.T("額度回放"), options.CanReplay, Loc.T("在本機記錄最近七天。點額度數字即可回看。"));
            focus = Switch(grid, 3, "FocusMode", Loc.T("開工模式"), options.FocusMode, Loc.T("在卡片選單選擇工作時長和要放進浮窗的額度。"));
            duet = Switch(grid, 4, "Duets", Loc.T("雙人劇場"), options.Duets, Loc.T("收到新週期的可用額度後，讓兩位人物合演。"));
            var partner = Ui.Label(Loc.T("合演搭檔"), Ui.Body, Ui.Ink);
            grid.Controls.Add(partner, 0, 5);
            var actors = Ui.Table(2, 1);
            Ui.Col(actors, -50);
            Ui.Col(actors, -50);
            Ui.Row(actors, -1);
            grid.Controls.Add(actors, 1, 5);
            first = Actor(actors, 0, Loc.T("第一位搭檔"), options.FirstActor);
            second = Actor(actors, 1, Loc.T("第二位搭檔"), options.SecondActor);
            first.SelectedIndexChanged += (s, e) => Separate(first, second);
            second.SelectedIndexChanged += (s, e) => Separate(second, first);
            Action update = () => { actors.Enabled = actors.Visible = partner.Visible = duet.Checked; };
            duet.CheckedChanged += (s, e) => update();
            update();
            if(workbench!=null)
            {
                var open=Ui.Button(Loc.T("套用並開啟工作台…"),false,(s,e)=>{ var form=FindForm(); if(form!=null) form.BeginInvoke(workbench); });
                open.Dock=DockStyle.Top; grid.Controls.Add(open,1,6);
            }
            Controls.Add(grid);
        }

        private static void Separate(ComboBox chosen, ComboBox other)
        {
            if (chosen.SelectedIndex == other.SelectedIndex)
                other.SelectedIndex = (chosen.SelectedIndex + 1) % ScholarArt.Names.Length;
        }

        private static ComboBox Actor(TableLayoutPanel grid, int col, string label, Scholar selected)
        {
            var box = new SettingsChoice
            {
                AccessibleName = label,
                Name = col == 0 ? "DuetFirst" : "DuetSecond",
                Dock = DockStyle.Top,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            box.Items.AddRange(ScholarArt.Names);
            box.SelectedIndex = (int)selected;
            grid.Controls.Add(box, col, 0);
            return box;
        }

        private static CheckBox Switch(TableLayoutPanel grid, int row, string name, string label, bool value, string detail)
        {
            var check = new SettingsSwitch
            {
                Name = name,
                Text = label,
                Checked = value,
                Dock = DockStyle.Fill,
                Font = Ui.Bold
            };
            grid.Controls.Add(check, 0, row);
            var description = Ui.Label(detail, Ui.Small, Ui.Muted);
            description.Cursor = Cursors.Hand;
            description.Margin = Padding.Empty;
            description.Click += (s, e) => { check.Focus(); check.Checked = !check.Checked; };
            description.MouseEnter += (s, e) => { check.SetHover(true); description.BackColor = Ui.Pale; };
            description.MouseLeave += (s, e) => { check.SetHover(false); description.BackColor = Ui.Card; };
            grid.Controls.Add(description, 1, row);
            return check;
        }

        internal void ReadInto(DisplayOptions options)
        {
            options.Ask = ask.Checked;
            options.Diagnostics = diagnostics.Checked;
            options.Replay = replay.Checked;
            options.FocusMode = focus.Checked;
            options.Duets = duet.Checked;
            options.DuetFirst = (Scholar)first.SelectedIndex;
            options.DuetSecond = (Scholar)second.SelectedIndex;
        }
    }
}
