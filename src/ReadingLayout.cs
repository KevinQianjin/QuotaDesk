using System;
using System.Drawing;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static class ReadingLayout
    {
        // Keep the action row reachable while the options adapt to the desktop's available height.
        internal static void PinActions(Form form, TableLayoutPanel content, int flexibleRow, int minimumReadingHeight)
        {
            int last=content.RowCount-1;
            Control actions=content.GetControlFromPosition(0,last);
            content.Controls.Remove(actions);
            content.RowStyles[last].Height=0;
            var outer=Ui.Table(1,2);Ui.Col(outer,-1);Ui.Row(outer,-1);Ui.Row(outer,52);
            outer.Padding=new Padding(12,8,12,8);
            var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Margin=Padding.Empty};
            content.Padding=Padding.Empty;content.Dock=DockStyle.None;
            form.Controls.Remove(content);scroll.Controls.Add(content);
            outer.Controls.Add(scroll,0,0);outer.Controls.Add(actions,0,1);form.Controls.Add(outer);
            bool measuring=false;
            Action fit=()=>{
                if(measuring || scroll.ClientSize.Width<1)return;
                measuring=true;
                try
                {
                    float scale;using(var g=form.CreateGraphics())scale=g.DpiY/96f;
                    int total=(int)Math.Ceiling(minimumReadingHeight*scale);
                    for(int i=0;i<last;i++)
                    {
                        if(i==flexibleRow)continue;
                        var row=content.RowStyles[i];
                        if(row.SizeType!=SizeType.Absolute || row.Height<=0)continue;
                        total+=(int)Math.Ceiling(row.Height);
                    }
                    int height=Math.Max(total,scroll.ClientSize.Height);
                    int full=scroll.ClientSize.Width+(scroll.VerticalScroll.Visible?SystemInformation.VerticalScrollBarWidth:0);
                    int width=Math.Max(1,full-(total>scroll.ClientSize.Height?SystemInformation.VerticalScrollBarWidth:0));
                    content.Size=new Size(width,height);
                    scroll.AutoScrollMinSize=new Size(0,total);
                }
                finally{measuring=false;}
            };
            scroll.ClientSizeChanged+=(s,e)=>fit();form.Shown+=(s,e)=>fit();
        }
    }
}
