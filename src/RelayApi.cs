using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace QuotaDesk
{
    internal sealed class RelayAnswer
    {
        internal object Payload;
        internal string Content,FinishReason;
        internal RelayReceipt Receipt;
    }

    internal sealed class RelayApi : IDisposable
    {
        private readonly RelayStore store;
        private readonly Func<string,Connection> credential;
        private readonly HttpClient http;
        internal RelayApi(RelayStore ledger,Func<string,Connection> keys,HttpMessageHandler transport=null)
        {
            store=ledger; credential=keys;
            http=new HttpClient(transport ?? new HttpClientHandler { AllowAutoRedirect=false }) { Timeout=TimeSpan.FromMinutes(3) };
        }
        internal bool? ConnectedRegion(string service)
        {
            var key=credential(service);
            return key==null || string.IsNullOrEmpty(key.Key)?(bool?)null:key.International;
        }
        private const int SummaryPrefixLimit=8192;
        private static readonly char[] SummaryEnds={',','}'};
        private static readonly Regex FirstSummary=new Regex(
            @"^\s*(?:\x60\x60\x60(?:json)?\s+)?\{\s*""summary""\s*:\s*(?<value>""(?:[^""\\]|\\.)*"")\s*[,}]",
            RegexOptions.CultureInvariant);
        // Only a complete, public JSON summary can become an event. Document content is never streamed to the board.
        internal static string ReadSummary(string prefix)
        {
            var match=FirstSummary.Match(prefix);
            if(!match.Success)return null;
            try{return RelayJson.Decode<string>(match.Groups["value"].Value);}
            catch(ArgumentException){return null;}
            catch(InvalidOperationException){return null;}
            catch(FormatException){return null;}
        }
        internal static bool Usage(object body,RelayReceipt r,RelayRate rate)
        {
            object u=RelayJson.Get(body,"usage");
            long input=RelayJson.Count(u,"prompt_tokens"), output=RelayJson.Count(u,"completion_tokens");
            if (input<0 || output<0) return false;
            object details=RelayJson.Get(u,"prompt_tokens_details");
            long cached=RelayJson.Count(u,"prompt_cache_hit_tokens",RelayJson.Count(u,"cached_tokens",RelayJson.Count(details,"cached_tokens",0)));
            long written=RelayJson.Count(details,"cache_write_tokens",0);
            if (cached<0 || written<0 || cached>input || written>input || cached+written>input || input>100000000 || output>100000000) return false;
            r.Input=input; r.Cached=cached; r.CacheWrite=written; r.Output=output;
            r.Cost=rate.Estimate(input,cached,written,output);
            return true;
        }
        internal async Task<RelayAnswer> Send(RelayProject p,RelayRate rate,string source,string step,object[] messages,int max,
            Func<string,Task> stream,CancellationToken cancel,string scriptHash=null,RelayFlow flow=null,bool confirmedCardRate=false,string effort=null)
        {
            if (rate==null || (rate.Service!=Services.Kimi && rate.Service!=Services.DeepSeek)) throw new RelayRefused("請選擇已設定的官方模型。",400);
            var key=credential(rate.Service);
            if (key==null || string.IsNullOrEmpty(key.Key)) throw new RelayRefused("請先在額度卡連接這個平台的金鑰。",401);
            bool kimi=rate.Service==Services.Kimi;
            if (kimi && rate.Currency!=(key.International?"USD":"CNY")) throw new RelayRefused("Kimi 金鑰地區與設定幣別不同。");
            if (messages==null || messages.Length<1 || messages.Length>256) throw new RelayRefused("訊息數量無效。",400);
            var clean=new List<object>();
            foreach (var m in messages)
            {
                string role=RelayJson.Str(m,"role");
                var content=RelayJson.Get(m,"content") as string;
                if (content==null || !new[]{"system","user","assistant"}.Contains(role)) throw new RelayRefused("只接受文字訊息。",400);
                clean.Add(new { role, content });
            }
            bool liveOutput=flow!=null && !kimi;
            bool streaming=liveOutput || stream!=null;
            var body=new Dictionary<string,object> { {"model",rate.Model},{"messages",clean},{"stream",streaming} };
            if(effort!=null)
            {
                effort=CardModels.CheckEffort(rate.Service,rate.Model,effort);
                body.Add("thinking",new {type=effort=="off"?"disabled":"enabled"});
                if(effort!="off")body.Add("reasoning_effort",effort);
            }
            body.Add(kimi?"max_completion_tokens":"max_tokens",max);
            if (streaming) body.Add("stream_options",new { include_usage=true });
            string json=RelayJson.Encode(body);
            int size=Encoding.UTF8.GetByteCount(json);
            if (size>768*1024) throw new RelayRefused("內容過大，請縮小工作範圍。",413);
            string endpoint=kimi?(key.International?"https://api.moonshot.ai/v1/chat/completions":"https://api.moonshot.cn/v1/chat/completions"):
                "https://api.deepseek.com/chat/completions";
            cancel.ThrowIfCancellationRequested();
            using (var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel))
            using (var request=new HttpRequestMessage(HttpMethod.Post,endpoint))
            {
                timeout.CancelAfter(TimeSpan.FromMinutes(3));
                request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key.Key);
                request.Content=new StringContent(json,Encoding.UTF8,"application/json");
                var r=store.Reserve(p,rate,source,step,size,max,key.Id,scriptHash,confirmedCardRate);
#if LIQUID
                var monitor=kimi?null:MonitorCall.Begin(true,p.Id,step,rate.Model,effort);
                bool monitorComplete=false;
#endif
                string status="待核對", error="回覆未確認";bool terminalUsage=false;
                try
                {
                    var sending=http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,timeout.Token);
                    if(flow!=null)store.Flows.Dispatch(flow,r,RelayJson.Str(messages.Last(),"content"),RelayJson.Str(messages.First(),"content"));
                    using (var response=await sending.ConfigureAwait(false))
                    using (timeout.Token.Register(response.Dispose))
                    {
                        int code=(int)response.StatusCode;
                        if (!response.IsSuccessStatusCode)
                        {
                            error="HTTP "+code;
                            if (code>=400 && code<500 && code!=408) status="失敗";
                            throw new RelayRefused(rate.Service+" "+error,code);
                        }
                        if(flow!=null)store.Flows.Step(flow,FlowStage.Model,FlowState.Running,"平台已回應，正在接收修訂內容。");
                        object result;string content,finish=null;bool refused=false;
                        var type=response.Content.Headers.ContentType;
                        if (!streaming || (liveOutput && type!=null && type.MediaType=="application/json"))
                        {
                            using (var data=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                                result=RelayJson.Decode<object>(Encoding.UTF8.GetString(LocalFiles.Read(data)));
#if LIQUID
                            if(monitor!=null)monitor.Chunk(result);
#endif
                            r.RemoteId=RelayJson.Str(result,"id");
                            if (!Usage(result,r,rate)) throw new RelayRefused("平台未回傳完整用量，費用待核對。",502);
                            status="完成"; error=null;
                            var choice=RelayJson.List(result,"choices").FirstOrDefault();
                            var message=RelayJson.Get(choice,"message");refused=RelayJson.Str(message,"refusal").Length>0;
                            content=RelayJson.Str(message,"content");finish=RelayJson.Str(choice,"finish_reason");
                            store.Flows.Count(flow,content.Length);
                        }
                        else
                        {
                            var output=liveOutput?new StringBuilder():null;
                            result=null; bool done=false, metered=false, summaryChecked=false; long read=0;
                            using (var input=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                            using (var reader=new StreamReader(input,Encoding.UTF8))
                            {
                                string line;
                                while ((line=await reader.ReadLineAsync().ConfigureAwait(false))!=null)
                                {
                                    read+=line.Length;
                                    if (read>RelayJson.MaxBytes) throw new IOException("串流超過讀取上限。");
                                    if (!line.StartsWith("data:",StringComparison.Ordinal)) continue;
                                    string value=line.Substring(5).Trim();
                                    if (value=="[DONE]") { done=true; break; }
                                    var chunk=RelayJson.Decode<object>(value);
                                    if (RelayJson.Get(chunk,"error")!=null) throw new IOException("平台中斷回覆。");
#if LIQUID
                                    if(monitor!=null)monitor.Chunk(chunk);
#endif
                                    string remoteId=RelayJson.Str(chunk,"id");if(remoteId.Length>0)r.RemoteId=remoteId;
                                    timeout.CancelAfter(TimeSpan.FromMinutes(3));
                                    bool hasUsage=Usage(chunk,r,rate);metered|=hasUsage;
                                    var choices=RelayJson.List(chunk,"choices");
                                    if(hasUsage && (choices.Length==0 || choices.Any(c=>RelayJson.Str(c,"finish_reason").Length>0)))terminalUsage=true;
                                    var choice=choices.FirstOrDefault();
                                    if(RelayJson.Str(RelayJson.Get(choice,"delta"),"refusal").Length>0)refused=true;
                                    string why=RelayJson.Str(choice,"finish_reason");if(why.Length>0)finish=why;
                                    if(liveOutput)
                                    {
                                        string delta=RelayJson.Str(RelayJson.Get(choice,"delta"),"content");
                                        output.Append(delta);store.Flows.Count(flow,output.Length);
                                        if(!summaryChecked && delta.IndexOfAny(SummaryEnds)>=0)
                                        {
                                            string summary=ReadSummary(output.ToString(0,Math.Min(output.Length,SummaryPrefixLimit)));
                                            if(summary!=null){store.Flows.ReplySummary(flow,summary);summaryChecked=true;}
                                        }
                                        if(output.Length>=SummaryPrefixLimit)summaryChecked=true;
                                    }
                                    if(stream!=null)await stream(line+"\n\n").ConfigureAwait(false);
                                }
                            }
                            if (!done || !metered) throw new IOException(terminalUsage?"平台已回報最終用量，回覆串流中斷。":"串流中斷或用量尚未確認。");
                            status="完成"; error=null;
                            content=output==null?"":output.ToString();
                            if(stream!=null)await stream("data: [DONE]\n\n").ConfigureAwait(false);
                        }
                        if(liveOutput && (refused || finish!="stop"))r.Detail=RelayRefused.Incomplete(refused?"content_filter":finish).Message;
#if LIQUID
                        monitorComplete=!refused && finish=="stop";
#endif
                        return new RelayAnswer { Content=content, FinishReason=refused?"content_filter":finish, Payload=result, Receipt=r };
                    }
                }
                catch(Exception ex){
                    if(status=="待核對"){
                        r.Detail=cancel.IsCancellationRequested?"已停止接收回覆。":timeout.IsCancellationRequested?"平台連續三分鐘未回報進度。":
                            ex is RelayRefused?ex.Message:ex is IOException?"回覆串流中斷，或缺少完整用量。":"尚未收到完整的回覆與用量。";
                        if(terminalUsage){status="已核對";error="回覆中斷";r.Detail="已收到平台的最終用量，工作回覆未完整接收。";}
                        else ex.Data[typeof(RelayReceipt)]=r.Id;
                    }
                    throw;
                }
                finally {
#if LIQUID
                    if(monitor!=null)monitor.Finish(monitorComplete?"done":cancel.IsCancellationRequested?"cancelled":status=="失敗"?"failed":"incomplete");
#endif
                    store.Finish(r,status,error);
                }
            }
        }
        public void Dispose() { http.Dispose(); }
    }
}
