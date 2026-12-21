using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;
using Row = QuotaDesk.InspectorMatch.Record;

namespace QuotaDesk
{
    [DataContract]
    internal sealed class MonitorTarget
    {
        [DataMember] public string scope=null,model=null,effort=null;
        internal bool Valid(){
            return InspectorHook.Digest(scope) && (String.IsNullOrEmpty(model) || InspectorHook.ValidModel(model)) &&
                (String.IsNullOrEmpty(effort) || InspectorSessions.Effort(effort)!=null);
        }
    }
    [DataContract]
    internal sealed class MonitorPrefs
    {
        [DataMember] public bool widget=true;
        [DataMember] public bool notifyChildren=false,minimum=false;
        [DataMember] public MonitorTarget[] targets=null;
        [DataMember] public bool pin=false;
        [DataMember] public int level=2;
        [DataMember] public int volume=45;
        [DataMember] public int tone=1;
        [DataMember] public int delay=5;
        [DataMember] public int cooldown=10;
        [DataMember] public bool fullscreen=true;
        [DataMember] public bool quiet=false;
        [DataMember] public int start=1320;
        [DataMember] public int end=480;
        [DataMember] public string model=null,effort=null,thread=null;
        [DataMember] public string[] alerts={"conflict","expected","model","down","context","reason","slow","offline"};
        internal static readonly string[] Types={"conflict","expected","model","down","up","change","context","reason","slow","offline","online","error","retry","cache","errors","child","first"};
        internal bool Valid()
        {
            return level>=0 && level<=3 && volume>=0 && volume<=100 && tone>=0 && tone<=2 &&
                delay>=0 && delay<=300 && cooldown>=0 && cooldown<=1440 && start>=0 && start<1440 && end>=0 && end<1440 &&
                 (targets==null || targets.Length<=24 && targets.All(x=>x!=null && x.Valid()) && targets.Select(x=>x.scope).Distinct().Count()==targets.Length) &&
                alerts!=null && alerts.Length<=Types.Length && alerts.All(a=>Types.Contains(a)) &&
                (String.IsNullOrEmpty(model) || InspectorHook.ValidModel(model)) &&
                (String.IsNullOrEmpty(effort) || InspectorSessions.Effort(effort)!=null) &&
                (String.IsNullOrEmpty(thread) || InspectorHook.Digest(thread));
        }
        internal bool Muted(DateTime when)
        {
            int m=when.Hour*60+when.Minute;
            return quiet && (start<end ? m>=start && m<end : m>=start || m<end);
        }
    }

    internal static class MonitorRules
    {
        private static readonly string[] Order={"none","minimal","low","medium","high","xhigh","max","ultra"};
        private static bool Other(string a,string b){return !String.IsNullOrEmpty(a) && !String.IsNullOrEmpty(b) && a!=b;}
        private static bool Outside(string expected,string effort,bool minimum){
            if(!Other(expected,effort))return false;
            int a=Array.IndexOf(Order,expected),b=Array.IndexOf(Order,effort);
            return !minimum || (a>=0 && b>=0 && b<a);
        }
        private static bool Outlier(List<long?> history,bool slower,bool zeroValid)
        {
            // The recent three are consecutive, never bridged over missing data.
            if(history.Count<23)return false;
            var latest=history.Skip(history.Count-3).ToArray();
            if(latest.Any(v=>!v.HasValue || (!zeroValid && v.Value<=0)))return false;
            var past=history.Take(history.Count-3).Reverse().Where(v=>v>0 || (zeroValid && v==0)).Take(20).OrderBy(v=>v).ToArray();
            if(past.Length!=20)return false;
            double median=((double)past[9].Value+past[10].Value)/2;
            return median>0 && latest.All(x=>slower?x.Value>=2*median:x.Value<=median/2);
        }
        private static bool Measure(Dictionary<string,List<long?>> groups,string key,long? value,bool slower)
        {
            List<long?> values;
            if(!groups.TryGetValue(key,out values))groups[key]=values=new List<long?>();
            values.Add(value);
            return Outlier(values,slower,key.StartsWith("hit|",StringComparison.Ordinal));
        }
        internal static void Analyze(Row[] rows,MonitorPrefs prefs,bool behavior)
        {
            var last=new Dictionary<string,Row>();
            var groups=new Dictionary<string,List<long?>>();
            var failures=new Dictionary<string,Queue<bool>>();
            foreach(var r in rows.Reverse()){
                var flags=new List<string>();
                Row prev;
                if(r.modelConflict || r.effortConflict)flags.Add("conflict");
                if(r.result=="failed" || r.result=="incomplete")flags.Add("error");
                if(r.attempt>1)flags.Add("retry");
                if(r.child)flags.Add("child");
                var label=r.request??r.turnModel;
                var target=(prefs.targets??new MonitorTarget[0]).FirstOrDefault(x=>x.scope==(r.project??r.thread));
                if(target!=null){
                    if(Other(target.model,label) || Outside(target.effort,r.effort,prefs.minimum))flags.Add("expected");
                }else if((String.IsNullOrEmpty(prefs.thread) || r.thread==prefs.thread) &&
                   (Other(prefs.model,r.result==null?r.request:label) || Outside(prefs.effort,r.effort,prefs.minimum)))flags.Add("expected");
                string lane=r.result==null?r.thread:r.thread+"|"+r.origin+"|"+r.work;
                if(last.TryGetValue(lane,out prev)){
                    if(r.result==null?Other(prev.request,r.request):Other(prev.request??prev.turnModel,label))flags.Add("model");
                    if(Other(prev.effort,r.effort)){
                        int a=Array.IndexOf(Order,prev.effort),b=Array.IndexOf(Order,r.effort);
                        flags.Add(a<0 || b<0?"change":b<a?"down":"up");
                    }
                    if(behavior && r.window>0 && prev.window>0 && r.window<prev.window*.8)flags.Add("context");
                }
                last[lane]=r;
                if(behavior && r.result!=null && r.result!="selection" && label!=null){
                    string key=String.Join("|",r.origin,r.work,r.effort??"unknown",label);
                    Queue<bool> recent;
                    if(!failures.TryGetValue(key,out recent))failures[key]=recent=new Queue<bool>();
                    recent.Enqueue(r.result=="failed" || r.result=="incomplete");
                    if(recent.Count>23)recent.Dequeue();
                    if(recent.Count==23 && recent.Skip(20).All(x=>x) && recent.Take(20).Count(x=>x)<=4)flags.Add("errors");
                    if(r.effort!=null){
                        long? ratio=r.input>0 && r.cached>=0 && r.cached<=r.input ? 10000*r.cached/r.input:null;
                        if(Measure(groups,"hit|"+key,ratio,false))flags.Add("cache");
                        if(Measure(groups,"first|"+key,r.firstMs,true))flags.Add("first");
                        if(!r.exact && Measure(groups,"localreason|"+key,r.reasoning,false))flags.Add("reason");
                        if(!r.exact && Measure(groups,"localtime|"+key,r.ms,true))flags.Add("slow");
                    }
                }
                if(behavior && r.exact && !r.legacy && r.request!=null && r.effort!=null){
                    var key=String.Join("|",r.origin,r.work,r.effort,r.request);
                    if(Measure(groups,"reason|"+key,r.usageConflict?null:r.reasoning,false))flags.Add("reason");
                    if(r.ms!=null?Measure(groups,"attempt|"+key,r.ms,true):
                        r.lastInTurn && Measure(groups,"turn|"+key,r.turnMs,true))flags.Add("slow");
                }
                r.flags=flags.ToArray();
            }
        }
        internal static string State(Row row)
        {
            if(row==null)return "empty";
            if(row.modelConflict || row.effortConflict)return "conflict";
            if(row.result=="failed" || row.result=="incomplete" || row.result=="cancelled")return "incomplete";
            if(row.origin=="api" && row.exact && row.reported==row.request && row.request!=null)return "match";
            if(row.exact && row.hook!=null && row.local!=null && row.hook.model!=null &&
               row.hook.model==row.local.model)return "match";
            return row.request!=null?"single":"setting";
        }
    }

