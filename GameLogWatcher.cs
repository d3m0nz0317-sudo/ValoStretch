using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace ValoStretchHelper
{
    public enum GameFlowState
    {
        None,
        MainMenu,
        InGame
    }

    /// <summary>
    /// 零侵入、零锁文件、零 GC 分配的本地日志状态监听模块（只读 ShooterGame.log）。
    /// - 绝不打开游戏进程，绝不读取游戏内存，绝不锁定或修改日志文件。
    /// - 文件大小未变化时仅单次 Win32 GetFileAttributesEx 查询长度（0 托管堆分配、0 文件打开、CPU <0.01%）。
    /// - 文件新增写入时仅 Seek 读取尾部增量并立即释放句柄。
    /// </summary>
    public class GameLogWatcher
    {
        private const string StateMarker = "Broadcasting state changed to ";
        private const int MaxTailReadBytes = 32768;
        private const int GetFileExInfoStandard = 0;
        private static readonly char[] StateSeparators = new[] { '\r', '\n', ' ' };

        [StructLayout(LayoutKind.Sequential)]
        private struct WIN32_FILE_ATTRIBUTE_DATA
        {
            public uint dwFileAttributes;
            public uint ftCreationTimeLow;
            public uint ftCreationTimeHigh;
            public uint ftLastAccessTimeLow;
            public uint ftLastAccessTimeHigh;
            public uint ftLastWriteTimeLow;
            public uint ftLastWriteTimeHigh;
            public uint nFileSizeHigh;
            public uint nFileSizeLow;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetFileAttributesExW(
            string lpFileName,
            int fInfoLevelId,
            out WIN32_FILE_ATTRIBUTE_DATA lpFileInformation);

        private readonly byte[] _smallBuffer = new byte[8192];
        private string _customGameRoot;
        private string _logPath;
        private long _lastOffset;
        private string _carryOver = "";
        private int _idleTicksSinceAttach;
        private bool _confirmedActive;

        public string ActiveLogPath { get { return _logPath; } }
        public GameFlowState LastKnownState { get; private set; }

        public void SetCustomGameRoot(string gameRoot)
        {
            _customGameRoot = gameRoot;
        }

        public void Reset()
        {
            _logPath = null;
            _lastOffset = 0;
            _carryOver = "";
            _idleTicksSinceAttach = 0;
            _confirmedActive = false;
            LastKnownState = GameFlowState.None;
        }

        private static bool TryGetFileLength(string path, out long length)
        {
            length = 0;
            if (string.IsNullOrEmpty(path)) return false;
            WIN32_FILE_ATTRIBUTE_DATA data;
            if (!GetFileAttributesExW(path, GetFileExInfoStandard, out data)) return false;
            // 排除目录属性 (FILE_ATTRIBUTE_DIRECTORY = 0x10)
            if ((data.dwFileAttributes & 0x10) != 0) return false;
            length = ((long)data.nFileSizeHigh << 32) | data.nFileSizeLow;
            return true;
        }

        /// <summary>
        /// 定位最新活跃的 ShooterGame.log 并默认定位至文件末尾（不重放触发旧跃迁）。
        /// 当 sniffTailState=true 时，仅单次读取末尾最多 8KB 嗅探当前所处状态（大厅/局内），
        /// 支持游戏已进局后中途打开软件时也能精准显示当前状态并在回大厅时正确触发跃迁。
        /// </summary>
        public bool AttachLatest(bool seekToEnd = true, bool sniffTailState = false)
        {
            string found = FindLatestLogFile(_customGameRoot);
            if (string.IsNullOrEmpty(found))
            {
                _logPath = null;
                return false;
            }

            _logPath = found;
            _carryOver = "";
            long len;
            bool exists = TryGetFileLength(_logPath, out len);
            _lastOffset = (seekToEnd && exists) ? len : 0;

            if (sniffTailState && exists && len > 0 && LastKnownState == GameFlowState.None)
            {
                int sniffBytes = (int)Math.Min(len, 8192L);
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
            return true;
        }

        private static GameFlowState FindLatestStateInText(string text)
        {
            GameFlowState latest = GameFlowState.None;
            int pos = 0;
            while (pos < text.Length)
            {
                int idx = text.IndexOf(StateMarker, pos, StringComparison.Ordinal);
                if (idx < 0) break;

                int valStart = idx + StateMarker.Length;
                int valEnd = text.IndexOfAny(StateSeparators, valStart);
                if (valEnd < 0) valEnd = text.Length;

                string stateName = text.Substring(valStart, valEnd - valStart).Trim();
                if (string.Equals(stateName, "InGame", StringComparison.Ordinal))
                {
                    latest = GameFlowState.InGame;
                }
                else if (string.Equals(stateName, "TransitionToMainMenu", StringComparison.Ordinal) ||
                         string.Equals(stateName, "MainMenu", StringComparison.Ordinal))
                {
                    latest = GameFlowState.MainMenu;
                }
                pos = valEnd;
            }
            return latest;
        }

        /// <summary>
        /// 轻量检查增量日志。文件未增长时全程 0 堆分配、0 文件句柄打开，直接秒返。
        /// </summary>
        public GameFlowState PollTransition()
        {
            long currentLen;
            if (!TryGetFileLength(_logPath, out currentLen))
            {
                if (!AttachLatest(true)) return GameFlowState.None;
                if (!TryGetFileLength(_logPath, out currentLen)) return GameFlowState.None;
            }

            // 文件未增长：直接秒返，0 堆分配、0 文件读取；仅在尚未确认活跃日志前低频复核多服路径，确认后全程 0 磁盘扫描
            if (currentLen == _lastOffset)
            {
                if (!_confirmedActive)
                {
                    _idleTicksSinceAttach++;
                    if (_idleTicksSinceAttach >= 25)
                    {
                        _idleTicksSinceAttach = 0;
                        string newest = FindLatestLogFile(_customGameRoot);
                        if (!string.IsNullOrEmpty(newest) && !string.Equals(newest, _logPath, StringComparison.OrdinalIgnoreCase))
                        {
                            AttachLatest(true);
                        }
                    }
                }
                return GameFlowState.None;
            }
            _idleTicksSinceAttach = 0;
            _confirmedActive = true;

            // 游戏重启轮转了新日志文件：自动归零重读
            if (currentLen < _lastOffset)
            {
                _lastOffset = 0;
                _carryOver = "";
            }

            // 单次跳跃过大时只取尾部 32KB，避免大日志扫描开销
            long readStart = _lastOffset;
            long toRead = currentLen - readStart;
            if (toRead > MaxTailReadBytes)
            {
                readStart = currentLen - MaxTailReadBytes;
                toRead = MaxTailReadBytes;
                _carryOver = "";
            }

            string chunk = ReadRangeShared(_logPath, readStart, (int)toRead);
            _lastOffset = currentLen;
            if (string.IsNullOrEmpty(chunk)) return GameFlowState.None;

            return ParseChunkForTransition(chunk);
        }

        /// <summary>
        /// 供回放测试或解析任意文本块使用，返回该文本块中最后一次有效状态跃迁。
        /// </summary>
        public GameFlowState ParseChunkForTransition(string chunk)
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

            GameFlowState latestInChunk = GameFlowState.None;
            int pos = 0;
            while (pos < completePart.Length)
            {
                int idx = completePart.IndexOf(StateMarker, pos, StringComparison.Ordinal);
                if (idx < 0) break;

                int valStart = idx + StateMarker.Length;
                int valEnd = completePart.IndexOfAny(StateSeparators, valStart);
                if (valEnd < 0) valEnd = completePart.Length;

                string stateName = completePart.Substring(valStart, valEnd - valStart).Trim();
                if (string.Equals(stateName, "InGame", StringComparison.Ordinal))
                {
                    latestInChunk = GameFlowState.InGame;
                }
                else if (string.Equals(stateName, "TransitionToMainMenu", StringComparison.Ordinal) ||
                         string.Equals(stateName, "MainMenu", StringComparison.Ordinal))
                {
                    latestInChunk = GameFlowState.MainMenu;
                }

                pos = valEnd;
            }

            if (latestInChunk != GameFlowState.None && latestInChunk != LastKnownState)
            {
                LastKnownState = latestInChunk;
                return latestInChunk;
            }

            return GameFlowState.None;
        }

        private string ReadRangeShared(string path, long offset, int length)
        {
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (offset > fs.Length) return null;
                    fs.Seek(offset, SeekOrigin.Begin);
                    byte[] buf = length <= _smallBuffer.Length ? _smallBuffer : new byte[length];
                    int read = fs.Read(buf, 0, length);
                    if (read <= 0) return null;
                    return Encoding.UTF8.GetString(buf, 0, read);
                }
            }
            catch
            {
                return null;
            }
        }

        public static string FindLatestLogFile(string customGameRoot = null)
        {
            var candidates = new List<FileInfo>();
            if (!string.IsNullOrWhiteSpace(customGameRoot))
            {
                AddIfExists(candidates, Path.Combine(customGameRoot, @"live\ShooterGame\Saved\Logs\ShooterGame.log"));
                AddIfExists(candidates, Path.Combine(customGameRoot, @"ShooterGame\Saved\Logs\ShooterGame.log"));
            }
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            AddIfExists(candidates, Path.Combine(localAppData, @"VALORANT\Saved\Logs\ShooterGame.log"));
            AddIfExists(candidates, Path.Combine(localAppData, @"ShooterGame\Saved\Logs\ShooterGame.log"));

            try
            {
                foreach (var drive in DriveInfo.GetDrives())
                {
                    if (drive.DriveType != DriveType.Fixed || !drive.IsReady) continue;
                    string root = drive.RootDirectory.FullName;
                    string railApps = Path.Combine(root, @"WeGameApps\rail_apps");
                    if (Directory.Exists(railApps))
                    {
                        foreach (string appDir in Directory.GetDirectories(railApps, "*无畏契约*"))
                        {
                            AddIfExists(candidates, Path.Combine(appDir, @"live\ShooterGame\Saved\Logs\ShooterGame.log"));
                            AddIfExists(candidates, Path.Combine(appDir, @"VALORANT\live\ShooterGame\Saved\Logs\ShooterGame.log"));
                        }
                        foreach (string appDir in Directory.GetDirectories(railApps, "*VALORANT*"))
                        {
                            AddIfExists(candidates, Path.Combine(appDir, @"live\ShooterGame\Saved\Logs\ShooterGame.log"));
                        }
                    }
                    AddIfExists(candidates, Path.Combine(root, @"WeGameApps\无畏契约\live\ShooterGame\Saved\Logs\ShooterGame.log"));
                }
            }
            catch { }

            if (candidates.Count == 0) return null;
            FileInfo latest = candidates[0];
            for (int i = 1; i < candidates.Count; i++)
            {
                if (candidates[i].LastWriteTimeUtc > latest.LastWriteTimeUtc)
                {
                    latest = candidates[i];
                }
            }
            return latest.FullName;
        }

        private static void AddIfExists(List<FileInfo> list, string path)
        {
            try
            {
                if (File.Exists(path)) list.Add(new FileInfo(path));
            }
            catch { }
        }
    }
}
