using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace QuotaDesk
{
    // Windows 10/11 ship the SQLite C API. The DB never receives plaintext.
    // The project card and journal commit in the same transaction. Search is
    // done over the selected, bounded book in memory, never a plaintext FTS index.
    internal sealed class MemoryDatabase : IDisposable
    {
        const string Lib="winsqlite3.dll";
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl,ExactSpelling=true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int sqlite3_open_v2(byte[] path,out IntPtr db,int flags,IntPtr vfs);
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl,ExactSpelling=true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int sqlite3_prepare_v2(IntPtr db,byte[] sql,int count,out IntPtr statement,IntPtr tail);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl,ExactSpelling=true)] private static extern int sqlite3_bind_blob(IntPtr st,int col,byte[] data,int length,IntPtr tmp);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl,ExactSpelling=true)] private static extern int sqlite3_step(IntPtr st);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl,ExactSpelling=true)] private static extern IntPtr sqlite3_column_blob(IntPtr st,int col);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl,ExactSpelling=true)] private static extern int sqlite3_column_bytes(IntPtr st,int col);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl,ExactSpelling=true)] private static extern int sqlite3_finalize(IntPtr st);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl,ExactSpelling=true)] private static extern int sqlite3_close(IntPtr db);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl,ExactSpelling=true)] private static extern int sqlite3_busy_timeout(IntPtr db,int ms);
        private IntPtr db;
        private readonly string scope;
        private MemoryDatabase(string path,string context,bool write)
        {
            scope=context;
            if(sqlite3_open_v2(Encoding.UTF8.GetBytes(path+"\0"),out db,write?6:1,IntPtr.Zero)!=0){Dispose();throw new IOException("無法開啟本機記憶庫。");}
            sqlite3_busy_timeout(db,1500);
        }
        public void Dispose(){if(db!=IntPtr.Zero){sqlite3_close(db);db=IntPtr.Zero;}}
        private static byte[] Key(string context){return Encoding.UTF8.GetBytes("QuotaDesk/v1/"+context);}
        internal static byte[] Seal(byte[] bytes,string context)
        {
            return ProtectedData.Protect(bytes,Key(context),DataProtectionScope.CurrentUser);
        }
        internal static byte[] Open(byte[] bytes,string context)
        {
            try{return ProtectedData.Unprotect(bytes,Key(context),DataProtectionScope.CurrentUser);}
            catch(CryptographicException ex){throw new IOException("無法解密。請使用原 Windows 使用者帳戶，已保留原有資料。",ex);}
        }
        private byte[] Run(string sql,byte[] value=null,bool read=false)
        {
            IntPtr st;
            if(sqlite3_prepare_v2(db,Encoding.UTF8.GetBytes(sql+"\0"),-1,out st,IntPtr.Zero)!=0)throw new IOException("無法讀取記憶庫結構。");
            try{
                if(value!=null && sqlite3_bind_blob(st,1,value,value.Length,new IntPtr(-1))!=0)throw new IOException("無法寫入記憶。");
                int status=sqlite3_step(st);
                if(read && status==100){
                    int size=sqlite3_column_bytes(st,0);
                    if(size<=0 || size>5*1024*1024)throw new IOException("記憶資料大小異常。");
                    var data=sqlite3_column_blob(st,0);
                    if(data==IntPtr.Zero)throw new IOException("無法載入本機記憶。");
                    var bytes=new byte[size];Marshal.Copy(data,bytes,0,size);return bytes;
                }
                if(status!=101 || read)throw new IOException("記憶庫忙碌、損壞或無法存取。");
                return null;
            }finally{sqlite3_finalize(st);}
        }
        private T Read<T>(int key)
        {
            var data=Run("SELECT content FROM books WHERE id="+key,null,true);
            return RelayJson.Decode<T>(RelayJson.Utf8.GetString(Open(data,scope+"/"+key)));
        }
        private void Write(int key,object value)
        {
            var data=RelayJson.Utf8.GetBytes(RelayJson.Encode(value));
            if(data.Length>RelayJson.MaxBytes)throw new IOException("本機記憶超出上限，請整理後再試。");
            Run("REPLACE INTO books(id,content) VALUES("+key+",?)",Seal(data,scope+"/"+key));
        }
        private static bool Database(string path)
        {
            using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                var b=new byte[16];return f.Read(b,0,b.Length)==16 && Encoding.ASCII.GetString(b)=="SQLite format 3\0";
            }
        }
        internal static T Load<T>(string path,string context) where T:class
        {
            if(!File.Exists(path))return null;
            if(!Database(path))return RelayJson.Load<T>(path);
            using(var main=new MemoryDatabase(path,context,false)){
                main.Run("BEGIN");
                var value=main.Read<T>(1);var card=value as TaskCardRecord;
                if(card!=null)card.Journal=main.Read<WorkJournal>(2);
                main.Run("COMMIT");return value;
            }
        }
        internal static void Save(string path,string context,object value)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            bool exists=File.Exists(path),replace=!exists || !Database(path);
            var fresh=replace?path+"."+Guid.NewGuid().ToString("N")+".tmp":path;
            try{
                using(var main=new MemoryDatabase(fresh,context,true)){
                    main.Run("BEGIN IMMEDIATE");
                    main.Run("CREATE TABLE IF NOT EXISTS books(id INTEGER PRIMARY KEY,content BLOB NOT NULL)");
                    var card=value as TaskCardRecord;var book=card==null?null:card.Journal;
                    if(card!=null)card.Journal=null;
                    try{main.Write(1,value);}finally{if(card!=null)card.Journal=book;}
                    if(book!=null)main.Write(2,book);
                    main.Run("COMMIT");
                }
                if(!exists)File.Move(fresh,path);
                else if(replace)File.Replace(fresh,path,null);
            }finally{if(replace && File.Exists(fresh))File.Delete(fresh);}
        }
    }
}
