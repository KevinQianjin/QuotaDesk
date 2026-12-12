using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace QuotaDesk
{
    // Only compact, project-local records survive transcript rotation. No prompts are sent by the ranking code.
    internal sealed class ModelObservation
    {
        public string Turn,Service,Model,Kind,Phase;
        public bool Ok,Document,Delivered,Checked,Passed;
        public int Edits;
        public double Seconds;
    }
    internal sealed partial class WorkJournal
    {
        public long Since;
        public string Preferences="",Decisions="",Goal="",Open="",Artifact="";
        public List<string> Notes=new List<string>();
        public List<ModelObservation> Samples=new List<ModelObservation>();
        public bool Share;
        internal static string Kind(string goal)
        {
            if(WorkspaceDocuments.Requested(goal??""))return "文件";
            if(Regex.IsMatch(goal??"","程式|代码|代碼|修復|測試|bug|code",RegexOptions.IgnoreCase))return "程式";
            if(Regex.IsMatch(goal??"","報告|研究|比較|分析|research|report",RegexOptions.IgnoreCase))return "研究";
            return "一般";
        }
        internal void Reset(string goal)
        {
            ForgetSession();UsePersonal=false;Completions=LastDigest=0;Organizer=null;Since=DateTime.UtcNow.Ticks;Goal=goal;Notes.Clear();Decisions=Open=Artifact=Preferences="";Share=false;
        }
        internal void Add(string note)
        {
            if(!Capture)return;
            note=RelayJson.Short(RelayFiles.Scrub(note??""),280);
            if(note.Length==0 || Notes.LastOrDefault()==note)return;
            Notes.Add(note);if(Notes.Count>120)Notes.RemoveRange(0,Notes.Count-120);
        }
        internal string Brief()
        {
            return "目標　"+Goal+"\n偏好　"+Preferences+"\n決策　"+Decisions+"\n待辦　"+Open+"\n最新交付　"+Artifact;
        }
        internal void Finish(CardTurn turn,bool hasFile)
        {
            if(!Capture || !TaskRoutes.ServicesList.Contains(turn.Target) || turn.State=="處理中" || turn.State=="已停止")return;
            var sample=Samples.FirstOrDefault(x=>x.Turn==turn.Id);
            if(sample==null){
                sample=new ModelObservation{Turn=turn.Id,Service=turn.Target,Model=CardModels.Label(turn.Model),Kind=Kind(turn.Message),Phase=turn.Phase,
                    Seconds=Math.Max(0,(DateTime.UtcNow.Ticks-turn.Time)/(double)TimeSpan.TicksPerSecond)};
                Samples.Add(sample);if(Samples.Count>400)Samples.RemoveAt(0);
            }
            sample.Ok=turn.State=="已完成";sample.Document=turn.DocumentName!=null || hasFile;sample.Delivered=hasFile;
            if(turn.WorkspaceTurn && turn.Time>=Since){
                if(turn.OpensDiscussion && string.IsNullOrWhiteSpace(Goal))Goal=RelayJson.Short(turn.Message??"",560);
                if(turn.State!="已完成"){
                    Open="請核對"+turn.Target+" 的上次回覆。";
                    AddItem(new MemoryItem{Kind="經驗",Text=turn.Target+" · "+turn.Phase+"　"+RelayJson.Short(turn.Note??turn.State,350),Source="需處理的回覆",Turn=turn.Id,Private=true});
                }
                else if(turn.Solo || turn.GroupFinal){
                    Open="";if(hasFile)Artifact=turn.Note;
                    Observe(turn,null,"專案",hasFile?turn.DocumentName??turn.Note:null,true,false);
                    Add(turn.Target+" · "+turn.Phase+"　"+RelayJson.Short(turn.Reply??"",190));
                }
            }
        }
        internal void Mark(string turn,bool ok,int edits)
        {
            var r=Samples.LastOrDefault(x=>x.Turn==turn);
            if(r!=null){r.Checked=true;r.Passed=ok;r.Edits=edits;}
        }
        internal string Recommend(string goal,IEnumerable<string> choices,string fallback)
        {
            var sample=BestModel(goal,choices);
            return sample==null?fallback:sample.Service;
        }
        internal ModelObservation BestModel(string goal,IEnumerable<string> choices)
        {
            string kind=Kind(goal);
            var ranked=Samples.Where(x=>choices.Contains(x.Service) && x.Kind==kind).GroupBy(x=>new{x.Service,x.Model})
                .Where(g=>g.Count()>=3).OrderByDescending(g=>(g.Count(x=>x.Ok && (!x.Document || x.Delivered) && (!x.Checked || x.Passed))+1.0)/(g.Count()+2))
                .ThenBy(g=>g.Average(x=>x.Seconds)).FirstOrDefault();
            return ranked==null?null:ranked.Last();
        }
        private static string Pct(int n,int total){return total==0?Loc.T("尚無紀錄"):(n*100.0/total).ToString("0.0")+"%";}
        internal string Scores(IEnumerable<RelayReceipt> ledger)
        {
            var blocks=new List<string>{Loc.T("本專案最近 ")+Samples.Count+Loc.T(" 次回覆，依工作類型和型號分組。同一型號在相同類型滿 3 次才用於推薦，優先看成功、交付與驗收紀錄，同分比較平均時間。用量來自本專案帳目，按型號與幣別合計。")};
            foreach(var g in Samples.GroupBy(x=>new{x.Service,x.Model,x.Kind})){
                var verified=g.Where(x=>x.Checked).ToList();
                blocks.Add(g.Key.Service+" · "+g.Key.Model+" · "+Loc.T(g.Key.Kind)+(Loc.English?" (":"（")+g.Count()+Loc.T(" 次）\n回覆成功 ")+Pct(g.Count(x=>x.Ok),g.Count())+
                    Loc.T("　平均 ")+g.Average(x=>x.Seconds).ToString("0.0")+Loc.T(" 秒　文件交付 ")+Pct(g.Count(x=>x.Delivered),g.Count(x=>x.Document))+
                    Loc.T("\n驗收通過 ")+Pct(verified.Count(x=>x.Passed),verified.Count)+Loc.T("　平均修訂 ")+(verified.Count==0?"—":verified.Average(x=>x.Edits).ToString("0.0"))+(Loc.English?"":" 次"));
            }
            foreach(var group in ledger.GroupBy(r=>new{r.Service,r.Model,r.Currency}))
                blocks.Add(group.Key.Service+" · "+group.Key.Model+Loc.T("　已記錄估算 ")+group.Sum(r=>r.Cost).ToString("0.00")+" "+group.Key.Currency+Loc.T("　待核對 ")+group.Count(r=>r.Status=="待核對")+Loc.T(" 筆"));
            return string.Join("\n\n",blocks);
        }
    }
}
