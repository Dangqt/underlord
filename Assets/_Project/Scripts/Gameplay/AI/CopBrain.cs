using System;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Beat cop on night patrol (plan.html section 05/07: "cop archetype on night patrol",
    /// 2 night cops at Heat >= 40). Presentation only: CopSpawner decides how many exist from
    /// LawSim.NightCopCount and calls RequestStop() when Core logs the night cop stop; the fine
    /// and Heat -20 are Core's (LawSim.Tick) and are never computed here.
    ///
    ///   Idle   - pause at the current waypoint (waypointPauseSec), then Travel to the next one
    ///   Travel - walking to waypoints[_waypointIndex]; on arrival the index steps (ping-pong or
    ///            loop) and the cop pauses in Idle again
    ///   Work   - the "stop": stands still for stopDurationSec with animator bool stopBoolParam
    ///            set; then resumes the patrol in Idle
    ///   Leave  - BeginLeave(): walks to exitPoint (or straight out when none) and raises
    ///            LeaveCompleted so CopSpawner can pool it (dawn / Heat dropped / city change)
    ///
    /// Movement feel (NPC movement pass): Travel lets the NavMeshAgent face the walking direction
    /// (angularSpeed 420, acceleration 9 from NpcBrain); the Idle pause at each waypoint plays the
    /// cheap idle look-around and turns smoothly toward the next waypoint in the second half of
    /// the pause (ping-pong ends turn around instead of snapping); Work turns to face a nearby
    /// player (else looks around). The cop yields to a player standing in its way while walking.
    ///
    /// Wanted intersection scan (AAA Wave 5, additive, patrol Idle only): while the player is
    /// wanted (InvestigationProbe.IsWanted) a cop pausing at a patrol waypoint (Idle with a
    /// route) occasionally holds the pause 1.2..2.0 s and slowly sweeps its visual yaw +/-35..50
    /// deg (AmbientTownRules.CopScanYaw over the pause, roll from CopScanDuration/Amplitude,
    /// trigger every CopScanInterval 6..10 s via ShouldCopScan). The sweep is applied as an
    /// additive LOCAL rotation on the cop's character child (scanVisual, else the first child,
    /// else the root - restored exactly on exit) while the root / NavMeshAgent stays still and
    /// neither FacePoint nor IdleLookAround runs, so root navigation is never fought. It yields
    /// immediately when the wanted flag clears or the player steps within scanYieldRange (3 m),
    /// never runs in Travel / Work (stop / arrest) / Leave, and never touches the strobe path.
    ///
    /// VFX (VfxSpawner, Resources/VFX/*; all silent no-ops while the prefabs are absent):
    ///   VFX_PoliceStrobe - attached once to this cop at strobeOffset (0, 1.9, 0) while the cop
    ///            holds a stop (Work) OR while the player is wanted (wanted /
    ///            wanted_dead_or_alive in Core's investigationState = "patrol with a warrant
    ///            out"); stopped when neither holds or on Leave. Scale comes from
    ///            AmbientTownRules.StrobeScaleFor(wanted): 1.0 on normal patrol / hold, 1.35
    ///            while wanted (emphasis; VfxSpawner has no runtime scale setter, so the emitter
    ///            is re-attached only when that scale flips, never per frame). Re-checked on
    ///            every state change and polled at strobePollSec (0.5 s) while patrolling -
    ///            never per frame work beyond the poll check. The emitter dies with the cop
    ///            (child of transform). Cops have no vehicle / headlight object (procedural cops
    ///            are a wrapper root + Character_Cop_<Name> child), so the strobe is the whole
    ///            wanted / incident light emphasis; no new scene objects or lights are created.
    /// (The ambient street-lamp dust dressing moved out of this brain into
    /// CityRuntimeBinder.EnsureAmbientTown - one attach per lamp head when the gameplay scene
    /// becomes active, independent of how many cops are pooled or spawned.)
    /// </summary>
    public sealed class CopBrain : NpcBrain
    {
        [Header("Night patrol")]
        [Tooltip("Patrol route, in order. Empty: the cop idles in place.")]
        [SerializeField] private Transform[] waypoints = new Transform[0];
        [Tooltip("True: A -> B -> A. False: A -> B -> A loop.")]
        [SerializeField] private bool pingPong = true;
        [Tooltip("Waypoint index a freshly placed cop heads for first (CopSpawner offsets extra cops along the route).")]
        [SerializeField] private int startWaypointIndex = 0;
        [Tooltip("Seconds to pause at each waypoint (also the pause before the first move).")]
        [SerializeField] private float waypointPauseSec = 1.5f;

        [Header("Stop (presentation only - LawSim owns the fine and Heat -20)")]
        [Tooltip("Seconds a RequestStop() holds the cop before it resumes the patrol.")]
        [SerializeField] private float stopDurationSec = 3f;
        [Tooltip("Where a Leaving cop walks before it is pooled. Empty: pooled on the next tick.")]
        [SerializeField] private Transform exitPoint;
        [Tooltip("Optional animator; stopBoolParam is set true in Work and false otherwise.")]
        [SerializeField] private Animator animator;
        [SerializeField] private string stopBoolParam = "Stopping";
        [Tooltip("While holding a stop (Work): planar distance (m) to the player within which the cop turns to face them; farther away it looks around idly.")]
        [SerializeField] private float stopFaceRange = 4f;

        [Header("VFX (presentation only; Resources/VFX/*)")]
        [Tooltip("Local offset from the cop root where VFX_PoliceStrobe attaches (above the head).")]
        [SerializeField] private Vector3 strobeOffset = new Vector3(0f, 1.9f, 0f);
        [Tooltip("Seconds between wanted-state checks for the strobe while patrolling (cheap poll, not per frame).")]
        [SerializeField] private float strobePollSec = 0.5f;

        [Header("Wanted scan pause (patrol only, presentation)")]
        [Tooltip("Player distance (m): an active scan yields immediately when the player steps closer than this.")]
        [SerializeField] private float scanYieldRange = AmbientTownRules.CopScanPlayerClearance;
        [Tooltip("Optional character child whose local rotation carries the additive scan sweep. Empty: first child transform, else this transform.")]
        [SerializeField] private Transform scanVisual;

        private int _waypointIndex;
        private int _direction = 1;
        private bool _leaveReached;
        private bool _leaveUnreachable;

        // VFX state: strobe instance (child of this transform) and the scale it was attached at.
        private GameObject _strobe;
        private float _strobeScale;
        private float _nextStrobePoll;

        // Wanted scan state: pause timer, rolled sweep params, cooldown clock and visual pivot.
        private bool _scanning;
        private float _scanElapsed;
        private float _scanDuration;
        private float _scanAmplitude;
        private int _scanIndex;
        private float _sinceScan;
        private Transform _scanPivot;
        private bool _scanPivotResolved;
        private Quaternion _scanPivotBase;

        /// <summary>Raised once when a Leaving cop reaches its exit (or cannot walk) and should be pooled.</summary>
        public event Action<CopBrain> LeaveCompleted;

        /// <summary>True while the cop is holding a stop (Work state).</summary>
        public bool IsStopping { get { return State == NpcState.Work; } }

        public int CurrentWaypointIndex { get { return _waypointIndex; } }

        public int WaypointCount { get { return waypoints != null ? waypoints.Length : 0; } }

        public int DefaultStartWaypointIndex { get { return startWaypointIndex; } }

        protected override void OnAwake()
        {
            _waypointIndex = ClampIndex(startWaypointIndex, WaypointCount);
            ChangeState(NpcState.Idle);
        }

        /// <summary>
        /// Cold-load deferred agent is ready again (T-058): re-issue the destination of the
        /// current state (ignored while the agent was disabled). Travel -> current waypoint,
        /// Leave -> exitPoint. Idle and Work stand still.
        /// </summary>
        protected override void OnAgentReady()
        {
            if (State == NpcState.Travel)
            {
                if (WaypointCount > 0) SetDestination(CurrentWaypointPosition());
            }
            else if (State == NpcState.Leave && !_leaveReached)
            {
                _leaveUnreachable = exitPoint == null || !SetDestination(exitPoint.position);
            }
        }

        /// <summary>
        /// Spawner hook: assigns the exit target and starting waypoint (offset for extra cops)
        /// and resets the cop for a fresh patrol (pool reuse).
        /// </summary>
        public void PreparePatrol(Transform exit, int waypointIndexOverride = -1)
        {
            exitPoint = exit;
            _leaveReached = false;
            _leaveUnreachable = false;
            _direction = 1;
            _waypointIndex = ClampIndex(waypointIndexOverride >= 0 ? waypointIndexOverride : startWaypointIndex, WaypointCount);
            if (_scanning) EndScan(false);
            _scanIndex = 0;
            _sinceScan = 0f;
            SetStopAnimation(false);
            ResetIdleLook();
            ChangeState(NpcState.Idle);
        }

        /// <summary>
        /// Replaces the patrol route at runtime (procedural cops are added at runtime and have no
        /// prefab-serialized waypoints; CopSpawner passes its patrolWaypoints here). Resets the
        /// current waypoint to startWaypointIndex.
        /// </summary>
        public void SetPatrolRoute(Transform[] route, bool pingPongRoute)
        {
            waypoints = route ?? new Transform[0];
            pingPong = pingPongRoute;
            _direction = 1;
            _waypointIndex = ClampIndex(startWaypointIndex, WaypointCount);
        }

        /// <summary>
        /// Presentation stop: holds the cop in Work for stopDurationSec. Ignored while already
        /// stopping or leaving. Called by CopSpawner on the Core cop_stop world event.
        /// </summary>
        public bool RequestStop()
        {
            if (State == NpcState.Leave || State == NpcState.Work) return false;
            return ChangeState(NpcState.Work);
        }

        /// <summary>Walks the cop to the exit (or straight out when no exitPoint is assigned); LeaveCompleted follows.</summary>
        public void BeginLeave()
        {
            if (State == NpcState.Leave) return;
            ChangeState(NpcState.Leave);
        }

        protected override void OnStateEnter(NpcState state)
        {
            switch (state)
            {
                case NpcState.Idle:
                    StopMoving();
                    break;

                case NpcState.Travel:
                    if (WaypointCount == 0)
                    {
                        ChangeState(NpcState.Idle);
                        return;
                    }
                    SetDestination(CurrentWaypointPosition());
                    break;

                case NpcState.Work:
                    StopMoving();
                    SetStopAnimation(true);
                    break;

                case NpcState.Leave:
                    SetStopAnimation(false);
                    _leaveReached = false;
                    if (exitPoint != null) _leaveUnreachable = !SetDestination(exitPoint.position);
                    else _leaveUnreachable = true;
                    break;
            }
            UpdateStrobe();
        }

        protected override void OnStateExit(NpcState state)
        {
            if (state == NpcState.Work) SetStopAnimation(false);
            if (state == NpcState.Idle && _scanning) EndScan(false);
        }

        protected override void OnStateUpdate(NpcState state)
        {
            TickPresentationFx();
            // Wanted read only while patrolling (Idle / Travel): Work (stop / arrest) and Leave
            // never look at it, so a scan can never interrupt a stop or a chase.
            bool wanted = false;
            if (state == NpcState.Idle || state == NpcState.Travel) wanted = InvestigationProbe.IsWanted();
            switch (state)
            {
                case NpcState.Idle:
                    if (WaypointCount == 0)
                    {
                        // No route: stand and look around.
                        IdleLookAround(TickDelta);
                        break;
                    }
                    if (UpdateWantedScan(wanted)) break;
                    if (StateTime < waypointPauseSec)
                    {
                        // Pause at the waypoint: look around first, then turn around smoothly toward
                        // the next waypoint during the second half of the pause (no instant snap).
                        if (StateTime < waypointPauseSec * 0.5f) IdleLookAround(TickDelta);
                        else FacePoint(CurrentWaypointPosition(), TickDelta);
                        break;
                    }
                    ChangeState(NpcState.Travel);
                    break;

                case NpcState.Travel:
                    _sinceScan = wanted ? _sinceScan + TickDelta : 0f;
                    if (WaypointCount == 0)
                    {
                        ChangeState(NpcState.Idle);
                        return;
                    }
                    if (HasArrived())
                    {
                        _waypointIndex = StepWaypoint(_waypointIndex, WaypointCount, pingPong, ref _direction);
                        ChangeState(NpcState.Idle);
                    }
                    break;

                case NpcState.Work:
                    // Presentation stop: turn toward a nearby player, otherwise look around.
                    Transform player = NpcPlayerProbe.Player;
                    if (player != null && FlatDistance(player.position, transform.position) <= stopFaceRange) FacePoint(player.position, TickDelta);
                    else IdleLookAround(TickDelta);
                    if (StateTime >= stopDurationSec) ChangeState(NpcState.Idle);
                    break;

                case NpcState.Leave:
                    if (_leaveReached) break;
                    if (_leaveUnreachable || exitPoint == null || HasArrived()) FinishLeave();
                    break;
            }
        }

        /// <summary>Index of the next waypoint: ping-pong bounces at both ends, loop wraps round.</summary>
        public static int StepWaypoint(int current, int count, bool pingPong, ref int direction)
        {
            if (count <= 1) return 0;
            int index = current;
            if (index < 0) index = 0;
            if (index >= count) index = count - 1;
            if (!pingPong) return (index + 1) % count;

            int dir = direction >= 0 ? 1 : -1;
            int next = index + dir;
            if (next >= count)
            {
                dir = -1;
                next = count - 2;
            }
            else if (next < 0)
            {
                dir = 1;
                next = 1;
            }
            direction = dir;
            return next;
        }

        private Vector3 CurrentWaypointPosition()
        {
            if (waypoints == null || waypoints.Length == 0) return transform.position;
            Transform target = waypoints[ClampIndex(_waypointIndex, waypoints.Length)];
            return target != null ? target.position : transform.position;
        }

        private void FinishLeave()
        {
            if (_leaveReached) return;
            _leaveReached = true;
            StopMoving();
            Action<CopBrain> handler = LeaveCompleted;
            if (handler != null) handler(this);
        }

        private void SetStopAnimation(bool value)
        {
            if (animator != null && !string.IsNullOrEmpty(stopBoolParam)) animator.SetBool(stopBoolParam, value);
        }

        // ------------------------------------------------------------------ wanted scan pause (patrol Idle only)

        /// <summary>
        /// Drives the wanted intersection scan while the cop pauses at a patrol waypoint. Returns
        /// true while the scan owns the pause (the normal idle-look / turn / travel transition is
        /// skipped that frame). While not scanning it advances the cooldown clock and starts a
        /// scan when AmbientTownRules.ShouldCopScan allows it (wanted + patrol + 6..10 s since
        /// the last scan) and the player is not within scanYieldRange. The sweep is an additive
        /// local rotation on the visual pivot (character child); the root and NavMeshAgent stay
        /// untouched. Yields immediately when wanted clears or the player steps close
        /// (ShouldContinueCopScan) and restores the pivot rotation on every exit.
        /// </summary>
        private bool UpdateWantedScan(bool wanted)
        {
            if (_scanning)
            {
                Transform player = NpcPlayerProbe.Player;
                float playerDistance = player != null ? FlatDistance(player.position, transform.position) : float.MaxValue;
                _scanElapsed += TickDelta;
                if (!AmbientTownRules.ShouldContinueCopScan(wanted, playerDistance, _scanElapsed, _scanDuration, scanYieldRange))
                {
                    EndScan(true);
                    return false;
                }
                ApplyScanYaw(AmbientTownRules.CopScanYaw(_scanElapsed, _scanDuration, _scanAmplitude));
                return true;
            }
            if (!wanted)
            {
                _sinceScan = 0f;
                return false;
            }
            _sinceScan += TickDelta;
            if (!AmbientTownRules.ShouldCopScan(true, true, _sinceScan, _scanIndex)) return false;
            Transform target = NpcPlayerProbe.Player;
            if (target != null && FlatDistance(target.position, transform.position) <= scanYieldRange) return false;
            BeginScan();
            ApplyScanYaw(AmbientTownRules.CopScanYaw(_scanElapsed, _scanDuration, _scanAmplitude));
            return true;
        }

        private void BeginScan()
        {
            _scanning = true;
            _scanElapsed = 0f;
            _scanDuration = AmbientTownRules.CopScanDuration(_scanIndex);
            _scanAmplitude = AmbientTownRules.CopScanAmplitude(_scanIndex);
            ResolveScanPivot();
            if (_scanPivot != null) _scanPivotBase = _scanPivot.localRotation;
        }

        /// <summary>Ends the scan: restores the pivot rotation; complete advances the scan sequence and resets the cooldown.</summary>
        private void EndScan(bool complete)
        {
            if (!_scanning) return;
            _scanning = false;
            _scanElapsed = 0f;
            if (_scanPivot != null) _scanPivot.localRotation = _scanPivotBase;
            if (complete) _scanIndex = _scanIndex < int.MaxValue ? _scanIndex + 1 : 0;
            _sinceScan = 0f;
        }

        private void ResolveScanPivot()
        {
            if (_scanPivotResolved) return;
            _scanPivotResolved = true;
            if (scanVisual != null) _scanPivot = scanVisual;
            else if (transform.childCount > 0) _scanPivot = transform.GetChild(0);
            else _scanPivot = transform;
        }

        private void ApplyScanYaw(float yaw)
        {
            if (_scanPivot == null) return;
            _scanPivot.localRotation = _scanPivotBase * Quaternion.Euler(0f, yaw, 0f);
        }

        // ------------------------------------------------------------------ VFX (presentation only)

        /// <summary>Throttled VFX upkeep: strobe wanted-state poll (0.5 s cadence, never per frame).</summary>
        private void TickPresentationFx()
        {
            float now = Time.time;
            if (now >= _nextStrobePoll)
            {
                _nextStrobePoll = now + (strobePollSec > 0f ? strobePollSec : 0.5f);
                UpdateStrobe();
            }
        }

        /// <summary>
        /// Keeps VFX_PoliceStrobe in step with "arrest / patrol-with-wanted": attached once while
        /// holding a stop (Work) or while the player is wanted, stopped otherwise (and on Leave).
        /// The attach scale is AmbientTownRules.StrobeScaleFor(wanted) (1.0 patrol, 1.35 wanted);
        /// when that scale flips (warrant issued / cleared) the emitter is stopped and re-attached
        /// once at the new scale - called only from OnStateEnter and the 0.5 s poll, never per
        /// frame.
        /// </summary>
        private void UpdateStrobe()
        {
            bool wanted = InvestigationProbe.IsWanted();
            bool want = State != NpcState.Leave && (State == NpcState.Work || wanted);
            if (!want)
            {
                StopStrobe();
                return;
            }
            float scale = AmbientTownRules.StrobeScaleFor(wanted);
            if (_strobe == null)
            {
                AttachStrobe(scale);
            }
            else if (scale != _strobeScale)
            {
                StopStrobe();
                AttachStrobe(scale);
            }
        }

        private void AttachStrobe(float scale)
        {
            _strobeScale = scale;
            _strobe = VfxSpawner.Attach("VFX_PoliceStrobe", transform, strobeOffset, scale, 0f);
        }

        private void StopStrobe()
        {
            _strobeScale = 0f;
            if (_strobe == null)
            {
                _strobe = null;
                return;
            }
            GameObject fx = _strobe;
            _strobe = null;
            VfxSpawner.Stop(fx);
        }

        private static int ClampIndex(int index, int count)
        {
            if (count <= 0) return 0;
            int wrapped = index % count;
            if (wrapped < 0) wrapped += count;
            return wrapped;
        }
    }
}
