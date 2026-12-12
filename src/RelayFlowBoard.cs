using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class RelayFlowBoard : UserControl
    {
        private sealed class Page
        {
            internal string Key,Title,Body;
            public override string ToString(){return Title;}
        }
        private readonly RelayController hub;
        private readonly Action back,review,pause;
        private readonly Timer refresh=new Timer{Interval=400};
        private readonly RelayFlowStep[] steps=new RelayFlowStep[5];
        private readonly Label title=Ui.Label("",Ui.Heading,Color.White),route=Ui.Label("",Ui.Body,Ui.HeaderSub);
        private readonly Label status=Ui.Label("",Ui.Bold,Color.White),clock=Ui.Label("",Ui.Small,Ui.HeaderSub);
        private readonly Label heading=Ui.Label("",Ui.Heading,Ui.Ink),caption=Ui.Label("",Ui.Small,Ui.Muted);
        private readonly ListBox contents=new ListBox{Name="FlowContents",Dock=DockStyle.Fill,DrawMode=DrawMode.OwnerDrawFixed,
            BorderStyle=BorderStyle.None,IntegralHeight=false,AccessibleName=Loc.T("這個步驟的內容")};
        private readonly RichTextBox reader=new RichTextBox{Name="FlowDetail",Dock=DockStyle.Fill,ReadOnly=true,DetectUrls=false,
            BorderStyle=BorderStyle.None,ScrollBars=RichTextBoxScrollBars.Vertical,AccessibleName=Loc.T("流程詳情")};
        private readonly PictureBox brand=new PictureBox{Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,Padding=new Padding(8)};
        private readonly Button follow,primary;
        internal readonly Button Back;
        private RelayFlow flow;
        private RelayProject project;
        private RelayReceipt legacy;
        private List<RelayReceipt> receipts=new List<RelayReceipt>();
        private string projectId,jobId,shownRun,shownPage,shownText;
        private FlowStage stage;
        private bool tracking=true,binding,lastBusy;
        private long version=-1;

        internal RelayFlowBoard(RelayController controller,Action goBack,Action openDraft,Action stop,Action<string> ask=null)
        {
            hub=controller;back=goBack;review=openDraft;pause=stop;Name="WorkflowBoard";Dock=DockStyle.Fill;BackColor=Ui.Page;
            var grid=Ui.Table(1,4);grid.Padding=new Padding(15,13,15,10);Ui.Col(grid,-1);Ui.Row(grid,84);Ui.Row(grid,79);Ui.Row(grid,-1);Ui.Row(grid,46);
            var header=new Surface{Header=true,BackColor=Ui.HeaderFill,Padding=new Padding(13,8,16,10)};
            var banner=Ui.Table(3,1);Ui.Col(banner,62);Ui.Col(banner,-1);Ui.Col(banner,158);Ui.Row(banner,-1);header.Controls.Add(banner);
            var names=Ui.Table(1,2);Ui.Col(names,-1);Ui.Row(names,-1);Ui.Row(names,23);
            names.Padding=new Padding(8,0,4,0);names.Controls.Add(title,0,0);names.Controls.Add(route,0,1);
            var details=Ui.Table(1,2);Ui.Col(details,-1);Ui.Row(details,-1);Ui.Row(details,23);
            status.Name="FlowStatus";clock.Name="FlowActivity";status.TextAlign=clock.TextAlign=ContentAlignment.MiddleRight;
            details.Controls.Add(status,0,0);details.Controls.Add(clock,0,1);
            banner.Controls.Add(brand,0,0);banner.Controls.Add(names,1,0);banner.Controls.Add(details,2,0);grid.Controls.Add(header,0,0);
            var navigation=Ui.Table(5,1);Ui.Row(navigation,-1);
            for(int i=0;i<steps.Length;i++)
            {
                var button=new RelayFlowStep((FlowStage)i);steps[i]=button;Ui.Col(navigation,-1);
                button.Click+=(s,e)=>SelectStep(button.Stage,false);navigation.Controls.Add(button,i,0);
            }
            grid.Controls.Add(navigation,0,1);
            var surface=new Surface{Padding=new Padding(8,7,8,9)};
            var body=Ui.Table(2,1);Ui.Col(body,-29);Ui.Col(body,-71);Ui.Row(body,-1);surface.Controls.Add(body);
            var side=Ui.Table(1,2);Ui.Col(side,-1);Ui.Row(side,33);Ui.Row(side,-1);
            side.Padding=new Padding(8,2,8,8);side.BackColor=Ui.Pale;
            side.Controls.Add(Ui.Label(Loc.T("查看內容"),Ui.Bold,Ui.Ink),0,0);side.Controls.Add(contents,0,1);
            contents.BackColor=Ui.Pale;contents.ForeColor=Ui.Ink;contents.ItemHeight=Math.Max(33,Ui.Body.Height+13);
            contents.DrawItem+=DrawPage;contents.SelectedIndexChanged+=(s,e)=>{if(!binding)ShowPage();};
            var document=Ui.Table(1,3);Ui.Col(document,-1);Ui.Row(document,24);Ui.Row(document,43);Ui.Row(document,-1);
            document.BackColor=Ui.Card;document.Padding=new Padding(17,6,9,7);reader.BackColor=Ui.Card;reader.ForeColor=Ui.Ink;reader.Font=Ui.Body;
            document.Controls.Add(caption,0,0);document.Controls.Add(heading,0,1);document.Controls.Add(reader,0,2);
            body.Controls.Add(side,0,0);body.Controls.Add(document,1,0);grid.Controls.Add(surface,0,2);
            var footer=Ui.Table(4,1);Ui.Col(footer,110);Ui.Col(footer,-1);Ui.Col(footer,142);Ui.Col(footer,141);Ui.Row(footer,-1);
            Back=ControlButton(Loc.T("返回工作"),"FlowBack",()=>back());follow=ControlButton(Loc.T("跟隨目前步驟"),"FollowFlow",()=>SelectStep(LatestStage(),true));
            primary=ControlButton(Loc.T("查看修訂草稿"),"FlowAction",Act,true);
            if(ask!=null){var discuss=ControlButton(Loc.T("問這段／任務對話"),"DiscussFlow",()=>{var page=contents.SelectedItem as Page;ask(page!=null && page.Key.StartsWith("diff/",StringComparison.Ordinal)?page.Title+"\n"+(reader.SelectionLength>0?reader.SelectedText:RelayJson.Short(reader.Text,3200)):null);});footer.Controls.Add(discuss,1,0);}
            footer.Controls.Add(Back,0,0);footer.Controls.Add(follow,2,0);footer.Controls.Add(primary,3,0);grid.Controls.Add(footer,0,3);
            Controls.Add(grid);
            refresh.Tick+=(s,e)=>UpdateBoard(false);VisibleChanged+=(s,e)=>{refresh.Enabled=Visible && projectId!=null;};
        }
        private static Button ControlButton(string text,string name,Action click,bool main=false)
        {
            var b=Ui.Button(text,main,(s,e)=>click());b.Name=name;b.Dock=DockStyle.Fill;b.Margin=new Padding(3,5,3,1);
            b.AutoSize=false;b.Padding=Padding.Empty;return b;
        }
        private void DrawPage(object sender,DrawItemEventArgs e)
        {
            if(e.Index<0 || e.Index>=contents.Items.Count)return;
            bool selected=(e.State&DrawItemState.Selected)!=0;
            using(var brush=new SolidBrush(Ui.Pale))e.Graphics.FillRectangle(brush,e.Bounds);
            var rect=Rectangle.Inflate(e.Bounds,-1,-2);
            if(selected && rect.Width>8 && rect.Height>8)
            {
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                using(var path=Ui.Rounded(rect,6))
                using(var fill=new SolidBrush(Ui.ColorPair(0xDFE5F6,0x3A4462)))e.Graphics.FillPath(fill,path);
            }
            TextRenderer.DrawText(e.Graphics,contents.Items[e.Index].ToString(),selected?Ui.Bold:Ui.Body,Rectangle.Inflate(rect,-8,0),Ui.Ink,
                TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
            if(contents.Focused && (e.State&DrawItemState.Focus)!=0)ControlPaint.DrawFocusRectangle(e.Graphics,rect);
        }
        internal void Open(string id)
        {
            projectId=id;jobId=null;tracking=true;stage=FlowStage.Prepare;flow=null;shownPage=null;version=-1;
            Visible=true;BringToFront();refresh.Enabled=Visible;UpdateBoard(true);
        }
        private FlowStage LatestStage(){return flow==null?(legacy==null?FlowStage.Prepare:FlowStage.Model):flow.Last.Stage;}
        private void UpdateBoard(bool force)
        {
            try
            {
                project=hub.Store.Get(projectId);
                if(project==null || project.HiddenFromList || (jobId!=null && project.Job!=jobId)){back();return;}
                jobId=project.Job;bool busy=hub.Busy(project.Id);long newVersion=hub.Store.Flows.Version;
                if(force || version!=newVersion || lastBusy!=busy)
                {
                    version=newVersion;lastBusy=busy;var previous=flow;flow=hub.Store.Flows.Read(project);
                    var all=hub.Store.Entries(project.Job);legacy=flow==null?RelayStore.LastHandoff(all):null;
                    receipts=flow==null?new List<RelayReceipt>():all.Where(r=>flow.Receipts.Contains(r.Id)).ToList();
                    string service=flow!=null?flow.Service:legacy!=null?legacy.Service:null;
                    title.Text=string.IsNullOrEmpty(service)?Loc.T("交接流程"):service+Loc.T(" 交接流程");
                    brand.Image=service==Services.DeepSeek || service==Services.Kimi?QuotaRing.Mark(service):null;
                    route.Text=project.Name+(flow==null?"":"　·　"+Loc.T(flow.Source)+" → "+(flow.Model??Loc.T("待選模型")));
                    status.Text=flow==null?(legacy==null?Loc.T("尚未開始"):Loc.T(legacy.StatusLabel)):
                        flow.Last.State==FlowState.Review?Loc.T("草稿待確認"):Loc.T(RelayFlowStep.Titles[(int)flow.Last.Stage])+" · "+RelayFlowStep.StateText(flow.Last.State);
                    bool draft=project.Draft!=null && !busy;
                    primary.Visible=draft || (flow!=null && !flow.Ended && project.Paid);
                    primary.Text=draft?Loc.T("查看修訂草稿"):Loc.T("暫停付費");
                    if(previous!=null && flow!=null && previous.Id!=flow.Id){tracking=true;shownPage=null;}
                    SelectStep(tracking?LatestStage():stage,tracking);
                }
                if(flow==null){clock.Text=legacy==null?"":Time(legacy.Time);return;}
                long end=flow.Ended?flow.Last.Time:DateTime.UtcNow.Ticks;
                var span=TimeSpan.FromTicks(Math.Max(0,end-flow.Started));
                string elapsed=end<=0?"":(span.Days>0?span.Days+Loc.T(" 天 "):"")+span.ToString(@"hh\:mm\:ss");
                int received=hub.Store.Flows.Received(flow);
                clock.Text=!flow.Ended && flow.Last.Stage==FlowStage.Model && received>0?
                    Loc.T("已收到 ")+received.ToString("N0")+Loc.T(" 字元"):elapsed.Length>0?Loc.T("經過 ")+elapsed:"";
            }
            catch(Exception ex){shownPage=null;caption.Text=Loc.T("無法讀取流程");heading.Text=Loc.T("流程資料暫時無法讀取");reader.Text=Loc.Notice(RelayFiles.Scrub(ex.Message));version=-1;}
        }
        private void Act()
        {
            if(project==null)return;
            if(project.Draft!=null && !hub.Busy(project.Id))review();
            else if(flow!=null && !flow.Ended && project.Paid)pause();
            UpdateBoard(true);
        }
        private static string Time(long ticks)
        {return ticks<=0?Loc.T("時間未記錄"):new DateTime(ticks,DateTimeKind.Utc).ToLocalTime().ToString("HH:mm:ss",CultureInfo.CurrentCulture);}
        private static string EventTitle(FlowEvent entry)
        {return "●  "+Time(entry.Time)+"   "+Loc.T(RelayFlowStep.Titles[(int)entry.Stage])+"  ·  "+RelayFlowStep.StateText(entry.State);}
        private void SelectStep(FlowStage selected,bool automatic)
        {
            var prior=contents.SelectedItem as Page;bool same=stage==selected && shownPage!=null;
            stage=selected;tracking=automatic;follow.Visible=!tracking && flow!=null;
            foreach(var b in steps)
            {
                var last=flow==null?null:flow.LastAt(b.Stage);
                b.Present(last==null?(flow!=null && flow.Ended?FlowState.NotRun:FlowState.Pending):last.State,b.Stage==stage,flow==null && legacy!=null);
            }
            var pages=Pages();binding=true;contents.BeginUpdate();
            try
            {
                contents.Items.Clear();foreach(var page in pages)contents.Items.Add(page);
                int next=same && prior!=null?pages.FindIndex(o=>o.Key==prior.Key):-1;
                if(pages.Count>0)contents.SelectedIndex=Math.Max(0,next);
            }
            finally{contents.EndUpdate();binding=false;}
            ShowPage();
        }
        private static Page Item(string key,string title,string body){return new Page{Key=key,Title=title,Body=body};}
        private static string BulletFiles(IEnumerable<string> files)
        {return string.Join(Environment.NewLine,files.Select(f=>"•  "+f));}
        private string Charges(IEnumerable<RelayReceipt> rows)
        {
            var list=rows.ToList();if(list.Count==0)return Loc.T("尚無這次交接的 API 帳目。");
            return string.Join("\n\n",list.Select(r=>r.Service+" · "+r.Model+"　"+Loc.T(r.StatusLabel)+"\n"+
                (r.Status=="已送出" || r.Status=="待核對"?Loc.T("預留 ")+r.Reserved.ToString("0.00")+" "+r.Currency+Loc.T("（待核對用量）"):
                Loc.T("估算 ")+r.Cost.ToString("0.00")+" "+r.Currency+Loc.T("　·　輸入 ")+r.Input.ToString("N0")+Loc.T(" / 輸出 ")+r.Output.ToString("N0")+" token")+
                (string.IsNullOrEmpty(r.Reason)?"":"\n"+r.Reason)));
        }
        private List<Page> Pages()
        {
            var result=new List<Page>();
            if(flow==null)
            {
                result.Add(legacy==null?Item("none",Loc.T("尚無這次交接的紀錄"),Loc.T("從工作首頁選取對話並確認交接後，這裡會顯示各步驟。")):
                    Item("legacy",Loc.T("舊版交接帳目"),Loc.T("舊版留下了這筆用量紀錄。逐步流程從 2.17.0 開始保存。\n\n")+Charges(new[]{legacy})));
                return result;
            }
            var last=flow.LastAt(stage);string state=last==null?(flow.Ended?Loc.T("本次未執行這個步驟。"):Loc.T("尚未進入這個步驟。")):Loc.Notice(last.Text);
            switch(stage)
            {
                case FlowStage.Prepare:
                    result.Add(Item("goal",Loc.T("交接目標"),flow.Goal));result.Add(Item("files",Loc.T("選取的檔案"),BulletFiles(flow.Files)));break;
                case FlowStage.Model:
                    string reply=flow.ReplySummary??flow.Summary;
                    result.Add(Item("request",Loc.T("模型回覆紀錄"),state+(string.IsNullOrEmpty(reply)?"":"\n\n"+flow.Service+Loc.T(" 回覆摘要\n")+reply)+"\n\n"+Charges(receipts)));
                    if(flow.Receipts.Count>0 || flow.HasPacket)result.Add(Item("files",Loc.T("傳送的檔案"),BulletFiles(flow.Files)));
                    if(flow.HasPacket){result.Add(Item("packet",Loc.T("實際送出的文字"),null));result.Add(Item("instructions",Loc.T("模型指示"),null));}break;
                case FlowStage.Revision:
                    foreach(var f in flow.Changes)result.Add(Item("diff/"+f.Path,f.Path,f.Difference));
                    result.Add(Item("summary",Loc.T("修訂摘要"),string.IsNullOrWhiteSpace(flow.Summary)?state:flow.Summary));break;
                case FlowStage.Verify:
                    result.Add(Item("check",Loc.T("驗證結果"),state+(string.IsNullOrWhiteSpace(flow.Report)?"":"\n\n"+flow.Report)));break;
                case FlowStage.Result:
                    result.Add(Item("result",Loc.T("交接結果"),state+(string.IsNullOrWhiteSpace(flow.Summary)?"":"\n\n"+flow.Summary)+
                        (flow.Changes.Count==0?"":"\n\n"+BulletFiles(flow.Changes.Select(c=>c.Path)))));
                    if(receipts.Count>0)result.Add(Item("charges",Loc.T("本次用量"),Charges(receipts)));break;
            }
            result.Add(Item("events",Loc.T("事件時間軸"),string.Join("\n\n",flow.Events.AsEnumerable().Reverse().Select(e=>EventTitle(e)+"\n"+Loc.Notice(e.Text)))));
            return result;
        }
        private void ShowPage()
        {
            var page=contents.SelectedItem as Page;if(page==null)return;
            bool differences=page.Key.StartsWith("diff/",StringComparison.Ordinal);
            caption.Text=Loc.T(RelayFlowStep.Titles[(int)stage])+(differences?Loc.T("　·　＋ 新增　－ 移除"):page.Key=="events"?Loc.T("　·　最新事件在上方"):"")+
                (flow!=null && flow.StorageIssue?Loc.T("　·　部分紀錄僅在本次程式中可見"):"");
            heading.Text=page.Title;
            string body=page.Body;
            if(page.Key=="packet" || page.Key=="instructions")
            {
                try{var saved=hub.Store.Flows.Packet(flow);body=saved==null?Loc.T("此交接內容已清理。"):page.Key=="packet"?saved.Body:saved.Instruction;}
                catch(Exception){body=Loc.T("暫時無法讀取保存的交接內容。");}
            }
            string run=flow!=null?flow.Id:legacy!=null?legacy.Id:projectId;
            string normalized=(body??"").Replace("\r\n","\n");
            if(shownRun==run && shownPage==page.Key && shownText==normalized)return;
            shownRun=run;shownPage=page.Key;shownText=normalized;
            reader.BackColor=Ui.Card;reader.ForeColor=Ui.Ink;reader.Text=normalized;
            reader.SelectAll();reader.SelectionColor=Ui.Ink;
            if(differences)
            {
                int at=0;string text=reader.Text;
                foreach(var line in text.Split('\n'))
                {
                    if(line.Length>0 && (line[0]=='+' || line[0]=='-' || line.StartsWith("@@")))
                    {
                        reader.Select(at,line.Length);reader.SelectionColor=line[0]=='+'?Ui.ColorPair(0x19694F,0x8CDAB8):line[0]=='-'?Ui.Error:Ui.Muted;
                    }
                    at+=line.Length+1;
                }
            }
            else if(page.Key=="events")
            {
                int start=0;string text=reader.Text;
                foreach(var entry in flow.Events.AsEnumerable().Reverse())
                {
                    string line=EventTitle(entry);int index=text.IndexOf(line,start,StringComparison.Ordinal);
                    if(index<0)continue;
                    reader.Select(index,line.Length);reader.SelectionColor=RelayFlowStep.Tone(entry.State);start=index+line.Length;
                }
            }
            reader.Select(0,0);reader.ScrollToCaret();
        }
        protected override void Dispose(bool disposing){if(disposing)refresh.Dispose();base.Dispose(disposing);}
    }
}
