using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ValoStretchHelper
{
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
            catch { return 1f; }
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
        private static Font _sharedBadgeFont;
        private static Font SharedBadgeFont
        {
            get { return _sharedBadgeFont ?? (_sharedBadgeFont = new Font("Consolas", 8.5F, FontStyle.Bold)); }
        }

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
            if (Enabled && e.Button == MouseButtons.Left) { _dragging = true; UpdateFromX(e.X); }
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
        private const int BaseCompactH = 258;
        private const int BaseSettingsSingleH = 268;
        private const int BaseDisplayRowExtraH = 36;

        private static Font _fontPill;
        private static Font _fontBadge;
        private static Font _fontSmall;
        private static Font _fontSmallBold;
        private static Font _fontArrow;
        private static DarkMenuRenderer _sharedMenuRenderer;

        private static Font FontPill { get { return _fontPill ?? (_fontPill = new Font("Consolas", 8.5F, FontStyle.Bold)); } }
        private static Font FontBadge { get { return _fontBadge ?? (_fontBadge = new Font("Consolas", 7.4F, FontStyle.Bold)); } }
        private static Font FontSmall { get { return _fontSmall ?? (_fontSmall = new Font("Microsoft YaHei UI", 8.2F)); } }
        private static Font FontSmallBold { get { return _fontSmallBold ?? (_fontSmallBold = new Font("Microsoft YaHei UI", 8.2F, FontStyle.Bold)); } }
        private static Font FontArrow { get { return _fontArrow ?? (_fontArrow = new Font("Segoe UI", 9.5F, FontStyle.Bold)); } }
        private static DarkMenuRenderer SharedMenuRenderer { get { return _sharedMenuRenderer ?? (_sharedMenuRenderer = new DarkMenuRenderer()); } }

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
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr LoadImageW(IntPtr hInst, IntPtr name, uint type, int cx, int cy, uint fuLoad);
        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")]
        private static extern bool K32EmptyWorkingSet(IntPtr hProcess);
        [DllImport("kernel32.dll")]
        private static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);

        private const uint IMAGE_ICON = 1;
        private const uint LR_DEFAULTSIZE = 0x0040;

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
        private ToolStripMenuItem _trayToggleItem;
        private ToolStripMenuItem _trayRestoreItem;
        private ToolStripMenuItem _trayPresetsMenu;
        private ToolStripMenuItem _trayCheckItem;
        private ToolStripMenuItem _trayGuideItem;
        private ToolStripMenuItem _trayShowItem;
        private ToolStripMenuItem _trayExitItem;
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
        private bool _firstPollTrimScheduled;
        private bool _lastLogActiveUi;
        private bool _lastLogCandidateUi;
        private Rectangle _gameStatusRect;
        private bool _isInStretchedSession;
        private string _lastStretchedDevice;
        private DisplayModeInfo _lastStretchedNativeMode;
        private bool _vibranceActive;
        private string _lastVibranceDevice;
        private bool _vibranceSupported;
        private string _vibranceVendor = "";
        private bool _settingsOpen;
        private bool _mainUiBuilt;
        private bool _settingsBuilt;
        private Icon _appIcon;
        private bool _settingsHasMultiDisplayRow;
        private bool _forceExit;
        private bool _suppressAutoStartEvent;
        private bool _suppressDisplayComboEvent;
        private bool _resourcesCleaned;
        private int _externalScanSeq;

        private List<MonitorDeviceInfo> _pnpMonitors = new List<MonitorDeviceInfo>();
        private List<DisplayTargetInfo> _displays = new List<DisplayTargetInfo>();
        private List<string> _iniFiles = new List<string>();
        private bool _iniAllLocked;
        private bool _iniNeedsResSync;
        private DisplayModeInfo _currentDisplay;

        // 主卡片控件（极简零冗余）
        private RoundedButton _btnLang;
        private Panel _pnlStepBar;
        private bool _stepBarHover;
        private RoundedButton _btnMainAction;
        private RoundedButton _btnRestore;
        private ToggleSwitch _swAutoGame;
        private Label _lblAutoGame;
        private RoundedButton _btnCheck;
        private RoundedButton _btnSettingsChip;
        private Label _lblToast;

        // 折叠设置控件（按三大分组懒加载）
        private Panel _pnlSettings;
        private Label _lblDisplay;
        private ComboBox _cmbDisplay;
        private Label _lblBridge;
        private ComboBox _cmbBridgeRes;
        private Label _lblTarget;
        private ComboBox _cmbStretchRes;
        private Label _lblHkToggle;
        private HotkeyTextBox _txtHkMain;
        private Label _lblHkRestore;
        private HotkeyTextBox _txtHkRestore;
        private RoundedButton _btnSaveHk;
        private RoundedButton _btnMode882;
        private ToggleSwitch _swAutoInGame;
        private Label _lblAutoInGame;
        private ToggleSwitch _swAutoExit;
        private Label _lblAutoExit;
        private ToggleSwitch _swSound;
        private Label _lblSound;
        private ToggleSwitch _swAutoStart;
        private Label _lblAutoStart;
        private ToggleSwitch _swVibrance;
        private Label _lblVib;
        private FlatSlider _sldVibrance;
        private Label _lblVibranceVal;
        private RoundedButton _btnBindLauncher;
        private RoundedButton _btnMonitorChip;
        private RoundedButton _btnRestoreBak;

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
        private static string T(string zh, string en) { return I18n.T(zh, en); }

        private string GetActiveDisplayDevice()
        {
            string configured = _config != null ? _config.TargetDisplayDevice : null;
            return DisplayManager.ResolveAutoTargetDevice(configured, ProcessWatcher.GetValorantWindowHandle());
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
            _logWatcher.SetSavedDirHint(_config.SavedDirHint);
            I18n.Apply(_config.Language);

            string activeDev = GetActiveDisplayDevice();
            if (activeDev != null)
            {
                _currentDisplay = DisplayManager.GetCurrentMode(activeDev) ?? _currentDisplay;
            }

            InitializeWindow();
            if (!_startMinimized) EnsureMainUiBuilt();
            InitializeTray();

            _hotkeyManager = new HotkeyManager();
            _hotkeyManager.HotkeyPressed += HandleHotkey;
            ApplyHotkeys(false);

            if (_mainUiBuilt) UpdateDisplayUiOnly();

            SystemEvents.SessionEnding += SystemEvents_SessionEnding;
            SystemEvents.DisplaySettingsChanged += SystemEvents_DisplaySettingsChanged;
            SystemEvents.PowerModeChanged += SystemEvents_PowerModeChanged;

            _pollTimer = new System.Windows.Forms.Timer { Interval = 3500 };
            _pollTimer.Tick += PollTimer_Tick;
            UpdatePollTimerState();

            _logTimer = new System.Windows.Forms.Timer { Interval = 650 };
            _logTimer.Tick += LogTimer_Tick;

            _trimTimer = new System.Windows.Forms.Timer { Interval = 1800 };
            _trimTimer.Tick += (s, e) =>
            {
                _trimTimer.Stop();
                if (!Visible) TrimMemoryWorkingSet();
            };
        }

        private void EnsureMainUiBuilt()
        {
            if (_mainUiBuilt) return;
            _mainUiBuilt = true;
            Font = new Font("Microsoft YaHei UI", 9F);
            DoubleBuffered = true;
            if (Region == null) ApplyWindowRegion();
            BuildUi();
            if (_toastTimer == null)
            {
                _toastTimer = new System.Windows.Forms.Timer { Interval = 3200 };
                _toastTimer.Tick += (s, e) =>
                {
                    _toastTimer.Stop();
                    if (_lblToast != null) _lblToast.Text = "";
                };
            }
        }

        private void ToggleLanguage()
        {
            _config.Language = I18n.IsEnglish ? "zh" : "en";
            I18n.Apply(_config.Language);
            _config.Save();
            ApplyLanguageToUi();
            ShowToast(T("已切换为简体中文", "Switched to English"));
        }

        public void ApplyLanguageToUi()
        {
            if (_btnLang != null) { _btnLang.Text = I18n.IsEnglish ? "中" : "EN"; _btnLang.Invalidate(); }
            if (_btnRestore != null) { _btnRestore.Text = T("恢复", "Reset"); _btnRestore.Invalidate(); }
            if (_lblAutoGame != null) _lblAutoGame.Text = T("全自动", "Auto");
            if (_btnSettingsChip != null) { _btnSettingsChip.Text = _settingsOpen ? T("收起 ▴", "Hide ▴") : T("设置 ▾", "More ▾"); _btnSettingsChip.Invalidate(); }
            UpdateSetupCheckChip();

            if (_trayToggleItem != null) _trayToggleItem.Text = T("切换分辨率", "Toggle Stretch");
            if (_trayRestoreItem != null) _trayRestoreItem.Text = T("恢复桌面", "Restore Native");
            if (_trayPresetsMenu != null) _trayPresetsMenu.Text = T("快速方案", "Quick Presets");
            if (_trayCheckItem != null) _trayCheckItem.Text = T("首次体检", "Setup Check");
            if (_trayGuideItem != null) _trayGuideItem.Text = T("图文教程", "Visual Guide");
            if (_trayShowItem != null) _trayShowItem.Text = T("显示窗口", "Show Window");
            if (_trayExitItem != null) _trayExitItem.Text = T("退出", "Exit");

            if (!_mainUiBuilt) return;

            if (_settingsBuilt)
            {
                if (_lblDisplay != null) _lblDisplay.Text = T("屏幕", "Screen");
                if (_lblBridge != null) _lblBridge.Text = T("引导", "Bridge");
                if (_lblTarget != null) _lblTarget.Text = T("目标", "Target");
                if (_lblHkToggle != null) _lblHkToggle.Text = T("切换", "Toggle");
                if (_lblHkRestore != null) _lblHkRestore.Text = T("恢复", "Reset");
                if (_btnSaveHk != null) { _btnSaveHk.Text = T("保存", "Save"); _btnSaveHk.Invalidate(); }
                if (_lblAutoInGame != null) _lblAutoInGame.Text = T("对局自动切", "Match Auto");
                if (_lblAutoExit != null) _lblAutoExit.Text = T("随启动器退出", "Auto Exit");
                if (_lblSound != null) _lblSound.Text = T("提示音", "Beep SFX");
                if (_lblAutoStart != null) _lblAutoStart.Text = T("开机自启", "Startup");
                if (_lblVib != null) _lblVib.Text = T("鲜艳度", "Vibrance");
                if (_lblVibranceVal != null && !_vibranceSupported) _lblVibranceVal.Text = T("不支持", "N/A");
                if (_btnRestoreBak != null) { _btnRestoreBak.Text = T("还原配置", "Restore INI"); _btnRestoreBak.Invalidate(); }
                if (_cmbDisplay != null) PopulateDisplayDropdown();
                if (_settingsOpen) RefreshResolutionDropdowns();
                UpdateBindLauncherButton();
            }

            UpdateTooltips();
            UpdateActionButtons();
            UpdateLockIniButton();
            UpdateMonitorChip();
            UpdateModeButtons();
            if (_pnlStepBar != null) _pnlStepBar.Invalidate();
            Invalidate();
        }

        private void UpdateTooltips()
        {
            if (_toolTip == null) return;
            if (_btnCheck != null) _toolTip.SetToolTip(_btnCheck, T("首次配置 6 项一键体检（显卡缩放 / 满刷 / 锁定配置 / 监视器 / 日志 / 防裁切）与离线图文教程", "6-point first-time setup check & visual guide"));
            if (_btnLang != null) _toolTip.SetToolTip(_btnLang, T("切换界面语言 (中文 / English)", "Switch language (English / 中文)"));
            if (_pnlStepBar != null) _toolTip.SetToolTip(_pnlStepBar, T("点击一键切换带鱼屏 / 1080P / 2K / 4K / 经典拉伸方案", "Click to switch Ultrawide / 1080P / 2K / 4K / Classic presets"));
            if (_swAutoGame != null) _toolTip.SetToolTip(_swAutoGame, T("开启后：启动切引导、进局自动拉、回厅保填充、退游还原桌面", "Full auto: bridge on launch, stretch in match, restore on exit"));

            if (_settingsBuilt)
            {
                if (_btnMonitorChip != null) _toolTip.SetToolTip(_btnMonitorChip, T("即插即用监视器：单屏直接切换，双屏弹出列表选择主/副屏", "Generic PnP Monitor: click to toggle (multi-monitor menu supported)"));
                if (_btnRestoreBak != null) _toolTip.SetToolTip(_btnRestoreBak, T("将 GameUserSettings.ini 还原为锁定前的原始备份", "Restore GameUserSettings.ini from backup"));
                string matchTip = T("进对局自动切目标分辨率，回大厅自动切回引导分辨率", "Switch to target in match, revert to bridge in lobby");
                string exitTip = T("关闭游戏与启动器后自动退出程序", "Auto exit once both VALORANT and launcher close");
                string vibTip = _vibranceSupported
                    ? string.Format(T("进游戏自动拉高显卡数字振动 ({0})，退游自动恢复 {1}%，零延迟不碰游戏", "Boost GPU Digital Vibrance ({0}) in game, restore {1}% on exit"), _vibranceVendor, _config.VibranceDesktop)
                    : (string.Equals(_vibranceVendor, "Intel", StringComparison.OrdinalIgnoreCase)
                        ? T("当前屏幕由 Intel 核显输出，请在英特尔显卡控制中心调节饱和度", "Display is driven by Intel GPU — adjust saturation in Intel Graphics Command Center")
                        : T("支持 NVIDIA / AMD 显卡及混合显卡逐屏调节数字振动", "Supports NVIDIA / AMD GPUs & per-display hybrid graphics"));

                if (_swAutoInGame != null) _toolTip.SetToolTip(_swAutoInGame, matchTip);
                if (_lblAutoInGame != null) _toolTip.SetToolTip(_lblAutoInGame, matchTip);
                if (_swAutoExit != null) _toolTip.SetToolTip(_swAutoExit, exitTip);
                if (_lblAutoExit != null) _toolTip.SetToolTip(_lblAutoExit, exitTip);
                if (_swVibrance != null) _toolTip.SetToolTip(_swVibrance, vibTip);
                if (_lblVib != null) _toolTip.SetToolTip(_lblVib, vibTip);
                if (_sldVibrance != null) _toolTip.SetToolTip(_sldVibrance, vibTip);
            }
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
                _logWatcher.AttachLatest(true, true);
                _lastLogActiveUi = _logWatcher.IsConfirmedActive;
                _lastLogCandidateUi = _logWatcher.HasAnyCandidateLog;
                if (_logWatcher.LastKnownState != GameFlowState.None)
                {
                    _currentFlow = _logWatcher.LastKnownState;
                    if (_currentFlow == GameFlowState.InGame)
                    {
                        _currentDisplay = DisplayManager.GetCurrentMode(GetActiveDisplayDevice());
                        if (!IsAtMode(_config.StretchWidth, _config.StretchHeight))
                        {
                            SwitchToStretch();
                        }
                    }
                }
                if (Visible) Invalidate();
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
            if (_startMinimized) ShowInTaskbar = false;
            _appIcon = LoadAppIcon();
            Icon = _appIcon;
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
            finally { DeleteObject(hRgn); }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_allowInitialShow && Width > 0 && Height > 0) ApplyWindowRegion();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (!_mainUiBuilt) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            using (var path = RoundedButton.CreateRoundRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), UiScale.Pxf(11f)))
            using (var pen = new Pen(BorderSubtle, 1f))
            {
                g.DrawPath(pen, path);
            }

            // 精致版本胶囊徽章（v4.5）
            var verRect = new RectangleF(S(112), S(15), S(36), S(17));
            using (var vp = RoundedButton.CreateRoundRect(verRect, UiScale.Pxf(5f)))
            using (var vb = new SolidBrush(Color.FromArgb(24, 30, 44)))
            using (var vpen = new Pen(BorderSubtle, 1f))
            {
                g.FillPath(vb, vp);
                g.DrawPath(vpen, vp);
            }
            TextRenderer.DrawText(g, "v4.5", FontBadge, Rectangle.Round(verRect),
                TextSecondary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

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

            bool needLogDiagnostic = _valorantRunning && _config.AutoInGameSwitch && !IsSingle882Mode();
            bool logMissing = needLogDiagnostic && !_logWatcher.HasAnyCandidateLog;
            bool logReadOnly = needLogDiagnostic && !_logWatcher.IsConfirmedActive && _logWatcher.IsCandidateReadOnly;

            string gameLabel;
            Color gameColor;
            if (!_valorantRunning)
            {
                gameLabel = T("○ 待机", "○ Idle");
                gameColor = TextDim;
            }
            else if (_currentFlow == GameFlowState.InGame)
            {
                gameLabel = T("● 局内", "● In-Game");
                gameColor = AccentGreen;
            }
            else if (_currentFlow == GameFlowState.Pregame)
            {
                gameLabel = T("● 选人", "● Agent");
                gameColor = AccentGreen;
            }
            else if (_currentFlow == GameFlowState.MainMenu)
            {
                gameLabel = T("● 大厅", "● Lobby");
                gameColor = AccentGreen;
            }
            else if (logMissing)
            {
                gameLabel = T("⚠ 定位日志", "⚠ Locate Log");
                gameColor = AccentAmber;
            }
            else if (logReadOnly)
            {
                gameLabel = T("⚠ 日志只读", "⚠ Log R/O");
                gameColor = AccentAmber;
            }
            else if (needLogDiagnostic && _logWatcher.IsConfirmedActive)
            {
                gameLabel = T("● 已连日志", "● Log OK");
                gameColor = AccentGreen;
            }
            else
            {
                gameLabel = T("● 游戏中", "● Running");
                gameColor = AccentGreen;
            }

            if (_vibranceActive && !logMissing && !logReadOnly)
            {
                gameLabel += " · " + _config.VibranceInGame + "%";
            }
            _gameStatusRect = new Rectangle(px + pw + S(8), py, Width - (px + pw + S(28)), ph);
            TextRenderer.DrawText(g, gameLabel, FontSmall,
                _gameStatusRect,
                gameColor, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool clickable = _valorantRunning && _config.AutoInGameSwitch && !IsSingle882Mode() &&
                             (!_logWatcher.HasAnyCandidateLog || (!_logWatcher.IsConfirmedActive && _logWatcher.IsCandidateReadOnly));
            Cursor = (clickable && _gameStatusRect.Contains(e.Location)) ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && _valorantRunning && _config.AutoInGameSwitch && !IsSingle882Mode() &&
                (!_logWatcher.HasAnyCandidateLog || (!_logWatcher.IsConfirmedActive && _logWatcher.IsCandidateReadOnly)) &&
                _gameStatusRect.Contains(e.Location))
            {
                OnLocateLogClicked();
                return;
            }
            if (e.Button == MouseButtons.Left && e.Y < S(44))
            {
                ReleaseCapture();
                SendMessage(Handle, WM_NCLBUTTONDOWN, HTCAPTION, 0);
            }
            base.OnMouseDown(e);
        }

        private void OnLocateLogClicked()
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = T("选择无畏契约日志文件 (ShooterGame.log) 或配置文件 (GameUserSettings.ini)",
                              "Select VALORANT ShooterGame.log or GameUserSettings.ini");
                dlg.Filter = "VALORANT Log / Config|ShooterGame*.log;GameUserSettings.ini|All Files|*.*";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                string picked = dlg.FileName;
                // 若玩家此前误将 ShooterGame.log 设为只读导致游戏无法写入日志，自动清除该日志文件只读属性
                if (Path.GetFileName(picked).StartsWith("ShooterGame", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        var attrs = File.GetAttributes(picked);
                        if ((attrs & FileAttributes.ReadOnly) != 0)
                        {
                            File.SetAttributes(picked, attrs & ~FileAttributes.ReadOnly);
                        }
                    }
                    catch { }
                }

                RememberSavedDirHintFromIni(picked);
                _logWatcher.AttachLatest(false, true);
                if (_logWatcher.LastKnownState != GameFlowState.None)
                {
                    _currentFlow = _logWatcher.LastKnownState;
                }
                _lastLogActiveUi = _logWatcher.IsConfirmedActive;
                _lastLogCandidateUi = _logWatcher.HasAnyCandidateLog;
                if (Visible) Invalidate();

                ShowToast(_logWatcher.HasAnyCandidateLog
                    ? T("已挂接游戏日志，将自动检测大厅与对局", "Game log linked — match auto-switch active")
                    : T("未在该目录发现 Logs\\ShooterGame.log", "No Logs\\ShooterGame.log found in selected path"),
                    !_logWatcher.HasAnyCandidateLog);
            }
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
                                string.Format(T("已就绪 · {0} 切换 / {1} 恢复", "Ready · {0} Toggle / {1} Restore"),
                                    _config.HotkeyOneClick, _config.HotkeyRestore),
                                ToolTipIcon.None);
                        }
                        TrimMemoryWorkingSet();
                        ScheduleBackgroundTrim();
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

            _btnLang = new RoundedButton
            {
                Text = I18n.IsEnglish ? "中" : "EN",
                Font = FontBadge,
                Location = new Point(ClientSize.Width - S(112), S(11)),
                Size = new Size(S(30), S(24)),
                CornerRadius = 6,
                NormalColor = BgCard,
                HoverColor = BgInput,
                PressedColor = BgWindow,
                BorderLineColor = BorderSubtle,
                ForeColor = TextSecondary
            };
            _btnLang.Click += (s, e) => ToggleLanguage();
            Controls.Add(_btnLang);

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

            // 全宽一体化当前方案选择条（点击直接切换全档位快速方案，彻底消除重复按钮）
            _pnlStepBar = new Panel
            {
                Location = new Point(pad, S(78)),
                Size = new Size(w, S(34)),
                BackColor = Color.Transparent,
                Cursor = Cursors.Hand
            };
            _pnlStepBar.Paint += PnlStepBar_Paint;
            _pnlStepBar.MouseEnter += (s, e) => { _stepBarHover = true; _pnlStepBar.Invalidate(); };
            _pnlStepBar.MouseLeave += (s, e) => { _stepBarHover = false; _pnlStepBar.Invalidate(); };
            _pnlStepBar.Click += (s, e) => ShowQuickPresetsMenu(_pnlStepBar);
            Controls.Add(_pnlStepBar);

            // 核心高频双键同行（62% 主切键 + 38% 恢复键）
            int gap = S(10);
            int restoreW = S(114);
            int mainW = w - restoreW - gap;

            _btnMainAction = new RoundedButton
            {
                Text = T("切至 1280×882", "Switch 1280×882"),
                KeyBadge = _config.HotkeyOneClick,
                Font = new Font("Microsoft YaHei UI", 9.8F, FontStyle.Bold),
                Location = new Point(pad, S(122)),
                Size = new Size(mainW, S(48)),
                CornerRadius = 11,
                NormalColor = AccentBlue,
                HoverColor = AccentBlueHover,
                PressedColor = Color.FromArgb(40, 102, 210)
            };
            _btnMainAction.Click += (s, e) => TriggerSmartToggle();
            Controls.Add(_btnMainAction);

            _btnRestore = new RoundedButton
            {
                Text = T("恢复", "Reset"),
                KeyBadge = _config.HotkeyRestore,
                Font = new Font("Microsoft YaHei UI", 9.2F),
                Location = new Point(pad + mainW + gap, S(122)),
                Size = new Size(restoreW, S(48)),
                CornerRadius = 11,
                NormalColor = BgCard,
                HoverColor = BgInput,
                PressedColor = BgWindow,
                BorderLineColor = BorderSubtle,
                ForeColor = TextPrimary
            };
            _btnRestore.Click += (s, e) => RestoreNative(false);
            Controls.Add(_btnRestore);

            // 逻辑统一底栏：[全自动开关]  [● 配置体检 / 已就绪]  [设置 ▾]
            var pnlFoot = new Panel
            {
                Location = new Point(pad, S(182)),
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
                ShowToast(_swAutoGame.Checked ? T("已开启全自动联动", "Auto sync enabled") : T("已关闭全自动联动", "Auto sync disabled"));
            };
            pnlFoot.Controls.Add(_swAutoGame);

            _lblAutoGame = new Label
            {
                Text = T("全自动", "Auto"),
                ForeColor = TextSecondary,
                Font = FontSmall,
                AutoSize = true,
                Location = new Point(S(52), S(13)),
                BackColor = Color.Transparent
            };
            pnlFoot.Controls.Add(_lblAutoGame);

            int setW = S(66);
            int chkW = S(104);
            int rightEdge = pnlFoot.Width - S(8);

            _btnSettingsChip = new RoundedButton
            {
                Text = T("设置 ▾", "More ▾"),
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

            _btnCheck = new RoundedButton
            {
                Text = T("配置体检", "Setup Check"),
                ShowDot = true,
                DotColor = AccentAmber,
                Font = FontSmall,
                Location = new Point(rightEdge - setW - S(6) - chkW, S(7)),
                Size = new Size(chkW, S(28)),
                CornerRadius = 8,
                NormalColor = BgInput,
                HoverColor = Color.FromArgb(42, 50, 68),
                PressedColor = BgWindow,
                ForeColor = TextPrimary
            };
            _btnCheck.Click += (s, e) => OpenSetupCheckDialog();
            pnlFoot.Controls.Add(_btnCheck);

            _toolTip = new ToolTip { InitialDelay = 300 };
            UpdateTooltips();

            _lblToast = new Label
            {
                Text = "",
                Font = new Font("Microsoft YaHei UI", 8F),
                ForeColor = TextDim,
                Location = new Point(pad, S(232)),
                Size = new Size(w, S(18)),
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.Transparent
            };
            Controls.Add(_lblToast);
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
            int extraPx = _settingsHasMultiDisplayRow ? BaseDisplayRowExtraH : 0;
            int div1Y = S(122 + extraPx);
            int div2Y = S(220 + extraPx);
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
                    e.Graphics.DrawLine(dpen, S(12), div1Y, _pnlSettings.Width - S(12), div1Y);
                    e.Graphics.DrawLine(dpen, S(12), div2Y, _pnlSettings.Width - S(12), div2Y);
                }
            };
            Controls.Add(_pnlSettings);
            BuildSettingsPanel(_pnlSettings);
        }

        private void BuildSettingsPanel(Panel p)
        {
            int pad = S(12);
            int innerW = p.Width - pad * 2;
            int extraY = _settingsHasMultiDisplayRow ? BaseDisplayRowExtraH : 0;

            // 分组 A：显示与自定义（仅多屏显示屏幕下拉 + 分辨率 + 热键 + 两段/单段模式）
            if (_settingsHasMultiDisplayRow)
            {
                _lblDisplay = new Label
                {
                    Text = T("屏幕", "Screen"),
                    ForeColor = TextSecondary,
                    Font = FontSmall,
                    AutoSize = true,
                    Location = new Point(pad, S(16)),
                    BackColor = Color.Transparent
                };
                p.Controls.Add(_lblDisplay);

                _cmbDisplay = new ComboBox
                {
                    Location = new Point(S(54), S(12)),
                    Size = new Size(p.Width - S(54) - pad, S(24)),
                    BackColor = BgInput,
                    ForeColor = TextPrimary,
                    FlatStyle = FlatStyle.Flat,
                    DropDownStyle = ComboBoxStyle.DropDownList
                };
                _cmbDisplay.SelectedIndexChanged += (s, e) => OnDisplayTargetChanged();
                p.Controls.Add(_cmbDisplay);
                PopulateDisplayDropdown();
            }

            _lblBridge = new Label { Text = T("引导", "Bridge"), ForeColor = TextSecondary, Font = FontSmall, AutoSize = true, Location = new Point(pad, S(16 + extraY)), BackColor = Color.Transparent };
            p.Controls.Add(_lblBridge);
            _cmbBridgeRes = new ComboBox
            {
                Location = new Point(S(54), S(12 + extraY)),
                Size = new Size(S(96), S(24)),
                DropDownWidth = S(186),
                BackColor = BgInput,
                ForeColor = TextPrimary,
                FlatStyle = FlatStyle.Flat,
                DropDownStyle = ComboBoxStyle.DropDown
            };
            _cmbBridgeRes.SelectionChangeCommitted += (s, e) => OnResolutionComboPicked(_cmbBridgeRes, false);
            p.Controls.Add(_cmbBridgeRes);

            _lblTarget = new Label { Text = T("目标", "Target"), ForeColor = TextSecondary, Font = FontSmall, AutoSize = true, Location = new Point(S(158), S(16 + extraY)), BackColor = Color.Transparent };
            p.Controls.Add(_lblTarget);
            _cmbStretchRes = new ComboBox
            {
                Location = new Point(S(200), S(12 + extraY)),
                Size = new Size(p.Width - S(200) - pad, S(24)),
                DropDownWidth = S(186),
                BackColor = BgInput,
                ForeColor = TextPrimary,
                FlatStyle = FlatStyle.Flat,
                DropDownStyle = ComboBoxStyle.DropDown
            };
            _cmbStretchRes.SelectionChangeCommitted += (s, e) => OnResolutionComboPicked(_cmbStretchRes, true);
            p.Controls.Add(_cmbStretchRes);

            _lblHkToggle = new Label { Text = T("切换", "Toggle"), ForeColor = TextSecondary, Font = FontSmall, AutoSize = true, Location = new Point(pad, S(52 + extraY)), BackColor = Color.Transparent };
            p.Controls.Add(_lblHkToggle);
            _txtHkMain = new HotkeyTextBox
            {
                Text = _config.HotkeyOneClick,
                Location = new Point(S(54), S(48 + extraY)),
                Size = new Size(S(70), S(24)),
                BackColor = BgInput,
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle
            };
            p.Controls.Add(_txtHkMain);

            _lblHkRestore = new Label { Text = T("恢复", "Reset"), ForeColor = TextSecondary, Font = FontSmall, AutoSize = true, Location = new Point(S(130), S(52 + extraY)), BackColor = Color.Transparent };
            p.Controls.Add(_lblHkRestore);
            _txtHkRestore = new HotkeyTextBox
            {
                Text = _config.HotkeyRestore,
                Location = new Point(S(168), S(48 + extraY)),
                Size = new Size(S(70), S(24)),
                BackColor = BgInput,
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle
            };
            p.Controls.Add(_txtHkRestore);

            _btnSaveHk = new RoundedButton
            {
                Text = T("保存", "Save"),
                Font = FontSmallBold,
                Location = new Point(S(246), S(47 + extraY)),
                Size = new Size(p.Width - S(246) - pad, S(26)),
                CornerRadius = 7,
                NormalColor = AccentGreen,
                HoverColor = Color.FromArgb(24, 206, 146),
                PressedColor = Color.FromArgb(12, 156, 108)
            };
            _btnSaveHk.Click += (s, e) => SaveSettings();
            p.Controls.Add(_btnSaveHk);

            _btnMode882 = new RoundedButton
            {
                Text = T("当前：两段自动拉伸 · 点此切为单段直切", "Mode: 2-Step Auto · Click for 1-Step"),
                Font = FontSmall,
                Location = new Point(pad, S(84 + extraY)),
                Size = new Size(innerW, S(28)),
                CornerRadius = 7
            };
            _btnMode882.Click += (s, e) => SetStretchMode(!IsSingle882Mode());
            p.Controls.Add(_btnMode882);

            // 分组 B：自动化行为与鲜艳度（2×2 开关 + 鲜艳度滑块）
            int col2X = S(162);
            _swAutoInGame = new ToggleSwitch { Location = new Point(pad, S(132 + extraY)), Checked = _config.AutoInGameSwitch };
            _swAutoInGame.CheckedChanged += (s, e) =>
            {
                _config.AutoInGameSwitch = _swAutoInGame.Checked;
                _config.Save();
                UpdatePollTimerState();
                ShowToast(_swAutoInGame.Checked ? T("已开启对局自动切换", "Match auto-switch enabled") : T("已关闭对局自动切换", "Match auto-switch disabled"));
            };
            p.Controls.Add(_swAutoInGame);
            _lblAutoInGame = new Label { Text = T("对局自动切", "Match Auto"), ForeColor = TextSecondary, Font = FontSmall, AutoSize = true, Location = new Point(S(54), S(134 + extraY)), BackColor = Color.Transparent };
            p.Controls.Add(_lblAutoInGame);

            _swAutoExit = new ToggleSwitch { Location = new Point(col2X, S(132 + extraY)), Checked = _config.AutoExitWithLauncher };
            _swAutoExit.CheckedChanged += (s, e) =>
            {
                _config.AutoExitWithLauncher = _swAutoExit.Checked;
                _config.Save();
                UpdatePollTimerState();
                ShowToast(_swAutoExit.Checked ? T("已开启随启动器退出", "Auto exit enabled") : T("已关闭随启动器退出", "Auto exit disabled"));
            };
            p.Controls.Add(_swAutoExit);
            _lblAutoExit = new Label { Text = T("随启动器退出", "Auto Exit"), ForeColor = TextSecondary, Font = FontSmall, AutoSize = true, Location = new Point(col2X + S(42), S(134 + extraY)), BackColor = Color.Transparent };
            p.Controls.Add(_lblAutoExit);

            _swSound = new ToggleSwitch { Location = new Point(pad, S(162 + extraY)), Checked = _config.PlaySoundFeedback };
            _swSound.CheckedChanged += (s, e) => { _config.PlaySoundFeedback = _swSound.Checked; _config.Save(); };
            p.Controls.Add(_swSound);
            _lblSound = new Label { Text = T("提示音", "Beep SFX"), ForeColor = TextSecondary, Font = FontSmall, AutoSize = true, Location = new Point(S(54), S(164 + extraY)), BackColor = Color.Transparent };
            p.Controls.Add(_lblSound);

            _swAutoStart = new ToggleSwitch { Location = new Point(col2X, S(162 + extraY)), Checked = AppConfig.IsAutoStartEnabled() };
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
                    ShowToast(desired ? T("已开启开机自启", "Startup enabled") : T("已关闭开机自启", "Startup disabled"));
                }
            };
            p.Controls.Add(_swAutoStart);
            _lblAutoStart = new Label { Text = T("开机自启", "Startup"), ForeColor = TextSecondary, Font = FontSmall, AutoSize = true, Location = new Point(col2X + S(42), S(164 + extraY)), BackColor = Color.Transparent };
            p.Controls.Add(_lblAutoStart);

            var vibCap = VibranceManager.Probe(GetActiveDisplayDevice());
            _vibranceSupported = vibCap.Supported;
            _vibranceVendor = vibCap.VendorLabel ?? "";

            _swVibrance = new ToggleSwitch
            {
                Location = new Point(pad, S(192 + extraY)),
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
                    ShowToast(string.Format(T("鲜艳度联动已开启（局内 {0}% / 桌面 {1}%）", "Vibrance sync ON ({0}% in-game / {1}% desktop)"), _config.VibranceInGame, _config.VibranceDesktop));
                }
                else
                {
                    RestoreDesktopVibrance();
                    ShowToast(T("已关闭鲜艳度联动", "Vibrance sync OFF"));
                }
            };
            p.Controls.Add(_swVibrance);

            _lblVib = new Label
            {
                Text = T("鲜艳度", "Vibrance"),
                ForeColor = vibCap.Supported ? TextSecondary : TextDim,
                Font = FontSmall,
                AutoSize = true,
                Location = new Point(S(54), S(194 + extraY)),
                BackColor = Color.Transparent
            };
            p.Controls.Add(_lblVib);

            _sldVibrance = new FlatSlider
            {
                Location = new Point(S(106), S(191 + extraY)),
                Size = new Size(p.Width - S(158), S(22)),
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
                if (_config.AutoVibrance && _valorantRunning) ApplyInGameVibrance();
                ShowToast(T("局内鲜艳度已设为 ", "In-game vibrance: ") + _config.VibranceInGame + "%");
            };
            p.Controls.Add(_sldVibrance);

            _lblVibranceVal = new Label
            {
                Text = vibCap.Supported ? (_config.VibranceInGame + "%") : T("不支持", "N/A"),
                ForeColor = vibCap.Supported ? TextPrimary : TextDim,
                Font = vibCap.Supported ? FontPill : FontSmall,
                Location = new Point(p.Width - pad - S(42), S(192 + extraY)),
                Size = new Size(S(42), S(20)),
                TextAlign = ContentAlignment.MiddleRight,
                BackColor = Color.Transparent
            };
            p.Controls.Add(_lblVibranceVal);

            // 分组 C：三枚紧凑等宽工具键（绑启动器 | 监视器 | 还原配置）
            int tGap = S(6);
            int tBtnW = (innerW - tGap * 2) / 3;
            int toolY = S(230 + extraY);

            _btnBindLauncher = new RoundedButton
            {
                Text = T("绑启动器", "Bind"),
                ShowDot = true,
                DotColor = AccentAmber,
                Font = FontSmall,
                Location = new Point(pad, toolY),
                Size = new Size(tBtnW, S(28)),
                CornerRadius = 7,
                NormalColor = BgInput,
                HoverColor = Color.FromArgb(44, 52, 72),
                PressedColor = BgWindow,
                ForeColor = TextPrimary
            };
            _btnBindLauncher.Click += (s, e) => OnBindLauncherClicked();
            p.Controls.Add(_btnBindLauncher);

            _btnMonitorChip = new RoundedButton
            {
                Text = T("监视器", "Monitor"),
                ShowDot = true,
                DotColor = AccentGreen,
                Font = FontSmall,
                Location = new Point(pad + tBtnW + tGap, toolY),
                Size = new Size(tBtnW, S(28)),
                CornerRadius = 7,
                NormalColor = BgInput,
                HoverColor = Color.FromArgb(44, 52, 72),
                PressedColor = BgWindow,
                ForeColor = TextPrimary
            };
            _btnMonitorChip.Click += (s, e) => OnMonitorChipClicked();
            p.Controls.Add(_btnMonitorChip);

            _btnRestoreBak = new RoundedButton
            {
                Text = T("还原配置", "Restore INI"),
                Font = FontSmall,
                Location = new Point(pad + (tBtnW + tGap) * 2, toolY),
                Size = new Size(innerW - (tBtnW + tGap) * 2, S(28)),
                CornerRadius = 7,
                NormalColor = BgInput,
                HoverColor = Color.FromArgb(44, 52, 72),
                PressedColor = BgWindow,
                ForeColor = TextSecondary
            };
            _btnRestoreBak.Click += (s, e) => RestoreAllIniBackups();
            p.Controls.Add(_btnRestoreBak);

            UpdateTooltips();
            UpdateMonitorChip();
            UpdateModeButtons();
        }

        private void PopulateDisplayDropdown()
        {
            if (_cmbDisplay == null) return;
            _suppressDisplayComboEvent = true;
            try
            {
                _displays = DisplayManager.GetAllDisplays();
                _cmbDisplay.Items.Clear();
                // 第 0 项：自动跟随游戏窗口所在屏幕（解决笔记本外接显示器扩展模式下切错屏的痛点）
                _cmbDisplay.Items.Add(T("自动（跟随游戏屏幕）", "Auto (Follow Game)"));

                string configured = string.IsNullOrWhiteSpace(_config.TargetDisplayDevice) ? "" : _config.TargetDisplayDevice.Trim();
                int selectedIdx = 0;
                for (int i = 0; i < _displays.Count; i++)
                {
                    _cmbDisplay.Items.Add(_displays[i].DisplayLabel);
                    if (!string.IsNullOrEmpty(configured) &&
                        string.Equals(_displays[i].DeviceName, configured, StringComparison.OrdinalIgnoreCase))
                    {
                        selectedIdx = i + 1;
                    }
                }
                if (_cmbDisplay.Items.Count > 0) _cmbDisplay.SelectedIndex = selectedIdx;
            }
            finally { _suppressDisplayComboEvent = false; }
        }

        private void OnDisplayTargetChanged()
        {
            if (_suppressDisplayComboEvent || _cmbDisplay == null) return;
            int idx = _cmbDisplay.SelectedIndex;
            if (idx < 0) return;

            string chosenLabel;
            if (idx == 0)
            {
                _config.TargetDisplayDevice = "";
                chosenLabel = T("自动（跟随游戏屏幕）", "Auto (Follow Game)");
            }
            else
            {
                int dIdx = idx - 1;
                if (dIdx < 0 || dIdx >= _displays.Count) return;
                var chosen = _displays[dIdx];
                _config.TargetDisplayDevice = chosen.DeviceName;
                chosenLabel = chosen.DisplayLabel;
            }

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
            ShowToast(T("已切换目标屏幕：", "Target display: ") + chosenLabel);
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
            int totalH = _pnlStepBar.Height;
            var outer = new RectangleF(0.5f, 0.5f, totalW - 1.5f, totalH - 1.5f);

            using (var path = RoundedButton.CreateRoundRect(outer, UiScale.Pxf(9f)))
            using (var br = new SolidBrush(_stepBarHover ? Color.FromArgb(26, 33, 48) : BgCard))
            using (var pen = new Pen(_stepBarHover ? AccentBlue : BorderSubtle, 1f))
            {
                g.FillPath(br, path);
                g.DrawPath(pen, path);
            }

            int dropW = S(26);
            int contentW = totalW - dropW;

            if (singleMode)
            {
                string label = string.Format(T("{0}×{1}  ·  单段直切", "{0}×{1}  ·  1-Step"), _config.StretchWidth, _config.StretchHeight);
                TextRenderer.DrawText(g, label, at882 ? FontSmallBold : FontSmall,
                    new Rectangle(S(12), 0, contentW - S(12), totalH),
                    at882 ? AccentRed : TextPrimary,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            else
            {
                int pillW = (contentW - S(34)) / 2;
                int pillH = S(22);
                int pillY = (totalH - pillH) / 2;

                DrawStepBox(g, new RectangleF(S(6), pillY, pillW, pillH),
                    string.Format("{0}×{1}", _config.BridgeWidth, _config.BridgeHeight), at882, AccentAmber);

                TextRenderer.DrawText(g, "→", FontArrow, new Rectangle(S(6) + pillW, 0, S(22), totalH),
                    at882 ? AccentRed : TextDim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

                DrawStepBox(g, new RectangleF(S(28) + pillW, pillY, pillW, pillH),
                    string.Format("{0}×{1}", _config.StretchWidth, _config.StretchHeight), at960, AccentRed);
            }

            // 右侧优雅下拉指示箭头
            TextRenderer.DrawText(g, "▾", FontSmall, new Rectangle(totalW - dropW, 0, dropW - S(4), totalH),
                _stepBarHover ? TextPrimary : TextSecondary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        private static void DrawStepBox(Graphics g, RectangleF rect, string text, bool active, Color activeColor)
        {
            if (active)
            {
                using (var path = RoundedButton.CreateRoundRect(rect, UiScale.Pxf(6f)))
                using (var br = new SolidBrush(Color.FromArgb(34, activeColor)))
                using (var pen = new Pen(activeColor, 1f))
                {
                    g.FillPath(br, path);
                    g.DrawPath(pen, path);
                }
            }
            TextRenderer.DrawText(g, text, active ? FontSmallBold : FontSmall,
                Rectangle.Round(rect), active ? TextPrimary : TextSecondary,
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
            _btnSettingsChip.Text = _settingsOpen ? T("收起 ▴", "Hide ▴") : T("设置 ▾", "More ▾");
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
            var menu = new ContextMenuStrip
            {
                BackColor = Color.FromArgb(20, 24, 34),
                ForeColor = TextPrimary,
                ShowImageMargin = true
            };
            bool trayStyled = false;
            _trayToggleItem = new ToolStripMenuItem(T("切换分辨率", "Toggle Stretch"), null, (s, e) => TriggerSmartToggle());
            _trayRestoreItem = new ToolStripMenuItem(T("恢复桌面", "Restore Native"), null, (s, e) => RestoreNative(false));
            _trayPresetsMenu = new ToolStripMenuItem(T("快速方案", "Quick Presets"));
            _trayCheckItem = new ToolStripMenuItem(T("首次体检", "Setup Check"), null, (s, e) => { ShowFromTray(); OpenSetupCheckDialog(); });
            _trayGuideItem = new ToolStripMenuItem(T("图文教程", "Visual Guide"), null, (s, e) => OpenVisualGuide());
            _trayShowItem = new ToolStripMenuItem(T("显示窗口", "Show Window"), null, (s, e) => ShowFromTray());
            _trayExitItem = new ToolStripMenuItem(T("退出", "Exit"), null, (s, e) =>
            {
                RestoreNative(true);
                RestoreDesktopVibrance();
                _forceExit = true;
                Close();
            });

            menu.Items.Add(_trayToggleItem);
            menu.Items.Add(_trayRestoreItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_trayPresetsMenu);
            menu.Opening += (s, e) =>
            {
                if (!trayStyled)
                {
                    trayStyled = true;
                    menu.Renderer = SharedMenuRenderer;
                    menu.Font = FontSmall;
                }
                RebuildTrayPresetsMenu();
            };
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_trayCheckItem);
            menu.Items.Add(_trayGuideItem);
            menu.Items.Add(_trayShowItem);
            menu.Items.Add(_trayExitItem);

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
                var hdr = new ToolStripMenuItem(T("本机可用方案", "Available on This Display")) { Enabled = false };
                targetItems.Add(hdr);

                for (int i = 0; i < available.Count; i++)
                {
                    var p = available[i];
                    string hzText = p.IsFullRefresh
                        ? string.Format("{0}Hz", p.EffectiveHz)
                        : string.Format(T("{0}Hz 降刷", "{0}Hz Low Hz"), p.EffectiveHz);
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
                var hdrMiss = new ToolStripMenuItem(T("推荐在显卡添加（当前未创建）", "Recommended (Add in GPU Driver)")) { Enabled = false };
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
                            ? string.Format(T("请在显卡控制面板按 {0}Hz 添加 {1}×{2}", "Add {1}×{2} @{0}Hz in GPU driver"), captured.DisplayMaxHz, captured.BridgeWidth, captured.BridgeHeight)
                            : string.Format(T("请在显卡按 {0}Hz 添加 {1}×{2} 与 {3}×{4}", "Add {1}×{2} & {3}×{4} @{0}Hz in GPU driver"),
                                captured.DisplayMaxHz, captured.BridgeWidth, captured.BridgeHeight, captured.StretchWidth, captured.StretchHeight);
                        ShowToast(tip, true);
                        if (!Visible && _trayIcon != null) _trayIcon.ShowBalloonTip(3200, "ValoStretch", tip, ToolTipIcon.Info);
                    };
                    targetItems.Add(item);
                    shown++;
                }
            }

            var maxMode = DisplayManager.GetMaxPhysicalMode(dev);
            if (maxMode != null && maxMode.Height < 1440 && !DisplayManager.IsUltrawide(maxMode.Width, maxMode.Height))
            {
                if (targetItems.Count > 0) targetItems.Add(new ToolStripSeparator());
                var highResRef = new ToolStripMenuItem(T("2K / 4K / 带鱼屏推荐参考", "2K / 4K / Ultrawide Reference"));
                highResRef.DropDownItems.Add(new ToolStripMenuItem("[2K 4:3]  2096×1440 → 1920×1440") { Enabled = false });
                highResRef.DropDownItems.Add(new ToolStripMenuItem("[2K 5:4]  2096×1440 → 1800×1440") { Enabled = false });
                highResRef.DropDownItems.Add(new ToolStripMenuItem("[2.5K 16:10]  2324×1600 → 2132×1600") { Enabled = false });
                highResRef.DropDownItems.Add(new ToolStripMenuItem("[4K 4:3]  3136×2160 → 2880×2160") { Enabled = false });
                highResRef.DropDownItems.Add(new ToolStripMenuItem(T("[带鱼 1440P]  2560×1440 (免二段) / 2096→1920", "[UW 1440p]  2560×1440 (1-Step) / 2096→1920")) { Enabled = false });
                highResRef.DropDownItems.Add(new ToolStripMenuItem(T("[带鱼 1080P]  1920×1080 (免二段) / 1568→1440", "[UW 1080p]  1920×1080 (1-Step) / 1568→1440")) { Enabled = false });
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
            RecalculateIniLockState();
            UpdateLockIniButton();
            RefreshAllStates(false);
            string msg = _iniNeedsResSync
                ? T("方案已切，建议点「更新配置」防画面裁切", "Preset changed — click Sync Config to prevent cropping")
                : (T("方案已切换：", "Preset: ") + label);
            if (Visible) ShowToast(msg, _iniNeedsResSync);
            else if (_trayIcon != null) _trayIcon.ShowBalloonTip(1400, "ValoStretch", msg, ToolTipIcon.None);
        }

        private void HideToTray(bool showBalloon)
        {
            Hide();
            if (showBalloon)
            {
                _trayIcon.ShowBalloonTip(1200, "ValoStretch", T("已最小化到托盘", "Minimized to tray"), ToolTipIcon.None);
            }
            _pnpMonitors.Clear();
            _iniFiles.Clear();
            _displays.Clear();
            TrimMemoryWorkingSet();
        }

        private void ShowFromTray()
        {
            _allowInitialShow = true;
            EnsureMainUiBuilt();
            if (Region == null) ApplyWindowRegion();
            if (!ShowInTaskbar) ShowInTaskbar = true;
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
            BringToFront();
            RefreshAllStates(false);
            RefreshExternalStatesAsync();
        }

        private void OpenSetupCheckDialog()
        {
            using (var dlg = new SetupCheckForm(
                _config,
                _customGameRoot,
                GetActiveDisplayDevice,
                OnLockIniClicked,
                anchor => OnMonitorChipClicked(anchor),
                OnLocateLogClicked,
                ApplyQuickPreset,
                OpenVisualGuide))
            {
                dlg.ShowDialog(this);
            }
            RefreshAllStates(true);
            ScheduleBackgroundTrim();
        }

        private void OpenVisualGuide()
        {
            try
            {
                string dev = GetActiveDisplayDevice();
                var phys = DisplayManager.GetMaxPhysicalMode(dev);
                var gpu = DisplayManager.GetDisplayGpuInfo(dev);
                int w = phys != null ? phys.Width : 1920;
                int h = phys != null ? phys.Height : 1080;
                int hz = phys != null ? phys.RefreshRate : 60;
                bool isUw = DisplayManager.IsUltrawide(w, h);
                bool multi = false;
                try { multi = Screen.AllScreens.Length > 1; } catch { }
                int dpi = (int)Math.Round(UiScale.Factor * 100f);

                string gpuCode = "nv";
                if (gpu != null && string.Equals(gpu.ActiveVendor, "AMD", StringComparison.OrdinalIgnoreCase)) gpuCode = "amd";
                else if (gpu != null && string.Equals(gpu.ActiveVendor, "Intel", StringComparison.OrdinalIgnoreCase)) gpuCode = "intel";
                int hybridFlag = (gpu != null && gpu.IsHybridGraphics) ? 1 : 0;

                string tier = isUw
                    ? (h >= 1600 ? "uw1600" : (h >= 1440 ? "uw1440" : "uw1080"))
                    : (h >= 2160 ? "4k" : (h == 1600 ? "25k" : (h >= 1440 ? "2k" : (h >= 1080 ? "1080p" : "classic"))));

                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                string parentDir = Directory.GetParent(baseDir.TrimEnd('\\', '/')) != null
                    ? Directory.GetParent(baseDir.TrimEnd('\\', '/')).FullName : "";
                string[] localCands = new[]
                {
                    Path.Combine(baseDir, "使用教程（双击打开）.html"),
                    Path.Combine(parentDir, "使用教程（双击打开）.html"),
                    _config != null ? _config.GuideHtmlPath : null
                };

                for (int i = 0; i < localCands.Length; i++)
                {
                    string cand = localCands[i];
                    if (string.IsNullOrEmpty(cand) || !File.Exists(cand)) continue;
                    string candDir = Path.GetDirectoryName(cand);
                    if (!string.IsNullOrEmpty(candDir) && Directory.Exists(Path.Combine(candDir, "assets")))
                    {
                        string uri = new Uri(cand).AbsoluteUri + string.Format(
                            "#gpu={0}&hybrid={1}&tier={2}&w={3}&h={4}&hz={5}&multi={6}&dpi={7}&lang={8}",
                            gpuCode, hybridFlag, tier, w, h, hz, multi ? 1 : 0, dpi, I18n.IsEnglish ? "en" : "zh");
                        if (TryOpenUrlInDefaultBrowser(uri)) return;
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                        {
                            FileName = cand,
                            UseShellExecute = true
                        });
                        return;
                    }
                }

                // 在线回退：按当前显卡自动定位到 GitHub 对应章节
                string onlineUrl;
                if (I18n.IsEnglish)
                {
                    string anchor = hybridFlag == 1 ? "#hybrid-graphics-laptops-amd-igpu-output--nvidia-dgpu--intel-igpu--nvidia-dgpu"
                        : (gpuCode == "intel" ? "#intel-integrated-graphics--intel-arc"
                        : (gpuCode == "amd" ? "#amd-radeon" : "#2-enable-gpu-full-screen-scaling-required"));
                    onlineUrl = "https://github.com/d3m0nz0317-sudo/ValoStretch/blob/main/docs/GUIDE_EN.md" + anchor;
                }
                else
                {
                    string anchor = hybridFlag == 1 ? "#4-混合显卡笔记本重点amd-核显默认输出--nvidia-独显游戏渲染--intel-核显--n-卡"
                        : (gpuCode == "intel" ? "#3-intel-核显--intel-arc-独显"
                        : (gpuCode == "amd" ? "#2-amd-显卡" : "#二显卡驱动全屏缩放设置必须先开"));
                    onlineUrl = "https://github.com/d3m0nz0317-sudo/ValoStretch/blob/main/docs/GUIDE_ZH.md" + anchor;
                }
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = onlineUrl,
                    UseShellExecute = true
                });
            }
            catch { }
        }

        private static bool TryOpenUrlInDefaultBrowser(string uri)
        {
            try
            {
                string progId = null;
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice", false))
                {
                    if (k != null) progId = k.GetValue("ProgId") as string;
                }
                if (string.IsNullOrEmpty(progId)) return false;

                string cmd = null;
                using (var k = Registry.ClassesRoot.OpenSubKey(progId + @"\shell\open\command", false))
                {
                    if (k != null) cmd = k.GetValue(null) as string;
                }
                if (string.IsNullOrEmpty(cmd)) return false;

                string exePath;
                if (cmd.StartsWith("\""))
                {
                    int endQ = cmd.IndexOf('"', 1);
                    if (endQ <= 1) return false;
                    exePath = cmd.Substring(1, endQ - 1);
                }
                else
                {
                    int sp = cmd.IndexOf(' ');
                    exePath = sp > 0 ? cmd.Substring(0, sp) : cmd;
                }
                if (!File.Exists(exePath)) return false;

                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = "\"" + uri + "\"",
                    UseShellExecute = false
                });
                return true;
            }
            catch { return false; }
        }

        private void UpdateSetupCheckChip()
        {
            if (_btnCheck == null) return;
            bool monDisabled = false;
            for (int i = 0; i < _pnpMonitors.Count; i++)
            {
                if (!_pnpMonitors[i].IsEnabled) { monDisabled = true; break; }
            }
            bool ready = _iniAllLocked && !_iniNeedsResSync && monDisabled;
            _btnCheck.Text = ready ? T("已就绪", "Ready") : T("配置体检", "Setup Check");
            _btnCheck.DotColor = ready ? AccentGreen : AccentAmber;
            _btnCheck.Invalidate();
        }

        private static void TrimMemoryWorkingSet()
        {
            try
            {
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, true, true);
                GC.WaitForPendingFinalizers();
                IntPtr proc = GetCurrentProcess();
                bool ok = false;
                try { ok = K32EmptyWorkingSet(proc); } catch { }
                if (!ok) SetProcessWorkingSetSize(proc, new IntPtr(-1), new IntPtr(-1));
            }
            catch { }
        }

        private void SystemEvents_SessionEnding(object sender, SessionEndingEventArgs e)
        {
            if (_isInStretchedSession)
            {
                string dev = _lastStretchedDevice ?? GetActiveDisplayDevice();
                int nw = _lastStretchedNativeMode != null ? _lastStretchedNativeMode.Width : _config.NativeWidth;
                int nh = _lastStretchedNativeMode != null ? _lastStretchedNativeMode.Height : _config.NativeHeight;
                int nhz = _lastStretchedNativeMode != null ? _lastStretchedNativeMode.RefreshRate : _config.NativeHz;
                DisplayManager.SwitchResolution(nw, nh, nhz, false, dev);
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
                    if (IsDisposed) return;
                    if (_cmbDisplay != null && _settingsOpen) PopulateDisplayDropdown();
                    if (Visible) UpdateDisplayUiOnly();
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
            _logWatcher.Reset();
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                if (_trayIcon.ContextMenuStrip != null) _trayIcon.ContextMenuStrip.Dispose();
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            if (_appIcon != null)
            {
                _appIcon.Dispose();
                _appIcon = null;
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

        private void ApplyInGameVibrance()
        {
            if (!_config.AutoVibrance) return;
            string dev = GetActiveDisplayDevice();
            if (VibranceManager.SetVibrancePercent(_config.VibranceInGame, dev))
            {
                _vibranceActive = true;
                _lastVibranceDevice = dev;
                if (Visible) Invalidate();
            }
        }

        private void RestoreDesktopVibrance()
        {
            if (!_vibranceActive) return;
            VibranceManager.SetVibrancePercent(_config.VibranceDesktop, _lastVibranceDevice ?? GetActiveDisplayDevice());
            _vibranceActive = false;
            _lastVibranceDevice = null;
            if (Visible) Invalidate();
        }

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
            if (!_mainUiBuilt || !Visible) return;

            UpdateActionButtons();
            if (_pnlStepBar != null) _pnlStepBar.Invalidate();
            Invalidate();
        }

        private void RefreshAllStates(bool includeExternalScan)
        {
            _currentDisplay = DisplayManager.GetCurrentMode(GetActiveDisplayDevice());
            if (!_mainUiBuilt) return;
            if (includeExternalScan) RefreshExternalStatesAsync();
            if (_settingsOpen) RefreshResolutionDropdowns();
            UpdateActionButtons();
            UpdateModeButtons();
            if (_pnlStepBar != null) _pnlStepBar.Invalidate();
            Invalidate();
        }

        private void RefreshExternalStatesAsync()
        {
            int seq = Interlocked.Increment(ref _externalScanSeq);
            string customRoot = _customGameRoot;
            string savedHint = _config != null ? _config.SavedDirHint : null;
            bool needBindStatus = (_btnBindLauncher != null);

            Task.Run(() =>
            {
                var monitors = MonitorDeviceHelper.QueryMonitors();
                var inis = ValorantConfigHelper.FindConfigFiles(customRoot, savedHint);
                int bw = _config != null ? _config.BridgeWidth : 0;
                int bh = _config != null ? _config.BridgeHeight : 0;
                int lockedCount = 0;
                bool needsSync = false;
                for (int i = 0; i < inis.Count; i++)
                {
                    var info = ValorantConfigHelper.Inspect(inis[i]);
                    if (info.IsLockedForStretch)
                    {
                        lockedCount++;
                        if (!info.MatchesBridgeResolution(bw, bh)) needsSync = true;
                    }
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
                        _iniNeedsResSync = allLocked && needsSync;
                        if (inis.Count > 0) RememberSavedDirHintFromIni(inis[0]);
                        UpdateLockIniButton();
                        UpdateMonitorChip();
                        UpdateSetupCheckChip();
                        if (bindStatus != null && _btnBindLauncher != null)
                        {
                            ApplyBindLauncherButtonState(bindStatus.IsBound);
                        }
                    }));
                }
                catch { }
            });
        }

        private void RememberSavedDirHintFromIni(string iniPath)
        {
            string savedDir = GameLogWatcher.ExtractSavedDirFromConfigPath(iniPath);
            if (!string.IsNullOrWhiteSpace(savedDir) &&
                !string.Equals(savedDir, _config.SavedDirHint, StringComparison.OrdinalIgnoreCase))
            {
                _config.SavedDirHint = savedDir;
                _logWatcher.SetSavedDirHint(savedDir);
                try { _config.Save(); } catch { }
            }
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
                        ShowToast(string.Format(T("{0} 仅 {1}Hz (降刷)，已配引导 {2}", "{0} runs at {1}Hz (reduced), paired {2}"), cleanKey, health.MaxModeHz, rec.ResolutionKey), true);
                    }
                    else if (rec.TargetNativelySupportsFill)
                    {
                        ShowToast(string.Format(T("{0} 原生支持填充，点保存即可单段直切", "{0} natively supports Fill, Save for 1-step"), cleanKey));
                    }
                    else if (rec.ExistsInSystem && string.Equals(rec.ResolutionKey, rec.IdealKey, StringComparison.OrdinalIgnoreCase))
                    {
                        ShowToast(string.Format(T("已自动配对最快引导 {0} · {1}Hz", "Auto-paired fastest bridge {0} · {1}Hz"), rec.ResolutionKey, rec.RefreshRate), !rec.IsFullRefresh);
                    }
                    else if (rec.ExistsInSystem)
                    {
                        ShowToast(string.Format(T("已暂配 {0} (推荐显卡新建 {1})", "Paired {0} (recommend adding {1})"), rec.ResolutionKey, rec.IdealKey), true);
                    }
                    else
                    {
                        ShowToast(string.Format(T("建议在显卡添加引导 {0}", "Recommend adding bridge {0} in GPU driver"), rec.IdealKey), true);
                    }
                    return;
                }

                if (health.Exists && !health.IsFullRefresh)
                {
                    ShowToast(string.Format(T("{0} 仅支持 {1}Hz（低于最高 {2}Hz）", "{0} capped at {1}Hz (below {2}Hz)"), cleanKey, health.MaxModeHz, health.DisplayMaxHz), true);
                }
                else if (!DisplayManager.SupportsNativeFill(w, h))
                {
                    ShowToast(string.Format(T("注意：{0} 比例小于 1.45，游戏内可能不支持填充", "Note: {0} ratio < 1.45 may not allow Fill"), cleanKey), true);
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
                return string.Format(T("{0}  ·  {1}Hz 降刷", "{0}  ·  {1}Hz Low"), m.ResolutionKey, m.RefreshRate);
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
            if (_btnMainAction == null || _btnRestore == null) return;
            string hkMain = string.IsNullOrWhiteSpace(_config.HotkeyOneClick) || _config.HotkeyOneClick == "无" ||
                            string.Equals(_config.HotkeyOneClick, "None", StringComparison.OrdinalIgnoreCase) ? "" : _config.HotkeyOneClick;
            string hkRestore = string.IsNullOrWhiteSpace(_config.HotkeyRestore) || _config.HotkeyRestore == "无" ||
                               string.Equals(_config.HotkeyRestore, "None", StringComparison.OrdinalIgnoreCase) ? "" : _config.HotkeyRestore;

            _btnMainAction.KeyBadge = hkMain;
            _btnRestore.KeyBadge = hkRestore;

            if (IsSingle882Mode())
            {
                _btnMainAction.Text = string.Format(T("切至 {0}×{1}", "Switch {0}×{1}"), _config.StretchWidth, _config.StretchHeight);
                _btnMainAction.NormalColor = AccentRed;
                _btnMainAction.HoverColor = AccentRedHover;
            }
            else if (IsAtMode(_config.BridgeWidth, _config.BridgeHeight))
            {
                _btnMainAction.Text = string.Format(T("切至 {0}×{1}", "Switch {0}×{1}"), _config.StretchWidth, _config.StretchHeight);
                _btnMainAction.NormalColor = AccentRed;
                _btnMainAction.HoverColor = AccentRedHover;
            }
            else if (IsAtMode(_config.StretchWidth, _config.StretchHeight))
            {
                _btnMainAction.Text = string.Format(T("回到 {0}×{1}", "Back to {0}×{1}"), _config.BridgeWidth, _config.BridgeHeight);
                _btnMainAction.NormalColor = AccentPurple;
                _btnMainAction.HoverColor = AccentPurpleHover;
            }
            else
            {
                _btnMainAction.Text = string.Format(T("切至 {0}×{1}", "Switch {0}×{1}"), _config.BridgeWidth, _config.BridgeHeight);
                _btnMainAction.NormalColor = AccentBlue;
                _btnMainAction.HoverColor = AccentBlueHover;
            }
            _btnMainAction.Invalidate();
            _btnRestore.Invalidate();
        }

        private void UpdateLockIniButton()
        {
            UpdateSetupCheckChip();
        }

        private void RecalculateIniLockState()
        {
            int locked = 0;
            bool needsSync = false;
            int bw = _config != null ? _config.BridgeWidth : 0;
            int bh = _config != null ? _config.BridgeHeight : 0;
            for (int i = 0; i < _iniFiles.Count; i++)
            {
                var info = ValorantConfigHelper.Inspect(_iniFiles[i]);
                if (info.IsLockedForStretch)
                {
                    locked++;
                    if (!info.MatchesBridgeResolution(bw, bh)) needsSync = true;
                }
            }
            _iniAllLocked = _iniFiles.Count > 0 && locked == _iniFiles.Count;
            _iniNeedsResSync = _iniAllLocked && needsSync;
        }

        private void UpdateMonitorChip()
        {
            if (_btnMonitorChip == null) return;
            if (_pnpMonitors.Count == 0)
            {
                _btnMonitorChip.Text = T("监视器", "Monitor");
                _btnMonitorChip.DotColor = TextDim;
            }
            else if (_pnpMonitors.Count == 1)
            {
                _btnMonitorChip.Text = _pnpMonitors[0].IsEnabled ? T("监视器", "Monitor") : T("已禁用", "Disabled");
                _btnMonitorChip.DotColor = _pnpMonitors[0].IsEnabled ? AccentAmber : AccentGreen;
            }
            else
            {
                MonitorDeviceInfo primary = _pnpMonitors[0];
                for (int i = 0; i < _pnpMonitors.Count; i++)
                {
                    if (_pnpMonitors[i].IsPrimary) { primary = _pnpMonitors[i]; break; }
                }
                _btnMonitorChip.Text = primary.IsEnabled ? T("监视器 ▾", "Monitor ▾") : T("已禁用 ▾", "Disabled ▾");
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
                _btnBindLauncher.Text = T("已绑启动", "Bound");
                _btnBindLauncher.DotColor = AccentGreen;
            }
            else
            {
                _btnBindLauncher.Text = T("绑启动器", "Bind");
                _btnBindLauncher.DotColor = AccentAmber;
            }
            _btnBindLauncher.Invalidate();
        }

        private void UpdateModeButtons()
        {
            if (_btnMode882 == null) return;
            bool single = IsSingle882Mode();

            string bridgeTag = (_config.BridgeHeight == 1080 || _config.BridgeHeight == 1440 || _config.BridgeHeight == 1600 || _config.BridgeHeight == 2160)
                ? _config.BridgeWidth.ToString()
                : _config.BridgeHeight.ToString();
            _btnMode882.Text = single
                ? string.Format(T("当前：单段直切 ({0}) · 点此恢复两段", "Mode: 1-Step ({0}) · Click for 2-Step"), bridgeTag)
                : T("当前：两段自动拉伸 · 点此切为单段直切", "Mode: 2-Step Auto · Click for 1-Step");
            _btnMode882.NormalColor = single ? Color.FromArgb(62, 28, 38) : BgInput;
            _btnMode882.HoverColor = single ? Color.FromArgb(84, 36, 48) : Color.FromArgb(44, 52, 72);
            _btnMode882.BorderLineColor = single ? AccentRed : BorderSubtle;
            _btnMode882.ForeColor = single ? Color.FromArgb(254, 205, 211) : TextSecondary;
            _btnMode882.Invalidate();
        }

        private void OnBindLauncherClicked()
        {
            var st = LauncherBinder.GetStatus();
            string msg;

            if (st.IsBound)
            {
                var confirm = MessageBox.Show(this,
                    T("确定解绑并还原桌面原版游戏快捷方式？", "Unbind and restore the original desktop game shortcut?"),
                    "ValoStretch", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (confirm != DialogResult.Yes) return;

                bool ok = LauncherBinder.UnbindDesktopShortcut(out msg);
                ShowToast(ok ? T("已解绑并还原原版快捷方式", "Unbound and restored shortcut") : msg, !ok);
                UpdateBindLauncherButton();
                return;
            }

            bool bound = LauncherBinder.BindDesktopShortcut(null, out msg);
            if (!bound && msg == "NOT_FOUND")
            {
                using (var dlg = new OpenFileDialog())
                {
                    dlg.Title = T("选择无畏契约启动器", "Select VALORANT Launcher");
                    dlg.Filter = T("启动器或快捷方式 (*.exe;*.lnk)|*.exe;*.lnk|所有文件 (*.*)|*.*", "Launcher / Shortcut (*.exe;*.lnk)|*.exe;*.lnk|All Files (*.*)|*.*");
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    bound = LauncherBinder.BindDesktopShortcut(dlg.FileName, out msg);
                }
            }

            ShowToast(bound ? T("已绑定启动器", "Launcher bound") : msg, !bound);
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
                if (_config.BridgeHeight == 2160) { _config.StretchWidth = 2880; _config.StretchHeight = 2160; }
                else if (_config.BridgeHeight == 1600) { _config.StretchWidth = 2132; _config.StretchHeight = 1600; }
                else if (_config.BridgeHeight == 1440) { _config.StretchWidth = 1920; _config.StretchHeight = 1440; }
                else if (_config.BridgeWidth == 1568 && _config.BridgeHeight == 1080) { _config.StretchWidth = 1440; _config.StretchHeight = 1080; }
                else { _config.BridgeWidth = 1280; _config.BridgeHeight = 882; _config.StretchWidth = 1280; _config.StretchHeight = 960; }
            }
            _config.Save();
            UpdateLogTimerState();
            RefreshAllStates(false);
            ShowToast(singleBridgeOnly
                ? string.Format(T("模式：仅 {0}×{1}", "Mode: {0}×{1} Only"), _config.BridgeWidth, _config.BridgeHeight)
                : string.Format(T("模式：{0}×{1} → {2}×{3}", "Mode: {0}×{1} → {2}×{3}"), _config.BridgeWidth, _config.BridgeHeight, _config.StretchWidth, _config.StretchHeight));
        }

        private void SaveSettings()
        {
            int bw, bh, sw, sh;
            if (!TryParseResolution(_cmbBridgeRes.Text, out bw, out bh) ||
                !TryParseResolution(_cmbStretchRes.Text, out sw, out sh))
            {
                ShowToast(T("分辨率格式无效", "Invalid resolution format"), true);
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
                        ShowToast(string.Format(T("{0} 被占用，已改用 {1}", "{0} in use, switched to {1}"), oldKey, fb), true);
                        if (_trayIcon != null)
                        {
                            _trayIcon.ShowBalloonTip(2500, "ValoStretch",
                                string.Format(T("{0} 被占用，切换键已自动改为 {1}", "{0} in use, toggle key changed to {1}"), oldKey, fb), ToolTipIcon.Warning);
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

            if (_btnMainAction != null && _btnRestore != null) UpdateActionButtons();

            if (_trayIcon != null)
            {
                string tip = string.Format("ValoStretch ({0} / {1})", _config.HotkeyOneClick, _config.HotkeyRestore);
                _trayIcon.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
            }

            if (errs.Count > 0)
            {
                ShowToast(T("热键冲突，请在设置更换", "Hotkey conflict, change in settings"), true);
                if (!Visible && _trayIcon != null)
                {
                    _trayIcon.ShowBalloonTip(2500, "ValoStretch", string.Join("; ", errs), ToolTipIcon.Warning);
                }
            }
            else if (notify)
            {
                ShowToast(T("设置已保存", "Settings saved"));
            }
        }

        private void HandleHotkey(int id)
        {
            if (id == HotkeyManager.ID_ONE_CLICK_STRETCH) TriggerSmartToggle();
            else if (id == HotkeyManager.ID_RESTORE_NATIVE) RestoreNative(false);
        }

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

            if (IsSingle882Mode()) { SwitchToStretch(); return; }
            if (IsAtMode(_config.BridgeWidth, _config.BridgeHeight)) SwitchToStretch();
            else SwitchToBridge();
        }

        private void CaptureSessionDeviceIfNeeded(string dev)
        {
            if (!_isInStretchedSession || !string.Equals(_lastStretchedDevice ?? "", dev ?? "", StringComparison.OrdinalIgnoreCase))
            {
                _lastStretchedDevice = dev;
                // 按实际要拉伸的那块物理屏记忆最高物理分辨率（兼容 2.5K 笔记本内屏 + 1080P 外接高刷屏混搭）
                _lastStretchedNativeMode = DisplayManager.GetMaxPhysicalMode(dev);
            }

            // 笔记本外接屏场景下，若游戏启动瞬间鲜艳度曾施加到主屏、随后游戏渲染到了外接副屏，自动无感迁移鲜艳度到外接屏
            if (_config.AutoVibrance && _valorantRunning && _vibranceActive &&
                !string.Equals(_lastVibranceDevice ?? "", dev ?? "", StringComparison.OrdinalIgnoreCase))
            {
                VibranceManager.SetVibrancePercent(_config.VibranceDesktop, _lastVibranceDevice);
                if (VibranceManager.SetVibrancePercent(_config.VibranceInGame, dev))
                {
                    _lastVibranceDevice = dev;
                }
            }
        }

        private void SwitchToBridge()
        {
            string dev = GetActiveDisplayDevice();
            CaptureSessionDeviceIfNeeded(dev);
            var res = DisplayManager.SwitchResolution(_config.BridgeWidth, _config.BridgeHeight, 0, true, dev);
            if (res.Success)
            {
                _isInStretchedSession = true;
                PlayBridgeBeep();
                if (Visible) ShowToast(res.Message, res.IsReducedRefresh);
                else if (res.IsReducedRefresh && _trayIcon != null)
                    _trayIcon.ShowBalloonTip(2600, T("ValoStretch 降刷提醒", "ValoStretch Refresh Warning"), res.Message, ToolTipIcon.Warning);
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
            string dev = GetActiveDisplayDevice();
            CaptureSessionDeviceIfNeeded(dev);
            var res = DisplayManager.SwitchResolution(_config.StretchWidth, _config.StretchHeight, 0, true, dev);
            if (res.Success)
            {
                _isInStretchedSession = true;
                PlayStretchBeep();
                if (Visible) ShowToast(res.Message, res.IsReducedRefresh);
                else if (res.IsReducedRefresh && _trayIcon != null)
                    _trayIcon.ShowBalloonTip(2600, T("ValoStretch 降刷提醒", "ValoStretch Refresh Warning"), res.Message, ToolTipIcon.Warning);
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

            string dev = _lastStretchedDevice ?? GetActiveDisplayDevice();
            int nw = _lastStretchedNativeMode != null ? _lastStretchedNativeMode.Width : _config.NativeWidth;
            int nh = _lastStretchedNativeMode != null ? _lastStretchedNativeMode.Height : _config.NativeHeight;
            int nhz = _lastStretchedNativeMode != null ? _lastStretchedNativeMode.RefreshRate : _config.NativeHz;

            var res = DisplayManager.SwitchResolution(nw, nh, nhz, false, dev);
            if (res.Success)
            {
                _isInStretchedSession = false;
                _lastStretchedDevice = null;
                _lastStretchedNativeMode = null;
                PlayRestoreBeep();
                if (Visible) ShowToast(string.Format(T("已恢复 {0}×{1} · {2}Hz", "Restored {0}×{1} · {2}Hz"),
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
            if (_launchCts != null) { try { _launchCts.Cancel(); } catch { } _launchCts.Dispose(); _launchCts = null; }
        }

        private void CancelPendingFlow()
        {
            if (_flowCts != null) { try { _flowCts.Cancel(); } catch { } _flowCts.Dispose(); _flowCts = null; }
        }

        private async void LogTimer_Tick(object sender, EventArgs e)
        {
            if (!_valorantRunning || !_config.AutoInGameSwitch || IsSingle882Mode())
            {
                _logTimer.Stop();
                return;
            }

            var transition = _logWatcher.PollTransition();
            if (Visible && (_lastLogActiveUi != _logWatcher.IsConfirmedActive || _lastLogCandidateUi != _logWatcher.HasAnyCandidateLog))
            {
                _lastLogActiveUi = _logWatcher.IsConfirmedActive;
                _lastLogCandidateUi = _logWatcher.HasAnyCandidateLog;
                Invalidate();
            }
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
                    _currentDisplay = DisplayManager.GetCurrentMode(GetActiveDisplayDevice());
                    if (!IsAtMode(_config.StretchWidth, _config.StretchHeight)) SwitchToStretch();
                }
            }
            else if (transition == GameFlowState.MainMenu || transition == GameFlowState.Pregame)
            {
                _currentDisplay = DisplayManager.GetCurrentMode(GetActiveDisplayDevice());
                if (!IsAtMode(_config.BridgeWidth, _config.BridgeHeight)) SwitchToBridge();
            }
        }

        private void OnLockIniClicked()
        {
            _iniFiles = ValorantConfigHelper.FindConfigFiles(_customGameRoot, _config.SavedDirHint);
            if (_iniFiles.Count == 0)
            {
                using (var dlg = new OpenFileDialog())
                {
                    dlg.Title = T("选择 GameUserSettings.ini", "Select GameUserSettings.ini");
                    dlg.Filter = "GameUserSettings.ini|GameUserSettings.ini|All Files|*.*";
                    if (dlg.ShowDialog(this) == DialogResult.OK) _iniFiles.Add(dlg.FileName);
                    else return;
                }
            }

            if (_iniFiles.Count > 0) RememberSavedDirHintFromIni(_iniFiles[0]);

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
            ShowToast(string.Format(T("已锁定 {0} 份配置文件", "Locked {0} config file(s)"), ok));
        }

        private void RestoreAllIniBackups()
        {
            _iniFiles = ValorantConfigHelper.FindConfigFiles(_customGameRoot, _config.SavedDirHint);
            int ok = 0;
            foreach (string f in _iniFiles)
            {
                string msg;
                if (ValorantConfigHelper.RestoreBackup(f, out msg)) ok++;
            }
            RecalculateIniLockState();
            UpdateLockIniButton();
            ShowToast(ok > 0
                ? string.Format(T("已还原 {0} 份配置", "Restored {0} config file(s)"), ok)
                : T("无备份可还原", "No backup to restore"), ok == 0);
        }

        private void OnMonitorChipClicked(Control anchor = null)
        {
            _pnpMonitors = MonitorDeviceHelper.QueryMonitors();
            if (_pnpMonitors.Count == 0)
            {
                ShowToast(T("未检测到监视器设备", "No monitor device found"), true);
                return;
            }

            if (_pnpMonitors.Count == 1)
            {
                ToggleMonitorDevice(_pnpMonitors[0]);
                return;
            }

            Control host = anchor ?? _btnMonitorChip;
            var menu = CreateDarkMenu();
            foreach (var mon in _pnpMonitors)
            {
                var captured = mon;
                string actionWord = captured.IsEnabled ? T("点击禁用", "Click to disable") : T("点击启用", "Click to enable");
                var item = new ToolStripMenuItem(captured.ShortLabel + " (" + actionWord + ")");
                item.Click += (s, e) => ToggleMonitorDevice(captured);
                menu.Items.Add(item);
            }
            menu.Closed += (s, e) => BeginInvoke(new Action(() => menu.Dispose()));
            menu.Show(host, new Point(0, host.Height));
        }

        private async void ToggleMonitorDevice(MonitorDeviceInfo m)
        {
            string msg;
            bool ok = MonitorDeviceHelper.SetMonitorEnabled(m.InstanceId, !m.IsEnabled, out msg);
            ShowToast(ok ? (m.IsEnabled ? T("已禁用监视器", "Monitor disabled") : T("已启用监视器", "Monitor enabled")) : msg, !ok);
            if (ok)
            {
                await Task.Delay(700);
                RefreshAllStates(true);
            }
        }

        private async void PollTimer_Tick(object sender, EventArgs e)
        {
            var suite = ProcessWatcher.QuerySuiteState();
            if (!_firstPollTrimScheduled)
            {
                _firstPollTrimScheduled = true;
                if (!Visible) ScheduleBackgroundTrim();
            }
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
                if (_pollTimer != null) _pollTimer.Interval = _valorantRunning ? 2500 : 3500;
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

                        if (ProcessWatcher.IsValorantRunning() && _currentFlow != GameFlowState.InGame)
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
                        string dev = _lastStretchedDevice ?? GetActiveDisplayDevice();
                        int nw = _lastStretchedNativeMode != null ? _lastStretchedNativeMode.Width : _config.NativeWidth;
                        int nh = _lastStretchedNativeMode != null ? _lastStretchedNativeMode.Height : _config.NativeHeight;
                        int nhz = _lastStretchedNativeMode != null ? _lastStretchedNativeMode.RefreshRate : _config.NativeHz;
                        var cur = DisplayManager.GetCurrentMode(dev);
                        if (_isInStretchedSession || (cur != null && (cur.Width != nw || cur.Height != nh)))
                        {
                            DisplayManager.SwitchResolution(nw, nh, nhz, false, dev);
                            _isInStretchedSession = false;
                            _lastStretchedDevice = null;
                            _lastStretchedNativeMode = null;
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
                try { Console.Beep(1080, 65); Thread.Sleep(45); Console.Beep(1380, 90); }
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
                // 直接从当前 EXE 自身 PE 资源段 ID 32512 读取内嵌图标，避免调用 Icon.ExtractAssociatedIcon 拉起 shell32/COM 图标服务
                IntPtr hMod = GetModuleHandle(null);
                if (hMod != IntPtr.Zero)
                {
                    IntPtr hIcon = LoadImageW(hMod, (IntPtr)32512, IMAGE_ICON, 0, 0, LR_DEFAULTSIZE);
                    if (hIcon != IntPtr.Zero)
                    {
                        try
                        {
                            using (var temp = Icon.FromHandle(hIcon))
                                return (Icon)temp.Clone();
                        }
                        finally { DestroyIcon(hIcon); }
                    }
                }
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
                using (var bg = new SolidBrush(AccentRed)) g.FillPath(bg, path);
                using (var pen = new Pen(Color.White, 2.4f))
                {
                    pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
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
