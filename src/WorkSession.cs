using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace QuotaDesk
{
    [DataContract]
    internal sealed class WorkItem
    {
        [DataMember]
        public QuotaTarget Target;
        [DataMember]
        public string FileKey;
        [DataMember]
        public decimal? First, Latest;
        [DataMember]
        public DateTime? LastUtc, Reset;
        [DataMember]
        public decimal? Paid;
        [DataMember]
        public bool Warned, Broken;
        [DataMember]
        public bool? WasLow;
        [DataMember(EmitDefaultValue=false)] public bool Deferred;
        [DataMember(EmitDefaultValue=false)] public WorkRule DeferredRule;
    }

    [DataContract]
    internal sealed class WorkPeriod
    {
        [DataMember]
        public DateTime Start, End;
        [DataMember]
        public List<WorkItem> Items;
        [DataMember(EmitDefaultValue=false)] public List<WorkRule> Rules;
        [DataMember(EmitDefaultValue=false)] public bool Muted;
        [DataMember(EmitDefaultValue=false)] public DateTime? SnoozeUntil;
        [DataMember(EmitDefaultValue=false)] public Scholar? Actor;
        internal int Minutes
        {
            get
            {
                return (int)(End - Start).TotalMinutes;
            }
        }
    }

    [DataContract]
    internal sealed class WorkSample
    {
        [DataMember]
        public string FileKey;
        [DataMember]
        public int Minutes;
        [DataMember]
        public DateTime End;
        [DataMember]
        public decimal Used;
    }

    [DataContract]
    internal sealed class WorkLog
    {
        [DataMember]
        public WorkPeriod Active;
        [DataMember(EmitDefaultValue=false)] public List<WorkPreset> Presets;
        [DataMember]
        public List<WorkSample> Samples = new List<WorkSample>();
    }

    internal sealed partial class WorkSession
    {
        private readonly string path;
        private WorkLog log;
        internal string Problem { get; private set; }

        internal WorkPeriod Active
        {
            get
            {
                return log == null ? null : log.Active;
            }
        }

        internal WorkSession(string path)
        {
            this.path = path;
        }

        internal void Enable(bool enabled, DateTime now)
        {
            if (!enabled)
            {
                if (Active != null)
                    End(now, false);
                return;
            }

            if (log == null)
            {
                try
                {
                    log = LocalFiles.Load<WorkLog>(path) ?? new WorkLog();
                }
                catch (Exception)
                {
                    Problem = Loc.T("開工紀錄無法讀取。");
                    return;
                }

                if (log.Samples == null)
                    log.Samples = new List<WorkSample>();
                log.Samples.RemoveAll(s => s == null || s.End < now.AddDays(-30) || s.Minutes <= 0 || s.Used < 0);
                if (Active != null && (Active.Items == null || Active.Items.Count == 0 || Active.Minutes < 15 || Active.Minutes > 240 ||
                    Active.Items.Any(i => i == null || i.Target == null || !i.Target.Valid || string.IsNullOrEmpty(i.FileKey))))
                    log.Active = null;
            }

            Expire(now);
        }

        private void Save()
        {
            try
            {
                LocalFiles.Save(path, log);
                Problem = null;
            }
            catch (Exception)
            {
                Problem = Loc.T("開工紀錄無法寫入，目前工作只保存在本次程式中。");
            }
        }

        internal bool Start(IEnumerable<QuotaSeries> quotas, int minutes, DisplayOptions options, DateTime now, WorkPreset preset = null)
        {
            if (!options.FocusMode || log == null || Active != null || minutes < 15 || minutes > 240)
                return false;
            var items = quotas.Where(s => s != null && s.Current != null).Distinct().Select(s =>
            {
                var item = new WorkItem
                {
                    Target = s.Target,
                    FileKey = s.FileKey
                };
                var p = s.Current;
                if (p.Time <= now && now - p.Time <= TimeSpan.FromMinutes(5) && !(p.Reset <= now))
                {
                    item.First = item.Latest = p.Amount;
                    item.LastUtc = p.Time;
                    item.Reset = p.Reset;
                    item.Paid = p.Paid;
                    item.WasLow = options.IsLow(s.Target.Unit, p.Amount);
                }

                return item;
            }).ToList();
            if (items.Count == 0)
                return false;
            log.Active = new WorkPeriod
            {
                Start = now,
                End = now.AddMinutes(minutes),
                Items = items
            };
            InitializeRules(preset);
            Save();
            return true;
        }

        internal bool Expire(DateTime now)
        {
            if (Active == null || now < Active.End)
                return false;
            End(now, true);
            return true;
        }

        internal void End(DateTime now, bool completed)
        {
            var period = Active;
            if (period == null)
                return;
            if (completed && now >= period.End)
                foreach (var item in period.Items.Where(v => !v.Broken && v.First.HasValue && v.Latest.HasValue && v.LastUtc >= period.End.AddMinutes(-5) && !(v.Reset <= period.End)))
                    log.Samples.Add(new WorkSample { FileKey = item.FileKey, End = period.End, Minutes = period.Minutes, Used = item.First.Value - item.Latest.Value });
            log.Samples = log.Samples.Where(s => s.End >= now.AddDays(-30)).OrderByDescending(s => s.End).Take(500).ToList();
            log.Active = null;
            Save();
        }

        internal bool Observe(QuotaSeries series, DisplayOptions options, DateTime? observedAt=null)
        {
            if (Active == null)
                return false;
            var item = Active.Items.FirstOrDefault(i => i.Target.Equals(series.Target));
            var point = series.Current;
            if (item == null || point.Time < Active.Start || point.Time > Active.End)
                return false;
            if (item.FileKey != series.FileKey)
            {
                if (!item.Broken)
                {
                    item.Broken = true;
                    Save();
                }

                return false;
            }

            if (point.Time <= item.LastUtc || point.Reset <= point.Time || observedAt.HasValue && (point.Time>observedAt || observedAt-point.Time>TimeSpan.FromMinutes(5) || point.Reset<=observedAt))
                return false;
            if (item.LastUtc.HasValue)
            {
                if (point.Time - item.LastUtc.Value > TimeSpan.FromMinutes(15) || point.Amount > item.Latest || point.Paid > item.Paid ||
                    TheatreCue.NextCycle(item.Reset, point.Reset, point.Time, point.Time))
                    item.Broken = true;
            }
            else
            {
                item.First = point.Amount;
                if (point.Time > Active.Start.AddMinutes(5))
                    item.Broken = true;
            }

            bool low = options.IsLow(item.Target.Unit, point.Amount);
            bool notify = !item.Warned && item.WasLow == false && low;
            LastAlert = null;
            if (HasCustom(item.Target))
            {
                LastAlert = Cross(item, point.Amount);
                notify = LastAlert != null;
            }
            if (notify && Active.SnoozeUntil > point.Time && !Active.Muted) { item.Deferred=true; item.DeferredRule=LastAlert; }
            notify = notify && !Active.Muted && !(Active.SnoozeUntil > point.Time);
            item.Warned |= notify || item.Deferred;
            item.WasLow = low;
            item.Latest = point.Amount;
            item.Reset = point.Reset;
            item.Paid = point.Paid;
            item.LastUtc = point.Time;
            Save();
            return notify;
        }

        internal string Estimate(QuotaSeries series, int minutes, DateTime now)
        {
            if (log == null || series == null)
                return Loc.T("尚無可用的工作紀錄。");
            var uses = log.Samples.Where(s => s.FileKey == series.FileKey && s.Minutes == minutes && s.End >= now.AddDays(-30))
                .OrderByDescending(s => s.End).Take(10).Select(s => s.Used).ToList();
            if (uses.Count < 3)
                return Loc.T("已累積 ") + uses.Count + Loc.T("/3 次同時長的完整紀錄。");
            string unit = series.Target.Unit == "%" ? Loc.T(" 個百分點") : " " + series.Target.Unit;
            return Loc.T("最近 ") + uses.Count + Loc.T(" 次 ") + minutes + Loc.T(" 分鐘工作下降 ") + QuotaDial.DisplayAmount(uses.Min()) + "～" + QuotaDial.DisplayAmount(uses.Max()) + unit + "。";
        }
    }
}
