using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CursorRotatorWin
{
    public static class ThemeHandCursors
    {
        private static Cursor cached;
        private static string cachedPath;

        public static Cursor Get()
        {
            string path = null;
            try
            {
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors"))
                {
                    if (key != null) path = key.GetValue("Hand") as string;
                }
            }
            catch { }
            try
            {
                if (!string.IsNullOrEmpty(path)) path = Environment.ExpandEnvironmentVariables(path.Trim());
                if (!string.IsNullOrEmpty(path) && System.IO.File.Exists(path))
                {
                    if (cached == null || !string.Equals(cachedPath, path, StringComparison.OrdinalIgnoreCase))
                    {
                        IntPtr h = Native.LoadCursorFromFile(path);
                        Cursor old = cached;
                        cached = null;
                        cachedPath = null;
                        try { if (old != null) old.Dispose(); } catch { }
                        if (h != IntPtr.Zero)
                        {
                            cached = new Cursor(h);
                            cachedPath = path;
                        }
                    }
                    if (cached != null) return cached;
                }
            }
            catch { }
            return Cursors.Hand;
        }
    }
}

namespace CursorRotatorWin
{
    public class DarkMenuEntry
    {
        public string Label;
        public Action Click;
        public bool Danger;
        public bool Separator;
        public static DarkMenuEntry Sep() { DarkMenuEntry e = new DarkMenuEntry(); e.Separator = true; return e; }
    }

    public class DarkMenuForm : Form, IMessageFilter
    {
        private List<DarkMenuEntry> entries;
        private int hover = -1;
        private int widthPx = 190;
        private int rowH = 36;
        private int sepH = 9;
        private int pad = 7;
        private MainForm ownerMain;
        private bool filterAdded;
        private bool activatedOnce;
        private static DarkMenuForm current;

        public DarkMenuForm(List<DarkMenuEntry> entries, MainForm ownerMain)
        {
            this.entries = entries;
            this.ownerMain = ownerMain;
            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.StartPosition = FormStartPosition.Manual;
            this.BackColor = ColorTranslator.FromHtml("#0B162A");
            this.DoubleBuffered = true;
            this.KeyPreview = true;
            try { this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true); } catch { }

