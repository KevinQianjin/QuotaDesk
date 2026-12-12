using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class RelayProjectPicker : Form
    {
        private readonly RelayController hub;
        private readonly ListView list=new ListView {Name="ProjectList",View=View.Details,Dock=DockStyle.Fill,FullRowSelect=true,MultiSelect=false,HideSelection=false,ShowItemToolTips=true};
        private readonly CheckBox removed=new SettingsSwitch {Text=Loc.T("顯示已移除"),AccessibleName=Loc.T("顯示已移除的專案")};
        private readonly Button open,change;
        private readonly Label message=Ui.Label("",Ui.Small,Ui.Muted);
        internal string SelectedId;
        internal bool ChooseThread;

        internal RelayProjectPicker(RelayController controller,string current)
        {
            hub=controller;var grid=QuotaToolUi.Layout(this,Loc.T("工作專案"),new Size(710,420),42,-1,36,44);
            var header=Ui.Table(2,1);Ui.Col(header,-1);Ui.Col(header,152);Ui.Row(header,-1);
            header.Controls.Add(Ui.Label(Loc.T("選擇工作專案"),Ui.Heading,Ui.Ink),0,0);
            header.Controls.Add(Ui.Button(Loc.T("從 Codex 對話加入"),false,(s,e)=>{ChooseThread=true;DialogResult=DialogResult.OK;}),1,0);
            grid.Controls.Add(header,0,0);grid.Controls.Add(list,0,1);
            list.Columns.Add(Loc.T("專案"),185);list.Columns.Add(Loc.T("推薦理由"),135);list.Columns.Add(Loc.T("工作資料夾"),320);
            list.Resize+=(s,e)=>{int w=list.ClientSize.Width;if(w>200){list.Columns[0].Width=w*29/100;list.Columns[1].Width=w*25/100;list.Columns[2].Width=w*46/100-5;}};
            var status=Ui.Table(2,1);Ui.Col(status,-1);Ui.Col(status,155);Ui.Row(status,-1);
            status.Controls.Add(message,0,0);status.Controls.Add(removed,1,0);grid.Controls.Add(status,0,2);
            var actions=Ui.Table(4,1);Ui.Col(actions,-25);Ui.Col(actions,-25);Ui.Col(actions,-23);Ui.Col(actions,-27);Ui.Row(actions,-1);
            actions.Controls.Add(Ui.Button(Loc.T("新增資料夾…"),false,(s,e)=>Action(Add)),0,0);
            change=Ui.Button(Loc.T("移出清單"),false,(s,e)=>Action(Change));actions.Controls.Add(change,1,0);
            var cancel=Ui.Button(Loc.T("關閉"),false,(s,e)=>Close());actions.Controls.Add(cancel,2,0);CancelButton=cancel;
            open=Ui.Button(Loc.T("開啟專案"),true,(s,e)=>Action(Open));actions.Controls.Add(open,3,0);grid.Controls.Add(actions,0,3);
            list.SelectedIndexChanged+=(s,e)=>Buttons();list.DoubleClick+=(s,e)=>Action(Open);
            removed.CheckedChanged+=(s,e)=>LoadList(null);Shown+=(s,e)=>LoadList(current);
        }
        private RelayProject Pick {get{return list.SelectedItems.Count==0?null:(RelayProject)list.SelectedItems[0].Tag;}}
        private void Action(Action action){try{action();}catch(Exception ex){message.Text=Loc.Notice(ex.Message);}}
        private void Buttons(){open.Enabled=Pick!=null && !removed.Checked;change.Enabled=Pick!=null;change.Text=removed.Checked?Loc.T("加回清單"):Loc.T("移出清單");}
        private void LoadList(string prefer)
        {
            var rows=hub.Store.Listed(removed.Checked);list.Items.Clear();
            var duplicateNames=new HashSet<string>(rows.GroupBy(p=>p.Name??"",StringComparer.OrdinalIgnoreCase)
                .Where(g=>g.Select(p=>p.OriginalProvider).Distinct().Count()>1).Select(g=>g.Key),StringComparer.OrdinalIgnoreCase);
            foreach(var p in rows)
            {
                string why=removed.Checked?Loc.T("已移除"):p.Draft!=null?Loc.T("推薦 · 草稿待檢查"):p==rows[0] && p.LastOpened>0?Loc.T("推薦 · 最近開啟"):p==rows[0] && p.Updated>0?Loc.T("推薦 · 最近更新"):"";
                string title=p.Name??Loc.T("未命名專案");
                if(duplicateNames.Contains(p.Name??"") && !string.IsNullOrWhiteSpace(p.OriginalProvider))title+=" · "+p.OriginalProvider;
                list.Items.Add(new ListViewItem(new[]{title,why,p.Root}){Tag=p,ToolTipText=p.Root});
            }
            var selected=list.Items.Cast<ListViewItem>().FirstOrDefault(i=>((RelayProject)i.Tag).Id==prefer)??list.Items.Cast<ListViewItem>().FirstOrDefault();
            if(selected!=null){selected.Selected=true;selected.Focused=true;}
            message.Text=rows.Count==0?(removed.Checked?Loc.T("沒有已移除的專案。"):Loc.T("尚未加入專案。可新增資料夾，或從交接首頁選 Codex 對話。")):rows.Count+Loc.T(" 個專案");
            Buttons();
        }
        private void Add()
        {
            using(var f=new FolderBrowserDialog{Description=Loc.T("選擇專案資料夾")})
            {
                if(f.ShowDialog(this)!=DialogResult.OK)return;
                var p=hub.AddFolder(f.SelectedPath);removed.Checked=false;LoadList(p.Id);
            }
        }
        private void Change()
        {
            var p=Pick;if(p==null)return;
            if(!removed.Checked && MessageBox.Show(this,Loc.T("將「")+p.Name+Loc.T("」移出清單，並暫停這個專案的監看與付費？可從「顯示已移除」加回。"),Loc.T("移出專案"),MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
            hub.SetListed(p.Id,removed.Checked);LoadList(null);
        }
        private void Open()
        {
            var p=Pick;if(p==null || removed.Checked)return;
            hub.SelectListed(p.Id);SelectedId=p.Id;DialogResult=DialogResult.OK;
        }
    }

    internal sealed partial class RelayWorkbench
    {
        private void Projects()
        {
            if(reading)return;
            using(var f=new RelayProjectPicker(hub,id))
            {
                f.ShowDialog(this);
                if(f.ChooseThread){Link(true);return;}
                Reload(f.SelectedId??id);
            }
        }
    }
}
