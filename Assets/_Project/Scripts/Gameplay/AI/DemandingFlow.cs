using System;
using System.Collections.Generic;
using Underlord.Core;

namespace Underlord.Gameplay
{
    /// <summary>Phase of one demanding-regular visit (DemandingFlow, system 4 — customer preferences &amp; addiction).</summary>
    public enum DemandingFlowState
    {
        /// <summary>No demand active: polls the checkSeconds throttle for a demanding regular in the player's current city.</summary>
        Idle = 0,
        /// <summary>A demand was admitted (step.spawn): waiting for the director's OnSpawnResult(ok).</summary>
        Spawning = 1,
        /// <summary>The demanding NPC is in the street: the player can serve them (sell their favourite product / effect) or walk away.</summary>
        Waiting = 2,
        /// <summary>The regular was served (no longer demanding): happy reaction for reactionSeconds, then despawn.</summary>
        Served = 3,
        /// <summary>Patience ran out or the player got too far: angry gesture for reactionSeconds, then despawn.</summary>
        Refused = 4,
        /// <summary>No NPC active: waits cooldownSeconds before Idle may admit the next demand.</summary>
        Cooldown = 5
    }

    /// <summary>What the director should play on the active NPC this step (optional - the NPC is destroyed after the reaction window).</summary>
    public enum DemandingReaction
    {
        None = 0,
        Happy = 1,
        Angry = 2
    }

    /// <summary>Why the flow changed state this step.</summary>
    public enum DemandingFlowReason
    {
        None = 0,
        Spawn = 1,
        Served = 2,
        Timeout = 3,
        TooFar = 4,
        LeftCity = 5,
        RegularGone = 6,
        StateReplaced = 7,
        GameInactive = 8,
        SpawnFailed = 9
    }

    /// <summary>Read-only snapshot the director hands to the flow each Tick (built from GameManager / the regulars list / the player transform).</summary>
    public struct DemandingObservation
    {
        /// <summary>GameManager.Instance with State + player + Config present.</summary>
        public bool gameActive;
        /// <summary>GameEvents.OnStateReplaced fired since the last Tick (new game / load / travel).</summary>
        public bool stateReplaced;
        /// <summary>The player's current city id ("" without a game).</summary>
        public string currentCityId;
        /// <summary>Id of the first demanding regular in currentCityId that no slot represents yet, or "" (see DemandingFlow.PickRegularId).</summary>
        public string demandingRegularId;
        /// <summary>City of that regular (the current city).</summary>
        public string demandingCityId;
        /// <summary>The represented regular (flow.ActiveRegularId) still exists in GameManager.Regulars.</summary>
        public bool activeRegularExists;
        /// <summary>The represented regular is still demanding (false = served or cleared).</summary>
        public bool activeRegularDemanding;
        /// <summary>The player transform is available.</summary>
        public bool playerPresent;
        /// <summary>Planar (x/z) distance in metres between the active NPC and the player (0 when either is missing).</summary>
        public float distanceToPlayer;
    }

    /// <summary>What the director should do after a Tick: spawn / despawn the NPC, play a reaction (see step.state for the new phase).</summary>
    public struct DemandingStep
    {
        public DemandingFlowState state;
        public bool spawn;
        public bool despawn;
        public DemandingReaction reaction;
        public DemandingFlowReason reason;
        public string regularId;
        public string cityId;
    }

