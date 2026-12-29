using Underlord.Core;
using Underlord.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Pour / shake minigame HUD (T-013; docs/art/minigames.md sections 3 and 5):
    ///   - keycap prompt: "X + HOLD TO POUR" while MixStation.Prompt == Pour, "S + TAP TO SHAKE" while Shake, hidden otherwise;
    ///   - three ingredient pips that light left to right during the pour states;
    ///   - the SWEET SPOT meter (miss | good | perfect | good | miss bands, moving needle) while Shaking;
    ///   - the result stamp ("PERFECT x1.2" / "GOOD x1.0" / "MISS x0.8") for 0.8 s after the lock;
    ///   - optional fill readout ("Fill 72%") during the pour states.
    ///
    /// Tactile polish pass (visual only, unscaled time, no per-frame allocations/strings):
    ///   - sweet-spot hit feedback: the stamp's first frame starts a lock flash (MixFeel.Flash01):
    ///     Perfect = amber flash on the perfect band (good bands at 35%) + 10% scale pulse on the
    ///     bar and stamp; Good = cream flash on the good bands (perfect at 40%) + 5% pulse; Miss =
    ///     red flash on the miss bands + damped 5 deg / 10 Hz wobble of the bar and stamp (MixFeel.
    ///     WobbleDegrees). The meter stays visible through the flash (it would otherwise hide on
    ///     the same frame the state turns Ready) and hides again when the flash ends unless the
    ///     station is Shaking. Base band colours come from SweetSpotPalette and are restored
    ///     (ApplySweetSpotPalette) when the flash ends / on HideAll.
    ///   - funny miss copy: on a Miss the stamp (still "MISS x0.8" from MinigameHudFormat.StampText)
    ///     gets a short flavour line underneath, picked deterministically by MixFeel.MissLine
    ///     (e.g. "Ugly pour — still sells."). Shown in the optional serialized flavourText node, else
    ///     in a runtime-built MG_Stamp_Flavour Text child of MG_Stamp's parent (never edits the
    ///     prefab). Perfect / Good show no flavour line (their stamp text is unchanged).
    ///   - read-outs: FlashActive, Flash01, FlashStamp, FlavourText, FlavourVisible, MeterVisibleNow.
    ///
    /// Bound to Rocco's T-012 MixStation (Underlord.Gameplay) and reads only its public members:
    ///   State, Prompt (MixPrompt), IngredientsPoured, PourFill01, ShakeNeedle01,
    ///   PerfectHalfWidth, GoodHalfWidth, ShakeResult (ShakeStamp), StampAge,
    ///   and the StateChanged event. BalanceConfig supplies the stamp numbers (x1.2 / x1.0 / x0.8)
    ///   and stamp seconds defaults. The HUD never scores the shake, never maps a marker to a
    ///   band, never computes a quality or price and never touches WorldState. Legacy uGUI
    ///   (UnityEngine.UI.Text / Image) only - no TextMeshPro.
    ///
    /// Widget lifetimes:
    ///   Empty                -> everything hidden (the generic [E] prompt is HudController's job).
    ///   BaseLoaded / Adding  -> panel + "X HOLD TO POUR" badge + 3 pips (lit = IngredientsPoured) + optional fill text; meter hidden.
    ///   Shaking              -> panel + "S TAP TO SHAKE" badge + SWEET SPOT meter; pips/fill hidden; needle follows ShakeNeedle01.
    ///   Ready                -> prompt/pips/meter hidden; the stamp stays 0.8 s (from MixStation.StampAge), then the panel hides.
    /// Leaving the minigame (Empty, or Collect / ResetStation) hides everything and drops any stamp still on screen.
    ///
    /// Subscribes MixStation.StateChanged in OnEnable (and Start), unsubscribes in OnDisable.
    /// Null references or a null station: one warning at Start, then those parts no-op (nothing throws).
    ///
    /// Compile/run not yet verified in PlayMode by this author: authored against the real
    /// MixStation.cs / Core sources and legacy uGUI.
    /// </summary>
    public sealed class MinigameHudController : MonoBehaviour
    {
        private const MixStationState NoState = (MixStationState)(-1);

        [Header("Station")]
        [Tooltip("MixStation in the scene (Underlord.Gameplay). The HUD reads its State, Prompt, IngredientsPoured, PourFill01, ShakeNeedle01, ShakeResult, StampAge and band half-widths, and listens to StateChanged.")]
        [SerializeField] private MixStation station;

        [Header("Panel root")]
        [Tooltip("MG_Panel. Shown while the station is in BaseLoaded / Adding / Shaking, or while the lock stamp is still visible.")]
        [SerializeField] private GameObject panelRoot;

        [Header("Prompt badge")]
        [SerializeField] private GameObject promptBadge;   // MG_Prompt_Badge
        [SerializeField] private Text promptKeyText;       // MG_Prompt_Badge/MG_Prompt_Key_Text ("X" / "S")
        [SerializeField] private Text promptLabelText;     // MG_Prompt_Badge/MG_Prompt_Label ("HOLD TO POUR" / "TAP TO SHAKE")

        [Header("Ingredient pips (left to right, max 3)")]
        [SerializeField] private GameObject pipsRoot;      // MG_Pips (optional; if null the pip Images are enabled/disabled directly)
        [SerializeField] private Image[] pipImages;        // MG_Pip_1 .. MG_Pip_3
        [SerializeField] private Color pipLitColor = new Color(1f, 0.75686f, 0.47059f, 1f);         // #FFC178
        [SerializeField] private Color pipEmptyColor = new Color(0.65882f, 0.58431f, 0.49804f, 1f); // #A8957F
        [Tooltip("Lit pips are drawn full height; empty pips are squashed so the count is readable without colour.")]
        [SerializeField] private float pipLitScaleY = 1f;
        [SerializeField] private float pipEmptyScaleY = 0.45f;

        [Header("SWEET SPOT meter")]
        [SerializeField] private GameObject meterRoot;     // MG_Meter
        [SerializeField] private Image meterBack;          // MG_Meter/MG_Meter_Back (rect width drives the needle travel)
        [SerializeField] private Image bandMissLeft;       // MG_Meter/MG_Meter_Band_MissL
        [SerializeField] private Image bandGoodLeft;       // MG_Meter/MG_Meter_Band_GoodL
        [SerializeField] private Image bandPerfect;        // MG_Meter/MG_Meter_Band_Perfect
        [SerializeField] private Image bandGoodRight;      // MG_Meter/MG_Meter_Band_GoodR
        [SerializeField] private Image bandMissRight;      // MG_Meter/MG_Meter_Band_MissR
        [SerializeField] private RectTransform needle;     // MG_Meter/MG_Meter_Needle (pivot x = needle travel centre)
        [SerializeField] private Text meterLabelText;      // MG_Meter/MG_Meter_Label ("SWEET SPOT")
        [Tooltip("Fallback band half-widths in 0..1 bar units, used only when no MixStation is assigned. At runtime the bands come from MixStation.PerfectHalfWidth / GoodHalfWidth so the meter shows exactly what is scored.")]
        [SerializeField] private float perfectHalfWidth01 = MinigameHudFormat.DefaultPerfectHalfWidth01;
        [SerializeField] private float goodHalfWidth01 = MinigameHudFormat.DefaultGoodHalfWidth01;
        [Tooltip("Fallback bar width in reference pixels, used only when meterBack.rect.width is not available yet.")]
        [SerializeField] private float meterWidthPx = 1190f;
        [SerializeField] private float needleY = 0f;

        [Header("Result stamp")]
        [SerializeField] private GameObject stampRoot;     // MG_Stamp (optional wrapper)
        [SerializeField] private Text stampText;           // MG_Stamp
        [SerializeField] private Color perfectStampColor = new Color(1f, 0.75686f, 0.47059f, 1f);      // #FFC178 gold
        [SerializeField] private Color goodStampColor = new Color(0.89020f, 0.82353f, 0.68235f, 1f);   // #E3D2AE cream
        [SerializeField] private Color missStampColor = new Color(0.92549f, 0.54118f, 0.48235f, 1f);   // #EC8A7B dull red
        [Tooltip("Seconds the stamp stays on screen after the lock (docs/art/minigames.md section 5: 0.8 s).")]
        [SerializeField] private float stampSeconds = MinigameHudFormat.StampSeconds;

        [Header("Hit feedback (optional; flavour text is built at runtime when left empty)")]
        [Tooltip("Optional flavour line shown under the result stamp on a Miss. Empty = a runtime MG_Stamp_Flavour Text is created under MG_Stamp's parent once.")]
        [SerializeField] private Text flavourText;
        [Tooltip("Base seed of the funny miss lines (deterministic: seed + lock count + bottles shaken).")]
        [SerializeField] private int flavourSeed = 0;

        public const string FlavourNodeName = "MG_Stamp_Flavour";
        /// <summary>Y offset (reference px, centre-anchored) of the runtime miss flavour line under the stamp centre (stamp box 720x80 at y 120).</summary>
        public const float FlavourYOffset = 66f;
        public const int FlavourFontSize = 24;

        [Header("Optional fill readout")]
        [Tooltip("MG_Fill. Shows MixStation.PourFill01 as 'Fill 72%' during the pour states; leave unassigned to skip.")]
        [SerializeField] private Text fillText;

        private MixStationState _presentedState = NoState;
        private MixPrompt _presentedPrompt = (MixPrompt)(-1);
        private int _litPips;
        private ShakeStamp _shownStamp = ShakeStamp.None;
        private bool _stampShown;
        private bool _subscribed;
        private bool _warnedMissingRefs;

        // hit feedback (visual only, unscaled clock)
        private Text _flavourText;
        private float _flashStart;
        private bool _flashActive;
        private ShakeStamp _flashStamp = ShakeStamp.None;
        private float _flash01;
        private int _lockCount;
        private string _flavourLine = "";

        // ------------------------------------------------------------------ read-outs (hit feedback)

        /// <summary>True while the lock flash / pulse / miss wobble is running (unscaled time).</summary>
        public bool FlashActive { get { return _flashActive; } }
        /// <summary>Decaying 0..1 strength of the running lock flash (0 when idle).</summary>
        public float Flash01 { get { return _flash01; } }
        /// <summary>Stamp whose lock flash is running (None when idle).</summary>
        public ShakeStamp FlashStamp { get { return _flashActive ? _flashStamp : ShakeStamp.None; } }
        /// <summary>Funny miss flavour line currently set ("" for Perfect / Good / no stamp).</summary>
        public string FlavourText { get { return _flavourLine ?? ""; } }
        /// <summary>True while the miss flavour line node is showing.</summary>
        public bool FlavourVisible { get { return _flavourLine.Length > 0 && _flavourText != null && _flavourText.gameObject.activeSelf; } }
        /// <summary>Runtime / wired flavour line node (null before the first Miss with a stampText to hang it under).</summary>
        public RectTransform FlavourRect { get { return _flavourText != null ? _flavourText.rectTransform : null; } }
        /// <summary>True while MG_Meter (meterRoot) is active — stays on through the lock flash.</summary>
        public bool MeterVisibleNow { get { return meterRoot != null && meterRoot.activeSelf; } }
        /// <summary>Number of lock flashes started (one per new result stamp shown).</summary>
        public int LockFlashCount { get { return _lockCount; } }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            Subscribe();
            AccessibilityState.Changed += ApplySweetSpotPalette;
            ApplyStaticText();
            ApplyBandGeometry();
            ApplySweetSpotPalette();
            SyncNow();
        }

        private void Start()
        {
            WarnMissingRefsOnce();
            // Idempotent: covers a station assigned after OnEnable, and re-asserts the static bits.
            Subscribe();
            ApplyStaticText();
            ApplyBandGeometry();
            ApplySweetSpotPalette();
            SyncNow();
        }

        private void OnDisable()
        {
            AccessibilityState.Changed -= ApplySweetSpotPalette;
            Unsubscribe();
            HideAll();
        }

        /// <summary>
        /// Access tab (Phase 4): colours the SWEET SPOT meter from SweetSpotPalette.For(AccessibilityState.SweetSpotMode)
        /// — bandPerfect = sweet spot (amber #FFD27A / white #FFFFFF / cyan #3FD0FF), bandGoodLeft/Right = good
        /// bands, bandMissLeft/Right = miss bands, meterBack = the track backing (#1C1815 / #000000 / #0F0D0C).
        /// Runs in OnEnable, Start and on AccessibilityState.Changed; geometry stays owned by ApplyBandGeometry.
        /// </summary>
        private void ApplySweetSpotPalette()
        {
            SweetSpotColors p = SweetSpotPalette.For(AccessibilityState.SweetSpotMode);
            SetImageColor(bandPerfect, p.SweetR, p.SweetG, p.SweetB, p.SweetA);
            SetImageColor(bandGoodLeft, p.GoodR, p.GoodG, p.GoodB, p.GoodA);
            SetImageColor(bandGoodRight, p.GoodR, p.GoodG, p.GoodB, p.GoodA);
            SetImageColor(bandMissLeft, p.MissR, p.MissG, p.MissB, p.MissA);
            SetImageColor(bandMissRight, p.MissR, p.MissG, p.MissB, p.MissA);
            SetImageColor(meterBack, p.TrackR, p.TrackG, p.TrackB, p.TrackA);
        }

        private static void SetImageColor(Image image, float r, float g, float b, float a)
        {
            if (image == null) return;
            image.color = new Color(r, g, b, a);
        }

        private void Subscribe()
        {
            if (_subscribed || station == null) return;
            station.StateChanged += HandleStateChanged;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            if (station != null) station.StateChanged -= HandleStateChanged;
            _subscribed = false;
        }

        // ------------------------------------------------------------------ station events

        private void HandleStateChanged(MixStationState previous, MixStationState next)
        {
            // StateChanged fires after MixStation has already updated State / ShakeResult / StampAge,
            // so PresentState reads a consistent snapshot. Leaving Ready (Collect, ResetStation) clears
            // the stamp because RefreshStamp only shows it in Ready with ShakeResult != None.
            PresentState(next);
        }

        // ------------------------------------------------------------------ per-frame

        private void Update()
        {
            if (station == null)
            {
                if (_presentedState != NoState) HideAll();
                return;
            }

            MixStationState state = station.State;
            if (state != _presentedState) PresentState(state);

            // MixStation.Prompt can change without a state change: the legacy instant-add path
            // (AddIngredient x MaxIngredients) hits the cap inside Adding, so Prompt flips
            // Pour -> Shake while State stays Adding. Poll the enum (cheap) and refresh the badge.
            MixPrompt prompt = station.Prompt;
            if (prompt != _presentedPrompt) PresentPrompt(prompt);

            // Ingredient count can change inside the Adding state with no state change, so watch it.
            if (MinigameHudFormat.ShowsPips(state) && pipImages != null)
            {
                int lit = MinigameHudFormat.LitPipCount(station.IngredientsPoured, pipImages.Length);
                if (lit != _litPips)
                {
                    _litPips = lit;
                    ApplyPipVisuals(true, lit);
                }
            }

            // Fill readout changes every frame while pouring.
            if (MinigameHudFormat.ShowsFill(state)) ApplyFill(state);

            if (state == MixStationState.Shaking) ApplyNeedle(station.ShakeNeedle01);

            // Stamp: MixStation.StampAge grows with Time.time; waiting in Ready needs the timer watch.
            if (state == MixStationState.Ready || _stampShown) RefreshStamp(state);

            UpdateHitFeedback(state);
        }

        // ------------------------------------------------------------------ hit feedback (unscaled flash / pulse / wobble)

        private void BeginLockFlash(ShakeStamp stamp)
        {
            _lockCount++;
            _flashStart = Time.unscaledTime;
            _flashActive = true;
            _flashStamp = stamp;
            _flash01 = 1f;
            _flavourLine = BuildFlavourLine(stamp);
            ApplyFlavourLine();
            // Park the needle on the locked marker, then keep the sweet-spot bar on screen through
            // the flash: the state turned Ready this frame and ShowsMeter(Ready) is false, but the
            // band hit flash is part of the lock feedback.
            if (station != null) ApplyNeedle(station.ShakeNeedle01);
            if (meterRoot != null) SetActiveSafe(meterRoot, true);
        }

        private string BuildFlavourLine(ShakeStamp stamp)
        {
            if (!MixFeel.HasFeedbackLine(stamp)) return "";
            int bottles = station != null ? station.BottlesShaken : 0;
            int seed = flavourSeed + _lockCount * 7 + bottles;
            return MixFeel.MissLine(seed, _lockCount - 1);
        }

        private void UpdateHitFeedback(MixStationState state)
        {
            if (!_flashActive) return;
            float duration = MixFeel.FlashSeconds(_flashStamp);
            float elapsed = Time.unscaledTime - _flashStart;
            if (elapsed < 0f) elapsed = 0f;
            if (elapsed >= duration)
            {
                EndLockFlash(state);
                return;
            }
            _flash01 = MixFeel.Flash01(elapsed, duration);
            ApplyFlashVisuals(elapsed, _flash01);
        }

        private void ApplyFlashVisuals(float elapsed, float flash01)
        {
            SweetSpotColors p = SweetSpotPalette.For(AccessibilityState.SweetSpotMode);
            MixRgb fc = MixFeel.FlashColor(_flashStamp);
            Color flash = new Color(fc.R, fc.G, fc.B, 1f);
            float perfectWeight = 0f, goodWeight = 0f, missWeight = 0f;
            switch (_flashStamp)
            {
                case ShakeStamp.Perfect:
                    perfectWeight = flash01;
                    goodWeight = flash01 * MixFeel.PerfectCompanionWeight;
                    break;
                case ShakeStamp.Good:
                    goodWeight = flash01;
                    perfectWeight = flash01 * MixFeel.GoodCompanionWeight;
                    break;
                case ShakeStamp.Miss:
                    missWeight = flash01;
                    break;
            }
            SetFlashBand(bandPerfect, p.SweetR, p.SweetG, p.SweetB, p.SweetA, flash, perfectWeight);
            SetFlashBand(bandGoodLeft, p.GoodR, p.GoodG, p.GoodB, p.GoodA, flash, goodWeight);
            SetFlashBand(bandGoodRight, p.GoodR, p.GoodG, p.GoodB, p.GoodA, flash, goodWeight);
            SetFlashBand(bandMissLeft, p.MissR, p.MissG, p.MissB, p.MissA, flash, missWeight);
            SetFlashBand(bandMissRight, p.MissR, p.MissG, p.MissB, p.MissA, flash, missWeight);

            float pulse = MixFeel.PulseScale(elapsed, MixFeel.FlashSeconds(_flashStamp), MixFeel.PulseAmount(_flashStamp));
            float wobble = MixFeel.Wobbles(_flashStamp) ? MixFeel.WobbleDegrees(elapsed) : 0f;
            if (meterRoot != null)
            {
                meterRoot.transform.localScale = new Vector3(pulse, pulse, 1f);
                meterRoot.transform.localRotation = Quaternion.Euler(0f, 0f, wobble);
            }
            if (stampText != null && stampText.rectTransform != null)
            {
                stampText.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
                stampText.rectTransform.localRotation = Quaternion.Euler(0f, 0f, wobble * MixFeel.StampWobbleFactor);
            }
        }

        private static void SetFlashBand(Image band, float br, float bg, float bb, float ba, Color flash, float weight)
        {
            if (band == null) return;
            if (weight <= 0f)
            {
                band.color = new Color(br, bg, bb, ba);
                return;
            }
            float w = weight > 1f ? 1f : weight;
            band.color = new Color(
                br + (flash.r - br) * w,
                bg + (flash.g - bg) * w,
                bb + (flash.b - bb) * w,
                ba + (1f - ba) * w);
        }

        /// <summary>Ends the lock flash: restores the Access-tab band palette, the bar / stamp scale + rotation, and hides the meter unless the station is Shaking.</summary>
        private void EndLockFlash(MixStationState state)
        {
            _flashActive = false;
            _flash01 = 0f;
            _flashStamp = ShakeStamp.None;
            ApplySweetSpotPalette();
            if (meterRoot != null)
            {
                meterRoot.transform.localScale = Vector3.one;
                meterRoot.transform.localRotation = Quaternion.identity;
                SetActiveSafe(meterRoot, MinigameHudFormat.ShowsMeter(state));
            }
            if (stampText != null && stampText.rectTransform != null)
            {
                stampText.rectTransform.localScale = Vector3.one;
                stampText.rectTransform.localRotation = Quaternion.identity;
            }
        }

        private void ApplyFlavourLine()
        {
            if (string.IsNullOrEmpty(_flavourLine))
            {
                if (_flavourText != null)
                {
                    if (_flavourText.text.Length > 0) _flavourText.text = "";
                    SetActiveSafe(_flavourText.gameObject, false);
                }
                return;
            }
            Text t = EnsureFlavourText();
            if (t == null) return;
            if (t.text != _flavourLine) t.text = _flavourLine;
            t.color = missStampColor;
            SetActiveSafe(t.gameObject, true);
        }

        private Text EnsureFlavourText()
        {
            if (flavourText != null) { _flavourText = flavourText; return _flavourText; }
            if (_flavourText != null) return _flavourText;
            if (stampText == null) return null;
            Transform parent = stampText.transform.parent;
            if (parent == null) return null;
            GameObject go = new GameObject(FlavourNodeName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            if (rt == null) rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, FlavourYOffset);
            rt.sizeDelta = new Vector2(760f, 32f);
            Text t = go.AddComponent<Text>();
            t.font = stampText.font;
            t.fontSize = FlavourFontSize;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            t.color = missStampColor;
            t.text = "";
            // The flavour line is 760 x 32 on its own: clamp it (Truncate/Wrap) and mask its own
            // rect with RectMask2D so a long miss line clips instead of bleeding across the HUD.
            UiKit.ClampText(t);
            UiKit.EnsureMask(go);
            _flavourText = t;
            return t;
        }

        // ------------------------------------------------------------------ presentation

        private void SyncNow()
        {
            if (station == null)
            {
                HideAll();
                return;
            }
            PresentState(station.State);
        }

        private void PresentState(MixStationState state)
        {
            _presentedState = state;
            // Leaving Ready mid-flash (Collect / ResetStation) ends the flash and restores the bar.
            if (_flashActive && state != MixStationState.Ready) EndLockFlash(state);

            // Prompt badge comes from MixStation.Prompt: Pour -> "X HOLD TO POUR", Shake -> "S TAP TO SHAKE",
            // LoadBase / Collect / None -> hidden (HudController owns the [E] prompt).
            PresentPrompt(station != null ? station.Prompt : MixPrompt.None);

            // Meter: SWEET SPOT bar only while Shaking.
            bool meterVisible = MinigameHudFormat.ShowsMeter(state);
            SetActiveSafe(meterRoot, meterVisible);
            if (meterVisible)
            {
                ApplyStaticText();
                ApplyNeedle(station != null ? station.ShakeNeedle01 : 0f);
            }

            // Pips: visible during the pour states; count = IngredientsPoured clamped to the pip array.
            bool pipsVisible = MinigameHudFormat.ShowsPips(state);
            int lit = pipsVisible && station != null
                ? MinigameHudFormat.LitPipCount(station.IngredientsPoured, pipImages != null ? pipImages.Length : 0)
                : 0;
            _litPips = lit;
            ApplyPipVisuals(pipsVisible, lit);

            ApplyFill(state);
            RefreshStamp(state);
        }

        private void ApplyStaticText()
        {
            if (meterLabelText != null && meterLabelText.text != MinigameHudFormat.MeterLabel)
            {
                meterLabelText.text = MinigameHudFormat.MeterLabel;
            }
        }

        private void PresentPrompt(MixPrompt prompt)
        {
            _presentedPrompt = prompt;
            bool promptVisible = MinigameHudFormat.ShowsPrompt(prompt);
            string key = promptVisible ? MinigameHudFormat.PromptKey(prompt) : "";
            string label = promptVisible ? MinigameHudFormat.PromptLabel(prompt) : "";
            if (promptKeyText != null && promptKeyText.text != key) promptKeyText.text = key;
            if (promptLabelText != null && promptLabelText.text != label) promptLabelText.text = label;
            SetActiveSafe(promptBadge, promptVisible);
        }

        private void ApplyPipVisuals(bool visible, int litCount)
        {
            if (pipsRoot != null) SetActiveSafe(pipsRoot, visible);
            if (pipImages == null) return;

            for (int i = 0; i < pipImages.Length; i++)
            {
                Image pip = pipImages[i];
                if (pip == null) continue;
                if (pipsRoot == null) pip.enabled = visible;
                bool lit = visible && i < litCount;
                pip.color = lit ? pipLitColor : pipEmptyColor;
                RectTransform rt = pip.rectTransform;
                if (rt != null)
                {
                    // Second, non-colour cue for lit vs empty: full height vs squashed.
                    rt.localScale = new Vector3(1f, lit ? pipLitScaleY : pipEmptyScaleY, 1f);
                }
            }
        }

        private void ApplyFill(MixStationState state)
        {
            if (fillText == null) return;
            bool visible = MinigameHudFormat.ShowsFill(state) && station != null;
            string text = visible ? MinigameHudFormat.FillPercent(station.PourFill01) : "";
            if (fillText.text != text) fillText.text = text;
            SetActiveSafe(fillText.gameObject, visible);
        }

        private void ApplyBandGeometry()
        {
            // The bands must match what MixStation scores (ShakeTiming.BandForMarker uses the same
            // PerfectHalfWidth / GoodHalfWidth); serialized values are only the no-station fallback.
            float perfect = station != null ? station.PerfectHalfWidth : perfectHalfWidth01;
            float good = station != null ? station.GoodHalfWidth : goodHalfWidth01;
            MinigameHudFormat.BandEdges edges = MinigameHudFormat.BandEdges01(perfect, good);
            SetBandAnchor(bandMissLeft, 0f, edges.goodLeft);
            SetBandAnchor(bandGoodLeft, edges.goodLeft, edges.perfectLeft);
            SetBandAnchor(bandPerfect, edges.perfectLeft, edges.perfectRight);
            SetBandAnchor(bandGoodRight, edges.perfectRight, edges.goodRight);
            SetBandAnchor(bandMissRight, edges.goodRight, 1f);
        }

        private static void SetBandAnchor(Image band, float left01, float right01)
        {
            if (band == null) return;
            RectTransform rt = band.rectTransform;
            if (rt == null) return;
            rt.anchorMin = new Vector2(left01, 0f);
            rt.anchorMax = new Vector2(right01, 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private void ApplyNeedle(float needle01)
        {
            if (needle == null) return;
            float width = CurrentMeterWidth();
            needle.anchoredPosition = new Vector2(MinigameHudFormat.NeedleX(needle01, width), needleY);
        }

        private float CurrentMeterWidth()
        {
            if (meterBack != null && meterBack.rectTransform != null)
            {
                float width = meterBack.rectTransform.rect.width;
                if (width > 0f && !float.IsNaN(width) && !float.IsInfinity(width)) return width;
            }
            return meterWidthPx;
        }

        // ------------------------------------------------------------------ stamp

        private void RefreshStamp(MixStationState state)
        {
            ShakeStamp stamp = ShakeStamp.None;
            BalanceConfig config = null;
            if (state == MixStationState.Ready && station != null && station.ShakeResult != ShakeStamp.None)
            {
                float remaining = MinigameHudFormat.StampRemaining(station.StampAge, SanitizeStampSeconds(stampSeconds));
                if (MinigameHudFormat.StampVisible(remaining))
                {
                    GameManager manager = GameManager.Instance;
                    config = manager != null ? manager.Config : null;
                    if (config != null) stamp = station.ShakeResult;
                }
            }

            if (stamp != ShakeStamp.None)
            {
                if (!_stampShown || _shownStamp != stamp)
                {
                    _stampShown = true;
                    _shownStamp = stamp;
                    string text = MinigameHudFormat.StampText(stamp, config);
                    if (stampText != null)
                    {
                        stampText.text = text;
                        stampText.color = StampColor(stamp);
                    }
                    SetStampVisible(true);
                    BeginLockFlash(stamp);
                }
            }
            else
            {
                if (_stampShown)
                {
                    _stampShown = false;
                    _shownStamp = ShakeStamp.None;
                    if (stampText != null) stampText.text = "";
                }
                if (_flashActive) EndLockFlash(state);
                if (_flavourLine.Length > 0) { _flavourLine = ""; ApplyFlavourLine(); }
                // Also clears a stamp left active in the prefab on first sync.
                SetStampVisible(false);
            }

            RefreshPanelVisibility();
        }

        private void SetStampVisible(bool visible)
        {
            if (stampRoot != null) SetActiveSafe(stampRoot, visible);
            else if (stampText != null) SetActiveSafe(stampText.gameObject, visible);
        }

        private Color StampColor(ShakeStamp stamp)
        {
            switch (stamp)
            {
                case ShakeStamp.Perfect: return perfectStampColor;
                case ShakeStamp.Miss: return missStampColor;
                default: return goodStampColor;
            }
        }

        private void RefreshPanelVisibility()
        {
            bool visible = station != null
                && (MinigameHudFormat.ShowsPanel(station.State) || _stampShown);
            SetActiveSafe(panelRoot, visible);
        }

        private static float SanitizeStampSeconds(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f) return MinigameHudFormat.StampSeconds;
            return value;
        }

        // ------------------------------------------------------------------ helpers

        private void HideAll()
        {
            _presentedState = NoState;
            _presentedPrompt = (MixPrompt)(-1);
            _litPips = 0;
            _stampShown = false;
            _shownStamp = ShakeStamp.None;
            _flashActive = false;
            _flash01 = 0f;
            _flashStamp = ShakeStamp.None;
            _flavourLine = "";
            if (meterRoot != null)
            {
                meterRoot.transform.localScale = Vector3.one;
                meterRoot.transform.localRotation = Quaternion.identity;
            }
            if (stampText != null && stampText.rectTransform != null)
            {
                stampText.rectTransform.localScale = Vector3.one;
                stampText.rectTransform.localRotation = Quaternion.identity;
            }
            ApplyFlavourLine();

            if (stampText != null) stampText.text = "";
            if (promptKeyText != null) promptKeyText.text = "";
            if (promptLabelText != null) promptLabelText.text = "";
            if (fillText != null)
            {
                fillText.text = "";
                SetActiveSafe(fillText.gameObject, false);
            }

            SetActiveSafe(panelRoot, false);
            SetActiveSafe(promptBadge, false);
            SetActiveSafe(meterRoot, false);
            SetStampVisible(false);

            if (pipsRoot != null) SetActiveSafe(pipsRoot, false);
            if (pipImages != null)
            {
                for (int i = 0; i < pipImages.Length; i++)
                {
                    Image pip = pipImages[i];
                    if (pip == null) continue;
                    if (pipsRoot == null) pip.enabled = false;
                    RectTransform rt = pip.rectTransform;
                    if (rt != null) rt.localScale = new Vector3(1f, pipEmptyScaleY, 1f);
                    pip.color = pipEmptyColor;
                }
            }
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }

        private void WarnMissingRefsOnce()
        {
            if (_warnedMissingRefs) return;
            _warnedMissingRefs = true;

            string missing = "";
            if (station == null) missing += " station";
            if (panelRoot == null) missing += " panelRoot";
            if (promptBadge == null) missing += " promptBadge";
            if (promptKeyText == null) missing += " promptKeyText";
            if (promptLabelText == null) missing += " promptLabelText";
            if (pipImages == null || pipImages.Length == 0) missing += " pipImages";
            if (meterRoot == null) missing += " meterRoot";
            if (needle == null) missing += " needle";
            if (meterBack == null) missing += " meterBack";
            if (bandMissLeft == null || bandGoodLeft == null || bandPerfect == null
                || bandGoodRight == null || bandMissRight == null) missing += " meterBands";
            if (stampText == null) missing += " stampText";

            if (missing.Length > 0)
            {
                Debug.LogWarning("MinigameHudController: unassigned serialized field(s):" + missing + ". Those parts will be skipped.");
            }
        }
    }
}
