using System;
using System.Collections.Generic;
using System.Linq;

namespace QuotaDesk
{
    internal sealed partial class GroupWorkspace
    {
        private bool UsesRoles(TaskCardRecord record)
        {
            return !settings.Smart && !settings.Single && record!=null && record.Crew!=null && !string.IsNullOrWhiteSpace(record.Crew.Goal);
        }
        private string AvatarKey(DiscussionSeat seat,int index)
        {return index+"|"+seat.Service+"|"+(seat.Model??"");}
        private List<DiscussionSeat> SceneSeats()
        {
            var seats=settings.Single?new List<DiscussionSeat>{settings.Solo}:settings.Seats.ToList();
            if(!settings.Single && settings.Summary!=null && !seats.Any(s=>s.Service==settings.Summary.Service && s.Model==settings.Summary.Model))
                seats.Add(settings.Summary);
            return seats;
        }
        private CrewState WorkspaceScene(TaskCardRecord record,IList<RelayExport> files)
        {
            if(UsesRoles(record))return null;
            var seats=SceneSeats();var scene=new CrewState{Members=new CrewMember[seats.Count],Goal=Current==null?"":Current.Name};
            for(int i=0;i<seats.Count;i++){
                var s=seats[i];string avatar=null;
                if(settings.Avatars!=null)settings.Avatars.TryGetValue(AvatarKey(s,i),out avatar);
                scene.Members[i]=new CrewMember{Service=s.Service,Model=s.Model,Avatar=avatar,
                    Role=settings.Single?"執行者":i==0?"起草者":i>=settings.Seats.Length?"總結者":"審閱者",Task=scene.Goal};
            }
            if(record==null)return scene;
            if(record.Crew!=null){scene.Lighting=record.Crew.Lighting;scene.Quality=record.Crew.Quality;scene.Motion=record.Crew.Motion;}
            var last=record.Turns.LastOrDefault(t=>t.WorkspaceTurn);
            if(last==null)return scene;
            var turns=record.Turns.Where(t=>t.Discussion==last.Discussion).ToList();
            if(turns.Count==0 || last.Solo!=settings.Single)return scene;
            scene.Goal=turns[0].Message;
            for(int i=0;i<turns.Count;i++){
                var t=turns[i];int index=settings.Single?0:i%settings.Seats.Length;
                if(t.GroupFinal && !settings.Single){
                    var final=settings.Summary??seats[0];index=seats.FindIndex(s=>s.Service==final.Service && s.Model==final.Model);
                }
                if(index<0 || seats[index].Service!=t.Target)continue;
                scene.Next=index;scene.Members[index].Task=t.Phase;scene.Status=t.State;
                if(t.State=="處理中"){scene.InFlight=t.Discussion;scene.InFlightTarget=t.Target;}
                else{
                    var docs=files.Where(f=>f.Turn==t.Id).ToList();
                    var reportText=t.Reply??Loc.Notice(t.Note);
                    if(docs.Count==0)scene.Reports.Add(new CrewReport{Seat=index,Turn=t.Id,Phase=t.Phase,Text=reportText});
                    foreach(var doc in docs)scene.Reports.Add(new CrewReport{Seat=index,Turn=t.Id,Phase=t.Phase,Text=reportText,File=doc.Path});
                }
            }
            return scene;
        }
        private void PickWorkspacePerson()
        {
            var p=EnsureProject();var record=ViewRecord(p);
            if(UsesRoles(record)){InStudio(room=>room.PickPerson());return;}
            var team=WorkspaceScene(record,hub.Documents.List(p)).Members;var seats=SceneSeats();
            using(var d=new SeatAppearance(team,0)){
                if(d.ShowDialog(this)!=System.Windows.Forms.DialogResult.OK)return;
                if(settings.Avatars==null)settings.Avatars=new Dictionary<string,string>();
                foreach(var pair in d.Changes())settings.Avatars[AvatarKey(seats[pair.Key],pair.Key)]=pair.Value;
                SaveInput();if(crewPage!=null)crewPage.ReloadScene();
            }
        }
    }
}
