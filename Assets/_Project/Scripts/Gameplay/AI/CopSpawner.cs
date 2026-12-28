using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay.Characters;
using UnityEngine;
using UnityEngine.AI;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Keeps 0 / 1 / 2 night cops on patrol for the player's current city, following Core only:
    /// CopDispatch.DesiredCount -> GameClock.IsNight + LawSim.NightCopCount(cityState, cfg)
    /// (2 at Heat >= 40, else 0; 0 during the day). The Heat >= 80 night cop stop fine/Heat -20
    /// lives in LawSim.Tick; this spawner only listens for the resulting `cop_stop` WorldEvent
    /// and asks the active cops to play their stop (CopBrain.RequestStop).
    ///
    /// Bodies (T-022) - two modes, chosen by `proceduralBodies` (default true):
    ///   * PROCEDURAL (default): each newly created cop is a procedurally generated character
    ///     from CharacterAssembler.SpawnCop(seed, ...) with seed = CopSeedFor(spawnSequence) =
    ///     spawnSequence * CopSeedStride, so the officer's name ("Officer ...") and look are
    ///     deterministic per created body. The spawned object is a WRAPPER ROOT ("Cop_<Name>")
    ///     that carries the NavMeshAgent + CopBrain; the assembled character (ProceduralCharacter,
    ///     meshes, CapsuleCollider, nameplate) is a CHILD named "Character_Cop_<Name>" at local
    ///     zero. The patrol route comes from `patrolWaypoints` (CopBrain.SetPatrolRoute).
    ///     ProceduralCharacter.Build() attaches the nameplate once on the character. `copPrefab`
    ///     is ignored in this mode. Without patrolWaypoints a procedural cop stands still (Idle)
    ///     - assign the sidewalk waypoints in the Inspector.
    ///   * PREFAB: instantiate copPrefab (CopBrain with waypoints serialized on the prefab);
    ///     if the prefab has no waypoints and patrolWaypoints is assigned, the route is applied.
    /// Pooling: cops are pooled by instance. A recycled cop keeps its body / officer name;
    /// new bodies are only created when the pool is empty.
    ///
    /// Cops spawn at spawnPoints[slot % length] (slot = 0 is the first cop from Cop_Spawn_A),
    /// walk a shared patrol route with extra cops offset half a route ahead, and walk to
    /// exitPoint (BeginLeave) when the desired count drops; once pooled they are deactivated.
    ///
    /// Inspector wiring: Cop_Spawn_A as spawnPoints[0], exitPoint on the sidewalk end, and
    /// patrolWaypoints (e.g. Cop_Spawn_A -> mid-sidewalk -> west end). Leave proceduralBodies on
    /// and copPrefab empty for the default playable look. Needs the edit-time baked NavMesh; no
    /// runtime rebake.
    /// </summary>
    public sealed class CopSpawner : MonoBehaviour
    {
        /// <summary>Seed stride between consecutive procedurally created cops (prime; varies the officer name draw).</summary>
        public const int CopSeedStride = 4093;

        [Header("Bodies (T-022)")]
        [Tooltip("True (default): newly created cops are procedurally generated characters (CharacterAssembler.SpawnCop, seeded by the cop spawn sequence) with a nameplate; copPrefab is ignored. False: instantiate copPrefab.")]
        [SerializeField] private bool proceduralBodies = true;
        [Tooltip("Patrol route for procedurally created cops (their CopBrain is added at runtime with no prefab-serialized waypoints). Also applied to a prefab cop whose CopBrain has no waypoints. Empty: procedural cops idle in place.")]
        [SerializeField] private Transform[] patrolWaypoints = new Transform[0];
        [Tooltip("True: ping-pong along patrolWaypoints (A -> B -> A). False: loop.")]
        [SerializeField] private bool patrolPingPong = true;

        [Header("Wiring")]
        [Tooltip("Cop prefab used only when proceduralBodies is off (CopBrain + optional Animator/NavMeshAgent).")]
        [SerializeField] private GameObject copPrefab;
        [Tooltip("Cop entry transforms (Cop_Spawn_A first). Slot N uses spawnPoints[N % length].")]
        [SerializeField] private Transform[] spawnPoints = new Transform[0];
        [Tooltip("Where a Leaving cop walks before it is pooled. Empty: pooled on its next tick.")]
        [SerializeField] private Transform exitPoint;
        [Tooltip("Optional parent for pooled cop instances. Empty: this transform.")]
        [SerializeField] private Transform poolRoot;

        private readonly List<CopBrain> _active = new List<CopBrain>();
        private readonly Queue<CopBrain> _pool = new Queue<CopBrain>();
        private int _spawnSequence;
        private int _proceduralCreated;

        /// <summary>Cops currently on patrol (not counting cops already walking off).</summary>
        public int ActiveCount { get { return _active.Count; } }

        /// <summary>Pooled cops waiting for the next night.</summary>
        public int PooledCount { get { return _pool.Count; } }

        /// <summary>Cop count the last Sync() asked for (LawSim.NightCopCount at night, else 0).</summary>
        public int DesiredCount { get; private set; }

        /// <summary>True: spawn procedurally generated characters; false: instantiate copPrefab.</summary>
        public bool ProceduralBodies
        {
            get { return proceduralBodies; }
            set { proceduralBodies = value; }
        }

        /// <summary>Procedural cop bodies created so far (pool misses only; reused cops keep their body).</summary>
        public int ProceduralCharactersCreated { get { return _proceduralCreated; } }

        /// <summary>Cop spawns so far (= the salt the next cop spawn will use: 0, 1, 2, ...).</summary>
        public int SpawnSequence { get { return _spawnSequence; } }

        /// <summary>Cops currently on patrol (read-only view).</summary>
        public IReadOnlyList<CopBrain> ActiveCops { get { return _active; } }

        public event Action<CopBrain> CopSpawned;

        public event Action<CopBrain> CopDespawned;

        /// <summary>Deterministic recipe seed for the cop created by cop spawn-sequence number <paramref name="spawnSequence"/> (0, 1, 2, ...).</summary>
        public static int CopSeedFor(int spawnSequence)
        {
            return unchecked(spawnSequence * CopSeedStride);
        }

        /// <summary>Programmatic wiring (tests / runtime setup); the Inspector fields are what Mika assigns.</summary>
        public void Configure(GameObject prefab, Transform[] spawns, Transform exit, Transform[] route = null, bool pingPongRoute = true)
        {
            copPrefab = prefab;
            spawnPoints = spawns ?? new Transform[0];
            exitPoint = exit;
            patrolWaypoints = route ?? new Transform[0];
            patrolPingPong = pingPongRoute;
        }

        private void OnEnable()
        {
            GameEvents.OnStateReplaced += HandleStateReplaced;
            GameEvents.OnWorldEvent += HandleWorldEvent;
        }

        private void OnDisable()
        {
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnWorldEvent -= HandleWorldEvent;
        }

        private void Update()
        {
            Sync();
        }

        /// <summary>
        /// Reconciles active cops with CopDispatch.DesiredCount for the player's current city
        /// and the world tick. Public so tests and scripted flows can drive it deterministically.
        /// </summary>
        public void Sync()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.Config == null)
            {
                DesiredCount = 0;
                return;
            }

            string cityId = gm.State.player != null ? (gm.State.player.currentCityId ?? "") : "";
            CityState city = gm.State.FindCity(cityId);
            int desired = CopDispatch.DesiredCount(city, gm.State.tickIndex, gm.Config);
            DesiredCount = desired;

            while (_active.Count > desired)
            {
                CopBrain extra = _active[_active.Count - 1];
                _active.RemoveAt(_active.Count - 1);
                if (extra != null) extra.BeginLeave();
            }

            while (_active.Count < desired)
            {
                CopBrain cop = SpawnOne(_active.Count);
                if (cop == null) break;
                _active.Add(cop);
                Action<CopBrain> handler = CopSpawned;
                if (handler != null) handler(cop);
            }
        }

        private void HandleStateReplaced()
        {
            Sync();
        }

        private void HandleWorldEvent(WorldEvent evt)
        {
            if (evt == null || evt.type != WorldEventTypes.CopStop) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null) return;
            if (!string.IsNullOrEmpty(evt.cityId) && evt.cityId != gm.State.player.currentCityId) return;
            for (int i = 0; i < _active.Count; i++)
            {
                if (_active[i] != null) _active[i].RequestStop();
            }
        }

        private bool HasBodySource()
        {
            if (proceduralBodies) return true;
            return copPrefab != null;
        }

        private CopBrain SpawnOne(int slot)
        {
            if (spawnPoints == null || spawnPoints.Length == 0 || !HasBodySource()) return null;
            Transform point = PickSpawnPoint(slot);
            if (point == null) return null;

            int salt = _spawnSequence;
            CopBrain cop = RentCop(salt, point);
            if (cop == null) return null;
            _spawnSequence = salt == int.MaxValue ? 0 : salt + 1;

            cop.transform.SetPositionAndRotation(point.position, point.rotation);
            cop.gameObject.SetActive(true);

            ApplyRoute(cop);
            int waypointCount = cop.WaypointCount;
            int startIndex = cop.DefaultStartWaypointIndex;
            if (waypointCount > 0)
            {
                int spread = DesiredCount > 0 ? DesiredCount : 1;
                int offset = slot <= 0 ? 0 : (slot * waypointCount) / spread;
                startIndex = (startIndex + offset) % waypointCount;
            }
            cop.PreparePatrol(exitPoint, startIndex);
            cop.LeaveCompleted += HandleCopLeft;
            return cop;
        }

        private void ApplyRoute(CopBrain cop)
        {
            if (patrolWaypoints == null || patrolWaypoints.Length == 0) return;
            if (proceduralBodies || cop.WaypointCount == 0) cop.SetPatrolRoute(patrolWaypoints, patrolPingPong);
        }

        private Transform PickSpawnPoint(int slot)
        {
            int count = spawnPoints.Length;
            if (count == 0) return null;
            int start = ((slot % count) + count) % count;
            for (int i = 0; i < count; i++)
            {
                Transform candidate = spawnPoints[(start + i) % count];
                if (candidate != null) return candidate;
            }
            return null;
        }

        private CopBrain RentCop(int salt, Transform point)
        {
            while (_pool.Count > 0)
            {
                CopBrain pooled = _pool.Dequeue();
                if (pooled != null) return pooled;
            }

            if (proceduralBodies) return CreateProceduralCop(salt, point);

            if (copPrefab == null) return null;
            Transform parent = poolRoot != null ? poolRoot : transform;
            GameObject instance = Instantiate(copPrefab, parent);
            CopBrain brain = instance.GetComponent<CopBrain>();
            if (brain == null)
            {
                Debug.LogError("Underlord: cop prefab '" + copPrefab.name + "' has no CopBrain component.");
                instance.SetActive(false);
                return null;
            }
            instance.SetActive(false);
            return brain;
        }

        /// <summary>
        /// Builds one procedurally generated cop: a wrapper root (NavMeshAgent + CopBrain) with
        /// the assembled character as a CHILD (ProceduralCharacter, meshes, CapsuleCollider,
        /// nameplate). NavMeshAgent is added before CopBrain so RequireComponent never adds a
        /// second one. No Animator is added (CopBrain's animator is optional and would have no
        /// controller). The nameplate is attached once by ProceduralCharacter.Build().
        /// </summary>
        private CopBrain CreateProceduralCop(int salt, Transform point)
        {
            Transform parent = poolRoot != null ? poolRoot : transform;
            int seed = CopSeedFor(salt);
            float yaw = point.eulerAngles.y;

            // Wrapper root = what moves on the NavMesh. The visual character is a child at local zero.
            GameObject root = new GameObject("CopRoot");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(point.position, point.rotation);

            GameObject characterGo = CharacterAssembler.SpawnCop(seed, root.transform, point.position, yaw);
            if (characterGo == null)
            {
                root.SetActive(false);
                return null;
            }
            ProceduralCharacter character = characterGo.GetComponent<ProceduralCharacter>();
            root.name = "Cop_" + (character != null ? character.DisplayName : "Generated");

            if (root.GetComponent<NavMeshAgent>() == null) root.AddComponent<NavMeshAgent>();
            CopBrain brain = root.GetComponent<CopBrain>();
            if (brain == null) brain = root.AddComponent<CopBrain>();
            if (brain == null)
            {
                Debug.LogError("Underlord: procedural cop '" + root.name + "' could not be given a CopBrain.");
                root.SetActive(false);
                return null;
            }

            _proceduralCreated++;
            root.SetActive(false);
            return brain;
        }

        private void HandleCopLeft(CopBrain cop)
        {
            if (cop == null) return;
            cop.LeaveCompleted -= HandleCopLeft;
            _active.Remove(cop);
            if (cop.gameObject.activeSelf) cop.gameObject.SetActive(false);
            _pool.Enqueue(cop);
            Action<CopBrain> handler = CopDespawned;
            if (handler != null) handler(cop);
        }
    }
}
