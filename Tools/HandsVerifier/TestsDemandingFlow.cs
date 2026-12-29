using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay;
using Underlord.Gameplay.WorldUI;

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// System 4 — demanding regulars (pure DemandingFlow state machine + HandsPromptFormat copy).
    /// Deterministic with injected time: every Tick(dt, obs) is a pure function of the flow state,
    /// the observation and dt. No Unity types are touched.
    /// </summary>
    public static partial class Tests
    {
        public static IEnumerable<KeyValuePair<string, Action>> DemandingFlowTests()
        {
            List<KeyValuePair<string, Action>> l = new List<KeyValuePair<string, Action>>();
            l.Add(T("DemandingFlow_Defaults_Clamps_And_NoGameIdle", DemandingFlow_Defaults_Clamps_And_NoGameIdle));
            l.Add(T("DemandingFlow_Idle_Throttle_Admit_Spawning_Waiting_CapOne", DemandingFlow_Idle_Throttle_Admit_Spawning_Waiting_CapOne));
            l.Add(T("DemandingFlow_Served_OnThrottle_Happy_Reaction_Despawn_Cooldown_Idle", DemandingFlow_Served_OnThrottle_Happy_Reaction_Despawn_Cooldown_Idle));
            l.Add(T("DemandingFlow_SpawnFailure_GoesToCooldown_ThenRetries", DemandingFlow_SpawnFailure_GoesToCooldown_ThenRetries));
            l.Add(T("DemandingFlow_Patience_Timeout_Refused_Angry_ThenCooldown", DemandingFlow_Patience_Timeout_Refused_Angry_ThenCooldown));
            l.Add(T("DemandingFlow_LoseDistance_TooFar_Recovery_And_MissingPlayer", DemandingFlow_LoseDistance_TooFar_Recovery_And_MissingPlayer));
            l.Add(T("DemandingFlow_ReactionBoundaries_ServedBeatsTimeout", DemandingFlow_ReactionBoundaries_ServedBeatsTimeout));
            l.Add(T("DemandingFlow_RegularGone_LeftCity_StateReplaced_GameInactive", DemandingFlow_RegularGone_LeftCity_StateReplaced_GameInactive));
            l.Add(T("DemandingFlow_CityMismatch_NotAdmitted_PickRegularId", DemandingFlow_CityMismatch_NotAdmitted_PickRegularId));
            l.Add(T("DemandingFlow_Seed_NearestSpot_And_Copy", DemandingFlow_Seed_NearestSpot_And_Copy));
            l.Add(T("DemandingFlow_Static_SourceGuards", DemandingFlow_Static_SourceGuards));
            return l;
        }

        // ------------------------------------------------------------------ helpers

        private static DemandingObservation BaseObs()
        {
            DemandingObservation o = new DemandingObservation();
            o.gameActive = true;
            o.currentCityId = "ashford";
            o.playerPresent = true;
            o.distanceToPlayer = 3f;
            return o;
        }

        private static DemandingObservation DemandObs(string regularId, string city = "ashford")
        {
            DemandingObservation o = BaseObs();
            o.demandingRegularId = regularId;
            o.demandingCityId = city;
            return o;
        }

        private static DemandingFlow NewFlow(float check = 1.5f, float cooldown = 30f, float patience = 90f,
            float loseDistance = 12f, float loseSeconds = 20f, float reaction = 2f)
        {
            DemandingFlow flow = new DemandingFlow();
            flow.CheckSeconds = check;
            flow.CooldownSeconds = cooldown;
            flow.PatienceSeconds = patience;
            flow.LoseDistance = loseDistance;
            flow.LoseSeconds = loseSeconds;
            flow.ReactionSeconds = reaction;
            return flow;
        }

        /// <summary>Drives a fresh flow Idle -> Spawning -> Waiting for regular_1 (which is still demanding, 3 m away).</summary>
        private static DemandingFlow NewWaitingFlow(out DemandingObservation obs, float check = 1.5f, float cooldown = 30f,
            float patience = 90f, float loseDistance = 12f, float loseSeconds = 20f, float reaction = 2f)
        {
            DemandingFlow flow = NewFlow(check, cooldown, patience, loseDistance, loseSeconds, reaction);
            DemandingObservation demand = DemandObs("regular_1");
            DemandingStep step = flow.Tick(check, demand);
            if (!step.spawn) throw new Exception("fixture: expected the demand to be admitted");
            flow.OnSpawnResult(true);
            obs = BaseObs();
            obs.activeRegularExists = true;
            obs.activeRegularDemanding = true;
            return flow;
        }

        private static bool Contains(string haystack, string needle)
        {
            return haystack != null && haystack.IndexOf(needle, StringComparison.Ordinal) >= 0;
        }

        // ------------------------------------------------------------------ 1. defaults / clamps / no game

        private static void DemandingFlow_Defaults_Clamps_And_NoGameIdle()
        {
            DemandingFlow flow = new DemandingFlow();
            Check.Equal(DemandingFlowState.Idle, flow.State, "starts Idle");
            Check.Equal(1.5f, flow.CheckSeconds, "default CheckSeconds 1.5");
            Check.Equal(30f, flow.CooldownSeconds, "default CooldownSeconds 30");
            Check.Equal(90f, flow.PatienceSeconds, "default PatienceSeconds 90");
            Check.Equal(12f, flow.LoseDistance, "default LoseDistance 12");
            Check.Equal(20f, flow.LoseSeconds, "default LoseSeconds 20");
            Check.Equal(2f, flow.ReactionSeconds, "default ReactionSeconds 2");
            Check.False(flow.HasActiveNpc, "no active NPC at start");
            Check.False(flow.IsWaiting, "not Waiting at start");
            Check.Equal("", flow.ActiveRegularId, "no active regular at start");
            Check.Equal("", flow.ActiveCityId, "no active city at start");
            Check.Equal(0, flow.SpawnedCount + flow.ServedCount + flow.RefusedCount, "counters 0 at start");
            Check.Equal("", flow.LastServedRegularId, "LastServedRegularId empty");
            Check.Equal("", flow.LastRefusedRegularId, "LastRefusedRegularId empty");
            Check.Equal(DemandingFlowReason.None, flow.LastRefuseReason, "LastRefuseReason None");

            // clamps (check throttle 1.0..2.0)
            flow.CheckSeconds = 0.2f;
            Check.Equal(1.0f, flow.CheckSeconds, "CheckSeconds clamps low to 1.0");
            flow.CheckSeconds = 9f;
            Check.Equal(2.0f, flow.CheckSeconds, "CheckSeconds clamps high to 2.0");
            flow.CheckSeconds = float.NaN;
            Check.Equal(1.5f, flow.CheckSeconds, "CheckSeconds NaN -> default 1.5");
            flow.CooldownSeconds = -5f;
            Check.Equal(0f, flow.CooldownSeconds, "CooldownSeconds clamps to 0");
            flow.PatienceSeconds = 0f;
            Check.Equal(1f, flow.PatienceSeconds, "PatienceSeconds clamps to 1");
            flow.LoseDistance = 0f;
            Check.Equal(1f, flow.LoseDistance, "LoseDistance clamps to 1");
            flow.LoseSeconds = 0f;
            Check.Equal(0.1f, flow.LoseSeconds, "LoseSeconds clamps to 0.1");
            flow.ReactionSeconds = -1f;
            Check.Equal(0f, flow.ReactionSeconds, "ReactionSeconds clamps to 0");

            // without an active game the flow stays Idle and never spawns, even with a demanding id
            DemandingFlow idle = NewFlow();
            DemandingObservation off = DemandObs("regular_1");
            off.gameActive = false;
            for (int i = 0; i < 20; i++)
            {
                DemandingStep step = idle.Tick(1f, off);
                Check.False(step.spawn, "no spawn without a game");
                Check.Equal(DemandingFlowState.Idle, step.state, "stays Idle without a game");
            }
            Check.Equal(0, idle.SpawnedCount, "no spawn counted without a game");
            Check.False(idle.HasActiveNpc, "no active NPC without a game");

            // bad dt values advance nothing
            DemandingFlow dtFlow = NewFlow();
            DemandingObservation on = DemandObs("regular_1");
            dtFlow.Tick(float.NaN, on);
            dtFlow.Tick(-5f, on);
            dtFlow.Tick(float.PositiveInfinity, on);
            Check.Equal(0f, dtFlow.CheckAccumulator, "NaN / negative / infinite dt add nothing to the accumulator");
            DemandingStep notYet = dtFlow.Tick(1.4f, on);
            Check.False(notYet.spawn, "1.4 s < 1.5 s check: no spawn yet");
            DemandingStep spawn = dtFlow.Tick(0.1f, on);
            Check.True(spawn.spawn, "1.5 s accumulated -> spawn");
        }

        // ------------------------------------------------------------------ 2. Idle -> Spawning -> Waiting (cap 1)

        private static void DemandingFlow_Idle_Throttle_Admit_Spawning_Waiting_CapOne()
        {
            DemandingFlow flow = NewFlow();
            DemandingObservation obs = DemandObs("regular_1");

            DemandingStep s1 = flow.Tick(1.0f, obs);
            Check.Equal(DemandingFlowState.Idle, s1.state, "1.0 s: still Idle");
            Check.False(s1.spawn, "1.0 s: no spawn");
            Check.Equal(1.0f, flow.CheckAccumulator, "accumulator 1.0");

            DemandingStep s2 = flow.Tick(0.4f, obs);
            Check.False(s2.spawn, "1.4 s: still throttled");
            Check.Equal(1.4f, flow.CheckAccumulator, "accumulator 1.4");

            DemandingStep s3 = flow.Tick(0.1f, obs);
            Check.Equal(DemandingFlowState.Spawning, s3.state, "1.5 s: Spawning");
            Check.True(s3.spawn, "step.spawn true");
            Check.Equal("regular_1", s3.regularId, "spawn regularId regular_1");
            Check.Equal("ashford", s3.cityId, "spawn cityId ashford");
            Check.Equal(DemandingFlowReason.Spawn, s3.reason, "reason Spawn");
            Check.Equal(DemandingFlowState.Spawning, flow.State, "flow State Spawning");
            Check.Equal("regular_1", flow.ActiveRegularId, "ActiveRegularId regular_1");
            Check.Equal("ashford", flow.ActiveCityId, "ActiveCityId ashford");
            Check.True(flow.HasActiveNpc, "Spawning counts as an active NPC");
            Check.Equal(0f, flow.CheckAccumulator, "check accumulator reset after the check");
            Check.Equal(0, flow.SpawnedCount, "SpawnedCount 0 until OnSpawnResult(true)");

            // no second spawn while Spawning (waits for OnSpawnResult)
            DemandingStep s4 = flow.Tick(2.0f, obs);
            Check.False(s4.spawn, "no spawn while Spawning");
            Check.Equal(DemandingFlowState.Spawning, flow.State, "stays Spawning until OnSpawnResult");

            flow.OnSpawnResult(true);
            Check.Equal(DemandingFlowState.Waiting, flow.State, "OnSpawnResult(true) -> Waiting");
            Check.True(flow.IsWaiting, "IsWaiting true");
            Check.Equal(1, flow.SpawnedCount, "SpawnedCount 1");
            Check.False(flow.LastSpawnFailed, "LastSpawnFailed false");
            Check.Equal(0f, flow.StateTime, "StateTime reset");
            Check.Equal(0f, flow.PatienceTime, "PatienceTime 0");
            Check.Equal(0f, flow.LoseTime, "LoseTime 0");
            Check.Equal(0f, flow.CheckAccumulator, "CheckAccumulator 0 on Waiting entry");

            // a second demanding regular in the city does not spawn while the slot is busy (cap 1)
            DemandingObservation second = DemandObs("regular_2");
            second.activeRegularExists = true;
            second.activeRegularDemanding = true;
            for (int i = 0; i < 10; i++)
            {
                DemandingStep step = flow.Tick(1.0f, second);
                Check.False(step.spawn, "cap 1: no second spawn while Waiting");
                Check.Equal(DemandingFlowState.Waiting, flow.State, "still Waiting");
            }
            Check.Equal("regular_1", flow.ActiveRegularId, "active regular unchanged");
            Check.Equal(1, flow.SpawnedCount, "only one spawn");
            Check.True(flow.HasActiveNpc, "one active NPC (cap 1)");
        }

        // ------------------------------------------------------------------ 3. served path

        private static void DemandingFlow_Served_OnThrottle_Happy_Reaction_Despawn_Cooldown_Idle()
        {
            DemandingObservation obs;
            DemandingFlow flow = NewWaitingFlow(out obs, 1.5f, 30f, 90f, 12f, 20f, 2f);

            // served: the represented regular is no longer demanding - detected on the next throttle check
            obs.activeRegularDemanding = false;
            DemandingStep t1 = flow.Tick(0.5f, obs);
            Check.Equal(DemandingFlowState.Waiting, t1.state, "0.5 s: served not seen yet (throttle 1.5 s)");
            Check.Equal(DemandingReaction.None, t1.reaction, "no reaction yet");
            DemandingStep t2 = flow.Tick(0.5f, obs);
            Check.Equal(DemandingFlowState.Waiting, t2.state, "1.0 s: still Waiting");
            DemandingStep t3 = flow.Tick(0.5f, obs);
            Check.Equal(DemandingFlowState.Served, t3.state, "1.5 s: Served");
            Check.Equal(DemandingReaction.Happy, t3.reaction, "happy reaction");
            Check.Equal(DemandingFlowReason.Served, t3.reason, "reason Served");
            Check.False(t3.despawn, "not despawned yet (reaction window)");
            Check.Equal("regular_1", t3.regularId, "step carries the regular id");
            Check.Equal(1, flow.ServedCount, "ServedCount 1");
            Check.Equal("regular_1", flow.LastServedRegularId, "LastServedRegularId regular_1");
            Check.Equal(0, flow.RefusedCount, "RefusedCount 0");
            Check.Equal(0f, flow.StateTime, "reaction StateTime 0");
            Check.True(flow.HasActiveNpc, "Served still holds the NPC for the reaction");

            DemandingStep r1 = flow.Tick(1.0f, obs);
            Check.Equal(DemandingFlowState.Served, r1.state, "1.0 s reaction: still Served");
            Check.False(r1.despawn, "no despawn at 1.0 s");
            DemandingStep r2 = flow.Tick(0.9f, obs);
            Check.False(r2.despawn, "no despawn at 1.9 s");
            DemandingStep r3 = flow.Tick(0.1f, obs);
            Check.True(r3.despawn, "2.0 s reaction: despawn");
            Check.Equal(DemandingFlowState.Cooldown, r3.state, "Cooldown after the reaction");
            Check.Equal(DemandingFlowReason.Served, r3.reason, "despawn reason Served");
            Check.Equal("regular_1", r3.regularId, "despawn step carries the regular id");
            Check.False(flow.HasActiveNpc, "no active NPC during Cooldown");
            Check.Equal("", flow.ActiveRegularId, "active regular cleared");
            Check.Equal("", flow.ActiveCityId, "active city cleared");
            Check.Equal(30f, flow.CooldownRemaining, "CooldownRemaining 30");
            Check.False(flow.IsWaiting, "not Waiting");

            // cooldown: 30 s, then Idle; the next demand needs a full checkSeconds after that
            DemandingObservation next = DemandObs("regular_2");
            DemandingStep c1 = flow.Tick(20f, next);
            Check.Equal(DemandingFlowState.Cooldown, c1.state, "20 s into cooldown: still Cooldown");
            Check.False(c1.spawn, "no spawn during cooldown");
            Check.Equal(10f, flow.CooldownRemaining, "CooldownRemaining 10");
            DemandingStep c2 = flow.Tick(9f, next);
            Check.Equal(DemandingFlowState.Cooldown, c2.state, "29 s: still Cooldown");
            Check.Equal(1f, flow.CooldownRemaining, "CooldownRemaining 1");
            DemandingStep c2b = flow.Tick(0.5f, next);
            Check.Equal(DemandingFlowState.Cooldown, c2b.state, "29.5 s: still Cooldown");
            Check.Equal(0.5f, flow.CooldownRemaining, "CooldownRemaining 0.5");
            DemandingStep c3 = flow.Tick(0.5f, next);
            Check.Equal(DemandingFlowState.Idle, c3.state, "30 s: Idle");
            Check.False(c3.spawn, "no spawn on the cooldown-expiry tick");
            Check.Equal(0f, flow.CooldownRemaining, "CooldownRemaining 0");
            Check.Equal(0f, flow.CheckAccumulator, "accumulator restarts after Cooldown");

            DemandingStep n1 = flow.Tick(1.0f, next);
            Check.Equal(DemandingFlowState.Idle, n1.state, "1.0 s after cooldown: throttled");
            DemandingStep n2 = flow.Tick(0.5f, next);
            Check.Equal(DemandingFlowState.Spawning, n2.state, "1.5 s after cooldown: next demand admitted");
            Check.True(n2.spawn, "second spawn after cooldown + checkSeconds");
            Check.Equal("regular_2", n2.regularId, "second demand is regular_2");
            flow.OnSpawnResult(true);
            Check.Equal(2, flow.SpawnedCount, "SpawnedCount 2");
            Check.Equal(1, flow.ServedCount, "ServedCount still 1");
            Check.Equal(DemandingFlowState.Waiting, flow.State, "Waiting for regular_2");
        }

        // ------------------------------------------------------------------ 4. spawn failure

        private static void DemandingFlow_SpawnFailure_GoesToCooldown_ThenRetries()
        {
            DemandingFlow flow = NewFlow(1.5f, 30f);
            DemandingObservation obs = DemandObs("regular_1");
            DemandingStep s = flow.Tick(1.5f, obs);
            Check.True(s.spawn, "demand admitted");
            flow.OnSpawnResult(false);
            Check.Equal(DemandingFlowState.Cooldown, flow.State, "spawn failure -> Cooldown");
            Check.True(flow.LastSpawnFailed, "LastSpawnFailed true");
            Check.Equal(0, flow.SpawnedCount, "SpawnedCount 0");
            Check.Equal(0, flow.ServedCount + flow.RefusedCount, "nothing served or refused");
            Check.Equal("", flow.ActiveRegularId, "active regular cleared");
            Check.False(flow.HasActiveNpc, "no active NPC");
            Check.Equal(30f, flow.CooldownRemaining, "full cooldown after a failed spawn");

            // a stray OnSpawnResult outside Spawning is ignored
            flow.OnSpawnResult(true);
            Check.Equal(DemandingFlowState.Cooldown, flow.State, "stray OnSpawnResult ignored outside Spawning");
            Check.Equal(0, flow.SpawnedCount, "stray OnSpawnResult does not count");

            DemandingStep cd = flow.Tick(30f, obs);
            Check.Equal(DemandingFlowState.Idle, cd.state, "cooldown over -> Idle");
            DemandingStep none = flow.Tick(1.4f, obs);
            Check.False(none.spawn, "throttle restarts after cooldown");
            DemandingStep retry = flow.Tick(0.1f, obs);
            Check.True(retry.spawn, "retry admitted after the cooldown + check");
            flow.OnSpawnResult(true);
            Check.Equal(DemandingFlowState.Waiting, flow.State, "retry landed in Waiting");
            Check.Equal(1, flow.SpawnedCount, "SpawnedCount 1 after the successful retry");
            Check.False(flow.LastSpawnFailed, "LastSpawnFailed cleared by the success");
        }

        // ------------------------------------------------------------------ 5. patience timeout

        private static void DemandingFlow_Patience_Timeout_Refused_Angry_ThenCooldown()
        {
            DemandingObservation obs;
            DemandingFlow flow = NewWaitingFlow(out obs, 1.5f, 30f, 90f, 12f, 20f, 2f);

            // 89 s of waiting (still demanding, player nearby) -> still Waiting
            for (int i = 0; i < 89; i++)
            {
                DemandingStep step = flow.Tick(1.0f, obs);
                Check.Equal(DemandingFlowState.Waiting, step.state, "still Waiting at " + (i + 1) + " s");
                Check.False(step.spawn || step.despawn, "no spawn / despawn while waiting at " + (i + 1) + " s");
            }
            Check.Equal(89f, flow.PatienceTime, "PatienceTime 89");

            DemandingStep refused = flow.Tick(1.0f, obs);
            Check.Equal(DemandingFlowState.Refused, refused.state, "90 s: Refused (timeout)");
            Check.Equal(DemandingReaction.Angry, refused.reaction, "angry reaction");
            Check.Equal(DemandingFlowReason.Timeout, refused.reason, "reason Timeout");
            Check.False(refused.despawn, "no immediate despawn (response window)");
            Check.Equal(1, flow.RefusedCount, "RefusedCount 1");
            Check.Equal(0, flow.ServedCount, "ServedCount 0");
            Check.Equal("regular_1", flow.LastRefusedRegularId, "LastRefusedRegularId regular_1");
            Check.Equal(DemandingFlowReason.Timeout, flow.LastRefuseReason, "LastRefuseReason Timeout");
            Check.Equal("regular_1", refused.regularId, "step regularId regular_1");

            // patience does not tick twice: another second inside Refused stays Refused
            DemandingStep still = flow.Tick(1.0f, obs);
            Check.Equal(DemandingFlowState.Refused, still.state, "1.0 s reaction: still Refused");
            Check.False(still.despawn, "no despawn at 1.0 s");
            Check.Equal(1, flow.RefusedCount, "RefusedCount not incremented again");
            DemandingStep gone = flow.Tick(1.0f, obs);
            Check.True(gone.despawn, "2.0 s reaction: despawn");
            Check.Equal(DemandingFlowState.Cooldown, gone.state, "Cooldown after refusal");
            Check.Equal(DemandingFlowReason.Timeout, gone.reason, "despawn reason Timeout");
            Check.Equal(30f, flow.CooldownRemaining, "CooldownRemaining 30");
            Check.False(flow.HasActiveNpc, "no active NPC during Cooldown");

            DemandingStep idle = flow.Tick(30f, obs);
            Check.Equal(DemandingFlowState.Idle, idle.state, "cooldown over -> Idle");
            Check.Equal(1, flow.RefusedCount, "RefusedCount kept");
            Check.Equal(1, flow.SpawnedCount, "SpawnedCount 1");
        }

        // ------------------------------------------------------------------ 6. lose distance

        private static void DemandingFlow_LoseDistance_TooFar_Recovery_And_MissingPlayer()
        {
            DemandingObservation obs;
            DemandingFlow flow = NewWaitingFlow(out obs, 1.5f, 30f, 90f, 12f, 20f, 2f);

            // 19 s beyond 12 m -> counter at 19, still Waiting
            obs.distanceToPlayer = 13f;
            for (int i = 0; i < 19; i++)
            {
                DemandingStep step = flow.Tick(1.0f, obs);
                Check.Equal(DemandingFlowState.Waiting, step.state, "still Waiting at 13 m for " + (i + 1) + " s");
            }
            Check.Equal(19f, flow.LoseTime, "LoseTime 19");

            // the player comes back within 12 m -> lose timer resets
            obs.distanceToPlayer = 5f;
            DemandingStep back = flow.Tick(1.0f, obs);
            Check.Equal(DemandingFlowState.Waiting, back.state, "player back: Waiting");
            Check.Equal(0f, flow.LoseTime, "LoseTime reset to 0");

            // exactly on the boundary (12 m) is not beyond
            obs.distanceToPlayer = 12f;
            flow.Tick(1.0f, obs);
            Check.Equal(0f, flow.LoseTime, "distance == LoseDistance is not beyond");
            obs.distanceToPlayer = 12.01f;
            flow.Tick(0.5f, obs);
            Check.Equal(0.5f, flow.LoseTime, "12.01 m counts as beyond");

            // stay beyond for the rest of loseSeconds in one go (20 s total)
            obs.distanceToPlayer = 20f;
            DemandingStep refused = flow.Tick(19.5f, obs);
            Check.Equal(DemandingFlowState.Refused, refused.state, "20 s beyond: Refused (too far)");
            Check.Equal(DemandingReaction.Angry, refused.reaction, "angry reaction");
            Check.Equal(DemandingFlowReason.TooFar, refused.reason, "reason TooFar");
            Check.Equal(1, flow.RefusedCount, "RefusedCount 1");
            Check.Equal(DemandingFlowReason.TooFar, flow.LastRefuseReason, "LastRefuseReason TooFar");
            Check.Equal("regular_1", flow.LastRefusedRegularId, "LastRefusedRegularId regular_1");
            DemandingStep gone = flow.Tick(2.0f, obs);
            Check.True(gone.despawn, "despawn after the reaction window");
            Check.Equal(DemandingFlowReason.TooFar, gone.reason, "despawn reason TooFar");
            Check.Equal(DemandingFlowState.Cooldown, gone.state, "Cooldown");

            // a missing player transform counts as beyond too
            DemandingObservation obs2;
            DemandingFlow flow2 = NewWaitingFlow(out obs2, 1.5f, 30f, 90f, 12f, 20f, 2f);
            obs2.playerPresent = false;
            obs2.distanceToPlayer = 0f;
            DemandingStep far = flow2.Tick(20f, obs2);
            Check.Equal(DemandingFlowState.Refused, far.state, "player missing 20 s -> Refused");
            Check.Equal(DemandingFlowReason.TooFar, far.reason, "missing player reason TooFar");
            Check.Equal(1, flow2.RefusedCount, "RefusedCount 1 (missing player)");

            // patience still beats nothing: 90 s nearby never trips TooFar
            DemandingObservation obs3;
            DemandingFlow flow3 = NewWaitingFlow(out obs3, 1.5f, 30f, 90f, 12f, 20f, 2f);
            obs3.distanceToPlayer = 4f;
            DemandingStep ok = flow3.Tick(85f, obs3);
            Check.Equal(DemandingFlowState.Waiting, ok.state, "nearby 85 s: still Waiting");
            Check.Equal(0f, flow3.LoseTime, "LoseTime stays 0 nearby");
        }

        // ------------------------------------------------------------------ 7. reaction boundaries / served beats timeout

        private static void DemandingFlow_ReactionBoundaries_ServedBeatsTimeout()
        {
            // ReactionSeconds 0: the despawn happens on the following Tick (never inside the transition tick)
            DemandingObservation obs;
            DemandingFlow flow = NewWaitingFlow(out obs, 1.5f, 30f, 90f, 12f, 20f, 0f);
            obs.activeRegularDemanding = false;
            DemandingStep served = flow.Tick(1.5f, obs);
            Check.Equal(DemandingFlowState.Served, served.state, "Served with ReactionSeconds 0");
            Check.Equal(DemandingReaction.Happy, served.reaction, "happy reaction");
            Check.False(served.despawn, "no despawn in the transition tick");
            DemandingStep gone = flow.Tick(0f, obs);
            Check.True(gone.despawn, "next Tick (dt 0 ok) despawns when ReactionSeconds is 0");
            Check.Equal(DemandingFlowState.Cooldown, gone.state, "Cooldown");
            Check.Equal(DemandingFlowReason.Served, gone.reason, "reason Served");

            // served wins when the throttle check and the patience deadline fall on the same Tick
            DemandingObservation obs2;
            DemandingFlow flow2 = NewWaitingFlow(out obs2, 1.5f, 30f, 1.5f, 12f, 20f, 2f);
            obs2.activeRegularDemanding = false;
            DemandingStep tie = flow2.Tick(1.5f, obs2);
            Check.Equal(DemandingFlowState.Served, tie.state, "served beats timeout on the same tick");
            Check.Equal(DemandingReaction.Happy, tie.reaction, "happy reaction (not angry)");
            Check.Equal(1, flow2.ServedCount, "ServedCount 1");
            Check.Equal(0, flow2.RefusedCount, "RefusedCount 0");

            // and timeout wins when the throttle deadline falls on the same Tick but the regular is still demanding
            DemandingObservation obs3;
            DemandingFlow flow3 = NewWaitingFlow(out obs3, 1.5f, 30f, 1.5f, 12f, 20f, 2f);
            obs3.activeRegularDemanding = true;
            DemandingStep timeout = flow3.Tick(1.5f, obs3);
            Check.Equal(DemandingFlowState.Refused, timeout.state, "still demanding at the deadline: timeout");
            Check.Equal(DemandingFlowReason.Timeout, timeout.reason, "reason Timeout");
            Check.Equal(0, flow3.ServedCount, "ServedCount 0");
            Check.Equal(1, flow3.RefusedCount, "RefusedCount 1");
        }

        // ------------------------------------------------------------------ 8. quiet despawns / state replace

        private static void DemandingFlow_RegularGone_LeftCity_StateReplaced_GameInactive()
        {
            // the regular vanished from Regulars: quiet despawn on the next throttle check, no serve / refuse count
            DemandingObservation obs;
            DemandingFlow flow = NewWaitingFlow(out obs);
            obs.activeRegularExists = false;
            DemandingStep early = flow.Tick(1.0f, obs);
            Check.Equal(DemandingFlowState.Waiting, early.state, "regular-gone not seen before the throttle");
            DemandingStep gone = flow.Tick(0.5f, obs);
            Check.True(gone.despawn, "regular gone: despawn on the due check");
            Check.Equal(DemandingFlowReason.RegularGone, gone.reason, "reason RegularGone");
            Check.Equal(DemandingFlowState.Cooldown, gone.state, "Cooldown");
            Check.Equal(0, flow.ServedCount, "RegularGone is not a serve");
            Check.Equal(0, flow.RefusedCount, "RegularGone is not a refusal");
            Check.Equal("", flow.ActiveRegularId, "active regular cleared");
            Check.Equal(30f, flow.CooldownRemaining, "cooldown applies");

            // the player left the city: immediate despawn (no throttle wait), LeftCity
            DemandingObservation obs2;
            DemandingFlow flow2 = NewWaitingFlow(out obs2);
            obs2.currentCityId = "city_b";
            DemandingStep left = flow2.Tick(0.1f, obs2);
            Check.True(left.despawn, "city change: despawn");
            Check.Equal(DemandingFlowReason.LeftCity, left.reason, "reason LeftCity");
            Check.Equal(DemandingFlowState.Cooldown, left.state, "Cooldown");
            Check.Equal(0, flow2.ServedCount + flow2.RefusedCount, "LeftCity is neither served nor refused");

            // state replaced while Waiting: despawn, Idle, cooldown dropped
            DemandingObservation obs3;
            DemandingFlow flow3 = NewWaitingFlow(out obs3);
            obs3.stateReplaced = true;
            DemandingStep replaced = flow3.Tick(0.1f, obs3);
            Check.True(replaced.despawn, "state replaced: despawn");
            Check.Equal(DemandingFlowReason.StateReplaced, replaced.reason, "reason StateReplaced");
            Check.Equal(DemandingFlowState.Idle, replaced.state, "state replaced -> Idle");
            Check.Equal("", flow3.ActiveRegularId, "active regular cleared");
            Check.Equal(0f, flow3.CooldownRemaining, "cooldown dropped on state replace");
            Check.False(flow3.HasActiveNpc, "no active NPC");

            // state replaced while Served: despawn, Idle
            DemandingObservation obs4;
            DemandingFlow flow4 = NewWaitingFlow(out obs4);
            obs4.activeRegularDemanding = false;
            flow4.Tick(1.5f, obs4);
            Check.Equal(DemandingFlowState.Served, flow4.State, "fixture: Served");
            DemandingObservation replacedObs = BaseObs();
            replacedObs.stateReplaced = true;
            DemandingStep replacedServed = flow4.Tick(0.1f, replacedObs);
            Check.True(replacedServed.despawn, "state replaced during Served: despawn");
            Check.Equal(DemandingFlowState.Idle, replacedServed.state, "Idle");
            Check.Equal(0f, flow4.CooldownRemaining, "no cooldown after a state replace");

            // state replaced while Cooldown: no despawn, Idle, cooldown dropped
            DemandingFlow flow5 = NewFlow();
            DemandingObservation obs5 = DemandObs("regular_1");
            flow5.Tick(1.5f, obs5);
            flow5.OnSpawnResult(false);
            Check.Equal(DemandingFlowState.Cooldown, flow5.State, "fixture: Cooldown");
            DemandingObservation replaced5 = BaseObs();
            replaced5.stateReplaced = true;
            DemandingStep replacedCooldown = flow5.Tick(0.1f, replaced5);
            Check.False(replacedCooldown.despawn, "state replaced in Cooldown: nothing to despawn");
            Check.Equal(DemandingFlowState.Idle, replacedCooldown.state, "Idle");
            Check.Equal(0f, flow5.CooldownRemaining, "cooldown dropped");

            // state replaced while Idle: no-op Idle
            DemandingFlow flow6 = NewFlow();
            DemandingObservation replaced6 = BaseObs();
            replaced6.stateReplaced = true;
            DemandingStep idle = flow6.Tick(0.1f, replaced6);
            Check.False(idle.spawn || idle.despawn, "state replaced in Idle: no side effects");
            Check.Equal(DemandingFlowState.Idle, idle.state, "Idle");
            Check.Equal(0f, flow6.CheckAccumulator, "accumulator reset");

            // the game disappears while Waiting: despawn + Idle
            DemandingObservation obs7;
            DemandingFlow flow7 = NewWaitingFlow(out obs7);
            DemandingObservation off = BaseObs();
            off.gameActive = false;
            DemandingStep lost = flow7.Tick(0.1f, off);
            Check.True(lost.despawn, "game inactive: despawn");
            Check.Equal(DemandingFlowReason.GameInactive, lost.reason, "reason GameInactive");
            Check.Equal(DemandingFlowState.Idle, lost.state, "Idle");
            Check.Equal(0f, flow7.CooldownRemaining, "no cooldown when the game disappears");

            // Reset keeps counters
            DemandingFlow resetFlow = NewWaitingFlow(out obs7);
            obs7.activeRegularDemanding = false;
            resetFlow.Tick(1.5f, obs7);
            DemandingStep afterReset = resetFlow.Tick(2.0f, obs7);
            Check.True(afterReset.despawn, "fixture: despawned");
            resetFlow.ResetFlow();
            Check.Equal(DemandingFlowState.Idle, resetFlow.State, "Reset -> Idle");
            Check.Equal(0f, resetFlow.CooldownRemaining, "Reset clears the cooldown");
            Check.Equal("", resetFlow.ActiveRegularId, "Reset clears the active id");
            Check.Equal(1, resetFlow.ServedCount, "Reset keeps ServedCount");
            Check.Equal(1, resetFlow.SpawnedCount, "Reset keeps SpawnedCount");
        }

        // ------------------------------------------------------------------ 9. city mismatch + PickRegularId

        private static void DemandingFlow_CityMismatch_NotAdmitted_PickRegularId()
        {
            // a demanding regular in another city is not admitted
            DemandingFlow flow = NewFlow();
            DemandingObservation other = BaseObs();
            other.currentCityId = "ashford";
            other.demandingRegularId = "regular_9";
            other.demandingCityId = "city_b";
            DemandingStep s1 = flow.Tick(1.5f, other);
            Check.Equal(DemandingFlowState.Idle, s1.state, "demanding regular from another city not admitted");
            Check.False(s1.spawn, "no spawn");
            Check.Equal(0f, flow.CheckAccumulator, "check consumed (throttled again)");

            // empty demanding id -> stays Idle
            DemandingStep s2 = flow.Tick(1.5f, BaseObs());
            Check.False(s2.spawn, "no demanding id: no spawn");
            Check.Equal(DemandingFlowState.Idle, flow.State, "Idle");

            // PickRegularId: first unrepresented demanding regular in the city
            List<RegularState> regulars = new List<RegularState>
            {
                null,
                new RegularState { id = "r1", cityId = "ashford", demanding = true },
                new RegularState { id = "r2", cityId = "ashford", demanding = false },
                new RegularState { id = "r3", cityId = "city_b", demanding = true },
                new RegularState { id = "", cityId = "ashford", demanding = true },
                new RegularState { id = "r4", cityId = "ashford", demanding = true },
                new RegularState { id = "r5", cityId = "ashford", demanding = true }
            };
            Check.Equal("r1", DemandingFlow.PickRegularId(regulars, "ashford", null), "first demanding in ashford");
            Check.Equal("r1", DemandingFlow.PickRegularId(regulars, "ashford", new List<string>()), "empty represented -> r1");
            Check.Equal("r4", DemandingFlow.PickRegularId(regulars, "ashford", new List<string> { "r1" }), "r1 represented -> r4");
            Check.Equal("r5", DemandingFlow.PickRegularId(regulars, "ashford", new List<string> { "r1", "r4", "r9" }), "r1+r4 represented -> r5");
            Check.Equal("", DemandingFlow.PickRegularId(regulars, "ashford", new List<string> { "r1", "r4", "r5" }), "all represented -> empty");
            Check.Equal("r3", DemandingFlow.PickRegularId(regulars, "city_b", null), "city_b -> r3");
            Check.Equal("", DemandingFlow.PickRegularId(regulars, "millport", null), "city with no demanding regulars -> empty");
            Check.Equal("", DemandingFlow.PickRegularId(regulars, "", null), "empty city -> empty");
            Check.Equal("", DemandingFlow.PickRegularId(regulars, null, null), "null city -> empty");
            Check.Equal("", DemandingFlow.PickRegularId(null, "ashford", null), "null list -> empty");
            Check.True(DemandingFlow.IsRepresented(new List<string> { "a", "b" }, "b"), "IsRepresented true");
            Check.False(DemandingFlow.IsRepresented(new List<string> { "a", "b" }, "c"), "IsRepresented false");
            Check.False(DemandingFlow.IsRepresented(null, "a"), "IsRepresented null list");
            Check.False(DemandingFlow.IsRepresented(new List<string> { "a" }, ""), "IsRepresented empty id");
        }

        // ------------------------------------------------------------------ 10. seed, nearest spot, copy

        private static void DemandingFlow_Seed_NearestSpot_And_Copy()
        {
            // deterministic per-regular seed (same regular = same body), non-negative
            int s1 = DemandingFlow.SeedForRegular("regular_1");
            int s1b = DemandingFlow.SeedForRegular("regular_1");
            int s2 = DemandingFlow.SeedForRegular("regular_2");
            Check.Equal(s1, s1b, "SeedForRegular deterministic");
            Check.True(s1 >= 0, "seed non-negative");
            Check.True(s2 >= 0, "seed2 non-negative");
            Check.True(s1 != s2, "different regular ids -> different seeds");
            Check.Equal(0, DemandingFlow.SeedForRegular(""), "empty id -> seed 0");
            Check.Equal(0, DemandingFlow.SeedForRegular(null), "null id -> seed 0");

            // nearest spot (planar, ties -> lowest index, NaN skipped)
            List<float> xs = new List<float> { 0f, 10f, 0f };
            List<float> zs = new List<float> { 0f, 0f, 10f };
            Check.Equal(1, DemandingFlow.NearestSpotIndex(9f, 1f, xs, zs), "nearest to (9,1) is spot 1");
            Check.Equal(2, DemandingFlow.NearestSpotIndex(1f, 9f, xs, zs), "nearest to (1,9) is spot 2");
            Check.Equal(0, DemandingFlow.NearestSpotIndex(0.1f, 0.1f, xs, zs), "nearest to (0.1,0.1) is spot 0");
            Check.Equal(0, DemandingFlow.NearestSpotIndex(-100f, -100f, xs, zs), "nearest to (-100,-100) is spot 0");
            List<float> tieX = new List<float> { 5f, -5f };
            List<float> tieZ = new List<float> { 0f, 0f };
            Check.Equal(0, DemandingFlow.NearestSpotIndex(0f, 0f, tieX, tieZ), "tie -> lowest index");
            List<float> nanX = new List<float> { float.NaN, 4f };
            List<float> nanZ = new List<float> { 0f, 4f };
            Check.Equal(1, DemandingFlow.NearestSpotIndex(0f, 0f, nanX, nanZ), "NaN spot skipped");
            Check.Equal(-1, DemandingFlow.NearestSpotIndex(0f, 0f, new List<float>(), new List<float>()), "no spots -> -1");
            Check.Equal(-1, DemandingFlow.NearestSpotIndex(0f, 0f, null, null), "null spots -> -1");
            Check.Equal(-1, DemandingFlow.NearestSpotIndex(0f, 0f, new List<float> { float.NaN }, new List<float> { float.NaN }), "all NaN -> -1");
            Check.Equal(1, DemandingFlow.NearestSpotIndex(9f, 1f, new List<float> { 0f, 10f, 99f }, zs), "mismatched lists use the shorter count");

            // copy
            Check.Equal("Regular", HandsPromptFormat.RegularFallbackTitle, "fallback regular title");
            Check.Equal("Regular 2", HandsPromptFormat.DemandingTitle("Regular 2"), "DemandingTitle keeps the name");
            Check.Equal("Regular 2", HandsPromptFormat.DemandingTitle("  Regular 2 "), "DemandingTitle trims");
            Check.Equal("Regular", HandsPromptFormat.DemandingTitle(""), "DemandingTitle blank -> Regular");
            Check.Equal("Regular", HandsPromptFormat.DemandingTitle("   "), "DemandingTitle spaces -> Regular");
            Check.Equal("Regular", HandsPromptFormat.DemandingTitle(null), "DemandingTitle null -> Regular");

            Check.Equal("Wants Heartland Green \u00B7 +20% tip", HandsPromptFormat.DemandingWantsLine("Heartland Green", 20), "wants line (herb)");
            Check.Equal("Wants Cellar Caps \u00B7 +20% tip", HandsPromptFormat.DemandingWantsLine("Cellar Caps", 20), "wants line (caps)");
            Check.Equal("Wants House Elixir \u00B7 +20% tip", HandsPromptFormat.DemandingWantsLine("House Elixir", 20), "wants line (elixir)");
            Check.Equal("Wants Pressed Blocks \u00B7 +20% tip", HandsPromptFormat.DemandingWantsLine("Pressed Blocks", 20), "wants line (blocks)");
            Check.Equal("Wants Heartland Green \u00B7 +15% tip", HandsPromptFormat.DemandingWantsLine("Heartland Green", 15), "wants line custom tip");
            Check.Equal("Wants Heartland Green", HandsPromptFormat.DemandingWantsLine("Heartland Green", 0), "tip 0 -> no suffix");
            Check.Equal("Wants Heartland Green", HandsPromptFormat.DemandingWantsLine("Heartland Green", -5), "negative tip -> no suffix");
            Check.Equal("Wants a fix \u00B7 +20% tip", HandsPromptFormat.DemandingWantsLine("", 20), "blank product -> a fix");
            Check.Equal("Wants a fix \u00B7 +20% tip", HandsPromptFormat.DemandingWantsLine(null, 20), "null product -> a fix");
            Check.Equal("Wants Heartland Green \u00B7 +20% tip", HandsPromptFormat.DemandingWantsLine("  Heartland Green ", 20), "wants line trims");

            // the subtitle fits the world-label subtitle cap (44) for every real product name
            string[] products = { "Heartland Green", "Cellar Caps", "House Elixir", "Pressed Blocks" };
            for (int i = 0; i < products.Length; i++)
            {
                string line = HandsPromptFormat.DemandingWantsLine(products[i], 20);
                Check.True(line.Length <= 44, "demand line <= 44 chars (" + line.Length + "): " + line);
                Check.Equal(line, WorldLabelFit.Subtitle(line), "demand line passes WorldLabelFit.Subtitle unchanged: " + line);
            }

            Check.Equal("too far", HandsPromptFormat.DemandingReasonTooFar, "too far reason");
            Check.Equal("timeout", HandsPromptFormat.DemandingReasonTimeout, "timeout reason");
            Check.Equal("Demanding regular 'Regular 2' gave up (timeout).", HandsPromptFormat.DemandingGaveUpLine("Regular 2", HandsPromptFormat.DemandingReasonTimeout), "gave-up line timeout");
            Check.Equal("Demanding regular 'Regular 2' gave up (too far).", HandsPromptFormat.DemandingGaveUpLine("Regular 2", HandsPromptFormat.DemandingReasonTooFar), "gave-up line too far");
            Check.Equal("Demanding regular 'Regular' gave up (timeout).", HandsPromptFormat.DemandingGaveUpLine("", HandsPromptFormat.DemandingReasonTimeout), "gave-up line blank name");
            Check.Equal("Demanding regular 'Regular' gave up (timeout).", HandsPromptFormat.DemandingGaveUpLine(null, null), "gave-up line nulls");
        }

        // ------------------------------------------------------------------ 11. static guards

        private static void DemandingFlow_Static_SourceGuards()
        {
            string flowSrc = ReadSource("Gameplay/AI/DemandingFlow.cs");
            string directorSrc = ReadSource("Gameplay/AI/DemandingCustomerDirector.cs");
            string formatSrc = ReadSource("Gameplay/Economy/HandsPromptFormat.cs");

            string flowCode = string.Join("\n", Array.FindAll(flowSrc.Split('\n'), line => !line.TrimStart().StartsWith("//")));
            string directorCode = string.Join("\n", Array.FindAll(directorSrc.Split('\n'), line => !line.TrimStart().StartsWith("//")));

            // the pure flow has no Unity dependency and no dice / clocks
            Check.False(flowCode.Contains("UnityEngine"), "DemandingFlow has no UnityEngine dependency");
            Check.False(flowCode.Contains("MonoBehaviour"), "DemandingFlow is not a MonoBehaviour");
            Check.False(flowCode.Contains("System.Random") || flowCode.Contains("new Random") || flowCode.Contains("DateTime") || flowCode.Contains("Guid") || flowCode.Contains("Stopwatch"), "DemandingFlow has no dice / wall clock");
            Check.True(flowSrc.Contains("public DemandingStep Tick(float dt, DemandingObservation obs)"), "DemandingFlow.Tick(dt, obs)");
            Check.True(flowSrc.Contains("public void OnSpawnResult(bool ok)"), "DemandingFlow.OnSpawnResult");
            Check.True(flowSrc.Contains("public static string PickRegularId("), "DemandingFlow.PickRegularId");
            Check.True(flowSrc.Contains("public static int SeedForRegular("), "DemandingFlow.SeedForRegular");
            Check.True(flowSrc.Contains("public static int NearestSpotIndex("), "DemandingFlow.NearestSpotIndex");
            Check.True(flowSrc.Contains("Idle = 0") && flowSrc.Contains("Spawning = 1") && flowSrc.Contains("Waiting = 2") && flowSrc.Contains("Served = 3") && flowSrc.Contains("Refused = 4") && flowSrc.Contains("Cooldown = 5"), "flow states present");

            // the director is a read-only MonoBehaviour: no Core writes, no dice / clocks
            Check.True(directorSrc.Contains("[DisallowMultipleComponent]") && directorSrc.Contains("public sealed class DemandingCustomerDirector : MonoBehaviour"), "director is a disallow-multiple MonoBehaviour");
            Check.True(directorCode.Contains("public sealed class DemandingCustomerBrain : NpcBrain"), "DemandingCustomerBrain : NpcBrain in the same file");
            Check.True(directorSrc.Contains("gm.DemandingRegular("), "polls GameManager.DemandingRegular(cityId)");
            Check.True(directorSrc.Contains("gm.Regulars"), "re-reads GameManager.Regulars");
            Check.True(directorSrc.Contains("RegularRules.FindRegular("), "reads the regular through RegularRules.FindRegular");
            Check.True(directorSrc.Contains("CharacterAssembler.SpawnCustomer("), "spawns a procedural customer body");
            Check.True(directorSrc.Contains("NameplateAttacher.Attach("), "sets the nameplate to the regular's display name");
            Check.True(directorSrc.Contains("WorldTitleTag") && directorSrc.Contains("WorldLabelDirector.Scan("), "adds the WorldTitleTag + scans the label");
            Check.True(directorSrc.Contains("HandsPromptFormat.DemandingWantsLine(") && directorSrc.Contains("HandsPromptFormat.DemandingGaveUpLine(") && directorSrc.Contains("HandsPromptFormat.DemandingTitle("), "copy routed through HandsPromptFormat");
            Check.True(directorSrc.Contains("GameEvents.OnStateReplaced += HandleStateReplaced") && directorSrc.Contains("GameEvents.OnStateReplaced -= HandleStateReplaced"), "subscribes/unsubscribes OnStateReplaced");
            Check.True(directorSrc.Contains("NpcState.Travel") || directorSrc.Contains("ChangeState(NpcState.Travel)"), "brain chases in NpcState.Travel");
            Check.True(directorSrc.Contains("ChangeState(NpcState.Work)"), "brain stops to demand in NpcState.Work");
            // NPC movement pass: the demanding regular turns smoothly to face the player (NpcBrain.FacePoint + NpcMovementRules.TurnStep) instead of snapping.
            Check.True(directorSrc.Contains("FacePoint(_player.position, dt)") && !directorCode.Contains("Quaternion.LookRotation("), "brain faces the player smoothly");
            Check.True(directorSrc.Contains("CustomerEffects"), "uses CustomerEffects for the happy reaction / optional effects");

            string[] forbidden = { ".demanding =", ".dependence =", ".lastServedTick =", "AddDirtyCash", "AddCleanCash", "AddHeat", "gm.Sell(", "TryCompleteDeal", "RegularRules.RecordSale", "AddProductUnits", "AddBottle", "System.Random", "new Random", "Random.", "DateTime", "Guid", "PlayerPrefs", "WorldEventTypes.", "lastDemandingRefusedTick" };
            for (int i = 0; i < forbidden.Length; i++)
            {
                Check.False(directorCode.Contains(forbidden[i]), "DemandingCustomerDirector code must not contain '" + forbidden[i] + "'");
                Check.False(flowCode.Contains(forbidden[i]), "DemandingFlow code must not contain '" + forbidden[i] + "'");
            }

            // copy lives in the pure formatter
            Check.True(formatSrc.Contains("public static string DemandingWantsLine(") && formatSrc.Contains("public static string DemandingTitle(") && formatSrc.Contains("public static string DemandingGaveUpLine("), "HandsPromptFormat demanding helpers present");
            Check.False(formatSrc.Contains("using Underlord.Core") || formatSrc.Contains("using UnityEngine"), "HandsPromptFormat stays pure BCL");
        }
    }
}
