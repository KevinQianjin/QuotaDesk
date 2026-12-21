using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Drawing;
using System.Reflection;
[assembly: AssemblyVersion("4.3.0.0")]
[assembly: AssemblyFileVersion("4.3.0.0")]
[assembly: AssemblyInformationalVersion("4.3.0")]
[assembly: AssemblyCopyright("Copyright © 2026 CHEN Qianjin")]
[assembly: AssemblyCompany("CHEN Qianjin")]
[assembly: AssemblyProduct("QuotaDesk")]
[assembly: AssemblyTitle("QuotaDesk Antigravity Check")]
namespace QuotaDesk
{
    internal static class AntigravityCheck
    {
        internal static string Report(string home)
        {
            var reader=new AntigravityReader();
            var rows=reader.Collect(home,CancellationToken.None);
            var s=reader.Last;var b=new StringBuilder();
            b.AppendLine("Antigravity   ·   "+Application.ProductVersion+"   ·   Read only / 唯讀");
            b.AppendLine("App "+s.clients[0]+"     CLI "+s.clients[1]+"     IDE "+s.clients[2]);
            b.AppendLine("Recent files 近期檔案 "+s.files+" / "+s.found+"    Steps 模型步驟 "+rows.Length);
            b.AppendLine("Missing model 未取得型號 "+s.missing+"    Invalid 未辨識 "+s.invalid+"    Partial 未完成 "+s.incomplete);
            b.AppendLine("Skipped paths 略過路徑 "+s.skipped+"    Scan limits reached 達檢查上限 "+(s.limited>0));
            b.AppendLine("Effort 強度 "+rows.Count(x=>x.effort!=null)+"    Invocation IDs 呼叫編號 "+rows.Count(x=>x.invocation!=null));
            b.AppendLine("Hook configuration 設定檔 "+(File.Exists(Path.Combine(home,"config","hooks.json"))?"present / 已存在":"not found / 未找到"));
            b.AppendLine("Local metadata only. A hook requires live validation.\r\n僅統計本機資料。需收到實際事件才能確認 Hooks 可用。\r\n");
            foreach(var group in rows.GroupBy(x=>new{x.origin,x.thread})){
                var list=group.OrderBy(x=>x.step).ToArray();
                int changes=list.Skip(1).Where((x,i)=>x.model!=list[i].model).Count();
                b.AppendLine(group.Key.origin+"   ·   "+group.Key.thread.Substring(0,8)+"   ·   "+list.Length+" steps");
                b.AppendLine("  "+String.Join(" / ",list.Select(x=>x.model).Distinct().Take(10)));
                b.AppendLine("  Changes 變更 "+changes+"    Errors 錯誤 "+list.Count(x=>x.state=="failed"));
            }
            b.AppendLine("\r\nUp to 32 files, 1 MiB per tail, 12 MiB per scan.\r\n最多 32 份近期檔案，每份末尾 1 MiB，每次上限 12 MiB。");
            return b.ToString();
        }
        [STAThread]
        private static void Main(string[] args){
            if(args.Length==1 && args[0]=="--report"){Console.Write(Report(AntigravityReader.Home));return;}
            Application.EnableVisualStyles();
            using(var form=new Form{Text="Antigravity Check  ·  QuotaDesk",Size=new Size(730,540),StartPosition=FormStartPosition.CenterScreen}){
                var body=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Font=new Font("Segoe UI",11),
                    Text="Check recent Antigravity App, CLI and IDE transcript metadata under .gemini. No network requests or saved reports.\r\n\r\n唯讀檢查 .gemini 內桌面版、CLI 及 IDE 的近期對話記錄欄位。不連網、不保存報告。"};
                var check=new Button{Text="Check locally   /   開始本機檢查",Dock=DockStyle.Bottom,Height=52};
                check.Click+=async(s,e)=>{
                    check.Enabled=false;
                    try{body.Text=await Task.Run(()=>Report(AntigravityReader.Home));}
                    catch(Exception){body.Text="Could not read the local folders. 無法讀取本機資料夾。";}
                    finally{check.Enabled=true;}
                };
                form.Controls.Add(body);form.Controls.Add(check);Application.Run(form);
            }
        }
    }
}
