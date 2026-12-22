using System;
using System.IO;
using System.Text;
using System.Threading;

namespace QuotaDesk
{
    // SQLite's normal read-only WAL transaction can still change a shared reader mark.
    // This reader never opens the shared index and never hands SQLite the live filename.
    // See https://www.sqlite.org/fileformat2.html#walformat and sqlite3_deserialize().
    internal sealed class SummarySnapshotFailure : Exception
    {
        internal SummarySnapshotFailure(string text):base(text){}
    }

    internal static class SummaryWal
    {
        const int MaxDb=32*1024*1024,MaxWal=8*1024*1024;
        const string Busy="記錄正在變動，請稍後重試";
        const string Large="超出記憶體檢查上限，已略過摘要";
        const string Invalid="無法確認 WAL 格式或完整性，已略過";
        static uint Word(byte[] b,int pos,bool little=false)
        {
            return little?(uint)(b[pos] | b[pos+1]<<8 | b[pos+2]<<16 | b[pos+3]<<24):
                (uint)(b[pos]<<24 | b[pos+1]<<16 | b[pos+2]<<8 | b[pos+3]);
        }
        static void Checksum(byte[] b,int start,int length,bool little,ref uint s0,ref uint s1)
        {
            unchecked{
                for(int pos=start;pos<start+length;pos+=8){
                    s0+=Word(b,pos,little)+s1;
                    s1+=Word(b,pos+4,little)+s0;
                }
            }
        }
        static FileStream Reader(string name)
        {
            return new FileStream(name,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,65536,FileOptions.SequentialScan);
        }
        static void Read(FileStream f,byte[] target,int count,CancellationToken ct)
        {
            f.Position=0;
            int pos=0;
            while(pos<count){
                ct.ThrowIfCancellationRequested();
                int n=f.Read(target,pos,Math.Min(count-pos,1024*256));
                if(n<=0)throw new SummarySnapshotFailure(Busy);
                pos+=n;
            }
        }
        static void RequireHeader(FileStream f,byte[] bytes,int n,CancellationToken ct)
        {
            var check=new byte[n];Read(f,check,n,ct);
            for(int i=0;i<n;i++)if(check[i]!=bytes[i])throw new SummarySnapshotFailure(Busy);
        }
        static void Commit(byte[] wal,int pageSize,CancellationToken ct,out int end,out int size)
        {
            end=0;size=0;
            if(wal.Length==0)return;
            if(wal.Length<32)throw new SummarySnapshotFailure(Busy);
            uint sig=Word(wal,0);
            if((sig!=0x377f0682 && sig!=0x377f0683) || Word(wal,4)!=3007000 || Word(wal,8)!=pageSize)
                throw new SummarySnapshotFailure(Invalid);
            bool little=(sig&1)==0;
            uint s0=0,s1=0;
            Checksum(wal,0,24,little,ref s0,ref s1);
            if(s0!=Word(wal,24) || s1!=Word(wal,28))throw new SummarySnapshotFailure(Invalid);
            int frame=pageSize+24;
            for(int p=32;p+frame<=wal.Length;p+=frame){
                ct.ThrowIfCancellationRequested();
                // After WAL reuse, older pages beyond the end have a different salt.
                if(Word(wal,p+8)!=Word(wal,16) || Word(wal,p+12)!=Word(wal,20))break;
                if(Word(wal,p)==0)throw new SummarySnapshotFailure(Invalid);
                Checksum(wal,p,8,little,ref s0,ref s1);
                Checksum(wal,p+24,pageSize,little,ref s0,ref s1);
                if(s0!=Word(wal,p+16) || s1!=Word(wal,p+20))throw new SummarySnapshotFailure(Invalid);
                uint committed=Word(wal,p+4);
                if(committed==0)continue;
                if(committed>MaxDb/pageSize)throw new SummarySnapshotFailure(Large);
                size=(int)committed*pageSize;
                end=p+frame;
            }
        }
        internal static byte[] ReadSnapshot(string path,CancellationToken ct)
        {
            string side=path+"-wal";
            var lastBase=File.GetLastWriteTimeUtc(path);
            var lastWal=File.GetLastWriteTimeUtc(side);
            using(var f=Reader(path))
            using(var w=Reader(side)){
                long original=f.Length,tail=w.Length;
                if(original>MaxDb || tail>MaxWal)throw new SummarySnapshotFailure(Large);
                if(original<100)throw new SummarySnapshotFailure(Invalid);
                var header=new byte[100];
                Read(f,header,header.Length,ct);
                if(Encoding.ASCII.GetString(header,0,16)!="SQLite format 3\0")throw new SummarySnapshotFailure(Invalid);
                int page=header[16]*256+header[17];
                if(page==1)page=65536;
                if(page<512 || page>65536 || (page&(page-1))!=0 || original%page!=0)throw new SummarySnapshotFailure(Invalid);
                var wal=new byte[(int)tail];
                byte[] image=null;
                bool ok=false;
                try{
                    Read(w,wal,wal.Length,ct);
                    int end,size;
                    Commit(wal,page,ct,out end,out size);
                    if(end==0)size=(int)original;
                    image=new byte[size];
                    Read(f,image,Math.Min((int)original,size),ct);
                    var filled=new bool[size/page];
                    for(int p=32;p<end;p+=page+24){
                        ct.ThrowIfCancellationRequested();
                        uint pageNumber=Word(wal,p);
                        if(pageNumber>filled.Length)continue; // Page discarded by a later committed truncate.
                        int index=(int)pageNumber-1;
                        Buffer.BlockCopy(wal,p+24,image,index*page,page);
                        filled[index]=true;
                    }
                    for(int index=(int)(original/page);index<filled.Length;index++)
                        if(!filled[index])throw new SummarySnapshotFailure(Invalid);
                    RequireHeader(f,header,header.Length,ct);
                    if(wal.Length!=0)RequireHeader(w,wal,32,ct);
                    if(f.Length!=original || w.Length!=tail || !File.Exists(path) || !File.Exists(side) ||
                        File.GetLastWriteTimeUtc(path)!=lastBase || File.GetLastWriteTimeUtc(side)!=lastWal ||
                        File.Exists(path+"-journal"))throw new SummarySnapshotFailure(Busy);
                    if(Encoding.ASCII.GetString(image,0,16)!="SQLite format 3\0" ||
                        image[16]!=header[16] || image[17]!=header[17] ||
                        image[18]!=2 || image[19]!=2)throw new SummarySnapshotFailure(Invalid);
                    // Only the private database image uses rollback-format flags. SQLite's
                    // deserialize API cannot open a WAL-format database directly.
                    image[18]=image[19]=1;
                    ok=true;
                    return image;
                }finally{
                    Array.Clear(wal,0,wal.Length);
                    if(!ok && image!=null)Array.Clear(image,0,image.Length);
                }
            }
        }
    }
}
