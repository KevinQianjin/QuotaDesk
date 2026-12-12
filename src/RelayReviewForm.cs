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
        private readonly RelayPacketPreview formatted=new RelayPacketPreview();
        private readonly Label route=Ui.Label("",Ui.Small,Ui.Muted);
        private readonly PictureBox sourceMark=new PictureBox{Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,Padding=new Padding(5)};
        private readonly PictureBox targetMark=new PictureBox {Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,Padding=new Padding(6)};
        private readonly TextBox goal=new TextBox {Name="HandoffGoal",Dock=DockStyle.Fill,AccessibleName=Loc.T("工作目標")};
        private readonly TextBox preview=new TextBox {Name="HandoffPreview",Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical};
        private readonly CheckBox share=new SettingsSwitch {Text=Loc.T("附上最近的對話文字"),Name="HandoffShare"};
        private readonly Label info=Ui.Label("",Ui.Small,Ui.Ink), cost=Ui.Label("",Ui.Small,Ui.Ink);
        private readonly NumericUpDown budget=new NumericUpDown {Dock=DockStyle.Fill,Minimum=0m,Maximum=1000000,DecimalPlaces=2,Increment=1m};
        private readonly Button action,nativeShortcut,modelButton;
        private readonly Dictionary<string,string> models=new Dictionary<string,string>(),efforts=new Dictionary<string,string>();
        private readonly TableLayoutPanel destinationRow;
        private readonly Timer debounce=new Timer {Interval=120};
        private readonly TableLayoutPanel priceRow,grid;
        private bool loading=true;
        private int generation;
        internal RelayProject Selection;
        internal string Packet;
        internal bool Send;
        internal CardPreview CardSelection;

        internal RelayReviewForm(RelayController controller,RelayProject project,CodexFileSuggestions suggestions,Func<string,IWin32Window,Task> connectAccount,bool forceFree=false,string preferredTarget=null)
        {
            hub=controller;original=project;connect=connectAccount;
            foreach(var choice in hub.Cards.Read(project).EffortChoices)efforts[choice.Key]=choice.Value;
            foreach(var choice in hub.Cards.Read(project).ModelChoices)models[choice.Key]=choice.Value;
            grid=QuotaToolUi.Layout(this,Loc.T("確認交接"),new Size(820,580),65,39,-1,36,38,38,46);
            FormBorderStyle=FormBorderStyle.Sizable;MinimumSize=new Size(490,400);
            var head=Ui.Table(4,1);Ui.Col(head,54);Ui.Col(head,23);Ui.Col(head,54);Ui.Col(head,-1);Ui.Row(head,-1);
            if(project.OriginalProvider==Services.Codex || project.OriginalProvider==Services.Antigravity)sourceMark.Image=QuotaRing.Mark(project.OriginalProvider);
            head.Controls.Add(sourceMark,0,0);head.Controls.Add(Ui.Label("→",Ui.Bold,Ui.Muted),1,0);head.Controls.Add(targetMark,2,0);
            var titles=Ui.Table(1,2);Ui.Col(titles,-1);Ui.Row(titles,-1);Ui.Row(titles,24);titles.Padding=new Padding(8,0,0,1);
            titles.Controls.Add(Ui.Label(project.Name,Ui.Heading,Ui.Ink),0,0);titles.Controls.Add(route,0,1);head.Controls.Add(titles,3,0);grid.Controls.Add(head,0,0);
            goal.Margin=new Padding(3,2,3,2);goal.Anchor=AnchorStyles.Left|AnchorStyles.Right;goal.Dock=DockStyle.None;
            grid.Controls.Add(Caption(Loc.T("工作目標"),goal),0,1);goal.Text=project.Goal;
            var tabs=new TabControl {Dock=DockStyle.Fill};
            var visualPage=new TabPage(Loc.T("交接預覽"));var filePage=new TabPage(Loc.T("選擇檔案"));var previewPage=new TabPage(Loc.T("工作內容原文"));
            tabs.TabPages.AddRange(new[]{visualPage,filePage,previewPage});visualPage.Controls.Add(formatted);
            var fileArea=Ui.Table(1,2);Ui.Col(fileArea,-1);Ui.Row(fileArea,-1);Ui.Row(fileArea,38);
            fileArea.Controls.Add(files,0,0);
            var add=Ui.Button(Loc.T("加入專案內的檔案…"),false,(s,e)=>AddFiles(suggestions));add.Dock=DockStyle.Right;
            add.AutoSize=true;fileArea.Controls.Add(add,0,1);
            filePage.Controls.Add(fileArea);previewPage.Controls.Add(preview);grid.Controls.Add(tabs,0,2);
            files.Columns.Add(Loc.T("勾選可傳送及修訂的檔案"),330);files.Columns.Add(Loc.T("辨識依據或略過原因"),320);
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
            string hint=suggestions.Limited?Loc.T("已顯示部分候選檔，可在「選擇檔案」補選。"):Loc.T("可在「選擇檔案」增減這次傳送的檔案。");
            bar.Controls.Add(Ui.Label(hint,Ui.Small,Ui.Muted),0,0);
            bar.Controls.Add(share,1,0);share.Checked=project.ShareContext;
            share.Visible=!string.IsNullOrWhiteSpace(project.Context) || !string.IsNullOrWhiteSpace(project.Evidence);grid.Controls.Add(bar,0,3);
            string owner=hub.Cards.Read(original).Owner;
            string other=owner==Services.Codex?Services.Antigravity:owner==Services.Antigravity?Services.Codex:null;
            destinationRow=Ui.Table(4,1);Ui.Col(destinationRow,57);Ui.Col(destinationRow,-1);Ui.Col(destinationRow,150);Ui.Col(destinationRow,98);Ui.Row(destinationRow,-1);
            destinationRow.Controls.Add(Ui.Label(Loc.T("交給"),Ui.Body,Ui.Ink),0,0);destinationRow.Controls.Add(destination,1,0);
            nativeShortcut=Ui.Button(Loc.T("改選 ")+other,false,(s,e)=>{
                foreach(Destination option in destination.Items)if(option.Service==other){destination.SelectedItem=option;break;}
            });
            nativeShortcut.Name="HandoffNativeShortcut";nativeShortcut.Tag=other;nativeShortcut.AutoSize=false;nativeShortcut.Dock=DockStyle.Fill;
            modelButton=Ui.Button(Loc.T("選型號 ▾"),false,(s,e)=>PickModel());modelButton.Name="HandoffModel";modelButton.AutoSize=false;modelButton.Dock=DockStyle.Fill;modelButton.Padding=Padding.Empty;
            destinationRow.Controls.Add(modelButton,3,0);destinationRow.Controls.Add(nativeShortcut,2,0);grid.Controls.Add(destinationRow,0,4);
            priceRow=Ui.Table(3,1);Ui.Col(priceRow,100);Ui.Col(priceRow,115);Ui.Col(priceRow,-1);Ui.Row(priceRow,-1);
            priceRow.Controls.Add(Ui.Label(Loc.T("預算提醒額"),Ui.Small,Ui.Ink),0,0);priceRow.Controls.Add(budget,1,0);priceRow.Controls.Add(cost,2,0);
            budget.Value=Math.Max(budget.Minimum,Math.Min(budget.Maximum,project.Budget));
            grid.Controls.Add(priceRow,0,5);
            var footer=Ui.Table(3,1);Ui.Col(footer,-1);Ui.Col(footer,82);Ui.Col(footer,158);Ui.Row(footer,-1);
            footer.Controls.Add(info,0,0);var cancel=Ui.Button(Loc.T("取消"),false,(s,e)=>Close());CancelButton=cancel;footer.Controls.Add(cancel,1,0);
            action=Ui.Button(Loc.T("免費匯出"),true,(s,e)=>Finish());action.Name="HandoffConfirm";action.Enabled=false;footer.Controls.Add(action,2,0);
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
            var last=RelayStore.LastHandoff(hub.Store.Entries(project.Job));
            Destinations(forceFree?"":preferredTarget??(last!=null && last.Failed?"":null));loading=false;
            destinationRow.SizeChanged+=(s,e)=>FitDestinations(destination.SelectedItem as Destination);
            Shown+=(s,e)=>{if(goal.TextLength==0)goal.Focus();else tabs.Focus();goal.DeselectAll();InvalidatePreview();};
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
            destination.Items.Clear();destination.Items.Add(new Destination {Label=Loc.T("免費匯出交接單")});
            var existing=original.Rates.Where(r=>r.Valid && r.Currency==original.Currency).ToList();
            foreach(string service in new[]{Services.DeepSeek,Services.Kimi})
            {
                var region=hub.Api.ConnectedRegion(service);
                var rates=existing.Where(r=>r.Service==service).ToList();
                bool configured=rates.Count>0;
                if(original.Paid && existing.Count>0 && !configured && service!=Services.DeepSeek)continue;
                string money=configured || service==Services.DeepSeek?original.Currency:region==true?"USD":"CNY";
                if(!configured && money!=original.Currency && hub.Store.Entries(original.Job).Count>0)continue;
                if(!configured)rates.Add(StandardRate(service,money));
                if(configured && original.Paid)rates=existing.OrderByDescending(r=>r.Service==service).ToList();
                bool missing=!region.HasValue;
                bool wrong=service==Services.Kimi && region.HasValue && (region.Value?"USD":"CNY")!=money;
                destination.Items.Add(new Destination{Label=service+" · "+string.Join(" → ",rates.Select(r=>r.Model))+(missing?Loc.T("（連接帳戶）"):""),
                    Service=service,Currency=money,Rates=rates,NeedsKey=missing,WrongRegion=wrong});
            }
            foreach(string service in new[]{Services.Codex,Services.Antigravity})
                destination.Items.Add(new Destination{Service=service,Label=service+Loc.T(" · 官方 CLI")});
            int index=0;
            string preferred=prefer??(original.Paid && existing.Count>0?existing[0].Service:null);
            for(int i=1;i<destination.Items.Count;i++)if(((Destination)destination.Items[i]).Service==preferred){index=i;break;}
            destination.SelectedIndex=index;
        }
        private void PickModel()
        {
            var target=destination.SelectedItem as Destination;if(target==null || !TaskRoutes.ServicesList.Contains(target.Service))return;
            string current;models.TryGetValue(target.Service,out current);
            string strength;efforts.TryGetValue(target.Service,out strength);
            using(var dialog=new CardModelDialog(hub,SelectedProject(target),target.Service,files.CheckedItems.Count>0,current,strength))
                if(dialog.ShowDialog(this)==DialogResult.OK){models[target.Service]=dialog.SelectedId;efforts[target.Service]=dialog.SelectedEffort;InvalidatePreview();}
        }
        private void AddFiles(CodexFileSuggestions suggestions)
        {
            using(var dialog=new OpenFileDialog{InitialDirectory=original.Root,Multiselect=true,Title=Loc.T("加入這個專案內的檔案")})
            {
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                int accepted=0;
                foreach(string path in dialog.FileNames)
                {
                    suggestions.Add(path,null,CodexUse.Manual);
                    var file=suggestions.Files.Find(f=>string.Equals(System.IO.Path.Combine(original.Root,f.Path.Replace('/',System.IO.Path.DirectorySeparatorChar)),path,StringComparison.OrdinalIgnoreCase));
                    if(file==null)continue;
                    var row=files.Items.Cast<ListViewItem>().FirstOrDefault(i=>i.Text.Equals(file.Path,StringComparison.OrdinalIgnoreCase));
                    if(row==null){row=new ListViewItem(new[]{file.Path,file.Problem??file.Reason}){Tag=file};files.Items.Add(row);}
                    if(file.Problem==null && (row.Checked || files.CheckedItems.Count<100)){row.Checked=true;accepted++;}
                }
                if(accepted<dialog.FileNames.Length)MessageBox.Show(this,Loc.T("部分檔案無法加入。可選此專案內最多 100 個支援的工作檔。"),Loc.T("選擇檔案"));
            }
        }
        private void InvalidatePreview()
        {
            if(loading || IsDisposed)return;
            generation++;Selection=null;Packet=null;CardSelection=null;action.Enabled=false;preview.Clear();formatted.Waiting(Loc.T("正在準備預覽…"));debounce.Stop();debounce.Start();
        }
        private RelayProject SelectedProject(Destination target)
        {
            var p=original.Copy();p.Goal=goal.Text.Trim();p.ShareContext=share.Checked;
            p.Files=files.CheckedItems.Cast<ListViewItem>().Select(i=>(CodexFile)i.Tag).Where(f=>f.Problem==null).Select(f=>f.Path).ToArray();
            p.SkippedFiles=files.Items.Cast<ListViewItem>().Where(i=>!i.Checked && ((CodexFile)i.Tag).Problem==null)
                .Select(i=>((CodexFile)i.Tag).Path).ToArray();
            if(target.Rates!=null)
            {
                p.Currency=target.Currency;p.Budget=budget.Value;string id;
                if(target.Service!=Services.DeepSeek || !models.TryGetValue(target.Service,out id) || id==null)p.Rates=target.Rates;
            }
            return p;
        }
        private void FitDestinations(Destination target)
        {
            if(target==null || nativeShortcut==null || modelButton==null)return;
            bool model=target.Service==Services.Codex || target.Service==Services.Antigravity || target.Service==Services.DeepSeek;
            int shortcutWidth=Math.Max(135,TextRenderer.MeasureText(nativeShortcut.Text,nativeShortcut.Font).Width+18);
            int modelWidth=Math.Max(94,TextRenderer.MeasureText(modelButton.Text,modelButton.Font).Width+18);
            bool shortcut=nativeShortcut.Tag!=null && (string)nativeShortcut.Tag!=target.Service &&
                destinationRow.Width>shortcutWidth+modelWidth+TextRenderer.MeasureText(Loc.T("Antigravity CLI 選擇接手工具"),destination.Font).Width+85;
            nativeShortcut.Visible=shortcut;modelButton.Visible=model;
            destinationRow.ColumnStyles[2].Width=shortcut?shortcutWidth:0;destinationRow.ColumnStyles[3].Width=model?modelWidth:0;
        }
        private async void RefreshPreview()
        {
            var target=destination.SelectedItem as Destination;if(target==null || IsDisposed)return;
            bool paid=target.Rates!=null;bool native=target.Service==Services.Codex || target.Service==Services.Antigravity;
            string model=null;if(target.Service!=null)models.TryGetValue(target.Service,out model);
            bool cardRoute=native || (target.Service==Services.DeepSeek && model!=null);
            FitDestinations(target);
            grid.RowStyles[5].Height=paid?Math.Max(38,budget.PreferredHeight+7):0;
            priceRow.Visible=paid;cost.Text=paid?target.Currency+" · "+(original.Rates.Any(r=>r.Model==target.Rates[0].Model)?Loc.T("沿用所設費率"):(target.Service==Services.DeepSeek?Loc.T("以官方高峰價估算"):Loc.T("以官方標準價估算"))):"";
            bool fromThread=original.OriginalProvider==Services.Codex && !string.IsNullOrWhiteSpace(original.Thread);
            action.Text=target.NeedsKey?Loc.T("連接 ")+target.Service:native?(original.OriginalProvider==Services.Antigravity && !original.SourceStopped?Loc.T("停筆後交給 "):Loc.T("交給 "))+target.Service:!paid?Loc.T("免費匯出"):!fromThread && !original.SourceStopped?Loc.T("已停筆，付費交接"):Loc.T("確認付費交接");
            int version=generation;var p=SelectedProject(target);info.Text=Loc.T("正在準備預覽…");
            if(cardRoute && paid)
            {
                var chosenRate=CardModels.Rate(p,target.Service,model);
                cost.Text=chosenRate.Model+Loc.T(" · 每百萬 token 輸入 ")+chosenRate.Input+Loc.T("／輸出 ")+chosenRate.Output+" "+chosenRate.Currency;
            }
            sourceMark.Image=string.IsNullOrEmpty(p.OriginalProvider) || !TaskRoutes.ServicesList.Contains(p.OriginalProvider)?null:QuotaRing.Mark(p.OriginalProvider);
            targetMark.Image=paid || native?QuotaRing.Mark(target.Service):null;
            route.Text=(string.IsNullOrWhiteSpace(p.OriginalProvider)?Loc.T("本機"):p.OriginalProvider)+"  →  "+(paid?string.Join(" → ",target.Rates.Select(r=>r.Service+" · "+r.Model)):native?target.Service+" CLI":Loc.T("本機交接單"))+"　·　"+p.Files.Length+Loc.T(" 個檔案");
            try
            {
                if(cardRoute && string.IsNullOrWhiteSpace(p.Goal))throw new RelayRefused("請在「工作目標」寫下要交給 "+target.Service+Loc.T(" 的事。"));
                var parts=new List<RelayPacketPart>();
                CardPreview card=null;string strength=null;if(target.Service!=null)efforts.TryGetValue(target.Service,out strength);
                string body=await Task.Run(()=>{
                    if(!cardRoute)return RelayFiles.Packet(p,hub.Store,true,parts);
                    var request=new CardRequest{Target=target.Service,Model=model,Effort=strength,Edit=p.Files.Length>0,Message=p.Goal};
                    card=hub.Cards.Prepare(p,hub.Cards.Read(p),request,parts);
                    parts.Add(new RelayPacketPart{Title=Loc.T("本輪原文"),Kind="任務對話",Body=card.Body});
                    return card.Body;
                });
                if(IsDisposed || version!=generation)return;
                if(card!=null)
                {
                    sourceMark.Image=QuotaRing.Mark(card.Source);
                    route.Text=card.Source+"  →  "+target.Service+" · "+(card.Rate==null?CardModels.Label(card.Request.Model):card.Rate.Model)+CardModels.EffortLabel(card.Request.Effort)+"　·　"+p.Files.Length+Loc.T(" 個檔案")+
                        (card.Fallback==null?"":Loc.T("　·　額度用完可轉 ")+card.Fallback);
                }
                CardSelection=card;Selection=p;Packet=body;preview.Text=body;
                formatted.Present(parts,card!=null?card.Instruction:paid?RelayRunner.HandoffInstruction:null);
                var why=(paid || native) && p.Draft!=null?Loc.T("請先在「目前工作」查看已有的修訂草稿。"):
                    target.WrongRegion?Loc.T("這個 Kimi 帳戶的幣別與工作不同。請選擇其他接手方式。"):
                    paid && !cardRoute && !target.NeedsKey && p.Files.Length==0?Loc.T("請勾選工作檔，或選「免費匯出交接單」。"):
                    paid && !target.NeedsKey && p.Goal.Length==0?Loc.T("請填工作目標。"):
                    (paid || native) && !target.NeedsKey && fromThread && !p.SourceStopped?Loc.T("Codex 仍在工作。可先匯出，停筆後再交接。"):"";
                info.Text=why.Length>0?why:target.NeedsKey?Loc.T("先連接此平台的 API 金鑰。"):p.Files.Length+Loc.T(" 個檔案")+(paid?Loc.T(" · 確認後才呼叫模型"):native?(p.Files.Length==0?Loc.T(" · 問答，使用 ")+target.Service+Loc.T(" 帳戶額度"):Loc.T(" · 修改先保留為草稿")):Loc.T(" · 儲存在本機"));
                action.Enabled=why.Length==0 && (!target.NeedsKey || connect!=null);
            }
            catch(Exception ex){if(!IsDisposed && version==generation){info.Text=Loc.Notice(ex.Message);preview.Text=Loc.Notice(ex.Message);formatted.Waiting(Loc.Notice(ex.Message));action.Enabled=false;}}
        }
        private async void Finish()
        {
            var target=destination.SelectedItem as Destination;
            if(Selection==null || Packet==null || target==null)return;
            if(target.NeedsKey)
            {
                action.Enabled=false;destination.Enabled=false;
                try{await connect(target.Service,this);if(!IsDisposed)Destinations(target.Service);}
                catch(Exception ex){if(!IsDisposed)info.Text=Loc.Notice(ex.Message);}
                finally{if(!IsDisposed){destination.Enabled=true;InvalidatePreview();}}return;
            }
            Send=target.Rates!=null;DialogResult=DialogResult.OK;
        }
        protected override void Dispose(bool disposing){if(disposing)debounce.Dispose();base.Dispose(disposing);}
    }
}
