using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace QuotaDesk
{
    internal enum DataScope { History, Project, WorkspaceEntry, Reset }
    internal sealed class DataFile
    {
        internal string Path,Kind,Job,Project,ExportHash,ScratchRoot;
        internal long Bytes,Stamp;
        internal bool History,Retain;
    }
    internal sealed class DataFilePlan
    {
        internal DataScope Scope;
        internal string Project,Job;
        internal bool Applying;
        internal readonly Dictionary<string,DataFile> Items=new Dictionary<string,DataFile>(StringComparer.OrdinalIgnoreCase);
        internal readonly HashSet<string> Directories=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        internal bool Accept(DataFile item)
        {
            if(item.Retain || (Scope==DataScope.WorkspaceEntry && item.ExportHash!=null))return false;
            return Scope==DataScope.Reset || (Scope==DataScope.History?item.History:Project!=null && Job!=null && (item.Project==Project || Job==item.Job));
        }
        internal List<DataFile> Selected {get{return Items.Values.Where(Accept).OrderBy(Order).ThenBy(f=>f.Path).ToList();}}
        private static int Order(DataFile row)
        {
            string file=System.IO.Path.GetFileName(row.Path);
            if(row.ScratchRoot!=null)return row.Path==System.IO.Path.Combine(row.ScratchRoot,".quotadesk-owner")?2:0;
            if(file=="projects.json")return 4;
            if(file=="completed.record" || file=="working.record" || file=="draft.record")return 3;
            if(file==".quotadesk-owner")return 2;
            return 1;
        }
    }

    internal sealed class QuotaDataFiles
    {
        private readonly RelayController hub;
        private RelayStore Store {get{return hub.Store;}}
        private readonly RecordStore records;
        private readonly AntigravitySetup integration;
        internal Action ForgetConnections;
        private static readonly Regex hashFile=new Regex(@"^[a-fA-F0-9]{64}\.(txt|qdh)$");
        private static readonly Regex receiverFile=new Regex(@"^(QuotaDesk\.StatusLine\.exe|connection\.json|sync\.lock|quota-[0-9a-fA-F]{32}(\.receipt)?\.json|check-[0-9a-fA-F]{32}\.tmp)$");
        internal QuotaDataFiles(RelayController controller,RecordStore settings,AntigravitySetup receiver)
        {hub=controller;records=settings;integration=receiver;}

        private static bool GuidName(string name){Guid value;return Guid.TryParseExact(name,"N",out value);}
        internal static bool Real(string path)
        {
            if(string.IsNullOrEmpty(path) || !Path.IsPathRooted(path) || path.StartsWith(@"\\") || path.StartsWith("//"))return false;
            string full=Path.GetFullPath(path);
            for(string at=full;at!=null;at=Path.GetDirectoryName(at))
            {
                if(!File.Exists(at) && !Directory.Exists(at))return false;
                if((File.GetAttributes(at)&FileAttributes.ReparsePoint)!=0)return false;
            }
            return true;
        }
        private static string[] Children(string path,bool directories)
        {
            if(!Directory.Exists(path) || !Real(path))return new string[0];
            return (directories?Directory.GetDirectories(path):Directory.GetFiles(path)).Where(Real).ToArray();
        }
        private static void FileRow(DataFilePlan plan,string path,string kind,string job=null,string project=null,bool history=false,bool retain=false,string exportHash=null,string scratchRoot=null)
        {
            if(!File.Exists(path) || !Real(path))return;
            var info=new FileInfo(path);
            plan.Items[path]=new DataFile{Path=path,Kind=kind,Bytes=info.Length,Stamp=info.LastWriteTimeUtc.Ticks,Job=job,Project=project,History=history,Retain=retain,ExportHash=exportHash,ScratchRoot=scratchRoot};
        }
        private static string TempOwner(string path)
        {
            string name=Path.GetFileName(path);if(!name.EndsWith(".tmp",StringComparison.OrdinalIgnoreCase))return null;
            string owner=Path.GetFileNameWithoutExtension(name);
            if(!GuidName(Path.GetExtension(owner).TrimStart('.')))return null;
            return Path.GetFileNameWithoutExtension(owner);
        }
        private static bool ReceiptName(string name)
        {return name.EndsWith(".receipt",StringComparison.OrdinalIgnoreCase) && GuidName(Path.GetFileNameWithoutExtension(name));}
        internal static bool RecordName(string name)
        {return DocumentEditions.Owned(name) || ReceiptName(name) || name=="working.record" || name=="draft.record" || name=="completed.record" || name==RelayFlows.Record || name==RelayFlows.PacketFile || name==TaskCardRecords.Record || TaskCardDrafts.VersionFile(name) || TaskCardRecords.AnswerFile(name);}
        private static bool TreeContains(string root,string path)
        {
            if(string.IsNullOrEmpty(root) || string.IsNullOrEmpty(path))return false;
            root=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            return string.Equals(root,path,StringComparison.OrdinalIgnoreCase) || path.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
        }
        private static bool MatchesExport(RelayExport item,FileInfo info)
        {
            return item!=null && info.Exists && info.Length==item.Length && info.LastWriteTimeUtc.Ticks==item.Stamp && RelayFiles.Digest(info.FullName)==item.Hash;
        }
        internal void SaveHandoff(RelayProject project,string path,string body)
        {
            var file=new FileInfo(path);
            lock(Store.Gate)
            {
                bool exists=file.Exists;
                var previous=Store.Index.Exports.Find(x=>string.Equals(x.Path,file.FullName,StringComparison.OrdinalIgnoreCase));
                bool owned=!exists || (Real(file.FullName) && MatchesExport(previous,file));
                LocalFiles.Write(file.FullName,output=>{
                    using(var writer=new StreamWriter(output,new System.Text.UTF8Encoding(true),1024,true))writer.Write(body);
                },exists);
                TrackExport(project,file.FullName,owned);
            }
        }
        internal void TrackExport(RelayProject project,string file,bool created)
        {
            string full=Path.GetFullPath(file);
            lock(Store.Gate)
            {
                var old=Store.Index.Exports.Find(x=>string.Equals(x.Path,full,StringComparison.OrdinalIgnoreCase));
                if(old!=null)Store.Index.Exports.Remove(old);
                if(created && Real(full))
                {
                    var info=new FileInfo(full);
                    Store.Index.Exports.Add(new RelayExport{Project=project.Id,Job=project.Job,Path=full,Hash=RelayFiles.Digest(full),Length=info.Length,Stamp=info.LastWriteTimeUtc.Ticks});
                }
                if(created || old!=null)Store.Persist();
            }
        }
        internal DataFilePlan Plan(DataScope scope,string project)
        {
            List<RelayProject> projects;List<RelayExport> exports;
            lock(Store.Gate){projects=Store.Projects();exports=Store.Index.Exports.ToList();}
            var current=projects.Find(p=>p.Id==project);
            var plan=new DataFilePlan{Scope=scope,Project=project,Job=current==null?null:current.Job};
            string jobs=Path.Combine(Store.Home,"jobs");
            FileRow(plan,Path.Combine(Store.Home,PersonalBook.FileName),"個人記憶與團隊模板");
            FileRow(plan,Path.Combine(Store.Home,"projects.json"),"專案設定");
            foreach(string temp in Children(Store.Home,false).Where(f=>TempOwner(f)=="projects.json"))FileRow(plan,temp,"暫存",history:true);
            var tracked=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(string dir in Children(jobs,true))
            {
                string job=Path.GetFileName(dir);if(!GuidName(job))continue;
                var p=projects.FirstOrDefault(v=>v.Job==job);
                string completed=Path.Combine(dir,"completed.record");
                bool archived=(p==null || p.Closed) && Real(completed);
                string owner=p==null?null:p.Id;
                if(archived && owner==null)owner=RelayJson.Str(RelayJson.Load<object>(completed),"ProjectId");
                foreach(string f in Children(dir,false))
                {
                    string n=Path.GetFileName(f),temp=TempOwner(f);
                    if(temp!=null && RecordName(temp)){FileRow(plan,f,"暫存",job,owner,true);continue;}
                    if(!RecordName(n))continue;
                    FileRow(plan,f,DocumentEditions.Owned(n)?"本機文件版本":n==TaskCardRecords.Record?"任務對話":TaskCardRecords.AnswerFile(n)?"完整回覆":TaskCardDrafts.VersionFile(n)?"草稿歷史版本":n==RelayFlows.Record?"交接流程":n==RelayFlows.PacketFile?"實際傳送內容":archived?"工作歷史":ReceiptName(n)?"模型帳目":"工作紀錄",job,owner,archived);
                    if(n!="draft.record" && n!="working.record")continue;
                    var draft=RelayJson.Load<RelayDraft>(f);
                    if(draft==null || draft.Job!=job || !GuidName(draft.Project) || (owner!=null && draft.Project!=owner))continue;
                    if(Owned(draft.Folder,job,projects))
                    {
                        if(draft.Applying!=null && (scope==DataScope.Reset || ((scope==DataScope.Project || scope==DataScope.WorkspaceEntry) && plan.Project==draft.Project)))
                            plan.Applying=true;
                        Scratch(plan,draft.Folder,job,draft.Project,archived);tracked.Add(draft.Folder);
                    }
                }
                string bases=Path.Combine(dir,"base");
                foreach(string f in Children(bases,false))
                {
                    string n=Path.GetFileName(f),temp=TempOwner(f);
                    if(temp=="base" || (hashFile.IsMatch(temp??n) && (temp??n).EndsWith(".txt",StringComparison.OrdinalIgnoreCase)))
                        FileRow(plan,f,temp==null?"檔案比較基準":"暫存",job,owner,temp!=null || archived);
                }
                if(Directory.Exists(bases) && Real(bases))plan.Directories.Add(bases);
                string groupRoot=Path.Combine(dir,"group-files");
                if(Directory.Exists(groupRoot) && Real(groupRoot))plan.Directories.Add(groupRoot);
                plan.Directories.Add(dir);
            }
            foreach(string folder in projects.Select(p=>p.Scratch).Concat(new[]{Path.GetTempPath()}).Where(d=>!string.IsNullOrWhiteSpace(d)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if(!Directory.Exists(folder) || !Real(folder))continue;
                foreach(string dir in Directory.GetDirectories(folder,"QuotaDesk-*-*",SearchOption.TopDirectoryOnly))
                {
                    if(tracked.Contains(dir))continue;
                    string[] names=Path.GetFileName(dir).Split('-');
                    if(names.Length!=3 || !GuidName(names[1]) || !GuidName(names[2]) || !Owned(dir,names[1],projects))continue;
                    var p=projects.FirstOrDefault(x=>x.Job==names[1]);
                    Scratch(plan,dir,names[1],p==null?null:p.Id,true);
                }
            }
            var originals=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var p in projects.Where(v=>!string.IsNullOrWhiteSpace(v.Root)))foreach(var rel in p.Files)
                originals.Add(Path.GetFullPath(Path.Combine(p.Root,RelayFiles.Relative(rel))));
            foreach(var item in exports)
            {
                if(!File.Exists(item.Path) || !Real(item.Path) || plan.Items.ContainsKey(item.Path))continue;
                var info=new FileInfo(item.Path);
                bool owned=!item.Observed && !originals.Contains(info.FullName) && MatchesExport(item,info);
                FileRow(plan,item.Path,owned?"另存的交接檔":"已修改的另存檔（保留）",item.Job,item.Project,false,!owned,item.Hash);
            }
            if(records!=null)DashboardFiles(plan);
            if(integration!=null)
            {
                foreach(string f in Children(integration.Folder,false))
                {
                    string n=Path.GetFileName(f),temp=TempOwner(f);
                    if(receiverFile.IsMatch(temp??n))FileRow(plan,f,temp==null?"Antigravity 同步":"暫存",history:temp!=null);
                }
                plan.Directories.Add(integration.Folder);
                string session=Path.Combine(integration.Folder,"cli-session");
                if(Directory.Exists(session) && Real(session))plan.Directories.Add(session);
            }
            plan.Directories.Add(jobs);plan.Directories.Add(Store.Home);
            if(scope==DataScope.WorkspaceEntry)
                foreach(string external in exports.Select(f=>f.Path).Concat(originals)){DataFile row;if(plan.Items.TryGetValue(external,out row))row.Retain=true;}
            return plan;
        }
        private void DashboardFiles(DataFilePlan plan)
        {
            FileRow(plan,records.FilePath,"額度紀錄與顯示設定");FileRow(plan,records.Sidecar("work.json"),"開工提醒");
            foreach(string f in Children(records.DirectoryPath,false))
            {
                string n=TempOwner(f);
                if(n==Path.GetFileName(records.FilePath) || n==Path.GetFileName(records.Sidecar("work.json")))FileRow(plan,f,"暫存",history:true);
            }
            string root=records.Sidecar("history");
            foreach(string date in Children(root,true))
            {
                DateTime day;if(!DateTime.TryParseExact(Path.GetFileName(date),"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out day))continue;
                foreach(string f in Children(date,false))
                    if(hashFile.IsMatch(Path.GetFileName(f)) && f.EndsWith(".qdh",StringComparison.OrdinalIgnoreCase))FileRow(plan,f,"額度回放");
                plan.Directories.Add(date);
            }
            plan.Directories.Add(root);
            if(string.Equals(Path.GetFileName(records.DirectoryPath),"QuotaDesk",StringComparison.OrdinalIgnoreCase))plan.Directories.Add(records.DirectoryPath);
        }
        private static bool Owned(string folder,string job,List<RelayProject> projects)
        {
            if(string.IsNullOrEmpty(folder) || !Real(folder) || !Directory.Exists(folder))return false;
            var names=Path.GetFileName(folder).Split('-');
            if(names.Length!=3 || names[0]!="QuotaDesk" || names[1]!=job || !GuidName(job) || !GuidName(names[2]))return false;
            if(projects.Any(p=>TreeContains(p.Root,folder) || TreeContains(folder,p.Root)))return false;
            string parent=Path.GetDirectoryName(folder);
            if(!projects.Select(p=>p.Scratch).Concat(new[]{Path.GetTempPath()}).Any(p=>!string.IsNullOrWhiteSpace(p) && RelayCodex.SameDir(p,parent)))return false;
            string flag=Path.Combine(folder,".quotadesk-owner");
            return Real(flag) && new FileInfo(flag).Length<=128 && File.ReadAllText(flag)==job;
        }
        private static void Scratch(DataFilePlan plan,string dir,string job,string project,bool history,string root=null)
        {
            root=root??dir;
            plan.Directories.Add(dir);
            foreach(string f in Children(dir,false))FileRow(plan,f,history?"閒置工作副本":"修訂工作副本",job,project,history,scratchRoot:root);
            foreach(string child in Children(dir,true))Scratch(plan,child,job,project,history,root);
        }
        private static void DeleteReviewed(DataFile file)
        {
            if(!File.Exists(file.Path))return;
            if(!Real(file.Path))throw new IOException("檔案路徑已變更，請重新查看清單。");
            var info=new FileInfo(file.Path);
            if(info.Length!=file.Bytes || info.LastWriteTimeUtc.Ticks!=file.Stamp)throw new IOException("檔案內容已更新，請重新查看清單。");
            if(file.ExportHash==null){File.Delete(file.Path);return;}
            string held=Path.Combine(info.DirectoryName,".quotadesk-clean-"+Guid.NewGuid().ToString("N"));
            File.Move(file.Path,held);
            try
            {
                using(var input=new FileStream(held,FileMode.Open,FileAccess.Read,FileShare.Delete))
                using(var digest=System.Security.Cryptography.SHA256.Create())
                {
                    string hash=BitConverter.ToString(digest.ComputeHash(input)).Replace("-","");
                    if(!Real(held) || !string.Equals(hash,file.ExportHash,StringComparison.OrdinalIgnoreCase))throw new IOException("另存檔已被修改，已保留檔案。");
                    File.Delete(held);
                }
            }
            catch
            {
                if(File.Exists(held))
                {
                    if(File.Exists(file.Path))throw new IOException("另存檔已變動。保留的副本位於 "+held);
                    try{File.Move(held,file.Path);}
                    catch(IOException){throw new IOException("保留的副本位於 "+held);}
                }
                throw;
            }
        }
        internal void Clear(DataFilePlan approved)
        {
            hub.Maintain(()=>{
                var now=Plan(approved.Scope,approved.Project);
                if(now.Applying)throw new IOException("工作正在套用或還原修訂，請先完成後再清理。");
                if((approved.Scope==DataScope.Project || approved.Scope==DataScope.WorkspaceEntry) && (now.Project==null || now.Job==null || now.Job!=approved.Job))
                    throw new IOException("所選專案已變更，請重新查看清單。");
                var old=approved.Selected;var files=now.Selected;
                if(old.Count!=files.Count || old.Any(f=>!now.Items.ContainsKey(f.Path) || !now.Accept(now.Items[f.Path]) ||
                    now.Items[f.Path].Bytes!=f.Bytes || now.Items[f.Path].Stamp!=f.Stamp || now.Items[f.Path].ExportHash!=f.ExportHash))
                    throw new IOException("檔案已變更，請重新整理並確認清單。");
                bool reset=now.Scope==DataScope.Reset;
                var current=now.Project==null?null:Store.Get(now.Project);
                string indexPath=Path.Combine(Store.Home,"projects.json");
                bool remove=now.Scope==DataScope.WorkspaceEntry;
                if(remove && (current.Draft!=null || Store.RemovalReceipts(current).Count>0))throw new IOException("請先處理待核對的費用或草稿，再刪除工作。");
                var affected=Store.Index.Projects.Where(p=>((now.Scope==DataScope.Project || remove) && p==current) || (reset && (p.Paid || p.Auto || p.AllowGateway || p.Watch))).ToList();
                foreach(var p in affected)
                {
                    p.Paid=p.Auto=p.AllowGateway=p.Watch=false;p.PausedAt=Math.Max(DateTime.UtcNow.Ticks,p.PausedAt+1);
                }
                if(affected.Count>0)
                {
                    Store.Persist();
                    DataFile index;
                    if(now.Items.TryGetValue(indexPath,out index))
                    {
                        var info=new FileInfo(indexPath);index.Bytes=info.Length;index.Stamp=info.LastWriteTimeUtc.Ticks;
                    }
                }
                if(reset && integration!=null && Real(AntigravityFeed.Binding(integration.Folder)))integration.Disable();
                int done=0;
                try
                {
                    var projects=Store.Projects();
                    foreach(var f in files)
                    {
                        if(!File.Exists(f.Path) || (reset && f.Path==indexPath))continue;
                        if(f.ScratchRoot!=null && !Owned(f.ScratchRoot,f.Job,projects))throw new IOException("工作副本的歸屬已變更，請重新確認。");
                        DeleteReviewed(f);done++;
                    }
                    if(reset)
                    {
                        if(ForgetConnections!=null)ForgetConnections();
                        DataFile index;if(now.Items.TryGetValue(indexPath,out index)){DeleteReviewed(index);done++;}
                        Store.Index=new RelayIndex();Store.Flows.Forget(null);
                    }
                    else if(remove)
                    {
                        Store.Index.Exports.RemoveAll(x=>x.Project==current.Id);Store.Index.Projects.Remove(current);
                        if(Store.Index.LastGroupProject==current.Id)Store.Index.LastGroupProject=null;
                        Store.Persist();Store.Flows.Forget(current.Job);
                    }
                    else if(now.Scope==DataScope.Project)
                    {
                        var fresh=new RelayProject{Id=current.Id,Name=current.Name,Root=current.Root,OriginalProvider=current.OriginalProvider,
                            Currency=current.Currency,Budget=current.Budget,Rates=current.Rates,Scratch=current.Scratch,ScratchMb=current.ScratchMb,
                            LastOpened=current.LastOpened,Updated=DateTime.UtcNow.Ticks,HiddenFromList=current.HiddenFromList,PausedAt=current.PausedAt};
                        Store.Index.Exports.RemoveAll(x=>x.Project==current.Id);Store.Put(fresh,true);Store.Flows.Forget(current.Job);
                    }
                    var emptyCandidates=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach(var f in files)for(string dir=Path.GetDirectoryName(f.Path);dir!=null && now.Directories.Contains(dir);dir=Path.GetDirectoryName(dir))emptyCandidates.Add(dir);
                    var roots=files.Where(f=>f.ScratchRoot!=null).Select(f=>f.ScratchRoot).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                    foreach(var dir in now.Directories.Where(d=>roots.Any(root=>TreeContains(root,d))))emptyCandidates.Add(dir);
                    if(reset)emptyCandidates.UnionWith(now.Directories);
                    foreach(var dir in emptyCandidates.OrderByDescending(d=>d.Length))
                        if(Directory.Exists(dir) && Real(dir) && !projects.Any(p=>RelayCodex.SameDir(dir,p.Root)) && !Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);
                }
                catch(IOException ex){throw new IOException("已清理 "+done+" 個檔案。"+ex.Message,ex);}
                catch(UnauthorizedAccessException ex){throw new IOException("已清理 "+done+" 個檔案。Windows 拒絕刪除其餘檔案。",ex);}
            });
            if(approved.Scope!=DataScope.Reset)hub.Configure();
        }
    }
}
