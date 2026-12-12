using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class RelayThreadPicker : Form
    {
        private readonly RelayController hub;
        private readonly TextBox search=new TextBox{Dock=DockStyle.Fill,AccessibleName=Loc.T("搜尋對話標題")};
        private readonly ListView list=new ListView {Name="CodexThreads",Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,
            MultiSelect=false,HideSelection=false,ShowItemToolTips=true};
        private readonly Button more,choose;
        private readonly Label info=Ui.Label("",Ui.Small,Ui.Muted);
        private CancellationTokenSource request;
        private string cursor,query;
        private readonly HashSet<string> shown=new HashSet<string>();
        internal RelayThread Selected;
        internal RelayThreadPicker(RelayController controller)
        {
            hub=controller;
            var g=QuotaToolUi.Layout(this,Loc.T("選 Codex 對話"),new Size(720,450),42,-1,34,44);
            FormBorderStyle=FormBorderStyle.Sizable;
            var bar=Ui.Table(2,1);Ui.Col(bar,-1);Ui.Col(bar,90);Ui.Row(bar,-1);
            bar.Controls.Add(search,0,0);bar.Controls.Add(Ui.Button(Loc.T("搜尋"),false,(s,e)=>LoadPage(false)),1,0);g.Controls.Add(bar,0,0);
            list.Columns.Add(Loc.T("對話"),260);list.Columns.Add(Loc.T("工作資料夾"),260);list.Columns.Add(Loc.T("最近更新"),115);
            list.Resize+=(s,e)=>{var w=list.ClientSize.Width; if(w>200) {list.Columns[0].Width=(w-120)*46/100;list.Columns[1].Width=(w-120)*54/100;}};
            g.Controls.Add(list,0,1);g.Controls.Add(info,0,2);
            var bottom=Ui.Table(3,1);Ui.Col(bottom,-1);Ui.Col(bottom,100);Ui.Col(bottom,140);Ui.Row(bottom,-1);
            more=Ui.Button(Loc.T("顯示更多"),false,(s,e)=>LoadPage(true));more.Dock=DockStyle.Left;bottom.Controls.Add(more,0,0);
            var cancel=Ui.Button(Loc.T("取消"),false,(s,e)=>Close());bottom.Controls.Add(cancel,1,0);CancelButton=cancel;
            choose=Ui.Button(Loc.T("選這段對話"),true,(s,e)=>Pick());choose.Name="ChooseThread";choose.Enabled=false;bottom.Controls.Add(choose,2,0);
            g.Controls.Add(bottom,0,3);
            search.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;LoadPage(false);}};
            list.SelectedIndexChanged+=(s,e)=>choose.Enabled=list.SelectedItems.Count==1;
            list.DoubleClick+=(s,e)=>Pick();list.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter)Pick();};
            Shown+=(s,e)=>LoadPage(false);
        }
        private void Pick()
        {
            if(list.SelectedItems.Count!=1)return;
            Selected=(RelayThread)list.SelectedItems[0].Tag;DialogResult=DialogResult.OK;
        }
        private async void LoadPage(bool append)
        {
            if(append && string.IsNullOrEmpty(cursor))return;
            if(request!=null)request.Cancel();
            var current=new CancellationTokenSource();request=current;
            if(!append){cursor=null;query=search.Text;list.Items.Clear();shown.Clear();}
            string next=cursor, term=query;
            more.Enabled=false;info.Text=Loc.T("正在讀取這個 Codex 帳戶的對話…");
            try
            {
                var page=await Task.Run(()=>hub.Browse(next,term,current.Token),current.Token);
                if(IsDisposed || current!=request || current.IsCancellationRequested)return;
                list.BeginUpdate();
                try
                {
                    foreach(var t in page.Threads.Where(t=>shown.Add(t.Id)))
                    {
                        string when=t.UpdatedSeconds>0 && t.UpdatedSeconds<253402300800L?DateTimeOffset.FromUnixTimeSeconds(t.UpdatedSeconds).LocalDateTime.ToString("MM/dd HH:mm"):"";
                        list.Items.Add(new ListViewItem(new[]{string.IsNullOrWhiteSpace(t.Title)?Loc.T("未命名對話"):t.Title,t.Directory,when}){Tag=t,ToolTipText=t.Title+"\n"+t.Directory});
                    }
                }
                finally{list.EndUpdate();}
                cursor=page.Next==next?null:page.Next;more.Enabled=!string.IsNullOrEmpty(cursor);
                info.Text=list.Items.Count==0?Loc.T("找不到對話。請確認 Windows 的 Codex 已登入同一帳戶，或在進階設定貼上本機對話連結。"):Loc.T("選擇你要繼續的那段對話。");
            }
            catch(Exception ex){if(!IsDisposed && current==request && !current.IsCancellationRequested)info.Text=Loc.Notice(ex.Message);}
            finally{if(request==current)request=null;current.Dispose();}
        }
        protected override void Dispose(bool disposing){if(disposing && request!=null)request.Cancel();base.Dispose(disposing);}
    }
}
