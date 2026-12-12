using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private sealed class CardApiFixture : HttpMessageHandler
        {
            internal readonly List<string> Packets=new List<string>(),Models=new List<string>();
            internal readonly List<object> Requests=new List<object>();
            internal string Answer="產品 12 件，加上營運 9 件，共 21 件。";
            internal HttpStatusCode Code=HttpStatusCode.OK;
            internal string Refusal,Reason="stop";
            internal readonly Queue<string> Answers=new Queue<string>(),Reasons=new Queue<string>();
            internal TaskCompletionSource<bool> Wait;
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken cancel)
            {
                var call=RelayJson.Decode<object>(await req.Content.ReadAsStringAsync().ConfigureAwait(false));
                if(req.RequestUri.AbsoluteUri!="https://api.deepseek.com/chat/completions")throw new Exception("unexpected destination");
                lock(Packets){Requests.Add(call);Packets.Add(RelayJson.Str(RelayJson.List(call,"messages").Last(),"content"));Models.Add(RelayJson.Str(call,"model"));}
                var wait=Wait;Wait=null;if(wait!=null)using(cancel.Register(()=>wait.TrySetCanceled()))await wait.Task.ConfigureAwait(false);
                var body=new {id="card-local",choices=new[]{new {finish_reason=Reasons.Count>0?Reasons.Dequeue():Reason,message=new {content=Answers.Count>0?Answers.Dequeue():Answer,refusal=Refusal}}},usage=new {prompt_tokens=38,completion_tokens=16}};
                return new HttpResponseMessage(Code){Content=new StringContent(RelayJson.Encode(body),Encoding.UTF8,"application/json")};
            }
        }
        internal static int ServeAgyModels()
        {
            if(!File.Exists(Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),"fixture-mode")))return 6;
            Console.OutputEncoding=new UTF8Encoding(false);
            Console.WriteLine("gemini-sample-low    Gemini Sample (Low)\ngemini-sample-high   Gemini Sample (High)\ngemini-sample-low    Gemini Sample (Low)");return 0;
        }
        internal static int ServeCardAgy(string[] args)
        {
            string dir=Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            if(!File.Exists(Path.Combine(dir,"fixture-mode")))return 6;
            var argv=args.ToList();object msg;
            using(var input=new StreamReader(Console.OpenStandardInput(),new UTF8Encoding(false,true),true))
                msg=RelayJson.Decode<object>(input.ReadToEnd().TrimStart('\uFEFF','\n','\r'));
            if(argv.Contains("--print") || argv.Contains("-p") || !argv.Contains("--output-format") || argv[argv.IndexOf("--output-format")+1]!="stream-json" ||
                argv[argv.IndexOf("--input-format")+1]!="stream-json" || RelayJson.List(RelayJson.Get(msg,"message"),"content").Length==0)return 8;
            File.AppendAllText(Path.Combine(dir,"agy-efforts"),(argv.Contains("--effort")?argv[argv.IndexOf("--effort")+1]:"inherit")+"\n");
            File.AppendAllText(Path.Combine(dir,"agy-models"),(argv.Contains("--model")?argv[argv.IndexOf("--model")+1]:"inherit")+"\n");
            bool writable=argv[argv.IndexOf("--mode")+1]=="accept-edits";
            if(!argv.Contains("--sandbox") || (!writable && !argv.Contains("plan")) || !argv.Contains("--disable-slash-commands") || argv.Contains("--dangerously-skip-permissions") ||
                !argv[argv.IndexOf("--settings")+1].Contains("command(*)") || RelayJson.Str(msg,"event")!="user")return 7;
            var rules=argv[argv.IndexOf("--settings")+1];if(writable==rules.Contains("write_file(*)"))return 7;
            if(writable && File.Exists(Path.Combine(dir,"native-file")))File.WriteAllText(Path.Combine(Directory.GetCurrentDirectory(),"native-agy.txt"),"Antigravity 寫入完成");
            string session=argv.Contains("--conversation")?argv[argv.IndexOf("--conversation")+1]:ExampleThread;
            File.AppendAllText(Path.Combine(dir,"agy-inputs"),RelayJson.Encode(msg)+"\n");
            File.AppendAllText(Path.Combine(dir,"agy-calls"),session+"\n");
            using(var output=new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false)){AutoFlush=true})
            {
                output.WriteLine(RelayJson.Encode(new {@event="init",conversation_id=session}));
                output.WriteLine(RelayJson.Encode(new {@event="step_update",step_update=new {step_type="agent_response",text_delta="part"}}));
                output.WriteLine(RelayJson.Encode(new {@event="result",result=new {status="SUCCESS",conversation_id=session,response=File.ReadAllText(Path.Combine(dir,File.Exists(Path.Combine(dir,"agy-reply"))?"agy-reply":"card-reply"))}}));
            }
            return 0;
        }
        private static int CardRpc(string folder,TextReader input,TextWriter output)
        {
            var root=File.ReadAllText(Path.Combine(folder,"cwd"));string line;bool writable=false;

            while((line=input.ReadLine())!=null)
            {
                line=line.TrimStart('\uFEFF');if(line.Length==0)continue;
                var request=RelayJson.Decode<object>(line);string method=RelayJson.Str(request,"method");
                var param=RelayJson.Get(request,"params");string tid=RelayJson.Str(param,"threadId");Guid parsed;
                string cwdFile=Guid.TryParse(tid,out parsed)?Path.Combine(folder,"rpc-thread-"+parsed.ToString()):null;
                bool known=tid==ExampleThread || (cwdFile!=null && File.Exists(cwdFile));
                long id=RelayJson.Count(request,"id");object result;
                string streamFile=Path.Combine(folder,"turn-stream-mode"),mode=File.Exists(streamFile)?File.ReadAllText(streamFile):"";
                if(mode.Length>0)File.AppendAllText(Path.Combine(folder,"stream-calls"),method+"\n");
                if(method=="initialized")continue;
                if(method=="initialize")result=new {userAgent="fixture"};
                else if(method=="model/list")
                {
                    if(object.Equals(RelayJson.Get(param,"includeHidden"),true))return 16;
                    result=RelayJson.Str(param,"cursor")==""?(object)new {data=new[]{new {id="display-only",model="sample-mini",displayName="Sample Mini",isDefault=true}},nextCursor="more"}:
                        new {data=new object[]{new {id="sample-pro",displayName="Sample Pro",supportedReasoningEfforts=new[]{new {reasoningEffort="high"}}},new {id="private",hidden=true}}};
                }
                else if(method=="thread/read")
                {
                    if(!known)return 12;
                    string cwd=File.Exists(cwdFile)?File.ReadAllText(cwdFile):root;
                    result=new {thread=new {id=tid,cwd,ephemeral=object.Equals(RelayJson.Get(param,"ephemeral"),true) && !File.Exists(Path.Combine(folder,"no-ephemeral")),status=new {type="idle"}}};
                }
                else if(method=="thread/turns/list" && mode.StartsWith("legacy-pages") && RelayJson.Count(param,"limit")==1){
                    var cursor=RelayJson.Str(param,"cursor");
                    if(RelayJson.Str(param,"itemsView")=="full"){
                        if(cursor!="target")return 33;
                        result=new {data=new[]{new {id=mode=="legacy-pages"?"next":"unrelated",status="completed",items=new[]{new {type="agentMessage",phase="final_answer",text=File.ReadAllText(Path.Combine(folder,"card-reply"))}}}}};
                    }else result=cursor==""?(object)new {data=new[]{new {id="other",status="completed"}},nextCursor="target"}:new {data=new[]{new {id="next",status="completed"}}};
                }
                else if(method=="thread/turns/list" && mode.Length>0)
                    result=new {data=new object[]{new {id="other",status="completed"},new {id="next",status=mode=="pending"?"inProgress":mode=="failed"?"failed":"completed",error=new {message="fixture status"}}}};
                else if(method=="thread/items/list" && mode.Length>0){
                    if(mode.StartsWith("legacy-pages")){output.WriteLine(RelayJson.Encode(new {id,error=new {code=-32601,message="thread/items/list is not supported yet"}}));continue;}
                    if(RelayJson.Str(param,"turnId")!="next" || RelayJson.Str(param,"sortDirection")!="desc")return 31;
                    result=RelayJson.Str(param,"cursor").Length==0?(object)new {data=new object[]{new {turnId="other",item=new {type="agentMessage",phase="final_answer",text="錯誤輪次"}},new {turnId="next",item=new {type="agentMessage",phase="commentary",text="暫時進度"}}},nextCursor="later"}:
                        new {data=new[]{new {turnId="next",item=new {type="agentMessage",phase="final_answer",text=File.ReadAllText(Path.Combine(folder,"card-reply"))}}}};
                }
                else if(method=="thread/turns/list")result=new {data=new[]{new {id="previous",status="completed",items=new object[0]}}};
                else if(method=="thread/start" || method=="thread/resume")
                {
                    writable=RelayJson.Str(param,"sandbox")=="workspace-write";
                    if((!writable && RelayJson.Str(param,"sandbox")!="read-only") || RelayJson.Str(param,"approvalPolicy")!="never" ||
                        method=="thread/resume" && (!known || !object.Equals(RelayJson.Get(param,"excludeTurns"),true)))return 12;
                    string fault=Path.Combine(folder,"resume-fault");
                    if(method=="thread/resume" && File.Exists(fault))
                    {
                        string how=File.ReadAllText(fault);
                        if(how=="eof")return 17;
                        if(how=="size"){output.WriteLine(new string('x',RelayJson.MaxBytes+1));continue;}
                        output.WriteLine(RelayJson.Encode(new {id,error=new {code=-32602,message="model unavailable on this account"}}));continue;
                    }
                    var cfg=RelayJson.Map(RelayJson.Get(param,"config"));
                    if((!writable && (!object.Equals(cfg["features.shell_tool"],false) || !object.Equals(cfg["features.unified_exec"],false))) ||
                        !object.Equals(cfg["features.apps"],false) || !object.Equals(cfg["web_search"],"disabled") || RelayJson.Map(cfg["mcp_servers"]).Count!=0)return 14;
                    File.AppendAllText(Path.Combine(folder,"codex-models"),method+" "+RelayJson.Str(param,"model")+"\n");
                    File.AppendAllText(Path.Combine(folder,"codex-card-calls"),method+"\n");
                    string cwd=RelayJson.Str(param,"cwd");File.WriteAllText(Path.Combine(folder,"last-rpc-cwd"),cwd);
                    if(method=="thread/start")tid=cwd==root?ExampleThread:Guid.NewGuid().ToString();
                    if(File.Exists(Path.Combine(folder,"readonly-policy")))writable=false;
                    File.WriteAllText(Path.Combine(folder,"rpc-thread-"+tid),cwd);result=new {sandbox=new {type=writable?"workspaceWrite":"readOnly"},thread=new {id=tid,cwd,ephemeral=object.Equals(RelayJson.Get(param,"ephemeral"),true) && !File.Exists(Path.Combine(folder,"no-ephemeral")),status=new {type="idle"}}};
                }
                else if(method=="turn/start")
                {
                    var policy=RelayJson.Get(param,"sandboxPolicy");
                    if(!known || RelayJson.Str(policy,"type")!=(writable?"workspaceWrite":"readOnly"))return 13;
                    if(writable){string cwd=File.ReadAllText(cwdFile);var roots=RelayJson.List(policy,"writableRoots");
                        if(roots.Length!=1 || (string)roots[0]!=cwd || !object.Equals(RelayJson.Get(policy,"networkAccess"),false) || !object.Equals(RelayJson.Get(policy,"excludeTmpdirEnvVar"),true))return 13;
                        if(File.Exists(Path.Combine(folder,"native-file")))File.WriteAllText(Path.Combine(cwd,"native-codex.txt"),"Codex 寫入完成");}
                    File.AppendAllText(Path.Combine(folder,"codex-efforts"),RelayJson.Str(param,"effort")+"\n");
                    File.AppendAllText(Path.Combine(folder,"codex-models"),method+" "+RelayJson.Str(param,"model")+"\n");
                    var text=File.ReadAllText(Path.Combine(folder,"card-reply"));
                    if(mode.Length>0){
                        output.WriteLine(RelayJson.Encode(new {id,result=new {turn=new {id="next"}}}));
                        if(mode=="pending" || mode=="failed" || mode=="disconnect" || mode.StartsWith("legacy-pages")){Console.Error.WriteLine("error: test pipe closed");return 21;}
                        if(mode=="large")output.WriteLine("{\"method\":\"item/commandExecution/outputDelta\",\"params\":{\"delta\":\""+new string('x',RelayJson.MaxBytes+100)+"\"}}");
                        if(mode=="cancel" || mode=="idle" || mode=="progress"){
                            for(int i=0;i<16;i++){
                                Thread.Sleep(95);
                                if(mode=="progress")output.WriteLine(RelayJson.Encode(new {method="item/reasoning/summaryTextDelta",@params=new {threadId=tid,turnId="next",delta="."}}));
                            }
                        }
                        if(mode=="live"){
                            output.WriteLine(RelayJson.Encode(new {method="item/started",@params=new {threadId=tid,turnId="next",item=new {id="private",type="agentMessage",phase="commentary"}}}));
                            output.WriteLine(RelayJson.Encode(new {method="item/agentMessage/delta",@params=new {threadId=tid,turnId="next",itemId="private",delta="隱藏的內容"}}));
                            output.WriteLine(RelayJson.Encode(new {method="item/started",@params=new {threadId=tid,turnId="next",item=new {id="stream",type="agentMessage",phase="final_answer"}}}));
                            output.WriteLine(RelayJson.Encode(new {method="item/agentMessage/delta",@params=new {threadId=tid,turnId="wrong",itemId="stream",delta="其他輪次"}}));
                            output.WriteLine(RelayJson.Encode(new {method="item/agentMessage/delta",@params=new {threadId=tid,turnId="next",itemId="stream",delta="第一段已送達。"}}));
                            // The test releases the simulated model only after the real window displays its first words.
                            for(int i=0;i<300 && !File.Exists(Path.Combine(folder,"allow-final"));i++)Thread.Sleep(40);
                            if(!File.Exists(Path.Combine(folder,"allow-final")))return 38;
                        }
                        if(mode=="delta"){
                            output.WriteLine(RelayJson.Encode(new {method="item/started",@params=new {threadId=tid,turnId="next",item=new {id="message",type="agentMessage",phase="final_answer"}}}));
                            output.WriteLine(RelayJson.Encode(new {method="item/agentMessage/delta",@params=new {threadId=tid,turnId="next",itemId="message",delta=text}}));
                            output.WriteLine(RelayJson.Encode(new {method="item/completed",@params=new {threadId=tid,turnId="next",item=new {id="message",type="agentMessage",phase="final_answer",text=""}}}));
                        }
                        var items=mode=="delta" || mode=="missing-text"?new object[0]:new object[]{new {type="agentMessage",phase="final_answer",text}};
                        output.WriteLine(RelayJson.Encode(new {method="turn/completed",@params=new {threadId=tid,turn=new {id="next",status="completed",items}}}));continue;
                    }
                    output.WriteLine(RelayJson.Encode(new {method="item/completed",@params=new {threadId=tid,turnId="next",item=new {type="agentMessage",text}}}));
                    output.WriteLine(RelayJson.Encode(new {id,result=new {turn=new {id="next"}}}));
                    output.WriteLine(RelayJson.Encode(new {method="turn/completed",@params=new {threadId=tid,turn=new {id="next",status="completed"}}}));continue;
                }
                else return 15;
                output.WriteLine(RelayJson.Encode(new {id,result}));
            }
            return 0;
        }
        private static CardRequest AskCard(string who,string msg,bool edit=false)
        {return new CardRequest{Target=who,Message=msg,Edit=edit};}
        private static string EditText(string file,string before,string after)
        {return RelayJson.Encode(new {summary="已更新月報 · "+after,files=new[]{new {path=file,before,after}}});}
        private static void SendTestCard(RelayController hub,RelayProject p,string who,string msg,bool edit=false)
        {hub.SendCard(hub.PreviewCard(p.Id,AskCard(who,msg,edit))).GetAwaiter().GetResult();}
        private static void ExternalCardCheckpoint(string temp)
        {
            string dir=Directory.CreateDirectory(Path.Combine(temp,"external-card")).FullName;
            var p=FlowProject(dir);p.OriginalProvider=Services.Antigravity;p.SourceStopped=true;p.SourceCheckpoint="stopped-1";p.Paid=false;
            var http=new CardApiFixture{Answer=EditText(p.Files[0],"18 件","21 件")};var depletedAt=DateTime.UtcNow;
            using(var hub=new RelayController(Path.Combine(dir,"state"),s=>new Connection("local-fixture","fixture"),()=>null,()=>null,
                s=>s==Services.Antigravity?(DateTime?)depletedAt:null,http))
            {
                RelayController.Snapshot(p,hub.Store);hub.Store.Put(p);
                hub.CardOptions(p.Id,p.Job,Services.Antigravity,Services.DeepSeek);
                hub.Tick();
                Check(SpinWait.SpinUntil(()=>!hub.Busy(p.Id) && hub.Cards.Read(p).Owner==Services.DeepSeek,5500),"an opted-in external Antigravity checkpoint with confirmed empty quota hands off to DeepSeek");
                hub.Tick();Check(http.Packets.Count==1 && hub.Cards.Read(p).LastObserved=="agy/stopped-1","a checkpoint is consumed just once");
            }
        }
        private static void CardDiffBaseline(string temp)
        {
            string dir=Directory.CreateDirectory(Path.Combine(temp,"card-diff-baseline")).FullName;
            var p=FlowProject(dir);p.DiffOnly=true;var http=new CardApiFixture();
            using(var hub=new RelayController(Path.Combine(dir,"state"),s=>new Connection("local-fixture","fixture"),()=>null,()=>null,s=>null,http))
            {
                hub.Store.Put(p);
                var preview=hub.PreviewCard(p.Id,AskCard(Services.DeepSeek,"核對差異"));
                string baseline=Path.Combine(hub.Store.JobDir(p.Job),"base");
                Check(!Directory.Exists(baseline) && preview.Body.Contains("與工作起點相同"),"reading the initial card preview is passive");
                hub.SendCard(preview).GetAwaiter().GetResult();
                Check(Directory.GetFiles(baseline).Length==p.Files.Length,"confirmed first turn fixes the project's file baseline");
                File.AppendAllText(Path.Combine(p.Root,p.Files[0]),"\n核准的新數字");
                var change=hub.PreviewCard(p.Id,AskCard(Services.DeepSeek,"下一輪"));
                Check(change.Body.Contains("+核准的新數字") && !change.Body.Contains("產品,12"),"later task turns show changes only relative to the saved baseline");
                var history=hub.Cards.Read(p);
                for(int i=0;i<80;i++)
                    history.Turns.Add(new CardTurn{Id=i.ToString(),Message=new string('問',6000),Reply=new string('答',16000)});
                hub.Cards.Save(history);var loaded=hub.Cards.Read(p);
                Check(loaded.Turns.Count>12 && loaded.Turns.Count<80 && loaded.Turns.Last().Id=="79" && loaded.Turns.Last().Reply.Length==16000,
                    "long Chinese conversations retain their newest replies within the record's byte limit");
            }
        }
        private static void KeepOfficial(RelayController hub,RelayProject p)
        {var card=hub.Cards.Read(p,false);card.Journal.Privacy=WorkJournal.Keep;hub.Cards.Save(card);}
        private static void CardsScenario(string temp)
        {
            GroupRules(temp);CrewRules(temp);AutomationRules(temp);
            ExternalCardCheckpoint(temp);CardDiffBaseline(temp);CardModelScenario(temp);DiscussionScenario(temp);
            var root=Directory.CreateDirectory(Path.Combine(temp,"task-cards")).FullName;
            var p=FlowProject(root);p.Thread=ExampleThread;
            string exe=ExampleCli(root,p.Root,"card"),fixtures=Path.GetDirectoryName(exe),answer=Path.Combine(fixtures,"card-reply");
            var http=new CardApiFixture();
            using(var hub=new RelayController(Path.Combine(root,"state"),s=>new Connection("local-fixture","fixture"),()=>exe,()=>null,s=>null,http,null,null,()=>exe))
            {
                hub.Store.Put(p);KeepOfficial(hub,p);File.WriteAllText(answer,"Antigravity 已核對月報。");
                foreach(var from in TaskRoutes.ServicesList)foreach(var to in TaskRoutes.ServicesList)Check(TaskRoutes.Allowed(from,to),"route "+from+" to "+to);
                Check(!TaskRoutes.Allowed(Services.DeepSeek,"Kimi") && !TaskRoutes.Allowed("unknown",Services.Codex),"task cards support only the named integrations");
                SendTestCard(hub,p,Services.Antigravity,"核對本月結案統計");
                var ag=hub.Cards.Read(p);Check(ag.Owner==Services.Antigravity && ag.AgyThread==ExampleThread,"Codex to Antigravity starts a real stdio session and binds its ID");
                http.Answer=EditText(p.Files[0],"18 件","21 件");
                SendTestCard(hub,p,Services.DeepSeek,"把 18 件更新成 21 件",true);
                var draft=TaskCardDrafts.Active(p,hub.Store);
                Check(File.ReadAllText(Path.Combine(draft.Folder,p.Files[0])).Contains("21 件") && File.ReadAllText(Path.Combine(p.Root,p.Files[0])).Contains("18 件"),
                    "Antigravity to DeepSeek edits a draft only");
                var marker=Path.Combine(draft.Folder,".quotadesk-owner");
                File.WriteAllText(marker,"other-job");
                Reject(()=>hub.PreviewCard(p.Id,AskCard(Services.Antigravity,"核對這份草稿")),"an unowned scratch folder is not read into a handoff");
                File.WriteAllText(marker,p.Job);
                draft.After["unselected.txt"]="-";Reject(()=>TaskCardDrafts.CheckBase(p,draft),"draft contents must be on the selected list");
                draft.After.Remove("unselected.txt");
                string v1=Path.GetFileName(TaskCardDrafts.Versions(p,hub.Store).Single());
                File.WriteAllText(answer,EditText(p.Files[0],"數字待核對。","產品 12 件、營運 9 件。"));
                SendTestCard(hub,p,Services.Antigravity,"沿用這一版，補上明細",true);
                var next=TaskCardDrafts.Active(p,hub.Store);
                Check(File.ReadAllText(Path.Combine(next.Folder,p.Files[0])).Contains("21 件") && File.ReadAllText(Path.Combine(next.Folder,p.Files[0])).Contains("產品 12") &&
                    TaskCardDrafts.Versions(p,hub.Store).Count==2,"DeepSeek directly hands a pending draft to Antigravity and preserves both versions");
                var owners=new[]{Services.Codex,Services.DeepSeek,Services.Codex};
                File.WriteAllText(answer,"統計已核對。");http.Answer="來源是本輪勾選的結案統計。";
                foreach(var who in owners)SendTestCard(hub,p,who,"依原草稿解釋這個數字");
                Check(hub.Cards.Read(p).Turns.Count==6 && http.Packets.Last().Contains("補上明細") && File.ReadAllText(Path.Combine(fixtures,"codex-card-calls")).Contains("thread/resume"),
                    "all six directed transfers run, previous turns and native IDs are reused");
                hub.SelectCardVersion(p.Id,p.Job,v1);
                draft=TaskCardDrafts.Active(p,hub.Store);
                Check(File.ReadAllText(Path.Combine(draft.Folder,p.Files[0])).Contains("數字待核對"),"a previous draft can be chosen without changing source");
                var stale=hub.PreviewCard(p.Id,AskCard(Services.DeepSeek,"看這份月報"));
                var orig=File.ReadAllText(Path.Combine(p.Root,p.Files[0]));File.AppendAllText(Path.Combine(p.Root,p.Files[0]),"external");
                int calls=http.Packets.Count;Reject(()=>hub.SendCard(stale).GetAwaiter().GetResult(),"stale draft blocks a paid send");
                Check(calls==http.Packets.Count,"no charge on changed file");File.WriteAllText(Path.Combine(p.Root,p.Files[0]),orig);
                hub.Runner.Deliver(hub.Store.Get(p.Id).Copy(),true);
                Check(hub.PreviewCard(p.Id,AskCard(Services.DeepSeek,"目前進度")).Body.Contains("已套用"),"draft decisions are included in continuity");
                // The fallback belongs to the provider that actually reports exhaustion. A new session never silently replays a failure.
                SendTestCard(hub,p,Services.DeepSeek,"請確認目前版本");
                hub.CardOptions(p.Id,p.Job,Services.DeepSeek,Services.Antigravity);
                var prepared=hub.PreviewCard(p.Id,AskCard(Services.DeepSeek,"繼續整理"));
                Check(prepared.Fallback==Services.Antigravity,"explicit preapproval is visible in preview");
                int nativeCalls=File.ReadAllLines(Path.Combine(fixtures,"agy-calls")).Length;
                foreach(var code in new[]{401,403,429})
                {
                    http.Code=(HttpStatusCode)code;
                    Reject(()=>SendTestCard(hub,p,Services.DeepSeek,"核對連線 "+code),"ordinary denial or rate limit stops");
                    Check(File.ReadAllLines(Path.Combine(fixtures,"agy-calls")).Length==nativeCalls,"no fallback on "+code);
                }
                var config=hub.Store.Get(p.Id).Copy();config.Budget=.00001m;hub.Store.Put(config);
                hub.CardOptions(p.Id,p.Job,Services.DeepSeek,Services.Antigravity);
                int sent=http.Packets.Count;http.Code=HttpStatusCode.OK;
                SendTestCard(hub,p,Services.DeepSeek,"預算提醒後繼續");
                Check(http.Packets.Count==sent+1 && File.ReadAllLines(Path.Combine(fixtures,"agy-calls")).Length==nativeCalls && hub.Store.Get(p.Id).QuotaNotice.Contains("預算"),"local budget sends one reminder and continues with the chosen provider");
                config=hub.Store.Get(p.Id).Copy();config.Budget=5;hub.Store.Put(config);hub.CardOptions(p.Id,p.Job,Services.DeepSeek,Services.Antigravity);
                http.Code=(HttpStatusCode)402;
                var paidFallback=AskCard(Services.DeepSeek,"同一份內容可交接");paidFallback.Model="deepseek-v4-pro";
                hub.SendCard(hub.PreviewCard(p.Id,paidFallback)).GetAwaiter().GetResult();
                Check(File.ReadAllLines(Path.Combine(fixtures,"agy-models")).Last()=="inherit","a paid model ID never leaks into the fallback CLI");
                Check(hub.Cards.Read(p).Owner==Services.Antigravity && File.ReadAllLines(Path.Combine(fixtures,"agy-calls")).Length==nativeCalls+1,"only definite exhaustion uses the approved alternate once");
                http.Code=HttpStatusCode.OK;
                var gate=new TaskCompletionSource<bool>();http.Wait=gate;calls=http.Packets.Count;
                var inFlight=hub.SendCard(hub.PreviewCard(p.Id,AskCard(Services.DeepSeek,"進行中的問題")));
                Check(SpinWait.SpinUntil(()=>{lock(http.Packets)return http.Packets.Count>calls;},4500),"ongoing turn reached provider");
                try
                {
                    hub.QueueCard(p.Id,p.Job,AskCard(Services.DeepSeek,"第一條待辦"),null);
                    var queue=hub.Cards.Read(p).Queue;hub.QueueCard(p.Id,p.Job,AskCard(Services.DeepSeek,"改寫的待辦"),queue.Id);
                    var replaced=hub.Cards.Read(p).Queue;Reject(()=>hub.DropQueue(p.Id,p.Job,queue.Id),"stale UI cannot withdraw a replacement");
                    hub.DropQueue(p.Id,p.Job,replaced.Id);
                    var queued=AskCard(Services.DeepSeek,"最後的問題");queued.Model="deepseek-v4-pro";hub.QueueCard(p.Id,p.Job,queued,null);
                }
                finally{gate.TrySetResult(true);}
                inFlight.GetAwaiter().GetResult();
                Check(SpinWait.SpinUntil(()=>!hub.Busy(p.Id) && hub.Cards.Read(p).Turns.Any(t=>t.Message=="最後的問題" && t.State=="已完成"),5500) &&
                    http.Packets.Count==calls+2 && !http.Packets.Last().Contains("改寫的待辦"),"only the retained instruction automatically runs after the parent");
                Check(http.Models.Last()=="deepseek-v4-pro","queued turns use the approved model");
                var reopened=new RelayStore(hub.Store.Home);Check(reopened.Cards.Read(p).Owner==Services.DeepSeek && reopened.Cards.Read(p).AgyThread==ExampleThread &&
                    reopened.Cards.Read(p).Turns.Last().Reply==http.Answer,"reopening restores the conversation without a request");
                var clear=hub.DataFiles.Plan(DataScope.Project,p.Id);
                Check(clear.Selected.Any(f=>Path.GetFileName(f.Path)==TaskCardRecords.Record) && clear.Selected.Any(f=>TaskCardDrafts.VersionFile(Path.GetFileName(f.Path))),"cleanup includes messages and all saved revisions");
                hub.DataFiles.Clear(clear);
                Check(!File.Exists(Path.Combine(hub.Store.JobDir(p.Job),TaskCardRecords.Record)) && File.ReadAllText(Path.Combine(p.Root,p.Files[0])).Contains("21 件"),"cleanup preserves the applied project document");
            }
        }
    }
}
