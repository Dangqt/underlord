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
    ///   model is static (root Body + Head, 2 renderers — no walk animator) and its colours are baked
    ///   in the FBX (nothing to paint); DefaultHeight("Char_*") is 0 so it renders at scale 1 (its
    ///   authored height). A key with no imported model falls back to the procedural Customer body
    ///   (same as every other missing model). Programmatic: ConfigureCustomModel(...).
    ///   Precedence: customModelKey > useCustomRecipe > preset.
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

        private ProceduralCharacter _character;
        private NpcBrain _brain;
        private bool _brainResolved;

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

        /// <summary>
        /// Standing presence for dialogue NPCs without a brain (Randy, Shopkeeper, Rosa, the
        /// recruits): turn the root smoothly toward a nearby player (shortest arc at
        /// faceTurnSpeedDeg, yaw only). Cheap: one cached brain check, one planar distance test.
        /// The presenter never moves the root; a brain on the same object (Darlene) owns facing.
        /// </summary>
        private void Update()
        {
            if (!facePlayerInRange) return;
            if (!_brainResolved)
            {
                _brainResolved = true;
                _brain = GetComponent<NpcBrain>();
            }
            if (_brain != null) return;
            Transform player = NpcPlayerProbe.Player;
            if (player == null) return;
            float dx = player.position.x - transform.position.x;
            float dz = player.position.z - transform.position.z;
            float sqr = dx * dx + dz * dz;
            if (sqr > facePlayerRange * facePlayerRange || sqr < 0.0001f) return;
            float target = NpcMovementRules.YawToward(0f, 0f, dx, dz);
            float next = NpcMovementRules.TurnStep(transform.eulerAngles.y, target, faceTurnSpeedDeg, Time.deltaTime);
            transform.rotation = Quaternion.Euler(0f, next, 0f);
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
