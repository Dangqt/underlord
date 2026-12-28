namespace Underlord.Core
{
    /// <summary>
    /// Stage 2 — logistics. L6/L7: resolves the player's convoys (ConvoyRules.Tick) — a convoy
    /// whose arriveTick has come is intercepted (RouteData.baseInterdictionRisk + weigh stations,
    /// reduced by a driver lieutenant) or arrives; each weigh station on the authored route rolls
    /// an inspection (WeighStationRules). With no convoys this stage does nothing (the v2 stub
    /// behaviour is kept for empty state).
    /// </summary>
    public static class LogisticsSim
    {
        public static void Tick(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            ConvoyRules.Tick(state, cfg, catalog, tick);
        }
    }
}
