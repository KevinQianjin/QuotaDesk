using System;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class DisplayForm : Form
    {
        private readonly ListView list;
        private readonly CheckBox usd;
        private readonly SettingsShell shell;
        private readonly ImageList logos = new ImageList { ColorDepth = ColorDepth.Depth32Bit };
        private readonly Button up, down;
        private ListViewItem pressed;
        private Point dragStart;
        private bool dragging;
        public DisplayOptions Selection { get; private set; }
        internal event Action<DisplayOptions> FloatingPreviewChanged;

        public DisplayForm(DisplayOptions current) : this(current, false) { }

        public DisplayForm(DisplayOptions current, bool showFloating, IEnumerable<QuotaTarget> quotas = null, QuotaTarget quotaTarget = null)
        {
            Ui.ConfigureForm(this, "顯示設定", new Size(824, 514));
            StartPosition = FormStartPosition.CenterParent; MinimizeBox = MaximizeBox = false; ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            var outer = Ui.Table(1, 2); outer.Padding = new Padding(14, 12, 14, 10); Ui.Col(outer, -100); Ui.Row(outer, -1); Ui.Row(outer, 48);
            var tabs = new TabControl { Dock = DockStyle.Fill, Margin = Padding.Empty, AccessibleName = "顯示設定類別" };
            var layoutTab = new TabPage("卡片與排序") { BackColor = Ui.Card, Padding = Padding.Empty };
            var themeTab = new TabPage("外觀與提示") { BackColor = Ui.Card, Padding = Padding.Empty };
            var floatTab = new TabPage("懸浮窗") { BackColor = Ui.Card, Padding = Padding.Empty };
            var theatreTab = new TabPage("額度小劇場") { BackColor = Ui.Card, Padding = Padding.Empty };
            var theatre = new TheatreSettings(current, quotas, quotaTarget); theatreTab.Controls.Add(theatre);
            var toolsTab = new TabPage("額度工具")
            {
                BackColor = Ui.Card,
                Padding = Padding.Empty
            };
            var tools = new QuotaToolsSettings(current);
            toolsTab.Controls.Add(tools);
            tabs.TabPages.AddRange(new[] { layoutTab, themeTab, floatTab, theatreTab, toolsTab });
            shell = new SettingsShell(tabs);
            outer.Controls.Add(shell, 0, 0);
            var grid = Ui.Table(1, 4); Ui.Col(grid, -100);
            foreach (int h in new[] { 34, -1, 40, 33 }) Ui.Row(grid, h);
            layoutTab.Controls.Add(grid);
            grid.Controls.Add(Ui.Label("勾選要顯示的服務。拖曳卡片或按下方按鈕調整順序。", Ui.Small, Ui.Muted), 0, 0);
            list = new ListView { View = View.Details, FullRowSelect = true, CheckBoxes = true, MultiSelect = false,
                HideSelection = false, Dock = DockStyle.Fill, HeaderStyle = ColumnHeaderStyle.Nonclickable,
                AccessibleName = "卡片順序與顯示", BorderStyle = BorderStyle.None, Margin = Padding.Empty };
            int logoSize;
            using (var g = CreateGraphics()) logoSize = (int)Math.Round(23 * g.DpiX / 96f);
            logos.ImageSize = new Size(logoSize,logoSize);
            list.SmallImageList = logos;
            list.Columns.Add("顯示卡片"); list.Columns.Add("啟用後的更新頻率");
            foreach (string id in current.Order)
            {
                logos.Images.Add(id, QuotaRing.Mark(id == Services.Other ? Services.Antigravity : id));
                var item = new ListViewItem(Services.Caption(id)) { ImageKey = id, Name = id, Tag = id, Checked = !current.Hidden.Contains(id) };
                item.SubItems.Add(Services.Frequency(id)); list.Items.Add(item);
            }
            SettingsCardList.Style(list);
            list.SizeChanged += (s,e) =>
            {
                int available = Math.Max(20, list.ClientSize.Width - 4);
                list.Columns[0].Width = available * 46 / 100; list.Columns[1].Width = available - list.Columns[0].Width;
            };
            grid.Controls.Add(list, 0, 1);
            var moves = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0, 4, 0, 0) };
            up = Ui.Button("上移", false, (s,e) => MoveBy(-1));
            down = Ui.Button("下移", false, (s,e) => MoveBy(1));
            moves.Controls.Add(up); moves.Controls.Add(down); grid.Controls.Add(moves, 0, 2);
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
            usd = new SettingsSwitch { Name = "ShowUsd", Text = "顯示 DeepSeek 的美元餘額（USD）", Checked = current.ShowDeepSeekUsd,
                Dock = DockStyle.Fill, AutoSize = false, UseMnemonic = false, Margin = Padding.Empty };
            grid.Controls.Add(usd, 0, 3);
            var appearance = Ui.Table(3, 10); Ui.Col(appearance, -44); Ui.Col(appearance, -28); Ui.Col(appearance, -28);
            foreach (int weight in new[] { 34, 34, 54, 31, 32, 27, 24, 32, 32, 32 })
                appearance.RowStyles.Add(new RowStyle(SizeType.Percent, weight));
            themeTab.Controls.Add(appearance);
            appearance.Controls.Add(Ui.Label("色彩主題", Ui.Bold, Ui.Ink), 0, 0);
            var theme = new SettingsChoice { Name = "Theme", AccessibleName = "色彩主題", DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top };
            theme.Items.AddRange(new[] { "跟隨 Windows", "淺色", "深色" });
            theme.SelectedIndex = current.Theme == "dark" ? 2 : current.Theme == "light" ? 1 : 0;
            appearance.Controls.Add(theme, 1, 0); appearance.SetColumnSpan(theme, 2);
            appearance.Controls.Add(Ui.Label("介面字體", Ui.Bold, Ui.Ink), 0, 1);
            var fonts = new SettingsChoice { Name = "Typeface", AccessibleName = "介面字體", DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top };
            fonts.Items.AddRange(InterfaceTypeface.ForPicker(current.Typeface));
            fonts.SelectedItem = InterfaceTypeface.Find(current.Typeface);
            appearance.Controls.Add(fonts, 1, 1); appearance.SetColumnSpan(fonts, 2);
            var sample = new TypefacePreview((InterfaceTypeface)fonts.SelectedItem);
            fonts.SelectedIndexChanged += (s,e) => sample.Face = (InterfaceTypeface)fonts.SelectedItem;
            appearance.Controls.Add(sample, 0, 2); appearance.SetColumnSpan(sample, 3);
            var motion = new SettingsSwitch { Name = "Motion", Text = "額度變動動畫", Checked = current.MotionEnabled };
            appearance.Controls.Add(motion, 0, 3); appearance.SetColumnSpan(motion, 3);
            var thresholdTitle = Ui.Label("額度門檻", Ui.Title, Ui.Ink);
            appearance.Controls.Add(thresholdTitle, 0, 4); appearance.SetColumnSpan(thresholdTitle, 3);
            var hint = Ui.Label("填 0 可關閉該門檻。小劇場依可用餘額判斷金額。", Ui.Small, Ui.Muted);
            hint.AutoEllipsis = false; appearance.Controls.Add(hint, 0, 5); appearance.SetColumnSpan(hint, 3);
            appearance.Controls.Add(Ui.Label("偏低（含以下）", Ui.Small, Ui.Muted), 1, 6);
            appearance.Controls.Add(Ui.Label("充裕（含以上）", Ui.Small, Ui.Muted), 2, 6);
            var percent = Threshold(appearance, 7, "剩餘百分比（%）", 0, 100, current.PercentThreshold, current.HighPercentThreshold);
            var cny = Threshold(appearance, 8, "人民幣可用餘額（CNY）", 2, DisplayOptions.MaxMoneyThreshold, current.LowCny, current.HighCny);
            var dollars = Threshold(appearance, 9, "美元可用餘額（USD）", 2, DisplayOptions.MaxMoneyThreshold, current.LowUsd, current.HighUsd);

            var placement = new FloatingSettings(current);
            floatTab.Controls.Add(placement);
            Func<DisplayOptions> read = () =>
            {
                var next = current.Copy();
                var items = list.Items.Cast<ListViewItem>().ToList();
                next.Order = items.Select(i => (string)i.Tag).ToList();
                next.Hidden = items.Where(i => !i.Checked).Select(i => (string)i.Tag).ToList();
                next.ShowDeepSeekUsd = usd.Checked;
                next.LowPercent = (int)percent.Item1.Value; next.LowCny = cny.Item1.Value; next.LowUsd = dollars.Item1.Value;
                next.HighPercent = (int)percent.Item2.Value; next.HighCny = cny.Item2.Value; next.HighUsd = dollars.Item2.Value;
                next.Theme = theme.SelectedIndex == 2 ? "dark" : theme.SelectedIndex == 1 ? "light" : null;
                next.Motion = motion.Checked;
                next.Typeface = ((InterfaceTypeface)fonts.SelectedItem).Key;
                placement.ReadInto(next);
                theatre.ReadInto(next);
                tools.ReadInto(next);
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
                foreach (var pair in new[] { percent, cny, dollars })
                {
                    if (pair.Item2.Value == 0 || pair.Item2.Value > pair.Item1.Value) continue;
                    tabs.SelectedTab = themeTab; pair.Item2.Focus();
                    MessageBox.Show(this, pair.Item2.AccessibleName + "須高於偏低門檻，填 0 可關閉。", "額度門檻");
                    return;
                }
                Selection = read();
                DialogResult = DialogResult.OK;
            });
            var cancel = Ui.Button("取消", false, null); cancel.DialogResult = DialogResult.Cancel;
            foreach (var b in new[] { save, cancel, up, down }) ((SoftButton)b).Pill = true;
            foreach (var b in new[] { save, cancel }) { b.AutoSize = false; b.Size = new Size(84, 35); }
            buttons.Controls.Add(save); buttons.Controls.Add(cancel); outer.Controls.Add(buttons, 0, 1);
            Controls.Add(outer); AcceptButton = save; CancelButton = cancel;
            if (quotaTarget != null) tabs.SelectedTab = theatreTab;
            else if (showFloating) tabs.SelectedTab = floatTab;
            Shown += (s,e) => { list.Items[0].Selected = true; list.Items[0].Focused = true; if (showFloating) placement.FocusPosition(); else if (quotaTarget != null) theatre.SelectNextControl(null, true, true, true, false); else list.Focus(); UpdateButtons(); };
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (shell != null && (keyData == (Keys.Control | Keys.Tab) || keyData == (Keys.Control | Keys.Shift | Keys.Tab)))
            {
                shell.Step((keyData & Keys.Shift) != 0 ? -1 : 1); return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) logos.Dispose();
        }

        private static Tuple<NumericUpDown,NumericUpDown> Threshold(TableLayoutPanel grid, int row, string label,
            int digits, decimal max, decimal low, decimal high)
        {
            grid.Controls.Add(Ui.Label(label, Ui.Body, Ui.Ink), 0, row);
            var lower = new NumericUpDown { AccessibleName = label + "偏低", DecimalPlaces = digits, Maximum = max,
                Value = low, TextAlign = HorizontalAlignment.Left, Dock = DockStyle.Top };
            var upper = new NumericUpDown { AccessibleName = label + "充裕", DecimalPlaces = digits, Maximum = max,
                Value = high, TextAlign = HorizontalAlignment.Left, Dock = DockStyle.Top };
            grid.Controls.Add(new SettingsNumberField(lower), 1, row); grid.Controls.Add(new SettingsNumberField(upper), 2, row); return Tuple.Create(lower,upper);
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
