#if LIQUID
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private static void PartnerContract(string root)
        {
            Directory.CreateDirectory(root);
            var access=new ActivityAccess{local=true,hooks=true};
            long now=ActivityJournal.Now;
            InspectorMatch.StartSignal signal;
            var json=new JavaScriptSerializer();
            Func<object,byte[]> bytes=x=>Encoding.UTF8.GetBytes(json.Serialize(x));
            Func<string,ActivityDatum> hook=type=>ActivityJournal.Hook(bytes(new{
                hookEventName=type,conversationId="fixture-thread",rootConversationId="fixture-root",
                modelName="gemini-abc",invocationNum=2,initialNumSteps=3,lastUserInput="secret"}),now-100);
            var post=hook("PostInvocation");
            var pre=hook("PreInvocation");pre.at=now-600;
            Check(post.Child && post.Valid(now) && post.thread==InspectorHook.Hash("fixture-thread"),"child hook has only local digests");
            bool missing;
            var data=bytes(new{step_index=2,type="agent_response",created_at=now,model="gemini-abc",thinking="secret",
                error=(string)null,content=new{other="secret"},input_tokens=80,cache_read_tokens=20,output_tokens=30});
            var local=AntigravityReader.Parse(data,post.thread,"antigravity",out missing);
            Check(!missing && local.hasThinking && local.effort==null && local.state=="done" && local.output==30,"thinking presence never supplies effort");
            var reduced=AntigravityReader.Parse(data,post.thread,"antigravity",out missing,false);
            Check(reduced.thinkingChars==null && !reduced.hasThinking && reduced.cached==null && reduced.input==80,"disabled behavior skips thinking and cache fields at projection");
            Check(!json.Serialize(new[]{local,post}).Contains("secret") && !json.Serialize(post).Contains("fixture-"),"omit private text and original IDs");
            var rows=PartnerMatch.Build(new[]{local,pre,post},access,now,now-1000,out signal);
            Check(rows.Length==2 && signal==null && rows.All(r=>!r.exact),"same index and time cannot link a transcript step");
            PartnerMatch.Build(new[]{pre},access,now,now-1000,out signal);
            Check(signal!=null && signal.Fresh(now) && !signal.Fresh(now+5000),"a start pulse expires even without a terminal hook");
            local.invocation=2;local.initial=3;
            rows=PartnerMatch.Build(new[]{local,pre,post},access,now,now-1000,out signal);
            Check(rows.Length==1 && rows[0].child && rows[0].ms==500 && MonitorRules.State(rows[0])=="match","explicit unique local link");
            local.model="gemini-alt";
            rows=PartnerMatch.Build(new[]{local,pre,post},access,now,now-1000,out signal);
            var prefs=new MonitorPrefs{delay=0};
            MonitorRules.Analyze(rows,prefs,true);
            var alerts=new MonitorAlerts();
            alerts.Update(new InspectorMatch.Record[0],false,prefs,now-1000);
            alerts.Update(rows,false,prefs,now);
            Check(MonitorRules.State(rows[0])=="conflict" && alerts.Take(prefs,now)==null,"child conflict is visible but quiet by default");
            rows=PartnerMatch.Build(new[]{local,pre,post,hook("PostInvocation")},access,now,now-1000,out signal);
            Check(rows.All(r=>!r.exact),"ambiguous keys never link");
            var choice=ActivityJournal.Selection(bytes(new{conversation_id="fixture-thread",model=new{id="gemini-abc",effort="high"}}),now);
            access.statusLine=true;
            rows=PartnerMatch.Build(new[]{choice,post},access,now,now-1000,out signal);
            Check(rows.Length==2 && rows.Any(r=>r.request==null && r.turnModel=="gemini-abc" && r.effort=="high"),"status line remains a separate selection");
            TestStepLinks(now,access);
            AntigravityRecovery(Path.Combine(root,"recovery"));
            AntigravityOpen(Path.Combine(root,"open-tail"));
            ParameterBadges();
            SummaryChecks(root);
            Task.Run(()=>TestLookupKeys()).GetAwaiter().GetResult();
            var folder=Path.Combine(root,"antigravity-cli","brain","fixture-thread",".system_generated","logs");
            Directory.CreateDirectory(folder);
            var file=Path.Combine(folder,"transcript.jsonl");
            File.WriteAllBytes(file,data);
            var reader=new AntigravityReader();
            Check(!reader.Collect(root,CancellationToken.None).Any() && reader.Last.incomplete==1,"wait for the complete line");
            File.AppendAllText(file,"\n");
            Check(reader.Collect(root,CancellationToken.None).Single().thread==post.thread && reader.Collect(root,CancellationToken.None).Length==1,"incremental tail and conversation identity");
            var cache=Path.Combine(root,ActivityJournal.Cache);
            ActivityJournal.Append(root,post);
            Check(!File.Exists(cache),"no cache before opt-in");
            LocalFiles.Save(Path.Combine(root,"access.json"),access);
            ActivityJournal.Append(root,post);
            Check(ActivityJournal.Read(root,access,now).Length==1 && !File.ReadAllText(cache).Contains("secret"),"projected metadata only");
            access.paused=true;
            LocalFiles.Save(Path.Combine(root,"access.json"),access);
            ActivityJournal.Append(root,pre);
            Check(ActivityJournal.Read(root,access,now).Length==1 && PartnerMatch.Build(new[]{local},access,now,now,out signal).Length==0,"pause blocks both reading and new writes");
            access.paused=false;
            // Synchronous fixture waits cannot run on the WinForms dispatcher.
            Task.Run(()=>TestObservedApi(root,access)).GetAwaiter().GetResult();
        }
        private static void TestStepLinks(long now,ActivityAccess access)
        {
            var json=new JavaScriptSerializer();
            Func<object,byte[]> bytes=o=>Encoding.UTF8.GetBytes(json.Serialize(o));
            string thread=InspectorHook.Hash("thread");
            Func<string,int,int?,long,string,ActivityDatum> hook=(kind,num,initial,at,name)=>ActivityJournal.Hook(bytes(new{
                hookEventName=kind+"Invocation",conversationId="thread",modelName=name,invocationNum=num,initialNumSteps=initial}),at);
            const string name1="gemini-4-neon-medium";
            var pre=hook("Pre",3,10,now-17000,name1);
            var post=hook("Post",3,10,now-505,name1);
            var next=hook("Pre",4,14,now-500,"gemini-4-neon-low");
            bool missing;
            Func<int,ActivityDatum> step=i=>AntigravityReader.Parse(bytes(new{step_index=i,type="PLANNER_RESPONSE",created_at=now-600,
                model=name1,input_tokens=100,output_tokens=12,cache_read_tokens=34,thinking="只計數",tool_calls=new[]{new{args="private"}}}),thread,"antigravity",out missing);
            InspectorMatch.StartSignal signal=null;
            Func<ActivityDatum[],InspectorMatch.Record[]> build=items=>PartnerMatch.Build(items,access,now,now-18000,out signal);
            var x=step(10);var y=step(12);
            var r=build(new[]{pre,post,x,y,next}).Single();
            Check(r.ms==16495 && r.steps.Length==2 && r.input==200 && r.output==24 && r.cached==68 && r.thinkingChars==6 &&
                r.toolCount==2 && !r.exact && r.link=="range" && MonitorRules.State(r)=="linked","bounded multi-step link, duration and local counters");
            Check(!json.Serialize(r).Contains("只計數") && !json.Serialize(r).Contains("private"),"no text, tool arguments or raw paths in links");
            Check(r.effort=="medium" && r.effortSource=="model-tier" && signal.effort=="low" && r.reported==null,"suffix comes from the local model only");
            Check(build(new[]{pre,post,x}).Single().link=="anchor" && build(new[]{pre,post,y}).Length==2,"latest post uses only a unique first planner step");
            Check(build(new[]{pre,post,x,next,step(14)}).Length==2,"next anchor excluded");
            Check(build(new[]{pre,post,x,next,step(10)}).All(z=>z.link==null),"duplicate step rejected");
            Check(build(new[]{pre,post,x,next,pre}).All(z=>z.link==null),"duplicate hook rejected");
            Check(build(new[]{pre,post,x,hook("Pre",5,14,now-1,name1)}).Length==2,"missing invocation boundary");
            var other=step(11);other.thread=InspectorHook.Hash("other");
            Check(build(new[]{pre,post,other,next}).Length==2,"no cross conversation links");
            other=step(11);other.origin="antigravity-ide";
            Check(build(new[]{pre,post,x,other,next}).All(z=>z.link==null),"ambiguous clients remain separate");
            other=step(12);other.invocation=4;
            Check(build(new[]{pre,post,other,next}).Length==2,"do not override contradictory invocation");
            var after=hook("Post",4,null,now-1,"gemini-4-neon-low");
            var all=build(new[]{pre,post,x,next,after});
            MonitorRules.Analyze(all,new MonitorPrefs(),true);
            Check(all[0].ms==null && all[0].flags.Contains("down"),"missing initial cannot time by invocation alone, suffix still indicates downgrade");
            other=step(11);other.effort="xhigh";
            r=build(new[]{other}).Single();
            Check(r.effort=="xhigh" && r.effortConflict && r.tier=="medium" && r.effortSource=="explicit","explicit effort wins, tier mismatch visible");
            Check(ActivityDatum.Tier("gemini-xhigh")=="xhigh" && ActivityDatum.Tier("gemini-high-preview")==null,"only terminal tiers");
            access.behavior=false;
            r=build(new[]{pre,post,x,y,next}).Single();
            Check(r.effort=="medium" && r.input==200 && r.cached==null && r.thinkingChars==null && r.toolCount==null && r.ms==null &&
                !r.steps[0].hasThinking,"behavior off also hides step details");
            access.behavior=true;
            access.hooks=false;
            Check(build(new[]{pre,post,x,y,next}).Length==2 && signal==null,"independent transcript only mode");
            access.hooks=true;
            // Ten starts, nine completed calls and a separate local planner
            // stream, without any shared invocation field on transcript steps.
            var hooks=new List<ActivityDatum>();
            var records=new List<ActivityDatum>();
            for(int i=0;i<10;i++){
                hooks.Add(hook("Pre",i,2*i,now-10000+i*1000,name1));
                if(i==9)break;
                hooks.Add(hook("Post",i,2*i,now-9500+i*1000,name1));
                records.Add(step(2*i+1));
            }
            var combined=build(records.Concat(hooks).ToArray());
            var coverage=new AntigravityReader.Stats();
            coverage.Coverage(records.ToArray(),hooks.ToArray(),combined,access,now);
            Check(combined.Length==9 && combined.All(z=>z.link=="range" && z.ms==500 && !z.exact && z.input==100 && z.effort=="medium") &&
                coverage.steps==9 && coverage.pre==10 && coverage.post==9 && coverage.linked==9 && coverage.exact==0 && signal!=null,
                "10 starts, nine ends, nine transcript rows give nine linked records and one start pulse");
            var mismatched=hook("Post",3,11,now-505,name1);
            var open=build(new[]{pre,mismatched,x,next});
            Check(open.Length==2 && open.All(z=>z.ms==null && z.link==null),"different initial counts never pair by invocation alone");
            var series=Enumerable.Range(0,23).Select(i=>new InspectorMatch.Record{result="done",origin="ag-hook",thread=thread,
                local=new InspectorMatch.Source(),request=name1,effort="medium",ms=i>=20?220:100,thinkingChars=i>=20?10:80,
                input=100,cached=i>=20?1:80}).Reverse().ToArray();
            MonitorRules.Analyze(series,new MonitorPrefs(),true);
            Check(new[]{"thinking","slow","cache"}.All(f=>series[0].flags.Contains(f)),"independent behavior trends");
            series[0].toolCount=1;MonitorRules.Analyze(series,new MonitorPrefs(),true);
            Check(!series[0].flags.Contains("thinking"),"tool calls excluded from thinking trend");
        }
        private static void TestObservedApi(string root,ActivityAccess access)
        {
            var events=new List<ActivityDatum>();
            MonitorCall.DeepSeek=events.Add;
            try{
                var project=Project(root);
                var store=new RelayStore(Path.Combine(root,"ledger"));
                store.Put(project);
                var transport=new MeterTransport{FinishReason="stop"};
                using(var api=new RelayApi(store,s=>new Connection("fixture","not-a-real-key"),transport)){
                    var input=new object[]{new Dictionary<string,object>{{"role","user"},{"content","private"}}};
                    var rate=project.Rates.Single(x=>x.Service==Services.DeepSeek);
                    api.Send(project,rate,"fake","task",input,16,null,CancellationToken.None).GetAwaiter().GetResult();
                    api.Send(project,rate,"fake","task",input,16,s=>Task.FromResult(true),CancellationToken.None).GetAwaiter().GetResult();
                    transport.FinishReason="length";
                    api.Send(project,rate,"fake","task",input,16,null,CancellationToken.None).GetAwaiter().GetResult();
                    api.Send(project,project.Rates.First(),"fake","task",input,16,null,CancellationToken.None).GetAwaiter().GetResult();
                    Check(transport.Calls==4 && events.Count==3 && events.Take(2).All(e=>e.reported==rate.Model && e.state=="done" && e.cached==10) &&
                        events.Last().state=="incomplete","one event per DeepSeek JSON or SSE call, including truncated output, never Kimi");
                    Check(!RelayJson.Encode(events).Contains("private") && !RelayJson.Encode(events).Contains("test-response"),"no prompt or remote ID in monitor data");
                }
                Func<string,string,object> part=(id,model)=>RelayJson.Decode<object>(RelayJson.Encode(new{id=id,model=model,choices=new object[0]}));
                var call=MonitorCall.Begin(true,"project-id","task","deep-one","max");
                Check(MonitorCall.RecentApiStart(ActivityJournal.Now).model=="deep-one" && MonitorCall.RecentApiStart(ActivityJournal.Now+5000)==null,
                    "DeepSeek request indicator is short-lived");
                call.Chunk(part("r","deep-two"));call.Finish("done");
                Check(MonitorCall.RecentApiStart(ActivityJournal.Now)==null,"completed call clears the start indicator");
                call=MonitorCall.Begin(true,"project-id","task","deep-one","high");
                call.Chunk(part("r","deep-one"));call.Chunk(part("other","deep-one"));call.Finish("done");
                call=MonitorCall.Begin(true,"project-id","task","deep-one","high");
                call.Chunk(part("r",null));call.Finish("done");
                InspectorMatch.StartSignal signal;
                var rows=PartnerMatch.Build(events,access,ActivityJournal.Now,0,out signal);
                var prefs=new MonitorPrefs{minimum=true,targets=new[]{new MonitorTarget{scope=InspectorHook.Hash("project-id"),model="deep-one",effort="max"}}};
                MonitorRules.Analyze(rows,prefs,true);
                Check(rows.Count(r=>MonitorRules.State(r)=="match")==2 && rows.Count(r=>r.flags.Contains("conflict"))==2 &&
                    rows.Count(r=>r.flags.Contains("expected"))==2 && rows.Count(r=>MonitorRules.State(r)=="single")==1,"no match for missing, mixed IDs, mismatched or partial responses");
                var samples=Enumerable.Range(0,23).Select(i=>new InspectorMatch.Record{at=i,id=i.ToString(),thread="t",request="deep-one",work="task",
                    effort="high",origin="api",result="done",input=100,cached=i<20?80:0,firstMs=i<20?100:400}).Reverse().ToArray();
                MonitorRules.Analyze(samples,new MonitorPrefs(),true);
                Check(samples[0].flags.Contains("cache") && samples[0].flags.Contains("first"),"three zero-cache and slow first-token observations after baseline");
            }finally{MonitorCall.DeepSeek=null;}
            Check(MonitorCall.Begin(true,"project","task","model","high")==null,"disabled recorder does nothing");
        }
    }
}
#endif
