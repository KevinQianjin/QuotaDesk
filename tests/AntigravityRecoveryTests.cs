#if LIQUID
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using E=QuotaDesk.ActivityDatum;
using Row=QuotaDesk.InspectorMatch.Record;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private static void AntigravityRecovery(string root){
            Directory.CreateDirectory(root);
            var now=ActivityJournal.Now;
            var options=new ActivityAccess{hooks=true,local=true,days=7,behavior=true};
            var cancel=CancellationToken.None;
            var json=new JavaScriptSerializer();
            string id="private-thread-keep-local",thread=InspectorHook.Hash(id),name="gemini-4-neon-medium";
            var folder=Path.Combine(root,"antigravity","brain",id,".system_generated","logs");
            Directory.CreateDirectory(folder);
            var file=Path.Combine(folder,"transcript.jsonl");
            var dir=Path.Combine(root,"journal");Directory.CreateDirectory(dir);
            LocalFiles.Save(Path.Combine(dir,"access.json"),options);
            Func<int,string> line=i=>json.Serialize(new{type="PLANNER_RESPONSE",status="done",step_index=i,created_at=now-20000+i,
                model=name,input_tokens=80,cache_read_tokens=20,output_tokens=30,tool_calls=new[]{new{arguments="private-arguments"}},
                thinking="只計數",content="private-body"});
            var all=new[]{0,1,2,3,0,1,2,0,1,2,3,4,0};
            Func<int,int,int,long,E> hook=(kind,inv,step,at)=>ActivityJournal.Hook(Encoding.UTF8.GetBytes(json.Serialize(
                new{conversationId=id,hookEventName=kind==0?"PreInvocation":"PostInvocation",invocationNum=inv,
                    initialNumSteps=step,modelName=name,lastUserInput="private-input"})),at);
            var h=new List<E>();
            for(int i=0;i<all.Length;i++){
                int step=191+i*2;
                var at=now-28000+i*2000;
                h.Add(hook(0,all[i],step,at));
                h.Add(hook(1,all[i],step,at+500+i));
                File.AppendAllText(file,line(step)+"\n");
            }
            var cache=Path.Combine(dir,ActivityJournal.Cache);
            LocalFiles.Save(cache,h.AsEnumerable().Reverse().ToArray());
            var reader=new AntigravityReader(true,dir);
            var local=reader.Collect(root,cancel);
            Check(local.Length==13 && local.All(x=>x.thread==thread),"13 complete records before a reset");
            InspectorMatch.StartSignal pulse=null;
            Func<E[],E[],AntigravityLinks,Row[]> build=(events,steps,locks)=>PartnerMatch.Build(steps.Concat(events),options,now,now-50000,out pulse,locks);
            var links=AntigravityLinks.Load(dir,h.ToArray());
            var joined=build(h.ToArray(),local,links);
            Check(joined.Length==13 && joined.All(x=>x.link!=null && x.finalized && x.reported==null) &&
                joined.Count(x=>x.nextInvocation==0)==3 && joined.Select(x=>x.epoch).Distinct().Count()==4,
                "13 completions, ten old matches plus three resets, four execution generations");
            Check(joined.Reverse().Select((r,i)=>r.ms==500+i && r.step==191+i*2).All(x=>x),"reused zero durations are isolated");
            Check(joined.All(x=>x.effortSource=="model-tier" && x.effort=="medium" && x.input==80 && x.cached==20 && x.output==30 &&
                x.thinkingChars==3 && x.toolCount==1 && x.hasThinking),"per-call metrics and provenance");
            reader.Last.Coverage(local,h.ToArray(),joined,options,now);
            Check(reader.Last.unpaired==0 && reader.Last.resetLinks==3 && reader.Last.finalized==13,"diagnostic totals");
            joined[0].project=InspectorHook.Hash("my-project");joined[0].work=InspectorHook.Hash("my-location");
            joined[0].title="private-title";joined[0].agent="private-agent";
            var snapshot=ActivityJournal.Read(dir,options,now);
            var later=hook(0,0,217,now-1000);
            ActivityJournal.Append(dir,later);
            links.Commit(dir,joined,snapshot,options,cancel);
            var saved=ActivityJournal.Read(dir,options,now);
            Check(saved.Length==27 && saved[0].key==later.key && saved[1].project==joined[0].project && saved[1].work==joined[0].work,
                "a hook arriving during scan is retained and project is hashed");
            Check(saved.Where(x=>x.state=="post").All(x=>x.cacheHitRatio==0.25 && x.elapsed>=500 && x.reported==null &&
                x.toolCount==1 && x.thinkingChars==3 && x.input==80 && x.effortSource=="model-tier" && x.epoch.HasValue),"cache projections");
            var raw=String.Join(" ",Directory.GetFiles(dir,"*.json",SearchOption.AllDirectories).Select(File.ReadAllText));
            Check(!raw.Contains("private-") && !raw.Contains("只計數") && !raw.Contains("my-location") && raw.Contains("toolCallCount")
                && raw.Contains("ag-local") && raw.Contains("offset"),"only safe projections in the three caches");
            var warm=new AntigravityReader(true,dir);
            var prior=warm.Collect(root,cancel);
            Check(prior.Length==13 && warm.Last.resumed==1 && warm.Last.bytes==0,"offset and independent local events survive restart");
            var loaded=AntigravityLinks.Load(dir,saved);
            var stable=build(saved,prior,loaded);
            Check(stable.Length==13 && stable.All(r=>r.finalized && r.effortSource=="model-tier") &&
                stable[0].link=="anchor" && stable[0].nextInvocation==0 && stable[0].ms==512 && pulse!=null,"later zero cannot detach a confirmed last step");
            var restarted=build(saved,prior,loaded);
            Check(stable.Select(x=>x.id).SequenceEqual(restarted.Select(x=>x.id)) && stable.Select(x=>x.epoch).SequenceEqual(restarted.Select(x=>x.epoch)),
                "reading confirmed results is idempotent");
            var same=hook(0,0,215,now-300);
            Check(build(saved.Concat(new[]{same}).ToArray(),prior,loaded).Any(x=>x.step==215 && x.ms==512 && x.finalized),
                "known pre-event remains attached after a duplicate start");
            var post=hook(1,0,217,now-100);
            ActivityJournal.Append(dir,post);
            Check(ActivityJournal.Read(dir,options,now).First().elapsed==900,"receiver writes bounded time for the new pair");
            var ambig=new[]{hook(0,0,191,now-8000),hook(0,0,191,now-1000),hook(1,0,191,now-20)};
            var failed=build(ambig,local,null).Single(x=>x.hook!=null);
            Check(failed.link==null && failed.pairReason=="duplicate" && !failed.ms.HasValue,"unconfirmed same-key collisions fail closed");
            var over=build(new[]{hook(0,0,191,now-21600001),hook(1,0,191,now-1)},local,null);
            Check(over.All(x=>x.ms==null),"six hours is excluded from duration baselines");
            var noStart=hook(1,0,191,now-50);noStart.initial=null;
            Check(build(new[]{h[0],h[8],noStart},local,null).All(x=>x.link==null && x.ms==null),"missing count never bridges repeated zero");
            var resp=build(new[]{h[0],h[1],h[8]},new[]{local.Single(x=>x.step==193)},null);
            Check(resp.Length==1 && resp[0].link=="range" && resp[0].untilStep==199,"single planner within a bounded reset");
            Check(build(new[]{h[0],h[1],h[8]},local.Where(x=>x.step==193 || x.step==195).ToArray(),null)
                .Single(x=>x.hook!=null).pairReason=="boundary","multiple intervening planner responses are not guessed across a reset");
            var foreign=local.Single(x=>x.step==191).Copy();foreign.origin="antigravity-ide";foreign.key=InspectorHook.Hash("ide-other");
            Check(build(saved,local.Concat(new[]{foreign}).ToArray(),loaded).Any(x=>x.initial==191 && x.pairReason=="clients"),
                "new evidence of a client collision prevents false attribution");
            File.AppendAllText(file,line(217));
            Check(warm.Collect(root,cancel).Length==13 && warm.Last.incomplete==1,"unterminated last row is not cached as complete");
            var restartedTail=new AntigravityReader(true,dir);
            File.AppendAllText(file,"\n");
            Check(restartedTail.Collect(root,cancel).Length==14 && restartedTail.Last.bytes==1 && restartedTail.Last.incomplete==0,
                "resume partial line from original bytes without cached text");
            string huge=new string('x',1250000);
            File.AppendAllText(file,"{\"type\":\"TOOL_RESULT\",\"content\":\""+huge+"\"}\n"+
                line(219).Replace("private-arguments",huge)+"\n"+line(221)+"\n");
            var progress=new AntigravityReader(true,dir,7,196608);
            int passes=0;var rows=progress.Collect(root,cancel);
            Check(progress.Last.pending==1 && progress.Last.bytes<=196608,"bounded work per background pass");
            while(progress.Last.pending!=0 && ++passes<30)rows=progress.Collect(root,cancel);
            Check(rows.Length==16 && rows.Any(x=>x.step==219 && x.toolCount==1) && rows.Any(x=>x.step==191) &&
                progress.Last.invalid==0 && progress.Last.pending==0,"megabyte tool argument and tool output do not truncate the conversation");
            Check(progress.Collect(root,cancel).Length==16 && progress.Last.bytes==0,"idle refresh reads no transcript data");
            Check(Directory.GetFiles(Path.Combine(dir,"step-index"),"*.json").All(x=>new FileInfo(x).Length<32000),
                "index size independent of large tool argument size");
            File.WriteAllText(file,line(301)+"\n");
            Check(progress.Collect(root,cancel).Single().step==301,"truncation rebuilds only affected file");
            File.WriteAllText(file,line(302)+"\n");
            Check(new AntigravityReader(true,dir).Collect(root,cancel).Single().step==302,"replaced file with same length");
            for(int i=0;i<34;i++){
                string other=Path.Combine(root,"antigravity","brain","topic"+i,".system_generated","logs");
                Directory.CreateDirectory(other);File.WriteAllText(Path.Combine(other,"transcript.jsonl"),line(1)+"\n");
            }
            var cold=new AntigravityReader(false,dir);
            Check(cold.Collect(root,cancel).Length==35 && cold.Last.limited==0 && cold.Last.resumed==0,
                "all recent files beyond 32, behavior toggle invalidates old projections");
            Check(cold.Collect(root,cancel).All(x=>x.thinkingChars==null && x.cached==null && x.toolCount==null),"no behavior metadata after toggle");
            // Long transcript with a sparse hook history: the user's old
            // starting step must not fall out of the rolling history.
            File.WriteAllLines(file,Enumerable.Range(0,13).Select(i=>line(191+i*2)).Concat(Enumerable.Range(216,2100).Select(line)));
            var longReader=new AntigravityReader(true,dir);
            var recent=longReader.Collect(root,cancel,h.ToArray());
            Check(recent.Any(x=>x.step==191) && recent.Any(x=>x.step==2315) &&
                build(h.ToArray(),recent.Where(x=>x.step<=215).ToArray(),AntigravityLinks.Load(dir,saved)).Count(r=>r.finalized)==13,
                "protected recent hook anchors survive 2100 planner responses");
            var continued=new AntigravityReader(true,dir);
            Check(continued.Collect(root,cancel,h.ToArray()).Length==recent.Length && continued.Last.resumed==35 &&
                continued.Last.bytes==0,"warm restart retains long file anchors and counters");
            AntigravityReader.Clear(dir);
            Check(!Directory.GetFiles(Path.Combine(dir,"step-index")).Any() && File.Exists(file),"clear only deletes QuotaDesk index files");
        }
    }
}
#endif
