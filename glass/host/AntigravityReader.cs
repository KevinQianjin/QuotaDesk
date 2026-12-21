using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;

namespace QuotaDesk
{
    internal sealed class AntigravityReader
    {
        internal static readonly string[] Clients={"antigravity","antigravity-cli","antigravity-ide"};
        internal static string Home {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".gemini");}}
        internal sealed class Stats
        {
            public int found,files,skipped,missing,invalid,incomplete,limited;
            public int[] clients=new int[3];
        }
        private sealed class Tail
        {
            internal long offset;
            internal DateTime modified;
            internal readonly List<ActivityDatum> rows=new List<ActivityDatum>();
            internal int missing,invalid,limited,partial;
        }
        private Dictionary<string,Tail> files=new Dictionary<string,Tail>();
        internal Stats Last {get;private set;}
        internal static ActivityDatum Parse(byte[] bytes,string thread,string client,out bool missing)
        {
            missing=false;
            var f=ActivityJournal.Fields(bytes,"step_index","type","status","model","created_at","input_tokens","output_tokens","cache_read_tokens",
                "thinking_tokens","thinking","error","invocation_num","invocationNum","initial_num_steps","initialNumSteps",
                "root_conversation_id","rootConversationId","model_effort","reasoning_effort","effort");
            Func<string,string> get=k=>ActivityJournal.Get(f,k);
            var model=get("model");string type=(get("type")??"").ToLowerInvariant();
            if(type.Contains("user") || type.Contains("tool") || type.Contains("checkpoint") || type.Contains("system"))return null;
            if(!InspectorHook.ValidModel(model)){missing=true;return null;}
            var index=ActivityJournal.Number(get("step_index"));
            var stamp=get("created_at");
            DateTimeOffset date;
            long at=ActivityJournal.Number(stamp)??0;
            if(at>0 && at<10000000000L)at*=1000;
            if(at==0 && DateTimeOffset.TryParse(stamp,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out date))at=date.ToUnixTimeMilliseconds();
            if(!index.HasValue || at<1577836800000L || at>ActivityJournal.Now+60000)throw new InvalidDataException();
            string state=(get("status")??"").ToUpperInvariant();
            if(state=="ACTIVE" || state.Contains("RUNNING") || state.Contains("PENDING"))return null;
            return new ActivityDatum{
                at=at,thread=thread,origin=client,key=InspectorHook.Hash(client+"/"+thread+"/"+index),step=index,model=model,
                invocation=ActivityJournal.Number(get("invocation_num")??get("invocationNum")),
                initial=ActivityJournal.Number(get("initial_num_steps")??get("initialNumSteps")),
                root=InspectorHook.Hash(get("root_conversation_id")??get("rootConversationId")),
                effort=ActivityDatum.Power(get("effort")??get("model_effort")??get("reasoning_effort")),
                input=ActivityJournal.Number(get("input_tokens")),output=ActivityJournal.Number(get("output_tokens")),
                cached=ActivityJournal.Number(get("cache_read_tokens")),reason=ActivityJournal.Number(get("thinking_tokens")),hasThinking=get("thinking")=="1",
                state=state.Contains("CANCEL")?"cancelled":get("error")=="1"||state.Contains("ERROR")||state.Contains("FAIL")?"failed":"done"};
        }
        // Each file is limited to the most recent MiB. Retain a cursor at the
        // last complete newline, so a split UTF-8 character never becomes a row.
        private void Scan(FileInfo info,string client,Tail tail,ref long budget,CancellationToken cancel)
        {
            if(tail.modified==info.LastWriteTimeUtc && tail.offset+tail.partial==info.Length)return;
            using(var input=new FileStream(info.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                long length=input.Length;
                if(length<=tail.offset || length-tail.offset>1048576){
                    tail.rows.Clear();tail.offset=Math.Max(0,length-1048576);tail.limited=tail.offset>0?1:0;
                    tail.invalid=tail.missing=tail.partial=0;
                }
                int size=(int)(length-tail.offset);
                if(size>budget){Last.limited++;return;}
                budget-=size;
                bool skip=tail.offset>0 && tail.rows.Count==0 && tail.limited>0;
                input.Position=tail.offset;
                var buffer=new byte[size];int done=0,n;
                while(done<size && (n=input.Read(buffer,done,size-done))!=0)done+=n;
                string thread=InspectorHook.Hash(info.Directory.Parent.Parent.Name);
                int pos=0;
                for(int i=0;i<done;i++){
                    if(buffer[i]!=10)continue;
                    cancel.ThrowIfCancellationRequested();
                    int count=i-pos;
                    if(count>262144)tail.limited++;
                    else if(!skip && count>1){
                        try{
                            int bom=pos==0 && count>=3 && buffer[0]==239 && buffer[1]==187 && buffer[2]==191?3:0;
                            var line=new byte[count-bom];Buffer.BlockCopy(buffer,pos+bom,line,0,line.Length);
                            bool missing;
                            var row=Parse(line,thread,client,out missing);
                            if(missing)tail.missing++;
                            if(row!=null){
                                tail.rows.RemoveAll(r=>r.key==row.key);
                                tail.rows.Add(row);
                                if(tail.rows.Count>240){tail.rows.RemoveAt(0);tail.limited++;}
                            }
                        }catch(Exception){tail.invalid++;}
                    }
                    skip=false;pos=i+1;
                }
                tail.offset+=pos;tail.partial=done-pos;tail.modified=info.LastWriteTimeUtc;
            }
        }
        internal ActivityDatum[] Collect(string home,CancellationToken cancel)
        {
            Last=new Stats();
            var candidates=new List<KeyValuePair<FileInfo,int>>();
            for(int i=0;i<Clients.Length;i++){
                string root=Path.Combine(home,Clients[i],"brain");
                if(!InspectorHook.SafePath(root)){Last.skipped++;continue;}
                if(!Directory.Exists(root))continue;
                try{
                    int checkedDirs=0;
                    foreach(var dir in Directory.EnumerateDirectories(root)){
                        cancel.ThrowIfCancellationRequested();
                        if(++checkedDirs>1200){Last.limited++;break;}
                        string path=Path.Combine(dir,".system_generated","logs","transcript.jsonl");
                        if(!InspectorHook.SafePath(path)){Last.skipped++;continue;}
                        var info=new FileInfo(path);
                        if(info.Exists)candidates.Add(new KeyValuePair<FileInfo,int>(info,i));
                    }
                }catch(IOException){Last.skipped++;}catch(UnauthorizedAccessException){Last.skipped++;}
            }
            Last.found=candidates.Count;
            long budget=12*1048576;
            var updated=new Dictionary<string,Tail>();
            foreach(var c in candidates.OrderByDescending(x=>x.Key.LastWriteTimeUtc).Take(32)){
                cancel.ThrowIfCancellationRequested();
                var path=c.Key.FullName;
                Tail tail;
                if(!files.TryGetValue(path,out tail))tail=new Tail();
                try{
                    InspectorHook.RequireSafe(path);
                    Scan(c.Key,Clients[c.Value],tail,ref budget,cancel);
                    updated[path]=tail;Last.files++;Last.clients[c.Value]++;
                    Last.invalid+=tail.invalid;Last.missing+=tail.missing;Last.limited+=tail.limited;
                    if(tail.partial>0)Last.incomplete++;
                }catch(IOException){Last.skipped++;}catch(UnauthorizedAccessException){Last.skipped++;}
                catch(InvalidDataException){Last.skipped++;}
            }
            if(candidates.Count>32)Last.limited++;
            files=updated;
            return files.Values.SelectMany(t=>t.rows).OrderByDescending(x=>x.at).ToArray();
        }
    }
}
