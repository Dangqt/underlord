using System;

namespace Underlord.Core
{
    /// <summary>
    /// The one pure simulation tick (plan.html sections 03, 9.8, 9.9). Engine-free, static,
    /// deterministic: no engine types, no wall clock, no static mutable state. Same input state +
    /// same tick sequence always yields the same world.
    ///
    /// Six-stage pipeline, always in this order:
    ///   1. EconomySim.Tick          production, laundering, underling bottles, tribute
    ///   2. LogisticsSim.Tick        convoy arrivals, interception + weigh-station inspections (L6/L7)
    ///   3. FactionAISim.Tick        rival underlink expansion and raids (moves sites only)
    ///   4. NemesisSim.Tick          unrest drift (loyalty/skimming/grudges are Level 10)
    ///   5. LawSim.Tick              Heat decay, night cop stop
    ///   5b. RunStateRules.Update    end-of-tick finalisation: city control (capture / HQ-loss
    ///                               flip-back / rival flips) + run outcome (Won / Lost)
    ///   6. StoryletDirector.Evaluate (L9: offers one eligible side story into pendingStoryletId)
    ///   +  QuestRules.Evaluate (L7/L10: refresh faction + finale quest progress / completion)
    ///   +  CrisisRules.Tick (L7: pick a procedural crisis on every 5th day rollover)
    ///   +  EndingRules.Evaluate (L9: ending_fall / ending_kingpin / ending_untouchable)
    ///
    /// Randomness is seeded per (cityId, tick, salt) via DeterministicRng, never shared across stages.
    /// </summary>
    public static class WorldSimulator
    {
        /// <summary>
        /// Simulates hour `tick` and sets state.tickIndex = tick. `state`, `cfg` and `catalog`
        /// are all required (ArgumentNullException otherwise): the catalog supplies authored
        /// content (site income, business definitions, underlink stats, routes), so a tick can
        /// never silently degrade into a partial simulation. GameManager always passes its catalog.
        /// </summary>
        public static void Tick(WorldState state, BalanceConfig cfg, long tick, WorldCatalog catalog)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));

            if (tick < 0) tick = 0;
            state.tickIndex = tick;

            EconomySim.Tick(state, cfg, catalog, tick);
            LogisticsSim.Tick(state, cfg, catalog, tick);
            FactionAISim.Tick(state, cfg, catalog, tick);
            NemesisSim.Tick(state, cfg, catalog, tick);
            LawSim.Tick(state, cfg, catalog, tick);
            RunStateRules.Update(state, cfg, catalog, tick);
            StoryletDirector.Evaluate(state, cfg, catalog, tick);
            QuestRules.Evaluate(state, cfg, catalog);
            CrisisRules.Tick(state, cfg, catalog, tick);
            EndingRules.Evaluate(state, cfg, catalog, tick);
            // Phase 3 (v13): the Return track (Charter board) and the contacts web dossier refresh
            // from the live state inside the tick, so the pure simulator and GameManager agree.
            ReturnTrackRules.Refresh(state, cfg, catalog, tick, null);
            ContactRules.Refresh(state, cfg, catalog, tick, null);
        }
    }
}
