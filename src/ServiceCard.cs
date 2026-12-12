using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class ServiceCard : Panel
    {
        private readonly string service;
        private readonly OverviewLabel title, stamp = new OverviewLabel("", TextRole.Small, Ui.Muted, false, true),
            error = new OverviewLabel("", TextRole.Small, Ui.Error, true, true);
        private readonly OverviewLabel more=new OverviewLabel("•••",TextRole.Bold,Ui.Muted,true){Name="CardOptions",Cursor=Cursors.Hand};
        private readonly ToolTip tips = new ToolTip();
        private readonly ToolStripItem action, sync;
        private Point? startDrag;
        internal event Action<ServiceCard,Point> MoveRequested;
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly ContextMenuStrip actorMenu = new ContextMenuStrip();
        internal event Action<QuotaTarget> EditCharacter;
        internal event Action<QuotaTarget> AskQuota, ReplayQuota;
        internal event Action Diagnose, Work;
        private readonly ToolStripItem askItem, replayItem, diagnosticItem, workItem;
        private bool allowReplay, allowDiagnostics;
        internal string SourceNote
        {
            get
            {
                return sourceNote;
            }
        }

        internal string SourceProblem
        {
            get
            {
                return error.Text;
            }
        }

        internal string SourceScope { get; set; }
        private ToolStripMenuItem usdOption;
        private bool international, insufficient;
        private string sourceNote = "";
        private DateTime? sourceTime;
        private List<QuotaDial> dials = new List<QuotaDial>(), previous;
        private readonly ValueMotion motion;
        private bool animations;
        private DisplayOptions appearance;
        internal DateTime? ReportTime { get { return sourceTime; } }
        public event Action ContentChanged;
        public int Count { get { return dials.Count; } }
        internal IEnumerable<QuotaDial> Dials { get { return dials; } }

        public ServiceCard(string service, string caption, Action act, Action syncAction = null)
        {
            this.service = service; Name = service; BackColor = Ui.Card; DoubleBuffered = true;
            motion = new ValueMotion(progress => { foreach (var dial in dials) dial.Advance(progress); }, 600);
            title = new OverviewLabel(caption, TextRole.Title, Ui.Ink);
            if (syncAction != null) sync=menu.Items.Add(SyncLabel,null,(s,e)=>syncAction());
            bool isApi = service == Services.DeepSeek || service == Services.Kimi;
            action=menu.Items.Add(isApi?Loc.T("連接金鑰"):Loc.T("記錄額度"),null,(s,e)=>act());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(service == Services.Antigravity ? Loc.T("官方指令說明") : isApi ? Loc.T("官方金鑰頁") : Loc.T("開啟官方頁面"), null,
                (s,e) => Ui.OpenOfficial(FindForm(), service, international));
            menu.Items.Add(Loc.T("何時更新額度？"), null, (s,e) => MessageBox.Show(FindForm(), Services.RefreshCondition(Name), caption + Loc.T(" · 更新條件"),
                MessageBoxButtons.OK, MessageBoxIcon.Information));
            actorMenu.Items.Add(Loc.T("設定這個額度的人物…"), null, (s,e) =>
            {
                var source = actorMenu.SourceControl as QuotaRing;
                if (source != null && source.Target != null && EditCharacter != null) EditCharacter(source.Target);
            });
            askItem = actorMenu.Items.Add(Loc.T("問這個額度…"), null, (s, e) => OpenQuota(AskQuota));
            replayItem = actorMenu.Items.Add(Loc.T("額度回放…"), null, (s, e) => OpenQuota(ReplayQuota));
            diagnosticItem = menu.Items.Add(Loc.T("同步診斷…"), null, (s, e) =>
            {
                if (Diagnose != null)
                    Diagnose();
            });
            workItem = menu.Items.Add(Loc.T("開工模式…"), null, (s, e) =>
            {
                if (Work != null)
                    Work();
            });
            actorMenu.Items.Add(new ToolStripSeparator());
            actorMenu.Items.Add(Loc.T("額度詳情…"),null,(s,e)=>OpenDetails(actorMenu.SourceControl as QuotaRing));
            actorMenu.Items.Add(Loc.T("管理 ")+caption+"…",null,(s,e)=>ShowOptions());
            stamp.Name = "ReportStamp";
            stamp.Click += (s, e) =>
            {
                if (allowDiagnostics && Diagnose != null)
                    Diagnose();
            };
            Ui.StyleMenu(actorMenu); Ui.StyleMenu(menu);
            Controls.AddRange(new Control[] { title, stamp, error, more });
            ContextMenuStrip=title.ContextMenuStrip=menu;
            more.Click+=(s,e)=>ShowOptions();more.AccessibleName=Loc.T("更多設定");
            title.Name="CardTitle";title.Cursor=Cursors.Hand;
            tips.SetToolTip(title,Loc.T("按一下管理服務，拖曳標題可排序。點選圓環查看額度詳情。"));
            title.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left){startDrag=title.PointToScreen(e.Location);title.Capture=true;}};
            title.MouseMove+=(s,e)=>{if(startDrag.HasValue)title.Cursor=Dragged(title.PointToScreen(e.Location))?Cursors.SizeAll:Cursors.Hand;};
            title.MouseUp+=(s,e)=>{
                if(e.Button!=MouseButtons.Left || !startDrag.HasValue)return;
                var at=title.PointToScreen(e.Location);bool moved=Dragged(at);
                startDrag=null;title.Capture=false;title.Cursor=Cursors.Hand;
                if(moved){if(MoveRequested!=null)MoveRequested(this,at);}
                else ShowOptions();
            };
            error.Cursor=Cursors.Hand;error.Click+=(s,e)=>ShowOptions();
            TabStop=true;AccessibleName=caption+Loc.T(" 額度與設定");
            KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.Handled=true;OpenDetails(null);}};
        }
        private void OpenQuota(Action<QuotaTarget> handler)
        {
            var ring = actorMenu.SourceControl as QuotaRing;
            if (ring != null && ring.Target != null && handler != null)
                handler(ring.Target);
        }

        internal void SetTools(DisplayOptions options)
        {
            askItem.Available = options.CanAsk;
            allowReplay = replayItem.Available = options.CanReplay;
            allowDiagnostics = diagnosticItem.Available = options.CanDiagnose;
            workItem.Available = options.FocusMode;
            stamp.Cursor = allowDiagnostics ? Cursors.Hand : Cursors.Default;
            foreach (var dial in dials)
                dial.SetReplay(allowReplay && dial.Ring.Target != null ? ReplayQuota : null);
        }

        private string SyncLabel { get { return service == Services.Antigravity ? Loc.T("CLI 同步") : Loc.T("本機同步"); } }
        private bool Dragged(Point point)
        {
            return startDrag.HasValue && (Math.Abs(point.X-startDrag.Value.X)>SystemInformation.DragSize.Width ||
                Math.Abs(point.Y-startDrag.Value.Y)>SystemInformation.DragSize.Height);
        }
        internal void ShowOptions(){if(Visible)menu.Show(title,new Point(0,title.Height));}
        internal void OpenDetails(QuotaRing selected)
        {
            var dial=dials.FirstOrDefault(d=>d.Ring==selected)??dials.FirstOrDefault();
            var target=dial==null?null:dial.Ring.Target;
            using(var sheet=new Form{Name="QuotaDetails"}){
                var rows=QuotaToolUi.Layout(sheet,title.Text+Loc.T(" · 額度詳情"),new Size(490,400),58,-1,54);
                sheet.MinimumSize=new Size(386,300);sheet.FormBorderStyle=FormBorderStyle.Sizable;
                rows.Controls.Add(Ui.Label(title.Text,Ui.Heading,Ui.Ink),0,0);
                var paper=new Surface{Padding=new Padding(16),CornerRadius=16};
                var area=new RichTextBox{ReadOnly=true,DetectUrls=false,BorderStyle=BorderStyle.None,BackColor=Ui.Card,ForeColor=Ui.Ink,
                    Dock=DockStyle.Fill,Font=Ui.Body,Name="QuotaDetailText"};
                area.Text=string.Join("\n\n",dials.OrderByDescending(d=>d==dial).Select(d=>d.Caption+"     "+d.ValueText+
                    (d.ResetUtc.HasValue?Loc.T("\n重設時間   ")+d.ResetUtc.Value.ToLocalTime().ToString("yyyy/MM/dd HH:mm"):"")))+
                    "\n\n"+stamp.Text+(error.Text.Length>0?"\n"+error.Text:"")+"\n\n"+Services.RefreshCondition(Name);
                paper.Controls.Add(area);rows.Controls.Add(paper,0,1);
                var strip=new CommandStrip();rows.Controls.Add(strip,0,2);
                strip.Add(WorkspaceFileUi.Button("QuotaManage",Loc.T("管理服務"),false,()=>{sheet.DialogResult=DialogResult.Retry;}));
                if(target!=null && allowReplay && ReplayQuota!=null)
                    strip.Add(WorkspaceFileUi.Button("QuotaPast",Loc.T("額度回放"),false,()=>{sheet.DialogResult=DialogResult.Yes;}));
                strip.Add(WorkspaceFileUi.Button("QuotaDone",Loc.T("完成"),true,sheet.Close),82,false,true);
                var answer=sheet.ShowDialog(FindForm());
                if(answer==DialogResult.Yes && ReplayQuota!=null)ReplayQuota(target);
                else if(answer==DialogResult.Retry)ShowOptions();
            }
        }
        private int Header(int width,float s,OverviewFonts fonts,bool place)
        {
            int inset=(int)Math.Ceiling(11*s),line=(int)Math.Ceiling(33*s);
            if(place){
                title.Place(fonts,new Rectangle(inset,0,Math.Max(1,width-inset*2-line),line),18*s);
                more.Place(fonts,new Rectangle(Math.Max(0,width-line),0,line,line),12*s);
            }
            return line;
        }

        private static int NoteHeight(OverviewLabel label, int width, float s, OverviewFonts fonts)
        {
            if (label.Text.Length == 0) return 0;
            return Math.Min((int)Math.Ceiling(40 * s),
                OverviewFonts.Measure(label.Text, fonts.At(Ui.Small, 12 * s), width - 4, true).Height + (int)Math.Ceiling(5 * s));
        }

        internal struct ChromeSize
        {
            internal int Head, Stamp, Warning;
            internal int Total { get { return Head + Stamp + Warning; } }
            internal void Include(ChromeSize other)
            {
                Head = Math.Max(Head, other.Head);
                Stamp = Math.Max(Stamp, other.Stamp);
                Warning = Math.Max(Warning, other.Warning);
            }
        }
        internal ChromeSize MeasureChrome(int width, float scale, OverviewFonts fonts)
        {
            return new ChromeSize { Head = Header(width, scale, fonts, false), Stamp = NoteHeight(stamp, width, scale, fonts),
                Warning = NoteHeight(error, width, scale, fonts) };
        }

        public int PreferredRows(int width, float scale)
        {
            int columns = Math.Max(1, (int)(width / (150 * scale)));
            return Math.Max(1, (dials.Count + columns - 1) / columns);
        }

        internal void Arrange(Rectangle bounds, float s, OverviewFonts fonts, ChromeSize chrome)
        {
            Bounds = bounds;
            int w = Width, h = Height;
            if (w < 1 || h < 1) return;
            Header(w, s, fonts, true);
            int top = chrome.Head, last = chrome.Stamp, warning = chrome.Warning;
            int available = Math.Max(0, h - top - last - warning);
            stamp.Place(fonts, new Rectangle(0, h - last, w, last), 12 * s);
            error.Place(fonts, new Rectangle(0, top + available, w, warning), 12 * s);
            if (dials.Count == 0 || available == 0) return;

            // Pick the grid with the largest usable dial, considering both axes.
            // Every item receives a cell inside the available rectangle.
            int columns = 1; double best = 0;
            for (int c = 1; c <= dials.Count; c++)
            {
                int lines = (dials.Count + c - 1) / c;
                double fit = Math.Min((double)w / (c * 150.0), (double)available / (lines * 145.0));
                if (fit > best) { best = fit; columns = c; }
            }
            int rows = (dials.Count + columns - 1) / columns;
            for (int i = 0; i < dials.Count; i++)
            {
                int row = i / columns, col = i % columns;
                int x = w * col / columns, y = available * row / rows;
                int right = w * (col + 1) / columns, bottom = available * (row + 1) / rows;
                dials[i].Arrange(new Rectangle(x, top + y, right - x, bottom - y), s, fonts);
            }
        }

        private void Start()
        {
            SuspendLayout(); tips.RemoveAll(); motion.Stop();
            previous = dials; dials = new List<QuotaDial>();
        }

        internal void SetMotion(bool enabled) { animations = enabled; if (!enabled) motion.Stop(); }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible && motion != null) motion.Stop();
        }

        internal void ApplyAppearance()
        {
            BackColor = Ui.Card; more.ForeColor=Ui.Muted; title.ForeColor = Ui.Ink; stamp.ForeColor = Ui.Muted; error.ForeColor = Ui.Error;
            Ui.StyleMenu(menu); Ui.StyleMenu(actorMenu);
            foreach (var dial in dials) dial.ApplyAppearance();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (title == null || title.Height < 4) return;
            int h = Math.Max(4, title.Height / 2), w = Math.Max(2, title.Left / 3);
            using (var mark = new SolidBrush(Ui.Accent(service)))
                e.Graphics.FillRectangle(mark, 1, (title.Height - h) / 2, w, h);
            if (stamp.Height > 2) using (var rule = new Pen(Ui.Line))
                e.Graphics.DrawLine(rule, 0, stamp.Top, Width - 1, stamp.Top);
        }

        internal void UpdateClock(DisplayOptions options, DateTime now)
        {
            appearance = options;
            stamp.Text = sourceTime.HasValue ? sourceNote + "  ·  " + LocalTime.Age(sourceTime.Value, now) + "  ·  " + LocalTime.Display(sourceTime.Value) : sourceNote;
            bool changed = false;
            foreach (var dial in dials) changed |= dial.UpdateClock(options, now, animations && Enabled && Visible && IsHandleCreated);
            if (changed) motion.Start();
        }

        private void Finish(string note, string problem, DateTime? time)
        {
            sourceNote = note; sourceTime = time;
            stamp.Text = time.HasValue ? note + "  ·  " + LocalTime.Display(time.Value) : note;
            error.Text = problem ?? ""; tips.SetToolTip(error, error.Text);
            tips.SetToolTip(stamp, Services.RefreshCondition(Name));
            bool animate = false;
            var now = DateTime.UtcNow;
            if (appearance != null) foreach (var dial in dials) dial.UpdateClock(appearance, now);
            if (animations && Visible && IsHandleCreated && previous.Count > 0)
            {
                var matches = previous.GroupBy(d => Tuple.Create(d.Caption, d.Unit))
                    .ToDictionary(group => group.Key, group => new Queue<QuotaDial>(group));
                foreach (var dial in dials)
                {
                    Queue<QuotaDial> group;
                    if (matches.TryGetValue(Tuple.Create(dial.Caption, dial.Unit), out group) && group.Count > 0)
                        animate |= dial.StartChange(group.Dequeue(), time, now);
                }
            }
            foreach (var old in previous) old.Dispose();
            previous = null;
            var occurrences = new Dictionary<Tuple<string,string>,int>();
            foreach (var dial in dials)
            {
                if (dial.Unit != null)
                {
                    var key = Tuple.Create(dial.WindowName, dial.Unit);
                    int occurrence; occurrences.TryGetValue(key, out occurrence); occurrences[key] = occurrence + 1;
                    dial.Ring.Target = new QuotaTarget(Name, dial.WindowName, dial.Unit, occurrence);
                    dial.Ring.ContextMenuStrip = actorMenu;
                    dial.SetReplay(allowReplay ? ReplayQuota : null);
                }
                dial.Ring.Details=()=>OpenDetails(dial.Ring);
                if(dial.Unit==null)dial.Ring.ContextMenuStrip=menu;
                Controls.Add(dial);
            }
            ResumeLayout(false);
            if (ContentChanged != null) ContentChanged();
            if (animate) motion.Start();
        }

        internal GlanceReading Glance(DateTime now)
        {
            var row = new GlanceReading { Id = Name, Value = "—" };
            string note = sourceNote;
            var available = dials.Where(d => d.Amount.HasValue && !d.Disabled).ToList();
            if (available.Count == 0)
            {
                if (dials.Count > 0) note = dials[0].Caption;
            }
            else if (service == Services.DeepSeek || service == Services.Kimi)
            {
                row.Value = string.Join("  ·  ", available.Select(d => d.Unit + " " + d.ValueText));
                row.State = insufficient || available.All(d => d.Amount <= 0) ? GlanceState.Empty :
                    available.Any(d => d.IsLow) ? GlanceState.Low : GlanceState.Ready;
                if (appearance != null)
                    row.ReportMood = GlanceReading.CombinedMood(available.Select(d =>
                        TheatreCue.Classify(appearance, d.Unit, d.Amount, false, d.Disabled)));
                note = row.State == GlanceState.Low ? Loc.T("餘額偏低") : Loc.T("可用餘額");
            }
            else
            {
                var active = available.Where(d => !d.ResetUtc.HasValue || d.ResetUtc.Value > now).ToList();
                var candidates = active.Count == 0 ? available : active;
                var best = candidates.Where(d => d.Unit == "%").OrderBy(d => d.Amount).FirstOrDefault() ?? candidates[0];
                row.Value = best.ValueText; note = best.Caption;
                if (appearance != null)
                    row.ReportMood = TheatreCue.Classify(appearance, best.Unit, best.Amount, active.Count == 0, best.Disabled);
                if (active.Count == 0) note += Loc.T(" · 重設待更新");
                else
                {
                    row.Percent = best.Unit == "%" ? best.Amount : null;
                    row.State = best.Amount <= 0 ? GlanceState.Empty : best.IsLow ? GlanceState.Low : GlanceState.Ready;
                    if (best.IsLow) note += Loc.T(" · 偏低");
                }
            }
            if (error.Text.Length > 0)
            {
                note = error.Text;
                if (!insufficient) row.State = GlanceState.Attention;
            }
            row.Detail = note + (stamp.Text.Length == 0 ? "" : Environment.NewLine + stamp.Text);
            return row;
        }

        public void SetManual(ManualSnapshot record, bool writable, string source = null, string hint = null,
            bool hasManual = false, bool syncEnabled = false, string emptyCaption = null)
        {
            Start();
            if (record != null) foreach (QuotaRow row in record.Rows) dials.Add(QuotaDial.Manual(service, row, tips));
            if (dials.Count == 0)
                dials.Add(new QuotaDial(service, "—", emptyCaption ?? (syncEnabled ? (service == Services.Antigravity ? Loc.T("等待 CLI 回報") : Loc.T("等待額度事件")) : Loc.T("尚未記錄")), "", null, false, true, tips));
            action.Text = (hasManual || (record != null && source == null)) ? Loc.T("編輯記錄") : Loc.T("記錄額度"); action.Enabled = writable;
            if (sync != null) { sync.Enabled = writable; sync.Text = syncEnabled ? Loc.T("同步設定") : SyncLabel; }
            string note = record == null ? (syncEnabled ? (service == Services.Antigravity ? Loc.T("額度來源 · Antigravity CLI") : Loc.T("已啟用本機同步")) : Loc.T("手動記錄")) :
                (source ?? Loc.T("手動記錄"));
            Finish(note, hint, record == null ? (DateTime?)null : record.RecordedUtc);
        }

        public void AddUsdOption(Action change)
        {
            usdOption = (ToolStripMenuItem)menu.Items.Add(Loc.T("顯示美元餘額"), null, (s,e) => change());
        }

        public ToolStripMenuItem AddAccountOption(Action query)
        {
            var item = new ToolStripMenuItem(Loc.T("立即查詢帳戶額度"), null, (s,e) => query());
            menu.Items.Insert(0, item);
            return item;
        }

        public void SetBalance(BalanceSnapshot record, bool connected, bool busy, string feedback, bool writable, bool showUsd, bool international)
        {
            Start(); this.international = international;
            if (usdOption != null) { usdOption.Checked = showUsd; usdOption.Enabled = writable; }
            if (record == null)
                dials.Add(new QuotaDial(service, "—", busy ? Loc.T("正在查詢…") : connected ? Loc.T("等待餘額資料") : Loc.T("尚未連接"), "", null, false, true, tips));
            else foreach (Money item in record.Balances)
                if (service != Services.DeepSeek || showUsd || item.Currency != "USD") dials.Add(QuotaDial.Balance(service, item, tips));
            insufficient = record != null && !record.Available && string.IsNullOrEmpty(feedback);
            if (insufficient) feedback = Loc.T("官方回報餘額不足以呼叫 API");
            action.Text = connected ? Loc.T("管理連線") : Loc.T("連接金鑰"); action.Enabled = writable && !busy;
            string note = record == null ? Services.Frequency(service) : dials.Count == 0 ? Loc.T("美元已隱藏") : Loc.T("上次成功查詢");
            Finish(note, feedback, record == null ? (DateTime?)null : record.CheckedUtc);
        }

        protected override void Dispose(bool disposing)
        { if (disposing) { motion.Stop(); motion.Dispose(); tips.Dispose(); menu.Dispose(); actorMenu.Dispose(); } base.Dispose(disposing); }
    }
}
