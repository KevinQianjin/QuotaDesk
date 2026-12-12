using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class RelayPacketPart
    {
        internal string Title,Body,Kind,Hash;
        public override string ToString(){return Hash==null?Loc.T(Title):Title;}
    }

    internal sealed class RelayPacketPreview : UserControl
    {
        private readonly ListBox index=new ListBox {Name="PreviewContents",Dock=DockStyle.Fill,IntegralHeight=false,BorderStyle=BorderStyle.None,AccessibleName=Loc.T("交接內容目錄"),DrawMode=DrawMode.OwnerDrawFixed};
        private readonly RichTextBox reader=new RichTextBox {Name="FormattedHandoff",Dock=DockStyle.Fill,ReadOnly=true,DetectUrls=false,BorderStyle=BorderStyle.None,AccessibleName=Loc.T("所選內容")};
        private string lastKind,lastTitle;
        private readonly ComboBox compact=new SettingsChoice{Name="CompactContents",AccessibleName=Loc.T("選擇交接內容"),DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Top};
        private List<RelayPacketPart> sections=new List<RelayPacketPart>();

        internal RelayPacketPreview()
        {
            Dock=DockStyle.Fill;BackColor=Ui.Card;
            var split=Ui.Table(2,1);Ui.Col(split,-30);Ui.Col(split,-70);Ui.Row(split,-1);
            var side=Ui.Table(1,2);Ui.Col(side,-1);Ui.Row(side,31);Ui.Row(side,-1);side.Padding=new Padding(8);side.BackColor=Ui.Pale;side.Margin=Padding.Empty;
            side.Controls.Add(Ui.Label(Loc.T("傳送內容"),Ui.Bold,Ui.Ink),0,0);side.Controls.Add(index,0,1);
            var body=new Panel{Dock=DockStyle.Fill,BackColor=Ui.Card,Padding=new Padding(18,12,14,10)};
            body.Controls.Add(reader);body.Controls.Add(compact);compact.Visible=false;index.BackColor=Ui.Pale;index.ForeColor=Ui.Ink;
            reader.BackColor=Ui.Card;reader.ForeColor=Ui.Ink;
            split.Controls.Add(side,0,0);split.Controls.Add(body,1,0);Controls.Add(split);
            index.ItemHeight=Math.Max(36,index.Font.Height+16);index.DrawItem+=DrawItem;
            index.SelectedIndexChanged+=(s,e)=>{if(compact.Items.Count==index.Items.Count)compact.SelectedIndex=index.SelectedIndex;Render();};
            compact.SelectedIndexChanged+=(s,e)=>{if(compact.SelectedIndex>=0)index.SelectedIndex=compact.SelectedIndex;};
            Action fit=()=>{
                bool narrow=ClientSize.Width<TextRenderer.MeasureText(Loc.T("工作交接預覽"),Ui.Body).Width*5;
                side.Visible=!narrow;compact.Visible=narrow;split.ColumnStyles[0].Width=narrow?0:30;
                split.ColumnStyles[1].Width=narrow?100:70;
            };
            SizeChanged+=(s,e)=>fit();HandleCreated+=(s,e)=>fit();
        }
        private void DrawItem(object sender,DrawItemEventArgs e)
        {
            if(e.Index<0 || e.Index>=index.Items.Count)return;
            var item=(RelayPacketPart)index.Items[e.Index];bool selected=(e.State&DrawItemState.Selected)!=0;
            var rect=Rectangle.Inflate(e.Bounds,-2,-2);
            using(var background=new SolidBrush(Ui.Pale))e.Graphics.FillRectangle(background,e.Bounds);
            if(selected && rect.Width>8 && rect.Height>8)
                using(var shape=Ui.Rounded(rect,7))
                using(var fill=new SolidBrush(Ui.ColorPair(0xDDE6F7,0x364660)))e.Graphics.FillPath(fill,shape);
            var label=Rectangle.Inflate(rect,-8,0);
            if(item.Hash!=null)
            {
                var icon=new Rectangle(label.X,label.Top+(label.Height-14)/2,11,14);
                using(var pen=new Pen(Ui.Muted)){e.Graphics.DrawRectangle(pen,icon);e.Graphics.DrawLine(pen,icon.X+3,icon.Y+5,icon.Right-2,icon.Y+5);e.Graphics.DrawLine(pen,icon.X+3,icon.Y+9,icon.Right-4,icon.Y+9);}
                label.X+=19;label.Width-=19;
            }
            TextRenderer.DrawText(e.Graphics,item.ToString(),selected?Ui.Bold:Ui.Body,label,Ui.Ink,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine);
            if(index.Focused && (e.State&DrawItemState.Focus)!=0)ControlPaint.DrawFocusRectangle(e.Graphics,rect,Ui.Muted,Ui.Pale);
        }
        internal void Present(List<RelayPacketPart> parts,string instruction)
        {
            sections=new List<RelayPacketPart>(parts);
            if(instruction!=null)sections.Add(new RelayPacketPart{Title=Loc.T("模型指示"),Kind="接手規則",Body=instruction});
            index.BeginUpdate();
            try
            {
                compact.Items.Clear();index.Items.Clear();foreach(var part in sections){index.Items.Add(part);compact.Items.Add(part);}
                int at=sections.FindIndex(s=>s.Title==lastTitle && s.Kind==lastKind);
                if(sections.Count>0)index.SelectedIndex=Math.Max(0,at);
            }
            finally{index.EndUpdate();}
            Render();
        }
        internal void Waiting(string message)
        {
            sections.Clear();compact.Items.Clear();index.Items.Clear();reader.Clear();reader.Text=message;
        }
        private void Put(string value,Font font,Color color)
        {
            reader.Select(reader.TextLength,0);
            reader.SelectionFont=font;reader.SelectionColor=color;reader.AppendText(value??"");
        }
        private void Body(RelayPacketPart part)
        {
            string body=part.Body??"";
            bool conversation=part.Kind=="對話文字",diff=part.Kind=="檔案差異";
            bool markdown=part.Hash!=null && part.Title.EndsWith(".md",StringComparison.OrdinalIgnoreCase);
            if(body.Length>16000 || !(conversation || diff || markdown)){Put(body,Ui.Body,Ui.Ink);return;}
            string[] lines=body.Replace("\r\n","\n").Split('\n');
            if(lines.Length>220){Put(body,Ui.Body,Ui.Ink);return;}
            for(int i=0;i<lines.Length;i++)
            {
                string row=lines[i];Font font=Ui.Body;Color color=Ui.Ink;
                if(conversation && (row.StartsWith("userMessage · ") || row.StartsWith("agentMessage · ")))
                {
                    int at=row.IndexOf(" · ",StringComparison.Ordinal);
                    Put((row.StartsWith("userMessage")?Loc.T("你"):"Codex")+"　",Ui.Bold,Ui.Pine);row=row.Substring(at+3);
                }
                else if(diff)
                {
                    if(row.StartsWith("@@")){font=Ui.Bold;color=Ui.Muted;}
                    else if(row.StartsWith("+"))color=Ui.ColorPair(0x19714E,0x8FE2BC);
                    else if(row.StartsWith("-"))color=Ui.Error;
                }
                else if(markdown && row.StartsWith("#"))
                {
                    string title=row.TrimStart('#');int level=row.Length-title.Length;
                    if(level<=6 && title.StartsWith(" ")){row=title.TrimStart();font=Ui.Bold;color=Ui.Pine;}
                }
                Put(row+(i+1<lines.Length?Environment.NewLine:""),font,color);
            }
        }
        private void Render()
        {
            var part=index.SelectedItem as RelayPacketPart;if(part==null)return;
            lastTitle=part.Title;lastKind=part.Kind;
            reader.BackColor=Ui.Card;reader.HideSelection=true;reader.Clear();
            string line=Environment.NewLine;
            Put(Loc.T(part.Kind)+line,Ui.Small,Ui.Muted);
            Put(part.ToString()+line,Ui.Heading,Ui.Ink);
            if(part.Kind=="接手規則")Put(Loc.T("這段指示會隨工作內容傳送，要求模型回傳所選檔案的修訂。")+line+line,Ui.Small,Ui.Muted);
            Body(part);
            if(part.Kind=="工作摘要")
            {
                var files=sections.Where(x=>x.Hash!=null).ToList();
                Put(line+line+files.Count+Loc.T(" 個工作檔案")+line,Ui.Bold,Ui.Pine);
                foreach(var file in files)Put("•  "+file.Title+line,Ui.Body,Ui.Ink);
                var context=sections.Find(x=>x.Kind=="對話文字");
                if(context!=null)
                {
                    var excerpt=context.Body.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).LastOrDefault()??"";
                    if(excerpt.StartsWith("agentMessage · "))excerpt="Codex · "+excerpt.Substring("agentMessage · ".Length);
                    else if(excerpt.StartsWith("userMessage · "))excerpt=Loc.T("你 · ")+excerpt.Substring("userMessage · ".Length);
                    Put(line+Loc.T("對話節錄")+line,Ui.Bold,Ui.Pine);Put(excerpt.Length>135?excerpt.Substring(0,135)+"…":excerpt,Ui.Body,Ui.Ink);
                }
            }
            if(part.Hash!=null)Put(Environment.NewLine+Environment.NewLine+"SHA-256 "+part.Hash,Ui.Small,Ui.Muted);
            reader.Select(0,0);reader.ScrollToCaret();
        }
    }
}
