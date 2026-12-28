namespace Underlord.Core
{
    /// <summary>
    /// Stage 6 — Storylet Director (L9). Inspects the world and, when nothing is pending, picks at
    /// most one eligible StoryletData (StoryletRules.Pick: highest priority, catalog order on
    /// ties, preconditions AND-ed, off cooldown) into PlayerProgress.pendingStoryletId, records
    /// the firing tick in PlayerProgress.storyletHistory (cooldown base) and logs a StoryletOffered
    /// event. GameManager.TryResolveStorylet(storyletId, choice) resolves it (StoryletRules.Resolve
    /// applies the chosen branch's worldEffects, clears pending) and logs StoryletResolved.
    ///
    /// The 2-argument Evaluate(state, tick) overload is the old v2 stub signature: with no catalog
    /// there is nothing to pick, so it stays a no-op for callers/tests written against the stub.
    /// </summary>
    public static class StoryletDirector
    {
        /// <summary>v2 stub signature: no catalog, nothing to evaluate. No-op.</summary>
        public static void Evaluate(WorldState state, long tick)
        {
        }

        /// <summary>
        /// Evaluates the catalog's storylets at `tick`; offers one into pendingStoryletId when
        /// none is pending and the ladder is still open (InProgress or Won — a Won slice run keeps
        /// offering side stories; Lost and the L9 endings stop them, RunOutcomes.IsLadderClosed).
        /// Returns the offered storylet id, or "".
        /// </summary>
        public static string Evaluate(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            if (state == null || state.player == null || cfg == null || catalog == null) return "";
            if (RunOutcomes.IsLadderClosed(state.player.runOutcome)) return "";
            if (!string.IsNullOrEmpty(state.player.pendingStoryletId)) return "";
            StoryletData picked = StoryletRules.Pick(state, cfg, catalog, tick);
            if (picked == null || string.IsNullOrEmpty(picked.id)) return "";
            state.player.pendingStoryletId = picked.id;
            if (state.player.storyletHistory == null) state.player.storyletHistory = new System.Collections.Generic.List<StoryletRecord>();
            StoryletRecord record = StoryletRules.HistoryOf(state.player, picked.id);
            if (record == null)
            {
                state.player.storyletHistory.Add(new StoryletRecord { storyletId = picked.id, lastFiredTick = tick < 0 ? 0 : tick });
            }
            else
            {
                record.lastFiredTick = tick < 0 ? 0 : tick;
            }
            SimLog.Add(state, cfg, tick, state.player.currentCityId, WorldEventTypes.StoryletOffered, "storylet", picked.id,
                "Storylet: " + picked.id + ".");
            return picked.id;
        }
    }
}
