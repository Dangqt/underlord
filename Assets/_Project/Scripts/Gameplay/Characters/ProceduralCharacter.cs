using UnityEngine;
using Underlord.Gameplay.Characters.Nameplates;

namespace Underlord.Gameplay.Characters
{
    /// <summary>
    /// MonoBehaviour on the character root: holds the CharacterRecipe and builds the low-poly body
    /// at runtime — from the Blender-authored model in Resources/Characters when one exists for the
    /// recipe's key (T-054), otherwise from the procedural modular-kit mesh (the fallback).
    /// Presentation only — no gameplay state, never touches WorldState / GameManager.
    ///
    /// Hierarchy (root = feet on y = 0, front = +Z) — model path (UsesModel == true):
    ///   root  "Character_..."  ProceduralCharacter, CapsuleCollider, [Nameplate]
    ///     |- "Model"          empty wrapper: localPosition 0, identity rotation, uniform scale
    ///     |   |               recipe.Height / CharacterModelLibrary.DefaultHeight(ModelKey)
    ///     |   `- "&lt;Key&gt;"      instantiated FBX root (Body mesh renderer, origin at the feet)
    ///     |       |- "Head"   head/hair/hat/glasses renderer (neck pivot: scale this transform
    ///     |       |   |       for CustomerEffects "Big Head" — it grows from the neck)
    ///     |       |   `- "DetailOverlayHead"  optional head-detail overlay mesh (beanie, earrings; follows Big Head)
    ///     |       `- "DetailOverlay"          optional body-detail overlay mesh (recipe.Details; see CharacterDetailOverlay)
    ///     |- "HeadAnchor"     empty transform at (0, Height + 0.17, 0): nameplate billboard anchor
    ///     `- "Nameplate"      added by Lux's NameplateAttacher for non-player characters
    ///
    /// Hierarchy — procedural fallback path (UsesModel == false; no model loaded for the key):
    ///   root  "Character_..."  MeshFilter + MeshRenderer = BODY mesh (one submesh + shared material
    ///     |                   per used kit colour)
    ///     |- "Head"           MeshFilter + MeshRenderer = HEAD mesh at (0, 1.68 * HeightScale, 0)
    ///     |- "HeadAnchor"     at (0, Height + 0.17, 0)
    ///     `- "Nameplate"      non-player only
    ///
    /// Model path details: the FBX root is instantiated under "Model" with its imported local
    /// transform left as the importer produced it; Renderers = the model's renderers with the Body
    /// (renderer on the FBX root) first, then the Head and any other child renderers. The 8 palette
    /// roles (skin, hair, top, topAccent, apron, bottom, shoes, accessory) are painted from
    /// Recipe.Palette via MaterialPropertyBlock on the imported shared materials (no instances);
    /// every other role keeps its baked material colour (see CharacterModelLibrary).
    /// Models with split limb meshes (LegL/LegR/ArmL/ArmR under the Model child — Darlene, CustomerA,
    /// CustomerB, Cop) also get a CharacterWalkAnimator on the root, configured with the Model
    /// wrapper; models without limbs (Player, Randy, Shopkeeper) and the procedural fallback never do.
    ///
    /// Setup paths:
    ///   - runtime: CharacterAssembler.Spawn / SpawnPlayer / SpawnCustomer / SpawnCop, or call
    ///     Init(recipe, isPlayer) right after AddComponent.
    ///   - prefab / scene: set the inspector fields (archetype, seed, isPlayer); Awake builds the
    ///     recipe from CharacterRecipeGenerator.ForArchetype(archetype, seed).
    ///
    /// Nameplate: when !IsPlayer, the first Build attaches one via
    /// NameplateAttacher.Attach(gameObject, DisplayName, HeadAnchor); every later Build / Rebuild
    /// refreshes that same CharacterNameplate's text with SetText(DisplayName) — never a second
    /// nameplate, never one for the player's own body.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ProceduralCharacter : MonoBehaviour
    {
        public const string HeadObjectName = "Head";
        public const string HeadAnchorObjectName = "HeadAnchor";
        public const string ModelObjectName = CharacterModelLibrary.ModelObjectName;

        /// <summary>Head anchor height above the character's nominal height (metres).</summary>
        public const float HeadAnchorOffset = 0.17f;

        [Header("Built from the inspector when no runtime recipe is assigned")]
        [SerializeField] private CharacterArchetype archetype = CharacterArchetype.Customer;
        [SerializeField] private int seed = 0;
        [SerializeField] private bool isPlayer = false;

        private static readonly int[] EmptyTriangles = new int[0];

        private CharacterRecipe _recipe;
        private bool _built;
        private bool _isPlayer;
        private CharacterNameplate _nameplate;

        // model path
        private GameObject _modelObject;      // wrapper child "Model" (scaled); its child is the FBX root "<Key>"
        private string _modelKey;
        private bool _usesModel;
        private Vector3 _headBaseScale = Vector3.one;
        // detail overlay (model path): runtime meshes of the "DetailOverlay" / "DetailOverlayHead" children
        private Mesh _detailBodyMesh;
        private Mesh _detailHeadMesh;

        // alive-NPC animator (walk / idle breathing / look-at / gestures): see CharacterWalkAnimator
        private CharacterWalkAnimator _walkAnimator;
        private bool _animatorEnsured;

        // procedural fallback path
        private GameObject _headObject;
        private Transform _headTransform;
        private Transform _headAnchor;
        private MeshFilter _bodyFilter;
        private MeshFilter _headFilter;
        private MeshRenderer _bodyRenderer;
        private MeshRenderer _headRenderer;
        private Mesh _bodyMesh;
        private Mesh _headMesh;
        private Renderer[] _renderers = new Renderer[0];

        /// <summary>The recipe this character was built from (null before Init / Awake).</summary>
        public CharacterRecipe Recipe { get { return _recipe; } }

        /// <summary>Display name for the nameplate (blank names resolve to the role fallback: "Regular", "Night cop", ...).</summary>
        public string DisplayName
        {
            get
            {
                if (_recipe != null) return CharacterNames.Resolve(_recipe.DisplayName, _recipe.Archetype);
                return CharacterNames.Fallback(archetype);
            }
        }

        public CharacterArchetype Archetype { get { return _recipe != null ? _recipe.Archetype : archetype; } }

        /// <summary>True for the playable body (no nameplate is attached).</summary>
        public bool IsPlayer { get { return _isPlayer; } }

        /// <summary>Anchor above the head: local (0, Height + 0.17, 0) on the root. Nameplates billboard from here.</summary>
        public Transform HeadAnchor { get { return _headAnchor; } }

        /// <summary>The head transform (neck pivot): the model's "Head" child or the fallback "Head" mesh. CustomerEffects scales this for Big Head.</summary>
        public Transform HeadTransform { get { return _headTransform; } }

        /// <summary>Renderers of this character. Model path: the model's renderers (Body on the FBX root first, then the child meshes: Head, and LegL/LegR/ArmL/ArmR where the model has split limbs). Fallback: [0] body, [1] head. (CustomerEffects Neon Glow target.)</summary>
        public Renderer[] Renderers { get { return _renderers; } }

        /// <summary>Final character height in metres (1.98 * HeightScale == heightMeters; head top; hats add above). Collider height.</summary>
        public float Height { get { return _recipe != null ? _recipe.Height : CharacterRecipe.ReferenceHeight; } }

        /// <summary>True when the last Build used the imported Blender model (CharacterModelLibrary).</summary>
        public bool UsesModel { get { return _usesModel; } }

        /// <summary>Model key for the current recipe (Player, Darlene, Randy, Shopkeeper, Cop, CustomerA, CustomerB); null before the first build.</summary>
        public string ModelKey { get { return _modelKey; } }

        public bool IsBuilt { get { return _built; } }

        private void Awake()
        {
            if (_built) return;
            if (_recipe == null)
            {
                Init(CharacterRecipeGenerator.ForArchetype(archetype, seed), isPlayer);
            }
            else
            {
                Build();
            }
        }

        /// <summary>
        /// Runtime setup: assigns the recipe and builds immediately. The player flag is implied for
        /// CharacterArchetype.Player. Safe to call on an inactive GameObject (CharacterAssembler does).
        /// </summary>
        public void Init(CharacterRecipe recipe, bool playerFlag)
        {
            if (recipe == null) return;
            _recipe = recipe;
            _isPlayer = playerFlag || recipe.Archetype == CharacterArchetype.Player;
            Build();
        }

        /// <summary>
        /// Rebuilds the body (model or fallback), head anchor, collider size and the nameplate text
        /// from a new recipe on the same GameObject (the existing nameplate is re-labelled, not
        /// duplicated; the model is re-instantiated from the prefab so a running Big Head scale is
        /// dropped).
        /// </summary>
        public void Rebuild(CharacterRecipe recipe)
        {
            if (recipe == null) return;
            _recipe = recipe;
            _isPlayer = _isPlayer || recipe.Archetype == CharacterArchetype.Player;
            Build();
        }

        /// <summary>Builds (or rebuilds) the model / fallback meshes, head anchor, collider and nameplate.</summary>
        public void Build()
        {
            if (_recipe == null) return;

            float h = _recipe.HeightScale > 0f ? _recipe.HeightScale : 1f;
            float height = CharacterRecipe.ReferenceHeight * h; // == heightMeters (catalogue skeleton: 1.98 m * HeightScale)

            string key = CharacterModelLibrary.ModelKeyFor(_recipe);
            _modelKey = key;
            if (!TryBuildModel(key, height))
            {
                BuildProceduralFallback(height);
                // Fallback meshes have no limbs: a walk animator left over from a model build is re-bound to
                // the fallback Head only (no Model wrapper -> only the head animates); a player body gets none.
                CharacterWalkAnimator walk = GetComponent<CharacterWalkAnimator>();
                if (walk != null)
                {
                    if (_isPlayer) DestroySafe(walk);
                    else ConfigureAnimator(walk);
                }
            }
            _animatorEnsured = _isPlayer || GetComponent<CharacterWalkAnimator>() != null;

            // --- child "HeadAnchor" above the head ---
            if (_headAnchor == null)
            {
                Transform existingAnchor = transform.Find(HeadAnchorObjectName);
                if (existingAnchor != null)
                {
                    _headAnchor = existingAnchor;
                }
                else
                {
                    GameObject anchorObject = new GameObject(HeadAnchorObjectName);
                    _headAnchor = anchorObject.transform;
                    _headAnchor.SetParent(transform, false);
                }
            }
            _headAnchor.localPosition = new Vector3(0f, height + HeadAnchorOffset, 0f);
            _headAnchor.localRotation = Quaternion.identity;
            _headAnchor.localScale = Vector3.one;

            // --- collider sized to the character (no-op when the assembler has not added one) ---
            CapsuleCollider collider = GetComponent<CapsuleCollider>();
            if (collider != null)
            {
                collider.height = height;
                collider.radius = CharacterAssembler.ColliderRadius;
                collider.center = new Vector3(0f, height * 0.5f, 0f);
            }

            _built = true;

            // --- nameplate: created once for non-player characters, text refreshed on every rebuild ---
            if (!_isPlayer)
            {
                if (_nameplate == null) _nameplate = GetComponentInChildren<CharacterNameplate>(true);
                if (_nameplate == null)
                {
                    // first build: NameplateAttacher creates the "Nameplate" child, binds the name and returns it
                    _nameplate = NameplateAttacher.Attach(gameObject, DisplayName, _headAnchor);
                }
                else
                {
                    // rebuild / re-label: same nameplate, new text (Lux's SetText is a no-op when unchanged)
                    _nameplate.SetText(DisplayName);
                }
            }
        }

        private void OnDestroy()
        {
            // Play mode: destroy the runtime-built Model child and the fallback meshes we created.
            // Edit mode (tests): the children/meshes go away with the GameObject itself.
            if (Application.isPlaying)
            {
                DestroyModel();
                if (_headObject != null) Destroy(_headObject);
                if (_bodyMesh != null) Destroy(_bodyMesh);
                if (_headMesh != null) Destroy(_headMesh);
            }
            _modelObject = null;
            _usesModel = false;
            _headBaseScale = Vector3.one;
            _detailBodyMesh = null;
            _detailHeadMesh = null;
            _walkAnimator = null;
            _animatorEnsured = false;
            _headObject = null;
            _headTransform = null;
            _headAnchor = null;
            _bodyFilter = null;
            _headFilter = null;
            _bodyRenderer = null;
            _headRenderer = null;
            _bodyMesh = null;
            _headMesh = null;
            _renderers = new Renderer[0];
            _nameplate = null;
            _built = false;
        }

        // ------------------------------------------------------------------ model path (Blender FBX)

        /// <summary>
        /// Builds the character from the imported model for <paramref name="key"/>. Returns false
        /// (and leaves the hierarchy without a model) when no model is loaded for the key or it has
        /// no renderers — the caller then builds the procedural fallback.
        /// </summary>
        private bool TryBuildModel(string key, float height)
        {
            GameObject prefab = CharacterModelLibrary.Load(key);
            if (prefab == null)
            {
                NoteMissingModel(key);
                return false;
            }

            // drop whatever the previous build made (model or fallback)
            DestroyModel();
            DestroyProceduralParts();

            GameObject wrapper = new GameObject(ModelObjectName);
            Transform modelTransform = wrapper.transform;
            modelTransform.SetParent(transform, false);
            modelTransform.localPosition = Vector3.zero;
            modelTransform.localRotation = Quaternion.identity;
            float natural = CharacterModelLibrary.DefaultHeight(key);
            float scale = natural > 0f ? height / natural : 1f;
            modelTransform.localScale = new Vector3(scale, scale, scale);
            _modelObject = wrapper;

            GameObject instance = Instantiate(prefab, modelTransform, false);
            if (instance == null)
            {
                NoteMissingModel(key);
                DestroyModel();
                return false;
            }
            instance.name = key; // drop the "(Clone)" suffix; keep the imported root transform as-is

            Renderer[] renderers = CharacterModelLibrary.CollectRenderers(instance);
            if (renderers.Length == 0)
            {
                NoteMissingModel(key);
                DestroyModel();
                return false;
            }

            _headTransform = CharacterModelLibrary.FindDescendant(instance.transform, HeadObjectName);
            if (_headTransform != null)
            {
                // big-head contract: remember the base scale, start from it, grow from the neck
                _headBaseScale = _headTransform.localScale;
                _headTransform.localScale = _headBaseScale;
            }
            else if (CharacterModelLibrary.NoteHeadless(key))
            {
                Debug.LogWarning("[CharacterModelLibrary] imported model '" + key + "' has no '" + HeadObjectName + "' child — Big Head will be skipped for it");
            }

            _renderers = renderers;
            CharacterModelLibrary.Paint(_renderers, _recipe.Palette);
            _usesModel = true;

            // visual-detail overlay (docs/art/characters/details.md): when the recipe lists Details, the same
            // detail primitives as the procedural kit are emitted for this model's proportions as two extra
            // child meshes (body props under the FBX root, head props under its neck-pivot "Head" child).
            // Empty Details (or nothing applicable) -> no overlay; the model's own renderers are untouched.
            BuildDetailOverlay(instance, natural);

            // walk cycle (T-077): only models with split limb meshes (LegL/LegR/ArmL/ArmR) get the
            // animator; a previous model with limbs rebuilt to one without is cleared via Configure(null)
            CharacterWalkAnimator walk = GetComponent<CharacterWalkAnimator>();
            if (walk == null && !_isPlayer && CharacterWalkAnimator.HasLimbChildren(modelTransform))
            {
                walk = gameObject.AddComponent<CharacterWalkAnimator>();
            }
            if (walk != null)
            {
                if (_isPlayer) DestroySafe(walk);
                else ConfigureAnimator(walk);
            }
            return true;
        }

        // ------------------------------------------------------------------ alive-NPC animator

        /// <summary>
        /// The walk / idle / look-at / gesture animator of this character. Limb models get it at build time
        /// (<see cref="CharacterWalkAnimator"/>); other non-player characters (static FBX like Randy /
        /// Shopkeeper / the Char_* bonds and the procedural fallback) get it lazily on the first LateUpdate or
        /// on the first access to this property. The playable body (IsPlayer) never has one: always null.
        /// </summary>
        public CharacterWalkAnimator WalkAnimator { get { return EnsureWalkAnimator(); } }

        /// <summary>True when a CharacterWalkAnimator is currently attached (limb models at build time; others after the first LateUpdate / EnsureWalkAnimator).</summary>
        public bool HasWalkAnimator { get { return GetComponent<CharacterWalkAnimator>() != null; } }

        /// <summary>
        /// Returns the animator, adding and configuring one when missing. Null for the playable body or
        /// before the character is built (no recipe). Idempotent.
        /// </summary>
        public CharacterWalkAnimator EnsureWalkAnimator()
        {
            if (_isPlayer || _recipe == null) return null;
            CharacterWalkAnimator walk = _walkAnimator != null ? _walkAnimator : GetComponent<CharacterWalkAnimator>();
            if (walk == null)
            {
                walk = gameObject.AddComponent<CharacterWalkAnimator>();
                ConfigureAnimator(walk);
            }
            else if (!walk.IsConfigured)
            {
                ConfigureAnimator(walk);
            }
            _walkAnimator = walk;
            _animatorEnsured = true;
            return walk;
        }

        /// <summary>Binds the animator to the current build (Model wrapper + Head on the model path, Head only on the fallback) with this character's deterministic idle phase.</summary>
        private void ConfigureAnimator(CharacterWalkAnimator walk)
        {
            if (walk == null || _recipe == null) return;
            float phase = CharacterAnimRules.PhaseFor(_recipe.Seed, (int)_recipe.Archetype, _recipe.DisplayName);
            Transform modelRoot = _usesModel && _modelObject != null ? _modelObject.transform : null;
            walk.Configure(modelRoot, _headTransform, phase);
            _walkAnimator = walk;
        }

        /// <summary>Makes this character look toward <paramref name="target"/> (see CharacterWalkAnimator.SetLookAtTarget). No-op on the playable body / unbuilt character.</summary>
        public void SetLookAtTarget(Transform target, float weight = 1f)
        {
            CharacterWalkAnimator walk = EnsureWalkAnimator();
            if (walk != null) walk.SetLookAtTarget(target, weight);
        }

        /// <summary>Stops the look-at (see CharacterWalkAnimator.ClearLookAtTarget). No-op on the playable body.</summary>
        public void ClearLookAtTarget()
        {
            if (_walkAnimator != null) _walkAnimator.ClearLookAtTarget();
            else
            {
                CharacterWalkAnimator walk = GetComponent<CharacterWalkAnimator>();
                if (walk != null) walk.ClearLookAtTarget();
            }
        }

        /// <summary>Plays a gesture once: "sale", "talk", "nod" or "wave" (see CharacterWalkAnimator.PlayGesture). False when ignored / on the playable body.</summary>
        public bool PlayGesture(string kind)
        {
            CharacterWalkAnimator walk = EnsureWalkAnimator();
            return walk != null && walk.PlayGesture(kind);
        }

        /// <summary>Plays / holds a gesture for <paramref name="holdSeconds"/> seconds (see CharacterWalkAnimator.PlayGesture). False when ignored / on the playable body.</summary>
        public bool PlayGesture(string kind, float holdSeconds)
        {
            CharacterWalkAnimator walk = EnsureWalkAnimator();
            return walk != null && walk.PlayGesture(kind, holdSeconds);
        }

        /// <summary>True while a gesture is playing (false when no animator is attached).</summary>
        public bool IsPlayingGesture
        {
            get
            {
                CharacterWalkAnimator walk = _walkAnimator != null ? _walkAnimator : GetComponent<CharacterWalkAnimator>();
                return walk != null && walk.IsPlayingGesture;
            }
        }

        /// <summary>Name of the gesture being played ("sale" / "talk" / "nod" / "wave"); empty when none.</summary>
        public string CurrentGesture
        {
            get
            {
                CharacterWalkAnimator walk = _walkAnimator != null ? _walkAnimator : GetComponent<CharacterWalkAnimator>();
                return walk != null ? walk.CurrentGesture : string.Empty;
            }
        }

        /// <summary>
        /// Lazily brings up the animator for non-player characters that have no limb meshes (static FBX
        /// models, the procedural fallback) so they breathe, look and gesture too. Limb characters already
        /// carry a CharacterWalkAnimator from Build (this returns immediately); the player body never gets one.
        /// </summary>
        private void LateUpdate()
        {
            if (_animatorEnsured || _isPlayer || _recipe == null) return;
            _animatorEnsured = true;
            EnsureWalkAnimator();
        }

        // ------------------------------------------------------------------ detail overlay (model path)

        /// <summary>
        /// Builds the visual-detail overlay for the instantiated model <paramref name="instance"/> (child of the
        /// scaled "Model" wrapper). <paramref name="natural"/> is the model's authored height (0 for keys with no
        /// table entry): the FBX local space is authored x natural/1.80, so the overlay uses the same factor and
        /// inherits the wrapper's uniform recipe.Height / natural scale. Body details become the child
        /// "DetailOverlay" of the FBX root (local zero); head details (beanie, earrings) become "DetailOverlayHead"
        /// under the "Head" child (local zero — scales with Big Head), or fold into the body mesh at the authored
        /// neck pivot when the model has no Head child. Materials: the shared palette materials from
        /// CharacterMaterials (KitColors.Hex per submesh), layer = the character root's layer, shadows on.
        /// No colliders, no components on the root, no per-frame work; the GameObjects and meshes are destroyed
        /// with the model (DestroyModel / OnDestroy).
        /// </summary>
        private void BuildDetailOverlay(GameObject instance, float natural)
        {
            if (instance == null || _recipe == null) return;
            if (!CharacterDetailOverlay.HasOverlay(_recipe, _modelKey)) return;

            float modelScale = natural > 0f ? natural / CharacterDetailOverlay.ModelReferenceHeight : 1f;
            bool headUnderHeadChild = _headTransform != null;
            DetailOverlayMeshes meshes = CharacterDetailOverlay.Build(_recipe, _modelKey, modelScale, headUnderHeadChild);
            if (meshes.Body.TriangleCount > 0)
            {
                _detailBodyMesh = AttachDetailMesh(instance.transform, CharacterDetailOverlay.BodyObjectName, meshes.Body, ref _detailBodyMesh);
            }
            if (headUnderHeadChild && meshes.Head.TriangleCount > 0)
            {
                _detailHeadMesh = AttachDetailMesh(_headTransform, CharacterDetailOverlay.HeadObjectName, meshes.Head, ref _detailHeadMesh);
            }
        }

        private Mesh AttachDetailMesh(Transform parent, string objectName, MeshData data, ref Mesh slot)
        {
            if (parent == null) return slot;
            GameObject go = new GameObject(objectName);
            go.layer = gameObject.layer;
            Transform t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one;

            MeshFilter filter = go.AddComponent<MeshFilter>();
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            Mesh mesh = new Mesh();
            mesh.name = "Character" + objectName + "_" + _modelKey + "_" + name;
            ApplyMesh(mesh, data);
            filter.sharedMesh = mesh;

            KitColor[] colors = data.SubMeshColors ?? new KitColor[0];
            Material[] materials = new Material[colors.Length];
            CharacterPalette palette = _recipe.Palette;
            for (int i = 0; i < materials.Length; i++) materials[i] = CharacterMaterials.Get(KitColors.Hex(colors[i], palette));
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            if (slot != null) DestroySafe(slot);
            return mesh;
        }

        private void DestroyDetailOverlay()
        {
            if (_detailBodyMesh != null) DestroySafe(_detailBodyMesh);
            if (_detailHeadMesh != null) DestroySafe(_detailHeadMesh);
            _detailBodyMesh = null;
            _detailHeadMesh = null;
        }

        private void NoteMissingModel(string key)
        {
            if (CharacterModelLibrary.NoteMissing(key))
            {
                Debug.Log("[CharacterModelLibrary] no imported Blender model for '" + key + "' — using procedural mesh");
            }
        }

        private void DestroyModel()
        {
            if (_modelObject != null) DestroySafe(_modelObject);
            DestroyDetailOverlay();
            _modelObject = null;
            _usesModel = false;
            _headBaseScale = Vector3.one;
        }

        // ------------------------------------------------------------------ procedural fallback path

        /// <summary>
        /// The original modular-kit build (CharacterMeshBuilder -> Mesh on the root + "Head" child).
        /// Used when no imported model is available for the recipe's key, so the kit stays a working
        /// fallback (and the offline tools/tests keep exercising it).
        /// </summary>
        private void BuildProceduralFallback(float height)
        {
            DestroyModel();

            float h = _recipe.HeightScale > 0f ? _recipe.HeightScale : 1f;

            MeshData bodyData = CharacterMeshBuilder.BuildBody(_recipe);
            MeshData headData = CharacterMeshBuilder.BuildHead(_recipe);

            // one shared material per submesh: body and head are built with the same kit-colour order
            KitColor[] subMeshColors = bodyData.SubMeshColors ?? new KitColor[0];
            Material[] materials = new Material[subMeshColors.Length];
            CharacterPalette palette = _recipe.Palette;
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i] = CharacterMaterials.Get(KitColors.Hex(subMeshColors[i], palette));
            }

