using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace QuotaDesk
{
    // Windows owns the placement of these real notification-area icons, including the overflow.
    internal sealed class ClockIcons : IDisposable
    {
        private readonly Dictionary<string, NotifyIcon> icons = new Dictionary<string, NotifyIcon>();
        private readonly NotifyIcon portrait;
        private readonly Timer frames=new Timer { Interval=180 };
        private readonly Action openOverview;
        private Scholar portraitActor;
        private QuotaMood portraitMood;
        private TheatreMode portraitMode;
        private bool portraitTalk;
        private long eventStart;
        private bool dark;
        private int size;

        internal ClockIcons(ContextMenuStrip menu, Action reveal)
        {
            // Allocate a stable slot per service. A quota update only changes that slot's image and tooltip.
            foreach (string id in Services.DefaultOrder)
            {
                icons.Add(id, CreateIcon(menu, reveal));
            }
            openOverview=reveal;
            portrait = new NotifyIcon { ContextMenuStrip=menu };
            portrait.MouseClick+=(s,e)=>{
                if(e.Button!=MouseButtons.Left)return;
                if(portraitTalk) portrait.ShowBalloonTip(2200,ScholarArt.Names[(int)portraitActor],ScholarArt.MoodText(portraitMood),ToolTipIcon.Info);
                else openOverview();
            };
            frames.Tick+=(s,e)=>{
                if(!portrait.Visible || !Ui.AllowsMotion()) {frames.Stop();if(portrait.Visible) ShowPortrait(portraitActor,portraitMood,true);return;}
                if(portraitMode!=TheatreMode.Continuous && (DateTime.UtcNow.Ticks-eventStart)/TimeSpan.TicksPerMillisecond>=TheatreCue.DurationMs)frames.Stop();
                ShowPortrait(portraitActor,portraitMood,true);
            };
            RefreshAppearance();
        }

        private static NotifyIcon CreateIcon(ContextMenuStrip menu, Action reveal)
        {
            var icon = new NotifyIcon { ContextMenuStrip = menu };
            icon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) reveal(); };
            return icon;
        }

        internal void RefreshAppearance()
        {
            bool next = Ui.WindowsDark("SystemUsesLightTheme");
            int pixels = Math.Max(16, Math.Min(128, SystemInformation.SmallIconSize.Width));
            if (next == dark && pixels == size) return;
            dark = next; size = pixels;
            foreach (var icon in icons.Values) icon.Tag = null;
        }

        internal void Present(IEnumerable<GlanceReading> readings, Scholar? character = null, TheatreMode mode=TheatreMode.Animated, bool talk=true)
        {
            var selected = new HashSet<string>();
            var moods = character.HasValue ? new HashSet<QuotaMood>() : null;
            foreach (var reading in readings)
            {
                if (moods != null) moods.Add(reading.Mood);
                selected.Add(reading.Id);
                var icon = icons[reading.Id];
                var previous = icon.Tag as GlanceReading;
                if (previous == null || previous.State != reading.State || previous.Percent != reading.Percent)
                {
                    var old = icon.Icon;
                    icon.Icon = MakeIcon(reading, size, dark);
                    if (old != null) old.Dispose();
                }
                icon.Tag = reading;
                string tip = reading.Tooltip;
                // .NET Framework NotifyIcon accepts 63 UTF-16 characters.
                if (tip.Length > 63) tip = tip.Substring(0, char.IsHighSurrogate(tip[61]) ? 61 : 62) + "…";
                if (icon.Text != tip) icon.Text = tip;
                if (!icon.Visible) icon.Visible = true;
            }
            foreach (var item in icons) if (!selected.Contains(item.Key)) Hide(item.Value);
            portraitTalk=talk;portraitMode=mode;
            if(character.HasValue && mode!=TheatreMode.Off)
            {
                var mood=GlanceReading.CombinedMood(moods);
                bool changed=portrait.Visible && (portraitActor!=character.Value || portraitMood!=mood);
                if(changed) eventStart=DateTime.UtcNow.Ticks;
                portraitActor=character.Value;portraitMood=mood;
                frames.Enabled=Ui.AllowsMotion() && (mode==TheatreMode.Continuous || mode==TheatreMode.Animated && changed);
                ShowPortrait(portraitActor,portraitMood);
            }
            else {frames.Stop();Hide(portrait);}
        }

        private void ShowPortrait(Scholar character, QuotaMood mood,bool redraw=false)
        {
            string description = ScholarArt.Names[(int)character] + " · " + ScholarArt.MoodText(mood);
            if (redraw || portrait.Icon == null || portrait.Text != description || portrait.Icon.Width != size)
            {
                using (var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb))
                {
                    using (var g = Graphics.FromImage(bitmap))
                    {
                        float t=(float)((DateTime.UtcNow.Ticks-eventStart)/(double)TimeSpan.TicksPerMillisecond/TheatreCue.DurationMs);
                        var bounds=new Rectangle(0,0,size,size);
                        if(frames.Enabled && portraitMode==TheatreMode.Continuous && t>=1)ScholarArt.DrawIdle(g,bounds,character,mood,true);
                        else ScholarArt.Draw(g,bounds,character,mood,frames.Enabled && t<1?t:-1,true);
                    }
                    var old = portrait.Icon;
                    portrait.Icon = ToIcon(bitmap);
                    if (old != null) old.Dispose();
                }
                portrait.Text = description;
            }
            if (!portrait.Visible) portrait.Visible = true;
        }

        private static void Hide(NotifyIcon icon)
        {
            if (icon.Visible) icon.Visible = false;
            var old = icon.Icon;
            if (old != null) { icon.Icon = null; old.Dispose(); }
            icon.Tag = null;
        }

        internal void Hide() { frames.Stop(); foreach (var icon in icons.Values) Hide(icon); Hide(portrait); }

        private static Icon MakeIcon(GlanceReading reading, int size, bool dark)
        {
            using (var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bitmap))
                    FloatingGlyph.DrawStatus(g, size, reading, reading.Percent, dark, Ui.ColorPair(0xF0F3F8, 0x2A3547, dark), 0);
                return ToIcon(bitmap);
            }
        }

        // A single 32-bit ICO frame gives System.Drawing ownership of the icon handle and preserves alpha.
        private static Icon ToIcon(Bitmap bitmap)
        {
            int size = bitmap.Width, pixelBytes = size * size * 4, maskStride = (size + 31) / 32 * 4;
            var mask = new byte[maskStride * size];
            using (var stream = new MemoryStream())
            using (var w = new BinaryWriter(stream))
            {
                // ICONDIR and ICONDIRENTRY.
                w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)1);
                w.Write((byte)size); w.Write((byte)size); w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)32);
                w.Write(40 + pixelBytes + mask.Length); w.Write(22);
                // BITMAPINFOHEADER followed by bottom-up BGRA pixels and DWORD-aligned AND-mask rows.
                w.Write(40); w.Write(size); w.Write(size * 2); w.Write((ushort)1); w.Write((ushort)32);
                w.Write(0); w.Write(pixelBytes); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
                for (int row = 0; row < size; row++)
                    for (int x = 0; x < size; x++)
                    {
                        var color = bitmap.GetPixel(x, size - 1 - row);
                        w.Write(color.ToArgb());
                        if (color.A == 0) mask[row * maskStride + x / 8] |= (byte)(0x80 >> (x % 8));
                    }
                w.Write(mask); w.Flush(); stream.Position = 0;
                using (var frame = new Icon(stream, size, size)) return (Icon)frame.Clone();
            }
        }

        public void Dispose()
        {
            Hide(); frames.Dispose();
            foreach (var icon in icons.Values) icon.Dispose();
            icons.Clear();
            portrait.Dispose();
        }
    }
}
