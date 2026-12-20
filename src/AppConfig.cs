using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Text;
using Microsoft.Win32;

namespace ValoStretchHelper
{
    /// <summary>
    /// 轻量级 INI 配置持久化（保存在程序同目录 settings.ini）及兼容管理员权限的开机自启管理。
    /// </summary>
    public class AppConfig
    {
        private const string RunRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunAppName = "ValoStretchHelper";
        private const string AutoStartTaskName = "ValoStretchHelper";

        public string Language { get; set; }
        public string TargetDisplayDevice { get; set; }
        public string SavedDirHint { get; set; }
        public string GuideHtmlPath { get; set; }
        public int BridgeWidth { get; set; }
        public int BridgeHeight { get; set; }
        public int StretchWidth { get; set; }
        public int StretchHeight { get; set; }
        public int NativeWidth { get; set; }
        public int NativeHeight { get; set; }
        public int NativeHz { get; set; }

        public int GameLaunchDelayMs { get; set; }

        public bool AutoOnGameStart { get; set; }
        public bool AutoRestoreOnGameExit { get; set; }
        public bool AutoExitWithLauncher { get; set; }
        public bool AutoInGameSwitch { get; set; }
        public bool AutoVibrance { get; set; }
        public int VibranceInGame { get; set; }
        public int VibranceDesktop { get; set; }
        public bool PlaySoundFeedback { get; set; }
        public bool MinimizeToTrayOnClose { get; set; }

        public string HotkeyOneClick { get; set; }
        public string HotkeyRestore { get; set; }

        public AppConfig()
        {
            Language = "auto";
            TargetDisplayDevice = "";
            SavedDirHint = "";
            GuideHtmlPath = "";
            BridgeWidth = 1280;
            BridgeHeight = 882;
            StretchWidth = 1280;
            StretchHeight = 960;
            NativeWidth = 1920;
            NativeHeight = 1080;
            NativeHz = 0;

            GameLaunchDelayMs = 2000;

            AutoOnGameStart = true;
            AutoRestoreOnGameExit = true;
            AutoExitWithLauncher = true;
            AutoInGameSwitch = true;
            AutoVibrance = false;
            VibranceInGame = 80;
            VibranceDesktop = 50;
            PlaySoundFeedback = true;
            MinimizeToTrayOnClose = true;

            HotkeyOneClick = "F9";
            HotkeyRestore = "F10";
        }

        public static string GetConfigPath()
        {
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini");
        }

