using System;
using System.Drawing;
using System.Drawing.Drawing2D;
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
    }

    internal static class StudioMaterials
    {
        internal static readonly StudioTexture Oak=Wood();
        private static readonly StudioTexture[] windows=new StudioTexture[2];
        internal static StudioTexture Window(bool dark)
        {
            int key=dark?1:0;return windows[key]??(windows[key]=Landscape(dark));
        }
        private static StudioTexture Wood()
        {
            using(var b=new Bitmap(320,156,PixelFormat.Format32bppRgb))using(var g=Graphics.FromImage(b)){
                g.Clear(Color.FromArgb(196,151,102));g.SmoothingMode=SmoothingMode.AntiAlias;
                var random=new Random(972);
                for(int i=0;i<246;i++){
                    float y=(float)random.NextDouble()*178-11,phase=(float)random.NextDouble()*6.28f;
                    float swell=(float)random.NextDouble()*4+1;
                    using(var pen=new Pen(i%4==0?Color.FromArgb(53,108,68,40):Color.FromArgb(30,249,219,174),i%5==0?1.35f:.75f)){
                        var points=new PointF[9];for(int n=0;n<points.Length;n++)points[n]=new PointF(n*40,y+(float)Math.Sin(n*.48+phase)*swell);
                        g.DrawCurve(pen,points);
                    }
                }
                return new StudioTexture(b);
            }
        }
        private static StudioTexture Landscape(bool dusk)
        {
            const int w=560,h=216;
            using(var b=new Bitmap(w,h,PixelFormat.Format32bppRgb))using(var g=Graphics.FromImage(b)){
                g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var sky=new LinearGradientBrush(new Rectangle(0,0,w,h),dusk?Color.FromArgb(49,78,107):Color.FromArgb(142,189,203),
                    dusk?Color.FromArgb(216,163,128):Color.FromArgb(255,226,184),90))g.FillRectangle(sky,0,0,w,h);
                using(var sun=new SolidBrush(dusk?Color.FromArgb(243,215,179):Color.FromArgb(255,238,194)))g.FillEllipse(sun,88,42,28,28);
                var random=new Random(218);
                for(int layer=0;layer<3;layer++){
                    var pts=new PointF[28];float y=108+layer*27;
                    for(int i=0;i<26;i++)pts[i]=new PointF(-20+i*24,y+(float)(Math.Sin(i*.53+layer*1.8)*16+Math.Cos(i*.23)*8+random.Next(7)));
                    pts[26]=new PointF(580,h);pts[27]=new PointF(-20,h);
                    using(var brush=new SolidBrush(dusk?new[]{Color.FromArgb(142,137,146),Color.FromArgb(106,119,127),Color.FromArgb(76,101,105)}[layer]:
                        new[]{Color.FromArgb(169,190,174),Color.FromArgb(138,162,149),Color.FromArgb(99,137,125)}[layer]))g.FillPolygon(brush,pts);
                }
                for(int i=0;i<47;i++){
                    float x=random.Next(w),y=random.Next(174,218),scale=(float)random.NextDouble()*.46f+.23f;
                    using(var p=new Pen(Color.FromArgb(140,67,84,80),1.4f))g.DrawLine(p,x,y,x,y-46*scale);
                    using(var leaves=new SolidBrush(dusk?Color.FromArgb(79,96,105):Color.FromArgb(97+random.Next(25),126+random.Next(13),103)))
                        for(int j=0;j<6;j++)g.FillEllipse(leaves,x+(random.Next(-16,10))*scale,y-(35+random.Next(20))*scale,22*scale,24*scale);
                }
                return new StudioTexture(b);
            }
        }
    }
}
