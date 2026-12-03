using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace QuotaDesk
{
    // File targets are selected locally. A provider supplies document contents, never a filesystem command or destination.
    internal sealed class WorkspaceDocuments
    {
        private readonly RelayStore store;
        internal WorkspaceDocuments(RelayStore data){store=data;}
        private static readonly Regex create=new Regex(@"(?:建立|創建|创建|產生|產出|生成|製作|制作|寫成|写成|存成|存為|另存|儲存|保存|匯出|導出|输出|輸出|做成|打包|新建|\b(?:create|generate|save|export|write)\b)",RegexOptions.IgnoreCase);
        private static readonly Regex format=new Regex(@"(?:\.docx\b|(?<![a-z])word(?![a-z])|\.md\b|markdown|\.txt\b|純文字|纯文本)",RegexOptions.IgnoreCase);
        internal static bool Requested(string prompt)
        {
            var value=(prompt??"").Trim();
            return value.Length<=6000 && create.IsMatch(value) && format.IsMatch(value) &&
                !Regex.IsMatch(value,@"^(?:如何|怎[麼么樣样]|為什麼|为什么|how (?:do|can|to)|why )",RegexOptions.IgnoreCase);
        }
        internal static string Suggested(string prompt,string fallback)
        {
            string text=(prompt??"").Trim();
            string ext=Regex.IsMatch(text,@"\.md\b|markdown",RegexOptions.IgnoreCase)?".md":
                Regex.IsMatch(text,@"\.txt\b|純文字|纯文本",RegexOptions.IgnoreCase)?".txt":".docx";
            var name=Regex.Match(text,@"[「『“""]([^「」『』“”""\r\n]{1,100}?)[」』”""](?:\s*(\.(?:docx|md|txt))\b)?",RegexOptions.IgnoreCase);
            string stem=null;
            if(name.Success){stem=name.Groups[1].Value;if(name.Groups[2].Success)ext=name.Groups[2].Value.ToLowerInvariant();}
            if(stem==null)
            {
                name=Regex.Match(text,@"(?:名(?:為|为|叫)|取名|命名(?:為|为)?|檔名|文件名|叫做|named?|called)\s*[：:為为]?\s*([^，。！？,;；\r\n]{1,90})",RegexOptions.IgnoreCase);
                if(name.Success)stem=name.Groups[1].Value;
            }
            if(stem==null)
            {
                name=Regex.Match(text,@"(?:建立|創建|创建|生成|存成|另存為)\s*([^\s，。！？/\\:]{1,72}\.(?:docx|md|txt))(?=$|[^a-z0-9])",RegexOptions.IgnoreCase);
                if(name.Success)stem=name.Groups[1].Value;
            }
            if(stem==null)
            {
                name=Regex.Match(text,@"(?:^|[\s：:])([^\s，。！？/\\:]{1,72}\.(?:docx|md|txt))\b",RegexOptions.IgnoreCase);
                if(name.Success)stem=name.Groups[1].Value;
            }
            stem=stem??fallback??"工作文件";
            if(Supported(stem)){int dot=stem.LastIndexOf('.');ext=stem.Substring(dot).ToLowerInvariant();stem=stem.Substring(0,dot);}
            stem=Regex.Replace(stem,@"[\\/:*?""<>|\p{Cc}]"," ").Trim(' ','.','。');
            stem=RelayJson.Short(stem,70).TrimEnd(' ','.');
            try{return Leaf(stem+ext);}catch(IOException){return "工作文件"+ext;}
        }
        internal static bool Supported(string path)
        {
            return path!=null && (path.EndsWith(".docx",StringComparison.OrdinalIgnoreCase) || path.EndsWith(".md",StringComparison.OrdinalIgnoreCase) || path.EndsWith(".txt",StringComparison.OrdinalIgnoreCase));
        }
        private static string Leaf(string name)
        {
            if(string.IsNullOrWhiteSpace(name) || name.Length>180 || name.IndexOfAny(new[]{'/','\\'})>=0 || !Supported(name) ||
                string.IsNullOrWhiteSpace(Path.GetFileNameWithoutExtension(name)))throw new IOException("請使用 Word、Markdown 或 TXT 文件名稱。");
            return RelayFiles.Relative(name);
        }
        internal static string Resolve(string full)
        {
            if(string.IsNullOrEmpty(full) || !Path.IsPathRooted(full))throw new IOException("請先選擇本機文件位置。");
            string clean=RelayFiles.At(Path.GetDirectoryName(full),Leaf(Path.GetFileName(full)));
            if(!string.Equals(clean,full,StringComparison.OrdinalIgnoreCase))throw new IOException("請選擇完整的本機文件路徑。");
            return clean;
        }
        internal static string Available(string folder,string file)
        {
            folder=RelayFiles.Root(folder);string leaf=Leaf(file),path=RelayFiles.At(folder,leaf);
            for(int n=2;File.Exists(path) || Directory.Exists(path);n++)
                path=RelayFiles.At(folder,Path.GetFileNameWithoutExtension(leaf)+" ("+n+")"+Path.GetExtension(leaf));
            return path;
        }
        internal static string CheckTarget(string file)
        {
            string full=Resolve(file);
            if(File.Exists(full) || Directory.Exists(full))throw new IOException("同名文件已存在，請選另一個名稱。");
            return full;
        }
        internal List<RelayExport> List(RelayProject project)
        {
            lock(store.Gate)return store.Index.Exports.Where(e=>e.Project==project.Id && e.Job==project.Job && Supported(e.Path))
                .OrderByDescending(e=>e.Stamp).Select(e=>RelayJson.Decode<RelayExport>(RelayJson.Encode(e))).ToList();
        }
        private RelayProject Current(RelayProject expected)
        {
            var p=store.Get(expected.Id);
            if(p==null || p.Job!=expected.Job || p.Closed || p.HiddenFromList || store.ResetPending)throw new IOException("這項工作已變更，請重新開啟。");
            return p;
        }
        internal void SetFolder(RelayProject project,string folder)
        {
            folder=RelayFiles.Root(folder);
            lock(store.Gate){var next=Current(project).Copy();next.OutputFolder=folder;store.Put(next);}
        }
        internal string Create(RelayProject project,string target,string markdown,string turn)
        {
            if(string.IsNullOrWhiteSpace(markdown))throw new IOException("這則回覆沒有可寫入的內容。");
            string full=CheckTarget(target),ext=Path.GetExtension(full).ToLowerInvariant();
            var document=ext==".md"?null:ReplyDocument.Parse(markdown);
            lock(store.Gate)
            {
                var p=Current(project);CheckTarget(full);
                LocalFiles.Write(full,stream=>{
                    if(document!=null && ext==".docx"){document.WriteWord(stream);return;}
                    using(var writer=new StreamWriter(stream,new UTF8Encoding(false,true),4096,true))writer.Write(ext==".md"?markdown:document.Text.Replace("\n",Environment.NewLine));
                },false);
                var info=new FileInfo(full);
                var record=new RelayExport{Project=p.Id,Job=p.Job,Turn=turn,Path=full,Hash=RelayFiles.Digest(full),Length=info.Length,Stamp=info.LastWriteTimeUtc.Ticks};
                var stale=store.Index.Exports.Where(e=>string.Equals(e.Path,full,StringComparison.OrdinalIgnoreCase)).ToList();
                store.Index.Exports.RemoveAll(e=>stale.Contains(e));store.Index.Exports.Add(record);
                string oldFolder=p.OutputFolder;p.OutputFolder=info.DirectoryName;
                try{store.Persist();}
                catch
                {
                    p.OutputFolder=oldFolder;store.Index.Exports.Remove(record);store.Index.Exports.AddRange(stale);
                    if(RelayFiles.Digest(full)==record.Hash)File.Delete(full);throw;
                }
                return full;
            }
        }
        private RelayExport Match(RelayProject p,string path)
        {
            Current(p);
            var item=store.Index.Exports.FirstOrDefault(e=>e.Project==p.Id && e.Job==p.Job && string.Equals(path,e.Path,StringComparison.OrdinalIgnoreCase));
            if(item==null)throw new IOException("這份文件已不在工作清單。");
            return item;
        }
        internal string PathFor(RelayProject p,string file)
        {
            lock(store.Gate)
            {
                string path=Resolve(Match(p,file).Path);
                if(!File.Exists(path))throw new IOException("原位置找不到這份文件，可能已在檔案總管移動或刪除。");
                return path;
            }
        }
        private List<Tuple<int,RelayProject,RelayProject>> ChangedReferences(string oldPath,string newPath)
        {
            var changes=new List<Tuple<int,RelayProject,RelayProject>>();
            for(int i=0;i<store.Index.Projects.Count;i++)
            {
                var p=store.Index.Projects[i];if(p.Closed || string.IsNullOrEmpty(p.Root))continue;
                string source=(p.Files??new string[0]).FirstOrDefault(rel=>string.Equals(
                    Path.GetFullPath(Path.Combine(p.Root,rel.Replace('/',Path.DirectorySeparatorChar))),oldPath,StringComparison.OrdinalIgnoreCase));
                if(source==null)continue;
                if(p.Draft!=null)throw new IOException("「"+p.Name+"」還有使用這份文件的草稿，請先處理草稿。");
                var next=p.Copy();string dest=newPath==null?null:RelayFiles.Relative(newPath.Substring(Path.GetFullPath(p.Root).TrimEnd(Path.DirectorySeparatorChar).Length+1));
                next.Files=next.Files.Select(f=>f==source?dest:f).Where(f=>f!=null).ToArray();
                string version;
                if(next.FileVersions.TryGetValue(source,out version)){next.FileVersions.Remove(source);if(dest!=null)next.FileVersions[dest]=version;}
                changes.Add(Tuple.Create(i,p,next));
            }
            return changes;
        }
        private void UpdateReferences(List<Tuple<int,RelayProject,RelayProject>> changes,bool restore)
        {foreach(var change in changes)store.Index.Projects[change.Item1]=restore?change.Item2:change.Item3;}

        internal string Rename(RelayProject p,string file,string name)
        {
            lock(store.Gate)
            {
                var item=Match(p,file);string old=PathFor(p,file),ext=Path.GetExtension(old);
                string stem=(name??"").Trim();
                if(!stem.EndsWith(ext,StringComparison.OrdinalIgnoreCase))stem+=ext;
                string path=RelayFiles.At(Path.GetDirectoryName(old),Leaf(stem));
                if(path==old)return old;
                var changes=ChangedReferences(old,path);
                var stale=store.Index.Exports.Where(e=>e!=item && string.Equals(e.Path,path,StringComparison.OrdinalIgnoreCase)).ToList();
                if(string.Equals(path,old,StringComparison.OrdinalIgnoreCase))
                {
                    string temp=Path.Combine(Path.GetDirectoryName(old),".quotadesk-rename-"+Guid.NewGuid().ToString("N"));
                    File.Move(old,temp);try{File.Move(temp,path);}catch{File.Move(temp,old);throw;}
                }
                else{CheckTarget(path);File.Move(old,path);}
                item.Path=path;UpdateReferences(changes,false);store.Index.Exports.RemoveAll(e=>stale.Contains(e));
                try{store.Persist();}catch{item.Path=old;UpdateReferences(changes,true);store.Index.Exports.AddRange(stale);File.Move(path,old);throw;}
                return path;
            }
        }
        internal void Delete(RelayProject p,string file,string reviewedHash,Action<string> recycle)
        {
            lock(store.Gate)
            {
                var item=Match(p,file);string path=Resolve(file);
                if(RelayFiles.Digest(path)!=reviewedHash)throw new IOException("文件已變更，請重新檢視後再刪除。");
                var changes=ChangedReferences(path,null);
                if(File.Exists(path))recycle(path);
                UpdateReferences(changes,false);store.Index.Exports.Remove(item);
                try{store.Persist();}catch{UpdateReferences(changes,true);store.Index.Exports.Add(item);throw;}
            }
        }
        internal static void Reveal(string file)
        {
            string path=Resolve(file);
            using(Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"/select,\""+path+"\""){UseShellExecute=false})){}
        }
        internal static void Open(string path)
        {using(Process.Start(new ProcessStartInfo(Resolve(path)){UseShellExecute=true})){}}
        internal static void OpenFolder(string folder)
        {using(Process.Start(new ProcessStartInfo(RelayFiles.Root(folder)){UseShellExecute=true})){}}

        [ComImport,Guid("3AD05575-8857-4850-9277-11B85BDB8E09")]
        private sealed class ShellFileOperation { }
        [ComImport,Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileOperation
        {
            void Advise(IntPtr sink,out uint cookie);void Unadvise(uint cookie);void SetOperationFlags(uint flags);
            void SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)]string value);void SetProgressDialog(IntPtr dialog);
            void SetProperties(IntPtr props);void SetOwnerWindow(IntPtr owner);
            void ApplyPropertiesToItem(IntPtr item);void ApplyPropertiesToItems(IntPtr items);
            void RenameItem(IntPtr item,IntPtr name,IntPtr sink);void RenameItems(IntPtr items,IntPtr name);
            void MoveItem(IntPtr item,IntPtr dir,IntPtr name,IntPtr sink);void MoveItems(IntPtr items,IntPtr dir);
            void CopyItem(IntPtr item,IntPtr dir,IntPtr name,IntPtr sink);void CopyItems(IntPtr items,IntPtr dir);
            void DeleteItem(IntPtr item,IntPtr sink);void DeleteItems(IntPtr items);
            void NewItem(IntPtr dest,uint attrs,IntPtr name,IntPtr template,IntPtr sink);
            void PerformOperations();void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)]out bool aborted);
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,PreserveSig=false)]
        private static extern void SHCreateItemFromParsingName(string path,IntPtr bind,ref Guid iid,out IntPtr item);
        internal static void Recycle(string file)
        {
            string path=Resolve(file);Guid itemId=new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");
            IFileOperation operation=null;IntPtr item=IntPtr.Zero;
            try
            {
                SHCreateItemFromParsingName(path,IntPtr.Zero,ref itemId,out item);
                operation=(IFileOperation)(object)new ShellFileOperation();
                // FOFX_RECYCLEONDELETE explicitly selects the Windows recycle operation.
                operation.SetOperationFlags(0x00080000|0x0040|0x0010|0x0400|0x0004);
                operation.DeleteItem(item,IntPtr.Zero);operation.PerformOperations();
                bool aborted;operation.GetAnyOperationsAborted(out aborted);
                if(aborted || File.Exists(path))throw new IOException("Windows 未能將文件移至資源回收筒。");
            }
            finally{if(item!=IntPtr.Zero)Marshal.Release(item);if(operation!=null)Marshal.ReleaseComObject(operation);}
        }
    }
}
