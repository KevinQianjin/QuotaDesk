using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed partial class GlassWidget
    {
        [DllImport("user32.dll")]private static extern uint GetDpiForWindow(IntPtr window);
        private int webScale;
        private bool refreshPending;
        private double PixelRatio()
        {
            if(webScale>0)return webScale/1000.0;
            return WindowScale(this);
        }
        internal static double WindowScale(Form form)
        {
            if(Environment.OSVersion.Platform==PlatformID.Win32NT){
                try{uint dpi=GetDpiForWindow(form.Handle);if(dpi>0)return dpi/96.0;}
                catch(EntryPointNotFoundException){}
            }
            return Math.Max(1,form.DeviceDpi/96.0);
        }
        internal static int Side(int? size)
        {
            switch(size){case 0:return 32;case 2:return 46;case 3:return 54;default:return 40;}
        }
        internal static Size WidgetExtent(int? size,int count,bool actor,bool vertical,bool expanded,double ratio,Size screen)
        {
            int side=Side(size);
            int cells=Math.Max(1,count)+(actor?1:0);
            int length=22+cells*(side-4);
            int w=expanded?292+Math.Max(0,side-40):vertical?side:length;
            int h=expanded?52+Math.Max(1,count)*46:vertical?length:side;
            return new Size(Math.Min(screen.Width,(int)Math.Ceiling(w*ratio)),Math.Min(screen.Height,(int)Math.Ceiling(h*ratio)));
        }
        private void StyleBackdrop()
        {
            // Never extend a system backdrop across the HWND. The only visible
            // pixels of the windowless widget are produced by its rounded lens.
            if(Composed)return;
            bool dark=options.FloatTheme=="dark" || options.FloatTheme==null && Ui.WindowsDark("AppsUseLightTheme");
            BackColor=dark?Color.FromArgb(21,28,39):Color.FromArgb(245,248,252);
            OpacityForState();
        }
        protected override void OnPaintBackground(PaintEventArgs e){if(!Composed)base.OnPaintBackground(e);}
        private void OpacityForState()
        {
            if(Composed)return;
            double opacity=(100-options.Transparency)/100.0;
            Opacity=SystemInformation.HighContrast?1:Math.Max(.10,opacity*(Idle?.35:1));
            if(through && Environment.OSVersion.Platform==PlatformID.Win32NT)
                SetWindowLong(Handle,-20,GetWindowLong(Handle,-20)|0x80020);
        }
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if((m.Msg==0x31e || m.Msg==0x31a || m.Msg==0x1a || m.Msg==0x7e) && !refreshPending && options!=null && IsHandleCreated && !IsDisposed){
                refreshPending=true;
                BeginInvoke((Action)(()=>{
                    try{
                        if(!IsDisposed && IsHandleCreated){
                            GlassMaterial.Configure(options.GlassEnabled);
                            StyleBackdrop();Arrange();refresh();
                        }
                    }finally{refreshPending=false;}
                }));
            }
        }
    }
}
