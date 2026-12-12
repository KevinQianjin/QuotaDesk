using System;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class DisplayForm : Form
    {
        private static readonly Size DesignSize = new Size(852, 556);
        internal SettingsLayout LayoutMetrics { get; private set; }
        private float deviceScale;
        private bool fitting;
        private readonly ListView list;
        private readonly CheckBox usd;
        private readonly SettingsShell shell;
        private ImageList logos;
        private HashSet<string> initialChecked;
        private readonly Button up, down;
        private ListViewItem pressed;
        private Point dragStart;
        private bool dragging;
        public DisplayOptions Selection { get; private set; }
        internal event Action<DisplayOptions> FloatingPreviewChanged;

        internal bool OpenWorkbenchAfterApply {get;private set;}
        public DisplayForm(DisplayOptions current) : this(current, false) { }

        public DisplayForm(DisplayOptions current, bool showFloating, IEnumerable<QuotaTarget> quotas = null, QuotaTarget quotaTarget = null, Action workbench = null, int startingPage = 0)
        {
            Ui.ConfigureForm(this, Loc.T("顯示設定"), DesignSize, manualScale: true);
            StartPosition = FormStartPosition.CenterParent; MinimizeBox = false; MaximizeBox = true; ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.Sizable;
            var outer = Ui.Table(1, 2); outer.Padding = new Padding(14, 12, 14, 10); Ui.Col(outer, -100); Ui.Row(outer, -1); Ui.Row(outer, 48);
            var tabs = new TabControl { Dock = DockStyle.Fill, Margin = Padding.Empty, AccessibleName = Loc.T("顯示設定類別") };
            var layoutTab = new TabPage(Loc.T("卡片與排序")) { BackColor = Ui.Card, Padding = Padding.Empty };
            var themeTab = new TabPage(Loc.T("外觀與提示")) { BackColor = Ui.Card, Padding = Padding.Empty };
            var floatTab = new TabPage(Loc.T("懸浮窗")) { BackColor = Ui.Card, Padding = Padding.Empty };
            var theatreTab = new TabPage(Loc.T("額度小劇場")) { BackColor = Ui.Card, Padding = Padding.Empty };
            var theatre = new TheatreSettings(current, quotas, quotaTarget); theatreTab.Controls.Add(theatre);
            var toolsTab = new TabPage(Loc.T("額度工具"))
            {
                BackColor = Ui.Card,
                Padding = Padding.Empty
            };
            var tools = new QuotaToolsSettings(current, workbench==null?null:(Action)(()=>{OpenWorkbenchAfterApply=true;var apply=AcceptButton as Button;if(apply!=null)apply.PerformClick();}));
            toolsTab.Controls.Add(tools);
            tabs.TabPages.AddRange(new[] { layoutTab, themeTab, floatTab, theatreTab, toolsTab });
            shell = new SettingsShell(tabs);
            outer.Controls.Add(shell, 0, 0);
            var grid = Ui.Table(1, 4); Ui.Col(grid, -100);
            foreach (int h in new[] { 34, -1, 40, 33 }) Ui.Row(grid, h);
            layoutTab.Controls.Add(grid);
            grid.Controls.Add(Ui.Label(Loc.T("勾選要顯示的服務。拖曳卡片或按下方按鈕調整順序。"), Ui.Small, Ui.Muted), 0, 0);
            list = new ListView { View = View.Details, FullRowSelect = true, CheckBoxes = true, MultiSelect = false,
                HideSelection = false, Dock = DockStyle.Fill, HeaderStyle = ColumnHeaderStyle.Nonclickable,
                AccessibleName = Loc.T("卡片順序與顯示"), BorderStyle = BorderStyle.None, Margin = Padding.Empty };
            initialChecked = new HashSet<string>(current.Order.Except(current.Hidden));
            SetLogoSize(23);
            list.Columns.Add(Loc.T("顯示卡片")); list.Columns.Add(Loc.T("啟用後的更新頻率"));
            foreach (string id in current.Order)
            {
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
            up = Ui.Button(Loc.T("上移"), false, (s,e) => MoveBy(-1));
            down = Ui.Button(Loc.T("下移"), false, (s,e) => MoveBy(1));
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
            usd = new SettingsSwitch { Name = "ShowUsd", Text = Loc.T("顯示 DeepSeek 的美元餘額（USD）"), Checked = current.ShowDeepSeekUsd,
                Dock = DockStyle.Fill, AutoSize = false, UseMnemonic = false, Margin = Padding.Empty };
            grid.Controls.Add(usd, 0, 3);
            var look = Ui.Table(3, 4);
            var limits = Ui.Table(3, 6);
            foreach (var group in new[] { look, limits })
            {
                Ui.Col(group, -44); Ui.Col(group, -28); Ui.Col(group, -28);
                for (int i = 0; i < group.RowCount; i++) Ui.Row(group, -1);
            }
            var appearance = new AppearanceSections(look, limits);
            themeTab.Controls.Add(appearance);
            look.Controls.Add(Ui.Label(Loc.T("色彩主題"), Ui.Bold, Ui.Ink), 0, 0);
            var theme = new SettingsChoice { Name = "Theme", AccessibleName = Loc.T("色彩主題"), DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top };
            theme.Items.AddRange(new[] { Loc.T("跟隨 Windows"), Loc.T("淺色"), Loc.T("深色") });
            theme.SelectedIndex = current.Theme == "dark" ? 2 : current.Theme == "light" ? 1 : 0;
            look.Controls.Add(theme, 1, 0); look.SetColumnSpan(theme, 2);
            look.Controls.Add(Ui.Label(Loc.T("介面字體"), Ui.Bold, Ui.Ink), 0, 1);
            var fonts = new SettingsChoice { Name = "Typeface", AccessibleName = Loc.T("介面字體"), DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top };
            fonts.Items.AddRange(InterfaceTypeface.ForPicker(current.Typeface));
            fonts.SelectedItem = InterfaceTypeface.Find(current.Typeface);
            look.Controls.Add(fonts, 1, 1); look.SetColumnSpan(fonts, 2);
            var sample = new TypefacePreview((InterfaceTypeface)fonts.SelectedItem);
            fonts.SelectedIndexChanged += (s,e) => { sample.Face = (InterfaceTypeface)fonts.SelectedItem; appearance.PerformLayout(); };
            look.Controls.Add(sample, 0, 2); look.SetColumnSpan(sample, 3);
            var motion = new SettingsSwitch { Name = "Motion", Text = Loc.T("額度變動動畫"), Checked = current.MotionEnabled };
            motion.CheckedChanged += (s,e) => sample.Audition(motion.Checked);
            look.Controls.Add(motion,0,3);
            var glass=new SettingsSwitch{Name="GlassAppearance",Text=Loc.T("霧面玻璃外觀"),Checked=current.GlassEnabled,Dock=DockStyle.Fill,Margin=Padding.Empty};
            look.Controls.Add(glass,1,3);look.SetColumnSpan(glass,2);
            var thresholdTitle = Ui.Label(Loc.T("額度門檻"), Ui.Title, Ui.Ink);
            limits.Controls.Add(thresholdTitle, 0, 0); limits.SetColumnSpan(thresholdTitle, 3);
            var hint = Ui.Label(Loc.T("填 0 可關閉該門檻。小劇場依可用餘額判斷金額。"), Ui.Small, Ui.Muted);
            hint.AutoEllipsis = false; limits.Controls.Add(hint, 0, 1); limits.SetColumnSpan(hint, 3);
            limits.Controls.Add(Ui.Label(Loc.T("偏低（含以下）"), Ui.Small, Ui.Muted), 1, 2);
            limits.Controls.Add(Ui.Label(Loc.T("充裕（含以上）"), Ui.Small, Ui.Muted), 2, 2);
            var percent = Threshold(limits, 3, Loc.T("剩餘百分比（%）"), 0, 100, current.PercentThreshold, current.HighPercentThreshold);
            var cny = Threshold(limits, 4, Loc.T("人民幣可用餘額（CNY）"), 2, DisplayOptions.MaxMoneyThreshold, current.LowCny, current.HighCny);
            var dollars = Threshold(limits, 5, Loc.T("美元可用餘額（USD）"), 2, DisplayOptions.MaxMoneyThreshold, current.LowUsd, current.HighUsd);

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
                next.Motion = motion.Checked;next.Glass=glass.Checked;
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
            var save = Ui.Button(Loc.T("套用"), true, (s,e) =>
            {
                foreach (var pair in new[] { percent, cny, dollars })
                {
                    if (pair.Item2.Value == 0 || pair.Item2.Value > pair.Item1.Value) continue;
                    tabs.SelectedTab = themeTab; appearance.SelectSection(true); pair.Item2.Focus();
                    MessageBox.Show(this, pair.Item2.AccessibleName + Loc.T("須高於偏低門檻，填 0 可關閉。"), Loc.T("額度門檻"));
                    return;
                }
                Selection = read();
                DialogResult = DialogResult.OK;
            });
            var cancel = Ui.Button(Loc.T("取消"), false, null); cancel.DialogResult = DialogResult.Cancel;
            foreach (var b in new[] { save, cancel, up, down }) ((SoftButton)b).Pill = true;
            foreach (var b in new[] { save, cancel }) { b.AutoSize = false; b.Size = new Size(84, 35); }
            buttons.Controls.Add(save); buttons.Controls.Add(cancel); outer.Controls.Add(buttons, 0, 1);
            Controls.Add(outer); AcceptButton = save; CancelButton = cancel;
            LayoutMetrics = new SettingsLayout(this);
            if (quotaTarget != null) tabs.SelectedTab = theatreTab;
            else if (showFloating) tabs.SelectedTab = floatTab;
            else if (startingPage > 0 && startingPage < tabs.TabCount) tabs.SelectedIndex = startingPage;
            Shown += (s,e) => { list.Items[0].Selected = true; list.Items[0].Focused = true; if (showFloating) placement.FocusPosition(); else if (quotaTarget != null) theatre.SelectNextControl(null, true, true, true, false); else if (startingPage == 0) list.Focus(); UpdateButtons(); };
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            var owner = Owner != null && Owner.Visible ? Owner : null;
            Rectangle work = Screen.FromControl(owner ?? (Control)this).WorkingArea;
            float dpi;
            using (var g = CreateGraphics()) dpi = g.DpiX / 96f;
            FitToWorkArea(work, dpi, owner == null ? work : owner.Bounds);
        }

        internal void FitToWorkArea(Rectangle work, float dpi, Rectangle center)
        {
            deviceScale = dpi;
            Size border = Size - ClientSize;
            MinimumSize = new Size(Math.Min(work.Width, 570 + border.Width), Math.Min(work.Height, 370 + border.Height));
            ClientSize = new Size(Math.Max(1, Math.Min(work.Width - border.Width, (int)Math.Round(DesignSize.Width * dpi))),
                Math.Max(1, Math.Min(work.Height - border.Height, (int)Math.Round(DesignSize.Height * dpi))));
            var point = new Point(center.Left + (center.Width - Width) / 2, center.Top + (center.Height - Height) / 2);
            Location = FloatingForm.FitToScreen(point, Size, work);
            FitContents();
        }

        protected override void OnClientSizeChanged(EventArgs e)
        {
            base.OnClientSizeChanged(e);
            FitContents();
        }

        private void FitContents()
        {
            if (fitting || LayoutMetrics == null || deviceScale <= 0 || ClientSize.IsEmpty || WindowState == FormWindowState.Minimized) return;
            fitting = true;
            SuspendLayout();
            try
            {
                var checkedCards = initialChecked ?? new HashSet<string>(list.Items.Cast<ListViewItem>()
                    .Where(item => item.Checked).Select(item => item.Name));
                if (LayoutMetrics.Fit(ClientSize, deviceScale))
                {
                    int side = Math.Max(1, (int)Math.Round(23 * LayoutMetrics.Scale));
                    SetLogoSize(side);
                    // Windows may rebuild the native state image list during a font or icon resize.
                    foreach (ListViewItem item in list.Items)
                    {
                        bool selected = checkedCards.Contains(item.Name);
                        if (item.Checked != selected) item.Checked = selected;
                    }
                    initialChecked = null;
                }
            }
            finally
            {
                ResumeLayout(true);
                shell.PerformLayout();
                fitting = false;
            }
        }

        private void SetLogoSize(int side)
        {
            if (logos != null && logos.ImageSize.Width == side) return;
            // Build the replacement before assigning it to the live Windows list.
            var next = new ImageList { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new Size(side, side) };
            foreach (string id in Services.DefaultOrder)
                next.Images.Add(id, QuotaRing.Mark(id == Services.Other ? Services.Antigravity : id));
            var previous = logos;
            logos = next;
            list.SmallImageList = next;
            if (previous != null) previous.Dispose();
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
            if (disposing)
            {
                if (logos != null) logos.Dispose();
                if (LayoutMetrics != null) LayoutMetrics.Dispose();
            }
        }

        private static Tuple<NumericUpDown,NumericUpDown> Threshold(TableLayoutPanel grid, int row, string label,
            int digits, decimal max, decimal low, decimal high)
        {
            grid.Controls.Add(Ui.Label(label, Ui.Body, Ui.Ink), 0, row);
            var lower = new NumericUpDown { AccessibleName = label + Loc.T("偏低"), DecimalPlaces = digits, Maximum = max,
                Value = low, TextAlign = HorizontalAlignment.Left, Dock = DockStyle.Top };
            var upper = new NumericUpDown { AccessibleName = label + Loc.T("充裕"), DecimalPlaces = digits, Maximum = max,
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
