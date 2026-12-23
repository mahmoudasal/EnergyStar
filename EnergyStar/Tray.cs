using EnergyStar.Interop;
using System.Buffers.Binary;

namespace EnergyStar
{
    // The tray icon and its menu
    internal static unsafe class Tray
    {
        public const uint Message = Shell.WM_APP + 1;

        private static IntPtr activeIcon;
        private static IntPtr inactiveIcon;

        public static void Create()
        {
            var size = Shell.GetSystemMetrics(Shell.SM_CXSMICON);
            activeIcon = LoadIcon("active.ico", size);
            inactiveIcon = LoadIcon("paused.ico", size);
            Add();
        }

        public static void Add()
        {
            // Fails while there is no taskbar, such as early at sign-in. TaskbarCreated follows then.
            var data = CreateIconData();
            if (Shell.NotifyIcon(Shell.NIM_ADD, in data)) Shell.NotifyIcon(Shell.NIM_SETVERSION, in data);
        }

        // Shows whether apps are being slowed down
        public static void Update()
        {
            var data = CreateIconData();
            Shell.NotifyIcon(Shell.NIM_MODIFY, in data);
        }

        public static bool Notify(string title, string text)
        {
            Log.Write($"{title}: {text}");
            var data = CreateIconData();
            data.uFlags |= Shell.NIF_INFO;
            data.dwInfoFlags = Shell.NIIF_INFO;
            title.CopyTo(new Span<char>(data.szInfoTitle, 63));
            text.CopyTo(new Span<char>(data.szInfo, 255));
            return Shell.NotifyIcon(Shell.NIM_MODIFY, in data);
        }

        public static void Remove()
        {
            var data = CreateIconData();
            Shell.NotifyIcon(Shell.NIM_DELETE, in data);
        }

        private static Shell.NOTIFYICONDATAW CreateIconData()
        {
            var data = new Shell.NOTIFYICONDATAW
            {
                cbSize = (uint)sizeof(Shell.NOTIFYICONDATAW),
                hWnd = MainWindow.Handle,
                uID = 1,
                uFlags = Shell.NIF_MESSAGE | Shell.NIF_ICON | Shell.NIF_TIP | Shell.NIF_SHOWTIP,
                uCallbackMessage = Message,
                hIcon = Controller.Throttling ? activeIcon : inactiveIcon,
                uVersion = Shell.NOTIFYICON_VERSION_4,
            };
            var tip = Controller.Paused ? "EnergyStar (paused)" : Controller.Throttling ? "EnergyStar" : "EnergyStar (waiting: plugged in)";
            tip.CopyTo(new Span<char>(data.szTip, 127));
            return data;
        }

        // Picks the image that fits best from an embedded .ico file
        public static IntPtr LoadIcon(string name, int wanted)
        {
            using var stream = typeof(Tray).Assembly.GetManifestResourceStream(name)!;
            var file = new byte[stream.Length];
            stream.ReadExactly(file);

            var best = 0;
            var bestSize = 0;
            var count = BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(4));
            for (var entry = 6; entry < 6 + count * 16; entry += 16)
            {
                int size = file[entry] == 0 ? 256 : file[entry];
                // The smallest one that is large enough, or else the largest
                var better = bestSize < wanted ? size > bestSize : size >= wanted && size < bestSize;
                if (better) (best, bestSize) = (entry, size);
            }

            var length = BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(best + 8));
            var offset = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(best + 12));
            fixed (byte* image = &file[offset])
            {
                return Shell.CreateIconFromResourceEx(image, length, true, 0x00030000, wanted, wanted, 0);
            }
        }

        public static void HandleMessage(IntPtr wParam, IntPtr lParam)
        {
            switch ((uint)(lParam & 0xFFFF))
            {
                case Shell.NIN_SELECT or Shell.NIN_KEYSELECT:
                    MainWindow.Show();
                    break;
                case Shell.WM_CONTEXTMENU:
                    // Signed, as displays to the left of or above the main one have negative coordinates
                    ShowMenu((short)(wParam & 0xFFFF), (short)((wParam >> 16) & 0xFFFF));
                    break;
            }
        }

        private static void ShowMenu(int x, int y)
        {
            var menu = Shell.CreatePopupMenu();
            Shell.AppendMenu(menu, Shell.MF_STRING, MainWindow.CommandShow, "&Open");
            Shell.SetMenuDefaultItem(menu, MainWindow.CommandShow, 0);
            Shell.AppendMenu(menu, Shell.MF_STRING, MainWindow.CommandPause, Controller.Paused ? "&Resume" : "&Pause");
            if (EnergyManager.FrozenAppCount > 0) Shell.AppendMenu(menu, Shell.MF_STRING, MainWindow.CommandWake, "&Wake frozen apps");
            Shell.AppendMenu(menu, Shell.MF_STRING | (Startup.IsEnabled ? Shell.MF_CHECKED : 0), MainWindow.CommandStartup, "&Start with Windows");
            Shell.AppendMenu(menu, Shell.MF_SEPARATOR, 0, null);
            Shell.AppendMenu(menu, Shell.MF_STRING, MainWindow.CommandExit, "E&xit");

            // Without being in the foreground, the menu would not close when clicking elsewhere
            Shell.SetForegroundWindow(MainWindow.Handle);
            Shell.TrackPopupMenuEx(menu, Shell.TPM_RIGHTBUTTON | Shell.TPM_BOTTOMALIGN, x, y, MainWindow.Handle, 0);
            Event.PostMessage(MainWindow.Handle, Shell.WM_NULL, 0, 0);
            Shell.DestroyMenu(menu);
        }
    }
}
