using System.Runtime.InteropServices;

namespace EnergyStar.Interop
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct Win32WindowForegroundMessage
    {
        public IntPtr Hwnd;
        public uint Message;
        public IntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public int PointX;
        public int PointY;
    }

    internal static unsafe partial class Event
    {
        public const uint WM_CLOSE = 0x0010;
        public const uint WM_TIMER = 0x0113;

        // Message-only windows are invisible and do not get broadcasts, so they cause no wakeups
        private static readonly IntPtr HWND_MESSAGE = -3;
        private const string WindowClass = "STATIC";
        private const string WindowName = "EnergyStar.MessageWindow";

        public static IntPtr CreateMessageWindow() =>
            CreateWindowEx(0, WindowClass, WindowName, 0, 0, 0, 0, 0, HWND_MESSAGE, 0, 0, 0);

        public static IntPtr FindMessageWindow() => FindWindowEx(HWND_MESSAGE, 0, WindowClass, WindowName);

        [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
        private static partial IntPtr CreateWindowEx(uint dwExStyle, string lpClassName, string lpWindowName, uint dwStyle,
            int x, int y, int nWidth, int nHeight, IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

        [LibraryImport("user32.dll", EntryPoint = "FindWindowExW", StringMarshalling = StringMarshalling.Utf16)]
        private static partial IntPtr FindWindowEx(IntPtr hWndParent, IntPtr hWndChildAfter, string lpszClass, string lpszWindow);

        [LibraryImport("user32.dll", EntryPoint = "PostMessageW", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool PostMessage(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

        [LibraryImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool SetConsoleCtrlHandler(delegate* unmanaged[Stdcall]<uint, int> handler, [MarshalAs(UnmanagedType.Bool)] bool add);

        // Returns 0 on WM_QUIT and -1 on failure, so this must not be marshalled as a bool
        [LibraryImport("user32.dll", EntryPoint = "GetMessageW", SetLastError = true)]
        public static partial int GetMessage(out Win32WindowForegroundMessage lpMsg, IntPtr hwnd, uint wMsgFilterMin, uint wMsgFilterMax);

        [LibraryImport("user32.dll", EntryPoint = "DispatchMessageW")]
        public static partial IntPtr DispatchMessage(in Win32WindowForegroundMessage lpMsg);

        // The tolerance lets Windows batch this wakeup with others instead of waking an idle CPU for it
        [LibraryImport("user32.dll", SetLastError = true)]
        public static partial nuint SetCoalescableTimer(IntPtr hwnd, nuint nIDEvent, uint uElapse, IntPtr lpTimerFunc, uint uToleranceDelay);
    }
}
