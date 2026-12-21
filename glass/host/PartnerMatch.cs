using System;
using System.Linq;
using System.Collections.Generic;
using Row=QuotaDesk.InspectorMatch.Record;
using Source=QuotaDesk.InspectorMatch.Source;
namespace QuotaDesk
{
    internal static class PartnerMatch
    {
        private static Row One(ActivityDatum v,bool behavior){
            bool api=v.origin=="api";
            bool hook=v.origin=="ag-hook";
            bool selection=v.origin=="ag-status";
            bool transcript=AntigravityReader.Clients.Contains(v.origin);
            bool completed=v.state=="done" || v.state=="post";
            bool conflict=api && (v.conflict || (completed && v.model!=null && v.reported!=null && v.reported!=v.model));
            var row=new Row{
                id=v.key.Substring(0,16),thread=v.thread,turn=v.key,at=v.at,origin=v.origin,project=v.project,
                work=v.work??"other",request=transcript||selection?null:v.model,turnModel=transcript||selection?v.model:null,
                reported=v.reported,effort=v.effort,modelConflict=conflict,child=v.Child,step=v.step,invocation=v.invocation,
                input=v.input,output=v.output,cached=behavior?v.cached:null,reasoning=behavior?v.reason:null,hasThinking=behavior&&v.hasThinking,
                ms=behavior?v.elapsed:null,firstMs=behavior?v.first:null,result=v.state,
                exact=completed && api && v.reported!=null && v.model!=null && !v.conflict,
                hook=hook?new Source{model=v.model}:null,local=transcript?new Source{model=v.model}:null
            };
            return row;
        }
        // A transcript step is NOT an invocation. Require explicit shared
        // identifiers and a unique candidate on both sides. Never zip by time.
        private static string Key(ActivityDatum v){
            return v.thread+"/"+v.invocation+"/"+v.initial;
        }
        internal static Row[] Build(IEnumerable<ActivityDatum> input,ActivityAccess a,long now,long started,out InspectorMatch.StartSignal signal)
        {
            signal=null;
            if(!a.Active)return new Row[0];
            var data=input.Where(x=>x.at>=now-a.days*86400000L && x.at<=now &&
                (a.Accept(x.origin) || (a.local && AntigravityReader.Clients.Contains(x.origin)))).OrderByDescending(x=>x.at).ToArray();
            var groups=data.Where(x=>x.invocation.HasValue && x.initial.HasValue).ToLookup(Key);
            var consumed=new HashSet<string>();
            var children=new HashSet<string>(data.Where(x=>x.Child).Select(x=>x.thread));
            var list=new List<Row>();
            var latestHook=data.FirstOrDefault(x=>x.origin=="ag-hook");
            if(latestHook!=null && latestHook.state=="pre" && latestHook.at>=started && latestHook.at>now-5000 &&
                !data.Any(x=>x.origin=="ag-hook" && x.state=="post" && Key(x)==Key(latestHook)))
                signal=new InspectorMatch.StartSignal{at=latestHook.at,until=latestHook.at+5000,model=latestHook.model};
            foreach(var v in data.Where(x=>x.state=="post")){
                var r=One(v,a.behavior);
                if(v.initial.HasValue && v.invocation.HasValue){
                    var same=groups[Key(v)].ToArray();
                    var before=same.Where(x=>x.state=="pre").ToArray();
                    var local=same.Where(x=>AntigravityReader.Clients.Contains(x.origin)).ToArray();
                    if(same.Count(x=>x.state=="post")==1 && before.Length<=1){
                        if(before.Length==1){
                            r.request=before[0].model;
                            r.modelConflict=r.request!=v.model;
                            if(a.behavior && v.at>before[0].at)r.ms=v.at-before[0].at;
                        }
                        if(local.Length==1){
                            var other=One(local[0],a.behavior);
                            consumed.Add(local[0].key);
                            r.exact=true;r.local=other.local;r.step=other.step;r.turnModel=other.turnModel;
                            r.modelConflict|=v.model!=other.turnModel;
                            r.effort=other.effort;r.input=other.input;r.output=other.output;r.cached=other.cached;
                            r.hasThinking=other.hasThinking;r.reasoning=other.reasoning;r.result=other.result;
                        }
                    }
                }
                list.Add(r);
            }
            foreach(var v in data.Where(x=>x.state!="pre" && x.state!="post" && !consumed.Contains(x.key)))list.Add(One(v,a.behavior));
            foreach(var r in list)r.child=children.Contains(r.thread);
            return list.OrderByDescending(r=>r.at).Take(180).ToArray();
        }
    }
}
