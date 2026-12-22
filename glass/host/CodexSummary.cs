using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;
using Row=QuotaDesk.InspectorMatch.Record;

namespace QuotaDesk
{
    // This object belongs to one authorized session reader. Only match already
    // observed thread hashes. Never infer titles from messages or a first prompt.
    internal sealed class CodexSummary : SummaryDatabase
    {
        internal sealed class Header {
            internal string project,label,agent,parent;
            internal long? depth;
            internal bool child;
            internal void Workspace(string cwd){
                if(String.IsNullOrWhiteSpace(cwd) || cwd.Length>512)return;
                string path=cwd.Replace('\\','/').TrimEnd('/');
                if(path.StartsWith("//?/",StringComparison.Ordinal))path=path.Substring(4);
                if(path.StartsWith("//",StringComparison.Ordinal) || !Regex.IsMatch(path,@"\A(/|[A-Za-z]:/)"))return;
                string name=path.Substring(path.LastIndexOf('/')+1);
                if(name=="." || name==".." || name.EndsWith(":"))return;
                label=SafeLabel(name,64);
                if(label!=null)project=InspectorHook.Hash(path.Length>1 && path[1]==':'?path.ToUpperInvariant():path);
            }
        }
        internal static Header FromHeader(XmlElement meta){
            string id=InspectorHook.Id(meta,"id"),session=InspectorHook.Id(meta,"session_id");
            string source=InspectorHook.Str(meta,"source");
            string kind=InspectorHook.Str(meta,"thread_source");
            var obj=InspectorHook.Field(meta,"source");
            if(id==null || (session!=null && id!=session) || source=="internal" || source=="exec" ||
                (kind!=null && kind!="user" && kind!="subagent" && kind!="sub_agent") ||
                (obj!=null && obj["internal"]!=null))return null;
            var agent=InspectorHook.Field(obj,"subagent")??InspectorHook.Field(obj,"sub_agent");
            var spawn=InspectorHook.Field(agent,"thread_spawn");
            var a=InspectorHook.Id(meta,"parent_thread_id");
            var b=InspectorHook.Id(spawn,"parent_thread_id");
            if(a==id || b==id || (a!=null && b!=null && a!=b))return null;
            var info=new Header{parent=a??b,child=a!=null || b!=null || spawn!=null || source=="subagent" ||
                kind=="subagent" || kind=="sub_agent",depth=InspectorHook.Count(spawn,"depth"),
                agent=SafeLabel(InspectorHook.Str(meta,"agent_nickname")??InspectorHook.Str(spawn,"agent_nickname")??
                    InspectorHook.Str(meta,"agent_role")??InspectorHook.Str(spawn,"agent_role"),64)};
            info.Workspace(InspectorHook.Str(meta,"cwd"));
            return info;
        }

