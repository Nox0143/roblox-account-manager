using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace RobloxManager
{
    /// Zeichnet das AM-Logo in der Akzentfarbe: fuer Oberflaeche, Fenster, Taskleiste, Infobereich und app.ico.
    public static class Logo
    {
        const float Side = 1030; // Koordinaten unten beziehen sich auf eine Kachel dieser Groesse

        static Color Mix(Color a, Color b, double t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        /// Dreht den Farbton, damit Verlaeufe lebendig wirken (Blau bekommt z. B. Tuerkis)
        static Color Turn(Color c, double degrees)
        {
            double h = ((c.GetHue() + degrees + 360) % 360) / 60, s = c.GetSaturation(), l = c.GetBrightness();
            double q = (1 - Math.Abs(2 * l - 1)) * s, x = q * (1 - Math.Abs(h % 2 - 1)), m = l - q / 2;
            double[][] sectors = { new[] { q, x, 0 }, new[] { x, q, 0 }, new[] { 0, q, x }, new[] { 0, x, q }, new[] { x, 0, q }, new[] { q, 0, x } };
            double[] v = sectors[(int)h % 6];
            return Color.FromArgb((int)((v[0] + m) * 255), (int)((v[1] + m) * 255), (int)((v[2] + m) * 255));
        }

        static PointF P(float x, float y) { return new PointF(x - 112, y - 100); }

        static LinearGradientBrush Gradient(PointF a, PointF b, params Color[] colors)
        {
            LinearGradientBrush g = new LinearGradientBrush(a, b, colors[0], colors[colors.Length - 1]) { WrapMode = WrapMode.TileFlipXY };
            float[] pos = new float[colors.Length];
            for (int i = 0; i < pos.Length; i++) pos[i] = i / (pos.Length - 1f);
            g.InterpolationColors = new ColorBlend { Colors = colors, Positions = pos };
            return g;
        }

        static GraphicsPath Tile(float inset, float radius)
        {
            float s = Side - 2 * inset, d = 2 * radius;
            GraphicsPath p = new GraphicsPath();
            p.AddArc(inset, inset, d, d, 180, 90);
            p.AddArc(inset + s - d, inset, d, d, 270, 90);
            p.AddArc(inset + s - d, inset + s - d, d, d, 0, 90);
            p.AddArc(inset, inset + s - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        static GraphicsPath LetterA()
        {
            GraphicsPath p = new GraphicsPath();
            p.AddPolygon(new[] { P(544, 297), P(742, 575), P(662, 651), P(545, 487), P(373, 757), P(242, 757) });
            return p;
        }

        static GraphicsPath LetterM()
        {
            GraphicsPath p = new GraphicsPath();
            p.AddLines(new[] { P(373, 837), P(525, 579), P(583, 579), P(662, 684), P(934, 450), P(986, 450), P(986, 545) });
            p.AddBezier(P(986, 545), P(890, 628), P(750, 690), P(675, 772));
            p.AddBezier(P(675, 772), P(770, 735), P(890, 660), P(987, 583));
            p.AddLines(new[] { P(987, 583), P(987, 852), P(860, 852), P(860, 697), P(685, 872), P(571, 703), P(513, 815) });
            p.CloseFigure();
            return p;
        }

        static GraphicsPath Swoosh()
        {
            GraphicsPath p = new GraphicsPath();
            p.AddBezier(P(340, 603), P(200, 680), P(130, 775), P(155, 830));
            p.AddBezier(P(155, 830), P(185, 905), P(370, 895), P(620, 783));
            p.AddBezier(P(620, 783), P(420, 845), P(232, 855), P(207, 785));
            p.AddBezier(P(207, 785), P(195, 735), P(255, 665), P(340, 603));
            p.CloseFigure();
            p.AddBezier(P(672, 430), P(820, 355), P(1010, 325), P(1080, 358));
            p.AddBezier(P(1080, 358), P(1140, 395), P(1100, 470), P(986, 545));
            p.AddBezier(P(986, 545), P(1060, 470), P(1080, 400), P(1040, 375));
            p.AddBezier(P(1040, 375), P(985, 345), P(830, 365), P(672, 430));
            p.CloseFigure();
            return p;
        }

        static void Paint(Graphics g, Color accent, bool small)
        {
            Color bright = Mix(Turn(accent, -18), Color.White, .32), deep = Mix(Turn(accent, 12), Color.Black, .12), night = Mix(accent, Color.Black, .9);

            using (GraphicsPath tile = Tile(0, 225))
            using (LinearGradientBrush back = Gradient(new PointF(0, 0), new PointF(Side, Side), Mix(accent, Color.Black, .72), night, Mix(accent, Color.Black, .78)))
                g.FillPath(back, tile);

            if (!small)
            {
                GraphicsState before = g.Save();
                using (GraphicsPath clip = Tile(0, 225)) g.SetClip(clip);
                using (LinearGradientBrush b = Gradient(new PointF(0, 0), new PointF(0, 320), Color.FromArgb(120, accent), Color.FromArgb(0, accent)))
                    g.FillPolygon(b, new[] { new PointF(350, 0), new PointF(520, 0), new PointF(200, 320), new PointF(30, 320) });
                using (LinearGradientBrush b = Gradient(new PointF(0, Side - 300), new PointF(0, Side), Color.FromArgb(0, accent), Color.FromArgb(130, accent)))
                    g.FillPolygon(b, new[] { new PointF(850, Side - 300), new PointF(1000, Side - 300), new PointF(700, Side), new PointF(550, Side) });
                // Leuchten am Rand: mehrere durchsichtige Linien uebereinander
                for (int w = 90; w >= 15; w -= 15)
                    using (GraphicsPath edge = Tile(0, 225))
                    using (Pen pen = new Pen(Color.FromArgb(20, accent), w)) g.DrawPath(pen, edge);
                g.Restore(before);
            }

            float line = small ? 44 : 20;
            using (GraphicsPath edge = Tile(line / 2, 225 - line / 2))
            using (LinearGradientBrush b = Gradient(new PointF(0, 0), new PointF(Side, Side), Mix(bright, Color.White, .25), accent, bright, accent))
            using (Pen pen = new Pen(b, line)) g.DrawPath(pen, edge);

            GraphicsState mark = g.Save();
            float zoom = small ? 1.14f : 1.02f;
            g.TranslateTransform(Side / 2, Side / 2);
            g.ScaleTransform(zoom, zoom);
            g.TranslateTransform(-Side / 2 - 3, -Side / 2 + (small ? 30 : 25));
            using (GraphicsPath a = LetterA())
            using (GraphicsPath m = LetterM())
            using (GraphicsPath s = Swoosh())
            {
                if (!small)
                    foreach (GraphicsPath p in new[] { m, s })
                        for (int w = 54; w >= 18; w -= 12)
                            using (Pen pen = new Pen(Color.FromArgb(13, accent), w) { LineJoin = LineJoin.Round }) g.DrawPath(pen, p);
                using (LinearGradientBrush b = Gradient(P(430, 560), P(990, 850), bright, accent, deep, accent)) g.FillPath(b, m);
                if (!small)
                    using (LinearGradientBrush b = Gradient(P(150, 860), P(1110, 350), bright, accent, Mix(bright, Color.White, .3))) g.FillPath(b, s);
                using (LinearGradientBrush b = Gradient(P(480, 320), P(620, 760), Color.White, Mix(accent, Color.White, .86), Mix(accent, Color.White, .5))) g.FillPath(b, a);
            }
            g.Restore(mark);
        }

        public static Bitmap Draw(int size, Color accent)
        {
            int big = Math.Max(size * 4, 256); // gross zeichnen und verkleinern gibt saubere Kanten
            Bitmap result = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Bitmap b = new Bitmap(big, big, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(b))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.ScaleTransform(big / Side, big / Side);
                    Paint(g, accent, size <= 32);
                }
                using (Graphics g = Graphics.FromImage(result))
                using (ImageAttributes edge = new ImageAttributes())
                {
                    edge.SetWrapMode(WrapMode.TileFlipXY);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(b, new Rectangle(0, 0, size, size), 0, 0, big, big, GraphicsUnit.Pixel, edge);
                }
            }
            return result;
        }

        public static byte[] Png(int size, Color accent)
        {
            using (Bitmap b = Draw(size, accent))
            using (MemoryStream m = new MemoryStream()) { b.Save(m, ImageFormat.Png); return m.ToArray(); }
        }

        public static byte[] Ico(Color accent)
        {
            int[] sizes = { 16, 20, 24, 32, 48, 64, 256 };
            List<byte[]> images = new List<byte[]>();
            foreach (int s in sizes) images.Add(Png(s, accent));
            using (MemoryStream m = new MemoryStream())
            using (BinaryWriter w = new BinaryWriter(m))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    w.Write((byte)sizes[i]); w.Write((byte)sizes[i]); w.Write((short)0); // 256 wird als 0 gespeichert
                    w.Write((short)1); w.Write((short)32); w.Write(images[i].Length); w.Write(offset);
                    offset += images[i].Length;
                }
                foreach (byte[] i in images) w.Write(i);
                w.Flush();
                return m.ToArray();
            }
        }

        public static Icon MakeIcon(Color accent)
        {
            using (MemoryStream m = new MemoryStream(Ico(accent))) return new Icon(m);
        }
    }
}
