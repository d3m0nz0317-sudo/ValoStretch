using System;
using System.Collections.Generic;
using System.IO;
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

        public bool MatchesBridgeResolution(int bridgeWidth, int bridgeHeight)
        {
            if (bridgeWidth <= 0 || bridgeHeight <= 0) return true;
            return string.Equals(ResolutionX, bridgeWidth.ToString(), StringComparison.Ordinal) &&
                   string.Equals(ResolutionY, bridgeHeight.ToString(), StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// 自动扫描国服(WeGame)与国际服全部无畏契约 GameUserSettings.ini（含全局 WindowsClient 配置），
    /// 支持一键全部锁定“全屏窗口 + 填充 + 只读防重置”及一键还原备份。
    /// </summary>
    public static class ValorantConfigHelper
    {
        public static List<string> FindConfigFiles(string customGameRoot = null, string savedDirHint = null)
        {
            var savedDirs = GameLogWatcher.DiscoverGameSavedDirs(customGameRoot, savedDirHint);
            var found = new List<FileInfo>();
            var seen = new List<string>();

            for (int i = 0; i < savedDirs.Count; i++)
            {
                string cfgRoot = Path.Combine(savedDirs[i], "Config");
                if (!Directory.Exists(cfgRoot)) continue;
                try
                {
                    foreach (string file in Directory.GetFiles(cfgRoot, "GameUserSettings.ini", SearchOption.AllDirectories))
                    {
                        bool exists = false;
                        for (int k = 0; k < seen.Count; k++)
                        {
                            if (string.Equals(seen[k], file, StringComparison.OrdinalIgnoreCase)) { exists = true; break; }
                        }
                        if (!exists)
                        {
                            seen.Add(file);
                            found.Add(new FileInfo(file));
                        }
                    }
                }
                catch { }
            }

            found.Sort((a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
            var result = new List<string>(found.Count);
            for (int i = 0; i < found.Count; i++) result.Add(found[i].FullName);
            return result;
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
                    { "bUseDynamicResolution", "False" },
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
                    { "LastUserConfirmedDesiredScreenHeight", bridgeHeight.ToString() },
                    { "WindowPosX", "0" },
                    { "WindowPosY", "0" }
                };

                var writtenKeys = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
                string[] lines = File.ReadAllLines(filePath, Encoding.UTF8);
                var outLines = new List<string>(lines.Length + 16);
                int videoSectionEndIdx = -1;
                bool inVideoSection = false;

                foreach (string line in lines)
                {
                    string trimmed = line.Trim();
                    if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))
                    {
                        if (inVideoSection && videoSectionEndIdx < 0)
                        {
                            videoSectionEndIdx = outLines.Count;
                        }
                        inVideoSection = trimmed.IndexOf("ShooterGameUserSettings", StringComparison.OrdinalIgnoreCase) >= 0;
                        outLines.Add(line);
                        continue;
                    }

                    int eq = line.IndexOf('=');
                    if (eq > 0)
                    {
                        string key = line.Substring(0, eq).Trim();
                        string newVal;
                        if (updates.TryGetValue(key, out newVal))
                        {
                            outLines.Add(key + "=" + newVal);
                            writtenKeys[key] = true;
                            continue;
                        }
                    }
                    outLines.Add(line);
                }

                if (inVideoSection && videoSectionEndIdx < 0) videoSectionEndIdx = outLines.Count;

                // 自动补齐缺失的核心视频配置键（防止新装/重置的配置文件漏掉 FullscreenMode 或旧分辨率残留导致画面放大只显示左上角！）
                string[] requiredKeys = new[]
                {
                    "bShouldLetterbox",
                    "bLastConfirmedShouldLetterbox",
                    "FullscreenMode",
                    "LastConfirmedFullscreenMode",
                    "PreferredFullscreenMode",
                    "ResolutionSizeX",
                    "ResolutionSizeY",
                    "LastUserConfirmedResolutionSizeX",
                    "LastUserConfirmedResolutionSizeY",
                    "DesiredScreenWidth",
                    "DesiredScreenHeight",
                    "LastUserConfirmedDesiredScreenWidth",
                    "LastUserConfirmedDesiredScreenHeight"
                };

                var missingLines = new List<string>();
                for (int i = 0; i < requiredKeys.Length; i++)
                {
                    string k = requiredKeys[i];
                    if (!writtenKeys.ContainsKey(k))
                    {
                        missingLines.Add(k + "=" + updates[k]);
                    }
                }

                if (missingLines.Count > 0)
                {
                    if (videoSectionEndIdx >= 0)
                    {
                        outLines.InsertRange(videoSectionEndIdx, missingLines);
                    }
                    else
                    {
                        outLines.Add("");
                        outLines.Add("[/Script/ShooterGame.ShooterGameUserSettings]");
                        outLines.AddRange(missingLines);
                    }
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
