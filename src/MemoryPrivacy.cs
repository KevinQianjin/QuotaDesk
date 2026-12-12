using System;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed partial class MemoryForm
    {
        internal static SettingsChoice Choice(string name,params string[] labels)
        {
            var field=new SettingsChoice{Name=name,Dock=DockStyle.None,Anchor=AnchorStyles.Left|AnchorStyles.Right};
            field.Items.AddRange(labels.Cast<object>().ToArray());field.SelectedIndex=0;return field;
        }
        private static CheckBox Flag(string name,string title,bool value)
        {return new CheckBox{Name=name,Text=title,Checked=value,AutoSize=true,Anchor=AnchorStyles.Left};}
        internal static void Privacy(IWin32Window owner,RelayController hub,RelayProject p)
        {
            var journal=hub.Cards.Read(p,false).Journal;
            using(var form=new Form()){
                form.Name="PrivacySheet";
                var layout=QuotaToolUi.Layout(form,Loc.T("對話與隱私"),new Size(730,687),46,-1,52);
                form.MinimumSize=new Size(545,460);form.FormBorderStyle=FormBorderStyle.Sizable;
                layout.Controls.Add(Ui.Label(Loc.T("對話與隱私"),Ui.Heading,Ui.Ink),0,0);
                var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true};layout.Controls.Add(scroll,0,1);
                var inner=Ui.Table(1,13);Ui.Col(inner,-1);
                foreach(int h in new[]{42,46,35,35,35,35,35,46,46,46,38,60,5})Ui.Row(inner,h);
                var card=Pad();card.Dock=DockStyle.Top;card.Height=541;card.Controls.Add(inner);scroll.Controls.Add(card);
                var policy=Choice("NativePrivacy",Loc.T("優先使用臨時對話"),Loc.T("嚴格臨時模式"),Loc.T("保留官方對話"));
                policy.SelectedIndex=Math.Max(0,Math.Min(2,journal.Privacy));
                Action<int,string,Control> field=(index,label,c)=>{
                    var row=Ui.Table(2,1);Ui.Col(row,-36);Ui.Col(row,-64);Ui.Row(row,-1);
                    row.Controls.Add(Ui.Label(label,Ui.Bold,Ui.Ink),0,0);row.Controls.Add(c,1,0);inner.Controls.Add(row,0,index);
                };
                field(0,Loc.T("官方對話"),policy);
                var warning=Ui.Label("",Ui.Small,Ui.Muted);inner.Controls.Add(warning,0,1);
                var recent=Flag("IncludeRecent",Loc.T("附上本專案近期對話"),journal.Recent);
                var reuse=Flag("ReuseAgy",Loc.T("重用 Antigravity 同一角色的對話（含舊內容）"),journal.ReuseAgy);
                var use=Flag("UseProjectMemory",Loc.T("附上專案與該角色的相關記憶"),journal.Share);
                var personal=Flag("UsePersonal",Loc.T("允許附上我已確認的跨專案偏好"),journal.UsePersonal);
                var capture=Flag("CaptureMemory",Loc.T("自動整理本機記憶與經驗"),journal.Capture);
                var flags=new[]{recent,reuse,use,personal,capture};
                for(int i=0;i<flags.Length;i++)inner.Controls.Add(flags[i],0,i+2);
                var expiry=Choice("HistoryExpiry",Loc.T("依容量輪替"),Loc.T("重啟後清除已完成對話"),Loc.T("7 天"),Loc.T("30 天"),Loc.T("90 天"),Loc.T("365 天"));
                int[] days={0,0,7,30,90,365};
                expiry.SelectedIndex=journal.DiscardOnExit?1:Math.Max(0,Array.IndexOf(days,journal.Days));field(7,Loc.T("對話保留"),expiry);
                var limit=new NumericUpDown{Name="HistoryLimit",Minimum=1,Maximum=64,Value=Math.Max(1,Math.Min(64,journal.MaxMb)),Anchor=AnchorStyles.Left|AnchorStyles.Right};
                field(8,Loc.T("長回覆容量（MiB）"),limit);
                var organizer=Choice("DigestProvider",Loc.T("關閉"),Loc.T("Codex 臨時對話"),Loc.T("DeepSeek API（額外計費）"));
                organizer.SelectedIndex=journal.Organizer==Services.Codex?1:journal.Organizer==Services.DeepSeek?2:0;
                field(9,Loc.T("每 10 輪 AI 整理"),organizer);
                var defaults=Flag("PrivacyDefaults",Loc.T("新工作沿用官方模式、近期對話和本機整理設定"),false);
                inner.Controls.Add(defaults,0,10);
                inner.Controls.Add(Ui.Label(Loc.T("Windows 帳戶加密保護任務卡和記憶，另存文件、帳目及流程紀錄另行保留。無記憶對話可從記憶中心開啟。"),Ui.Small,Ui.Muted),0,11);
                Action refresh=()=>{
                    warning.Text=policy.SelectedIndex==2?Loc.T("允許官方保存對話與續接。API 仍會有用量紀錄。"):
                        policy.SelectedIndex==1?Loc.T("僅接受 Codex 已確認的臨時對話及 DeepSeek API。Antigravity 將停止送出。"):
                        Loc.T("Codex 須確認臨時模式才送出。Antigravity 仍可能在官方桌面留下記錄。");
                    reuse.Enabled=policy.SelectedIndex!=1 && recent.Checked;
                    organizer.Enabled=capture.Checked && use.Checked;
                };
                policy.SelectedIndexChanged+=(s,e)=>refresh();foreach(var v in flags)v.CheckedChanged+=(s,e)=>refresh();refresh();
                var buttons=new CommandStrip();layout.Controls.Add(buttons,0,2);
                buttons.Add(ActionButton("PrivacyCancel",Loc.T("取消"),form.Close));
                buttons.Add(ActionButton("PrivacySave",Loc.T("套用設定"),()=>{
                    string model=!organizer.Enabled || organizer.SelectedIndex==0?null:organizer.SelectedIndex==1?Services.Codex:Services.DeepSeek;
                    if(model!=null && model!=journal.Organizer && MessageBox.Show(form,Loc.T("每 10 輪可將最近 10 條非私人的專案紀要交由 ")+model+Loc.T(" 整理。會使用額度，DeepSeek 會額外計費。結果先設為私人。確認啟用？"),Loc.T("自動整理"),MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
                    if((expiry.SelectedIndex!=0 || limit.Value<journal.MaxMb) && (journal.Days!=days[expiry.SelectedIndex] || journal.DiscardOnExit!=(expiry.SelectedIndex==1) || journal.MaxMb>limit.Value) &&
                       MessageBox.Show(form,Loc.T("超出保留期限或容量的已完成對話可能被永久移除。確認變更？"),Loc.T("對話保留"),MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
                    lock(hub.Store.Gate){
                        var current=hub.Store.Get(p.Id);if(current==null || current.Job!=p.Job)throw new RelayRefused("工作已變更。");
                        var cardNow=hub.Cards.Read(p,false);var b=cardNow.Journal;
                        b.Privacy=policy.SelectedIndex;b.Recent=recent.Checked;b.Share=use.Checked;b.UsePersonal=personal.Checked;
                        b.Capture=capture.Checked;b.Organizer=model;b.Days=days[expiry.SelectedIndex];b.DiscardOnExit=expiry.SelectedIndex==1;b.MaxMb=(int)limit.Value;
                        b.ReuseAgy=reuse.Enabled && reuse.Checked;b.ForgetSession();
                        if(!b.Recent || b.Privacy!=WorkJournal.Keep){cardNow.AgyThread=null;cardNow.CodexThread=null;}
                        hub.Cards.Save(cardNow);
                        if(defaults.Checked)PersonalBook.Change(hub.Store,book=>{book.DefaultPrivacy=b.Privacy;book.DefaultCapture=b.Capture;book.DefaultRecent=b.Recent;});
                    }
                    form.DialogResult=DialogResult.OK;
                },true),85,false,true);
                form.ShowDialog(owner);
            }
        }
        private async void Digest()
        {
            string input=data.Journal.OrganizeInput();
            if(string.IsNullOrWhiteSpace(input)){MessageBox.Show(this,Loc.T("目前沒有可分享的紀要。私人記憶不會送出。"));return;}
            using(var preview=new Form()){
                var rows=QuotaToolUi.Layout(preview,Loc.T("核對要整理的記憶"),new Size(653,460),49,-1,52);
                var model=Choice("SummaryModel",Loc.T("Codex 臨時對話"),Loc.T("DeepSeek API（付費一次）"));rows.Controls.Add(model,0,0);
                var content=Reader("SummaryInput");content.Text=input;rows.Controls.Add(content,0,1);
                rows.Controls.Add(ActionButton("ConfirmDigest",Loc.T("確認傳送這些紀要"),()=>preview.DialogResult=DialogResult.OK,true),0,2);
                if(preview.ShowDialog(this)!=DialogResult.OK)return;
                var service=model.SelectedIndex==0?Services.Codex:Services.DeepSeek;
                try{
                    Enabled=false;
                    var result=await hub.IsolatedText(project,service,input,true,CancellationToken.None);
                    if(IsDisposed)return;
                    Enabled=true;string text=Ask(this,Loc.T("確認整理結果"),Loc.T("請核對後再保存。新記憶預設為私人。"),RelayJson.Short(result,1200),1200);
                    if(!string.IsNullOrWhiteSpace(text))UpdateBook(b=>b.AddItem(new MemoryItem{Kind="AI 整理",Text=text,Private=true,Source=service,Evidence=RelayJson.Short(input,1800)}));
                }catch(Exception e){if(!IsDisposed)MessageBox.Show(this,Loc.Notice(RelayFiles.Scrub(e.Message)));}
                finally{if(!IsDisposed)Enabled=true;}
            }
        }
    }

    internal sealed class PrivateDiscussion : Form
    {
        internal PrivateDiscussion(RelayController hub,RelayProject p)
        {
            var table=QuotaToolUi.Layout(this,Loc.T("無記憶對話"),new Size(716,560),44,62,-1,108,54);
            var model=MemoryForm.Choice("PrivateProvider",Loc.T("Codex 臨時對話"),Loc.T("DeepSeek API（付費）"));
            table.Controls.Add(model,0,0);
            table.Controls.Add(Ui.Label(Loc.T("只傳送下方問題，每次獨立。沒有專案檔案或先前內容。關閉後不保存問答，平台用量與必要帳目仍會保留。"),Ui.Small,Ui.Muted),0,1);
            var reply=new RichTextBox{ReadOnly=true,Dock=DockStyle.Fill,BackColor=Ui.Card,ForeColor=Ui.Ink,Font=Ui.Body,BorderStyle=BorderStyle.None,DetectUrls=false};
            var question=new TextBox{Multiline=true,MaxLength=6000,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,Name="PrivateQuestion"};
            table.Controls.Add(reply,0,2);table.Controls.Add(question,0,3);
            var send=WorkspaceFileUi.Button("PrivateSend",Loc.T("送出單次問題"),true,()=>{});
            var row=new CommandStrip();table.Controls.Add(row,0,4);row.Add(WorkspaceFileUi.Button("PrivateClose",Loc.T("結束並清除"),false,Close));row.Add(send,118,false,true);
            var cancel=new CancellationTokenSource();FormClosing+=(s,e)=>cancel.Cancel();
            send.Click+=async(s,e)=>{
                if(question.Text.Trim().Length==0)return;
                send.Enabled=false;question.Enabled=false;model.Enabled=false;reply.Text=Loc.T("等待回覆…");
                try{
                    string answer=await hub.IsolatedText(p,model.SelectedIndex==0?Services.Codex:Services.DeepSeek,question.Text.Trim(),false,cancel.Token);
                    if(!IsDisposed)reply.Text=ReplyDocument.Normalize(answer);
                }catch(Exception ex){if(!IsDisposed)reply.Text=Loc.Notice(RelayFiles.Scrub(ex.Message));}
                finally{if(!IsDisposed){send.Enabled=true;model.Enabled=true;question.Enabled=true;}}
            };
        }
    }
}
