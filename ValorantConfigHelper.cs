using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ValoStretchHelper
{
    public class GameConfigFileInfo
    {
        public string FilePath { get; set; }
        public DateTime LastWriteTime { get; set; }
        public bool IsReadOnly { get; set; }
        public bool HasBackup { get; set; }
        public string FullscreenMode { get; set; }
        public string ShouldLetterbox { get; set; }
        public string ResolutionX { get; set; }
        public string ResolutionY { get; set; }

        public bool IsLockedForStretch
        {
            get
            {
                return IsReadOnly &&
                       FullscreenMode == "1" &&
                       string.Equals(ShouldLetterbox, "False", StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    /// <summary>
    /// 自动扫描国服(WeGame)与国际服全部无畏契约 GameUserSettings.ini（含全局 WindowsClient 配置），
    /// 支持一键全部锁定“全屏窗口 + 填充 + 只读防重置”及一键还原备份。
    /// </summary>
    public static class ValorantConfigHelper
    {
        public static List<string> FindConfigFiles(string customGameRoot = null)
        {
            var roots = new List<string>();
            if (!string.IsNullOrWhiteSpace(customGameRoot))
            {
                roots.Add(Path.Combine(customGameRoot, @"live\ShooterGame\Saved\Config"));
                roots.Add(Path.Combine(customGameRoot, @"ShooterGame\Saved\Config"));
            }
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            roots.Add(Path.Combine(localAppData, @"VALORANT\Saved\Config"));
            roots.Add(Path.Combine(localAppData, @"ShooterGame\Saved\Config"));

            // 自动扫描所有本地固定磁盘中的 WeGame 国服无畏契约配置目录
            try
            {
                foreach (var drive in DriveInfo.GetDrives())
                {
                    if (drive.DriveType != DriveType.Fixed || !drive.IsReady) continue;
                    string railApps = Path.Combine(drive.RootDirectory.FullName, @"WeGameApps\rail_apps");
                    if (Directory.Exists(railApps))
                    {
                        foreach (string appDir in Directory.GetDirectories(railApps, "*无畏契约*"))
                        {
                            roots.Add(Path.Combine(appDir, @"live\ShooterGame\Saved\Config"));
                            roots.Add(Path.Combine(appDir, @"VALORANT\live\ShooterGame\Saved\Config"));
                        }
                        foreach (string appDir in Directory.GetDirectories(railApps, "*VALORANT*"))
                        {
                            roots.Add(Path.Combine(appDir, @"live\ShooterGame\Saved\Config"));
                        }
                    }

                    string wegameVal = Path.Combine(drive.RootDirectory.FullName, @"WeGameApps\无畏契约");
                    if (Directory.Exists(wegameVal))
                    {
                        roots.Add(Path.Combine(wegameVal, @"live\ShooterGame\Saved\Config"));
                        roots.Add(Path.Combine(wegameVal, @"VALORANT\live\ShooterGame\Saved\Config"));
                    }
                }
            }
            catch { }

            var found = new List<FileInfo>();
            foreach (string root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!Directory.Exists(root)) continue;
                try
                {
                    foreach (string file in Directory.GetFiles(root, "GameUserSettings.ini", SearchOption.AllDirectories))
                    {
                        found.Add(new FileInfo(file));
                    }
                }
                catch { }
            }

            return found
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .Select(f => f.FullName)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static GameConfigFileInfo Inspect(string filePath)
        {
            var info = new GameConfigFileInfo { FilePath = filePath };
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return info;

            var fi = new FileInfo(filePath);
            info.IsReadOnly = fi.IsReadOnly;
            info.LastWriteTime = fi.LastWriteTime;
            info.HasBackup = File.Exists(filePath + ".valostretch.bak");

            try
            {
                foreach (string line in File.ReadAllLines(filePath))
                {
                    string t = line.Trim();
                    if (t.StartsWith("FullscreenMode=", StringComparison.OrdinalIgnoreCase))
                        info.FullscreenMode = t.Substring("FullscreenMode=".Length);
                    else if (t.StartsWith("bShouldLetterbox=", StringComparison.OrdinalIgnoreCase))
                        info.ShouldLetterbox = t.Substring("bShouldLetterbox=".Length);
                    else if (t.StartsWith("ResolutionSizeX=", StringComparison.OrdinalIgnoreCase))
                        info.ResolutionX = t.Substring("ResolutionSizeX=".Length);
                    else if (t.StartsWith("ResolutionSizeY=", StringComparison.OrdinalIgnoreCase))
                        info.ResolutionY = t.Substring("ResolutionSizeY=".Length);
                }
            }
            catch { }

            return info;
        }

        public static bool ApplyStretchVideoSettings(
            string filePath,
            int bridgeWidth,
            int bridgeHeight,
            bool setReadOnly,
            out string message)
        {
            message = null;
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                message = I18n.T("未找到指定的 GameUserSettings.ini。", "GameUserSettings.ini not found.");
                return false;
            }

            try
            {
                var fi = new FileInfo(filePath);
                if (fi.IsReadOnly) fi.IsReadOnly = false;

                string backupPath = filePath + ".valostretch.bak";
                if (!File.Exists(backupPath))
                {
                    File.Copy(filePath, backupPath, false);
                }

                var updates = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    { "bShouldLetterbox", "False" },
                    { "bLastConfirmedShouldLetterbox", "False" },
                    { "FullscreenMode", "1" },
                    { "LastConfirmedFullscreenMode", "1" },
                    { "PreferredFullscreenMode", "1" },
                    { "ResolutionSizeX", bridgeWidth.ToString() },
                    { "ResolutionSizeY", bridgeHeight.ToString() },
                    { "LastUserConfirmedResolutionSizeX", bridgeWidth.ToString() },
                    { "LastUserConfirmedResolutionSizeY", bridgeHeight.ToString() },
                    { "DesiredScreenWidth", bridgeWidth.ToString() },
                    { "DesiredScreenHeight", bridgeHeight.ToString() },
                    { "LastUserConfirmedDesiredScreenWidth", bridgeWidth.ToString() },
                    { "LastUserConfirmedDesiredScreenHeight", bridgeHeight.ToString() }
                };

                string[] lines = File.ReadAllLines(filePath, Encoding.UTF8);
                var outLines = new List<string>(lines.Length + 4);

                foreach (string line in lines)
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0 && !line.TrimStart().StartsWith("["))
                    {
                        string key = line.Substring(0, eq).Trim();
                        string newVal;
                        if (updates.TryGetValue(key, out newVal))
                        {
                            outLines.Add(key + "=" + newVal);
                            continue;
                        }
                    }
                    outLines.Add(line);
                }

                File.WriteAllLines(filePath, outLines.ToArray(), new UTF8Encoding(false));
                fi.Refresh();
                fi.IsReadOnly = setReadOnly;

                message = I18n.T("已锁定 ", "Locked ") + filePath;
                return true;
            }
            catch (Exception ex)
            {
                message = I18n.T("修改失败：", "Failed to update: ") + ex.Message;
                return false;
            }
        }

        public static bool RestoreBackup(string filePath, out string message)
        {
            message = null;
            string backupPath = filePath + ".valostretch.bak";
            if (!File.Exists(backupPath))
            {
                message = I18n.T("未找到备份文件。", "No backup file found.");
                return false;
            }

            try
            {
                var fi = new FileInfo(filePath);
                if (fi.Exists && fi.IsReadOnly) fi.IsReadOnly = false;
                File.Copy(backupPath, filePath, true);
                fi.Refresh();
                fi.IsReadOnly = false;
                message = I18n.T("已还原 ", "Restored ") + filePath;
                return true;
            }
            catch (Exception ex)
            {
                message = I18n.T("还原失败：", "Restore failed: ") + ex.Message;
                return false;
            }
        }
    }
}
