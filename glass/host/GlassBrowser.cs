using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Reflection;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace QuotaDesk
{
    // Only embedded bytes may be rendered. No host objects, external pages, scripts or file URLs.
    internal sealed class GlassBrowser : WebView2
    {
        private const string Origin="https://quotadesk.invalid/";
        private const string Document=Origin+"index.html";
        private static readonly string[] Paths={"index.html","app.js","app.css"};
        private const string Headers="Cache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nContent-Security-Policy: default-src 'none'; style-src 'self' 'unsafe-inline'; script-src 'self'; img-src 'self' data: blob:; connect-src 'self'; object-src 'none'; base-uri 'none'; frame-ancestors 'none'; form-action 'none'\r\n";
        private readonly JavaScriptSerializer json=new JavaScriptSerializer { MaxJsonLength=16777216 };
        private readonly bool compact;
        private readonly Action<string,string,string,string> handle;
        private readonly Action<Exception> failed;
        internal bool Loaded { get; private set; }
        private string last;
        private bool broken;
        private Control dispatcher;
        private CoreWebView2 browser;
        internal WidgetComposition Composition {get;private set;}
        private readonly Timer startup=new Timer{Interval=18000};
        internal GlassBrowser(bool floating,Action<string,string,string,string> route,Action<Exception> onFail)
        {
            compact=floating;handle=route;failed=onFail;
            Dock=DockStyle.Fill;AllowExternalDrop=false;
            DefaultBackgroundColor=floating?Color.Transparent:(Ui.Dark?Color.FromArgb(17,32,62):Color.FromArgb(232,243,255));
            startup.Tick+=(s,e)=>Fail(new TimeoutException("WebView2"));
        }
        internal static string Resource(string url)
        {
            if(url==null || !url.StartsWith(Origin,StringComparison.Ordinal))return null;
            if(url==Document+"#float")url=Document;
            var path=url.Substring(Origin.Length);
            if(Paths.Contains(path))return "QuotaDesk.Glass."+path;
            if(Services.DefaultOrder.Any(n=>n!=Services.Other && path==n+".png") ||
                Enum.GetNames(typeof(Scholar)).Any(n=>path=="Actor."+n+".png"))return "QuotaDesk."+path;
            return null;
        }
        internal async void Start(string root,Form transparentHost=null)
        {
            try{
                dispatcher=transparentHost??(Control)this;
                startup.Start();
                var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(root,"WebView2"));
                if(IsDisposed || broken)return;
                if(transparentHost==null){
                    await EnsureCoreWebView2Async(env);
                    if(IsDisposed || broken)return;
                    browser=CoreWebView2;
                }else{
                    Composition=new WidgetComposition(transparentHost);
                    browser=await Composition.Start(env);
                    if(IsDisposed || broken || browser==null)return;
                }
                var options=browser.Settings;
                options.AreHostObjectsAllowed=false;options.IsWebMessageEnabled=true;
                options.AreDefaultContextMenusEnabled=false;options.AreDevToolsEnabled=false;
                options.AreBrowserAcceleratorKeysEnabled=false;options.IsZoomControlEnabled=false;
                options.IsPinchZoomEnabled=false;options.IsStatusBarEnabled=false;
                options.AreDefaultScriptDialogsEnabled=false;options.IsPasswordAutosaveEnabled=false;
                options.IsGeneralAutofillEnabled=false;
                string page=Document+(compact?"#float":"");
                browser.NavigationStarting+=(s,e)=>{if(e.Uri!=page)e.Cancel=true;};
                browser.NewWindowRequested+=(s,e)=>e.Handled=true;
                browser.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
                browser.DownloadStarting+=(s,e)=>e.Cancel=true;
                browser.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
                browser.WebResourceRequested+=(s,e)=>{
                    var url=e.Request.Uri;
                    string resource=e.Request.Method=="GET"?Resource(url):null;
                    var stream=resource==null?null:Assembly.GetExecutingAssembly().GetManifestResourceStream(resource);
                    string mime=url.EndsWith(".js")?"text/javascript":url.EndsWith(".css")?"text/css":url.EndsWith(".png")?"image/png":"text/html";
                    e.Response=env.CreateWebResourceResponse(stream,stream==null?404:200,stream==null?"Not Found":"OK",
                        Headers+"Content-Type: "+mime+(mime=="image/png"?"":"; charset=utf-8")+"\r\n");
                };
                browser.ProcessFailed+=(s,e)=>{
                    if(e.ProcessFailedKind==CoreWebView2ProcessFailedKind.BrowserProcessExited ||
                       e.ProcessFailedKind==CoreWebView2ProcessFailedKind.RenderProcessExited)
                        Fail(new InvalidOperationException("WebView2 "+e.ProcessFailedKind));
                };
                browser.WebMessageReceived+=(s,e)=>{
                    if(broken || IsDisposed || (e.Source!=page && e.Source!=Document))return;
                    try{
                        var raw=e.WebMessageAsJson;
                        if(raw.Length>1048576)return;
                        var data=json.Deserialize<Dictionary<string,string>>(raw);
                        if(data==null || !data.ContainsKey("action"))return;
                        Func<string,string> get=k=>data.ContainsKey(k)?data[k]??"":"";
                        var verb=get("action");
                        if(verb=="ready"){startup.Stop();Loaded=true;last=null;}
                        if(verb=="frontendError"){Fail(new InvalidOperationException("Liquid Glass"));return;}
                        if(Loaded)handle(verb,get("value"),get("extra"),get("project"));
                    }catch(Exception ex){Notice(Loc.Notice(RelayFiles.Scrub(ex.Message)));}
                };
                browser.Navigate(page);
            }catch(Exception ex){Fail(ex);}
        }
        private bool sleeping,changing;
        internal async void SetIdle(bool idle)
        {
            if(!Loaded || IsDisposed || broken || compact || sleeping==idle)return;
            sleeping=idle;
            try{
                if(!idle){browser.Resume();return;}
                if(changing)return;
                changing=true;
                try{
                    bool suspended=await browser.TrySuspendAsync();
                    if(IsDisposed || broken)return;
                    if(!sleeping && suspended)browser.Resume();
                    if(!suspended)sleeping=false;
                }finally{changing=false;}
            }
            catch(InvalidOperationException){sleeping=false;}
            catch(NotImplementedException){sleeping=false;}
            catch(NotSupportedException){sleeping=false;}
            catch(System.OperationCanceledException){sleeping=false;}
            catch(System.Runtime.InteropServices.COMException){sleeping=false;}
        }
        internal void Notice(string message){Post(new{message=message});}
        internal void Post(object state)
        {
            if(!Loaded || IsDisposed || broken)return;
            try{browser.PostWebMessageAsJson(json.Serialize(state));}catch(Exception ex){Fail(ex);}
        }
        internal void UpdateState(object state,string page=null)
        {
            if(!Loaded || IsDisposed || broken)return;
            var next=json.Serialize(state);
            if(next==last && page==null)return;
            last=next;
            try{browser.PostWebMessageAsJson("{\"state\":"+next+(page==null?"":",\"page\":"+json.Serialize(page))+"}");}
            catch(Exception ex){Fail(ex);}
        }
        private void Fail(Exception reason)
        {
            if(broken || IsDisposed)return;
            broken=true;startup.Stop();Loaded=false;
            if(dispatcher!=null && dispatcher.IsHandleCreated)dispatcher.BeginInvoke((Action)(()=>{if(!IsDisposed)failed(reason);}));
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing){startup.Dispose();if(Composition!=null){Composition.Dispose();Composition=null;}}
            base.Dispose(disposing);
        }
    }
}
