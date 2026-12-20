using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace ValoStretchHelper
{
    public enum VibranceBackend
    {
        None,
        Nvidia,
        Amd
    }

    public class VibranceCapability
    {
        public bool Supported { get; set; }
        public VibranceBackend Backend { get; set; }
        public int CurrentPercent { get; set; }
        public int DefaultPercent { get; set; }
        public string VendorLabel { get; set; }
    }

    /// <summary>
    /// 零常驻、延迟按需加载的显卡官方硬件色彩（数字振动 / 饱和度）控制模块：
    /// - N 卡走 nvapi64.dll / nvapi.dll 的 DVC 官方接口（0~100，默认 50）。
    /// - A 卡走 atiadlxx.dll / atiadlxy.dll 的 ADL 色彩饱和度官方接口（0~200，默认 100，统一折算为 50~100%）。
    /// - 未启用功能时彻底不加载任何显卡 DLL，零内存占用、零后台线程、零渲染延迟、不碰游戏进程。
    /// </summary>
    public static class VibranceManager
    {
        private const uint NVAPI_ID_INITIALIZE = 0x0150E828;
        private const uint NVAPI_ID_ENUM_DISPLAY_HANDLE = 0x9ABDD40D;
        private const uint NVAPI_ID_GET_DISPLAY_NAME = 0x22A78B05;
        private const uint NVAPI_ID_GET_DVC_INFO_EX = 0x0E45002D;
        private const uint NVAPI_ID_SET_DVC_LEVEL_EX = 0x4A82C2B1;

        private const int ADL_OK = 0;
        private const int ADL_DISPLAY_COLOR_SATURATION = 1 << 3;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibrary(string lpFileName);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern IntPtr GetProcAddress(IntPtr hModule, string procName);

        // ==================== NVIDIA NVAPI 委托与结构 ====================

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate IntPtr NvQueryInterfaceDelegate(uint id);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int NvInitializeDelegate();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int NvEnumDisplayHandleDelegate(int thisEnum, out IntPtr pNvDispHandle);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int NvGetDisplayNameDelegate(IntPtr hNvDisp, [Out, MarshalAs(UnmanagedType.LPStr)] StringBuilder szDisplayName);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int NvGetDvcInfoExDelegate(IntPtr hNvDisplay, uint outputId, ref NV_DISPLAY_DVC_INFO_EX pDVCInfo);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int NvSetDvcLevelExDelegate(IntPtr hNvDisplay, uint outputId, ref NV_DISPLAY_DVC_INFO_EX pDVCInfo);

        [StructLayout(LayoutKind.Sequential)]
        private struct NV_DISPLAY_DVC_INFO_EX
        {
            public uint version;
            public int currentLevel;
            public int minLevel;
            public int maxLevel;
            public int defaultLevel;
        }

        // ==================== AMD ADL 委托与结构 ====================

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate IntPtr AdlMainMallocCallback(int size);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int AdlMainControlCreateDelegate(AdlMainMallocCallback callback, int enumConnectedAdapters);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int AdlMainControlDestroyDelegate();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int AdlAdapterNumberOfAdaptersGetDelegate(ref int numAdapters);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int AdlAdapterInfoGetDelegate(IntPtr info, int inputSize);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int AdlDisplayColorGetDelegate(int adapterIndex, int displayIndex, int colorType,
            out int current, out int defVal, out int minVal, out int maxVal, out int step);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int AdlDisplayColorSetDelegate(int adapterIndex, int displayIndex, int colorType, int value);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
        private struct ADLAdapterInfo
        {
            public int Size;
            public int AdapterIndex;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string UDID;
            public int BusNumber;
            public int DeviceNumber;
            public int FunctionNumber;
            public int VendorID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string AdapterName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string DisplayName;
            public int Present;
            public int Exist;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string DriverPath;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string DriverPathExt;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string PNPString;
            public int OSDisplayIndex;
        }

        // ==================== 懒加载缓存状态（支持 A+N / I+N 混合双显卡逐屏路由） ====================

        private static bool _probed;
        private static bool _nvReady;
        private static bool _adlReady;

        private static NvEnumDisplayHandleDelegate _nvEnumDisp;
        private static NvGetDisplayNameDelegate _nvGetDispName;
        private static NvGetDvcInfoExDelegate _nvGetDvcEx;
        private static NvSetDvcLevelExDelegate _nvSetDvcEx;

        private static readonly AdlMainMallocCallback _adlMalloc = size => Marshal.AllocCoTaskMem(size);
        private static AdlMainControlCreateDelegate _adlCreate;
        private static AdlAdapterNumberOfAdaptersGetDelegate _adlNumAdapters;
        private static AdlAdapterInfoGetDelegate _adlAdapterInfoGet;
        private static AdlDisplayColorGetDelegate _adlColorGet;
        private static AdlDisplayColorSetDelegate _adlColorSet;

        private static void EnsureBackendInitialized()
        {
            if (_probed) return;
            _probed = true;
            // 混合显卡（例如 AMD 核显输出内屏 + NVIDIA 独显直连外接屏）下同时懒探测两套官方驱动，按实际屏幕归属动态路由！
            _nvReady = TryInitNvidia();
            _adlReady = TryInitAmd();
        }

        private static bool TryInitNvidia()
        {
            try
            {
                string dll = IntPtr.Size == 8 ? "nvapi64.dll" : "nvapi.dll";
                IntPtr lib = LoadLibrary(dll);
                if (lib == IntPtr.Zero) return false;

                IntPtr qiPtr = GetProcAddress(lib, "nvapi_QueryInterface");
                if (qiPtr == IntPtr.Zero) return false;

                var qi = (NvQueryInterfaceDelegate)Marshal.GetDelegateForFunctionPointer(qiPtr, typeof(NvQueryInterfaceDelegate));
                IntPtr pInit = qi(NVAPI_ID_INITIALIZE);
                IntPtr pEnum = qi(NVAPI_ID_ENUM_DISPLAY_HANDLE);
                IntPtr pName = qi(NVAPI_ID_GET_DISPLAY_NAME);
                IntPtr pGet = qi(NVAPI_ID_GET_DVC_INFO_EX);
                IntPtr pSet = qi(NVAPI_ID_SET_DVC_LEVEL_EX);
                if (pInit == IntPtr.Zero || pEnum == IntPtr.Zero || pName == IntPtr.Zero || pGet == IntPtr.Zero || pSet == IntPtr.Zero)
                    return false;

                var init = (NvInitializeDelegate)Marshal.GetDelegateForFunctionPointer(pInit, typeof(NvInitializeDelegate));
                if (init() != 0) return false;

                _nvEnumDisp = (NvEnumDisplayHandleDelegate)Marshal.GetDelegateForFunctionPointer(pEnum, typeof(NvEnumDisplayHandleDelegate));
                _nvGetDispName = (NvGetDisplayNameDelegate)Marshal.GetDelegateForFunctionPointer(pName, typeof(NvGetDisplayNameDelegate));
                _nvGetDvcEx = (NvGetDvcInfoExDelegate)Marshal.GetDelegateForFunctionPointer(pGet, typeof(NvGetDvcInfoExDelegate));
                _nvSetDvcEx = (NvSetDvcLevelExDelegate)Marshal.GetDelegateForFunctionPointer(pSet, typeof(NvSetDvcLevelExDelegate));

                IntPtr hTest;
                return _nvEnumDisp(0, out hTest) == 0;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryInitAmd()
        {
            try
            {
                string dll = IntPtr.Size == 8 ? "atiadlxx.dll" : "atiadlxy.dll";
                IntPtr lib = LoadLibrary(dll);
                if (lib == IntPtr.Zero && IntPtr.Size == 8) lib = LoadLibrary("atiadlxy.dll");
                if (lib == IntPtr.Zero) return false;

                IntPtr pCreate = GetProcAddress(lib, "ADL_Main_Control_Create");
                IntPtr pNum = GetProcAddress(lib, "ADL_Adapter_NumberOfAdapters_Get");
                IntPtr pInfo = GetProcAddress(lib, "ADL_Adapter_AdapterInfo_Get");
                IntPtr pGet = GetProcAddress(lib, "ADL_Display_Color_Get");
                IntPtr pSet = GetProcAddress(lib, "ADL_Display_Color_Set");
                if (pCreate == IntPtr.Zero || pNum == IntPtr.Zero || pInfo == IntPtr.Zero || pGet == IntPtr.Zero || pSet == IntPtr.Zero)
                    return false;

                _adlCreate = (AdlMainControlCreateDelegate)Marshal.GetDelegateForFunctionPointer(pCreate, typeof(AdlMainControlCreateDelegate));
                _adlNumAdapters = (AdlAdapterNumberOfAdaptersGetDelegate)Marshal.GetDelegateForFunctionPointer(pNum, typeof(AdlAdapterNumberOfAdaptersGetDelegate));
                _adlAdapterInfoGet = (AdlAdapterInfoGetDelegate)Marshal.GetDelegateForFunctionPointer(pInfo, typeof(AdlAdapterInfoGetDelegate));
                _adlColorGet = (AdlDisplayColorGetDelegate)Marshal.GetDelegateForFunctionPointer(pGet, typeof(AdlDisplayColorGetDelegate));
                _adlColorSet = (AdlDisplayColorSetDelegate)Marshal.GetDelegateForFunctionPointer(pSet, typeof(AdlDisplayColorSetDelegate));

                if (_adlCreate(_adlMalloc, 1) != ADL_OK) return false;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string ResolveTargetDeviceName(string deviceName)
        {
            if (!string.IsNullOrWhiteSpace(deviceName)) return deviceName.Trim();
            try
            {
                var primary = Screen.PrimaryScreen;
                if (primary != null && !string.IsNullOrWhiteSpace(primary.DeviceName))
                    return primary.DeviceName;
            }
            catch { }
            return @"\\.\DISPLAY1";
        }

        /// <summary>
        /// 按目标显示器实际归属显卡（兼容 AMD 核显输出 + NVIDIA 独显渲染的混合本）探测数字振动 / 饱和度能力。
        /// </summary>
        public static VibranceCapability Probe(string deviceName = null)
        {
            EnsureBackendInitialized();
            string target = ResolveTargetDeviceName(deviceName);
            var gpuInfo = DisplayManager.GetDisplayGpuInfo(target);
            string activeVendor = gpuInfo != null ? gpuInfo.ActiveVendor : "";

            var cap = new VibranceCapability
            {
                Supported = false,
                Backend = VibranceBackend.None,
                CurrentPercent = 50,
                DefaultPercent = 50,
                VendorLabel = string.IsNullOrEmpty(activeVendor) ? I18n.T("未支持", "N/A") : activeVendor
            };

            // 若当前屏幕由 AMD 核显/独显输出，优先精确走 AMD ADL（避免混合显卡下被未接屏的 NVIDIA 驱动抢占！）
            bool preferAmd = string.Equals(activeVendor, "AMD", StringComparison.OrdinalIgnoreCase);
            bool isIntel = string.Equals(activeVendor, "Intel", StringComparison.OrdinalIgnoreCase);

            if (isIntel)
            {
                cap.VendorLabel = "Intel";
                return cap;
            }

            if (preferAmd)
            {
                if (TryProbeAmd(target, true, cap)) return cap;
                if (TryProbeNvidia(target, true, cap)) return cap;
                if (TryProbeAmd(target, false, cap)) return cap;
                return cap;
            }

            if (TryProbeNvidia(target, true, cap)) return cap;
            if (TryProbeAmd(target, true, cap)) return cap;
            if (TryProbeNvidia(target, false, cap)) return cap;
            if (TryProbeAmd(target, false, cap)) return cap;
            return cap;
        }

        private static bool TryProbeNvidia(string target, bool exactOnly, VibranceCapability cap)
        {
            if (!_nvReady) return false;
            IntPtr hDisp;
            NV_DISPLAY_DVC_INFO_EX info;
            if (!TryGetNvidiaDisplayDvc(target, exactOnly, out hDisp, out info)) return false;
            cap.Supported = true;
            cap.Backend = VibranceBackend.Nvidia;
            cap.VendorLabel = "NVIDIA";
            cap.CurrentPercent = ClampPercent(info.currentLevel);
            cap.DefaultPercent = ClampPercent(info.defaultLevel);
            return true;
        }

        private static bool TryProbeAmd(string target, bool exactOnly, VibranceCapability cap)
        {
            if (!_adlReady) return false;
            int adapterIdx;
            if (!TryFindAmdAdapterIndex(target, exactOnly, out adapterIdx)) return false;
            int cur, defVal, minVal, maxVal, step;
            if (_adlColorGet(adapterIdx, 0, ADL_DISPLAY_COLOR_SATURATION, out cur, out defVal, out minVal, out maxVal, out step) != ADL_OK)
                return false;
            cap.Supported = true;
            cap.Backend = VibranceBackend.Amd;
            cap.VendorLabel = "AMD";
            cap.CurrentPercent = AmdRawToPercent(cur, defVal, maxVal);
            cap.DefaultPercent = 50;
            return true;
        }

        /// <summary>
        /// 设置指定显示器的数字振动/饱和度百分比（统一范围 50%~100%，按实际输出显卡逐屏路由）。
        /// </summary>
        public static bool SetVibrancePercent(int percent, string deviceName = null)
        {
            EnsureBackendInitialized();
            percent = ClampPercent(percent);
            string target = ResolveTargetDeviceName(deviceName);
            var gpuInfo = DisplayManager.GetDisplayGpuInfo(target);
            string activeVendor = gpuInfo != null ? gpuInfo.ActiveVendor : "";

            if (string.Equals(activeVendor, "Intel", StringComparison.OrdinalIgnoreCase))
                return false;

            bool preferAmd = string.Equals(activeVendor, "AMD", StringComparison.OrdinalIgnoreCase);
            if (preferAmd)
            {
                if (TrySetAmdVibrance(percent, target, true)) return true;
                if (TrySetNvidiaVibrance(percent, target, true)) return true;
                return TrySetAmdVibrance(percent, target, false);
            }

            if (TrySetNvidiaVibrance(percent, target, true)) return true;
            if (TrySetAmdVibrance(percent, target, true)) return true;
            if (TrySetNvidiaVibrance(percent, target, false)) return true;
            return TrySetAmdVibrance(percent, target, false);
        }

        private static bool TrySetNvidiaVibrance(int percent, string target, bool exactOnly)
        {
            if (!_nvReady) return false;
            IntPtr hDisp;
            NV_DISPLAY_DVC_INFO_EX info;
            if (!TryGetNvidiaDisplayDvc(target, exactOnly, out hDisp, out info)) return false;

            int mapped = percent;
            if (info.maxLevel != 100 || info.minLevel != 0)
            {
                double ratio = (percent - 50) / 50.0;
                mapped = info.defaultLevel + (int)Math.Round(ratio * (info.maxLevel - info.defaultLevel));
            }
            if (mapped < info.minLevel) mapped = info.minLevel;
            if (mapped > info.maxLevel) mapped = info.maxLevel;
            if (info.currentLevel == mapped) return true;

            info.currentLevel = mapped;
            return _nvSetDvcEx(hDisp, 0, ref info) == 0;
        }

        private static bool TrySetAmdVibrance(int percent, string target, bool exactOnly)
        {
            if (!_adlReady) return false;
            int adapterIdx;
            if (!TryFindAmdAdapterIndex(target, exactOnly, out adapterIdx)) return false;

            int cur, defVal, minVal, maxVal, step;
            if (_adlColorGet(adapterIdx, 0, ADL_DISPLAY_COLOR_SATURATION, out cur, out defVal, out minVal, out maxVal, out step) != ADL_OK)
                return false;

            double ratio = (percent - 50) / 50.0;
            int mapped = defVal + (int)Math.Round(ratio * (maxVal - defVal));
            if (mapped < minVal) mapped = minVal;
            if (mapped > maxVal) mapped = maxVal;
            if (cur == mapped) return true;

            return _adlColorSet(adapterIdx, 0, ADL_DISPLAY_COLOR_SATURATION, mapped) == ADL_OK;
        }

        private static bool TryGetNvidiaDisplayDvc(string targetDeviceName, bool exactOnly, out IntPtr matchedHandle, out NV_DISPLAY_DVC_INFO_EX info)
        {
            matchedHandle = IntPtr.Zero;
            info = new NV_DISPLAY_DVC_INFO_EX();
            IntPtr firstHandle = IntPtr.Zero;

            try
            {
                var nameBuf = new StringBuilder(64);
                for (int i = 0; i < 16; i++)
                {
                    IntPtr hDisp;
                    if (_nvEnumDisp(i, out hDisp) != 0) break;
                    if (firstHandle == IntPtr.Zero) firstHandle = hDisp;

                    nameBuf.Length = 0;
                    if (_nvGetDispName(hDisp, nameBuf) == 0)
                    {
                        string dispName = nameBuf.ToString().Trim();
                        if (string.Equals(dispName, targetDeviceName, StringComparison.OrdinalIgnoreCase))
                        {
                            matchedHandle = hDisp;
                            break;
                        }
                    }
                }

                if (matchedHandle == IntPtr.Zero && !exactOnly) matchedHandle = firstHandle;
                if (matchedHandle == IntPtr.Zero) return false;

                info.version = (uint)(Marshal.SizeOf(typeof(NV_DISPLAY_DVC_INFO_EX)) | (1 << 16));
                return _nvGetDvcEx(matchedHandle, 0, ref info) == 0;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryFindAmdAdapterIndex(string targetDeviceName, bool exactOnly, out int adapterIndex)
        {
            adapterIndex = -1;
            int num = 0;
            if (_adlNumAdapters(ref num) != ADL_OK || num <= 0) return false;

            int structSize = Marshal.SizeOf(typeof(ADLAdapterInfo));
            int totalBytes = structSize * num;
            IntPtr buffer = Marshal.AllocHGlobal(totalBytes);
            try
            {
                if (_adlAdapterInfoGet(buffer, totalBytes) != ADL_OK) return false;
                int fallbackIdx = -1;
                for (int i = 0; i < num; i++)
                {
                    IntPtr ptr = new IntPtr(buffer.ToInt64() + (long)i * structSize);
                    var item = (ADLAdapterInfo)Marshal.PtrToStructure(ptr, typeof(ADLAdapterInfo));
                    if (item.Present == 0) continue;
                    if (fallbackIdx < 0) fallbackIdx = item.AdapterIndex;
                    if (string.Equals(item.DisplayName, targetDeviceName, StringComparison.OrdinalIgnoreCase))
                    {
                        adapterIndex = item.AdapterIndex;
                        return true;
                    }
                }
                if (!exactOnly && fallbackIdx >= 0)
                {
                    adapterIndex = fallbackIdx;
                    return true;
                }
                return false;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        private static int AmdRawToPercent(int raw, int defVal, int maxVal)
        {
            if (maxVal <= defVal) return 50;
            if (raw <= defVal) return 50;
            double ratio = (double)(raw - defVal) / (maxVal - defVal);
            return ClampPercent(50 + (int)Math.Round(ratio * 50.0));
        }

        public static int ClampPercent(int val)
        {
            if (val < 50) return 50;
            if (val > 100) return 100;
            return val;
        }
    }
}
