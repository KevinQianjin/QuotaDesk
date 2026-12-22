using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class QuotaInput : TableLayoutPanel
    {
        private readonly TextBox name, amount;
        private readonly ComboBox unit, family;
        private readonly DateTimePicker reset;
        internal static void Columns(TableLayoutPanel grid, bool groups)
        {
            if (groups) Ui.Col(grid, 98);
            Ui.Col(grid, -50); Ui.Col(grid, -23); Ui.Col(grid, 85); Ui.Col(grid, 201); Ui.Col(grid, 57);
        }

        public QuotaInput(QuotaRow row, Action<QuotaInput> remove, bool groups)
        {
            ColumnCount = groups ? 6 : 5; RowCount = 1; Height = 40; Margin = Padding.Empty; Columns(this, groups);
            Dock = DockStyle.Top;
            name = new TextBox { Dock = DockStyle.Fill, MaxLength = 80, AccessibleName = Loc.T("名稱"), Text = row.Name };
            amount = new TextBox { Dock = DockStyle.Fill, MaxLength = 30, AccessibleName = Loc.T("剩餘額度"),
                Text = row.Amount.HasValue ? row.Amount.Value.ToString(CultureInfo.InvariantCulture) : "" };
            unit = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = Loc.T("單位") };
            unit.Items.AddRange(QuotaRow.Units); unit.SelectedItem = row.Unit ?? "%";
            reset = new DateTimePicker { Dock = DockStyle.Fill, Format = DateTimePickerFormat.Custom,
                CustomFormat = "yyyy/MM/dd HH:mm", ShowCheckBox = true, AccessibleName = Loc.T("本機重設時間") };
            reset.Value = row.ResetUtc.HasValue ? row.ResetUtc.Value.ToLocalTime() : DateTime.Now;
            reset.Checked = row.ResetUtc.HasValue;
            var delete = Ui.Button(Loc.T("移除"), false, (s, e) => remove(this));
            delete.Font = Ui.Small; delete.Padding = Padding.Empty; delete.Dock = DockStyle.Top;
            delete.Margin = new Padding(3); delete.AccessibleName = Loc.T("移除這一列");
            int col = 0;
            if (groups)
            {
                family = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = Loc.T("模型系列") };
                family.Items.AddRange(new[] { "Gemini", Loc.T("其他模型") });
                family.SelectedIndex = row.IsGemini() || (row.Family == null && string.IsNullOrWhiteSpace(row.Name)) ? 0 : 1;
                Controls.Add(family, col++, 0);
            }
            Controls.Add(name, col++, 0); Controls.Add(amount, col++, 0); Controls.Add(unit, col++, 0);
            Controls.Add(reset, col++, 0); Controls.Add(delete, col, 0);
            Ui.StyleInputs(this);
        }

        public QuotaRow Read()
        {
            var row = QuotaRow.FromInput(name.Text, amount.Text, (string)unit.SelectedItem,
                reset.Checked ? (DateTime?)LocalTime.ToUtc(reset.Value) : null);
            if (row != null && family != null) row.Family = family.SelectedIndex == 0 ? "gemini" : "other";
            return row;
        }
    }

    internal sealed class ManualEditor : Form
    {
        private readonly Panel rows = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Ui.Card };
        private readonly TableLayoutPanel list = Ui.Table(1, 0);
        private readonly string service;
        private readonly bool hadRows;
        private readonly Label error = Ui.Label("", Ui.Small, Ui.Error);
        public ManualSnapshot Result { get; private set; }

        public ManualEditor(string service, ManualSnapshot previous, bool other = false)
        {
            this.service = service; hadRows = previous != null && previous.Rows.Count > 0;
            bool groups = service == Services.Antigravity;
            Ui.ConfigureForm(this, Loc.T("記錄 ") + service + Loc.T(" 額度"), new Size(groups ? 890 : 800, 430));
            StartPosition = FormStartPosition.CenterParent; MinimizeBox = false;
            MinimumSize = new Size(700, 390); ShowInTaskbar = false;
            var layout = Ui.Table(1, 7); layout.Padding = new Padding(20);
            Ui.Col(layout, -100);
            foreach (int h in new int[] { 42, 36, 32, -1, 44, 26, 44 }) Ui.Row(layout, h);
            layout.Controls.Add(Ui.Label(Loc.T("記錄 ") + service + Loc.T(" 額度"), Ui.Heading, Ui.Ink), 0, 0);
            layout.Controls.Add(Ui.Label(Services.Hint(service), Ui.Body, Ui.Muted), 0, 1);
            var header = Ui.Table(groups ? 6 : 5, 1); QuotaInput.Columns(header, groups);
            string[] names = { Loc.T("時段或模型群組"), Loc.T("剩餘額度"), Loc.T("單位"), Loc.T("重設時間（本機，可選）"), "" };
            if (groups) names = new[] { Loc.T("模型系列") }.Concat(names).ToArray();
            for (int i = 0; i < names.Length; i++) header.Controls.Add(Ui.Label(names[i], Ui.Small, Ui.Muted), i, 0);
            layout.Controls.Add(header, 0, 2);
            list.Dock = DockStyle.Top; list.AutoSize = true; list.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Ui.Col(list, -100); rows.Controls.Add(list); layout.Controls.Add(rows, 0, 3);
            Func<QuotaRow> blank = () => new QuotaRow { Name = "", Unit = "%", Family = groups ? (other ? "other" : "gemini") : null };
            if (hadRows)
            {
                foreach (QuotaRow r in previous.Rows) Append(r);
                if (other && previous.Rows.All(r => r.IsGemini())) Append(blank());
            }
            else if (groups) Append(blank());
            else
            {
                Append(new QuotaRow { Name = "5 小時", Unit = "%" });
                Append(new QuotaRow { Name = "每週", Unit = "%" });
            }
            var tools = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(0, 3, 0, 0), WrapContents = false };
            tools.Controls.Add(Ui.Button(Loc.T("新增一列"), false, (s, e) => Append(blank())));
            tools.Controls.Add(Ui.Button(service == Services.Antigravity ? Loc.T("官方指令說明") : Loc.T("開啟官方頁面"), false,
                (s, e) => Ui.OpenOfficial(this, service)));
            layout.Controls.Add(tools, 0, 4);
            error.Text = Loc.T("可只填額度或重設時間，兩者皆留空的列會略過。"); error.ForeColor = Ui.Muted;
            layout.Controls.Add(error, 0, 5);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
            var save = Ui.Button(Loc.T("儲存記錄"), true, (s, e) => SaveRows());
            var cancel = Ui.Button(Loc.T("取消"), false, null); cancel.DialogResult = DialogResult.Cancel;
            actions.Controls.Add(save); actions.Controls.Add(cancel); layout.Controls.Add(actions, 0, 6);
            AcceptButton = save; CancelButton = cancel; Controls.Add(layout);
        }

        private void Append(QuotaRow value)
        {
            var input = new QuotaInput(value, RemoveRow, service == Services.Antigravity);
            int index = list.RowCount++;
            list.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            list.Controls.Add(input, 0, index); input.Dock = DockStyle.Fill;
            input.MinimumSize = new Size(0, 40);
            if (Visible) { input.SelectNextControl(null, true, true, true, false); rows.ScrollControlIntoView(input); }
        }

        private void RemoveRow(QuotaInput row)
        {
            int index = list.GetRow(row);
            list.SuspendLayout(); list.Controls.Remove(row); row.Dispose();
            foreach (Control remaining in list.Controls)
            {
                int pos = list.GetRow(remaining);
                if (pos > index) list.SetRow(remaining, pos - 1);
            }
            list.RowStyles.RemoveAt(index); list.RowCount--; list.ResumeLayout(true);
        }

        private void SaveRows()
        {
            var values = new List<QuotaRow>();
            for (int i = 0; i < list.RowCount; i++)
            {
                var row = (QuotaInput)list.GetControlFromPosition(0, i);
                try { var value = row.Read(); if (value != null) values.Add(value); }
                catch (ArgumentException ex)
                {
                    error.ForeColor = Ui.Error; error.Text = (Loc.English?"Row "+(i+1)+" · ":"第 "+(i+1)+" 列：")+Loc.Notice(ex.Message);
                    rows.ScrollControlIntoView(row); return;
                }
            }
            if (values.Count == 0 && !hadRows)
            { error.ForeColor = Ui.Error; error.Text = Loc.T("請填寫至少一筆額度或重設時間。"); return; }
            if (values.Count == 0 && MessageBox.Show(this, Loc.T("清除已儲存的 ") + service + Loc.T(" 額度記錄？"), Loc.T("清除記錄"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            Result = values.Count == 0 ? null : new ManualSnapshot { RecordedUtc = DateTime.UtcNow, Rows = values };
            DialogResult = DialogResult.OK;
        }
    }

    internal sealed class KeyEditor : Form
    {
        private readonly TextBox input;
        private readonly ComboBox region;
        public string NewKey { get { return input.Text.Trim(); } }
        public bool International { get { return region != null && region.SelectedIndex == 1; } }

        private readonly TextBox alias;
        public string LookupName {get{return alias==null?"":alias.Text.Trim();}}
        public KeyEditor(string service, bool connected, bool international, bool lookup=false)
        {
            bool kimi = service == Services.Kimi;
            string name = kimi ? "Moonshot" : "DeepSeek";
            Ui.ConfigureForm(this, name + Loc.T(" 連線"), new Size(510, lookup ? 382 : kimi ? 358 : 292));
            StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = false; ShowInTaskbar = false;
            var body = Ui.Table(1, 9); body.Padding = new Padding(20);
            foreach (int h in new int[] { 40, lookup ? 58 : 42, kimi || lookup ? 23 : 0, kimi || lookup ? 35 : 0, 24, 34, -1, 31, 42 }) Ui.Row(body, h);
            Ui.Col(body, -100);
            body.Controls.Add(Ui.Label((connected ? Loc.T("管理") : Loc.T("連接")) + " " + name + (connected ? Loc.T(" 連線") : ""), Ui.Heading, Ui.Ink), 0, 0);
            body.Controls.Add(Ui.Label(lookup ? (Loc.English?"Check balance and models only. Verified keys stay in Windows Credential Manager.":"只查餘額及可用型號。驗證成功後存入 Windows 認證管理員，不更改工作台金鑰。") : Loc.T("使用你自己的 API 金鑰查詢餘額。驗證成功後，金鑰會存入 Windows 認證管理員。"), Ui.Body, Ui.Muted), 0, 1);
            if(lookup){
                var prompt=Loc.English?"Label (optional)":"名稱（選填）";
                body.Controls.Add(Ui.Label(prompt,Ui.Bold,Ui.Ink),0,2);
                alias=new TextBox{Dock=DockStyle.Top,MaxLength=24,AccessibleName=prompt};
                body.Controls.Add(alias,0,3);
            }
            if (kimi)
            {
                body.Controls.Add(Ui.Label(Loc.T("建立此金鑰的平台"), Ui.Bold, Ui.Ink), 0, 2);
                region = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top, AccessibleName = Loc.T("Moonshot 平台") };
                region.Items.AddRange(new object[] { Loc.T("中國站（CNY 人民幣）"), Loc.T("國際站（USD 美元）") });
                region.SelectedIndex = international ? 1 : 0; body.Controls.Add(region, 0, 3);
            }
            body.Controls.Add(Ui.Label(connected ? Loc.T("新 API 金鑰") : Loc.T("API 金鑰"), Ui.Bold, Ui.Ink), 0, 4);
            input = new TextBox { UseSystemPasswordChar = true, MaxLength = 512, Dock = DockStyle.Top, AccessibleName = name + Loc.T(" API 金鑰") };
            body.Controls.Add(input, 0, 5);
            var link = new LinkLabel { Text = Loc.T("開啟 ") + name + Loc.T(" 官方金鑰頁"), LinkColor = Ui.Pine, Dock = DockStyle.Top, AutoSize = true };
            link.LinkClicked += (s, e) => Ui.OpenOfficial(this, service, International); body.Controls.Add(link, 0, 6);
            var feedback = Ui.Label("", Ui.Small, Ui.Error); body.Controls.Add(feedback, 0, 7);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
            var save = Ui.Button(Loc.T("驗證並連接"), true, (s, e) =>
            {
                string key = NewKey;
                if(lookup && (LookupName.IndexOf("sk-",StringComparison.OrdinalIgnoreCase)>=0 || LookupName.Any(Char.IsControl) ||
                   (key.Length>0 && LookupName.Contains(key)))){
                    feedback.Text=Loc.English?"Use a short label without any key.":"請輸入不含金鑰的簡短名稱。";return;
                }
                if (key.Length == 0 || key.Any(c => c <= 32 || c >= 127)) { feedback.Text = Loc.T("請輸入有效的 API 金鑰。"); return; }
                DialogResult = DialogResult.OK;
            });
            var cancel = Ui.Button(Loc.T("取消"), false, null); cancel.DialogResult = DialogResult.Cancel;
            buttons.Controls.Add(save); buttons.Controls.Add(cancel);
            if (connected) buttons.Controls.Add(Ui.Button(Loc.T("解除連線"), false, (s, e) =>
            {
                if (MessageBox.Show(this, Loc.T("移除這台電腦上的金鑰和已儲存的 ") + name + Loc.T(" 餘額？"), Loc.T("解除 ") + name + Loc.T(" 連線"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
                    DialogResult = DialogResult.Abort;
            }));
            body.Controls.Add(buttons, 0, 8); Controls.Add(body); AcceptButton = save; CancelButton = cancel;
            Shown += (s, e) => input.Focus();
        }
    }
}
