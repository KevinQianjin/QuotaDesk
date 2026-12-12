using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QuotaDesk
{
    // The viewport clips only the native tab strip. The original tab pages retain focus traversal
    // and selection semantics for the sidebar, keyboard shortcuts and direct dashboard links.
    internal sealed class SettingsPageViewport : Panel
    {
        private readonly TabControl pages;
        internal SettingsPageViewport(TabControl pages)
        {
            this.pages = pages;
            BackColor = Ui.Card;
            pages.TabStop = false;
            pages.SizeMode = TabSizeMode.Fixed;
            pages.ItemSize = new Size(12, 12);
            Controls.Add(pages);
            pages.HandleCreated += (s, e) => PerformLayout();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (pages == null || Width <= 0 || Height <= 0)
                return;
            var native = pages.DisplayRectangle;
            var size = pages.ClientSize;
            pages.SetBounds(-native.X, -native.Y, Width + native.X + Math.Max(0, size.Width - native.Right),
                Height + native.Y + Math.Max(0, size.Height - native.Bottom));
        }
    }

    internal sealed class SettingsShell : Panel
    {
        private readonly Panel rail;
        private readonly Surface card;
        private readonly SettingsPageViewport viewport;
        private readonly Label heading, brand;
        private readonly PictureBox mark;
        private readonly TabControl pages;
        private readonly SettingsNavItem[] links;
        private readonly Button more;
        private readonly ContextMenuStrip extra=new ContextMenuStrip();
        internal SettingsShell(TabControl pages)
        {
            this.pages = pages;
            Dock = DockStyle.Fill;
            Margin = Padding.Empty;
            BackColor = Ui.Page;
            rail = new Panel
            {
                BackColor = Ui.Page,
                TabIndex = 0,
                AccessibleName = Loc.T("設定類別")
            };
            brand = Ui.Label("QuotaDesk", Ui.Title, Ui.Ink);
            brand.Dock = DockStyle.None;
            brand.AutoEllipsis = false;
            mark = new PictureBox
            {
                SizeMode = PictureBoxSizeMode.Zoom,
                TabStop = false
            };
            using (var stream = typeof(SettingsShell).Assembly.GetManifestResourceStream("QuotaDesk.ico"))
            using (var icon = new Icon(stream, 48, 48))
                mark.Image = icon.ToBitmap();
            rail.Controls.Add(brand);
            rail.Controls.Add(mark);
            links = new SettingsNavItem[pages.TabCount];
            for (int i = 0; i < links.Length; i++)
            {
                int index = i;
                var link = new SettingsNavItem(i, pages.TabPages[i].Text)
                {
                    TabIndex = i
                };
                link.CheckedChanged += (s, e) =>
                {
                    if (link.Checked)
                        pages.SelectedIndex = index;
                };
                links[i] = link;
                rail.Controls.Add(link);
            }

            more=Ui.Button(Loc.T("更多設定 ▾"),false,(s,e)=>extra.Show(more,new Point(0,more.Height)));
            more.Name="MoreSettings";more.AccessibleName=Loc.T("更多設定");more.AutoSize=false;more.Padding=Padding.Empty;
            more.TabIndex=3;rail.Controls.Add(more);
            for(int i=3;i<pages.TabCount;i++)
            {
                int page=i;links[i].Visible=false;
                extra.Items.Add(pages.TabPages[i].Text,null,(s,e)=>pages.SelectedIndex=page);
            }
            Ui.StyleMenu(extra);
            card = new Surface
            {
                Dock = DockStyle.None,
                TabIndex = 1,
                CornerRadius = 21
            };
            heading = Ui.Label("", Ui.Heading, Ui.Ink);
            heading.Dock = DockStyle.None;
            heading.AutoEllipsis = false;
            viewport = new SettingsPageViewport(pages);
            card.Controls.Add(heading);
            card.Controls.Add(viewport);
            Controls.Add(rail);
            Controls.Add(card);
            pages.SelectedIndexChanged += (s, e) => SelectPage();
            SelectPage();
        }

        private void SelectPage()
        {
            int i = pages.SelectedIndex;
            if (i < 0)
                return;
            links[i].Checked = true;
            heading.Text = pages.TabPages[i].Text;
            more.Text=i<3?Loc.T("更多設定 ▾"):heading.Text+" ▾";
        }

        internal void Step(int direction)
        {
            pages.SelectedIndex = (pages.SelectedIndex + links.Length + direction) % links.Length;
            if(pages.SelectedIndex<3)links[pages.SelectedIndex].Focus();else more.Focus();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            PerformLayout();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (viewport == null || Width < 8 || Height < 8)
                return;
            float scale = 1;
            if (IsHandleCreated)
                using (var g = CreateGraphics())
                    scale = SettingsLayout.ScaleFor(this, g);
            Func<int, int> px = n => (int)Math.Round(n * scale);
            var navFont=SettingsLayout.FontFor(this,Ui.Bold);
            int widest=TextRenderer.MeasureText(Loc.T("更多設定 ▾"),navFont).Width;
            foreach(var link in links)if(link!=null)widest=Math.Max(widest,TextRenderer.MeasureText(link.Text,navFont).Width);
            bool wide=Width>=Math.Max(px(706),px(515)+widest+px(48));
            int gap = px(12), brandLeft = px(48);
            int brandWidth = brand.GetPreferredSize(Size.Empty).Width + px(8);
            int rightStart=wide?Math.Max(Math.Max(px(168),widest+px(62)),brandLeft+brandWidth+gap):0;
            int navHeight=Math.Max(px(41),SettingsLayout.FontFor(this,Ui.Bold).Height+px(14));
            int top=wide?0:navHeight+px(4);
            rail.SetBounds(0, 0, wide ? rightStart - gap : Width, wide ? Height : top);
            brand.Visible = mark.Visible = wide;
            if (wide)
            {
                mark.SetBounds(px(7), px(12), px(35), px(35));
                brand.SetBounds(brandLeft, px(8), rail.Width - brandLeft, px(44));
            }

            if(more==null)return;
            if(Loc.English && !wide)more.Text="More ▾";
            else more.Text=pages.SelectedIndex<3?Loc.T("更多設定 ▾"):heading.Text+" ▾";
            for (int i = 0; i < 4; i++)
            {
                Control link=i==3?(Control)more:links[i];
                if(i<3)links[i].Compact = !wide;
                if (wide)
                    link.SetBounds(0,px(70)+i*(navHeight+px(7)),rail.Width,navHeight);
                else
                {
                    int start = i * Width / 4;
                    link.SetBounds(start, 0, (i + 1) * Width / 4 - start - px(3), top - px(5));
                }
            }

            card.SetBounds(rightStart, top, Math.Max(1, Width - rightStart), Math.Max(1, Height - top));
            bool shortPage = card.Height < px(379);
            int inset = px(shortPage ? 12 : 19);
            heading.Font = SettingsLayout.FontFor(this, shortPage ? Ui.Title : Ui.Heading);
            int headerHeight = Math.Max(heading.Font.Height + px(2), px(shortPage ? 30 : 46));
            heading.SetBounds(inset, px(shortPage ? 3 : 6), card.Width - 2 * inset, headerHeight);
            int bodyTop = headerHeight + px(shortPage ? 5 : 11);
            viewport.SetBounds(inset, bodyTop, Math.Max(1, card.Width - 2 * inset), Math.Max(1, card.Height - bodyTop - px(shortPage ? 8 : 15)));
        }

        protected override void Dispose(bool disposing)
        {
            if(disposing && extra!=null) extra.Dispose();
            if (disposing && mark != null && mark.Image != null)
            {
                mark.Image.Dispose();
                mark.Image = null;
            }

            base.Dispose(disposing);
        }
    }

    internal sealed class SettingsNavItem : RadioButton
    {
        private readonly int glyph;
        private bool hover;
        internal bool Compact;
        internal SettingsNavItem(int glyph, string title)
        {
            this.glyph = glyph;
            Text = AccessibleName = title;
            Name = "Section" + glyph;
            AutoSize = false;
            Font = Ui.Bold;
            Cursor = Cursors.Hand;
            BackColor = Ui.Page;
            UseMnemonic = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnCheckedChanged(EventArgs e)
        {
            base.OnCheckedChanged(e);
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            hover = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hover = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 3 || Height < 3)
                return;
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float scale = SettingsLayout.ScaleFor(this, g);
            Color ink = Checked ? Ui.ColorPair(0x3C4079, 0xE0E2FF) : Ui.Muted;
            Color fill = Checked ? Ui.ColorPair(0xE3E6F8, 0x353E5C) : hover ? Ui.Line : BackColor;
            if (SystemInformation.HighContrast)
            {
                fill = Checked ? SystemColors.Highlight : SystemColors.Window;
                ink = Checked ? SystemColors.HighlightText : SystemColors.WindowText;
            }

            using (var path = Ui.Rounded(new RectangleF(1, 1, Width - 2, Height - 2), 13 * scale))
            using (var brush = new SolidBrush(fill))
                g.FillPath(brush, path);
            string caption=Text;
            if(Compact && Loc.English && glyph<3 && CommandStrip.TextWidth(g,Text,Font)+10>Width)
                caption=new[]{"Cards","Display","Widget"}[glyph];
            bool showIcon=Width>CommandStrip.TextWidth(g,caption,Font)+50*scale;
            int left = showIcon ? (int)(43 * scale) : 3;
            if (showIcon)
                DrawIcon(g, ink, scale);
            var bounds = new Rectangle(left, 0, Math.Max(1, Width - left - 3), Height);
            TextRenderer.DrawText(g, caption, Font, bounds, ink, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | (showIcon ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter));
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -5, -5), ink, fill);
        }

        private void DrawIcon(Graphics g, Color ink, float scale)
        {
            var saved = g.Save();
            g.TranslateTransform(13 * scale, (Height - 19 * scale) / 2);
            g.ScaleTransform(scale, scale);
            using (var p = new Pen(ink, 1.65f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            })
            {
                if (glyph == 0)
                    for (int i = 0; i < 4; i++)
                    {
                        using (var cell = Ui.Rounded(new RectangleF(1 + i % 2 * 9, 1 + i / 2 * 9, 6.5f, 6.5f), 1.7f))
                            g.DrawPath(p, cell);
                    }
                else if (glyph == 1)
                {
                    g.DrawEllipse(p, 6, 6, 7, 7);
                    for (int i = 0; i < 8; i++)
                    {
                        double a = i * Math.PI / 4;
                        float x = (float)Math.Cos(a), y = (float)Math.Sin(a);
                        g.DrawLine(p, 9.5f + 6 * x, 9.5f + 6 * y, 9.5f + 8.5f * x, 9.5f + 8.5f * y);
                    }
                }
                else if (glyph == 2)
                {
                    using (var window = Ui.Rounded(new RectangleF(1, 2, 17, 13), 3))
                        g.DrawPath(p, window);
                    g.DrawLine(p, 5, 18, 14, 18);
                    g.DrawLine(p, 4, 6, 9, 6);
                }
                else if (glyph == 3)
                {
                    var star = new PointF[10];
                    for (int i = 0; i < star.Length; i++)
                    {
                        double a = i * Math.PI / 5 - Math.PI / 2;
                        float r = i % 2 == 0 ? 8.8f : 4.3f;
                        star[i] = new PointF(9.5f + r * (float)Math.Cos(a), 9.5f + r * (float)Math.Sin(a));
                    }

                    g.DrawPolygon(p, star);
                }
                else
                    for (int i = 0; i < 3; i++)
                    {
                        int x = i == 1 ? 12 : 6, y = 3 + 6 * i;
                        g.DrawLine(p, 1, y, x - 2, y);
                        g.DrawLine(p, x + 2, y, 18, y);
                        g.DrawEllipse(p, x - 2, y - 2, 4, 4);
                    }
            }

            g.Restore(saved);
        }
    }
}
