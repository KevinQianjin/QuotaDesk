using System;
using System.IO;
using System.Runtime.InteropServices;

namespace QuotaDesk
{
    internal static class LocalWorkspacePath
    {
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        private struct FindData
        {
            internal uint Attributes;
            internal System.Runtime.InteropServices.ComTypes.FILETIME Created,Accessed,Written;
            internal uint SizeHigh,SizeLow,ReparseTag,Reserved;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]internal string Name;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=14)]internal string ShortName;
        }
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,EntryPoint="FindFirstFileW")]
        private static extern IntPtr FindFirst(string path,out FindData data);
        [DllImport("kernel32.dll")]private static extern bool FindClose(IntPtr handle);
        internal static bool CloudPlaceholder(uint tag){return (tag&0xFFFF0FFFu)==0x9000001Au;}
        internal static bool Redirects(string path,FileAttributes attributes)
        {
            if((attributes&FileAttributes.ReparsePoint)==0)return false;
            if(Environment.OSVersion.Platform!=PlatformID.Win32NT)return true;
            FindData info;var handle=FindFirst(path,out info);
            if(handle==new IntPtr(-1))return true;
            try{return !CloudPlaceholder(info.ReparseTag);}finally{FindClose(handle);}
        }
    }
}
