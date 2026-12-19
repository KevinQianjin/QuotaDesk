using System;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed partial class CrewSetup : IGlassPanel
    {
        internal bool GlassPlanning {get{return planning;}}
        private TeamTemplate[] saved;
        private TeamTemplate[] PersonalTeams()
        {
            if(saved==null){
                try{saved=PersonalBook.Read(hub.Store).Templates.ToArray();}
                catch(RelayRefused ex){summary.Text=Loc.Notice(ex.Message);saved=new TeamTemplate[0];}
            }
            return saved;
        }
        object IGlassPanel.ReadPanel()
        {
            return new{
                kind="team",seat=current,goal=goal.Text,planning=planning,summary=summary.Text,
                people=members.Select(m=>new{
                    role=Loc.T(m.Role),task=Loc.T(m.Task??""),service=m.Service,model=CardModels.Label(m.Model)+CardModels.EffortLabel(m.Effort),
                    writes=m.Writes,review=m.Reviewer,locked=m.Locked,
                    avatar=StudioCast.Index(m.Avatar)<0?"":Loc.T(StudioCast.Names[StudioCast.Index(m.Avatar)])
                }).ToArray(),
                services=TaskRoutes.ServicesList.Where(x=>!strict || x!=Services.Antigravity).ToArray(),
                roles=RoleCatalog.Tasks.Select(r=>new{role=Loc.T(r.Key),task=Loc.T(r.Value),
                    writes=RoleCatalog.Writer(r.Key),review=r.Key=="驗核者"}).ToArray(),
                templates=RoleCatalog.Presets.Keys.Select(Loc.T).ToArray(),
                personal=PersonalTeams().Select(x=>x.Name).ToArray(),
                rounds=(int)rounds.Value,continuous=continuous.Checked,accept=accept.Checked,
                parallel=parallel.Checked,autoReview=autoReview.Checked,criteria=criteria??"",
                share=native,extend=extend,carry=Carry,restart=Restart,clear=ClearInstructions
            };
        }

        private void Draft(PanelInput a)
        {
            if(a.seat!=current || current<0 || current>=members.Count ||
                !TaskRoutes.ServicesList.Contains(a.service) || a.rounds<1 || a.rounds>100 ||
                a.goal==null || a.goal.Length>1400 || a.role==null || a.role.Length>32 ||
                a.task==null || a.task.Length>420 || a.criteria==null || a.criteria.Length>560 ||
                (a.writes && a.review) || (a.continuous && a.accept))
                throw new RelayRefused("請先檢查分工設定。");
            if(RelayFiles.HasCredential(a.criteria))throw new RelayRefused("請移除憑證。");
            var m=members[current];
            if(m.Service!=a.service){m.Model=m.Effort=null;m.Service=a.service;}
            m.Role=RoleCatalog.Tasks.Keys.FirstOrDefault(x=>Loc.T(x)==a.role.Trim())??a.role.Trim();
            if(Loc.T(m.Task)!=a.task.Trim())m.Task=a.task.Trim();
            m.Writes=a.writes;m.Verify=a.review;m.Locked=a.locked;
            goal.Text=a.goal;continuous.Checked=a.continuous;rounds.Value=a.rounds;
            accept.Checked=a.accept;parallel.Checked=a.parallel;autoReview.Checked=a.autoReview;
            criteria=a.criteria.Trim();native=a.share;extend=a.extend;Carry=a.carry;Restart=a.restart;ClearInstructions=a.clear;
            LoadSeat(current);
        }
        void IGlassPanel.HandlePanel(string action,PanelInput a)
        {
            if(planning)return;
            Draft(a);
            switch(action){
                case "seat":SelectSeat(a.index);break;
                case "up":MoveSeat(-1);break;
                case "down":MoveSeat(1);break;
                case "add":Change(1);break;
                case "remove":Change(-1);break;
                case "service":break;
                case "suggest":Suggest();break;
                case "plan":BreakDown();break;
                case "save":Save();break; // native validation and grant confirmation are mandatory
                case "models":ChooseModel();break;
                case "cast":
                    using(var picker=new SeatAppearance(members.ToArray(),current,true))
                        if(picker.ShowDialog(this)==DialogResult.OK)members[current].Avatar=picker.Avatar;
                    break;
                case "template":
                    if(a.index>=0 && a.index<RoleCatalog.Presets.Count)
                        ApplyTemplate(RoleCatalog.Template(RoleCatalog.Presets.Keys.ElementAt(a.index),
                            hub.Api.ConnectedRegion(Services.DeepSeek).HasValue,strict));
                    break;
                case "personal":
                    if(a.index>=0 && a.index<PersonalTeams().Length)ApplyTemplate(saved[a.index].Seats);
                    break;
                case "save-template":SaveTemplate();saved=null;break;
                case "delete-template":
                    if(a.index<0 || a.index>=PersonalTeams().Length)return;
                    var name=saved[a.index].Name;
                    if(MessageBox.Show(this,Loc.T("刪除模板「")+name+Loc.T("」？不影響工作。"),Loc.T("我的團隊"),
                        MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.OK){
                        PersonalBook.Change(hub.Store,b=>b.Templates.RemoveAll(x=>x.Name==name));saved=null;
                    }
                    break;
            }
        }
    }

    internal sealed partial class CardModelDialog : IGlassPanel
    {
        internal bool GlassLoading {get{return loading;}}
        object IGlassPanel.ReadPanel()
        {
            return new{
                kind="models",service=service,manual=native,typed=custom.Text,loading=loading,
                models=choices.Items.Cast<object>().Select(m=>new{
                    id=m is CardModel?((CardModel)m).Id:"",label=m.ToString()
                }).ToArray(),
                choice=choices.SelectedIndex,levels=effort.Items.Cast<object>().Select(x=>x.ToString()).ToArray(),
                effort=effort.SelectedIndex,source=source.Text,recommendation=recommendation.Text,
                reason=advice.Text,price=pricing.Text,suggested=suggested!=null
            };
        }
        void IGlassPanel.HandlePanel(string action,PanelInput a)
        {
            switch(action){
                case "choose":
                    int n=choices.Items.Cast<object>().ToList().FindIndex(x=>(x is CardModel?((CardModel)x).Id:"")==a.id);
                    if(n<0)throw new RelayRefused("請重新選擇型號。");
                    custom.Clear();choices.SelectedIndex=n;SetEfforts();ShowPrice();break;
                case "custom":
                    if(native && a.text!=null && a.text.Length<=128){custom.Text=a.text;SetEfforts();ShowPrice();}
                    break;
                case "level":
                    if(a.index<0 || a.index>=effort.Items.Count)return;
                    effort.SelectedIndex=a.index;requestedEffort=ChosenEffort();break;
                case "suggest":if(use.Enabled)use.PerformClick();break;
                case "reload":if(!loading)LoadChoices();break;
                case "apply":
                    if(native && a.text!=null && a.text.Length<=128 && a.text!=custom.Text){custom.Text=a.text;SetEfforts();}
                    ApplySelection();break;
            }
        }
    }

    internal sealed partial class SeatAppearance : IGlassPanel
    {
        private object[] portraits;
        object IGlassPanel.ReadPanel()
        {
            if(portraits==null)portraits=cards.Select((card,i)=>{
                using(var output=new MemoryStream()){
                    card.portrait.Save(output,ImageFormat.Png);
                    return (object)new{label=Loc.T(StudioCast.Names[i]),image="data:image/png;base64,"+Convert.ToBase64String(output.ToArray())};
                }
            }).ToArray();
            return new{kind="cast",seat=Seat,canChange=seats.Enabled,people=seats.Items.Cast<string>().ToArray(),
                selected=StudioCast.Index(selected[Seat]),portraits=portraits};
        }
        void IGlassPanel.HandlePanel(string action,PanelInput a)
        {
            if(action=="apply"){DialogResult=DialogResult.OK;return;}
            if(action=="seat" && seats.Enabled && a.index>=0 && a.index<selected.Length)seats.SelectedIndex=a.index;
            if(action=="avatar" && a.index>=-1 && a.index<StudioCast.Ids.Length){
                selected[Seat]=a.index<0?null:StudioCast.Ids[a.index];Highlight();
            }
        }
    }
}
