using System.Globalization;

namespace Underlord.Core
{
    /// <summary>Internal helper so every simulator stage writes WorldEvents the same way and formats numbers culture-invariantly.</summary>
    internal static class SimLog
    {
        public static void Add(WorldState state, BalanceConfig cfg, long tick, string cityId, string type, string actorId, string targetId, string summary)
        {
            state.AddEvent(new WorldEvent(tick, cityId, type, actorId, targetId, summary), cfg.maxEventLogEntries);
        }

        public static string N(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        public static string N(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
