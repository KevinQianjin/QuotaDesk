using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace QuotaDesk
{
    internal sealed class CodexAccountException : Exception
    {
        internal CodexAccountException(string message) : base(message) { }
    }

    // One user-initiated read over the official CLI's stdio app-server protocol.
    internal static class CodexAccountUsage
    {
        [DataContract] private sealed class Reply
        {
            [DataMember(Name = "id")] public object Id { get; set; }
            [DataMember(Name = "result")] public Result Result { get; set; }
            [DataMember(Name = "error")] public RpcError Error { get; set; }
        }
        [DataContract] private sealed class RpcError
        {
            [DataMember(Name = "code")] public int Code { get; set; }
            [DataMember(Name = "message")] public string Message { get; set; }
        }
        [DataContract] private sealed class Result
        {
            [DataMember(Name = "rateLimitsByLimitId")] public Dictionary<string,Limits> ById { get; set; }
            [DataMember(Name = "rateLimits")] public Limits Legacy { get; set; }
        }
        [DataContract] private sealed class Limits
        {
            [DataMember(Name = "limitId")] public string Id { get; set; }
            [DataMember(Name = "primary")] public Window Primary { get; set; }
            [DataMember(Name = "secondary")] public Window Secondary { get; set; }
        }
        [DataContract] private sealed class Window
        {
            [DataMember(Name = "usedPercent")] public decimal? Used { get; set; }
            [DataMember(Name = "windowDurationMins")] public long? Minutes { get; set; }
            [DataMember(Name = "resetsAt")] public long? Reset { get; set; }
        }

        private static bool IsCli(string path)
        {
            return File.Exists(path) && Path.IsPathRooted(path) && string.Equals(Path.GetFileName(path), "codex.exe", StringComparison.OrdinalIgnoreCase);
        }

        internal static string FindCli(string preferred)
        {
            if (IsCli(preferred)) return preferred;
            var dirs = new List<string> { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "bin"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm") };
            dirs.AddRange((Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator));
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in dirs)
            {
                try
                {
                    string dir = entry.Trim().Trim('"');
                    if (dir.Length == 0 || !Path.IsPathRooted(dir) || !seen.Add(dir)) continue;
                    if (!string.Equals(Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar), dir.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase)) continue;
                    string native = InDirectory(dir);
                    if (native != null) return native;
                }
                catch (ArgumentException) { }
                catch (NotSupportedException) { }
                catch (IOException) { }
            }
            return CodexPackage.FindCli();
        }

        internal static string InDirectory(string dir)
        {
            string native = Path.Combine(dir, "codex.exe");
            if (IsCli(native)) return native;
            string scope = Path.Combine(dir, "node_modules", "@openai");
            if (!Directory.Exists(scope)) return null;
            string npm = Path.Combine(scope, "codex");
            foreach (var arch in new[] { "x64", "arm64" })
            {
                string target = arch == "arm64" ? "aarch64-pc-windows-msvc" : "x86_64-pc-windows-msvc";
                string platform = "codex-win32-" + arch;
                foreach (var package in new[] { Path.Combine(npm, "node_modules", "@openai", platform), Path.Combine(scope, platform), npm })
                {
                    string vendor = Path.Combine(package, "vendor", target);
                    foreach (var sub in new[] { "bin", "codex" })
                    {
                        native = Path.Combine(vendor, sub, "codex.exe");
                        if (IsCli(native)) return native;
                    }
                }
            }
            return null;
        }

        internal static Task<ManualSnapshot> Query(string executable, string profile, CancellationToken cancel)
        {
            return Task.Run(() => Run(executable, profile, cancel), cancel);
        }

        internal static StreamWriter ProtocolWriter(Process process)
        {
            // Framework flushes its own encoding preamble when it constructs the stdin pipe.
            // End that line before the first UTF-8 JSON object on UTF-8 Windows consoles.
            var input=process.StandardInput;
            var pipe=new StreamWriter(input.BaseStream,new UTF8Encoding(false),1024,true) { AutoFlush=true,NewLine="\n" };
            if(input.Encoding.GetPreamble().Length>0) pipe.WriteLine();
            return pipe;
        }

        private static ManualSnapshot Run(string executable, string profile, CancellationToken cancel)
        {
            if (!IsCli(executable)) throw new CodexAccountException("請選擇官方 Codex CLI 的 codex.exe。");
            var start = new ProcessStartInfo(executable, "app-server") { UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) };
            if (!string.IsNullOrEmpty(profile)) start.EnvironmentVariables["CODEX_HOME"] = profile;
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            using (var process = new Process { StartInfo = start })
            {
                cancel.ThrowIfCancellationRequested();
                timeout.CancelAfter(TimeSpan.FromSeconds(15));
                process.Start();
                using (timeout.Token.Register(() => Stop(process)))
                {
                    try
                    {
                        process.ErrorDataReceived += (s,e) => { }; // Drain stderr without storing account details.
                        process.BeginErrorReadLine();
                        using (var writer = ProtocolWriter(process))
                            return Exchange(process.StandardOutput, writer);
                    }
                    finally
                    {
                        try { process.StandardInput.Close(); }
                        catch (IOException) { }
                        if (!process.WaitForExit(350)) Stop(process);
                        cancel.ThrowIfCancellationRequested();
                        if (timeout.IsCancellationRequested) throw new CodexAccountException("官方 CLI 查詢逾時。請檢查連線後再試。");
                    }
                }
            }
        }

        private static void Stop(Process process)
        {
            try { if (!process.HasExited) process.Kill(); }
            catch (InvalidOperationException) { }
            catch (Win32Exception) { }
        }

        internal static ManualSnapshot Exchange(TextReader input, TextWriter output)
        {
            var parser = new DataContractJsonSerializer(typeof(Reply), new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });
            output.WriteLine("{\"id\":1,\"method\":\"initialize\",\"params\":{\"clientInfo\":{\"name\":\"quotadesk\",\"title\":\"QuotaDesk\",\"version\":\"" + Program.Build.ToString(3) + "\"},\"capabilities\":{}}}");
            ReadReply(input, parser, "1");
            output.WriteLine("{\"method\":\"initialized\"}");
            DateTime queried = DateTime.UtcNow;
            output.WriteLine("{\"id\":2,\"method\":\"account/rateLimits/read\"}");
            var result = ReadReply(input, parser, "2");
            Limits limits = null;
            bool hasMap = result.ById != null && result.ById.Count > 0;
            if (hasMap) result.ById.TryGetValue("codex", out limits);
            if (limits == null && result.Legacy != null && (!hasMap || result.Legacy.Id == "codex")) limits = result.Legacy;
            var rows = new List<QuotaRow>();
            if (limits != null && (string.IsNullOrEmpty(limits.Id) || limits.Id == "codex"))
            {
                AddWindow(rows, limits.Primary, "主要時段"); AddWindow(rows, limits.Secondary, "次要時段");
            }
            if (rows.Count == 0) throw new CodexAccountException("官方 CLI 尚未回傳此帳戶的 Codex 額度。");
            return new ManualSnapshot { RecordedUtc = queried, Rows = rows };
        }

        private static void AddWindow(List<QuotaRow> rows, Window window, string label)
        {
            if (window != null) CodexUsage.AddWindow(rows, window.Used, window.Minutes, window.Reset, label);
        }

        private static Result ReadReply(TextReader input, DataContractJsonSerializer parser, string id)
        {
            string line;
            while ((line = input.ReadLine()) != null)
            {
                if (line.Length == 0) continue;
                Reply reply;
                using (var bytes = new MemoryStream(Encoding.UTF8.GetBytes(line))) reply = (Reply)parser.ReadObject(bytes);
                if (reply == null || Convert.ToString(reply.Id) != id) continue;
                if (reply.Error != null)
                {
                    string message = (reply.Error.Message ?? "").ToLowerInvariant();
                    if (reply.Error.Code == -32601) throw new CodexAccountException("此 Codex CLI 未支援額度查詢，請更新官方 CLI。");
                    if (message.Contains("401") || message.Contains("login") || message.Contains("log in") || message.Contains("auth") || message.Contains("account required"))
                        throw new CodexAccountException("請先在此設定檔的官方 Codex CLI 以 ChatGPT 帳戶登入，再查詢額度。");
                    if (message.Contains("429")) throw new CodexAccountException("官方暫時限制查詢頻率，請稍後再試。");
                    throw new CodexAccountException("官方 CLI 查詢失敗。請確認連線與 ChatGPT 登入狀態後再試。");
                }
                if (reply.Result != null) return reply.Result;
                break;
            }
            throw new CodexAccountException("未收到官方 CLI 的額度回覆。請確認 Codex CLI 版本與登入狀態。");
        }
    }
}
