using System;
using System.Globalization;

namespace Underlord.Core
{
    /// <summary>The six sit-down moves (L8 contract ids).</summary>
    public static class SitDownMoves
    {
        public const string DemandTribute = "demand_tribute";
        public const string OfferTruce = "offer_truce";
        public const string Threaten = "threaten";
        public const string RevealLeverage = "reveal_leverage";
        public const string ConcedeTerritory = "concede_territory";
        public const string WalkOut = "walk_out";

        public static readonly string[] All = { DemandTribute, OfferTruce, Threaten, RevealLeverage, ConcedeTerritory, WalkOut };

        public static bool IsValid(string move)
        {
            if (string.IsNullOrEmpty(move)) return false;
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i] == move) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Sit-down negotiation (L8). Pure, engine-free, deterministic. PlayerProgress.sitDown
    /// (SitDownState) carries the running negotiation: active, nemesisId, round (1..sitDownRounds
    /// = 5), playerLeverage / nemesisLeverage (0..100), lastOutcome.
    ///
    /// Begin: the nemesis must exist, be active, not defeated, and not in a truce; no other
    /// sit-down may be running. state = active, round 1, both leverages sitDownStartLeverage (50),
    /// lastOutcome "begun". Logs SitDownBegun.
    ///
    /// Moves (one per call; deterministic — the roll is DeterministicRng(nemesisId, round,
    /// RngSalts.SitDown); leverage deltas are the fixed table below, clamped 0..100):
    ///   demand_tribute     player +15, nemesis +5
    ///   offer_truce        player +5, nemesis -5; while the nemesis is not ahead, a roll
    ///                      (NextInt(1000) &lt; sitDownTruceAcceptPerMille 500) accepts the truce
    ///                      immediately
    ///   threaten           roll &lt; sitDownThreatenSuccessPerMille (600): player +20, nemesis +5;
    ///                      otherwise backfire: player -10, nemesis +15
    ///   reveal_leverage    player +25, nemesis -5
    ///   concede_territory  player -15, nemesis -15, nemesis grudge -sitDownTruceGrudgeRelief (10),
    ///                      standing +sitDownStandingStep (15)
    ///   walk_out           ends the sit-down at once, lastOutcome "walk_out", no other effect
    ///
    /// Terminal (after any non-walk-out move):
    ///   playerLeverage >= sitDownLeverageWin (80)  -> "tribute": the nemesis pays
    ///       sitDownTributeDirty (250) dirty cash, grudge -sitDownTruceGrudgeRelief, standing
    ///       -sitDownStandingStep, truce until tick + sitDownTruceTicks (72) (SitDownResult event).
    ///   nemesisLeverage >= sitDownLeverageWin     -> "breakdown": grudge +sitDownBreakdownGrudge
    ///       (15), standing -sitDownStandingStep, the sit-down witness ev_09 is filed (SitDownResult).
    ///   offer_truce accepted                       -> "truce": truce until tick + sitDownTruceTicks,
    ///       grudge -sitDownTruceGrudgeRelief, standing +sitDownStandingStep (SitDownResult).
    ///   round reached sitDownRounds                -> playerLeverage > nemesisLeverage ? "truce" :
    ///       "breakdown" (equal counts as breakdown).
    /// Otherwise round++ and the sit-down continues (SitDownMove event after each move).
    /// </summary>
    public static class SitDownRules
    {
        public const int DemandTributePlayer = 15;
        public const int DemandTributeNemesis = 5;
        public const int OfferTrucePlayer = 5;
        public const int OfferTruceNemesis = -5;
        public const int ThreatenSuccessPlayer = 20;
        public const int ThreatenSuccessNemesis = 5;
        public const int ThreatenBackfirePlayer = -10;
        public const int ThreatenBackfireNemesis = 15;
        public const int RevealPlayer = 25;
        public const int RevealNemesis = -5;
        public const int ConcedePlayer = -15;
        public const int ConcedeNemesis = -15;

