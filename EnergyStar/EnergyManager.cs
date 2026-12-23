using EnergyStar.Interop;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace EnergyStar
{
    // Everything here runs on the message loop thread, so no locking is needed
    internal static unsafe class EnergyManager
    {
        public static readonly HashSet<string> BypassProcessList = new(StringComparer.OrdinalIgnoreCase)
        {
            // Not ourselves
            "EnergyStar.exe",
            // Edge has energy awareness
            "msedge.exe",
            "WebViewHost.exe",
            // UWP Frame has special handling, should not be throttled
            UWPFrameHostApp,
            // Fire extinguisher should not catch fire
            "taskmgr.exe",
            "procmon.exe",
            "procmon64.exe",
            // Widgets
            "Widgets.exe",
            "WidgetBoard.exe",
            // System shell
            "dwm.exe",
            "explorer.exe",
            "ShellExperienceHost.exe",
            "ShellHost.exe", // Quick Settings and other flyouts since 24H2
            "StartMenuExperienceHost.exe",
            "SearchHost.exe",
            "LockApp.exe",
            "sihost.exe",
            "fontdrvhost.exe",
            // IME
            "ChsIME.exe",
            "ctfmon.exe",
            "TextInputHost.exe",
#if DEBUG
            // Visual Studio
            "devenv.exe",
#endif
            // System Service - they have their awareness
            "csrss.exe",
            "smss.exe",
            "svchost.exe",
            // WUDF
            "WUDFRd.exe",
        };
        // Special handling needs for UWP to get the child window process
        public const string UWPFrameHostApp = "ApplicationFrameHost.exe";

        // Lets names be looked up without allocating a string for each process
        private static readonly HashSet<string>.AlternateLookup<ReadOnlySpan<char>> bypassLookup =
            BypassProcessList.GetAlternateLookup<ReadOnlySpan<char>>();

        private const Win32Api.ProcessorPowerThrottlingFlags EcoFlags =
            Win32Api.ProcessorPowerThrottlingFlags.PROCESS_POWER_THROTTLING_EXECUTION_SPEED |
            Win32Api.ProcessorPowerThrottlingFlags.PROCESS_POWER_THROTTLING_IGNORE_TIMER_RESOLUTION;

        private const Win32Api.ProcessAccessFlags ProcessAccess =
            Win32Api.ProcessAccessFlags.QueryLimitedInformation | Win32Api.ProcessAccessFlags.SetInformation;

        private record struct PowerState(Win32Api.PriorityClass Priority,
            Win32Api.ProcessorPowerThrottlingFlags Control, Win32Api.ProcessorPowerThrottlingFlags State)
        {
            public readonly bool HasEcoThrottling => Control == EcoFlags && State == EcoFlags;
        }

        // Creation time tells a process apart from a later one that got the same PID
        private readonly record struct ThrottledProcess(long Created, long ThrottledAt, PowerState Original);

        private readonly record struct ProcessEntry(string Name, uint ParentPid, bool Bypass);

        private static readonly PowerState EcoState = new(Win32Api.PriorityClass.IDLE_PRIORITY_CLASS, EcoFlags, EcoFlags);

        // No throttling flags means that Windows manages the process, and runs the focused app at full speed by itself
        private static readonly PowerState DefaultState = new(Win32Api.PriorityClass.NORMAL_PRIORITY_CLASS, 0, 0);

        // What we have throttled, and how to undo it
        private static readonly Dictionary<uint, ThrottledProcess> throttled = new();

        // Processes of this session, as of the last RefreshProcesses
        private static readonly Dictionary<uint, ProcessEntry> processes = new();

        // The foreground process, or 0 when it is exempt or not accessible
        private static uint focusedPid = 0;

        private static void SetPowerThrottling(IntPtr hProcess, PowerState target)
        {
            var state = new Win32Api.PROCESS_POWER_THROTTLING_STATE
            {
                Version = Win32Api.PROCESS_POWER_THROTTLING_STATE.PROCESS_POWER_THROTTLING_CURRENT_VERSION,
                ControlMask = target.Control,
                StateMask = target.State,
            };

            Win32Api.SetProcessInformation(hProcess, Win32Api.PROCESS_INFORMATION_CLASS.ProcessPowerThrottling,
                in state, (uint)sizeof(Win32Api.PROCESS_POWER_THROTTLING_STATE));
        }

        private static void ApplyState(IntPtr hProcess, PowerState current, PowerState target)
        {
            if (current.Control != target.Control || current.State != target.State) SetPowerThrottling(hProcess, target);
            if (current.Priority != target.Priority) Win32Api.SetPriorityClass(hProcess, target.Priority);
        }

        private static bool TryReadState(IntPtr hProcess, out long created, out PowerState state)
        {
            var throttling = new Win32Api.PROCESS_POWER_THROTTLING_STATE
            {
                Version = Win32Api.PROCESS_POWER_THROTTLING_STATE.PROCESS_POWER_THROTTLING_CURRENT_VERSION,
            };
            var priority = Win32Api.GetPriorityClass(hProcess);
            var ok = Win32Api.GetProcessTimes(hProcess, out created, out _, out _, out _)
                && Win32Api.GetProcessInformation(hProcess, Win32Api.PROCESS_INFORMATION_CLASS.ProcessPowerThrottling,
                    ref throttling, (uint)sizeof(Win32Api.PROCESS_POWER_THROTTLING_STATE));

            state = new PowerState(priority, throttling.ControlMask, throttling.StateMask);
            return ok && priority != 0;
        }

        // Windows starts the children of an idle priority process at idle priority too. If we had
        // throttled the parent by then, that priority comes from us and is not the child's own.
        private static bool InheritedOurPriority(uint pid, long created, PowerState current)
        {
            if (current.Priority != Win32Api.PriorityClass.IDLE_PRIORITY_CLASS) return false;

            // Bounded, because reused PIDs can form a loop
            for (var depth = 0; depth < 32 && processes.TryGetValue(pid, out var entry); depth++)
            {
                pid = entry.ParentPid;
                if (throttled.TryGetValue(pid, out var parent))
                {
                    return created > parent.ThrottledAt && parent.Original.Priority != Win32Api.PriorityClass.IDLE_PRIORITY_CLASS;
                }
            }

            return false;
        }

        private static void ThrottleProcess(uint pid)
        {
            var hProcess = Win32Api.OpenProcess(ProcessAccess, false, pid);
            if (hProcess == IntPtr.Zero) return;

            if (TryReadState(hProcess, out long created, out var current))
            {
                var original = current;
                var throttledAt = DateTime.UtcNow.ToFileTimeUtc();

                if (throttled.TryGetValue(pid, out var known) && known.Created == created)
                {
                    // Keep what we recorded, except for settings that the app has changed itself since then
                    throttledAt = known.ThrottledAt;
                    if (current.Priority == EcoState.Priority) original.Priority = known.Original.Priority;
                    if (current.HasEcoThrottling)
                    {
                        original.Control = known.Original.Control;
                        original.State = known.Original.State;
                    }
                }
                else if (InheritedOurPriority(pid, created, current))
                {
                    original.Priority = DefaultState.Priority;
                }

                throttled[pid] = new ThrottledProcess(created, throttledAt, original);
                ApplyState(hProcess, current, EcoState);
            }

            Win32Api.CloseHandle(hProcess);
        }

        private static void RestoreProcess(uint pid, bool focused = false)
        {
            var hProcess = Win32Api.OpenProcess(ProcessAccess, false, pid);
            if (hProcess != IntPtr.Zero)
            {
                if (TryReadState(hProcess, out long created, out var current))
                {
                    var target = current;
                    if (throttled.TryGetValue(pid, out var known) && known.Created == created)
                    {
                        // Only undo our own settings, not those that the app has changed since then
                        if (current.Priority == EcoState.Priority) target.Priority = known.Original.Priority;
                        if (current.HasEcoThrottling)
                        {
                            target.Control = known.Original.Control;
                            target.State = known.Original.State;
                        }
                    }
                    else if (InheritedOurPriority(pid, created, current))
                    {
                        target.Priority = DefaultState.Priority;
                    }

                    // Most likely left behind by an EnergyStar that was killed, do not leave the focused app slow
                    if (focused && target == EcoState) target = DefaultState;

                    ApplyState(hProcess, current, target);
                }

                Win32Api.CloseHandle(hProcess);
            }

            throttled.Remove(pid);
        }

        private static ReadOnlySpan<char> GetProcessNameFromHandle(IntPtr hProcess, Span<char> buffer)
        {
            uint length = (uint)buffer.Length;
            fixed (char* pBuffer = buffer)
            {
                return Win32Api.QueryFullProcessImageName(hProcess, 0, pBuffer, ref length)
                    ? Path.GetFileName((ReadOnlySpan<char>)buffer[..(int)length])
                    : default;
            }
        }

        private struct ChildSearch
        {
            public uint HostPid;
            public uint ChildPid;
        }

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
        private static int FindChildProcessCallback(IntPtr hwnd, IntPtr lParam)
        {
            var search = (ChildSearch*)lParam;
            if (Win32Api.GetWindowThreadProcessId(hwnd, out uint pid) == 0 || pid == search->HostPid) return 1;

            search->ChildPid = pid;
            return 0; // Found, stop enumerating
        }

        // Opens the app that owns the window, looking through the UWP frame host
        private static IntPtr OpenWindowProcess(IntPtr hwnd, ref uint pid, Span<char> buffer, out ReadOnlySpan<char> name)
        {
            name = default;
            var hProcess = Win32Api.OpenProcess(ProcessAccess, false, pid);
            if (hProcess == IntPtr.Zero) return IntPtr.Zero;

            name = GetProcessNameFromHandle(hProcess, buffer);
            if (!name.Equals(UWPFrameHostApp, StringComparison.OrdinalIgnoreCase)) return hProcess;

            var search = new ChildSearch { HostPid = pid };
            Win32Api.EnumChildWindows(hwnd, &FindChildProcessCallback, (IntPtr)(&search));
            if (search.ChildPid == 0) return hProcess;

            var hChild = Win32Api.OpenProcess(ProcessAccess, false, search.ChildPid);
            if (hChild == IntPtr.Zero) return hProcess;

            Win32Api.CloseHandle(hProcess);
            pid = search.ChildPid;
            name = GetProcessNameFromHandle(hChild, buffer);
            return hChild;
        }

        private static bool RefreshProcesses()
        {
            if (!Win32Api.ProcessIdToSessionId((uint)Environment.ProcessId, out uint currentSessionId)) return false;

            var snapshot = Win32Api.CreateToolhelp32Snapshot(Win32Api.TH32CS_SNAPPROCESS, 0);
            if (snapshot == Win32Api.INVALID_HANDLE_VALUE) return false;

            processes.Clear();
            var entry = new Win32Api.PROCESSENTRY32W { dwSize = (uint)sizeof(Win32Api.PROCESSENTRY32W) };
            for (var more = Win32Api.Process32First(snapshot, &entry); more; more = Win32Api.Process32Next(snapshot, &entry))
            {
                if (!Win32Api.ProcessIdToSessionId(entry.th32ProcessID, out uint sessionId) || sessionId != currentSessionId) continue;

                var name = MemoryMarshal.CreateReadOnlySpanFromNullTerminated(entry.szExeFile);
                processes[entry.th32ProcessID] = new ProcessEntry(name.ToString(), entry.th32ParentProcessID, bypassLookup.Contains(name));
            }

            Win32Api.CloseHandle(snapshot);
            return true;
        }

        // The process and everything it started, parents first. Exempt processes and what they started
        // are left out: otherwise a shell opened from an app would bring all other apps along.
        private static List<uint> GetProcessTree(uint rootPid)
        {
            var tree = new List<uint>();
            if (rootPid == 0) return tree;

            tree.Add(rootPid);
            for (var i = 0; i < tree.Count; i++)
            {
                foreach (var (pid, entry) in processes)
                {
                    if (entry.ParentPid == tree[i] && !entry.Bypass && !tree.Contains(pid)) tree.Add(pid);
                }
            }

            return tree;
        }

        // Apps on the user's "never slow down" list, including everything they started
        private static HashSet<uint> GetExemptedProcesses()
        {
            var exempted = new HashSet<uint>();
            if (Settings.NeverSlowDown.Count == 0) return exempted;

            foreach (var (pid, entry) in processes)
            {
                if (!entry.Bypass && Settings.NeverSlowDown.Contains(entry.Name)) exempted.UnionWith(GetProcessTree(pid));
            }

            return exempted;
        }

        public static int ThrottledCount => throttled.Count;

        // File names of the apps in this session that can be slowed down
        public static IEnumerable<string> GetRunningApps()
        {
            RefreshProcesses();
            return processes.Values.Where(entry => !entry.Bypass).Select(entry => entry.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase);
        }

        public static void HandleForegroundEvent(IntPtr hwnd)
        {
            var windowThreadId = Win32Api.GetWindowThreadProcessId(hwnd, out uint pid);
            // This is invalid, likely a process is dead, or idk
            if (windowThreadId == 0 || pid == 0) return;

            // Switching between windows of the same app changes nothing
            if (pid == focusedPid) return;

            Span<char> buffer = stackalloc char[1024];
            var hProcess = OpenWindowProcess(hwnd, ref pid, buffer, out var name);
            if (hProcess == IntPtr.Zero || bypassLookup.Contains(name)) pid = 0;
            if (hProcess != IntPtr.Zero) Win32Api.CloseHandle(hProcess);

            if (pid == focusedPid || !RefreshProcesses()) return;

            // Boost the current foreground app, and then impose EcoQoS for previous foreground app
            var previousTree = GetProcessTree(focusedPid);
            var focusedTree = GetProcessTree(pid);
            focusedPid = pid;

            if (pid != 0) Log.Write($"Boost {name} ({pid}), {focusedTree.Count} process(es)");
            // Children first, as undoing an inherited priority needs the record of the parent
            for (var i = focusedTree.Count - 1; i >= 0; i--)
            {
                RestoreProcess(focusedTree[i], focused: i == 0);
            }

            if (previousTree.Count > 0) Log.Write($"Throttle {previousTree[0]}, {previousTree.Count} process(es)");
            var exempted = GetExemptedProcesses();
            foreach (var previousPid in previousTree)
            {
                if (!focusedTree.Contains(previousPid) && !exempted.Contains(previousPid)) ThrottleProcess(previousPid);
            }
        }

        public static void ThrottleSelf() => SetPowerThrottling(Win32Api.GetCurrentProcess(), EcoState);

        public static void ThrottleAllUserBackgroundProcesses()
        {
            if (!RefreshProcesses()) return;

            // Some may be throttled from before the user exempted them. Unrecorded children first,
            // as undoing an inherited priority needs the record of the parent.
            var exempted = GetExemptedProcesses();
            foreach (var pid in exempted.OrderBy(throttled.ContainsKey))
            {
                RestoreProcess(pid);
            }

            var focusedTree = GetProcessTree(focusedPid);
            foreach (var (pid, entry) in processes)
            {
                if (!entry.Bypass && !focusedTree.Contains(pid) && !exempted.Contains(pid)) ThrottleProcess(pid);
            }

            // Forget processes that have exited
            foreach (var pid in throttled.Keys)
            {
                if (!processes.ContainsKey(pid)) throttled.Remove(pid);
            }
        }

        public static void RestoreAll()
        {
            Log.Write($"Restore {throttled.Count} process(es)");
            focusedPid = 0;

            // Unrecorded children first, as undoing an inherited priority needs the record of the parent
            if (RefreshProcesses())
            {
                foreach (var (pid, entry) in processes)
                {
                    if (!entry.Bypass && !throttled.ContainsKey(pid)) RestoreProcess(pid);
                }
            }

            foreach (var pid in throttled.Keys)
            {
                RestoreProcess(pid);
            }
        }
    }
}
