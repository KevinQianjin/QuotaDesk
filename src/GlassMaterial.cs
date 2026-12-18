using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

namespace QuotaDesk
{
    // Paint a shared, softly blurred color field behind selected surfaces. Only two small textures
    // are kept, one per theme. Resizing samples the same field without capturing the desktop.
    internal static class GlassMaterial
    {
        private static Bitmap light,dark;
        private static bool requested=true,systemEnabled=true;
        internal static bool Enabled{get{return requested && systemEnabled && !SystemInformation.HighContrast;}}
        internal static bool Configure(bool wanted)
        {
            bool previous=Enabled;requested=wanted;
            if(Environment.OSVersion.Platform==PlatformID.Win32NT)
            {
                try
                {
                    var flag=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","EnableTransparency",1);
                    systemEnabled=!(flag is int) || (int)flag!=0;
                }
                catch(UnauthorizedAccessException){systemEnabled=false;}
                catch(System.Security.SecurityException){systemEnabled=false;}
                catch(System.IO.IOException){systemEnabled=false;}
            }
            return previous!=Enabled;
        }
        private static float Glow(double x,double y,double cx,double cy,double rx,double ry)
        {
            double dx=(x-cx)/rx,dy=(y-cy)/ry,t=Math.Max(0,1-dx*dx-dy*dy);
            return (float)(t*t);
        }
        private static Bitmap Field(bool night)
        {
            var cached=night?dark:light;if(cached!=null)return cached;
            var map=new Bitmap(144,100);
            var basis=Ui.ColorPair(0xF0F4FF,0x0F192F,night);
            var lilac=Ui.ColorPair(0xE3E7FF,0x202D50,night);
            var blue=Ui.ColorPair(0xE1F3FF,0x253A54,night);
            var turquoise=Ui.ColorPair(0xDCF3FB,0x18394C,night);
            var mauve=Ui.ColorPair(0xF0EAFE,0x272B46,night);
            for(int y=0;y<map.Height;y++)for(int x=0;x<map.Width;x++)
            {
                double u=x/(double)(map.Width-1),v=y/(double)(map.Height-1);
                var c=Ui.Blend(basis,lilac,Glow(u,v,.05,.01,.65,.60));
                c=Ui.Blend(c,blue,Glow(u,v,.58,-.07,.65,.49));
                c=Ui.Blend(c,turquoise,Glow(u,v,1.03,.63,.60,.84));
                c=Ui.Blend(c,mauve,Glow(u,v,.17,1.06,.68,.59));map.SetPixel(x,y,c);
            }
            if(night)dark=map;else light=map;return map;
        }
#if LIQUID
        internal static bool ModernShell;
        internal static bool IsSecondary(Control c)
        {
            var form=c as Form;
            return ModernShell && Enabled && form!=null && form.TopLevel && !(form is Dashboard) &&
                !(form is GroupWorkspace) && !(form is GlassWidget);
        }
        // Keep a readable fallback while a dialog web view starts. Paint the
        // same material in their margins without overlaying any input controls.
        internal static void StyleSecondary(Form form)
        {
            if(!IsSecondary(form))return;
            form.BackgroundImageLayout=ImageLayout.Stretch;
            form.BackgroundImage=Field(Ui.Dark);
            StyleLayers(form);
        }
        private static void StyleLayers(Control parent)
        {
            foreach(Control c in parent.Controls){
                var card=c as Surface;
                if(card!=null){card.Frosted=true;continue;}
                if(!(c is TableLayoutPanel || c is SettingsShell || c is FlowLayoutPanel))continue;
                if(c.BackColor==Ui.Page || c.BackColor.A==0 || c.BackColor==SystemColors.Control)
                    c.BackColor=Color.Transparent;
                StyleLayers(c);
            }
        }
#endif
        private static bool Root(Control control)
        {
#if LIQUID
            if(IsSecondary(control))return true;
#endif
            return control is OverviewPanel || control is GroupWorkspace;
        }
        internal static bool Background(Graphics g,Control control)
        {
            if(!Enabled)return false;
            int x=0,y=0;var root=control;
            while(root!=null && !Root(root))
            {x+=root.Left;y+=root.Top;root=root.Parent;}
            if(root==null || root.Width<1 || root.Height<1)return false;
            var state=g.Save();
            g.InterpolationMode=InterpolationMode.Bilinear;
            g.DrawImage(Field(Ui.Dark),new Rectangle(-x-1,-y-1,root.ClientSize.Width+2,root.ClientSize.Height+2));
            g.Restore(state);return true;
        }
        internal static void Sheet(Graphics g,RectangleF bounds,float radius)
        {
            bool night=Ui.Dark;
            using(var shadow=Ui.Rounded(new RectangleF(bounds.X,bounds.Y+1.5f,bounds.Width,bounds.Height),radius))
            using(var shade=new SolidBrush(Color.FromArgb(night?42:18,43,52,78)))g.FillPath(shade,shadow);
            using(var shape=Ui.Rounded(bounds,radius))
            using(var veil=new LinearGradientBrush(bounds,
                night?Color.FromArgb(108,72,79,100):Color.FromArgb(158,255,255,255),
                night?Color.FromArgb(146,35,39,52):Color.FromArgb(75,255,255,255),72f))
            using(var edge=new LinearGradientBrush(bounds,Color.FromArgb(night?104:245,255,255,255),
                night?Color.FromArgb(44,181,205,230):Color.FromArgb(94,167,185,215),74f))
            using(var pen=new Pen(edge,Math.Max(1f,g.DpiX/96f)))
            {g.FillPath(veil,shape);g.DrawPath(pen,shape);}
        }
        internal static bool Slice(Graphics g,Control child)
        {
            if(!Enabled)return false;
            int x=child.Left,y=child.Top;var parent=child.Parent;
            while(parent!=null && !(parent is Surface))
            {
                if(Root(parent))return Background(g,child);
                if(parent.BackColor.A==255 && !(parent is TableLayoutPanel))return false;
                x+=parent.Left;y+=parent.Top;parent=parent.Parent;
            }
            var surface=parent as Surface;
            if(surface==null || !surface.Frosted || !Background(g,child))return false;
            if(surface.ClientSize.Width<5 || surface.ClientSize.Height<5)return true;
            var state=g.Save();g.TranslateTransform(-x,-y);
            Sheet(g,new RectangleF(.8f,.8f,surface.Width-1.6f,surface.Height-3),surface.CornerRadius*g.DpiX/96f);
            g.Restore(state);return true;
        }
    }
}
