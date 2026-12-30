using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay.Characters;
using Underlord.Gameplay.WorldUI;
using UnityEngine;
using UnityEngine.AI;

namespace Underlord.Gameplay
{
    /// <summary>
    /// System 8 (law enforcement runtime) — roadside checkpoints (docs/design/hands-loop.md §3.2).
    /// Thin root: the state machine lives in the pure, engine-free <see cref="CheckpointFlow"/>;
    /// this component only builds / destroys the checkpoint objects and feeds the flow a snapshot
    /// of GameManager state every Tick. Core owns every rule (InvestigationRules /
    /// InvestigationRules.ScanContraband / FriskResult); nothing here writes WorldState or CityState.
    ///
    /// Per Tick (every frame; the flow throttles its own Idle poll to checkSeconds, default 1.5 s):
    ///   * observation = game active (State + player + Config), GameEvents.OnStateReplaced flag,
    ///     GameManager.IsJailed, GameManager.InvestigationState, player.currentCityId, planar
    ///     distance from the active checkpoint root to the player;
    ///   * step = flow.Tick(dt, observation):
    ///       spawn  -> the flow forces a checkpoint when InvestigationState is investigating /
    ///                 wanted / wanted_dead_or_alive (not while jailed) or its deterministic street
    ///                 roll hits (checkpointChancePerCheckPerMille, default 60 per mille per check);
    ///                 TrySpawn builds it at the checkpointSpots entry nearest the player within
    ///                 `radius` (else own position + spawnOffset): root "Checkpoint_<n>" with a
    ///                 WorldTitleTag (WorldLabelPresets.Hands("checkpoint"): "Checkpoint" /
    ///                 "Troopers — bags and trunks"), a "Search" child (BoxCollider on the
    ///                 interactable layer + SearchInteractable), two trooper bodies
    ///                 (CharacterAssembler.SpawnCop have wrapper roots "Trooper_1/2" carrying a
    ///                 NavMeshAgent + CheckpointTrooperBrain) and WorldLabelDirector.Scan(root);
    ///       active -> SearchInteractable.IsAvailable = step.promptActive (player within
    ///                 searchRange, default 3 m) and CheckpointTrooperBrain.SetMode(step.chase,
    ///                 step.promptActive): wanted / wanted_dead_or_alive + player out of range ->
    ///                 Travel (walk toward the player at moveSpeed); in range -> Work (stop + face);
    ///                 investigating -> stand (Idle), face the player when the player is in range;
    ///       despawn -> Destroy(root) after despawnSeconds (90), a city change, a jail booking,
    ///                 a state replace or a lost game; the flow then cools down cooldownSeconds (30);
    ///   * the runtime root also carries "CheckpointProps": a clean high-poly iron arch, cream sign board
    ///     and muted red/cream barricade (TownMeshKit meshes; visual only — no colliders, no lights);
    ///   * alternative keys (legacy Input, project Active Input Handling = Both): while the search
    ///     is available, [R] (resistKey) -> SearchInteractable.Resist() (ResolveFrisk(true)),
    ///     [F] (shoveKey) -> Assault(false), [G] (strikeKey) -> Assault(true); [E] stays the
    ///     PlayerInteractor -> SearchInteractable.Interact() (cooperate = ResolveFrisk(false)).
    ///
    /// Inspector wiring (Mika): one per scene on RuntimeRoot/Spawners (or GameRoot); assign
    /// playerTransform (the Player root; empty falls back to Camera.main.transform.parent), optional
    /// poolRoot, and checkpointSpots (street empties on the baked NavMesh; empty = own position +
    /// spawnOffset). Timings / radius / chance keep their defaults unless tuning. No prefab, no
    /// scene-time component on the checkpoint itself (everything is built at runtime and destroyed
    /// on despawn). The spawner never rebakes the NavMesh.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CheckpointSpawner : MonoBehaviour
    {
        public const int TroopersPerCheckpoint = 2;
        public const float SearchBoxSize = 3.2f;
        public const float TrooperSideOffset = 0.9f;
        public const float TrooperFrontOffset = 0.6f;

        [Header("Wiring")]
        [Tooltip("The Player root. Empty: the parent of Camera.main (the player root carries PlayerCamera under it).")]
        [SerializeField] private Transform playerTransform;
        [Tooltip("Candidate checkpoint spots on the baked NavMesh (street empties). The checkpoint spawns at the spot nearest the player within `radius`; empty -> own position + spawnOffset.")]
        [SerializeField] private Transform[] checkpointSpots = new Transform[0];
        [Tooltip("Optional parent for the spawned Checkpoint_<n> roots. Empty: this transform.")]
        [SerializeField] private Transform poolRoot;
        [Tooltip("Fallback spawn offset from this transform when no spot is within `radius` (or checkpointSpots is empty).")]
        [SerializeField] private Vector3 spawnOffset = new Vector3(4f, 0f, 0f);
        [Tooltip("Layer for the Search child's BoxCollider (8 = Interactable in this project; the player's interact ray only finds interactables on its mask).")]
        [SerializeField] private int interactableLayer = 8;

        [Header("Checkpoint flow")]
        [Tooltip("Placement radius (metres): the checkpoint spawns at the checkpointSpots entry nearest the player within this radius, else own position + spawnOffset.")]
        [SerializeField] private float radius = 14f;
        [Tooltip("Seconds between Idle polls for a new checkpoint (clamped >= 0.5).")]
        [SerializeField] private float checkSeconds = 1.5f;
        [Tooltip("Seconds a checkpoint stands before it closes and the cooldown starts.")]
        [SerializeField] private float despawnSeconds = 90f;
        [Tooltip("Trooper walk speed in m/s while pursuing a wanted player (copied to NpcBrain.WalkSpeed).")]
        [SerializeField] private float moveSpeed = 1.6f;
        [Tooltip("Distance (metres, planar) within which the search prompt is available and the troopers stop chasing and face the player.")]
        [SerializeField] private float searchRange = 3f;
        [Tooltip("Seconds after a checkpoint despawns before the next one may spawn (plus one checkSeconds poll).")]
        [SerializeField] private float cooldownSeconds = 30f;
        [Tooltip("Street-checkpoint chance per Idle poll, per mille (0..1000; 60 = 6 %). Forced checkpoints (investigating / wanted / wanted_dead_or_alive) ignore the roll.")]
        [SerializeField] private int checkpointChancePerCheckPerMille = 60;
        [Tooltip("Search kind on the runtime SearchInteractable: \"body\" (bags) or \"vehicle\" (trunk).")]
        [SerializeField] private string searchKind = SearchInteractable.BodyKind;

        [Header("Alternative keys (while the search is in range)")]
        [Tooltip("Read the alternative keys in Update (project Active Input Handling = Both). [E] stays PlayerInteractor -> Interact().")]
        [SerializeField] private bool handleAlternativeKeys = true;
        [Tooltip("Key that runs the checkpoint (SearchInteractable.Resist -> GameManager.ResolveFrisk(true)).")]
        [SerializeField] private KeyCode resistKey = KeyCode.R;
        [Tooltip("Key that bribes the trooper to avoid the search (SearchInteractable.Bribe -> GameManager.TryBribeOfficer).")]
        [SerializeField] private KeyCode bribeKey = KeyCode.V;
        [Tooltip("Planar distance (m) the player must sprint away after running ([R]) to shake the troopers and despawn the checkpoint.")]
        [SerializeField] private float escapeDistance = 28f;
        [Tooltip("Key that shoves the trooper (SearchInteractable.Assault(false) -> TryAssaultOfficer(false)).")]
        [SerializeField] private KeyCode shoveKey = KeyCode.F;
        [Tooltip("Key that strikes lethally (SearchInteractable.Assault(true) -> TryAssaultOfficer(true)).")]
        [SerializeField] private KeyCode strikeKey = KeyCode.G;

        private readonly CheckpointFlow _flow = new CheckpointFlow();
        private readonly List<CheckpointTrooperBrain> _troopers = new List<CheckpointTrooperBrain>();
        private GameObject _root;
        private SearchInteractable _search;
        private bool _stateReplaced;
        private int _spawnSequence;
        private Material _propCharcoalMat;
        private Material _propCreamMat;
        private Material _propRedMat;

        /// <summary>The pure state machine driving this spawner (never null).</summary>
        public CheckpointFlow Flow { get { return _flow; } }

        /// <summary>Current checkpoint phase (Idle / Active / Cooldown).</summary>
        public CheckpointFlowState State { get { return _flow.State; } }

        /// <summary>Root of the standing checkpoint ("Checkpoint_<n>"), or null when none is active.</summary>
        public GameObject ActiveRoot { get { return _root; } }

        /// <summary>The runtime SearchInteractable of the standing checkpoint (null when none).</summary>
        public SearchInteractable Search { get { return _search; } }

        /// <summary>Trooper brains of the standing checkpoint (read-only view; empty when none).</summary>
        public IReadOnlyList<CheckpointTrooperBrain> ActiveTroopers { get { return _troopers; } }

        /// <summary>Number of trooper bodies currently standing at the checkpoint (0 when none).</summary>
        public int ActiveCount { get { return _troopers.Count; } }

        /// <summary>True while a checkpoint stands in the street.</summary>
        public bool HasActiveCheckpoint { get { return _root != null; } }

        /// <summary>Id of the active / last admitted checkpoint ("checkpoint_1", ...; "" outside Active).</summary>
        public string CheckpointId { get { return _flow.CheckpointId; } }

        /// <summary>Procedural cop bodies created so far (= checkpoint spawn sequence; each checkpoint gets two).</summary>
        public int SpawnSequence { get { return _spawnSequence; } }

        /// <summary>Deterministic recipe seed for the trooper body at <paramref name="trooperIndex"/> (0 or 1) of checkpoint spawn number <paramref name="checkpointSequence"/>.</summary>
        public static int TrooperSeedFor(int checkpointSequence, int trooperIndex)
        {
            return unchecked(checkpointSequence * CopSpawner.CopSeedStride + (trooperIndex == 0 ? 0 : CustomerSpawner.CustomerSeedStride));
        }

        /// <summary>Programmatic wiring (tests / runtime setup); the Inspector fields are what Mika assigns.</summary>
        public void Configure(Transform player, Transform[] spots, Transform pool, Vector3 offset, int maxRadius, float check, float despawn,
            float speed, float range, float cooldown, int chancePerMille)
        {
            playerTransform = player;
            checkpointSpots = spots ?? new Transform[0];
            poolRoot = pool;
            spawnOffset = offset;
            radius = maxRadius;
            checkSeconds = check;
            despawnSeconds = despawn;
            moveSpeed = speed;
            searchRange = range;
            cooldownSeconds = cooldown;
            checkpointChancePerCheckPerMille = chancePerMille;
            ApplyTunables();
        }

        private void OnEnable()
        {
            GameEvents.OnStateReplaced += HandleStateReplaced;
            ApplyTunables();
        }

        private void OnDisable()
        {
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            DespawnActive();
            _flow.ResetFlow();
            _stateReplaced = false;
        }

        private void HandleStateReplaced()
        {
            _stateReplaced = true;
        }

        private void OnDestroy()
        {
            if (_propCharcoalMat != null) Destroy(_propCharcoalMat);
            if (_propCreamMat != null) Destroy(_propCreamMat);
            if (_propRedMat != null) Destroy(_propRedMat);
            _propCharcoalMat = null;
            _propCreamMat = null;
            _propRedMat = null;
        }

        private void Update()
        {
            Tick(Time.deltaTime);
            PollAlternativeKeys();
        }

        /// <summary>
        /// Advances the checkpoint flow by <paramref name="deltaTime"/> seconds and performs the
        /// resulting spawn / despawn / trooper mode changes. Public so tests and scripted flows can
        /// drive it with fixed steps.
        /// </summary>
        public void Tick(float deltaTime)
        {
            ApplyTunables();
            float dt = deltaTime > 0f && !float.IsNaN(deltaTime) && !float.IsInfinity(deltaTime) ? deltaTime : 0f;

            GameManager gm = GameManager.Instance;
            bool gameActive = gm != null && gm.State != null && gm.Config != null && gm.State.player != null;
            Transform player = ResolvePlayer();

            CheckpointObservation obs = new CheckpointObservation();
            obs.gameActive = gameActive;
            obs.stateReplaced = _stateReplaced;
            _stateReplaced = false;
            if (gameActive)
            {
                obs.jailed = gm.IsJailed;
                obs.investigationState = gm.InvestigationState;
                obs.cityId = gm.State.player.currentCityId ?? "";
            }
            obs.playerPresent = player != null;
            if (player != null && _root != null)
            {
                obs.distanceToPlayer = PlanarDistance(_root.transform.position, player.position);
            }

            CheckpointStep step = _flow.Tick(dt, obs);

            if (step.spawn)
            {
                bool ok = TrySpawn(step.checkpointId, player);
                _flow.OnSpawnResult(ok);
                if (ok && _root != null)
                {
                    // The observation distance was 0 before the root existed: compute the first frame's
                    // prompt / chase flags from the real spawn position.
                    bool inRange = player != null && PlanarDistance(_root.transform.position, player.position) <= searchRange;
                    bool wanted = CheckpointFlow.IsWantedState(obs.investigationState);
                    ApplyActiveFlags(inRange, wanted && !inRange);
                }
                return;
            }

            if (step.despawn)
            {
                DespawnActive();
                return;
            }

            if (_root != null)
            {
                // If the player chose [R] Run and sprinted out of escapeDistance, they shake the troopers!
                if (_search != null && string.Equals(_search.LastOutcome, Underlord.UI.LawPromptFormat.OutcomeResisted, StringComparison.Ordinal)
                    && player != null && PlanarDistance(_root.transform.position, player.position) >= escapeDistance)
                {
                    DespawnActive();
                    GameEvents.RaiseInteractionPrompt("Shook the troopers — search avoided!");
                    return;
                }
                ApplyActiveFlags(step.promptActive, step.chase);
            }
        }

        // ------------------------------------------------------------------ active flags / keys

        private void ApplyActiveFlags(bool promptActive, bool chase)
        {
            if (_search != null) _search.IsAvailable = promptActive;
            for (int i = 0; i < _troopers.Count; i++)
            {
                CheckpointTrooperBrain brain = _troopers[i];
                if (brain != null) brain.SetMode(chase, promptActive);
            }
        }

        /// <summary>Alternative keys while the search prompt is in range: [V] bribe, [R] run (Resist), [F] shove, [G] lethal strike.</summary>
        private void PollAlternativeKeys()
        {
            if (!handleAlternativeKeys) return;
            if (_search == null || !_search.IsAvailable || MinigameDirector.IsActive) return;
            if (Input.GetKeyDown(bribeKey))
            {
                _search.Bribe();
                return;
            }
            if (Input.GetKeyDown(resistKey))
            {
                _search.Resist();
                GameEvents.RaiseInteractionPrompt("Run! Sprint " + Mathf.RoundToInt(escapeDistance) + "m away to shake the troopers!");
                return;
            }
            if (Input.GetKeyDown(shoveKey))
            {
                _search.Assault(false);
                return;
            }
            if (Input.GetKeyDown(strikeKey))
            {
                _search.Assault(true);
            }
        }

        private void OnGUI()
        {
            if (_search == null || !_search.IsAvailable || MinigameDirector.IsActive) return;
            float w = Mathf.Min(760f, Screen.width - 40f);
            float x = (Screen.width - w) * 0.5f;
            float y = Screen.height - 150f;
            int bribeCost = _search.BribeCost;
            GUI.color = new Color(0.08f, 0.06f, 0.05f, 0.90f);
            GUI.Box(new Rect(x, y, w, 56f), "");
            GUI.color = new Color(1f, 0.84f, 0.48f, 1f);
            GUI.Label(new Rect(x + 14f, y + 6f, w - 28f, 22f),
                "POLICE CHECKPOINT — Contraband: " + _search.ContrabandUnits + " unit(s)");
            GUI.color = new Color(0.92f, 0.90f, 0.84f, 1f);
            GUI.Label(new Rect(x + 14f, y + 28f, w - 28f, 22f),
                "[E] Cooperate   ·   [V] Bribe ($" + bribeCost + ")   ·   [R] Run (sprint " + Mathf.RoundToInt(escapeDistance) + "m to escape)   ·   [F] Shove");
            GUI.color = Color.white;
        }

        // ------------------------------------------------------------------ spawning

        private bool TrySpawn(string checkpointId, Transform player)
        {
            Vector3 position;
            float yaw;
            ResolveSpawnPoint(player, out position, out yaw);
            string goName = PrettifyId(checkpointId);
            Transform parent = poolRoot != null ? poolRoot : transform;

            GameObject root = new GameObject(goName);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

            // Clean high-poly checkpoint set dressing: muted iron arch + cream sign + muted red/cream barricade
            // (TownMeshKit beveled boxes / smooth cylinders, visual only — no colliders, no lights, never blocks the
            // Search volume or the troopers' NavMesh).
            BuildCheckpointProps(root.transform);

            // Search child: the [E] interaction volume (box on the interactable layer + SearchInteractable).
            GameObject searchGo = new GameObject("Search");
            searchGo.transform.SetParent(root.transform, false);
            searchGo.transform.localPosition = Vector3.zero;
            searchGo.layer = interactableLayer;
            BoxCollider box = searchGo.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, SearchBoxSize * 0.5f, 0f);
            box.size = new Vector3(SearchBoxSize, SearchBoxSize, SearchBoxSize);
            SearchInteractable search = searchGo.AddComponent<SearchInteractable>();
            if (search == null)
            {
                Destroy(root);
                return false;
            }
            search.Configure(searchKind, checkpointId, null);
            search.IsAvailable = false;

            // Checkpoint label (WorldLabelPresets.Hands("checkpoint"): Checkpoint / Troopers — bags and trunks).
            WorldLabelPresets.Copy label = WorldLabelPresets.Hands("checkpoint");
            WorldTitleTag tag = root.AddComponent<WorldTitleTag>();
            if (tag != null) tag.Configure(label.Title, label.Subtitle);

            // Two trooper bodies: CopSpawner-style wrapper roots (NavMeshAgent + CheckpointTrooperBrain) with the assembled cop child.
            List<CheckpointTrooperBrain> brains = new List<CheckpointTrooperBrain>();
            int sequence = _spawnSequence;
            for (int i = 0; i < TroopersPerCheckpoint; i++)
            {
                GameObject wrapper = new GameObject("Trooper_" + (i + 1));
                wrapper.transform.SetParent(root.transform, false);
                wrapper.transform.localPosition = new Vector3(i == 0 ? -TrooperSideOffset : TrooperSideOffset, 0f, TrooperFrontOffset);
                wrapper.transform.localRotation = Quaternion.identity;

                float trooperYaw = player != null ? YawToward(wrapper.transform.position, player.position) : yaw;
                GameObject characterGo;
                try
                {
                    characterGo = CharacterAssembler.SpawnCop(TrooperSeedFor(sequence, i), wrapper.transform, wrapper.transform.position, trooperYaw);
                }
                catch (Exception)
                {
                    characterGo = null;
                }
                if (characterGo == null)
                {
                    Destroy(wrapper);
                    continue;
                }
                if (wrapper.GetComponent<NavMeshAgent>() == null) wrapper.AddComponent<NavMeshAgent>();
                CheckpointTrooperBrain brain = wrapper.GetComponent<CheckpointTrooperBrain>();
                if (brain == null) brain = wrapper.AddComponent<CheckpointTrooperBrain>();
                if (brain == null)
                {
                    Destroy(wrapper);
                    continue;
                }
                brain.Prepare(player, searchRange, moveSpeed);
                brains.Add(brain);
            }
            if (brains.Count == 0)
            {
                Destroy(root);
                return false;
            }
            _spawnSequence = sequence == int.MaxValue ? 0 : sequence + 1;

            WorldLabelDirector.Scan(root.transform);

            _root = root;
            _search = search;
            if (_search != null)
            {
                _search.Resolved -= OnSearchResolved;
                _search.Resolved += OnSearchResolved;
            }
            _troopers.Clear();
            _troopers.AddRange(brains);
            return true;
        }

