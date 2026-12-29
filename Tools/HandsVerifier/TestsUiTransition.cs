using System;
using System.Collections.Generic;

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// UI transition micro-polish pass: source guards that the shared UiTransition helper exists
    /// with the agreed design (unscaled time, CanvasGroup fade + card scale 0.985 -> 1, open-only
    /// with instant Hide reset, input live while animating, reduced motion via
    /// AccessibilityState.CameraBob, self-disabling player) and that EVERY listed runtime/prefab
    /// screen panel goes through UiTransition.Activate/Show + Deactivate/Hide instead of a bare
    /// SetActive. UI files need real uGUI (compiled by the csc checker, not here).
    /// </summary>
    public static partial class Tests
    {
        public static void RegisterUiTransition(List<KeyValuePair<string, Action>> l)
        {
            l.Add(T("UiTransition_Helper_Design_SourceGuard", UiTransition_Helper_Design_SourceGuard));
            l.Add(T("UiTransition_AllListedScreens_UseHelper_SourceGuard", UiTransition_AllListedScreens_UseHelper_SourceGuard));
        }

        private static void UiTransition_Helper_Design_SourceGuard()
        {
            string helper = ReadSource("UI/UiTransition.cs");
            string player = ReadSource("UI/UiTransitionPlayer.cs");
            string fmt = ReadSource("Gameplay/Economy/UiTransitionFormat.cs");

            Check.True(helper.Contains("public static void Activate(GameObject panel)"), "UiTransition.Activate");
            Check.True(helper.Contains("public static void Deactivate(GameObject panel)"), "UiTransition.Deactivate");
            Check.True(helper.Contains("public static void Show(GameObject panel, Transform card)"), "UiTransition.Show(panel, card)");
            Check.True(helper.Contains("public static void Hide(GameObject panel)"), "UiTransition.Hide(panel)");
            Check.True(helper.Contains("public static Transform FindCard(GameObject panel)"), "UiTransition.FindCard");
            Check.True(helper.Contains("panel.AddComponent<CanvasGroup>()"), "CanvasGroup added lazily on the panel root");
            Check.True(helper.Contains("panel.AddComponent<UiTransitionPlayer>()"), "player added lazily on the panel root");
            Check.True(helper.Contains("AccessibilityState.CameraBob"), "reduced motion reads AccessibilityState.CameraBob");
            Check.True(helper.Contains("UiTransitionFormat.ReducedMotion(AccessibilityState.CameraBob)"), "reduced motion via UiTransitionFormat.ReducedMotion");
            Check.True(helper.Contains("panel.SetActive(true);"), "Activate shows the panel");

            // The player: unscaled time only, restores alpha/scale/raycast/interactable and disables itself.
            Check.True(player.Contains("Time.unscaledDeltaTime"), "ticks on Time.unscaledDeltaTime (works at timeScale 0)");
            Check.False(player.Contains("Time.deltaTime"), "never scaled Time.deltaTime");
            Check.True(player.Contains("_group.alpha = UiTransitionFormat.AlphaTo;"), "alpha restored to 1");
            Check.True(player.Contains("_group.blocksRaycasts = true;") && player.Contains("_group.interactable = true;"), "raycasts + interactable on while animating and at end");
            Check.True(player.Contains("_card.localScale = _cardBaseScale;"), "card base scale restored");
            Check.True(player.Contains("enabled = false;"), "player disables itself when idle/finished");
            Check.True(player.Contains("if (_playing) Stop();"), "OnDisable mid-animation resets the visuals");
            Check.True(player.Contains("UiTransitionFormat.AlphaAt(_elapsed, UiTransitionFormat.FadeSeconds)"), "alpha from the pure format");
            Check.True(player.Contains("UiTransitionFormat.ScaleAt(_elapsed, UiTransitionFormat.FadeSeconds)"), "scale from the pure format");
            Check.True(player.Contains("UiTransitionFormat.Finished(_elapsed, UiTransitionFormat.FadeSeconds)"), "finish from the pure format");

            // Pure formatting constants + curve (also covered by EditMode UiTransitionFormatTests).
            Check.True(fmt.Contains("public const float FadeSeconds = 0.16f;"), "fade 0.16 s");
            Check.True(fmt.Contains("public const float AlphaFrom = 0f;") && fmt.Contains("public const float AlphaTo = 1f;"), "alpha 0 -> 1");
            Check.True(fmt.Contains("public const float ScaleFrom = 0.985f;") && fmt.Contains("public const float ScaleTo = 1f;"), "scale 0.985 -> 1");
            Check.True(fmt.Contains("public static float EaseOutCubic(float t)"), "ease-out cubic");
            Check.True(fmt.Contains("return !cameraBobEnabled;"), "ReducedMotion = camera bob off");
            Check.True(fmt.Contains("public const string FrameSuffix = \"_Frame\";") && fmt.Contains("public const string CardSuffix = \"_Card\";"), "card node suffixes");
            Check.False(fmt.Contains("using UnityEngine"), "UiTransitionFormat stays engine-free (no using UnityEngine)");
        }

        private static void UiTransition_AllListedScreens_UseHelper_SourceGuard()
        {
            // Panel roots wired with UiTransition.Activate/Deactivate (replace the bare SetActiveSafe(panel, true/false)).
            string[][] screens =
            {
                new[] { "UI/VendorScreenUI.cs", "_panel" },
                new[] { "UI/InventoryUI.cs", "_panel" },
                new[] { "UI/PauseMenuUI.cs", "panelRoot" },
                new[] { "UI/SettingsUI.cs", "_panelRoot" },
                new[] { "UI/SaveLoadUI.cs", "_panelRoot" },
                new[] { "UI/ConfirmModalUI.cs", "_panelRoot" },
                new[] { "UI/ContainerScreenUI.cs", "_panel" },
                new[] { "UI/RecipeBenchUI.cs", "_panel" },
                new[] { "UI/CharacterSelectUI.cs", "panelRoot" },
                new[] { "UI/TitleScreenUI.cs", "panelRoot" },
                new[] { "UI/CreditsUI.cs", "_panelRoot" },
                new[] { "UI/ReadingUI.cs", "_panelRoot" },
                new[] { "UI/CharterBoardUI.cs", "_panel" },
                new[] { "UI/ContactsDossierUI.cs", "_panel" },
                new[] { "UI/StaffClipboardUI.cs", "_panelRoot" },
                new[] { "UI/VehiclePanelUI.cs", "_panel" },
                new[] { "UI/EndingUI.cs", "panelRoot" },
                new[] { "UI/SitDownUI.cs", "panelRoot" },
                new[] { "UI/AwayDigestUI.cs", "panelRoot" },
                new[] { "UI/CrisisModalUI.cs", "panelRoot" },
                new[] { "UI/WorldMapController.cs", "panelRoot" }
            };
            for (int i = 0; i < screens.Length; i++)
            {
                string src = ReadSource(screens[i][0]);
                string panel = screens[i][1];
                Check.True(src.Contains("UiTransition.Activate(" + panel + ");"), screens[i][0] + ": opens via UiTransition.Activate(" + panel + ")");
                Check.True(src.Contains("UiTransition.Deactivate(" + panel + ");"), screens[i][0] + ": closes via UiTransition.Deactivate(" + panel + ")");
                Check.False(src.Contains("SetActiveSafe(" + panel + ", true)"), screens[i][0] + ": no bare SetActiveSafe(" + panel + ", true) left");
                Check.False(src.Contains("SetActiveSafe(" + panel + ", false)"), screens[i][0] + ": no bare SetActiveSafe(" + panel + ", false) left");
            }

            // Root wrappers: Sleep / Busted / Tribute animate the full-screen root and scale the _panel card.
            string[] rootScreens = { "UI/SleepSummaryUI.cs", "UI/BustedUI.cs", "UI/TributePromptUI.cs" };
            for (int i = 0; i < rootScreens.Length; i++)
            {
                string src = ReadSource(rootScreens[i]);
                Check.True(src.Contains("UiTransition.Show(_root.gameObject, _panel)"), rootScreens[i] + ": opens via UiTransition.Show(_root, _panel)");
                Check.True(src.Contains("UiTransition.Hide(_root.gameObject)"), rootScreens[i] + ": closes via UiTransition.Hide(_root)");
            }

            // Phone panel, tab strip and dialogue panel.
            Check.True(ReadSource("UI/PhoneController.cs").Contains("if (open) UiTransition.Activate(panelRoot);"), "PhoneController: phone panel open");
            Check.True(ReadSource("UI/PhoneController.cs").Contains("else UiTransition.Deactivate(panelRoot);"), "PhoneController: phone panel close");
            Check.True(ReadSource("UI/PhoneTabsUI.cs").Contains("UiTransition.Activate(stripRoot);") && ReadSource("UI/PhoneTabsUI.cs").Contains("UiTransition.Deactivate(stripRoot);"), "PhoneTabsUI: strip uses the helper");
            Check.True(ReadSource("UI/DialogueUI.cs").Contains("UiTransition.Activate(panelRoot);") && ReadSource("UI/DialogueUI.cs").Contains("UiTransition.Deactivate(panelRoot);"), "DialogueUI: panel uses the helper");

            // Small clocks: helper files stay in the UI folder, no prefab edits.
            Check.True(ReadSource("UI/UiTransition.cs").Contains("namespace Underlord.UI"), "UiTransition in the UI assembly");
        }
    }
}
