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
    ///     incremented when OnStateUpdate runs.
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
    /// This class never reads or writes WorldState / CityState and never touches GameManager:
    /// subclasses ask SalePoint / GameManager / Core helpers for what they need.
    ///
    /// Subclasses must NOT declare their own Awake/Start/Update; override OnAwake() for one-time
    /// setup (the NavMeshAgent field is resolved there when the object has one, null otherwise)
    /// and OnStateEnter/Exit/Update. Override OnAgentReady() to re-issue a destination after a
    /// deferred or lazily created agent (cold load) becomes ready.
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

        /// <summary>Radius (metres) searched for the baked NavMesh when deciding to defer / re-enabling an agent.</summary>
        public const float DeferredSampleRadius = 4f;

        /// <summary>Seconds a deferred agent keeps polling for a NavMesh before one warning is logged.</summary>
        public const float DeferredTimeoutSec = 5f;

        private bool _enteredOnce;
        private bool _agentDeferred;
        private bool _deferredCreatesAgent;
        private float _deferredElapsed;
        private bool _deferredWarned;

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

        /// <summary>The NavMeshAgent used for movement (may be null if the object has none).</summary>
        public NavMeshAgent Agent { get { return agent; } }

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

        protected virtual void Awake()
        {
            if (agent == null) agent = GetComponent<NavMeshAgent>();
            DeferAgentIfNoNavMesh();
            ApplyWalkSpeed();
            StateTime = 0f;
            OnAwake();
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
            _enteredOnce = true;
            OnStateEnter(next);
            return true;
        }

        /// <summary>Advances the state machine by deltaTime seconds. Update() forwards Time.deltaTime.</summary>
        public void Tick(float deltaTime)
        {
            float dt = deltaTime > 0f ? deltaTime : 0f;
            PollDeferredAgent(dt);
            StateTime += dt;
            OnStateUpdate(State);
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
        /// True when the agent is on the NavMesh, has no path still being computed and is within
        /// arriveThreshold of the end of its path. False without an agent / off the NavMesh.
        /// </summary>
        public bool HasArrived()
        {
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
        /// </summary>
        public bool SetDestination(Vector3 destination)
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return false;
            agent.isStopped = false;
            return agent.SetDestination(destination);
        }

        /// <summary>Stops the agent and clears its path (no-op without an on-NavMesh agent).</summary>
        protected void StopMoving()
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;
            agent.isStopped = true;
            agent.ResetPath();
        }
    }
}
