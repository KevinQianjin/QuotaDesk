using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.Serialization;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal enum AlertChannel { Windows, Floating, Character }

    [DataContract]
    internal sealed class WorkRule
    {
        [DataMember] public QuotaTarget Target;
        [DataMember] public decimal Level;
        [DataMember] public AlertChannel Channel;
        [DataMember] public bool Delivered;
        public override string ToString() { return Target + " ≤ " + QuotaPoint.Value(Level, Target.Unit) + " · " + Channels[(int)Channel]; }
        internal static string[] Channels { get { return new[]{ Loc.T("Windows 通知"), Loc.T("浮窗"), Loc.T("人物") }; } }
        internal WorkRule Copy() { return new WorkRule { Target = Target, Level = Level, Channel = Channel }; }
    }

    [DataContract]
    internal sealed class WorkPreset
    {
        [DataMember] public string Name;
        [DataMember] public int Minutes;
        [DataMember] public List<QuotaTarget> Targets;
        [DataMember] public List<WorkRule> Rules;
        [DataMember] public Scholar? Actor;
        [DataMember] public bool Quiet;
        public override string ToString() { return Name; }
    }

    internal sealed partial class WorkSession
    {
        internal WorkRule LastAlert { get; private set; }
        internal string InitialSummary { get; private set; }
        internal IList<WorkPreset> Presets { get { return log.Presets ?? (log.Presets = new List<WorkPreset>()); } }
        internal void StorePreset(WorkPreset preset)
        {
            var old = Presets.FirstOrDefault(p => p.Name == preset.Name);
            if (old != null) Presets.Remove(old);
            Presets.Add(preset);
            Save();
        }
        internal void Silence(bool mute, DateTime? until,QuotaTarget selected=null)
        {
            if (Active == null) return;
            Active.Muted = mute;
            if(mute) foreach(var item in Active.Items) item.Deferred=false;
            if(!mute && until.HasValue && selected!=null)
            {
                var item=Active.Items.FirstOrDefault(i=>i.Target.Equals(selected));
                if(item!=null && item.Latest.HasValue)
                {
                    var rule=(Active.Rules??new List<WorkRule>()).Where(r=>r.Target.Equals(selected) && r.Delivered &&
                        item.Latest.Value<=r.Level).OrderBy(r=>r.Level).FirstOrDefault();
                    if(rule!=null || !HasCustom(selected) && item.WasLow==true)
                    {item.Deferred=true;item.DeferredRule=rule;}
                }
            }
            Active.SnoozeUntil = until;
            Save();
        }
        internal List<WorkItem> Due(DisplayOptions options,DateTime now)
        {
            var ready=new List<WorkItem>();
            if(Active==null || Active.Muted || Active.SnoozeUntil>now) return ready;
            bool dirty=false;
            foreach(var item in Active.Items.Where(i=>i.Deferred))
            {
                if(!item.LastUtc.HasValue || now-item.LastUtc.Value>TimeSpan.FromMinutes(5) || item.Reset<=now) continue;
                if(item.DeferredRule!=null ? item.Latest<=item.DeferredRule.Level : options.IsLow(item.Target.Unit,item.Latest)) ready.Add(item);
                item.Deferred=false;dirty=true;
            }
            if(dirty) Save();return ready;
        }
        internal bool HasCustom(QuotaTarget target)
        {
            return Active.Rules != null && Active.Rules.Any(r => r.Target.Equals(target));
        }
        private WorkRule Cross(WorkItem item, decimal amount)
        {
            var crossed = Active.Rules.Where(r => r.Target.Equals(item.Target) && !r.Delivered && amount <= r.Level)
                .OrderBy(r => r.Level).ToList();
            foreach (var rule in crossed) rule.Delivered = true;
            return crossed.FirstOrDefault();
        }
        internal void InitializeRules(WorkPreset preset)
        {
            InitialSummary = null;
            if (preset == null || Active == null) return;
            Active.Rules = (preset.Rules ?? new List<WorkRule>()).Where(r => Active.Items.Any(i => i.Target.Equals(r.Target))).Select(r => r.Copy()).ToList();
            Active.Actor = preset.Actor;
            Active.Muted = preset.Quiet;
            var lines = new List<string>();
            foreach (var item in Active.Items.Where(i => i.Latest.HasValue))
            {
                var rule = Cross(item, item.Latest.Value);
                if (rule != null) lines.Add(rule.Target + " " + QuotaPoint.Value(item.Latest.Value, item.Target.Unit));
            }
            if (lines.Count > 0 && !Active.Muted) InitialSummary = string.Join("、", lines);
        }
    }

    internal sealed class WorkRulesForm : Form
    {
        internal WorkPreset Result;
        internal WorkRulesForm(List<QuotaTarget> available, WorkPreset draft, WorkSession session)
        {
            var grid = QuotaToolUi.Layout(this, Loc.T("工作範本與提醒"), new Size(580, 410), 40, 40, 40, -1, 38, 44);
            var presets = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDown };
            presets.Items.AddRange(session.Presets.Cast<object>().ToArray());
            var target = new SettingsChoice { Dock = DockStyle.Fill };
            var amount = new NumericUpDown { DecimalPlaces = 2, Maximum = 10000000, Value = 15, Dock = DockStyle.Fill };
            var channel = new SettingsChoice { Dock = DockStyle.Fill };
            channel.Items.AddRange(WorkRule.Channels); channel.SelectedIndex = 0;
            target.Items.AddRange(available.Cast<object>().ToArray());
            if (target.Items.Count > 0) target.SelectedIndex = 0;
            var list = new ListBox { Dock = DockStyle.Fill };
            var actor = new SettingsChoice { Dock = DockStyle.Fill };
            actor.Items.Add(Loc.T("跟隨浮窗人物")); actor.Items.AddRange(ScholarArt.Names);
            var quiet = new SettingsSwitch { Text = Loc.T("關閉提醒") };
            var time = new NumericUpDown { Minimum = 15, Maximum = 240, Dock = DockStyle.Fill };
            var title = Ui.Table(3,1); Ui.Col(title, 125); Ui.Col(title,-70); Ui.Col(title,-30); Ui.Row(title,-1);
            title.Controls.Add(Ui.Label(Loc.T("範本名稱／分鐘"), Ui.Body, Ui.Ink),0,0); title.Controls.Add(presets,1,0); title.Controls.Add(time,2,0);
            grid.Controls.Add(title,0,0); grid.Controls.Add(target,0,1);
            var line = Ui.Table(3,1); Ui.Col(line,-30); Ui.Col(line,-40); Ui.Col(line,-30); Ui.Row(line,-1);
            line.Controls.Add(amount,0,0); line.Controls.Add(channel,1,0);
            line.Controls.Add(Ui.Button(Loc.T("加入門檻"),false,(s,e) => {
                var t = target.SelectedItem as QuotaTarget;
                if (t == null || (t.Unit == "%" && amount.Value > 100)) return;
                foreach (var old in list.Items.Cast<WorkRule>().Where(r => t.Equals(r.Target) && r.Level == amount.Value).ToArray()) list.Items.Remove(old);
                list.Items.Add(new WorkRule { Target=t, Level=amount.Value, Channel=(AlertChannel)channel.SelectedIndex });
            }),2,0);
            grid.Controls.Add(line,0,2); grid.Controls.Add(list,0,3);
            var extra = Ui.Table(3,1); Ui.Col(extra,-40); Ui.Col(extra,-32); Ui.Col(extra,-28); Ui.Row(extra,-1);
            extra.Controls.Add(actor,0,0); extra.Controls.Add(quiet,1,0);
            extra.Controls.Add(Ui.Button(Loc.T("移除門檻"),false,(s,e) => { if (list.SelectedIndex >= 0) list.Items.RemoveAt(list.SelectedIndex); }),2,0); grid.Controls.Add(extra,0,4);
            Action<WorkPreset> load = p => {
                draft = p; time.Value = Math.Min(240,Math.Max(15,p.Minutes)); actor.SelectedIndex = p.Actor.HasValue ? 1 + (int)p.Actor : 0;
                quiet.Checked = p.Quiet; list.Items.Clear();
                foreach (var r in p.Rules ?? new List<WorkRule>()) if (available.Contains(r.Target)) list.Items.Add(r.Copy());
            };
            load(draft);
            presets.Text = draft.Name ?? "";
            presets.SelectedIndexChanged += (s,e) => { var saved = presets.SelectedItem as WorkPreset; if (saved != null) load(saved); };
            grid.Controls.Add(Ui.Button(Loc.T("套用到本次工作"),true,(s,e) => {
                var rules = list.Items.Cast<WorkRule>().ToList();
                Result = new WorkPreset { Name=presets.Text.Trim(), Minutes=(int)time.Value, Actor=actor.SelectedIndex>0?(Scholar?)(actor.SelectedIndex-1):null,
                    Quiet=quiet.Checked, Targets=(draft.Targets ?? available).Intersect(available).Union(rules.Select(r=>r.Target)).ToList(), Rules=rules };
                if (Result.Name.Length > 0) session.StorePreset(Result);
                DialogResult = DialogResult.OK;
            }),0,5);
        }
    }
}
