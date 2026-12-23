using System.Runtime.InteropServices;

namespace EnergyStar.Interop
{
    // Window, tray icon and menu functions
    internal static unsafe partial class Shell
    {
        public const uint WM_NULL = 0x0000;
        public const uint WM_GETTEXT = 0x000D;
        public const uint WM_QUERYENDSESSION = 0x0011;
        public const uint WM_ENDSESSION = 0x0016;
        public const uint WM_SETFONT = 0x0030;
        public const uint WM_SYSCOMMAND = 0x0112;
        public const uint WM_DPICHANGED = 0x02E0;
        public const uint BM_SETCHECK = 0x00F1;
        public const uint CB_ADDSTRING = 0x0143;
        public const uint CB_GETCURSEL = 0x0147;
        public const uint CB_SETCURSEL = 0x014E;
        public const uint EM_LIMITTEXT = 0x00C5;
        public const uint CB_RESETCONTENT = 0x014B;
        public const uint LB_ADDSTRING = 0x0180;
        public const uint LB_RESETCONTENT = 0x0184;
        public const uint LB_GETCURSEL = 0x0188;
        public const int CBN_SELCHANGE = 1;
        public const int CBN_DROPDOWN = 7;
        public const int EN_CHANGE = 0x0300;
        public const int IDCANCEL = 2;
        public const int SC_CLOSE = 0xF060;

        public const uint WS_TABSTOP = 0x00010000;
        public const uint WS_SYSMENU = 0x00080000;
        public const uint WS_VSCROLL = 0x00200000;
        public const uint WS_BORDER = 0x00800000;
        public const uint WS_CAPTION = 0x00C00000;
        public const uint WS_CLIPCHILDREN = 0x02000000;
        public const uint WS_VISIBLE = 0x10000000;
        public const uint WS_CHILD = 0x40000000;
        public const uint BS_CHECKBOX = 0x0002;
        public const uint LBS_NOINTEGRALHEIGHT = 0x0100;
        public const uint ES_NUMBER = 0x2000;
        public const uint CBS_DROPDOWN = 0x0002; // Can be typed in
        public const uint CBS_DROPDOWNLIST = 0x0003;
        public const uint CBS_AUTOHSCROLL = 0x0040;

        public const uint MB_OKCANCEL = 0x0001;
        public const uint MB_ICONWARNING = 0x0030;
        public const uint MB_DEFBUTTON2 = 0x0100;
        public const int IDOK = 1;

        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOZORDER = 0x0004;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const int SW_HIDE = 0;
        public const int SW_SHOWNORMAL = 1;
        public const int CW_USEDEFAULT = unchecked((int)0x80000000);
        public const int COLOR_BTNFACE = 15;
        public const int IDC_ARROW = 32512;
        public const int SM_CXICON = 11;

        public const uint WM_CONTEXTMENU = 0x007B;
        public const uint WM_COMMAND = 0x0111;
        public const uint WM_USER = 0x0400;
        public const uint WM_APP = 0x8000;
        public const uint NIN_SELECT = WM_USER + 0;
        public const uint NIN_KEYSELECT = WM_USER + 1;

        public const uint NIM_ADD = 0;
        public const uint NIM_MODIFY = 1;
        public const uint NIM_DELETE = 2;
        public const uint NIM_SETVERSION = 4;

        public const uint NIF_MESSAGE = 0x01;
        public const uint NIF_ICON = 0x02;
        public const uint NIF_TIP = 0x04;
        public const uint NIF_INFO = 0x10;
        public const uint NIF_SHOWTIP = 0x80;
        public const uint NIIF_INFO = 1;

        public const uint NOTIFYICON_VERSION_4 = 4;

        public const uint MF_STRING = 0x0000;
        public const uint MF_CHECKED = 0x0008;
        public const uint MF_SEPARATOR = 0x0800;

        public const uint TPM_RIGHTBUTTON = 0x0002;
        public const uint TPM_BOTTOMALIGN = 0x0020;

        public const int SM_CXSMICON = 49;
        public const uint MSGFLT_ALLOW = 1;

