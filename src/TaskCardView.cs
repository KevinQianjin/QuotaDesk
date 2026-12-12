using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed partial class TaskCardView : UserControl
    {
        private readonly RelayController hub;
        private readonly Action showFlow,review;
        private readonly Func<string,IWin32Window,Task> connect;
        private readonly Label title=Ui.Label("",Ui.Heading,Ui.Ink),status=Ui.Label("",Ui.Small,Ui.Muted);
        private readonly Label hint=Ui.Label("",Ui.Small,Ui.Muted);
        private readonly PictureBox mark=new PictureBox{Dock=DockStyle.Fill,Padding=new Padding(9),SizeMode=PictureBoxSizeMode.Zoom};
        private readonly ComboBox kind=new SettingsChoice{Font=Ui.Body};
        private readonly CardTargetOption[] targets=TaskRoutes.ServicesList.Select(s=>new CardTargetOption(s)).ToArray();
        private readonly ContextMenuStrip menu=new ContextMenuStrip();
        private readonly ToolStripItem queueItem,pauseItem,dropSummary;
        private readonly Label route=Ui.Label("",Ui.Small,Ui.Pine);
        private readonly CardConversation history;
        private readonly TableLayoutPanel main,headerLine,editor,compose;
        private readonly CommandStrip pick=new CommandStrip{Name="CardTargets"};
        private readonly TableLayoutPanel foot;
        private readonly Surface tray,inputWell;
        private string conversationJob,conversationVersion;
        private float lastScale;
        private bool fitting;
        private readonly TextBox input=new TextBox{Name="CardMessage",Multiline=true,MaxLength=6000,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical};
        private readonly Timer timer=new Timer{Interval=400};
        private readonly Button send,contextAction,modelButton,discussionButton;
        private readonly Dictionary<string,string> models=new Dictionary<string,string>(),efforts=new Dictionary<string,string>();
        internal readonly Button Back;
        private string projectId,jobId,lastOwner,target,quote,summaryRef,signature,queueToken,goal;
        private bool working,hasDraft,discussing;
        private bool composing;
        internal TaskCardView(RelayController controller,Action back,Action flow,Action draft,Func<string,IWin32Window,Task> manage)
        {
            hub=controller;showFlow=flow;review=draft;connect=manage;Name="TaskCardView";Dock=DockStyle.Fill;BackColor=Ui.Page;
            main=Ui.Table(1,3);Ui.Col(main,-1);Ui.Row(main,76);Ui.Row(main,-1);Ui.Row(main,152);
            Controls.Add(main);
            var header=new Surface{CornerRadius=23,Padding=new Padding(12,6,12,6)};
            headerLine=Columns(52,-1,110,94,70);header.Controls.Add(headerLine);
            var names=Ui.Table(1,2);Ui.Col(names,-1);Ui.Row(names,-1);Ui.Row(names,24);
            title.Name="CardProjectTitle";status.Name="CardOwner";
            names.Controls.Add(title,0,0);names.Controls.Add(status,0,1);
            headerLine.Controls.Add(mark,0,0);headerLine.Controls.Add(names,1,0);
            Back=Button(Loc.T("返回工作"),"CardBack",back);
            var more=MakeButton(Loc.T("更多 ▾"),"CardMore",null);
            more.Click+=(s,e)=>menu.Show(more,new Point(0,more.Height));
            foreach(var b in new[]{Back,more})
            {
                b.Margin=new Padding(3,9,2,9);
                ((SoftButton)b).Pill=true;
                ((SoftButton)b).SetColors(ButtonTone.Quiet);
            }
            discussionButton=Button(Loc.T("模型討論"),"CardDiscussion",DiscussionAction);((SoftButton)discussionButton).Pill=true;discussionButton.Margin=Back.Margin;
            headerLine.Controls.Add(discussionButton,2,0);headerLine.Controls.Add(Back,3,0);headerLine.Controls.Add(more,4,0);main.Controls.Add(header,0,0);
            Ui.StyleMenu(menu);more.ContextMenuStrip=menu;
            MenuLink(Loc.T("交接流程"),"CardFlow",showFlow);
            MenuLink(Loc.T("草稿版本"),"CardVersions",()=>Versions());
            queueItem=MenuLink(Loc.T("排隊指示"),"CardQueue",QueueMenu);
            MenuLink(Loc.T("接手設定"),"CardOptions",Options);
            pauseItem=MenuLink(Loc.T("暫停這項工作"),"CardPause",Pause);

            dropSummary=MenuLink(Loc.T("移除帶入的討論總結"),"DropDiscussionSummary",()=>{summaryRef=null;UpdateComposer();});dropSummary.Visible=false;
            history=new CardConversation(id=>Guard(()=>Versions(id)),id=>Guard(()=>FollowDiscussion(id)),id=>OpenDiscussion(id),DetailReply,id=>Guard(()=>WorkspaceFileUi.ReadReply(this,hub,hub.Store.Get(projectId),id)));main.Controls.Add(history,0,1);
            history.PendingChargeAction=id=>ChargeReview.For(hub,hub.Store.Get(projectId),id);
            tray=new Surface{Name="CardComposer",CornerRadius=23};main.Controls.Add(tray,0,2);
            compose=Ui.Table(1,3);Ui.Col(compose,-1);Ui.Row(compose,44);Ui.Row(compose,-1);Ui.Row(compose,27);tray.Controls.Add(compose);

            pick.Add(Ui.Label(Loc.T("本輪交給"),Ui.Small,Ui.Muted));
            for(int i=0;i<targets.Length;i++)
            {
                var option=targets[i];pick.Add(option,80,true);
                option.CheckedChanged+=(s,e)=>{if(option.Checked){target=option.Text;UpdateComposer();}};
            }
            kind.Name="CardKind";kind.AccessibleName=Loc.T("本輪用途");kind.Items.AddRange(new[]{Loc.T("問一句"),Loc.T("修改草稿")});kind.SelectedIndex=0;
            kind.Anchor=AnchorStyles.Left | AnchorStyles.Right;kind.Dock=DockStyle.None;kind.Margin=new Padding(8,0,1,0);pick.Add(kind,91);compose.Controls.Add(pick,0,0);
            editor=Columns(-1,125);compose.Controls.Add(editor,0,1);
            inputWell=new Surface{BackColor=Ui.Pale,CornerRadius=16,Margin=new Padding(0,3,4,2)};
            input.Font=Ui.Body;input.BackColor=Ui.Pale;input.ForeColor=Ui.Ink;input.AccessibleName=Loc.T("輸入下一步或追問");
            input.BorderStyle=BorderStyle.None;input.ScrollBars=ScrollBars.None;input.Margin=Padding.Empty;
            inputWell.Controls.Add(input);editor.Controls.Add(inputWell,0,0);
            send=Button(Loc.T("預覽送出"),"CardSend",Submit,true);((SoftButton)send).Pill=true;send.Margin=new Padding(6,5,0,4);editor.Controls.Add(send,1,0);
            foot=Columns(180,185,-1,0);route.Name="CardDirection";hint.Name="CardHint";
            modelButton=Button(Loc.T("選型號 ▾"),"CardModel",PickModel);modelButton.Font=Ui.Small;modelButton.Margin=new Padding(2,0,5,0);
            modelButton.AccessibleName=Loc.T("選擇本輪型號及查看建議");((SoftButton)modelButton).Pill=true;
            foot.Controls.Add(route,0,0);foot.Controls.Add(modelButton,1,0);foot.Controls.Add(hint,2,0);compose.Controls.Add(foot,0,2);
            contextAction=Button(Loc.T("查看草稿"),"CardContext",ContextAction);((SoftButton)contextAction).SetColors(ButtonTone.Quiet);
            contextAction.Font=Ui.Small;contextAction.Margin=new Padding(2,0,0,0);foot.Controls.Add(contextAction,3,0);
            pick.MetricsChanged+=FitLayout;VisibleChanged+=(s,e)=>FitLayout();HandleCreated+=(s,e)=>FitLayout();
            SizeChanged+=(s,e)=>FitLayout();
            input.TextChanged+=(s,e)=>UpdateComposer();kind.SelectedIndexChanged+=(s,e)=>UpdateComposer();
            input.KeyDown+=(s,e)=>{if(e.Control && e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Submit();}};
            timer.Tick+=(s,e)=>Guard(()=>{RefreshState(false);history.ShowLive(hub.LiveReply(projectId));});VisibleChanged+=(s,e)=>timer.Enabled=Visible && projectId!=null;
        }
        internal Action<string> FixAction {set{history.FixTurn=value;}}
        private void FitLayout()
        {
            if(IsHandleCreated && !IsDisposed)using(var g=CreateGraphics())Arrange(g.DpiX);
        }
        internal void Arrange(float dpi)
        {
            if(Width<80 || Height<80 || foot==null || fitting)return;
            float scale=Math.Max(.76f,Math.Min(dpi/96f,Math.Min(Width/710f,Height/450f)));
            fitting=true;
            lastScale=scale;Func<int,int> px=n=>Math.Max(1,(int)Math.Round(n*scale));
            main.SuspendLayout();compose.SuspendLayout();
            try
            {
                main.Padding=new Padding(px(16),px(12),px(16),px(12));
                main.RowStyles[0].Height=Math.Max(px(72),title.Font.Height+status.Font.Height+px(20));
                history.Margin=new Padding(px(6),px(6),px(6),px(6));history.SetScale(scale);
                headerLine.ColumnStyles[0].Width=px(55);headerLine.ColumnStyles[2].Width=px(110);headerLine.ColumnStyles[3].Width=px(92);headerLine.ColumnStyles[4].Width=px(72);
                tray.Padding=new Padding(px(16),px(8),px(16),px(9));
                int available=Math.Max(1,Width-main.Padding.Horizontal-tray.Padding.Horizontal-12);
                int options=pick.RequiredHeight(available)+px(5),actions=Math.Max(px(29),route.Font.Height+px(9));
                compose.RowStyles[0].Height=options;compose.RowStyles[2].Height=actions;
                main.RowStyles[2].Height=options+actions+tray.Padding.Vertical+Math.Max(px(54),input.Font.Height*2+px(14))+px(8);
                editor.ColumnStyles[1].Width=px(126);foot.ColumnStyles[0].Width=px(183);
                foot.ColumnStyles[1].Width=px(177);foot.ColumnStyles[3].Width=contextAction.Visible?px(101):0;
                inputWell.Padding=new Padding(px(13),px(8),px(13),px(6));
            }
            finally{compose.ResumeLayout(true);main.ResumeLayout(true);fitting=false;}
        }
        private static ComboBox Choice()
        {return new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Top,IntegralHeight=true,Font=Ui.Body,BackColor=Ui.Card,ForeColor=Ui.Ink};}
        private static RichTextBox Reader(string name)
        {return new RichTextBox{Name=name,Dock=DockStyle.Fill,ReadOnly=true,BorderStyle=BorderStyle.None,DetectUrls=false,Font=Ui.Body,ForeColor=Ui.Ink,BackColor=Ui.Card};}
        private static Button MakeButton(string caption,string name,Action action,bool primary=false)
        {
            var b=Ui.Button(caption,primary,action==null?(EventHandler)null:(s,e)=>action());b.Name=name;b.Dock=DockStyle.Fill;b.AutoSize=false;b.Margin=new Padding(3);b.Padding=Padding.Empty;return b;
        }
        private Button Button(string caption,string name,Action action,bool primary=false)
        {return MakeButton(caption,name,()=>Guard(action),primary);}
        private ToolStripItem MenuLink(string caption,string name,Action action)
        {
            var item=menu.Items.Add(caption,null,(s,e)=>Guard(action));item.Name=name;return item;
        }
        private void Pause(){hub.Pause(projectId);RefreshState(true);}
        private void ContextAction()
        {
            if(discussing)hub.StopDiscussion(projectId,jobId);else if(working)Pause();else if(queueToken!=null)QueueMenu();else if(hasDraft)Versions();
        }
        private void ChooseTarget(string service)
        {
            var option=targets.FirstOrDefault(x=>x.Text==service && x.Enabled);
            if(option!=null)option.Checked=true;
        }
        private void DetailReply(string id)
        {
            var p=hub.Store.Get(projectId);if(p==null || p.Job!=jobId)return;
            var turn=hub.Cards.Read(p).Turns.LastOrDefault(t=>t.Id==id && t.State=="已完成");if(turn==null)return;
            ChooseTarget(turn.Target);models[turn.Target]=turn.Model;efforts[turn.Target]=turn.Effort;
            quote=RelayJson.Short(turn.Reply,4000);summaryRef=null;kind.SelectedIndex=0;
            if(input.TextLength==0)input.Text=Loc.T("請詳細說明這則回覆的依據，並舉一個具體例子。");UpdateComposer();input.Focus();
        }
        private string CurrentEffort {get{string value;return target!=null && efforts.TryGetValue(target,out value)?value:null;}}
        private string CurrentModel {get{string value;return target!=null && models.TryGetValue(target,out value)?value:null;}}
        internal void FollowDiscussion(string id)
        {
            var p=hub.Store.Get(projectId);if(p==null || p.Job!=jobId || hub.Busy(projectId))throw new RelayRefused("請等目前這輪結束，再跟進總結。");
            var state=hub.Cards.Read(p);
            var t=state.Turns.LastOrDefault(v=>v.Id==id && v.Discussion!=null && (v.GroupFinal || v.Phase=="討論總結") && v.State=="已完成");
            if(t==null)throw new RelayRefused("這份討論總結已不在目前任務卡。");
            string service=t.ContinueTo??state.Owner;models[service]=t.ContinueModel;efforts[service]=t.ContinueEffort;
            ChooseTarget(service);summaryRef=id;quote=null;kind.SelectedIndex=0;
            if(string.IsNullOrWhiteSpace(input.Text))input.Text=Loc.T("請根據討論總結，繼續這項任務。");
            UpdateComposer();input.Focus();input.SelectAll();
        }
        private void PickModel()
        {
            var p=hub.Store.Get(projectId);if(p==null || target==null)return;
            string owner=target;
            using(var dialog=new CardModelDialog(hub,p,owner,kind.SelectedIndex==1,CurrentModel,CurrentEffort))
                if(dialog.ShowDialog(this)==DialogResult.OK){models[owner]=dialog.SelectedId;efforts[owner]=dialog.SelectedEffort;UpdateComposer();}
        }
        private bool CarryGoal
        {get{return !working && target!=lastOwner && !string.IsNullOrWhiteSpace(goal) && goal.Length<=6000;}}
        private void UpdateComposer()
        {
            if(send==null || lastOwner==null || target==null)return;
            bool transfer=target!=lastOwner;
            modelButton.Text=Loc.T("型號 · ")+(CurrentModel==null?Loc.T("沿用預設"):RelayJson.Short(CurrentModel,18))+CardModels.EffortLabel(CurrentEffort)+" ▾";
            modelButton.AccessibleDescription=Loc.T("本輪型號 · ")+CardModels.Label(CurrentModel)+CardModels.EffortLabel(CurrentEffort);
            route.Text=transfer?lastOwner+"  →  "+target:Loc.T("繼續與 ")+target+Loc.T(" 對話");
            dropSummary.Visible=summaryRef!=null;
            hint.Text=summaryRef!=null?Loc.T("已帶入討論總結全文。"):quote!=null?Loc.T("已引用段落 · ")+RelayJson.Short(quote.Replace("\n"," "),72):
                queueToken!=null?Loc.T("已有一條指示等待下一輪。"):
                working?Loc.T("可以先寫下給 ")+target+Loc.T(" 的下一步。"):
                CarryGoal && string.IsNullOrWhiteSpace(input.Text)?Loc.T("留空會沿用工作目標。"):"";
            if(discussing)hint.Text=Loc.T("新發言會依序顯示在對話中。");
            modelButton.Enabled=kind.Enabled=!discussing;
            send.Text=discussing?Loc.T("討論中"):working?Loc.T("排入下一輪"):transfer?Loc.T("預覽交接"):Loc.T("預覽送出");
            UpdateSendState();
        }
        private void UpdateSendState(){send.Enabled=!composing && !discussing && (!string.IsNullOrWhiteSpace(input.Text) || CarryGoal);}
        private void Guard(Action action){try{action();}catch(Exception ex){hint.Text=Loc.Notice(RelayFiles.Scrub(ex.Message));}}
        internal void Open(string id,string selected)
        {
            var p=hub.Store.Get(id);
            if(p==null)return;
            if(projectId!=id || jobId!=p.Job || !Visible)
            {var record=hub.Cards.Read(p);models.Clear();efforts.Clear();foreach(var choice in record.ModelChoices)models[choice.Key]=choice.Value;
                foreach(var choice in record.EffortChoices)efforts[choice.Key]=choice.Value;}
            if(projectId!=id || jobId!=p.Job)
            {
                quote=summaryRef=null;lastOwner=null;queueToken=null;kind.SelectedIndex=0;input.Clear();
            }
            projectId=id;jobId=p.Job;
            if(!string.IsNullOrWhiteSpace(selected)){summaryRef=null;quote=RelayJson.Short(selected,4000);kind.SelectedIndex=0;}
            signature=null;Visible=true;BringToFront();timer.Enabled=Visible;RefreshState(true);input.Focus();
        }
        private void RefreshState(bool force)
        {
            var p=hub.Store.Get(projectId);
            if(p==null || p.Job!=jobId || p.Closed || p.HiddenFromList){Back.PerformClick();return;}
            bool busy=hub.Busy(projectId);timer.Interval=busy?160:400;
            string change=hub.Cards.VersionFor(p.Job)+"/"+hub.Store.Flows.Version+"/"+p.Updated+"/"+p.PausedAt+"/"+busy;
            if(!force && signature==change)return;
            signature=change;var state=hub.Cards.Read(p,false);
            var active=hub.Store.Flows.Read(p);
            discussing=busy && hub.Discussing(projectId);
            discussionButton.Text=discussing?Loc.T("停止討論"):Loc.T("模型討論");discussionButton.Enabled=!busy || discussing;
            string owner=!discussing && busy && active!=null && !active.Ended && TaskRoutes.ServicesList.Contains(active.Service)?active.Service:state.Owner;
            working=busy;goal=p.Goal;hasDraft=p.Draft!=null;queueToken=state.Queue==null?null:state.Queue.Id;
            foreach(var option in targets)option.Enabled=!discussing && TaskRoutes.Allowed(owner,option.Text) && (!busy || option.Text==owner);
            bool ownerChanged=lastOwner!=owner;lastOwner=owner;
            if(ownerChanged || target==null || busy)ChooseTarget(owner);
            title.Text=p.Name;status.Text=Loc.T("目前由 ")+owner+Loc.T(" 處理")+(busy?Loc.T("  ·  進行中"):hasDraft?Loc.T("  ·  草稿待確認"):"");
            if(discussing)
            {
                var speaker=state.Turns.LastOrDefault();
                status.Text=speaker!=null && speaker.Discussion!=null?Loc.T("模型討論 · ")+Loc.Phase(speaker.Phase)+" · "+speaker.Target:Loc.T("正在開始模型討論");
            }
            mark.Image=QuotaRing.Mark(owner);
            queueItem.Visible=state.Queue!=null;pauseItem.Enabled=busy || p.Watch || p.Paid || state.AutoTo.Count>0;
            string version=p.Job+"/"+hub.Cards.VersionFor(p.Job)+"/"+p.Updated+"/"+p.Draft+"/"+busy;
            if(conversationVersion!=version || force || conversationJob!=p.Job)
            {
                var saved=new HashSet<string>(TaskCardDrafts.Versions(p,hub.Store).Select(f=>Path.GetFileName(f).Substring(5,32)));
                string legacy=null;
                if(hasDraft && state.Turns.Any(t=>t.Edit && t.Revision==null))
                {
                    var current=RelayJson.Load<RelayDraft>(hub.Runner.Manifest(p));
                    if(current!=null && current.Job==p.Job && current.Project==p.Id && !current.Applied)legacy=current.FlowId;
                }
                if(state.Turns.Any(t=>t.ReplyHash!=null))state=hub.Cards.Read(p);
                history.Bind(state.Turns,p.Goal,busy,saved,legacy,conversationJob!=p.Job);
                conversationJob=p.Job;conversationVersion=version;
            }
            contextAction.Visible=!discussing && (busy || state.Queue!=null || (hasDraft && !history.HasDraftLink));
            foot.ColumnStyles[3].Width=contextAction.Visible?Math.Max(80,(int)(101*lastScale)):0;
            contextAction.Text=busy?Loc.T("暫停"):state.Queue!=null?Loc.T("排隊指示"):Loc.T("查看草稿");
            UpdateComposer();
        }
        private CardRequest Request()
        {
            string message=string.IsNullOrWhiteSpace(input.Text) && CarryGoal?goal:input.Text;
            if(string.IsNullOrWhiteSpace(message))throw new RelayRefused("請先寫下你想問的事，或下一步要改的內容。");
            return new CardRequest{Target=target,Model=CurrentModel,Effort=CurrentEffort,SummaryTurnId=summaryRef,Message=message.Trim(),Edit=kind.SelectedIndex==1,Quote=quote};
        }
        private async void Submit()
        {
            if(composing || discussing)return;composing=true;string id=projectId,job=jobId;send.Enabled=false;
            try
            {
                var request=Request();
                if(hub.Busy(id))
                {
                    if(!ConfirmQueue(request))return;
                    hub.QueueCard(id,job,request,queueToken);input.Clear();quote=summaryRef=null;return;
                }
                var prep=await Task.Run(()=>hub.PreviewCard(id,request));
                if(IsDisposed || projectId!=id || jobId!=job || !Visible)return;
                if((request.Target==Services.DeepSeek || prep.Fallback==Services.DeepSeek) && !hub.Api.ConnectedRegion(Services.DeepSeek).HasValue)
                {
                    if(connect==null)throw new RelayRefused("請先在 DeepSeek 額度卡連接金鑰。");
                    await connect(Services.DeepSeek,FindForm());if(!hub.Api.ConnectedRegion(Services.DeepSeek).HasValue)return;
                }
                if(!await ConfirmPreview(prep) || IsDisposed || projectId!=id || jobId!=job || !Visible)return;
                var run=hub.SendCard(prep);
                if(!run.IsFaulted){input.Clear();quote=summaryRef=null;}
                composing=false;RefreshState(true);
                await run;
            }
            catch(Exception ex){if(!IsDisposed && projectId==id){RefreshState(true);hint.Text=Loc.Notice(RelayFiles.Scrub(ex.Message));}}
            finally{composing=false;if(!IsDisposed && projectId==id && jobId==job){RefreshState(false);UpdateSendState();}}
        }
        private bool ConfirmQueue(CardRequest request)
        {
            string note=request.Target+" · "+(request.Target==Services.DeepSeek?CardModels.Rate(hub.Store.Get(projectId),request.Target,request.Model).Model:CardModels.Label(request.Model))+CardModels.EffortLabel(request.Effort)+"\n"+request.Message+Loc.T("\n\n本輪成功結束後，將帶入這次回覆與同一組工作檔的最新草稿。排隊期間可修改或撤回。")+
                (request.Target==Services.DeepSeek?Loc.T(" 下一輪將使用專案的 API 預算。"):Loc.T(" 下一輪使用官方 CLI 帳戶額度。"));
            return MessageBox.Show(this,note,Loc.T("確認排入下一輪"),MessageBoxButtons.OKCancel,MessageBoxIcon.Information)==DialogResult.OK;
        }
        private void QueueMenu()
        {
            var p=hub.Store.Get(projectId);var state=hub.Cards.Read(p);if(state.Queue==null)return;var item=state.Queue;
            using(var d=new Form())
            {
                var grid=QuotaToolUi.Layout(d,Loc.T("排隊的下一步"),new Size(540,260),43,-1,48);
                grid.Controls.Add(Ui.Label(item.Request.Target+"  ·  "+(hub.Busy(projectId)?Loc.T("等待本輪結束"):Loc.T("等待你確認")),Ui.Heading,Ui.Ink),0,0);
                var body=Reader("QueuedText");body.Text=item.Request.Message;grid.Controls.Add(body,0,1);
                var buttons=Ui.Table(3,1);foreach(var n in new[]{1,2,3})Ui.Col(buttons,-1);Ui.Row(buttons,-1);
                buttons.Controls.Add(MakeButton(Loc.T("返回"),"QueueBack",d.Close),0,0);
                buttons.Controls.Add(MakeButton(Loc.T("撤回"),"QueueCancel",()=>{Guard(()=>hub.DropQueue(p.Id,p.Job,item.Id));d.Close();}),1,0);
                buttons.Controls.Add(MakeButton(Loc.T("取回修改"),"QueueEdit",()=>{
                    try{hub.DropQueue(p.Id,p.Job,item.Id);models[item.Request.Target]=item.Request.Model;efforts[item.Request.Target]=item.Request.Effort;summaryRef=item.Request.SummaryTurnId;input.Text=item.Request.Message;quote=item.Request.Quote;ChooseTarget(item.Request.Target);kind.SelectedIndex=item.Request.Edit?1:0;UpdateComposer();}
                    catch(Exception ex){hint.Text=Loc.Notice(ex.Message);}d.Close();
                },true),2,0);grid.Controls.Add(buttons,0,2);d.ShowDialog(this);
            }
        }
        protected override void Dispose(bool disposing){if(disposing){timer.Dispose();menu.Dispose();}base.Dispose(disposing);}
    }
}
