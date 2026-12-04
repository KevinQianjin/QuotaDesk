using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;

namespace QuotaDesk
{
    internal sealed class RelayDraft
    {
        public string Project, Job, Folder, Summary, Verification, FlowId;
        public bool Verified, Applied;
        public string Transaction;
        public Dictionary<string,string> Before=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string,string> After=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string,string> Checks=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        public List<string> Applying;
    }

    internal static class RelayFiles
    {
        private static readonly HashSet<string> ignores=new HashSet<string>(new[]{".git",".svn",".hg","node_modules",".venv","venv","__pycache__","bin","obj",".vs",".next","target"},StringComparer.OrdinalIgnoreCase);
        private static readonly Regex secret=new Regex(@"-----BEGIN [^\r\n]*PRIVATE KEY-----|\b(?:sk-[A-Za-z0-9_-]{16,}|gh[pousr]_[A-Za-z0-9_]{20,}|github_pat_[A-Za-z0-9_]+|AKIA[A-Z0-9]{16})",RegexOptions.CultureInvariant);
        private static readonly Regex assignment=new Regex(@"(?im)\b(?:api[_-]?key|access[_-]?token|client[_-]?secret|password)\b[""']?\s*[:=]\s*[""'][^""'\r\n]{8,}[""']|(?i:\bBearer\s+[A-Za-z0-9/_.=+-]{16,})",RegexOptions.CultureInvariant);
        internal static bool HasCredential(string value) { return secret.IsMatch(value) || assignment.IsMatch(value); }
        internal static string Scrub(string value) { return assignment.Replace(secret.Replace(value??"","[已遮蔽憑證]"),"[已遮蔽憑證]"); }
        internal static bool Excluded(string name)
        {
            string n=name.ToLowerInvariant();
            return ignores.Contains(name) || n.StartsWith(".env") || n==".quotadesk-owner" || n.StartsWith(".quotadesk-verify-") || n==".npmrc" || n==".pypirc" || n==".aws" || n==".ssh" ||
                n==".codex" || n==".gemini" || n.StartsWith("id_rsa") || n.StartsWith("id_ed25519") ||
                n.Contains("credential") || n.Contains("secret") || n.EndsWith(".pfx") || n.EndsWith(".p12") || n.EndsWith(".pem") || n.EndsWith(".key");
        }
        internal static string Root(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir) || !Path.IsPathRooted(dir)) throw new IOException("請選擇完整的本機資料夾路徑。");
            string path=Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            if (path.Length<2 || !Directory.Exists(path) || path==Path.GetPathRoot(path).TrimEnd(Path.DirectorySeparatorChar) || path.StartsWith(@"\\"))
                throw new IOException("請選擇實際的本機專案資料夾。");
            for (var d=new DirectoryInfo(path); d!=null; d=d.Parent)
                if(LocalWorkspacePath.Redirects(d.FullName,d.Attributes))throw new IOException("請選擇實際資料夾，路徑含有轉接點。");
            return path;
        }
        internal static string Relative(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length>1000) throw new IOException("檔案名稱無效。");
            string[] parts=value.Replace('\\','/').Split('/');
            foreach (var p in parts)
                if (p=="" || p=="." || p==".." || p.EndsWith(".") || p.EndsWith(" ") || Excluded(p) ||
                    p.IndexOfAny("<>:\"|?*".ToCharArray())>=0 || p.Any(char.IsControl) ||
                    Regex.IsMatch(p,@"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)",RegexOptions.IgnoreCase))
                    throw new IOException("路徑不在允許範圍內。");
            return string.Join("/",parts);
        }
        internal static string At(string root,string name)
        {
            string path=Root(root);
            foreach (var part in Relative(name).Split('/'))
            {
                path=Path.Combine(path,part);
                if ((File.Exists(path)||Directory.Exists(path)) && LocalWorkspacePath.Redirects(path,File.GetAttributes(path)))
                    throw new IOException("工作檔包含轉接點。");
            }
            return path;
        }
        internal static string Digest(string path)
        {
            if (!File.Exists(path)) return "-";
            using (var s=File.OpenRead(path))
            using (var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(s)).Replace("-","").ToLowerInvariant();
        }
        private static XmlDocument WordXml(ZipArchive z)
        {
            var e=z.GetEntry("word/document.xml");
            if (e==null || e.Length>3*1024*1024) throw new IOException("Word 文件內容過大或不完整。");
            using (var s=e.Open())
            using (var reader=XmlReader.Create(s,new XmlReaderSettings { XmlResolver=null,DtdProcessing=DtdProcessing.Prohibit, MaxCharactersInDocument=3*1024*1024 }))
            {
                var doc=new XmlDocument { XmlResolver=null, PreserveWhitespace=true }; doc.Load(reader); return doc;
            }
        }
        private static XmlNode[] Paragraphs(XmlDocument doc)
        {
            return doc.GetElementsByTagName("p","http://schemas.openxmlformats.org/wordprocessingml/2006/main").Cast<XmlNode>().ToArray();
        }
        private static XmlNode[] Runs(XmlNode p)
        {
            return ((XmlElement)p).GetElementsByTagName("t","http://schemas.openxmlformats.org/wordprocessingml/2006/main").Cast<XmlNode>().ToArray();
        }
        internal static string Content(string path,bool forReading=false,string extension=null)
        {
            if (!File.Exists(path)) return "";
            if ((extension??Path.GetExtension(path)).Equals(".docx",StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    if(new FileInfo(path).Length>32*1024*1024) throw new IOException(Path.GetFileName(path)+" 超過 Word 檔案大小上限。");
                    using (var s=File.OpenRead(path))
                    using (var z=new ZipArchive(s,ZipArchiveMode.Read))
                    {
                        var paragraphs=Paragraphs(WordXml(z));
                        if(forReading)return string.Join("\n",paragraphs.Select(p=>string.Concat(((XmlElement)p).GetElementsByTagName("*").Cast<XmlNode>()
                            .Where(n=>n.NamespaceURI==p.NamespaceURI && (n.LocalName=="t" || n.LocalName=="tab" || n.LocalName=="br" || n.LocalName=="cr"))
                            .Select(n=>n.LocalName=="t"?n.InnerText:n.LocalName=="tab"?"\t":"\n"))));
                        return string.Join("\n",paragraphs.Select(p=>string.Concat(Runs(p).Select(n=>n.InnerText))));
                    }
                }
                catch(InvalidDataException){throw new IOException(Path.GetFileName(path)+" 無法讀取 Word 內容，請另存一份 .docx。");}
                catch(XmlException){throw new IOException(Path.GetFileName(path)+" 的 Word 內容不完整。");}
            }
            Encoding encoding;bool bom;return RelayText.Read(path,out encoding,out bom);
        }
        internal static void Change(string path,string text)
        {
            if (text==null || Encoding.UTF8.GetByteCount(text)>512*1024) throw new RelayRevisionProblem("模型沒有提供完整的修訂文字，或回覆超過單檔大小上限。");
            if (Path.GetExtension(path).Equals(".docx",StringComparison.OrdinalIgnoreCase))
            {
                using (var s=File.Open(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
                using (var z=new ZipArchive(s,ZipArchiveMode.Update))
                {
                    var doc=WordXml(z); var p=Paragraphs(doc); var lines=text.Replace("\r\n","\n").Split('\n');
                    if (lines.Length!=p.Length) throw new RelayRevisionProblem("模型改變了 Word 段落數，請保留原段落結構。");
                    for (int i=0;i<p.Length;i++)
                    {
                        var runs=Runs(p[i]);
                        if (string.Concat(runs.Select(x=>x.InnerText))==lines[i]) continue;
                        if (runs.Length==0) throw new RelayRevisionProblem("目標 Word 段落沒有可替換的文字。");
                        runs[0].InnerText=lines[i]; foreach (var n in runs.Skip(1)) n.InnerText="";
                    }
                    z.GetEntry("word/document.xml").Delete(); using (var dest=z.CreateEntry("word/document.xml").Open()) doc.Save(dest);
                }
            }
            else
            {
                RelayText.Write(path,text);
            }
        }
        internal static IEnumerable<string> Tree(string dir)
        {
            foreach (var path in Directory.EnumerateFileSystemEntries(dir))
            {
                var flags=File.GetAttributes(path); string name=Path.GetFileName(path);
                if ((flags&FileAttributes.ReparsePoint)!=0 || Excluded(name)) continue;
                if ((flags&FileAttributes.Directory)!=0) { foreach (var nested in Tree(path)) yield return nested; }
                else yield return path;
            }
        }
        internal static string Packet(RelayProject p,RelayStore store=null,bool preview=false,List<RelayPacketPart> sections=null)
        {
            var text=new StringBuilder();
            text.AppendLine("# "+p.Name).AppendLine().AppendLine("## 目標").AppendLine(p.Goal);
            if(sections!=null)sections.Add(new RelayPacketPart{Kind="工作摘要",Title="工作目標",Body=Scrub(p.Goal)});
            if (p.ShareContext && !string.IsNullOrWhiteSpace(p.Context))
            {
                text.AppendLine("\n## 選取的工作紀錄").AppendLine(p.Context);
                if(sections!=null)sections.Add(new RelayPacketPart{Kind="對話文字",Title="隨附的對話",Body=Scrub(p.Context)});
            }
            if (p.ShareContext && !string.IsNullOrWhiteSpace(p.Evidence))
            {
                text.AppendLine("\n## 本機驗證紀錄").AppendLine(p.Evidence);
                if(sections!=null)sections.Add(new RelayPacketPart{Kind="驗證紀錄",Title="本機驗證紀錄",Body=Scrub(p.Evidence)});
            }
            text.AppendLine("\n## 授權檔案及目前版本");
            foreach (var rel in p.Files)
            {
                string path=At(p.Root,rel);
                string content=Content(path);
                if (HasCredential(content)) throw new IOException(rel+" 含有疑似憑證，請移除該檔或清理內容。");
                if (p.DiffOnly)
                {
                    if (store==null) throw new IOException("尚未建立差異基準。");
                    content=Difference(BaseText(store,p,rel,content,preview),content);
                }
                string hash=Digest(path);
                text.AppendLine().AppendLine("### "+rel).AppendLine("SHA-256 "+hash).AppendLine(content);
                if(sections!=null)sections.Add(new RelayPacketPart{Kind=p.DiffOnly?"檔案差異":"檔案全文",Title=Scrub(rel),Body=Scrub(content),Hash=hash});
                if (text.Length>640*1024) throw new IOException("交接單過大，請縮減授權範圍。");
            }
            return Scrub(text.ToString());
        }
        internal static string BaseText(RelayStore store,RelayProject p,string rel,string current,bool preview=false)
        {
            string home=Path.Combine(store.JobDir(p.Job),"base");
            string name=Path.Combine(home,RelayJson.Hash(Encoding.UTF8.GetBytes(rel))+".txt");
            lock(store.Gate)
            {
                if (File.Exists(name)) return File.ReadAllText(name,RelayJson.Utf8);
                if(preview)return current;
                if(HasCredential(current)) throw new IOException(rel+" 含有疑似憑證，請清理後再建立差異基準。");
                var bytes=Encoding.UTF8.GetBytes(current);
                // A hash plus a second GUID can exceed MAX_PATH even when the final baseline fits.
                LocalFiles.Write(name,s=>s.Write(bytes,0,bytes.Length),tempOwner:"base");
                return current;
            }
        }
        internal static string Difference(string before,string after)
        {
            if (before==after) return "（與工作起點相同）";
            var left=before.Replace("\r\n","\n").Split('\n'); var right=after.Replace("\r\n","\n").Split('\n');
            var output=new StringBuilder();
            DiffRange(left,0,left.Length,right,0,right.Length,output,0);
            return output.Length==0?"（文字內容相同）":output.ToString();
        }
        private static void DiffRange(string[] left,int lo,int hi,string[] right,int start,int end,StringBuilder output,int depth)
        {
            while(lo<hi && start<end && left[lo]==right[start]) {lo++;start++;}
            while(lo<hi && start<end && left[hi-1]==right[end-1]) {hi--;end--;}
            int n=hi-lo,m=end-start;
            if(n==0 && m==0)return;
            if((n+1L)*(m+1L)>500000 && n>0 && m>0)
            {
                var positions=new Dictionary<string,int>(StringComparer.Ordinal);
                for(int j=start;j<end;j++)positions[right[j]]=positions.ContainsKey(right[j])?-1:j;
                int anchor=-1,distance=int.MaxValue;
                for(int i=lo;i<hi;i++)
                {
                    int index,delta=Math.Abs(i-(lo+n/2));
                    if(positions.TryGetValue(left[i],out index) && index>=0 && delta<distance){anchor=i;distance=delta;}
                }
                if(anchor>=0 && depth<32)
                {
                    int peer=positions[left[anchor]];
                    DiffRange(left,lo,anchor,right,start,peer,output,depth+1);
                    DiffRange(left,anchor+1,hi,right,peer+1,end,output,depth+1);
                    return;
                }
                if(left.Skip(lo).Take(n).Any(positions.ContainsKey))
                    throw new IOException("有大量無法明確對應的重複行，請縮小檔案或用選取的摘錄交接。");
            }
            else if(n>0 && m>0)
            {
                var length=new ushort[n+1,m+1];
                for(int i=n-1;i>=0;i--)for(int j=m-1;j>=0;j--)
                    length[i,j]=left[lo+i]==right[start+j]?(ushort)(length[i+1,j+1]+1):Math.Max(length[i+1,j],length[i,j+1]);
                bool block=false;
                for(int i=0,j=0;i<n || j<m;)
                {
                    if(i<n && j<m && left[lo+i]==right[start+j]) {i++;j++;block=false;continue;}
                    if(!block){output.AppendLine("@@ 原第 "+(lo+i+1)+" 行 ／ 新第 "+(start+j+1)+" 行 @@");block=true;}
                    if(j==m || i<n && length[i+1,j]>=length[i,j+1])output.Append('-').AppendLine(left[lo+i++]);
                    else output.Append('+').AppendLine(right[start+j++]);
                }
                return;
            }
            output.AppendLine("@@ 原第 "+(lo+1)+" 行 ／ 新第 "+(start+1)+" 行 @@");
            for(int i=lo;i<hi;i++)output.Append('-').AppendLine(left[i]);
            for(int j=start;j<end;j++)output.Append('+').AppendLine(right[j]);
        }
        internal static RelayDraft Copy(RelayProject p,RelayStore store,CancellationToken cancel)
        {
            string root=Root(p.Root), parent=Root(p.Scratch);
            string dir=Path.Combine(parent,"QuotaDesk-"+p.Job+"-"+Guid.NewGuid().ToString("N"));
            if (dir.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)) throw new IOException("請選專案以外的暫存位置。");
            long limit=checked(p.ScratchMb*1024L*1024), bytes=0;
            var files=new List<string>();
            bool needsProject=!string.IsNullOrWhiteSpace(p.Verify) || !string.IsNullOrWhiteSpace(p.Reproduce);
            if(needsProject && (store.Home.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase) ||
                string.Equals(root,store.Home,StringComparison.OrdinalIgnoreCase))) throw new IOException("請選 QuotaDesk 資料以外的工作目錄。");
            var inputs=needsProject?Tree(root):p.Files.Select(rel=>At(root,rel)).Where(File.Exists);
            foreach (var f in inputs)
            {
                cancel.ThrowIfCancellationRequested();
                if ((bytes+=new FileInfo(f).Length)>limit || files.Count>=50000) throw new IOException("暫存超過設定上限。交接單仍可匯出，工作待驗證。");
                files.Add(f);
            }
            if (new DriveInfo(Path.GetPathRoot(parent)).AvailableFreeSpace<bytes+1024*1024) throw new IOException("暫存磁碟空間不足，工作待驗證。");
            var draft=new RelayDraft { Project=p.Id,Job=p.Job,Folder=dir };
            string pending=Path.Combine(store.JobDir(p.Job),"working.record");
            RelayJson.Save(pending,draft);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir,".quotadesk-owner"),p.Job);
            try
            {
                foreach (var f in files)
                {
                    cancel.ThrowIfCancellationRequested();
                    string rel=Relative(f.Substring(root.Length+1)), dest=At(dir,rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)); File.Copy(f,dest);
                    File.SetAttributes(dest,FileAttributes.Normal);
                    draft.Checks[rel]=Digest(dest);
                }
                foreach (var rel in p.Files)
                {
                    string dest=At(dir,rel);
                    draft.Before[rel]=Digest(dest);
                    if (draft.Before[rel]!=Digest(At(root,rel))) throw new IOException("建立副本時原檔已變更。");
                }
                return draft;
            }
            catch { RemoveOwned(draft);File.Delete(pending);throw; }
        }
        internal static string OwnedFolder(RelayDraft draft)
        {
            string path=Root(draft.Folder);
            var marker=new FileInfo(Path.Combine(path,".quotadesk-owner"));
            if (!Path.GetFileName(path).StartsWith("QuotaDesk-"+draft.Job+"-",StringComparison.Ordinal) ||
                !marker.Exists || (marker.Attributes&FileAttributes.ReparsePoint)!=0 || marker.Length>256 ||
                File.ReadAllText(marker.FullName)!=draft.Job)
                throw new IOException("暫存位置與工作識別不符。");
            return path;
        }
        internal static void RemoveOwned(RelayDraft d)
        {
            if (d!=null && Directory.Exists(d.Folder)) RemoveDirectory(OwnedFolder(d));
        }
        internal static void RemoveDirectory(string folder)
        {
            foreach(var f in Directory.EnumerateFileSystemEntries(folder))
            {
                var flags=File.GetAttributes(f);
                if ((flags&FileAttributes.Directory)!=0)
                {
                    if ((flags&FileAttributes.ReparsePoint)!=0) Directory.Delete(f);
                    else RemoveDirectory(f);
                }
                else { if((flags&FileAttributes.ReparsePoint)==0) File.SetAttributes(f,FileAttributes.Normal); File.Delete(f); }
            }
            Directory.Delete(folder);
        }
        internal static void Apply(RelayProject p,RelayDraft d,string manifest)
        {
            if (p.Id!=d.Project || p.Job!=d.Job || d.After.Count==0) throw new IOException("工作與修訂不符。");
            if (d.Applied) return;
            if (d.Applying!=null) Recover(p,d,manifest);
            foreach (var f in d.Checks)
                if (Digest(At(p.Root,f.Key))!=f.Value) throw new IOException(f.Key+" 已被修改，請在草稿檢查差異。");
            foreach (var f in d.After)
                if (!p.Files.Contains(f.Key,StringComparer.OrdinalIgnoreCase) || Digest(At(p.Root,f.Key))!=d.Before[f.Key] ||
                    Digest(At(d.Folder,f.Key))!=f.Value) throw new IOException(f.Key+" 版本與交接時不同。");
            d.Transaction=Guid.NewGuid().ToString("N");
            d.Applying=new List<string>(); RelayJson.Save(manifest,d);
            try
            {
                foreach (var f in d.After.Keys)
                {
                    string target=At(p.Root,f);
                    string prefix=SwapPrefix(target,d.Transaction);
                    if (Digest(target)!=d.Before[f] || File.Exists(prefix+".prev") || File.Exists(prefix+".new"))
                        throw new IOException(f+" 已被另外修改。");
                    d.Applying.Add(f); RelayJson.Save(manifest,d);
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    File.Copy(At(d.Folder,f),prefix+".new");
                    if(d.Before[f]=="-") File.Move(prefix+".new",target);
                    else
                    {
                        File.Replace(prefix+".new",target,prefix+".prev");
                        if(Digest(prefix+".prev")!=d.Before[f]) throw new IOException(f+" 套用時被編輯，已保留此次修改。");
                    }
                }
            }
            catch { Recover(p,d,manifest); throw; }
            d.Applying=null; d.Applied=true; RelayJson.Save(manifest,d);
            CleanSwaps(p,d);
        }
        private static string SwapPrefix(string path,string token)
        {
            Guid id;
            if(!Guid.TryParseExact(token,"N",out id))throw new IOException("工作修訂識別不符。");
            return path+".qd-"+id.ToString("N");
        }
        internal static void CleanSwaps(RelayProject p,RelayDraft d)
        {
            if(d.Transaction==null) return;
            foreach(var f in d.After.Keys)
            {
                string prefix=SwapPrefix(At(p.Root,f),d.Transaction);
                if(File.Exists(prefix+".new"))File.Delete(prefix+".new");
                if(File.Exists(prefix+".prev") && Digest(prefix+".prev")==d.Before[f])File.Delete(prefix+".prev");
            }
        }
        internal static void Recover(RelayProject p,RelayDraft d,string manifest)
        {
            if (d.Applying==null) return;
            foreach (var f in d.Applying.AsEnumerable().Reverse())
            {
                string dest=At(p.Root,f), prefix=SwapPrefix(dest,d.Transaction);
                if (Digest(dest)!=d.After[f]) continue;
                if (File.Exists(prefix+".prev")) File.Replace(prefix+".prev",dest,null);
                else if (d.Before[f]=="-") File.Delete(dest);
            }
            CleanSwaps(p,d);
            d.Applying=null; RelayJson.Save(manifest,d);
        }
    }
}
