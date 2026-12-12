using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static class SingleInstance
    {
        private enum Launch { Start, Forwarded, Busy }

        private static Launch TryEnter(Mutex instance, string showName)
        {
            try { if (instance.WaitOne(0)) return Launch.Start; }
            catch (AbandonedMutexException) { return Launch.Start; } // WaitOne has acquired the abandoned lock.

            EventWaitHandle remote;
            if (!EventWaitHandle.TryOpenExisting(showName, out remote)) return Launch.Busy;
            using (remote) remote.Set();
            return Launch.Forwarded;
        }

        internal static bool Enter(Mutex instance, string showName, Icon icon = null)
        {
            var result = TryEnter(instance, showName);
            if (result == Launch.Busy)
            {
                using (var dialog = new VersionSwitchDialog { Icon = icon })
                using (var timer = new System.Windows.Forms.Timer { Interval = 350 })
                {
                    timer.Tick += (s, e) =>
                    {
                        result = TryEnter(instance, showName);
                        if (result == Launch.Busy) return;
                        timer.Stop();
                        dialog.Close();
                    };
                    dialog.Shown += (s, e) => timer.Start();
                    dialog.ShowDialog();
                }
            }
            return result == Launch.Start;
        }
    }

    internal sealed class VersionSwitchDialog : Form
    {
        public VersionSwitchDialog()
        {
            Ui.ConfigureForm(this, Program.WindowTitle, new Size(540, 265));
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            var layout = Ui.Table(1, 4); layout.Padding = new Padding(18); Ui.Col(layout, -100);
            Ui.Row(layout, 36); Ui.Row(layout, -1); Ui.Row(layout, 36); Ui.Row(layout, 40);
            layout.Controls.Add(Ui.Label("另一個額度總覽正在執行", Ui.Title, Ui.Ink), 0, 0);
            layout.Controls.Add(Ui.Label(Loc.English?"Right-click the running QuotaDesk icon in the Windows system tray and choose Quit. This window will open automatically.":"在 Windows 系統匣對已執行的「額度總覽」圖示按右鍵，選「結束程式」。本視窗會自動開啟 " +
                Program.WindowTitle + "。", Ui.Body, Ui.Ink), 0, 1);
            layout.Controls.Add(Ui.Label("如果程式在另一個 Windows 登入工作階段執行，請在該處結束。", Ui.Small, Ui.Muted), 0, 2);
            var cancel = Ui.Button("取消開啟", false, null);
            cancel.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
            cancel.DialogResult = DialogResult.Cancel; CancelButton = cancel;
            layout.Controls.Add(cancel, 0, 3); Controls.Add(layout);
        }
    }
}
