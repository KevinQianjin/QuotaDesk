#if LIQUID
using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private sealed class KeyTransport:HttpMessageHandler
        {
            internal int Calls;
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken cancel)
            {
                Calls++;
                bool balance=req.RequestUri.AbsoluteUri=="https://api.deepseek.com/user/balance";
                Check(req.Method==HttpMethod.Get && (balance || req.RequestUri.AbsoluteUri=="https://api.deepseek.com/models") &&
                    req.Headers.Authorization.Scheme=="Bearer" && req.Content==null,"only official read endpoints per credential");
                string token=req.Headers.Authorization.Parameter;
                if(token=="bad-secret" || (!balance && token=="key-two"))return Task.FromResult(TestTransport.Response(401,"no"));
                if(token=="limited")return Task.FromResult(TestTransport.Response(429,"wait"));
                if(token=="malformed")return Task.FromResult(TestTransport.Response(200,"{}"));
                return Task.FromResult(TestTransport.Response(200,balance?Good:
                    "{\"object\":\"list\",\"data\":[{\"id\":\"deepseek-v4-pro\",\"extra\":\"omit\"},{\"id\":\"deepseek-v4-flash\"}]}"));
            }
        }
        private static async Task TestLookupKeys()
        {
            var stores=Enumerable.Range(0,DeepSeekKeys.Limit+1).Select(i=>new MemoryVault()).ToArray();
            stores[0].Secret=new Connection("main-id","key-one");
            var handler=new KeyTransport();
            var ct=CancellationToken.None;
            var json=new JavaScriptSerializer();
            using(var api=new BalanceApi(handler)){
                var menu=new DeepSeekKeys(i=>stores[i],api);
                menu.Load();
                Check(handler.Calls==0,"opening the keys page never calls DeepSeek");
                await menu.Run(-1,new Connection("Studio","key-two"),ct);
                Check(stores[1].Secret.Key=="key-two" && stores[0].Secret.Key=="key-one" && handler.Calls==2,"partial result and independent Windows credentials");
                int calls=handler.Calls;
                await menu.Run(-1,new Connection("Other","key-two"),ct);
                Check(menu.Error=="duplicate" && handler.Calls==calls && stores[2].Secret==null,"no duplicate credentials");
                await menu.Run(-1,new Connection("Invalid","bad-secret"),ct);
                Check(menu.Error=="auth" && stores[2].Secret==null,"failed credentials never persist");
                await menu.Run(-1,null,ct);
                string view=json.Serialize(menu.Snapshot());
                Check(view.Contains("Studio") && view.Contains("CNY 11.50") && view.Contains("deepseek-v4-pro") &&
                    view.Contains("\"modelsState\":\"auth\"") && !view.Contains("key-one") && !view.Contains("key-two") &&
                    !view.Contains("main-id") && !view.Contains("bad-secret"),"separate models and balances without keys or internal IDs");
                calls=handler.Calls;
                await menu.Run(1,null,ct);
                Check(handler.Calls==calls+2,"only selected endpoints queried");
                await menu.Run(-1,new Connection("No data","malformed"),ct);
                Check(menu.Error=="format" && stores[2].Secret==null,"malformed responses are not availability");
                calls=handler.Calls;
                stores[2].Secret=new Connection("Limits","limited");
                await menu.Run(2,null,ct);await menu.Run(2,null,ct);
                Check(handler.Calls==calls+1 && json.Serialize(menu.Snapshot()).Contains("\"modelsState\":\"skipped\""),"rate limits suppress both the catalog and immediate retries");
                menu.Remove(0);menu.Remove(1);
                Check(stores[0].Secret!=null && stores[1].Secret==null && !json.Serialize(menu.Snapshot()).Contains("Studio"),"can remove only a lookup slot");
            }
        }

        // Only test fixtures create databases. The production reader is read-only.
        private static class SummaryFixture
        {
            // SQLite keeps a writer open during these checks. File.ReadAllBytes
            // denies write sharing on Windows, even for a read-only snapshot.
            internal static byte[] ReadShared(string path)
            {
                using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                using(var buffer=new MemoryStream()){
                    input.CopyTo(buffer);
                    return buffer.ToArray();
                }
            }

            [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true)]
            internal static extern int sqlite3_open_v2(byte[] path,out IntPtr db,int flags,IntPtr vfs);
            [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true)]
            internal static extern int sqlite3_exec(IntPtr db,byte[] sql,IntPtr cb,IntPtr data,IntPtr error);
            [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true)]
            internal static extern int sqlite3_close(IntPtr db);
        }
        private static void SummaryChecks(string dir)
        {
            var folder=Path.Combine(dir,"antigravity");
            Directory.CreateDirectory(folder);
            var path=Path.Combine(folder,"conversation_summaries.db");
            var row=new InspectorMatch.Record{thread=InspectorHook.Hash("c")};
            var group=new[]{row};
            var token=CancellationToken.None;
            Check(AntigravitySummary.Apply(dir,group,token)=="absent","missing summary is optional");
            IntPtr db;
            Check(SummaryFixture.sqlite3_open_v2(Encoding.UTF8.GetBytes(path+"\0"),out db,6,IntPtr.Zero)==0,"create independent summary fixture");
            try{
                string sql="PRAGMA journal_mode=WAL; CREATE TABLE conversation_summaries(conversation_id, title, project_id, workspace_uris, "+
                    "agent_name,nesting_depth,status,not_fully_idle,killed,last_user_input_step_index,content);"+
                    "INSERT INTO conversation_summaries VALUES ('c','A local task','p','[\"file:///C:/Somewhere/Studio\"]','Reviewer',2,'active',1,0,23,'secret body');"+
                    "CREATE TABLE conversation_parents(child_conversation_id,parent_conversation_id);INSERT INTO conversation_parents VALUES('c','parent');";
                Check(SummaryFixture.sqlite3_exec(db,Encoding.UTF8.GetBytes(sql+"\0"),IntPtr.Zero,IntPtr.Zero,IntPtr.Zero)==0,"create summary tables");
                var before=Directory.GetFiles(folder).ToDictionary(f=>f,SummaryFixture.ReadShared);
                string status=AntigravitySummary.Apply(dir,group,token);
                Check(before.Count==Directory.GetFiles(folder).Length && before.All(x=>x.Value.SequenceEqual(SummaryFixture.ReadShared(x.Key))),"no changes to the summary store, WAL or shared reader marks");
                if(status=="ready")Check(row.activity=="busy" && row.lastUserStep==23,"live activity from committed WAL");
                else Check(Environment.OSVersion.Platform==PlatformID.Win32NT && status=="unavailable","only older Windows SQLite may lack deserialize");
            }finally{SummaryFixture.sqlite3_close(db);}
            var original=File.ReadAllBytes(path);
            Check(AntigravitySummary.Apply(dir,group,token)=="ready" && row.project==InspectorHook.Hash("p") && row.title=="A local task" &&
                row.projectName=="Studio" && row.child && row.parent==InspectorHook.Hash("parent") && row.depth==2 && row.agent=="Reviewer",
                "read-only summary projection and parent join");
            var serialized=new JavaScriptSerializer().Serialize(row);
            Check(!serialized.Contains("secret body") && !serialized.Contains("Somewhere") && File.ReadAllBytes(path).SequenceEqual(original),"summary excludes paths and content");
            File.WriteAllText(path,"not sqlite");
            Check(AntigravitySummary.Apply(dir,group,token)=="unavailable","unknown schema fails closed");
        }
    }
}
#endif
