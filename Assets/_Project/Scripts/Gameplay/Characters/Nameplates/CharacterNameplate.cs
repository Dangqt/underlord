using System;
using UnityEngine;

namespace Underlord.Gameplay.Characters.Nameplates
{
    /// <summary>
    /// World-space floating name for ONE character (T-021, docs/narrative/nameplate-spec.md).
    ///
    /// Behaviour (all distances/heights/colours come from <see cref="NameplateSettings"/>):
    ///   - viewer: viewCamera, else playerOverride, else Camera.main (cached; looked up again every 0.5 s while missing).
    ///     No viewer -> hidden immediately. Never shows for the player's own body (viewer inside the character's hierarchy,
    ///     or the character is/inside playerOverride).
    ///   - distance: 3D distance in metres from the viewer position to the head anchor (or the character root + heightAboveRootMeters).
    ///   - opacity / scale: NameplateStyle.Evaluate(distance, full, show) -> eased curve: crisp fade-in over the first
    ///     0.6 m inside the show edge (to a 0.55 plateau), settles to 1 over the last 1.2 m before full opacity;
    ///     0 at/beyond 6 m (hidden); world scale eases 0.92 -> 1.0 approaching the full-opacity band.
    ///     onlyWhenPlayerClose = false forces opacity 1 and scale 1 while a viewer exists.
    ///   - role accent: SetRole(NameplateRole) / NameplateAttacher -> thin underline bar (child "Accent", built lazily
    ///     only when a role is known; Default = no bar) in the role family colour; same alpha fade as the name.
    ///   - look: legacy TextMesh renderer (no TextMeshPro), cream text + dark drop-shadow copy built in code when no
    ///     label is wired. TextMesh reads correctly when its local +Z points away from the viewer, so the billboard is
    ///     Quaternion.Euler(pitch, yaw, 0) with forward = normalize(anchor - viewer), pitch clamped to +/-maxPitchDegrees
    ///     (0 = strictly upright). World scale is held constant when the character root is uniformly scaled.
    ///   - text: set with Bind/SetText only; LateUpdate never builds strings, never calls string.Format, allocates nothing.
    ///     Empty/whitespace text = hidden. The component never writes gameplay state and knows nothing about Theo's classes.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/Character Nameplate")]
    public sealed class CharacterNameplate : MonoBehaviour
    {
        [Header("Wiring (all optional — built in code when empty)")]
        [Tooltip("Character root the label belongs to (own-body guard, fallback height, scale compensation). Defaults to the parent.")]
        [SerializeField] private Transform characterRoot;
        [Tooltip("Anchor above the head. When empty the label sits heightAboveRootMeters above the character root.")]
        [SerializeField] private Transform headAnchor;
        [Tooltip("Explicit viewer camera. Takes precedence over playerOverride and Camera.main.")]
        [SerializeField] private Camera viewCamera;
        [Tooltip("Viewer transform used when viewCamera is empty (prefer the player's camera or eye-level transform, not the feet).")]
        [SerializeField] private Transform playerOverride;
        [Tooltip("Main TextMesh. Created as a child 'Label' when empty.")]
        [SerializeField] private TextMesh label;
        [Tooltip("Optional dark outline/shadow TextMesh drawn behind the label. Created as 'LabelOutline' when outlineEnabled.")]
        [SerializeField] private TextMesh outlineLabel;
        [Tooltip("Optional font asset. When empty the built-in legacy runtime font is resolved once.")]
        [SerializeField] private Font font = null;
        [SerializeField] private NameplateSettings settings = new NameplateSettings();

        // Only writes that actually change something: steady-state frames touch colour/rotation/position/scale zero times.
        private const float OpacityWriteEpsilon = 0.002f;
        private const float AngleWriteEpsilon = 0.02f;
        private const int LabelSortingOrder = 0;
        private const int OutlineSortingOrder = -1;

        // ---- runtime state (steady state: no allocations, no strings built) ----
        private bool _built;
        private string _text = string.Empty;
        private bool _hasText;
        private bool _manualHidden;
        private bool _visible;
        private bool _renderersOn;
        private bool _coloursApplied;
        private float _opacity;
        private float _appliedOpacity = -1f;
        private float _distance = float.PositiveInfinity;

        private Renderer _labelRenderer;
        private Renderer _outlineRenderer;
        private bool _outlineActive;
        private float _easeScale = 1f;

