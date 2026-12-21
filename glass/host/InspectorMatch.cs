using System;
using System.Collections.Generic;
using System.Linq;

namespace QuotaDesk
{
    internal static class InspectorMatch
    {
        internal sealed class Source
        {
            public string model;
            public long? input,output,reasoning;
            public bool ambiguous;
        }
        internal sealed class Record
        {
            public string id,origin,work,request,turnModel,effort,thread,turn,settingModel,settingEffort;
            public string reported,result,project;
            public long? cached,step,invocation;
            public bool child,hasThinking;
            public long? window;
            public string[] flags=new string[0];
            public Source hook,local;
            public long at;
            public long? input,output,reasoning,ms,turnMs,firstMs;
            public int attempt,duplicates;
            public bool exact,legacy,modelConflict,effortConflict,usageConflict,lastInTurn;
        }
        private static string One(IEnumerable<string> values)
        {
            string[] unique=values.Where(x=>x!=null).Distinct().Take(2).ToArray();
            return unique.Length==1?unique[0]:null;
        }
        private static bool Conflict(IEnumerable<string> values)
        {
            return values.Where(x=>x!=null).Distinct().Skip(1).Any();
        }
        private static long? Count(IEnumerable<long?> values)
        {
            var unique=values.Where(x=>x.HasValue).Distinct().Take(2).ToArray();
            return unique.Length==1?unique[0]:null;
        }
        private static string Scope(InspectionEvent e){return e.thread+"/"+e.turn;}
        private static string Key(InspectionEvent e){return Scope(e)+"/"+(e.response??"single-"+e.key);}
        private static string Attempt(HookSample s){return s.Thread+"/"+s.Turn+"/"+s.Request+"/"+s.Attempt;}
        private static Source Summary(InspectionEvent[] events,bool behavior)
        {
            if(events.Length==0)return null;
            var a=new Source{model=One(events.Select(e=>e.model)),input=Count(events.Select(e=>e.input)),
                output=Count(events.Select(e=>e.output)),reasoning=behavior?Count(events.Select(e=>e.reasoning)):null};
            a.ambiguous=Conflict(events.Select(e=>e.model)) || (a.input==null && events.Any(e=>e.input!=null)) ||
                (a.output==null && events.Any(e=>e.output!=null)) || (behavior && a.reasoning==null && events.Any(e=>e.reasoning!=null));
            return a;
        }
        private static bool Different(long? a,long? b){return a.HasValue && b.HasValue && a!=b;}

        // A start hook is a timestamped observation, not a heartbeat. Keep it out
        // of history, alert baselines and ID comparisons, even if Post never arrives.
        internal sealed class StartSignal
        {
            public long at,until;
            public string model,effort;
            public long? window;
            internal bool Fresh(long now){return at<=now && now<until;}
        }
        internal static StartSignal RecentStart(InspectorOptions settings,List<InspectionEvent> events,
            HookSample[] samples,long started,long now)
        {
            if(!settings.Active || !settings.Hooks)return null;
            const int pulseMs=5000;
            var pre=samples.Where(x=>x.Before && x.Request!=null && x.Attempt>0 && x.Time>=started &&
                x.Time<=now && x.Time>now-pulseMs).OrderByDescending(x=>x.Time).FirstOrDefault();
            if(pre==null)return null;
            var same=samples.Where(x=>x.Thread==pre.Thread && x.Turn==pre.Turn);
            if(same.Any(x=>!x.Before && (Attempt(x)==Attempt(pre) || x.Time>=pre.Time ||
                (x.Request==pre.Request && x.Attempt>pre.Attempt))))return null;
            // A repeated delivery of the same start cannot extend the pulse.
            long first=same.Where(x=>x.Before && Attempt(x)==Attempt(pre)).Min(x=>x.Time);
            if(first<started || first<=now-pulseMs)return null;
            var turn=settings.Folder==null?new InspectionEvent[0]:
                events.Where(e=>e.thread==pre.Thread && e.turn==pre.Turn).ToArray();
            // Terminal events apply to a whole turn. An asynchronous pre hook
            // can be recorded later than the terminal event for that turn.
            if(turn.Any(e=>e.type=="complete" || e.type=="aborted" ||
                ((e.type=="local" || e.type=="legacy") && e.at>=first)))return null;
            var ctx=turn.Where(e=>e.type=="context").ToArray();
            return new StartSignal{
                at=first,until=first+pulseMs,model=pre.Model,
                effort=One(ctx.Select(e=>e.model))==pre.Model?
                    One(ctx.Where(e=>e.model==pre.Model).Select(e=>e.effort)):null,
                window=turn.Where(e=>e.window.HasValue).OrderByDescending(e=>e.at).Select(e=>e.window).FirstOrDefault()
            };
        }

