using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class QuotaDataFilesForm : Form
    {
        private readonly RelayController hub;
        private readonly string project;
        private readonly ComboBox scope=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName=Loc.T("清理範圍")};
        private readonly ListView list=new ListView{Name="ProgramFiles",Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,VirtualMode=true,MultiSelect=false};
        private readonly Label total=Ui.Label("",Ui.Bold,Ui.Ink),help=Ui.Label("",Ui.Small,Ui.Muted);
        private readonly Button clear;
        private List<DataFile> rows=new List<DataFile>();
        private DataFilePlan plan;
        private int generation;
        private bool running;
        internal QuotaDataFilesForm(RelayController controller,string projectId,bool cleaning)
        {
            hub=controller;project=projectId;
            var grid=QuotaToolUi.Layout(this,Loc.T("QuotaDesk 程式檔案"),new Size(810,495),42,38,-1,52,44);
            scope.Items.AddRange(new[]{Loc.T("查看全部程式檔案"),Loc.T("清理暫存與已結束的工作"),Loc.T("清除目前專案的交接資料"),Loc.T("完整重設 QuotaDesk")});
            var bar=Ui.Table(2,1);Ui.Col(bar,-1);Ui.Col(bar,110);Ui.Row(bar,-1);bar.Controls.Add(scope,0,0);
            bar.Controls.Add(Ui.Button(Loc.T("重新整理"),false,(s,e)=>RefreshFiles()),1,0);
            grid.Controls.Add(bar,0,0);grid.Controls.Add(total,0,1);grid.Controls.Add(list,0,2);
            list.Columns.Add(Loc.T("用途"),116);list.Columns.Add(Loc.T("檔案"),186);list.Columns.Add(Loc.T("大小"),88);list.Columns.Add(Loc.T("完整位置"),350);
            list.RetrieveVirtualItem+=(s,e)=>{
                if(e.ItemIndex<0 || e.ItemIndex>=rows.Count){e.Item=new ListViewItem();return;}
                var row=rows[e.ItemIndex];e.Item=new ListViewItem(new[]{Loc.T(row.Kind),Path.GetFileName(row.Path),Bytes(row.Bytes),row.Path});
            };
            var buttons=Ui.Table(4,1);Ui.Col(buttons,-30);Ui.Col(buttons,-20);Ui.Col(buttons,-22);Ui.Col(buttons,-28);Ui.Row(buttons,-1);
            buttons.Controls.Add(Ui.Button(Loc.T("查看內容"),false,(s,e)=>ViewFile()),0,0);
            buttons.Controls.Add(Ui.Button(Loc.T("開啟位置"),false,(s,e)=>LocationOfFile()),1,0);
            list.DoubleClick+=(s,e)=>ViewFile();
            var close=Ui.Button(Loc.T("關閉"),false,(s,e)=>Close());buttons.Controls.Add(close,2,0);CancelButton=close;
            clear=Ui.Button(Loc.T("清理…"),true,(s,e)=>Clear());clear.Name="ClearProgramFiles";clear.Enabled=false;buttons.Controls.Add(clear,3,0);
            grid.Controls.Add(help,0,3);grid.Controls.Add(buttons,0,4);
            scope.SelectedIndex=cleaning?1:0;scope.SelectedIndexChanged+=(s,e)=>RefreshFiles();
            Shown+=(s,e)=>RefreshFiles();FormClosing+=(s,e)=>{if(running)e.Cancel=true;};
        }
        private static string Bytes(long size)
        {return size<1024?size+" B":size<1024*1024?(size/1024d).ToString("0.0")+" KB":(size/(1024d*1024)).ToString("0.0")+" MB";}
        private async void RefreshFiles()
        {
            if(running)return;
            int seq=++generation,index=scope.SelectedIndex;
            clear.Enabled=false;plan=null;list.VirtualListSize=0;rows.Clear();total.Text=Loc.T("正在讀取檔案清單…");
            try
            {
                var mode=index==1?DataScope.History:index==2?DataScope.Project:DataScope.Reset;
                var snapshot=await Task.Run(()=>hub.DataFiles.Plan(mode,project));
                if(IsDisposed || seq!=generation)return;
                plan=snapshot;rows=index==0?snapshot.Items.Values.OrderBy(x=>x.Kind).ThenBy(x=>x.Path).ToList():snapshot.Selected;
                list.VirtualListSize=rows.Count;list.Invalidate();
                total.Text=rows.Count+Loc.T(" 個檔案　·　")+Bytes(rows.Sum(x=>x.Bytes));
                if(index==2 && project!=null && hub.Store.Get(project)!=null)total.Text+="　·　"+hub.Store.Get(project).Name;
                help.Text=index==0?Loc.T("可查看程式資料與已登記的另存檔。舊版未登記的匯出檔需從原儲存位置管理。"):
                    index==1?Loc.T("清理已結束工作的帳目與閒置副本。目前使用的工作、草稿與額度設定會保留。"):
                    index==2?Loc.T("將清除本專案的交接紀錄、帳目、草稿和列出的另存檔，並暫停付費。專案資料夾保留。"):
                    Loc.T("將刪除清單中的檔案、專案及額度設定，移除 QuotaDesk 保存的金鑰與同步連線，然後關閉程式。原始專案和 Codex 對話保留。");
                clear.Visible=index!=0;clear.Text=index==3?Loc.T("重設並結束…"):Loc.T("清除這些檔案…");
                clear.Enabled=index==1?rows.Count>0:index==2?project!=null && snapshot.Job!=null:index==3 && hub.CloseForReset!=null;
                if(index==2 && snapshot.Job==null)help.Text=Loc.T("請先從「工作專案」選擇要清理的專案。");
                if(index!=0 && snapshot.Applying){clear.Enabled=false;help.Text=Loc.T("請先完成目前修訂的套用或還原。");}
            }
            catch(Exception ex){if(!IsDisposed && seq==generation){total.Text=Loc.T("無法完成清單");help.Text=Loc.Notice(ex.Message);}}
        }
        private void ViewFile()
        {
            if(list.SelectedIndices.Count!=1){help.Text=Loc.T("請先選擇清單中的一個檔案。");return;}
            var row=rows[list.SelectedIndices[0]];
            try
            {
                if(!QuotaDataFiles.Real(row.Path))throw new IOException("這個檔案的位置已改變，請重新整理。");
                string extension=Path.GetExtension(row.Path).ToLowerInvariant();
                string body=Loc.T("這是二進位或程式檔。可從「開啟位置」查看檔案資訊。");
                if(extension==".json" || extension==".receipt" || extension==".record" || extension==".md" || extension==".txt" || extension==".csv")
                {
                    using(var reader=new StreamReader(row.Path,new UTF8Encoding(false,true),true))
                    {
                        var buffer=new char[32768];int count=reader.ReadBlock(buffer,0,buffer.Length);
                        body=RelayFiles.Scrub(new string(buffer,0,count));
                        if(!reader.EndOfStream)body+=Environment.NewLine+Loc.T("（預覽前 32,768 字元）");
                    }
                }
                using(var dialog=new Form())
                {
                    var grid=QuotaToolUi.Layout(dialog,Path.GetFileName(row.Path),new Size(695,435),48,-1,40);
                    grid.Controls.Add(Ui.Label(Loc.T(row.Kind)+"　·　"+Bytes(row.Bytes)+Environment.NewLine+row.Path,Ui.Small,Ui.Muted),0,0);
                    grid.Controls.Add(new RichTextBox{Dock=DockStyle.Fill,ReadOnly=true,DetectUrls=false,Text=body},0,1);
                    grid.Controls.Add(QuotaToolUi.CloseButton(dialog),0,2);
                    dialog.ShowDialog(this);
                }
            }
            catch(DecoderFallbackException){help.Text=Loc.T("這個檔案的編碼無法預覽，可按「開啟位置」查看。");}
            catch(Exception ex){help.Text=Loc.Notice(ex.Message);}
        }
        private void LocationOfFile()
        {
            if(list.SelectedIndices.Count!=1){help.Text=Loc.T("請先選擇清單中的一個檔案。");return;}
            try
            {
                string folder=Path.GetDirectoryName(rows[list.SelectedIndices[0]].Path);
                if(Directory.Exists(folder))Process.Start(new ProcessStartInfo(folder){UseShellExecute=true});
            }
            catch(Exception ex){help.Text=Loc.Notice(ex.Message);}
        }
        private async void Clear()
        {
            var approved=plan;if(approved==null || running || scope.SelectedIndex==0)return;
            bool all=approved.Scope==DataScope.Reset;
            string title=all?Loc.T("完整重設 QuotaDesk"):Loc.T("清理程式檔案");
            string message=help.Text+Environment.NewLine+Environment.NewLine+total.Text+Environment.NewLine+Loc.T("確認永久清除？");
            if(MessageBox.Show(this,message,title,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            try
            {
                if(all)
                {
                    hub.CloseForReset(()=>hub.DataFiles.Clear(approved));DialogResult=DialogResult.OK;return;
                }
                running=true;scope.Enabled=clear.Enabled=false;
                await Task.Run(()=>hub.DataFiles.Clear(approved));
                if(!IsDisposed){running=false;scope.Enabled=true;scope.SelectedIndex=0;MessageBox.Show(this,Loc.T("已清理確認清單中的檔案。"),title);}
            }
            catch(Exception ex){if(!IsDisposed){help.Text=Loc.Notice(ex.Message);clear.Enabled=false;}}
            finally{running=false;if(!IsDisposed)scope.Enabled=true;}
        }
    }

    internal sealed partial class RelayWorkbench
    {
        private void DataFiles(bool cleaning)
        {
            if(reading)return;
            using(var form=new QuotaDataFilesForm(hub,id,cleaning))form.ShowDialog(this);
            if(!IsDisposed && !Disposing && !hub.Store.ResetPending)Reload(id);
        }
    }
}
