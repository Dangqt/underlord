using System;
using UnityEngine;
using UnityEngine.AI;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Base for every scene NPC (plan.html section 07: "One NpcBrain base with
    /// NpcState { Idle, Travel, Buy, Work, Leave }; customers, Darlene, and the cop are
    /// configurations, not rewrites"). It owns only movement + the state machine:
    ///
    ///   * State is read-only from outside. ChangeState(next) is the only transition: it calls
    ///     OnStateExit(previous) then OnStateEnter(next), resets StateTime and returns false when
    ///     next is already the active state. The very first ChangeState (including Idle) fires
    ///     OnStateEnter without a matching exit, so subclasses call ChangeState(NpcState.Idle)
    ///     from OnAwake().
    ///   * OnStateUpdate(current) runs once per Tick(deltaTime) (Update() forwards
    ///     Time.deltaTime). StateTime is the seconds spent in the current state and is already
    ///     incremented when OnStateUpdate runs. TickDelta carries the same dt for helpers that
    ///     need it (turning, idle look).
    ///   * HasArrived() / SetDestination(Vector3) wrap the NavMeshAgent (edit-time baked
    ///     NavMesh, no runtime rebakes). Arrival is pure-comparable through the static
    ///     Arrived(pathPending, remainingDistance, threshold) helper.
    ///   * Cold-load safety (T-058): a hand-placed NPC's NavMeshAgent can be enabled before the
    ///     baked NavMeshData is registered in the world (a NavMeshSurface registers it in its
    ///     OnEnable during the same scene load), which makes NavMeshAgent.OnEnable log "Failed to
    ///     create agent because there is no valid NavMesh" and leaves the agent dead. In Awake,
    ///     when the agent is enabled but neither isOnNavMesh nor NavMesh.SamplePosition (4 m,
    ///     AllAreas) succeeds, the agent is disabled BEFORE its OnEnable can create it; Start
    ///     and every Tick poll NavMesh.SamplePosition, and on the first success the agent is
    ///     re-enabled, warped onto the sampled point (serialized agent settings are preserved by
    ///     disabling/enabling) and OnAgentReady() lets the subclass re-issue its destination.
    ///     Polling is capped at 5 s, then one warning is logged and the agent stays disabled.
    ///     When the NavMesh is already there at Awake (all spawned customers / cops: their agent
    ///     is added after the scene is loaded) nothing is deferred and behaviour is unchanged.
    ///     The root transform is never moved by this class.
    ///   * Lazy agent creation (T-070): this class does NOT require a NavMeshAgent, so a scene
    ///     object (e.g. Darlene with WorkerBrain) carries no serialized NavMeshAgent whose native
    ///     OnEnable would log "Failed to create agent" before any script Awake can disable it.
    ///     When Awake finds no agent at all, the brain marks itself deferred (AgentDeferred) and
    ///     remembers that the agent must be created; it never adds a component in Awake. Start
    ///     and every Tick poll NavMesh.SamplePosition exactly like the deferral above, and on the
    ///     first success: adopt a NavMeshAgent that was added to the object meanwhile (e.g. by a
    ///     spawner after activation) or AddComponent<NavMeshAgent>() when there is none, apply
    ///     walkSpeed, enable it, Warp it onto the sampled point (unless the adopted agent is
    ///     already enabled and on the NavMesh) and call OnAgentReady(). Same 5 s cap and single
    ///     warning; after the cap no agent is created and no more sampling happens.
    ///
    /// Movement feel (NPC movement pass) - all pure decisions live in NpcMovementRules:
    ///   * Agent settings: every agent (existing at Awake, re-enabled or lazily created) gets
    ///     angularSpeed = turnSpeedDeg, acceleration = moveAcceleration, autoBraking,
    ///     updateRotation, medium-quality obstacle avoidance and a per-instance avoidancePriority
    ///     in 35..64. Moving agents therefore face their velocity smoothly and decelerate into
    ///     stops by themselves; the serialized walkSpeed / arriveThreshold / agent fields are
    ///     unchanged.
    ///   * SetDestination(destination) records the target. MoveTo(destination, force) is the
    ///     throttled variant: it only re-issues SetDestination when the target moved more than
    ///     repathThreshold (0.15 m) from the last issued target, or the agent already arrived.
    ///   * Stuck guard (Tick, bounded): while a recorded destination is being walked and the
    ///     path stays pathPending for stuckPendingSeconds, or remainingDistance stops shrinking
    ///     for stuckSeconds while the agent is not stopped, the agent is re-pathed ONCE for that
    ///     destination (agent.SetDestination(_moveTarget)); the retry flag clears when the target
    ///     moves, the agent arrives or StopMoving() runs. Disabled / off-mesh agents are skipped.
    ///   * Player yield / walk-around: while walking (hasPath, not stopped) and YieldToPlayer is
    ///     on, a player standing in front of the path (within yieldDistance, inside the ahead
    ///     cone, and either in the corridor ahead - yieldPathHalfWidth either side of the path
    ///     line before the destination - or right on the destination) pauses the agent
    ///     (isStopped) instead of letting it walk into the player's CharacterController. If the
    ///     player is still there after yieldPauseBeforeAvoid seconds the NPC takes one sideways
    ///     step around them (yieldPassOffset perpendicular to its travel direction, away from the
    ///     player, onto the NavMesh) and then re-issues the destination so it visibly walks past,
    ///     not through. Bounded: yieldMaxAvoids steps per destination, yieldAvoidTimeout seconds
    ///     each; HasArrived() is false during the side-step; a brain-issued SetDestination or
    ///     StopMoving cancels the step. Brains that deliberately approach the player (checkpoint
    ///     troopers, the demanding regular) turn the yield off and use
    ///     NpcMovementRules.ApproachStoppingDistance instead.
    ///   * Standing presence: FacePoint(point, dt) turns the root smoothly (shortest-arc
    ///     TurnStep at turnSpeedDeg; only while standing - a moving agent owns its rotation) and
    ///     IdleLookAround(dt) sways the yaw +-idleLookAmplitudeDeg around the yaw it had when the
    ///     look-around started (deterministic per-position phase, starts after IdleLookDelay).
    ///     Subclasses decide when: idle queueing, workers, cops, troopers, serving customers.
    ///
    /// This class never reads or writes WorldState / CityState and never touches GameManager:
    /// subclasses ask SalePoint / GameManager / Core helpers for what they need.
    ///
    /// Subclasses must NOT declare their own Awake/Start/Update/OnEnable; override OnAwake() for
    /// one-time setup (the NavMeshAgent field is resolved there when the object has one, null
    /// otherwise) and OnStateEnter/Exit/Update. Override OnAgentReady() to re-issue a destination
    /// after a deferred or lazily created agent (cold load) becomes ready.
    /// </summary>
    public abstract class NpcBrain : MonoBehaviour
    {
        [Header("NPC movement")]
        [Tooltip("NavMeshAgent on this object. Resolved with GetComponent in Awake when left empty.")]
        [SerializeField] protected NavMeshAgent agent;
        [Tooltip("Metres per second. Copied onto the NavMeshAgent speed.")]
        [SerializeField] protected float walkSpeed = 1.6f;
        [Tooltip("HasArrived() is true when the remaining path distance is at most this many metres.")]
        [SerializeField] protected float arriveThreshold = 0.4f;

        [Header("Movement feel (defaults are safe for scene-serialized NPCs)")]
        [Tooltip("Degrees per second. NavMeshAgent.angularSpeed while moving; smooth FacePoint / idle look rate while standing.")]
        [SerializeField] protected float turnSpeedDeg = 420f;
        [Tooltip("NavMeshAgent acceleration in m/s^2 (smooth start / stop).")]
        [SerializeField] protected float moveAcceleration = 9f;
        [Tooltip("MoveTo() only re-issues SetDestination when the target moved more than this many metres from the last issued target.")]
        [SerializeField] protected float repathThreshold = 0.15f;
        [Tooltip("While walking: pause instead of walking into the player when they stand closer than this (metres, planar).")]
        [SerializeField] protected float yieldDistance = 1.25f;
        [Tooltip("While walking: the player counts as 'in front' when dot(unit to player, steering direction) is above this (0.35 ~ within 70 degrees).")]
        [SerializeField] protected float yieldAheadDot = 0.35f;
        [Tooltip("While walking: a player standing within this many metres of the destination also makes this NPC wait.")]
        [SerializeField] protected float yieldDestinationClearance = 0.65f;
        [Tooltip("While walking: half-width (m) of the corridor ahead of the path in which the player counts as blocking (0.62 = capsule sum 0.58 + margin).")]
        [SerializeField] protected float yieldPathHalfWidth = 0.62f;
        [Tooltip("Seconds paused for the player before stepping sideways around them (they get a moment to walk on first).")]
        [SerializeField] protected float yieldPauseBeforeAvoid = 0.35f;
        [Tooltip("Lateral offset (m) of the one-step side-way around the player.")]
        [SerializeField] protected float yieldPassOffset = 0.85f;
        [Tooltip("Seconds an around-the-player sideways step may take before the original destination is restored.")]
        [SerializeField] protected float yieldAvoidTimeout = 2f;
        [Tooltip("Maximum sideways avoid steps per destination (bounded); after that the NPC only waits.")]
        [SerializeField] protected int yieldMaxAvoids = 3;
        [Tooltip("Seconds remainingDistance may stop shrinking while walking before one automatic re-path.")]
        [SerializeField] protected float stuckSeconds = 2f;
        [Tooltip("Seconds a path may stay pathPending before one automatic re-path.")]
        [SerializeField] protected float stuckPendingSeconds = 1.5f;
        [Tooltip("Idle look-around: yaw amplitude in degrees (clamped to 25 by NpcMovementRules).")]
        [SerializeField] protected float idleLookAmplitudeDeg = 22f;
        [Tooltip("Idle look-around: full left-right period in seconds.")]
        [SerializeField] protected float idleLookPeriodSec = 5.5f;

        /// <summary>Radius (metres) searched for the baked NavMesh when deciding to defer / re-enabling an agent.</summary>
        public const float DeferredSampleRadius = 4f;

        /// <summary>Seconds a deferred agent keeps polling for a NavMesh before one warning is logged.</summary>
        public const float DeferredTimeoutSec = 5f;

        private bool _enteredOnce;
        private bool _agentDeferred;
        private bool _deferredCreatesAgent;
        private float _deferredElapsed;
        private bool _deferredWarned;

        // Active NPC registry for lightweight NPC-to-NPC separation (zero per-frame allocs).
        private static readonly System.Collections.Generic.List<NpcBrain> ActiveBrains = new System.Collections.Generic.List<NpcBrain>(32);
        private const float NpcSeparationRadius = 0.80f;
        private const float NpcSeparationSpeed = 1.65f;
        private const float PlayerPushRadius = 0.88f;
        private const float PlayerPushSpeed = 4.8f;
        private static int _nextBrainId;
        private int _brainId;
        private int _stuckSidestepCount;

        // Movement-pass state (see class summary).
        private bool _hasMoveTarget;
        private Vector3 _moveTarget;
        private bool _stuckRetried;
        private float _stuckTime;
        private float _pendingTime;
        private float _lastRemaining;
        private bool _haveRemaining;
        private bool _yieldPaused;
        private bool _yieldToPlayer = true;
        private bool _yieldAttempted;
        private float _yieldElapsed;
        private bool _avoiding;
        private float _avoidElapsed;
        private Vector3 _avoidPoint;
        private Vector3 _resumeTarget;
        private bool _hasResume;
        private int _avoidCount;
        private float _idlePhase;
        private float _idleLookElapsed = -1f;
        private float _idleLookBaseYaw;
        private bool _idleLookActive;

        /// <summary>
        /// True while the brain is waiting for a NavMesh at cold scene load: either the
        /// pre-existing NavMeshAgent was disabled because no NavMesh was registered yet, or the
        /// object has no NavMeshAgent yet and one must be created (T-070). On the first
        /// successful SamplePosition poll the agent is enabled (or created + enabled) and warped
        /// onto the NavMesh; after DeferredTimeoutSec it stops polling with one warning.
        /// </summary>
        public bool AgentDeferred { get { return _agentDeferred; } }

        /// <summary>Current state. Changes only through ChangeState.</summary>
        public NpcState State { get; private set; } = NpcState.Idle;

        /// <summary>True once ChangeState has run at least once (the initial Idle has been entered).</summary>
        public bool HasEnteredState { get { return _enteredOnce; } }

        /// <summary>Seconds spent in the current state (reset on every ChangeState).</summary>
        public float StateTime { get; private set; }

        /// <summary>Delta time of the Tick being processed (0 outside Tick / for non-positive input).</summary>
        protected float TickDelta { get; private set; }

        /// <summary>The NavMeshAgent used for movement (may be null if the object has none).</summary>
        public NavMeshAgent Agent { get { return agent; } }

        /// <summary>True while the player-in-my-way pause is holding the agent.</summary>
        public bool IsYielding { get { return _yieldPaused; } }

        /// <summary>Walk speed in m/s; assigning it copies the value onto the NavMeshAgent.</summary>
        public float WalkSpeed
        {
            get { return walkSpeed; }
            set
            {
                walkSpeed = value;
                ApplyWalkSpeed();
            }
        }

        /// <summary>Arrival distance in metres.</summary>
        public float ArriveThreshold
        {
            get { return arriveThreshold; }
            set { arriveThreshold = value < 0f ? 0f : value; }
        }

        /// <summary>
        /// True: the brain pauses instead of walking into the player standing in its way. False:
        /// the brain deliberately approaches the player (chase) and relies on its own stop range.
        /// </summary>
        protected bool YieldToPlayer
        {
            get { return _yieldToPlayer; }
            set { _yieldToPlayer = value; }
        }

        protected virtual void Awake()
        {
            if (agent == null) agent = GetComponent<NavMeshAgent>();
            DeferAgentIfNoNavMesh();
            ApplyWalkSpeed();
            ApplyAgentSettings();
            ResetMovementState();
            StateTime = 0f;
            OnAwake();
        }

        /// <summary>Pooled NPCs reactivated at a new position get fresh movement / idle-look state.</summary>
        protected virtual void OnEnable()
        {
            if (!ActiveBrains.Contains(this)) ActiveBrains.Add(this);
            ResetMovementState();
        }

        protected virtual void OnDisable()
        {
            ActiveBrains.Remove(this);
        }

        /// <summary>One-time setup hook called from Awake once the agent is resolved.</summary>
        protected virtual void OnAwake()
        {
        }

        /// <summary>
        /// Cold-load hook (T-058/T-070): called once, after a deferred NavMeshAgent was
        /// re-enabled, or a lazily created agent was added, and placed on the sampled NavMesh
        /// point. Subclasses re-issue the destination their current state wants here
        /// (SetDestination calls made while there was no usable agent were safely ignored).
        /// Never called when the NavMesh and agent were already usable at Awake.
        /// </summary>
        protected virtual void OnAgentReady()
        {
        }

        private void Start()
        {
            PollDeferredAgent(0f);
        }

        /// <summary>
        /// Decides at Awake whether the NavMeshAgent can be created right now. An enabled agent
        /// with neither an on-NavMesh state nor a NavMesh within DeferredSampleRadius is deferred:
        /// it is disabled here so NavMeshAgent.OnEnable does not try to create an agent without a
        /// NavMesh. When the object carries NO agent (T-070: scene objects have no serialized
        /// NavMeshAgent) the brain is deferred in creation mode: nothing is added in Awake, the
        /// agent is created lazily in PollDeferredAgent once a NavMesh is available.
        /// </summary>
        private void DeferAgentIfNoNavMesh()
        {
            _agentDeferred = false;
            _deferredCreatesAgent = false;
            _deferredElapsed = 0f;
            _deferredWarned = false;
            if (agent == null)
            {
                _agentDeferred = true;
                _deferredCreatesAgent = true;
                return;
            }
            if (!agent.enabled) return;
            if (agent.isOnNavMesh) return;
            NavMeshHit hit;
            if (NavMesh.SamplePosition(transform.position, out hit, DeferredSampleRadius, NavMesh.AllAreas)) return;
            _agentDeferred = true;
            agent.enabled = false;
        }

        /// <summary>
        /// Advances the deferred-agent poll (Start + every Tick). On the first successful
        /// SamplePosition:
        ///   * a deferred pre-existing agent is re-enabled (serialized settings survive
        ///     disable/enable) and warped to the sampled point (T-058);
        ///   * a deferred brain without an agent adopts a NavMeshAgent that was added to the
        ///     object in the meantime (e.g. by a spawner after activation) - left un-warped when
        ///     it is already enabled and on the NavMesh - or creates one with AddComponent when
        ///     there is none, applies the brain's agent settings (walkSpeed), enables it and
        ///     warps it to the sampled point (T-070).
        /// Then OnAgentReady() runs. After DeferredTimeoutSec the poll stops, one warning is
        /// logged and no agent is created / the existing agent stays disabled.
        /// </summary>
        private void PollDeferredAgent(float deltaTime)
        {
            if (!_agentDeferred) return;
            if (agent == null && !_deferredCreatesAgent)
            {
                _agentDeferred = false;
                return;
            }

            _deferredElapsed += deltaTime;
            NavMeshHit hit;
            if (NavMesh.SamplePosition(transform.position, out hit, DeferredSampleRadius, NavMesh.AllAreas))
            {
                _agentDeferred = false;
                _deferredCreatesAgent = false;
                bool adopted = false;
                if (agent == null)
                {
                    agent = GetComponent<NavMeshAgent>();
                    if (agent == null)
                    {
                        agent = gameObject.AddComponent<NavMeshAgent>();
                    }
                    else
                    {
                        adopted = true;
                    }
                }
                bool alreadyPlaced = adopted && agent.enabled && agent.isOnNavMesh;
                if (adopted && agent.enabled && !agent.isOnNavMesh)
                {
                    // The adopted agent failed to be created when it was added while no NavMesh
                    // was registered: disable it so the re-enable below runs OnEnable again now
                    // that the NavMesh is there (same recovery as the deferred-agent path).
                    agent.enabled = false;
                }
                ApplyWalkSpeed();
                ApplyAgentSettings();
                if (!agent.enabled) agent.enabled = true;
                if (!alreadyPlaced && agent.enabled) agent.Warp(hit.position);
                OnAgentReady();
                return;
            }

            if (_deferredElapsed >= DeferredTimeoutSec)
            {
                _agentDeferred = false;
                _deferredCreatesAgent = false;
                if (!_deferredWarned)
                {
                    _deferredWarned = true;
                    Debug.LogWarning("Underlord: " + name + " found no NavMesh within " + DeferredSampleRadius + " m after " + DeferredTimeoutSec + " s; NavMeshAgent stays disabled.");
                }
            }
        }

        /// <summary>
        /// Transitions to <paramref name="next"/>. Same-state calls are ignored (returns false)
        /// once a state has been entered. Otherwise OnStateExit(previous) runs (not on the first
        /// call), StateTime resets, and OnStateEnter(next) runs.
        /// </summary>
        public bool ChangeState(NpcState next)
        {
            if (_enteredOnce && next == State) return false;
            if (_enteredOnce) OnStateExit(State);
            State = next;
            StateTime = 0f;
            ResetIdleLook();   // every state entry starts a fresh facing / idle-look baseline
            _enteredOnce = true;
            OnStateEnter(next);
            return true;
        }

        /// <summary>Advances the state machine by deltaTime seconds. Update() forwards Time.deltaTime.</summary>
        public void Tick(float deltaTime)
        {
            float dt = deltaTime > 0f ? deltaTime : 0f;
            TickDelta = dt;
            PollDeferredAgent(dt);
            StateTime += dt;
            UpdateMovementGuard(dt);
            OnStateUpdate(State);
            UpdatePlayerYield(dt);
            ApplyNpcSeparation(dt);
            ApplyPlayerPush(dt);
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        protected virtual void OnStateEnter(NpcState state)
        {
        }

        protected virtual void OnStateExit(NpcState state)
        {
        }

        protected virtual void OnStateUpdate(NpcState state)
        {
        }

        /// <summary>Copies walkSpeed onto the NavMeshAgent when one is present.</summary>
        protected void ApplyWalkSpeed()
        {
            if (agent != null) agent.speed = walkSpeed;
        }

        /// <summary>
        /// Copies the movement-feel tunables onto the NavMeshAgent (safe to call repeatedly; safe
        /// without an agent). Called from Awake and whenever a deferred / lazily created agent
        /// becomes usable.
        /// </summary>
        protected void ApplyAgentSettings()
        {
            if (agent == null) return;
            if (turnSpeedDeg > 0f) agent.angularSpeed = turnSpeedDeg;
            if (moveAcceleration > 0f) agent.acceleration = moveAcceleration;
            agent.radius = 0.30f;
            // Match the runtime-baked Ashford NavMesh (TownNavMeshBaker: agentHeight 1.8, agentClimb 0.35) so
            // portals/clearances fit the agent capsule.
            agent.height = 1.8f;
            agent.autoBraking = true;
            agent.updateRotation = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            // Unique per-instance priority in 20..79 so co-spawned NPCs never deadlock with equal priority.
            if (_brainId == 0) _brainId = ++_nextBrainId;
            int priority = 20 + ((_brainId * 17) % 60);
            agent.avoidancePriority = priority > 99 ? 99 : priority;
        }

        /// <summary>Clears the movement-pass bookkeeping (called from Awake and OnEnable).</summary>
        protected void ResetMovementState()
        {
            _hasMoveTarget = false;
            _moveTarget = Vector3.zero;
            _stuckRetried = false;
            _stuckSidestepCount = 0;
            _stuckTime = 0f;
            _pendingTime = 0f;
            _haveRemaining = false;
            _yieldPaused = false;
            _yieldAttempted = false;
            _yieldElapsed = 0f;
            _avoiding = false;
            _avoidElapsed = 0f;
            _avoidCount = 0;
            _hasResume = false;
            _idleLookElapsed = -1f;
            _idleLookActive = false;
            _idlePhase = NpcMovementRules.PhaseFor(transform.position.x, transform.position.z);
        }

        /// <summary>
        /// True when the agent is on the NavMesh, has no path still being computed and is within
        /// arriveThreshold of the end of its path. False without an agent / off the NavMesh.
        /// </summary>
        public bool HasArrived()
        {
            if (_avoiding) return false;   // on a temporary side-step around the player, not yet at the destination
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return false;
            return Arrived(agent.pathPending, agent.remainingDistance, arriveThreshold);
        }

        /// <summary>Pure arrival test shared by all NPCs: not pending, finite distance, within threshold.</summary>
        public static bool Arrived(bool pathPending, float remainingDistance, float threshold)
        {
            if (pathPending) return false;
            if (float.IsNaN(remainingDistance) || float.IsInfinity(remainingDistance)) return false;
            float limit = threshold > 0f ? threshold : 0f;
            return remainingDistance <= limit;
        }

        /// <summary>
        /// Asks the NavMeshAgent to walk to <paramref name="destination"/>. Returns false when
        /// there is no agent or it is not on the baked NavMesh (nothing is moved in that case).
        /// Records the target for MoveTo() / the stuck guard; a target that moved more than
        /// repathThreshold restarts the one-shot stuck retry.
        /// </summary>
        public bool SetDestination(Vector3 destination)
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return false;
            agent.isStopped = false;
            bool targetMoved = !_hasMoveTarget || NpcMovementRules.DestinationMoved(_moveTarget.x, _moveTarget.z, destination.x, destination.z, repathThreshold);
            bool ok = agent.SetDestination(destination);
            if (ok)
            {
                if (targetMoved)
                {
                    _stuckRetried = false;
                    _stuckTime = 0f;
                    _pendingTime = 0f;
                    _haveRemaining = false;
                }
                if (!_avoiding && (!_hasResume || NpcMovementRules.DestinationMoved(_resumeTarget.x, _resumeTarget.z, destination.x, destination.z, 0.5f)))
                {
                    _avoidCount = 0;   // a genuinely new destination gets a fresh bounded avoid budget
                }
                _hasMoveTarget = true;
                _moveTarget = destination;
                _avoiding = false;     // a brain-issued destination always wins over an avoid step
                _avoidElapsed = 0f;
            }
            return ok;
        }

        /// <summary>
        /// Throttled move: only re-issues SetDestination when the target moved more than
        /// repathThreshold from the last issued target (or the agent already arrived, or force).
        /// Returns false when there is no usable agent; true when a destination is in effect.
        /// </summary>
        protected bool MoveTo(Vector3 destination, bool force = false)
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return false;
            if (!force && _hasMoveTarget &&
                !NpcMovementRules.DestinationMoved(_moveTarget.x, _moveTarget.z, destination.x, destination.z, repathThreshold) &&
                !Arrived(agent.pathPending, agent.remainingDistance, arriveThreshold))
            {
                return true;
            }
            return SetDestination(destination);
        }

        /// <summary>Stops the agent and clears its path (no-op without an on-NavMesh agent).</summary>
        protected void StopMoving()
        {
            _yieldPaused = false;
            _yieldAttempted = false;
            _yieldElapsed = 0f;
            _avoiding = false;
            _avoidElapsed = 0f;
            _avoidCount = 0;
            _hasMoveTarget = false;
            _stuckRetried = false;
            _stuckTime = 0f;
            _pendingTime = 0f;
            _haveRemaining = false;
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;
            agent.isStopped = true;
            agent.ResetPath();
        }

        /// <summary>
        /// Stuck guard (called from Tick before OnStateUpdate): re-paths ONCE per recorded
        /// destination when the path stays pathPending for stuckPendingSeconds or remainingDistance
        /// stops shrinking for stuckSeconds while walking. No-op without a usable agent, while
        /// stopped / yielding, and once the single retry for this destination was used.
        /// </summary>
        private void UpdateMovementGuard(float dt)
        {
            if (!_hasMoveTarget || agent == null || !agent.enabled || !agent.isOnNavMesh) return;
            if (agent.isStopped || _yieldPaused)
            {
                _pendingTime = 0f;
                return;
            }
            if (agent.pathPending)
            {
                _pendingTime += dt;
                _stuckTime = 0f;
                if (_pendingTime >= stuckPendingSeconds && !_stuckRetried)
                {
                    _stuckRetried = true;
                    _pendingTime = 0f;
                    agent.SetDestination(_moveTarget);
                }
                return;
            }
            _pendingTime = 0f;
            if (!agent.hasPath)
            {
                _haveRemaining = false;
                _stuckTime = 0f;
                return;
            }
            float remaining = agent.remainingDistance;
            if (float.IsNaN(remaining) || float.IsInfinity(remaining)) return;
            if (remaining <= arriveThreshold)
            {
                _haveRemaining = false;
                _stuckTime = 0f;
                return;
            }
            if (!_haveRemaining)
            {
                _haveRemaining = true;
                _lastRemaining = remaining;
                _stuckTime = 0f;
                return;
            }
            if (remaining < _lastRemaining - 0.02f)
            {
                _lastRemaining = remaining;
                _stuckTime = 0f;
                return;
            }
            _stuckTime += dt;
            if (_stuckTime >= stuckSeconds && _stuckSidestepCount < 4)
            {
                _stuckRetried = true;
                _stuckSidestepCount++;
                _stuckTime = 0f;
                _haveRemaining = false;
                if (!TryStuckSidestep())
                {
                    agent.SetDestination(_moveTarget);
                }
            }
        }

        /// <summary>
        /// When an NPC is jammed against another NPC or a tight corner, take a short lateral
        /// sidestep on the NavMesh (alternating right/left) and then resume the original target.
        /// </summary>
        private bool TryStuckSidestep()
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return false;
            Vector3 toTarget = _moveTarget - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 0.04f) return false;
            Vector3 dir = toTarget.normalized;
            float sign = (_stuckSidestepCount % 2 == 1) ? 1f : -1f;
            Vector3 lateral = new Vector3(dir.z * sign, 0f, -dir.x * sign);
            Vector3 probe = transform.position + lateral * 0.90f + dir * 0.35f;
            NavMeshHit hit;
            if (!NavMesh.SamplePosition(probe, out hit, 0.8f, NavMesh.AllAreas)) return false;
            _resumeTarget = _moveTarget;
            _hasResume = true;
            _avoidPoint = hit.position;
            _avoiding = true;
            _avoidElapsed = 0f;
            agent.isStopped = false;
            return agent.SetDestination(_avoidPoint);
        }

        /// <summary>
        /// Smooth NPC-to-NPC separation while walking: gently nudges passing NPCs laterally apart
        /// (with a right-hand passing bias on head-on approaches) via NavMeshAgent.Move so they
        /// never bump head-on or clump in doorways/sidewalks.
        /// </summary>
        private void ApplyNpcSeparation(float dt)
        {
            if (dt <= 0f || agent == null || !agent.enabled || !agent.isOnNavMesh) return;
            if (!agent.hasPath || agent.isStopped) return;

            Vector3 myPos = transform.position;
            Vector3 push = Vector3.zero;
            float rSq = NpcSeparationRadius * NpcSeparationRadius;
            for (int i = 0; i < ActiveBrains.Count; i++)
            {
                NpcBrain other = ActiveBrains[i];
                if (other == null || other == this || !other.isActiveAndEnabled) continue;
                Vector3 diff = myPos - other.transform.position;
                diff.y = 0f;
                float dSq = diff.sqrMagnitude;
                if (dSq >= rSq) continue;
                float dist = Mathf.Sqrt(dSq);
                Vector3 away;
                if (dist > 0.001f)
                {
                    away = diff / dist;
                }
                else
                {
                    float a = (_brainId & 0xFF) * 0.618f;
                    away = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                }
                float strength = (NpcSeparationRadius - dist) / NpcSeparationRadius;
                // Add a gentle right-hand passing bias so two head-on NPCs pass cleanly instead of mirroring.
                Vector3 right = new Vector3(away.z, 0f, -away.x);
                push += (away + right * 0.35f) * strength;
            }
            if (push.sqrMagnitude > 0.0001f)
            {
                float mag = push.magnitude;
                if (mag > 1f) push /= mag;
                agent.Move(push * (NpcSeparationSpeed * dt));
            }
        }

        /// <summary>
        /// Lets the player smoothly push any NPC out of the way by walking into them. Uses
        /// NavMeshAgent.Move so pushed NPCs stay strictly on the baked NavMesh and can never be
        /// shoved through walls.
        /// </summary>
        private void ApplyPlayerPush(float dt)
        {
            if (dt <= 0f || agent == null || !agent.enabled || !agent.isOnNavMesh) return;
            Transform player = NpcPlayerProbe.Player;
            if (player == null) return;

            Vector3 diff = transform.position - player.position;
            diff.y = 0f;
            float dist = diff.magnitude;
            if (dist >= PlayerPushRadius) return;

            Vector3 away;
            if (dist > 0.001f)
            {
                away = diff / dist;
            }
            else
            {
                away = player.forward;
                away.y = 0f;
                if (away.sqrMagnitude < 0.001f) away = Vector3.forward;
                else away.Normalize();
            }

            float proximity = Mathf.Clamp01((PlayerPushRadius - dist) / PlayerPushRadius);
            float speed = PlayerPushSpeed * (0.45f + 0.55f * proximity);
            agent.Move(away * (speed * dt));
        }

        /// <summary>
        /// True when the player currently blocks this NPC's walk: the agent is walking a path,
        /// the player is within yieldDistance inside the ahead cone, and either
        ///   (a) the player is in the corridor ahead of the path (along the steering direction,
        ///       before the destination, closer than yieldPathHalfWidth to the path line) or
        ///   (b) the player stands on the destination itself (within yieldDestinationClearance).
        /// <paramref name="travelDirection"/> is the planar steering direction used for the test
        /// (desiredVelocity while moving, steeringTarget when paused / nearly stopped).
        /// </summary>
        protected bool PlayerBlocksPath(out Vector3 travelDirection)
        {
            travelDirection = Vector3.zero;
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return false;
            if (!agent.hasPath || agent.pathPending) return false;
            float remaining = agent.remainingDistance;
            if (float.IsNaN(remaining) || float.IsInfinity(remaining) || remaining <= arriveThreshold) return false;
            Transform player = NpcPlayerProbe.Player;
            if (player == null) return false;
            Vector3 to = player.position - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist < 0.05f) return false;

            Vector3 dir = agent.desiredVelocity;
            dir.y = 0f;
            if (dir.sqrMagnitude >= 0.0004f)
            {
                dir.Normalize();
            }
            else
            {
                dir = agent.steeringTarget - transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.0004f) return false;
                dir.Normalize();
            }
            float along = to.x * dir.x + to.z * dir.z;
            float aheadDot = along / dist;
            if (!NpcMovementRules.ShouldYield(dist, aheadDot, yieldDistance, yieldAheadDot)) return false;
            travelDirection = dir;

            if (along > -0.05f && along < remaining - 0.15f)
            {
                float sideSq = dist * dist - along * along;
                float side = sideSq > 0f ? (float)Math.Sqrt(sideSq) : 0f;
                if (side < yieldPathHalfWidth) return true;   // (a) standing in the corridor ahead
            }
            if (_hasMoveTarget)
            {
                float dx = _moveTarget.x - player.position.x;
                float dz = _moveTarget.z - player.position.z;
                if (dx * dx + dz * dz < yieldDestinationClearance * yieldDestinationClearance) return true;   // (b) on the destination
            }
            return false;
        }

        /// <summary>
        /// Gentle "in my way" handling (called from Tick after OnStateUpdate):
        ///   1. Player in front of the walking path -> pause the agent (isStopped, keeps its path).
        ///   2. Still blocked after yieldPauseBeforeAvoid seconds -> take one sideways step
        ///      (yieldPassOffset metres perpendicular to the travel direction, toward the side away
        ///      from the player, sampled onto the NavMesh, only when the step gains clearance and the
        ///      straight step itself stays yieldPathHalfWidth + margin clear of the player), then
        ///      restore the original destination so the fresh path walks around the player.
        ///   3. Bounded: at most yieldMaxAvoids side steps per destination (after that the NPC just
        ///      waits), each step capped at yieldAvoidTimeout seconds.
        ///   4. Way clear -> resume. A brain-issued SetDestination / StopMoving cancels the pause
        ///      and any avoid step. YieldToPlayer = false skips all of this.
        /// </summary>
        private void UpdatePlayerYield(float dt)
        {
            if (!_yieldToPlayer || agent == null || !agent.enabled || !agent.isOnNavMesh)
            {
                _yieldPaused = false;
                _avoiding = false;
                return;
            }
            if (_avoiding)
            {
                _avoidElapsed += dt;
                bool reached = Arrived(agent.pathPending, agent.remainingDistance, arriveThreshold);
                bool stalled = !agent.hasPath && !agent.pathPending;
                if (reached || stalled || _avoidElapsed >= yieldAvoidTimeout) FinishAvoid();
                return;
            }
            Vector3 dir;
            if (_yieldPaused)
            {
                if (!agent.hasPath)
                {
                    _yieldPaused = false;
                    return;
                }
                if (PlayerBlocksPath(out dir))
                {
                    if (!agent.isStopped) agent.isStopped = true;
                    _yieldElapsed += dt;
                    if (_yieldElapsed >= yieldPauseBeforeAvoid && !_yieldAttempted)
                    {
                        _yieldAttempted = true;
                        if (_avoidCount < yieldMaxAvoids && TryBeginAvoid(dir)) return;
                    }
                }
                else
                {
                    agent.isStopped = false;
                    _yieldPaused = false;
                    _yieldAttempted = false;
                    _yieldElapsed = 0f;
                }
                return;
            }
            if (agent.isStopped) return;
            if (PlayerBlocksPath(out dir))
            {
                _yieldPaused = true;
                _yieldAttempted = false;
                _yieldElapsed = 0f;
                agent.isStopped = true;
                agent.velocity = Vector3.zero;
            }
        }

        /// <summary>
        /// Starts one sideways step around the player: perpendicular to the travel direction,
        /// toward the side of the path the player is NOT on (ties -> the left side), sampled onto
        /// the NavMesh. Rejected when the sampled point or the straight step would not keep clear
        /// of the player. Keeps the original destination in _resumeTarget.
        /// </summary>
        private bool TryBeginAvoid(Vector3 travelDirection)
        {
            Transform player = NpcPlayerProbe.Player;
            if (player == null || !_hasMoveTarget) return false;
            if (travelDirection.x * travelDirection.x + travelDirection.z * travelDirection.z < 0.2f) return false;
            float px = player.position.x, pz = player.position.z;
            float nx = -travelDirection.z, nz = travelDirection.x;      // left of the travel direction
            float toPlayerSide = (px - transform.position.x) * nx + (pz - transform.position.z) * nz;
            float side = toPlayerSide > 0f ? -1f : 1f;                  // step to the side away from the player
            float clearance = yieldPathHalfWidth + 0.03f;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                float sx = nx * side, sz = nz * side;
                Vector3 candidate = new Vector3(transform.position.x + sx * yieldPassOffset, transform.position.y, transform.position.z + sz * yieldPassOffset);
                Vector3 sampled;
                if (SampleNavMesh(candidate, out sampled, 1.2f))
                {
                    float sy = transform.position.y;
                    Vector3 stepPoint = new Vector3(sampled.x, sy, sampled.z);
                    float gained = NpcMovementRules.PlanarDistance(stepPoint.x, stepPoint.z, px, pz);
                    float lineClear = NpcMovementRules.DistanceToSegment(px, pz, transform.position.x, transform.position.z, stepPoint.x, stepPoint.z);
                    if (gained >= yieldPassOffset * 0.9f &&
                        NpcMovementRules.PlanarDistance(stepPoint.x, stepPoint.z, transform.position.x, transform.position.z) <= 1.6f &&
                        lineClear >= clearance)
                    {
                        _resumeTarget = _moveTarget;
                        _hasResume = true;
                        _avoidPoint = stepPoint;
                        agent.isStopped = false;
                        if (agent.SetDestination(stepPoint))
                        {
                            _moveTarget = stepPoint;
                            _hasMoveTarget = true;
                            _avoiding = true;
                            _avoidElapsed = 0f;
                            _avoidCount++;
                            _yieldPaused = false;
                            _yieldAttempted = false;
                            _yieldElapsed = 0f;
                            return true;
                        }
                    }
                }
                side = -side;
            }
            return false;
        }

        /// <summary>Ends the side-way step and restores the destination the brain asked for.</summary>
        private void FinishAvoid()
        {
            if (!_avoiding) return;
            _avoiding = false;
            _avoidElapsed = 0f;
            if (_hasResume) SetDestination(_resumeTarget);
        }

        /// <summary>
        /// True when the agent is standing still enough that the brain may turn the root itself
        /// (a moving agent owns its rotation through NavMeshAgent.updateRotation). Always true
        /// without a usable agent, so facing still works on a deferred / agentless NPC.
        /// </summary>
        protected bool CanTurnInPlace
        {
            get
            {
                if (agent == null || !agent.enabled || !agent.isOnNavMesh) return true;
                if (_yieldPaused) return false;
                if (agent.isStopped) return true;
                if (!agent.hasPath) return true;
                if (agent.velocity.sqrMagnitude > 0.0025f) return false;
                float remaining = agent.remainingDistance;
                if (float.IsNaN(remaining) || float.IsInfinity(remaining)) return true;
                return remaining <= arriveThreshold;
            }
        }

        /// <summary>
        /// Smoothly turns the root (yaw only) toward a world point using the shortest arc at
        /// turnSpeedDeg. Only applies while standing (CanTurnInPlace); a moving agent turns
        /// itself. Cancels any running idle look-around (it restarts from the new facing).
        /// </summary>
        protected void FacePoint(Vector3 worldPoint, float dt)
        {
            _idleLookActive = false;
            _idleLookElapsed = -1f;
            if (!CanTurnInPlace) return;
            float dx = worldPoint.x - transform.position.x;
            float dz = worldPoint.z - transform.position.z;
            if (dx * dx + dz * dz < 0.0004f) return;
            float target = NpcMovementRules.YawToward(0f, 0f, dx, dz);
            float next = NpcMovementRules.TurnStep(transform.eulerAngles.y, target, turnSpeedDeg, dt);
            transform.rotation = Quaternion.Euler(0f, next, 0f);
        }

        /// <summary>
        /// Cheap idle look-around while standing: sways the yaw around the yaw captured when the
        /// look-around started using NpcMovementRules.IdleLookYaw (0 for the first IdleLookDelay
        /// seconds, then a ramped sine within +-idleLookAmplitudeDeg, deterministic per-position
        /// phase). No allocations; only applies while standing (CanTurnInPlace).
        /// </summary>
        protected void IdleLookAround(float dt)
        {
            if (!CanTurnInPlace) return;
            if (!_idleLookActive)
            {
                _idleLookActive = true;
                _idleLookElapsed = 0f;
                _idleLookBaseYaw = transform.eulerAngles.y;
            }
            _idleLookElapsed += dt;
            float offset = NpcMovementRules.IdleLookYaw(_idleLookElapsed, _idlePhase, idleLookAmplitudeDeg, idleLookPeriodSec);
            float target = _idleLookBaseYaw + offset;
            float next = NpcMovementRules.TurnStep(transform.eulerAngles.y, target, turnSpeedDeg, dt);
            transform.rotation = Quaternion.Euler(0f, next, 0f);
        }

        /// <summary>Stops the idle look-around; the next IdleLookAround call re-captures the base yaw.</summary>
        protected void ResetIdleLook()
        {
            _idleLookActive = false;
            _idleLookElapsed = -1f;
        }

        /// <summary>
        /// Samples the baked NavMesh near <paramref name="position"/> (maxDistance metres,
        /// AllAreas). Returns true with the snapped point, or false with the input copied out.
        /// </summary>
        protected static bool SampleNavMesh(Vector3 position, out Vector3 sampled, float maxDistance = 1.5f)
        {
            NavMeshHit hit;
            if (NavMesh.SamplePosition(position, out hit, maxDistance, NavMesh.AllAreas))
            {
                sampled = hit.position;
                return true;
            }
            sampled = position;
            return false;
        }

        /// <summary>Planar (x/z) distance between two world points (no allocation, no y).</summary>
        protected static float FlatDistance(Vector3 a, Vector3 b)
        {
            return NpcMovementRules.PlanarDistance(a.x, a.z, b.x, b.z);
        }
    }

    /// <summary>
    /// Cached lookup of the player root for NPC facing / yield / serve side-step decisions: the
    /// parent of Camera.main (the Player root carries PlayerCamera under it, same rule as
    /// CheckpointSpawner / DemandingCustomerDirector). Retries a missing Camera.main at most
    /// every 0.5 s; a destroyed cached transform resolves as null and is looked up again.
    /// </summary>
    internal static class NpcPlayerProbe
    {
        private static Transform _cached;
        private static float _nextRetry;

        public static Transform Player
        {
            get
            {
                if (_cached != null) return _cached;
                float now = Time.time;
                if (now < _nextRetry) return null;
                _nextRetry = now + 0.5f;
                Camera cam = Camera.main;
                if (cam != null && cam.transform.parent != null) _cached = cam.transform.parent;
                return _cached;
            }
        }
    }
}
