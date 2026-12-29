using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CursorRotatorWin
{
    public class RewardPreviewForm : Form
    {
        private string Caption;
        private bool IsEn = false;
        private Image SourceImage;
        private Bitmap ScaledImage;
        private int panelW = 360;
        private int panelH = 300;
        private Timer ClickTimer;
        private bool LeftWasDown = true;
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        public RewardPreviewForm(string filename, string caption, bool isEn)
        {
            Caption = caption;
            IsEn = isEn;
            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.Manual;
            this.ShowInTaskbar = false;
            this.BackColor = ColorTranslator.FromHtml("#0A1630");
            this.DoubleBuffered = true;
            this.KeyPreview = true;
            this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SourceImage = EmbeddedAssets.LoadBitmap(filename);
            this.Click += delegate { this.Close(); };
            ClickTimer = new Timer();
            ClickTimer.Interval = 30;
            ClickTimer.Tick += delegate
            {
                bool down = (GetAsyncKeyState(0x01) & 0x8000) != 0;
                if (down && !LeftWasDown) { this.Close(); return; }
                LeftWasDown = down;
            };
            this.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) this.Close();
            };
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            BuildScaled();
            if (ScaledImage != null)
            {
                panelW = ScaledImage.Width + 52;
                panelH = 46 + ScaledImage.Height + 36;
            }
            else
            {
                panelW = 360; panelH = 220;
            }
            this.ClientSize = new Size(panelW, panelH);
            using (GraphicsPath rp = Theme.RoundRect(new RectangleF(0, 0, panelW, panelH), 20))
            {
                this.Region = new Region(rp);
            }
            try
            {
                if (this.Owner != null)
                {
                    Point p = this.Owner.PointToScreen(Point.Empty);
                    this.Location = new Point(p.X + (this.Owner.ClientSize.Width - panelW) / 2,
                        p.Y + (this.Owner.ClientSize.Height - panelH) / 2);
                }
            }
            catch { }
            this.Focus();
            LeftWasDown = true;
            ClickTimer.Start();
            this.Invalidate();
        }

        private void BuildScaled()
        {
            if (SourceImage == null || ScaledImage != null) return;
            try
            {
                int maxW = 430, maxH = 480;
                double scale = Math.Min((double)maxW / SourceImage.Width, (double)maxH / SourceImage.Height);
                int nw = Math.Max(1, (int)Math.Round(SourceImage.Width * scale));
                int nh = Math.Max(1, (int)Math.Round(SourceImage.Height * scale));
                Bitmap bmp = new Bitmap(nw, nh);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    g.DrawImage(SourceImage, 0, 0, nw, nh);
                }
                ScaledImage = bmp;
            }
            catch { ScaledImage = null; }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            Theme.Setup(g);
            using (SolidBrush bg = new SolidBrush(ColorTranslator.FromHtml("#0A1630")))
                g.FillRectangle(bg, this.ClientRectangle);
            using (GraphicsPath bp = Theme.RoundRect(new RectangleF(1, 1, ClientSize.Width - 2, ClientSize.Height - 2), 19))
            using (Pen pen = new Pen(ColorTranslator.FromHtml("#2A4270"), 1.5f))
                g.DrawPath(pen, bp);
            if (ScaledImage == null)
            {
                Theme.TextCenter(g, Caption, Theme.F(22f, true), Theme.TextMain, this.ClientSize.Width / 2f, this.ClientSize.Height / 2f);
                return;
            }
            int iw = ScaledImage.Width, ih = ScaledImage.Height;
            Theme.TextCenter(g, Caption, Theme.F(18f, true), Theme.TextMain, panelW / 2f, 23f);
            RectangleF dst = new RectangleF(26, 46, iw, ih);
            using (GraphicsPath clip = Theme.RoundRect(dst, 12))
            {
                GraphicsState st = g.Save();
                g.SetClip(clip);
                g.DrawImage(ScaledImage, dst);
                g.Restore(st);
            }
            Theme.TextCenter(g, L("点击任意处或按 Esc 关闭", "Click anywhere or press Esc to close"),
                Theme.F(12f, false), Theme.TextMuted, panelW / 2f, panelH - 18f);
        }

        private string L(string zh, string en)
        {
            return IsEn ? en : zh;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (ClickTimer != null) { try { ClickTimer.Stop(); ClickTimer.Dispose(); } catch { } ClickTimer = null; }
                if (ScaledImage != null) { try { ScaledImage.Dispose(); } catch { } ScaledImage = null; }
                if (SourceImage != null) { try { SourceImage.Dispose(); } catch { } SourceImage = null; }
            }
            base.Dispose(disposing);
        }
    }
}