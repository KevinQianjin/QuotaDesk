using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace QuotaDesk
{
    internal static class TaskCardDrafts
    {
        internal static RelayDraft Active(RelayProject p,RelayStore store)
        {
            var draft=RelayJson.Load<RelayDraft>(Path.Combine(store.JobDir(p.Job),"draft.record"));
            if(draft!=null && (draft.Job!=p.Job || draft.Project!=p.Id || draft.Applying!=null || draft.Applied))
                throw new IOException("上次草稿正在還原，請先處理修訂草稿。");
            if(draft!=null)RelayFiles.OwnedFolder(draft);
            return draft;
        }
        internal static void CheckBase(RelayProject p,RelayDraft draft)
        {
            if(draft.Before.Keys.Except(p.Files,StringComparer.OrdinalIgnoreCase).Any() || draft.After.Keys.Except(p.Files,StringComparer.OrdinalIgnoreCase).Any() || draft.Before.Count!=p.Files.Length)
                throw new IOException("工作檔清單已改變，請先處理目前草稿。");
            foreach(var f in draft.Before)
                if(RelayFiles.Digest(RelayFiles.At(p.Root,f.Key))!=f.Value)throw new IOException(f.Key+" 已被其他工具修改，請先比對原檔與草稿。");
        }
        internal static bool VersionFile(string name)
        {
            Guid token;return name!=null && name.Length==46 && name.StartsWith("card-",StringComparison.Ordinal) &&
                name.EndsWith(".revision",StringComparison.Ordinal) && Guid.TryParseExact(name.Substring(5,32),"N",out token);
        }
        internal static List<string> Versions(RelayProject p,RelayStore store)
        {
            var dir=store.JobDir(p.Job);
            return Directory.Exists(dir)?Directory.EnumerateFiles(dir,"card-*.revision").Where(f=>VersionFile(Path.GetFileName(f)))
                .OrderByDescending(File.GetLastWriteTimeUtc).ToList():new List<string>();
        }
        internal static CardRevision Capture(RelayProject p,RelayStore store,RelayDraft draft,string service)
        {
            if(draft==null)return null;
            RelayFiles.OwnedFolder(draft);
            if(draft.After.Keys.Except(p.Files,StringComparer.OrdinalIgnoreCase).Any())throw new IOException("草稿含有未選取的檔案。");
            var version=new CardRevision{Job=p.Job,Project=p.Id,Summary=RelayJson.Short(draft.Summary,900),Service=service,Time=DateTime.UtcNow.Ticks,
                Before=new Dictionary<string,string>(draft.Before,StringComparer.OrdinalIgnoreCase)};
            foreach(var f in draft.After)
            {
                var path=RelayFiles.At(draft.Folder,f.Key);
                if(RelayFiles.Digest(path)!=f.Value)throw new IOException("草稿版本已改變。");
                version.Content[f.Key]=RelayFiles.Content(path);
            }
            version.Id=TaskCardRecords.Hash(RelayJson.Encode(new {version.Before,version.Content})).Substring(0,32);
            var destination=Path.Combine(store.JobDir(p.Job),"card-"+version.Id+".revision");
            if(!File.Exists(destination))RelayJson.Save(destination,version);
            foreach(var path in Versions(p,store).Where(f=>f!=destination).Skip(11))File.Delete(path);
            return version;
        }
        internal static CardRevision Load(RelayProject p,RelayStore store,string file)
        {
            if(!VersionFile(file))throw new IOException("請選擇已有的草稿版本。");
            var v=RelayJson.Load<CardRevision>(Path.Combine(store.JobDir(p.Job),file));
            if(v==null || v.Job!=p.Job || v.Project!=p.Id || file!="card-"+v.Id+".revision")throw new IOException("找不到這項工作的草稿版本。");
            return v;
        }
        internal static void Overlay(RelayProject p,RelayDraft active,RelayDraft next)
        {
            if(active==null)return;
            CheckBase(p,active);
            foreach(var f in active.After)
            {
                string source=RelayFiles.At(active.Folder,f.Key),destination=RelayFiles.At(next.Folder,f.Key);
                if(RelayFiles.Digest(source)!=f.Value)throw new IOException("原草稿已被修改。");
                Directory.CreateDirectory(Path.GetDirectoryName(destination));File.Copy(source,destination,true);
            }
        }
        internal static void Recount(RelayProject p,RelayDraft draft)
        {
            draft.After.Clear();
            foreach(var f in p.Files)
            {
                string hash=RelayFiles.Digest(RelayFiles.At(draft.Folder,f));
                if(hash!=draft.Before[f])draft.After[f]=hash;
            }
        }
        // Once the manifest is replaced it owns the new folder, including after an interrupted index write.
        internal static string Install(RelayProject p,RelayController hub,RelayDraft next,RelayDraft previous,string service)
        {
            CheckBase(p,next);
            if(previous!=null)Capture(p,hub.Store,previous,service);
            var version=Capture(p,hub.Store,next,service);
            string path=hub.Runner.Manifest(p);
            RelayJson.Save(path,next);
            p.Draft=path;hub.Runner.Record(p,"已保存新一版草稿 · "+next.Summary);
            if(previous!=null)RelayFiles.RemoveOwned(previous);
            return version.Id;
        }
        internal static void CleanWork(RelayProject p,RelayController hub,RelayDraft next)
        {
            if(next==null)return;
            var actual=RelayJson.Load<RelayDraft>(hub.Runner.Manifest(p));
            if(actual==null || actual.Folder!=next.Folder)RelayFiles.RemoveOwned(next);
            File.Delete(Path.Combine(hub.Store.JobDir(p.Job),"working.record"));
        }
        internal static void Restore(RelayProject p,RelayController hub,string file,CancellationToken cancel)
        {
            var v=Load(p,hub.Store,file);
            if(v.Before.Count!=p.Files.Length || p.Files.Any(f=>!v.Before.ContainsKey(f) || RelayFiles.Digest(RelayFiles.At(p.Root,f))!=v.Before[f]))
                throw new IOException("原檔或檔案清單與此版本不同，請先核對差異。");
            var previous=Active(p,hub.Store);var next=RelayFiles.Copy(p,hub.Store,cancel);
            try
            {
                foreach(var f in v.Content)
                {
                    if(!p.Files.Contains(f.Key,StringComparer.OrdinalIgnoreCase))throw new IOException("版本含有未授權檔案。");
                    string dest=RelayFiles.At(next.Folder,f.Key);Directory.CreateDirectory(Path.GetDirectoryName(dest));RelayFiles.Change(dest,f.Value);
                }
                Recount(p,next);next.Summary=v.Summary;next.Verification="已選擇歷史版本，待確認。";
                Install(p,hub,next,previous,v.Service);
            }
            finally{CleanWork(p,hub,next);}
        }
    }
}
