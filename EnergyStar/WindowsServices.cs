using EnergyStar.Interop;
using Microsoft.Win32.SafeHandles;
using System.IO.Enumeration;
using System.Runtime.InteropServices;

namespace EnergyStar
{
    // Slows down Windows services that only do background work. That needs administrator rights, so a second,
    // elevated EnergyStar does it. It sleeps until told what to do, and undoes everything once we are gone.
    internal static unsafe class WindowsServices
    {
        public const string Argument = "--slow-services";
        private const int SweepMs = 5 * 60 * 1000;

        // Only services that nothing on the screen waits for. Audio, network, input, security and the like are left out.
        private static readonly string[] services =
        [
            "WSearch", // Search index
            "SysMain",
            // Updates and downloads
            "BITS", "wuauserv", "UsoSvc", "DoSvc", "WaaSMedicSvc", "TrustedInstaller", "InstallService", "ClickToRunSvc",
            "edgeupdate*", "MicrosoftEdgeElevationService", "gupdate*", "GoogleUpdater*",
            // Diagnostics and telemetry
            "DiagTrack", "dmwappushservice", "DPS", "WdiServiceHost", "WdiSystemHost", "diagsvc", "PcaSvc", "WerSvc", "InventorySvc",
            "HPDiagsCap", "HPSysInfoCap", "HPAppHelperCap", "HpTouchpointAnalyticsService",
            // Other background work
            "MapsBroker", "TrkWks", "SSDPSRV", "fdPHost", "FDResPub", "defragsvc", "RetailDemo", "wisvc",
        ];

        // Workers of Windows that are not services themselves
        private static readonly HashSet<string> workers = new(StringComparer.OrdinalIgnoreCase)
        {
            "TiWorker.exe", "MoUsoCoreWorker.exe", "CompatTelRunner.exe", "SearchProtocolHost.exe", "SearchFilterHost.exe",
            "mscorsvw.exe", "ngen.exe", "ngentask.exe", "wsqmcons.exe", "cleanmgr.exe", "Defrag.exe",
        };

        // Set while services should be slow, and signaled after each change
        private static EventWaitHandle? slow, changed;
        private static bool helperStarted;

        public static int SlowedCount { get; set; }

        internal static bool IsBackgroundService(string name)
        {
            foreach (var pattern in services)
            {
                if (FileSystemName.MatchesSimpleExpression(pattern, name)) return true;
            }
            return false;
        }

        private static string EventName(int pid, string name) => $@"Local\EnergyStar-{pid}-{name}";

        public static void SetSlow(bool value)
        {
            if (!helperStarted && !value) return;

            slow ??= new EventWaitHandle(false, EventResetMode.ManualReset, EventName(Environment.ProcessId, "slow"));
            changed ??= new EventWaitHandle(false, EventResetMode.AutoReset, EventName(Environment.ProcessId, "changed"));
            if (value) slow.Set();
            else slow.Reset();
            changed.Set();

            if (!helperStarted) StartHelper();
        }

        private static void StartHelper()
        {
            helperStarted = true;
            // This waits until the user has answered the question for administrator rights
            var thread = new Thread(() =>
            {
                var arguments = $"{Argument} {Environment.ProcessId}";
                if (Shell.ShellExecute(MainWindow.Handle, "runas", Environment.ProcessPath!, arguments, null, Shell.SW_HIDE) <= 32)
                {
                    Event.PostMessage(MainWindow.Handle, Shell.WM_COMMAND, MainWindow.CommandServicesDeclined, 0);
                }
            })
            { IsBackground = true };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
        }

        // The user can turn the option on again to get another question
        public static void HelperDeclined() => helperStarted = false;

