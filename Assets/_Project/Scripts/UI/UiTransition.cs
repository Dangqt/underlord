using System;
using UnityEngine;

namespace Underlord.UI
{
    /// <summary>
    /// Shared open transition for every modal / overlay panel (no behaviour, rect or node-name
    /// change): when a screen activates its panel root it calls <see cref="Show(GameObject)"/> and
    /// when it hides the panel it calls <see cref="Hide(GameObject)"/>.
    ///
    /// Motion (one consistent motion for all screens, constants + curves in UiTransitionFormat):
    ///   - the panel root gets a CanvasGroup (added lazily if the prefab/runtime panel has none) and
    ///     fades alpha 0 -> 1 over 0.16 s (ease-out cubic); the dimmer and the card fade together;
    ///   - the card (explicit Transform or auto-picked: first direct child named "*_Frame" / "*_Card"
    ///     that is not full-stretch, else the panel root itself when it is a fixed-size card, else
    ///     none for edge-to-edge layouts) scales 0.985 -> 1.0 over the same 0.16 s;
    ///   - ticks on Time.unscaledDeltaTime (Meta / System screens run at Time.timeScale = 0);
    ///   - open only: Hide() resets alpha 1 / base scale instantly, so Close()/timeScale release/
    ///     input gating never wait and reopening replays cleanly;
    ///   - input works from the first frame: blocksRaycasts / interactable stay true while animating;
    ///   - reduced motion: when AccessibilityState.CameraBob is off (the existing motion-comfort
    ///     setting) the transition is skipped (snap to the end state, no components added);
    ///   - the player disables itself when the 0.16 s finish (and OnDisable while animating resets),
    ///     so nothing runs per frame while panels are idle.
    /// </summary>
    public static class UiTransition
    {
        /// <summary>
        /// Shows the panel (if hidden) and plays the open transition once. No-op when the panel is
        /// already active, so repeated Refresh() calls never replay the animation. Null-safe.
        /// </summary>
        public static void Activate(GameObject panel)
        {
            if (panel == null) return;
            if (!panel.activeSelf)
            {
                panel.SetActive(true);
                Show(panel);
            }
        }

        /// <summary>Resets the transition visuals and hides the panel (null-safe). Closing stays instant.</summary>
        public static void Deactivate(GameObject panel)
        {
            if (panel == null || !panel.activeSelf) return;
            Hide(panel);
            panel.SetActive(false);
        }

        /// <summary>Open transition for a panel root (card auto-picked). No-op for null; snaps under reduced motion.</summary>
        public static void Show(GameObject panel)
        {
            Show(panel, null);
        }

        /// <summary>Open transition for a panel root with an explicit card Transform to scale (null = auto-pick).</summary>
        public static void Show(GameObject panel, Transform card)
        {
            if (panel == null) return;
            if (UiTransitionFormat.ReducedMotion(AccessibilityState.CameraBob))
            {
                Snap(panel);
                return;
            }
            CanvasGroup group = panel.GetComponent<CanvasGroup>();
            if (group == null) group = panel.AddComponent<CanvasGroup>();
            Transform cardNode = card != null ? card : FindCard(panel);
            UiTransitionPlayer player = panel.GetComponent<UiTransitionPlayer>();
            if (player == null) player = panel.AddComponent<UiTransitionPlayer>();
            player.Begin(group, cardNode);
        }

        /// <summary>Instant reset: stops any running transition and restores alpha 1 / base card scale / raycast + interactable on.</summary>
        public static void Hide(GameObject panel)
        {
            if (panel == null) return;
            UiTransitionPlayer player = panel.GetComponent<UiTransitionPlayer>();
            if (player != null) player.Stop();
            CanvasGroup group = panel.GetComponent<CanvasGroup>();
            if (group != null)
            {
                group.alpha = UiTransitionFormat.AlphaTo;
                group.blocksRaycasts = true;
                group.interactable = true;
            }
        }

        /// <summary>True while the panel's open transition is still playing (null / no player -> false).</summary>
        public static bool IsPlaying(GameObject panel)
        {
            if (panel == null) return false;
            UiTransitionPlayer player = panel.GetComponent<UiTransitionPlayer>();
            return player != null && player.Playing;
        }

        /// <summary>
        /// Card transform the auto-picker scales: first direct child named "*_Frame" / "*_Card" whose
        /// rect is not full-stretch (fixed-size card), else the panel root itself when it is a
        /// fixed-size card; null for full-screen stretched roots with no card child (fade only).
        /// </summary>
        public static Transform FindCard(GameObject panel)
        {
            if (panel == null) return null;
            Transform root = panel.transform;
            if (root == null) return null;
            int children = root.childCount;
            for (int i = 0; i < children; i++)
            {
                Transform c = root.GetChild(i);
                if (c == null || !UiTransitionFormat.IsCardNodeName(c.name)) continue;
                RectTransform crt = c as RectTransform;
                if (crt != null && UiTransitionFormat.IsStretched(crt.anchorMin.x, crt.anchorMin.y, crt.anchorMax.x, crt.anchorMax.y)) continue;
                return c;
            }
            RectTransform rt = root as RectTransform;
            if (rt == null) return null;
            if (UiTransitionFormat.IsStretched(rt.anchorMin.x, rt.anchorMin.y, rt.anchorMax.x, rt.anchorMax.y)) return null;
            return root;
        }

        private static void Snap(GameObject panel)
        {
            UiTransitionPlayer player = panel.GetComponent<UiTransitionPlayer>();
            if (player != null) player.Stop();
            CanvasGroup group = panel.GetComponent<CanvasGroup>();
            if (group != null)
            {
                group.alpha = UiTransitionFormat.AlphaTo;
                group.blocksRaycasts = true;
                group.interactable = true;
            }
        }
    }
}
