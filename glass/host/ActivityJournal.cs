using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Xml;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace QuotaDesk
{
    // Shared by the two small Antigravity receivers. Unknown fields (including
    // user messages and tool arguments) are never copied into an event.
    [DataContract]
    internal sealed class ActivityAccess
    {
        [DataMember] public bool local=false,hooks=false,paused=false,statusLine=false;
        [DataMember] public bool behavior=true;
        [DataMember] public int days=7;
#if LIQUID
        [DataMember] public MonitorPrefs prefs;
        [DataMember] public bool summaries=false;
#endif
        internal bool Active {get{return !paused && (hooks || local);}}
        internal bool Accept(string origin)
        {
            if(!Active)return false;
            switch(origin){
                case "ag-hook": return hooks;
                case "ag-status": return statusLine;
                case "ag-cli":case "api": return local;
                default:return false;
            }
        }
        internal static ActivityAccess Read(string dir)
        {
            string path=Path.Combine(dir,"access.json");
            InspectorHook.RequireSafe(path);
            var a=LocalFiles.Load<ActivityAccess>(path)??new ActivityAccess();
            if(!new[]{1,3,7,14,30}.Contains(a.days))throw new InvalidDataException();
            return a;
        }
    }
    [DataContract]
    internal sealed class ActivityDatum
    {
        [DataMember] public string origin=null,thread=null,root=null,key=null,model=null,reported=null,effort=null,state=null,project=null,work=null;
        [DataMember] public long at;
        [DataMember] public long? step=null,invocation=null,initial=null,input=null,output=null,cached=null,reason=null,elapsed=null,first=null;
        [DataMember] public bool conflict=false,hasThinking=false;
        // Optional metadata only. No file names, titles, arguments or free-form text.
        [DataMember(EmitDefaultValue=false)] internal bool planner=false;
        [DataMember(EmitDefaultValue=false)] internal long? thinkingChars=null,epoch=null;
        [DataMember(Name="toolCallCount",EmitDefaultValue=false)] internal long? toolCount=null;
        [DataMember(EmitDefaultValue=false)] internal double? cacheHitRatio=null;
        [DataMember(EmitDefaultValue=false)] internal string effortSource=null,link=null,hookEffort=null;
        internal bool protectedStart=false;
#if LIQUID
        // The in-memory index is shared by steps from a single transcript.
        internal AntigravityReader.StepContext context;
#endif
        internal ActivityDatum Copy(){return (ActivityDatum)MemberwiseClone();}
        internal static long? Duration(ActivityDatum pre,ActivityDatum post){
            if(pre==null || post==null || pre.thread!=post.thread || pre.invocation!=post.invocation ||
                pre.at>post.at || post.at-pre.at>=21600000L)return null;
            return post.at-pre.at;
        }
        internal static string Tier(string name){
            if(String.IsNullOrEmpty(name))return null;
            int dash=name.LastIndexOf('-');
            if(dash<1)return null;
            return Power(name.Substring(dash+1).ToLowerInvariant());
        }
        internal bool Child {get{return root!=null && root!=thread;}}
        internal static string Power(string value){
            if(value==null)return null;
            value=value.Trim().ToLowerInvariant();
            return new[]{"none","minimal","low","medium","high","xhigh","max","ultra"}.Contains(value)?value:null;
        }
        internal bool Valid(long now){
            return at>0 && at<=now+60000 && InspectorHook.Digest(thread) && InspectorHook.Digest(key) &&
                (root==null || InspectorHook.Digest(root)) && (project==null || InspectorHook.Digest(project)) &&
                (model==null || InspectorHook.ValidModel(model)) && (reported==null || InspectorHook.ValidModel(reported)) &&
                (effort==null || Power(effort)!=null) && new[]{"pre","post","done","failed","incomplete","cancelled","selection"}.Contains(state) &&
                (work==null || InspectorHook.Digest(work)) &&
                new[]{step,invocation,initial,input,output,cached,reason,elapsed,first}.All(x=>!x.HasValue || x>=0 && x<9007199254740991L);
        }
    }
    internal static class ActivityJournal
    {
        internal const string Cache="activity.json";
        internal static long Now {get{return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();}}
        internal static string Folder {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"QuotaDesk","Inspector","Antigravity");}}
        internal static FileStream Lock(string dir){
            foreach(var n in new[]{Cache,"access.json","sync.lock"})InspectorHook.RequireSafe(Path.Combine(dir,n));
            return LocalFiles.Lock(dir);
        }
        internal static ActivityDatum[] Read(string dir,ActivityAccess a,long now){
            string file=Path.Combine(dir,Cache);
            InspectorHook.RequireSafe(file);
            var all=LocalFiles.Load<ActivityDatum[]>(file)??new ActivityDatum[0];
            return all.Where(x=>x!=null && x.at>=now-a.days*86400000L && x.Valid(now))
                .OrderByDescending(x=>x.at).Take(512).ToArray();
        }
        internal static void Append(string dir,ActivityDatum item,System.Threading.CancellationToken cancel=default(System.Threading.CancellationToken)){
            if(item==null || !Directory.Exists(dir) || !ActivityAccess.Read(dir).Accept(item.origin))return;
            using(Lock(dir)){
                cancel.ThrowIfCancellationRequested();
                var a=ActivityAccess.Read(dir);
                long now=Now;
                if(!a.Accept(item.origin) || !item.Valid(now))return;
                var old=Read(dir,a,now);
                if(item.origin=="ag-status"){
                    var last=old.FirstOrDefault(x=>x.origin=="ag-status" && x.thread==item.thread);
                    if(last!=null && last.model==item.model && last.effort==item.effort && item.at-last.at<60000)return;
                }
                if(a.behavior && item.origin=="ag-hook" && item.state=="post" && item.initial.HasValue){
                    var same=old.Where(x=>x.origin==item.origin && x.thread==item.thread && x.initial==item.initial &&
                        x.invocation==item.invocation).ToArray();
                    if(same.Length==1 && same[0].state=="pre" && (item.root==null || same[0].root==null || item.root==same[0].root))
                        item.elapsed=ActivityDatum.Duration(same[0],item);
                }
                if(!a.behavior){item.first=item.reason=item.elapsed=item.cached=null;item.hasThinking=false;}
                var next=new[]{item}.Concat(old.Where(x=>x.key!=item.key || x.state!=item.state)).Take(512).ToArray();
                LocalFiles.Save(Path.Combine(dir,Cache),next);
            }
        }
        // Forward-only projection. Skip unselected subtrees and reject duplicate keys.
        internal static Dictionary<string,string> Fields(byte[] bytes,params string[] names){
            using(var input=new MemoryStream(bytes,false))return Fields(input,names);
        }
        internal static Dictionary<string,string> Fields(Stream input,params string[] names){
            var values=new Dictionary<string,string>(StringComparer.Ordinal);
            var q=new XmlDictionaryReaderQuotas{MaxDepth=96,MaxStringContentLength=1048576};
            using(var r=JsonReaderWriterFactory.CreateJsonReader(input,Encoding.UTF8,q,null)){
                if(r.MoveToContent()!=XmlNodeType.Element || r.GetAttribute("type")!="object")throw new InvalidDataException();
                r.Read();
                while(r.MoveToContent()==XmlNodeType.Element){
                    var name=r.LocalName;
                    var type=r.GetAttribute("type");
                    if(!names.Contains(name)){r.Skip();continue;}
                    if(values.ContainsKey(name))throw new InvalidDataException();
                    if(name=="tool_calls" && type=="array"){
                        int tools=0;
                        r.Read();
                        while(r.MoveToContent()==XmlNodeType.Element){tools++;r.Skip();}
                        r.ReadEndElement();
                        values[name]=tools.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    }else if(name=="thinking" && type=="string"){
                        // Count UTF-16 units from the JSON reader. Do not concatenate or retain the text.
                        int length=0;
                        r.Read();
                        while(!r.EOF && r.Depth>1){
                            if(r.NodeType==XmlNodeType.Text || r.NodeType==XmlNodeType.Whitespace)length+=r.Value.Length;
                            r.Read();
                        }
                        r.ReadEndElement();
                        values["#chars"]=length.ToString(System.Globalization.CultureInfo.InvariantCulture);
                        values[name]=length>0?"1":null;
                    }else if(name=="thinking" || name=="error"){
                        bool any=type!="null";
                        r.Read();
                        if(r.NodeType==XmlNodeType.EndElement)any=false;
                        if(type=="boolean" && r.Value=="false")any=false;
                        while(!r.EOF && r.Depth>1)r.Skip();
                        if(r.NodeType==XmlNodeType.EndElement && r.Depth==1)r.Read();
                        values[name]=any?"1":null;
                    }else if(type=="string" || type=="number"){
                        var val=r.ReadElementContentAsString();
                        values[name]=val.Length<=512?val:null;
                    }else{values[name]=null;r.Skip();}
                }
                if(r.NodeType!=XmlNodeType.EndElement || r.Depth!=0 || r.Read())throw new InvalidDataException();
            }
            return values;
        }
        internal static string Get(Dictionary<string,string> fields,string key){
            string value;return fields.TryGetValue(key,out value)?value:null;
        }
        internal static long? Number(string value){
            long n;
            return long.TryParse(value,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out n) && n<=10000000000000L?(long?)n:null;
        }
        internal static ActivityDatum Hook(byte[] bytes,long time){
            var fields=Fields(bytes,"hookEventName","conversationId","rootConversationId","modelName","invocationNum","initialNumSteps","modelEffort","reasoningEffort","effort");
            string type=Get(fields,"hookEventName"),thread=InspectorHook.Hash(Get(fields,"conversationId")),name=Get(fields,"modelName");
            long? num=Number(Get(fields,"invocationNum")),initial=Number(Get(fields,"initialNumSteps"));
            if((type!="PreInvocation" && type!="PostInvocation") || thread==null || !InspectorHook.ValidModel(name) || !num.HasValue)return null;
            return new ActivityDatum{at=time,thread=thread,root=InspectorHook.Hash(Get(fields,"rootConversationId")),
                key=InspectorHook.Hash(thread+"/"+num+"/"+initial+"/"+time+"/"+type),origin="ag-hook",model=name,
                effort=ActivityDatum.Power(Get(fields,"modelEffort")??Get(fields,"reasoningEffort")??Get(fields,"effort")),
                state=type=="PreInvocation"?"pre":"post",invocation=num,initial=initial};
        }
        internal static ActivityDatum Selection(byte[] bytes,long time){
            var doc=LocalFiles.Object(bytes);
            var model=InspectorHook.Field(doc,"model");
            var name=InspectorHook.Str(model,"id");
            string thread=InspectorHook.Id(doc,"conversation_id");
            if(thread==null || !InspectorHook.ValidModel(name))return null;
            return new ActivityDatum{at=time,origin="ag-status",thread=thread,key=InspectorHook.Hash(thread+"/selection/"+time),
                model=name,effort=ActivityDatum.Power(InspectorHook.Str(model,"effort")),state="selection"};
        }
    }
}
