using System;
using System.Linq;
using System.Collections.Generic;
using Row=QuotaDesk.InspectorMatch.Record;
using Source=QuotaDesk.InspectorMatch.Source;
namespace QuotaDesk
{
    internal static class PartnerMatch
    {
        private static void Effort(Row row,string explicitValue,string name)
        {
            row.tier=ActivityDatum.Tier(name);
            row.effort=explicitValue??row.tier;
            row.effortSource=explicitValue!=null?"explicit":row.tier!=null?"model-tier":null;
            row.effortConflict|=explicitValue!=null && row.tier!=null && explicitValue!=row.tier;
        }
        private static Row One(ActivityDatum v,bool behavior){
            bool api=v.origin=="api";
            bool hook=v.origin=="ag-hook";
            bool selection=v.origin=="ag-status";
            bool transcript=AntigravityReader.Clients.Contains(v.origin);
            bool completed=v.state=="done" || v.state=="post";
            bool conflict=v.conflict || (api && v.model!=null && v.reported!=null && v.reported!=v.model);
            var row=new Row{
                id=v.key.Substring(0,16),thread=v.thread,turn=v.key,at=v.at,origin=v.origin,project=v.project,
                work=v.work??"other",request=transcript||selection?null:v.model,turnModel=transcript||selection?v.model:null,
                reported=v.reported,effort=v.effort,modelConflict=conflict,child=v.Child,step=v.step,invocation=v.invocation,
                initial=v.initial,thinkingChars=behavior?v.thinkingChars:null,toolCount=behavior?v.toolCount:null,
                input=v.input,output=v.output,cached=behavior?v.cached:null,reasoning=behavior?v.reason:null,hasThinking=behavior&&v.hasThinking,
                ms=behavior?v.elapsed:null,firstMs=behavior?v.first:null,result=v.state,
                exact=completed && api && v.reported!=null && v.model!=null && !v.conflict,
                hook=hook?new Source{model=v.model}:null,local=transcript?new Source{model=v.model}:null
            };
            if(!api)Effort(row,v.effort,v.model);
            return row;
        }
        // A sequence number is local to an execution. A reset starts a new
        // generation, named by its first step, never by its wall-clock time.
        private sealed class Sequence
        {
            internal readonly ActivityDatum[] hooks,local,starts;
            internal readonly Dictionary<long,long> epochs=new Dictionary<long,long>();
            private readonly ILookup<Tuple<string,long,long,long>,ActivityDatum> pairs;
            private Tuple<string,long,long,long> Key(ActivityDatum e){
                long epoch;
                var start=e.initial??-1;
                if(!epochs.TryGetValue(start,out epoch))epoch=-1;
                return Tuple.Create(e.thread,epoch,start,e.invocation??-1);
            }
            internal Sequence(ActivityDatum[] all,ActivityDatum[] steps){
                hooks=all;local=steps;
                starts=all.Where(x=>x.state=="pre" && x.initial.HasValue && x.invocation.HasValue)
                    .OrderBy(x=>x.initial).ToArray();
                long last=-1,epoch=-1;
                foreach(var x in starts){
                    if(epoch<0 || x.invocation<=last)epoch=x.initial.Value;
                    epochs[x.initial.Value]=epoch;
                    last=x.invocation.Value;
                }
                pairs=all.ToLookup(Key);
            }
            internal ActivityDatum Before(ActivityDatum post,out string problem){
                if(!post.initial.HasValue){problem="missingStart";return null;}
                var same=pairs[Key(post)];
                if(same.Count(x=>x.state=="post")!=1 || same.Count(x=>x.state=="pre")>1){
                    problem="duplicate";return null;
                }
                var pre=same.FirstOrDefault(x=>x.state=="pre");
                if(pre==null || !pre.initial.HasValue){
                    problem=hooks.Any(x=>x.state=="pre" && x.invocation==post.invocation)?"differentStart":"missingPre";
                    return null;
                }
                if(post.root!=null && pre.root!=null && pre.root!=post.root){problem="root";return null;}
                if(pre.at>post.at){problem="order";return null;}
                problem=null;return pre;
            }
        }
        private static long? Total(Row[] parts,Func<Row,long?> metric){
            if(parts.Any(x=>!metric(x).HasValue))return null;
            return parts.Sum(metric);
        }
        private static void Join(Row r,ActivityDatum[] records,string link,bool behavior,HashSet<string> consumed){
            if(records.Any(x=>x.conflict)){r.pairReason="duplicate";return;}
            if(records.Any(x=>consumed.Contains(x.key))){r.pairReason="claimed";return;}
            foreach(var record in records)consumed.Add(record.key);
            var parts=r.steps=records.Select(x=>One(x,behavior)).ToArray();
            var first=parts[0];
            r.pairReason=null;r.link=link;r.exact=link=="ids";r.local=first.local;r.step=first.step;r.turnModel=first.turnModel;
            r.modelConflict|=r.hook.model!=first.turnModel;
            r.effortConflict|=parts.Any(x=>x.effortConflict);
            var settings=records.Select(x=>x.effort).Where(x=>x!=null).Distinct().ToArray();
            if(settings.Length==1){
                if(r.effortSource=="explicit" && r.effort!=settings[0])r.effortConflict=true;
                else Effort(r,settings[0],r.request);
            }else if(settings.Length>1)r.effortConflict=true;
            r.input=Total(parts,x=>x.input);r.output=Total(parts,x=>x.output);r.cached=Total(parts,x=>x.cached);
            r.reasoning=Total(parts,x=>x.reasoning);r.hasThinking=parts.Any(x=>x.hasThinking);
            r.thinkingChars=Total(parts,x=>x.thinkingChars);r.toolCount=Total(parts,x=>x.toolCount);
            r.result=parts.Any(x=>x.result=="failed")?"failed":parts.Any(x=>x.result=="cancelled")?"cancelled":"done";
        }

