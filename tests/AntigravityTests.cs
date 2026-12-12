using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private const string StatusExample = "{\"product\":\"antigravity\",\"email\":\"private-address\",\"conversation_title\":\"private-title\"," +
            "\"transcript_path\":\"private-path\",\"context_window\":{\"remaining_percentage\":13},\"quota\":{" +
            "\"gemini-weekly\":{\"remaining_fraction\":0.9378,\"reset_time\":\"2026-07-06T07:50:32Z\",\"reset_in_seconds\":560580}," +
            "\"gemini-5h\":{\"remaining_fraction\":0,\"reset_in_seconds\":150}," +
            "\"claude-weekly\":{\"remaining_fraction\":0.77},\"non-gemini\":{\"remaining_fraction\":0.91}}}";
        private const string OldStatus = "{\"theme\":\"dark\",\"elsewhere\":{\"with / 中文\":[true,null,2.5]}," +
            "\"statusLine\":{\"type\":\"command\",\"command\":\"my old display\",\"padding\":3,\"enabled\":false}}";

        private static AntigravitySetup SetupAt(string location)
        {
            return new AntigravitySetup(Path.Combine(location, "QuotaDesk"),
                Path.Combine(location, "cli profile", ".gemini", "antigravity-cli", "settings.json"));
        }

        private static void Feed(AntigravitySetup setup, string id, string json, DateTime when)
        {
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                AntigravityFeed.Receive(setup.Folder, id, stream, when);
        }

        // On Windows, run the exact cmd /c command written to the real CLI setting; on Mono,
        // feed the same installed console executable through redirected standard input.
        private static void InvokeHelper(AntigravitySetup setup, string id, string json, string expectedOutput = "")
        {
            var info = new ProcessStartInfo { UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardError = true, RedirectStandardOutput = true };
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                info.FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe");
                // Windows argv quoting wraps the entire /c argument if it contains spaces.
                info.Arguments = "/D /C \"" + setup.Command(id) + "\"";
                info.WorkingDirectory = Environment.SystemDirectory;
            }
            else
            {
                info.FileName = Process.GetCurrentProcess().MainModule.FileName;
                info.Arguments = "\"" + Path.Combine(setup.Folder, AntigravitySetup.HelperName) + "\" " + id;
            }
            using (var proc = Process.Start(info))
            {
                var input = Encoding.UTF8.GetBytes(json);
                proc.StandardInput.BaseStream.Write(input, 0, input.Length); proc.StandardInput.Close();
                if (!proc.WaitForExit(5000)) { proc.Kill(); throw new Exception("status line exceeded the CLI time limit"); }
                Check(proc.ExitCode == 0 && proc.StandardOutput.ReadToEnd() == expectedOutput && proc.StandardError.ReadToEnd() == "",
                    "packaged receiver gives the expected response on redirected handles");
            }
        }

        private static void ChangeStatus(AntigravitySetup setup, string command, bool enabled)
        {
            var root = LocalFiles.Object(LocalFiles.Read(setup.SettingsPath));
            root["statusLine"]["command"].InnerText = command;
            root["statusLine"]["enabled"].InnerText = enabled ? "true" : "false";
            root["statusLine"]["stack_with_default"].InnerText = "false";
            LocalFiles.Write(setup.SettingsPath, file => {
                using (var json = JsonReaderWriterFactory.CreateJsonWriter(file, Encoding.UTF8, false)) root.WriteTo(json);
            });
        }

        private static void AntigravityUpgrade(string dir)
        {
            var setup = SetupAt(Path.Combine(dir, "升級 (2) & space"));
            setup.UpgradeLegacy();
            Check(!Directory.Exists(setup.Folder), "starting a new version without a connection is read only");
            Directory.CreateDirectory(Path.GetDirectoryName(setup.SettingsPath));
            File.WriteAllText(setup.SettingsPath, OldStatus);
            setup.Enable();
            var before = setup.Current(); string oldCommand = AntigravitySetup.LegacyCommand(before.Id);
            var odd = SetupAt(Path.Combine(dir, "%PATH% !username! ^ & O'Brien"));
            string escaped = odd.Command(before.Id);
            Check(!escaped.Contains("\"") && !escaped.Contains("%PATH%") && !escaped.Contains("!username!") &&
                escaped.Contains(Convert.ToBase64String(Encoding.Unicode.GetBytes(Path.Combine(odd.Folder, AntigravitySetup.HelperName)))),
                "redirected and expansion-sensitive profile paths are passed as literal data");
            ChangeStatus(setup, oldCommand, false);
            byte[] off = LocalFiles.Read(setup.SettingsPath); setup.UpgradeLegacy();
            Check(off.SequenceEqual(LocalFiles.Read(setup.SettingsPath)), "legacy command explicitly switched off is left untouched");
            ChangeStatus(setup, "custom status", true);
            byte[] custom = LocalFiles.Read(setup.SettingsPath); setup.UpgradeLegacy();
            Check(custom.SequenceEqual(LocalFiles.Read(setup.SettingsPath)) && !setup.RepairReceiver(before.Id),
                "startup migration and helper repair respect a changed custom command");
            ChangeStatus(setup, oldCommand, true);
            Feed(setup, before.Id, StatusExample, DateTime.UtcNow.AddMinutes(-3));
            string cache = AntigravityFeed.Cache(setup.Folder, before.Id);
            var previous = LocalFiles.Read(cache);
            File.WriteAllText(Path.Combine(setup.Folder, AntigravitySetup.HelperName), "old receiver");
            setup.UpgradeLegacy();
            var migrated = LocalFiles.Object(LocalFiles.Read(setup.SettingsPath));
            Check(setup.IsActive(setup.Current()) && setup.Current().Id == before.Id && setup.Current().PreviousStatus == before.PreviousStatus &&
                migrated["statusLine"]["stack_with_default"].InnerText == "false" && migrated["elsewhere"] != null &&
                previous.SequenceEqual(LocalFiles.Read(cache)), "migration updates just the enabled legacy callback and retains its original binding, options and balance");
            var migratedBytes = LocalFiles.Read(setup.SettingsPath); setup.UpgradeLegacy();
            Check(migratedBytes.SequenceEqual(LocalFiles.Read(setup.SettingsPath)), "migration is idempotent");
            string installedHelper = Path.Combine(setup.Folder, AntigravitySetup.HelperName);
            var workingHelper = LocalFiles.Read(installedHelper);
            File.WriteAllText(installedHelper, "earlier installed version");
            setup.UpgradeLegacy();
            Check(workingHelper.SequenceEqual(LocalFiles.Read(installedHelper)) && migratedBytes.SequenceEqual(LocalFiles.Read(setup.SettingsPath)),
                "an existing opted-in receiver upgrades without rewriting CLI preferences");
            string nonce = Guid.NewGuid().ToString("N");
            InvokeHelper(setup, before.Id, AntigravityFeed.ProbePrefix + nonce, nonce);
            var signedInput = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(AntigravityFeed.ProbePrefix + nonce)).ToArray();
            using (var input = new MemoryStream(signedInput))
                Check(AntigravityFeed.Receive(setup.Folder, before.Id, input, DateTime.UtcNow) == nonce,
                    "Windows UTF-8 console signature is accepted during receiver diagnosis");
            Check(previous.SequenceEqual(LocalFiles.Read(cache)) && !Directory.GetFiles(setup.Folder, "check-*.tmp").Any(), "migrated helper round-trips a probe without changing last real balance");
            setup.Disable();
            Check(LocalFiles.Object(LocalFiles.Read(setup.SettingsPath))["statusLine"]["command"].InnerText == "my old display", "opt-out after migration restores the original custom command");
        }

        private static void AntigravityEvents(string dir)
        {
            AntigravityUpgrade(dir);
            var setup = SetupAt(Path.Combine(dir, "本機 CLI & space"));
            var t = new DateTime(2026, 7, 1, 9, 0, 0, DateTimeKind.Utc);
            Check(setup.Current() == null && !Directory.Exists(setup.Folder), "upgrade is opt-in");
            Directory.CreateDirectory(Path.GetDirectoryName(setup.SettingsPath));
            File.WriteAllText(setup.SettingsPath, OldStatus, new UTF8Encoding(true));
            var initial = LocalFiles.Object(LocalFiles.Read(setup.SettingsPath));
            setup.Enable();
            var bind = setup.Current(); string id = bind.Id;
            var installed = LocalFiles.Object(LocalFiles.Read(setup.SettingsPath));
            Check(setup.IsActive(bind) && installed["statusLine"]["command"].InnerText == setup.Command(id) &&
                installed["statusLine"]["stack_with_default"].InnerText == "true", "documented status line installed");
            Check(installed["elsewhere"].OuterXml == initial["elsewhere"].OuterXml && installed["theme"].InnerText == "dark",
                "other CLI settings survive, including nested values");
            setup.Enable(); Check(setup.Current().Id == id, "repeated enable preserves the same binding and backup");
            string cache = AntigravityFeed.Cache(setup.Folder, id);
            string receipt = AntigravityFeed.ReceiptPath(setup.Folder, id), nonce = Guid.NewGuid().ToString("N");
            InvokeHelper(setup, id, AntigravityFeed.ProbePrefix + nonce, nonce);
            if (Environment.OSVersion.Platform == PlatformID.Win32NT) Check(setup.CheckReceiver(), "built-in receiver self-test on Windows");
            Check(!File.Exists(receipt) && !File.Exists(cache), "a successful self-test does not claim a real event or quota");
            Feed(setup, id, "{\"context_window\":{\"remaining_percentage\":50},\"email\":\"private-address\"}", t.AddSeconds(-5));
            var issue = AntigravityFeed.LastIssue(setup.Folder, id);
            Check(issue.Code == "AG-02" && issue.ReceivedUtc == t.AddSeconds(-5) && !File.Exists(cache) &&
                !File.ReadAllText(receipt).Contains("private-") && LocalFiles.Object(LocalFiles.Read(receipt)).ChildNodes.Count == 2,
                "missing quota reports save only a reason and a time");
            Feed(setup, id, "{\"quota\":{\"other-model\":{}}}", t.AddSeconds(-4));
            Check(AntigravityFeed.LastIssue(setup.Folder, id).Code == "AG-03", "other quota family is diagnosed");
            Feed(setup, id, "{\"quota\":{\"gemini-weekly\":{\"remaining_fraction\":1.4}}}", t.AddSeconds(-3));
            Check(AntigravityFeed.LastIssue(setup.Folder, id).Code == "AG-04", "unreadable Gemini amount is diagnosed");
            Feed(setup, id, "{bad-json", t.AddSeconds(-2));
            Check(AntigravityFeed.LastIssue(setup.Folder, id).Code == "AG-05", "unreadable status is diagnosed");
            Feed(setup, id, StatusExample, t);
            Check(!File.Exists(receipt), "genuine Gemini report clears an earlier diagnostic");
            var sample = AntigravityFeed.Latest(setup.Folder, id);
            Check(sample.Rows.Count == 2 && sample.Rows.All(r => r.Family == "gemini") && sample.RecordedUtc == t, "only Gemini quota buckets are persisted");
            var week = sample.Rows.Single(r => r.Name == "每週"); var shortWindow = sample.Rows.Single(r => r.Name == "5 小時");
            Check(week.Amount == 93.78m && week.ResetUtc == new DateTime(2026, 7, 6, 7, 50, 32, DateTimeKind.Utc) &&
                shortWindow.Amount == 0 && shortWindow.ResetUtc == t.AddSeconds(150), "documented fraction, genuine zero, absolute and relative reset");
            Check(!File.ReadAllText(cache).Contains("private-") && !File.ReadAllText(cache).Contains("context_window"), "no account, workspace, transcript or context data persisted");
            string noData = "{\"product\":\"antigravity\",\"context_window\":{\"remaining_percentage\":90},\"quota\":{\"claude\":{\"remaining_fraction\":0.4}}}";
            Feed(setup, id, noData, t.AddMinutes(1));
            Feed(setup, id, StatusExample.Replace("\"antigravity\"", "\"another-product\""), t.AddMinutes(1));
            Feed(setup, id, "{\"quota\":{\"gemini-5h\":{\"remaining_fraction\":1.2}}}", t.AddMinutes(1));
            Check(AntigravityFeed.Latest(setup.Folder, id).RecordedUtc == t, "unrelated and unsupported events do not erase or redate cache");
            Feed(setup, id, StatusExample, t.AddMilliseconds(300));
            Check(AntigravityFeed.Latest(setup.Folder, id).RecordedUtc == t, "bursts with identical state coalesce");
            string amounts = "{\"quota\":{\"gemini-pro\":{\"remaining_amount\":12.75},\"gemini-disabled\":{\"disabled\":true,\"remaining_fraction\":1}," +
                "\"gemini-flash\":{\"remaining_fraction\":1,\"reset_in_seconds\":-5}}}";
            Feed(setup, id, amounts, t.AddSeconds(2));
            sample = AntigravityFeed.Latest(setup.Folder, id);
            Check(sample.Rows.Single(r => r.Name == "gemini-pro").Amount == 12.75m && sample.Rows.Single(r => r.Name == "gemini-pro").Unit == "單位" &&
                sample.Rows.Single(r => r.Name.Contains("已停用")).Amount == null && sample.Rows.Single(r => r.Name == "gemini-flash").ResetUtc == null,
                "absolute allowance, disabled groups and unknown reset remain distinct");
            Task.WaitAll(Task.Run(() => Feed(setup, id, amounts, t.AddSeconds(12))),
                Task.Run(() => Feed(setup, id, StatusExample, t.AddSeconds(16))));
            Feed(setup, id, amounts, t.AddSeconds(3));
            Check(AntigravityFeed.Latest(setup.Folder, id).RecordedUtc == t.AddSeconds(16), "out-of-order callbacks cannot rewind the record");
            InvokeHelper(setup, id, "{bad input");
            Check(AntigravityFeed.Latest(setup.Folder, id).RecordedUtc == t.AddSeconds(16), "partial input leaves old report intact");
            InvokeHelper(setup, id, StatusExample.Replace("0.9378", "0.0582"));
            Check(AntigravityFeed.Latest(setup.Folder, id).Rows.Any(r => r.Amount == 5.82m), "installed binary accepts official stdin");
            string current = File.ReadAllText(setup.SettingsPath);
            File.WriteAllText(setup.SettingsPath, current.Insert(current.LastIndexOf('}'), ",\"newSetting\":7"));
            setup.Disable();
            var restored = LocalFiles.Object(LocalFiles.Read(setup.SettingsPath));
            Check(restored["statusLine"].OuterXml == initial["statusLine"].OuterXml && restored["newSetting"].InnerText == "7" &&
                restored["elsewhere"].OuterXml == initial["elsewhere"].OuterXml && !File.Exists(cache), "disable restores only the previous command and drops the snapshot");
            setup.Enable(); string nextId = setup.Current().Id;
            Feed(setup, id, StatusExample, DateTime.UtcNow);
            Feed(setup, id, "{}", DateTime.UtcNow);
            Check(id != nextId && !File.Exists(cache) && !File.Exists(receipt) && AntigravityFeed.Latest(setup.Folder, nextId) == null, "late reports from previous connections are ignored");
            const string unrelated = "{\"statusLine\":{\"type\":\"command\",\"command\":\"my replacement\"},\"newSetting\":8}";
            File.WriteAllText(setup.SettingsPath, unrelated);
            Check(!setup.IsActive(setup.Current()), "externally replaced command is detected");
            setup.Disable();
            Check(File.ReadAllText(setup.SettingsPath) == unrelated, "external status-line change is never undone");
            File.WriteAllText(setup.SettingsPath, "{invalid"); bool rejected = false;
            try { setup.Enable(); } catch (Exception) { rejected = true; }
            Check(rejected && File.ReadAllText(setup.SettingsPath) == "{invalid" && setup.Current() == null, "invalid CLI JSON is left alone");
            File.Delete(setup.SettingsPath); setup.Enable(); setup.Disable();
            Check(LocalFiles.Object(LocalFiles.Read(setup.SettingsPath))["statusLine"] == null, "fresh default restored when there was no user setting");
        }

        private static void AntigravityDesktop(string dir)
        {
            var setup = SetupAt(Path.Combine(dir, "ag-ui"));
            var path = Path.Combine(dir, "ag-ui-records.json"); var store = new RecordStore(path);
            var t = DateTime.UtcNow.AddHours(-2); var state = new Records();
            state.Manual[Services.Antigravity] = new ManualSnapshot { RecordedUtc = t, Rows = new List<QuotaRow> {
                QuotaRow.FromInput("Gemini 舊記錄", "16", "%", null), QuotaRow.FromInput("Claude", "27", "%", null) } };
            state.Manual[Services.Gemini] = new ManualSnapshot { RecordedUtc = t, Rows = new List<QuotaRow> { QuotaRow.FromInput("每週", "38", "%", null) } };
            store.Save(state); string manual = File.ReadAllText(path);
            var handler = new TestTransport();
            using (var icon = LoadIcon())
            using (var form = TestDashboard(store, new MemoryVault(), new BalanceApi(handler), icon, setup))
            {
                form.Show(); Application.DoEvents();
                var ag = form.Controls.Find("Antigravity", true).Single();
                InDialog<AntigravityForm>(() => CardCommand(ag,"CLI 同步").PerformClick(), d => Btn(d, "啟用同步").PerformClick());
                Until(()=>HasText(ag, "16.00%") && HasText(ag, "AG-01") && setup.IsActive(setup.Current()), "first-run UI keeps manual record until first report");
                InvokeHelper(setup, setup.Current().Id, "{\"quota\":{\"claude-weekly\":{}}}");
                Btn(form, "重新整理").PerformClick(); Application.DoEvents();
                Until(()=>HasText(ag, "AG-03") && HasText(ag, "16.00%"), "a callback without Gemini has a reason and keeps the manual reading");
                InDialog<AntigravityForm>(() => CardCommand(ag,"同步設定").PerformClick(), d =>
                {
                    Check(HasText(d, "AG-03") && Btn(d, "測試接收器") != null && Btn(d, "開啟 CLI") != null,
                        "active settings expose the last real receipt separately from the self-test and launch actions");
                    if (Environment.OSVersion.Platform == PlatformID.Win32NT)
                    {
                        Btn(d, "測試接收器").PerformClick();
                        Until(() => HasText(d, "本機接收測試通過") && HasText(d, "AG-03"), "dialog self-test round-trips without replacing the real receipt");
                    }
                    Btn(d, "關閉").PerformClick();
                });
                form.Close();
                var timer = (System.Windows.Forms.Timer)typeof(Dashboard).GetField("antigravityTimer", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(form);
                Check(timer.Enabled && timer.Interval == 3000 && !form.Visible, "Antigravity continues watching while hidden");
                InvokeHelper(setup, setup.Current().Id, StatusExample);
                Until(() => HasText(ag, "93.78%") && HasText(ag, "Antigravity CLI 回報"), "regular timer picks up real helper output while hidden");
                Check(HasText(ag, "0.00%") && HasText(form.Controls.Find("Gemini", true).Single(), "38.00%") &&
                    HasText(form.Controls.Find("AntigravityOther", true).Single(), "27.00%"), "automatic buckets do not cross into other cards");
                form.Reveal();
                var original = AntigravityFeed.Latest(setup.Folder, setup.Current().Id);
                Btn(form, "重新整理").PerformClick(); Application.DoEvents();
                Check(original.RecordedUtc == AntigravityFeed.Latest(setup.Folder, setup.Current().Id).RecordedUtc && File.ReadAllText(path) == manual,
                    "refresh without CLI activity neither redates quotas nor changes manual records");
            }
            string settings = File.ReadAllText(setup.SettingsPath);
            File.WriteAllText(setup.SettingsPath, "{unfinished");
            using (var icon = LoadIcon())
            using (var form = TestDashboard(store, new MemoryVault(), new BalanceApi(handler), icon, setup))
            {
                form.Show(); Application.DoEvents();
                var ag = form.Controls.Find("Antigravity", true).Single();
                Until(()=>HasText(ag, "93.78%") && handler.Calls == 0, "restart restores the last report without network and without CLI running");
                Check(HasText(ag, "無法讀取 Antigravity 同步設定"), "cache and config failure can both be seen on restart");
                InDialog<AntigravityForm>(() => CardCommand(ag,"同步設定").PerformClick(), d =>
                {
                    Check(HasText(d, "無法讀取同步設定"), "invalid CLI settings are visible when opening the dialog");
                    Btn(d, "關閉").PerformClick();
                });
                File.WriteAllText(setup.SettingsPath, settings);
                Btn(form, "重新整理").PerformClick(); Application.DoEvents();
                Until(()=>HasText(ag, "93.78%") && !HasText(ag, "無法讀取"), "refresh recovers when the configuration is repaired");
                InDialog<AntigravityForm>(() => CardCommand(ag,"同步設定").PerformClick(), d => Btn(d, "停用同步").PerformClick());
                Until(()=>HasText(ag, "16.00%") && !HasText(ag, "93.78%") && setup.Current() == null, "disabling in the UI restores the original manual record");
            }
        }
    }
}
