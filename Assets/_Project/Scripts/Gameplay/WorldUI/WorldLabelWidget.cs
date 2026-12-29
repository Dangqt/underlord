using System;
using Underlord.Core;
using Underlord.Gameplay.Characters;
using Underlord.Gameplay.Characters.Nameplates;
using UnityEngine;
using UnityEngine.Rendering;

namespace Underlord.Gameplay.WorldUI
{
    /// <summary>
    /// One floating world label (T-061, docs/narrative/world-labels-spec.md): a bold cream title, an optional
    /// muted subtitle and an "[E] ..." interact pill, all built in code with legacy TextMesh + one 9-slice
    /// quad (no prefabs, no TextMeshPro). Lives as the child "WorldLabel" of its label root; the director
    /// creates one per root, but it can also be added by hand and bound with <see cref="Attach"/>.
    ///
    /// Hierarchy (built once, lazily):
    ///     WorldLabel (this component)
    ///       Billboard                 yaw/pitch billboards toward the viewer, world scale 1
    ///         Pill                    rounded-rect quad, URP Unlit transparent material (idle/focused textures)
    ///         Title                   TextMesh, bold, cream #F1ECE0
    ///         TitleOutline            TextMesh, dark #0F1016 copy behind Title
    ///         Subtitle                TextMesh, bold, muted #BEC8D8, 0.65x title size
    ///         SubtitleOutline         TextMesh, dark copy behind Subtitle
    ///         Prompt                  TextMesh, bold, cream idle / amber #F2B84B focused ("[E] Talk to Darlene")
    ///         PromptOutline           TextMesh, dark copy behind Prompt
    ///         AltHint                 TextMesh, optional small line under the pill (IInteractAltHint.AltHintLine), 0.55x title size, muted #BEC8D8 idle / amber #F2B84B focused
    ///         AltHintOutline          TextMesh, dark copy behind AltHint
    ///
    /// Rules (all numbers in <see cref="WorldLabelStyle"/>, tag fields win where present):
    ///   - title + subtitle: opacity 1 inside titleNearMeters (5 m), linear fade to 0 at titleFarMeters (9 m),
    ///     hidden beyond (reuses NameplateVisibility.Opacity01 / YawDegrees / PitchDegrees).
    ///   - interact pill: only when the tag allows it (showPrompt), a bound IInteractable is alive, the viewer is
    ///     within promptRange (tag value, default 3.4 m) and its GetPromptText() is non-empty. The prompt is polled
    ///     at ~5 Hz and immediately when focus (PlayerInteractor.CurrentTarget) changes — never every frame.
    ///   - alt hint: some interactables (IInteractAltHint, e.g. SearchInteractable: "[E] Cooperate · [R] Run ·
    ///     [F] Shove · [G] Strike") add a second, smaller line centred under the pill. Polled together with the
    ///     prompt (~5 Hz + on focus change), fitted through WorldLabelFit.AltHint (cap 56 chars, 48-char checkpoint
    ///     line unchanged), drawn only while the pill is visible, no backdrop (dark outline copy shifted
    ///     (+0.010, -0.010, +0.003) m), hidden and renderers off with the pill. Same alpha fade as the pill.
    ///   - focused = bound interactable is ReferenceEquals(PlayerInteractor.CurrentTarget): amber prompt text + amber
    ///     alt-hint text + focused pill texture + pill scale x1.06.
    ///   - prompt-only polish (AAA Wave 5, docs/narrative/nameplate-spec.md §13.5): labels with NO title and NO
    ///     subtitle (interactable-only pills: doors, crates, boards) multiply the eased alpha by the view-angle fade
    ///     (WorldLabelStyle.ViewFade of dot(cameraForwardXZ, dirToAnchorXZ): 1 at dot &gt;= 0.25, 0 at dot &lt;= 0.05,
    ///     smoothstep between -> hidden at the screen edge / behind) and the near-range fade (WorldLabelStyle.NearFade:
    ///     1 at &gt;= 1.1 m, 0.35 at &lt;= 0.5 m, smoothstep between -> the pill stops filling the view when the viewer
    ///     is on top of it). Any title or subtitle (character names, building names, site markers) keeps both
    ///     factors at exactly 1 (alpha, colour writes and scale unchanged).
    ///   - viewer: viewCamera, else playerOverride, else Camera.main (cached, retried every 0.5 s while missing).
    ///     No viewer -> hidden. Never shown for the player's own body (viewer inside the label root's hierarchy).
    ///   - anchor: ProceduralCharacter.HeadAnchor / child named "HeadAnchor" (characters), else the top of the
    ///     root's colliders, else root position + heightOffset.
    ///   - text fit: title / subtitle / pill / alt hint are normalised and best-fitted through <see cref="WorldLabelFit"/>
    ///     (caps 30 / 44 / 36 / 56 chars; ellipsis only when over the cap, so short and live labels are unchanged).
    ///   - steady state: no allocations, no string building, colour/rotation/position/scale written only on change.
    ///     Reads WorldState/GameManager never; materials, textures and the pill mesh it creates are destroyed in
    ///     OnDestroy.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/World Label Widget")]
    public sealed class WorldLabelWidget : MonoBehaviour
    {
        // ---- serialized overrides (defaults are correct for the code-built widget) ----
        [Header("Viewer (optional — Camera.main is used when empty)")]
        [Tooltip("Explicit viewer camera. Takes precedence over playerOverride and Camera.main.")]
        [SerializeField] private Camera viewCamera = null;
        [Tooltip("Viewer transform used when viewCamera is empty (prefer the player's camera or eye-level transform).")]
        [SerializeField] private Transform playerOverride = null;

        [Header("Label root & tunables")]
        [Tooltip("Root this label belongs to. Empty = the parent transform (the widget is the child 'WorldLabel').")]
        [SerializeField] private Transform labelRoot = null;
        [Tooltip("Title/subtitle hidden at and beyond this distance (metres) from the viewer to the anchor.")]
        [SerializeField] private float titleFarMeters = WorldLabelStyle.DefaultTitleFarMeters;
        [Tooltip("Title/subtitle fully opaque inside this distance (metres); linear fade up to titleFarMeters.")]
        [SerializeField] private float titleNearMeters = WorldLabelStyle.DefaultTitleNearMeters;
        [Tooltip("Interact pill range (metres) when no WorldTitleTag is bound. A bound tag's promptRange wins.")]
        [SerializeField] private float promptRangeMeters = WorldLabelStyle.DefaultPromptRangeMeters;
        [Tooltip("Key name shown in the pill prefix, '[E] ...'.")]
        [SerializeField] private string promptKeyLabel = WorldLabelStyle.DefaultPromptKeyLabel;
        [Tooltip("Metres added to the root position when there is no HeadAnchor, no collider and no tag heightOffset.")]
        [SerializeField] private float heightOffsetMeters = WorldLabelStyle.DefaultHeightOffsetMeters;
        [Tooltip("Optional font asset. When empty the built-in legacy runtime font is resolved once.")]
        [SerializeField] private Font font = null;

        [Header("Prompt-only labels (no title, no subtitle) — AAA Wave 5 readability polish")]
        [Tooltip("Camera-forward dot at/above which a prompt-only label is fully opaque (1 = straight ahead, 0 = screen edge).")]
        [SerializeField] private float promptViewFadeFullDot = WorldLabelStyle.PromptViewFadeFullDot;
        [Tooltip("Camera-forward dot at/below which a prompt-only label has faded out completely (peripheral / behind).")]
        [SerializeField] private float promptViewFadeZeroDot = WorldLabelStyle.PromptViewFadeZeroDot;
        [Tooltip("Viewer distance (metres) at/inside which a prompt-only label is dimmed to promptNearFadeMinAlpha.")]
        [SerializeField] private float promptNearFadeMinMeters = WorldLabelStyle.PromptNearFadeMinMeters;
        [Tooltip("Viewer distance (metres) at/beyond which a prompt-only label is at full opacity.")]
        [SerializeField] private float promptNearFadeFullMeters = WorldLabelStyle.PromptNearFadeFullMeters;
        [Tooltip("Opacity floor (0..1) a prompt-only label fades to when the viewer is at/inside promptNearFadeMinMeters.")]
        [SerializeField] private float promptNearFadeMinAlpha = WorldLabelStyle.PromptNearFadeMinAlpha;

