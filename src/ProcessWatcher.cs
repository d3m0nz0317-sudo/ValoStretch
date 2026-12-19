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
    /// 2. 游戏运行期间缓存游戏可见主窗口 HWND，走 O(1) 的 IsWindow(hwnd) 判断（<0.001ms，零快照、零 GC）。
    /// 3. 同时向多屏自动跟随逻辑暴露只读游戏窗口 HWND（用于 MonitorFromWindow 判断游戏在笔记本内屏还是外接屏）。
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
        private static uint _cachedGamePid;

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

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        public static bool IsValorantRunning()
        {
            return QuerySuiteState().GameRunning;
        }

        /// <summary>
        /// 获取当前缓存的无畏契约可见主窗口 HWND（只读，绝不打开游戏进程），
        /// 用于多屏/笔记本外接显示器场景下识别游戏当前正显示在哪一块屏幕上。
        /// </summary>
        public static IntPtr GetValorantWindowHandle()
        {
            if (_cachedGameHwnd != IntPtr.Zero && IsWindow(_cachedGameHwnd))
            {
                RECT r;
                if (IsWindowVisible(_cachedGameHwnd) &&
                    GetWindowRect(_cachedGameHwnd, out r) &&
                    (r.Right - r.Left) >= 320 && (r.Bottom - r.Top) >= 200)
                {
                    return _cachedGameHwnd;
                }
                // 若早期缓存的是启动时的隐藏或极小辅助窗口，升级为面积最大的可见游戏主渲染窗口
                if (_cachedGamePid != 0)
                {
                    IntPtr vis = FindTopWindowByPid(_cachedGamePid);
                    if (vis != IntPtr.Zero) _cachedGameHwnd = vis;
                }
                return _cachedGameHwnd;
            }
            return IntPtr.Zero;
        }

        public static SuiteRunningState QuerySuiteState()
        {
            if (_cachedGameHwnd != IntPtr.Zero)
            {
                if (IsWindow(_cachedGameHwnd))
                {
                    return new SuiteRunningState { GameRunning = true, LauncherRunning = true };
                }
                _cachedGameHwnd = IntPtr.Zero;
                _cachedGamePid = 0;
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
                _cachedGamePid = gamePid;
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
            IntPtr bestVisible = IntPtr.Zero;
            long bestArea = -1;
            IntPtr fallbackResult = IntPtr.Zero;
            EnumWindows((hWnd, lParam) =>
            {
                uint pid;
                GetWindowThreadProcessId(hWnd, out pid);
                if (pid == targetPid)
                {
                    if (IsWindowVisible(hWnd))
                    {
                        RECT r;
                        long area = 0;
                        if (GetWindowRect(hWnd, out r))
                        {
                            long w = r.Right - r.Left;
                            long h = r.Bottom - r.Top;
                            if (w > 0 && h > 0) area = w * h;
                        }
                        if (area > bestArea)
                        {
                            bestArea = area;
                            bestVisible = hWnd;
                        }
                    }
                    else if (fallbackResult == IntPtr.Zero)
                    {
                        fallbackResult = hWnd;
                    }
                }
                return true;
            }, IntPtr.Zero);
            return bestVisible != IntPtr.Zero ? bestVisible : fallbackResult;
        }
    }
}
