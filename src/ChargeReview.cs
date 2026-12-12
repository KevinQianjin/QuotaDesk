using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class ChargeReview : Form
    {
        internal static Action<IWin32Window> For(RelayController hub,RelayProject project,string turnId)
        {
            if(project==null)return null;
            var turn=hub.Cards.Read(project,false).Turns.FirstOrDefault(t=>t.Id==turnId);
            var receipt=hub.Store.PendingCharge(project,turn);
            if(receipt==null)return null;
            return owner=>{using(var review=new ChargeReview(hub.Store,project,turn,receipt))review.ShowDialog(owner);};
        }

        internal ChargeReview(RelayStore store,RelayProject project,CardTurn turn,RelayReceipt receipt)
        {
            Name="ChargeReview";
            var grid=QuotaToolUi.Layout(this,Loc.T("核對上筆費用"),new Size(560,370),-1,30,39,44,50);
            MinimumSize=new Size(390,310);FormBorderStyle=FormBorderStyle.Sizable;MaximizeBox=true;
            string time=new DateTime(receipt.Time,DateTimeKind.Utc).ToLocalTime().ToString("yyyy/MM/dd HH:mm:ss");
            var info=new RichTextBox{Name="ChargeDetails",Dock=DockStyle.Fill,ReadOnly=true,BorderStyle=BorderStyle.None,DetectUrls=false,
                ScrollBars=RichTextBoxScrollBars.Vertical,BackColor=Ui.Card,ForeColor=Ui.Ink,Font=Ui.Body,
                Text=receipt.Service+" · "+receipt.Model+"\n"+time+"  ·  "+Loc.Phase(receipt.Step)+Loc.T("\n送出時預留 ")+receipt.Reserved.ToString("0.00####")+" "+receipt.Currency+
                    (string.IsNullOrEmpty(receipt.Reason)?"":"\n"+Loc.Notice(receipt.Reason))+(string.IsNullOrEmpty(receipt.RemoteId)?"":Loc.T("\n平台請求編號 ")+receipt.RemoteId)};
            grid.Controls.Add(info,0,0);
            grid.Controls.Add(Ui.Label(Loc.T("官方帳單上的實際費用（")+receipt.Currency+(Loc.English?")":"）"),Ui.Bold,Ui.Ink),0,1);
            var price=new TextBox{Name="BilledAmount",AccessibleName=Loc.T("已向平台核對的實際費用"),Dock=DockStyle.Fill,Font=Ui.Body,MaxLength=30};grid.Controls.Add(price,0,2);
            var hint=Ui.Label(Loc.T("查到這筆的實際金額再填寫。平台確認免費可填 0。"),Ui.Small,Ui.Muted);grid.Controls.Add(hint,0,3);
            var actions=new CommandStrip();grid.Controls.Add(actions,0,4);decimal actual=0;
            var platform=WorkspaceFileUi.Button("OfficialBilling",Loc.T("開啟官方平台"),false,()=>{
                try{string url=new Uri(Services.Url(receipt.Service,receipt.Currency=="USD")).GetLeftPart(UriPartial.Authority);
                    Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
                catch(Exception ex){hint.Text=Loc.Notice(RelayFiles.Scrub(ex.Message));}
            });
            var save=WorkspaceFileUi.Button("ConfirmCharge",Loc.T("確認金額"),true,()=>{
                try{
                    lock(store.Gate){
                        var current=store.Get(project.Id);
                        var pending=current==null?null:turn!=null?store.PendingCharge(current,turn):
                            store.RemovalReceipts(current).FirstOrDefault(r=>r.Id==receipt.Id && store.CanReview(r));
                        if(current==null || current.Job!=project.Job || pending==null || pending.Id!=receipt.Id)throw new RelayRefused("這筆費用已更新，請重新開啟帳目。");
                        store.Resolve(pending,actual);
                    }
                    DialogResult=DialogResult.OK;
                }catch(Exception ex){hint.Text=Loc.Notice(RelayFiles.Scrub(ex.Message));}
            });
            var close=WorkspaceFileUi.Button("CloseCharge",Loc.T("稍後處理"),false,()=>DialogResult=DialogResult.Cancel);
            actions.Add(platform);actions.Add(close,0,false,true);actions.Add(save);save.Enabled=false;CancelButton=close;
            price.TextChanged+=(s,e)=>{string n=price.Text.Trim();save.Enabled=decimal.TryParse(n,NumberStyles.AllowDecimalPoint,CultureInfo.CurrentCulture,out actual) ||
                decimal.TryParse(n,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out actual);};
            Action fit=()=>{if(IsHandleCreated)grid.RowStyles[4].Height=actions.RequiredHeight(Math.Max(1,grid.ClientSize.Width-grid.Padding.Horizontal))+6;};
            Shown+=(s,e)=>{fit();price.Focus();};grid.SizeChanged+=(s,e)=>fit();
        }
    }
}
