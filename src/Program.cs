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

[assembly: AssemblyTitle("QuotaDesk")]
[assembly: AssemblyProduct("QuotaDesk")]
[assembly: AssemblyDescription("Quota overview and model workspace")]
#if LIQUID
[assembly: AssemblyCompany("CHEN Qianjin")]
[assembly: AssemblyCopyright("Copyright © 2026 CHEN Qianjin")]
[assembly: AssemblyVersion("4.0.0.4")]
[assembly: AssemblyFileVersion("4.0.0.4")]
[assembly: AssemblyInformationalVersion("4.0.0-beta.4")]
#else
[assembly: AssemblyVersion("3.1.2.0")]
[assembly: AssemblyFileVersion("3.1.2.0")]
#endif
[assembly: TargetFramework(".NETFramework,Version=v4.7.2", FrameworkDisplayName = ".NET Framework 4.7.2")]

namespace QuotaDesk
{
    internal static class Program
    {
        internal static readonly Version Build = typeof(Program).Assembly.GetName().Version;
        internal static string WindowTitle
        {
            get
            {
                var title=(Loc.English?"QuotaDesk ":"額度總覽 ")+Build.ToString(3);
#if LIQUID
                title+=" Beta "+Build.Revision;
#endif
                return title;
            }
        }


        [STAThread]
        private static void Main()
        {
            // DPI awareness is declared before any handles exist in app.manifest.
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
                        while (RunDashboard(show, legacyShow, icon)) { }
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

        private static bool RunDashboard(EventWaitHandle show, EventWaitHandle legacyShow, Icon icon)
        {
            string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "QuotaDesk", "records.json");
            bool reload=false;
            var store=new RecordStore(file);
            Records initial=null;
            try { initial=store.Load(); var saved=initial.Display; Loc.English=saved==null || saved.Language!="zh-TW"; }
            catch(Exception) { Loc.English=true; } // Dashboard handles a damaged record in read-only mode.
            Action reset=null;
            using (var form = new Dashboard(store, new CredentialVault(), new BalanceApi(), icon, initial:initial))
            {
#if LIQUID
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "--classic") < 0) form.InstallGlass();
#endif
                RegisteredWaitHandle current = null, legacy = null;
                form.Shown += (s, e) => { current = Listen(show, form); legacy = Listen(legacyShow, form); };
                try { Application.Run(form); }
                finally
                {
                    reset=form.PendingLocalReset;reload=form.ReloadLanguage;
                    if (current != null) current.Unregister(null);
                    if (legacy != null) legacy.Unregister(null);
                }
            }
            if(reset!=null)
            {
                try {reset();MessageBox.Show(Loc.T("已清理確認的資料，下次開啟會使用預設設定。"),Loc.T("QuotaDesk 已重設"));}
                catch(Exception ex){MessageBox.Show(Loc.T("重設未完成。")+ex.Message,"QuotaDesk");}
            }
            return reload && reset==null;
        }
    }
}
