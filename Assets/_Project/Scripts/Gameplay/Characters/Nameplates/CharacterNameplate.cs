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
    ///   - opacity: NameplateVisibility.Opacity01(distance, full, show) -> 1 inside 4 m, linear fade to 0 at 6 m, hidden beyond.
    ///     onlyWhenPlayerClose = false forces opacity 1 while a viewer exists.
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

        /// <summary>Current opacity 0..1 (0 while hidden).</summary>
        public float Opacity { get { return _opacity; } }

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
            Evaluate();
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
            _hasLastAngles = false;
            if (_renderersOn)
            {
                _renderersOn = false;
                SetRenderersEnabled(false);
            }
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

        // ---- text ----

        private bool SetTextInternal(string displayName)
        {
            string text = displayName == null ? string.Empty : displayName.Trim();
            if (string.Equals(text, _text, StringComparison.Ordinal)) return false;
            _text = text;
            _hasText = text.Length > 0;
            if (label != null) label.text = text;
            if (outlineLabel != null) outlineLabel.text = text;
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

            float opacity = s.onlyWhenPlayerClose
                ? NameplateVisibility.Opacity01(distance, s.fullOpacityDistanceMeters, s.showDistanceMeters)
                : 1f;
            if (opacity <= 0f)
            {
                HideNow(distance);
                return;
            }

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
            if (!_renderersOn)
            {
                _renderersOn = true;
                SetRenderersEnabled(true);
            }
            ApplyOpacity(opacity, s);
            PlaceAndBillboard(anchorPos, viewerPos, dx, dz, s);
        }

        private void HideNow(float distance)
        {
            _distance = distance;
            _opacity = 0f;
            _visible = false;
            if (_renderersOn)
            {
                _renderersOn = false;
                SetRenderersEnabled(false);
            }
        }

        private void ApplyOpacity(float opacity, NameplateSettings s)
        {
            if (_coloursApplied && Mathf.Abs(opacity - _appliedOpacity) < OpacityWriteEpsilon) return;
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

            // Keep the label's world size constant even when the character root is scaled (exact for uniform scale).
            float labelScale = s.labelScale;
            if (!(labelScale > 0f) || float.IsInfinity(labelScale)) labelScale = NameplateSettings.DefaultLabelScale;
            Transform parent = t.parent;
            Vector3 parentScale = parent != null ? parent.lossyScale : Vector3.one;
            if (!_hasLastParentScale || parentScale != _lastParentScale || labelScale != _lastLabelScale)
            {
                _lastParentScale = parentScale;
                _lastLabelScale = labelScale;
                _hasLastParentScale = true;
                ApplyConstantWorldScale(parentScale, labelScale);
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
        }
    }
}