        internal sealed class Status {
            public string index="absent",database="absent";
            public int titles,projects,children;
        }
        private readonly Dictionary<string,string> names=new Dictionary<string,string>();
        private readonly Dictionary<string,Header> details=new Dictionary<string,Header>();
        private readonly HashSet<string> ambiguous=new HashSet<string>();
        private readonly HashSet<string> wanted;
        private CodexSummary(Row[] rows,CancellationToken cancel):base(cancel){
            wanted=new HashSet<string>(rows.Select(r=>r.thread));
        }
        private string ReadNames(string path){
            InspectorHook.RequireSafe(path);
            if(!File.Exists(path))return "absent";
            using(var src=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                long end=src.Length;
                foreach(var line in InspectorSessions.Lines(src,Math.Max(0,end-4194304),end,token)){
                    if(line.Value.Length>8192)continue;
                    XmlElement row;
                    try{row=LocalFiles.Object(line.Value);}catch(Exception){continue;}
                    string id=InspectorHook.Id(row,"id");
                    if(id==null || !wanted.Contains(id))continue;
                    string title=SafeLabel(InspectorHook.Str(row,"thread_name"),128);
                    if(title!=null)names[id]=title;
                    else names.Remove(id);
                }
            }
            return names.Count==0?"empty":"ready";
        }
        protected override int Project(Row[] rows){
            var cols=Columns("threads");
            if(!cols.Contains("id"))throw new InvalidDataException();
            var fields=new[]{"id","title","cwd","agent_nickname","agent_role","parent_thread_id"};
            string order=cols.Contains("updated_at")?" ORDER BY updated_at DESC":"";
            Query("SELECT "+String.Join(",",fields.Select(f=>Pick(cols,f)))+" FROM threads"+order+" LIMIT 4096",s=>{
                string id=InspectorHook.Hash(Col(s,0,512));
                if(id==null || !wanted.Contains(id))return;
                if(details.ContainsKey(id)){ambiguous.Add(id);return;}
                var h=new Header{agent=SafeLabel(Col(s,3,512)??Col(s,4,512),64),parent=InspectorHook.Hash(Col(s,5,512))};
                h.Workspace(Col(s,2,2048));
                details[id]=h;
                string name=SafeLabel(Col(s,1,2048),128);
                if(name!=null && !names.ContainsKey(id))names[id]=name;
            });
            var edges=Columns("thread_spawn_edges");
            if(edges.Contains("child_thread_id") && edges.Contains("parent_thread_id"))
                Query("SELECT child_thread_id,parent_thread_id FROM thread_spawn_edges LIMIT 8192",s=>{
                    string child=InspectorHook.Hash(Col(s,0,512)),parent=InspectorHook.Hash(Col(s,1,512));
                    if(child==null || parent==null || !wanted.Contains(child))return;
                    Header h;
                    if(!details.TryGetValue(child,out h))details[child]=h=new Header();
                    if(h.parent!=null && h.parent!=parent)ambiguous.Add(child);
                    else h.parent=parent;
                });
            return details.Count-ambiguous.Count;
        }
        private static string Database(string home){
            InspectorHook.RequireSafe(home);
            return Directory.EnumerateFiles(home,"state_*.sqlite").Take(64)
                .Where(p=>Regex.IsMatch(Path.GetFileName(p),@"\Astate_[0-9]{1,6}\.sqlite\z"))
                .OrderByDescending(p=>Int32.Parse(Path.GetFileNameWithoutExtension(p).Substring(6))).FirstOrDefault();
        }
        // The cache is discarded when changing sources, pausing or turning summaries off.
        internal sealed class Cache {
            private string stamp;
            private DateTime retry;
            private CodexSummary current;
            private Status status;
            internal Status Apply(string folder,Row[] rows,IEnumerable<InspectionEvent> events,CancellationToken cancel){
                if(rows.Length==0)return new Status{database="empty",index="empty"};
                string home=Path.GetDirectoryName(folder);
                string index=Path.Combine(home,"session_index.jsonl");
                string path=null,key=null;
                try{
                    path=Database(home);
                    var files=path==null?new[]{index}:new[]{index,path,path+"-wal",path+"-shm",path+"-journal"};
                    key=String.Join("|",files.Select(f=>{
                        InspectorHook.RequireSafe(f);
                        var info=new FileInfo(f);
                        return f+(info.Exists?"|"+info.Length+"|"+info.LastWriteTimeUtc.Ticks:"");
                    }));
                }catch(Exception){key=null;}
                cancel.ThrowIfCancellationRequested();
                if(current==null || key!=stamp || DateTime.UtcNow>=retry || !current.wanted.SetEquals(rows.Select(r=>r.thread))){
                    var next=new CodexSummary(rows,cancel);
                    var state=new Status();
                    try{state.index=next.ReadNames(index);}
                    catch(OperationCanceledException){throw;}
                    catch(Exception){state.index="unavailable";next.names.Clear();}
                    if(path!=null){
                        var backup=new Dictionary<string,string>(next.names);
                        try{state.database=next.Inspect(path,rows);}
                        catch(OperationCanceledException){throw;}
                        catch(Exception){
                            state.database="unavailable";next.details.Clear();next.ambiguous.Clear();
                            next.names.Clear();foreach(var pair in backup)next.names.Add(pair.Key,pair.Value);
                        }
                    }
                    cancel.ThrowIfCancellationRequested();
                    current=next;status=state;
                    stamp=key;
                    retry=key==null || state.database=="unavailable" || state.index=="unavailable"?
                        DateTime.UtcNow.AddSeconds(10):DateTime.MaxValue;
                }
                return current.Decorate(rows,events,status);
            }
        }
        private Status Decorate(Row[] rows,IEnumerable<InspectionEvent> events,Status status){
            var headers=events.Where(e=>e.header!=null).ToLookup(e=>e.thread,e=>e.header);
            foreach(var g in rows.GroupBy(r=>r.thread)){
                var info=headers[g.Key].Distinct().ToList();
                Header db;
                if(!ambiguous.Contains(g.Key) && details.TryGetValue(g.Key,out db))info.Add(db);
                var owners=info.Select(h=>h.parent).Where(x=>x!=null).Distinct().ToArray();
                var projects=info.Where(h=>h.project!=null).GroupBy(h=>h.project).ToArray();
                string name;
                names.TryGetValue(g.Key,out name);
                foreach(var r in g){
                    if(!ambiguous.Contains(g.Key))r.title=name;
                    if(projects.Length==1){r.project=projects[0].Key;r.projectName=projects[0].First().label;}
                    r.child=owners.Length>0 || info.Any(h=>h.child || h.depth>0);
                    if(owners.Length==1 && owners[0]!=g.Key && !ambiguous.Contains(g.Key))r.parent=owners[0];
                    r.agent=info.Select(x=>x.agent).FirstOrDefault(a=>a!=null);
                    r.depth=info.Select(x=>x.depth).FirstOrDefault(a=>a.HasValue);
                }
            }
            return new Status{index=status.index,database=status.database,
                titles=rows.Where(r=>r.title!=null).Select(r=>r.thread).Distinct().Count(),
                projects=rows.Where(r=>r.project!=null).Select(r=>r.project).Distinct().Count(),
                children=rows.Where(r=>r.child).Select(r=>r.thread).Distinct().Count()};
        }
    }
}
