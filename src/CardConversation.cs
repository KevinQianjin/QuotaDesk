using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace QuotaDesk
{
    // Only the visible portion of a long conversation owns native text boxes and buttons.
    internal sealed class CardConversation : UserControl
    {
        private sealed class Entry
        {
            internal string Author, Time, Body, Preview, Revision, FollowId, DiscussId;
            internal bool User, Day, Empty, Error;
            internal bool HasFull { get { return Error || Preview != Body.Replace("\r\n", "\n"); } }
            internal int Top, Height, Width, BodyHeight;
        }

        private readonly Panel viewport = new Panel { Dock = DockStyle.Fill };
        private readonly VScrollBar scroll = new VScrollBar { Dock = DockStyle.Right, AccessibleName = "捲動對話紀錄" };
        private readonly List<Entry> entries = new List<Entry>();
        private readonly Dictionary<Entry, Control> visibleRows = new Dictionary<Entry, Control>();
        private readonly Action<string> openDraft,followDiscussion;
        private readonly ContextMenuStrip copyMenu = new ContextMenuStrip(), replyMenu=new ContextMenuStrip();
        private string transcript = "";
        private int contentHeight;
        private float scale = 1;
        private bool layingOut;
        internal string Transcript { get { return transcript; } }
        internal bool HasDraftLink { get { return entries.Any(e => e.Revision != null); } }

        internal CardConversation(Action<string> draft,Action<string> follow=null,Action<string> discuss=null)
        {
            openDraft = draft;followDiscussion=follow;
            Name = "CardHistory";
            AccessibleName = "任務對話紀錄";
            Dock = DockStyle.Fill;
            BackColor = viewport.BackColor = Ui.Page;
            Margin = Padding.Empty;
            Controls.Add(viewport);
            Controls.Add(scroll);
            scroll.Visible = false;
            scroll.ValueChanged += (s, e) => PlaceRows();
            MouseWheel += Wheel;
            viewport.MouseWheel += Wheel;
            Ui.StyleMenu(copyMenu);
            copyMenu.Items.Add("複製全部對話", null, (s, e) => { if (transcript.Length > 0) Clipboard.SetText(transcript); });
            viewport.ContextMenuStrip = copyMenu;
            if(discuss!=null)
            {
                Ui.StyleMenu(replyMenu);replyMenu.Items.Add("引用這則回覆開討論",null,(s,e)=>{
                    var source=replyMenu.SourceControl;var id=source==null?null:source.Tag as string;
                    if(id!=null)discuss(id);
                });
                replyMenu.Items.Add("複製全部對話",null,(s,e)=>{if(transcript.Length>0)Clipboard.SetText(transcript);});
            }
            SizeChanged += (s, e) => Reflow(AtEnd(), scroll.Value);
        }

        private int Px(float value) { return Math.Max(1, (int)Math.Round(value * scale)); }
        private int Limit { get { return Math.Max(0, contentHeight - viewport.ClientSize.Height); } }
        private bool AtEnd() { return !scroll.Visible || scroll.Value >= scroll.Maximum - scroll.LargeChange + 1 - Px(12); }

        internal void SetScale(float value)
        {
            if (Math.Abs(scale - value) < .01f) return;
            bool follow = AtEnd(); scale = value;
            Reflow(follow, scroll.Value);
        }

        internal void Bind(IList<CardTurn> turns, string goal, bool busy, ISet<string> saved, string legacyFlow, bool newJob)
        {
            bool follow = newJob || AtEnd();
            int offset = scroll.Value;
            var next = new List<Entry>();
            DateTime lastDay = DateTime.MinValue;
            foreach (var turn in turns)
            {
                var local = new DateTime(turn.Time, DateTimeKind.Utc).ToLocalTime();
                if (local.Date != lastDay)
                {
                    next.Add(new Entry { Day = true, Body = local.ToString("yyyy 年 M 月 d 日") });
                    lastDay = local.Date;
                }
                string time = local.ToString("HH:mm");
                if (turn.Discussion == null || turn.OpensDiscussion)
                    next.Add(new Entry { User = true, Author = "你", Time = time, Body = (turn.OpensDiscussion ? "模型討論\n" : "") + (turn.Message ?? "") });
                string state = turn.State == "處理中" && !busy ? "上次交接中斷，請核對" : turn.State;
                var parts = new List<string>();
                if (turn.Discussion != null && !string.IsNullOrEmpty(turn.Phase)) parts.Add(turn.Phase);
                if (!string.IsNullOrWhiteSpace(turn.Reply)) parts.Add(turn.Reply);
                if (!string.IsNullOrEmpty(turn.TransferNote) && turn.TransferNote != turn.Note) parts.Add(turn.TransferNote);
                if (!string.IsNullOrEmpty(turn.Note) && turn.Note != "已回覆" && turn.Note != "草稿待確認") parts.Add(turn.Note);
                string version = turn.Revision != null && saved.Contains(turn.Revision) ? turn.Revision : null;
                if (version == null && turn.Edit && legacyFlow != null && turn.Flow == legacyFlow) version = "";
                string status = state == "已完成" ? time : time + "  ·  " + state;
                if (parts.Count == 0) parts.Add(state == "處理中" ? "正在準備回覆…" : state ?? "");
                if (!string.IsNullOrWhiteSpace(turn.Model)) status += "  ·  " + turn.Model;
                next.Add(new Entry { Error = state == "需處理", DiscussId=turn.Discussion==null && turn.State=="已完成" && !string.IsNullOrWhiteSpace(turn.Reply)?turn.Id:null,
                    FollowId = followDiscussion!=null && turn.Phase=="討論總結" && turn.State=="已完成" ? turn.Id : null,
                    Author = turn.Target, Time = status, Body = string.Join("\n", parts), Revision = version });
            }
            if (next.Count == 0)
                next.Add(new Entry { Empty = true, Author = string.IsNullOrWhiteSpace(goal) ? "任務對話" : "工作目標",
                    Body = string.IsNullOrWhiteSpace(goal) ? "選擇工具，寫下第一個問題。" : goal });
            // A flow may report many intermediate events without changing anything in the conversation.
            string plain = string.Join("\n\n", next.Select(e => e.Day ? e.Body : e.Author + "  " + e.Time + "\n" + e.Body));
            if (!newJob && transcript == plain && entries.Select(e => e.Revision).SequenceEqual(next.Select(e => e.Revision))) return;
            ClearRows();
            entries.Clear(); entries.AddRange(next);
            transcript = plain;
            Reflow(follow, offset);
        }

        private void ClearRows()
        {
            foreach (var row in visibleRows.Values) row.Dispose();
            visibleRows.Clear();
        }

        private void MeasureEntries(int width)
        {
            int y = Px(4);
            const TextFormatFlags wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;
            foreach (var entry in entries)
            {
                entry.Top = y;
                if (entry.Day) { entry.Width = width; entry.Height = Px(30); }
                else
                {
                    int max = Math.Min(width, Math.Max(Px(166), width * 79 / 100));
                    int inset = Px(16);
                    string normalized = entry.Body.Replace("\r\n", "\n");
                    entry.Preview = entry.Error ? normalized.Split('\n')[0] : normalized;
                    entry.Preview = RelayJson.Short(entry.Preview, entry.Error ? 105 : 850);
                    var measured = TextRenderer.MeasureText(entry.Preview, Ui.Body, new Size(Math.Max(1, max - 2 * inset - 7), int.MaxValue), wrap);
                    int maxBody = Math.Max(Px(90), Ui.Body.Height * 5);
                    // Limit the excerpt at a line boundary where possible and always offer the original.
                    while (measured.Height > maxBody && entry.Preview.Length > 28)
                    {
                        int keep = Math.Max(24, Math.Min(entry.Preview.Length - 1, (int)(entry.Preview.Length * .8)));
                        entry.Preview = entry.Preview.Substring(0, keep);
                        measured = TextRenderer.MeasureText(entry.Preview, Ui.Body, new Size(Math.Max(1, max - 2 * inset - 7), int.MaxValue), wrap);
                    }
                    if (entry.Preview.Length < normalized.Length) entry.Preview = entry.Preview.TrimEnd() + "…";
                    bool full = entry.HasFull;
                    int header = AuthorWidth(entry.Author) + Px(6) + TextRenderer.MeasureText(entry.Time ?? "", Ui.Small).Width + Px(7);
                    if (!entry.User && !entry.Empty) header += Math.Min(LineHeight, Px(24)) + Px(7);
                    if (entry.Revision != null) header += DraftWidth + Px(4);
                    entry.Width = Math.Min(max, Math.Max(Px(entry.User ? 98 : 178), Math.Max(header, measured.Width + 12) + 2 * inset));
                    entry.BodyHeight = Math.Max(Ui.Body.Height + 6, TextRenderer.MeasureText(entry.Preview, Ui.Body,
                        new Size(Math.Max(1, entry.Width - 2 * inset - 6), int.MaxValue), wrap).Height + 6);
                    entry.Height = Px(12) + LineHeight + entry.BodyHeight + Px(full ? 40 : 11) + (entry.FollowId==null?0:Px(32));
                }
                y += entry.Height + Px(entry.Day ? 3 : 8);
            }
            contentHeight = y;
        }

        private int AuthorWidth(string name) { return TextRenderer.MeasureText(name, Ui.Bold).Width + 2; }
        private int DraftWidth { get { return Math.Max(Px(76), TextRenderer.MeasureText("查看草稿", Ui.Small).Width + Px(12)); } }
        private int LineHeight { get { return Math.Max(Px(25), Ui.Bold.Height + Px(5)); } }
        private void Reflow(bool follow, int offset)
        {
            if (layingOut || IsDisposed || Width < 30 || Height < 10) return;
            layingOut = true;
            try
            {
                int room = Math.Max(1, ClientSize.Width - Px(10));
                MeasureEntries(room);
                scroll.Visible = contentHeight > ClientSize.Height;
                if (scroll.Visible) MeasureEntries(Math.Max(1, room - scroll.Width));
                scroll.Minimum = 0; scroll.LargeChange = Math.Max(1, ClientSize.Height);
                scroll.SmallChange = Px(30); scroll.Maximum = Math.Max(0, contentHeight - 1);
                scroll.Value = follow ? Limit : Math.Min(offset, Limit);
                PlaceRows();
            }
            finally { layingOut = false; }
        }

        private void Wheel(object sender, MouseEventArgs e)
        {
            if (!scroll.Visible || e.Delta == 0) return;
            scroll.Value = Math.Max(0, Math.Min(Limit, scroll.Value - Math.Sign(e.Delta) * Px(54)));
            var handled = e as HandledMouseEventArgs;
            if (handled != null) handled.Handled = true;
        }

        private void PlaceRows()
        {
            if (IsDisposed || viewport.Width < 8) return;
            int offset = scroll.Visible ? scroll.Value : 0;
            var visible = entries.Where(e => e.Top + e.Height > offset && e.Top < offset + ClientSize.Height).ToList();
            viewport.SuspendLayout();
            try
            {
                foreach (var key in visibleRows.Keys.Except(visible).ToArray()) { visibleRows[key].Dispose(); visibleRows.Remove(key); }
                foreach (var e in visible)
                {
                    Control row;
                    if (visibleRows.TryGetValue(e, out row) && !e.Day &&
                        ((row.Controls["ReadFull"] != null) != e.HasFull))
                    { row.Dispose(); visibleRows.Remove(e); }
                    if (!visibleRows.TryGetValue(e, out row))
                    {
                        row = e.Day ? DayLabel(e.Body) : MessageRow(e);
                        visibleRows.Add(e, row); viewport.Controls.Add(row);
                    }
                    int x = e.Day ? 0 : e.User ? viewport.ClientSize.Width - e.Width - Px(4) : Px(4);
                    row.SetBounds(x, e.Top - offset, e.Day ? viewport.ClientSize.Width : e.Width, e.Height);
                    if (!e.Day) LayoutMessage(row, e);
                }
            }
            finally { viewport.ResumeLayout(false); }
        }

        private Control DayLabel(string value)
        {
            var day = Ui.Label(value, Ui.Small, Ui.Muted);
            day.Name = "ConversationDay"; day.Dock = DockStyle.None; day.TextAlign = ContentAlignment.MiddleCenter;
            day.MouseWheel += Wheel; return day;
        }

        private Control MessageRow(Entry entry)
        {
            var row = new Surface { Dock = DockStyle.None, CornerRadius = 17, Name = entry.User ? "UserBubble" : "ReplyBubble",
                BackColor = entry.User ? Ui.ColorPair(0xE3EBF6, 0x2B3A54) : Ui.Card };
            var author = Ui.Label(entry.Author, Ui.Bold, Ui.Ink); author.Name = "Author"; author.Dock = DockStyle.None;
            var time = Ui.Label(entry.Time ?? "", Ui.Small, Ui.Muted); time.Name = "Time"; time.Dock = DockStyle.None;
            if (!entry.User && !entry.Empty) row.Controls.Add(new PictureBox { Name = "Brand", Image = QuotaRing.Mark(entry.Author), SizeMode = PictureBoxSizeMode.Zoom });
            var body = new RichTextBox { Name = "MessageText", AccessibleName = entry.Author + "的訊息", Text = entry.Preview, ReadOnly = true,
                TabStop = false, Font = Ui.Body, BorderStyle = BorderStyle.None, ScrollBars = RichTextBoxScrollBars.None,
                DetectUrls = false, BackColor = row.BackColor, ForeColor = Ui.Ink, Margin = Padding.Empty };
            row.Controls.AddRange(new Control[] { author, time, body });
            if(entry.DiscussId!=null && replyMenu.Items.Count>0){body.Tag=entry.DiscussId;body.ContextMenuStrip=replyMenu;}
            if (entry.Revision != null)
            {
                var link = (SoftButton)Ui.Button("查看草稿", false, (s, e) => openDraft(entry.Revision));
                link.Name = "ReplyDraft"; link.Tag = entry.Revision; link.Pill = true; link.SetColors(ButtonTone.Quiet);
                link.AutoSize = false; link.Font = Ui.Small; link.Padding = Padding.Empty; row.Controls.Add(link);
            }
            if (entry.HasFull)
            {
                var full = Ui.Button(entry.Error ? "查看完整錯誤" : "閱讀全文", false, (s, e) => ReadFull(entry));
                full.Name = "ReadFull"; full.Font = Ui.Small; full.Padding = Padding.Empty; full.AutoSize = false; row.Controls.Add(full);
            }
            if(entry.FollowId!=null)
            {
                var follow=(SoftButton)Ui.Button("回到單模型跟進",true,(s,e)=>followDiscussion(entry.FollowId));
                follow.Name="FollowDiscussion";follow.Font=Ui.Small;follow.Pill=true;follow.AutoSize=false;follow.Padding=Padding.Empty;row.Controls.Add(follow);
            }
            row.MouseWheel += Wheel;
            foreach (Control child in row.Controls) child.MouseWheel += Wheel;
            return row;
        }

        private void LayoutMessage(Control row, Entry entry)
        {
            int pad = Px(16), x = pad, y = Px(8);
            Control brand = row.Controls["Brand"], draft = row.Controls["ReplyDraft"];
            if (brand != null) { int side = Math.Min(LineHeight, Px(24)); brand.SetBounds(x, y + (LineHeight - side) / 2, side, side); x += side + Px(7); }
            var author = row.Controls["Author"];
            int aw = AuthorWidth(entry.Author);
            author.SetBounds(x, y, aw, LineHeight); x += aw + Px(6);
            int edge = row.Width - pad;
            if (draft != null) { int w = DraftWidth; draft.SetBounds(edge - w, y, w, LineHeight); edge -= w + Px(4); }
            row.Controls["Time"].SetBounds(x, y, Math.Max(1, edge - x), LineHeight);
            var body = row.Controls["MessageText"];
            if (body.Text != entry.Preview) body.Text = entry.Preview;
            body.SetBounds(pad, y + LineHeight + Px(4), Math.Max(1, row.Width - 2 * pad), entry.BodyHeight);
            var full = row.Controls["ReadFull"];
            if (full != null) full.SetBounds(pad, body.Bottom + Px(2), Math.Max(Px(95), TextRenderer.MeasureText(full.Text, full.Font).Width + Px(18)), Px(27));
            var follow=row.Controls["FollowDiscussion"];
            if(follow!=null)follow.SetBounds(pad,(full==null?body.Bottom:full.Bottom)+Px(3),Math.Min(row.Width-2*pad,Math.Max(Px(126),TextRenderer.MeasureText(follow.Text,follow.Font).Width+Px(18))),Px(29));
        }

        private void ReadFull(Entry entry)
        {
            using (var dialog = new Form())
            {
                var grid = QuotaToolUi.Layout(dialog, entry.Author + (entry.Error ? "的完整錯誤" : "的完整訊息"), new Size(610, 405), -1, 43);
                var body = new RichTextBox { Text = entry.Body, Dock = DockStyle.Fill, BorderStyle = BorderStyle.None,
                    ReadOnly = true, DetectUrls = false, Font = Ui.Body, BackColor = Ui.Card, ForeColor = Ui.Ink };
                grid.Controls.Add(body, 0, 0);
                var close = QuotaToolUi.CloseButton(dialog); grid.Controls.Add(close, 0, 1); dialog.CancelButton = close; dialog.ShowDialog(this);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing){copyMenu.Dispose();replyMenu.Dispose();}
            base.Dispose(disposing);
        }
    }
}
