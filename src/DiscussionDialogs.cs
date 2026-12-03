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
        private readonly string[] ids=new string[3];
        private readonly TextBox topic=new TextBox{Name="DiscussionTopic",Multiline=true,MaxLength=6000,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical};
        private readonly NumericUpDown rounds=new NumericUpDown{Name="DiscussionRounds",Minimum=1,Maximum=3,Value=1,Dock=DockStyle.None,Anchor=AnchorStyles.Left|AnchorStyles.Right};
        private readonly CheckBox share=new SettingsSwitch{Name="DiscussionShare",Text="附上此任務的交接內容",Dock=DockStyle.Fill};
        private readonly Label count=Ui.Label("",Ui.Small,Ui.Muted);
        internal string Topic{get{return topic.Text;}}
        internal int Rounds{get{return (int)rounds.Value;}}
        internal bool Share{get{return share.Checked;}}
        internal DiscussionSeat[] Seats{get{return providers.Select((p,i)=>new DiscussionSeat{Service=p.Text,Model=ids[i]}).Where(s=>TaskRoutes.ServicesList.Contains(s.Service)).ToArray();}}

        internal DiscussionSetupDialog(RelayController hub,RelayProject project,string initial)
        {
            var grid=QuotaToolUi.Layout(this,"模型討論",new Size(610,470),38,-1,37,43,43,43,43,41,47);
            grid.Controls.Add(Ui.Label("想讓模型討論什麼？",Ui.Heading,Ui.Ink),0,0);
            topic.Text=initial??"";topic.Font=Ui.Body;topic.AccessibleName="討論議題";grid.Controls.Add(topic,0,1);
            grid.Controls.Add(Ui.Label("發言順序",Ui.Bold,Ui.Ink),0,2);
            var stored=hub.Cards.Read(project).ModelChoices;
            for(int i=0;i<providers.Length;i++)
            {
                int slot=i;var row=Ui.Table(3,1);Ui.Col(row,63);Ui.Col(row,-1);Ui.Col(row,-1);Ui.Row(row,-1);
                row.Controls.Add(Ui.Label("第 "+(i+1)+" 位",Ui.Small,Ui.Muted),0,0);
                var provider=new SettingsChoice{Name="DiscussionProvider"+i,Anchor=AnchorStyles.Left|AnchorStyles.Right,DropDownStyle=ComboBoxStyle.DropDownList};
                provider.AccessibleName="第 "+(i+1)+" 位的工具";providers[i]=provider;
                if(i==2)provider.Items.Add("不加入");provider.Items.AddRange(TaskRoutes.ServicesList.Cast<object>().ToArray());
                var choose=DiscussionButton("選型號","DiscussionModel"+i,false);
                Action refresh=()=>{choose.Enabled=TaskRoutes.ServicesList.Contains(provider.Text);choose.Text=choose.Enabled?"型號 · "+CardModels.Label(ids[slot])+" ▾":"選型號";};
                choose.Click+=(s,e)=>{
                    using(var d=new CardModelDialog(hub,project,provider.Text,false,ids[slot]))
                        if(d.ShowDialog(this)==DialogResult.OK){ids[slot]=d.SelectedId;refresh();}
                };
                provider.SelectedIndexChanged+=(s,e)=>{stored.TryGetValue(provider.Text,out ids[slot]);refresh();UpdateCount();};
                provider.SelectedItem=i==0?Services.Codex:i==1?Services.Antigravity:"不加入";
                row.Controls.Add(provider,1,0);row.Controls.Add(choose,2,0);grid.Controls.Add(row,0,3+i);
            }
            var timing=Ui.Table(3,1);Ui.Col(timing,63);Ui.Col(timing,66);Ui.Col(timing,-1);Ui.Row(timing,-1);
            timing.Controls.Add(Ui.Label("輪數",Ui.Body,Ui.Ink),0,0);timing.Controls.Add(rounds,1,0);count.Name="DiscussionCount";timing.Controls.Add(count,2,0);
            rounds.ValueChanged+=(s,e)=>UpdateCount();UpdateCount();grid.Controls.Add(timing,0,6);
            share.Margin=Padding.Empty;grid.Controls.Add(share,0,7);
            var actions=Ui.Table(3,1);Ui.Col(actions,-1);Ui.Col(actions,86);Ui.Col(actions,126);Ui.Row(actions,-1);
            var cancel=DiscussionButton("取消","DiscussionCancel",false);cancel.DialogResult=DialogResult.Cancel;CancelButton=cancel;
            var next=DiscussionButton("預覽討論","DiscussionPreview",true);next.DialogResult=DialogResult.OK;
            next.Enabled=!string.IsNullOrWhiteSpace(topic.Text);topic.TextChanged+=(s,e)=>next.Enabled=!string.IsNullOrWhiteSpace(topic.Text);
            actions.Controls.Add(cancel,1,0);actions.Controls.Add(next,2,0);grid.Controls.Add(actions,0,8);
        }
        private void UpdateCount()
        {
            int n=providers.Count(p=>p!=null && TaskRoutes.ServicesList.Contains(p.Text));
            count.Text="  "+n+" 位輪流發言，最後由第 1 位總結。最多 "+(n*Rounds+1)+" 次呼叫。";
        }
        internal static Button DiscussionButton(string text,string name,bool primary)
        {
            var b=(SoftButton)Ui.Button(text,primary,null);b.Name=name;b.Dock=DockStyle.Fill;b.AutoSize=false;b.Padding=Padding.Empty;
            b.Margin=new Padding(3);b.Pill=true;return b;
        }
    }

    internal sealed class DiscussionConfirmDialog : Form
    {
        internal DiscussionConfirmDialog(DiscussionPlan plan,RelayStore store)
        {
            var grid=QuotaToolUi.Layout(this,"開始模型討論",new Size(635,462),47,-1,46);
            grid.Controls.Add(Ui.Label("開始前，核對這場討論",Ui.Heading,Ui.Ink),0,0);
            var tabs=new TabControl{Dock=DockStyle.Fill};var schedule=new TabPage("發言與預算");var packet=new TabPage("共享原文");
            tabs.TabPages.AddRange(new[]{schedule,packet});grid.Controls.Add(tabs,0,1);
            var lines=new List<string>{plan.Topic,"","每輪發言順序"};
            lines.AddRange(plan.Seats.Select((seat,i)=>(i+1)+".  "+seat.Label));
            lines.Add("");lines.Add(plan.Rounds+" 輪討論，加上 "+plan.Seats[0].Label+" 的總結，最多 "+plan.Calls+" 次呼叫。");
            if(plan.PaidCalls>0)
            {
                decimal held=RelayStore.Held(store.Entries(plan.Project.Job).Where(r=>r.Currency==plan.Project.Currency));
                lines.Add("DeepSeek 最多 "+plan.PaidCalls+" 次。專案剩餘預算 "+Math.Max(0,plan.Project.Budget-held).ToString("0.00")+" / "+plan.Project.Budget.ToString("0.00")+" "+plan.Project.Currency+"。");
                foreach(var rate in plan.Seats.Where(s=>s.Rate!=null).Select(s=>s.Rate).GroupBy(r=>r.Model).Select(g=>g.First()))
                    lines.Add(rate.Model+" · 每百萬 token 未快取輸入 "+rate.Input+"／輸出 "+rate.Output+" "+rate.Currency);
            }
            if(plan.Seats.Any(s=>s.Rate==null))lines.Add("CLI 由你的本機帳戶處理及計費。CLI 用量另計。");
            lines.Add("");lines.Add("開始後，所選平台會處理以下資料。請只加入你有權轉交的內容。");
            lines.Add(plan.Share?"每位參與者都會收到「共享原文」中的任務內容。":"每位參與者都會收到這個議題。");
            lines.Add("之後的發言者還會收到前面每則發言的前 "+plan.ExcerptLimit.ToString("N0")+" 字。你可以在任務卡隨時停止討論。");
            schedule.Controls.Add(Reader("DiscussionSchedule",string.Join("\n",lines)));
            packet.Controls.Add(Reader("DiscussionPacket",plan.Body));
            var actions=Ui.Table(3,1);Ui.Col(actions,-1);Ui.Col(actions,104);Ui.Col(actions,133);Ui.Row(actions,-1);
            var back=DiscussionSetupDialog.DiscussionButton("返回修改","DiscussionBack",false);back.DialogResult=DialogResult.Retry;
            var start=DiscussionSetupDialog.DiscussionButton("開始討論","DiscussionStart",true);start.DialogResult=DialogResult.OK;
            actions.Controls.Add(back,1,0);actions.Controls.Add(start,2,0);grid.Controls.Add(actions,0,2);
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
        private async void DiscussionAction()
        {
            string id=projectId,job=jobId;
            if(hub.Discussing(id)){hub.StopDiscussion(id,job);return;}
            if(composing || hub.Busy(id))return;
            var p=hub.Store.Get(id);if(p==null || p.Job!=job)return;
            string feedback=null;composing=true;UpdateSendState();string initial=input.TextLength>0?input.Text:goal;
            try
            {
                using(var setup=new DiscussionSetupDialog(hub,p,initial))
                {
                    while(setup.ShowDialog(this)==DialogResult.OK)
                    {
                        var seats=setup.Seats;string topic=setup.Topic;bool share=setup.Share;int rounds=setup.Rounds;
                        DiscussionPlan plan;
                        try{plan=await Task.Run(()=>hub.PreviewDiscussion(id,topic,seats,rounds,share));}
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
