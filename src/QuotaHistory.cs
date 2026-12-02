using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace QuotaDesk
{
    internal sealed class QuotaPoint
    {
        public DateTime Time;
        public DateTime? Reset;
        public decimal Amount;
        public decimal? Paid;
        public bool BreakBefore;
        internal static bool NewCycle(QuotaPoint a, QuotaPoint b)
        {
            return a != null && TheatreCue.NextCycle(a.Reset, b.Reset, b.Time, b.Time);
        }

        internal static string Change(QuotaTarget target, QuotaPoint a, QuotaPoint b)
        {
            if (a == null || b.BreakBefore)
                return "";
            if (NewCycle(a, b))
                return "新週期回報";
            if (b.Paid > a.Paid)
                return target.Service == Services.Kimi ? "現金餘額增加" : "儲值餘額增加";
            return b.Amount > a.Amount && (target.Unit == "USD" || target.Unit == "CNY") ? "餘額增加" : "";
        }

        internal static string Value(decimal value, string unit)
        {
            return QuotaDial.DisplayAmount(value) + (unit == "%" ? "%" : " " + unit);
        }
    }

    internal sealed class QuotaSeries
    {
        internal readonly QuotaTarget Target;
        internal readonly string Scope, FileKey;
        internal QuotaPoint Current, Previous, Written;
        internal bool ReadTail, BreakNext;
        internal QuotaSeries(QuotaTarget target, string scope)
        {
            Target = target;
            Scope = scope;
            using (var hash = SHA256.Create())
            {
                // Length-prefix the strings so arbitrary model names cannot collide with separators.
                using (var bytes = new MemoryStream())
                using (var writer = new BinaryWriter(bytes))
                {
                    writer.Write(scope);
                    writer.Write(target.Service);
                    writer.Write(target.Window);
                    writer.Write(target.Unit);
                    writer.Write(target.Occurrence);
                    FileKey = BitConverter.ToString(hash.ComputeHash(bytes.ToArray())).Replace("-", "");
                }
            }
        }
    }

    internal sealed class QuotaHistory
    {
        private const int RowBytes = 49;
        private readonly string folder;
        private readonly Dictionary<QuotaTarget, QuotaSeries> series = new Dictionary<QuotaTarget, QuotaSeries>();
        private bool recording, resumed;
        private DateTime cleaned;
        internal string Problem { get; private set; }

        internal QuotaHistory(string folder, bool enabled)
        {
            this.folder = folder;
            recording = enabled;
        }

        internal void SetRecording(bool enabled)
        {
            if (recording == enabled)
                return;
            recording = enabled;
            resumed = true;
            foreach (var s in series.Values)
            {
                s.BreakNext = true;
                s.ReadTail = false;
            }
        }

        internal QuotaSeries Find(QuotaTarget target)
        {
            QuotaSeries s;
            return target != null && series.TryGetValue(target, out s) ? s : null;
        }

        private string FileFor(QuotaSeries s, DateTime day)
        {
            return Path.Combine(folder, day.ToString("yyyyMMdd", CultureInfo.InvariantCulture), s.FileKey + ".qdh");
        }

        private static QuotaPoint ReadRow(BinaryReader r)
        {
            long time = r.ReadInt64();
            decimal value = r.ReadDecimal();
            long end = r.ReadInt64();
            decimal paid = r.ReadDecimal();
            byte flags = r.ReadByte();
            return new QuotaPoint
            {
                Time = new DateTime(time, DateTimeKind.Utc),
                Amount = value,
                Reset = end == 0 ? (DateTime?)null : new DateTime(end, DateTimeKind.Utc),
                Paid = (flags & 1) == 0 ? (decimal?)null : paid,
                BreakBefore = (flags & 2) != 0
            };
        }

        private static void WriteRow(BinaryWriter w, QuotaPoint p)
        {
            w.Write(p.Time.Ticks);
            w.Write(p.Amount);
            w.Write(p.Reset.HasValue ? p.Reset.Value.Ticks : 0L);
            w.Write(p.Paid ?? 0);
            w.Write((byte)((p.Paid.HasValue ? 1 : 0) | (p.BreakBefore ? 2 : 0)));
        }

        private QuotaPoint Tail(QuotaSeries s, DateTime today)
        {
            for (int day = 0; day <= 7; day++)
            {
                string path = FileFor(s, today.AddDays(-day));
                if (!File.Exists(path))
                    continue;
                using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var r = new BinaryReader(f))
                {
                    long complete = f.Length / RowBytes;
                    if (complete == 0)
                        continue;
                    f.Position = (complete - 1) * RowBytes;
                    return ReadRow(r);
                }
            }

            return null;
        }

        private void Clean(DateTime day)
        {
            if (cleaned == day || !Directory.Exists(folder))
                return;
            foreach (string sub in Directory.GetDirectories(folder))
            {
                DateTime date;
                if (!DateTime.TryParseExact(Path.GetFileName(sub), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date) || date >= day.AddDays(-7))
                    continue;
                if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) != 0)
                    continue;
                foreach (string file in Directory.GetFiles(sub, "*.qdh"))
                    File.Delete(file);
                if (!Directory.EnumerateFileSystemEntries(sub).Any())
                    Directory.Delete(sub);
            }

            cleaned = day;
        }

        internal QuotaSeries Observe(QuotaTarget target, string scope, QuotaPoint point, DateTime now)
        {
            var s = Find(target);
            if (s == null || s.Scope != scope)
                series[target] = s = new QuotaSeries(target, scope)
                {
                    BreakNext = resumed
                };
            if (s.Current != null && point.Time < s.Current.Time)
                return s;
            if (s.Current == null || point.Time > s.Current.Time)
                s.Previous = s.Current;
            s.Current = point;
            if (!recording || point.Time < now.AddDays(-7) || point.Time > now.AddMinutes(1))
                return s;
            try
            {
                Clean(now.Date);
                if (!s.ReadTail)
                {
                    s.Written = Tail(s, now.Date);
                    s.ReadTail = true;
                }

                var prior = s.Written;
                if (prior != null && (prior.Time > point.Time || (prior.Time == point.Time && prior.Amount == point.Amount && prior.Reset == point.Reset && prior.Paid == point.Paid)))
                    return s;
                point.BreakBefore = s.BreakNext || (prior != null && prior.Time == point.Time && prior.BreakBefore);
                string path = FileFor(s, point.Time);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using (var f = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read))
                using (var w = new BinaryWriter(f))
                {
                    long length = f.Length - f.Length % RowBytes;
                    if (length != f.Length)
                        f.SetLength(length); // recover an interrupted append
                    f.Position = length;
                    WriteRow(w, point);
                }

                s.Written = point;
                s.BreakNext = false;
                Problem = null;
            }
            catch (Exception ex)
            {
                if (!StorageProblem(ex))
                    throw;
                Problem = "本機歷史無法寫入，請檢查資料夾權限或磁碟空間。";
            }

            return s;
        }

        private static bool StorageProblem(Exception e)
        {
            return e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is FormatException;
        }

        internal List<QuotaPoint> Range(QuotaSeries s, DateTime from, DateTime to)
        {
            var points = new SortedDictionary<DateTime, QuotaPoint>();
            if (!recording || s == null)
                return new List<QuotaPoint>();
            try
            {
                from = from < to.AddDays(-7) ? to.AddDays(-7) : from;
                for (var day = from.Date; day <= to.Date; day = day.AddDays(1))
                {
                    string path = FileFor(s, day);
                    if (!File.Exists(path))
                        continue;
                    using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (var r = new BinaryReader(f))
                        while (f.Position + RowBytes <= f.Length)
                        {
                            var p = ReadRow(r);
                            if (p.Time >= from && p.Time <= to)
                                points[p.Time] = p;
                        }
                }
            }
            catch (Exception ex)
            {
                if (!StorageProblem(ex))
                    throw;
                Problem = "部分本機歷史無法讀取。";
            }

            return points.Values.ToList();
        }

        internal static bool Connected(QuotaPoint a, QuotaPoint b)
        {
            return a != null && !b.BreakBefore && b.Time - a.Time <= TimeSpan.FromMinutes(15) && !QuotaPoint.NewCycle(a, b) && !(b.Paid > a.Paid);
        }
    }
}
