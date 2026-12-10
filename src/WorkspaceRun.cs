using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace QuotaDesk
{
    // Both work views control this same dispatch. Pausing never cancels or repeats an accepted call.
    internal sealed class WorkspaceRun
    {
        private readonly object gate=new object();
        private readonly List<string> notes=new List<string>();
        private TaskCompletionSource<bool> resume;
        private readonly int calls;
        private int active=-1;
        internal WorkspaceRun(int count){calls=count;}
        internal bool CanGuide {get{lock(gate)return active<calls-1;}}
        internal bool Paused {get{lock(gate)return resume!=null;}}
        internal void TogglePause()
        {
            lock(gate){
                if(resume!=null){resume.TrySetResult(true);resume=null;}
                else if(active<calls-1)resume=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            }
        }
        internal void Guide(string text)
        {
            string value=CrewState.TextCheck(text,800,"補充指示");
            lock(gate){
                if(active>=calls-1)throw new RelayRefused("最後一位模型已開始，可在本輪完成後送出追問。");
                if(notes.Sum(n=>n.Length)+value.Length>4000)throw new RelayRefused("待傳達指示已滿，請等下一位模型接收。");
                notes.Add(value);
            }
        }
        internal async Task<string> BeforeSeat(int index,CancellationToken cancel)
        {
            while(true){
                cancel.ThrowIfCancellationRequested();
                TaskCompletionSource<bool> wait;
                lock(gate){
                    wait=resume;
                    if(wait==null){active=index;string text=string.Join("\n",notes);notes.Clear();return text;}
                }
                using(cancel.Register(()=>wait.TrySetCanceled()))await wait.Task.ConfigureAwait(false);
            }
        }
    }
    internal sealed partial class RelayController
    {
        private readonly Dictionary<string,WorkspaceRun> workspaceRuns=new Dictionary<string,WorkspaceRun>();
        internal WorkspaceRun ActiveWorkspace(string id)
        {
            WorkspaceRun run;lock(busy)return id!=null && workspaceRuns.TryGetValue(id,out run)?run:null;
        }
    }
}
