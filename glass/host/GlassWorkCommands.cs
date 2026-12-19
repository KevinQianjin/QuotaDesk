using System;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed partial class GroupWorkspace
    {
        internal void OpenGlassCommand(string command)
        {
            // A new top-level dialog owns the task. Never move the live embedded
            // RelayWorkbench out of the workspace or guess its selected tab.
            using(var dialog=new RelayWorkbench(hub,connect)){
                dialog.PrepareTool(command,Current);
                dialog.FixTurn=turn=>Guard(()=>FixTurn(turn));
                dialog.ProjectChanged+=FromChild;
                try{dialog.ShowDialog(TopLevelControl??this);}
                finally{dialog.ProjectChanged-=FromChild;}
            }
            if(!IsDisposed)RefreshWork(true);
        }
    }

    internal sealed partial class RelayWorkbench : IGlassPanel
    {
        private string tool;
        internal string InitialTool { get { return tool; } }
        private bool moreTools;
        private GlassFields extraFields;
        internal void PrepareTool(string command,RelayProject project)
        {
            switch(command){
                case "WorkImport": Text=Loc.English?"Work handoff":"工作交接";break;
                case "WorkBudget": Text=Loc.English?"Budget & output limit":"預算與輸出上限";break;
                case "WorkLedger": Text=Loc.English?"Review usage":"核對用量";break;
                default:throw new ArgumentOutOfRangeException("command");
            }
            tool=command;SelectWork(project);
            ShowInTaskbar=false;MinimizeBox=false;
        }
        internal void RestoreTool()
        {
            if(extraFields!=null)extraFields.Restore();
            if(tool!=null && !UseFields)OpenSection(tool);
        }
        internal bool LiveTool { get {return reading || UseFields || Current!=null && hub.Busy(id);} }
        private bool UseFields { get {return moreTools || tool==null || (board!=null && board.Visible)
            || (taskCard!=null && taskCard.Visible) || advanced.Visible;} }
        internal void PresentTool(GlassBrowser web)
        {
            // Keep the presenter alive, but exclude the covered home controls
            // from tab navigation and the Windows accessibility tree.
            if(!UseFields)home.Hide();
            if(!web.IsDisposed && Controls.GetChildIndex(web)>0){
                web.BringToFront();
                if(extraFields!=null)extraFields.RaiseNative();
            }
        }
        object IGlassPanel.ReadPanel()
        {
            if(UseFields){
                if(extraFields==null)extraFields=new GlassFields(this);
                return extraFields.ReadPanel();
            }
            var p=Current;
            if(p!=null && (p.Closed || p.HiddenFromList || p.Job!=loadedJob))p=null;
            // Project identifiers are only guards. All actions re-read the current job.
            var rows=tool=="WorkLedger" && p!=null?hub.Store.Entries(p.Job).Where(r=>r.Project==p.Id)
                .OrderByDescending(r=>hub.Store.CanReview(r)).ThenByDescending(r=>r.Time)
                .Take(500).Select(r=>new{
                    id=r.Id,at=(r.Time-621355968000000000L)/10000L,service=r.Service,model=r.Model,
                    status=Loc.T(r.StatusLabel),cost=r.Cost,reserved=r.Reserved,currency=r.Currency,
                    reason=String.IsNullOrEmpty(r.Reason)?"":Loc.Notice(RelayJson.Short(RelayFiles.Scrub(r.Reason),300)),
                    pending=hub.Store.CanReview(r),failed=r.Status=="失敗"
                }).ToArray():null;
            return new{kind="workTool",route=tool,job=p==null?"":p.Job,project=p==null?"":p.Name,
                busy=reading || p!=null && hub.Busy(p.Id),draft=p!=null && p.Draft!=null,
                info=tool=="WorkImport"?homeInfo.Text:"",budget=p==null?5m:p.Budget,
                currency=p==null?"CNY":p.Currency,limit=p==null?4096:p.MaxOutput,entries=rows};
        }
        void IGlassPanel.HandlePanel(string action,PanelInput a)
        {
            if(UseFields){if(extraFields!=null)extraFields.HandlePanel(action,a);return;}
            if(reading)return;
            if(action=="projects"){Projects();return;}
            if(action=="newProject"){NewProject();ShowAdvanced(false);return;}
            var p=Current;
            if(p!=null && (p.HiddenFromList || p.Closed || p.Job!=loadedJob || a.name!=p.Job))
                throw new RelayRefused("這個專案已切換到另一項工作，畫面已重新整理。");
            if(action=="advanced"){
                moreTools=true;OpenSection(tool);return;
            }
            if(tool=="WorkImport"){
                if(p!=null && hub.Busy(p.Id))return;
                if(action=="codex")Link(true);
                if(action=="antigravity")PickAntigravity();
                if(action=="resume" && p!=null)ReviewCurrent(false);
                return;
            }
            if(p==null)return;
            if(tool=="WorkLedger"){
                if(action=="refresh")return;
                var entry=hub.Store.Entries(p.Job).FirstOrDefault(r=>r.Project==p.Id && r.Id==a.id);
                if(entry==null)return;
                if(action=="details")Details(entry);
                if(action=="review" && hub.Store.CanReview(entry))
                    using(var check=new ChargeReview(hub.Store,p,null,entry))check.ShowDialog(this);
                if(action=="handled" && entry.Status=="失敗")hub.Store.Resolve(entry,null);
            }
            if(tool=="WorkBudget" && action=="limits"){
                decimal amount;
                if(!decimal.TryParse(a.text,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out amount)
                    || amount<0 || amount>budget.Maximum || decimal.Round(amount,2)!=amount
                    || a.index<1 || a.index>maxTokens.Maximum)
                    throw new RelayRefused(Loc.English?"Check the reminder amount and token limit.":"請檢查預算提醒額和每筆輸出上限。");
                var next=Editable();
                next.Budget=amount;next.MaxOutput=a.index;
                hub.Store.Put(next);
                DialogResult=DialogResult.OK;
            }
        }
    }
}
