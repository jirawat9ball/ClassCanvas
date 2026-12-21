using System;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TeachTool
{
    internal static class StartupManager
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppName = "ClassCanvas";
        private static readonly string InitMarkerPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ClassCanvas",
            "startup_init.txt");

        public static bool IsEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    return key != null && key.GetValue(AppName) != null;
                }
            }
            catch
            {
                return false;
            }
        }

        public static void SetEnabled(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        key.SetValue(AppName, "\"" + Application.ExecutablePath + "\" --minimized");
                    }
                    else
                    {
                        key.DeleteValue(AppName, false);
                    }
                }
            }
            catch
            {
                // Ignore registry access errors
            }
        }

        public static void EnsureDefaultEnabledOnce()
        {
            try
            {
                if (!File.Exists(InitMarkerPath))
                {
                    string dir = Path.GetDirectoryName(InitMarkerPath);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    SetEnabled(true);
                    File.WriteAllText(InitMarkerPath, "1");
                }
            }
            catch
            {
                // Ignore init errors
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            NativeMethods.SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool startMinimized = false;
            if (args != null)
            {
                foreach (string arg in args)
                {
                    if (string.Equals(arg, "--minimized", StringComparison.OrdinalIgnoreCase))
                    {
                        startMinimized = true;
                        break;
                    }
                }
            }

            Application.Run(new ToolbarForm(startMinimized));
        }
    }
}