    /// <summary>
    /// Pure state machine for one demanding regular visit (system 4, docs/design/hands-loop.md §2.3).
    /// Engine- and Core-independent apart from the RegularState read in <see cref="PickRegularId"/>; no
    /// Unity types, no wall clock, no dice: every transition is a deterministic function of the injected
    /// dt + the <see cref="DemandingObservation"/> snapshot.
    ///
    ///   Idle --(checkSeconds throttle, demanding regular in the current city)--> Spawning (step.spawn)
    ///   Spawning --OnSpawnResult(true)--> Waiting   /  OnSpawnResult(false)--> Cooldown
    ///   Waiting --(throttle: regular no longer demanding)--> Served (step.reaction = Happy; ServedCount++)
    ///   Waiting --(throttle: regular gone from Regulars)--> Cooldown (despawn, RegularGone)
    ///   Waiting --(player city changed)--> Cooldown (despawn, LeftCity)
    ///   Waiting --(PatienceSeconds elapsed)--> Refused (reaction Angry, Timeout; RefusedCount++)
    ///   Waiting --(!playerPresent || distanceToPlayer > LoseDistance for LoseSeconds)--> Refused (Angry, TooFar)
    ///   Served / Refused --(ReactionSeconds)--> Cooldown (step.despawn)
    ///   Cooldown --(CooldownSeconds)--> Idle (CheckAccumulator restarts, so the next admission waits a full checkSeconds)
    ///   any state --observation.stateReplaced--> Idle (despawn when an NPC was active; cooldown dropped)
    ///   any state --!observation.gameActive--> Idle (despawn when an NPC was active; cooldown dropped)
    ///
    /// One instance owns ONE slot, so at most one demanding NPC is active per flow (the director runs
    /// maxDemandingActive slots, default 1 = one demanding NPC at a time). While a slot is Spawning /
    /// Waiting / Served / Refused its ActiveRegularId is "active" and PickRegularId must not hand the same
    /// regular to another slot.
    ///
    /// Timing rules: CheckSeconds is clamped to 1.0..2.0 s (the poll throttle); the Idle and Waiting checks
    /// happen only when the accumulator reaches CheckSeconds (a check resets the accumulator to 0, so checks
    /// are at most one per CheckSeconds and never more than one per Tick). A 0 / NaN / negative dt advances
    /// nothing. Threshold comparisons are inclusive (StateTime >= ReactionSeconds, PatienceTime >=
    /// PatienceSeconds, LoseTime >= LoseSeconds, distanceToPlayer > LoseDistance).
    /// </summary>
    public sealed class DemandingFlow
    {
        public const float MinCheckSeconds = 1f;
        public const float MaxCheckSeconds = 2f;
        public const float DefaultCheckSeconds = 1.5f;

        private float _checkSeconds = DefaultCheckSeconds;
        private float _cooldownSeconds = 30f;
        private float _patienceSeconds = 90f;
        private float _loseDistance = 12f;
        private float _loseSeconds = 20f;
        private float _reactionSeconds = 2f;
        private DemandingFlowReason _refuseReason = DemandingFlowReason.None;

        /// <summary>Poll throttle in seconds (clamped 1.0..2.0; NaN -> 1.5).</summary>
        public float CheckSeconds
        {
            get { return _checkSeconds; }
            set { _checkSeconds = ClampRange(value, MinCheckSeconds, MaxCheckSeconds, DefaultCheckSeconds); }
        }

        /// <summary>Seconds without an NPC after a despawn before Idle may admit the next demand (>= 0; NaN -> 30).</summary>
        public float CooldownSeconds
        {
            get { return _cooldownSeconds; }
            set { _cooldownSeconds = ClampMin(value, 0f, 30f); }
        }

        /// <summary>Seconds a demanding NPC waits to be served before giving up (>= 1; NaN -> 90).</summary>
        public float PatienceSeconds
        {
            get { return _patienceSeconds; }
            set { _patienceSeconds = ClampMin(value, 1f, 90f); }
        }

        /// <summary>Planar distance (metres) beyond which the lose timer runs (>= 1; NaN -> 12).</summary>
        public float LoseDistance
        {
            get { return _loseDistance; }
            set { _loseDistance = ClampMin(value, 1f, 12f); }
        }

        /// <summary>Seconds the player must stay beyond LoseDistance before the regular gives up (>= 0.1; NaN -> 20).</summary>
        public float LoseSeconds
        {
            get { return _loseSeconds; }
            set { _loseSeconds = ClampMin(value, 0.1f, 20f); }
        }

        /// <summary>Seconds the happy / angry reaction plays before the NPC despawns (>= 0; NaN -> 2).</summary>
        public float ReactionSeconds
        {
            get { return _reactionSeconds; }
            set { _reactionSeconds = ClampMin(value, 0f, 2f); }
        }

