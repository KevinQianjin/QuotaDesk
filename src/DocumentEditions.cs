using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class DocumentEdition
    {
        public string Key,Name,Hash,Author,Turn;
        public long Size,At;
        public override string ToString(){return new DateTime(At,DateTimeKind.Utc).ToLocalTime().ToString("MM/dd HH:mm")+"   "+Author+"   ·   "+Name;}
    }
    internal sealed class DocumentEditions
    {
        internal const string Index="editions.record";
        private readonly RelayStore store;
        private readonly RelayProject project;
        internal DocumentEditions(RelayStore store,RelayProject p){this.store=store;project=p;}
        private string FileAt(string name){return Path.Combine(store.JobDir(project.Job),name);}
        internal static bool Owned(string name)
        {return name==Index || name.Length==72 && name.EndsWith(".edition",StringComparison.Ordinal) && TaskCardRecords.AnswerFile(name.Substring(0,64)+".answer");}
        internal List<DocumentEdition> List()
        {
            lock(store.Gate)return RelayJson.Load<List<DocumentEdition>>(FileAt(Index))??new List<DocumentEdition>();
        }
        private string At(string hash)
        {if(!Owned(hash+".edition"))throw new IOException("版本識別碼無效。");return FileAt(hash+".edition");}
        internal void Remember(string path,string author,string turn=null,string parent=null)
        {
            if(!WorkspaceDocuments.Supported(path) || !File.Exists(path))return;
            lock(store.Gate){
                var info=new FileInfo(WorkspaceDocuments.Resolve(path));
                if(info.Length>8*1024*1024 || LocalWorkspacePath.Redirects(info.FullName,info.Attributes))return;
                byte[] bytes=File.ReadAllBytes(info.FullName);if(bytes.Length>8*1024*1024)return;
                string hash=RelayJson.Hash(bytes);var items=List();
                var key=(parent??path).ToUpperInvariant();
                var prior=items.LastOrDefault(x=>x.Key==key || string.Equals(x.Name,Path.GetFileName(parent??path),StringComparison.OrdinalIgnoreCase) && string.Equals(Path.GetDirectoryName(x.Key),Path.GetDirectoryName(key),StringComparison.OrdinalIgnoreCase));
                if(prior!=null)key=prior.Key;
                if(prior!=null && prior.Hash==hash && prior.Name==info.Name)return;
                string dest=At(hash);
                if(!File.Exists(dest))LocalFiles.Write(dest,s=>s.Write(bytes,0,bytes.Length),false);
                items.Add(new DocumentEdition{At=DateTime.UtcNow.Ticks,Key=key,Hash=hash,Size=bytes.Length,Name=info.Name,Author=author,Turn=turn});
                var stale=new List<string>();
                while(items.Count>80 || items.Sum(x=>x.Size)>32L*1024*1024){stale.Add(items[0].Hash);items.RemoveAt(0);}
                RelayJson.Save(FileAt(Index),items);
                foreach(var old in stale.Distinct())if(!items.Any(x=>x.Hash==old))File.Delete(At(old));
            }
        }
        internal void Capture(string path,string author,string turn=null,string parent=null)
        {
            // An archival failure must never cause a completed model call to be replayed.
            try{Remember(path,author,turn,parent);}
            catch(Exception e){if(!(e is IOException || e is UnauthorizedAccessException || e is ArgumentException))throw;
                store.Remind(project,"edition/"+turn,"檔案版本未保存。"+RelayFiles.Scrub(e.Message));}
        }
        private string Checked(DocumentEdition item)
        {
            var path=At(item.Hash);
            if(!File.Exists(path) || !List().Any(x=>x.Hash==item.Hash && x.At==item.At) || RelayFiles.Digest(path)!=item.Hash)
                throw new IOException("這份版本已變更或清除，請重開版本清單。");
            return path;
        }
        internal string Read(DocumentEdition item){return RelayFiles.Content(Checked(item),true,Path.GetExtension(item.Name));}
        internal string Restore(DocumentEdition item)
        {
            lock(store.Gate){
                var active=store.Get(project.Id);
                if(active==null || active.Closed || active.Job!=project.Job || active.HiddenFromList)throw new IOException("專案已變更。");
                var bytes=File.ReadAllBytes(Checked(item));
                if(RelayJson.Hash(bytes)!=item.Hash)throw new IOException("版本內容已變更。");
                var writer=new WorkspaceDocuments(store);
                string name=WorkspaceDocuments.Leaf(item.Name);
                string path=WorkspaceDocuments.Available(writer.WorkFolder(active,true),name);
                LocalFiles.Write(path,s=>s.Write(bytes,0,bytes.Length),false);
                var info=new FileInfo(path);
                var row=new RelayExport{Job=active.Job,Project=active.Id,Path=path,Hash=item.Hash,Stamp=info.LastWriteTimeUtc.Ticks,Length=info.Length};
                store.Index.Exports.Add(row);
                try{store.Persist();}catch{store.Index.Exports.Remove(row);if(RelayFiles.Digest(path)==item.Hash)File.Delete(path);throw;}
                Capture(path,"還原副本",null,item.Key);return path;
            }
        }
        internal static void Show(IWin32Window parent,RelayController hub,RelayProject project,string focus,Action<string> opened)
        {
            if(project==null)return;
            var history=new DocumentEditions(hub.Store,project);var items=history.List();
            var selected=items.LastOrDefault(e=>focus!=null && (e.Turn==focus || e.Key==focus.ToUpperInvariant() || e.Name==Path.GetFileName(focus)));
            using(var sheet=new Form{MinimumSize=new System.Drawing.Size(520,400)}){
                var grid=QuotaToolUi.Layout(sheet,Loc.T("文件版本 · ")+project.Name,new System.Drawing.Size(780,560),48,-1,61);
                var picker=new SettingsChoice{Name="EditionPicker",DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill};
                var display=new RichTextBox{Dock=DockStyle.Fill,BackColor=Ui.Card,ForeColor=Ui.Ink,ReadOnly=true,BorderStyle=BorderStyle.None,DetectUrls=false,Font=Ui.Body};
                grid.Controls.Add(picker,0,0);grid.Controls.Add(display,0,1);
                var strip=new CommandStrip();grid.Controls.Add(strip,0,2);
                Action<bool> view=diff=>{
                    try{
                        var item=picker.SelectedItem as DocumentEdition;
                        if(item==null){display.Text=Loc.T("完成文件後會在此保留版本。");return;}
                        string body=history.Read(item);
                        var prev=items.TakeWhile(x=>x!=item).LastOrDefault(x=>x.Key==item.Key);
                        display.Text=!diff?body:prev==null?Loc.T("這是保留的第一版。"):RelayFiles.Difference(history.Read(prev),body);
                    }catch(Exception e){display.Text=Loc.Notice(RelayFiles.Scrub(e.Message));}
                };
                picker.SelectedIndexChanged+=(s,e)=>view(false);
                foreach(var item in items.AsEnumerable().Reverse())picker.Items.Add(item);
                if(items.Any())picker.SelectedItem=selected??items.Last();else view(false);
                strip.Add(WorkspaceFileUi.Button("EditionText",Loc.T("全文"),false,()=>view(false)));
                strip.Add(WorkspaceFileUi.Button("EditionDiff",Loc.T("與前版比較"),false,()=>view(true)));
                string restored=null;
                var restore=WorkspaceFileUi.Button("EditionRestore",Loc.T("還原為新檔"),true,()=>{
                    try{hub.Maintain(()=>restored=history.Restore((DocumentEdition)picker.SelectedItem));sheet.Close();}
                    catch(Exception ex){display.Text=Loc.Notice(RelayFiles.Scrub(ex.Message));}
                });restore.Enabled=items.Any();strip.Add(restore);
                sheet.ShowDialog(parent);if(restored!=null)opened(restored);
            }
        }
    }
}
