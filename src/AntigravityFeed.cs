using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Xml;

namespace QuotaDesk
{
    [DataContract]
    internal sealed class AntigravityConnection
    {
        [DataMember(IsRequired = true)] public string Id { get; set; }
        [DataMember(EmitDefaultValue = false)] public string PreviousStatus { get; set; }
    }

    internal static class AntigravityFeed
    {
        internal const string ProbePrefix = "QuotaDesk/receiver-check/";
        [DataContract]
        internal sealed class Receipt
        {
            [DataMember(IsRequired = true)] public string Code { get; set; }
            [DataMember(IsRequired = true)] public DateTime ReceivedUtc { get; set; }
        }

        public static string Binding(string folder) { return Path.Combine(folder, "connection.json"); }
        public static string Cache(string folder, string id)
        {
            Guid valid;
            if (!Guid.TryParseExact(id, "N", out valid)) throw new InvalidDataException("無效的同步設定。");
            return Path.Combine(folder, "quota-" + valid.ToString("N") + ".json");
        }

        internal static string ReceiptPath(string folder, string id)
        { return Path.ChangeExtension(Cache(folder, id), ".receipt.json"); }

        internal static string Explain(string code)
        {
            switch (code)
            {
                case "AG-02": return "AG-02 · 已收到 CLI 狀態，沒有額度欄位或時段。";
                case "AG-03": return "AG-03 · 已收到額度，未辨識到 Gemini 時段。";
                case "AG-04": return "AG-04 · 已收到 Gemini 時段，但剩餘數值無法讀取。";
                case "AG-05": return "AG-05 · 已啟動接收器，但狀態資料格式無法讀取。";
                default: return "AG-01 · 尚未收到 CLI 狀態，可到同步設定測試接收器。";
            }
        }

        public static AntigravityConnection Connection(string folder)
        {
            var binding = LocalFiles.Load<AntigravityConnection>(Binding(folder));
            if (binding != null) Cache(folder, binding.Id);
            return binding;
        }

