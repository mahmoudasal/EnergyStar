using Microsoft.Win32;
using System.Security;

namespace EnergyStar
{
    // User settings, stored in the registry of the current user
    internal static class Settings
    {
        // Not constant, so that tests do not have to touch the real settings
        internal static string Key = @"Software\EnergyStar";

        public static bool OnlyOnBattery { get; private set; } = true;
        public static bool TurboOffOnBattery { get; private set; } = true;

        public static bool SlowServices { get; private set; } // Needs administrator rights, so off by default

        public static CarePlan CarePlan { get; private set; } = CarePlan.Off;
        public static int CustomPlugInAt { get; private set; } = 30;
        public static int CustomUnplugAt { get; private set; } = 80;

        public static AppList NeverSlowDown { get; } = new(nameof(NeverSlowDown));
        public static AppList AlwaysSlowDown { get; } = new(nameof(AlwaysSlowDown));
        public static AppList FreezeOnBattery { get; } = new(nameof(FreezeOnBattery));

        public static void Load()
        {
            Try(() =>
            {
                using var key = Registry.CurrentUser.OpenSubKey(Key);
                if (key == null) return;

                OnlyOnBattery = key.GetValue(nameof(OnlyOnBattery)) is not 0;
                TurboOffOnBattery = key.GetValue(nameof(TurboOffOnBattery)) is not 0;
                SlowServices = key.GetValue(nameof(SlowServices)) is 1;
                if (key.GetValue(nameof(CarePlan)) is int plan && Enum.IsDefined((CarePlan)plan)) CarePlan = (CarePlan)plan;
                if (key.GetValue(nameof(CustomPlugInAt)) is int plugInAt && key.GetValue(nameof(CustomUnplugAt)) is int unplugAt
                    && BatteryCare.IsValid(plugInAt, unplugAt))
                {
                    (CustomPlugInAt, CustomUnplugAt) = (plugInAt, unplugAt);
                }
                NeverSlowDown.Load(key.GetValue(nameof(NeverSlowDown)));
                AlwaysSlowDown.Load(key.GetValue(nameof(AlwaysSlowDown)));
                FreezeOnBattery.Load(key.GetValue(nameof(FreezeOnBattery)));
            });
        }

        public static void ToggleOnlyOnBattery()
        {
            OnlyOnBattery = !OnlyOnBattery;
            Save(nameof(OnlyOnBattery), OnlyOnBattery ? 1 : 0);
        }

        public static void ToggleTurboOffOnBattery()
        {
            TurboOffOnBattery = !TurboOffOnBattery;
            Save(nameof(TurboOffOnBattery), TurboOffOnBattery ? 1 : 0);
        }

        public static void ToggleSlowServices()
        {
            SlowServices = !SlowServices;
            Save(nameof(SlowServices), SlowServices ? 1 : 0);
        }

        public static void SetCarePlan(CarePlan plan)
        {
            CarePlan = plan;
            Save(nameof(CarePlan), (int)plan);
        }

        public static void SetCustomLevels(int plugInAt, int unplugAt)
        {
            (CustomPlugInAt, CustomUnplugAt) = (plugInAt, unplugAt);
            Save(nameof(CustomPlugInAt), plugInAt);
            Save(nameof(CustomUnplugAt), unplugAt);
        }


        public static object? Read(string name)
        {
            object? value = null;
            Try(() =>
            {
                using var key = Registry.CurrentUser.OpenSubKey(Key);
                value = key?.GetValue(name);
            });
            return value;
        }

        public static bool Save(string name, object value) => Try(() =>
        {
            using var key = Registry.CurrentUser.CreateSubKey(Key);
            key.SetValue(name, value);
        });

        public static bool Delete(string name) => Try(() =>
        {
            using var key = Registry.CurrentUser.OpenSubKey(Key, writable: true);
            key?.DeleteValue(name, throwOnMissingValue: false);
        });

        public static bool Try(Action action)
        {
            try
            {
                action();
                return true;
            }
            catch (Exception e) when (e is UnauthorizedAccessException or SecurityException or IOException)
            {
                Log.Write($"Could not access the registry: {e.Message}");
                return false;
            }
        }
    }
}
