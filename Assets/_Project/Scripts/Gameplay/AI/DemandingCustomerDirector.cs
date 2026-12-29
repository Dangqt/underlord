using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay.Characters;
using Underlord.Gameplay.Characters.Nameplates;
using Underlord.Gameplay.WorldUI;
using UnityEngine;
using UnityEngine.AI;

namespace Underlord.Gameplay
{
    /// <summary>
    /// System 4 — customer preferences &amp; addiction runtime (docs/design/hands-loop.md §2.3, Sal's
    /// Wave B Core: RegularRules / RegularState / GameManager.DemandingRegular). Hooked regulars
    /// track the player down in the street and demand a fix; serve them or they give up.
    ///
    /// The director polls GameManager.DemandingRegular(currentCityId) on a checkSeconds throttle
    /// (1.0-2.0 s, default 1.5 s). When a demanding regular exists in the player's current city and
    /// no NPC represents them yet (and the active cap maxDemandingActive — default 1 — has room and
    /// no slot is in its cooldown), it spawns a customer-like NPC:
    ///   * procedural body via CharacterAssembler.SpawnCustomer(DemandsSeedFor(regular.id), ...)
    ///     (same wrapper-root layout as CustomerSpawner: wrapper root "Demanding_&lt;name&gt;" with
    ///     NavMeshAgent + CustomerEffects + DemandingCustomerBrain; the assembled character
    ///     (ProceduralCharacter, collider, nameplate) is a child at local zero),
    ///   * nameplate text = RegularState.displayName (NameplateAttacher.Attach with the regular's
    ///     name), plus a WorldTitleTag (title = displayName, subtitle = "Wants &lt;Product&gt; · +20%
    ///     tip" via HandsPromptFormat.DemandingWantsLine) and WorldLabelDirector.Scan(character)
    ///     for the unified world label,
    ///   * DemandingCustomerBrain (NpcBrain): Travel = chases the player (re-issues the NavMesh
    ///     destination when the player moved &gt; ~0.75 m or the path finished); within stopDistance
    ///     (2.2 m, planar) it stops, faces the player and switches to Work; Work chases again when
    ///     the player is beyond resumeDistance (3.0 m).
    /// The spawn point is the spot of `spots[]` nearest to the player (planar, ties lowest index),
    /// else own transform position + spawnOffset. The seed is FNV-1a of the regular id, so the same
    /// regular always looks the same.
    ///
    /// Served / refused detection (no new Core calls, no WorldState writes — read-only):
    ///   * Served: on each checkSeconds throttle the represented regular is re-read from
    ///     GameManager.Regulars (RegularRules.FindRegular): demanding == false after a matching sale
    ///     or deal (GameManager.Sell / TryCompleteDeal → RegularRules.RecordSale clears demanding and
    ///     pays the +regularDemandingTipPercent tip) → the NPC plays the happy reaction (happyEffectId
    ///     through CustomerEffects, default "hoppy" = the hop) and despawns after reactionSeconds (2 s).
    ///   * Refused: patienceSeconds (90 s) elapses, or the player stays beyond loseDistance (12 m)
    ///     for loseSeconds (20 s) → the NPC plays the angry reaction (angryEffectId, empty = none), one
    ///     Debug.Log line is written (HandsPromptFormat.DemandedGaveUpLine) and the NPC despawns after
    ///     reactionSeconds. Core has no refuse API yet (no `regular_refused` event, no Heat / dependence
    ///     change): nothing is mutated — see the notebook handoff for Sal.
    ///   * Quiet despawns: the regular vanished from Regulars, the player changed city, the state was
    ///     replaced (GameEvents.OnStateReplaced) or there is no active game.
    /// Cooldown: after a despawn the slot waits cooldownSeconds (30 s) before Idle may admit the next
    /// demand (plus up to one checkSeconds throttle) — at most one demand per cooldownSeconds.
    ///
    /// The state machine lives in the pure, engine-free <see cref="DemandingFlow"/> (one slot per
    /// flow, maxDemandingActive slots on this director, default 1 = one demanding NPC at a time).
    /// This component never writes WorldState / CityState and never calls a mutating Core verb.
    ///
    /// Inspector wiring (Mika): put ONE on RuntimeRoot/GameRoot (or the CustomerSpawners root next to
    /// CustomerSpawner), assign `playerTransform` (the Player root; empty falls back to the parent of
    /// Camera.main), `spots[]` (a few sidewalk/shop-front empties on the baked NavMesh; empty = own
    /// position + spawnOffset), optionally `poolRoot` (parent of the spawned roots; empty = this
    /// transform). Leave timings at their defaults unless tuning; `happyEffectId` = "hoppy".
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DemandingCustomerDirector : MonoBehaviour
    {
        public const int MaxSupportedDemanding = 4;

        [Header("Wiring")]
        [Tooltip("The Player root. Empty: the parent of Camera.main (the player root carries PlayerCamera under it).")]
        [SerializeField] private Transform playerTransform;
        [Tooltip("Street spawn points on the baked NavMesh (e.g. Customer_Spawn_A / sidewalk empties). Empty: own position + spawnOffset.")]
        [SerializeField] private Transform[] spots = new Transform[0];
        [Tooltip("Spawn offset from this transform when spots is empty.")]
        [SerializeField] private Vector3 spawnOffset = new Vector3(4f, 0f, 0f);
        [Tooltip("Optional parent for spawned NPC roots. Empty: this transform.")]
        [SerializeField] private Transform poolRoot;

        [Header("Demand flow")]
        [Tooltip("Maximum demanding NPCs at once (clamped 1..4; default 1 = one at a time).")]
        [SerializeField] private int maxDemandingActive = 1;
        [Tooltip("Seconds between GameManager.DemandingRegular(currentCityId) polls (clamped 1.0..2.0).")]
        [SerializeField] private float checkSeconds = 1.5f;
        [Tooltip("Seconds without a demanding NPC after a despawn before the next demand may spawn.")]
        [SerializeField] private float cooldownSeconds = 30f;
        [Tooltip("Seconds a demanding NPC waits to be served before giving up (timeout).")]
        [SerializeField] private float patienceSeconds = 90f;
        [Tooltip("Planar distance (metres) beyond which the player counts as walking away (lose timer).")]
        [SerializeField] private float loseDistance = 12f;
        [Tooltip("Seconds the player must stay beyond loseDistance before the regular gives up.")]
        [SerializeField] private float loseSeconds = 20f;
        [Tooltip("Seconds the happy / angry reaction plays before the NPC despawns.")]
        [SerializeField] private float reactionSeconds = 2f;

        [Header("NPC")]
        [Tooltip("Planar distance (metres) at which the NPC stops and faces the player to demand.")]
        [SerializeField] private float stopDistance = 2.2f;
        [Tooltip("Planar distance (metres) beyond which a waiting NPC chases the player again.")]
        [SerializeField] private float resumeDistance = 3.0f;
        [Tooltip("Chase speed in m/s (copied to NpcBrain.WalkSpeed).")]
        [SerializeField] private float chaseSpeed = 2.4f;
        [Tooltip("EffectData id played through CustomerEffects when the regular is served (empty = no reaction effect).")]
        [SerializeField] private string happyEffectId = "hoppy";
        [Tooltip("EffectData id played when the regular gives up (empty = none).")]
        [SerializeField] private string angryEffectId = "";
        [Tooltip("Write one Debug.Log line when a demanding regular gives up (timeout / too far).")]
        [SerializeField] private bool logGaveUp = true;

        private sealed class Slot
        {
            public readonly DemandingFlow flow = new DemandingFlow();
            public GameObject root;
            public DemandingCustomerBrain brain;
        }

        private readonly List<Slot> _slots = new List<Slot>();
        private readonly List<string> _represented = new List<string>();
        private bool _stateReplaced;

        /// <summary>Effective active cap (clamped 1..MaxSupportedDemanding).</summary>
        public int MaxActive
        {
            get
            {
                int cap = maxDemandingActive;
                if (cap < 1) cap = 1;
                if (cap > MaxSupportedDemanding) cap = MaxSupportedDemanding;
                return cap;
            }
        }

        /// <summary>Demanding NPCs active right now (Spawning / Waiting / Served / Refused slots).</summary>
        public int ActiveCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _slots.Count; i++)
                {
                    if (_slots[i].flow.HasActiveNpc) n++;
                }
                return n;
            }
        }

        /// <summary>True while at least one demanding NPC is active.</summary>
        public bool HasActiveDemand { get { return ActiveCount > 0; } }

        /// <summary>State of the first slot (slot 0) — Idle before the first Tick / without a game.</summary>
        public DemandingFlowState State { get { return _slots.Count > 0 ? _slots[0].flow.State : DemandingFlowState.Idle; } }

        /// <summary>State machine of the first slot (slot 0); never null after OnEnable / the first Tick.</summary>
        public DemandingFlow Flow
        {
            get
            {
                EnsureSlots();
                return _slots.Count > 0 ? _slots[0].flow : null;
            }
        }

        /// <summary>Read-only view of every slot's flow (count = MaxActive once EnsureSlots ran).</summary>
        public IReadOnlyList<DemandingFlow> Flows
        {
            get
            {
                EnsureSlots();
                List<DemandingFlow> list = new List<DemandingFlow>(_slots.Count);
                for (int i = 0; i < _slots.Count; i++) list.Add(_slots[i].flow);
                return list;
            }
        }

        /// <summary>Root GameObject of the first slot's active NPC (null when none is spawned).</summary>
        public GameObject ActiveRoot { get { return _slots.Count > 0 ? _slots[0].root : null; } }

        /// <summary>Brain of the first slot's active NPC (null when none is spawned).</summary>
        public DemandingCustomerBrain ActiveBrain { get { return _slots.Count > 0 ? _slots[0].brain : null; } }

        /// <summary>Programmatic wiring (tests / runtime setup); the Inspector fields are what Mika assigns.</summary>
        public void Configure(Transform player, Transform[] spawnSpots, Vector3 offset, int maxActive,
            float check, float cooldown, float patience, float loseMetres, float loseSecs, float reaction,
            float stopMetres, float resumeMetres, float speed)
        {
            playerTransform = player;
            spots = spawnSpots ?? new Transform[0];
            spawnOffset = offset;
            maxDemandingActive = maxActive;
            checkSeconds = check;
            cooldownSeconds = cooldown;
            patienceSeconds = patience;
            loseDistance = loseMetres;
            loseSeconds = loseSecs;
            reactionSeconds = reaction;
            stopDistance = stopMetres;
            resumeDistance = resumeMetres;
            chaseSpeed = speed;
            EnsureSlots();
            ApplyTunables();
        }

        private void OnEnable()
        {
            GameEvents.OnStateReplaced += HandleStateReplaced;
            EnsureSlots();
            ApplyTunables();
        }

        private void OnDisable()
        {
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            for (int i = 0; i < _slots.Count; i++)
            {
                Despawn(_slots[i]);
                _slots[i].flow.ResetFlow();
            }
            _stateReplaced = false;
        }

        private void HandleStateReplaced()
        {
            _stateReplaced = true;
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>
        /// Advances every slot by <paramref name="deltaTime"/> seconds and performs the resulting spawn /
        /// reaction / despawn. Public so tests and scripted flows can drive it with fixed steps.
        /// </summary>
        public void Tick(float deltaTime)
        {
            EnsureSlots();
            ApplyTunables();

            float dt = deltaTime > 0f && !float.IsNaN(deltaTime) && !float.IsInfinity(deltaTime) ? deltaTime : 0f;

            GameManager gm = GameManager.Instance;
            bool gameActive = gm != null && gm.State != null && gm.Config != null && gm.State.player != null;
            Transform player = ResolvePlayer();
            string cityId = gameActive ? (gm.State.player.currentCityId ?? "") : "";
            IReadOnlyList<RegularState> regulars = gameActive ? gm.Regulars : null;
            bool stateReplaced = _stateReplaced;
            _stateReplaced = false;

            for (int i = 0; i < _slots.Count; i++)
            {
                Slot slot = _slots[i];

                // Throttled poll target, recomputed per slot so a slot that spawned earlier in this Tick
                // is already represented: Core's own first demanding regular in the player's city
                // (GameManager.DemandingRegular -> RegularRules.FirstDemanding); when it is represented
                // already, the first demanding regular no slot represents yet.
                _represented.Clear();
                for (int k = 0; k < _slots.Count; k++)
                {
                    string id = _slots[k].flow.ActiveRegularId;
                    if (!string.IsNullOrEmpty(id)) _represented.Add(id);
                }
                string candidateId = "";
                if (gameActive)
                {
                    RegularState firstDemanding = gm.DemandingRegular(cityId);
                    if (firstDemanding != null && !string.IsNullOrEmpty(firstDemanding.id) && !DemandingFlow.IsRepresented(_represented, firstDemanding.id))
                    {
                        candidateId = firstDemanding.id;
                    }
                    else
                    {
                        candidateId = DemandingFlow.PickRegularId(regulars, cityId, _represented);
                    }
                }

                DemandingObservation obs = new DemandingObservation();
                obs.gameActive = gameActive;
                obs.stateReplaced = stateReplaced;
                obs.currentCityId = cityId;
                obs.playerPresent = player != null;
                if (gameActive)
                {
                    obs.demandingRegularId = candidateId;
                    obs.demandingCityId = cityId;
                    RegularState active = string.IsNullOrEmpty(slot.flow.ActiveRegularId)
                        ? null
                        : RegularRules.FindRegular(gm.State, slot.flow.ActiveRegularId);
                    obs.activeRegularExists = active != null;
                    obs.activeRegularDemanding = active != null && active.demanding;
                }
                if (player != null && slot.root != null)
                {
                    obs.distanceToPlayer = DemandingCustomerBrain.PlanarDistance(slot.root.transform.position, player.position);
                }
                DemandingStep step = slot.flow.Tick(dt, obs);
                ApplyStep(slot, step, gm, regulars);
            }
        }

        // ------------------------------------------------------------------ step application

        private void ApplyStep(Slot slot, DemandingStep step, GameManager gm, IReadOnlyList<RegularState> regulars)
        {
            if (step.spawn)
            {
                bool ok = TrySpawn(slot, step.regularId, gm);
                slot.flow.OnSpawnResult(ok);
            }
            else if (step.reaction != DemandingReaction.None && slot.brain != null)
            {
                slot.brain.PlayReaction(step.reaction == DemandingReaction.Happy);
            }

            if (step.reaction == DemandingReaction.Angry && logGaveUp)
            {
                string name = RegularName(regulars, slot.flow.LastRefusedRegularId);
                string reason = step.reason == DemandingFlowReason.TooFar
                    ? HandsPromptFormat.DemandingReasonTooFar
                    : HandsPromptFormat.DemandingReasonTimeout;
                Debug.Log("Underlord: " + HandsPromptFormat.DemandingGaveUpLine(name, reason));
            }

            if (step.despawn) Despawn(slot);
        }

        private void Despawn(Slot slot)
        {
            if (slot == null) return;
            if (slot.root != null)
            {
                Destroy(slot.root);
                slot.root = null;
            }
            slot.brain = null;
        }

        // ------------------------------------------------------------------ spawning

        private bool TrySpawn(Slot slot, string regularId, GameManager gm)
        {
            if (slot == null) return false;
            if (slot.root != null) return true;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Catalog == null) return false;
            RegularState regular = RegularRules.FindRegular(gm.State, regularId);
            if (regular == null) return false;

            Transform player = ResolvePlayer();
            Vector3 position;
            float yaw;
            if (!TrySpawnPoint(player, out position, out yaw))
            {
                Debug.LogWarning("Underlord: DemandingCustomerDirector has no spawn point.");
                return false;
            }

            string title = HandsPromptFormat.DemandingTitle(regular.displayName);
            string productName = ProductDisplayName(gm.Catalog, regular.favouriteProductId);
            int tipPercent = gm.Config != null ? gm.Config.regularDemandingTipPercent : 0;
            string demandLine = HandsPromptFormat.DemandingWantsLine(productName, tipPercent);

            Transform parent = poolRoot != null ? poolRoot : transform;
            GameObject root = new GameObject("Demanding_" + title);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

            GameObject characterGo;
            try
            {
                characterGo = CharacterAssembler.SpawnCustomer(DemandsSeedFor(regularId), root.transform, position, yaw);
            }
            catch (Exception)
            {
                characterGo = null;
            }
            if (characterGo == null)
            {
                Destroy(root);
                return false;
            }
            ProceduralCharacter character = characterGo.GetComponent<ProceduralCharacter>();

            // Nameplate: the regular's display name (replaces the seeded customer name).
            NameplateAttacher.Attach(characterGo, title, character != null ? character.HeadAnchor : null, false, HandsPromptFormat.RegularFallbackTitle);

            if (root.GetComponent<NavMeshAgent>() == null) root.AddComponent<NavMeshAgent>();
            CustomerEffects fx = root.GetComponent<CustomerEffects>();
            if (fx == null) fx = root.AddComponent<CustomerEffects>();
            if (fx != null && character != null) fx.Bind(character);

            DemandingCustomerBrain brain = root.GetComponent<DemandingCustomerBrain>();
            if (brain == null) brain = root.AddComponent<DemandingCustomerBrain>();
            if (brain == null)
            {
                Destroy(root);
                return false;
            }
            brain.Prepare(player, stopDistance, resumeDistance, chaseSpeed, fx, happyEffectId, angryEffectId);
            brain.BeginDemand();

            // Unified world label: title = regular name, subtitle = "Wants <Product> · +20% tip".
            WorldTitleTag tag = characterGo.AddComponent<WorldTitleTag>();
            tag.Configure(title, demandLine);
            WorldLabelDirector.Scan(characterGo.transform);

            slot.root = root;
            slot.brain = brain;
            return true;
        }

        private bool TrySpawnPoint(Transform player, out Vector3 position, out float yaw)
        {
            position = transform.position + spawnOffset;
            yaw = 0f;
            if (spots != null && spots.Length > 0)
            {
                float[] xs = new float[spots.Length];
                float[] zs = new float[spots.Length];
                for (int i = 0; i < spots.Length; i++)
                {
                    Transform s = spots[i];
                    if (s == null)
                    {
                        xs[i] = float.NaN;
                        zs[i] = float.NaN;
                        continue;
                    }
                    xs[i] = s.position.x;
                    zs[i] = s.position.z;
                }
                float px = player != null ? player.position.x : transform.position.x;
                float pz = player != null ? player.position.z : transform.position.z;
                int best = DemandingFlow.NearestSpotIndex(px, pz, xs, zs);
                if (best >= 0 && spots[best] != null)
                {
                    position = spots[best].position;
                    yaw = player != null ? YawToward(position, player.position) : spots[best].eulerAngles.y;
                    return true;
                }
            }
            if (player != null) yaw = YawToward(position, player.position);
            return true;
        }

        private Transform ResolvePlayer()
        {
            if (playerTransform != null) return playerTransform;
            Camera cam = Camera.main;
            if (cam != null && cam.transform.parent != null) playerTransform = cam.transform.parent;
            return playerTransform;
        }

        private void EnsureSlots()
        {
            int cap = MaxActive;
            while (_slots.Count < cap) _slots.Add(new Slot());
        }

        private void ApplyTunables()
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                DemandingFlow flow = _slots[i].flow;
                flow.CheckSeconds = checkSeconds;
                flow.CooldownSeconds = cooldownSeconds;
                flow.PatienceSeconds = patienceSeconds;
                flow.LoseDistance = loseDistance;
                flow.LoseSeconds = loseSeconds;
                flow.ReactionSeconds = reactionSeconds;
            }
        }

        private static string RegularName(IReadOnlyList<RegularState> regulars, string regularId)
        {
            if (regulars == null || string.IsNullOrEmpty(regularId)) return HandsPromptFormat.RegularFallbackTitle;
            for (int i = 0; i < regulars.Count; i++)
            {
                RegularState r = regulars[i];
                if (r == null || !string.Equals(r.id, regularId, StringComparison.Ordinal)) continue;
                return HandsPromptFormat.DemandingTitle(r.displayName);
            }
            return HandsPromptFormat.RegularFallbackTitle;
        }

        private static string ProductDisplayName(WorldCatalog catalog, string productId)
        {
            if (catalog == null || string.IsNullOrEmpty(productId)) return "";
            ProductData product = catalog.FindProduct(productId);
            if (product == null) return productId;
            return string.IsNullOrEmpty(product.displayName) ? (product.id ?? "") : product.displayName;
        }

        /// <summary>Deterministic seed for a regular's body: FNV-1a of the regular id (same regular = same look).</summary>
        public static int DemandsSeedFor(string regularId)
        {
            return DemandingFlow.SeedForRegular(regularId);
        }

        private static float YawToward(Vector3 from, Vector3 to)
        {
            double dx = to.x - from.x;
            double dz = to.z - from.z;
            if (Math.Abs(dx) < 1e-6 && Math.Abs(dz) < 1e-6) return 0f;
            return (float)(Math.Atan2(dx, dz) * 180.0 / Math.PI);
        }
    }

    /// <summary>
    /// The demanding regular's NPC brain (NpcBrain subclass, same FSM as every NPC):
    ///   Idle   - before BeginDemand
    ///   Travel - chases the player: NavMesh destination = player position, re-issued when the path
    ///            finished or the player moved more than repathDistance from the last destination
    ///   Work   - within stopDistance of the player: stopped, turning smoothly to face the player
    ///            (NpcBrain.FacePoint, shortest-arc at turnSpeedDeg); back to Travel when the
    ///            player gets beyond resumeDistance.
    /// The director despawns the root; this brain never moves the root by hand (only SetDestination /
    /// StopMoving + a yaw-only smooth rotation to face the player while demanding) and never
    /// writes state. YieldToPlayer is off: the regular walks up to its stopDistance on purpose
    /// and stops there (2.2 m default, well outside the player capsule).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DemandingCustomerBrain : NpcBrain
    {
        [Tooltip("The player moved this far (metres, planar) from the last chase destination -> re-issue SetDestination.")]
        [SerializeField] private float repathDistance = 0.75f;

        private Transform _player;
        private float _stopDistance = 2.2f;
        private float _resumeDistance = 3.0f;
        private bool _began;
        private bool _hasDestination;
        private Vector3 _lastDestination;
        private CustomerEffects _effects;
        private string _happyEffectId = "";
        private string _angryEffectId = "";

        /// <summary>Planar stop distance in metres (within this the NPC stops and demands).</summary>
        public float StopDistance { get { return _stopDistance; } }

        /// <summary>Planar distance beyond which a stopped NPC chases again.</summary>
        public float ResumeDistance { get { return _resumeDistance; } }

        /// <summary>True while the brain has a player target.</summary>
        public bool HasPlayer { get { return _player != null; } }

        protected override void OnAwake()
        {
            YieldToPlayer = false;
            if (_effects == null) _effects = GetComponent<CustomerEffects>();
            ChangeState(NpcState.Idle);
        }

        /// <summary>
        /// Director hook (called right after AddComponent, before BeginDemand): assigns the player
        /// target, the stop / resume distances, the chase speed and the reaction EffectData ids
        /// (resolved through GameManager.Catalog at reaction time; unknown / empty = no effect).
        /// </summary>
        public void Prepare(Transform player, float stopDistanceMetres, float resumeDistanceMetres, float chaseMetersPerSecond,
            CustomerEffects effects, string happyEffectId, string angryEffectId)
        {
            _player = player;
            _stopDistance = stopDistanceMetres > 0f ? stopDistanceMetres : 2.2f;
            _resumeDistance = resumeDistanceMetres > _stopDistance ? resumeDistanceMetres : _stopDistance + 0.8f;
            WalkSpeed = chaseMetersPerSecond > 0f ? chaseMetersPerSecond : 1.6f;
            if (effects != null) _effects = effects;
            if (_effects == null) _effects = GetComponent<CustomerEffects>();
            _happyEffectId = happyEffectId ?? "";
            _angryEffectId = angryEffectId ?? "";
        }

        /// <summary>Director hook: start chasing the player (Idle -> Travel).</summary>
        public void BeginDemand()
        {
            _began = true;
            ChangeState(NpcState.Travel);
        }

        /// <summary>
        /// Plays the reaction through CustomerEffects: the EffectData with id happyEffectId (served) or
        /// angryEffectId (gave up) from GameManager.Catalog. No-op when the id is empty / unknown or the
        /// component has no CustomerEffects.
        /// </summary>
        public void PlayReaction(bool happy)
        {
            if (_effects == null) return;
            string id = happy ? _happyEffectId : _angryEffectId;
            if (string.IsNullOrEmpty(id)) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Catalog == null) return;
            EffectData data = gm.Catalog.FindEffect(id);
            if (data != null) _effects.Apply(data);
        }

        protected override void OnAgentReady()
        {
            if (State == NpcState.Travel) MoveTowardPlayer(true);
        }

        protected override void OnStateEnter(NpcState state)
        {
            if (state == NpcState.Travel)
            {
                _hasDestination = false;
                MoveTowardPlayer(true);
            }
            else if (state == NpcState.Work)
            {
                StopMoving();
            }
        }

        protected override void OnStateUpdate(NpcState state)
        {
            if (!_began || _player == null)
            {
                if (state == NpcState.Travel) StopMoving();
                return;
            }

            if (state == NpcState.Travel)
            {
                float distance = PlanarDistance(transform.position, _player.position);
                if (distance <= _stopDistance)
                {
                    ChangeState(NpcState.Work);
                    return;
                }
                bool arrived = HasArrived();
                bool moved = _hasDestination && PlanarDistance(_lastDestination, _player.position) >= repathDistance;
                if (arrived || moved) MoveTowardPlayer(false);
            }
            else if (state == NpcState.Work)
            {
                FacePlayer(TickDelta);
                if (PlanarDistance(transform.position, _player.position) > _resumeDistance) ChangeState(NpcState.Travel);
            }
        }

        private void MoveTowardPlayer(bool force)
        {
            if (_player == null) return;
            Vector3 target = _player.position;
            if (!force && _hasDestination && PlanarDistance(_lastDestination, target) < repathDistance) return;
            _lastDestination = target;
            _hasDestination = true;
            SetDestination(target);
        }

        private void FacePlayer(float dt)
        {
            if (_player == null) return;
            FacePoint(_player.position, dt);
        }

        /// <summary>Planar (x/z) distance in metres between two positions.</summary>
        internal static float PlanarDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
