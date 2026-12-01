using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.Serialization;

namespace QuotaDesk
{
    [DataContract]
    internal sealed class QuotaRow
    {
        [DataMember] public string Name;
        [DataMember] public decimal? Amount;
        [DataMember] public string Unit;
        [DataMember] public DateTime? ResetUtc;
        [DataMember(EmitDefaultValue = false)] public string Family;

        public bool IsGemini()
        {
            return Family == "gemini" || (Family == null && Name != null && Name.IndexOf("gemini", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        public static readonly string[] Units = { "%", "次", "tokens", "點" };

        public static QuotaRow FromInput(string name, string amount, string unit, DateTime? reset)
        {
            name = (name ?? "").Trim();
            amount = (amount ?? "").Trim();
            if (amount.Length == 0 && !reset.HasValue) return null;
            if (name.Length == 0 || name.Length > 80)
                throw new ArgumentException("請填寫 1 至 80 個字的時段或模型名稱。");
            if (Array.IndexOf(Units, unit) < 0) throw new ArgumentException("請選擇單位。");
            decimal? value = null;
            if (amount.Length != 0)
            {
                decimal n;
                if (!decimal.TryParse(amount, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out n) || n < 0)
                    throw new ArgumentException("剩餘額度應為零或正數，小數請使用小數點。");
                if (unit == "%" && n > 100) throw new ArgumentException("剩餘百分比須介於 0 和 100。");
                if ((unit == "次" || unit == "tokens") && decimal.Truncate(n) != n)
                    throw new ArgumentException("次數和 tokens 請填整數。");
                value = n;
            }
            return new QuotaRow { Name = name, Amount = value, Unit = unit, ResetUtc = reset };
        }
    }

    [DataContract]
    internal sealed class ManualSnapshot
    {
        [DataMember(IsRequired = true)] public DateTime RecordedUtc;
        [DataMember(IsRequired = true)] public List<QuotaRow> Rows;
    }
}