            // --- root = body mesh ---
            _bodyFilter = GetComponent<MeshFilter>();
            if (_bodyFilter == null) _bodyFilter = gameObject.AddComponent<MeshFilter>();
            _bodyRenderer = GetComponent<MeshRenderer>();
            if (_bodyRenderer == null) _bodyRenderer = gameObject.AddComponent<MeshRenderer>();
            if (_bodyMesh == null)
            {
                _bodyMesh = new Mesh();
                _bodyMesh.name = "CharacterBody_" + name;
            }
            ApplyMesh(_bodyMesh, bodyData);
            _bodyFilter.sharedMesh = _bodyMesh;
            _bodyRenderer.sharedMaterials = materials;

            // --- child "Head" = head mesh around the neck pivot ---
            if (_headObject == null)
            {
                Transform existing = transform.Find(HeadObjectName);
                if (existing != null)
                {
                    _headObject = existing.gameObject;
                }
                else
                {
                    _headObject = new GameObject(HeadObjectName);
                    _headObject.transform.SetParent(transform, false);
                }
            }
            _headTransform = _headObject.transform;
            _headTransform.localPosition = new Vector3(0f, CharacterKit.HeadPivotY * h, 0f);
            _headTransform.localRotation = Quaternion.identity;
            _headTransform.localScale = Vector3.one;

