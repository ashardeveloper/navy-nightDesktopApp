using System;
using System.Windows.Forms;
using Microsoft.Win32;

namespace NavyNight
{
    /// <summary>The only thing this app ever writes to the registry.</summary>
    internal static class StartupOption
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "NavyNight";

        private static string Command
        {
            get { return "\"" + Application.ExecutablePath + "\" --startup"; }
        }

        public static bool Enabled
        {
            get
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey))
                    return key != null && key.GetValue(ValueName) != null;
            }
            set
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) key.SetValue(ValueName, Command);
                    else key.DeleteValue(ValueName, false);
                }
            }
        }

        /// <summary>Keeps the entry working after the user moves the exe.</summary>
        public static void RefreshPath()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (key == null) return;
                object value = key.GetValue(ValueName);
                if (value != null && !Command.Equals(value)) key.SetValue(ValueName, Command);
            }
        }
    }
}
