using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed partial class GroupWorkspace
    {
        private ToolStripMenuItem Setting(ToolStripItemCollection items,string name,string text,Action action,bool enabled=true)
        {
            var item=new ToolStripMenuItem(text){Name=name,Enabled=enabled};items.Add(item);
            item.Click+=(s,e)=>Guard(action);return item;
        }
        private ToolStripItemCollection Section(string text)
        {
            var item=new ToolStripMenuItem(text);projectMenu.Items.Add(item);return item.DropDownItems;
        }
        private void InStudio(Action<CrewRoom> action)
        {
            Navigate(WorkspaceView.Studio);if(crewPage!=null)action(crewPage);
        }
        internal Action<int> DisplayPage;
        internal Action<string> ConnectionPage;
        private void MenuFor(Control anchor)
        {
            BuildSettings();anchor.ContextMenuStrip=projectMenu;
            projectMenu.Show(anchor,new Point(0,anchor.Height));
        }
        private void Search()
        {
            if(openingHistory || preparing)return;
            BuildSettings();CommandCenter.Open(this,projectMenu);
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keys)
        {
            if(keys==Keys.F6 && activeView==WorkspaceView.Studio && crewPage!=null){crewPage.ShowTools();return true;}
            if(keys==(Keys.Control|Keys.K)){Guard(Search);return true;}
            return base.ProcessCmdKey(ref msg,keys);
        }
        internal void RunSetting(string name)
        {
            if(openingHistory || preparing){status.Text="工作載入中，請稍後從設定開啟。";return;}
            BuildSettings();
            var command=CommandCenter.Commands(projectMenu.Items).FirstOrDefault(i=>i.Name==name);
            if(command!=null && command.Enabled)command.PerformClick();
            else status.Text="請等目前的工作結束後再調整。";
        }
        private void BuildSettings()
        {
            var p=Current;bool idle=!preparing && (p==null || !hub.Busy(p.Id)) && (crewPage==null || !crewPage.InSession);
            while(projectMenu.Items.Count>0){var old=projectMenu.Items[0];projectMenu.Items.RemoveAt(0);old.Dispose();}
            Ui.StyleMenu(projectMenu);
            var general=Section("一般");var team=Section("模型");var project=Section("工作");
            var privacy=Section("記憶與隱私");var look=Section("個人化");
            Setting(general,"SearchCommands","搜尋功能    Ctrl + K",()=>CommandCenter.Open(this,projectMenu));
            Setting(general,"FindWorkingFile","搜尋專案與文件…",FindWork,idle);
            Setting(general,"NewProject","新增工作",()=>{Choose(null);Navigate(WorkspaceView.Conversation);},idle);
            Setting(general,"FileLocations","本機儲存位置…",StorageDetails).ToolTipText="檔案路徑、備份、記憶、暫存、設定位置";
            Setting(general,"OpenFiles","檢視工作文件",()=>Navigate(WorkspaceView.Files));
            if(DisplayPage!=null){
                Setting(general,"Cards","額度卡片與排序…",()=>DisplayPage(0));
                Setting(general,"QuotaTools","額度工具與提醒…",()=>DisplayPage(4));
                Setting(look,"Appearance","主題、字體與動畫…",()=>DisplayPage(1));
                Setting(look,"Float","懸浮窗與工作列…",()=>DisplayPage(2));
                Setting(look,"Theatre","額度小劇場…",()=>DisplayPage(3));
            }
            if(ConnectionPage!=null){
                var links=new ToolStripMenuItem("連線與同步");team.Add(links);
                foreach(string service in new[]{Services.Codex,Services.Antigravity,Services.DeepSeek,Services.Kimi})
                    Setting(links.DropDownItems,"Link"+service,service+(service==Services.Codex || service==Services.Antigravity?" 同步設定…":" API 金鑰…"),()=>ConnectionPage(service),idle);
            }
            Setting(team,"ChooseProvider","切換模型或團隊",()=>{Navigate(WorkspaceView.Conversation);provider.Focus();provider.DroppedDown=true;},idle);
            Setting(team,"SuggestTeam","智慧推薦團隊…",()=>PickPlan("智慧推薦"),idle);
            if(settings.Single)Setting(team,"GroupConfigure","型號與推理…",Configure,idle);
            Setting(team,"CrewConfigure","成員與分工…",()=>ConfigureTeam(false),!preparing && (idle || crewPage!=null && crewPage.InSession)).ToolTipText="更換角色、鎖定成員、任務與寫入權限";
            if(!settings.Single && (p==null || !UsesRoles(ViewRecord(p))))
                Setting(team,"BasicDiscussion","一般討論與總結模型…",()=>EditTeam(EnsureProject()),idle);
            Setting(team,"PlanWorkflow","AI 專案經理…",()=>ConfigureTeam(true),idle);
            Setting(team,"ModelScores","模型表現與推薦…",ModelReport,idle);
            if(p!=null && UsesRoles(ViewRecord(p)) && ViewRecord(p).Crew.Reports.Exists(r=>r.Decision!=null))
                Setting(team,"ReviewDelivery","查看驗核與問題段落…",()=>InStudio(room=>room.ReviewLatest()));
            Setting(team,"MeetingAgenda","查看會議議程…",()=>InStudio(room=>room.ShowAgenda()));
            string[] intents={settings.Single?"問答":"討論問題",settings.Single?"撰寫成果":"一起做出成果","建立本機文件"};
            for(int i=0;i<intents.Length;i++){
                int value=i;
                Setting(team,"Purpose"+i,intents[i],()=>{settings.Produce=value>0;settings.LocalDocument=value==2;SaveInput();RefreshWork(true);},idle)
                    .Checked=(settings.LocalDocument?2:settings.Produce?1:0)==value;
            }
            Setting(team,"GroupPreview","預覽本輪共享原文",()=>Submit(true),idle && input.TextLength>0);
            var advanced=new ToolStripMenuItem("進階與自動化");var automate=advanced.DropDownItems;
            Setting(automate,"AutoReviewWork","自動審核操作",()=>{var work=EnsureProject();hub.SetAutoReview(work,!work.AutoReview);RefreshWork(true);},idle).Checked=p!=null && p.AutoReview;
            Setting(automate,"ExtendDeepSeek","一般對話截斷時付費續寫（DeepSeek 最多再 2 次）",()=>{EnsureProject();settings.ContinueLong=!settings.ContinueLong;SaveInput();RefreshWork(true);},idle).Checked=settings.ContinueLong;
            Setting(automate,"WorkBudget","預算與輸出上限…",()=>{EnsureProject();ShowHandoff();handoffPage.ShowSettings(2);},idle);
            Setting(project,"WorkLedger","查看待核對用量…",()=>{EnsureProject();ShowHandoff();handoffPage.ShowSettings(3);});

            Setting(look,"SceneView","場景視角與紀錄    F6",()=>InStudio(room=>room.ShowTools()));
            Setting(look,"CrewAppearance","選擇人物…",PickWorkspacePerson);
            var style=p==null?null:ViewRecord(p).Crew;
            bool motion=style==null?sceneMotion:style.Motion??sceneMotion;
            Setting(look,"CrewMotion","人物動畫",()=>InStudio(room=>room.ChangeMotion(!motion))).Checked=motion;
            string[] lighting={"跟隨 Windows","日間","黃昏","夜間"};
            var light=new ToolStripMenuItem("會議室光線");look.Add(light);
            for(int i=0;i<lighting.Length;i++){
                int option=i;
                Setting(light.DropDownItems,"RoomLight"+i,lighting[i],()=>InStudio(room=>room.ChangeLighting(option))).Checked=(style==null?0:style.Lighting)==option;
            }
            string[] quality={"標準畫質","精緻畫質","省電畫質"};
            for(int i=0;i<quality.Length;i++){
                int level=i;
                Setting(look,"Quality"+i,quality[i],()=>InStudio(room=>room.ChangeQuality(level))).Checked=(style==null?0:style.Quality)==level;
            }
            var run=hub.ActiveWorkspace(projectId);
            if(run!=null)Setting(project,"StopWorkspace","停止本輪工作",()=>hub.StopDiscussion(p.Id,p.Job));

            Setting(privacy,"WorkspaceMemory","記憶中心與模式…",OpenMemory,idle).ToolTipText="清除記憶、智慧記憶、專案隔離";
            Setting(privacy,"WorkPrivacy","進階隱私與保存期限…",()=>MemoryCenter(null,true),idle).ToolTipText="官方對話、臨時、AI 整理";
            Setting(privacy,"PrivateChat","無記憶對話…",()=>PrivateChat(),idle);
            project.Add(advanced);
            Setting(project,"WorkAttachments","附加檔案…",ChooseFiles,idle);
            Setting(project,"QuoteHistory","引用先前回覆…",PickQuote,idle && HasQuote());
            Setting(project,"OpenEditions","版本與比較…",Editions,p!=null && idle);
            Setting(project,"WorkImport","從對話或其他專案接手…",ShowHandoff,idle);
            Setting(project,"WorkFolder","選擇本機工作資料夾…",ChooseDocumentFolder,idle);
            Setting(project,"WorkOpenFolder","開啟本機工作資料夾",()=>WorkspaceDocuments.OpenFolder(hub.Documents.WorkFolder(EnsureProject(),true)));
            Setting(project,"WorkEdit","編輯既有本機文件…",()=>{using(var pick=new OpenFileDialog{Filter="工作文件 (*.docx;*.md;*.txt)|*.docx;*.md;*.txt",InitialDirectory=WorkspaceFileUi.Folder(Current)})if(pick.ShowDialog(this)==DialogResult.OK)EditLocalFile(pick.FileName);},idle);
            Setting(automate,"ChatOnly","僅文字討論",()=>{settings.ChatOnly=!settings.ChatOnly;SaveInput();RefreshWork(true);},idle).Checked=settings.ChatOnly;
            if(p!=null){
                project.Add(new ToolStripSeparator());
                Setting(project,"WorkDetails","查看工作詳情",()=>ProjectDetails(p));
                Setting(project,"WorkRename","重新命名工作…",()=>RenameWork(p),idle);
                Setting(project,"WorkDelete","刪除工作…",()=>DeleteWork(p),idle);
            }

        }
    }
}
