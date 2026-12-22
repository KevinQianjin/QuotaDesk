using System;
using System.Diagnostics;
using System.Linq;

namespace QuotaDesk
{
    // Observe only requests already owned by QuotaDesk. Never send traffic,
    // forward message text or change the result of the provider call.
    internal sealed class MonitorCall
    {
        internal static volatile Action<ActivityDatum> DeepSeek,Antigravity;
        private static MonitorCall latest;
        private readonly InspectorMatch.StartSignal start;
        internal static InspectorMatch.StartSignal RecentApiStart(long now){
            var call=System.Threading.Volatile.Read(ref latest);
            return call!=null && call.output==DeepSeek && call.start.Fresh(now)?call.start:null;
        }
        private readonly Action<ActivityDatum> output;
        private readonly ActivityDatum row;
        private readonly Stopwatch clock=Stopwatch.StartNew();
        private readonly bool api;
        private string responseId;
        private bool badId,missingId;
        private MonitorCall(Action<ActivityDatum> sink,bool deep,string project,string work,string model,string effort)
        {
            output=sink;api=deep;
            string hash=InspectorHook.Hash(project);
            row=new ActivityDatum{origin=deep?"api":"ag-cli",thread=hash,project=hash,work=InspectorHook.Hash(work),
                key=Guid.NewGuid().ToString("N"),model=InspectorHook.ValidModel(model)?model:null,
                effort=ActivityDatum.Power(effort=="off"?"none":effort)};
            if(deep && row.model!=null){
                long now=ActivityJournal.Now;
                start=new InspectorMatch.StartSignal{at=now,until=now+5000,scope=hash,model=row.model,effort=row.effort};
                System.Threading.Interlocked.Exchange(ref latest,this);
            }
        }
        internal static MonitorCall Begin(bool api,string project,string work,string model,string effort)
        {
            var observer=api?DeepSeek:Antigravity;
            return observer==null?null:new MonitorCall(observer,api,project,work,model,effort);
        }
        private static long? Count(object value,string name){
            long n=RelayJson.Count(value,name);return n<0 || n>1000000000L?null:(long?)n;
        }
        internal void Chunk(object part)
        {
            try{
                string id=RelayJson.Str(part,"id"),model=RelayJson.Str(part,"model");
                if(string.IsNullOrWhiteSpace(id) || id.Length>512)missingId=true;
                else if(responseId==null)responseId=id;
                else if(id!=responseId)badId=true;
                if(InspectorHook.ValidModel(model)){
                    if(row.reported!=null && row.reported!=model)row.conflict=true;
                    else row.reported=model;
                }
                if(!row.first.HasValue && RelayJson.List(part,"choices").Any(x=>{
                    var m=RelayJson.Get(x,"delta")??RelayJson.Get(x,"message");
                    return RelayJson.Str(m,"content").Length>0 || RelayJson.Str(m,"reasoning_content").Length>0;
                }))row.first=clock.ElapsedMilliseconds;
                var usage=RelayJson.Get(part,"usage");
                if(usage==null)return;
                row.input=Count(usage,"prompt_tokens");row.output=Count(usage,"completion_tokens");
                row.reason=Count(RelayJson.Get(usage,"completion_tokens_details"),"reasoning_tokens");
                row.cached=Count(usage,"prompt_cache_hit_tokens")??Count(RelayJson.Get(usage,"prompt_tokens_details"),"cached_tokens");
            }catch(Exception){badId=true;}
        }
        internal void Cli(string session,object result){
            row.thread=InspectorHook.Hash(session);
            var usage=RelayJson.Get(result,"usage");
            row.input=Count(usage,"input_tokens");row.output=Count(usage,"output_tokens");
            row.reason=Count(usage,"thinking_tokens");row.cached=Count(usage,"cache_read_tokens");
        }
        internal void Finish(string state)
        {
            try{
                if(api)System.Threading.Interlocked.CompareExchange(ref latest,null,this);
                if(output!=(api?DeepSeek:Antigravity))return;
                row.at=ActivityJournal.Now;row.state=state;row.elapsed=clock.ElapsedMilliseconds;
                if(api && (missingId || badId || responseId==null) && state=="done")row.state="incomplete";
                if(row.conflict || badId){row.reported=null;row.conflict=true;}
                output(row);
            }catch(Exception){ /* Monitoring must not affect the caller. */ }
        }
    }
}
