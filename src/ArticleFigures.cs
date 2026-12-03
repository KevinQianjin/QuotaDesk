using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class ArticleFigures : Form
    {
        private readonly Font mono=new Font(FontFamily.GenericMonospace,Ui.Body.Size);
        internal ArticleFigures(ReplyDocument document)
        {
            var grid=QuotaToolUi.Layout(this,"圖表檢視",new Size(820,510),50,-1,45);
            MinimumSize=new Size(370,290);FormBorderStyle=FormBorderStyle.Sizable;
            var choose=new ComboBox{Name="FigureList",DropDownStyle=ComboBoxStyle.DropDownList,Anchor=AnchorStyles.Left|AnchorStyles.Right,Font=Ui.Body};
            for(int i=0;i<document.Blocks.Count;i++)choose.Items.Add((i+1)+"  "+document.Blocks[i].Name);
            grid.Controls.Add(choose,0,0);
            var panel=new Panel{Dock=DockStyle.Fill,BackColor=Ui.Card,Padding=new Padding(10)};grid.Controls.Add(panel,0,1);
            var table=new DataGridView{Name="FigureTable",Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,
                AllowUserToResizeRows=false,BackgroundColor=Ui.Card,BorderStyle=BorderStyle.None,GridColor=Ui.Line,VirtualMode=true,AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders,
                CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal,EnableHeadersVisualStyles=false,ClipboardCopyMode=DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText};
            table.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{Font=Ui.Bold,BackColor=Ui.Pale,ForeColor=Ui.Ink,Padding=new Padding(6)};
            table.DefaultCellStyle=new DataGridViewCellStyle{Font=Ui.Body,ForeColor=Ui.Ink,BackColor=Ui.Card,Padding=new Padding(6),WrapMode=DataGridViewTriState.True};
            var drawing=new RichTextBox{Name="FigureText",Dock=DockStyle.Fill,ReadOnly=true,DetectUrls=false,
                WordWrap=false,ScrollBars=RichTextBoxScrollBars.Both,Font=mono,ForeColor=Ui.Ink,BackColor=Ui.Card,BorderStyle=BorderStyle.None};
            panel.Controls.Add(table);panel.Controls.Add(drawing);
            ReplyDocument.ReadingBlock active=null;
            table.CellValueNeeded+=(s,e)=>{if(active==null || e.RowIndex+1>=active.Rows.Count)return;var row=active.Rows[e.RowIndex+1];e.Value=e.ColumnIndex<row.Length?row[e.ColumnIndex]:"";};
            choose.SelectedIndexChanged+=(s,e)=>{
                active=document.Blocks[choose.SelectedIndex];int columns=active.Rows.Count==0?0:active.Rows.Max(r=>r.Length);
                bool asTable=active.Table && columns>0 && columns<=48;table.Visible=asTable;drawing.Visible=!asTable;
                if(!asTable){drawing.Text=string.Join("\n",active.Rows.Select(r=>string.Join("\t",r)));drawing.Select(0,0);drawing.BringToFront();return;}
                table.RowCount=0;table.Columns.Clear();var titles=active.Rows[0];
                for(int n=0;n<columns;n++)
                {
                    var col=new DataGridViewTextBoxColumn{HeaderText=n<titles.Length?titles[n]:"",SortMode=DataGridViewColumnSortMode.NotSortable};
                    int measured=active.Rows.Take(24).Where(r=>n<r.Length).Select(r=>TextRenderer.MeasureText(RelayJson.Short(r[n],80),Ui.Body).Width).DefaultIfEmpty(80).Max();
                    col.Width=Math.Max(Ui.Body.Height*4,Math.Min(Ui.Body.Height*18,measured+24));table.Columns.Add(col);
                }
                table.RowCount=active.Rows.Count-1;table.BringToFront();
            };
            choose.SelectedIndex=0;var close=QuotaToolUi.CloseButton(this);grid.Controls.Add(close,0,2);CancelButton=close;
        }
        protected override void Dispose(bool disposing){base.Dispose(disposing);if(disposing)mono.Dispose();}
    }
}
