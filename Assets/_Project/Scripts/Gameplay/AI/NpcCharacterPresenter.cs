using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay.Characters;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>Which preset character an NpcCharacterPresenter builds (dialogue / shop NPCs).</summary>
    public enum NpcCharacterPreset
    {
        Darlene = 0,
        Randy = 1,
        Shopkeeper = 2,
        Botanist = 3   // L2-07 / L2-05: Rosa the Botanist (Npcs/Rosa in the Back-Room Grow doorway)
    }

    /// <summary>
    /// Gives a hand-placed NPC root (Spur_DarlenePoint / Spur_RandyPoint / Hardware_NpcPoint) the
    /// procedurally generated preset character as its visual body (T-022).
    ///
    /// Put this on the NPC root next to DialogueRunner / WorkerBrain. On Awake it spawns the
    /// matching preset body as a child through CharacterAssembler.SpawnDarlene / SpawnRandy /
    /// SpawnShopkeeper / SpawnBotanist (CharacterPresets.Darlene() / Randy() / Shopkeeper() / Botanist()): body + head
    /// meshes, Head child, HeadAnchor, CapsuleCollider and - via ProceduralCharacter.Build() - the
    /// nameplate "Darlene" / "Randy" / "Shopkeeper" / "Rosa" (never attached a second time here). The root
    /// keeps the gameplay components (DialogueRunner, WorkerBrain); the generated child follows
    /// the root. The child's capsule collider sits under the root, so PlayerInteractor's
    /// GetComponentInParent<IInteractable>() on the hit collider still finds the root's interactable.
    ///
    /// Alternative: if the root itself already carries a ProceduralCharacter (a prefab or a
    /// hand-added component whose inspector archetype is set to Darlene / Randy / Shopkeeper),
    /// no child is spawned - the presenter simply exposes that character.
    ///
    /// Custom-recipe mode (Leap 1, L3+L4 — named recruits built from the seeded models):
    ///   with useCustomRecipe = true the body is a recipe from CharacterRecipeGenerator.ForArchetype(
    ///   customArchetype, customSeed) (Customer -> the seeded CustomerA/CustomerB variant; Cop -> officer
    ///   name; Botanist -> Rosa; ...) with the display name replaced by customDisplayName (blank/whitespace
    ///   keeps the generated name) and, when customHeight > 0, the height overridden (metres, clamped to
    ///   1.50-1.95, HeightScale = CharacterPresets.HeightScaleFor(clamped)). It spawns through
    ///   CharacterAssembler.Spawn(recipe, transform, transform.position, yaw) so the nameplate shows the
    ///   custom name (ProceduralCharacter.Build attaches it) and everything else (transform follow, yaw
    ///   offset, model/walk animator/palette paint) is the normal path. Programmatic: ConfigureCustom(...).
    ///   Preset mode (useCustomRecipe == false, the default) is unchanged.
    ///
    /// Fixed-model mode (narrative update, T-14 — NPC bonds / characters with an imported Char_* model):
    ///   with a non-blank customModelKey the body is built from THAT Resources/Characters model
    ///   (CharacterModelLibrary.Load(customModelKey), e.g. "Char_griff_doyle") through
    ///   CharacterAssembler.Spawn(BuildCustomModelRecipe(...)) — a Customer base recipe that only
    ///   carries ModelKey = the fixed key, DisplayName = customDisplayName and the optional height
    ///   (clamped 1.50-1.95; 0 keeps the 1.76 m default for the capsule / HeadAnchor sizing). The
    ///   model is static (root Body + Head, 2 renderers — the assembler adds no walk animator; the
    ///   presence layer may add an inert one lazily) and its colours are baked
    ///   in the FBX (nothing to paint); DefaultHeight("Char_*") is 0 so it renders at scale 1 (its
    ///   authored height). A key with no imported model falls back to the procedural Customer body
    ///   (same as every other missing model). Programmatic: ConfigureCustomModel(...).
    ///   Precedence: customModelKey > useCustomRecipe > preset.
    ///
    /// Presence layer (alive NPCs - player look-at + gestures + shop sale reaction):
    ///   The presenter lazily resolves the CharacterWalkAnimator on its character body (adding one
    ///   when the body has none yet) and drives it through the pure NpcPresenceRules:
    ///     - look-at: player within 4.5 m -> SetLookAtTarget(player); released beyond 5.5 m
    ///       (hysteresis) or on disable -> ClearLookAtTarget(). Head/torso only - the brain /
    ///       face-player yaw turn is untouched.
    ///     - sale: one static hook per active SalePoint (Sold is an instance event); the Shopkeeper
    ///       preset within 8 m of the serve position, else the nearest presenter within 8 m, plays
    ///       PlayGesture("sale") once.
    ///     - dialogue: while this object's DialogueRunner.IsOpen, PlayGesture("talk") every ~1.4 s
    ///       (phase-staggered per instance, waits for a playing gesture to finish).
    ///     - greet: player's first step inside 3.0 m (exit 3.4 m) -> PlayGesture("wave"), at most
    ///       once per 20 s.
    ///     - acknowledge: a subtle farewell when an interaction ends - the look-at is released
    ///       beyond 5.5 m after the player had come within 3.5 m during it, or this object's
    ///       dialogue just closed -> PlayGesture("acknowledge") once no dialog is open and no
    ///       gesture is playing (waits for the last "talk" to finish; a reopened dialogue drops the
    ///       pending cue), at most once per 6 s.
    ///     - react: a startle when the player rushes (planar speed sampled from the player position
    ///       each tick: 4.8-12 m/s - sprint is 6.24 m/s, walk 3.9 m/s, faster jumps are teleports)
    ///       into personal space (2.2 m, exit 2.6 m) on the rising edge of "sprinting inside
    ///       personal space", never during dialogue or while a gesture is playing, at most once
    ///       per 10 s -> PlayGesture("react"). The speed is read from the player probe transform
    ///       itself, so the presenter has no PlayerController dependency.
    ///   presenceAnimation / greetPlayer toggle the layer; view-only, no Core writes, no per-frame
    ///   allocations; everything is null-safe and inert when the body has no animatable parts.
    /// </summary>
    public sealed class NpcCharacterPresenter : MonoBehaviour
    {
        /// <summary>customHeight below this is clamped up to 1.50 m (recruit height override range).</summary>
        public const float CustomMinHeight = 1.50f;
        /// <summary>customHeight above this is clamped down to 1.95 m.</summary>
        public const float CustomMaxHeight = 1.95f;

        [Tooltip("Preset character to build: Darlene, Randy, Shopkeeper or Botanist (Rosa). Ignored when useCustomRecipe is set.")]
        [SerializeField] private NpcCharacterPreset preset = NpcCharacterPreset.Darlene;
        [Tooltip("Extra yaw (degrees) added to the root's own yaw for the generated body's facing.")]
        [SerializeField] private float yawOffsetDegrees = 0f;

        [Header("Custom recipe (named recruits / NPCs on the seeded models); overrides the preset when enabled")]
        [Tooltip("When set, the body is a CharacterRecipeGenerator.ForArchetype(customArchetype, customSeed) recipe with the custom name / height below.")]
        [SerializeField] private bool useCustomRecipe = false;
        [Tooltip("Archetype for the custom recipe: Customer (seeded CustomerA/CustomerB look), Cop, Botanist, Darlene, Randy, Shopkeeper, Player.")]
        [SerializeField] private CharacterArchetype customArchetype = CharacterArchetype.Customer;
        [Tooltip("Seed for the custom recipe (Customer: even -> CustomerA model, odd -> CustomerB model; parts/palette/name are deterministic per seed).")]
        [SerializeField] private int customSeed = 0;
        [Tooltip("Nameplate text. Blank / whitespace keeps the name generated for the archetype+seed (customer first name, officer name, 'Rosa', ...).")]
        [SerializeField] private string customDisplayName = "";
        [Tooltip("Body height in metres for the custom recipe (clamped 1.50-1.95). 0 keeps the height generated for the archetype+seed.")]
        [SerializeField] private float customHeight = 0f;
        [Tooltip("Fixed Resources/Characters model key (e.g. \"Char_griff_doyle\" for an NPC bond). When set, the body is that imported model with the custom name / height below; overrides the preset and the seeded custom recipe.")]
        [SerializeField] private string customModelKey = "";

        [Header("Presence (NPC movement pass; only when this object has no NpcBrain)")]
        [Tooltip("Turn the root smoothly to face the player when they come within facePlayerRange. Skipped when this object carries an NpcBrain (the brain owns facing, e.g. Darlene's WorkerBrain).")]
        [SerializeField] private bool facePlayerInRange = true;
        [Tooltip("Planar distance (m) within which the presenter turns to face the player.")]
        [SerializeField] private float facePlayerRange = 3f;
        [Tooltip("Degrees per second of the smooth face-the-player turn.")]
        [SerializeField] private float faceTurnSpeedDeg = 300f;

        [Header("Presence animation (look-at + gestures; CharacterWalkAnimator on the body)")]
        [Tooltip("When set, the NPC looks at a nearby player (starts within ~4.5 m, released past ~5.5 m), speaks with a 'talk' gesture while its DialogueRunner is open, plays 'sale' when a nearby SalePoint completes a sale, 'acknowledge' when the player leaves / dialogue closes and 'react' when the player sprints into personal space.")]
        [SerializeField] private bool presenceAnimation = true;
        [Tooltip("Wave once when the player first comes within ~3 m (at most once every ~20 s).")]
        [SerializeField] private bool greetPlayer = true;

        private ProceduralCharacter _character;
        private NpcBrain _brain;
        private bool _brainResolved;

        // --- presence layer (view only; reset on disable)
        private CharacterWalkAnimator _animator;
        private ProceduralCharacter _animatorOwner;
        private DialogueRunner _dialogue;
        private bool _dialogueLookupDone;
        private float _nextDialogueLookupAt;
        private Transform _lookTarget;
        private CharacterWalkAnimator _lookAnimator;
        private bool _lookingAtPlayer;
        private bool _playerNear;
        private float _lastGreetAt = -NpcPresenceRules.GreetCooldownSeconds;
        private float _nextTalkAt;
        private bool _talking;
        private bool _lookedClose;
        private bool _ackPending;
        private float _lastAckAt = -NpcPresenceRules.AcknowledgeCooldownSeconds;
        private bool _playerInPersonalSpace;
        private bool _reactAlerted;
        private float _lastReactAt = -NpcPresenceRules.ReactCooldownSeconds;
        private float _prevPlayerX;
        private float _prevPlayerZ;
        private float _playerSampleAt;
        private bool _hasPlayerSample;
        private int _instanceKey;
        private static int _nextInstanceKey;

        private static readonly List<NpcCharacterPresenter> ActivePresenters = new List<NpcCharacterPresenter>();
        private static readonly List<SalePoint> SalePointHooks = new List<SalePoint>();
        private static readonly List<Action<SaleResult>> SalePointHandlers = new List<Action<SaleResult>>();
        private static float _nextSaleScanAt;
        private static int _lastSaleScanFrame = -1;

        /// <summary>Preset this presenter builds (used when UseCustomRecipe is false).</summary>
        public NpcCharacterPreset Preset { get { return preset; } }

        /// <summary>The generated character (null before Awake / EnsureCharacter, or on failure).</summary>
        public ProceduralCharacter Character { get { return _character; } }

        /// <summary>True when the presenter builds a custom (archetype + seed + name + optional height) recipe instead of a preset.</summary>
        public bool UseCustomRecipe { get { return useCustomRecipe; } }

        public CharacterArchetype CustomArchetype { get { return customArchetype; } }
        public int CustomSeed { get { return customSeed; } }
        public string CustomDisplayName { get { return customDisplayName; } }
        public float CustomHeight { get { return customHeight; } }
        public float YawOffsetDegrees { get { return yawOffsetDegrees; } }

        /// <summary>Fixed Resources/Characters model key for fixed-model mode ("" = off; never null).</summary>
        public string CustomModelKey { get { return customModelKey ?? string.Empty; } }

        /// <summary>True when the presenter builds the fixed model key <see cref="CustomModelKey"/> (NPC bonds, Char_* models).</summary>
        public bool UseCustomModel { get { return !string.IsNullOrEmpty(customModelKey); } }

        /// <summary>True while the body is looking at the player (CharacterWalkAnimator look-at).</summary>
        public bool IsLookingAtPlayer { get { return _lookingAtPlayer; } }

        /// <summary>True while an open DialogueRunner on this object drives the "talk" gesture loop.</summary>
        public bool IsTalking { get { return _talking; } }

        /// <summary>True when the presence layer (look-at + gestures) is enabled on this presenter.</summary>
        public bool PresenceEnabled { get { return presenceAnimation; } }

        /// <summary>Display name of the preset ("Darlene", "Randy", "Shopkeeper", "Rosa").</summary>
        public static string DisplayNameFor(NpcCharacterPreset which)
        {
            switch (which)
            {
                case NpcCharacterPreset.Randy: return CharacterNames.RandyName;
                case NpcCharacterPreset.Shopkeeper: return CharacterNames.ShopkeeperName;
                case NpcCharacterPreset.Botanist: return CharacterNames.BotanistName;
                default: return CharacterNames.DarleneName;
            }
        }

        /// <summary>Fresh preset recipe (CharacterPresets.Darlene / Randy / Shopkeeper / Botanist).</summary>
        public static CharacterRecipe RecipeFor(NpcCharacterPreset which)
        {
            switch (which)
            {
                case NpcCharacterPreset.Randy: return CharacterPresets.Randy();
                case NpcCharacterPreset.Shopkeeper: return CharacterPresets.Shopkeeper();
                case NpcCharacterPreset.Botanist: return CharacterPresets.Botanist();
                default: return CharacterPresets.Darlene();
            }
        }

        /// <summary>Spawns the preset body under parent at position / yawDeg (CharacterAssembler.SpawnDarlene / SpawnRandy / SpawnShopkeeper / SpawnBotanist).</summary>
        public static GameObject SpawnPresetBody(NpcCharacterPreset which, Transform parent, Vector3 position, float yawDeg)
        {
            switch (which)
            {
                case NpcCharacterPreset.Randy: return CharacterAssembler.SpawnRandy(parent, position, yawDeg);
                case NpcCharacterPreset.Shopkeeper: return CharacterAssembler.SpawnShopkeeper(parent, position, yawDeg);
                case NpcCharacterPreset.Botanist: return CharacterAssembler.SpawnBotanist(parent, position, yawDeg);
                default: return CharacterAssembler.SpawnDarlene(parent, position, yawDeg);
            }
        }

        /// <summary>
        /// Pure custom-recipe builder (no scene objects): CharacterRecipeGenerator.ForArchetype(archetype, seed),
        /// then the display name override (non-blank wins, trimmed; blank keeps the generated name) and the
        /// optional height override (heightMeters > 0 -> HeightScale = CharacterPresets.HeightScaleFor(clamp(h,
        /// 1.50, 1.95)); 0 / negative / NaN keeps the generated height). Deterministic: the same inputs always
        /// produce the same recipe (parts, palette, name, height).
        /// </summary>
        public static CharacterRecipe BuildCustomRecipe(CharacterArchetype archetype, int seed, string displayName, float heightMeters)
        {
            CharacterRecipe recipe = CharacterRecipeGenerator.ForArchetype(archetype, seed);
            string trimmed = displayName != null ? displayName.Trim() : string.Empty;
            if (trimmed.Length > 0) recipe.DisplayName = trimmed;
            if (heightMeters > 0f)
            {
                float clamped = Mathf.Clamp(heightMeters, CustomMinHeight, CustomMaxHeight);
                recipe.HeightScale = CharacterPresets.HeightScaleFor(clamped);
            }
            return recipe;
        }

        /// <summary>
        /// Pure fixed-model builder (no scene objects): a Customer base recipe (the procedural fallback
        /// when the model is missing) with ModelKey = the trimmed model key, the display-name override
        /// (non-blank wins, trimmed) and the optional height override (heightMeters &gt; 0 -&gt; HeightScale =
        /// HeightScaleFor(clamp(h, 1.50, 1.95)); 0 / negative / NaN keeps the Customer default 1.76 m).
        /// The Char_* models are authored at their real height and render at scale 1
        /// (DefaultHeight("Char_*") == 0), so pass the manifest height here to size the capsule collider
        /// and HeadAnchor to the model. Returns null for a blank model key.
        /// </summary>
        public static CharacterRecipe BuildCustomModelRecipe(string modelKey, string displayName, float heightMeters)
        {
            string key = modelKey != null ? modelKey.Trim() : string.Empty;
            if (key.Length == 0) return null;
            CharacterRecipe recipe = CharacterPresets.CustomerDefault();
            recipe.ModelKey = key;
            CharacterFamilyStyle.ApplyToRecipe(recipe, key);
            string trimmed = displayName != null ? displayName.Trim() : string.Empty;
            if (trimmed.Length > 0) recipe.DisplayName = trimmed;
            if (heightMeters > 0f)
            {
                float clamped = Mathf.Clamp(heightMeters, CustomMinHeight, CustomMaxHeight);
                recipe.HeightScale = CharacterPresets.HeightScaleFor(clamped);
            }
            return recipe;
        }

        /// <summary>Recipe for the presenter's current mode: fixed model (BuildCustomModelRecipe), custom (BuildCustomRecipe) or preset (RecipeFor).</summary>
        public CharacterRecipe BuildRecipe()
        {
            if (UseCustomModel) return BuildCustomModelRecipe(customModelKey, customDisplayName, customHeight);
            if (!useCustomRecipe) return RecipeFor(preset);
            return BuildCustomRecipe(customArchetype, customSeed, customDisplayName, customHeight);
        }

        private void Awake()
        {
            EnsureCharacter();
        }

        private void OnEnable()
        {
            if (!ActivePresenters.Contains(this)) ActivePresenters.Add(this);
            _instanceKey = ++_nextInstanceKey;
            _playerNear = false;
            _talking = false;
            ResetReactionState();
            if (ActivePresenters.Count == 1)
            {
                _nextSaleScanAt = 0f;
                _lastSaleScanFrame = -1;
            }
        }

        private void OnDisable()
        {
            ActivePresenters.Remove(this);
            ClearLookAt();
            _talking = false;
            _playerNear = false;
            ResetReactionState();
            _dialogueLookupDone = false;
            if (ActivePresenters.Count == 0) UnhookAllSalePoints();
        }

        /// <summary>
        /// Per-frame presence tick (no allocations, no scene lookups): one planar distance² to the
        /// player, then the pure NpcPresenceRules decisions drive the look-at target, the dialogue
        /// talk loop, the acknowledge / react cues and the greet wave. Sale gestures arrive through
        /// the static SalePoint hook (HandleSale), never from here. The body only calls helpers -
        /// every GetComponent / probe stays in the throttled helpers outside this method. The
        /// face-player turn below is the legacy standing presence for brain-less dialogue NPCs
        /// (Randy, Shopkeeper, Rosa, the recruits): turn the root smoothly toward a nearby player
        /// (shortest arc at faceTurnSpeedDeg, yaw only). The presenter never moves the root; a brain
        /// on the same object (Darlene) owns facing.
        /// </summary>
        private void Update()
        {
            Transform player = NpcPlayerProbe.Player;
            float distSq = float.PositiveInfinity;
            if (player != null)
            {
                Vector3 pp = player.position;
                Vector3 sp = transform.position;
                distSq = NpcPresenceRules.PlanarDistanceSqr(pp.x, pp.z, sp.x, sp.z);
            }
            float now = Time.time;

            if (presenceAnimation)
            {
                RefreshSaleHooks(now);
                UpdateLookAt(player, distSq);
                UpdateDialogue(now);
                UpdateReactions(player, distSq, now);
                if (greetPlayer) UpdateGreet(distSq, now);
                else _playerNear = false;
            }
            else
            {
                if (_lookingAtPlayer || _lookTarget != null) ClearLookAt();
                _talking = false;
                _playerNear = false;
                ResetReactionState();
            }

            UpdateFacePlayer(player, distSq);
        }

        private void UpdateFacePlayer(Transform player, float distSq)
        {
            if (!facePlayerInRange) return;
            if (!_brainResolved)
            {
                _brainResolved = true;
                _brain = GetComponent<NpcBrain>();
            }
            if (_brain != null) return;
            if (player == null) return;
            if (distSq > facePlayerRange * facePlayerRange || distSq < 0.0001f) return;
            float dx = player.position.x - transform.position.x;
            float dz = player.position.z - transform.position.z;
            float target = NpcMovementRules.YawToward(0f, 0f, dx, dz);
            float next = NpcMovementRules.TurnStep(transform.eulerAngles.y, target, faceTurnSpeedDeg, Time.deltaTime);
            transform.rotation = Quaternion.Euler(0f, next, 0f);
        }

        // ------------------------------------------------------------------ presence layer

        /// <summary>
        /// The body's CharacterWalkAnimator (walk + alive-NPC look-at / gestures). Resolved lazily
        /// through ProceduralCharacter.EnsureWalkAnimator, which returns the animator attached at
        /// build time (limb models) or adds and configures one on the character GameObject (static
        /// FBX / procedural fallback; single instance by [DisallowMultipleComponent]); null for the
        /// playable body or before the character is built. Re-resolved when the body or its
        /// animator was replaced.
        /// </summary>
        private CharacterWalkAnimator ResolveAnimator()
        {
            ProceduralCharacter ch = _character;
            if (ch == null) return null;
            if (_animator != null && _animatorOwner == ch) return _animator;
            _animatorOwner = ch;
            _animator = ch.EnsureWalkAnimator();
            return _animator;
        }

        private void ClearLookAt()
        {
            _lookTarget = null;
            _lookAnimator = null;
            _lookingAtPlayer = false;
            if (_animator != null) _animator.ClearLookAtTarget();
        }

        private void UpdateLookAt(Transform player, float distSq)
        {
            bool shouldLook = player != null && NpcPresenceRules.ShouldLookAt(_lookingAtPlayer, distSq);
            if (!shouldLook)
            {
                if (_lookingAtPlayer || _lookTarget != null)
                {
                    // released: acknowledge only if the player had really come close during this look-at
                    if (NpcPresenceRules.EndsInteractionByLookExit(_lookingAtPlayer, false, player != null, _lookedClose, distSq))
                        _ackPending = true;
                    ClearLookAt();
                }
                _lookedClose = false;
                return;
            }
            CharacterWalkAnimator anim = ResolveAnimator();
            if (anim == null)
            {
                _lookTarget = null;
                _lookAnimator = null;
                _lookingAtPlayer = false;
                _lookedClose = false;
                return;
            }
            if (!(_lookingAtPlayer && _lookTarget == player && _lookAnimator == anim))
            {
                anim.SetLookAtTarget(player);
                _lookTarget = player;
                _lookAnimator = anim;
                _lookingAtPlayer = true;
            }
            if (NpcPresenceRules.IsCloseForAcknowledge(distSq)) _lookedClose = true;
        }

        private DialogueRunner ResolveDialogueRunner(float now)
        {
            if (_dialogue != null) return _dialogue;
            if (_dialogueLookupDone && now < _nextDialogueLookupAt) return null;
            _dialogueLookupDone = true;
            _nextDialogueLookupAt = now + NpcPresenceRules.RetrySeconds;
            _dialogue = GetComponent<DialogueRunner>();
            return _dialogue;
        }

        private void UpdateDialogue(float now)
        {
            DialogueRunner runner = ResolveDialogueRunner(now);
            bool open = runner != null && runner.IsOpen;
            if (!open)
            {
                if (_talking)
                {
                    _talking = false;
                    _ackPending = true; // dialogue closed -> acknowledge once the talk gesture is idle
                }
                return;
            }
            if (!_talking)
            {
                _talking = true;
                _ackPending = false; // a reopened dialogue supersedes a pending farewell; never fights talk
                float stagger = NpcPresenceRules.TalkStaggerSeconds(_instanceKey, NpcPresenceRules.TalkGesturePeriodSeconds);
                _nextTalkAt = NpcPresenceRules.OpenTalkSchedule(now, stagger, NpcPresenceRules.TalkGesturePeriodSeconds);
            }
            if (!NpcPresenceRules.ShouldTalk(open, now, _nextTalkAt)) return;
            CharacterWalkAnimator anim = ResolveAnimator();
            if (anim == null) return;
            if (anim.IsPlayingGesture) return; // let the current gesture finish; the talk tick stays due
            anim.PlayGesture(NpcPresenceRules.TalkGestureKind);
            _nextTalkAt = NpcPresenceRules.NextTalkTime(now, _nextTalkAt, NpcPresenceRules.TalkGesturePeriodSeconds);
        }

        /// <summary>
        /// Subtle reaction cues (view only): acknowledge (interaction ended) and react (the player
        /// rushed into personal space). Runs after UpdateLookAt / UpdateDialogue so a look-at
        /// release or a dialogue close on this frame already set the pending acknowledge cue.
        /// </summary>
        private void UpdateReactions(Transform player, float distSq, float now)
        {
            UpdateAcknowledgement(now);
            UpdateReact(distSq, SamplePlayerSpeed(player, now), now);
        }

        /// <summary>Plays the pending "acknowledge" once: never during dialogue, never while a gesture is playing, 6 s cooldown.</summary>
        private void UpdateAcknowledgement(float now)
        {
            if (!_ackPending) return;
            CharacterWalkAnimator anim = ResolveAnimator();
            if (anim == null)
            {
                _ackPending = false;
                return;
            }
            if (!NpcPresenceRules.ShouldAcknowledge(true, _talking, anim.IsPlayingGesture, now - _lastAckAt)) return;
            _ackPending = false;
            if (anim.PlayGesture(NpcPresenceRules.AcknowledgeGestureKind)) _lastAckAt = now;
        }

        /// <summary>
        /// Startle when the player rushes into personal space: edge of "rushing while inside the
        /// 2.2 m (exit 2.6 m) personal-space latch", never during dialogue / while a gesture plays,
        /// 10 s cooldown. A teleport / respawn speed spike is not a rush (IsRushing upper bound).
        /// </summary>
        private void UpdateReact(float distSq, float playerSpeed, float now)
        {
            bool inSpace = NpcPresenceRules.IsInPersonalSpace(_playerInPersonalSpace, distSq);
            _playerInPersonalSpace = inSpace;
            bool rushing = NpcPresenceRules.IsRushing(playerSpeed);
            bool wasAlert = _reactAlerted;
            _reactAlerted = rushing && inSpace;
            if (wasAlert || !rushing || !inSpace || _talking) return;
            if (now - _lastReactAt < NpcPresenceRules.ReactCooldownSeconds) return;
            CharacterWalkAnimator anim = ResolveAnimator();
            if (anim == null) return;
            if (!NpcPresenceRules.ShouldReact(wasAlert, rushing, _talking, anim.IsPlayingGesture, inSpace, now - _lastReactAt)) return;
            if (anim.PlayGesture(NpcPresenceRules.ReactGestureKind)) _lastReactAt = now;
        }

        /// <summary>
        /// Planar player speed (m/s) from the probe transform position between two ticks: no
        /// component lookup, no allocation. NaN on the first tick, a null player, a non-positive
        /// frame time or NaN coordinates (never a rush).
        /// </summary>
        private float SamplePlayerSpeed(Transform player, float now)
        {
            if (player == null)
            {
                _hasPlayerSample = false;
                return float.NaN;
            }
            Vector3 pp = player.position;
            float speed = float.NaN;
            if (_hasPlayerSample) speed = NpcPresenceRules.PlanarSpeed(_prevPlayerX, _prevPlayerZ, pp.x, pp.z, now - _playerSampleAt);
            _prevPlayerX = pp.x;
            _prevPlayerZ = pp.z;
            _playerSampleAt = now;
            _hasPlayerSample = true;
            return speed;
        }

        /// <summary>Drops every tick-local reaction latch (disable / presence off / enable): no stale cue or startle survives.</summary>
        private void ResetReactionState()
        {
            _lookedClose = false;
            _ackPending = false;
            _playerInPersonalSpace = false;
            _reactAlerted = false;
            _hasPlayerSample = false;
        }

        private void UpdateGreet(float distSq, float now)
        {
            bool wasNear = _playerNear;
            _playerNear = NpcPresenceRules.IsNearForGreet(wasNear, distSq);
            if (!_playerNear) return;
            DialogueRunner runner = _dialogue;
            bool dialogueOpen = runner != null && runner.IsOpen;
            CharacterWalkAnimator anim = ResolveAnimator();
            bool playing = anim != null && anim.IsPlayingGesture;
            if (!NpcPresenceRules.ShouldGreet(wasNear, dialogueOpen, playing, distSq, now - _lastGreetAt)) return;
            if (anim == null) return;
            anim.PlayGesture(NpcPresenceRules.GreetGestureKind);
            _lastGreetAt = now;
        }

        private bool IsShopkeeperPreset
        {
            get { return NpcPresenceRules.IsShopkeeperPreset(preset == NpcCharacterPreset.Shopkeeper, useCustomRecipe, UseCustomModel); }
        }

        // --- shop sale broadcast (SalePoint.Sold is an instance event: one static hook per active SalePoint)

        private static void RefreshSaleHooks(float now)
        {
            if (ActivePresenters.Count == 0) return;
            if (Time.frameCount == _lastSaleScanFrame) return;
            _lastSaleScanFrame = Time.frameCount;
            if (now < _nextSaleScanAt) return;
            _nextSaleScanAt = now + NpcPresenceRules.RetrySeconds;

            for (int i = SalePointHooks.Count - 1; i >= 0; i--)
            {
                if (SalePointHooks[i] != null) continue;
                SalePointHooks.RemoveAt(i);
                SalePointHandlers.RemoveAt(i);
            }
            SalePoint[] found = FindObjectsByType<SalePoint>(FindObjectsInactive.Exclude);
            for (int i = 0; i < found.Length; i++)
            {
                SalePoint sp = found[i];
                if (sp == null || SalePointHooks.Contains(sp)) continue;
                SalePoint captured = sp;
                Action<SaleResult> handler = delegate(SaleResult result) { HandleSale(captured, result); };
                SalePointHooks.Add(captured);
                SalePointHandlers.Add(handler);
                captured.Sold += handler;
            }
        }

        private static void UnhookAllSalePoints()
        {
            for (int i = 0; i < SalePointHooks.Count; i++)
            {
                SalePoint sp = SalePointHooks[i];
                if (sp != null) sp.Sold -= SalePointHandlers[i];
            }
            SalePointHooks.Clear();
            SalePointHandlers.Clear();
            _nextSaleScanAt = 0f;
            _lastSaleScanFrame = -1;
        }

        /// <summary>
        /// A sale completed at <paramref name="point"/>: the best presenter within 8 m of the
        /// serve position (Shopkeeper preset first inside the range, else the nearest) plays its
        /// "sale" gesture once. Event-driven - never called from Update.
        /// </summary>
        private static void HandleSale(SalePoint point, SaleResult result)
        {
            if (result != null && !result.success) return;
            if (ActivePresenters.Count == 0) return;
            Vector3 at = point != null ? point.ServePosition : Vector3.zero;
            NpcCharacterPresenter best = null;
            bool bestShop = false;
            float bestSq = 0f;
            for (int i = ActivePresenters.Count - 1; i >= 0; i--)
            {
                NpcCharacterPresenter candidate = ActivePresenters[i];
                if (candidate == null)
                {
                    ActivePresenters.RemoveAt(i);
                    continue;
                }
                if (!candidate.isActiveAndEnabled) continue;
                Vector3 cp = candidate.transform.position;
                float sq = NpcPresenceRules.PlanarDistanceSqr(cp.x, cp.z, at.x, at.z);
                bool shop = candidate.IsShopkeeperPreset;
                if (NpcPresenceRules.IsBetterSaleTarget(shop, sq, best != null, bestShop, bestSq))
                {
                    best = candidate;
                    bestShop = shop;
                    bestSq = sq;
                }
            }
            if (best != null)
            {
                CharacterWalkAnimator anim = best.ResolveAnimator();
                if (anim != null) anim.PlayGesture(NpcPresenceRules.SaleGestureKind);
            }
        }

        /// <summary>Builds the body once (idempotent). Returns the ProceduralCharacter or null.</summary>
        public ProceduralCharacter EnsureCharacter()
        {
            if (_character != null) return _character;

            ProceduralCharacter onRoot = GetComponent<ProceduralCharacter>();
            if (onRoot != null)
            {
                if (!onRoot.IsBuilt) onRoot.Init(BuildRecipe(), false);
                else if (useCustomRecipe || UseCustomModel) onRoot.Rebuild(BuildRecipe()); // custom name/recipe wins over the root's own default build (Awake order is not guaranteed)
                _character = onRoot;
                return _character;
            }

            float yaw = transform.eulerAngles.y + yawOffsetDegrees;
            GameObject body;
            if (UseCustomModel || useCustomRecipe)
            {
                // fixed model (NPC bond) / named recruit / seeded NPC: CharacterAssembler.Spawn -> ProceduralCharacter.Build attaches the nameplate
                CharacterRecipe recipe = BuildRecipe();
                body = recipe != null ? CharacterAssembler.Spawn(recipe, transform, transform.position, yaw) : null;
            }
            else
            {
                body = SpawnPresetBody(preset, transform, transform.position, yaw);
            }
            if (body == null) return null;
            _character = body.GetComponent<ProceduralCharacter>();
            return _character;
        }

        /// <summary>Programmatic preset assignment (runtime-placed NPCs / tests); call while inactive or before EnsureCharacter. Switches back to preset mode.</summary>
        public void Configure(NpcCharacterPreset which, float yawOffset = 0f)
        {
            preset = which;
            yawOffsetDegrees = yawOffset;
            useCustomRecipe = false;
            customModelKey = string.Empty; // preset mode wins over an earlier fixed-model assignment
        }

        /// <summary>
        /// Programmatic custom-recipe assignment: switches the presenter to custom mode (seeded model,
        /// custom nameplate, optional height in metres clamped 1.50-1.95, optional extra yaw). Call while
        /// the GameObject is inactive or before the first EnsureCharacter — an already-built character is
        /// not replaced.
        /// </summary>
        public void ConfigureCustom(CharacterArchetype customArchetype, int seed, string displayName, float height = 0f, float yawOffset = 0f)
        {
            useCustomRecipe = true;
            customModelKey = string.Empty; // seeded custom-recipe mode wins over an earlier fixed-model assignment
            this.customArchetype = customArchetype;
            customSeed = seed;
            customDisplayName = displayName ?? string.Empty;
            customHeight = height;
            yawOffsetDegrees = yawOffset;
        }

        /// <summary>
        /// Programmatic fixed-model assignment (NPC bonds / characters with an imported Char_* model):
        /// sets customModelKey — a non-blank key switches the presenter to fixed-model mode (the body is
        /// Resources/Characters/&lt;modelKey&gt; with the nameplate = displayName and the optional height in
        /// metres clamped 1.50-1.95 for the capsule / HeadAnchor; 0 keeps the 1.76 m default sizing) —
        /// plus optional extra yaw. A blank modelKey clears fixed-model mode (falls back to the preset /
        /// custom recipe fields as they are). Returns true when the key is non-blank AND the model is
        /// imported (CharacterModelLibrary.Load != null); a missing model still builds through the
        /// fixed-model path but falls back to the procedural Customer body. Call while the GameObject
        /// is inactive or before the first EnsureCharacter — an already-built character is not replaced.
        /// </summary>
        public bool ConfigureCustomModel(string modelKey, string displayName, float height = 0f, float yawOffset = 0f)
        {
            string key = modelKey != null ? modelKey.Trim() : string.Empty;
            customModelKey = key;
            customDisplayName = displayName ?? string.Empty;
            customHeight = height;
            yawOffsetDegrees = yawOffset;
            if (key.Length == 0) return false;
            return CharacterModelLibrary.Load(key) != null;
        }
    }
}
