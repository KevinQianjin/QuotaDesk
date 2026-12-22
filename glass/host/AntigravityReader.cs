using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Runtime.Serialization;
using System.Security.Cryptography;

namespace QuotaDesk
{
    internal sealed class AntigravityReader
    {
        internal static readonly string[] Clients={"antigravity","antigravity-cli","antigravity-ide"};
        internal static string Home {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".gemini");}}
        internal sealed class Stats
        {
            public int found,files,skipped,missing,invalid,incomplete,limited,pending,resumed;
            public long bytes,remaining;
            public bool cacheError=false;
            public int[] clients=new int[3];
#if LIQUID
            public string summaries=null;
            public int steps,pre,post,noAnchor,exact,linked,provisional,unpaired,resetLinks,finalized;
            internal void Coverage(ActivityDatum[] local,ActivityDatum[] events,InspectorMatch.Record[] shown,ActivityAccess access,long now){
                long cutoff=now-access.days*86400000L;
                steps=local.Count(x=>x.at>=cutoff && x.at<=now);
                if(!access.hooks)return;
                var hooks=events.Where(x=>x.origin=="ag-hook" && x.at>=cutoff && x.at<=now).ToArray();
                pre=hooks.Count(x=>x.state=="pre");
                post=hooks.Count(x=>x.state=="post");
                noAnchor=hooks.Count(x=>x.state=="pre" && x.initial==null);
                exact=shown.Count(x=>x.link=="ids");
                linked=shown.Count(x=>x.link=="range" || x.link=="anchor");
                var calls=shown.Where(x=>x.origin=="ag-hook").ToArray();
                provisional=calls.Count(x=>x.link=="provisional");
                unpaired=calls.Count(x=>x.link==null);
                resetLinks=calls.Count(x=>x.nextInvocation==0 && x.link!=null);
                finalized=calls.Count(x=>x.finalized);
            }
#endif
        }
        // Non-model steps only retain their position and a small fixed category.
        // Old indexes lack user boundaries, so they must be rebuilt once.
        private const int IndexVersion=2;
        private const int MarkLimit=4096;
        internal enum StepKind { User=1, Tool, System, Barrier }
        [DataContract]
        internal sealed class Mark {
            [DataMember] internal long step;
            [DataMember] internal StepKind kind;
        }
#if LIQUID
        internal sealed class StepContext {
            internal bool incomplete;
            private readonly Dictionary<long,StepKind> markers=new Dictionary<long,StepKind>();
            internal StepContext(IEnumerable<Mark> marks){
                foreach(var m in marks){
                    StepKind prior;
                    markers[m.step]=markers.TryGetValue(m.step,out prior) && prior!=m.kind?StepKind.Barrier:m.kind;
                }
            }
            internal string Check(long start,long reply,bool open){
                // A user submission at the starting position may be the request
                // itself. An intervening submission belongs to a different turn.
                if(open && incomplete)return "scanning";
                if(reply<=start)return null;
                if(open && reply-start>MarkLimit+1)return "gapSteps";
                if(!open){
                    foreach(var m in markers)
                        if(m.Key>=start && m.Key<reply && (m.Value==StepKind.Barrier ||
                            (m.Value==StepKind.User && m.Key>start)))return "crossTurn";
                    return null;
                }
                for(long i=start;i<reply;i++){
                    StepKind kind;
                    if(!markers.TryGetValue(i,out kind)){
                        if(i>start)return "gapSteps";
                    }else if(kind==StepKind.Barrier || (kind==StepKind.User && i>start))return "crossTurn";
                }
                return null;
            }
        }
