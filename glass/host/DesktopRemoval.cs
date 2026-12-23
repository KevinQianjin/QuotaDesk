using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace QuotaDesk
{
    // Uninstall never opens a workspace, starts a relay or walks paths from a project file.
    internal static class DesktopRemoval
    {
        internal sealed class Item
        {
            internal string Path,Group;
            internal long Bytes,Stamp;
        }

        private static string L(string en,string zh){return Loc.English?en:zh;}
        private static string[] Children(string path,bool folders)
        {
            if(!Directory.Exists(path) || !QuotaDataFiles.Real(path))return new string[0];
            return (folders?Directory.GetDirectories(path):Directory.GetFiles(path)).Where(QuotaDataFiles.Real).ToArray();
        }

        internal static List<Item> Inventory(RecordStore store,bool includeCache)
        {
            var rows=new List<Item>();
            var root=store.DirectoryPath;
            if(!QuotaDataFiles.Real(root))return rows;
            Action<string,string> add=(group,file)=>{
                if(!File.Exists(file) || !QuotaDataFiles.Real(file))return;
                var f=new FileInfo(file);
                rows.Add(new Item{Group=group,Path=f.FullName,Stamp=f.LastWriteTimeUtc.Ticks,Bytes=f.Length});
            };
            add("settings",store.FilePath);
            add("settings",store.Sidecar("work.json"));
            add("settings",Path.Combine(root,"desktop.json"));
            foreach(var day in Children(store.Sidecar("history"),true))
                if(Regex.IsMatch(Path.GetFileName(day),@"^[0-9]{8}$"))
                    foreach(var file in Children(day,false))
                        if(Regex.IsMatch(Path.GetFileName(file),@"^[0-9a-fA-F]{64}\.qdh$"))add("settings",file);

            var workspace=store.Sidecar("workspace");
            add("projects",Path.Combine(workspace,"projects.json"));
            add("projects",Path.Combine(workspace,PersonalBook.FileName));
            foreach(var job in Children(Path.Combine(workspace,"jobs"),true)){
                Guid id;
                if(!Guid.TryParseExact(Path.GetFileName(job),"N",out id))continue;
                foreach(var file in Children(job,false))
                    if(QuotaDataFiles.RecordName(Path.GetFileName(file)))add("projects",file);
                foreach(var file in Children(Path.Combine(job,"base"),false))
                    if(Regex.IsMatch(Path.GetFileName(file),@"^[a-fA-F0-9]{64}\.txt$"))add("projects",file);
            }

            var inspector=Path.Combine(root,"Inspector");
            foreach(var name in new[]{"settings.json","layout.json","window.json","sync.lock",InspectorHook.Cache})
                add("monitor",Path.Combine(inspector,name));
            foreach(var service in new[]{"Antigravity","DeepSeek"})
                foreach(var name in new[]{"access.json","sync.lock",ActivityJournal.Cache,"step-links.json"})
                    add("monitor",Path.Combine(inspector,service,name));
            foreach(var file in Children(Path.Combine(inspector,"Antigravity","step-index"),false))
                if(Regex.IsMatch(Path.GetFileName(file),@"^[0-9a-f]{32}\.json$"))add("monitor",file);
            foreach(var file in Children(Path.Combine(root,"Updates"),false))
                if(Regex.IsMatch(Path.GetFileName(file),@"^[0-9a-f]{32}\.exe$"))add("cache",file);
            if(includeCache){
                // Only WebView's private browser profile is disposable. User documents in
                // records.workspace/work-files, custom roots and exports are never traversed.
                var pending=new Stack<string>();
                pending.Push(Path.Combine(root,"WebView2","EBWebView"));
                while(pending.Count!=0){
                    var dir=pending.Pop();
                    foreach(var file in Children(dir,false))add("cache",file);
                    foreach(var sub in Children(dir,true))pending.Push(sub);
                }
            }
            return rows;
        }

        internal static bool Erase(Item row,string root)
        {
            var file=new FileInfo(row.Path);
            if(!file.FullName.StartsWith(Path.GetFullPath(root)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)
                || !file.Exists || !QuotaDataFiles.Real(file.FullName) || file.Length!=row.Bytes || file.LastWriteTimeUtc.Ticks!=row.Stamp)return false;
            file.Delete();return true;
        }

        private static bool Attempt(Action action)
        {
            try{action();return true;}
            catch(Exception){return false;}
        }

        private static bool Disconnect(string root)
        {
            string dir=Path.Combine(root,"Inspector"),ag=Path.Combine(dir,"Antigravity");
            bool ok=Attempt(()=>{
                var path=Path.Combine(dir,"settings.json");
                if(!File.Exists(path))return;
                InspectorHook.RequireSafe(path);
                using(LocalFiles.Lock(dir)){
                    var prefs=InspectorOptions.Read(dir);prefs.Paused=true;LocalFiles.Save(path,prefs);
                }
            });
            ok&=Attempt(()=>{
                if(!File.Exists(Path.Combine(ag,"access.json")))return;
                InspectorHook.RequireSafe(ag);
                using(LocalFiles.Lock(ag)){
                    var prefs=ActivityAccess.Read(ag);prefs.paused=true;LocalFiles.Save(Path.Combine(ag,"access.json"),prefs);
                }
            });
            foreach(bool google in new[]{false,true})
                ok&=Attempt(()=>{
                    var folder=google?ag:dir;
                    if(!Directory.Exists(folder))return;
                    var hook=google?new InspectorSetup(ag,Path.Combine(AntigravityReader.Home,"config"),true):
                        new InspectorSetup(dir,Path.GetDirectoryName(CodexUsage.DefaultFolder()));
                    // A customized or third-party hooks file is always left alone.
                    if(hook.Status()=="installed")hook.Remove();
                });
            ok&=Attempt(()=>{
                var feed=new AntigravitySetup(root,AntigravitySetup.DefaultSettings());
                if(!Directory.Exists(feed.Folder))return;
                InspectorHook.RequireSafe(feed.Folder);
                InspectorHook.RequireSafe(feed.SettingsPath);
                if(feed.IsActive(feed.Current()))feed.Disable();
            });
            return ok;
        }

        internal static void Run(bool silent)
        {
            var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"QuotaDesk");
            if(!Directory.Exists(root) || !QuotaDataFiles.Real(root))return;
            var store=new RecordStore(Path.Combine(root,"records.json"));
            if(!silent)Attempt(()=>{var display=store.Load().Display;Loc.English=display==null || display.Language!="zh-TW";});
            bool ok=Disconnect(root);
            if(!silent){
                var rows=Inventory(store,false);
                bool cacheListed=false;
                using(var dialog=new Form()){
                    var grid=QuotaToolUi.Layout(dialog,L("Remove QuotaDesk","移除 QuotaDesk"),new Size(720,515),68,36,36,36,36,36,40,-1,46);
                    grid.Controls.Add(Ui.Label(L("Your documents stay in place. Only select data you want to erase. QuotaDesk connections are paused or detached.",
                        "保留工作文件。只勾選要永久刪除的資料，QuotaDesk 整合會暫停或解除。"),Ui.Bold,Ui.Ink),0,0);
                    dialog.StartPosition=FormStartPosition.CenterScreen;
                    dialog.ShowInTaskbar=true;
                    var keys=new[]{"settings","projects","monitor","cache","keys"};
                    var labels=new[]{L("Preferences and quota history","偏好設定與額度歷史"),L("Project index, memory, drafts and version history","專案索引、記憶、草稿與版本歷史"),
                        L("Model Monitor preferences and events","監測設定與事件"),L("WebView2 cache and downloaded updates","WebView2 快取與更新檔"),
                        L("QuotaDesk API keys in Windows Credential Manager","Windows 認證管理員中的 QuotaDesk API 金鑰")};
                    var selected=new HashSet<string>();
                    var stats=Ui.Label("",Ui.Small,Ui.Muted);
                    var preview=new ListBox{Dock=DockStyle.Fill,HorizontalScrollbar=true,IntegralHeight=false};
                    var keep=Ui.Button(L("Keep all my data","保留所有資料"),true,(s,e)=>dialog.Close());
                    var remove=Ui.Button(L("Erase selected…","刪除所選資料…"),false,null);
                    Action refresh=()=>{
                        var items=rows.Where(x=>selected.Contains(x.Group)).ToList();
                        preview.BeginUpdate();preview.Items.Clear();
                        foreach(var item in items)preview.Items.Add(item.Path);
                        if(selected.Contains("keys"))preview.Items.Add(labels[4]);
                        preview.EndUpdate();
                        stats.Text=selected.Count==0?root:items.Count+L(" files"," 個檔案")+"   ·   "+(items.Sum(i=>i.Bytes)/1048576d).ToString("0.00")+" MB";
                        remove.Enabled=selected.Count!=0;
                    };
                    for(int i=0;i<keys.Length;i++){
                        string key=keys[i];
                        var box=new CheckBox{Dock=DockStyle.Fill,Text=labels[i],Enabled=key=="keys" || key=="cache" || rows.Any(x=>x.Group==key)};
                        box.CheckedChanged+=(s,e)=>{
                            if(key=="cache" && box.Checked && !cacheListed){
                                // Do not enumerate the browser profile on the default keep-data path.
                                var cache=Inventory(store,true).Where(row=>row.Group=="cache").ToList();
                                rows.RemoveAll(row=>row.Group=="cache");
                                rows.AddRange(cache);cacheListed=true;
                            }
                            if(box.Checked)selected.Add(key);else selected.Remove(key);
                            refresh();
                        };
                        grid.Controls.Add(box,0,i+1);
                    }
                    grid.Controls.Add(stats,0,6);grid.Controls.Add(preview,0,7);
                    var bar=Ui.Table(2,1);Ui.Row(bar,-1);Ui.Col(bar,-1);Ui.Col(bar,-1);
                    bar.Controls.Add(remove,0,0);bar.Controls.Add(keep,1,0);grid.Controls.Add(bar,0,8);
                    dialog.AcceptButton=keep;dialog.CancelButton=keep;
                    remove.Click+=(s,e)=>{
                        if(MessageBox.Show(dialog,L("Permanently erase the displayed items?","永久刪除清單中的項目嗎？"),"QuotaDesk",
                            MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                        foreach(var item in rows.Where(x=>selected.Contains(x.Group)))
                            ok&=Attempt(()=>{if(!Erase(item,root))throw new IOException();});
                        if(selected.Contains("keys")){
                            ok&=Attempt(()=>new CredentialVault().Remove());
                            ok&=Attempt(()=>new CredentialVault(Services.Kimi).Remove());
                            for(int i=1;i<=DeepSeekKeys.Limit;i++)ok&=Attempt(()=>CredentialVault.Lookup(i).Remove());
                        }
                        dialog.Close();
                    };
                    refresh();dialog.ShowDialog();
                }
                if(!ok)MessageBox.Show(L("Some files or connections could not be removed. Check ","部分檔案或連線無法移除，請檢查 ")+root,"QuotaDesk");
            }
            if(!ok)Environment.ExitCode=1;
        }
    }
}
