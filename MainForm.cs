using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CursorRotatorWin
{
    public partial class MainForm : Form
    {
        private class Hit
        {
            public RectangleF Rect;
            public string Action;
            public string Arg;
            public Hit(RectangleF r, string a, string arg) { Rect = r; Action = a; Arg = arg; }
        }

        private SettingsStore Settings;
        private string DataDir = "";
        private List<SchemeItem> Items = new List<SchemeItem>();
        private HashSet<string> Checked = new HashSet<string>();
        private string PreviewKey = null;
        private string ActiveKey = null;
        private string LastKey = null;
        private string Filter = "all";
        private string Page = "main";
        private int IntervalVal = 30;
        private int IntervalUnit = 0; // 0 sec, 1 min, 2 hour
        private bool Running = false;
        private bool AutoStartMode = false;
        private DateTime NextSwitchAt = DateTime.Now;
        private int LastRemaining = 30;
        private string StatusMsg = "";
        private int ListScroll = 0;
        private const int ListVisibleRows = 4;
        private string SettingsWarning = "";
        private string DataDirInput = "";
        private TextBox DataDirBox;
        private List<Hit> Hits = new List<Hit>();
        private string HoverAction = "";
        private System.Windows.Forms.Timer RotTimer;
        private System.Windows.Forms.Timer AnimTimer;
        private System.Diagnostics.Stopwatch AnimWatch = System.Diagnostics.Stopwatch.StartNew();
        private float MarqueeOffset = 0f;
        private int MarqueePause = 45;
        private string MarqueeKey = null;
        private NotifyIcon Tray;
        private ContextMenuStrip TrayMenu;
        private bool RealExit = false;
        private Random Rand = new Random();
        private Bitmap QrWechat;
        private Bitmap QrAlipay;
        private Icon AppIcon;
        private Bitmap HeaderLogo;
        private RewardPreviewForm ActivePreview = null;
        private string DataDirBoxShownFor = "";
        private bool DataDirEditing = false;

        public MainForm(string[] args)
        {
            Settings = SettingsStore.Load();
            DataDir = AppPaths.ResolveDataDir(Settings);
            AppPaths.DataDir = DataDir;
            DataDirInput = DataDir;
            AutoStartMode = Array.IndexOf(args, "--autostart") >= 0;
            StatusMsg = L("就绪 · 点击卡片预览，点圆圈控制轮换", "Ready · Click card to preview, circle to select");

            this.AutoScaleMode = AutoScaleMode.None;
            this.Text = L(AppPaths.AppTitle, "Cursor Scheme Rotator");
            this.ClientSize = new Size(1020, 720);
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Theme.BgDeep;
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            try { AppIcon = Icon.ExtractAssociatedIcon(AppPaths.ExePath); } catch { }
            if (AppIcon == null)
            {
                try { string ip = Path.Combine(AppPaths.BaseDir, "app.ico"); if (File.Exists(ip)) AppIcon = new Icon(ip); } catch { }
            }
            if (AppIcon != null) this.Icon = AppIcon;
            try { HeaderLogo = EmbeddedAssets.LoadHeaderLogoBitmap(); } catch { }

            LoadItems(true);
            InitControls();
            InitTray();
            InitTimer();
            InitAnimTimer();

            this.Shown += delegate
            {
                ApplyDarkTitleBar();
                if (AutoStartMode)
                {
                    this.Hide();
                    StartRotation(true);
                }
                UpdateAnimTimer();
            };
            this.VisibleChanged += delegate { UpdateAnimTimer(); };
        }

        private bool En { get { return Settings.Language == "en"; } }

        private string L(string zh, string en)
        {
            return En ? en : zh;
        }

        private void InitControls()
        {
            DataDirBox = new TextBox();
            DataDirBox.BorderStyle = BorderStyle.None;
            DataDirBox.BackColor = ColorTranslator.FromHtml("#08142B");
            DataDirBox.ForeColor = Theme.TextMain;
            DataDirBox.Font = Theme.PF(8.6f, false);
            DataDirBox.Visible = false;
            DataDirBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    DataDirInput = DataDirBox.Text.Trim();
                    DataDirEditing = false;
                    DataDirBox.Visible = false;
                    ApplyTypedDataDir();
                    e.SuppressKeyPress = true;
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    DataDirEditing = false;
                    DataDirBox.Visible = false;
                    DataDirBox.Text = DataDirInput;
                    this.Invalidate();
                    e.SuppressKeyPress = true;
                }
            };
            DataDirBox.Leave += delegate
            {
                if (DataDirEditing)
                {
                    DataDirEditing = false;
                    DataDirBox.Visible = false;
                    DataDirBox.Text = DataDirInput;
                    this.Invalidate();
                }
            };
            this.Controls.Add(DataDirBox);
        }

        private void InitTimer()
        {
            RotTimer = new System.Windows.Forms.Timer();
            RotTimer.Interval = 250;
            RotTimer.Tick += delegate
            {
                if (!Running) return;
                double left = (NextSwitchAt - DateTime.Now).TotalSeconds;
                if (left <= 0.0)
                {
                    SwitchRandom();
                    NextSwitchAt = DateTime.Now.AddSeconds(TotalSeconds());
                }
                int rem = Math.Max(0, (int)Math.Ceiling((NextSwitchAt - DateTime.Now).TotalSeconds));
                if (rem != LastRemaining)
                {
                    LastRemaining = rem;
                }
                InvalidateRadar();
            };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyDarkTitleBar();
        }

        private void ApplyDarkTitleBar()
        {
            try
            {
                int val = 1;
                Native.DwmSetWindowAttribute(this.Handle, 20, ref val, 4);
                int caption = 0x00160C06;
                Native.DwmSetWindowAttribute(this.Handle, 35, ref caption, 4);
            }
            catch { }
        }

        private void InitAnimTimer()
        {
            AnimTimer = new System.Windows.Forms.Timer();
            AnimTimer.Interval = 90;
            AnimTimer.Tick += delegate
            {
                if (!this.Visible || Page != "main") return;
                bool need = false;
                if (PreviewHasAnimation()) need = true;
                if (PreviewTitleOverflow() > 0.5f)
                {
                    StepMarquee();
                    need = true;
                }
                if (need) this.Invalidate(new Rectangle(38, 472, 584, 164));
            };
        }

        private float PreviewTitleOverflow()
        {
            SchemeItem pv = FindItem(PreviewKey);
            if (pv == null) return 0f;
            try
            {
                using (Graphics g = this.CreateGraphics())
                {
                    Font f = Theme.PF(8.8f, true);
                    string prefix = L("预览方案：", "Preview: ");
                    float px = 38 + 18;
                    float lx = 622 - 202;
                    float bodyStart = px + g.MeasureString(prefix, f).Width;
                    float avail = Math.Max(20f, (lx - 12) - bodyStart);
                    return g.MeasureString(pv.Name ?? "", f).Width - avail;
                }
            }
            catch { return 0f; }
        }

        private void StepMarquee()
        {
            if (MarqueeKey != PreviewKey)
            {
                MarqueeKey = PreviewKey;
                MarqueeOffset = 0f;
                MarqueePause = 45;
            }
            if (MarqueePause > 0) { MarqueePause--; return; }
            MarqueeOffset += 2f;
            float ov = PreviewTitleOverflow();
            if (MarqueeOffset > ov + 40f)
            {
                MarqueeOffset = 0f;
                MarqueePause = 45;
            }
        }

        private bool PreviewHasAnimation()
        {
            SchemeItem pv = FindItem(PreviewKey);
            if (pv == null) return false;
            for (int i = 0; i < Roles.All.Length; i++)
            {
                string rn = Roles.All[i].Name;
                string p = pv.Cursors.ContainsKey(rn) ? pv.Cursors[rn] : "";
                if (string.IsNullOrEmpty(p) || !File.Exists(p)) continue;
                ThumbEntry te = CursorThumbs.Get(p, 26);
                if (te != null && te.IsAnimated) return true;
            }
            return false;
        }

        private void UpdateAnimTimer()
        {
            if (AnimTimer == null) return;
            bool need = this.Visible && Page == "main" && (PreviewHasAnimation() || PreviewTitleOverflow() > 0.5f);
            if (AnimTimer.Enabled != need) AnimTimer.Enabled = need;
        }

        private void InitTray()
        {
            Tray = new NotifyIcon();
            Tray.Icon = AppIcon ?? SystemIcons.Application;
            Tray.Text = L(AppPaths.AppTitle, "Cursor Scheme Rotator");
            Tray.Visible = true;
            Tray.DoubleClick += delegate { ShowFromTray(); };
            Tray.MouseUp += delegate(object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Right) return;
                List<DarkMenuEntry> entries = new List<DarkMenuEntry>();
                DarkMenuEntry show = new DarkMenuEntry(); show.Label = L("显示主窗口", "Show Window"); show.Click = delegate { ShowFromTray(); };
                entries.Add(show);
                DarkMenuEntry sw = new DarkMenuEntry(); sw.Label = L("立即切换一次", "Switch Once"); sw.Click = delegate { SwitchRandom(); };
                entries.Add(sw);
                DarkMenuEntry rot = new DarkMenuEntry(); rot.Label = Running ? L("暂停自动轮换", "Pause Rotation") : L("开始自动轮换", "Start Rotation"); rot.Click = delegate { ToggleRotation(); };
                entries.Add(rot);
                entries.Add(DarkMenuEntry.Sep());
                DarkMenuEntry ex = new DarkMenuEntry(); ex.Label = L("彻底退出", "Exit"); ex.Danger = true; ex.Click = delegate { ForceExit(); };
                entries.Add(ex);
                Point pt = Cursor.Position;
                DarkMenuForm.ShowMenu(this, pt.X, pt.Y, entries);
            };
        }

        private void ForceExit()
        {
            RealExit = true;
            try { if (RotTimer != null) RotTimer.Stop(); if (AnimTimer != null) AnimTimer.Enabled = false; } catch { }
            try { if (Tray != null) { Tray.Visible = false; Tray.Dispose(); Tray = null; } } catch { }
            try { Close(); } catch { }
            try { Application.Exit(); } catch { }
        }

        private void ShowFromTray()
        {
            this.Show();
            if (this.WindowState == FormWindowState.Minimized) this.WindowState = FormWindowState.Normal;
            this.Activate();
        }

        private void InvalidateRadar()
        {
            Rectangle r = new Rectangle(652, 78, 344, 300);
            this.Invalidate(r);
        }

        private int TotalSeconds()
        {
            int v = Math.Max(1, IntervalVal);
            if (IntervalUnit == 1) return v * 60;
            if (IntervalUnit == 2) return v * 3600;
            return v;
        }

        private static string FormatCountdown(int sec)
        {
            if (sec < 0) sec = 0;
            if (sec >= 3600)
            {
                int h = sec / 3600; int m = (sec % 3600) / 60; int s = sec % 60;
                return string.Format("{0:00}:{1:00}:{2:00}", h, m, s);
            }
            return string.Format("{0:00}:{1:00}", sec / 60, sec % 60);
        }

        private void LoadItems(bool first)
        {
            Items = CursorService.LoadAllSchemes(DataDir);
            Dictionary<string, string> cur = RegistryUtil.ReadCurrent();
            ActiveKey = CursorService.FindCurrentKey(Items, cur);
            if (first)
            {
                Checked.Clear();
                for (int i = 0; i < Items.Count; i++) Checked.Add(Items[i].Key);
            }
            else
            {
                HashSet<string> valid = new HashSet<string>();
                for (int i = 0; i < Items.Count; i++) valid.Add(Items[i].Key);
                List<string> rm = new List<string>();
                foreach (string k in Checked) if (!valid.Contains(k)) rm.Add(k);
                for (int i = 0; i < rm.Count; i++) Checked.Remove(rm[i]);
                if (Checked.Count == 0 && Items.Count > 0)
                    for (int i = 0; i < Items.Count; i++) Checked.Add(Items[i].Key);
            }
            if (PreviewKey == null || FindItem(PreviewKey) == null)
                PreviewKey = ActiveKey != null ? ActiveKey : (Items.Count > 0 ? Items[0].Key : null);
            if (ListScroll < 0) ListScroll = 0;
            int fc = GetFiltered().Count;
            int maxScroll = Math.Max(0, fc - ListVisibleRows);
            if (ListScroll > maxScroll) ListScroll = maxScroll;
            if (ActiveKey != null && FindItem(ActiveKey) != null) LastKey = ActiveKey;
        }

        private SchemeItem FindItem(string key)
        {
            if (key == null) return null;
            for (int i = 0; i < Items.Count; i++) if (Items[i].Key == key) return Items[i];
            return null;
        }

        private List<SchemeItem> GetFiltered()
        {
            List<SchemeItem> list = new List<SchemeItem>();
            for (int i = 0; i < Items.Count; i++)
            {
                if (Filter == "all" || Items[i].Type == Filter) list.Add(Items[i]);
            }
            return list;
        }

        private List<SchemeItem> GetCheckedItems()
        {
            List<SchemeItem> list = new List<SchemeItem>();
            for (int i = 0; i < Items.Count; i++) if (Checked.Contains(Items[i].Key)) list.Add(Items[i]);
            return list;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            Theme.Setup(g);
            Hits.Clear();
            using (LinearGradientBrush bg = new LinearGradientBrush(this.ClientRectangle,
                Color.FromArgb(5, 9, 18), Color.FromArgb(8, 17, 38), 90f))
            {
                g.FillRectangle(bg, this.ClientRectangle);
            }
            PaintHeader(g);
            if (Page == "settings") PaintSettings(g);
            else PaintMain(g);
            PaintBottom(g);

            if (Page == "settings" && DataDirEditing)
            {
                if (!DataDirBox.Visible) DataDirBox.Visible = true;
                Rectangle r = new Rectangle(72, 563, 368, 22);
                if (DataDirBox.Bounds != r) DataDirBox.Bounds = r;
                if (DataDirBoxShownFor != "edit")
                {
                    DataDirBox.Text = DataDirInput;
                    DataDirBoxShownFor = "edit";
                }
            }
            else
            {
                if (DataDirBox.Visible) DataDirBox.Visible = false;
                if (Page != "settings") DataDirEditing = false;
                DataDirBoxShownFor = "";
            }
            if (AnimTimer != null) UpdateAnimTimer();
        }

        private void AddHit(float x, float y, float w, float h, string action, string arg)
        {
            Hits.Add(new Hit(new RectangleF(x, y, w, h), action, arg));
        }

        private void PaintHeader(Graphics g)
        {
            if (HeaderLogo != null)
            {
                try
                {
                    InterpolationMode oldInterp = g.InterpolationMode;
                    PixelOffsetMode oldOffset = g.PixelOffsetMode;
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(HeaderLogo, new Rectangle(24, 17, 34, 34));
                    g.InterpolationMode = oldInterp;
                    g.PixelOffsetMode = oldOffset;
                }
                catch { }
            }
            else if (AppIcon != null)
            {
                try { g.DrawIcon(AppIcon, new Rectangle(24, 17, 34, 34)); } catch { }
            }
            Theme.TextLeftMiddle(g, L(AppPaths.AppTitle, "Cursor Scheme Rotator"), Theme.PF(15f, true), Theme.TextMain, 68, 25);
            Theme.TextLeftMiddle(g, L("支持系统方案 / 本地方案 / 导入指针包 · 17 项指针完整同步",
                "System / Local / Imported packs · Full sync of 17 cursors"), Theme.PF(9f, false), Theme.TextMuted, 68, 46);

            DrawNavButton(g, 788, 20, 100, 28, L("主页面", "Home"), Page == "main", "nav_main");
            DrawNavButton(g, 894, 20, 100, 28, L("设置", "Settings"), Page == "settings", "nav_settings");
        }

        private void DrawNavButton(Graphics g, float x, float y, float w, float h, string text, bool active, string action)
        {
            Color fill = active ? ColorTranslator.FromHtml("#16345C") : ColorTranslator.FromHtml("#0D172C");
            Color border = active ? Theme.Cyan : ColorTranslator.FromHtml("#2A3F66");
            Theme.DrawRound(g, new RectangleF(x, y, w, h), 12, fill, border, 1f);
            Theme.TextCenter(g, text, Theme.PF(9f, active), active ? Theme.Cyan : Theme.TextSub, x + w / 2, y + h / 2);
            AddHit(x, y, w, h, action, "");
        }

        private void PaintBottom(Graphics g)
        {
            g.FillRectangle(new SolidBrush(ColorTranslator.FromHtml("#070C18")), 0, 662, 1020, 58);
            using (Pen p = new Pen(ColorTranslator.FromHtml("#1E3256"), 1f)) g.DrawLine(p, 24, 662, 996, 662);
            Color dot = Running ? Theme.Emerald : Theme.Cyan;
            FillCircle(g, 34, 685, 4.5f, dot);
            Theme.TextLeftMiddle(g, StatusMsg, Theme.PF(9f, false), Theme.TextMain, 48, 685);

            string curName = L("未匹配", "Unmatched");
            SchemeItem act = FindItem(ActiveKey);
            if (act != null) curName = "[" + act.TypeLabel(En) + "] " + act.Name;
            string prev = "";
            SchemeItem pv = FindItem(PreviewKey);
            if (pv != null && pv.Key != ActiveKey) prev = L(" | 预览：", " | Preview: ") + "[" + pv.TypeLabel(En) + "] " + pv.Name;
            Theme.TextRight(g, L("当前方案：", "Current: ") + curName + prev, Theme.PF(9f, true),
                Theme.TextSub, 996, 685);
            Theme.TextLeftMiddle(g, L("系统时间 ", "Time ") + DateTime.Now.ToString("HH:mm:ss"), Theme.PF(8.5f, false), Theme.TextMuted, 24, 706);
        }

        private void FillCircle(Graphics g, float cx, float cy, float r, Color c)
        {
            using (SolidBrush b = new SolidBrush(c)) g.FillEllipse(b, cx - r, cy - r, r * 2, r * 2);
        }

        private void DrawCircle(Graphics g, float cx, float cy, float r, Color c, float width)
        {
            using (Pen p = new Pen(c, width)) g.DrawEllipse(p, cx - r, cy - r, r * 2, r * 2);
        }

        private void PaintMain(Graphics g)
        {
            PaintLeftListPanel(g);
            PaintPreviewPanel(g);
            PaintRightControlPanel(g);
        }

