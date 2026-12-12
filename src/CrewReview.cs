using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace QuotaDesk
{
    // Keep the evidence reference on the report. A later revision may use a different
    // file path or replace the content; highlights must refer to the reviewed version.
    internal static class CrewReview
    {
        internal static List<Tuple<int,string>> Matches(string feedback,string text)
        {
            var hits=new List<Tuple<int,string>>();
            foreach(Match m in Regex.Matches(feedback??"","[「“『\"]([^「」“”『』\"\\r\\n]{3,180})[」”』\"]")){
                string phrase=m.Groups[1].Value.Trim();
                if(phrase.Length<3)continue;
                int at=text.IndexOf(phrase,StringComparison.Ordinal);
                if(at<0 || hits.Any(x=>x.Item1==at) || text.IndexOf(phrase,at+1,StringComparison.Ordinal)>=0)continue;
                hits.Add(Tuple.Create(at,phrase));if(hits.Count==24)break;
            }
            return hits;
        }
        internal static bool Inspect(IWin32Window parent,RelayController hub,RelayProject p,CrewReport report,bool editable)
        {
            var record=hub.Cards.Read(p,false);
            var turn=record.Turns.LastOrDefault(t=>t.Id==report.Turn);
            string feedback=CrewDirector.DisplayVerdict(turn==null?report.Text:hub.Cards.FullReply(p,turn));
            string file=null,caption=report.Coverage??Loc.T("僅有發言");
            if(!string.IsNullOrEmpty(report.Evidence)){
                var history=new DocumentEditions(hub.Store,p);var all=history.List();
                var edition=all.LastOrDefault(x=>x.Hash==report.Evidence && x.Turn==report.Writer);
                if(edition!=null){
                    file=history.Read(edition);
                    caption=edition.Name+Loc.T("   ·   第 ")+(all.TakeWhile(e=>e!=edition).Count(e=>e.Key==edition.Key)+1)+Loc.T(" 版   ·   ")+caption;
                }else{
                    var row=hub.Documents.List(p).FirstOrDefault(f=>f.Turn==report.Writer && f.Hash==report.Evidence);
                    if(row!=null && File.Exists(row.Path)){
                        string path=hub.Documents.PathFor(p,row.Path);
                        if(RelayFiles.Digest(path)==report.Evidence){
                            string text=RelayFiles.Content(path,true);
                            if(RelayFiles.Digest(path)==report.Evidence){file=text;caption=Path.GetFileName(path)+"   ·   "+caption;}
                        }
                    }
                }
            }
            using(var dialog=new Form{MinimumSize=new Size(560,445)}){
                var grid=QuotaToolUi.Layout(dialog,Loc.T("驗核紀錄"),new Size(810,610),55,-39,45,-61,57);
                var title=new CommandStrip();grid.Controls.Add(title,0,0);
                var header=Ui.Label(caption,Ui.Heading,Ui.Ink);header.AutoEllipsis=true;
                var status=Ui.Label((turn==null?report.Phase:turn.Target)+"   ·   "+report.Decision,Ui.Bold,report.Decision=="通過"?Ui.Pine:Ui.Warning);
                title.Add(status);title.Add(header,150,true);
                var note=Reader("ReviewFeedback");var parsed=ReplyDocument.Parse(feedback??"");parsed.Show(note,0,parsed.Text);
                var notes=new Surface{CornerRadius=15,Padding=new Padding(17,14,14,12)};
                notes.Controls.Add(note);grid.Controls.Add(notes,0,1);
                var raw=Reader("ReviewSource");raw.Text=file??Loc.T("驗核時未附交付正文，或本機已無相符版本。");
                var hits=file==null?new List<Tuple<int,string>>():Matches(feedback,raw.Text);
                var selector=new SettingsChoice{Name="ReviewLocation",DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill};
                foreach(var hit in hits)selector.Items.Add(Loc.T("問題 ")+(selector.Items.Count+1)+"　"+RelayJson.Short(hit.Item2,68));
                if(!hits.Any())selector.Items.Add(Loc.T("未找到可唯一定位的引文，請對照驗核意見。"));
                selector.Enabled=hits.Count>1;
                selector.SelectedIndexChanged+=(s,e)=>{
                    if(selector.SelectedIndex<0 || !hits.Any())return;
                    var hit=hits[selector.SelectedIndex];raw.Select(hit.Item1,hit.Item2.Length);raw.ScrollToCaret();
                };
                var original=new Surface{CornerRadius=15,Padding=new Padding(17,14,14,12)};
                original.Controls.Add(raw);grid.Controls.Add(selector,0,2);grid.Controls.Add(original,0,3);
                dialog.Shown+=(s,e)=>selector.SelectedIndex=0;
                var bar=new CommandStrip();grid.Controls.Add(bar,0,4);
                bar.Add(WorkspaceFileUi.Button("DismissReview",Loc.T("返回工作"),false,dialog.Close),0,false,true);
                if(editable)bar.Add(WorkspaceFileUi.Button("ReviseDelivery",Loc.T("交回執行者修正…"),true,()=>{dialog.DialogResult=DialogResult.Retry;dialog.Close();}));
                return dialog.ShowDialog(parent)==DialogResult.Retry;
            }
        }
        private static RichTextBox Reader(string name)
        {
            return new RichTextBox{Name=name,HideSelection=false,ReadOnly=true,DetectUrls=false,BackColor=Ui.Card,
                ForeColor=Ui.Ink,BorderStyle=BorderStyle.None,Dock=DockStyle.Fill,Font=Ui.Body};
        }
    }
}