        /// <summary>
        /// A search resolved on the standing checkpoint: a clean pass ("passed") or an arrest ("caught")
        /// ends the checkpoint - the troopers leave instead of blocking the street with a prompt that
        /// never changes. Resisting ("resisted_wanted") keeps the checkpoint (the troopers give chase).
        /// </summary>
        private void OnSearchResolved(FriskResult result)
        {
            if (result == null) return;
            string outcome = result.outcome ?? "";
            if (outcome != "passed" && outcome != "caught") return;
            _flow.EndActiveEarly();
            DespawnActive();
        }

        private void DespawnActive()
        {
            if (_search != null)
            {
                _search.Resolved -= OnSearchResolved;
            }
            if (_root != null)
            {
                Destroy(_root);
                _root = null;
            }
            _search = null;
            _troopers.Clear();
        }

        private void ResolveSpawnPoint(Transform player, out Vector3 position, out float yaw)
        {
            position = transform.position + spawnOffset;
            yaw = 0f;
            if (checkpointSpots == null || checkpointSpots.Length == 0) return;

            float[] xs = new float[checkpointSpots.Length];
            float[] zs = new float[checkpointSpots.Length];
            for (int i = 0; i < checkpointSpots.Length; i++)
            {
                Transform spot = checkpointSpots[i];
                if (spot == null)
                {
                    xs[i] = float.NaN;
                    zs[i] = float.NaN;
                    continue;
                }
                xs[i] = spot.position.x;
                zs[i] = spot.position.z;
            }
            float px = player != null ? player.position.x : transform.position.x;
            float pz = player != null ? player.position.z : transform.position.z;
            int best = CheckpointFlow.NearestSpotIndex(px, pz, xs, zs, radius);
            if (best >= 0 && checkpointSpots[best] != null)
            {
                position = checkpointSpots[best].position;
                yaw = checkpointSpots[best].eulerAngles.y;
            }

            // Compact layout v5 (docs/team/ashford-compact-v5-lod-nav.md §A): the Hardware Store front sits on the
            // Main St south sidewalk (relocated row_a footprint x 9..33, z 9.0..25.0, front z = 25.0, sidewalk
            // band z 25.0..26.5). Never trap the player right outside it (guard rect x 8..34, z 22.0..30.0): shift
            // any doorway-blocking checkpoint into the middle of Main St at (10, 30.0) — inside the asphalt
            // (z 26.5..33.5), clear of Center St 41..47 and Founders Ave -31..-25 — so the player can spot the
            // troopers and bypass them via the sidewalk.
            if (position.x >= 8f && position.x <= 34f && position.z >= 22.0f && position.z <= 30.0f)
            {
                position = new Vector3(10f, position.y, 30.0f);
            }
        }

