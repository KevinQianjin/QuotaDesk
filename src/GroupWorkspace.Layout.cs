using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed partial class GroupWorkspace
    {
        private bool presenting;
        private Rectangle restoredBounds;
        private FormWindowState restoredState;
        private readonly Surface teamPanel=new Surface {Name="TeamPanel",Visible=false,Padding=new Padding(15),Margin=new Padding(12,0,0,8)};
        private bool teamRequested;
        private void ToggleScreen()
        {
            if(activeView!=WorkspaceView.Studio && !presenting)return;
            SuspendLayout();
            try{
            if(!presenting){
                var screen=Screen.FromControl(this);
                restoredState=WindowState;restoredBounds=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;
                presenting=true;WindowState=FormWindowState.Normal;FormBorderStyle=FormBorderStyle.None;Bounds=screen.Bounds;
            }else{
                presenting=false;FormBorderStyle=FormBorderStyle.Sizable;WindowState=FormWindowState.Normal;
                Bounds=restoredBounds;WindowState=restoredState;
            }
            }finally{ResumeLayout(true);}
            fitWorkspace();
        }
        private void ToggleTeam()
        {
            if(openingHistory || preparing)return;
            if(activeView!=WorkspaceView.Conversation && activeView!=WorkspaceView.Studio){
                teamRequested=false;Navigate(WorkspaceView.Conversation);
            }
            if(!teamRequested){
                using(var g=CreateGraphics())if(ClientSize.Width<870*g.DpiX/96f){ConfigureTeam(false);return;}
                ListMembers();
            }
            teamRequested=!teamRequested;fitWorkspace();
        }
        private void ListMembers()
        {
            var record=Current==null?null:ViewRecord(Current);
            var state=WorkspaceScene(record,new RelayExport[0])??(record==null?null:record.Crew)??CrewState.Defaults(false);
            var grid=Ui.Table(1,4);Ui.Col(grid,-1);
            int line=Math.Max(40,Ui.Body.Height*2+10);
            Ui.Row(grid,line);Ui.Row(grid,-1);Ui.Row(grid,line+10);Ui.Row(grid,line+10);
            var title=Ui.Label(Loc.T("團隊")+"  ·  "+state.Members.Length,Ui.Heading,Ui.Ink);
            grid.Controls.Add(title,0,0);
            var list=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Margin=new Padding(0,8,0,8)};
            grid.Controls.Add(list,0,1);
            for(int i=state.Members.Length-1;i>=0;i--){
                var member=state.Members[i];int seat=i;
                var box=new Surface{BackColor=Ui.Pale,Dock=DockStyle.Top,Height=line*2,Padding=new Padding(10,8,10,8),Cursor=Cursors.Hand};
                var row=Ui.Table(2,2);Ui.Col(row,line);Ui.Col(row,-1);Ui.Row(row,-1);Ui.Row(row,-1);
                var mark=new PictureBox{Image=QuotaRing.Mark(member.Service),SizeMode=PictureBoxSizeMode.Zoom,
                    Margin=new Padding(1,6,9,6),Dock=DockStyle.Fill};
                row.Controls.Add(mark,0,0);row.SetRowSpan(mark,2);
                var name=Ui.Label(member.Service+"   ›",Ui.Bold,Ui.Pine);
                var role=Ui.Label(Loc.T(member.Role),Ui.Small,Ui.Muted);
                name.Name="TeamSeat"+i;
                row.Controls.Add(name,1,0);row.Controls.Add(role,1,1);box.Controls.Add(row);
                foreach(var control in new Control[]{row,box,name,role,mark})control.Click+=(s,e)=>Guard(()=>EditTeamSeat(seat));
                list.Controls.Add(box);
                if(i>0)list.Controls.Add(new Panel{Height=8,Dock=DockStyle.Top});
            }
            var edit=ActionButton("EditTeamRoles",Loc.English?"Edit roles":"編輯分工",false,()=>Guard(()=>EditTeamSeat(-1)));
            var done=ActionButton("TeamDone",Loc.T("完成"),true,ToggleTeam);
            foreach(var b in new[]{edit,done}){b.Dock=DockStyle.Fill;b.AutoSize=false;b.Margin=new Padding(0,5,0,5);}
            grid.Controls.Add(edit,0,2);grid.Controls.Add(done,0,3);
            teamPanel.SuspendLayout();
            try{while(teamPanel.Controls.Count!=0)teamPanel.Controls[0].Dispose();teamPanel.Controls.Add(grid);}
            finally{teamPanel.ResumeLayout(true);}
        }
        private void EditTeamSeat(int seat)
        {
            teamRequested=false;fitWorkspace();
            ConfigureTeam(false,seat);
        }
    }
}
