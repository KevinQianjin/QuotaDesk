using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class CardConfirmDialog : Form { }
    internal sealed class CardVersionDialog : Form { }
    internal sealed partial class TaskCardView
    {
        private static TableLayoutPanel Columns(params int[] widths)
        {
            var row=Ui.Table(widths.Length,1);Ui.Row(row,-1);foreach(int w in widths)Ui.Col(row,w);return row;
        }
        private async Task<bool> ConfirmPreview(CardPreview view)
        {
            using(var form=new CardConfirmDialog())
            {
                form.Name="CardPreview";
                bool transfer=view.Source!=view.Request.Target;
                bool inline=FindForm()!=null && !FindForm().TopLevel;
                if(inline && !transfer && !view.Request.Edit && view.Fallback==null)return true;
                var decision=new TaskCompletionSource<bool>();
                string targetName=view.Request.Target;
                var grid=QuotaToolUi.Layout(form,transfer?Loc.T("確認交接"):Loc.T("確認下一步"),new Size(690,470),78,view.Fallback==null?0:38,-1,50);
                var header=new Surface{CornerRadius=22,Padding=new Padding(14,7,14,7)};
                var line=Columns(transfer?122:60,-1);
                var marks=transfer?Columns(-1,22,-1):Columns(-1);
                marks.Margin=new Padding(0,3,10,3);line.Controls.Add(marks,0,0);
                if(transfer)
                {
                    marks.Controls.Add(PreviewMark(view.Source),0,0);
                    var arrow=Ui.Label("→",Ui.Bold,Ui.Muted);arrow.TextAlign=ContentAlignment.MiddleCenter;marks.Controls.Add(arrow,1,0);
                }
                marks.Controls.Add(PreviewMark(targetName),transfer?2:0,0);
                var labels=Ui.Table(1,2);Ui.Col(labels,-1);Ui.Row(labels,-1);Ui.Row(labels,24);
                string direction=transfer?view.Source+"  →  "+targetName:Loc.T("繼續與 ")+targetName+Loc.T(" 對話");
                var title=Ui.Label(direction,Ui.Heading,Ui.Ink);title.Name="ConfirmDirection";labels.Controls.Add(title,0,0);
                string account=view.Rate==null?CardModels.Label(view.Request.Model)+Loc.T(" · CLI 帳戶額度"):view.Rate.Model+Loc.T(" · 預算提醒額 ")+view.Project.Budget.ToString("0.00")+" "+view.Project.Currency;
                labels.Controls.Add(Ui.Label((view.Request.Edit?Loc.T("修改草稿"):Loc.T("問一句"))+"　·　"+account+CardModels.EffortLabel(view.Request.Effort),Ui.Small,Ui.Muted),0,1);
                line.Controls.Add(labels,1,0);header.Controls.Add(line);grid.Controls.Add(header,0,0);

                if(view.Fallback!=null)
                {
                    string backup=Loc.T("額度耗盡時可再轉給 ")+view.Fallback+Loc.T(" 一次");
                    if(view.Fallback==Services.DeepSeek)backup+=" · "+CardModels.Rate(view.Project,Services.DeepSeek,null).Model+Loc.T(" · 預算提醒額 ")+view.Project.Budget.ToString("0.00")+" "+view.Project.Currency;
                    if(view.Fallback!=Services.DeepSeek)backup+=Loc.T(" · 沿用 CLI 預設");
                    var notice=Ui.Label(backup,Ui.Bold,Ui.Warning);notice.Name="PreviewFallback";grid.Controls.Add(notice,0,1);
                }
                var pages=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0,6,0,3),BackColor=Ui.Page};
                var panel=new Surface{CornerRadius=22,Padding=new Padding(22,16,19,11)};
                var summary=new CardTransferSummary(view);var raw=Reader("CardDoc");
                panel.Controls.Add(raw);pages.Controls.Add(panel);pages.Controls.Add(summary);
                panel.Visible=false;summary.BringToFront();grid.Controls.Add(pages,0,2);
                form.Load+=(s,e)=>{
                    raw.BackColor=Ui.Card;raw.ForeColor=Ui.Ink;
                    WriteSection(raw,Loc.T("對話與隱私"),Loc.Sharing(view.Policy));
                    WriteSection(raw,Loc.T("傳送原文"),view.Body);
                    WriteSection(raw,Loc.T("模型指示"),view.Instruction);
                    WriteSection(raw,Loc.T("本輪型號"),(view.Rate==null?CardModels.Label(view.Request.Model):view.Rate.Model)+CardModels.EffortLabel(view.Request.Effort));
                    if(view.Session!=null)WriteSection(raw,Loc.T("接手對話識別碼"),view.Session);
                    if(view.FallbackSession!=null)WriteSection(raw,Loc.T("備用對話識別碼"),view.FallbackSession);
                    raw.Select(0,0);raw.ScrollToCaret();
                };

                var buttons=new CommandStrip();Button detail=null;
                detail=MakeButton(Loc.T("查看傳送詳情"),"CardPreviewDetails",()=>{
                    bool show=!panel.Visible;summary.Visible=!show;panel.Visible=show;
                    if(show)panel.BringToFront();else summary.BringToFront();detail.Text=show?Loc.T("返回摘要"):Loc.T("查看傳送詳情");
                });
                buttons.Add(detail);
                var back=MakeButton(Loc.T("返回"),"CardPreviewBack",()=>{if(inline)decision.TrySetResult(false);else form.Close();});form.CancelButton=back;buttons.Add(back,0,false,true);
                var ok=MakeButton(targetName==Services.DeepSeek?Loc.T("付費送給 DeepSeek"):Loc.T("送給 ")+targetName,"ConfirmCardTurn",()=>{if(inline)decision.TrySetResult(true);else form.DialogResult=DialogResult.OK;},true);
                ((SoftButton)ok).Pill=true;buttons.Add(ok);grid.Controls.Add(buttons,0,3);
                Action fit=()=>{if(form.IsHandleCreated)grid.RowStyles[3].Height=buttons.RequiredHeight(Math.Max(1,grid.Width-grid.Padding.Horizontal))+6;};
                form.VisibleChanged+=(s,e)=>fit();grid.SizeChanged+=(s,e)=>fit();
                if(!inline)return form.ShowDialog(this)==DialogResult.OK;
                form.TopLevel=false;form.FormBorderStyle=FormBorderStyle.None;form.MinimumSize=Size.Empty;form.Dock=DockStyle.Fill;
                form.FormClosed+=(s,e)=>decision.TrySetResult(false);
                form.VisibleChanged+=(s,e)=>{if(!form.Visible)decision.TrySetResult(false);};
                Controls.Add(form);form.BringToFront();form.Show();return await decision.Task;
            }
        }
        private static PictureBox PreviewMark(string service)
        {
            return new PictureBox{Name="ConfirmLogo"+service,AccessibleName=service,Image=QuotaRing.Mark(service),Dock=DockStyle.Fill,
                SizeMode=PictureBoxSizeMode.Zoom,Padding=new Padding(3)};
        }
        private static void WriteSection(RichTextBox box,string title,string content)
        {
            box.Select(box.TextLength,0);box.SelectionFont=Ui.Bold;box.SelectionColor=Ui.Pine;box.AppendText(title+"\n");
            box.Select(box.TextLength,0);box.SelectionFont=Ui.Body;box.SelectionColor=Ui.Ink;box.AppendText(content+"\n\n");
        }
        private void Options()
        {
            var p=hub.Store.Get(projectId);var state=hub.Cards.Read(p);string owner=state.Owner;
            using(var form=new Form())
            {
                var grid=QuotaToolUi.Layout(form,Loc.T("接手設定"),new Size(655,420),47,61,42,60,42,-1,44);
                grid.Controls.Add(Ui.Label(Loc.T("目前由 ")+owner+Loc.T(" 處理"),Ui.Heading,Ui.Ink),0,0);
                grid.Controls.Add(Ui.Label(Loc.T("額度確定用完時，可將已選的工作檔、任務對話與最新草稿自動轉交一次。已綁定的外部工作會等原工具停筆。"),Ui.Body,Ui.Muted),0,1);
                var auto=Choice();auto.Name="CardAutoTarget";auto.Items.Add(Loc.T("關閉自動交接"));
                auto.Items.AddRange(TaskRoutes.From(owner).Where(x=>x!=owner).ToArray());
                string old=null;auto.SelectedIndex=state.AutoScope==TaskCardRecords.Scope(p) && state.AutoTo.TryGetValue(owner,out old)?Math.Max(0,auto.Items.IndexOf(old)):0;
                grid.Controls.Add(auto,0,2);
                grid.Controls.Add(Ui.Label(Loc.T(state.Journal.Policy)+Loc.T("。要續接 Codex，請先在工作台「記憶 → 對話與隱私」保留官方對話並附上近期對話。"),Ui.Body,Ui.Muted),0,3);
                var binding=Columns(132,-1,134);var provider=Choice();provider.Items.AddRange(new[]{Services.Codex,Services.Antigravity});
                var value=new TextBox{Dock=DockStyle.Top,Font=Ui.Body,Name="CardSessionId"};string first=null;
                provider.SelectedIndexChanged+=(s,e)=>{first=provider.SelectedItem as string==Services.Codex?state.CodexThread:state.AgyThread;value.Text=first??"";};
                provider.SelectedItem=target==Services.Antigravity?Services.Antigravity:Services.Codex;
                binding.Controls.Add(provider,0,0);binding.Controls.Add(value,1,0);
                var fresh=MakeButton(Loc.T("改用新對話"),"CardNewSession",()=>value.Clear());fresh.Enabled=value.TextLength>0;
                value.TextChanged+=(s,e)=>fresh.Enabled=value.TextLength>0;binding.Controls.Add(fresh,2,0);grid.Controls.Add(binding,0,4);
                var middle=Columns(230,-1);var feedback=Ui.Label(p.Files.Length+Loc.T(" 個工作檔　·　DeepSeek 預算提醒額 ")+p.Budget.ToString("0.00")+" "+p.Currency,Ui.Small,Ui.Muted);
                middle.Controls.Add(MakeButton(Loc.T("從指定對話帶入摘要…"),"ImportCardSummary",()=>{
                    try
                    {
                        var service=(string)provider.SelectedItem;
                        if(string.IsNullOrWhiteSpace(value.Text))throw new RelayRefused("請先貼上要帶入的本機 CLI 對話識別碼。");
                        string bound=RelayCodex.ThreadId(value.Text.Trim());
                        if(!string.Equals(first,bound,StringComparison.OrdinalIgnoreCase))hub.BindCardSession(p.Id,p.Job,service,bound);
                        ChooseTarget(service);kind.SelectedIndex=0;quote=summaryRef=null;
                        input.Text=Loc.T("請根據這段對話整理交接摘要，列出已完成的工作、變更過的檔案、尚待確認的事項與下一步。");
                        form.DialogResult=DialogResult.Retry;
                    }
                    catch(Exception ex){feedback.Text=Loc.Notice(ex.Message);}
                }),0,0);middle.Controls.Add(feedback,1,0);grid.Controls.Add(middle,0,5);
                var buttons=Columns(-1,110,130);buttons.Controls.Add(MakeButton(Loc.T("返回"),"CardOptionsBack",form.Close),1,0);
                buttons.Controls.Add(MakeButton(Loc.T("儲存"),"SaveCardOptions",()=>{
                    try
                    {
                        if(auto.SelectedIndex>0 && (old!=auto.SelectedItem as string || state.AutoScope!=TaskCardRecords.Scope(p) || (first??"")!=value.Text.Trim()))
                        {
                            string note=owner+"  →  "+auto.SelectedItem+Loc.T("\n\n工作目標\n")+p.Goal+Loc.T("\n\n可傳送的檔案\n")+string.Join("\n",p.Files)+
                                Loc.T("\n\n工作範圍內的新回覆、草稿和下一步可在額度耗盡時自動傳送一次。DeepSeek 的 API 預算提醒額為 ")+p.Budget.ToString("0.00")+" "+p.Currency+Loc.T("，CLI 使用自己的登入帳戶。");
                            if(MessageBox.Show(form,note,Loc.T("確認自動交接範圍"),MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
                        }
                        if((first??"")!=value.Text.Trim())hub.BindCardSession(p.Id,p.Job,(string)provider.SelectedItem,value.Text.Trim());
                        hub.CardOptions(p.Id,p.Job,owner,auto.SelectedIndex==0?null:auto.SelectedItem as string);
                        form.DialogResult=DialogResult.OK;
                    }
                    catch(Exception ex){feedback.Text=Loc.Notice(ex.Message);}
                },true),2,0);grid.Controls.Add(buttons,0,6);var decision=form.ShowDialog(this);RefreshState(true);
                if(decision==DialogResult.Retry)Submit();
            }
        }
        private sealed class VersionChoice
        {
            internal CardRevision Version;
            internal string Label,File;
            public override string ToString(){return Label;}
        }
        private static bool VersionText(CardRevision version,string rel,string hash,string original,out string value)
        {
            value=original;if(version==null)return true;
            if(version.Content.TryGetValue(rel,out value))return true;
            value=original;string basis;return version.Before.TryGetValue(rel,out basis) && basis==hash;
        }
        private void Versions(string preferred=null)
        {
            BrowseVersions(this,hub,hub.Store.Get(projectId),preferred,review);RefreshState(true);
        }
        internal static void BrowseVersions(IWin32Window owner,RelayController hub,RelayProject p,string preferred,Action review)
        {
            RelayDraft active=null;string activeId=null;
            var picks=new List<VersionChoice>{new VersionChoice{Label=Loc.T("目前專案檔案")}};
            bool reviewing=hub.BeginReview(p.Id);
            try
            {
                if(reviewing)
                {
                    active=TaskCardDrafts.Active(p,hub.Store);
                    if(active!=null)activeId=TaskCardDrafts.Capture(p,hub.Store,active,hub.Cards.Read(p).Owner).Id;
                }
                foreach(string f in TaskCardDrafts.Versions(p,hub.Store).AsEnumerable().Reverse())
                {
                    var v=TaskCardDrafts.Load(p,hub.Store,Path.GetFileName(f));
                    picks.Add(new VersionChoice{File=Path.GetFileName(f),Version=v,Label=Loc.T("版本 ")+picks.Count+"  ·  "+v.ToString()});
                }
            }
            finally{if(reviewing)hub.EndReview(p.Id);}
            using(var form=new CardVersionDialog())
            {
                var grid=QuotaToolUi.Layout(form,Loc.T("草稿版本與差異"),new Size(765,480),48,45,-1,47);
                grid.Controls.Add(Ui.Label(Loc.T("比較草稿版本"),Ui.Heading,Ui.Ink),0,0);
                var pair=Columns(-1,40,-1);var left=Choice();var right=Choice();right.Name="ComparedRevision";left.Items.AddRange(picks.ToArray());right.Items.AddRange(picks.ToArray());
                pair.Controls.Add(left,0,0);pair.Controls.Add(Ui.Label("→",Ui.Bold,Ui.Muted),1,0);pair.Controls.Add(right,2,0);grid.Controls.Add(pair,0,1);
                var body=Reader("CardVersionDiff");grid.Controls.Add(body,0,2);
                Action show=()=>
                {
                    var a=left.SelectedItem as VersionChoice;var b=right.SelectedItem as VersionChoice;if(a==null || b==null)return;
                    var changes=new List<string>();
                    foreach(string rel in p.Files)
                    {
                        string path=RelayFiles.At(p.Root,rel),hash=RelayFiles.Digest(path),original=RelayFiles.Content(path),x,y;
                        if(!VersionText(a.Version,rel,hash,original,out x) || !VersionText(b.Version,rel,hash,original,out y))
                        {changes.Add(rel+Loc.T("\n原檔版本已變更，沒有足夠內容還原這段差異。"));continue;}
                        if(x!=y)changes.Add(rel+"\n"+FlowChange.Capture(rel,x,y,12000).Difference);
                    }
                    body.Text=changes.Count>0?string.Join("\n\n",changes):picks.Count==1?"這項工作目前沒有修訂版本。":Loc.T("選取的版本內容相同。");
                    int offset=0;foreach(var line in body.Text.Split('\n'))
                    {if(line.StartsWith("+") || line.StartsWith("-")){body.Select(offset,line.Length);body.SelectionColor=line[0]=='+'?Ui.ColorPair(0x19694F,0x8CDAB8):Ui.Error;}offset+=line.Length+1;}
                    body.Select(0,0);
                };
                Action update=()=>{try{show();}catch(Exception ex){body.Text=Loc.Notice(ex.Message);}};
                left.SelectedIndexChanged+=(s,e)=>update();right.SelectedIndexChanged+=(s,e)=>update();
                int selected=picks.Count-1;
                if(preferred!=null)
                {
                    string id=preferred.Length==0?activeId:preferred;
                    selected=picks.FindIndex(x=>x.Version!=null && x.Version.Id==id);
                    if(selected<0)throw new RelayRefused("這份草稿已不在保留的版本中，可從「更多」查看其他版本。");
                }
                left.SelectedIndex=Math.Max(0,selected-1);right.SelectedIndex=selected;
                var actions=Columns(-1,160,155);actions.Controls.Add(MakeButton(Loc.T("返回"),"CardVersionsBack",form.Close),0,0);
                var choose=MakeButton(Loc.T("選為目前草稿"),"SelectCardVersion",()=>{
                    try{var pick=(VersionChoice)right.SelectedItem;if(pick.File==null)return;hub.SelectCardVersion(p.Id,p.Job,pick.File);form.Close();}
                    catch(Exception ex){body.Text=Loc.Notice(ex.Message);}
                });choose.Enabled=picks.Count>1 && !hub.Busy(p.Id);actions.Controls.Add(choose,1,0);
                var apply=MakeButton(Loc.T("檢查並套用…"),"ReviewCurrentVersion",()=>{form.DialogResult=DialogResult.Yes;},true);Action updateApply=()=>{var item=right.SelectedItem as VersionChoice;apply.Enabled=activeId!=null && item!=null && item.Version!=null && item.Version.Id==activeId && !hub.Busy(p.Id);};
                right.SelectedIndexChanged+=(s,e)=>updateApply();updateApply();
                actions.Controls.Add(apply,2,0);grid.Controls.Add(actions,0,3);
                if(form.ShowDialog(owner)==DialogResult.Yes)review();
            }
        }
    }
}
