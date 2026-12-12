using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed partial class MemoryForm : Form
    {
        private readonly RelayController hub;
        private readonly RelayProject project;
        private TaskCardRecord data;
        private PersonalBook personal;
        private string slot;
        private readonly SegmentedBar pages=new SegmentedBar("MemoryPages","專案","角色","文件","經驗","個人偏好");
        private readonly TextBox search=new TextBox{Name="FindMemory",AccessibleName="搜尋記憶",BorderStyle=BorderStyle.None,Dock=DockStyle.Fill};
        private readonly ListBox list=new ListBox{Name="BookEntries",Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,IntegralHeight=false,DrawMode=DrawMode.OwnerDrawFixed};
        private readonly RichTextBox reader=Reader("MemoryDetails");
        private readonly Label detail=Ui.Label("",Ui.Small,Ui.Muted),heading=Ui.Label("",Ui.Bold,Ui.Ink);
        private readonly SettingsChoice mode=Choice("MemoryMode","專案隔離","智慧記憶（推薦）","無記憶對話…","進階自訂…");
        private readonly Button source,edit,more,add;
        private bool loading;
        private int Page {get{return pages.SelectedIndex;}}
        private MemoryItem Selection {get{return list.SelectedItem as MemoryItem;}}
        private static RichTextBox Reader(string name)
        {return new RichTextBox{Name=name,ReadOnly=true,DetectUrls=false,Dock=DockStyle.Fill,Font=Ui.Body,BackColor=Ui.Card,ForeColor=Ui.Ink,BorderStyle=BorderStyle.None};}
        private static Surface Pad(int pad=16)
        {return new Surface{Padding=new Padding(pad),CornerRadius=16,Margin=new Padding(3,6,3,6)};}
        private static Button ActionButton(string name,string caption,Action action,bool primary=false)
        {return WorkspaceFileUi.Button(name,caption,primary,()=>{try{action();}catch(Exception e){MessageBox.Show(RelayFiles.Scrub(e.Message),"記憶中心");}});}
        internal static string Ask(IWin32Window owner,string title,string label,string original,int max)
        {
            using(var dialog=new Form()){
                var grid=QuotaToolUi.Layout(dialog,title,new Size(528,302),63,-1,52);
                var value=new TextBox{Multiline=true,MaxLength=max,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical,Text=original,Name="MemoryValue",Font=Ui.Body};
                grid.Controls.Add(Ui.Label(label,Ui.Body,Ui.Ink),0,0);
                grid.Controls.Add(value,0,1);var strip=new CommandStrip();grid.Controls.Add(strip,0,2);
                strip.Add(ActionButton("CancelMemory","取消",dialog.Close));
                strip.Add(ActionButton("ApplyMemory","儲存",()=>{if(RelayFiles.HasCredential(value.Text))throw new RelayRefused("內容含疑似金鑰，請移除後再儲存。");dialog.DialogResult=DialogResult.OK;},true),80,false,true);
                if(dialog.ShowDialog(owner)!=DialogResult.OK)return null;
                return value.Text.Trim();
            }
        }
        internal MemoryForm(RelayController owner,RelayProject p,string filter)
        {
            hub=owner;project=p;slot=filter;Name="MemoryCenter";
            var grid=QuotaToolUi.Layout(this,"記憶中心",new Size(906,637),52,50,54,-1,39,52);
            FormBorderStyle=FormBorderStyle.Sizable;MinimumSize=new Size(715,506);
            var top=new CommandStrip();grid.Controls.Add(top,0,0);
            top.Add(Ui.Label("記憶中心",Ui.Heading,Ui.Ink),130,true);
            top.Add(ActionButton("DigestNow","AI 整理",Digest));
            top.Add(ActionButton("Privacy","對話與隱私",()=>{Privacy(this,hub,project);Reload();}));

            grid.Controls.Add(pages,0,1);
            var filters=Ui.Table(3,1);Ui.Col(filters,64);Ui.Col(filters,-1);Ui.Col(filters,124);Ui.Row(filters,-1);
            filters.Controls.Add(Ui.Label("搜尋",Ui.Small,Ui.Muted),0,0);
            var well=Pad(9);well.Controls.Add(search);search.BackColor=Ui.Card;search.ForeColor=Ui.Ink;filters.Controls.Add(well,1,0);
            add=ActionButton("AddMemory","新增記憶",()=>Edit(true),true);add.Dock=DockStyle.Fill;filters.Controls.Add(add,2,0);grid.Controls.Add(filters,0,2);
            var split=Ui.Table(2,1);Ui.Col(split,-40);Ui.Col(split,-60);Ui.Row(split,-1);grid.Controls.Add(split,0,3);
            var left=Pad(10);var right=Pad();split.Controls.Add(left,0,0);split.Controls.Add(right,1,0);
            list.BackColor=Ui.Card;list.ForeColor=Ui.Ink;list.ItemHeight=Ui.Body.Height+Ui.Small.Height+23;
            list.DrawItem+=Draw;left.Controls.Add(list);
            var body=Ui.Table(1,3);Ui.Col(body,-1);Ui.Row(body,42);Ui.Row(body,-1);Ui.Row(body,51);
            right.Controls.Add(body);body.Controls.Add(heading,0,0);body.Controls.Add(reader,0,1);
            var actions=new CommandStrip();body.Controls.Add(actions,0,2);
            source=ActionButton("MemorySource","查看來源",Source);actions.Add(source);
            edit=ActionButton("EditMemory","編輯",()=>Edit(false));actions.Add(edit);
            more=ActionButton("MemoryMore","更多 ▾",MenuForItem);actions.Add(more);
            actions.MetricsChanged+=()=>{if(actions.IsHandleCreated)body.RowStyles[2].Height=actions.RequiredHeight(actions.Width)+6;};
            detail.AutoEllipsis=true;grid.Controls.Add(detail,0,4);
            var foot=new CommandStrip();grid.Controls.Add(foot,0,5);mode.AccessibleName="記憶模式";foot.Add(mode,188,true);
            foot.Add(ActionButton("ManageMemory","清除專案記憶…",Manage));
            foot.Add(ActionButton("SaveMemory","完成",Close,true),76,false,true);
            Action fit=()=>{
                if(!Visible || !IsHandleCreated || top.Width<=1 || foot.Width<=1)return;
                grid.RowStyles[0].Height=top.RequiredHeight(top.Width)+6;
                grid.RowStyles[5].Height=foot.RequiredHeight(foot.Width)+6;
                if(actions.Width>1)body.RowStyles[2].Height=actions.RequiredHeight(actions.Width)+6;
            };
            Shown+=(s,e)=>fit();grid.SizeChanged+=(s,e)=>fit();
            mode.SelectedIndexChanged+=(s,e)=>{
                if(loading)return;
                try{
                    if(mode.SelectedIndex==2){
                        Reload();
                        using(var sheet=new PrivateDiscussion(hub,project))sheet.ShowDialog(this);
                        return;
                    }
                    if(mode.SelectedIndex==3){Privacy(this,hub,project);Reload();return;}
                    bool smart=mode.SelectedIndex==1;
                    if(smart && !Confirm("開啟後會在本機整理記憶，並在送出時附上這個專案與角色的相關非私人記憶。可先預覽共享內容。官方對話與付費 AI 整理設定不變。")){Reload();return;}
                    UpdateBook(b=>{
                        b.Share=smart;
                        if(smart)b.Capture=true;
                        else {b.UsePersonal=false;b.Organizer=null;}
                        b.ForgetSession();
                    });
                }catch(Exception ex){MessageBox.Show(this,ex.Message);Reload();}
            };
            pages.Changed+=()=>{if(!loading){slot=null;search.Clear();Apply();}};
            search.TextChanged+=(s,e)=>Apply();list.SelectedIndexChanged+=(s,e)=>ShowEntry();
            list.DoubleClick+=(s,e)=>{if(source.Enabled)source.PerformClick();};
            loading=true;pages.SelectedIndex=slot==null?0:1;Reload();
        }
        private void Draw(object sender,DrawItemEventArgs e)
        {
            if(e.Index<0 || e.Index>=list.Items.Count)return;
            var entry=(MemoryItem)list.Items[e.Index];var r=Rectangle.Inflate(e.Bounds,-2,-3);
            bool on=(e.State&DrawItemState.Selected)!=0;
            using(var paint=new SolidBrush(on?Ui.ColorPair(0xE4EEFC,0x273F5B):Ui.Card))
            using(var path=Ui.Rounded(r,11))e.Graphics.FillPath(paint,path);
            var flags=TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(e.Graphics,(entry.Pinned?"★  ":"")+entry.Kind+(entry.Private?"   ·   私人":""),Ui.Bold,new Rectangle(r.X+9,r.Y+5,r.Width-17,Ui.Bold.Height+1),on?Ui.Pine:Ui.Ink,flags);
            TextRenderer.DrawText(e.Graphics,entry.Text.Replace("\n"," ").Replace("\r"," "),Ui.Small,new Rectangle(r.X+9,r.Y+8+Ui.Body.Height,r.Width-17,Ui.Small.Height+2),Ui.Muted,flags);
        }
        private void Reload()
        {
            loading=true;data=hub.Cards.Read(project,false);personal=PersonalBook.Read(hub.Store);
            var b=data.Journal;
            mode.SelectedIndex=b.UsePersonal || b.Share && !b.Capture || !b.Share && b.Organizer!=null?3:b.Share?1:0;loading=false;
            var focused=Selection;Apply();
            if(focused!=null){
                for(int i=0;i<list.Items.Count;i++)if(((MemoryItem)list.Items[i]).Id==focused.Id){list.SelectedIndex=i;break;}
            }
        }
        private void Apply()
        {
            if(loading || data==null)return;
            var b=data.Journal;var items=new List<MemoryItem>();
            if(Page==0){
                string overview="目標\n"+(string.IsNullOrWhiteSpace(b.Goal)?project.Name:b.Goal)+"\n\n下一步\n"+(string.IsNullOrWhiteSpace(b.Open)?"尚無待辦":b.Open)+
                    "\n\n最新交付\n"+(string.IsNullOrEmpty(b.Artifact)?"尚未交付":b.Artifact)+"\n\n已確認的決策\n"+(string.IsNullOrEmpty(b.Decisions)?"尚未指定":b.Decisions)+
                    "\n\n工作偏好\n"+(string.IsNullOrEmpty(b.Preferences)?"沿用預設":b.Preferences);
                items.Add(new MemoryItem{Kind="工作進度",Id="overview",Text=overview,Source="本機進度與已確認設定"});
                items.AddRange(b.Entries.Where(m=>m.Kind!="文件" && m.Kind!="經驗" && m.Slot==null).OrderByDescending(m=>m.Pinned).ThenByDescending(m=>m.Time));
                if(!b.Entries.Any() && b.HiddenTurns.Count==0 && b.Notes.Count>0)items.Add(new MemoryItem{Id="legacy",Kind="舊版紀要",Private=true,Text=string.Join("\n\n",b.Notes.AsEnumerable().Reverse()),Source="升級前或輪替的本機紀要"});
            }
            if(Page==1)items.AddRange(b.Entries.Where(m=>m.Slot!=null && (slot==null || m.Slot==slot)).OrderByDescending(m=>m.Pinned).ThenByDescending(m=>m.Time));
            if(Page==2){
                var versions=new DocumentEditions(hub.Store,project).List();
                items.AddRange(versions.AsEnumerable().Reverse().Select(f=>new MemoryItem{Kind=f.Name,Time=f.At,Text=f.Author+" · "+f.Name+"\n\nSHA-256\n"+f.Hash,Turn=f.Turn,Source="文件版本"}));
                items.AddRange(b.Entries.Where(m=>m.Kind=="文件").Reverse());
            }
            if(Page==3){
                items.Add(new MemoryItem{Kind="模型表現",Text=b.Scores(hub.Store.Entries(project.Job)),Source="本機統計"});
                items.AddRange(b.Entries.Where(m=>m.Kind=="經驗").OrderByDescending(m=>m.Pinned).ThenByDescending(m=>m.Time));
            }
            if(Page==4)items.AddRange(personal.Items.OrderByDescending(m=>m.Pinned).ThenByDescending(m=>m.Time));
            string q=search.Text.Trim();
            list.BeginUpdate();list.Items.Clear();
            foreach(var m in items.Where(m=>(m.Kind+" "+m.Text+" "+m.Source).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0))list.Items.Add(m);
            if(list.Items.Count>0)list.SelectedIndex=0;list.EndUpdate();
            add.Enabled=Page!=2 && (Page!=1 || slot!=null || data.Crew!=null && data.Crew.Members.Any(m=>m.Slot!=null));
            add.Text=Page==4?"新增偏好":Page==1?"新增角色筆記":Page==3?"新增經驗":"新增記憶";
            detail.Text=project.Name+"   ·   "+b.Sharing+"   ·   "+(b.Capture?"自動整理":"停止新增記憶");
            ShowEntry();
        }
        private bool Editable(MemoryItem item){return item!=null && (data.Journal.Entries.Contains(item) || personal.Items.Contains(item));}
        private void ShowEntry()
        {
            var entry=Selection;
            source.Text=Page==2?"文件版本":"查看來源";
            source.Enabled=entry!=null && (Page==2 || entry.Turn!=null || entry.Evidence!=null);
            edit.Enabled=Editable(entry) || entry!=null && entry.Id=="overview";
            more.Enabled=Editable(entry);
            var member=entry==null || data.Crew==null || entry.Slot==null?null:data.Crew.Members.FirstOrDefault(m=>m.Slot==entry.Slot);
            heading.AutoEllipsis=true;
            heading.Text=entry==null?"尚無紀錄":entry.Kind+(member==null?"":"  ·  "+member.ToString())+(entry.Private?"   ·   僅限本機":"");
            reader.Text=entry==null?(Page==4?"只會收錄你親自確認的偏好。每個工作都能單獨決定是否使用。":Page==1?"在 3D 場景點選人物，可查看該成員的專屬筆記。":"這裡會列出相關紀錄。"):entry.Text+
                (entry.Source==null?"":"\n\n"+entry.Source)+(entry.Id=="overview"?"":"\n"+new DateTime(entry.Time,DateTimeKind.Utc).ToLocalTime().ToString("yyyy/MM/dd HH:mm"));
            reader.Select(0,0);reader.ScrollToCaret();
        }
        private void Source()
        {
            var m=Selection;if(m==null)return;
            if(Page==2){DocumentEditions.Show(this,hub,project,m.Turn,path=>Reload());return;}
            var t=data.Turns.FirstOrDefault(x=>x.Id==m.Turn);
            var text=t==null?m.Evidence??"原始對話已輪替或清除，仍保留這條記憶。":t.Message+"\n\n"+hub.Cards.FullReply(project,t);
            using(var doc=new DocumentReader("記憶來源",text,false,null,null))doc.ShowDialog(this);
        }
        private bool Confirm(string message){return MessageBox.Show(this,message,"記憶中心",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.OK;}
        private void UpdateBook(Action<WorkJournal> update)
        {
            lock(hub.Store.Gate){
                var p=hub.Store.Get(project.Id);if(p==null || p.Job!=project.Job || hub.Store.ResetPending)throw new RelayRefused("專案已改變。");
                var card=hub.Cards.Read(p,false);string old=card.Journal.Epoch;update(card.Journal);
                if(old!=card.Journal.Epoch)card.CodexThread=card.AgyThread=null;
                card.Journal.Bound();hub.Cards.Save(card);
            }
            Reload();
        }
        private void Edit(bool create)
        {
            var m=Selection;
            if(!create && m!=null && m.Id=="overview"){EditOverview();return;}
            if(!create && !Editable(m))return;
            bool global=Page==4;
            string destination=slot;
            if(create && Page==1 && destination==null){
                using(var picker=new Form()){
                    var table=QuotaToolUi.Layout(picker,"指定角色",new Size(414,178),39,46,54);
                    table.Controls.Add(Ui.Label("這則筆記要交給哪位成員？",Ui.Body,Ui.Ink),0,0);
                    var seats=data.Crew.Members.Where(x=>x.Slot!=null).ToArray();
                    var target=Choice("MemoryRole",seats.Select(x=>x.ToString()).ToArray());table.Controls.Add(target,0,1);
                    var strip=new CommandStrip();table.Controls.Add(strip,0,2);
                    strip.Add(ActionButton("CancelRole","取消",picker.Close));
                    strip.Add(ActionButton("PickRole","下一步",()=>picker.DialogResult=DialogResult.OK,true),85,false,true);
                    if(picker.ShowDialog(this)!=DialogResult.OK)return;
                    destination=seats[target.SelectedIndex].Slot;
                }
            }
            var text=Ask(this,global?"個人偏好":"工作記憶",global?"此偏好會保留在個人記憶，僅在你允許的工作中附上。":"儲存至此專案。新增記憶先設為私人，可從「更多」開放使用。",create?"":m.Text,1200);
            if(string.IsNullOrWhiteSpace(text))return;
            if(!create){ChangeItem(m,e=>e.Text=text,false);return;}
            var note=new MemoryItem{Text=text,Kind=global?"偏好":Page==3?"經驗":Page==1?"角色筆記":"主管筆記",Private=!global,Slot=destination,Source="主管確認"};
            if(global){PersonalBook.Change(hub.Store,p=>p.Items.Add(note));Reload();}
            else UpdateBook(b=>b.AddItem(note));
        }
        private void EditOverview()
        {
            var job=data.Journal;
            string prefs=Ask(this,"工作偏好","本專案的格式、語言與工作偏好",job.Preferences,700);if(prefs==null)return;
            string decisions=Ask(this,"已確認的決策","只記錄已確認的要求。取消會放棄本次修改。",job.Decisions,1200);if(decisions==null)return;
            UpdateBook(b=>{b.Preferences=prefs;b.Decisions=decisions;b.ForgetSession();});
        }
        private void ChangeItem(MemoryItem item,Action<MemoryItem> change,bool remove,bool hideSource=true)
        {
            Action<List<MemoryItem>> modify=items=>{
                var copy=items.Single(x=>x.Id==item.Id);
                if(remove)items.Remove(copy);else change(copy);
            };
            if(Page==4){PersonalBook.Change(hub.Store,p=>modify(p.Items));Reload();}
            else UpdateBook(b=>{
                modify(b.Entries);
                if(hideSource && (remove || !item.Private))b.HideSource(item.Turn);
                else if(hideSource)b.ForgetSession();
            });
        }
        private void MenuForItem()
        {
            var m=Selection;if(!Editable(m))return;
            var menu=new ContextMenuStrip();Ui.StyleMenu(menu);
            Action<string,Action> option=(text,action)=>menu.Items.Add(text,null,(s,e)=>{try{action();}catch(Exception ex){MessageBox.Show(this,ex.Message);}});
            option(m.Pinned?"取消固定":"固定記憶",()=>ChangeItem(m,item=>item.Pinned=!item.Pinned,false,false));
            option(m.Private?"允許用於後續工作":"設為私人",()=>ChangeItem(m,item=>item.Private=!item.Private,false));
            if(Page!=4)option("存為個人偏好…",()=>{
                string text=Ask(this,"跨專案偏好","確認後，允許使用個人偏好的專案都可引用此條。",m.Text,700);
                if(!string.IsNullOrWhiteSpace(text)){PersonalBook.Change(hub.Store,b=>b.Items.Add(new MemoryItem{Text=text,Kind="偏好",Source="主管確認",Pinned=true}));pages.SelectedIndex=4;Reload();}
            });
            option("忘記這一條…",()=>{if(Confirm("移除這條記憶？保留原始對話、文件與帳目，已送出的內容無法撤回。"))ChangeItem(m,null,true);});
            menu.Closed+=(s,e)=>{if(IsHandleCreated)BeginInvoke((Action)menu.Dispose);};
            menu.Show(more,new Point(0,more.Height));
        }
        private void Manage()
        {
            if(!Confirm("清除此專案的記憶、偏好、經驗統計和固定項目？對話與原始文件仍可查閱，先前對話不再自動附上。個人偏好不受影響。"))return;
            UpdateBook(b=>b.ClearLearned());
        }
    }
}
