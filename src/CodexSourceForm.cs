using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class CodexSourceForm : Form
    {
        public string SelectedFolder { get; private set; }

        public CodexSourceForm(string current)
        {
            Ui.ConfigureForm(this, Loc.T("Codex 本機同步"), new Size(555, 302));
            StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = false; ShowInTaskbar = false;
            var layout = Ui.Table(1, 7); layout.Padding = new Padding(20); Ui.Col(layout, -100);
            foreach (int h in new[] { 38, 57, 24, 36, -1, 25, 42 }) Ui.Row(layout, h);
            layout.Controls.Add(Ui.Label(Loc.T("Codex 本機同步"), Ui.Heading, Ui.Ink), 0, 0);
            layout.Controls.Add(Ui.Label(Loc.T("Codex 寫入新額度時自動更新，另每 ") + Services.CodexSeconds + Loc.T(" 秒補查。閒置時可在卡片上按右鍵選「立即查詢帳戶額度」。"), Ui.Body, Ui.Muted), 0, 1);
            layout.Controls.Add(Ui.Label(Loc.T("Codex 工作階段資料夾"), Ui.Bold, Ui.Ink), 0, 2);
            var field = Ui.Table(2, 1); Ui.Col(field, -100); Ui.Col(field, 75);
            var path = new TextBox { AccessibleName = Loc.T("工作階段資料夾"), Dock = DockStyle.Fill, Text = current ?? CodexUsage.DefaultFolder() };
            field.Controls.Add(path, 0, 0);
            field.Controls.Add(Ui.Button(Loc.T("瀏覽"), false, (s,e) =>
            {
                using (var choose = new FolderBrowserDialog { Description = Loc.T("選擇此帳戶的 Codex sessions 資料夾"),
                    SelectedPath = Directory.Exists(path.Text) ? path.Text : "", ShowNewFolderButton = false })
                    if (choose.ShowDialog(this) == DialogResult.OK) path.Text = choose.SelectedPath;
            }), 1, 0); layout.Controls.Add(field, 0, 3);
            layout.Controls.Add(Ui.Label(Loc.T("多個帳戶共用資料夾時，會顯示最近回報的帳戶。"), Ui.Small, Ui.Muted), 0, 4);
            var error = Ui.Label("", Ui.Small, Ui.Error); layout.Controls.Add(error, 0, 5);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
            var save = Ui.Button(current == null ? Loc.T("啟用同步") : Loc.T("儲存設定"), true, (s,e) =>
            {
                try { SelectedFolder = CodexUsage.SessionsFolder(path.Text); DialogResult = DialogResult.OK; }
                catch (Exception) { error.Text = Loc.T("找不到 sessions 資料夾，請選擇官方 Codex 實際使用的位置。"); }
            });
            var cancel = Ui.Button(Loc.T("取消"), false, null); cancel.DialogResult = DialogResult.Cancel;
            buttons.Controls.Add(save); buttons.Controls.Add(cancel);
            if (current != null) buttons.Controls.Add(Ui.Button(Loc.T("停用同步"), false, (s,e) =>
            { SelectedFolder = null; DialogResult = DialogResult.OK; }));
            layout.Controls.Add(buttons, 0, 6); Controls.Add(layout); AcceptButton = save; CancelButton = cancel;
        }
    }
}
