using System;
using System.Drawing;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class SeatAppearance : Form
    {
        private readonly ComboBox seats=new SettingsChoice{Name="AppearanceSeat",DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill};
        private readonly ListBox choices=new ListBox{Name="AppearanceChoices",Dock=DockStyle.Fill,IntegralHeight=false,BorderStyle=BorderStyle.None};
        internal int Seat {get{return seats.SelectedIndex;}}
        internal string Avatar {get{return choices.SelectedIndex<=0?null:((Scholar)(choices.SelectedIndex-1)).ToString();}}

        internal SeatAppearance(CrewMember[] team,int selected,bool fixedSeat=false)
        {
            Name="SeatAppearance";
            var grid=QuotaToolUi.Layout(this,"選擇席位人物",new Size(540,359),43,-1,55);
            FormBorderStyle=FormBorderStyle.Sizable;MinimumSize=new Size(362,268);
            foreach(var member in team)seats.Items.Add(member.Role+" · "+member.Service);seats.Enabled=!fixedSeat;
            seats.AccessibleName="模型席位";grid.Controls.Add(seats,0,0);
            var split=Ui.Table(2,1);Ui.Col(split,-38);Ui.Col(split,-62);Ui.Row(split,-1);grid.Controls.Add(split,0,1);
            choices.Items.Add("席位預設");choices.Items.AddRange(ScholarArt.Names);choices.AccessibleName="人物外觀";split.Controls.Add(choices,0,0);
            var preview=new PictureBox{Name="AvatarPreview",AccessibleName="3D 人物預覽",SizeMode=PictureBoxSizeMode.Zoom,Dock=DockStyle.Fill,BackColor=Ui.Card};split.Controls.Add(preview,1,0);
            Action draw=()=>{
                if(Seat<0 || choices.SelectedIndex<0)return;
                int index=choices.SelectedIndex==0?Math.Min(5,Seat):choices.SelectedIndex-1;
                using(var renderer=new StudioRenderer(310,268,new StudioFloor(1),.17,.09,1)){
                    renderer.PortraitView();renderer.Clear(Ui.Dark);
                    var pose=StudioPose.Seated(new StudioFrame(new StudioPoint(),0),"等候");
                    StudioPeople.Draw(renderer,pose,Seat,0,new StudioPoint(),index);
                    var old=preview.Image;preview.Image=new Bitmap(renderer.Image());if(old!=null)old.Dispose();
                }
            };
            seats.SelectedIndexChanged+=(s,e)=>{
                int id=Array.IndexOf(Enum.GetNames(typeof(Scholar)),team[Seat].Avatar)+1;
                if(choices.SelectedIndex==id)draw();else choices.SelectedIndex=id;
            };
            choices.SelectedIndexChanged+=(s,e)=>draw();
            seats.SelectedIndex=Math.Max(0,Math.Min(team.Length-1,selected));
            var bar=new CommandStrip();grid.Controls.Add(bar,0,2);
            var cancel=WorkspaceFileUi.Button("CancelAppearance","取消",false,()=>DialogResult=DialogResult.Cancel);bar.Add(cancel,0,false,true);CancelButton=cancel;
            var apply=WorkspaceFileUi.Button("ApplyAppearance","套用人物",true,()=>DialogResult=DialogResult.OK);bar.Add(apply);AcceptButton=apply;
            preview.Disposed+=(s,e)=>{if(preview.Image!=null)preview.Image.Dispose();};
        }
    }
}
