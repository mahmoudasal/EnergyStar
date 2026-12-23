using EnergyStar.Interop;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace EnergyStar
{
    internal static unsafe class Program
    {
        private const uint HouseKeepingIntervalMs = 5 * 60 * 1000;
        private const uint HouseKeepingToleranceMs = 60 * 1000;

        private static IntPtr messageWindow;
        private static readonly ManualResetEventSlim restored = new();

        // Ctrl+C, or the console window being closed. Runs on its own thread.
        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
        private static int ConsoleCtrlHandler(uint ctrlType)
        {
            Event.PostMessage(messageWindow, Event.WM_CLOSE, 0, 0);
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

            var runningInstance = Event.FindMessageWindow();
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
                return 1;
            }

            messageWindow = Event.CreateMessageWindow();
            if (messageWindow == IntPtr.Zero) throw new Win32Exception();
            Event.SetConsoleCtrlHandler(&ConsoleCtrlHandler, true);

            EnergyManager.ThrottleSelf();
            HookManager.SubscribeToWindowEvents();

            // Learn the current foreground app first, so that the initial sweep leaves it alone
            EnergyManager.HandleForegroundEvent(Win32Api.GetForegroundWindow());
            EnergyManager.ThrottleAllUserBackgroundProcesses();

            if (Event.SetCoalescableTimer(IntPtr.Zero, 0, HouseKeepingIntervalMs, IntPtr.Zero, HouseKeepingToleranceMs) == 0)
            {
                throw new Win32Exception();
            }

            // The thread sleeps in GetMessage until a foreground change or the house keeping timer
            while (Event.GetMessage(out Win32WindowForegroundMessage msg, IntPtr.Zero, 0, 0) > 0)
            {
                if (msg.Hwnd == messageWindow && msg.Message == Event.WM_CLOSE) break;

                if (msg.Hwnd == IntPtr.Zero && msg.Message == Event.WM_TIMER)
                {
                    EnergyManager.ThrottleAllUserBackgroundProcesses();
                }
                else
                {
                    Event.DispatchMessage(in msg);
                }
            }

            HookManager.UnsubscribeWindowEvents();
            EnergyManager.RestoreAll();
            restored.Set();
            return 0;
        }
    }
}
