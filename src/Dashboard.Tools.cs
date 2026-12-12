using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed partial class Dashboard
    {
        private readonly QuotaHistory history;
        private readonly WorkSession work;
        private QuotaTarget lastWorkTarget;
        private readonly Dictionary<string, DateTime> lastChecks = new Dictionary<string, DateTime>();
        private readonly ToolStripMenuItem trayWork;
        private void BindQuotaTools()
        {
            foreach (var card in cards.Values)
            {
                card.AskQuota += OpenQuestion;
                card.ReplayQuota += OpenReplay;
                card.Work += () => OpenWork(card.Name);
                card.Diagnose += () => OpenDiagnostics(card);
                card.ContentChanged += () => ObserveCard(card);
            }
        }

        private void ApplyQuotaTools(DisplayOptions options)
        {
            history.SetRecording(writable && options.CanReplay);
            work.Enable(writable && options.FocusMode, DateTime.UtcNow);
            if (!options.CanDiagnose)
                lastChecks.Clear();
            foreach (var card in cards.Values)
            {
                card.SetTools(options);
                ObserveCard(card);
            }

            trayWork.Available = writable && options.FocusMode;
        }

        private void CheckedSource(string name)
        {
            if (CurrentDisplay().CanDiagnose)
                lastChecks[name] = DateTime.UtcNow;
        }

        private string Scope(ServiceCard card)
        {
            if (card.Name == Services.DeepSeek || card.Name == Services.Kimi)
            {
                var account = card.Name == Services.DeepSeek ? deep : kimi;
                var saved = account.Saved(data);
                return saved == null || string.IsNullOrEmpty(saved.ConnectionId) ? "unidentified" : saved.ConnectionId;
            }

            if (card.Name == Services.Codex && !card.SourceNote.StartsWith("手動", StringComparison.Ordinal))
                return "codex:" + (data.CodexFolder ?? CodexUsage.DefaultFolder()).ToUpperInvariant();
            if (card.Name == Services.Antigravity && card.SourceNote == "Antigravity CLI 回報" && agConnection != null)
                return "agy:" + agConnection.Id;
            return "manual";
        }

        private void ObserveCard(ServiceCard card)
        {
            if (!writable || closing || !card.ReportTime.HasValue)
                return;
            string scope = Scope(card);
            card.SourceScope = scope;
            var options = CurrentDisplay();
            if (!options.CanAsk && !options.CanReplay && !options.FocusMode)
                return;
            DateTime now = DateTime.UtcNow;
            foreach (var dial in card.Dials.Where(d => d.Ring.Target != null && d.Amount.HasValue && !d.Disabled))
            {
                var p = new QuotaPoint
                {
                    Time = card.ReportTime.Value,
                    Reset = dial.ResetUtc,
                    Amount = dial.Amount.Value,
                    Paid = dial.Paid
                };
                var s = history.Observe(dial.Ring.Target, scope, p, now);
                if (options.FocusMode && work.Active != null && now <= work.Active.End && work.Observe(s, options, now) && tray != null)
                {
                    string message = s.Target + Loc.T(" 剩餘 ") + QuotaPoint.Value(p.Amount, s.Target.Unit);
                    var rule = work.LastAlert;
                    relayBalloon=false; lastWorkTarget = s.Target;
                    if (rule != null && rule.Channel == AlertChannel.Character && dial.Ring.Actor != null) dial.Ring.Greet();
                    if (rule != null && rule.Channel != AlertChannel.Windows && floating != null && floating.Visible) floating.Alert(message);
                    else tray.ShowBalloonTip(3500, Loc.T("工作額度提醒"), message, ToolTipIcon.Info);
                }
            }
        }

        private QuotaSeries Live(QuotaTarget target)
        {
            ServiceCard card;
            if (target == null || !cards.TryGetValue(target.Service, out card) || !card.ReportTime.HasValue)
                return null;
            var dial = card.Dials.FirstOrDefault(d => target.Equals(d.Ring.Target) && !d.Disabled && d.Amount.HasValue);
            if (dial == null)
                return null;
            string scope = Scope(card);
            var s = history.Find(target);
            if (s != null && s.Scope == scope && s.Current.Time == card.ReportTime && s.Current.Amount == dial.Amount && s.Current.Reset == dial.ResetUtc)
                return s;
            return new QuotaSeries(target, scope)
            {
                Current = new QuotaPoint
                {
                    Time = card.ReportTime.Value,
                    Amount = dial.Amount.Value,
                    Reset = dial.ResetUtc,
                    Paid = dial.Paid
                }
            };
        }

        private void OpenQuestion(QuotaTarget target)
        {
            var options = CurrentDisplay();
            if (!options.CanAsk)
                return;
            var s = Live(target);
            var p = s == null ? null : s.Current;
            var mood = TheatreCue.Classify(options, target.Unit, p == null ? null : (decimal?)p.Amount, p != null && p.Reset <= DateTime.UtcNow, false);
            using (var dialog = new AskQuotaForm(target, options.CharacterForQuota(target), mood, i => Answer(target, i)))
                dialog.ShowDialog(this);
        }

        private string Answer(QuotaTarget target, int question)
        {
            var s = Live(target);
            if (s == null)
                return Loc.T("這個額度目前沒有有效回報。");
            var p = s.Current;
            DateTime now = DateTime.UtcNow;
            if (question == 1)
                return ReportSource(cards[target.Service]) + "\n" + QuotaToolUi.Time(p.Time, now) + "。";
            if (question == 2)
                return p.Reset.HasValue ? (p.Reset <= now ? Loc.T("重設時間已到，正在等新回報。") : Loc.T("預計在 ") + LocalTime.Display(p.Reset.Value) + Loc.T(" 重設，還有") + LocalTime.Remaining(p.Reset.Value, now) + "。") : Loc.T("這筆回報沒有提供重設時間。");
            var previous = s.Previous;
            if (previous == null && CurrentDisplay().CanReplay)
                previous = history.Range(s, now.AddDays(-7), now).LastOrDefault(x => x.Time < p.Time);
            string current = Loc.T("目前是 ") + QuotaPoint.Value(p.Amount, target.Unit) + "。";
            if (previous == null)
                return current + Loc.T("收到第二筆回報後就能比較。");
            string marker = QuotaPoint.Change(target, previous, p);
            decimal difference = p.Amount - previous.Amount;
            string delta = difference == 0 ? Loc.T("兩次額度相同。") : (difference > 0 ? Loc.T("增加 ") : Loc.T("減少 ")) + QuotaDial.DisplayAmount(Math.Abs(difference)) + (target.Unit == "%" ? Loc.T(" 個百分點") : " " + target.Unit) + "。";
            return LocalTime.Display(previous.Time) + Loc.T(" 是 ") + QuotaPoint.Value(previous.Amount, target.Unit) + "。\n" + current + delta + (marker.Length == 0 ? "" : "（" + marker + "）");
        }

        private void OpenReplay(QuotaTarget target)
        {
            var options = CurrentDisplay();
            if (!options.CanReplay)
                return;
            using (var dialog = new ReplayForm(history, Live(target), target, options, DateTime.UtcNow))
                dialog.ShowDialog(this);
        }

        private static string ReportSource(ServiceCard card)
        {
            if (card.ReportTime.HasValue && card.Name == Services.DeepSeek)
                return Loc.T("DeepSeek 官方餘額 API");
            if (card.ReportTime.HasValue && card.Name == Services.Kimi)
                return Loc.T("Moonshot 官方餘額 API");
            return card.SourceNote;
        }

        private DateTime nextCodex,nextAg,nextBalance;
        private string NextUpdate(string name,DateTime now)
        {
            DateTime next;
            string source;
            if(!writable)return Loc.T("本機紀錄唯讀，已暫停自動更新");
            if(name==Services.Codex && codexTimer.Enabled){
                next=nextCodex;source=Loc.T("本機補查，有新事件會提早讀取");
            }else if(name==Services.Antigravity && antigravityTimer.Enabled){
                next=nextAg;source=Loc.T("讀取本機 CLI 回報");
            }else if(name==Services.DeepSeek || name==Services.Kimi){
                var account=name==Services.Kimi?kimi:deep;
                if(account.Id==null || !timer.Enabled)return Loc.T("連接平台後開始定時查詢");
                next=nextBalance;source=Loc.T("查詢官方餘額");
                if(account.RetryAfter>next){
                    next=next.AddMilliseconds(Math.Ceiling((account.RetryAfter-next).TotalMilliseconds/timer.Interval)*timer.Interval);
                    source=Loc.T("平台要求稍後再試");
                }
            }else return name==Services.Codex || name==Services.Antigravity?Loc.T("啟用同步後開始檢查"):Loc.T("手動記錄");
            return (now>=next?Loc.T("稍後"):next.ToLocalTime().ToString(next.ToLocalTime().Date==now.ToLocalTime().Date?"HH:mm:ss":"MM/dd HH:mm:ss"))+"  ·  "+source;
        }
        private string[] DiagnosticStatus(ServiceCard card)
        {
            DateTime time, now = DateTime.UtcNow;
            bool checkedOnce = lastChecks.TryGetValue(card.Name, out time);
            DateTime? report = card.ReportTime;
            string note = ReportSource(card);
            string detail = card.SourceProblem;
            if (card.Name == Services.Antigravity && agConnection != null)
                report = agSample == null ? (DateTime?)null : agSample.RecordedUtc;
            else if (card.Name == Services.Codex && (journal != null || data.CodexAccountReport))
                report = data.CodexSample == null ? (DateTime?)null : data.CodexSample.RecordedUtc;
            if (string.IsNullOrWhiteSpace(detail))
                detail = Services.RefreshCondition(card.Name);
            return new[]
            {
                checkedOnce ? QuotaToolUi.Time(time, now) : Loc.T("本次尚無檢查紀錄"),
                QuotaToolUi.Time(report, now),
                note,
                NextUpdate(card.Name,now),
                detail
            };
        }

        private void OpenDiagnostics(ServiceCard card)
        {
            if (!CurrentDisplay().CanDiagnose)
                return;
            bool ag = card.Name == Services.Antigravity;
            Func<Task<bool>> probe = null;
            if (ag && agConnection != null)
                probe = () => Task.Run(() => antigravity.CheckReceiver());
            Action settings = ag ? (Action)ConfigureAntigravity : card.Name == Services.Codex ? (Action)ConfigureCodex : null;
            using (var dialog = new SyncDiagnosticForm(card.Name, () => DiagnosticStatus(card), probe, settings != null))
                if (dialog.ShowDialog(this) == DialogResult.Retry && settings != null)
                    settings();
        }

        private void OpenWork(string preferred, QuotaTarget target=null)
        {
            var options = CurrentDisplay();
            if (!writable || !options.FocusMode)
                return;
            work.Enable(true, DateTime.UtcNow);
            var choices = options.Order.Where(id => !options.Hidden.Contains(id)).SelectMany(id => cards[id].Dials)
                .Select(d => Live(d.Ring.Target)).Where(s => s != null).ToList();
            using (var dialog = new WorkForm(choices, preferred, work, target))
            {
                var result = dialog.ShowDialog(this);
                if (result == DialogResult.Abort)
                    work.End(DateTime.UtcNow, false);
                else if (result == DialogResult.OK)
                {
                    var selected = dialog.Chosen.Select(s => Live(s.Target)).Where(s => s != null && dialog.Chosen.Any(old => old.FileKey == s.FileKey)).ToList();
                    if (selected.Count != dialog.Chosen.Count || !work.Start(selected, dialog.Minutes, options, DateTime.UtcNow, dialog.Preset))
                        MessageBox.Show(this, work.Problem ?? Loc.T("所選額度已更新，請重新選擇。"), Loc.T("開工模式"));
                    else if (work.InitialSummary != null) tray.ShowBalloonTip(3500, Loc.T("開工時已達提醒門檻"), work.InitialSummary, ToolTipIcon.Info);
                }
            }

            SyncFloating();
            UpdatePresentation();
        }

        private List<GlanceReading> FloatingReadings(DateTime now)
        {
            if (work.Active == null)
                return overview.Glance(now);
            var options = CurrentDisplay();
            var list = new List<GlanceReading>();
            foreach (var item in work.Active.Items)
            {
                var s = Live(item.Target);
                var p = s != null && s.FileKey == item.FileKey ? s.Current : null;
                bool waiting = p == null || p.Reset <= now;
                var reading = new GlanceReading
                {
                    Id = item.Target.Service,
                    Key = item.FileKey,
                    Title = item.Target.ToString(),
                    Value = p == null ? "—" : QuotaPoint.Value(p.Amount, item.Target.Unit),
                    State = waiting ? GlanceState.Waiting : p.Amount <= 0 ? GlanceState.Empty : options.IsLow(item.Target.Unit, p.Amount) ? GlanceState.Low : GlanceState.Ready,
                    ReportMood = p == null ? QuotaMood.Unknown : TheatreCue.Classify(options, item.Target.Unit, p.Amount, waiting, false),
                    Percent = waiting || item.Target.Unit != "%" ? null : (decimal?)p.Amount,
                    Detail = Loc.T("工作至 ") + LocalTime.Display(work.Active.End) + "  ·  " +
                        (waiting ? Loc.T("等候可用回報。") : work.Estimate(s, work.Active.Minutes, now))
                };
                list.Add(reading);
            }

            return list;
        }
    }
}
