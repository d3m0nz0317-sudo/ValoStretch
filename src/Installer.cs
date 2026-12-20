using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using ValoStretchHelper;

namespace ValoStretchInstaller
{
    internal static class DpiScale
    {
        public static float Factor { get; private set; }

        static DpiScale()
        {
            try
            {
                using (var g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    float s = g.DpiX / 96f;
                    Factor = s < 1f ? 1f : (s > 3f ? 3f : s);
                }
            }
            catch { Factor = 1f; }
        }

        public static void OverrideForTest(float scale)
        {
            Factor = scale < 1f ? 1f : scale;
        }

        public static int Px(int px) { return (int)Math.Round(px * Factor); }
        public static float Pxf(float px) { return px * Factor; }
    }

    internal static class DrawUtil
    {
        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            float d = radius * 2f;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    internal sealed class ModernButton : Control
    {
        public Color NormalColor { get; set; }
        public Color HoverColor { get; set; }
        public Color PressedColor { get; set; }
        public Color BorderColor { get; set; }
        public int CornerRadius { get; set; }
        public bool IsCloseGlyph { get; set; }

        private bool _hover;
        private bool _pressed;

        public ModernButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            ForeColor = Color.White;
            Cursor = Cursors.Hand;
            CornerRadius = 10;
            BorderColor = Color.Transparent;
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

            Color fill = !Enabled ? Color.FromArgb(30, 35, 48)
                : (_pressed ? PressedColor : (_hover ? HoverColor : NormalColor));

            using (var path = DrawUtil.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), DpiScale.Pxf(CornerRadius)))
            using (var br = new SolidBrush(fill))
            {
                g.FillPath(br, path);
                if (BorderColor != Color.Transparent)
                {
                    using (var pen = new Pen(BorderColor, 1f)) g.DrawPath(pen, path);
                }
            }

