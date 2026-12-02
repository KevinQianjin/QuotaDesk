using System;
using System.Diagnostics;
using System.Runtime.Serialization;

namespace QuotaDesk
{
    internal enum TheatreMode { Off, Still, Animated }
    internal enum Scholar { Einstein, Newton, Gauss, Bean }
    internal enum QuotaMood { Unknown, Low, Working, High, Waiting }

    // A quota belongs to a service and a named window/currency. Only indistinguishable
    // duplicate rows need an occurrence number. Values, deadlines and display order are not identity.
    [DataContract]
    internal sealed class QuotaTarget : IEquatable<QuotaTarget>
    {
        [DataMember] public string Service { get; private set; }
        [DataMember] public string Window { get; private set; }
        [DataMember] public string Unit { get; private set; }
        [DataMember(EmitDefaultValue=false)] public int Occurrence { get; private set; }
        public QuotaTarget(string service, string window, string unit, int occurrence = 0)
        { Service = service; Window = window; Unit = unit; Occurrence = occurrence; }
        public bool Equals(QuotaTarget other)
        {
            return other != null && Service == other.Service && Window == other.Window && Unit == other.Unit && Occurrence == other.Occurrence;
        }
        public override bool Equals(object obj) { return Equals(obj as QuotaTarget); }
        public override int GetHashCode() { return Tuple.Create(Service, Window, Unit, Occurrence).GetHashCode(); }
        public bool Valid { get { return Array.IndexOf(Services.DefaultOrder, Service) >= 0 && !string.IsNullOrWhiteSpace(Window) &&
            Window.Length <= 180 && !string.IsNullOrWhiteSpace(Unit) && Unit.Length <= 24 && Occurrence >= 0; } }
        public override string ToString()
        {
            string label = Services.Caption(Service) + " · " + Window;
            if (Unit != "%" && !Window.StartsWith(Unit + " ", StringComparison.Ordinal)) label += "（" + Unit + "）";
            return Occurrence > 0 ? label + " #" + (Occurrence+1) : label;
        }
    }

    // One observation per quota, retained across UI rebuilds. Motion uses a monotonic clock.
    internal sealed class TheatreCue
    {
        internal const int DurationMs = 2400;
        internal QuotaMood Mood { get; private set; }
        private DateTime? reset;
        private bool initialized;
        private long? started;
        internal float Progress
        {
            get
            {
                if (!started.HasValue) return -1;
                float t = (float)((Stopwatch.GetTimestamp() - started.Value) * 1000.0 / Stopwatch.Frequency / DurationMs);
                return t < 1 ? t : -1;
            }
        }
        internal void Observe(QuotaMood mood, DateTime? end, DateTime? reported, DateTime now, bool allowPlay)
        {
            if (!allowPlay) started = null;
            if (initialized && Mood == QuotaMood.Waiting && reset <= now && mood != QuotaMood.Waiting &&
                (!reported.HasValue || reported < reset)) return;
            if (initialized && (mood != Mood || NextCycle(reset, end, reported, now)))
                started = allowPlay ? (long?)Stopwatch.GetTimestamp() : null;
            initialized = true; Mood = mood; reset = end;
        }

        internal static QuotaMood Classify(DisplayOptions options, string unit, decimal? value, bool expired, bool disabled)
        {
            if (disabled) return QuotaMood.Unknown;
            if (expired) return QuotaMood.Waiting;
            if (!value.HasValue) return QuotaMood.Unknown;
            if (options.IsLow(unit, value)) return QuotaMood.Low;
            decimal low, high;
            switch (unit)
            {
                case "%": low = options.PercentThreshold; high = options.HighPercentThreshold; break;
                case "CNY": low = options.LowCny; high = options.HighCny; break;
                case "USD": low = options.LowUsd; high = options.HighUsd; break;
                default: return QuotaMood.Unknown;
            }
            if (high > 0 && value >= high) return QuotaMood.High;
            return low > 0 || high > 0 ? QuotaMood.Working : QuotaMood.Unknown;
        }
        internal static bool NextCycle(DateTime? oldEnd, DateTime? newEnd, DateTime? report, DateTime now)
        {
            return oldEnd.HasValue && oldEnd <= now && report >= oldEnd && (newEnd == null || newEnd > now);
        }
    }
}
