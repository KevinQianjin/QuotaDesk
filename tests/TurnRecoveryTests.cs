using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private static void TurnRecovery(string temp)
        {
            AutoReviewWork(temp);
            string home=Directory.CreateDirectory(Path.Combine(temp,"turn-recovery")).FullName;var p=FlowProject(home);
            string exe=ExampleCli(home,p.Root,"card"),folder=Path.GetDirectoryName(exe),mode=Path.Combine(folder,"turn-stream-mode");
            const string reply="本輪正式結果。";
            File.WriteAllText(Path.Combine(folder,"card-reply"),reply);
            var calls=Path.Combine(folder,"stream-calls");
            var preview=new CardPreview{Project=p,Request=new CardRequest{Target=Services.Codex},Instruction="整理紀要",Body="正文"};
            foreach(string issue in new[]{"disconnect","legacy-pages","large","embedded","delta","missing-text","progress","idle"}){
                File.WriteAllText(mode,issue);File.WriteAllText(calls,"");
                using(var rpc=new RelayCodex(exe,null,CancellationToken.None,null,TimeSpan.FromMilliseconds(650))){
                    var value=rpc.CardTurn(preview,s=>{},s=>{},CancellationToken.None);
                    var log=File.ReadAllLines(calls);
                    Check(value.Text==reply && log.Count(l=>l=="turn/start")==1,"exact completed reply, no repeated dispatch: "+issue);
                    bool lookup=issue=="disconnect" || issue=="legacy-pages" || issue=="missing-text" || issue=="idle";
                    Check(log.Contains("thread/items/list")==lookup,"read-only verification only when the completion stream is insufficient: "+issue);
                }
            }
            File.WriteAllText(mode,"legacy-pages-moved");
            using(var rpc=new RelayCodex(exe,null,CancellationToken.None))
                Reject(()=>rpc.CardTurn(preview,s=>{},s=>{},CancellationToken.None),"changed fallback page never returns another turn as the original reply");
            foreach(string failure in new[]{"pending","failed"}){
                File.WriteAllText(mode,failure);File.WriteAllText(calls,"");string note="";
                using(var rpc=new RelayCodex(exe,null,CancellationToken.None)){
                    try{rpc.CardTurn(preview,s=>{},s=>{},CancellationToken.None);}catch(IOException ex){note=ex.Message;}
                }
                var log=File.ReadAllLines(calls);
                Check(note.Contains("21") && note.Contains("next") && note.Contains(failure=="failed"?"failed":"inProgress") && log.Count(m=>m=="turn/start")==1 &&
                    !log.Contains("thread/items/list"),"unsuccessful status is explicit and never accepted as the answer: "+failure);
            }
            File.WriteAllText(mode,"cancel");File.WriteAllText(calls,"");bool stopped=false;
            using(var stop=new CancellationTokenSource())using(var rpc=new RelayCodex(exe,null,stop.Token)){
                try{rpc.CardTurn(preview,s=>stop.CancelAfter(80),s=>{},stop.Token);}catch(OperationCanceledException){stopped=true;}
            }
            Check(stopped && !File.ReadAllLines(calls).Contains("thread/items/list"),"an explicit stop neither looks up nor replays a turn");
            p.Files=new string[0];
            using(var hub=new RelayController(Path.Combine(home,"state"),s=>new Connection("fixture","local"),()=>exe,()=>null,s=>null,new CardApiFixture(),null,null,()=>exe)){
                hub.Store.Put(p);KeepOfficial(hub,p);var director=new CrewDirector(hub);var cfg=CrewState.Defaults(false);cfg.Rounds=2;cfg.Goal="幫我建立「比較報告」.docx";
                director.Configure(p,cfg);var record=hub.Cards.Read(p,false);record.Crew.Round=2;record.Crew.Next=1;hub.Cards.Save(record);
                File.WriteAllText(mode,"pending");File.WriteAllText(calls,"");director.Start(p).GetAwaiter().GetResult();
                var pending=director.Read(p);var failed=hub.Cards.Read(p,false).Turns.Last();
                Check(pending.Round==2 && pending.Next==1 && pending.Status=="需處理" && pending.InFlight!=null && failed.CodexTurnId=="next" && !File.Exists(pending.InFlightTarget),"second-round executor retains the accepted native receipt and original target");
                File.WriteAllText(mode,"disconnect");new CrewDirector(hub).CheckPending(p).GetAwaiter().GetResult();
                var result=director.Read(p);var saved=hub.Documents.List(p);
                Check(result.Status=="已完成" && saved.Count==1 && saved[0].Path==pending.InFlightTarget && result.Reports.Single().File==saved[0].Path &&
                    RelayFiles.Content(saved[0].Path,true).Contains(reply) && File.ReadAllLines(calls).Count(m=>m=="turn/start")==1,"checking after reopening finishes the original DOCX and seat exactly once");
                director.CheckPending(p).GetAwaiter().GetResult();
                Check(hub.Documents.List(p).Count==1 && File.ReadAllLines(calls).Count(m=>m=="turn/start")==1,"checking again leaves a finished delivery intact");
            }
        }

        private static void AutoReviewWork(string temp)
        {
            var home=Directory.CreateDirectory(Path.Combine(temp,"automatic-review")).FullName;var p=FlowProject(home);
            var exe=ExampleCli(home,p.Root,"card");File.WriteAllText(Path.Combine(Path.GetDirectoryName(exe),"card-reply"),"正常回覆。");
            var api=new CardApiFixture();var depleted=DateTime.UtcNow;
            using(var hub=new RelayController(Path.Combine(home,"state"),s=>new Connection("fixture","local"),()=>exe,()=>null,s=>s==Services.Codex?(DateTime?)depleted:null,api,null,null,()=>exe)){
                hub.Store.Put(p);hub.SetAutoReview(p,true);p=hub.Store.Get(p.Id).Copy();
                SendTestCard(hub,p,Services.Codex,"核對文件");
                Check(hub.Cards.Read(p).Turns.Last().State=="已完成" && hub.Store.Get(p.Id).QuotaNotice.Contains("額度"),"a cached zero quota warns and still calls Codex");
                api.Answer=EditText(p.Files[0],"數字待核對。","數字已核對。");SendTestCard(hub,p,Services.DeepSeek,"修訂已選定的月報",true);
                var path=Path.Combine(p.Root,p.Files[0]);var turn=hub.Cards.Read(p).Turns.Last();
                Check(File.ReadAllText(path).Contains("數字已核對。"),"reviewed change is applied to selected original: "+turn.Note+" · "+hub.Store.Get(p.Id).Progress);
                Check(hub.Cards.Read(p).Turns.Any(t=>t.Note!=null && t.Note.Contains("自動審核")) && hub.Store.Get(p.Id).Draft==null,"applied edit is recorded and its draft is closed: "+turn.Note);
                var file=hub.Documents.Create(p,Path.Combine(hub.Documents.WorkFolder(p,true),"核對報告.docx"),"本輪已完成。","reviewed");
                Check(hub.Documents.List(p).Any(f=>f.Path==file && f.Reviewed) && RelayFiles.Content(file,true).Contains("本輪已完成。"),"generated Word file is reopened and reviewed before it is published");
                hub.SetAutoReview(p,false);api.Answer=EditText(p.Files[0],"數字已核對。","第二次修訂。");SendTestCard(hub,p,Services.DeepSeek,"只保留草稿",true);
                Check(hub.Store.Get(p.Id).Draft!=null && !File.ReadAllText(path).Contains("第二次修訂。"),"disabling automatic review preserves the original for manual approval");
            }
        }

        private static void CommandCaptions(CommandStrip strip)
        {
            using(var g=strip.CreateGraphics()){
                var shown=strip.Controls.Cast<Control>().Where(v=>v.Visible).ToArray();
                for(int i=0;i<shown.Length;i++){
                    var c=shown[i];
                    Check(strip.ClientRectangle.Contains(c.Bounds) && shown.Skip(i+1).All(s=>!s.Bounds.IntersectsWith(c.Bounds)),"command stays in its own visible rectangle: "+c.Name);
                    if(c is Button)Check(c.Width>=CommandStrip.TextWidth(g,c.Text,c.Font) && c.Height>=TextRenderer.MeasureText(g,c.Text,c.Font).Height,"full caption is readable: "+c.Name);
                    if(c is SegmentedBar)foreach(Control option in c.Controls)Check(option.Width>=CommandStrip.TextWidth(g,option.Text,option.Font),"complete segmented label: "+option.Name);
                }
            }
        }
        private static void LiveReplyScreen(string temp)
        {
            var dir=Directory.CreateDirectory(Path.Combine(temp,"live-workspace")).FullName;var p=FlowProject(dir);p.Name="即時回覆測試";p.GroupWorkspace=true;p.Files=new string[0];
            var exe=ExampleCli(dir,p.Root,"card");string fixture=Path.GetDirectoryName(exe),release=Path.Combine(fixture,"allow-final");
            File.WriteAllText(Path.Combine(fixture,"turn-stream-mode"),"live");File.WriteAllText(Path.Combine(fixture,"card-reply"),"這是完整答覆。");
            using(var hub=new RelayController(Path.Combine(dir,"state"),s=>null,()=>exe,()=>null,s=>null,new CardApiFixture(),null,null,()=>exe))
            using(var form=new GroupWorkspace(hub,null)){
                hub.Store.Put(p);var record=hub.Cards.Read(p,false);record.Group=new GroupSettings{Single=true,Solo=new DiscussionSeat{Service=Services.Codex}};
                hub.Cards.Save(record);hub.Store.Index.LastGroupProject=p.Id;form.Show();Application.DoEvents();
                var calls=Path.Combine(fixture,"stream-calls");
                hub.PrepareCodex();hub.PrepareCodex();
                Until(()=>File.Exists(calls) && File.ReadAllText(calls).Contains("initialized"),"standby initialized");
                Check(File.ReadAllLines(calls).SequenceEqual(new[]{"initialize","initialized"}),"standby receives only the CLI handshake, no thread or prompt");
                int events=0;hub.LiveChanged+=id=>{if(id==p.Id)Interlocked.Increment(ref events);};
                var input=(TextBox)form.Controls.Find("GroupInput",true).Single();input.Text="比較兩種方法";var send=(Button)form.Controls.Find("GroupStart",true).Single();
                try{
                    send.PerformClick();Until(()=>Descendants(form).OfType<RichTextBox>().Any(b=>b.Visible && b.Text=="第一段已送達。"),"Codex text appears in the actual workspace before the mock model is allowed to finish");
                    var pending=hub.Cards.Read(p,false).Turns.Last();var sample=hub.LiveReply(p.Id);
                    Check(pending.State=="處理中" && string.IsNullOrEmpty(pending.Reply) && sample.Text=="第一段已送達。" && hub.LiveReply("other")==null,"only public, matching assistant deltas reach the pending card, without saving a partial answer");
                }finally{File.WriteAllText(release,"ok");}
                Until(()=>!hub.Busy(p.Id),"the official completion replaces the live preview");
                Check(events>0 && File.ReadAllLines(calls).Count(l=>l=="initialize")==1 && File.ReadAllLines(calls).Count(l=>l=="turn/start")==1,"one warm connection, one send and live notifications");
                Check(hub.LiveReply(p.Id)==null && hub.Cards.Read(p).Turns.Last().Reply=="這是完整答覆。","only the completed response is persisted");
                form.Close();
            }
        }

        private static void ChargeReviewScreen(string temp,string shots)
        {
            var dir=Directory.CreateDirectory(Path.Combine(temp,"charge-review")).FullName;var p=FlowProject(dir);p.GroupWorkspace=true;p.Files=new string[0];
            var transport=new CardApiFixture();
            using(var hub=new RelayController(Path.Combine(dir,"state"),s=>new Connection("fixture","local"),()=>null,()=>null,s=>null,transport))
            using(var room=new CrewRoom(hub,null,false))
            using(var form=new GroupWorkspace(hub,null,null,(id,marker)=>{room.Show();room.OpenPendingSeat(id,marker);})){
                hub.Store.Put(p);KeepOfficial(hub,p);var director=new CrewDirector(hub);var cfg=CrewState.Defaults(true);cfg.Goal="檢查本機報告。";director.Configure(p,cfg);
                var record=hub.Cards.Read(p,false);record.Crew.Next=2;hub.Cards.Save(record);
                var rate=p.Rates.Single();var original=hub.Store.Reserve(p,rate,"QuotaDesk","單模型工作",400,400);hub.Store.Finish(original,"待核對","回覆未確認");
                var other=hub.Store.Reserve(p,rate,"other","單模型工作",400,400);hub.Store.Finish(other,"待核對","回覆未確認");
                record=hub.Cards.Read(p,false);string marker=Guid.NewGuid().ToString("N");record.Crew.InFlight=marker;record.Crew.Status="需處理";
                var t=new CardTurn{Id=Guid.NewGuid().ToString("N"),Time=DateTime.UtcNow.Ticks,Target=Services.DeepSeek,Phase="第 1 輪 · 驗核者",Message=cfg.Goal,OpensDiscussion=true,Solo=true,Discussion=marker,State="需處理",Note="討論停在第 1 輪 · 驗核者。\n上次請求尚待核對。"};
                record.Turns.Add(t);hub.Cards.Save(record);
                Check(hub.Store.PendingCharge(p,t).Id==original.Id && transport.Packets.Count==0,"legacy ledger warning points at the original charge without issuing a new request");
                hub.Store.Index.LastGroupProject=p.Id;form.Show();Application.DoEvents();
                var error=(Button)form.Controls.Find("ReadFull",true).Single();
                InDialog<Form>(error.PerformClick,details=>{
                    var billing=(Button)details.Controls.Find("ReviewPendingCharge",true).Single();
                    InDialog<ChargeReview>(billing.PerformClick,d=>{
                        var amount=(TextBox)d.Controls.Find("BilledAmount",true).Single();var save=(Button)d.Controls.Find("ConfirmCharge",true).Single();
                        Check(!save.Enabled && amount.Text=="" && d.Controls.Find("ChargeDetails",true).Single().Text.Contains(original.Model),"the review identifies the real receipt and requires a verified amount");
                        if(shots!=null)CaptureRecovery(d,shots,"QuotaDesk-2.27.0-billing");
                        amount.Text="-1";Check(!save.Enabled,"cannot enter a negative bill");amount.Text="0.0213";save.PerformClick();
                    });
                    Check(!billing.Enabled && billing.Text=="費用已核對","the original dialog reflects successful reconciliation");
                    ((Button)details.Controls.Find("OpenPendingSeat",true).Single()).PerformClick();
                });
                var retry=(Button)room.Controls.Find("CrewRetry",true).Single();Check(retry.Visible && retry.Enabled && transport.Packets.Count==0,"settling the bill enables an explicit retry without dispatch");
                var rows=new RelayStore(hub.Store.Home).Entries(p.Job);
                Check(rows.Single(r=>r.Id==original.Id).Cost==.0213m && rows.Single(r=>r.Id==other.Id).Status=="待核對","only the held receipt is updated across restart");
                Check(retry.Text=="繼續此步","one click continues an unsent legacy step");retry.PerformClick();Until(()=>director.Read(p).Status=="已完成","legacy verifier resumes");
                Check(transport.Packets.Count==1 && director.Read(p).Status=="已完成","one new verifier request completes only after the retry is approved");
                var held=hub.Store.Reserve(p,rate,"QuotaDesk","單模型工作",400,400);hub.Store.Finish(held,"待核對","串流中斷");
                var tiny=hub.Store.Get(p.Id).Copy();tiny.Budget=0;hub.Store.Put(tiny);
                director.Configure(tiny,cfg);record=hub.Cards.Read(tiny,false);record.Crew.Next=2;hub.Cards.Save(record);
                director.Start(tiny).GetAwaiter().GetResult();
                Check(transport.Packets.Count==2 && director.Read(tiny).Status=="已完成" && hub.Store.Get(p.Id).QuotaNotice.Contains("待核對") && hub.Store.Entries(p.Job).Single(r=>r.Id==held.Id).Status=="待核對","later work completes with a pending previous charge and exhausted local budget, with no invented cost");
                form.Close();room.Close();
            }
        }
        private static void CaptureRecovery(Form form,string folder,string name)
        {
            var bounds=Screen.FromControl(form).WorkingArea;
            form.Location=new Point(bounds.Left+Math.Max(0,(bounds.Width-form.Width)/2),bounds.Top+Math.Max(0,(bounds.Height-form.Height)/2));
            SaveDialogShot(form,folder,name);
        }
        private static void RecoveryScreen(string temp,string shots)
        {
            LiveReplyScreen(temp);ChargeReviewScreen(temp,shots);
            var dir=Directory.CreateDirectory(Path.Combine(temp,"recovery-screen")).FullName;var p=FlowProject(dir);p.Name="比較報告";p.GroupWorkspace=true;
            string marker=Guid.NewGuid().ToString("N"),turn=Guid.NewGuid().ToString("N");
            using(var hub=new RelayController(Path.Combine(dir,"state"),s=>null,()=>null,()=>null,s=>null,new CardApiFixture(),null,null,()=>null))
            using(var room=new CrewRoom(hub,null,false))
            using(var group=new GroupWorkspace(hub,null,null,(id,step)=>{room.Show();room.OpenPendingSeat(id,step);})){
                hub.Store.Put(p);var cfg=CrewState.Defaults(false);cfg.Goal="比較理大與 MIT，給我 DOCX";cfg.Round=2;cfg.Next=1;cfg.InFlight=marker;cfg.Status="需處理";
                var record=hub.Cards.Read(p,false);record.Crew=cfg;record.Group=new GroupSettings{Single=true,Solo=new DiscussionSeat{Service=Services.Codex}};
                record.Turns.Add(new CardTurn{Discussion=marker,Id=turn,OpensDiscussion=true,Solo=true,Target=Services.Codex,Phase="第 2 輪 · 執行者",Message=cfg.Goal,State="需處理",Time=DateTime.UtcNow.Ticks,
                    Note="討論停在第 2 輪 · 執行者。\nCodex 未確認完成，請核對原對話。"});
                hub.Cards.Save(record);hub.Store.Index.LastGroupProject=p.Id;group.Show();Application.DoEvents();
                float scale;using(var g=group.CreateGraphics())scale=g.DpiX/96f;
                using(var large=new Font(Ui.Bold.FontFamily,15,FontStyle.Bold)){
                    foreach(int width in new[]{920,535,470}){
                        group.ClientSize=new Size((int)(width*scale),(int)(550*scale));Application.DoEvents();
                        var tools=(CommandStrip)group.Controls.Find("WorkspaceTools",true).Single();var commands=(CommandStrip)group.Controls.Find("WorkspaceCommands",true).Single();
                        foreach(var button in tools.Controls.OfType<Button>().Concat(commands.Controls.OfType<Button>()))button.Font=large;
                        Application.DoEvents();CommandCaptions(tools);CommandCaptions(commands);
                    }
                    var details=(Button)group.Controls.Find("ReadFull",true).Single();Check(details.Bounds.IntersectsWith(details.Parent.ClientRectangle),"error action is reachable from the conversation");
                    if(shots!=null)CaptureRecovery(group,shots,"QuotaDesk-2.27.0-compact");
                    InDialog<Form>(details.PerformClick,d=>{
                        var action=(Button)d.Controls.Find("OpenPendingSeat",true).Single();
                        Check(d.Controls.Find("TurnDetails",true).Single().Text.Contains("第 2 輪") && action.Visible,"legacy error explains the pending seat and links to it");
                        if(shots!=null)CaptureRecovery(d,shots,"QuotaDesk-2.27.0-recovery");
                        action.PerformClick();
                    });
                    Application.DoEvents();
                    var seat=(ListBox)room.Controls.Find("CrewSeats",true).Single();var retry=(Button)room.Controls.Find("CrewRetry",true).Single();
                    Check(seat.SelectedIndex==1 && retry.Visible && !room.Controls.Find("CrewVerify",true).Single().Visible,"legacy navigation selects the actual executor and offers recovery without guessing a native turn");
                    CommandCaptions((CommandStrip)room.Controls.Find("CrewCommands",true).Single());
                    retry.PerformClick();var later=new CrewDirector(hub).Read(p);
                    Check(later.Round==2 && later.Next==1 && later.InFlight==null && room.Controls.Find("CrewStart",true).Single().Text=="繼續協作","retry stages only this seat; original round stays intact until the user continues");
                    room.Close();group.Close();
                }
            }
        }
    }
}
