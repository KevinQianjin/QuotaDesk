using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class DiscussionSetupDialog : Form
    {
        private readonly ComboBox[] providers=new ComboBox[3];
        private readonly string[] ids=new string[3],strengths=new string[3];
        private readonly ComboBox chair=new SettingsChoice{Name="DiscussionChair",Anchor=AnchorStyles.Left|AnchorStyles.Right,DropDownStyle=ComboBoxStyle.DropDownList};
        private readonly CheckBox quote=new SettingsSwitch{Name="DiscussionQuote",Dock=DockStyle.Fill};
        private string chairModel,chairEffort;
        private readonly TextBox topic=new TextBox{Name="DiscussionTopic",Multiline=true,MaxLength=6000,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical};
        private readonly NumericUpDown rounds=new NumericUpDown{Name="DiscussionRounds",Minimum=1,Maximum=3,Value=1,Dock=DockStyle.None,Anchor=AnchorStyles.Left|AnchorStyles.Right};
        private readonly CheckBox share=new SettingsSwitch{Name="DiscussionShare",Text="附上此任務的交接內容",Dock=DockStyle.Fill};
        private readonly Label count=Ui.Label("",Ui.Small,Ui.Muted);
        internal string Topic{get{return topic.Text;}}
        internal int Rounds{get{return (int)rounds.Value;}}
        internal bool Share{get{return share.Checked;}}
        internal bool Cite{get{return quote.Checked;}}
        internal DiscussionSeat Summary{get{return TaskRoutes.ServicesList.Contains(chair.Text)?new DiscussionSeat{Service=chair.Text,Model=chairModel,Effort=chairEffort}:null;}}
        internal DiscussionSeat[] Seats{get{return providers.Select((p,i)=>new DiscussionSeat{Service=p.Text,Model=ids[i],Effort=strengths[i]}).Where(s=>TaskRoutes.ServicesList.Contains(s.Service)).ToArray();}}

        internal DiscussionSetupDialog(RelayController hub,RelayProject project,string initial,DiscussionSeat origin,string quoteSource,bool quoteSelected,GroupSettings saved=null,bool produce=false,bool settingsOnly=false)
        {
            var grid=QuotaToolUi.Layout(this,settingsOnly?"參與模型與推理強度":"模型討論",new Size(690,settingsOnly?430:560),settingsOnly?0:40,settingsOnly?0:-1,37,46,46,46,46,44,settingsOnly?0:47,48);
            grid.Controls.Add(Ui.Label(produce?"這次要做出什麼成果？":"想讓模型討論什麼？",Ui.Heading,Ui.Ink),0,0);
            topic.Text=initial??"";topic.Font=Ui.Body;topic.AccessibleName="討論議題";grid.Controls.Add(topic,0,1);if(settingsOnly){topic.Visible=false;grid.GetControlFromPosition(0,0).Visible=false;}
            grid.Controls.Add(Ui.Label("發言順序",Ui.Bold,Ui.Ink),0,2);
            var record=hub.Cards.Read(project);var stored=record.ModelChoices;
            for(int i=0;i<providers.Length;i++)
            {
                int slot=i;var row=Ui.Table(3,1);Ui.Col(row,63);Ui.Col(row,-1);Ui.Col(row,-1);Ui.Row(row,-1);
                row.Controls.Add(Ui.Label("第 "+(i+1)+" 位",Ui.Small,Ui.Muted),0,0);
                var provider=new SettingsChoice{Name="DiscussionProvider"+i,Anchor=AnchorStyles.Left|AnchorStyles.Right,DropDownStyle=ComboBoxStyle.DropDownList};
                provider.AccessibleName="第 "+(i+1)+" 位的工具";providers[i]=provider;
                if(i==2)provider.Items.Add("不加入");provider.Items.AddRange(TaskRoutes.ServicesList.Cast<object>().ToArray());
                var choose=DiscussionButton("選型號","DiscussionModel"+i,false);
                Action refresh=()=>{choose.Enabled=TaskRoutes.ServicesList.Contains(provider.Text);choose.Text=choose.Enabled?"型號 · "+CardModels.Label(ids[slot])+CardModels.EffortLabel(strengths[slot])+" ▾":"選型號";};
                choose.Click+=(s,e)=>{
                    using(var d=new CardModelDialog(hub,project,provider.Text,produce,ids[slot],strengths[slot]))
                        if(d.ShowDialog(this)==DialogResult.OK){ids[slot]=d.SelectedId;strengths[slot]=d.SelectedEffort;refresh();}
                };
                provider.SelectedIndexChanged+=(s,e)=>{stored.TryGetValue(provider.Text,out ids[slot]);record.EffortChoices.TryGetValue(provider.Text,out strengths[slot]);refresh();UpdateCount();};
                provider.SelectedItem=i==0?origin.Service:i==1?(origin.Service==Services.Codex?Services.Antigravity:Services.Codex):"不加入";
                if(i==0){ids[i]=origin.Model;strengths[i]=origin.Effort;refresh();}
                if(saved!=null && saved.Seats!=null && i<saved.Seats.Length){var seat=saved.Seats[i];provider.SelectedItem=seat.Service;ids[i]=seat.Model;strengths[i]=seat.Effort;refresh();}
                row.Controls.Add(provider,1,0);row.Controls.Add(choose,2,0);grid.Controls.Add(row,0,3+i);
            }
            var chairRow=Ui.Table(3,1);Ui.Col(chairRow,63);Ui.Col(chairRow,-1);Ui.Col(chairRow,-1);Ui.Row(chairRow,-1);
            chairRow.Controls.Add(Ui.Label("總結",Ui.Bold,Ui.Ink),0,0);chair.AccessibleName="總結交給";
            chair.Items.Add("沿用第 1 位");chair.Items.AddRange(TaskRoutes.ServicesList.Cast<object>().ToArray());chairRow.Controls.Add(chair,1,0);
            var chooseChair=DiscussionButton("選型號","DiscussionChairModel",false);chairRow.Controls.Add(chooseChair,2,0);
            Action refreshChair=()=>{chooseChair.Enabled=Summary!=null;chooseChair.Text=chooseChair.Enabled?"型號 · "+CardModels.Label(chairModel)+CardModels.EffortLabel(chairEffort)+" ▾":"沿用第 1 位的型號";};
            chair.SelectedIndexChanged+=(s,e)=>{stored.TryGetValue(chair.Text,out chairModel);record.EffortChoices.TryGetValue(chair.Text,out chairEffort);refreshChair();UpdateCount();};
            chooseChair.Click+=(s,e)=>{using(var d=new CardModelDialog(hub,project,chair.Text,produce,chairModel,chairEffort))
                if(d.ShowDialog(this)==DialogResult.OK){chairModel=d.SelectedId;chairEffort=d.SelectedEffort;refreshChair();}};
            chair.SelectedIndex=0;
            if(saved!=null){rounds.Value=Math.Max(1,Math.Min(3,saved.Rounds));if(saved.Summary!=null){chair.SelectedItem=saved.Summary.Service;chairModel=saved.Summary.Model;chairEffort=saved.Summary.Effort;refreshChair();}}
            grid.Controls.Add(chairRow,0,6);
            var timing=Ui.Table(3,1);Ui.Col(timing,63);Ui.Col(timing,66);Ui.Col(timing,-1);Ui.Row(timing,-1);
            timing.Controls.Add(Ui.Label("輪數",Ui.Body,Ui.Ink),0,0);timing.Controls.Add(rounds,1,0);count.Name="DiscussionCount";timing.Controls.Add(count,2,0);
            rounds.ValueChanged+=(s,e)=>UpdateCount();UpdateCount();grid.Controls.Add(timing,0,7);
            var sharing=Ui.Table(2,1);Ui.Col(sharing,-1);Ui.Col(sharing,-1);Ui.Row(sharing,-1);
            share.Margin=quote.Margin=Padding.Empty;share.BackColor=quote.BackColor=Ui.Page;
            quote.Text="引用"+(quoteSource??"最近回覆");quote.Visible=quoteSource!=null;quote.Checked=quoteSelected && quoteSource!=null;sharing.Controls.Add(share,0,0);sharing.Controls.Add(quote,1,0);grid.Controls.Add(sharing,0,8);
            var actions=Ui.Table(3,1);Ui.Col(actions,-1);Ui.Col(actions,86);Ui.Col(actions,126);Ui.Row(actions,-1);
            var cancel=DiscussionButton("取消","DiscussionCancel",false);cancel.DialogResult=DialogResult.Cancel;CancelButton=cancel;
            if(settingsOnly){sharing.Visible=false;Text="參與模型與推理強度";}
            var next=DiscussionButton(settingsOnly?"使用設定":"預覽討論","DiscussionPreview",true);next.DialogResult=DialogResult.OK;
            next.Enabled=settingsOnly || !string.IsNullOrWhiteSpace(topic.Text);topic.TextChanged+=(s,e)=>next.Enabled=settingsOnly || !string.IsNullOrWhiteSpace(topic.Text);
            actions.Controls.Add(cancel,1,0);actions.Controls.Add(next,2,0);grid.Controls.Add(actions,0,9);
            ReadingLayout.PinActions(this,grid,1,settingsOnly?0:72);
        }
        private void UpdateCount()
        {
            int n=providers.Count(p=>p!=null && TaskRoutes.ServicesList.Contains(p.Text));
            count.Text="  "+n+" 位輪流發言，"+(Summary==null?"第 1 位":chair.Text)+" 總結。最多 "+(n*Rounds+1)+" 次呼叫。";
        }
        internal static Button DiscussionButton(string text,string name,bool primary)
        {
            var b=(SoftButton)Ui.Button(text,primary,null);b.Name=name;b.Dock=DockStyle.Fill;b.AutoSize=false;b.Padding=Padding.Empty;
            b.Margin=new Padding(3);b.Pill=true;return b;
        }
    }

    internal sealed class DiscussionConfirmDialog : Form
    {
        internal DiscussionConfirmDialog(DiscussionPlan plan,RelayStore store,bool inspectOnly=false,CrewPreparation brief=null)
        {
            bool transfer=brief==null && plan.Switching && !inspectOnly;
            var title=brief!=null?"團隊分工與共享原文":inspectOnly?"本輪會送出的內容":transfer?"確認模型交接":"開始模型討論";
            var grid=QuotaToolUi.Layout(this,title,new Size(704,502),54,-1,50);
            grid.Controls.Add(Ui.Label(title,Ui.Heading,Ui.Ink),0,0);
            var content=Ui.Table(1,2);Ui.Col(content,-1);Ui.Row(content,45);Ui.Row(content,-1);
            var strip=Ui.Table(2,1);Ui.Col(strip,238);Ui.Col(strip,-1);Ui.Row(strip,-1);
            var sections=new SegmentedBar("TransferPages",transfer?"交接摘要":"模型與預算","共享原文");strip.Controls.Add(sections,0,0);content.Controls.Add(strip,0,0);
            var stack=new Panel{Dock=DockStyle.Fill,Padding=new Padding(0,8,0,4)};
            var schedule=new Panel{Dock=DockStyle.Fill};var packet=new Panel{Dock=DockStyle.Fill};
            stack.Controls.Add(packet);stack.Controls.Add(schedule);packet.Visible=false;
            sections.Changed+=()=>{bool raw=sections.SelectedIndex==1;packet.Visible=raw;schedule.Visible=!raw;if(raw)packet.BringToFront();else schedule.BringToFront();};
            content.Controls.Add(stack,0,1);grid.Controls.Add(content,0,1);
            var lines=new List<string>();
            if(brief!=null)lines.Add(brief.Schedule);
            else{
            lines.Add(plan.Sharing);
            if(plan.Switching){lines.Add("上一輪");lines.Add(plan.PreviousRoute);lines.Add("");lines.Add("這一輪");lines.Add(plan.Route);lines.Add("");}
            lines.AddRange(new[]{plan.Topic,"",plan.Single?"本輪模型":plan.Produce?"撰寫、審閱與定稿順序":"每輪發言順序"});
            lines.AddRange(plan.Seats.Select((seat,i)=>(i+1)+".  "+seat.Label+(plan.Produce?(i==0?"  ·  撰寫":"  ·  審閱"):"")));
            lines.Add("");lines.Add(plan.Single?"本輪 1 次發言。":plan.Rounds+" 輪討論，加上 "+plan.Summarizer.Label+" 的總結，最多 "+(plan.Calls+(plan.ContinueLong?plan.PaidCalls*2:0))+" 次呼叫。");
            if(plan.PaidCalls>0)
            {
                decimal held=RelayStore.Held(store.Entries(plan.Project.Job).Where(r=>r.Currency==plan.Project.Currency));
                lines.Add("DeepSeek 最多 "+plan.PaidCalls*(plan.ContinueLong?3:1)+" 次"+(plan.ContinueLong?"（含付費續寫）":"")+"。距離工作預算提醒額 "+Math.Max(0,plan.Project.Budget-held).ToString("0.00")+" / "+plan.Project.Budget.ToString("0.00")+" "+plan.Project.Currency+"。");
                foreach(var rate in plan.Seats.Concat(new[]{plan.Summarizer}).Where(s=>s.Rate!=null).Select(s=>s.Rate).GroupBy(r=>r.Model).Select(g=>g.First()))
                    lines.Add(rate.Model+" · 每百萬 token 未快取輸入 "+rate.Input+"／輸出 "+rate.Output+" "+rate.Currency);
            }
            if(plan.Summarizer.Rate==null || plan.Seats.Any(s=>s.Rate==null))lines.Add("CLI 由你的本機帳戶處理及計費。CLI 用量另計。");
            lines.Add(plan.InWorkspace?"結果會儲存在這項工作，可從同一處繼續。":"結束後可帶著總結回到 "+plan.ReturnTo.Label+" 繼續這項任務。");
            if(plan.Produce)lines.Add(plan.FileDraft?"最後一位將提交檔案草稿。套用前可核對每個差異。":"最終成稿可從工作區的「成果」查看。");
            lines.Add("");lines.Add("開始後，所選平台會處理以下資料。請只加入你有權轉交的內容。");
            lines.Add(plan.InWorkspace?"「共享原文」列出本輪要求、引用及隨附的工作紀錄。":plan.Share?"每位參與者都會收到「共享原文」中的任務內容。":(plan.Excerpt.Length>0?"每位參與者都會收到議題與你選取的回覆。":"每位參與者都會收到這個議題。"));
            if(!plan.Single)lines.Add("之後的發言者還會收到前面每則發言的前 "+plan.ExcerptLimit.ToString("N0")+" 字。你可以在任務卡隨時停止討論。");
            if(plan.WorkFolder!=null){lines.Add("");lines.Add("本機工作資料夾（本輪定稿工具使用）");lines.Add(plan.WorkFolder);}
            if(plan.LocalTarget!=null){lines.Add("");lines.Add("本機文件位置");lines.Add(plan.LocalTarget);}
            }
            schedule.Controls.Add(Reader("DiscussionSchedule",string.Join("\n",lines)));
            packet.Controls.Add(Reader("DiscussionPacket",brief==null?plan.Body:brief.Packet));
            var actions=new CommandStrip();
            var back=DiscussionSetupDialog.DiscussionButton("返回修改","DiscussionBack",false);back.DialogResult=DialogResult.Retry;
            var start=DiscussionSetupDialog.DiscussionButton(inspectOnly?"返回工作區":brief!=null?"確認並開始":transfer?(plan.PaidCalls>0?"確認付費交接":"確認交接並送出"):plan.Produce?"開始協作":"開始討論","DiscussionStart",true);start.DialogResult=inspectOnly?DialogResult.Cancel:DialogResult.OK;
            back.Visible=!inspectOnly;if(transfer || brief!=null && !inspectOnly){back.Text="取消";back.DialogResult=DialogResult.Cancel;CancelButton=back;}
            actions.Add(back,0,false,true);actions.Add(start);grid.Controls.Add(actions,0,2);
            Action fit=()=>{if(IsHandleCreated)grid.RowStyles[2].Height=actions.RequiredHeight(Math.Max(1,grid.ClientSize.Width-grid.Padding.Horizontal))+6;};
            Load+=(s,e)=>fit();VisibleChanged+=(s,e)=>fit();grid.SizeChanged+=(s,e)=>fit();
        }
        private static Control Reader(string name,string text)
        {
            var card=new Surface{CornerRadius=15,Padding=new Padding(14,11,14,11)};
            card.Controls.Add(new RichTextBox{Name=name,Dock=DockStyle.Fill,Text=text,ReadOnly=true,DetectUrls=false,Font=Ui.Body,
                BackColor=Ui.Card,ForeColor=Ui.Ink,BorderStyle=BorderStyle.None});return card;
        }
    }

    internal sealed partial class TaskCardView
    {
        private void DiscussionAction(){OpenDiscussion(null);}
        private async void OpenDiscussion(string replyId)
        {
            string id=projectId,job=jobId;
            if(hub.Discussing(id)){if(replyId==null)hub.StopDiscussion(id,job);return;}
            if(composing || hub.Busy(id))return;
            var p=hub.Store.Get(id);if(p==null || p.Job!=job)return;
            string feedback=null;composing=true;UpdateSendState();string initial=input.TextLength>0?input.Text:goal;
            try
            {
                var origin=new DiscussionSeat{Service=target??hub.Cards.Read(p).Owner,Model=CurrentModel,Effort=CurrentEffort};
                var prior=hub.Cards.Read(p).Turns.LastOrDefault(t=>(replyId==null?t.Target==origin.Service:t.Id==replyId) && t.State=="已完成" && t.Discussion==null && !string.IsNullOrWhiteSpace(t.Reply));
                if(replyId!=null && prior==null)throw new RelayRefused("找不到選取的回覆。");
                string excerpt=replyId!=null?prior.Reply:quote??(prior==null?null:prior.Reply);
                string label=replyId!=null?"這則回覆":quote!=null?"選取的段落":prior==null?null:prior.Target+" 上則回覆";
                using(var setup=new DiscussionSetupDialog(hub,p,initial,origin,label,replyId!=null))
                {
                    while(setup.ShowDialog(this)==DialogResult.OK)
                    {
                        var seats=setup.Seats;string topic=setup.Topic;bool share=setup.Share;int rounds=setup.Rounds;var summary=setup.Summary;string selected=setup.Cite?excerpt:null;
                        DiscussionPlan plan;
                        try{plan=await Task.Run(()=>hub.PreviewDiscussion(id,topic,seats,rounds,share,summary,selected,origin));}
                        catch(Exception ex){MessageBox.Show(this,RelayFiles.Scrub(ex.Message),"模型討論");continue;}
                        if(IsDisposed || id!=projectId || job!=jobId || p.Job!=plan.Project.Job)return;
                        if(plan.PaidCalls>0 && !hub.Api.ConnectedRegion(Services.DeepSeek).HasValue)
                        {
                            if(connect==null)throw new RelayRefused("請先在 DeepSeek 額度卡連接金鑰。");
                            await connect(Services.DeepSeek,FindForm());
                            if(!hub.Api.ConnectedRegion(Services.DeepSeek).HasValue)continue;
                        }
                        using(var confirm=new DiscussionConfirmDialog(plan,hub.Store))
                        {
                            var decision=confirm.ShowDialog(this);
                            if(decision==DialogResult.Retry)continue;
                            if(decision!=DialogResult.OK)return;
                        }
                        var run=hub.RunDiscussion(plan);composing=false;
                        if(!run.IsFaulted && input.Text==topic)input.Clear();
                        RefreshState(true);await run;return;
                    }
                }
            }
            catch(OperationCanceledException){feedback="已停止討論。";}
            catch(Exception ex){feedback=RelayFiles.Scrub(ex.Message);}
            finally{composing=false;if(!IsDisposed && projectId==id){RefreshState(true);UpdateSendState();if(feedback!=null)hint.Text=feedback;}}
        }
    }
}
