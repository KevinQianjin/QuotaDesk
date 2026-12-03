using System;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static partial class Tests
    {
        private static void CheckReplyFormatting()
        {
            string code=@"var pattern = ""C:\src\*.cs""; // **literal** a * b {value}";
            string raw=string.Join("\r\n",new[]{
                "## 試用計畫","", @"\* **第一步**與\*\*第二步\*\*","> 請先看 _日期_。",
                "```csharp",code,"```","",
                "請讀 [**指南**](https://example.test/guide) 與 `file_name`。","| 項目 | 進度 |","| --- | :---: |","| 工作甲 | **50%** |",
                @"3 * 4 = 12。保留 C:\src\*.cs。","最後 😀"});
            var page=ReplyDocument.Parse(raw);
            string clean=page.Text;
            Check(clean.StartsWith("試用計畫\n\n•  第一步與第二步\n",StringComparison.Ordinal) &&
                clean.Contains("請先看 日期。") && clean.Contains(code) && clean.Contains(@"保留 C:\src\*.cs。") &&
                clean.Contains("指南（https://example.test/guide）") && clean.Contains("項目\t進度\n工作甲\t50%") && clean.EndsWith("最後 😀",StringComparison.Ordinal),
                "readable replies render headings, escaped emphasis, lists, links and tables while keeping operators and paths");
            Check(ReplyDocument.Parse("**第一行\n第二行**").Text=="第一行\n第二行" &&
                ReplyDocument.Parse("保留 `**` 和 ``` 以及 3 * 4。").Text=="保留 ** 和 ``` 以及 3 * 4。" &&
                ReplyDocument.Parse("```\n** 未結束\n").Text=="** 未結束\n","soft breaks and unfinished code fences keep their literal content");
            using(var form=new Form())using(var box=new RichTextBox())
            {
                form.Controls.Add(box);form.Show();page.Show(box,0,clean);
                Check(ReplyDocument.Normalize(box.Text)==clean,"native rich edit displays exact Chinese, emoji, backslashes and braces");
                box.Select(box.Text.IndexOf("第二步",StringComparison.Ordinal),1);
                Check(box.SelectionFont!=null && box.SelectionFont.Bold,"escaped paired markers become bold text");
                box.Select(box.Text.IndexOf("日期",StringComparison.Ordinal),1);
                Check(box.SelectionFont!=null && box.SelectionFont.Italic,"emphasis uses the selected reading typeface");
                int codeAt=clean.IndexOf(code,StringComparison.Ordinal)+4;string excerpt=clean.Substring(codeAt,20);
                page.Show(box,codeAt,excerpt);
                Check(box.Text==excerpt && !box.Text.Contains("```"),"virtual pages share the original code-block style across excerpt boundaries");
                box.Select(0,1);Check(box.SelectionFont!=null && box.SelectionFont.FontFamily.Name==System.Drawing.FontFamily.GenericMonospace.Name,"code uses the monospaced family on each virtual page");
            }
        }
    }
}
