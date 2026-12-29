using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;

namespace Underlord.Gameplay
{
    /// <summary>Phase of the roadside checkpoint runtime (CheckpointFlow, system 8 — law enforcement).</summary>
    public enum CheckpointFlowState
    {
        /// <summary>No checkpoint in the street: polls on the checkSeconds throttle whether one should spawn.</summary>
        Idle = 0,
        /// <summary>A checkpoint stands (troopers + search prompt): until despawnSeconds, city change, jail, state replace or game loss.</summary>
        Active = 1,
        /// <summary>Post-despawn cooldown (cooldownSeconds) before Idle may spawn the next checkpoint.</summary>
        Cooldown = 2
    }

    /// <summary>Why the flow changed state this step.</summary>
    public enum CheckpointFlowReason
    {
        None = 0,
        Forced = 1,
        StreetRoll = 2,
        Timeout = 3,
        LeftCity = 4,
        Jailed = 5,
        StateReplaced = 6,
        GameInactive = 7
    }

    /// <summary>Read-only snapshot the spawner hands to the pure flow each Tick (built from GameManager / the player transform).</summary>
    public struct CheckpointObservation
    {
        /// <summary>GameManager.Instance with State + player + Config present.</summary>
        public bool gameActive;
        /// <summary>GameEvents.OnStateReplaced fired since the last Tick (new game / load / travel).</summary>
        public bool stateReplaced;
        /// <summary>True while the player is jailed (GameManager.IsJailed): no checkpoint while jailed; an active one closes.</summary>
        public bool jailed;
        /// <summary>GameManager.InvestigationState ("clear" / "investigating" / "under_arrest" / "wanted" / "wanted_dead_or_alive"; "" without a game).</summary>
        public string investigationState;
        /// <summary>The player's current city id ("" without a game).</summary>
        public string cityId;
        /// <summary>The player transform is available.</summary>
        public bool playerPresent;
        /// <summary>Planar (x/z) distance in metres from the active checkpoint root to the player (0 when either is missing).</summary>
        public float distanceToPlayer;
    }

    /// <summary>What the spawner should do after a Tick.</summary>
    public struct CheckpointStep
    {
        public CheckpointFlowState state;
        public bool spawn;
        public bool despawn;
        /// <summary>True while a warrant is out (wanted / wanted_dead_or_alive) and the player is outside SearchRange: the two troopers walk toward the player.</summary>
        public bool chase;
        /// <summary>True while the player is within SearchRange of the active checkpoint: the search prompt is available.</summary>
        public bool promptActive;
        public string checkpointId;
        public string cityId;
        public CheckpointFlowReason reason;
    }

    /// <summary>
    /// Pure state machine for the roadside checkpoint runtime (system 8, docs/design/hands-loop.md §3.2;
    /// Sal's Wave E Core: InvestigationRules / GameManager.InvestigationState / ResolveFrisk /
    /// TryAssaultOfficer). Engine-free: no Unity types, no wall clock, no dice — every transition is a
    /// deterministic function of the injected dt, the <see cref="CheckpointObservation"/> snapshot and
    /// the public tunables below.
    ///
    ///   Idle --(checkSeconds throttle, not jailed)--> Active (step.spawn) when the state FORCES a
    ///        checkpoint: investigationState is investigating, wanted or wanted_dead_or_alive
    ///        (under_arrest is jailed, so no checkpoint there), OR a deterministic street roll hits:
    ///        StreetRoll(cityId, CheckCount, StreetChancePerMille) (default 60 per mille = 6 % per check
    ///        when clear / under_arrest-out-of-jail). The roll uses an FNV-1a hash of
    ///        "<city>#checkpoint#<checkCount>" (no dice).
    ///   Active --(ActiveTime >= DespawnSeconds)--> Cooldown (despawn, Timeout)
    ///   Active --(cityId changed)--> Cooldown (despawn, LeftCity)
    ///   Active --(jailed)--> Cooldown (despawn, Jailed; Core books the suspect)
    ///   Cooldown --(CooldownSeconds)--> Idle (accumulator restarts: next spawn needs a full CheckSeconds)
    ///   any state --observation.stateReplaced--> Idle (despawn when active; cooldown dropped)
    ///   any state --!observation.gameActive--> Idle (despawn when active; cooldown dropped)
    ///
    /// While Active the flow exposes the two engagement flags the spawner applies:
    ///   promptActive : playerPresent && distanceToPlayer <= SearchRange (search prompt available;
    ///                  the spawner stops the troopers, faces the player and enables the SearchInteractable)
    ///   chase        : IsWantedState(investigationState) && !promptActive (wanted /
    ///                  wanted_dead_or_alive: the same two trooper bodies walk toward the player)
    /// An investigating checkpoint stands its ground (no chase) until the warrant escalates or the
    /// player steps into SearchRange.
    ///
    /// One instance owns ONE checkpoint (cap 1 standing at a time). OnSpawnResult(false) puts an
    /// Active flow straight into Cooldown (spawn could not create the bodies — avoids retry storms).
    /// A 0 / NaN / negative dt advances nothing; thresholds are inclusive except distanceToPlayer
    /// (<= SearchRange is in range).
    /// </summary>
    public sealed class CheckpointFlow
    {
        public const string CheckpointIdPrefix = "checkpoint_";