    // Native state lives independently of the two WebViews. First observation is a
    // baseline, never a reason to replay notices for the entire loaded history.
    internal sealed class MonitorAlerts
    {
        internal sealed class Notice
        {
            internal string kind,thread,id;
            internal long since;
        }
        private Dictionary<string,string[]> seen=new Dictionary<string,string[]>();
        private readonly Dictionary<string,Notice> waiting=new Dictionary<string,Notice>();
        private readonly Dictionary<string,long> sent=new Dictionary<string,long>();
        private bool initial=true,offline;
        private long started;
        private static string Key(string thread,string kind){return thread+"|"+kind;}
        internal void Update(Row[] rows,bool failure,MonitorPrefs prefs,long now)
        {
            if(initial)started=now;
            if(failure!=offline){
                offline=failure;
                waiting.Remove(Key(null,failure?"online":"offline"));
                string kind=failure?"offline":"online";
                if(failure || !initial)Queue(null,kind,null,prefs,now);
            }
            // A transition belongs to the request on which it happened. A second request
            // may already be underway or complete before the delay has elapsed.
            var next=new Dictionary<string,string[]>();
            foreach(var r in rows)next[r.id]=r.flags;
            foreach(var item in waiting.ToArray()){
                string[] flags;
                if(item.Value.id!=null && (!next.TryGetValue(item.Value.id,out flags) || !flags.Contains(item.Value.kind)))
                    waiting.Remove(item.Key);
            }
            foreach(var r in rows.Reverse()){
                if(initial || (r.child && !prefs.notifyChildren) || r.at<started-2000 || r.at>now+60000)continue;
                string[] old;
                if(!seen.TryGetValue(r.id,out old))old=new string[0];
                foreach(var kind in r.flags.Except(old))Queue(r.thread,kind,r.id,prefs,now);
            }
            foreach(var k in sent.Where(x=>now-x.Value>86400000L).Select(x=>x.Key).ToArray())sent.Remove(k);
            seen=next;initial=false;
        }
        private void Queue(string thread,string kind,string id,MonitorPrefs prefs,long now)
        {
            if(prefs.level==0 || !prefs.alerts.Contains(kind))return;
            string key=Key(thread,kind);
            if(!waiting.ContainsKey(key))waiting[key]=new Notice{since=now,kind=kind,id=id,thread=thread};
            else waiting[key].id=id;
        }
        internal Notice Take(MonitorPrefs prefs,long now)
        {
            foreach(var pair in waiting.OrderBy(x=>Array.IndexOf(MonitorPrefs.Types,x.Value.kind)).ToArray()){
                if(now-pair.Value.since<prefs.delay*1000L)continue;
                waiting.Remove(pair.Key);
                long last;
                if(prefs.level==0 || !prefs.alerts.Contains(pair.Value.kind) ||
                    (sent.TryGetValue(pair.Key,out last) && now-last<prefs.cooldown*60000L))continue;
                sent[pair.Key]=now;
                // One event can change both model and effort. Combine the interruption.
                foreach(var other in waiting.Where(x=>x.Value.thread==pair.Value.thread && x.Value.id==pair.Value.id).ToArray()){
                    sent[other.Key]=now;waiting.Remove(other.Key);
                }
                return pair.Value;
            }
            return null;
        }
    }
}
