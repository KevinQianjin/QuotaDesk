using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Xml;

namespace QuotaDesk
{
    // Reads local quota events written by the Codex client. It has no network or credential dependency.
    internal sealed class CodexUsage
    {
        private readonly Dictionary<string, FileSample> cache = new Dictionary<string, FileSample>(StringComparer.OrdinalIgnoreCase);
        private readonly string folder, prefix;
        internal string Folder { get { return folder; } }
        private const int BlockSize = 65536, MaxEventBytes = 131072;
        private static readonly byte[] Marker = Encoding.ASCII.GetBytes("\"rate_limits\"");

        private sealed class FileSample
        {
            public long Length;
            public DateTime Modified;
            public byte[] TailHash;
            public ManualSnapshot Sample;
        }

        [DataContract] private sealed class Envelope
        {
            [DataMember(Name = "timestamp")] public string Time { get; set; }
            [DataMember(Name = "type")] public string Kind { get; set; }
            [DataMember(Name = "payload")] public Payload Payload { get; set; }
        }
        [DataContract] private sealed class Payload
        {
            [DataMember(Name = "type")] public string Kind { get; set; }
            [DataMember(Name = "rate_limits")] public Limits Limits { get; set; }
        }
        [DataContract] private sealed class Limits
        {
            [DataMember(Name = "limit_id")] public string Id { get; set; }
            [DataMember(Name = "primary")] public Window Primary { get; set; }
            [DataMember(Name = "secondary")] public Window Secondary { get; set; }
        }
        [DataContract] private sealed class Window
        {
            [DataMember(Name = "used_percent")] public decimal? Used { get; set; }
            [DataMember(Name = "window_minutes")] public long? Minutes { get; set; }
            [DataMember(Name = "resets_at")] public object Reset { get; set; }
        }

        public CodexUsage(string folder)
        {
            this.folder = folder;
            prefix = this.folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        }

        // Match the same numeric date tree as the full index, including rollouts at its root.
        internal bool Tracks(string path, bool directory)
        {
            if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
            string[] parts = path.Substring(prefix.Length).Split(Path.DirectorySeparatorChar);
            int folders = directory ? parts.Length : parts.Length - 1;
            for (int i = 0; i < folders; i++)
                if (parts[i].Length == 0 || !parts[i].All(c => c >= '0' && c <= '9')) return false;
            string name = parts[parts.Length-1];
            return directory || (name.StartsWith("rollout-", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".jsonl", StringComparison.OrdinalIgnoreCase));
        }

        private bool SafeParents(FileInfo file)
        {
            for (var dir = file.Directory; dir != null && dir.FullName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase); dir = dir.Parent)
                if ((dir.Attributes & FileAttributes.ReparsePoint) != 0) return false;
            return true;
        }

        public static string DefaultFolder()
        {
            string home = Environment.GetEnvironmentVariable("CODEX_HOME");
            if (string.IsNullOrWhiteSpace(home))
                home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex");
            return Path.Combine(home, "sessions");
        }