        private float _checkSeconds = 1.5f;
        private float _despawnSeconds = 90f;
        private float _cooldownSeconds = 30f;
        private float _searchRange = 3f;
        private int _streetChancePerMille = 60;

        /// <summary>Seconds between Idle polls (<see cref="CheckpointSpawner"/> checkSeconds; clamped >= 0.5; NaN -> 1.5).</summary>
        public float CheckSeconds
        {
            get { return _checkSeconds; }
            set { _checkSeconds = ClampMin(value, 0.5f, 1.5f); }
        }

        /// <summary>Seconds a checkpoint stands before it closes (>= 1; NaN -> 90).</summary>
        public float DespawnSeconds
        {
            get { return _despawnSeconds; }
            set { _despawnSeconds = ClampMin(value, 1f, 90f); }
        }

        /// <summary>Seconds without a checkpoint after a despawn before Idle may spawn the next one (>= 0; NaN -> 30).</summary>
        public float CooldownSeconds
        {
            get { return _cooldownSeconds; }
            set { _cooldownSeconds = ClampMin(value, 0f, 30f); }
        }

        /// <summary>Distance (metres, planar) within which the search prompt is active and the troopers stop chasing (>= 0.5; NaN -> 3).</summary>
        public float SearchRange
        {
            get { return _searchRange; }
            set { _searchRange = ClampMin(value, 0.5f, 3f); }
        }

        /// <summary>Street-checkpoint chance per Idle check, per mille (0..1000; NaN -> 60). 0 = only forced spawns; 1000 = every check.</summary>
        public int StreetChancePerMille
        {
            get { return _streetChancePerMille; }
            set { _streetChancePerMille = value < 0 ? 0 : (value > 1000 ? 1000 : value); }
        }

        /// <summary>Current phase (starts Idle).</summary>
        public CheckpointFlowState State { get; private set; } = CheckpointFlowState.Idle;

        /// <summary>Seconds spent in the current state (reset on every transition).</summary>
        public float StateTime { get; private set; }

        /// <summary>Seconds accumulated towards the next Idle poll.</summary>
        public float CheckAccumulator { get; private set; }

        /// <summary>Seconds the active checkpoint has stood (reset when it spawns).</summary>
        public float ActiveTime { get; private set; }

        /// <summary>Seconds left of the post-despawn cooldown (0 outside Cooldown).</summary>
        public float CooldownRemaining { get; private set; }

        /// <summary>Idle polls performed so far (feeds StreetRoll's deterministic check index).</summary>
        public int CheckCount { get; private set; }

        /// <summary>Checkpoints admitted so far (ids are checkpoint_1, checkpoint_2, ...).</summary>
        public int SpawnedCount { get; private set; }

        /// <summary>True when the last spawn was forced by the investigation state (not a street roll).</summary>
        public bool SpawnForced { get; private set; }

        /// <summary>Id of the active checkpoint ("checkpoint_1", ...; "" when not Active).</summary>
        public string CheckpointId { get; private set; } = "";

        /// <summary>City the active checkpoint stands in ("" when not Active).</summary>
        public string ActiveCityId { get; private set; } = "";

        /// <summary>True while a checkpoint is standing (State == Active).</summary>
        public bool HasActive { get { return State == CheckpointFlowState.Active; } }

