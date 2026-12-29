using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// L2 HUD toast (hud-spec section 20.3): one line at the top-centre of the HUD for wage and
    /// loyalty notices — "Wages paid · $27", "Wages unpaid — crew loyalty is slipping",
    /// "<Name> unpaid — loyalty -8 (Restless 44)", "<Name> is Mutinous (loyalty 24) — output halved",
    /// "<Name> walked out (loyalty 0) — output stopped". Legacy uGUI Text only, no TMP.
    ///
    /// Public API: Show(message, color, seconds = 2.5) — one line at a time; a new message
    /// replaces the current one and restarts the timer; Hide(); IsShowing; Remaining. The timer
    /// counts down in Update with Time.unscaledDeltaTime and auto-hides at 0.
    ///
    /// Crew notices (it raises them itself from Core events — the presenter owns the copy):
    ///   OnEnable subscribes GameEvents.OnCrewChanged + OnStateReplaced, seeds a per-member
    ///   snapshot from GameManager.Instance.Crew, and on OnCrewChanged(id, loyalty, daysUnpaid):
    ///     - id != "" (one member):
    ///         first sight of an id (recruit)                -> remember, no toast
    ///         loyalty crosses below 30 (was >= 30)           -> slowing toast (red)
    ///         daysUnpaid increased                           -> unpaid toast (red) once per tick for the
    ///                                                           rollover summary, then a per-hand
    ///                                                           loyalty-drop toast (amber/red) for
    ///                                                           further hands that tick
    ///         daysUnpaid == 0 and loyalty changed (paid day) -> paid toast with CrewWagesDue() (cream)
    ///         any other loyalty drop                         -> loyalty-drop toast
    ///     - id == "" (bulk: roster change / quit / NewGame / load): any member in the snapshot
    ///       that is no longer in GameManager.Instance.Crew gets the quit toast (red); then the
    ///       snapshot is re-seeded. No paid/unpaid toast on bulk events.
    ///   OnStateReplaced: hides the toast and re-seeds the snapshot silently.
    /// Texts + tones come from the engine-free CrewFormat (cream #F1ECE0, amber #FFD27A, red
    /// #FF9A8C). Read-only over Core (Crew, CrewWagesDue, Catalog.FindUnderlink); never writes
    /// WorldState. Null refs: one warning at Start, then those parts no-op.
    ///
    /// AAA Wave 4 — toast slide-in easing (pure ToastSlideFormat, unscaled time): a new toast drops
    /// into place over 0.18 s (ease-out cubic): the HUD_Toast RectTransform starts 16 px ABOVE its
    /// captured resting anchoredPosition (base y + 16 -> base y) while the text and pill alpha ease
    /// 0 -> 1; the last 0.12 s of the existing hold timer fade the toast out (remaining / 0.12) so
    /// the toast is transparent exactly when the timer hits 0 and Hide() runs — the timer, the
    /// public API and the hide moment are unchanged. HUD_Toast is a top-centre child of HUD_Canvas
    /// (anchors 0.5,1, pivot 0.5,1, anchoredPosition (0,-164), 900x48) with NO LayoutGroup on it or
    /// its parent, so animating anchoredPosition against the base captured on first Show is safe;
    /// anchors / size / sibling order / node names are never touched. The base position is cached
    /// once (_baseX/_baseY) and restored in Hide(). Fade writes go to toastText.color and the
    /// HUD_Toast Image colour (alpha scaled from the cached 0.86 pill colour), NOT to a CanvasGroup,
    /// so HudTitleGate can add/record/restore its own CanvasGroup on HUD_Toast without contention.
    /// Reduced motion (AccessibilityState.CameraBob == false, UiTransitionFormat.ReducedMotion):
    /// no slide and no fades — alpha snaps to 1 at rest position, Hide() at expiry as before.
    /// Rapid retriggers (Show while showing) restart the slide from 0 cleanly (elapsed reset,
    /// forced write with the new tone). Settled state (slide finished, toast holding) does no work
    /// and nothing is allocated per frame (colour / anchoredPosition written only when alpha moved
    /// by > 0.002 or the offset by > 0.05 px).
    ///
    /// AAA Wave 5 — milestone toast accent (pure MilestoneToastFormat): a toast whose text
    /// classifies as a milestone (money line "$10,000 ...", respect / rank-up / empire-level cues,
    /// or the word "milestone") gets a gold accent: the title colour switches to #FFF0C2, the pill
    /// background is tinted #1A1206 (alpha kept), a 4 px #F2B84B left accent bar
    /// (HUD_Toast_Accent, built lazily once under HUD_Toast, raycastTarget false) is shown and the
    /// hold time is extended by +0.8 s through MilestoneToastFormat.DisplaySeconds. Normal toasts
    /// are byte-for-byte the old look and timing. The existing Show(message, color, seconds)
    /// signature auto-detects the milestone rule from the text; Show(message, bool milestone,
    /// seconds) and ShowMilestone(message) are explicit opt-in / opt-out overloads for callers.
    /// The accent bar is a plain stretched Image child (anchors (0,0)-(0,1), 4 px wide, 4 px from
    /// the left edge, 6 px inset top/bottom) created on the first Show via UiKit.MakeImage; it
    /// rides the same parent slide/fade and its alpha is the same slide alpha. No layout group,
    /// anchors, sizeDelta, sibling order, CanvasGroup or node names of the prefab are touched.
    ///
    /// Compile/run not yet verified in PlayMode by this author.
    /// </summary>
    public sealed class HudToastUI : MonoBehaviour
    {
        /// <summary>Default time a toast stays on screen (unscaled seconds).</summary>
        public const float DefaultSeconds = 2.5f;
        /// <summary>Alpha change smaller than this is not written to the UI (settled / near-end frames).</summary>
        public const float SlideAlphaEpsilon = 0.002f;
        /// <summary>Slide offset change smaller than this (reference px) is not written to the UI.</summary>
        public const float SlideOffsetEpsilon = 0.05f;
        /// <summary>Name of the lazily-built milestone accent bar child of HUD_Toast.</summary>
        public const string AccentNodeName = "HUD_Toast_Accent";
        /// <summary>Width of the milestone accent bar in reference pixels (4 px).</summary>
        public const float AccentWidth = 4f;
        /// <summary>Left inset of the accent bar from the pill's left edge (4 px).</summary>
        public const float AccentInsetX = 4f;
        /// <summary>Top/bottom inset of the accent bar inside the 48 px pill (6 px).</summary>
        public const float AccentInsetY = 6f;

        [Header("HUD_Toast (top-centre, hidden when empty)")]
        [Tooltip("HUD_Toast. Hidden in OnEnable/Start; shown by Show() and the crew notices below.")]
        [SerializeField] private GameObject toastRoot;
        [SerializeField] private Text toastText;       // HUD_Toast/HUD_Toast_Text

        // palette (hud-spec section 20.3): cream / amber / red warn
        private static readonly Color Cream = new Color(0.94510f, 0.92549f, 0.87843f, 1f); // #F1ECE0
        private static readonly Color Amber = new Color(1f, 0.82353f, 0.47843f, 1f);       // #FFD27A
        private static readonly Color Red = new Color(1f, 0.60392f, 0.54902f, 1f);         // #FF9A8C

        private sealed class CrewMemo
        {
            public string name;
            public int loyalty;
            public int daysUnpaid;
        }

        private readonly Dictionary<string, CrewMemo> _memo = new Dictionary<string, CrewMemo>();
        private readonly List<string> _removed = new List<string>();
        private float _remaining;
        private long _unpaidTick = -1;
        private bool _warnedMissingRefs;
        private float _elapsed;
        private bool _slideSettled;
        private Color _tone = Cream;
        private float _appliedAlpha = -1f;
        private float _appliedOffset;
        private RectTransform _toastRect;
        private float _baseX;
        private float _baseY;
        private bool _hasBase;
        private Image _toastBackdrop;
        private Color _backdropBase = Color.white;
        private bool _milestoneStyle;
        private bool _accentBuilt;
        private Image _accentImage;

        /// <summary>True while a toast is on screen.</summary>
        public bool IsShowing { get; private set; }

        /// <summary>Seconds left before the current toast auto-hides (0 when hidden).</summary>
        public float Remaining { get { return _remaining; } }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            GameEvents.OnCrewChanged -= HandleCrewChanged;
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnCrewChanged += HandleCrewChanged;
            GameEvents.OnStateReplaced += HandleStateReplaced;
            Hide();
            ReseedCrewSnapshot();
        }

        private void Start()
        {
            WarnMissingRefsOnce();
            Hide();
            ReseedCrewSnapshot();
        }

        private void OnDisable()
        {
            GameEvents.OnCrewChanged -= HandleCrewChanged;
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            Hide();
            _memo.Clear();
        }

        private void Update()
        {
            if (!IsShowing) return;
            float dt = Time.unscaledDeltaTime;
            if (float.IsNaN(dt) || dt < 0f) dt = 0f;
            _remaining -= dt;
            if (_remaining <= 0f)
            {
                _remaining = 0f;
                Hide();
                return;
            }
            if (!_slideSettled)
            {
                _elapsed += dt;
                if (_elapsed >= ToastSlideFormat.SlideSeconds)
                {
                    _elapsed = ToastSlideFormat.SlideSeconds;
                    _slideSettled = true;
                    ApplySlide(true);
                }
                else
                {
                    ApplySlide(false);
                }
            }
            else if (_remaining <= ToastSlideFormat.HideSeconds)
            {
                // Out-fade window: the toast is transparent exactly when the timer reaches 0.
                ApplySlide(false);
            }
        }

        // ------------------------------------------------------------------ public API

        /// <summary>
        /// Shows one toast line. A new call replaces the current message and restarts the timer
        /// (max one visible; no queue). seconds NaN/Infinity/<= 0 falls back to DefaultSeconds.
        /// The milestone accent is auto-detected from the text (MilestoneToastFormat.IsMilestone):
        /// milestone lines get the gold title/tint/accent bar and +0.8 s hold time.
        /// </summary>
        public void Show(string message, Color color, float seconds = DefaultSeconds)
        {
            ShowInternal(message, color, seconds, MilestoneToastFormat.IsMilestone(message));
        }

        /// <summary>
        /// Explicit style overload: milestone = true forces the gold milestone accent (+0.8 s) even
        /// when the text does not classify as one; false keeps the plain look even when it would.
        /// </summary>
        public void Show(string message, bool milestone, float seconds = DefaultSeconds)
        {
            ShowInternal(message, Cream, seconds, milestone);
        }

        /// <summary>Shows a milestone toast (gold accent, bright title, +0.8 s) with the default tone.</summary>
        public void ShowMilestone(string message)
        {
            ShowInternal(message, Cream, DefaultSeconds, true);
        }

        private void ShowInternal(string message, Color color, float seconds, bool milestone)
        {
            if (string.IsNullOrEmpty(message)) return;
            if (toastText == null) return;

            float s = seconds;
            if (float.IsNaN(s) || float.IsInfinity(s) || s <= 0f) s = DefaultSeconds;
            s = MilestoneToastFormat.DisplaySeconds(s, milestone);

            Color tone = color;
            if (milestone)
            {
                MilestoneColor title = MilestoneToastFormat.Title;
                tone = new Color(title.R, title.G, title.B, color.a);
            }

            if (toastText.text != message) toastText.text = message;
            _milestoneStyle = milestone;
            _tone = tone;
            _remaining = s;
            _elapsed = 0f;
            _slideSettled = false;
            IsShowing = true;
            EnsureSlideSetup();
            SetActiveSafe(toastRoot, true);
            if (_accentImage != null) SetActiveSafe(_accentImage.gameObject, _milestoneStyle);
            ApplySlide(true);
        }

        /// <summary>Shows a crew notice built by CrewFormat (tone → colour).</summary>
        public void Show(string message, CrewFormat.CrewToast kind, int loyalty, float seconds = DefaultSeconds)
        {
            Show(message, ColourOf(CrewFormat.ToastTone(kind, loyalty)), seconds);
        }

        /// <summary>Hides the toast immediately (idempotent).</summary>
        public void Hide()
        {
            IsShowing = false;
            _remaining = 0f;
            _elapsed = 0f;
            _slideSettled = false;
            _milestoneStyle = false;
            _appliedAlpha = -1f;
            _appliedOffset = 0f;
            if (_toastRect != null && _hasBase) _toastRect.anchoredPosition = new Vector2(_baseX, _baseY);
            if (toastText != null && toastText.text.Length > 0) toastText.text = "";
            SetActiveSafe(toastRoot, false);
        }

        // ------------------------------------------------------------------ slide-in easing (ToastSlideFormat)

        /// <summary>
        /// Caches the toast's resting anchoredPosition and pill Image colour the first time a toast
        /// is shown (HUD_Toast sits directly under HUD_Canvas, no LayoutGroup). Null-safe.
        /// </summary>
        private void EnsureSlideSetup()
        {
            if (toastRoot == null) return;
            if (_toastRect == null && !_hasBase)
            {
                _toastRect = toastRoot.GetComponent<RectTransform>();
                if (_toastRect != null)
                {
                    _baseX = _toastRect.anchoredPosition.x;
                    _baseY = _toastRect.anchoredPosition.y;
                    _hasBase = true;
                }
            }
            if (_toastBackdrop == null)
            {
                _toastBackdrop = toastRoot.GetComponent<Image>();
                if (_toastBackdrop != null) _backdropBase = _toastBackdrop.color;
            }
            if (!_accentBuilt) EnsureAccentBuilt();
        }

        /// <summary>
        /// Builds the milestone accent bar child once, lazily on the first Show: a 4 px wide
        /// #F2B84B Image pinned to the left edge of HUD_Toast (anchors (0,0)-(0,1), 4 px from left,
        /// 6 px inset top/bottom), raycastTarget false, starts hidden and transparent. No sibling /
        /// layout edits: it is simply the last child of HUD_Toast (the pill background and the text
        /// live under the same parent, the bar sits in the left gutter clear of the 12 px text inset).
        /// </summary>
        private void EnsureAccentBuilt()
        {
            if (_accentBuilt || toastRoot == null) return;
            _accentBuilt = true;
            MilestoneColor accent = MilestoneToastFormat.Accent;
            _accentImage = UiKit.MakeImage(toastRoot.transform, AccentNodeName, null,
                new Color(accent.R, accent.G, accent.B, 0f),
                Vector2.zero, new Vector2(0f, 1f),
                new Vector2(AccentInsetX, AccentInsetY), new Vector2(AccentInsetX + AccentWidth, -AccentInsetY), false);
            if (_accentImage == null) return;
            _accentImage.raycastTarget = false;
            SetActiveSafe(_accentImage.gameObject, false);
        }

        /// <summary>
        /// Applies the slide-in / out-fade frame: alpha to toastText.color and the pill Image
        /// (HUD_Toast), y offset (base + OffsetAt) to anchoredPosition. Writes only when the frame
        /// is forced (Show / slide settle) or moved by more than the epsilon; reduced motion snaps
        /// to alpha 1 at the resting position with no slide.
        /// </summary>
        private void ApplySlide(bool force)
        {
            if (toastText == null) return;
            bool reduced = UiTransitionFormat.ReducedMotion(AccessibilityState.CameraBob);
            float alpha = ToastSlideFormat.AlphaAt(_elapsed, _remaining, reduced);
            if (force || Mathf.Abs(alpha - _appliedAlpha) > SlideAlphaEpsilon)
            {
                _appliedAlpha = alpha;
                toastText.color = new Color(_tone.r, _tone.g, _tone.b, alpha);
                if (_toastBackdrop != null)
                {
                    Color b = _backdropBase;
                    if (_milestoneStyle)
                    {
                        MilestoneColor pillTint = MilestoneToastFormat.PillTint;
                        b = new Color(pillTint.R, pillTint.G, pillTint.B, b.a);
                    }
                    _toastBackdrop.color = new Color(b.r, b.g, b.b, b.a * alpha);
                }
                if (_accentImage != null && _accentImage.gameObject.activeSelf)
                {
                    MilestoneColor accent = MilestoneToastFormat.Accent;
                    _accentImage.color = new Color(accent.R, accent.G, accent.B, alpha);
                }
            }
            float offset = ToastSlideFormat.OffsetAt(_elapsed, reduced);
            if (_toastRect != null && _hasBase && (force || Mathf.Abs(offset - _appliedOffset) > SlideOffsetEpsilon))
            {
                _appliedOffset = offset;
                _toastRect.anchoredPosition = new Vector2(_baseX, _baseY + offset);
            }
        }

        // ------------------------------------------------------------------ crew notices (Core events)

        private void HandleCrewChanged(string underlingId, int loyalty, int daysUnpaid)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null) return;

            if (string.IsNullOrEmpty(underlingId))
            {
                HandleRosterChanged(gm);
                return;
            }

            CrewMemo memo;
            if (!_memo.TryGetValue(underlingId, out memo) || memo == null)
            {
                // First sight of this member (recruit): remember, no notice.
                _memo[underlingId] = new CrewMemo { name = DisplayNameOf(gm, underlingId), loyalty = loyalty, daysUnpaid = daysUnpaid };
                return;
            }

            string name = string.IsNullOrEmpty(memo.name) ? DisplayNameOf(gm, underlingId) : memo.name;
            int prevLoyalty = memo.loyalty;
            int prevDaysUnpaid = memo.daysUnpaid;
            memo.name = name;
            memo.loyalty = loyalty;
            memo.daysUnpaid = daysUnpaid;

            // 1) crossed below the low-loyalty line -> slowing notice (red).
            if (loyalty < CrewFormat.LowLoyaltyThreshold && prevLoyalty >= CrewFormat.LowLoyaltyThreshold)
            {
                Show(CrewFormat.ToastSlowing(name, loyalty), CrewFormat.CrewToast.Slowing, loyalty);
                return;
            }

            // 2) unpaid day: one rollover summary per tick, then per-hand loyalty-drop notices.
            if (daysUnpaid > prevDaysUnpaid)
            {
                long tick = gm.State.tickIndex;
                if (_unpaidTick != tick)
                {
                    _unpaidTick = tick;
                    Show(CrewFormat.ToastWagesUnpaid(), CrewFormat.CrewToast.Unpaid, loyalty);
                }
                else
                {
                    int drop = prevLoyalty - loyalty;
                    if (drop < 0) drop = 0;
                    Show(CrewFormat.ToastLoyaltyDrop(name, drop, loyalty), CrewFormat.CrewToast.LoyaltyDrop, loyalty);
                }
                return;
            }

            // 3) paid day: unpaid days cleared or loyalty moved with no unpaid days.
            if (daysUnpaid == 0 && (loyalty != prevLoyalty || prevDaysUnpaid > 0))
            {
                Show(CrewFormat.ToastWagesPaid(gm.CrewWagesDue()), CrewFormat.CrewToast.Paid, loyalty);
                return;
            }

            // 4) any other loyalty drop (not counted as an unpaid day).
            if (loyalty < prevLoyalty)
            {
                int drop = prevLoyalty - loyalty;
                Show(CrewFormat.ToastLoyaltyDrop(name, drop, loyalty), CrewFormat.CrewToast.LoyaltyDrop, loyalty);
            }
        }

        private void HandleRosterChanged(GameManager gm)
        {
            _removed.Clear();
            IReadOnlyList<UnderlingAssignment> crew = gm.Crew;
            foreach (KeyValuePair<string, CrewMemo> pair in _memo)
            {
                bool present = false;
                for (int i = 0; i < crew.Count; i++)
                {
                    UnderlingAssignment a = crew[i];
                    if (a != null && string.Equals(a.underlingId, pair.Key, StringComparison.Ordinal))
                    {
                        present = true;
                        break;
                    }
                }
                if (!present) _removed.Add(string.IsNullOrEmpty(pair.Value.name) ? pair.Key : pair.Value.name);
            }

            ReseedCrewSnapshot();

            for (int i = 0; i < _removed.Count; i++)
            {
                Show(CrewFormat.ToastQuit(_removed[i]), CrewFormat.CrewToast.Quit, 0);
            }
            _removed.Clear();
        }

        private void HandleStateReplaced()
        {
            Hide();
            ReseedCrewSnapshot();
        }

        private void ReseedCrewSnapshot()
        {
            _memo.Clear();
            _unpaidTick = -1;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null) return;
            IReadOnlyList<UnderlingAssignment> crew = gm.Crew;
            for (int i = 0; i < crew.Count; i++)
            {
                UnderlingAssignment a = crew[i];
                if (a == null || string.IsNullOrEmpty(a.underlingId)) continue;
                _memo[a.underlingId] = new CrewMemo { name = DisplayNameOf(gm, a.underlingId), loyalty = a.loyalty, daysUnpaid = a.daysUnpaid };
            }
        }

        private static string DisplayNameOf(GameManager gm, string underlingId)
        {
            UnderlinkData def = gm != null && gm.Catalog != null ? gm.Catalog.FindUnderlink(underlingId) : null;
            if (def != null && !string.IsNullOrEmpty(def.displayName)) return def.displayName;
            return underlingId ?? "";
        }

        // ------------------------------------------------------------------ helpers

        private static Color ColourOf(CrewFormat.CrewTone tone)
        {
            switch (tone)
            {
                case CrewFormat.CrewTone.Amber: return Amber;
                case CrewFormat.CrewTone.Red: return Red;
                case CrewFormat.CrewTone.Cream: return Cream;
                default: return Cream;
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
            if (toastRoot == null) missing += " toastRoot";
            if (toastText == null) missing += " toastText";

            if (missing.Length > 0)
            {
                Debug.LogWarning("HudToastUI: unassigned serialized field(s):" + missing + ". Those parts will be skipped.");
            }
        }
    }
}
