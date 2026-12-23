using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using System.Windows.Forms;

#if CENTER
[assembly: AssemblyTitle("Model Monitor")]
#else
[assembly: AssemblyTitle("Codex Monitor")]
#endif
[assembly: AssemblyProduct("QuotaDesk")]
[assembly: AssemblyCompany("CHEN Qianjin")]
[assembly: AssemblyCopyright("Copyright © 2026 CHEN Qianjin")]
[assembly: TargetFramework(".NETFramework,Version=v4.7.2", FrameworkDisplayName = ".NET Framework 4.7.2")]
[assembly: AssemblyVersion("4.5.0.0")]
[assembly: AssemblyFileVersion("4.5.0.0")]
[assembly: AssemblyInformationalVersion("4.5.0")]

internal static class MonitorLauncher
{
    // Keep this as its own taskbar target. Both entry points share the same
    // signed-in user's single-instance lock, monitor and notification queue.
    [STAThread]
    private static void Main()
    {
        var dir=AppDomain.CurrentDomain.BaseDirectory;
        foreach(string name in new[]{"QuotaDesk.exe","WebView2Loader.dll","Microsoft.Web.WebView2.Core.dll","Microsoft.Web.WebView2.WinForms.dll"}){
            if(File.Exists(Path.Combine(dir,name)))continue;
            MessageBox.Show("Extract all files from the QuotaDesk ZIP to the same folder.\n請將 QuotaDesk 壓縮檔內的所有檔案解壓到同一資料夾。","Model Monitor");
            return;
        }
        Start();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Start(){
#if CENTER
        QuotaDesk.MonitorEntryPoint.LaunchCenter();
#else
        QuotaDesk.MonitorEntryPoint.Launch();
#endif
    }
}