        /// <summary>Current phase (starts Idle).</summary>
        public DemandingFlowState State { get; private set; } = DemandingFlowState.Idle;

        /// <summary>Seconds spent in the current state (reset on every transition).</summary>
        public float StateTime { get; private set; }

        /// <summary>Seconds left of the post-despawn cooldown (0 outside Cooldown).</summary>
        public float CooldownRemaining { get; private set; }

        /// <summary>Seconds accumulated towards the next Idle / Waiting poll check.</summary>
        public float CheckAccumulator { get; private set; }

        /// <summary>Seconds the active regular has been waiting in the street (0 until Waiting starts).</summary>
        public float PatienceTime { get; private set; }

        /// <summary>Seconds the player has continuously been missing / beyond LoseDistance while Waiting.</summary>
        public float LoseTime { get; private set; }

        /// <summary>Id of the regular this slot represents ("" when no demand is active).</summary>
        public string ActiveRegularId { get; private set; } = "";

        /// <summary>City id the active regular belongs to ("" when no demand is active).</summary>
        public string ActiveCityId { get; private set; } = "";

        /// <summary>True while an NPC should exist for this slot (Spawning, Waiting, Served or Refused).</summary>
        public bool HasActiveNpc
        {
            get
            {
                return State == DemandingFlowState.Spawning || State == DemandingFlowState.Waiting
                    || State == DemandingFlowState.Served || State == DemandingFlowState.Refused;
            }
        }

        /// <summary>True while the demanding NPC is in the street waiting to be served.</summary>
        public bool IsWaiting { get { return State == DemandingFlowState.Waiting; } }

        /// <summary>Demands admitted and spawned successfully (OnSpawnResult(true)).</summary>
        public int SpawnedCount { get; private set; }

        /// <summary>Demands served (regular no longer demanding).</summary>
        public int ServedCount { get; private set; }

        /// <summary>Demands refused (timeout or too far).</summary>
        public int RefusedCount { get; private set; }

        /// <summary>Last refused regular id ("" before the first refusal; kept after Cooldown).</summary>
        public string LastRefusedRegularId { get; private set; } = "";

        /// <summary>Last served regular id ("" before the first serve).</summary>
        public string LastServedRegularId { get; private set; } = "";

        /// <summary>Reason of the last refusal (Timeout / TooFar; None before the first).</summary>
        public DemandingFlowReason LastRefuseReason { get { return _refuseReason; } }

        /// <summary>True when the last spawn attempt failed (OnSpawnResult(false)).</summary>
        public bool LastSpawnFailed { get; private set; }

        /// <summary>Clears the active demand, timers and cooldown back to Idle (counters / Last* are kept).</summary>
        public void ResetFlow()
        {
            State = DemandingFlowState.Idle;
            StateTime = 0f;
            CooldownRemaining = 0f;
            CheckAccumulator = 0f;
            PatienceTime = 0f;
            LoseTime = 0f;
            ActiveRegularId = "";
            ActiveCityId = "";
            _refuseReason = DemandingFlowReason.None;
        }

        /// <summary>
        /// Director answer to a step.spawn: true when the NPC was created (Spawning -> Waiting),
        /// false when it could not be (Spawning -> Cooldown for CooldownSeconds). Ignored unless State
        /// is Spawning.
        /// </summary>
        public void OnSpawnResult(bool ok)
        {
            if (State != DemandingFlowState.Spawning) return;
            if (ok)
            {
                State = DemandingFlowState.Waiting;
                StateTime = 0f;
                PatienceTime = 0f;
                LoseTime = 0f;
                CheckAccumulator = 0f;
                SpawnedCount++;
                LastSpawnFailed = false;
                return;
            }
            LastSpawnFailed = true;
            EnterCooldown(true);
        }

