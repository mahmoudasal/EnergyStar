using EnergyStar.Interop;
using System.ComponentModel;

namespace EnergyStar
{
    // Decides when to throttle, from the power source, the settings and whether the user has paused
    internal static class Controller
    {
        private const uint MinuteMs = 60 * 1000;

        public static bool Paused { get; private set; }
        public static bool OnBattery { get; private set; }
        // Charge level, or null without a battery
        public static int? Percent { get; private set; }
        public static bool Throttling { get; private set; }
        public static bool TurboFailed { get; private set; }

        public static string Status =>
            Paused ? "Paused" :
            !Throttling ? "Waiting: plugged in, nothing is slowed down" :
            (OnBattery ? "Active on battery" : "Active") + $": {EnergyManager.ThrottledCount} background processes slowed down";

        public static void Start()
        {
            Turbo.Restore(); // In case the previous run was killed
            if (Power.GetSystemPowerStatus(out var status))
            {
                OnBattery = status.ACLineStatus == 0;
                Percent = status.BatteryLifePercent <= 100 ? status.BatteryLifePercent : null;
            }
            Update();
            CheckReminders();
        }

        public static void SetPaused(bool paused)
        {
            Paused = paused;
            Update();
        }

        public static void SetPowerSource(bool onBattery)
        {
            if (OnBattery == onBattery) return;

            Log.Write(onBattery ? "On battery" : "Plugged in");
            OnBattery = onBattery;
            Update();
            CheckReminders();
        }

        public static void SetPercent(int percent)
        {
            // Without a battery, Windows reports a level as well
            if (Percent == null) return;

            Percent = percent;
            CheckReminders();
            MainWindow.Refresh();
        }

        public static void CheckReminders()
        {
            if (Percent is int percent && BatteryCare.Check(percent, OnBattery) is var (title, text)) Tray.Notify(title, text);
        }

        // Undoes everything
        public static void Stop()
        {
            StopThrottling();
            Turbo.Restore();
        }

        public static void Update()
        {
            if (!Paused && (OnBattery || !Settings.OnlyOnBattery)) StartThrottling();
            else StopThrottling();

            TurboFailed = false;
            if (!Paused && OnBattery && Settings.TurboOffOnBattery) TurboFailed = !Turbo.Disable();
            else Turbo.Restore();

            BatteryMeter.StartInterval(Environment.TickCount64, BatteryMeter.ReadEnergy());
            // Starts a new minute, so that a sample never belongs to the previous state
            if (OnBattery) Event.SetCoalescableTimer(MainWindow.Handle, MainWindow.BatteryTimer, MinuteMs, 0, MinuteMs / 6);
            else Event.KillTimer(MainWindow.Handle, MainWindow.BatteryTimer);

            Tray.Update();
            MainWindow.Refresh();
        }

        private static void StartThrottling()
        {
            if (Throttling) return;

            Throttling = true;
            HookManager.SubscribeToWindowEvents();

            // Learn the current foreground app first, so that the initial sweep leaves it alone
            EnergyManager.HandleForegroundEvent(Win32Api.GetForegroundWindow());
            EnergyManager.ThrottleAllUserBackgroundProcesses();

            if (Event.SetCoalescableTimer(MainWindow.Handle, MainWindow.HouseKeepingTimer, 5 * MinuteMs, 0, MinuteMs) == 0)
            {
                throw new Win32Exception();
            }
        }

        private static void StopThrottling()
        {
            if (!Throttling) return;

            Throttling = false;
            Event.KillTimer(MainWindow.Handle, MainWindow.HouseKeepingTimer);
            HookManager.UnsubscribeWindowEvents();
            EnergyManager.RestoreAll();
        }
    }
}
