using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.Serialization;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    [DataContract]
    internal sealed class DesktopPreferences
    {
        [DataMember] public int Welcome;
        [DataMember] public bool AutoCheck,Previews;

        internal static bool FirstRun(RecordStore store)
        {
            return !File.Exists(store.FilePath) && !Directory.Exists(store.Sidecar("workspace")) &&
                !File.Exists(store.Sidecar("work.json")) && !Directory.Exists(Path.Combine(store.DirectoryPath,"Inspector"));
        }

        internal static DesktopPreferences Open(string path,bool fresh)
        {
            InspectorHook.RequireSafe(path);
            var value=LocalFiles.Load<DesktopPreferences>(path)??new DesktopPreferences{Welcome=fresh?1:0};
            if(value.Welcome<0 || value.Welcome>3)value.Welcome=0;
            return value;
        }
    }

    internal sealed partial class Dashboard
    {
        private DesktopPreferences desktop;
        private string DesktopPath {get{return Path.Combine(store.DirectoryPath,"desktop.json");}}
        private bool desktopStarted,desktopReadOnly,updateSigned;
        private string updateStatus="idle",updatePath;
        private UpdatePackage offer;
        private bool UpdateInProgress {get{return updateStatus=="checking" || updateStatus=="downloading";}}
        private bool DesktopBusy {get{return manualRefresh || work.Active!=null || (relay!=null && relay.InUse) ||
            (studio!=null && !studio.IsDisposed && (studio.GlassBusy || studio.ReviewPending));}}

        internal void ConfigureDesktop(bool fresh)
        {
            if(!writable)return;
            try{desktop=DesktopPreferences.Open(DesktopPath,fresh);}
            catch(Exception){desktopReadOnly=true;desktop=new DesktopPreferences();}
            if(Program.ClassicView)
                trayMenu.Items.Insert(1,new ToolStripMenuItem(Loc.English?"Return to Glass":"返回玻璃介面",null,(s,e)=>SwitchView(false)));
            Disposed+=(s,e)=>UpdatePackage.Discard(updatePath);
        }

        private object DesktopSnapshot()
        {
            if(desktop==null)return null;
            return new{version=Program.DisplayVersion,welcome=desktop.Welcome,autoCheck=desktop.AutoCheck,
                previews=desktop.Previews,readOnly=desktopReadOnly,folder=Application.StartupPath,
                status=updateStatus,busy=DesktopBusy,signed=updateSigned,
                next=offer==null?null:offer.Version,bytes=offer==null?0:offer.Bytes,
                digest=offer==null?null:offer.Digest};
        }

        private void SaveDesktop()
        {
            if(desktopReadOnly)return;
            try{
                InspectorHook.RequireSafe(DesktopPath);
                LocalFiles.Save(DesktopPath,desktop);
            }catch(Exception){
                desktopReadOnly=true;
                desktop.AutoCheck=false;
                if(GlassReady)glass.Notice(Loc.English?"Could not save desktop preferences.":"無法儲存桌面偏好設定。");
            }
        }

        private void StartDesktopCheck()
        {
            if(desktop==null || desktopStarted)return;
            desktopStarted=true;
            if(!desktopReadOnly && desktop.Welcome!=0){
                if(CurrentDisplay().Language=="zh-TW" && !File.Exists(store.FilePath))SaveDisplay(CurrentDisplay().Copy());
                SaveDesktop();
            }
            if(desktop.AutoCheck && desktop.Welcome==0)CheckUpdates(true);
        }

        private void SwitchView(bool classic)
        {
            if(DesktopBusy || UpdateInProgress){
                MessageBox.Show(this,Loc.English?"Finish the current task before changing views.":"請等待目前工作結束後再切換介面。","QuotaDesk");
                return;
            }
            Program.ClassicView=classic;ReloadLanguage=true;closing=true;Close();
        }

        private void DesktopCommand(string command,string value)
        {
            if(desktop==null)return;
            switch(command){
                case "setup":if(!desktopReadOnly && !DesktopBusy && !UpdateInProgress){desktop.Welcome=1;SaveDesktop();}break;
                case "skip":desktop.Welcome=0;SaveDesktop();break;
                case "appearance":
                    if(desktop.Welcome!=1)return;
                    var fields=value.Split('/');
                    if(fields.Length!=2 || (fields[0]!="zh-TW" && fields[0]!="en"))return;
                    var display=CurrentDisplay().Copy();
                    display.Theme=ThemeValue(fields[1]);
                    display.Language=fields[0]=="zh-TW"?fields[0]:null;
                    SaveDisplay(display);
                    if(display.Language!=CurrentDisplay().Language)return;
                    desktop.Welcome=2;SaveDesktop();
                    if(Loc.English!=(display.Language==null) && !DesktopBusy && !desktopReadOnly){ReloadLanguage=true;closing=true;Close();}
                    break;
                case "stage":
                    if(desktop.Welcome>0 && (value=="1" || value=="2" || value=="3")){
                        desktop.Welcome=int.Parse(value);SaveDesktop();
                    }
                    break;
                case "connect":if(desktop.Welcome==2)ConnectionSettings(value);break;
                case "finish":
                    if(desktop.Welcome!=3)return;
                    SetFloating(value=="true");
                    desktop.Welcome=0;SaveDesktop();GlassPage("home");break;
                case "storage":
                    LoadRelay();
                    using(var dialog=new QuotaDataFilesForm(relay,null,false))dialog.ShowDialog(this);
                    break;
                case "classic":SwitchView(true);break;
                case "monitor":ShowCenter(value=="Codex"?"Codex":"all");break;
                case "program":WorkspaceDocuments.OpenFolder(Application.StartupPath);break;
                case "diagnostics":OpenCompanion("Tools","AntigravityCheck.exe");break;
                case "guide":OpenCompanion("Help","Quick-start.txt");break;
                case "manual":OpenCompanion("Help","Model-Inspector.md");break;
                case "licenses":OpenCompanion("Help","THIRD-PARTY.txt");break;
                case "releases":Process.Start(UpdatePackage.Releases);break;
                case "auto":
                    if(!desktopReadOnly){desktop.AutoCheck=value=="true";SaveDesktop();}break;
                case "previews":
                    if(!desktopReadOnly && !UpdateInProgress){desktop.Previews=value=="true";SaveDesktop();ClearUpdate();}
                    break;
                case "check":CheckUpdates(false);break;
                case "download":DownloadUpdate();break;
                case "install":InstallUpdate();break;
            }
        }

        private static void OpenCompanion(string folder,string name)
        {
            var path=Path.Combine(Application.StartupPath,folder,name);
            if(!File.Exists(path))path=Path.Combine(Application.StartupPath,name); // developer builds
            if(!File.Exists(path) || !QuotaDataFiles.Real(path))throw new FileNotFoundException(
                Loc.English?"Run Setup again to repair the missing component.":"請重新執行安裝程式以修復缺少的元件。");
            bool tool=folder=="Tools";
            Process.Start(new ProcessStartInfo(tool?path:Path.Combine(Environment.SystemDirectory,"notepad.exe"),
                tool?"":"\""+path+"\""){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(path)});
        }

        private void ClearUpdate()
        {
            UpdatePackage.Discard(updatePath);updatePath=null;updateSigned=false;offer=null;updateStatus="idle";
        }

        private async void CheckUpdates(bool automatic)
        {
            if(UpdateInProgress)return;
            ClearUpdate();updateStatus="checking";RefreshGlass(null);
            try{
                var next=await UpdatePackage.Check(desktop.Previews,lifetime.Token);
                if(closing || resourcesDisposed)return;
                offer=next;updateStatus=next==null?"current":"available";
                if(automatic && next!=null)DashboardTip(5000,"QuotaDesk "+next.Version,
                    Loc.English?"Update available in Settings.":"可至設定下載更新。",ToolTipIcon.Info);
            }catch(Exception){updateStatus="failed";}
            RefreshGlass(null);
        }

        private async void DownloadUpdate()
        {
            if(offer==null || updateStatus!="available")return;
            updateStatus="downloading";RefreshGlass(null);
            var package=offer;
            string path=null;
            try{
                path=await package.Download(Path.Combine(store.DirectoryPath,"Updates"),lifetime.Token);
                if(closing || resourcesDisposed)return;
                bool signed=await Task.Run(()=>UpdateTrust.Check(Application.ExecutablePath,path));
                if(closing || resourcesDisposed)return;
                updateSigned=signed;updatePath=path;updateStatus="ready";path=null;
            }catch(Exception){updateStatus="invalid";}
            finally{UpdatePackage.Discard(path);}
            RefreshGlass(null);
        }

        private void InstallUpdate()
        {
            if(offer==null || updateStatus!="ready" || updatePath==null || DesktopBusy)return;
            string note=updateSigned?(Loc.English?"Trusted Windows signature.":"Windows 簽章有效。"):
                (Loc.English?"This download is unsigned. Its SHA-256 matches GitHub, but the publisher cannot be verified.":
                "此安裝檔沒有數位簽章。SHA-256 與 GitHub 相符，無法驗證發行者身分。");
            if(MessageBox.Show(this,note+Environment.NewLine+Environment.NewLine+
                (Loc.English?"Close QuotaDesk and open Setup?":"要關閉 QuotaDesk 並開啟安裝程式嗎？"),
                "QuotaDesk "+offer.Version,MessageBoxButtons.YesNo,updateSigned?MessageBoxIcon.Question:MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2)!=DialogResult.Yes || DesktopBusy || closing)return;
            try{
                InspectorHook.RequireSafe(updatePath);
                using(var locked=File.Open(updatePath,FileMode.Open,FileAccess.Read,FileShare.Read)){
                    if(!offer.Matches(locked) || UpdateTrust.Check(Application.ExecutablePath,updatePath)!=updateSigned)
                        throw new InvalidDataException();
                    using(var child=Process.Start(new ProcessStartInfo(updatePath,"/UPDATE=1 /NORESTART"){
                        WorkingDirectory=Path.GetDirectoryName(updatePath),UseShellExecute=false})){
                        if(child==null)throw new IOException();
                    }
                    updatePath=null;
                }
                closing=true;Close();
            }catch(Exception){ClearUpdate();updateStatus="invalid";}
        }
    }
}
