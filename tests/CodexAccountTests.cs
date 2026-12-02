using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private const string AccountHello = "{\"id\":1,\"result\":{\"userAgent\":\"fixture\"}}";
        private const string AccountWindows = "{\"primary\":{\"usedPercent\":37.5,\"windowDurationMins\":300,\"resetsAt\":1893456000}," +
            "\"secondary\":{\"usedPercent\":100,\"windowDurationMins\":10080}}";
        private const string AccountResult = "{\"id\":2,\"result\":{\"rateLimits\":{\"limitId\":\"other\"}," +
            "\"rateLimitsByLimitId\":{\"other\":{},\"codex\":" + AccountWindows + "}}}";
        private const string AccountUnauthorized = "{\"id\":2,\"error\":{\"code\":-32600,\"message\":\"codex account authentication required to read rate limits\"}}";

        private static void CodexAccountProtocol(string dir)
        {
            string npm = Path.Combine(dir, "npm");
            string scope = Path.Combine(npm, "node_modules", "@openai");
            string platform = Path.Combine(scope, "codex", "node_modules", "@openai", "codex-win32-x64");
            string bin = Directory.CreateDirectory(Path.Combine(platform, "vendor", "x86_64-pc-windows-msvc", "bin")).FullName;
            string exe = Path.Combine(bin, "codex.exe"); File.WriteAllText(exe, "");
            Check(CodexAccountUsage.InDirectory(npm) == exe, "native CLI resolution supports current Windows npm package layout");
            File.Delete(exe);
            bin = Directory.CreateDirectory(Path.Combine(scope, "codex", "vendor", "aarch64-pc-windows-msvc", "codex")).FullName;
            exe = Path.Combine(bin, "codex.exe"); File.WriteAllText(exe, "");
            Check(CodexAccountUsage.InDirectory(npm) == exe, "legacy ARM64 npm vendor binary also resolves");
            var output = new StringWriter();
            var stamp = DateTime.UtcNow;
            var sample = CodexAccountUsage.Exchange(new StringReader(AccountHello + "\n{\"method\":\"account/updated\",\"params\":{}}\n" + AccountResult), output);
            string[] sent = output.ToString().Split(new[] { '\r','\n' }, StringSplitOptions.RemoveEmptyEntries);
            Check(sent.Length == 3 && sent[0].Contains("\"method\":\"initialize\"") && sent[1] == "{\"method\":\"initialized\"}" &&
                sent[2] == "{\"id\":2,\"method\":\"account/rateLimits/read\"}", "account query uses only the handshake and documented read RPC");
            Check(sample.RecordedUtc >= stamp && sample.Rows[0].Amount == 62.50m && sample.Rows[0].Name == "5 小時" &&
                sample.Rows[0].ResetUtc == new DateTime(2030,1,1,0,0,0,DateTimeKind.Utc) && sample.Rows[1].Amount == 0 &&
                sample.Rows[1].Name == "每週", "Codex bucket takes precedence and shares the local window conversion");
            sample = CodexAccountUsage.Exchange(new StringReader(AccountHello + "\n{\"id\":2,\"result\":{\"rateLimits\":" + AccountWindows + "}}"), TextWriter.Null);
            Check(sample.Rows.Count == 2, "legacy single Codex limit reply still works");
            foreach (var response in new[] { "{\"id\":2,\"result\":{\"rateLimitsByLimitId\":{\"other\":" + AccountWindows + "},\"rateLimits\":" + AccountWindows + "}}",
                "{\"id\":2,\"result\":{\"rateLimitsByLimitId\":{\"codex\":{\"primary\":null}}}}", AccountUnauthorized })
            {
                bool rejected = false;
                try { CodexAccountUsage.Exchange(new StringReader(AccountHello + "\n" + response), TextWriter.Null); }
                catch (CodexAccountException ex) { rejected = response != AccountUnauthorized || ex.Message.Contains("登入"); }
                Check(rejected, "missing, unrelated and unauthorized responses preserve previous allowance");
            }
        }

        // A test-only CLI subprocess exercises the same pipe and executable handling as the installed Windows app.
        private static int ServeCodexFixture()
        {
            string folder = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            string behavior = File.ReadAllText(Path.Combine(folder, "fixture-mode"));
            if (behavior=="work") return ServeThreadFixture(folder);
            string hello=Console.ReadLine()??"";
            if(hello.IndexOf('{')<0)hello=Console.ReadLine()??"";
            if (!hello.Contains("\"method\":\"initialize\"")) return 2;
            Console.WriteLine(AccountHello);
            if (Console.ReadLine() != "{\"method\":\"initialized\"}" || Console.ReadLine() != "{\"id\":2,\"method\":\"account/rateLimits/read\"}") return 3;
            if (behavior == "delay")
            {
                string marker = Path.Combine(folder, "started");
                using (var self = System.Diagnostics.Process.GetCurrentProcess()) File.WriteAllText(marker + ".tmp", self.Id.ToString());
                File.Move(marker + ".tmp", marker);
                Thread.Sleep(20000);
            }
            Console.WriteLine(behavior == "auth" ? AccountUnauthorized : AccountResult);
            return 0;
        }

        private static void CodexAccountDesktop(string dir)
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return;
            string fixture = Directory.CreateDirectory(Path.Combine(dir, "official protocol fixture")).FullName;
            string cli = Path.Combine(fixture, "codex.exe"), mode = Path.Combine(fixture, "fixture-mode");
            File.Copy(Assembly.GetExecutingAssembly().Location, cli); File.WriteAllText(mode, "ok");
            var store = new RecordStore(Path.Combine(fixture, "state.json"));
            store.Save(new Records { CodexCliPath = cli });
            DateTime stamp;
            using (var icon = LoadIcon())
            using (var form = TestDashboard(store, new MemoryVault(), new BalanceApi(new TestTransport()), icon))
            {
                form.Show(); Application.DoEvents();
                var card = Descendants(form).OfType<ServiceCard>().Single(c => c.Name == Services.Codex);
                var item = Btn(card, "⋯").ContextMenuStrip.Items.OfType<ToolStripMenuItem>().Single(i => i.Text == "立即查詢帳戶額度");
                Check(store.Load().CodexSample == null, "opening the UI does not start a cloud account query");
                item.PerformClick();
                Until(() => HasText(card, "62.50%") && HasText(card, "Codex 官方 CLI 查詢") && item.Enabled, "real CLI pipe updates card even without local sync");
                var saved = store.Load(); stamp = saved.CodexSample.RecordedUtc;
                Check(saved.CodexAccountReport && saved.CodexFolder == null, "account-only source survives serialization");
                File.WriteAllText(mode, "auth"); item.PerformClick();
                Until(() => item.Enabled && HasText(card, "登入"), "authentication failure has actionable feedback");
                Check(store.Load().CodexSample.RecordedUtc == stamp && HasText(card, "62.50%"), "failed query keeps the previous account value and timestamp");
                File.WriteAllText(mode, "delay"); item.PerformClick();
                string started = Path.Combine(fixture, "started"); int pid = 0;
                Until(() => File.Exists(started) && int.TryParse(File.ReadAllText(started), out pid), "pending official request reached subprocess");
                form.Dispose();
                Until(() => {
                    try { using (var child = System.Diagnostics.Process.GetProcessById(pid)) return child.HasExited; }
                    catch (ArgumentException) { return true; }
                }, "closing the app cancels its pending CLI subprocess");
            }
            using (var icon = LoadIcon())
            using (var reopened = TestDashboard(store, new MemoryVault(), new BalanceApi(new TestTransport()), icon))
            {
                reopened.Show(); Application.DoEvents();
                Check(HasText(reopened,"62.50%") && store.Load().CodexSample.RecordedUtc == stamp, "reopening keeps account-only data without an implicit query");
            }
        }
    }
}