        private static Font s_builtinFont;
        private static bool s_warnedNoFont;
        private const int MaxAnchorScans = 3;

        // ---- bound data ----
        private Material _textMaterial;   // Underlord/WorldLabelOverlay for every TextMesh (ZTest Always: prompt in front of the object)
        private WorldTitleTag _tag;
        private IInteractable _interactable;
        private bool _interactableAlive;
        private PlayerInteractor _interactor;
        private float _nextInteractorRetryTime;

        private string _title = string.Empty;
        private string _subtitle = string.Empty;
        private string _promptText = string.Empty;
        private string _promptLine = string.Empty;
        private string _altHintText = string.Empty;
        private string _altHintLine = string.Empty;
        private bool _promptDirty = true;
        private float _nextPromptPollTime;

        // ---- evaluated state ----
        private bool _built;
        private bool _titleVisible;
        private bool _subtitleVisible;
        private bool _pillVisible;
        private bool _altHintVisible;
        private bool _labelOn;
        private bool _focused;
        private float _labelAlpha;
        private float _viewFade = 1f;    // AAA Wave 5: prompt-only view-angle factor (1 otherwise / after HideAll)
        private float _nearFade = 1f;    // AAA Wave 5: prompt-only near-range factor (1 otherwise / after HideAll)
        private float _distance = float.PositiveInfinity;
        private float _pillWidth = WorldLabelStyle.PillMinWidthMeters;

        // ---- write-on-change guards ----
        private bool _hasTextAlpha;
        private float _appliedTextAlpha = -1f;
        private bool _titleWasOn;
        private bool _subtitleWasOn;
        private bool _pillWasOn;
        private bool _promptColourApplied;
        private bool _altHintColourApplied;
        private bool _pillVisualsApplied;
        private bool _hasFocusApplied;
        private bool _focusApplied;

        // ---- anchor ----
        private Transform _anchorTransform;
        private float _nextAnchorScanTime;
        private int _anchorScanAttempts;

        // ---- viewer cache ----
        private Transform _viewerTransform;
        private Camera _viewerCamera;
        private Camera _cachedMainCamera;
        private bool _viewerDirty = true;
        private bool _ownBody;
        private float _nextMainCameraRetryTime;

        // ---- billboard cache ----
        private bool _hasLastAnchorPosition;
        private Vector3 _lastAnchorPosition;
        private bool _hasLastAngles;
        private float _lastYaw;
        private float _lastPitch;
        private bool _hasLastParentScale;
        private Vector3 _lastParentScale;

        // ---- built objects ----
        private Transform _billboard;
        private Transform _pillTransform;
        private TextMesh _titleMesh;
        private TextMesh _titleOutline;
        private TextMesh _subtitleMesh;
        private TextMesh _subtitleOutline;
        private TextMesh _promptMesh;
        private TextMesh _promptOutline;
        private TextMesh _altHintMesh;
        private TextMesh _altHintOutline;
        private Renderer _titleR;
        private Renderer _titleOutlineR;
        private Renderer _subtitleR;
        private Renderer _subtitleOutlineR;
        private Renderer _promptR;
        private Renderer _promptOutlineR;
        private Renderer _altHintR;
        private Renderer _altHintOutlineR;
        private MeshRenderer _pillRenderer;
        private MeshFilter _pillFilter;
        private Mesh _pillMesh;
        private Material _pillMaterial;
        private Texture2D _pillTexIdle;
        private Texture2D _pillTexFocus;
        private bool _pillMatHasBaseMap;
        private bool _pillMatHasMainTex;
        private bool _pillMatHasBaseColor;
        private bool _pillMatHasColor;

        // ---- role accent bar (AAA Wave 3, docs/narrative/nameplate-spec.md §13.5) ----
        private NameplateRole _role = NameplateRole.Default;
        private bool _accentVisible;
        private bool _hasAccentLine;
        private GameObject _accentObject;
        private Transform _accentTransform;
        private MeshFilter _accentFilter;
        private MeshRenderer _accentRenderer;
        private Mesh _accentMesh;
        private Material _accentMaterial;
        private Texture2D _accentTexture;
        private float _accentWidth = -1f;
        private NameplateRole _accentAppliedRole = NameplateRole.Default;
        private bool _accentColourApplied;
        private bool _accentMatHasColor;
        private bool _accentMatHasBaseColor;

        // ---- eased distance presentation (AAA Wave 3): label scale 0.92 -> 1.0 ----
        private float _labelScale = 1f;
        private float _lastScale = 1f;
        private bool _hasLastScale;

        // ===================================================================================== public API

        /// <summary>Title line currently shown (trimmed, never null; empty = no title).</summary>
        public string Title { get { return _title; } }

        /// <summary>Subtitle line currently shown (trimmed, never null; empty = no subtitle).</summary>
        public string Subtitle { get { return _subtitle; } }

        /// <summary>Full pill line, e.g. "[E] Talk to Darlene"; empty when the bound interactable has no prompt.</summary>
        public string PromptLine { get { return _promptLine; } }

        /// <summary>True when an alive interactable is bound and its last polled prompt text is non-empty.</summary>
        public bool HasPrompt { get { return _interactableAlive && _promptText.Length > 0; } }

        /// <summary>True while the interact pill (background + "[E] ..." text) is actually drawn.</summary>
        public bool IsPromptVisible { get { return _pillVisible; } }

        /// <summary>Alt-hint line currently cached (fitted, trimmed, never null; empty = no alt hint).</summary>
        public string AltHintLine { get { return _altHintLine; } }

        /// <summary>True when the alive interactable exposes a non-empty IInteractAltHint.AltHintLine (last poll).</summary>
        public bool HasAltHint { get { return _interactableAlive && _altHintLine.Length > 0; } }

        /// <summary>True while the alt-hint line (AltHint + AltHintOutline) is actually drawn under the pill.</summary>
        public bool IsAltHintVisible { get { return _altHintVisible; } }

        /// <summary>True when the bound interactable is the PlayerInteractor's current target (raw reference match).</summary>
        public bool IsFocused { get { return _focused; } }

        /// <summary>True while the title line is drawn (title text non-empty and the label within titleFarMeters).</summary>
        public bool TitleVisible { get { return _titleVisible; } }

        /// <summary>True while the subtitle line is drawn (subtitle text non-empty and the label within titleFarMeters).</summary>
        public bool SubtitleVisible { get { return _subtitleVisible; } }

        /// <summary>The interactable whose prompt the pill mirrors (may be null).</summary>
        public IInteractable BoundInteractable { get { return _interactable; } }

        /// <summary>The WorldTitleTag bound to this label, or null (character / interactable-only label).</summary>
        public WorldTitleTag Tag { get { return _tag; } }

        /// <summary>True while any part of the label is drawn.</summary>
        public bool IsVisible { get { return _labelOn; } }

        /// <summary>
        /// Label opacity 0..1 from the last evaluation (eased distance alpha; for prompt-only labels also multiplied
        /// by <see cref="ViewFade"/> and <see cref="NearFade"/>; 0 while hidden).
        /// </summary>
        public float Opacity { get { return _labelAlpha; } }

        /// <summary>Last evaluated 3D distance in metres from the viewer to the anchor; +infinity while there is no viewer.</summary>
        public float DistanceToViewer { get { return _distance; } }

        /// <summary>Current pill width in metres (0 while the pill is hidden).</summary>
        public float PillWidthMeters { get { return _pillVisible ? _pillWidth : 0f; } }

        /// <summary>Role family that drives the thin accent bar (Default = neutral, no bar).</summary>
        public NameplateRole Role { get { return _role; } }

        /// <summary>Accent colour for the current role (parchment for Default; NAME only, bar only when non-Default).</summary>
        public NameplateAccent Accent { get { return NameplateStyle.AccentFor(_role); } }

        /// <summary>True while the accent bar ("Accent" child) is actually drawn.</summary>
        public bool AccentVisible { get { return _accentVisible; } }

        /// <summary>Eased distance scale applied to the billboard (0.92 at the far edge → 1.0 at the near edge).</summary>
        public float LabelScale { get { return _labelScale; } }

        /// <summary>True when both title and subtitle are empty: the label is just an interactable's "[E] ..." pill.</summary>
        public bool PromptOnly { get { return WorldLabelStyle.IsPromptOnlyLabel(_title, _subtitle); } }