        /// <summary>True while the player is within SearchRange of the active checkpoint (step.promptActive).</summary>
        public bool PromptActive { get; private set; }

        /// <summary>True while wanted / wanted_dead_or_alive and the player is outside SearchRange (step.chase).</summary>
        public bool Pursue { get; private set; }

        /// <summary>Clears the active checkpoint, timers and cooldown back to Idle (CheckCount / SpawnedCount are kept).</summary>
        public void ResetFlow()
        {
            State = CheckpointFlowState.Idle;
            StateTime = 0f;
            CheckAccumulator = 0f;
            ActiveTime = 0f;
            CooldownRemaining = 0f;
            CheckpointId = "";
            ActiveCityId = "";
            SpawnForced = false;
            PromptActive = false;
            Pursue = false;
        }

        /// <summary>
        /// Spawner answer to a step.spawn: true keeps the checkpoint standing, false puts an Active flow
        /// straight into Cooldown (the bodies could not be created). Ignored unless State is Active.
        /// </summary>
        public void OnSpawnResult(bool ok)
        {
            if (State != CheckpointFlowState.Active || ok) return;
            EnterCooldown();
        }

        /// <summary>
        /// Ends the standing checkpoint early (the spawner despawns it right away) and enters Cooldown.
        /// Used when a search resolves (clean pass / arrest booked): the troopers step off instead of
        /// standing in the player's way with a prompt that can never change. No-op unless State is Active.
        /// </summary>
        public bool EndActiveEarly()
        {
            if (State != CheckpointFlowState.Active) return false;
            EnterCooldown();
            return true;
        }

        /// <summary>Advances the state machine by <paramref name="dt"/> seconds and returns what the spawner should do.</summary>
        public CheckpointStep Tick(float dt, CheckpointObservation obs)
        {
            CheckpointStep step = new CheckpointStep();
            step.reason = CheckpointFlowReason.None;
            step.checkpointId = CheckpointId ?? "";
            step.cityId = ActiveCityId ?? "";

            float safeDt = (dt > 0f && !float.IsNaN(dt) && !float.IsInfinity(dt)) ? dt : 0f;
            StateTime += safeDt;

            if (obs.stateReplaced)
            {
                bool had = HasActive;
                ResetFlow();
                step.despawn = had;
                step.reason = had ? CheckpointFlowReason.StateReplaced : CheckpointFlowReason.None;
                step.state = State;
                return step;
            }

            if (!obs.gameActive)
            {
                bool had = HasActive;
                ResetFlow();
                step.despawn = had;
                step.reason = had ? CheckpointFlowReason.GameInactive : CheckpointFlowReason.None;
                step.state = State;
                return step;
            }

            switch (State)
            {
                case CheckpointFlowState.Idle:
                    CheckAccumulator += safeDt;
                    if (CheckAccumulator < _checkSeconds) break;
                    CheckAccumulator = 0f;
                    CheckCount++;
                    if (obs.jailed) break;
                    bool forced = IsForcedState(obs.investigationState);
                    bool street = !forced && StreetRoll(obs.cityId, CheckCount, _streetChancePerMille);
                    if (!forced && !street) break;
                    State = CheckpointFlowState.Active;
                    StateTime = 0f;
                    ActiveTime = 0f;
                    SpawnedCount++;
                    CheckpointId = CheckpointIdPrefix + SpawnedCount.ToString(CultureInfo.InvariantCulture);
                    ActiveCityId = obs.cityId ?? "";
                    SpawnForced = forced;
                    step.spawn = true;
                    step.reason = forced ? CheckpointFlowReason.Forced : CheckpointFlowReason.StreetRoll;
                    step.checkpointId = CheckpointId;
                    step.cityId = ActiveCityId;
                    break;

                case CheckpointFlowState.Active:
                    ActiveTime += safeDt;
                    if (!string.Equals(obs.cityId ?? "", ActiveCityId ?? "", StringComparison.Ordinal))
                    {
                        step.despawn = true;
                        step.reason = CheckpointFlowReason.LeftCity;
                        EnterCooldown();
                        break;
                    }
                    if (obs.jailed)
                    {
                        step.despawn = true;
                        step.reason = CheckpointFlowReason.Jailed;
                        EnterCooldown();
                        break;
                    }
                    if (ActiveTime >= _despawnSeconds)
                    {
                        step.despawn = true;
                        step.reason = CheckpointFlowReason.Timeout;
                        EnterCooldown();
                    }
                    break;

                case CheckpointFlowState.Cooldown:
                    CooldownRemaining -= safeDt;
                    if (CooldownRemaining <= 0f)
                    {
                        CooldownRemaining = 0f;
                        State = CheckpointFlowState.Idle;
                        StateTime = 0f;
                        CheckAccumulator = 0f;
                        PromptActive = false;
                        Pursue = false;
                    }
                    break;
            }

            if (State == CheckpointFlowState.Active)
            {
                bool inRange = obs.playerPresent && obs.distanceToPlayer <= _searchRange;
                PromptActive = inRange;
                Pursue = IsWantedState(obs.investigationState) && !inRange;
                step.promptActive = PromptActive;
                step.chase = Pursue;
            }
            else
            {
                PromptActive = false;
                Pursue = false;
            }

            step.state = State;
            return step;
        }

