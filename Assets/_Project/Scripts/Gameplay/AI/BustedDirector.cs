using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Underlord.Core;
using Underlord.UI;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Phase 2 — watches for an arrest and opens the Busted / Arrested screen (Underlord.UI.BustedUI,
    /// screen id "busted", Meta layer). Put one on RuntimeRoot/GameRoot next to CheckpointSpawner
    /// (main wires it; zero serialized fields, everything is read from GameManager.Instance).
    ///
    /// Triggers (two paths, one-shot per arrest):
    ///   1. SearchInteractable.Resolved with a "caught" FriskResult — the director subscribes to every
    ///      SearchInteractable in the scene (rescans every Poll so runtime-spawned checkpoint searches
    ///      are picked up) and shows the panel immediately with the real result (fine, jail ticks,
    ///      confiscated totals, new suspicion).
    ///   2. Poll of GameManager.InvestigationState: any transition into InvestigationStates.UnderArrest
    ///      (e.g. InvestigationRules.Tick investigating -> under_arrest, or a direct
    ///      GameManager.ResolveFrisk call) — builds a snapshot with a null result (fine 0, nothing
    ///      confiscated, jail = BalanceConfig.friskJailTicks).
    /// While the player is NOT under arrest the director keeps a BustedBefore snapshot (contraband
    /// stacks in the hotbar + trunks, dirty cash, city Heat, suspicion, tick) refreshed on every
    /// Poll; at the arrest it becomes the "before" side of the screen (per-stack confiscation lines
    /// when the whole stash was seized, the Heat "unchanged" / suspicion "reset" lines, the bust
    /// hour). After an arrest is announced the director does not announce again until the state
    /// leaves under_arrest (so repeated polls / repeated frisk_caught events never reopen it).
    ///
    /// Shows through reflection (UL.Gameplay cannot reference UL.UI): finds a MonoBehaviour whose
    /// full type name is "Underlord.UI.BustedUI" (else Type.GetType("Underlord.UI.BustedUI, UL.UI"))
    /// and invokes its static bool ShowInfo(BustedInfo). No panel in the scene / no game / a throw
    /// -> LastShown false, LastBusted still recorded (the arrest itself is never affected).
    ///
    /// Wake Up on the panel only closes it — Core jail is time-based (tick &lt; jailUntilTick) and
    /// has no release / wake API, so this director never forces the clock forward and never writes
    /// WorldState. No HP system exists in Core (HP-zero screen not applicable).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BustedDirector : MonoBehaviour
    {
        /// <summary>Full type name of the panel this director drives (UL.UI, not referenced by UL.Gameplay).</summary>
        public const string BustedUiTypeName = "Underlord.UI.BustedUI";
        public const string BustedUiAssemblyQualified = "Underlord.UI.BustedUI, UL.UI";
        /// <summary>Static method invoked on the panel: bool ShowInfo(BustedInfo).</summary>
        public const string BustedUiShowMethod = "ShowInfo";

        private readonly List<SearchInteractable> _scans = new List<SearchInteractable>();
        private BustedBefore _lastBefore;
        private FriskResult _pendingResult;
        private bool _announced;
        private string _scanSignature = "";

        /// <summary>The view-model of the last announced bust (null before the first).</summary>
        public BustedInfo LastBusted { get; private set; }

        /// <summary>True when the last announcement actually opened the Busted panel (false when no UI / no info).</summary>
        public bool LastShown { get; private set; }

        /// <summary>
        /// True while the Busted panel is on screen: reads the public bool IsOpen property of the
        /// scene's Underlord.UI.BustedUI component through reflection (UL.Gameplay cannot reference
        /// UL.UI); false without a panel.
        /// </summary>
        public bool IsOpen
        {
            get
            {
                try
                {
                    MonoBehaviour[] all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
                    if (all == null) return false;
                    for (int i = 0; i < all.Length; i++)
                    {
                        MonoBehaviour mb = all[i];
                        if (mb == null || mb.GetType().FullName != BustedUiTypeName) continue;
                        PropertyInfo prop = mb.GetType().GetProperty("IsOpen", BindingFlags.Public | BindingFlags.Instance);
                        if (prop == null) continue;
                        object v = prop.GetValue(mb);
                        if (v is bool && (bool)v) return true;
                    }
                    return false;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        /// <summary>Last error ("" when the last Poll / arrest was clean).</summary>
        public string LastError { get; private set; } = "";

        /// <summary>True once an arrest has been announced; cleared when the investigation state leaves under_arrest.</summary>
        public bool Announced { get { return _announced; } }

        private void OnEnable()
        {
            _scans.Clear();
            _scanSignature = "";
            _lastBefore = null;
            _pendingResult = null;
            _announced = false;
        }

        private void OnDisable()
        {
            UnsubscribeScans();
            _lastBefore = null;
            _pendingResult = null;
            _announced = false;
        }

        private void Update()
        {
            Poll();
        }

        /// <summary>
        /// One reconciliation pass (Update calls this every frame; EditMode / harness tests call it
        /// directly): subscribes to new SearchInteractables, catches a transition into under_arrest
        /// and shows the panel once, and keeps the pre-arrest snapshot fresh. Never throws.
        /// </summary>
        public void Poll()
        {
            // Main menu / modal hygiene: do not pop the arrest screen while another screen blocks the world (Title over an
            // auto-loaded save at boot, character select, ...). Once announced, Poll keeps reconciling the open panel.
            if (!_announced && (UIScreenRules.FrontMenuActive || UIScreenRules.WorldInputBlocked)) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null)
            {
                _lastBefore = null;
                _pendingResult = null;
                _announced = false;
                return;
            }
            EnsureScanSubscriptions();
            PollArrest(gm);
        }

        // ------------------------------------------------------------------ scans

        private void EnsureScanSubscriptions()
        {
            SearchInteractable[] all = null;
            try { all = FindObjectsByType<SearchInteractable>(FindObjectsInactive.Include); }
            catch (Exception) { all = null; }
            if (all == null) return;
            string signature = "";
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null) signature += System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(all[i]).ToString() + ",";
            }
            if (signature == _scanSignature) return;
            UnsubscribeScans();
            _scanSignature = signature;
            for (int i = 0; i < all.Length; i++)
            {
                SearchInteractable s = all[i];
                if (s == null) continue;
                s.Resolved += HandleSearchResolved;
                _scans.Add(s);
            }
        }

        private void UnsubscribeScans()
        {
            for (int i = 0; i < _scans.Count; i++)
            {
                if (_scans[i] != null) _scans[i].Resolved -= HandleSearchResolved;
            }
            _scans.Clear();
            _scanSignature = "";
        }

        private void HandleSearchResolved(FriskResult result)
        {
            if (result == null) return;
            if (result.outcome == "passed")
            {
                // Clean search: the checkpoint despawns (CheckpointSpawner) - confirm it on the HUD so the
                // player knows the search actually happened ("Frisk: clean - on your way.").
                int seized = result.confiscatedHotbarUnits + result.confiscatedTrunkUnits;
                string line = LawPromptFormat.FriskOutcomeLine(result.outcome, seized, result.fine, result.jailTicks, result.newState);
                if (!string.IsNullOrEmpty(line)) TryShowToast(line, new Color(0.60f, 0.84f, 0.63f, 1f));
                return;
            }
            if (result.outcome != "caught") return;
            _pendingResult = result;
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.State != null && gm.State.player != null) PollArrest(gm);
        }

        /// <summary>Shows a transient HUD toast through the duck-typed Underlord.UI.HudToastUI.Show(string, Color, float) (UL.Gameplay cannot reference UL.UI). Never throws; false when no toast UI exists.</summary>
        private static bool TryShowToast(string message, Color color)
        {
            try
            {
                MonoBehaviour[] all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
                if (all == null) return false;
                for (int i = 0; i < all.Length; i++)
                {
                    MonoBehaviour mb = all[i];
                    if (mb == null || mb.GetType().FullName != "Underlord.UI.HudToastUI") continue;
                    System.Reflection.MethodInfo show = mb.GetType().GetMethod("Show", new[] { typeof(string), typeof(Color), typeof(float) });
                    if (show == null) return false;
                    show.Invoke(mb, new object[] { message, color, 3f });
                    return true;
                }
            }
            catch (Exception)
            {
            }
            return false;
        }

        // ------------------------------------------------------------------ arrest detection

        private void PollArrest(GameManager gm)
        {
            string stateId = InvestigationStates.Normalise(gm.State.player.investigationState);
            if (stateId == InvestigationStates.UnderArrest)
            {
                if (_announced) return;
                FriskResult result = _pendingResult;
                _pendingResult = null;
                BustedBefore before = _lastBefore;
                BustedInfo info = BustedScreenFormat.FromGame(gm, result, before, false);
                _announced = true;
                _lastBefore = null;
                LastBusted = info;
                LastError = "";
                LastShown = TryShowBustedUi(info);
                if (!LastShown) LastError = "BustedUI not found";
                return;
            }
            // Not under arrest: reset the one-shot latch and keep the pre-arrest snapshot fresh.
            _announced = false;
            _pendingResult = null;
            _lastBefore = BustedBefore.Capture(gm);
        }

        /// <summary>
        /// Shows the panel through duck-typed reflection: a MonoBehaviour whose full type name is
        /// "Underlord.UI.BustedUI" (else Type.GetType("Underlord.UI.BustedUI, UL.UI")) exposing the
        /// static bool ShowInfo(BustedInfo). False (never throws) when no panel / method exists.
        /// </summary>
        private static bool TryShowBustedUi(BustedInfo info)
        {
            if (info == null) return false;
            Type type = null;
            try
            {
                MonoBehaviour[] all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
                if (all != null)
                {
                    for (int i = 0; i < all.Length; i++)
                    {
                        MonoBehaviour mb = all[i];
                        if (mb != null && mb.GetType().FullName == BustedUiTypeName) { type = mb.GetType(); break; }
                    }
                }
                if (type == null) type = Type.GetType(BustedUiAssemblyQualified);
            }
            catch (Exception)
            {
                return false;
            }
            if (type == null) return false;
            MethodInfo show;
            try
            {
                show = type.GetMethod(BustedUiShowMethod, BindingFlags.Public | BindingFlags.Static,
                    null, new Type[] { typeof(BustedInfo) }, null);
            }
            catch (Exception) { show = null; }
            if (show == null) return false;
            try
            {
                object result = show.Invoke(null, new object[] { info });
                return result is bool && (bool)result;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
