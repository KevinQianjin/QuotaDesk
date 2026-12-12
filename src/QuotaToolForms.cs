using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static class QuotaToolUi
    {
        internal static TableLayoutPanel Layout(Form form, string title, Size size, params int[] heights)
        {
            Ui.ConfigureForm(form, title, size);
            form.StartPosition = FormStartPosition.CenterParent;
            form.ShowInTaskbar = false;
            var grid = Ui.Table(1, heights.Length);
            grid.Padding = new Padding(16);
            Ui.Col(grid, -100);
            foreach (int h in heights)
                Ui.Row(grid, h);
            form.Controls.Add(grid);
            return grid;
        }

        internal static Button CloseButton(Form form)
        {
            var b = Ui.Button(Loc.T("關閉"), false, null);
            b.DialogResult = DialogResult.Cancel;
            form.CancelButton = b;
            b.Dock = DockStyle.Right;
            return b;
        }

        internal static string Time(DateTime? value, DateTime now)
        {
            return value.HasValue ? LocalTime.Display(value.Value) + "  ·  " + LocalTime.Age(value.Value, now) : Loc.T("尚無紀錄");
        }
    }

    internal sealed class AskQuotaForm : Form
    {
        internal AskQuotaForm(QuotaTarget target, Scholar actor, QuotaMood mood, Func<int, string> answer)
        {
            var grid = QuotaToolUi.Layout(this, Loc.T("問這個額度"), new Size(524, 298), 35, 45, -1, 40);
            grid.Controls.Add(Ui.Label(target.ToString(), Ui.Title, Ui.Ink), 0, 0);
            var choices = new ComboBox
            {
                Name = "QuotaQuestion",
                AccessibleName = Loc.T("想問的問題"),
                Dock = DockStyle.Top,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            choices.Items.AddRange(new[] { Loc.T("跟上次比呢？"), Loc.T("這筆資料有多新？"), Loc.T("什麼時候重設？") });
            grid.Controls.Add(choices, 0, 1);
            var speech = Ui.Table(2, 1);
            Ui.Col(speech, 120);
            Ui.Col(speech, -100);
            Ui.Row(speech, -1);
            var portrait = new ScholarStage
            {
                Dock = DockStyle.Fill
            };
            portrait.Present(actor, mood, false, false);
            speech.Controls.Add(portrait, 0, 0);
            var reply = Ui.Label("", Ui.Body, Ui.Ink);
            reply.Name = "QuotaAnswer";
            reply.Padding = new Padding(15, 0, 3, 0);
            speech.Controls.Add(reply, 1, 0);
            grid.Controls.Add(speech, 0, 2);
            grid.Controls.Add(QuotaToolUi.CloseButton(this), 0, 3);
            choices.SelectedIndexChanged += (s, e) => reply.Text = answer(choices.SelectedIndex);
            choices.SelectedIndex = 0;
        }
    }

    internal sealed class SyncDiagnosticForm : Form
    {
        private readonly Timer timer = new Timer
        {
            Interval = 1000
        };
        internal SyncDiagnosticForm(string service, Func<string[]> status, Func<Task<bool>> probe, bool canConfigure)
        {
            var grid = QuotaToolUi.Layout(this, Loc.T("同步診斷"), new Size(610, 405), 40, -1, 43, 42);
            grid.Controls.Add(Ui.Label(Services.Caption(service), Ui.Title, Ui.Ink), 0, 0);
            var rows = Ui.Table(2, 5);
            Ui.Col(rows, 129);
            Ui.Col(rows, -100);
            var names = new[]
            {
                Loc.T("上次實際檢查"),
                Loc.T("最新額度回報"),
                Loc.T("顯示資料來源"),
                Loc.T("預計下次檢查"),
                Loc.T("目前狀態")
            };
            var labels = new List<Label>();
            for (int i = 0; i < names.Length; i++)
            {
                Ui.Row(rows, i < 4 ? 38 : -1);
                rows.Controls.Add(Ui.Label(names[i], Ui.Bold, Ui.Ink), 0, i);
                var label = Ui.Label("", Ui.Body, Ui.Ink);
                label.Name = "Diagnostic" + i;
                labels.Add(label);
                rows.Controls.Add(label, 1, i);
            }

            grid.Controls.Add(rows, 0, 1);
            Action update = () =>
            {
                var values = status();
                for (int i = 0; i < values.Length; i++)
                    labels[i].Text = values[i];
            };
            update();
            timer.Tick += (s, e) => update();
            Shown += (s, e) => timer.Start();
            var testResult = Ui.Label("", Ui.Small, Ui.Muted);
            grid.Controls.Add(testResult, 0, 2);
            var bar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                WrapContents = false
            };
            if (probe != null)
            {
                var test = Ui.Button(Loc.T("測試接收器"), false, null);
                bar.Controls.Add(test);
                test.Click += async (s, e) =>
                {
                    test.Enabled = false;
                    testResult.Text = Loc.T("正在測試本機接收器…");
                    bool ok = false;
                    try
                    {
                        ok = await probe();
                    }
                    catch (Exception)
                    {
                    }

                    if (IsDisposed || Disposing)
                        return;
                    test.Enabled = true;
                    testResult.Text = ok ? Loc.T("接收器測試通過。額度回報時間取自 CLI。") : Loc.T("接收器測試失敗，可開啟同步設定檢查或修復。");
                };
            }

            if (canConfigure)
                bar.Controls.Add(Ui.Button(Loc.T("同步設定…"), false, (s, e) =>
                {
                    DialogResult = DialogResult.Retry;
                }));
            bar.Controls.Add(QuotaToolUi.CloseButton(this));
            grid.Controls.Add(bar, 0, 3);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                timer.Dispose();
            base.Dispose(disposing);
        }
    }

    internal sealed class WorkForm : Form
    {
        internal List<QuotaSeries> Chosen = new List<QuotaSeries>();
        internal int Minutes;
        internal WorkPreset Preset;
        internal WorkForm(List<QuotaSeries> options, string preferred, WorkSession work, QuotaTarget selectedTarget=null)
        {
            var active = work.Active;
            var grid = QuotaToolUi.Layout(this, Loc.T("開工模式"), new Size(570, 405), 38, 38, -1, 64, 42);
            grid.Controls.Add(Ui.Label(active == null ? Loc.T("這次工作要看哪些額度？") : Loc.T("工作中的額度"), Ui.Title, Ui.Ink), 0, 0);
            var timing = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                WrapContents = false
            };
            grid.Controls.Add(timing, 0, 1);
            var length = new NumericUpDown
            {
                Name = "WorkMinutes",
                AccessibleName = Loc.T("工作分鐘"),
                Minimum = 15,
                Maximum = 240,
                Increment = 5,
                Value = active == null ? 60 : active.Minutes,
                Width = 70,
                Enabled = active == null
            };
            timing.Controls.Add(length);
            timing.Controls.Add(new Label { Text = active == null ? Loc.T("分鐘") : Loc.T("分鐘  ·  至 ") + LocalTime.Display(active.End), AutoSize = true, Margin = new Padding(6, 6, 0, 0) });
            var list = new CheckedListBox
            {
                Name = "WorkQuotas",
                AccessibleName = Loc.T("工作額度"),
                Dock = DockStyle.Fill,
                CheckOnClick = true,
                IntegralHeight = false,
                BackColor = Ui.Card,
                ForeColor = Ui.Ink
            };
            var targets = active == null ? options.Select(s => s.Target).ToList() : active.Items.Select(i => i.Target).ToList();
            foreach (var target in targets)
                list.Items.Add(target, active != null || target.Service == preferred);
            if (active != null)
            {
                list.CheckOnClick = false;
                list.ItemCheck += (s, e) => e.NewValue = CheckState.Checked;
            }

            grid.Controls.Add(list, 0, 2);
            var info = Ui.Label("", Ui.Body, Ui.Muted);
            info.Name = "WorkEstimate";
            grid.Controls.Add(info, 0, 3);
            Action explain = () =>
            {
                var selected = list.SelectedItem as QuotaTarget;
                var current = options.FirstOrDefault(s => s.Target.Equals(selected) && (active == null || active.Items.Any(i => i.FileKey == s.FileKey)));
                info.Text = work.Problem ?? (current != null ? QuotaPoint.Value(current.Current.Amount, current.Target.Unit) + "  ·  " + work.Estimate(current, (int)length.Value, DateTime.UtcNow) :
                    active != null ? Loc.T("正在等候這個額度的回報。") : targets.Count == 0 ? Loc.T("尚無可選額度。收到回報或儲存手動記錄後即可開始。") : Loc.T("選取一個額度可查看工作紀錄。"));
            };
            list.SelectedIndexChanged += (s, e) => explain();
            length.ValueChanged += (s, e) => explain();
            if (targets.Count > 0)
                list.SelectedIndex = Math.Max(0, targets.FindIndex(t => selectedTarget==null ? t.Service==preferred : t.Equals(selectedTarget)));
            explain();
            var bar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false
            };
            bar.Controls.Add(QuotaToolUi.CloseButton(this));
            var go = Ui.Button(active == null ? Loc.T("開始工作") : Loc.T("結束本次工作"), true, (s, e) =>
            {
                if (active != null)
                {
                    DialogResult = DialogResult.Abort;
                    return;
                }

                Chosen = list.CheckedIndices.Cast<int>().Select(i => options[i]).ToList();
                Minutes = (int)length.Value;
                if (Chosen.Count == 0)
                {
                    info.Text = Loc.T("請勾選至少一項額度。");
                    return;
                }

                DialogResult = DialogResult.OK;
            });
            go.Enabled = active != null || options.Count > 0;
            bar.Controls.Add(go);
            if (active == null) bar.Controls.Add(Ui.Button(Loc.T("範本與提醒…"), false, (s,e) => {
                var draft = Preset ?? new WorkPreset();
                draft.Minutes = (int)length.Value;
                draft.Targets = list.CheckedItems.Cast<QuotaTarget>().ToList();
                using (var dialog = new WorkRulesForm(targets, draft, work))
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    Preset = dialog.Result; length.Value = Preset.Minutes;
                    for (int i=0; i<targets.Count; i++) list.SetItemChecked(i, Preset.Targets.Contains(targets[i]));
                }
            }));
            else
            {
                bar.Controls.Add(Ui.Button(Loc.T("延後 15 分鐘"), false, (s,e) => { work.Silence(false,DateTime.UtcNow.AddMinutes(15),list.SelectedItem as QuotaTarget); Close(); }));
                bar.Controls.Add(Ui.Button(active.Muted ? Loc.T("恢復提醒") : Loc.T("本次靜音"), false, (s,e) => { work.Silence(!active.Muted,null); Close(); }));
            }
            grid.Controls.Add(bar, 0, 4);
            AcceptButton = go;
        }
    }
}
