using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace QuotaDesk
{
    internal sealed class WorkspaceDocumentIntent
    {
        internal string Name,Body;
        internal bool Previous;
        internal bool Blank,AwaitingBody;
        private const RegexOptions Ignore=RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        private static readonly Regex format=new Regex(@"(?:\.(?:docx|md|txt)(?![a-z0-9])|(?<![a-z])(?:word|markdown|docx|txt)(?![a-z])|純文字|纯文本)",Ignore);
        private static readonly Regex docNoun=new Regex(@"(?:文[檔档]|文件|檔案|档案|\bdocument\b)",Ignore);
        private static readonly Regex explicitFile=new Regex(@"(?:建立|創建|创建|新建|產生|生成|存成|另存|輸出|输出|做成|製作|制作|做|弄|給我|给我|我要|我想要|幫我|帮我)\s*(?:一[個个份]|[個个份])?\s*(?:新的?|空白的?)?\s*(?:文[檔档]|文件|檔案|档案)|\b(?:create|make|save)\s+(?:an?\s+)?(?:blank\s+)?document\b",Ignore);
        private static readonly Regex previous=new Regex(@"(?:上面|上述|上一(?:則|条|條|個|个|段|份|篇)|前面|剛(?:才|剛)|刚(?:才|刚)|(?:last|previous|above|that) (?:reply|answer|text|draft))",Ignore);
        private static readonly Regex changing=new Regex(@"摘要|總結|总结|重寫|重写|改寫|改写|翻譯|翻译|潤飾|润色|整理|擴寫|新增|加上|summari[sz]e|rewrite|translate",Ignore);
        private static readonly Regex literal=new Regex(@"(?:正文如下|原文如下|內容如下|内容如下|內容(?:為|是)|内容(?:为|是)|(?:內容|内容|正文|原文)(?=\s*[：:])|(?:exact text|verbatim text))\s*[：:]\s*(?<body>[\s\S]+)$",Ignore);
        private static readonly Regex verb=new Regex(@"建立|創建|创建|產生|產出|生成|製作|制作|撰寫|撰写|寫成|写成|存成|存為|存为|另存|儲存|保存|匯出|導出|导出|输出|輸出|做成|打包|新建|(?:幫我|帮我|給我|给我|我要|我想要|我需要|請做|请做|弄個|弄个|做個|做个)|\b(?:create|make|generate|save|export|write|give me|i (?:want|need))\b",Ignore);
        private static readonly Regex question=new Regex(@"^(?:(?:請問|请问|告訴我|告诉我|說明|说明|解釋|解释)[，, ]*)?(?:如何|怎[麼么樣样]|為[什甚]麼|为[什甚]么|爲[什甚]麽|why\b|how\b)|(?:不要|別|别|不用|無需|无需|請勿|取消|不想|不是要|do not|don't)\s*(?:再|幫我|帮我|給我|给我)?\s*(?:建立|製作|制作|生成|撰寫|撰写|新建|創建|创建|做|存|給|给|create|make|save)|(?:教我|教學|教程|如何|怎[麼么樣样]|為什麼|为什么|爲什麽|解釋|解释)",Ignore);
        private static readonly Regex blankWord=new Regex(@"空白|空的|留白|空檔|空档|沒有內容|没有内容|不用內容|不用内容|不需要內容|不需要内容|\b(?:blank|empty)\b",Ignore);
        private static readonly Regex blankFiller=new Regex(@"(?:麻煩|麻烦|請|请|幫我|帮我|替我|给我|給我|我想要|我想|我要|要|只|就|先|再|直接|新的|新建|建立|創建|创建|新增|生成|產生|製作|制作|做成|做|弄|存成|另存為|保存|寫成|一|個|个|份|張|张|的|是|文件|文檔|文档|檔案|档案|檔|文書|頁面|页面|頁|页|即可|就好|就行|好了|謝謝|谢谢|吧|好|please|create|make|give|me|save|as|an?|i|want|need|new|file|document|one|just|only|word|markdown|txt|docx|[\s.,，。!！?？（）()])",Ignore);
        private static readonly Regex named=new Regex(@"(?:名(?:為|为)|命名(?:為|为)?|取名|叫做|named?|called)\s*[^，。！？,;\r\n]+|[「『“""][^」』”""\r\n]+[」』”""](?:\.(?:docx|md|txt))?",Ignore);
        private static bool BlankRequest(string text)
        {
            if(!blankWord.IsMatch(text))return false;
            string cleaned=named.Replace(text,"");cleaned=format.Replace(cleaned,"");
            return blankWord.IsMatch(cleaned) && blankFiller.Replace(blankWord.Replace(cleaned,""),"").Length==0;
        }
        private static readonly Regex unavailable=new Regex(@"(?:無法|无法|不能|沒辦法|没办法|未能|沒有權限|没有权限)\s*(?:直接|在(?:這裡|这里|此)|實際|實體|為你|幫你|新建|本機|在本機|替你|直接幫你)*\s*(?:建立|创建|創建|寫入|写入|儲存|保存|提供|產生|生成|附上|存檔|存储).{0,18}(?:附件|文件|文檔|檔案|\.docx|word)|(?:環境|环境|工作區|工作区).{0,12}(?:唯讀|只讀|只读)|(?:can(?:not|'t)|unable to)\s+(?:directly\s+)?(?:attach|create|write|save)\s+(?:an?\s+|the\s+)?(?:file|attachment|word document)|read.only (?:environment|workspace)",Ignore);
        internal static bool RefusesFile(string answer)
        {
            if(string.IsNullOrWhiteSpace(answer))return false;
            string first=answer.TrimStart();int newline=first.IndexOf('\n');
            if(newline>=0)first=first.Substring(0,newline);
            return unavailable.IsMatch(first.Length>360?first.Substring(0,360):first);
        }
        internal static bool Requested(string prompt)
        {
            string value=(prompt??"").Trim();
            if(value.Length==0 || value.Length>6000)return false;
            var body=literal.Match(value);if(body.Success)value=value.Substring(0,body.Index);
            return !question.IsMatch(value) && ((format.IsMatch(value) && (verb.IsMatch(value) || BlankRequest(value))) || docNoun.IsMatch(value) && explicitFile.IsMatch(value));
        }
        internal static WorkspaceDocumentIntent Pending(IList<CardTurn> turns)
        {
            for(int i=turns.Count-1;i>=Math.Max(0,turns.Count-6);i--)
            {
                var t=turns[i];string msg=(t.Message??"").Trim(),note=t.Note??"";
                if(t.Target=="QuotaDesk" || note.StartsWith("已存到本機",StringComparison.Ordinal))return null;
                bool waiting=note.StartsWith("等待補充內容",StringComparison.Ordinal);
                if(waiting && t.DocumentName!=null)return new WorkspaceDocumentIntent{Name=t.DocumentName,AwaitingBody=true};
                if(t.Discussion!=null && !t.OpensDiscussion && !waiting)continue;
                if(Requested(msg))return new WorkspaceDocumentIntent{Name=WorkspaceDocuments.Suggested(msg,"空白文件"),AwaitingBody=waiting};
                if(BlankRequest(msg) || question.IsMatch(msg) && msg.Length<=36 && Regex.IsMatch(msg,@"建立|生成|儲存|创建|建檔|create|save",Ignore))continue;
                return null;
            }
            return null;
        }
        internal static WorkspaceDocumentIntent Resolve(string prompt,string fallback,bool selected,WorkspaceDocumentIntent pending)
        {
            string text=(prompt??"").Trim();if(text.Length==0 || text.Length>6000)return null;
            bool request=Requested(text),blank=BlankRequest(text) && !question.IsMatch(text);
            bool follow=pending!=null && (blank || pending.AwaitingBody && !question.IsMatch(text) && !Regex.IsMatch(text,@"^(?:取消|不用了|算了|不要了|cancel|never mind)",Ignore));
            if(!selected && !request && !follow)return null;
            string name=follow && !request?pending.Name:WorkspaceDocuments.Suggested(text,blank?"空白文件":fallback);
            var match=literal.Match(text);
            return new WorkspaceDocumentIntent{Name=name,Blank=blank,Body=match.Success && !changing.IsMatch(text.Substring(0,match.Index))?match.Groups["body"].Value:null,
                Previous=request && previous.IsMatch(text) && !changing.IsMatch(text)};
        }
    }
}
