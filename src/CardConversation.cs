using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    // Only the visible portion of a long conversation owns native text boxes and buttons.
    internal sealed class CardConversation : UserControl
    {
        private sealed class ReadingBox : RichTextBox
        {
            internal string Displayed;
            internal int RequiredHeight;
            protected override void OnContentsResized(ContentsResizedEventArgs e)
            {
                base.OnContentsResized(e);
                RequiredHeight=e.NewRectangle.Height;
            }
        }
        private bool measureQueued;
        private sealed class Entry
        {
            internal string Key, Author, Time, Body, Preview, Revision, FollowId, DiscussId, DetailId, Repair;
            internal int Part,Offset;
            internal string FileCaption,Stored,Excerpt;
            internal ReplyDocument FullDocument;
            internal ReplyDocument Document;
            internal bool Answer,Pending;
            internal bool Summary,Expanded,CanFold,Continuation,Slice;
            internal bool User, Day, Empty, Error, Replace;
            internal bool HasFull { get { return !Continuation && (Error || CanFold); } }
            internal int Top, Height, Width, BodyHeight,HeaderHeight,MeasuredWidth=-1;
            internal float MeasuredScale;
            internal bool Same(Entry other)
            {
                return Replace==other.Replace && FileCaption==other.FileCaption && Stored==other.Stored && Repair==other.Repair && Key==other.Key && Author==other.Author && Time==other.Time && Body==other.Body && Revision==other.Revision &&
                    FollowId==other.FollowId && DiscussId==other.DiscussId && DetailId==other.DetailId && Answer==other.Answer && Pending==other.Pending && Summary==other.Summary &&
                    User==other.User && Day==other.Day && Empty==other.Empty && Error==other.Error;
            }
            internal bool Stacked;
        }

        private readonly Panel viewport = new Panel { Dock = DockStyle.Fill };
        private readonly VScrollBar scroll = new VScrollBar { Dock = DockStyle.Right, AccessibleName = Loc.T("捲動對話紀錄") };
        private readonly List<Entry> entries = new List<Entry>(), messages=new List<Entry>();
        private readonly Dictionary<string,bool> expansion=new Dictionary<string,bool>();
        private readonly Dictionary<Entry, Control> visibleRows = new Dictionary<Entry, Control>();
        private readonly Action<string> openDraft,followDiscussion,detailReply,readReply;
        private readonly Font codeFont=new Font(FontFamily.GenericMonospace,Ui.Body.Size);
        private readonly ContextMenuStrip copyMenu = new ContextMenuStrip(), replyMenu=new ContextMenuStrip();
        internal Func<IList<CardTurn>> FullHistory;
        // A large project can become interactive before its replies have been parsed.
        internal void ClearForLoad()
        {
            FullHistory=null;newReply.Visible=false;
            ClearRows();messages.Clear();entries.Clear();expansion.Clear();
            scroll.Visible=false;contentHeight=0;
        }
        internal Func<string,Action> PendingCrewAction;
        internal Action<string> FixTurn,ChangeProvider;
        internal Func<string,Action<IWin32Window>> PendingChargeAction;
        internal Func<string,string> LoadFull;
        internal Action<string> OpenFile,ViewLocation;
        private Dictionary<string,string> fileLabels=new Dictionary<string,string>();
        private readonly Button newReply;
        internal void SetFiles(IEnumerable<RelayExport> files)
        {
            fileLabels=files.Where(f=>!string.IsNullOrEmpty(f.Turn)).GroupBy(f=>f.Turn)
                .ToDictionary(g=>g.Key,g=>g.First().Path.EndsWith(".docx",StringComparison.OrdinalIgnoreCase)?Loc.T("開啟 Word"):Loc.T("開啟文件"));
        }
        private bool lastBusy;
        private int contentHeight;
        private float scale = 1;
        private bool layingOut,onPaper;
        internal void OnPaper(){onPaper=true;BackColor=viewport.BackColor=Ui.Card;}
        internal void RefreshAppearance()
        {
            BackColor=viewport.BackColor=onPaper?Ui.Card:Ui.Page;
            Ui.StyleMenu(copyMenu);Ui.StyleMenu(replyMenu);
            foreach(var entry in entries)entry.MeasuredWidth=-1;
            ClearRows();Reflow(AtEnd(),scroll.Value);
        }
        internal string Transcript
        {
            get
            {
                var lines=FullHistory==null?messages:Describe(FullHistory(),"",lastBusy,new HashSet<string>(),null);
                return string.Join("\n\n",lines.Select(e=>e.Day?e.Body:e.Author+"  "+e.Time+"\n"+
                    (e.Document!=null?e.Document.Text:e.Answer?ReplyDocument.Parse(e.Body).Text:e.Body)));
            }
        }
        internal bool HasDraftLink { get { return entries.Any(e => e.Revision != null); } }

        internal CardConversation(Action<string> draft,Action<string> follow=null,Action<string> discuss=null,Action<string> detail=null,Action<string> read=null)
        {
            openDraft = draft;followDiscussion=follow;detailReply=detail;readReply=read;
            Name = "CardHistory";
            AccessibleName = Loc.T("任務對話紀錄");
            Dock = DockStyle.Fill;
            BackColor = viewport.BackColor = Ui.Page;
            Margin = Padding.Empty;
            Controls.Add(viewport);
            Controls.Add(scroll);
            scroll.Visible = false;
            newReply=WorkspaceFileUi.Button("JumpToReply",Loc.T("有新回覆 ↓"),true,()=>{scroll.Value=Limit;});
            newReply.AccessibleName=Loc.T("移到最新回覆");newReply.Visible=false;Controls.Add(newReply);newReply.BringToFront();
            Resize+=(s,e)=>newReply.Location=new Point(Math.Max(0,(ClientSize.Width-newReply.Width)/2),Math.Max(0,Height-newReply.Height-8));
            scroll.ValueChanged += (s, e) => {PlaceRows();if(AtEnd())newReply.Visible=false;};
            MouseWheel += Wheel;
            viewport.MouseWheel += Wheel;
            Ui.StyleMenu(copyMenu);
            copyMenu.Items.Add(Loc.T("複製全部對話"), null, (s, e) => { if (messages.Count > 0) Clipboard.SetText(Transcript); });
            viewport.ContextMenuStrip = copyMenu;
            if(discuss!=null)
            {
                Ui.StyleMenu(replyMenu);replyMenu.Items.Add(Loc.T("引用這則回覆開討論"),null,(s,e)=>{
                    var source=replyMenu.SourceControl;var id=source==null?null:source.Tag as string;
                    if(id!=null)discuss(id);
                });
                replyMenu.Items.Add(Loc.T("複製全部對話"),null,(s,e)=>{if(messages.Count>0)Clipboard.SetText(Transcript);});
            }
            resizeTimer.Tick += (s,e) => {resizeTimer.Stop();Reflow(AtEnd(),scroll.Value);};
            VisibleChanged+=(s,e)=>{if(Visible && !IsDisposed)Reflow(AtEnd(),scroll.Value);else resizeTimer.Stop();};
            SizeChanged += (s,e) => {
                if(!Visible)return;
                if(!sizing) Reflow(AtEnd(),scroll.Value);
                else if(!resizeTimer.Enabled) resizeTimer.Start();
            };
        }

        private int Px(float value) { return Math.Max(1, (int)Math.Round(value * scale)); }
        private int Limit { get { return Math.Max(0, contentHeight - viewport.ClientSize.Height); } }
        private bool AtEnd() { return !scroll.Visible || scroll.Value >= scroll.Maximum - scroll.LargeChange + 1 - Px(12); }

        internal void SetScale(float value)
        {
            if (Math.Abs(scale - value) < .01f) return;
            bool follow = AtEnd(); scale = value;
            Reflow(follow, scroll.Value);
        }

        private List<Entry> Describe(IList<CardTurn> turns,string goal,bool busy,ISet<string> saved,string legacyFlow)
        {
            var next = new List<Entry>();
            DateTime lastDay = DateTime.MinValue;
            foreach (var turn in turns)
            {
                var local = new DateTime(turn.Time, DateTimeKind.Utc).ToLocalTime();
                if (local.Date != lastDay)
                {
                    next.Add(new Entry { Day = true, Body = local.ToString(Loc.T("yyyy 年 M 月 d 日")) });
                    lastDay = local.Date;
                }
                string time = local.ToString("HH:mm");
                string key=turn.Id??("local-"+turn.Time+"-"+next.Count);
                if (turn.Discussion == null || turn.OpensDiscussion)
                    next.Add(new Entry { Key="u-"+key,User = true, Author = turn.Assignment==null?Loc.T("你"):Loc.T("團隊分工"), Time = time, Body = Loc.Assignment(turn.Assignment)??((turn.OpensDiscussion && !turn.Solo ? Loc.T("多模型工作\n") : "") + (turn.Message ?? "")) });
                string state = turn.State == "處理中" && !busy ? Loc.T("上次交接中斷，請核對") : turn.State;
                var parts = new List<string>();
                if (!string.IsNullOrWhiteSpace(turn.Reply)) parts.Add(turn.Assignment==null?turn.Reply:CrewDirector.DisplayVerdict(turn.Reply));
                if (!string.IsNullOrEmpty(turn.TransferNote) && turn.TransferNote != turn.Note) parts.Add(Loc.Notice(turn.TransferNote));
                if (!string.IsNullOrEmpty(turn.Note) && turn.Note != "已回覆" && turn.Note != "草稿待確認") parts.Add(Loc.Notice(turn.Note));
                string version = turn.Revision != null && saved.Contains(turn.Revision) ? turn.Revision : null;
                if (version == null && turn.Edit && legacyFlow != null && turn.Flow == legacyFlow) version = "";
                string status = state == "已完成" ? time : time + "  ·  " + Loc.T(state);
                if (parts.Count == 0) parts.Add(state == "處理中" ? Loc.T("正在準備回覆…") : Loc.T(state) ?? "");
                if(!string.IsNullOrWhiteSpace(turn.Model) || turn.Discussion!=null)status+="  ·  "+CardModels.Label(turn.Model);
                status+=turn.Effort==null && turn.Discussion!=null && turn.Model!=null?Loc.T(" · 推理預設"):CardModels.EffortLabel(turn.Effort);
                if(turn.Discussion!=null && !string.IsNullOrEmpty(turn.Phase) && (!onPaper || turn.Phase!="回覆"))status+="  ·  "+Loc.Phase(turn.Phase);
                string repair=FixTurn!=null && turn.State=="待存檔"?Loc.T("只重存檔案"):FixTurn==null || (turn.State!="需處理" && (turn.State!="處理中" || busy))?null:
                    turn.FinishReason=="length"?Loc.T("調整輸出上限"):turn.Target==Services.Codex && turn.CodexTurnId!=null?Loc.T("核對原回覆"):
                    turn.BlockingReceipt!=null?Loc.T("核對這筆費用"):turn.Discussion!=null?Loc.T("處理這一步"):Loc.T("調整本輪設定");
                string label;fileLabels.TryGetValue(key,out label);
                next.Add(new Entry { Key=key,FileCaption=label,Stored=turn.ReplyHash,Excerpt=turn.Reply,Repair=repair,Replace=repair!=null && ChangeProvider!=null && turn.State!="待存檔" && !busy && TaskRoutes.ServicesList.Contains(turn.Target),Pending=busy && turn.Target==Services.Codex && turn.State=="處理中",Answer=(state=="已完成" || state=="待存檔") && !string.IsNullOrWhiteSpace(turn.Reply),Summary=turn.GroupFinal || turn.Phase=="討論總結",DetailId=detailReply!=null && state=="已完成" && !string.IsNullOrWhiteSpace(turn.Reply)?turn.Id:null,Error = state == "需處理" || (turn.State=="處理中" && !busy), DiscussId=turn.Discussion==null && turn.State=="已完成" && !string.IsNullOrWhiteSpace(turn.Reply)?turn.Id:null,
                    FollowId = followDiscussion!=null && (turn.GroupFinal || turn.Phase=="討論總結") && turn.State=="已完成" ? turn.Id : null,
                    Author = turn.Target, Time = status, Body = string.Join("\n", parts), Revision = version });
            }
            if (next.Count == 0)
                next.Add(new Entry { Empty = true, Author = string.IsNullOrWhiteSpace(goal) ? Loc.T("任務對話") : Loc.T("工作目標"),
                    Body = string.IsNullOrWhiteSpace(goal) ? Loc.T("選擇工具，寫下第一個問題。") : goal });
            return next;
        }
        internal void Bind(IList<CardTurn> turns,string goal,bool busy,ISet<string> saved,string legacyFlow,bool newJob,bool earlier=false,IDictionary<string,ReplyDocument> prepared=null)
        {
            lastBusy=busy;bool follow=newJob || AtEnd();int offset=scroll.Value;
            var anchor=entries.LastOrDefault(e=>e.Top<=offset);
            if(newJob){expansion.Clear();newReply.Visible=false;}
            var next=Describe(turns,goal,busy,saved,legacyFlow);
            if(!newJob && next.Count==messages.Count && next.Zip(messages,(a,b)=>a.Same(b)).All(same=>same))return;
            var previous=messages.LastOrDefault(e=>e.Answer);
            var existing=new Dictionary<string,Entry>();
            if(!newJob)foreach(var item in messages)if(item.Key!=null)existing[item.Key]=item;
            for(int i=0;i<next.Count;i++)
            {
                var item=next[i];Entry prior;
                if(item.Key!=null && existing.TryGetValue(item.Key,out prior) && item.Same(prior)){next[i]=prior;continue;}
                if(item.Key!=null && existing.TryGetValue(item.Key,out prior) && prior.Body==item.Body && prior.Answer==item.Answer)item.Document=prior.Document;
                else if(item.Answer && prepared!=null && prepared.TryGetValue(item.Body,out item.Document))continue;
                else item.Document=item.Answer?ReplyDocument.Parse(item.Body):ReplyDocument.Literal(item.Body);
            }
            if(newJob)ClearRows();
            messages.Clear();messages.AddRange(next);BuildEntries();
            Reflow(follow,offset);
            if(earlier){scroll.Value=0;return;}
            if(!follow && !newJob && next.Any(e=>e.Answer && (!existing.ContainsKey(e.Key) || !existing[e.Key].Answer)))newReply.Visible=true;
            var latest=messages.LastOrDefault();
            if(follow && latest!=null && latest.Answer && (newJob || previous==null || previous.Key!=latest.Key || previous.Body!=latest.Body))
            {
                var first=entries.First(e=>e.Key==latest.Key);
                if(contentHeight-first.Top>viewport.ClientSize.Height)scroll.Value=Math.Min(Limit,first.Top);
            }
            if(!newJob && !follow && anchor!=null && anchor.Key!=null)
            {
                var item=entries.FirstOrDefault(e=>e.Key==anchor.Key && e.Part==anchor.Part);
                if(item!=null)scroll.Value=Math.Max(0,Math.Min(Limit,item.Top+offset-anchor.Top));
            }
        }

        internal bool HasPending(string turn){return messages.Any(e=>e.Pending && e.Key==turn);}
        internal void ShowLive(CardLiveReply sample)
        {
            if(sample==null || !Visible)return;
            var entry=messages.LastOrDefault(e=>e.Pending && e.Key==sample.Turn);
            if(entry==null || entry.Body==sample.Text)return;
            bool follow=AtEnd();entry.Body=sample.Text;entry.Document=ReplyDocument.Literal(entry.Body);entry.MeasuredWidth=-1;if(!follow)newReply.Visible=true;
            Reflow(follow,scroll.Value);
        }

        private void BuildEntries()
        {
            entries.Clear();
            var latest=messages.LastOrDefault(e=>e.Answer);
            foreach(var original in messages)
            {
                bool selected;
                bool expanded=original.Key!=null && expansion.TryGetValue(original.Key,out selected)?selected:!onPaper && (original.Summary || original==latest);
                var document=expanded && original.FullDocument!=null?original.FullDocument:original.Document;
                if(original.Expanded!=expanded){original.MeasuredWidth=-1;original.CanFold=false;original.Expanded=expanded;}
                if(!expanded || original.Day || original.Error || (original.FullDocument==null && document.Text.Length<=3200 && document.Text.Count(c=>c=='\n')<100))
                {entries.Add(original);continue;}
                string value=document.Text;int at=0,part=0;
                do
                {
                    int end=Math.Min(value.Length,at+3200),lines=0;
                    for(int i=at;i<end;i++)if(value[i]=='\n' && ++lines==100){end=i+1;break;}
                    if(end<value.Length && value[end-1]!='\n')
                    {
                        int boundary=value.LastIndexOfAny(new[]{'\n',' '},end-1,Math.Min(480,end-at));
                        if(boundary>=at)end=boundary+1;
                        if(char.IsHighSurrogate(value[end-1]))end--;
                    }
                    var piece=new Entry{Key=original.Key,Slice=true,Part=part,Offset=at,Document=document,FileCaption=part==0?original.FileCaption:null,Answer=original.Answer,Expanded=true,Continuation=part>0,User=original.User,
                        Author=original.Author,Time=original.Time,Body=value.Substring(at,end-at),Revision=part==0?original.Revision:null,
                        CanFold=part==0,DetailId=end==value.Length?original.DetailId:null,
                        FollowId=end==value.Length?original.FollowId:null,DiscussId=original.DiscussId};
                    entries.Add(piece);part++;at=end;
                }while(at<value.Length);
            }
        }
        private void Toggle(Entry item)
        {
            if(item.Error){ReadFull(item);return;}
            if(!item.Expanded && item.Stored!=null && LoadFull!=null && item.FullDocument==null){
                string full=LoadFull(item.Key);
                if(full!=null){
                    string tail=item.Excerpt!=null && item.Body.StartsWith(item.Excerpt,StringComparison.Ordinal)?item.Body.Substring(item.Excerpt.Length):"";
                    item.FullDocument=ReplyDocument.Parse(full+tail);
                }
            }
            int offset=scroll.Value;
            bool expand=!item.Expanded;expansion[item.Key]=expand;ClearRows();BuildEntries();Reflow(false,offset);
            var first=entries.First(e=>e.Key==item.Key);
            if(expand && first.Top<offset)scroll.Value=Math.Min(Limit,first.Top);
        }

        private void ClearRows()
        {
            foreach (var row in visibleRows.Values) row.Dispose();
            visibleRows.Clear();
        }

        private void MeasureEntries(int width)
        {
            width=Math.Min(width,TrackLimit);
            int y = Px(8);
            const TextFormatFlags wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;
            foreach (var entry in entries)
            {
                entry.Top=y;
                if(entry.MeasuredWidth==width && entry.MeasuredScale==scale){y+=entry.Height+Px(entry.Day?5:14);continue;}
                entry.MeasuredWidth=width;entry.MeasuredScale=scale;
                if (entry.Day) { entry.Width = width; entry.Height = Px(30); }
                else
                {
                    int max=Math.Max(1,Math.Min(Math.Min(width-Px(12),Px(entry.User?590:onPaper?930:735)),width*(entry.User?80:98)/100));
                    int inset = Px(16);
                    string normalized=entry.Slice?entry.Body:entry.Document.Text;
                    entry.Preview = entry.Error ? string.Join("\n",normalized.Split('\n').Where(line=>!string.IsNullOrWhiteSpace(line)).Take(2)) : normalized;
                    if(entry.Error)entry.Preview=RelayJson.Short(entry.Preview,220);
                    if(!entry.Expanded && entry.Preview.Length>8000)entry.Preview=RelayJson.Short(entry.Preview,8000);
                    // A preview can never show more explicit lines than its line budget.
                    // Trim at the next newline before measuring very long, paragraph-heavy replies.
                    if(!entry.Expanded){
                        int remaining=entry.User?12:28;
                        for(int i=0;i<entry.Preview.Length;i++)
                            if(entry.Preview[i]=='\n' && --remaining==0){entry.Preview=entry.Preview.Substring(0,i);break;}
                    }
                    var measured = TextRenderer.MeasureText(entry.Preview, Ui.Body, new Size(Math.Max(1, max - 2 * inset - 7), int.MaxValue), wrap);
                    int maxBody=Ui.Body.Height*(entry.User?12:28);
                    // Limit the excerpt at a line boundary where possible and always offer the original.
                    if(!entry.Expanded && measured.Height>maxBody)
                    {
                        string value=entry.Preview;int lo=0,hi=value.Length;
                        var area=new Size(Math.Max(1,max-2*inset-7),int.MaxValue);
                        while(lo<hi)
                        {
                            int mid=(lo+hi+1)/2;
                            if(TextRenderer.MeasureText(value.Substring(0,mid)+"…",Ui.Body,area,wrap).Height<=maxBody)lo=mid;else hi=mid-1;
                        }
                        if(lo>0 && char.IsHighSurrogate(value[lo-1]))lo--;
                        entry.Preview=value.Substring(0,lo);
                        measured=TextRenderer.MeasureText(entry.Preview+"…",Ui.Body,area,wrap);
                    }
                    if(!entry.Expanded)entry.CanFold=entry.Preview.Length<normalized.Length;
                    else if(!entry.Continuation)entry.CanFold=entry.CanFold || measured.Height>maxBody;
                    if (entry.Preview.Length < normalized.Length) entry.Preview = entry.Preview.TrimEnd() + "…";
                    int header = AuthorWidth(entry.Author) + Px(6) + TextRenderer.MeasureText(entry.Time ?? "", Ui.Small).Width + Px(7);
                    if (!entry.User && !entry.Empty) header += Math.Min(LineHeight, Px(24)) + Px(7);
                    entry.Width=Math.Min(max,Math.Max(Px(entry.User?98:178),Math.Max(header,measured.Width+12)+2*inset));
                    if(onPaper && !entry.User && !entry.Empty)entry.Width=max;
                    entry.Stacked=!entry.Continuation && header>entry.Width-2*inset;
                    entry.HeaderHeight=entry.Continuation?0:LineHeight+(entry.Stacked?TextRenderer.MeasureText(entry.Time??"",Ui.Small,new Size(Math.Max(1,entry.Width-2*inset),int.MaxValue),wrap).Height+Px(5):0);
                    entry.BodyHeight = Math.Max(Ui.Body.Height + 6, TextRenderer.MeasureText(entry.Preview, Ui.Body,
                        new Size(Math.Max(1, entry.Width - 2 * inset - 6), int.MaxValue), wrap).Height + 6);
                    if(entry.Document.Styled)
                    {
                        var area=new Size(Math.Max(1,entry.Width-2*inset-8),int.MaxValue);
                        int styled=TextRenderer.MeasureText(entry.Preview,Ui.Bold,area,wrap).Height;
                        if(entry.Document.HasCode)styled=Math.Max(styled,TextRenderer.MeasureText(entry.Preview,codeFont,area,wrap).Height);
                        entry.BodyHeight=Math.Max(entry.BodyHeight,styled+Px(9));
                    }
                    int paragraphs=entry.Preview.Count(ch=>ch=='\n')+1;
                    entry.BodyHeight=(int)Math.Ceiling(entry.BodyHeight*1.16)+paragraphs*Px(4)+Px(3);
                    entry.Height=Px(11)+entry.HeaderHeight+Px(8)+entry.BodyHeight+Footer(entry,null,0)+Px(13);
                }
                y+=entry.Height+Px(entry.Day?5:14);
            }
            contentHeight = y;
        }

        private int AuthorWidth(string name) { return TextRenderer.MeasureText(name, Ui.Bold).Width + 2; }
        private bool CanRead(Entry e){return readReply!=null && e.Answer && !e.Continuation && e.Key!=null;}
        private int TrackLimit{get{return Px(onPaper?1020:850);}}
        private bool NeedsExpand(Entry entry){return !entry.Continuation && (entry.HasFull || entry.Stored!=null || entry.Expanded && expansion.ContainsKey(entry.Key??""));}
        private int LineHeight {get{return Math.Max(Px(27),Ui.Bold.Height+Px(7));}}
        private int Footer(Entry entry,Control row,int top)
        {
            int inset=Px(16),room=Math.Max(1,entry.Width-2*inset),gap=Px(7),x=0,y=gap;
            int height=Math.Max(Px(29),TextRenderer.MeasureText(Loc.T("回覆"),Ui.Small).Height+Px(9));bool any=false;
            Action<string,string> add=(name,label)=>{
                int w=Math.Min(room,TextRenderer.MeasureText(label,Ui.Small).Width+Px(19));
                if(x>0 && x+w>room){x=0;y+=height+gap;}
                if(row!=null){var button=row.Controls[name];if(button!=null){button.Text=label;button.SetBounds(inset+x,top+y,w,height);}}
                x+=w+gap;any=true;
            };
            if(entry.FileCaption!=null){
                add("OpenTurnFile",entry.FileCaption);
                if(ViewLocation!=null)add("TurnLocation",Loc.T("儲存位置"));
            }
            if(entry.Revision!=null)add("ReplyDraft",Loc.T("查看草稿"));
            if(CanRead(entry))add("ReadArticle",Loc.T("閱讀全文"));
            if(entry.Repair!=null)add("FixTurn",entry.Repair);
            if(entry.Replace)add("ReplaceModel",Loc.T("更換模型"));
            if(NeedsExpand(entry))add("ReadFull",entry.Error?Loc.T("查看完整錯誤"):entry.Expanded?Loc.T("收合"):Loc.T("展開全文"));
            if(entry.DetailId!=null)add("ExplainReply",onPaper?Loc.T("追問"):Loc.T("請詳細說明"));
            if(entry.FollowId!=null)add("FollowDiscussion",Loc.T("帶入交接對話"));
            return any?y+height:0;
        }

        private void Reflow(bool follow, int offset, bool heightCorrection = false)
        {
            if (layingOut || IsDisposed || Width < 30 || Height < 10) return;
            layingOut = true;
            try
            {
                int room = Math.Max(1, ClientSize.Width - Px(10));
                int narrow=Math.Max(1,room-scroll.Width);
                // A RichEdit correction only adds height. If a scrollbar was
                // needed, probing the wider layout again would discard the new
                // height and keep posting the very same correction on Windows.
                if((heightCorrection && scroll.Visible) || (long)entries.Count*Px(30)>ClientSize.Height)
                {scroll.Visible=true;MeasureEntries(narrow);}
                else
                {
                    MeasureEntries(room);scroll.Visible=contentHeight>ClientSize.Height;
                    if(scroll.Visible && Math.Min(room,TrackLimit)!=Math.Min(narrow,TrackLimit))MeasureEntries(narrow);
                }
                scroll.Minimum = 0; scroll.LargeChange = Math.Max(1, ClientSize.Height);
                scroll.SmallChange = Px(30); scroll.Maximum = Math.Max(0, contentHeight - 1);
                scroll.Value = follow ? Limit : Math.Min(offset, Limit);
                PlaceRows();
            }
            finally { layingOut = false; }
        }

        private void Wheel(object sender, MouseEventArgs e)
        {
            if (!scroll.Visible || e.Delta == 0) return;
            scroll.Value = Math.Max(0, Math.Min(Limit, scroll.Value - Math.Sign(e.Delta) * Px(54)));
            var handled = e as HandledMouseEventArgs;
            if (handled != null) handled.Handled = true;
        }

        private void PlaceRows()
        {
            if (IsDisposed || viewport.Width < 8) return;
            int offset = scroll.Visible ? scroll.Value : 0;
            var visible = entries.Where(e => e.Top + e.Height > offset && e.Top < offset + ClientSize.Height).ToList();
            viewport.SuspendLayout();
            try
            {
                foreach (var key in visibleRows.Keys.Except(visible).ToArray()) { visibleRows[key].Dispose(); visibleRows.Remove(key); }
                foreach (var e in visible)
                {
                    Control row;
                    if (visibleRows.TryGetValue(e, out row) && !e.Day &&
                        ((row.Controls["ReadFull"] != null) != NeedsExpand(e)))
                    { row.Dispose(); visibleRows.Remove(e); }
                    if (!visibleRows.TryGetValue(e, out row))
                    {
                        row = e.Day ? DayLabel(e.Body) : MessageRow(e);
                        row.Visible=false;visibleRows.Add(e, row);viewport.Controls.Add(row);
                    }
                    int track=Math.Min(viewport.ClientSize.Width,TrackLimit);int left=(viewport.ClientSize.Width-track)/2;
                    int x=e.Day?0:left+(e.User?track-e.Width-Px(6):Px(6));
                    row.SetBounds(x, e.Top - offset, e.Day ? viewport.ClientSize.Width : e.Width, e.Height);
                    if (!e.Day) LayoutMessage(row, e);
                    row.Visible=true;
                }
            }
            finally { viewport.ResumeLayout(false); }
        }

        private Control DayLabel(string value)
        {
            var day = Ui.Label(value, Ui.Small, Ui.Muted);
            day.Name = "ConversationDay"; day.Dock = DockStyle.None; day.TextAlign = ContentAlignment.MiddleCenter;
            day.MouseWheel += Wheel; return day;
        }

        private Control MessageRow(Entry entry)
        {
            Panel row=onPaper && !entry.User?(Panel)new Panel():new Surface{CornerRadius=17};
            row.Dock=DockStyle.None;row.Name=entry.User?"UserBubble":"ReplyBubble";row.BackColor=entry.User?Ui.ColorPair(0xE4EEFF,0x263A58):Ui.Card;
            var author = Ui.Label(entry.Author, Ui.Bold, Ui.Ink); author.Name = "Author"; author.Dock = DockStyle.None;
            var time = Ui.Label(entry.Time ?? "", Ui.Small, Ui.Muted); time.Name = "Time"; time.Dock = DockStyle.None;
            if (!entry.Continuation && !entry.User && !entry.Empty && TaskRoutes.ServicesList.Contains(entry.Author)) row.Controls.Add(new PictureBox { Name = "Brand", Image = QuotaRing.Mark(entry.Author), SizeMode = PictureBoxSizeMode.Zoom });
            var body = new ReadingBox { Name = "MessageText",  AccessibleName = entry.Author + Loc.T("的訊息"), ReadOnly = true,
                TabStop = false, Font = Ui.Body, BorderStyle = BorderStyle.None, ScrollBars = RichTextBoxScrollBars.None,
                DetectUrls = false, BackColor = row.BackColor, ForeColor = Ui.Ink, Margin = Padding.Empty };
            row.Controls.AddRange(new Control[] { author, time, body });
            author.Visible=time.Visible=!entry.Continuation;
            if(entry.DiscussId!=null && replyMenu.Items.Count>0){body.Tag=entry.DiscussId;body.ContextMenuStrip=replyMenu;}
            if(CanRead(entry))
            {
                var read=(SoftButton)Ui.Button(Loc.T("閱讀全文"),false,(s,e)=>readReply(entry.Key));read.Name="ReadArticle";read.Tag=entry.Key;read.AccessibleName=Loc.T("閱讀完整回覆與存成文件");
                read.AutoSize=false;read.Font=Ui.Small;read.Padding=Padding.Empty;read.SetColors(ButtonTone.Quiet);row.Controls.Add(read);
            }
            if(entry.FileCaption!=null && OpenFile!=null){
                var file=WorkspaceFileUi.Button("OpenTurnFile",entry.FileCaption,true,()=>OpenFile(entry.Key));file.AutoSize=false;file.Font=Ui.Small;file.Padding=Padding.Empty;row.Controls.Add(file);
                if(ViewLocation!=null){
                    var place=WorkspaceFileUi.Button("TurnLocation",Loc.T("儲存位置"),false,()=>ViewLocation(entry.Key));
                    place.AutoSize=false;place.Font=Ui.Small;place.Padding=Padding.Empty;row.Controls.Add(place);
                }
            }
            if (entry.Revision != null)
            {
                var link = (SoftButton)Ui.Button(Loc.T("查看草稿"), false, (s, e) => openDraft(entry.Revision));
                link.Name = "ReplyDraft"; link.Tag = entry.Revision; link.Pill = true; link.SetColors(ButtonTone.Quiet);
                link.AutoSize = false; link.Font = Ui.Small; link.Padding = Padding.Empty; row.Controls.Add(link);
            }
            if(entry.Replace){
                var replace=WorkspaceFileUi.Button("ReplaceModel",Loc.T("更換模型"),false,()=>ChangeProvider(entry.Key));replace.Font=Ui.Small;replace.Padding=Padding.Empty;replace.AutoSize=false;row.Controls.Add(replace);
            }
            if(entry.Repair!=null){
                var fix=WorkspaceFileUi.Button("FixTurn",entry.Repair,true,()=>FixTurn(entry.Key));fix.Font=Ui.Small;fix.Padding=Padding.Empty;fix.AutoSize=false;row.Controls.Add(fix);
            }
            if (NeedsExpand(entry))
            {
                var full = Ui.Button(entry.Error ? Loc.T("查看完整錯誤") : entry.Expanded?Loc.T("收合"):Loc.T("展開全文"), false, (s, e) => Toggle(entry));
                full.Name = "ReadFull"; full.Font = Ui.Small; full.Padding = Padding.Empty; full.AutoSize = false; row.Controls.Add(full);
            }
            if(entry.DetailId!=null)
            {
                var detail=(SoftButton)Ui.Button(onPaper?Loc.T("追問"):Loc.T("請詳細說明"),false,(s,e)=>detailReply(entry.DetailId));if(onPaper)detail.SetColors(ButtonTone.Quiet);detail.AccessibleName=Loc.T("請詳細說明這則回覆");detail.Name="ExplainReply";detail.Font=Ui.Small;detail.AutoSize=false;detail.Padding=Padding.Empty;row.Controls.Add(detail);
            }
            if(entry.FollowId!=null)
            {
                var follow=(SoftButton)Ui.Button(Loc.T("帶入交接對話"),true,(s,e)=>followDiscussion(entry.FollowId));
                follow.Name="FollowDiscussion";follow.Font=Ui.Small;follow.Pill=true;follow.AutoSize=false;follow.Padding=Padding.Empty;row.Controls.Add(follow);
            }
            row.MouseWheel += Wheel;
            foreach (Control child in row.Controls) child.MouseWheel += Wheel;
            return row;
        }

        private void LayoutMessage(Control row, Entry entry)
        {
            int pad=Px(16),x=pad,y=Px(11);
            Control brand=row.Controls["Brand"];
            if (brand != null) { int side = Math.Min(LineHeight, Px(24)); brand.SetBounds(x, y + (LineHeight - side) / 2, side, side); x += side + Px(7); }
            var author = row.Controls["Author"];
            int aw = AuthorWidth(entry.Author);
            author.SetBounds(x, y, aw, LineHeight); x += aw + Px(6);
            if(entry.Stacked)row.Controls["Time"].SetBounds(pad,y+LineHeight,row.Width-2*pad,entry.HeaderHeight-LineHeight);
            else row.Controls["Time"].SetBounds(x,y,Math.Max(1,row.Width-pad-x),LineHeight);
            var body = (ReadingBox)row.Controls["MessageText"];
            body.SetBounds(pad, y + entry.HeaderHeight + Px(8), Math.Max(1, row.Width - 2 * pad), entry.BodyHeight);
            if(body.Displayed!=entry.Preview){entry.Document.Show(body,entry.Offset,entry.Preview);body.Displayed=entry.Preview;}
            // RichEdit can wrap differently from GDI for fallback fonts, long
            // paths and CJK. Grow only measured, visible rows, preserving scroll.
            if(body.RequiredHeight>entry.BodyHeight+2 && body.RequiredHeight<32000 && IsHandleCreated){
                int delta=body.RequiredHeight+Px(6)-entry.BodyHeight;
                entry.BodyHeight+=delta;entry.Height+=delta;
                if(!measureQueued){
                    measureQueued=true;
                    BeginInvoke((Action)(()=>{
                        measureQueued=false;
                        if(!IsDisposed && Visible)Reflow(AtEnd(),scroll.Value,true);
                    }));
                }
            }
            Footer(entry,row,body.Bottom);
        }

        private void ReadFull(Entry entry)
        {
            using (var dialog = new Form())
            {
                var resume=entry.Error && PendingCrewAction!=null?PendingCrewAction(entry.Key):null;
                var billing=entry.Error && PendingChargeAction!=null?PendingChargeAction(entry.Key):null;
                var grid=QuotaToolUi.Layout(dialog,entry.Author+(entry.Error?Loc.T("的完整錯誤"):Loc.T("的完整訊息")),new Size(612,350),-1,48);
                dialog.FormBorderStyle=FormBorderStyle.Sizable;dialog.MaximizeBox=true;dialog.MinimumSize=new Size(330,220);
                string details=entry.Body;
                if(billing!=null)details+=Loc.T("\n\n上一筆費用可稍後核對。接續工作時會保留原帳目供查閱。");
                if(resume!=null)details+=Loc.T("\n\n回到中斷席位可以先查看檔案，再決定是否接續這一步。");
                var body=new RichTextBox{Name="TurnDetails",Text=details,Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,ScrollBars=RichTextBoxScrollBars.Vertical,
                    ReadOnly=true,DetectUrls=false,WordWrap=true,Font=Ui.Body,BackColor=Ui.Card,ForeColor=Ui.Ink};
                grid.Controls.Add(body,0,0);
                var actions=new CommandStrip{Name="TurnErrorCommands"};grid.Controls.Add(actions,0,1);
                if(billing!=null){
                    var settle=WorkspaceFileUi.Button("ReviewPendingCharge",Loc.T("核對上筆費用"),resume==null,()=>billing(dialog));actions.Add(settle);
                    settle.Click+=(s,e)=>{if(PendingChargeAction(entry.Key)==null){settle.Text=Loc.T("費用已核對");settle.Enabled=false;}};
                }
                if(resume!=null)actions.Add(WorkspaceFileUi.Button("OpenPendingSeat",Loc.T("前往中斷席位"),true,()=>dialog.DialogResult=DialogResult.OK));
                var close=QuotaToolUi.CloseButton(dialog);actions.Add(close,64,false,true);dialog.CancelButton=close;
                Action fit=()=>{if(dialog.IsHandleCreated)grid.RowStyles[1].Height=actions.RequiredHeight(Math.Max(1,grid.ClientSize.Width-grid.Padding.Horizontal))+6;};
                dialog.Shown+=(s,e)=>fit();grid.SizeChanged+=(s,e)=>fit();
                if(dialog.ShowDialog(this)==DialogResult.OK && resume!=null)resume();
            }
        }

        // Interactive sizing can post many changes between frames. Keep the last
        // scroll anchor, then do an exact synchronous layout when the drag ends.
        private readonly Timer resizeTimer=new Timer{Interval=32};
        private bool sizing;
        internal void InteractiveResize(bool value)
        {
            sizing=value;
            if(!sizing){resizeTimer.Stop();if(Visible)Reflow(AtEnd(),scroll.Value);}
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing){resizeTimer.Dispose();copyMenu.Dispose();replyMenu.Dispose();codeFont.Dispose();}
            base.Dispose(disposing);
        }
    }
}
