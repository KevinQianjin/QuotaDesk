using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private const string ChinaBalance = "https://api.moonshot.cn/v1/users/me/balance";
        private const string GlobalBalance = "https://api.moonshot.ai/v1/users/me/balance";
        private const string MoonshotGood = "{\"code\":0,\"status\":true,\"scode\":\"0x0\",\"data\":{\"available_balance\":49.58894,\"voucher_balance\":46.58893,\"cash_balance\":3.00001}}";

        private static Dashboard TestDashboard(RecordStore store, ICredentialVault vault, BalanceApi api, Icon icon,
            AntigravitySetup setup = null, ICredentialVault kimi = null, TestTransport moon = null)
        {
            return new Dashboard(store, vault, api, icon, setup, kimi ?? new MemoryVault(),
                new BalanceApi(moon ?? new TestTransport { ExpectedUrl = ChinaBalance }, Services.Kimi));
        }

        private static void MoonshotBalances()
        {
            var transport = new TestTransport { ExpectedUrl = ChinaBalance };
            using (var api = new BalanceApi(transport, Services.Kimi))
            {
                foreach (bool global in new[] { false, true })
                {
                    transport.Reply = () => TestTransport.Response(200, MoonshotGood); transport.ExpectedUrl = global ? GlobalBalance : ChinaBalance;
                    var result = api.ReadAsync("region-key", "region-id", CancellationToken.None, global).GetAwaiter().GetResult();
                    var m = result.Balances.Single();
                    Check(m.Currency == (global ? "USD" : "CNY") && m.Total == "49.58894" && m.ToppedUp == "3.00001" &&
                        m.Granted == "46.58893" && result.Available && result.ConnectionId == "region-id", "Moonshot preserves platform precision and billing currency");
                }
                transport.ExpectedUrl = ChinaBalance;
                transport.Reply = () => TestTransport.Response(200, MoonshotGood.Replace("49.58894", "46.58893").Replace("3.00001", "-3.75"));
                var debt = api.ReadAsync("key", "test-id", CancellationToken.None).GetAwaiter().GetResult();
                Check(debt.Balances[0].Total == "46.58893" && debt.Balances[0].ToppedUp == "-3.75", "voucher and negative cash use provider's available amount");
                string zero = MoonshotGood.Replace("49.58894", "0").Replace("46.58893", "0").Replace("3.00001", "0");
                transport.Reply = () => TestTransport.Response(200, zero);
                Check(!api.ReadAsync("key", "id", CancellationToken.None).Result.Available, "official zero is a successful balance query");
                foreach (var bad in new[] { "{}", MoonshotGood.Replace("\"code\":0", "\"code\":12"), MoonshotGood.Replace("true", "false"),
                    MoonshotGood.Replace("49.58894", "null"), MoonshotGood.Replace("cash_balance", "unknown"), MoonshotGood.Replace("46.58893", "-1") })
                {
                    transport.Reply = () => TestTransport.Response(200, bad); bool rejected = false;
                    try { api.ReadAsync("key", "id", CancellationToken.None).GetAwaiter().GetResult(); } catch (BalanceError) { rejected = true; }
                    Check(rejected, "unsuccessful or incomplete Moonshot reports do not turn into a zero balance");
                }
            }
            Check(QuotaDial.DisplayAmount(1.235m) == "1.24" && QuotaDial.DisplayAmount(-2.345m) == "-2.35" &&
                QuotaDial.DisplayAmount(50m) == "50.00" && QuotaDial.DisplayAmount(0.0031m) == "0.00", "all values consistently show two decimal places");
        }

        private static ListView DisplayList(DisplayForm form) { return Descendants(form).OfType<ListView>().Single(); }
        private static string[] VisibleCards(Form form)
        {
            return Descendants(form).OfType<ServiceCard>().Where(c => c.Visible)
                .OrderBy(c => c.PointToScreen(Point.Empty).Y).ThenBy(c => c.PointToScreen(Point.Empty).X).Select(c => c.Name).ToArray();
        }

        private static void DisplayAndMoonshot(string dir)
        {
            var path = Path.Combine(dir, "display-settings.json"); var store = new RecordStore(path);
            var state = new Records();
            state.Manual[Services.Gemini] = new ManualSnapshot { RecordedUtc = DateTime.UtcNow.AddMinutes(-3),
                Rows = new List<QuotaRow> { QuotaRow.FromInput("每週", "99.994", "%", null) } };
            store.Save(state);
            var deepVault = new MemoryVault { Secret = new Connection("keep-deep", "deep-secret") }; var moonVault = new MemoryVault();
            var deep = new TestTransport(); var moon = new TestTransport { ExpectedUrl = GlobalBalance, Reply = () => TestTransport.Response(200, MoonshotGood) };
            using (var icon = LoadIcon())
            using (var form = TestDashboard(store, deepVault, new BalanceApi(deep), icon, null, moonVault, moon))
            {
                form.Show(); Application.DoEvents();
                var cards = Descendants(form).OfType<ServiceCard>().ToDictionary(c => c.Name);
                var ds = cards[Services.DeepSeek]; var km = cards[Services.Kimi];
                Check(VisibleCards(form).SequenceEqual(new[] { Services.Codex, Services.DeepSeek, Services.Antigravity, Services.Kimi }) &&
                    moon.Calls == 0 && !HasText(ds, "USD 可用餘額") && HasText(ds, "11.50"), "upgrade defaults to Kimi, CNY and the original linked DeepSeek account");
                InDialog<KeyEditor>(() => Btn(km, "連接金鑰").PerformClick(), d =>
                {
                    Descendants(d).OfType<ComboBox>().Single().SelectedIndex = 1;
                    var key = Descendants(d).OfType<TextBox>().Single(); Check(key.UseSystemPasswordChar && key.Text.Length == 0, "Moonshot key input is masked and blank");
                    key.Text = "moon-secret"; Btn(d, "驗證並連接").PerformClick();
                });
                Until(() => HasText(km, "49.59") && HasText(km, "USD 可用餘額"), "USD remains visible on international Moonshot");
                Check(moon.LastKey == "moon-secret" && deep.LastKey == "deep-secret" && moonVault.Secret.International &&
                    !File.ReadAllText(path).Contains("secret") && HasText(km, "現金 3.00") && HasText(km, "代金券 46.59"), "isolated credentials and two-decimal component balances");
                deep.Reply = () => TestTransport.Response(200, "{\"is_available\":true,\"balance_infos\":[{\"currency\":\"USD\",\"total_balance\":\"0.0031\",\"granted_balance\":\"0\",\"topped_up_balance\":\"0.0031\"}]}");
                Btn(form,"重新整理").PerformClick();
                Until(() => HasText(ds,"美元已隱藏") && !Descendants(ds).OfType<QuotaDial>().Any(), "hiding the only currency never fabricates a zero CNY balance");
                var usd = Btn(ds,"⋯").ContextMenuStrip.Items.OfType<ToolStripMenuItem>().Single(m => m.Text == "顯示美元餘額");
                int calls = deep.Calls; usd.PerformClick();
                Check(usd.Checked && HasText(ds, "0.00") && HasText(ds, "USD 可用餘額") && deep.Calls == calls, "card menu reveals cached USD immediately without an extra API call");
                usd.PerformClick(); deep.Reply = () => TestTransport.Response(200, Good);
                var refresh = Btn(form,"重新整理"); refresh.PerformClick();
                Until(() => refresh.Enabled && HasText(ds,"11.50"), "all pending refreshes complete before measuring dialog cancellation");
                string before = File.ReadAllText(path);
                InDialog<DisplayForm>(() => Btn(form, "顯示設定").PerformClick(), d =>
                {
                    var list = DisplayList(d); var item = list.Items[Services.Codex]; var target = list.Items[Services.Kimi];
                    int destination = target.Index;
                    var from = item.GetBounds(ItemBoundsPortion.Label); var to = target.GetBounds(ItemBoundsPortion.Label);
                    foreach (string method in new[] { "OnMouseDown", "OnMouseMove", "OnMouseUp" })
                    {
                        var box = method == "OnMouseDown" ? from : to;
                        typeof(Control).GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                            .Invoke(list, new object[] { new MouseEventArgs(MouseButtons.Left, 1, box.X + 8, box.Top + box.Height / 2, 0) });
                    }
                    Check(item.Index == destination && item.Checked, "dragging between list rows moves the selected card and preserves the checkbox");
                    item.Checked = false; Btn(d, "取消").PerformClick();
                });
                Check(before == File.ReadAllText(path), "cancel leaves original display and cache intact");
                InDialog<DisplayForm>(() => Btn(form, "顯示設定").PerformClick(), d =>
                {
                    var list = DisplayList(d);
                    foreach (ListViewItem row in list.Items) Check(row.SubItems[1].Text == Services.Frequency(row.Name), "actual update interval is shown for each card");
                    list.Items[Services.Gemini].Checked = true; list.Items[Services.Codex].Checked = false;
                    var k = list.Items[Services.Kimi]; k.Selected = true; k.Focused = true; list.Focus(); Application.DoEvents();
                    for (int n = k.Index; n > 0; n--) Btn(d,"上移").PerformClick();
                    ((CheckBox)d.Controls.Find("ShowUsd", true).Single()).Checked = true; Btn(d,"套用").PerformClick();
                });
                string[] ordered = { Services.Kimi, Services.DeepSeek, Services.Gemini, Services.Antigravity };
                Check(VisibleCards(form).SequenceEqual(ordered) && HasText(cards[Services.Gemini], "99.99%") &&
                    HasText(ds, "USD 可用餘額") && HasText(ds, "0.00") && cards[Services.Gemini].Parent == cards[Services.Antigravity].Parent,
                    "saved selection, free order, grouped Google cards and restored USD are rendered immediately");
                Check(store.Load().DeepSeek.Balances[0].Total == "0.0031" && store.Load().Manual[Services.Gemini].Rows[0].Amount == 99.994m,
                    "rounding and hiding leave source precision intact");
                var last = store.Load().Kimi;
                moon.ExpectedUrl = ChinaBalance; moon.Reply = () => TestTransport.Response(401, "");
                InDialog<KeyEditor>(() => Btn(km, "管理連線").PerformClick(), d =>
                {
                    var select = Descendants(d).OfType<ComboBox>().Single(); Check(select.SelectedIndex == 1, "verified key remembers its platform");
                    select.SelectedIndex = 0; Descendants(d).OfType<TextBox>().Single().Text = "wrong-region"; Btn(d,"驗證並連接").PerformClick();
                });
                Until(() => HasText(km, "新連線未儲存") && HasText(km,"49.59"), "failed region switch retains original account and balance");
                Check(moonVault.Secret.Key == "moon-secret" && moonVault.Secret.International && store.Load().Kimi.CheckedUtc == last.CheckedUtc,
                    "rejected candidate does not persist or redate old balance");
                moon.ExpectedUrl = GlobalBalance; moon.Reply = () => TestTransport.Response(200, MoonshotGood);
            }
            using (var icon = LoadIcon())
            using (var form = TestDashboard(store, deepVault, new BalanceApi(deep), icon, null, moonVault, moon))
            {
                form.Show(); Application.DoEvents();
                Check(VisibleCards(form).First() == Services.Kimi && !VisibleCards(form).Contains(Services.Codex) && moon.LastKey == "moon-secret",
                    "restart restores saved order, selection and Moonshot endpoint");
                InDialog<DisplayForm>(() => Btn(form, "顯示設定").PerformClick(), d =>
                {
                    foreach (ListViewItem item in DisplayList(d).Items) item.Checked = false;
                    Btn(d,"套用").PerformClick();
                });
                Check(!VisibleCards(form).Any() && HasText(form, "目前沒有顯示卡片") && Btn(form, "顯示設定").Visible, "an empty layout can be reversed");
                int dCalls = deep.Calls, kCalls = moon.Calls; Btn(form,"重新整理").PerformClick();
                Until(() => deep.Calls == dCalls+1 && moon.Calls == kCalls+1, "existing API connections refresh independently of card visibility");
                InDialog<DisplayForm>(() => Btn(form, "顯示設定").PerformClick(), d =>
                {
                    DisplayList(d).Items[Services.Kimi].Checked = true;
                    Btn(d,"套用").PerformClick();
                });
                var kimiCard = Descendants(form).OfType<ServiceCard>().Single(c => c.Name == Services.Kimi);
                InDialog<KeyEditor>(() => Btn(kimiCard,"管理連線").PerformClick(), d => d.DialogResult = DialogResult.Abort);
                Check(moonVault.Secret == null && store.Load().Kimi == null && deepVault.Secret.Key == "deep-secret" && store.Load().DeepSeek != null,
                    "disconnecting Kimi affects only Kimi");
            }
        }
    }
}
