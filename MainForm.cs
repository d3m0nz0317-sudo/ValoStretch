using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Media;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ValoStretchHelper
{
    /// <summary>
    /// 全系统 DPI 等比缩放辅助（100% / 125% / 150% / 175% / 200% 锐利零挤压）。
    /// Font 使用 Point 单位由 Windows 自动按 DPI 缩放，所有像素坐标与控件尺寸按此比例同步放大。
    /// </summary>
    internal static class UiScale
    {
        public static float Factor { get; private set; }

        static UiScale()
        {
            Factor = QuerySystemDpiScale();
        }

        public static float QuerySystemDpiScale()
        {
            try
            {
                using (var g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    float s = g.DpiX / 96f;
                    return s < 1f ? 1f : (s > 3f ? 3f : s);
                }
            }
            catch
            {
                return 1f;
            }
        }

        public static void OverrideForTest(float scale)
        {
            Factor = scale < 1f ? 1f : scale;
        }

        public static int Px(int px) { return (int)Math.Round(px * Factor); }
        public static float Pxf(float px) { return px * Factor; }
    }

    internal enum ButtonGlyph { None, Minimize, Close }

    internal class RoundedButton : Control
    {
        private static readonly Font SharedBadgeFont = new Font("Consolas", 8.5F, FontStyle.Bold);

        public Color NormalColor { get; set; }
        public Color HoverColor { get; set; }
        public Color PressedColor { get; set; }
        public Color BorderLineColor { get; set; }
        public int CornerRadius { get; set; }
        public string KeyBadge { get; set; }
        public Color DotColor { get; set; }
        public bool ShowDot { get; set; }
        public ButtonGlyph Glyph { get; set; }

        private bool _hover;
        private bool _pressed;

        public RoundedButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            ForeColor = Color.White;
            Cursor = Cursors.Hand;
            CornerRadius = 10;
            NormalColor = Color.FromArgb(34, 40, 56);
            HoverColor = Color.FromArgb(44, 52, 72);
            PressedColor = Color.FromArgb(26, 31, 44);
            BorderLineColor = Color.Transparent;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Color fill = !Enabled ? Color.FromArgb(30, 35, 46)
                : (_pressed ? PressedColor : (_hover ? HoverColor : NormalColor));

            float r = UiScale.Pxf(CornerRadius);
            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = CreateRoundRect(rect, r))
            using (var brush = new SolidBrush(fill))
            {
                g.FillPath(brush, path);
                if (BorderLineColor != Color.Transparent)
                {
                    using (var pen = new Pen(BorderLineColor, 1f)) g.DrawPath(pen, path);
                }
            }

            if (Glyph != ButtonGlyph.None)
            {
                Color iconColor = _hover ? Color.White : ForeColor;
                float cx = Width / 2f;
                float cy = Height / 2f;
                float lineW = Math.Max(1.4f, UiScale.Pxf(1.5f));
                using (var pen = new Pen(iconColor, lineW))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    if (Glyph == ButtonGlyph.Minimize)
                    {
                        float half = UiScale.Pxf(5f);
                        g.DrawLine(pen, cx - half, cy, cx + half, cy);
                    }
                    else if (Glyph == ButtonGlyph.Close)
                    {
                        float half = UiScale.Pxf(4f);
                        g.DrawLine(pen, cx - half, cy - half, cx + half, cy + half);
                        g.DrawLine(pen, cx + half, cy - half, cx - half, cy + half);
                    }
                }
                return;
            }

            int rightReserve = UiScale.Px(12);
            if (!string.IsNullOrEmpty(KeyBadge))
            {
                var bSize = TextRenderer.MeasureText(KeyBadge, SharedBadgeFont);
                int bw = Math.Max(UiScale.Px(30), bSize.Width + UiScale.Px(6));
                int bh = UiScale.Px(22);
                int bx = Width - bw - UiScale.Px(12);
                int by = (Height - bh) / 2;

                using (var bp = CreateRoundRect(new RectangleF(bx, by, bw, bh), UiScale.Pxf(6f)))
                using (var bb = new SolidBrush(Color.FromArgb(52, 0, 0, 0)))
                using (var pen = new Pen(Color.FromArgb(72, 255, 255, 255), 1f))
                {
                    g.FillPath(bb, bp);
                    g.DrawPath(pen, bp);
                }
                TextRenderer.DrawText(g, KeyBadge, SharedBadgeFont, new Rectangle(bx, by, bw, bh),
                    Color.FromArgb(236, 241, 250), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                rightReserve = bw + UiScale.Px(18);
            }

            int leftPad = UiScale.Px(14);
            if (ShowDot)
            {
                int dotD = UiScale.Px(7);
                using (var db = new SolidBrush(DotColor))
                {
                    g.FillEllipse(db, UiScale.Px(12), (Height - dotD) / 2, dotD, dotD);
                }
                leftPad = UiScale.Px(25);
            }

            var textRect = string.IsNullOrEmpty(KeyBadge)
                ? new Rectangle(ShowDot ? leftPad : UiScale.Px(2), 0, Width - (ShowDot ? leftPad + UiScale.Px(4) : UiScale.Px(4)), Height)
                : new Rectangle(leftPad, 0, Width - leftPad - rightReserve, Height);

            var flags = string.IsNullOrEmpty(KeyBadge) && !ShowDot
                ? (TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis)
                : (TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);

            Color txtColor = Enabled ? ForeColor : Color.FromArgb(100, 110, 130);
            TextRenderer.DrawText(g, Text, Font, textRect, txtColor, flags);
        }

        public static GraphicsPath CreateRoundRect(RectangleF r, float radius)
        {
            float d = radius * 2f;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal class ToggleSwitch : Control
    {
        private bool _checked;
        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked == value) return;
                _checked = value;
                Invalidate();
                var h = CheckedChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        public Color OnColor { get; set; }
        public Color OffColor { get; set; }
        public event EventHandler CheckedChanged;

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            Size = new Size(UiScale.Px(36), UiScale.Px(20));
            Cursor = Cursors.Hand;
            BackColor = Color.Transparent;
            OnColor = Color.FromArgb(16, 185, 129);
            OffColor = Color.FromArgb(52, 60, 78);
        }

        protected override void OnClick(EventArgs e)
        {
            if (!Enabled) return;
            Checked = !Checked;
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color bg = !Enabled ? Color.FromArgb(36, 42, 56) : (_checked ? OnColor : OffColor);
            using (var path = RoundedButton.CreateRoundRect(rect, (Height - 2) / 2f))
            using (var br = new SolidBrush(bg))
            {
                g.FillPath(br, path);
            }

            float margin = UiScale.Pxf(3f);
            float knobSize = Height - margin * 2f;
            float kx = _checked ? (Width - knobSize - margin - 0.5f) : (margin + 0.5f);
            using (var kb = new SolidBrush(Enabled ? Color.White : Color.FromArgb(115, 125, 145)))
            {
                g.FillEllipse(kb, kx, margin, knobSize, knobSize);
            }
        }
    }

    /// <summary>
    /// 极简现代深色细轨滑条（零第三方依赖，用于设置面板数字振动百分比调节）。
    /// </summary>
    internal class FlatSlider : Control
    {
        private int _min = 50;
        private int _max = 100;
        private int _value = 80;
        private bool _dragging;

        public int Minimum { get { return _min; } set { _min = value; Invalidate(); } }
        public int Maximum { get { return _max; } set { _max = value; Invalidate(); } }
        public Color ActiveColor { get; set; }
        public Color TrackColor { get; set; }

        public int Value
        {
            get { return _value; }
            set
            {
                int clamped = value < _min ? _min : (value > _max ? _max : value);
                if (_value == clamped) return;
                _value = clamped;
                Invalidate();
                var h = ValueChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        public event EventHandler ValueChanged;
        public event EventHandler ValueCommitted;

        public FlatSlider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            ActiveColor = Color.FromArgb(16, 185, 129);
            TrackColor = Color.FromArgb(46, 54, 72);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (Enabled && e.Button == MouseButtons.Left)
            {
                _dragging = true;
                UpdateFromX(e.X);
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging && Enabled) UpdateFromX(e.X);
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_dragging)
            {
                _dragging = false;
                var h = ValueCommitted;
                if (h != null) h(this, EventArgs.Empty);
            }
            base.OnMouseUp(e);
        }

        private void UpdateFromX(int x)
        {
            float pad = UiScale.Pxf(7f);
            float usable = Math.Max(1f, Width - pad * 2f);
            float ratio = (x - pad) / usable;
            if (ratio < 0f) ratio = 0f;
            if (ratio > 1f) ratio = 1f;
            Value = _min + (int)Math.Round(ratio * (_max - _min));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float pad = UiScale.Pxf(7f);
            float trackH = Math.Max(3f, UiScale.Pxf(4f));
            float cy = Height / 2f;
            float usable = Math.Max(1f, Width - pad * 2f);
            float ratio = (_max > _min) ? (float)(_value - _min) / (_max - _min) : 0f;
            float fillW = usable * ratio;

            using (var tp = RoundedButton.CreateRoundRect(new RectangleF(pad, cy - trackH / 2f, usable, trackH), trackH / 2f))
            using (var tb = new SolidBrush(TrackColor))
            {
                g.FillPath(tb, tp);
            }

            if (fillW > 1f)
            {
                Color fillCol = Enabled ? ActiveColor : Color.FromArgb(66, 74, 92);
                using (var fp = RoundedButton.CreateRoundRect(new RectangleF(pad, cy - trackH / 2f, Math.Max(trackH, fillW), trackH), trackH / 2f))
                using (var fb = new SolidBrush(fillCol))
                {
                    g.FillPath(fb, fp);
                }
            }

            float knobD = UiScale.Pxf(12f);
            float kx = pad + fillW - knobD / 2f;
            float ky = cy - knobD / 2f;
            using (var kb = new SolidBrush(Enabled ? Color.White : Color.FromArgb(118, 128, 146)))
            using (var kp = new Pen(Enabled ? ActiveColor : TrackColor, 1.2f))
            {
                g.FillEllipse(kb, kx, ky, knobD, knobD);
                g.DrawEllipse(kp, kx, ky, knobD, knobD);
            }
        }
    }

    /// <summary>
    /// 轻量极简深色菜单主题渲染器（零常驻开销，统一托盘、快速方案与多屏选择菜单质感）。
    /// </summary>
    internal sealed class DarkMenuColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Color.FromArgb(20, 24, 34); } }
        public override Color MenuBorder { get { return Color.FromArgb(46, 56, 78); } }
        public override Color MenuItemBorder { get { return Color.FromArgb(52, 66, 94); } }
        public override Color MenuItemSelected { get { return Color.FromArgb(35, 45, 66); } }
        public override Color ImageMarginGradientBegin { get { return Color.FromArgb(20, 24, 34); } }
        public override Color ImageMarginGradientMiddle { get { return Color.FromArgb(20, 24, 34); } }
        public override Color ImageMarginGradientEnd { get { return Color.FromArgb(20, 24, 34); } }
        public override Color SeparatorDark { get { return Color.FromArgb(38, 46, 64); } }
        public override Color SeparatorLight { get { return Color.FromArgb(38, 46, 64); } }
    }

    internal sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkMenuColorTable())
        {
            RoundedEdges = false;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Color.FromArgb(236, 241, 250) : Color.FromArgb(110, 122, 144);
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = e.Item.Enabled ? Color.FromArgb(164, 178, 200) : Color.FromArgb(90, 100, 120);
            base.OnRenderArrow(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int d = UiScale.Px(7);
            int x = e.ImageRectangle.X + (e.ImageRectangle.Width - d) / 2;
            int y = e.ImageRectangle.Y + (e.ImageRectangle.Height - d) / 2;
            using (var br = new SolidBrush(Color.FromArgb(16, 185, 129)))
            {
                g.FillEllipse(br, x, y, d, d);
            }
        }
    }

    public class MainForm : Form
    {
        private static readonly Color BgWindow = Color.FromArgb(13, 15, 21);
        private static readonly Color BgCard = Color.FromArgb(20, 24, 33);
        private static readonly Color BgInput = Color.FromArgb(28, 34, 46);
        private static readonly Color BorderSubtle = Color.FromArgb(38, 46, 64);
        private static readonly Color DividerLine = Color.FromArgb(31, 38, 54);

        private static readonly Color AccentRed = Color.FromArgb(239, 68, 86);
        private static readonly Color AccentRedHover = Color.FromArgb(250, 86, 104);
        private static readonly Color AccentBlue = Color.FromArgb(59, 130, 246);
        private static readonly Color AccentBlueHover = Color.FromArgb(78, 144, 250);
        private static readonly Color AccentPurple = Color.FromArgb(124, 58, 237);
        private static readonly Color AccentPurpleHover = Color.FromArgb(140, 80, 245);
        private static readonly Color AccentGreen = Color.FromArgb(16, 185, 129);
        private static readonly Color AccentAmber = Color.FromArgb(245, 158, 11);

        private static readonly Color TextPrimary = Color.FromArgb(241, 245, 249);
        private static readonly Color TextSecondary = Color.FromArgb(148, 163, 184);
        private static readonly Color TextDim = Color.FromArgb(96, 110, 132);

        private const int BaseW = 360;
        private const int BaseCompactH = 302;
        private const int BaseSettingsSingleH = 310;
        private const int BaseDisplayRowExtraH = 36;

        private static readonly Font FontPill = new Font("Consolas", 8.5F, FontStyle.Bold);
        private static readonly Font FontBadge = new Font("Consolas", 7.4F, FontStyle.Bold);
        private static readonly Font FontSmall = new Font("Microsoft YaHei UI", 8.2F);
        private static readonly Font FontSmallBold = new Font("Microsoft YaHei UI", 8.2F, FontStyle.Bold);
        private static readonly Font FontArrow = new Font("Segoe UI", 9.5F, FontStyle.Bold);

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool ChangeWindowMessageFilterEx(IntPtr hWnd, uint msg, uint action, IntPtr pChangeFilterStruct);
        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateRoundRectRgn(int nLeftRect, int nTopRect, int nRightRect, int nBottomRect, int nWidthEllipse, int nHeightEllipse);
        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);
        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")]
        private static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);

        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HTCAPTION = 0x2;
        private const uint MSGFLT_ALLOW = 1;

        private readonly bool _startMinimized;
        private readonly bool _launchedWithGame;
        private readonly string _launchTargetPath;
        private string _customGameRoot;
        private bool _allowInitialShow;
        private bool _silentBootHandled;
        private AppConfig _config;
        private HotkeyManager _hotkeyManager;
        private NotifyIcon _trayIcon;
        private ToolStripMenuItem _trayPresetsMenu;
        private ToolTip _toolTip;
        private System.Windows.Forms.Timer _pollTimer;
        private System.Windows.Forms.Timer _logTimer;
        private System.Windows.Forms.Timer _trimTimer;
        private System.Windows.Forms.Timer _toastTimer;
        private CancellationTokenSource _launchCts;
        private CancellationTokenSource _flowCts;
        private readonly GameLogWatcher _logWatcher = new GameLogWatcher();
        private GameFlowState _currentFlow = GameFlowState.None;
        private int _lastSwitchTick;
        private readonly int _startTick = Environment.TickCount;
        private bool _hasSeenLauncherOrGame;
        private int _suiteAbsentCount;

        private bool _valorantRunning;
        private bool _isInStretchedSession;
        private bool _vibranceActive;
        private bool _settingsOpen;
        private bool _settingsBuilt;
        private bool _settingsHasMultiDisplayRow;
        private bool _forceExit;
        private bool _suppressAutoStartEvent;
        private bool _suppressDisplayComboEvent;
        private int _externalScanSeq;

        private List<MonitorDeviceInfo> _pnpMonitors = new List<MonitorDeviceInfo>();
        private List<DisplayTargetInfo> _displays = new List<DisplayTargetInfo>();
        private List<string> _iniFiles = new List<string>();
        private bool _iniAllLocked;
        private DisplayModeInfo _currentDisplay;

        private static readonly DarkMenuRenderer SharedMenuRenderer = new DarkMenuRenderer();

        // 主卡片控件
        private Panel _pnlStepBar;
        private RoundedButton _btnQuickPresets;
        private RoundedButton _btnMainAction;
        private RoundedButton _btnRestore;
        private RoundedButton _btnLockIni;
        private ToggleSwitch _swAutoGame;
        private RoundedButton _btnMonitorChip;
        private RoundedButton _btnSettingsChip;
        private Label _lblToast;

        // 折叠设置控件（懒加载）
        private Panel _pnlSettings;
        private ComboBox _cmbDisplay;
        private RoundedButton _btnBindLauncher;
        private RoundedButton _btnModeDual;
        private RoundedButton _btnMode882;
        private ComboBox _cmbBridgeRes;
        private ComboBox _cmbStretchRes;
        private HotkeyTextBox _txtHkMain;
        private HotkeyTextBox _txtHkRestore;
        private ToggleSwitch _swSound;
        private ToggleSwitch _swAutoStart;
        private ToggleSwitch _swAutoExit;
        private ToggleSwitch _swAutoInGame;
        private ToggleSwitch _swVibrance;
        private FlatSlider _sldVibrance;
        private Label _lblVibranceVal;

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000;
                return cp;
            }
        }

        private static int S(int px) { return UiScale.Px(px); }

        private string GetActiveDisplayDevice()
        {
            return DisplayManager.ResolveValidDeviceName(_config != null ? _config.TargetDisplayDevice : null);
        }

        private int GetExpandedFormHeight()
        {
            int settingsH = BaseSettingsSingleH + (_settingsHasMultiDisplayRow ? BaseDisplayRowExtraH : 0);
            return BaseCompactH + settingsH + 16;
        }

        public MainForm(bool startMinimized = false, string launchTargetPath = null)
        {
            _startMinimized = startMinimized;
            _launchTargetPath = launchTargetPath;
            _launchedWithGame = !string.IsNullOrWhiteSpace(launchTargetPath);
            _allowInitialShow = !startMinimized;

            _customGameRoot = LauncherBinder.ResolveCustomGameRoot(launchTargetPath);
            _logWatcher.SetCustomGameRoot(_customGameRoot);

            _currentDisplay = DisplayManager.GetCurrentMode();
            _config = AppConfig.LoadOrCreateDefault(_currentDisplay);
            string activeDev = GetActiveDisplayDevice();
            if (activeDev != null)
            {
                _currentDisplay = DisplayManager.GetCurrentMode(activeDev) ?? _currentDisplay;
            }

            InitializeWindow();
            BuildUi();
            InitializeTray();

            _hotkeyManager = new HotkeyManager();
            _hotkeyManager.HotkeyPressed += HandleHotkey;
            ApplyHotkeys(false);

            UpdateDisplayUiOnly();

            SystemEvents.SessionEnding += SystemEvents_SessionEnding;
            SystemEvents.DisplaySettingsChanged += SystemEvents_DisplaySettingsChanged;
            SystemEvents.PowerModeChanged += SystemEvents_PowerModeChanged;

            _pollTimer = new System.Windows.Forms.Timer { Interval = 2800 };
            _pollTimer.Tick += PollTimer_Tick;
            UpdatePollTimerState();

            _logTimer = new System.Windows.Forms.Timer { Interval = 650 };
            _logTimer.Tick += LogTimer_Tick;

            _trimTimer = new System.Windows.Forms.Timer { Interval = 3000 };
            _trimTimer.Tick += (s, e) =>
            {
                _trimTimer.Stop();
                if (!Visible) TrimMemoryWorkingSet();
            };

            _toastTimer = new System.Windows.Forms.Timer { Interval = 3200 };
            _toastTimer.Tick += (s, e) =>
            {
                _toastTimer.Stop();
                if (_lblToast != null) _lblToast.Text = "";
            };
        }

        private void UpdatePollTimerState()
        {
            if (_pollTimer == null) return;
            bool needWatch = _config.AutoOnGameStart || _config.AutoRestoreOnGameExit ||
                             _config.AutoExitWithLauncher || _config.AutoInGameSwitch || _config.AutoVibrance;
            if (needWatch && !_pollTimer.Enabled) _pollTimer.Start();
            else if (!needWatch && _pollTimer.Enabled) _pollTimer.Stop();
            UpdateLogTimerState();
        }

        private void UpdateLogTimerState()
        {
            if (_logTimer == null) return;
            bool needLog = _valorantRunning && _config.AutoInGameSwitch && !IsSingle882Mode();
            if (needLog && !_logTimer.Enabled)
            {
                // 启动监听时顺便嗅探日志尾部 8KB，支持游戏已进局中途打开软件也能精确显示与同步状态
                _logWatcher.AttachLatest(true, true);
                if (_logWatcher.LastKnownState != GameFlowState.None)
                {
                    _currentFlow = _logWatcher.LastKnownState;
                    if (Visible) Invalidate();
                }
                _logTimer.Start();
            }
            else if (!needLog && _logTimer.Enabled)
            {
                _logTimer.Stop();
            }
        }

        private void InitializeWindow()
        {
            Text = "ValoStretch";
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(S(BaseW), S(BaseCompactH));
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgWindow;
            ForeColor = TextPrimary;
            Font = new Font("Microsoft YaHei UI", 9F);
            DoubleBuffered = true;
            if (_startMinimized) ShowInTaskbar = false;
            Icon = LoadAppIcon();
            if (!_startMinimized) ApplyWindowRegion();
        }

        private void ApplyWindowRegion()
        {
            int arc = S(22);
            IntPtr hRgn = CreateRoundRectRgn(0, 0, Width + 1, Height + 1, arc, arc);
            try
            {
                Region old = Region;
                Region = Region.FromHrgn(hRgn);
                if (old != null) old.Dispose();
            }
            finally
            {
                DeleteObject(hRgn);
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_allowInitialShow && Width > 0 && Height > 0) ApplyWindowRegion();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            // 窗口外框微描边
            using (var path = RoundedButton.CreateRoundRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), UiScale.Pxf(11f)))
            using (var pen = new Pen(BorderSubtle, 1f))
            {
                g.DrawPath(pen, path);
            }

            // 精致版本胶囊徽章（v4.1）
            var verRect = new RectangleF(S(112), S(15), S(36), S(17));
            using (var vp = RoundedButton.CreateRoundRect(verRect, UiScale.Pxf(5f)))
            using (var vb = new SolidBrush(Color.FromArgb(24, 30, 44)))
            using (var vpen = new Pen(BorderSubtle, 1f))
            {
                g.FillPath(vb, vp);
                g.DrawPath(vpen, vp);
            }
            TextRenderer.DrawText(g, "v4.1", FontBadge, Rectangle.Round(verRect),
                TextSecondary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            // 分辨率状态胶囊
            string resText = _currentDisplay != null
                ? string.Format("{0}×{1} · {2}Hz", _currentDisplay.Width, _currentDisplay.Height, _currentDisplay.RefreshRate)
                : "--";

            bool at882 = IsAtMode(_config.BridgeWidth, _config.BridgeHeight);
            bool at960 = IsAtMode(_config.StretchWidth, _config.StretchHeight);
            Color dotColor = at960 ? AccentRed : (at882 ? AccentAmber : AccentGreen);

            var sz = TextRenderer.MeasureText(resText, FontPill);
            int pw = sz.Width + S(24);
            int ph = S(24);
            int px = S(20);
            int py = S(45);

            using (var pp = RoundedButton.CreateRoundRect(new RectangleF(px, py, pw, ph), ph / 2f))
            using (var pb = new SolidBrush(BgCard))
            using (var ppen = new Pen(BorderSubtle, 1f))
            {
                g.FillPath(pb, pp);
                g.DrawPath(ppen, pp);
            }
            int dotD = S(7);
            using (var db = new SolidBrush(dotColor))
            {
                g.FillEllipse(db, px + S(9), py + (ph - dotD) / 2, dotD, dotD);
            }
            TextRenderer.DrawText(g, resText, FontPill, new Rectangle(px + S(19), py, pw - S(21), ph),
                TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            string gameLabel = !_valorantRunning ? "○ 待机"
                : (_currentFlow == GameFlowState.InGame ? "● 局内"
                : (_currentFlow == GameFlowState.MainMenu ? "● 大厅" : "● 游戏中"));
            if (_vibranceActive)
            {
                gameLabel += " · " + _config.VibranceInGame + "%";
            }
            Color gameColor = _valorantRunning ? AccentGreen : TextDim;
            TextRenderer.DrawText(g, gameLabel, FontSmall,
                new Rectangle(px + pw + S(8), py, Width - (px + pw + S(28)), ph),
                gameColor, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && e.Y < S(44))
            {
                ReleaseCapture();
                SendMessage(Handle, WM_NCLBUTTONDOWN, HTCAPTION, 0);
            }
            base.OnMouseDown(e);
        }

        protected override void SetVisibleCore(bool value)
        {
            if (!_allowInitialShow && value)
            {
                if (!IsHandleCreated) CreateHandle();
                base.SetVisibleCore(false);
                if (!_silentBootHandled)
                {
                    _silentBootHandled = true;
                    BeginInvoke(new Action(() =>
                    {
                        if (_launchedWithGame && _trayIcon != null)
                        {
                            _trayIcon.ShowBalloonTip(1400, "ValoStretch",
                                string.Format("已就绪 · {0} 切换 / {1} 恢复", _config.HotkeyOneClick, _config.HotkeyRestore),
                                ToolTipIcon.None);
                        }
                        TrimMemoryWorkingSet();
                    }));
                }
                return;
            }
            base.SetVisibleCore(value);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            RefreshExternalStatesAsync();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { ChangeWindowMessageFilterEx(Handle, (uint)Program.WM_SHOW_EXISTING_INSTANCE, MSGFLT_ALLOW, IntPtr.Zero); } catch { }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Program.WM_SHOW_EXISTING_INSTANCE)
            {
                ShowFromTray();
                return;
            }
            base.WndProc(ref m);
        }

        private void BuildUi()
        {
            int pad = S(20);
            int w = ClientSize.Width - pad * 2;

            var lblBrand = new Label
            {
                Text = "ValoStretch",
                Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                ForeColor = TextPrimary,
                AutoSize = true,
                Location = new Point(pad, S(13)),
                BackColor = Color.Transparent
            };
            lblBrand.MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) { ReleaseCapture(); SendMessage(Handle, WM_NCLBUTTONDOWN, HTCAPTION, 0); } };
            Controls.Add(lblBrand);

            var btnMin = new RoundedButton
            {
                Glyph = ButtonGlyph.Minimize,
                Location = new Point(ClientSize.Width - S(76), S(10)),
                Size = new Size(S(28), S(26)),
                CornerRadius = 7,
                NormalColor = Color.Transparent,
                HoverColor = BgInput,
                PressedColor = BgCard,
                ForeColor = TextSecondary
            };
            btnMin.Click += (s, e) => HideToTray(false);
            Controls.Add(btnMin);

            var btnClose = new RoundedButton
            {
                Glyph = ButtonGlyph.Close,
                Location = new Point(ClientSize.Width - S(44), S(10)),
                Size = new Size(S(28), S(26)),
                CornerRadius = 7,
                NormalColor = Color.Transparent,
                HoverColor = Color.FromArgb(190, 42, 58),
                PressedColor = AccentRed,
                ForeColor = TextSecondary
            };
            btnClose.Click += (s, e) => Close();
            Controls.Add(btnClose);

            int presetBtnW = S(58);
            int stepGap = S(6);
            _pnlStepBar = new Panel
            {
                Location = new Point(pad, S(78)),
                Size = new Size(w - presetBtnW - stepGap, S(30)),
                BackColor = Color.Transparent,
                Cursor = Cursors.Hand
            };
            _pnlStepBar.Paint += PnlStepBar_Paint;
            _pnlStepBar.Click += (s, e) => ShowQuickPresetsMenu(_pnlStepBar);
            Controls.Add(_pnlStepBar);

            _btnQuickPresets = new RoundedButton
            {
                Text = "方案 ▾",
                Font = FontSmall,
                Location = new Point(pad + w - presetBtnW, S(78)),
                Size = new Size(presetBtnW, S(29)),
                CornerRadius = 8,
                NormalColor = BgCard,
                HoverColor = BgInput,
                PressedColor = BgWindow,
                BorderLineColor = BorderSubtle,
                ForeColor = TextSecondary
            };
            _btnQuickPresets.Click += (s, e) => ShowQuickPresetsMenu(_btnQuickPresets);
            Controls.Add(_btnQuickPresets);

            _btnMainAction = new RoundedButton
            {
                Text = "切至 1280×882",
                KeyBadge = _config.HotkeyOneClick,
                Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold),
                Location = new Point(pad, S(118)),
                Size = new Size(w, S(50)),
                CornerRadius = 12,
                NormalColor = AccentBlue,
                HoverColor = AccentBlueHover,
                PressedColor = Color.FromArgb(40, 102, 210)
            };
            _btnMainAction.Click += (s, e) => TriggerSmartToggle();
            Controls.Add(_btnMainAction);

            int gap = S(10);
            int halfW = (w - gap) / 2;

            _btnRestore = new RoundedButton
            {
                Text = "恢复桌面",
                KeyBadge = _config.HotkeyRestore,
                Font = new Font("Microsoft YaHei UI", 9F),
                Location = new Point(pad, S(178)),
                Size = new Size(halfW, S(38)),
                CornerRadius = 10,
                NormalColor = BgCard,
                HoverColor = BgInput,
                PressedColor = BgWindow,
                BorderLineColor = BorderSubtle,
                ForeColor = TextPrimary
            };
            _btnRestore.Click += (s, e) => RestoreNative(false);
            Controls.Add(_btnRestore);

            _btnLockIni = new RoundedButton
            {
                Text = "锁定配置",
                ShowDot = true,
                DotColor = AccentAmber,
                Font = new Font("Microsoft YaHei UI", 9F),
                Location = new Point(pad + halfW + gap, S(178)),
                Size = new Size(halfW, S(38)),
                CornerRadius = 10,
                NormalColor = BgCard,
                HoverColor = BgInput,
                PressedColor = BgWindow,
                BorderLineColor = BorderSubtle,
                ForeColor = TextPrimary
            };
            _btnLockIni.Click += (s, e) => OnLockIniClicked();
            Controls.Add(_btnLockIni);

            var pnlFoot = new Panel
            {
                Location = new Point(pad, S(226)),
                Size = new Size(w, S(42)),
                BackColor = Color.Transparent
            };
            pnlFoot.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = RoundedButton.CreateRoundRect(new RectangleF(0.5f, 0.5f, pnlFoot.Width - 1.5f, pnlFoot.Height - 1.5f), UiScale.Pxf(10f)))
                using (var br = new SolidBrush(BgCard))
                using (var pen = new Pen(BorderSubtle, 1f))
                {
                    e.Graphics.FillPath(br, path);
                    e.Graphics.DrawPath(pen, path);
                }
            };
            Controls.Add(pnlFoot);

            _swAutoGame = new ToggleSwitch { Location = new Point(S(12), S(11)), Checked = _config.AutoOnGameStart };
            _swAutoGame.CheckedChanged += (s, e) =>
            {
                _config.AutoOnGameStart = _swAutoGame.Checked;
                _config.AutoRestoreOnGameExit = _swAutoGame.Checked;
                _config.Save();
                UpdatePollTimerState();
                ShowToast(_swAutoGame.Checked ? "已开启自动联动" : "已关闭自动联动");
            };
            pnlFoot.Controls.Add(_swAutoGame);

            pnlFoot.Controls.Add(new Label
            {
                Text = "自动联动",
                ForeColor = TextSecondary,
                Font = FontSmall,
                AutoSize = true,
                Location = new Point(S(54), S(13)),
                BackColor = Color.Transparent
            });

            int setW = S(64);
            int monW = S(92);
            int rightEdge = pnlFoot.Width - S(8);

            _btnSettingsChip = new RoundedButton
            {
                Text = "设置 ▾",
                Font = FontSmall,
                Location = new Point(rightEdge - setW, S(7)),
                Size = new Size(setW, S(28)),
                CornerRadius = 8,
                NormalColor = BgInput,
                HoverColor = Color.FromArgb(42, 50, 68),
                PressedColor = BgWindow,
                ForeColor = TextSecondary
            };
            _btnSettingsChip.Click += (s, e) => ToggleSettingsPanel();
            pnlFoot.Controls.Add(_btnSettingsChip);

            _btnMonitorChip = new RoundedButton
            {
                Text = "监视器",
                ShowDot = true,
                DotColor = AccentGreen,
                Font = FontSmall,
                Location = new Point(rightEdge - setW - S(6) - monW, S(7)),
                Size = new Size(monW, S(28)),
                CornerRadius = 8,
                NormalColor = BgInput,
                HoverColor = Color.FromArgb(42, 50, 68),
                PressedColor = BgWindow,
                ForeColor = TextPrimary
            };
            _btnMonitorChip.Click += (s, e) => OnMonitorChipClicked();
            pnlFoot.Controls.Add(_btnMonitorChip);

            _toolTip = new ToolTip { InitialDelay = 300 };
            _toolTip.SetToolTip(_btnQuickPresets, "一键切换 1080P / 2K / 4K / 经典拉伸方案");
            _toolTip.SetToolTip(_pnlStepBar, "点击切换快速拉伸方案");
            _toolTip.SetToolTip(_btnMonitorChip, "即插即用监视器：单屏直接切换，双屏弹出列表选择主/副屏");
            _toolTip.SetToolTip(_btnLockIni, "将游戏配置锁定为全屏窗口 + 填充 + 只读");
            _toolTip.SetToolTip(_swAutoGame, "游戏启动自动切引导分辨率，退出自动恢复桌面");

            _lblToast = new Label
            {
                Text = "",
                Font = new Font("Microsoft YaHei UI", 8F),
                ForeColor = TextDim,
                Location = new Point(pad, S(274)),
                Size = new Size(w, S(20)),
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.Transparent
            };
            Controls.Add(_lblToast);
            // 设置面板采用懒加载：平时不展开时完全不创建子控件句柄，也不加载任何显卡色彩 DLL
        }

        private void EnsureSettingsPanelBuilt()
        {
            if (_settingsBuilt) return;
            _settingsBuilt = true;

            _displays = DisplayManager.GetAllDisplays();
            _settingsHasMultiDisplayRow = (_displays.Count > 1);

            int pad = S(20);
            int w = ClientSize.Width - pad * 2;
            int panelH = BaseSettingsSingleH + (_settingsHasMultiDisplayRow ? BaseDisplayRowExtraH : 0);

            _pnlSettings = new Panel
            {
                Location = new Point(pad, S(BaseCompactH)),
                Size = new Size(w, S(panelH)),
                BackColor = Color.Transparent,
                Visible = false
            };
            int dividerY = S(162 + (_settingsHasMultiDisplayRow ? BaseDisplayRowExtraH : 0));
            _pnlSettings.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = RoundedButton.CreateRoundRect(new RectangleF(0.5f, 0.5f, _pnlSettings.Width - 1.5f, _pnlSettings.Height - 1.5f), UiScale.Pxf(10f)))
                using (var br = new SolidBrush(BgCard))
                using (var pen = new Pen(BorderSubtle, 1f))
                {
                    e.Graphics.FillPath(br, path);
                    e.Graphics.DrawPath(pen, path);
                }
                using (var dpen = new Pen(DividerLine, 1f))
                {
                    e.Graphics.DrawLine(dpen, S(12), dividerY, _pnlSettings.Width - S(12), dividerY);
                }
            };
            Controls.Add(_pnlSettings);
            BuildSettingsPanel(_pnlSettings);
        }

        private void BuildSettingsPanel(Panel p)
        {
            int pad = S(12);
            int innerW = p.Width - pad * 2;
            int segGap = S(8);
            int segW = (innerW - segGap) / 2;
            int extraY = _settingsHasMultiDisplayRow ? BaseDisplayRowExtraH : 0;

            // 可选行0（仅多屏时显示）：作用屏幕
            if (_settingsHasMultiDisplayRow)
            {
                p.Controls.Add(new Label
                {
                    Text = "屏幕",
                    ForeColor = TextSecondary,
                    Font = FontSmall,
                    AutoSize = true,
                    Location = new Point(pad, S(16)),
                    BackColor = Color.Transparent
                });
                _cmbDisplay = new ComboBox
                {
                    Location = new Point(S(46), S(12)),
                    Size = new Size(p.Width - S(46) - pad, S(24)),
                    BackColor = BgInput,
                    ForeColor = TextPrimary,
                    FlatStyle = FlatStyle.Flat,
                    DropDownStyle = ComboBoxStyle.DropDownList
                };
                _cmbDisplay.SelectedIndexChanged += (s, e) => OnDisplayTargetChanged();
                p.Controls.Add(_cmbDisplay);
                PopulateDisplayDropdown();
            }

            // 行1：绑定启动器
            _btnBindLauncher = new RoundedButton
            {
                Text = "绑定启动器",
                ShowDot = true,
                DotColor = AccentAmber,
                Font = FontSmallBold,
                Location = new Point(pad, S(12 + extraY)),
                Size = new Size(innerW, S(32)),
                CornerRadius = 8,
                NormalColor = BgInput,
                HoverColor = Color.FromArgb(44, 52, 72),
                PressedColor = BgWindow,
                BorderLineColor = BorderSubtle,
                ForeColor = TextPrimary
            };
            _btnBindLauncher.Click += (s, e) => OnBindLauncherClicked();
            p.Controls.Add(_btnBindLauncher);

            // 行2：快速方案 + 模式切换
            _btnModeDual = new RoundedButton
            {
                Text = "快速方案 ▾",
                Font = FontSmallBold,
                Location = new Point(pad, S(52 + extraY)),
                Size = new Size(segW, S(30)),
                CornerRadius = 8
            };
            _btnModeDual.Click += (s, e) => ShowQuickPresetsMenu(_btnModeDual);
            p.Controls.Add(_btnModeDual);

            _btnMode882 = new RoundedButton
            {
                Text = "仅引导直切",
                Font = FontSmallBold,
                Location = new Point(pad + segW + segGap, S(52 + extraY)),
                Size = new Size(segW, S(30)),
                CornerRadius = 8
            };
            _btnMode882.Click += (s, e) => SetStretchMode(!IsSingle882Mode());
            p.Controls.Add(_btnMode882);

            // 行3：分辨率（展开加宽显示 Hz 与降刷，闭合简洁不截断）
            p.Controls.Add(new Label { Text = "引导", ForeColor = TextSecondary, Font = FontSmall, AutoSize = true, Location = new Point(pad, S(96 + extraY)), BackColor = Color.Transparent });
            _cmbBridgeRes = new ComboBox
            {
                Location = new Point(S(44), S(92 + extraY)),
                Size = new Size(S(108), S(24)),
                DropDownWidth = S(180),
                BackColor = BgInput,
                ForeColor = TextPrimary,
                FlatStyle = FlatStyle.Flat,
                DropDownStyle = ComboBoxStyle.DropDown
            };
            _cmbBridgeRes.SelectionChangeCommitted += (s, e) => OnResolutionComboPicked(_cmbBridgeRes, false);
            p.Controls.Add(_cmbBridgeRes);

            p.Controls.Add(new Label { Text = "目标", ForeColor = TextSecondary, Font = FontSmall, AutoSize = true, Location = new Point(S(160), S(96 + extraY)), BackColor = Color.Transparent });
            _cmbStretchRes = new ComboBox
            {
                Location = new Point(S(192), S(92 + extraY)),
                Size = new Size(p.Width - S(192) - pad, S(24)),
                DropDownWidth = S(180),
                BackColor = BgInput,
                ForeColor = TextPrimary,
                FlatStyle = FlatStyle.Flat,
                DropDownStyle = ComboBoxStyle.DropDown
            };
            _cmbStretchRes.SelectionChangeCommitted += (s, e) => OnResolutionComboPicked(_cmbStretchRes, true);
            p.Controls.Add(_cmbStretchRes);

            // 行4：热键 + 保存
            p.Controls.Add(new Label { Text = "切换", ForeColor = TextSecondary, Font = FontSmall, AutoSize = true, Location = new Point(pad, S(132 + extraY)), BackColor = Color.Transparent });
            _txtHkMain = new HotkeyTextBox
            {
                Text = _config.HotkeyOneClick,
                Location = new Point(S(44), S(128 + extraY)),
                Size = new Size(S(78), S(24)),
                BackColor = BgInput,
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle
            };
            p.Controls.Add(_txtHkMain);

            p.Controls.Add(new Label { Text = "恢复", ForeColor = TextSecondary, Font = FontSmall, AutoSize = true, Location = new Point(S(132), S(132 + extraY)), BackColor = Color.Transparent });
            _txtHkRestore = new HotkeyTextBox
            {
                Text = _config.HotkeyRestore,
                Location = new Point(S(164), S(128 + extraY)),
                Size = new Size(S(78), S(24)),
                BackColor = BgInput,
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle
            };
            p.Controls.Add(_txtHkRestore);

            var btnSaveHk = new RoundedButton
            {
                Text = "保存",
                Font = FontSmallBold,
                Location = new Point(S(252), S(127 + extraY)),
                Size = new Size(p.Width - S(252) - pad, S(26)),
                CornerRadius = 7,
                NormalColor = AccentGreen,
                HoverColor = Color.FromArgb(24, 206, 146),
                PressedColor = Color.FromArgb(12, 156, 108)
            };
            btnSaveHk.Click += (s, e) => SaveSettings();
            p.Controls.Add(btnSaveHk);

            // 行5：对局切换 + 自动退出
            int col2X = S(164);
            _swAutoInGame = new ToggleSwitch { Location = new Point(pad, S(172 + extraY)), Checked = _config.AutoInGameSwitch };
            _swAutoInGame.CheckedChanged += (s, e) =>
            {
                _config.AutoInGameSwitch = _swAutoInGame.Checked;
                _config.Save();
                UpdatePollTimerState();
                ShowToast(_swAutoInGame.Checked ? "已开启对局自动切换" : "已关闭对局自动切换");
            };
            p.Controls.Add(_swAutoInGame);
            var lblAutoInGame = new Label { Text = "对局切换", ForeColor = TextSecondary, Font = FontSmall, AutoSize = true, Location = new Point(S(54), S(174 + extraY)), BackColor = Color.Transparent };
            p.Controls.Add(lblAutoInGame);

            _swAutoExit = new ToggleSwitch { Location = new Point(col2X, S(172 + extraY)), Checked = _config.AutoExitWithLauncher };
            _swAutoExit.CheckedChanged += (s, e) =>
            {
                _config.AutoExitWithLauncher = _swAutoExit.Checked;
                _config.Save();
                UpdatePollTimerState();
                ShowToast(_swAutoExit.Checked ? "已开启自动退出" : "已关闭自动退出");
            };
            p.Controls.Add(_swAutoExit);
            var lblAutoExit = new Label { Text = "自动退出", ForeColor = TextSecondary, Font = FontSmall, AutoSize = true, Location = new Point(col2X + S(42), S(174 + extraY)), BackColor = Color.Transparent };
            p.Controls.Add(lblAutoExit);

            // 行6：提示音 + 开机自启
            _swSound = new ToggleSwitch { Location = new Point(pad, S(204 + extraY)), Checked = _config.PlaySoundFeedback };
            _swSound.CheckedChanged += (s, e) => { _config.PlaySoundFeedback = _swSound.Checked; _config.Save(); };
            p.Controls.Add(_swSound);
            p.Controls.Add(new Label { Text = "提示音", ForeColor = TextSecondary, Font = FontSmall, AutoSize = true, Location = new Point(S(54), S(206 + extraY)), BackColor = Color.Transparent });

            _swAutoStart = new ToggleSwitch { Location = new Point(col2X, S(204 + extraY)), Checked = AppConfig.IsAutoStartEnabled() };
            _swAutoStart.CheckedChanged += (s, e) =>
            {
                if (_suppressAutoStartEvent) return;
                bool desired = _swAutoStart.Checked;
                string err;
                if (!AppConfig.SetAutoStart(desired, out err))
                {
                    _suppressAutoStartEvent = true;
                    _swAutoStart.Checked = !desired;
                    _suppressAutoStartEvent = false;
                    ShowToast(err, true);
                }
                else
                {
                    ShowToast(desired ? "已开启开机自启" : "已关闭开机自启");
                }
            };
            p.Controls.Add(_swAutoStart);
            p.Controls.Add(new Label { Text = "开机自启", ForeColor = TextSecondary, Font = FontSmall, AutoSize = true, Location = new Point(col2X + S(42), S(206 + extraY)), BackColor = Color.Transparent });

            // 行7：鲜艳度（数字振动 / 饱和度）联动开关 + 极简自绘滑条（仅打开设置时按需探测显卡支持）
            var vibCap = VibranceManager.Probe(GetActiveDisplayDevice());
            _swVibrance = new ToggleSwitch
            {
                Location = new Point(pad, S(236 + extraY)),
                Checked = vibCap.Supported && _config.AutoVibrance,
                Enabled = vibCap.Supported
            };
            _swVibrance.CheckedChanged += (s, e) =>
            {
                _config.AutoVibrance = _swVibrance.Checked;
                _config.Save();
                UpdatePollTimerState();
                if (_sldVibrance != null) _sldVibrance.Enabled = _config.AutoVibrance;
                if (_config.AutoVibrance)
                {
                    if (_valorantRunning) ApplyInGameVibrance();
                    ShowToast(string.Format("鲜艳度联动已开启（局内 {0}% / 桌面 {1}%）", _config.VibranceInGame, _config.VibranceDesktop));
                }
                else
                {
                    RestoreDesktopVibrance();
                    ShowToast("已关闭鲜艳度联动");
                }
            };
            p.Controls.Add(_swVibrance);

            var lblVib = new Label
            {
                Text = "鲜艳度",
                ForeColor = vibCap.Supported ? TextSecondary : TextDim,
                Font = FontSmall,
                AutoSize = true,
                Location = new Point(S(54), S(238 + extraY)),
                BackColor = Color.Transparent
            };
            p.Controls.Add(lblVib);

            _sldVibrance = new FlatSlider
            {
                Location = new Point(S(100), S(235 + extraY)),
                Size = new Size(p.Width - S(152), S(22)),
                Minimum = 50,
                Maximum = 100,
                Value = _config.VibranceInGame,
                Enabled = vibCap.Supported && _config.AutoVibrance
            };
            _sldVibrance.ValueChanged += (s, e) =>
            {
                if (_lblVibranceVal != null) _lblVibranceVal.Text = _sldVibrance.Value + "%";
            };
            _sldVibrance.ValueCommitted += (s, e) =>
            {
                _config.VibranceInGame = _sldVibrance.Value;
                _config.Save();
                if (_config.AutoVibrance && _valorantRunning)
                {
                    ApplyInGameVibrance();
                }
                ShowToast("局内鲜艳度已设为 " + _config.VibranceInGame + "%");
            };
            p.Controls.Add(_sldVibrance);

            _lblVibranceVal = new Label
            {
                Text = vibCap.Supported ? (_config.VibranceInGame + "%") : "不支持",
                ForeColor = vibCap.Supported ? TextPrimary : TextDim,
                Font = vibCap.Supported ? FontPill : FontSmall,
                Location = new Point(p.Width - pad - S(42), S(236 + extraY)),
                Size = new Size(S(42), S(20)),
                TextAlign = ContentAlignment.MiddleRight,
                BackColor = Color.Transparent
            };
            p.Controls.Add(_lblVibranceVal);

            // 行8：还原游戏配置
            var btnRestoreBak = new RoundedButton
            {
                Text = "还原游戏配置",
                Font = FontSmall,
                Location = new Point(pad, S(270 + extraY)),
                Size = new Size(innerW, S(28)),
                CornerRadius = 7,
                NormalColor = BgInput,
                HoverColor = Color.FromArgb(44, 52, 72),
                PressedColor = BgWindow,
                ForeColor = TextSecondary
            };
            btnRestoreBak.Click += (s, e) => RestoreAllIniBackups();
            p.Controls.Add(btnRestoreBak);

            if (_toolTip != null)
            {
                _toolTip.SetToolTip(_swAutoInGame, "进对局自动切目标分辨率，回大厅自动切回引导分辨率");
                _toolTip.SetToolTip(lblAutoInGame, "进对局自动切目标分辨率，回大厅自动切回引导分辨率");
                _toolTip.SetToolTip(_swAutoExit, "关闭游戏与启动器后自动退出程序");
                _toolTip.SetToolTip(lblAutoExit, "关闭游戏与启动器后自动退出程序");
                string vibTip = vibCap.Supported
                    ? string.Format("进游戏自动拉高显卡数字振动 ({0})，退游自动恢复 {1}%，零延迟不碰游戏", vibCap.VendorLabel, _config.VibranceDesktop)
                    : "仅支持 NVIDIA / AMD 独立显卡驱动数字振动调节";
                _toolTip.SetToolTip(_swVibrance, vibTip);
                _toolTip.SetToolTip(lblVib, vibTip);
                _toolTip.SetToolTip(_sldVibrance, vibTip);
            }

            UpdateModeButtons();
        }

        private void PopulateDisplayDropdown()
        {
            if (_cmbDisplay == null) return;
            _suppressDisplayComboEvent = true;
            try
            {
                _cmbDisplay.Items.Clear();
                string activeDev = GetActiveDisplayDevice();
                int selectedIdx = 0;
                for (int i = 0; i < _displays.Count; i++)
                {
                    _cmbDisplay.Items.Add(_displays[i].DisplayLabel);
                    if (activeDev == null && _displays[i].IsPrimary) selectedIdx = i;
                    else if (activeDev != null && string.Equals(_displays[i].DeviceName, activeDev, StringComparison.OrdinalIgnoreCase))
                        selectedIdx = i;
                }
                if (_cmbDisplay.Items.Count > 0) _cmbDisplay.SelectedIndex = selectedIdx;
            }
            finally
            {
                _suppressDisplayComboEvent = false;
            }
        }

        private void OnDisplayTargetChanged()
        {
            if (_suppressDisplayComboEvent || _cmbDisplay == null) return;
            int idx = _cmbDisplay.SelectedIndex;
            if (idx < 0 || idx >= _displays.Count) return;

            var chosen = _displays[idx];
            _config.TargetDisplayDevice = chosen.IsPrimary ? "" : chosen.DeviceName;

            string dev = GetActiveDisplayDevice();
            var modes = DisplayManager.GetDistinctResolutions(dev);
            if (modes.Count > 0)
            {
                DisplayModeInfo bestNative = modes[0];
                long maxArea = (long)bestNative.Width * bestNative.Height;
                for (int i = 1; i < modes.Count; i++)
                {
                    long area = (long)modes[i].Width * modes[i].Height;
                    if (area > maxArea || (area == maxArea && modes[i].RefreshRate > bestNative.RefreshRate))
                    {
                        bestNative = modes[i];
                        maxArea = area;
                    }
                }
                _config.NativeWidth = bestNative.Width;
                _config.NativeHeight = bestNative.Height;
                _config.NativeHz = bestNative.RefreshRate;
            }

            _config.Save();
            RefreshAllStates(false);
            ShowToast("已切换目标屏幕：" + chosen.DisplayLabel);
        }

        private void PnlStepBar_Paint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            bool singleMode = IsSingle882Mode();
            bool at882 = IsAtMode(_config.BridgeWidth, _config.BridgeHeight);
            bool at960 = IsAtMode(_config.StretchWidth, _config.StretchHeight);

            int totalW = _pnlStepBar.Width;
            int arrowW = S(20);
            int boxW = (totalW - arrowW) / 2;
            int boxH = S(28);

            if (singleMode)
            {
                DrawStepBox(g, new RectangleF(0.5f, 0.5f, totalW - 1.5f, boxH),
                    string.Format("{0}×{1}", _config.StretchWidth, _config.StretchHeight), at882, AccentRed);
                return;
            }

            DrawStepBox(g, new RectangleF(0.5f, 0.5f, boxW, boxH),
                string.Format("{0}×{1}", _config.BridgeWidth, _config.BridgeHeight), at882, AccentAmber);

            TextRenderer.DrawText(g, "→", FontArrow, new Rectangle(boxW, 0, arrowW, boxH),
                at882 ? AccentRed : TextDim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            DrawStepBox(g, new RectangleF(boxW + arrowW, 0.5f, boxW - 1, boxH),
                string.Format("{0}×{1}", _config.StretchWidth, _config.StretchHeight), at960, AccentRed);
        }

        private static void DrawStepBox(Graphics g, RectangleF rect, string text, bool active, Color activeColor)
        {
            using (var path = RoundedButton.CreateRoundRect(rect, UiScale.Pxf(8f)))
            using (var br = new SolidBrush(active ? Color.FromArgb(30, activeColor) : BgCard))
            using (var pen = new Pen(active ? activeColor : BorderSubtle, 1f))
            {
                g.FillPath(br, path);
                g.DrawPath(pen, path);
            }
            TextRenderer.DrawText(g, text, active ? FontSmallBold : FontSmall,
                Rectangle.Round(rect), active ? TextPrimary : TextDim,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        private void ToggleSettingsPanel()
        {
            SuspendLayout();
            _settingsOpen = !_settingsOpen;
            if (_settingsOpen)
            {
                EnsureSettingsPanelBuilt();
                RefreshResolutionDropdowns();
                UpdateBindLauncherButton();
                UpdateModeButtons();
            }
            if (_pnlSettings != null) _pnlSettings.Visible = _settingsOpen;
            ClientSize = new Size(S(BaseW), S(_settingsOpen ? GetExpandedFormHeight() : BaseCompactH));
            _btnSettingsChip.Text = _settingsOpen ? "收起 ▴" : "设置 ▾";
            ResumeLayout(true);
            Invalidate();
        }

        private ContextMenuStrip CreateDarkMenu()
        {
            return new ContextMenuStrip
            {
                Renderer = SharedMenuRenderer,
                BackColor = Color.FromArgb(20, 24, 34),
                ForeColor = TextPrimary,
                Font = FontSmall,
                ShowImageMargin = true
            };
        }

        private void ShowQuickPresetsMenu(Control anchor)
        {
            var menu = CreateDarkMenu();
            PopulateQuickPresetsItems(menu.Items);
            menu.Closed += (s, e) => BeginInvoke(new Action(() => menu.Dispose()));
            menu.Show(anchor, new Point(0, anchor.Height + S(4)));
        }

        private void InitializeTray()
        {
            var menu = CreateDarkMenu();
            menu.Items.Add("切换分辨率", null, (s, e) => TriggerSmartToggle());
            menu.Items.Add("恢复桌面", null, (s, e) => RestoreNative(false));
            menu.Items.Add(new ToolStripSeparator());

            _trayPresetsMenu = new ToolStripMenuItem("快速方案");
            menu.Items.Add(_trayPresetsMenu);
            menu.Opening += (s, e) => RebuildTrayPresetsMenu();

            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("显示窗口", null, (s, e) => ShowFromTray());
            menu.Items.Add("退出", null, (s, e) =>
            {
                RestoreNative(true);
                RestoreDesktopVibrance();
                _forceExit = true;
                Close();
            });

            _trayIcon = new NotifyIcon
            {
                Icon = Icon,
                Text = "ValoStretch",
                ContextMenuStrip = menu,
                Visible = true
            };
            _trayIcon.DoubleClick += (s, e) => ShowFromTray();
        }

        private void RebuildTrayPresetsMenu()
        {
            if (_trayPresetsMenu == null) return;
            _trayPresetsMenu.DropDownItems.Clear();
            PopulateQuickPresetsItems(_trayPresetsMenu.DropDownItems);
        }

        /// <summary>
        /// 主界面「方案 ▾」、设置面板「快速方案 ▾」、托盘右键「快速方案」三处共享的全屏档位方案菜单。
        /// 自动按当前显示器（1080P / 2K / 2.5K / 4K）置顶本机可用方案，并提供缺失黄金档位添加指引与高分屏参考。
        /// </summary>
        private void PopulateQuickPresetsItems(ToolStripItemCollection targetItems)
        {
            string dev = GetActiveDisplayDevice();
            var allPresets = DisplayManager.GetQuickPresets(dev);

            var available = new List<QuickPresetInfo>();
            var recommendedMissing = new List<QuickPresetInfo>();
            for (int i = 0; i < allPresets.Count; i++)
            {
                if (allPresets[i].IsAvailable) available.Add(allPresets[i]);
                else if (allPresets[i].MatchesNativeTier || allPresets[i].TierTag == "2K" || allPresets[i].TierTag == "4K" || allPresets[i].TierTag == "2.5K")
                    recommendedMissing.Add(allPresets[i]);
            }

            if (available.Count > 0)
            {
                var hdr = new ToolStripMenuItem("本机可用方案") { Enabled = false };
                targetItems.Add(hdr);

                for (int i = 0; i < available.Count; i++)
                {
                    var p = available[i];
                    string hzText = p.IsFullRefresh
                        ? string.Format("{0}Hz", p.EffectiveHz)
                        : string.Format("{0}Hz 降刷", p.EffectiveHz);
                    string text = string.Format("[{0}] {1}  ·  {2}", p.TierTag, p.DisplayTitle, hzText);

                    bool isCurrent = (_config.BridgeWidth == p.BridgeWidth && _config.BridgeHeight == p.BridgeHeight &&
                                      _config.StretchWidth == p.StretchWidth && _config.StretchHeight == p.StretchHeight);

                    var captured = p;
                    var item = new ToolStripMenuItem(text) { Checked = isCurrent };
                    item.Click += (s, e) => ApplyQuickPreset(captured.BridgeWidth, captured.BridgeHeight, captured.StretchWidth, captured.StretchHeight, captured.DisplayTitle);
                    targetItems.Add(item);
                }
            }

            if (recommendedMissing.Count > 0)
            {
                if (targetItems.Count > 0) targetItems.Add(new ToolStripSeparator());
                var hdrMiss = new ToolStripMenuItem("推荐在显卡添加（当前未创建）") { Enabled = false };
                targetItems.Add(hdrMiss);

                int shown = 0;
                for (int i = 0; i < recommendedMissing.Count && shown < 4; i++)
                {
                    var p = recommendedMissing[i];
                    string text = string.Format("[{0}] {1}  ({2})", p.TierTag, p.DisplayTitle, p.Description);
                    var captured = p;
                    var item = new ToolStripMenuItem(text);
                    item.Click += (s, e) =>
                    {
                        string tip = captured.IsSingleStep
                            ? string.Format("请在显卡控制面板按 {0}Hz 添加 {1}×{2}", captured.DisplayMaxHz, captured.BridgeWidth, captured.BridgeHeight)
                            : string.Format("请在显卡按 {0}Hz 添加 {1}×{2} 与 {3}×{4}",
                                captured.DisplayMaxHz, captured.BridgeWidth, captured.BridgeHeight, captured.StretchWidth, captured.StretchHeight);
                        ShowToast(tip, true);
                        if (!Visible && _trayIcon != null) _trayIcon.ShowBalloonTip(3200, "ValoStretch 推荐参数", tip, ToolTipIcon.Info);
                    };
                    targetItems.Add(item);
                    shown++;
                }
            }

            // 对 1080P 屏补充一个折叠的「2K / 4K 黄金参数参考」，不占主菜单高度且全档位一目了然
            var maxMode = DisplayManager.GetMaxPhysicalMode(dev);
            if (maxMode != null && maxMode.Height < 1440)
            {
                if (targetItems.Count > 0) targetItems.Add(new ToolStripSeparator());
                var highResRef = new ToolStripMenuItem("2K / 4K 屏幕推荐参考");
                highResRef.DropDownItems.Add(new ToolStripMenuItem("[2K 4:3]  2096×1440 → 1920×1440") { Enabled = false });
                highResRef.DropDownItems.Add(new ToolStripMenuItem("[2K 5:4]  2096×1440 → 1800×1440") { Enabled = false });
                highResRef.DropDownItems.Add(new ToolStripMenuItem("[2.5K 16:10]  2324×1600 → 2132×1600") { Enabled = false });
                highResRef.DropDownItems.Add(new ToolStripMenuItem("[4K 4:3]  3136×2160 → 2880×2160") { Enabled = false });
                targetItems.Add(highResRef);
            }
        }

        private void ApplyQuickPreset(int bw, int bh, int sw, int sh, string label)
        {
            _config.BridgeWidth = bw;
            _config.BridgeHeight = bh;
            _config.StretchWidth = sw;
            _config.StretchHeight = sh;
            _config.Save();
            UpdateLogTimerState();
            RefreshAllStates(false);
            if (Visible) ShowToast("方案已切换：" + label);
            else if (_trayIcon != null) _trayIcon.ShowBalloonTip(1400, "ValoStretch", "方案已切换：" + label, ToolTipIcon.None);
        }

        private void HideToTray(bool showBalloon)
        {
            Hide();
            if (showBalloon)
            {
                _trayIcon.ShowBalloonTip(1200, "ValoStretch", "已最小化到托盘", ToolTipIcon.None);
            }
            _pnpMonitors.Clear();
            _iniFiles.Clear();
            TrimMemoryWorkingSet();
        }

        private void ShowFromTray()
        {
            _allowInitialShow = true;
            if (Region == null) ApplyWindowRegion();
            if (!ShowInTaskbar) ShowInTaskbar = true;
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
            BringToFront();
            RefreshAllStates(false);
            RefreshExternalStatesAsync();
        }

        private static void TrimMemoryWorkingSet()
        {
            try
            {
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized, false);
                GC.WaitForPendingFinalizers();
                SetProcessWorkingSetSize(GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1));
            }
            catch { }
        }

        private void SystemEvents_SessionEnding(object sender, SessionEndingEventArgs e)
        {
            if (_isInStretchedSession)
            {
                DisplayManager.SwitchResolution(_config.NativeWidth, _config.NativeHeight, _config.NativeHz, false, GetActiveDisplayDevice());
            }
            RestoreDesktopVibrance();
        }

        private void SystemEvents_DisplaySettingsChanged(object sender, EventArgs e)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (!IsDisposed && Visible) UpdateDisplayUiOnly();
                }));
            }
            catch { }
        }

        private void SystemEvents_PowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode != PowerModes.Resume || IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (IsDisposed) return;
                    if (!ProcessWatcher.IsValorantRunning())
                    {
                        if (_isInStretchedSession) RestoreNative(true);
                        if (_vibranceActive) RestoreDesktopVibrance();
                    }
                }));
            }
            catch { }
        }

        private bool _resourcesCleaned;

        private void CleanupSystemResources()
        {
            if (_resourcesCleaned) return;
            _resourcesCleaned = true;

            SystemEvents.SessionEnding -= SystemEvents_SessionEnding;
            SystemEvents.DisplaySettingsChanged -= SystemEvents_DisplaySettingsChanged;
            SystemEvents.PowerModeChanged -= SystemEvents_PowerModeChanged;
            RestoreDesktopVibrance();
            CancelPendingLaunch();
            CancelPendingFlow();
            if (_pollTimer != null) { _pollTimer.Stop(); _pollTimer.Dispose(); _pollTimer = null; }
            if (_logTimer != null) { _logTimer.Stop(); _logTimer.Dispose(); _logTimer = null; }
            if (_trimTimer != null) { _trimTimer.Stop(); _trimTimer.Dispose(); _trimTimer = null; }
            if (_toastTimer != null) { _toastTimer.Stop(); _toastTimer.Dispose(); _toastTimer = null; }
            if (_toolTip != null) { _toolTip.Dispose(); _toolTip = null; }
            if (_hotkeyManager != null) { _hotkeyManager.Dispose(); _hotkeyManager = null; }
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                if (_trayIcon.ContextMenuStrip != null) _trayIcon.ContextMenuStrip.Dispose();
                _trayIcon.Dispose();
                _trayIcon = null;
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_forceExit && _config.MinimizeToTrayOnClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                HideToTray(false);
                return;
            }

            CleanupSystemResources();
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) CleanupSystemResources();
            base.Dispose(disposing);
        }

        // ==================== 鲜艳度联动（仅启用时按需调用驱动） ====================

        private void ApplyInGameVibrance()
        {
            if (!_config.AutoVibrance) return;
            if (VibranceManager.SetVibrancePercent(_config.VibranceInGame, GetActiveDisplayDevice()))
            {
                _vibranceActive = true;
                if (Visible) Invalidate();
            }
        }

        private void RestoreDesktopVibrance()
        {
            if (!_vibranceActive) return;
            VibranceManager.SetVibrancePercent(_config.VibranceDesktop, GetActiveDisplayDevice());
            _vibranceActive = false;
            if (Visible) Invalidate();
        }

        // ==================== 状态同步 ====================

        private bool IsSingle882Mode()
        {
            return _config.BridgeWidth == _config.StretchWidth && _config.BridgeHeight == _config.StretchHeight;
        }

        private bool IsAtMode(int w, int h)
        {
            return _currentDisplay != null && _currentDisplay.Width == w && _currentDisplay.Height == h;
        }

        private void UpdateDisplayUiOnly()
        {
            _currentDisplay = DisplayManager.GetCurrentMode(GetActiveDisplayDevice());
            if (!Visible) return;

            UpdateActionButtons();
            _pnlStepBar.Invalidate();
            Invalidate();
        }

        private void RefreshAllStates(bool includeExternalScan)
        {
            _currentDisplay = DisplayManager.GetCurrentMode(GetActiveDisplayDevice());
            if (includeExternalScan)
            {
                RefreshExternalStatesAsync();
            }
            if (_settingsOpen) RefreshResolutionDropdowns();
            UpdateActionButtons();
            UpdateModeButtons();
            _pnlStepBar.Invalidate();
            Invalidate();
        }

        private void RefreshExternalStatesAsync()
        {
            int seq = Interlocked.Increment(ref _externalScanSeq);
            string customRoot = _customGameRoot;
            bool needBindStatus = (_btnBindLauncher != null);

            Task.Run(() =>
            {
                var monitors = MonitorDeviceHelper.QueryMonitors();
                var inis = ValorantConfigHelper.FindConfigFiles(customRoot);
                int lockedCount = 0;
                for (int i = 0; i < inis.Count; i++)
                {
                    if (ValorantConfigHelper.Inspect(inis[i]).IsLockedForStretch) lockedCount++;
                }
                bool allLocked = inis.Count > 0 && lockedCount == inis.Count;
                LauncherBindStatus bindStatus = needBindStatus ? LauncherBinder.GetStatus() : null;

                if (IsDisposed || !IsHandleCreated) return;
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (IsDisposed || seq != _externalScanSeq) return;
                        _pnpMonitors = monitors;
                        _iniFiles = inis;
                        _iniAllLocked = allLocked;
                        UpdateLockIniButton();
                        UpdateMonitorChip();
                        if (bindStatus != null && _btnBindLauncher != null)
                        {
                            ApplyBindLauncherButtonState(bindStatus.IsBound);
                        }
                    }));
                }
                catch { }
            });
        }

        private void OnResolutionComboPicked(ComboBox cmb, bool isTargetBox)
        {
            if (cmb == null || cmb.SelectedItem == null) return;
            string picked = cmb.SelectedItem.ToString();
            int w, h;
            if (!TryParseResolution(picked, out w, out h)) return;
            string cleanKey = w + "x" + h;
            string dev = GetActiveDisplayDevice();

            BeginInvoke(new Action(() =>
            {
                cmb.Text = cleanKey;
                var health = DisplayManager.CheckResolutionHealth(w, h, dev);

                if (isTargetBox && _cmbBridgeRes != null)
                {
                    var rec = DisplayManager.RecommendBridgeForTarget(w, h, dev);
                    _cmbBridgeRes.Text = rec.ResolutionKey;

                    if (health.Exists && !health.IsFullRefresh)
                    {
                        ShowToast(string.Format("{0} 仅 {1}Hz (降刷)，已配引导 {2}", cleanKey, health.MaxModeHz, rec.ResolutionKey), true);
                    }
                    else if (rec.TargetNativelySupportsFill)
                    {
                        ShowToast(string.Format("{0} 原生支持填充，点保存即可单段直切", cleanKey));
                    }
                    else if (rec.ExistsInSystem && string.Equals(rec.ResolutionKey, rec.IdealKey, StringComparison.OrdinalIgnoreCase))
                    {
                        ShowToast(string.Format("已自动配对最快引导 {0} · {1}Hz", rec.ResolutionKey, rec.RefreshRate), !rec.IsFullRefresh);
                    }
                    else if (rec.ExistsInSystem)
                    {
                        ShowToast(string.Format("已暂配 {0} (推荐显卡新建 {1})", rec.ResolutionKey, rec.IdealKey), true);
                    }
                    else
                    {
                        ShowToast(string.Format("建议在显卡添加引导 {0}", rec.IdealKey), true);
                    }
                    return;
                }

                if (health.Exists && !health.IsFullRefresh)
                {
                    ShowToast(string.Format("{0} 仅支持 {1}Hz（低于最高 {2}Hz）", cleanKey, health.MaxModeHz, health.DisplayMaxHz), true);
                }
                else if (!DisplayManager.SupportsNativeFill(w, h))
                {
                    ShowToast(string.Format("注意：{0} 比例小于 1.45，游戏内可能不支持填充", cleanKey), true);
                }
            }));
        }

        private void RefreshResolutionDropdowns()
        {
            if (_cmbBridgeRes == null || _cmbStretchRes == null) return;
            var modes = DisplayManager.GetDistinctResolutions(GetActiveDisplayDevice());
            int maxHz = 0;
            for (int i = 0; i < modes.Count; i++)
            {
                if (modes[i].RefreshRate > maxHz) maxHz = modes[i].RefreshRate;
            }
            var items = new List<string>(modes.Count);
            for (int i = 0; i < modes.Count; i++)
            {
                items.Add(FormatModeDropdownItem(modes[i], maxHz));
            }

            FillCombo(_cmbBridgeRes, items, _config.BridgeWidth + "x" + _config.BridgeHeight);
            FillCombo(_cmbStretchRes, items, _config.StretchWidth + "x" + _config.StretchHeight);
        }

        private static string FormatModeDropdownItem(DisplayModeInfo m, int maxHz)
        {
            if (maxHz > 0 && m.RefreshRate < maxHz)
                return string.Format("{0}  ·  {1}Hz 降刷", m.ResolutionKey, m.RefreshRate);
            return string.Format("{0}  ·  {1}Hz", m.ResolutionKey, m.RefreshRate);
        }

        private static void FillCombo(ComboBox cmb, List<string> items, string selected)
        {
            cmb.BeginUpdate();
            cmb.Items.Clear();
            foreach (var it in items) cmb.Items.Add(it);
            cmb.Text = selected;
            cmb.EndUpdate();
        }

        private void UpdateActionButtons()
        {
            string hkMain = string.IsNullOrWhiteSpace(_config.HotkeyOneClick) || _config.HotkeyOneClick == "无" ? "" : _config.HotkeyOneClick;
            string hkRestore = string.IsNullOrWhiteSpace(_config.HotkeyRestore) || _config.HotkeyRestore == "无" ? "" : _config.HotkeyRestore;

            _btnMainAction.KeyBadge = hkMain;
            _btnRestore.KeyBadge = hkRestore;

            if (IsSingle882Mode())
            {
                _btnMainAction.Text = string.Format("切至 {0}×{1}", _config.StretchWidth, _config.StretchHeight);
                _btnMainAction.NormalColor = AccentRed;
                _btnMainAction.HoverColor = AccentRedHover;
            }
            else if (IsAtMode(_config.BridgeWidth, _config.BridgeHeight))
            {
                _btnMainAction.Text = string.Format("切至 {0}×{1}", _config.StretchWidth, _config.StretchHeight);
                _btnMainAction.NormalColor = AccentRed;
                _btnMainAction.HoverColor = AccentRedHover;
            }
            else if (IsAtMode(_config.StretchWidth, _config.StretchHeight))
            {
                _btnMainAction.Text = string.Format("回到 {0}×{1}", _config.BridgeWidth, _config.BridgeHeight);
                _btnMainAction.NormalColor = AccentPurple;
                _btnMainAction.HoverColor = AccentPurpleHover;
            }
            else
            {
                _btnMainAction.Text = string.Format("切至 {0}×{1}", _config.BridgeWidth, _config.BridgeHeight);
                _btnMainAction.NormalColor = AccentBlue;
                _btnMainAction.HoverColor = AccentBlueHover;
            }
            _btnMainAction.Invalidate();
            _btnRestore.Invalidate();
        }

        private void UpdateLockIniButton()
        {
            if (_iniFiles.Count == 0)
            {
                _btnLockIni.Text = "定位配置";
                _btnLockIni.DotColor = TextDim;
            }
            else if (_iniAllLocked)
            {
                _btnLockIni.Text = "配置已锁";
                _btnLockIni.DotColor = AccentGreen;
            }
            else
            {
                _btnLockIni.Text = "锁定配置";
                _btnLockIni.DotColor = AccentAmber;
            }
            _btnLockIni.Invalidate();
        }

        private void RecalculateIniLockState()
        {
            int locked = 0;
            for (int i = 0; i < _iniFiles.Count; i++)
            {
                if (ValorantConfigHelper.Inspect(_iniFiles[i]).IsLockedForStretch) locked++;
            }
            _iniAllLocked = _iniFiles.Count > 0 && locked == _iniFiles.Count;
        }

        private void UpdateMonitorChip()
        {
            if (_pnpMonitors.Count == 0)
            {
                _btnMonitorChip.Text = "监视器";
                _btnMonitorChip.DotColor = TextDim;
            }
            else if (_pnpMonitors.Count == 1)
            {
                _btnMonitorChip.Text = _pnpMonitors[0].IsEnabled ? "监视器" : "已禁用";
                _btnMonitorChip.DotColor = _pnpMonitors[0].IsEnabled ? AccentAmber : AccentGreen;
            }
            else
            {
                MonitorDeviceInfo primary = _pnpMonitors[0];
                for (int i = 0; i < _pnpMonitors.Count; i++)
                {
                    if (_pnpMonitors[i].IsPrimary) { primary = _pnpMonitors[i]; break; }
                }
                _btnMonitorChip.Text = primary.IsEnabled ? "监视器 ▾" : "已禁用 ▾";
                _btnMonitorChip.DotColor = primary.IsEnabled ? AccentAmber : AccentGreen;
            }
            _btnMonitorChip.Invalidate();
        }

        private void UpdateBindLauncherButton()
        {
            if (_btnBindLauncher == null) return;
            var st = LauncherBinder.GetStatus();
            ApplyBindLauncherButtonState(st.IsBound);
        }

        private void ApplyBindLauncherButtonState(bool isBound)
        {
            if (_btnBindLauncher == null) return;
            if (isBound)
            {
                _btnBindLauncher.Text = "已绑定启动器";
                _btnBindLauncher.DotColor = AccentGreen;
            }
            else
            {
                _btnBindLauncher.Text = "绑定启动器";
                _btnBindLauncher.DotColor = AccentAmber;
            }
            _btnBindLauncher.Invalidate();
        }

        private void UpdateModeButtons()
        {
            if (_btnModeDual == null) return;
            bool single = IsSingle882Mode();

            _btnModeDual.Text = "快速方案 ▾";
            _btnModeDual.NormalColor = AccentBlue;
            _btnModeDual.HoverColor = AccentBlueHover;
            _btnModeDual.ForeColor = Color.White;

            string bridgeTag = (_config.BridgeHeight == 1080 || _config.BridgeHeight == 1440 || _config.BridgeHeight == 1600 || _config.BridgeHeight == 2160)
                ? _config.BridgeWidth.ToString()
                : _config.BridgeHeight.ToString();
            _btnMode882.Text = single ? ("单段 · 仅 " + bridgeTag) : "切为仅引导直切";
            _btnMode882.NormalColor = single ? AccentRed : BgInput;
            _btnMode882.HoverColor = single ? AccentRedHover : Color.FromArgb(44, 52, 72);
            _btnMode882.ForeColor = single ? Color.White : TextSecondary;

            _btnModeDual.Invalidate();
            _btnMode882.Invalidate();
        }

        // ==================== 启动器绑定 & 设置 ====================

        private void OnBindLauncherClicked()
        {
            var st = LauncherBinder.GetStatus();
            string msg;

            if (st.IsBound)
            {
                var confirm = MessageBox.Show(this,
                    "确定解绑并还原桌面原版游戏快捷方式？",
                    "ValoStretch", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (confirm != DialogResult.Yes) return;

                bool ok = LauncherBinder.UnbindDesktopShortcut(out msg);
                ShowToast(ok ? "已解绑并还原原版快捷方式" : msg, !ok);
                UpdateBindLauncherButton();
                return;
            }

            bool bound = LauncherBinder.BindDesktopShortcut(null, out msg);
            if (!bound && msg == "NOT_FOUND")
            {
                using (var dlg = new OpenFileDialog())
                {
                    dlg.Title = "选择无畏契约启动器";
                    dlg.Filter = "启动器或快捷方式 (*.exe;*.lnk)|*.exe;*.lnk|所有文件 (*.*)|*.*";
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    bound = LauncherBinder.BindDesktopShortcut(dlg.FileName, out msg);
                }
            }

            ShowToast(bound ? "已绑定启动器" : msg, !bound);
            if (bound)
            {
                _customGameRoot = LauncherBinder.ResolveCustomGameRoot(_launchTargetPath);
                _logWatcher.SetCustomGameRoot(_customGameRoot);
                PlayStretchBeep();
            }
            UpdateBindLauncherButton();
        }

        private void SetStretchMode(bool singleBridgeOnly)
        {
            if (singleBridgeOnly)
            {
                if (!DisplayManager.SupportsNativeFill(_config.BridgeWidth, _config.BridgeHeight))
                {
                    _config.BridgeWidth = 1280;
                    _config.BridgeHeight = 882;
                }
                _config.StretchWidth = _config.BridgeWidth;
                _config.StretchHeight = _config.BridgeHeight;
            }
            else
            {
                if (_config.BridgeHeight == 2160)
                {
                    _config.StretchWidth = 2880;
                    _config.StretchHeight = 2160;
                }
                else if (_config.BridgeHeight == 1600)
                {
                    _config.StretchWidth = 2132;
                    _config.StretchHeight = 1600;
                }
                else if (_config.BridgeHeight == 1440)
                {
                    _config.StretchWidth = 1920;
                    _config.StretchHeight = 1440;
                }
                else if (_config.BridgeWidth == 1568 && _config.BridgeHeight == 1080)
                {
                    _config.StretchWidth = 1440;
                    _config.StretchHeight = 1080;
                }
                else
                {
                    _config.BridgeWidth = 1280;
                    _config.BridgeHeight = 882;
                    _config.StretchWidth = 1280;
                    _config.StretchHeight = 960;
                }
            }
            _config.Save();
            UpdateLogTimerState();
            RefreshAllStates(false);
            ShowToast(singleBridgeOnly
                ? string.Format("模式：仅 {0}×{1}", _config.BridgeWidth, _config.BridgeHeight)
                : string.Format("模式：{0}×{1} → {2}×{3}", _config.BridgeWidth, _config.BridgeHeight, _config.StretchWidth, _config.StretchHeight));
        }

        private void SaveSettings()
        {
            int bw, bh, sw, sh;
            if (!TryParseResolution(_cmbBridgeRes.Text, out bw, out bh) ||
                !TryParseResolution(_cmbStretchRes.Text, out sw, out sh))
            {
                ShowToast("分辨率格式无效", true);
                return;
            }

            _config.BridgeWidth = bw;
            _config.BridgeHeight = bh;
            _config.StretchWidth = sw;
            _config.StretchHeight = sh;
            _config.HotkeyOneClick = _txtHkMain.Text.Trim();
            _config.HotkeyRestore = _txtHkRestore.Text.Trim();
            _config.Save();
            ApplyHotkeys(true);
            UpdateLogTimerState();
            RefreshAllStates(false);
        }

        private static bool TryParseResolution(string text, out int width, out int height)
        {
            width = 0; height = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string clean = text.Trim();
            int sep = clean.IndexOfAny(new[] { '(', '·', ' ' });
            if (sep > 0) clean = clean.Substring(0, sep).Trim();
            string[] parts = clean.ToLowerInvariant().Replace("*", "x").Replace("×", "x").Split('x');
            return parts.Length == 2 && int.TryParse(parts[0], out width) && int.TryParse(parts[1], out height) && width >= 640 && height >= 480;
        }

        private void ApplyHotkeys(bool notify)
        {
            if (_hotkeyManager == null) return;
            _hotkeyManager.UnregisterAll();

            var errs = new List<string>();
            string err;
            if (!_hotkeyManager.Register(HotkeyManager.ID_ONE_CLICK_STRETCH, _config.HotkeyOneClick, out err, true))
            {
                string[] fallbacks = new[] { "F8", "PageUp", "Alt+F9" };
                bool recovered = false;
                foreach (string fb in fallbacks)
                {
                    string fbErr;
                    if (_hotkeyManager.Register(HotkeyManager.ID_ONE_CLICK_STRETCH, fb, out fbErr, true))
                    {
                        string oldKey = _config.HotkeyOneClick;
                        _config.HotkeyOneClick = fb;
                        if (_txtHkMain != null) _txtHkMain.Text = fb;
                        recovered = true;
                        ShowToast(string.Format("{0} 被占用，已改用 {1}", oldKey, fb), true);
                        if (_trayIcon != null)
                        {
                            _trayIcon.ShowBalloonTip(2500, "ValoStretch",
                                string.Format("{0} 被占用，切换键已自动改为 {1}", oldKey, fb), ToolTipIcon.Warning);
                        }
                        break;
                    }
                }
                if (!recovered) errs.Add(err);
            }

            if (!_hotkeyManager.Register(HotkeyManager.ID_RESTORE_NATIVE, _config.HotkeyRestore, out err, false))
            {
                errs.Add(err);
            }

            if (_btnMainAction != null && _btnRestore != null)
            {
                UpdateActionButtons();
            }

            if (_trayIcon != null)
            {
                string tip = string.Format("ValoStretch ({0} / {1})", _config.HotkeyOneClick, _config.HotkeyRestore);
                _trayIcon.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
            }

            if (errs.Count > 0)
            {
                ShowToast("热键冲突，请在设置更换", true);
                if (!Visible && _trayIcon != null)
                {
                    _trayIcon.ShowBalloonTip(2500, "ValoStretch", string.Join("；", errs), ToolTipIcon.Warning);
                }
            }
            else if (notify)
            {
                ShowToast("设置已保存");
            }
        }

        private void HandleHotkey(int id)
        {
            if (id == HotkeyManager.ID_ONE_CLICK_STRETCH) TriggerSmartToggle();
            else if (id == HotkeyManager.ID_RESTORE_NATIVE) RestoreNative(false);
        }

        // ==================== 分辨率切换 ====================

        private bool CheckSwitchDebounce()
        {
            int now = Environment.TickCount;
            if (unchecked(now - _lastSwitchTick) < 350) return false;
            _lastSwitchTick = now;
            return true;
        }

        private void ScheduleBackgroundTrim()
        {
            if (!Visible && _trimTimer != null)
            {
                _trimTimer.Stop();
                _trimTimer.Start();
            }
        }

        private void TriggerSmartToggle()
        {
            if (!CheckSwitchDebounce()) return;
            CancelPendingLaunch();
            CancelPendingFlow();
            _currentDisplay = DisplayManager.GetCurrentMode(GetActiveDisplayDevice());

            if (IsSingle882Mode())
            {
                SwitchToStretch();
                return;
            }

            if (IsAtMode(_config.BridgeWidth, _config.BridgeHeight))
                SwitchToStretch();
            else
                SwitchToBridge();
        }

        private void SwitchToBridge()
        {
            var res = DisplayManager.SwitchResolution(_config.BridgeWidth, _config.BridgeHeight, 0, true, GetActiveDisplayDevice());
            if (res.Success)
            {
                _isInStretchedSession = true;
                PlayBridgeBeep();
                if (Visible) ShowToast(res.Message, res.IsReducedRefresh);
                else if (res.IsReducedRefresh && _trayIcon != null)
                    _trayIcon.ShowBalloonTip(2600, "ValoStretch 降刷提醒", res.Message, ToolTipIcon.Warning);
            }
            else
            {
                PlayErrorSound();
                if (Visible) ShowToast(res.Message, true);
                else if (_trayIcon != null) _trayIcon.ShowBalloonTip(3000, "ValoStretch", res.Message, ToolTipIcon.Warning);
            }
            UpdateDisplayUiOnly();
            ScheduleBackgroundTrim();
        }

        private void SwitchToStretch()
        {
            var res = DisplayManager.SwitchResolution(_config.StretchWidth, _config.StretchHeight, 0, true, GetActiveDisplayDevice());
            if (res.Success)
            {
                _isInStretchedSession = true;
                PlayStretchBeep();
                if (Visible) ShowToast(res.Message, res.IsReducedRefresh);
                else if (res.IsReducedRefresh && _trayIcon != null)
                    _trayIcon.ShowBalloonTip(2600, "ValoStretch 降刷提醒", res.Message, ToolTipIcon.Warning);
            }
            else
            {
                PlayErrorSound();
                if (Visible) ShowToast(res.Message, true);
                else if (_trayIcon != null) _trayIcon.ShowBalloonTip(3000, "ValoStretch", res.Message, ToolTipIcon.Warning);
            }
            UpdateDisplayUiOnly();
            ScheduleBackgroundTrim();
        }

        private void RestoreNative(bool bypassDebounce = false)
        {
            if (!bypassDebounce && !CheckSwitchDebounce()) return;
            CancelPendingLaunch();
            CancelPendingFlow();
            var res = DisplayManager.SwitchResolution(_config.NativeWidth, _config.NativeHeight, _config.NativeHz, false, GetActiveDisplayDevice());
            if (res.Success)
            {
                _isInStretchedSession = false;
                PlayRestoreBeep();
                if (Visible) ShowToast(string.Format("已恢复 {0}×{1} · {2}Hz",
                    res.AppliedMode.Width, res.AppliedMode.Height, res.AppliedMode.RefreshRate));
            }
            else
            {
                PlayErrorSound();
                if (Visible) ShowToast(res.Message, true);
                else if (_trayIcon != null) _trayIcon.ShowBalloonTip(3000, "ValoStretch", res.Message, ToolTipIcon.Warning);
            }
            UpdateDisplayUiOnly();
            ScheduleBackgroundTrim();
        }

        private void CancelPendingLaunch()
        {
            if (_launchCts != null)
            {
                try { _launchCts.Cancel(); } catch { }
                _launchCts.Dispose();
                _launchCts = null;
            }
        }

        private void CancelPendingFlow()
        {
            if (_flowCts != null)
            {
                try { _flowCts.Cancel(); } catch { }
                _flowCts.Dispose();
                _flowCts = null;
            }
        }

        private async void LogTimer_Tick(object sender, EventArgs e)
        {
            if (!_valorantRunning || !_config.AutoInGameSwitch || IsSingle882Mode())
            {
                _logTimer.Stop();
                return;
            }

            var transition = _logWatcher.PollTransition();
            if (transition == GameFlowState.None) return;

            _currentFlow = transition;
            if (Visible) Invalidate();

            CancelPendingLaunch();
            CancelPendingFlow();
            _flowCts = new CancellationTokenSource();
            var token = _flowCts.Token;

            if (transition == GameFlowState.InGame)
            {
                try { await Task.Delay(500, token); }
                catch (TaskCanceledException) { return; }

                if (_valorantRunning && _currentFlow == GameFlowState.InGame)
                {
                    SwitchToStretch();
                }
            }
            else if (transition == GameFlowState.MainMenu)
            {
                SwitchToBridge();
            }
        }

        private void OnLockIniClicked()
        {
            _iniFiles = ValorantConfigHelper.FindConfigFiles(_customGameRoot);
            if (_iniFiles.Count == 0)
            {
                using (var dlg = new OpenFileDialog())
                {
                    dlg.Title = "选择 GameUserSettings.ini";
                    dlg.Filter = "GameUserSettings.ini|GameUserSettings.ini|所有文件|*.*";
                    if (dlg.ShowDialog(this) == DialogResult.OK) _iniFiles.Add(dlg.FileName);
                    else return;
                }
            }

            int ok = 0;
            foreach (string f in _iniFiles)
            {
                string msg;
                if (ValorantConfigHelper.ApplyStretchVideoSettings(f, _config.BridgeWidth, _config.BridgeHeight, true, out msg))
                    ok++;
            }

            RecalculateIniLockState();
            UpdateLockIniButton();
            PlayStretchBeep();
            ShowToast(string.Format("已锁定 {0} 份配置文件", ok));
        }

        private void RestoreAllIniBackups()
        {
            _iniFiles = ValorantConfigHelper.FindConfigFiles(_customGameRoot);
            int ok = 0;
            foreach (string f in _iniFiles)
            {
                string msg;
                if (ValorantConfigHelper.RestoreBackup(f, out msg)) ok++;
            }
            RecalculateIniLockState();
            UpdateLockIniButton();
            ShowToast(ok > 0 ? string.Format("已还原 {0} 份配置", ok) : "无备份可还原", ok == 0);
        }

        private void OnMonitorChipClicked()
        {
            _pnpMonitors = MonitorDeviceHelper.QueryMonitors();
            if (_pnpMonitors.Count == 0)
            {
                ShowToast("未检测到监视器设备", true);
                return;
            }

            if (_pnpMonitors.Count == 1)
            {
                ToggleMonitorDevice(_pnpMonitors[0]);
                return;
            }

            var menu = CreateDarkMenu();
            foreach (var mon in _pnpMonitors)
            {
                var captured = mon;
                string actionWord = captured.IsEnabled ? "点击禁用" : "点击启用";
                var item = new ToolStripMenuItem(captured.ShortLabel + "（" + actionWord + "）");
                item.Click += (s, e) => ToggleMonitorDevice(captured);
                menu.Items.Add(item);
            }
            menu.Closed += (s, e) => BeginInvoke(new Action(() => menu.Dispose()));
            menu.Show(_btnMonitorChip, new Point(0, _btnMonitorChip.Height));
        }

        private async void ToggleMonitorDevice(MonitorDeviceInfo m)
        {
            string msg;
            bool ok = MonitorDeviceHelper.SetMonitorEnabled(m.InstanceId, !m.IsEnabled, out msg);
            ShowToast(ok ? (m.IsEnabled ? "已禁用监视器" : "已启用监视器") : msg, !ok);
            if (ok)
            {
                await Task.Delay(700);
                RefreshAllStates(true);
            }
        }

        private async void PollTimer_Tick(object sender, EventArgs e)
        {
            var suite = ProcessWatcher.QuerySuiteState();
            bool gameRunning = suite.GameRunning;
            bool suiteAlive = suite.GameRunning || suite.LauncherRunning;

            if (suiteAlive)
            {
                _hasSeenLauncherOrGame = true;
                _suiteAbsentCount = 0;
            }

            if (gameRunning != _valorantRunning)
            {
                _valorantRunning = gameRunning;
                if (!_valorantRunning)
                {
                    _currentFlow = GameFlowState.None;
                    CancelPendingFlow();
                    _logWatcher.Reset();
                    RestoreDesktopVibrance();
                }
                else
                {
                    ApplyInGameVibrance();
                }
                UpdateLogTimerState();
                if (Visible) Invalidate();

                if (_valorantRunning)
                {
                    if (_config.AutoOnGameStart)
                    {
                        CancelPendingLaunch();
                        _launchCts = new CancellationTokenSource();
                        try { await Task.Delay(_config.GameLaunchDelayMs, _launchCts.Token); }
                        catch (TaskCanceledException) { return; }

                        if (ProcessWatcher.IsValorantRunning())
                        {
                            SwitchToBridge();
                            UpdateLogTimerState();
                        }
                    }
                }
                else if (_config.AutoRestoreOnGameExit)
                {
                    RestoreNative(true);
                }
            }

            if (_config.AutoExitWithLauncher && !suiteAlive)
            {
                bool pastGracePeriod = unchecked(Environment.TickCount - _startTick) > 15000;
                bool eligible = _hasSeenLauncherOrGame || (_launchedWithGame && pastGracePeriod);
                if (eligible)
                {
                    _suiteAbsentCount++;
                    if (_suiteAbsentCount >= 2)
                    {
                        string dev = GetActiveDisplayDevice();
                        var cur = DisplayManager.GetCurrentMode(dev);
                        if (_isInStretchedSession || (cur != null && (cur.Width != _config.NativeWidth || cur.Height != _config.NativeHeight)))
                        {
                            DisplayManager.SwitchResolution(_config.NativeWidth, _config.NativeHeight, _config.NativeHz, false, dev);
                            _isInStretchedSession = false;
                        }
                        RestoreDesktopVibrance();
                        _forceExit = true;
                        Close();
                    }
                }
            }
        }

        private void ShowToast(string text, bool isWarning = false)
        {
            if (_lblToast == null) return;
            if (InvokeRequired) { BeginInvoke(new Action<string, bool>(ShowToast), text, isWarning); return; }
            _lblToast.Text = text;
            _lblToast.ForeColor = isWarning ? AccentAmber : TextSecondary;
            if (_toastTimer != null)
            {
                _toastTimer.Stop();
                _toastTimer.Start();
            }
        }

        private void PlayBridgeBeep()
        {
            if (!_config.PlaySoundFeedback) return;
            Task.Run(() => { try { Console.Beep(780, 80); } catch { } });
        }

        private void PlayStretchBeep()
        {
            if (!_config.PlaySoundFeedback) return;
            Task.Run(() =>
            {
                try
                {
                    Console.Beep(1080, 65);
                    Thread.Sleep(45);
                    Console.Beep(1380, 90);
                }
                catch { }
            });
        }

        private void PlayRestoreBeep()
        {
            if (!_config.PlaySoundFeedback) return;
            Task.Run(() => { try { Console.Beep(520, 90); } catch { } });
        }

        private void PlayErrorSound()
        {
            if (!_config.PlaySoundFeedback) return;
            Task.Run(() => { try { SystemSounds.Hand.Play(); } catch { } });
        }

        private static Icon LoadAppIcon()
        {
            try
            {
                string exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                if (string.IsNullOrWhiteSpace(exePath)) exePath = Application.ExecutablePath;
                var extracted = Icon.ExtractAssociatedIcon(exePath);
                if (extracted != null) return extracted;
            }
            catch { }
            return CreateAppIcon();
        }

        private static Icon CreateAppIcon()
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using (var path = RoundedButton.CreateRoundRect(new RectangleF(2, 2, 28, 28), 7))
                using (var bg = new SolidBrush(AccentRed))
                {
                    g.FillPath(bg, path);
                }
                using (var pen = new Pen(Color.White, 2.4f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawLine(pen, 8, 16, 24, 16);
                    g.DrawLine(pen, 12, 11.5f, 7.5f, 16);
                    g.DrawLine(pen, 12, 20.5f, 7.5f, 16);
                    g.DrawLine(pen, 20, 11.5f, 24.5f, 16);
                    g.DrawLine(pen, 20, 20.5f, 24.5f, 16);
                }
                IntPtr hIcon = bmp.GetHicon();
                try { using (var temp = Icon.FromHandle(hIcon)) return (Icon)temp.Clone(); }
                finally { DestroyIcon(hIcon); }
            }
        }
    }
}