        // ---- role accent (thin underline bar, built lazily when a role is known) ----
        private const int AccentSortingOrder = -2;
        private NameplateRole _role = NameplateRole.Default;
        private bool _accentVisible;
        private float _accentWidth;
        private float _accentHeight;
        private GameObject _accentObject;
        private Transform _accentTransform;
        private MeshFilter _accentFilter;
        private MeshRenderer _accentRenderer;
        private Mesh _accentMesh;
        private Material _accentMaterial;
        private Texture2D _accentTexture;
        private bool _accentColourApplied;
        private float _appliedAccentAlpha = -1f;
        private NameplateRole _accentAppliedRole = NameplateRole.Default;

        private bool _hasLastAngles;
        private float _lastYaw;
        private float _lastPitch;
        private bool _hasLastAnchorPosition;
        private Vector3 _lastAnchorPosition;
        private bool _hasLastParentScale;
        private Vector3 _lastParentScale;
        private float _lastLabelScale;

        // viewer cache
        private Transform _viewerTransform;
        private Camera _viewerCamera;
        private Camera _cachedMainCamera;
        private bool _viewerDirty = true;
        private bool _ownBody;
        private float _nextMainCameraRetryTime;

        private static Font s_builtinFont;
        private static bool s_warnedNoFont;

        // ---- public read-only state ----

        /// <summary>Resolved label text (trimmed, never null; empty = hidden).</summary>
        public string DisplayText { get { return _text; } }

        /// <summary>True while the label is being drawn (renderers on, opacity &gt; 0, text non-empty, viewer present).</summary>
        public bool IsVisible { get { return _visible; } }

        /// <summary>Current opacity 0..1 (0 while hidden), eased by NameplateStyle.Evaluate.</summary>
        public float Opacity { get { return _opacity; } }

        /// <summary>Current eased world scale multiplier (0.92..1.0) from the last evaluation.</summary>
        public float OpacityScale { get { return _easeScale; } }

        /// <summary>Role family for the thin accent bar (Default = no bar).</summary>
        public NameplateRole Role { get { return _role; } }

        /// <summary>Accent colour for the current role (parchment for Default).</summary>
        public NameplateAccent Accent { get { return NameplateStyle.AccentFor(_role); } }

        /// <summary>True while the accent bar ("Accent" child) is actually drawn.</summary>
        public bool AccentVisible { get { return _accentVisible; } }

        /// <summary>Last evaluated 3D distance in metres from the viewer to the head anchor; +infinity while there is no viewer.</summary>
        public float DistanceToViewer { get { return _distance; } }

        /// <summary>Live tunables (created with defaults on first access if null).</summary>
        public NameplateSettings Settings
        {
            get
            {
                if (settings == null) settings = new NameplateSettings();
                return settings;
            }
        }

        /// <summary>Explicit viewer camera. Setting it re-resolves the viewer.</summary>
        public Camera ViewCamera
        {
            get { return viewCamera; }
            set { viewCamera = value; _viewerDirty = true; }
        }

        /// <summary>Viewer transform fallback used when ViewCamera is empty. Setting it re-resolves the viewer.</summary>
        public Transform PlayerOverride
        {
            get { return playerOverride; }
            set { playerOverride = value; _viewerDirty = true; }
        }

        /// <summary>Anchor above the head (may be null: the label then sits heightAboveRootMeters above the character root).</summary>
        public Transform HeadAnchor
        {
            get { return headAnchor; }
            set { headAnchor = value; }
        }

        /// <summary>Character root the label belongs to.</summary>
        public Transform CharacterRoot
        {
            get { return ResolveOwner(); }
            set { characterRoot = value; _viewerDirty = true; }
        }

        // ---- public API ----

        /// <summary>
        /// Bind the label: optional anchor, optional camera, and the display text (trimmed; empty hides the label).
        /// Null-safe: any argument may be null. Evaluated immediately so the component is consistent right after Bind.
        /// </summary>
        public void Bind(string displayName, Transform anchor, Camera camera = null)
        {
            EnsureBuilt();
            if (anchor != null) headAnchor = anchor;
            if (camera != null) viewCamera = camera;
            SetTextInternal(displayName);
            _viewerDirty = true;
            Evaluate();
        }

