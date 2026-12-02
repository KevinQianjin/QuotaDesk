using System;
using System.Collections.Generic;

namespace QuotaDesk
{
    internal enum TheatreMode { Off, Still, Animated }
    internal enum Scholar { Einstein, Newton, Gauss }
    internal enum QuotaMood { Unknown, Low, Working, High, Waiting }

    internal sealed class TheatreCue
    {
        internal readonly string Service, Window;
        internal readonly Tuple<string, string, string, int> Key;
        internal readonly QuotaMood Mood;
        internal readonly DateTime? Reset, Reported;
        internal TheatreCue(string service, string window, string unit, int occurrence, QuotaMood mood, DateTime? reset, DateTime? reported)
        {
            Service = service; Window = window; Mood = mood; Reset = reset; Reported = reported;
            Key = Tuple.Create(service, window, unit, occurrence);
        }

        internal int Priority { get { return Mood == QuotaMood.Low ? 0 : Mood == QuotaMood.Waiting ? 1 : Mood == QuotaMood.High ? 2 : 3; } }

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

    // Keep observations across reconstructed cards. Opening the window or reading the same snapshot is silent.
    internal sealed class TheatreDirector
    {
        internal const int DurationMs = 2400;
        private Dictionary<Tuple<string, string, string, int>, TheatreCue> previous = new Dictionary<Tuple<string, string, string, int>, TheatreCue>();
        internal TheatreCue Selected { get; private set; }
        private DateTime holdUntil;

        internal void Clear() { previous.Clear(); Selected = null; holdUntil = DateTime.MinValue; }

        internal bool Observe(List<TheatreCue> readings, DateTime now, bool allowPlay)
        {
            var current = new Dictionary<Tuple<string, string, string, int>, TheatreCue>();
            TheatreCue changed = null, retained = null, resting = null, firstLow = null;
            foreach (var reading in readings)
            {
                TheatreCue old;
                previous.TryGetValue(reading.Key, out old);
                var cue = reading;
                if (old != null && old.Mood == QuotaMood.Waiting && old.Reset <= now && reading.Mood != QuotaMood.Unknown &&
                    (!reading.Reported.HasValue || reading.Reported < old.Reset)) cue = old;
                current.Add(cue.Key, cue);
                if (cue.Mood == QuotaMood.Unknown) continue;
                if (Selected != null && Selected.Key.Equals(cue.Key)) retained = cue;
                if (resting == null || cue.Priority < resting.Priority) resting = cue;
                if (old == null || old.Mood == QuotaMood.Unknown)
                {
                    if (firstLow == null && cue.Mood == QuotaMood.Low) firstLow = cue;
                    continue;
                }
                if (old.Mood == cue.Mood && !TheatreCue.NextCycle(old.Reset, cue.Reset, cue.Reported, now)) continue;
                if (changed == null || cue.Priority < changed.Priority) changed = cue;
            }
            previous = current;
            if (changed != null && (now >= holdUntil || retained == null || retained.Mood == QuotaMood.Unknown ||
                changed.Key.Equals(retained.Key) || changed.Priority < retained.Priority))
            {
                Selected = changed;
                holdUntil = allowPlay ? now.AddMilliseconds(DurationMs) : now;
                return allowPlay;
            }
            Selected = retained ?? resting;
            if (firstLow != null && now >= holdUntil && (Selected == null || Selected.Mood != QuotaMood.Low))
                Selected = firstLow;
            return false;
        }
    }
}
