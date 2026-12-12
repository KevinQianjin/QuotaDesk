using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace QuotaDesk
{
    internal sealed class MemoryItem
    {
        public string Id=Guid.NewGuid().ToString("N"),Kind,Text,Source,Turn,Slot;
        public string Evidence {get;set;}
        public long Time=DateTime.UtcNow.Ticks;
        public bool Pinned,Private;
        internal string Line {get{return (Pinned?"★  ":"")+(Private?"私人 · ":"")+Kind+"   "+RelayJson.Short((Text??"").Replace("\n"," ").Replace("\r",""),88);}}
        public override string ToString(){return Line;}
    }

    internal sealed class TeamTemplate
    {
        public string Name;
        public CrewMember[] Seats;
        public override string ToString(){return Name;}
    }

    // Only actions explicitly requested by the supervisor write to this cross-project file.
    internal sealed class PersonalBook
    {
        internal const string FileName="memory.profile";
        public List<MemoryItem> Items=new List<MemoryItem>();
        public List<TeamTemplate> Templates=new List<TeamTemplate>();
        public int DefaultPrivacy;
        public bool DefaultRecent=true,DefaultCapture=true;
        internal static PersonalBook Read(RelayStore store)
        {
            lock(store.Gate)return MemoryDatabase.Load<PersonalBook>(Path.Combine(store.Home,FileName),"personal")??new PersonalBook();
        }
        internal static void Change(RelayStore store,Action<PersonalBook> update)
        {
            lock(store.Gate){
                if(store.ResetPending)throw new RelayRefused("工作資料正在清理。");
                var book=Read(store);update(book);
                if(book.Items.Count>150 || book.Templates.Count>40)throw new RelayRefused("最多 150 項個人偏好及 40 組模板，請先移除不需要的項目。");
                MemoryDatabase.Save(Path.Combine(store.Home,FileName),"personal",book);
            }
        }
    }

    internal sealed partial class WorkJournal
    {
        public List<MemoryItem> Entries=new List<MemoryItem>();
        public bool Recent=true,Capture=true,UsePersonal,ReuseAgy;
        public int Privacy,Days,MaxMb=24,Completions,LastDigest;
        public Dictionary<string,string> Agy=new Dictionary<string,string>();
        public List<string> HiddenTurns=new List<string>();
        public string Epoch=Guid.NewGuid().ToString("N");
        internal const int Prefer=0,Strict=1,Keep=2;
        internal string Policy {get{return Privacy==Keep?"保留官方對話":Privacy==Strict?"嚴格臨時模式":"優先臨時對話";}}
        internal void CheckService(string service)
        {
            if(Privacy==Strict && service==Services.Antigravity)
                throw new RelayRefused("嚴格模式下無法確認 Antigravity 不儲存對話。請改用 Codex 臨時對話或 DeepSeek API，或調整「對話與隱私」。");
        }
        internal string Sharing
        {
            get{return Policy+"  ·  "+(Recent?"附近期對話":"不附歷史對話")+"  ·  "+(Share?"附專案記憶":"不附專案記憶")+(UsePersonal?"  ·  附個人偏好":"");}
        }
        internal void ForgetSession(){Agy.Clear();Epoch=Guid.NewGuid().ToString("N");}
        internal long Cutoff {get{return Days<=0?0:DateTime.UtcNow.AddDays(-Math.Min(3650,Days)).Ticks;}}
        internal bool Visible(CardTurn t){return Recent && t.Time>=Since && t.Time>=Cutoff && !HiddenTurns.Contains(t.Id);}
        internal void HideSource(string turn)
        {
            if(!string.IsNullOrEmpty(turn) && !HiddenTurns.Contains(turn))HiddenTurns.Add(turn);
            ForgetSession();
        }
        internal void AddItem(MemoryItem item)
        {
            item.Text=RelayJson.Short(RelayFiles.Scrub(item.Text??"").Trim(),1200);
            if(item.Text=="" || Entries.Any(e=>e.Kind==item.Kind && e.Text==item.Text && e.Slot==item.Slot))return;
            if(Entries.Count(e=>e.Pinned)>=120 && item.Pinned)throw new RelayRefused("請先取消部分固定項目。");
            Entries.Add(item);Bound();
        }
        internal void Bound()
        {
            if(Entries.Count(e=>e.Pinned)>120)throw new RelayRefused("最多固定 120 條記憶，請先取消部分固定項目。");
            int size=Entries.Sum(e=>e.Text.Length+(e.Evidence??"").Length);
            while(Entries.Count>600 || size>240000){
                var oldest=Entries.FirstOrDefault(e=>!e.Pinned);
                if(oldest==null)throw new RelayRefused("固定記憶已達容量上限，請取消部分固定項目。");
                size-=oldest.Text.Length+(oldest.Evidence??"").Length;
                Entries.Remove(oldest);
            }
        }
        internal void ClearLearned()
        {
            Notes.Clear();Entries.Clear();Samples.Clear();Decisions=Open=Artifact=Preferences=Goal="";Completions=LastDigest=0;Organizer=null;
            Share=false;UsePersonal=false;Since=DateTime.UtcNow.Ticks;ForgetSession();
        }
        internal static string Extract(string text)
        {
            string clean=RelayFiles.Scrub(text??"");
            var lines=Regex.Split(clean,@"[\r\n]+|(?<=[。！？])").Select(x=>x.Trim(' ','#','*','\t','-')).Where(x=>x.Length>1).ToList();
            var useful=lines.Where(s=>Regex.IsMatch(s,"決定|確認|拒絕|否決|保留|不採用|待辦|待補|尚未|已完成|退回|修正|結論|下一步|風險|注意|TODO|REVISE|PASS|NEEDS_INPUT",RegexOptions.IgnoreCase));
            return RelayJson.Short(string.Join("  ",useful.Concat(lines.Take(1)).Concat(lines.Skip(Math.Max(0,lines.Count-1))).Distinct().Take(5).Select(l=>RelayJson.Short(l,154))),520);
        }
        internal void Observe(CardTurn t,string slot,string label,string file,bool roundEnd,bool complete)
        {
            if(!Capture || t.Time<Since || t.State!="已完成" || Entries.Any(e=>e.Turn==t.Id && e.Kind==label))return;
            string text=Extract(t.Reply);
            string source=t.Target+" · "+(t.Phase??"回覆");
            AddItem(new MemoryItem{Kind=label,Turn=t.Id,Slot=slot,Text=text,Source=source});
            if(!string.IsNullOrWhiteSpace(file))AddItem(new MemoryItem{Kind="文件",Text=file,Source=source,Turn=t.Id});
            if(slot==null && !string.IsNullOrWhiteSpace(t.Message)){
                foreach(string line in Regex.Split(t.Message,@"[\r\n。]+").Where(s=>Regex.IsMatch(s,"以後|今後|一律|我喜歡|我偏好|請記住|總是|每次都|預設")).Take(2)){
                    string choice=RelayJson.Short(RelayFiles.Scrub(line.Trim()),250);
                    if(choice.Length<3 || RelayFiles.HasCredential(choice))continue;
                    var prev=Entries.FirstOrDefault(e=>e.Kind=="偏好線索" && e.Text==choice && e.Turn!=t.Id);
                    if(prev!=null)prev.Kind="建議保留";
                    else if(!Entries.Any(e=>e.Kind=="建議保留" && e.Text==choice))
                        AddItem(new MemoryItem{Kind="偏好線索",Text=choice,Turn=t.Id,Private=true,Source="你的指示 · 未跨專案分享"});
                }
            }
            if(!roundEnd)return;
            Completions++;
            if(complete || Completions%10==0){
                // Do not concatenate other seats' private notes into a shareable summary.
                AddItem(new MemoryItem{Kind=complete?"結案":"階段",Turn=t.Id,Source=source,
                    Text="第 "+Completions+" 次整理 · "+RelayJson.Short(Goal,180)+"\n"+RelayJson.Short(text,180)+"\n"+(string.IsNullOrWhiteSpace(Artifact)?Open:Artifact),Private=true});
            }
        }
        internal static int Match(string query,string text)
        {
            if(string.IsNullOrWhiteSpace(query))return 0;
            int score=0;
            foreach(var word in Regex.Matches(RelayJson.Short(query,600).ToLowerInvariant(),@"[\u3400-\u9fff]{2}|[a-z0-9]{2,}").Cast<Match>().Select(m=>m.Value).Distinct().Take(40))
                if(text.IndexOf(word,StringComparison.OrdinalIgnoreCase)>=0)score++;
            return score;
        }
        internal static string Selected(IEnumerable<MemoryItem> items,string query,int limit)
        {
            return string.Join("\n",items.Where(x=>!x.Private && !RelayFiles.HasCredential(x.Text))
                .Select(e=>new {item=e,score=Match(query,e.Text)})
                .OrderByDescending(x=>x.item.Pinned).ThenByDescending(x=>x.score).ThenByDescending(x=>x.item.Time).Take(limit)
                .Select(x=>"• "+x.item.Kind+"　"+RelayJson.Short(x.item.Text,460)));
        }
        internal string Context(RelayStore store,string topic,string slot)
        {
            var text="";
            if(UsePersonal)text+=Selected(PersonalBook.Read(store).Items,topic,5);
            if(Share){
                text+="\n"+Brief()+"\n"+Selected(Entries.Where(x=>x.Slot==null && x.Time>=Since),topic,5);
                if(!string.IsNullOrEmpty(slot))text+="\n"+Selected(Entries.Where(x=>x.Slot==slot && x.Time>=Since),topic,4);
            }
            return RelayFiles.Scrub(text.Trim());
        }
    }
}