        /// <summary>Set the label text. Null/whitespace hides the label. Writes the TextMeshes only when the text changes.</summary>
        public void SetText(string displayName)
        {
            EnsureBuilt();
            if (!SetTextInternal(displayName)) return;
            if (!_hasText) HideNow(_distance);
        }

        /// <summary>
        /// External visibility switch: false force-hides until true. Proximity rules still apply once shown again.
        /// </summary>
        public void SetVisible(bool visible)
        {
            if (!_built) EnsureBuilt();
            bool hide = !visible;
            if (_manualHidden == hide) return;
            _manualHidden = hide;
            Evaluate();
        }

        /// <summary>Re-evaluate now (also after changing Settings fields at runtime, call Rebuild instead).</summary>
        public void Refresh()
        {
            if (!_built) EnsureBuilt();
            Evaluate();
        }

        /// <summary>Re-apply settings to the TextMeshes (font size/style/colour, outline presence) and re-evaluate.</summary>
        public void Rebuild()
        {
            EnsureBuilt();
            if (HasAccentRole()) EnsureAccentBar();
            UpdateAccentGeometry();
            _accentColourApplied = false;
            Evaluate();
        }

        /// <summary>
        /// Set the role family for the thin accent bar (AAA Wave 3). Default removes the bar (hidden, not destroyed,
        /// so re-roling is allocation-free); the first non-default role builds the "Accent" child lazily, once.
        /// </summary>
        public void SetRole(NameplateRole role)
        {
            if (_role == role) return;
            _role = role;
            if (_built)
            {
                if (HasAccentRole()) EnsureAccentBar();
                UpdateAccentGeometry();
                _accentColourApplied = false;
                _appliedAccentAlpha = -1f;
                Evaluate();
            }
        }

        private bool HasAccentRole()
        {
            return _role != NameplateRole.Default && settings != null && settings.accentEnabled;
        }

        /// <summary>Character root used for the own-body guard, fallback height and scale compensation.</summary>
        public void SetCharacterRoot(Transform root)
        {
            characterRoot = root;
            _viewerDirty = true;
            _hasLastParentScale = false;
        }

        // ---- Unity lifecycle ----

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
        }

        private void OnDisable()
        {
            _visible = false;
            _opacity = 0f;
            _coloursApplied = false;
            _appliedOpacity = -1f;
            _accentVisible = false;
            _accentColourApplied = false;
            _appliedAccentAlpha = -1f;
            _hasLastAngles = false;
            if (_renderersOn)
            {
                _renderersOn = false;
                SetRenderersEnabled(false);
            }
            else if (_accentRenderer != null && _accentRenderer.enabled)
            {
                _accentRenderer.enabled = false;
            }
        }

        private void OnDestroy()
        {
            if (_accentMaterial != null) Destroy(_accentMaterial);
            if (_accentTexture != null) Destroy(_accentTexture);
            if (_accentMesh != null) Destroy(_accentMesh);
            _accentMaterial = null;
            _accentTexture = null;
            _accentMesh = null;
        }

        private void LateUpdate()
        {
            if (!_built) EnsureBuilt();
            Evaluate();
        }

        // ---- build ----

        private void EnsureBuilt()
        {
            if (settings == null) settings = new NameplateSettings();
            _built = true;

            int layer = settings.labelLayer;
            if (layer >= 0) gameObject.layer = layer;

            if (label == null) label = CreateLabel("Label", settings.textColor, LabelSortingOrder);
            ConfigureLabel(label, settings.textColor);

            if (settings.outlineEnabled && outlineLabel == null)
            {
                outlineLabel = CreateLabel("LabelOutline", settings.outlineColor, OutlineSortingOrder);
            }
            if (outlineLabel != null)
            {
                ConfigureLabel(outlineLabel, settings.outlineColor);
                outlineLabel.transform.localPosition = new Vector3(
                    settings.outlineOffsetMeters,
                    -settings.outlineOffsetMeters,
                    settings.outlineDepthMeters);
            }

            _labelRenderer = label.GetComponent<Renderer>();
            _outlineRenderer = outlineLabel != null ? outlineLabel.GetComponent<Renderer>() : null;
            _outlineActive = settings.outlineEnabled && outlineLabel != null;

            label.text = _text;
            if (outlineLabel != null) outlineLabel.text = _text;

            if (HasAccentRole()) EnsureAccentBar();
            UpdateAccentGeometry();

            // ConfigureLabel reset the text alpha to 0. Turn the renderers on here (alpha 0 = invisible) so the
            // state is consistent; Evaluate() then either disables them or paints the fade colour in.
            _renderersOn = true;
            SetRenderersEnabled(true);
            _coloursApplied = false;
            _appliedOpacity = -1f;
            _hasLastParentScale = false;   // labelScale may have changed: reapply on the next visible frame
        }

