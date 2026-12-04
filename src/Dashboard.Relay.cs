using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed partial class Dashboard
    {
        private RelayController relay;
        private readonly Timer relayTimer=new Timer { Interval=6500 };
        private RelayWorkbench workbench;
        private bool relayBalloon;
        private GroupWorkspace studio;
        private CrewRoom crewRoom;
        private void OpenCrew(string projectId=null,string pending=null)
        {
            if(!writable || closing)return;
            try{LoadRelay();if(crewRoom==null || crewRoom.IsDisposed)crewRoom=new CrewRoom(relay,(project,path)=>{OpenStudio();if(studio!=null)studio.EditProjectDocument(project,path);},CurrentDisplay().MotionEnabled && Ui.AllowsMotion());
                if(!crewRoom.Visible)crewRoom.Show(this);if(crewRoom.WindowState==FormWindowState.Minimized)crewRoom.WindowState=FormWindowState.Normal;if(projectId!=null)crewRoom.OpenPendingSeat(projectId,pending);crewRoom.Activate();}
            catch(Exception ex){MessageBox.Show(this,ex.Message,"協作指揮室");}
        }
        private void OpenStudio()
        {
            if(!writable || closing)return;
            try
            {
                LoadRelay();
                if(studio==null || studio.IsDisposed)studio=new GroupWorkspace(relay,(service,owner)=>ManageKey(service==Services.Kimi?kimi:deep,owner),(project,turn)=>{
                    OpenRelay();if(workbench!=null && !workbench.IsDisposed)workbench.TakeGroupResult(project,turn);
                },OpenCrew);
                if(!studio.Visible)studio.Show(this);
                if(studio.WindowState==FormWindowState.Minimized)studio.WindowState=FormWindowState.Normal;
                studio.Activate();
            }
            catch(Exception ex){MessageBox.Show(this,ex.Message,"多模型工作區");}
        }
        internal Action PendingLocalReset;

        private DateTime? ConfirmedEmpty(string service)
        {
            ManualSnapshot sample;
            if(service==Services.Codex && (journal!=null || data.CodexAccountReport)) sample=data.CodexSample;
            else if(service==Services.Antigravity && agConnection!=null) sample=agSample;
            else return null;
            if(sample==null || sample.Rows==null)return null;
            var windows=sample.Rows.Where(r=>r.Unit=="%").ToList();
            bool empty=windows.Count>0 && (service==Services.Antigravity?
                windows.All(r=>r.Amount==0 && !(r.ResetUtc<=DateTime.UtcNow)):
                windows.Any(r=>r.Amount==0 && !(r.ResetUtc<=DateTime.UtcNow)));
            return empty?(DateTime?)sample.RecordedUtc:null;
        }
        private void LoadRelay()
        {
            if(relay!=null || !writable)return;
            relay=new RelayController(store.Sidecar("workspace"),s=>s==Services.Kimi?kimi.Vault.Read():deep.Vault.Read(),
                ()=>CodexAccountUsage.FindCli(data.CodexCliPath),
                ()=>string.IsNullOrEmpty(data.CodexFolder)?null:Path.GetDirectoryName(data.CodexFolder),ConfirmedEmpty,null,store,antigravity);
            relay.DataFiles.ForgetConnections=()=>{deep.Vault.Remove();kimi.Vault.Remove();};
            relay.CloseForReset=erase=>{
                relay.PrepareReset();PendingLocalReset=erase;closing=true;relayTimer.Stop();lifetime.Cancel();
                BeginInvoke((Action)Close);
            };
            relay.Store.Balance(Services.Kimi,data.Kimi); relay.Store.Balance(Services.DeepSeek,data.DeepSeek);
            relay.Notice+=message=>{
                if(closing || IsDisposed || !IsHandleCreated)return;
                BeginInvoke((Action)(()=>{ if(!closing) { relayBalloon=true;tray.ShowBalloonTip(4200,"目前工作",message,ToolTipIcon.Info); } }));
            };
            relayTimer.Tick+=(s,e)=>{ if(!closing && relay!=null)relay.Tick(); };
            relayTimer.Start();
        }
        private void OpenRelay()
        {
            if(!writable || closing)return;
            try
            {
                LoadRelay();
                var settings=Application.OpenForms.OfType<DisplayForm>().FirstOrDefault(f=>f.Visible);
                if(settings!=null) { using(var dialog=new RelayWorkbench(relay,(service,owner)=>ManageKey(service==Services.Kimi?kimi:deep,owner))) dialog.ShowDialog(settings); return; }
                if(workbench==null || workbench.IsDisposed) workbench=new RelayWorkbench(relay,(service,owner)=>ManageKey(service==Services.Kimi?kimi:deep,owner));
                if(!workbench.Visible) workbench.Show(this);
                if(workbench.WindowState==FormWindowState.Minimized)workbench.WindowState=FormWindowState.Normal;
                workbench.Activate();
            }
            catch(Exception ex) { MessageBox.Show(this,ex.Message,"目前工作"); }
        }
    }
}