        /// <summary>
        /// View-angle fade factor from the last evaluation (0..1). Exactly 1 for labels with any title or subtitle,
        /// when no viewer camera is resolved (playerOverride-only setups), and after HideAll / OnDisable (no viewer,
        /// own body, disabled). A prompt-only label faded to 0 by the view angle reports 0 while hidden.
        /// </summary>
        public float ViewFade { get { return _viewFade; } }

        /// <summary>
        /// Near-range fade factor from the last evaluation (0.35..1 for prompt-only labels). Exactly 1 for labels
        /// with any title or subtitle, and after HideAll / OnDisable (no viewer, own body, disabled).
        /// </summary>
        public float NearFade { get { return _nearFade; } }

        /// <summary>
        /// Sets the role family for the accent bar (rebuilds the bar lazily the first time a non-Default role is
        /// set; returning to Default hides it without destroying the child). Re-tint only, no layout change.
        /// </summary>
        public void SetRole(NameplateRole role)
        {
            if (!_built) EnsureBuilt();
            ApplyRole(role);
            Evaluate();
        }

        /// <summary>The root this label belongs to (labelRoot, else the parent transform).</summary>
        public Transform LabelRoot { get { return ResolveRoot(); } }

        /// <summary>The HeadAnchor transform resolved for this label, or null when the anchor comes from colliders / heightOffset.</summary>
        public Transform AnchorTransform { get { return _anchorTransform; } }

        /// <summary>Explicit viewer camera (null = playerOverride / Camera.main).</summary>
        public Camera ViewCamera
        {
            get { return viewCamera; }
            set { viewCamera = value; _viewerDirty = true; }
        }

        /// <summary>Viewer transform fallback used when ViewCamera is empty.</summary>
        public Transform PlayerOverride
        {
            get { return playerOverride; }
            set { playerOverride = value; _viewerDirty = true; }
        }

        /// <summary>
        /// Bind the label: tag (optional), interactable (optional), title and subtitle. Both lines are normalised and
        /// best-fitted through <see cref="WorldLabelFit"/> (title <= 30 chars, subtitle <= 44 chars, word-boundary
        /// ellipsis only when the text is too long; null / whitespace = empty; short text is unchanged).
        /// Replaces the previous binding, writes only changed TextMeshes, re-lays out, polls the prompt and
        /// evaluates immediately so every flag is consistent right after the call.
        /// </summary>
        public void Attach(WorldTitleTag tag, IInteractable interactable, string title, string subtitle)
        {
            Attach(tag, interactable, title, subtitle, ResolveRole(tag, title, subtitle));
        }

        /// <summary>
        /// Additive overload (AAA Wave 3): same as the 4-argument Attach with an explicit role family for the thin
        /// accent bar. <see cref="NameplateRole.Default"/> = neutral (no bar, exact previous hierarchy/look).
        /// </summary>
        public void Attach(WorldTitleTag tag, IInteractable interactable, string title, string subtitle, NameplateRole role)
        {
            if (!_built) EnsureBuilt();
            _tag = tag;
            _interactable = interactable;
            _interactableAlive = IsAlive(interactable);

            string t = WorldLabelFit.Title(title);
            string s = WorldLabelFit.Subtitle(subtitle);
            bool changed = false;
            if (!string.Equals(t, _title, StringComparison.Ordinal))
            {
                _title = t;
                if (_titleMesh != null) _titleMesh.text = t;
                if (_titleOutline != null) _titleOutline.text = t;
                changed = true;
            }
            if (!string.Equals(s, _subtitle, StringComparison.Ordinal))
            {
                _subtitle = s;
                if (_subtitleMesh != null) _subtitleMesh.text = s;
                if (_subtitleOutline != null) _subtitleOutline.text = s;
                changed = true;
            }
            ApplyRole(role);
            if (changed) Relayout();
            RefreshNow();
        }

        private void ApplyRole(NameplateRole role)
        {
            if (role < NameplateRole.Default || role > NameplateRole.Ally) role = NameplateRole.Default;
            bool roleChanged = role != _role;
            _role = role;
            if (NameplateStyle.HasAccent(_role))
            {
                EnsureAccentBar();
                if (_accentObject != null && (_accentAppliedRole != _role || _accentWidth < 0f))
                {
                    _accentColourApplied = false;
                }
            }
            else
            {
                _accentVisible = false;
                SetRenderer(_accentRenderer, false);
                _accentColourApplied = false;
            }
            if (roleChanged && _built && _accentObject != null) Relayout();
        }

        private NameplateRole ResolveRole(WorldTitleTag tag, string title, string subtitle)
        {
            if (tag != null && tag.HasRole) return tag.Role;
            ProceduralCharacter pc = FindCharacterDeep(ResolveRoot());
            if (pc != null)
            {
                NameplateRole byArchetype = RoleForArchetype(pc.Archetype);
                if (byArchetype != NameplateRole.Default) return byArchetype;
            }
            NameplateRole role = NameplateStyle.RoleFromText(title ?? string.Empty);
            if (role == NameplateRole.Default) role = NameplateStyle.RoleFromText(subtitle ?? string.Empty);
            return role;
        }

        private static NameplateRole RoleForArchetype(CharacterArchetype archetype)
        {
            switch (archetype)
            {
                case CharacterArchetype.Shopkeeper: return NameplateRole.Shopkeeper;
                case CharacterArchetype.Cop: return NameplateRole.Law;
                case CharacterArchetype.Customer: return NameplateRole.Civilian;
                case CharacterArchetype.Botanist: return NameplateRole.Worker;
                case CharacterArchetype.Darlene: return NameplateRole.Ally;
                case CharacterArchetype.Randy: return NameplateRole.Ally;
                default: return NameplateRole.Default;
            }
        }

        /// <summary>
        /// Lazily builds the "Accent" child under the billboard: a thin quad with the same always-on-top overlay
        /// shader as the label texts and pill (ZTest Always), tinted per role. Only created for non-Default roles.
        /// </summary>
        private void EnsureAccentBar()
        {
            if (_accentObject != null) return;
            if (_billboard == null || !NameplateStyle.HasAccent(_role)) return;
            if (_accentMaterial == null) _accentMaterial = CreateAccentMaterial();
            if (_accentMaterial == null) return;

            GameObject go = new GameObject("Accent");
            _accentObject = go;
            _accentTransform = go.transform;
            _accentTransform.SetParent(_billboard, false);
            _accentFilter = go.AddComponent<MeshFilter>();
            _accentRenderer = go.AddComponent<MeshRenderer>();
            _accentMesh = new Mesh();
            _accentMesh.name = "WorldLabelAccent";
            _accentFilter.sharedMesh = _accentMesh;
            _accentRenderer.sharedMaterial = _accentMaterial;
            _accentRenderer.sortingOrder = WorldLabelStyle.AccentSortingOrder;
            _accentRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _accentRenderer.receiveShadows = false;
            _accentRenderer.enabled = false;
            _accentWidth = -1f;
            _accentColourApplied = false;
            _accentAppliedRole = _role;
        }

        private Material CreateAccentMaterial()
        {
            Shader overlay = ResolveOverlayShader();
            _accentTexture = WorldLabelStyle.BuildWhiteTexture();
            Material m;
            if (overlay != null)
            {
                m = new Material(overlay);
                m.name = "WorldLabelAccentOverlay";
                m.SetTexture("_MainTex", _accentTexture);
                m.SetColor("_Color", Color.white);
                m.SetFloat("_TextureRgb", 1f);
                m.renderQueue = WorldLabelStyle.AccentRenderQueue;
            }
            else
            {
                Shader shader = null;
                try { shader = Shader.Find("Sprites/Default"); } catch (Exception) { shader = null; }
                if (shader == null) { try { shader = Shader.Find("Unlit/Transparent"); } catch (Exception) { shader = null; } }
                if (shader == null) { try { shader = Shader.Find("UI/Default"); } catch (Exception) { shader = null; } }
                if (shader == null)
                {
                    DestroyCreated(_accentTexture);
                    _accentTexture = null;
                    return null;
                }
                m = new Material(shader);
                m.name = "WorldLabelAccent";
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", _accentTexture);
                if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            }
            _accentMatHasColor = m.HasProperty("_Color");
            _accentMatHasBaseColor = m.HasProperty("_BaseColor");
            return m;
        }