#endif
        [DataContract]
        private sealed class Tail
        {
            [DataMember] internal int version;
            [DataMember] internal List<Mark> marks=new List<Mark>();
            internal void Remember(long? index,StepKind kind){
                if(!index.HasValue)return;
                if(marks.Count>=MarkLimit)marks.RemoveRange(0,MarkLimit/8);
                marks.Add(new Mark{step=index.Value,kind=kind});
            }
            [DataMember] internal long offset,readTo,length,modified;
            [DataMember] internal string sample;
            [DataMember] internal List<ActivityDatum> rows=new List<ActivityDatum>();
            [DataMember] internal int missing,invalid,limited;
            [DataMember] internal bool behavior;
#if LIQUID
            internal StepContext context;
#endif
            internal bool fresh=true;
        }
        private Dictionary<string,Tail> files=new Dictionary<string,Tail>();
        private readonly bool behavior;
        private readonly string cache;
        private readonly int days;
        private readonly long passBytes;
        // Keep a rolling view plus the starts of retained hooks even when a
        // very long transcript has thousands of newer unpaired steps.
        private const int RecentRows=2048;
        private ILookup<string,long> needed;
        private HashSet<long> pinned;
        internal AntigravityReader(bool readBehavior=true,string journal=null,int days=7,long passBytes=16777216){
            behavior=readBehavior;cache=journal;this.days=days;
            this.passBytes=journal==null?long.MaxValue:passBytes;
        }
        internal Stats Last {get;private set;}
        internal static ActivityDatum Parse(byte[] bytes,string thread,string client,out bool missing,bool readBehavior=true)
        {
            using(var src=new MemoryStream(bytes,false))return Parse(src,thread,client,out missing,readBehavior);
        }
        private static ActivityDatum Parse(Stream bytes,string thread,string client,out bool missing,bool readBehavior,Tail tail=null)
        {
            missing=false;
            var f=ActivityJournal.Fields(bytes,"step_index","type","status","model","created_at","input_tokens","output_tokens",readBehavior?"cache_read_tokens":null,
                readBehavior?"thinking_tokens":null,readBehavior?"thinking":null,readBehavior?"tool_calls":null,readBehavior?"tool_call_count":null,"error","invocation_num","invocationNum","initial_num_steps","initialNumSteps",
                "root_conversation_id","rootConversationId","model_effort","reasoning_effort","effort");
            Func<string,string> get=k=>ActivityJournal.Get(f,k);
            var model=get("model");string type=(get("type")??"").ToLowerInvariant();
            var index=ActivityJournal.Number(get("step_index"));
            bool planner=type=="planner_response" || type=="cortex_step_type_planner_response";
            bool user=type.Contains("user"),tool=type.Contains("tool");
            bool system=type.Contains("checkpoint") || type.Contains("system");
            if(!planner && tail!=null){
                var parent=InspectorHook.Hash(get("root_conversation_id")??get("rootConversationId"));
                var kind=user?StepKind.User:tool?StepKind.Tool:system?StepKind.System:StepKind.Barrier;
                tail.Remember(index,parent!=null && parent!=thread?StepKind.Barrier:kind);
            }
            if(user || tool || system)return null;
            if(!InspectorHook.ValidModel(model)){
                if(planner && tail!=null)tail.Remember(index,StepKind.Barrier);
                missing=true;return null;
            }
            var stamp=get("created_at");
            DateTimeOffset date;
            long at=ActivityJournal.Number(stamp)??0;
            if(at>0 && at<10000000000L)at*=1000;
            if(at==0 && DateTimeOffset.TryParse(stamp,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out date))at=date.ToUnixTimeMilliseconds();
            if(!index.HasValue || at<1577836800000L || at>ActivityJournal.Now+60000)throw new InvalidDataException();
            string state=(get("status")??"").ToUpperInvariant();
            if(state=="ACTIVE" || state.Contains("RUNNING") || state.Contains("PENDING")){
                if(planner && tail!=null)tail.Remember(index,StepKind.Barrier);
                return null;
            }
            return new ActivityDatum{
                at=at,thread=thread,origin=client,key=InspectorHook.Hash(client+"/"+thread+"/"+index),step=index,model=model,
                invocation=ActivityJournal.Number(get("invocation_num")??get("invocationNum")),
                initial=ActivityJournal.Number(get("initial_num_steps")??get("initialNumSteps")),
                planner=planner,
                thinkingChars=ActivityJournal.Number(get("#chars")),toolCount=ActivityJournal.Number(get("tool_call_count")??get("tool_calls")),
                root=InspectorHook.Hash(get("root_conversation_id")??get("rootConversationId")),
                effort=ActivityDatum.Power(get("effort")??get("model_effort")??get("reasoning_effort")),
                input=ActivityJournal.Number(get("input_tokens")),output=ActivityJournal.Number(get("output_tokens")),
                cached=ActivityJournal.Number(get("cache_read_tokens")),reason=ActivityJournal.Number(get("thinking_tokens")),hasThinking=get("thinking")=="1",
                state=state.Contains("CANCEL")?"cancelled":get("error")=="1"||state.Contains("ERROR")||state.Contains("FAIL")?"failed":"done"};
        }
        // Only pass one complete record to the streaming JSON reader, including
        // when a tool result is many MiB. Never materialise an entire large line.
        private sealed class Line : Stream
        {
            private readonly Stream file;
            private long left;
            private readonly CancellationToken cancel;
            internal Line(Stream source,long start,long length,CancellationToken token){
                file=source;file.Position=start;left=length;cancel=token;
            }
            public override int Read(byte[] b,int off,int count){
                cancel.ThrowIfCancellationRequested();
                if(left<=0)return 0;
                int n=file.Read(b,off,(int)Math.Min(left,count));
                if(n<=0 && count!=0)throw new EndOfStreamException();
                left-=n;return n;
            }
            public override bool CanRead{get{return true;}}
            public override bool CanWrite{get{return false;}}
            public override bool CanSeek{get{return false;}}
            public override void Flush(){}
            public override long Position{get{throw new NotSupportedException();}set{throw new NotSupportedException();}}
            public override long Length{get{throw new NotSupportedException();}}
            public override long Seek(long x,SeekOrigin mode){throw new NotSupportedException();}
            public override void SetLength(long n){throw new NotSupportedException();}
            public override void Write(byte[] b,int p,int n){throw new NotSupportedException();}
        }
        // Checkpoint fingerprints detect replaced or truncated files without
        // retaining any raw prefix, suffix, path or conversation identifier.
        private static string Sample(Stream input,long end){
            int n=(int)Math.Min(end,256);
            var data=new byte[n*2];
            for(int i=0;i<2;i++){
                input.Position=i==0?0:end-n;
                int got=0;
                while(got<n){
                    int size=input.Read(data,i*n+got,n-got);
                    if(size==0)throw new EndOfStreamException();
                    got+=size;
                }
            }
            using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(data));
        }
        private const string IndexDir="step-index";
        private static string Folder(string dir){return Path.Combine(dir,IndexDir);}
        internal static void Clear(string dir,HashSet<string> keep=null){
            var folder=Folder(dir);
            if(!Directory.Exists(folder))return;
            InspectorHook.RequireSafe(folder);
            foreach(string file in Directory.EnumerateFiles(folder,"*.json")){
                var id=Path.GetFileNameWithoutExtension(file);
                if(!InspectorHook.Digest(id) || (keep!=null && keep.Contains(id)))continue;
                InspectorHook.RequireSafe(file);File.Delete(file);
            }
        }
        private Tail Restore(string id,string thread,string client,long now){
            if(cache!=null)try{
                var path=Path.Combine(Folder(cache),id+".json");
                InspectorHook.RequireSafe(path);
                var t=LocalFiles.Load<Tail>(path);
                if(t!=null && t.version==IndexVersion && t.marks!=null && t.marks.Count<=MarkLimit &&
                    t.marks.All(m=>m!=null && m.step>=0 && m.kind>=StepKind.User && m.kind<=StepKind.Barrier) && t.behavior==behavior && t.rows!=null && t.rows.Count<=RecentRows+512 &&
                    t.offset>=0 && t.readTo>=t.offset && t.length>=t.readTo && t.sample!=null &&
                    t.rows.All(x=>x!=null && x.origin=="ag-local" && x.thread==thread && x.reported==null &&
                        x.step.HasValue && x.Valid(now) && x.key==InspectorHook.Hash(client+"/"+thread+"/"+x.step))){
                    foreach(var x in t.rows)x.origin=client;
                    t.fresh=true;return t;
                }
            }catch(Exception){Last.cacheError=true;}
            return new Tail{behavior=behavior};
        }
        private void Save(string id,Tail t,CancellationToken cancel){
            if(cache==null)return;
            try{
                var path=Path.Combine(Folder(cache),id+".json");
                InspectorHook.RequireSafe(path);
                var disk=new Tail{version=IndexVersion,marks=t.marks,offset=t.offset,readTo=t.readTo,length=t.length,modified=t.modified,sample=t.sample,
                    missing=t.missing,invalid=t.invalid,limited=t.limited,behavior=t.behavior,
                    rows=t.rows.Select(x=>{var item=x.Copy();item.origin="ag-local";return item;}).ToList()};
                cancel.ThrowIfCancellationRequested();
                // The rename and changes to monitor permissions share a lock.
                using(ActivityJournal.Lock(cache)){
                    cancel.ThrowIfCancellationRequested();
                    LocalFiles.Save(path,disk);
                }
            }catch(OperationCanceledException){throw;}
            catch(Exception){Last.cacheError=true;}
        }
        private void Record(Stream source,Tail tail,string thread,string client,long cutoff){
            try{
                bool missing;
                var row=Parse(source,thread,client,out missing,behavior,tail);
                if(missing)tail.missing++;
                if(row==null || row.at<cutoff)return;
                if(row.input>0 && row.cached>=0 && row.cached<=row.input)
                    row.cacheHitRatio=(double)row.cached.Value/row.input.Value;
                if(tail.rows.Count>0 && tail.rows[tail.rows.Count-1].step>=row.step){
                    // A rewritten line can refresh usage, but must not silently
                    // replace another agent or invocation at the same index.
                    var prior=tail.rows.FirstOrDefault(x=>x.key==row.key);
                    if(prior!=null){
                        row.conflict=prior.conflict || prior.model!=row.model || prior.planner!=row.planner ||
                            (prior.root??prior.thread)!=(row.root??row.thread) ||
                            (prior.invocation.HasValue && row.invocation.HasValue && prior.invocation!=row.invocation) ||
                            (prior.initial.HasValue && row.initial.HasValue && prior.initial!=row.initial);
                        row.invocation=row.invocation??prior.invocation;
                        row.initial=row.initial??prior.initial;
                        tail.rows.Remove(prior);
                    }
                }
                tail.rows.Add(row);
                if(tail.rows.Count>RecentRows){
                    int count=tail.rows.Count-RecentRows;
                    int remove=tail.rows.FindIndex(0,count,x=>!pinned.Contains(x.step.Value));
                    if(remove>=0){tail.rows.RemoveAt(remove);tail.limited++;}
                }
            }catch(OperationCanceledException){throw;}
            catch(EndOfStreamException){throw;}
            catch(Exception){tail.invalid++;}
        }
        private Tail Scan(FileInfo info,string client,string thread,string id,Tail tail,long cutoff,ref long budget,CancellationToken cancel)
        {
            int expired=tail.rows.RemoveAll(x=>x.at<cutoff);
            long stamp=info.LastWriteTimeUtc.Ticks;
            if(!tail.fresh && tail.modified==stamp && tail.readTo==info.Length){
                if(expired>0)Save(id,tail,cancel);
                return tail;
            }
            using(var input=new FileStream(info.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,65536)){
                long length=input.Length;
                if(length<tail.length || length<tail.readTo || (stamp!=tail.modified && length==tail.length) ||
                    (tail.readTo>0 && Sample(input,tail.readTo)!=tail.sample))
                    tail=new Tail{behavior=behavior};
                else if(tail.fresh && tail.readTo>0){
                    Last.resumed++;
                    if(tail.readTo==length && expired==0){tail.fresh=false;return tail;}
                }
                if(budget<=0 && length>tail.readTo){Last.pending++;Last.remaining+=length-tail.readTo;return tail;}
#if LIQUID
                tail.context=null;
#endif
                var block=new byte[65536];
                while(tail.readTo<length && budget>0){
                    cancel.ThrowIfCancellationRequested();
                    long begin=tail.readTo;
                    input.Position=begin;
                    int n=input.Read(block,0,(int)Math.Min(block.Length,Math.Min(length-begin,budget)));
                    if(n==0)throw new EndOfStreamException();
                    int pos=0;
                    while(pos<n){
                        int ln=Array.IndexOf(block,(byte)10,pos,n-pos);
                        if(ln<0)break;
                        cancel.ThrowIfCancellationRequested();
                        long end=begin+ln,from=tail.offset;
                        if(from==0 && end>=3){
                            input.Position=0;
                            if(input.ReadByte()==239 && input.ReadByte()==187 && input.ReadByte()==191)from+=3;
                        }
                        if(end-from>1){
                            using(Stream record=from>=begin?
                                (Stream)new MemoryStream(block,(int)(from-begin),(int)(end-from),false):
                                new Line(input,from,end-from,cancel))
                                Record(record,tail,thread,client,cutoff);
                        }
                        tail.offset=end+1;pos=ln+1;
                    }
                    tail.readTo+=n;budget-=n;Last.bytes+=n;
                }
                tail.length=length;tail.modified=stamp;tail.fresh=false;
                tail.sample=Sample(input,tail.readTo);
                if(tail.readTo<length){Last.pending++;Last.remaining+=length-tail.readTo;}
                Save(id,tail,cancel);
                return tail;
            }
        }
        internal ActivityDatum[] Collect(string home,CancellationToken cancel,ActivityDatum[] events=null)
        {
            Last=new Stats();
            needed=(events??new ActivityDatum[0]).Where(x=>x.origin=="ag-hook" && x.initial.HasValue)
                .Take(512).ToLookup(x=>x.thread,x=>x.initial.Value);
            long now=ActivityJournal.Now,cutoff=now-days*86400000L;
            var candidates=new List<KeyValuePair<FileInfo,int>>();
            // An unreadable conversation must not veto every other open call.
            // A second client with an incomplete copy of this thread still can.
            var unsettled=new HashSet<string>();
            for(int i=0;i<Clients.Length;i++){
                string root=Path.Combine(home,Clients[i],"brain");
                if(!InspectorHook.SafePath(root)){Last.skipped++;continue;}
                if(!Directory.Exists(root))continue;
                try{
                    foreach(var dir in Directory.EnumerateDirectories(root)){
                        cancel.ThrowIfCancellationRequested();
                        string path=Path.Combine(dir,".system_generated","logs","transcript.jsonl");
                        if(!InspectorHook.SafePath(path)){
                            unsettled.Add(InspectorHook.Hash(Path.GetFileName(dir)));
                            Last.skipped++;continue;
                        }
                        var info=new FileInfo(path);
                        if(info.Exists && new DateTimeOffset(info.LastWriteTimeUtc).ToUnixTimeMilliseconds()>=cutoff)
                            candidates.Add(new KeyValuePair<FileInfo,int>(info,i));
                    }
                }catch(IOException){Last.skipped++;}catch(UnauthorizedAccessException){Last.skipped++;}
            }
            Last.found=candidates.Count;
            long budget=passBytes;
            var updated=new Dictionary<string,Tail>();
            foreach(var c in candidates.OrderByDescending(x=>x.Key.LastWriteTimeUtc)){
                cancel.ThrowIfCancellationRequested();
                string client=Clients[c.Value],thread=InspectorHook.Hash(c.Key.Directory.Parent.Parent.Name);
                if(thread==null){Last.skipped++;continue;}
                var id=InspectorHook.Hash(client+"/"+thread);
                pinned=new HashSet<long>(needed[thread]);
                Tail tail;
                if(!files.TryGetValue(id,out tail))tail=Restore(id,thread,client,now);
                try{
                    InspectorHook.RequireSafe(c.Key.FullName);
                    tail=Scan(c.Key,client,thread,id,tail,cutoff,ref budget,cancel);
                    if(tail.limited!=0)for(int i=0;i<tail.rows.Count;i++)
                        tail.rows[i].protectedStart=i<tail.rows.Count-RecentRows;
                    if(tail.offset<tail.length || tail.readTo<c.Key.Length)unsettled.Add(thread);
                    updated[id]=tail;Last.files++;Last.clients[c.Value]++;
                    Last.invalid+=tail.invalid;Last.missing+=tail.missing;Last.limited+=tail.limited;
                    if(tail.offset<tail.readTo && tail.readTo==tail.length)Last.incomplete++;
                }catch(IOException){unsettled.Add(thread);Last.skipped++;}
                catch(UnauthorizedAccessException){unsettled.Add(thread);Last.skipped++;}
                catch(InvalidDataException){unsettled.Add(thread);Last.skipped++;}
            }
            files=updated;
            if(cache!=null && Last.skipped==0){
                cancel.ThrowIfCancellationRequested();
                try{
                    using(ActivityJournal.Lock(cache)){
                        cancel.ThrowIfCancellationRequested();
                        Clear(cache,new HashSet<string>(files.Keys));
                    }
                }catch(OperationCanceledException){throw;}catch(Exception){Last.cacheError=true;}
            }
#if LIQUID
            foreach(var t in files.Values){
                if(t.rows.Count==0)continue;
                if(t.context==null)t.context=new StepContext(t.marks);
                t.context.incomplete=unsettled.Contains(t.rows[0].thread);
                foreach(var row in t.rows)row.context=t.context;
            }
#endif
            return files.Values.SelectMany(t=>t.rows).OrderByDescending(x=>x.at).ToArray();
        }
    }
}