            _headFilter = _headObject.GetComponent<MeshFilter>();
            if (_headFilter == null) _headFilter = _headObject.AddComponent<MeshFilter>();
            _headRenderer = _headObject.GetComponent<MeshRenderer>();
            if (_headRenderer == null) _headRenderer = _headObject.AddComponent<MeshRenderer>();
            if (_headMesh == null)
            {
                _headMesh = new Mesh();
                _headMesh.name = "CharacterHead_" + name;
            }
            ApplyMesh(_headMesh, headData);
            _headFilter.sharedMesh = _headMesh;
            _headRenderer.sharedMaterials = materials;

            _renderers = new Renderer[] { _bodyRenderer, _headRenderer };
            _usesModel = false;
        }

        /// <summary>Removes the procedural fallback components (root body mesh + "Head" child) when switching to a model.</summary>
        private void DestroyProceduralParts()
        {
            Transform leftoverHead = transform.Find(HeadObjectName);
            if (leftoverHead != null) DestroySafe(leftoverHead.gameObject);

            MeshFilter filter = GetComponent<MeshFilter>();
            if (filter != null) DestroySafe(filter);
            MeshRenderer renderer = GetComponent<MeshRenderer>();
            if (renderer != null) DestroySafe(renderer);

            if (_bodyMesh != null) DestroySafe(_bodyMesh);
            if (_headMesh != null) DestroySafe(_headMesh);

            _bodyFilter = null;
            _headFilter = null;
            _bodyRenderer = null;
            _headRenderer = null;
            _bodyMesh = null;
            _headMesh = null;
            _headObject = null;
            _headTransform = null;
        }

        private static void DestroySafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private static void ApplyMesh(Mesh mesh, MeshData data)
        {
            mesh.Clear();
            mesh.SetVertices(data.Vertices);
            mesh.SetNormals(data.Normals);
            mesh.SetUVs(0, data.UVs);
            mesh.subMeshCount = data.SubMeshCounts.Length;

            int start = 0;
            for (int slot = 0; slot < data.SubMeshCounts.Length; slot++)
            {
                int count = data.SubMeshCounts[slot];
                if (count > 0)
                {
                    int[] slice = new int[count];
                    System.Array.Copy(data.Triangles, start, slice, 0, count);
                    mesh.SetTriangles(slice, slot);
                }
                else
                {
                    mesh.SetTriangles(EmptyTriangles, slot);
                }
                start += count;
            }
            mesh.RecalculateBounds();
        }
    }
}
