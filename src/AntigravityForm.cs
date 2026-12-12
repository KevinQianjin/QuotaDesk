using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class AntigravityForm : Form
    {
        private readonly Timer receiptTimer = new Timer { Interval = 3000 };

        public AntigravityForm(AntigravitySetup setup)
        {
            Ui.ConfigureForm(this, Loc.T("Antigravity CLI 同步"), new Size(608, 356));
            StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = false; ShowInTaskbar = false;
            AntigravityConnection current = null; bool active = false; string readError = null;
            try { current = setup.Current(); active = setup.IsActive(current); }
            catch (Exception) { readError = Loc.T("無法讀取同步設定，請檢查檔案格式與權限。"); }
            var grid = Ui.Table(1, 7); Ui.Col(grid, -100); grid.Padding = new Padding(18);
            foreach (int n in new[] { 39, 52, 44, -1, 40, 46, 40 }) Ui.Row(grid, n);
            grid.Controls.Add(Ui.Label("Antigravity · Gemini", Ui.Heading, Ui.Ink), 0, 0);
            grid.Controls.Add(Ui.Label(Loc.T("在新開的 Windows Antigravity CLI 輸入 /usage。看到額度後按 Esc 回到提示列，面板會自動接收 Gemini 額度。"), Ui.Body, Ui.Ink), 0, 1);
            grid.Controls.Add(Ui.Label(Loc.T("使用官方 statusLine。啟用時會暫停原有的自訂狀態列，停用同步時會還原。"), Ui.Small, Ui.Muted), 0, 2);
            var path = new TextBox { ReadOnly = true, BorderStyle = BorderStyle.None, Dock = DockStyle.Fill,
                Multiline = true, Text = setup.SettingsPath, TabStop = false, AccessibleName = Loc.T("CLI 設定檔"), BackColor = Ui.Page, ForeColor = Ui.Muted };
            grid.Controls.Add(path, 0, 3);
            var report = Ui.Label(readError ?? (current == null ? Loc.T("尚未啟用同步。") : Loc.T("AG-06 · CLI 狀態列或接收器已變更。可重新連接。")),
                Ui.Small, readError == null ? Ui.Ink : Ui.Error);
            grid.Controls.Add(report, 0, 4);
            if (active)
            {
                Action update = () =>
                {
                    try
                    {
                        var sample = AntigravityFeed.Latest(setup.Folder, current.Id);
                        var issue = AntigravityFeed.LastIssue(setup.Folder, current.Id);
                        report.Text = issue != null && (sample == null || issue.ReceivedUtc >= sample.RecordedUtc)
                            ? AntigravityFeed.Explain(issue.Code) + "  " + LocalTime.Display(issue.ReceivedUtc)
                            : sample == null ? Loc.T("AG-01 · 尚未收到 CLI 狀態。") : Loc.T("最近的 Gemini 額度回報  ·  ") + LocalTime.Display(sample.RecordedUtc);
                    }
                    catch (Exception) { report.Text = Loc.T("無法讀取本機回報記錄，請檢查資料夾權限。"); }
                };
                update(); receiptTimer.Tick += (s, e) => update(); receiptTimer.Start();
            }
            var status = Ui.Label("", Ui.Small, Ui.Muted);
            grid.Controls.Add(status, 0, 5);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false, Margin = Padding.Empty };
            Action<bool> apply = enable =>
            {
                try
                {
                    if (enable) setup.Enable(); else setup.Disable();
                    DialogResult = DialogResult.OK;
                }
                catch (UnauthorizedAccessException) { status.ForeColor = Ui.Error; status.Text = Loc.T("無法寫入設定，請檢查檔案權限。"); }
                catch (IOException) { status.ForeColor = Ui.Error; status.Text = Loc.T("無法更新本機檔案。請關閉正在編輯設定的程式，再試一次。"); }
                catch (Exception) { status.ForeColor = Ui.Error; status.Text = Loc.T("無法讀取同步設定。請檢查 CLI 設定檔的 JSON 格式。"); }
            };
            if (!active)
            {
                var on = Ui.Button(current == null ? Loc.T("啟用同步") : Loc.T("重新連接"), true, (s,e) => apply(true));
                buttons.Controls.Add(on); AcceptButton = on;
            }
            else
            {
                var launch = Ui.Button(Loc.T("開啟 CLI"), true, (s, e) =>
                {
                    var exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "agy", "bin", "agy.exe");
                    try
                    {
                        if (!File.Exists(exe)) { status.Text = Loc.T("CLI 位於其他位置。請開啟新的 Windows 終端機並輸入 agy。"); return; }
                        string session = Directory.CreateDirectory(Path.Combine(setup.Folder, "cli-session")).FullName;
                        using (Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = session, UseShellExecute = true })) { }
                        status.ForeColor = Ui.Muted; status.Text = Loc.T("請在新開的 CLI 輸入 /usage。額度回報時間會顯示在上方。");
                    }
                    catch (Exception) { status.ForeColor = Ui.Error; status.Text = Loc.T("無法開啟 CLI。請開啟新的 Windows 終端機並輸入 agy。"); }
                });
                buttons.Controls.Add(launch); AcceptButton = launch;
                var test = Ui.Button(Loc.T("測試接收器"), false, null);
                bool repair = false;
                test.Click += async (s, e) =>
                {
                    test.Enabled = false; status.ForeColor = Ui.Muted; status.Text = Loc.T("正在測試 Windows 接收指令及資料夾寫入…");
                    bool passed = false;
                    try { passed = await Task.Run(() => (!repair || setup.RepairReceiver(current.Id)) && setup.CheckReceiver()); }
                    catch (Exception) { }
                    if (IsDisposed || Disposing) return;
                    repair = !passed; test.Text = passed ? Loc.T("測試接收器") : Loc.T("修復並測試"); test.Enabled = true;
                    status.ForeColor = passed ? Ui.Ink : Ui.Error;
                    status.Text = passed ? Loc.T("本機接收測試通過。上方顯示 CLI 的實際回報狀態。") : Loc.T("AG-10 · 本機接收測試失敗。可按「修復並測試」重新安裝接收器。");
                };
                buttons.Controls.Add(test);
            }
            var cancel = Ui.Button(Loc.T("關閉"), false, null); cancel.DialogResult = DialogResult.Cancel;
            buttons.Controls.Add(cancel); CancelButton = cancel;
            if (current != null) buttons.Controls.Add(Ui.Button(Loc.T("停用同步"), false, (s,e) => apply(false)));
            grid.Controls.Add(buttons, 0, 6); Controls.Add(grid);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) receiptTimer.Dispose();
            base.Dispose(disposing);
        }
    }
}
