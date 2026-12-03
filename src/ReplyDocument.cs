using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace QuotaDesk
{
    // The reading view owns display offsets. The stored answer and the text sent to a model keep their original bytes.
    internal sealed partial class ReplyDocument
    {
        [Flags] private enum Face { Plain=0, Bold=1, Italic=2, Code=4, Strike=8 }
        private sealed class Span { internal int Start,Length; internal Face Style; }
        private sealed class Token
        {
            internal string Value,Address;
            internal Face Style;
            internal bool Paired,Close;
        }
        private static readonly char[] InlineMarks={'*','_','~','`','\\','['};
        private static readonly Regex Heading=new Regex(@"^ {0,3}#{1,6}[ \t]+(.+?)(?:[ \t]+#+)?[ \t]*$");
        private static readonly Regex Bullet=new Regex(@"^([ \t]*)(?:[-+*]|\\\*)[ \t]+(.*)$");
        private static readonly Regex Divider=new Regex(@"^\s*(?:(?:-\s*){3,}|(?:\*\s*){3,}|(?:_\s*){3,})$");
        private static readonly Regex TableRule=new Regex(@"^\s*\|?\s*:?-{3,}:?\s*(?:\|\s*:?-{3,}:?\s*)+\|?\s*$");
        private readonly List<Span> spans=new List<Span>();
        internal sealed class ReadingBlock
        {
            internal string Name;internal bool Table;internal readonly List<string[]> Rows=new List<string[]>();
            public override string ToString(){return Name;}
        }
        internal readonly List<ReadingBlock> Blocks=new List<ReadingBlock>();
        internal readonly string Text;
        internal bool Styled {get{return spans.Count!=0;}}
        internal bool HasCode {get;private set;}

        private ReplyDocument(string plain){Text=plain;}
        internal static string Normalize(string value){return (value??"").Replace("\r\n","\n").Replace('\r','\n');}
        internal static ReplyDocument Literal(string source){return new ReplyDocument(Normalize(source));}

        internal static ReplyDocument Parse(string source,bool includeBlocks=false)
        {
            var lines=Normalize(source).Split('\n');
            var text=new StringBuilder();var styles=new List<Span>();var paragraph=new StringBuilder();
            Action flush=()=>{if(paragraph.Length!=0){Inline(paragraph.ToString(),text,styles,Face.Plain);paragraph.Length=0;}};
            var blocks=new List<ReadingBlock>();ReadingBlock block=null;
            bool first=true,table=false;char fence='\0';int fenceWidth=0;
            for(int i=0;i<lines.Length;i++)
            {
                string line=lines[i],left=line.TrimStart(' ');int mark=0;
                if(line.Length-left.Length<=3 && left.Length>0 && (left[0]=='`' || left[0]=='~'))
                    while(mark<left.Length && left[mark]==left[0])mark++;
                if(fence!='\0')
                {
                    if(mark>=fenceWidth && left[0]==fence && left.Substring(mark).Trim().Length==0){fence='\0';block=null;continue;}
                    if(includeBlocks)block.Rows.Add(new[]{line});
                    if(!first)text.Append('\n');first=false;Add(text,styles,line,Face.Code);continue;
                }
                if(mark>=3 && (left[0]!='`' || left.IndexOf('`',mark)<0)){
                    flush();table=false;fence=left[0];fenceWidth=mark;
                    if(includeBlocks){string kind=RelayJson.Short(left.Substring(mark).Trim(),28);block=new ReadingBlock{Name=kind.Length==0?"等寬圖文":kind+" 原文"};blocks.Add(block);}continue;
                }
                if(table && TableRule.IsMatch(line))continue;
                bool tableHead=line.IndexOf('|')>=0 && i+1<lines.Length && TableRule.IsMatch(lines[i+1]);
                table=tableHead || (table && line.IndexOf('|')>=0 && line.Trim().Length!=0);
                var heading=Heading.Match(line);var bullet=Bullet.Match(line);
                bool rule=Divider.IsMatch(line),quote=left.StartsWith(">",StringComparison.Ordinal);
                bool named=line=="結論" || line=="依據" || line=="下一步";
                bool structured=table || heading.Success || bullet.Success || quote || rule || named || line.Trim().Length==0;
                if(!structured)
                {
                    if(paragraph.Length==0){if(!first)text.Append('\n');first=false;}else paragraph.Append('\n');
                    paragraph.Append(line);continue;
                }
                flush();if(!first)text.Append('\n');first=false;
                if(rule)continue;
                Face face=heading.Success || tableHead || named?Face.Bold:Face.Plain;
                if(table)
                {
                    line=TableLine(line);
                    if(includeBlocks)
                    {
                        if(tableHead){block=new ReadingBlock{Name="表格",Table=true};blocks.Add(block);}
                        var cells=line.Split('\t');for(int n=0;n<cells.Length;n++){var cell=new StringBuilder();Inline(cells[n],cell,new List<Span>(),Face.Plain);cells[n]=cell.ToString();}
                        block.Rows.Add(cells);
                    }
                }
                else if(heading.Success)line=heading.Groups[1].Value;
                else if(quote)line="　"+left.Substring(1).TrimStart(' ');
                else if(bullet.Success)
                {
                    string item=bullet.Groups[2].Value,prefix="•  ";
                    if(item.StartsWith("[ ] ",StringComparison.Ordinal)){prefix="☐  ";item=item.Substring(4);}
                    else if(item.StartsWith("[x] ",StringComparison.OrdinalIgnoreCase)){prefix="☑  ";item=item.Substring(4);}
                    line=bullet.Groups[1].Value+prefix+item;
                }
                Inline(line,text,styles,face);
            }
            flush();var result=new ReplyDocument(text.ToString());result.spans.AddRange(styles);result.Blocks.AddRange(blocks);
            result.HasCode=styles.Exists(s=>(s.Style&Face.Code)!=0);return result;
        }

        private static string TableLine(string row)
        {
            string value=row.Trim().Trim('|');var output=new StringBuilder();int ticks=0;
            for(int i=0;i<value.Length;i++)
            {
                char c=value[i];
                if(c=='`')
                {
                    int end=i+1;while(end<value.Length && value[end]=='`')end++;
                    int count=end-i;if(ticks==0)ticks=count;else if(ticks==count)ticks=0;
                    output.Append(value,i,count);i=end-1;
                }
                else if(c=='|' && ticks==0 && (i==0 || value[i-1]!='\\'))
                {while(output.Length>0 && output[output.Length-1]==' ')output.Length--;output.Append('\t');while(i+1<value.Length && value[i+1]==' ')i++;}
                else output.Append(c);
            }
            return output.ToString().Trim();
        }

        private static void Add(StringBuilder result,List<Span> styles,string text,Face face)
        {
            if(text.Length==0)return;
            if(face!=Face.Plain)
            {
                var last=styles.Count==0?null:styles[styles.Count-1];
                if(last!=null && last.Style==face && last.Start+last.Length==result.Length)last.Length+=text.Length;
                else styles.Add(new Span{Start=result.Length,Length=text.Length,Style=face});
            }
            result.Append(text);
        }
        // Index matching backtick runs once. Unmatched runs and long code examples stay inexpensive.
        private static Dictionary<int,int> CodePairs(string value)
        {
            var pairs=new Dictionary<int,int>();var next=new Dictionary<int,int>();
            for(int i=value.LastIndexOf('`');i>=0;)
            {
                int end=i+1;while(i>=0 && value[i]=='`')i--;
                int start=i+1,length=end-start,later;
                if(next.TryGetValue(length,out later))pairs[start]=later;next[length]=start;
                if(i>=0)i=value.LastIndexOf('`',i);
            }
            return pairs;
        }

        private static bool PathSeparator(string value,int slash)
        {
            // Preserve Windows wildcard paths such as C:\src\*.cs and .\*.txt.
            if(slash+1>=value.Length)return false;
            int start=slash-1;while(start>=0 && !char.IsWhiteSpace(value[start]) && slash-start<=260)start--;
            string prefix=value.Substring(start+1,slash-start-1);
            return prefix=="." || prefix==".." || prefix.IndexOf(":\\",StringComparison.Ordinal)>=0 ||
                (prefix.Length==2 && char.IsLetter(prefix[0]) && prefix[1]==':') || prefix.StartsWith(@"\\",StringComparison.Ordinal) ||
                (slash>0 && char.IsLetterOrDigit(value[slash-1]) && slash+2<value.Length && value[slash+2]=='.');
        }
        private static bool TryLink(string s,int start,out int end,out string name,out string address)
        {
            end=start;name=address=null;
            int label=s.IndexOf("](",start+1,Math.Min(s.Length-start-1,1024),StringComparison.Ordinal);
            if(label<0 || label==start+1)return false;
            int url=label+2;
            if(string.Compare(s,url,"https://",0,8,StringComparison.OrdinalIgnoreCase)!=0 && string.Compare(s,url,"http://",0,7,StringComparison.OrdinalIgnoreCase)!=0)return false;
            int depth=1;
            for(int i=url;i<s.Length && i-url<2048;i++)
            {
                if(char.IsWhiteSpace(s[i]))return false;
                if(s[i]=='(')depth++;else if(s[i]==')' && --depth==0)
                {
                    name=s.Substring(start+1,label-start-1);address=s.Substring(url,i-url);end=i+1;return true;
                }
            }
            return false;
        }
        private static bool Escapable(char c)
        {return c=='*' || c=='_' || c=='`' || c=='#' || c=='[' || c==']' || c=='|' || c=='~';}

        private static void Inline(string s,StringBuilder output,List<Span> styles,Face basis)
        {
            if(s.IndexOfAny(InlineMarks)<0){Add(output,styles,s,basis);return;}
            var tokens=new List<Token>();var open=new Stack<Token>();var literal=new StringBuilder();
            Action flush=()=>{if(literal.Length!=0){tokens.Add(new Token{Value=literal.ToString()});literal.Length=0;}};
            var codes=CodePairs(s);
            for(int i=0;i<s.Length;)
            {
                char c=s[i];int close;
                if(c=='`')
                {
                    int end=i+1;while(end<s.Length && s[end]=='`')end++;
                    if(codes.TryGetValue(i,out close))
                    {
                        flush();string content=s.Substring(end,close-end).Replace('\n',' ');
                        if(content.Length>1 && content[0]==' ' && content[content.Length-1]==' ' && content.Trim(' ').Length>0)content=content.Substring(1,content.Length-2);
                        tokens.Add(new Token{Value=content,Style=Face.Code});i=close+(end-i);continue;
                    }
                    literal.Append(s,i,end-i);i=end;continue;
                }
                if(c=='[')
                {
                    int end;string label,address;
                    if(TryLink(s,i,out end,out label,out address)){flush();tokens.Add(new Token{Value=label,Address=address});i=end;continue;}
                }
                int start=i;bool escaped=c=='\\' && i+1<s.Length && Escapable(s[i+1]);
                if(escaped)
                {
                    if(PathSeparator(s,i)){literal.Append(s,i,2);i+=2;continue;}
                    c=s[i+1];
                    if(c!='*' && c!='_' && c!='~'){literal.Append(c);i+=2;continue;}
                }
                if(c!='*' && c!='_' && c!='~'){literal.Append(s[i++]);continue;}
                int count=0;
                while(i<s.Length)
                {
                    if(escaped && i+1<s.Length && s[i]=='\\' && s[i+1]==c)i+=2;
                    else if(!escaped && s[i]==c)i++;
                    else break;
                    count++;
                }
                char before=start>0?s[start-1]:' ',after=i<s.Length?s[i]:' ';
                bool insideWord=(c=='_' || count==1) && before<128 && after<128 && char.IsLetterOrDigit(before) && char.IsLetterOrDigit(after);
                if(insideWord || (c=='~' && count!=2) || count>3){literal.Append(c,count);continue;}
                bool canClose=!char.IsWhiteSpace(before),canOpen=!char.IsWhiteSpace(after);
                if(!canClose && !canOpen){literal.Append(c,count);continue;}
                flush();
                while(count>0)
                {
                    if(canClose && open.Count>0 && open.Peek().Value[0]==c && open.Peek().Value.Length<=count)
                    {
                        var opener=open.Pop();opener.Paired=true;
                        tokens.Add(new Token{Value=opener.Value,Style=opener.Style,Paired=true,Close=true});count-=opener.Value.Length;
                    }
                    else
                    {
                        int width=Math.Min(2,count);
                        var marker=new Token{Value=new string(c,width),Style=c=='~'?Face.Strike:width==2?Face.Bold:Face.Italic};
                        tokens.Add(marker);if(canOpen)open.Push(marker);count-=width;
                    }
                }
            }
            flush();Face current=basis;var levels=new Stack<Face>();
            foreach(var token in tokens)
            {
                if(token.Paired)
                {
                    if(token.Close)current=levels.Pop();else{levels.Push(current);current|=token.Style;}
                    continue;
                }
                if(token.Address!=null)
                {
                    Inline(token.Value,output,styles,current);
                    if(token.Value!=token.Address)Add(output,styles,"（"+token.Address+"）",current);
                }
                else Add(output,styles,token.Value,current|(token.Style==Face.Code?Face.Code:Face.Plain));
            }
        }

        private static void Escape(StringBuilder builder,string text,int start,int count)
        {
            for(int i=start;i<start+count;i++)
            {
                char c=text[i];
                if(c=='\\' || c=='{' || c=='}')builder.Append('\\').Append(c);
                else if(c=='\n')builder.Append(@"\par ");
                else if(c=='\t')builder.Append(@"\tab ");
                else if(c>=32 && c<=126)builder.Append(c);
                else builder.Append(@"\u").Append(((short)c).ToString(CultureInfo.InvariantCulture)).Append('?');
            }
        }

        internal void Show(RichTextBox box,int start,string visible)
        {
            if(visible.Length==0){box.Clear();return;}
            var rtf=new StringBuilder();rtf.Append(@"{\rtf1\ansi\deff0\uc1{\fonttbl{\f0\fnil ");
            string font=Ui.Body.FontFamily.Name;Escape(rtf,font,0,font.Length);rtf.Append(@";}{\f1\fmodern ");
            string mono=FontFamily.GenericMonospace.Name;Escape(rtf,mono,0,mono.Length);
            Color ink=Ui.Ink;rtf.Append(@";}}{\colortbl ;\red").Append(ink.R).Append(@"\green").Append(ink.G).Append(@"\blue").Append(ink.B);
            rtf.Append(@";}\pard\sa55\sl270\slmult1\cf1\f0\fs").Append((int)Math.Round(Ui.Body.SizeInPoints*2)).Append(' ');
            int at=0,end=start+visible.Length;
            int lo=0,hi=spans.Count;
            while(lo<hi){int mid=lo+(hi-lo)/2;if(spans[mid].Start+spans[mid].Length<=start)lo=mid+1;else hi=mid;}
            for(int i=lo;i<spans.Count && spans[i].Start<end;i++)
            {
                var span=spans[i];int from=Math.Max(start,span.Start)-start,to=Math.Min(end,span.Start+span.Length)-start;
                Escape(rtf,visible,at,from-at);rtf.Append('{');
                if((span.Style&Face.Bold)!=0)rtf.Append(@"\b ");
                if((span.Style&Face.Italic)!=0)rtf.Append(@"\i ");
                if((span.Style&Face.Strike)!=0)rtf.Append(@"\strike ");
                if((span.Style&Face.Code)!=0)rtf.Append(@"\f1 ");
                Escape(rtf,visible,from,to-from);rtf.Append('}');at=to;
            }
            Escape(rtf,visible,at,visible.Length-at);rtf.Append('}');box.Rtf=rtf.ToString();
        }
    }
}
