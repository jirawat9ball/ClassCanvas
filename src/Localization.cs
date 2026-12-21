using System;
using System.IO;

namespace TeachTool
{
    internal enum AppLanguage
    {
        Thai,
        English
    }

    internal static class L10n
    {
        private static readonly string SettingsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ClassCanvas",
            "lang.txt");

        public static AppLanguage Current { get; private set; }

        static L10n()
        {
            Current = LoadSavedLanguage();
        }

        public static string T(string th, string en)
        {
            return Current == AppLanguage.Thai ? th : en;
        }

        public static void Toggle()
        {
            SetLanguage(Current == AppLanguage.Thai ? AppLanguage.English : AppLanguage.Thai);
        }

        public static void SetLanguage(AppLanguage lang)
        {
            Current = lang;
            try
            {
                string dir = Path.GetDirectoryName(SettingsPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(SettingsPath, lang == AppLanguage.English ? "en" : "th");
            }
            catch
            {
                // Ignore settings write errors
            }
        }

        private static AppLanguage LoadSavedLanguage()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    string val = File.ReadAllText(SettingsPath).Trim().ToLowerInvariant();
                    if (val == "en") return AppLanguage.English;
                }
            }
            catch
            {
                // Ignore settings read errors
            }
            return AppLanguage.Thai;
        }
    }
}
