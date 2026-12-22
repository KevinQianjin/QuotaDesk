using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Threading.Tasks;

namespace QuotaDesk
{
    [DataContract]
    internal sealed class BalanceResponse
    {
        [DataMember(Name = "is_available", IsRequired = true)] public bool Available { get; set; }
        [DataMember(Name = "balance_infos", IsRequired = true)] public List<Money> Balances { get; set; }
    }

    internal sealed class BalanceError : Exception
    {
        public DateTime? RetryUtc { get; private set; }
        public int Status { get; private set; }
        public BalanceError(string message, DateTime? retry = null,int status=0) : base(message) { RetryUtc = retry; Status=status; }
    }

    [DataContract]
    internal sealed class MoonshotResponse
    {
        [DataMember(Name = "code", IsRequired = true)] public int Code { get; set; }
        [DataMember(Name = "status", IsRequired = true)] public bool Success { get; set; }
        [DataMember(Name = "data", IsRequired = true)] public Amounts Data { get; set; }

        [DataContract]
        internal sealed class Amounts
        {
            [DataMember(Name = "available_balance", IsRequired = true)] public decimal? Available { get; set; }
            [DataMember(Name = "cash_balance", IsRequired = true)] public decimal? Cash { get; set; }
            [DataMember(Name = "voucher_balance", IsRequired = true)] public decimal? Voucher { get; set; }
        }
    }

    internal sealed class BalanceApi : IDisposable
    {
        private readonly HttpClient client;
        private static readonly Uri Endpoint = new Uri("https://api.deepseek.com/user/balance");
        private readonly bool kimi;

        public BalanceApi(HttpMessageHandler transport = null, string service = Services.DeepSeek)
        {
            if (service != Services.DeepSeek && service != Services.Kimi) throw new ArgumentException("未知餘額服務。");
            kimi = service == Services.Kimi;
            client = new HttpClient(transport ?? new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
                { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 65536 };
        }

        internal static void Validate(List<Money> balances)
        {
            if (balances == null || balances.Count == 0 || balances.Any(m => m == null || m.Currency == null ||
                m.Currency.Length != 3 || m.Currency.Any(c => c < 'A' || c > 'Z') ||
                !IsMoney(m.Total) || !IsMoney(m.Granted) || !IsMoney(m.ToppedUp)))
                throw new InvalidDataException("官方回應缺少完整的餘額資料。");
        }

        private static bool IsMoney(string s)
        {
            decimal parsed;
            return s != null && s.Length <= 40 && decimal.TryParse(s,
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out parsed);
        }

        private static BalanceSnapshot ParseMoonshot(Stream json, bool international)
        {
            var parsed = (MoonshotResponse)new DataContractJsonSerializer(typeof(MoonshotResponse)).ReadObject(json);
            if (parsed == null || !parsed.Success || parsed.Code != 0) throw new BalanceError("Moonshot 回報查詢失敗。");
            var d = parsed.Data;
            if (d == null || !d.Available.HasValue || !d.Cash.HasValue || !d.Voucher.HasValue || d.Voucher < 0)
                throw new InvalidDataException();
            var money = new Money { Currency = international ? "USD" : "CNY", Total = d.Available.Value.ToString(CultureInfo.InvariantCulture),
                ToppedUp = d.Cash.Value.ToString(CultureInfo.InvariantCulture), Granted = d.Voucher.Value.ToString(CultureInfo.InvariantCulture) };
            return new BalanceSnapshot { Available = d.Available > 0, Balances = new List<Money> { money } };
        }

#if LIQUID
        [DataContract] private sealed class Catalog {
            [DataMember(Name="data",IsRequired=true)] public Model[] Items=null;
        }
        [DataContract] private sealed class Model {
            [DataMember(Name="id",IsRequired=true)] public string Id=null;
        }
        internal async Task<string[]> ModelsAsync(string key,CancellationToken cancel)
        {
            if(kimi)throw new InvalidOperationException();
            using(var request=new HttpRequestMessage(HttpMethod.Get,"https://api.deepseek.com/models")){
                request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key);
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                using(var response=await client.SendAsync(request,cancel).ConfigureAwait(false)){
                    ValidateResponse(response);
                    using(var body=await response.Content.ReadAsStreamAsync().ConfigureAwait(false)){
                        var catalog=(Catalog)new DataContractJsonSerializer(typeof(Catalog)).ReadObject(body);
                        if(catalog==null || catalog.Items==null || catalog.Items.Length>512 ||
                            catalog.Items.Any(x=>x==null || !InspectorHook.ValidModel(x.Id) || x.Id==key))throw new InvalidDataException();
                        return catalog.Items.Select(x=>x.Id).Distinct().OrderBy(x=>x,StringComparer.Ordinal).ToArray();
                    }
                }
            }
        }
#endif
        public async Task<BalanceSnapshot> ReadAsync(string key, string connectionId, CancellationToken cancel, bool international = false)
        {
            Uri endpoint = kimi ? new Uri(international ? "https://api.moonshot.ai/v1/users/me/balance" : "https://api.moonshot.cn/v1/users/me/balance") : Endpoint;
            using (var request = new HttpRequestMessage(HttpMethod.Get, endpoint))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                using (var response = await client.SendAsync(request, cancel).ConfigureAwait(false))
                {
                    ValidateResponse(response);
                    try
                    {
                        using (Stream json = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        {
                            BalanceSnapshot result;
                            if (kimi) result = ParseMoonshot(json, international);
                            else
                            {
                                var parsed = (BalanceResponse)new DataContractJsonSerializer(typeof(BalanceResponse)).ReadObject(json);
                                if (parsed == null) throw new InvalidDataException();
                                result = new BalanceSnapshot { Available = parsed.Available, Balances = parsed.Balances };
                            }
                            Validate(result.Balances); result.ConnectionId = connectionId; result.CheckedUtc = DateTime.UtcNow;
                            return result;
                        }
                    }
                    catch (SerializationException) { throw new BalanceError("官方回應格式無法識別。"); }
                    catch (InvalidDataException) { throw new BalanceError("官方回應缺少完整的餘額資料。"); }
                }
            }
        }

        private void ValidateResponse(HttpResponseMessage response)
        {
            int code = (int)response.StatusCode;
            if (code == 401 || code == 403) throw new BalanceError(kimi ? "請確認金鑰有效，且屬於所選的 Moonshot 平台。" : "金鑰無效或沒有查詢權限。",null,code);
            if (code == 429 || (code == 503 && response.Headers.RetryAfter != null))
            {
                var hint = response.Headers.RetryAfter;
                var now = DateTime.UtcNow;
                DateTime retry = now.AddMinutes(Services.ApiMinutes);
                if (hint != null && hint.Date.HasValue && hint.Date.Value.UtcDateTime > retry) retry = hint.Date.Value.UtcDateTime;
                if (hint != null && hint.Delta.HasValue && hint.Delta.Value > retry - now)
                    retry = hint.Delta.Value >= DateTime.MaxValue - now ? DateTime.MaxValue.AddDays(-1) : now + hint.Delta.Value;
                throw new BalanceError("服務要求稍後重試，可於 " + LocalTime.Display(retry) + " 再更新。", retry,code);
            }
            if (response.StatusCode != HttpStatusCode.OK)
                throw new BalanceError("餘額查詢失敗（HTTP " + code + "）。",null,code);
        }

        public void Dispose() { client.Dispose(); }
    }
}
