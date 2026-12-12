using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace QuotaDesk
{
    internal sealed partial class GroupWorkspace
    {
        private Dictionary<string,ReplyDocument> preparedReplies;
        private async void OpenLargeProject(RelayProject project,WorkspaceView prior,int generation)
        {
            try{
                while(!IsDisposed && projectLoad==generation){
                    long version=hub.Cards.VersionFor(project.Job);
                    var parsed=new Dictionary<string,ReplyDocument>();
                    var snapshot=await Task.Run(()=>{
                        var record=hub.Cards.ReadIndex(project);
                        if(record!=null && prior==WorkspaceView.Conversation){
                            foreach(var turn in record.Turns.Skip(Math.Max(0,record.Turns.Count-RecentTurns)))
                                if(turn.State=="已完成" && !string.IsNullOrWhiteSpace(turn.Reply) && !parsed.ContainsKey(turn.Reply))
                                    parsed.Add(turn.Reply,ReplyDocument.Parse(turn.Reply));
                        }
                        return record;
                    });
                    if(IsDisposed || projectLoad!=generation)return;
                    if(hub.Cards.VersionFor(project.Job)!=version)continue;
                    if(Current==null || Current.Job!=project.Job){openingHistory=false;Choose(null);return;}
                    var typed=input.Text;preparedReplies=parsed;viewState=snapshot;loadedVersion=version;openingHistory=false;
                    BindProject(project,prior,typed);return;
                }
            }catch(Exception ex){
                if(!IsDisposed && projectLoad==generation){
                    var issue=ex as MemoryStoreException;
                    if(issue!=null){BlockLoad(issue,openingHistory?input.Text:null);return;}
                    openingHistory=false;settingsButton.Enabled=workView.Enabled=true;UpdateButtons();
                    status.Text=Loc.T("無法載入工作紀錄。")+RelayFiles.Scrub(ex.Message);
                }
            }
        }

        // One pending UI callback at most, regardless of the number of tokens.
        // Never transport text in the callback: read the current project and
        // receipt again in case the user has navigated or the turn has ended.
        private int liveQueued;
        private void ReceiveLive(string id)
        {
            if(id!=projectId || !IsHandleCreated || IsDisposed ||
                System.Threading.Interlocked.Exchange(ref liveQueued,1)!=0)return;
            try{
                BeginInvoke((Action)(()=>{
                    System.Threading.Interlocked.Exchange(ref liveQueued,0);
                    if(IsDisposed || !Visible || openingHistory || loadFailure!=null || WindowState==System.Windows.Forms.FormWindowState.Minimized)return;
                    var sample=hub.LiveReply(projectId);
                    if(sample==null || sample.Job!=job)return;
                    if(activeView==WorkspaceView.Studio && crewPage!=null)crewPage.PresentLive(sample);
                    else if(activeView==WorkspaceView.Conversation){
                        if(history.HasPending(sample.Turn))history.ShowLive(sample);
                        else if(!refreshingIndex)TickWorkspace();
                    }
                }));
            }catch(InvalidOperationException){System.Threading.Interlocked.Exchange(ref liveQueued,0);}
        }
        private async void TickWorkspace()
        {
            if(IsDisposed || openingHistory || loadFailure!=null || refreshingIndex)return;
            refreshingIndex=true;int generation=projectLoad;
            try{
                var p=Current;
                if(activeView==WorkspaceView.Handoff || activeView==WorkspaceView.Studio && crewPage!=null && !crewPage.Projected){
                    projects.Enabled=create.Enabled=!preparing && (crewPage==null || !crewPage.InSession) && (p==null || !hub.Busy(p.Id));
                    clock.Interval=550;return;
                }
                if(p!=null){
                    long version=hub.Cards.VersionFor(p.Job);
                    if(loadedVersion!=version){
                        var next=await Task.Run(()=>hub.Cards.ReadIndex(p));
                        if(IsDisposed || generation!=projectLoad || openingHistory || hub.Cards.VersionFor(p.Job)!=version)return;
                        viewState=next;loadedVersion=version;
                    }
                }
                RefreshWork(false);
                if(activeView==WorkspaceView.Conversation)history.ShowLive(hub.LiveReply(projectId));
            }catch(Exception ex){
                if(IsDisposed || generation!=projectLoad || loadFailure!=null)return;
                var issue=ex as MemoryStoreException;
                if(issue!=null && !preparing && Current!=null && !hub.Busy(projectId)){
                    if(viewState!=null && !RelayFiles.HasCredential(input.Text))drafts[job]=input.Text;
                    BlockLoad(issue,null);
                }else status.Text=Loc.Notice(RelayFiles.Scrub(ex.Message));
            }
            finally{refreshingIndex=false;}
        }
    }
}
