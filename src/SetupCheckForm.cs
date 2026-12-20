using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ValoStretchHelper
{
    /// <summary>
    /// 零常驻内存的独立「首次配置 6 项体检 & 图文教程引导」窗体：
    /// 仅在用户点击主界面「体检」时按需创建，关闭立即 Dispose 释放全部 GDI/控件资源。
    /// </summary>
    internal sealed class SetupCheckForm : Form
    {
        private static readonly Color BgWindow = Color.FromArgb(13, 16, 23);
        private static readonly Color BgCard = Color.FromArgb(20, 25, 36);
        private static readonly Color BgInput = Color.FromArgb(29, 36, 52);
        private static readonly Color BorderSubtle = Color.FromArgb(40, 49, 70);
        private static readonly Color AccentBlue = Color.FromArgb(59, 130, 246);
        private static readonly Color AccentBlueHover = Color.FromArgb(80, 148, 252);
        private static readonly Color AccentGreen = Color.FromArgb(16, 185, 129);
        private static readonly Color AccentAmber = Color.FromArgb(245, 158, 11);
        private static readonly Color TextPrimary = Color.FromArgb(241, 245, 249);
        private static readonly Color TextSecondary = Color.FromArgb(152, 166, 188);
        private static readonly Color TextDim = Color.FromArgb(100, 114, 138);

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);
        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);
        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObj);

        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HTCAPTION = 0x2;

        private sealed class CheckItemState
        {
            public bool Passed;
            public bool IsInfoOnly;
            public string Title;
            public string Detail;
            public string ActionText;
            public Action ActionHandler;
        }

        private readonly Func<string> _getActiveDevice;
        private readonly AppConfig _config;
        private readonly string _customGameRoot;
        private readonly Action _onLockIni;
        private readonly Action<Control> _onMonitorAction;
        private readonly Action _onLocateLog;
        private readonly Action<int, int, int, int, string> _onApplyPreset;
        private readonly Action _onOpenGuide;

        private readonly CheckItemState[] _items = new CheckItemState[6];
        private readonly RoundedButton[] _actionBtns = new RoundedButton[6];
        private Panel _pnlList;
        private RoundedButton _btnOpenGuide;
        private RoundedButton _btnRecheck;
        private RoundedButton _btnDone;
        private Font _fontTitle;
        private Font _fontBadge;
        private Font _fontRowTitle;
        private Font _fontRowDetail;
        private Font _fontBtn;
        private int _passCount;
        private int _totalRequired = 5;
        private bool _scanning;

        private static int S(int px) { return UiScale.Px(px); }
        private static string T(string zh, string en) { return I18n.T(zh, en); }

        public SetupCheckForm(
            AppConfig config,
            string customGameRoot,
            Func<string> getActiveDevice,
            Action onLockIni,
            Action<Control> onMonitorAction,
            Action onLocateLog,
            Action<int, int, int, int, string> onApplyPreset,
            Action onOpenGuide)
        {
            _config = config;
            _customGameRoot = customGameRoot;
            _getActiveDevice = getActiveDevice;
            _onLockIni = onLockIni;
            _onMonitorAction = onMonitorAction;
            _onLocateLog = onLocateLog;
            _onApplyPreset = onApplyPreset;
            _onOpenGuide = onOpenGuide;

            _fontTitle = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold);
            _fontBadge = new Font("Consolas", 8.2F, FontStyle.Bold);
            _fontRowTitle = new Font("Microsoft YaHei UI", 9.0F, FontStyle.Bold);
            _fontRowDetail = new Font("Microsoft YaHei UI", 8.1F);
            _fontBtn = new Font("Microsoft YaHei UI", 8.3F, FontStyle.Bold);

            Text = T("首次配置体检", "Setup Check");
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(S(472), S(536));
            BackColor = BgWindow;
            ForeColor = TextPrimary;
            DoubleBuffered = true;
            ShowInTaskbar = false;

            ApplyWindowRegion();
            BuildUi();
            RunDiagnosticsAsync();
        }

        private void ApplyWindowRegion()
        {
            int arc = S(20);
            IntPtr hRgn = CreateRoundRectRgn(0, 0, Width + 1, Height + 1, arc, arc);
            try
            {
                Region old = Region;
                Region = Region.FromHrgn(hRgn);
                if (old != null) old.Dispose();
            }
            finally { DeleteObject(hRgn); }
        }

        private void BuildUi()
        {
            int pad = S(18);
            int w = ClientSize.Width - pad * 2;

            var btnClose = new RoundedButton
            {
                Glyph = ButtonGlyph.Close,
                Location = new Point(ClientSize.Width - S(42), S(12)),
                Size = new Size(S(28), S(26)),
                CornerRadius = 7,
                NormalColor = Color.Transparent,
                HoverColor = Color.FromArgb(190, 42, 58),
                PressedColor = Color.FromArgb(220, 38, 38),
                ForeColor = TextSecondary
            };
            btnClose.Click += (s, e) => Close();
            Controls.Add(btnClose);

            _pnlList = new Panel
            {
                Location = new Point(pad, S(54)),
                Size = new Size(w, S(416)),
                BackColor = BgWindow
            };
            _pnlList.Paint += PnlList_Paint;
            Controls.Add(_pnlList);

            int rowH = S(64);
            int rowGap = S(6);
            int btnW = S(86);
            int btnH = S(28);

            for (int i = 0; i < 6; i++)
            {
                _items[i] = new CheckItemState
                {
                    Title = T("正在检测...", "Checking..."),
                    Detail = ""
                };

                int capturedIdx = i;
                int y = i * (rowH + rowGap);
                var btn = new RoundedButton
                {
                    Text = "",
                    Font = _fontBtn,
                    Location = new Point(w - btnW - S(10), y + (rowH - btnH) / 2),
                    Size = new Size(btnW, btnH),
                    CornerRadius = 7,
                    NormalColor = BgInput,
                    HoverColor = Color.FromArgb(46, 56, 78),
                    PressedColor = BgWindow,
                    BorderLineColor = BorderSubtle,
                    ForeColor = TextPrimary,
                    Visible = false
                };
                btn.Click += (s, e) =>
                {
                    var st = _items[capturedIdx];
                    if (st != null && st.ActionHandler != null) st.ActionHandler();
                };
                _actionBtns[i] = btn;
                _pnlList.Controls.Add(btn);
            }

            int footY = ClientSize.Height - S(52);
            _btnOpenGuide = new RoundedButton
            {
                Text = T("打开详细图文教程", "Open Visual Guide"),
                Font = _fontBtn,
                Location = new Point(pad, footY),
                Size = new Size(S(168), S(36)),
                CornerRadius = 9,
                NormalColor = AccentBlue,
                HoverColor = AccentBlueHover,
                PressedColor = Color.FromArgb(40, 102, 210),
                ForeColor = Color.White
            };
            _btnOpenGuide.Click += (s, e) => { if (_onOpenGuide != null) _onOpenGuide(); };
            Controls.Add(_btnOpenGuide);

            _btnRecheck = new RoundedButton
            {
                Text = T("重新体检", "Recheck"),
                Font = _fontBtn,
                Location = new Point(ClientSize.Width - pad - S(162), footY),
                Size = new Size(S(82), S(36)),
                CornerRadius = 9,
                NormalColor = BgCard,
                HoverColor = BgInput,
                PressedColor = BgWindow,
                BorderLineColor = BorderSubtle,
                ForeColor = TextPrimary
            };
            _btnRecheck.Click += (s, e) => RunDiagnosticsAsync();
            Controls.Add(_btnRecheck);

            _btnDone = new RoundedButton
            {
                Text = T("关闭", "Done"),
                Font = _fontBtn,
                Location = new Point(ClientSize.Width - pad - S(72), footY),
                Size = new Size(S(72), S(36)),
                CornerRadius = 9,
                NormalColor = BgCard,
                HoverColor = BgInput,
                PressedColor = BgWindow,
                BorderLineColor = BorderSubtle,
                ForeColor = TextSecondary
            };
            _btnDone.Click += (s, e) => Close();
            Controls.Add(_btnDone);
        }

        public void RunDiagnosticsAsync()
        {
            if (_scanning) return;
            _scanning = true;
            if (_btnRecheck != null) _btnRecheck.Enabled = false;

            string dev = _getActiveDevice != null ? _getActiveDevice() : null;
            int bw = _config.BridgeWidth, bh = _config.BridgeHeight;
            int sw = _config.StretchWidth, sh = _config.StretchHeight;
            string customRoot = _customGameRoot;
            string savedHint = _config.SavedDirHint;

            Task.Run(() =>
            {
                var phys = DisplayManager.GetMaxPhysicalMode(dev);
                var gpu = DisplayManager.GetDisplayGpuInfo(dev);
                var hBridge = DisplayManager.CheckResolutionHealth(bw, bh, dev);
                var hStretch = DisplayManager.CheckResolutionHealth(sw, sh, dev);
                var presets = DisplayManager.GetQuickPresets(dev);
                var inis = ValorantConfigHelper.FindConfigFiles(customRoot, savedHint);
                var monitors = MonitorDeviceHelper.QueryMonitors();
                var logs = GameLogWatcher.DiscoverCandidateLogFiles(customRoot, savedHint);

                var results = new CheckItemState[6];

                // 1. 显卡与屏幕输出识别（告诉玩家去哪开缩放，混合显卡/核显/带鱼屏一目了然）
                bool isUw = phys != null && DisplayManager.IsUltrawide(phys.Width, phys.Height);
                string dispTag = phys != null
                    ? string.Format("{0}×{1} · {2}Hz{3}", phys.Width, phys.Height, phys.RefreshRate, isUw ? T(" · 带鱼屏", " · Ultrawide") : "")
                    : T("显示器已连接", "Display Connected");
                string gpuTag = (gpu != null && !string.IsNullOrEmpty(gpu.HybridSummary)) ? (" · " + gpu.HybridSummary) : "";
                string scaleHint;
                if (gpu != null && string.Equals(gpu.ActiveVendor, "AMD", StringComparison.OrdinalIgnoreCase))
                {
                    scaleHint = gpu.IsHybridGraphics
                        ? T("混合本由 AMD 核显管缩放：请在 AMD Software → 显示器开「GPU 缩放 + 全面板」", "Hybrid AMD iGPU output: enable GPU Scaling + Full Panel in AMD Software")
                        : T("请在 AMD Software → 显示器 → 开启「GPU 缩放」+ 选「全面板」", "Enable GPU Scaling + Full Panel in AMD Software → Display");
                }
                else if (gpu != null && string.Equals(gpu.ActiveVendor, "Intel", StringComparison.OrdinalIgnoreCase))
                {
                    scaleHint = T("屏幕由 Intel 核显输出：请在英特尔显卡控制中心 → 显示 → 缩放选「拉伸」", "Intel GPU output: set Scale to Stretched in Intel Graphics Command Center");
                }
                else
                {
                    scaleHint = T("请在 NVIDIA 控制面板 → 调整桌面尺寸和位置 → 选「全屏」+ GPU 缩放", "In NVIDIA Control Panel → Adjust desktop size → Full-screen + GPU scaling");
                }
                results[0] = new CheckItemState
                {
                    Passed = true,
                    IsInfoOnly = true,
                    Title = T("① 显卡与缩放：", "1. GPU & Scaling: ") + dispTag + gpuTag,
                    Detail = scaleHint,
                    ActionText = T("缩放教程", "How-To"),
                    ActionHandler = () => { if (_onOpenGuide != null) _onOpenGuide(); }
                };

                // 2. 当前方案分辨率满刷体检
                bool single = (bw == sw && bh == sh);
                bool resOk = single ? hBridge.IsFullRefresh : (hBridge.IsFullRefresh && hStretch.IsFullRefresh);
                QuickPresetInfo bestAvail = null;
                if (!resOk)
                {
                    for (int i = 0; i < presets.Count; i++)
                    {
                        if (presets[i].IsAvailable && presets[i].IsFullRefresh)
                        {
                            bestAvail = presets[i];
                            break;
                        }
                    }
                }
                string resDetail;
                if (resOk)
                {
                    resDetail = single
                        ? string.Format(T("{0}×{1} 已就绪且跑满 {2}Hz", "{0}×{1} ready at full {2}Hz"), bw, bh, hBridge.MaxModeHz)
                        : string.Format(T("{0}×{1} ({2}Hz) 与 {3}×{4} ({5}Hz) 均已满刷就绪", "{0}×{1} ({2}Hz) & {3}×{4} ({5}Hz) ready at max Hz"),
                            bw, bh, hBridge.MaxModeHz, sw, sh, hStretch.MaxModeHz);
                }
                else
                {
                    string bSt = hBridge.Exists ? (hBridge.MaxModeHz + "Hz") : T("未创建", "Missing");
                    string sSt = hStretch.Exists ? (hStretch.MaxModeHz + "Hz") : T("未创建", "Missing");
                    resDetail = single
                        ? string.Format(T("{0}×{1} 状态：{2}（请在显卡驱动或 CRU 按满刷添加）", "{0}×{1}: {2} — add at max Hz in GPU driver / CRU"), bw, bh, bSt)
                        : string.Format(T("引导 {0}×{1}({2}) / 目标 {3}×{4}({5}) 未满刷或未创建", "Bridge {0}×{1}({2}) / Target {3}×{4}({5}) missing or low Hz"),
                            bw, bh, bSt, sw, sh, sSt);
                }
                var capturedPreset = bestAvail;
                results[1] = new CheckItemState
                {
                    Passed = resOk,
                    Title = T("② 分辨率满刷体检", "2. Stretched Resolution Check"),
                    Detail = resDetail,
                    ActionText = resOk ? null : (capturedPreset != null ? T("选可用满刷", "Use Ready") : T("添加方法", "Add Guide")),
                    ActionHandler = resOk ? (Action)null : (capturedPreset != null
                        ? (Action)(() =>
                        {
                            if (_onApplyPreset != null)
                                _onApplyPreset(capturedPreset.BridgeWidth, capturedPreset.BridgeHeight,
                                    capturedPreset.StretchWidth, capturedPreset.StretchHeight, capturedPreset.DisplayTitle);
                            RunDiagnosticsAsync();
                        })
                        : (Action)(() => { if (_onOpenGuide != null) _onOpenGuide(); }))
                };

                // 3. GameUserSettings.ini 锁定与防裁切尺寸校验
                int lockedCount = 0;
                bool sizeMismatch = false;
                for (int i = 0; i < inis.Count; i++)
                {
                    var info = ValorantConfigHelper.Inspect(inis[i]);
                    if (info.IsLockedForStretch)
                    {
                        lockedCount++;
                        if (!info.MatchesBridgeResolution(bw, bh)) sizeMismatch = true;
                    }
                }
                bool iniOk = inis.Count > 0 && lockedCount == inis.Count && !sizeMismatch;
                string iniDetail = inis.Count == 0
                    ? T("未自动扫到 GameUserSettings.ini，点右侧手动定位一次即可锁定", "GameUserSettings.ini not found — click to locate and lock")
                    : (iniOk
                        ? string.Format(T("已锁定 {0} 份配置为全屏窗口 + 填充 + 只读，尺寸匹配", "{0} config(s) locked (Windowed Fullscreen + Fill + Read-Only)"), inis.Count)
                        : (sizeMismatch
                            ? T("配置中残留旧分辨率尺寸，容易导致画面裁切，建议点右侧更新同步", "Config holds stale resolution size — click Sync to prevent cropping")
                            : T("尚未锁定全屏窗口 + 填充 + 只读，重开游戏会掉回黑边", "Not locked yet — game will reset Fill mode on restart")));
                results[2] = new CheckItemState
                {
                    Passed = iniOk,
                    Title = T("③ 游戏配置文件锁定（防掉填充与裁切）", "3. GameUserSettings.ini Lock"),
                    Detail = iniDetail,
                    ActionText = iniOk ? null : (sizeMismatch ? T("一键同步", "Sync Now") : T("一键锁定", "Lock Now")),
                    ActionHandler = iniOk ? (Action)null : (Action)(() =>
                    {
                        if (_onLockIni != null) _onLockIni();
                        RunDiagnosticsAsync();
                    })
                };

                // 4. 即插即用监视器禁用检测
                bool anyDisabled = false;
                for (int i = 0; i < monitors.Count; i++)
                {
                    if (!monitors[i].IsEnabled) { anyDisabled = true; break; }
                }
                bool monOk = monitors.Count > 0 && anyDisabled;
                string monDetail = monitors.Count == 0
                    ? T("未枚举到监视器设备（可右键以管理员身份重试）", "No PnP monitor found (try running as Administrator)")
                    : (monOk
                        ? T("已禁用游戏屏即插即用监视器（真拉伸核心前置已就绪）", "PnP Monitor disabled (ready for true stretched)")
                        : (monitors.Count > 1
                            ? T("检测到多屏：点右侧弹出列表，只禁用你玩无畏契约的那一块屏", "Multi-monitor detected: click to disable ONLY your gaming display")
                            : T("尚未禁用通用即插即用监视器，真拉伸需要禁用它", "Generic PnP Monitor is still enabled — disable for true stretched")));
                results[3] = new CheckItemState
                {
                    Passed = monOk,
                    Title = T("④ 即插即用监视器禁用", "4. Generic PnP Monitor Disable"),
                    Detail = monDetail,
                    ActionText = monOk ? null : (monitors.Count > 1 ? T("选择禁用 ▾", "Disable ▾") : T("一键禁用", "Disable")),
                    ActionHandler = monOk ? (Action)null : (Action)(() =>
                    {
                        if (_onMonitorAction != null) _onMonitorAction(_actionBtns[3]);
                        Task.Delay(1100).ContinueWith(_ =>
                        {
                            if (!IsDisposed && IsHandleCreated) BeginInvoke(new Action(RunDiagnosticsAsync));
                        });
                    })
                };

                // 5. 对局日志通道与只读检测
                bool hasLog = logs.Count > 0;
                bool anyLogRo = false;
                for (int i = 0; i < logs.Count; i++)
                {
                    try { if ((File.GetAttributes(logs[i]) & FileAttributes.ReadOnly) != 0) anyLogRo = true; } catch { }
                }
                bool logOk = hasLog && !anyLogRo;
                string logDetail = logOk
                    ? string.Format(T("已发现 {0} 份对局日志通道（进局自动拉、回厅保填充已就绪）", "{0} live match log path(s) ready for auto lobby/in-game switch"), logs.Count)
                    : (anyLogRo
                        ? T("检测到 ShooterGame.log 被设为只读！游戏写不进状态会导致不自动切", "ShooterGame.log is Read-Only! VALORANT cannot write match states")
                        : T("暂未发现 ShooterGame.log（冷门盘请点右侧定位一次即永久记住）", "ShooterGame.log not found — click to locate once and link permanently"));
                results[4] = new CheckItemState
                {
                    Passed = logOk,
                    Title = T("⑤ 对局自动切换日志通道", "5. Match Auto-Switch Log Channel"),
                    Detail = logDetail,
                    ActionText = logOk ? null : (anyLogRo ? T("解锁日志", "Unlock") : T("定位日志", "Locate")),
                    ActionHandler = logOk ? (Action)null : (Action)(() =>
                    {
                        if (_onLocateLog != null) _onLocateLog();
                        RunDiagnosticsAsync();
                    })
                };

                // 6. Windows DPI 缩放防「只显示一个角落」检测
                int dpiPercent = (int)Math.Round(UiScale.Factor * 100f);
                bool dpiOk = dpiPercent <= 105;
                string gameExe = TryFindValorantExe(customRoot, savedHint);
                string dpiDetail = dpiOk
                    ? T("当前桌面缩放 100%，不会触发 Windows DPI 放大导致只显示一个角落", "Windows scaling is 100% — no High-DPI corner-cropping risk")
                    : string.Format(T("当前缩放 {0}%：若进游戏只显示左上角一个角落，请右键游戏 EXE 属性→兼容性→高 DPI 勾选「应用程序」",
                        "Windows scaling is {0}%: if game crops to top-left corner, set High-DPI override to Application on VALORANT exe"), dpiPercent);
                results[5] = new CheckItemState
                {
                    Passed = dpiOk,
                    Title = T("⑥ 防「只显示一个角落」DPI 检测", "6. High-DPI Corner-Crop Check"),
                    Detail = dpiDetail,
                    ActionText = dpiOk ? null : (!string.IsNullOrEmpty(gameExe) ? T("打开游戏位置", "Open Exe Dir") : T("排查方法", "Fix Guide")),
                    ActionHandler = dpiOk ? (Action)null : (!string.IsNullOrEmpty(gameExe)
                        ? (Action)(() =>
                        {
                            try { Process.Start("explorer.exe", "/select,\"" + gameExe + "\""); } catch { }
                        })
                        : (Action)(() => { if (_onOpenGuide != null) _onOpenGuide(); }))
                };

                int passedReq = 0;
                for (int i = 1; i < results.Length; i++)
                {
                    if (results[i].Passed) passedReq++;
                }

                if (IsDisposed || !IsHandleCreated) return;
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (IsDisposed) return;
                        _passCount = passedReq;
                        for (int i = 0; i < 6; i++)
                        {
                            _items[i] = results[i];
                            bool showBtn = !string.IsNullOrEmpty(results[i].ActionText);
                            _actionBtns[i].Text = results[i].ActionText ?? "";
                            _actionBtns[i].Visible = showBtn;
                            _actionBtns[i].NormalColor = (!results[i].Passed && !results[i].IsInfoOnly)
                                ? Color.FromArgb(42, 62, 98) : BgInput;
                            _actionBtns[i].Invalidate();
                        }
                        _scanning = false;
                        if (_btnRecheck != null) _btnRecheck.Enabled = true;
                        _pnlList.Invalidate();
                        Invalidate();
                    }));
                }
                catch { _scanning = false; }
            });
        }

        private static string TryFindValorantExe(string customRoot, string savedHint)
        {
            var dirs = GameLogWatcher.DiscoverGameSavedDirs(customRoot, savedHint);
            for (int i = 0; i < dirs.Count; i++)
            {
                try
                {
                    string shooterDir = Path.GetDirectoryName(dirs[i]);
                    if (string.IsNullOrEmpty(shooterDir)) continue;
                    string exe = Path.Combine(shooterDir, @"Binaries\Win64\VALORANT-Win64-Shipping.exe");
                    if (File.Exists(exe)) return exe;
                }
                catch { }
            }
            return null;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            using (var path = RoundedButton.CreateRoundRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), UiScale.Pxf(10f)))
            using (var pen = new Pen(BorderSubtle, 1f))
                g.DrawPath(pen, path);

            TextRenderer.DrawText(g, T("首次配置体检 & 引导", "First-Time Setup Check"), _fontTitle,
                new Rectangle(S(18), S(14), S(240), S(26)), TextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

            bool allOk = (_passCount >= _totalRequired);
            string badgeText = _scanning
                ? T("扫描中...", "Scanning...")
                : (allOk ? T("5/5 全部就绪", "5/5 Ready") : string.Format(T("{0}/5 已就绪", "{0}/5 Ready"), _passCount));
            Color badgeColor = _scanning ? TextSecondary : (allOk ? AccentGreen : AccentAmber);
            var badgeRect = new RectangleF(S(244), S(16), S(96), S(21));
            using (var bp = RoundedButton.CreateRoundRect(badgeRect, UiScale.Pxf(6f)))
            using (var bb = new SolidBrush(Color.FromArgb(24, 30, 44)))
            using (var bpen = new Pen(Color.FromArgb(95, badgeColor.R, badgeColor.G, badgeColor.B), 1f))
            {
                g.FillPath(bb, bp);
                g.DrawPath(bpen, bp);
            }
            TextRenderer.DrawText(g, badgeText, _fontBadge, Rectangle.Round(badgeRect), badgeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }

        private void PnlList_Paint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            int rowH = S(64);
            int rowGap = S(6);
            int w = _pnlList.Width;

            for (int i = 0; i < 6; i++)
            {
                var st = _items[i];
                int y = i * (rowH + rowGap);
                var cardRect = new RectangleF(0.5f, y + 0.5f, w - 1.5f, rowH - 1.5f);

                Color statusColor = st.IsInfoOnly ? AccentBlue : (st.Passed ? AccentGreen : AccentAmber);
                Color border = (!st.Passed && !st.IsInfoOnly)
                    ? Color.FromArgb(95, AccentAmber.R, AccentAmber.G, AccentAmber.B)
                    : BorderSubtle;

                using (var cp = RoundedButton.CreateRoundRect(cardRect, UiScale.Pxf(9f)))
                using (var cb = new SolidBrush(BgCard))
                using (var cpen = new Pen(border, 1f))
                {
                    g.FillPath(cb, cp);
                    g.DrawPath(cpen, cp);
                }

                // 左侧状态徽点
                int dotSize = S(9);
                using (var db = new SolidBrush(statusColor))
                    g.FillEllipse(db, S(12), y + S(16), dotSize, dotSize);

                int rightMargin = _actionBtns[i].Visible ? S(104) : S(12);
                int textW = w - S(30) - rightMargin;

                TextRenderer.DrawText(g, st.Title ?? "", _fontRowTitle,
                    new Rectangle(S(28), y + S(8), textW, S(20)), TextPrimary,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

                TextRenderer.DrawText(g, st.Detail ?? "", _fontRowDetail,
                    new Rectangle(S(28), y + S(29), textW, S(30)), TextSecondary,
                    TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && e.Y < S(48))
            {
                ReleaseCapture();
                SendMessage(Handle, WM_NCLBUTTONDOWN, HTCAPTION, 0);
            }
            base.OnMouseDown(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_fontTitle != null) { _fontTitle.Dispose(); _fontTitle = null; }
                if (_fontBadge != null) { _fontBadge.Dispose(); _fontBadge = null; }
                if (_fontRowTitle != null) { _fontRowTitle.Dispose(); _fontRowTitle = null; }
                if (_fontRowDetail != null) { _fontRowDetail.Dispose(); _fontRowDetail = null; }
                if (_fontBtn != null) { _fontBtn.Dispose(); _fontBtn = null; }
            }
            base.Dispose(disposing);
        }
    }
}
