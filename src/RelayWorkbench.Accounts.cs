using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed partial class RelayWorkbench
    {
        private readonly CheckBox paid=Switch(Loc.T("啟用付費 API")), automatic=Switch(Loc.T("授權範圍內自動接手")), apply=Switch(Loc.T("測試通過後自動套用")), gateway=Switch(Loc.T("啟用本機腳本入口"));
        private readonly NumericUpDown budget=Number(1000000,2,5), failLimit=Number(100,0,3), maxTokens=Number(131072,0,4096);
        private readonly ComboBox currency=Choice();
        private readonly DataGridView rates=new DataGridView();
        private readonly ListBox ledger=new ListBox { Dock=DockStyle.Fill,IntegralHeight=false };
        private readonly Label totals=Ui.Label("",Ui.Bold,Ui.Ink), gatewayAddress=Ui.Label("",Ui.Small,Ui.Ink), diskInfo=Ui.Label("",Ui.Body,Ui.Ink);
        private readonly TextBox scratch=Field();
        private readonly NumericUpDown days=Number(3650,0,30), historyMb=Number(10240,0,100), cacheMb=Number(65536,0,1024), port=Number(65535,0,19643);
        private DateTime lastLedgerRefresh;
        private string loadedCurrency;
        private bool showingRates;
        private void BuildRates()
        {
            var g=Page(Loc.T("模型與預算"),38,40,38,36,-1,40,37);
            g.Controls.Add(Line(paid,automatic,apply),0,0);
            currency.Items.AddRange(new[]{"CNY","USD"});
            g.Controls.Add(Line(Caption(Loc.T("預算提醒額"),budget),Caption(Loc.T("幣別"),currency)),0,1);
            g.Controls.Add(Line(Caption(Loc.T("同錯暫停次數"),failLimit),Caption(Loc.T("每筆輸出上限"),maxTokens)),0,2);
            g.Controls.Add(Ui.Label(Loc.T("依接手順序填模型及每百萬 token 的費率。勾選啟用，快取寫入欄填額外單價。"),Ui.Small,Ui.Muted),0,3);
            rates.Dock=DockStyle.Fill;rates.AllowUserToAddRows=false;rates.AllowUserToDeleteRows=false;rates.RowHeadersVisible=false;
            rates.BackgroundColor=Ui.Card;rates.DefaultCellStyle.BackColor=Ui.Card;rates.DefaultCellStyle.ForeColor=Ui.Ink;
            rates.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;rates.SelectionMode=DataGridViewSelectionMode.FullRowSelect;rates.MultiSelect=false;
            rates.Columns.Add(new DataGridViewCheckBoxColumn{ Name="enabled",HeaderText=Loc.T("啟用"),FillWeight=45 });
            foreach(string h in new[]{Loc.T("服務"),Loc.T("模型 ID"),Loc.T("輸入"),Loc.T("命中"),Loc.T("輸出"),Loc.T("寫入加價")})rates.Columns.Add(h,h);
            rates.Columns[1].ReadOnly=true;rates.Columns[2].FillWeight=180;
            foreach(DataGridViewColumn col in rates.Columns) col.SortMode=DataGridViewColumnSortMode.NotSortable;
            g.Controls.Add(rates,0,4);
            g.Controls.Add(Line(Button(Loc.T("優先使用所選模型"),()=>{
                if(rates.CurrentRow==null || rates.CurrentRow.Index==0)return;
                var v=rates.CurrentRow.Cells.Cast<DataGridViewCell>().Select(c=>c.Value).ToArray();
                rates.Rows.RemoveAt(rates.CurrentRow.Index);rates.Rows.Insert(0,v);rates.CurrentCell=rates.Rows[0].Cells[2];
            }),Button(Loc.T("DeepSeek 官方費率"),()=>OpenPricing(false)),Button(Loc.T("Kimi 官方費率"),()=>OpenPricing(true))),0,5);
            g.Controls.Add(Ui.Label(Loc.T("預算會預留進行中的請求。相同錯誤次數填 0 可關閉該項止損。"),Ui.Small,Ui.Muted),0,6);
            currency.SelectedIndexChanged+=(s,e)=>{
                if(showingRates || string.IsNullOrEmpty(loadedCurrency) || currency.Text==loadedCurrency)return;
                foreach(DataGridViewRow r in rates.Rows) for(int i=3;i<=6;i++)r.Cells[i].Value="0";
                loadedCurrency=currency.Text;
            };
        }
        private void OpenPricing(bool moon)
        {
            string url=moon?(currency.Text=="USD"?"https://platform.moonshot.ai/docs/pricing/chat":"https://platform.moonshot.cn/docs/pricing/chat"):
                (currency.Text=="USD"?"https://api-docs.deepseek.com/quick_start/pricing/":"https://api-docs.deepseek.com/zh-cn/quick_start/pricing/");
            Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
        }
        private void LoadRates(RelayProject p)
        {
            loadedPause=p.PausedAt;
            showingRates=true;
            try
            {
                paid.Checked=p.Paid;automatic.Checked=p.Auto;apply.Checked=p.Apply;gateway.Checked=p.AllowGateway;
                currency.SelectedIndex=p.Currency=="USD"?1:0;loadedCurrency=currency.Text;
                budget.Value=p.Budget;failLimit.Value=p.Failures;maxTokens.Value=p.MaxOutput;
                rates.Rows.Clear();
                foreach(var v in p.Rates)rates.Rows.Add(true,v.Service,v.Model,v.Input,v.Cached,v.Output,v.CacheWrite);
                foreach(var service in new[]{Services.Kimi,Services.DeepSeek}.Where(n=>!p.Rates.Any(r=>r.Service==n)))
                    rates.Rows.Add(false,service,service==Services.Kimi?"kimi-k3.1-pro":"deepseek-flash","0","0","0","0");
            }
            finally { showingRates=false; }
        }
        private void ReadRates(RelayProject p)
        {
            if(currency.Text!=p.Currency && hub.Store.Entries(p.Job).Count>0) throw new IOException("已有帳目的工作需沿用相同幣別，請建立下一項工作。");
            p.Currency=currency.Text;p.Budget=budget.Value;p.Failures=(int)failLimit.Value;p.MaxOutput=(int)maxTokens.Value;
            p.Paid=paid.Checked;p.Auto=automatic.Checked;p.Apply=apply.Checked;p.AllowGateway=gateway.Checked;
            var selected=new List<RelayRate>();rates.EndEdit();
            foreach(DataGridViewRow row in rates.Rows)
            {
                if(!object.Equals(row.Cells[0].Value,true))continue;
                var v=new RelayRate { Service=Convert.ToString(row.Cells[1].Value),Model=Convert.ToString(row.Cells[2].Value).Trim(),Currency=p.Currency };
                decimal[] prices=new decimal[4];
                for(int i=0;i<4;i++)
                    if(!decimal.TryParse(Convert.ToString(row.Cells[3+i].Value),NumberStyles.Number,CultureInfo.CurrentCulture,out prices[i]) || prices[i]<0 || prices[i]>1000000)
                        throw new IOException("請輸入有效的模型費率。");
                v.Input=prices[0];v.Cached=prices[1];v.Output=prices[2];v.CacheWrite=prices[3];
                if(!v.Valid || selected.Any(r=>r.Model==v.Model)) throw new IOException("請填入模型、輸入和輸出單價，並使用唯一模型 ID。");
                selected.Add(v);
            }
            if(p.Paid && (selected.Count==0 || p.MaxOutput<=0)) throw new IOException("啟用付費呼叫需要模型、費率及輸出上限。");
            p.Rates=selected;
        }
        private sealed class ReceiptLine
        {
            internal RelayReceipt Entry;
            public override string ToString()
            {
                var r=Entry;return new DateTime(r.Time,DateTimeKind.Utc).ToLocalTime().ToString("MM/dd HH:mm")+" · "+Loc.T(r.Source)+" / "+Loc.Phase(r.Step)+" · "+
                    r.Service+" · "+Loc.T(r.StatusLabel)+" · "+r.Cost.ToString("0.00")+" "+r.Currency+(string.IsNullOrEmpty(r.Error)?"":" · "+Loc.Notice(r.Detail??r.Error));
            }
        }
        private Button ledgerPause,resolveReceipt;
        private void BuildLedger()
        {
            var g=Page(Loc.T("帳目與腳本"),38,36,38,-1,42,42);
            var issueKey=Button(Loc.T("發給腳本識別碼…"),NewKey);var revokeKey=Button(Loc.T("撤銷識別碼…"),RevokeKey);
            Action showKeys=()=>{
                issueKey.Visible=gateway.Checked;
                revokeKey.Visible=gateway.Checked || (Current!=null && Current.Tokens.Count>0);
                gatewayAddress.Visible=gateway.Checked;
                g.RowStyles[1].Height=gateway.Checked?Math.Max(36,gatewayAddress.Font.Height+6):0;
            };
            g.Controls.Add(Line(gateway,issueKey,revokeKey),0,0);
            gateway.CheckedChanged+=(s,e)=>showKeys();
            tabs.SelectedIndexChanged+=(s,e)=>{if(tabs.SelectedIndex==3)showKeys();};
            jobs.SelectedIndexChanged+=(s,e)=>showKeys();showKeys();
            var balance=Ui.Table(2,1);Ui.Col(balance,-1);Ui.Col(balance,140);Ui.Row(balance,-1);
            ledgerPause=Button(Loc.T("暫停付費"),Pause);ledgerPause.Name="LedgerPausePaid";
            balance.Controls.Add(totals,0,0);balance.Controls.Add(ledgerPause,1,0);
            g.Controls.Add(gatewayAddress,0,1);g.Controls.Add(balance,0,2);g.Controls.Add(ledger,0,3);
            resolveReceipt=Button(Loc.T("核對費用"),Resolve);
            var details=Button(Loc.T("查看原因與用量"),()=>Details(PickReceipt()));
            g.Controls.Add(Line(details,resolveReceipt),0,4);
            ledger.SelectedIndexChanged+=(s,e)=>{
                var pick=ledger.SelectedItem as ReceiptLine;
                details.Enabled=pick!=null;
                resolveReceipt.Visible=pick!=null && (pick.Entry.Status=="失敗" || pick.Entry.Status=="已送出" || pick.Entry.Status=="待核對");
                if(pick!=null)resolveReceipt.Text=pick.Entry.Status=="失敗"?Loc.T("標記已處理"):Loc.T("核對費用");
            };
            details.Enabled=resolveReceipt.Visible=false;
            ledger.DoubleClick+=(s,e)=>{if(ledger.SelectedItem!=null)Safe(()=>Details(PickReceipt()));};
            g.Controls.Add(Button(Loc.T("查看帳戶餘額與未歸因差額"),()=>{
                string[] notes;
                lock(hub.Store.Gate) notes=hub.Store.Index.Balances.Select(b=>b.Service+" "+b.Currency+" · "+Loc.Notice(b.Note))
                    .Concat(hub.Store.Index.BalanceChanges.AsEnumerable().Reverse().Select(b=>LocalTime.Display(new DateTime(b.Time,DateTimeKind.Utc))+" · "+b.Service+" "+b.Currency+" · "+Loc.Notice(b.Note))).ToArray();
                ShowText(Loc.T("帳戶餘額核對"),notes.Length==0?Loc.T("等候官方餘額回報。"):string.Join(Environment.NewLine,notes));
            }),0,5);
        }
        private void NewKey()
        {
            Save();var p=Editable();
            if(!p.AllowGateway || !p.Paid || hub.GatewayProblem!=null)throw new IOException("請先啟用付費呼叫與本機入口，並確認入口地址。");
            var title=Input(Loc.T("腳本名稱"),"",false);if(string.IsNullOrWhiteSpace(title))return;
            var token=hub.Key(p,title);
            ShowText(Loc.T("腳本連線 · 請保存這次顯示的識別碼"),"Base URL\n"+hub.Address+"\n\nAPI key\n"+token+
                Loc.T("\n\n模型\n")+string.Join("、",p.Rates.Select(r=>r.Model))+Loc.T("\n\n可加 X-QuotaDesk-Step 標頭辨識步驟。"));
        }
        private void RevokeKey()
        {
            var p=Editable();string value=Input(Loc.T("要撤銷的腳本名稱"),string.Join("、",p.Tokens.Values),false);if(value==null)return;
            var ids=p.Tokens.Where(t=>t.Value==value).Select(t=>t.Key).ToList();
            if(ids.Count==0)throw new IOException("找不到此名稱。");
            foreach(var k in ids)p.Tokens.Remove(k);hub.Store.Put(p);
        }
        private RelayReceipt PickReceipt()
        {
            var item=ledger.SelectedItem as ReceiptLine;if(item==null)throw new IOException("請先選擇一筆帳目。");return item.Entry;
        }
        private void Details(RelayReceipt r)
        {
            if(r==null)return;
            string reason=string.IsNullOrEmpty(r.Reason)?"":"\n"+Loc.Notice(r.Reason);
            ShowText(Loc.T("原因與用量"),r.Service+" · "+r.Model+"\n"+Loc.T(r.Source)+" · "+Loc.Phase(r.Step)+"\n"+Loc.T(r.StatusLabel)+reason+Loc.T("\n\n輸入 ")+r.Input+Loc.T(" · 快取命中 ")+r.Cached+
                Loc.T(" · 快取寫入 ")+r.CacheWrite+Loc.T(" · 輸出 ")+r.Output+Loc.T("\n估算 ")+r.Cost.ToString("0.00")+" "+r.Currency+
                Loc.T("\n送出時預留 ")+r.Reserved.ToString("0.00")+" "+r.Currency+Loc.T("\n本步驟嘗試 ")+r.Attempt+Loc.T(" 次\n平台回應編號 ")+r.RemoteId+
                (r.Rate==null?"":Loc.T("\n每百萬 token 單價 · 輸入 ")+r.Rate.Input+Loc.T(" ／ 命中 ")+r.Rate.Cached+Loc.T(" ／ 輸出 ")+r.Rate.Output+Loc.T(" ／ 寫入加價 ")+r.Rate.CacheWrite));
        }
        private void Resolve()
        {
            var r=PickReceipt();
            if(r.Status=="失敗")hub.Store.Resolve(r,null);
            else
            {
                string raw=Input(Loc.T("已向平台核對的實際費用（")+r.Currency+"）","",false);if(raw==null)return;
                decimal n;if(!decimal.TryParse(raw,out n) || n<0)throw new IOException("請輸入平台實際計費金額。");
                hub.Store.Resolve(r,n);
            }
            lastLedgerRefresh=DateTime.MinValue;RefreshStatus();
        }
        private void BuildStorage()
        {
            var g=Page(Loc.T("儲存空間"),40,40,40,40,40,40,-1);
            g.Controls.Add(Caption(Loc.T("暫存資料夾"),scratch),0,0);
            g.Controls.Add(Button(Loc.T("選擇暫存磁碟或資料夾…"),()=>{using(var f=new FolderBrowserDialog())if(f.ShowDialog(this)==DialogResult.OK)scratch.Text=f.SelectedPath;}),0,1);
            g.Controls.Add(Caption(Loc.T("驗證上限（MB）"),cacheMb),0,2);g.Controls.Add(Caption(Loc.T("已完成紀錄天數"),days),0,3);
            g.Controls.Add(Caption(Loc.T("歷史上限（MB）"),historyMb),0,4);g.Controls.Add(Caption(Loc.T("本機入口連接埠"),port),0,5);
            g.Controls.Add(diskInfo,0,6);
        }
        private void LoadStorage(RelayProject p)
        { scratch.Text=p.Scratch;cacheMb.Value=p.ScratchMb;days.Value=hub.Store.Index.HistoryDays;historyMb.Value=hub.Store.Index.HistoryMb;port.Value=hub.Store.Index.Port; }
        private void ReadStorage(RelayProject p)
        {
            p.Scratch=RelayFiles.Root(scratch.Text);p.ScratchMb=(long)cacheMb.Value;
            if(p.ScratchMb<1 || days.Value<1 || historyMb.Value<1 || port.Value<1024)throw new IOException("空間及保留期至少為 1，連接埠須介於 1024 和 65535。");
            lock(hub.Store.Gate) { hub.Store.Index.HistoryDays=(int)days.Value;hub.Store.Index.HistoryMb=(int)historyMb.Value;hub.Store.Index.Port=(int)port.Value; }
        }
        private void RefreshStatus()
        {
            var p=Current;
            ledgerPause.Visible=p!=null && !p.Closed && p.Paid;
            if(p==null) {state.Text=Loc.T("選「新增專案」開始");return;}
            state.Text=(hub.Busy(p.Id)?Loc.T("處理中 · "):"")+(p.Progress.Length>0?p.Progress:Loc.T("工作已就緒"));
            state.AccessibleDescription=p.Progress;
            if(tabs.SelectedIndex==3 && (DateTime.UtcNow-lastLedgerRefresh).TotalSeconds>2)
            {
                lastLedgerRefresh=DateTime.UtcNow;
                gatewayAddress.Text=!p.AllowGateway || !p.Paid?Loc.T("儲存已啟用的付費與腳本設定後會顯示本機位址。"):hub.GatewayProblem??hub.Address;
                var rows=hub.Store.Entries(p.Job);
                var pick=ledger.SelectedItem as ReceiptLine;
                ledger.BeginUpdate();ledger.Items.Clear();
                foreach(var r in rows.Reverse().Take(500))ledger.Items.Add(new ReceiptLine{Entry=r});
                if(pick!=null)ledger.SelectedIndex=ledger.Items.Cast<ReceiptLine>().ToList().FindIndex(r=>r.Entry.Id==pick.Entry.Id);
                ledger.EndUpdate();
                decimal actual=rows.Sum(r=>r.Cost);
                totals.Text=Loc.T("估算 ")+actual.ToString("0.00")+Loc.T(" · 預留 ")+(RelayStore.Held(rows)-actual).ToString("0.00")+Loc.T(" / 預算 ")+p.Budget.ToString("0.00")+" "+p.Currency;
            }
            if(tabs.SelectedIndex==4 && (DateTime.UtcNow-lastLedgerRefresh).TotalSeconds>5)
            {
                lastLedgerRefresh=DateTime.UtcNow;long active=0,archive=0,tmp=0;
                foreach(var item in hub.Store.Projects())
                {
                    if(item.Draft!=null)
                    {
                        var draft=RelayJson.Load<RelayDraft>(item.Draft);
                        if(draft!=null)tmp+=RelayRunner.Bytes(draft.Folder);
                    }
                    if(!item.Closed)active+=RelayRunner.Bytes(hub.Store.JobDir(item.Job));
                }
                archive=Math.Max(0,RelayRunner.Bytes(Path.Combine(hub.Store.Home,"jobs"))-active);
                diskInfo.Text=string.Format(Loc.T("進行中 {0:0.00} MB　歷史 {1:0.00} MB　驗證暫存 {2:0.00} MB"),active/1000000m,archive/1000000m,tmp/1000000m);
            }
        }
    }
}
