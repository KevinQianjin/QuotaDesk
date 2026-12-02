using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace QuotaDesk
{
    // Original vector puppets. Geometry is in a single 148 x 100 illustration space for both views.
    internal static class ScholarArt
    {
        private static readonly Color Ink = Color.FromArgb(49, 44, 58), Skin = Color.FromArgb(255, 214, 174),
            Blush = Color.FromArgb(241, 158, 143), Paper = Color.FromArgb(255, 239, 207),
            Silver = Color.FromArgb(236, 230, 220), Gold = Color.FromArgb(248, 191, 91),
            Water = Color.FromArgb(78, 186, 233), Chalk = Color.FromArgb(235, 249, 218);

        internal static readonly string[] Names = { "愛因斯坦", "牛頓", "高斯" };
        internal static string MoodText(QuotaMood mood)
        {
            switch (mood)
            {
                case QuotaMood.Low: return "額度偏低";
                case QuotaMood.Working: return "奮筆疾書";
                case QuotaMood.High: return "額度充裕";
                case QuotaMood.Waiting: return "等候新回報";
                default: return "等候額度";
            }
        }

        private static void Oval(Graphics g, Color color, float x, float y, float w, float h, bool outline = false)
        {
            using (var b = new SolidBrush(color)) g.FillEllipse(b, x, y, w, h);
            if (outline) using (var p = new Pen(Ink, 1.7f)) g.DrawEllipse(p, x, y, w, h);
        }
        private static void Shape(Graphics g, Color color, params float[] coordinates)
        {
            var points = new PointF[coordinates.Length / 2];
            for (int i = 0; i < points.Length; i++) points[i] = new PointF(coordinates[2 * i], coordinates[2 * i + 1]);
            using (var b = new SolidBrush(color)) g.FillPolygon(b, points);
            using (var p = new Pen(Ink, 1.7f) { LineJoin = LineJoin.Round }) g.DrawPolygon(p, points);
        }
        private static void Line(Graphics g, Color color, float width, float x, float y, float endX, float endY)
        {
            using (var p = new Pen(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLine(p, x, y, endX, endY);
        }
        private static void Curve(Graphics g, Color color, float width, float x, float y, float a, float b,
            float c, float d, float endX, float endY)
        {
            using (var p = new Pen(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawBezier(p, x, y, a, b, c, d, endX, endY);
        }
        private static void Star(Graphics g, float x, float y, float r)
        {
            Shape(g, Gold, x, y - r, x + r * .28f, y - r * .26f, x + r, y, x + r * .28f, y + r * .26f, x, y + r, x - r * .28f, y + r * .26f, x - r, y, x - r * .28f, y - r * .26f);
        }
        private static void Apple(Graphics g, float x, float y, float r, bool core)
        {
            if (core) Shape(g, Paper, x - r, y - r * .6f, x + r, y - r * .6f, x + r * .3f, y, x + r, y + r * .7f, x - r, y + r * .7f, x - r * .3f, y);
            else
            {
                Oval(g, Color.FromArgb(233, 103, 91), x - r, y - r * .6f, 2 * r, 1.75f * r, true);
                Oval(g, Paper, x - r * .55f, y - r * .19f, r * .35f, r * .45f);
            }
            Line(g, Ink, 1.9f, x, y - r * .45f, x + 1.7f, y - r * 1.24f);
            Oval(g, Color.FromArgb(117, 174, 123), x + 1, y - r * 1.37f, r * .95f, r * .49f);
        }

        private static void Blackboard(Graphics g, Scholar who, float beat)
        {
            if (who == Scholar.Einstein)
            {
                Shape(g, Color.FromArgb(188, 137, 102), 83, 32, 136, 36, 134, 71, 81, 67);
                Shape(g, Color.FromArgb(48, 91, 88), 86, 36, 132, 39, 130, 66, 85, 63);
                // E = mc² in hand-drawn chalk, legible without a font at small sizes.
                Line(g, Chalk, 1.7f, 91, 42, 90, 51); Line(g, Chalk, 1.7f, 91, 42, 97, 42);
                Line(g, Chalk, 1.6f, 91, 46, 95, 46); Line(g, Chalk, 1.6f, 90, 51, 96, 51);
                Line(g, Chalk, 1.4f, 99, 46, 104, 47); Line(g, Chalk, 1.4f, 99, 50, 104, 51);
                Curve(g, Chalk, 1.6f, 107, 52, 107, 43, 111, 46, 111, 51); Curve(g, Chalk, 1.6f, 111, 51, 112, 43, 115, 45, 115, 52);
                Curve(g, Chalk, 1.6f, 123, 48, 117, 44, 115, 55, 122, 53); Line(g, Chalk, 1.2f, 124, 43, 127, 42);
                Line(g, Chalk, 1.2f, 127, 42, 124, 46); Line(g, Chalk, 1.2f, 124, 46, 128, 46);
                Line(g, Chalk, 1.5f, 90, 57, 100 + 9 * beat, 58);
            }
            else
            {
                Shape(g, Paper, 76, 71, 98, 67, 110, 71, 129, 68, 137, 80, 114, 84, 103, 81, 83, 85);
                Line(g, Ink, 1.3f, 110, 72, 114, 81);
                if (who == Scholar.Newton)
                {
                    using (var p = new Pen(Color.FromArgb(84, 116, 146), 1.4f)) g.DrawEllipse(p, 90, 72, 16, 5);
                    Oval(g, Gold, 97, 73, 3, 3); Line(g, Ink, 1, 117, 75, 126, 73);
                }
                else
                {
                    Line(g, Ink, 1.5f, 88, 74, 95, 73); Line(g, Ink, 1.5f, 95, 73, 90, 78); Line(g, Ink, 1.5f, 90, 78, 97, 77);
                    Line(g, Ink, 1, 100, 73, 104, 74); Line(g, Ink, 1, 100, 76, 106, 77);
                }
                Line(g, Ink, 1, 118, 78, 123 + 3 * beat, 77);
            }
        }

        private static void Head(Graphics g, Scholar who, QuotaMood mood, float beat)
        {
            if (who == Scholar.Einstein)
                Shape(g, Silver, 27, 56, 16, 58, 21, 50, 12, 47, 21, 40, 12, 35, 24, 34, 17, 25, 31, 27, 29, 17,
                    40, 22, 45, 12, 51, 21, 59, 13, 61, 21, 72, 14, 71, 23, 83, 20, 78, 29, 87, 32, 79, 37, 86, 44, 76, 46,
                    83, 53, 73, 54, 75, 62, 62, 58, 33, 65);
            if (who == Scholar.Newton)
            {
                Oval(g, Color.FromArgb(202, 190, 179), 19, 21, 60, 49, true);
                for (int i = 0; i < 4; i++)
                {
                    Oval(g, Silver, 18 + (i % 2) * 3, 39 + i * 6, 15, 13, true);
                    Oval(g, Silver, 66 - (i % 2) * 2, 39 + i * 6, 15, 13, true);
                }
            }
            Oval(g, Skin, 25, 42, 10, 12, true); Oval(g, Skin, 70, 42, 10, 12, true);
            Oval(g, Skin, 29, 23, 47, 43, true);
            if (who == Scholar.Einstein)
            {
                Shape(g, Silver, 25, 37, 31, 26, 43, 20, 61, 21, 73, 27, 78, 36, 67, 31, 62, 33, 56, 27, 42, 32, 45, 27, 34, 34, 33, 40);
                Curve(g, Ink, 1, 22, 33, 28, 33, 29, 30, 33, 28);
            }
            else if (who == Scholar.Newton)
            {
                Oval(g, Silver, 25, 21, 25, 14, true); Oval(g, Silver, 48, 20, 25, 14, true);
                Curve(g, Ink, 1.2f, 32, 29, 39, 30, 45, 24, 47, 24); Curve(g, Ink, 1.2f, 52, 24, 57, 29, 63, 31, 68, 29);
            }
            else
            {
                Shape(g, Color.FromArgb(81, 91, 106), 24, 29, 25, 21, 35, 14, 54, 13, 65, 16, 73, 15, 79, 19, 76, 26, 62, 29, 54, 28, 41, 34, 24, 35);
                Shape(g, Color.FromArgb(45, 62, 76), 25, 30, 49, 25, 75, 24, 80, 28, 69, 33, 50, 31, 31, 36, 25, 36);
                Line(g, Gold, 1.4f, 30, 30, 49, 27);
                Curve(g, Silver, 3, 30, 37, 28, 40, 32, 44, 32, 47);
            }
            bool happy = mood == QuotaMood.High, sad = mood == QuotaMood.Low;
            float dy = sad ? 1.5f * beat : 0;
            Curve(g, Ink, 1.9f, 38, 39 + dy, 41, 39, 45, 38, 47, sad ? 35 : 39);
            Curve(g, Ink, 1.9f, 57, sad ? 35 : 39, 61, 38, 64, 39, 67, 39 + dy);
            if (happy || sad)
            {
                float bend = happy ? 38 : 49;
                Curve(g, Ink, 2.1f, 38, 45, 40, bend, 46, bend, 48, 44);
                Curve(g, Ink, 2.1f, 57, 44, 60, bend, 65, bend, 67, 45);
            }
            else
            {
                Oval(g, Ink, 44, 41, 3.6f, 5.5f); Oval(g, Ink, 62, 41, 3.6f, 5.5f);
                Oval(g, Color.White, 45, 41.6f, 1.2f, 1.3f); Oval(g, Color.White, 63, 41.6f, 1.2f, 1.3f);
            }
            Oval(g, Blush, 34, 48, 7, 3); Oval(g, Blush, 66, 48, 6, 3);
            Curve(g, Ink, 1.35f, 53, 44, 52, 48, 58, 49, 53, 50);
            if (happy)
            {
                using (var smile = new GraphicsPath())
                {
                    smile.AddBezier(45, 53, 50, 55, 57, 55, 64, 51);
                    smile.AddBezier(64, 51, 62, 63, 51, 66, 45, 53);
                    using (var fill = new SolidBrush(Ink)) g.FillPath(fill, smile);
                }
                Curve(g, Paper, 1.6f, 48, 55, 52, 57, 58, 56, 61, 54);
                Curve(g, Blush, 1.6f, 53, 60, 55, 58, 58, 58, 59, 58);
            }
            else if (sad)
            {
                Oval(g, Ink, 48, 54, 13, 7 + 2 * beat);
                Oval(g, Blush, 51, 58, 7, 2);
            }
            else Curve(g, Ink, 1.6f, 49, 57, 52, 58, 56, 58, 59, 56);
            if (who == Scholar.Einstein)
                Shape(g, Silver, 42, 55, 47, 51, 52, 51, 54, 52, 58, 51, 65, 55, 62, 56, 55, 54, 50, 55, 44, 57);
            if (sad)
            {
                for (int i = 0; i < 2; i++)
                {
                    float x = i == 0 ? 38 : 67, direction = i == 0 ? -1 : 1, end = x + direction * (12 + 3 * beat);
                    Curve(g, Water, 2.7f, x, 46, x + direction * 12, 39, end, 57, end, 63 + 4 * beat);
                    Oval(g, Water, end - 1.7f, 67 + 4 * beat, 3.4f, 5.6f);
                }
            }
        }

        private static void Hourglass(Graphics g, float turn)
        {
            var state = g.Save(); g.TranslateTransform(108, 58); g.RotateTransform(turn);
            Shape(g, Color.FromArgb(206, 235, 232), -8, -11, 8, -11, 6, -5, 2, 0, 6, 5, 8, 11, -8, 11, -6, 5, -2, 0, -6, -5);
            Shape(g, Gold, -5, 9, 0, 3, 5, 9); Line(g, Gold, 1.5f, 0, -2, 0, 4);
            Line(g, Ink, 3, -9, -12, 9, -12); Line(g, Ink, 3, -9, 12, 9, 12); g.Restore(state);
        }

        internal static void Draw(Graphics g, RectangleF area, Scholar who, QuotaMood mood, float progress)
        {
            if (area.Width < 2 || area.Height < 2) return;
            var original = g.Save();
            float scale = Math.Min(area.Width / 148f, area.Height / 100f);
            g.TranslateTransform(area.X + (area.Width - 148 * scale) / 2, area.Y + (area.Height - 100 * scale) / 2);
            g.ScaleTransform(scale, scale); g.SmoothingMode = SmoothingMode.AntiAlias;
            bool moving = progress >= 0 && progress < 1;
            float t = moving ? progress : .34f;
            float wave = (float)Math.Sin(t * Math.PI * 8), beat = (wave + 1) / 2;
            float hop = moving && mood == QuotaMood.High ? Math.Abs((float)Math.Sin(3 * Math.PI * t)) * 8 : 0;
            Oval(g, Color.FromArgb(55, 39, 45, 60), 20 + hop / 2, 88, 69 - hop, 6);
            if (mood == QuotaMood.Working) Blackboard(g, who, beat);
            var body = g.Save(); g.TranslateTransform(0, -hop);
            Color coat = who == Scholar.Einstein ? Color.FromArgb(199, 149, 111) :
                who == Scholar.Newton ? Color.FromArgb(86, 122, 153) : Color.FromArgb(96, 139, 120);
            Shape(g, Ink, 39, 81, 52, 81, 51, 90, 34, 90, 33, 87);
            Shape(g, Ink, 57, 81, 66, 80, 72, 85, 72, 89, 56, 89);
            Shape(g, coat, 30, 82, 31, 73, 37, 63, 45, 60, 59, 60, 68, 64, 75, 82, 61, 86, 44, 84);
            Shape(g, Paper, 43, 62, 51, 65, 61, 61, 57, 74, 52, 80);
            if (who == Scholar.Newton) Shape(g, Paper, 49, 66, 56, 65, 60, 75, 53, 73, 48, 76);
            else Shape(g, who == Scholar.Einstein ? Color.FromArgb(138, 82, 62) : Gold, 49, 66, 55, 66, 54, 71, 57, 76, 53, 79, 51, 72);
            Line(g, Ink, 1.4f, 45, 65, 40, 71); Line(g, Ink, 1.3f, 41, 73, 48, 81);
            Oval(g, Gold, 61, 77, 2.5f, 2.5f);
            if (mood == QuotaMood.High)
            {
                float raised = 48 - beat * 6;
                Curve(g, Ink, 8, 36, 70, 29, 72, 22, 58, 19, raised);
                Curve(g, coat, 5, 36, 70, 29, 72, 22, 58, 19, raised);
                Oval(g, Skin, 15, raised - 4, 8, 8, true);
            }
            var head = g.Save();
            if (moving)
            {
                g.TranslateTransform(52, 59); g.RotateTransform(mood == QuotaMood.Working ? wave * 4 : mood == QuotaMood.Low ? wave * 3 : 0);
                g.TranslateTransform(-52, -59);
            }
            Head(g, who, mood, beat); g.Restore(head);
            float handX = 72, handY = 72;
            if (mood == QuotaMood.Working) { handX = who == Scholar.Einstein ? 82 + 5 * wave : 88 + 5 * wave; handY = who == Scholar.Einstein ? 62 - beat * 4 : 73 - beat * 2; }
            if (mood == QuotaMood.High) { handX = 81; handY = 57 - beat * 6; }
            if (mood == QuotaMood.Waiting) { handX = 69; handY = 57; }
            Curve(g, Ink, 8, 65, 68, 69, 76, handX - 4, handY + 5, handX, handY);
            Curve(g, coat, 5, 65, 68, 69, 76, handX - 4, handY + 5, handX, handY);
            if (mood == QuotaMood.Working)
            {
                if (who == Scholar.Einstein) Line(g, Chalk, 2.7f, handX - 2, handY + 2, handX + 8, handY - 5);
                else
                {
                    Line(g, Ink, 2.2f, handX + 7, handY + 4, handX - 2, handY - 8);
                    if (who == Scholar.Newton) Shape(g, Paper, handX - 2, handY - 6, handX - 9, handY - 11, handX - 10, handY - 19, handX - 4, handY - 15);
                    else Line(g, Gold, 2.3f, handX + 3, handY - 1, handX - 3, handY - 9);
                }
            }
            Oval(g, Skin, handX - 3, handY - 3, 7, 7, true);
            g.Restore(body);
            if (mood == QuotaMood.Low)
            {
                if (who == Scholar.Newton) Apple(g, 82, 69, 6, true);
                else if (who == Scholar.Einstein) Line(g, Paper, 4, 75, 70, 80, 68);
                else Shape(g, Paper, 75, 70, 80, 67, 86, 70, 81, 73);
            }
            if (mood == QuotaMood.Waiting) Hourglass(g, moving ? 180 * Math.Min(1, t * 2) : 180);
            if (mood == QuotaMood.High)
            {
                for (int i = 0; i < 3; i++)
                {
                    float phase = (t * 2 + i / 3f) % 1, x = 82 + phase * 49, y = 56 - 30 * (float)Math.Sin(phase * Math.PI);
                    if (who == Scholar.Newton) Apple(g, x, y, 5.2f, false);
                    else if (who == Scholar.Einstein && i == 1)
                    {
                        float off = (float)Math.Cos(phase * 9) * 4;
                        Line(g, Ink, 5, x - off, y - 2, x + off, y + 2); Line(g, Paper, 3.4f, x - off, y - 2, x + off, y + 2);
                    }
                    else Star(g, x, y, 3.8f + i * .7f);
                }
            }
            g.Restore(original);
        }
    }
}