        private void EnterCooldown()
        {
            State = CheckpointFlowState.Cooldown;
            StateTime = 0f;
            CooldownRemaining = _cooldownSeconds;
            CheckAccumulator = 0f;
            ActiveTime = 0f;
            CheckpointId = "";
            ActiveCityId = "";
            SpawnForced = false;
            PromptActive = false;
            Pursue = false;
        }

        // ------------------------------------------------------------------ pure helpers

        /// <summary>True when the investigation state forces a checkpoint: investigating, wanted or wanted_dead_or_alive (Core ids).</summary>
        public static bool IsForcedState(string investigationState)
        {
            string st = InvestigationStates.Normalise(investigationState);
            return st == InvestigationStates.Investigating || st == InvestigationStates.Wanted || st == InvestigationStates.WantedDeadOrAlive;
        }

        /// <summary>True for the two warrant states (wanted / wanted_dead_or_alive): the troopers pursue the player.</summary>
        public static bool IsWantedState(string investigationState)
        {
            string st = InvestigationStates.Normalise(investigationState);
            return st == InvestigationStates.Wanted || st == InvestigationStates.WantedDeadOrAlive;
        }

        /// <summary>
        /// Deterministic street-checkpoint roll: FNV-1a of "&lt;cityId&gt;#checkpoint#&lt;checkIndex&gt;" mod 1000
        /// &lt; chancePerMille (0 = never, 1000 = always). No dice; null/empty city hashes as "".
        /// </summary>
        public static bool StreetRoll(string cityId, int checkIndex, int chancePerMille)
        {
            if (chancePerMille <= 0) return false;
            if (chancePerMille >= 1000) return true;
            uint hash = Fnv1a((cityId ?? "") + "#checkpoint#" + checkIndex.ToString(CultureInfo.InvariantCulture));
            return (int)(hash % 1000u) < chancePerMille;
        }

        /// <summary>
        /// Index of the spot nearest to (x, z) by planar squared distance, ignoring entries farther than
        /// maxDistance (<= 0 = no limit); ties -> lowest index; NaN / Infinity coordinates skipped; -1 when
        /// none qualifies or the lists are null / empty.
        /// </summary>
        public static int NearestSpotIndex(float x, float z, IList<float> spotX, IList<float> spotZ, float maxDistance)
        {
            if (spotX == null || spotZ == null) return -1;
            int count = spotX.Count < spotZ.Count ? spotX.Count : spotZ.Count;
            double limit = maxDistance > 0f ? (double)maxDistance * maxDistance : double.MaxValue;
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
                if (d > limit) continue;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = i;
                }
            }
            return best;
        }

        /// <summary>FNV-1a 32-bit hash of a string (deterministic across runs and platforms).</summary>
        public static uint Fnv1a(string text)
        {
            unchecked
            {
                uint hash = 2166136261u;
                if (text != null)
                {
                    for (int i = 0; i < text.Length; i++)
                    {
                        hash ^= text[i];
                        hash *= 16777619u;
                    }
                }
                return hash;
            }
        }

        private static float ClampMin(float value, float min, float fallback)
        {
            if (float.IsNaN(value)) return fallback;
            return value < min ? min : value;
        }
    }
}
