using System;
using System.Drawing;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed partial class Dashboard
    {
        private readonly ContextMenuStrip overviewMenu=new ContextMenuStrip();
        private void OpenSettings(Control anchor)
        {
            Ui.StyleMenu(overviewMenu);overviewMenu.Show(anchor,new Point(0,anchor.Height));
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
            var general=section("一般");var models=section("模型");var work=section("工作");
            var memory=section("記憶與隱私");var style=section("個人化");
            add(general,"Cards","額度卡片與排序…",()=>ConfigureDisplay());
            add(general,"QuotaTools","額度工具與提醒…",()=>ConfigureDisplay(false,null,4));
            add(general,"FileLocations","本機儲存位置…",()=>{using(var window=new LocalLocations(store))window.ShowDialog(this);});
            add(general,"Refresh","重新整理額度",RequestRefresh);
            add(general,"SearchCommands","搜尋功能    Ctrl + K",()=>CommandCenter.Open(this,overviewMenu));
            foreach(string service in new[]{Services.Codex,Services.Antigravity,Services.DeepSeek,Services.Kimi})
                add(models,"Link"+service,service+(service==Services.Codex || service==Services.Antigravity?" 同步設定…":" API 金鑰…"),()=>ConnectionSettings(service));
            add(models,"CrewConfigure","成員、角色與分工…",()=>DeskSetting("CrewConfigure"));
            add(models,"SuggestTeam","智慧推薦團隊…",()=>DeskSetting("SuggestTeam"));
            add(models,"ModelScores","模型表現與推薦…",()=>DeskSetting("ModelScores"));
            add(work,"OpenStudio","進入工作台",OpenStudio);
            add(work,"NewProject","新增工作",()=>DeskSetting("NewProject"));
            add(work,"FindWorkingFile","搜尋專案與文件…",()=>DeskSetting("FindWorkingFile"));
            add(work,"WorkImport","匯入對話與交接…",OpenRelay);
            add(work,"WorkLedger","查看待核對用量…",()=>DeskSetting("WorkLedger"));
            add(work,"WorkBudget","預算與輸出上限…",()=>DeskSetting("WorkBudget"));
            add(work,"WorkFolder","選擇工作資料夾…",()=>DeskSetting("WorkFolder"));
            add(memory,"WorkspaceMemory","記憶中心與模式…",()=>DeskSetting("WorkspaceMemory"));
            add(memory,"PrivateChat","無記憶對話…",()=>DeskSetting("PrivateChat"));
            add(memory,"WorkPrivacy","進階隱私與保存期限…",()=>DeskSetting("WorkPrivacy"));
            add(style,"Appearance","主題、字體與動畫…",()=>ConfigureDisplay(false,null,1));
            add(style,"Float","懸浮窗與工作列…",()=>ConfigureDisplay(true));
            add(style,"Theatre","額度小劇場…",()=>ConfigureDisplay(false,null,3));
            add(style,"CrewAppearance","會議室人物…",()=>DeskSetting("CrewAppearance"));
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keys)
        {
            if(keys==(Keys.Control|Keys.K) && writable && !closing){CommandCenter.Open(this,overviewMenu);return true;}
            return base.ProcessCmdKey(ref msg,keys);
        }
    }
}
