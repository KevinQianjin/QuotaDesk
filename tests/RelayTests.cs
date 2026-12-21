using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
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
        private sealed class MeterTransport : HttpMessageHandler
        {
            internal string Status,Text,FinishReason;
            internal object LastRequest;
            internal int Calls;
            internal bool Interrupt;
            internal Func<Task> Pause;
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct)
            {
                Calls++;
                if(Pause!=null)await Pause().ConfigureAwait(false);
                if(Interrupt)throw new IOException("fixture disconnect");
                object body=RelayJson.Decode<object>(await req.Content.ReadAsStringAsync());LastRequest=body;
                string model=RelayJson.Str(body,"model");
                Check(req.RequestUri.Host==(model=="kimi-fixture"?"api.moonshot.cn":"api.deepseek.com") && req.Method==HttpMethod.Post,
                    "relay uses the selected official endpoint");
                if(Status!=null) return new HttpResponseMessage((HttpStatusCode)int.Parse(Status));
                object payload=new {id="test-response",model=model,usage=new {prompt_tokens=40,completion_tokens=20,prompt_tokens_details=new {cached_tokens=10,cache_write_tokens=2}},
                    choices=new[]{new {finish_reason=FinishReason,message=new { role="assistant",content=Text??"ok" }}}};
                string json=RelayJson.Encode(payload);
                bool streamed=object.Equals(RelayJson.Get(body,"stream"),true);
                if(streamed)
                {
                    var chunk=new {id="test-response",model=model,choices=new[]{new {delta=new {content=Text??"ok"},finish_reason=FinishReason??"stop"}},usage=RelayJson.Get(RelayJson.Decode<object>(json),"usage")};
                    json="data: "+RelayJson.Encode(chunk)+"\n\ndata: [DONE]\n\n";
                }
                return new HttpResponseMessage(HttpStatusCode.OK){ Content=new StringContent(json,Encoding.UTF8,streamed?"text/event-stream":"application/json") };
            }
        }
        private static void Reject(Action attempt,string reason)
        {
            bool failed=false;try{attempt();}catch(Exception){failed=true;}Check(failed,reason);
        }
        private static string VerificationCommand()
        {
            string exe=Assembly.GetExecutingAssembly().Location;
            return (Environment.OSVersion.Platform==PlatformID.Win32NT?"":"\""+Process.GetCurrentProcess().MainModule.FileName+"\" ")+
                "\""+exe+"\" --verify-relay-fixture";
        }
        internal static int VerifyRelayFixture()
        {
            string marker=Environment.GetEnvironmentVariable("QUOTADESK_TEST_PHASE");
            if(!string.IsNullOrWhiteSpace(marker)) {File.WriteAllText(marker,"verify");Thread.Sleep(2200);}
            var rows=File.ReadAllLines("work.txt");int pass=0;
            for(int i=0;i<14;i++)if(i<rows.Length && rows[i]=="line "+(i+1))pass++;
            Console.WriteLine(pass+"/14");return pass==14?0:1;
        }
        private static RelayProject Project(string dir)
        {
            string root=Path.Combine(dir,"source");Directory.CreateDirectory(root);
            return new RelayProject {Root=root,Name="Example",Goal="Finish the last two lines.",Files=new[]{"work.txt"},Scratch=dir,
                Currency="CNY",Budget=5,MaxOutput=3000, Paid=true,OriginalProvider="手動",SourceStopped=true,Verify=VerificationCommand(),
                Rates=new List<RelayRate> {new RelayRate {Service=Services.Kimi,Model="kimi-fixture",Currency="CNY",Input=2,Cached=1,Output=6,CacheWrite=1},
                new RelayRate {Service=Services.DeepSeek,Model="deep-fixture",Currency="CNY",Input=2,Cached=1,Output=6}} };
        }
        private static void RelayRules(string temp)
        {
            string dir=Path.Combine(temp,"relay");Directory.CreateDirectory(dir);var p=Project(dir);
            var store=new RelayStore(Path.Combine(dir,"state"));
            string fixedText=string.Join("\n",Enumerable.Range(1,14).Select(i=>"line "+i));
            string broken=fixedText.Replace("line 13","fix 13").Replace("line 14","fix 14");
            File.WriteAllText(Path.Combine(p.Root,"work.txt"),broken);
            store.Put(p);
            foreach(var illegal in new[]{"../other.txt","sub/../../other",".env.local","sub/secrets.json","/absolute","c:/data","file.txt:stream","NUL.txt","sub./x"})
                Reject(()=>RelayFiles.At(p.Root,illegal),"rejects unapproved path "+illegal);
            Check(!RelayFiles.Packet(p,store).Contains("Bearer"),"preview excludes credentials");
            p.DiffOnly=true;RelayController.Snapshot(p,store);
            Check(RelayFiles.Packet(p,store).Contains("與工作起點相同"),"initial differences disclose no whole file");
            File.WriteAllText(Path.Combine(p.Root,"work.txt"),broken+"!");
            string difference=RelayFiles.Packet(p,store);
            Check(!RelayFiles.Difference("old\nkeep private\nold tail","new\nkeep private\nnew tail").Contains("keep private"),"separate hunks exclude unchanged lines");
            Check(difference.Contains("+fix 14!") && !difference.Contains("line 1\n"),"only edited lines exported");
            File.WriteAllText(Path.Combine(p.Root,"work.txt"),broken);p.DiffOnly=false;
            var transport=new MeterTransport();
            var messages=new object[]{new Dictionary<string,object>{{"role","user"},{"content","work"}}};
            using(var api=new RelayApi(store,s=>new Connection("fixture","not-a-real-key"),transport))
            {
                var runner=new RelayRunner(store,api);
                foreach(var service in new[]{Services.Kimi,Services.DeepSeek})
                {
                    p=store.Get(p.Id).Copy();
                    p.Rates=p.Rates.OrderBy(r=>r.Service==service?0:1).ToList();p.Apply=false;p.Reproduce=VerificationCommand();
                    RelayController.Snapshot(p,store);store.Put(p);
                    transport.Text=RelayJson.Encode(new {summary="fixture result",files=new[]{new {path="work.txt",content=fixedText}}});
                    runner.Run(p,RelayFiles.Packet(p,store),"fixture",CancellationToken.None).GetAwaiter().GetResult();
                    var draft=RelayJson.Load<RelayDraft>(runner.Manifest(p));
                    Check(draft.Verified && draft.Verification.Contains("14/14") && File.ReadAllText(Path.Combine(p.Root,"work.txt"))==broken,
                        service+" verification runs in copy and keeps the original unchanged");
                    Check(store.Entries(p.Job).Last().Service==service && store.Entries(p.Job).Last().Input==40,service+" attribution");
                    File.WriteAllText(Path.Combine(p.Root,"work.txt"),"user edit");
                    Reject(()=>runner.Deliver(p,true),"concurrent user edit detected");
                    Check(File.ReadAllText(Path.Combine(p.Root,"work.txt"))=="user edit","conflicting text retained");
                    File.WriteAllText(Path.Combine(p.Root,"work.txt"),broken);
                    runner.Deliver(p,true);
                    Check(File.ReadAllText(Path.Combine(p.Root,"work.txt"))==fixedText && !Directory.Exists(draft.Folder),"verified changes applied and scratch reclaimed");
                    File.WriteAllText(Path.Combine(p.Root,"work.txt"),broken);
                }
                var rate=p.Rates[0];
                Func<string,string,RelayAnswer> send=(name,step)=>api.Send(p,rate,name,step,messages,16,null,CancellationToken.None).GetAwaiter().GetResult();
                transport.Status="400";
                for(int i=0;i<3;i++)Reject(()=>send("A","translate"),"provider failure is recorded");
                int before=transport.Calls;Reject(()=>send("A","translate"),"fourth identical failure held");Check(before==transport.Calls,"fourth request never reached provider");
                transport.Status=null;send("B","translate");Check(transport.Calls==before+1,"another script continues");
                var attempt=store.Entries(p.Job).Last(r=>r.Source=="A");store.Resolve(attempt,null);send("A","translate");
                transport.Interrupt=true;Reject(()=>send("A","unknown"),"disconnected response pending");
                transport.Interrupt=false;before=transport.Calls;Reject(()=>send("A","unknown"),"unknown is not automatically retried");
                Check(before==transport.Calls && new RelayStore(store.Home).Entries(p.Job).Any(r=>r.Status=="待核對"),"uncertain charge survives restart");
                store.Resolve(store.Entries(p.Job).Last(r=>r.Step=="unknown"),.02m);send("A","unknown");
                var stream=new StringBuilder();api.Send(p,rate,"stream","sse",messages,100,s=>{stream.Append(s);return Task.FromResult(true);},CancellationToken.None).GetAwaiter().GetResult();
                Check(stream.ToString().Contains("[DONE]") && store.Entries(p.Job).Last().Output==20,"stream usage retained");
                decimal total=RelayStore.Held(store.Entries(p.Job));decimal cap=rate.Reserve(200,50);
                p.Budget=total+cap;store.Put(p);
                var hold=store.Reserve(p,rate,"X","reserve",200,50);Reject(()=>store.Reserve(p,rate,"Y","reserve",200,50),"inflight amount is shared across steps");
                store.Finish(hold,"失敗","HTTP 400");p.Budget=5;store.Put(p);
                string token=RelayJson.Token();p.AllowGateway=true;p.Tokens.Add(RelayJson.Hash(Encoding.UTF8.GetBytes(token)),"local-script");store.Put(p);
                using(var gate=new RelayGateway(store,api,0))
                {
                    string endpoint="http://127.0.0.1:"+gate.Port+"/v1/chat/completions";
                    using(var client=new WebClient { Proxy=null })
                    {
                        client.Headers[HttpRequestHeader.Authorization]="Bearer "+token;client.Headers[HttpRequestHeader.ContentType]="application/json";
                        var data=client.UploadString(endpoint,RelayJson.Encode(new { model=rate.Model,messages=messages,max_tokens=100 }));
                        Check(data.Contains("test-response") && store.Entries(p.Job).Last().Source=="local-script","authenticated script end to end");
                    }
                    using(var client=new WebClient {Proxy=null}) Reject(()=>client.UploadString(endpoint,"{}"),"gateway rejects missing scoped token");
                }
                File.WriteAllText(Path.Combine(p.Root,"work.txt"),new string('x',1100000));p.ScratchMb=1;
                Reject(()=>RelayFiles.Copy(p,store,CancellationToken.None),"disk check before copy");
            }
            string id=Guid.NewGuid().ToString();Check(RelayCodex.ThreadId("codex://threads/"+id)==id,"desktop deep link");
            var t=RelayCodex.ReadTurns(new RelayThread {Status="notLoaded"},new object[]{RelayJson.Decode<object>("{\"id\":\"x\",\"status\":\"failed\",\"error\":{\"codexErrorInfo\":\"usageLimitExceeded\"},\"items\":[{\"type\":\"agentMessage\",\"text\":\"checkpoint\"}]}")});
            Check(t.Terminal && t.Exhausted && t.History.Contains("checkpoint"),"only official terminal quota exhaustion triggers relay");
            AccountingAndRetention(dir);
            var now=DateTime.UtcNow;var target=new QuotaTarget(Services.Codex,"5 hour","%");var series=new QuotaSeries(target,"account");
            var work=new WorkSession(Path.Combine(dir,"work.json"));work.Enable(true,now);var opts=DisplayOptions.Defaults(false);opts.FocusMode=true;
            var preset=new WorkPreset { Name="90 分鐘",Minutes=90,Targets=new List<QuotaTarget>{target},Rules=new[]{30m,15m,5m}.Select(n=>new WorkRule{Target=target,Level=n}).ToList() };
            series.Current=Reading(now,70);work.StorePreset(preset);Check(work.Start(new[]{series},90,opts,now,preset),"work preset starts");
            series.Current=Reading(now.AddSeconds(1),12);Check(work.Observe(series,opts) && work.LastAlert.Level==15,"coalesces to most severe");
            work=new WorkSession(Path.Combine(dir,"work.json"));work.Enable(true,now.AddSeconds(2));Check(work.Presets.Count==1 && !work.Observe(series,opts),"preset and delivered flags survive restart");
            work.Silence(false,now.AddMinutes(15));series.Current=Reading(now.AddMinutes(14),4);
            Check(!work.Observe(series,opts) && work.Due(opts,now.AddMinutes(15)).Count==1 && work.Due(opts,now.AddMinutes(15)).Count==0,"snoozed threshold delivered once");
        }
    }
}
