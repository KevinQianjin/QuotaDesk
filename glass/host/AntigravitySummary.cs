using System;
using System.IO;
using System.Threading;

using System.Linq;
using System.Collections.Generic;
using Row=QuotaDesk.InspectorMatch.Record;

namespace QuotaDesk
{
    internal sealed class AntigravitySummary : SummaryDatabase
    {
        private AntigravitySummary(CancellationToken cancel):base(cancel){}
        private static string Workspace(string value){
            if(String.IsNullOrWhiteSpace(value))return null;
            if(value.TrimStart().StartsWith("[")){
                try{value=new System.Web.Script.Serialization.JavaScriptSerializer{RecursionLimit=4}.Deserialize<string[]>(value).FirstOrDefault();}
                catch(Exception){return null;}
            }
            Uri uri;
            if(!Uri.TryCreate(value,UriKind.Absolute,out uri) || !uri.IsFile || uri.IsUnc || uri.Host.Length>0)return null;
            return uri.AbsolutePath.TrimEnd('/');
        }
        private static string State(string status,string idleFlag,string killed){
            status=(status??"").ToLowerInvariant();
            if(killed=="1" || status=="killed" || status=="stopped")return "stopped";
            if(idleFlag=="1" || status=="running" || status=="active")return "busy";
            if(idleFlag=="0" || status=="idle" || status=="completed")return "idle";
            return null;
        }
        private sealed class Summary {
            internal string title,project,work,label,agent,parent,activity;
            internal long? depth,step;
        }
        protected override int Project(Row[] rows){
            var wanted=new HashSet<string>(rows.Select(r=>r.thread));
            var data=new Dictionary<string,Summary>();
            var duplicates=new HashSet<string>();
            var cols=Columns("conversation_summaries");
            var id=Pick(cols,"conversation_id","id");
            if(id=="NULL")throw new InvalidDataException();
            var fields=new[]{id,"title","project_id","workspace_uris","agent_name","parent_conversation_id",
                "nesting_depth","status","not_fully_idle","killed","last_user_input_step_index"};
            // Only constant identifiers from the allowlist reach SQLite. No prompts, paths or titles enter SQL.
            string query="SELECT "+String.Join(",",fields.Select(f=>Pick(cols,f)))+" FROM conversation_summaries LIMIT 4096";
            Query(query,st=>{
                var thread=InspectorHook.Hash(Col(st,0,512));
                if(thread==null || !wanted.Contains(thread))return;
                if(data.ContainsKey(thread)){duplicates.Add(thread);return;}
                string path=Workspace(Col(st,3,4096));
                var leaf=path==null?null:Uri.UnescapeDataString(path.Substring(path.LastIndexOf('/')+1));
                data[thread]=new Summary{title=SafeLabel(Col(st,1,2048),128),label=SafeLabel(leaf,64),
                    project=InspectorHook.Hash(Col(st,2,512)??path),work=InspectorHook.Hash(path),agent=SafeLabel(Col(st,4,512),64),
                    parent=InspectorHook.Hash(Col(st,5,512)),depth=ActivityJournal.Number(Col(st,6,8)),
                    activity=State(Col(st,7,64),Col(st,8,8),Col(st,9,8)),step=ActivityJournal.Number(Col(st,10,24))};
            });
            var relations=Columns("conversation_parents");
            string child=Pick(relations,"conversation_id","child_conversation_id","child_id");
            string parent=Pick(relations,"parent_conversation_id","parent_id");
            if(child!="NULL" && parent!="NULL"){
                Query("SELECT "+child+","+parent+" FROM conversation_parents LIMIT 8192",st=>{
                    var thread=InspectorHook.Hash(Col(st,0,512));
                    var owner=InspectorHook.Hash(Col(st,1,512));
                    Summary summary;
                    if(thread==null || owner==null || thread==owner || !data.TryGetValue(thread,out summary))return;
                    if(summary.parent!=null && summary.parent!=owner)duplicates.Add(thread);
                    else summary.parent=owner;
                });
            }
            token.ThrowIfCancellationRequested();
            foreach(var r in rows){
                Summary x;
                if(duplicates.Contains(r.thread) || !data.TryGetValue(r.thread,out x))continue;
                r.title=x.title;r.project=x.project??r.project;r.projectName=x.label;r.agent=x.agent;r.work=x.work??r.work;
                r.parent=x.parent==r.thread?null:x.parent;r.depth=x.depth;r.activity=x.activity;r.lastUserStep=x.step;
                r.child|=r.parent!=null || r.depth>0;
            }
            return data.Count-duplicates.Count;
        }
        internal static string Apply(string home,Row[] rows,CancellationToken cancel){
            string path=Path.Combine(home,"antigravity","conversation_summaries.db");
            if(!File.Exists(path))return "absent";
            if(rows.Length==0)return "empty";
            try{return new AntigravitySummary(cancel).Inspect(path,rows);}
            catch(OperationCanceledException){throw;}
            catch(Exception){return "unavailable";}
        }
    }
}
