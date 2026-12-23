using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace EnergyStar.Interop
{
    internal static unsafe partial class HookManager
    {
        private const uint WINEVENT_OUTOFCONTEXT = 0;
        private const uint WINEVENT_SKIPOWNPROCESS = 2;

        private const uint EVENT_SYSTEM_FOREGROUND = 3;

        private static IntPtr windowEventHook;

        public static void SubscribeToWindowEvents()
        {
            if (windowEventHook == IntPtr.Zero)
            {
                windowEventHook = SetWinEventHook(
                    EVENT_SYSTEM_FOREGROUND, // eventMin
                    EVENT_SYSTEM_FOREGROUND, // eventMax
                    IntPtr.Zero,             // hmodWinEventProc
                    &WindowEventCallback,    // lpfnWinEventProc
                    0,                       // idProcess
                    0,                       // idThread
                    WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);

                if (windowEventHook == IntPtr.Zero)
                {
                    throw new Win32Exception("Failed to subscribe to foreground window events.");
                }
            }
        }

        public static void UnsubscribeWindowEvents()
        {
            if (windowEventHook != IntPtr.Zero)
            {
                UnhookWinEvent(windowEventHook);
                windowEventHook = IntPtr.Zero;
            }
        }

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
        private static void WindowEventCallback(IntPtr hWinEventHook, uint eventType,
            IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            EnergyManager.HandleForegroundEvent(hwnd);
        }

        [LibraryImport("user32.dll")]
        private static partial IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmodWinEventProc,
            delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, int, int, uint, uint, void> lpfnWinEventProc,
            uint idProcess, uint idThread, uint dwflags);

        [LibraryImport("user32.dll")]
        private static partial int UnhookWinEvent(IntPtr hWinEventHook);
    }
}
