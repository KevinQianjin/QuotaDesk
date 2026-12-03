using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private const string ExampleThread="b4631d9b-eb6c-4b45-ab12-4236b293d48d";
        private static int ServeThreadFixture(string folder)
        {
            var log=Path.Combine(folder,"protocol-check");
            try
            {
                using(var input=new StreamReader(Console.OpenStandardInput(),new System.Text.UTF8Encoding(false),true))
                using(var output=new StreamWriter(Console.OpenStandardOutput(),new System.Text.UTF8Encoding(false)) {AutoFlush=true})
                    return ReplyToThreadFixture(folder,input,output,log);
            }
            catch(Exception ex){File.AppendAllText(log,ex.GetType().Name+" "+ex.Message);return 3;}
        }
        private static int ReplyToThreadFixture(string folder,TextReader input,TextWriter output,string log)
        {
            string cwd=File.ReadAllText(Path.Combine(folder,"cwd"));
            string state=File.ReadAllText(Path.Combine(folder,"turn"));
            if(state=="card")return CardRpc(folder,input,output);
            bool exhausted=state=="exhausted" || state=="old";
            var thread=new {id=ExampleThread,cwd=cwd,name=state=="discovery"?"整理月底報告":"Example worktree",status=new {type="notLoaded"},
                updatedAt=DateTimeOffset.UtcNow.AddMinutes(state=="old"?-15:0).ToUnixTimeSeconds()};
            string line;
            while((line=input.ReadLine())!=null)
            {
                line=line.TrimStart('\uFEFF');if(line.Length==0)continue;
                object request=RelayJson.Decode<object>(line);
                File.AppendAllText(log,RelayJson.Str(request,"method")+" ");
                string method=RelayJson.Str(request,"method");object result;
                if(method=="initialized")continue;
                if(method=="initialize")result=new { userAgent="fixture" };
                else if(state=="discovery" && method=="thread/list")
                {
                    object arguments=RelayJson.Get(request,"params");
                    if(!object.Equals(RelayJson.Get(arguments,"currentAccountOnly"),true) || RelayJson.Get(arguments,"cwd")!=null ||
                        RelayJson.Str(arguments,"sortKey")!="updated_at")return 2;
                    string search=RelayJson.Str(arguments,"searchTerm"),cursor=RelayJson.Str(arguments,"cursor");
                    result=new {data=cursor.Length==0 && (search.Length==0 || search=="交接")?new[]{thread}:new[]{thread}.Take(0).ToArray(),nextCursor=cursor.Length==0?"page-two":null};
                }
                else if(state=="discovery" && method=="thread/turns/list")
                {
                    object arguments=RelayJson.Get(request,"params");
                    if(RelayJson.Str(arguments,"itemsView")!="full" || RelayJson.Str(arguments,"threadId")!=ExampleThread)return 2;
                    bool first=RelayJson.Str(arguments,"cursor")=="";
                    result=new {data=new[]{DiscoveryTurn(cwd,first)},nextCursor=first?"older-turn":null};
                }
                else if(method=="thread/list")result=new {data=new[]{thread}};
                else if(method=="thread/read")result=new {thread=thread};
                else if(method=="thread/turns/list")result=new {data=new[]{new {id="example-turn",status=state=="active"?"inProgress":exhausted?"failed":"completed",
                    error=exhausted?new {codexErrorInfo="usageLimitExceeded"}:null,items=new[]{new {type="agentMessage",text="12/14 passed. Repair the remaining two lines."}}}}};
                else return 2;
                output.WriteLine(RelayJson.Encode(new {id=RelayJson.Count(request,"id"),result=result}));
            }
            return 0;
        }
        private static string ExampleCli(string dir,string root,string state)
        {
            string folder=Directory.CreateDirectory(Path.Combine(dir,"cli")).FullName;
            string path=Path.Combine(folder,"codex.exe");File.Copy(Assembly.GetExecutingAssembly().Location,path,true);
            File.WriteAllText(Path.Combine(folder,"fixture-mode"),"work");
            File.WriteAllText(Path.Combine(folder,"turn"),state);File.WriteAllText(Path.Combine(folder,"cwd"),root);
            if(Environment.OSVersion.Platform==PlatformID.Win32NT)return path;
            string launcher=Path.Combine(folder,"codex-fixture");
            string mono=Process.GetCurrentProcess().MainModule.FileName.Replace("'","'\\''");
            File.WriteAllText(launcher,"#!/bin/sh\nexec '"+mono+"' \"$(dirname \"$0\")/codex.exe\" \"$@\"\n");
            using(var chmod=Process.Start("chmod","+x \""+launcher+"\""))chmod.WaitForExit();
            return launcher;
        }
        private static string Lines14(bool correct)
        {
            return string.Join("\n",Enumerable.Range(1,14).Select(i=>i>12 && !correct?"fix "+i:"line "+i));
        }
        private static void AccountingAndRetention(string dir)
        {
            var pool=new RelayStore(Path.Combine(dir,"retain"));var p=Project(dir);
            pool.Put(p);
            var date=DateTime.UtcNow.AddMinutes(-1);
            Func<DateTime,string,BalanceSnapshot> report=(time,amount)=>new BalanceSnapshot { ConnectionId="key-id",CheckedUtc=time,
                Balances=new List<Money>{new Money{Currency="CNY",Total=amount}} };
            pool.Balance(Services.Kimi,report(date,"5.00"));
            var receipt=pool.Reserve(p,p.Rates[0],"script","a",40,5,"key-id");
            p.Budget=.05m;pool.Put(p);receipt.Cost=.04m;pool.Finish(receipt,"完成",null);
            Check(pool.TakeNotices().Length==1 && pool.TakeNotices().Length==0,"80 percent budget warning once per job");
            pool.Balance(Services.Kimi,report(DateTime.UtcNow.AddSeconds(1),"4.90"));
            Check(pool.Index.Balances.Single().Note.Contains("0.06"),"account deltas distinguish outside charges");
            string archived=pool.JobDir(p.Job);pool.Archive(p);
            var newer=Project(dir);pool.Put(newer);Directory.CreateDirectory(pool.JobDir(newer.Job));
            File.WriteAllText(Path.Combine(pool.JobDir(newer.Job),"keep"),"active");
            File.SetLastWriteTimeUtc(Path.Combine(archived,"completed.record"),DateTime.UtcNow.AddDays(-31));pool.Clean();
            Check(!Directory.Exists(archived) && Directory.Exists(pool.JobDir(newer.Job)),"expiry preserves current work");
            var big=Project(dir);pool.Put(big);pool.Archive(big);pool.Index.HistoryMb=1;
            using(var f=File.Create(Path.Combine(pool.JobDir(big.Job),"large")))f.SetLength(1100000);
            pool.Clean();Check(!Directory.Exists(pool.JobDir(big.Job)),"size cap prunes completed jobs");
            var doc=Project(dir);doc.Verify=doc.Reproduce=null;
            File.WriteAllText(Path.Combine(doc.Root,"work.txt"),"ok");
            string unrelated=Path.Combine(doc.Root,"notes.txt");File.WriteAllText(unrelated,new string('x',2500));
            var copy=RelayFiles.Copy(doc,pool,CancellationToken.None);
            Check(copy.Checks.Count==1 && !File.Exists(Path.Combine(copy.Folder,"notes.txt")),"document copy uses only selected files");
            RelayFiles.Change(Path.Combine(copy.Folder,"work.txt"),"revision");
            copy.After["work.txt"]=RelayFiles.Digest(Path.Combine(copy.Folder,"work.txt"));
            copy.Transaction=Guid.NewGuid().ToString("N");copy.Applying=new List<string>{"work.txt"};
            string original=Path.Combine(doc.Root,"work.txt"),displaced=original+".qd-"+copy.Transaction+".prev";
            File.WriteAllText(displaced,"human change during swap");File.WriteAllText(original,"revision");
            RelayFiles.Recover(doc,copy,Path.Combine(pool.JobDir(doc.Job),"draft.record"));
            Check(File.ReadAllText(original)=="human change during swap","crash rollback preserves the exact file displaced by replacement");
            RelayFiles.RemoveOwned(copy);
            File.WriteAllText(Path.Combine(doc.Root,"work.txt"),"api_key = \"example-sensitive-value\"");
            Reject(()=>RelayFiles.Packet(doc,pool),"excludes plain text credentials");
        }
        private static void RelayDesktopChecks(string tmp)
        {
            foreach(var theme in new[]{"dark","light"})
            {
                Ui.UseTheme(theme);
                using(var f=new Form())
                using(var item=new SettingsSwitch{Text="額度變動動畫",Checked=true})
                using(var bmp=new Bitmap(340,50))
                {
                    f.ClientSize=bmp.Size;f.Controls.Add(item);f.Show();Application.DoEvents();item.SetHover(false);
                    item.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));
                    var target=SystemInformation.HighContrast?SystemColors.Window:Ui.Card;
                    Check(bmp.GetPixel(317,18).ToArgb()==target.ToArgb(),"switch row uses full "+theme+" surface");
                    if(!SystemInformation.HighContrast) {item.SetHover(true);item.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));
                        Check(bmp.GetPixel(317,18).ToArgb()==Ui.Pale.ToArgb(),"whole row hover "+theme);}
                }
            }
            Ui.UseTheme("system");
            foreach(string service in new[]{Services.Kimi,Services.DeepSeek})
            {
                string dir=Directory.CreateDirectory(Path.Combine(tmp,"auto-"+service)).FullName;
                var p=Project(dir);p.Watch=p.Paid=p.Auto=p.Apply=true;p.ShareContext=true;p.OriginalProvider=Services.Codex;
                p.Rates=p.Rates.Where(r=>r.Service==service).ToList();p.Reproduce=VerificationCommand();
                string file=Path.Combine(p.Root,"work.txt");File.WriteAllText(file,Lines14(false));
                string cli=ExampleCli(dir,p.Root,"active");
                var meter=new MeterTransport{Text=RelayJson.Encode(new {summary="14 passing",files=new[]{new {path="work.txt",content=Lines14(true)}}})};
                string home=Path.Combine(dir,"state");new RelayStore(home).Put(p);
                foreach(var phase in new[]{"active","old","finished","exhausted","exhausted"})
                {
                    File.WriteAllText(Path.Combine(dir,"cli","turn"),phase);
                    using(var controller=new RelayController(home,s=>new Connection("fixture","not-a-live-key"),()=>cli,()=>null,
                        s=>phase=="active"||phase=="old"?(DateTime?)DateTime.UtcNow:null,meter))
                    {
                        controller.Tick();
                        var limit=DateTime.UtcNow.AddSeconds(20);
                        while(controller.Busy(p.Id) && DateTime.UtcNow<limit)Settle(30);
                        Check(!controller.Busy(p.Id),"finished observing "+phase);
                        var stored=controller.Store.Get(p.Id);
                        Check(stored.Thread==ExampleThread && stored.Context.Contains("12/14"),"official worktree imports known progress · "+phase+" · "+stored.Progress+" · "+stored.Thread+" · "+stored.Context+" · "+(File.Exists(Path.Combine(dir,"cli","protocol-check"))?File.ReadAllText(Path.Combine(dir,"cli","protocol-check")):"fixture never read stdin"));
                        Check(meter.Calls==(phase=="exhausted"?1:0),"automatic handoff gates and restart dedup "+phase+" "+stored.Progress);
                        if(phase=="exhausted")Check(File.ReadAllText(file)==Lines14(true) && stored.Evidence.Contains("14/14"),service+" terminal to verified delivery");
                    }
                }
            }
        }
        private static void Settle(int ms)
        {
            var watch=Stopwatch.StartNew();
            while(watch.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(30);}
        }
        internal static int MeasureRelay(string marker)
        {
            string dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"qd-measure-"+Guid.NewGuid().ToString("N"))).FullName;
            try
            {
                Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
                var records=new RecordStore(Path.Combine(dir,"records.json"));
                using(var icon=LoadIcon())
                using(var dashboard=TestDashboard(records,new MemoryVault(),new BalanceApi(new TestTransport()),icon))
                {
                    dashboard.Show();Settle(1800);File.WriteAllText(marker,"baseline");Settle(2800);
                    var p=Project(dir);p.Watch=true;p.Apply=true;p.OriginalProvider=Services.Codex;
                    string file=Path.Combine(p.Root,"work.txt");File.WriteAllText(file,Lines14(false));
                    string cli=ExampleCli(dir,p.Root,"finished");
                    var transport=new MeterTransport {Text=RelayJson.Encode(new {summary="14 passed",files=new[]{new {path="work.txt",content=Lines14(true)}}})};
                    using(var controller=new RelayController(records.Sidecar("workspace"),s=>new Connection("fixture","fixture"),()=>cli,()=>null,s=>null,transport))
                    {
                        controller.Store.Put(p);controller.Configure();controller.Tick();
                        Until(()=>!controller.Busy(p.Id),"idle observation");
                        File.WriteAllText(marker,"watch");Settle(3000);
                        transport.Pause=()=>{File.WriteAllText(marker,"handoff");return Task.Delay(2600);};
                        Environment.SetEnvironmentVariable("QUOTADESK_TEST_PHASE",marker);
                        File.WriteAllText(marker,"handoff");
                        var task=controller.Start(p.Id,null,true);
                        while(!task.IsCompleted)Settle(100);
                        task.GetAwaiter().GetResult();
                        if(File.ReadAllText(file)!=Lines14(true))throw new IOException("Incomplete measured job.");
                        File.WriteAllText(marker,"settled");Settle(3000);
                    }
                }
                Console.WriteLine("Measured Windows dashboard and one watched worktree.");return 0;
            }
            catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
            finally{Environment.SetEnvironmentVariable("QUOTADESK_TEST_PHASE",null);Directory.Delete(dir,true);}
        }
    }
}
