using EnergyStar.Interop;
using Microsoft.Win32;
using System.IO.Enumeration;

namespace EnergyStar
{
    // Stops services that are only needed for certain work, and starts them again. That needs administrator
    // rights, so a second, elevated EnergyStar does it and then exits.
    internal static unsafe class WorkServices
    {
        public const string Argument = "--services";
        private const string Stopped = "StoppedServices";
        private const int TimeoutMs = 30000;

        // The elevated copy accepts nothing else, so that no other program can use it to stop, say, the antivirus.
        // In the order to stop them: users of the database go before the database.
        private static readonly string[] known =
        [
            "ewserver",
            "RemoteSolverDispatcher",
            "SWVisualize*.Queue.Server",
            "SolidWorks Flexnet Server",
            "SQLTELEMETRY$TEW_SQLEXPRESS",
            "MSSQL$TEW_SQLEXPRESS",
            "SQLBrowser",
            "SQLWriter",
            "GameLoopService",
        ];

        private static string[]? installed;

        private static string[] Installed => installed ??= FindInstalled();

        public static string[] Running => Installed.Where(name => GetState(name) == Services.SERVICE_RUNNING).ToArray();

        // Those that we have stopped and that are still not running
        public static string[] ToStart => Settings.Read(Stopped) is string[] names
            ? names.Where(name => IsKnown(name) && GetState(name) == Services.SERVICE_STOPPED).ToArray()
            : [];

        internal static bool IsKnown(string name) => Order(name) >= 0;

        private static int Order(string name) => Array.FindIndex(known, pattern => FileSystemName.MatchesSimpleExpression(pattern, name));

        private static string[] FindInstalled()
        {
            string[] names = [];
            Settings.Try(() =>
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services");
                names = key?.GetSubKeyNames().Where(IsKnown).OrderBy(Order).ToArray() ?? [];
            });
            return names;
        }

        // Asks for administrator rights. The elevated copy reports back with CommandServicesDone.
        public static bool Request(bool start)
        {
            var names = start ? ToStart : Running;
            if (names.Length == 0) return false;

            // Recorded first, so that they can always be started again. Windows also starts them when it restarts.
            if (!start && !Settings.Save(Stopped, names.Union(ToStart).ToArray())) return false;

            var arguments = $"{Argument} {(start ? "start" : "stop")} " + string.Join(' ', names.Select(name => $"\"{name}\""));
            return Shell.ShellExecute(MainWindow.Handle, "runas", Environment.ProcessPath!, arguments, null, Shell.SW_HIDE) > 32;
        }

        // Runs in the elevated copy. Returns how many services failed.
        public static int Run(bool start, IEnumerable<string> names)
        {
            var failed = 0;
            foreach (var name in start ? names.OrderByDescending(Order) : names.OrderBy(Order))
            {
                if (!IsKnown(name) || !Change(name, start)) failed++;
            }
            return failed;
        }

        private static uint GetState(string name) => WithService(name, Services.SERVICE_QUERY_STATUS, GetState);

        private static uint GetState(IntPtr service) =>
            Services.QueryServiceStatus(service, out var status) ? status.dwCurrentState : 0;

        private static bool Change(string name, bool start) => WithService(name,
            Services.SERVICE_QUERY_STATUS | (start ? Services.SERVICE_START : Services.SERVICE_STOP), service =>
            {
                var wanted = start ? Services.SERVICE_RUNNING : Services.SERVICE_STOPPED;
                if (GetState(service) == wanted) return true;

                var accepted = start
                    ? Services.StartService(service, 0, 0)
                    : Services.ControlService(service, Services.SERVICE_CONTROL_STOP, out _);
                if (!accepted) return false;

                for (var waited = 0; waited < TimeoutMs; waited += 200)
                {
                    if (GetState(service) == wanted) return true;
                    Thread.Sleep(200);
                }
                return false;
            });

        private static T? WithService<T>(string name, uint access, Func<IntPtr, T> action)
        {
            var manager = Services.OpenSCManager(null, null, Services.SC_MANAGER_CONNECT);
            if (manager == IntPtr.Zero) return default;

            var service = Services.OpenService(manager, name, access);
            var result = service == IntPtr.Zero ? default : action(service);
            if (service != IntPtr.Zero) Services.CloseServiceHandle(service);
            Services.CloseServiceHandle(manager);
            return result;
        }
    }
}
