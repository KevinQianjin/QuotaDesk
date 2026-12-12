using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace QuotaDesk
{
    internal sealed class CardModel
    {
        internal string Id, Name,DefaultEffort;
        internal string[] Efforts=new string[0];
        internal bool IsDefault, HighEffort;
        internal RelayRate Rate;
        public override string ToString(){return string.IsNullOrEmpty(Name) || Name==Id?Id:Name+"  ·  "+Id;}
    }

    internal static class CardModels
    {
        private static readonly Regex identifier=new Regex(@"\A[A-Za-z0-9][A-Za-z0-9._:/-]{0,127}\z");
        internal static string ModelId(string input)
        {
            string id=(input??"").Trim();
            if(id.Length==0)return null;
            if(!identifier.IsMatch(id) || RelayFiles.HasCredential(id))throw new RelayRefused("請填寫官方型號代號，例如模型清單中的 ID。");
            return id;
        }
        internal static string Label(string id){return id??Loc.T("沿用預設");}
        internal static readonly string[] CodexLevels={"none","minimal","low","medium","high","xhigh"};
        private static readonly string[] agyLevels={"low","medium","high","xhigh","max"};
        internal static string[] DeepSeekEfforts(string model)
        {
            return model=="deepseek-flash" || model=="deepseek-v4-pro"?new[]{"off","low","high","max"}:new string[0];
        }
        internal static string EffortName(string value)
        {
            switch(value)
            {
                case "off":case "none":return Loc.T("關閉");
                case "minimal":return Loc.T("最低");
                case "low":return Loc.T("低");
                case "medium":return Loc.T("中");
                case "high":return Loc.T("高");
                case "xhigh":return Loc.T("極高");
                case "max":return Loc.T("最高");
                default:return Loc.T("平台預設");
            }
        }
        internal static string EffortLabel(string effort){return effort==null?"":Loc.T(" · 推理")+EffortName(effort);}
        internal static string AgyEffort(string id)
        {return id==null?null:agyLevels.FirstOrDefault(v=>id.EndsWith("-"+v,StringComparison.Ordinal));}
        internal static string Family(string id)
        {string level=AgyEffort(id);return level==null?id:id.Substring(0,id.Length-level.Length-1);}
        internal static string CheckEffort(string service,string model,string value)
        {
            if(string.IsNullOrEmpty(value))return null;
            if(model!=null && ((service==Services.DeepSeek && DeepSeekEfforts(model).Contains(value)) ||
                (service==Services.Codex && CodexLevels.Contains(value)) ||
                (service==Services.Antigravity && value==AgyEffort(model))))return value;
            throw new RelayRefused("這個型號與推理強度無法搭配。請重新選擇型號與強度。");
        }
        internal static List<RelayRate> Rates(RelayProject project,string service)
        {
            var rates=project.Rates.Where(r=>r.Service==service && r.Valid && r.Currency==project.Currency).ToList();
            var standard=RelayReviewForm.StandardRate(service,project.Currency);
            if(!rates.Any(r=>r.Model==standard.Model))rates.Add(standard);
            if(service==Services.DeepSeek && !rates.Any(r=>r.Model=="deepseek-v4-pro"))
            {
                bool usd=project.Currency=="USD";
                rates.Add(new RelayRate{Service=service,Model="deepseek-v4-pro",Currency=project.Currency,
                    Input=usd?1.32m:9m,Cached=usd?.044m:.30m,Output=usd?3.96m:27m});
            }
            return rates.GroupBy(r=>r.Model,StringComparer.Ordinal).Select(g=>g.First()).ToList();
        }
        internal static RelayRate Rate(RelayProject project,string service,string id)
        {
            var rates=Rates(project,service);var rate=id==null?rates[0]:rates.Find(r=>r.Model==id);
            if(rate==null)throw new RelayRefused("這個型號尚無可用費率。請先在進階設定的「模型與預算」加入型號與費率。");
            return rate;
        }
        internal static CardModel Suggest(IList<CardModel> models,bool edit,out string reason)
        {
            var priced=models.Where(m=>m.Rate!=null).ToList();
            if(priced.Count>0 && !edit)
            {
                // Compare the same workload, in the project's currency, across available rates.
                reason=Loc.T("一般問答先看成本。以 1,000 個未快取輸入和 500 個輸出 token 比較，此型號的估算最低。");
                return priced.OrderBy(m=>m.Rate.Estimate(1000,0,0,500)).First();
            }
            var match=edit?models.FirstOrDefault(m=>m.IsDefault && m.HighEffort)??models.FirstOrDefault(m=>m.HighEffort):
                models.FirstOrDefault(m=>Regex.IsMatch(m.Id,@"(?:^|[-./_])(flash|mini|low|fast)(?:$|[-./_])",RegexOptions.IgnoreCase));
            if(match!=null)
            {
                reason=edit?(match.Rate!=null?Loc.T("這輪要修改草稿。可選 Pro 處理跨檔案的修改，再核對草稿差異與預算。"):Loc.T("這輪要修改草稿。CLI 清單顯示此型號支援較高推理選項，適合逐項核對需求。")):
                    Loc.T("這輪是短問答。清單中此型號屬於 Flash、Mini、Fast 或 Low 系列，可優先試用。");
                return match;
            }
            match=models.FirstOrDefault(m=>m.IsDefault);
            reason=match==null?Loc.T("可沿用目前設定；清單中沒有足夠資訊推薦特定型號。"):Loc.T("平台或專案已將此型號設為預設，可作為這輪的起點。");
            return match;
        }
        internal static bool High(string id)
        {return Regex.IsMatch(id,@"(?:^|[-./_])(pro|high|xhigh)(?:$|[-./_])",RegexOptions.IgnoreCase);}
        internal static List<CardModel> ParseAgy(string output)
        {
            var result=new List<CardModel>();
            string plain=Regex.Replace(output,@"\x1b\[[0-?]*[ -/]*[@-~]","");
            foreach(var line in plain.Split('\n'))
            {
                var row=Regex.Match(line.Trim(),@"^(?<id>[a-z0-9][A-Za-z0-9._:/-]*[-./:][A-Za-z0-9._:/-]+)(?:\s+(?<name>.+))?$");
                if(!row.Success)continue;
                string id=row.Groups["id"].Value;
                if(id.Length>128 || result.Any(m=>m.Id==id))continue;
                result.Add(new CardModel{Id=id,Name=row.Groups["name"].Value.Trim(),HighEffort=High(id)});
            }
            foreach(var m in result)
            {
                m.DefaultEffort=AgyEffort(m.Id);
                m.Efforts=result.Where(s=>Family(s.Id)==Family(m.Id)).Select(s=>AgyEffort(s.Id)).Where(e=>e!=null).Distinct().ToArray();
            }
            return result;
        }
        internal static List<CardModel> Agy(string executable,string root,CancellationToken token)
        {
            var start=new ProcessStartInfo(executable,"models"){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=root,
                RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
            using(var timer=CancellationTokenSource.CreateLinkedTokenSource(token))
            using(var proc=new Process{StartInfo=start})
            {
                token.ThrowIfCancellationRequested();
                var output=new StringBuilder();var error=new StringBuilder();
                proc.OutputDataReceived+=(s,e)=>{if(e.Data!=null && output.Length<65536)output.AppendLine(RelayJson.Short(e.Data,1024));};
                proc.ErrorDataReceived+=(s,e)=>{if(e.Data!=null && error.Length<1024)error.AppendLine(RelayJson.Short(e.Data,256));};
                proc.Start();timer.CancelAfter(15000);
                using(timer.Token.Register(()=>{try{if(!proc.HasExited)proc.Kill();}catch(InvalidOperationException){}catch(Win32Exception){}}))
                {
                    proc.StandardInput.Close();proc.BeginOutputReadLine();proc.BeginErrorReadLine();proc.WaitForExit();
                    token.ThrowIfCancellationRequested();
                    if(timer.IsCancellationRequested)throw new IOException("讀取型號清單逾時。");
                    if(proc.ExitCode!=0)throw new IOException("無法讀取 agy models。請確認已在 agy 登入。 "+RelayJson.Short(RelayFiles.Scrub(error.ToString().Trim()),220));
                    return ParseAgy(output.ToString());
                }
            }
        }
    }

    internal sealed partial class RelayCodex
    {
        internal List<CardModel> Models()
        {
            var list=new List<CardModel>();var cursors=new HashSet<string>();string cursor=null;
            do
            {
                var page=Call("model/list",new {cursor,limit=100,includeHidden=false});
                foreach(var row in RelayJson.List(page,"data"))
                {
                    if(object.Equals(RelayJson.Get(row,"hidden"),true))continue;
                    string id=RelayJson.Str(row,"model");if(id.Length==0)id=RelayJson.Str(row,"id");
                    try{id=CardModels.ModelId(id);}catch(RelayRefused){continue;}
                    if(id==null || list.Any(m=>m.Id==id))continue;
                    var levels=RelayJson.List(row,"supportedReasoningEfforts").Select(e=>RelayJson.Str(e,"reasoningEffort")).Where(CardModels.CodexLevels.Contains).Distinct().ToArray();
                    list.Add(new CardModel{Efforts=levels,DefaultEffort=RelayJson.Str(row,"defaultReasoningEffort"),Id=id,Name=RelayJson.Str(row,"displayName"),IsDefault=object.Equals(RelayJson.Get(row,"isDefault"),true),
                        HighEffort=levels.Any(e=>e=="high" || e=="xhigh")});
                }
                cursor=RelayJson.Str(page,"nextCursor");
            }while(cursor.Length>0 && cursors.Add(cursor) && cursors.Count<50);
            return list;
        }
    }
    internal sealed partial class RelayController
    {
        internal List<CardModel> ListCardModels(string service,RelayProject project,CancellationToken token)
        {
            if(service==Services.Codex){using(var rpc=new RelayCodex(cli(),profile(),token))return rpc.Models();}
            if(service==Services.Antigravity)return CardModels.Agy(antigravityCli(),project.Root,token);
            if(service!=Services.DeepSeek && service!=Services.Kimi)throw new RelayRefused("請選擇接手工具。");
            return CardModels.Rates(project,service).Select((r,index)=>new CardModel{Id=r.Model,Name=r.Model,Rate=r,
                IsDefault=index==0,Efforts=service==Services.DeepSeek?CardModels.DeepSeekEfforts(r.Model):new string[0],HighEffort=CardModels.High(r.Model)}).ToList();
        }
    }
}
