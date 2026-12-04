using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("額度總覽")]
[assembly: AssemblyProduct("QuotaDesk")]
[assembly: AssemblyDescription("個人桌面額度面板")]
[assembly: AssemblyVersion("2.25.1.0")]
[assembly: AssemblyFileVersion("2.25.1.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.7.2", FrameworkDisplayName = ".NET Framework 4.7.2")]

namespace QuotaDesk
{
    internal static class Program
    {
        internal static readonly Version Build = typeof(Program).Assembly.GetName().Version;
        internal static readonly string WindowTitle = "額度總覽 " + Build.ToString(3);
        [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main()
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT) SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)0;
            string user = Environment.UserName;
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
                using (var identity = WindowsIdentity.GetCurrent()) user = identity.User.Value;
            string showName = @"Local\QuotaDesk.Show.Build." + Build + "." + user;
            using (var instance = new Mutex(false, @"Global\QuotaDesk.Instance.v1." + user))
            using (var stream = typeof(Program).Assembly.GetManifestResourceStream("QuotaDesk.ico"))
            using (var icon = new Icon(stream, SystemInformation.IconSize))
            {
                if (!SingleInstance.Enter(instance, showName, icon)) return;
                try
                {
                    // Older shortcuts can still reveal the dashboard once this build owns the account lock.
                    using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, showName))
                    using (var legacyShow = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\QuotaDesk.Show.v1." + user))
                        RunDashboard(show, legacyShow, icon);
                }
                finally { instance.ReleaseMutex(); }
            }
        }

        private static RegisteredWaitHandle Listen(EventWaitHandle signal, Dashboard form)
        {
            return ThreadPool.RegisterWaitForSingleObject(signal, (o, timedOut) =>
            {
                try { form.BeginInvoke((Action)form.Reveal); }
                catch (InvalidOperationException) { }
            }, null, Timeout.Infinite, false);
        }

        private static void RunDashboard(EventWaitHandle show, EventWaitHandle legacyShow, Icon icon)
        {
            string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "QuotaDesk", "records.json");
            Action reset=null;
            using (var form = new Dashboard(new RecordStore(file), new CredentialVault(), new BalanceApi(), icon))
            {
                RegisteredWaitHandle current = null, legacy = null;
                form.Shown += (s, e) => { current = Listen(show, form); legacy = Listen(legacyShow, form); };
                try { Application.Run(form); }
                finally
                {
                    reset=form.PendingLocalReset;
                    if (current != null) current.Unregister(null);
                    if (legacy != null) legacy.Unregister(null);
                }
            }
            if(reset!=null)
            {
                try {reset();MessageBox.Show("已清理確認的資料，下次開啟會使用預設設定。","QuotaDesk 已重設");}
                catch(Exception ex){MessageBox.Show("重設未完成。"+ex.Message,"QuotaDesk");}
            }
        }
    }
}
