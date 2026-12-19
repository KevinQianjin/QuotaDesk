using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal static class Ui
    {
        public static bool Dark { get; private set; }

        internal static Color ColorPair(int light, int dark)
        { return ColorPair(light, dark, Dark); }
        internal static Color ColorPair(int light, int dark, bool darkMode)
        { return Color.FromArgb(unchecked((int)0xff000000) | (darkMode ? dark : light)); }
        public static Color Page { get { return ColorPair(0xEFF3FC, 0x10192E); } }
        public static Color Card { get { return ColorPair(0xFFFFFF, 0x1A2740); } }
        public static Color Pine { get { return ColorPair(0x3056E6, 0xA8C0FF); } }
        public static Color Ink { get { return ColorPair(0x111F3B, 0xF5F7FB); } }
        public static Color Muted { get { return ColorPair(0x56647A, 0xBDC8DB); } }
        public static Color Line { get { return ColorPair(0xDDE4EF, 0x394354); } }
        public static Color Pale { get { return ColorPair(0xEDF2FC, 0x273755); } }
        public static Color Error { get { return ColorPair(0xA83D37, 0xFFA39B); } }
        public static Color Warning { get { return ColorPair(0x9A4C06, 0xFFBE71); } }
        public static Color HeaderFill { get { return ColorPair(0x25344E, 0x26344E); } }
        public static Color HeaderSub { get { return Color.FromArgb(210, 222, 239); } }

        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
        private static extern bool ReadSystemParameter(uint action, uint size, out int value, uint flags);

        internal static bool AllowsMotion()
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return true;
            int enabled;
            return !ReadSystemParameter(0x1042, 0, out enabled, 0) || enabled != 0; // SPI_GETCLIENTAREAANIMATION
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr handle, int attribute, ref int value, int size);
        internal static void StyleTitleBar(Form form)
        {
            if (!form.IsHandleCreated || Environment.OSVersion.Platform != PlatformID.Win32NT) return;
            int dark = Dark ? 1 : 0;
            try
            {
                if (DwmSetWindowAttribute(form.Handle, 20, ref dark, 4) != 0)
                    DwmSetWindowAttribute(form.Handle, 19, ref dark, 4);
#if LIQUID
                // Windows 11 may keep a light caption when the app overrides the OS theme.
                if(GlassMaterial.ModernShell && !SystemInformation.HighContrast && form.TopLevel){
                    int caption=ColorTranslator.ToWin32(Dark?Color.FromArgb(19,39,69):Color.FromArgb(232,243,255));
                    int ink=ColorTranslator.ToWin32(Ink);
                    DwmSetWindowAttribute(form.Handle,35,ref caption,4);
                    DwmSetWindowAttribute(form.Handle,36,ref ink,4);
                    DwmSetWindowAttribute(form.Handle,34,ref caption,4);
                }
                if(GlassMaterial.IsSecondary(form)){
                    int rounded=2;
                    DwmSetWindowAttribute(form.Handle,33,ref rounded,4);
                }
#endif
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }

        internal static Color Blend(Color from, Color to, float progress)
        {
            return Color.FromArgb((int)(from.R + (to.R - from.R) * progress),
                (int)(from.G + (to.G - from.G) * progress), (int)(from.B + (to.B - from.B) * progress));
        }

        internal static bool WindowsDark(string preference)
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                try
                {
                    object value = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", preference, 1);
                    return value is int && (int)value == 0;
                }
                catch (System.Security.SecurityException) { }
                catch (UnauthorizedAccessException) { }
                catch (System.IO.IOException) { }
            }
            return false;
        }

        internal static bool UseTheme(string choice)
        {
            bool next = choice == "dark" || (choice != "light" && WindowsDark("AppsUseLightTheme"));
            if (Dark == next) return false;
            Dark = next; return true;
        }
        public static Font Body { get { return InterfaceTypeface.Current.For(TextRole.Body); } }
        public static Font Small { get { return InterfaceTypeface.Current.For(TextRole.Small); } }
        public static Font Bold { get { return InterfaceTypeface.Current.For(TextRole.Bold); } }
        public static Font Heading { get { return InterfaceTypeface.Current.For(TextRole.Heading); } }
        public static Font Large { get { return InterfaceTypeface.Current.For(TextRole.Large); } }
        public static Font Title { get { return InterfaceTypeface.Current.For(TextRole.Title); } }
        public static Font Number { get { return InterfaceTypeface.Current.For(TextRole.Number); } }
        public static Font SmallerNumber { get { return InterfaceTypeface.Current.For(TextRole.SmallerNumber); } }

        public static Color Accent(string service)
        { return Accent(service, Dark); }
        internal static Color Accent(string service, bool darkMode)
        {
            switch (service)
            {
                case Services.Codex: return ColorPair(0x7862D9, 0xB3A2FF, darkMode);
                case Services.Gemini: return ColorPair(0x5D76CE, 0x9BABFF, darkMode);
                case Services.Antigravity: case Services.Other: return ColorPair(0x16897C, 0x63D9BE, darkMode);
                case Services.Kimi: return ColorPair(0x2876AD, 0x74C1FA, darkMode);
                default: return ColorPair(0x476AD9, 0x8FAEFF, darkMode);
            }
        }

        public static Label Label(string text, Font font, Color color)
        {
            return new Label { Text = Loc.T(text), Font = font, ForeColor = color, AutoSize = false,
                Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft,
                Margin = Padding.Empty, UseMnemonic = false };
        }

        public static Button Button(string text, bool primary, EventHandler click)
        {
            var button = new SoftButton { Text = Loc.T(text), Font = Bold, AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(10, 4, 10, 4),
                Margin = new Padding(0, 0, 6, 0), FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false, UseMnemonic = false };
            button.SetColors(primary ? ButtonTone.Primary : ButtonTone.Secondary);
            if (click != null) button.Click += click;
            return button;
        }

        public static TableLayoutPanel Table(int columns, int rows)
        {
            return new LayoutGrid { ColumnCount = columns, RowCount = rows, Dock = DockStyle.Fill,
                BackColor = Color.Transparent, Margin = Padding.Empty, Padding = Padding.Empty };
        }

        public static void Row(TableLayoutPanel t, int height)
        {
            t.RowStyles.Add(height < 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, height));
        }

        public static void Col(TableLayoutPanel t, int width)
        {
            t.ColumnStyles.Add(width < 0 ? new ColumnStyle(SizeType.Percent, -width) : new ColumnStyle(SizeType.Absolute, width));
        }

        public static void OpenOfficial(IWin32Window owner, string service, bool international = false)
        {
            string url = Services.Url(service, international);
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception) { MessageBox.Show(owner, Loc.T("請在瀏覽器開啟 ") + url, Loc.T("官方查詢入口")); }
        }

        public static void ConfigureForm(Form form, string title, Size size, bool fitOverview = false, bool manualScale = false)
        {
            ResizeGuard.Attach(form);
            form.HandleCreated+=(s,e)=>{if(form.TopLevel)StyleTitleBar(form);};
            form.Text = Loc.T(title);
            form.Font = Body;
            if (fitOverview || manualScale) form.AutoScaleMode = AutoScaleMode.None;
            else
            {
                form.AutoScaleDimensions = new SizeF(96, 96);
                form.AutoScaleMode = AutoScaleMode.Dpi;
            }
            form.ClientSize = size;
            form.BackColor = Page; form.ForeColor = Ink;
            form.StartPosition = FormStartPosition.CenterScreen;
            form.Load += (sender, args) =>
            {
                if (!form.TopLevel) { StyleInputs(form); return; }
                if (form.Owner != null) form.Icon = form.Owner.Icon;
                StyleTitleBar(form);
                if (!fitOverview) StyleInputs(form);
#if LIQUID
                GlassMaterial.StyleSecondary(form);
                GlassPanel.Attach(form);
#endif
                Rectangle work = Screen.FromControl(form.Owner??form).WorkingArea;
                // Keep a small desktop margin and the complete window frame, including the close button.
                if(!manualScale && work.Width>=820 && work.Height>=600){
                    int inset=Math.Min(22,Math.Max(8,work.Height/65));
                    work.Inflate(-inset,-inset);
                }
                if (fitOverview
#if LIQUID
                    && !(GlassMaterial.ModernShell && form is RelayWorkbench && GlassPanel.Root!=null)
#endif
                )
                {
                    Size border = form.Size - form.ClientSize;
                    float dpi;
                    using (var g = form.CreateGraphics()) dpi = g.DpiX / 96f;
                    float zoom = Math.Min(dpi, Math.Min((work.Width - border.Width) / (float)size.Width,
                        (work.Height - border.Height) / (float)size.Height));
                    form.MinimumSize = new Size(Math.Min(form.MinimumSize.Width, work.Width), Math.Min(form.MinimumSize.Height, work.Height));
                    form.ClientSize = new Size((int)(size.Width * zoom), (int)(size.Height * zoom));
                    form.Location = new Point(work.Left + (work.Width - form.Width) / 2, work.Top + (work.Height - form.Height) / 2);
                    return;
                }
                if (manualScale && form.Width <= work.Width && form.Height <= work.Height) return;
                form.MinimumSize = new Size(Math.Min(form.MinimumSize.Width, work.Width), Math.Min(form.MinimumSize.Height, work.Height));
                form.Size = new Size(Math.Min(form.Width, work.Width), Math.Min(form.Height, work.Height));
                var owner=form.Owner;
                int x=form.Left,y=form.Top;
                if(form.StartPosition!=FormStartPosition.Manual){
                    Rectangle frame=owner!=null && owner.Visible && form.StartPosition==FormStartPosition.CenterParent?owner.Bounds:work;
                    x=frame.Left+(frame.Width-form.Width)/2;y=frame.Top+(frame.Height-form.Height)/2;
                }
                form.Location=new Point(Math.Max(work.Left,Math.Min(work.Right-form.Width,x)),Math.Max(work.Top,Math.Min(work.Bottom-form.Height,y)));
            };
        }

        // Color editable content explicitly. Native controls continue to draw their own focus and selection.
        internal static void StyleInputs(Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                if (c is TextBoxBase || c is ComboBox || c is ListView || c is NumericUpDown)
                {
                    var text = c as TextBoxBase;
                    c.BackColor = text != null && text.ReadOnly ? Page : Card;
                    c.ForeColor = text != null && text.ReadOnly ? Muted : Ink;
                    if(text!=null && text.ReadOnly && text.BorderStyle==BorderStyle.None && text is RichTextBox){
                        for(Control layer=text.Parent;layer!=null && !(layer is Form);layer=layer.Parent)
                            if(layer is Surface){c.BackColor=Card;c.ForeColor=Ink;break;}
                    }
                }
                else if (c is LinkLabel) ((LinkLabel)c).LinkColor = Pine;
                if (c.HasChildren) StyleInputs(c);
            }
        }

        internal static void ShowMenu(Control anchor,ContextMenuStrip menu,bool dispose=false)
        {
#if LIQUID
            if(GlassMaterial.ModernShell && GlassPanel.Root!=null){
                try{
                    string title=(anchor.AccessibleName??anchor.Text??"").TrimEnd(' ','▾','…');
                    GlassActions.Open(anchor,menu,String.IsNullOrWhiteSpace(title)?Loc.T("更多選項"):title);
                }finally{if(dispose)menu.Dispose();}
                return;
            }
#endif
            menu.Show(anchor,new Point(0,anchor.Height));
        }
        internal static void StyleMenu(ContextMenuStrip menu)
        { StyleMenu(menu, Dark); }
        internal static void StyleMenu(ContextMenuStrip menu, bool darkMode)
        {
            menu.Font = Body;
            menu.BackColor = ColorPair(0xFFFFFF, 0x1A2740, darkMode); menu.ForeColor = ColorPair(0x111F3B, 0xF5F7FB, darkMode);
            menu.Renderer = new ToolStripProfessionalRenderer(new MenuColors(darkMode));
        }

        private sealed class MenuColors : ProfessionalColorTable
        {
            private readonly Color background, selected, border;
            public MenuColors(bool darkMode)
            {
                background = ColorPair(0xFFFFFF, 0x1A2740, darkMode); selected = ColorPair(0xEDF2FC, 0x273755, darkMode);
                border = ColorPair(0xDDE4EF, 0x394354, darkMode);
            }
            public override Color ToolStripDropDownBackground { get { return background; } }
            public override Color ImageMarginGradientBegin { get { return background; } }
            public override Color ImageMarginGradientMiddle { get { return background; } }
            public override Color ImageMarginGradientEnd { get { return background; } }
            public override Color MenuItemSelected { get { return selected; } }
            public override Color MenuItemBorder { get { return border; } }
            public override Color ToolStripBorder { get { return border; } }
            public override Color CheckBackground { get { return selected; } }
        }

        internal static Color BackgroundOf(Control control)
        {
            for (var p = control.Parent; p != null; p = p.Parent)
                if (p.BackColor.A == 255) return p.BackColor;
            return Page;
        }

        internal static GraphicsPath Rounded(RectangleF box, float radius)
        {
            var path = new GraphicsPath();
            float d = Math.Min(2 * radius, Math.Min(box.Width, box.Height));
            if (d < 2) { path.AddRectangle(box); return path; }
            path.AddArc(box.Left, box.Top, d, d, 180, 90); path.AddArc(box.Right - d, box.Top, d, d, 270, 90);
            path.AddArc(box.Right - d, box.Bottom - d, d, d, 0, 90); path.AddArc(box.Left, box.Bottom - d, d, d, 90, 90);
            path.CloseFigure(); return path;
        }
    }

    // One short-lived animation clock per active surface, independent of data collection.
    internal sealed class ValueMotion : IDisposable
    {
        private readonly Timer timer = new Timer { Interval = 24 };
        private readonly Stopwatch elapsed = new Stopwatch();
        private readonly Action<float> draw;
        public ValueMotion(Action<float> draw, int durationMs = 340)
        {
            this.draw = draw;
            timer.Tick += (s, e) =>
            {
                float t = Math.Min(1f, (float)elapsed.ElapsedMilliseconds / durationMs);
                if (t >= 1f) Stop();
                else draw(1f - (1f - t) * (1f - t) * (1f - t));
            };
        }
        public void Start() { elapsed.Restart(); draw(0); timer.Start(); }
        public void Stop()
        {
            if (!timer.Enabled) return;
            timer.Stop(); elapsed.Reset(); draw(1);
        }
        public void Dispose() { timer.Dispose(); }
    }

    internal enum ButtonTone { Primary, Secondary, Quiet, HeaderAction, HeaderSetting }

    internal sealed class SoftButton : Button
    {
        private bool hover;
        private int captionWidth;
        protected override void OnTextChanged(EventArgs e){captionWidth=0;base.OnTextChanged(e);}
        protected override void OnFontChanged(EventArgs e){captionWidth=0;base.OnFontChanged(e);}
        private ButtonTone tone;
        internal bool Pill { get; set; }
        internal void RefreshTone(){SetColors(tone);}
        internal void SetColors(ButtonTone value)
        {
            tone = value;
            bool inHeader = tone == ButtonTone.HeaderAction || tone == ButtonTone.HeaderSetting;
            if (inHeader)
            {
                BackColor = tone == ButtonTone.HeaderAction ? Color.FromArgb(237, 244, 255) : Ui.HeaderFill;
                ForeColor = tone == ButtonTone.HeaderAction ? Color.FromArgb(32, 49, 75) : Color.White;
                FlatAppearance.BorderColor = tone == ButtonTone.HeaderAction ? BackColor : Color.FromArgb(113, 132, 157);
                FlatAppearance.MouseOverBackColor = tone == ButtonTone.HeaderAction ? Color.White : Color.FromArgb(57, 75, 100);
            }
            else
            {
                BackColor = tone == ButtonTone.Primary ? Ui.Pine : tone == ButtonTone.Quiet ? Ui.Pale : Ui.Card;
                ForeColor = tone == ButtonTone.Primary ? Ui.Card : Ui.Pine;
                FlatAppearance.BorderColor = tone == ButtonTone.Primary ? Ui.Pine : Ui.Line;
                FlatAppearance.MouseOverBackColor = tone == ButtonTone.Primary ? Ui.ColorPair(0x1049A5, 0xE3EBFF) : Ui.ColorPair(0xE3EBF4, 0x37475E);
            }
            FlatAppearance.BorderSize = tone == ButtonTone.Quiet ? 0 : 1;
            Invalidate();
        }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 3 || Height < 3) return;
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            if(!GlassMaterial.Slice(g,this))g.Clear(Ui.BackgroundOf(this));
            using (var path = Ui.Rounded(new RectangleF(1, 1, Width - 2, Height - 2), Pill ? (Height - 2) / 2f : Math.Min(14, Height / 2.7f)))
            using (var fill = new SolidBrush(Enabled ? (hover ? FlatAppearance.MouseOverBackColor : BackColor) : Ui.Pale))
            using (var pen = new Pen(FlatAppearance.BorderColor.IsEmpty ? Ui.Line : FlatAppearance.BorderColor))
            {
                g.FillPath(fill, path); if (FlatAppearance.BorderSize > 0) g.DrawPath(pen, path);
            }
            var ink=Enabled?ForeColor:Ui.Muted;
            var flags=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|
                TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis;
            var bounds=Rectangle.Inflate(ClientRectangle,-Math.Min(5,Width/6),-1);
            if(captionWidth==0)captionWidth=TextRenderer.MeasureText(g,Text,Font,Size.Empty,
                TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine).Width;
            if(captionWidth<=bounds.Width)
                TextRenderer.DrawText(g,Text,Font,bounds,ink,flags|TextFormatFlags.SingleLine);
            else if(bounds.Height>=Font.Height*2 && TextRenderer.MeasureText(g,Text,Font,new Size(bounds.Width,int.MaxValue),
                TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.WordBreak).Height<=bounds.Height)
                TextRenderer.DrawText(g,Text,Font,bounds,ink,flags|TextFormatFlags.WordBreak);
            else
            {
                float scale=Math.Max(.85f,bounds.Width/(float)captionWidth);
                using(var fit=new Font(Font.FontFamily,Font.Size*scale,Font.Style,Font.Unit))
                    TextRenderer.DrawText(g,Text,fit,bounds,ink,flags|TextFormatFlags.SingleLine);
            }
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -5, -5));
        }
    }

    internal class Surface : Panel
    {
        public bool Header;
        internal bool Frosted;
        internal int CornerRadius = 18;
        public Surface() { BackColor = Ui.Card; ResizeRedraw=true; DoubleBuffered = true; Dock = DockStyle.Fill; Margin = Padding.Empty; }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if(!GlassMaterial.Slice(e.Graphics,this))e.Graphics.Clear(Ui.BackgroundOf(this));
            if (ClientSize.Width < 5 || ClientSize.Height < 5) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new RectangleF(0.8f, 0.8f, Width - 1.6f, Height - 3.0f);
            float radius = Math.Min(CornerRadius * 1.4f, CornerRadius * e.Graphics.DpiX / 96f);
            if(Frosted && GlassMaterial.Background(e.Graphics,this)){GlassMaterial.Sheet(e.Graphics,rect,radius);return;}
            using (var shadow = Ui.Rounded(new RectangleF(rect.X, rect.Y + 1.5f, rect.Width, rect.Height), radius))
            using (var shade = new SolidBrush(Ui.ColorPair(0xD5DFEE, 0x0D111A))) e.Graphics.FillPath(shade, shadow);
            using (var path = Ui.Rounded(rect, radius))
            using (var brush = new SolidBrush(BackColor))
            using (var pen = new Pen(Header ? Ui.ColorPair(0x25344E, 0x435371) : Ui.Line)) { e.Graphics.FillPath(brush, path); e.Graphics.DrawPath(pen, path); }
        }
    }
}
