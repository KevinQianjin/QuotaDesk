using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static class RoleCatalog
    {
        internal static readonly Dictionary<string,string> Tasks=new Dictionary<string,string>{
            {"專案經理","把目標拆成具體步驟與驗收條件，整理風險、分工及待確認事項。"},
            {"觀點提出者","提出不同方案，交代依據、限制及取捨。"},
            {"研究員","整理可查證的資料、來源與日期，標記缺口，勿杜撰來源。"},
            {"反方辯論者","提出反例，質疑假設並指出可行的補救方法。"},
            {"執行者","整合建議，在授權的資料夾內完成交付物並核對結果。"},
            {"驗核者","依驗收標準核對最新成果，引用原文並明確指出缺漏。"},
            {"編輯","審閱結構、措辭與排版，列出修訂建議供執行者採用。"},
            {"總結者","整理共識、分歧及未決事項，交代結論和下一步。"},
            {"架構師","定義模組邊界、依賴關係、風險與測試策略。"},
            {"工程師","在授權範圍實作變更，核對成果並列出驗證方式。"},
            {"測試員","列出可重現的測試條件、邊界案例與預期結果。"},
            {"分析師","比較資料與方法，說明估計的不確定性。"},
            {"資料整理者","去重並整理資料，保留重要來源。"},
            {"反方審閱者","檢查論據及反例，指出薄弱處。"}
        };
        internal static readonly Dictionary<string,string[]> Presets=new Dictionary<string,string[]>{
            {"文件製作",new[]{"研究員","編輯","執行者","驗核者"}},
            {"軟件開發",new[]{"架構師","工程師","測試員","驗核者"}},
            {"學術研究",new[]{"研究員","分析師","反方辯論者","執行者","驗核者"}},
            {"深度辯論",new[]{"觀點提出者","反方辯論者","總結者"}},
            {"自主工作",new[]{"專案經理","研究員","工程師","執行者","驗核者"}}
        };
        internal static bool Writer(string role){return role=="執行者" || role=="工程師";}
        internal static CrewMember[] Template(string name,bool paid,bool strict)
        {
            var models=strict?paid?new[]{Services.Codex,Services.DeepSeek}:new[]{Services.Codex}:
                paid?new[]{Services.Antigravity,Services.Codex,Services.DeepSeek}:new[]{Services.Antigravity,Services.Codex};
            return Presets[name].Select((r,i)=>new CrewMember{Role=r,Task=Tasks[r],Writes=Writer(r),Verify=r=="驗核者",
                Service=Writer(r)?Services.Codex:r=="驗核者"?models.Last(s=>models.Length==1 || s!=Services.Codex):models[i%models.Length]}).ToArray();
        }
        internal static CrewMember[] Merge(List<CrewMember> old,CrewMember[] next)
        {
            var result=new List<CrewMember>(next);
            for(int i=0;i<old.Count;i++)if(old[i].Locked){
                if(i<result.Count)result[i]=old[i];
                else{
                    while(result.Count<i)result.Add(old[result.Count]);
                    result.Add(old[i]);
                }
            }
            return result.ToArray();
        }
        internal static CrewMember[] Portable(IEnumerable<CrewMember> team)
        {
            var copy=RelayJson.Decode<CrewMember[]>(RelayJson.Encode(team.ToArray()));
            foreach(var m in copy)m.Slot=null;
            return copy;
        }
    }
    internal sealed partial class CrewSetup
    {
        private readonly CheckBox locked=new CheckBox{Name="CrewLock",Text=Loc.T("鎖定分工"),AutoSize=true};
        private readonly HashSet<string> writers=new HashSet<string>();
        private bool strict;
        private string WriterKey(CrewMember m){return (m.Slot??"")+"|"+m.Service+"|"+m.Model;}
        internal void SelectSeat(int seat){if(seat>=0 && seat<members.Count)roster.SelectedIndex=seat;}
        private void SetRole()
        {
            if(loading || current<0)return;
            string name=SelectedRole;
            if(name=="自訂角色"){
                role.SelectedIndex=-1;role.Text="";role.Focus();writes.Checked=reviewer.Checked=false;
                summary.Text=Loc.T("請輸入自訂角色名稱及任務。");return;
            }
            if(!RoleCatalog.Tasks.ContainsKey(name))return;
            var old=members[current];string prior=old.Task;
            if(!string.IsNullOrWhiteSpace(prior) && !RoleCatalog.Tasks.Values.Select(Loc.T).Contains(prior) && prior!=RoleCatalog.Tasks[name] &&
                MessageBox.Show(this,Loc.T("要用「")+name+Loc.T("」的建議任務取代目前文字嗎？選「否」會保留原任務。"),Loc.T("切換角色"),MessageBoxButtons.YesNo)==DialogResult.No)task.Text=prior;
            else task.Text=Loc.T(RoleCatalog.Tasks[name]);
            writes.Checked=RoleCatalog.Writer(name);reviewer.Checked=name=="驗核者";Commit();
            summary.Text=writes.Checked?Loc.T("此席建議可寫入，儲存時會確認新增權限。"):Loc.T("已套用角色，仍可自行修改下方任務。");
        }
        internal void ApplyTemplate(CrewMember[] template)
        {
            Commit();
            var draft=RoleCatalog.Merge(members,RoleCatalog.Portable(template));
            current=-1;members.Clear();members.AddRange(draft);
            accept.Checked=members.Any(m=>m.Writes) && members.Last().Reviewer;
            parallel.Checked=false;Populate(0);
            summary.Text=Loc.T("已套用模板，鎖定的席位保留原分工。請檢查分工與權限。");
        }
        private void Templates(Control anchor)
        {
            try{
                var menu=new ContextMenuStrip();Ui.StyleMenu(menu);
                var book=PersonalBook.Read(hub.Store);
                bool paid=hub.Api.ConnectedRegion(Services.DeepSeek).HasValue;
                foreach(var key in RoleCatalog.Presets.Keys){
                    string name=key;menu.Items.Add(Loc.T(name),null,(s,e)=>ApplyTemplate(RoleCatalog.Template(name,paid,strict)));
                }
                menu.Items.Add(new ToolStripSeparator());
                foreach(var item in book.Templates){
                    var row=new ToolStripMenuItem(item.Name);var saved=item;
                    row.DropDownItems.Add(Loc.T("套用分工"),null,(s,e)=>ApplyTemplate(saved.Seats));
                    row.DropDownItems.Add(Loc.T("刪除模板"),null,(s,e)=>{
                        if(MessageBox.Show(this,Loc.T("刪除模板「")+saved.Name+Loc.T("」？不影響工作。"),Loc.T("我的團隊"),MessageBoxButtons.OKCancel)==DialogResult.OK)
                            PersonalBook.Change(hub.Store,b=>b.Templates.RemoveAll(t=>t.Name==saved.Name));
                    });
                    menu.Items.Add(row);
                }
                menu.Items.Add(Loc.T("另存為我的團隊…"),null,(s,e)=>SaveTemplate());
                menu.Closed+=(s,e)=>{if(IsHandleCreated)BeginInvoke((Action)menu.Dispose);};
                menu.Show(anchor,new Point(0,anchor.Height));
            }catch(Exception e){summary.Text=Loc.Notice(e.Message);}
        }
        private void SaveTemplate()
        {
            try{
                Commit();
                foreach(var m in members){CrewState.TextCheck(m.Role,32,Loc.T("角色"));CrewState.TextCheck(m.Task,420,Loc.T("任務"));}
                if(members.Any(m=>string.IsNullOrEmpty(m.Service)))throw new RelayRefused("請先指定模型。");
                string title=MemoryForm.Ask(this,Loc.T("我的團隊"),Loc.T("只保存角色、任務、模型、人物與權限建議，請勿包含私人資料。"),"",45);
                if(title==null)return;
                PersonalBook.Change(hub.Store,profile=>{
                    if(profile.Templates.Any(t=>t.Name==title))throw new RelayRefused("名稱已存在，請換個名稱。");
                    profile.Templates.Add(new TeamTemplate{Name=title,Seats=RoleCatalog.Portable(members)});
                });
                summary.Text=Loc.T("已儲存「")+title+Loc.T("」，可從團隊模板套用。");
            }catch(Exception ex){summary.Text=Loc.Notice(ex.Message);}
        }
    }
}
