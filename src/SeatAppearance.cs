using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class CastCard : Button
    {
        private static readonly int[] Tints={0xc1adce,0xadc0ca,0xadc6ac,0xd4b598,0x98b7ad,0xd1bb8c};
        internal readonly Bitmap portrait;
        private readonly Color top,bottom;
        internal bool Chosen;
        internal CastCard(int index)
        {
            Name="Avatar"+StudioCast.Ids[index];Text=AccessibleName=Loc.T(StudioCast.Names[index]);
            AccessibleRole=AccessibleRole.RadioButton;Dock=DockStyle.Fill;Cursor=Cursors.Hand;
            Margin=new Padding(5);DoubleBuffered=true;Font=Ui.Bold;
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.ResizeRedraw,true);
            var tint=StudioRenderer.ColorOf(Tints[index]);
            top=Ui.Blend(Ui.Card,tint,Ui.Dark?.13f:.24f);bottom=Ui.Blend(Ui.Card,tint,Ui.Dark?.27f:.50f);
            using(var r=new StudioRenderer(384,321,new StudioFloor(1),index%2==0?.24:-.22,.10,1)){
                r.PortraitView();r.ClearGradient(top.ToArgb()&0xffffff,bottom.ToArgb()&0xffffff);
                var p=StudioPose.Seated(new StudioFrame(new StudioPoint(),0),Loc.T("轉身"));p.Stand=1;
                StudioPeople.Draw(r,p,index,.45,new StudioPoint(),index);portrait=new Bitmap(r.Image());
            }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;g.Clear(Ui.BackgroundOf(this));if(Width<10 || Height<10)return;
            g.SmoothingMode=SmoothingMode.AntiAlias;float unit=g.DpiX/96;
            var bounds=new RectangleF(2,2,Width-4,Height-4);
            using(var path=Ui.Rounded(bounds,14*unit))
            using(var fade=new LinearGradientBrush(bounds,top,bottom,90))
            using(var border=new Pen(Chosen?Ui.Pine:Ui.Line,Chosen?2.5f*unit:1f*unit)){
                var save=g.Save();g.SetClip(path);g.FillPath(fade,path);
                int labelH=Math.Min(Height/2,Math.Max(Font.Height+10,(int)(31*unit)));
                var imageBox=new RectangleF(0,0,Width,Height-labelH+3);
                // Cover the gradient with the original portrait background at the same vertical scale.
                g.DrawImage(portrait,imageBox,new RectangleF(0,0,1,portrait.Height),GraphicsUnit.Pixel);
                float factor=Math.Min(imageBox.Width/portrait.Width,imageBox.Height/portrait.Height);
                float w=portrait.Width*factor,h=portrait.Height*factor;
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.DrawImage(portrait,(Width-w)/2,imageBox.Bottom-h,w,h);
                var label=new Rectangle(2,Height-labelH,Width-4,labelH);
                using(var paper=new SolidBrush(Ui.Card))g.FillRectangle(paper,label);
                TextRenderer.DrawText(g,Text,Font,label,Ui.Ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
                g.Restore(save);g.DrawPath(border,path);
            }
            if(Chosen){
                float size=Math.Max(13,18*unit),x=Width-size-8*unit,y=8*unit;
                using(var fill=new SolidBrush(Ui.Pine))g.FillEllipse(fill,x,y,size,size);
                using(var pen=new Pen(Ui.Dark?Ui.Page:Color.White,1.8f*unit)){
                    pen.StartCap=pen.EndCap=LineCap.Round;
                    g.DrawLines(pen,new[]{new PointF(x+size*.23f,y+size*.52f),new PointF(x+size*.44f,y+size*.72f),new PointF(x+size*.78f,y+size*.31f)});
                }
            }
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,new Rectangle(6,6,Width-12,Height-12));
        }
        protected override void Dispose(bool disposing){if(disposing && portrait!=null)portrait.Dispose();base.Dispose(disposing);}
    }

    internal sealed partial class SeatAppearance : Form
    {
        private readonly ComboBox seats=new SettingsChoice{Name="AppearanceSeat",DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill};
        private readonly CastCard[] cards=new CastCard[StudioCast.Ids.Length];
        private readonly string[] original,selected;
        internal int Seat {get{return seats.SelectedIndex;}}
        internal string Avatar {get{return selected[Seat];}}
        internal Dictionary<int,string> Changes()
        {return Enumerable.Range(0,selected.Length).Where(i=>selected[i]!=original[i]).ToDictionary(i=>i,i=>selected[i]);}

        internal SeatAppearance(CrewMember[] team,int current,bool fixedSeat=false)
        {
            Name="SeatAppearance";original=team.Select(m=>m.Avatar).ToArray();selected=(string[])original.Clone();
            var grid=QuotaToolUi.Layout(this,Loc.T("選擇席位人物"),new Size(656,520),44,-1,52);
            FormBorderStyle=FormBorderStyle.Sizable;MinimumSize=new Size(395,316);
            var head=Ui.Table(2,1);Ui.Col(head,85);Ui.Col(head,-1);Ui.Row(head,-1);grid.Controls.Add(head,0,0);
            head.Controls.Add(Ui.Label(Loc.T("模型席位"),Ui.Bold,Ui.Ink),0,0);
            foreach(var member in team)seats.Items.Add(Loc.T(member.Role)+" · "+member.Service);
            seats.Enabled=!fixedSeat;seats.AccessibleName=Loc.T("模型席位");seats.Dock=DockStyle.None;seats.Anchor=AnchorStyles.Left|AnchorStyles.Right;head.Controls.Add(seats,1,0);
            var gallery=Ui.Table(3,2);gallery.Name="AppearanceChoices";for(int i=0;i<3;i++)Ui.Col(gallery,-1);
            Ui.Row(gallery,-1);Ui.Row(gallery,-1);grid.Controls.Add(gallery,0,1);
            for(int i=0;i<cards.Length;i++){
                int choice=i;var card=new CastCard(i);cards[i]=card;gallery.Controls.Add(card,i%3,i/3);
                card.Click+=(s,e)=>{selected[Seat]=StudioCast.Ids[choice];Highlight();};
            }
            seats.SelectedIndexChanged+=(s,e)=>Highlight();seats.SelectedIndex=Math.Max(0,Math.Min(team.Length-1,current));
            var bar=new CommandStrip();grid.Controls.Add(bar,0,2);
            bar.Add(WorkspaceFileUi.Button("DefaultAppearance",Loc.T("席位預設"),false,()=>{selected[Seat]=null;Highlight();}));
            var cancel=WorkspaceFileUi.Button("CancelAppearance",Loc.T("取消"),false,()=>DialogResult=DialogResult.Cancel);bar.Add(cancel,0,false,true);CancelButton=cancel;
            var apply=WorkspaceFileUi.Button("ApplyAppearance",Loc.T("套用人物"),true,()=>DialogResult=DialogResult.OK);bar.Add(apply);AcceptButton=apply;
            bar.MetricsChanged+=()=>{if(IsHandleCreated && bar.Width>0)grid.RowStyles[2].Height=bar.RequiredHeight(bar.Width)+10;};
        }
        private void Highlight()
        {
            if(Seat<0)return;
            int chosen=StudioCast.Index(selected[Seat]);if(chosen<0)chosen=Math.Min(cards.Length-1,Seat);
            for(int i=0;i<cards.Length;i++){cards[i].Chosen=i==chosen;cards[i].AccessibleDescription=i==chosen?Loc.T("已選取"):null;cards[i].Invalidate();}
        }
    }
}