        // ------------------------------------------------------------------ high-poly checkpoint props

        private void BuildCheckpointProps(Transform root)
        {
            GameObject props = new GameObject("CheckpointProps");
            props.transform.SetParent(root, false);
            props.transform.localPosition = Vector3.zero;
            props.transform.localRotation = Quaternion.identity;
            Transform t = props.transform;

            Material iron = EnsurePropMaterial(ref _propCharcoalMat, new Color(0.169f, 0.180f, 0.192f, 1f), 0.55f, 0.50f);   // charcoal #2B2E31
            Material cream = EnsurePropMaterial(ref _propCreamMat, new Color(0.894f, 0.847f, 0.745f, 1f), 0.05f, 0.30f);   // cream #E4D8BE
            Material red = EnsurePropMaterial(ref _propRedMat, new Color(0.651f, 0.314f, 0.247f, 1f), 0.10f, 0.40f);       // muted red #A6503F

            // Iron arch straddling the search volume (posts at x +/-1.85, outside the 3.2 m Search box).
            AddPropPart(t, "ArchPostL", TownMeshKit.SmoothCylinder(24), new Vector3(-1.85f, 1.35f, 0.95f), new Vector3(0.11f, 2.70f, 0.11f), iron);
            AddPropPart(t, "ArchPostR", TownMeshKit.SmoothCylinder(24), new Vector3(1.85f, 1.35f, 0.95f), new Vector3(0.11f, 2.70f, 0.11f), iron);
            AddPropPart(t, "ArchPostCapL", TownMeshKit.SmoothSphere(16, 10), new Vector3(-1.85f, 2.76f, 0.95f), new Vector3(0.16f, 0.16f, 0.16f), iron);
            AddPropPart(t, "ArchPostCapR", TownMeshKit.SmoothSphere(16, 10), new Vector3(1.85f, 2.76f, 0.95f), new Vector3(0.16f, 0.16f, 0.16f), iron);
            AddPropPart(t, "ArchTopBeam", TownMeshKit.BeveledBox(0.08f), new Vector3(0f, 2.62f, 0.95f), new Vector3(3.82f, 0.12f, 0.14f), iron);

            // Flat clean sign board (cream panel + muted red accent band).
            AddPropPart(t, "ArchSignPanel", TownMeshKit.BeveledBox(0.08f), new Vector3(0f, 2.30f, 0.95f), new Vector3(1.90f, 0.44f, 0.07f), cream);
            AddPropPart(t, "ArchSignBand", TownMeshKit.BeveledBox(0.08f), new Vector3(0f, 2.10f, 0.955f), new Vector3(1.70f, 0.06f, 0.08f), red);

            // Simple muted red / cream road-closed barricade at the checkpoint front.
            AddPropPart(t, "BarricadeBoard", TownMeshKit.BeveledBox(0.08f), new Vector3(0f, 0.46f, 1.05f), new Vector3(2.60f, 0.24f, 0.07f), red);
            AddPropPart(t, "BarricadeStripe", TownMeshKit.BeveledBox(0.08f), new Vector3(0f, 0.46f, 1.06f), new Vector3(2.30f, 0.07f, 0.08f), cream);
            AddPropPart(t, "BarricadeFootL", TownMeshKit.BeveledBox(0.08f), new Vector3(-1.05f, 0.17f, 1.05f), new Vector3(0.12f, 0.34f, 0.42f), iron);
            AddPropPart(t, "BarricadeFootR", TownMeshKit.BeveledBox(0.08f), new Vector3(1.05f, 0.17f, 1.05f), new Vector3(0.12f, 0.34f, 0.42f), iron);
        }

