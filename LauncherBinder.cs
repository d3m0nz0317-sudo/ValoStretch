using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace ValoStretchHelper
{
    public class LauncherBindStatus
    {
        public bool IsBound { get; set; }
        public string BoundShortcutPath { get; set; }
        public string DetectedGameShortcut { get; set; }
    }

    /// <summary>
    /// 零外部进程、纯 COM 晚绑定实现的无畏契约启动器一键绑定/解绑模块。
    /// 支持国服(WeGame aclos-launcher)与国际服(RiotClientServices)，保留原版图标与所有原始启动参数。
    /// </summary>
    public static class LauncherBinder
    {
        private static string BaseDir { get { return AppDomain.CurrentDomain.BaseDirectory; } }
        private static string BackupLnkPath { get { return Path.Combine(BaseDir, "无畏契约(原版快捷方式备份).lnk"); } }
        private static string RecordPath { get { return Path.Combine(BaseDir, "bound_shortcut.txt"); } }

        public static LauncherBindStatus GetStatus()
        {
            var status = new LauncherBindStatus();
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string selfExe = System.Windows.Forms.Application.ExecutablePath;

            // 先检查记录文件
            if (File.Exists(RecordPath))
            {
                string recorded = File.ReadAllText(RecordPath, Encoding.UTF8).Trim();
                if (File.Exists(recorded) && PointsToSelf(recorded, selfExe))
                {
                    status.IsBound = true;
                    status.BoundShortcutPath = recorded;
                    status.DetectedGameShortcut = recorded;
                    return status;
                }
            }

            // 扫描桌面上的无畏契约/VALORANT 快捷方式
            string found = FindDesktopGameShortcut(desktop);
            status.DetectedGameShortcut = found;
            if (!string.IsNullOrEmpty(found) && PointsToSelf(found, selfExe))
            {
                status.IsBound = true;
                status.BoundShortcutPath = found;
            }

            return status;
        }

        public static bool BindDesktopShortcut(string manualExeOrLnk, out string message)
        {
            message = null;
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string selfExe = System.Windows.Forms.Application.ExecutablePath;

            try
            {
                string targetDesktopLnk = null;
                string launchArgPath = null;
                string iconLocation = null;

                if (!string.IsNullOrWhiteSpace(manualExeOrLnk) && File.Exists(manualExeOrLnk))
                {
                    if (manualExeOrLnk.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                    {
                        targetDesktopLnk = manualExeOrLnk;
                    }
                    else
                    {
                        targetDesktopLnk = Path.Combine(desktop, I18n.T("无畏契约.lnk", "VALORANT.lnk"));
                        launchArgPath = manualExeOrLnk;
                        iconLocation = manualExeOrLnk + ",0";

                        if (File.Exists(targetDesktopLnk) && !PointsToSelf(targetDesktopLnk, selfExe) && !File.Exists(BackupLnkPath))
                        {
                            File.Copy(targetDesktopLnk, BackupLnkPath, true);
                        }
                    }
                }
                else
                {
                    targetDesktopLnk = FindDesktopGameShortcut(desktop);
                    if (string.IsNullOrEmpty(targetDesktopLnk))
                    {
                        // 若桌面没有现成快捷方式，自动扫描常见国服/国际服启动器路径并在桌面生成原版图标快捷方式
                        string autoLauncher = FindInstalledLauncherExe();
                        if (!string.IsNullOrEmpty(autoLauncher))
                        {
                            targetDesktopLnk = Path.Combine(desktop, I18n.T("无畏契约.lnk", "VALORANT.lnk"));
                            launchArgPath = autoLauncher;
                            iconLocation = autoLauncher + ",0";
                        }
                    }
                }

                if (string.IsNullOrEmpty(targetDesktopLnk))
                {
                    message = "NOT_FOUND";
                    return false;
                }

                // 如果是对现有桌面 .lnk 进行绑定，完整备份原 .lnk（保留原版所有启动参数）
                if (string.IsNullOrEmpty(launchArgPath))
                {
                    if (PointsToSelf(targetDesktopLnk, selfExe))
                    {
                        // 已经绑定过，只刷新到当前 exe 路径
                        string existingBackup = File.Exists(BackupLnkPath) ? BackupLnkPath : null;
                        if (existingBackup == null)
                        {
                            message = I18n.T("当前桌面快捷方式已绑定过本程序。", "Desktop shortcut is already bound.");
                            return true;
                        }
                        launchArgPath = existingBackup;
                        iconLocation = ReadShortcutProperty(existingBackup, "IconLocation");
                        if (string.IsNullOrWhiteSpace(iconLocation) || iconLocation == ",0")
                        {
                            string origTarget = ReadShortcutProperty(existingBackup, "TargetPath");
                            if (!string.IsNullOrWhiteSpace(origTarget)) iconLocation = origTarget + ",0";
                        }
                    }
                    else
                    {
                        File.Copy(targetDesktopLnk, BackupLnkPath, true);
                        launchArgPath = BackupLnkPath;
                        iconLocation = ReadShortcutProperty(targetDesktopLnk, "IconLocation");
                        if (string.IsNullOrWhiteSpace(iconLocation) || iconLocation == ",0")
                        {
                            string origTarget = ReadShortcutProperty(targetDesktopLnk, "TargetPath");
                            if (!string.IsNullOrWhiteSpace(origTarget)) iconLocation = origTarget + ",0";
                        }
                    }
                }

                SaveShortcut(
                    targetDesktopLnk,
                    selfExe,
                    string.Format("--minimized --launch \"{0}\"", launchArgPath),
                    BaseDir,
                    iconLocation,
                    I18n.T("启动无畏契约并自动静默打开真拉伸安全助手", "Launch VALORANT with ValoStretch in tray"));

                File.WriteAllText(RecordPath, targetDesktopLnk, new UTF8Encoding(false));
                message = I18n.T("已绑定桌面「", "Bound shortcut: ") + Path.GetFileNameWithoutExtension(targetDesktopLnk) + I18n.T("」", "");
                return true;
            }
            catch (Exception ex)
            {
                message = I18n.T("绑定启动器失败：", "Failed to bind launcher: ") + ex.Message;
                return false;
            }
        }

        public static bool UnbindDesktopShortcut(out string message)
        {
            message = null;
            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string target = File.Exists(RecordPath)
                    ? File.ReadAllText(RecordPath, Encoding.UTF8).Trim()
                    : FindDesktopGameShortcut(desktop);

                if (File.Exists(BackupLnkPath) && !string.IsNullOrWhiteSpace(target))
                {
                    File.Copy(BackupLnkPath, target, true);
                    try { File.Delete(RecordPath); } catch { }
                    message = I18n.T("已解绑并还原桌面原版游戏快捷方式", "Unbound and restored original game shortcut");
                    return true;
                }

                message = I18n.T("未找到原版快捷方式备份，无需还原", "No original shortcut backup found");
                return false;
            }
            catch (Exception ex)
            {
                message = I18n.T("解绑失败：", "Failed to unbind: ") + ex.Message;
                return false;
            }
        }

        /// <summary>
        /// 从已绑定的启动器路径或快捷方式备份自动反推游戏自定义安装根目录（兼容任意冷门安装路径）。
        /// </summary>
        public static string ResolveCustomGameRoot(string launchHintPath = null)
        {
            var candidates = new[] { launchHintPath, BackupLnkPath };
            foreach (string raw in candidates)
            {
                if (string.IsNullOrWhiteSpace(raw) || !File.Exists(raw)) continue;
                string exePath = raw;
                if (raw.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                {
                    try { exePath = ReadShortcutProperty(raw, "TargetPath"); } catch { exePath = null; }
                }
                if (string.IsNullOrWhiteSpace(exePath)) continue;

                try
                {
                    string dir = Path.GetDirectoryName(exePath);
                    for (int up = 0; up < 4 && !string.IsNullOrEmpty(dir); up++)
                    {
                        if (Directory.Exists(Path.Combine(dir, @"live\ShooterGame\Saved")) ||
                            Directory.Exists(Path.Combine(dir, @"ShooterGame\Saved")))
                        {
                            return dir;
                        }
                        dir = Path.GetDirectoryName(dir);
                    }
                }
                catch { }
            }
            return null;
        }

        private static string FindInstalledLauncherExe()
        {
            try
            {
                foreach (var drive in DriveInfo.GetDrives())
                {
                    if (drive.DriveType != DriveType.Fixed || !drive.IsReady) continue;
                    string root = drive.RootDirectory.FullName;

                    // 国服 WeGame 无畏契约启动器
                    string railApps = Path.Combine(root, @"WeGameApps\rail_apps");
                    if (Directory.Exists(railApps))
                    {
                        foreach (string dir in Directory.GetDirectories(railApps, "*无畏契约*"))
                        {
                            string aclos = Path.Combine(dir, @"ACLOS\aclos-launcher.exe");
                            if (File.Exists(aclos)) return aclos;
                        }
                    }

                    // 国际服 Riot Client
                    string riot = Path.Combine(root, @"Riot Games\Riot Client\RiotClientServices.exe");
                    if (File.Exists(riot)) return riot;
                }
            }
            catch { }
            return null;
        }

        private static string FindDesktopGameShortcut(string desktop)
        {
            string[] dirs = new[]
            {
                desktop,
                Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)
            };
            foreach (string d in dirs)
            {
                if (string.IsNullOrEmpty(d) || !Directory.Exists(d)) continue;
                try
                {
                    string hit = Directory.GetFiles(d, "*.lnk")
                        .FirstOrDefault(f =>
                        {
                            string name = Path.GetFileNameWithoutExtension(f);
                            bool matchGame = name.IndexOf("无畏契约", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                             name.IndexOf("VALORANT", StringComparison.OrdinalIgnoreCase) >= 0;
                            bool excludeHelper = name.IndexOf("拉伸", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                 name.IndexOf("助手", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                 name.IndexOf("备份", StringComparison.OrdinalIgnoreCase) >= 0;
                            return matchGame && !excludeHelper;
                        });
                    if (!string.IsNullOrEmpty(hit)) return hit;
                }
                catch { }
            }
            return null;
        }

        private static bool PointsToSelf(string lnkPath, string selfExe)
        {
            try
            {
                string target = ReadShortcutProperty(lnkPath, "TargetPath");
                if (string.IsNullOrWhiteSpace(target)) return false;
                return string.Equals(Path.GetFileName(target), Path.GetFileName(selfExe), StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static string ReadShortcutProperty(string lnkPath, string propName)
        {
            object shell = null;
            object sc = null;
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                shell = Activator.CreateInstance(t);
                sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                object val = sc.GetType().InvokeMember(propName, BindingFlags.GetProperty, null, sc, null);
                return val != null ? val.ToString() : "";
            }
            finally
            {
                if (sc != null) System.Runtime.InteropServices.Marshal.FinalReleaseComObject(sc);
                if (shell != null) System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);
            }
        }

        private static void SaveShortcut(string lnkPath, string targetPath, string args, string workDir, string iconLoc, string desc)
        {
            object shell = null;
            object sc = null;
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                shell = Activator.CreateInstance(t);
                sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                Type sct = sc.GetType();
                sct.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { targetPath });
                sct.InvokeMember("Arguments", BindingFlags.SetProperty, null, sc, new object[] { args ?? "" });
                sct.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { workDir ?? "" });
                if (!string.IsNullOrWhiteSpace(iconLoc))
                {
                    sct.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { iconLoc });
                }
                if (!string.IsNullOrWhiteSpace(desc))
                {
                    sct.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { desc });
                }
                sct.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
            }
            finally
            {
                if (sc != null) System.Runtime.InteropServices.Marshal.FinalReleaseComObject(sc);
                if (shell != null) System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);
            }
        }
    }
}
