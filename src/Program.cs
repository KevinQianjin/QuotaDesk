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
[assembly: AssemblyCompany("CHEN Qianjin")]
[assembly: AssemblyCopyright("Copyright © 2026 CHEN Qianjin")]
[assembly: AssemblyVersion("4.5.0.0")]
[assembly: AssemblyFileVersion("4.5.0.0")]
[assembly: AssemblyInformationalVersion("4.5.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.7.2", FrameworkDisplayName = ".NET Framework 4.7.2")]

namespace QuotaDesk
{
#if LIQUID
    public static class MonitorEntryPoint
    {
        public static void Launch(){Program.Run(true,true);}
        public static void LaunchCenter(){Program.Run(true);}
    }
#endif

    internal static class Program
    {
        internal static readonly Version Build = typeof(Program).Assembly.GetName().Version;
        internal static readonly string DisplayVersion = typeof(Program).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>().InformationalVersion;
        internal static string WindowTitle
        {
            get { return (Loc.English ? "QuotaDesk " : "額度總覽 ") + DisplayVersion; }
        }


#if LIQUID
        internal static bool ClassicView;
#endif
        [STAThread]
        private static void Main()
        {
#if LIQUID
            var args=Environment.GetCommandLineArgs();
            ClassicView=Array.IndexOf(args,"--classic")>=0;
            bool codex=Array.IndexOf(args,"--monitor-codex")>=0;
            Run(codex || Array.IndexOf(args,"--monitor")>=0,codex);
#else
            Run(false);
#endif
        }

        internal static void Run(bool monitorOnly,bool codexOnly=false)
        {
            // DPI awareness is declared before any handles exist in app.manifest.
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)0;
            string user = Environment.UserName;
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
                using (var identity = WindowsIdentity.GetCurrent()) user = identity.User.Value;
            string showName = @"Local\QuotaDesk.Show.Build." + Build + "." + user;
            string monitorName=showName+".Monitor";
#if LIQUID
            using (var installing = new Mutex(false, @"Local\QuotaDesk.Desktop.4"))
#endif
            using (var instance = new Mutex(false, @"Global\QuotaDesk.Instance.v1." + user))
            using (var stream = typeof(Program).Assembly.GetManifestResourceStream("QuotaDesk.ico"))
            using (var icon = new Icon(stream, SystemInformation.IconSize))
            {
#if LIQUID
                var args=Environment.GetCommandLineArgs();
                if(Array.IndexOf(args,"--uninstall")>=0){
                    bool acquired=false;
                    try{
                        try{acquired=instance.WaitOne(0);}catch(AbandonedMutexException){acquired=true;}
                        if(acquired)DesktopRemoval.Run(Array.IndexOf(args,"--keep-data")>=0);
                        else Environment.ExitCode=1;
                    }catch(Exception){Environment.ExitCode=1;}
                    finally{if(acquired)instance.ReleaseMutex();}
                    return;
                }
#endif
                if (!SingleInstance.Enter(instance, monitorOnly?monitorName+(codexOnly?".Codex":""):showName, icon)) return;
                try
                {
                    // Older shortcuts can still reveal the dashboard once this build owns the account lock.
                    using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, showName))
                    using (var legacyShow = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\QuotaDesk.Show.v1." + user))
                    using (var monitor = new EventWaitHandle(false, EventResetMode.AutoReset, monitorName))
                        using (var codex = new EventWaitHandle(false, EventResetMode.AutoReset, monitorName+".Codex"))
                        while (RunDashboard(show, legacyShow, monitor, codex, icon, monitorOnly,codexOnly)) { monitorOnly=false; }
                }
                finally { instance.ReleaseMutex(); }
            }
        }

        private static RegisteredWaitHandle Listen(EventWaitHandle signal, Dashboard form, Action open)
        {
            return ThreadPool.RegisterWaitForSingleObject(signal, (o, timedOut) =>
            {
                try { form.BeginInvoke(open); }
                catch (InvalidOperationException) { }
            }, null, Timeout.Infinite, false);
        }

        private static bool RunDashboard(EventWaitHandle show, EventWaitHandle legacyShow, EventWaitHandle monitor,EventWaitHandle codex, Icon icon, bool monitorOnly,bool codexOnly)
        {
            string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "QuotaDesk", "records.json");
            bool reload=false;
            var store=new RecordStore(file);
            Records initial=null;
            try { initial=store.Load(); var saved=initial.Display; Loc.English=saved==null || saved.Language!="zh-TW"; }
            catch(Exception) { Loc.English=true; } // Dashboard handles a damaged record in read-only mode.
#if LIQUID
            bool fresh=DesktopPreferences.FirstRun(store);
            if(fresh && initial!=null && !File.Exists(Path.Combine(store.DirectoryPath,"desktop.json"))
               && Array.IndexOf(Environment.GetCommandLineArgs(),"--language=zhTW")>=0){
                initial.Display=DisplayOptions.Defaults(false);
                initial.Display.Language="zh-TW";
                Loc.English=false;
            }
#endif
            Action reset=null;
            using (var form = new Dashboard(store, new CredentialVault(), new BalanceApi(), icon, initial:initial))
            {
#if LIQUID
                form.ConfigureDesktop(fresh);
                if (!ClassicView) form.InstallGlass();
#endif
                // Use the dashboard as the dispatcher without showing it. Its
                // Shown handlers (quota polling, workspace and dashboard WebView)
                // run only when the user actually asks for the dashboard.
                if(form.Handle==IntPtr.Zero)return false;
                var current=Listen(show,form,form.Reveal);
                var legacy=Listen(legacyShow,form,form.Reveal);
                RegisteredWaitHandle focusMonitor=null,focusCodex=null;
                try
                {
#if LIQUID
                    focusMonitor=Listen(monitor,form,form.OpenMonitor);
                    focusCodex=Listen(codex,form,()=>form.ShowCenter("Codex"));
                    if(monitorOnly && initial!=null){
                        using(var context=new ApplicationContext()){
                            form.FormClosed+=(s,e)=>context.ExitThread();
                            form.BeginInvoke((Action)(()=>form.ShowCenter(codexOnly?"Codex":"all")));
                            Application.Run(context);
                        }
                    }else
#endif
                    Application.Run(form);
                }
                finally
                {
                    if(focusMonitor!=null)focusMonitor.Unregister(null);
                    if(focusCodex!=null)focusCodex.Unregister(null);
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
