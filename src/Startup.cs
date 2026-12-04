using System;
using Microsoft.Win32;

namespace PadSwitch
{
    // "Start with Windows": a value under the user's own Run key (no admin needed).
    internal static class Startup
    {
        public const string Argument = "--startup"; // opens minimised
        public static string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run"; // tests point it elsewhere
        public const string ValueName = "PadSwitch";

        public static string Command(string exe) { return "\"" + exe + "\" " + Argument; }

        public static bool IsEnabled()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(KeyPath))
                    return k != null && k.GetValue(ValueName) is string;
            }
            catch (Exception) { return false; }
        }

        public static void Set(bool on, string exe)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(KeyPath))
            {
                if (on) k.SetValue(ValueName, Command(exe), RegistryValueKind.String);
                else if (k.GetValue(ValueName) != null) k.DeleteValue(ValueName, false);
            }
        }

        // If PadSwitch was moved, point the entry at where it runs now.
        public static void Refresh(string exe)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(KeyPath))
                {
                    string now = k == null ? null : k.GetValue(ValueName) as string;
                    if (now == null || string.Equals(now, Command(exe), StringComparison.OrdinalIgnoreCase)) return;
                }
                Set(true, exe);
            }
            catch (Exception) { }
        }
    }
}
