using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace QuotaDesk
{
    internal static class CodexPackage
    {
        private const string Family="OpenAI.Codex_2p2nqsd0c76g0";
        private const int MoreSpace=122;

        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        private static extern int GetPackagesByPackageFamily(string family,ref uint count,[Out] IntPtr[] names,ref uint chars,IntPtr buffer);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        private static extern int GetPackagePathByFullName(string name,ref uint chars,StringBuilder path);

        internal static string FindCli()
        {
            if(Environment.OSVersion.Platform!=PlatformID.Win32NT)return null;
            uint count=0,length=0;
            try
            {
                if(GetPackagesByPackageFamily(Family,ref count,null,ref length,IntPtr.Zero)!=MoreSpace ||
                    count==0 || count>256 || length==0 || length>65536)return null;
                var names=new IntPtr[count];
                IntPtr buffer=Marshal.AllocHGlobal(checked((int)length*2));
                try
                {
                    if(GetPackagesByPackageFamily(Family,ref count,names,ref length,buffer)!=0)return null;
                    foreach(var address in names)
                    {
                        if(address==IntPtr.Zero)continue;
                        string name=Marshal.PtrToStringUni(address);
                        uint size=0;
                        if(GetPackagePathByFullName(name,ref size,null)!=MoreSpace || size==0 || size>32768)continue;
                        var root=new StringBuilder((int)size);
                        if(GetPackagePathByFullName(name,ref size,root)!=0)continue;
                        string cli=Path.Combine(root.ToString(),"app","resources","codex.exe");
                        if(File.Exists(cli))return cli;
                    }
                }
                finally{Marshal.FreeHGlobal(buffer);}
            }
            catch(EntryPointNotFoundException){} // Package identity APIs are unavailable on older Windows.
            return null;
        }
    }
}
