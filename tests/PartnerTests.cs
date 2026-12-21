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
            TestObservedApi(root,access);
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
