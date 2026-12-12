using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed partial class GroupWorkspace
    {
        private MemoryStoreException loadFailure;
        private TableLayoutPanel recovery;
        private Label recoveryTitle;
        private RichTextBox recoveryText;
        private Button recoveryDocuments;
        private string recoveryFolder;
        private readonly Dictionary<string,string> delayedInput=new Dictionary<string,string>();

        private void BuildRecovery(Control canvas)
        {
            recovery=Ui.Table(1,3);recovery.Name="MemoryRecovery";recovery.BackColor=Ui.Card;
            recovery.Margin=Padding.Empty;recovery.Padding=new Padding(12);
            Ui.Col(recovery,-1);Ui.Row(recovery,Ui.Heading.Height+16);Ui.Row(recovery,-1);Ui.Row(recovery,48);
            recoveryTitle=Ui.Label("",Ui.Heading,Ui.Ink);recoveryTitle.AutoEllipsis=true;
            recovery.Controls.Add(recoveryTitle,0,0);
            recoveryText=LocalLocations.PathField("MemoryDiagnostic");
            recoveryText.AccessibleName=Loc.T("記憶庫診斷");recovery.Controls.Add(recoveryText,0,1);
            var actions=new CommandStrip{Name="MemoryActions"};
            actions.Add(ActionButton("MemoryLocation",Loc.T("記憶庫位置"),false,()=>Guard(()=>{
                if(loadFailure!=null)WorkspaceDocuments.OpenFolder(Path.GetDirectoryName(loadFailure.FilePath));
            })));
            recoveryDocuments=ActionButton("MemoryDocuments",Loc.T("文件資料夾"),false,()=>Guard(()=>{
                if(loadFailure!=null && recoveryFolder!=null)WorkspaceDocuments.OpenFolder(recoveryFolder);
            }));
            actions.Add(recoveryDocuments);
            actions.Add(ActionButton("MemoryNew",Loc.T("新增工作"),false,()=>Guard(()=>Choose(null))));
            actions.Add(ActionButton("MemoryRetry",Loc.T("重試開啟"),true,()=>Guard(()=>{
                var p=Current;
                if(p==null || p.Job!=job || p.Closed || p.HiddenFromList){Choose(null);return;}
                if(loadFailure!=null && !File.Exists(loadFailure.FilePath)){
                    BlockLoad(new MemoryStoreException(loadFailure.FilePath,"missing-file",14),null);return;
                }
                Choose(p);
            })),0,false,true);
            recovery.Controls.Add(actions,0,2);
            Action fit=()=>{
                if(!recovery.Visible || !recovery.IsHandleCreated || recovery.Width<1)return;
                int w=Math.Max(1,recovery.ClientSize.Width-recovery.Padding.Horizontal);
                recovery.RowStyles[0].Height=recoveryTitle.Font.Height+16;
                recovery.RowStyles[2].Height=actions.RequiredHeight(w)+4;
            };
            recovery.SizeChanged+=(s,e)=>fit();recovery.VisibleChanged+=(s,e)=>fit();
            actions.MetricsChanged+=fit;canvas.Controls.Add(recovery);fit();
        }

        // Leave the selected project visible, but never bind another project's
        // draft, autosave defaults, or re-poll an unreadable record on every tick.
        private void BlockLoad(MemoryStoreException problem,string typed)
        {
            loadFailure=problem;openingHistory=false;
            if(!string.IsNullOrEmpty(typed) && job!=null && !RelayFiles.HasCredential(typed)){
                string before;delayedInput.TryGetValue(job,out before);delayedInput[job]=before+typed;
            }
            history.ClearForLoad();history.FullHistory=null;input.Clear();
            preparedReplies=null;viewState=null;loadedVersion=-1;lastView=historyStamp=null;
            teamRequested=false;welcome.Visible=false;older.Visible=false;
            send.Enabled=provider.Enabled=modelAction.Enabled=files.Enabled=settingsButton.Enabled=workView.Enabled=false;
            projects.Enabled=create.Enabled=true;LoadProjects();
            Navigate(WorkspaceView.Conversation);
            workView.Visible=false;status.Text="";resolveAction=null;resolve.Visible=false;
            if(recovery==null)BuildRecovery(chatRows.Parent.Parent);
            recoveryFolder=null;
            var selected=Current;
            if(selected!=null && selected.Job==job){
                try{
                    var path=selected.OutputFolder??hub.Documents.WorkFolder(selected,false);
                    if(Directory.Exists(path))recoveryFolder=path;
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
            recoveryDocuments.Visible=recoveryFolder!=null;
            recoveryTitle.Text=problem.Personal?Loc.T("無法開啟個人偏好"):Loc.T("暫時無法開啟專案");
            recoveryText.Text=problem.Reason+"\n\n"+Loc.T("已暫停自動儲存。可以重試或切換到其他專案。")+
                "\n\n"+problem.Diagnostic+"\n"+problem.FilePath;
            recoveryText.Select(0,0);recoveryText.ScrollToCaret();
            recovery.Visible=true;recovery.BringToFront();fitWorkspace();
        }
    }
}
