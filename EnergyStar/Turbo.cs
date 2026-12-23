using EnergyStar.Interop;

namespace EnergyStar
{
    // Turns CPU turbo off by limiting the CPU to 99% in the battery settings of the active power plan.
    // This setting outlives the program, so the original is saved first. If the program gets killed,
    // the next start puts it back.
    internal static unsafe class Turbo
    {
        private const uint MaxWithoutTurbo = 99;
        private const string SavedPlan = "TurboSavedPlan";
        private const string SavedMax = "TurboSavedMax";

        // Returns false if turbo could not be turned off
        public static bool Disable()
        {
            if (Settings.Read(SavedPlan) != null) return true; // Already done
            if (!TryGetActivePlan(out var plan) || !TryGetMax(plan, out uint max)) return false;
            if (max <= MaxWithoutTurbo) return true; // The user has a limit already

            // Never change the plan without knowing how to undo it. The plan goes last, as it marks the record as complete.
            if (!Settings.Save(SavedMax, (int)max) || !Settings.Save(SavedPlan, plan.ToString())) return false;
            if (SetMax(plan, MaxWithoutTurbo)) return true;

            Forget();
            return false;
        }

        public static void Restore()
        {
            if (Settings.Read(SavedPlan) is not string text) return;

            if (Guid.TryParse(text, out var plan) && Settings.Read(SavedMax) is int max and > 0 and <= 100
                && TryGetMax(plan, out uint current) && current == MaxWithoutTurbo) // Otherwise changed by the user since then
            {
                if (!SetMax(plan, (uint)max)) return; // Keep the record to try again later
            }

            Forget();
        }

        private static void Forget()
        {
            Settings.Delete(SavedPlan);
            Settings.Delete(SavedMax);
        }

        private static bool TryGetActivePlan(out Guid plan)
        {
            plan = default;
            if (Power.PowerGetActiveScheme(0, out Guid* active) != 0) return false;

            plan = *active;
            Power.LocalFree((IntPtr)active);
            return true;
        }

        private static bool TryGetMax(Guid plan, out uint max) =>
            Power.PowerReadDCValueIndex(0, in plan, in Power.ProcessorSettings, in Power.ProcessorMaximum, out max) == 0;

        private static bool SetMax(Guid plan, uint max)
        {
            if (Power.PowerWriteDCValueIndex(0, in plan, in Power.ProcessorSettings, in Power.ProcessorMaximum, max) != 0) return false;

            // A change only takes effect once the plan is activated again
            if (TryGetActivePlan(out var active) && active == plan) Power.PowerSetActiveScheme(0, in plan);
            Log.Write($"CPU limit on battery: {max}%");
            return true;
        }
    }
}
