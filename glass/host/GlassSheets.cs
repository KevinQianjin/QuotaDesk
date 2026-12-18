using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Globalization;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed partial class Dashboard
    {
        private sealed class RowInput
        {
            public string name{get;set;}
            public string amount{get;set;}
            public string unit{get;set;}
            public string reset{get;set;}
        }
        private sealed class SheetRequest
        {
            public int token{get;set;}
            public string op{get;set;}
            public RowInput[] rows{get;set;}
            public bool clear{get;set;}
            public string version{get;set;}
            public int index{get;set;}
        }

        private bool IsConnected(string id)
        {
            return id==Services.Codex?journal!=null:id==Services.Antigravity?agConnection!=null:
                id==Services.DeepSeek?deep.Id!=null:id==Services.Kimi && kimi.Id!=null;
        }

        private static string RecordService(string id)
        {
            if(id==Services.Other)return Services.Antigravity;
            if(id==Services.Codex || id==Services.Gemini || id==Services.Antigravity)return id;
            throw new ArgumentException("This balance is managed by the provider.");
        }
        private static string ManualVersion(ManualSnapshot s)
        {
            // Ticks are strings on the wire. JavaScript numbers cannot represent these exactly.
            return s==null?"":s.RecordedUtc.Ticks.ToString(CultureInfo.InvariantCulture);
        }
        private static bool InGroup(QuotaRow r,string id)
        {
            return id==Services.Other?!r.IsGemini():id!=Services.Antigravity || r.IsGemini();
        }
        private object EditorData(string id)
        {
            ManualSnapshot before;data.Manual.TryGetValue(RecordService(id),out before);
            return new{
                version=ManualVersion(before),hint=Services.Hint(RecordService(id)),
                rows=(before==null?new List<QuotaRow>():before.Rows).Where(r=>InGroup(r,id)).Select(r=>new{
                    name=r.Name,unit=r.Unit,amount=r.Amount.HasValue?r.Amount.Value.ToString(CultureInfo.InvariantCulture):"",
                    reset=r.ResetUtc.HasValue?r.ResetUtc.Value.ToLocalTime().ToString("yyyy-MM-dd'T'HH:mm:ss",CultureInfo.InvariantCulture):""
                }).ToArray()
            };
        }
        private void SaveGlassRows(string id,SheetRequest request)
        {
            string service=RecordService(id);
            ManualSnapshot before;data.Manual.TryGetValue(service,out before);
            if(request.version!=ManualVersion(before))throw new ArgumentException(Loc.English?
                "This record changed. Reopen the editor to see the latest version.":"記錄已經變更，請重新開啟編輯頁。");
            var values=new List<QuotaRow>();
            if(request.rows==null || request.rows.Length>200)throw new ArgumentException(Loc.English?"Check the number of rows.":"請檢查記錄列數。");
            foreach(var row in request.rows){
                DateTime? reset=null;
                if(!string.IsNullOrWhiteSpace(row.reset)){
                    DateTime parsed;
                    if(!DateTime.TryParseExact(row.reset,new[]{"yyyy-MM-dd'T'HH:mm","yyyy-MM-dd'T'HH:mm:ss"},
                        CultureInfo.InvariantCulture,DateTimeStyles.None,out parsed))throw new ArgumentException(Loc.English?"Check the reset date.":"請檢查重設日期。");
                    reset=LocalTime.ToUtc(parsed);
                }
                var next=QuotaRow.FromInput(row.name,row.amount,row.unit,reset);
                if(next==null)continue;
                if(service==Services.Antigravity)next.Family=id==Services.Other?"other":"gemini";
                values.Add(next);
            }
            if(values.Count==0 && (!request.clear || before==null || !before.Rows.Any(r=>InGroup(r,id))))
                throw new ArgumentException(Loc.T("請填寫至少一筆額度或重設時間。"));
            // Antigravity shares a single record across two separate cards.
            if(before!=null)values.AddRange(before.Rows.Where(r=>!InGroup(r,id)));
            ApplyManual(service,values.Count==0?null:new ManualSnapshot{Rows=values,RecordedUtc=DateTime.UtcNow},id==Services.Other);
        }
        private async Task<object> GlassHistory(string id,int index)
        {
            var d=cards[id].Dials.Where(x=>!x.Disabled).ElementAtOrDefault(index);
            var series=d==null || !CurrentDisplay().CanReplay || d.Ring.Target==null?null:Live(d.Ring.Target);
            if(series==null)return new{points=new object[0]};
            DateTime end=DateTime.UtcNow;
            var points=await Task.Run(()=>history.Range(series,end.AddDays(-7),end));
            return new{points=points.Skip(Math.Max(0,points.Count-60)).Select(p=>new{
                time=new DateTimeOffset(p.Time).ToUnixTimeMilliseconds(),amount=p.Amount}).ToArray()};
        }
        private async Task<object> ProcessSheet(string id,SheetRequest request)
        {
            if(!writable || closing || !cards.ContainsKey(id))throw new InvalidOperationException();
            switch(request.op){
                case "edit":return EditorData(id);
                case "save":SaveGlassRows(id,request);return new{ok=true};
                case "history":return await GlassHistory(id,request.index);
                case "info":
                    return new{diagnostic=CurrentDisplay().CanDiagnose?DiagnosticStatus(cards[id]):null,
                        replay=CurrentDisplay().CanReplay,connected=IsConnected(id),
                        location=id==Services.Codex?data.CodexFolder??CodexUsage.DefaultFolder():id==Services.Antigravity?antigravity.SettingsPath:"",
                        international=id==Services.Kimi && kimi.International,
                        repair=id==Services.Antigravity && agConnection!=null && !string.IsNullOrEmpty(agConfigHint)};
                case "official":Ui.OpenOfficial(this,id==Services.Other?Services.Antigravity:id,id==Services.Kimi && kimi.International);return null;
                case "codex-default":case "codex-browse":case "codex-stop":
                    if(id!=Services.Codex)break;
                    string folder=null;
                    if(request.op=="codex-browse"){
                        using(var pick=new FolderBrowserDialog{Description=Loc.T("選擇此帳戶的 Codex sessions 資料夾"),
                            SelectedPath=data.CodexFolder??CodexUsage.DefaultFolder(),ShowNewFolderButton=false}){
                            if(pick.ShowDialog(this)!=DialogResult.OK)return new{cancelled=true};
                            folder=pick.SelectedPath;
                        }
                    }else if(request.op=="codex-default")folder=CodexUsage.DefaultFolder();
                    if(folder!=null)folder=CodexUsage.SessionsFolder(folder);
                    ApplyCodexFolder(folder);await SyncCodex();return new{ok=true};
                case "ag-start":case "ag-stop":
                    if(id!=Services.Antigravity)break;
                    if(request.op=="ag-start")antigravity.Enable();else antigravity.Disable();
                    await SyncAntigravity(true);return new{ok=true};
                case "ag-check":case "ag-repair":
                    if(id!=Services.Antigravity || agConnection==null)break;
                    string key=agConnection.Id;
                    bool passed=await Task.Run(()=>(request.op!="ag-repair"||antigravity.RepairReceiver(key)) && antigravity.CheckReceiver());
                    return new{ok=passed};
            }
            throw new InvalidOperationException();
        }
        private async void SheetCommand(string id,string input)
        {
            SheetRequest request;
            try{request=new JavaScriptSerializer{MaxJsonLength=1048576,RecursionLimit=8}.Deserialize<SheetRequest>(input);}
            catch(ArgumentException){return;}
            catch(InvalidOperationException){return;}
            if(request==null || request.token<=0)return;
            object result=null;string error=null;
            try{result=await ProcessSheet(id,request);}
            catch(ArgumentException ex){error=Loc.Notice(ex.Message);}
            catch(DirectoryNotFoundException){error=Loc.T("找不到 sessions 資料夾，請選擇官方 Codex 實際使用的位置。");}
            catch(UnauthorizedAccessException){error=Loc.T("無法寫入設定，請檢查檔案權限。");}
            catch(Exception){error=Loc.English?"Could not complete this action. Check the selected folder and try again.":"操作未完成。請檢查資料夾及權限後再試。";}
            if(closing || !GlassReady)return;
            glass.Post(new{sheet=new{token=request.token,result=result,error=error}});
            RefreshGlass(null);
        }
    }
}
