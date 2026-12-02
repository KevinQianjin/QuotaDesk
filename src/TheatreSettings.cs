using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class TheatreSettings : Panel
    {
        private readonly ComboBox mode, scope, character;
        private readonly ScholarStage preview = new ScholarStage(true) { Dock = DockStyle.Fill, Margin = new Padding(5) };
        private readonly Dictionary<string, Scholar> overrides;
        private Scholar defaultCharacter;
        private QuotaMood pose = QuotaMood.Working;
        private bool loading;

        internal TheatreSettings(DisplayOptions current)
        {
            Dock = DockStyle.Fill; Margin = Padding.Empty;
            defaultCharacter = current.Character;
            overrides = current.Characters == null ? new Dictionary<string, Scholar>() : new Dictionary<string, Scholar>(current.Characters);
            var layout = Ui.Table(2, 3);
            Ui.Col(layout, -53); Ui.Col(layout, -47); Ui.Row(layout, 34); Ui.Row(layout, -1); Ui.Row(layout, 42);
            layout.Controls.Add(Ui.Label("角色與演出", Ui.Bold, Ui.Ink), 0, 0);
            var fields = Ui.Table(1, 7); Ui.Col(fields, -100);
            foreach (int h in new[] { 24, 37, 24, 37, 24, 37, -1 }) Ui.Row(fields, h);
            fields.Padding = new Padding(0, 0, 14, 0);
            mode = Choice(fields, 0, "角色模式", "TheatreMode", new[] { "關閉", "只顯示靜態表情", "完整動畫" });
            mode.SelectedIndex = (int)current.Theatre;
            var scopes = new List<string> { "全部服務（預設角色）" };
            foreach (var id in Services.DefaultOrder) scopes.Add(Services.Caption(id));
            scope = Choice(fields, 2, "套用範圍", "TheatreScope", scopes.ToArray());
            character = Choice(fields, 4, "人物", "TheatreCharacter", new string[0]);
            layout.Controls.Add(fields, 0, 1); layout.Controls.Add(preview, 1, 1);
            layout.Controls.Add(Ui.Label("試播表情", Ui.Body, Ui.Ink), 1, 0);
            var audition = Ui.Table(4, 1); Ui.Row(audition, -1);
            string[] labels = { "偏低", "中等", "充裕", "重設" };
            var moods = new[] { QuotaMood.Low, QuotaMood.Working, QuotaMood.High, QuotaMood.Waiting };
            for (int i = 0; i < labels.Length; i++)
            {
                Ui.Col(audition, -25); QuotaMood mood = moods[i];
                var button = Ui.Button(labels[i], false, (s, e) => { pose = mood; ShowPose(true); });
                button.Name = "Preview" + mood; button.AccessibleName = "試播" + labels[i];
                button.AutoSize = false; button.Dock = DockStyle.Fill; button.Padding = Padding.Empty; button.Margin = new Padding(1, 3, 1, 3);
                audition.Controls.Add(button, i, 0);
            }
            layout.Controls.Add(audition, 1, 2);
            layout.Controls.Add(Ui.Label("Windows 減少動畫時會顯示靜態表情。", Ui.Small, Ui.Muted), 0, 2);
            Controls.Add(layout);
            scope.SelectedIndexChanged += (s, e) => LoadCharacter();
            character.SelectedIndexChanged += (s, e) =>
            {
                if (loading || character.SelectedIndex < 0) return;
                if (scope.SelectedIndex == 0) defaultCharacter = (Scholar)character.SelectedIndex;
                else if (character.SelectedIndex == 0) overrides.Remove(Service);
                else overrides[Service] = (Scholar)(character.SelectedIndex - 1);
                ShowPose(false);
            };
            mode.SelectedIndexChanged += (s, e) => ShowPose(false);
            scope.SelectedIndex = 0;
        }

        private static ComboBox Choice(TableLayoutPanel grid, int row, string label, string name, string[] choices)
        {
            grid.Controls.Add(Ui.Label(label, Ui.Body, Ui.Ink), 0, row);
            var box = new ComboBox { Name = name, AccessibleName = label, Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
            box.Items.AddRange(choices); grid.Controls.Add(box, 0, row + 1); return box;
        }
        private string Service { get { return Services.DefaultOrder[scope.SelectedIndex - 1]; } }
        private void LoadCharacter()
        {
            loading = true;
            try
            {
                character.Items.Clear();
                if (scope.SelectedIndex > 0) character.Items.Add("跟隨預設（" + ScholarArt.Names[(int)defaultCharacter] + "）");
                character.Items.AddRange(ScholarArt.Names);
                Scholar choice;
                character.SelectedIndex = scope.SelectedIndex == 0 ? (int)defaultCharacter :
                    overrides.TryGetValue(Service, out choice) ? 1 + (int)choice : 0;
            }
            finally { loading = false; }
            ShowPose(false);
        }
        private void ShowPose(bool audition)
        {
            Scholar who;
            if (scope.SelectedIndex <= 0 || !overrides.TryGetValue(Service, out who)) who = defaultCharacter;
            preview.Present(who, pose, "", audition && mode.SelectedIndex != (int)TheatreMode.Still && Ui.AllowsMotion(), audition);
        }
        internal void ReadInto(DisplayOptions display)
        {
            display.Theatre = (TheatreMode)mode.SelectedIndex; display.Character = defaultCharacter;
            display.Characters = overrides.Count == 0 ? null : new Dictionary<string, Scholar>(overrides);
        }
    }
}
