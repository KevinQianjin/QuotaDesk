using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace QuotaDesk
{
    internal sealed partial class ReplyDocument
    {
        private const string WordNamespace="http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        private static void Part(ZipArchive zip,string path,Action<XmlWriter> write)
        {
            using(var stream=zip.CreateEntry(path).Open())
            using(var xml=XmlWriter.Create(stream,new XmlWriterSettings{Encoding=new UTF8Encoding(false)}))write(xml);
        }
        internal void WriteWord(Stream target)
        {
            using(var zip=new ZipArchive(target,ZipArchiveMode.Create,true))
            {
                Part(zip,"[Content_Types].xml",w=>{
                    const string types="http://schemas.openxmlformats.org/package/2006/content-types";
                    w.WriteStartElement("Types",types);
                    w.WriteStartElement("Default",types);w.WriteAttributeString("Extension","rels");w.WriteAttributeString("ContentType","application/vnd.openxmlformats-package.relationships+xml");w.WriteEndElement();
                    w.WriteStartElement("Override",types);w.WriteAttributeString("PartName","/word/document.xml");w.WriteAttributeString("ContentType","application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml");w.WriteEndElement();w.WriteEndElement();
                });
                Part(zip,"_rels/.rels",w=>{
                    const string rels="http://schemas.openxmlformats.org/package/2006/relationships";
                    w.WriteStartElement("Relationships",rels);w.WriteStartElement("Relationship",rels);w.WriteAttributeString("Id","rId1");
                    w.WriteAttributeString("Type","http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument");
                    w.WriteAttributeString("Target","word/document.xml");w.WriteEndElement();w.WriteEndElement();
                });
                Part(zip,"word/document.xml",w=>{
                    w.WriteStartElement("w","document",WordNamespace);w.WriteStartElement("w","body",WordNamespace);
                    int at=0,span=0;
                    do
                    {
                        int end=Text.IndexOf('\n',at);if(end<0)end=Text.Length;
                        w.WriteStartElement("w","p",WordNamespace);w.WriteStartElement("w","pPr",WordNamespace);
                        w.WriteStartElement("w","spacing",WordNamespace);w.WriteAttributeString("w","after",WordNamespace,"100");w.WriteAttributeString("w","line",WordNamespace,"288");w.WriteEndElement();w.WriteEndElement();
                        while(at<end)
                        {
                            while(span<spans.Count && spans[span].Start+spans[span].Length<=at)span++;
                            var next=span<spans.Count?spans[span]:null;bool styled=next!=null && next.Start<=at;
                            int to=next==null?end:Math.Min(end,styled?next.Start+next.Length:next.Start);
                            WordRun(w,Text.Substring(at,to-at),styled?next.Style:Face.Plain);at=to;
                        }
                        w.WriteEndElement();at=end+1;
                    }while(at<=Text.Length);
                    w.WriteEndElement();w.WriteEndElement();
                });
            }
        }
        private static void WordRun(XmlWriter w,string text,Face face)
        {
            w.WriteStartElement("w","r",WordNamespace);
            if(face!=Face.Plain)
            {
                w.WriteStartElement("w","rPr",WordNamespace);
                if((face&Face.Code)!=0){w.WriteStartElement("w","rFonts",WordNamespace);w.WriteAttributeString("w","ascii",WordNamespace,"Consolas");w.WriteAttributeString("w","hAnsi",WordNamespace,"Consolas");w.WriteEndElement();}
                if((face&Face.Bold)!=0)w.WriteElementString("w","b",WordNamespace,"");
                if((face&Face.Italic)!=0)w.WriteElementString("w","i",WordNamespace,"");
                if((face&Face.Strike)!=0)w.WriteElementString("w","strike",WordNamespace,"");
                w.WriteEndElement();
            }
            var pieces=text.Split('\t');
            for(int i=0;i<pieces.Length;i++)
            {
                if(i>0)w.WriteElementString("w","tab",WordNamespace,"");
                w.WriteStartElement("w","t",WordNamespace);w.WriteAttributeString("xml","space",null,"preserve");w.WriteString(pieces[i]);w.WriteEndElement();
            }
            w.WriteEndElement();
        }
    }
}
