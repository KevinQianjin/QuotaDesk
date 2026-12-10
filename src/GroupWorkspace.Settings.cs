using System;
using System.Drawing;
using System.IO;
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
        private void MenuFor(Control anchor)
        {
            var p=Current;bool idle=!preparing && (p==null || !hub.Busy(p.Id)) && (crewPage==null || !crewPage.InSession);
            while(projectMenu.Items.Count>0){var old=projectMenu.Items[0];projectMenu.Items.RemoveAt(0);old.Dispose();}
            Ui.StyleMenu(projectMenu);
            var team=Section("模型與分工");
            Setting(team,"GroupConfigure",settings.Single?"型號與推理…":"成員、輪數與總結模型…",Configure,idle);
            Setting(team,"CrewConfigure","角色與持續協作…",()=>{InStudio(room=>{if(room.EditTeam()){settings.Single=false;settings.Roles=true;SetMode();SaveInput();room.ReloadScene();Navigate(WorkspaceView.Studio);}});},idle);
            Setting(team,"MeetingAgenda","查看會議議程…",()=>InStudio(room=>room.ShowAgenda()));
            string[] intents={settings.Single?"問答":"討論問題",settings.Single?"撰寫成果":"一起做出成果","建立本機文件"};
            for(int i=0;i<intents.Length;i++){
                int value=i;
                Setting(team,"Purpose"+i,intents[i],()=>{settings.Produce=value>0;settings.LocalDocument=value==2;SaveInput();RefreshWork(true);},idle)
                    .Checked=(settings.LocalDocument?2:settings.Produce?1:0)==value;
            }
            Setting(team,"GroupPreview","預覽本輪共享原文",()=>Submit(true),idle && input.TextLength>0);
            var automate=Section("自動化與額度");
            Setting(automate,"AutoReviewWork","自動審核操作",()=>{var work=EnsureProject();hub.SetAutoReview(work,!work.AutoReview);RefreshWork(true);},idle).Checked=p!=null && p.AutoReview;
            Setting(automate,"WorkBudget","預算與輸出上限…",()=>{EnsureProject();ShowHandoff();handoffPage.ShowSettings(2);},idle);
            Setting(automate,"WorkLedger","查看待核對用量…",()=>{EnsureProject();ShowHandoff();handoffPage.ShowSettings(3);});
            var look=Section("外觀與效能");
            Setting(look,"CrewAppearance","選擇人物…",PickWorkspacePerson);
            var style=p==null?null:ViewRecord(p).Crew;
            bool motion=style==null?sceneMotion:style.Motion??sceneMotion;
            Setting(look,"CrewMotion","人物動畫",()=>InStudio(room=>room.ChangeMotion(!motion))).Checked=motion;
            string[] quality={"標準畫質","細緻畫質","輕量畫質"};
            for(int i=0;i<quality.Length;i++){
                int level=i;
                Setting(look,"Quality"+i,quality[i],()=>InStudio(room=>room.ChangeQuality(level))).Checked=(style==null?0:style.Quality)==level;
            }
            var run=hub.ActiveWorkspace(projectId);
            if(run!=null)Setting(automate,"StopWorkspace","停止本輪工作",()=>hub.StopDiscussion(p.Id,p.Job));
            var project=Section("管理工作");
            Setting(project,"WorkImport","從對話或其他專案接手…",ShowHandoff,idle);
            Setting(project,"WorkFolder","選擇本機工作資料夾…",ChooseDocumentFolder,idle);
            Setting(project,"WorkOpenFolder","開啟本機工作資料夾",()=>WorkspaceDocuments.OpenFolder(hub.Documents.WorkFolder(EnsureProject(),true)));
            Setting(project,"WorkEdit","編輯既有本機文件…",()=>{using(var pick=new OpenFileDialog{Filter="工作文件 (*.docx;*.md;*.txt)|*.docx;*.md;*.txt",InitialDirectory=WorkspaceFileUi.Folder(Current)})if(pick.ShowDialog(this)==DialogResult.OK)EditLocalFile(pick.FileName);},idle);
            Setting(project,"ChatOnly","僅文字討論",()=>{settings.ChatOnly=!settings.ChatOnly;SaveInput();RefreshWork(true);},idle).Checked=settings.ChatOnly;
            if(p!=null){
                project.Add(new ToolStripSeparator());
                Setting(project,"WorkDetails","查看工作詳情",()=>ProjectDetails(p));
                Setting(project,"WorkRename","重新命名工作…",()=>RenameWork(p),idle);
                Setting(project,"WorkDelete","刪除工作…",()=>DeleteWork(p),idle);
            }
            anchor.ContextMenuStrip=projectMenu;projectMenu.Show(anchor,new Point(0,anchor.Height));
        }
    }
}
