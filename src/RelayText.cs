using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace QuotaDesk
{
    internal static class RelayText
    {
        private static readonly string[] binaries={".pdf",".doc",".xls",".xlsx",".ppt",".pptx",".zip",".7z",".rar",".exe",".dll",".png",".jpg",".jpeg",".gif",".webp",".mp4",".mp3",".db",".ico"};
        private static readonly Encoding[] unicode={new UTF32Encoding(false,true,true),new UTF32Encoding(true,true,true),
            new UTF8Encoding(true,true),new UnicodeEncoding(false,true,true),new UnicodeEncoding(true,true,true)};

        internal static string Read(string path,out Encoding encoding,out bool bom)
        {
            string name=Path.GetFileName(path);
            if(binaries.Contains(Path.GetExtension(path),StringComparer.OrdinalIgnoreCase))
                throw new IOException(name+" 是其他格式，目前可交接文字檔與 Word .docx。");
            if(new FileInfo(path).Length>384*1024)throw new IOException(name+" 超過單檔 384 KB 的文字上限。");
            var bytes=File.ReadAllBytes(path);
            encoding=unicode.FirstOrDefault(e=>bytes.Take(e.GetPreamble().Length).SequenceEqual(e.GetPreamble()));
            bom=encoding!=null;
            int offset=bom?encoding.GetPreamble().Length:0;
            if(!bom)encoding=RelayJson.Utf8;
            string text;
            try {text=encoding.GetString(bytes,offset,bytes.Length-offset);}
            catch(DecoderFallbackException)
            {
                if(bom)throw new IOException(name+" 的文字編碼不完整，此檔可略過。");
                // Trust the local Chinese code page when available; elsewhere accept only an unambiguous round trip.
                int local=CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
                var choices=new[]{950,936,54936}.Where(n=>local!=950 && local!=936 || n==local).ToArray();
                text=null;
                foreach(int page in choices)
                {
                    try
                    {
                        var legacy=Encoding.GetEncoding(page,EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback);
                        string decoded=legacy.GetString(bytes);
                        if(!bytes.SequenceEqual(legacy.GetBytes(decoded)) || !decoded.Any(ch=>ch>=0x3400 && ch<=0x9fff))continue;
                        if(text!=null && text!=decoded){text=null;break;}
                        if(text==null){text=decoded;encoding=legacy;}
                    }
                    catch(ArgumentException){} catch(NotSupportedException){}
                }
                if(text==null)throw new IOException(name+" 的文字編碼無法確定，已略過。可將文字貼入進度，或另存 UTF-8 副本。");
            }
            if(text.Any(c=>char.IsControl(c) && c!='\n' && c!='\r' && c!='\t' && c!='\f'))
                throw new IOException(name+" 含有二進位資料，目前可交接文字檔與 Word .docx。");
            return text;
        }
        internal static void Write(string path,string text)
        {
            Encoding encoding=RelayJson.Utf8;
            bool bom=false;
            if(File.Exists(path))Read(path,out encoding,out bom);
            byte[] bytes;
            try {bytes=encoding.GetBytes(text);}
            catch(EncoderFallbackException){throw new IOException(Path.GetFileName(path)+" 的原始編碼無法表示修訂文字，請另存 UTF-8 副本後再交接。");}
            LocalFiles.Write(path,s=>{
                if(bom){var prefix=encoding.GetPreamble();s.Write(prefix,0,prefix.Length);}
                s.Write(bytes,0,bytes.Length);
            });
        }
    }
}
