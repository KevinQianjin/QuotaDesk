using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace QuotaDesk
{
    [Flags]
    internal enum CodexUse { Mention=1, Read=2, Attached=4, Changed=8, Manual=16 }

    internal sealed class CodexFile
    {
        internal string Path, Problem;
        internal CodexUse Use;
        internal string Reason
        {
            get
            {
                var parts=new List<string>();
                if((Use&CodexUse.Manual)!=0)parts.Add("已選工作檔");
                if((Use&CodexUse.Changed)!=0)parts.Add("已修改");
                if((Use&CodexUse.Read)!=0)parts.Add("已讀取或搜尋");
                if((Use&CodexUse.Attached)!=0)parts.Add("使用者已引用");
                if((Use&CodexUse.Mention)!=0)parts.Add("訊息提及");
                return string.Join("、",parts);
            }
        }
    }

    // Resolve only explicit evidence from this thread. Never enumerate the workspace or execute a recorded command.
    internal sealed class CodexFileSuggestions
    {
        private readonly string root;
        private readonly Dictionary<string,CodexFile> found=new Dictionary<string,CodexFile>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> checkedPaths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        internal int Turns;
        internal bool Limited;
        private static readonly Regex references=new Regex(
            @"\[[^\]\r\n]{0,350}\]\(\s*(?:<(?<link>[^>\r\n]{1,1000})>|(?<link>[^)\r\n]{1,1000}))\s*\)|\x60(?<code>[^\x60\r\n]{1,1000})\x60|(?<![\w:/\\.-])(?<bare>(?:[\p{L}\p{N}_.-]+[/\\])*[\p{L}\p{N}_-][\p{L}\p{N}_.-]*\.[a-zA-Z0-9]{1,10})(?![\w/\\.-])",
            RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(200));
        private static readonly Regex lineNumber=new Regex(@"(?::\d+(?::\d+)?|#L\d+(?:-L?\d+)?)$",RegexOptions.IgnoreCase);
        internal CodexFileSuggestions(string directory) { root=RelayFiles.Root(directory); }
        internal List<CodexFile> Files { get { return found.Values.OrderByDescending(f=>(int)f.Use).ThenBy(f=>f.Path,StringComparer.OrdinalIgnoreCase).ToList(); } }
        private string Resolve(string value,string cwd)
        {
            value=lineNumber.Replace((value??"").Trim(),"");
            if(value.Length==0 || value.Length>1000 || value.Contains("://") || value.StartsWith(@"\\") || value.StartsWith("//") ||
                value.IndexOfAny(new[]{'\0','\r','\n','*','?','%','$','~'})>=0)return null;
            char sep=Path.DirectorySeparatorChar;
            value=value.Replace('\\',sep).Replace('/',sep);
            if(Path.DirectorySeparatorChar=='\\' && (value.StartsWith("\\",StringComparison.Ordinal) || Regex.IsMatch(value,@"^[a-zA-Z]:(?!\\)")))return null;
            string basis=root;
            if(!Path.IsPathRooted(value) && !string.IsNullOrWhiteSpace(cwd))
            {
                string work=Path.IsPathRooted(cwd)?cwd:Path.Combine(root,cwd);
                if(!Within(work))return null;
                basis=RelayFiles.Root(work);
            }
            // Traversals through reparse points can differ from lexical normalization.
            if(value.Split(sep).Contains(".."))return null;
            string full=Path.GetFullPath(Path.IsPathRooted(value)?value:Path.Combine(basis,value));
            if(!Within(full) || full.Length<=root.Length+1)return null;
            return RelayFiles.Relative(full.Substring(root.Length+1));
        }
        private bool Within(string full)
        {
            if(full.StartsWith(@"\\") || full.StartsWith("//"))return false;
            full=Path.GetFullPath(full);
            var comparison=Path.DirectorySeparatorChar=='\\'?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal;
            return full.Equals(root,comparison) || full.StartsWith(root+Path.DirectorySeparatorChar,comparison);
        }
        internal void Add(string raw,string cwd,CodexUse use)
        {
            if(string.IsNullOrWhiteSpace(raw))return;
            try
            {
                string rel=Resolve(raw,cwd);
                if(rel==null)return;
                CodexFile known;
                if(found.TryGetValue(rel,out known)){known.Use|=use;return;}
                if(checkedPaths.Count>=4000 || found.Count>=1000){Limited=true;return;}
                if(!checkedPaths.Add(rel) && use==CodexUse.Mention)return;
                string path=RelayFiles.At(root,rel);
                var file=new CodexFile {Path=rel,Use=use};
                if(!File.Exists(path))
                {
                    if(use==CodexUse.Manual && !Directory.Exists(path)) { found.Add(rel,file);return; }
                    if(use!=CodexUse.Mention && !Directory.Exists(path))file.Problem="檔案已移動或刪除";
                    else return;
                }
                else try
                {
                    var content=RelayFiles.Content(path);
                    if(RelayFiles.HasCredential(content))file.Problem="含有疑似憑證，已排除";
                }
                catch(IOException ex){file.Problem=ex.Message;}
                catch(UnauthorizedAccessException){file.Problem="無法讀取這個檔案";}
                found.Add(rel,file);
            }
            catch(IOException){} catch(UnauthorizedAccessException){} catch(ArgumentException){}
            catch(NotSupportedException){} catch(System.Security.SecurityException){} catch(System.Xml.XmlException){} catch(InvalidDataException){}
        }
        private void Mentions(string text)
        {
            try
            {
                foreach(Match match in references.Matches(RelayJson.Short(text,48000)))
                {
                    var link=match.Groups["link"];
                    string name=link.Success?Uri.UnescapeDataString(link.Value.Trim()):
                        match.Groups["code"].Success?match.Groups["code"].Value:match.Groups["bare"].Value;
                    Add(name,null,CodexUse.Mention);
                }
            }
            catch(RegexMatchTimeoutException){Limited=true;}
        }
        internal void Include(object turn,CancellationToken cancel)
        {
            Turns++;
            foreach(var item in RelayJson.List(turn,"items"))
            {
                cancel.ThrowIfCancellationRequested();
                string type=RelayJson.Str(item,"type"),status=RelayJson.Str(item,"status");
                if(type=="fileChange" && status=="completed")
                {
                    foreach(var change in RelayJson.List(item,"changes"))
                    {
                        object kind=RelayJson.Get(change,"kind");
                        string action=RelayJson.Str(kind,"type"),to=RelayJson.Str(kind,"move_path");
                        if(action=="add" || action=="update") Add(to.Length>0?to:RelayJson.Str(change,"path"),null,CodexUse.Changed);
                    }
                }
                else if(type=="commandExecution" && status=="completed" && RelayJson.Count(item,"exitCode",0)==0)
                {
                    foreach(var act in RelayJson.List(item,"commandActions"))
                    {
                        string action=RelayJson.Str(act,"type");
                        if(action=="read" || action=="search") Add(RelayJson.Str(act,"path"),RelayJson.Str(item,"cwd"),CodexUse.Read);
                    }
                }
                else if(type=="userMessage")
                {
                    foreach(var part in RelayJson.List(item,"content"))
                    {
                        string shape=RelayJson.Str(part,"type");
                        if(shape=="text")Mentions(RelayJson.Str(part,"text"));
                        else if(shape=="mention")Add(RelayJson.Str(part,"path"),null,CodexUse.Attached);
                    }
                }
                else if(type=="agentMessage")Mentions(RelayJson.Str(item,"text"));
            }
        }
    }
}
