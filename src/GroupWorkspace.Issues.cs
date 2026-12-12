using System;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed partial class GroupWorkspace
    {
        private Button resolve;
        private Action resolveAction;

        private void ShowIssue(Exception error)
        {
            string message=RelayFiles.Scrub(error.Message);
            status.Text=Loc.Notice(message);
            if(resolve==null)return;
            string caption=Loc.T("查看詳情");
            Action next=()=>{using(var paper=new DocumentReader(Loc.T("工作提示"),Loc.Notice(message),false,null,null))paper.ShowDialog(this);};
            if(message.Contains("已鎖定的成員")){
                caption=Loc.T("調整分工");next=()=>ConfigureTeam(false);
            }else if(message.Contains("僅文字討論")){
                caption=Loc.T("工作設定");next=()=>MenuFor(settingsButton);
            }else if(message.Contains("執行者") || message.Contains("唯讀角色")){
                caption=Loc.T("指定執行者");next=()=>ConfigureTeam(false);
            }else if(message.Contains("臨時") || message.Contains("隱私")){
                caption=Loc.T("調整隱私");next=()=>MemoryCenter(null,true);
            }else if(message.Contains("輸出上限") || message.Contains("輸出限制")){
                caption=Loc.T("調整輸出上限");next=()=>RunSetting("WorkBudget");
            }else if(message.Contains("資料夾") || message.Contains("寫入權限")){
                caption=Loc.T("選擇資料夾");next=ChooseDocumentFolder;
            }else if(message.Contains("核對用量") || message.Contains("核對費用")){
                caption=Loc.T("查看用量");next=()=>RunSetting("WorkLedger");
            }else if(message.Contains("型號") || message.Contains("推理強度")){
                caption=settings.Single?Loc.T("調整型號"):Loc.T("調整分工");next=Configure;
            }else if(message.Contains("DeepSeek") && message.Contains("金鑰") && connect!=null){
                caption=Loc.T("連接金鑰");next=async ()=>{try{await connect(Services.DeepSeek,this);}catch(Exception ex){if(!IsDisposed)ShowIssue(ex);}};
            }
            status.ForeColor=Ui.Error;status.AccessibleDescription=message;
            resolve.Text=caption;resolveAction=next;resolve.Visible=true;
            if(fitWorkspace!=null)fitWorkspace();
        }

        // Changing a provider never submits the previous request or resolves an outstanding receipt.
        private void ReplaceModel(string id)
        {
            var p=Current;
            if(p==null || preparing || openingHistory || hub.Busy(p.Id))return;
            var record=hub.Cards.Read(p,false);
            var turn=record.Turns.FirstOrDefault(t=>t.Id==id);
            if(turn==null)return;
            var team=record.Crew;
            if(team!=null && team.InFlight!=null && team.InFlight==turn.Discussion){
                ConfigureTeam(false,team.Next);return;
            }
            if(!turn.Solo && turn.Discussion!=null){
                if(UsesRoles(record))ConfigureTeam(false);
                else EditTeam(p);
                return;
            }
            Navigate(WorkspaceView.Conversation);
            if(input.TextLength==0 && !string.IsNullOrWhiteSpace(turn.Message))input.Text=turn.Message;
            status.Text=Loc.T("選擇接手模型後可修改指示。送出前會顯示需要確認的交接內容。");
            provider.Focus();provider.DroppedDown=true;
        }
    }
}