            Font f = Theme.PF(9.2f, false);
            float maxW = 100f;
            using (Graphics g = CreateGraphics())
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    if (entries[i].Separator) continue;
                    float w = g.MeasureString(entries[i].Label ?? "", f).Width;
                    if (w > maxW) maxW = w;
                }
            }
            widthPx = Math.Max(168, Math.Min(320, (int)Math.Ceiling(maxW) + 50));
            int rows = 0, seps = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].Separator) seps++; else rows++;
            }
            int h = pad * 2 + rows * rowH + seps * sepH;
            this.Size = new Size(widthPx, h);
            using (GraphicsPath rp = Theme.RoundRect(new RectangleF(0, 0, widthPx, h), 10))
            {
                this.Region = new Region(rp);
            }
            this.MouseMove += OnMove;
            this.MouseLeave += delegate { hover = -1; Invalidate(); };
            this.MouseClick += OnClick;
            this.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };
            this.Activated += delegate { activatedOnce = true; };
            this.Deactivate += delegate
            {
                if (!activatedOnce) return;
                try { if (IsHandleCreated && !IsDisposed) BeginInvoke((Action)delegate { if (!IsDisposed) Close(); }); } catch { }
            };
            this.FormClosed += delegate
            {
                if (filterAdded) { try { Application.RemoveMessageFilter(this); } catch { } filterAdded = false; }
                if (current == this) current = null;
            };
        }

        public static void ShowMenu(MainForm ownerMain, int sx, int sy, List<DarkMenuEntry> entries)
        {
            if (current != null && !current.IsDisposed)
            {
                try { current.Close(); } catch { }
            }
            DarkMenuForm f = new DarkMenuForm(entries, ownerMain);
            current = f;
            Rectangle wa = Screen.FromPoint(new Point(sx, sy)).WorkingArea;
            int x = sx, y = sy;
            if (x + f.Width > wa.Right - 6) x = sx - f.Width;
            if (y + f.Height > wa.Bottom - 6) y = sy - f.Height;
            x = Math.Max(wa.Left + 6, Math.Min(x, wa.Right - f.Width - 6));
            y = Math.Max(wa.Top + 6, Math.Min(y, wa.Bottom - f.Height - 6));
            f.Location = new Point(x, y);
            if (ownerMain != null && ownerMain.Visible) f.Show(ownerMain);
            else f.Show();
            try { Application.AddMessageFilter(f); f.filterAdded = true; } catch { }
            f.Activate();
        }

        private int HitIndex(Point p)
        {
            if (p.X < 0 || p.X >= widthPx) return -2;
            int y = pad;
            for (int i = 0; i < entries.Count; i++)
            {
                int h = entries[i].Separator ? sepH : rowH;
                if (p.Y >= y && p.Y < y + h)
                    return entries[i].Separator ? -2 : i;
                y += h;
            }
            return -2;
        }

        private void OnMove(object sender, MouseEventArgs e)
        {
            int idx = HitIndex(e.Location);
            if (idx == -2) idx = -1;
            if (idx != hover) { hover = idx; Invalidate(); }
        }

        private void OnClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            int idx = HitIndex(e.Location);
            if (idx < 0) return;
            DarkMenuEntry entry = entries[idx];
            Close();
            if (entry.Click != null)
            {
                try
                {
                    if (ownerMain != null && ownerMain.IsHandleCreated) ownerMain.BeginInvoke(entry.Click);
                    else entry.Click();
                }
                catch { try { entry.Click(); } catch { } }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Setup(g);
            g.Clear(ColorTranslator.FromHtml("#0B162A"));
            using (GraphicsPath p = Theme.RoundRect(new RectangleF(1, 1, widthPx - 2, Height - 2), 10))
            using (Pen pen = new Pen(ColorTranslator.FromHtml("#2E5E94"), 1f))
            {
                g.DrawPath(pen, p);
            }
            Font f = Theme.PF(9.2f, false);
            int y = pad;
            for (int i = 0; i < entries.Count; i++)
            {
                DarkMenuEntry en = entries[i];
                if (en.Separator)
                {
                    int yy = y + sepH / 2;
                    using (Pen sp = new Pen(ColorTranslator.FromHtml("#223B63"), 1f)) g.DrawLine(sp, 14, yy, widthPx - 14, yy);
                    y += sepH;
                    continue;
                }
                bool hov = (i == hover);
                RectangleF rr = new RectangleF(6, y + 2, widthPx - 12, rowH - 4);
                if (hov)
                {
                    Theme.DrawRound(g, rr, 7, en.Danger ? ColorTranslator.FromHtml("#3A1626") : ColorTranslator.FromHtml("#12324F"),
                        en.Danger ? Theme.Danger : Theme.Cyan, 1f);
                }
                Color tc = en.Danger ? Theme.Danger : Theme.TextSub;
                if (hov) tc = en.Danger ? ColorTranslator.FromHtml("#FFD1DC") : Color.White;
                Theme.TextLeftMiddle(g, en.Label, f, tc, 20, y + rowH / 2f);
                y += rowH;
            }
        }

        public bool PreFilterMessage(ref Message m)
        {
            int msg = m.Msg;
            if (msg != 0x0201 && msg != 0x0204 && msg != 0x00A1 && msg != 0x00A4) return false;
            if (IsDisposed || !Visible) return false;
            Point sp = Cursor.Position;
            if (this.Bounds.Contains(sp)) return false;
            bool right = (msg == 0x0204 || msg == 0x00A4);
            Close();
            if (right && ownerMain != null && !ownerMain.IsDisposed)
            {
                Point cp = ownerMain.PointToClient(sp);
                return ownerMain.HandleGlobalRightClick(cp, sp);
            }
            return false;
        }
    }

    public class ModalMaskForm : Form
    {
        public event EventHandler MaskClicked;
        private const int WS_EX_LAYERED = 0x00080000;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const byte AC_SRC_OVER = 0x00;
        private const byte AC_SRC_ALPHA = 0x01;
        private const int ULW_ALPHA = 0x02;

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_NOACTIVATE | WS_EX_LAYERED | WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        public ModalMaskForm(Rectangle bounds)
        {
            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.Manual;
            this.Bounds = bounds;
            this.BackColor = Color.Black;
            this.ShowInTaskbar = false;
            this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);
            this.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left && MaskClicked != null) MaskClicked(this, EventArgs.Empty);
            };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyLayeredSurface();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (IsHandleCreated) ApplyLayeredSurface();
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e) { }

        // Paint the 50% black veil directly into a layered surface before the
        // window becomes visible. Using WinForms Opacity made the first presented
        // frame white on some machines, which caused a visible white flash when
        // opening dialogs / the reward preview.
        private void ApplyLayeredSurface()
        {
            int w = this.Width, h = this.Height;
            if (!this.IsHandleCreated || w <= 0 || h <= 0) return;
            IntPtr screenDc = IntPtr.Zero, memDc = IntPtr.Zero, dib = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                screenDc = Native.GetDC(IntPtr.Zero);
                memDc = Native.CreateCompatibleDC(screenDc);
                Native.BITMAPINFOHEADER bi = new Native.BITMAPINFOHEADER();
                bi.biSize = 40;
                bi.biWidth = w;
                bi.biHeight = -h;
                bi.biPlanes = 1;
                bi.biBitCount = 32;
                bi.biCompression = 0;
                IntPtr bits;
                dib = Native.CreateDIBSection(screenDc, ref bi, 0, out bits, IntPtr.Zero, 0);
                if (dib == IntPtr.Zero || bits == IntPtr.Zero) return;
                int bytes = w * h * 4;
                byte[] buf = new byte[bytes];
                for (int i = 3; i < bytes; i += 4) buf[i] = 128;
                Marshal.Copy(buf, 0, bits, bytes);
                old = Native.SelectObject(memDc, dib);
                Native.POINT dst = new Native.POINT();
                dst.X = this.Left;
                dst.Y = this.Top;
                Native.SIZE size = new Native.SIZE();
                size.cx = w;
                size.cy = h;
                Native.POINT src = new Native.POINT();
                Native.BLENDFUNCTION blend = new Native.BLENDFUNCTION();
                blend.BlendOp = AC_SRC_OVER;
                blend.BlendFlags = 0;
                blend.SourceConstantAlpha = 255;
                blend.AlphaFormat = AC_SRC_ALPHA;
                Native.UpdateLayeredWindow(this.Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, ULW_ALPHA);
            }
            catch { }
            finally
            {
                try { if (old != IntPtr.Zero) Native.SelectObject(memDc, old); } catch { }
                try { if (dib != IntPtr.Zero) Native.DeleteObject(dib); } catch { }
                try { if (memDc != IntPtr.Zero) Native.DeleteDC(memDc); } catch { }
                try { if (screenDc != IntPtr.Zero) Native.ReleaseDC(IntPtr.Zero, screenDc); } catch { }
            }
        }
    }

    public class DarkDialogForm : Form
    {
        public enum Mode { Input, Confirm, Info }
        private Mode mode;
        private string title;
        private string message;
        private string labelText;
        private string okText;
        private string cancelText;
        private TextBox input;
        private int hover = 0; // 1=ok, 2=cancel
        private RectangleF okRect, cancelRect;
        private bool en;
        private ModalMaskForm mask;
        private const int PanelW = 420;
        private const int PanelH = 210;

        private DarkDialogForm(Mode mode, bool en)
        {
            this.mode = mode;
            this.en = en;
            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = false;
            this.StartPosition = FormStartPosition.Manual;
            this.ClientSize = new Size(PanelW, PanelH);
            this.BackColor = ColorTranslator.FromHtml("#0E1A34");
            this.DoubleBuffered = true;
            this.KeyPreview = true;
            this.Font = Theme.PF(9f, false);
            using (GraphicsPath rp = Theme.RoundRect(new RectangleF(0, 0, PanelW, PanelH), 16))
            {
                this.Region = new Region(rp);
            }
            this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            this.MouseMove += delegate(object s, MouseEventArgs e)
            {
                int h = 0;
                if (okRect.Contains(e.Location)) h = 1;
                else if (cancelRect.Contains(e.Location)) h = 2;
                if (h != hover)
                {
                    hover = h;
                    try { this.Cursor = h != 0 ? ThemeHandCursors.Get() : Cursors.Default; } catch { }
                    Invalidate();
                }
            };
            this.MouseLeave += delegate
            {
                hover = 0;
                try { this.Cursor = Cursors.Default; } catch { }
                Invalidate();
            };
            this.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                Point dp = e.Location;
                if (okRect.Contains(dp)) { Accept(); return; }
                if (!cancelRect.IsEmpty && cancelRect.Contains(dp)) { CancelDialog(); return; }
            };
            this.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { CancelDialog(); e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Enter) { Accept(); e.SuppressKeyPress = true; }
            };
            this.Paint += OnPaint;
        }

        private Rectangle OwnerClientScreenRect(IWin32Window owner)
        {
            Form of = owner as Form;
            if (of != null && !of.IsDisposed)
            {
                try { return new Rectangle(of.PointToScreen(Point.Empty), of.ClientSize); } catch { }
            }
            return Screen.PrimaryScreen.WorkingArea;
        }

        private DialogResult Run(IWin32Window owner)
        {
            this.Shown += delegate
            {
                try { this.BringToFront(); this.Activate(); if (input != null) { input.Focus(); input.SelectAll(); } } catch { }
            };
            Rectangle ownerRect = OwnerClientScreenRect(owner);
            this.Location = new Point(ownerRect.Left + (ownerRect.Width - PanelW) / 2, ownerRect.Top + (ownerRect.Height - PanelH) / 2);
            mask = new ModalMaskForm(ownerRect);
            mask.MaskClicked += delegate { CancelDialog(); };
            try { mask.Show(owner as Form); } catch { }
            try
            {
                return this.ShowDialog(owner);
            }
            finally
            {
                try { if (mask != null) { mask.Close(); mask.Dispose(); } } catch { }
                mask = null;
            }
        }

        private void CancelDialog()
        {
            try
            {
                this.DialogResult = DialogResult.Cancel;
                if (!this.IsDisposed) this.Close();
            }
            catch { }
        }

        public static bool Confirm(IWin32Window owner, bool en, string title, string msg, string okText, string cancelText, bool danger)
        {
            using (DarkDialogForm f = new DarkDialogForm(Mode.Confirm, en))
            {
                f.title = title;
                f.message = msg;
                f.okText = okText;
                f.cancelText = cancelText;
                f.okRect = new RectangleF(300, 158, 96, 34);
                f.cancelRect = new RectangleF(194, 158, 96, 34);
                return f.Run(owner) == DialogResult.OK;
            }
        }

        public static void ShowInfo(IWin32Window owner, bool en, string title, string msg, bool warn, bool error)
        {
            using (DarkDialogForm f = new DarkDialogForm(Mode.Info, en))
            {
                f.title = title;
                f.message = msg;
                f.okText = en ? "OK" : "确定";
                f.okRect = new RectangleF(300, 158, 96, 34);
                f.cancelRect = RectangleF.Empty;
                f.Run(owner);
            }
        }

        public static string Prompt(IWin32Window owner, bool en, string title, string defaultValue, out bool ok)
        {
            return Prompt(owner, en, title, defaultValue, en ? "Enter scheme name:" : "请输入方案名称：", out ok);
        }

        public static string Prompt(IWin32Window owner, bool en, string title, string defaultValue, string label, out bool ok)
        {
            ok = false;
            using (DarkDialogForm f = new DarkDialogForm(Mode.Input, en))
            {
                f.title = title;
                f.labelText = label;
                f.okText = en ? "OK" : "确定";
                f.cancelText = en ? "Cancel" : "取消";
                f.okRect = new RectangleF(300, 158, 96, 34);
                f.cancelRect = new RectangleF(194, 158, 96, 34);
                f.input = new TextBox();
                f.input.BorderStyle = BorderStyle.None;
                f.input.BackColor = ColorTranslator.FromHtml("#08142B");
                f.input.ForeColor = Theme.TextMain;
                f.input.Font = Theme.PF(11f, false);
                f.input.Text = defaultValue ?? "";
                f.input.Bounds = new Rectangle(35, 92, 350, 22);
                f.input.KeyDown += delegate(object s, KeyEventArgs e)
                {
                    if (e.KeyCode == Keys.Enter) { f.Accept(); e.SuppressKeyPress = true; }
                    else if (e.KeyCode == Keys.Escape) { f.CancelDialog(); e.SuppressKeyPress = true; }
                };
                f.Controls.Add(f.input);
                DialogResult dr = f.Run(owner);
                if (dr == DialogResult.OK)
                {
                    ok = true;
                    return f.input.Text;
                }
                return "";
            }
        }

        private void Accept()
        {
            if (mode == Mode.Input && input != null && input.Text.Trim().Length == 0) return;
            this.DialogResult = DialogResult.OK;
            if (!this.IsDisposed) this.Close();
        }

        private void OnPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Setup(g);
            using (SolidBrush bg = new SolidBrush(ColorTranslator.FromHtml("#0E1A34")))
                g.FillRectangle(bg, this.ClientRectangle);
            using (GraphicsPath p = Theme.RoundRect(new RectangleF(1, 1, PanelW - 2, PanelH - 2), 15))
            using (Pen pen = new Pen(Theme.Cyan, 2f))
                g.DrawPath(pen, p);

            Theme.TextLeftMiddle(g, title ?? "", Theme.PF(12f, true), Theme.TextMain, 24, 28);

            if (mode == Mode.Input)
            {
                Theme.TextLeftMiddle(g, labelText ?? (en ? "Enter scheme name:" : "请输入方案名称："),
                    Theme.PF(9f, false), Theme.TextMuted, 24, 66);
                Theme.DrawRound(g, new RectangleF(24, 84, 372, 38), 10,
                    ColorTranslator.FromHtml("#08142B"), Theme.Cyan, 1f);
            }
            else
            {
                if (!string.IsNullOrEmpty(message))
                {
                    Font mf = Theme.PF(10f, false);
                    using (SolidBrush sb = new SolidBrush(Theme.TextSub))
                    {
                        SizeF sz = g.MeasureString(message, mf, 372);
                        float top = 84f - sz.Height / 2f;
                        if (top < 44f) top = 44f;
                        StringFormat sf = new StringFormat();
                        sf.Alignment = StringAlignment.Near;
                        sf.LineAlignment = StringAlignment.Near;
                        g.DrawString(message, mf, sb, new RectangleF(24, top, 372, Math.Min(sz.Height + 6, 108)), sf);
                    }
                }
            }

            Font bf = Theme.PF(9f, false);
            if (!cancelRect.IsEmpty)
            {
                Theme.DrawRound(g, cancelRect, 10,
                    ColorTranslator.FromHtml("#161B2E"), ColorTranslator.FromHtml("#3A527E"), 1f);
                Theme.TextCenter(g, cancelText, bf, Theme.TextSub, cancelRect.X + cancelRect.Width / 2, cancelRect.Y + cancelRect.Height / 2);
            }
            if (!okRect.IsEmpty)
            {
                Theme.DrawRound(g, okRect, 10,
                    ColorTranslator.FromHtml("#0D3648"), Theme.Cyan, 1f);
                Theme.TextCenter(g, okText, Theme.PF(9f, true), Theme.Cyan, okRect.X + okRect.Width / 2, okRect.Y + okRect.Height / 2);
            }
        }
    }

    public static class DarkDialog
    {
        public static bool Confirm(IWin32Window owner, bool en, string title, string msg, string okText, string cancelText, bool danger)
        {
            return DarkDialogForm.Confirm(owner, en, title, msg, okText, cancelText, danger);
        }
        public static void ShowInfo(IWin32Window owner, bool en, string title, string msg, bool warn, bool error)
        {
            DarkDialogForm.ShowInfo(owner, en, title, msg, warn, error);
        }
        public static string Prompt(IWin32Window owner, bool en, string title, string defaultValue, out bool ok)
        {
            return DarkDialogForm.Prompt(owner, en, title, defaultValue, out ok);
        }
        public static string Prompt(IWin32Window owner, bool en, string title, string defaultValue, string label, out bool ok)
        {
            return DarkDialogForm.Prompt(owner, en, title, defaultValue, label, out ok);
        }
    }
}
