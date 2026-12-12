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
        internal static bool Requested(string prompt){return WorkspaceDocumentIntent.Requested(prompt);}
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
        internal static string Leaf(string name)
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
                .OrderByDescending(e=>e.Stamp).Select(e=>e.Copy()).ToList();
        }
        internal Dictionary<string,long> NativeSnapshot(string folder)
        {
            var files=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
            var pending=new Queue<string>();pending.Enqueue(RelayFiles.Root(folder));int visited=0;
            try{
                while(pending.Count>0){
                    foreach(var path in Directory.EnumerateFileSystemEntries(pending.Dequeue())){
                        if(++visited>2048)return null;
                        var info=new FileInfo(path);var attributes=info.Attributes;
                        if((attributes&(FileAttributes.ReparsePoint|FileAttributes.Hidden|FileAttributes.System))!=0 || RelayFiles.Excluded(info.Name))continue;
                        if((attributes&FileAttributes.Directory)!=0)pending.Enqueue(path);
                        else if(Supported(path) && info.Length<=8L*1024*1024)files[path]=info.LastWriteTimeUtc.Ticks;
                    }
                }
            }catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}
            return files;
        }
        internal void TrackNative(RelayProject p,string folder,Dictionary<string,long> before,string turn)
        {
            var after=NativeSnapshot(folder);if(before==null || after==null)return;
            lock(store.Gate){
                if(!string.Equals(WorkFolder(Current(p),false),folder,StringComparison.OrdinalIgnoreCase))return;
                var entries=store.Index.Exports.ToList();bool changed=false;
                foreach(var file in after){
                    long old;if(before.TryGetValue(file.Key,out old) && old==file.Value)continue;
                    var known=entries.FirstOrDefault(x=>x.Project==p.Id && x.Job==p.Job && string.Equals(x.Path,file.Key,StringComparison.OrdinalIgnoreCase));
                    if(known!=null && known.Turn==turn)continue;
                    try{
                        var info=new FileInfo(Resolve(file.Key));if(!info.Exists || LocalWorkspacePath.Redirects(info.FullName,info.Attributes))continue;
                        string hash=RelayFiles.Digest(info.FullName);var item=new RelayExport{Project=p.Id,Job=p.Job,Path=info.FullName,Hash=hash,Stamp=info.LastWriteTimeUtc.Ticks,Length=info.Length,Turn=turn,Observed=true,Reviewed=known!=null && known.Reviewed && known.Hash==hash};
                        if(known!=null)entries.Remove(known);entries.Add(item);changed=true;
                        new DocumentEditions(store,p).Capture(item.Path,Author(p,turn),turn);
                    }catch(IOException){}catch(UnauthorizedAccessException){}
                }
                if(!changed)return;
                var previous=store.Index.Exports;store.Index.Exports=entries;try{store.Persist();}catch{store.Index.Exports=previous;throw;}
            }
        }
        private RelayProject Current(RelayProject expected)
        {
            var p=store.Get(expected.Id);
            if(p==null || p.Job!=expected.Job || p.Closed || p.HiddenFromList || store.ResetPending)throw new IOException("這項工作已變更，請重新開啟。");
            return p;
        }
        internal string WorkFolder(RelayProject project,bool create)
        {
            if(project.WorkFolder!=null)return RelayFiles.Root(project.WorkFolder);
            Guid job;if(!Guid.TryParseExact(project.Job,"N",out job))throw new IOException("工作識別碼無效。");
            string parent=RelayFiles.At(store.Home,"work-files");
            if(create)Directory.CreateDirectory(parent);
            if(!Directory.Exists(parent))return Path.Combine(parent,project.Job);
            string folder=RelayFiles.At(parent,project.Job);
            if(create)Directory.CreateDirectory(folder);
            return Directory.Exists(folder)?RelayFiles.Root(folder):folder;
        }
        internal void SetWorkFolder(RelayProject project,string folder)
        {
            folder=RelayFiles.Root(folder);
            lock(store.Gate){var next=Current(project).Copy();next.WorkFolder=folder;next.OutputFolder=folder;store.Put(next);}
        }
        internal void SetFolder(RelayProject project,string folder)
        {
            folder=RelayFiles.Root(folder);
            lock(store.Gate){var next=Current(project).Copy();next.OutputFolder=folder;store.Put(next);}
        }
        internal string Create(RelayProject project,string target,string markdown,string turn,string parent=null)
        {
            if(string.IsNullOrWhiteSpace(markdown))throw new IOException("這則回覆沒有可寫入的內容。");
            return Write(project,target,markdown,turn,false,parent);
        }
        internal string CreateFromAction(RelayProject project,string folder,string json,string turn)
        {
            var data=RelayJson.Decode<Dictionary<string,object>>(json);
            object value,empty;
            if(data==null || !data.TryGetValue("content",out value) || !(value is string) || !data.TryGetValue("blank",out empty) || !(empty is bool))
                throw new IOException("模型沒有提供完整的文件內容。");
            string name=Leaf(RelayJson.Str(data,"name")),body=(string)value;
            if(body.Length>512000 || (bool)empty && body.Length!=0)throw new IOException("文件內容與建立要求不符。");
            if(!string.Equals(WorkFolder(Current(project),false),RelayFiles.Root(folder),StringComparison.OrdinalIgnoreCase))throw new IOException("工作資料夾已變更。");
            string target=Available(folder,name);
            return (bool)empty?CreateBlank(project,target,turn):Create(project,target,body,turn);
        }
        internal string CreateLiteral(RelayProject project,string target,string content,string turn)
        {return Write(project,target,content,turn,true);}
        internal string CreateBlank(RelayProject project,string target,string turn)
        {
            return Write(project,target,string.Empty,turn,true);
        }
        private string Write(RelayProject project,string target,string markdown,string turn,bool literal,string parent=null)
        {
            string full=CheckTarget(target),ext=Path.GetExtension(full).ToLowerInvariant();
            var document=ext==".md"?null:literal?ReplyDocument.Literal(markdown):ReplyDocument.Parse(markdown);
            lock(store.Gate)
            {
                var p=Current(project);CheckTarget(full);
                LocalFiles.Write(full,stream=>{
                    if(document!=null && ext==".docx"){document.WriteWord(stream);return;}
                    using(var writer=new StreamWriter(stream,new UTF8Encoding(false,true),4096,true))writer.Write(ext==".md"?markdown:document.Text.Replace("\n",Environment.NewLine));
                },false,null,p.AutoReview?(Action<string>)(path=>{
                    if(ext==".docx"){
                        var read=RelayFiles.Content(path,true,ext);
                        if(!string.IsNullOrWhiteSpace(document.Text) && string.IsNullOrWhiteSpace(read))throw new IOException("文件審核未通過，未讀到正文。");
                    }else{
                        string expected=ext==".md"?markdown:document.Text.Replace("\n",Environment.NewLine);
                        if(File.ReadAllText(path,new UTF8Encoding(false,true))!=expected)throw new IOException("文件審核未通過，內容與預期不同。");
                    }
                }):null);
                var info=new FileInfo(full);
                var record=new RelayExport{Project=p.Id,Job=p.Job,Turn=turn,Path=full,Hash=RelayFiles.Digest(full),Length=info.Length,Stamp=info.LastWriteTimeUtc.Ticks,Reviewed=p.AutoReview};
                var stale=store.Index.Exports.Where(e=>string.Equals(e.Path,full,StringComparison.OrdinalIgnoreCase)).ToList();
                store.Index.Exports.RemoveAll(e=>stale.Contains(e));store.Index.Exports.Add(record);
                string oldFolder=p.OutputFolder;p.OutputFolder=info.DirectoryName;
                try{store.Persist();}
                catch
                {
                    p.OutputFolder=oldFolder;store.Index.Exports.Remove(record);store.Index.Exports.AddRange(stale);
                    if(RelayFiles.Digest(full)==record.Hash)File.Delete(full);throw;
                }
                new DocumentEditions(store,p).Capture(full,Author(p,turn),turn,parent);
                return full;
            }
        }
        private string Author(RelayProject p,string turn)
        {
            if(turn==null)return "本機";
            var saved=store.Cards.Read(p,false).Turns.LastOrDefault(t=>t.Id==turn);
            return saved==null?"本機":saved.Target+" · "+saved.Phase;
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
