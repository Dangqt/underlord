using Underlord.Core;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Pure night-cop dispatch rule: how many cops the scene should have and whether the cop
    /// stop is due. Both answers are Core's - LawSim.NightCopCount (2 at Heat >= 40, else 0)
    /// and LawSim.IsCopStopDue (night + Heat >= 80) - gated on GameClock.IsNight. The Heat >= 80
    /// fine (25% of dirty cash) and Heat -20 already run inside LawSim.Tick / WorldSimulator;
    /// nothing here duplicates or re-applies them.
    /// </summary>
    public static class CopDispatch
    {
        /// <summary>Night cops to have on patrol in this city at this tick: LawSim.NightCopCount at night, 0 by day.</summary>
        public static int DesiredCount(CityState city, long tick, BalanceConfig cfg)
        {
            if (city == null || cfg == null) return 0;
            if (!GameClock.IsNight(tick, cfg)) return 0;
            int count = LawSim.NightCopCount(city, cfg);
            return count < 0 ? 0 : count;
        }

        /// <summary>True when a cop stop is due (night + Heat >= 80), straight from LawSim.</summary>
        public static bool StopDue(CityState city, long tick, BalanceConfig cfg)
        {
            return LawSim.IsCopStopDue(city, tick, cfg);
        }
    }
}