        private TextMesh CreateLabel(string objectName, Color baseColor, int sortingOrder)
        {
            GameObject go = new GameObject(objectName);
            if (settings.labelLayer >= 0) go.layer = settings.labelLayer;
            go.transform.SetParent(transform, false);
            TextMesh mesh = go.AddComponent<TextMesh>();
            ConfigureLabel(mesh, baseColor);
            Renderer r = mesh.GetComponent<Renderer>();
            if (r != null)
            {
                r.sortingOrder = sortingOrder;
                r.enabled = true;
            }
            return mesh;
        }

        private void ConfigureLabel(TextMesh mesh, Color baseColor)
        {
            if (mesh == null) return;
            if (mesh.font == null)
            {
                Font f = font != null ? font : ResolveDefaultFont();
                if (f != null) mesh.font = f;
            }
            mesh.fontSize = settings.fontSize;
            mesh.characterSize = settings.characterSize;
            mesh.fontStyle = settings.fontStyle;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.richText = false;
            Color c = baseColor;
            c.a = 0f;
            mesh.color = c;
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
                    Debug.LogWarning("CharacterNameplate: no built-in legacy font found (LegacyRuntime.ttf / Arial.ttf). " +
                                     "Assign the 'font' field on the CharacterNameplate; the label stays blank until then.");
                }
                return null;
            }
            s_builtinFont = f;
            return f;
        }

        // ---- role accent bar (built lazily, once, only when a role is known) ----

        private void EnsureAccentBar()
        {
            if (_accentObject != null) return;
            if (!HasAccentRole()) return;
            if (_accentMaterial == null) _accentMaterial = CreateAccentMaterial();
            if (_accentMaterial == null) return;   // no usable shader: the name still shows, no bar

            GameObject go = new GameObject("Accent");
            if (settings.labelLayer >= 0) go.layer = settings.labelLayer;
            _accentObject = go;
            _accentTransform = go.transform;
            _accentTransform.SetParent(transform, false);
            _accentFilter = go.AddComponent<MeshFilter>();
            _accentRenderer = go.AddComponent<MeshRenderer>();
            _accentMesh = new Mesh();
            _accentMesh.name = "CharacterNameplateAccent";
            _accentFilter.sharedMesh = _accentMesh;
            _accentRenderer.sharedMaterial = _accentMaterial;
            _accentRenderer.sortingOrder = AccentSortingOrder;
            _accentRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _accentRenderer.receiveShadows = false;
            _accentRenderer.enabled = false;
            _accentWidth = 0f;
            _accentHeight = 0f;
            _accentColourApplied = false;
            _appliedAccentAlpha = -1f;
            _accentAppliedRole = _role;
        }

        private Material CreateAccentMaterial()
        {
            // Accent bar: same depth behaviour as the legacy TextMesh label (no overlay shader here) — a small
            // unlit transparent tinted quad. Sprites/Default multiplies texture × vertex colour × _Color.
            Shader shader = null;
            try { shader = Shader.Find("Sprites/Default"); } catch (Exception) { shader = null; }
            if (shader == null) { try { shader = Shader.Find("Unlit/Transparent"); } catch (Exception) { shader = null; } }
            if (shader == null) { try { shader = Shader.Find("UI/Default"); } catch (Exception) { shader = null; } }
            if (shader == null) return null;

            _accentTexture = BuildWhiteTexture();
            Material m = new Material(shader);
            m.name = "CharacterNameplateAccent";
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", _accentTexture);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            return m;
        }

        private static Texture2D BuildWhiteTexture()
        {
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.name = "CharacterNameplateAccentWhite";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color[] pixels = { Color.white, Color.white, Color.white, Color.white };
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>
        /// Position/size the accent bar directly under the name line box. Runs on build / text / role / Rebuild
        /// only — never per frame; the mesh is rebuilt only when its width actually changes.
        /// </summary>
        private void UpdateAccentGeometry()
        {
            if (_accentObject == null) return;
            float h = settings.accentHeightMeters;
            if (float.IsNaN(h) || float.IsInfinity(h) || h <= 0f) h = NameplateSettings.DefaultAccentHeightMeters;
            float gap = settings.accentGapMeters;
            if (float.IsNaN(gap) || float.IsInfinity(gap) || gap < 0f) gap = NameplateSettings.DefaultAccentGapMeters;

            float fontSize = settings.fontSize > 0 ? settings.fontSize : NameplateSettings.DefaultFontSize;
            float charSize = settings.characterSize > 0f && !float.IsNaN(settings.characterSize) && !float.IsInfinity(settings.characterSize)
                ? settings.characterSize : NameplateSettings.DefaultCharacterSize;
            float lineH = MeasureLabelSize(true, fontSize * charSize * 0.13f);
            float lineW = MeasureLabelSize(false,
                NameplateStyle.AccentWidthForChars(_text.Length, settings.fontSize, settings.characterSize));
            if (lineW <= 0f) lineW = NameplateStyle.AccentWidthForChars(_text.Length, settings.fontSize, settings.characterSize);
            float w = NameplateStyle.AccentWidth(lineW);
            float y = NameplateStyle.AccentCenterY(-lineH * 0.5f, gap, h);
            Vector3 place = new Vector3(0f, y, 0f);
            if (_accentTransform.localPosition != place) _accentTransform.localPosition = place;
            if (Mathf.Abs(w - _accentWidth) > 0.0005f || Mathf.Abs(h - _accentHeight) > 0.0005f || _accentMesh.vertexCount == 0)
            {
                _accentWidth = w;
                _accentHeight = h;
                BuildBarMesh(_accentMesh, w, h);
            }
        }

        private float MeasureLabelSize(bool height, float fallback)
        {
            if (label != null)
            {
                MeshFilter mf = label.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    Bounds b = mf.sharedMesh.bounds;
                    float v = height ? b.size.y : b.size.x;
                    if (height ? (v > 0.005f && v < 5f && !float.IsNaN(v)) : (v > 0.001f && v < 100f && !float.IsNaN(v))) return v;
                }
            }
            return fallback;
        }

        private static void BuildBarMesh(Mesh mesh, float widthMeters, float heightMeters)
        {
            if (mesh == null) return;
            float halfW = widthMeters * 0.5f;
            float halfH = heightMeters * 0.5f;
            mesh.Clear();
            mesh.name = "CharacterNameplateAccent";
            mesh.vertices = new[]
            {
                new Vector3(-halfW, -halfH, 0f), new Vector3(halfW, -halfH, 0f),
                new Vector3(halfW, halfH, 0f), new Vector3(-halfW, halfH, 0f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f)
            };
            // No vertex-colour channel: Unity treats a colourless mesh as white, so the tint lives in _Color only.
            mesh.triangles = new[] { 0, 3, 1, 1, 3, 2 };   // normal -Z: faces the viewer
            mesh.RecalculateBounds();
        }

        // ---- text ----

        private bool SetTextInternal(string displayName)
        {
            string text = displayName == null ? string.Empty : displayName.Trim();
            if (string.Equals(text, _text, StringComparison.Ordinal)) return false;
            _text = text;
            _hasText = text.Length > 0;
            if (label != null) label.text = text;
            if (outlineLabel != null) outlineLabel.text = text;
            UpdateAccentGeometry();
            return true;
        }

        // ---- per-frame evaluation ----

        private void Evaluate()
        {
            NameplateSettings s = settings;
            if (s == null) s = Settings;

            if (!ResolveViewer())
            {
                HideNow(float.PositiveInfinity);
                return;
            }

            Vector3 anchorPos = CurrentAnchorPosition();
            Vector3 viewerPos = _viewerTransform.position;
            float dx = anchorPos.x - viewerPos.x;
            float dy = anchorPos.y - viewerPos.y;
            float dz = anchorPos.z - viewerPos.z;
            float sqr = dx * dx + dy * dy + dz * dz;
            float distance = (float)Math.Sqrt(sqr);
            _distance = distance;

            if (!_hasText || _manualHidden || _ownBody)
            {
                HideNow(distance);
                return;
            }

            float opacity;
            float easeScale;
            if (s.onlyWhenPlayerClose)
            {
                NameplatePresentation pres = NameplateStyle.Evaluate(distance, s.fullOpacityDistanceMeters, s.showDistanceMeters);
                opacity = pres.Alpha;
                easeScale = pres.Scale;
            }
            else
            {
                opacity = 1f;
                easeScale = 1f;
            }
            if (opacity <= 0f)
            {
                HideNow(distance);
                return;
            }
            _easeScale = easeScale;

            if (s.maxViewAngleDegrees > 0f)
            {
                float cosine;
                if (sqr > 1e-8f)
                {
                    Vector3 forward = ViewerForward();
                    cosine = (forward.x * dx + forward.y * dy + forward.z * dz) / (float)Math.Sqrt(sqr);
                }
                else
                {
                    cosine = 1f;
                }
                if (!NameplateVisibility.InViewCone(cosine, s.maxViewAngleDegrees))
                {
                    HideNow(distance);
                    return;
                }
            }

            _opacity = opacity;
            _visible = true;
            bool accentOn = HasAccentRole() && _accentObject != null && _accentMaterial != null;
            _accentVisible = accentOn;
            if (!_renderersOn)
            {
                _renderersOn = true;
                SetRenderersEnabled(true);
            }
            else if (_accentRenderer != null && _accentRenderer.enabled != accentOn)
            {
                _accentRenderer.enabled = accentOn;
            }
            ApplyOpacity(opacity, s);
            PlaceAndBillboard(anchorPos, viewerPos, dx, dz, s);
        }

        private void HideNow(float distance)
        {
            _distance = distance;
            _opacity = 0f;
            _visible = false;
            _accentVisible = false;
            if (_renderersOn)
            {
                _renderersOn = false;
                SetRenderersEnabled(false);
            }
            else if (_accentRenderer != null && _accentRenderer.enabled)
            {
                _accentRenderer.enabled = false;
            }
        }

        private void ApplyOpacity(float opacity, NameplateSettings s)
        {
            bool labelChanged = !_coloursApplied || Mathf.Abs(opacity - _appliedOpacity) >= OpacityWriteEpsilon;
            if (labelChanged)
            {
                if (label != null)
                {
                    Color c = s.textColor;
                    c.a = s.textColor.a * opacity;
                    label.color = c;
                }
                if (_outlineActive && outlineLabel != null)
                {
                    Color o = s.outlineColor;
                    o.a = s.outlineColor.a * opacity;
                    outlineLabel.color = o;
                }
                _appliedOpacity = opacity;
                _coloursApplied = true;
            }

            if (_accentVisible && _accentRenderer != null && _accentMaterial != null &&
                (!_accentColourApplied || _accentAppliedRole != _role || Mathf.Abs(opacity - _appliedAccentAlpha) >= OpacityWriteEpsilon))
            {
                float accentOpacity = s.accentOpacity;
                if (float.IsNaN(accentOpacity) || float.IsInfinity(accentOpacity) || accentOpacity < 0f) accentOpacity = NameplateStyle.AccentMaxOpacity;
                else if (accentOpacity > 1f) accentOpacity = 1f;
                Color ac = AccentColor(_role);
                ac.a = opacity * accentOpacity;
                if (_accentMaterial.HasProperty("_Color")) _accentMaterial.SetColor("_Color", ac);
                _accentAppliedRole = _role;
                _appliedAccentAlpha = opacity;
                _accentColourApplied = true;
            }
        }

        private static Color AccentColor(NameplateRole role)
        {
            NameplateAccent a = NameplateStyle.AccentFor(role);
            return new Color(a.R, a.G, a.B, a.A);
        }

        private void PlaceAndBillboard(Vector3 anchorPos, Vector3 viewerPos, float dx, float dz, NameplateSettings s)
        {
            Transform t = transform;

            if (!_hasLastAnchorPosition || anchorPos != _lastAnchorPosition)
            {
                t.position = anchorPos;
                _lastAnchorPosition = anchorPos;
                _hasLastAnchorPosition = true;
            }

            float yaw = NameplateVisibility.YawDegrees(viewerPos.x, viewerPos.z, anchorPos.x, anchorPos.z);
            float horizontal = (float)Math.Sqrt(dx * dx + dz * dz);
            float pitch = NameplateVisibility.PitchDegrees(viewerPos.y, anchorPos.y, horizontal, s.maxPitchDegrees);
            if (!_hasLastAngles ||
                Mathf.Abs(yaw - _lastYaw) > AngleWriteEpsilon ||
                Mathf.Abs(pitch - _lastPitch) > AngleWriteEpsilon)
            {
                t.rotation = Quaternion.Euler(pitch, yaw, 0f);
                _lastYaw = yaw;
                _lastPitch = pitch;
                _hasLastAngles = true;
            }

            // Keep the label's world size constant even when the character root is scaled (exact for uniform scale),
            // multiplied by the eased proximity scale (0.92 -> 1.0 over the fade band).
            float labelScale = s.labelScale;
            if (!(labelScale > 0f) || float.IsInfinity(labelScale)) labelScale = NameplateSettings.DefaultLabelScale;
            float ease = _easeScale;
            if (!(ease > 0f) || float.IsNaN(ease) || float.IsInfinity(ease)) ease = 1f;
            float effectiveScale = labelScale * ease;
            Transform parent = t.parent;
            Vector3 parentScale = parent != null ? parent.lossyScale : Vector3.one;
            if (!_hasLastParentScale || parentScale != _lastParentScale || effectiveScale != _lastLabelScale)
            {
                _lastParentScale = parentScale;
                _lastLabelScale = effectiveScale;
                _hasLastParentScale = true;
                ApplyConstantWorldScale(parentScale, effectiveScale);
            }
        }

        private void ApplyConstantWorldScale(Vector3 parentScale, float scale)
        {
            transform.localScale = new Vector3(
                parentScale.x != 0f ? scale / parentScale.x : scale,
                parentScale.y != 0f ? scale / parentScale.y : scale,
                parentScale.z != 0f ? scale / parentScale.z : scale);
        }

        // ---- viewer ----

        private bool ResolveViewer()
        {
            // Detect serialized-field changes made at runtime without the property setters (Inspector edits).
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
                else if (settings != null && settings.useMainCameraIfNoTarget)
                {
                    if (_cachedMainCamera == null)
                    {
                        _cachedMainCamera = Camera.main;
                        _nextMainCameraRetryTime = Time.unscaledTime + NameplateSettings.DefaultViewerRetrySeconds;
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
                // No viewer yet (e.g. the main camera spawned later): retry Camera.main at most every 0.5 s.
                if (viewCamera == null && playerOverride == null && settings != null && settings.useMainCameraIfNoTarget &&
                    Time.unscaledTime >= _nextMainCameraRetryTime)
                {
                    _nextMainCameraRetryTime = Time.unscaledTime + NameplateSettings.DefaultViewerRetrySeconds;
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

        private Transform ResolveOwner()
        {
            if (characterRoot != null) return characterRoot;
            Transform t = transform;
            return t.parent != null ? t.parent : t;
        }

        private bool IsOwnBody(Transform viewer)
        {
            Transform owner = ResolveOwner();
            if (viewer == null || owner == null) return false;
            // First-person camera (child of the player root) or the player root itself as viewer.
            if (viewer == owner || viewer.IsChildOf(owner)) return true;
            // The label belongs to the player object (or something under the player override).
            if (playerOverride != null && (owner == playerOverride || owner.IsChildOf(playerOverride))) return true;
            return false;
        }

        private Vector3 ViewerForward()
        {
            if (_viewerCamera != null) return _viewerCamera.transform.forward;
            if (_viewerTransform != null) return _viewerTransform.forward;
            return Vector3.forward;
        }

        private Vector3 CurrentAnchorPosition()
        {
            if (headAnchor != null) return headAnchor.position;
            Transform owner = ResolveOwner();
            float h = settings != null ? settings.heightAboveRootMeters : NameplateSettings.DefaultHeightAboveRootMeters;
            if (float.IsNaN(h) || float.IsInfinity(h)) h = NameplateSettings.DefaultHeightAboveRootMeters;
            Vector3 p = owner.position;
            return new Vector3(p.x, p.y + h, p.z);
        }

        private void SetRenderersEnabled(bool on)
        {
            if (_labelRenderer != null) _labelRenderer.enabled = on;
            if (_outlineRenderer != null) _outlineRenderer.enabled = on && _outlineActive;
            if (_accentRenderer != null) _accentRenderer.enabled = on && _accentVisible && _accentMaterial != null;
        }
    }
}
