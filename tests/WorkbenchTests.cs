using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private static void WorkSetting(GroupWorkspace desk,string name)
        {
            var button=(Button)desk.Controls.Find("GroupManage",true).Single();button.PerformClick();
            var menu=button.ContextMenuStrip;var item=menu.Items.OfType<ToolStripMenuItem>().SelectMany(section=>section.DropDownItems.Cast<ToolStripItem>()).Single(i=>i.Name==name);
            menu.Close();item.PerformClick();
        }
        private static void WorkbenchRoutes(string temp,string shots)
        {
            var runControl=new WorkspaceRun(3);var noCancel=System.Threading.CancellationToken.None;
            Check(runControl.BeforeSeat(0,noCancel).Result=="","the first model can start immediately");
            runControl.TogglePause();var pendingStep=runControl.BeforeSeat(1,noCancel);
            runControl.Guide("查閱附件");Check(!pendingStep.IsCompleted && runControl.Paused,"pause accepts guidance without dispatching the next model");
            runControl.TogglePause();Check(pendingStep.Result=="查閱附件" && runControl.BeforeSeat(2,noCancel).Result=="" && !runControl.CanGuide,"guidance is consumed by one model on resume");

            var dir=Directory.CreateDirectory(Path.Combine(temp,"integrated-workbench")).FullName;
            var p=FlowProject(dir);var api=new CardApiFixture{Reason="length"};p.GroupWorkspace=true;
            using(var hub=new RelayController(Path.Combine(dir,"records"),s=>new Connection("fixture","local"),()=>null,()=>null,s=>null,api))
            using(var desk=new GroupWorkspace(hub,null,allowMotion:false)){
                hub.Store.Put(p);hub.Store.Index.LastGroupProject=p.Id;
                var director=new CrewDirector(hub);var team=CrewState.Defaults(true);team.Goal="核對月報中的數字";director.Configure(p,team);
                var state=hub.Cards.Read(p,false);state.Crew.Next=2;
                state.Turns.Add(new CardTurn{Id="prior",Time=DateTime.UtcNow.Ticks,Target=Services.Codex,State="已完成",Reply="專案紀錄：繁體中文與 Ω。"});
                hub.Cards.Save(state);
                string first=null,paint=null;
                desk.Shown+=(s,e)=>first=desk.Controls.Find("GroupProjects",true)[0].Text;
                desk.Paint+=(s,e)=>{
                    if(paint==null)paint=string.Join("",desk.Controls.Find("MessageText",true).Select(c=>c.Text));
                };
                desk.Show();Application.DoEvents();Check(first==p.Name,"project, chosen font and CJK content are bound on first display");
                var history=Descendants(desk).OfType<CardConversation>().Single();
                desk.Refresh();Check(history.Transcript.Contains("繁體中文與 Ω。") && paint!=null && paint.Contains("繁體中文與 Ω。"),"first workbench paint has the final Unicode text");
                var startSize=desk.ClientSize;
                desk.ClientSize=new Size(510,430);Application.DoEvents();
                foreach(var strip in Descendants(desk).OfType<CommandStrip>().Where(c=>c.Visible))CommandCaptions(strip);
                desk.ClientSize=startSize;Application.DoEvents();
                if(shots!=null)SaveDialogShot(desk,shots,"QuotaDesk-2.27.0-first-paint");
                var input=(TextBox)desk.Controls.Find("GroupInput",true).Single();input.Text="繼續我的草稿";
                var pages=(SegmentedBar)desk.Controls.Find("GroupPages",true).Single();((SegmentedBar)desk.Controls.Find("WorkView",true).Single()).SelectedIndex=1;Application.DoEvents();
                var room=Descendants(desk).OfType<CrewRoom>().Single();
                InDialog<SeatAppearance>(()=>WorkSetting(desk,"CrewAppearance"),picker=>{
                    var modelSeat=(ComboBox)picker.Controls.Find("AppearanceSeat",true)[0];modelSeat.SelectedIndex=0;
                    ((Button)picker.Controls.Find("AvatarKnight",true)[0]).PerformClick();modelSeat.SelectedIndex=2;
                    ((Button)picker.Controls.Find("AvatarRobotExpressive",true)[0]).PerformClick();
                    Check(picker.Controls.Find("AppearanceChoices",true)[0].Controls.OfType<CastCard>().Count()==6 && picker.Avatar=="RobotExpressive","3D preview ready before applying character");
                    if(shots!=null)SaveDialogShot(picker,shots,"QuotaDesk-2.27.0-characters");
                    ((Button)picker.Controls.Find("ApplyAppearance",true)[0]).PerformClick();
                });
                var saved=director.Read(p);Check(saved.Next==2 && saved.Members[0].Avatar=="Knight" && saved.Members[2].Avatar=="RobotExpressive" && saved.Members[2].Role=="驗核者","appearance persists on one seat without resetting the step");
                var studio=Descendants(room).OfType<CrewScene>().Single();
                var key=typeof(CrewScene).GetMethod("OnKeyDown",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
                key.Invoke(studio,new object[]{new KeyEventArgs(Keys.B)});Check(room.Controls.Find("CrewDirective",true).Single().Focused,"the role team supervisor opens the visible instruction field");
                InDialog<DocumentReader>(()=>key.Invoke(studio,new object[]{new KeyEventArgs(Keys.G)}),sheet=>{
                    Check(sheet.Text=="會議議程" && Descendants(sheet).OfType<RichTextBox>().Any(box=>box.Text.Contains("驗核者") && box.Text.Contains("DeepSeek")),"the presentation screen exposes this project's real agenda");
                    sheet.Close();
                });
                var run=room.StartApproved(p);pages.SelectedIndex=1;pages.SelectedIndex=0;((SegmentedBar)desk.Controls.Find("WorkView",true).Single()).SelectedIndex=0;
                Until(()=>run.IsCompleted && history.Transcript.Contains("length"),"failure in a hidden scene reaches the same project conversation");
                Check(input.Text=="繼續我的草稿" && api.Requests.Count==1,"switching views preserves draft and one dispatched call");
                var failed=hub.Cards.Read(p,false).Turns.Last();Check(failed.FinishReason=="length" && failed.Phase.Contains("驗核者"),"actual platform reason saved against the correct turn");
                api.Reason="stop";
                InDialog<OutputLimit>(()=>((Button)desk.Controls.Find("FixTurn",true).Last()).PerformClick(),d=>{
                    ((NumericUpDown)d.Controls.Find("TurnTokens",true)[0]).Value=8400;
                    ((Button)d.Controls.Find("RetryLimit",true)[0]).PerformClick();
                });
                Until(()=>director.Read(p).Status=="已完成","exact failed verifier resumes and completes");
                Check(api.Requests.Count==2 && hub.Store.Get(p.Id).MaxOutput==8400 && RelayJson.Count(api.Requests.Last(),"max_tokens")==8400,"only one paid step resent with edited limit");
                desk.ShowHandoff();((Button)desk.Controls.Find("BackToWork",true).Single()).PerformClick();Check(input.Text=="繼續我的草稿","handoff is inspectable without dispatch or lost edits");
                var receipt=hub.Store.Reserve(p,p.Rates[0],"QuotaDesk","單模型工作",400,400);hub.Store.Finish(receipt,"待核對","本輪用量尚待官方確認");
                var other=hub.Store.Reserve(p,p.Rates[0],"另一來源","單模型工作",400,400);hub.Store.Finish(other,"待核對","尚待確認");
                var draft=RelayFiles.Copy(p,hub.Store,CancellationToken.None);
                var path=RelayFiles.At(draft.Folder,p.Files[0]);RelayFiles.Change(path,"本機成果已保留。");TaskCardDrafts.Recount(p,draft);draft.Verified=true;
                draft.Summary="核對月報";TaskCardDrafts.Install(p,hub,draft,null,Services.DeepSeek);
                Action ask=()=>WorkSetting(desk,"WorkDelete");
                InDialog<WorkRemoval>(ask,d=>{
                    var list=(ListBox)d.Controls.Find("RemovalItems",true)[0];
                    var resolve=(Button)d.Controls.Find("ResolveRemoval",true)[0];var remove=(Button)d.Controls.Find("ConfirmRemoval",true)[0];
                    Check(list.Items.Count==3 && !remove.Visible,"delete route identifies draft and both actual pending receipts");
                    if(shots!=null)SaveDialogShot(d,shots,"QuotaDesk-2.27.0-removal");
                    list.SelectedIndex=1;InDialog<ChargeReview>(resolve.PerformClick,charge=>{
                        ((TextBox)charge.Controls.Find("BilledAmount",true)[0]).Text="0.03";((Button)charge.Controls.Find("ConfirmCharge",true)[0]).PerformClick();
                    });
                    Check(list.Items.Count==2 && hub.Store.Entries(p.Job).Single(r=>r.Id==other.Id).Status=="待核對","reviewing one receipt leaves the other pending");
                    list.SelectedIndex=0;InDialog<RevisionReviewForm>(resolve.PerformClick,diff=>{
                        Check(diff.Text=="修訂草稿" && Descendants(diff).OfType<TextBox>().Any(t=>t.Text.Contains("本機成果已保留")),"direct draft diff shows local change");
                        Btn(diff,"套用到原專案").PerformClick();
                    });
                    list.SelectedIndex=0;InDialog<ChargeReview>(resolve.PerformClick,charge=>{
                        ((TextBox)charge.Controls.Find("BilledAmount",true)[0]).Text="0";((Button)charge.Controls.Find("ConfirmCharge",true)[0]).PerformClick();
                    });
                    Check(list.Items.Count==0 && remove.Visible && hub.Store.Get(p.Id)!=null,"resolution returns to the original explicit delete decision");
                    ((Button)d.Controls.Find("CancelRemoval",true)[0]).PerformClick();
                });
                Check(hub.Store.Get(p.Id)!=null && RelayFiles.Content(Path.Combine(p.Root,p.Files[0])).Contains("本機成果已保留"),"cancelling deletion keeps resolved project and saved file");
                InDialog<WorkRemoval>(ask,d=>((Button)d.Controls.Find("ConfirmRemoval",true)[0]).PerformClick());
                Check(hub.Store.Get(p.Id)==null && File.Exists(Path.Combine(p.Root,p.Files[0])),"confirmed removal deletes just the local work record");
                desk.Close();
            }
        }
    }
}