            if (IsCloseGlyph)
            {
                float cx = Width / 2f;
                float cy = Height / 2f;
                float h = DpiScale.Pxf(4f);
                using (var pen = new Pen(_hover ? Color.White : ForeColor, Math.Max(1.4f, DpiScale.Pxf(1.5f))))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawLine(pen, cx - h, cy - h, cx + h, cy + h);
                    g.DrawLine(pen, cx + h, cy - h, cx - h, cy + h);
                }
                return;
            }

            Color txtColor = Enabled ? ForeColor : Color.FromArgb(100, 112, 134);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(DpiScale.Px(6), 0, Width - DpiScale.Px(12), Height),
                txtColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }
    }

    internal sealed class ModernCheckRow : Control
    {
        private bool _checked;
        private bool _hover;
        private string _subtitle;

        public bool Checked
        {
            get { return _checked; }
            set { if (_checked != value) { _checked = value; Invalidate(); } }
        }

        public string Subtitle
        {
            get { return _subtitle; }
            set { _subtitle = value; Invalidate(); }
        }

        public ModernCheckRow()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            ForeColor = Color.FromArgb(236, 241, 250);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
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
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            if (_hover && Enabled)
            {
                using (var hp = DrawUtil.RoundRect(new RectangleF(0, 0, Width - 1, Height - 1), DpiScale.Pxf(7f)))
                using (var hb = new SolidBrush(Color.FromArgb(28, 35, 50)))
                {
                    g.FillPath(hb, hp);
                }
            }

            int boxSize = DpiScale.Px(16);
            int bx = DpiScale.Px(8);
            int by = string.IsNullOrEmpty(_subtitle) ? (Height - boxSize) / 2 : DpiScale.Px(7);

            Color boxFill = !Enabled ? Color.FromArgb(34, 40, 54)
                : (_checked ? Color.FromArgb(59, 130, 246) : Color.FromArgb(28, 34, 48));
            Color boxBorder = !Enabled ? Color.FromArgb(46, 54, 72)
                : (_checked ? Color.FromArgb(96, 165, 250) : Color.FromArgb(66, 78, 102));

            using (var bp = DrawUtil.RoundRect(new RectangleF(bx, by, boxSize, boxSize), DpiScale.Pxf(4.5f)))
            using (var bb = new SolidBrush(boxFill))
            using (var bpen = new Pen(boxBorder, 1f))
            {
                g.FillPath(bb, bp);
                g.DrawPath(bpen, bp);
            }

            if (_checked)
            {
                using (var cpen = new Pen(Enabled ? Color.White : Color.FromArgb(120, 132, 152), Math.Max(1.6f, DpiScale.Pxf(1.8f))))
                {
                    cpen.StartCap = LineCap.Round;
                    cpen.EndCap = LineCap.Round;
                    cpen.LineJoin = LineJoin.Round;
                    g.DrawLines(cpen, new[]
                    {
                        new PointF(bx + boxSize * 0.24f, by + boxSize * 0.52f),
                        new PointF(bx + boxSize * 0.44f, by + boxSize * 0.72f),
                        new PointF(bx + boxSize * 0.78f, by + boxSize * 0.30f)
                    });
                }
            }

            int tx = bx + boxSize + DpiScale.Px(10);
            int tw = Width - tx - DpiScale.Px(8);
            Color titleCol = Enabled ? ForeColor : Color.FromArgb(105, 118, 140);

            if (string.IsNullOrEmpty(_subtitle))
            {
                TextRenderer.DrawText(g, Text, Font, new Rectangle(tx, 0, tw, Height),
                    titleCol, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            }
            else
            {
                TextRenderer.DrawText(g, Text, Font, new Rectangle(tx, DpiScale.Px(5), tw, DpiScale.Px(18)),
                    titleCol, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                using (var subFont = new Font("Microsoft YaHei UI", 7.6F))
                {
                    TextRenderer.DrawText(g, _subtitle, subFont, new Rectangle(tx, DpiScale.Px(22), tw, DpiScale.Px(15)),
                        Color.FromArgb(120, 134, 158), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                }
            }
        }
    }

    internal sealed class ModernProgressBar : Control
    {
        private int _value;
        public int Value
        {
            get { return _value; }
            set { int v = value < 0 ? 0 : (value > 100 ? 100 : value); if (_value != v) { _value = v; Invalidate(); } }
        }
        public Color FillColor { get; set; }

        public ModernProgressBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            FillColor = Color.FromArgb(59, 130, 246);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float r = Height / 2f;
            using (var bg = DrawUtil.RoundRect(new RectangleF(0, 0, Width - 1, Height - 1), r))
            using (var br = new SolidBrush(Color.FromArgb(30, 36, 50)))
            {
                g.FillPath(br, bg);
            }

            if (_value > 0)
            {
                float fw = Math.Max(Height, (Width - 1) * (_value / 100f));
                using (var fg = DrawUtil.RoundRect(new RectangleF(0, 0, fw, Height - 1), r))
                using (var br = new SolidBrush(FillColor))
                {
                    g.FillPath(br, fg);
                }
            }
        }
    }

    public sealed class InstallerForm : Form
    {
        private static readonly Color BgWindow = Color.FromArgb(13, 15, 21);
        private static readonly Color BgCard = Color.FromArgb(20, 24, 33);
        private static readonly Color BorderSubtle = Color.FromArgb(38, 46, 64);

        private static readonly Color AccentBlue = Color.FromArgb(59, 130, 246);
        private static readonly Color AccentBlueHover = Color.FromArgb(78, 144, 250);
        private static readonly Color AccentGreen = Color.FromArgb(16, 185, 129);
        private static readonly Color AccentGreenHover = Color.FromArgb(24, 206, 146);
        private static readonly Color AccentRed = Color.FromArgb(239, 68, 86);
        private static readonly Color AccentAmber = Color.FromArgb(245, 158, 11);

        private static readonly Color TextPrimary = Color.FromArgb(241, 245, 249);
        private static readonly Color TextSecondary = Color.FromArgb(148, 163, 184);
        private static readonly Color TextDim = Color.FromArgb(100, 114, 138);

        private static readonly Font FontSmall = new Font("Microsoft YaHei UI", 8.2F);
        private static readonly Font FontSmallBold = new Font("Microsoft YaHei UI", 8.4F, FontStyle.Bold);
        private static readonly Font FontBadge = new Font("Consolas", 7.4F, FontStyle.Bold);
        private static readonly Font FontMono = new Font("Consolas", 8.3F, FontStyle.Bold);

        private const int BaseW = 432;
        private const int BaseH = 492;

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);
        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);
        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObj);
        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(int wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool DeleteFileW(string lpFileName);

        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HTCAPTION = 0x2;

        private readonly string _pkgDir;
        private readonly string _srcDir;
        private readonly string _installDir;
        private readonly string _targetExe;
        private readonly string _desktopDir;
        private readonly string _commonDesktopDir;

        private string _detectedGameLnk;
        private string _cscPath;
        private bool _canLocalBuild;
        private bool _alreadyInstalled;
        private bool _installFinished;
        private bool _busy;

        private DisplayModeInfo _maxMode;
        private DisplayGpuInfo _gpuInfo;
        private readonly List<Tuple<HealthCheckTarget, ResolutionHealthInfo>> _healthItems =
            new List<Tuple<HealthCheckTarget, ResolutionHealthInfo>>();

        private ModernButton _btnLang;
        private Panel _pnlHealth;
        private ModernCheckRow _chkLocalBuild;
        private ModernCheckRow _chkBindGame;
        private ModernCheckRow _chkDesktopLnk;
        private ModernProgressBar _progress;
        private Label _lblStatus;
        private ModernButton _btnPrimary;
        private ModernButton _btnUninstall;

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000;
                return cp;
            }
        }

        private static int S(int px) { return DpiScale.Px(px); }
        private static string T(string zh, string en) { return I18n.T(zh, en); }

        public InstallerForm()
        {
            I18n.Apply("auto");
            string selfExe = Assembly.GetExecutingAssembly().Location;
            if (string.IsNullOrWhiteSpace(selfExe)) selfExe = Application.ExecutablePath;
            _pkgDir = (Path.GetDirectoryName(selfExe) ?? AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\');
            _srcDir = ResolveSourceDir(_pkgDir);
            _installDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ValoStretchHelper");
            _targetExe = Path.Combine(_installDir, "ValoStretchHelper.exe");
            _desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            _commonDesktopDir = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);

            ProbeEnvironment();
            InitializeWindow(selfExe);
            BuildUi();
            ApplyWindowRegion();
        }

        private static string ResolveSourceDir(string pkgDir)
        {
            foreach (string sub in new[] { "src", "源码", "" })
            {
                string cand = string.IsNullOrEmpty(sub) ? pkgDir : Path.Combine(pkgDir, sub);
                if (HasCompleteSource(cand)) return cand;
            }
            return Path.Combine(pkgDir, "src");
        }

        private void ProbeEnvironment()
        {
            _alreadyInstalled = File.Exists(_targetExe);
            _cscPath = FindCscCompiler();
            _canLocalBuild = !string.IsNullOrEmpty(_cscPath) && HasCompleteSource(_srcDir);
            _detectedGameLnk = FindDesktopGameShortcut();

            _maxMode = DisplayManager.GetMaxPhysicalMode(null);
            _gpuInfo = DisplayManager.GetDisplayGpuInfo(null);
            var targets = DisplayManager.GetHealthCheckTargets(null);
            int maxCount = Math.Min(6, targets.Count);
            for (int i = 0; i < maxCount; i++)
            {
                var t = targets[i];
                var h = DisplayManager.CheckResolutionHealth(t.Width, t.Height, null);
                _healthItems.Add(Tuple.Create(t, h));
            }
        }

        private void InitializeWindow(string selfExePath)
        {
            Text = T("ValoStretch 安装程序", "ValoStretch Setup");
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(S(BaseW), S(BaseH));
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgWindow;
            ForeColor = TextPrimary;
            Font = new Font("Microsoft YaHei UI", 9F);
            DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(selfExePath); } catch { }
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

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && e.Y < S(52))
            {
                ReleaseCapture();
                SendMessage(Handle, WM_NCLBUTTONDOWN, HTCAPTION, 0);
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            using (var path = DrawUtil.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), DpiScale.Pxf(11f)))
            using (var pen = new Pen(BorderSubtle, 1f))
            {
                g.DrawPath(pen, path);
            }

            int pad = S(22);
            int iconSize = S(36);
            int iconY = S(20);
            if (Icon != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawIcon(Icon, new Rectangle(pad, iconY, iconSize, iconSize));
            }

            int titleX = pad + iconSize + S(12);
            using (var fTitle = new Font("Segoe UI", 12.5F, FontStyle.Bold))
            {
                TextRenderer.DrawText(g, "ValoStretch", fTitle, new Rectangle(titleX, S(18), S(120), S(22)),
                    TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }

            var badgeRect = new RectangleF(titleX + S(104), S(21), S(74), S(18));
            using (var bp = DrawUtil.RoundRect(badgeRect, DpiScale.Pxf(5f)))
            using (var bb = new SolidBrush(Color.FromArgb(26, 40, 66)))
            using (var bpen = new Pen(Color.FromArgb(56, 88, 146), 1f))
            {
                g.FillPath(bb, bp);
                g.DrawPath(bpen, bp);
            }
            TextRenderer.DrawText(g, "SETUP v4.5", FontBadge, Rectangle.Round(badgeRect),
                Color.FromArgb(147, 197, 253), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            string gpuSuffix = (_gpuInfo != null && !string.IsNullOrEmpty(_gpuInfo.ActiveVendor))
                ? (_gpuInfo.IsHybridGraphics
                    ? (" · " + _gpuInfo.ActiveVendor + T("(混合)", "(Hybrid)"))
                    : (" · " + _gpuInfo.ActiveVendor))
                : "";
            string dispSummary = _maxMode != null
                ? string.Format(T("当前显示器：{0}×{1} · {2}Hz{3}", "Display: {0}×{1} · {2}Hz{3}"), _maxMode.Width, _maxMode.Height, _maxMode.RefreshRate, gpuSuffix)
                : T("无畏契约拉伸分辨率自动化工具", "Automated 4:3 Stretched Tool for VALORANT");
            TextRenderer.DrawText(g, dispSummary, FontSmall, new Rectangle(titleX, S(41), Width - titleX - S(52), S(18)),
                TextSecondary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        private void BuildUi()
        {
            int pad = S(22);
            int w = ClientSize.Width - pad * 2;

            _btnLang = new ModernButton
            {
                Text = I18n.IsEnglish ? "中" : "EN",
                Font = FontBadge,
                Location = new Point(ClientSize.Width - S(80), S(13)),
                Size = new Size(S(30), S(24)),
                CornerRadius = 6,
                NormalColor = BgCard,
                HoverColor = Color.FromArgb(32, 40, 56),
                PressedColor = BgWindow,
                BorderColor = BorderSubtle,
                ForeColor = TextSecondary
            };
            _btnLang.Click += (s, e) => ToggleLanguage();
            Controls.Add(_btnLang);

            var btnClose = new ModernButton
            {
                IsCloseGlyph = true,
                Location = new Point(ClientSize.Width - S(44), S(12)),
                Size = new Size(S(28), S(26)),
                CornerRadius = 7,
                NormalColor = Color.Transparent,
                HoverColor = Color.FromArgb(190, 42, 58),
                PressedColor = AccentRed,
                ForeColor = TextSecondary
            };
            btnClose.Click += (s, e) => { if (!_busy) Close(); };
            Controls.Add(btnClose);

            int healthRows = (_healthItems.Count + 1) / 2;
            int healthCardH = S(34 + healthRows * 26 + 24);
            _pnlHealth = new Panel
            {
                Location = new Point(pad, S(74)),
                Size = new Size(w, healthCardH),
                BackColor = Color.Transparent
            };
            _pnlHealth.Paint += PnlHealth_Paint;
            Controls.Add(_pnlHealth);

            int optY = S(74) + healthCardH + S(12);
            int optH = S(156);
            var pnlOpt = new Panel
            {
                Location = new Point(pad, optY),
                Size = new Size(w, optH),
                BackColor = Color.Transparent
            };
            pnlOpt.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = DrawUtil.RoundRect(new RectangleF(0.5f, 0.5f, pnlOpt.Width - 1.5f, pnlOpt.Height - 1.5f), DpiScale.Pxf(11f)))
                using (var br = new SolidBrush(BgCard))
                using (var pen = new Pen(BorderSubtle, 1f))
                {
                    e.Graphics.FillPath(br, path);
                    e.Graphics.DrawPath(pen, path);
                }
            };
            Controls.Add(pnlOpt);

            _chkLocalBuild = new ModernCheckRow
            {
                Checked = _canLocalBuild,
                Enabled = _canLocalBuild,
                Font = FontSmallBold,
                Location = new Point(S(8), S(10)),
                Size = new Size(w - S(16), S(40))
            };
            pnlOpt.Controls.Add(_chkLocalBuild);

            bool hasGameLnk = !string.IsNullOrEmpty(_detectedGameLnk);
            _chkBindGame = new ModernCheckRow
            {
                Checked = hasGameLnk,
                Enabled = hasGameLnk,
                Font = FontSmallBold,
                Location = new Point(S(8), S(54)),
                Size = new Size(w - S(16), S(40))
            };
            pnlOpt.Controls.Add(_chkBindGame);

            _chkDesktopLnk = new ModernCheckRow
            {
                Checked = true,
                Font = FontSmallBold,
                Location = new Point(S(8), S(98)),
                Size = new Size(w - S(16), S(40))
            };
            pnlOpt.Controls.Add(_chkDesktopLnk);

            int progY = optY + optH + S(16);
            _progress = new ModernProgressBar
            {
                Location = new Point(pad, progY),
                Size = new Size(w, S(6)),
                Value = 0
            };
            Controls.Add(_progress);

            _lblStatus = new Label
            {
                Font = FontSmall,
                ForeColor = TextSecondary,
                Location = new Point(pad, progY + S(12)),
                Size = new Size(w, S(20)),
                BackColor = Color.Transparent
            };
            Controls.Add(_lblStatus);

            int btnY = ClientSize.Height - S(62);
            int btnH = S(42);
            int uninstW = S(104);
            int gap = S(10);

            _btnPrimary = new ModernButton
            {
                Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold),
                Location = new Point(pad, btnY),
                Size = new Size(w - uninstW - gap, btnH),
                CornerRadius = 11,
                NormalColor = AccentBlue,
                HoverColor = AccentBlueHover,
                PressedColor = Color.FromArgb(40, 102, 210)
            };
            _btnPrimary.Click += OnPrimaryClicked;
            Controls.Add(_btnPrimary);

            _btnUninstall = new ModernButton
            {
                Font = new Font("Microsoft YaHei UI", 9.2F),
                Location = new Point(pad + w - uninstW, btnY),
                Size = new Size(uninstW, btnH),
                CornerRadius = 11,
                NormalColor = BgCard,
                HoverColor = Color.FromArgb(62, 28, 36),
                PressedColor = AccentRed,
                BorderColor = BorderSubtle,
                ForeColor = TextPrimary,
                Enabled = _alreadyInstalled
            };
            _btnUninstall.Click += OnUninstallClicked;
            Controls.Add(_btnUninstall);

            int minFormH = progY + S(44) + S(62);
            if (minFormH > ClientSize.Height)
            {
                ClientSize = new Size(ClientSize.Width, minFormH);
                _btnPrimary.Location = new Point(pad, ClientSize.Height - S(62));
                _btnUninstall.Location = new Point(pad + w - uninstW, ClientSize.Height - S(62));
            }

            ApplyLanguageText();
        }

        public void ToggleLanguage()
        {
            I18n.Apply(I18n.IsEnglish ? "zh" : "en");
            ApplyLanguageText();
        }

        public void ApplyLanguageText()
        {
            Text = T("ValoStretch 安装程序", "ValoStretch Setup");
            if (_btnLang != null) { _btnLang.Text = I18n.IsEnglish ? "中" : "EN"; _btnLang.Invalidate(); }

            if (_chkLocalBuild != null)
            {
                _chkLocalBuild.Text = T("现场原生编译本机程序", "Build locally from source");
                _chkLocalBuild.Subtitle = _canLocalBuild
                    ? T("调用系统自带编译器构建，无下载标记、免蓝屏拦截", "Uses built-in Windows csc.exe — avoids SmartScreen prompts")
                    : T("将直接部署随包预编译版并自动解除下载锁定", "Will deploy prebuilt binary and unblock zone identifier");
                _chkLocalBuild.Invalidate();
            }

            if (_chkBindGame != null)
            {
                bool hasGameLnk = !string.IsNullOrEmpty(_detectedGameLnk);
                _chkBindGame.Text = hasGameLnk
                    ? (T("绑定桌面图标：", "Bind desktop shortcut: ") + Path.GetFileNameWithoutExtension(_detectedGameLnk))
                    : T("绑定桌面游戏图标", "Bind VALORANT desktop shortcut");
                _chkBindGame.Subtitle = hasGameLnk
                    ? T("打开游戏时自动托盘启动，关启动器自动退出（原图标已备份）", "Auto-start in tray & exit with launcher (backup kept)")
                    : T("未检测到桌面游戏图标，安装后可在软件「设置」中手动绑定", "Not found on desktop; you can bind it later in app settings");
                _chkBindGame.Invalidate();
            }

            if (_chkDesktopLnk != null)
            {
                _chkDesktopLnk.Text = T("创建桌面快捷方式（ValoStretch）", "Create desktop shortcut (ValoStretch)");
                _chkDesktopLnk.Subtitle = T("安装路径：", "Install path: ") + _installDir;
                _chkDesktopLnk.Invalidate();
            }

            if (_btnPrimary != null)
            {
                _btnPrimary.Text = _installFinished
                    ? T("立即启动 ValoStretch", "Launch ValoStretch")
                    : (_alreadyInstalled ? T("更新安装", "Update Install") : T("一键安装", "Install Now"));
                _btnPrimary.Invalidate();
            }

            if (_btnUninstall != null)
            {
                _btnUninstall.Text = T("卸载", "Uninstall");
                _btnUninstall.Invalidate();
            }

            if (_lblStatus != null && !_busy && !_installFinished)
            {
                _lblStatus.Text = _alreadyInstalled
                    ? T("检测到本机已安装，可直接覆盖升级或卸载", "Existing installation found — update or uninstall below")
                    : T("准备就绪，点击下方按钮开始安装", "Ready to install");
            }

            if (_pnlHealth != null) _pnlHealth.Invalidate();
            Invalidate();
        }

        private void PnlHealth_Paint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            using (var path = DrawUtil.RoundRect(new RectangleF(0.5f, 0.5f, _pnlHealth.Width - 1.5f, _pnlHealth.Height - 1.5f), DpiScale.Pxf(11f)))
            using (var br = new SolidBrush(BgCard))
            using (var pen = new Pen(BorderSubtle, 1f))
            {
                g.FillPath(br, path);
                g.DrawPath(pen, path);
            }

            bool isUw = (_maxMode != null && DisplayManager.IsUltrawide(_maxMode.Width, _maxMode.Height));
            string tierName = isUw ? T("带鱼屏推荐体检", "Ultrawide Health Check")
                : (_maxMode != null && _maxMode.Height >= 2160) ? T("4K 屏推荐体检", "4K Display Health Check")
                : (_maxMode != null && _maxMode.Height == 1600) ? T("2.5K 屏推荐体检", "2.5K Display Health Check")
                : (_maxMode != null && _maxMode.Height >= 1440) ? T("2K 屏推荐体检", "2K Display Health Check")
                : T("本机拉伸分辨率满刷体检", "Stretched Resolution Health Check");

            TextRenderer.DrawText(g, tierName, FontSmallBold,
                new Rectangle(S(14), S(10), _pnlHealth.Width - S(28), S(18)),
                TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            int colGap = S(20);
            int colW = (_pnlHealth.Width - S(28) - colGap) / 2;
            int missingCount = 0;

            for (int i = 0; i < _healthItems.Count; i++)
            {
                var target = _healthItems[i].Item1;
                var info = _healthItems[i].Item2;
                int row = i / 2;
                int col = i % 2;

                int x = S(14) + col * (colW + colGap);
                int y = S(34) + row * S(26);

                Color dotCol;
                string badge;
                if (!info.Exists)
                {
                    missingCount++;
                    dotCol = TextDim;
                    badge = T("未创建", "Missing");
                }
                else if (info.IsFullRefresh)
                {
                    dotCol = AccentGreen;
                    badge = info.MaxModeHz + "Hz";
                }
                else
                {
                    dotCol = AccentAmber;
                    badge = info.MaxModeHz + T("Hz 降刷", "Hz Low");
                }

                int dotD = S(7);
                using (var db = new SolidBrush(dotCol))
                {
                    g.FillEllipse(db, x, y + (S(20) - dotD) / 2, dotD, dotD);
                }

                string resStr = target.Width + "×" + target.Height;
                TextRenderer.DrawText(g, resStr, FontMono,
                    new Rectangle(x + S(12), y, S(86), S(20)),
                    info.Exists ? TextPrimary : TextSecondary,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

                TextRenderer.DrawText(g, badge, FontSmall,
                    new Rectangle(x + S(96), y, colW - S(96), S(20)),
                    info.Exists ? (info.IsFullRefresh ? AccentGreen : AccentAmber) : TextDim,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }

            int footY = _pnlHealth.Height - S(24);
            string footTip = missingCount == 0
                ? T("以上常用拉伸分辨率均已就绪，安装后即可自动切换", "All recommended stretched resolutions are ready at max refresh rate")
                : string.Format(T("缺失项可在显卡控制面板按 {0}Hz 添加，或在软件「方案」里改选已有满刷项", "Add missing modes at {0}Hz in GPU driver, or pick another preset in app"), _maxMode != null ? _maxMode.RefreshRate : 144);

            TextRenderer.DrawText(g, footTip, FontSmall,
                new Rectangle(S(14), footY, _pnlHealth.Width - S(28), S(18)),
                TextDim, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }

        private async void OnPrimaryClicked(object sender, EventArgs e)
        {
            if (_busy) return;
            if (_installFinished)
            {
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = _targetExe,
                        WorkingDirectory = _installDir,
                        UseShellExecute = true
                    });
                }
                catch { }
                Close();
                return;
            }

            SetBusy(true);
            bool doLocalBuild = _chkLocalBuild.Checked && _canLocalBuild;
            bool doBindGame = _chkBindGame.Checked && !string.IsNullOrEmpty(_detectedGameLnk);
            bool doDesktopLnk = _chkDesktopLnk.Checked;

            try
            {
                UpdateProgress(15, T("正在检查并停止旧版进程...", "Stopping existing ValoStretch process..."));
                await Task.Run(() => StopRunningHelper());

                UpdateProgress(35, doLocalBuild
                    ? T("正在使用系统原生编译器现场构建本机程序...", "Compiling native binary locally via Windows csc.exe...")
                    : T("正在部署程序文件...", "Deploying application binary..."));
                Directory.CreateDirectory(_installDir);

                bool deployed = false;
                if (doLocalBuild)
                {
                    deployed = await Task.Run(() => TryCompileLocally(_cscPath, _srcDir, _targetExe));
                }

                if (!deployed)
                {
                    string prebuilt = Path.Combine(_pkgDir, "ValoStretchHelper.exe");
                    if (!File.Exists(prebuilt))
                        throw new FileNotFoundException(T("未找到 ValoStretchHelper.exe，请先完整解压压缩包。", "ValoStretchHelper.exe not found. Please extract the full ZIP first."));
                    File.Copy(prebuilt, _targetExe, true);
                    TryUnblockFile(_targetExe);
                }

                foreach (string docName in new[] { "README.md", "使用说明.txt" })
                {
                    string docSrc = Path.Combine(_pkgDir, docName);
                    if (File.Exists(docSrc)) File.Copy(docSrc, Path.Combine(_installDir, docName), true);
                }

                // 若解压包内附带离线交互式网页教程，轻量记住路径供软件按本机硬件画像直达（不拷贝冗余图片，保持安装目录 <200KB）
                string pkgGuide = Path.Combine(_pkgDir, "使用教程（双击打开）.html");
                if (File.Exists(pkgGuide))
                {
                    TrySaveGuidePathHint(Path.Combine(_installDir, "settings.ini"), pkgGuide);
                }

                UpdateProgress(72, T("正在创建快捷方式与游戏联动...", "Creating shortcuts & launcher binding..."));
                if (doDesktopLnk)
                {
                    string helperLnk = Path.Combine(_desktopDir, "ValoStretch.lnk");
                    SaveShortcut(helperLnk, _targetExe, "", _installDir, _targetExe + ",0", "ValoStretch");
                }

                if (doBindGame) BindGameShortcut(_detectedGameLnk);

                SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);

                _alreadyInstalled = true;
                _installFinished = true;
                _progress.FillColor = AccentGreen;
                UpdateProgress(100, doLocalBuild
                    ? T("安装完成（本机现场编译，免蓝屏拦截）", "Installed (built locally — SmartScreen-free)")
                    : T("安装完成，点击下方按钮立即启动", "Installation complete"));

                _btnPrimary.Text = T("立即启动 ValoStretch", "Launch ValoStretch");
                _btnPrimary.NormalColor = AccentGreen;
                _btnPrimary.HoverColor = AccentGreenHover;
                _btnPrimary.PressedColor = Color.FromArgb(12, 156, 108);
                _btnPrimary.Invalidate();
                _btnUninstall.Enabled = true;
            }
            catch (Exception ex)
            {
                _progress.FillColor = AccentRed;
                UpdateProgress(100, T("安装失败：", "Install failed: ") + ex.Message);
            }
            finally { SetBusy(false); }
        }

        private async void OnUninstallClicked(object sender, EventArgs e)
        {
            if (_busy) return;
            var ans = MessageBox.Show(this,
                T("确定卸载 ValoStretch？\r\n将自动还原桌面原版游戏快捷方式并清理开机自启任务。",
                  "Uninstall ValoStretch?\r\nYour original desktop game shortcut will be restored and startup task removed."),
                T("ValoStretch 卸载确认", "Confirm Uninstall"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (ans != DialogResult.Yes) return;

            SetBusy(true);
            try
            {
                UpdateProgress(20, T("正在退出运行中的 ValoStretch...", "Stopping ValoStretch..."));
                await Task.Run(() => StopRunningHelper());

                UpdateProgress(50, T("正在还原桌面原版游戏快捷方式...", "Restoring original game shortcut..."));
                RestoreBoundGameShortcut();

                UpdateProgress(75, T("正在清理开机自启与安装目录...", "Removing startup task and files..."));
                await Task.Run(() =>
                {
                    RunHidden("schtasks.exe", "/Delete /TN \"ValoStretchHelper\" /F", 5000);
                    try
                    {
                        using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                        {
                            if (key != null) key.DeleteValue("ValoStretchHelper", false);
                        }
                    }
                    catch { }

                    foreach (string lnkName in new[] { "ValoStretch.lnk", "无畏契约真拉伸助手.lnk" })
                    {
                        string p = Path.Combine(_desktopDir, lnkName);
                        try { if (File.Exists(p)) File.Delete(p); } catch { }
                    }

                    try { if (Directory.Exists(_installDir)) Directory.Delete(_installDir, true); } catch { }
                });

                SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);

                _alreadyInstalled = false;
                _installFinished = false;
                _progress.FillColor = AccentGreen;
                UpdateProgress(100, T("卸载完成，已完整还原桌面快捷方式与系统环境", "Uninstalled cleanly and restored original shortcut"));
                _btnPrimary.Text = T("一键安装", "Install Now");
                _btnPrimary.NormalColor = AccentBlue;
                _btnPrimary.HoverColor = AccentBlueHover;
                _btnPrimary.Invalidate();
                _btnUninstall.Enabled = false;
            }
            catch (Exception ex)
            {
                _progress.FillColor = AccentRed;
                UpdateProgress(100, T("卸载异常：", "Uninstall error: ") + ex.Message);
            }
            finally { SetBusy(false); }
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            _btnPrimary.Enabled = !busy;
            _btnUninstall.Enabled = !busy && _alreadyInstalled;
            _chkLocalBuild.Enabled = !busy && _canLocalBuild;
            _chkBindGame.Enabled = !busy && !string.IsNullOrEmpty(_detectedGameLnk);
            _chkDesktopLnk.Enabled = !busy;
        }

        private void UpdateProgress(int val, string msg)
        {
            _progress.Value = val;
            _lblStatus.Text = msg;
        }

        private static void StopRunningHelper()
        {
            try
            {
                var procs = Process.GetProcessesByName("ValoStretchHelper");
                for (int i = 0; i < procs.Length; i++)
                {
                    try { procs[i].Kill(); procs[i].WaitForExit(3000); }
                    catch { }
                    finally { procs[i].Dispose(); }
                }
                Thread.Sleep(250);
            }
            catch { }
        }

        private static string FindCscCompiler()
        {
            string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string[] roots = new[]
            {
                Path.Combine(winDir, @"Microsoft.NET\Framework64\v4.0.30319\csc.exe"),
                Path.Combine(winDir, @"Microsoft.NET\Framework\v4.0.30319\csc.exe")
            };
            for (int i = 0; i < roots.Length; i++)
            {
                if (File.Exists(roots[i])) return roots[i];
            }
            return null;
        }

        private static readonly string[] HelperSourceNames = new[]
        {
            "I18n.cs", "Program.cs", "AppConfig.cs", "DisplayManager.cs", "VibranceManager.cs",
            "ProcessWatcher.cs", "GameLogWatcher.cs", "HotkeyManager.cs",
            "MonitorDeviceHelper.cs", "ValorantConfigHelper.cs", "LauncherBinder.cs",
            "SetupCheckForm.cs", "MainForm.cs"
        };

        private static bool HasCompleteSource(string srcDir)
        {
            if (string.IsNullOrEmpty(srcDir) || !Directory.Exists(srcDir)) return false;
            if (!File.Exists(Path.Combine(srcDir, "app.manifest"))) return false;
            for (int i = 0; i < HelperSourceNames.Length; i++)
            {
                if (!File.Exists(Path.Combine(srcDir, HelperSourceNames[i]))) return false;
            }
            return true;
        }

        private static bool TryCompileLocally(string cscPath, string srcDir, string outExe)
        {
            try
            {
                string manifest = Path.Combine(srcDir, "app.manifest");
                string icoPath = Path.Combine(srcDir, "app.ico");
                var sb = new StringBuilder();
                sb.Append("/nologo /target:winexe /optimize+ /debug- /filealign:512 /codepage:65001 /platform:anycpu ");
                sb.AppendFormat("/win32manifest:\"{0}\" ", manifest);
                if (File.Exists(icoPath)) sb.AppendFormat("/win32icon:\"{0}\" ", icoPath);
                sb.Append("/r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ");
                sb.AppendFormat("/out:\"{0}\" ", outExe);
                for (int i = 0; i < HelperSourceNames.Length; i++)
                {
                    sb.AppendFormat("\"{0}\" ", Path.Combine(srcDir, HelperSourceNames[i]));
                }

                int code = RunHidden(cscPath, sb.ToString(), 25000);
                return code == 0 && File.Exists(outExe);
            }
            catch { return false; }
        }

        private static void TrySaveGuidePathHint(string iniPath, string guideHtmlPath)
        {
            try
            {
                if (!File.Exists(iniPath)) return;
                string[] lines = File.ReadAllLines(iniPath, Encoding.UTF8);
                var list = new List<string>(lines.Length + 1);
                bool replaced = false;
                for (int i = 0; i < lines.Length; i++)
                {
                    if (lines[i].TrimStart().StartsWith("GuideHtmlPath=", StringComparison.OrdinalIgnoreCase))
                    {
                        list.Add("GuideHtmlPath=" + guideHtmlPath);
                        replaced = true;
                    }
                    else list.Add(lines[i]);
                }
                if (!replaced) list.Add("GuideHtmlPath=" + guideHtmlPath);
                File.WriteAllLines(iniPath, list.ToArray(), new UTF8Encoding(false));
            }
            catch { }
        }

        private static void TryUnblockFile(string path)
        {
            try { DeleteFileW(path + ":Zone.Identifier"); } catch { }
        }

        private static int RunHidden(string fileName, string args, int timeoutMs)
        {
            try
            {
                var psi = new ProcessStartInfo { FileName = fileName, Arguments = args, UseShellExecute = false, CreateNoWindow = true };
                using (var p = Process.Start(psi))
                {
                    if (p == null) return -1;
                    p.WaitForExit(timeoutMs);
                    return p.ExitCode;
                }
            }
            catch { return -1; }
        }

        private string FindDesktopGameShortcut()
        {
            foreach (string dir in new[] { _desktopDir, _commonDesktopDir })
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
                try
                {
                    foreach (string f in Directory.GetFiles(dir, "*.lnk"))
                    {
                        string name = Path.GetFileNameWithoutExtension(f);
                        bool matchGame = name.IndexOf("无畏契约", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                         name.IndexOf("VALORANT", StringComparison.OrdinalIgnoreCase) >= 0;
                        bool exclude = name.IndexOf("拉伸", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                       name.IndexOf("助手", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                       name.IndexOf("备份", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                       name.IndexOf("ValoStretch", StringComparison.OrdinalIgnoreCase) >= 0;
                        if (matchGame && !exclude) return f;
                    }
                }
                catch { }
            }
            return null;
        }

        private void BindGameShortcut(string gameLnkPath)
        {
            string backupLnk = Path.Combine(_installDir, "无畏契约(原版快捷方式备份).lnk");
            string recordPath = Path.Combine(_installDir, "bound_shortcut.txt");
            string curTarget = ReadShortcutProperty(gameLnkPath, "TargetPath");
            bool alreadyBound = !string.IsNullOrEmpty(curTarget) &&
                                curTarget.IndexOf("ValoStretchHelper.exe", StringComparison.OrdinalIgnoreCase) >= 0;

            string iconLoc;
            if (alreadyBound)
            {
                if (!File.Exists(backupLnk)) return;
                iconLoc = ReadShortcutProperty(gameLnkPath, "IconLocation");
            }
            else
            {
                File.Copy(gameLnkPath, backupLnk, true);
                iconLoc = ReadShortcutProperty(gameLnkPath, "IconLocation");
                if (string.IsNullOrWhiteSpace(iconLoc) || iconLoc == ",0")
                {
                    if (!string.IsNullOrWhiteSpace(curTarget)) iconLoc = curTarget + ",0";
                }
            }

            SaveShortcut(gameLnkPath, _targetExe,
                string.Format("--minimized --launch \"{0}\"", backupLnk),
                _installDir, iconLoc, "Launch VALORANT with ValoStretch");

            File.WriteAllText(recordPath, gameLnkPath, new UTF8Encoding(false));
        }

        private void RestoreBoundGameShortcut()
        {
            string backupLnk = Path.Combine(_installDir, "无畏契约(原版快捷方式备份).lnk");
            string recordPath = Path.Combine(_installDir, "bound_shortcut.txt");
            if (!File.Exists(backupLnk)) return;

            string target = File.Exists(recordPath)
                ? File.ReadAllText(recordPath, Encoding.UTF8).Trim()
                : FindDesktopGameShortcut();
            if (!string.IsNullOrEmpty(target))
            {
                try { File.Copy(backupLnk, target, true); } catch { }
            }
        }

        private static string ReadShortcutProperty(string lnkPath, string propName)
        {
            object shell = null, sc = null;
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                shell = Activator.CreateInstance(t);
                sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                object val = sc.GetType().InvokeMember(propName, BindingFlags.GetProperty, null, sc, null);
                return val != null ? val.ToString() : "";
            }
            catch { return ""; }
            finally
            {
                if (sc != null) Marshal.FinalReleaseComObject(sc);
                if (shell != null) Marshal.FinalReleaseComObject(shell);
            }
        }

        private static void SaveShortcut(string lnkPath, string targetPath, string args, string workDir, string iconLoc, string desc)
        {
            object shell = null, sc = null;
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                shell = Activator.CreateInstance(t);
                sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                Type sct = sc.GetType();
                sct.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { targetPath });
                sct.InvokeMember("Arguments", BindingFlags.SetProperty, null, sc, new object[] { args ?? "" });
                sct.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { workDir ?? "" });
                if (!string.IsNullOrWhiteSpace(iconLoc)) sct.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { iconLoc });
                if (!string.IsNullOrWhiteSpace(desc)) sct.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { desc });
                sct.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
            }
            finally
            {
                if (sc != null) Marshal.FinalReleaseComObject(sc);
                if (shell != null) Marshal.FinalReleaseComObject(shell);
            }
        }
    }

    internal static class InstallerProgram
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main()
        {
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new InstallerForm());
        }
    }
}
