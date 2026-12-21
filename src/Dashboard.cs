using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed partial class Dashboard : Form
    {
        private static string DefaultFooter { get { return Loc.T("點圓環看詳情  ·  拖標題排序  ·  Ctrl + K 搜尋"); } }
        private static string SetupHint { get { return Loc.T("可啟用 Codex 或 Antigravity 同步，或連接 DeepSeek、Kimi 金鑰。"); } }
        private sealed class BalanceAccount
        {
            public readonly string Name;
            public readonly ICredentialVault Vault;
            public readonly BalanceApi Api;
            public string Id, Feedback;
            public DateTime RetryAfter;
            public bool Busy, Editing, VaultUnavailable, International;
            public BalanceAccount(string name, ICredentialVault vault, BalanceApi api) { Name = name; Vault = vault; Api = api; }
            public BalanceSnapshot Saved(Records records) { return Name == Services.Kimi ? records.Kimi : records.DeepSeek; }
            public void Put(Records records, BalanceSnapshot value)
            { if (Name == Services.Kimi) records.Kimi = value; else records.DeepSeek = value; }
        }

        private readonly RecordStore store;
        private readonly BalanceAccount deep, kimi;
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = Services.ApiMinutes * 60000 };
        private readonly Dictionary<string, ServiceCard> cards = new Dictionary<string, ServiceCard>();
        private readonly System.Windows.Forms.Timer codexTimer = new System.Windows.Forms.Timer { Interval = Services.CodexSeconds * 1000 };
        private readonly System.Windows.Forms.Timer codexChanges = new System.Windows.Forms.Timer { Interval = 250 };
        private readonly System.Windows.Forms.Timer antigravityTimer = new System.Windows.Forms.Timer { Interval = Services.AntigravitySeconds * 1000 };
        private readonly System.Windows.Forms.Timer clockTimer = new System.Windows.Forms.Timer { Interval = 30000 };
        private readonly AntigravitySetup antigravity;
        private AntigravityConnection agConnection;
        private ManualSnapshot agSample;
        private string agHint, agConfigHint;
        private bool agUpgradeChecked, agHasReceipt;
        private DateTime agSettingsCheck;
        private readonly OverviewPanel overview;
        private bool otherHasRows;
        private CodexUsage journal, reading, foregroundRead;
        private CodexFileWatch codexWatch;
        private bool codexFullPending, readingWholeFolder;
        private CancellationTokenSource scanCancel, accountCancel;
        private readonly ToolStripMenuItem accountAction;
        private string codexHint, accountHint;
        private readonly OverviewLabel footer = new OverviewLabel("", TextRole.Small, Ui.Muted, false, true);
        private readonly Button refresh;
        private readonly NotifyIcon tray;
        private readonly Icon trayIcon;
        private readonly ContextMenuStrip trayMenu;
        private readonly ToolStripMenuItem trayRefresh;
        private readonly ToolStripMenuItem trayFloating;
        private FloatingForm floating;
        private ClockIcons clockIcons;
        private DisplayOptions previewDisplay;
        private bool editingDisplay;
        private Point? previewPosition;
        private bool motionAllowed;
        private Records data;
        private bool closing, resourcesDisposed;
        private readonly bool writable;

        public Dashboard(RecordStore store, ICredentialVault vault, BalanceApi api, Icon icon, AntigravitySetup antigravity = null,
            ICredentialVault kimiVault = null, BalanceApi kimiApi = null, Records initial = null)
        {
            this.store = store;
            deep = new BalanceAccount(Services.DeepSeek, vault, api);
            kimi = new BalanceAccount(Services.Kimi, kimiVault ?? new CredentialVault(Services.Kimi), kimiApi ?? new BalanceApi(null, Services.Kimi));
            this.antigravity = antigravity ?? new AntigravitySetup(store.DirectoryPath, AntigravitySetup.DefaultSettings());
            DoubleBuffered = true; ResizeRedraw = true;
            try { data = initial ?? store.Load(); writable = true; }
            catch (Exception)
            {
                data = new Records(); writable = false;
                footer.Text = Loc.T("無法讀取本機記錄。請檢查資料檔後重新開啟程式，現有檔案會保留。");
            }
            InterfaceTypeface.Use(CurrentDisplay().Typeface);
            Ui.UseTheme(CurrentDisplay().Theme);GlassMaterial.Configure(CurrentDisplay().GlassEnabled);
            Ui.ConfigureForm(this, Program.WindowTitle, new Size(1200, 804), true);
            MinimumSize = new Size(560, 390); Icon = icon;
            footer.ForeColor = writable ? Ui.Muted : Ui.Error;
            if (!string.IsNullOrWhiteSpace(data.CodexFolder)) journal = new CodexUsage(data.CodexFolder);
            history = new QuotaHistory(store.Sidecar("history"), writable && CurrentDisplay().CanReplay);
            work = new WorkSession(store.Sidecar("work.json"));
            refresh = Ui.Button(Loc.T("重新整理"), true, (s, e) => RequestRefresh());
            var display = Ui.Button(Loc.T("設定"), false, (s, e) => OpenSettings((Control)s));
            display.Name="DashboardSettings";display.Enabled=writable;display.ContextMenuStrip=overviewMenu;
            BuildMenu();
            cards.Add(Services.Codex, new ServiceCard(Services.Codex, "Codex", () => Edit(Services.Codex), ConfigureCodex));
            cards.Add(Services.DeepSeek, new ServiceCard(Services.DeepSeek, "DeepSeek", () => ManageKey(deep)));
            cards.Add(Services.Kimi, new ServiceCard(Services.Kimi, Services.Caption(Services.Kimi), () => ManageKey(kimi)));
            cards.Add(Services.Gemini, new ServiceCard(Services.Gemini, Services.Caption(Services.Gemini), () => Edit(Services.Gemini)));
            cards.Add(Services.Antigravity, new ServiceCard(Services.Antigravity, Services.Caption(Services.Antigravity), () => Edit(Services.Antigravity), ConfigureAntigravity));
            cards.Add(Services.Other, new ServiceCard(Services.Antigravity, Services.Caption(Services.Other), () => Edit(Services.Antigravity, true)) { Name = Services.Other });
            foreach (var card in cards.Values){
                card.EditCharacter += target => ConfigureDisplay(false, target);
                card.MoveRequested+=DropService;
            }
            BindQuotaTools();
            cards[Services.DeepSeek].AddUsdOption(ToggleUsd);
            accountAction = cards[Services.Codex].AddAccountOption(QueryCodexAccount);
            accountAction.Enabled = writable;
            footer.Name = "Footer";
            if (writable) footer.Text = DefaultFooter;
            var openDesk=Ui.Button(Loc.T("進入工作台"),true,(s,e)=>OpenStudio());openDesk.Name="OpenStudio";openDesk.Enabled=writable;
            overview=new OverviewPanel(icon,refresh,display,footer,cards,null,openDesk);
            Controls.Add(overview);
            Resize+=UpdateCoverage;LocationChanged+=UpdateCoverage;
            trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add(Loc.T("顯示額度總覽"), null, (s, e) => Reveal());
            trayRefresh = (ToolStripMenuItem)trayMenu.Items.Add(Loc.T("重新整理額度"), null, (s, e) => RequestRefresh());
            trayFloating = (ToolStripMenuItem)trayMenu.Items.Add(Loc.T("顯示懸浮窗"), null, (s,e) => SetFloating(!CurrentDisplay().Floating));
            trayFloating.Enabled = writable;
            trayMenu.Items.Add(Loc.T("懸浮窗設定…"), null, (s,e) => ConfigureDisplay(true)).Enabled = writable;
            trayMenu.Items.Add(Loc.T("進入工作台…"),null,(s,e)=>OpenStudio()).Enabled=writable;
            trayMenu.Items.Add(Loc.T("搜尋成果庫…"),null,(s,e)=>{OpenStudio();if(studio!=null && !studio.IsDisposed)studio.FindWork();}).Enabled=writable;
            trayWork = (ToolStripMenuItem)trayMenu.Items.Add(Loc.T("開工模式…"), null, (s, e) => OpenWork(Services.Codex));
            ApplyQuotaTools(CurrentDisplay());
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add(Loc.T("結束程式"), null, (s, e) => { closing = true; Close(); });
            Ui.StyleMenu(trayMenu);
            trayIcon = new Icon(icon, SystemInformation.SmallIconSize);
            tray = new NotifyIcon { Icon = trayIcon, Text = Program.WindowTitle, ContextMenuStrip = trayMenu, Visible = true };
            tray.BalloonTipClicked += (s,e) => {
#if LIQUID
                if (monitorBalloon) { monitorBalloon=false; ShowCenter(balloonTarget,balloonRow); return; }
#endif
                if (relayBalloon) { relayBalloon=false; OpenRelay(); } else if (lastWorkTarget != null && work.Active != null) { Reveal(); OpenWork(lastWorkTarget.Service,lastWorkTarget); } };
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Reveal(); };
            FormClosing += (s, e) =>
            {
                if (!closing && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
                else { closing = true; timer.Stop(); codexTimer.Stop(); codexChanges.Stop(); antigravityTimer.Stop(); clockTimer.Stop(); lifetime.Cancel(); }
            };
            foreach (string name in new[] { Services.Codex, Services.Gemini, Services.Antigravity }) RenderManual(name);
            RenderBalance(deep); RenderBalance(kimi);
            overview.StatusChanged += (now) =>
            {
                if (closing || resourcesDisposed) return;
                if (work.Active!=null && now<work.Active.End) foreach(var due in work.Due(CurrentDisplay(),now)) {
                    relayBalloon=false; lastWorkTarget=due.Target;
                    string msg=due.Target+Loc.T(" 剩餘 ")+QuotaPoint.Value(due.Latest.Value,due.Target.Unit);
                    if(due.DeferredRule!=null && due.DeferredRule.Channel!=AlertChannel.Windows && floating!=null && floating.Visible) floating.Alert(msg);
                    else DashboardTip(3300,Loc.T("延後的工作提醒"),msg,ToolTipIcon.Info);
                }
                if (work.Expire(now))
                    SyncFloating();
                int next = overview.NextClockMs;
                if (work.Active != null)
                    next = Math.Min(next, Math.Max(1, (int)Math.Ceiling((work.Active.End - now).TotalMilliseconds)));
                if (clockTimer.Interval != next)
                    clockTimer.Interval = next;
                var options = previewDisplay ?? CurrentDisplay();
                if (clockIcons != null && options.AtClock) PresentClockIcons(options, now);
                if (floating != null && floating.Visible)
                    floating.Present(FloatingReadings(now), motionAllowed, work.Active != null && work.Active.Actor.HasValue ? work.Active.Actor : options.FloatCharacter, options.FloatingMode, options.FloatTalk != false);
            };
            Shown += (s,e) => {
                SyncFloating();
                if(writable && File.Exists(Path.Combine(store.Sidecar("workspace"),"projects.json")))
                    try { LoadRelay(); } catch(Exception ex) { footer.Text=Loc.T("工作紀錄 · ")+ex.Message; }
            };
            Shown += async (s, e) => { if (writable) { nextBalance=DateTime.UtcNow.AddMilliseconds(timer.Interval);timer.Start(); BindCodexWatch(); await Task.WhenAll(SyncAntigravity(true), SyncCodex(), RefreshBalance(deep), RefreshBalance(kimi)); } };
            codexTimer.Tick += async (s, e) => {nextCodex=DateTime.UtcNow.AddMilliseconds(codexTimer.Interval);await SyncCodex();};
            codexChanges.Tick += async (s, e) => { codexChanges.Stop(); await SyncCodex(false); };
            antigravityTimer.Tick += async (s,e)=>{nextAg=DateTime.UtcNow.AddMilliseconds(antigravityTimer.Interval);await SyncAntigravity(false);};
            timer.Tick += async (s, e) => {nextBalance=DateTime.UtcNow.AddMilliseconds(timer.Interval);await Task.WhenAll(RefreshBalance(deep), RefreshBalance(kimi));};
            clockTimer.Tick += (s, e) =>
            {
                if (Enabled || work.Active != null)
                    UpdatePresentation();
                else
                    clockTimer.Interval = 30000;
            };
            Activated += (s, e) => { if (Enabled) UpdatePresentation(); };
            VisibleChanged += (s, e) =>
            {
                if (closing || resourcesDisposed) return;
                overview.ResetTheatre();
                UpdateClockTimer();
                if (Visible) UpdatePresentation();
            };
            Resize += (s, e) => { if (!resourcesDisposed && WindowState == FormWindowState.Minimized) overview.ResetTheatre(); };
        }

        public void Reveal()
        {
            if (closing || IsDisposed) return;
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        private void RenderManual(string name)
        {
#if LIQUID
            glassDirty=true;
#endif
            ManualSnapshot record; data.Manual.TryGetValue(name, out record);
            if (name == Services.Codex)
            {
                bool useSample = (journal != null || data.CodexAccountReport) && data.CodexSample != null &&
                    (record == null || data.CodexSample.RecordedUtc >= record.RecordedUtc);
                string sourceName = data.CodexAccountReport ? Loc.T("Codex 官方 CLI 查詢") : Loc.T("Codex 本機回報");
                cards[name].SetManual(useSample ? data.CodexSample : record, writable,
                    useSample ? sourceName : Loc.T("手動記錄"), accountHint ?? codexHint, record != null, journal != null);
                return;
            }
            if (name != Services.Antigravity) { cards[name].SetManual(record, writable); return; }
            ManualSnapshot geminiRows = RowsInFamily(record, true), otherRows = RowsInFamily(record, false);
            bool live = agConnection != null && agSample != null;
            string source = null;
            if (live) source = Loc.T("Antigravity CLI 回報");
            else if (agConnection != null && geminiRows != null) source = agHasReceipt ? Loc.T("手動記錄（等待 Gemini 額度）") : Loc.T("手動記錄（等待 CLI）");
            cards[name].SetManual(live ? agSample : geminiRows, writable, source, agHint, record != null,
                agConnection != null, agHasReceipt ? Loc.T("已收到 CLI 狀態") : null);
            otherHasRows = otherRows != null;
            cards[Services.Other].SetManual(otherRows, writable, null, null, otherHasRows);
            overview.SetOrder(CurrentDisplay());
        }

        private DisplayOptions CurrentDisplay() { return data.Display ?? DisplayOptions.Defaults(otherHasRows); }

        private void UpdatePresentation()
        {
            if (closing || IsDisposed) return;
            var options = CurrentDisplay();
            motionAllowed = options.MotionEnabled && Ui.AllowsMotion(); overview.SetMotion(motionAllowed);
            bool fontChanged = InterfaceTypeface.Use(options.Typeface);
            if (fontChanged) Font = Ui.Body;
            bool materialChanged=GlassMaterial.Configure(options.GlassEnabled);
            bool themeChanged=Ui.UseTheme(options.Theme);
            if (themeChanged || fontChanged || materialChanged)
            {
                BackColor = Ui.Page; ForeColor = Ui.Ink; footer.ForeColor = writable ? Ui.Muted : Ui.Error;
                overview.ApplyAppearance();if(studio!=null && !studio.IsDisposed)studio.RefreshAppearance(themeChanged); Ui.StyleMenu(trayMenu); Ui.StyleTitleBar(this);
                if (floating != null) floating.RefreshTheme();
            }
            if (clockIcons != null && (previewDisplay ?? options).AtClock) clockIcons.RefreshAppearance();
            overview.UpdateClock(DateTime.UtcNow);
        }

        private void UpdateClockTimer()
        {
            clockTimer.Enabled =
#if LIQUID
                (widget!=null && widget.Visible) ||
#endif
                Visible || work.Active != null || (floating != null && floating.Visible) || (writable && (previewDisplay ?? CurrentDisplay()).AtClock);
        }

        private void PresentClockIcons(DisplayOptions options, DateTime now)
        {
            bool workStrip = work.Active != null && CurrentDisplay().FocusMode && options.Transparency < 100;
            clockIcons.Present(options.ClockIds.Select(id => cards[id].Glance(now)), workStrip || options.FloatingMode == TheatreMode.Off ? null : options.FloatCharacter,options.FloatingMode,options.FloatTalk!=false);
        }

        private void SetFloating(bool enabled)
        {
            if (closing || !writable || editingDisplay) return;
            var options = CurrentDisplay().Copy(); options.Floating = enabled;
            if (floating != null && floating.Visible && !floating.Docked) { options.FloatX = floating.Left; options.FloatY = floating.Top; }
            SaveDisplay(options);
        }

        private void SyncFloating(bool restorePosition = false)
        {
            var options = previewDisplay ?? CurrentDisplay();
            bool working = work.Active != null && CurrentDisplay().FocusMode;
            trayFloating.Checked = options.Floating;
#if LIQUID
            if (SyncGlassWidget(options, working)) return;
#endif
            if (writable && options.AtClock)
            {
                if (!working && floating != null)
                    floating.Hide();
                if (clockIcons == null) clockIcons = new ClockIcons(trayMenu, Reveal);
                clockIcons.RefreshAppearance();
                PresentClockIcons(options, DateTime.UtcNow);
                UpdateClockTimer();
                if (!working)
                    return;
            }
            else if (clockIcons != null)
                clockIcons.Hide();
            if ((options.Floating || working) && options.Transparency < 100 && writable)
            {
                if (floating == null)
                {
                    floating = new FloatingForm(Icon, Reveal, () => ConfigureDisplay(true), () =>
                    {
                        if (work.Active != null)
                        {
                            work.End(DateTime.UtcNow, false);
                            SyncFloating();
                        }
                        else
                            SetFloating(false);
                    });
                    floating.Workbench(OpenRelay);
                    floating.MovedByUser += p =>
                    {
                        if (closing) return;
                        if (editingDisplay) { previewPosition = p; return; }
                        var change = CurrentDisplay().Copy();
                        if (change.FloatX == p.X && change.FloatY == p.Y) return;
                        change.FloatX = p.X; change.FloatY = p.Y;
                        PersistDisplay(change);
                    };
                }
                floating.SetWork(working);
                bool dock = options.FloatPlacement == DisplayOptions.DockPlacement || (working && options.AtClock);
                bool moved = dock != floating.Docked;
                floating.SetDocked(dock);
                floating.SetAppearance(options.FloatTheme, options.Transparency);
                floating.Present(FloatingReadings(DateTime.UtcNow), motionAllowed, work.Active != null && work.Active.Actor.HasValue ? work.Active.Actor : options.FloatCharacter, options.FloatingMode, options.FloatTalk != false);
                if (!floating.Visible || restorePosition || moved) floating.RestorePosition(options, Screen.FromControl(this));
                if (!floating.Visible) floating.Show();
            }
            else if (floating != null) floating.Hide();
            UpdateClockTimer();
        }

        private void ConfigureDisplay(bool showFloating = false, QuotaTarget target = null, int page=0)
        {
            if (!writable || closing || editingDisplay) return;
            editingDisplay = true; previewPosition = null;
            try
            {
                var targets = cards.Values.SelectMany(card => card.Dials).Select(d => d.Ring.Target).Where(q => q != null).ToList();
                using (var dialog = new DisplayForm(CurrentDisplay(), showFloating, targets, target, OpenRelay, page))
                {
                    dialog.FloatingPreviewChanged += draft =>
                    {
                        if (previewPosition.HasValue) { draft.FloatX = previewPosition.Value.X; draft.FloatY = previewPosition.Value.Y; }
                        previewDisplay = draft; SyncFloating();
                    };
                    if (!Visible) dialog.StartPosition = FormStartPosition.CenterScreen;
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                    {
                        var options = dialog.Selection;
                        if (previewPosition.HasValue) { options.FloatX = previewPosition.Value.X; options.FloatY = previewPosition.Value.Y; }
                        previewDisplay = null; SaveDisplay(options);
                        if(dialog.OpenWorkbenchAfterApply)BeginInvoke((Action)OpenRelay);
                    }
                }
            }
            finally
            {
                editingDisplay = false; previewPosition = null; previewDisplay = null;
                if (!closing) SyncFloating(true);
            }
        }

        private void ToggleUsd()
        {
            var options = CurrentDisplay().Copy();
            options.ShowDeepSeekUsd = !options.ShowDeepSeekUsd; SaveDisplay(options);
        }

        private bool PersistDisplay(DisplayOptions options)
        {
            var next = data.Copy(); next.Display = options;
            try { store.Save(next); }
            catch (Exception) { MessageBox.Show(this, Loc.T("無法儲存顯示設定。請檢查資料夾權限及磁碟空間。"), Loc.T("顯示設定")); return false; }
            data = next; return true;
        }

        private void DropService(ServiceCard from,Point at)
        {
            if(!writable || editingDisplay || closing)return;
            var to=cards.Values.FirstOrDefault(c=>c.Visible && c.ClientRectangle.Contains(c.PointToClient(at)));
            if(to==null || to==from)return;
            var options=CurrentDisplay().Copy();var order=options.Order;
            int pos=order.IndexOf(to.Name);if(pos<0 || !order.Remove(from.Name))return;
            order.Insert(pos,from.Name);SaveDisplay(options);
        }

        private void SaveDisplay(DisplayOptions options)
        {
            if (!PersistDisplay(options)) return;
            ApplyQuotaTools(options);
            overview.ResetTheatre();
            overview.SetOrder(options); RenderBalance(deep); UpdatePresentation(); SyncFloating();
        }

        private static ManualSnapshot RowsInFamily(ManualSnapshot record, bool gemini)
        {
            if (record == null) return null;
            var rows = record.Rows.Where(row => row.IsGemini() == gemini).ToList();
            return rows.Count == 0 ? null : new ManualSnapshot { RecordedUtc = record.RecordedUtc, Rows = rows };
        }

        private async void ConfigureAntigravity()
        {
            if (!writable || closing) return;
            using (var dialog = new AntigravityForm(antigravity)) dialog.ShowDialog(this);
            await SyncAntigravity(true);
        }

        private Task agRead;
        private bool recheckAg;
        private Task SyncAntigravity(bool checkSettings)
        {
            if(closing || !writable)return Task.FromResult(false);
            if(agRead!=null && !agRead.IsCompleted){recheckAg|=checkSettings;return agRead;}
            return agRead=ReadAntigravity(checkSettings);
        }
        private async Task ReadAntigravity(bool checkSettings)
        {
            do
            {
                recheckAg=false;
                bool verify=checkSettings || DateTime.UtcNow>=agSettingsCheck;
                if(verify)agSettingsCheck=DateTime.UtcNow.AddSeconds(30);
                var current=agConnection;var sample=agSample;string before=current==null?null:current.Id;
                bool upgraded=agUpgradeChecked,receipt=false;string config=agConfigHint,hint=null;
                await Task.Run(()=>{
                    if(verify)
                    {
                        try
                        {
                            current=antigravity.Current();
                            if(current==null || current.Id!=before)sample=null;
                            if(current!=null && !upgraded){antigravity.UpgradeLegacy();upgraded=true;}
                            config=current!=null && !antigravity.IsActive(current)?Loc.T("AG-06 · 接收器或狀態列設定已變更，可在同步設定重新連接。"):null;
                        }
                        catch(Exception){config=Loc.T("無法讀取 Antigravity 同步設定，請檢查檔案格式與權限。");}
                    }
                    hint=config;if(current==null)return;
                    try
                    {
                        var latest=AntigravityFeed.Latest(antigravity.Folder,current.Id);
                        if(latest!=null && (sample==null || latest.RecordedUtc!=sample.RecordedUtc || !AntigravityFeed.SameRows(sample,latest)))sample=latest;
                        var issue=AntigravityFeed.LastIssue(antigravity.Folder,current.Id);receipt=issue!=null;
                        if(hint==null && issue!=null && (sample==null || issue.ReceivedUtc>=sample.RecordedUtc))hint=AntigravityFeed.Explain(issue.Code)+"  "+LocalTime.Display(issue.ReceivedUtc);
                        else if(hint==null && sample==null)hint=AntigravityFeed.Explain(null);
                    }
                    catch(Exception){hint=Loc.T("無法讀取 Antigravity 的本機額度記錄。");}
                });
                if(closing || IsDisposed || resourcesDisposed)return;
                bool changed=before!=(current==null?null:current.Id) || agSample!=sample || agHint!=hint || agHasReceipt!=receipt;
                agConnection=current;agSample=sample;agHasReceipt=receipt;agConfigHint=config;agHint=hint;agUpgradeChecked=upgraded;
                if(current!=null || checkSettings)CheckedSource(Services.Antigravity);
                if(!antigravityTimer.Enabled)nextAg=DateTime.UtcNow.AddMilliseconds(antigravityTimer.Interval);
                antigravityTimer.Enabled=current!=null || config!=null;
                if(changed)RenderManual(Services.Antigravity);UpdateRefreshButton();
                checkSettings=recheckAg;
            }while(recheckAg);
        }

        private void ApplyCodexFolder(string folder)
        {
            var next = data.Copy();
            if (!string.Equals(next.CodexFolder, folder, StringComparison.OrdinalIgnoreCase))
            {
                next.CodexSample = null;
                next.CodexAccountReport = false;
            }
            next.CodexFolder = folder;
            store.Save(next);
            data = next; journal = folder == null ? null : new CodexUsage(folder);
            BindCodexWatch();
            codexHint = accountHint = null; RenderManual(Services.Codex); UpdateRefreshButton();
        }

        private async void ConfigureCodex()
        {
            if (!writable || closing) return;
            using (var dialog = new CodexSourceForm(data.CodexFolder))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try { ApplyCodexFolder(dialog.SelectedFolder); }
                catch (IOException) { MessageBox.Show(this, Loc.T("無法儲存同步設定。"), Loc.T("Codex 本機同步")); return; }
                catch (UnauthorizedAccessException) { MessageBox.Show(this, Loc.T("無法寫入本機設定。"), Loc.T("Codex 本機同步")); return; }
            }
            await SyncCodex();
        }

        private void BindCodexWatch()
        {
            codexTimer.Stop(); codexChanges.Stop(); codexFullPending = false;
            if (codexWatch != null) { codexWatch.Dispose(); codexWatch = null; }
            if (scanCancel != null) scanCancel.Cancel();
            if (accountCancel != null) accountCancel.Cancel();
            if (journal == null) return;
            codexWatch = new CodexFileWatch(journal, watcher =>
            {
                try { BeginInvoke((Action)(() => { if (!closing && watcher == codexWatch) codexChanges.Start(); })); }
                catch (InvalidOperationException) { } // The form can be disposed while a notification is in flight.
            });
            nextCodex=DateTime.UtcNow.AddMilliseconds(codexTimer.Interval);codexTimer.Start();
        }

        private async Task SyncCodex(bool full = true, bool showActivity = false)
        {
            var source = journal;
            var watcher = codexWatch;
            if (watcher == null || closing || !writable) return;
            if (full && (reading != source || !readingWholeFolder)) codexFullPending = true;
            if (reading == source) return;
            string[] paths = null;
            if (!codexFullPending && !watcher.Take(out paths)) return;
            codexFullPending = false;
            readingWholeFolder = paths == null;
            if (readingWholeFolder) watcher.Connect();
            string previousHint = codexHint;
            bool changed = false;
            var cancel = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            scanCancel = cancel; reading = source;
            if (showActivity) { foregroundRead = source; UpdateRefreshButton(); }
            try
            {
                var token = cancel.Token;
                var sample = await Task.Run(() => source.Latest(token, paths), token);
                if (closing || journal != source) return;
                if (sample == null)
                {
                    if (paths == null && data.CodexSample == null) codexHint = Loc.T("此資料夾尚無可讀取的額度事件。");
                    return;
                }
                codexHint = null;
                if (data.CodexSample != null && data.CodexSample.RecordedUtc >= sample.RecordedUtc) return;
                var next = data.Copy(); next.CodexSample = sample; next.CodexAccountReport = false;
                try { store.Save(next); data = next; changed = true; accountHint = null; }
                catch (Exception) { codexHint = Loc.T("已讀取新額度，但無法儲存。下次同步會重試。"); }
            }
            catch (OperationCanceledException) { }
            catch (Exception) { if (journal == source && !closing) codexHint = Loc.T("無法讀取工作階段資料夾，請檢查同步設定。"); }
            finally
            {
                if (scanCancel == cancel) scanCancel = null;
                bool cancelledRead = cancel.IsCancellationRequested;
                cancel.Dispose();
                if (reading == source) reading = null;
                if (foregroundRead == source) foregroundRead = null;
                if (!closing && journal == source && !cancelledRead)
                    CheckedSource(Services.Codex);
                if (!closing && journal == source && (changed || codexHint != previousHint)) RenderManual(Services.Codex);
                if (!closing && codexWatch == watcher && (codexFullPending || watcher.Pending)) codexChanges.Start();
                if (!closing && showActivity) UpdateRefreshButton();
            }
        }

        private DateTime lastAutomaticQuota;
        private void DashboardTip(int timeout,string title,string message,ToolTipIcon icon)
        {
#if LIQUID
            monitorBalloon=false;
#endif
            tray.ShowBalloonTip(timeout,title,message,icon);
        }
        private void QueryCodexAccount(){QueryCodexAccount(false);}
        private async void QueryCodexAccount(bool automatic)
        {
            if (!writable || closing || accountCancel != null) return;
            var cancel = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            accountCancel = cancel; accountAction.Enabled = false; accountAction.Text = Loc.T("正在查詢帳戶額度…");
            string previousFooter = footer.Text;
            const string progress = "正在透過 Codex CLI 查詢帳戶額度…";
            bool queried = false;
            footer.Text = progress;
            accountHint = null;
            try
            {
                string preferred = data.CodexCliPath;
                string cli = await Task.Run(() => CodexAccountUsage.FindCli(preferred), cancel.Token);
                if (closing || cancel.IsCancellationRequested) return;
                if (cli == null)
                {
                    if(automatic)return;
                    using (var pick = new OpenFileDialog { Title = Loc.T("選取已安裝的官方 Codex CLI（codex.exe）"), Filter = "Codex CLI (codex.exe)|codex.exe",
                        CheckFileExists = true, RestoreDirectory = true })
                    {
                        if (pick.ShowDialog(this) != DialogResult.OK) return;
                        cli = pick.FileName;
                    }
                }
                string sessions = data.CodexFolder ?? CodexUsage.DefaultFolder();
                queried = true;
                var sample = await CodexAccountUsage.Query(cli, Path.GetDirectoryName(sessions), cancel.Token);
                if (closing || cancel.IsCancellationRequested) return;
                var next = data.Copy(); next.CodexCliPath = cli;
                if (data.CodexSample == null || data.CodexSample.RecordedUtc <= sample.RecordedUtc)
                {
                    next.CodexSample = sample; next.CodexAccountReport = true;
                }
                try { store.Save(next); data = next; codexHint = null; }
                catch (Exception) { accountHint = Loc.T("已查得帳戶額度，但無法儲存。請稍後再試。"); }
            }
            catch (OperationCanceledException) { }
            catch (CodexAccountException ex) { if (!cancel.IsCancellationRequested) accountHint = ex.Message; }
            catch (Exception) { if (!cancel.IsCancellationRequested) accountHint = Loc.T("無法查詢。請確認官方 Codex CLI 已更新並已登入 ChatGPT。"); }
            finally
            {
                if (!closing && queried && !cancel.IsCancellationRequested)
                    CheckedSource(Services.Codex);
                accountCancel = null; cancel.Dispose();
                if (!closing)
                {
                    if (footer.Text == progress) footer.Text = previousFooter == SetupHint && HasConnections ? DefaultFooter : previousFooter;
                    accountAction.Enabled = true; accountAction.Text = Loc.T("立即查詢帳戶額度"); RenderManual(Services.Codex);
                }
            }
        }

        private void ApplyManual(string name, ManualSnapshot result, bool other)
        {
            var next = data.Copy();
            if (result == null) next.Manual.Remove(name); else next.Manual[name] = result;
            store.Save(next);data = next;
            if (name != Services.Codex && name != Services.Antigravity) CheckedSource(name);
            if (other) CheckedSource(Services.Other);
            RenderManual(name);
        }

        private void Edit(string name, bool other = false)
        {
            if (!writable) return;
            ManualSnapshot previous; data.Manual.TryGetValue(name, out previous);
            using (var dialog = new ManualEditor(name, previous, other))
            {
                while (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    try { ApplyManual(name, dialog.Result, other); break; }
                    catch (Exception) { MessageBox.Show(this, Loc.T("儲存失敗。請檢查磁碟空間與資料夾權限，再試一次。"), Loc.T("無法儲存")); }
                }
            }
        }

        private void RenderBalance(BalanceAccount account)
        {
            if (closing || IsDisposed) return;
            var saved = account.Saved(data);
            if (saved != null && saved.ConnectionId != account.Id && !account.VaultUnavailable) saved = null;
            cards[account.Name].SetBalance(saved, account.Id != null, account.Busy || account.Editing, account.Feedback,
                writable, CurrentDisplay().ShowDeepSeekUsd, account.International);
            UpdateRefreshButton();
        }

        private bool HasConnections { get { return journal != null || agConnection != null || deep.Id != null || kimi.Id != null; } }

        private void UpdateRefreshButton()
        {
#if LIQUID
            glassDirty=true;
#endif
            bool updating = deep.Busy || kimi.Busy || (foregroundRead != null && foregroundRead == journal);
            refresh.Enabled = trayRefresh.Enabled = !updating && !deep.Editing && !kimi.Editing && writable;
            refresh.Text = updating && (manualRefresh || foregroundRead!=null) ? Loc.T("正在更新…") : Loc.T("重新整理");
            if (footer.Text == SetupHint && HasConnections) footer.Text = DefaultFooter;
        }

        private bool manualRefresh;
        private async void RequestRefresh()
        {
            if (!refresh.Enabled || closing) return;
            manualRefresh=true;
            try { await Task.WhenAll(SyncAntigravity(true), SyncCodex(true, true), RefreshBalance(deep), RefreshBalance(kimi)); }
            finally { manualRefresh=false; if(!closing)UpdateRefreshButton(); }
            if (!closing && !HasConnections) footer.Text = SetupHint;
        }

        private async void ManageKey(BalanceAccount account) { await ManageKey(account,this); }
        private async Task ManageKey(BalanceAccount account,IWin32Window owner)
        {
            if (account.Busy || account.Editing || !writable || closing) return;
            Connection candidate = null; account.Editing = true; RenderBalance(account);
            try
            {
                using (var dialog = new KeyEditor(account.Name, account.Id != null, account.International))
                {
                    var result = dialog.ShowDialog(owner);
                    if (result == DialogResult.OK) candidate = new Connection(Guid.NewGuid().ToString("N"), dialog.NewKey, dialog.International);
                    else if (result == DialogResult.Abort) Disconnect(account);
                }
            }
            finally { account.Editing = false; RenderBalance(account); }
            if (candidate != null) await RefreshBalance(account, candidate);
        }

        private void Disconnect(BalanceAccount account)
        {
            try { account.Vault.Remove(); }
            catch (Exception) { account.Feedback = Loc.T("無法從 Windows 認證管理員移除金鑰。"); return; }
            account.Id = null; account.VaultUnavailable = false; account.Feedback = null; account.International = false;
            var next = data.Copy(); account.Put(next, null);
            try { store.Save(next); }
            catch (Exception) { account.Feedback = Loc.T("已移除金鑰，但本機保存的餘額尚未清除。"); }
            data = next;
        }

        private async Task RefreshBalance(BalanceAccount account, Connection candidate = null)
        {
            if (account.Busy || account.Editing || closing || !writable) return;
            if (DateTime.UtcNow < account.RetryAfter)
            {
                account.Feedback = Loc.T("服務要求暫停查詢，可於 ") + LocalTime.Display(account.RetryAfter) + Loc.T(" 再更新。");
                RenderBalance(account); return;
            }
            var connection = candidate;
            if (connection == null)
            {
                try { connection = account.Vault.Read(); account.VaultUnavailable = false; account.Feedback = null; }
                catch (Exception) { account.VaultUnavailable = true; account.Feedback = Loc.T("無法讀取 Windows 認證管理員。"); RenderBalance(account); return; }
                account.Id = connection == null ? null : connection.Id;
                account.International = connection != null && connection.International;
                if (connection == null) { RenderBalance(account); return; }
            }
            account.Busy = true; account.Feedback = null; RenderBalance(account);
            try
            {
                var result = await account.Api.ReadAsync(connection.Key, connection.Id, lifetime.Token, connection.International);
                if (closing) return;
                if (candidate != null)
                {
                    try { account.Vault.Write(connection); }
                    catch (Exception) { account.Feedback = Loc.T("金鑰已驗證，但無法存入 Windows 認證管理員。"); return; }
                    account.Id = connection.Id; account.International = connection.International; account.VaultUnavailable = false;
                }
                var next = data.Copy(); account.Put(next, result);
                try { store.Save(next); }
                catch (Exception) { account.Feedback = Loc.T("已取得餘額，但無法儲存到磁碟。"); }
                data = next;
                if(relay!=null) try { relay.Store.Balance(account.Name,result); } catch(IOException) { account.Feedback=Loc.T("已更新餘額，工作對帳暫時無法寫入。"); }
            }
            catch (BalanceError ex)
            {
                account.Feedback = Loc.T(ex.Message);
                if (ex.RetryUtc.HasValue) account.RetryAfter = ex.RetryUtc.Value;
            }
            catch (OperationCanceledException) { if (!closing) account.Feedback = Loc.T("查詢逾時，可稍後再更新。"); }
            catch (HttpRequestException) { account.Feedback = Loc.T("無法連線至 ") + account.Name + Loc.T("，請檢查網絡。"); }
            catch (Exception) { account.Feedback = Loc.T("未能取得餘額，請稍後再試。"); }
            finally
            {
                account.Busy = false;
                if (!closing && !IsDisposed)
                {
                    if (candidate == null || account.Id == connection.Id)
                        CheckedSource(account.Name);
                    if (account.Feedback != null && candidate != null && account.Id != candidate.Id)
                        account.Feedback = Loc.T("新連線未儲存。") + account.Feedback;
                    RenderBalance(account);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !resourcesDisposed)
            {
                resourcesDisposed = true;
                closing = true; lifetime.Cancel(); timer.Dispose(); codexTimer.Dispose(); codexChanges.Dispose(); antigravityTimer.Dispose(); clockTimer.Dispose();
                relayTimer.Dispose();if(studio!=null)studio.Dispose();if(relay!=null)relay.Dispose();
                if (codexWatch != null) codexWatch.Dispose();
#if LIQUID
                StopMonitor();glassClock.Dispose();
                if(widget!=null)widget.Dispose();
#endif
                if (floating != null) floating.Dispose();
                if (clockIcons != null) clockIcons.Dispose();
                tray.Visible = false; tray.Dispose(); trayIcon.Dispose(); trayMenu.Dispose(); overviewMenu.Dispose(); deep.Api.Dispose(); kimi.Api.Dispose(); lifetime.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