        public static CoreResult Begin(WorldState state, BalanceConfig cfg, WorldCatalog catalog, string nemesisId, long tick)
        {
            if (state == null || state.player == null || cfg == null) return CoreResult.Fail("sit-down state unavailable");
            NemesisState n = NemesisRules.Find(state.player, nemesisId);
            if (n == null) return CoreResult.Fail("unknown nemesis: '" + (nemesisId ?? "") + "'");
            if (n.defeated || !n.active) return CoreResult.Fail("already defeated: '" + nemesisId + "'");
            if (state.player.sitDown != null && state.player.sitDown.active) return CoreResult.Fail("a sit-down is already active with '" + (state.player.sitDown.nemesisId ?? "") + "'");
            if (NemesisRules.InTruce(n, tick)) return CoreResult.Fail("truce active until tick " + n.truceUntilTick.ToString(CultureInfo.InvariantCulture));
            if (n.tributeCooldownUntilTick > tick) return CoreResult.Fail("tribute cooldown until tick " + n.tributeCooldownUntilTick.ToString(CultureInfo.InvariantCulture));
            SitDownState sit = new SitDownState();
            sit.active = true;
            sit.nemesisId = nemesisId;
            sit.round = 1;
            sit.playerLeverage = Clamp(cfg.sitDownStartLeverage, 0, 100);
            sit.nemesisLeverage = Clamp(cfg.sitDownStartLeverage, 0, 100);
            sit.lastOutcome = "begun";
            state.player.sitDown = sit;
            SimLog.Add(state, cfg, tick, n.cityId ?? "", WorldEventTypes.SitDownBegun, OwnerIds.Player, n.id,
                "Sit-down began with " + n.displayName + " in " + CityLabel(catalog, n.cityId) + ".");
            return CoreResult.Ok();
        }

        public static CoreResult Move(WorldState state, BalanceConfig cfg, WorldCatalog catalog, string move, long tick)
        {
            if (state == null || state.player == null || cfg == null) return CoreResult.Fail("sit-down state unavailable");
            SitDownState sit = state.player.sitDown;
            if (sit == null || !sit.active) return CoreResult.Fail("no sit-down active");
            if (!SitDownMoves.IsValid(move)) return CoreResult.Fail("unknown move: '" + (move ?? "") + "'");
            NemesisState n = NemesisRules.Find(state.player, sit.nemesisId);
            if (n == null) return CoreResult.Fail("unknown nemesis: '" + (sit.nemesisId ?? "") + "'");
            int round = sit.round < 1 ? 1 : sit.round;
            DeterministicRng rng = DeterministicRng.Create(n.id, round, RngSalts.SitDown);
            bool truceRoll = false;
            bool threatSuccess = false;

            if (move == SitDownMoves.WalkOut)
            {
                sit.active = false;
                sit.lastOutcome = "walk_out";
                SimLog.Add(state, cfg, tick, n.cityId ?? "", WorldEventTypes.SitDownResult, OwnerIds.Player, n.id,
                    "Sit-down with " + n.displayName + " ended: walked out.");
                return CoreResult.Ok();
            }

            switch (move)
            {
                case SitDownMoves.DemandTribute:
                    sit.playerLeverage += DemandTributePlayer;
                    sit.nemesisLeverage += DemandTributeNemesis;
                    break;
                case SitDownMoves.OfferTruce:
                    sit.playerLeverage += OfferTrucePlayer;
                    sit.nemesisLeverage += OfferTruceNemesis;
                    truceRoll = true;
                    break;
                case SitDownMoves.Threaten:
                    threatSuccess = rng.NextInt(1000) < Clamp(cfg.sitDownThreatenSuccessPerMille, 0, 1000);
                    if (threatSuccess)
                    {
                        sit.playerLeverage += ThreatenSuccessPlayer;
                        sit.nemesisLeverage += ThreatenSuccessNemesis;
                    }
                    else
                    {
                        sit.playerLeverage += ThreatenBackfirePlayer;
                        sit.nemesisLeverage += ThreatenBackfireNemesis;
                    }
                    break;
                case SitDownMoves.RevealLeverage:
                    sit.playerLeverage += RevealPlayer;
                    sit.nemesisLeverage += RevealNemesis;
                    break;
                case SitDownMoves.ConcedeTerritory:
                    sit.playerLeverage += ConcedePlayer;
                    sit.nemesisLeverage += ConcedeNemesis;
                    n.grudge = Clamp(n.grudge - Math.Max(0, cfg.sitDownTruceGrudgeRelief), 0, 100);
                    n.standing = Clamp(n.standing + Math.Max(0, cfg.sitDownStandingStep), -100, 100);
                    break;
            }
            sit.playerLeverage = Clamp(sit.playerLeverage, 0, 100);
            sit.nemesisLeverage = Clamp(sit.nemesisLeverage, 0, 100);
            sit.lastOutcome = move;
            SimLog.Add(state, cfg, tick, n.cityId ?? "", WorldEventTypes.SitDownMove, OwnerIds.Player, n.id,
                "Sit-down round " + SimLog.N(round) + ": " + move + " (leverage " + SimLog.N(sit.playerLeverage) + " vs " + SimLog.N(sit.nemesisLeverage) + ").");

            int win = Math.Max(1, cfg.sitDownLeverageWin);
            if (sit.playerLeverage >= win)
            {
                Finish(state, cfg, catalog, sit, n, "tribute", tick);
                return CoreResult.Ok();
            }
            if (sit.nemesisLeverage >= win)
            {
                Finish(state, cfg, catalog, sit, n, "breakdown", tick);
                return CoreResult.Ok();
            }
            if (truceRoll && sit.nemesisLeverage <= sit.playerLeverage && rng.NextInt(1000) < Clamp(cfg.sitDownTruceAcceptPerMille, 0, 1000))
            {
                Finish(state, cfg, catalog, sit, n, "truce", tick);
                return CoreResult.Ok();
            }
            if (round >= Math.Max(1, cfg.sitDownRounds))
            {
                Finish(state, cfg, catalog, sit, n, sit.playerLeverage > sit.nemesisLeverage ? "truce" : "breakdown", tick);
                return CoreResult.Ok();
            }
            sit.round = round + 1;
            return CoreResult.Ok();
        }

