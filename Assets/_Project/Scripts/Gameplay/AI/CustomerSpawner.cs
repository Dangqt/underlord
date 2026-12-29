using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay.Characters;
using UnityEngine;
using UnityEngine.AI;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Spawns bar customers on a day / night cadence (night is faster, plan.html section 05),
    /// capped at maxConcurrent live customers and pooled through CustomerBrain.ReturnToPool.
    ///
    /// Per spawn it:
    ///   1. picks the next spawnPoint and a pooled (or newly created) customer,
    ///   2. rolls the budget deterministically with CustomerDecision.RollBudget(cityId,
    ///      WorldState.tickIndex, BalanceConfig, spawnSequence) - read-only state access, no
    ///      dice here. spawnSequence is a monotonically increasing customer number (0, 1, 2, ...)
    ///      passed as Core's per-customer salt, so customers spawned in the same tick get
    ///      different budgets; salt 0 (the first customer) equals the 3-argument roll,
    ///   3. calls SalePoint.RegisterCustomer so the customer walks to its queue slot.
    /// Cadence switches phase from GameClock.IsNight(WorldState.tickIndex, BalanceConfig).
    ///
    /// Bodies (T-022) - two modes, chosen by `proceduralBodies` (default true):
    ///   * PROCEDURAL (default): each newly created customer is a procedurally generated character
    ///     from CharacterAssembler.SpawnCustomer(seed, ...) with seed = CustomerSeedFor(spawnSequence)
    ///     = spawnSequence * CustomerSeedStride (so the k-th body created is always the same
    ///     recipe/name). The spawned object is a WRAPPER ROOT ("Customer_<Name>") that carries the
    ///     NavMeshAgent + CustomerEffects + CustomerBrain; the assembled character
    ///     (ProceduralCharacter, body/head meshes, CapsuleCollider, nameplate) is a CHILD named
    ///     "Character_Customer_<Name>" at local zero. CustomerEffects.Bind(character) therefore
    ///     targets the character child for head scale, glow renderers AND hop - the Hoppy effect
    ///     hops the visual child and never writes the NavMeshAgent root. ProceduralCharacter.Build()
    ///     attaches the nameplate once on the character (never called again here). Assigned
    ///     `customerPrefabs` are ignored in this mode.
    ///   * PREFAB: instantiate customerPrefabs (hand-made prefabs carrying CustomerBrain +
    ///     NavMeshAgent; CustomerEffects targets assigned in the Inspector); `Enqueue`-free.
    /// Pooling: customers are pooled by instance. A recycled customer keeps its body, recipe and
    /// nameplate (same regular, same seed); a new instance is only created when the pool is
    /// empty, and it takes its seed from the spawn sequence that created it. RecycleAll keeps
    /// the monotonic spawn sequence.
    ///
    /// dayIntervalSec / nightIntervalSec are AI-side scene tunables (starting guesses 10 s / 6 s,
    /// night shorter per plan section 05) until BalanceConfig gains spawn-rate fields (Sal/Ada
    /// one-home finding); they are not Core balance numbers and are tuned in the Inspector.
    ///
    /// Inspector wiring (Mika): attach where Customer_Spawn_A is the first spawnPoint; assign
    /// salePoint (Spur_SaleCounter), spawnPoints (Customer_Spawn_A + optional more) and exitPoint
    /// (where Leaving customers walk before being pooled, e.g. a sidewalk end). Leave
    /// customerPrefabs empty for procedural customers (default) or assign prefabs and uncheck
    /// proceduralBodies. Needs an edit-time baked NavMesh (NavMeshSurface) at the spawn points;
    /// nothing rebakes at runtime.
    ///
    /// Ambient idle clusters (AAA Wave 3, additive, separate from the sale queue): up to
    /// maxIdleClusters extra customers (own pool _idlePool, never counted in maxConcurrent /
    /// ActiveCustomers and never registered at the SalePoint) are spawned every
    /// idleSpawnIntervalSec: they walk from spawnPoints[0] to a deterministic cluster spot
    /// outside the Rusty Spur / Hardware front (AmbientTownRules.ClusterSpot, anchors resolved
    /// from the scene's Spur_RustySpurDoor and the Hardware_DoorLeaf_L/R midpoint), dwell 8-20 s
    /// facing a clustered peer (within ClusterPeerRange) or the venue door, play the body's
    /// "talk" gesture while a peer stands beside them, then Leave through exitPoint back into
    /// the idle pool (LeaveCompleted -> HandleIdleCustomerLeft). SpawnOne() / Tick's sale path
    /// are unchanged.
    ///
    /// Time-of-day cadence (AAA Wave 4, idleClustersEnabled + idleCadenceCurve): the idle spawn
    /// interval is scaled by AmbientTownRules.IdleSpawnInterval(phase, idleSpawnIntervalSec) =
    /// base / PedestrianDensity(phase) (shorter in the busy day / dusk window, ~5x longer late at
    /// night) and the idle cap can grow to AmbientTownRules.MaxIdleClustersFor(phase,
    /// maxIdleClusters) = maxIdleClusters + 1 at peak density (the base 2 becomes 3). The phase
    /// comes from the scene's DayNightLightingRig.TimeOfDay01 (cached lookup retried at most once
    /// per IdlePhaseRigRetrySeconds), else GameClock.HourOf / hoursPerDay, else 0.30. The sale
    /// cadence, maxConcurrent / _active / ActiveCustomers and SalePoint registration are
    /// untouched; idle customers stay in the separate _idlePool / _idleActive and the dynamic cap
    /// always bounds _idleActive (when the cap drops again outside the peak window existing idles
    /// simply finish their dwell and leave).
    ///
    /// Bar toast beat (AAA Wave 5, presentation only, additive): while it is the evening social
    /// hour (AmbientTownRules.IsBarSocialHour), at least 2 idle-cluster patrons are dwelling near
    /// a venue anchor (BarToastPatronRange) and that venue's deterministic beat pulse is due
    /// (BarToastCadence / BarToastBeat, one beat per NextBarToastDelay = 10..18 s cooldown), the
    /// spawner picks one free patron as the lead (TryPlayToastLead -> "sale" raised glass) and
    /// the other patrons at that venue answer 0.35 s later ("acknowledge"). Never fires while a
    /// patron's body is already gesturing; sale path untouched. Cluster spots are also passed
    /// through AmbientTownRules.ClearLandmarks against the venue door anchors (1.2 m clearance;
    /// a no-op for the current spots, guards future anchor/spot tuning).
    /// </summary>
    public sealed class CustomerSpawner : MonoBehaviour
    {
        /// <summary>Seed stride between consecutive procedurally created customers (prime, spreads the generator's height/name draws).</summary>
        public const int CustomerSeedStride = 7919;
        /// <summary>Salt offset added to idle-cluster body seeds so idle regulars never duplicate the sale-queue regulars' recipes.</summary>
        public const int IdleBodySaltOffset = 500;
        /// <summary>Seconds between lighting-rig lookups for the idle-cadence phase while no rig has been found yet.</summary>
        private const float IdlePhaseRigRetrySeconds = 1f;

        [Header("Bodies (T-022)")]
        [Tooltip("True (default): newly created customers are procedurally generated characters (CharacterAssembler.SpawnCustomer, seeded by the spawn sequence) with a nameplate; customerPrefabs is ignored. False: instantiate customerPrefabs (hand-made prefabs carrying CustomerBrain + NavMeshAgent).")]
        [SerializeField] private bool proceduralBodies = true;

        [Header("Wiring")]
        [Tooltip("The sale counter customers queue at (Spur_SaleCounter).")]
        [SerializeField] private SalePoint salePoint;
        [Tooltip("Customer entry transforms (Customer_Spawn_A first). Spawns rotate through them.")]
        [SerializeField] private Transform[] spawnPoints = new Transform[0];
        [Tooltip("Customer prefabs used only when proceduralBodies is off (CustomerBrain + optional CustomerEffects + optional NavMeshAgent). Rotates through them.")]
        [SerializeField] private GameObject[] customerPrefabs = new GameObject[0];
        [Tooltip("Where a Leaving customer walks before it is pooled. Empty: the customer is pooled as soon as it decides to leave.")]
        [SerializeField] private Transform exitPoint;
        [Tooltip("Optional parent for pooled customer instances. Empty: this transform.")]
        [SerializeField] private Transform poolRoot;

        [Header("Cadence")]
        [Tooltip("Maximum customers alive at once (active pool + queue).")]
        [SerializeField] private int maxConcurrent = 6;
        [Tooltip("Real seconds between spawns during the day (07:00-19:00). AI-side scene tunable (starting guess 10 s) until BalanceConfig gains spawn-rate fields; not from BalanceConfig.")]
        [SerializeField] private float dayIntervalSec = 10f;
        [Tooltip("Real seconds between spawns at night (19:00-07:00). AI-side scene tunable (starting guess 6 s, shorter than day per plan section 05) until BalanceConfig gains spawn-rate fields; not from BalanceConfig.")]
        [SerializeField] private float nightIntervalSec = 6f;

        [Header("Ambient idle clusters (visual browsing outside the venues; separate from the sale queue)")]
        [Tooltip("True: spawn a few ambient customers that idle-cluster outside the Rusty Spur / Hardware front (never queued at the SalePoint, not counted in maxConcurrent).")]
        [SerializeField] private bool idleClustersEnabled = true;
        [Tooltip("Maximum ambient idle-cluster customers alive at once (0 disables).")]
        [SerializeField] private int maxIdleClusters = 2;
        [Tooltip("Real seconds between ambient idle-cluster spawns at neutral density (the base interval; scaled by AmbientTownRules.IdleSpawnInterval with the time of day).")]
        [SerializeField] private float idleSpawnIntervalSec = 14f;
        [Tooltip("True (default): scale the idle spawn interval and cap with the time of day (AmbientTownRules.PedestrianDensity / MaxIdleClustersFor - busier day/dusk, quieter late night). False: constant idleSpawnIntervalSec / maxIdleClusters.")]
        [SerializeField] private bool idleCadenceCurve = true;

        private readonly Queue<CustomerBrain> _pool = new Queue<CustomerBrain>();
        private readonly List<CustomerBrain> _active = new List<CustomerBrain>();
        private readonly Queue<CustomerBrain> _idlePool = new Queue<CustomerBrain>();
        private readonly List<CustomerBrain> _idleActive = new List<CustomerBrain>();
        private readonly bool[] _venueValid = new bool[AmbientTownRules.ClusterVenueCount];
        private readonly float[] _venueAnchorX = new float[AmbientTownRules.ClusterVenueCount];
        private readonly float[] _venueAnchorZ = new float[AmbientTownRules.ClusterVenueCount];
        private readonly int[] _barToastLastBeat = new int[AmbientTownRules.ClusterVenueCount];
        private readonly float[] _clusterLandmarkX = new float[AmbientTownRules.ClusterVenueCount];
        private readonly float[] _clusterLandmarkZ = new float[AmbientTownRules.ClusterVenueCount];
        private int _clusterLandmarkCount;
        private bool _venuesResolved;
        private float _accumulator;
        private float _idleAccumulator;
        private int _nextSpawnIndex;
        private int _nextPrefabIndex;
        private int _spawnSequence;
        private int _idleSpawnSequence;
        private int _proceduralCreated;
        private DayNightLightingRig _idlePhaseRig;
        private float _nextIdlePhaseLookup;

        /// <summary>Customers spawned and not yet returned to the pool.</summary>
        public int ActiveCount { get { return _active.Count; } }

        /// <summary>Customers parked in the pool waiting for reuse.</summary>
        public int PooledCount { get { return _pool.Count; } }

        public int MaxConcurrent { get { return maxConcurrent; } }

        public float DayIntervalSec { get { return dayIntervalSec; } }

        public float NightIntervalSec { get { return nightIntervalSec; } }

        /// <summary>True: spawn procedurally generated characters; false: instantiate customerPrefabs.</summary>
        public bool ProceduralBodies
        {
            get { return proceduralBodies; }
            set { proceduralBodies = value; }
        }

        /// <summary>Procedural character bodies created so far (pool misses only; reused customers keep their body).</summary>
        public int ProceduralCharactersCreated { get { return _proceduralCreated; } }

        /// <summary>Seconds accumulated towards the next spawn.</summary>
        public float Accumulator { get { return _accumulator; } }

        /// <summary>
        /// Customers spawned since this spawner was created (= the salt the next spawn will use:
        /// 0, 1, 2, ...). Never reset by RecycleAll, so the monotonic sequence keeps giving
        /// different budgets within a tick.
        /// </summary>
        public int SpawnSequence { get { return _spawnSequence; } }

        /// <summary>Customers spawned and not yet returned to the pool (read-only view).</summary>
        public IReadOnlyList<CustomerBrain> ActiveCustomers { get { return _active; } }

        /// <summary>Ambient idle-cluster customers alive (not part of ActiveCount / the sale queue).</summary>
        public int IdleActiveCount { get { return _idleActive.Count; } }

        /// <summary>Idle-cluster customers parked in the idle pool.</summary>
        public int IdlePooledCount { get { return _idlePool.Count; } }

        public bool IdleClustersEnabled
        {
            get { return idleClustersEnabled; }
            set { idleClustersEnabled = value; }
        }

        public int MaxIdleClusters
        {
            get { return maxIdleClusters; }
            set { maxIdleClusters = value < 0 ? 0 : value; }
        }

        public float IdleSpawnIntervalSec
        {
            get { return idleSpawnIntervalSec; }
            set { idleSpawnIntervalSec = value; }
        }

        /// <summary>Idle-cluster customers alive (read-only view).</summary>
        public IReadOnlyList<CustomerBrain> IdleCustomers { get { return _idleActive; } }

        /// <summary>True: the idle interval / cap follow the time-of-day curve (AmbientTownRules).</summary>
        public bool IdleCadenceCurve
        {
            get { return idleCadenceCurve; }
            set { idleCadenceCurve = value; }
        }

        /// <summary>Current idle-cluster cap for the resolved time of day (maxIdleClusters, or +1 at peak density).</summary>
        public int EffectiveMaxIdleClusters { get { return IdleClusterCapFor(ResolveIdlePhase()); } }

        /// <summary>Current idle-cluster spawn interval (seconds) for the resolved time of day.</summary>
        public float EffectiveIdleSpawnInterval { get { return IdleIntervalFor(ResolveIdlePhase()); } }

        /// <summary>Current normalized time-of-day phase used by the idle cadence (rig -> game clock -> 0.30).</summary>
        public float IdlePhase { get { return ResolveIdlePhase(); } }

        /// <summary>Deterministic recipe seed for the customer created by spawn-sequence number <paramref name="spawnSequence"/> (0, 1, 2, ...).</summary>
        public static int CustomerSeedFor(int spawnSequence)
        {
            return unchecked(spawnSequence * CustomerSeedStride);
        }

        /// <summary>Programmatic wiring (tests / runtime setup); the Inspector fields are what Mika assigns.</summary>
        public void Configure(SalePoint point, Transform[] spawns, GameObject[] prefabs, Transform exit, int max, float dayInterval, float nightInterval)
        {
            salePoint = point;
            spawnPoints = spawns ?? new Transform[0];
            customerPrefabs = prefabs ?? new GameObject[0];
            exitPoint = exit;
            maxConcurrent = max < 1 ? 1 : max;
            dayIntervalSec = dayInterval;
            nightIntervalSec = nightInterval;
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        private void OnDisable()
        {
            RecycleAll();
        }

        /// <summary>
        /// Advances the cadence by deltaTime and spawns at most one customer. Public so tests and
        /// scripted flows can drive it with fixed steps.
        /// </summary>
        public void Tick(float deltaTime)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.Config == null) return;
            TickIdleClusters(deltaTime);
            TickBarToasts();
            if (salePoint == null || spawnPoints == null || spawnPoints.Length == 0 || !HasBodySource()) return;

            bool night = GameClock.IsNight(gm.State.tickIndex, gm.Config);
            float interval = SpawnCadence.IntervalFor(night, dayIntervalSec, nightIntervalSec);
            if (interval <= 0f)
            {
                _accumulator = 0f;
                return;
            }

            if (_active.Count >= maxConcurrent)
            {
                // At the cap: stay primed so the next slot opens immediately when someone leaves.
                _accumulator = interval;
                return;
            }

            bool spawn;
            _accumulator = SpawnCadence.Advance(_accumulator, deltaTime, night, dayIntervalSec, nightIntervalSec, out spawn);
            if (spawn) SpawnOne();
        }

        /// <summary>
        /// Spawns one customer immediately, ignoring the cadence timer (cap still applies).
        /// Returns null when nothing could be spawned. Used by Tick and by tests / debug keys.
        /// </summary>
        public CustomerBrain SpawnOne()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.Config == null) return null;
            if (salePoint == null || spawnPoints == null || spawnPoints.Length == 0 || !HasBodySource()) return null;
            if (_active.Count >= maxConcurrent) return null;

            Transform point = NextSpawnPoint();
            if (point == null) return null;

            int salt = _spawnSequence;
            CustomerBrain customer = RentCustomer(salt, point);
            if (customer == null) return null;
            _spawnSequence = salt == int.MaxValue ? 0 : salt + 1;

            customer.transform.SetPositionAndRotation(point.position, point.rotation);
            customer.gameObject.SetActive(true);

            string cityId = gm.State.player != null ? (gm.State.player.currentCityId ?? "") : "";
            int budget = CustomerDecision.RollBudget(cityId, gm.State.tickIndex, gm.Config, salt);
            customer.PrepareForVisit(budget, exitPoint);
            customer.LeaveCompleted += HandleCustomerLeft;

            if (!salePoint.RegisterCustomer(customer))
            {
                customer.LeaveCompleted -= HandleCustomerLeft;
                customer.ReturnToPool();
                _pool.Enqueue(customer);
                return null;
            }

            _active.Add(customer);
            return customer;
        }

        /// <summary>Returns every active customer to the pool and unregisters it from the SalePoint.</summary>
        public void RecycleAll()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                CustomerBrain customer = _active[i];
                _active.RemoveAt(i);
                if (customer == null) continue;
                customer.LeaveCompleted -= HandleCustomerLeft;
                if (salePoint != null) salePoint.UnregisterCustomer(customer);
                customer.ReturnToPool();
                _pool.Enqueue(customer);
            }
            for (int i = _idleActive.Count - 1; i >= 0; i--)
            {
                CustomerBrain customer = _idleActive[i];
                _idleActive.RemoveAt(i);
                if (customer == null) continue;
                customer.LeaveCompleted -= HandleIdleCustomerLeft;
                customer.ReturnToPool();
                _idlePool.Enqueue(customer);
            }
        }

        private bool HasBodySource()
        {
            if (proceduralBodies) return true;
            return customerPrefabs != null && customerPrefabs.Length > 0;
        }

        private void HandleCustomerLeft(CustomerBrain customer)
        {
            if (customer == null) return;
            customer.LeaveCompleted -= HandleCustomerLeft;
            _active.Remove(customer);
            customer.ReturnToPool();
            _pool.Enqueue(customer);
        }

        private Transform NextSpawnPoint()
        {
            int count = spawnPoints.Length;
            for (int i = 0; i < count; i++)
            {
                Transform candidate = spawnPoints[(_nextSpawnIndex + i) % count];
                if (candidate == null) continue;
                _nextSpawnIndex = (_nextSpawnIndex + i + 1) % count;
                return candidate;
            }
            return null;
        }

        private CustomerBrain RentCustomer(int salt, Transform point)
        {
            while (_pool.Count > 0)
            {
                CustomerBrain pooled = _pool.Dequeue();
                if (pooled != null) return pooled;
            }

            if (proceduralBodies) return CreateProceduralCustomer(salt, point);
            return RentPrefabCustomer();
        }

        private CustomerBrain RentIdleCustomer(int salt, Transform point)
        {
            while (_idlePool.Count > 0)
            {
                CustomerBrain pooled = _idlePool.Dequeue();
                if (pooled != null) return pooled;
            }
            if (proceduralBodies) return CreateProceduralCustomer(salt, point);
            return RentPrefabCustomer();
        }

        /// <summary>Instantiates the next customer prefab (prefab mode only; shared by the sale and idle pools).</summary>
        private CustomerBrain RentPrefabCustomer()
        {
            int count = customerPrefabs.Length;
            for (int i = 0; i < count; i++)
            {
                GameObject prefab = customerPrefabs[_nextPrefabIndex % count];
                _nextPrefabIndex = (_nextPrefabIndex + 1) % count;
                if (prefab == null) continue;

                Transform parent = poolRoot != null ? poolRoot : transform;
                GameObject instance = Instantiate(prefab, parent);
                CustomerBrain brain = instance.GetComponent<CustomerBrain>();
                if (brain == null)
                {
                    Debug.LogError("Underlord: customer prefab '" + prefab.name + "' has no CustomerBrain component.");
                    instance.SetActive(false);
                    continue;
                }
                instance.SetActive(false);
                return brain;
            }
            return null;
        }

        // ------------------------------------------------------------------ ambient idle clusters

        private void TickIdleClusters(float deltaTime)
        {
            if (!idleClustersEnabled || maxIdleClusters <= 0 || !HasBodySource()) return;
            if (spawnPoints == null || spawnPoints.Length == 0) return;
            float phase = ResolveIdlePhase();
            int cap = IdleClusterCapFor(phase);
            if (cap <= 0 || _idleActive.Count >= cap)
            {
                _idleAccumulator = 0f;
                return;
            }
            float interval = IdleIntervalFor(phase);
            if (interval <= 0f) return;
            float dt = deltaTime > 0f ? deltaTime : 0f;
            _idleAccumulator += dt;
            if (_idleAccumulator < interval) return;
            _idleAccumulator = 0f;
            SpawnIdleClusterOne();
        }

        /// <summary>
        /// Spawns one ambient idle-cluster customer immediately (ignores the idle interval; the
        /// dynamic IdleClusterCapFor(phase) - maxIdleClusters, or +1 at peak density - and
        /// idleClustersEnabled still apply): picks venue + slot from AmbientTownRules (hash of the
        /// idle sequence), starts it at spawnPoints[0], assigns the cluster spot and peer/venue
        /// facing, and tracks it in the separate idle pool. Returns null when disabled, at the
        /// cap, no venue anchors in the scene, or no body.
        /// </summary>
        public CustomerBrain SpawnIdleClusterOne()
        {
            if (!idleClustersEnabled || maxIdleClusters <= 0) return null;
            if (_idleActive.Count >= IdleClusterCapFor(ResolveIdlePhase())) return null;
            if (!HasBodySource() || spawnPoints == null || spawnPoints.Length == 0) return null;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.Config == null) return null;
            Transform spawn = spawnPoints[0];
            if (spawn == null) return null;

            EnsureClusterVenues();
            int salt = _idleSpawnSequence;
            int hash = AmbientTownRules.ClusterHash(salt);
            int venue = AmbientTownRules.ClusterVenueFor(hash);
            if (!_venueValid[venue]) venue = venue == AmbientTownRules.ClusterVenueSpur ? AmbientTownRules.ClusterVenueHardware : AmbientTownRules.ClusterVenueSpur;
            if (!_venueValid[venue]) return null;

            float anchorX = _venueAnchorX[venue];
            float anchorZ = _venueAnchorZ[venue];
            int slot = AmbientTownRules.ClusterSlotFor(hash, venue);
            float spotX, spotZ;
            if (!AmbientTownRules.ClusterSpot(venue, slot, anchorX, anchorZ, out spotX, out spotZ)) return null;
            float clearX, clearZ;
            if (AmbientTownRules.ClearLandmarks(spotX, spotZ, _clusterLandmarkX, _clusterLandmarkZ, _clusterLandmarkCount, AmbientTownRules.LandmarkClearanceRadius, out clearX, out clearZ))
            {
                spotX = clearX;
                spotZ = clearZ;
            }
            float faceX, faceZ;
            AmbientTownRules.ClusterFacingPoint(venue, anchorX, anchorZ, out faceX, out faceZ);
            bool hasPeer = false;
            for (int i = 0; i < _idleActive.Count; i++)
            {
                CustomerBrain peer = _idleActive[i];
                if (peer == null || !peer.IsIdleClustered) continue;
                Vector3 peerSpot = peer.ClusterSpot;
                if (AmbientTownRules.PlanarDistance(spotX, spotZ, peerSpot.x, peerSpot.z) > AmbientTownRules.ClusterPeerRange) continue;
                hasPeer = true;
                faceX = peerSpot.x;
                faceZ = peerSpot.z;
                break;
            }

            // Body seeds are offset so the first idle-cluster regular is never a clone of the first sale customer.
            CustomerBrain customer = RentIdleCustomer(salt + IdleBodySaltOffset, spawn);
            if (customer == null) return null;
            customer.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
            customer.gameObject.SetActive(true);
            customer.PrepareForVisit(0, exitPoint);
            customer.BeginIdleCluster(
                new Vector3(spotX, AmbientTownRules.ClusterY, spotZ),
                new Vector3(faceX, AmbientTownRules.ClusterY, faceZ),
                exitPoint, hash, hasPeer);
            customer.LeaveCompleted += HandleIdleCustomerLeft;
            _idleActive.Add(customer);
            _idleSpawnSequence = salt == int.MaxValue ? 0 : salt + 1;
            return customer;
        }

        private void HandleIdleCustomerLeft(CustomerBrain customer)
        {
            if (customer == null) return;
            customer.LeaveCompleted -= HandleIdleCustomerLeft;
            _idleActive.Remove(customer);
            customer.ReturnToPool();
            _idlePool.Enqueue(customer);
        }

        /// <summary>
        /// Bar toast beat (AAA Wave 5): for each venue anchor, while the evening social hour is
        /// on and the venue's deterministic beat pulse is due, counts the dwelling clustered
        /// patrons near that anchor (BarToastPatronRange) and - with at least 2, one beat per
        /// pulse window, never interrupting a gesture already playing - has the first free patron
        /// raise its glass (TryPlayToastLead "sale") and the rest answer 0.35 s later
        /// (ScheduleToastReply "acknowledge"). Cheap per-frame work: two integer/float checks per
        /// venue plus one short loop over the idle list when a pulse is due; no allocations,
        /// presentation only (never touches GameState / the sale queue).
        /// </summary>
        private void TickBarToasts()
        {
            if (!idleClustersEnabled || _idleActive.Count < AmbientTownRules.BarToastMinPatrons) return;
            EnsureClusterVenues();
            float phase = ResolveIdlePhase();
            if (!AmbientTownRules.IsBarSocialHour(phase)) return;
            float now = Time.time;
            for (int venue = 0; venue < AmbientTownRules.ClusterVenueCount; venue++)
            {
                if (!_venueValid[venue]) continue;
                if (!AmbientTownRules.BarToastCadence(venue, now, phase)) continue;
                int beat = AmbientTownRules.BarToastBeat(venue, now);
                if (beat < 0 || _barToastLastBeat[venue] == beat) continue;
                float anchorX = _venueAnchorX[venue];
                float anchorZ = _venueAnchorZ[venue];
                int patrons = 0;
                for (int i = 0; i < _idleActive.Count; i++)
                {
                    CustomerBrain patron = _idleActive[i];
                    if (patron == null || !patron.IsClusterDwelling) continue;
                    Vector3 spot = patron.ClusterSpot;
                    if (AmbientTownRules.PlanarDistance(spot.x, spot.z, anchorX, anchorZ) > AmbientTownRules.BarToastPatronRange) continue;
                    patrons++;
                }
                if (patrons < AmbientTownRules.BarToastMinPatrons) continue;
                if (AmbientTownRules.ShouldBarToast(patrons, phase, false))
                {
                    CustomerBrain lead = null;
                    for (int i = 0; i < _idleActive.Count && lead == null; i++)
                    {
                        CustomerBrain patron = _idleActive[i];
                        if (patron == null || !patron.IsClusterDwelling) continue;
                        Vector3 spot = patron.ClusterSpot;
                        if (AmbientTownRules.PlanarDistance(spot.x, spot.z, anchorX, anchorZ) > AmbientTownRules.BarToastPatronRange) continue;
                        if (patron.TryPlayToastLead()) lead = patron;
                    }
                    if (lead != null)
                    {
                        for (int i = 0; i < _idleActive.Count; i++)
                        {
                            CustomerBrain patron = _idleActive[i];
                            if (patron == null || patron == lead || !patron.IsClusterDwelling) continue;
                            Vector3 spot = patron.ClusterSpot;
                            if (AmbientTownRules.PlanarDistance(spot.x, spot.z, anchorX, anchorZ) > AmbientTownRules.BarToastPatronRange) continue;
                            patron.ScheduleToastReply();
                        }
                    }
                }
                // One beat per pulse window (the next beat is NextBarToastDelay = 10..18 s away);
                // latching even when every patron was busy keeps the venue cadence deterministic.
                _barToastLastBeat[venue] = beat;
            }
        }

        /// <summary>Idle-cluster cap for a resolved phase: maxIdleClusters, or +1 at peak density (idleCadenceCurve off: constant).</summary>
        private int IdleClusterCapFor(float phase)
        {
            if (maxIdleClusters <= 0) return 0;
            if (!idleCadenceCurve) return maxIdleClusters;
            return AmbientTownRules.MaxIdleClustersFor(phase, maxIdleClusters);
        }

        /// <summary>Idle-cluster interval for a resolved phase: base interval scaled by AmbientTownRules.IdleSpawnInterval (curve off: constant).</summary>
        private float IdleIntervalFor(float phase)
        {
            if (idleSpawnIntervalSec <= 0f) return 0f;
            if (!idleCadenceCurve) return idleSpawnIntervalSec;
            return AmbientTownRules.IdleSpawnInterval(phase, idleSpawnIntervalSec);
        }

        /// <summary>
        /// Current normalized time of day for the idle cadence: the scene lighting rig's
        /// TimeOfDay01 (cached, lookup retried every IdlePhaseRigRetrySeconds while missing),
        /// else GameClock.HourOf / hoursPerDay, else AmbientTownRules.PedestrianPhaseFallback
        /// (0.30). Cheap: one field read (or one throttled lookup) per call.
        /// </summary>
        private float ResolveIdlePhase()
        {
            if (_idlePhaseRig == null && Time.time >= _nextIdlePhaseLookup)
            {
                _nextIdlePhaseLookup = Time.time + IdlePhaseRigRetrySeconds;
                try
                {
                    _idlePhaseRig = UnityEngine.Object.FindAnyObjectByType<DayNightLightingRig>(FindObjectsInactive.Include);
                }
                catch (System.Exception)
                {
                    _idlePhaseRig = null;
                }
            }
            if (_idlePhaseRig != null) return AmbientTownRules.Wrap01(_idlePhaseRig.TimeOfDay01);
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.State != null && gm.Config != null && gm.Config.hoursPerDay > 0)
            {
                int hour = GameClock.HourOf(gm.State.tickIndex, gm.Config);
                return AmbientTownRules.Wrap01(hour / (float)gm.Config.hoursPerDay);
            }
            return AmbientTownRules.PedestrianPhaseFallback;
        }

        /// <summary>
        /// Resolves the venue anchors once per spawner: the Spur anchor is the Spur_RustySpurDoor
        /// transform; the Hardware anchor is the midpoint of Hardware_DoorLeaf_L and
        /// Hardware_DoorLeaf_R (both scenes). A venue whose objects are absent stays invalid.
        /// </summary>
        private void EnsureClusterVenues()
        {
            if (_venuesResolved) return;
            _venuesResolved = true;
            for (int i = 0; i < _barToastLastBeat.Length; i++) _barToastLastBeat[i] = int.MinValue;
            _clusterLandmarkCount = 0;
            GameObject spur = GameObject.Find("Spur_RustySpurDoor");
            if (spur != null)
            {
                Vector3 p = spur.transform.position;
                _venueValid[AmbientTownRules.ClusterVenueSpur] = true;
                _venueAnchorX[AmbientTownRules.ClusterVenueSpur] = p.x;
                _venueAnchorZ[AmbientTownRules.ClusterVenueSpur] = p.z;
                _clusterLandmarkX[_clusterLandmarkCount] = p.x;
                _clusterLandmarkZ[_clusterLandmarkCount] = p.z;
                _clusterLandmarkCount++;
            }
            GameObject left = GameObject.Find("Hardware_DoorLeaf_L");
            GameObject right = GameObject.Find("Hardware_DoorLeaf_R");
            if (left != null && right != null)
            {
                Vector3 a = left.transform.position;
                Vector3 b = right.transform.position;
                _venueValid[AmbientTownRules.ClusterVenueHardware] = true;
                _venueAnchorX[AmbientTownRules.ClusterVenueHardware] = (a.x + b.x) * 0.5f;
                _venueAnchorZ[AmbientTownRules.ClusterVenueHardware] = (a.z + b.z) * 0.5f;
                _clusterLandmarkX[_clusterLandmarkCount] = _venueAnchorX[AmbientTownRules.ClusterVenueHardware];
                _clusterLandmarkZ[_clusterLandmarkCount] = _venueAnchorZ[AmbientTownRules.ClusterVenueHardware];
                _clusterLandmarkCount++;
            }
        }

        /// <summary>
        /// Builds one procedurally generated customer: a wrapper root (NavMeshAgent +
        /// CustomerEffects + CustomerBrain) with the assembled character as a CHILD
        /// (ProceduralCharacter, meshes, CapsuleCollider, nameplate). Components are added to the
        /// wrapper in an order that never duplicates what RequireComponent would add: NavMeshAgent
        /// first, then CustomerEffects bound to the character child, then CustomerBrain. The
        /// nameplate is attached once by ProceduralCharacter.Build() on the character.
        /// </summary>
        private CustomerBrain CreateProceduralCustomer(int salt, Transform point)
        {
            Transform parent = poolRoot != null ? poolRoot : transform;
            int seed = CustomerSeedFor(salt);
            float yaw = point.eulerAngles.y;

            // Wrapper root = what moves on the NavMesh. The visual character is a child at local zero.
            GameObject root = new GameObject("CustomerRoot");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(point.position, point.rotation);

            GameObject characterGo = CharacterAssembler.SpawnCustomer(seed, root.transform, point.position, yaw);
            if (characterGo == null)
            {
                root.SetActive(false);
                return null;
            }
            ProceduralCharacter character = characterGo.GetComponent<ProceduralCharacter>();
            root.name = "Customer_" + (character != null ? character.DisplayName : "Generated");

            if (root.GetComponent<NavMeshAgent>() == null) root.AddComponent<NavMeshAgent>();

            CustomerEffects fx = root.GetComponent<CustomerEffects>();
            if (fx == null) fx = root.AddComponent<CustomerEffects>();
            if (fx != null && character != null) fx.Bind(character);

            CustomerBrain brain = root.GetComponent<CustomerBrain>();
            if (brain == null) brain = root.AddComponent<CustomerBrain>();
            if (brain == null)
            {
                Debug.LogError("Underlord: procedural customer '" + root.name + "' could not be given a CustomerBrain.");
                root.SetActive(false);
                return null;
            }

            _proceduralCreated++;
            root.SetActive(false);
            return brain;
        }
    }
}