        internal static Record[] Build(InspectorOptions settings,List<InspectionEvent> events,HookSample[] samples)
        {
            if(!settings.Active)return new Record[0];
            if(!settings.Hooks)samples=new HookSample[0];
            var starts=samples.Where(s=>s.Before && s.Request!=null && s.Attempt>0).ToLookup(Attempt);
            var posts=new Dictionary<InspectionEvent,HookSample>();
            var all=settings.Folder==null?new List<InspectionEvent>():events.Where(e=>e.type!="hook").ToList();
            foreach(var s in samples.Where(x=>!x.Before)){
                var ev=new InspectionEvent{type="hook",thread=s.Thread,turn=s.Turn,response=s.Response,model=s.Model,
                    at=s.Time,input=s.Input,output=s.Output,reasoning=s.Reason,
                    key=InspectorHook.Hash(Attempt(s)+"/"+s.Time)};
                posts.Add(ev,s);all.Add(ev);
            }
            var context=all.Where(e=>e.type=="context").ToLookup(Scope);
            var snapshots=all.Where(e=>e.type=="settings").ToLookup(Scope);
            var completion=all.Where(e=>e.type=="complete").ToLookup(Scope);
            var seenTurns=new HashSet<string>();
            var windows=all.Where(e=>e.window.HasValue).ToLookup(Scope);
            var hasResponse=new HashSet<string>(all.Where(e=>e.type=="local" || e.type=="hook").Select(Scope));
            var fallbacks=all.Where(e=>(e.type=="legacy" || e.type=="context") && !hasResponse.Contains(Scope(e)))
                .GroupBy(Scope).Select(g=>g.OrderByDescending(e=>e.type=="legacy").ThenByDescending(e=>e.at).First());
            var display=all.Where(e=>e.type=="local" || e.type=="hook").Concat(fallbacks);
            var result=new List<Record>();
            foreach(var group in display.GroupBy(Key).OrderByDescending(g=>g.Max(e=>e.at)).Take(180)){
                var first=group.First();string turn=Scope(first);
                var h=group.Where(e=>e.type=="hook").ToArray();
                var l=group.Where(e=>e.type=="local" || e.type=="legacy").ToArray();
                var hook=Summary(h,settings.Behavior);var local=Summary(l,settings.Behavior);
                var ctx=context[turn].ToArray();
                bool legacy=first.type=="legacy" || first.type=="context";
                string request=legacy?null:One(group.Select(e=>e.model));
                var sourceModels=group.Select(e=>e.model).ToList();
                long? ms=null;int attempt=0;
                if(h.Length==1){
                    var post=posts[h[0]];
                    attempt=post.Attempt;
                    var pre=starts[Attempt(post)].ToArray();
                    if(pre.Length==1 && post.Request!=null && post.Attempt>0){
                        sourceModels.Add(pre[0].Model);
                        long delta=post.Time-pre[0].Time;
                        if(settings.Behavior && pre[0].Model==post.Model && delta>0 && delta<=3600000)ms=delta;
                    }
                }
                bool requestConflict=Conflict(sourceModels);
                if(requestConflict)request=null;
                string turnModel=One(ctx.Select(e=>e.model));
                bool lastInTurn=seenTurns.Add(turn);
                var contexts=ctx.Where(e=>!requestConflict && turnModel!=null && e.model==turnModel &&
                    (request==null || request==turnModel)).ToArray();
                bool conflict=hook!=null && local!=null && (Different(hook.input,local.input) ||
                    Different(hook.output,local.output) || Different(hook.reasoning,local.reasoning));
                var r=new Record{
                    at=group.Max(e=>e.at),id=InspectorHook.Hash(group.Key).Substring(0,16),
                    exact=first.response!=null,legacy=legacy,thread=first.thread,turn=first.turn,
                    window=windows[turn].OrderByDescending(e=>e.at).Select(e=>e.window).FirstOrDefault(),attempt=attempt,duplicates=Math.Max(0,h.Length-1)+Math.Max(0,l.Length-1),
                    origin=l.Length!=0?l[0].origin:ctx.Length!=0?ctx[0].origin:"hook",request=request,work=One(contexts.Select(c=>c.work))??"other",
                    effort=One(contexts.Select(c=>c.effort)),ms=ms,hook=hook,local=local,
                    turnModel=turnModel,lastInTurn=lastInTurn,
                    turnMs=settings.Behavior && lastInTurn?Count(completion[turn].Select(c=>c.duration)):null,
                    firstMs=settings.Behavior && lastInTurn?Count(completion[turn].Select(c=>c.firstToken)):null,
                    input=Count(group.Select(e=>e.input)),output=Count(group.Select(e=>e.output)),
                    reasoning=settings.Behavior?Count(group.Select(e=>e.reasoning)):null,
                    modelConflict=requestConflict || Conflict(ctx.Select(c=>c.model)) ||
                        (request!=null && turnModel!=null && request!=turnModel),
                    usageConflict=conflict || (hook!=null && hook.ambiguous) || (local!=null && local.ambiguous)
                };
                r.settingModel=One(snapshots[turn].Select(e=>e.model));
                r.settingEffort=One(snapshots[turn].Select(e=>e.effort));
                r.effortConflict=Conflict(contexts.Select(c=>c.effort));
                result.Add(r);
            }
            return result.ToArray();
        }
    }
}
