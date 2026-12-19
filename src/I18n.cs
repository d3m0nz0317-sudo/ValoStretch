using System;
using System.Globalization;

namespace ValoStretchHelper
{
    /// <summary>
    /// 零字典、零外部资源、零堆分配的中英双语引擎：
    /// - auto：自动识别 Windows UI 语言（中文系统默认简体中文，全球其他系统默认 English）。
    /// - zh / en：支持一键实时切换并持久化保存。
    /// </summary>
    public static class I18n
    {
        public static bool IsEnglish { get; private set; }

        static I18n()
        {
            Apply("auto");
        }

        public static void Apply(string languageSetting)
        {
            if (string.Equals(languageSetting, "en", StringComparison.OrdinalIgnoreCase))
            {
                IsEnglish = true;
                return;
            }
            if (string.Equals(languageSetting, "zh", StringComparison.OrdinalIgnoreCase))
            {
                IsEnglish = false;
                return;
            }

            try
            {
                string iso = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
                IsEnglish = !string.Equals(iso, "zh", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                IsEnglish = false;
            }
        }

        public static string T(string zh, string en)
        {
            return IsEnglish ? en : zh;
        }
    }
}