        private static void AddPropPart(Transform parent, string name, Mesh mesh, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject part = TownMeshKit.MeshObject(name, mesh, mat, parent);
            if (part == null) return;
            part.transform.localPosition = localPos;
            part.transform.localRotation = Quaternion.identity;
            part.transform.localScale = localScale;
        }

        private static Material EnsurePropMaterial(ref Material slot, Color color, float metallic, float smoothness)
        {
            if (slot != null) return slot;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) return null;
            Material m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            slot = m;
            return m;
        }

        // ------------------------------------------------------------------ helpers

        private Transform ResolvePlayer()
        {
            if (playerTransform != null) return playerTransform;
            Camera cam = Camera.main;
            if (cam != null && cam.transform.parent != null) playerTransform = cam.transform.parent;
            return playerTransform;
        }

        private void ApplyTunables()
        {
            _flow.CheckSeconds = checkSeconds;
            _flow.DespawnSeconds = despawnSeconds;
            _flow.CooldownSeconds = cooldownSeconds;
            _flow.SearchRange = Mathf.Min(searchRange, 3.8f);
            _flow.StreetChancePerMille = checkpointChancePerCheckPerMille;
        }

        private static string PrettifyId(string checkpointId)
        {
            string id = checkpointId ?? "";
            if (id.Length == 0) return "Checkpoint";
            return char.ToUpperInvariant(id[0]) + id.Substring(1);
        }

        private static float YawToward(Vector3 from, Vector3 to)
        {
            double dx = to.x - from.x;
            double dz = to.z - from.z;
            if (Math.Abs(dx) < 1e-6 && Math.Abs(dz) < 1e-6) return 0f;
            return (float)(Math.Atan2(dx, dz) * 180.0 / Math.PI);
        }

        internal static float PlanarDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
    /// <summary>
    /// Trooper brain at a checkpoint (NpcBrain subclass, same FSM as every NPC):
    ///   Idle   - standing at the post (no chase: investigating or a clear street check). Looks
    ///            around idly, turns smoothly to face a nearby player.
    ///   Travel - pursuing a wanted player: NavMesh destination = a braking distance short of the
    ///            player (NpcMovementRules.ApproachStoppingDistance: 1.2..1.5 m) re-issued when
    ///            the path finished or the player moved more than repathDistance from the last
    ///            issued target; stops and faces the player when within searchRange.
    ///   Work   - player in range: stopped, turning smoothly to face the player.
    /// Standing presence / give-way (movement pass): while standing (Idle / Work) the trooper
    /// turns smoothly toward the player when within facePlayerRange, otherwise plays the cheap
    /// idle look-around. If the player presses closer than giveWayRadius the trooper takes one
    /// sideways step (perpendicular to the player's approach, away from the checkpoint centre so
    /// the two troopers spread), holds that spot while the player stays close, then walks back to
    /// the post it was placed at - no per-frame re-aiming, so it never jitters. YieldToPlayer is
    /// off: a pursuing trooper approaches the player on purpose up to its stop distance.
    /// SetMode(chase, alert) is called by CheckpointSpawner every Tick from the pure CheckpointFlow
    /// flags (chase = wanted / wanted_dead_or_alive and out of range; alert = player within range).
    /// The brain never moves the root by hand (SetDestination / StopMoving + yaw-only smooth
    /// facing) and never reads or writes game state.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CheckpointTrooperBrain : NpcBrain
    {
        [Tooltip("The player moved this far (metres, planar) from the last chase destination -> re-issue SetDestination.")]
        [SerializeField] private float repathDistance = 0.75f;
        [Tooltip("Chase braking deceleration (m/s^2) for NpcMovementRules.ApproachStoppingDistance.")]
        [SerializeField] private float chaseBraking = 6f;
        [Tooltip("Minimum chase stop distance (metres) kept from the player.")]
        [SerializeField] private float chaseMinStop = 1.2f;
        [Tooltip("Maximum chase stop distance (metres) kept from the player.")]
        [SerializeField] private float chaseMaxStop = 1.5f;
        [Tooltip("While standing: turn to face the player within this planar distance (metres).")]
        [SerializeField] private float facePlayerRange = 4f;
        [Tooltip("While standing: the player closer than this (metres) makes the trooper step aside.")]
        [SerializeField] private float giveWayRadius = 0.8f;
        [Tooltip("How far (metres) the trooper steps sideways when the player pushes past.")]
        [SerializeField] private float giveWayStep = 0.55f;
        [Tooltip("Minimum seconds at the side spot before walking back to the post (and only once the player is clear).")]
        [SerializeField] private float giveWayHoldSec = 1.2f;

        private Transform _player;
        private float _searchRange = 3f;
        private bool _hasDestination;
        private Vector3 _lastDestination;
        private Vector3 _lastPlayer;
        private Vector3 _post;
        private bool _giveWay;
        private bool _giveWayAtSpot;
        private float _giveWayElapsed;
        private Vector3 _giveWayPoint;
        private bool _holding;

        /// <summary>Distance (metres, planar) within which a pursuing trooper stops and faces the player.</summary>
        public float SearchRange { get { return _searchRange; } }

        /// <summary>True while chasing the player (Travel).</summary>
        public bool IsPursuing { get { return State == NpcState.Travel; } }

        /// <summary>True while standing alert and facing the player (Work).</summary>
        public bool IsAlert { get { return State == NpcState.Work; } }

        /// <summary>True while the trooper has stepped aside for a player pushing past (until it is back on its post).</summary>
        public bool IsGivingWay { get { return _giveWay; } }

        /// <summary>Post the trooper was placed at (where it returns after stepping aside).</summary>
        public Vector3 Post { get { return _post; } }

        protected override void OnAwake()
        {
            YieldToPlayer = false;
            _post = transform.position;
            ChangeState(NpcState.Idle);
        }

        /// <summary>Director hook (right after AddComponent): player target, stop range and chase speed (NpcBrain.WalkSpeed).</summary>
        public void Prepare(Transform player, float searchRangeMetres, float chaseMetersPerSecond)
        {
            _player = player;
            _searchRange = searchRangeMetres > 0f ? searchRangeMetres : 3f;
            WalkSpeed = chaseMetersPerSecond > 0f ? chaseMetersPerSecond : 1.6f;
            _post = transform.position;
            ResetGiveWay();
        }

        /// <summary>Director hook (every Tick while the checkpoint is active): chase = walk to the player (Travel), alert = stand and face the player (Work), neither = Idle.</summary>
        public void SetMode(bool chase, bool alert)
        {
            if (chase)
            {
                if (State != NpcState.Travel) ChangeState(NpcState.Travel);
                return;
            }
            if (alert)
            {
                if (State != NpcState.Work) ChangeState(NpcState.Work);
                return;
            }
            if (State != NpcState.Idle) ChangeState(NpcState.Idle);
        }

        protected override void OnAgentReady()
        {
            if (State == NpcState.Travel) MoveTowardPlayer(true);
        }

        protected override void OnStateEnter(NpcState state)
        {
            if (state == NpcState.Travel)
            {
                ResetGiveWay();
                _hasDestination = false;
                MoveTowardPlayer(true);
            }
            else if (state == NpcState.Work)
            {
                StopMoving();
            }
            else if (state == NpcState.Idle)
            {
                StopMoving();
            }
        }

        protected override void OnStateUpdate(NpcState state)
        {
            if (state == NpcState.Travel)
            {
                UpdatePursuit();
            }
            else if (state == NpcState.Work || state == NpcState.Idle)
            {
                UpdateStanding(TickDelta);
            }
        }

        /// <summary>Chase: follow the player, but hold a braking distance short and stop at searchRange.</summary>
        private void UpdatePursuit()
        {
            if (_player == null)
            {
                if (_hasDestination) StopMoving();
                _hasDestination = false;
                return;
            }
            float distance = FlatDistance(transform.position, _player.position);
            if (distance <= _searchRange)
            {
                if (_hasDestination || !_holding)
                {
                    StopMoving();
                    _holding = true;
                }
                _hasDestination = false;
                return;
            }
            _holding = false;
            if (!_hasDestination)
            {
                MoveTowardPlayer(true);
                return;
            }
            bool arrived = HasArrived();
            bool moved = FlatDistance(_lastPlayer, _player.position) >= repathDistance;
            if (arrived || moved) MoveTowardPlayer(false);
        }

        /// <summary>Standing (Idle / Work): give-way step, else face the player / idle look-around.</summary>
        private void UpdateStanding(float dt)
        {
            Transform player = _player != null ? _player : NpcPlayerProbe.Player;
            if (player == null)
            {
                IdleLookAround(dt);
                return;
            }
            float dist = FlatDistance(transform.position, player.position);
            if (_giveWay)
            {
                _giveWayElapsed += dt;
                if (!_giveWayAtSpot && HasArrived()) _giveWayAtSpot = true;
                if (_giveWayAtSpot && _giveWayElapsed >= giveWayHoldSec && dist > giveWayRadius * 1.5f)
                {
                    // Player is clear: walk back to the post.
                    _giveWay = false;
                    _giveWayAtSpot = false;
                    SetDestination(_post);
                    return;
                }
                if (_giveWayAtSpot)
                {
                    if (dist <= facePlayerRange) FacePoint(player.position, dt);
                    else IdleLookAround(dt);
                }
                return;
            }
            if (dist < giveWayRadius && TryBeginGiveWay(player)) return;
            if (dist <= facePlayerRange) FacePoint(player.position, dt);
            else IdleLookAround(dt);
        }

        /// <summary>One sideways step away from the player's approach (spreads the two troopers); never re-aimed while active.</summary>
        private bool TryBeginGiveWay(Transform player)
        {
            Vector3 from = transform.position;
            float dx = player.position.x - from.x;
            float dz = player.position.z - from.z;
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (d < 0.01f) return false;
            float sx = -dz / d;
            float sz = dx / d;
            Transform root = transform.parent;
            if (root != null)
            {
                float rx = from.x - root.position.x;
                float rz = from.z - root.position.z;
                if (rx * sx + rz * sz < 0f)
                {
                    sx = -sx;
                    sz = -sz;
                }
            }
            Vector3 candidate = new Vector3(from.x + sx * giveWayStep, from.y, from.z + sz * giveWayStep);
            Vector3 sampled;
            if (!SampleNavMesh(candidate, out sampled, 1.0f)) return false;
            if (FlatDistance(sampled, player.position) <= d + 0.1f) return false;
            _giveWay = true;
            _giveWayAtSpot = false;
            _giveWayElapsed = 0f;
            _giveWayPoint = sampled;
            SetDestination(sampled);
            return true;
        }

        private void ResetGiveWay()
        {
            _giveWay = false;
            _giveWayAtSpot = false;
            _giveWayElapsed = 0f;
        }

        private void MoveTowardPlayer(bool force)
        {
            if (_player == null) return;
            Vector3 playerPos = _player.position;
            float dx = playerPos.x - transform.position.x;
            float dz = playerPos.z - transform.position.z;
            float dist = (float)Math.Sqrt(dx * dx + dz * dz);
            float stop = NpcMovementRules.ApproachStoppingDistance(WalkSpeed, chaseBraking, chaseMinStop, chaseMaxStop);
            if (dist <= stop + 0.05f)
            {
                // Inside the stop ring: hold position instead of walking into the player.
                if (_hasDestination || !_holding)
                {
                    StopMoving();
                    _holding = true;
                }
                _hasDestination = false;
                return;
            }
            float k = (dist - stop) / dist;
            Vector3 target = new Vector3(transform.position.x + dx * k, playerPos.y, transform.position.z + dz * k);
            if (!force && _hasDestination && FlatDistance(_lastDestination, target) < repathDistance) return;
            _lastDestination = target;
            _lastPlayer = playerPos;
            _hasDestination = true;
            _holding = false;
            SetDestination(target);
        }
    }
}
