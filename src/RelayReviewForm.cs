using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class RelayReviewForm : Form
    {
        private sealed class Destination
        {
            internal string Label,Service,Currency;
            internal List<RelayRate> Rates;
            internal bool NeedsKey,WrongRegion;
            public override string ToString(){return Label;}
        }
        private readonly RelayController hub;
        private readonly RelayProject original;
        private readonly Func<string,IWin32Window,Task> connect;
        private readonly ComboBox destination=new ComboBox {Name="HandoffMethod",Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList};
        private readonly ListView files=new ListView {Name="HandoffFiles",Dock=DockStyle.Fill,View=View.Details,CheckBoxes=true,
            HideSelection=false,FullRowSelect=true,ShowItemToolTips=true};
        private readonly TextBox goal=new TextBox {Dock=DockStyle.Fill,AccessibleName="工作目標"};
        private readonly TextBox preview=new TextBox {Name="HandoffPreview",Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical};
        private readonly CheckBox share=new SettingsSwitch {Text="附上最近的對話文字",Name="HandoffShare"};
        private readonly Label info=Ui.Label("",Ui.Small,Ui.Ink), cost=Ui.Label("",Ui.Small,Ui.Ink);
        private readonly NumericUpDown budget=new NumericUpDown {Dock=DockStyle.Fill,Minimum=.01m,Maximum=1000000,DecimalPlaces=2,Increment=1m};
        private readonly Button action;
        private readonly Timer debounce=new Timer {Interval=120};
        private readonly TableLayoutPanel priceRow,grid;
        private bool loading=true;
        private int generation;
        internal RelayProject Selection;
        internal string Packet;
        internal bool Send;

        internal RelayReviewForm(RelayController controller,RelayProject project,CodexFileSuggestions suggestions,Func<string,IWin32Window,Task> connectAccount,bool forceFree=false)
        {
            hub=controller;original=project;connect=connectAccount;
            grid=QuotaToolUi.Layout(this,"確認交接",new Size(740,520),38,40,-1,38,38,38,52);
            FormBorderStyle=FormBorderStyle.Sizable;MinimumSize=new Size(490,400);
            grid.Controls.Add(Ui.Label(project.Name,Ui.Heading,Ui.Ink),0,0);
            grid.Controls.Add(Caption("工作目標",goal),0,1);goal.Text=project.Goal;
            var tabs=new TabControl {Dock=DockStyle.Fill};
            var filePage=new TabPage("交接檔案");var previewPage=new TabPage("將送出的內容");
            tabs.TabPages.Add(filePage);tabs.TabPages.Add(previewPage);
            filePage.Controls.Add(files);previewPage.Controls.Add(preview);grid.Controls.Add(tabs,0,2);
            files.Columns.Add("勾選可傳送及修訂的檔案",330);files.Columns.Add("辨識依據或略過原因",320);
            files.Resize+=(s,e)=>{int width=files.ClientSize.Width;if(width>200){files.Columns[0].Width=width*49/100;files.Columns[1].Width=width-files.Columns[0].Width-5;}};
            var all=suggestions.Files; var manual=new HashSet<string>(project.Files,StringComparer.OrdinalIgnoreCase);
            var omitted=new HashSet<string>(project.SkippedFiles??new string[0],StringComparer.OrdinalIgnoreCase);
            int selected=0;
            foreach(var f in all.OrderByDescending(f=>manual.Contains(f.Path)).ThenBy(f=>f.Problem!=null))
            {
                var item=new ListViewItem(new[]{f.Path,f.Problem??f.Reason}) {Tag=f,ToolTipText=f.Problem??(f.Path+" · "+f.Reason)};
                bool pick=f.Problem==null && (manual.Contains(f.Path) || (f.Use!=CodexUse.Mention && !omitted.Contains(f.Path))) && selected<100;
                files.Items.Add(item);item.Checked=pick;if(pick)selected++;
                if(f.Problem!=null)item.ForeColor=Ui.Muted;
            }
            var bar=Ui.Table(2,1);Ui.Col(bar,-52);Ui.Col(bar,-48);Ui.Row(bar,-1);
            string hint=all.Count==0?"這段對話沒有可辨識的工作檔，可匯出文字。":
                (suggestions.Limited?"已顯示部分候選檔案":"找到 "+all.Count+" 個候選檔案")+"，可取消勾選。";
            bar.Controls.Add(Ui.Label(hint,Ui.Small,Ui.Muted),0,0);
            bar.Controls.Add(share,1,0);share.Checked=project.ShareContext;grid.Controls.Add(bar,0,3);
            grid.Controls.Add(Caption("接手方式",destination),0,4);
            priceRow=Ui.Table(3,1);Ui.Col(priceRow,100);Ui.Col(priceRow,115);Ui.Col(priceRow,-1);Ui.Row(priceRow,-1);
            priceRow.Controls.Add(Ui.Label("工作預算上限",Ui.Small,Ui.Ink),0,0);priceRow.Controls.Add(budget,1,0);priceRow.Controls.Add(cost,2,0);
            budget.Value=Math.Max(budget.Minimum,Math.Min(budget.Maximum,project.Budget));
            grid.Controls.Add(priceRow,0,5);
            var footer=Ui.Table(3,1);Ui.Col(footer,-1);Ui.Col(footer,82);Ui.Col(footer,158);Ui.Row(footer,-1);
            footer.Controls.Add(info,0,0);var cancel=Ui.Button("取消",false,(s,e)=>Close());CancelButton=cancel;footer.Controls.Add(cancel,1,0);
            action=Ui.Button("免費匯出",true,(s,e)=>Finish());action.Name="HandoffConfirm";action.Enabled=false;footer.Controls.Add(action,2,0);
            grid.Controls.Add(footer,0,6);
            files.ItemCheck+=(s,e)=>{
                var f=(CodexFile)files.Items[e.Index].Tag;
                if(e.NewValue==CheckState.Checked && (f.Problem!=null || files.CheckedItems.Count>=100))e.NewValue=CheckState.Unchecked;
                InvalidatePreview();
            };
            files.ItemChecked+=(s,e)=>{
                if(e.Item.Checked && ((CodexFile)e.Item.Tag).Problem!=null)e.Item.Checked=false;
            };
            share.CheckedChanged+=(s,e)=>InvalidatePreview();goal.TextChanged+=(s,e)=>InvalidatePreview();
            budget.ValueChanged+=(s,e)=>InvalidatePreview();destination.SelectedIndexChanged+=(s,e)=>InvalidatePreview();
            debounce.Tick+=(s,e)=>{debounce.Stop();RefreshPreview();};
            Destinations(forceFree?"":null);loading=false;Shown+=(s,e)=>InvalidatePreview();
        }
        private static TableLayoutPanel Caption(string label,Control child)
        {
            var row=Ui.Table(2,1);Ui.Col(row,85);Ui.Col(row,-1);Ui.Row(row,-1);row.Controls.Add(Ui.Label(label,Ui.Body,Ui.Ink),0,0);row.Controls.Add(child,1,0);return row;
        }
        internal static RelayRate StandardRate(string service,string currency)
        {
            bool usd=currency=="USD";
            if(service==Services.Kimi)return new RelayRate {Service=service,Model="kimi-k3.1-pro",Currency=currency,Input=usd?2:13,
                Cached=usd?.2m:1.3m,Output=usd?10:68,CacheWrite=usd?2:13};
            return new RelayRate {Service=Services.DeepSeek,Model="deepseek-flash",Currency=currency,Input=usd?.3m:2m,Cached=usd?.006m:.04m,Output=usd?1.2m:8m};
        }
        private void Destinations(string prefer)
        {
            destination.Items.Clear();destination.Items.Add(new Destination {Label="免費匯出交接單"});
            var existing=original.Rates.Where(r=>r.Valid && r.Currency==original.Currency).ToList();
            foreach(string service in new[]{Services.DeepSeek,Services.Kimi})
            {
                var region=hub.Api.ConnectedRegion(service);
                var rates=existing.Where(r=>r.Service==service).ToList();
                bool configured=rates.Count>0;
                if(original.Paid && existing.Count>0 && !configured)continue;
                string money=configured || service==Services.DeepSeek?original.Currency:region==true?"USD":"CNY";
                if(!configured && money!=original.Currency && hub.Store.Entries(original.Job).Count>0)continue;
                if(!configured)rates.Add(StandardRate(service,money));
                if(configured && original.Paid)rates=existing.OrderByDescending(r=>r.Service==service).ToList();
                bool missing=!region.HasValue;
                bool wrong=service==Services.Kimi && region.HasValue && (region.Value?"USD":"CNY")!=money;
                destination.Items.Add(new Destination{Label=service+" · "+string.Join(" → ",rates.Select(r=>r.Model))+(missing?"（連接帳戶）":""),
                    Service=service,Currency=money,Rates=rates,NeedsKey=missing,WrongRegion=wrong});
            }
            int index=0;
            string preferred=prefer??(original.Paid && existing.Count>0?existing[0].Service:null);
            for(int i=1;i<destination.Items.Count;i++)if(((Destination)destination.Items[i]).Service==preferred){index=i;break;}
            destination.SelectedIndex=index;
        }
        private void InvalidatePreview()
        {
            if(loading || IsDisposed)return;
            generation++;Selection=null;Packet=null;action.Enabled=false;debounce.Stop();debounce.Start();
        }
        private RelayProject SelectedProject(Destination target)
        {
            var p=original.Copy();p.Goal=goal.Text.Trim();p.ShareContext=share.Checked;
            p.Files=files.CheckedItems.Cast<ListViewItem>().Select(i=>(CodexFile)i.Tag).Where(f=>f.Problem==null).Select(f=>f.Path).ToArray();
            p.SkippedFiles=files.Items.Cast<ListViewItem>().Where(i=>!i.Checked && ((CodexFile)i.Tag).Problem==null)
                .Select(i=>((CodexFile)i.Tag).Path).ToArray();
            if(target.Rates!=null){p.Currency=target.Currency;p.Budget=budget.Value;p.Rates=target.Rates;}
            return p;
        }
        private async void RefreshPreview()
        {
            var target=destination.SelectedItem as Destination;if(target==null || IsDisposed)return;
            bool paid=target.Rates!=null;
            grid.RowStyles[5].Height=paid?Math.Max(38,budget.PreferredHeight+7):0;
            priceRow.Visible=paid;cost.Text=paid?target.Currency+" · "+(original.Rates.Any(r=>r.Model==target.Rates[0].Model)?"沿用所設費率":(target.Service==Services.DeepSeek?"以官方高峰價估算":"以官方標準價估算")):"";
            bool fromThread=original.OriginalProvider==Services.Codex && !string.IsNullOrWhiteSpace(original.Thread);
            action.Text=target.NeedsKey?"連接 "+target.Service:!paid?"免費匯出":!fromThread && !original.SourceStopped?"已停筆，付費交接":"確認付費交接";
            int version=generation;var p=SelectedProject(target);info.Text="正在準備預覽…";
            try
            {
                string body=await Task.Run(()=>RelayFiles.Packet(p,hub.Store,true));
                if(IsDisposed || version!=generation)return;
                Selection=p;Packet=body;preview.Text=body;
                var why=paid && p.Draft!=null?"請先在「目前工作」查看已有的修訂草稿。":
                    target.WrongRegion?"這個 Kimi 帳戶的幣別與工作不同。請選擇其他接手方式。":
                    paid && !target.NeedsKey && p.Files.Length==0?"請勾選工作檔，或選「免費匯出交接單」。":
                    paid && !target.NeedsKey && p.Goal.Length==0?"請填工作目標。":
                    paid && !target.NeedsKey && fromThread && !p.SourceStopped?"Codex 仍在工作。可先匯出，停筆後再交接。":"";
                info.Text=why.Length>0?why:target.NeedsKey?"先連接此平台的 API 金鑰。":p.Files.Length+" 個檔案"+(paid?" · 確認後才呼叫模型":" · 儲存在本機");
                action.Enabled=why.Length==0 && (!target.NeedsKey || connect!=null);
            }
            catch(Exception ex){if(!IsDisposed && version==generation){info.Text=ex.Message;preview.Text=ex.Message;action.Enabled=false;}}
        }
        private async void Finish()
        {
            var target=destination.SelectedItem as Destination;
            if(Selection==null || Packet==null || target==null)return;
            if(target.NeedsKey)
            {
                action.Enabled=false;destination.Enabled=false;
                try{await connect(target.Service,this);if(!IsDisposed)Destinations(target.Service);}
                catch(Exception ex){if(!IsDisposed)info.Text=ex.Message;}
                finally{if(!IsDisposed){destination.Enabled=true;InvalidatePreview();}}return;
            }
            Send=target.Rates!=null;DialogResult=DialogResult.OK;
        }
        protected override void Dispose(bool disposing){if(disposing)debounce.Dispose();base.Dispose(disposing);}
    }
}
