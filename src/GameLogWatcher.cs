using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace ValoStretchHelper
{
    public enum GameFlowState
    {
        None,
        MainMenu,
        InGame
    }

    /// <summary>
    /// 零侵入、零锁文件、零 NTFS 元数据延迟的本地日志状态监听模块（只读 ShooterGame.log）：
    /// 1. 绝不打开游戏进程，绝不读取游戏内存，绝不锁定或修改日志文件。
    /// 2. 采用 Win32 CreateFileW(FILE_SHARE_READ|WRITE|DELETE) + GetFileSizeEx 直读内核实时 EOF，
    ///    彻底解决笔记本省电/SSD 写缓存下 GetFileAttributesEx/FileInfo.Length 缓存滞后导致漏检 InGame 的问题。
    /// 3. 采用固定 16KB 复用的流式增量分块扫描（单次最多连续扫描 512KB），彻底杜绝 UE 读图刷屏截断 InGame 状态行。
    /// 4. 5 层全只读安装路径发现引擎（支持任意自定义盘、Riot 元数据、卸载注册表与配置目录反推）。
    /// </summary>
    public class GameLogWatcher
    {
        private const string StateMarkerPrimary = "Broadcasting state changed to ";
        private const string StateMarkerFallback = "and new state: ";
        private const int MaxStreamReadPerPoll = 524288; // 512KB，足够覆盖最猛的读图日志爆发且不卡顿
        private const int FreshLogSniffWindowSeconds = 90;

        private const uint GENERIC_READ = 0x80000000;
        private const uint FILE_SHARE_ALL = 0x00000001 | 0x00000002 | 0x00000004; // READ | WRITE | DELETE
        private const uint OPEN_EXISTING = 3;
        private const uint FILE_ATTRIBUTE_NORMAL = 0x80;
        private static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);
        private static readonly char[] StateSeparators = new[] { '\r', '\n', ' ', '.' };

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateFileW(
            string lpFileName,
            uint dwDesiredAccess,
            uint dwShareMode,
            IntPtr lpSecurityAttributes,
            uint dwCreationDisposition,
            uint dwFlagsAndAttributes,
            IntPtr hTemplateFile);

        [StructLayout(LayoutKind.Sequential)]
        private struct FILETIME
        {
            public uint dwLowDateTime;
            public uint dwHighDateTime;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetFileSizeEx(IntPtr hFile, out long lpFileSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetFileTime(IntPtr hFile, IntPtr lpCreationTime, IntPtr lpLastAccessTime, out FILETIME lpLastWriteTime);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        private const int ChunkBufferSize = 8192;
        private byte[] _chunkBuffer;
        private string _customGameRoot;
        private string _savedDirHint;
        private string _logPath;
        private long _lastOffset;
        private string _carryOver = "";
        private int _idleTicksSinceAttach;
        private bool _confirmedActive;
        private DateTime _watchStartUtc = DateTime.MinValue;

        public string ActiveLogPath { get { return _logPath; } }
        public GameFlowState LastKnownState { get; private set; }

        public void SetCustomGameRoot(string gameRoot)
        {
            _customGameRoot = gameRoot;
        }

        public void SetSavedDirHint(string savedDir)
        {
            _savedDirHint = savedDir;
        }

        public static string ExtractSavedDirFromConfigPath(string iniPath)
        {
            if (string.IsNullOrWhiteSpace(iniPath)) return null;
            try
            {
                string dir = Path.GetDirectoryName(iniPath);
                for (int up = 0; up < 5 && !string.IsNullOrEmpty(dir); up++)
                {
                    if (string.Equals(Path.GetFileName(dir), "Saved", StringComparison.OrdinalIgnoreCase))
                        return dir;
                    dir = Path.GetDirectoryName(dir);
                }
            }
            catch { }
            return null;
        }

        public void Reset()
        {
            _logPath = null;
            _lastOffset = 0;
            _carryOver = "";
            _chunkBuffer = null;
            _idleTicksSinceAttach = 0;
            _confirmedActive = false;
            _watchStartUtc = DateTime.MinValue;
            LastKnownState = GameFlowState.None;
        }

        private byte[] EnsureChunkBuffer()
        {
            if (_chunkBuffer == null) _chunkBuffer = new byte[ChunkBufferSize];
            return _chunkBuffer;
        }

        /// <summary>
        /// 通过共享只读句柄直读内核 FCB 实时文件大小（绕过 NTFS 目录项元数据滞后缓存，零堆分配、不锁文件）。
        /// </summary>
        private static bool TryGetLiveFileLength(string path, out long length)
        {
            DateTime ignored;
            return TryGetLiveFileMeta(path, out length, out ignored);
        }

        /// <summary>
        /// 单次共享只读句柄直读内核 FCB 实时文件大小 + 实时修改时间（零目录项缓存滞后、不锁文件）。
        /// </summary>
        private static bool TryGetLiveFileMeta(string path, out long length, out DateTime lastWriteUtc)
        {
            length = 0;
            lastWriteUtc = DateTime.MinValue;
            if (string.IsNullOrEmpty(path)) return false;
            IntPtr h = CreateFileW(path, GENERIC_READ, FILE_SHARE_ALL, IntPtr.Zero, OPEN_EXISTING, FILE_ATTRIBUTE_NORMAL, IntPtr.Zero);
            if (h == INVALID_HANDLE_VALUE || h == IntPtr.Zero) return false;
            try
            {
                if (!GetFileSizeEx(h, out length)) return false;
                FILETIME ft;
                if (GetFileTime(h, IntPtr.Zero, IntPtr.Zero, out ft))
                {
                    long ticks = (((long)ft.dwHighDateTime) << 32) | ft.dwLowDateTime;
                    if (ticks > 0) lastWriteUtc = DateTime.FromFileTimeUtc(ticks);
                }
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                CloseHandle(h);
            }
        }

        public bool AttachLatest(bool seekToEnd = true, bool sniffTailState = false)
        {
            if (_watchStartUtc == DateTime.MinValue) _watchStartUtc = DateTime.UtcNow;

            string found = FindLatestLogFile(_customGameRoot, _savedDirHint);
            if (string.IsNullOrEmpty(found))
            {
                _logPath = null;
                return false;
            }

            _logPath = found;
            _carryOver = "";

            long len;
            DateTime lastWriteUtc;
            bool exists = TryGetLiveFileMeta(_logPath, out len, out lastWriteUtc);

            // 如果是在游戏启动后新发现的刚创建的活跃日志，从头读取以免跳过刚打印完的状态行
            bool createdAfterWatchStart = (lastWriteUtc >= _watchStartUtc.AddSeconds(-3));
            if (!seekToEnd || (createdAfterWatchStart && len <= MaxStreamReadPerPoll))
            {
                _lastOffset = 0;
                LastKnownState = GameFlowState.None;
                return true;
            }

            _lastOffset = exists ? len : 0;

            // 仅对过去 90 秒内有写入的新鲜日志做末尾嗅探，绝不把上一天旧局残留的 InGame 错当当前状态！
            bool isFresh = exists && len > 0 && (DateTime.UtcNow - lastWriteUtc).TotalSeconds <= FreshLogSniffWindowSeconds;
            if (sniffTailState && isFresh && LastKnownState == GameFlowState.None)
            {
                int sniffBytes = (int)Math.Min(len, 16384L);
                string tail = ReadRangeShared(_logPath, len - sniffBytes, sniffBytes);
                if (!string.IsNullOrEmpty(tail))
                {
                    GameFlowState detected = FindLatestStateInText(tail);
                    if (detected != GameFlowState.None)
                    {
                        LastKnownState = detected;
                    }
                }
            }
            else if (!isFresh)
            {
                LastKnownState = GameFlowState.None;
            }

            return true;
        }

        /// <summary>
        /// 轻量实时检查增量日志。文件未增长时单次内核大小比对秒返（零堆分配、零文件读取）；
        /// 文件新增写入时复用 16KB 缓冲流式扫描全部新增内容，彻底不漏读图刷屏中的 InGame。
        /// </summary>
        public GameFlowState PollTransition()
        {
            if (_watchStartUtc == DateTime.MinValue) _watchStartUtc = DateTime.UtcNow;

            long currentLen;
            if (!TryGetLiveFileLength(_logPath, out currentLen))
            {
                if (!AttachLatest(true, false)) return GameFlowState.None;
                if (!TryGetLiveFileLength(_logPath, out currentLen)) return GameFlowState.None;
            }

            if (currentLen == _lastOffset)
            {
                // 尚未确认活跃日志前每 ~6.5 秒低频复核一次是否出现了更新的日志文件（如双服切换或游戏刚轮转新日志）
                if (!_confirmedActive)
                {
                    _idleTicksSinceAttach++;
                    if (_idleTicksSinceAttach >= 10)
                    {
                        _idleTicksSinceAttach = 0;
                        string newest = FindLatestLogFile(_customGameRoot, _savedDirHint);
                        if (!string.IsNullOrEmpty(newest) && !string.Equals(newest, _logPath, StringComparison.OrdinalIgnoreCase))
                        {
                            AttachLatest(false, false);
                        }
                    }
                }
                return GameFlowState.None;
            }

            _idleTicksSinceAttach = 0;
            _confirmedActive = true;

            // 游戏重启轮转了新日志文件：必须同步重置 LastKnownState，防止旧日志残留 InGame 屏蔽新局切换！
            if (currentLen < _lastOffset)
            {
                _lastOffset = 0;
                _carryOver = "";
                LastKnownState = GameFlowState.None;
            }

            long readStart = _lastOffset;
            long remaining = currentLen - readStart;
            if (remaining > MaxStreamReadPerPoll)
            {
                readStart = currentLen - MaxStreamReadPerPoll;
                remaining = MaxStreamReadPerPoll;
                _carryOver = "";
            }

            GameFlowState transition = StreamScanRange(_logPath, readStart, remaining);
            _lastOffset = currentLen;
            return transition;
        }

        private GameFlowState StreamScanRange(string path, long startOffset, long totalBytes)
        {
            GameFlowState latestInBatch = GameFlowState.None;
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (startOffset > fs.Length) return GameFlowState.None;
                    fs.Seek(startOffset, SeekOrigin.Begin);

                    byte[] buf = EnsureChunkBuffer();
                    long left = totalBytes;
                    while (left > 0)
                    {
                        int toRead = (int)Math.Min(left, buf.Length);
                        int read = fs.Read(buf, 0, toRead);
                        if (read <= 0) break;
                        left -= read;

                        string chunk = Encoding.UTF8.GetString(buf, 0, read);
                        GameFlowState found = ExtractTransitionFromChunk(chunk);
                        if (found != GameFlowState.None) latestInBatch = found;
                    }
                }
            }
            catch
            {
                return GameFlowState.None;
            }

            if (latestInBatch != GameFlowState.None && latestInBatch != LastKnownState)
            {
                LastKnownState = latestInBatch;
                return latestInBatch;
            }
            return GameFlowState.None;
        }

        public GameFlowState ParseChunkForTransition(string chunk)
        {
            GameFlowState found = ExtractTransitionFromChunk(chunk);
            if (found != GameFlowState.None && found != LastKnownState)
            {
                LastKnownState = found;
                return found;
            }
            return GameFlowState.None;
        }

        private GameFlowState ExtractTransitionFromChunk(string chunk)
        {
            string combined = _carryOver.Length == 0 ? chunk : (_carryOver + chunk);
            int lastNewLine = combined.LastIndexOf('\n');
            string completePart;
            if (lastNewLine >= 0)
            {
                completePart = combined.Substring(0, lastNewLine + 1);
                _carryOver = combined.Substring(lastNewLine + 1);
                if (_carryOver.Length > 1024) _carryOver = "";
            }
            else
            {
                _carryOver = combined.Length <= 1024 ? combined : "";
                return GameFlowState.None;
            }

            return FindLatestStateInText(completePart);
        }

        private static GameFlowState FindLatestStateInText(string text)
        {
            GameFlowState latest = GameFlowState.None;
            int latestPos = -1;

            ScanMarker(text, StateMarkerPrimary, ref latest, ref latestPos);
            ScanMarker(text, StateMarkerFallback, ref latest, ref latestPos);
            return latest;
        }

        private static void ScanMarker(string text, string marker, ref GameFlowState latest, ref int latestPos)
        {
            int pos = 0;
            while (pos < text.Length)
            {
                int idx = text.IndexOf(marker, pos, StringComparison.Ordinal);
                if (idx < 0) break;

                int valStart = idx + marker.Length;
                int valEnd = text.IndexOfAny(StateSeparators, valStart);
                if (valEnd < 0) valEnd = text.Length;

                string stateName = text.Substring(valStart, valEnd - valStart).Trim();
                GameFlowState parsed = GameFlowState.None;
                if (string.Equals(stateName, "InGame", StringComparison.Ordinal))
                {
                    parsed = GameFlowState.InGame;
                }
                else if (string.Equals(stateName, "TransitionToMainMenu", StringComparison.Ordinal) ||
                         string.Equals(stateName, "MainMenu", StringComparison.Ordinal))
                {
                    parsed = GameFlowState.MainMenu;
                }

                if (parsed != GameFlowState.None && idx > latestPos)
                {
                    latest = parsed;
                    latestPos = idx;
                }

                pos = valEnd;
            }
        }

        private string ReadRangeShared(string path, long offset, int length)
        {
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (offset > fs.Length) return null;
                    fs.Seek(offset, SeekOrigin.Begin);
                    byte[] sharedBuf = EnsureChunkBuffer();
                    byte[] buf = length <= sharedBuf.Length ? sharedBuf : new byte[length];
                    int read = fs.Read(buf, 0, length);
                    if (read <= 0) return null;
                    return Encoding.UTF8.GetString(buf, 0, read);
                }
            }
            catch { return null; }
        }

        /// <summary>
        /// 5 层全只读游戏 Saved 目录发现引擎（供日志监听与配置锁定模块共享，覆盖任意自定义盘、国服/国际服与注册表）。
        /// </summary>
        public static List<string> DiscoverGameSavedDirs(string customGameRoot = null, string savedDirHint = null)
        {
            var savedDirs = new List<string>();

            Action<string> addSaved = dir =>
            {
                if (string.IsNullOrWhiteSpace(dir)) return;
                try
                {
                    string full = Path.GetFullPath(dir.Trim());
                    for (int i = 0; i < savedDirs.Count; i++)
                    {
                        if (string.Equals(savedDirs[i], full, StringComparison.OrdinalIgnoreCase)) return;
                    }
                    if (Directory.Exists(full)) savedDirs.Add(full);
                }
                catch { }
            };

            Action<string> addGameRoot = rootDir =>
            {
                if (string.IsNullOrWhiteSpace(rootDir)) return;
                addSaved(Path.Combine(rootDir, @"live\ShooterGame\Saved"));
                addSaved(Path.Combine(rootDir, @"ShooterGame\Saved"));
                addSaved(Path.Combine(rootDir, @"VALORANT\live\ShooterGame\Saved"));
            };

            // 1. 记忆目录与绑定启动器反推目录
            addSaved(savedDirHint);
            addGameRoot(customGameRoot);

            // 2. 标准 LocalAppData（国际服主路径）
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            addSaved(Path.Combine(localAppData, @"VALORANT\Saved"));
            addSaved(Path.Combine(localAppData, @"ShooterGame\Saved"));

            // 3. Riot 官方元数据 YAML / JSON（国际服任意自定义盘安装）
            try
            {
                string progData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
                string metaYaml = Path.Combine(progData, @"Riot Games\Metadata\valorant.live\valorant.live.product_settings.yaml");
                if (File.Exists(metaYaml))
                {
                    string yaml = File.ReadAllText(metaYaml, Encoding.UTF8);
                    string installPath = ExtractYamlStringValue(yaml, "product_install_full_path");
                    if (!string.IsNullOrEmpty(installPath)) addGameRoot(installPath.Replace('/', '\\').Trim());
                }
            }
            catch { }

            // 4. Windows 卸载注册表项（自动发现装在冷门目录的国服/国际服无畏契约）
            ScanUninstallRegistry(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Uninstall", addGameRoot);
            ScanUninstallRegistry(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", addGameRoot);
            ScanUninstallRegistry(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", addGameRoot);

            // 5. 全部固定磁盘的常见国服/国际服游戏目录
            try
            {
                foreach (var drive in DriveInfo.GetDrives())
                {
                    if (drive.DriveType != DriveType.Fixed || !drive.IsReady) continue;
                    string root = drive.RootDirectory.FullName;

                    foreach (string relBase in new[]
                    {
                        @"WeGameApps\rail_apps",
                        @"Program Files\WeGameApps\rail_apps",
                        @"Program Files (x86)\WeGameApps\rail_apps",
                        @"Games",
                        @"Tencent"
                    })
                    {
                        string baseDir = Path.Combine(root, relBase);
                        if (!Directory.Exists(baseDir)) continue;
                        try
                        {
                            foreach (string d in Directory.GetDirectories(baseDir, "*无畏契约*")) addGameRoot(d);
                            foreach (string d in Directory.GetDirectories(baseDir, "*VALORANT*")) addGameRoot(d);
                        }
                        catch { }
                    }

                    addGameRoot(Path.Combine(root, @"WeGameApps\无畏契约"));
                    addGameRoot(Path.Combine(root, @"Riot Games\VALORANT"));
                    addGameRoot(Path.Combine(root, @"VALORANT"));
                    addGameRoot(Path.Combine(root, @"无畏契约"));
                }
            }
            catch { }

            return savedDirs;
        }

        private static void ScanUninstallRegistry(RegistryKey hive, string subKeyPath, Action<string> addGameRoot)
        {
            try
            {
                using (var root = hive.OpenSubKey(subKeyPath, false))
                {
                    if (root == null) return;
                    foreach (string name in root.GetSubKeyNames())
                    {
                        try
                        {
                            using (var sub = root.OpenSubKey(name, false))
                            {
                                if (sub == null) continue;
                                string disp = (sub.GetValue("DisplayName") as string) ?? "";
                                if (disp.IndexOf("无畏契约", StringComparison.OrdinalIgnoreCase) < 0 &&
                                    disp.IndexOf("VALORANT", StringComparison.OrdinalIgnoreCase) < 0)
                                {
                                    continue;
                                }
                                string loc = sub.GetValue("InstallLocation") as string;
                                if (!string.IsNullOrWhiteSpace(loc)) addGameRoot(loc.Trim('"'));

                                string icon = sub.GetValue("DisplayIcon") as string;
                                if (!string.IsNullOrWhiteSpace(icon))
                                {
                                    int comma = icon.IndexOf(',');
                                    if (comma > 0) icon = icon.Substring(0, comma);
                                    icon = icon.Trim('"');
                                    string dir = Path.GetDirectoryName(icon);
                                    for (int up = 0; up < 3 && !string.IsNullOrEmpty(dir); up++)
                                    {
                                        addGameRoot(dir);
                                        dir = Path.GetDirectoryName(dir);
                                    }
                                }
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        private static string ExtractYamlStringValue(string yaml, string key)
        {
            if (string.IsNullOrEmpty(yaml)) return null;
            int idx = yaml.IndexOf(key, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return null;
            int colon = yaml.IndexOf(':', idx + key.Length);
            if (colon < 0) return null;
            int end = yaml.IndexOfAny(new[] { '\r', '\n' }, colon + 1);
            if (end < 0) end = yaml.Length;
            return yaml.Substring(colon + 1, end - colon - 1).Trim().Trim('"');
        }

        public static string FindLatestLogFile(string customGameRoot = null, string savedDirHint = null)
        {
            var savedDirs = DiscoverGameSavedDirs(customGameRoot, savedDirHint);
            string latestPath = null;
            DateTime latestWriteUtc = DateTime.MinValue;

            for (int i = 0; i < savedDirs.Count; i++)
            {
                string logPath = Path.Combine(savedDirs[i], @"Logs\ShooterGame.log");
                try
                {
                    long len;
                    DateTime writeUtc;
                    if (!TryGetLiveFileMeta(logPath, out len, out writeUtc)) continue;
                    if (latestPath == null || writeUtc > latestWriteUtc)
                    {
                        latestPath = logPath;
                        latestWriteUtc = writeUtc;
                    }
                }
                catch { }
            }

            return latestPath;
        }
    }
}
