using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class CardModelDialog : Form
    {
        private readonly RelayController hub;
        private readonly RelayProject project;
        private readonly string service, initial;
        private readonly bool edit, native;
        private readonly CancellationTokenSource lifetime=new CancellationTokenSource();
        private readonly ComboBox choices=new SettingsChoice{Name="ModelChoices",Dock=DockStyle.None,Anchor=AnchorStyles.Left|AnchorStyles.Right};
        private readonly TextBox custom=new TextBox{Name="ModelCustom",MaxLength=128,Anchor=AnchorStyles.Left|AnchorStyles.Right};
        private readonly Label source=Ui.Label("",Ui.Small,Ui.Muted), advice=Ui.Label("",Ui.Body,Ui.Ink), recommendation=Ui.Label("",Ui.Bold,Ui.Ink);
        private readonly Label pricing=Ui.Label("",Ui.Small,Ui.Muted);
        private readonly Button use,refresh;
        private CardModel suggested;
        private bool loading;
        internal string SelectedId;

        internal CardModelDialog(RelayController controller,RelayProject scope,string tool,bool modify,string current)
        {
            hub=controller;project=scope.Copy();service=tool;edit=modify;initial=current;
            native=tool==Services.Codex || tool==Services.Antigravity;
            var grid=QuotaToolUi.Layout(this,tool+" 型號",new Size(580,native?396:354),48,47,native?45:0,44,-1,45);
            var title=Ui.Label(tool+"  ·  選擇型號",Ui.Heading,Ui.Ink);grid.Controls.Add(title,0,0);
            var row=Ui.Table(3,1);Ui.Col(row,76);Ui.Col(row,-1);Ui.Col(row,81);Ui.Row(row,-1);
            choices.AccessibleName="可選型號";choices.DropDownStyle=ComboBoxStyle.DropDownList;choices.DropDownWidth=400;
            choices.Items.Add("沿用預設");choices.SelectedIndex=0;
            row.Controls.Add(Ui.Label("型號",Ui.Body,Ui.Ink),0,0);row.Controls.Add(choices,1,0);
            refresh=ActionButton("重讀清單","ModelRefresh",false,()=>LoadChoices());row.Controls.Add(refresh,2,0);grid.Controls.Add(row,0,1);
            var entry=Ui.Table(2,1);Ui.Col(entry,116);Ui.Col(entry,-1);Ui.Row(entry,-1);
            entry.Controls.Add(Ui.Label("自訂 CLI 型號",Ui.Small,Ui.Muted),0,0);custom.AccessibleName="自訂 CLI 型號代號";entry.Controls.Add(custom,1,0);
            entry.Visible=native;grid.Controls.Add(entry,0,2);
            source.Name="ModelSource";source.AccessibleName="型號清單來源";grid.Controls.Add(source,0,3);
            var panel=new Surface{Padding=new Padding(15,7,15,9),CornerRadius=17,Margin=new Padding(0,1,0,6)};
            var note=Ui.Table(2,3);Ui.Col(note,-1);Ui.Col(note,103);Ui.Row(note,37);Ui.Row(note,-1);Ui.Row(note,29);
            recommendation.Name="ModelRecommendation";advice.Name="ModelReason";pricing.Name="ModelPricing";
            note.Controls.Add(recommendation,0,0);use=ActionButton("採用建議","ModelUseSuggestion",false,()=>{
                if(suggested!=null){custom.Clear();choices.SelectedItem=suggested;ShowPrice();}
            });use.Enabled=false;note.Controls.Add(use,1,0);
            note.Controls.Add(advice,0,1);note.SetColumnSpan(advice,2);note.Controls.Add(pricing,0,2);note.SetColumnSpan(pricing,2);
            panel.Controls.Add(note);grid.Controls.Add(panel,0,4);
            var actions=Ui.Table(3,1);Ui.Col(actions,-1);Ui.Col(actions,86);Ui.Col(actions,122);Ui.Row(actions,-1);
            var cancel=ActionButton("取消","ModelCancel",false,Close);CancelButton=cancel;actions.Controls.Add(cancel,1,0);
            var apply=ActionButton("使用此型號","ModelApply",true,ApplySelection);AcceptButton=apply;actions.Controls.Add(apply,2,0);grid.Controls.Add(actions,0,5);
            if(native)custom.Text=initial??"";
            choices.SelectionChangeCommitted+=(s,e)=>{custom.Clear();ShowPrice();};
            choices.SelectedIndexChanged+=(s,e)=>ShowPrice();
            Shown+=(s,e)=>LoadChoices();
        }
        private static Button ActionButton(string text,string name,bool primary,Action action)
        {
            var b=(SoftButton)Ui.Button(text,primary,(s,e)=>action());b.Name=name;b.Dock=DockStyle.Fill;b.Margin=new Padding(3);
            b.Padding=Padding.Empty;b.Font=Ui.Small;b.AutoSize=false;b.Pill=true;return b;
        }
        private string Selection()
        {
            if(native && custom.Text.Trim().Length>0)return CardModels.ModelId(custom.Text);
            var item=choices.SelectedItem as CardModel;return item==null?null:item.Id;
        }
        private void ApplySelection()
        {
            try
            {
                if(!native && loading)return;
                SelectedId=Selection();DialogResult=DialogResult.OK;
            }
            catch(RelayRefused ex){source.Text=ex.Message;custom.Focus();}
        }
        private void ShowPrice()
        {
            if(native){pricing.Text="本輪使用 "+service+" 的 CLI 帳戶額度。";return;}
            var selected=choices.SelectedItem as CardModel;
            var rate=selected==null?CardModels.Rate(project,service,null):selected.Rate;
            if(rate==null)return;
            string basis=project.Rates.Any(r=>r.Service==service && r.Model==rate.Model && r.Valid && r.Currency==project.Currency)?"專案費率":service==Services.DeepSeek?"官方高峰價":"官方標準價";
            pricing.Text=rate.Model+" · "+basis+"／百萬 token · 輸入 "+rate.Input.ToString("0.##")+"／輸出 "+rate.Output.ToString("0.##")+" "+rate.Currency;
        }
        private async void LoadChoices()
        {
            if(loading || IsDisposed)return;
            loading=true;refresh.Enabled=false;source.Text="正在讀取型號清單…";
            string previous=choices.Items.Count==1?initial:(choices.SelectedItem as CardModel)==null?null:((CardModel)choices.SelectedItem).Id;
            string typed=custom.Text;
            try
            {
                var token=lifetime.Token;
                var models=await Task.Run(()=>hub.ListCardModels(service,project,token),token);
                if(IsDisposed || token.IsCancellationRequested)return;
                var selection=choices.SelectedItem as CardModel;
                if(selection!=null)previous=selection.Id;
                if(native && typed!=custom.Text)previous=null;
                choices.BeginUpdate();
                try
                {
                    choices.Items.Clear();choices.Items.Add("沿用預設");choices.Items.AddRange(models.Cast<object>().ToArray());
                    var found=models.FirstOrDefault(m=>m.Id==previous);
                    choices.SelectedIndex=found==null?0:choices.Items.IndexOf(found);
                    if(found!=null && custom.Text==typed && custom.Text==previous)custom.Clear();
                }
                finally{choices.EndUpdate();}
                string from=service==Services.Codex?"Codex CLI · model/list":service==Services.Antigravity?"Antigravity CLI · agy models":"專案費率及官方公開費率";
                source.Text=from+"  ·  "+models.Count+" 個型號"+(models.Count==0 && native?"。可填入官方型號代號。":"");
                DisplaySuggestion(models);
            }
            catch(Exception ex)
            {
                if(IsDisposed || lifetime.IsCancellationRequested)return;
                source.Text=RelayJson.Short(RelayFiles.Scrub(ex.Message),230);
                if(choices.Items.Count<=1)DisplaySuggestion(new List<CardModel>());
            }
            finally{if(!IsDisposed){loading=false;refresh.Enabled=true;ShowPrice();}}
        }
        private void DisplaySuggestion(IList<CardModel> options)
        {
            string why;suggested=CardModels.Suggest(options,edit,out why);use.Enabled=suggested!=null;
            recommendation.Text="建議型號  ·  "+(suggested==null?"沿用預設":suggested.Id);advice.Text=why;
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing && !IsDisposed){lifetime.Cancel();lifetime.Dispose();}
            base.Dispose(disposing);
        }
    }
}
