#if LIQUID
using System;
using System.IO;
using System.Linq;
using System.Text;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private static string ReleaseJson(string ver,bool preview)
        {
            var name="QuotaDesk-"+ver+"-Setup.exe";
            return "{\"tag_name\":\"v"+ver+"\",\"prerelease\":"+(preview?"true":"false")+
                ",\"assets\":[{\"name\":\""+name+"\",\"state\":\"uploaded\",\"size\":3,\"browser_download_url\":\""+
                UpdatePackage.Releases+"/download/v"+ver+"/"+name+"\",\"digest\":\"sha256:"+
                "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad\"}]}";
        }

        private static void DesktopContract(string dir)
        {
            var release=ReleaseJson("4.5.1",false);
            var list="["+ReleaseJson("4.6.0-beta.1",true)+","+release+"]";
            var next=UpdatePackage.Select(list,"4.5.0",false);
            Check(next.Version=="4.5.1","stable updates skip preview builds");
            Check(UpdatePackage.Select(list,"4.5.0",true).Version=="4.6.0-beta.1","beta opt-in");
            Check(UpdatePackage.Select(list,"4.5.1",false)==null,"same version not reinstalled");
            Check(UpdatePackage.Select(list,"4.5.1-beta.2",false).Version=="4.5.1","final beats prerelease");
            Check(UpdatePackage.Select(list,"4.6.0",true)==null,"never downgrade");
            foreach(var invalid in new[]{release.Replace("github.com","example.org"),release.Replace("sha256:","md5:"),
                release.Replace("\"size\":3","\"size\":9999999999"),release.Replace("Setup.exe","Portable.exe")}){
                bool refused=false;
                try{UpdatePackage.Select("["+invalid+"]","4.5.0",true);}
                catch(InvalidDataException){refused=true;}
                Check(refused,"unexpected release asset refused");
            }
            Check(UpdatePackage.ApprovedRedirect(new Uri("https://release-assets.githubusercontent.com/example")) &&
                !UpdatePackage.ApprovedRedirect(new Uri("https://github.com.example.org/")) &&
                !UpdatePackage.ApprovedRedirect(new Uri("http://release-assets.githubusercontent.com/")),"strict redirect hosts");
            foreach(string body in new[]{"abc","ab","xyz","abcd"})
                using(var stream=new MemoryStream(Encoding.ASCII.GetBytes(body)))Check(next.Matches(stream)==(body=="abc"),"verify digest and byte count");

            var root=Path.Combine(dir,"desktop-user","QuotaDesk");
            Directory.CreateDirectory(root);
            var store=new RecordStore(Path.Combine(root,"records.json"));
            string prefs=Path.Combine(root,"desktop.json");
            var fresh=DesktopPreferences.Open(prefs,DesktopPreferences.FirstRun(store));
            Check(fresh.Welcome==1 && !fresh.AutoCheck && !fresh.Previews,"first run is offline by default");
            string space=store.Sidecar("workspace");
            var jobs=Directory.CreateDirectory(Path.Combine(space,"jobs",Guid.NewGuid().ToString("N")));
            Check(!DesktopPreferences.FirstRun(store),"existing projects skip welcome");
            File.WriteAllText(store.FilePath,"{}");
            Check(DesktopPreferences.Open(prefs,DesktopPreferences.FirstRun(store)).Welcome==0,"prior profile has no forced setup");
            fresh.Welcome=2;LocalFiles.Save(prefs,fresh);
            Check(DesktopPreferences.Open(prefs,false).Welcome==2,"guide survives language change");
            fresh.Welcome=0;fresh.AutoCheck=true;LocalFiles.Save(prefs,fresh);
            var saved=DesktopPreferences.Open(prefs,true);
            Check(saved.Welcome==0 && saved.AutoCheck && !saved.Previews,"remember skip and update preference");
            var docs=Directory.CreateDirectory(Path.Combine(space,"work-files"));
            string doc=Path.Combine(docs.FullName,"report.docx"),unknown=Path.Combine(root,"notes.txt");
            File.WriteAllText(doc,"user document");File.WriteAllText(unknown,"keep me");
            string draft=Path.Combine(jobs.FullName,"draft.record");
            File.WriteAllText(draft,"draft");
            var rows=DesktopRemoval.Inventory(store,true);
            Check(rows.Count==3 && rows.All(r=>r.Path==prefs || r.Path==store.FilePath || r.Path==draft),
                "uninstall inventory excludes documents and unknown files");
            File.AppendAllText(draft," changed");
            Check(!DesktopRemoval.Erase(rows.Single(r=>r.Path==draft),root),"changed item preserved after preview");
            Check(DesktopRemoval.Erase(rows.Single(r=>r.Path==prefs),root) && !File.Exists(prefs) &&
                File.Exists(doc) && File.Exists(unknown) && File.Exists(store.FilePath),"selective deletion");
        }
    }
}
#endif
