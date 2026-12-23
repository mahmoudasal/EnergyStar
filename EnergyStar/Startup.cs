using Microsoft.Win32;

namespace EnergyStar
{
    // The "Start with Windows" setting of the current user
    internal static class Startup
    {
        private const string ValueName = "EnergyStar";

        // Not constant, so that tests do not have to touch the real key
        internal static string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        // Where Task Manager and Settings record that the user has turned a startup app off
        internal static string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

        // Starts without showing the window
        public const string TrayArgument = "--tray";

        private static string Path => $"\"{Environment.ProcessPath}\"";

        public static bool IsEnabled
        {
            get
            {
                using var run = Registry.CurrentUser.OpenSubKey(RunKey);
                if (run?.GetValue(ValueName) is not string command || !command.StartsWith(Path, StringComparison.OrdinalIgnoreCase)) return false;

                using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey);
                var turnedOff = approved?.GetValue(ValueName) is byte[] { Length: > 0 } state && (state[0] & 1) != 0;
                return !turnedOff;
            }
        }

        public static void Toggle()
        {
            // If this fails, the window and menu keep showing the actual setting
            Settings.Try(() =>
            {
                var enable = !IsEnabled;
                using (var run = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (enable) run.SetValue(ValueName, $"{Path} {TrayArgument}");
                    else run.DeleteValue(ValueName, throwOnMissingValue: false);
                }

                using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey, writable: true);
                approved?.DeleteValue(ValueName, throwOnMissingValue: false);
            });
        }
    }
}
