using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace QuotaDesk
{
    // Release metadata and the executable path never come from WebView messages.
    internal sealed class UpdatePackage
    {
        internal const string Releases="https://github.com/KevinQianjin/QuotaDesk/releases";
        private const string Api="https://api.github.com/repos/KevinQianjin/QuotaDesk/releases?per_page=50";
        private const int Maximum=128*1024*1024;
        internal readonly string Version,Url,Digest;
        internal readonly long Bytes;
        private UpdatePackage(string version,string url,string hash,long bytes)
        { Version=version;Url=url;Digest=hash;Bytes=bytes; }

        internal sealed class Release
        {
            public bool draft {get;set;}
            public bool prerelease {get;set;}
            public string tag_name {get;set;}
            public Asset[] assets {get;set;}
        }
        internal sealed class Asset
        {
            public string name {get;set;}
            public string state {get;set;}
            public string browser_download_url {get;set;}
            public string digest {get;set;}
            public long size {get;set;}
        }

        private static System.Version Rank(string version)
        {
            var m=Regex.Match(version??"",@"\A([0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5})(?:-beta\.([1-9][0-9]{0,4}))?\z");
            return m.Success?new System.Version(m.Groups[1].Value+"."+(m.Groups[2].Success?m.Groups[2].Value:"100000")):null;
        }

        internal static UpdatePackage Select(string text,string installed,bool previews)
        {
            var current=Rank(installed);
            var items=new JavaScriptSerializer{MaxJsonLength=4194304}.Deserialize<Release[]>(text);
            if(current==null || items==null)throw new InvalidDataException();
            UpdatePackage candidate=null;
            foreach(var item in items){
                if(item==null || item.draft || string.IsNullOrEmpty(item.tag_name) || item.tag_name[0]!='v')continue;
                string version=item.tag_name.Substring(1);
                var rank=Rank(version);
                if(rank==null || rank<=current || (!previews && (item.prerelease || version.Contains("-"))))continue;
                string name="QuotaDesk-"+version+"-Setup.exe";
                string address=Releases+"/download/"+item.tag_name+"/"+name;
                var files=(item.assets??new Asset[0]).Where(x=>x!=null && x.name==name).ToArray();
                if(files.Length!=1 || files[0].state!="uploaded" || files[0].browser_download_url!=address ||
                    files[0].size<=0 || files[0].size>Maximum || !Regex.IsMatch(files[0].digest??"",@"\Asha256:[0-9a-f]{64}\z"))
                    throw new InvalidDataException("Missing or invalid setup asset.");
                candidate=new UpdatePackage(version,address,files[0].digest.Substring(7),files[0].size);
                current=rank;
            }
            return candidate;
        }

        private static HttpClient Client()
        {
            var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false});
            client.DefaultRequestHeaders.UserAgent.ParseAdd("QuotaDesk/"+Program.DisplayVersion);
            return client;
        }

        internal static async Task<UpdatePackage> Check(bool previews,CancellationToken cancel)
        {
            using(var client=Client())
            using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel)){
                timeout.CancelAfter(TimeSpan.FromSeconds(25));
                client.MaxResponseContentBufferSize=4194304;
                using(var res=await client.GetAsync(Api,timeout.Token).ConfigureAwait(false)){
                    res.EnsureSuccessStatusCode();
                    return Select(await res.Content.ReadAsStringAsync().ConfigureAwait(false),Program.DisplayVersion,previews);
                }
            }
        }

        internal static bool ApprovedRedirect(Uri address)
        {
            return address!=null && address.IsAbsoluteUri && address.Scheme=="https" && address.IsDefaultPort &&
                string.IsNullOrEmpty(address.UserInfo) &&
                (address.Host=="release-assets.githubusercontent.com" || address.Host=="objects.githubusercontent.com");
        }

        internal bool Matches(Stream file)
        {
            if(file.Length!=Bytes)return false;
            file.Position=0;
            using(var hash=SHA256.Create())
                return string.Equals(BitConverter.ToString(hash.ComputeHash(file)).Replace("-",""),Digest,StringComparison.OrdinalIgnoreCase);
        }

        internal async Task<string> Download(string dir,CancellationToken cancel)
        {
            InspectorHook.RequireSafe(dir);
            Directory.CreateDirectory(dir);
            string path=Path.Combine(dir,Guid.NewGuid().ToString("N")+".exe");
            bool created=false;
            try{
                using(var client=Client())
                using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel)){
                    timeout.CancelAfter(TimeSpan.FromMinutes(5));
                    var address=new Uri(Url);
                    for(int hop=0;hop<3;hop++){
                        using(var res=await client.GetAsync(address,HttpCompletionOption.ResponseHeadersRead,timeout.Token).ConfigureAwait(false)){
                            if((int)res.StatusCode==302 || (int)res.StatusCode==307){
                                address=res.Headers.Location;
                                if(!ApprovedRedirect(address))throw new InvalidDataException();
                                continue;
                            }
                            res.EnsureSuccessStatusCode();
                            using(var input=await res.Content.ReadAsStreamAsync().ConfigureAwait(false))
                            using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,65536,true)){
                                created=true;
                                byte[] block=new byte[65536];
                                int n;
                                while((n=await input.ReadAsync(block,0,block.Length,timeout.Token).ConfigureAwait(false))!=0){
                                    if(output.Length+n>Bytes)throw new InvalidDataException();
                                    await output.WriteAsync(block,0,n,timeout.Token).ConfigureAwait(false);
                                }
                                if(!Matches(output))throw new InvalidDataException();
                            }
                            return path;
                        }
                    }
                }
                throw new InvalidDataException();
            }catch{
                if(created)Discard(path);
                throw;
            }
        }
        internal static void Discard(string path)
        {
            try{if(path!=null && InspectorHook.SafePath(path))File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }

    // An unsigned build can only offer a manual, explicitly confirmed transition.
    // Once signed, require an Authenticode decision and the same signer certificate.
    internal static class UpdateTrust
    {
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        private struct FileInfo { public uint size;public string path;public IntPtr file,known; }
        [StructLayout(LayoutKind.Sequential)]
        private struct TrustData
        {
            public uint size;
            public IntPtr policy,sip;
            public uint ui,revocation,choice;
            public IntPtr info;
            public uint action;
            public IntPtr state,url;
            public uint flags,context;
        }
        [DllImport("wintrust.dll",ExactSpelling=true,CharSet=CharSet.Unicode)]
        private static extern int WinVerifyTrust(IntPtr hwnd,ref Guid action,ref TrustData data);
        private static bool Valid(string path)
        {
            var info=new FileInfo{size=(uint)Marshal.SizeOf(typeof(FileInfo)),path=path};
            var action=new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
            var data=new TrustData{size=(uint)Marshal.SizeOf(typeof(TrustData)),ui=2,choice=1,revocation=1,
                info=Marshal.AllocHGlobal((int)info.size)};
            try{
                Marshal.StructureToPtr(info,data.info,false);
                try{return WinVerifyTrust(new IntPtr(-1),ref action,ref data)==0;}
                finally{Marshal.DestroyStructure(data.info,typeof(FileInfo));}
            }finally{Marshal.FreeHGlobal(data.info);}
        }
        private static string Certificate(string path)
        {
            try{using(var cert=X509Certificate.CreateFromSignedFile(path))return cert.GetRawCertDataString();}
            catch(CryptographicException){return null;}
        }
        internal static bool Check(string installed,string update)
        {
            string expected=Certificate(installed),actual=Certificate(update);
            if(actual==null && expected==null)return false;
            if(actual==null || !Valid(update) || (expected!=null && (actual!=expected || !Valid(installed))))
                throw new InvalidDataException("Publisher verification failed.");
            return true;
        }
    }
}
