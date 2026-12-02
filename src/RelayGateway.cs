using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace QuotaDesk
{
    internal sealed class RelayGateway : IDisposable
    {
        private readonly RelayStore store;
        private readonly RelayApi api;
        private readonly CancellationTokenSource stop=new CancellationTokenSource();
        private readonly SemaphoreSlim slots=new SemaphoreSlim(6);
        private readonly TcpListener socket;
        internal int Port { get { return ((IPEndPoint)socket.LocalEndpoint).Port; } }
        internal RelayGateway(RelayStore data,RelayApi service,int port)
        {
            store=data; api=service; socket=new TcpListener(IPAddress.Loopback,port);
            socket.Server.ExclusiveAddressUse=true;
            socket.Start(12); Listen();
        }
        private async void Listen()
        {
            try
            {
                while (!stop.IsCancellationRequested)
                {
                    var client=await socket.AcceptTcpClientAsync().ConfigureAwait(false);
                    if (!slots.Wait(0)) { client.Dispose(); continue; }
                    Serve(client);
                }
            }
            catch (ObjectDisposedException) { }
            catch (SocketException) { }
        }
        private static byte[] ReadHeaders(Stream s)
        {
            var bytes=new List<byte>(); int state=0;
            var end=new byte[]{13,10,13,10};
            while (state<4 && bytes.Count<16384)
            {
                int b=s.ReadByte(); if (b<0) throw new EndOfStreamException();
                bytes.Add((byte)b); state=b==end[state]?state+1:b==13?1:0;
            }
            if (state!=4) throw new RelayRefused("HTTP 標頭過大。",400);
            return bytes.ToArray();
        }
        private static void Reply(Stream s,int code,object obj)
        {
            byte[] body=Encoding.UTF8.GetBytes(RelayJson.Encode(obj));
            byte[] header=Encoding.ASCII.GetBytes("HTTP/1.1 "+code+" "+(code==200?"OK":"Request rejected")+"\r\nConnection: close\r\nContent-Type: application/json; charset=utf-8\r\nContent-Length: "+body.Length+"\r\n\r\n");
            s.Write(header,0,header.Length); s.Write(body,0,body.Length);
        }
        private async void Serve(TcpClient client)
        {
            using (client)
            using (var cancel=CancellationTokenSource.CreateLinkedTokenSource(stop.Token))
            using (cancel.Token.Register(client.Close))
            {
                try
                {
                    client.ReceiveTimeout=client.SendTimeout=10000;
                    cancel.CancelAfter(TimeSpan.FromMinutes(4));
                    await Task.Run(async () => {
                        using (var s=client.GetStream())
                        {
                            bool started=false;
                            try
                            {
                                var lines=Encoding.ASCII.GetString(ReadHeaders(s)).Split(new[]{"\r\n"},StringSplitOptions.RemoveEmptyEntries);
                                if (lines.Length==0 || lines[0]!="POST /v1/chat/completions HTTP/1.1") throw new RelayRefused("僅支援 POST /v1/chat/completions。",404);
                                var headers=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                                foreach (var line in lines.Skip(1))
                                {
                                    int at=line.IndexOf(':');
                                    if (at<=0 || headers.ContainsKey(line.Substring(0,at))) throw new RelayRefused("HTTP 標頭無效。",400);
                                    headers.Add(line.Substring(0,at),line.Substring(at+1).Trim());
                                }
                                string authorization,host,length;
                                if (!headers.TryGetValue("Host",out host) || (host!="127.0.0.1:"+Port && host!="localhost:"+Port) ||
                                    headers.ContainsKey("Origin") || !headers.TryGetValue("Authorization",out authorization) ||
                                    !authorization.StartsWith("Bearer ",StringComparison.OrdinalIgnoreCase)) throw new RelayRefused("需要本機腳本識別碼。",401);
                                string hash=RelayJson.Hash(Encoding.UTF8.GetBytes(authorization.Substring(7)));
                                var p=store.Projects().FirstOrDefault(v=>!v.Closed && v.AllowGateway && v.Tokens.ContainsKey(hash));
                                if (p==null) throw new RelayRefused("腳本識別碼無效或已停用。",403);
                                int n;
                                if (headers.ContainsKey("Transfer-Encoding") || !headers.TryGetValue("Content-Length",out length) ||
                                    !int.TryParse(length,out n) || n<1 || n>768*1024) throw new RelayRefused("需要有效的內容長度。",413);
                                var body=new byte[n];
                                for (int offset=0;offset<n;) { int read=s.Read(body,offset,n-offset); if (read==0) throw new EndOfStreamException(); offset+=read; }
                                var query=RelayJson.Decode<object>(RelayJson.Utf8.GetString(body));
                                var allowed=new[]{"messages","model","max_tokens","max_completion_tokens","stream","stream_options"};
                                if(RelayJson.Map(query).Keys.Any(k=>!allowed.Contains(k)))
                                    throw new RelayRefused("此入口支援文字訊息、模型、輸出上限與串流。請移除其他參數。",400);
                                var rate=p.Rates.FirstOrDefault(v=>v.Model==RelayJson.Str(query,"model"));
                                string step;
                                if (!headers.TryGetValue("X-QuotaDesk-Step",out step)) step="chat";
                                bool streaming=object.Equals(RelayJson.Get(query,"stream"),true);
                                long max=RelayJson.Count(query,"max_completion_tokens",RelayJson.Count(query,"max_tokens",p.MaxOutput));
                                if (max<=0 || max>p.MaxOutput) throw new RelayRefused("單次輸出超過設定。",400);
                                Func<string,Task> emit=null;
                                if (streaming) emit=async line=>{
                                    if (!started)
                                    {
                                        var head=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nCache-Control: no-cache\r\nConnection: close\r\n\r\n");
                                        await s.WriteAsync(head,0,head.Length,cancel.Token).ConfigureAwait(false); started=true;
                                    }
                                    byte[] part=Encoding.UTF8.GetBytes(line);
                                    await s.WriteAsync(part,0,part.Length,cancel.Token).ConfigureAwait(false);
                                };
                                var answer=await api.Send(p,rate,p.Tokens[hash],RelayJson.Short(step,100),RelayJson.List(query,"messages"),(int)max,emit,cancel.Token,hash).ConfigureAwait(false);
                                if (!streaming) Reply(s,200,answer.Payload);
                            }
                            catch (Exception ex)
                            {
                                if (!started && !cancel.IsCancellationRequested)
                                {
                                    var refusal=ex as RelayRefused;
                                    Reply(s,refusal==null?502:refusal.Code,new { error = new { message=refusal==null?"請求中斷，請查看本機帳目。":refusal.Message } });
                                }
                            }
                        }
                    }).ConfigureAwait(false);
                }
                catch (Exception) { /* Closing the listener or a disconnected client ends this connection. */ }
                finally { slots.Release(); }
            }
        }
        public void Dispose() { stop.Cancel(); socket.Stop(); }
    }
}
