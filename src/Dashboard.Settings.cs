using System;
using System.Drawing;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed partial class Dashboard
    {
        private readonly ContextMenuStrip overviewMenu=new ContextMenuStrip();
        internal bool ReloadLanguage { get; private set; }
        internal void OpenSettings(Control anchor)
        {
            if(closing || editingDisplay || !writable)return;
            using(var sheet=new Preferences(overviewMenu,CurrentDisplay()))
            {
                if(sheet.ShowDialog(anchor==null?this:anchor.FindForm()??this)!=DialogResult.OK)return;
                var options=CurrentDisplay().Copy();
                bool languageChanged=sheet.Language!=options.Language;
                if(languageChanged || sheet.Theme!=options.Theme)
                {
                    options.Language=sheet.Language;options.Theme=sheet.Theme;
                    SaveDisplay(options);
                    if(languageChanged && CurrentDisplay().Language==sheet.Language)
                    {
                        // An open editor may contain unsaved text. Never dispose it to change languages.
                        if((studio==null || studio.IsDisposed) && (relay==null || !relay.InUse) && sheet.Command==null)
                        {
                            ReloadLanguage=true;closing=true;Close();return;
                        }
                        MessageBox.Show(this,Loc.English?"Language saved. Quit from the system tray and reopen QuotaDesk to apply it. Your workspace stays open.":"語言已儲存。工作台會保持開啟，從系統匣結束程式並重開後即可套用。","QuotaDesk");
                    }
                }
                if(sheet.Command!=null)sheet.Command.PerformClick();
            }
        }
        private void ConnectionSettings(string service)
        {
            if(service==Services.Codex)ConfigureCodex();
            else if(service==Services.Antigravity)ConfigureAntigravity();
            else if(service==Services.DeepSeek)ManageKey(deep);
            else if(service==Services.Kimi)ManageKey(kimi);
        }
        private void DeskSetting(string name)
        {
            OpenStudio();
            if(studio!=null && !studio.IsDisposed)studio.RunSetting(name);
        }
        private void BuildMenu()
        {
            Func<string,ToolStripMenuItem> section=title=>{
                var item=new ToolStripMenuItem(title);overviewMenu.Items.Add(item);return item;
            };
            Action<ToolStripMenuItem,string,string,Action> add=(group,name,label,action)=>{
                var item=new ToolStripMenuItem(label){Name=name};item.Click+=(s,e)=>action();group.DropDownItems.Add(item);
            };
            var general=section(Loc.T("一般"));var models=section(Loc.T("模型"));var work=section(Loc.T("工作"));
            var memory=section(Loc.T("記憶與隱私"));var style=section(Loc.T("個人化"));
            add(general,"Cards",Loc.T("額度卡片與排序…"),()=>ConfigureDisplay());
            add(general,"QuotaTools",Loc.T("額度工具與提醒…"),()=>ConfigureDisplay(false,null,4));
            add(general,"FileLocations",Loc.T("本機儲存位置…"),()=>{using(var window=new LocalLocations(store))window.ShowDialog(this);});
            add(general,"Refresh",Loc.T("重新整理額度"),RequestRefresh);
            add(general,"SearchCommands",Loc.T("搜尋功能    Ctrl + K"),()=>CommandCenter.Open(this,overviewMenu));
            foreach(string service in new[]{Services.Codex,Services.Antigravity,Services.DeepSeek,Services.Kimi})
                add(models,"Link"+service,service+(service==Services.Codex || service==Services.Antigravity?Loc.T(" 同步設定…"):Loc.T(" API 金鑰…")),()=>ConnectionSettings(service));
            add(models,"CrewConfigure",Loc.T("成員、角色與分工…"),()=>DeskSetting("CrewConfigure"));
            add(models,"SuggestTeam",Loc.T("智慧推薦團隊…"),()=>DeskSetting("SuggestTeam"));
            add(models,"ModelScores",Loc.T("模型表現與推薦…"),()=>DeskSetting("ModelScores"));
            add(work,"OpenStudio",Loc.T("進入工作台"),OpenStudio);
            add(work,"NewProject",Loc.T("新增工作"),()=>DeskSetting("NewProject"));
            add(work,"FindWorkingFile",Loc.T("搜尋專案與文件…"),()=>DeskSetting("FindWorkingFile"));
            add(work,"WorkImport",Loc.T("匯入對話與交接…"),()=>DeskSetting("WorkImport"));
            add(work,"WorkLedger",Loc.T("查看待核對用量…"),()=>DeskSetting("WorkLedger"));
            add(work,"WorkBudget",Loc.T("預算與輸出上限…"),()=>DeskSetting("WorkBudget"));
            add(work,"WorkFolder",Loc.T("選擇工作資料夾…"),()=>DeskSetting("WorkFolder"));
            add(memory,"WorkspaceMemory",Loc.T("記憶中心與模式…"),()=>DeskSetting("WorkspaceMemory"));
            add(memory,"PrivateChat",Loc.T("無記憶對話…"),()=>DeskSetting("PrivateChat"));
            add(memory,"WorkPrivacy",Loc.T("進階隱私與保存期限…"),()=>DeskSetting("WorkPrivacy"));
            add(style,"Appearance",Loc.T("主題、字體與動畫…"),()=>ConfigureDisplay(false,null,1));
            add(style,"Float",Loc.T("懸浮窗與工作列…"),()=>ConfigureDisplay(true));
            add(style,"Theatre",Loc.T("額度小劇場…"),()=>ConfigureDisplay(false,null,3));
            add(style,"CrewAppearance",Loc.T("會議室人物…"),()=>DeskSetting("CrewAppearance"));
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keys)
        {
            if(keys==(Keys.Control|Keys.K) && writable && !closing){CommandCenter.Open(this,overviewMenu);return true;}
            return base.ProcessCmdKey(ref msg,keys);
        }
    }
}
