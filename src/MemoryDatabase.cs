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
    internal sealed partial class MemoryDatabase : IDisposable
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
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl,ExactSpelling=true)] private static extern int sqlite3_extended_errcode(IntPtr db);
        private IntPtr db;
        private readonly string scope,file;
        private const int ReadOnly=1,ReadWrite=2,Create=4;
        private MemoryDatabase(string path,string context,int flags,int timeout=1500)
        {
            scope=context;file=path;
            try{
                int rc=sqlite3_open_v2(Encoding.UTF8.GetBytes(path+"\0"),out db,flags,IntPtr.Zero);
                if(rc!=0)throw Failure("open",rc);
                rc=sqlite3_busy_timeout(db,timeout);
                if(rc!=0)throw Failure("timeout",rc);
            }catch{Dispose();throw;}
        }
        private MemoryStoreException Failure(string stage,int rc)
        {
            int detail=db==IntPtr.Zero?rc:sqlite3_extended_errcode(db);
            return new MemoryStoreException(file,stage,(detail & 255)==(rc & 255)?detail:rc);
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
            string operation=sql.Split(' ')[0].ToLowerInvariant();
            IntPtr st;
            int rc=sqlite3_prepare_v2(db,Encoding.UTF8.GetBytes(sql+"\0"),-1,out st,IntPtr.Zero);
            if(rc!=0)throw Failure(operation+"-prepare",rc);
            try{
                if(value!=null){
                    rc=sqlite3_bind_blob(st,1,value,value.Length,new IntPtr(-1));
                    if(rc!=0)throw Failure("bind",rc);
                }
                int status=sqlite3_step(st);
                if(read && status==100){
                    int size=sqlite3_column_bytes(st,0);
                    if(size<=0 || size>5*1024*1024)throw new MemoryStoreException(file,"size",0,"記憶資料大小異常。");
                    var data=sqlite3_column_blob(st,0);
                    if(data==IntPtr.Zero)throw new MemoryStoreException(file,"blob",0,"無法載入本機記憶。");
                    var bytes=new byte[size];Marshal.Copy(data,bytes,0,size);return bytes;
                }
                if(status!=101)throw Failure(operation+"-step",status);
                if(read)throw new MemoryStoreException(file,"missing-row",0,"記憶庫缺少必要的紀錄。請保留原檔並核對備份。");
                return null;
            }finally{sqlite3_finalize(st);}
        }
        private T Read<T>(int key) where T:class
        {
            var data=Run("SELECT content FROM books WHERE id="+key,null,true);
            byte[] raw;
            try{raw=Open(data,scope+"/"+key);}
            catch(IOException e){throw new MemoryStoreException(file,"decrypt",0,e.Message,e);}
            return Decode<T>(file,raw);
        }
        private static T Decode<T>(string path,byte[] bytes) where T:class
        {
            try{
                int start=bytes.Length>=3 && bytes[0]==0xef && bytes[1]==0xbb && bytes[2]==0xbf?3:0;
                var item=RelayJson.Decode<T>(RelayJson.Utf8.GetString(bytes,start,bytes.Length-start));
                if(item==null)throw new InvalidDataException();
                return item;
            }catch(Exception e){
                if(!(e is ArgumentException || e is InvalidOperationException || e is FormatException ||
                    e is InvalidDataException || e is OverflowException))throw;
                throw new MemoryStoreException(path,"decode",0,"記憶庫格式不完整或已受損。請保留原檔，並檢查是否有可用的備份。",e);
            }
        }
        private void Write(int key,object value)
        {
            var data=RelayJson.Utf8.GetBytes(RelayJson.Encode(value));
            if(data.Length>RelayJson.MaxBytes)throw new IOException("本機記憶超出上限，請整理後再試。");
            Run("REPLACE INTO books(id,content) VALUES("+key+",?)",Seal(data,scope+"/"+key));
        }
        private enum Format { Missing,Legacy,Sqlite }
        internal static bool HasJournal(string path)
        {
            return File.Exists(path+"-journal") || File.Exists(path+"-wal");
        }
        private static Format Inspect(string path)
        {
            // An inaccessible, truncated or orphaned store is never a new book.
            try{
                using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                    var b=new byte[16];
                    if(f.Read(b,0,b.Length)==16 && Encoding.ASCII.GetString(b)=="SQLite format 3\0")return Format.Sqlite;
                    if(f.Length>=100 && HasJournal(path))return Format.Sqlite;
                    f.Position=b[0]==0xef && b[1]==0xbb && b[2]==0xbf?3:0;
                    int c;do{c=f.ReadByte();}while(c==32 || c==10 || c==13 || c==9);
                    if(c=='{')return Format.Legacy;
                }
                throw new MemoryStoreException(path,"header",0,"記憶庫格式不完整或已受損。請保留原檔，並檢查是否有可用的備份。");
            }catch(FileNotFoundException){
                if(HasJournal(path))throw new MemoryStoreException(path,"missing-file",0,"記憶庫缺少必要的紀錄。請保留原檔並核對備份。");
                return Format.Missing;
            }catch(DirectoryNotFoundException){return Format.Missing;}
            catch(MemoryStoreException){throw;}
            catch(UnauthorizedAccessException e){throw new MemoryStoreException(path,"access",0,"無法存取記憶庫。請確認目前的 Windows 帳戶有資料夾讀寫權限。",e);}
            catch(IOException e){throw new MemoryStoreException(path,"file",0,"無法讀寫記憶庫。請確認磁碟可用，並讓檔案保持在本機。",e);}
        }
        private static T Snapshot<T>(string path,string context,int mode,int timeout) where T:class
        {
            using(var main=new MemoryDatabase(path,context,mode,timeout)){
                main.Run("BEGIN");
                var value=main.Read<T>(1);var card=value as TaskCardRecord;
                if(card!=null)card.Journal=main.Read<WorkJournal>(2);
                main.Run("COMMIT");return value;
            }
        }
        internal static T Load<T>(string path,string context) where T:class
        {
            var format=Inspect(path);
            if(format==Format.Missing)return null;
            if(format==Format.Legacy){
                var data=LocalFiles.Read(path);
                if(data==null)throw new MemoryStoreException(path,"legacy",14);
                return Decode<T>(path,data);
            }
            for(int attempt=0;;attempt++){
                try{return Snapshot<T>(path,context,ReadOnly,attempt==0?80:160);}
                catch(MemoryStoreException e){
                    // A read-only handle cannot replay a hot rollback journal. Close
                    // it first. Let SQLite acquire its own locks and undo only the
                    // interrupted transaction. Never CREATE or remove a sidecar here.
                    int primary=e.Code & 255;
                    if(e.Code==776 || e.Code==264 || primary==8 && HasJournal(path))
                        return Snapshot<T>(path,context,ReadWrite,1500);
                    if(attempt==0 && (primary==5 || primary==6 || primary==17))continue;
                    throw;
                }
            }
        }
        internal static void Save(string path,string context,object value)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var format=Inspect(path);
            bool exists=format!=Format.Missing,replace=format!=Format.Sqlite;
            if(format==Format.Legacy){
                if(value is TaskCardRecord){
                    var original=Load<TaskCardRecord>(path,context);
                    if(original==null || original.Job!=context)throw new MemoryStoreException(path,"identity",0,"任務卡識別不符。");
                }else if(Load<PersonalBook>(path,context)==null)throw new MemoryStoreException(path,"legacy",14);
            }
            var fresh=replace?path+"."+Guid.NewGuid().ToString("N")+".tmp":path;
            try{
                using(var main=new MemoryDatabase(fresh,context,replace?ReadWrite|Create:ReadWrite)){
                    main.Run("BEGIN IMMEDIATE");
                    var card=value as TaskCardRecord;var book=card==null?null:card.Journal;
                    if(replace)main.Run("CREATE TABLE books(id INTEGER PRIMARY KEY,content BLOB NOT NULL)");
                    else{
                        // Do not let an autosave silently recreate an incomplete database.
                        main.Run("SELECT 1 FROM books WHERE id=1 AND length(content)>0"+
                            (card==null?"":" AND EXISTS (SELECT 1 FROM books WHERE id=2 AND length(content)>0)"),null,true);
                    }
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
