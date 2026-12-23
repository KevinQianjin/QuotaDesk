using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private const string Good = "{\"is_available\":true,\"balance_infos\":[" +
            "{\"currency\":\"USD\",\"total_balance\":\"0.0031\",\"granted_balance\":\"0\",\"topped_up_balance\":\"0.0031\"}," +
            "{\"currency\":\"CNY\",\"total_balance\":\"11.50\",\"granted_balance\":\"1.50\",\"topped_up_balance\":\"10.00\"}]}";
        private static int checks;

        private static void Check(bool ok, string label)
        {
            if (!ok) throw new Exception(label);
            checks++;
        }

        private sealed class TestTransport : HttpMessageHandler
        {
            public int Calls;
            public string LastKey;
            public string ExpectedUrl = "https://api.deepseek.com/user/balance";
            public Func<HttpResponseMessage> Reply = () => Response(200, Good);
            public TaskCompletionSource<HttpResponseMessage> Pending;
            public static HttpResponseMessage Response(int code, string json)
            {
                return new HttpResponseMessage((HttpStatusCode)code) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
            }
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
            {
                Check(request.Method == HttpMethod.Get && request.RequestUri.AbsoluteUri == ExpectedUrl,
                    "only the official read endpoint is queried");
                Check(request.Headers.Authorization.Scheme == "Bearer", "Bearer authentication");
                Calls++; LastKey = request.Headers.Authorization.Parameter;
                return Pending != null ? Pending.Task : Task.FromResult(Reply());
            }
        }

        private sealed class MemoryVault : ICredentialVault
        {
            public Connection Secret;
            public bool FailWrite, FailRead;
            public Connection Read() { if (FailRead) throw new IOException(); return Secret; }
            public void Write(Connection secret) { if (FailWrite) throw new IOException(); Secret = secret; }
            public void Remove() { Secret = null; }
        }

        [STAThread]
        public static int Main(string[] args)
        {
            Loc.English=args.Contains("--english");
            if (args.Length == 2 && args[0] == "--measure-relay") return MeasureRelay(args[1]);
            if (args.Length == 1 && args[0] == "--verify-relay-fixture") return VerifyRelayFixture();
            if(args.Length==1 && args[0]=="models")return ServeAgyModels();
            if(args.Contains("--input-format") && args.Contains("stream-json"))return ServeCardAgy(args);
            if (args.Length == 1 && args[0] == "app-server") return ServeCodexFixture();
            string temp = Path.Combine(Path.GetTempPath(), "quota-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            try
            {
                bool desktop=Loc.English || args.Contains("--glass") || args.Contains("--memory-recovery") || args.Contains("--resize") || args.Contains("--layout") || args.Contains("--simple") || args.Contains("--memory") || args.Contains("--alpine") || args.Contains("--workbench-perf") || args.Contains("--workbench") || args.Contains("--recovery") || args.Contains("--studio-frames") || args.Contains("--studio-stills") || args.Contains("--crew") || args.Contains("--ui") || args.Contains("--preview") || args.Contains("--work-protocol") ||
                    (args.Length==2 && (args[0]=="--task-cards" || args[0]=="--workflow-preview" || args[0]=="--handoff-preview"));
                if(desktop)
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                }
#if LIQUID
                if(args.Length==1 && args[0]=="--desktop"){DesktopContract(temp);Console.WriteLine("PASS "+checks+" application lifecycle checks");return 0;}
                if(args.Length>=1 && args[0]=="--glass"){RunDesktop(()=>GlassContract(temp));Console.WriteLine("PASS "+checks+" Glass bridge checks");return 0;}
#endif
                if(args.Length>=1 && args[0]=="--memory-recovery"){
                    MemoryRecovery(temp);RunDesktop(()=>MemoryRecoveryScreen(temp,args.Length>1 && !args[1].StartsWith("--")?args[1]:null));
                    Console.WriteLine("PASS "+checks+" database recovery checks");return 0;
                }
                if(args.Length>=1 && args[0]=="--resize"){RunDesktop(()=>ResizeStress(temp));Console.WriteLine("PASS "+checks+" resize checks");return 0;}
                if(args.Length>=1 && args[0]=="--layout"){RunDesktop(()=>OverviewSizes(temp));Console.WriteLine("PASS "+checks+" layout checks");return 0;}
                if(args.Length>=1 && args[0]=="--english"){RunDesktop(()=>EnglishDesktop(temp,args.Length>1?args[1]:null));Console.WriteLine("PASS "+checks+" English desktop checks");return 0;}
                if(args.Length>=1 && args[0]=="--simple"){RunDesktop(()=>SimpleDeskDesktop(temp,args.Length>1?args[1]:null));Console.WriteLine("PASS "+checks+" simplified workbench checks");return 0;}
                if(args.Length>=1 && args[0]=="--memory"){MemoryRules(temp);RunDesktop(()=>MemoryDesktop(temp,args.Length>1?args[1]:null));Console.WriteLine("PASS "+checks+" memory checks");return 0;}
                if(args.Length==1 && args[0]=="--automation"){AutomationRules(temp);Console.WriteLine("PASS "+checks+" workflow checks");return 0;}
                if(args.Length>=2 && args[0]=="--alpine"){RunDesktop(()=>Alpine(temp,args[1],args.Contains("frames")));Console.WriteLine("PASS "+checks+" scene previews");return 0;}
                if(args.Length==1 && args[0]=="--workbench-perf"){RunDesktop(()=>WorkbenchPerformance(temp));return 0;}
                if(args.Length>=1 && args[0]=="--workbench"){RunDesktop(()=>WorkbenchRoutes(temp,args.Length>1?args[1]:null));Console.WriteLine("PASS "+checks+" integrated workbench checks");return 0;}
                if(args.Length>=1 && args[0]=="--recovery"){TurnRecovery(temp);RunDesktop(()=>RecoveryScreen(temp,args.Length>1?args[1]:null));Console.WriteLine("PASS "+checks+" recovery checks");return 0;}
                if(args.Length==2 && (args[0]=="--studio-frames" || args[0]=="--studio-stills")){StudioRoutes();RunDesktop(()=>StudioViews(temp,args[1],args[0]=="--studio-stills"));Console.WriteLine("PASS "+checks+" studio checks");return 0;}
                if(args.Length>=1 && args[0]=="--crew"){CrewRules(temp);RunDesktop(()=>CrewDesktop(temp,args.Length==2?args[1]:null));Console.WriteLine("PASS "+checks+" collaboration checks");return 0;}
                if(args.Length>=1 && args[0]=="--task-cards")
                {
                    CardsScenario(temp);if(args.Length==2)RunDesktop(()=>TaskCardDesktop(temp,args[1]));
                    Console.WriteLine("PASS "+checks+" task card checks");return 0;
                }
                if(args.Length==2 && args[0]=="--workflow-preview")
                {
                    WorkflowFailures(temp);RunDesktop(()=>WorkflowUi(temp,args[1]));Console.WriteLine("PASS "+checks+" workflow checks");return 0;
                }
                if(args.Length==2 && args[0]=="--handoff-preview")
                {
                    RunDesktop(()=>{SimpleHandoff(temp,args[1]);WorkspaceDataUi(temp,args[1]);HandoffLedgerUi(temp,args[1]);});Console.WriteLine("PASS "+checks+" handoff checks");return 0;
                }
                if(args.Length==2 && args[0]=="--official-history")
                {
                    using(var rpc=new RelayCodex(args[1],temp,CancellationToken.None,line=>Console.Error.WriteLine(RelayJson.Short(line,800))))
                    {
                        Check(rpc.Find(temp).Count==0,"official CLI lists empty isolated project");
                        Check(rpc.Browse(null,"example").Threads.Count==0,"official CLI accepts scoped conversation picker request");
                    }
                    OfficialLongCard(args[1],temp);
                    Console.WriteLine("Verified official Codex CLI listing, model discovery and metadata-only resume of a long conversation.");return 0;
                }
                if(args.Contains("--work-protocol"))
                {
                    RunDesktop(()=>{RelayDesktopChecks(temp);SimpleHandoff(temp,null);});Console.WriteLine("PASS "+checks+" work protocol checks");return 0;
                }
                Core(temp); MoonshotBalances(); CodexEvents(temp); CodexAccountProtocol(temp); AntigravityEvents(temp); PresentationRules(); TheatreRules(temp); QuotaToolsRules(temp);
                TypefaceRules(temp); RelayRules(temp); HandoffTextRules(temp); HandoffFailureRules(temp);WorkspaceDataRules(temp);WorkflowFailures(temp);CardsScenario(temp);MemoryRules(temp);
                if (args.Contains("--ui") || args.Contains("--preview"))
                {
                    RunDesktop(()=>{
                        if (args.Contains("--preview")) Preview(temp, args);
                        else
                        {
                            Console.WriteLine("UI Launching"); Launching();
                            Console.WriteLine("UI SimpleDeskDesktop"); SimpleDeskDesktop(temp,null);
                            Console.WriteLine("UI MemoryDesktop"); MemoryDesktop(temp,null);
                            Console.WriteLine("UI Desktop"); Desktop(temp);
                            Console.WriteLine("UI CodexDesktop"); CodexDesktop(temp);
                            Console.WriteLine("UI CodexAccountDesktop"); CodexAccountDesktop(temp);
                            Console.WriteLine("UI AntigravityDesktop"); AntigravityDesktop(temp);
                            Console.WriteLine("UI DisplayAndMoonshot"); DisplayAndMoonshot(temp);
                            Console.WriteLine("UI PresentationDesktop"); PresentationDesktop(temp);
                            Console.WriteLine("UI TheatreDesktop"); TheatreDesktop(temp);
                            Console.WriteLine("UI QuotaToolsDesktop"); QuotaToolsDesktop(temp);
                            Console.WriteLine("UI PlacementDesktop"); PlacementDesktop(temp);
                            Console.WriteLine("UI OverviewSizes"); OverviewSizes(temp);
                            Console.WriteLine("UI TypefaceDesktop"); TypefaceDesktop(temp);
                            Console.WriteLine("UI FittedSettings"); FittedSettings();
                            Console.WriteLine("UI FloatingPortraits"); FloatingPortraits(temp);
                            Console.WriteLine("UI RelayDesktopChecks"); RelayDesktopChecks(temp);
                            Console.WriteLine("UI SimpleHandoff"); SimpleHandoff(temp,null);
                            Console.WriteLine("UI WorkspaceDataUi"); WorkspaceDataUi(temp,null);
                            Console.WriteLine("UI WorkflowUi"); WorkflowUi(temp,null);
                            Console.WriteLine("UI TaskCardDesktop"); TaskCardDesktop(temp,null);
                            Console.WriteLine("UI HandoffLedgerUi"); HandoffLedgerUi(temp,null);
                        }
                    });
                }
                Console.WriteLine("PASS " + checks + " checks"); return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
            finally
            {
                try { if(args.Contains("--official-history"))RelayFiles.RemoveDirectory(temp);else Directory.Delete(temp,true); }
                catch(IOException) { if(!args.Contains("--official-history")) throw; }
            }
        }

        // Use the shipped UI thread model for both standalone captures and the full suite.
        private static void RunDesktop(Action run)
        {
            Exception failure = null;
            using (var loop = new ApplicationContext())
            using (var start = new System.Windows.Forms.Timer { Interval = 1 })
            {
                start.Tick += (s, e) =>
                {
                    start.Stop();
                    try { run(); }
                    catch (Exception ex) { failure = ex; }
                    finally { loop.ExitThread(); }
                };
                start.Start(); Application.Run(loop);
            }
            if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private static void Core(string dir)
        {
            string path = Path.Combine(dir, "records.json");
            var store = new RecordStore(path);
            var data = store.Load();
            Check(data.Manual.Count == 0 && data.DeepSeek == null, "fresh data has no synthetic balances");
            Check(QuotaRow.FromInput("unused", "", "%", null) == null, "empty rows ignored");
            foreach (string n in new[] { "-1", "101", "Infinity", "1,2", "abc" })
            {
                bool rejected = false;
                try { QuotaRow.FromInput("week", n, "%", null); } catch (ArgumentException) { rejected = true; }
                Check(rejected, "invalid percentage " + n);
            }
            DateTime instant = new DateTime(2026, 11, 30, 19, 30, 0, DateTimeKind.Utc);
            Check(LocalTime.ToUtc(instant.ToLocalTime()) == instant, "local reset round trip");
            data.Manual["Codex"] = new ManualSnapshot { RecordedUtc = instant, Rows = new List<QuotaRow>
                { QuotaRow.FromInput("每週", "0", "%", instant), QuotaRow.FromInput("只有時間", "", "%", instant) } };
            store.Save(data);
            var restored = store.Load();
            Check(restored.Manual["Codex"].Rows[0].Amount == 0 && restored.Manual["Codex"].Rows[1].Amount == null, "zero and unknown remain distinct");
            Check(restored.Manual["Codex"].RecordedUtc.Kind == DateTimeKind.Utc && restored.Manual["Codex"].Rows[0].ResetUtc == instant,
                "UTC values round trip");
            var handler = new TestTransport();
            using (var api = new BalanceApi(handler))
            {
                var snapshot = api.ReadAsync("local-test-value", "id", CancellationToken.None).GetAwaiter().GetResult();
                Check(snapshot.Balances.Count == 2 && snapshot.Balances[0].Total == "0.0031" && snapshot.Balances[1].Granted == "1.50", "all currencies and decimal precision");
                data.DeepSeek = snapshot; store.Save(data);
                Check(store.Load().Manual.Count == 1 && store.Load().DeepSeek.Balances[1].ToppedUp == "10.00", "atomic update retains other cards");
                Check(!File.ReadAllText(path).Contains("local-test-value"), "credential absent from disk");
                handler.Reply = () => TestTransport.Response(200, "{\"is_available\":false,\"balance_infos\":[{\"currency\":\"USD\",\"granted_balance\":\"0\",\"total_balance\":\"0.00\",\"topped_up_balance\":\"0\"}]}");
                snapshot = api.ReadAsync("local-test-value", "id", CancellationToken.None).GetAwaiter().GetResult();
                Check(!snapshot.Available && snapshot.Balances[0].Total == "0.00", "genuine zero balance");
                foreach (int code in new int[] { 301, 401, 403, 500, 429, 200 })
                {
                    handler.Reply = () =>
                    {
                        var msg = TestTransport.Response(code, "{\"is_available\":true,\"balance_infos\":[]}");
                        if (code == 429) msg.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromHours(1));
                        return msg;
                    };
                    bool failed = false;
                    try { api.ReadAsync("local-test-value", "id", CancellationToken.None).GetAwaiter().GetResult(); }
                    catch (BalanceError e) { failed = true; if (code == 429) Check(e.RetryUtc > DateTime.UtcNow.AddMinutes(58), "server backoff"); }
                    Check(failed, "error or malformed payload rejected " + code);
                }
            }
            File.WriteAllText(path, "bad input"); bool corrupt = false;
            try { store.Load(); } catch (Exception) { corrupt = true; }
            Check(corrupt && File.ReadAllText(path) == "bad input", "damaged state remains intact");
        }

        private static string Event(DateTime time, string used, string second = "14", string id = "codex")
        {
            long reset = new DateTimeOffset(time).AddHours(3).ToUnixTimeSeconds();
            string primary = "{\"used_percent\":" + used + ",\"window_minutes\":300,\"resets_at\":" + reset + "}";
            string weekly = second == null ? "null" : "{\"used_percent\":" + second + ",\"window_minutes\":10080,\"resets_at\":\"" +
                time.AddDays(4).ToString("o", CultureInfo.InvariantCulture) + "\"}";
            return "{\"timestamp\":\"" + time.ToString("o", CultureInfo.InvariantCulture) +
                "\",\"type\":\"event_msg\",\"payload\":{\"type\":\"token_count\",\"rate_limits\":{\"limit_id\":\"" +
                id + "\",\"primary\":" + primary + ",\"secondary\":" + weekly + "}}}";
        }

        private static void CodexEvents(string dir)
        {
            var root = Path.Combine(dir, "profile", "sessions");
            var day = Directory.CreateDirectory(Path.Combine(root, "2026", "11", "30"));
            Check(CodexUsage.SessionsFolder(Path.Combine(dir, "profile")) == root, "custom Codex home resolves to sessions");
            var read = new CodexUsage(root); var token = CancellationToken.None;
            Check(read.Latest(token) == null, "empty journal has no fabricated values");
            var t = DateTime.UtcNow.AddHours(-1);
            var path = Path.Combine(day.FullName, "rollout-test.jsonl");
            string event1 = Event(t, "27.5");
            File.WriteAllText(path, event1 + "\n" + new string('x', 200000) + "\n" +
                Event(t.AddMinutes(1), "99", null, "another-bucket") + "\n" +
                "{\"type\":\"response_item\",\"payload\":{\"type\":\"token_count\",\"rate_limits\":{}}}\n", new UTF8Encoding(false));
            var first = read.Latest(token);
            Check(first.RecordedUtc == t && first.Rows.Count == 2 && first.Rows[0].Amount == 72.5m,
                "main Codex allowance survives long output and unrelated buckets");
            Check(first.Rows[0].Name == "5 小時" && first.Rows[1].Name == "每週" &&
                first.Rows[0].ResetUtc.HasValue && first.Rows[1].ResetUtc == t.AddDays(4), "window labels and epoch/ISO reset formats");
            File.WriteAllText(Path.Combine(day.FullName, "not-a-rollout.jsonl"), Event(t.AddHours(1), "3"));
            string newer = Event(t.AddMinutes(3), "100", null);
            int part = newer.Length / 2;
            File.AppendAllText(path, newer.Substring(0, part));
            Check(read.Latest(token).RecordedUtc == t, "partial write preserves old event");
            File.AppendAllText(path, newer.Substring(part) + "\n");
            var next = read.Latest(token);
            Check(next.Rows.Count == 1 && next.Rows[0].Amount == 0 && next.RecordedUtc == t.AddMinutes(3), "completed append updates a true zero");
            File.AppendAllText(path, Event(t.AddMinutes(8), "-1", null) + "\n");
            Check(read.Latest(token).RecordedUtc == next.RecordedUtc, "invalid usage ignored");
            string latest = Path.Combine(day.FullName, "rollout-other.jsonl");
            File.WriteAllText(latest, Event(t.AddMinutes(6), "0", null) + "\n");
            File.SetLastWriteTimeUtc(latest, t.AddDays(-7));
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(1));
            Check(read.Latest(token).Rows[0].Amount == 100, "actual event time selects winner even in a restored file");
            File.AppendAllText(path, new string('q', 400000) + "\n");
            Check(read.Latest(token).Rows[0].Amount == 100, "unrelated appends keep previous events");
            File.WriteAllText(path, Event(t.AddMinutes(9), "45", null) + "\n" + new string('z', 840000) + "\n");
            Check(read.Latest(token).Rows[0].Amount == 55, "replaced and enlarged rollout is rescanned");
            string fixture = Event(t.AddMinutes(12), "80", null).Replace("\"limit_id\":\"codex\",", "");
            File.WriteAllText(latest, fixture + "\n");
            Check(read.Latest(token).Rows[0].Amount == 20, "legacy missing limit id is accepted");
            File.AppendAllText(latest, Event(t.AddMinutes(14), "105.75", null) + "\n");
            var exhausted = read.Latest(token);
            Check(exhausted.Rows[0].Amount == 0 && exhausted.RecordedUtc == t.AddMinutes(14), "Codex overage has zero available allowance");
            Check(read.Latest(token, new[] { path }).Rows[0].Amount == 55, "file notification reads only the changed rollout");
            Check(read.Latest(token, new[] { Path.Combine(day.FullName, "not-a-rollout.jsonl"), Path.Combine(dir, "rollout-outside.jsonl"),
                Path.Combine(root, "backup", "rollout-backup.jsonl") }) == null, "unrelated notifications do not enter the quota reader");
            bool rejected = false;
            try { CodexUsage.SessionsFolder(""); } catch (ArgumentException) { rejected = true; }
            Check(rejected, "blank source cannot choose a working folder implicitly");
            Check(new QuotaRow { Name = "Gemini Pro" }.IsGemini() &&
                !new QuotaRow { Name = "Claude" }.IsGemini() &&
                new QuotaRow { Name = "5 小時", Family = "gemini" }.IsGemini(), "legacy and explicit Gemini family classification");
        }

        private static IEnumerable<Control> Descendants(Control root)
        {
            foreach (Control c in root.Controls)
            { yield return c; foreach (Control sub in Descendants(c)) yield return sub; }
        }
        private static void OpenCardSettings(Control form)
        {
            var button=Btn(form,"設定"); // The context menu remains available by right-click.
            var menu=button.ContextMenuStrip;
            var command=CommandCenter.Commands(menu.Items).Single(i=>i.Name=="Cards");
            menu.Close();command.PerformClick();
        }
        private static ToolStripItem CardCommand(Control card,string text)
        {
            return card.ContextMenuStrip.Items.Cast<ToolStripItem>().Single(item=>item.Text==text);
        }
        private static Button Btn(Control parent, string text)
        {
            return Descendants(parent).OfType<Button>().Single(b => b.Text == text);
        }
        private static bool HasText(Control parent, string text)
        {
            return Descendants(parent).Any(c => c.Text.Contains(text));
        }
        private static void Until(Func<bool> ok, string why)
        {
            var stop = DateTime.UtcNow.AddSeconds(5);
            do { Application.DoEvents(); if (ok()) { Check(true, why); return; } Thread.Sleep(10); } while (DateTime.UtcNow < stop);
            var windows=Application.OpenForms.Cast<Form>().Select(f=>f.GetType().Name+" "+(f.Enabled?"enabled":"disabled")+" "+
                string.Join(" / ",Descendants(f).Where(c=>c.Visible && (c.Name=="CardSend" || c.Name=="CardOwner" || c.Name=="CardHint" || c.Name=="CardDirection"))
                    .Select(c=>c.Name+"="+c.Text+" ("+c.Enabled+", "+c.CanSelect+")")));
            throw new Exception("timeout: " + why+" · "+string.Join(" | ",windows));
        }
        private static void InDialog<T>(Action open, Action<T> interact, [System.Runtime.CompilerServices.CallerLineNumber] int line = 0) where T : Form
        {
            Exception error = null; bool handled = false;
            using (var tick = new System.Windows.Forms.Timer { Interval = 50 })
            {
                tick.Tick += (s, e) =>
                {
                    var dialog = Application.OpenForms.OfType<T>().FirstOrDefault(f => typeof(T) != typeof(Form) || f.Modal);
                    if (dialog == null) return;
                    tick.Stop(); handled = true;
                    try { interact(dialog); }
                    catch (Exception ex) { error = ex; dialog.DialogResult = DialogResult.Cancel; }
                };
                tick.Start(); open();
                if(!handled)
                {
                    Until(()=>handled,"prepare "+typeof(T).Name+" at test line "+line);
                }
            }
            if (error != null) throw error;
            Check(handled, "editor opened " + typeof(T).Name);
        }

        private static void ApplyKey(Control deep, string button, string key)
        {
            InDialog<KeyEditor>(() => CardCommand(deep,button).PerformClick(), dialog =>
            {
                var secret = Descendants(dialog).OfType<TextBox>().Single();
                Check(secret.UseSystemPasswordChar && secret.Text.Length == 0, "key field is masked and never prefilled");
                secret.Text = key; Btn(dialog, "驗證並連接").PerformClick();
            });
        }

        private static Icon LoadIcon()
        {
            using (var input = Assembly.GetExecutingAssembly().GetManifestResourceStream("QuotaDesk.ico"))
            using (var icon = new Icon(input, 32, 32)) return (Icon)icon.Clone();
        }

        private static void CodexDesktop(string dir)
        {
            string path = Path.Combine(dir, "synced.json");
            var store = new RecordStore(path);
            var state = new Records();
            DateTime t = DateTime.UtcNow.AddHours(-2);
            state.Display = DisplayOptions.Defaults(true); state.Display.Floating = true; state.Display.Motion = false;
            state.Manual["Codex"] = new ManualSnapshot { RecordedUtc = t.AddHours(-1), Rows = new List<QuotaRow>
                { QuotaRow.FromInput("每週", "19", "%", null) } };
            state.Manual["Antigravity"] = new ManualSnapshot { RecordedUtc = t, Rows = new List<QuotaRow>
                { QuotaRow.FromInput("Gemini Pro", "34", "%", null), QuotaRow.FromInput("Claude", "61", "%", null),
                  QuotaRow.FromInput("舊版未分類時段", "14", "次", null) } };
            store.Save(state);
            string folder = Directory.CreateDirectory(Path.Combine(dir, "owned-profile", "sessions")).FullName;
            string day = Directory.CreateDirectory(Path.Combine(folder, "2026", "11", "30")).FullName;
            string log = Path.Combine(day, "rollout-sample.jsonl");
            File.WriteAllText(log, "{\"type\":\"response_item\",\"payload\":{\"text\":\"conversation-sentinel\"}}\n" + Event(t, "28") + "\n");
            var handler = new TestTransport();
            using (var icon = LoadIcon())
            using (var form = TestDashboard(store, new MemoryVault(), new BalanceApi(handler), icon))
            {
                form.Show(); Application.DoEvents();
                var cards = Descendants(form).OfType<ServiceCard>().ToDictionary(c => c.Name);
                var codex = cards["Codex"]; var gemini = cards["Gemini"]; var ag = cards["Antigravity"]; var other = cards["AntigravityOther"];
                Check(!gemini.Visible && ag.Parent != other.Parent && HasText(ag, "34.00%") && !HasText(ag, "61.00%") &&
                    HasText(other, "61.00%") && HasText(other, "14.00 次"), "legacy Antigravity groups survive in the right cards");
                Check(HasText(codex, "19.00%") && HasText(gemini, "尚未記錄") && handler.Calls == 0, "sync is optional on upgrade");
                Btn(form, "重新整理").PerformClick();
                InDialog<CodexSourceForm>(() => CardCommand(codex,"本機同步").PerformClick(), d =>
                {
                    var field = Descendants(d).OfType<TextBox>().Single();
                    field.Text = Path.Combine(dir, "missing-profile"); Btn(d, "啟用同步").PerformClick();
                    Check(HasText(d, "找不到 sessions"), "invalid directory leaves settings available");
                    field.Text = folder; Btn(d, "啟用同步").PerformClick();
                });
                Until(() => HasText(codex, "72.00%") && HasText(codex, "86.00%"), "enabling sync renders both real windows");
                Check(HasText(codex, "Codex 本機回報") && HasText(codex, LocalTime.Display(t)) &&
                    Descendants(codex).OfType<QuotaRing>().Count() == 2 && store.Load().Manual["Codex"].Rows[0].Amount == 19,
                    "rings, source time and original manual entry are retained");
                Check(!HasText(form, "或在 DeepSeek") && !File.ReadAllText(path).Contains("conversation-sentinel"), "no stale setup hint or conversation text");
                form.Close();
                var timer = (System.Windows.Forms.Timer)typeof(Dashboard).GetField("codexTimer", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(form);
                Check(timer.Enabled && timer.Interval == 10000 && !form.Visible, "ten second reconciliation stays enabled in tray");
                Action tick = () => typeof(System.Windows.Forms.Timer).GetMethod("OnTick", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(timer, new object[] { EventArgs.Empty });
                timer.Stop(); // Prove file notifications update both displays without a reconciliation tick.
                var glyph = Descendants(Application.OpenForms.OfType<FloatingForm>().Single()).OfType<FloatingGlyph>().Single(g => g.Name == Services.Codex);
                var elapsed = System.Diagnostics.Stopwatch.StartNew();
                File.AppendAllText(log, Event(t.AddMinutes(4), "100", null) + "\n");
                Until(() => store.Load().CodexSample.RecordedUtc == t.AddMinutes(4) && HasText(codex, "0.00%") && glyph.Reading.Percent == 0,
                    "watched append updates the tray dashboard and floating ring before any fallback poll");
                Console.WriteLine("Codex file append to dashboard and floating ring: " + elapsed.ElapsedMilliseconds + " ms");
                string newDay = Directory.CreateDirectory(Path.Combine(folder, "2026", "12", "01")).FullName;
                string rotated = Path.Combine(newDay, "rollout-rotated.jsonl");
                string split = Event(t.AddMinutes(5), "68", null);
                File.WriteAllText(rotated, split.Substring(0, split.Length / 2));
                File.AppendAllText(rotated, split.Substring(split.Length / 2) + "\n");
                Until(() => glyph.Reading.Percent == 32, "new date directory and split rollout update via notifications");
                timer.Start();
                Directory.Move(folder, folder + "-offline"); tick();
                Until(() => HasText(codex, "無法讀取工作階段"), "inaccessible source reported");
                Check(store.Load().CodexSample.RecordedUtc == t.AddMinutes(5) && HasText(codex, "32.00%"), "unavailable folder keeps last value and time");
                Directory.Move(folder + "-offline", folder);
                form.Reveal();
                File.AppendAllText(log, Event(t.AddMinutes(6), "19", null) + "\n");
                Btn(form, "重新整理").PerformClick();
                Until(() => HasText(codex, "81.00%") && !HasText(codex, "無法讀取工作階段"), "manual refresh recovers and clears error");
                Check(handler.Calls == 0, "Codex sync and Gemini recording made no HTTP requests");
            }
            File.AppendAllText(log, Event(t.AddMinutes(9), "17", null) + "\n");
            using (var icon = LoadIcon())
            using (var form = TestDashboard(store, new MemoryVault(), new BalanceApi(handler), icon))
            {
                form.Show();
                var codex = Descendants(form).OfType<ServiceCard>().Single(c => c.Name == "Codex");
                Until(() => HasText(codex, "83.00%"), "enabled settings refresh at next launch");
                InDialog<CodexSourceForm>(() => CardCommand(codex,"同步設定").PerformClick(), d => Btn(d, "停用同步").PerformClick());
                Check(HasText(codex, "19.00%") && store.Load().CodexFolder == null && store.Load().CodexSample == null,
                    "disabling restores saved manual allowance and removes local sync settings");
            }
        }
        private static void OverviewSizes(string dir)
        {
            string longName = "Gemini " + new string('額', 80) + " Pro";
            using (var fonts = new OverviewFonts())
            using (var tips = new ToolTip())
            using (var dial = new QuotaDial("Antigravity", "42.00%", longName, "", 42m, false, false, tips))
            {
                dial.Arrange(new Rectangle(0, 0, 36, 42), 1, fonts);
                var label = dial.Controls.OfType<OverviewLabel>().Single(c => c.AccessibleName == longName);
                Check(label.Text.Contains("…") && tips.GetToolTip(label) == longName && dial.Caption == longName,
                    "compact labels keep the full name available");
                dial.Arrange(new Rectangle(0, 0, 1100, 240), 1, fonts);
                Check(label.Text == longName, "roomy labels restore the full name");
            }
            var sizes = new[] { new Size(1028, 924), new Size(1056, 738), new Size(1024, 690),
                new Size(760, 485), new Size(562, 390), new Size(1366, 685), new Size(1920, 990) };
            foreach (bool crowded in new[] { false, true })
            {
                var store = new RecordStore(Path.Combine(dir, "layout-" + crowded + ".json"));
                var state = new Records();
                var t = DateTime.UtcNow;
                state.Manual["Codex"] = new ManualSnapshot { RecordedUtc = t, Rows = new List<QuotaRow> {
                    QuotaRow.FromInput("5 小時", "72", "%", t), QuotaRow.FromInput("每週", "0", "%", t) } };
                if (crowded)
                {
                    state.Display = DisplayOptions.Defaults(true); state.Display.Hidden.Clear(); state.Display.ShowDeepSeekUsd = true; state.Display.Theatre = TheatreMode.Still;
                    state.Manual["Gemini"] = new ManualSnapshot { RecordedUtc = t, Rows = Enumerable.Range(1, 6)
                        .Select(i => QuotaRow.FromInput("Gemini " + i, i.ToString(), "%", t)).ToList() };
                    var ag = new List<QuotaRow>();
                    for (int i = 1; i <= 24; i++)
                    {
                        var row = QuotaRow.FromInput(i == 1 ? new string('額', 80) : "時段 " + i, (10 + i).ToString(), "%", t);
                        row.Family = i < 19 ? "gemini" : "other"; ag.Add(row);
                    }
                    state.Manual["Antigravity"] = new ManualSnapshot { RecordedUtc = t, Rows = ag };
                }
                store.Save(state);
                var vault = new MemoryVault();
                if (crowded) vault.Secret = new Connection("layout", "fixture");
                using (var icon = LoadIcon())
                using (var form = TestDashboard(store, vault, new BalanceApi(new TestTransport()), icon))
                {
                    form.Show(); Application.DoEvents();
                    if (crowded) Until(() => HasText(form, "11.50"), "layout includes multiple DeepSeek currencies");
                    var overview = Descendants(form).OfType<OverviewPanel>().Single();
                    if (crowded)
                    {
                        var codex = Descendants(form).OfType<ServiceCard>().Single(c => c.Name == "Codex");
                        codex.SetManual(state.Manual["Codex"], true, "Codex 本機回報", "無法讀取工作階段資料夾，請檢查同步設定。", true, true);
                    }
                    foreach (Size size in sizes)
                    {
                        form.ClientSize = size; Application.DoEvents();
                        foreach (int dpi in new[] { 96, 120, 144, 168, 192, 240 })
                        {
                            overview.Arrange(dpi); // the same physical client bounds at different Windows display settings
                            string details = VerifyOverview(overview, crowded ? 35 : 5, crowded ? 6 : 4);
                            Check(details == null, "viewport " + size + " at DPI " + dpi + ", crowded=" + crowded + ": " + details);
                        }
                    }
                    form.ClientSize = sizes[0]; Application.DoEvents(); overview.Arrange(192);
                    Check(Descendants(overview).OfType<QuotaRing>().Where(r => r.Visible).All(r => r.Height >= (crowded ? 15 : 60)), "rings remain readable at screenshot size");
                }
            }
        }

        private static string VerifyOverview(OverviewPanel overview, int expectedDials, int expectedCards)
        {
            var visible = Descendants(overview).Where(c => c.Visible).ToList();
            if (visible.OfType<QuotaDial>().Count() != expectedDials || visible.OfType<ServiceCard>().Count() != expectedCards)
                return "a quota or card is missing";
            foreach (Control c in visible)
            {
                var scroll = c as ScrollableControl;
                if (scroll != null && (scroll.AutoScroll || scroll.VerticalScroll.Visible || scroll.HorizontalScroll.Visible)) return "scrolling on " + c.Name;
                if (c.Width == 0 || c.Height == 0)
                {
                    if (c is OverviewLabel && c.Text.Length == 0) continue;
                    return "empty area for " + c.GetType().Name + " " + c.Text;
                }
                if (!c.Parent.ClientRectangle.Contains(c.Bounds)) return "clipped " + c.GetType().Name + " " + c.Text + " " + c.Bounds + " in " + c.Parent.ClientSize;
                foreach (Control sibling in c.Parent.Controls)
                    if (sibling != c && sibling.Visible && sibling.Width > 0 && sibling.Height > 0 && c.Bounds.IntersectsWith(sibling.Bounds))
                        return "overlapping " + c.GetType().Name + " " + c.Text + " and " + sibling.GetType().Name + " " + sibling.Text;
                if (c is OverviewLabel || c is Button)
                {
                    Size inner = new Size(Math.Max(1, c.Width - 4), Math.Max(1, c.Height - 2));
                    var measured = TextRenderer.MeasureText(c.Text, c.Font, new Size(inner.Width, int.MaxValue),
                        TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                    if (c.Text.Length != 0 && (measured.Width > inner.Width || measured.Height > inner.Height))
                        return "text clipped: " + c.Text + " uses " + measured + " in " + inner + " at font " + c.Font.Size + " in " + c.Parent.Size + ", parent " + c.Parent.Parent.Size;
                }
                var graphic = c as QuotaRing;
                if (graphic != null && (Math.Min(c.Width,c.Height) < 5 || (graphic.Actor == null && c.Width != c.Height))) return "ring too small";
                if (graphic != null && graphic.Actor != null && !graphic.ClientRectangle.Contains(Rectangle.Ceiling(graphic.ActorBounds))) return "portrait clipped";
            }
            foreach (var row in visible.OfType<QuotaDial>().GroupBy(d => new { Y = d.PointToScreen(Point.Empty).Y, d.Height }))
                if (row.Select(d => d.ValueTop).Distinct().Count() > 1) return "values in one row have different baselines";
            foreach (var dial in visible.OfType<QuotaDial>())
            {
                var ring = dial.Controls.OfType<QuotaRing>().Single();
                var number = dial.Controls.OfType<OverviewLabel>().First();
                if (number.Top < ring.Bottom || number.Width == 0) return "value hidden under a ring";
            }
            return null;
        }

        private static void Preview(string dir, string[] args)
        {
            DateTime t = DateTime.UtcNow.AddMinutes(-8);
            var folder = Directory.CreateDirectory(Path.Combine(dir, "preview-profile", "sessions")).FullName;
            File.WriteAllText(Path.Combine(folder, "rollout-preview.jsonl"), Event(t, "83.25", "14") + "\n");
            var store = new RecordStore(Path.Combine(dir, "preview.json")); var state = new Records { CodexFolder = folder };
            state.Display = DisplayOptions.Defaults(false); state.Display.Theme = args.Length > 5 ? args[5] : "light";
            state.Display.Floating = args.Length > 6;
            state.Manual["Gemini"] = new ManualSnapshot { RecordedUtc = t, Rows = new List<QuotaRow> {
                QuotaRow.FromInput("5 小時", "64", "%", t.AddHours(2)), QuotaRow.FromInput("每週", "88", "%", t.AddDays(3)) } };
            store.Save(state);
            var setup = SetupAt(Path.Combine(dir, "preview-cli"));
            setup.Enable();
            Feed(setup, setup.Current().Id, "{\"product\":\"antigravity\",\"quota\":{" +
                "\"gemini-5h\":{\"remaining_fraction\":0.42,\"reset_in_seconds\":3600}," +
                "\"gemini-weekly\":{\"remaining_fraction\":0.80,\"reset_in_seconds\":172800}}}", t);
            var vault = new MemoryVault { Secret = new Connection("preview", "synthetic-preview") };
            var handler = new TestTransport { Reply = () => TestTransport.Response(200,
                "{\"is_available\":true,\"balance_infos\":[{\"currency\":\"CNY\",\"total_balance\":\"24.80\",\"granted_balance\":\"4.80\",\"topped_up_balance\":\"20.00\"}]}") };
            var moon = new TestTransport { ExpectedUrl = ChinaBalance, Reply = () => TestTransport.Response(200, MoonshotGood) };
            using (var icon = LoadIcon())
            using (var form = TestDashboard(store, vault, new BalanceApi(handler), icon, setup,
                new MemoryVault { Secret = new Connection("preview-moon", "synthetic-preview") }, moon))
            {
                form.Controls.Find("Footer", true)[0].Text = "介面預覽  ·  圖中顯示範例數值";
                if (args.Length >= 4)
                {
                    form.Show();
                    Until(() => HasText(form, "16.75%") && HasText(form, "24.80") && HasText(form, "42.00%") && HasText(form, "49.59") &&
                        HasText(form, "Antigravity CLI 回報"), "preview fixture ready");
                    form.ClientSize = new Size(int.Parse(args[1]), int.Parse(args[2]));
                    Application.DoEvents();
                    Descendants(form).OfType<OverviewPanel>().Single().Arrange(int.Parse(args[3]));
                    if (args.Length >= 5)
                    {
                        var panel = Descendants(form).OfType<OverviewPanel>().Single();
                        var floating = Application.OpenForms.OfType<FloatingForm>().FirstOrDefault();
                        if (floating != null) floating.Hide();
                        form.Refresh(); Application.DoEvents();
                        using (var bmp = new Bitmap(panel.Width, panel.Height))
                        {
                            using (var graphics = Graphics.FromImage(bmp)) graphics.CopyFromScreen(panel.PointToScreen(Point.Empty), Point.Empty, panel.ClientSize);
                            bmp.Save(args[4], System.Drawing.Imaging.ImageFormat.Png);
                        }
                        if (floating != null)
                        {
                            floating.Show(); floating.Refresh(); Application.DoEvents();
                            using (var painted = new Bitmap(floating.Width, floating.Height))
                            using (var png = new Bitmap(floating.Width, floating.Height))
                            using (var graphics = Graphics.FromImage(png))
                            using (var alpha = new System.Drawing.Imaging.ImageAttributes())
                            {
                                floating.DrawToBitmap(painted, floating.ClientRectangle);
                                graphics.SetClip(floating.Region, System.Drawing.Drawing2D.CombineMode.Replace);
                                alpha.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = (float)floating.Opacity });
                                graphics.DrawImage(painted, floating.ClientRectangle, 0, 0, painted.Width, painted.Height, GraphicsUnit.Pixel, alpha);
                                png.Save(args[6], System.Drawing.Imaging.ImageFormat.Png);
                            }
                        }
                        return;
                    }
                    form.Hide();
                }
                form.ShowDialog();
            }
        }

        private static void Launching()
        {
            string id = Guid.NewGuid().ToString("N"), lockName = @"Global\QuotaDesk.Test." + id;
            string buildSignal = @"Local\QuotaDesk.Test.Build." + id;
            using (var gate = new Mutex(false, lockName))
            using (var legacy = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\QuotaDesk.Test.Legacy." + id))
            using (var ready = new ManualResetEvent(false))
            using (var exit = new ManualResetEvent(false))
            {
                Check(SingleInstance.Enter(gate, buildSignal), "cold launch owns the shared account lock");
                gate.ReleaseMutex();
                var running = Task.Run(() =>
                {
                    using (var owner = new Mutex(false, lockName))
                    {
                        owner.WaitOne();
                        try { ready.Set(); exit.WaitOne(TimeSpan.FromSeconds(15)); }
                        finally { owner.ReleaseMutex(); }
                    }
                });
                try
                {
                    Check(ready.WaitOne(5000), "existing dashboard owns the account lock");
                    bool start = true;
                    InDialog<VersionSwitchDialog>(() => start = SingleInstance.Enter(gate, buildSignal), d =>
                    {
                        Check(d.Text == Program.WindowTitle && HasText(d, "結束程式"), "the upgrade prompt identifies the requested release and tray command");
                        Btn(d, "取消開啟").PerformClick();
                    });
                    Check(!start && !legacy.WaitOne(0), "cancel leaves the old release running without revealing it");
                    using (var current = new EventWaitHandle(false, EventResetMode.AutoReset, buildSignal))
                    {
                        Check(!SingleInstance.Enter(gate, buildSignal) && current.WaitOne(0) && !legacy.WaitOne(0),
                            "a duplicate launch reveals only the matching release");
                    }
                    InDialog<VersionSwitchDialog>(() => start = SingleInstance.Enter(gate, buildSignal),
                        d => exit.Set());
                    Check(start && !legacy.WaitOne(0), "a pending upgrade starts automatically when the old instance exits");
                    gate.ReleaseMutex();
                }
                finally { exit.Set(); running.GetAwaiter().GetResult(); }
            }
        }

        private static void Desktop(string dir)
        {
            string path = Path.Combine(dir, "ui.json");
            var store = new RecordStore(path); var vault = new MemoryVault(); var handler = new TestTransport();
            using (var icon = LoadIcon())
            using (var form = TestDashboard(store, vault, new BalanceApi(handler), icon))
            {
                form.Show(); Application.DoEvents();
                var cards = Descendants(form).OfType<ServiceCard>().ToDictionary(c => c.Name);
                Check(cards.Values.Count(c => c.Visible) == 4 && handler.Calls == 0, "new dashboard never contacts a provider");
                var codex = cards["Codex"]; var ag = cards["Antigravity"]; var deep = cards["DeepSeek"];
                Check(form.Text.Contains(Program.Build.ToString(3)) && CardCommand(ag,"CLI 同步").Available,
                    "running version and Antigravity sync can be verified on the fresh dashboard");
                InDialog<ManualEditor>(() => CardCommand(codex,"記錄額度").PerformClick(), editor =>
                {
                    var line = Descendants(editor).OfType<QuotaInput>().First();
                    var amount = Descendants(line).OfType<TextBox>().Single(b => b.AccessibleName == "剩餘額度");
                    amount.Text = "101"; Btn(editor, "儲存記錄").PerformClick();
                    Check(HasText(editor, "須介於"), "inline validation leaves editor open");
                    amount.Text = "37.5"; Btn(editor, "儲存記錄").PerformClick();
                });
                Check(store.Load().Manual["Codex"].Rows[0].Amount == 37.5m && HasText(codex, "37.50%"), "normal save renders and persists");
                InDialog<ManualEditor>(() => CardCommand(ag,"記錄額度").PerformClick(), editor =>
                {
                    Btn(editor, "新增一列").PerformClick();
                    var lines = Descendants(editor).OfType<QuotaInput>().ToList();
                    Btn(lines[0], "移除").PerformClick();
                    var texts = Descendants(lines[1]).OfType<TextBox>().ToList();
                    texts.Single(t => t.AccessibleName == "名稱").Text = "Gemini 群組";
                    texts.Single(t => t.AccessibleName == "剩餘額度").Text = "12";
                    Descendants(lines[1]).OfType<ComboBox>().Single(b => b.AccessibleName == "單位").SelectedItem = "次";
                    Btn(editor, "儲存記錄").PerformClick();
                });
                Check(store.Load().Manual["Antigravity"].Rows[0].Name == "Gemini 群組" && handler.Calls == 0,
                    "manual editors support arbitrary groups without network calls");

                ApplyKey(deep, "連接金鑰", "ui-test-key");
                Until(() => HasText(deep, "11.50"), "connected balance visible");
                Check(vault.Secret.Key == "ui-test-key" && !File.ReadAllText(path).Contains("ui-test-key"), "key kept separately");
                var first = store.Load().DeepSeek;
                handler.Reply = () => TestTransport.Response(401, "");
                Btn(form, "重新整理").PerformClick();
                Until(() => HasText(deep, "沒有查詢權限"), "failed refresh shown");
                Check(HasText(deep, "11.50") && store.Load().DeepSeek.CheckedUtc == first.CheckedUtc, "failed refresh preserves amount and success timestamp");
                handler.Reply = () => { throw new HttpRequestException("mock offline"); };
                Btn(form, "重新整理").PerformClick();
                Until(() => HasText(deep, "請檢查網絡"), "offline state shown");
                Check(HasText(deep, "11.50") && store.Load().DeepSeek.CheckedUtc == first.CheckedUtc, "offline refresh preserves previous success");
                handler.Reply = () => TestTransport.Response(401, "");
                ApplyKey(deep, "管理連線", "rejected-key");
                Until(() => HasText(deep, "新連線未儲存"), "invalid replacement rejected");
                Check(vault.Secret.Key == "ui-test-key" && HasText(deep, "11.50"), "failed replacement preserves old account");
                handler.Reply = () => TestTransport.Response(200, Good); vault.FailWrite = true;
                ApplyKey(deep, "管理連線", "cannot-persist");
                Until(() => HasText(deep, "無法存入"), "vault write failure surfaced");
                Check(vault.Secret.Key == "ui-test-key" && store.Load().DeepSeek.ConnectionId == first.ConnectionId, "vault write failure is atomic");
                vault.FailWrite = false;
                handler.Pending = new TaskCompletionSource<HttpResponseMessage>();
                Btn(form, "重新整理").PerformClick();
                Check(!Btn(form, "正在更新…").Enabled, "overlapping refresh blocked");
                InDialog<ManualEditor>(() => CardCommand(codex,"編輯記錄").PerformClick(), editor =>
                {
                    Descendants(editor).OfType<TextBox>().First(b => b.AccessibleName == "剩餘額度").Text = "23";
                    Btn(editor, "儲存記錄").PerformClick();
                });
                handler.Pending.SetResult(TestTransport.Response(200, Good)); handler.Pending = null;
                Until(() => CardCommand(deep,"管理連線").Enabled, "pending refresh completed");
                Check(store.Load().Manual["Codex"].Rows[0].Amount == 23, "refresh preserves simultaneous manual edit");
                form.Close(); Check(!form.Visible && !form.IsDisposed, "close hides to tray");
                var timer = (System.Windows.Forms.Timer)typeof(Dashboard).GetField("timer", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(form);
                Check(timer.Enabled && timer.Interval == 300000, "five-minute refresh is active while hidden");
                var calls = handler.Calls;
                typeof(System.Windows.Forms.Timer).GetMethod("OnTick", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(timer, new object[] { EventArgs.Empty });
                Until(() => handler.Calls == calls + 1 && CardCommand(deep,"管理連線").Enabled, "timer refresh while hidden");
                form.Reveal(); Check(form.Visible, "dashboard reopens");
            }
            using (var icon = LoadIcon())
            using (var form = TestDashboard(store, vault, new BalanceApi(handler), icon))
            {
                vault.FailRead = true; form.Show(); Application.DoEvents();
                Check(HasText(form, "23.00%") && HasText(form, "11.50") && HasText(form, "無法讀取 Windows"),
                    "relaunch restores data and identifies unavailable vault");
            }
            using (var icon = LoadIcon())
            using (var form = TestDashboard(store, new MemoryVault(), new BalanceApi(handler), icon))
            {
                form.Show(); Application.DoEvents();
                Check(!HasText(form, "11.50") && HasText(form, "尚未連接"), "disconnected account never inherits a previous balance");
            }
            using (var icon = LoadIcon())
            using (var form = TestDashboard(store, vault, new BalanceApi(handler), icon))
            {
                vault.FailRead = false; form.Show(); Application.DoEvents();
                var deep = Descendants(form).OfType<ServiceCard>().Single(c => c.Name == "DeepSeek");
                Until(() => CardCommand(deep,"管理連線").Enabled, "restored connection refreshed on startup");
                InDialog<KeyEditor>(() => CardCommand(deep,"管理連線").PerformClick(), dialog => dialog.DialogResult = DialogResult.Abort);
                Check(vault.Secret == null && store.Load().DeepSeek == null && HasText(deep, "尚未連接"), "confirmed disconnect clears key and balance");
                Check(store.Load().Manual.Count == 2, "disconnect preserves manual accounts");
            }
        }
    }
}
