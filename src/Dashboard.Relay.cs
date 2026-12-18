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
        private bool relayBalloon;
        private GroupWorkspace studio;
        private void UpdateCoverage(object sender,EventArgs e)
        {
            if(closing || resourcesDisposed || IsDisposed || !IsHandleCreated)return;
            bool covered=studio!=null && !studio.IsDisposed && studio.Visible &&
                studio.WindowState!=FormWindowState.Minimized && studio.Bounds.Contains(RectangleToScreen(ClientRectangle));
            overview.SetCovered(covered);
        }
        private void OpenStudio(){OpenDesk(false);}
        private void OpenRelay(){OpenDesk(true);}
        private void OpenDesk(bool handoff)
        {
            if(!writable || closing)return;
            try{
                LoadRelay();
                if(studio==null || studio.IsDisposed){
                    studio=new GroupWorkspace(relay,(service,owner)=>ManageKey(service==Services.Kimi?kimi:deep,owner),
                        allowMotion:CurrentDisplay().MotionEnabled && Ui.AllowsMotion());
                    studio.VisibleChanged+=UpdateCoverage;studio.Resize+=UpdateCoverage;
                    studio.LocationChanged+=UpdateCoverage;studio.FormClosed+=(s,e)=>UpdateCoverage(s,e);
                }
                studio.RecordLocation=store;
                studio.DisplayPage=page=>ConfigureDisplay(false,null,page);
                studio.ConnectionPage=ConnectionSettings;
#if LIQUID
                if(GlassReady){
                    AttachStudio();
                    if(handoff){AdvancedWorkspace();studio.ShowHandoff();}
                    else GlassPage("work");
                    Reveal();return;
                }
#endif
                if(!studio.Visible)studio.Show(this);
                if(studio.WindowState==FormWindowState.Minimized)studio.WindowState=FormWindowState.Normal;
                if(handoff)studio.ShowHandoff();
                studio.Activate();
            }catch(Exception ex){MessageBox.Show(this,Loc.T(ex.Message),Loc.T("工作台"));}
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
            relay.TemporaryCodexFinished+=()=>{
                try{if(!closing && IsHandleCreated)BeginInvoke((Action)(()=>{
                    if(closing || journal==null || DateTime.UtcNow-lastAutomaticQuota<TimeSpan.FromSeconds(45))return;
                    lastAutomaticQuota=DateTime.UtcNow;QueryCodexAccount(true);
                }));}catch(InvalidOperationException){}
            };
            relay.DataFiles.ForgetConnections=()=>{deep.Vault.Remove();kimi.Vault.Remove();};
            relay.CloseForReset=erase=>{
                relay.PrepareReset();PendingLocalReset=erase;closing=true;relayTimer.Stop();lifetime.Cancel();
                BeginInvoke((Action)Close);
            };
            relay.Store.Balance(Services.Kimi,data.Kimi); relay.Store.Balance(Services.DeepSeek,data.DeepSeek);
            relay.Notice+=message=>{
                if(closing || IsDisposed || !IsHandleCreated)return;
                BeginInvoke((Action)(()=>{ if(!closing) { relayBalloon=true;tray.ShowBalloonTip(4200,Loc.T("目前工作"),message,ToolTipIcon.Info); } }));
            };
            relayTimer.Tick+=(s,e)=>{ if(!closing && relay!=null)relay.Tick(); };
            relayTimer.Start();
        }
    }
}
