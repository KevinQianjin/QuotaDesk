using System;
using System.Drawing;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class AppearanceSections : Panel
    {
        private readonly TableLayoutPanel look, limits, navigation;
        private readonly Button lookButton, limitsButton;
        private bool limitsSelected;

        internal AppearanceSections(TableLayoutPanel look, TableLayoutPanel limits)
        {
            Name = "AppearanceSections";
            Dock = DockStyle.Fill;
            Margin = Padding.Empty;
            this.look = look;
            this.limits = limits;
            look.Dock = limits.Dock = DockStyle.None;
            navigation = Ui.Table(2, 1);
            navigation.Dock = DockStyle.None;
            Ui.Col(navigation, -50);
            Ui.Col(navigation, -50);
            Ui.Row(navigation, -1);
            lookButton = SectionButton("字體與動畫", false);
            limitsButton = SectionButton("額度門檻", true);
            navigation.Controls.Add(lookButton, 0, 0);
            navigation.Controls.Add(limitsButton, 1, 0);
            Controls.AddRange(new Control[] { navigation, look, limits });
            SelectSection(false);
        }

        private Button SectionButton(string text, bool thresholds)
        {
            var button = (SoftButton)Ui.Button(text, false, (s, e) => SelectSection(thresholds));
            button.Name = thresholds ? "AppearanceLimits" : "AppearanceLook";
            button.Pill = true;
            button.AutoSize = false;
            button.Dock = DockStyle.Fill;
            button.Padding = Padding.Empty;
            button.Margin = new Padding(2, 1, 2, 3);
            return button;
        }

        internal void SelectSection(bool thresholds)
        {
            limitsSelected = thresholds;
            lookButton.AccessibleDescription = thresholds ? "" : "目前顯示";
            limitsButton.AccessibleDescription = thresholds ? "目前顯示" : "";
            ((SoftButton)lookButton).SetColors(thresholds ? ButtonTone.Secondary : ButtonTone.Primary);
            ((SoftButton)limitsButton).SetColors(thresholds ? ButtonTone.Primary : ButtonTone.Secondary);
            PerformLayout();
        }

        private static int FitRows(TableLayoutPanel grid, int[] design, float scale)
        {
            int total = 0;
            for (int i = 0; i < design.Length; ++i)
            {
                int height = (int)Math.Ceiling(design[i] * scale);
                foreach (Control child in grid.Controls)
                {
                    if (grid.GetRow(child) != i) continue;
                    int needed = child.Font.Height;
                    var combo = child as ComboBox;
                    var number = child as SettingsNumberField;
                    var sample = child as TypefacePreview;
                    if (combo != null) needed = combo.PreferredHeight;
                    if (number != null) needed = number.EditorHeight + (int)Math.Ceiling(4 * scale);
                    if (sample != null) needed = SettingsLayout.FontFor(sample, sample.Face.For(TextRole.Number)).Height;
                    height = Math.Max(height, needed + child.Margin.Vertical + (int)Math.Ceiling(3 * scale));
                }
                var row = grid.RowStyles[i];
                if (row.SizeType != SizeType.Absolute) row.SizeType = SizeType.Absolute;
                if (row.Height != height) row.Height = height;
                total += height;
            }
            return total;
        }

        private static readonly int[] lookRows = { 39, 39, 55, 34 };
        private static readonly int[] limitRows = { 33, 27, 25, 35, 35, 35 };

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (navigation == null || !IsHandleCreated || Width < 8 || Height < 8) return;
            var form = FindForm() as DisplayForm;
            float scale = form == null || form.LayoutMetrics == null ? 1 : form.LayoutMetrics.Scale;
            int lookHeight = FitRows(look, lookRows, scale);
            int limitsHeight = FitRows(limits, limitRows, scale);
            int gap = (int)Math.Ceiling(9 * scale);
            bool split = lookHeight + gap + limitsHeight > Height;
            int top = split ? Math.Max((int)Math.Ceiling(35 * scale), lookButton.Font.Height + gap) + gap : 0;
            navigation.Visible = split;
            if (split) navigation.SetBounds(0, 0, Width, top - gap);
            look.Visible = !split || !limitsSelected;
            limits.Visible = !split || limitsSelected;
            look.SetBounds(0, top, Width, lookHeight);
            limits.SetBounds(0, split ? top : lookHeight + gap, Width, limitsHeight);
        }
    }
}
