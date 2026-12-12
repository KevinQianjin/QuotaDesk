using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class TheatreSettings : Panel
    {
        private readonly ComboBox mode, scope, character;
        private readonly ScholarStage preview = new ScholarStage() { Dock = DockStyle.Fill, Margin = new Padding(5) };
        private readonly Dictionary<string, Scholar> overrides;
        private readonly Dictionary<QuotaTarget, Scholar> quotaOverrides;
        private readonly List<QuotaTarget> targets;
        private Scholar defaultCharacter;
        private QuotaMood pose = QuotaMood.Working;
        private bool loading;

        internal TheatreSettings(DisplayOptions current, IEnumerable<QuotaTarget> quotas, QuotaTarget initial)
        {
            Dock = DockStyle.Fill; Margin = Padding.Empty;
            defaultCharacter = current.Character;
            overrides = current.Characters == null ? new Dictionary<string, Scholar>() : new Dictionary<string, Scholar>(current.Characters);
            quotaOverrides = current.QuotaCharacters == null ? new Dictionary<QuotaTarget, Scholar>() :
                new Dictionary<QuotaTarget, Scholar>(current.QuotaCharacters);
            targets = (quotas ?? Enumerable.Empty<QuotaTarget>()).Concat(quotaOverrides.Keys)
                .Distinct().OrderBy(q => Array.IndexOf(Services.DefaultOrder,q.Service))
                .ThenBy(q => q.Window, StringComparer.Ordinal).ThenBy(q => q.Unit, StringComparer.Ordinal).ThenBy(q => q.Occurrence).ToList();
            var layout = Ui.Table(2, 3);
            Ui.Col(layout, -53); Ui.Col(layout, -47); Ui.Row(layout, 34); Ui.Row(layout, -1); Ui.Row(layout, 42);
            layout.Controls.Add(Ui.Label(Loc.T("角色與演出"), Ui.Bold, Ui.Ink), 0, 0);
            var fields = Ui.Table(1, 7); Ui.Col(fields, -100);
            foreach (int h in new[] { 24, 37, 24, 37, 24, 37, -1 }) Ui.Row(fields, h);
            fields.Padding = new Padding(0, 0, 14, 0);
            mode = Choice(fields, 0, Loc.T("角色模式"), "TheatreMode", new[] { Loc.T("關閉"), Loc.T("只顯示靜態表情"), Loc.T("只在事件時播放"), Loc.T("持續動作") });
            mode.SelectedIndex = (int)current.Theatre;
            var scopes = new List<string> { Loc.T("全部服務（預設角色）") };
            foreach (var id in Services.DefaultOrder) scopes.Add(Services.Caption(id));
            scopes.AddRange(targets.Select(q => q.ToString()));
            scope = Choice(fields, 2, Loc.T("套用範圍（服務或個別額度）"), "TheatreScope", scopes.ToArray());
            scope.DropDownWidth = 440; scope.MaxDropDownItems = 12;
            character = Choice(fields, 4, Loc.T("人物"), "TheatreCharacter", new string[0]);
            fields.Controls.Add(Ui.Label(Loc.T("回到主頁點一下人物，再點可換一句回應。"), Ui.Small, Ui.Muted), 0, 6);
            layout.Controls.Add(fields, 0, 1); layout.Controls.Add(preview, 1, 1);
            layout.Controls.Add(Ui.Label(Loc.T("試播表情"), Ui.Body, Ui.Ink), 1, 0);
            var audition = Ui.Table(4, 1); Ui.Row(audition, -1);
            string[] labels = { Loc.T("偏低"), Loc.T("中等"), Loc.T("充裕"), Loc.T("重設") };
            var moods = new[] { QuotaMood.Low, QuotaMood.Working, QuotaMood.High, QuotaMood.Waiting };
            for (int i = 0; i < labels.Length; i++)
            {
                Ui.Col(audition, -25); QuotaMood mood = moods[i];
                var button = Ui.Button(labels[i], false, (s, e) => { pose = mood; ShowPose(true); });
                button.Name = "Preview" + mood; button.AccessibleName = Loc.T("試播") + labels[i];
                button.AutoSize = false; button.Dock = DockStyle.Fill; button.Padding = Padding.Empty; button.Margin = new Padding(1, 3, 1, 3);
                audition.Controls.Add(button, i, 0);
            }
            layout.Controls.Add(audition, 1, 2);
            layout.Controls.Add(Ui.Label(Loc.T("Windows 減少動畫時會顯示靜態表情。"), Ui.Small, Ui.Muted), 0, 2);
            Controls.Add(layout);
            scope.SelectedIndexChanged += (s, e) => LoadCharacter();
            character.SelectedIndexChanged += (s, e) =>
            {
                if (loading || character.SelectedIndex < 0) return;
                if (scope.SelectedIndex == 0) defaultCharacter = (Scholar)character.SelectedIndex;
                else if (Target != null)
                {
                    if (character.SelectedIndex == 0) quotaOverrides.Remove(Target);
                    else quotaOverrides[Target] = (Scholar)(character.SelectedIndex-1);
                }
                else if (character.SelectedIndex == 0) overrides.Remove(Service);
                else overrides[Service] = (Scholar)(character.SelectedIndex - 1);
                ShowPose(false);
            };
            mode.SelectedIndexChanged += (s, e) => ShowPose(false);
            int targetIndex = initial == null ? -1 : targets.IndexOf(initial);
            scope.SelectedIndex = targetIndex < 0 ? 0 : Services.DefaultOrder.Length + 1 + targetIndex;
        }

        private static ComboBox Choice(TableLayoutPanel grid, int row, string label, string name, string[] choices)
        {
            grid.Controls.Add(Ui.Label(label, Ui.Body, Ui.Ink), 0, row);
            var box = new SettingsChoice { Name = name, AccessibleName = label, Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
            box.Items.AddRange(choices); grid.Controls.Add(box, 0, row + 1); return box;
        }
        private QuotaTarget Target
        {
            get { int i = scope.SelectedIndex - Services.DefaultOrder.Length - 1; return i >= 0 ? targets[i] : null; }
        }
        private string Service { get { return Target != null ? Target.Service : Services.DefaultOrder[scope.SelectedIndex-1]; } }
        private Scholar ServiceCharacter()
        {
            Scholar who;
            return scope.SelectedIndex > 0 && overrides.TryGetValue(Service, out who) ? who : defaultCharacter;
        }
        private void LoadCharacter()
        {
            loading = true;
            try
            {
                character.Items.Clear();
                if (Target != null) character.Items.Add(Loc.T("跟隨服務（") + ScholarArt.Names[(int)ServiceCharacter()] + "）");
                else if (scope.SelectedIndex > 0) character.Items.Add(Loc.T("跟隨預設（") + ScholarArt.Names[(int)defaultCharacter] + "）");
                character.Items.AddRange(ScholarArt.Names);
                Scholar choice;
                character.SelectedIndex = scope.SelectedIndex == 0 ? (int)defaultCharacter :
                    (Target != null ? quotaOverrides.TryGetValue(Target, out choice) : overrides.TryGetValue(Service, out choice)) ? 1 + (int)choice : 0;
            }
            finally { loading = false; }
            ShowPose(false);
        }
        private void ShowPose(bool audition)
        {
            Scholar who;
            if (Target == null || !quotaOverrides.TryGetValue(Target, out who)) who = ServiceCharacter();
            bool continuous = mode.SelectedIndex == (int)TheatreMode.Continuous;
            preview.Present(who, pose, (audition || continuous) && mode.SelectedIndex != (int)TheatreMode.Still && Ui.AllowsMotion(), audition, continuous);
        }
        internal void ReadInto(DisplayOptions display)
        {
            display.Theatre = (TheatreMode)mode.SelectedIndex; display.Character = defaultCharacter;
            display.QuotaCharacters = quotaOverrides.Count == 0 ? null : new Dictionary<QuotaTarget, Scholar>(quotaOverrides);
            display.Characters = overrides.Count == 0 ? null : new Dictionary<string, Scholar>(overrides);
        }
    }
}
