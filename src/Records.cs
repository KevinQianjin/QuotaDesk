using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace QuotaDesk
{
    internal static class Services
    {
        public const string Codex = "Codex";
        public const string Gemini = "Gemini";
        public const string Antigravity = "Antigravity";
        public const string DeepSeek = "DeepSeek";
        public const string Kimi = "Kimi";
        public const string Other = "AntigravityOther";
        public static readonly string[] DefaultOrder = { Codex, DeepSeek, Gemini, Antigravity, Kimi, Other };
        public const int ApiMinutes = 5, CodexSeconds = 10, AntigravitySeconds = 3;
        public const string CodexUrl = "https://chatgpt.com/codex/settings/usage";
        public const string GeminiUrl = "https://gemini.google.com/";
        public const string AntigravityUrl = "https://antigravity.google/docs/cli/commands/usage";
        public const string KeysUrl = "https://platform.deepseek.com/api_keys";

        public static string Caption(string service)
        {
            switch (service)
            {
                case Gemini: return Loc.T("Gemini 聊天版");
                case Antigravity: return "Antigravity · Gemini";
                case Other: return Loc.T("Antigravity · 其他模型");
                case Kimi: return "Kimi · Moonshot API";
                default: return service;
            }
        }

        public static string Frequency(string service)
        {
            switch (service)
            {
                case Codex: return Loc.T("新回報自動更新 · 每 ") + CodexSeconds + Loc.T(" 秒補查");
                case Antigravity: return Loc.T("每 ") + AntigravitySeconds + Loc.T(" 秒讀取 CLI 最新回報");
                case Kimi: case DeepSeek: return Loc.T("每 ") + ApiMinutes + Loc.T(" 分鐘查詢官方 API");
                default: return Loc.T("儲存手動記錄時更新");
            }
        }

        public static string RefreshCondition(string service)
        {
            switch (service)
            {
                case Codex:
                    return Loc.T("啟用本機同步後，Codex 一寫入額度回報，總覽與浮窗就會更新。每 ") + CodexSeconds + Loc.T(" 秒也會補查本機記錄。閒置時可在卡片上按右鍵選「立即查詢帳戶額度」，透過已登入 ChatGPT 的官方 CLI 查詢。");
                case Antigravity:
                    return Loc.T("啟用「CLI 同步」後，面板每 ") + AntigravitySeconds + Loc.T(" 秒或按「重新整理」時讀取本機回報。新數值來自已登入的 Windows 版 Antigravity CLI。可在 CLI 輸入 /usage 查看額度，按 Esc 回到提示列，讓狀態列送出回報。");
                case DeepSeek:
                case Kimi:
                    return Loc.T("連接並驗證") + (service == Kimi ? Loc.T("所選地區的 Moonshot") : " DeepSeek") + Loc.T(" API 金鑰後，啟動面板、按「重新整理」及每 ") + ApiMinutes + Loc.T(" 分鐘會查詢官方餘額。成功即更新金額和時間。若服務要求稍後再試，卡片會顯示可重試的時間。");
                default:
                    return Loc.T("在卡片按「記錄額度」或「編輯記錄」並儲存後更新。重設時間由你填寫，到時會等候下一筆記錄。");
            }
        }

        public static string Url(string service, bool international = false)
        {
            switch (service)
            {
                case Codex: return CodexUrl;
                case Gemini: return GeminiUrl;
                case Antigravity: return AntigravityUrl;
                case DeepSeek: return KeysUrl;
                case Kimi: return international ? "https://platform.kimi.ai/console/api-keys" : "https://platform.kimi.com/console/api-keys";
                default: throw new ArgumentException("未知服務。");
            }
        }

        public static string Hint(string service)
        {
            switch (service)
            {
                case Codex: return Loc.T("在官方用量頁或 Codex 的 /status 查看剩餘額度。");
                case Gemini: return Loc.T("在 Gemini 聊天版開啟「設定 → 用量限制」。");
                case Antigravity: return Loc.T("在 Antigravity 輸入 /usage，或查看模型設定。");
                default: return Loc.T("連接 API 金鑰後，每 5 分鐘自動查詢餘額。");
            }
        }
    }

    [DataContract]
    internal sealed class DisplayOptions
    {
        [DataMember] public List<string> Order;
        [DataMember] public List<string> Hidden;
        [DataMember] public bool ShowDeepSeekUsd;
#if LIQUID
        [DataMember(EmitDefaultValue=false)] public string GlassFinish;
        [DataMember(EmitDefaultValue=false)] public int? WidgetSize;
        [DataMember(EmitDefaultValue=false)] public bool WidgetVertical, WidgetFade, WidgetThrough, WidgetNoHover, WidgetNoBlur;
#endif
        [DataMember(EmitDefaultValue = false)] public int? LowPercent;
        [DataMember(EmitDefaultValue = false)] public decimal ReferenceCny;
        [DataMember(EmitDefaultValue = false)] public decimal ReferenceUsd;
        [DataMember(EmitDefaultValue = false)] public decimal LowCny;
        [DataMember(EmitDefaultValue = false)] public decimal LowUsd;
        [DataMember(EmitDefaultValue = false)] public string Theme;
        [DataMember(EmitDefaultValue = false)] public string Typeface;
        [DataMember(EmitDefaultValue = false)] public string Language;
        [DataMember(EmitDefaultValue = false)] public bool Floating;
        [DataMember(EmitDefaultValue = false)] public string FloatPlacement;
        [DataMember(EmitDefaultValue = false)] public List<string> ClockServices;
        [DataMember(EmitDefaultValue = false)] public string FloatTheme;
        [DataMember(EmitDefaultValue = false)] public Scholar? FloatCharacter;
        [DataMember(EmitDefaultValue = false)] public TheatreMode? FloatMode;
        [DataMember(EmitDefaultValue = false)] public bool? FloatTalk;
        internal TheatreMode FloatingMode { get { return FloatMode ?? TheatreMode.Animated; } }
        [DataMember(EmitDefaultValue = false)] public int? FloatTransparency;
        [DataMember(EmitDefaultValue = false)] public int? FloatX;
        [DataMember(EmitDefaultValue = false)] public int? FloatY;
        [DataMember(EmitDefaultValue = false)] public bool? Motion;
        [DataMember(EmitDefaultValue=false)] public bool? Glass;
        [DataMember(EmitDefaultValue = false)] public TheatreMode Theatre;
        [DataMember(EmitDefaultValue = false)] public Scholar Character;
        [DataMember(EmitDefaultValue = false)]
        public bool? Ask, Diagnostics, Replay;
        [DataMember(EmitDefaultValue = false)]
        public bool FocusMode, Duets;
        [DataMember(EmitDefaultValue = false)]
        public Scholar? DuetFirst, DuetSecond;
        internal bool CanAsk
        {
            get
            {
                return Ask ?? true;
            }
        }

        internal bool CanDiagnose
        {
            get
            {
                return Diagnostics ?? true;
            }
        }

        internal bool CanReplay
        {
            get
            {
                return Replay ?? true;
            }
        }

        internal Scholar FirstActor
        {
            get
            {
                return DuetFirst ?? Scholar.Oppenheimer;
            }
        }

        internal Scholar SecondActor
        {
            get
            {
                return DuetSecond ?? (FirstActor == Scholar.Turing ? Scholar.Oppenheimer : Scholar.Turing);
            }
        }
        [DataMember(EmitDefaultValue = false)] public Dictionary<string, Scholar> Characters;
        public Dictionary<QuotaTarget, Scholar> QuotaCharacters;
        [DataContract]
        private sealed class AssignedCharacter
        {
            [DataMember] public QuotaTarget Target;
            [DataMember] public Scholar Character;
        }
        [DataMember(Name = "QuotaCharacters", EmitDefaultValue = false)]
        private List<AssignedCharacter> SavedQuotaCharacters
        {
            get { return QuotaCharacters == null || QuotaCharacters.Count == 0 ? null :
                QuotaCharacters.Select(p => new AssignedCharacter { Target = p.Key, Character = p.Value }).ToList(); }
            set
            {
                QuotaCharacters = null;
                if (value == null) return;
                QuotaCharacters = new Dictionary<QuotaTarget, Scholar>();
                foreach (var item in value)
                    if (item != null && item.Target != null && item.Target.Valid && Enum.IsDefined(typeof(Scholar), item.Character))
                        QuotaCharacters[item.Target] = item.Character;
            }
        }
        [DataMember(EmitDefaultValue = false)] public int? HighPercent;
        [DataMember(EmitDefaultValue = false)] public decimal HighCny;
        [DataMember(EmitDefaultValue = false)] public decimal HighUsd;
        internal const decimal MaxMoneyThreshold = 999999999.99m;
        internal const string ClockPlacement = "clock", DockPlacement = "dock";
        internal bool AtClock { get { return Floating && FloatPlacement == ClockPlacement; } }
        internal IEnumerable<string> ClockIds
        {
            get { return Order.Where(id => ClockServices == null ? !Hidden.Contains(id) : ClockServices.Contains(id)); }
        }
        public int PercentThreshold { get { return LowPercent ?? 20; } }
        public int HighPercentThreshold { get { return HighPercent ?? (PercentThreshold == 100 ? 0 : Math.Max(70, PercentThreshold + 1)); } }
        public Scholar CharacterFor(string service)
        {
            Scholar selected;
            return service != null && Characters != null && Characters.TryGetValue(service, out selected) ? selected : Character;
        }
        public Scholar CharacterForQuota(QuotaTarget target)
        {
            Scholar selected;
            return QuotaCharacters != null && QuotaCharacters.TryGetValue(target, out selected) ? selected : CharacterFor(target.Service);
        }
        public bool GlassEnabled {get{return Glass??true;}}
        public bool MotionEnabled { get { return Motion ?? true; } }
        public int Transparency { get { return Math.Max(0, Math.Min(100, FloatTransparency ?? 12)); } }

        public DisplayOptions Copy()
        {
            return new DisplayOptions { Order = new List<string>(Order), Hidden = new List<string>(Hidden), ShowDeepSeekUsd = ShowDeepSeekUsd,
                ReferenceCny = ReferenceCny, ReferenceUsd = ReferenceUsd,
                LowPercent = LowPercent, LowCny = LowCny, LowUsd = LowUsd, Theme = Theme, Typeface = Typeface, Language = Language,
                HighPercent = HighPercent, HighCny = HighCny, HighUsd = HighUsd, Theatre = Theatre, Character = Character,
                Ask = Ask,
                Diagnostics = Diagnostics,
                Replay = Replay,
                FocusMode = FocusMode,
                Duets = Duets,
                DuetFirst = DuetFirst,
                DuetSecond = DuetSecond,
                Characters = Characters == null ? null : new Dictionary<string, Scholar>(Characters),
                QuotaCharacters = QuotaCharacters == null ? null : new Dictionary<QuotaTarget, Scholar>(QuotaCharacters),
                Floating = Floating, FloatPlacement = FloatPlacement, ClockServices = ClockServices == null ? null : new List<string>(ClockServices),
#if LIQUID
                GlassFinish=GlassFinish,WidgetSize=WidgetSize,WidgetVertical=WidgetVertical,WidgetFade=WidgetFade,WidgetNoBlur=WidgetNoBlur,
                WidgetThrough=WidgetThrough,WidgetNoHover=WidgetNoHover,
#endif
                FloatTheme = FloatTheme, FloatCharacter = FloatCharacter, FloatMode = FloatMode, FloatTalk = FloatTalk, FloatTransparency = FloatTransparency, FloatX = FloatX, FloatY = FloatY, Motion = Motion, Glass=Glass };
        }

        internal bool IsLow(string unit, decimal? remaining)
        {
            if (!remaining.HasValue) return false;
            decimal limit;
            switch (unit)
            {
                case "%": limit = PercentThreshold; break;
                case "CNY": limit = LowCny; break;
                case "USD": limit = LowUsd; break;
                default: return false;
            }
            return limit > 0 && remaining.Value <= limit;
        }

        public static DisplayOptions Defaults(bool hasOther)
        {
            var hidden = new List<string> { Services.Gemini };
            if (!hasOther) hidden.Add(Services.Other);
            return new DisplayOptions { Order = Services.DefaultOrder.ToList(), Hidden = hidden };
        }

        internal void Normalize()
        {
            var known = Services.DefaultOrder;
            Order = (Order ?? new List<string>()).Where(known.Contains).Concat(known).Distinct().ToList();
            Hidden = (Hidden ?? new List<string> { Services.Gemini, Services.Other }).Where(known.Contains).Distinct().ToList();
            if (LowPercent < 0 || LowPercent > 100) LowPercent = null;
            if (ReferenceCny < 0 || ReferenceCny > MaxMoneyThreshold) ReferenceCny = 0;
            if (ReferenceUsd < 0 || ReferenceUsd > MaxMoneyThreshold) ReferenceUsd = 0;
            if (LowCny < 0 || LowCny > MaxMoneyThreshold) LowCny = 0;
            if (LowUsd < 0 || LowUsd > MaxMoneyThreshold) LowUsd = 0;
            if (HighPercent < 0 || HighPercent > 100 || (HighPercent > 0 && HighPercent <= PercentThreshold)) HighPercent = null;
            if (HighCny <= LowCny || HighCny > MaxMoneyThreshold) HighCny = 0;
            if (HighUsd <= LowUsd || HighUsd > MaxMoneyThreshold) HighUsd = 0;
            if (!Enum.IsDefined(typeof(TheatreMode), Theatre)) Theatre = TheatreMode.Off;
            if (!Enum.IsDefined(typeof(Scholar), Character)) Character = Scholar.Einstein;
            if (DuetFirst.HasValue && !Enum.IsDefined(typeof(Scholar), DuetFirst.Value))
                DuetFirst = null;
            if (DuetSecond.HasValue && (!Enum.IsDefined(typeof(Scholar), DuetSecond.Value) || DuetSecond == FirstActor))
                DuetSecond = null;
            if (Characters != null)
                Characters = Characters.Where(p => known.Contains(p.Key) && Enum.IsDefined(typeof(Scholar), p.Value))
                    .ToDictionary(p => p.Key, p => p.Value);
            if (QuotaCharacters != null)
                QuotaCharacters = QuotaCharacters.Where(p => p.Key.Valid && Enum.IsDefined(typeof(Scholar), p.Value))
                    .ToDictionary(p => p.Key, p => p.Value);
            Typeface = InterfaceTypeface.Find(Typeface).Key;
            if (Language != "zh-TW") Language = null;
            if (Theme != "light" && Theme != "dark") Theme = null;
            if (FloatMode.HasValue && !Enum.IsDefined(typeof(TheatreMode), FloatMode.Value)) FloatMode = null;
            if (FloatCharacter.HasValue && !Enum.IsDefined(typeof(Scholar), FloatCharacter.Value)) FloatCharacter = null;
            if (FloatTheme != "light" && FloatTheme != "dark") FloatTheme = null;
            if (FloatPlacement != ClockPlacement && FloatPlacement != DockPlacement) FloatPlacement = null;
            if (ClockServices != null) ClockServices = ClockServices.Where(known.Contains).Distinct().ToList();
            if (FloatTransparency < 0 || FloatTransparency > 100) FloatTransparency = null;
        }
    }

    internal static class LocalTime
    {
        internal static string Age(DateTime stamp, DateTime now)
        {
            TimeSpan elapsed = now - stamp;
            if (elapsed.TotalMinutes < -1) return Loc.T("時間超前");
            if (elapsed.TotalMinutes < 1) return Loc.T("剛剛");
            if (elapsed.TotalHours < 1) return (int)elapsed.TotalMinutes + Loc.T(" 分鐘前");
            if (elapsed.TotalDays < 1) return (int)elapsed.TotalHours + Loc.T(" 小時前");
            return elapsed.Days + Loc.T(" 天前");
        }

        internal static string Remaining(DateTime end, DateTime now)
        {
            var minutes = (long)Math.Ceiling((end - now).TotalMinutes);
            if (minutes <= 0) return Loc.T("已到重設時間");
            if (minutes < 60) return minutes + Loc.T(" 分鐘");
            long hours = minutes / 60;
            if (hours < 24) return hours + Loc.T(" 小時") + (minutes % 60 == 0 ? "" : " " + (minutes % 60) + Loc.T(" 分"));
            return (hours / 24) + Loc.T(" 天") + (hours % 24 == 0 ? "" : " " + (hours % 24) + Loc.T(" 小時"));
        }

        public static string Display(DateTime utc)
        {
            return utc.ToLocalTime().ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture);
        }

        public static DateTime ToUtc(DateTime displayed)
        {
            var local = new DateTime(displayed.Year, displayed.Month, displayed.Day, displayed.Hour, displayed.Minute, 0);
            if (TimeZoneInfo.Local.IsInvalidTime(local))
                throw new ArgumentException("這個本機時間因日光節約時間調整而不存在。");
            return TimeZoneInfo.ConvertTimeToUtc(local, TimeZoneInfo.Local);
        }
    }

    [DataContract]
    internal sealed class Money
    {
        [DataMember(Name = "currency", IsRequired = true)] public string Currency { get; set; }
        [DataMember(Name = "total_balance", IsRequired = true)] public string Total { get; set; }
        [DataMember(Name = "granted_balance", IsRequired = true)] public string Granted { get; set; }
        [DataMember(Name = "topped_up_balance", IsRequired = true)] public string ToppedUp { get; set; }
    }

    [DataContract]
    internal sealed class BalanceSnapshot
    {
        [DataMember] public string ConnectionId;
        [DataMember] public DateTime CheckedUtc;
        [DataMember] public bool Available;
        [DataMember] public List<Money> Balances;
    }

    [DataContract]
    internal sealed class Records
    {
        [DataMember(IsRequired = true)] public int Version = 1;
        [DataMember(IsRequired = true)] public Dictionary<string, ManualSnapshot> Manual = new Dictionary<string, ManualSnapshot>();
        [DataMember] public BalanceSnapshot DeepSeek;
        [DataMember(EmitDefaultValue = false)] public BalanceSnapshot Kimi;
        [DataMember(EmitDefaultValue = false)] public DisplayOptions Display;
        [DataMember(EmitDefaultValue = false)] public string CodexFolder;
        [DataMember(EmitDefaultValue = false)] public ManualSnapshot CodexSample;
        [DataMember(EmitDefaultValue = false)] public bool CodexAccountReport;
        [DataMember(EmitDefaultValue = false)] public string CodexCliPath;

        public Records Copy()
        {
            return new Records { Manual = new Dictionary<string, ManualSnapshot>(Manual), DeepSeek = DeepSeek, Kimi = Kimi, Display = Display,
                CodexFolder = CodexFolder, CodexSample = CodexSample, CodexAccountReport = CodexAccountReport, CodexCliPath = CodexCliPath };
        }
    }

    internal sealed class RecordStore
    {
        private readonly string path;
        public RecordStore(string path) { this.path = path; }
        internal string Sidecar(string suffix)
        {
            return Path.ChangeExtension(path, suffix);
        }
        public string DirectoryPath { get { return Path.GetDirectoryName(path); } }
        internal string FilePath {get{return path;}}

        private static DataContractJsonSerializer Serializer()
        {
            return new DataContractJsonSerializer(typeof(Records), new DataContractJsonSerializerSettings
            {
                UseSimpleDictionaryFormat = true,
                DateTimeFormat = new DateTimeFormat("o", CultureInfo.InvariantCulture) { DateTimeStyles = DateTimeStyles.RoundtripKind }
            });
        }

        public Records Load()
        {
            if (!File.Exists(path)) return new Records();
            using (FileStream input = File.OpenRead(path))
            {
                Records state = (Records)Serializer().ReadObject(input);
                if (state == null || state.Version != 1 || state.Manual == null)
                    throw new InvalidDataException("不支援的記錄格式。");
                foreach (var item in state.Manual)
                {
                    if (item.Value == null || item.Value.Rows == null || item.Value.Rows.Exists(
                        r => r == null || string.IsNullOrWhiteSpace(r.Name) || Array.IndexOf(QuotaRow.Units, r.Unit) < 0))
                        throw new InvalidDataException("手動記錄不完整。");
                }
                if (state.DeepSeek != null) BalanceApi.Validate(state.DeepSeek.Balances);
                if (state.Kimi != null) BalanceApi.Validate(state.Kimi.Balances);
                if (state.Display != null) state.Display.Normalize();
                if (state.CodexSample != null && ((!state.CodexAccountReport && string.IsNullOrWhiteSpace(state.CodexFolder)) ||
                    state.CodexSample.Rows == null || state.CodexSample.Rows.Exists(r => r == null || r.Unit != "%" ||
                    !r.Amount.HasValue || r.Amount < 0 || r.Amount > 100))) state.CodexSample = null;
                return state;
            }
        }

        public void Save(Records state)
        {
            LocalFiles.Write(path, output => Serializer().WriteObject(output, state));
        }
    }
}
