using System;
using System.Drawing;
using System.Windows.Forms;

namespace QuotaDesk
{
    // Navigation is built from the dashboard command list so shortcuts, accessibility
    // and the full settings window always point to the same actions.
    internal sealed class Preferences : Form
    {
        private readonly SegmentedBar language=new SegmentedBar("Language","English","繁體中文");
        private readonly SegmentedBar theme=new SegmentedBar("Theme","Windows","淺色","深色");
        private readonly TableLayoutPanel contents=Ui.Table(1,0);
        private readonly Panel scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Margin=Padding.Empty};
        private readonly Button[] sections;
        private readonly ContextMenuStrip menu;
        internal ToolStripItem Command;
        internal string Language { get{return language.SelectedIndex==1?"zh-TW":null;} }
        internal string Theme { get{return theme.SelectedIndex==1?"light":theme.SelectedIndex==2?"dark":null;} }

        internal Preferences(ContextMenuStrip source,DisplayOptions options)
        {
            menu=source;
            Ui.ConfigureForm(this,"設定",new Size(850,630));
            DoubleBuffered=true;MinimumSize=new Size(560,390);
            StartPosition=FormStartPosition.CenterParent;
            var root=Ui.Table(2,2);root.Padding=new Padding(24,16,24,24);
            Ui.Col(root,195);Ui.Col(root,-1);Ui.Row(root,72);Ui.Row(root,-1);
            root.Controls.Add(Ui.Label("設定",Ui.Large,Ui.Ink),0,0);
            var done=Ui.Button("完成",true,(s,e)=>DialogResult=DialogResult.OK);
            done.Anchor=AnchorStyles.Right;done.MinimumSize=new Size(112,40);done.Name="PreferencesDone";
            root.Controls.Add(done,1,0);AcceptButton=done;
            var nav=Ui.Table(1,menu.Items.Count+1);Ui.Col(nav,-1);nav.Margin=new Padding(0,6,14,0);
            sections=new Button[menu.Items.Count];
            for(int i=0;i<sections.Length;i++)
            {
                int n=i;Ui.Row(nav,52);
                var b=sections[i]=Ui.Button(menu.Items[i].Text,false,(s,e)=>SelectPage(n));
                b.AutoSize=false;b.Dock=DockStyle.Fill;b.Margin=new Padding(0,4,0,4);nav.Controls.Add(b,0,i);
            }
            Ui.Row(nav,-1);root.Controls.Add(nav,0,1);
            var body=new Surface{Padding=new Padding(24,16,18,16),CornerRadius=22};
            body.Controls.Add(scroll);contents.Dock=DockStyle.Top;contents.AutoSize=true;contents.AutoSizeMode=AutoSizeMode.GrowAndShrink;
            Ui.Col(contents,-1);scroll.Controls.Add(contents);root.Controls.Add(body,1,1);
            Controls.Add(root);language.SelectedIndex=options.Language=="zh-TW"?1:0;
            theme.SelectedIndex=options.Theme=="light"?1:options.Theme=="dark"?2:0;
            SelectPage(0);
        }
        private void AddRow(Control c,int logicalHeight)
        {
            float scale=1;
            if(IsHandleCreated)using(var g=CreateGraphics())scale=g.DpiX/96f;
            int row=contents.RowCount++;
            Ui.Row(contents,Math.Max(1,(int)Math.Ceiling(logicalHeight*scale)));
            contents.Controls.Add(c,0,row);
        }
        private void SelectPage(int page)
        {
            contents.SuspendLayout();
            try
            {
                for(int i=0;i<sections.Length;i++)((SoftButton)sections[i]).SetColors(i==page?ButtonTone.Primary:ButtonTone.Quiet);
                contents.Controls.Remove(language);contents.Controls.Remove(theme);
                while(contents.Controls.Count>0)contents.Controls[0].Dispose();
                contents.RowStyles.Clear();contents.RowCount=0;
                var group=(ToolStripMenuItem)menu.Items[page];
                AddRow(Ui.Label(group.Text,Ui.Heading,Ui.Ink),46);
                if(page==0)
                {
                    AddRow(Ui.Label(Loc.English?"Language":"介面語言",Ui.Bold,Ui.Ink),34);AddRow(language,54);
                    AddRow(Ui.Label("色彩主題",Ui.Bold,Ui.Ink),40);AddRow(theme,54);
                    AddRow(new Panel{Dock=DockStyle.Bottom,Height=1,BackColor=Ui.Line},18);
                }
                foreach(ToolStripItem item in group.DropDownItems)
                {
                    ToolStripItem command=item;
                    var b=Ui.Button(item.Text,false,(s,e)=>{Command=command;DialogResult=DialogResult.OK;});
                    b.Name=item.Name;b.AutoSize=false;b.Dock=DockStyle.Fill;b.Margin=new Padding(0,5,0,3);
                    AddRow(b,48);
                }
            }
            finally{contents.ResumeLayout(true);scroll.AutoScrollPosition=Point.Empty;}
        }
        protected override bool ProcessCmdKey(ref Message m,Keys k)
        {
            if(k==Keys.Escape){DialogResult=DialogResult.Cancel;return true;}
            return base.ProcessCmdKey(ref m,k);
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing){language.Dispose();theme.Dispose();}
            base.Dispose(disposing);
        }
    }
}
