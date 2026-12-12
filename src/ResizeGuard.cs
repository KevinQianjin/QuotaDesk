using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class LayoutGrid : TableLayoutPanel
    {
        internal LayoutGrid() { DoubleBuffered=true; ResizeRedraw=true; }
    }

    // Let Windows retain the last composed surface until the children have
    // painted. Only composite while resizing: doing it continuously delays input.
    // WM_WINDOWPOSCHANGING is synchronous; never hold its pointer after returning.
    internal sealed class ResizeGuard : NativeWindow
    {
        private readonly Form form;
        private bool queued,composing;
        private readonly Timer settle;
        private const int ExtendedStyle=-20,Composited=0x02000000;
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")]
        private static extern int GetStyle(IntPtr hwnd,int index);
        [DllImport("user32.dll",EntryPoint="SetWindowLongW")]
        private static extern int SetStyle(IntPtr hwnd,int index,int style);
        private void BeginSize()
        {
            if(!form.IsHandleCreated || !form.Visible || form.IsDisposed || !form.TopLevel)return;
            if(!composing){
                int style=GetStyle(Handle,ExtendedStyle);
                if((style & Composited)!=0)return;
                SetStyle(Handle,ExtendedStyle,style|Composited);
                composing=true;
            }
            settle.Stop();settle.Start();
        }
        private void EndSize()
        {
            settle.Stop();
            if(!composing || Handle==IntPtr.Zero)return;
            composing=false;
            SetStyle(Handle,ExtendedStyle,GetStyle(Handle,ExtendedStyle)&~Composited);
        }
        private int dpi;
        private const int PositionChanging=0x46, DpiChanged=0x02e0, NoSize=1, NoCopyBits=0x100;
        private ResizeGuard(Form owner)
        {
            form=owner;
            if(owner is GroupWorkspace || owner is Dashboard || owner is CrewRoom){
                settle=new Timer{Interval=155};
                settle.Tick+=(s,e)=>EndSize();
                owner.Disposed+=(s,e)=>settle.Dispose();
            }
            form.HandleCreated+=(s,e)=>{
                AssignHandle(form.Handle);
                using(var g=form.CreateGraphics())dpi=(int)Math.Round(g.DpiX);
            };
            form.HandleDestroyed+=(s,e)=>{if(settle!=null)settle.Stop();composing=false;if(Handle!=IntPtr.Zero)ReleaseHandle();queued=false;};
            form.ResizeEnd+=(s,e)=>RefreshLayout();
        }
        internal static void Attach(Form form)
        {
            if(Environment.OSVersion.Platform==PlatformID.Win32NT)new ResizeGuard(form);
        }
        private void RefreshLayout()
        {
            if(queued || form.IsDisposed || !form.IsHandleCreated)return;
            queued=true;
            form.BeginInvoke((Action)(()=>{
                queued=false;
                if(form.IsDisposed)return;
                form.PerformLayout();if(settle==null)form.Invalidate(true);else form.Invalidate();
            }));
        }
        protected override void WndProc(ref Message m)
        {
            if(m.Msg==PositionChanging && m.LParam!=IntPtr.Zero)
            {
                int offset=2*IntPtr.Size+16;
                int flags=Marshal.ReadInt32(m.LParam,offset);
                if((flags & NoSize)==0){
                    if(settle==null)Marshal.WriteInt32(m.LParam,offset,flags|NoCopyBits);
                    else BeginSize();
                }
            }
            if(m.Msg!=DpiChanged || m.LParam==IntPtr.Zero){base.WndProc(ref m);return;}
            if(settle!=null)BeginSize();
            int previous=dpi;dpi=m.WParam.ToInt32()&0xffff;
            var p=m.LParam;
            var rect=Rectangle.FromLTRB(Marshal.ReadInt32(p),Marshal.ReadInt32(p,4),Marshal.ReadInt32(p,8),Marshal.ReadInt32(p,12));
            Size before=form.Size;
            base.WndProc(ref m);
            // Stand-alone .NET Framework applications may not get WinForms' config-based rescale.
            if(previous>0 && dpi>0 && previous!=dpi && before==form.Size && rect.Size!=before)
            {
                form.SuspendLayout();
                try
                {
                    float ratio=(float)dpi/previous;
                    if(form.AutoScaleMode==AutoScaleMode.Dpi)form.Scale(new SizeF(ratio,ratio));
                    if(form.WindowState==FormWindowState.Normal)form.Bounds=rect;
                }
                finally{form.ResumeLayout(true);}
            }
            RefreshLayout();
        }
    }
}