        /// <summary>
        /// Re-resolve the viewer / interactor / anchor and re-evaluate now (also forces an immediate prompt poll
        /// and a full colour rewrite). Does not rebuild child objects. Safe to call every frame from tests.
        /// </summary>
        public void RefreshNow()
        {
            if (!_built) EnsureBuilt();
            float now = Time.unscaledTime;
            _viewerDirty = true;
            _promptDirty = true;
            _nextPromptPollTime = now;
            _nextInteractorRetryTime = 0f;
            _hasTextAlpha = false;
            _promptColourApplied = false;
            _altHintColourApplied = false;
            _pillVisualsApplied = false;
            _hasFocusApplied = false;
            _anchorScanAttempts = 0;
            _accentColourApplied = false;
            _hasLastScale = false;
            ScanAnchor(now);
            Evaluate();
        }

        /// <summary>Programmatic interactor override (tests). Null lets the widget look up PlayerInteractor again.</summary>
        public void SetInteractor(PlayerInteractor interactor)
        {
            _interactor = interactor;
            _nextInteractorRetryTime = 0f;
        }

        // ===================================================================================== Unity lifecycle

        private void Awake()
        {
            EnsureBuilt();
        }

        private void OnEnable()
        {
            EnsureBuilt();
            _viewerDirty = true;
            _hasLastAngles = false;
            _hasLastParentScale = false;
            _hasTextAlpha = false;
            _promptColourApplied = false;
            _altHintColourApplied = false;
            _pillVisualsApplied = false;
            _hasFocusApplied = false;
            _hasLastScale = false;
            _accentColourApplied = false;
        }

        private void OnDisable()
        {
            _labelOn = false;
            _titleVisible = false;
            _subtitleVisible = false;
            _pillVisible = false;
            _altHintVisible = false;
            _accentVisible = false;
            _labelAlpha = 0f;
            _labelScale = 1f;
            _viewFade = 1f;
            _nearFade = 1f;
            _hasLastScale = false;
            _accentColourApplied = false;
            _pillWasOn = false;
            _titleWasOn = false;
            _subtitleWasOn = false;
            _hasTextAlpha = false;
            _appliedTextAlpha = -1f;
            _altHintColourApplied = false;
            SetRenderer(_titleR, false);
            SetRenderer(_titleOutlineR, false);
            SetRenderer(_subtitleR, false);
            SetRenderer(_subtitleOutlineR, false);
            SetRenderer(_promptR, false);
            SetRenderer(_promptOutlineR, false);
            SetRenderer(_altHintR, false);
            SetRenderer(_altHintOutlineR, false);
            SetRenderer(_pillRenderer, false);
            SetRenderer(_accentRenderer, false);
            _hasLastAngles = false;
        }

        private void OnDestroy()
        {
            DestroyCreated(_textMaterial);
            _textMaterial = null;
            DestroyCreated(_pillMaterial);
            DestroyCreated(_pillTexIdle);
            DestroyCreated(_pillTexFocus);
            DestroyCreated(_pillMesh);
            _pillMaterial = null;
            _pillTexIdle = null;
            _pillTexFocus = null;
            _pillMesh = null;
            DestroyCreated(_accentMaterial);
            DestroyCreated(_accentTexture);
            DestroyCreated(_accentMesh);
            _accentMaterial = null;
            _accentTexture = null;
            _accentMesh = null;
        }

        private void LateUpdate()
        {
            if (!_built) EnsureBuilt();
            Evaluate();
        }

        // ===================================================================================== build

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            GameObject bb = new GameObject("Billboard");
            _billboard = bb.transform;
            _billboard.SetParent(transform, false);

            // --- pill (created first so it sits at the top of the hierarchy) ---
            GameObject pill = new GameObject("Pill");
            _pillTransform = pill.transform;
            _pillTransform.SetParent(_billboard, false);
            _pillFilter = pill.AddComponent<MeshFilter>();
            _pillRenderer = pill.AddComponent<MeshRenderer>();
            _pillMesh = new Mesh();
            _pillMesh.name = "WorldLabelPill";
            _pillFilter.sharedMesh = _pillMesh;
            _pillTexIdle = WorldLabelStyle.BuildPillTexture(WorldLabelStyle.PillIdleBackground, WorldLabelStyle.PillIdleBorder);
            _pillTexFocus = WorldLabelStyle.BuildPillTexture(WorldLabelStyle.PillFocusedBackground, WorldLabelStyle.PillFocusedBorder);
            _pillMaterial = CreatePillMaterial(_pillTexIdle);
            if (_pillMaterial != null)
            {
                _pillRenderer.sharedMaterial = _pillMaterial;
            }
            _pillRenderer.sortingOrder = WorldLabelStyle.PillSortingOrder;
            _pillRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _pillRenderer.receiveShadows = false;
            _pillRenderer.enabled = false;
            _pillTransform.localPosition = new Vector3(0f, WorldLabelStyle.PillCenterAboveAnchorWithoutTitleMeters, WorldLabelStyle.PillDepthOffsetMeters);
            _pillTransform.localScale = Vector3.one;
            _pillWidth = WorldLabelStyle.PillMinWidthMeters;
            WorldLabelStyle.BuildPillMesh(_pillMesh, _pillWidth, WorldLabelStyle.PillHeightMeters);

            // --- text lines (shared overlay material: ZTest Always so the prompt always draws in front of the
            //     interactable it belongs to instead of being clipped by the object's own geometry) ---
            _textMaterial = CreateTextMaterial(ResolveFont());
            _titleMesh = CreateText("Title", WorldLabelStyle.TitleSortingOrder, WorldLabelStyle.TitleCharacterSize, WorldLabelStyle.TitleColor);
            _titleOutline = CreateText("TitleOutline", WorldLabelStyle.TitleOutlineSortingOrder, WorldLabelStyle.TitleCharacterSize, WorldLabelStyle.OutlineColor);
            _subtitleMesh = CreateText("Subtitle", WorldLabelStyle.SubtitleSortingOrder, WorldLabelStyle.SubtitleCharacterSize, WorldLabelStyle.SubtitleColor);
            _subtitleOutline = CreateText("SubtitleOutline", WorldLabelStyle.SubtitleOutlineSortingOrder, WorldLabelStyle.SubtitleCharacterSize, WorldLabelStyle.OutlineColor);
            _promptMesh = CreateText("Prompt", WorldLabelStyle.PromptSortingOrder, WorldLabelStyle.PromptCharacterSize, WorldLabelStyle.PromptIdleColor);
            _promptOutline = CreateText("PromptOutline", WorldLabelStyle.PromptOutlineSortingOrder, WorldLabelStyle.PromptCharacterSize, WorldLabelStyle.OutlineColor);
            _altHintMesh = CreateText("AltHint", WorldLabelStyle.AltHintSortingOrder, WorldLabelStyle.AltHintCharacterSize, WorldLabelStyle.AltHintIdleColor);
            _altHintOutline = CreateText("AltHintOutline", WorldLabelStyle.AltHintOutlineSortingOrder, WorldLabelStyle.AltHintCharacterSize, WorldLabelStyle.OutlineColor);

            _titleR = _titleMesh.GetComponent<Renderer>();
            _titleOutlineR = _titleOutline.GetComponent<Renderer>();
            _subtitleR = _subtitleMesh.GetComponent<Renderer>();
            _subtitleOutlineR = _subtitleOutline.GetComponent<Renderer>();
            _promptR = _promptMesh.GetComponent<Renderer>();
            _promptOutlineR = _promptOutline.GetComponent<Renderer>();
            _altHintR = _altHintMesh.GetComponent<Renderer>();
            _altHintOutlineR = _altHintOutline.GetComponent<Renderer>();

            Relayout();
        }

