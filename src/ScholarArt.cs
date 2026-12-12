using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Reflection;

namespace QuotaDesk
{
    internal static partial class ScholarArt
    {
        internal static string[] Names { get { return Array.ConvertAll(new[]{ "愛因斯坦", "牛頓", "高斯", "憨豆先生", "奧本海默", "圖靈" },Loc.T); } }
        private static readonly Dictionary<Scholar, Bitmap> sheets = new Dictionary<Scholar, Bitmap>();
        internal static string MoodText(QuotaMood mood)
        {
            switch (mood)
            {
                case QuotaMood.Low: return Loc.T("額度偏低");
                case QuotaMood.Working: return Loc.T("奮筆疾書");
                case QuotaMood.High: return Loc.T("額度充裕");
                case QuotaMood.Waiting: return Loc.T("等候新回報");
                default: return Loc.T("平常表情");
            }
        }
        private static Bitmap Sheet(Scholar who)
        {
            Bitmap sheet;
            if (!sheets.TryGetValue(who, out sheet))
                using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("QuotaDesk.Actor." + who + ".png"))
                using (var image = new Bitmap(stream)) sheets.Add(who, sheet = new Bitmap(image));
            return sheet;
        }
        private static float Smooth(float t, float from, float to)
        {
            float u = Math.Max(0, Math.Min(1, (t-from)/(to-from)));
            return u*u*(3-2*u);
        }
        private static float Sin(double angle) { return (float)Math.Sin(angle); }
        private static void Pose(Graphics g, Bitmap sheet, int col, int row, bool compact, float alpha)
        {
            if (alpha <= 0) return;
            int w = sheet.Width / 4, h = sheet.Height / 2;
            var src = compact ? new Rectangle(col*w+w/5, row*h, w*7/10, h*7/10) : new Rectangle(col*w,row*h,w,h);
            var dest = new Rectangle(0,0,100,100);
            if (alpha >= 1) { g.DrawImage(sheet,dest,src,GraphicsUnit.Pixel); return; }
            using (var attr = new ImageAttributes())
            {
                attr.SetColorMatrix(new ColorMatrix { Matrix33 = alpha });
                g.DrawImage(sheet,dest,src.X,src.Y,src.Width,src.Height,GraphicsUnit.Pixel,attr);
            }
        }

