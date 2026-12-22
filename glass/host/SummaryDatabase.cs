using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

using System.Linq;
using System.Collections.Generic;
using Row=QuotaDesk.InspectorMatch.Record;

namespace QuotaDesk
{
    // Windows' bundled SQLite. No create, write, attach or extension-loading API.
    internal abstract class SummaryDatabase
    {
        const string Library="winsqlite3.dll";
        const int ReadOnly=1,UriFlag=64,RowCode=100,Done=101;
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Interrupt(IntPtr unused);
        [DllImport(Library,CallingConvention=CallingConvention.Cdecl,ExactSpelling=true)]
        static extern int sqlite3_open_v2(byte[] name,out IntPtr db,int flags,IntPtr vfs);
        [DllImport(Library,CallingConvention=CallingConvention.Cdecl,ExactSpelling=true)]
        static extern int sqlite3_db_readonly(IntPtr db,byte[] name);
        [DllImport(Library,CallingConvention=CallingConvention.Cdecl,ExactSpelling=true)]
        static extern int sqlite3_deserialize(IntPtr db,byte[] schema,IntPtr data,long size,long capacity,uint flags);
        [DllImport(Library,CallingConvention=CallingConvention.Cdecl,ExactSpelling=true)]
        static extern int sqlite3_prepare_v2(IntPtr db,byte[] query,int length,out IntPtr statement,IntPtr tail);
        [DllImport(Library,CallingConvention=CallingConvention.Cdecl,ExactSpelling=true)]
        static extern int sqlite3_step(IntPtr statement);
        [DllImport(Library,CallingConvention=CallingConvention.Cdecl,ExactSpelling=true)]
        static extern IntPtr sqlite3_column_text(IntPtr statement,int index);
        [DllImport(Library,CallingConvention=CallingConvention.Cdecl,ExactSpelling=true)]
        static extern int sqlite3_column_bytes(IntPtr statement,int index);
        [DllImport(Library,CallingConvention=CallingConvention.Cdecl,ExactSpelling=true)]
        static extern int sqlite3_finalize(IntPtr statement);
        [DllImport(Library,CallingConvention=CallingConvention.Cdecl,ExactSpelling=true)]
        static extern int sqlite3_close(IntPtr db);
        [DllImport(Library,CallingConvention=CallingConvention.Cdecl,ExactSpelling=true)]
        static extern void sqlite3_progress_handler(IntPtr db,int instructions,Interrupt callback,IntPtr arg);
        IntPtr db;
        protected readonly CancellationToken token;
        readonly Stopwatch clock=new Stopwatch();
        protected SummaryDatabase(CancellationToken cancel){token=cancel;}
        int Stop(IntPtr ignored){return token.IsCancellationRequested || clock.ElapsedMilliseconds>=1200?1:0;}
        protected static string Col(IntPtr s,int i,int cap)
        {
            IntPtr p=sqlite3_column_text(s,i);
            int length=sqlite3_column_bytes(s,i);
            if(p==IntPtr.Zero || length<=0 || length>cap)return null;
            var b=new byte[length];Marshal.Copy(p,b,0,length);return Encoding.UTF8.GetString(b);
        }
        void Check(int code)
        {
            if(code==0 || code==Done)return;
            token.ThrowIfCancellationRequested();
            throw new InvalidDataException();
        }
        protected void Query(string sql,Action<IntPtr> read=null)
        {
            token.ThrowIfCancellationRequested();
            IntPtr s=IntPtr.Zero;
            try{
                Check(sqlite3_prepare_v2(db,Encoding.UTF8.GetBytes(sql+"\0"),-1,out s,IntPtr.Zero));
                int rc;
                while((rc=sqlite3_step(s))==RowCode){
                    token.ThrowIfCancellationRequested();
                    if(read!=null)read(s);
                }
                Check(rc);
            }finally{if(s!=IntPtr.Zero)sqlite3_finalize(s);}
        }

        protected HashSet<string> Columns(string table){
            bool ok=false;
            Query("SELECT 1 FROM sqlite_master WHERE type='table' AND name='"+table+"' AND rootpage>0",st=>ok=true);
            var set=new HashSet<string>();
            if(ok)Query("PRAGMA table_info("+table+")",st=>set.Add(Col(st,1,96)));
            return set;
        }
        protected static string Pick(HashSet<string> cols,params string[] names){
            return names.FirstOrDefault(cols.Contains)??"NULL";
        }
        internal static string SafeLabel(string s,int limit){
            if(String.IsNullOrWhiteSpace(s) || s.IndexOf("sk-",StringComparison.OrdinalIgnoreCase)>=0)return null;
            var text=new string(s.Trim().Where(c=>!Char.IsControl(c) && !(c>=0x202a && c<=0x202e) && !(c>=0x2066 && c<=0x2069)).Take(limit).ToArray());
            if(text.Length>0 && Char.IsHighSurrogate(text[text.Length-1]))text=text.Substring(0,text.Length-1);
            return text.Length==0?null:text;
        }
        protected abstract int Project(Row[] rows);
        protected string Inspect(string path,Row[] rows)
        {
            var guard=new Interrupt(Stop);
            byte[] image=null;
            GCHandle pinned=new GCHandle();
            try{
                token.ThrowIfCancellationRequested();
                InspectorHook.RequireSafe(path);
                if(new FileInfo(path).Length>32*1024*1024)return "limited";
                if((File.GetAttributes(path)&FileAttributes.Directory)!=0)return "unavailable";
                foreach(string suffix in new[]{"-wal","-shm","-journal"})InspectorHook.RequireSafe(path+suffix);
                bool wal=File.Exists(path+"-wal"),shm=File.Exists(path+"-shm");
                if(wal!=shm || File.Exists(path+"-journal"))return "unavailable";
                // Closed: use an immutable read-only URI. Live: only pass a private image.
                string name=wal?":memory:":new Uri(path).AbsoluteUri+"?immutable=1&mode=ro";
                if(wal)image=SummaryWal.ReadSnapshot(path,token);
                Check(sqlite3_open_v2(Encoding.UTF8.GetBytes(name+"\0"),out db,ReadOnly|(wal?0:UriFlag),IntPtr.Zero));
                if(!wal && sqlite3_db_readonly(db,Encoding.ASCII.GetBytes("main\0"))!=1)return "unavailable";
                if(wal){
                    const uint DeserializeReadOnly=4;
                    pinned=GCHandle.Alloc(image,GCHandleType.Pinned);
                    Check(sqlite3_deserialize(db,Encoding.ASCII.GetBytes("main\0"),pinned.AddrOfPinnedObject(),
                        image.Length,image.Length,DeserializeReadOnly));
                }
                clock.Start();
                sqlite3_progress_handler(db,1000,guard,IntPtr.Zero);
                Query("PRAGMA query_only=ON");
                bool queryOnly=false;
                Query("PRAGMA query_only",s=>queryOnly=Col(s,0,8)=="1");
                if(!queryOnly)return "unavailable";
                Query("PRAGMA trusted_schema=OFF");
                Query("PRAGMA temp_store=MEMORY");
                Query("BEGIN");
                return Project(rows)>0?"ready":"empty";
            }
            finally{
                if(db!=IntPtr.Zero)sqlite3_close(db);
                if(pinned.IsAllocated)pinned.Free();
                if(image!=null)Array.Clear(image,0,image.Length);
                db=IntPtr.Zero;GC.KeepAlive(guard);
            }
        }
    }
}
