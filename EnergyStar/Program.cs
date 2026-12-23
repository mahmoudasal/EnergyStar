using EnergyStar.Interop;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace EnergyStar
{
    internal static unsafe class Program
    {
        private static readonly ManualResetEventSlim restored = new();

        // Ctrl+C, or the console window being closed. Runs on its own thread.
        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
        private static int ConsoleCtrlHandler(uint ctrlType)
        {
            Event.PostMessage(MainWindow.Handle, Event.WM_CLOSE, 0, 0);
            // Windows ends the process once this returns, or after 5 seconds
            restored.Wait(4000);
            return 1;
        }

        static int Main(string[] args)
        {
            // Well, this program only works for Windows Version starting with Cobalt...
            // Nickel or higher will be better, but at least it works in Cobalt
            //
            // In .NET 5.0 and later, System.Environment.OSVersion always returns the actual OS version.
            if (Environment.OSVersion.Version.Build < 22000)
            {
                Console.WriteLine("E: You are too poor to use this program.");
                Console.WriteLine("E: Please upgrade to Windows 11 22H2 for best result, and consider ThinkPad Z13 as your next laptop.");
                // ERROR_CALL_NOT_IMPLEMENTED
                Environment.Exit(120);
            }

            // The elevated copy that slows down services for the running instance
            if (args is [WindowsServices.Argument, var parent]) return WindowsServices.RunHelper(parent);

            var runningInstance = MainWindow.FindRunningInstance();
            // The elevated copy that the running instance has started
            if (args is [WorkServices.Argument, "start" or "stop", .. var services])
            {
                var failed = WorkServices.Run(args[1] == "start", services);
                if (runningInstance != IntPtr.Zero)
                {
                    Event.PostMessage(runningInstance, Shell.WM_COMMAND, (failed << 16) | MainWindow.CommandServicesDone, 0);
                }
                return failed;
            }

            if (args is ["--stop"])
            {
                if (runningInstance == IntPtr.Zero)
                {
                    Console.WriteLine("EnergyStar is not running.");
                    return 0;
                }

                if (Event.PostMessage(runningInstance, Event.WM_CLOSE, 0, 0)) return 0;

                Console.WriteLine("E: Could not stop EnergyStar. If it runs as administrator, stop it as administrator too.");
                return 1;
            }

            // A second instance would take the throttling of the first for the original settings
            if (runningInstance != IntPtr.Zero)
            {
                Console.WriteLine("EnergyStar is already running. Use --stop to stop it.");
                Win32Api.GetWindowThreadProcessId(runningInstance, out uint runningPid);
                Shell.AllowSetForegroundWindow(runningPid);
                Event.PostMessage(runningInstance, Shell.WM_COMMAND, MainWindow.CommandShow, 0);
                return 1;
            }

            // Frozen apps have to wake up before Windows asks them to close
            Win32Api.SetProcessShutdownParameters(0x3FF, 0);
            EnergyManager.ThrottleSelf();
            Settings.Load();
            MainWindow.Create();
            Tray.Create();
            Controller.Start();
            Event.SetConsoleCtrlHandler(&ConsoleCtrlHandler, true);
            if (args is not [Startup.TrayArgument]) MainWindow.Show();

            // The thread sleeps in GetMessage until a foreground change, a timer or something the user does
            while (Event.GetMessage(out Win32WindowForegroundMessage msg, IntPtr.Zero, 0, 0) > 0)
            {
                if (Shell.IsWindowVisible(MainWindow.Handle) && Event.IsDialogMessage(MainWindow.Handle, in msg)) continue;

                Event.TranslateMessage(in msg);
                Event.DispatchMessage(in msg);
            }

            Tray.Remove();
            Controller.Stop();
            restored.Set();
            return 0;
        }
    }
}