        /// <summary>Advances the state machine by <paramref name="dt"/> seconds and returns what the director should do.</summary>
        public DemandingStep Tick(float dt, DemandingObservation obs)
        {
            DemandingStep step = new DemandingStep();
            step.reason = DemandingFlowReason.None;
            step.regularId = ActiveRegularId ?? "";
            step.cityId = ActiveCityId ?? "";

            float safeDt = (dt > 0f && !float.IsNaN(dt) && !float.IsInfinity(dt)) ? dt : 0f;
            StateTime += safeDt;

            if (obs.stateReplaced)
            {
                bool had = HasActiveNpc;
                ResetFlow();
                step.despawn = had;
                step.reason = had ? DemandingFlowReason.StateReplaced : DemandingFlowReason.None;
                step.state = State;
                return step;
            }

            if (!obs.gameActive)
            {
                bool had = HasActiveNpc;
                ResetFlow();
                step.despawn = had;
                step.reason = had ? DemandingFlowReason.GameInactive : DemandingFlowReason.None;
                step.state = State;
                return step;
            }

            switch (State)
            {
                case DemandingFlowState.Idle:
                    CheckAccumulator += safeDt;
                    if (CheckAccumulator < _checkSeconds) break;
                    CheckAccumulator = 0f;
                    if (string.IsNullOrEmpty(obs.demandingRegularId)) break;
                    string city = string.IsNullOrEmpty(obs.demandingCityId) ? (obs.currentCityId ?? "") : obs.demandingCityId;
                    if (!string.IsNullOrEmpty(obs.currentCityId) && !string.Equals(city, obs.currentCityId, StringComparison.Ordinal)) break;
                    ActiveRegularId = obs.demandingRegularId ?? "";
                    ActiveCityId = city ?? "";
                    State = DemandingFlowState.Spawning;
                    StateTime = 0f;
                    PatienceTime = 0f;
                    LoseTime = 0f;
                    step.spawn = true;
                    step.reason = DemandingFlowReason.Spawn;
                    step.regularId = ActiveRegularId;
                    step.cityId = ActiveCityId;
                    break;

                case DemandingFlowState.Spawning:
                    // Waits for OnSpawnResult; the director calls it synchronously after step.spawn.
                    break;

                case DemandingFlowState.Waiting:
                    PatienceTime += safeDt;
                    bool beyond = !obs.playerPresent || obs.distanceToPlayer > _loseDistance;
                    if (beyond) LoseTime += safeDt; else LoseTime = 0f;

                    CheckAccumulator += safeDt;
                    bool checkDue = CheckAccumulator >= _checkSeconds;
                    if (checkDue)
                    {
                        CheckAccumulator = 0f;
                        if (!obs.activeRegularExists)
                        {
                            step.despawn = true;
                            step.reason = DemandingFlowReason.RegularGone;
                            EnterCooldown(true);
                            break;
                        }
                        if (!obs.activeRegularDemanding)
                        {
                            LastServedRegularId = ActiveRegularId ?? "";
                            ServedCount++;
                            State = DemandingFlowState.Served;
                            StateTime = 0f;
                            step.reaction = DemandingReaction.Happy;
                            step.reason = DemandingFlowReason.Served;
                            break;
                        }
                    }

                    if (!string.Equals(obs.currentCityId ?? "", ActiveCityId ?? "", StringComparison.Ordinal))
                    {
                        step.despawn = true;
                        step.reason = DemandingFlowReason.LeftCity;
                        EnterCooldown(true);
                        break;
                    }

                    if (PatienceTime >= _patienceSeconds)
                    {
                        EnterRefused(DemandingFlowReason.Timeout, ref step);
                        break;
                    }
                    if (LoseTime >= _loseSeconds)
                    {
                        EnterRefused(DemandingFlowReason.TooFar, ref step);
                        break;
                    }
                    break;

                case DemandingFlowState.Served:
                case DemandingFlowState.Refused:
                    if (StateTime >= _reactionSeconds)
                    {
                        step.despawn = true;
                        step.reason = State == DemandingFlowState.Served
                            ? DemandingFlowReason.Served
                            : (_refuseReason == DemandingFlowReason.None ? DemandingFlowReason.Timeout : _refuseReason);
                        EnterCooldown(true);
                    }
                    break;

                case DemandingFlowState.Cooldown:
                    CooldownRemaining -= safeDt;
                    if (CooldownRemaining <= 0f)
                    {
                        CooldownRemaining = 0f;
                        State = DemandingFlowState.Idle;
                        StateTime = 0f;
                        CheckAccumulator = 0f;
                    }
                    break;
            }

            step.state = State;
            return step;
        }

