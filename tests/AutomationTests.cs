using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private static CrewState ProductionPlan()
        {
            return new CrewState{Goal="幫我建立「本月比較報告」.docx",Criteria="列出兩個數據",Members=new[]{
                new CrewMember{Role="執行",Service=Services.Codex,Task="寫出報告",Writes=true},
                new CrewMember{Role="驗核者",Service=Services.DeepSeek,Task="驗證數據"}}};
        }
        private static void AutomationRules(string temp)
        {
            var root=Directory.CreateDirectory(Path.Combine(temp,"automation")).FullName;
            var p=FlowProject(root);p.GroupWorkspace=true;p.Files=new string[0];
            string cli=ExampleCli(root,p.Root,"card"),fx=Path.GetDirectoryName(cli);
            string answer=Path.Combine(fx,"card-reply");
            File.WriteAllText(answer,"本月的兩項實測值分別為 24 和 38。");
            var api=new CardApiFixture{Answer="[PASS] 兩個數值均已核對。"};
            using(var h=new RelayController(Path.Combine(root,"state"),s=>new Connection("fixture","local"),()=>cli,()=>null,s=>null,api,null,null,()=>cli)){
                h.Store.Put(p);var d=new CrewDirector(h);
                var plan=ProductionPlan();plan.Members[0].Writes=false;
                Reject(()=>d.Configure(p,plan),"document goal requires a writer");
                plan=ProductionPlan();d.Configure(p,plan);
                d.Guide(p,"舊版待傳達的提醒");d.Configure(p,plan,clearInstructions:true);
                Check(d.Read(p).PendingGuidance.Count==0 && string.IsNullOrEmpty(d.Read(p).Directive),"legacy queued directions can be cleared without deleting the project");
                var attached=h.Store.Get(p.Id).Copy();attached.Files=new[]{"附加.txt"};
                var reference=Path.Combine(p.Root,attached.Files[0]);File.WriteAllText(reference,"只在批准後分享這段");h.Store.Put(attached);
                var bundle=d.Prepare(attached,"",true,"額外引用");
                Check(bundle.Packet.Contains("只在批准後分享這段") && bundle.Packet.Contains("額外引用") && !d.Prepare(attached,"").Packet.Contains("只在批准後分享這段"),"role attachments and quotes are explicit and previewable");
                File.WriteAllText(reference,"更換了參考文件");
                Reject(()=>d.Start(attached,"",bundle.Fingerprint,true,"額外引用"),"changed attachment invalidates approval");
                var preview=d.Prepare(p,"只發預覽中這一句");
                Check(preview.Packet.Contains("只發預覽中這一句") && preview.Schedule.Contains("Codex") && preview.Schedule.Contains("DeepSeek") && !preview.Schedule.Contains("Antigravity"),"preview reflects actual roles");
                Check(!d.Read(p).Instructions.Any() && api.Packets.Count==0,"preview has no side effects");
                Reject(()=>d.Start(p,"不同的指示",preview.Fingerprint),"approval does not authorize changed instructions");
                api.Answers.Enqueue("驗核未通過，需要退回補充。");
                var approved=d.Prepare(p,null,true,"引用資料");
                d.Start(p,null,approved.Fingerprint,true,"引用資料").GetAwaiter().GetResult();var state=d.Read(p);
                Check(api.Packets.Last().Contains("更換了參考文件") && api.Packets.Last().Contains("引用資料"),"approved attachment is present at later seats");
                var report=state.Reports.Last();
                Check(report.Decision=="退回" && report.Coverage=="全文" && report.Evidence==RelayFiles.Digest(state.Delivered),"review retains exact edition evidence");
                var matches=CrewReview.Matches("請更正「比率約為四成」與「重複字」。","重複字。比率約為四成。重複字。");
                Check(matches.Count==1 && matches.First().Item2=="比率約為四成","only unique verbatim issue references become navigation targets");
                Check(state.Status=="待修正" && state.Next==0 && File.Exists(state.Delivered),"negative verification never looks complete: "+state.Status+" "+state.Detail);
                Check(api.Packets.Last().Contains("SHA256") && api.Packets.Last().Contains("24 和 38") && !api.Packets.Last().Contains("只發預覽中這一句"),"reviewer has a full artifact and no discarded instructions");
                string original=state.Delivered;
                File.WriteAllText(answer,"依據主管意見修訂。兩個數值為 24 和 38。");
                state.AutoAccept=true;d.Configure(p,state);d.Start(p).GetAwaiter().GetResult();state=d.Read(p);
                Check(state.Status=="已完成" && state.Delivered!=original && state.Verdict=="通過" && state.Proof=="全文","revised artifact is approved after full readback: "+state.Status+" "+state.Detail);
                var versions=new DocumentEditions(h.Store,p);var list=versions.List();
                Check(list.Count==2 && list[0].Key==list[1].Key && versions.Read(list.Last()).Contains("主管意見"),"revisions stay in one version chain");
                var restored=versions.Restore(list.First());
                Check(restored!=original && restored!=state.Delivered && RelayFiles.Digest(restored)==list.First().Hash && h.Documents.List(p).Any(f=>f.Path==restored),"restore creates a separate tracked copy");
                var record=h.Cards.Read(p,false);
                Check(record.Journal.Samples.Any(x=>x.Checked && !x.Passed) && record.Journal.Samples.Any(x=>x.Checked && x.Passed),"per-delivery verification statistics");
                record.Journal.Preferences="使用舊專案特有的顏色";record.Journal.Share=true;h.Cards.Save(record);
                plan=ProductionPlan();plan.Goal="幫我建立「新的分析」.docx";plan.AutoAccept=true;
                d.Configure(p,plan);var packet=d.Prepare(p,"").Packet;
                Check(!packet.Contains("24 和 38") && !packet.Contains("舊專案特有") && !h.Cards.Read(p,false).Journal.Share,"new goal excludes previous excerpts and private preferences");
                api.Answers.Enqueue("[REVISE] 請補充來源。");
                int before=api.Packets.Count;d.Start(p).GetAwaiter().GetResult();state=d.Read(p);
                Check(state.Status=="已完成" && state.Edits==1 && api.Packets.Count==before+2,"return to writer and verify again exactly once: "+state.Status+" "+state.Detail);
                plan.Goal="幫我建立「缺資料」.docx";d.Configure(p,plan);
                File.WriteAllText(answer,"[DOCUMENT_NEEDS_INPUT] 請補上附件。");
                d.Start(p).GetAwaiter().GetResult();state=d.Read(p);
                Check(state.Status=="待補資料" && state.Delivered==null && state.Next==0 && state.InFlight==null,"missing input cannot complete the task");
                File.WriteAllText(answer,"已整理可用的資訊。");
                plan.Goal="整理兩份研究資料";plan.Parallel=true;plan.AutoAccept=false;
                plan.Members=new[]{new CrewMember{Role="研究",Service=Services.DeepSeek,Task="研究方向甲"},
                    new CrewMember{Role="建議",Service=Services.Codex,Task="研究方向乙"}};
                d.Configure(p,plan);
                var hold=new TaskCompletionSource<bool>();api.Wait=hold;before=api.Packets.Count;
                var pending=d.Start(p);
                try{
                    Check(SpinWait.SpinUntil(()=>{lock(api.Packets)return api.Packets.Count>before;},10000),"first reader sent");
                    Check(SpinWait.SpinUntil(()=>h.Cards.Read(p,false).Turns.Any(t=>t.Target==Services.Codex && t.State=="已完成" && t.Phase.EndsWith("建議")),10000),"other reader completes while first is held");
                    Check(!pending.IsCompleted && d.Read(p).Partner!=null,"both in-flight identifiers survive reload");
                }finally{hold.TrySetResult(true);pending.GetAwaiter().GetResult();}
                state=d.Read(p);Check(state.Status=="已完成" && state.Reports.Count==2 && state.Reports[0].Seat==0 && state.Reports[1].Seat==1,"reader commits preserve agenda order");
                api.Answers.Enqueue("{\"tasks\":[\"先分析結果\",\"再比對數據\"]}");
                var tasks=h.PlanTasks(p,new DiscussionSeat{Service=Services.DeepSeek},"拆分上架計畫",new[]{"研究","審核"}).GetAwaiter().GetResult();
                Check(tasks.Length==2 && tasks.Last()=="再比對數據" && !api.Packets.Last().Contains("方向甲") && d.Read(p).Members[0].Task=="研究方向甲","planning is scoped and does not start the suggested tasks");
                api.Answers.Enqueue("{\"tasks\":[\"少了一項\"]}");
                Reject(()=>h.PlanTasks(p,new DiscussionSeat{Service=Services.DeepSeek},"測試錯誤",new[]{"前","後"}).GetAwaiter().GetResult(),"reject partial planning responses");
                var conflict=ProductionPlan();conflict.Goal="建立「重試存檔」.docx";
                conflict.Members[0].Service=Services.DeepSeek;conflict.Members[1].Service=Services.Codex;
                d.Configure(p,conflict);hold=new TaskCompletionSource<bool>();api.Wait=hold;before=api.Packets.Count;
                api.Answers.Enqueue("已收到的唯一正文");pending=d.Start(p);
                string occupied;
                try{
                    Check(SpinWait.SpinUntil(()=>{lock(api.Packets)return api.Packets.Count>before;},10000),"writer running before local conflict");
                    occupied=d.Read(p).InFlightTarget;File.WriteAllText(occupied,"使用者自己的同名檔案");
                }finally{hold.TrySetResult(true);pending.GetAwaiter().GetResult();}
                Check(d.Read(p).Status=="需處理" && h.Cards.Read(p).Turns.Last().State=="待存檔","write conflict retains the original answer");
                d.SavePending(p);state=d.Read(p);
                Check(state.Next==1 && state.Delivered!=occupied && RelayFiles.Content(state.Delivered,true).Contains("已收到的唯一正文") && api.Packets.Count==before+1 && File.ReadAllText(occupied)=="使用者自己的同名檔案","save-only retry preserves both files with no API charge");
                record=h.Cards.Read(p,false);record.Group=new GroupSettings{ContinueLong=true};h.Cards.Save(record);
                Func<DiscussionPlan> make=()=>h.PreviewDiscussion(p.Id,"整理意見",new[]{new DiscussionSeat{Service=Services.DeepSeek}},1,false,workspace:true,single:true);
                api.Answers.Enqueue("前半段");api.Answers.Enqueue("後半段");api.Reasons.Enqueue("length");
                before=api.Packets.Count;h.RunWorkspace(make(),true).GetAwaiter().GetResult();
                Check(api.Packets.Count==before+2 && h.Cards.Read(p,false).Turns.Last().Reply=="前半段後半段" && RelayJson.List(api.Requests.Last(),"messages").Length==4,"length continuation joins visible output with one added request");
                api.Reason="length";before=api.Packets.Count;
                Reject(()=>h.RunWorkspace(make(),true).GetAwaiter().GetResult(),"cap incomplete continuation");
                Check(api.Packets.Count==before+3 && h.Cards.Read(p,false).Turns.Last().FinishReason=="length","initial request plus two paid continuations at most");
                api.Reason="content_filter";before=api.Packets.Count;
                Reject(()=>h.RunWorkspace(make(),true).GetAwaiter().GetResult(),"refused output remains stopped");
                Check(api.Packets.Count==before+1,"no automatic retry on provider refusal");
                api.Reason="stop";File.WriteAllText(Path.Combine(fx,"native-file"),"on");
                var solo=h.PreviewDiscussion(p.Id,"整理專案並給出結果",new[]{new DiscussionSeat{Service=Services.Codex}},1,false,workspace:true,single:true,workOnDisk:true);
                h.RunWorkspace(solo,true).GetAwaiter().GetResult();
                Check(h.Documents.List(p).Any(f=>f.Observed && Path.GetFileName(f.Path)=="native-codex.txt"),"solo native write is visible in the cabinet");
                record=h.Cards.Read(p,false);
                for(int i=0;i<90;i++)record.Turns.Add(new CardTurn{Id="rotate"+i,Time=DateTime.UtcNow.Ticks,Target=Services.Codex,State="已完成",Reply="舊資料 "+i});
                h.Cards.Save(record);record=h.Cards.Read(p,false);
                Check(record.Turns.Count==80 && record.Journal.Notes.Any(x=>x.EndsWith("舊資料 0")),"history trimming retains a local compact record");
                var memory=new WorkJournal();var choices=new[]{Services.DeepSeek,Services.Codex};
                for(int i=0;i<3;i++)memory.Finish(new CardTurn{Id=i.ToString(),Target=Services.DeepSeek,Time=DateTime.UtcNow.Ticks,Message="資料分析",State="已完成"},false);
                Check(memory.Recommend("資料分析",choices,null)==Services.DeepSeek && memory.Recommend("程式",choices,null)==null,"suggestions require three matching observations");
            }
        }
    }
}
