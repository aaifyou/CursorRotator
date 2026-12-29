using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CursorRotatorWin
{
    public partial class MainForm
    {
        private Bitmap LoadAssetBitmap(string filename)
        {
            // Embedded in CursorRotator.exe; external assets are intentionally not used.
            return EmbeddedAssets.LoadBitmap(filename);
        }

        private void PaintSettings(Graphics g)
        {
            // 左侧设置面板
            Theme.DrawRound(g, new RectangleF(24, 78, 612, 572), 18, Theme.PanelBg, ColorTranslator.FromHtml("#2A4270"), 1f);
            Theme.TextLeftMiddle(g, L("设置", "Settings"), Theme.PF(13f, true), Theme.TextMain, 44, 99);

            // 开机自动启动
            Theme.DrawRound(g, new RectangleF(44, 126, 572, 80), 12, ColorTranslator.FromHtml("#0A1630"), ColorTranslator.FromHtml("#1E3A66"), 1f);
            Theme.TextLeftMiddle(g, L("开机自动启动", "Start with Windows"), Theme.PF(10f, true), Theme.TextMain, 60, 147);
            Theme.TextLeftMiddle(g, L("在后台启动并自动开始轮换", "Start in background and rotate automatically"), Theme.PF(8.5f, false), Theme.TextMuted, 60, 173);
            bool autoOn = RegistryUtil.IsAutostartEnabled();
            Theme.DrawRound(g, new RectangleF(536, 151, 60, 28), 14,
                autoOn ? ColorTranslator.FromHtml("#0E3F50") : ColorTranslator.FromHtml("#14213D"),
                autoOn ? Theme.Cyan : ColorTranslator.FromHtml("#3A527E"), 1.2f);
            FillCircle(g, autoOn ? 580 : 552, 165, 9f, autoOn ? Theme.Cyan : ColorTranslator.FromHtml("#7C93B8"));
            AddHit(44, 126, 572, 80, "toggle_autostart", "");

            // 界面语言
            Theme.DrawRound(g, new RectangleF(44, 218, 572, 84), 12, ColorTranslator.FromHtml("#0A1630"), ColorTranslator.FromHtml("#1E3A66"), 1f);
            Theme.TextLeftMiddle(g, L("界面语言", "Language"), Theme.PF(10f, true), Theme.TextMain, 60, 260);
            DrawLangButton(g, 402, 243, 88, 38, "中文", !En, "zh");
            DrawLangButton(g, 496, 243, 96, 38, "English", En, "en");

            // 关闭主窗口时
            Theme.DrawRound(g, new RectangleF(44, 314, 572, 168), 12, ColorTranslator.FromHtml("#0A1630"), ColorTranslator.FromHtml("#1E3A66"), 1f);
            Theme.TextLeftMiddle(g, L("关闭主窗口时", "When closing the main window"), Theme.PF(10f, true), Theme.TextMain, 60, 340);
            Theme.TextLeftMiddle(g, L("点击窗口右上角关闭按钮时执行：", "Action when clicking the window close (X) button:"),
                Theme.PF(8.5f, false), Theme.TextMuted, 60, 364);
            bool trayMode = Settings.CloseAction != "exit";
            DrawRadioButton(g, 60, 388, 256, 38, L("隐藏到后台", "Hide to Tray"), trayMode, "close_tray");
            DrawRadioButton(g, 330, 388, 260, 38, L("彻底退出", "Exit"), !trayMode, "close_exit");
            Theme.TextLeftMiddle(g, trayMode ? L("关闭窗口将隐藏到托盘，后台继续轮换", "Close button hides to tray; rotation continues")
                : L("关闭窗口将直接退出程序", "Close button exits the program"), Theme.PF(8.5f, false), Theme.TextMuted, 60, 458);

            // 数据保存位置
            Theme.DrawRound(g, new RectangleF(44, 500, 572, 136), 12, ColorTranslator.FromHtml("#0A1630"), ColorTranslator.FromHtml("#1E3A66"), 1f);
            Theme.TextLeftMiddle(g, L("数据保存位置", "Data Storage Location"), Theme.PF(10f, true), Theme.TextMain, 60, 525);
            Theme.TextLeftMiddle(g, L("导入的指针包与本地副本将保存在此目录", "Imported packs and local copies are stored in this folder"),
                Theme.PF(8.5f, false), Theme.TextMuted, 60, 548);
            Theme.DrawRound(g, new RectangleF(64, 557, 384, 32), 8, ColorTranslator.FromHtml("#08142B"),
                DataDirEditing ? Theme.Cyan : ColorTranslator.FromHtml("#2E5E94"), DataDirEditing ? 1.6f : 1f);
            if (!DataDirEditing)
            {
                Font pathFont = Theme.PF(8.6f, false);
                string shownPath = FitText(g, DataDirInput ?? "", pathFont, 362f);
                Theme.TextLeftMiddle(g, shownPath, pathFont, Theme.TextMain, 74, 573);
            }
            AddHit(64, 557, 384, 32, "data_edit", "");
            Theme.DrawRound(g, new RectangleF(456, 559, 64, 28), 8, ColorTranslator.FromHtml("#0D3648"), Theme.Cyan, 1f);
            Theme.TextCenter(g, L("选择", "Select"), Theme.PF(9f, true), ColorTranslator.FromHtml("#C7FAFF"), 488, 573);
            AddHit(456, 559, 64, 28, "data_select", "");
            Theme.DrawRound(g, new RectangleF(530, 559, 64, 28), 8, ColorTranslator.FromHtml("#152748"), ColorTranslator.FromHtml("#3A5A90"), 1f);
            Theme.TextCenter(g, L("浏览", "Browse"), Theme.PF(9f, false), Theme.TextSub, 562, 573);
            AddHit(530, 559, 64, 28, "data_browse", "");
            if (!string.IsNullOrEmpty(SettingsWarning))
                Theme.TextLeftMiddle(g, SettingsWarning, Theme.PF(8.3f, true), Theme.Danger, 66, 610);
            else
            {
                string hint = !string.IsNullOrEmpty(Settings.DataDir)
                    ? L("当前使用自定义位置，更改后会自动迁移数据", "Using a custom location; changing it migrates data")
                    : L("默认使用程序同目录的 CursorRotatorData 文件夹，不可写时回退 AppData", "Defaults to CursorRotatorData beside the program; falls back to AppData");
                Theme.TextLeftMiddle(g, hint, Theme.PF(8.2f, false), Theme.TextMuted, 66, 610);
            }

            PaintAboutPanel(g);
        }

        private void DrawLangButton(Graphics g, float x, float y, float w, float h, string text, bool active, string lang)
        {
            if (active) Theme.DrawRound(g, new RectangleF(x, y, w, h), 9, ColorTranslator.FromHtml("#0E3A4F"), Theme.Cyan, 1.5f);
            else Theme.DrawRound(g, new RectangleF(x, y, w, h), 9, ColorTranslator.FromHtml("#10213D"), ColorTranslator.FromHtml("#3A5A90"), 1f);
            Theme.TextCenter(g, text, Theme.PF(9f, active), active ? Color.White : Theme.TextSub, x + w / 2, y + h / 2);
            AddHit(x, y, w, h, "lang", lang);
        }

        private void DrawRadioButton(Graphics g, float x, float y, float w, float h, string text, bool active, string action)
        {
            if (active) Theme.DrawRound(g, new RectangleF(x, y, w, h), 11, ColorTranslator.FromHtml("#0E3A4F"), Theme.Cyan, 1.5f);
            else Theme.DrawRound(g, new RectangleF(x, y, w, h), 11, ColorTranslator.FromHtml("#0F1E36"), ColorTranslator.FromHtml("#2A4A76"), 1f);
            float cx = x + 22, cy = y + h / 2f;
            DrawCircle(g, cx, cy, 8, active ? Theme.Cyan : ColorTranslator.FromHtml("#4A628A"), 1.5f);
            if (active) FillCircle(g, cx, cy, 3.8f, Theme.Cyan);
            Theme.TextLeftMiddle(g, text, Theme.PF(9.5f, active), active ? ColorTranslator.FromHtml("#C7FAFF") : Theme.TextSub, x + 40, cy);
            AddHit(x, y, w, h, action, "");
        }

        private void PaintAboutPanel(Graphics g)
        {
            float ax1 = 652, ay1 = 78, ax2 = 996, ay2 = 650;
            Theme.DrawRound(g, new RectangleF(ax1, ay1, ax2 - ax1, ay2 - ay1), 18, Theme.PanelBg, ColorTranslator.FromHtml("#2A4270"), 1f);
            Theme.TextLeftMiddle(g, L("关于", "About"), Theme.PF(13f, true), Theme.TextMain, ax1 + 20, ay1 + 30);
            string verSep = En ? ": " : "：";
            Theme.TextLeftMiddle(g, L("版本信息", "Version") + verSep + AppPaths.AppVersion, Theme.PF(9f, false), Theme.TextSub, ax1 + 20, ay1 + 62);
            Theme.TextRight(g, L("点击图片放大", "Click image to enlarge"), Theme.PF(8.4f, false), Theme.Cyan, ax2 - 20, ay1 + 62);

            string authorLabel = L("作者：", "Author: ") + AppPaths.AuthorMain;
            Theme.TextLeftMiddle(g, authorLabel, Theme.PF(9f, false), Theme.TextSub, ax1 + 20, ay1 + 84);
            Theme.TextLeftMiddle(g, AppPaths.AuthorTagline, Theme.PF(8.6f, false), Theme.TextSub, ax1 + 20, ay1 + 104);

            float cardTop = ay1 + 128;
            float cardSize = 196, cardGap = 8;
            float cardX1 = ax1 + (ax2 - ax1 - cardSize) / 2f;
            float cardX2 = cardX1 + cardSize;
            string[] files = new string[] { "wechat_reward.png", "alipay_reward.jpg" };
            string[] capsZh = new string[] { "微信赞赏码", "支付宝赞赏码" };
            string[] capsEn = new string[] { "WeChat Tip QR", "Alipay QR" };
            string[] actions = new string[] { "reward_wechat", "reward_alipay" };
            if (QrWechat == null) QrWechat = LoadAssetBitmap(files[0]);
            if (QrAlipay == null) QrAlipay = LoadAssetBitmap(files[1]);
            Bitmap[] bmps = new Bitmap[] { QrWechat, QrAlipay };
            for (int i = 0; i < 2; i++)
            {
                float y1 = cardTop + i * (cardSize + cardGap);
                float y2 = y1 + cardSize;
                string tag = L(capsZh[i], capsEn[i]);
                Theme.DrawRound(g, new RectangleF(cardX1, y1, cardSize, cardSize), 14,
                    ColorTranslator.FromHtml("#0A1428"), ColorTranslator.FromHtml("#2A4270"), 1f);
                AddHit(cardX1, y1, cardSize, cardSize, actions[i], "");
                Bitmap bmp = bmps[i];
                if (bmp != null)
                {
                    float maxSide = cardSize - 10;
                    float scale = Math.Min(maxSide / bmp.Width, maxSide / bmp.Height);
                    float dw = bmp.Width * scale, dh = bmp.Height * scale;
                    RectangleF dst = new RectangleF(cardX1 + (cardSize - dw) / 2f, y1 + (cardSize - dh) / 2f, dw, dh);
                    using (GraphicsPath clip = Theme.RoundRect(dst, 10))
                    {
                        GraphicsState state = g.Save();
                        g.SetClip(clip);
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(bmp, dst);
                        g.Restore(state);
                    }
                }
                else
                {
                    Theme.TextCenter(g, tag, Theme.PF(9f, false), ColorTranslator.FromHtml("#4E6A96"), cardX1 + cardSize / 2, y1 + cardSize / 2);
                }
                // label pill centered with the card/image horizontally
                float lblW = g.MeasureString(tag, Theme.PF(8.2f, true)).Width + 18;
                float lblX = cardX1 + (cardSize - lblW) / 2f;
                RectangleF lr = new RectangleF(lblX, y1 + 10, lblW, 22);
                Theme.DrawRound(g, lr, 10, ColorTranslator.FromHtml("#08142B"), ColorTranslator.FromHtml("#2A4270"), 1f);
                Theme.TextCenter(g, tag, Theme.PF(8.2f, true), Theme.TextMain, lr.X + lr.Width / 2, lr.Y + lr.Height / 2);
                AddHit(lblX, y1 + 10, lblW, 22, actions[i], "");
            }
            Theme.TextLeftMiddle(g, L("感谢支持 · 你的鼓励是持续更新的动力", "Thanks for your support!"), Theme.PF(8.5f, false), Theme.TextMuted, ax1 + 20, ay2 - 24);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            string act = "";
            for (int i = Hits.Count - 1; i >= 0; i--)
            {
                if (Hits[i].Rect.Contains(e.X, e.Y)) { act = Hits[i].Action; break; }
            }
            string want = act.Length > 0 ? "hand" : "";
            if (want != HoverAction)
            {
                HoverAction = want;
                try { this.Cursor = want == "hand" ? GetThemeHandCursor() : Cursors.Default; } catch { }
            }
        }

        private Cursor GetThemeHandCursor()
        {
            return ThemeHandCursors.Get();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            HoverAction = "";
            try { this.Cursor = Cursors.Default; } catch { }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Right)
            {
                if (Page == "main")
                {
                    Point screenPt = this.PointToScreen(e.Location);
                    ProcessRightClick(new PointF(e.X, e.Y), screenPt);
                }
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            Hit hit = FindHitAt(e.X, e.Y);
            if (hit == null) return;
            if (hit.Action == "slot") { EditSlot(hit.Arg); return; }
            HandleAction(hit.Action, hit.Arg);
        }

        private Hit FindHitAt(float x, float y)
        {
            for (int i = Hits.Count - 1; i >= 0; i--)
            {
                if (Hits[i].Rect.Contains(x, y)) return Hits[i];
            }
            return null;
        }

        public bool HandleGlobalRightClick(Point clientPoint, Point screenPoint)
        {
            if (Page != "main") return false;
            Point sp = this.PointToClient(screenPoint);
            return ProcessRightClick(new PointF(sp.X, sp.Y), screenPoint);
        }

        private bool ProcessRightClick(PointF clientPt, Point screenPoint)
        {
            if (Page != "main") return false;
            Hit hit = FindHitAt(clientPt.X, clientPt.Y);
            if (hit == null) return false;
            if (hit.Action == "slot") { ResetSlot(hit.Arg); return true; }
            if (hit.Action == "preview" || hit.Action == "apply" || hit.Action == "delete" || hit.Action == "check")
            {
                ShowCardMenu(hit.Arg, screenPoint.X, screenPoint.Y);
                return true;
            }
            return false;
        }

        private void ShowCardMenu(string key, int sx, int sy)
        {
            if (FindItem(key) == null) return;
            List<DarkMenuEntry> entries = new List<DarkMenuEntry>();
            DarkMenuEntry e1 = new DarkMenuEntry(); e1.Label = L("切换此方案", "Switch to This"); e1.Click = delegate { ApplyKey(key); }; entries.Add(e1);
            DarkMenuEntry e2 = new DarkMenuEntry(); e2.Label = L("重命名", "Rename"); e2.Click = delegate { RenameKey(key); }; entries.Add(e2);
            DarkMenuEntry e3 = new DarkMenuEntry(); e3.Label = L("导出此指针包", "Export This Pack"); e3.Click = delegate { ExportSingleSchemePack(key); }; entries.Add(e3);
            DarkMenuEntry e4 = new DarkMenuEntry(); e4.Label = L("打开本地位置", "Open File Location"); e4.Click = delegate { OpenLocationKey(key); }; entries.Add(e4);
            entries.Add(DarkMenuEntry.Sep());
            DarkMenuEntry e5 = new DarkMenuEntry(); e5.Label = L("删除", "Delete"); e5.Danger = true; e5.Click = delegate { DeleteKey(key); }; entries.Add(e5);
            DarkMenuForm.ShowMenu(this, sx, sy, entries);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (Page != "main") return;
            if (e.X < 24 || e.X > 636 || e.Y < 120 || e.Y > 418) return;
            ListScroll -= Math.Sign(e.Delta);
            int max = Math.Max(0, GetFiltered().Count - ListVisibleRows);
            if (ListScroll < 0) ListScroll = 0;
            if (ListScroll > max) ListScroll = max;
            this.Invalidate(new Rectangle(24, 78, 612, 572));
        }

        private void HandleAction(string action, string arg)
        {
            if (action == "nav_main") { Page = "main"; DataDirEditing = false; if (DataDirBox != null) DataDirBox.Visible = false; UpdateAnimTimer(); this.Invalidate(); return; }
            if (action == "nav_settings") { Page = "settings"; DataDirEditing = false; UpdateAnimTimer(); SettingsWarning = ""; DataDirInput = DataDir; if (DataDirBox != null) DataDirBox.Visible = false; this.Invalidate(); return; }
            if (Page == "settings")
            {
                HandleSettingsAction(action, arg);
                return;
            }
            if (action == "filter") { Filter = arg; ListScroll = 0; UpdateAnimTimer(); this.Invalidate(); return; }
            if (action == "select_all")
            {
                List<SchemeItem> f = GetFiltered();
                Checked.Clear();
                for (int i = 0; i < f.Count; i++) Checked.Add(f[i].Key);
                this.Invalidate(); return;
            }
            if (action == "invert")
            {
                List<SchemeItem> f = GetFiltered();
                for (int i = 0; i < f.Count; i++)
                {
                    if (Checked.Contains(f[i].Key)) Checked.Remove(f[i].Key); else Checked.Add(f[i].Key);
                }
                this.Invalidate(); return;
            }
            if (action == "preview")
            {
                SchemeItem it = FindItem(arg);
                if (it != null)
                {
                    PreviewKey = it.Key;
                    StatusMsg = string.Format(L("正在预览方案：{0}（点圆圈控制轮换，点右侧按钮应用）", "Previewing: {0} (use the circle to rotate, Apply to use it)"), it.Name);
                    UpdateAnimTimer();
                    this.Invalidate();
                }
                return;
            }
            if (action == "check")
            {
                if (Checked.Contains(arg)) Checked.Remove(arg); else Checked.Add(arg);
                this.Invalidate(); return;
            }
            if (action == "apply") { ApplyKey(arg); UpdateAnimTimer(); return; }
            if (action == "delete") { DeleteKey(arg); return; }
            if (action == "refresh")
            {
                LoadItems(false);
                StatusMsg = L("已刷新方案列表", "Scheme list refreshed");
                UpdateAnimTimer();
                this.Invalidate(); return;
            }
            if (action == "import_pack") { ImportPackageDialog(); return; }
            if (action == "new_local") { SaveCurrentAsLocal(); return; }
            if (action == "interval_value")
            {
                bool ok;
                string sval = DarkDialog.Prompt(this, En, L("设置轮换间隔", "Set Interval"), IntervalVal.ToString(), L("请输入轮换间隔（1-999）：", "Enter interval (1-999):"), out ok);
                if (ok)
                {
                    int v;
                    if (int.TryParse((sval ?? "").Trim(), out v))
                    {
                        IntervalVal = Math.Max(1, Math.Min(999, v));
                        OnIntervalChanged();
                    }
                }
                return;
            }
            if (action == "interval_minus") { IntervalVal = Math.Max(1, IntervalVal - 1); OnIntervalChanged(); return; }
            if (action == "interval_plus") { IntervalVal = Math.Min(999, IntervalVal + 1); OnIntervalChanged(); return; }
            if (action == "unit") { IntervalUnit = int.Parse(arg); OnIntervalChanged(); return; }
            if (action == "preset")
            {
                string[] parts = arg.Split('|');
                IntervalVal = int.Parse(parts[0]); IntervalUnit = int.Parse(parts[1]);
                OnIntervalChanged(); return;
            }
            if (action == "toggle_rotation") { ToggleRotation(); return; }
            if (action == "switch_once") { SwitchRandom(); return; }
            if (action == "restore_orig")
            {
                if (!DarkDialog.Confirm(this, En, L("确认恢复原指针", "Confirm Restore Original"),
                    L("确定恢复为首次运行本程序前的指针设置吗？", "Restore cursor settings from before first run?"),
                    L("确定", "OK"), L("取消", "Cancel"), false)) return;
                if (CursorService.RestoreOriginal(DataDir))
                {
                    StatusMsg = L("已恢复为首次运行前的原始指针设置", "Restored original cursor settings");
                    LoadItems(false);
                }
                else StatusMsg = L("未找到首次运行时的原始指针备份", "Original cursor backup not found");
                UpdateAnimTimer();
                this.Invalidate(); return;
            }
            if (action == "sys_default")
            {
                if (!DarkDialog.Confirm(this, En, L("确认恢复默认", "Confirm Reset"),
                    L("确定要将全部 17 项指针恢复为 Windows 默认样式吗？\n（首次运行前的原指针已自动备份，可用「恢复原指针」还原）",
                      "Reset all 17 cursors to Windows defaults?\n(Original cursors are backed up; use \"Restore Original\" to undo)"),
                    L("确定", "OK"), L("取消", "Cancel"), false)) return;
                if (CursorService.ApplySystemDefault())
                {
                    StatusMsg = L("已恢复为 Windows 默认指针", "Restored Windows default cursors");
                    LoadItems(false);
                }
                else StatusMsg = L("恢复失败", "Restore failed");
                UpdateAnimTimer();
                this.Invalidate(); return;
            }
            if (action == "save_local") { SaveCurrentAsLocal(); return; }
            if (action == "export_zip") { ExportCurrentPack(); return; }
        }

        private void HandleSettingsAction(string action, string arg)
        {
            if (action == "toggle_autostart")
            {
                try
                {
                    bool cur = RegistryUtil.IsAutostartEnabled();
                    RegistryUtil.SetAutostart(!cur);
                    StatusMsg = !cur ? L("已开启开机自动后台轮换", "Autostart enabled") : L("已关闭开机自启", "Autostart disabled");
                }
                catch (Exception ex) { StatusMsg = ex.Message; }
                this.Invalidate(); return;
            }
            if (action == "lang")
            {
                Settings.Language = arg == "en" ? "en" : "zh";
                Settings.Save();
                this.Text = L(AppPaths.AppTitle, "Cursor Scheme Rotator");
                if (Tray != null) Tray.Text = L(AppPaths.AppTitle, "Cursor Scheme Rotator");
                StatusMsg = L("界面语言已切换", "Language switched");
                this.Invalidate(); return;
            }
            if (action == "close_tray") { Settings.CloseAction = "tray"; Settings.Save(); this.Invalidate(); return; }
            if (action == "close_exit") { Settings.CloseAction = "exit"; Settings.Save(); this.Invalidate(); return; }
            if (action == "data_edit" && Page == "settings")
            {
                DataDirEditing = true;
                DataDirBoxShownFor = "edit";
                DataDirBox.Text = DataDirInput;
                this.Invalidate();
                try
                {
                    DataDirBox.Bounds = new Rectangle(72, 563, 368, 22);
                    DataDirBox.Visible = true;
                    DataDirBox.Focus();
                    DataDirBox.SelectAll();
                }
                catch { }
                return;
            }
            if (action == "data_select") { ChooseDataDir(); return; }
            if (action == "data_browse") { BrowseDataDir(); return; }
            if (action == "reward_wechat") { ShowRewardPreview("wechat_reward.png", L("微信赞赏码", "WeChat Tip QR")); return; }
            if (action == "reward_alipay") { ShowRewardPreview("alipay_reward.jpg", L("支付宝赞赏码", "Alipay QR")); return; }
        }

        private void OnIntervalChanged()
        {
            if (Running) NextSwitchAt = DateTime.Now.AddSeconds(TotalSeconds());
            LastRemaining = TotalSeconds();
            this.Invalidate();
        }

        private void ToggleRotation()
        {
            if (Running) StopRotation(false);
            else StartRotation(false);
        }

        private void StartRotation(bool silent)
        {
            if (GetCheckedItems().Count == 0)
            {
                StatusMsg = L("请先点圆圈勾选至少一套方案", "Select at least one scheme first");
                this.Invalidate();
                return;
            }
            Running = true;
            LastRemaining = TotalSeconds();
            NextSwitchAt = DateTime.Now.AddSeconds(TotalSeconds());
            RotTimer.Start();
            if (!silent) StatusMsg = string.Format(L("已开启自动轮换，每 {0} 秒随机切换一次", "Auto rotation started (about every {0} sec)"), TotalSeconds());
            else StatusMsg = L("已开机自动启动，正在后台轮换鼠标指针", "Started with Windows; rotating in background");
            this.Invalidate();
        }

        private void StopRotation(bool silent)
        {
            Running = false;
            RotTimer.Stop();
            if (!silent) StatusMsg = L("已暂停自动轮换", "Auto rotation paused");
            this.Invalidate();
        }

        private void SwitchRandom()
        {
            List<SchemeItem> chk = GetCheckedItems();
            if (chk.Count == 0)
            {
                StopRotation(true);
                StatusMsg = L("没有已勾选的方案，已停止自动轮换", "No schemes selected; rotation stopped");
                this.Invalidate();
                return;
            }
            List<SchemeItem> cand = new List<SchemeItem>();
            for (int i = 0; i < chk.Count; i++) if (chk[i].Key != LastKey) cand.Add(chk[i]);
            if (cand.Count == 0) cand = chk;
            SchemeItem pick = cand[Rand.Next(cand.Count)];
            if (CursorService.ApplyItem(pick, DataDir))
            {
                ActiveKey = pick.Key; PreviewKey = pick.Key; LastKey = pick.Key;
                StatusMsg = DateTime.Now.ToString("HH:mm:ss ") + string.Format(L("已切换到 [{0}] {1}", "Switched to [{0}] {1}"),
                    pick.TypeLabel(En), pick.Name);
            }
            else StatusMsg = L("切换失败", "Switch failed");
            UpdateAnimTimer();
            this.Invalidate();
        }

        private void ApplyKey(string key)
        {
            SchemeItem it = FindItem(key);
            if (it == null) return;
            if (CursorService.ApplyItem(it, DataDir))
            {
                ActiveKey = it.Key; PreviewKey = it.Key; LastKey = it.Key;
                StatusMsg = DateTime.Now.ToString("HH:mm:ss ") + string.Format(L("已切换到 [{0}] {1}", "Switched to [{0}] {1}"),
                    it.TypeLabel(En), it.Name);
            }
            else StatusMsg = L("切换失败", "Switch failed");
            this.Invalidate();
        }

private void DeleteKey(string key)
        {
            SchemeItem it = FindItem(key);
            if (it == null) return;
            bool isActive = key == ActiveKey;
            string prefix = it.TypeLabel(En);
            string msg = string.Format(L("确定删除方案 [{0}] {1} 吗？", "Delete scheme [{0}] {1}?"), prefix, it.Name);
            if (it.Type == "local") msg += "\r\n" + L("删除本地方案会同时移除程序库中保存的指针副本。", "Deleting a local scheme also removes its saved cursor copies from the app library.");
            else if (it.Type == "import") msg += "\r\n" + L("删除导入方案会移除程序库中对应的指针文件。", "Deleting an imported scheme also removes its cursor files from the app library.");
            else if (it.Type == "system") msg += "\r\n" + L("删除系统方案会同时从 Windows 的指针方案列表中移除该方案。", "Deleting a system scheme also removes it from the Windows cursor scheme list.");
            if (isActive) msg += "\r\n" + L("这是当前正在使用的方案，删除后将自动恢复为首次运行前的原始指针。", "This is the active scheme; deleting it will restore the original cursors from before first run.");
            if (!DarkDialog.Confirm(this, En, L("确认删除方案", "Confirm Delete"), msg, L("删除", "Delete"), L("取消", "Cancel"), true))
                return;
            if (isActive)
            {
                if (!CursorService.RestoreOriginal(DataDir)) CursorService.ApplySystemDefault();
            }
            if (CursorService.DeleteScheme(it, DataDir))
            {
                Checked.Remove(key);
                if (PreviewKey == key) PreviewKey = null;
                if (ActiveKey == key) ActiveKey = null;
                if (LastKey == key) LastKey = null;
                LoadItems(false);
                StatusMsg = string.Format(L("已删除方案：{0}", "Deleted: {0}"), it.Name);
            }
            else StatusMsg = L("删除失败", "Delete failed");
            UpdateAnimTimer();
            this.Invalidate();
        }

        private string SafeFileName(string s)
        {
            if (string.IsNullOrEmpty(s)) return "scheme";
            char[] bad = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++) sb.Append(Array.IndexOf(bad, s[i]) >= 0 ? '_' : s[i]);
            string r = sb.ToString().Trim();
            return r.Length == 0 ? "scheme" : r;
        }

        private void RenameKey(string key)
        {
            SchemeItem it = FindItem(key);
            if (it == null) return;
            string oldName = it.Name;
            string input = oldName;
            while (true)
            {
                bool ok;
                string newName = DarkDialog.Prompt(this, En, L("重命名方案", "Rename Scheme"), input, out ok);
                if (!ok) return;
                newName = (newName ?? "").Trim().Replace("::", "_");
                if (newName.Length == 0 || newName == oldName) return;
                bool dup = false;
                for (int i = 0; i < Items.Count; i++)
                {
                    if (Items[i].Key == key) continue;
                    if (string.Equals(Items[i].Name, newName, StringComparison.OrdinalIgnoreCase)) { dup = true; break; }
                }
                if (dup)
                {
                    DarkDialog.ShowInfo(this, En, L("提示", "Notice"), L("已存在同名方案", "A scheme with this name already exists"), false, true);
                    input = newName;
                    continue;
                }
                string oldKey = it.Key;
                bool wasChecked = Checked.Contains(key);
                bool wasPreview = key == PreviewKey;
                bool wasActive = key == ActiveKey;
                if (CursorService.RenameScheme(it, newName, DataDir))
                {
                    string newKey = it.Type == "system" ? "system::" + newName :
                        (it.Type == "local" ? "local::" + newName : "import::" + it.PackFolder + "::" + newName);
                    if (wasChecked) { Checked.Remove(oldKey); Checked.Add(newKey); }
                    if (wasPreview) PreviewKey = newKey;
                    if (wasActive) ActiveKey = newKey;
                    if (LastKey == oldKey) LastKey = newKey;
                    LoadItems(false);
                    if (wasPreview) PreviewKey = newKey;
                    if (wasActive) ActiveKey = newKey;
                    StatusMsg = string.Format(L("已重命名为：{0}", "Renamed to: {0}"), newName);
                }
                else
                {
                    DarkDialog.ShowInfo(this, En, L("重命名失败", "Rename Failed"), L("重命名失败", "Rename failed"), false, true);
                }
                UpdateAnimTimer();
                this.Invalidate();
                return;
            }
        }

        private void OpenLocationKey(string key)
        {
            SchemeItem it = FindItem(key);
            if (it == null) return;
            if (!CursorService.OpenSchemeLocation(it, DataDir))
                DarkDialog.ShowInfo(this, En, L("提示", "Notice"), L("未找到本地位置", "Local location not found"), true, false);
        }

        private void ExportSingleSchemePack(string key)
        {
            SchemeItem it = FindItem(key);
            if (it == null) return;
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Title = L("导出此指针包", "Export This Pack");
                dlg.Filter = L("ZIP 指针包|*.zip", "ZIP Cursor Pack|*.zip");
                dlg.DefaultExt = "zip";
                dlg.FileName = SafeFileName(it.Name) + ".zip";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                if (CursorService.ExportSinglePack(it, dlg.FileName, IntervalVal, IntervalUnit, Running))
                {
                    StatusMsg = string.Format(L("已导出指针包：{0}", "Exported pack: {0}"), it.Name);
                    DarkDialog.ShowInfo(this, En, L("导出完成", "Export Complete"),
                        string.Format(L("已导出指针包：{0}\r\n解压后右键 AutoSetup.inf 可安装到 Windows，也可重新导入本工具。",
                            "Exported pack: {0}\r\nExtract it and right-click AutoSetup.inf to install on Windows, or import it back into this tool."), it.Name),
                        false, false);
                }
                else
                {
                    DarkDialog.ShowInfo(this, En, L("导出失败", "Export Failed"), L("导出失败", "Export failed"), false, true);
                }
                this.Invalidate();
            }
        }

        private void ApplySingleRole(string role, string resolvedPath)
        {
            try
            {
                Dictionary<string, string> cur = RegistryUtil.ReadCurrent();
                cur[role] = resolvedPath ?? "";
                RegistryUtil.WriteCursors(cur);
            }
            catch { }
        }

        private void EditSlot(string role)
        {
            SchemeItem it = FindItem(PreviewKey);
            if (it == null) return;
            string label = Roles.Label(role, En);
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = string.Format(L("修改指针文件 - {0} ({1})", "Edit cursor file - {0} ({1})"), label, role);
                dlg.Filter = L("鼠标指针文件 (*.cur;*.ani)|*.cur;*.ani|所有文件|*.*", "Cursor files (*.cur;*.ani)|*.cur;*.ani|All files|*.*");
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                string stored = dlg.FileName;
                if (it.Type == "local") stored = CursorService.CopyCursorForLocal(it, role, dlg.FileName, DataDir);
                else if (it.Type == "import") stored = CursorService.CopyCursorForImport(it, dlg.FileName, DataDir);
                if (CursorService.ModifySlot(it, role, stored, DataDir))
                {
                    bool applyNow = (it.Key == ActiveKey) || (ActiveKey == null);
                    if (applyNow) ApplySingleRole(role, it.Cursors.ContainsKey(role) ? it.Cursors[role] : stored);
                    string extra = applyNow ? L("并已应用", " and applied") : L("（仅保存到预览方案）", " (saved to preview scheme only)");
                    StatusMsg = string.Format(L("已修改 [{0}] 的 {1} ({2}) {3}", "Updated {1} ({2}) of [{0}] {3}"), it.Name, label, role, extra);
                    string keepKey = it.Key;
                    LoadItems(false);
                    PreviewKey = keepKey;
                }
                else StatusMsg = L("修改失败", "Update failed");
                UpdateAnimTimer();
                this.Invalidate();
            }
        }

        private void ResetSlot(string role)
        {
            SchemeItem it = FindItem(PreviewKey);
            if (it == null) return;
            string label = Roles.Label(role, En);
            Dictionary<string, string> defs = CursorService.MakeDefaultCursors();
            string sysRaw = defs.ContainsKey(role) ? defs[role] : "";
            string sysRes = CursorService.ResolveRaw(sysRaw, "system", null);
            string curRaw = it.RawCursors.ContainsKey(role) ? it.RawCursors[role] : "";
            string curRes = it.Cursors.ContainsKey(role) ? it.Cursors[role] : "";
            string curNorm = CursorService.NormalizePathForCompare(curRes);
            string sysNorm = CursorService.NormalizePathForCompare(sysRes);
            string newRaw = sysRaw;
            bool schemeMode = false;
            if (sysNorm.Length > 0 && curNorm == sysNorm)
            {
                Dictionary<string, string> orig = CursorService.GetSchemeOriginal(it, DataDir);
                string origRaw = orig.ContainsKey(role) ? orig[role] : "";
                if (!string.IsNullOrEmpty(origRaw))
                {
                    string origRes = CursorService.ResolveRaw(origRaw, it.Type, it.PackFolder);
                    string origNorm = CursorService.NormalizePathForCompare(origRes);
                    if (origNorm.Length > 0 && origNorm != sysNorm && File.Exists(origRes))
                    {
                        newRaw = origRaw;
                        schemeMode = true;
                    }
                }
            }
            if (string.IsNullOrEmpty(newRaw))
            {
                DarkDialog.ShowInfo(this, En, L("提示", "Notice"), string.Format(L("未找到 {0} ({1}) 的系统默认指针文件", "System default cursor file for {0} ({1}) was not found"), label, role), true, false);
                return;
            }
            if (CursorService.ModifySlot(it, role, newRaw, DataDir))
            {
                bool applyNow = (it.Key == ActiveKey) || (ActiveKey == null);
                if (applyNow) ApplySingleRole(role, it.Cursors.ContainsKey(role) ? it.Cursors[role] : sysRes);
                string action = schemeMode ? L("恢复方案默认", "restored scheme default") : L("恢复系统默认", "restored system default");
                string extra = applyNow ? L("并已应用", " and applied") : L("（仅保存到预览方案）", " (saved to preview scheme only)");
                StatusMsg = string.Format(L("已{0} [{1}] 的 {2} ({3}) {4}", "Restored {2} ({3}) of [{1}] to {0} {4}"), action, it.Name, label, role, extra);
                string keepKey = it.Key;
                LoadItems(false);
                PreviewKey = keepKey;
            }
            else StatusMsg = L("恢复默认失败", "Reset failed");
            UpdateAnimTimer();
            this.Invalidate();
        }

        private void SaveCurrentAsLocal()
        {
            string defaultName = CursorService.NextLocalName(DataDir);
            bool ok;
            string input = DarkDialog.Prompt(this, En, L("保存当前指针为本地方案", "Save Current as Local Scheme"), defaultName, out ok);
            if (!ok) return;
            input = (input ?? "").Trim();
            if (input.Length == 0) return;
            string name = CursorService.SaveCurrentAsLocal(DataDir, input);
            if (!string.IsNullOrEmpty(name))
            {
                LoadItems(false);
                PreviewKey = "local::" + name;
                Checked.Add(PreviewKey);
                StatusMsg = string.Format(L("已保存为本地方案：{0}", "Saved as local scheme: {0}"), name);
            }
            else StatusMsg = L("保存失败", "Save failed");
            UpdateAnimTimer();
            this.Invalidate();
        }

        private void ImportPackageDialog()
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = L("导入指针包", "Import Cursor Pack");
                dlg.Filter = L("指针包 (*.zip;*.inf;*.theme)|*.zip;*.inf;*.theme|所有文件|*.*", "Cursor packs|*.zip;*.inf;*.theme|All files|*.*");
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                string key = CursorService.ImportPackage(dlg.FileName, DataDir);
                if (!string.IsNullOrEmpty(key))
                {
                    LoadItems(false);
                    PreviewKey = key;
                    Filter = "import";
                    ListScroll = 0;
                    StatusMsg = L("指针包导入完成，尚未应用到系统", "Pack imported (not applied yet)");
                }
                else
                {
                    DarkDialog.ShowInfo(this, En, L("导入失败", "Import Failed"),
                        L("导入失败，请检查压缩包或 INF 文件。", "Import failed. Check the package or INF file."), true, true);
                }
                UpdateAnimTimer();
                this.Invalidate();
            }
        }

        private void ExportCurrentPack()
        {
            List<SchemeItem> chk = GetCheckedItems();
            if (chk.Count == 0)
            {
                StatusMsg = L("请先勾选要导出的方案", "Select the schemes to export first");
                this.Invalidate();
                return;
            }
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Title = L("导出方案包", "Export Scheme Pack");
                dlg.Filter = "ZIP|*.zip";
                dlg.DefaultExt = "zip";
                dlg.FileName = "cursor_pack_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".zip";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                if (CursorService.ExportSelectedPack(chk, dlg.FileName, IntervalVal, IntervalUnit, Running))
                {
                    StatusMsg = string.Format(L("已导出 {0} 套方案", "Exported {0} schemes"), chk.Count);
                    DarkDialog.ShowInfo(this, En, L("导出完成", "Export Complete"),
                        string.Format(L("已导出到：{0}\r\n共 {1} 套方案", "Exported to: {0}\r\n{1} schemes"), dlg.FileName, chk.Count), false, false);
                }
                else
                {
                    DarkDialog.ShowInfo(this, En, L("导出失败", "Export Failed"), L("导出失败", "Export failed"), false, true);
                }
                this.Invalidate();
            }
        }

        private void ChooseDataDir()
        {
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = L("选择数据保存位置", "Choose data folder");
                try { dlg.SelectedPath = DataDirInput; } catch { }
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                DataDirEditing = false;
                DataDirBox.Visible = false;
                DataDirInput = dlg.SelectedPath;
                DataDirBox.Text = DataDirInput;
                ApplyTypedDataDir();
            }
        }

        private void BrowseDataDir()
        {
            string p = DataDirInput;
            if (!Directory.Exists(p))
            {
                SettingsWarning = L("路径不存在", "Path does not exist");
                this.Invalidate(); return;
            }
            try { System.Diagnostics.Process.Start("explorer.exe", "\"" + p + "\""); } catch { }
        }

        private void ApplyTypedDataDir()
        {
            string raw = (DataDirInput ?? "").Trim();
            if (raw.Length == 0)
            {
                SettingsWarning = L("路径不能为空", "Path cannot be empty");
                this.Invalidate(); return;
            }
            string abs;
            try { abs = Path.GetFullPath(Environment.ExpandEnvironmentVariables(raw)); }
            catch
            {
                DataDirInput = DataDir;
                SettingsWarning = L("选择路径不可用，已切换到默认位置，请重新选择位置！", "Selected folder is not writable. Switched to the default location; please choose again!");
                this.Invalidate(); return;
            }
            if (!AppPaths.IsDirWritable(abs, true))
            {
                DataDirInput = DataDir;
                SettingsWarning = L("选择路径不可用，已切换到默认位置，请重新选择位置！", "Selected folder is not writable. Switched to the default location; please choose again!");
                this.Invalidate(); return;
            }
            string effective = ResolveSelectedDataRoot(abs);
            if (!AppPaths.IsDirWritable(effective, true))
            {
                DataDirInput = DataDir;
                SettingsWarning = L("选择路径不可用，已切换到默认位置，请重新选择位置！", "Selected folder is not writable. Switched to the default location; please choose again!");
                this.Invalidate(); return;
            }
            DataDirInput = effective;
            if (string.Equals(Path.GetFullPath(effective), Path.GetFullPath(DataDir), StringComparison.OrdinalIgnoreCase))
            {
                SettingsWarning = "";
                this.Invalidate(); return;
            }
            if (!SwitchDataDir(DataDir, effective))
            {
                DataDirInput = DataDir;
                SettingsWarning = L("数据保存位置切换失败", "Failed to change data folder");
                this.Invalidate(); return;
            }
            Settings.DataDir = effective;
            Settings.Save();
            DataDir = effective;
            AppPaths.DataDir = DataDir;
            SettingsWarning = "";
            LoadItems(false);
            StatusMsg = L("数据保存位置已切换：", "Data folder changed: ") + effective;
            this.Invalidate();
        }

        private static bool IsKnownDataItemName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return string.Equals(name, "imported_packs", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "local_files", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "cache", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "packs_index.json", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "local_schemes.json", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "original_cursors.json", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "scheme_originals.json", StringComparison.OrdinalIgnoreCase);
        }

        private static string ResolveSelectedDataRoot(string selected)
        {
            string p;
            try { p = Path.GetFullPath(Environment.ExpandEnvironmentVariables((selected ?? "").Trim())); }
            catch { return selected ?? ""; }
            if (!Directory.Exists(p)) return p;
            try
            {
                string[] entries = Directory.GetFileSystemEntries(p);
                if (entries.Length == 0) return p;
                if (entries.Length == 1)
                {
                    string only = entries[0];
                    if (Directory.Exists(only) && string.Equals(Path.GetFileName(only), "CursorRotatorData", StringComparison.OrdinalIgnoreCase))
                        return only;
                }
                for (int i = 0; i < entries.Length; i++)
                {
                    if (!IsKnownDataItemName(Path.GetFileName(entries[i])))
                        return Path.Combine(p, "CursorRotatorData");
                }
                return p;
            }
            catch { return p; }
        }

        private static bool HasLibraryData(string dir)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return false;
            return File.Exists(Path.Combine(dir, "packs_index.json"))
                || File.Exists(Path.Combine(dir, "local_schemes.json"))
                || Directory.Exists(Path.Combine(dir, "imported_packs"));
        }

        private static bool IsSameOrInside(string path, string root)
        {
            try
            {
                string p = Path.GetFullPath(path).TrimEnd('\\', '/');
                string r = Path.GetFullPath(root).TrimEnd('\\', '/');
                if (string.Equals(p, r, StringComparison.OrdinalIgnoreCase)) return true;
                return p.StartsWith(r + "\\", StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        private bool SwitchDataDir(string oldDir, string newDir)
        {
            try
            {
                if (string.IsNullOrEmpty(oldDir)) return true;
                string oldAbs = Path.GetFullPath(oldDir).TrimEnd('\\', '/');
                string newAbs = Path.GetFullPath(newDir).TrimEnd('\\', '/');
                if (string.Equals(oldAbs, newAbs, StringComparison.OrdinalIgnoreCase)) return true;
                if (!AppPaths.IsDirWritable(newAbs, true)) return false;
                if (Directory.Exists(oldAbs) && HasLibraryData(oldAbs))
                {
                    if (HasLibraryData(newAbs))
                    {
                        // 目标目录已有程序数据：不覆盖它，直接切换使用
                        return true;
                    }
                    if (!MigrateKnownData(oldAbs, newAbs)) return false;
                    CleanupKnownData(oldAbs, newAbs);
                }
                return true;
            }
            catch { return false; }
        }

        private void CopyDirOverwrite(string src, string dst)
        {
            if (!Directory.Exists(src)) return;
            Directory.CreateDirectory(dst);
            string[] files = Directory.GetFiles(src);
            for (int i = 0; i < files.Length; i++)
            {
                string target = Path.Combine(dst, Path.GetFileName(files[i]));
                File.Copy(files[i], target, true);
            }
            string[] dirs = Directory.GetDirectories(src);
            for (int i = 0; i < dirs.Length; i++)
                CopyDirOverwrite(dirs[i], Path.Combine(dst, Path.GetFileName(dirs[i])));
        }

        private bool MigrateKnownData(string oldDir, string newDir)
        {
            try
            {
                Directory.CreateDirectory(newDir);
                string[] dirs = new string[] { "imported_packs", "local_files" };
                for (int i = 0; i < dirs.Length; i++)
                {
                    string s = Path.Combine(oldDir, dirs[i]);
                    if (!Directory.Exists(s)) continue;
                    if (IsSameOrInside(newDir, s)) return false;
                    CopyDirOverwrite(s, Path.Combine(newDir, dirs[i]));
                }
                string[] files = new string[] { "packs_index.json", "local_schemes.json", "original_cursors.json", "scheme_originals.json" };
                for (int i = 0; i < files.Length; i++)
                {
                    string s = Path.Combine(oldDir, files[i]);
                    if (!File.Exists(s)) continue;
                    File.Copy(s, Path.Combine(newDir, files[i]), true);
                }
                for (int i = 0; i < files.Length; i++)
                    RewriteJsonPaths(Path.Combine(newDir, files[i]), oldDir, newDir);
                return true;
            }
            catch { return false; }
        }

        private static object RewriteJsonValue(object val, string oldRoot, string newRoot)
        {
            Dictionary<string, object> dict = val as Dictionary<string, object>;
            if (dict != null)
            {
                List<string> keys = new List<string>(dict.Keys);
                for (int i = 0; i < keys.Count; i++)
                    dict[keys[i]] = RewriteJsonValue(dict[keys[i]], oldRoot, newRoot);
                return dict;
            }
            object[] arr = val as object[];
            if (arr != null)
            {
                for (int i = 0; i < arr.Length; i++)
                    arr[i] = RewriteJsonValue(arr[i], oldRoot, newRoot);
                return arr;
            }
            string s = val as string;
            if (s != null)
            {
                try
                {
                    string oldAbs = Path.GetFullPath(oldRoot).TrimEnd('\\', '/');
                    string norm = s.Replace('/', '\\');
                    if (norm.StartsWith(oldAbs, StringComparison.OrdinalIgnoreCase))
                    {
                        string tail = norm.Substring(oldAbs.Length);
                        if (tail.Length == 0 || tail[0] == '\\' || tail[0] == '/')
                            return Path.Combine(Path.GetFullPath(newRoot), tail.TrimStart('\\', '/'));
                    }
                }
                catch { }
            }
            return val;
        }

        private static void RewriteJsonPaths(string file, string oldRoot, string newRoot)
        {
            string tmp = file + ".tmp";
            try
            {
                if (!File.Exists(file)) return;
                string text = File.ReadAllText(file, Encoding.UTF8);
                if (string.IsNullOrEmpty(text)) return;
                Dictionary<string, object> data = JsonUtil.ParseObject(text);
                if (data.Count == 0) return;
                object rewritten = RewriteJsonValue(data, oldRoot, newRoot);
                File.WriteAllText(tmp, JsonUtil.Serialize(rewritten), new UTF8Encoding(false));
                if (File.Exists(file)) File.Delete(file);
                File.Move(tmp, file);
            }
            catch
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
        }

        private void CleanupKnownData(string oldDir, string newDir)
        {
            string oldAbs = Path.GetFullPath(oldDir).TrimEnd('\\', '/');
            string newAbs = Path.GetFullPath(newDir).TrimEnd('\\', '/');
            string[] dirs = new string[] { "imported_packs", "local_files", "cache" };
            for (int i = 0; i < dirs.Length; i++)
            {
                string p = Path.Combine(oldAbs, dirs[i]);
                try
                {
                    if (Directory.Exists(p))
                    {
                        if (IsSameOrInside(newAbs, p)) continue;
                        Directory.Delete(p, true);
                    }
                }
                catch { }
            }
            string[] files = new string[] { "packs_index.json", "local_schemes.json", "original_cursors.json", "scheme_originals.json" };
            for (int i = 0; i < files.Length; i++)
            {
                string p = Path.Combine(oldAbs, files[i]);
                try
                {
                    if (File.Exists(p)) File.Delete(p);
                }
                catch { }
            }
            try
            {
                if (string.Equals(Path.GetFileName(oldAbs), "CursorRotatorData", StringComparison.OrdinalIgnoreCase)
                    && Directory.Exists(oldAbs) && Directory.GetFileSystemEntries(oldAbs).Length == 0)
                    Directory.Delete(oldAbs, false);
            }
            catch { }
        }

        private void ShowRewardPreview(string filename, string caption)
        {
            if (ActivePreview != null)
            {
                try { ActivePreview.Close(); } catch { }
                ActivePreview = null;
            }
            RewardPreviewForm f = new RewardPreviewForm(filename, caption, En);
            ActivePreview = f;
            Rectangle maskRect;
            try { maskRect = new Rectangle(this.PointToScreen(Point.Empty), this.ClientSize); }
            catch { maskRect = Screen.PrimaryScreen.WorkingArea; }
            try
            {
                f.Location = new Point(maskRect.Left + (maskRect.Width - f.Width) / 2,
                    maskRect.Top + (maskRect.Height - f.Height) / 2);
            }
            catch { }
            ModalMaskForm mask = new ModalMaskForm(maskRect);
            mask.MaskClicked += delegate { try { f.Close(); } catch { } };
            try { mask.Show(this); } catch { }
            try { f.ShowDialog(this); }
            catch { }
            finally
            {
                try { mask.Close(); mask.Dispose(); } catch { }
            }
            ActivePreview = null;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            bool userClose = e.CloseReason == CloseReason.UserClosing || e.CloseReason == CloseReason.None;
            if (userClose && !RealExit && !Settings.CloseTipShown)
            {
                e.Cancel = true;
                bool exitMode = Settings.CloseAction == "exit";
                string msg;
                string okLabel;
                if (exitMode)
                {
                    msg = L("当前设置为：关闭窗口时彻底退出，将停止后台轮换。\n本次关闭后会记住选择，之后不再提示。\n可在「设置」中修改。",
                        "Close action: exit the program and stop rotation.\nRemembered after this close; no more notices.\nChange it in Settings.");
                    okLabel = L("彻底退出", "Exit");
                }
                else
                {
                    msg = L("当前设置为：关闭窗口时隐藏到后台并继续轮换。\n本次关闭后会记住选择，之后不再提示。\n可在「设置」中修改。",
                        "Close action: hide to tray and keep rotating.\nRemembered after this close; no more notices.\nChange it in Settings.");
                    okLabel = L("隐藏到后台", "Hide to Tray");
                }
                if (!DarkDialog.Confirm(this, En, L("关闭提示", "Close Notice"), msg, okLabel, L("取消", "Cancel"), false))
                    return;
                Settings.CloseTipShown = true;
                Settings.Save();
                e.Cancel = false;
            }
            if (userClose && !RealExit && Settings.CloseAction == "tray")
            {
                e.Cancel = true;
                this.Hide();
                try
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    GC.Collect();
                    Native.SetProcessWorkingSetSize(System.Diagnostics.Process.GetCurrentProcess().Handle,
                        new IntPtr(-1), new IntPtr(-1));
                }
                catch { }
                return;
            }
            RotTimer.Stop();
            if (Tray != null) { Tray.Visible = false; Tray.Dispose(); }
            base.OnFormClosing(e);
        }
    }
}