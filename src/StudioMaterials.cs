using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace QuotaDesk
{
    internal sealed class StudioTexture
    {
        internal readonly int Width,Height;
        internal readonly int[] Pixels;
        internal StudioTexture(Bitmap bitmap)
        {
            Width=bitmap.Width;Height=bitmap.Height;Pixels=new int[Width*Height];
            var data=bitmap.LockBits(new Rectangle(0,0,Width,Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
            try{Marshal.Copy(data.Scan0,Pixels,0,Pixels.Length);}finally{bitmap.UnlockBits(data);}
        }
        internal StudioTexture(int w,int h){Width=w;Height=h;Pixels=new int[w*h];}
    }

    // The panorama is a window material only. Geometry, depth, occlusion and picking are live.
    internal static class StudioMaterials
    {
        private static readonly Lazy<StudioTexture> alpine=new Lazy<StudioTexture>(Load);
        private static readonly Lazy<StudioTexture> sunset=new Lazy<StudioTexture>(()=>Light(false));
        private static readonly Lazy<StudioTexture> moonlight=new Lazy<StudioTexture>(()=>Light(true));
        internal static StudioTexture Window(int lighting)
        {return (lighting==3?moonlight:lighting==2?sunset:alpine).Value;}
        internal static void Warm()
        {
            if(!alpine.IsValueCreated)System.Threading.Tasks.Task.Run(()=>Window(1));
        }
        private static StudioTexture Load()
        {
            using(var s=typeof(StudioMaterials).Assembly.GetManifestResourceStream("QuotaDesk.Studio.Alpine"))
            using(var bmp=new Bitmap(s))using(var scaled=new Bitmap(bmp,1350,450))return new StudioTexture(scaled);
        }
        private static StudioTexture Light(bool night)
        {
            var day=alpine.Value;
            var texture=new StudioTexture(day.Width,day.Height);
            var palette=new int[256];
            for(int i=0;i<256;i++){
                double t=i/255.0;
                palette[i]=night?StudioRenderer.Blend(0x071429,0x8eb5e3,t*t*.87):
                    t<.54?StudioRenderer.Blend(0x222041,0xb66c61,t/.54):StudioRenderer.Blend(0xb66c61,0xffedba,(t-.54)/.46);
            }
            for(int i=0;i<day.Pixels.Length;i++){
                int c=day.Pixels[i],lum=((c>>16&255)*2+(c>>8&255)*5+(c&255))>>3;
                int col=palette[lum];
                if(night && i<day.Width*91 && (i*15809%3571)==3)col=0xffe8ba;
                texture.Pixels[i]=col;
            }
            return texture;
        }
    }
}
