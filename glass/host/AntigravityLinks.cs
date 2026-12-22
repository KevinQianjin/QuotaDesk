using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Threading;
using Row=QuotaDesk.InspectorMatch.Record;
using Event=QuotaDesk.ActivityDatum;

namespace QuotaDesk
{
    // Separate receipts survive a write from a 4.3.0/4.3.1 receiver that
    // knows only the original activity.json fields. Never store the transcript.
    internal sealed class AntigravityLinks
    {
        internal const string FileName="step-links.json";
        [DataContract]
        private sealed class Receipt
        {
            [DataMember] public string thread,pre,post,kind;
            [DataMember] public long initial,invocation,epoch;
            [DataMember] public long? end;
            [DataMember] public string[] steps;
            internal bool Valid {
                get{return InspectorHook.Digest(thread) && InspectorHook.Digest(pre) && InspectorHook.Digest(post)
                    && initial>=0 && invocation>=0 && epoch>=0 && epoch<=initial && steps!=null &&
                    steps.Length>0 && steps.Length<=32 && steps.All(InspectorHook.Digest) &&
                    (kind=="anchor" || kind=="ids" || (kind=="range" && end>initial));}
            }
        }
        private readonly Dictionary<string,Receipt> saved=new Dictionary<string,Receipt>();
        private readonly List<Row> observed=new List<Row>();
        private bool dirty;
        internal void Track(Row row){observed.Add(row);}
        internal void NotSaved(){
            foreach(var r in observed)r.finalized=false;
        }
        internal static AntigravityLinks Load(string dir,Event[] events){
            var result=new AntigravityLinks();
            var path=Path.Combine(dir,FileName);
            InspectorHook.RequireSafe(path);
            var keys=new HashSet<string>(events.Select(x=>x.key));
            try{
                foreach(var item in LocalFiles.Load<Receipt[]>(path)??new Receipt[0]){
                    if(item!=null && item.Valid && keys.Contains(item.post) && keys.Contains(item.pre))
                        result.saved[item.post]=item;
                    else result.dirty=true;
                }
            }catch(SerializationException){result.dirty=true;}
            catch(InvalidDataException){result.dirty=true;}
            return result;
        }
        internal bool Contains(string key){return saved.ContainsKey(key);}
        internal string Kind(Row r){return saved[r.turn].kind;}
        private static string Fingerprint(Event x){
            return InspectorHook.Hash(String.Join("|",x.key,x.thread,x.origin,x.step,x.at,x.model,x.root,x.invocation,x.initial,x.planner));
        }
        internal Event PriorStart(Event post,Event[] starts){
            Receipt f;
            if(!saved.TryGetValue(post.key,out f) || f.thread!=post.thread || f.invocation!=post.invocation ||
                (post.initial.HasValue && post.initial!=f.initial))return null;
            return starts.FirstOrDefault(x=>x.key==f.pre && x.thread==f.thread && x.initial==f.initial &&
                x.invocation==f.invocation && x.at<=post.at && (x.root==null || post.root==null || x.root==post.root));
        }
        internal Event[] Resolve(Row r,Event[] local){
            Receipt f;
            if(!saved.TryGetValue(r.turn,out f) || f.thread!=r.thread || f.pre!=r.startKey ||
                f.initial!=r.initial || f.invocation!=r.invocation)return null;
            var options=local.Where(x=>f.kind=="ids"?x.invocation==f.invocation && x.initial==f.initial:
                x.planner && x.step>=f.initial && x.step<(f.end??f.initial+1)).ToArray();
            var records=options.OrderBy(x=>x.step).ToArray();
            if(records.Any(x=>x.conflict) || records.Length!=f.steps.Length || !records.Select(Fingerprint).SequenceEqual(f.steps))return null;
            if(f.kind=="range" && (r.nextInitial<f.end || (records[0].context!=null &&
                records[0].context.Check(f.initial,records[records.Length-1].step.Value,false)!=null)))return null;
            r.untilStep=f.end;r.epoch=f.epoch;
            return records;
        }
        internal void Confirm(Row r,Event[] local){
            if(r.link=="provisional")throw new InvalidOperationException();
            var records=r.steps.Select(p=>local.First(x=>x.key==p.turn)).ToArray();
            var receipt=new Receipt{thread=r.thread,pre=r.startKey,post=r.turn,kind=r.link,initial=r.initial.Value,
                invocation=r.invocation.Value,epoch=r.epoch.Value,end=r.untilStep,steps=records.Select(Fingerprint).ToArray()};
            saved[r.turn]=receipt;dirty=true;r.finalized=true;
        }
        // Derived fields are for inspection only. Never turn a model suffix or
        // a prior transcript match into explicit evidence on the next pass.
        internal static Event Original(Event e){
            if(e.origin!="ag-hook" || e.state!="post")return e;
            var raw=e.Copy();
            if(raw.effortSource!=null)raw.effort=Event.Power(raw.hookEffort);
            else if(raw.step!=null && raw.effort==Event.Tier(raw.model))raw.effort=null;
            raw.effortSource=raw.link=raw.hookEffort=raw.project=raw.work=raw.reported=null;
            raw.step=raw.input=raw.cached=raw.output=raw.reason=raw.elapsed=raw.epoch=raw.thinkingChars=raw.toolCount=null;
            raw.cacheHitRatio=null;raw.hasThinking=false;
            return raw;
        }
        private static void Project(Event item,Row r,bool behavior){
            var raw=Original(item);
            item.hookEffort=raw.effort;item.effortSource=r.effortSource;item.effort=r.effort;
            item.link=r.link;item.epoch=r.epoch;item.reported=null;
            item.project=InspectorHook.Digest(r.project)?r.project:null;
            item.work=InspectorHook.Digest(r.work)?r.work:null;
            item.step=r.step;item.input=r.input;item.output=r.output;
            item.cached=behavior?r.cached:null;item.reason=behavior?r.reasoning:null;
            item.thinkingChars=behavior?r.thinkingChars:null;item.toolCount=behavior?r.toolCount:null;
            item.hasThinking=behavior && r.hasThinking;item.elapsed=behavior?r.ms:null;
            item.cacheHitRatio=item.input>0 && item.cached>=0 && item.cached<=item.input?(double?)item.cached.Value/item.input.Value:null;
        }
        private static string Signature(Event e){
            return String.Join("|",e.effort,e.hookEffort,e.effortSource,e.epoch,e.link,e.reported,e.project,e.work,e.step,
                e.input,e.output,e.cached,e.reason,e.thinkingChars,e.toolCount,e.hasThinking,e.elapsed,e.cacheHitRatio);
        }
        internal void Commit(string dir,Row[] rows,Event[] snapshot,ActivityAccess access,CancellationToken token){
            if(!access.Active || !access.local || !access.hooks)return;
            var byKey=(observed.Count>0?observed.AsEnumerable():rows.Where(r=>r.origin=="ag-hook")).GroupBy(r=>r.turn).Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.First());
            var updates=new Dictionary<string,Row>();
            foreach(var e in snapshot){
                Row r;
                if(e.state!="post" || !byKey.TryGetValue(e.key,out r))continue;
                var copy=e.Copy();
                Project(copy,r,access.behavior);
                if(Signature(e)!=Signature(copy))updates[e.key]=r;
            }
            if(!dirty && updates.Count==0)return;
            token.ThrowIfCancellationRequested();
            using(ActivityJournal.Lock(dir)){
                token.ThrowIfCancellationRequested();
                var active=ActivityAccess.Read(dir);
                if(!active.Active || !active.hooks || !active.local || active.days!=access.days ||
                    active.behavior!=access.behavior || active.summaries!=access.summaries)return;
                // Re-read under the receiver lock. Never replace a newly appended
                // event with the version seen before the scan.
                var current=ActivityJournal.Read(dir,active,ActivityJournal.Now);
                var keys=new HashSet<string>(current.Select(x=>x.key));
                if(dirty){
                    var path=Path.Combine(dir,FileName);
                    InspectorHook.RequireSafe(path);
                    LocalFiles.Save(path,saved.Values.Where(x=>keys.Contains(x.pre) && keys.Contains(x.post)).ToArray());
                    dirty=false;
                }
                bool changed=false;
                foreach(var item in current){
                    Row r;
                    if(item.state=="post" && updates.TryGetValue(item.key,out r) && r.thread==item.thread){
                        Project(item,r,active.behavior);changed=true;
                    }
                }
                if(changed)LocalFiles.Save(Path.Combine(dir,ActivityJournal.Cache),current);
            }
        }
    }
}
