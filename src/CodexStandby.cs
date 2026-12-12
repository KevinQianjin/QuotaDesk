using System;
using System.Threading;
using System.Threading.Tasks;

namespace QuotaDesk
{
    internal sealed partial class RelayController
    {
        // A standby server has only seen initialize/initialized. Never pool a
        // server that has been given a thread, a working directory or a prompt.
        private readonly object standbyGate=new object();
        private Task<RelayCodex> standby;
        internal void PrepareCodex()
        {
            lock(standbyGate){
                if(standby!=null || life.IsCancellationRequested || maintaining)return;
                standby=Task.Run(()=>{
                    try{
                        var path=cli();
                        if(string.IsNullOrEmpty(path) || life.IsCancellationRequested)return null;
                        return new RelayCodex(path,profile(),life.Token);
                    }catch(Exception){return null;} // Optional. Report launch errors on the real request.
                });
                ExpireStandby(standby);
            }
        }
        private async void ExpireStandby(Task<RelayCodex> candidate)
        {
            try{await Task.Delay(25000,life.Token).ConfigureAwait(false);}
            catch(OperationCanceledException){}
            DropStandby(candidate);
        }
        internal void DropStandby(Task<RelayCodex> expected=null)
        {
            Task<RelayCodex> old;
            lock(standbyGate){
                old=standby;
                if(old==null || expected!=null && old!=expected)return;
                standby=null;
            }
            ReleaseStandby(old);
        }
        private static void ReleaseStandby(Task<RelayCodex> pending)
        {
            pending.ContinueWith(t=>{if(t.Result!=null)t.Result.Dispose();},TaskScheduler.Default);
        }
        private async Task<RelayCodex> OpenCodex(CancellationToken cancel)
        {
            cancel.ThrowIfCancellationRequested();
            string path=cli(),home=profile();
            Task<RelayCodex> candidate;
            lock(standbyGate){candidate=standby;standby=null;}
            if(candidate!=null){
                if(!candidate.IsCompleted)
                    await Task.WhenAny(candidate,Task.Delay(900,cancel)).ConfigureAwait(false);
                if(candidate.IsCompleted && candidate.Result!=null && !cancel.IsCancellationRequested &&
                    candidate.Result.TakeStandby(path,home,cancel))return candidate.Result;
                ReleaseStandby(candidate);
            }
            cancel.ThrowIfCancellationRequested();
            return new RelayCodex(path,home,cancel);
        }
    }

    internal sealed partial class RelayCodex
    {
        private CancellationTokenRegistration activeCancellation;
        internal bool TakeStandby(string executable,string profile,CancellationToken cancel)
        {
            if(executable!=executablePath || profile!=profilePath || deadline.IsCancellationRequested || process.HasExited)return false;
            caller=cancel;
            deadline.CancelAfter(45000);
            activeCancellation=cancel.Register(()=>deadline.Cancel());
            return true;
        }
    }
}