        private static Row Separate(Row r,string reason){r.pairReason=reason;return r;}

        // The open interval has no authoritative end. Look for one structural
        // candidate, never the nearest timestamp, matching model or fixed +1.
        // Do not reserve a step on disk. Every pass must prove uniqueness again.
        private static Row OpenTail(Row r,Sequence seq,ActivityDatum pre,ActivityDatum post,bool behavior,HashSet<string> consumed)
        {
            long start=pre.initial.Value;
            if(seq.hooks.Any(x=>x.initial>start || !x.initial.HasValue))return Separate(r,"boundary");
            var tail=seq.local.Where(x=>x.step>=start).ToArray();
            if(tail.Length==0)return Separate(r,"tail");
            if(tail.Select(x=>x.origin).Distinct().Count()!=1)return Separate(r,"clients");
            var candidates=tail.Where(x=>x.planner).ToArray();
            if(candidates.Length==0)return Separate(r,"type");
            if(candidates.Length!=1)return Separate(r,"multiple");
            var candidate=candidates[0];
            if(candidate.conflict)return Separate(r,"duplicate");
            if(candidate.protectedStart || tail.Length!=1)return Separate(r,"boundary");
            if((candidate.invocation.HasValue && candidate.invocation!=r.invocation) ||
                (candidate.initial.HasValue && candidate.initial!=start))return Separate(r,"differentStart");
            if((candidate.root??candidate.thread)!=(pre.root??post.root??r.thread))return Separate(r,"root");
            string guard=candidate.context!=null?candidate.context.Check(start,candidate.step.Value,true):
                candidate.step>start+1?"gapSteps":null;
            if(guard!=null)return Separate(r,guard);
            if(r.modelConflict || r.effortConflict || candidate.model!=r.request ||
                (candidate.effort!=null && r.effort!=null && candidate.effort!=r.effort))
                return Separate(r,"parameters");
            Join(r,candidates,"provisional",behavior,consumed);
            return r;
        }
        private static Row Invocation(ActivityDatum post,Sequence seq,bool behavior,HashSet<string> consumed,AntigravityLinks links)
        {
            var r=One(post,behavior);
            r.ms=null;r.reported=null;r.input=r.output=r.cached=r.reasoning=r.thinkingChars=r.toolCount=r.step=null;
            r.project=null;r.work="other";r.hasThinking=false;
            if(post.invocation==null)return Separate(r,"missingNumber");
            string problem;
            var before=seq.Before(post,out problem);
            if(before==null && links!=null){
                before=links.PriorStart(post,seq.starts);
                if(before!=null)problem=null;
            }
            if(before!=null){
                r.initial=before.initial;r.startKey=before.key;
                r.epoch=seq.epochs[before.initial.Value];
                r.request=before.model;
                r.modelConflict=r.request!=post.model;
                if(before.effort!=null && post.effort!=null && before.effort!=post.effort)r.effortConflict=true;
                Effort(r,before.effort??post.effort,before.model);
                if(behavior)r.ms=ActivityDatum.Duration(before,post);
            }
            r.hookEffort=r.effort;
            var local=seq.local;
            var next=seq.starts.FirstOrDefault(x=>x.initial>r.initial);
            if(next!=null){r.nextInitial=next.initial;r.nextInvocation=next.invocation;}
            if(!r.initial.HasValue)return Separate(r,"missingStart");
            if(local.Length==0)return Separate(r,"noLocal");
            if(problem!=null && problem!="missingPre")return Separate(r,problem);
            // Retain the exact prior step set even when a later invocation
            // resets to zero. Evidence must still exist in this conversation.
            if(links!=null && before!=null){
                var saved=links.Resolve(r,local);
                if(saved!=null){
                    Join(r,saved,links.Kind(r),behavior,consumed);
                    r.finalized=r.link!=null;
                    return r;
                }
            }
            var ids=local.Where(x=>x.invocation==r.invocation && x.initial==r.initial).ToArray();
            if(ids.Length>0){
                if(ids.Length!=1 || !post.initial.HasValue)return Separate(r,"duplicate");
                if(post.root!=null && ids[0].root!=null && post.root!=ids[0].root)return Separate(r,"root");
                Join(r,ids,"ids",behavior,consumed);
                return r;
            }
            if(before==null)return Separate(r,problem);
            long start=before.initial.Value;
            if(seq.starts.Count(x=>x.initial==start)!=1 || seq.hooks.Any(x=>x.initial==start && x.invocation!=r.invocation))
                return Separate(r,"duplicate");
            bool reset=next!=null && next.invocation==0;
            long end=start+1;
            if(next!=null){
                if(seq.starts.Count(x=>x.initial==next.initial)!=1 || seq.hooks.Any(x=>x.initial>start && x.initial<next.initial))
                    return Separate(r,"boundary");
                if(!reset && next.invocation!=r.invocation+1)return Separate(r,"gap");
                end=next.initial.Value;
            }
            var candidates=local.Where(x=>x.planner && x.step>=start && x.step<end).OrderBy(x=>x.step).ToArray();
            if(candidates.Length==0){
                if(next==null)return OpenTail(r,seq,before,post,behavior,consumed);
                if(local.Any(x=>x.step>=start && x.step<end))return Separate(r,"type");
                return Separate(r,"emptyRange");
            }
            if(candidates.Select(x=>x.origin).Distinct().Count()!=1)return Separate(r,"clients");
            if(candidates.Length>32 || candidates.Select(x=>x.step).Distinct().Count()!=candidates.Length)
                return Separate(r,"duplicate");
            if(candidates.Any(x=>(x.invocation.HasValue && x.invocation!=r.invocation) ||
                (x.initial.HasValue && x.initial!=start) ||
                (x.root!=null && (post.root??before.root)!=null && x.root!=(post.root??before.root))))
                return Separate(r,"differentStart");
            if(candidates.Select(x=>x.model).Distinct().Count()!=1)return Separate(r,"models");
            // A later hook must not upgrade a tentative match across an
            // intervening user submission, unrelated agent or opaque step.
            var last=candidates[candidates.Length-1];
            if(last.context!=null && !(reset && candidates[0].step==start)){
                var guard=last.context.Check(start,last.step.Value,false);
                if(guard!=null)return Separate(r,guard);
            }
            if(candidates.Any(x=>(x.root??x.thread)!=(before.root??post.root??r.thread)))return Separate(r,"root");
            // A new execution is a boundary, not permission to attribute a
            // whole intervening conversation to the old request.
            if(reset && candidates.Length>1 && candidates[0].step!=start)return Separate(r,"boundary");
            if(candidates[0].protectedStart && candidates[0].step!=start)return Separate(r,"boundary");
            if(next==null || candidates[0].protectedStart || (reset && candidates[0].step==start)){
                Join(r,new[]{candidates[0]},"anchor",behavior,consumed);
            }else{
                r.untilStep=end;
                Join(r,candidates,"range",behavior,consumed);
            }
            return r;
        }
        internal static Row[] Build(IEnumerable<ActivityDatum> input,ActivityAccess a,long now,long started,out InspectorMatch.StartSignal signal,AntigravityLinks links=null)
        {
            signal=null;
            if(!a.Active)return new Row[0];
            var data=input.Select(AntigravityLinks.Original).Where(x=>x.at>=now-a.days*86400000L && x.at<=now &&
                (a.Accept(x.origin) || (a.local && AntigravityReader.Clients.Contains(x.origin)))).OrderByDescending(x=>x.at).ToArray();
            var consumed=new HashSet<string>();
            var children=new HashSet<string>(data.Where(x=>x.Child).Select(x=>x.thread));
            var list=new List<Row>();
            var byThread=data.Where(x=>AntigravityReader.Clients.Contains(x.origin)).ToLookup(x=>x.thread);
            foreach(var group in data.Where(x=>x.origin=="ag-hook").GroupBy(x=>x.thread)){
                var hooks=group.ToArray();
                var local=byThread[group.Key].ToArray();
                var sequence=new Sequence(hooks,local);
                var latest=hooks[0];
                if(latest.state=="pre" && latest.at>=started && latest.at>now-5000 && (signal==null || latest.at>signal.at) &&
                    !hooks.Any(x=>x.state=="post" && x.invocation==latest.invocation &&
                        (x.initial==null || latest.initial==null || x.initial==latest.initial)))
                    signal=new InspectorMatch.StartSignal{at=latest.at,until=latest.at+5000,model=latest.model,
                        scope=latest.thread,effort=latest.effort??ActivityDatum.Tier(latest.model),
                        conflict=latest.effort!=null && ActivityDatum.Tier(latest.model)!=null && latest.effort!=ActivityDatum.Tier(latest.model)};
                foreach(var post in hooks.Where(x=>x.state=="post").OrderByDescending(x=>links!=null && links.Contains(x.key))){
                    var row=Invocation(post,sequence,a.behavior,consumed,links);
                    if(links!=null && !row.finalized && row.link!=null && row.link!="provisional" && row.startKey!=null)
                        links.Confirm(row,local);
                    if(links!=null)links.Track(row);
                    list.Add(row);
                }
            }
            foreach(var v in data.Where(x=>x.state!="pre" && x.state!="post" && !consumed.Contains(x.key)).Take(180))list.Add(One(v,a.behavior));
            foreach(var r in list)r.child=children.Contains(r.thread);
            return list.OrderByDescending(r=>r.at).Take(180).ToArray();
        }
    }
}
