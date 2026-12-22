using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;

namespace QuotaDesk
{
    // The connector never edits trust records, config.toml or any managed/project layer.
    internal sealed class InspectorSetup
    {
        private readonly string helper,resource;
        private readonly bool agy;
        internal readonly string FileName,Snippet;
        private readonly byte[] expected;
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
        private static extern uint GetShortPathName(string path,StringBuilder shortPath,int length);
        internal InspectorSetup(string directory,string home,bool antigravity=false)
        {
            FileName=Path.Combine(home,"hooks.json");
            agy=antigravity;
            resource=agy?"QuotaDesk.AntigravityHook.exe":InspectorHook.Helper;
            helper=Path.Combine(directory,resource);
            if(agy){
                // Windows Antigravity executes command hooks via cmd.exe.
                var action=new[]{new {type="command", command=@"if exist ""%LOCALAPPDATA%\QuotaDesk\Inspector\Antigravity\QuotaDesk.AntigravityHook.exe"" ""%LOCALAPPDATA%\QuotaDesk\Inspector\Antigravity\QuotaDesk.AntigravityHook.exe""",timeout=3}};
                Snippet=new JavaScriptSerializer().Serialize(new {QuotaDeskMonitor=new {PreInvocation=action,PostInvocation=action}});
                expected=Encoding.UTF8.GetBytes(Snippet);
                return;
            }
            string command=helper;
            if(!Regex.IsMatch(command,@"\A[\p{L}\p{N}._:/\\-]+\z")){
                // Use an unquoted executable name accepted by both PowerShell and cmd when possible.
                var buffer=new StringBuilder(32768);
                if(Environment.OSVersion.Platform==PlatformID.Win32NT && Directory.Exists(directory) &&
                    GetShortPathName(directory,buffer,buffer.Capacity)>0 &&
                    Regex.IsMatch(buffer.ToString(),@"\A[\p{L}\p{N}._:~\\-]+\z"))
                    command=Path.Combine(buffer.ToString(),InspectorHook.Helper);
                else command="& '"+helper.Replace("'","''")+"'";
            }
            string quoted=new JavaScriptSerializer().Serialize(command);
            string group="[{\"hooks\":[{\"type\":\"command\",\"command\":"+quoted+",\"async\":true,\"timeout\":5}]}]";
            Snippet="{\r\n  \"description\": \"QuotaDesk - local model metadata\",\r\n  \"hooks\": {\r\n"+
                "    \"PreModelRequest\": "+group+",\r\n    \"PostModelRequest\": "+group+"\r\n  }\r\n}\r\n";
            expected=Encoding.UTF8.GetBytes(Snippet);
        }
        private byte[] Binary()
        {
            using(var data=typeof(InspectorSetup).Assembly.GetManifestResourceStream(resource))
                return LocalFiles.Read(data);
        }
        private static bool Same(string path,byte[] expected)
        {
            InspectorHook.RequireSafe(path);
            return File.Exists(path) && new FileInfo(path).Length==expected.Length &&
                expected.SequenceEqual(LocalFiles.Read(path));
        }
        // 4.3.0 through 4.3.2 records already contain the model and step anchors. Keep that
        // signed-off receiver usable without silently replacing a user's hooks.
        private bool CompatibleHelper(){
            if(Same(helper,Binary()))return true;
            if(!agy || !File.Exists(helper) || new FileInfo(helper).Length>524288)return false;
            using(var sha=System.Security.Cryptography.SHA256.Create()){
                var id=BitConverter.ToString(sha.ComputeHash(LocalFiles.Read(helper))).Replace("-","").ToLowerInvariant();
                return id=="ae549fa83f810757f6fb4301365d9d329d4d6cbd63e67ee85400571353e9ad5b" ||
                    id=="a894aad5f4d582f147829da7853db23387ea536aae86b08304d6569544518fe0" ||
                    id=="62310bad71b4878f841f05cfdf29baf2dcdde2156bb68ed596fb2b96fda9a601";
            }
        }
        // Only the published 4.1.1 receiver may be upgraded in place, after consent.
        private bool PreviousHelper()
        {
            InspectorHook.RequireSafe(helper);
            if(!File.Exists(helper) || new FileInfo(helper).Length>524288)return false;
            using(var sha=System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(LocalFiles.Read(helper))).Replace("-","").ToLowerInvariant()
                    =="f905aefea956a1c25f0634f5afa8dba06c0109b2df241d58e5b0b9b2cf067039";
        }
        internal void Upgrade()
        {
            if(agy || !PreviousHelper())throw new InvalidOperationException();
            var bytes=Binary();
            LocalFiles.Write(helper,s=>s.Write(bytes,0,bytes.Length),true,null,tmp=>{
                if(agy || !PreviousHelper())throw new InvalidOperationException();
            });
        }
        internal string Status()
        {
            try{
                if(!InspectorHook.SafePath(helper) || !InspectorHook.SafePath(FileName) ||
                    !agy && !Directory.Exists(Path.GetDirectoryName(FileName)))return "blocked";
                if(File.Exists(helper) && !CompatibleHelper())return !agy && PreviousHelper()?"upgrade":"changed";
                if(!File.Exists(FileName))return "absent";
                if(!Same(FileName,expected))return File.Exists(helper)?"custom":"existing";
                return File.Exists(helper)?"installed":"absent";
            }catch(Exception){return "blocked";}
        }
        private static void Create(string path,byte[] bytes)
        {
            InspectorHook.RequireSafe(path);
            LocalFiles.Write(path,s=>s.Write(bytes,0,bytes.Length),false);
        }
        internal void Install(bool helperOnly)
        {
            var state=Status();
            if(helperOnly?state!="existing":state!="absent")throw new InvalidOperationException();
            if(!File.Exists(helper))Create(helper,Binary());
            if(!helperOnly && !File.Exists(FileName))Create(FileName,expected);
        }
        internal void Remove()
        {
            if(!Same(FileName,expected))throw new InvalidOperationException();
            File.Delete(FileName);
            if(CompatibleHelper())File.Delete(helper);
        }
    }
}
