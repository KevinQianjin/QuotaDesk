using System;
using System.Diagnostics;
using System.Runtime.Serialization;

namespace QuotaDesk
{
    internal enum TheatreMode { Off, Still, Animated, Continuous }
    internal enum Scholar { Einstein, Newton, Gauss, Bean, Oppenheimer, Turing }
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
        internal const int ReplyDurationMs = 2200;
        internal const int FrameMs = 32;
        internal QuotaMood Mood { get; private set; }
        private DateTime? reset;
        private bool initialized;
        private long? started, replied, paired;
        private DateTime? lastReport;
        internal string SourceScope;
        internal bool Idle;
        internal static float IdlePhase { get { return (float)((Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency % 3.6) / 3.6); } }
        internal const int DuetDurationMs = 3000;
        internal float DuetProgress
        {
            get
            {
                return Elapsed(paired, DuetDurationMs);
            }
        }

        internal bool DuetMoves { get; private set; }

        internal void StillDuet()
        {
            DuetMoves = false;
        }
        private Scholar replyCharacter;
        internal int ReplyIndex { get; private set; }
        internal bool ReplyMoves { get; private set; }
        private static float Elapsed(long? start, int duration)
        {
            if (!start.HasValue) return -1;
            float t = (float)((Stopwatch.GetTimestamp() - start.Value) * 1000.0 / Stopwatch.Frequency / duration);
            return t < 1 ? t : -1;
        }
        internal float Progress { get { return Elapsed(started, DurationMs); } }
        internal float ReplyProgress { get { return Elapsed(replied, ReplyDurationMs); } }
        internal string Reply { get { return ReplyProgress < 0 ? null : ScholarArt.ReplyText(replyCharacter, ReplyIndex); } }
        internal int NextFrameMs
        {
            get
            {
                float pair = DuetProgress;
                if (Progress >= 0 || (pair >= 0 && DuetMoves))
                    return FrameMs;
                int untilPairEnd = pair < 0 ? 0 : Math.Max(1, (int)Math.Ceiling((1 - pair) * DuetDurationMs));
                float t = ReplyProgress;
                if (t < 0)
                    return Idle ? 100 : untilPairEnd;
                int replyDelay = ReplyMoves ? FrameMs : Math.Max(1, (int)Math.Ceiling((1 - t) * ReplyDurationMs));
                return untilPairEnd == 0 ? replyDelay : Math.Min(replyDelay, untilPairEnd);
            }
        }
        internal void SetCharacter(Scholar character)
        {
            if (replied.HasValue && replyCharacter != character) replied = null;
        }
        internal void Greet(Scholar character, bool animate)
        {
            ReplyIndex = replied.HasValue && replyCharacter == character ? (ReplyIndex + 1) % ScholarArt.RepliesPerCharacter : 0;
            replyCharacter = character; replied = Stopwatch.GetTimestamp(); ReplyMoves = animate;
        }
        internal void ReduceMotion() { started = null; ReplyMoves = false; Idle = false; }
        internal void Observe(QuotaMood mood, DateTime? end, DateTime? reported, DateTime now, bool allowPlay, bool duet = false, bool duetMotion = false)
        {
            if (!allowPlay) ReduceMotion();
            if (!duet)
                paired = null;
            if (!duetMotion)
                StillDuet();
            if (initialized && Mood == QuotaMood.Waiting && reset <= now && mood != QuotaMood.Waiting &&
                (!reported.HasValue || reported < reset)) return;
            bool cycle = initialized && NextCycle(reset, end, reported, now);
            if (cycle && duet && (!lastReport.HasValue || reported > lastReport))
            {
                paired = Stopwatch.GetTimestamp();
                DuetMoves = duetMotion;
            }

            if (initialized && (mood != Mood || cycle))
                started = allowPlay ? (long?)Stopwatch.GetTimestamp() : null;
            initialized = true;
            Mood = mood;
            reset = end;
            lastReport = reported;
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
