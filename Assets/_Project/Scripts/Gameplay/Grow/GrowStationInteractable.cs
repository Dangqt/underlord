using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Underlord.Core;
using Underlord.Core.Minigames;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>State of the Back-Room Grow station (L2-04).</summary>
    public enum GrowStationState
    {
        /// <summary>Idle: plant a Clone Cuttings seed (Interact) or wait with nothing in stock.</summary>
        Empty = 0,
        /// <summary>A care run is in progress: the care-stack minigames are being played one by one.</summary>
        Caring = 1,
        /// <summary>All care steps done and <see cref="GrowStationInteractable.PendingQuality"/> computed; Interact harvests.</summary>
        Ready = 2
    }

    /// <summary>
    /// The Back-Room Grow station (Level 2, L2-04; ids from Sal's L2-01 Core). Run one Heartland
    /// Green batch through the Bud care stack (MinigameCatalog: soil_tamp ClickSort, uv_humidity
    /// HoldFill, leaf_trim ClickSort, jar_burp SpotTheTell) via <see cref="MinigameDirector"/>:
    ///
    ///   Empty --Interact (needs 1x seed_clone in Core ingredient stock; consumed)--> Caring
    ///   Caring: step i runs via MinigameDirector.TryBegin(careStack[i], seed); on Finished for
    ///           that def: Cancelled -> abort (Empty, LastError "aborted", seed NOT refunded);
    ///           else qualitySum += Quality, StepsDone++, next step starts; after the last step
    ///           -> Ready with PendingQuality = Lerp(minHarvestQuality 0.75, maxHarvestQuality
    ///           1.15, clamp01(mean quality)); if 1x bloom_tonic is in stock it is consumed here
    ///           and +tonicBonus (0.10) is added, clamped to maxProducedQuality (1.20, never
    ///           above BalanceConfig.shakeQualityHigh).
    ///   Ready --Interact--> GameManager.AddProductUnits(productId "herb", PendingQuality, no
    ///           ingredients, harvestUnits 4); on failure stays Ready with LastError = Core's
    ///           message; on success -> Empty, LastHarvestQuality/LastHarvestCount recorded,
    ///           Harvested(count, quality) raised (Core also raises OnBottlesChanged).
    ///
    /// All stock reads/consumption and the harvest go through GameManager (no WorldState writes,
    /// no money/XP logic here). This component holds view state only (state, step index,
    /// quality sum, pending quality — none of it saved).
    ///
    /// Prompts (GetPromptText(), "" while MinigameDirector.IsActive or without an active game):
    ///   Empty + seed_clone in stock  -> promptPlant   ("Plant Clone Cuttings")
    ///   Empty + no seed_clone        -> promptNeedSeed("Need Clone Cuttings")
    ///   Caring                       -> ""
    ///   Ready                        -> promptHarvestPrefix + " (" + harvestUnits + ")"
    ///                                   ("Harvest Heartland Green (4)")
    /// Grow dust (presentation, VfxSpawner): while State == Caring the looping VFX_GrowDust
    /// emitter is attached once to this station at growDustOffset (tray centre, default
    /// (0, 1.6, 0)); it is stopped (VfxSpawner.Stop) when the station leaves Caring (Ready,
    /// Empty, abort, harvest) or is disabled - never more than one instance, never per frame.
    ///
    /// The three prompt strings are serialized so the scene can switch to the copy-table wording
    /// (docs/narrative/level2-botanicals.md: "Run the grow station" / "Stock Clone Cuttings" /
    /// "Harvest the grow room") without a code change.
    ///
    /// Scene wiring (Mika, L2-05): "RuntimeRoot/Interactables/GrowStation" inside the grow room
    /// (old laundry room behind the motel office), BoxCollider on the Interactable layer, this
    /// component with default fields. Deterministic seed for every step = State.tickIndex (like
    /// StillPressureValve).
    /// </summary>
    public sealed class GrowStationInteractable : MonoBehaviour, IInteractable
    {
        private static readonly string[] NoIngredients = new string[0];

        [Header("Ids (Core data; Sal L2-01)")]
        [Tooltip("Ingredient consumed to plant one batch (1 unit per batch).")]
        [SerializeField] private string seedId = "seed_clone";

        [Tooltip("Optional ingredient consumed at the end of care for the +tonicBonus quality bonus.")]
        [SerializeField] private string tonicId = "bloom_tonic";

        [Tooltip("Product added to the carried inventory on harvest.")]
        [SerializeField] private string productId = "herb";

        [Tooltip("Care-stack minigame def ids in order (MinigameCatalog): step 1 .. step N.")]
        [SerializeField] private string[] careStack = { "soil_tamp", "uv_humidity", "leaf_trim", "jar_burp" };

        [Tooltip("Units of the product produced per harvest.")]
        [SerializeField] private int harvestUnits = 4;

        [Header("Quality (mean of the care-stack minigame qualities 0..1)")]
        [Tooltip("Harvest quality when every care step scored 0.")]
        [SerializeField] private float minHarvestQuality = 0.75f;

        [Tooltip("Harvest quality when every care step scored 1.0.")]
        [SerializeField] private float maxHarvestQuality = 1.15f;

        [Tooltip("Quality added when one tonicId unit was in stock at the end of care (and consumed).")]
        [SerializeField] private float tonicBonus = 0.10f;

        [Tooltip("Hard ceiling on the produced quality (never above BalanceConfig.shakeQualityHigh).")]
        [SerializeField] private float maxProducedQuality = 1.20f;

        [Header("Prompts (<= 48 chars)")]
        [Tooltip("Empty + seed in stock. Copy-table alternative: \"Run the grow station\".")]
        [SerializeField] private string promptPlant = "Plant Clone Cuttings";

        [Tooltip("Empty + no seed in stock. Copy-table alternative: \"Stock Clone Cuttings\".")]
        [SerializeField] private string promptNeedSeed = "Need Clone Cuttings";

        [Tooltip("Ready prompt prefix; the harvest count is appended as \" (N)\". Copy-table alternative: \"Harvest the grow room\".")]
        [SerializeField] private string promptHarvestPrefix = "Harvest Heartland Green";

        [Header("Presentation (optional; Resources/VFX/VFX_GrowDust)")]
        [Tooltip("Local offset from the station where the grow dust emitter sits (tray centre, metres).")]
        [SerializeField] private Vector3 growDustOffset = new Vector3(0f, 1.6f, 0f);

        private int _stepsTotal;
        private int _stepsDone;
        private int _currentIndex = -1;
        private float _qualitySum;
        private float _pendingQuality;

        // Looping grow-dust emitter attached while Caring (null when not caring / no prefab yet).
        private GameObject _growFx;

        /// <summary>Raised after a successful harvest, with (count, quality) added to the carried inventory.</summary>
        public event Action<int, float> Harvested;

        /// <summary>Current station state.</summary>
        public GrowStationState State { get; private set; }

        /// <summary>True while a care step is running (State == Caring).</summary>
        public bool IsCaring { get { return State == GrowStationState.Caring; } }

        /// <summary>1-based number of the care step in progress (or of the last completed step while Ready); 0 when Empty.</summary>
        public int CurrentStep { get { return _currentIndex >= 0 ? _currentIndex + 1 : 0; } }

        /// <summary>Care steps completed in the current batch (0 .. CareStack.Count; reset by abort/harvest).</summary>
        public int StepsDone { get { return _stepsDone; } }

        /// <summary>Minigame def id currently running ("" unless Caring).</summary>
        public string CurrentDefId
        {
            get
            {
                if (State != GrowStationState.Caring || careStack == null) return "";
                if (_currentIndex < 0 || _currentIndex >= careStack.Length) return "";
                return careStack[_currentIndex] ?? "";
            }
        }

        /// <summary>Quality that the next harvest will add (0 unless Ready).</summary>
        public float PendingQuality { get { return _pendingQuality; } }

        /// <summary>Quality of the last successful harvest (0 before the first harvest).</summary>
        public float LastHarvestQuality { get; private set; }

        /// <summary>Units added by the last successful harvest (0 before the first harvest).</summary>
        public int LastHarvestCount { get; private set; }

        /// <summary>Why the last Interact did nothing ("" after a successful plant start or harvest; "aborted" after a cancelled run).</summary>
        public string LastError { get; private set; } = "";

        /// <summary>Ingredient id consumed per batch (serialized, default "seed_clone").</summary>
        public string SeedId { get { return seedId; } }

        /// <summary>Product id produced per harvest (serialized, default "herb").</summary>
        public string ProductId { get { return productId; } }

        /// <summary>Units produced per harvest (serialized, default 4).</summary>
        public int HarvestUnits { get { return harvestUnits; } }

        /// <summary>Care-stack def ids in order (read-only view of the serialized array).</summary>
        public IReadOnlyList<string> CareStack
        {
            get { return careStack != null ? (IReadOnlyList<string>)careStack : new string[0]; }
        }

        private void OnEnable()
        {
            MinigameDirector.Finished += OnMinigameFinished;
            SyncGrowFx();
        }

        private void OnDisable()
        {
            StopGrowFx();
            MinigameDirector.Finished -= OnMinigameFinished;
        }

        // ------------------------------------------------------------------ grow dust (presentation)

        /// <summary>
        /// Keeps the grow dust in step with the state: attached once while Caring, stopped
        /// otherwise. Called from every state transition (plant, abort, care complete, harvest)
        /// and OnEnable/OnDisable - never from Update. VfxSpawner no-ops when the prefab is absent.
        /// </summary>
        private void SyncGrowFx()
        {
            if (State == GrowStationState.Caring)
            {
                if (_growFx == null)
                {
                    _growFx = VfxSpawner.Attach("VFX_GrowDust", transform, growDustOffset, 1f, 0f);
                }
            }
            else
            {
                StopGrowFx();
            }
        }

        private void StopGrowFx()
        {
            if (_growFx == null)
            {
                _growFx = null;
                return;
            }
            GameObject fx = _growFx;
            _growFx = null;
            VfxSpawner.Stop(fx);
        }

        /// <summary>
        /// Prompt for the HUD. "" while any minigame is active (PlayerInteractor is guarded then
        /// too), while Caring, or when there is no active game / no State.
        /// </summary>
        public string GetPromptText()
        {
            if (MinigameDirector.IsActive) return "";
            GameManager gm = ActiveGame();
            if (gm == null) return "";

            switch (State)
            {
                case GrowStationState.Caring:
                    return "";
                case GrowStationState.Ready:
                    return promptHarvestPrefix + " (" + harvestUnits.ToString(CultureInfo.InvariantCulture) + ")";
                default:
                    return gm.GetIngredientCount(seedId) > 0 ? promptPlant : promptNeedSeed;
            }
        }

        /// <summary>
        /// Empty: plants one batch (consumes 1 seedId, starts the first care-stack minigame).
        /// Caring: ignored (a step is running). Ready: harvests harvestUnits into the carried
        /// inventory through GameManager.AddProductUnits (stays Ready with LastError on failure).
        /// </summary>
        public void Interact()
        {
            if (MinigameDirector.IsActive) return;
            switch (State)
            {
                case GrowStationState.Caring:
                    return;
                case GrowStationState.Ready:
                    Harvest();
                    return;
                default:
                    if (TryOpenCraftingWorkbench(productId)) return;
                    Plant();
                    return;
            }
        }

        /// <summary>
        /// Opens the Schedule I crafting workbench (Underlord.UI.ScheduleCraftingWorkbench) when
        /// present in a live gameplay scene; returns false in EditMode/headless tests so the
        /// MinigameDirector care-stack fallback keeps working identically.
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

        // ------------------------------------------------------------------ plant / care chain

        private void Plant()
        {
            GameManager gm = ActiveGame();
            if (gm == null)
            {
                LastError = "no active game";
                return;
            }
            if (careStack == null || careStack.Length == 0)
            {
                LastError = "no care steps configured";
                return;
            }
            string firstDef = careStack[0];
            if (MinigameCatalog.Get(firstDef) == null)
            {
                LastError = "unknown minigame '" + (firstDef ?? "") + "'";
                return;
            }
            if (gm.GetIngredientCount(seedId) <= 0 || !gm.TryConsumeIngredient(seedId, 1))
            {
                LastError = "no " + seedId + " in stock";
                return;
            }

            _stepsTotal = careStack.Length;
            _stepsDone = 0;
            _qualitySum = 0f;
            _pendingQuality = 0f;
            _currentIndex = 0;

            if (!MinigameDirector.TryBegin(firstDef, SeedFor(gm)))
            {
                // Nothing started: give the seed back and stay Empty.
                gm.AddIngredient(seedId, 1);
                _stepsTotal = 0;
                _currentIndex = -1;
                LastError = "could not start care step '" + firstDef + "'";
                return;
            }

            State = GrowStationState.Caring;
            LastError = "";
            SyncGrowFx();
        }

        private void OnMinigameFinished(MinigameResult result)
        {
            if (State != GrowStationState.Caring) return;
            string expected = CurrentDefId;
            if (!string.Equals(result.DefId ?? "", expected, StringComparison.Ordinal)) return; // foreign result

            if (result.Cancelled)
            {
                Abort("aborted");
                return;
            }

            _qualitySum += Mathf.Clamp01(result.Quality);
            _stepsDone++;

            if (_stepsDone < _stepsTotal)
            {
                int next = _stepsDone;
                GameManager gm = ActiveGame();
                int seed = gm != null ? SeedFor(gm) : 0;
                if (!MinigameDirector.TryBegin(careStack[next], seed))
                {
                    Abort("could not start care step '" + (careStack[next] ?? "") + "'");
                    return;
                }
                _currentIndex = next;
                return;
            }

            _currentIndex = _stepsTotal - 1;
            CompleteCare();
        }

        private void CompleteCare()
        {
            float average = _stepsTotal > 0 ? _qualitySum / _stepsTotal : 0f;
            average = Mathf.Clamp01(average);
            float quality = Mathf.Lerp(minHarvestQuality, maxHarvestQuality, average);

            GameManager gm = ActiveGame();
            if (gm != null && !string.IsNullOrEmpty(tonicId) && tonicBonus > 0f
                && gm.GetIngredientCount(tonicId) > 0 && gm.TryConsumeIngredient(tonicId, 1))
            {
                quality += tonicBonus;
            }

            float cap = maxProducedQuality;
            if (gm != null && gm.Config != null && gm.Config.shakeQualityHigh > 0f && gm.Config.shakeQualityHigh < cap)
            {
                cap = gm.Config.shakeQualityHigh;
            }
            if (quality > cap) quality = cap;
            if (quality < 0f) quality = 0f;

            _pendingQuality = quality;
            State = GrowStationState.Ready;
            LastError = "";
            SyncGrowFx();
        }

        private void Abort(string error)
        {
            State = GrowStationState.Empty;
            _stepsTotal = 0;
            _stepsDone = 0;
            _currentIndex = -1;
            _qualitySum = 0f;
            _pendingQuality = 0f;
            LastError = error ?? "";
            SyncGrowFx();
        }

        // ------------------------------------------------------------------ harvest

        private void Harvest()
        {
            GameManager gm = ActiveGame();
            if (gm == null)
            {
                LastError = "no active game";
                return;
            }

            float quality = _pendingQuality;
            CoreResult added = gm.AddProductUnits(productId, quality, NoIngredients, harvestUnits);
            if (!added.success)
            {
                // Stay Ready with the pending batch kept; Core's message explains why.
                LastError = string.IsNullOrEmpty(added.error) ? "could not harvest" : added.error;
                return;
            }

            LastHarvestQuality = quality;
            LastHarvestCount = harvestUnits;
            State = GrowStationState.Empty;
            _stepsTotal = 0;
            _stepsDone = 0;
            _currentIndex = -1;
            _qualitySum = 0f;
            _pendingQuality = 0f;
            LastError = "";
            SyncGrowFx();

            Action<int, float> handler = Harvested;
            if (handler != null) handler(harvestUnits, quality);
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>The GameManager when it has an active game (State + player), else null.</summary>
        private static GameManager ActiveGame()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null) return null;
            return gm;
        }

        /// <summary>Deterministic seed for every care step: the world tick (like StillPressureValve).</summary>
        private static int SeedFor(GameManager gm)
        {
            return gm != null && gm.State != null ? (int)(gm.State.tickIndex & 0x7fffffff) : 0;
        }
    }
}
