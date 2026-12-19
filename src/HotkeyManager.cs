using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ValoStretchHelper
{
    /// <summary>
    /// 面向 FPS 游戏实战优化的 Windows 官方 RegisterHotKey 全局热键管理器：
    /// 1. 绝不装键盘钩子、绝不轮询按键状态，100% 符合反作弊安全规范。
    /// 2. 独立持久化 NativeWindow 消息窗口，绝不因主窗体最小化或切分辨率丢失句柄。
    /// 3. 【防按着 Shift/Ctrl/Alt 时热键失灵】：当主热键为单键（如 F9 / F10）时，
    ///    自动额外兼容 Shift+F9 / Ctrl+F9 / Alt+F9，游戏中静步/下蹲顺手按 F9 照样秒响！
    /// </summary>
    public class HotkeyManager : IDisposable
    {
        public const int WM_HOTKEY = 0x0312;

        public const uint MOD_NONE = 0x0000;
        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_SHIFT = 0x0004;
        public const uint MOD_WIN = 0x0008;
        public const uint MOD_NOREPEAT = 0x4000;

        public const int ID_ONE_CLICK_STRETCH = 1001;
        public const int ID_RESTORE_NATIVE = 1004;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private sealed class MessageSinkWindow : NativeWindow, IDisposable
        {
            public event Action<int> RawHotkeyPressed;

            public MessageSinkWindow()
            {
                var cp = new CreateParams { Caption = "ValoStretchHelper_HotkeySink" };
                CreateHandle(cp);
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_HOTKEY)
                {
                    var handler = RawHotkeyPressed;
                    if (handler != null) handler(m.WParam.ToInt32());
                    return;
                }
                base.WndProc(ref m);
            }

            public void Dispose()
            {
                if (Handle != IntPtr.Zero) DestroyHandle();
            }
        }

        private readonly MessageSinkWindow _sink;
        // 映射：真实注册的 rawId -> 逻辑功能 ID（如 ID_ONE_CLICK_STRETCH）
        private readonly Dictionary<int, int> _rawToLogical = new Dictionary<int, int>();
        private int _nextRawId = 2000;

        public event Action<int> HotkeyPressed;

        public HotkeyManager()
        {
            _sink = new MessageSinkWindow();
            _sink.RawHotkeyPressed += rawId =>
            {
                int logicalId;
                if (_rawToLogical.TryGetValue(rawId, out logicalId))
                {
                    var handler = HotkeyPressed;
                    if (handler != null) handler(logicalId);
                }
            };
        }

        public bool Register(int logicalId, string shortcutSpec, out string error, bool allowModifierCompat = true)
        {
            error = null;
            UnregisterLogical(logicalId);

            if (string.IsNullOrWhiteSpace(shortcutSpec) || shortcutSpec.Trim() == "无" ||
                string.Equals(shortcutSpec.Trim(), "None", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            uint mods;
            Keys key;
            if (!TryParseShortcut(shortcutSpec, out mods, out key))
            {
                error = I18n.T("快捷键格式无效：", "Invalid hotkey: ") + shortcutSpec;
                return false;
            }

            // 1. 注册主热键
            if (!RegisterRaw(logicalId, mods, key))
            {
                int code = Marshal.GetLastWin32Error();
                error = string.Format(I18n.T("{0} 已被其他软件占用 (错误码 {1})", "{0} is already in use (code {1})"), shortcutSpec, code);
                return false;
            }

            // 2. 对切换键等无修饰单键（例如 F9），自动补充兼容 Shift / Ctrl / Alt 组合，
            //    杜绝游戏内按着静步/下蹲按热键没反应；同时显式避开 Windows 系统右键快捷键 Shift+F10。
            if (mods == MOD_NONE && allowModifierCompat)
            {
                if (key != Keys.F10) RegisterRaw(logicalId, MOD_SHIFT, key);
                RegisterRaw(logicalId, MOD_CONTROL, key);
                RegisterRaw(logicalId, MOD_ALT, key);
            }

            return true;
        }

        private bool RegisterRaw(int logicalId, uint mods, Keys key)
        {
            int rawId = _nextRawId++;
            if (RegisterHotKey(_sink.Handle, rawId, mods | MOD_NOREPEAT, (uint)key))
            {
                _rawToLogical[rawId] = logicalId;
                return true;
            }
            return false;
        }

        public void UnregisterLogical(int logicalId)
        {
            var toRemove = new List<int>();
            foreach (var kv in _rawToLogical)
            {
                if (kv.Value == logicalId) toRemove.Add(kv.Key);
            }
            foreach (int rawId in toRemove)
            {
                UnregisterHotKey(_sink.Handle, rawId);
                _rawToLogical.Remove(rawId);
            }
        }

        public void UnregisterAll()
        {
            foreach (int rawId in new List<int>(_rawToLogical.Keys))
            {
                UnregisterHotKey(_sink.Handle, rawId);
            }
            _rawToLogical.Clear();
        }

        public static string FormatShortcut(Keys modifiers, Keys keyCode)
        {
            var parts = new List<string>();
            if ((modifiers & Keys.Control) == Keys.Control) parts.Add("Ctrl");
            if ((modifiers & Keys.Alt) == Keys.Alt) parts.Add("Alt");
            if ((modifiers & Keys.Shift) == Keys.Shift) parts.Add("Shift");

            string keyName = FormatKeyCode(keyCode);
            if (string.IsNullOrEmpty(keyName)) return "";
            parts.Add(keyName);
            return string.Join("+", parts);
        }

        private static string FormatKeyCode(Keys key)
        {
            if (key >= Keys.D0 && key <= Keys.D9) return ((int)(key - Keys.D0)).ToString();
            if (key == Keys.Prior) return "PageUp";
            if (key == Keys.Next) return "PageDown";
            return key.ToString();
        }

        public static bool TryParseShortcut(string text, out uint modifiers, out Keys key)
        {
            modifiers = MOD_NONE;
            key = Keys.None;
            if (string.IsNullOrWhiteSpace(text)) return false;

            string[] parts = text.Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string raw in parts)
            {
                string part = raw.Trim();
                if (part.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) ||
                    part.Equals("Control", StringComparison.OrdinalIgnoreCase))
                    modifiers |= MOD_CONTROL;
                else if (part.Equals("Alt", StringComparison.OrdinalIgnoreCase))
                    modifiers |= MOD_ALT;
                else if (part.Equals("Shift", StringComparison.OrdinalIgnoreCase))
                    modifiers |= MOD_SHIFT;
                else if (part.Equals("Win", StringComparison.OrdinalIgnoreCase))
                    modifiers |= MOD_WIN;
                else
                {
                    if (part.Length == 1 && char.IsDigit(part[0])) part = "D" + part;
                    else if (part.Equals("PageUp", StringComparison.OrdinalIgnoreCase)) part = "Prior";
                    else if (part.Equals("PageDown", StringComparison.OrdinalIgnoreCase)) part = "Next";

                    Keys parsed;
                    if (!Enum.TryParse(part, true, out parsed)) return false;
                    key = parsed;
                }
            }

            return key != Keys.None;
        }

        public void Dispose()
        {
            UnregisterAll();
            _sink.Dispose();
        }
    }

    public class HotkeyTextBox : TextBox
    {
        public HotkeyTextBox()
        {
            ReadOnly = true;
            ShortcutsEnabled = false;
            TextAlign = HorizontalAlignment.Center;
            Cursor = Cursors.Hand;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys keyCode = keyData & Keys.KeyCode;
            Keys modifiers = keyData & Keys.Modifiers;

            if (keyCode == Keys.Back || keyCode == Keys.Delete) { Text = I18n.T("无", "None"); return true; }
            if (keyCode == Keys.Escape || keyCode == Keys.Tab) return base.ProcessCmdKey(ref msg, keyData);
            if (keyCode == Keys.ControlKey || keyCode == Keys.ShiftKey ||
                keyCode == Keys.Menu || keyCode == Keys.LWin || keyCode == Keys.RWin) return true;

            bool isFunctionKey = (keyCode >= Keys.F1 && keyCode <= Keys.F24) ||
                                 (keyCode >= Keys.NumPad0 && keyCode <= Keys.NumPad9) ||
                                 keyCode == Keys.Insert || keyCode == Keys.Home || keyCode == Keys.End ||
                                 keyCode == Keys.Prior || keyCode == Keys.Next || keyCode == Keys.Pause;

            if (modifiers == Keys.None && !isFunctionKey) return true;

            string formatted = HotkeyManager.FormatShortcut(modifiers, keyCode);
            if (!string.IsNullOrEmpty(formatted)) Text = formatted;
            return true;
        }
    }
}
