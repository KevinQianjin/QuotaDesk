using System;
using System.IO;

namespace QuotaDesk
{
    // No raw database text, paths, SQL or model content in the error message.
    // The local UI can use FilePath to open the containing directory.
    internal sealed class MemoryStoreException : IOException
    {
        internal readonly int Code;
        internal readonly string FilePath;
        internal readonly string Reason;
        internal readonly string Diagnostic;
        internal bool Personal { get { return Path.GetFileName(FilePath)==PersonalBook.FileName; } }
        internal MemoryStoreException(string file,string operation,int code,string explanation=null,Exception cause=null)
            : base(Describe(code,explanation)+"  ["+Id(operation,code)+"]",cause)
        {
            FilePath=file;Code=code;
            Diagnostic=Id(operation,code);Reason=Describe(code,explanation);
        }
        private static string Id(string operation,int code)
        {
            return (code>0?"SQLite "+code:"QD")+" / "+operation;
        }
        private static string Describe(int code,string explanation)
        {
            if(explanation!=null)return Loc.T(explanation);
            if(code==776 || code==264)return Loc.T("上次儲存中斷。請確認資料夾可寫入，保留旁邊的日誌檔，再重試。");
            switch(code & 255){
                case 5:case 6:return Loc.T("記憶庫正在使用中。請稍後重試。");
                case 3:case 8:case 14:case 23:return Loc.T("無法存取記憶庫。請確認目前的 Windows 帳戶有資料夾讀寫權限。");
                case 10:return Loc.T("無法讀寫記憶庫。請確認磁碟可用，並讓檔案保持在本機。");
                case 11:case 26:return Loc.T("記憶庫格式不完整或已受損。請保留原檔，並檢查是否有可用的備份。");
                case 13:return Loc.T("磁碟空間不足。請先騰出空間再重試。");
                case 1:case 17:return Loc.T("記憶庫結構與目前版本不符。請保留原檔並核對備份。");
                default:return Loc.T("無法開啟本機記憶庫。");
            }
        }
    }
}
