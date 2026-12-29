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
            // --- AAA Wave 4: screen-edge law vignette + toast slide-in easing
            l.Add(T("HudPolish_ScreenEdgePulse_Format_SourceGuard", HudPolish_ScreenEdgePulse_Format_SourceGuard));
            l.Add(T("HudPolish_LawStatusHudUI_EdgeOverlay_SourceGuard", HudPolish_LawStatusHudUI_EdgeOverlay_SourceGuard));
            l.Add(T("HudPolish_ToastSlide_Format_SourceGuard", HudPolish_ToastSlide_Format_SourceGuard));
            l.Add(T("HudPolish_HudToastUI_Slide_SourceGuard", HudPolish_HudToastUI_Slide_SourceGuard));
            // --- AAA Wave 5: milestone toast accent + sectioned pause legend
            l.Add(T("HudPolish_MilestoneToast_Format_SourceGuard", HudPolish_MilestoneToast_Format_SourceGuard));
            l.Add(T("HudPolish_HudToastUI_MilestoneAccent_SourceGuard", HudPolish_HudToastUI_MilestoneAccent_SourceGuard));
            l.Add(T("HudPolish_PauseMenuLegend_SourceGuard", HudPolish_PauseMenuLegend_SourceGuard));
        }

        private static void HudPolish_ScreenEdgePulse_Format_SourceGuard()
        {
            string edge = ReadSource("Gameplay/Economy/ScreenEdgePulseFormat.cs");
            string code = HudCodeOnly(edge);

            Check.False(code.Contains("using UnityEngine"), "ScreenEdgePulseFormat stays engine-free (no using UnityEngine)");
            Check.False(code.Contains("MonoBehaviour"), "ScreenEdgePulseFormat has no MonoBehaviour");
            Check.True(code.Contains("namespace Underlord.UI"), "ScreenEdgePulseFormat namespace Underlord.UI (UL.Gameplay assembly)");
            Check.True(code.Contains("public struct EdgePulse"), "EdgePulse frame struct");
            Check.True(code.Contains("public static class ScreenEdgePulseFormat"), "static format class");

            // Constants in the brief's bands.
            Check.True(code.Contains("public const float InvestigatingMinAlpha = 0.05f;"), "investigating floor 0.05");
            Check.True(code.Contains("public const float InvestigatingMaxAlpha = 0.08f;"), "investigating ceiling 0.08");
            Check.True(code.Contains("public const float WantedMinAlpha = 0.10f;"), "wanted trough 0.10");
            Check.True(code.Contains("public const float WantedMaxAlpha = 0.16f;"), "wanted peak 0.16");
            Check.True(code.Contains("public const float ReducedMotionAlpha = 0.12f;"), "reduced-motion steady 0.12");
            Check.True(code.Contains("public const float WantedBreathHz = 1.0f;"), "wanted breathing 1.0 Hz");
            Check.True(code.Contains("public const float ArrestBreathHz = 1.2f;"), "arrest breathing 1.2 Hz");
            Check.True(code.Contains("public const float FlushAlpha = 0.35f;"), "flush peak 0.35");
            Check.True(code.Contains("public const float FlushSeconds = 0.5f;"), "flush decay 0.5 s");
            Check.True(code.Contains("public const float MinHeatAmplitude = 0.6f;"), "heat 0 amplitude 0.6");
            Check.True(code.Contains("public const int ToneBlue = 1;") && code.Contains("public const int ToneCrimson = 2;"), "tone ids");

            // API + tier reuse.
            Check.True(code.Contains("HeatPulseFormat.TierClear") && code.Contains("HeatPulseFormat.TierInvestigating")
                && code.Contains("HeatPulseFormat.TierWanted") && code.Contains("HeatPulseFormat.TierWantedDeadOrAlive")
                && code.Contains("HeatPulseFormat.TierUnderArrest"), "tiers reuse HeatPulseFormat tier constants");
            Check.True(code.Contains("public static float Clamp01(float value)"), "Clamp01");
            Check.True(code.Contains("public static int ClampTier(int tier)"), "ClampTier 0..4");
            Check.True(code.Contains("public static float BreathHz(int tier)"), "BreathHz(tier)");
            Check.True(code.Contains("public static int ToneOf(int tier)"), "ToneOf(tier)");
            Check.True(code.Contains("public static float Breath01(int tier, float seconds)"), "Breath01(tier, seconds)");
            Check.True(code.Contains("public static float Flush01(float elapsedSeconds)"), "Flush01(elapsed)");
            Check.True(code.Contains("public static bool ShouldFlush(int previousTier, int nextTier)"), "ShouldFlush(prev, next)");
            Check.True(code.Contains("public static float Alpha(int tier, float seconds, float heat01, float flushElapsed, bool reducedMotion)"), "Alpha(tier, seconds, heat01, flushElapsed, reducedMotion)");
            Check.True(code.Contains("public static EdgePulse Evaluate(int tier, float seconds, float heat01, float flushElapsed, bool reducedMotion)"), "Evaluate(...)");

            // Semantics: escalation-only flush into wanted+, clear always 0, reduced motion steady, NaN guards.
            Check.True(code.Contains("return n > p && n >= HeatPulseFormat.TierWanted;"), "flush only on escalation into wanted or above");
            Check.True(code.Contains("return flush > body ? flush : body;"), "flush raises the breathing body (never exceeds FlushAlpha)");
            Check.True(code.Contains("if (t <= HeatPulseFormat.TierClear) return 0f;"), "clear -> 0");
            Check.True(code.Contains("if (reducedMotion) return ReducedMotionAlpha;"), "reduced motion -> steady faint alpha");
            Check.True(code.Contains("if (float.IsNaN(seconds) || float.IsInfinity(seconds)) return 0f;"), "NaN/Infinity clock guard");
            Check.True(code.Contains("if (float.IsNaN(elapsedSeconds)) return 0f;"), "NaN flush guard");
            Check.True(code.Contains("double cycles = (double)seconds * BreathHz(t);"), "breathing phase in double");
            Check.True(code.Contains("case HeatPulseFormat.TierWanted: return ToneCrimson;") && code.Contains("case HeatPulseFormat.TierUnderArrest: return ToneBlue;"), "wanted crimson / investigating + arrest blue");
        }

        private static void HudPolish_LawStatusHudUI_EdgeOverlay_SourceGuard()
        {
            string law = ReadSource("UI/LawStatusHudUI.cs");
            string code = HudCodeOnly(law);
            string tick = HudMethodBody(code, "private void TickEdgePulse()");
            string apply = HudMethodBody(code, "private void ApplyEdge(EdgePulse pulse)");
            string build = HudMethodBody(code, "private void EnsureEdgeBuilt(Transform parent)");
            string refresh = HudMethodBody(code, "public void RefreshNow()");

            Check.True(code.Contains("public const string EdgeRootName = \"HUD_EdgePulse\";"), "overlay named HUD_EdgePulse (HudTitleGate picks up HUD_* direct children)");
            Check.True(code.Contains("public const int EdgeTextureSize = 64;"), "64x64 gradient texture");
            Check.True(code.Contains("public const float EdgeAlphaEpsilon = 0.002f;"), "alpha write epsilon 0.002");

            // Lazy, once, static gradient.
            Check.True(code.Contains("EnsureEdgeBuilt(parent);"), "overlay built from EnsureBuilt (lazy, first refresh)");
            Check.True(build.Contains("if (_edgeRoot != null || parent == null) return;"), "EnsureEdgeBuilt is once-only");
            Check.True(build.Contains("UiKit.MakeStretchedImage(parent, EdgeRootName, sprite,"), "full-stretch Image under the same parent as HUD_LawChip");
            Check.True(build.Contains("edge.raycastTarget = false;"), "overlay never takes raycasts");
            Check.True(build.Contains("AddComponent<CanvasGroup>()"), "CanvasGroup on the overlay root");
            Check.True(build.Contains("group.alpha = 1f;") && build.Contains("group.interactable = false;") && build.Contains("group.blocksRaycasts = false;"), "CanvasGroup values fixed at 1 / false / false (gate records + restores them)");
            Check.True(!build.Contains("group.alpha = 0"), "driver never fights the gate over CanvasGroup alpha");
            Check.True(build.Contains("_edgeRoot.transform.SetAsFirstSibling();"), "first sibling: draws beneath HUD widgets");
            Check.True(build.Contains("SetActiveSafe(_edgeRoot, false);"), "starts hidden");
            Check.True(code.Contains("private static Sprite AcquireEdgeSprite()"), "static sprite cache");
            Check.True(code.Contains("if (_edgeSprite != null) return _edgeSprite;"), "sprite built lazily once");
            Check.True(code.Contains("if (_edgeTexture == null) _edgeTexture = BuildEdgeTexture();"), "texture built lazily once (shared)");
            Check.True(code.Contains("new Texture2D(EdgeTextureSize, EdgeTextureSize, TextureFormat.RGBA32, false)"), "RGBA32 64x64 runtime texture");
            Check.True(code.Contains("Sprite.Create(_edgeTexture,"), "Sprite from the runtime texture");

            // Shared gradient lifetime (Ada Wave 4 audit MINOR-2): HideAndDontSave + ref-counted release.
            string destroy = HudMethodBody(code, "private void OnDestroy()");
            string release = HudMethodBody(code, "private void ReleaseEdgeAssets()");
            Check.True(code.Contains("private static int _edgeUsers;"), "static ref count for the shared gradient");
            Check.True(code.Contains("private bool _edgeAcquired;"), "per-instance acquire flag");
            Check.True(code.Contains("_edgeUsers++;"), "EnsureEdgeBuilt counts this instance as a user");
            Check.True(code.Contains("_edgeSprite.hideFlags = HideFlags.HideAndDontSave;"), "sprite HideFlags.HideAndDontSave");
            Check.True(code.Contains("tex.hideFlags = HideFlags.HideAndDontSave;"), "texture HideFlags.HideAndDontSave");
            Check.True(destroy.Contains("ReleaseEdgeAssets();"), "OnDestroy releases the shared gradient");
            Check.True(release.Length > 0, "ReleaseEdgeAssets found");
            Check.True(release.Contains("_edgeUsers--;") && release.Contains("if (_edgeUsers > 0) return;"), "last live instance only (ref count)");
            Check.True(release.Contains("DestroyShared(_edgeSprite);") && release.Contains("_edgeSprite = null;"), "sprite destroyed + static ref nulled");
            Check.True(release.Contains("DestroyShared(_edgeTexture);") && release.Contains("_edgeTexture = null;"), "texture destroyed + static ref nulled");
            Check.True(code.Contains("if (Application.isPlaying) Destroy(asset);") && code.Contains("else DestroyImmediate(asset);"), "Destroy while playing / DestroyImmediate otherwise");
            Check.True(code.Contains("if (!_edgeAcquired) return;"), "release is idempotent");

            // Tick: unscaled, paused-hide, reduced motion, pure evaluate, no allocs.
            Check.True(tick.Length > 0, "TickEdgePulse found");
            Check.True(tick.Contains("if (Time.timeScale <= 0f || _edgeTier <= 0)"), "hidden when paused (timeScale <= 0) or clear");
            Check.True(tick.Contains("UiTransitionFormat.ReducedMotion(AccessibilityState.CameraBob)"), "reduced motion via CameraBob");
            Check.True(tick.Contains("ScreenEdgePulseFormat.Evaluate(_edgeTier, _edgeClock, _edgeHeat01, _edgeFlushElapsed, reduced)"), "frame from the pure Evaluate");
            Check.True(tick.Contains("Time.unscaledDeltaTime"), "unscaled dt");
            Check.True(tick.Contains("if (!float.IsNaN(dt) && dt > 0f)"), "dt guard");
            Check.False(tick.Contains("new "), "no allocations in TickEdgePulse");
            Check.False(tick.Contains("ToString(") || tick.Contains("string.") || tick.Contains("$\""), "no string building in TickEdgePulse");
            Check.True(hud_count(apply, "new ") == 1 && apply.Contains("_edgeImage.color = new Color(pulse.R, pulse.G, pulse.B, pulse.A);"), "ApplyEdge writes only the Image colour struct");
            Check.True(apply.Contains("Mathf.Abs(pulse.A - _edgeAppliedA) <= EdgeAlphaEpsilon"), "alpha written only on change > epsilon");
            Check.True(apply.Contains("SetActiveSafe(_edgeRoot, true);"), "root activated only when a frame is written");

            // Updates / events / lifecycle.
            Check.True(code.Contains("TickHeatPulse();\n            TickEdgePulse();"), "one tick in the existing Update next to TickHeatPulse");
            Check.Equal(1, hud_count(code, "private void Update()"), "still exactly one Update");
            Check.True(refresh.Contains("SetEdgeState(tier, heat);"), "tier/heat fed from RefreshNow (state + events)");
            Check.True(refresh.Contains("ScreenEdgePulseFormat.ShouldFlush(_lastPulseTier, tier)"), "flush triggered only on escalation");
            Check.True(code.Contains("_edgeFlushElapsed = 0f;"), "flush clock restarts at 0");
            Check.True(code.Contains("private void ResetEdgeState()") && code.Contains("ResetEdgeState();"), "edge resets with the pulse baseline (state replaced / disable / no game)");
            Check.True(code.Contains("if (_edgeRoot != null)"), "edge root destroyed in OnDestroy");
            Check.True(code.Contains("public bool EdgePulseActive") && code.Contains("public float EdgeAlpha") && code.Contains("public int EdgeTier"), "read-outs present");
            Check.True(law.Contains("HUD_EdgePulse"), "doc comment names the overlay");
            Check.True(!code.Contains("HudTitleGate"), "no gate reference: relies on the HUD_ prefix + CanvasGroup");
            Check.False(code.Contains("sizeDelta") || code.Contains("anchorMin") || code.Contains("anchorMax"), "no rect/anchor changes in LawStatusHudUI");
            Check.True(code.Contains("public const string RootName = \"HUD_LawChip\";"), "HUD_LawChip root name unchanged");
        }

        private static int hud_count(string haystack, string needle)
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

        private static void HudPolish_ToastSlide_Format_SourceGuard()
        {
            string toast = ReadSource("Gameplay/Economy/ToastSlideFormat.cs");
            string code = HudCodeOnly(toast);

            Check.False(code.Contains("using UnityEngine"), "ToastSlideFormat stays engine-free (no using UnityEngine)");
            Check.False(code.Contains("MonoBehaviour"), "ToastSlideFormat has no MonoBehaviour");
            Check.True(code.Contains("namespace Underlord.UI"), "ToastSlideFormat namespace Underlord.UI (UL.Gameplay assembly)");
            Check.True(code.Contains("public static class ToastSlideFormat"), "static format class");
            Check.True(code.Contains("public const float SlideSeconds = 0.18f;"), "slide 0.18 s");
            Check.True(code.Contains("public const float SlidePixels = 16f;"), "slide 16 px");
            Check.True(code.Contains("public const float HideSeconds = 0.12f;"), "hide fade 0.12 s");
            Check.True(code.Contains("public static float InAlpha(float elapsedSeconds, bool reducedMotion = false)"), "InAlpha(elapsed, reducedMotion)");
            Check.True(code.Contains("public static float OutAlpha(float remainingSeconds, bool reducedMotion = false)"), "OutAlpha(remaining, reducedMotion)");
            Check.True(code.Contains("public static float AlphaAt(float elapsedSeconds, float remainingSeconds, bool reducedMotion = false)"), "AlphaAt(elapsed, remaining, reducedMotion)");
            Check.True(code.Contains("public static float OffsetAt(float elapsedSeconds, bool reducedMotion = false)"), "OffsetAt(elapsed, reducedMotion)");
            Check.True(code.Contains("public static bool Finished(float elapsedSeconds, bool reducedMotion = false)"), "Finished(elapsed, reducedMotion)");
            Check.True(code.Contains("public static bool ReducedMotion(bool cameraBobEnabled)"), "ReducedMotion rule");
            Check.True(code.Contains("return UiTransitionFormat.EaseOutCubic(t);"), "ease-out cubic shared with UiTransitionFormat");
            Check.True(code.Contains("return SlidePixels * (1f - EaseOutCubic(Progress(elapsedSeconds, SlideSeconds)));"), "offset eases from SlidePixels to 0");
            Check.True(code.Contains("float outAlpha = OutAlpha(remainingSeconds, false);"), "AlphaAt combines in + out");
            Check.True(code.Contains("return inAlpha < outAlpha ? inAlpha : outAlpha;"), "AlphaAt = min(in, out)");
            Check.True(code.Contains("if (reducedMotion) return EndAlpha;") && code.Contains("if (reducedMotion) return 0f;") && code.Contains("if (reducedMotion) return true;"), "reduced motion snaps alpha / offset / finished");
            Check.True(code.Contains("if (float.IsNaN(remainingSeconds)) return EndAlpha;"), "NaN remaining guard");
        }

        private static void HudPolish_HudToastUI_Slide_SourceGuard()
        {
            string toast = ReadSource("UI/HudToastUI.cs");
            string code = HudCodeOnly(toast);
            string update = HudMethodBody(code, "private void Update()");
            string apply = HudMethodBody(code, "private void ApplySlide(bool force)");
            string show = HudMethodBody(code, "private void ShowInternal(string message, Color color, float seconds, bool milestone)");
            string hide = HudMethodBody(code, "public void Hide()");

            Check.True(code.Contains("ToastSlideFormat.AlphaAt(_elapsed, _remaining, reduced)"), "alpha from ToastSlideFormat.AlphaAt");
            Check.True(code.Contains("ToastSlideFormat.OffsetAt(_elapsed, reduced)"), "offset from ToastSlideFormat.OffsetAt");
            Check.True(code.Contains("ToastSlideFormat.SlideSeconds"), "slide duration constant used");
            Check.True(code.Contains("ToastSlideFormat.HideSeconds"), "hide fade window constant used");
            Check.True(code.Contains("UiTransitionFormat.ReducedMotion(AccessibilityState.CameraBob)"), "reduced motion via CameraBob");
            Check.True(code.Contains("public const float SlideAlphaEpsilon = 0.002f;") && code.Contains("public const float SlideOffsetEpsilon = 0.05f;"), "write epsilons");
            Check.True(update.Length > 0 && update.Contains("Time.unscaledDeltaTime"), "toast ticks on unscaled time");
            Check.False(code.Contains("Time.deltaTime"), "never scaled deltaTime");
            Check.True(update.Contains("_remaining <= ToastSlideFormat.HideSeconds"), "out-fade inside the last HideSeconds of the existing timer");
            Check.True(update.Contains("if (_remaining <= 0f)") && update.Contains("Hide();"), "existing hide moment unchanged (remaining <= 0)");
            Check.True(update.Contains("_slideSettled = true;") && update.Contains("ApplySlide(true);"), "exact rest frame on slide settle");
            Check.False(update.Contains("new ") || update.Contains("ToString(") || update.Contains("$\""), "no allocations / strings in Update");

            // Base position captured once; no layout-group fighting / anchors / names touched.
            Check.True(code.Contains("_baseX = _toastRect.anchoredPosition.x;") && code.Contains("_baseY = _toastRect.anchoredPosition.y;"), "base anchoredPosition captured once");
            Check.True(code.Contains("if (_toastRect == null && !_hasBase)"), "base position captured only once");
            Check.True(code.Contains("_toastRect.anchoredPosition = new Vector2(_baseX, _baseY + offset);"), "slide writes base + offset only");
            Check.True(hide.Contains("_toastRect.anchoredPosition = new Vector2(_baseX, _baseY);"), "Hide restores the resting position");
            Check.False(code.Contains("LayoutGroup"), "no layout group manipulation");
            Check.False(code.Contains("SetAsLastSibling") || code.Contains("SetAsFirstSibling") || code.Contains("SetSiblingIndex"), "sibling order / z-order untouched");
            Check.False(code.Contains("anchorMin") || code.Contains("anchorMax") || code.Contains("sizeDelta"), "anchors / size untouched");
            Check.False(code.Contains("CanvasGroup"), "fade writes go to Text + Image colours, not a CanvasGroup (HudTitleGate owns its own)");
            Check.True(code.Contains("toastText.color = new Color(_tone.r, _tone.g, _tone.b, alpha);"), "text tone + alpha written");
            Check.True(code.Contains("_toastBackdrop.color = new Color(b.r, b.g, b.b, b.a * alpha);"), "pill alpha scaled from the cached base colour");
            Check.True(apply.Contains("Mathf.Abs(alpha - _appliedAlpha) > SlideAlphaEpsilon"), "alpha written only on change > epsilon");
            Check.True(apply.Contains("Mathf.Abs(offset - _appliedOffset) > SlideOffsetEpsilon"), "offset written only on change > epsilon");
            Check.True(show.Contains("_elapsed = 0f;") && show.Contains("_slideSettled = false;") && show.Contains("ApplySlide(true);"), "Show restarts the slide cleanly and force-writes the first frame");
            Check.True(show.Contains("IsShowing = true;") && show.Contains("_remaining = s;"), "Show keeps the timer / IsShowing contract");
            Check.True(code.Contains("if (IsShowing) return;") || update.Contains("if (!IsShowing) return;"), "no work while hidden");
            Check.True(code.Contains("public bool IsShowing { get; private set; }") && code.Contains("public float Remaining { get { return _remaining; } }"), "public read-outs unchanged");
            Check.True(toast.Contains("HUD_Toast"), "HUD_Toast doc reference intact");
            // Existing public Show signatures stay intact (the body moved to ShowInternal for the milestone overloads).
            Check.True(code.Contains("public void Show(string message, Color color, float seconds = DefaultSeconds)"), "Show(string, Color, float) signature intact");
            Check.True(code.Contains("public void Show(string message, CrewFormat.CrewToast kind, int loyalty, float seconds = DefaultSeconds)"), "crew Show overload intact");
        }

        // ------------------------------------------------------------------ AAA Wave 5: milestone toast accent

        private static void HudPolish_MilestoneToast_Format_SourceGuard()
        {
            string src = ReadSource("Gameplay/Economy/MilestoneToastFormat.cs");
            string code = HudCodeOnly(src);

            Check.False(code.Contains("using UnityEngine"), "MilestoneToastFormat stays engine-free (no using UnityEngine)");
            Check.False(code.Contains("MonoBehaviour"), "MilestoneToastFormat has no MonoBehaviour");
            Check.True(code.Contains("namespace Underlord.UI"), "namespace Underlord.UI (UL.Gameplay assembly)");
            Check.True(code.Contains("public enum MilestoneToastKind"), "milestone kind enum");
            Check.True(code.Contains("Plain = 0") && code.Contains("Money = 1") && code.Contains("Respect = 2") && code.Contains("Rank = 3"), "four kinds: Plain / Money / Respect / Rank");
            Check.True(code.Contains("public struct MilestoneColor"), "engine-free colour struct");
            Check.True(code.Contains("public static class MilestoneToastFormat"), "static format class");

            Check.True(code.Contains("public const float DefaultSeconds = 2.5f;"), "default seconds 2.5 mirror");
            Check.True(code.Contains("public const float MilestoneBonusSeconds = 0.8f;"), "milestone bonus +0.8 s");
            Check.True(code.Contains("public const string AccentHex = \"#F2B84B\";"), "gold accent hex #F2B84B");
            Check.True(code.Contains("public const string TitleHex = \"#FFF0C2\";"), "bright title hex #FFF0C2");
            Check.True(code.Contains("public const string PillHex = \"#1A1206\";"), "warm pill tint hex #1A1206");
            Check.True(code.Contains("public static readonly MilestoneColor Accent = new MilestoneColor(0.949020f, 0.721569f, 0.294118f);"), "accent rgb token");
            Check.True(code.Contains("public static readonly MilestoneColor Title = new MilestoneColor(1.000000f, 0.941176f, 0.760784f);"), "title rgb token");
            Check.True(code.Contains("public static readonly MilestoneColor PillTint = new MilestoneColor(0.101961f, 0.070588f, 0.023529f);"), "pill rgb token");

            Check.True(code.Contains("public static bool IsMilestone(string text)"), "IsMilestone(text)");
            Check.True(code.Contains("public static MilestoneToastKind Classify(string text)"), "Classify(text)");
            Check.True(code.Contains("public static float DisplaySeconds(float baseSeconds, bool milestone)"), "DisplaySeconds(base, milestone)");
            Check.True(code.Contains("public static MilestoneColor TitleOf(MilestoneColor baseColor, bool milestone)"), "TitleOf(base, milestone)");
            Check.True(code.Contains("public static MilestoneColor PillOf(MilestoneColor baseColor, bool milestone)"), "PillOf(base, milestone)");

            // Rules + allocation-free scan.
            Check.True(code.Contains("if (float.IsNaN(b) || float.IsInfinity(b) || b <= 0f) b = DefaultSeconds;"), "NaN/Infinity/<=0 base falls back to default");
            Check.True(code.Contains("return milestone ? b + MilestoneBonusSeconds : b;"), "milestone = base + 0.8; normal unchanged");
            Check.True(code.Contains("return milestone ? Title : baseColor;"), "milestone title colour");
            Check.True(code.Contains("return milestone ? PillTint : baseColor;"), "milestone pill tint");
            Check.True(code.Contains("if (start >= end || text[start] != '$') return false;"), "money rule: trimmed line starts with $");
            Check.True(code.Contains("if (c >= '0' && c <= '9') return true;"), "money rule: requires a digit");
            Check.True(code.Contains("ContainsAscii(text, start, end, \"milestone\")"), "milestone word rule");
            Check.True(code.Contains("ContainsAscii(text, start, end, \"respect up\")"), "respect up rule");
            Check.True(code.Contains("ContainsAscii(text, start, end, \"level up\")"), "level up rule");
            Check.True(code.Contains("ContainsAscii(text, start, end, \"empire level\")"), "empire level rule");
            Check.True(code.Contains("ContainsAscii(text, start, end, \"new rank\")"), "new rank rule");
            Check.True(code.Contains("private static bool ContainsAscii(string text, int start, int end, string needle)"), "ASCII-only scanner");
            Check.True(code.Contains("if (a >= 'A' && a <= 'Z') a = (char)(a + 32);"), "ASCII fold without ToLower / culture");
            Check.False(code.Contains("ToLower(") || code.Contains("ToUpper("), "no culture-sensitive case calls");
            Check.False(code.Contains("Regex") || code.Contains("string.Split") || code.Contains(".Split("), "no regex / Split in the pure helper");
            Check.False(code.Contains(".Trim("), "no Trim allocation (index scan)");
            Check.False(code.Contains("Substring("), "no Substring allocation");
        }

        private static void HudPolish_HudToastUI_MilestoneAccent_SourceGuard()
        {
            string toast = ReadSource("UI/HudToastUI.cs");
            string code = HudCodeOnly(toast);
            string update = HudMethodBody(code, "private void Update()");
            string apply = HudMethodBody(code, "private void ApplySlide(bool force)");
            string showColor = HudMethodBody(code, "public void Show(string message, Color color, float seconds = DefaultSeconds)");
            string showBool = HudMethodBody(code, "public void Show(string message, bool milestone, float seconds = DefaultSeconds)");
            string showMilestone = HudMethodBody(code, "public void ShowMilestone(string message)");
            string showInternal = HudMethodBody(code, "private void ShowInternal(string message, Color color, float seconds, bool milestone)");
            string accent = HudMethodBody(code, "private void EnsureAccentBuilt()");
            string hide = HudMethodBody(code, "public void Hide()");

            // Geometry constants + lazy accent child.
            Check.True(code.Contains("public const string AccentNodeName = \"HUD_Toast_Accent\";"), "accent node HUD_Toast_Accent");
            Check.True(code.Contains("public const float AccentWidth = 4f;"), "4 px accent bar");
            Check.True(code.Contains("public const float AccentInsetX = 4f;") && code.Contains("public const float AccentInsetY = 6f;"), "4 px left / 6 px top-bottom insets");
            Check.True(code.Contains("private bool _accentBuilt;") && code.Contains("private Image _accentImage;"), "accent state fields");
            Check.True(code.Contains("if (!_accentBuilt) EnsureAccentBuilt();"), "accent built from setup (first Show)");
            Check.True(accent.Contains("if (_accentBuilt || toastRoot == null) return;") && accent.Contains("_accentBuilt = true;"), "EnsureAccentBuilt is once-only + null-safe");
            Check.True(accent.Contains("UiKit.MakeImage(toastRoot.transform, AccentNodeName, null,"), "accent is an Image child under HUD_Toast");
            Check.True(accent.Contains("Vector2.zero, new Vector2(0f, 1f),"), "accent anchors (0,0)-(0,1) left stretch");
            Check.True(accent.Contains("new Vector2(AccentInsetX, AccentInsetY), new Vector2(AccentInsetX + AccentWidth, -AccentInsetY), false);"), "accent rect: 4 px wide, 4 px in, 6 px top/bottom, raycast off");
            Check.True(accent.Contains("_accentImage.raycastTarget = false;"), "accent raycastTarget false");
            Check.True(accent.Contains("SetActiveSafe(_accentImage.gameObject, false);"), "accent starts hidden");
            Check.False(code.Contains("new GameObject("), "no hand-built GameObject (uses UiKit.MakeImage)");

            // Public API: old Show auto-detects; explicit overloads opt in/out.
            Check.True(showColor.Contains("ShowInternal(message, color, seconds, MilestoneToastFormat.IsMilestone(message));"), "Show(string, Color, float) auto-detects via pure rule");
            Check.True(showBool.Contains("ShowInternal(message, Cream, seconds, milestone);"), "Show(string, bool, float) explicit");
            Check.True(showMilestone.Contains("ShowInternal(message, Cream, DefaultSeconds, true);"), "ShowMilestone(message) helper");
            Check.True(showInternal.Contains("s = MilestoneToastFormat.DisplaySeconds(s, milestone);"), "timer extension via pure DisplaySeconds");
            Check.True(showInternal.Contains("MilestoneColor title = MilestoneToastFormat.Title;"), "milestone title colour from token");
            Check.True(showInternal.Contains("_milestoneStyle = milestone;"), "milestone style flag cached");
            Check.True(showInternal.Contains("if (_accentImage != null) SetActiveSafe(_accentImage.gameObject, _milestoneStyle);"), "accent shown only for milestone toasts");
            Check.True(showInternal.Contains("_elapsed = 0f;") && showInternal.Contains("_slideSettled = false;") && showInternal.Contains("ApplySlide(true);"), "slide restarts cleanly");
            Check.True(hide.Contains("_milestoneStyle = false;"), "Hide resets the milestone style");

            // Slide/fade alpha carries the accent + pill tint; normal toasts keep the captured colour.
            Check.True(apply.Contains("Color b = _backdropBase;"), "normal pill keeps the captured colour");
            Check.True(apply.Contains("MilestoneColor pillTint = MilestoneToastFormat.PillTint;"), "milestone pill tint");
            Check.True(apply.Contains("_toastBackdrop.color = new Color(b.r, b.g, b.b, b.a * alpha);"), "pill alpha still scaled from base");
            Check.True(apply.Contains("if (_accentImage != null && _accentImage.gameObject.activeSelf)"), "accent alpha only when active");
            Check.True(apply.Contains("_accentImage.color = new Color(accent.R, accent.G, accent.B, alpha);"), "accent alpha follows the slide/fade alpha");
            Check.True(apply.Contains("Mathf.Abs(alpha - _appliedAlpha) > SlideAlphaEpsilon"), "accent writes stay behind the alpha epsilon");
            Check.True(code.Contains("toastText.color = new Color(_tone.r, _tone.g, _tone.b, alpha);"), "title writes tone + alpha unchanged");

            // No per-frame allocation / strings; reduced motion + existing slide logic untouched.
            Check.False(update.Contains("new ") || update.Contains("ToString(") || update.Contains("$\""), "no allocations / strings in Update");
            Check.False(apply.Contains("new string") || apply.Contains("ToString(") || apply.Contains("$\""), "no string allocations in ApplySlide");
            Check.True(code.Contains("UiTransitionFormat.ReducedMotion(AccessibilityState.CameraBob)"), "reduced motion path unchanged");
            Check.False(code.Contains("LayoutGroup"), "no layout group manipulation");
            Check.False(code.Contains("CanvasGroup"), "no CanvasGroup (HudTitleGate owns its own)");
            Check.False(code.Contains("SetAsLastSibling") || code.Contains("SetAsFirstSibling") || code.Contains("SetSiblingIndex"), "sibling order untouched");
        }

        private static void HudPolish_PauseMenuLegend_SourceGuard()
        {
            string format = ReadSource("Gameplay/Economy/PauseMenuFormat.cs");
            string fmt = HudCodeOnly(format);
            Check.False(fmt.Contains("using UnityEngine"), "PauseMenuFormat stays engine-free");
            Check.True(fmt.Contains("public const int LegendSectionCount = 5;"), "five legend sections");
            Check.True(fmt.Contains("public const string LegendMovementRow = \"[WASD] Move · [Shift] Sprint\";"), "Movement row");
            Check.True(fmt.Contains("public const string LegendInteractRow = \"[E] Interact · [I] Bag · [Tab] Phone\";"), "Interact row (keeps [I] Bag)");
            Check.True(fmt.Contains("public const string LegendMenusRow = \"[M] Map · [R] War Room · [J] Charter\";"), "Menus row");
            Check.True(fmt.Contains("public const string LegendScreensRow = \"[O] Contacts · [K] Clipboard · [V] Reading\";"), "Screens row");
            Check.True(fmt.Contains("public const string LegendExtrasRow = \"[Esc] Pause · Still: hold [X] pour, tap [S] shake\";"), "Extras row (Esc Pause added; pour hold, shake tap)");
            Check.True(fmt.Contains("public const string LegendHeaders = LegendMovementHeader + \"\\n\" + LegendInteractHeader"), "LegendHeaders const");
            Check.True(fmt.Contains("public const string LegendEntries = LegendMovementRow + \"\\n\" + LegendInteractRow"), "LegendEntries const");
            Check.True(fmt.Contains("public struct LegendRow"), "LegendRow struct");
            Check.True(fmt.Contains("public static LegendRow LegendRowAt(int index)"), "LegendRowAt(index)");
            Check.True(fmt.Contains("public static string LegendLineAt(int index)"), "LegendLineAt(index)");
            Check.True(fmt.Contains("public static string LegendSections()"), "LegendSections()");
            Check.True(fmt.Contains("public const int LegendMaxLineChars = 64;") && fmt.Contains("public const int LegendMaxEntryChars = 52;"), "fit budgets");
            Check.False(fmt.Contains("ControlsLine1") || fmt.Contains("ControlsLine2"), "old two-line consts removed");
            Check.True(fmt.Contains("public const string Hint = \"[W/S] select · [Enter] confirm · [Esc] resume\";"), "pause hint unchanged");

            string ui = ReadSource("UI/PauseMenuUI.cs");
            Check.True(ui.Contains("UiKit.MakeText(frame, \"PAUSE_Controls_Headers\", PauseMenuFormat.LegendHeaders, 16, UiKit.Amber, true, TextAnchor.UpperLeft,"), "header column: 16 Bold amber, upper-left");
            Check.True(ui.Contains("0.5f, 1f, 0f, 1f, -218f, -584f, 100f, 108f);"), "header rect: x -218, y -584, 100 x 108");
            Check.True(ui.Contains("UiKit.MakeText(frame, \"PAUSE_Controls\", PauseMenuFormat.LegendEntries, 16, UiKit.Muted, false, TextAnchor.UpperLeft,"), "entries column: 16 muted, upper-left");
            Check.True(ui.Contains("0.5f, 1f, 0f, 1f, -104f, -584f, 420f, 108f);"), "entries rect: x -104, y -584, 420 x 108");
            Check.True(ui.Contains("controlsHeadersText.lineSpacing = 1.1f;") && ui.Contains("controlsText.lineSpacing = 1.1f;"), "both columns share lineSpacing 1.1 (row-aligned)");
            Check.True(ui.Contains("0f, 0f, 760f, 760f, true);"), "PAUSE_Frame 760 x 760");
            Check.True(ui.Contains("0f, 0f, 760f, 760f, false);"), "PAUSE_Outline 760 x 760");
            Check.True(ui.Contains("SetText(controlsHeadersText, PauseMenuFormat.LegendHeaders);"), "Refresh writes the headers");
            Check.True(ui.Contains("SetText(controlsText, PauseMenuFormat.LegendEntries);"), "Refresh writes the entries");
            Check.True(ui.Contains("UiKit.MakeText(frame, \"PAUSE_Hint\", PauseMenuFormat.Hint, 17, UiKit.Muted, false, TextAnchor.MiddleCenter,\n                0.5f, 0f, 0.5f, 0f, 0f, 22f, 660f, 26f);"), "PAUSE_Hint stays bottom-anchored y 22");
            // No overlap inside the 760 card: feedback -540..-566, legend -584..-692, hint -712..-738.
            Check.True(584f + 108f <= 760f - 22f - 26f - 20f, "legend block clears PAUSE_Hint by >= 20 px");
            Check.True(540f + 26f <= 584f, "legend block starts below the feedback band");
            Check.True(ui.Contains("Time.timeScale = 0") && ui.Contains("UiTransition.Activate(panelRoot)"), "timeScale + UiTransition untouched");
            Check.True(ui.Contains("\"PAUSE_Row_\" + (i + 1)"), "row node names unchanged");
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