        public static AppConfig LoadOrCreateDefault(DisplayModeInfo currentDisplay)
        {
            var cfg = new AppConfig();
            string path = GetConfigPath();

            // 已有 settings.ini 时直接加载，彻底跳过冷启动多余的全分辨率枚举
            if (File.Exists(path))
            {
                if (currentDisplay != null)
                {
                    cfg.NativeWidth = currentDisplay.Width;
                    cfg.NativeHeight = currentDisplay.Height;
                    cfg.NativeHz = currentDisplay.RefreshRate;
                }

                try
                {
                    var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (string rawLine in File.ReadAllLines(path, Encoding.UTF8))
                    {
                        string line = rawLine.Trim();
                        if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        map[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                    }

                    cfg.Language = ReadString(map, "Language", cfg.Language);
                    cfg.TargetDisplayDevice = ReadString(map, "TargetDisplayDevice", cfg.TargetDisplayDevice);
                    cfg.SavedDirHint = ReadString(map, "SavedDirHint", cfg.SavedDirHint);
                    cfg.GuideHtmlPath = ReadString(map, "GuideHtmlPath", cfg.GuideHtmlPath);
                    cfg.BridgeWidth = ReadInt(map, "BridgeWidth", cfg.BridgeWidth);
                    cfg.BridgeHeight = ReadInt(map, "BridgeHeight", cfg.BridgeHeight);
                    cfg.StretchWidth = ReadInt(map, "StretchWidth", cfg.StretchWidth);
                    cfg.StretchHeight = ReadInt(map, "StretchHeight", cfg.StretchHeight);
                    cfg.NativeWidth = ReadInt(map, "NativeWidth", cfg.NativeWidth);
                    cfg.NativeHeight = ReadInt(map, "NativeHeight", cfg.NativeHeight);
                    cfg.NativeHz = ReadInt(map, "NativeHz", cfg.NativeHz);

                    cfg.GameLaunchDelayMs = Clamp(ReadInt(map, "GameLaunchDelayMs", cfg.GameLaunchDelayMs), 500, 30000);

                    cfg.AutoOnGameStart = ReadBool(map, "AutoOnGameStart", cfg.AutoOnGameStart);
                    cfg.AutoRestoreOnGameExit = ReadBool(map, "AutoRestoreOnGameExit", cfg.AutoRestoreOnGameExit);
                    cfg.AutoExitWithLauncher = ReadBool(map, "AutoExitWithLauncher", cfg.AutoExitWithLauncher);
                    cfg.AutoInGameSwitch = ReadBool(map, "AutoInGameSwitch", cfg.AutoInGameSwitch);
                    cfg.AutoVibrance = ReadBool(map, "AutoVibrance", cfg.AutoVibrance);
                    cfg.VibranceInGame = Clamp(ReadInt(map, "VibranceInGame", cfg.VibranceInGame), 50, 100);
                    cfg.VibranceDesktop = Clamp(ReadInt(map, "VibranceDesktop", cfg.VibranceDesktop), 50, 100);
                    cfg.PlaySoundFeedback = ReadBool(map, "PlaySoundFeedback", cfg.PlaySoundFeedback);
                    cfg.MinimizeToTrayOnClose = ReadBool(map, "MinimizeToTrayOnClose", cfg.MinimizeToTrayOnClose);

                    cfg.HotkeyOneClick = ReadString(map, "HotkeyOneClick", cfg.HotkeyOneClick);
                    cfg.HotkeyRestore = ReadString(map, "HotkeyRestore", cfg.HotkeyRestore);
                }
                catch { }

                return cfg;
            }

            // 仅首次运行（无配置文件）时探测显示器最高物理分辨率作为默认原生桌面，
            // 防止用户已在拉伸分辨率下首次打开软件时误把拉伸分辨率记为原生桌面
            var bestNative = currentDisplay;
            try
            {
                var all = DisplayManager.GetDistinctResolutions(null);
                if (all != null && all.Count > 0)
                {
                    DisplayModeInfo maxMode = all[0];
                    long maxArea = (long)maxMode.Width * maxMode.Height;
                    for (int i = 1; i < all.Count; i++)
                    {
                        long area = (long)all[i].Width * all[i].Height;
                        if (area > maxArea || (area == maxArea && all[i].RefreshRate > maxMode.RefreshRate))
                        {
                            maxMode = all[i];
                            maxArea = area;
                        }
                    }
                    if (bestNative == null || ((long)bestNative.Width * bestNative.Height) < maxArea)
                    {
                        bestNative = maxMode;
                    }
                }
            }
            catch { }

            if (bestNative != null)
            {
                cfg.NativeWidth = bestNative.Width;
                cfg.NativeHeight = bestNative.Height;
                cfg.NativeHz = bestNative.RefreshRate;
            }

            return cfg;
        }

        public void Save()
        {
            var sb = new StringBuilder();
            sb.AppendLine("# ValoStretch Config");
            sb.AppendLine("Language=" + (string.IsNullOrWhiteSpace(Language) ? "auto" : Language));
            sb.AppendLine("TargetDisplayDevice=" + (TargetDisplayDevice ?? ""));
            sb.AppendLine("SavedDirHint=" + (SavedDirHint ?? ""));
            if (!string.IsNullOrWhiteSpace(GuideHtmlPath)) sb.AppendLine("GuideHtmlPath=" + GuideHtmlPath);
            sb.AppendLine("BridgeWidth=" + BridgeWidth);
            sb.AppendLine("BridgeHeight=" + BridgeHeight);
            sb.AppendLine("StretchWidth=" + StretchWidth);
            sb.AppendLine("StretchHeight=" + StretchHeight);
            sb.AppendLine("NativeWidth=" + NativeWidth);
            sb.AppendLine("NativeHeight=" + NativeHeight);
            sb.AppendLine("NativeHz=" + NativeHz);
            sb.AppendLine("GameLaunchDelayMs=" + GameLaunchDelayMs);
            sb.AppendLine("AutoOnGameStart=" + AutoOnGameStart);
            sb.AppendLine("AutoRestoreOnGameExit=" + AutoRestoreOnGameExit);
            sb.AppendLine("AutoExitWithLauncher=" + AutoExitWithLauncher);
            sb.AppendLine("AutoInGameSwitch=" + AutoInGameSwitch);
            sb.AppendLine("AutoVibrance=" + AutoVibrance);
            sb.AppendLine("VibranceInGame=" + VibranceInGame);
            sb.AppendLine("VibranceDesktop=" + VibranceDesktop);
            sb.AppendLine("PlaySoundFeedback=" + PlaySoundFeedback);
            sb.AppendLine("MinimizeToTrayOnClose=" + MinimizeToTrayOnClose);
            sb.AppendLine("HotkeyOneClick=" + HotkeyOneClick);
            sb.AppendLine("HotkeyRestore=" + HotkeyRestore);

            File.WriteAllText(GetConfigPath(), sb.ToString(), new UTF8Encoding(false));
        }

        /// <summary>
        /// 因程序需管理员权限以穿透游戏 UIPI 接收全局热键，普通 HKCU\Run 会被 Windows 开机静默拦截；
        /// 改用官方任务计划程序（ONLOGON + HighestAvailable）确保在 Win10/11 下真正生效且免 UAC 弹窗。
        /// </summary>
        public static bool IsAutoStartEnabled()
        {
            try
            {
                int exitCode = RunSchtasks("/Query /TN \"" + AutoStartTaskName + "\"");
                return exitCode == 0;
            }
            catch
            {
                return false;
            }
        }

        public static bool SetAutoStart(bool enable, out string error)
        {
            error = null;
            RemoveLegacyRunRegistryValue();

            if (!enable)
            {
                try
                {
                    RunSchtasks("/Delete /TN \"" + AutoStartTaskName + "\" /F");
                    return true;
                }
                catch (Exception ex)
                {
                    error = I18n.T("关闭开机自启失败：", "Failed to disable startup: ") + ex.Message;
                    return false;
                }
            }

            string tempXml = null;
            try
            {
                string exePath = System.Windows.Forms.Application.ExecutablePath;
                string workDir = Path.GetDirectoryName(exePath) ?? AppDomain.CurrentDomain.BaseDirectory;
                string xml = BuildAutoStartTaskXml(exePath, "--minimized", workDir);

                tempXml = Path.Combine(Path.GetTempPath(), "ValoStretch_AutoStart_" + Guid.NewGuid().ToString("N") + ".xml");
                File.WriteAllText(tempXml, xml, Encoding.Unicode);

                int code = RunSchtasks(string.Format("/Create /TN \"{0}\" /XML \"{1}\" /F", AutoStartTaskName, tempXml));
                if (code != 0)
                {
                    error = string.Format(I18n.T("注册开机计划任务失败 (错误码 {0})", "Failed to register startup task (code {0})"), code);
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                error = I18n.T("设置开机自启失败：", "Failed to configure startup: ") + ex.Message;
                return false;
            }
            finally
            {
                if (!string.IsNullOrEmpty(tempXml))
                {
                    try { if (File.Exists(tempXml)) File.Delete(tempXml); } catch { }
                }
            }
        }

        private static string BuildAutoStartTaskXml(string exePath, string arguments, string workDir)
        {
            string cmdEsc = SecurityElement.Escape(exePath);
            string argEsc = SecurityElement.Escape(arguments ?? "");
            string dirEsc = SecurityElement.Escape(workDir ?? "");

            return "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                   "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                   "  <RegistrationInfo>\r\n" +
                   "    <Description>ValoStretch Auto Start</Description>\r\n" +
                   "  </RegistrationInfo>\r\n" +
                   "  <Triggers>\r\n" +
                   "    <LogonTrigger>\r\n" +
                   "      <Enabled>true</Enabled>\r\n" +
                   "    </LogonTrigger>\r\n" +
                   "  </Triggers>\r\n" +
                   "  <Principals>\r\n" +
                   "    <Principal id=\"Author\">\r\n" +
                   "      <LogonType>InteractiveToken</LogonType>\r\n" +
                   "      <RunLevel>HighestAvailable</RunLevel>\r\n" +
                   "    </Principal>\r\n" +
                   "  </Principals>\r\n" +
                   "  <Settings>\r\n" +
                   "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
                   "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
                   "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
                   "    <AllowHardTerminate>true</AllowHardTerminate>\r\n" +
                   "    <StartWhenAvailable>false</StartWhenAvailable>\r\n" +
                   "    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>\r\n" +
                   "    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n" +
                   "    <Enabled>true</Enabled>\r\n" +
                   "    <Hidden>false</Hidden>\r\n" +
                   "    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n" +
                   "    <Priority>7</Priority>\r\n" +
                   "  </Settings>\r\n" +
                   "  <Actions Context=\"Author\">\r\n" +
                   "    <Exec>\r\n" +
                   "      <Command>" + cmdEsc + "</Command>\r\n" +
                   "      <Arguments>" + argEsc + "</Arguments>\r\n" +
                   "      <WorkingDirectory>" + dirEsc + "</WorkingDirectory>\r\n" +
                   "    </Exec>\r\n" +
                   "  </Actions>\r\n" +
                   "</Task>\r\n";
        }

        private static int RunSchtasks(string arguments)
        {
            var psi = new ProcessStartInfo
            {
                FileName = "schtasks.exe",
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using (var proc = Process.Start(psi))
            {
                if (proc == null) return -1;
                proc.WaitForExit(5000);
                return proc.ExitCode;
            }
        }

        private static void RemoveLegacyRunRegistryValue()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunRegPath, true))
                {
                    if (key != null) key.DeleteValue(RunAppName, false);
                }
            }
            catch { }
        }

        private static int ReadInt(Dictionary<string, string> map, string key, int defVal)
        {
            string s;
            int v;
            return map.TryGetValue(key, out s) && int.TryParse(s, out v) ? v : defVal;
        }

        private static bool ReadBool(Dictionary<string, string> map, string key, bool defVal)
        {
            string s;
            bool v;
            return map.TryGetValue(key, out s) && bool.TryParse(s, out v) ? v : defVal;
        }

        private static string ReadString(Dictionary<string, string> map, string key, string defVal)
        {
            string s;
            return map.TryGetValue(key, out s) ? s : defVal;
        }

        private static int Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
