using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class DisplayForm : Form
    {
        private readonly ListView list;
        private readonly CheckBox usd;
        private readonly Button up, down;
        private ListViewItem pressed;
        private Point dragStart;
        private bool dragging;
        public DisplayOptions Selection { get; private set; }
        internal event Action<DisplayOptions> FloatingPreviewChanged;

        public DisplayForm(DisplayOptions current) : this(current, false) { }

        public DisplayForm(DisplayOptions current, bool showFloating)
        {
            Ui.ConfigureForm(this, "顯示設定", new Size(606, 430));
            StartPosition = FormStartPosition.CenterParent; MinimizeBox = MaximizeBox = false; ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            var outer = Ui.Table(1, 2); outer.Padding = new Padding(14); Ui.Col(outer, -100); Ui.Row(outer, -1); Ui.Row(outer, 45);
            var tabs = new TabControl { Dock = DockStyle.Fill, Margin = Padding.Empty, AccessibleName = "顯示設定類別" };
            var layoutTab = new TabPage("卡片與排序") { BackColor = Ui.Card, Padding = new Padding(12, 7, 12, 7) };
            var themeTab = new TabPage("外觀與提示") { BackColor = Ui.Card, Padding = new Padding(16, 7, 16, 7) };
            var floatTab = new TabPage("懸浮窗") { BackColor = Ui.Card, Padding = new Padding(16, 9, 16, 7) };
            tabs.TabPages.Add(layoutTab); tabs.TabPages.Add(themeTab); tabs.TabPages.Add(floatTab); outer.Controls.Add(tabs, 0, 0);
            var grid = Ui.Table(1, 5); Ui.Col(grid, -100);
            foreach (int h in new[] { 32, 29, -1, 39, 29 }) Ui.Row(grid, h);
            layoutTab.Controls.Add(grid);
            grid.Controls.Add(Ui.Label("卡片與更新頻率", Ui.Heading, Ui.Ink), 0, 0);
            grid.Controls.Add(Ui.Label("勾選要顯示的卡片。拖曳卡片名稱或選取後按「上移」「下移」調整順序。", Ui.Small, Ui.Muted), 0, 1);
            list = new ListView { View = View.Details, FullRowSelect = true, CheckBoxes = true, MultiSelect = false,
                HideSelection = false, Dock = DockStyle.Fill, HeaderStyle = ColumnHeaderStyle.Nonclickable,
                AccessibleName = "卡片順序與顯示", BorderStyle = BorderStyle.FixedSingle, Margin = Padding.Empty };
            list.Columns.Add("顯示卡片"); list.Columns.Add("啟用後的更新頻率");
            foreach (string id in current.Order)
            {
                var item = new ListViewItem(Services.Caption(id)) { Name = id, Tag = id, Checked = !current.Hidden.Contains(id) };
                item.SubItems.Add(Services.Frequency(id)); list.Items.Add(item);
            }
            list.SizeChanged += (s,e) =>
            {
                int available = Math.Max(20, list.ClientSize.Width - 4);
                list.Columns[0].Width = available * 46 / 100; list.Columns[1].Width = available - list.Columns[0].Width;
            };
            grid.Controls.Add(list, 0, 2);
            var moves = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0, 4, 0, 0) };
            up = Ui.Button("上移", false, (s,e) => MoveBy(-1));
            down = Ui.Button("下移", false, (s,e) => MoveBy(1));
            moves.Controls.Add(up); moves.Controls.Add(down); grid.Controls.Add(moves, 0, 3);
            list.SelectedIndexChanged += (s,e) => UpdateButtons();
            list.MouseDown += (s,e) =>
            {
                var hit = list.HitTest(e.Location); dragStart = e.Location;
                pressed = e.Button == MouseButtons.Left && (hit.Location & ListViewHitTestLocations.StateImage) == 0 ? hit.Item : null;
            };
            list.ItemDrag += (s,e) => { if (e.Button == MouseButtons.Left && pressed == e.Item) StartDrag(); };
            list.MouseMove += (s,e) =>
            {
                if (pressed == null || e.Button != MouseButtons.Left) return;
                if (!dragging && Math.Abs(e.Y - dragStart.Y) >= Math.Max(3, SystemInformation.DragSize.Height / 2)) StartDrag();
                var target = list.GetItemAt(e.X, e.Y);
                if (dragging && target != null) target.Selected = true;
            };
            list.MouseUp += (s,e) =>
            {
                var item = pressed; bool drop = dragging && list.ClientRectangle.Contains(e.Location);
                EndDrag();
                if (!drop || item == null) return;
                var target = list.GetItemAt(e.X, e.Y);
                MoveItem(item, target != null ? target.Index : e.Y < list.Items[0].Bounds.Top ? 0 : list.Items.Count - 1);
            };
            list.KeyDown += (s,e) => { if (e.KeyCode == Keys.Escape && dragging) { EndDrag(); e.SuppressKeyPress = true; } };
            usd = new CheckBox { Name = "ShowUsd", Text = "顯示 DeepSeek 的美元餘額（USD）", Checked = current.ShowDeepSeekUsd,
                Dock = DockStyle.Fill, AutoSize = false, UseMnemonic = false, Margin = Padding.Empty };
            grid.Controls.Add(usd, 0, 4);
            var appearance = Ui.Table(2, 9); Ui.Col(appearance, -57); Ui.Col(appearance, -43);
            foreach (int h in new[] { 34, 34, 35, 38, 29, 34, 34, 34, -1 }) Ui.Row(appearance, h);
            themeTab.Controls.Add(appearance);
            var heading = Ui.Label("外觀", Ui.Heading, Ui.Ink);
            appearance.Controls.Add(heading, 0, 0); appearance.SetColumnSpan(heading, 2);
            appearance.Controls.Add(Ui.Label("色彩主題", Ui.Body, Ui.Ink), 0, 1);
            var theme = new ComboBox { Name = "Theme", AccessibleName = "色彩主題", DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top };
            theme.Items.AddRange(new[] { "跟隨 Windows", "淺色", "深色" });
            theme.SelectedIndex = current.Theme == "dark" ? 2 : current.Theme == "light" ? 1 : 0;
            appearance.Controls.Add(theme, 1, 1);
            var motion = new CheckBox { Name = "Motion", Text = "額度變動動畫", Checked = current.MotionEnabled, Dock = DockStyle.Fill };
            appearance.Controls.Add(motion, 0, 2);
            var lowTitle = Ui.Label("低額度提示", Ui.Heading, Ui.Ink);
            appearance.Controls.Add(lowTitle, 0, 3); appearance.SetColumnSpan(lowTitle, 2);
            var hint = Ui.Label("剩餘額度達到或低於門檻時，卡片會標示「偏低」。填 0 可關閉該項提示。", Ui.Small, Ui.Muted);
            appearance.Controls.Add(hint, 0, 4); appearance.SetColumnSpan(hint, 2);
            var percent = Threshold(appearance, 5, "剩餘百分比（%）", 0, 100, current.PercentThreshold);
            var cny = Threshold(appearance, 6, "人民幣可用餘額（CNY）", 2, DisplayOptions.MaxMoneyThreshold, current.LowCny);
            var dollars = Threshold(appearance, 7, "美元可用餘額（USD）", 2, DisplayOptions.MaxMoneyThreshold, current.LowUsd);

            var placement = new FloatingSettings(current);
            floatTab.Controls.Add(placement);
            Func<DisplayOptions> read = () =>
            {
                var next = current.Copy();
                var items = list.Items.Cast<ListViewItem>().ToList();
                next.Order = items.Select(i => (string)i.Tag).ToList();
                next.Hidden = items.Where(i => !i.Checked).Select(i => (string)i.Tag).ToList();
                next.ShowDeepSeekUsd = usd.Checked;
                next.LowPercent = (int)percent.Value; next.LowCny = cny.Value; next.LowUsd = dollars.Value;
                next.Theme = theme.SelectedIndex == 2 ? "dark" : theme.SelectedIndex == 1 ? "light" : null;
                next.Motion = motion.Checked; placement.ReadInto(next);
                return next;
            };
            placement.PreviewChanged += () => { if (FloatingPreviewChanged != null) FloatingPreviewChanged(read()); };
            tabs.SelectedIndexChanged += (s,e) =>
            {
                if (tabs.SelectedTab == floatTab)
                    placement.SetDashboardServices(list.CheckedItems.Cast<ListViewItem>().Select(i => (string)i.Tag));
            };
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Margin = new Padding(0, 8, 0, 0) };
            var save = Ui.Button("套用", true, (s,e) =>
            {
                Selection = read();
                DialogResult = DialogResult.OK;
            });
            var cancel = Ui.Button("取消", false, null); cancel.DialogResult = DialogResult.Cancel;
            buttons.Controls.Add(save); buttons.Controls.Add(cancel); outer.Controls.Add(buttons, 0, 1);
            Controls.Add(outer); AcceptButton = save; CancelButton = cancel;
            if (showFloating) tabs.SelectedTab = floatTab;
            Shown += (s,e) => { list.Items[0].Selected = true; list.Items[0].Focused = true; if (showFloating) placement.FocusPosition(); else list.Focus(); UpdateButtons(); };
        }

        private static NumericUpDown Threshold(TableLayoutPanel grid, int row, string label, int digits, decimal max, decimal value)
        {
            grid.Controls.Add(Ui.Label(label, Ui.Body, Ui.Ink), 0, row);
            var number = new NumericUpDown { AccessibleName = label, DecimalPlaces = digits, Maximum = max,
                Value = value, TextAlign = HorizontalAlignment.Right, Dock = DockStyle.Top };
            grid.Controls.Add(number, 1, row); return number;
        }

        private void UpdateButtons()
        {
            int i = list.SelectedIndices.Count == 0 ? -1 : list.SelectedIndices[0];
            up.Enabled = i > 0; down.Enabled = i >= 0 && i < list.Items.Count - 1;
        }
        private void StartDrag() { dragging = true; list.Capture = true; list.Cursor = Cursors.SizeNS; }
        private void EndDrag()
        {
            pressed = null;
            if (!dragging) return;
            dragging = false; list.Capture = false; list.Cursor = Cursors.Default;
        }
        private void MoveBy(int step)
        {
            if (list.SelectedItems.Count == 1) MoveItem(list.SelectedItems[0], list.SelectedIndices[0] + step);
        }
        private void MoveItem(ListViewItem item, int index)
        {
            if (index < 0 || index >= list.Items.Count || index == item.Index) return;
            bool check = item.Checked; list.BeginUpdate();
            try
            {
                item.Remove(); list.Items.Insert(index, item); item.Checked = check; item.Selected = true; item.Focused = true;
            }
            finally { list.EndUpdate(); }
            list.Focus(); UpdateButtons();
        }
    }
}