        // Runs in the elevated copy
        public static int RunHelper(string parent)
        {
            if (!int.TryParse(parent, out var pid)
                || !EventWaitHandle.TryOpenExisting(EventName(pid, "slow"), out var slow)
                || !EventWaitHandle.TryOpenExisting(EventName(pid, "changed"), out var changed)) return 1;

            var hParent = Win32Api.OpenProcess(Win32Api.ProcessAccessFlags.Synchronize, false, (uint)pid);
            if (hParent == IntPtr.Zero) return 1;

            using var exited = new ManualResetEvent(false) { SafeWaitHandle = new SafeWaitHandle(hParent, true) };
            EnergyManager.ThrottleSelf();
            EnableDebugPrivilege();

            WaitHandle[] handles = [exited, changed];
            while (true)
            {
                var active = slow.WaitOne(0);
                var count = active ? SlowDownServices() : EnergyManager.RestoreRecorded();
                Event.PostMessage(MainWindow.FindRunningInstance(), Shell.WM_COMMAND, (count << 16) | MainWindow.CommandServicesSlowed, 0);

                // Services come and go, such as those for updates
                if (WaitHandle.WaitAny(handles, active ? SweepMs : Timeout.Infinite) == 0) break;
            }

            EnergyManager.RestoreRecorded();
            return 0;
        }

        private static int SlowDownServices()
        {
            foreach (var (pid, names) in GetServiceProcesses())
            {
                // Several services can share a process. All of them have to be fine with it.
                if (names.All(IsBackgroundService)) EnergyManager.ThrottleProcess(pid);
            }

            foreach (var pid in GetWorkers()) EnergyManager.ThrottleProcess(pid);
            return EnergyManager.ForgetEnded();
        }

        private static List<uint> GetWorkers()
        {
            var found = new List<uint>();
            var snapshot = Win32Api.CreateToolhelp32Snapshot(Win32Api.TH32CS_SNAPPROCESS, 0);
            if (snapshot == Win32Api.INVALID_HANDLE_VALUE) return found;

            var entry = new Win32Api.PROCESSENTRY32W { dwSize = (uint)sizeof(Win32Api.PROCESSENTRY32W) };
            for (var more = Win32Api.Process32First(snapshot, &entry); more; more = Win32Api.Process32Next(snapshot, &entry))
            {
                if (Win32Api.ProcessIdToSessionId(entry.th32ProcessID, out uint session) && session == 0
                    && workers.Contains(MemoryMarshal.CreateReadOnlySpanFromNullTerminated(entry.szExeFile).ToString()))
                {
                    found.Add(entry.th32ProcessID);
                }
            }

            Win32Api.CloseHandle(snapshot);
            return found;
        }

        internal static Dictionary<uint, List<string>> GetServiceProcesses()
        {
            var processes = new Dictionary<uint, List<string>>();
            var manager = Services.OpenSCManager(null, null, Services.SC_MANAGER_CONNECT | Services.SC_MANAGER_ENUMERATE_SERVICE);
            if (manager == IntPtr.Zero) return processes;

            uint resume = 0;
            var buffer = new byte[256 * 1024]; // The most that the function accepts
            fixed (byte* pBuffer = buffer)
            {
                bool done;
                do
                {
                    done = Services.EnumServicesStatusEx(manager, 0, Services.SERVICE_WIN32, Services.SERVICE_ACTIVE,
                        pBuffer, (uint)buffer.Length, out _, out uint count, ref resume, null);
                    var entries = (Services.ENUM_SERVICE_STATUS_PROCESSW*)pBuffer;
                    for (var i = 0; i < count; i++)
                    {
                        var pid = entries[i].dwProcessId;
                        if (pid == 0) continue;

                        if (!processes.TryGetValue(pid, out var names)) processes[pid] = names = [];
                        names.Add(new string(entries[i].lpServiceName));
                    }
                    if (count == 0) break;
                }
                while (!done);
            }

            Services.CloseServiceHandle(manager);
            return processes;
        }

        // Administrators have this right, but it is off by default. Processes of the system need it.
        private static void EnableDebugPrivilege()
        {
            if (!Win32Api.OpenProcessToken(Win32Api.GetCurrentProcess(), Win32Api.TOKEN_ADJUST_PRIVILEGES, out var token)) return;

            var privileges = new Win32Api.TOKEN_PRIVILEGES { PrivilegeCount = 1, Attributes = Win32Api.SE_PRIVILEGE_ENABLED };
            if (Win32Api.LookupPrivilegeValue(null, "SeDebugPrivilege", out privileges.Luid))
            {
                Win32Api.AdjustTokenPrivileges(token, false, in privileges, 0, 0, 0);
            }
            Win32Api.CloseHandle(token);
        }
    }
}
