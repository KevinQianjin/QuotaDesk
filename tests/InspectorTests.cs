#if LIQUID
using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;
using System.Collections.Generic;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private static void MonitorContract()
        {
            var p=new MonitorPrefs{quiet=true,model="model-a",effort="high",delay=5};
            Check(p.Valid() && p.Muted(DateTime.Today.AddMinutes(20)) && !p.Muted(DateTime.Today.AddHours(10)),"quiet hours cross midnight");
            Check(InspectorSessions.Effort("ultra")=="ultra" && InspectorSessions.Effort("persistent")=="persistent" &&
                InspectorSessions.Effort("invented")==null,"recognize supported effort settings");
            var first=new InspectorMatch.Record{at=10000,id="a",thread="t",request="model-a",effort="high",window=475000};
            var second=new InspectorMatch.Record{at=11500,id="b",thread="t",request="model-b",effort="low",window=258400};
            var other=new InspectorMatch.Record{at=11000,id="c",thread="s",request="model-b",effort="max"};
            p.thread="t";
            var rows=new[]{second,other,first};
            MonitorRules.Analyze(rows,p,true);
            Check(second.flags.SequenceEqual(new[]{"expected","model","down","context"}) && !other.flags.Any(),"watch one thread and compare same-thread changes");
            var a=new MonitorAlerts();
            a.Update(rows,false,p,12000);
            Check(a.Take(p,30000)==null,"historical notices not replayed");
            a=new MonitorAlerts();a.Update(new[]{first},false,p,10000);
            a.Update(rows,false,p,12000);
            Check(a.Take(p,16000)==null && a.Take(p,17000).kind=="expected" && a.Take(p,18000)==null,"delay and coalesce");
            a.Update(rows,false,p,20000);Check(a.Take(p,30000)==null,"no repeat");
            var follow=new InspectorMatch.Record{at=12000,id="d",thread="t",request="model-b",effort="low",window=258400};
            var batch=new[]{follow,second,first};
            var transitions=new MonitorPrefs{alerts=new[]{"model","down"},delay=5};
            MonitorRules.Analyze(batch,transitions,true);
            a=new MonitorAlerts();a.Update(new[]{first},false,transitions,10000);
            a.Update(batch,false,transitions,13000);
            a.Update(batch,false,transitions,17000);
            Check(a.Take(transitions,18000).id==second.id && a.Take(transitions,18001)==null,"rapid later calls do not lose the transition or repeat it");
            var connections=new MonitorPrefs{alerts=new[]{"offline","online"},delay=5};
            a=new MonitorAlerts();a.Update(rows,false,connections,11000);
            a.Update(rows,true,connections,13000);a.Update(rows,false,connections,14000);
            Check(a.Take(connections,18000)==null && a.Take(connections,19000).kind=="online","a restored source cancels the queued offline alert");
            a.Update(rows,true,connections,21000);
            Check(a.Take(connections,26000).kind=="offline","source interruption after delay");
            a.Update(rows,false,connections,27000);
            Check(a.Take(connections,33000)==null,"repeated online notifications respect cooldown");
            var samples=Enumerable.Range(0,23).Select(i=>new InspectorMatch.Record{at=i,id=i.ToString(),thread="t",request="model-a",work="default",effort="high",origin="desktop",exact=true,reasoning=i<20?200:30,ms=i<20?100:400}).Reverse().ToArray();
            MonitorRules.Analyze(samples,p,true);
            Check(samples[0].flags.SequenceEqual(new[]{"reason","slow"}),"three consecutive outliers vs 20 samples");
            samples[0].reasoning=0;MonitorRules.Analyze(samples,p,true);
            Check(!samples[0].flags.Contains("reason"),"unreported reasoning may be zero");
            MonitorRules.Analyze(samples,p,false);Check(!samples[0].flags.Any(),"disable behavior");
            second.effort="persistent";MonitorRules.Analyze(rows,p,true);
            Check(second.flags.Contains("change") && !second.flags.Contains("down"),"no ranking persistent");
        }
        private static void InspectorContract(string testFolder)
        {
            string root=Path.Combine(testFolder,"inspection"),codex=Path.Combine(root,".codex"),
                sessions=Path.Combine(codex,"sessions"),dir=Path.Combine(root,"store");
            Directory.CreateDirectory(dir);
            Directory.CreateDirectory(Path.Combine(sessions,"2026","02","20"));
            MonitorContract();
            CodexConversations(Path.Combine(dir,"codex-conversations"));
            PartnerContract(Path.Combine(dir,"partners"));
            var config=Path.Combine(dir,"settings.json");
            var json=new JavaScriptSerializer();
            string at="2026-01-04T12:31:10.123Z";
            Func<string,object,string> line=(kind,payload)=>json.Serialize(new {timestamp=at,ordinal=3,type=kind,payload=payload})+"\r\n";
            var meta=line("session_meta",new {id="primary",session_id="primary",thread_source="user",originator="Codex Desktop",cwd="private-path"});
            var ctx=line("turn_context",new{turn_id="turn-one",model="gpt-5.4",effort="high",collaboration_mode=new{mode="default"},instructions="private-message"});
            var usage=new {input_tokens=1200,output_tokens=800,reasoning_output_tokens=516};
            var legacy=line("event_msg",new{type="token_count",info=new{last_token_usage=usage}});
            var row=line("token_usage_record",new {thread_id="primary",session_id="primary",turn_id="turn-one",response_id="completed-one",model="gpt-5.4",usage=usage});
            var report=line("response.completed",new{thread_id="primary",turn_id="turn-one",response=new{id="completed-one",status="completed",model="gpt-5.4-mini",reasoning=new {effort="medium"}}});
            string file=Path.Combine(sessions,"2026","02","20","rollout-1.jsonl");
            var bad=line("response_item",new{type="message",text="private-message model_reroute"});
            string data=meta+bad+ctx+legacy+"{malformed}\n"+row+row;
            File.WriteAllText(file,data+report.TrimEnd(),new UTF8Encoding(false));
            var reader=new InspectorSessions();
            var local=reader.Collect(sessions,CancellationToken.None);
            Check(local.Count==4 && local.All(e=>e.origin=="desktop"),"inspector reads ordinal lines and skips unfinished writes");
            var settings=InspectorOptions.Read(dir);
            Check(!settings.Active && !settings.Hooks && settings.Folder==null,"inspector opt-in");
            settings.Folder=sessions;settings.Official=true;settings.Behavior=true;
            settings.Monitor=json.Deserialize<MonitorPrefs>(json.Serialize(new MonitorPrefs{
                thread=InspectorHook.Hash("example"),level=3,volume=35,effort="persistent",pin=true
            }));
            settings.Days=14;
            LocalFiles.Save(config,settings);
            var restored=InspectorOptions.Read(dir);
            Check(restored.RetainDays==14 && restored.Monitor.Valid() && restored.Monitor.pin &&
                restored.Monitor.level==3 && restored.Monitor.volume==35 && restored.Monitor.effort=="persistent" &&
                restored.Monitor.thread==settings.Monitor.thread,"WebView settings survive local storage");
            settings.Days=7;
            var records=InspectorMatch.Build(settings,local,new HookSample[0]);
            var r=records.Single();
            Check(r.request=="gpt-5.4" && r.effort=="high" && r.reasoning==516 && r.duplicates==1,"local request never becomes response");
            Check(!json.Serialize(records).Contains("private-") && !json.Serialize(records).Contains("turn-one") && !json.Serialize(records).Contains("completed-one"),"no private context in web snapshot");
            File.AppendAllText(file,"\n");
            var withReport=reader.Collect(sessions,CancellationToken.None);
            r=InspectorMatch.Build(settings,withReport,new HookSample[0]).Single();
            Check(withReport.Count==local.Count && r.request=="gpt-5.4" && !json.Serialize(r).Contains("mini"),"skip response even when explicit");
            string ongoing=Path.Combine(sessions,"rollout-append.jsonl");
            string newer=line("turn_context",new{turn_id="turn-two",model="gpt-5.4",effort="ultra",model_context_window=245000});
            string more=row.Replace("turn-one","turn-two").Replace("completed-one","completed-two");
            File.WriteAllText(ongoing,meta.Replace("primary","second")+newer+more.Replace("primary","second").TrimEnd(),new UTF8Encoding(false));
            var before=reader.Collect(sessions,CancellationToken.None);
            Check(before.Count==5 && before.Count(e=>e.type=="context")==2,"ignore partial trailing JSON record");
            File.AppendAllText(ongoing,"\n");
            var after=reader.Collect(sessions,CancellationToken.None);
            var appended=InspectorMatch.Build(settings,after,new HookSample[0]).Single(v=>v.thread==InspectorHook.Hash("second"));
            Check(after.Count==6 && appended.request=="gpt-5.4" && appended.effort=="ultra" && appended.window==245000,
                "incremental reader keeps turn context and appends complete metadata once");
            File.WriteAllText(ongoing,meta.Replace("primary","second")+newer.Replace("ultra","low")+more.Replace("primary","second")+new string(' ',400)+"\n",new UTF8Encoding(false));
            after=reader.Collect(sessions,CancellationToken.None);
            Check(after.Count==6 && after.Any(e=>e.effort=="low") && !after.Any(e=>e.effort=="ultra"),"rewrite invalidates stale context");
            File.Delete(ongoing);
            Check(reader.Collect(sessions,CancellationToken.None).Count==local.Count,"evict deleted file");
            foreach(string unrelated in new[]{report.Replace("primary","foreign"),report.Replace("turn-one","turn-other"),report.Replace("completed-one","another"),report.Replace("\"completed\"","\"failed\"")}){
                using(var src=new MemoryStream(Encoding.UTF8.GetBytes(data+unrelated))){
                    r=InspectorMatch.Build(settings,InspectorSessions.Read(src,src.Length,CancellationToken.None).ToList(),new HookSample[0]).Single();
                    Check(r.request=="gpt-5.4","unmatched reply is ignored");
                }
            }
            // Some desktop app-server builds leave model out of token_usage_record.
            var withoutModel=line("token_usage_record",new{thread_id="primary",turn_id="turn-one",session_id="primary",response_id="a",usage=usage});
            var complete=line("event_msg",new{type="task_complete",turn_id="turn-one",duration_ms=4501,time_to_first_token_ms=1388});
            var applied=line("event_msg",new{type="thread_settings_applied",thread_id="primary",thread_settings=new{model="gpt-5.4",reasoning_effort="medium"}});
            using(var src=new MemoryStream(Encoding.UTF8.GetBytes(meta+ctx.Replace("\"effort\"","\"reasoning_effort\"")+applied+withoutModel+complete+
                applied.Replace("gpt-5.4","other")))){
                r=InspectorMatch.Build(settings,InspectorSessions.Read(src,src.Length,CancellationToken.None).ToList(),new HookSample[0]).Single();
                Check(r.settingModel=="gpt-5.4" && r.settingEffort=="medium" && r.effort=="high" && r.request==null,
                    "thread snapshot and turn remain separate from a request and reply");
            }
            using(var src=new MemoryStream(Encoding.UTF8.GetBytes(meta+ctx+withoutModel+legacy+complete))){
                r=InspectorMatch.Build(settings,InspectorSessions.Read(src,src.Length,CancellationToken.None).ToList(),new HookSample[0]).Single();
                Check(r.request==null && r.turnModel=="gpt-5.4" && r.effort=="high","turn setting is separate from a missing request model");
                Check(r.turnMs==4501 && r.firstMs==1388 && r.ms==null && r.lastInTurn,"turn duration stays separate from request timing");
            }
            using(var src=new MemoryStream(Encoding.UTF8.GetBytes(meta.Replace("\"user\"","\"subagent\"")+ctx+row))){
                Check(!InspectorSessions.Read(src,src.Length,CancellationToken.None).Any(),"skip child thread");
            }
            using(var src=new MemoryStream(Encoding.UTF8.GetBytes((meta+ctx+legacy).Replace("\"ordinal\":3,","")))){
                r=InspectorMatch.Build(settings,InspectorSessions.Read(src,src.Length,CancellationToken.None).ToList(),new HookSample[0]).Single();
                Check(r.legacy && !r.exact && r.effort=="high" && r.reasoning==516,"legacy counts stay turn-level");
            }
            long now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var post=json.Serialize(new{hook_event_name="PostModelRequest",session_id="primary",thread_id="primary",turn_id="turn-one",
                request_id="generation",kind="sampling",attempt_number=2,model="gpt-5.4",status="completed",response_id="completed-one",token_usage=usage,
                error="private-error",cwd="private-path",transcript_path="private-transcript"});
            var pre=post.Replace("PostModelRequest","PreModelRequest");
            Action<string,long> receive=(s,when)=>{using(var input=new MemoryStream(Encoding.UTF8.GetBytes(s)))InspectorHook.Receive(input,dir,when);};
            LocalFiles.Save(config,settings);
            receive(post,now);
            string cache=Path.Combine(dir,InspectorHook.Cache);
            Check(!File.Exists(cache),"disabled hook stores nothing");
            settings.Hooks=true;LocalFiles.Save(config,settings);
            var start=InspectorHook.Parse(Encoding.UTF8.GetBytes(pre),now,true);
            var onlyStart=new[]{start};
            var signal=InspectorMatch.RecentStart(settings,local,onlyStart,now-10,now);
            Check(signal!=null && signal.effort=="high" && signal.model=="gpt-5.4" && signal.Fresh(now+4999) &&
                !signal.Fresh(now+5000) && !signal.Fresh(now-1),"start is a bounded observation with same-turn effort");
            var stable=InspectorMatch.Build(settings,local,onlyStart).Single();
            Check(stable.effort=="high" && stable.hook==null && !InspectorMatch.Build(settings,new List<InspectionEvent>(),onlyStart).Any(),
                "a start cannot replace a stable record, enter history, or act as a second source");
            Check(InspectorMatch.RecentStart(settings,local,onlyStart,now-10000,now+9000)==null,
                "idle after nine seconds even if a post never arrives");
            Check(InspectorMatch.RecentStart(settings,local,onlyStart,now+1,now+2)==null &&
                InspectorMatch.RecentStart(settings,local,onlyStart,now-8,now-1)==null,"no startup replay or future start");
            var duplicate=InspectorHook.Parse(Encoding.UTF8.GetBytes(pre),now-9000,true);
            Check(InspectorMatch.RecentStart(settings,local,new[]{start,duplicate},now-10000,now)==null,
                "duplicate start cannot renew the signal");
            var finished=InspectorHook.Parse(Encoding.UTF8.GetBytes(post),now-8,true);
            Check(InspectorMatch.RecentStart(settings,local,new[]{start,finished},now-100,now)==null,
                "late asynchronous start does not undo completed attempt");
            finished.Attempt=1;
            Check(InspectorMatch.RecentStart(settings,local,new[]{start,finished},now-100,now)!=null,
                "previous attempt does not suppress new retry");
            var otherTurn=new InspectionEvent{thread=start.Thread,turn=InspectorHook.Hash("different"),at=now+1,type="local"};
            var later=new List<InspectionEvent>{otherTurn};
            Check(InspectorMatch.RecentStart(settings,later,onlyStart,now-10,now+2)!=null,"another turn cannot clear the signal");
            later.Add(new InspectionEvent{thread=start.Thread,turn=start.Turn,at=now+1,type="local"});
            Check(InspectorMatch.RecentStart(settings,later,onlyStart,now-10,now+2)==null,"same-turn local usage clears the signal");
            foreach(var end in new[]{complete,line("event_msg",new{type="turn_complete",turn_id="turn-one"}),
                line("event_msg",new{type="turn_aborted"})}){
                using(var src=new MemoryStream(Encoding.UTF8.GetBytes(meta+ctx+end))){
                    var closed=InspectorSessions.Read(src,src.Length,CancellationToken.None).ToList();
                    Check(InspectorMatch.RecentStart(settings,closed,onlyStart,now-10,now)==null,"turn end takes precedence over delayed start");
                }
            }
            foreach(var blocked in new[]{post.Replace("sampling","background_compaction"),post.Replace("\"completed\"","\"failed\""),post.Replace("\"completed\"","\"cancelled\""),post.Replace("{\"hook_event_name","{\"agent_id\":\"child\",\"hook_event_name")})receive(blocked,now);
            Check(!File.Exists(cache),"exclude failed, cancelled, compaction and child hooks");
            receive(pre.Replace("\"attempt_number\":2","\"attempt_number\":1"),now-9000);
            receive(post,now);
            receive(pre,now-3200);
            var samples=InspectorHook.Read(dir,now);
            Check(samples.Length==3 && !File.ReadAllText(cache).Contains("private-") && !File.ReadAllText(cache).Contains("primary"),"hook cache minimized");
            r=InspectorMatch.Build(settings,local,samples).Single();
            Check(MonitorRules.State(r)=="match" && r.ms==3200 && r.attempt==2 && r.hook!=null && r.local!=null && !r.usageConflict && r.input==1200,"match successful hook attempt and local observation once");
            var single=InspectorMatch.Build(settings,new List<InspectionEvent>(),samples).Single();
            Check(single.request=="gpt-5.4" && single.effort==null && MonitorRules.State(single)=="single",
                "unavailable local records preserve hook model and never infer effort");
            var localOnly=settings.Copy();localOnly.Hooks=false;
            var only=InspectorMatch.Build(localOnly,local,samples).Single();
            Check(only.hook==null && only.effort=="high" && MonitorRules.State(only)=="single","local reader excludes cached hooks");
            var hooksOnly=settings.Copy();hooksOnly.Folder=null;
            Check(InspectorMatch.RecentStart(settings,local,samples,now-10000,now)==null &&
                InspectorMatch.RecentStart(localOnly,local,onlyStart,now-10,now)==null &&
                InspectorMatch.RecentStart(hooksOnly,local,onlyStart,now-10,now).effort==null,"closed and disabled sources do not supply activity or effort");
            only=InspectorMatch.Build(hooksOnly,local,samples).Single();
            Check(only.local==null && only.effort==null,"hooks reader excludes context even if supplied");
            samples.First(h=>!h.Before).Output=9;
            r=InspectorMatch.Build(settings,local,samples).Single();
            Check(r.usageConflict && r.output==null,"source conflict independent of response");
            samples.First(h=>!h.Before).Model="gpt-5.4-mini";
            r=InspectorMatch.Build(settings,local,samples).Single();
            Check(r.modelConflict && r.request==null && r.effort==null,"model conflict cannot pick a winner");
            samples=InspectorHook.Read(dir,now);
            samples.First(h=>!h.Before).Response=InspectorHook.Hash("other");
            Check(InspectorMatch.Build(settings,local,samples).Length==2,"no time-based cross match");
            settings.Behavior=false;
            r=InspectorMatch.Build(settings,local,InspectorHook.Read(dir,now)).Single();
            Check(r.ms==null && r.reasoning==null && r.hook.reasoning==null,"behavior switch hides analytics");
            settings.Behavior=true;settings.Official=false;
            r=InspectorMatch.Build(settings,withReport,InspectorHook.Read(dir,now)).Single();
            Check(r.reasoning==516,"official switch excludes service fields");
            settings.Paused=true;LocalFiles.Save(config,settings);receive(post,now);
            Check(InspectorMatch.RecentStart(settings,local,onlyStart,now-10,now)==null,"pause hides start signal");
            Check(InspectorHook.Read(dir,now).Length==3 && !InspectorMatch.Build(settings,local,samples).Any(),"pause stops capture");
            Check(InspectorHook.Read(dir,now+86400000L*8).Length==0,"cache age limit");
            var setup=new InspectorSetup(dir,codex);
            Check(setup.Status()=="absent","new setup");
            setup.Install(false);
            Check(setup.Status()=="installed" && File.Exists(Path.Combine(dir,InspectorHook.Helper)) &&
                setup.Snippet.Contains("PreModelRequest") && setup.Snippet.Contains("PostModelRequest") && !setup.Snippet.Contains("trust"),"reviewable hooks");
            setup.Remove();File.WriteAllText(setup.FileName,"{\"hooks\":{}}");
            Check(setup.Status()=="existing","detect existing hook configuration");
            setup.Install(true);
            bool rejected=false;
            try{setup.Remove();}catch(InvalidOperationException){rejected=true;}
            Check(rejected && File.ReadAllText(setup.FileName)=="{\"hooks\":{}}" && File.ReadAllText(file)==data+report.TrimEnd()+"\n","preserve user configuration and Codex files");
        }
    }
}
#endif
