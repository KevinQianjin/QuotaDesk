using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private static void CardModelScenario(string temp)
        {
            var dir=Directory.CreateDirectory(Path.Combine(temp,"model-routing")).FullName;
            var p=FlowProject(dir);p.Thread=ExampleThread;p.Rates.Clear();
            var exe=ExampleCli(dir,p.Root,"card");var folder=Path.GetDirectoryName(exe);
            File.WriteAllText(Path.Combine(folder,"card-reply"),"收到本輪問題。");
            var http=new CardApiFixture();
            using(var hub=new RelayController(Path.Combine(dir,"state"),s=>new Connection("test-key","local"),()=>exe,()=>null,s=>null,http,null,null,()=>exe))
            {
                hub.Store.Put(p);KeepOfficial(hub,p);
                string why;
                var codex=hub.ListCardModels(Services.Codex,p,CancellationToken.None);var agy=hub.ListCardModels(Services.Antigravity,p,CancellationToken.None);
                Check(codex.Count==2 && codex[0].Id=="sample-mini" && codex[0].IsDefault && codex[1].HighEffort,"paged Codex catalogue prefers wire IDs and filters hidden models");
                Check(agy.Count==2 && agy[1].Name=="Gemini Sample (High)","Antigravity catalogue accepts displayed slugs, deduplicates rows and retains titles");
                Check(CardModels.Suggest(codex,false,out why)==codex[0] && CardModels.Suggest(codex,true,out why)==codex[1] &&
                    CardModels.Suggest(agy,true,out why)==agy[1],"recommendations follow the purpose of the turn");
                var priced=hub.ListCardModels(Services.DeepSeek,p,CancellationToken.None);
                Check(priced.Count==2 && CardModels.Suggest(priced,false,out why).Id=="deepseek-flash" && CardModels.Suggest(priced,true,out why).Id=="deepseek-v4-pro","paid catalogue differentiates cost and revision suggestions");
                Check(http.Packets.Count==0 && !File.Exists(Path.Combine(folder,"codex-card-calls")) && !File.Exists(Path.Combine(folder,"agy-calls")),"browsing suggestions generates no model turn");
                Check(CardModels.ModelId(" vendor/name:1 ")=="vendor/name:1" && CardModels.ModelId(" ")==null,"user-entered CLI IDs and inherit mode");
                Reject(()=>CardModels.ModelId("--other-flag"),"model must be an ID");Reject(()=>CardModels.ModelId("id\n--other"),"invalid CLI model rejected");
                var req=AskCard(Services.Codex,"請列出結果");req.Model="sample-pro";
                var consent=hub.PreviewCard(p.Id,req);consent.Request.Model="sample-mini";
                Reject(()=>hub.SendCard(consent).GetAwaiter().GetResult(),"changing a model invalidates its preview");
                Check(!File.Exists(Path.Combine(folder,"codex-card-calls")),"stale approval never dispatches");
                hub.SendCard(hub.PreviewCard(p.Id,req)).GetAwaiter().GetResult();
                Check(File.ReadAllLines(Path.Combine(folder,"codex-models")).SequenceEqual(new[]{"thread/resume sample-pro","turn/start sample-pro"}),"Codex resume and turn receive the explicit model");
                req.Target=Services.Antigravity;req.Model="gemini-sample-low";
                hub.SendCard(hub.PreviewCard(p.Id,req)).GetAwaiter().GetResult();
                Check(File.ReadAllLines(Path.Combine(folder,"agy-models")).Last()==req.Model,"Antigravity receives an independently quoted model with its streamed user input");
                req.Target=Services.DeepSeek;req.Model="unpriced";Reject(()=>hub.PreviewCard(p.Id,req),"unknown paid rate blocked before dispatch");
                req.Model="deepseek-v4-pro";var paid=hub.PreviewCard(p.Id,req);
                var usd=p.Copy();usd.Currency="USD";
                Check(paid.Rate.Input==9m && paid.Rate.Cached==.3m && paid.Rate.Output==27m &&
                    CardModels.Rate(usd,Services.DeepSeek,req.Model).Input==1.32m,"selected peak estimates use the proper currency");
                hub.SendCard(paid).GetAwaiter().GetResult();
                var receipt=hub.Store.Entries(p.Job).Last();var latest=hub.Store.Get(p.Id);
                Check(http.Models.Single()==req.Model && receipt.Model==req.Model && receipt.Rate.Output==27m && hub.Cards.Read(latest).Turns.Last().Model==req.Model,
                    "confirmed DeepSeek model matches HTTP body, ledger rate and conversation");
                Check(new RelayStore(hub.Store.Home).Cards.Read(latest).ModelChoices[Services.DeepSeek]==req.Model,"confirmed choice survives reopening the project");
                Check(latest.Rates.Count==1 && latest.Rates[0].Model=="deepseek-flash","choosing Pro for a card does not grant scripts that model or change project default");
                Reject(()=>hub.Store.Reserve(latest,paid.Rate,"script","step",100,10),"catalogue alone grants no spending outside the card");
                latest.Rates.Add(new RelayRate{Service=Services.DeepSeek,Model=req.Model,Currency="CNY",Input=5,Cached=1,Output=10});
                hub.Store.Put(latest);
                Check(hub.PreviewCard(p.Id,req).Rate.Output==10,"project-specific rates take precedence");
                var fault=Path.Combine(folder,"resume-fault");req.Target=Services.Codex;req.Model=null;
                foreach(var issue in new[]{new[]{"eof","中斷連線"},new[]{"size","讀取上限"},new[]{"rpc","model unavailable"}})
                {
                    File.WriteAllText(fault,issue[0]);var before=File.ReadAllLines(Path.Combine(folder,"codex-models")).Length;
                    Reject(()=>hub.SendCard(hub.PreviewCard(p.Id,req)).GetAwaiter().GetResult(),"RPC failure must stop once");
                    Check(hub.Cards.Read(p).Turns.Last().Note.Contains(issue[1]) && File.ReadAllLines(Path.Combine(folder,"codex-models")).Length==before,
                        "specific failure detail preserved without sending a turn: "+issue[0]);
                }
                File.Delete(fault);hub.BindCardSession(p.Id,p.Job,Services.Codex,null);
                hub.SendCard(hub.PreviewCard(p.Id,req)).GetAwaiter().GetResult();
                Check(File.ReadAllLines(Path.Combine(folder,"codex-models")).Contains("thread/start ") && !hub.Cards.Read(p).ModelChoices.ContainsKey(Services.Codex),"new default conversation omits the override and clears the prior preference");
            }
        }

        // Exercise the installed official app-server, including real persisted thread history. No turn/start is issued.
        private static void OfficialLongCard(string executable,string temp)
        {
            var root=Directory.CreateDirectory(Path.Combine(temp,"work")).FullName;
            var profile=Directory.CreateDirectory(Path.Combine(temp,"profile")).FullName;
            var now=DateTime.UtcNow;string stamp=now.ToString("yyyy-MM-ddTHH:mm:ss.fffZ",System.Globalization.CultureInfo.InvariantCulture);
            var sessions=Directory.CreateDirectory(Path.Combine(profile,"sessions",now.ToString("yyyy"),now.ToString("MM"),now.ToString("dd"))).FullName;
            string id=Guid.NewGuid().ToString(),turn=Guid.NewGuid().ToString();
            string file=Path.Combine(sessions,"rollout-"+now.ToString("yyyy-MM-ddTHH-mm-ss")+"-"+id+".jsonl");
            using(var writer=new StreamWriter(file,false,new System.Text.UTF8Encoding(false)))
            {
                Action<string,object> record=(kind,payload)=>writer.WriteLine(RelayJson.Encode(new {timestamp=stamp,type=kind,payload}));
                record("session_meta",new {id,timestamp=stamp,cwd=root,originator="codex_cli_rs",cli_version="0.173.0",source="cli",model_provider="openai"});
                record("event_msg",new {type="task_started",turn_id=turn});
                record("event_msg",new {type="user_message",message="整理測試報告",images=new object[0],local_images=new object[0],text_elements=new object[0]});
                string big=new string('x',100000);
                for(int i=0;i<48;i++)record("event_msg",new {type="agent_message",message="段落 "+i+" "+big});
                record("event_msg",new {type="agent_message",phase="final_answer",message="已整理測試報告。"});
                record("response_item",new {type="message",role="assistant",phase="final_answer",content=new[]{new {type="output_text",text="已整理測試報告。"}}});
                record("event_msg",new {type="task_complete",turn_id=turn,last_agent_message="已整理測試報告。"});
            }
            using(var rpc=new RelayCodex(executable,profile,CancellationToken.None))
            {
                Check(rpc.Models().All(m=>!string.IsNullOrWhiteSpace(m.Id)),"official app-server accepts the model/list contract");
                var preview=new CardPreview{Project=new RelayProject{Root=root},Request=new CardRequest{Target=Services.Codex},Session=id};
                bool writable;
                Check(new FileInfo(file).Length>RelayJson.MaxBytes && rpc.OpenCardThread(preview,out writable)==id,"official CLI recovers long persisted thread using only its latest status and metadata");
                Check(rpc.SavedAnswer(id,turn,root).Text=="已整理測試報告。","official CLI reconciles the exact completed turn and paged items without sending a prompt");
                preview.Session=null;preview.WorkspaceWrite=true;
                Guid local;Check(Guid.TryParse(rpc.OpenCardThread(preview,out writable),out local),"official app-server reports the effective policy for a new folder");
                if(writable)return;
            }
            // Exercise the documented Windows sandbox in a disposable profile independently of the default.
            File.WriteAllText(Path.Combine(profile,"config.toml"),"[windows]\nsandbox = \"unelevated\"\n",new System.Text.UTF8Encoding(false));
            using(var rpc=new RelayCodex(executable,profile,CancellationToken.None))
            {
                bool writable;var preview=new CardPreview{Project=new RelayProject{Root=root},Request=new CardRequest{Target=Services.Codex},WorkspaceWrite=true};
                rpc.OpenCardThread(preview,out writable);Check(writable,"configured official Windows sandbox grants workspaceWrite");
            }
        }
    }
}
