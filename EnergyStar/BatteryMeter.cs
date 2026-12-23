using EnergyStar.Interop;

namespace EnergyStar
{
    // Battery drain in the last minutes, and on average with and without EnergyStar since the program started.
    // Calculated from the remaining energy, because many batteries do not report the drain itself.
    internal static unsafe class BatteryMeter
    {
        private const long RecentMs = 5 * 60 * 1000;
        private const long MinSpanMs = 60 * 1000;
        // At a low drain, the changes are minutes apart, so older ones are kept until there are this many
        private const int MinReadings = 3;
        // Longer gaps between samples mean that the computer was asleep
        private const long MaxGapMs = 3 * 60 * 1000;

        public struct Average
        {
            private long energy; // In mWh
            private long time; // In ms

            public readonly int Minutes => (int)Math.Round(time / 60000.0);
            public readonly double Watts => ToWatts(energy, time);

            public void Add(long usedEnergy, long elapsed)
            {
                energy += usedEnergy;
                time += elapsed;
            }
        }

        private readonly record struct Reading(long Time, long Energy);

        public static Average WhileActive;
        public static Average WhilePaused;

        // Only readings where the value had changed, as the battery updates it just a few times per minute
        private static readonly List<Reading> recent = [];
        private static long lastChecked;
        private static Reading? lastSample;

        // The remaining energy in mWh, or null without a battery
        public static long? ReadEnergy()
        {
            Power.SYSTEM_BATTERY_STATE state;
            if (Power.CallNtPowerInformation(Power.SystemBatteryState, 0, 0, &state, (uint)sizeof(Power.SYSTEM_BATTERY_STATE)) != 0) return null;

            return state.BatteryPresent == 0 || state.RemainingCapacity is 0 or uint.MaxValue ? null : state.RemainingCapacity;
        }

        // The drain in watts, or null while there is not enough data
        public static double? GetRecentDrain(long now, long? energy)
        {
            if (energy is not long value) return null;

            if (recent.Count > 0 && (value > recent[^1].Energy || now - lastChecked > MaxGapMs)) recent.Clear();
            lastChecked = now;
            if (recent.Count == 0 || value != recent[^1].Energy) recent.Add(new Reading(now, value));
            while (recent.Count > MinReadings && now - recent[0].Time > RecentMs) recent.RemoveAt(0);
            if (recent.Count < 2) return null;

            var span = recent[^1].Time - recent[0].Time;
            return span < MinSpanMs ? null : ToWatts(recent[0].Energy - recent[^1].Energy, span);
        }

        // Called once a minute while on battery
        public static void AddSample(long now, long? energy, bool paused)
        {
            GetRecentDrain(now, energy);

            if (energy is long value && lastSample is Reading last && value <= last.Energy && now - last.Time <= MaxGapMs)
            {
                if (paused) WhilePaused.Add(last.Energy - value, now - last.Time);
                else WhileActive.Add(last.Energy - value, now - last.Time);
            }

            lastSample = energy is long current ? new Reading(now, current) : null;
        }

        // Called when pausing, resuming or changing the power source, so that no measurement covers two states
        public static void StartInterval(long now, long? energy)
        {
            recent.Clear();
            lastSample = energy is long value ? new Reading(now, value) : null;
        }

        public static void Reset()
        {
            WhileActive = default;
            WhilePaused = default;
        }

        private static double ToWatts(long energy, long time) => time == 0 ? 0 : energy * 3600.0 / time;
    }
}
