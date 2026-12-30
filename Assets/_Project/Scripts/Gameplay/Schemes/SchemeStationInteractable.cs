using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Underlord.Core;
using Underlord.Core.Minigames;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>State of a scheme station (scheme station interactable).</summary>
    public enum SchemeStationState
    {
        /// <summary>Idle: Interact plays the scheme's minigames (unless cooling down).</summary>
        Empty = 0,
        /// <summary>The scheme's minigame chain is being played (Caring).</summary>
        Caring = 1,
        /// <summary>Chain finished, reward pending because GameManager.AddProductUnits refused (e.g. capacity); Interact retries.</summary>
        Ready = 2
    }

    /// <summary>
    /// Generic station for a non-bud money-making scheme (Gambling, PackOpening, Protection, Vape,
    /// Brothel). Plays the scheme's 4 MinigameCatalog defs in order through
    /// <see cref="MinigameDirector"/> and pays out <c>bonusUnits</c> of <c>productId</c> through
    /// Core's harvest path:
    ///
    ///   Empty --Interact (not cooling)--> Caring: MinigameDirector.TryBegin(steps[0], seed = State.tickIndex)
    ///   Caring: on MinigameDirector.Finished for the running def: Cancelled -> abort (Empty,
    ///           LastError "aborted", nothing refunded, no cooldown); else qualitySum += Quality,
    ///           StepsDone++, next def begins; after the last step -> Ready:
    ///           q = Lerp(minQuality 0.75, maxQuality 1.15, clamp01(mean quality)).
    ///   Ready: GameManager.AddProductUnits(productId, q, empty list, bonusUnits) -> on success:
    ///           Empty, LastUnits/LastQuality set, Completed(units, quality) raised, cooldown starts
    ///           (cooldownSeconds, unscaled time); on failure: stays Ready with PendingQuality and
    ///           LastError = Core's message (Interact retries; nothing is lost).
    ///
    /// Prompts (GetPromptText(), "" while MinigameDirector.IsActive, while CoolingDown, while
    /// Caring, or without an active game): Empty -> "Play the <stationName>"; Ready ->
    /// "Collect from the <stationName>".
    ///
    /// This component holds view state only (chain progress, quality sum, pending reward, cooldown
    /// timer). Stock/inventory changes go through GameManager only; no WorldState writes.
    /// Deterministic seed for every step = State.tickIndex (like StillPressureValve/GrowStation).
    ///
    /// Scene wiring (Mika): "RuntimeRoot/Interactables/SchemeStation_&lt;Scheme&gt;" near the scheme's
    /// spot with a BoxCollider on layer 8 (Interactable) and this component; set `scheme`,
    /// `stationName`, `productId` (see the notebook handoff for per-scheme defaults).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SchemeStationInteractable : MonoBehaviour, IInteractable
    {
        private static readonly string[] NoIngredients = new string[0];
        private static readonly string[] NoIds = new string[0];

        [Header("Scheme")]
        [Tooltip("MoneyScheme name (Gambling, PackOpening, Protection, Vape, Brothel, Alcohol, Bud). Auto-fills minigameIds from MinigameCatalog.ForScheme when minigameIds is empty.")]
        [SerializeField] private string scheme = "Gambling";

        [Tooltip("Display name used in the prompts: \"Play the <stationName>\" / \"Collect from the <stationName>\".")]
        [SerializeField] private string stationName = "Card Table";

        [Tooltip("Minigame def ids played in order. Empty = the 4 defs of `scheme` from MinigameCatalog.ForScheme (catalog order).")]
        [SerializeField] private string[] minigameIds = new string[0];

        [Header("Reward")]
        [Tooltip("Product added to the carried inventory when the chain completes (GameManager.AddProductUnits).")]
        [SerializeField] private string productId = "chips";

        [Tooltip("Units of productId added per completed run.")]
        [SerializeField] private int bonusUnits = 2;

        [Tooltip("Reward quality when every step scored 0 (Lerp to maxQuality at mean 1.0).")]
        [SerializeField] private float minQuality = 0.75f;

        [Tooltip("Reward quality when every step scored 1.0.")]
        [SerializeField] private float maxQuality = 1.15f;

        [Tooltip("Seconds (unscaled time) after a completed run before the station can be played again. 0 or less = no cooldown.")]
        [SerializeField] private float cooldownSeconds = 15f;

        [Header("Prompts (<= 48 chars)")]
        [Tooltip("Idle prompt = this prefix + \" \" + stationName (default: \"Play the Card Table\").")]
        [SerializeField] private string promptIdlePrefix = "Play the";

        [Tooltip("Ready (uncollected reward) prompt = this prefix + \" \" + stationName (default: \"Collect from the Card Table\").")]
        [SerializeField] private string promptCollectPrefix = "Collect from the";

        private string[] _steps;
        private int _stepsDone;
        private int _currentIndex = -1;
        private float _qualitySum;
        private float _pendingQuality;
        private float _cooldownUntil;

        /// <summary>Raised after a completed run paid out: (units added, quality handed to Core).</summary>
        public event Action<int, float> Completed;

        /// <summary>Current station state.</summary>
        public SchemeStationState State { get; private set; }

        /// <summary>True while the minigame chain is running (State == Caring).</summary>
        public bool IsCaring { get { return State == SchemeStationState.Caring; } }

        /// <summary>1-based number of the step in progress (or of the last completed step while Ready); 0 when Empty.</summary>
        public int CurrentStep { get { return _currentIndex >= 0 ? _currentIndex + 1 : 0; } }

        /// <summary>Steps completed in the current chain (0 .. MinigameIds.Count; reset by abort/completion).</summary>
        public int StepsDone { get { return _stepsDone; } }

        /// <summary>Minigame def id currently running ("" unless Caring).</summary>
        public string CurrentDefId
        {
            get
            {
                if (State != SchemeStationState.Caring || _steps == null) return "";
                if (_currentIndex < 0 || _currentIndex >= _steps.Length) return "";
                return _steps[_currentIndex] ?? "";
            }
        }

        /// <summary>Reward quality waiting to be added (only non-zero while Ready after a refused AddProductUnits).</summary>
        public float PendingQuality { get { return _pendingQuality; } }

        /// <summary>Units added by the last completed run (0 before the first completion).</summary>
        public int LastUnits { get; private set; }

        /// <summary>Quality handed to Core by the last completed run (0 before the first completion).</summary>
        public float LastQuality { get; private set; }

        /// <summary>Why the last Interact did nothing ("" after a run starts or a payout succeeds; "aborted" after a cancelled chain).</summary>
        public string LastError { get; private set; } = "";

        /// <summary>True while the post-run cooldown is running (unscaled time).</summary>
        public bool IsCoolingDown { get { return Time.unscaledTime < _cooldownUntil; } }

        /// <summary>Seconds left on the cooldown (0 when ready or when cooldownSeconds is non-positive).</summary>
        public float CooldownRemaining
        {
            get
            {
                float remaining = _cooldownUntil - Time.unscaledTime;
                return remaining > 0f ? remaining : 0f;
            }
        }

        /// <summary>Serialized scheme name (e.g. "Gambling").</summary>
        public string SchemeName { get { return scheme; } }

        /// <summary>Serialized station display name (e.g. "Card Table").</summary>
        public string StationName { get { return stationName; } }

        /// <summary>Product id paid out by a completed run.</summary>
        public string ProductId { get { return productId; } }

        /// <summary>Units paid out by a completed run.</summary>
        public int BonusUnits { get { return bonusUnits; } }

        /// <summary>Minigame def ids played in order: explicit `minigameIds` (non-empty entries), else the scheme's defs from MinigameCatalog.ForScheme, else empty.</summary>
        public IReadOnlyList<string> MinigameIds
        {
            get
            {
                string error;
                string[] steps = ResolveSteps(out error);
                return steps != null ? (IReadOnlyList<string>)steps : NoIds;
            }
        }

        /// <summary>Parses the serialized scheme name into the Core MoneyScheme enum (case-insensitive).</summary>
        public bool TryGetScheme(out MoneyScheme parsed)
        {
            return TryParseScheme(out parsed);
        }

        private void OnEnable()
        {
            MinigameDirector.Finished += OnMinigameFinished;
        }

        private void OnDisable()
        {
            MinigameDirector.Finished -= OnMinigameFinished;
        }

        /// <summary>
        /// Prompt for the HUD: "Play the &lt;stationName&gt;" when idle, "Collect from the
        /// &lt;stationName&gt;" while a refused reward waits (Ready); "" while any minigame is
        /// active, while Caring, during the cooldown, or without an active game.
        /// </summary>
        public string GetPromptText()
        {
            if (MinigameDirector.IsActive) return "";
            if (IsCoolingDown) return "";
            GameManager gm = ActiveGame();
            if (gm == null) return "";

            switch (State)
            {
                case SchemeStationState.Caring:
                    return "";
                case SchemeStationState.Ready:
                    return promptCollectPrefix + " " + stationName;
                default:
                    return promptIdlePrefix + " " + stationName;
            }
        }

        /// <summary>
        /// Empty: starts the scheme's minigame chain (blocked during the cooldown). Caring: ignored.
        /// Ready: retries the pending payout (GameManager.AddProductUnits).
        /// </summary>
        public void Interact()
        {
            if (MinigameDirector.IsActive) return;
            switch (State)
            {
                case SchemeStationState.Caring:
                    return;
                case SchemeStationState.Ready:
                    TryPayout();
                    return;
                default:
                    if (!IsCoolingDown && TryOpenCraftingWorkbench(productId)) return;
                    StartRun();
                    return;
            }
        }

        /// <summary>
        /// Opens the Schedule I crafting workbench (Underlord.UI.ScheduleCraftingWorkbench) when
        /// present in a live gameplay scene; returns false in EditMode/headless tests so the
        /// MinigameDirector fallback path keeps working identically.
        /// </summary>
        private static bool TryOpenCraftingWorkbench(string targetProductId)
        {
            if (!Application.isPlaying) return false;
            try
            {
                MonoBehaviour[] all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
                if (all == null) return false;
                for (int i = 0; i < all.Length; i++)
                {
                    MonoBehaviour mb = all[i];
                    if (mb == null || mb.GetType().FullName != "Underlord.UI.ScheduleCraftingWorkbench") continue;
                    MethodInfo open = mb.GetType().GetMethod("OpenForProduct", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(string) }, null);
                    if (open == null) continue;
                    object result = open.Invoke(mb, new object[] { targetProductId ?? "" });
                    if (result is bool && (bool)result) return true;
                }
            }
            catch (Exception)
            {
            }
            return false;
        }

        // ------------------------------------------------------------------ run chain

        private void StartRun()
        {
            if (IsCoolingDown) return;

            GameManager gm = ActiveGame();
            if (gm == null)
            {
                LastError = "no active game";
                return;
            }

            string error;
            string[] steps = ResolveSteps(out error);
            if (steps == null || steps.Length == 0)
            {
                LastError = string.IsNullOrEmpty(error) ? "no minigames configured" : error;
                return;
            }

            string firstDef = steps[0];
            if (MinigameCatalog.Get(firstDef) == null)
            {
                LastError = "unknown minigame '" + firstDef + "'";
                return;
            }

            _steps = steps;
            _stepsDone = 0;
            _qualitySum = 0f;
            _pendingQuality = 0f;
            _currentIndex = 0;

            if (!MinigameDirector.TryBegin(firstDef, SeedFor(gm)))
            {
                _steps = null;
                _currentIndex = -1;
                LastError = "could not start minigame '" + firstDef + "'";
                return;
            }

            State = SchemeStationState.Caring;
            LastError = "";
        }

        private void OnMinigameFinished(MinigameResult result)
        {
            if (State != SchemeStationState.Caring || _steps == null) return;
            string expected = CurrentDefId;
            if (!string.Equals(result.DefId ?? "", expected, StringComparison.Ordinal)) return; // foreign result

            if (result.Cancelled)
            {
                Abort("aborted");
                return;
            }

            _qualitySum += Mathf.Clamp01(result.Quality);
            _stepsDone++;

            if (_stepsDone < _steps.Length)
            {
                int next = _stepsDone;
                GameManager gm = ActiveGame();
                int seed = gm != null ? SeedFor(gm) : 0;
                if (!MinigameDirector.TryBegin(_steps[next], seed))
                {
                    Abort("could not start minigame '" + (_steps[next] ?? "") + "'");
                    return;
                }
                _currentIndex = next;
                return;
            }

            _currentIndex = _steps.Length - 1;
            CompleteChain();
        }

        private void CompleteChain()
        {
            float average = _steps != null && _steps.Length > 0 ? _qualitySum / _steps.Length : 0f;
            average = Mathf.Clamp01(average);
            _pendingQuality = Mathf.Lerp(minQuality, maxQuality, average);
            State = SchemeStationState.Ready;
            LastError = "";
            TryPayout();
        }

        private void TryPayout()
        {
            GameManager gm = ActiveGame();
            if (gm == null)
            {
                LastError = "no active game";
                return;
            }

            float quality = _pendingQuality;
            CoreResult added = gm.AddProductUnits(productId, quality, NoIngredients, bonusUnits);
            if (!added.success)
            {
                // Stay Ready with the pending reward kept; Core's message explains why.
                LastError = string.IsNullOrEmpty(added.error) ? "could not add units" : added.error;
                GameEvents.RaiseInteractionPrompt("Inventory full — store items in a shelf/locker, then press [E] to collect!");
                return;
            }

            LastUnits = bonusUnits;
            LastQuality = quality;
            _pendingQuality = 0f;
            _steps = null;
            _stepsDone = 0;
            _currentIndex = -1;
            _qualitySum = 0f;
            State = SchemeStationState.Empty;
            LastError = "";
            if (cooldownSeconds > 0f) _cooldownUntil = Time.unscaledTime + cooldownSeconds;

            int qp = Mathf.RoundToInt(quality * 100f);
            GameEvents.RaiseInteractionPrompt("Scheme payout: +" + bonusUnits.ToString(CultureInfo.InvariantCulture) + "x " + productId + " (Q" + qp.ToString(CultureInfo.InvariantCulture) + ") — sell at the till!");

            Action<int, float> handler = Completed;
            if (handler != null) handler(bonusUnits, quality);
        }

        private void Abort(string error)
        {
            State = SchemeStationState.Empty;
            _steps = null;
            _stepsDone = 0;
            _currentIndex = -1;
            _qualitySum = 0f;
            _pendingQuality = 0f;
            LastError = error ?? "";
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>
        /// Explicit `minigameIds` (non-empty entries) when any, else the 4 defs of `scheme` from
        /// MinigameCatalog.ForScheme. Null + error when neither resolves.
        /// </summary>
        private string[] ResolveSteps(out string error)
        {
            error = "";
            if (minigameIds != null && minigameIds.Length > 0)
            {
                List<string> given = new List<string>();
                for (int i = 0; i < minigameIds.Length; i++)
                {
                    if (!string.IsNullOrEmpty(minigameIds[i])) given.Add(minigameIds[i]);
                }
                if (given.Count > 0) return given.ToArray();
            }

            MoneyScheme parsed;
            if (!TryParseScheme(out parsed))
            {
                error = "unknown scheme '" + (scheme ?? "") + "'";
                return null;
            }
            IReadOnlyList<MinigameDef> defs = MinigameCatalog.ForScheme(parsed);
            if (defs == null || defs.Count == 0)
            {
                error = "no minigames for scheme '" + scheme + "'";
                return null;
            }
            List<string> ids = new List<string>();
            for (int i = 0; i < defs.Count; i++)
            {
                if (defs[i] != null && !string.IsNullOrEmpty(defs[i].Id)) ids.Add(defs[i].Id);
            }
            if (ids.Count == 0)
            {
                error = "no minigames for scheme '" + scheme + "'";
                return null;
            }
            return ids.ToArray();
        }

        private bool TryParseScheme(out MoneyScheme parsed)
        {
            parsed = default(MoneyScheme);
            if (string.IsNullOrEmpty(scheme)) return false;
            return Enum.TryParse<MoneyScheme>(scheme.Trim(), true, out parsed) && Enum.IsDefined(typeof(MoneyScheme), parsed);
        }

        /// <summary>The GameManager when it has an active game (State + player), else null.</summary>
        private static GameManager ActiveGame()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null) return null;
            return gm;
        }

        /// <summary>Deterministic seed for every step: the world tick (like StillPressureValve).</summary>
        private static int SeedFor(GameManager gm)
        {
            return gm != null && gm.State != null ? (int)(gm.State.tickIndex & 0x7fffffff) : 0;
        }
    }
}