        private TextMesh CreateText(string objectName, int sortingOrder, float characterSize, Color color)
        {
            GameObject go = new GameObject(objectName);
            go.transform.SetParent(_billboard, false);
            TextMesh mesh = go.AddComponent<TextMesh>();
            Font f = font != null ? font : ResolveDefaultFont();
            if (f != null) mesh.font = f;
            mesh.fontSize = WorldLabelStyle.FontSize;
            mesh.characterSize = characterSize;
            mesh.fontStyle = FontStyle.Bold;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.richText = false;
            mesh.text = string.Empty;
            mesh.color = color;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sortingOrder = sortingOrder;
                r.enabled = false;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (_textMaterial != null)
                {
                    r.sharedMaterial = _textMaterial;   // overlay shader (ZTest Always, glyph alpha from font atlas)
                }
            }
            return mesh;
        }

        private Font ResolveFont()
        {
            return font != null ? font : ResolveDefaultFont();
        }

        private static Shader ResolveOverlayShader()
        {
            Shader s = null;
            try { s = Shader.Find("Underlord/WorldLabelOverlay"); } catch (Exception) { s = null; }
            return s;
        }

        /// <summary>Shared overlay material for the eight TextMeshes (glyph atlas texture, RGB from TextMesh colour, always-on-top).</summary>
        private Material CreateTextMaterial(Font f)
        {
            Shader overlay = ResolveOverlayShader();
            if (overlay == null || f == null) return null;
            Texture tex = null;
            try { tex = f.material != null ? f.material.mainTexture : null; } catch (Exception) { tex = null; }
            if (tex == null) return null;
            Material m = new Material(overlay);
            m.name = "WorldLabelTextOverlay";
            m.SetTexture("_MainTex", tex);
            m.SetColor("_Color", Color.white);
            m.SetFloat("_TextureRgb", 0f);
            m.renderQueue = WorldLabelStyle.TitleSortingOrder >= 0 ? 3000 : 3000;
            return m;
        }

        private Material CreatePillMaterial(Texture2D texture)
        {
            // Interact pill: same overlay shader as the texts (ZTest Always) so the pill never disappears behind the
            // object it is anchored to. Falls through to the previous URP Unlit set-up if the shader is missing.
            Shader overlay = ResolveOverlayShader();
            if (overlay != null)
            {
                Material om = new Material(overlay);
                om.name = "WorldLabelPillOverlay";
                om.SetTexture("_MainTex", texture);
                om.SetColor("_Color", Color.white);
                om.SetFloat("_TextureRgb", 1f);
                om.renderQueue = WorldLabelStyle.PillRenderQueue;
                _pillMatHasBaseMap = om.HasProperty("_BaseMap");
                _pillMatHasMainTex = om.HasProperty("_MainTex");
                _pillMatHasBaseColor = om.HasProperty("_BaseColor");
                _pillMatHasColor = om.HasProperty("_Color");
                return om;
            }

            Shader shader = null;
            try { shader = Shader.Find("Universal Render Pipeline/Unlit"); } catch (Exception) { shader = null; }
            if (shader == null) { try { shader = Shader.Find("Unlit/Transparent"); } catch (Exception) { shader = null; } }
            if (shader == null) { try { shader = Shader.Find("Sprites/Default"); } catch (Exception) { shader = null; } }
            if (shader == null) { try { shader = Shader.Find("UI/Default"); } catch (Exception) { shader = null; } }
            if (shader == null) return null;

            Material m = new Material(shader);
            m.name = "WorldLabelPill";
            // URP Unlit: transparent surface, alpha blend, no depth write, double sided.
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)CullMode.Off);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHATEST_ON");
            m.renderQueue = WorldLabelStyle.PillRenderQueue;

            _pillMatHasBaseMap = m.HasProperty("_BaseMap");
            _pillMatHasMainTex = m.HasProperty("_MainTex");
            _pillMatHasBaseColor = m.HasProperty("_BaseColor");
            _pillMatHasColor = m.HasProperty("_Color");
            if (_pillMatHasBaseMap) m.SetTexture("_BaseMap", texture);
            if (_pillMatHasMainTex) m.SetTexture("_MainTex", texture);
            Color white = Color.white;
            if (_pillMatHasBaseColor) m.SetColor("_BaseColor", white);
            if (_pillMatHasColor) m.SetColor("_Color", white);
            return m;
        }

        private static Font ResolveDefaultFont()
        {
            if (s_builtinFont != null) return s_builtinFont;
            Font f = null;
            try { f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
            catch (Exception) { f = null; }
            if (f == null)
            {
                try { f = Resources.GetBuiltinResource<Font>("Arial.ttf"); }
                catch (Exception) { f = null; }
            }
            if (f == null)
            {
                if (!s_warnedNoFont)
                {
                    s_warnedNoFont = true;
                    Debug.LogWarning("WorldLabelWidget: no built-in legacy font found (LegacyRuntime.ttf / Arial.ttf). " +
                                     "Assign the 'font' field on a WorldLabelWidget; labels stay blank until then.");
                }
                return null;
            }
            s_builtinFont = f;
            return f;
        }

        // ===================================================================================== layout

        private void Relayout()
        {
            if (_billboard == null) return;
            bool hasTitle = _title.Length > 0;
            bool hasSub = _subtitle.Length > 0;
            float titleY = WorldLabelStyle.TitleCenterAboveAnchorMeters;
            float lowest = titleY;
            float accentBottom = float.NaN;
            float accentLineWidth = 0f;

            if (hasTitle)
            {
                _titleMesh.transform.localPosition = new Vector3(0f, titleY, 0f);
                _titleOutline.transform.localPosition = new Vector3(WorldLabelStyle.OutlineOffsetMeters, titleY - WorldLabelStyle.OutlineOffsetMeters, WorldLabelStyle.OutlineDepthMeters);
                float h = MeasureHeight(_titleMesh, WorldLabelStyle.TitleLineHeightMeters);
                lowest = titleY - h * 0.5f;
                accentBottom = lowest;
                accentLineWidth = MeasureWidth(_titleMesh, _title.Length, WorldLabelStyle.TitleCharacterSize);
            }

            if (hasSub)
            {
                float sh = MeasureHeight(_subtitleMesh, WorldLabelStyle.SubtitleLineHeightMeters);
                float subY = hasTitle
                    ? lowest - WorldLabelStyle.SubtitleGapMeters - sh * 0.5f
                    : titleY;
                _subtitleMesh.transform.localPosition = new Vector3(0f, subY, 0f);
                _subtitleOutline.transform.localPosition = new Vector3(WorldLabelStyle.OutlineOffsetMeters, subY - WorldLabelStyle.OutlineOffsetMeters, WorldLabelStyle.OutlineDepthMeters);
                lowest = subY - sh * 0.5f;
                if (!hasTitle)
                {
                    accentBottom = lowest;
                    accentLineWidth = MeasureWidth(_subtitleMesh, _subtitle.Length, WorldLabelStyle.SubtitleCharacterSize);
                }
            }

            float pillY = hasTitle || hasSub
                ? lowest - WorldLabelStyle.PillGapMeters - WorldLabelStyle.PillHeightMeters * 0.5f
                : WorldLabelStyle.PillCenterAboveAnchorWithoutTitleMeters;
            _pillTransform.localPosition = new Vector3(0f, pillY, WorldLabelStyle.PillDepthOffsetMeters);
            _promptMesh.transform.localPosition = new Vector3(0f, pillY, 0f);
            _promptOutline.transform.localPosition = new Vector3(WorldLabelStyle.OutlineOffsetMeters, pillY - WorldLabelStyle.OutlineOffsetMeters, WorldLabelStyle.OutlineDepthMeters);

            // alt-hint line: directly under the pill's bottom edge, centred, no backdrop (outline copy only).
            // Single line, so its box height is the constant AltHintLineHeightMeters (never re-measured per text).
            float altY = WorldLabelStyle.CenterBelow(pillY - WorldLabelStyle.PillHeightMeters * 0.5f, WorldLabelStyle.AltHintGapMeters, WorldLabelStyle.AltHintLineHeightMeters);
            _altHintMesh.transform.localPosition = new Vector3(0f, altY, 0f);
            _altHintOutline.transform.localPosition = new Vector3(WorldLabelStyle.OutlineOffsetMeters, altY - WorldLabelStyle.OutlineOffsetMeters, WorldLabelStyle.OutlineDepthMeters);

            float textW = MeasureWidth(_promptMesh, _promptLine.Length, WorldLabelStyle.PromptCharacterSize);
            float w = WorldLabelStyle.PillWidth(textW, WorldLabelStyle.PillPaddingHorizontalMeters, WorldLabelStyle.PillMinWidthMeters);
            if (_pillMesh != null && Mathf.Abs(w - _pillWidth) > 0.0005f)
            {
                _pillWidth = w;
                WorldLabelStyle.BuildPillMesh(_pillMesh, _pillWidth, WorldLabelStyle.PillHeightMeters);
            }

            UpdateAccentGeometry(accentBottom, accentLineWidth);
        }

        /// <summary>
        /// Position/resize the accent bar directly under the title line box (or the subtitle when there is no
        /// title). Runs on Relayout / role change only — never per frame; the mesh rebuilds only when width moves.
        /// </summary>
        private void UpdateAccentGeometry(float lineBottomY, float lineWidthMeters)
        {
            if (_accentObject == null) return;
            if (float.IsNaN(lineBottomY))
            {
                _hasAccentLine = false;
                return;
            }
            _hasAccentLine = true;
            float w = WorldLabelStyle.AccentWidth(lineWidthMeters);
            float y = WorldLabelStyle.AccentCenterY(lineBottomY);
            Vector3 place = new Vector3(0f, y, 0f);
            if (_accentTransform.localPosition != place) _accentTransform.localPosition = place;
            if (Mathf.Abs(w - _accentWidth) > 0.0005f || _accentMesh == null || _accentMesh.vertexCount == 0)
            {
                _accentWidth = w;
                WorldLabelStyle.BuildAccentMesh(_accentMesh, w, WorldLabelStyle.AccentHeightMeters);
            }
        }

        private static float MeasureWidth(TextMesh mesh, int charCount, float characterSize)
        {
            if (mesh != null)
            {
                MeshFilter mf = mesh.GetComponent<MeshFilter>();
                if (mf != null)
                {
                    Mesh m = mf.sharedMesh;
                    if (m != null)
                    {
                        float w = m.bounds.size.x;
                        if (w > 0.001f && w < 100f && !float.IsNaN(w)) return w;
                    }
                }
            }
            return WorldLabelStyle.EstimateTextWidth(charCount, WorldLabelStyle.FontSize, characterSize);
        }

        private static float MeasureHeight(TextMesh mesh, float fallback)
        {
            if (mesh != null)
            {
                MeshFilter mf = mesh.GetComponent<MeshFilter>();
                if (mf != null)
                {
                    Mesh m = mf.sharedMesh;
                    if (m != null)
                    {
                        float h = m.bounds.size.y;
                        if (h > 0.005f && h < 5f && !float.IsNaN(h)) return h;
                    }
                }
            }
            return fallback;
        }

        // ===================================================================================== per-frame evaluation

        private void Evaluate()
        {
            float now = Time.unscaledTime;

            // --- interactor, focus and prompt (independent of the viewer) ---
            if (_interactor == null && now >= _nextInteractorRetryTime)
            {
                _nextInteractorRetryTime = now + WorldLabelStyle.InteractorRetrySeconds;
                _interactor = UnityEngine.Object.FindAnyObjectByType<PlayerInteractor>();
            }
            _interactableAlive = IsAlive(_interactable);

            bool focused = _interactableAlive && _interactor != null && ReferenceEquals(_interactor.CurrentTarget, _interactable);
            if (focused != _focused)
            {
                _focused = focused;
                _promptDirty = true;   // poll the prompt immediately on a focus change
            }

            if (!_interactableAlive)
            {
                if (_promptText.Length != 0 || _promptLine.Length != 0)
                {
                    _promptText = string.Empty;
                    SetPromptLine(string.Empty);
                }
                if (_altHintText.Length != 0 || _altHintLine.Length != 0)
                {
                    _altHintText = string.Empty;
                    SetAltHintLine(string.Empty);
                }
            }
            else if (_promptDirty || now >= _nextPromptPollTime)
            {
                _promptDirty = false;
                _nextPromptPollTime = now + WorldLabelStyle.PromptPollSeconds;
                string raw = _interactable.GetPromptText();
                raw = raw == null ? string.Empty : raw.Trim();
                if (!string.Equals(raw, _promptText, StringComparison.Ordinal))
                {
                    _promptText = raw;
                    SetPromptLine(raw);
                }
                // alt hint: same ~5 Hz poll as the prompt; an interactable without IInteractAltHint clears it
                IInteractAltHint altSource = _interactable as IInteractAltHint;
                string altRaw = altSource != null ? altSource.AltHintLine : null;
                altRaw = altRaw == null ? string.Empty : altRaw.Trim();
                if (!string.Equals(altRaw, _altHintText, StringComparison.Ordinal))
                {
                    _altHintText = altRaw;
                    SetAltHintLine(altRaw);
                }
            }

            // --- viewer ---
            if (!ResolveViewer())
            {
                HideAll(float.PositiveInfinity);
                return;
            }

            ScanAnchorIfNeeded(now);
            Vector3 anchorPos = CurrentAnchorPosition();
            Vector3 viewerPos = _viewerTransform.position;
            float dx = anchorPos.x - viewerPos.x;
            float dy = anchorPos.y - viewerPos.y;
            float dz = anchorPos.z - viewerPos.z;
            float distance = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            _distance = distance;

            if (_ownBody)
            {
                HideAll(distance);
                return;
            }

            float range = promptRangeMeters;
            bool showPrompt = true;
            if (_tag != null)
            {
                range = _tag.PromptRange;
                showPrompt = _tag.ShowPrompt;
            }

            NameplatePresentation presentation = WorldLabelStyle.TitlePresentation(distance, titleNearMeters, titleFarMeters);
            float alpha = presentation.Alpha;
            float scale = presentation.Scale;

            // AAA Wave 5: prompt-only labels (no title, no subtitle) fade with the view angle and dim on close
            // approach; every label with a title or subtitle keeps both factors at exactly 1 (alpha unchanged).
            float viewFade = 1f;
            float nearFade = 1f;
            if (WorldLabelStyle.IsPromptOnlyLabel(_title, _subtitle))
            {
                viewFade = WorldLabelStyle.ViewFade(FacingDot(dx, dz), promptViewFadeFullDot, promptViewFadeZeroDot);
                nearFade = WorldLabelStyle.NearFade(distance, promptNearFadeMinMeters, promptNearFadeFullMeters, promptNearFadeMinAlpha);
                alpha *= viewFade * nearFade;
            }
            _viewFade = viewFade;
            _nearFade = nearFade;
            bool labelOn = alpha > 0f;
            bool titleOn = labelOn && _title.Length > 0;
            bool subtitleOn = labelOn && _subtitle.Length > 0;
            bool pillOn = labelOn && showPrompt && _interactableAlive && _promptLine.Length > 0
                          && WorldLabelStyle.PromptInRange(distance, range);
            bool altOn = WorldLabelStyle.AltHintVisible(pillOn, _altHintLine);
            bool accentOn = labelOn && (titleOn || subtitleOn) && _accentObject != null && _accentMaterial != null
                            && NameplateStyle.HasAccent(_role) && _hasAccentLine;

            _labelOn = labelOn;
            _labelAlpha = labelOn ? alpha : 0f;
            _labelScale = labelOn ? scale : 1f;
            _titleVisible = titleOn;
            _subtitleVisible = subtitleOn;
            _pillVisible = pillOn;
            _altHintVisible = altOn;
            _accentVisible = accentOn;

            SetRenderer(_titleR, titleOn);
            SetRenderer(_titleOutlineR, titleOn);
            SetRenderer(_subtitleR, subtitleOn);
            SetRenderer(_subtitleOutlineR, subtitleOn);
            SetRenderer(_promptR, pillOn);
            SetRenderer(_promptOutlineR, pillOn);
            SetRenderer(_altHintR, altOn);
            SetRenderer(_altHintOutlineR, altOn);
            SetRenderer(_pillRenderer, pillOn && _pillMaterial != null);
            SetRenderer(_accentRenderer, accentOn);

            if (!labelOn)
            {
                _hasTextAlpha = false;
                _appliedTextAlpha = -1f;
                _titleWasOn = false;
                _subtitleWasOn = false;
                _pillWasOn = false;
                _promptColourApplied = false;
                _altHintColourApplied = false;
                _pillVisualsApplied = false;
                _accentColourApplied = false;
                _hasFocusApplied = false;
                _accentVisible = false;
                return;
            }

            if (titleOn != _titleWasOn) { _titleWasOn = titleOn; if (titleOn) _hasTextAlpha = false; }
            if (subtitleOn != _subtitleWasOn) { _subtitleWasOn = subtitleOn; if (subtitleOn) _hasTextAlpha = false; }
            if (pillOn != _pillWasOn)
            {
                _pillWasOn = pillOn;
                if (pillOn) { _promptColourApplied = false; _altHintColourApplied = false; _pillVisualsApplied = false; }
            }

            ApplyVisuals(titleOn, subtitleOn, pillOn, altOn);
            PlaceAndBillboard(anchorPos, viewerPos, dx, dz);
        }

        private void SetPromptLine(string promptText)
        {
            string line = promptText.Length == 0 ? string.Empty : BuildPromptLine(promptText);
            if (string.Equals(line, _promptLine, StringComparison.Ordinal)) return;
            _promptLine = line;
            if (_promptMesh != null) _promptMesh.text = line;
            if (_promptOutline != null) _promptOutline.text = line;
            Relayout();
        }

        /// <summary>
        /// Write the alt-hint TextMeshes only on change. The line sits at a fixed spot under the pill (its position
        /// does not depend on its text or on the pill's width), so no Relayout is needed; a new non-empty line forces
        /// a fresh colour write on the next evaluation (alpha / focus may have moved while it was hidden).
        /// </summary>
        private void SetAltHintLine(string altHintText)
        {
            string line = altHintText.Length == 0 ? string.Empty : WorldLabelFit.AltHint(altHintText);
            if (string.Equals(line, _altHintLine, StringComparison.Ordinal)) return;
            _altHintLine = line;
            _altHintColourApplied = false;
            if (_altHintMesh != null) _altHintMesh.text = line;
            if (_altHintOutline != null) _altHintOutline.text = line;
        }

        /// <summary>
        /// "[E] prompt" fitted into WorldLabelFit.PillMaxChars (36, prefix included): the "[E] " prefix is always kept,
        /// the prompt text is best-fitted with a word-boundary ellipsis only when the line is too long.
        /// </summary>
        private string BuildPromptLine(string promptText)
        {
            string key = string.IsNullOrEmpty(promptKeyLabel) ? WorldLabelStyle.DefaultPromptKeyLabel : promptKeyLabel;
            return WorldLabelFit.Pill(key, promptText, WorldLabelFit.PillMaxChars);
        }

        private void ApplyVisuals(bool titleOn, bool subtitleOn, bool pillOn, bool altOn)
        {
            float a = _labelAlpha;
            bool alphaChanged = !_hasTextAlpha || Mathf.Abs(a - _appliedTextAlpha) >= WorldLabelStyle.OpacityWriteEpsilon;
            if (alphaChanged)
            {
                _hasTextAlpha = true;
                _appliedTextAlpha = a;
                if (titleOn)
                {
                    _titleMesh.color = WithAlpha(WorldLabelStyle.TitleColor, a);
                    _titleOutline.color = WithAlpha(WorldLabelStyle.OutlineColor, a);
                }
                if (subtitleOn)
                {
                    _subtitleMesh.color = WithAlpha(WorldLabelStyle.SubtitleColor, a);
                    _subtitleOutline.color = WithAlpha(WorldLabelStyle.OutlineColor, a);
                }
            }

            bool focusChanged = !_hasFocusApplied || _focusApplied != _focused;
            if (pillOn && (alphaChanged || focusChanged || !_promptColourApplied))
            {
                Color promptBase = _focused ? WorldLabelStyle.PromptFocusedColor : WorldLabelStyle.PromptIdleColor;
                _promptMesh.color = WithAlpha(promptBase, a);
                _promptOutline.color = WithAlpha(WorldLabelStyle.OutlineColor, a);
                _promptColourApplied = true;
            }
            if (altOn && (alphaChanged || focusChanged || !_altHintColourApplied))
            {
                Color altBase = _focused ? WorldLabelStyle.AltHintFocusedColor : WorldLabelStyle.AltHintIdleColor;
                _altHintMesh.color = WithAlpha(altBase, a);
                _altHintOutline.color = WithAlpha(WorldLabelStyle.OutlineColor, a);
                _altHintColourApplied = true;
            }
            if (pillOn && (alphaChanged || focusChanged || !_pillVisualsApplied))
            {
                ApplyPillVisuals();
                _pillVisualsApplied = true;
            }
            if (_accentVisible && (alphaChanged || !_accentColourApplied || _accentAppliedRole != _role))
            {
                ApplyAccentVisuals();
            }
            _focusApplied = _focused;
            _hasFocusApplied = true;
        }

        private void ApplyAccentVisuals()
        {
            if (_accentMaterial == null) return;
            NameplateAccent acc = NameplateStyle.AccentFor(_role);
            float a = _labelAlpha * WorldLabelStyle.AccentMaxOpacity;
            Color c = new Color(acc.R, acc.G, acc.B, a);
            if (_accentMatHasColor) _accentMaterial.SetColor("_Color", c);
            if (_accentMatHasBaseColor) _accentMaterial.SetColor("_BaseColor", c);
            _accentAppliedRole = _role;
            _accentColourApplied = true;
        }

        private void ApplyPillVisuals()
        {
            if (_pillMaterial != null)
            {
                Texture2D tex = _focused ? _pillTexFocus : _pillTexIdle;
                if (_pillMatHasBaseMap) _pillMaterial.SetTexture("_BaseMap", tex);
                if (_pillMatHasMainTex) _pillMaterial.SetTexture("_MainTex", tex);
                Color baseColor = Color.white;
                baseColor.a = _labelAlpha;
                if (_pillMatHasBaseColor) _pillMaterial.SetColor("_BaseColor", baseColor);
                if (_pillMatHasColor) _pillMaterial.SetColor("_Color", baseColor);
            }
            if (_pillTransform != null)
            {
                _pillTransform.localScale = _focused
                    ? new Vector3(WorldLabelStyle.PillLocalScaleFocused, WorldLabelStyle.PillLocalScaleFocused, 1f)
                    : Vector3.one;
            }
        }

        private void HideAll(float distance)
        {
            _distance = distance;
            _labelOn = false;
            _titleVisible = false;
            _subtitleVisible = false;
            _pillVisible = false;
            _altHintVisible = false;
            _accentVisible = false;
            _labelAlpha = 0f;
            _labelScale = 1f;
            _viewFade = 1f;
            _nearFade = 1f;
            _hasLastScale = false;
            _accentColourApplied = false;
            _titleWasOn = false;
            _subtitleWasOn = false;
            _pillWasOn = false;
            _hasTextAlpha = false;
            _appliedTextAlpha = -1f;
            _promptColourApplied = false;
            _altHintColourApplied = false;
            _pillVisualsApplied = false;
            _hasFocusApplied = false;
            SetRenderer(_titleR, false);
            SetRenderer(_titleOutlineR, false);
            SetRenderer(_subtitleR, false);
            SetRenderer(_subtitleOutlineR, false);
            SetRenderer(_promptR, false);
            SetRenderer(_promptOutlineR, false);
            SetRenderer(_altHintR, false);
            SetRenderer(_altHintOutlineR, false);
            SetRenderer(_pillRenderer, false);
            SetRenderer(_accentRenderer, false);
        }

        /// <summary>
        /// Flattened (XZ) facing dot for the prompt-only view fade: dot(cameraForwardXZ, direction from the viewer to
        /// the anchor). Reads the cached viewer camera only (_viewerCamera; playerOverride-only setups and missing
        /// cameras return 1 = no fade). Zero-length flattenings (camera looking straight up/down, viewer exactly on
        /// the anchor) -> 1. No allocation, no Camera.main lookup, no string work.
        /// </summary>
        private float FacingDot(float dx, float dz)
        {
            if (_viewerCamera == null) return 1f;
            Transform vt = _viewerCamera.transform;
            if (vt == null) return 1f;
            Vector3 forward = vt.forward;
            float fl = forward.x * forward.x + forward.z * forward.z;
            float al = dx * dx + dz * dz;
            if (fl <= 1e-10f || al <= 1e-10f) return 1f;
            return (forward.x * dx + forward.z * dz) / (float)Math.Sqrt(fl * al);
        }

        private void PlaceAndBillboard(Vector3 anchorPos, Vector3 viewerPos, float dx, float dz)
        {
            Transform t = _billboard;
            if (!_hasLastAnchorPosition || anchorPos != _lastAnchorPosition)
            {
                t.position = anchorPos;
                _lastAnchorPosition = anchorPos;
                _hasLastAnchorPosition = true;
            }

            float yaw = NameplateVisibility.YawDegrees(viewerPos.x, viewerPos.z, anchorPos.x, anchorPos.z);
            float horizontal = (float)Math.Sqrt(dx * dx + dz * dz);
            float pitch = NameplateVisibility.PitchDegrees(viewerPos.y, anchorPos.y, horizontal, WorldLabelStyle.MaxPitchDegrees);
            if (!_hasLastAngles ||
                Mathf.Abs(yaw - _lastYaw) > WorldLabelStyle.AngleWriteEpsilon ||
                Mathf.Abs(pitch - _lastPitch) > WorldLabelStyle.AngleWriteEpsilon)
            {
                t.rotation = Quaternion.Euler(pitch, yaw, 0f);
                _lastYaw = yaw;
                _lastPitch = pitch;
                _hasLastAngles = true;
            }

            // Keep the label's world size constant (1 local unit = 1 m) even when the label root is scaled, and
            // apply the eased distance scale (0.92 at the far edge -> 1.0 inside the near band).
            Transform parent = t.parent;
            Vector3 parentScale = parent != null ? parent.lossyScale : Vector3.one;
            float s = _labelScale > 0f && !float.IsNaN(_labelScale) ? _labelScale : 1f;
            if (!_hasLastParentScale || parentScale != _lastParentScale || !_hasLastScale
                || Mathf.Abs(s - _lastScale) >= WorldLabelStyle.OpacityWriteEpsilon)
            {
                _lastParentScale = parentScale;
                _hasLastParentScale = true;
                _lastScale = s;
                _hasLastScale = true;
                t.localScale = new Vector3(
                    (parentScale.x != 0f ? 1f / parentScale.x : 1f) * s,
                    (parentScale.y != 0f ? 1f / parentScale.y : 1f) * s,
                    parentScale.z != 0f ? 1f / parentScale.z : 1f);
            }
        }

        // ===================================================================================== viewer / anchor

        private Transform ResolveRoot()
        {
            if (labelRoot != null) return labelRoot;
            Transform t = transform;
            return t.parent != null ? t.parent : t;
        }

        private bool ResolveViewer()
        {
            if (viewCamera != null && !ReferenceEquals(viewCamera, _viewerCamera)) _viewerDirty = true;
            else if (viewCamera == null && playerOverride != null && !ReferenceEquals(playerOverride, _viewerTransform)) _viewerDirty = true;
            else if (viewCamera == null && playerOverride == null && _viewerCamera != null && !ReferenceEquals(_viewerCamera, _cachedMainCamera)) _viewerDirty = true;

            if (_viewerDirty)
            {
                _viewerDirty = false;
                _viewerTransform = null;
                _viewerCamera = null;
                if (viewCamera != null)
                {
                    _viewerCamera = viewCamera;
                    _viewerTransform = viewCamera.transform;
                }
                else if (playerOverride != null)
                {
                    _viewerTransform = playerOverride;
                }
                else
                {
                    if (_cachedMainCamera == null)
                    {
                        _cachedMainCamera = Camera.main;
                        _nextMainCameraRetryTime = Time.unscaledTime + WorldLabelStyle.ViewerRetrySeconds;
                    }
                    if (_cachedMainCamera != null)
                    {
                        _viewerCamera = _cachedMainCamera;
                        _viewerTransform = _cachedMainCamera.transform;
                    }
                }
                _ownBody = _viewerTransform != null && IsOwnBody(_viewerTransform);
                return _viewerTransform != null;
            }

            if (_viewerTransform == null)
            {
                // No viewer yet (e.g. the camera spawns later): retry Camera.main at most every 0.5 s.
                if (viewCamera == null && playerOverride == null && Time.unscaledTime >= _nextMainCameraRetryTime)
                {
                    _nextMainCameraRetryTime = Time.unscaledTime + WorldLabelStyle.ViewerRetrySeconds;
                    _cachedMainCamera = Camera.main;
                    if (_cachedMainCamera != null)
                    {
                        _viewerCamera = _cachedMainCamera;
                        _viewerTransform = _cachedMainCamera.transform;
                        _ownBody = IsOwnBody(_viewerTransform);
                    }
                }
                return _viewerTransform != null;
            }
            return true;
        }

        private bool IsOwnBody(Transform viewer)
        {
            Transform owner = ResolveRoot();
            if (viewer == null || owner == null) return false;
            if (viewer == owner || viewer.IsChildOf(owner)) return true;
            if (playerOverride != null && (owner == playerOverride || owner.IsChildOf(playerOverride))) return true;
            return false;
        }

        private void ScanAnchorIfNeeded(float now)
        {
            if (_anchorTransform != null) return;
            if (_anchorScanAttempts >= MaxAnchorScans) return;
            if (now < _nextAnchorScanTime) return;
            _anchorScanAttempts++;
            ScanAnchor(now);
        }

        /// <summary>
        /// Allocation-free anchor lookup: ProceduralCharacter.HeadAnchor (found by walking children with GetComponent,
        /// no array allocations), else a child named "HeadAnchor". None found -> the anchor becomes the top of the
        /// root's colliders (walked per frame) or root position + heightOffset. Retried at most MaxAnchorScans times
        /// (0.5 s apart) so a body spawned right after the widget still anchors; RefreshNow re-scans immediately.
        /// </summary>
        private void ScanAnchor(float now)
        {
            _nextAnchorScanTime = now + WorldLabelStyle.ViewerRetrySeconds;
            _anchorTransform = null;
            Transform root = ResolveRoot();
            if (root == null) return;
            ProceduralCharacter pc = FindCharacterDeep(root);
            if (pc != null && pc.HeadAnchor != null)
            {
                _anchorTransform = pc.HeadAnchor;
                return;
            }
            Transform named = FindDeep(root, ProceduralCharacter.HeadAnchorObjectName);
            if (named != null) _anchorTransform = named;
        }

        private Vector3 CurrentAnchorPosition()
        {
            Transform root = ResolveRoot();
            if (root == null) return transform.position;
            if (_anchorTransform != null) return _anchorTransform.position;

            float maxY = float.NegativeInfinity;
            FindColliderTop(root, ref maxY);
            if (!float.IsInfinity(maxY) && !float.IsNaN(maxY))
            {
                Vector3 rp = root.position;
                return new Vector3(rp.x, maxY, rp.z);
            }

            float h = _tag != null ? _tag.HeightOffset : heightOffsetMeters;
            if (float.IsNaN(h) || float.IsInfinity(h)) h = 0f;
            Vector3 p = root.position;
            return new Vector3(p.x, p.y + h, p.z);
        }

        private static void FindColliderTop(Transform t, ref float maxY)
        {
            Collider c = t.GetComponent<Collider>();
            if (c != null && c.enabled)
            {
                float y = c.bounds.max.y;
                if (y > maxY) maxY = y;
            }
            int n = t.childCount;
            for (int i = 0; i < n; i++)
            {
                Transform ch = t.GetChild(i);
                if (ch != null && ch.gameObject.activeInHierarchy) FindColliderTop(ch, ref maxY);
            }
        }

        private static ProceduralCharacter FindCharacterDeep(Transform t)
        {
            ProceduralCharacter pc = t.GetComponent<ProceduralCharacter>();
            if (pc != null) return pc;
            int n = t.childCount;
            for (int i = 0; i < n; i++)
            {
                Transform ch = t.GetChild(i);
                if (ch == null || !ch.gameObject.activeInHierarchy) continue;
                ProceduralCharacter r = FindCharacterDeep(ch);
                if (r != null) return r;
            }
            return null;
        }

        // ===================================================================================== helpers

        private static bool IsAlive(IInteractable target)
        {
            if (ReferenceEquals(target, null)) return false;
            UnityEngine.Object unityObject = target as UnityEngine.Object;
            if (!ReferenceEquals(unityObject, null)) return unityObject != null;
            return true;
        }

        private static Color WithAlpha(Color c, float a)
        {
            c.a = c.a * a;
            return c;
        }

        private static void SetRenderer(Renderer r, bool on)
        {
            if (r != null && r.enabled != on) r.enabled = on;
        }

        private static void DestroyCreated(UnityEngine.Object o)
        {
            if (o != null) UnityEngine.Object.Destroy(o);
        }

        private static Transform FindDeep(Transform t, string objectName)
        {
            if (t == null) return null;
            int n = t.childCount;
            for (int i = 0; i < n; i++)
            {
                Transform c = t.GetChild(i);
                if (c == null) continue;
                if (c.name == objectName) return c;
                Transform r = FindDeep(c, objectName);
                if (r != null) return r;
            }
            return null;
        }
    }
}
