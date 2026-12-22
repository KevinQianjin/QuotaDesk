using System;
using System.IO;
using System.Xml;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace QuotaDesk
{
    // This file is also compiled into the isolated, non-interactive console hook.
    [DataContract]
    internal sealed class InspectorOptions
    {
        [DataMember] public string Folder {get;set;}
        [DataMember] public bool Hooks {get;set;}
        [DataMember] public bool Official {get;set;}
        [DataMember] public bool Behavior {get;set;}
        [DataMember] public bool Paused {get;set;}
        [DataMember] public int Days {get;set;}
        internal int RetainDays {get{return Days==1 || Days==3 || Days==14 || Days==30?Days:7;}}
        internal InspectorOptions Copy(){return (InspectorOptions)MemberwiseClone();}
#if LIQUID
        // UI-only preferences never flow to the hook executable.
        [DataMember] public bool Summaries {get;set;}
        [DataMember] public MonitorPrefs Monitor {get;set;}
#endif
        internal bool Active { get { return !Paused && (Official || Behavior); } }
        internal static InspectorOptions Read(string dir)
        {
            return LocalFiles.Load<InspectorOptions>(Path.Combine(dir,"settings.json")) ?? new InspectorOptions();
        }
    }

    [DataContract]
    internal sealed class HookSample
    {
        [DataMember] public string Thread {get;set;}
        [DataMember] public string Turn {get;set;}
        [DataMember] public string Request {get;set;}
        [DataMember] public string Response {get;set;}
        [DataMember] public string Model {get;set;}
        [DataMember] public int Attempt;
        [DataMember] public long Time;
        [DataMember] public long? Input;
        [DataMember] public long? Output;
        [DataMember] public long? Reason;
        [DataMember] public bool Before {get;set;}
    }

    internal static class InspectorHook
    {
        internal const string Cache="samples.json";
        internal const string Helper="QuotaDesk.CodexHook.exe";
        internal static bool SafePath(string path)
        {
            if(string.IsNullOrEmpty(path) || !Path.IsPathRooted(path) || path.StartsWith(@"\\",StringComparison.Ordinal) ||
                path.IndexOfAny(new[]{'\r','\n','\0'})>=0)return false;
            try{
                path=Path.GetFullPath(path);
                if(Environment.OSVersion.Platform==PlatformID.Win32NT &&
                   (path.Substring(2).Contains(":") || new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Network))return false;
                while(!string.IsNullOrEmpty(path)){
                    try{ if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return false; }
                    catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
                    path=Path.GetDirectoryName(path);
                }
                return true;
            }catch(Exception){return false;}
        }
        internal static void RequireSafe(string path)
        {
            if(!SafePath(path))throw new InvalidDataException();
        }
        internal static FileStream Lock(string dir)
        {
            foreach(string name in new[]{"sync.lock","settings.json",Cache})RequireSafe(Path.Combine(dir,name));
            return LocalFiles.Lock(dir);
        }
        // Allow only unique immediate members. Never search inside text, prompts or tool output.
        internal static XmlElement Field(XmlElement root,string key,string kind="object")
        {
            if(root==null)return null;
            XmlElement found=null;
            foreach(XmlNode node in root.ChildNodes){
                if(node.Name!=key)continue;
                if(found!=null || !(node is XmlElement))return null;
                found=(XmlElement)node;
            }
            return found!=null && found.GetAttribute("type")==kind ? found:null;
        }
        internal static string Str(XmlElement parent,string key)
        {
            var value=Field(parent,key,"string");
            return value==null?null:value.InnerText;
        }
        internal static long? Count(XmlElement parent,string key)
        {
            var element=Field(parent,key,"number");
            long value;
            return element!=null && long.TryParse(element.InnerText,NumberStyles.None,CultureInfo.InvariantCulture,out value)
                && value<=9007199254740991L ? (long?)value : null;
        }
        internal static bool ValidModel(string value)
        {
            return value!=null && Regex.IsMatch(value,@"\A[A-Za-z0-9][A-Za-z0-9_.:/-]{0,95}\z") &&
                !value.StartsWith("sk-",StringComparison.OrdinalIgnoreCase);
        }
        internal static string Model(XmlElement parent)
        {
            string name=Str(parent,"model");
            return ValidModel(name)?name:null;
        }
        internal static string Hash(string value)
        {
            if(string.IsNullOrWhiteSpace(value) || value.Length>512)return null;
            using(var hash=SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(value)),0,16).Replace("-","").ToLowerInvariant();
        }
        internal static string Id(XmlElement parent,string key){return Hash(Str(parent,key));}
        internal static bool Digest(string value){return value!=null && Regex.IsMatch(value,@"\A[0-9a-f]{32}\z");}
        internal static HookSample Parse(byte[] bytes,long now,bool behavior)
        {
            if(bytes.Length>65536)return null;
            var e=LocalFiles.Object(bytes);
            string kind=Str(e,"kind"),name=Str(e,"hook_event_name");
            bool before=name=="PreModelRequest";
            if(!before && (name!="PostModelRequest" || Str(e,"status")!="completed"))return null;
            if(kind!=null && kind!="sampling")return null;
            if(Str(e,"agent_id")!=null || Str(e,"agent_type")!=null)return null;
            string thread=Id(e,"thread_id"),turn=Id(e,"turn_id"),session=Id(e,"session_id");
            if(session!=null && thread!=null && session!=thread)return null;
            var usage=Field(e,"token_usage");
            long attempt=Count(e,"attempt_number")??0;
            if(attempt>100000 || turn==null || (thread==null && session==null) || Model(e)==null)return null;
            var request=Id(e,"request_id");
            if(before && (attempt==0 || request==null || thread==null))return null;
            return new HookSample{
                Time=now,Thread=thread??session,Turn=turn,Request=request,Attempt=(int)attempt,
                // Older builds without thread_id cannot establish a cross-source key.
                Response=before || thread==null?null:Id(e,"response_id"),Model=Model(e),Before=before,
                Input=Count(usage,"input_tokens"),Output=Count(usage,"output_tokens"),
                Reason=behavior?Count(usage,"reasoning_output_tokens"):null
            };
        }
        internal static HookSample[] Read(string dir,long now,int days=7)
        {
            string path=Path.Combine(dir,Cache);
            RequireSafe(path);
            var all=LocalFiles.Load<HookSample[]>(path)??new HookSample[0];
            return all.Where(x=>x!=null && x.Time>=now-days*86400000L && x.Time<=now+60000 &&
                Digest(x.Thread) && Digest(x.Turn) && (x.Request==null || Digest(x.Request)) &&
                (x.Response==null || Digest(x.Response)) && ValidModel(x.Model) &&
                x.Attempt>=0 && x.Attempt<=100000 && new[]{x.Input,x.Output,x.Reason}.All(n=>n==null || (n>=0 && n<=9007199254740991L)))
                .OrderByDescending(x=>x.Time).Take(512).ToArray();
        }
        internal static void Receive(Stream input,string dir,long now)
        {
            if(!Directory.Exists(dir))return;
            byte[] bytes=new byte[65537];int size=0,n;
            while(size<bytes.Length && (n=input.Read(bytes,size,bytes.Length-size))>0)size+=n;
            if(size==0 || size==bytes.Length)return;
            Array.Resize(ref bytes,size);
            using(Lock(dir)){
                var options=InspectorOptions.Read(dir);
                if(!options.Hooks || !options.Active)return;
                var sample=Parse(bytes,now,options.Behavior);
                if(sample==null){
                    // End a pending animation even on a cancelled or failed attempt.
                    var row=LocalFiles.Object(bytes);
                    if(Str(row,"hook_event_name")!="PostModelRequest" ||
                        !new[]{"cancelled","failed"}.Contains(Str(row,"status")))return;
                    var prior=Read(dir,now,options.RetainDays);
                    var remaining=prior.Where(s=>!s.Before || s.Thread!=Id(row,"thread_id") ||
                        s.Turn!=Id(row,"turn_id") || s.Request!=Id(row,"request_id") ||
                        s.Attempt!=Count(row,"attempt_number")).ToArray();
                    if(remaining.Length!=prior.Length)LocalFiles.Save(Path.Combine(dir,Cache),remaining);
                    return;
                }
                var items=new[]{sample}.Concat(Read(dir,now,options.RetainDays)).Take(512).ToArray();
                LocalFiles.Save(Path.Combine(dir,Cache),items);
            }
        }
    }
}
