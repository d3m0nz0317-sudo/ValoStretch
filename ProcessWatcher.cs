using System;
using System.Runtime.InteropServices;

namespace ValoStretchHelper
{
    public struct SuiteRunningState
    {
        public bool GameRunning;
        public bool LauncherRunning;
    }

    /// <summary>
    /// 极致低占用 + 零侵入进程检测模块：
    /// 1. 绝不调用 OpenProcess，绝不读写内存。
    /// 2. 游戏运行期间缓存游戏主窗口 HWND，走 O(1) 的 IsWindow(hwnd) 判断（<0.001ms，零快照、零 GC）。
    /// 3. 游戏未运行时单次快照同时检测游戏本体与国服/国际服启动器，支持“关掉启动器自动退出”。
    /// </summary>
    public static class ProcessWatcher
    {
        private const string ValorantExe = "VALORANT-Win64-Shipping.exe";
        private static readonly string[] LauncherExes = new[]
        {
            "aclos-launcher.exe",
            "无畏契约登录器.exe",
            "RiotClientUx.exe",
            "RiotClientServices.exe"
        };

        private const uint TH32CS_SNAPPROCESS = 0x00000002;
        private static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);
        private static readonly uint ProcessEntrySize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32W));

        private static IntPtr _cachedGameHwnd = IntPtr.Zero;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct PROCESSENTRY32W
        {
            public uint dwSize;
            public uint cntUsage;
            public uint th32ProcessID;
            public IntPtr th32DefaultHeapID;
            public uint th32ModuleID;
            public uint cntThreads;
            public uint th32ParentProcessID;
            public int pcPriClassBase;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szExeFile;
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool Process32FirstW(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool Process32NextW(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        public static bool IsValorantRunning()
        {
            return QuerySuiteState().GameRunning;
        }

        /// <summary>
        /// 单次极速查询游戏与启动器运行状态：
        /// 游戏运行中直接走 O(1) IsWindow 快速路径（0 进程快照），彻底不影响游戏帧率。
        /// </summary>
        public static SuiteRunningState QuerySuiteState()
        {
            if (_cachedGameHwnd != IntPtr.Zero)
            {
                if (IsWindow(_cachedGameHwnd))
                {
                    return new SuiteRunningState { GameRunning = true, LauncherRunning = true };
                }
                _cachedGameHwnd = IntPtr.Zero;
            }

            uint gamePid = 0;
            bool launcherAlive = false;

            IntPtr snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
            if (snap != INVALID_HANDLE_VALUE && snap != IntPtr.Zero)
            {
                try
                {
                    PROCESSENTRY32W entry = new PROCESSENTRY32W();
                    entry.dwSize = ProcessEntrySize;

                    if (Process32FirstW(snap, ref entry))
                    {
                        do
                        {
                            string name = entry.szExeFile;
                            if (gamePid == 0 && string.Equals(name, ValorantExe, StringComparison.OrdinalIgnoreCase))
                            {
                                gamePid = entry.th32ProcessID;
                            }
                            else if (!launcherAlive && IsLauncherExe(name))
                            {
                                launcherAlive = true;
                            }

                            if (gamePid != 0 && launcherAlive) break;
                        }
                        while (Process32NextW(snap, ref entry));
                    }
                }
                finally
                {
                    CloseHandle(snap);
                }
            }

            if (gamePid != 0)
            {
                _cachedGameHwnd = FindTopWindowByPid(gamePid);
                return new SuiteRunningState { GameRunning = true, LauncherRunning = true };
            }

            return new SuiteRunningState { GameRunning = false, LauncherRunning = launcherAlive };
        }

        private static bool IsLauncherExe(string name)
        {
            for (int i = 0; i < LauncherExes.Length; i++)
            {
                if (string.Equals(name, LauncherExes[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static IntPtr FindTopWindowByPid(uint targetPid)
        {
            IntPtr visibleResult = IntPtr.Zero;
            IntPtr fallbackResult = IntPtr.Zero;
            EnumWindows((hWnd, lParam) =>
            {
                uint pid;
                GetWindowThreadProcessId(hWnd, out pid);
                if (pid == targetPid)
                {
                    if (IsWindowVisible(hWnd))
                    {
                        visibleResult = hWnd;
                        return false;
                    }
                    if (fallbackResult == IntPtr.Zero) fallbackResult = hWnd;
                }
                return true;
            }, IntPtr.Zero);
            return visibleResult != IntPtr.Zero ? visibleResult : fallbackResult;
        }
    }
}
