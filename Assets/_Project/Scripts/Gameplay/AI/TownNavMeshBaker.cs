using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Underlord.Gameplay
{
    /// <summary>
    /// RUNTIME NAVMESH FOR THE REWORKED ASHFORD TOWN (City_Ashford only).
    ///
    /// The scene's edit-time baked NavMesh (NavMesh-Ashford_Geometry.asset on the Ashford_Geometry
    /// NavMeshSurface) belongs to the dissolved 120x60 straight-street block: it no longer matches the
    /// GrandTownPlan grid that GrandTownBuilder builds at runtime (Main St, Center St, plaza, pockets,
    /// district gates ...), so NPCs spawned on the v5 streets had no mesh under them. This component
    /// bakes a fresh NavMesh ONCE at runtime from the live colliders and registers it with the global
    /// NavMesh, then verifies that the hero street points are connected.
    ///
    /// Engine API: built-in UnityEngine.AI only (NavMeshBuilder.CollectSources / BuildNavMeshData,
    /// NavMesh.AddNavMeshData / RemoveAllNavMeshData). No Unity.AI.Navigation type is referenced in
    /// code (the stale NavMeshSurface components are found and disabled by TYPE NAME at runtime), so no
    /// asmdef / package change is needed.
    ///
    /// Lifecycle:
    ///   * [RuntimeInitializeOnLoadMethod(AfterSceneLoad)] creates a hidden DontDestroyOnLoad object with
    ///     this component ONLY while the active scene name contains "Ashford" (same pattern as
    ///     BaseTownRework / GrandTownBuilder). Subscribes SceneManager.sceneLoaded once.
    ///   * On every Ashford scene load (including a reload of City_Ashford) the stale state is reset
    ///     immediately (NavMesh.RemoveAllNavMeshData + disable NavMeshSurface components found by type
    ///     name), then a coroutine waits for GrandTownBuilder.Instance != null && IsBuilt, waits two more
    ///     frames (so SchemeBuildingsGrandA.Start and every relocated authored cluster collider exist),
    ///     bakes ONCE, logs "[TownNavMesh] baked: ...", runs the path checks, logs the summary and sets
    ///     enabled = false. No Update, no per-frame work after the bake.
    ///   * Loading a non-Ashford scene removes only THIS baker's NavMeshDataInstance and destroys the
    ///     helper object (a foreign scene keeps its own baked meshes).
    ///
    /// Bake settings (docs/team/ashford-compact-v5-lod-nav.md section C, tuned live per the Outcome): copy
    /// of agent type 0 with agentRadius 0.40, agentHeight 1.8, agentSlope 40, agentClimb 0.35 (curb
    /// 0.12..0.13 m), overrideVoxelSize = true, voxelSize 0.15. Bounds = GrandTownBuilder.Layout.worldBounds
    /// expanded by 10 m in x/z, y -5..40. Sources = physics colliders on every layer except layer 30, minus
    /// the gate barriers and the transient colliders (triggers, Rigidbody vehicles, NavMeshAgent /
    /// CharacterController capsules, StoryNPC_*, AmbientTown_* - see SuppressTransientColliders).
    ///
    /// Gate barriers: colliders under GrandTown_Geometry/Grand_DistrictGates whose GameObject name
    /// contains "Barrier" (the locked "GateBarrier" road-closed barricade blocker) are switched off for
    /// the collection/build and switched straight back on in a finally block, so locked districts stay
    /// reachable on the baked mesh while the physical barricade still blocks the player. Pillars, parked
    /// cars, benches and building colliders stay as obstacles.
    ///
    /// Agent settings review (read-only, see NpcBrain/CustomerSpawner/CopSpawner):
    ///   * NpcBrain.ApplyAgentSettings sets agent.radius = 0.30 (<= bake 0.40), agent.height = 1.8 (matches
    ///     the bake height) and copies speed / angularSpeed / acceleration; CustomerSpawner / CopSpawner /
    ///     CheckpointSpawner / DemandingCustomerDirector add a default NavMeshAgent (agent type 0) BEFORE the
    ///     brain, so the brain adopts and configures it. stepOffset is not a NavMeshAgent member (agent
    ///     type 0 owns the climb value 0.35).
    ///   * NpcBrain's deferred / lazy-agent polling (DeferredSampleRadius 4 m) picks the new mesh up on
    ///     its next Tick tick. Agents that were already live on the STALE mesh when it was dropped are
    ///     re-seated right after the new mesh is registered (disable -> enable -> Warp onto the sampled
    ///     point), which is the same recovery sequence NpcBrain uses at cold load.
    /// </summary>
    public sealed class TownNavMeshBaker : MonoBehaviour
    {
        // ------------------------------------------------------------------ constants

        /// <summary>Name of the hidden helper object (DontDestroyOnLoad, HideInHierarchy).</summary>
        public const string RootName = "TownNavMeshBaker";

        /// <summary>Scene-name token that enables the baker (case-insensitive substring).</summary>
        public const string SceneToken = "Ashford";

        /// <summary>District gate group under the GrandTownBuilder geometry root.</summary>
        public const string GatesRootPath = GrandTownBuilder.RootName + "/GrandTown_Geometry/Grand_DistrictGates";
        public const string GatesRootName = "Grand_DistrictGates";

        /// <summary>GameObject-name token of the gate barrier colliders that must not block the mesh.</summary>
        public const string BarrierNameToken = "Barrier";

        // Bake settings (section C of docs/team/ashford-compact-v5-lod-nav.md).
        public const float AgentRadius = 0.40f;
        public const float AgentHeight = 1.8f;
        public const float AgentSlope = 40f;
        public const float AgentClimb = 0.35f;
        public const bool OverrideVoxelSize = true;
        public const float VoxelSize = 0.15f;

        /// <summary>Bounds = layout.worldBounds grown by this margin in x/z.</summary>
        public const float BoundsMargin = 10f;
        public const float BoundsMinY = -5f;
        public const float BoundsMaxY = 40f;

        /// <summary>Layer excluded from the collider collection (~(1 &lt;&lt; ExcludedLayer)).</summary>
        public const int ExcludedLayer = 30;

        /// <summary>SamplePosition radius for the logged path-check points.</summary>
        public const float PointSampleRadius = 2f;
        /// <summary>Fallback SamplePosition radius used only for diagnostics on a failed point.</summary>
        public const float PointSampleFallbackRadius = 2.5f;
        /// <summary>Spacing the spec asks for; offsets above it are logged as a warning (still counted at 2 m).</summary>
        public const float PointPreferredRadius = 1.5f;
        /// <summary>Probe height (world y) used for the 2D path-check points.</summary>
        public const float CheckProbeY = 0.25f;
        /// <summary>Sample radius used when re-seating agents orphaned by dropping the stale mesh.</summary>
        public const float AgentReseatRadius = 4f;

        /// <summary>Frames to wait after GrandTownBuilder.IsBuilt before baking (colliders from .Start).</summary>
        public const int SettleFrames = 2;

        private const string LogPrefix = "[TownNavMesh] ";

        /// <summary>Story NPC root name prefix (StoryNpcWorldSpawner: "StoryNPC_" + profile id).</summary>
        private const string StoryNpcPrefix = "StoryNPC_";

        // ------------------------------------------------------------------ static state / bootstrap

        public static TownNavMeshBaker Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoadedStatic;
            SceneManager.sceneLoaded += OnSceneLoadedStatic;
            EnsureForScene(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoadedStatic(Scene scene, LoadSceneMode mode)
        {
            EnsureForScene(scene);
        }

        private static bool IsAshfordScene(Scene scene)
        {
            string name = scene.name ?? "";
            return name.IndexOf(SceneToken, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void EnsureForScene(Scene scene)
        {
            if (IsAshfordScene(scene))
            {
                if (Instance == null)
                {
                    GameObject go = new GameObject(RootName);
                    go.hideFlags = HideFlags.HideInHierarchy;
                    DontDestroyOnLoad(go);
                    go.AddComponent<TownNavMeshBaker>();
                }
                if (Instance != null) Instance.BeginForScene();
                return;
            }
            // Foreign scene (City_B, title, ...): drop only our own runtime mesh and go dormant.
            if (Instance != null) Instance.LeaveToForeignScene();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void OnDestroy()
        {
            StopRoutine();
            RemoveOwnData();
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------------ read-outs (probe / Player.log)

        /// <summary>True once the new mesh is registered in the global NavMesh for the current scene.</summary>
        public bool Baked { get; private set; }
        /// <summary>Number of NavMeshBuildSource entries collected in the last bake.</summary>
        public int LastSourceCount { get; private set; }
        /// <summary>BuildNavMeshData wall time of the last bake in milliseconds.</summary>
        public long LastBakeMs { get; private set; }
        /// <summary>CollectSources wall time of the last bake in milliseconds.</summary>
        public long LastCollectMs { get; private set; }
        /// <summary>World-space bake bounds of the last bake.</summary>
        public Bounds LastBounds { get; private set; }
        /// <summary>Gate barrier colliders switched off during the last CollectSources/Build.</summary>
        public int LastBarrierColliders { get; private set; }
        /// <summary>
        /// Temporary colliders (triggers, rigidbody vehicles, NavMeshAgent / CharacterController capsules, legacy
        /// ambient silhouettes) switched off during the last CollectSources so they cannot carve the mesh.
        /// </summary>
        public int LastSuppressedColliders { get; private set; }
        /// <summary>Stale NavMeshSurface components disabled before the last bake.</summary>
        public int LastSurfacesDisabled { get; private set; }
        /// <summary>Agents that were enabled but off the mesh after the swap and got re-seated.</summary>
        public int LastAgentsReseated { get; private set; }
        /// <summary>Path-check pairs that returned NavMeshPathStatus.PathComplete.</summary>
        public int LastPathPassed { get; private set; }
        /// <summary>Total path-check pairs evaluated.</summary>
        public int LastPathTotal { get; private set; }
        /// <summary>Registered runtime NavMeshData (null when nothing is registered).</summary>
        public NavMeshData Data { get { return _data; } }
        /// <summary>Approximate walkable area (m^2, XZ-projected triangles) of the registered mesh.</summary>
        public float LastMeshArea { get; private set; }

        // ------------------------------------------------------------------ state

        private NavMeshData _data;
        private NavMeshDataInstance _instance;
        private Coroutine _routine;
        private int _generation;

        private readonly List<NavMeshBuildSource> _sources = new List<NavMeshBuildSource>(2048);
        private readonly List<NavMeshBuildMarkup> _markups = new List<NavMeshBuildMarkup>(0);   // CollectSources rejects null markups
        private readonly List<Collider> _barriers = new List<Collider>(16);
        private readonly List<Collider> _suppressed = new List<Collider>(256);

        private static readonly string[] CheckNames =
        {
            "Spur front",
            "Hardware front",
            "Customer_Spawn_A",
            "Motel court",
            "Sim CounterAnchor",
            "plaza founders",
            "pocket parking",
            "Main St & Center St corner",
            "Main St East / Motel Row gate inside",
        };

        // (x, z) pairs in the same order as CheckNames (docs/team/ashford-compact-v5-lod-nav.md section C
        // + the v5 consumer coordinates in section A).
        private static readonly Vector2[] CheckXZ =
        {
            new Vector2(-12f, 25.75f),   // Spur front
            new Vector2(21f, 25.75f),    // Hardware front
            new Vector2(1.5f, 25.75f),   // Customer_Spawn_A
            new Vector2(0f, 39.5f),      // Motel court
            new Vector2(21f, 15.1f),     // Sim CounterAnchor (Hardware interior)
            new Vector2(-71f, -2f),      // plaza founders
            new Vector2(6f, -42f),       // pocket parking
            new Vector2(44f, 25.75f),    // Main St & Center St corner
            new Vector2(130f, 29.75f),   // Main St East / Motel Row gate area inside
        };

        // ------------------------------------------------------------------ scene flow

        private void StopRoutine()
        {
            _generation++;
            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }
        }

        /// <summary>(Re)starts the wait-and-bake flow for a freshly loaded Ashford scene.</summary>
        private void BeginForScene()
        {
            StopRoutine();
            RemoveOwnData();
            Baked = false;
            LastSourceCount = 0;
            LastBakeMs = 0;
            LastCollectMs = 0;
            LastBarrierColliders = 0;
            LastAgentsReseated = 0;
            LastPathPassed = 0;
            LastPathTotal = 0;
            LastMeshArea = 0f;

            // Drop the stale baked NavMesh-Ashford_Geometry data and stop the old NavMeshSurface from
            // re-registering it right away (before any Start of the scene runs).
            ClearStaleNavMesh();

            enabled = true;
            _routine = StartCoroutine(WaitAndBake(_generation));
        }

        private void LeaveToForeignScene()
        {
            StopRoutine();
            RemoveOwnData();
            Baked = false;
            enabled = false;
            Destroy(gameObject);
        }

        private IEnumerator WaitAndBake(int generation)
        {
            while (true)
            {
                while (GrandTownBuilder.Instance == null || !GrandTownBuilder.Instance.IsBuilt)
                {
                    if (generation != _generation) yield break;
                    yield return null;
                }
                GrandTownBuilder builder = GrandTownBuilder.Instance;
                // Two full frames after IsBuilt so SchemeBuildingsGrandA.Start (colliders) and every
                // Start-time collider of the town exist before the collider bake.
                for (int i = 0; i < SettleFrames; i++)
                {
                    yield return null;
                    if (generation != _generation) yield break;
                }
                if (GrandTownBuilder.Instance != builder || builder == null || !builder.IsBuilt) continue;

                BakeNow(builder);
                break;
            }
            _routine = null;
            enabled = false;   // no per-frame work after the bake
        }

        // ------------------------------------------------------------------ stale cleanup

        /// <summary>
        /// Drops the stale edit-time baked NavMesh (NavMesh.RemoveAllNavMeshData) and disables every
        /// NavMeshSurface component in the scene so it cannot re-register its data. The surface type
        /// (Unity.AI.Navigation) is matched by TYPE NAME so this file needs no package reference.
        /// </summary>
        private void ClearStaleNavMesh()
        {
            NavMesh.RemoveAllNavMeshData();
            LastSurfacesDisabled = 0;
            MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour mb = behaviours[i];
                if (mb == null) continue;
                if (!string.Equals(mb.GetType().Name, "NavMeshSurface", StringComparison.Ordinal)) continue;
                if (!mb.enabled) continue;
                mb.enabled = false;
                LastSurfacesDisabled++;
            }
        }

        private void RemoveOwnData()
        {
            if (_instance.valid) _instance.Remove();
            _instance = default(NavMeshDataInstance);
            if (_data != null) Destroy(_data);
            _data = null;
        }

        // ------------------------------------------------------------------ gate barrier handling

        private static Transform FindGatesRoot()
        {
            GameObject direct = GameObject.Find(GatesRootPath);
            if (direct != null) return direct.transform;
            Transform[] all = FindObjectsByType<Transform>(FindObjectsInactive.Include);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t != null && t.name == GatesRootName) return t;
            }
            return null;
        }

        /// <summary>Switches off enabled colliders on descendants named "...Barrier..." under the gate root.</summary>
        private int DisableGateBarriers()
        {
            _barriers.Clear();
            Transform gates = FindGatesRoot();
            if (gates == null) return 0;
            Collider[] cols = gates.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                Collider c = cols[i];
                if (c == null) continue;
                if (c.gameObject.name.IndexOf(BarrierNameToken, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (!c.enabled) continue;
                c.enabled = false;
                _barriers.Add(c);
            }
            return _barriers.Count;
        }

        private void RestoreGateBarriers()
        {
            for (int i = 0; i < _barriers.Count; i++)
            {
                Collider c = _barriers[i];
                if (c != null) c.enabled = true;
            }
            _barriers.Clear();
        }

        // ------------------------------------------------------------------ transient collider handling

        private static bool IsAmbientSilhouette(Transform t)
        {
            int guard = 0;
            while (t != null && guard++ < 4)
            {
                string n = t.name;
                if (n.StartsWith("AmbientTown_Parked_", StringComparison.Ordinal) ||
                    n.StartsWith("AmbientTown_Traffic_", StringComparison.Ordinal)) return true;
                t = t.parent;
            }
            return false;
        }

        /// <summary>Static story NPCs (StoryNpcWorldSpawner roots "StoryNPC_&lt;id&gt;") have colliders but no NavMeshAgent.</summary>
        private static bool IsStoryNpc(Transform t)
        {
            int guard = 0;
            while (t != null && guard++ < 4)
            {
                if (t.name.StartsWith(StoryNpcPrefix, StringComparison.Ordinal)) return true;
                t = t.parent;
            }
            return false;
        }

        /// <summary>
        /// Colliders that must not shape the walkable mesh: triggers (interaction / zone volumes), anything on a
        /// Rigidbody (moving TownTraffic cars, dynamic props), anything under a NavMeshAgent or CharacterController
        /// (NPC capsules, story NPCs, the player) and the legacy ambient-town silhouettes. They are switched off for
        /// CollectSources/Build and switched back on in finally (same pattern as the gate barriers).
        /// </summary>
        private int SuppressTransientColliders()
        {
            _suppressed.Clear();
            Collider[] all = FindObjectsByType<Collider>(FindObjectsInactive.Exclude);
            for (int i = 0; i < all.Length; i++)
            {
                Collider c = all[i];
                if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) continue;
                bool transient = c.isTrigger
                    || c.attachedRigidbody != null
                    || c.GetComponentInParent<NavMeshAgent>() != null
                    || c.GetComponentInParent<CharacterController>() != null
                    || IsAmbientSilhouette(c.transform)
                    || IsStoryNpc(c.transform);
                if (!transient) continue;
                c.enabled = false;
                _suppressed.Add(c);
            }
            return _suppressed.Count;
        }

        private void RestoreTransientColliders()
        {
            for (int i = 0; i < _suppressed.Count; i++)
            {
                Collider c = _suppressed[i];
                if (c != null) c.enabled = true;
            }
            _suppressed.Clear();
        }

        // ------------------------------------------------------------------ bake

        private void BakeNow(GrandTownBuilder builder)
        {
            GrandTownLayout layout = builder != null ? builder.Layout : null;
            if (layout == null)
            {
                Debug.LogError(LogPrefix + "bake FAILED: GrandTownBuilder.Layout is null");
                return;
            }

            TownRect wb = layout.worldBounds;
            float sizeX = wb.Width + 2f * BoundsMargin;
            float sizeZ = wb.Depth + 2f * BoundsMargin;
            float sizeY = BoundsMaxY - BoundsMinY;
            Bounds bounds = new Bounds(
                new Vector3((wb.minX + wb.maxX) * 0.5f, (BoundsMinY + BoundsMaxY) * 0.5f, (wb.minZ + wb.maxZ) * 0.5f),
                new Vector3(sizeX, sizeY, sizeZ));
            LastBounds = bounds;

            // 1. Drop the stale baked data + disable stale surfaces.
            ClearStaleNavMesh();
            RemoveOwnData();

            // 2. Gate barriers + transient colliders (triggers, moving vehicles, agent/player capsules, legacy
            //    ambient silhouettes) must not block the mesh: off for the collection/build, back on in finally.
            LastBarrierColliders = DisableGateBarriers();
            LastSuppressedColliders = SuppressTransientColliders();

            NavMeshData data = null;
            int sourceCount = 0;
            long collectMs = 0;
            long buildMs = 0;
            try
            {
                NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
                settings.agentRadius = AgentRadius;
                settings.agentHeight = AgentHeight;
                settings.agentSlope = AgentSlope;
                settings.agentClimb = AgentClimb;
                settings.overrideVoxelSize = OverrideVoxelSize;
                settings.voxelSize = VoxelSize;

                _sources.Clear();
                Stopwatch sw = Stopwatch.StartNew();
                NavMeshBuilder.CollectSources(bounds, ~(1 << ExcludedLayer), NavMeshCollectGeometry.PhysicsColliders, 0, _markups, _sources);
                sw.Stop();
                collectMs = sw.ElapsedMilliseconds;
                sourceCount = _sources.Count;

                sw.Restart();
                data = NavMeshBuilder.BuildNavMeshData(settings, _sources, bounds, Vector3.zero, Quaternion.identity);
                sw.Stop();
                buildMs = sw.ElapsedMilliseconds;
            }
            catch (Exception e)
            {
                Debug.LogError(LogPrefix + "bake FAILED: " + e.GetType().Name + ": " + e.Message);
                data = null;
            }
            finally
            {
                RestoreGateBarriers();
                RestoreTransientColliders();
            }

            LastSourceCount = sourceCount;
            LastCollectMs = collectMs;
            LastBakeMs = buildMs;

            if (data == null)
            {
                Debug.LogError(string.Format(CultureInfo.InvariantCulture,
                    LogPrefix + "bake FAILED: sources={0} ms={1} bounds={2}x{3} (BuildNavMeshData returned null)",
                    sourceCount, buildMs, (int)Mathf.Round(sizeX), (int)Mathf.Round(sizeZ)));
                Baked = false;
                return;
            }

            _data = data;
            _instance = NavMesh.AddNavMeshData(data);
            Baked = _instance.valid;

            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                LogPrefix + "baked: sources={0} data={1} ms={2} bounds={3}x{4} collectMs={5} y={6}..{7} barriers={8} suppressed={9} surfacesOff={10} radius={11} height={12} slope={13} climb={14} voxel={15}",
                sourceCount, Baked ? "ok" : "fail", buildMs,
                (int)Mathf.Round(sizeX), (int)Mathf.Round(sizeZ),
                collectMs, (int)BoundsMinY, (int)BoundsMaxY, LastBarrierColliders, LastSuppressedColliders, LastSurfacesDisabled,
                AgentRadius.ToString("F2", CultureInfo.InvariantCulture), AgentHeight.ToString("F2", CultureInfo.InvariantCulture),
                AgentSlope.ToString("F0", CultureInfo.InvariantCulture), AgentClimb.ToString("F2", CultureInfo.InvariantCulture),
                VoxelSize.ToString("F2", CultureInfo.InvariantCulture)));

            if (!Baked)
            {
                Debug.LogError(LogPrefix + "bake FAILED: NavMesh.AddNavMeshData returned an invalid instance");
                return;
            }

            // 3. Agents that were already placed on the stale mesh lost it when the data was swapped:
            //    re-seat them (same disable -> enable -> Warp recovery NpcBrain uses at cold load).
            LastAgentsReseated = ReseatOrphanedAgents();

            // 4. Mesh stats + path checks (read from Player.log).
            LogMeshStats();
            RunPathChecks();
        }

        private static int ReseatOrphanedAgents()
        {
            int count = 0;
            NavMeshAgent[] agents = FindObjectsByType<NavMeshAgent>(FindObjectsInactive.Exclude);
            for (int i = 0; i < agents.Length; i++)
            {
                NavMeshAgent a = agents[i];
                if (a == null || !a.enabled || a.isOnNavMesh) continue;
                NavMeshHit hit;
                if (!NavMesh.SamplePosition(a.transform.position, out hit, AgentReseatRadius, NavMesh.AllAreas)) continue;
                a.enabled = false;
                a.enabled = true;
                if (a.enabled) a.Warp(hit.position);
                count++;
            }
            return count;
        }

        private void LogMeshStats()
        {
            try
            {
                NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
                Vector3[] v = tri.vertices;
                int[] idx = tri.indices;
                int triCount = idx != null ? idx.Length / 3 : 0;
                double area = 0.0;
                if (v != null && idx != null)
                {
                    for (int t = 0; t < triCount; t++)
                    {
                        Vector3 a = v[idx[t * 3]];
                        Vector3 b = v[idx[t * 3 + 1]];
                        Vector3 c = v[idx[t * 3 + 2]];
                        double cross = (double)b.x * c.z - (double)c.x * b.z
                                     + (double)c.x * a.z - (double)a.x * c.z
                                     + (double)a.x * b.z - (double)b.x * a.z;
                        area += Math.Abs(cross) * 0.5;
                    }
                }
                LastMeshArea = (float)area;
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    LogPrefix + "mesh: verts={0} tris={1} area={2} m2 reseatedAgents={3}",
                    v != null ? v.Length : 0, triCount, area.ToString("F1", CultureInfo.InvariantCulture), LastAgentsReseated));
            }
            catch (Exception e)
            {
                Debug.LogWarning(LogPrefix + "mesh stats unavailable: " + e.Message);
            }
        }

        // ------------------------------------------------------------------ path checks

        private void RunPathChecks()
        {
            int n = CheckNames.Length;
            Vector3[] sampled = new Vector3[n];
            bool[] ok = new bool[n];

            NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
            Vector3[] verts = tri.vertices;

            for (int i = 0; i < n; i++)
            {
                Vector3 probe = new Vector3(CheckXZ[i].x, CheckProbeY, CheckXZ[i].y);
                NavMeshHit hit;
                if (NavMesh.SamplePosition(probe, out hit, PointSampleRadius, NavMesh.AllAreas))
                {
                    sampled[i] = hit.position;
                    ok[i] = true;
                    float offset = Vector3.Distance(probe, hit.position);
                    Debug.Log(string.Format(CultureInfo.InvariantCulture,
                        LogPrefix + "point {0} ok at=({1},{2},{3}) offset={4}{5}",
                        CheckNames[i], hit.position.x.ToString("F2", CultureInfo.InvariantCulture),
                        hit.position.y.ToString("F2", CultureInfo.InvariantCulture),
                        hit.position.z.ToString("F2", CultureInfo.InvariantCulture),
                        offset.ToString("F2", CultureInfo.InvariantCulture),
                        offset > PointPreferredRadius ? " WARN>1.5m" : ""));
                    continue;
                }

                // Diagnostics: fallback 2.5 m sample + nearest known distance.
                NavMeshHit fallback;
                bool fb = NavMesh.SamplePosition(probe, out fallback, PointSampleFallbackRadius, NavMesh.AllAreas);
                float nearest = -1f;
                if (fb) nearest = Vector3.Distance(probe, fallback.position);
                else if (verts != null && verts.Length > 0)
                {
                    double best = double.MaxValue;
                    for (int k = 0; k < verts.Length; k++)
                    {
                        double dx = verts[k].x - probe.x;
                        double dz = verts[k].z - probe.z;
                        double dy = verts[k].y - probe.y;
                        double d = dx * dx + dy * dy + dz * dz;
                        if (d < best) best = d;
                    }
                    nearest = (float)Math.Sqrt(best);
                }
                Debug.LogError(string.Format(CultureInfo.InvariantCulture,
                    LogPrefix + "point {0} FAIL at=({1},{2}) sample2=false sample2.5={3} nearest={4}",
                    CheckNames[i], CheckXZ[i].x.ToString("F1", CultureInfo.InvariantCulture), CheckXZ[i].y.ToString("F1", CultureInfo.InvariantCulture),
                    fb ? "true" : "false",
                    nearest >= 0f ? nearest.ToString("F2", CultureInfo.InvariantCulture) + "m" : ">2.5m"));
            }

            int passed = 0;
            int total = 0;
            NavMeshPath path = new NavMeshPath();
            for (int a = 0; a < n; a++)
            {
                for (int b = a + 1; b < n; b++)
                {
                    total++;
                    if (!ok[a] || !ok[b])
                    {
                        Debug.Log(string.Format(CultureInfo.InvariantCulture,
                            LogPrefix + "path {0}->{1} FAIL status=NoSample dist=0.0", CheckNames[a], CheckNames[b]));
                        continue;
                    }
                    bool calc = NavMesh.CalculatePath(sampled[a], sampled[b], NavMesh.AllAreas, path);
                    NavMeshPathStatus status = path.status;
                    float dist = PathLength(path);
                    bool pairOk = calc && status == NavMeshPathStatus.PathComplete;
                    if (pairOk) passed++;
                    Debug.Log(string.Format(CultureInfo.InvariantCulture,
                        LogPrefix + "path {0}->{1} {2} status={3} dist={4}",
                        CheckNames[a], CheckNames[b], pairOk ? "ok" : "FAIL", status,
                        dist.ToString("F1", CultureInfo.InvariantCulture)));
                    if (!pairOk)
                    {
                        Vector3[] cs = path.corners;
                        Vector3 last = (cs != null && cs.Length > 0) ? cs[cs.Length - 1] : sampled[a];
                        Debug.Log(string.Format(CultureInfo.InvariantCulture,
                            LogPrefix + "  diag {0}->{1} last=({2:F1},{3:F1},{4:F1}) corners={5}",
                            CheckNames[a], CheckNames[b], last.x, last.y, last.z, cs != null ? cs.Length : 0));
                        Collider[] hits = Physics.OverlapBox(last + new Vector3(0f, 1.0f, 0f), new Vector3(2.6f, 1.4f, 2.6f), Quaternion.identity, ~0, QueryTriggerInteraction.Collide);
                        int shown = 0;
                        for (int h = 0; h < hits.Length && shown < 10; h++)
                        {
                            Collider c = hits[h];
                            if (c == null) continue;
                            if (c.bounds.size.y > 8f) continue;
                            GameObject go = c.gameObject;
                            shown++;
                            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                                LogPrefix + "  blocker {0} [{1}] trig={2} layer={3} b=({4:F1},{5:F1},{6:F1})..({7:F1},{8:F1},{9:F1})",
                                go.name, PathOf(c.transform), c.isTrigger, go.layer,
                                c.bounds.min.x, c.bounds.min.y, c.bounds.min.z, c.bounds.max.x, c.bounds.max.y, c.bounds.max.z));
                        }
                    }
                }
            }

            LastPathPassed = passed;
            LastPathTotal = total;
            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                LogPrefix + "pathcheck passed {0}/{1}", passed, total));
        }

        private static string PathOf(Transform t)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder(t.name);
            Transform p = t.parent;
            int guard = 0;
            while (p != null && guard++ < 8) { sb.Insert(0, p.name + "/"); p = p.parent; }
            return sb.ToString();
        }

        private static float PathLength(NavMeshPath path)
        {
            if (path == null) return 0f;
            Vector3[] c = path.corners;
            if (c == null || c.Length < 2) return 0f;
            float d = 0f;
            for (int i = 1; i < c.Length; i++) d += Vector3.Distance(c[i - 1], c[i]);
            return d;
        }
    }
}
