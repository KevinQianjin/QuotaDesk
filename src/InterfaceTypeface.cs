using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;

namespace QuotaDesk
{
    internal enum TextRole
    {
        Body,
        Small,
        Bold,
        Heading,
        Large,
        Title,
        Number,
        SmallerNumber
    }

    internal sealed class InterfaceTypeface
    {
        internal readonly string Key;
        private readonly string label;
        private readonly string[] aliases;
        private readonly Dictionary<TextRole, Font> sizes = new Dictionary<TextRole, Font>();
        private static readonly Lazy<Dictionary<string, string>> installed =
            new Lazy<Dictionary<string, string>>(InstalledNames);
        private static readonly InterfaceTypeface[] choices =
        {
            new InterfaceTypeface(null, "QuotaDesk 預設"),
            new InterfaceTypeface("system", "Windows 系統字體"),
            new InterfaceTypeface("Microsoft JhengHei", "微軟正黑體", "Microsoft JhengHei", "微軟正黑體"),
            new InterfaceTypeface("PMingLiU", "新細明體", "PMingLiU", "新細明體"),
            new InterfaceTypeface("DFKai-SB", "標楷體", "DFKai-SB", "標楷體"),
            new InterfaceTypeface("Segoe UI", "Segoe UI", "Segoe UI"),
            new InterfaceTypeface("Arial", "Arial", "Arial"),
            new InterfaceTypeface("Noto Sans TC", "思源黑體", "Noto Sans TC", "Noto Sans CJK TC", "Source Han Sans TC", "思源黑體"),
            new InterfaceTypeface("Noto Serif TC", "思源宋體", "Noto Serif TC", "Noto Serif CJK TC", "Source Han Serif TC", "思源宋體")
        };

        internal static InterfaceTypeface Current { get; private set; }

        static InterfaceTypeface()
        {
            Current = choices[0];
        }

        private InterfaceTypeface(string key, string label, params string[] aliases)
        {
            Key = key;
            this.label = label;
            this.aliases = aliases;
        }

        private static Dictionary<string, string> InstalledNames()
        {
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (var fonts = new InstalledFontCollection())
                    foreach (var family in fonts.Families)
                        using (family)
                        {
                            string local = family.Name;
                            if (string.IsNullOrEmpty(local))
                                continue;
                            names[local] = local;
                            AddLocalizedName(names, family, local, 0x409);
                            AddLocalizedName(names, family, local, 0x404);
                        }
            }
            catch (ArgumentException)
            {
            }
            catch (ExternalException)
            {
            }

            return names;
        }

        private static void AddLocalizedName(Dictionary<string, string> names, FontFamily family, string local, int language)
        {
            try
            {
                string alias = family.GetName(language);
                if (!string.IsNullOrEmpty(alias))
                    names[alias] = local;
            }
            catch (ArgumentException)
            {
            } // Some installed families lack a localized name.
        }

        private string FamilyName
        {
            get
            {
                if (Key == "system")
                    return SystemFonts.MessageBoxFont.FontFamily.Name;
                foreach (var alias in aliases)
                {
                    string name;
                    if (installed.Value.TryGetValue(alias, out name))
                        return name;
                }

                return null;
            }
        }

        internal bool Available
        {
            get
            {
                return Key == null || FamilyName != null;
            }
        }

        internal static InterfaceTypeface Find(string key)
        {
            return choices.FirstOrDefault(c => c.Key == key) ?? choices[0];
        }

        internal static InterfaceTypeface[] ForPicker(string saved)
        {
            return choices.Where(c => c.Available || c.Key == saved).ToArray();
        }

        internal static bool Use(string key)
        {
            var next = Find(key);
            if (!next.Available)
                next = choices[0];
            if (next == Current)
                return false;
            Current = next;
            return true;
        }

        public override string ToString()
        {
            return Available ? Loc.T(label) : Loc.T(label) + Loc.T("（未安裝，沿用預設）");
        }

        // At most one set of eight shared fonts per curated family, for the lifetime of the process.
        internal Font For(TextRole role)
        {
            Font font;
            if (sizes.TryGetValue(role, out font))
                return font;
            string family = FamilyName;
            if (Key != null && family == null)
                return choices[0].For(role);
            if (family == null)
                family = (role == TextRole.Number || role == TextRole.SmallerNumber) && installed.Value.ContainsKey("Inter") ? "Inter" : Loc.English ? "Segoe UI" : "Microsoft JhengHei UI";
            float size;
            switch (role)
            {
                case TextRole.Small:
                    size = 9;
                    break;
                case TextRole.Heading:
                    size = 18;
                    break;
                case TextRole.Large:
                    size = 22;
                    break;
                case TextRole.Title:
                case TextRole.SmallerNumber:
                    size = 14;
                    break;
                case TextRole.Number:
                    size = 21;
                    break;
                default:
                    size = 10;
                    break;
            }

            var style = role == TextRole.Small || role == TextRole.Body ? FontStyle.Regular : FontStyle.Bold;
            try
            {
                font = new Font(family, size, style);
            }
            catch (ArgumentException)
            {
                font = new Font(family, size, FontStyle.Regular);
            }

            sizes.Add(role, font);
            return font;
        }
    }
}