        private static bool IsGemini(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || id.Length > 160 || id.Any(char.IsControl)) return false;
            string[] parts = id.ToLowerInvariant().Split(new[] { '-', '_', '.', '/', ':', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            int index = Array.IndexOf(parts, "gemini");
            return index >= 0 && (index == 0 || (parts[index - 1] != "non" && parts[index - 1] != "not")) &&
                !parts.Any(p => p == "credits" || p == "credit" || p == "claude" || p == "gpt");
        }

        private static string WindowName(string id)
        {
            switch (id.ToLowerInvariant().Replace('_', '-'))
            {
                case "gemini-weekly": return "每週";
                case "gemini-5h": case "gemini-5-hour": case "gemini-5-hours": case "gemini-five-hour": return "5 小時";
                case "gemini-daily": return "每日";
                case "gemini": return "Gemini";
                default: return id;
            }
        }

        private static string Scalar(XmlElement e, string key)
        {
            var value = e[key];
            if (value == null) return null;
            string type = value.GetAttribute("type");
            return type == "number" || type == "string" || type == "boolean" ? value.InnerText : null;
        }

        private static decimal? Number(XmlElement e, string key)
        {
            decimal n;
            return decimal.TryParse(Scalar(e, key), NumberStyles.Float, CultureInfo.InvariantCulture, out n) && n >= 0 ? (decimal?)n : null;
        }

        private static DateTime? Reset(XmlElement bucket, DateTime received)
        {
            DateTimeOffset at;
            if (DateTimeOffset.TryParse(Scalar(bucket, "reset_time"), CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out at) && at.Year > 1) return at.UtcDateTime;
            long seconds;
            if (!long.TryParse(Scalar(bucket, "reset_in_seconds"), NumberStyles.Integer, CultureInfo.InvariantCulture, out seconds) ||
                seconds < 0 || seconds > (DateTime.MaxValue.Ticks - received.Ticks) / TimeSpan.TicksPerSecond) return null;
            return received.AddTicks(seconds * TimeSpan.TicksPerSecond);
        }

        private static ManualSnapshot Parse(byte[] payload, DateTime received, out string code)
        {
            var root = LocalFiles.Object(payload);
            string product = Scalar(root, "product");
            var quota = root["quota"];
            code = "AG-05";
            if (product != null && !string.Equals(product, "antigravity", StringComparison.OrdinalIgnoreCase)) return null;
            code = "AG-02";
            if (quota == null || quota.GetAttribute("type") == "null") return null;
            if (quota.GetAttribute("type") != "object") { code = "AG-05"; return null; }
            var rows = new List<QuotaRow>();
            foreach (XmlElement bucket in quota.ChildNodes.OfType<XmlElement>())
            {
                if (code == "AG-02") code = "AG-03";
                string id = bucket.HasAttribute("item") ? bucket.GetAttribute("item") : bucket.LocalName;
                if (!IsGemini(id)) continue;
                code = "AG-04";
                if (bucket.GetAttribute("type") != "object") continue;
                bool disabled = string.Equals(Scalar(bucket, "disabled"), "true", StringComparison.OrdinalIgnoreCase);
                decimal? fraction = Number(bucket, "remaining_fraction"), amount = Number(bucket, "remaining_amount");
                bool percent = fraction.HasValue && fraction <= 1;
                if (!disabled && !percent && !amount.HasValue) continue;
                rows.Add(new QuotaRow { Name = WindowName(id) + (disabled ? "（已停用）" : ""),
                    Family = "gemini", Unit = percent || disabled ? "%" : "單位",
                    Amount = disabled ? null : (percent ? fraction * 100 : amount), ResetUtc = Reset(bucket, received) });
            }
            if (rows.Count == 0) return null;
            return new ManualSnapshot { RecordedUtc = received, Rows = rows.OrderBy(r => r.Name, StringComparer.Ordinal).ToList() };
        }

        internal static bool SameRows(ManualSnapshot a, ManualSnapshot b)
        {
            if (a.Rows.Count != b.Rows.Count) return false;
            for (int i = 0; i < a.Rows.Count; i++)
            {
                var x = a.Rows[i]; var y = b.Rows[i];
                if (x.Name != y.Name || x.Unit != y.Unit || x.Amount != y.Amount || x.ResetUtc.HasValue != y.ResetUtc.HasValue) return false;
                // A relative reset can drift slightly between CLI callbacks.
                if (x.ResetUtc.HasValue && Math.Abs((x.ResetUtc.Value - y.ResetUtc.Value).TotalSeconds) > 2) return false;
            }
            return true;
        }

        public static ManualSnapshot Latest(string folder, string id)
        {
            var sample = LocalFiles.Load<ManualSnapshot>(Cache(folder, id));
            if (sample != null && (sample.RecordedUtc.Kind != DateTimeKind.Utc || sample.Rows == null || sample.Rows.Count == 0 ||
                sample.Rows.Any(r => r == null || string.IsNullOrWhiteSpace(r.Name) || r.Family != "gemini" ||
                (r.Unit != "%" && r.Unit != "單位") || r.Amount < 0 || (r.Unit == "%" && r.Amount > 100))))
                throw new InvalidDataException("本機額度記錄不完整。");
            return sample;
        }

        // Read and write only a short-lived nonce. A test never changes either a live report or its timestamp.
        private static string Probe(string folder, string id, byte[] payload)
        {
            // A redirected .NET Framework console pipe can prepend the UTF-8 signature.
            int offset = payload.Length >= 3 && payload[0] == 0xef && payload[1] == 0xbb && payload[2] == 0xbf ? 3 : 0;
            if (payload.Length - offset != ProbePrefix.Length + 32) return null;
            string input = Encoding.ASCII.GetString(payload, offset, payload.Length - offset);
            Guid nonce;
            if (!input.StartsWith(ProbePrefix, StringComparison.Ordinal) ||
                !Guid.TryParseExact(input.Substring(ProbePrefix.Length), "N", out nonce)) return null;
            using (LocalFiles.Lock(folder))
            {
                var conn = Connection(folder);
                if (conn == null || conn.Id != id) return "";
                using (var f = new FileStream(Path.Combine(folder, "check-" + nonce.ToString("N") + ".tmp"),
                    FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 4096, FileOptions.DeleteOnClose))
                {
                    f.WriteByte(42); f.Flush(true); f.Position = 0;
                    return f.ReadByte() == 42 ? nonce.ToString("N") : "";
                }
            }
        }

        internal static Receipt LastIssue(string folder, string id)
        {
            try { return LocalFiles.Load<Receipt>(ReceiptPath(folder, id)); }
            catch (SerializationException) { return null; }
            catch (InvalidDataException) { return null; }
            catch (XmlException) { return null; }
        }

        // This is called by the small console executable. It never starts the dashboard.
        public static string Receive(string folder, string id, Stream input, DateTime received)
        {
            string cache = Cache(folder, id);
            if (!File.Exists(Binding(folder))) return null;
            ManualSnapshot sample = null; string code = "AG-05";
            try
            {
                byte[] bytes = LocalFiles.Read(input);
                var ack = Probe(folder, id, bytes);
                if (ack != null) return ack;
#if MODELWATCH
                // The existing quota connection and separate monitor consent must both be active.
                try{
                    if(Connection(folder).Id==id && ActivityAccess.Read(ActivityJournal.Folder).Accept("ag-status"))
                        ActivityJournal.Append(ActivityJournal.Folder,ActivityJournal.Selection(bytes,new DateTimeOffset(received).ToUnixTimeMilliseconds()));
                }catch(Exception){}
#endif
                sample = Parse(bytes, received, out code);
            }
            catch (XmlException) { code = "AG-05"; }
            catch (InvalidDataException) { code = "AG-05"; }
            using (LocalFiles.Lock(folder))
            {
                var connection = Connection(folder);
                if (connection == null || connection.Id != id) return null;
                ManualSnapshot old = null;
                try { old = Latest(folder, id); }
                catch (SerializationException) { }
                catch (InvalidDataException) { }
                catch (XmlException) { }
                if (old != null && old.RecordedUtc > received) return null;
                var issue = LastIssue(folder, id);
                if (sample == null)
                {
                    if (issue == null || (received >= issue.ReceivedUtc &&
                        (issue.Code != code || received - issue.ReceivedUtc >= TimeSpan.FromMinutes(1))))
                        LocalFiles.Save(ReceiptPath(folder, id), new Receipt { Code = code, ReceivedUtc = received });
                    return null;
                }
                if ((issue == null || issue.ReceivedUtc > received) && old != null &&
                    received - old.RecordedUtc < TimeSpan.FromMinutes(1) && SameRows(old, sample)) return null;
                LocalFiles.Save(cache, sample);
                if (issue != null && issue.ReceivedUtc <= received) File.Delete(ReceiptPath(folder, id));
            }
            return null;
        }
    }
}
