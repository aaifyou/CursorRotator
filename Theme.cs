using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace CursorRotatorWin
{
    public static class Theme
    {
        public static readonly Color BgDeep = ColorTranslator.FromHtml("#050912");
        public static readonly Color PanelBg = ColorTranslator.FromHtml("#0B1426");
        public static readonly Color PanelBg2 = ColorTranslator.FromHtml("#10203B");
        public static readonly Color Cyan = ColorTranslator.FromHtml("#00E5FF");
        public static readonly Color Purple = ColorTranslator.FromHtml("#C084FC");
        public static readonly Color Gold = ColorTranslator.FromHtml("#FFC857");
        public static readonly Color Emerald = ColorTranslator.FromHtml("#00E676");
        public static readonly Color TextMain = Color.White;
        public static readonly Color TextSub = ColorTranslator.FromHtml("#DCE8FF");
        public static readonly Color TextMuted = ColorTranslator.FromHtml("#A4BAE0");
        public static readonly Color Danger = ColorTranslator.FromHtml("#FF5C7C");

        private static readonly Dictionary<string, Font> Fonts = new Dictionary<string, Font>();

        public static Font F(float px, bool bold)
        {
            string key = px.ToString("0.0") + "|" + (bold ? "b" : "n");
            Font f;
            if (Fonts.TryGetValue(key, out f)) return f;
            FontStyle st = bold ? FontStyle.Bold : FontStyle.Regular;
            f = new Font("Microsoft YaHei UI", px, st, GraphicsUnit.Pixel);
            Fonts[key] = f;
            return f;
        }

        // 与 Python 版 self.font(size) 的像素换算保持一致：max(12, round(size * 1.03))
        public static Font PF(float tkSize, bool bold)
        {
            float px = (float)Math.Round(tkSize * 1.03f);
            if (px < 12f) px = 12f;
            return F(px, bold);
        }

        public static Font PMono(float tkSize, bool bold)
        {
            float px = (float)Math.Round(tkSize * 1.03f);
            if (px < 12f) px = 12f;
            string key = "mono|" + px.ToString("0.0") + "|" + (bold ? "b" : "n");
            Font f;
            if (Fonts.TryGetValue(key, out f)) return f;
            f = new Font("Consolas", px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            Fonts[key] = f;
            return f;
        }

        public static Color A(Color c, int alpha)
        {
            if (alpha < 0) alpha = 0;
            if (alpha > 255) alpha = 255;
            return Color.FromArgb(alpha, c.R, c.G, c.B);
        }

        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.5f)
            {
                p.AddRectangle(r);
                return p;
            }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRound(Graphics g, RectangleF r, float radius, Color fill)
        {
            using (GraphicsPath p = RoundRect(r, radius))
            using (SolidBrush b = new SolidBrush(fill))
            {
                g.FillPath(b, p);
            }
        }

        public static void DrawRound(Graphics g, RectangleF r, float radius, Color fill, Color border, float borderWidth)
        {
            using (GraphicsPath p = RoundRect(r, radius))
            using (SolidBrush b = new SolidBrush(fill))
            using (Pen pen = new Pen(border, borderWidth))
            {
                g.FillPath(b, p);
                if (border.A > 0) g.DrawPath(pen, p);
            }
        }

        public static void Text(Graphics g, string s, Font f, Color c, float x, float y)
        {
            using (SolidBrush b = new SolidBrush(c))
            {
                g.DrawString(s, f, b, x, y);
            }
        }

        public static void TextCenter(Graphics g, string s, Font f, Color c, float cx, float cy)
        {
            StringFormat sf = new StringFormat();
            sf.Alignment = StringAlignment.Center;
            sf.LineAlignment = StringAlignment.Center;
            using (SolidBrush b = new SolidBrush(c))
            {
                g.DrawString(s, f, b, new RectangleF(cx - 500, cy - 100, 1000, 200), sf);
            }
        }

        public static void TextRight(Graphics g, string s, Font f, Color c, float rx, float cy)
        {
            StringFormat sf = new StringFormat();
            sf.Alignment = StringAlignment.Far;
            sf.LineAlignment = StringAlignment.Center;
            using (SolidBrush b = new SolidBrush(c))
            {
                g.DrawString(s, f, b, new RectangleF(rx - 600, cy - 100, 600, 200), sf);
            }
        }

        public static void TextLeftMiddle(Graphics g, string s, Font f, Color c, float lx, float cy)
        {
            StringFormat sf = new StringFormat();
            sf.Alignment = StringAlignment.Near;
            sf.LineAlignment = StringAlignment.Center;
            using (SolidBrush b = new SolidBrush(c))
            {
                g.DrawString(s, f, b, new RectangleF(lx, cy - 100, 1200, 200), sf);
            }
        }

        public static float Measure(Graphics g, string s, Font f)
        {
            return g.MeasureString(s, f).Width;
        }

        public static void Setup(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        }
    }
}