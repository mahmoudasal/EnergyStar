using EnergyStar.Interop;

namespace EnergyStar
{
    // Freezes the apps on the user's list while they are in the background
    internal static unsafe partial class EnergyManager
    {
        // Checked by the housekeeping sweep every 5 minutes, so an app freezes 5 to 10 minutes after it was last used.
        // Not constant, so that tests do not have to wait.
        internal static long FreezeDelayMs = 4 * 60 * 1000;

        // Other programs wait for these, and would hang too
        private static readonly HashSet<string> unfreezable = new(StringComparer.OrdinalIgnoreCase)
        {
            // Drives and folders in Explorer
            "GoogleDriveFS.exe",
            "OneDrive.exe",
            "OneDrive.Sync.Service.exe",
            "FileCoAuth.exe",
            "Dropbox.exe",
            "iCloudDrive.exe",
            // Shared between apps
            "msedgewebview2.exe",
            "RuntimeBroker.exe",
            "dllhost.exe",
            "taskhostw.exe",
            "backgroundTaskHost.exe",
            "conhost.exe",
            "OpenConsole.exe",
            // Windows itself
            "winlogon.exe",
            "LogonUI.exe",
            "userinit.exe",
            "SecurityHealthSystray.exe",
        };

        private readonly record struct FrozenProcess(string App, IntPtr StateChange);

        private static readonly Dictionary<uint, FrozenProcess> frozen = new();

        // When each app on the list was last seen in use
        private static readonly Dictionary<string, long> lastUsed = new(StringComparer.OrdinalIgnoreCase);

        public static bool FreezingAllowed { get; private set; }

        public static int FrozenAppCount => frozen.Values.Select(process => process.App).Distinct(StringComparer.OrdinalIgnoreCase).Count();

        public static bool CanFreeze(string name) => !unfreezable.Contains(name) && !BypassProcessList.Contains(name);

        public static void AllowFreezing(bool allow)
        {
            FreezingAllowed = allow;
            if (!allow) WakeAll();
        }

        // Also gives all apps the full time again before they are frozen the next time
        public static void WakeAll()
        {
            Wake(frozen.Keys.ToArray());
            lastUsed.Clear();
        }

        // The processes of each app on the list, including what it started. Apps can overlap.
        private static Dictionary<string, HashSet<uint>> GetAppsToFreeze()
        {
            var apps = new Dictionary<string, HashSet<uint>>(StringComparer.OrdinalIgnoreCase);
            if (Settings.FreezeOnBattery.IsEmpty) return apps;

            foreach (var (pid, entry) in processes)
            {
                if (!CanFreeze(entry.Name) || !Settings.FreezeOnBattery.Matches(entry.Name)) continue;

                if (!apps.TryGetValue(entry.Name, out var pids)) apps[entry.Name] = pids = [];
                pids.UnionWith(GetProcessTree(pid).Where(child => CanFreeze(processes[child].Name)));
            }

            return apps;
        }

        // Needs up to date processes
        private static void HandleFocusForFreezing(uint previousPid, uint pid, ReadOnlySpan<char> name)
        {
            if (!FreezingAllowed) return;

            foreach (var (app, pids) in GetAppsToFreeze())
            {
                // A second copy of a frozen app often hands over to the first, so the name counts as well
                var focused = pid != 0 && (pids.Contains(pid) || name.Equals(app, StringComparison.OrdinalIgnoreCase));
                if (focused) Wake(pids);
                if (focused || pids.Contains(previousPid)) lastUsed[app] = Environment.TickCount64;
            }
        }

        // Needs up to date processes
        private static void FreezeUnusedApps(HashSet<uint> exempted)
        {
            Wake(frozen.Keys.Where(pid => !processes.ContainsKey(pid)).ToArray()); // Ended while frozen
            if (!FreezingAllowed) return;

            var now = Environment.TickCount64;
            var inUse = new HashSet<uint>(GetProcessTree(focusedPid));
            inUse.UnionWith(exempted);
            // Pasting can need an answer from the app that something was copied from
            Win32Api.GetWindowThreadProcessId(Win32Api.GetClipboardOwner(), out uint clipboardPid);
            inUse.Add(clipboardPid);

            var apps = GetAppsToFreeze();
            foreach (var (app, pids) in apps)
            {
                if (pids.Contains(focusedPid) || !lastUsed.ContainsKey(app)) lastUsed[app] = now;
                if (now - lastUsed[app] < FreezeDelayMs) inUse.UnionWith(pids);
            }

            foreach (var (app, pids) in apps)
            {
                if (pids.Overlaps(inUse)) continue;

                foreach (var pid in pids)
                {
                    if (frozen.ContainsKey(pid) || Freeze(pid, app)) continue;

                    // Half an app could misbehave
                    Wake(pids);
                    break;
                }
            }
        }

        private static bool Freeze(uint pid, string app)
        {
            var hProcess = Win32Api.OpenProcess(Win32Api.ProcessAccessFlags.SuspendResume | Win32Api.ProcessAccessFlags.SetInformation, false, pid);
            if (hProcess == IntPtr.Zero) return false;

            // Windows wakes the process when this handle is closed, so also if we crash or get killed
            var ok = Win32Api.NtCreateProcessStateChange(out var stateChange, Win32Api.PROCESS_STATE_ALL_ACCESS, 0, hProcess, 0) >= 0;
            if (ok && Win32Api.NtChangeProcessState(stateChange, hProcess, Win32Api.ProcessStateChangeSuspend, 0, 0, 0) < 0)
            {
                Win32Api.CloseHandle(stateChange);
                ok = false;
            }
            Win32Api.CloseHandle(hProcess);

            Log.Write($"{(ok ? "Freeze" : "Could not freeze")} {app} ({pid})");
            if (ok) frozen[pid] = new FrozenProcess(app, stateChange);
            return ok;
        }

        private static void Wake(IEnumerable<uint> pids)
        {
            foreach (var pid in pids)
            {
                if (!frozen.Remove(pid, out var process)) continue;

                Win32Api.CloseHandle(process.StateChange);
                Log.Write($"Wake {process.App} ({pid})");
            }
        }
    }
}