        public static string SessionsFolder(string selected)
        {
            string path = (selected ?? "").Trim();
            if (path.Length == 0 || !Path.IsPathRooted(path)) throw new ArgumentException("請選擇 sessions 資料夾的完整路徑。");
            string full = Path.GetFullPath(path);
            if (full.Length > Path.GetPathRoot(full).Length) full = full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!string.Equals(Path.GetFileName(full), "sessions", StringComparison.OrdinalIgnoreCase))
                full = Path.Combine(full, "sessions");
            if (!Directory.Exists(full)) throw new DirectoryNotFoundException("找不到 Codex 的 sessions 資料夾。");
            return full;
        }

        public ManualSnapshot Latest(CancellationToken cancel, string[] changedPaths = null)
        {
            if (!Directory.Exists(folder)) throw new DirectoryNotFoundException();
            if (changedPaths != null)
            {
                var changed = changedPaths.Where(p => Tracks(p, false)).Select(p => new FileInfo(p));
                return ReadFiles(changed, true, false, cancel);
            }
            var files = new List<FileInfo>();
            bool unreadable = false;
            var directories = new Stack<DirectoryInfo>(); directories.Push(new DirectoryInfo(folder));
            while (directories.Count > 0)
            {
                cancel.ThrowIfCancellationRequested();
                var dir = directories.Pop();
                try
                {
                    files.AddRange(dir.EnumerateFiles("rollout-*.jsonl").Where(f => (f.Attributes & FileAttributes.ReparsePoint) == 0));
                    foreach (var child in dir.EnumerateDirectories())
                        if ((child.Attributes & FileAttributes.ReparsePoint) == 0 && child.Name.All(c => c >= '0' && c <= '9'))
                            directories.Push(child);
                }
                catch (DirectoryNotFoundException) { if (dir.FullName == folder) throw; }
                catch (UnauthorizedAccessException) { if (dir.FullName == folder) throw; unreadable = true; }
            }

            var result = ReadFiles(files, false, unreadable, cancel);
            if (cache.Count > 0)
            {
                var current = new HashSet<string>(files.Select(f => f.FullName), StringComparer.OrdinalIgnoreCase);
                foreach (var gone in cache.Keys.Where(path => !current.Contains(path)).ToArray()) cache.Remove(gone);
            }
            return result;
        }

        private ManualSnapshot ReadFiles(IEnumerable<FileInfo> files, bool notified, bool unreadable, CancellationToken cancel)
        {
            ManualSnapshot latest = null;
            ReverseReader reader = null;
            foreach (var file in files)
            {
                cancel.ThrowIfCancellationRequested();
                try
                {
                    FileSample known;
                    if (notified && (!file.Exists || (file.Attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0 || !SafeParents(file))) continue;
                    if (!cache.TryGetValue(file.FullName, out known) || notified || known.Length != file.Length || known.Modified != file.LastWriteTimeUtc)
                    {
                        using (var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                        {
                            // Capture size before reading so a simultaneous append is picked up next time.
                            var entry = new FileSample { Length = stream.Length, Modified = file.LastWriteTimeUtc };
                            if (reader == null) reader = new ReverseReader();
                            long lowerBound = 0;
                            bool endedLine = false;
                            bool appended = known != null && entry.Length > known.Length && known.Length > 0 &&
                                Signature(stream, known.Length, out endedLine).SequenceEqual(known.TailHash);
                            // Include the preceding newline so the reverse reader can identify the first appended record.
                            // Only an unfinished line needs the larger look-back.
                            if (appended) lowerBound = endedLine ? known.Length - 1 : Math.Max(0, known.Length - MaxEventBytes - 1);
                            entry.Sample = reader.Latest(stream, lowerBound, entry.Length, cancel);
                            if (appended && known.Sample != null && (entry.Sample == null || known.Sample.RecordedUtc > entry.Sample.RecordedUtc))
                                entry.Sample = known.Sample;
                            entry.TailHash = Signature(stream, entry.Length, out endedLine);
                            cache[file.FullName] = known = entry;
                        }
                    }
                    if (known.Sample != null && (latest == null || known.Sample.RecordedUtc > latest.RecordedUtc)) latest = known.Sample;
                }
                catch (FileNotFoundException) { cache.Remove(file.FullName); }
                catch (DirectoryNotFoundException) { cache.Remove(file.FullName); }
                catch (IOException) { unreadable = true; }
                catch (UnauthorizedAccessException) { unreadable = true; }
            }
            if (latest == null && unreadable) throw new IOException("無法讀取工作階段記錄。");
            return latest;
        }

        private static byte[] Signature(FileStream stream, long end, out bool endedLine)
        {
            int length = (int)Math.Min(end, 96);
            var tail = new byte[length];
            stream.Position = end - length;
            for (int i = 0; i < length; )
            {
                int n = stream.Read(tail, i, length - i);
                if (n == 0) throw new EndOfStreamException();
                i += n;
            }
            endedLine = length > 0 && tail[length-1] == (byte)'\n';
            using (var hash = SHA256.Create()) return hash.ComputeHash(tail);
        }

        // Read newest lines first. Buffers are reused for one scan and never retained with the cache.
        private sealed class ReverseReader
        {
            private readonly byte[] block = new byte[BlockSize], line = new byte[MaxEventBytes];
            private readonly DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(Envelope));

            public ManualSnapshot Latest(FileStream stream, long lowerBound, long end, CancellationToken cancel)
            {
                int start = line.Length;
                bool oversize = false;
                while (end > lowerBound)
                {
                    cancel.ThrowIfCancellationRequested();
                    int count = (int)Math.Min(end - lowerBound, block.Length); end -= count; stream.Position = end;
                    for (int read = 0; read < count; )
                    {
                        int n = stream.Read(block, read, count - read);
                        if (n == 0) throw new EndOfStreamException();
                        read += n;
                    }
                    int right = count;
                    while (right > 0)
                    {
                        int newline = Array.LastIndexOf(block, (byte)'\n', right - 1, right);
                        int left = newline + 1, length = right - left;
                        if (length > start) oversize = true;
                        if (!oversize) { start -= length; Buffer.BlockCopy(block, left, line, start, length); }
                        if (newline < 0) break;
                        if (!oversize)
                        {
                            ManualSnapshot found = Parse(line, start, serializer);
                            if (found != null) return found;
                        }
                        start = line.Length; oversize = false; right = newline;
                    }
                }
                return lowerBound > 0 || oversize ? null : Parse(line, start, serializer);
            }
        }

        private static ManualSnapshot Parse(byte[] line, int start, DataContractJsonSerializer serializer)
        {
            if (line.Length - start < Marker.Length) return null;
            bool found = false;
            for (int i = start; i <= line.Length - Marker.Length; i++)
            {
                if (line[i] != Marker[0] || line[i + 1] != Marker[1]) continue;
                int j = 2; while (j < Marker.Length && line[i + j] == Marker[j]) j++;
                if (j == Marker.Length) { found = true; break; }
            }
            if (!found) return null;
            try
            {
                Envelope ev;
                using (var bytes = new MemoryStream(line, start, line.Length - start, false))
                    ev = (Envelope)serializer.ReadObject(bytes);
                if (ev == null || ev.Kind != "event_msg" || ev.Payload == null || ev.Payload.Kind != "token_count") return null;
                var limits = ev.Payload.Limits;
                DateTimeOffset time;
                if (limits == null || (!string.IsNullOrEmpty(limits.Id) && limits.Id != "codex") ||
                    !DateTimeOffset.TryParse(ev.Time, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out time)) return null;
                var rows = new List<QuotaRow>();
                AddWindow(rows, limits.Primary, "主要時段"); AddWindow(rows, limits.Secondary, "次要時段");
                return rows.Count == 0 ? null : new ManualSnapshot { RecordedUtc = time.UtcDateTime, Rows = rows };
            }
            catch (SerializationException) { return null; }
            catch (XmlException) { return null; }
            catch (FormatException) { return null; }
            catch (OverflowException) { return null; }
        }

        private static void AddWindow(List<QuotaRow> rows, Window window, string label)
        {
            if (window != null) AddWindow(rows, window.Used, window.Minutes, window.Reset, label);
        }

        internal static void AddWindow(List<QuotaRow> rows, decimal? used, long? minutes, object resetAt, string label)
        {
            if (!used.HasValue || used < 0) return;
            if (minutes.HasValue && minutes.Value > 0)
            {
                long mins = minutes.Value;
                if (mins == 10080) label = "每週";
                else if (mins % 1440 == 0) label = (mins / 1440) + " 天";
                else if (mins % 60 == 0) label = (mins / 60) + " 小時";
                else label = mins + " 分鐘";
            }
            DateTime? reset = null;
            string raw = Convert.ToString(resetAt, CultureInfo.InvariantCulture);
            long seconds; DateTimeOffset date;
            if (long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out seconds))
            {
                if (seconds >= 0 && seconds <= 253402300799L) reset = DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime;
            }
            else if (DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out date)) reset = date.UtcDateTime;
            // Codex can report over 100% consumed when a window is exhausted.
            rows.Add(new QuotaRow { Name = label, Unit = "%", Amount = Math.Max(0m, 100m - used.Value), ResetUtc = reset });
        }
    }
}