        [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleW")]
        public static partial IntPtr GetModuleHandle(IntPtr lpModuleName);

        [LibraryImport("user32.dll", EntryPoint = "RegisterClassExW", SetLastError = true)]
        public static partial ushort RegisterClassEx(in WNDCLASSEXW lpwcx);

        [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
        public static partial IntPtr CreateWindowEx(uint dwExStyle, string lpClassName, string lpWindowName, uint dwStyle,
            int x, int y, int nWidth, int nHeight, IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

        [LibraryImport("user32.dll", EntryPoint = "FindWindowW", StringMarshalling = StringMarshalling.Utf16)]
        public static partial IntPtr FindWindow(string lpClassName, string? lpWindowName);

        [LibraryImport("user32.dll", EntryPoint = "DefWindowProcW")]
        public static partial IntPtr DefWindowProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

        [LibraryImport("user32.dll", EntryPoint = "RegisterWindowMessageW", StringMarshalling = StringMarshalling.Utf16)]
        public static partial uint RegisterWindowMessage(string lpString);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool ChangeWindowMessageFilterEx(IntPtr hwnd, uint message, uint action, IntPtr pChangeFilterStruct);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool SetForegroundWindow(IntPtr hwnd);

        [LibraryImport("user32.dll")]
        public static partial int GetSystemMetrics(int nIndex);

        [LibraryImport("user32.dll")]
        public static partial IntPtr CreateIconFromResourceEx(byte* presbits, uint dwResSize,
            [MarshalAs(UnmanagedType.Bool)] bool fIcon, uint dwVer, int cxDesired, int cyDesired, uint flags);

        [LibraryImport("user32.dll")]
        public static partial IntPtr CreatePopupMenu();

        [LibraryImport("user32.dll", EntryPoint = "AppendMenuW", StringMarshalling = StringMarshalling.Utf16)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool AppendMenu(IntPtr hMenu, uint uFlags, nuint uIDNewItem, string? lpNewItem);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool TrackPopupMenuEx(IntPtr hMenu, uint uFlags, int x, int y, IntPtr hwnd, IntPtr lptpm);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool DestroyMenu(IntPtr hMenu);

        [LibraryImport("shell32.dll", EntryPoint = "Shell_NotifyIconW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool NotifyIcon(uint dwMessage, in NOTIFYICONDATAW lpData);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool SetMenuDefaultItem(IntPtr hMenu, uint uItem, uint fByPos);

        [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
        public static partial IntPtr SendMessage(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

        [LibraryImport("user32.dll", EntryPoint = "SendMessageW", StringMarshalling = StringMarshalling.Utf16)]
        public static partial IntPtr SendMessage(IntPtr hwnd, uint msg, IntPtr wParam, string lParam);

        [LibraryImport("user32.dll", EntryPoint = "SetWindowTextW", StringMarshalling = StringMarshalling.Utf16)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool SetWindowText(IntPtr hwnd, string lpString);

        // Returns 0 if the text is not a number
        [LibraryImport("user32.dll")]
        public static partial uint GetDlgItemInt(IntPtr hDlg, int nIDDlgItem, IntPtr lpTranslated, [MarshalAs(UnmanagedType.Bool)] bool bSigned);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool EnableWindow(IntPtr hwnd, [MarshalAs(UnmanagedType.Bool)] bool bEnable);

        // Returns more than 32 if it worked
        [LibraryImport("shell32.dll", EntryPoint = "ShellExecuteW", StringMarshalling = StringMarshalling.Utf16)]
        public static partial IntPtr ShellExecute(IntPtr hwnd, string lpOperation, string lpFile, string? lpParameters, string? lpDirectory, int nShowCmd);

        [LibraryImport("user32.dll", EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16)]
        public static partial int MessageBox(IntPtr hwnd, string lpText, string lpCaption, uint uType);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool ShowWindow(IntPtr hwnd, int nCmdShow);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool IsWindowVisible(IntPtr hwnd);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool MoveWindow(IntPtr hwnd, int x, int y, int nWidth, int nHeight, [MarshalAs(UnmanagedType.Bool)] bool bRepaint);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool SetWindowPos(IntPtr hwnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool AdjustWindowRectExForDpi(ref RECT lpRect, uint dwStyle, [MarshalAs(UnmanagedType.Bool)] bool bMenu, uint dwExStyle, uint dpi);

        [LibraryImport("user32.dll")]
        public static partial uint GetDpiForWindow(IntPtr hwnd);

        [LibraryImport("user32.dll", EntryPoint = "LoadCursorW")]
        public static partial IntPtr LoadCursor(IntPtr hInstance, IntPtr lpCursorName);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool AllowSetForegroundWindow(uint dwProcessId);

        [LibraryImport("gdi32.dll", EntryPoint = "CreateFontW", StringMarshalling = StringMarshalling.Utf16)]
        public static partial IntPtr CreateFont(int cHeight, int cWidth, int cEscapement, int cOrientation, int cWeight, uint bItalic,
            uint bUnderline, uint bStrikeOut, uint iCharSet, uint iOutPrecision, uint iClipPrecision, uint iQuality, uint iPitchAndFamily, string pszFaceName);

        [LibraryImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool DeleteObject(IntPtr ho);

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct WNDCLASSEXW
        {
            public uint cbSize;
            public uint style;
            public delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, IntPtr, IntPtr> lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public IntPtr hInstance;
            public IntPtr hIcon;
            public IntPtr hCursor;
            public IntPtr hbrBackground;
            public char* lpszMenuName;
            public char* lpszClassName;
            public IntPtr hIconSm;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct NOTIFYICONDATAW
        {
            public uint cbSize;
            public IntPtr hWnd;
            public uint uID;
            public uint uFlags;
            public uint uCallbackMessage;
            public IntPtr hIcon;
            public fixed char szTip[128];
            public uint dwState;
            public uint dwStateMask;
            public fixed char szInfo[256];
            public uint uVersion;
            public fixed char szInfoTitle[64];
            public uint dwInfoFlags;
            public Guid guidItem;
            public IntPtr hBalloonIcon;
        }
    }
}
