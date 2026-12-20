using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace ValoStretchHelper
{
    public class DisplayTargetInfo
    {
        public string DeviceName { get; set; }
        public int Index { get; set; }
        public bool IsPrimary { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public string AdapterVendor { get; set; }

        public string DisplayLabel
        {
            get
            {
                string tag = IsPrimary
                    ? I18n.T("主屏", "Primary")
                    : (I18n.T("副屏", "Display ") + Index);
                string gpu = string.IsNullOrEmpty(AdapterVendor) ? "" : (" · " + AdapterVendor);
                return string.Format("{0} · {1}×{2}{3}", tag, Width, Height, gpu);
            }
        }
    }

    public class DisplayGpuInfo
    {
        public string ActiveAdapterName { get; set; }
        public string ActiveVendor { get; set; } // "NVIDIA", "AMD", "Intel", ""
        public bool IsHybridGraphics { get; set; }
        public string HybridSummary { get; set; }
    }

    public class DisplayModeInfo
    {
        public int Width { get; set; }
        public int Height { get; set; }
        public int RefreshRate { get; set; }
        public int FixedOutput { get; set; }
        public int BitsPerPel { get; set; }

        public string ResolutionKey
        {
            get { return Width + "x" + Height; }
        }

        public override string ToString()
        {
            return string.Format("{0} x {1} @ {2}Hz", Width, Height, RefreshRate);
        }
    }

    public class BridgeRecommendation
    {
        public int Width { get; set; }
        public int Height { get; set; }
        public int RefreshRate { get; set; }
        public int DisplayMaxHz { get; set; }
        public bool ExistsInSystem { get; set; }
        public bool TargetNativelySupportsFill { get; set; }
        public string IdealKey { get; set; }

        public string ResolutionKey { get { return Width + "x" + Height; } }
        public bool IsFullRefresh { get { return ExistsInSystem && RefreshRate >= DisplayMaxHz && DisplayMaxHz > 0; } }
    }

    public class ResolutionHealthInfo
    {
        public int Width { get; set; }
        public int Height { get; set; }
        public bool Exists { get; set; }
        public int MaxModeHz { get; set; }
        public int DisplayMaxHz { get; set; }

        public bool IsFullRefresh { get { return Exists && MaxModeHz >= DisplayMaxHz && DisplayMaxHz > 0; } }

        public string StatusText
        {
            get
            {
                if (!Exists) return I18n.T("未创建", "Not created");
                if (IsFullRefresh) return string.Format(I18n.T("✓ 满刷 {0}Hz", "OK {0}Hz"), MaxModeHz);
                return string.Format(I18n.T("⚠ 仅 {0}Hz (低于最高 {1}Hz)", "{0}Hz (below {1}Hz)"), MaxModeHz, DisplayMaxHz);
            }
        }
    }

    public class SwitchResult
    {
        public bool Success { get; set; }
        public bool IsReducedRefresh { get; set; }
        public int DisplayMaxHz { get; set; }
        public string Message { get; set; }
        public DisplayModeInfo AppliedMode { get; set; }
    }

    public class QuickPresetInfo
    {
        public int BridgeWidth { get; set; }
        public int BridgeHeight { get; set; }
        public int StretchWidth { get; set; }
        public int StretchHeight { get; set; }
        public string TierTag { get; set; }
        public string Description { get; set; }
        public bool IsAvailable { get; set; }
        public int EffectiveHz { get; set; }
        public int DisplayMaxHz { get; set; }
        public bool MatchesNativeTier { get; set; }

        public bool IsSingleStep { get { return BridgeWidth == StretchWidth && BridgeHeight == StretchHeight; } }
        public bool IsFullRefresh { get { return IsAvailable && EffectiveHz >= DisplayMaxHz && DisplayMaxHz > 0; } }

        public string DisplayTitle
        {
            get
            {
                if (IsSingleStep) return string.Format(I18n.T("仅 {0}×{1}", "{0}×{1} Only"), BridgeWidth, BridgeHeight);
                return string.Format("{0}×{1} → {2}×{3}", BridgeWidth, BridgeHeight, StretchWidth, StretchHeight);
            }
        }
    }

    public class HealthCheckTarget
    {
        public int Width { get; set; }
        public int Height { get; set; }
        public string RoleTag { get; set; }
        public bool IsBridge { get; set; }
    }

    /// <summary>
    /// 极致流畅、单次遍历零堆分配（Zero-LINQ）的 Win32 官方显示 API 封装。
    /// 支持自动最高刷新率、拉伸模式优先、独占全屏驱动忙时自动重试、动态切换重启复原。
    /// </summary>
    public static class DisplayManager
    {
        private const int ENUM_CURRENT_SETTINGS = -1;
        private const int ENUM_REGISTRY_SETTINGS = -2;
        private const int EDS_RAWMODE = 0x00000002;
        private const int DISPLAY_DEVICE_ACTIVE = 0x00000001;
        private const int DISPLAY_DEVICE_PRIMARY_DEVICE = 0x00000004;

        private const int DM_BITSPERPEL = 0x00040000;
        private const int DM_PELSWIDTH = 0x00080000;
        private const int DM_PELSHEIGHT = 0x00100000;
        private const int DM_DISPLAYFREQUENCY = 0x00400000;
        private const int DM_DISPLAYFIXEDOUTPUT = 0x20000000;

        private const int DMDFO_DEFAULT = 0;
        private const int DMDFO_STRETCH = 1;
        private const int DMDFO_CENTER = 2;

        private const int CDS_DYNAMIC = 0;
        private const int DISP_CHANGE_SUCCESSFUL = 0;
        private const int DISP_CHANGE_RESTART = 1;
        private const int DISP_CHANGE_FAILED = -1;
        private const int DISP_CHANGE_BADMODE = -2;
        private const int DISP_CHANGE_NOTUPDATED = -3;
        private const int DISP_CHANGE_BADFLAGS = -4;
        private const int DISP_CHANGE_BADPARAM = -5;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmDeviceName;
            public short dmSpecVersion;
            public short dmDriverVersion;
            public short dmSize;
            public short dmDriverExtra;
            public int dmFields;
            public int dmPositionX;
            public int dmPositionY;
            public int dmDisplayOrientation;
            public int dmDisplayFixedOutput;
            public short dmColor;
            public short dmDuplex;
            public short dmYResolution;
            public short dmTTOption;
            public short dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel;
            public int dmPelsWidth;
            public int dmPelsHeight;
            public int dmDisplayFlags;
            public int dmDisplayFrequency;
            public int dmICMMethod;
            public int dmICMIntent;
            public int dmMediaType;
            public int dmDitherType;
            public int dmReserved1;
            public int dmReserved2;
            public int dmPanningWidth;
            public int dmPanningHeight;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DISPLAY_DEVICE
        {
            public int cb;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceString;
            public int StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceKey;
        }

        private static readonly short DevModeSize = (short)Marshal.SizeOf(typeof(DEVMODE));

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplayDevices(
            string lpDevice, uint iDevNum, ref DISPLAY_DEVICE lpDisplayDevice, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplaySettingsEx(
            string lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode, int dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int ChangeDisplaySettingsEx(
            string lpszDeviceName, ref DEVMODE lpDevMode, IntPtr hwnd, int dwflags, IntPtr lParam);

        private static string NormalizeDeviceName(string deviceName)
        {
            return string.IsNullOrWhiteSpace(deviceName) ? null : deviceName.Trim();
        }

        private static string ClassifyGpuVendor(string adapterName)
        {
            if (string.IsNullOrEmpty(adapterName)) return "";
            if (adapterName.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0 ||
                adapterName.IndexOf("GeForce", StringComparison.OrdinalIgnoreCase) >= 0 ||
                adapterName.IndexOf("RTX", StringComparison.OrdinalIgnoreCase) >= 0 ||
                adapterName.IndexOf("GTX", StringComparison.OrdinalIgnoreCase) >= 0)
                return "NVIDIA";
            if (adapterName.IndexOf("AMD", StringComparison.OrdinalIgnoreCase) >= 0 ||
                adapterName.IndexOf("Radeon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                adapterName.IndexOf("ATI ", StringComparison.OrdinalIgnoreCase) >= 0)
                return "AMD";
            if (adapterName.IndexOf("Intel", StringComparison.OrdinalIgnoreCase) >= 0 ||
                adapterName.IndexOf("Arc", StringComparison.OrdinalIgnoreCase) >= 0 ||
                adapterName.IndexOf("Iris", StringComparison.OrdinalIgnoreCase) >= 0 ||
                adapterName.IndexOf("UHD", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Intel";
            return "";
        }

        /// <summary>
        /// 纯只读检测指定显示器实际负责输出与缩放的显卡厂商，以及是否处于混合双显卡环境（如 AMD/Intel 核显输出 + NVIDIA 独显渲染）。
        /// </summary>
        public static DisplayGpuInfo GetDisplayGpuInfo(string deviceName = null)
        {
            string target = NormalizeDeviceName(deviceName);
            var info = new DisplayGpuInfo { ActiveAdapterName = "", ActiveVendor = "", HybridSummary = "" };
            bool seenNv = false, seenAmd = false, seenIntel = false;

            try
            {
                var dd = new DISPLAY_DEVICE();
                dd.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
                for (uint i = 0; EnumDisplayDevices(null, i, ref dd, 0); i++)
                {
                    string v = ClassifyGpuVendor(dd.DeviceString);
                    if (v == "NVIDIA") seenNv = true;
                    else if (v == "AMD") seenAmd = true;
                    else if (v == "Intel") seenIntel = true;

                    bool isTarget = target != null
                        ? string.Equals(dd.DeviceName, target, StringComparison.OrdinalIgnoreCase)
                        : ((dd.StateFlags & DISPLAY_DEVICE_PRIMARY_DEVICE) != 0);

                    if (isTarget && string.IsNullOrEmpty(info.ActiveAdapterName))
                    {
                        info.ActiveAdapterName = dd.DeviceString ?? "";
                        info.ActiveVendor = v;
                    }
                    dd.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
                }

                // 若单靠主设备位没匹配到，取第一个活跃显示适配器
                if (string.IsNullOrEmpty(info.ActiveVendor))
                {
                    dd = new DISPLAY_DEVICE();
                    dd.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
                    for (uint i = 0; EnumDisplayDevices(null, i, ref dd, 0); i++)
                    {
                        if ((dd.StateFlags & DISPLAY_DEVICE_ACTIVE) != 0)
                        {
                            info.ActiveAdapterName = dd.DeviceString ?? "";
                            info.ActiveVendor = ClassifyGpuVendor(dd.DeviceString);
                            break;
                        }
                        dd.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
                    }
                }

                // 兼容混合显卡（NVIDIA 独显作为无直连输出的渲染卡时，也可通过系统目录 nvapi64.dll 识别）
                if (!seenNv && (seenAmd || seenIntel))
                {
                    string sysDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
                    if (System.IO.File.Exists(System.IO.Path.Combine(sysDir, "nvapi64.dll"))) seenNv = true;
                }

                int vendorCount = (seenNv ? 1 : 0) + (seenAmd ? 1 : 0) + (seenIntel ? 1 : 0);
                info.IsHybridGraphics = (vendorCount >= 2);
                if (info.IsHybridGraphics && !string.IsNullOrEmpty(info.ActiveVendor))
                {
                    if (info.ActiveVendor == "AMD" && seenNv)
                        info.HybridSummary = I18n.T("AMD 核显输出 + NVIDIA 独显", "AMD iGPU Output + NVIDIA dGPU");
                    else if (info.ActiveVendor == "Intel" && seenNv)
                        info.HybridSummary = I18n.T("Intel 核显输出 + NVIDIA 独显", "Intel iGPU Output + NVIDIA dGPU");
                    else if (info.ActiveVendor == "Intel" && seenAmd)
                        info.HybridSummary = I18n.T("Intel 核显输出 + AMD 独显", "Intel iGPU Output + AMD dGPU");
                    else
                        info.HybridSummary = info.ActiveVendor + I18n.T(" 输出 (混合显卡)", " Output (Hybrid)");
                }
                else
                {
                    info.HybridSummary = info.ActiveVendor;
                }
            }
            catch { }
            return info;
        }

        public static bool IsUltrawide(int width, int height)
        {
            return height > 0 && ((double)width / height) >= 2.15;
        }

        /// <summary>
        /// 获取当前连接的所有物理显示输出（主屏排第一），供多屏/混合显卡电脑精准选择目标游戏屏。
        /// </summary>
        public static List<DisplayTargetInfo> GetAllDisplays()
        {
            var list = new List<DisplayTargetInfo>();
            try
            {
                var screens = Screen.AllScreens;
                int subIdx = 1;
                for (int i = 0; i < screens.Length; i++)
                {
                    var s = screens[i];
                    var cur = GetCurrentMode(s.DeviceName);
                    int w = cur != null ? cur.Width : s.Bounds.Width;
                    int h = cur != null ? cur.Height : s.Bounds.Height;
                    var gpu = GetDisplayGpuInfo(s.DeviceName);
                    list.Add(new DisplayTargetInfo
                    {
                        DeviceName = s.DeviceName,
                        IsPrimary = s.Primary,
                        Index = s.Primary ? 0 : subIdx++,
                        Width = w,
                        Height = h,
                        AdapterVendor = gpu.ActiveVendor
                    });
                }
                list.Sort((a, b) => b.IsPrimary.CompareTo(a.IsPrimary));
            }
            catch { }
            return list;
        }

        /// <summary>
        /// 校验配置中记录的目标显示器在当前是否有效；单屏或拔掉副屏时自动安全回落主屏(null)。
        /// </summary>
        public static string ResolveValidDeviceName(string configuredDevice)
        {
            string norm = NormalizeDeviceName(configuredDevice);
            if (norm == null) return null;
            try
            {
                var screens = Screen.AllScreens;
                if (screens.Length <= 1) return null;
                for (int i = 0; i < screens.Length; i++)
                {
                    if (string.Equals(screens[i].DeviceName, norm, StringComparison.OrdinalIgnoreCase))
                    {
                        return screens[i].Primary ? null : screens[i].DeviceName;
                    }
                }
            }
            catch { }
            return null;
        }

        /// <summary>
        /// 多屏/笔记本外接显示器智能解析目标屏幕：
        /// - 若用户手动指定了固定屏幕且仍在线，则严格切该屏；
        /// - 若保持默认自动模式（configuredDevice 为空）且当前为多屏环境，
        ///   则通过只读 Screen.FromHandle(gameHwnd) 自动识别无畏契约窗口正显示在哪块屏幕（笔记本内屏或外接高刷屏）。
        /// </summary>
        public static string ResolveAutoTargetDevice(string configuredDevice, IntPtr gameHwnd)
        {
            string explicitDev = NormalizeDeviceName(configuredDevice);
            if (explicitDev != null)
            {
                return ResolveValidDeviceName(explicitDev);
            }

            try
            {
                var screens = Screen.AllScreens;
                if (screens.Length <= 1 || gameHwnd == IntPtr.Zero) return null;
                var gameScreen = Screen.FromHandle(gameHwnd);
                if (gameScreen != null && !gameScreen.Primary && !string.IsNullOrWhiteSpace(gameScreen.DeviceName))
                {
                    return gameScreen.DeviceName;
                }
            }
            catch { }
            return null;
        }

        public static DisplayModeInfo GetCurrentMode(string deviceName = null)
        {
            deviceName = NormalizeDeviceName(deviceName);
            DEVMODE dm = new DEVMODE();
            dm.dmSize = DevModeSize;
            if (!EnumDisplaySettingsEx(deviceName, ENUM_CURRENT_SETTINGS, ref dm, 0))
            {
                return null;
            }
            return new DisplayModeInfo
            {
                Width = dm.dmPelsWidth,
                Height = dm.dmPelsHeight,
                RefreshRate = dm.dmDisplayFrequency,
                FixedOutput = dm.dmDisplayFixedOutput,
                BitsPerPel = dm.dmBitsPerPel
            };
        }

        /// <summary>
        /// 仅在展开设置下拉框时调用，返回去重后的可用分辨率（记录最高刷新率）。
        /// </summary>
        public static List<DisplayModeInfo> GetDistinctResolutions(string deviceName = null)
        {
            deviceName = NormalizeDeviceName(deviceName);
            var map = new Dictionary<long, DisplayModeInfo>(32);
            DEVMODE dm = new DEVMODE();
            dm.dmSize = DevModeSize;

            for (int i = 0; EnumDisplaySettingsEx(deviceName, i, ref dm, EDS_RAWMODE); i++)
            {
                if (dm.dmBitsPerPel < 32 && dm.dmBitsPerPel != 0) continue;
                long key = ((long)dm.dmPelsWidth << 32) | (uint)dm.dmPelsHeight;
                DisplayModeInfo existing;
                if (!map.TryGetValue(key, out existing) ||
                    dm.dmDisplayFrequency > existing.RefreshRate ||
                    (dm.dmDisplayFrequency == existing.RefreshRate && dm.dmDisplayFixedOutput == DMDFO_STRETCH))
                {
                    map[key] = new DisplayModeInfo
                    {
                        Width = dm.dmPelsWidth,
                        Height = dm.dmPelsHeight,
                        RefreshRate = dm.dmDisplayFrequency,
                        FixedOutput = dm.dmDisplayFixedOutput,
                        BitsPerPel = dm.dmBitsPerPel
                    };
                }
            }

            var result = new List<DisplayModeInfo>(map.Values);
            result.Sort((a, b) =>
            {
                int w = b.Width.CompareTo(a.Width);
                return w != 0 ? w : b.Height.CompareTo(a.Height);
            });
            return result;
        }

        /// <summary>
        /// 获取当前显示器全部可用模式中的最高物理刷新率（如 144Hz / 240Hz / 360Hz / 430Hz）。
        /// </summary>
        public static int GetDisplayMaxRefreshRate(string deviceName = null)
        {
            deviceName = NormalizeDeviceName(deviceName);
            int maxHz = 0;
            DEVMODE dm = new DEVMODE();
            dm.dmSize = DevModeSize;

            for (int i = 0; EnumDisplaySettingsEx(deviceName, i, ref dm, EDS_RAWMODE); i++)
            {
                if (dm.dmBitsPerPel < 32 && dm.dmBitsPerPel != 0) continue;
                if (dm.dmDisplayFrequency > maxHz) maxHz = dm.dmDisplayFrequency;
            }
            return maxHz;
        }

        /// <summary>
        /// 检测指定分辨率是否存在以及能否跑满显示器最高刷新率。
        /// </summary>
        public static ResolutionHealthInfo CheckResolutionHealth(int width, int height, string deviceName = null)
        {
            deviceName = NormalizeDeviceName(deviceName);
            int displayMaxHz = 0;
            int modeMaxHz = 0;
            bool exists = false;

            DEVMODE dm = new DEVMODE();
            dm.dmSize = DevModeSize;

            for (int i = 0; EnumDisplaySettingsEx(deviceName, i, ref dm, EDS_RAWMODE); i++)
            {
                if (dm.dmBitsPerPel < 32 && dm.dmBitsPerPel != 0) continue;
                if (dm.dmDisplayFrequency > displayMaxHz) displayMaxHz = dm.dmDisplayFrequency;
                if (dm.dmPelsWidth == width && dm.dmPelsHeight == height)
                {
                    exists = true;
                    if (dm.dmDisplayFrequency > modeMaxHz) modeMaxHz = dm.dmDisplayFrequency;
                }
            }

            return new ResolutionHealthInfo
            {
                Width = width,
                Height = height,
                Exists = exists,
                MaxModeHz = modeMaxHz,
                DisplayMaxHz = displayMaxHz
            };
        }

        /// <summary>
        /// 无畏契约原生允许“全屏窗口 + 填充”的最小宽高比阈值（如 1280/882=1.4512, 1568/1080=1.4519）。
        /// </summary>
        public const double MinFillAspectRatio = 1.4505;

        public static bool SupportsNativeFill(int width, int height)
        {
            return height > 0 && ((double)width / height) >= MinFillAspectRatio;
        }

        /// <summary>
        /// 为任意目标分辨率精准推荐“原生支持填充 + 切换最快 + 满刷优先”的关联引导分辨率：
        /// - 1280x960 / 1280x1024 -> 优先同宽 1280x882
        /// - 1440x1080 / 1350x1080 -> 优先同高 1568x1080
        /// - 1920x1440 (2K 4:3)    -> 优先同高 2096x1440 / 2092x1440
        /// - 若系统尚未创建理想配对，则从系统实际已有且 >=1.451 比例的满刷模式中按同宽/同高+最近像素排序回退。
        /// </summary>
        public static BridgeRecommendation RecommendBridgeForTarget(int targetW, int targetH, string deviceName = null)
        {
            deviceName = NormalizeDeviceName(deviceName);
            var all = GetDistinctResolutions(deviceName);
            int maxHz = 0;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].RefreshRate > maxHz) maxHz = all[i].RefreshRate;
            }

            // 若目标本身就 >= 1.451（如 1280x882、1568x1080），它自己就原生支持填充，无需二段引导
            if (SupportsNativeFill(targetW, targetH))
            {
                var self = FindModeInList(all, targetW, targetH);
                return new BridgeRecommendation
                {
                    Width = targetW,
                    Height = targetH,
                    RefreshRate = self != null ? self.RefreshRate : 0,
                    DisplayMaxHz = maxHz,
                    ExistsInSystem = self != null,
                    TargetNativelySupportsFill = true,
                    IdealKey = targetW + "x" + targetH
                };
            }

            // 1. 构造理想黄金配对候选表（同高或同宽，最小像素变动 = 切换最快；兼容带鱼屏原生 16:9 / 16:10 满刷回退）
            var maxPhys = GetMaxPhysicalMode(deviceName);
            bool ultrawide = maxPhys != null && IsUltrawide(maxPhys.Width, maxPhys.Height);
            var idealCandidates = new List<Tuple<int, int>>();
            if (targetH == 1080)
            {
                idealCandidates.Add(Tuple.Create(1568, 1080));
                if (ultrawide) idealCandidates.Add(Tuple.Create(1920, 1080));
                idealCandidates.Add(Tuple.Create(1280, 882));
            }
            else if (targetW == 1280)
            {
                idealCandidates.Add(Tuple.Create(1280, 882));
                idealCandidates.Add(Tuple.Create(1568, 1080));
            }
            else if (targetH == 1440)
            {
                idealCandidates.Add(Tuple.Create(2096, 1440));
                idealCandidates.Add(Tuple.Create(2092, 1440));
                if (ultrawide) idealCandidates.Add(Tuple.Create(2560, 1440));
                idealCandidates.Add(Tuple.Create(1568, 1080));
                idealCandidates.Add(Tuple.Create(1280, 882));
            }
            else if (targetH == 1600)
            {
                idealCandidates.Add(Tuple.Create(2324, 1600));
                idealCandidates.Add(Tuple.Create(2328, 1600));
                if (ultrawide) idealCandidates.Add(Tuple.Create(2560, 1600));
                idealCandidates.Add(Tuple.Create(2096, 1440));
                idealCandidates.Add(Tuple.Create(1568, 1080));
            }
            else if (targetH == 2160)
            {
                idealCandidates.Add(Tuple.Create(3136, 2160));
                idealCandidates.Add(Tuple.Create(2096, 1440));
                idealCandidates.Add(Tuple.Create(1568, 1080));
            }
            else
            {
                int idealW = ((int)Math.Ceiling(targetH * 1.452 / 2.0)) * 2;
                idealCandidates.Add(Tuple.Create(idealW, targetH));
                idealCandidates.Add(Tuple.Create(1280, 882));
                idealCandidates.Add(Tuple.Create(1568, 1080));
            }

            string idealKey = idealCandidates[0].Item1 + "x" + idealCandidates[0].Item2;

            // 先检查理想黄金配对中，是否有系统已存在且满刷的
            for (int i = 0; i < idealCandidates.Count; i++)
            {
                var hit = FindModeInList(all, idealCandidates[i].Item1, idealCandidates[i].Item2);
                if (hit != null && hit.RefreshRate >= maxHz)
                {
                    return new BridgeRecommendation
                    {
                        Width = hit.Width,
                        Height = hit.Height,
                        RefreshRate = hit.RefreshRate,
                        DisplayMaxHz = maxHz,
                        ExistsInSystem = true,
                        TargetNativelySupportsFill = false,
                        IdealKey = idealKey
                    };
                }
            }

            // 次优：检查理想黄金配对中系统已存在的（即使略降刷）
            for (int i = 0; i < idealCandidates.Count; i++)
            {
                var hit = FindModeInList(all, idealCandidates[i].Item1, idealCandidates[i].Item2);
                if (hit != null)
                {
                    return new BridgeRecommendation
                    {
                        Width = hit.Width,
                        Height = hit.Height,
                        RefreshRate = hit.RefreshRate,
                        DisplayMaxHz = maxHz,
                        ExistsInSystem = true,
                        TargetNativelySupportsFill = false,
                        IdealKey = idealKey
                    };
                }
            }

            // 2. 若系统未建 1280x882 / 1568x1080，则从系统实际存在且比例 >= 1.451 的分辨率中
            //    按：满刷优先 -> 同宽或同高（切换最快） -> 比例最接近 1.451 且像素最近
            DisplayModeInfo bestFallback = null;
            double bestScore = double.NegativeInfinity;
            long targetArea = (long)targetW * targetH;

            for (int i = 0; i < all.Count; i++)
            {
                var m = all[i];
                if (!SupportsNativeFill(m.Width, m.Height)) continue;

                double ratio = (double)m.Width / m.Height;
                bool fullHz = (m.RefreshRate >= maxHz && maxHz > 0);
                bool sameAxis = (m.Width == targetW || m.Height == targetH);
                double areaDiff = Math.Abs((long)m.Width * m.Height - targetArea) / (double)Math.Max(1L, targetArea);

                double score = 0;
                if (fullHz) score += 10000;
                if (sameAxis) score += 2000;
                score += m.RefreshRate * 2;
                score -= Math.Abs(ratio - 1.452) * 500;
                score -= areaDiff * 300;

                if (bestFallback == null || score > bestScore)
                {
                    bestFallback = m;
                    bestScore = score;
                }
            }

            if (bestFallback != null)
            {
                return new BridgeRecommendation
                {
                    Width = bestFallback.Width,
                    Height = bestFallback.Height,
                    RefreshRate = bestFallback.RefreshRate,
                    DisplayMaxHz = maxHz,
                    ExistsInSystem = true,
                    TargetNativelySupportsFill = false,
                    IdealKey = idealKey
                };
            }

            return new BridgeRecommendation
            {
                Width = idealCandidates[0].Item1,
                Height = idealCandidates[0].Item2,
                RefreshRate = 0,
                DisplayMaxHz = maxHz,
                ExistsInSystem = false,
                TargetNativelySupportsFill = false,
                IdealKey = idealKey
            };
        }

        private static DisplayModeInfo FindModeInList(List<DisplayModeInfo> list, int w, int h)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Width == w && list[i].Height == h) return list[i];
            }
            return null;
        }

        /// <summary>
        /// 读取 Windows 注册表中保存的默认原生桌面模式，用于辅助避开 AMD VSR / NVIDIA DSR 虚拟超分辨率干扰。
        /// </summary>
        public static DisplayModeInfo GetRegistryDefaultMode(string deviceName = null)
        {
            deviceName = NormalizeDeviceName(deviceName);
            DEVMODE dm = new DEVMODE();
            dm.dmSize = DevModeSize;
            if (!EnumDisplaySettingsEx(deviceName, ENUM_REGISTRY_SETTINGS, ref dm, 0))
            {
                return null;
            }
            if (dm.dmPelsWidth <= 0 || dm.dmPelsHeight <= 0) return null;
            return new DisplayModeInfo
            {
                Width = dm.dmPelsWidth,
                Height = dm.dmPelsHeight,
                RefreshRate = dm.dmDisplayFrequency,
                FixedOutput = dm.dmDisplayFixedOutput,
                BitsPerPel = dm.dmBitsPerPel
            };
        }

        /// <summary>
        /// 获取指定屏幕的最高物理分辨率与最高刷新率（零 LINQ；若开启了 VSR/DSR 虚拟超分则优先尊重非拉伸原生桌面上限，防恢复越界裁切）。
        /// </summary>
        public static DisplayModeInfo GetMaxPhysicalMode(string deviceName = null)
        {
            var all = GetDistinctResolutions(deviceName);
            if (all.Count == 0) return GetCurrentMode(deviceName);

            var reg = GetRegistryDefaultMode(deviceName);
            // 若注册表原生桌面是标准的宽屏/带鱼屏分辨率（>= 16:10 且 >= 1280），则以同频/物理上限防 VSR/DSR 虚拟 4K 越界
            if (reg != null && reg.Width >= 1280 && reg.Height >= 720 && ((double)reg.Width / reg.Height) >= 1.55)
            {
                var regMatch = FindModeInList(all, reg.Width, reg.Height);
                if (regMatch != null) return regMatch;
                return reg;
            }

            DisplayModeInfo best = all[0];
            long bestArea = (long)best.Width * best.Height;
            for (int i = 1; i < all.Count; i++)
            {
                long area = (long)all[i].Width * all[i].Height;
                if (area > bestArea || (area == bestArea && all[i].RefreshRate > best.RefreshRate))
                {
                    best = all[i];
                    bestArea = area;
                }
            }
            return best;
        }

        /// <summary>
        /// 全屏幕档位快速拉伸方案引擎：自动识别 21:9/32:9 带鱼屏、1080P、2K(1440p)、2.5K 16:10(1600p)、4K(2160p) 与经典屏。
        /// </summary>
        public static List<QuickPresetInfo> GetQuickPresets(string deviceName = null)
        {
            deviceName = NormalizeDeviceName(deviceName);
            var modes = GetDistinctResolutions(deviceName);
            var phys = GetMaxPhysicalMode(deviceName);
            int maxHz = 0;
            int maxPhysW = phys != null ? phys.Width : 1920;
            int maxPhysH = phys != null ? phys.Height : 1080;

            for (int i = 0; i < modes.Count; i++)
            {
                if (modes[i].RefreshRate > maxHz) maxHz = modes[i].RefreshRate;
            }

            bool ultrawide = IsUltrawide(maxPhysW, maxPhysH);

            // 兼容 2K 常见的 2096x1440 / 2092x1440 以及 2.5K 16:10 的 2324x1600 / 2328x1600
            int bridge2kW = (FindModeInList(modes, 2096, 1440) != null || FindModeInList(modes, 2092, 1440) == null) ? 2096 : 2092;
            int bridge1600W = (FindModeInList(modes, 2324, 1600) != null || FindModeInList(modes, 2328, 1600) == null) ? 2324 : 2328;

            var list = new List<QuickPresetInfo>();

            // 带鱼屏专属档位（21:9 / 32:9：3440×1440、5120×1440、3840×1600、2560×1080、3840×1080）
            if (ultrawide)
            {
                string uwTag = I18n.T("带鱼", "UW");
                if (maxPhysH == 1600)
                {
                    AddPreset(list, modes, maxHz, 2560, 1600, 2560, 1600, uwTag, I18n.T("16:10 铺满 · 免二段", "16:10 Full · 1-Step"), true);
                    int uw1600Bridge = FindModeInList(modes, bridge1600W, 1600) != null ? bridge1600W : (FindModeInList(modes, 2560, 1600) != null ? 2560 : bridge1600W);
                    AddPreset(list, modes, maxHz, uw1600Bridge, 1600, 2132, 1600, uwTag, I18n.T("4:3 铺满带鱼", "4:3 Ultrawide"), true);
                }
                else if (maxPhysH == 1440)
                {
                    AddPreset(list, modes, maxHz, 2560, 1440, 2560, 1440, uwTag, I18n.T("16:9 铺满 · 免二段", "16:9 Full · 1-Step"), true);
                    int uw1440Bridge = FindModeInList(modes, bridge2kW, 1440) != null ? bridge2kW : (FindModeInList(modes, 2560, 1440) != null ? 2560 : bridge2kW);
                    AddPreset(list, modes, maxHz, uw1440Bridge, 1440, 1920, 1440, uwTag, I18n.T("4:3 铺满带鱼", "4:3 Ultrawide"), true);
                    AddPreset(list, modes, maxHz, uw1440Bridge, 1440, 1800, 1440, uwTag, I18n.T("5:4 极宽", "5:4 Ultra"), true);
                }
                else if (maxPhysH == 1080)
                {
                    AddPreset(list, modes, maxHz, 1920, 1080, 1920, 1080, uwTag, I18n.T("16:9 铺满 · 免二段", "16:9 Full · 1-Step"), true);
                    int uw1080Bridge = FindModeInList(modes, 1568, 1080) != null ? 1568 : (FindModeInList(modes, 1920, 1080) != null ? 1920 : 1568);
                    AddPreset(list, modes, maxHz, uw1080Bridge, 1080, 1440, 1080, uwTag, I18n.T("4:3 铺满带鱼", "4:3 Ultrawide"), true);
                    AddPreset(list, modes, maxHz, uw1080Bridge, 1080, 1350, 1080, uwTag, I18n.T("5:4 极宽", "5:4 Ultra"), true);
                }
            }

            // 4K 档 (3840x2160)
            if (maxPhysH >= 2160)
            {
                bool match4k = (!ultrawide && maxPhysH >= 2160);
                AddPreset(list, modes, maxHz, 3136, 2160, 2880, 2160, "4K", I18n.T("4:3 超清", "4:3 UHD"), match4k);
                AddPreset(list, modes, maxHz, 3136, 2160, 3136, 2160, "4K", I18n.T("免二段", "1-Step"), match4k);
            }

            // 2.5K 16:10 笔记本档 (2560x1600)
            if (maxPhysH == 1600 || (maxPhysW >= 2560 && maxPhysH >= 1600 && maxPhysH < 2160))
            {
                bool match1600 = (!ultrawide && maxPhysH == 1600);
                AddPreset(list, modes, maxHz, bridge1600W, 1600, 2132, 1600, "2.5K", I18n.T("4:3 满高", "4:3 16:10"), match1600);
                AddPreset(list, modes, maxHz, bridge1600W, 1600, bridge1600W, 1600, "2.5K", I18n.T("免二段", "1-Step"), match1600);
            }

            // 2K 档 (2560x1440 及以上)
            if (maxPhysH >= 1440)
            {
                bool match2k = (!ultrawide && maxPhysH == 1440);
                AddPreset(list, modes, maxHz, bridge2kW, 1440, 1920, 1440, "2K", I18n.T("4:3 高清", "4:3 QHD"), match2k);
                AddPreset(list, modes, maxHz, bridge2kW, 1440, 1800, 1440, "2K", I18n.T("5:4 更宽", "5:4 Wide"), match2k);
                AddPreset(list, modes, maxHz, bridge2kW, 1440, bridge2kW, 1440, "2K", I18n.T("免二段", "1-Step"), match2k);
            }

            // 1080P 档 (1920x1080 及以上)
            if (maxPhysH >= 1080)
            {
                bool match1080 = (!ultrawide && maxPhysH == 1080);
                AddPreset(list, modes, maxHz, 1568, 1080, 1440, 1080, "1080P", I18n.T("4:3 高清", "4:3 FHD"), match1080);
                AddPreset(list, modes, maxHz, 1568, 1080, 1350, 1080, "1080P", I18n.T("5:4 更宽", "5:4 Wide"), match1080);
                AddPreset(list, modes, maxHz, 1568, 1080, 1568, 1080, "1080P", I18n.T("免二段", "1-Step"), match1080);
            }

            // 经典通用档（所有显示器通用）
            bool matchClassic = (!ultrawide && maxPhysH <= 1080);
            string classicTag = I18n.T("经典", "Classic");
            AddPreset(list, modes, maxHz, 1280, 882, 1280, 960, classicTag, I18n.T("4:3 经典", "4:3 Classic"), matchClassic);
            AddPreset(list, modes, maxHz, 1280, 882, 1280, 1024, classicTag, I18n.T("5:4 经典", "5:4 Classic"), false);
            AddPreset(list, modes, maxHz, 1280, 882, 1280, 882, classicTag, I18n.T("免二段", "1-Step"), false);

            return list;
        }

        private static void AddPreset(
            List<QuickPresetInfo> list,
            List<DisplayModeInfo> modes,
            int maxHz,
            int bw, int bh, int sw, int sh,
            string tier, string desc, bool matchesNativeTier)
        {
            var bm = FindModeInList(modes, bw, bh);
            var sm = FindModeInList(modes, sw, sh);
            bool avail = (bm != null && sm != null);
            int effHz = avail ? Math.Min(bm.RefreshRate, sm.RefreshRate) : 0;

            list.Add(new QuickPresetInfo
            {
                BridgeWidth = bw,
                BridgeHeight = bh,
                StretchWidth = sw,
                StretchHeight = sh,
                TierTag = tier,
                Description = desc,
                IsAvailable = avail,
                EffectiveHz = effHz,
                DisplayMaxHz = maxHz,
                MatchesNativeTier = matchesNativeTier
            });
        }

        /// <summary>
        /// 按本机实际显示器档位（带鱼屏 21:9/32:9 / 1080P / 2K / 2.5K / 4K）返回供安装器体检的核心拉伸分辨率列表。
        /// </summary>
        public static List<HealthCheckTarget> GetHealthCheckTargets(string deviceName = null)
        {
            var maxMode = GetMaxPhysicalMode(deviceName);
            int w = maxMode != null ? maxMode.Width : 1920;
            int h = maxMode != null ? maxMode.Height : 1080;
            bool ultrawide = IsUltrawide(w, h);
            var targets = new List<HealthCheckTarget>();

            if (ultrawide)
            {
                if (h == 1600)
                {
                    targets.Add(new HealthCheckTarget { Width = 2560, Height = 1600, RoleTag = "带鱼 16:10", IsBridge = true });
                    targets.Add(new HealthCheckTarget { Width = 2132, Height = 1600, RoleTag = "带鱼 4:3", IsBridge = false });
                }
                else if (h == 1440)
                {
                    targets.Add(new HealthCheckTarget { Width = 2560, Height = 1440, RoleTag = "带鱼 16:9", IsBridge = true });
                    targets.Add(new HealthCheckTarget { Width = 1920, Height = 1440, RoleTag = "带鱼 4:3", IsBridge = false });
                }
                else if (h == 1080)
                {
                    targets.Add(new HealthCheckTarget { Width = 1920, Height = 1080, RoleTag = "带鱼 16:9", IsBridge = true });
                    targets.Add(new HealthCheckTarget { Width = 1440, Height = 1080, RoleTag = "带鱼 4:3", IsBridge = false });
                }
            }

            if (h >= 2160)
            {
                targets.Add(new HealthCheckTarget { Width = 3136, Height = 2160, RoleTag = "4K 引导", IsBridge = true });
                targets.Add(new HealthCheckTarget { Width = 2880, Height = 2160, RoleTag = "4K 4:3 目标", IsBridge = false });
            }
            if (h == 1600 && !ultrawide)
            {
                targets.Add(new HealthCheckTarget { Width = 2324, Height = 1600, RoleTag = "2.5K 引导", IsBridge = true });
                targets.Add(new HealthCheckTarget { Width = 2132, Height = 1600, RoleTag = "2.5K 4:3 目标", IsBridge = false });
            }
            if (h >= 1440)
            {
                targets.Add(new HealthCheckTarget { Width = 2096, Height = 1440, RoleTag = "2K 引导", IsBridge = true });
                targets.Add(new HealthCheckTarget { Width = 1920, Height = 1440, RoleTag = "2K 4:3 目标", IsBridge = false });
            }
            if (h >= 1080)
            {
                targets.Add(new HealthCheckTarget { Width = 1568, Height = 1080, RoleTag = "1080P 引导", IsBridge = true });
                targets.Add(new HealthCheckTarget { Width = 1440, Height = 1080, RoleTag = "1080P 4:3 目标", IsBridge = false });
            }
            targets.Add(new HealthCheckTarget { Width = 1280, Height = 882, RoleTag = "经典引导", IsBridge = true });
            targets.Add(new HealthCheckTarget { Width = 1280, Height = 960, RoleTag = "经典 4:3 目标", IsBridge = false });
            return targets;
        }

        /// <summary>
        /// 单次遍历零分配查找最优 DEVMODE 并极速切换；遇到驱动忙时自动静默重试一次，并校验是否发生降刷。
        /// </summary>
        public static SwitchResult SwitchResolution(
            int width,
            int height,
            int preferredHz = 0,
            bool preferStretch = true,
            string deviceName = null)
        {
            deviceName = NormalizeDeviceName(deviceName);

            DEVMODE bestDm = new DEVMODE();
            bool hasBest = false;
            bool bestExactHz = false;
            int bestScore = int.MinValue;
            int displayMaxHz = 0;

            DEVMODE dm = new DEVMODE();
            dm.dmSize = DevModeSize;

            for (int i = 0; EnumDisplaySettingsEx(deviceName, i, ref dm, EDS_RAWMODE); i++)
            {
                if (dm.dmBitsPerPel < 32 && dm.dmBitsPerPel != 0) continue;
                if (dm.dmDisplayFrequency > displayMaxHz) displayMaxHz = dm.dmDisplayFrequency;
                if (dm.dmPelsWidth != width || dm.dmPelsHeight != height) continue;

                bool isExactHz = (preferredHz > 0 && dm.dmDisplayFrequency == preferredHz);
                int fixedScore;
                if (preferStretch)
                {
                    // 核显（Intel UHD/Iris/Arc 与 AMD 核显）及混合显卡必须优先选用 DMDFO_STRETCH (1)，防止默认居中/缩在角落！
                    fixedScore = (dm.dmDisplayFixedOutput == DMDFO_STRETCH) ? 3
                        : (dm.dmDisplayFixedOutput == DMDFO_DEFAULT ? 1 : 0);
                }
                else
                {
                    fixedScore = (dm.dmDisplayFixedOutput == DMDFO_DEFAULT) ? 3
                        : (dm.dmDisplayFixedOutput == DMDFO_STRETCH ? 1 : 0);
                }
                int score = dm.dmDisplayFrequency * 10 + fixedScore;

                if (!hasBest ||
                    (isExactHz && !bestExactHz) ||
                    (isExactHz == bestExactHz && score > bestScore))
                {
                    bestDm = dm;
                    hasBest = true;
                    bestExactHz = isExactHz;
                    bestScore = score;
                }
            }

            if (!hasBest)
            {
                string msg;
                if (SupportsNativeFill(width, height))
                {
                    var rec = RecommendBridgeForTarget(width, height, deviceName);
                    if (rec.ExistsInSystem && (rec.Width != width || rec.Height != height))
                    {
                        msg = string.Format(
                            I18n.T("未检测到 {0}×{1}，可在显卡添加或改选 {2} ({3}Hz)", "{0}×{1} not found; add in GPU driver or use {2} ({3}Hz)"),
                            width, height, rec.ResolutionKey, rec.RefreshRate);
                    }
                    else
                    {
                        msg = string.Format(
                            I18n.T("未检测到 {0}×{1}，请在显卡驱动自定义添加", "{0}×{1} not found; add as custom resolution in GPU driver"),
                            width, height);
                    }
                }
                else
                {
                    msg = string.Format(
                        I18n.T("未检测到 {0}×{1}，请在显卡驱动自定义添加", "{0}×{1} not found; add as custom resolution in GPU driver"),
                        width, height);
                }
                return new SwitchResult { Success = false, DisplayMaxHz = displayMaxHz, Message = msg };
            }

            var cur = GetCurrentMode(deviceName);
            bool fixedOutputNeedsStretch = preferStretch && cur != null && cur.FixedOutput == DMDFO_CENTER;
            if (cur != null &&
                !fixedOutputNeedsStretch &&
                cur.Width == bestDm.dmPelsWidth &&
                cur.Height == bestDm.dmPelsHeight &&
                cur.RefreshRate == bestDm.dmDisplayFrequency)
            {
                bool reduced = displayMaxHz > 0 && cur.RefreshRate < displayMaxHz;
                return new SwitchResult
                {
                    Success = true,
                    IsReducedRefresh = reduced,
                    DisplayMaxHz = displayMaxHz,
                    AppliedMode = cur,
                    Message = reduced
                        ? string.Format(I18n.T("{0}×{1} · {2}Hz (低于最高 {3}Hz)", "{0}×{1} · {2}Hz (below {3}Hz)"), cur.Width, cur.Height, cur.RefreshRate, displayMaxHz)
                        : string.Format("{0}×{1} · {2}Hz", cur.Width, cur.Height, cur.RefreshRate)
                };
            }

            bestDm.dmFields = DM_PELSWIDTH | DM_PELSHEIGHT | DM_DISPLAYFREQUENCY | DM_BITSPERPEL;
            if (bestDm.dmBitsPerPel == 0) bestDm.dmBitsPerPel = 32;
            // 对 Intel/AMD 核显与混合显卡，拉伸切换时主动携带 DMDFO_STRETCH 强制铺满屏幕（驱动不支持时 TryApplyDevMode 会自动剥离回退）
            if (preferStretch)
            {
                bestDm.dmFields |= DM_DISPLAYFIXEDOUTPUT;
                bestDm.dmDisplayFixedOutput = DMDFO_STRETCH;
            }
            else if (bestDm.dmDisplayFixedOutput != DMDFO_DEFAULT)
            {
                bestDm.dmFields |= DM_DISPLAYFIXEDOUTPUT;
                bestDm.dmDisplayFixedOutput = DMDFO_DEFAULT;
            }

            int code = TryApplyDevMode(deviceName, ref bestDm);
            if (code != DISP_CHANGE_SUCCESSFUL)
            {
                Thread.Sleep(120);
                code = TryApplyDevMode(deviceName, ref bestDm);
            }

            if (code == DISP_CHANGE_SUCCESSFUL)
            {
                var after = GetCurrentMode(deviceName) ?? new DisplayModeInfo
                {
                    Width = bestDm.dmPelsWidth,
                    Height = bestDm.dmPelsHeight,
                    RefreshRate = bestDm.dmDisplayFrequency,
                    FixedOutput = bestDm.dmDisplayFixedOutput
                };
                bool reduced = displayMaxHz > 0 && after.RefreshRate < displayMaxHz;
                return new SwitchResult
                {
                    Success = true,
                    IsReducedRefresh = reduced,
                    DisplayMaxHz = displayMaxHz,
                    AppliedMode = after,
                    Message = reduced
                        ? string.Format(I18n.T("已切至 {0}×{1} · {2}Hz (低于最高 {3}Hz)", "Switched to {0}×{1} · {2}Hz (below {3}Hz)"), after.Width, after.Height, after.RefreshRate, displayMaxHz)
                        : string.Format(I18n.T("已切至 {0}×{1} · {2}Hz", "Switched to {0}×{1} · {2}Hz"), after.Width, after.Height, after.RefreshRate)
                };
            }

            return new SwitchResult
            {
                Success = false,
                DisplayMaxHz = displayMaxHz,
                Message = string.Format(I18n.T("切换 {0}×{1} @{2}Hz 失败：{3} ({4})", "Failed to switch {0}×{1} @{2}Hz: {3} ({4})"),
                    bestDm.dmPelsWidth, bestDm.dmPelsHeight, bestDm.dmDisplayFrequency, FormatChangeError(code), code)
            };
        }

        private static int TryApplyDevMode(string deviceName, ref DEVMODE dm)
        {
            int code = ChangeDisplaySettingsEx(deviceName, ref dm, IntPtr.Zero, CDS_DYNAMIC, IntPtr.Zero);
            if (code != DISP_CHANGE_SUCCESSFUL && (dm.dmFields & DM_DISPLAYFIXEDOUTPUT) != 0)
            {
                dm.dmFields &= ~DM_DISPLAYFIXEDOUTPUT;
                code = ChangeDisplaySettingsEx(deviceName, ref dm, IntPtr.Zero, CDS_DYNAMIC, IntPtr.Zero);
            }
            return code;
        }

        private static string FormatChangeError(int code)
        {
            switch (code)
            {
                case DISP_CHANGE_RESTART: return I18n.T("需要重启生效", "Restart required");
                case DISP_CHANGE_FAILED: return I18n.T("显卡驱动拒绝", "Driver rejected");
                case DISP_CHANGE_BADMODE: return I18n.T("不支持此模式", "Unsupported mode");
                case DISP_CHANGE_NOTUPDATED: return I18n.T("无法更新设置", "Update failed");
                case DISP_CHANGE_BADFLAGS: return I18n.T("无效标志", "Bad flags");
                case DISP_CHANGE_BADPARAM: return I18n.T("无效参数", "Bad parameter");
                default: return I18n.T("未知错误", "Unknown error");
            }
        }
    }
}
