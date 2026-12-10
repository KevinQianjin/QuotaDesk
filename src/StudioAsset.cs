using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace QuotaDesk
{
    // Geometry and poses baked from the licensed glTF originals. Each clip is inflated on first use.
    internal sealed class StudioAsset
    {
        internal sealed class Frame
        {
            internal short[] Positions;
            internal sbyte[] Normals;
        }
        private sealed class Clip
        {
            internal int Count;
            internal Frame[] Frames;
            internal byte[] Compressed;
        }
        private static readonly Dictionary<string,StudioAsset> library=new Dictionary<string,StudioAsset>();
        private readonly Dictionary<string,Clip> clips=new Dictionary<string,Clip>();
        internal readonly int VertexCount;
        internal readonly ushort[] UV,Indices;
        internal readonly int[] Colors;
        internal readonly StudioTexture Texture;

        internal static StudioAsset Get(string name)
        {
            StudioAsset asset;
            if(!library.TryGetValue(name,out asset)){
                using(var s=typeof(StudioAsset).Assembly.GetManifestResourceStream("QuotaDesk.Studio."+name))
                using(var r=new BinaryReader(s))asset=new StudioAsset(r);
                library.Add(name,asset);
            }
            return asset;
        }
        private StudioAsset(BinaryReader r)
        {
            if(Encoding.ASCII.GetString(r.ReadBytes(4))!="QSM1")throw new InvalidDataException("Unknown studio model.");
            VertexCount=r.ReadInt32();int faces=r.ReadInt32(),imageBytes=r.ReadInt32();
            if(imageBytes>0)using(var bytes=new MemoryStream(r.ReadBytes(imageBytes)))using(var source=new Bitmap(bytes))
                Texture=new StudioTexture(source);
            UV=new ushort[VertexCount*2];Indices=new ushort[faces*3];Colors=new int[faces];
            ReadArray(r,UV);ReadArray(r,Indices);ReadArray(r,Colors);
            int count=r.ReadInt32();
            for(int i=0;i<count;i++){
                string name=r.ReadString();int frames=r.ReadInt32(),length=r.ReadInt32();
                clips.Add(name,new Clip{Count=frames,Compressed=r.ReadBytes(length)});
            }
        }
        private static void ReadArray(BinaryReader r,Array target)
        {
            int length=Buffer.ByteLength(target);var bytes=r.ReadBytes(length);
            if(bytes.Length!=length)throw new EndOfStreamException();
            Buffer.BlockCopy(bytes,0,target,0,length);
        }
        internal void Sample(string clip,double phase,bool loop,out Frame from,out Frame to,out float blend)
        {
            var c=clips[clip];
            if(c.Frames==null){
                var frames=new Frame[c.Count];
                using(var data=new MemoryStream(c.Compressed))
                using(var unzip=new GZipStream(data,CompressionMode.Decompress))
                using(var reader=new BinaryReader(unzip)){
                    for(int i=0;i<frames.Length;i++){
                        var f=new Frame{Positions=new short[VertexCount*3],Normals=new sbyte[VertexCount*3]};
                        ReadArray(reader,f.Positions);ReadArray(reader,f.Normals);frames[i]=f;
                    }
                }
                c.Frames=frames;c.Compressed=null;
            }
            double t=loop?(phase-Math.Floor(phase))*c.Count:Math.Min(1,Math.Max(0,phase))*(c.Count-1);
            int first=(int)t;from=c.Frames[first];to=c.Frames[loop?(first+1)%c.Count:Math.Min(first+1,c.Count-1)];blend=(float)(t-first);
        }
    }

    internal static class StudioCast
    {
        internal static readonly string[] Ids={"Mage","Knight","Rogue","Barbarian","Rogue_Hooded","RobotExpressive"};
        internal static readonly string[] Names={"紫袍法師","銀甲騎士","林地遊俠","山地冒險家","兜帽斥候","工作機器人"};
        internal static int Index(string id)
        {
            int index=Array.IndexOf(Ids,id);
            // Keep the old seat-specific choice distinct after upgrading a saved project.
            return index>=0?index:Array.IndexOf(Enum.GetNames(typeof(Scholar)),id);
        }
    }
}
