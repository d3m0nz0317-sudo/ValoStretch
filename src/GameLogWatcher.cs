using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace ValoStretchHelper
{
    public enum GameFlowState
    {
        None,
        MainMenu,
        Pregame,
        InGame
    }

    /// <summary>
    /// 零侵入、零锁文件、免疫 NTFS 元数据滞后与多日志路径冲突的本地状态监听引擎：
    /// 1. 绝不调用 OpenProcess，绝不读写游戏内存，绝不锁定或修改日志文件。
    /// 2. 8 层全只读游戏路径发现（记忆目录 / LocalAppData / MuiCache / AppCompat / 防火墙 / 桌面与开始菜单快捷方式 / Riot 元数据 / 注册表 / 全盘二级极速浅扫）。
    /// 3. 同时监控全部候选 ShooterGame*.log（兼容 ShooterGame_2.log 与双服并存），以 Win32 CreateFileW + GetFileSizeEx 直读内核实时大小增长锁定活日志，彻底摆脱不可靠的 LastWriteTime 时间戳。
    /// 4. 固定 8KB 按需缓冲（退游即释空），支持单次高达 4MB 读图爆发流式扫描 + 四重 UE 状态机特征（含周期心跳 current state 自愈）。
    /// </summary>
    public class GameLogWatcher
    {
        private const string MarkerBroadcast = "Broadcasting state changed to ";
        private const string MarkerNewState = "and new state: ";
        private const string MarkerTransitionTo = "Transitioning from ";
        private const string MarkerCurrentState = "current state: ";

        private const int ChunkBufferSize = 8192;
        private const int MaxStreamReadPerPoll = 4194304; // 4MB，扛住最猛着色器/读图报错刷屏
        private const int FreshLogSniffWindowSeconds = 120;

        private const uint GENERIC_READ = 0x80000000;
        private const uint FILE_SHARE_ALL = 0x00000001 | 0x00000002 | 0x00000004; // READ | WRITE | DELETE
        private const uint OPEN_EXISTING = 3;
        private const uint FILE_ATTRIBUTE_NORMAL = 0x80;
        private static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);
        private static readonly char[] StateSeparators = new[] { '\r', '\n', ' ', '.', ',', ';', ')', ']' };

        [StructLayout(LayoutKind.Sequential)]
        private struct FILETIME
        {
            public uint dwLowDateTime;
            public uint dwHighDateTime;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateFileW(
            string lpFileName,
            uint dwDesiredAccess,
            uint dwShareMode,
            IntPtr lpSecurityAttributes,
            uint dwCreationDisposition,
            uint dwFlagsAndAttributes,
            IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetFileSizeEx(IntPtr hFile, out long lpFileSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetFileTime(IntPtr hFile, IntPtr lpCreationTime, IntPtr lpLastAccessTime, out FILETIME lpLastWriteTime);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        private sealed class TrackedLog
        {
            public string Path;
            public long LastOffset;
            public string CarryOver = "";
        }

        private byte[] _chunkBuffer;
        private readonly List<TrackedLog> _tracked = new List<TrackedLog>();
        private string _customGameRoot;
        private string _savedDirHint;
        private string _activeLogPath;
        private int _idleTicksSinceAttach;
        private bool _confirmedActive;
        private bool _anyCandidateReadOnly;
        private DateTime _watchStartUtc = DateTime.MinValue;

        public string ActiveLogPath { get { return _activeLogPath; } }
        public bool HasAnyCandidateLog { get { return _tracked.Count > 0; } }
        public bool IsConfirmedActive { get { return _confirmedActive; } }
        public bool IsCandidateReadOnly { get { return _anyCandidateReadOnly; } }
        public GameFlowState LastKnownState { get; private set; }

        public void SetCustomGameRoot(string gameRoot)
        {
            _customGameRoot = gameRoot;
        }

        public void SetSavedDirHint(string savedDir)
        {
            _savedDirHint = savedDir;
        }

        /// <summary>
        /// 从 GameUserSettings.ini 或 ShooterGame*.log 任意路径向上提取 Saved 目录。
        /// </summary>
        public static string ExtractSavedDirFromConfigPath(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath)) return null;
            try
            {
                string dir = Directory.Exists(filePath) ? filePath : Path.GetDirectoryName(filePath);
                for (int up = 0; up < 6 && !string.IsNullOrEmpty(dir); up++)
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
            _tracked.Clear();
            _activeLogPath = null;
            _chunkBuffer = null;
            _idleTicksSinceAttach = 0;
            _confirmedActive = false;
            _anyCandidateReadOnly = false;
            _watchStartUtc = DateTime.MinValue;
            LastKnownState = GameFlowState.None;
        }

        private byte[] EnsureChunkBuffer()
        {
            if (_chunkBuffer == null) _chunkBuffer = new byte[ChunkBufferSize];
            return _chunkBuffer;
        }

        private static bool TryGetLiveFileLength(string path, out long length)
        {
            DateTime ignored;
            return TryGetLiveFileMeta(path, out length, out ignored);
        }

        /// <summary>
        /// 单次共享只读句柄直读内核 FCB 实时文件大小 + 实时修改时间（绕过 NTFS 目录缓存、零锁文件）。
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

        private static bool IsFileReadOnlySafe(string path)
        {
            try { return (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0; }
            catch { return false; }
        }

        public bool AttachLatest(bool seekToEnd = true, bool sniffTailState = false)
        {
            if (_watchStartUtc == DateTime.MinValue) _watchStartUtc = DateTime.UtcNow;

            var candidates = DiscoverCandidateLogFiles(_customGameRoot, _savedDirHint);
            _tracked.Clear();
            _activeLogPath = null;
            _confirmedActive = false;
            _idleTicksSinceAttach = 0;
            _anyCandidateReadOnly = false;

            if (candidates.Count == 0)
            {
                LastKnownState = GameFlowState.None;
                return false;
            }

            string bestSniffPath = null;
            long bestSniffLen = 0;
            DateTime bestWriteUtc = DateTime.MinValue;

            for (int i = 0; i < candidates.Count; i++)
            {
                string path = candidates[i];
                long len;
                DateTime writeUtc;
                if (!TryGetLiveFileMeta(path, out len, out writeUtc)) continue;

                if (IsFileReadOnlySafe(path)) _anyCandidateReadOnly = true;

                // 若该文件是监控启动前后 4 秒内新建/刚刷新的小型活跃日志，从头开始扫，绝不漏刚打印的状态行
                bool createdAroundWatchStart = (writeUtc >= _watchStartUtc.AddSeconds(-4));
                long initOffset = (!seekToEnd || (createdAroundWatchStart && len <= MaxStreamReadPerPoll)) ? 0 : len;

                _tracked.Add(new TrackedLog { Path = path, LastOffset = initOffset, CarryOver = "" });

                if (bestSniffPath == null || writeUtc > bestWriteUtc)
                {
                    bestSniffPath = path;
                    bestSniffLen = len;
                    bestWriteUtc = writeUtc;
                }
            }

            if (_tracked.Count == 0)
            {
                LastKnownState = GameFlowState.None;
                return false;
            }

            _activeLogPath = bestSniffPath;

            // 仅对过去 120 秒内有写入的新鲜日志做末尾 32KB 嗅探（绝不把昨天旧局的残留 InGame 误当当前状态）
            bool isFresh = !string.IsNullOrEmpty(bestSniffPath) && bestSniffLen > 0 &&
                           (DateTime.UtcNow - bestWriteUtc).TotalSeconds <= FreshLogSniffWindowSeconds;
            if (sniffTailState && isFresh)
            {
                int sniffBytes = (int)Math.Min(bestSniffLen, 32768L);
                string tail = ReadRangeShared(bestSniffPath, bestSniffLen - sniffBytes, sniffBytes);
                if (!string.IsNullOrEmpty(tail))
                {
                    GameFlowState exp, hb;
                    FindLatestStatesInText(tail, out exp, out hb);
                    GameFlowState detected = exp != GameFlowState.None ? exp : hb;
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

        private void RefreshNewCandidates()
        {
            var candidates = DiscoverCandidateLogFiles(_customGameRoot, _savedDirHint);
            bool anyRo = false;
            for (int i = 0; i < candidates.Count; i++)
            {
                string path = candidates[i];
                if (IsFileReadOnlySafe(path)) anyRo = true;

                bool alreadyTracked = false;
                for (int k = 0; k < _tracked.Count; k++)
                {
                    if (string.Equals(_tracked[k].Path, path, StringComparison.OrdinalIgnoreCase))
                    {
                        alreadyTracked = true;
                        break;
                    }
                }
                if (!alreadyTracked)
                {
                    long len;
                    if (TryGetLiveFileLength(path, out len))
                    {
                        // 新发现的日志文件从头扫（不超过上限时），避免错过启动后的状态
                        long startOff = len <= MaxStreamReadPerPoll ? 0 : len;
                        _tracked.Add(new TrackedLog { Path = path, LastOffset = startOff, CarryOver = "" });
                        if (string.IsNullOrEmpty(_activeLogPath)) _activeLogPath = path;
                    }
                }
            }
            _anyCandidateReadOnly = anyRo;
        }

        /// <summary>
        /// 轻量多候选实时轮询：
        /// 对所有候选 ShooterGame*.log 做内核 FCB 大小比对（每个 ~0.008ms、0 GC）。
        /// 哪份文件正在真实增长或发生轮转，立即锁定并流式扫描增量，彻底免疫双路径与 NTFS 时间戳滞后！
        /// </summary>
        public GameFlowState PollTransition()
        {
            if (_watchStartUtc == DateTime.MinValue) _watchStartUtc = DateTime.UtcNow;

            if (_tracked.Count == 0)
            {
                _idleTicksSinceAttach++;
                if (_idleTicksSinceAttach == 1 || _idleTicksSinceAttach >= 5)
                {
                    _idleTicksSinceAttach = 1;
                    AttachLatest(false, false);
                }
                if (_tracked.Count == 0) return GameFlowState.None;
            }

            bool anyGrowth = false;
            GameFlowState resultTransition = GameFlowState.None;

            for (int i = 0; i < _tracked.Count; i++)
            {
                var t = _tracked[i];
                long curLen;
                if (!TryGetLiveFileLength(t.Path, out curLen)) continue;

                if (curLen == t.LastOffset) continue;

                anyGrowth = true;
                _confirmedActive = true;
                _idleTicksSinceAttach = 0;
                _activeLogPath = t.Path;
                _anyCandidateReadOnly = false;

                // 游戏重启轮转了新日志文件：同步重置 LastKnownState，防止旧日志残留屏蔽新局！
                if (curLen < t.LastOffset)
                {
                    t.LastOffset = 0;
                    t.CarryOver = "";
                    LastKnownState = GameFlowState.None;
                }

                long readStart = t.LastOffset;
                long remaining = curLen - readStart;
                if (remaining > MaxStreamReadPerPoll)
                {
                    readStart = curLen - MaxStreamReadPerPoll;
                    remaining = MaxStreamReadPerPoll;
                    t.CarryOver = "";
                }

                GameFlowState st = StreamScanRange(t, readStart, remaining);
                t.LastOffset = curLen;
                if (st != GameFlowState.None)
                {
                    resultTransition = st;
                }
            }

            if (!anyGrowth && !_confirmedActive)
            {
                _idleTicksSinceAttach++;
                if (_idleTicksSinceAttach >= 8) // 约每 5 秒检查一次是否新出现了游戏日志（如 ShooterGame_2.log）
                {
                    _idleTicksSinceAttach = 0;
                    RefreshNewCandidates();
                }
            }

            return resultTransition;
        }

        private GameFlowState StreamScanRange(TrackedLog tracked, long startOffset, long totalBytes)
        {
            GameFlowState latestExplicit = GameFlowState.None;
            GameFlowState latestHeartbeat = GameFlowState.None;

            try
            {
                using (var fs = new FileStream(tracked.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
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
                        GameFlowState exp, hb;
                        ExtractStatesFromChunk(tracked, chunk, out exp, out hb);
                        if (exp != GameFlowState.None) latestExplicit = exp;
                        if (hb != GameFlowState.None) latestHeartbeat = hb;
                    }
                }
            }
            catch
            {
                return GameFlowState.None;
            }

            // 1. 优先响应明确的状态跃迁事件（Broadcasting / and new state / Transitioning to）
            if (latestExplicit != GameFlowState.None && latestExplicit != LastKnownState)
            {
                LastKnownState = latestExplicit;
                return latestExplicit;
            }

            // 2. 周期心跳兜底（current state: InGame/MainMenu/Pregame）：
            //    仅当状态尚未知或与记录状态不一致时触发自愈同步，既 100% 不漏检，又不干扰玩家手动按 F9！
            if (latestHeartbeat != GameFlowState.None && latestHeartbeat != LastKnownState)
            {
                LastKnownState = latestHeartbeat;
                return latestHeartbeat;
            }

            return GameFlowState.None;
        }

        public GameFlowState ParseChunkForTransition(string chunk)
        {
            var dummy = new TrackedLog();
            GameFlowState exp, hb;
            ExtractStatesFromChunk(dummy, chunk, out exp, out hb);
            GameFlowState picked = exp != GameFlowState.None ? exp : hb;
            if (picked != GameFlowState.None && picked != LastKnownState)
            {
                LastKnownState = picked;
                return picked;
            }
            return GameFlowState.None;
        }

        private static void ExtractStatesFromChunk(TrackedLog tracked, string chunk, out GameFlowState explicitState, out GameFlowState heartbeatState)
        {
            explicitState = GameFlowState.None;
            heartbeatState = GameFlowState.None;

            string combined = tracked.CarryOver.Length == 0 ? chunk : (tracked.CarryOver + chunk);
            int lastNewLine = combined.LastIndexOf('\n');
            string completePart;
            if (lastNewLine >= 0)
            {
                completePart = combined.Substring(0, lastNewLine + 1);
                tracked.CarryOver = combined.Substring(lastNewLine + 1);
                if (tracked.CarryOver.Length > 1024) tracked.CarryOver = "";
            }
            else
            {
                tracked.CarryOver = combined.Length <= 1024 ? combined : "";
                return;
            }

            FindLatestStatesInText(completePart, out explicitState, out heartbeatState);
        }

        private static void FindLatestStatesInText(string text, out GameFlowState explicitState, out GameFlowState heartbeatState)
        {
            explicitState = GameFlowState.None;
            int latestExpPos = -1;

            ScanDirectMarker(text, MarkerBroadcast, ref explicitState, ref latestExpPos);
            ScanDirectMarker(text, MarkerNewState, ref explicitState, ref latestExpPos);
            ScanTransitioningTo(text, ref explicitState, ref latestExpPos);

            heartbeatState = GameFlowState.None;
            int latestHbPos = -1;
            ScanDirectMarker(text, MarkerCurrentState, ref heartbeatState, ref latestHbPos);
        }

        private static GameFlowState MapStateToken(string stateName)
        {
            if (string.Equals(stateName, "InGame", StringComparison.Ordinal))
                return GameFlowState.InGame;
            if (string.Equals(stateName, "Pregame", StringComparison.Ordinal) ||
                string.Equals(stateName, "TransitionToPregame", StringComparison.Ordinal))
                return GameFlowState.Pregame;
            if (string.Equals(stateName, "TransitionToMainMenu", StringComparison.Ordinal) ||
                string.Equals(stateName, "MainMenu", StringComparison.Ordinal))
                return GameFlowState.MainMenu;
            return GameFlowState.None;
        }

        private static void ScanDirectMarker(string text, string marker, ref GameFlowState latest, ref int latestPos)
        {
            int pos = 0;
            while (pos < text.Length)
            {
                int idx = text.IndexOf(marker, pos, StringComparison.Ordinal);
                if (idx < 0) break;

                int valStart = idx + marker.Length;
                int valEnd = text.IndexOfAny(StateSeparators, valStart);
                if (valEnd < 0) valEnd = text.Length;

                string token = text.Substring(valStart, valEnd - valStart).Trim();
                GameFlowState parsed = MapStateToken(token);
                if (parsed != GameFlowState.None && idx > latestPos)
                {
                    latest = parsed;
                    latestPos = idx;
                }

                pos = valEnd;
            }
        }

        private static void ScanTransitioningTo(string text, ref GameFlowState latest, ref int latestPos)
        {
            int pos = 0;
            while (pos < text.Length)
            {
                int idx = text.IndexOf(MarkerTransitionTo, pos, StringComparison.Ordinal);
                if (idx < 0) break;

                int lineEnd = text.IndexOf('\n', idx);
                if (lineEnd < 0) lineEnd = text.Length;

                int toIdx = text.IndexOf(" to ", idx + MarkerTransitionTo.Length, lineEnd - (idx + MarkerTransitionTo.Length), StringComparison.Ordinal);
                if (toIdx > 0)
                {
                    int valStart = toIdx + 4;
                    int valEnd = text.IndexOfAny(StateSeparators, valStart);
                    if (valEnd < 0 || valEnd > lineEnd) valEnd = lineEnd;
                    string token = text.Substring(valStart, valEnd - valStart).Trim();
                    GameFlowState parsed = MapStateToken(token);
                    if (parsed != GameFlowState.None && idx > latestPos)
                    {
                        latest = parsed;
                        latestPos = idx;
                    }
                }
                pos = lineEnd + 1;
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

        private static bool ContainsIgnoreCase(List<string> list, string value)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], value, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>
        /// 枚举全部候选非备份 ShooterGame*.log（支持 ShooterGame.log、ShooterGame_2.log 及双服并存）。
        /// </summary>
        public static List<string> DiscoverCandidateLogFiles(string customGameRoot = null, string savedDirHint = null)
        {
            var savedDirs = DiscoverGameSavedDirs(customGameRoot, savedDirHint);
            var files = new List<string>();

            for (int i = 0; i < savedDirs.Count; i++)
            {
                string logsDir = Path.Combine(savedDirs[i], "Logs");
                if (!Directory.Exists(logsDir)) continue;
                try
                {
                    string[] matches = Directory.GetFiles(logsDir, "ShooterGame*.log");
                    for (int m = 0; m < matches.Length; m++)
                    {
                        string name = Path.GetFileName(matches[m]);
                        if (name.IndexOf("backup", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        if (!ContainsIgnoreCase(files, matches[m])) files.Add(matches[m]);
                    }
                }
                catch { }
            }

            return files;
        }

        /// <summary>
        /// 8 层全只读、零 OpenProcess 的游戏 Saved 目录发现引擎（供日志监听与配置锁定共享）。
        /// </summary>
        public static List<string> DiscoverGameSavedDirs(string customGameRoot = null, string savedDirHint = null)
        {
            var savedDirs = new List<string>();

            Action<string> addSaved = dir =>
            {
                if (string.IsNullOrWhiteSpace(dir)) return;
                try
                {
                    string full = Path.GetFullPath(dir.Trim().Trim('"'));
                    if (!ContainsIgnoreCase(savedDirs, full) && Directory.Exists(full))
                        savedDirs.Add(full);
                }
                catch { }
            };

            Action<string> addGameRoot = rootDir =>
            {
                if (string.IsNullOrWhiteSpace(rootDir)) return;
                string r = rootDir.Trim().Trim('"');
                addSaved(Path.Combine(r, @"live\ShooterGame\Saved"));
                addSaved(Path.Combine(r, @"ShooterGame\Saved"));
                addSaved(Path.Combine(r, @"VALORANT\live\ShooterGame\Saved"));
                addSaved(Path.Combine(r, "Saved"));
            };

            Action<string> addFromExeOrSubPath = anyPath =>
            {
                if (string.IsNullOrWhiteSpace(anyPath)) return;
                try
                {
                    string p = anyPath.Trim().Trim('"');
                    int idxExe = p.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
                    if (idxExe > 0) p = p.Substring(0, idxExe + 4);
                    string dir = File.Exists(p) ? Path.GetDirectoryName(p) : (Directory.Exists(p) ? p : Path.GetDirectoryName(p));
                    for (int up = 0; up < 5 && !string.IsNullOrEmpty(dir); up++)
                    {
                        addGameRoot(dir);
                        dir = Path.GetDirectoryName(dir);
                    }
                }
                catch { }
            };

            // 1. 记忆目录与绑定启动器反推目录
            addSaved(savedDirHint);
            addGameRoot(customGameRoot);

            // 2. 标准 LocalAppData（国际服主路径）
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            addSaved(Path.Combine(localAppData, @"VALORANT\Saved"));
            addSaved(Path.Combine(localAppData, @"ShooterGame\Saved"));

            // 3. Windows Shell MuiCache & AppCompat Store（纯只读普通用户注册表，0 进程接触即可拿到任意冷门盘 EXE 真实路径！）
            ScanPathNamedRegistryValues(Registry.CurrentUser, @"Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\MuiCache", addFromExeOrSubPath);
            ScanPathNamedRegistryValues(Registry.CurrentUser, @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Compatibility Assistant\Store", addFromExeOrSubPath);

            // 4. Windows 防火墙规则中的只读 App 路径
            ScanFirewallRulesForValorant(addFromExeOrSubPath);

            // 5. 桌面与开始菜单（当前用户 + 公共）无畏契约 / VALORANT 快捷方式目标反推
            ScanShortcutsForValorant(addFromExeOrSubPath);

            // 6. Riot 官方元数据 YAML（国际服任意自定义盘）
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

            // 7. Windows 3 处卸载注册表项
            ScanUninstallRegistry(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Uninstall", addGameRoot);
            ScanUninstallRegistry(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", addGameRoot);
            ScanUninstallRegistry(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", addGameRoot);

            // 8. 全部固定磁盘 1~2 级极速浅扫（覆盖任意盘的 Games / WeGameApps / 自定义一级文件夹下的无畏契约）
            ScanFixedDrivesShallow(addGameRoot);

            return savedDirs;
        }

        private static bool LooksLikeValorantPath(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            return text.IndexOf("VALORANT-Win64-Shipping", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("aclos-launcher", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("无畏契约", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf(@"\VALORANT\", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf(@"\ShooterGame\", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void ScanPathNamedRegistryValues(RegistryKey hive, string subKeyPath, Action<string> onPath)
        {
            try
            {
                using (var key = hive.OpenSubKey(subKeyPath, false))
                {
                    if (key == null) return;
                    string[] names = key.GetValueNames();
                    for (int i = 0; i < names.Length; i++)
                    {
                        string n = names[i];
                        if (n.Length < 10 || n[1] != ':') continue;
                        if (LooksLikeValorantPath(n)) onPath(n);
                    }
                }
            }
            catch { }
        }

        private static void ScanFirewallRulesForValorant(Action<string> onPath)
        {
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\FirewallRules", false))
                {
                    if (key == null) return;
                    string[] names = key.GetValueNames();
                    for (int i = 0; i < names.Length; i++)
                    {
                        string val = key.GetValue(names[i]) as string;
                        if (string.IsNullOrEmpty(val) || !LooksLikeValorantPath(val)) continue;
                        int appIdx = val.IndexOf("App=", StringComparison.OrdinalIgnoreCase);
                        if (appIdx < 0) continue;
                        int start = appIdx + 4;
                        int end = val.IndexOf('|', start);
                        if (end < 0) end = val.Length;
                        if (end > start) onPath(val.Substring(start, end - start));
                    }
                }
            }
            catch { }
        }

        private static void ScanShortcutsForValorant(Action<string> onPath)
        {
            string[] roots = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Programs")
            };

            object shell = null;
            try
            {
                for (int r = 0; r < roots.Length; r++)
                {
                    string root = roots[r];
                    if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                    var lnks = new List<string>();
                    try
                    {
                        lnks.AddRange(Directory.GetFiles(root, "*.lnk"));
                        string[] subDirs = Directory.GetDirectories(root);
                        for (int d = 0; d < subDirs.Length; d++)
                        {
                            string dn = Path.GetFileName(subDirs[d]);
                            if (dn.IndexOf("无畏契约", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                dn.IndexOf("VALORANT", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                dn.IndexOf("Riot", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                dn.IndexOf("WeGame", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                try { lnks.AddRange(Directory.GetFiles(subDirs[d], "*.lnk")); } catch { }
                            }
                        }
                    }
                    catch { }

                    for (int i = 0; i < lnks.Count; i++)
                    {
                        string fn = Path.GetFileNameWithoutExtension(lnks[i]);
                        if (fn.IndexOf("无畏契约", StringComparison.OrdinalIgnoreCase) < 0 &&
                            fn.IndexOf("VALORANT", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        if (fn.IndexOf("卸载", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            fn.IndexOf("Uninstall", StringComparison.OrdinalIgnoreCase) >= 0) continue;

                        if (shell == null)
                        {
                            Type t = Type.GetTypeFromProgID("WScript.Shell");
                            if (t == null) return;
                            shell = Activator.CreateInstance(t);
                        }
                        try
                        {
                            object sc = shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnks[i] });
                            if (sc != null)
                            {
                                string target = sc.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, sc, null) as string;
                                string workDir = sc.GetType().InvokeMember("WorkingDirectory", BindingFlags.GetProperty, null, sc, null) as string;
                                if (!string.IsNullOrEmpty(target)) onPath(target);
                                if (!string.IsNullOrEmpty(workDir)) onPath(workDir);
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
            finally
            {
                if (shell != null) { try { Marshal.FinalReleaseComObject(shell); } catch { } }
            }
        }

        private static bool IsSystemSkipDir(string name)
        {
            if (string.IsNullOrEmpty(name) || name[0] == '$' || name[0] == '.') return true;
            return string.Equals(name, "Windows", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(name, "Users", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(name, "System Volume Information", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(name, "PerfLogs", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(name, "Recovery", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(name, "MSOCache", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(name, "ProgramData", StringComparison.OrdinalIgnoreCase);
        }

        private static void ScanFixedDrivesShallow(Action<string> addGameRoot)
        {
            try
            {
                foreach (var drive in DriveInfo.GetDrives())
                {
                    if (drive.DriveType != DriveType.Fixed || !drive.IsReady) continue;
                    string root = drive.RootDirectory.FullName;

                    addGameRoot(Path.Combine(root, @"WeGameApps\无畏契约"));
                    addGameRoot(Path.Combine(root, @"Riot Games\VALORANT"));
                    addGameRoot(Path.Combine(root, @"VALORANT"));
                    addGameRoot(Path.Combine(root, @"无畏契约"));

                    string[] topDirs;
                    try { topDirs = Directory.GetDirectories(root); }
                    catch { continue; }

                    for (int i = 0; i < topDirs.Length; i++)
                    {
                        string top = topDirs[i];
                        string topName = Path.GetFileName(top);
                        if (IsSystemSkipDir(topName)) continue;

                        if (topName.IndexOf("无畏契约", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            topName.IndexOf("VALORANT", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            addGameRoot(top);
                        }

                        // 扫描一级目录下的常见嵌套（如 E:\我的游戏\无畏契约、E:\WeGameApps\rail_apps\无畏契约(...)）
                        string[] subBases = new[]
                        {
                            top,
                            Path.Combine(top, "rail_apps"),
                            Path.Combine(top, @"WeGameApps\rail_apps"),
                            Path.Combine(top, "Riot Games")
                        };
                        for (int s = 0; s < subBases.Length; s++)
                        {
                            string sb = subBases[s];
                            if (!Directory.Exists(sb)) continue;
                            try
                            {
                                foreach (string d in Directory.GetDirectories(sb, "*无畏契约*")) addGameRoot(d);
                                foreach (string d in Directory.GetDirectories(sb, "*VALORANT*")) addGameRoot(d);
                            }
                            catch { }
                        }
                    }
                }
            }
            catch { }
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
            var candidates = DiscoverCandidateLogFiles(customGameRoot, savedDirHint);
            string latestPath = null;
            DateTime latestWriteUtc = DateTime.MinValue;

            for (int i = 0; i < candidates.Count; i++)
            {
                long len;
                DateTime writeUtc;
                if (!TryGetLiveFileMeta(candidates[i], out len, out writeUtc)) continue;
                if (latestPath == null || writeUtc > latestWriteUtc)
                {
                    latestPath = candidates[i];
                    latestWriteUtc = writeUtc;
                }
            }

            return latestPath;
        }
    }
}
