using System;
using System.Diagnostics;
using Microsoft.Win32;

namespace VolumeWheel.Core
{
    /// <summary>Автозапуск через HKCU\...\Run. Путь сам обновляется, если программу перенесли.</summary>
    internal static class Autostart
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Name = "VolumeWheel";

        public static string ExePath => Process.GetCurrentProcess().MainModule.FileName;
        static string Command => $"\"{ExePath}\" --autostart";

        public static bool IsEnabled
        {
            get
            {
                try { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k?.GetValue(Name) is string; }
                catch { return false; }
            }
        }

        public static void Set(bool enable)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true) ?? Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (enable) k.SetValue(Name, Command);
                else if (k.GetValue(Name) != null) k.DeleteValue(Name, false);
            }
        }

        /// <summary>Запись есть, но указывает на старое место (или на старую версию на Python) — исправить.</summary>
        public static void Repair()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (k?.GetValue(Name) is string v && !string.Equals(v, Command, StringComparison.OrdinalIgnoreCase))
                    {
                        k.SetValue(Name, Command);
                        Log.Info("autostart path fixed: " + v);
                    }
                }
            }
            catch (Exception e) { Log.Error("autostart repair", e); }
        }
    }
}
