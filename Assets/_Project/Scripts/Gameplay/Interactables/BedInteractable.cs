using System;
using System.Reflection;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Motel bed (plan.html §01 / §03): prompt "Sleep until 07:00 — save". Interact() calls
    /// GameManager.Sleep(), which advances every tick to the next 07:00 (simulating the world
    /// and raising the usual events), saves, autosaves into the "autosave" slot and stores the
    /// day's Sleep / End-of-Day Summary in GameManager.LastSleepSummary.
    ///
    /// Wave G / four-phase UI (Sleep Summary screen): after a successful Sleep(), when
    /// <see cref="showSummary"/> is on and GameManager.LastSleepSummary is not null, the bed opens
    /// the Sleep Summary panel (Underlord.UI.SleepSummaryUI) — duck-typed through reflection because
    /// UL.Gameplay cannot reference UL.UI (same trick as StashContainerInteractable): scans the scene
    /// for a MonoBehaviour whose full type name is "Underlord.UI.SleepSummaryUI" and invokes its
    /// static bool ShowFor(GameManager). A missing panel / missing method / a throw is ignored —
    /// the bed still sleeps exactly as before (the legacy behaviour: LastTicksSlept set, no panel).
    ///
    /// No gameplay state is held here: the bed only reports what the last call did (LastTicksSlept /
    /// LastError / LastSummaryShown). Put it on the motel bed collider (Interactable layer, anchor
    /// Motel_Bed). A world label prompt can be shown by the scene as before.
    /// </summary>
    public sealed class BedInteractable : MonoBehaviour, IInteractable
    {
        public const string DefaultPrompt = "Sleep until 07:00 — save";
        /// <summary>Full type name of the Sleep Summary panel (UL.UI, not referenced by UL.Gameplay).</summary>
        public const string SleepSummaryTypeName = "Underlord.UI.SleepSummaryUI";
        /// <summary>Static method invoked on the panel: bool ShowFor(GameManager).</summary>
        public const string SleepSummaryShowMethod = "ShowFor";

        [Tooltip("HUD prompt shown while looking at the bed.")]
        [SerializeField] private string promptText = DefaultPrompt;
        [Tooltip("Show the Sleep / End-of-Day Summary panel after sleeping (when Underlord.UI.SleepSummaryUI is on the HUD canvas). Off = legacy behaviour (sleep is silent; LastTicksSlept only).")]
        [SerializeField] private bool showSummary = true;

        /// <summary>Ticks advanced by the last successful Interact (0 before the first sleep).</summary>
        public int LastTicksSlept { get; private set; }

        /// <summary>Why the last Interact did nothing ("" after a successful sleep).</summary>
        public string LastError { get; private set; } = "";

        /// <summary>True when the last Interact opened the Sleep Summary panel (false when no panel is in the scene, showSummary is off, or sleeping failed).</summary>
        public bool LastSummaryShown { get; private set; }

        /// <summary>Serialized showSummary flag (default true).</summary>
        public bool ShowSummary { get { return showSummary; } }

        public string GetPromptText()
        {
            return string.IsNullOrEmpty(promptText) ? DefaultPrompt : promptText;
        }

        public void Interact()
        {
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.State == null)
            {
                LastError = "no active game";
                LastSummaryShown = false;
                return;
            }

            LastError = "";
            LastSummaryShown = false;
            // Sleep() advances to the next 07:00 tick by tick (simulating the world and raising
            // the usual events), saves, autosaves and stores LastSleepSummary.
            LastTicksSlept = manager.Sleep();
            if (showSummary && manager.LastSleepSummary != null && TryShowSummary(manager))
            {
                LastSummaryShown = true;
            }
        }

        /// <summary>
        /// Opens the Sleep Summary panel for the summary GameManager.Sleep() just stored
        /// (manager.LastSleepSummary) via the duck-typed Underlord.UI.SleepSummaryUI.ShowFor(GameManager).
        /// Returns true when the panel opened; false (never throws) when no panel component is in the
        /// scene, the method is missing or the call fails — the bed's Sleep() result is unaffected.
        /// </summary>
        public static bool TryShowSummary(GameManager manager)
        {
            if (manager == null) return false;
            MonoBehaviour[] all;
            try { all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include); }
            catch (Exception) { return false; }
            if (all == null) return false;
            for (int i = 0; i < all.Length; i++)
            {
                MonoBehaviour mb = all[i];
                if (mb == null) continue;
                Type type = mb.GetType();
                if (type.FullName != SleepSummaryTypeName) continue;
                MethodInfo show;
                try
                {
                    show = type.GetMethod(SleepSummaryShowMethod, BindingFlags.Public | BindingFlags.Static,
                        null, new Type[] { typeof(GameManager) }, null);
                }
                catch (Exception) { show = null; }
                if (show == null) continue;
                object result;
                try { result = show.Invoke(null, new object[] { manager }); }
                catch (Exception) { continue; }
                if (result is bool && (bool)result) return true;
            }
            return false;
        }
    }
}