        private void EnterRefused(DemandingFlowReason reason, ref DemandingStep step)
        {
            _refuseReason = reason;
            LastRefusedRegularId = ActiveRegularId ?? "";
            RefusedCount++;
            State = DemandingFlowState.Refused;
            StateTime = 0f;
            step.reaction = DemandingReaction.Angry;
            step.reason = reason;
        }

        private void EnterCooldown(bool clearActive)
        {
            State = DemandingFlowState.Cooldown;
            StateTime = 0f;
            CooldownRemaining = _cooldownSeconds;
            CheckAccumulator = 0f;
            PatienceTime = 0f;
            LoseTime = 0f;
            if (clearActive)
            {
                ActiveRegularId = "";
                ActiveCityId = "";
                _refuseReason = DemandingFlowReason.None;
            }
        }

        // ------------------------------------------------------------------ pure helpers

        /// <summary>
        /// Id of the first demanding regular in <paramref name="cityId"/> (list order) whose id is not in
        /// <paramref name="representedIds"/>, else "". Null-safe; the id/city comparisons are ordinal.
        /// </summary>
        public static string PickRegularId(IReadOnlyList<RegularState> regulars, string cityId, IList<string> representedIds)
        {
            if (regulars == null || string.IsNullOrEmpty(cityId)) return "";
            for (int i = 0; i < regulars.Count; i++)
            {
                RegularState r = regulars[i];
                if (r == null || !r.demanding) continue;
                if (string.IsNullOrEmpty(r.id)) continue;
                if (!string.Equals(r.cityId, cityId, StringComparison.Ordinal)) continue;
                if (IsRepresented(representedIds, r.id)) continue;
                return r.id;
            }
            return "";
        }

        /// <summary>True when <paramref name="id"/> is in <paramref name="ids"/> (ordinal; null-safe).</summary>
        public static bool IsRepresented(IList<string> ids, string id)
        {
            if (ids == null || string.IsNullOrEmpty(id)) return false;
            for (int i = 0; i < ids.Count; i++)
            {
                if (string.Equals(ids[i], id, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        /// <summary>
        /// Deterministic non-negative seed for a regular id (FNV-1a 32-bit, masked to 31 bits) so the same
        /// regular always gets the same generated customer body; 0 for a null / empty id.
        /// </summary>
        public static int SeedForRegular(string regularId)
        {
            if (string.IsNullOrEmpty(regularId)) return 0;
            unchecked
            {
                uint hash = 2166136261u;
                for (int i = 0; i < regularId.Length; i++)
                {
                    hash ^= regularId[i];
                    hash *= 16777619u;
                }
                return (int)(hash & 0x7fffffffu);
            }
        }

        /// <summary>
        /// Index of the spot nearest to (x, z) by planar squared distance (ties -> lowest index); -1 for no
        /// spots. Entries with a NaN coordinate are skipped; all-NaN -> -1.
        /// </summary>
        public static int NearestSpotIndex(float x, float z, IList<float> spotX, IList<float> spotZ)
        {
            if (spotX == null || spotZ == null) return -1;
            int count = spotX.Count < spotZ.Count ? spotX.Count : spotZ.Count;
            int best = -1;
            double bestDistance = double.MaxValue;
            for (int i = 0; i < count; i++)
            {
                float sx = spotX[i];
                float sz = spotZ[i];
                if (float.IsNaN(sx) || float.IsNaN(sz) || float.IsInfinity(sx) || float.IsInfinity(sz)) continue;
                double dx = (double)sx - x;
                double dz = (double)sz - z;
                double d = dx * dx + dz * dz;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = i;
                }
            }
            return best;
        }

        private static float ClampRange(float value, float min, float max, float fallback)
        {
            if (float.IsNaN(value)) return fallback;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static float ClampMin(float value, float min, float fallback)
        {
            if (float.IsNaN(value)) return fallback;
            return value < min ? min : value;
        }
    }
}
