namespace EnergyStar
{
    internal enum CarePlan
    {
        Off,
        PluggedIn,
        Balanced,
        Travel,
        Custom,
    }

    // Reminders to plug in and unplug. Windows has no function to control charging itself: only the firmware can.
    internal static class BatteryCare
    {
        private readonly record struct PlanInfo(string Name, int PlugInAt, int UnplugAt, string Description);

        // Same order as CarePlan. A level of 0 means no reminder.
        private static readonly PlanInfo[] plans =
        [
            new("Off", 0, 0, "No reminders."),
            new("Mostly plugged in", 0, 0, "No reminders. Best with the charge limit of your computer turned on: see the guide."),
            new("Balanced", 30, 80, "For daily use on battery. Avoids both a full and an empty battery, which cause the most wear."),
            new("Travel", 20, 0, "Charge fully for the longest time away from a socket. Switch back afterwards."),
            new("Custom", 0, 0, "Your own levels, from 5 to 100. Leave one empty for no reminder."),
        ];

        // Each is shown once, until the power source changes
        private static bool remindedToPlugIn;
        private static bool remindedToUnplug;

        public static IEnumerable<string> PlanNames => plans.Select(plan => plan.Name);
        public static string Description => plans[(int)Settings.CarePlan].Description;
        public static int PlugInAt => Settings.CarePlan == CarePlan.Custom ? Settings.CustomPlugInAt : plans[(int)Settings.CarePlan].PlugInAt;
        public static int UnplugAt => Settings.CarePlan == CarePlan.Custom ? Settings.CustomUnplugAt : plans[(int)Settings.CarePlan].UnplugAt;

        public static bool IsValid(int plugInAt, int unplugAt) =>
            plugInAt is 0 or (>= 5 and <= 100) && unplugAt is 0 or (>= 5 and <= 100)
            && (plugInAt == 0 || unplugAt == 0 || plugInAt < unplugAt);

        // The reminder that is due now, if any
        public static (string Title, string Text)? Check(int percent, bool onBattery)
        {
            if (onBattery) remindedToUnplug = false;
            else remindedToPlugIn = false;

            if (onBattery && PlugInAt > 0 && percent <= PlugInAt && !remindedToPlugIn)
            {
                remindedToPlugIn = true;
                return ("Time to plug in", $"The battery is at {percent}%. Your plan is to charge from {PlugInAt}%.");
            }

            if (!onBattery && UnplugAt > 0 && percent >= UnplugAt && !remindedToUnplug)
            {
                remindedToUnplug = true;
                return ("Time to unplug", $"The battery is at {percent}%. Your plan is to stop charging at {UnplugAt}%.");
            }

            return null;
        }

        public static void ResetReminders()
        {
            remindedToPlugIn = false;
            remindedToUnplug = false;
        }

        public const string Guide = """
            WHAT WEARS A BATTERY
            - Heat. Keep the vents clear, and do not charge in a hot car or in the sun.
            - Staying at 100% for days. Around 80% is easier on it.
            - Often running very low. Plug in at 20 to 30%.
            Short, partial charges are fine. There is no need to run it empty.

            WHICH PLAN
            - Mostly plugged in: on a desk most days. Turn on the charge limit, below.
            - Balanced: on battery for part of most days.
            - Travel: before a day without a socket. Switch back afterwards.
            - Custom: your own levels.
            EnergyStar can only remind you. It cannot stop the charging, because the computer does not let programs control that.

            CHARGE LIMIT ON HP BUSINESS LAPTOPS
            This one does work by itself, as it is part of the computer:
            1. Restart, and press F10 repeatedly until the setup opens.
            2. Go to Advanced > Power Management Options.
            3. Set Battery Health Manager to "Maximize", then save and exit.
            HP describes this as a limit of 80% of the original capacity. On a worn battery, that may be little or no limit, so check at which level charging stops. To charge fully again, choose "Let HP Manage" or "Minimize".
            Other brands often have a similar setting in the BIOS or in their own app.

            STORING IT FOR WEEKS
            Charge to about 50%, shut down, and keep it cool. Check it every few months.
            """;
    }
}
