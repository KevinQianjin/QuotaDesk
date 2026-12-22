#if LIQUID
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private static void CodexConversations(string home){
            var dir=Path.Combine(home,"sessions");
            Directory.CreateDirectory(dir);
            var json=new JavaScriptSerializer();
            var now=ActivityJournal.Now;
            var opt=new InspectorOptions{Summaries=true,Behavior=true,Hooks=true,Official=true,Folder=dir};
            var token=CancellationToken.None;
            const string thread="private-thread-id",turn="private-turn-id",name="model-a";
            Func<string,object,string> line=(type,payload)=>json.Serialize(new{timestamp=DateTime.UtcNow.ToString("o"),type=type,payload=payload})+"\n";
            var usage=new{input_tokens=2500,output_tokens=42,reasoning_output_tokens=30,cached_input_tokens=500};
            var header=line("session_meta",new{id=thread,originator="codex_desktop",cwd=@"C:\private-folder\Studio"});
            var context=line("turn_context",new{turn_id=turn,model=name,effort="high"});
            Func<string,string> request=id=>line("token_usage_record",new{thread_id=thread,turn_id=turn,response_id=id,model=name,usage=usage});
            Func<bool,string,HookSample> sample=(before,id)=>InspectorHook.Parse(Encoding.UTF8.GetBytes(json.Serialize(new{
                hook_event_name=before?"PreModelRequest":"PostModelRequest",request_id="private-request",attempt_number=1,
                turn_id=turn,thread_id=thread,response_id=id,model=name,status="completed",token_usage=usage})),before?now-850:now,true);
            var pre=sample(true,null);
            var post=sample(false,"rx1");
            var path=Path.Combine(dir,"rollout-primary.jsonl");
            var reader=new InspectorSessions(true);
            Func<InspectorMatch.Record[]> refresh=()=>{
                var input=reader.Collect(dir,token);
                var rows=InspectorMatch.Build(opt,input,new[]{pre,post});
                reader.Summaries.Apply(dir,rows,input,token);
                MonitorRules.Analyze(rows,new MonitorPrefs(),true);
                return rows;
            };
            var data=header+context+request(null);
            File.WriteAllText(path,data);
            var provisional=refresh().Single();
            Check(provisional.link=="provisional" && !provisional.exact && !provisional.finalized &&
                provisional.parameters=="match" && provisional.input==2500 && provisional.cached==500 && provisional.ms==850 &&
                provisional.title==null && provisional.projectName=="Studio","Codex one candidate joins reversibly using thread and turn");
            File.AppendAllText(path,"{\"partial\":");
            Check(refresh().All(r=>r.link==null && r.pairReason=="partial"),"do not merge across partial writes");
            File.WriteAllText(path,data+request("rx2"));
            var many=refresh();
            Check(many.Length==3 && many.All(r=>r.link==null && r.pairReason=="multiple"),"second candidate retracts link");
            File.WriteAllText(path,header+context+request("rx1")+request("rx2")+line("event_msg",new{type="turn_complete",turn_id=turn,duration_ms=4200,time_to_first_token_ms=310}));
            var exact=refresh();
            Check(exact.Length==2 && exact.Single(r=>r.link=="ids").id==provisional.id &&
                exact.Single(r=>r.link=="ids").finalized && exact.Sum(r=>r.input)==5000 &&
                exact.Count(r=>r.turnMs==4200)==1 && exact.All(r=>r.turnState=="complete"),"late ID and a real second request, turn duration counted once");
            File.WriteAllText(path,header+context+request("other"));
            Check(refresh().All(r=>r.pairReason=="different" && r.link==null),"different IDs never link");
            post=sample(false,null);
            Check(refresh().Single().link=="provisional","matching request pre authenticates missing response ID");
            post.Output=23;
            Check(refresh().All(r=>r.pairReason=="disagree" && r.link==null),"conflicting usage before a tentative link");
            post.Output=42;post.Attempt=2;
            Check(refresh().All(r=>r.pairReason=="retry" && r.link==null),"retry without an ID cannot borrow usage");
            post=sample(false,"rx1");
            File.WriteAllText(path,data+line("event_msg",new{type="turn_aborted",turn_id=turn}));
            Check(refresh().All(r=>r.pairReason=="partial" && r.turnState=="aborted"),"aborted turn stays separate");
            Check(refresh().Count(r=>r.flags.Contains("error"))==1,"Codex interruption recorded once per turn");
            File.WriteAllText(path,header+context+request("rx1"));
            var index=Path.Combine(home,"session_index.jsonl");
            Func<string,string> title=value=>json.Serialize(new{id=thread,thread_name=value,content="private-body"})+"\n";
            File.WriteAllText(index,title("Old title")+title("New title")+title("incomplete").Trim());
            var row=refresh().Single();
            Check(row.requestCode==pre.Request.Substring(0,8) && row.responseCode==post.Response.Substring(0,8),
                "pair diagnostics use short hashes only");
            Check(row.title=="New title" && row.activity==null,"read latest complete index entry only");
            Check(!json.Serialize(row).Contains("private-"),"session contents, raw IDs and absolute paths excluded");
            var prefs=new MonitorPrefs();
            Check(!json.Serialize(MonitorRules.WidgetContext(new[]{row},prefs.widgetTitle)).Contains("New title") &&
                json.Serialize(MonitorRules.WidgetContext(new[]{row},true)).Contains("New title"),"widget title is private by default");
            File.AppendAllText(index,"\n"+title("Renamed"));
            Check(refresh().Single().title=="Renamed","renamed index invalidates cached snapshot");
            var child=Path.Combine(dir,"rollout-child.jsonl");
            File.WriteAllText(child,line("session_meta",new{id="child",source=new{subagent=new{thread_spawn=new{parent_thread_id=thread,depth=1,agent_nickname="Research"}}}})+
                context+request("rx1").Replace(thread,"child"));
            var family=refresh();
            Check(family.Length==2 && family.Single(x=>x.child).parent==row.thread && family.Single(x=>x.child).hook==null &&
                family.Single(x=>x.child).agent=="Research","optional child is listed independently even with shared response ID");
            var basic=InspectorMatch.Build(opt,new InspectorSessions().Collect(dir,token),new[]{post}).Single();
            Check(!basic.child && basic.title==null && basic.projectName==null,"no labels and no child sessions by default");
            File.Delete(index);
            string dbfile=Path.Combine(home,"state_5.sqlite");
            File.WriteAllText(Path.Combine(home,"state_2.sqlite"),"older");
            File.WriteAllText(Path.Combine(home,"state_fake.sqlite"),"skip");
            IntPtr db;
            Check(SummaryFixture.sqlite3_open_v2(Encoding.UTF8.GetBytes(dbfile+"\0"),out db,6,IntPtr.Zero)==0,"create Codex summary fixture");
            try{
                string sql="PRAGMA journal_mode=WAL; CREATE TABLE threads(id,title,cwd,agent_role,first_user_message);"+
                    "INSERT INTO threads VALUES('private-thread-id','Test thread','C:\\private-folder\\Studio',NULL,'private-body');"+
                    "INSERT INTO threads VALUES('child',NULL,'C:\\private-folder\\Studio','Assistant','private-child');"+
                    "CREATE TABLE thread_spawn_edges(child_thread_id,parent_thread_id);INSERT INTO thread_spawn_edges VALUES('child','private-thread-id');";
                Check(SummaryFixture.sqlite3_exec(db,Encoding.UTF8.GetBytes(sql+"\0"),IntPtr.Zero,IntPtr.Zero,IntPtr.Zero)==0,"write Codex fixture");
                var prior=Directory.GetFiles(home).ToDictionary(f=>f,SummaryFixture.ReadShared);
                var live=refresh();
                Check(live.Any(r=>r.title=="Test thread") || Environment.OSVersion.Platform==PlatformID.Win32NT,"live snapshot or safe fallback on older Windows");
                Check(prior.Count==Directory.GetFiles(home).Length && prior.All(x=>x.Value.SequenceEqual(SummaryFixture.ReadShared(x.Key))),"Codex database and WAL are untouched");
            }finally{SummaryFixture.sqlite3_close(db);}
            File.WriteAllText(child,line("session_meta",new{id="child",source="subagent",thread_source="subagent"})+
                context+request("rx1").Replace(thread,"child"));
            var stable=refresh();
            Check(stable.Single(x=>x.child).parent==row.thread,"an explicit child can resolve its parent through thread_spawn_edges");
            Check(SummaryDatabase.SafeLabel("abc\U0001F600",4)=="abc","truncate labels without leaving an invalid surrogate");
            Check(stable.Single(r=>!r.child).title=="Test thread" && stable.Select(r=>r.project).Distinct().Count()==1 &&
                !json.Serialize(stable).Contains("private-"),"read state schema with no prompts, paths or private IDs");
            var main=stable.Single(x=>!x.child);
            var scoped=new MonitorPrefs{targets=new[]{
                new MonitorTarget{scope=main.project,model="another",effort="low"},
                new MonitorTarget{scope=main.thread,model=name,effort="high"}}};
            MonitorRules.Analyze(stable,scoped,true);
            Check(main.parameters=="match" && stable.Single(x=>x.child).parameters=="expected",
                "thread expectation overrides project and parent choices stay out of child rows");
            var baseline=Enumerable.Range(0,23).Select(i=>new InspectorMatch.Record{
                thread=main.thread,turn="unit"+i,origin="desktop",work="default",lastInTurn=true,
                exact=true,request=name,effort="high",firstMs=i>19?4000:1000,input=400,cached=i>19?15:300
            }).Reverse().ToArray();
            MonitorRules.Analyze(baseline,new MonitorPrefs(),true);
            Check(baseline[0].flags.Contains("cache") && baseline[0].flags.Contains("first") &&
                baseline[0].parameters=="unknown","behavior flags never upgrade parameter evidence");
            MonitorRules.Analyze(baseline,new MonitorPrefs(),false);
            Check(baseline.All(r=>r.flags.Length==0),"behavior notifications can be disabled");
            File.WriteAllText(dbfile,"invalid");
            File.WriteAllText(index,title("Usable"));
            Check(refresh().Single(r=>!r.child).title=="Usable","damaged state database leaves the index available");
            opt.Behavior=false;
            Check(refresh().All(r=>r.cached==null && r.reasoning==null && r.ms==null),"optional behavior fields stay hidden");
        }
    }
}
#endif