private void PaintLeftListPanel(Graphics g)
        {
            Theme.DrawRound(g, new RectangleF(24, 78, 612, 572), 18, Theme.PanelBg, ColorTranslator.FromHtml("#2A4270"), 1f);

            // 列表背景区域
            g.FillRectangle(new SolidBrush(ColorTranslator.FromHtml("#070D1C")), 38, 126, 584, 334);
            using (Pen lp = new Pen(ColorTranslator.FromHtml("#192B4B"), 1f)) g.DrawRectangle(lp, 38, 126, 583, 333);

            Theme.TextLeftMiddle(g, L("方案列表", "Schemes"), Theme.PF(12f, true), Theme.TextMain, 44, 102);
            int checkedN = 0;
            for (int i = 0; i < Items.Count; i++) if (Checked.Contains(Items[i].Key)) checkedN++;
            Theme.TextLeftMiddle(g, string.Format(L("已选 {0} / {1}", "Selected {0} / {1}"), checkedN, Items.Count),
                Theme.PF(9f, true), Theme.Cyan, 118, 102);

            DrawFilterTab(g, 220, 89, 52, 26, L("全部", "All"), Filter == "all", Theme.Cyan, "all");
            DrawFilterTab(g, 278, 89, 52, 26, L("系统", "System"), Filter == "system", Theme.Cyan, "system");
            DrawFilterTab(g, 336, 89, 52, 26, L("导入", "Import"), Filter == "import", Theme.Gold, "import");
            DrawFilterTab(g, 394, 89, 52, 26, L("本地", "Local"), Filter == "local", Theme.Purple, "local");

            Theme.DrawRound(g, new RectangleF(476, 89, 70, 26), 10, ColorTranslator.FromHtml("#132342"), ColorTranslator.FromHtml("#35558A"), 1f);
            Theme.TextCenter(g, L("全选", "Select All"), Theme.PF(9f, false), Theme.TextMain, 511, 102);
            AddHit(476, 89, 70, 26, "select_all", "");
            Theme.DrawRound(g, new RectangleF(554, 89, 70, 26), 10, ColorTranslator.FromHtml("#132342"), ColorTranslator.FromHtml("#35558A"), 1f);
            Theme.TextCenter(g, L("反选", "Invert"), Theme.PF(9f, false), Theme.TextMain, 589, 102);
            AddHit(554, 89, 70, 26, "invert", "");

            List<SchemeItem> filtered = GetFiltered();
            int totalRows = filtered.Count;
            int maxScroll = Math.Max(0, totalRows - ListVisibleRows);
            if (ListScroll > maxScroll) ListScroll = maxScroll;
            if (ListScroll < 0) ListScroll = 0;
            float viewBottom = 414f;
            float cardRight = maxScroll > 0 ? 610f : 620f;
            float cardH = 62f;
            float gap = 10f;
            float padTop = 6f;
            for (int vis = 0; vis < ListVisibleRows; vis++)
            {
                int idx = ListScroll + vis;
                if (idx >= totalRows) break;
                SchemeItem it = filtered[idx];
                float cy1 = 126 + padTop + vis * (cardH + gap);
                DrawSchemeRow(g, it, 40, cy1, cardRight, cy1 + cardH);
            }
            if (totalRows == 0)
            {
                StringFormat sf = new StringFormat();
                sf.Alignment = StringAlignment.Center; sf.LineAlignment = StringAlignment.Center;
                using (SolidBrush sb = new SolidBrush(Theme.TextMuted))
                {
                    string m = L("当前分类下没有方案\n可保存当前指针或导入指针包", "No schemes here\nSave current cursors or import a pack");
                    g.DrawString(m, Theme.PF(10f, false), sb, new RectangleF(38, 126, 584, 288), sf);
                }
            }

            // 滚动条
            if (maxScroll > 0)
            {
                float viewportH = 414 - 126;
                float contentH = padTop * 2 + totalRows * (cardH + gap);
                float ty1 = 134, ty2 = 406;
                float bx = 622 - 6;
                FillRoundRectPlain(g, bx - 3, ty1, 6, ty2 - ty1, ColorTranslator.FromHtml("#0E203B"));
                float thumbH = Math.Max(34f, (viewportH / contentH) * (ty2 - ty1));
                float thumbY = ty1 + ((float)ListScroll / maxScroll) * Math.Max(1f, (ty2 - ty1) - thumbH);
                FillRoundRectPlain(g, bx - 4.5f, thumbY, 9, thumbH, ColorTranslator.FromHtml("#0E4C60"));
                FillRoundRectPlain(g, bx - 2f, thumbY, 4, thumbH, ColorTranslator.FromHtml("#2ED3F2"));
            }

            // 底部操作栏
            using (Pen sep = new Pen(ColorTranslator.FromHtml("#1D3156"), 1f)) g.DrawLine(sep, 50, 414, 610, 414);
            if (Filter == "all")
            {
                float innerX1 = 50, innerX2 = 610, bGap = 8;
                float bw = (innerX2 - innerX1 - bGap * 2) / 3f;
                DrawStripButton(g, innerX1, 423, bw, 22, L("刷新", "Refresh"), "#0F2D3D", Theme.Cyan, "#C7FAFF", "refresh");
                DrawStripButton(g, innerX1 + bw + bGap, 423, bw, 22, L("导入方案", "Import"), "#2B2210", Theme.Gold, "#FFE6A6", "import_pack");
                DrawStripButton(g, innerX1 + (bw + bGap) * 2, 423, bw, 22, L("新建方案", "New"), "#231B3D", Theme.Purple, "#E3D8FF", "new_local");
            }
            else if (Filter == "system")
            {
                DrawStripButton(g, 50, 422, 560, 24, L("刷新", "Refresh"), "#0F2D3D", Theme.Cyan, "#C7FAFF", "refresh");
            }
            else if (Filter == "local")
            {
                DrawStripButton(g, 50, 422, 560, 24, L("新增方案", "New Scheme"), "#231B3D", Theme.Purple, "#E3D8FF", "new_local");
            }
            else
            {
                DrawStripButton(g, 50, 422, 560, 24, L("导入方案/指针包", "Import Pack"), "#2B2210", Theme.Gold, "#FFE6A6", "import_pack");
            }
        }

        private void FillRoundRectPlain(Graphics g, float x, float y, float w, float h, Color c)
        {
            Theme.FillRound(g, new RectangleF(x, y, w, h), Math.Min(w, h) / 2f, c);
        }

        private void DrawFilterTab(Graphics g, float x, float y, float w, float h, string text, bool active, Color accent, string filter)
        {
            Color fill = active ? ColorTranslator.FromHtml("#16345C") : ColorTranslator.FromHtml("#0D172C");
            Color border = active ? accent : ColorTranslator.FromHtml("#2A3F66");
            Theme.DrawRound(g, new RectangleF(x, y, w, h), 10, fill, border, 1f);
            Theme.TextCenter(g, text, Theme.PF(9f, active), active ? accent : Theme.TextMuted, x + w / 2, y + h / 2);
            AddHit(x, y, w, h, "filter", filter);
        }

        private void DrawStripButton(Graphics g, float x, float y, float w, float h, string text, string fillHex, Color border, string textHex, string action)
        {
            Theme.DrawRound(g, new RectangleF(x, y, w, h), Math.Min(10f, h / 2f),
                ColorTranslator.FromHtml(fillHex), border, 1f);
            Theme.TextCenter(g, text, Theme.PF(8.5f, true), ColorTranslator.FromHtml(textHex), x + w / 2, y + h / 2);
            AddHit(x, y, w, h, action, "");
        }

        private string FitText(Graphics g, string s, Font f, float maxW)
        {
            if (string.IsNullOrEmpty(s)) return "";
            if (g.MeasureString(s, f).Width <= maxW) return s;
            string t = s;
            while (t.Length > 1 && g.MeasureString(t + "…", f).Width > maxW) t = t.Substring(0, t.Length - 1);
            return t + "…";
        }

        private void DrawSchemeRow(Graphics g, SchemeItem it, float x1, float y1, float x2, float y2)
        {
            bool isPreview = it.Key == PreviewKey;
            bool isActive = it.Key == ActiveKey;
            bool isChecked = Checked.Contains(it.Key);
            Color accent = it.Type == "system" ? Theme.Cyan : (it.Type == "local" ? Theme.Purple : Theme.Gold);
            Color fill = isActive ? ColorTranslator.FromHtml("#102340") :
                ((isPreview || isChecked) ? ColorTranslator.FromHtml("#10203B") : ColorTranslator.FromHtml("#0A1222"));
            Color border = isActive ? Theme.Cyan : (isPreview ? Theme.Purple : (isChecked ? ColorTranslator.FromHtml("#2C487A") : ColorTranslator.FromHtml("#1B2D4E")));
            Theme.DrawRound(g, new RectangleF(x1, y1, x2 - x1, y2 - y1), 12, fill, border, (isActive || isPreview) ? 1.5f : 1f);
            AddHit(x1, y1, x2 - x1, y2 - y1, "preview", it.Key);

            // 勾选圆圈
            float cx = x1 + 22, cy = (y1 + y2) / 2f;
            DrawCircle(g, cx, cy, 10f, isChecked ? accent : ColorTranslator.FromHtml("#4A7AA8"), 1.6f);
            if (isChecked) FillCircle(g, cx, cy, 4.5f, accent);
            AddHit(cx - 14, cy - 14, 28, 28, "check", it.Key);

            // 方案名
            Font nameFont = Theme.PF(10f, isActive || isPreview);
            float maxNameW = Math.Max(40f, (x2 - 164) - (x1 + 46));
            string name = FitText(g, it.Name, nameFont, maxNameW);
            Theme.TextLeftMiddle(g, name, nameFont, (isChecked || isActive || isPreview) ? Theme.TextMain : Theme.TextSub, x1 + 46, y1 + 21);

            // 类型徽章 + 配置项数量
            float bx = x1 + 46;
            Theme.DrawRound(g, new RectangleF(bx, y1 + 35, 54, 18), 6, ColorTranslator.FromHtml("#0D1C35"), accent, 1f);
            Theme.TextCenter(g, it.TypeLabel(En), Theme.PF(8f, true), accent, bx + 27, y1 + 44);
            int filled = 0;
            for (int r = 0; r < Roles.All.Length; r++)
            {
                string v;
                if (it.RawCursors.TryGetValue(Roles.All[r].Name, out v) && !string.IsNullOrEmpty((v ?? "").Trim())) filled++;
            }
            Theme.TextLeftMiddle(g, string.Format(L("已配置 {0}/17 项", "Configured {0}/17"), filled), Theme.PF(8f, false),
                Theme.TextMuted, bx + 62, y1 + 44);

            // 右侧当前 / 切换按钮
            if (isActive)
            {
                Theme.DrawRound(g, new RectangleF(x2 - 112, y1 + 17, 66, 26), 10,
                    ColorTranslator.FromHtml("#0A3545"), Theme.Cyan, 1f);
                Theme.TextCenter(g, L("当前", "Current"), Theme.PF(8f, true), Theme.Cyan, x2 - 79, y1 + 30);
            }
            else
            {
                Theme.DrawRound(g, new RectangleF(x2 - 156, y1 + 17, 110, 26), 10,
                    ColorTranslator.FromHtml("#0C263B"), ColorTranslator.FromHtml("#2E5E94"), 1f);
                Theme.TextCenter(g, L("切换此方案", "Switch to This"), Theme.PF(8.2f, true), ColorTranslator.FromHtml("#B8F6FF"), x2 - 101, y1 + 30);
                AddHit(x2 - 156, y1 + 17, 110, 26, "apply", it.Key);
                if (isPreview)
                    Theme.TextCenter(g, L("预览中", "Previewing"), Theme.PF(7.5f, true), Theme.Purple, x2 - 101, y1 + 51);
            }

            // 删除按钮
            Theme.DrawRound(g, new RectangleF(x2 - 40, y1 + 18, 30, 24), 8,
                ColorTranslator.FromHtml("#2B1220"), ColorTranslator.FromHtml("#8C3058"), 1f);
            Theme.TextCenter(g, "×", Theme.PF(11f, true), Theme.Danger, x2 - 25, y1 + 30);
            AddHit(x2 - 40, y1 + 18, 30, 24, "delete", it.Key);
        }

        private bool IsStandardAeroPath(string rawOrPath)
    {
        if (string.IsNullOrEmpty(rawOrPath)) return false;
        string low = rawOrPath.Replace('/', '\\').ToLowerInvariant();
        string fn = Path.GetFileName(low);
        if (Array.IndexOf(CursorService.DefaultAeroFiles, fn) >= 0 && low.IndexOf("cursors") >= 0)
            return low.IndexOf("windows") >= 0 || low.IndexOf("%systemroot%") >= 0;
        return false;
    }

    private void PaintPreviewPanel(Graphics g)
    {
        float x1 = 38, y1 = 472, x2 = 622, y2 = 636;
        Theme.DrawRound(g, new RectangleF(x1, y1, x2 - x1, y2 - y1), 12,
            ColorTranslator.FromHtml("#070E1E"), ColorTranslator.FromHtml("#1D3156"), 1f);

        SchemeItem pv = FindItem(PreviewKey);
        string pvName = pv != null ? pv.Name : L("系统当前", "System Current");
        float lx = x2 - 202;
        float titleY = y1 + 16;
        Font titleFont = Theme.PF(8.8f, true);
        string prefix = L("预览方案：", "Preview: ");
        Theme.TextLeftMiddle(g, prefix, titleFont, Theme.TextSub, x1 + 18, titleY);
        float bodyStart = x1 + 18 + g.MeasureString(prefix, titleFont).Width;
        float avail = Math.Max(20f, (lx - 12) - bodyStart);
        float bodyW = g.MeasureString(pvName ?? "", titleFont).Width;
        if (bodyW > avail + 1f)
        {
            if (MarqueeKey != PreviewKey) { MarqueeKey = PreviewKey; MarqueeOffset = 0f; MarqueePause = 45; }
            GraphicsState mstate = g.Save();
            g.SetClip(new RectangleF(bodyStart, y1 + 4, avail, 24));
            Theme.TextLeftMiddle(g, pvName ?? "", titleFont, Theme.TextSub, bodyStart - MarqueeOffset, titleY);
            g.Restore(mstate);
        }
        else
        {
            Theme.TextLeftMiddle(g, pvName ?? "", titleFont, Theme.TextSub, bodyStart, titleY);
        }

        // 图例
        float ly = titleY;
        DrawLegend(g, lx + 4, ly, Theme.Emerald, L("自定义", "Custom"));
        DrawLegend(g, lx + 72, ly, Theme.Cyan, L("系统默认", "Default"));
        DrawLegend(g, lx + 148, ly, Theme.Danger, L("缺失", "Missing"));

        // 右下角提示
        Theme.TextRight(g, L("（左键点槽位修改，右键恢复默认）", "(Left-click slot to edit, right-click to reset)"),
            Theme.PF(7.8f, false), Theme.TextMuted, x2 - 20, y1 + 31 + 3 * 31 + 14);

        if (pv == null) return;
        long animMs = AnimWatch.ElapsedMilliseconds;
        int cols = 5;
        float cellW = (x2 - x1 - 28) / cols;
        float rowStep = 31f;
        for (int i = 0; i < Roles.All.Length; i++)
        {
            string rn = Roles.All[i].Name;
            int row = i / cols, col = i % cols;
            float sx = x1 + 14 + col * cellW;
            float sy = y1 + 31 + row * rowStep;
            string raw = pv.RawCursors.ContainsKey(rn) ? pv.RawCursors[rn] : "";
            string p = pv.Cursors.ContainsKey(rn) ? pv.Cursors[rn] : "";
            bool exists = !string.IsNullOrEmpty(raw) && !string.IsNullOrEmpty(p) && File.Exists(p);
            bool custom = exists && !IsStandardAeroPath(p) && !IsStandardAeroPath(raw);
            Color dot = exists ? (custom ? Theme.Emerald : Theme.Cyan) : Theme.Danger;

            float bx1 = sx - 2, by1 = sy, bx2 = sx + cellW - 8, by2 = sy + 29;
            Theme.DrawRound(g, new RectangleF(bx1, by1, bx2 - bx1, by2 - by1), 7,
                exists ? ColorTranslator.FromHtml("#0B1528") : ColorTranslator.FromHtml("#1A0E18"),
                exists ? ColorTranslator.FromHtml("#1D345C") : Theme.Danger, 1f);

            float thumbCx = bx1 + 15, thumbCy = (by1 + by2) / 2f;
            if (exists)
            {
                ThumbEntry te = CursorThumbs.Get(p, 26);
                Bitmap bmp = te != null ? te.FrameAt(animMs) : null;
                if (bmp != null)
                {
                    int tx = (int)Math.Round(thumbCx - 13.0, MidpointRounding.AwayFromZero);
                    int ty = (int)Math.Round(thumbCy - 13.0, MidpointRounding.AwayFromZero);
                    InterpolationMode oldIm = g.InterpolationMode;
                    PixelOffsetMode oldPm = g.PixelOffsetMode;
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(bmp, new Rectangle(tx, ty, 26, 26), 0, 0, 26, 26, GraphicsUnit.Pixel);
                    g.InterpolationMode = oldIm;
                    g.PixelOffsetMode = oldPm;
                }
                else
                    Theme.TextCenter(g, "·", Theme.PF(11f, true), ColorTranslator.FromHtml("#3E5E92"), thumbCx, thumbCy);
            }
            else
            {
                Theme.TextCenter(g, L("缺", "N/A"), Theme.PF(9f, true), Theme.Danger, thumbCx, thumbCy);
            }
            // 状态小圆点
            FillCircle(g, thumbCx + 10, thumbCy - 10, 2.4f, dot);

            AddHit(bx1, by1, bx2 - bx1, by2 - by1, "slot", rn);
            string label = Roles.Label(rn, En);
            Theme.TextLeftMiddle(g, label, Theme.PF(8.2f, false), exists ? Theme.TextMain : Theme.Danger, bx1 + 30, thumbCy);
        }
    }

                private void DrawLegend(Graphics g, float x, float cy, Color c, string text)
        {
            FillCircle(g, x, cy, 3.5f, c);
            Theme.TextLeftMiddle(g, text, Theme.PF(8f, false), Theme.TextMuted, x + 8, cy);
        }

