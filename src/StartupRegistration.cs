using System;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ZhuyinKeyboard
{
    internal static class StartupRegistration
    {
        internal const string ValueName = "ZhuyinKeyboard";
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        internal static string CommandFor(string executable)
        {
            return "\"" + executable + "\" --startup";
        }

        internal static bool IsEnabled
        {
            get
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, false))
                    return key != null && string.Equals(key.GetValue(ValueName) as string, CommandFor(Application.ExecutablePath), StringComparison.OrdinalIgnoreCase);
            }
        }

        internal static void SetEnabled(bool enabled)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (key == null) throw new InvalidOperationException("無法開啟使用者開機啟動設定。");
                if (enabled) key.SetValue(ValueName, CommandFor(Application.ExecutablePath), RegistryValueKind.String);
                else key.DeleteValue(ValueName, false);
            }
        }
    }
}
