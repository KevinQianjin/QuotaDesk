using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed partial class GroupWorkspace
    {
        private string waitForPicker;
        private int pickerGeneration;
        internal bool ShowDeferredPicker()
        {
            if(openingHistory || waitForPicker==null)return false;
            var name=waitForPicker;waitForPicker=null;
            if(!GlassActive || pickerGeneration!=projectLoad || loadFailure!=null || ReviewPending)return false;
            RunSetting(name);return true;
        }
        internal void ClearDeferredPicker(){waitForPicker=null;}
        private Control nativeWorkspace;
        private bool projected;
        internal bool GlassActive {
            get{return projected;}
            set{
                projected=value;
                // Keep the controller and its clock alive. Hide only the WinForms
                // presentation tree. The 3D scene is hosted separately while live.
                if(nativeWorkspace!=null)nativeWorkspace.Visible=!value;
            }
        }
        internal bool GlassHasInput {get{return input.TextLength>0 || ReviewPending;}}
        internal string GlassRevision {get{return String.Join("|",projectId,job,lastView,status.Text,send.Text,send.Enabled,loadedVersion,openingHistory,ReviewPending);}}
        private sealed class GlassApproval
        {
            public string key,title,text;
            public bool inspect;
        }
        private GlassApproval glassApproval;
        internal bool ReviewPending {get{return pendingPreview!=null;}}
        internal void CancelGlassReview(){if(pendingPreview!=null)pendingPreview.TrySetResult(false);}
        internal bool GlassBusy {get{return preparing || openingHistory || (projectId!=null && hub.Busy(projectId));}}
        internal void StoreGlassDraft(){if(!hub.Store.ResetPending)Guard(SaveInput);}
        private static readonly string[] Commands={
            "WorkRename","WorkDelete","WorkFolder","WorkDetails","WorkLedger","WorkBudget","WorkImport","WorkspaceMemory",
            "WorkOpenFolder","WorkAttachments","CrewConfigure","SuggestTeam","SceneView","FileLocations",
            "CrewAppearance","WorkEdit","OpenEditions","GroupPreview","StopWorkspace"
        };
        private string outputJob,outputPath;
        private object ProjectLabels()
        {
            lock(hub.Store.Gate){
                return hub.Store.Index.Projects.Where(i=>!i.Closed && !i.HiddenFromList)
                    .OrderByDescending(i=>i.Draft!=null).ThenByDescending(i=>i.LastOpened)
                    .ThenByDescending(i=>i.Updated).ThenBy(i=>i.Name)
                    .Select(i=>new{id=i.Id,name=i.Name??i.ToString()}).ToArray();
            }
        }
        internal object GlassSnapshot(string page)
        {
            if(loadFailure!=null || openingHistory || settings==null)return new{loading=true,status=status.Text};
            var p=Current;
            var data=p==null?null:viewState;
            var visible=data==null?new List<CardTurn>():data.Turns.Where(x=>data.Journal.Visible(x)).ToList();
            int offset=Math.Max(0,visible.Count-historyLimit);
            var run=hub.ActiveWorkspace(projectId);
            var live=hub.LiveReply(projectId);
            var selected=settings.Solo;
            bool single=settings.Single && selected!=null;
            var rows=page=="files" && p!=null?hub.Documents.List(p):new List<RelayExport>();
            if(p==null){outputJob=outputPath=null;}
            else if(page=="files" && outputJob!=job){
                outputPath=null;
                try{outputPath=hub.Documents.WorkFolder(p,false);}
                catch(IOException){}catch(UnauthorizedAccessException){}catch(RelayRefused){}
                outputJob=job;
            }
            return new{
                project=projectId??"",name=p==null?"":p.Name,loading=false,
                projects=ProjectLabels(),
                turns=visible.Skip(offset).Select(x=>new{
                    id=x.Id,at=(x.Time-621355968000000000L)/10000L,author=x.Target,model=x.Model,effort=x.Effort,
                    message=x.Message,reply=x.Reply,note=string.IsNullOrEmpty(x.Note)?"":Loc.Notice(x.Note),
                    revision=x.Revision,sealedReply=x.ReplyHash!=null,error=x.State=="需處理" || x.State=="失敗" || x.State=="未確認"
                }).ToArray(),
                older=offset>0,draft=input.Text,service=single?selected.Service:"Team",
                model=single?selected.Model:"",effort=single?selected.Effort:"",
                status=status.Text,resolve=resolve!=null && resolveAction!=null?resolve.Text:null,busy=GlassBusy,paused=run!=null && run.Paused,
                canPause=run!=null && (run.CanGuide || run.Paused),canSend=send.Enabled,send=send.Text,
                live=live!=null && live.Job==job?live.Text:null,
                attachmentCount=p==null || p.Files==null?0:p.Files.Length,shared=share,folder=outputPath??"",
                files=rows.Select(x=>new{path=x.Path,name=Path.GetFileName(x.Path)}).ToArray(),preview=glassApproval
            };
        }
        internal string GlassNavigation(string current)
        {
            if(ReviewPending)return current=="work"?null:"work";
            if(openingHistory)return null;
            if(loadFailure!=null)return "native";
            if(activeView==WorkspaceView.Handoff || activeView==WorkspaceView.Drafts)return "tool";
            if(activeView==WorkspaceView.Files)return "files";
            if(activeView==WorkspaceView.Studio && current!="studio")return "studio";
            if(activeView==WorkspaceView.Conversation && current=="studio")return "work";
            return null;
        }
        // Reuse the running project's actual controls. The same page is returned
        // to the workspace when the glass dialog closes, including draft edits.
        internal void ShowGlassTool(Form owner)
        {
            var view=activeView;
            bool handoff=view==WorkspaceView.Handoff;
            Control content=handoff?(Control)handoffPage:versions.Parent==null?null:versions.Parent.Parent;
            if(content==null || content.IsDisposed || content.Parent==null){Navigate(WorkspaceView.Conversation);return;}
            var home=content.Parent;
            using(var window=new Form()){
                Ui.ConfigureForm(window,Loc.T(handoff?"工作交接":"定稿與草稿"),new Size(854,630));
                window.StartPosition=FormStartPosition.CenterParent;window.ShowInTaskbar=false;
                try{
                    window.Controls.Add(content);
                    content.Show();
                    window.ShowDialog(owner);
                }finally{
                    if(!IsDisposed && !home.IsDisposed && !content.IsDisposed){
                        home.Controls.Add(content);
                        if(activeView==view)Navigate(WorkspaceView.Conversation);
                    }
                }
            }
        }
        internal void PlaceGlassScene(Control host,string bounds)
        {
            if(activeView!=WorkspaceView.Studio || crewPage==null || crewPage.IsDisposed)return;
            var parts=bounds.Split(',');
            if(parts.Length!=4)return;
            int[] xy=new int[4];
            for(int i=0;i<4;i++)if(!int.TryParse(parts[i],out xy[i]) || xy[i]<0 || xy[i]>65535)return;
            var box=Rectangle.Intersect(host.ClientRectangle,new Rectangle(xy[0],xy[1],xy[2],xy[3]));
            if(box.Width<1 || box.Height<1)return;
            if(crewPage.Parent!=host){crewPage.Dock=DockStyle.None;host.Controls.Add(crewPage);}
            crewPage.Bounds=box;crewPage.Show();crewPage.BringToFront();
        }
        internal void ReleaseGlassScene()
        {
            if(crewPage==null || crewPage.IsDisposed || crewPage.Parent==viewHost)return;
            crewPage.Hide();viewHost.Controls.Add(crewPage);crewPage.Dock=DockStyle.Fill;
            if(activeView==WorkspaceView.Studio){crewPage.Show();crewPage.BringToFront();}
        }
        internal void RouteGlass(string action,string value,string extra,string id)
        {
            if(ReviewPending){
                if(glassApproval!=null && glassApproval.key==value && (action=="cancel" || action=="confirm"))
                    pendingPreview.TrySetResult(action=="confirm" && !glassApproval.inspect);
                return;
            }
            if(openingHistory || loadFailure!=null || id!=(projectId??""))return;
            var p=Current;
            switch(action){
                case "choose":
                    var chosen=hub.Store.Listed().FirstOrDefault(i=>i.Id==value);
                    if(chosen!=null && chosen.Id!=projectId && projects.Enabled)Choose(chosen);
                    break;
                case "new":if(create.Enabled){Choose(null);input.Clear();}break;
                case "provider":
                    if(!provider.Enabled || preparing)return;
                    if(value=="Team")provider.SelectedIndex=0;
                    else if(TaskRoutes.ServicesList.Contains(value))provider.SelectedItem=value;
                    break;
                case "configure":if(modelAction.Enabled)Configure();break;
                case "command":
                    if(!Commands.Contains(value))return;
                    RunSetting(value);outputJob=null;
                    break;
                case "draft":case "send":
                    if(value.Length>input.MaxLength && input.MaxLength>0)throw new RelayRefused(Loc.English?"This message is too long.":"訊息過長。");
                    if(input.Text!=value){input.Text=value;input.SelectionStart=input.TextLength;}
                    UpdateButtons();
                    if(action=="send" && send.Enabled)Start();
                    break;
                case "resolve":if(resolve!=null && resolveAction!=null)resolveAction();break;
                case "pause":
                    var run=hub.ActiveWorkspace(projectId);
                    if(run!=null && (run.Paused || run.CanGuide)){run.TogglePause();RefreshWork(true);}
                    break;
                case "older":historyLimit+=RecentTurns;break;
                case "blank":if(!GlassBusy)NewBlankFile();break;
                case "file":if(p!=null)GlassFile(p,value,extra);break;
                case "read":case "copy":case "fix":
                    if(p==null || viewState==null)return;
                    var turn=viewState.Turns.Find(x=>x.Id==value && viewState.Journal.Visible(x));
                    if(turn==null)return;
                    if(action=="read")WorkspaceFileUi.ReadReply(this,hub,p,value);
                    else if(action=="fix")FixTurn(value);
                    else{
                        var text=hub.Cards.FullReply(p,turn);
                        if(!string.IsNullOrEmpty(text))Clipboard.SetText(text);
                    }
                    break;
            }
        }
        private void GlassFile(RelayProject p,string file,string action)
        {
            // Only paths already registered to this exact project and job are valid.
            var item=hub.Documents.List(p).FirstOrDefault(x=>x.Path==file);
            if(item==null)return;
            if(action=="read"){WorkspaceFileUi.ReadFile(this,hub,p,item.Path);return;}
            if(action=="open"){WorkspaceDocuments.Open(hub.Documents.PathFor(p,item.Path));return;}
            if(action=="show"){WorkspaceDocuments.Reveal(hub.Documents.PathFor(p,item.Path));return;}
            if(GlassBusy)return;
            if(action=="rename"){
                var name=WorkspaceFileUi.NameDialog(this,Loc.T("重新命名文件"),Path.GetFileNameWithoutExtension(item.Path));
                if(name!=null)hub.Maintain(()=>hub.Documents.Rename(p,item.Path,name));
            }else if(action=="delete"){
                string path=WorkspaceDocuments.Resolve(item.Path),hash=RelayFiles.Digest(path);
                string prompt=hash=="-"?Loc.T("移除這筆已不存在的文件紀錄？"):Loc.T("將這份文件移至 Windows 資源回收筒？");
                if(MessageBox.Show(this,prompt+"\n\n"+path,Loc.T("刪除文件"),MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes)
                    hub.Maintain(()=>hub.Documents.Delete(p,path,hash,WorkspaceDocuments.Recycle));
            }
        }
    }
}