private void PaintRightControlPanel(Graphics g)
    {
        Theme.DrawRound(g, new RectangleF(652, 78, 344, 572), 18, Theme.PanelBg, ColorTranslator.FromHtml("#2A4270"), 1f);
        PaintRadar(g);

        float x1 = 652, x2 = 996;
        float sy = 78 + 206;
        Theme.TextLeftMiddle(g, L("轮换间隔", "Interval"), Theme.PF(9f, true), Theme.TextSub, 670, sy);

        Theme.DrawRound(g, new RectangleF(670, sy + 12, 28, 32), 9, ColorTranslator.FromHtml("#152748"), ColorTranslator.FromHtml("#3A5A90"), 1f);
        Theme.TextCenter(g, "−", Theme.PF(13f, true), Theme.TextMain, 684, sy + 28);
        AddHit(670, sy + 12, 28, 32, "interval_minus", "");

        Theme.DrawRound(g, new RectangleF(702, sy + 11, 72, 34), 9, ColorTranslator.FromHtml("#0A1830"), Theme.Cyan, 2f);
        Theme.TextCenter(g, IntervalVal.ToString(), Theme.PMono(13f, true), Color.White, 738, sy + 28);
        AddHit(702, sy + 11, 72, 34, "interval_value", "");

        Theme.DrawRound(g, new RectangleF(778, sy + 12, 28, 32), 9, ColorTranslator.FromHtml("#152748"), ColorTranslator.FromHtml("#3A5A90"), 1f);
        Theme.TextCenter(g, "+", Theme.PF(13f, true), Theme.TextMain, 792, sy + 28);
        AddHit(778, sy + 12, 28, 32, "interval_plus", "");

        DrawUnitButton(g, 812, sy + 12, 44, 32, L("秒", "s"), IntervalUnit == 0, 0);
        DrawUnitButton(g, 860, sy + 12, 58, 32, L("分钟", "min"), IntervalUnit == 1, 1);
        DrawUnitButton(g, 922, sy + 12, 56, 32, L("小时", "h"), IntervalUnit == 2, 2);

        float py = sy + 57;
        float rowX1 = 670, rowX2 = 978, gap = 6f;
        float bw = (rowX2 - rowX1 - gap * 4) / 5f;
        int[] presetVals = new int[] { 1, 5, 30, 5, 1 };
        int[] presetUnits = new int[] { 0, 0, 0, 1, 2 };
        string[] presetZh = new string[] { "1秒", "5秒", "30秒", "5分", "1时" };
        string[] presetEn = new string[] { "1s", "5s", "30s", "5m", "1h" };
        for (int i = 0; i < 5; i++)
        {
            float px1 = rowX1 + i * (bw + gap);
            DrawPresetButton(g, px1, py, bw, 26, En ? presetEn[i] : presetZh[i], presetVals[i], presetUnits[i]);
        }

        float by = 78 + 306;
        Color mainCol = Running ? Theme.Danger : Theme.Cyan;
        Color mainFill = Running ? ColorTranslator.FromHtml("#2D1222") : ColorTranslator.FromHtml("#0D2E40");
        Theme.DrawRound(g, new RectangleF(670, by, 308, 48), 14, mainFill, mainCol, 2f);
        Theme.TextCenter(g, Running ? L("暂停自动轮换", "Pause Rotation") : L("开始自动轮换", "Start Rotation"),
            Theme.PF(11f, true), mainCol, 824, by + 24);
        AddHit(670, by, 308, 48, "toggle_rotation", "");

        float by2 = by + 60;
        Theme.DrawRound(g, new RectangleF(670, by2, 120, 38), 12,
            ColorTranslator.FromHtml("#162545"), Theme.Purple, 1f);
        Theme.TextCenter(g, L("立即切换一次", "Switch Once"), Theme.PF(8.5f, true), ColorTranslator.FromHtml("#E5D4FF"), 730, by2 + 19);
        AddHit(670, by2, 120, 38, "switch_once", "");

        Theme.DrawRound(g, new RectangleF(794, by2, 92, 38), 12,
            ColorTranslator.FromHtml("#12304A"), ColorTranslator.FromHtml("#3A7CA8"), 1f);
        Theme.TextCenter(g, L("恢复原指针", "Restore"), Theme.PF(8.2f, true), ColorTranslator.FromHtml("#BFE7FF"), 840, by2 + 19);
        AddHit(794, by2, 92, 38, "restore_orig", "");

        Theme.DrawRound(g, new RectangleF(890, by2, 88, 38), 12,
            ColorTranslator.FromHtml("#13213F"), ColorTranslator.FromHtml("#35558A"), 1f);
        Theme.TextCenter(g, L("系统默认", "Defaults"), Theme.PF(8.2f, false), Theme.TextSub, 934, by2 + 19);
        AddHit(890, by2, 88, 38, "sys_default", "");

        float dy = by2 + 54;
        Theme.TextLeftMiddle(g, L("方案管理", "Scheme Manager"), Theme.PF(9f, true), Theme.TextSub, 670, dy);

        float dy1 = dy + 12;
        Theme.DrawRound(g, new RectangleF(670, dy1, 308, 34), 10,
            ColorTranslator.FromHtml("#132342"), ColorTranslator.FromHtml("#35558A"), 1f);
        Theme.TextCenter(g, L("保存当前指针为本地方案", "Save Current as Local"), Theme.PF(9f, false), Theme.TextMain, 824, dy1 + 17);
        AddHit(670, dy1, 308, 34, "save_local", "");

        float dy2 = dy1 + 42;
        Theme.DrawRound(g, new RectangleF(670, dy2, 308, 34), 10,
            ColorTranslator.FromHtml("#231B42"), Theme.Purple, 1f);
        Theme.TextCenter(g, L("导出方案包 (ZIP)", "Export Pack (ZIP)"), Theme.PF(9f, true), ColorTranslator.FromHtml("#EBDCFF"), 824, dy2 + 17);
        AddHit(670, dy2, 308, 34, "export_zip", "");
    }

    private void DrawUnitButton(Graphics g, float x, float y, float w, float h, string text, bool active, int unit)
    {
        if (active) Theme.DrawRound(g, new RectangleF(x, y, w, h), 9, ColorTranslator.FromHtml("#0E3A4F"), Theme.Cyan, 1f);
        else Theme.DrawRound(g, new RectangleF(x, y, w, h), 9, ColorTranslator.FromHtml("#12203C"), ColorTranslator.FromHtml("#334F82"), 1f);
        Theme.TextCenter(g, text, Theme.PF(9f, active), active ? Theme.Cyan : Theme.TextSub, x + w / 2, y + h / 2);
        AddHit(x, y, w, h, "unit", unit.ToString());
    }

    private void DrawPresetButton(Graphics g, float x, float y, float w, float h, string text, int val, int unit)
    {
        Theme.DrawRound(g, new RectangleF(x, y, w, h), 8, ColorTranslator.FromHtml("#12203C"), ColorTranslator.FromHtml("#2D4675"), 1f);
        Theme.TextCenter(g, text, Theme.PF(8f, false), Theme.TextSub, x + w / 2, y + h / 2);
        AddHit(x, y, w, h, "preset", val + "|" + unit);
    }

    private void PaintRadar(Graphics g)
    {
        float cx = 824, cy = 78 + 110;
        float rOuter = 78, rTrack = 64, rInner = 45;
        int total = Math.Max(1, TotalSeconds());
        double left = Running ? Math.Max(0.0, (NextSwitchAt - DateTime.Now).TotalSeconds) : 0.0;
        int rem = Running ? (int)Math.Ceiling(left) : 0;
        float frac = Running ? (float)Math.Max(0.0, Math.Min(1.0, left / total)) : 0.0f;

        using (Pen p = new Pen(ColorTranslator.FromHtml("#2C4B7C"), 1.8f)) g.DrawEllipse(p, cx - rOuter, cy - rOuter, rOuter * 2, rOuter * 2);
        using (Pen p = new Pen(ColorTranslator.FromHtml("#142644"), 7f)) g.DrawEllipse(p, cx - rTrack, cy - rTrack, rTrack * 2, rTrack * 2);
        using (Pen p = new Pen(ColorTranslator.FromHtml("#3A5E96"), 1.4f)) g.DrawEllipse(p, cx - rInner, cy - rInner, rInner * 2, rInner * 2);
        for (int i = 0; i < 36; i++)
        {
            double ang = (i * 10 - 90) * Math.PI / 180.0;
            float r1 = i % 3 == 0 ? 72.5f : 74.0f;
            float r2 = 77.2f;
            using (Pen p = new Pen(i % 3 == 0 ? ColorTranslator.FromHtml("#3C6299") : ColorTranslator.FromHtml("#1E355E"), 1.1f))
            {
                g.DrawLine(p, cx + (float)Math.Cos(ang) * r1, cy + (float)Math.Sin(ang) * r1,
                    cx + (float)Math.Cos(ang) * r2, cy + (float)Math.Sin(ang) * r2);
            }
        }
        if (Running && frac > 0.002f)
        {
            using (Pen arc = new Pen(Theme.Cyan, 7f))
            {
                arc.StartCap = LineCap.Round; arc.EndCap = LineCap.Round;
                g.DrawArc(arc, cx - rTrack, cy - rTrack, rTrack * 2, rTrack * 2, -90, 360f * frac);
            }
            double a = (-90 + 360 * frac) * Math.PI / 180.0;
            FillCircle(g, cx + (float)Math.Cos(a) * rTrack, cy + (float)Math.Sin(a) * rTrack, 4.5f, Color.White);
        }
        if (Running)
        {
            Theme.TextCenter(g, FormatCountdown(rem), Theme.PF(16f, true), Theme.Cyan, cx, cy - 6);
            Theme.TextCenter(g, L("距下次切换", "Next switch"), Theme.PF(8.5f, false), Theme.TextMuted, cx, cy + 18);
        }
        else
        {
            Theme.TextCenter(g, L("已暂停", "Paused"), Theme.PF(16f, true), Theme.TextMuted, cx, cy - 6);
            Theme.TextCenter(g, L("自动轮换已暂停", "Rotation paused"), Theme.PF(8.5f, false), Theme.TextMuted, cx, cy + 18);
        }
    }
}
}
