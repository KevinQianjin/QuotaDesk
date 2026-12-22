using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace QuotaDesk
{
    internal sealed class Connection
    {
        public readonly string Id;
        public readonly string Key;
        public readonly bool International;
        public Connection(string id, string key, bool international = false) { Id = id; Key = key; International = international; }
    }

    internal interface ICredentialVault
    {
        Connection Read();
        void Write(Connection connection);
        void Remove();
    }

    internal sealed class CredentialVault : ICredentialVault
    {
        private readonly string target;
        private readonly bool kimi;
        public CredentialVault(string service = Services.DeepSeek)
        {
            if (service != Services.DeepSeek && service != Services.Kimi) throw new ArgumentException("未知餘額服務。");
            target = "QuotaDesk/" + service; kimi = service == Services.Kimi;
        }
#if LIQUID
        internal static ICredentialVault Lookup(int slot)
        {
            if(slot<1 || slot>DeepSeekKeys.Limit)throw new ArgumentOutOfRangeException("slot");
            return new CredentialVault(slot);
        }
        private CredentialVault(int slot)
        {
            target="QuotaDesk/DeepSeek/Lookup/"+slot.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
#endif
        private const uint Generic = 1, CurrentUserLocalMachine = 2;
        private const int NotFound = 1168;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct Credential
        {
            public uint Flags, Type;
            public string TargetName, Comment;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
            public uint BlobSize;
            public IntPtr Blob;
            public uint Persist, AttributeCount;
            public IntPtr Attributes;
            public string TargetAlias, UserName;
        }

        [DllImport("advapi32.dll", EntryPoint = "CredReadW", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CredRead(string target, uint type, uint flags, out IntPtr value);
        [DllImport("advapi32.dll", EntryPoint = "CredWriteW", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CredWrite(ref Credential value, uint flags);
        [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CredDelete(string target, uint type, uint flags);
        [DllImport("advapi32.dll")] private static extern void CredFree(IntPtr buffer);

        public Connection Read()
        {
            IntPtr pointer;
            if (!CredRead(target, Generic, 0, out pointer))
            {
                int error = Marshal.GetLastWin32Error();
                if (error == NotFound) return null;
                throw new Win32Exception(error);
            }
            try
            {
                var entry = (Credential)Marshal.PtrToStructure(pointer, typeof(Credential));
                if (entry.Blob == IntPtr.Zero || entry.BlobSize == 0 || entry.BlobSize > 1024 ||
                    entry.BlobSize % 2 != 0 || string.IsNullOrEmpty(entry.UserName))
                    throw new InvalidOperationException("認證資料不完整。");
                if (kimi && entry.Comment != "moonshot.cn" && entry.Comment != "moonshot.ai")
                    throw new InvalidOperationException("金鑰的服務地區無法識別。");
                return new Connection(entry.UserName, Marshal.PtrToStringUni(entry.Blob, (int)entry.BlobSize / 2),
                    kimi && entry.Comment == "moonshot.ai");
            }
            finally { CredFree(pointer); }
        }

        public void Write(Connection connection)
        {
            IntPtr secret = Marshal.StringToCoTaskMemUni(connection.Key);
            try
            {
                var entry = new Credential { Type = Generic, TargetName = target, UserName = connection.Id,
                    Comment = kimi ? (connection.International ? "moonshot.ai" : "moonshot.cn") : null,
                    Blob = secret, BlobSize = (uint)connection.Key.Length * 2, Persist = CurrentUserLocalMachine };
                if (!CredWrite(ref entry, 0)) throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            finally { Marshal.ZeroFreeCoTaskMemUnicode(secret); }
        }

        public void Remove()
        {
            if (CredDelete(target, Generic, 0)) return;
            int error = Marshal.GetLastWin32Error();
            if (error != NotFound) throw new Win32Exception(error);
        }
    }
}
