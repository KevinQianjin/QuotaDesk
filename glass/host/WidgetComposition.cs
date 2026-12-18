using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace QuotaDesk
{
    // A windowless WebView is attached to a transparent desktop visual. An HWND
    // WebView would composite against a rectangular WinForms client first.
    internal sealed class WidgetComposition : IDisposable
    {
        [ComImport, Guid("C37EA93A-E7AA-450D-B16F-9746CB0407F3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDevice
        {
            void Commit();
            void WaitForCommitCompletion();
            void GetFrameStatistics(IntPtr statistics);
            void CreateTargetForHwnd(IntPtr window, [MarshalAs(UnmanagedType.Bool)] bool topmost, out ITarget target);
            void CreateVisual(out IVisual visual);
        }
        [ComImport, Guid("eacdd04c-117e-4e17-88f4-d1b12b0e3d89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ITarget
        {
            void SetRoot(IVisual visual);
        }
        [ComImport, Guid("4d93059d-097b-4651-9a60-f0f25116e2f3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IVisual {}
        [DllImport("dcomp.dll",PreserveSig=false)]
        private static extern void DCompositionCreateDevice(IntPtr device,ref Guid iid,[MarshalAs(UnmanagedType.Interface)] out IDevice result);

        private readonly Form owner;
        private IDevice device;
        private ITarget target;
        private IVisual root;
        private CoreWebView2CompositionController view;
        private bool disposed;
        internal WidgetComposition(Form form){owner=form;}

        internal async Task<CoreWebView2> Start(CoreWebView2Environment env)
        {
            var id=typeof(IDevice).GUID;
            DCompositionCreateDevice(IntPtr.Zero,ref id,out device);
            device.CreateTargetForHwnd(owner.Handle,true,out target);
            device.CreateVisual(out root);
            target.SetRoot(root);
            var controller=await env.CreateCoreWebView2CompositionControllerAsync(owner.Handle);
            if(disposed || owner.IsDisposed){controller.Close();return null;}
            view=controller;
            view.DefaultBackgroundColor=Color.Transparent;
            view.Bounds=owner.ClientRectangle;
            view.RootVisualTarget=root;
            view.IsVisible=owner.Visible;
            device.Commit();
            owner.ClientSizeChanged+=Resized;
            owner.VisibleChanged+=Visibility;
            owner.LocationChanged+=Moved;
            return view.CoreWebView2;
        }
        private void Resized(object sender,EventArgs e)
        {
            if(view==null || owner.ClientSize.Width<=0 || owner.ClientSize.Height<=0)return;
            try{view.Bounds=owner.ClientRectangle;}catch(InvalidOperationException){}catch(COMException){}
        }
        private void Moved(object sender,EventArgs e){
            try{if(view!=null)view.NotifyParentWindowPositionChanged();}catch(InvalidOperationException){}catch(COMException){}
        }
        private void Visibility(object sender,EventArgs e){
            try{if(view!=null)view.IsVisible=owner.Visible;}catch(InvalidOperationException){}catch(COMException){}
        }
        internal void Mouse(CoreWebView2MouseEventKind kind,Point point)
        {
            if(view==null)return;
            var buttons=Control.MouseButtons;
            var keys=CoreWebView2MouseEventVirtualKeys.None;
            if((buttons&MouseButtons.Left)!=0)keys|=CoreWebView2MouseEventVirtualKeys.LeftButton;
            if((buttons&MouseButtons.Right)!=0)keys|=CoreWebView2MouseEventVirtualKeys.RightButton;
            view.SendMouseInput(kind,keys,0,point);
        }
        public void Dispose()
        {
            if(disposed)return;
            disposed=true;
            owner.ClientSizeChanged-=Resized;
            owner.VisibleChanged-=Visibility;
            owner.LocationChanged-=Moved;
            if(view!=null){
                try{view.RootVisualTarget=null;view.Close();}
                catch(InvalidOperationException){}catch(COMException){}
                view=null;
            }
            if(root!=null)Marshal.ReleaseComObject(root);
            if(target!=null)Marshal.ReleaseComObject(target);
            if(device!=null)Marshal.ReleaseComObject(device);
        }
    }
}