        private static void Finish(WorldState state, BalanceConfig cfg, WorldCatalog catalog, SitDownState sit, NemesisState n, string outcome, long tick)
        {
            sit.active = false;
            sit.lastOutcome = outcome;
            long truceUntil = tick + Math.Max(0, cfg.sitDownTruceTicks);
            string detail;
            if (outcome == "tribute")
            {
                int tribute = Math.Max(0, cfg.sitDownTributeDirty);
                long next = (long)state.player.dirtyCash + tribute;
                if (!LaunderRules.HasLaunderingFront(state, catalog) && catalog != null)
                {
                    int cap = Math.Max(0, cfg.dirtyCap) + FrontPerkRules.DirtyCapBonus(state, catalog);
                    if (next > cap) next = cap;
                }
                if (next > int.MaxValue) next = int.MaxValue;
                state.player.dirtyCash = (int)next;
                n.truceUntilTick = Math.Max(n.truceUntilTick, truceUntil);
                n.tributeCooldownUntilTick = Math.Max(n.tributeCooldownUntilTick, tick + Math.Max(0, cfg.sitDownTributeCooldownTicks));
                n.grudge = Clamp(n.grudge - Math.Max(0, cfg.sitDownTruceGrudgeRelief), 0, 100);
                n.standing = Clamp(n.standing - Math.Max(0, cfg.sitDownStandingStep), -100, 100);
                detail = "tribute — $" + SimLog.N(tribute) + " dirty paid, truce until tick " + SimLog.N(truceUntil) + ".";
            }
            else if (outcome == "truce")
            {
                n.truceUntilTick = Math.Max(n.truceUntilTick, truceUntil);
                n.grudge = Clamp(n.grudge - Math.Max(0, cfg.sitDownTruceGrudgeRelief), 0, 100);
                n.standing = Clamp(n.standing + Math.Max(0, cfg.sitDownStandingStep), -100, 100);
                detail = "truce until tick " + SimLog.N(truceUntil) + ".";
            }
            else
            {
                n.grudge = Clamp(n.grudge + Math.Max(0, cfg.sitDownBreakdownGrudge), 0, 100);
                n.standing = Clamp(n.standing - Math.Max(0, cfg.sitDownStandingStep), -100, 100);
                CaseFileRules.AddEvidence(state, cfg, "ev_09", tick);
                detail = "breakdown — grudge rises.";
            }
            SimLog.Add(state, cfg, tick, n.cityId ?? "", WorldEventTypes.SitDownResult, OwnerIds.Player, n.id,
                "Sit-down with " + n.displayName + " ended: " + detail);
        }

        private static string CityLabel(WorldCatalog catalog, string cityId)
        {
            CityData c = catalog != null ? catalog.FindCity(cityId) : null;
            return c != null && !string.IsNullOrEmpty(c.displayName) ? c.displayName : (cityId ?? "");
        }

        private static int Clamp(int value, int min, int max)
        {
            if (max < min) return min;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
