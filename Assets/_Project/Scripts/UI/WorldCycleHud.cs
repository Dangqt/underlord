using System.Globalization;
using Underlord.Core;
using Underlord.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// L3/L4 live-clock HUD strip (hud-spec.md sec. 22.1, "HUD_Cycle"): the slim cycle strip directly below
    /// HUD_DayClock on HUD_Canvas. Built by HudPrefabBuilder (node refs bound there); the ticker reference is a
    /// scene reference assigned by SceneWiringBuilder (WorldTicker on RuntimeRoot/GameRoot, Rocco, UL.Gameplay).
    ///
    /// Display only - reads the ticker / GameManager, never writes WorldState, takes no input (the report dismiss
    /// lives in WorldReportUI):
    ///   HUD_CycleRing    Image (Filled Radial360): fillAmount = ticker.CycleProgress01; amber #FFD27A while the
    ///                    world runs, muted #BEC8D8 while paused (frozen progress comes from the ticker).
    ///   HUD_CyclePhase   "&lt;Phase&gt; · &lt;n&gt;s left": Night 22:00-05:59, Dawn 06:00-07:59, Day 08:00-17:59,
    ///                    Dusk 18:00-21:59 from GameClock.HourOf(State.tickIndex, Config); n = ceil(SecondsPerCycle *
    ///                    (1 - progress)). While the Core clock is locked (ticker.IsLocked, 04:00-06:59) the line is
    ///                    "LOCKED · SLEEP — go to bed" (hands-loop §1.2). "-" (EmDash) while there is no ticker or
    ///                    no active game (prefab convention).
    ///   HUD_CyclePaused  shown only while ticker.IsPaused: "PAUSED · SLEEP" while ticker.IsLocked (the Core clock
    ///                    lock, checked first) / "PAUSED · REPORT" (WorldReportUI.IsVisible) / "PAUSED · MINIGAME"
    ///                    (MinigameDirector.IsActive) / "PAUSED · DIALOGUE" (any active DialogueRunner.IsOpen) /
    ///                    "PAUSED · DIGEST" (AwayDigestUI.IsShowing) / "PAUSED" (anything else, e.g. pauseWhileOpen
    ///                    or running off). Hidden while the world runs. Colour #FF9A8C (text set in the prefab).
    /// Optional pausedChipBackground (the HUD_Cycle Image): tinted to the paused chip colour while paused, restored
    /// to #14110F alpha 0.78 when running (no-op when unassigned).
    ///
    /// Null-safe throughout. Steady-state Update does not allocate: the phase line is rebuilt only when the phase or
    /// the seconds-left integer changes, the paused chip only when the pause reason changes. No uncached scene scans:
    /// the WorldReportUI / AwayDigestUI / DialogueRunner lookups are cached and refreshed when an object is destroyed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldCycleHud : MonoBehaviour
    {
        private const string EmDash = "\u2014";
        private const string PausedPrefix = "PAUSED \u00B7 ";       // "PAUSED · "
        private const string PhaseSeparator = " \u00B7 ";          // " · "

        /// <summary>HUD_CyclePhase while the Core clock is locked (04:00-06:59; hands-loop §1.2 copy, 26 chars).</summary>
        public const string LockedPhaseLine = "LOCKED \u00B7 SLEEP \u2014 go to bed";

        // Colour tokens (hud-spec sec. 22.1): ring amber #FFD27A, ring muted (paused) #BEC8D8, paused chip #FF9A8C.
        private static readonly Color RingAmber = new Color(1f, 0.8235294f, 0.4784314f, 1f);          // #FFD27A
        private static readonly Color RingMuted = new Color(0.7450981f, 0.7843137f, 0.8470588f, 1f);   // #BEC8D8
        private static readonly Color PausedRed = new Color(1f, 0.6039216f, 0.5490196f, 1f);           // #FF9A8C
        private static readonly Color ChipBackRunning = new Color(0.07843138f, 0.06666667f, 0.05882353f, 0.78f); // #14110F a0.78 (HUD_Cycle prefab)
        private static readonly Color ChipBackPaused = new Color(0.1411765f, 0.1019608f, 0.1098039f, 0.86f);    // #241A1C a0.86 (optional background while paused)

        private static readonly string[] PhaseNames = { "Night", "Dawn", "Day", "Dusk" };
        private static readonly string[] PauseTokens = { "REPORT", "MINIGAME", "DIALOGUE", "DIGEST", "SLEEP" };
        private const int PauseReport = 0, PauseMinigame = 1, PauseDialogue = 2, PauseDigest = 3, PauseSleep = 4, PauseOther = 5;

        [Header("Cycle strip (HUD_Cycle; node refs bound by HudPrefabBuilder)")]
        [Tooltip("Scene reference: the WorldTicker on RuntimeRoot/GameRoot (assigned by SceneWiringBuilder).")]
        [SerializeField] private WorldTicker ticker;
        [Tooltip("HUD_CycleRing (Image, Filled Radial360, amber).")]
        [SerializeField] private Image ringImage;
        [Tooltip("HUD_CyclePhase (Text 22 Bold) - \"Dusk · 42s left\".")]
        [SerializeField] private Text phaseText;
        [Tooltip("HUD_CyclePaused (Text 20 Bold) - \"PAUSED · REPORT\" while paused, hidden while running.")]
        [SerializeField] private Text pausedText;
        [Tooltip("Optional HUD_Cycle background Image, tinted while paused (may stay empty).")]
        [SerializeField] private Image pausedChipBackground;

        private string _phaseLine = EmDash;
        private string _pausedLine = "";
        private int _lastPhase = -2, _lastLeft = -1, _lastPausedReason = -2;
        private bool _hasClock, _pausedShown, _ringMuted, _chipPaused, _lastLocked;
        private WorldReportUI _report;
        private AwayDigestUI _digest;
        private DialogueRunner[] _runners;

        /// <summary>Text currently in HUD_CyclePhase ("Dusk · 42s left", or "-" without a ticker / active game).</summary>
        public string PhaseLine { get { return _phaseLine; } }

        /// <summary>Text currently in HUD_CyclePaused ("PAUSED · REPORT" ...), "" while the world runs.</summary>
        public string PausedLine { get { return _pausedLine; } }

        /// <summary>True while HUD_CyclePaused is shown (ticker.IsPaused).</summary>
        public bool PausedShown { get { return _pausedShown; } }

        // ------------------------------------------------------------------ pure helpers (testable)

        /// <summary>Day-phase index for a Core hour (0..hoursPerDay-1): 0 Night (22:00-05:59), 1 Dawn (06:00-07:59),
        /// 2 Day (08:00-17:59), 3 Dusk (18:00-21:59).</summary>
        public static int PhaseIndexForHour(int hour)
        {
            int h = ((hour % 24) + 24) % 24;
            if (h >= 6 && h < 8) return 1;
            if (h >= 8 && h < 18) return 2;
            if (h >= 18 && h < 22) return 3;
            return 0;
        }

        /// <summary>Phase word for a Core hour: "Night", "Dawn", "Day" or "Dusk".</summary>
        public static string PhaseNameForHour(int hour)
        {
            return PhaseNames[PhaseIndexForHour(hour)];
        }

        /// <summary>
        /// Phase line for the strip: "LOCKED · SLEEP — go to bed" while the Core clock is locked,
        /// else "&lt;Phase&gt; · &lt;n&gt;s left" (PhaseNameForHour(hour); secondsLeft clamped to &gt;= 0).
        /// </summary>
        public static string PhaseLineFor(int hour, bool locked, int secondsLeft)
        {
            if (locked) return LockedPhaseLine;
            int n = secondsLeft < 0 ? 0 : secondsLeft;
            return PhaseNameForHour(hour) + PhaseSeparator + n.ToString(CultureInfo.InvariantCulture) + "s left";
        }

        /// <summary>Seconds left in the current cycle for a 0..1 progress: ceil(secondsPerCycle * (1 - progress)).</summary>
        public static int SecondsLeft(float secondsPerCycle, float progress01)
        {
            if (!(secondsPerCycle > 0f)) return 0;
            float p = Mathf.Clamp01(progress01);
            int n = Mathf.CeilToInt(secondsPerCycle * (1f - p));
            return n < 0 ? 0 : n;
        }

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            ApplyStatic();
        }

        private void OnEnable()
        {
            // fresh caches + force a full refresh so the strip is correct before the first Update
            _report = null;
            _digest = null;
            _runners = null;
            _lastPhase = -2;
            _lastLeft = -1;
            _lastPausedReason = -2;
            ApplyStatic();
            Refresh();
        }

        private void Update()
        {
            Refresh();
        }

        /// <summary>One-shot static styling: ring amber, paused chip colour, paused text colour, paused text hidden
        /// until the ticker reports IsPaused.</summary>
        private void ApplyStatic()
        {
            if (ringImage != null) { ringImage.fillAmount = 0f; ringImage.color = RingAmber; }
            _ringMuted = false;
            if (pausedText != null)
            {
                pausedText.color = PausedRed;
                if (pausedText.gameObject.activeSelf) pausedText.gameObject.SetActive(false);
            }
            _pausedShown = false;
            if (pausedChipBackground != null) { pausedChipBackground.color = ChipBackRunning; _chipPaused = false; }
        }

        // ------------------------------------------------------------------ per-frame refresh (no steady-state allocations)

        private void Refresh()
        {
            WorldTicker t = ticker;
            bool paused = t != null && t.IsPaused;
            float progress = t != null ? Mathf.Clamp01(t.CycleProgress01) : 0f;

            // ---- ring: fill + colour (amber / muted while paused) ----
            if (ringImage != null)
            {
                ringImage.fillAmount = progress;
                if (paused != _ringMuted)
                {
                    _ringMuted = paused;
                    ringImage.color = paused ? RingMuted : RingAmber;
                }
            }

            // ---- phase line: "<Phase> · <n>s left", or "LOCKED · SLEEP — go to bed" while the Core clock is
            // locked (rebuilt only when the phase, the lock or the second changes) ----
            int phaseIndex = -1, left = -1, hourOfDay = 0;
            bool locked = false;
            if (t != null && t.SecondsPerCycle > 0f)
            {
                GameManager gm = GameManager.Instance;
                if (gm != null && gm.State != null && gm.Config != null)
                {
                    hourOfDay = GameClock.HourOf(gm.State.tickIndex, gm.Config);
                    phaseIndex = PhaseIndexForHour(hourOfDay);
                    left = SecondsLeft(t.SecondsPerCycle, progress);
                    locked = t.IsLocked;
                }
            }
            bool hasClock = phaseIndex >= 0 && left >= 0;
            if (hasClock != _hasClock || locked != _lastLocked || phaseIndex != _lastPhase || left != _lastLeft)
            {
                _hasClock = hasClock;
                _lastLocked = locked;
                _lastPhase = phaseIndex;
                _lastLeft = left;
                _phaseLine = hasClock ? PhaseLineFor(hourOfDay, locked, left) : EmDash;
                if (phaseText != null && phaseText.text != _phaseLine) phaseText.text = _phaseLine;
            }

            // ---- paused chip: shown only while paused; label names the blocker ----
            int reason = paused ? ResolvePauseReason() : -1;
            if (reason != _lastPausedReason)
            {
                _lastPausedReason = reason;
                if (reason < 0) _pausedLine = "";
                else if (reason < PauseTokens.Length) _pausedLine = PausedPrefix + PauseTokens[reason];
                else _pausedLine = "PAUSED";
                if (pausedText != null && pausedText.text != _pausedLine) pausedText.text = _pausedLine;
            }
            if (paused != _pausedShown)
            {
                _pausedShown = paused;
                if (pausedText != null && pausedText.gameObject.activeSelf != paused) pausedText.gameObject.SetActive(paused);
            }
            if (pausedChipBackground != null && paused != _chipPaused)
            {
                _chipPaused = paused;
                pausedChipBackground.color = paused ? ChipBackPaused : ChipBackRunning;
            }
        }

        // ------------------------------------------------------------------ pause blockers (precedence: sleep lock, report, minigame, dialogue, digest)

        private int ResolvePauseReason()
        {
            if (ticker != null && ticker.IsLocked) return PauseSleep;
            if (_report == null) _report = FindAnyObjectByType<WorldReportUI>(FindObjectsInactive.Include);
            if (_report != null && _report.IsVisible) return PauseReport;
            if (MinigameDirector.IsActive) return PauseMinigame;
            if (AnyDialogueOpen()) return PauseDialogue;
            if (_digest == null) _digest = FindAnyObjectByType<AwayDigestUI>(FindObjectsInactive.Include);
            if (_digest != null && _digest.IsShowing) return PauseDigest;
            return PauseOther;
        }

        private bool AnyDialogueOpen()
        {
            if (_runners == null)
            {
                _runners = FindObjectsByType<DialogueRunner>(FindObjectsInactive.Include);
                return ScanRunners(_runners);
            }
            for (int i = 0; i < _runners.Length; i++)
            {
                if (_runners[i] == null) // a runner was destroyed -> rescan once
                {
                    _runners = FindObjectsByType<DialogueRunner>(FindObjectsInactive.Include);
                    return ScanRunners(_runners);
                }
            }
            return ScanRunners(_runners);
        }

        private static bool ScanRunners(DialogueRunner[] runners)
        {
            if (runners == null) return false;
            for (int i = 0; i < runners.Length; i++)
            {
                DialogueRunner r = runners[i];
                if (r != null && r.isActiveAndEnabled && r.IsOpen) return true;
            }
            return false;
        }
    }
}
