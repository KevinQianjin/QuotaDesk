using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace QuotaDesk
{
    // Only UI-owned keys are translated. Never scan a reply, path or project text.
    internal static partial class Loc
    {
        internal static bool English=true;
        internal static string Sharing(string policy)
        {
            if(!English || string.IsNullOrEmpty(policy))return policy;
            var parts=policy.Split(new[]{"  ·  "},StringSplitOptions.None);
            return string.Join("  ·  ",Array.ConvertAll(parts,T));
        }

        // Only for QuotaDesk's own status lines. Provider diagnostics, paths,
        // model output and the packet shown before sending must remain verbatim.
        internal static string Notice(string key)
        {
            if(!English || string.IsNullOrEmpty(key))return key;
            string exact;
            if(Labels.TryGetValue(key,out exact))return exact;
            if(key.StartsWith("帳戶下降 ",StringComparison.Ordinal)){
                // Balance comparisons from older versions are stored as a single
                // formatted note. Keep the recorded figures and decimal separators.
                var comparison=Regex.Match(key,@"^帳戶下降 (.+?) · 經手費用估算 (.+?) · 未歸因差額 (.+?)(（有待核對請求）)?$");
                if(comparison.Success)return "Balance decrease "+comparison.Groups[1].Value+" · Estimated project cost "+
                    comparison.Groups[2].Value+" · Unattributed "+comparison.Groups[3].Value+T(comparison.Groups[4].Value);
            }
            if(key.StartsWith("請核對",StringComparison.Ordinal)){
                var review=Regex.Match(key,@"^請核對(Codex|DeepSeek|Kimi|Antigravity) 的上次回覆。$");
                if(review.Success)return "Review the last reply from "+review.Groups[1].Value+".";
            }
            if(key.Contains("\n")){
                var lines=key.Split('\n');
                return string.Join("\n",Array.ConvertAll(lines,Notice));
            }
            // Generated alerts can have more than one sentence or a service
            // prefix. Match only known alert strings, never arbitrary content.
            if(key.StartsWith("上筆用量待核對。") || key.StartsWith("另有用量待核對。") || key.StartsWith("已達工作預算提醒額。")){
                var alerts=new List<string>();
                foreach(var item in key.Split(new[]{'。'},StringSplitOptions.RemoveEmptyEntries)){
                    string label;
                    if(!Labels.TryGetValue(item+"。",out label))return key;
                    alerts.Add(label);
                }
                return string.Join(" ",alerts);
            }
            if(key.StartsWith("第 ",StringComparison.Ordinal))return Phase(key);
            if(key.StartsWith("討論停在",StringComparison.Ordinal))
                return "Discussion paused at "+Phase(key.Substring(4).TrimEnd('。'))+".";
            if(key.StartsWith("已建立「",StringComparison.Ordinal) && key.EndsWith("」，可在「文件」開啟。",StringComparison.Ordinal))
                return "Created “"+key.Substring(4,key.Length-4-"」，可在「文件」開啟。".Length)+"”. Open it under Files.";
            foreach(var prefix in new[]{"已在本機建立 · ","已存到本機 · ","Antigravity 未完成本輪。\n","DeepSeek 已達本輪輸出上限。","工作紀錄 · ","Codex 無法完成 ","已保存新一版草稿 · ","已選為目前草稿 · "})
                if(key.StartsWith(prefix,StringComparison.Ordinal))return T(prefix)+key.Substring(prefix.Length);
            foreach(var service in new[]{"Codex","Antigravity","DeepSeek","Kimi"})
                if(key.StartsWith(service+" ",StringComparison.Ordinal)){
                    string suffix;
                    if(Labels.TryGetValue(key.Substring(service.Length),out suffix))return service+suffix;
                    return service+" "+T(key.Substring(service.Length+1));
                }
            return key;
        }
        internal static string Phase(string key)
        {
            if(!English || string.IsNullOrEmpty(key))return key;
            var match=Regex.Match(key,@"^第 (\d+) 輪(?: · (.+))?$");
            if(!match.Success)return T(key);
            var role=match.Groups[2].Value;
            var speaker=Regex.Match(role,@"^第 (\d+) 位發言$");
            return "Round "+match.Groups[1].Value+(role.Length==0?"":" · "+(speaker.Success?"Speaker "+speaker.Groups[1].Value:T(role)));
        }
        internal static string NextAction(string value)
        {
            if(!English || string.IsNullOrEmpty(value))return value;
            int i=value.IndexOf('　');
            if(i>0 && value.Substring(i+1).StartsWith("第 ",StringComparison.Ordinal))
                return T(value.Substring(0,i))+" · "+Phase(value.Substring(i+1));
            return Notice(value);
        }
        internal static string MemorySource(string value)
        {
            if(!English || string.IsNullOrEmpty(value))return value;
            int i=value.IndexOf(" · ",StringComparison.Ordinal);
            if(i>0 && (value.StartsWith("Codex · ") || value.StartsWith("DeepSeek · ") ||
                value.StartsWith("Kimi · ") || value.StartsWith("Antigravity · ")))
                return value.Substring(0,i+3)+Phase(value.Substring(i+3));
            return T(value);
        }
        internal static string Assignment(string value)
        {
            if(!English || string.IsNullOrEmpty(value))return value;
            int first=value.IndexOf('　');
            if(first<0)return value;
            const string guide="\n主管指導　";
            int last=value.IndexOf(guide,first,StringComparison.Ordinal);
            string body=value.Substring(first+1,(last<0?value.Length:last)-first-1);
            return T(value.Substring(0,first))+" · "+T(body)+(last<0?"":"\nGuidance · "+value.Substring(last+guide.Length));
        }
        internal static string T(string key)
        {
            string value;
            return English && key!=null && Labels.TryGetValue(key,out value)?value:key;
        }
    }
}
