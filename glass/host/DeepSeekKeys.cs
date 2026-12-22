using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    // Slot zero is the existing Overview credential. Extra slots never feed the
    // workbench, usage monitor, quota alarms or automatic model selection.
    internal sealed class DeepSeekKeys
    {
        internal const int Limit=16;
        internal sealed class Result
        {
            public int slot;
            public string label,balanceState=null,modelsState=null;
            public long at=0,retry=0;
            public bool? available=null;
            public string[] balances=null,models=null;
            internal string identity;
        }
        private readonly Func<int,ICredentialVault> vault;
        private readonly BalanceApi api;
        private readonly Dictionary<int,Result> rows=new Dictionary<int,Result>();
        internal string Error {get;private set;}
        internal bool Busy {get;private set;}
        internal DeepSeekKeys(Func<int,ICredentialVault> store,BalanceApi client){vault=store;api=client;}
        internal object Snapshot(){
            return new{busy=Busy,error=Error,limit=Limit,items=rows.Values.OrderBy(x=>x.slot).ToArray()};
        }
        private static string Label(int slot,Connection c){
            if(slot==0 || c.Id=="-" || String.IsNullOrWhiteSpace(c.Id) || c.Id.Length>24 || c.Id.Any(Char.IsControl) ||
                c.Id.IndexOf("sk-",StringComparison.OrdinalIgnoreCase)>=0 || String.IsNullOrEmpty(c.Key) || c.Id.Contains(c.Key))return null;
            return c.Id;
        }
        internal void Load(){
            if(Busy)return;
            Error=null;
            for(int i=0;i<=Limit;i++){
                try{
                    var entry=vault(i).Read();
                    if(entry==null){rows.Remove(i);continue;}
                    Result old;
                    if(!rows.TryGetValue(i,out old) || old.identity!=entry.Id)
                        rows[i]=new Result{slot=i,label=Label(i,entry),identity=entry.Id};
                }catch(Exception){rows.Remove(i);Error="vault";}
            }
        }
        internal void Remove(int slot){
            if(Busy || slot<=0 || slot>Limit || !rows.ContainsKey(slot))return;
            try{vault(slot).Remove();rows.Remove(slot);Error=null;}
            catch(Exception){Error="vault";}
        }
        private static string Failure(Exception ex,Result result){
            var problem=ex as BalanceError;
            if(problem!=null){
                if(problem.RetryUtc.HasValue){
                    result.retry=new DateTimeOffset(problem.RetryUtc.Value).ToUnixTimeMilliseconds();
                    return "limit";
                }
                if(problem.Status==401 || problem.Status==403)return "auth";
                if(problem.Status!=0)return "http";
                return "format";
            }
            if(ex is System.Runtime.Serialization.SerializationException || ex is System.IO.InvalidDataException)return "format";
            return ex is OperationCanceledException?"timeout":"network";
        }
        internal async Task<Result> Check(int slot,Connection c,CancellationToken token){
            var result=new Result{slot=slot,identity=c.Id,label=Label(slot,c)};
            try{
                var info=await api.ReadAsync(c.Key,c.Id,token);
                result.available=info.Available;
                result.balances=info.Balances.Select(x=>x.Currency+" "+decimal.Parse(x.Total,CultureInfo.InvariantCulture)
                    .ToString("0.00",CultureInfo.InvariantCulture)).ToArray();
                result.balanceState="ok";
            }catch(Exception e){token.ThrowIfCancellationRequested();result.balanceState=Failure(e,result);}
            token.ThrowIfCancellationRequested();
            if(result.retry==0){
                try{
                    result.models=await api.ModelsAsync(c.Key,token);
                    result.modelsState="ok";
                }catch(Exception e){token.ThrowIfCancellationRequested();result.modelsState=Failure(e,result);}
            }else result.modelsState="skipped";
            result.at=ActivityJournal.Now;
            return result;
        }
        internal async Task Run(int slot,Connection candidate,CancellationToken token){
            if(Busy || slot < -1 || slot>Limit)return;
            Load();
            if(Error!=null)return;
            Busy=true;
            try{
                if(candidate!=null){
                    slot=Enumerable.Range(1,Limit).FirstOrDefault(x=>!rows.ContainsKey(x));
                    if(slot==0){Error="full";return;}
                    if(rows.Keys.Any(i=>{var old=vault(i).Read();return old!=null && old.Key==candidate.Key;})){
                        Error="duplicate";return;
                    }
                    var result=await Check(slot,candidate,token);
                    token.ThrowIfCancellationRequested();
                    if(result.balanceState!="ok" && result.modelsState!="ok"){Error=result.balanceState;return;}
                    if(vault(slot).Read()!=null){Error="vault";return;}
                    vault(slot).Write(candidate);
                    rows[slot]=result;
                    return;
                }
                foreach(var i in rows.Keys.Where(x=>slot==-1 || slot==x).OrderBy(x=>x).ToArray()){
                    token.ThrowIfCancellationRequested();
                    if(rows[i].retry>ActivityJournal.Now)continue;
                    var c=vault(i).Read();
                    if(c==null){rows.Remove(i);continue;}
                    var result=await Check(i,c,token);
                    token.ThrowIfCancellationRequested();
                    var current=vault(i).Read();
                    if(current==null || current.Key!=c.Key){rows.Remove(i);continue;}
                    rows[i]=result;
                }
            }catch(OperationCanceledException){if(!token.IsCancellationRequested)Error="timeout";}
            catch(Exception){Error="vault";}
            finally{Busy=false;}
        }
    }

    internal sealed partial class Dashboard
    {
        private DeepSeekKeys lookupKeys;
        private async void LookupCommand(string action,string value){
            if(lookupKeys==null)lookupKeys=new DeepSeekKeys(i=>i==0?deep.Vault:CredentialVault.Lookup(i),deep.Api);
            var keys=lookupKeys;
            if(keys.Busy || closing || resourcesDisposed)return;
            int slot=-1;
            Connection candidate=null;
            switch(action){
                case "keys":keys.Load();PresentMonitor();return;
                case "keyAdd":
                    using(var dialog=new KeyEditor(Services.DeepSeek,false,false,true)){
                        if(dialog.ShowDialog(monitorOwner)!=DialogResult.OK)return;
                        candidate=new Connection(dialog.LookupName.Length==0?"-":dialog.LookupName,dialog.NewKey);
                    }
                    break;
                case "keyCheck":
                    if(value!="all" && (!int.TryParse(value,out slot) || slot<0 || slot>DeepSeekKeys.Limit))return;
                    break;
                case "keyRemove":
                    if(!int.TryParse(value,out slot) || slot<1 || slot>DeepSeekKeys.Limit)return;
                    if(ApproveInspector("Remove lookup key #"+slot+" from Windows Credential Manager? This does not revoke the key at DeepSeek.",
                        "從 Windows 認證管理員移除查詢金鑰 #"+slot+"？此操作不會撤銷 DeepSeek 平台的金鑰。"))keys.Remove(slot);
                    PresentMonitor();return;
                default:return;
            }
            if(closing || resourcesDisposed)return;
            var pending=keys.Run(slot,candidate,lifetime.Token);
            PresentMonitor();glassDirty=true;
            await pending;
            if(!closing && !resourcesDisposed){PresentMonitor();glassDirty=true;}
        }
    }
}
