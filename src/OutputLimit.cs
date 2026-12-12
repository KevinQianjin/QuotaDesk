using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class OutputLimit : Form
    {
        internal OutputLimit(RelayController hub,RelayProject project,CardTurn turn,bool canRetry)
        {
            Name="OutputLimit";
            var grid=QuotaToolUi.Layout(this,Loc.T("調整 DeepSeek 輸出上限"),new Size(540,272),-1,30,42,52);
            var info=Ui.Label(project.Name+"  ·  "+turn.Phase+"\n"+turn.Note,Ui.Body,Ui.Ink);grid.Controls.Add(info,0,0);
            grid.Controls.Add(Ui.Label(Loc.T("每次回覆的 token 上限"),Ui.Bold,Ui.Ink),0,1);
            var value=new NumericUpDown{Name="TurnTokens",Minimum=1,Maximum=131072,Value=Math.Max(1,Math.Min(131072,project.MaxOutput)),ThousandsSeparator=true,Dock=DockStyle.Top};
            grid.Controls.Add(value,0,2);
            Action<bool> apply=retry=>{
                try{
                    lock(hub.Store.Gate){
                        var p=hub.Store.Get(project.Id);if(p==null || p.Job!=project.Job || p.Closed || hub.Busy(p.Id))throw new RelayRefused("工作已變更或正在執行。");
                        var state=hub.Cards.Read(p,false);
                        if(!state.Turns.Any(t=>t.Id==turn.Id && t.State=="需處理" && t.FinishReason=="length") ||
                            retry && (state.Crew==null || state.Crew.InFlight!=turn.Discussion))throw new RelayRefused("這一步已更新，請返回工作台。");
                        var next=p.Copy();next.MaxOutput=decimal.ToInt32(value.Value);hub.Store.Put(next);
                    }
                    DialogResult=retry?DialogResult.Retry:DialogResult.OK;
                }catch(Exception ex){info.Text=Loc.Notice(RelayFiles.Scrub(ex.Message));}
            };
            var bar=new CommandStrip();grid.Controls.Add(bar,0,3);
            var back=WorkspaceFileUi.Button("CancelLimit",Loc.T("取消"),false,()=>DialogResult=DialogResult.Cancel);bar.Add(back,0,false,true);CancelButton=back;
            bar.Add(WorkspaceFileUi.Button("SaveLimit",Loc.T("儲存設定"),!canRetry,()=>apply(false)));
            if(canRetry)bar.Add(WorkspaceFileUi.Button("RetryLimit",Loc.T("儲存並重試此步"),true,()=>apply(true)));
            Action fit=()=>{if(IsHandleCreated)grid.RowStyles[3].Height=bar.RequiredHeight(Math.Max(1,grid.Width-grid.Padding.Horizontal))+6;};
            VisibleChanged+=(s,e)=>fit();grid.SizeChanged+=(s,e)=>fit();
        }
    }
}
