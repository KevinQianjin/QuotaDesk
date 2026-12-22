using System;
using System.IO;
using System.Xml;
using System.Text;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace QuotaDesk
{
    // The cache contains allowed metadata only. Original lines never reach WebView2.
    internal sealed class InspectionEvent
    {
        public string type, thread, turn, response, model, effort, work, origin, key;
        public long at;
        public long? window, input, output, reasoning, duration, firstToken, cached;
        internal bool partial,cut;
        internal CodexSummary.Header header;
    }

    internal sealed class InspectorSessions
    {
        private sealed class Entry
        {
            public long length, stamp, offset;
            public string current, thread, guard;
            public InspectionEvent[] events;
            public bool summaries;
        }
        private readonly bool summaries;
        internal readonly CodexSummary.Cache Summaries=new CodexSummary.Cache();
        internal InspectorSessions(bool summaries=false){this.summaries=summaries;}
        private readonly Dictionary<string,Entry> cache=new Dictionary<string,Entry>(StringComparer.OrdinalIgnoreCase);
        private const int MaxLine=262144, Tail=1572864;
        private static readonly Regex Header=new Regex(@"^\s*\{\s*""timestamp""\s*:\s*""[^""]{1,60}""\s*,\s*(?:""ordinal""\s*:\s*[0-9]+\s*,\s*)?""type""\s*:\s*""(session_meta|turn_context|token_usage_record|event_msg)""");
        private static readonly Regex EventKind=new Regex(@"""payload""\s*:\s*\{\s*""type""\s*:\s*""(thread_settings_applied|task_started|task_complete|turn_started|turn_complete|token_count|turn_aborted)""");
        internal static string Effort(string value)
        {
            return new[]{"none","minimal","low","medium","high","xhigh","max","ultra","persistent"}.Contains(value)?value:null;
        }
        private static string Origin(XmlElement meta)
        {
            string from=(InspectorHook.Str(meta,"originator")??"").ToLowerInvariant();
            if(from=="codex desktop" || from=="codex_desktop" || from=="codex.app" || from=="codex desktop app" || from=="codex_desktop_app")return "desktop";
            if(InspectorHook.Str(meta,"source")=="cli" || from=="codex_cli_rs")return "cli";
            return "codex";
        }
        private static bool IsMain(XmlElement meta)
        {
            string source=InspectorHook.Str(meta,"source"),kind=InspectorHook.Str(meta,"thread_source");
            string id=InspectorHook.Id(meta,"id"),session=InspectorHook.Id(meta,"session_id");
            var nested=InspectorHook.Field(meta,"source");
            return id!=null && (session==null || session==id) && (kind==null || kind=="user") &&
                InspectorHook.Str(meta,"parent_thread_id")==null && InspectorHook.Str(meta,"agent_role")==null &&
                InspectorHook.Str(meta,"agent_nickname")==null && source!="subagent" && source!="internal" && source!="exec" &&
                (nested==null || (nested["subagent"]==null && nested["sub_agent"]==null && nested["internal"]==null));
        }

        internal static IEnumerable<KeyValuePair<long,byte[]>> Lines(Stream input,long start,long end,CancellationToken token)
        {
            input.Position=start;
            var block=new byte[32768];
            using(var line=new MemoryStream()){
                bool skip=start>0;
                long position=start;
                while(input.Position<end){
                    token.ThrowIfCancellationRequested();
                    long offset=input.Position;
                    int read=input.Read(block,0,(int)Math.Min(end-offset,block.Length));
                    if(read<=0)yield break;
                    int first=0;
                    while(first<read){
                        int nl=Array.IndexOf<byte>(block,10,first,read-first);
                        int count=(nl<0?read:nl)-first;
                        if(line.Length+count>MaxLine)skip=true;
                        if(!skip && count>0)line.Write(block,first,count);
                        if(nl<0)break;
                        if(!skip && line.Length>0)yield return new KeyValuePair<long,byte[]>(position,line.ToArray());
                        line.SetLength(0);skip=false;first=nl+1;position=offset+first;
                    }
                }
                // No newline means the last write can still be in progress.
            }
        }
        private static XmlElement Decode(byte[] bytes)
        {
            var start=Encoding.UTF8.GetString(bytes,0,Math.Min(320,bytes.Length)).TrimStart('\ufeff');
            var match=Header.Match(start);
            if(!match.Success || (match.Groups[1].Value=="event_msg" && !EventKind.IsMatch(start)))return null;
            try{return LocalFiles.Object(bytes);}catch(Exception){return null;}
        }
        private static long? Window(XmlElement p)
        {
            long? size=InspectorHook.Count(p,"model_context_window");
            return size>0?size:null;
        }
        private static void Usage(InspectionEvent e,XmlElement data)
        {
            e.input=InspectorHook.Count(data,"input_tokens");e.output=InspectorHook.Count(data,"output_tokens");
            e.reasoning=InspectorHook.Count(data,"reasoning_output_tokens");
            e.cached=InspectorHook.Count(data,"cached_input_tokens")??InspectorHook.Count(data,"cached_tokens");
        }
        internal static InspectionEvent[] Read(Stream input,long length,CancellationToken cancel)
        {
            return Read(input,length,cancel,null,new Entry());
        }
        // Check the bytes around the previous append boundary before reusing metadata.
        // A partial final line is never committed. Retain only parsed fields and a digest.
        private static string Guard(Stream input,long offset)
        {
            var bytes=new byte[(int)Math.Min(offset,256)];
            input.Position=offset-bytes.Length;
            int n=0;
            while(n<bytes.Length){
                int count=input.Read(bytes,n,bytes.Length-n);
                if(count==0)throw new EndOfStreamException();
                n+=count;
            }
            return InspectorHook.Hash(Convert.ToBase64String(bytes));
        }
        private static InspectionEvent[] Read(Stream input,long length,CancellationToken cancel,Entry old,Entry next)
        {
            var first=Lines(input,0,Math.Min(length,MaxLine+1),cancel).FirstOrDefault();
            if(first.Key!=0 || first.Value==null)return new InspectionEvent[0];
            var header=Decode(first.Value);
            var meta=InspectorHook.Field(header,"payload");
            if(InspectorHook.Str(header,"type")!="session_meta")return new InspectionEvent[0];
            var labels=next.summaries?CodexSummary.FromHeader(meta):null;
            if(!IsMain(meta) && (labels==null || !labels.child))return new InspectionEvent[0];
            string thread=InspectorHook.Id(meta,"id"),origin=Origin(meta),current=null;
            var items=new List<InspectionEvent>();
            next.thread=thread;
            long offset=Math.Max(0,length-Tail);
            bool truncated=offset>0;
            if(old!=null && old.thread==thread && length>old.length && old.offset>offset &&
               old.guard!=null && Guard(input,old.offset)==old.guard){
                offset=old.offset-1;
                current=old.current;
                items.AddRange(old.events);
                truncated=false;
            }
            next.offset=offset>0?offset+1:first.Value.Length+1;
            string cutTurn=null;
            foreach(var pair in Lines(input,offset,length,cancel)){
                next.offset=pair.Key+pair.Value.Length+1;
                if(pair.Key==0)continue;
                var row=Decode(pair.Value);
                if(row==null)continue;
                var p=InspectorHook.Field(row,"payload");
                string type=InspectorHook.Str(row,"type");
                DateTimeOffset time;
                if(p==null || !DateTimeOffset.TryParse(InspectorHook.Str(row,"timestamp"),CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out time) ||
                    time.Year<2020 || time>DateTimeOffset.UtcNow.AddMinutes(5))continue;
                string turn=InspectorHook.Id(p,"turn_id"),parent=InspectorHook.Id(p,"thread_id");
                if(parent!=null && parent!=thread)continue;
                if(type=="event_msg")type=InspectorHook.Str(p,"type");
                if(type=="task_started" || type=="turn_started"){current=turn;truncated=false;}
                if(type=="turn_aborted"){
                    turn=turn??current;current=null;
                    if(turn==null)continue;
                }
                if(truncated && turn!=null){cutTurn=turn;truncated=false;}
                var e=new InspectionEvent{thread=thread,turn=turn,at=time.ToUnixTimeMilliseconds(),origin=origin,header=labels,cut=turn!=null && turn==cutTurn};
                switch(type){
                    case "task_started":case "turn_started":
                        if(turn==null || !Window(p).HasValue)continue;
                        e.type="window";e.window=Window(p);break;
                    case "thread_settings_applied":
                        // Only a snapshot within the current turn. Never carry a prior setting forward.
                        if(current==null || (turn!=null && current!=turn))continue;
                        var snapshot=InspectorHook.Field(p,"thread_settings");
                        e.turn=current;e.type="settings";e.model=InspectorHook.Model(snapshot);
                        e.effort=Effort(InspectorHook.Str(snapshot,"reasoning_effort"));
                        if(e.model==null && e.effort==null)continue;
                        break;
                    case "turn_aborted":e.type="aborted";break;
                    case "task_complete":case "turn_complete":
                        current=null;
                        if(turn==null)continue;
                        e.type="complete";
                        e.duration=InspectorHook.Count(p,"duration_ms");
                        e.firstToken=InspectorHook.Count(p,"time_to_first_token_ms");
                        break;
                    case "turn_context":
                        current=turn;
                        if(turn==null)continue;
                        e.type="context";e.window=Window(p);e.model=InspectorHook.Model(p);
                        e.effort=Effort(InspectorHook.Str(p,"effort")??InspectorHook.Str(p,"reasoning_effort"));
                        var mode=InspectorHook.Str(InspectorHook.Field(p,"collaboration_mode"),"mode");
                        e.work=mode=="plan"?"plan":mode=="default"?"default":"other";
                        break;
                    case "token_usage_record":
                        if(parent!=thread || turn==null)continue;
                        var root=InspectorHook.Id(p,"session_id");
                        if(root!=null && root!=thread)continue;
                        e.type="local";e.window=Window(p);e.response=InspectorHook.Id(p,"response_id");
                        e.model=InspectorHook.Model(p);
                        Usage(e,InspectorHook.Field(p,"usage"));
                        break;
                    case "token_count":
                        // Earlier Codex versions provide a turn-level observation only.
                        e.turn=turn??current;
                        if(e.turn==null)continue;
                        e.type="legacy";e.window=Window(InspectorHook.Field(p,"info"));Usage(e,InspectorHook.Field(InspectorHook.Field(p,"info"),"last_token_usage"));
                        if(e.input==null && e.output==null && e.reasoning==null){if(!e.window.HasValue)continue;e.type="window";}
                        break;
                    default:continue;
                }
                e.key=InspectorHook.Hash(thread+"|"+pair.Key.ToString(CultureInfo.InvariantCulture)+"|"+e.at);
                items.Add(e);
            }
            next.current=current;
            next.guard=Guard(input,next.offset);
            // Bound each file, including long-running conversations.
            int skip=Math.Max(0,items.Count-1800);
            if(skip>0 && items[skip-1].turn==items[skip].turn)items[skip].cut=true;
            var result=items.Skip(skip).ToArray();
            foreach(var e in result)e.partial=e.cut || (next.offset<length && e.turn==result[result.Length-1].turn);
            return result;
        }

        private static IEnumerable<FileInfo> Recent(string root,CancellationToken token)
        {
            // Follow only the numeric year/month/day tree, never links or archived sessions.
            var pending=new Stack<KeyValuePair<string,int>>();
            pending.Push(new KeyValuePair<string,int>(root,0));
            int scanned=0,files=0;
            while(pending.Count!=0 && scanned++<120 && files<800){
                token.ThrowIfCancellationRequested();
                var node=pending.Pop();
                if(!InspectorHook.SafePath(node.Key))continue;
                var dir=new DirectoryInfo(node.Key);
                if(!dir.Exists)continue;
                if(node.Value<3){
                    foreach(var sub in dir.EnumerateDirectories().Take(512).Where(d=>Regex.IsMatch(d.Name,@"\A[0-9]{1,4}\z"))
                        .OrderBy(d=>int.Parse(d.Name,CultureInfo.InvariantCulture)))
                        pending.Push(new KeyValuePair<string,int>(sub.FullName,node.Value+1));
                }
                foreach(var file in dir.EnumerateFiles("rollout-*.jsonl").Take(800-files)){
                    files++;
                    if((file.Attributes&FileAttributes.ReparsePoint)==0 && file.Name.EndsWith(".jsonl",StringComparison.OrdinalIgnoreCase))yield return file;
                }
            }
        }

        internal List<InspectionEvent> Collect(string root,CancellationToken cancel)
        {
            var result=new List<InspectionEvent>();
            InspectorHook.RequireSafe(root);
            if(!Directory.Exists(root))throw new DirectoryNotFoundException();
            var kept=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var file in Recent(root,cancel).OrderByDescending(x=>x.LastWriteTimeUtc).Take(24)){
                cancel.ThrowIfCancellationRequested();
                try{
                    Entry old;
                    long length=file.Length,modified=file.LastWriteTimeUtc.Ticks;
                    if(!cache.TryGetValue(file.FullName,out old) || old.length!=length || old.stamp!=modified){
                        InspectorHook.RequireSafe(file.FullName);
                        using(var src=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                            var next=new Entry{length=length,stamp=modified,summaries=summaries};
                            next.events=Read(src,length,cancel,old,next);
                            old=next;
                        }
                        cache[file.FullName]=old;
                    }
                    kept.Add(file.FullName);
                    result.AddRange(old.events);
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
            foreach(string path in cache.Keys.Where(k=>!kept.Contains(k)).ToArray())cache.Remove(path);
            return result;
        }
    }
}