        internal static void Draw(Graphics g, RectangleF area, Scholar who, QuotaMood mood, float progress, bool compact = false)
        {
            float size = Math.Min(area.Width,area.Height);
            if (size < 2) return;
            var original = g.Save();
            g.TranslateTransform(area.X+(area.Width-size)/2,area.Y+(area.Height-size)/2);
            g.ScaleTransform(size/100f,size/100f);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            bool live = progress >= 0 && progress < 1;
            float t = live ? progress : 1, mix, lift = 0, tilt = 0;
            int col;
            switch (mood)
            {
                case QuotaMood.Low:
                    col = 0; mix = Smooth(t,.14f,.29f);
                    tilt = 1.15f * Sin(t*Math.PI*6) * Sin(t*Math.PI); break;
                case QuotaMood.High:
                    col = 2; mix = Smooth(t,.17f,.30f);
                    lift = -3.8f * Sin(Math.PI*Smooth(t,.17f,.78f)); tilt = lift*.44f; break;
                case QuotaMood.Working:
                    col = 3; mix = live ? (.5f-.5f*(float)Math.Cos(6*Math.PI*t)) : 1;
                    mix += (1-mix)*Smooth(t,.85f,1); tilt = .9f*Sin(t*6*Math.PI); break;
                case QuotaMood.Waiting:
                    col = 1; mix = Smooth(t,.15f,.37f)*(1-Smooth(t,.66f,.86f)); lift = -mix; break;
                default: col = 1; mix = 0; break;
            }
            if (!compact && mood == QuotaMood.Working) Paper(g,who,mix);
            var body = g.Save();
            g.TranslateTransform(50,97+lift); g.RotateTransform(tilt); g.TranslateTransform(-50,-97);
            var sheet = Sheet(who);
            if (mix < 1) Pose(g,sheet,col,0,compact,1-mix);
            if (mix > 0) Pose(g,sheet,col,1,compact,mix);
            if (!compact && mood == QuotaMood.Waiting)
                Hourglass(g,13+8*mix,66-23*mix,180*Smooth(t,.25f,.70f));
            if (!compact && mood == QuotaMood.Low && live && t>.28f && t<.96f)
            {
                float fall = (t-.28f)*2.85f % 1;
                using (var water = new SolidBrush(Color.FromArgb((int)(200*Sin(Math.PI*fall)),77,175,205)))
                    g.FillEllipse(water,52,46+14*fall,2.1f,3.8f);
            }
            g.Restore(body);
            if (!compact && mood == QuotaMood.High && t>.25f && t<.88f)
            {
                float flight = (t-.25f)/.63f, arc = Sin(flight*Math.PI);
                g.TranslateTransform(14-45*arc,36-37*arc); g.RotateTransform(310*flight);
                if (who == Scholar.Newton)
                {
                    using (var apple = new SolidBrush(Color.FromArgb(206,73,54))) g.FillEllipse(apple,-4,-3,8,8);
                    using (var stem = new Pen(Color.SaddleBrown,1.4f)) g.DrawLine(stem,0,-3,1.6f,-5.7f);
                    g.FillEllipse(Brushes.SeaGreen,1,-6,4,2.3f);
                    g.FillEllipse(Brushes.Bisque,-2,-1.8f,1.4f,1.4f);
                }
                else if (who == Scholar.Einstein)
                {
                    g.FillRectangle(Brushes.Ivory,-4.6f,-1.3f,9.2f,2.6f);
                    using (var edge = new Pen(Color.SlateGray,.6f)) g.DrawRectangle(edge,-4.6f,-1.3f,9.2f,2.6f);
                }
                else
                {
                    PointF[] star = {new PointF(0,-5),new PointF(1.5f,-1.3f),new PointF(5,0),new PointF(1.4f,1.4f),
                        new PointF(0,5),new PointF(-1.3f,1.4f),new PointF(-5,0),new PointF(-1.4f,-1.3f)};
                    g.FillPolygon(Brushes.Goldenrod,star);
                }
            }
            g.Restore(original);
        }
        internal static void DrawIdle(Graphics g, RectangleF area, Scholar actor, QuotaMood mood, bool compact)
        {
            double phase = TheatreCue.IdlePhase * 2 * Math.PI;
            float breath = (float)Math.Sin(phase);
            float nod = (float)Math.Sin(phase * (mood == QuotaMood.Working ? 2 : 1));
            var state = g.Save();
            g.TranslateTransform(area.X + area.Width / 2, area.Bottom);
            g.RotateTransform(nod * (mood == QuotaMood.Low ? 2.2f : 1.4f));
            g.TranslateTransform(-area.X - area.Width / 2, -area.Bottom);
            area.Offset(0, breath * area.Height * .017f);
            Draw(g, area, actor, mood, mood == QuotaMood.Working ? .47f + .07f * nod : -1, compact);
            g.Restore(state);
        }
        private static void Hourglass(Graphics g, float x, float y, float angle)
        {
            var state = g.Save(); g.TranslateTransform(x,y); g.RotateTransform(angle);
            var outline = new[] {new PointF(-5,-8),new PointF(5,-8),new PointF(3.6f,-3.8f),new PointF(.8f,0),new PointF(3.6f,3.8f),
                new PointF(5,8),new PointF(-5,8),new PointF(-3.6f,3.8f),new PointF(-.8f,0),new PointF(-3.6f,-3.8f)};
            g.FillPolygon(Brushes.LightCyan,outline);
            using (var edge = new Pen(Color.DarkSlateGray,.9f)) g.DrawPolygon(edge,outline);
            g.FillPolygon(Brushes.Goldenrod,new[] {new PointF(-3,-5),new PointF(3,-5),new PointF(0,-.6f)});
            g.FillPolygon(Brushes.Goldenrod,new[] {new PointF(-3.8f,7),new PointF(3.8f,7),new PointF(0,3)});
            g.FillRectangle(Brushes.Sienna,-5.8f,-9,11.6f,2); g.FillRectangle(Brushes.Sienna,-5.8f,7,11.6f,2); g.Restore(state);
        }
        private static void Paper(Graphics g, Scholar who, float mix)
        {
            var state = g.Save(); g.TranslateTransform(3,72); g.RotateTransform(-7);
            bool board = who == Scholar.Einstein;
            g.FillRectangle(Brushes.Peru,-10,-7,25,16);
            g.FillRectangle(board ? Brushes.DarkSlateGray : Brushes.Cornsilk,-8.8f,-5.8f,22.6f,13.6f);
            using (var pen = new Pen(board ? Color.Ivory : Color.SlateGray,.85f))
            {
                if (who == Scholar.Newton) g.DrawEllipse(pen,-6,-3.5f,13,5);
                else if (board)
                {
                    using (var font = new Font(FontFamily.GenericSerif,5.5f,FontStyle.Italic,GraphicsUnit.Pixel))
                        g.DrawString("E = mc²",font,Brushes.Ivory,-9,-6);
                }
                else { g.DrawLine(pen,-6,-3,5,-3); g.DrawLine(pen,-6,-.5f,2,0); }
                g.DrawLine(pen,-6,4,1+7*mix,4.2f);
            }
            g.Restore(state);
        }
    }
}
