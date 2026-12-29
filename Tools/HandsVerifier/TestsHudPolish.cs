using System;
using System.Collections.Generic;

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// AAA HUD counter + heat-bar micro-polish source guards. HudController's clean / dirty cash
    /// rolling counters, change flash and heat pulse, and LawStatusHudUI's wanted / heat chip pulse,
    /// must go through the pure HudCounterFormat / HeatPulseFormat helpers (Gameplay/Economy),
    /// tick on Time.unscaledDeltaTime, snap while Time.timeScale == 0, cache the formatted money
    /// string (no per-frame formatting inside Update), and honour reduced motion via
    /// AccessibilityState.CameraBob. UI files need real uGUI; this harness scans their source text
    /// (the real-DLL csc checker compiles them; the pure maths is covered by EditMode HudCounterTests).
    /// </summary>
    public static partial class Tests
    {
        public static void RegisterHudPolish(List<KeyValuePair<string, Action>> l)
        {
            l.Add(T("HudPolish_PureHelpers_EngineFree_SourceGuard", HudPolish_PureHelpers_EngineFree_SourceGuard));
            l.Add(T("HudPolish_HudController_RollingCounters_Flash_SourceGuard", HudPolish_HudController_RollingCounters_Flash_SourceGuard));
            l.Add(T("HudPolish_HudController_UnscaledTime_Paused_ReducedMotion_SourceGuard", HudPolish_HudController_UnscaledTime_Paused_ReducedMotion_SourceGuard));
            l.Add(T("HudPolish_HudController_HeatPulse_SourceGuard", HudPolish_HudController_HeatPulse_SourceGuard));
            l.Add(T("HudPolish_LawStatusHudUI_WantedPulse_SourceGuard", HudPolish_LawStatusHudUI_WantedPulse_SourceGuard));
        }

        private static void HudPolish_PureHelpers_EngineFree_SourceGuard()
        {
            string counter = ReadSource("Gameplay/Economy/HudCounterFormat.cs");
            string heat = ReadSource("Gameplay/Economy/HeatPulseFormat.cs");

            Check.False(counter.Contains("using UnityEngine"), "HudCounterFormat stays engine-free (no using UnityEngine)");
            Check.False(heat.Contains("using UnityEngine"), "HeatPulseFormat stays engine-free (no using UnityEngine)");
            Check.False(counter.Contains("MonoBehaviour"), "HudCounterFormat has no MonoBehaviour");
            Check.False(heat.Contains("MonoBehaviour"), "HeatPulseFormat has no MonoBehaviour");
            Check.True(counter.Contains("namespace Underlord.UI"), "HudCounterFormat namespace Underlord.UI (UL.Gameplay assembly)");
            Check.True(heat.Contains("namespace Underlord.UI"), "HeatPulseFormat namespace Underlord.UI (UL.Gameplay assembly)");

            Check.True(counter.Contains("public const float RollDuration = 0.35f;"), "roll duration 0.35 s");
            Check.True(counter.Contains("public const float SnapThreshold = 0.5f;"), "snap threshold 0.5");
            Check.True(counter.Contains("public const float FlashDuration = 0.25f;"), "flash 0.25 s");
            Check.True(counter.Contains("public const int MinDisplayed = 0;"), "non-negative display floor");
            Check.True(counter.Contains("public struct HudRollingNumber"), "HudRollingNumber struct");
            Check.True(counter.Contains("public static HudRollingNumber From(int value)"), "From(value) settled seed");
            Check.True(counter.Contains("public bool SetTarget(int target, bool snap = false)"), "SetTarget(target, snap)");
            Check.True(counter.Contains("public void SnapTo(int value)") && counter.Contains("public void SnapToTarget()"), "SnapTo / SnapToTarget");
            Check.True(counter.Contains("public bool Step(float dt)"), "Step(dt) returns Displayed-changed");
            Check.True(counter.Contains("float t = _elapsed / HudCounterFormat.RollDuration;"), "eased over RollDuration");
            Check.True(counter.Contains("if (Math.Abs(_target - _current) <= HudCounterFormat.SnapThreshold)"), "snap threshold inside Step");
            Check.True(counter.Contains("if (float.IsNaN(dt) || dt <= 0f) return false;"), "dt 0 / negative / NaN guard");
            Check.True(counter.Contains("public static float FlashAlpha(float elapsedSeconds, float durationSeconds)"), "FlashAlpha(elapsed, duration)");
            Check.True(counter.Contains("public static int FlashDirection(int previousValue, int newValue)"), "FlashDirection(prev, next)");
            Check.True(counter.Contains("public static bool ReducedMotion(bool cameraBobEnabled)"), "ReducedMotion rule");

            Check.True(heat.Contains("public const float PulseDuration = 0.6f;"), "pulse 0.6 s");
            Check.True(heat.Contains("public const float PulseScaleGain = 0.05f;"), "pulse scale gain 0.05");
            Check.True(heat.Contains("public const float PulsePeakFraction = 0.2f;"), "pulse peak fraction 0.2");
            Check.True(heat.Contains("public static float Pulse(float elapsedSeconds, float durationSeconds)"), "Pulse(elapsed, duration)");
            Check.True(heat.Contains("public static float Scale01(float pulse)"), "Scale01(pulse)");
            Check.True(heat.Contains("public static bool ShouldPulse(int previousHeat, int nextHeat, int previousTier, int nextTier)"), "ShouldPulse(heat, tier)");
            Check.True(heat.Contains("return nextHeat > previousHeat || nextTier > previousTier;"), "pulse only when heat or tier rises");
            Check.True(heat.Contains("public static int StateTier(string stateName)"), "StateTier maps law state ids");
        }

        private static void HudPolish_HudController_RollingCounters_Flash_SourceGuard()
        {
            string hud = ReadSource("UI/HudController.cs");
            string code = HudCodeOnly(hud);

            Check.True(hud.Contains("public sealed class HudController : MonoBehaviour"), "HudController component preserved");
            Check.False(code.Contains("HudTitleGate"), "HudController stays owner-agnostic (no gate reference)");

            Check.True(code.Contains("private HudRollingNumber _cleanRoll;") && code.Contains("private HudRollingNumber _dirtyRoll;"), "two independent rolling counters");
            Check.True(code.Contains("_cleanRoll.SetTarget(") && code.Contains("_dirtyRoll.SetTarget("), "targets set through HudRollingNumber.SetTarget");
            Check.True(code.Contains("_cleanRoll.SnapTo(") && code.Contains("_dirtyRoll.SnapTo("), "first seed / state swap snaps via SnapTo");
            Check.True(code.Contains("_cleanRoll.Step(dt)") && code.Contains("_dirtyRoll.Step(dt)"), "Update advances both rolls with Step(dt)");
            Check.True(code.Contains("HudCounterFormat.ClampNonNegative("), "negative cash guarded via ClampNonNegative");
            Check.True(code.Contains("HudCounterFormat.FlashDirection("), "flash direction from the pure helper");
            Check.True(code.Contains("HudCounterFormat.FlashAlpha("), "flash alpha from the pure helper");
            Check.True(code.Contains("Color.Lerp("), "flash tint is a colour lerp");
            Check.True(code.Contains("UiKit.Green") && code.Contains("UiKit.Red"), "increase green / decrease red tint");
            Check.True(code.Contains("_cleanBaseColor") && code.Contains("_dirtyBaseColor") && code.Contains("_heatBaseColor"), "base colours cached (one capture, no per-frame allocation)");

            // Cached formatted string: PushCleanText / PushDirtyText only rebuild when the rounded integer changes.
            Check.True(code.Contains("private void PushCleanText()") && code.Contains("private void PushDirtyText()"), "cached text push helpers exist");
            Check.True(code.Contains("if (shown == _shownClean) return;") && code.Contains("if (shown == _shownDirty) return;"), "skip rebuild while the rounded displayed integer is unchanged");
            Check.True(code.Contains("HudFormat.LabeledMoney(cleanCashLabel, shown)") && code.Contains("HudFormat.LabeledMoney(dirtyCashLabel, shown)"), "reuses HudFormat.LabeledMoney (settled string unchanged)");
            Check.Equal(1, HudCountOf(code, "cleanCashText.text = "), "clean cash text is assigned in exactly one place (the cached push)");
            Check.Equal(1, HudCountOf(code, "dirtyCashText.text = "), "dirty cash text is assigned in exactly one place (the cached push)");
            Check.False(code.Contains("ToString(\"N0\")"), "no inline ToString(\"N0\") money formatting");
            Check.False(code.Contains("\"$\""), "no inline \"$\" concat");
            Check.False(code.Contains("$\"$"), "no interpolated money string");
        }

        private static void HudPolish_HudController_UnscaledTime_Paused_ReducedMotion_SourceGuard()
        {
            string code = HudCodeOnly(ReadSource("UI/HudController.cs"));
            string update = HudMethodBody(code, "private void Update()");

            Check.True(update.Length > 0, "HudController.Update found");
            Check.Equal(1, HudCountOf(code, "private void Update()"), "one Update tick");
            Check.False(code.Contains("Time.deltaTime"), "never scaled Time.deltaTime");
            Check.True(update.Contains("Time.unscaledDeltaTime"), "ticks on Time.unscaledDeltaTime");
            Check.True(update.Contains("Time.timeScale <= 0f"), "snaps/freezes while Time.timeScale == 0 (paused/modal)");
            Check.True(update.Contains("SettleInstantly();"), "pause/reduced-motion path settles everything instantly");
            Check.True(update.Contains("AccessibilityState.CameraBob"), "reduced motion reads AccessibilityState.CameraBob");
            Check.True(update.Contains("UiTransitionFormat.ReducedMotion(AccessibilityState.CameraBob)"), "reduced motion uses the shared camera-bob rule");
            Check.False(update.Contains("HudFormat."), "Update never formats text strings (rebuilds happen in the cached push helpers)");
            Check.False(update.Contains("ToString("), "no ToString inside Update");
            Check.False(update.Contains("LabeledMoney"), "no money formatting inside Update");

            Check.True(code.Contains("private void SettleInstantly()"), "SettleInstantly helper present");
            Check.True(code.Contains("_cleanRoll.SnapToTarget()") && code.Contains("_dirtyRoll.SnapToTarget()"), "settle snaps both rolls to their targets");
            Check.True(code.Contains("UiTransitionFormat.ReducedMotion(AccessibilityState.CameraBob) || Time.timeScale <= 0f"), "SetCash snaps under reduced motion or pause");
            Check.True(code.Contains("float dt = Time.unscaledDeltaTime;"), "Update reads unscaled dt");
            Check.True(code.Contains("if (float.IsNaN(dt) || dt <= 0f) return;"), "dt guard");

            // Existing wiring / copy untouched.
            Check.True(code.Contains("GameEvents.OnCashChanged += HandleCashChanged") && code.Contains("GameEvents.OnCashChanged -= HandleCashChanged"), "cash event wiring kept");
            Check.True(code.Contains("GameEvents.OnHeatChanged += HandleHeatChanged") && code.Contains("GameEvents.OnHeatChanged -= HandleHeatChanged"), "heat event wiring kept");
            Check.True(code.Contains("HudFormat.DayClockWithPhase(tick, config)"), "day clock phase suffix preserved");
        }

        private static void HudPolish_HudController_HeatPulse_SourceGuard()
        {
            string code = HudCodeOnly(ReadSource("UI/HudController.cs"));

            Check.True(code.Contains("HeatPulseFormat.ShouldPulse(previous, heat)"), "pulse only on an increase (ShouldPulse)");
            Check.True(code.Contains("HeatPulseFormat.Pulse(_heatPulseElapsed, HeatPulseFormat.PulseDuration)"), "pulse envelope from the pure helper");
            Check.True(code.Contains("HeatPulseFormat.Pulse(0f, HeatPulseFormat.PulseDuration)"), "starts from envelope 0");
            Check.True(code.Contains("HeatPulseFormat.Scale01("), "scale from the pure helper");
            Check.True(code.Contains("heatText.rectTransform.localScale = new Vector3(scale, scale, 1f);"), "localScale breathing only (no rect/layout edit)");
            Check.True(code.Contains("heatText.color = Color.Lerp(_heatBaseColor, UiKit.Red, amount);"), "colour lerps toward hot red");
            Check.True(code.Contains("heatText.rectTransform.localScale = Vector3.one;"), "scale restored to 1 at rest");
            Check.True(code.Contains("_heatPulseElapsed = 0f;"), "a new increase restarts the pulse cleanly from 0");
            Check.True(code.Contains("else if (heat < previous)\n            {\n                CancelHeatPulse();\n            }"), "no pulse on a decrease (else-if branch cancels)");
            Check.True(code.Contains("bool sameCity = _hasHeatBaseline && string.Equals(_lastHeatCityId, cityId, System.StringComparison.Ordinal);"), "travel / first reading re-baselines without a pulse");
            Check.True(code.Contains("private void CancelHeatPulse()"), "CancelHeatPulse restores the resting visual");
            Check.True(code.Contains("_heatPulseActive = false;"), "pulse self-clears when done");
            Check.False(code.Contains("sizeDelta"), "no rect/sizeDelta changes");
            Check.False(code.Contains("anchorMin") || code.Contains("anchorMax"), "no anchor changes");
            Check.False(code.Contains("HUD_Heat"), "no node-name lookups added (prefab binding unchanged)");
        }

        private static void HudPolish_LawStatusHudUI_WantedPulse_SourceGuard()
        {
            string law = ReadSource("UI/LawStatusHudUI.cs");
            string code = HudCodeOnly(law);

            Check.True(code.Contains("private bool _pulseActive;"), "pulse state present");
            Check.True(code.Contains("public bool PulseActive"), "PulseActive read-out present");
            Check.True(code.Contains("HeatPulseFormat.StateTier(effective)"), "law tier from the effective state id");
            Check.True(code.Contains("HeatPulseFormat.ShouldPulse(_lastPulseHeat, heat, _lastPulseTier, tier)"), "pulse on heat rise or wanted-tier escalation");
            Check.True(code.Contains("HeatPulseFormat.Pulse(_pulseElapsed, HeatPulseFormat.PulseDuration)"), "envelope from the pure helper");
            Check.True(code.Contains("HeatPulseFormat.Scale01("), "scale from the pure helper");
            Check.True(code.Contains("UiTransitionFormat.ReducedMotion(AccessibilityState.CameraBob)"), "reduced motion honoured");
            Check.True(code.Contains("Time.timeScale <= 0f"), "no pulse while paused (timeScale 0)");
            Check.True(code.Contains("Time.unscaledDeltaTime"), "pulse frames tick on unscaled time");
            Check.False(code.Contains("Time.deltaTime"), "never scaled Time.deltaTime");
            Check.True(code.Contains("_label.rectTransform.localScale = new Vector3(scale, scale, 1f);"), "label scale only (colour + localScale)");
            Check.True(code.Contains("private void HandleStateReplaced() { CancelHeatPulse(); ResetPulseBaseline(); RefreshNow(); }"), "state replaced re-baselines (new game / load never pulses)");
            Check.True(code.Contains("public const string RootName = \"HUD_LawChip\";"), "HUD_LawChip root name unchanged");
            Check.True(code.Contains("Transform parent = _parentOverride != null ? _parentOverride : transform;"), "still builds directly under HUD_Canvas");
            Check.False(code.Contains("sizeDelta") || code.Contains("anchorMin") || code.Contains("anchorMax"), "no rect/anchor changes");
        }

        // ------------------------------------------------------------------ helpers

        private static string HudCodeOnly(string source)
        {
            return string.Join("\n", Array.FindAll(source.Split('\n'), line => !line.TrimStart().StartsWith("//")));
        }

        private static int HudCountOf(string haystack, string needle)
        {
            if (string.IsNullOrEmpty(haystack) || string.IsNullOrEmpty(needle)) return 0;
            int count = 0;
            int index = 0;
            while ((index = haystack.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
            {
                count++;
                index += needle.Length;
            }
            return count;
        }

        private static string HudMethodBody(string source, string signature)
        {
            int start = source.IndexOf(signature, StringComparison.Ordinal);
            if (start < 0) return "";
            int open = source.IndexOf('{', start + signature.Length);
            if (open < 0) return "";
            int depth = 0;
            for (int i = open; i < source.Length; i++)
            {
                char c = source[i];
                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0) return source.Substring(open, i - open + 1);
                }
            }
            return "";
        }
    }
}
