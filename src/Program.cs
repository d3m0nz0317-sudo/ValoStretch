using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace ValoStretchHelper
{
    internal static class Program
    {
        public static readonly int WM_SHOW_EXISTING_INSTANCE =
            RegisterWindowMessage("ValoStretchHelper_ShowExistingInstance_Msg");

        private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegisterWindowMessage(string message);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr wparam, IntPtr lparam);

        [STAThread]
        private static void Main(string[] args)
        {
            string launchTarget = ParseLaunchTarget(args);
            bool startMinimized = HasArg(args, "--minimized");

            // 通过绑定快捷方式启动时，优先原样拉起游戏启动器（支持 .exe 与备份的 .lnk）
            if (!string.IsNullOrWhiteSpace(launchTarget))
            {
                TryLaunchExternal(launchTarget);
            }

            bool createdNew;
            using (var mutex = new Mutex(true, "Local\\ValoStretchHelper_SingleInstance_Mutex", out createdNew))
            {
                if (!createdNew)
                {
                    if (string.IsNullOrWhiteSpace(launchTarget))
                    {
                        PostMessage(HWND_BROADCAST, WM_SHOW_EXISTING_INSTANCE, IntPtr.Zero, IntPtr.Zero);
                    }
                    return;
                }

                // 主动设为低调度优先级，确保绝不与游戏抢占哪怕 0.01% 的 CPU 时间片
                try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                try { SetProcessDPIAware(); } catch { }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm(startMinimized, launchTarget));
            }
        }

        private static bool HasArg(string[] args, string flag)
        {
            if (args == null) return false;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static string ParseLaunchTarget(string[] args)
        {
            if (args == null) return null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "--launch", StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }
            return null;
        }

        private static void TryLaunchExternal(string targetPath)
        {
            try
            {
                if (!File.Exists(targetPath)) return;
                var psi = new ProcessStartInfo
                {
                    FileName = targetPath,
                    WorkingDirectory = Path.GetDirectoryName(targetPath) ?? "",
                    UseShellExecute = true
                };
                Process.Start(psi);
            }
            catch { }
        }
    }
}
