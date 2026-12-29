using System;
using Underlord.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// T-04 — HUD law-status chip (wanted / jail / wake line): a runtime-built HUD pill (pure layer
    /// 0, read-only, zero serialized fields) on the always-active HUD_Canvas next to HudController /
    /// WorldCycleHud / HotbarHudUI (SceneWiringBuilder: Add&lt;LawStatusHudUI&gt;(hud, ctx)) — or
    /// anywhere: when the component has no Canvas ancestor it builds its own ScreenSpaceOverlay
    /// canvas child (sort 100, 1920×1080, match 0.5), like HotbarHudUI.
    ///
    /// Placement (1920×1080 reference): right-aligned under HUD_PhaseChip — top-right anchor /
    /// pivot, anchoredPosition (-24, -200), 420 × 40 (HUD_DayClock -24,-24 600×64; HUD_Cycle -24,
    /// -100 600×44; HUD_PhaseChip -24,-156 120×30; HUD_Toast is top-centre x 510..1410 at y -164,
    /// so the chip at x 1476..1896 never overlaps). No prefab nodes needed (Mika not required).
    ///
    ///   HUD_LawChip        ui_pill #14110F α0.92, 420 × 40
    ///     HUD_LawChip_Icon 22 × 22 sprite via IconSprites (wanted / wanted_dead_or_alive / jail /
    ///                      heat), tinted with the tone; hidden when the sprite is missing
    ///     HUD_LawChip_Text 18 Bold left, tinted with the tone (muted / amber #FFD27A / red
    ///                      #FF9A8C) — copy + tone + visibility from the pure LawStatusFormat
    ///
    /// Visibility: collapsed (HUD_LawChip inactive, IsVisible == false) while there is no game /
    /// state, or LawStatusFormat.Visible(state, heat, jailedUntilTick, tick) is false (clear with
    /// Heat below 25 and not jailed). Read-only: pulls GameManager.InvestigationState /
    /// InvestigationHeat / WantedUntilTick / JailUntilTick / State.tickIndex; never writes
    /// WorldState, takes no input, never touches Time.timeScale, never registers with
    /// UIScreenStack, never joins WorldTicker.pauseWhileOpen (pure HUD layer).
    ///
    /// Refresh: RefreshNow() pulls the data once; Update throttles to RefreshInterval (0.25 s,
    /// unscaled time); OnEnable subscribes GameEvents.OnStateReplaced / OnWorldEvent /
    /// OnTimeChanged / OnHeatChanged → immediate refresh (OnDisable unsubscribes and collapses).
    ///
    /// AAA micro-polish (HeatPulseFormat): when InvestigationHeat rises or the law tier escalates
    /// (clear -> investigating -> wanted -> wanted_dead_or_alive / under_arrest) the label (and the
    /// icon tint) plays one deterministic 0.6 s pulse — colour lerps from the tone colour toward
    /// hot red and localScale breathes 1 + 0.05 * pulse (peak at 0.12 s), settling back to the
    /// exact tone colour and scale 1. No pulse on a decrease or steady value; a new escalation
    /// restarts it cleanly; state replaced / hidden / no game only re-baseline. Skips the pulse
    /// while Time.timeScale &lt;= 0 and under reduced motion (AccessibilityState.CameraBob == false);
    /// ticks pulse frames on Time.unscaledDeltaTime alongside the existing 0.25 s refresh. No node
    /// names, anchors or rects change (only colour + localScale on HUD_LawChip_Text / _Icon).
    ///
    /// AAA Wave 4 — screen-edge law vignette (ScreenEdgePulseFormat): a second runtime-built node,
    /// HUD_EdgePulse, is a full-stretch Image with a lazily generated 64x64 radial alpha texture
    /// (transparent centre out to 55 % radius, smoothstep to full at the screen edge; one static
    /// Texture2D + Sprite shared by every instance, the Image is tinted white). It is a DIRECT child
    /// of the same parent as HUD_LawChip (HUD_Canvas when attached as wired) and FIRST sibling, so
    /// it draws beneath the HUD widgets and above the world; its name starts with "HUD_" so
    /// HudTitleGate fades it (CanvasGroup alpha 0) whenever a full screen / title / character select
    /// is up, without any gate reference here. The Image is raycastTarget = false and the root
    /// carries a CanvasGroup (alpha 1, interactable / blocksRaycasts off) that this script never
    /// changes — the gate records and restores those exact values. Tier 1 investigating paints a
    /// thin steady cool blue (0.05..0.08 by heat); wanted / wanted_dead_or_alive breathe crimson at
    /// 1.0 Hz, under_arrest breathes cool blue at 1.2 Hz (both inside 0.10..0.16); a tier escalation
    /// into wanted or above (or a fresh under_arrest) restarts a 0.5 s flush from 0.35 alpha that
    /// decays into the breathing body; clear = 0 and the root is set inactive. Ticks once in the
    /// existing Update (unscaled dt, same tick as TickHeatPulse), skips everything and hides the
    /// root while Time.timeScale &lt;= 0, snaps to the steady faint alpha (no breathing, no flush)
    /// under reduced motion (AccessibilityState.CameraBob == false), and writes the Image colour /
    /// active state only when alpha or tint moved by more than 0.002 (no per-frame allocations,
    /// no work once settled). Node names, anchors and rects of every other node are untouched.
    /// Shared gradient lifetime: the static Texture2D + Sprite carry HideFlags.HideAndDontSave and
    /// are reference-counted (_edgeUsers, one count per live LawStatusHudUI that acquired them);
    /// OnDestroy releases this instance's count and only when the LAST live instance dies destroys
    /// both (Destroy while playing, DestroyImmediate otherwise) and nulls the static refs, so a
    /// second live instance (or a scene reload) is never left holding destroyed assets — the next
    /// instance rebuilds them lazily.
    ///
    /// UNITY-UNVERIFIED (no Editor here): real rendered layout/slicing, play-mode behaviour, and
    /// EventSystem/legacy input are validated only by the real-DLL csc compile (UL.UI) + the pure
    /// LawStatusFormat tests + the offline harness with the real Core.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/Law Status HUD")]
    public sealed class LawStatusHudUI : MonoBehaviour
    {
        // ------------------------------------------------------------------ layout constants (1920×1080 reference)

        public const string RootName = "HUD_LawChip";
        public const string IconNodeName = "HUD_LawChip_Icon";
        public const string TextNodeName = "HUD_LawChip_Text";
        public const string OwnCanvasName = "HUD_LawChip_Canvas";
        public const string EdgeRootName = "HUD_EdgePulse";
        public const string EdgeTextureName = "HUD_EdgePulse_Gradient";
        public const string EdgeSpriteName = "HUD_EdgePulse_Sprite";
        public const int EdgeTextureSize = 64;
        public const float EdgeInnerRadius = 0.55f;
        public const float EdgeAlphaEpsilon = 0.002f;

        public const float ChipWidth = 420f;
        public const float ChipHeight = 40f;
        public const float ChipMarginRight = 24f;
        public const float ChipTopY = -200f;
        public const float IconSize = 22f;
        public const float IconInsetX = 14f;
        public const float TextOffsetX = 46f;
        public const float PanelAlpha = 0.92f;
        public const float RefreshInterval = 0.25f;

        // ------------------------------------------------------------------ runtime-built nodes

        private RectTransform _rootRect;
        private GameObject _root;
        private Image _pill;
        private Image _icon;
        private Text _label;
        private Transform _parentOverride;
        private GameObject _edgeRoot;
        private Image _edgeImage;

        // ------------------------------------------------------------------ state

        private bool _built;
        private bool _subscribed;
        private bool _visible;
        private float _timer;
        private string _chipText = "";
        private string _wakeLine = "";
        private string _iconId = "";
        private LawChipTone _tone = LawChipTone.Muted;
        private Color _tint = UiKit.Muted;
        private bool _hasPulseBaseline;
        private int _lastPulseHeat;
        private int _lastPulseTier;
        private bool _pulseActive;
        private float _pulseElapsed;
        private bool _edgeApplied;
        private int _edgeTier;
        private float _edgeHeat01;
        private float _edgeClock;
        private float _edgeFlushElapsed = ScreenEdgePulseFormat.FlushSeconds;
        private float _edgeAppliedR;
        private float _edgeAppliedG;
        private float _edgeAppliedB;
        private float _edgeAppliedA;
        private bool _edgeAcquired;
        private static Texture2D _edgeTexture;
        private static Sprite _edgeSprite;
        private static int _edgeUsers;

        // ------------------------------------------------------------------ read-outs

        /// <summary>True while HUD_LawChip is shown (hidden when clear below 25 Heat / no game).</summary>
        public bool IsVisible { get { return _visible; } }

        /// <summary>Text currently in HUD_LawChip_Text ("Heat 34" / "WANTED · until 04:00" / ...); "" when hidden.</summary>
        public string ChipText { get { return _chipText; } }

        /// <summary>Wake line while jailed ("You wake at 07:00 — 4 h left"), "" otherwise.</summary>
        public string WakeLine { get { return _wakeLine; } }

        /// <summary>Tone of the current chip line (Muted / Amber / Red).</summary>
        public LawChipTone Tone { get { return _tone; } }

        /// <summary>Icon id currently requested ("" when hidden).</summary>
        public string IconId { get { return _iconId; } }

        /// <summary>HUD_LawChip root (null before the first refresh).</summary>
        public GameObject ChipRoot { get { return _root; } }

        /// <summary>HUD_LawChip RectTransform (top-right anchor/pivot, (-24, -200), 420 × 40).</summary>
        public RectTransform ChipRect { get { return _rootRect; } }

        /// <summary>True when the runtime chip was built in code.</summary>
        public bool UsesRuntimeChip { get { return _built; } }

        /// <summary>True while the 0.6 s heat / wanted escalation pulse is playing (label + icon colour/scale).</summary>
        public bool PulseActive { get { return _pulseActive; } }

        /// <summary>True while the HUD_EdgePulse vignette root is shown (non-zero edge alpha).</summary>
        public bool EdgePulseActive { get { return _edgeApplied; } }

        /// <summary>Edge alpha last written to HUD_EdgePulse (0 when hidden).</summary>
        public float EdgeAlpha { get { return _edgeApplied ? _edgeAppliedA : 0f; } }

        /// <summary>Law tier the vignette is currently driven by (0 clear .. 4 under_arrest).</summary>
        public int EdgeTier { get { return _edgeTier; } }

        /// <summary>HUD_EdgePulse root (null before the first refresh).</summary>
        public GameObject EdgeRoot { get { return _edgeRoot; } }

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            EnsureBuilt();
            RefreshNow();
        }

        private void OnEnable()
        {
            Subscribe();
            RefreshNow();
        }

        private void OnDisable()
        {
            Unsubscribe();
            CancelHeatPulse();
            ResetPulseBaseline();
            SetVisible(false);
            _chipText = "";
            _wakeLine = "";
            _iconId = "";
        }

        private void OnDestroy()
        {
            Unsubscribe();
            if (_root != null)
            {
                if (Application.isPlaying) Destroy(_root);
                _root = null;
            }
            if (_edgeRoot != null)
            {
                if (Application.isPlaying) Destroy(_edgeRoot);
                _edgeRoot = null;
            }
            _edgeImage = null;
            ReleaseEdgeAssets();
        }

        /// <summary>
        /// Releases this instance's claim on the shared edge gradient. The static Sprite + Texture2D
        /// (HideFlags.HideAndDontSave) are destroyed and their refs nulled only when the last live
        /// instance goes away; a second live HUD keeps them. Idempotent; safe outside play mode.
        /// </summary>
        private void ReleaseEdgeAssets()
        {
            if (!_edgeAcquired) return;
            _edgeAcquired = false;
            _edgeUsers--;
            if (_edgeUsers > 0) return;
            _edgeUsers = 0;
            if (_edgeSprite != null)
            {
                DestroyShared(_edgeSprite);
                _edgeSprite = null;
            }
            if (_edgeTexture != null)
            {
                DestroyShared(_edgeTexture);
                _edgeTexture = null;
            }
        }

        private static void DestroyShared(UnityEngine.Object asset)
        {
            if (asset == null) return;
            if (Application.isPlaying) Destroy(asset);
            else DestroyImmediate(asset);
        }

        private void Update()
        {
            _timer += Time.unscaledDeltaTime;
            if (_timer >= RefreshInterval) RefreshNow();
            TickHeatPulse();
            TickEdgePulse();
        }

        // ------------------------------------------------------------------ public API

        /// <summary>Optional parent for the built chip (null = this transform). Call before the first refresh.</summary>
        public void Configure(Transform parent)
        {
            if (parent != null && !ReferenceEquals(parent, transform)) _parentOverride = parent;
        }

        /// <summary>
        /// Re-reads the law state from GameManager.Instance and repaints HUD_LawChip (text, tone,
        /// icon, visibility), collapsing the chip when clear below the heat threshold / no game.
        /// Never throws; resets the 0.25 s refresh timer.
        /// </summary>
        public void RefreshNow()
        {
            _timer = 0f;
            EnsureBuilt();
            if (_root == null) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Config == null)
            {
                ResetPulseBaseline();
                CancelHeatPulse();
                Apply(false, "", LawChipTone.Muted, "");
                return;
            }
            string state = gm.InvestigationState;
            int heat = gm.InvestigationHeat;
            long tick = gm.State.tickIndex;
            long wantedUntil = gm.WantedUntilTick;
            long jailedUntil = gm.JailUntilTick;
            string effective = LawStatusFormat.EffectiveState(state, jailedUntil, tick);
            int tier = HeatPulseFormat.StateTier(effective);
            SetEdgeState(tier, heat);
            bool visible = LawStatusFormat.Visible(state, heat, jailedUntil, tick);
            if (!visible)
            {
                // Hidden while clear below the heat threshold; keep the baseline so the chip pulses
                // when it first appears on a heat rise, but never play a pulse while hidden.
                CancelHeatPulse();
                RecordPulseBaseline(heat, tier);
                Apply(false, "", LawChipTone.Muted, "");
                return;
            }
            if (_hasPulseBaseline && HeatPulseFormat.ShouldPulse(_lastPulseHeat, heat, _lastPulseTier, tier))
            {
                if (!UiTransitionFormat.ReducedMotion(AccessibilityState.CameraBob) && Time.timeScale > 0f) StartHeatPulse();
                else CancelHeatPulse();
            }
            else if (_hasPulseBaseline && (heat < _lastPulseHeat || tier < _lastPulseTier))
            {
                CancelHeatPulse();
            }
            if (_hasPulseBaseline && Time.timeScale > 0f && ScreenEdgePulseFormat.ShouldFlush(_lastPulseTier, tier))
            {
                _edgeFlushElapsed = 0f;
            }
            RecordPulseBaseline(heat, tier);
            string text = LawStatusFormat.ChipText(state, heat, wantedUntil, jailedUntil, tick, gm.Config);
            LawChipTone tone = LawStatusFormat.ToneFor(state, jailedUntil, tick);
            string iconId = LawStatusFormat.IconIdFor(effective);
            Apply(true, text, tone, iconId);
        }

        // ------------------------------------------------------------------ events

        private void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            GameEvents.OnStateReplaced += HandleStateReplaced;
            GameEvents.OnWorldEvent += HandleWorldEvent;
            GameEvents.OnTimeChanged += HandleTimeChanged;
            GameEvents.OnHeatChanged += HandleHeatChanged;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnWorldEvent -= HandleWorldEvent;
            GameEvents.OnTimeChanged -= HandleTimeChanged;
            GameEvents.OnHeatChanged -= HandleHeatChanged;
        }

        private void HandleStateReplaced() { CancelHeatPulse(); ResetPulseBaseline(); RefreshNow(); }
        private void HandleWorldEvent(WorldEvent worldEvent) { RefreshNow(); }
        private void HandleTimeChanged(long tick) { RefreshNow(); }
        private void HandleHeatChanged(string cityId, int heat) { RefreshNow(); }

        // ------------------------------------------------------------------ build (runtime uGUI, UiKit)

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            Transform parent = _parentOverride != null ? _parentOverride : transform;
            if (parent.GetComponentInParent<Canvas>() == null)
            {
                GameObject canvasGo = new GameObject(OwnCanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvasGo.transform.SetParent(parent, false);
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                if (canvas != null)
                {
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.sortingOrder = 100;
                }
                CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1920f, 1080f);
                    scaler.matchWidthOrHeight = 0.5f;
                }
                parent = canvasGo.transform;
            }

            Color pillColor = new Color(UiKit.Panel.r, UiKit.Panel.g, UiKit.Panel.b, PanelAlpha);
            Image pill = UiKit.MakeSizedImage(parent, RootName, UiKit.Pill(), pillColor,
                1f, 1f, 1f, 1f, -ChipMarginRight, ChipTopY, ChipWidth, ChipHeight, false);
            _root = pill.gameObject;
            _pill = pill;
            _rootRect = UiKit.RectOf(_root);

            _icon = UiKit.MakeSizedImage(pill.transform, IconNodeName, null, UiKit.Amber,
                0f, 0.5f, 0f, 0.5f, IconInsetX, 0f, IconSize, IconSize, false);
            SetActiveSafe(_icon.gameObject, false);

            _label = UiKit.MakeText(pill.transform, TextNodeName, "", 18, UiKit.Amber, true, TextAnchor.MiddleLeft,
                0f, 0.5f, 0f, 0.5f, TextOffsetX, 0f, ChipWidth - TextOffsetX - 12f, 28f);
            SetActiveSafe(_root, false);

            EnsureEdgeBuilt(parent);
        }

        /// <summary>
        /// Lazily builds the single HUD_EdgePulse Image (+ CanvasGroup) under the same parent as the
        /// chip. Called once from EnsureBuilt; the gradient Texture2D + Sprite are static and shared.
        /// </summary>
        private void EnsureEdgeBuilt(Transform parent)
        {
            if (_edgeRoot != null || parent == null) return;
            Sprite sprite = AcquireEdgeSprite();
            if (sprite == null) return;
            if (!_edgeAcquired)
            {
                _edgeAcquired = true;
                _edgeUsers++;
            }
            Image edge = UiKit.MakeStretchedImage(parent, EdgeRootName, sprite, new Color(0f, 0f, 0f, 0f), false);
            if (edge == null) return;
            edge.raycastTarget = false;
            _edgeRoot = edge.gameObject;
            _edgeImage = edge;
            CanvasGroup group = _edgeRoot.GetComponent<CanvasGroup>();
            if (group == null) group = _edgeRoot.AddComponent<CanvasGroup>();
            if (group != null)
            {
                group.alpha = 1f;
                group.interactable = false;
                group.blocksRaycasts = false;
            }
            // First sibling: draws beneath the HUD widgets, above the world; HudTitleGate still fades
            // every HUD_* direct child of the canvas regardless of sibling order.
            _edgeRoot.transform.SetAsFirstSibling();
            SetActiveSafe(_edgeRoot, false);
        }

        // ------------------------------------------------------------------ edge gradient (built once, static)

        private static Sprite AcquireEdgeSprite()
        {
            if (_edgeSprite != null) return _edgeSprite;
            if (_edgeTexture == null) _edgeTexture = BuildEdgeTexture();
            if (_edgeTexture == null) return null;
            _edgeSprite = Sprite.Create(_edgeTexture, new Rect(0f, 0f, EdgeTextureSize, EdgeTextureSize), new Vector2(0.5f, 0.5f), 100f);
            _edgeSprite.name = EdgeSpriteName;
            _edgeSprite.hideFlags = HideFlags.HideAndDontSave;
            return _edgeSprite;
        }

        /// <summary>
        /// 64x64 RGBA radial vignette: alpha 0 inside EdgeInnerRadius (0.55) of the half-diagonal,
        /// smoothstep to 255 at the inscribed edge (corners clamp at 255); RGB white so the Image
        /// colour tints it. Built once and shared.
        /// </summary>
        private static Texture2D BuildEdgeTexture()
        {
            Texture2D tex = new Texture2D(EdgeTextureSize, EdgeTextureSize, TextureFormat.RGBA32, false);
            tex.name = EdgeTextureName;
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color32[] pixels = new Color32[EdgeTextureSize * EdgeTextureSize];
            for (int y = 0; y < EdgeTextureSize; y++)
            {
                float v = ((y + 0.5f) / EdgeTextureSize) * 2f - 1f;
                for (int x = 0; x < EdgeTextureSize; x++)
                {
                    float u = ((x + 0.5f) / EdgeTextureSize) * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    float t = Mathf.Clamp01((d - EdgeInnerRadius) / (1f - EdgeInnerRadius));
                    float a = t * t * (3f - 2f * t);
                    pixels[y * EdgeTextureSize + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        // ------------------------------------------------------------------ apply

        private void Apply(bool visible, string text, LawChipTone tone, string iconId)
        {
            _chipText = visible ? (text ?? "") : "";
            _tone = visible ? tone : LawChipTone.Muted;
            _iconId = visible ? (iconId ?? "") : "";
            _tint = ToneColor(_tone);
            float pulse = _pulseActive ? HeatPulseFormat.Pulse(_pulseElapsed, HeatPulseFormat.PulseDuration) : 0f;
            Color tint = pulse > 0f ? Color.Lerp(_tint, UiKit.Red, pulse) : _tint;
            float scale = pulse > 0f ? HeatPulseFormat.Scale01(pulse) : 1f;
            if (_label != null)
            {
                if (_label.text != _chipText) _label.text = _chipText;
                _label.color = tint;
                _label.rectTransform.localScale = new Vector3(scale, scale, 1f);
            }
            if (_icon != null)
            {
                bool hasIcon = false;
                if (visible && !string.IsNullOrEmpty(_iconId) && IconSprites.Has(_iconId))
                {
                    IconSprites.Apply(_icon, _iconId, tint, IconSize);
                    hasIcon = true;
                }
                _icon.rectTransform.localScale = new Vector3(scale, scale, 1f);
                SetActiveSafe(_icon.gameObject, hasIcon);
            }
            SetVisible(visible);
            UpdateWake();
        }

        // ------------------------------------------------------------------ heat / wanted pulse

        private void RecordPulseBaseline(int heat, int tier)
        {
            _hasPulseBaseline = true;
            _lastPulseHeat = heat;
            _lastPulseTier = tier;
        }

        private void ResetPulseBaseline()
        {
            _hasPulseBaseline = false;
            _lastPulseHeat = 0;
            _lastPulseTier = 0;
            ResetEdgeState();
        }

        // ------------------------------------------------------------------ screen-edge law vignette

        private void SetEdgeState(int tier, int heat)
        {
            if (tier != _edgeTier)
            {
                _edgeTier = tier;
                _edgeClock = 0f;
            }
            _edgeHeat01 = HeatPulseFormat.Clamp01(heat / (float)LawStatusFormat.MaxHeat);
        }

        private void ResetEdgeState()
        {
            _edgeTier = 0;
            _edgeHeat01 = 0f;
            _edgeClock = 0f;
            _edgeFlushElapsed = ScreenEdgePulseFormat.FlushSeconds;
            HideEdge();
        }

        private void HideEdge()
        {
            if (!_edgeApplied) return;
            _edgeApplied = false;
            _edgeAppliedA = 0f;
            _edgeAppliedR = 0f;
            _edgeAppliedG = 0f;
            _edgeAppliedB = 0f;
            SetActiveSafe(_edgeRoot, false);
        }

        /// <summary>
        /// One cheap per-frame tick for HUD_EdgePulse. Hidden (and no work) while timeScale &lt;= 0 or
        /// tier is clear; reduced motion holds the steady faint alpha (no clock / flush advance);
        /// otherwise advances the unscaled breathing clock and the flush clock, evaluates
        /// ScreenEdgePulseFormat and writes the Image colour / active state only on change (&gt; 0.002).
        /// </summary>
        private void TickEdgePulse()
        {
            if (_edgeImage == null) return;
            if (Time.timeScale <= 0f || _edgeTier <= 0)
            {
                HideEdge();
                return;
            }
            bool reduced = UiTransitionFormat.ReducedMotion(AccessibilityState.CameraBob);
            EdgePulse pulse = ScreenEdgePulseFormat.Evaluate(_edgeTier, _edgeClock, _edgeHeat01, _edgeFlushElapsed, reduced);
            ApplyEdge(pulse);
            if (!reduced)
            {
                float dt = Time.unscaledDeltaTime;
                if (!float.IsNaN(dt) && dt > 0f)
                {
                    _edgeClock += dt;
                    if (_edgeFlushElapsed < ScreenEdgePulseFormat.FlushSeconds) _edgeFlushElapsed += dt;
                }
            }
        }

        private void ApplyEdge(EdgePulse pulse)
        {
            if (pulse.A <= 0f)
            {
                HideEdge();
                return;
            }
            if (_edgeApplied
                && Mathf.Abs(pulse.A - _edgeAppliedA) <= EdgeAlphaEpsilon
                && Mathf.Abs(pulse.R - _edgeAppliedR) <= EdgeAlphaEpsilon
                && Mathf.Abs(pulse.G - _edgeAppliedG) <= EdgeAlphaEpsilon
                && Mathf.Abs(pulse.B - _edgeAppliedB) <= EdgeAlphaEpsilon)
            {
                return;
            }
            _edgeApplied = true;
            _edgeAppliedR = pulse.R;
            _edgeAppliedG = pulse.G;
            _edgeAppliedB = pulse.B;
            _edgeAppliedA = pulse.A;
            _edgeImage.color = new Color(pulse.R, pulse.G, pulse.B, pulse.A);
            SetActiveSafe(_edgeRoot, true);
        }

        private void StartHeatPulse()
        {
            _pulseActive = true;
            _pulseElapsed = 0f;
        }

        private void CancelHeatPulse()
        {
            if (!_pulseActive) return;
            _pulseActive = false;
            _pulseElapsed = HeatPulseFormat.PulseDuration;
            ApplyPulseVisual(0f);
        }

        private void TickHeatPulse()
        {
            if (!_pulseActive) return;
            if (UiTransitionFormat.ReducedMotion(AccessibilityState.CameraBob) || Time.timeScale <= 0f)
            {
                CancelHeatPulse();
                return;
            }
            float dt = Time.unscaledDeltaTime;
            if (float.IsNaN(dt) || dt <= 0f) return;
            _pulseElapsed += dt;
            if (_pulseElapsed >= HeatPulseFormat.PulseDuration)
            {
                CancelHeatPulse();
                return;
            }
            ApplyPulseVisual(HeatPulseFormat.Pulse(_pulseElapsed, HeatPulseFormat.PulseDuration));
        }

        private void ApplyPulseVisual(float pulse)
        {
            float amount = HeatPulseFormat.Clamp01(pulse);
            Color tint = amount <= 0f ? _tint : Color.Lerp(_tint, UiKit.Red, amount);
            float scale = HeatPulseFormat.Scale01(amount);
            if (_label != null)
            {
                _label.color = tint;
                _label.rectTransform.localScale = new Vector3(scale, scale, 1f);
            }
            if (_icon != null)
            {
                if (_icon.gameObject.activeSelf) _icon.color = tint;
                _icon.rectTransform.localScale = new Vector3(scale, scale, 1f);
            }
        }

        private void UpdateWake()
        {
            GameManager gm = GameManager.Instance;
            if (!_visible || gm == null || gm.State == null || gm.Config == null || !gm.IsJailed)
            {
                _wakeLine = "";
                return;
            }
            _wakeLine = LawStatusFormat.WakeLine(gm.State.tickIndex, gm.JailUntilTick, gm.Config);
        }

        private static Color ToneColor(LawChipTone tone)
        {
            switch (tone)
            {
                case LawChipTone.Amber: return UiKit.Amber;
                case LawChipTone.Red: return UiKit.Red;
                default: return UiKit.Muted;
            }
        }

        private void SetVisible(bool visible)
        {
            _visible = visible;
            SetActiveSafe(_root, visible);
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }
    }
}
