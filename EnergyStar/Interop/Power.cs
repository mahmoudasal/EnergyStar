using System.Runtime.InteropServices;

namespace EnergyStar.Interop
{
    internal static unsafe partial class Power
    {
        public const uint WM_POWERBROADCAST = 0x0218;
        public const int PBT_POWERSETTINGCHANGE = 0x8013;
        public const int SystemBatteryState = 5;

        public static readonly Guid PowerSource = new("5d3e9a59-e9d5-4b00-a6bd-ff34ff516548");
        public static readonly Guid BatteryPercent = new("a7ad8041-b45a-4cae-87a3-eecbb468a9e1");
        public static readonly Guid ProcessorSettings = new("54533251-82be-4824-96c1-47b60b740d00");
        public static readonly Guid ProcessorMaximum = new("bc5038f7-23e0-4960-96da-33abaf5935ec");

        [LibraryImport("user32.dll", SetLastError = true)]
        public static partial IntPtr RegisterPowerSettingNotification(IntPtr hRecipient, in Guid PowerSettingGuid, uint Flags);

        [LibraryImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

        [LibraryImport("powrprof.dll")]
        public static partial int CallNtPowerInformation(int InformationLevel, IntPtr InputBuffer, uint InputBufferLength, void* OutputBuffer, uint OutputBufferLength);

        [LibraryImport("powrprof.dll")]
        public static partial uint PowerGetActiveScheme(IntPtr UserRootPowerKey, out Guid* ActivePolicyGuid);

        [LibraryImport("powrprof.dll")]
        public static partial uint PowerSetActiveScheme(IntPtr UserRootPowerKey, in Guid SchemeGuid);

        [LibraryImport("powrprof.dll")]
        public static partial uint PowerReadDCValueIndex(IntPtr RootPowerKey, in Guid SchemeGuid, in Guid SubGroup, in Guid Setting, out uint Value);

        [LibraryImport("powrprof.dll")]
        public static partial uint PowerWriteDCValueIndex(IntPtr RootPowerKey, in Guid SchemeGuid, in Guid SubGroup, in Guid Setting, uint Value);

        [LibraryImport("kernel32.dll")]
        public static partial IntPtr LocalFree(IntPtr hMem);

        [StructLayout(LayoutKind.Sequential)]
        public struct POWERBROADCAST_SETTING
        {
            public Guid PowerSetting;
            public uint DataLength;
            public uint Data; // For the power source: 0 plugged in, 1 battery, 2 UPS
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SYSTEM_POWER_STATUS
        {
            public byte ACLineStatus;
            public byte BatteryFlag;
            public byte BatteryLifePercent;
            public byte SystemStatusFlag;
            public uint BatteryLifeTime;
            public uint BatteryFullLifeTime;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SYSTEM_BATTERY_STATE
        {
            public byte AcOnLine;
            public byte BatteryPresent;
            public byte Charging;
            public byte Discharging;
            public fixed byte Spare1[3];
            public byte Tag;
            public uint MaxCapacity;
            public uint RemainingCapacity;
            public int Rate;
            public uint EstimatedTime;
            public uint DefaultAlert1;
            public uint DefaultAlert2;
        }
    }
}
