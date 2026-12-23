using System.Runtime.InteropServices;

namespace EnergyStar.Interop
{
    internal static unsafe partial class Win32Api
    {
        public const uint TH32CS_SNAPPROCESS = 0x00000002;
        public static readonly IntPtr INVALID_HANDLE_VALUE = -1;

        [LibraryImport("user32.dll")]
        public static partial IntPtr GetForegroundWindow();

        [LibraryImport("user32.dll")]
        public static partial uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool EnumChildWindows(IntPtr hwnd, delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int> callback, IntPtr lParam);

        [LibraryImport("kernel32.dll")]
        public static partial IntPtr GetCurrentProcess();

        [LibraryImport("kernel32.dll")]
        public static partial IntPtr OpenProcess(ProcessAccessFlags processAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, uint processId);

        [LibraryImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool CloseHandle(IntPtr hObject);

        [LibraryImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool QueryFullProcessImageName(IntPtr hProcess, uint dwFlags, char* lpExeName, ref uint lpdwSize);

        [LibraryImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool SetProcessInformation(IntPtr hProcess,
            PROCESS_INFORMATION_CLASS ProcessInformationClass, in PROCESS_POWER_THROTTLING_STATE ProcessInformation, uint ProcessInformationSize);

        [LibraryImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool GetProcessInformation(IntPtr hProcess,
            PROCESS_INFORMATION_CLASS ProcessInformationClass, ref PROCESS_POWER_THROTTLING_STATE ProcessInformation, uint ProcessInformationSize);

        [LibraryImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool GetProcessTimes(IntPtr hProcess, out long creationTime, out long exitTime, out long kernelTime, out long userTime);

        // Returns 0 on failure
        [LibraryImport("kernel32.dll")]
        public static partial PriorityClass GetPriorityClass(IntPtr handle);

        [LibraryImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool SetPriorityClass(IntPtr handle, PriorityClass priorityClass);

        [LibraryImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool ProcessIdToSessionId(uint dwProcessId, out uint pSessionId);

        [LibraryImport("kernel32.dll")]
        public static partial IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

        [LibraryImport("kernel32.dll", EntryPoint = "Process32FirstW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool Process32First(IntPtr hSnapshot, PROCESSENTRY32W* lppe);

        [LibraryImport("kernel32.dll", EntryPoint = "Process32NextW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool Process32Next(IntPtr hSnapshot, PROCESSENTRY32W* lppe);

        [LibraryImport("user32.dll")]
        public static partial IntPtr GetClipboardOwner();

        // Returns 0 if it is not a ghost window
        [LibraryImport("user32.dll")]
        public static partial IntPtr HungWindowFromGhostWindow(IntPtr hwndGhost);

        public const uint PROCESS_STATE_ALL_ACCESS = 0x000F0001;
        public const int ProcessStateChangeSuspend = 0;

        // Undocumented, since Windows 11. The process resumes when the last handle to the state change is closed.
        [LibraryImport("ntdll.dll")]
        public static partial int NtCreateProcessStateChange(out IntPtr ProcessStateChangeHandle, uint DesiredAccess,
            IntPtr ObjectAttributes, IntPtr ProcessHandle, ulong Reserved);

        [LibraryImport("ntdll.dll")]
        public static partial int NtChangeProcessState(IntPtr ProcessStateChangeHandle, IntPtr ProcessHandle, int StateChangeType,
            IntPtr ExtendedInformation, nuint ExtendedInformationLength, ulong Reserved);

        public const uint TOKEN_ADJUST_PRIVILEGES = 0x0020;
        public const uint SE_PRIVILEGE_ENABLED = 2;

        [LibraryImport("advapi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool OpenProcessToken(IntPtr ProcessHandle, uint DesiredAccess, out IntPtr TokenHandle);

        [LibraryImport("advapi32.dll", EntryPoint = "LookupPrivilegeValueW", StringMarshalling = StringMarshalling.Utf16)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool LookupPrivilegeValue(string? lpSystemName, string lpName, out LUID lpLuid);

        [LibraryImport("advapi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool AdjustTokenPrivileges(IntPtr TokenHandle, [MarshalAs(UnmanagedType.Bool)] bool DisableAllPrivileges,
            in TOKEN_PRIVILEGES NewState, uint BufferLength, IntPtr PreviousState, IntPtr ReturnLength);

        [StructLayout(LayoutKind.Sequential)]
        public struct LUID
        {
            public uint LowPart;
            public int HighPart;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct TOKEN_PRIVILEGES
        {
            public uint PrivilegeCount;
            public LUID Luid;
            public uint Attributes;
        }

        // Applications with a higher level, up to 0x3FF, are told earlier that the session ends
        [LibraryImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool SetProcessShutdownParameters(uint dwLevel, uint dwFlags);

        [Flags]
        public enum ProcessAccessFlags : uint
        {
            SuspendResume = 0x00000800,
            Synchronize = 0x00100000,
            SetInformation = 0x00000200,
            QueryLimitedInformation = 0x00001000,
        }

        public enum PROCESS_INFORMATION_CLASS
        {
            ProcessPowerThrottling = 4,
        }

        [Flags]
        public enum ProcessorPowerThrottlingFlags : uint
        {
            None = 0x0,
            PROCESS_POWER_THROTTLING_EXECUTION_SPEED = 0x1,
            // Windows 11 and later: timeBeginPeriod requests from the process are not honored
            PROCESS_POWER_THROTTLING_IGNORE_TIMER_RESOLUTION = 0x4,
        }

        public enum PriorityClass : uint
        {
            NORMAL_PRIORITY_CLASS = 0x20,
            IDLE_PRIORITY_CLASS = 0x40,
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct PROCESS_POWER_THROTTLING_STATE
        {
            public const uint PROCESS_POWER_THROTTLING_CURRENT_VERSION = 1;

            public uint Version;
            public ProcessorPowerThrottlingFlags ControlMask;
            public ProcessorPowerThrottlingFlags StateMask;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct PROCESSENTRY32W
        {
            public uint dwSize;
            public uint cntUsage;
            public uint th32ProcessID;
            public nuint th32DefaultHeapID;
            public uint th32ModuleID;
            public uint cntThreads;
            public uint th32ParentProcessID;
            public int pcPriClassBase;
            public uint dwFlags;
            public fixed char szExeFile[260];
        }
    }
}
