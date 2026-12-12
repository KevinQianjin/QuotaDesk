using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class SettingsSwitch : CheckBox
    {
        internal SettingsSwitch()
        {
            AutoSize = false;
            Dock = DockStyle.Fill;
            Margin = Padding.Empty;
            Cursor = Cursors.Hand;
            UseMnemonic = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        }

        private bool hovering;
        internal void SetHover(bool value) { hovering = value; Invalidate(); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); SetHover(true); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); SetHover(false); }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(SystemInformation.HighContrast ? SystemColors.Window : hovering && Enabled ? Ui.Pale : Ui.Card);
        }
        protected override void OnCheckedChanged(EventArgs e)
        {
            base.OnCheckedChanged(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            OnPaintBackground(e);
            if (SystemInformation.HighContrast)
            {
                ForeColor = SystemColors.WindowText;
                base.OnPaint(e);
                return;
            }

            if (Width < 3 || Height < 3)
                return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Math.Min(SettingsLayout.ScaleFor(this, g), (Height - 2) / 20f);
            float w = 32 * s, h = 18 * s, y = (Height - h) / 2;
            Color fill = !Enabled ? Ui.Pale : Checked ? Ui.ColorPair(0x585C99, 0xA9B2F7) : Ui.ColorPair(0xD9E0E9, 0x465369);
            Color knob = Checked && Ui.Dark ? Ui.ColorPair(0, 0x263251) : Color.White;
            using (var path = Ui.Rounded(new RectangleF(1, y, w, h), h / 2))
            using (var track = new SolidBrush(fill))
            using (var edge = new Pen(Checked ? fill : Ui.ColorPair(0xA7B3C3, 0x72829B)))
            using (var thumb = new SolidBrush(knob))
            {
                g.FillPath(track, path);
                g.DrawPath(edge, path);
                g.FillEllipse(thumb, 1 + (Checked ? w - h : 0) + 2.5f * s, y + 2.5f * s, h - 5 * s, h - 5 * s);
            }

            int left = (int)Math.Ceiling(w + 10 * s);
            var rect = new Rectangle(left, 0, Math.Max(1, Width - left - 1), Height);
            TextRenderer.DrawText(g, Text, Font, rect, Enabled ? Ui.Ink : Ui.Muted, TextFormatFlags.NoPrefix |
                TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -1, -1));
        }
    }

    internal sealed class SettingsChoice : ComboBox
    {
        internal SettingsChoice()
        {
            DropDownStyle = ComboBoxStyle.DropDownList;
            DrawMode = DrawMode.OwnerDrawFixed;
            FlatStyle = FlatStyle.Flat;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UpdateItemHeight();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            if (IsHandleCreated)
                UpdateItemHeight();
        }

        private void UpdateItemHeight()
        {
            using (var g = CreateGraphics())
                ItemHeight = Math.Max(15, (int)Math.Ceiling(Font.GetHeight(g) + 4 * SettingsLayout.ScaleFor(this, g)));
        }

        protected override void OnSelectedIndexChanged(EventArgs e)
        {
            base.OnSelectedIndexChanged(e);
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnDropDownClosed(EventArgs e)
        {
            base.OnDropDownClosed(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Ui.Card);
            if (Width < 4 || Height < 4)
                return;
            float s = SettingsLayout.ScaleFor(this, g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color ink = Enabled ? Ui.Ink : Ui.Muted;
            Color border = Focused ? Ui.ColorPair(0x6566A4, 0xABB4FF) : Ui.Line;
            Color fill = Ui.Pale;
            if (SystemInformation.HighContrast)
            {
                ink = SystemColors.WindowText;
                fill = SystemColors.Window;
                border = SystemColors.Highlight;
            }

            using (var path = Ui.Rounded(new RectangleF(1, 1, Width - 2, Height - 2), 9 * s))
            using (var brush = new SolidBrush(fill))
            using (var edge = new Pen(border, Focused ? 1.5f * s : s))
            {
                g.FillPath(brush, path);
                g.DrawPath(edge, path);
            }

            int inset = (int)(10 * s), arrow = (int)(24 * s);
            var rect = new Rectangle(inset, 0, Math.Max(1, Width - inset - arrow), Height);
            string caption = SelectedItem == null ? string.Empty : GetItemText(SelectedItem);
            TextRenderer.DrawText(g, caption, Font, rect, ink, TextFormatFlags.SingleLine |
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            float x = Width - 13 * s, y = Height / 2f;
            using (var pen = new Pen(ink, 1.5f * s)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            })
                g.DrawLines(pen, new[] { new PointF(x - 3 * s, y - 1.5f * s), new PointF(x, y + 1.5f * s), new PointF(x + 3 * s, y - 1.5f * s) });
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0)
                return;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            var background = selected ? Ui.ColorPair(0xE3E6F8, 0x353E5C) : Ui.Card;
            var ink = Ui.Ink;
            if (SystemInformation.HighContrast)
            {
                background = selected ? SystemColors.Highlight : SystemColors.Window;
                ink = selected ? SystemColors.HighlightText : SystemColors.WindowText;
            }

            using (var brush = new SolidBrush(background))
                e.Graphics.FillRectangle(brush, e.Bounds);
            var rect = Rectangle.Inflate(e.Bounds, -4, 0);
            TextRenderer.DrawText(e.Graphics, GetItemText(Items[e.Index]), Font, rect, ink, TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            if ((e.State & DrawItemState.Focus) != 0)
                e.DrawFocusRectangle();
            base.OnDrawItem(e);
        }
    }

    internal sealed class SettingsNumberField : Panel
    {
        private readonly NumericUpDown number;
        internal int EditorHeight { get { return number.PreferredHeight; } }

        internal SettingsNumberField(NumericUpDown number)
        {
            this.number = number;
            Dock = DockStyle.Fill;
            Margin = new Padding(3, 2, 3, 2);
            DoubleBuffered = true;
            BackColor = Ui.Card;
            number.BorderStyle = BorderStyle.None;
            number.Dock = DockStyle.None;
            number.Enter += (s, e) => Invalidate();
            number.Leave += (s, e) => Invalidate();
            Controls.Add(number);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (number == null)
                return;
            int inset = Math.Max(4, Font.Height / 3), h = Math.Min(number.PreferredHeight, Height - 2);
            number.SetBounds(inset, Math.Max(1, (Height - h) / 2), Math.Max(1, Width - 2 * inset), Math.Max(1, h));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Width < 4 || Height < 4)
                return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Ui.Rounded(new RectangleF(1, 1, Width - 2, Height - 2), 8 * SettingsLayout.ScaleFor(this, e.Graphics)))
            using (var p = new Pen(ContainsFocus ? Ui.Pine : Ui.Line))
                e.Graphics.DrawPath(p, path);
        }
    }

    internal sealed class TypefacePreview : Control
    {
        private InterfaceTypeface face;
        private ValueMotion sampleMotion;
        private float sampleFrame = 1;
        internal void Audition(bool motion) {
            if(sampleMotion==null) sampleMotion=new ValueMotion(t=>{sampleFrame=t;Invalidate();});
            if(motion && Ui.AllowsMotion()) sampleMotion.Start(); else { sampleMotion.Stop(); sampleFrame=1; Invalidate(); }
        }
        protected override void Dispose(bool disposing) { if(disposing && sampleMotion!=null) sampleMotion.Dispose(); base.Dispose(disposing); }
        internal InterfaceTypeface Face
        {
            get
            {
                return face;
            }

            set
            {
                face = value ?? InterfaceTypeface.Find(null);
                AccessibleDescription = face + Loc.T("，剩餘額度 Codex，86.00%");
                Invalidate();
            }
        }

        internal TypefacePreview(InterfaceTypeface current)
        {
            Name = "TypefacePreview";
            AccessibleName = Loc.T("字體預覽");
            AccessibleRole = AccessibleRole.StaticText;
            Dock = DockStyle.Fill;
            BackColor = Ui.Card;
            Margin = new Padding(0, 2, 0, 4);
            Face = current;
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 5 || Height < 5)
                return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Ui.Card);
            float scale = SettingsLayout.ScaleFor(this, g);
            using (var path = Ui.Rounded(new RectangleF(1, 1, Width - 2, Height - 2), 13 * scale))
            using (var fill = new SolidBrush(Ui.ColorPair(0xF0F2FB, 0x2A324B)))
                g.FillPath(fill, path);
            int inset = (int)(14 * scale), split = Width * 57 / 100;
            if(sampleFrame<1) { float d=Math.Min(Height*.55f,24*scale); using(var pen=new Pen(Ui.Pine,2*scale)) g.DrawArc(pen,inset,(Height-d)/2,d,d,-90,Math.Max(1,310*sampleFrame)); inset+=(int)(d+5*scale); }
            var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
            TextRenderer.DrawText(g, Loc.T("剩餘額度 · Codex"), SettingsLayout.FontFor(this, face.For(TextRole.Title)), new Rectangle(inset, 0, Math.Max(1, split - inset), Height),
                Ui.Ink, flags | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, "86.00%", SettingsLayout.FontFor(this, face.For(TextRole.Number)), new Rectangle(split, 0, Math.Max(1, Width - split - inset), Height),
                Ui.ColorPair(0x494D86, 0xCDD3FF), flags | TextFormatFlags.Right);
        }
    }
}
