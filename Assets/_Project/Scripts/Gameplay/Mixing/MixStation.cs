using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// The alley still (plan.html sections 05 and 07; v3.2 minigame per docs/art/minigames.md).
    ///
    ///   Empty --LoadBase--> BaseLoaded --(pour base full)--> Adding --(pour last ingredient full)--> Shaking
    ///         --LockShake / auto-miss--> Ready --Collect--> Empty
    ///
    /// Pour sub-phase (BaseLoaded = pouring the base, Adding = one pour per ingredient):
    /// hold Pour -> PourTilt01 ramps 0..1 (0..55 deg in 0.25 s; release -> 0 in 0.15 s);
    /// PourFill01 rises at 0.55/s scaled by tilt (0-15 deg dribble x0.25, 15-55 deg full x1.0).
    /// Fill 1.0 raises PourCompleted (glass-full beat). Base full -> Adding; an ingredient full is
    /// committed to the batch; the last allowed ingredient full -> BeginShake automatically.
    /// Releasing Pour pauses fill (tilt decays, then rate is 0). There is no pour score.
    /// BeginShake() stays public for an explicit earlier shake (0..MaxIngredients poured).
    ///
    /// Shake (SWEET SPOT, state Shaking): ShakeNeedle01 ping-pongs 0->1->0 linearly; period 1.0 s
    /// for the first bottle of the session, 0.8 s from the second onward; one pass = one traverse
    /// of the bar (period / 2 s), max 2 passes then auto-lock as a Miss. LockShake() / the Shake
    /// input lock from the live needle; LockShakeAt(marker) locks an explicit needle position
    /// through the same band helper. Bands: 0.5 +/- 0.12 -> 1.2 Perfect, 0.5 +/- 0.35 -> 1.0 Good,
    /// otherwise 0.8 Miss. Qualities come from BalanceConfig shakeQualityHigh/Standard/Low.
    ///
    /// All price / validity math is MixCalculator's (Core). No money / XP / sales/bottle-inventory
    /// state here: the collected bottle goes into Core's carried inventory (GameManager.AddBottle).
    /// Interact() (E) drives the station step by step: Empty loads the base, BaseLoaded/Adding
    /// instantly adds the next stocked cycle ingredient (until full, then begins the shake),
    /// Shaking locks, Ready calls CollectIntoInventory() (stores the bottle in the carried Core
    /// inventory, then resets the station). Collect(out batch) stays the raw step for UI/tests:
    /// it hands the batch to the caller without touching the inventory.
    ///
    /// Ingredient stock (T-036): with requireStock on (default) every ingredient added through
    /// AddIngredient(id) or poured in Adding consumes one unit from the player's Core ingredient
    /// stock (GameManager.TryConsumeIngredient); when the player has none the call fails
    /// atomically with LastError "no &lt;id&gt; in stock" and nothing changes. The automatic
    /// cycle skips ingredients that are out of stock: when no stocked ingredient remains the
    /// station offers Shake instead of Pour and Interact()/pour-completion begins the shake with
    /// what is already in the glass. requireStock = false (sandbox/test benches) or a missing
    /// GameManager / state-less manager skips the stock check entirely (behaviour as before).
    /// </summary>
    public sealed class MixStation : MonoBehaviour, IInteractable
    {
        public const string DefaultProductId = "bourbon";

        [Header("Station")]
        [Tooltip("Product loaded when Interact()/LoadBase() runs in Empty. Looked up in WorldCatalog.")]
        [SerializeField] private string defaultProductId = DefaultProductId;

        [Tooltip("Ingredient ids poured/added in order. Empty = WorldCatalog ingredient order. Unknown ids are ignored.")]
        [SerializeField] private List<string> interactIngredientCycle = new List<string>();

        [Header("Pour (docs/art/minigames.md §4 art proposals; not in BalanceConfig)")]
        [Tooltip("Bottle tilt at PourTilt01 = 1, in degrees (z-rotation driven by MixViewmodel).")]
        [SerializeField] private float pourMaxTiltDegrees = PourTiming.DefaultMaxTiltDegrees;
        [Tooltip("Seconds for PourTilt01 to ramp 0 -> 1 while Pour is held.")]
        [SerializeField] private float pourTiltUpSeconds = PourTiming.DefaultTiltUpSeconds;
        [Tooltip("Seconds for PourTilt01 to ramp 1 -> 0 after Pour is released.")]
        [SerializeField] private float pourTiltDownSeconds = PourTiming.DefaultTiltDownSeconds;
        [Tooltip("Fill units per second at full tilt (0..1 fill; 0.55/s = ~1.8 s per pour).")]
        [SerializeField] private float pourFillPerSecond = PourTiming.DefaultFillPerSecond;
        [Tooltip("Tilt in degrees up to which the stream is a dribble.")]
        [SerializeField] private float pourDribbleMaxDegrees = PourTiming.DefaultDribbleMaxDegrees;
        [Tooltip("Fill rate multiplier in the dribble band (0..pourDribbleMaxDegrees).")]
        [SerializeField] private float pourDribbleRateMultiplier = PourTiming.DefaultDribbleMultiplier;

        [Header("Shake — SWEET SPOT (docs/art/minigames.md §5 art proposals; qualities come from BalanceConfig)")]
        [Tooltip("Needle period for the first bottle of the session (seconds for 0 -> 1 -> 0).")]
        [SerializeField] private float firstBottleShakePeriod = ShakeTiming.DefaultFirstPeriodSeconds;
        [Tooltip("Needle period from the second bottle of the session onward.")]
        [SerializeField] private float laterBottleShakePeriod = ShakeTiming.DefaultLaterPeriodSeconds;
        [Tooltip("Perfect band half-width around 0.5 (0.12 -> 0.38..0.62).")]
        [SerializeField] private float perfectHalfWidth = ShakeTiming.DefaultPerfectHalfWidth;
        [Tooltip("Good band half-width around 0.5 (0.35 -> 0.15..0.85).")]
        [SerializeField] private float goodHalfWidth = ShakeTiming.DefaultGoodHalfWidth;
        [Tooltip("Traverses of the bar allowed before the shake auto-locks as a Miss (2 = one full ping-pong period).")]
        [SerializeField] private int maxShakePasses = ShakeTiming.DefaultMaxPasses;

        [Header("Ingredient stock (T-036)")]
        [Tooltip("Consume one unit from the player's Core ingredient stock (GameManager.TryConsumeIngredient) for every ingredient added or poured. Off = sandbox/test bench. Without a GameManager with an active game the stock check is skipped.")]
        [SerializeField] private bool requireStock = true;

        private static readonly List<string> NoIngredients = new List<string>();

        private readonly List<string> _ingredients = new List<string>();
        private string _productId = "";
        private MixedBatch _readyBatch;
        private MixResult _readyResult;
        private int _cycleIndex;
        private long _priceTick;
        private int _priceCache;
        private bool _priceCacheValid;
        private WorldCatalog _cycleCatalog;
        private List<string> _cycleCache;

        // Pour view/timing state
        private bool _pourHeld;
        private float _pourTilt01;
        private float _pourFill01;

        // Shake state
        private float _shakeStartTime;
        private float _activeShakePeriod = ShakeTiming.DefaultFirstPeriodSeconds;
        private int _bottlesShaken;
        private float _needle01;
        private ShakeStamp _shakeStamp = ShakeStamp.None;
        private float _lockedQuality;
        private float _stampTime;

        // ------------------------------------------------------------------ read-only state for UI / tests

        /// <summary>Current state of the station.</summary>
        public MixStationState State { get; private set; } = MixStationState.Empty;

        /// <summary>Short prompt for the current state (None when no GameManager context).</summary>
        public MixPrompt Prompt
        {
            get
            {
                BalanceConfig cfg;
                WorldCatalog catalog;
                if (!TryGetContext(out cfg, out catalog)) return MixPrompt.None;
                switch (State)
                {
                    case MixStationState.Empty: return MixPrompt.LoadBase;
                    case MixStationState.BaseLoaded: return MixPrompt.Pour;
                    case MixStationState.Adding:
                    {
                        if (_ingredients.Count >= EffectiveMaxIngredients(catalog.FindProduct(_productId), cfg)) return MixPrompt.Shake;
                        GameManager stockManager;
                        TryGetStockContext(out stockManager);
                        if (stockManager != null && string.IsNullOrEmpty(NextAvailableCycleId(catalog, stockManager))) return MixPrompt.Shake;
                        return MixPrompt.Pour;
                    }
                    case MixStationState.Shaking: return MixPrompt.Shake;
                    case MixStationState.Ready: return MixPrompt.Collect;
                    default: return MixPrompt.None;
                }
            }
        }

        /// <summary>Bottle tilt 0..1 (0 = upright, 1 = pourMaxTiltDegrees). Ramps up in 0.25 s, down in 0.15 s.</summary>
        public float PourTilt01 { get { return _pourTilt01; } }

        /// <summary>
        /// Glass fill 0..1. In BaseLoaded/Adding it is the active pour fill (rises while pouring,
        /// paused where Pour was released, resets for the next pour); 1 while Shaking/Ready
        /// (glass steady / full); 0 in Empty.
        /// </summary>
        public float PourFill01 { get { return _pourFill01; } }

        /// <summary>True while a pour is in progress (BaseLoaded/Adding and the bottle is tilted).</summary>
        public bool Pouring
        {
            get { return (State == MixStationState.BaseLoaded || State == MixStationState.Adding) && _pourTilt01 > 0f; }
        }

        /// <summary>Ingredients poured into (or added to) the current bottle; 0..MaxIngredients.</summary>
        public int IngredientsPoured { get { return _ingredients.Count; } }

        /// <summary>Product id of the bottle in progress or ready; "" while Empty.</summary>
        public string ProductId { get { return _productId; } }

        /// <summary>Ingredient ids added so far this bottle (read-only view; do not mutate).</summary>
        public IReadOnlyList<string> IngredientIds { get { return _ingredients; } }

        /// <summary>Same as IngredientsPoured (T-004 name kept).</summary>
        public int IngredientCount { get { return _ingredients.Count; } }

        /// <summary>
        /// Next ingredient the automatic path (Interact / pour sub-phase) would add: the first
        /// entry from the cycle position that is in stock when stock is required; "" when none
        /// is available (or not in BaseLoaded/Adding, or no GameManager context).
        /// </summary>
        public string NextIngredientId
        {
            get
            {
                if (State != MixStationState.BaseLoaded && State != MixStationState.Adding) return "";
                BalanceConfig cfg;
                WorldCatalog catalog;
                if (!TryGetContext(out cfg, out catalog)) return "";
                GameManager stockManager;
                TryGetStockContext(out stockManager);
                return NextAvailableCycleId(catalog, stockManager);
            }
        }

        /// <summary>
        /// When true (default) every ingredient added or poured consumes one unit from the
        /// player's Core ingredient stock (GameManager.TryConsumeIngredient). Set false for
        /// sandbox benches / pure state-machine tests; without a GameManager with an active
        /// State/Config/Catalog the stock check is skipped anyway.
        /// </summary>
        public bool RequireStock
        {
            get { return requireStock; }
            set { requireStock = value; }
        }

        /// <summary>
        /// Effective ingredient cap for the current (or, in Empty, the default) product:
        /// min(BalanceConfig.maxIngredientsPerBottle, ProductData.maxIngredients) — the same rule
        /// MixCalculator.Evaluate enforces. 0 when no GameManager exists.
        /// </summary>
        public int MaxIngredients
        {
            get
            {
                BalanceConfig cfg;
                WorldCatalog catalog;
                if (!TryGetContext(out cfg, out catalog)) return 0;
                ProductData product = catalog.FindProduct(State == MixStationState.Empty ? DefaultProductIdOrFallback() : _productId);
                return EffectiveMaxIngredients(product, cfg);
            }
        }

        /// <summary>SWEET SPOT needle position 0..1. Live while Shaking (reads Time.time), frozen at the locked spot in Ready, 0 otherwise.</summary>
        public float ShakeNeedle01
        {
            get
            {
                if (State == MixStationState.Shaking) return ShakeTiming.NeedleAt(Time.time - _shakeStartTime, _activeShakePeriod);
                return _needle01;
            }
        }

        /// <summary>T-004 name for ShakeNeedle01; kept so existing callers keep compiling.</summary>
        public float MarkerPosition { get { return ShakeNeedle01; } }

        /// <summary>Traverses of the bar left before the needle auto-locks as a Miss; 0 outside Shaking.</summary>
        public int ShakePassesLeft
        {
            get
            {
                if (State != MixStationState.Shaking) return 0;
                return ShakeTiming.PassesLeft(Time.time - _shakeStartTime, _activeShakePeriod, MaxShakePasses);
            }
        }

        /// <summary>Result stamp of the last lock: None until locked, then Perfect / Good / Miss (held through Ready).</summary>
        public ShakeStamp ShakeResult { get { return _shakeStamp; } }

        /// <summary>Locked shake quality from BalanceConfig (1.2 / 1.0 / 0.8); 0 until locked.</summary>
        public float LockedQuality { get { return _lockedQuality; } }

        /// <summary>Seconds since the stamp was locked (0 at the instant of locking; 0 while ShakeResult is None).</summary>
        public float StampAge
        {
            get
            {
                if (_shakeStamp == ShakeStamp.None) return 0f;
                float age = Time.time - _stampTime;
                return age > 0f ? age : 0f;
            }
        }

        /// <summary>Period of the active shake while Shaking, otherwise the period the next shake will use.</summary>
        public float ShakePeriodSeconds
        {
            get
            {
                if (State == MixStationState.Shaking) return _activeShakePeriod;
                return _bottlesShaken < 1 ? SafePeriod(firstBottleShakePeriod, ShakeTiming.DefaultFirstPeriodSeconds) : SafePeriod(laterBottleShakePeriod, ShakeTiming.DefaultLaterPeriodSeconds);
            }
        }

        /// <summary>Perfect band half-width around 0.5 (for the HUD meter).</summary>
        public float PerfectHalfWidth { get { return Math.Abs(perfectHalfWidth); } }

        /// <summary>Good band half-width around 0.5 (for the HUD meter).</summary>
        public float GoodHalfWidth { get { return Math.Max(Math.Abs(goodHalfWidth), Math.Abs(perfectHalfWidth)); } }

        /// <summary>Maximum needle passes per shake (default 2).</summary>
        public int MaxShakePasses { get { return maxShakePasses < 1 ? 1 : maxShakePasses; } }

        /// <summary>Shakes started on this station since creation or the last ResetSession (drives the period switch).</summary>
        public int BottlesShaken { get { return _bottlesShaken; } }

        /// <summary>Reason the last rejected call failed; "" after a successful call.</summary>
        public string LastError { get; private set; } = "";

        /// <summary>Copy of the batch waiting in Ready; null in every other state.</summary>
        public MixedBatch ReadyBatch
        {
            get { return State == MixStationState.Ready && _readyBatch != null ? CopyOf(_readyBatch) : null; }
        }

        /// <summary>MixCalculator result at lock time (includes the tick phase); null unless Ready. Treat as read-only.</summary>
        public MixResult CurrentResult { get { return State == MixStationState.Ready ? _readyResult : null; } }

        /// <summary>
        /// Price of the ready bottle at the current tick's phase (MixCalculator.EvaluateAtTick,
        /// day x1.0 / night x1.5), 0 when not Ready. Recomputed when the tick changes.
        /// </summary>
        public int EvaluatedPrice
        {
            get
            {
                if (State != MixStationState.Ready || _readyBatch == null) return 0;

                BalanceConfig cfg;
                WorldCatalog catalog;
                if (!TryGetContext(out cfg, out catalog))
                {
                    return _readyResult != null ? _readyResult.price : 0;
                }

                long tick = CurrentTick(cfg);
                if (!_priceCacheValid || _priceTick != tick)
                {
                    MixResult current = MixCalculator.EvaluateAtTick(_readyBatch, cfg, catalog, tick);
                    _priceCache = current.valid ? current.price : 0;
                    _priceTick = tick;
                    _priceCacheValid = true;
                }
                return _priceCache;
            }
        }

        /// <summary>Raised after every state change: (previousState, newState).</summary>
        public event Action<MixStationState, MixStationState> StateChanged;

        /// <summary>Raised each time a pour reaches fill 1.0 (glass-full beat), before the state advances / the fill resets.</summary>
        public event Action PourCompleted;

        /// <summary>
        /// Raised on every shake lock (player press or auto-miss): quality x100 as int (120 / 100 / 80)
        /// and the band stamp. Raised after StateChanged and before BatchReady.
        /// </summary>
        public event Action<int, ShakeStamp> ShakeLocked;

        /// <summary>Raised when the shake locks into Ready: (copy of the ready batch, MixCalculator result at lock time).</summary>
        public event Action<MixedBatch, MixResult> BatchReady;

        /// <summary>Raised when Collect succeeds, after the state has returned to Empty: (the collected batch).</summary>
        public event Action<MixedBatch> BatchCollected;

        // ------------------------------------------------------------------ Unity loop (view state only)

        private void Update()
        {
            if (State == MixStationState.BaseLoaded || State == MixStationState.Adding)
            {
                UpdatePour(Time.deltaTime);
            }
            else if (State == MixStationState.Shaking)
            {
                UpdateShake();
            }
        }

        // ------------------------------------------------------------------ IInteractable

        /// <summary>
        /// Generic [E] HUD prompt for the states that use a single Interact press: "LOAD BASE"
        /// and "COLLECT". Returns "" while Prompt is Pour or Shake (the minigame HUD shows
        /// "X POUR" / "S SHAKE" there — MixStation.Prompt carries the enum for it) and when no
        /// GameManager/Config/Catalog exists.
        /// </summary>
        public string GetPromptText()
        {
            switch (Prompt)
            {
                case MixPrompt.LoadBase: return "LOAD BASE";
                case MixPrompt.Collect: return "COLLECT";
                default: return "";
            }
        }

        /// <summary>
        /// Legacy single-button flow (E): Empty loads the base; BaseLoaded/Adding instantly adds
        /// the next stocked cycle ingredient until MaxIngredients is reached (or nothing stocked
        /// is left), then begins the shake; Shaking locks the shake; Ready collects the bottle.
        /// </summary>
        public void Interact()
        {
            BalanceConfig cfg;
            WorldCatalog catalog;
            if (!TryGetContext(out cfg, out catalog)) return;

            switch (State)
            {
                case MixStationState.Empty:
                    if (TryOpenCraftingWorkbench(DefaultProductIdOrFallback())) break;
                    LoadBase();
                    break;

                case MixStationState.BaseLoaded:
                case MixStationState.Adding:
                {
                    if (_ingredients.Count >= EffectiveMaxIngredients(catalog.FindProduct(_productId), cfg))
                    {
                        BeginShake();
                        break;
                    }
                    List<string> cycle = ResolveCycle(catalog);
                    if (cycle.Count == 0)
                    {
                        Reject("catalog has no ingredients");
                        break;
                    }
                    GameManager stockManager;
                    TryGetStockContext(out stockManager);
                    string nextId = NextAvailableCycleId(catalog, stockManager);
                    if (string.IsNullOrEmpty(nextId))
                    {
                        // Nothing left in stock to add: the next press begins the shake with what is in the glass.
                        BeginShake();
                        break;
                    }
                    if (AddIngredient(nextId)) _cycleIndex = (cycle.IndexOf(nextId) + 1) % cycle.Count;
                    break;
                }

                case MixStationState.Shaking:
                    LockShake();
                    break;

                case MixStationState.Ready:
                    CollectIntoInventory();
                    break;
            }
        }

        /// <summary>
        /// Opens the Schedule I Prepare-Make-Mix workbench (Underlord.UI.ScheduleCraftingWorkbench)
        /// when present in a live gameplay scene; returns false in headless/unit tests so the legacy
        /// MixStation state machine keeps working identically.
        /// </summary>
        private static bool TryOpenCraftingWorkbench(string productId)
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
                    object result = open.Invoke(mb, new object[] { productId ?? "" });
                    if (result is bool && (bool)result) return true;
                }
            }
            catch (Exception)
            {
            }
            return false;
        }

        // ------------------------------------------------------------------ pour / shake input hooks

        /// <summary>
        /// Holds or releases the pour (MixStationInput calls this from the "Pour" action while
        /// the player is at the still). Only counts in BaseLoaded/Adding; ignored otherwise.
        /// </summary>
        public void SetPourHeld(bool held)
        {
            _pourHeld = held && (State == MixStationState.BaseLoaded || State == MixStationState.Adding);
        }

        // ------------------------------------------------------------------ public step methods (UI / tests)

        /// <summary>Empty -> BaseLoaded using the serialized default product id.</summary>
        public bool LoadBase()
        {
            return LoadBase(DefaultProductIdOrFallback());
        }

        /// <summary>
        /// Empty -> BaseLoaded. The product id must resolve in WorldCatalog and pass
        /// MixCalculator's validation (probed with zero ingredients at standard quality).
        /// </summary>
        public bool LoadBase(string productId)
        {
            BalanceConfig cfg;
            WorldCatalog catalog;
            if (!TryGetContext(out cfg, out catalog)) return Reject("no GameManager");
            if (State != MixStationState.Empty) return Reject("base already loaded");
            if (string.IsNullOrEmpty(productId)) return Reject("product id is empty");

            MixedBatch probe = new MixedBatch(productId, NoIngredients, cfg.shakeQualityStandard);
            MixResult check = MixCalculator.Evaluate(probe, cfg, catalog, 1f);
            if (!check.valid) return Reject(check.error);

            _productId = productId;
            _ingredients.Clear();
            _readyBatch = null;
            _readyResult = null;
            _priceCacheValid = false;
            ResetPourState(0f);
            ClearLock();
            LastError = "";
            SetState(MixStationState.BaseLoaded);
            return true;
        }

        /// <summary>
        /// BaseLoaded/Adding -> Adding. Instantly adds the ingredient (skips its pour; the
        /// interactive path pours it instead). The candidate bottle is validated by
        /// MixCalculator.Evaluate, which rejects unknown ids and a 4th ingredient (the max is
        /// min(BalanceConfig.maxIngredientsPerBottle, ProductData.maxIngredients)). With stock
        /// tracking active (requireStock + an active GameManager) one unit of the ingredient is
        /// consumed from the player's Core stock; with none left the call fails atomically with
        /// LastError "no &lt;id&gt; in stock" and the recipe/state stay untouched.
        /// </summary>
        public bool AddIngredient(string ingredientId)
        {
            BalanceConfig cfg;
            WorldCatalog catalog;
            if (!TryGetContext(out cfg, out catalog)) return Reject("no GameManager");
            if (State != MixStationState.BaseLoaded && State != MixStationState.Adding) return Reject("no base loaded");
            if (string.IsNullOrEmpty(ingredientId)) return Reject("ingredient id is empty");

            GameManager stockManager;
            TryGetStockContext(out stockManager);
            if (!TryCommitIngredient(ingredientId, cfg, catalog, stockManager)) return false;

            _pourFill01 = 0f;
            SetState(MixStationState.Adding);
            return true;
        }

        /// <summary>
        /// BaseLoaded/Adding -> Shaking. Starts the needle at 0 and increments BottlesShaken
        /// (the first shake uses firstBottleShakePeriod, later ones laterBottleShakePeriod).
        /// Also called automatically when the last allowed ingredient's pour completes.
        /// </summary>
        public bool BeginShake()
        {
            BalanceConfig cfg;
            WorldCatalog catalog;
            if (!TryGetContext(out cfg, out catalog)) return Reject("no GameManager");
            if (State != MixStationState.BaseLoaded && State != MixStationState.Adding) return Reject("nothing to shake");

            MixedBatch probe = new MixedBatch(_productId, _ingredients, cfg.shakeQualityStandard);
            MixResult check = MixCalculator.Evaluate(probe, cfg, catalog, 1f);
            if (!check.valid) return Reject(check.error);

            _pourHeld = false;
            _pourTilt01 = 0f;
            _pourFill01 = 1f; // glass steady / full for the shake
            ClearLock();
            _bottlesShaken++;
            _activeShakePeriod = _bottlesShaken <= 1
                ? SafePeriod(firstBottleShakePeriod, ShakeTiming.DefaultFirstPeriodSeconds)
                : SafePeriod(laterBottleShakePeriod, ShakeTiming.DefaultLaterPeriodSeconds);
            _shakeStartTime = Time.time;
            _needle01 = 0f;
            LastError = "";
            SetState(MixStationState.Shaking);
            return true;
        }

        /// <summary>
        /// Shaking -> Ready using the needle position at Time.time right now. Past the last pass
        /// (or unreadable) the lock is a Miss. Pressing Shake / calling this ends the shake.
        /// </summary>
        public bool LockShake()
        {
            if (State != MixStationState.Shaking) return Reject("not shaking");
            float elapsed = Time.time - _shakeStartTime;
            if (ShakeTiming.PassesLeft(elapsed, _activeShakePeriod, MaxShakePasses) <= 0)
            {
                return CompleteShake(ShakeStamp.Miss, 0f);
            }
            float needle = ShakeTiming.NeedleAt(elapsed, _activeShakePeriod);
            ShakeStamp stamp = ShakeTiming.BandForMarker(needle, perfectHalfWidth, goodHalfWidth);
            return CompleteShake(stamp, needle);
        }

        /// <summary>
        /// Shaking -> Ready with an explicit needle position (0..1) instead of Time.time, e.g.
        /// for a deterministic test or UI. The band stamp comes from the same ShakeTiming helper
        /// (0.5 +/- 0.12 Perfect, 0.5 +/- 0.35 Good, else Miss).
        /// </summary>
        public bool LockShakeAt(float marker)
        {
            BalanceConfig cfg;
            WorldCatalog catalog;
            if (!TryGetContext(out cfg, out catalog)) return Reject("no GameManager");
            if (State != MixStationState.Shaking) return Reject("not shaking");

            ShakeStamp stamp = ShakeTiming.BandForMarker(marker, perfectHalfWidth, goodHalfWidth);
            return CompleteShake(stamp, marker);
        }

        /// <summary>
        /// Ready -> carries the bottle (T-047): stores the ready batch in the player's Core
        /// carried inventory (GameManager.AddBottle(batch), validated there with recipe/quality)
        /// and then resets the station through Collect(out) (StateChanged -> Empty, BatchCollected).
        /// Capacity is checked first: when the player already carries BottleCapacity bottles the
        /// call fails with LastError "bottle capacity reached (N)", stays Ready and keeps the
        /// bottle at the station. If Core still refuses the add, nothing is reset, the station
        /// stays Ready with LastError = Core's error and the bottle is not lost. Because the
        /// bottle is added before Collect resets the station, subscribers of BatchCollected
        /// already see it in GameManager.Bottles. This is what Interact() runs in Ready.
        /// </summary>
        public bool CollectIntoInventory()
        {
            if (State != MixStationState.Ready || _readyBatch == null) return Reject("nothing to collect");

            GameManager manager = GameManager.Instance;
            if (manager == null || manager.Config == null || manager.Catalog == null || manager.State == null || manager.State.player == null)
            {
                return Reject("no GameManager");
            }

            int capacity = manager.BottleCapacity;
            if ((long)manager.BottleCount + 1 > capacity)
            {
                return Reject("bottle capacity reached (" + capacity.ToString(CultureInfo.InvariantCulture) + ")");
            }

            CoreResult added = manager.AddBottle(_readyBatch);
            if (!added.success)
            {
                string error = string.IsNullOrEmpty(added.error) ? "bottle could not be stored" : added.error;
                Debug.LogError("MixStation: could not store the collected bottle in the carried inventory: " + error);
                return Reject(error);
            }

            MixedBatch collected;
            if (!Collect(out collected))
            {
                // Defensive: Collect can only fail when the station is not Ready (checked above).
                Debug.LogError("MixStation: bottle was added to the carried inventory but Collect() failed: " + (LastError ?? ""));
                return false;
            }
            return true;
        }

        /// <summary>
        /// Ready -> Empty. Returns false (batch null) unless the station is Ready. On success
        /// the caller owns the returned MixedBatch; BatchCollected is raised after the reset.
        /// Raw step for UI/tests: it does NOT add the batch to the carried inventory
        /// (Interact() uses CollectIntoInventory() for that).
        /// </summary>
        public bool Collect(out MixedBatch batch)
        {
            batch = null;
            if (State != MixStationState.Ready || _readyBatch == null) return Reject("nothing to collect");

            batch = _readyBatch;
            _readyBatch = null;
            _readyResult = null;
            _ingredients.Clear();
            _productId = "";
            _priceCacheValid = false;
            ResetPourState(0f);
            ClearLock();
            LastError = "";
            SetState(MixStationState.Empty);

            Action<MixedBatch> handler = BatchCollected;
            if (handler != null) handler(batch);
            return true;
        }

        /// <summary>Discards any bottle in progress and returns to Empty (UI cancel / test helper). Session bottle count is kept.</summary>
        public void ResetStation()
        {
            DiscardToEmpty();
        }

        /// <summary>Resets the station to Empty and forgets the session bottle count (next shake uses the first-bottle period again).</summary>
        public void ResetSession()
        {
            DiscardToEmpty();
            _bottlesShaken = 0;
            _activeShakePeriod = SafePeriod(firstBottleShakePeriod, ShakeTiming.DefaultFirstPeriodSeconds);
            _needle01 = 0f;
        }

        // ------------------------------------------------------------------ internals

        private void DiscardToEmpty()
        {
            _ingredients.Clear();
            _productId = "";
            _readyBatch = null;
            _readyResult = null;
            _priceCacheValid = false;
            ResetPourState(0f);
            ClearLock();
            LastError = "";
            SetState(MixStationState.Empty);
        }

        private void UpdatePour(float dt)
        {
            if (dt < 0f || float.IsNaN(dt)) dt = 0f;
            _pourTilt01 = PourTiming.StepTilt(_pourTilt01, _pourHeld, dt, pourTiltUpSeconds, pourTiltDownSeconds);

            float tiltDegrees = PourTiming.TiltDegrees(_pourTilt01, pourMaxTiltDegrees);
            float rate = PourTiming.FillRateForTiltDegrees(tiltDegrees, pourFillPerSecond, pourDribbleMaxDegrees, pourDribbleRateMultiplier);
            if (rate <= 0f || _pourFill01 >= 1f) return;

            _pourFill01 += rate * dt;
            if (_pourFill01 >= 1f) CompletePour();
        }

        private void CompletePour()
        {
            _pourFill01 = 1f; // glass-full beat: subscribers of PourCompleted read fill 1.0
            Action handler = PourCompleted;
            if (handler != null) handler();

            if (State != MixStationState.BaseLoaded && State != MixStationState.Adding) return;

            BalanceConfig cfg;
            WorldCatalog catalog;
            if (!TryGetContext(out cfg, out catalog)) return;

            if (State == MixStationState.BaseLoaded)
            {
                // Base poured -> Adding: first ingredient prompt; tilt/held are kept so a held Pour keeps streaming.
                _pourFill01 = 0f;
                int max = EffectiveMaxIngredients(catalog.FindProduct(_productId), cfg);
                if (max <= 0)
                {
                    BeginShake();
                    return;
                }
                GameManager stockManager;
                TryGetStockContext(out stockManager);
                if (stockManager != null && string.IsNullOrEmpty(NextAvailableCycleId(catalog, stockManager)))
                {
                    // Stock tracking is on and nothing (in stock) can be added: the base-only bottle goes straight to the shake.
                    BeginShake();
                    return;
                }
                SetState(MixStationState.Adding);
                return;
            }

            // Adding: commit the poured ingredient (MixCalculator validation + one unit of Core stock).
            if (!CommitPouredIngredient(cfg, catalog)) return;

            int maxIngredients = EffectiveMaxIngredients(catalog.FindProduct(_productId), cfg);
            if (_ingredients.Count >= maxIngredients)
            {
                BeginShake(); // last allowed ingredient poured -> Shaking (fill 1.0 / tilt 0)
                return;
            }
            GameManager stockAfter;
            TryGetStockContext(out stockAfter);
            if (stockAfter != null && string.IsNullOrEmpty(NextAvailableCycleId(catalog, stockAfter)))
            {
                BeginShake(); // no stocked ingredient left -> Shaking with what is in the glass
                return;
            }
            _pourFill01 = 0f; // next ingredient starts a new pour
        }

        private bool CanCommitIngredient(string ingredientId, BalanceConfig cfg, WorldCatalog catalog)
        {
            List<string> candidate = new List<string>(_ingredients);
            candidate.Add(ingredientId);
            MixedBatch probe = new MixedBatch(_productId, candidate, cfg.shakeQualityStandard);
            MixResult check = MixCalculator.Evaluate(probe, cfg, catalog, 1f);
            if (!check.valid) return Reject(check.error);
            return true;
        }

        /// <summary>
        /// Validates the recipe candidate with MixCalculator and, when a Core stock context is
        /// active, consumes one unit of the ingredient (atomic: no stock -> nothing changes).
        /// </summary>
        private bool TryCommitIngredient(string ingredientId, BalanceConfig cfg, WorldCatalog catalog, GameManager stockManager)
        {
            if (!CanCommitIngredient(ingredientId, cfg, catalog)) return false;
            if (stockManager != null)
            {
                if (stockManager.GetIngredientCount(ingredientId) <= 0) return Reject(NoStockError(ingredientId));
                if (!stockManager.TryConsumeIngredient(ingredientId, 1)) return Reject(NoStockError(ingredientId));
            }
            _ingredients.Add(ingredientId);
            LastError = "";
            return true;
        }

        private bool CommitPouredIngredient(BalanceConfig cfg, WorldCatalog catalog)
        {
            GameManager stockManager;
            TryGetStockContext(out stockManager);
            List<string> cycle = ResolveCycle(catalog);
            if (cycle.Count == 0)
            {
                _pourFill01 = 0f;
                return Reject("catalog has no ingredients");
            }
            string id = NextAvailableCycleId(catalog, stockManager);
            if (string.IsNullOrEmpty(id))
            {
                _pourFill01 = 0f;
                return Reject(NoStockError(NextCycleIngredientId(catalog)));
            }
            if (!TryCommitIngredient(id, cfg, catalog, stockManager))
            {
                _pourFill01 = 0f;
                return false;
            }
            int index = cycle.IndexOf(id);
            if (index >= 0) _cycleIndex = (index + 1) % cycle.Count;
            return true;
        }

        private void UpdateShake()
        {
            float elapsed = Time.time - _shakeStartTime;
            _needle01 = ShakeTiming.NeedleAt(elapsed, _activeShakePeriod);
            if (ShakeTiming.PassesLeft(elapsed, _activeShakePeriod, MaxShakePasses) <= 0)
            {
                // Needle finished its passes without a press: lock as a miss automatically.
                CompleteShake(ShakeStamp.Miss, 0f);
            }
        }

        private bool CompleteShake(ShakeStamp stamp, float marker)
        {
            BalanceConfig cfg;
            WorldCatalog catalog;
            if (!TryGetContext(out cfg, out catalog)) return Reject("no GameManager");

            float quality;
            switch (stamp)
            {
                case ShakeStamp.Perfect: quality = cfg.shakeQualityHigh; break;
                case ShakeStamp.Good: quality = cfg.shakeQualityStandard; break;
                default:
                    stamp = ShakeStamp.Miss;
                    quality = cfg.shakeQualityLow;
                    break;
            }
            if (!MixCalculator.IsShakeQuality(quality, cfg))
            {
                return Reject("shake quality is not one of BalanceConfig shakeQualityLow/Standard/High");
            }

            MixedBatch candidate = new MixedBatch(_productId, _ingredients, quality);
            MixResult result = MixCalculator.EvaluateAtTick(candidate, cfg, catalog, CurrentTick(cfg));
            if (!result.valid) return Reject(result.error);

            _readyBatch = candidate;
            _readyResult = result;
            _priceCacheValid = false;
            _needle01 = ClampUnit(marker);
            _pourHeld = false;
            _pourTilt01 = 0f;
            _pourFill01 = 1f;
            _shakeStamp = stamp;
            _lockedQuality = quality;
            _stampTime = Time.time;
            LastError = "";
            SetState(MixStationState.Ready);

            Action<int, ShakeStamp> locked = ShakeLocked;
            if (locked != null) locked(QualityPercent(quality), stamp);
            Action<MixedBatch, MixResult> ready = BatchReady;
            if (ready != null) ready(CopyOf(_readyBatch), result);
            return true;
        }

        private void ResetPourState(float fill)
        {
            _pourHeld = false;
            _pourTilt01 = 0f;
            _pourFill01 = fill;
        }

        private void ClearLock()
        {
            _shakeStamp = ShakeStamp.None;
            _lockedQuality = 0f;
            _stampTime = 0f;
            _needle01 = 0f;
        }

        /// <summary>
        /// First ingredient from the cycle position (_cycleIndex) that can be added right now:
        /// when a stock manager is active, entries with no stock are skipped (the cycle carries
        /// across bottles so a single-button greybox player sees every stocked ingredient);
        /// without stock tracking every entry is available. "" when the cycle is empty or
        /// nothing is in stock.
        /// </summary>
        private string NextAvailableCycleId(WorldCatalog catalog, GameManager stockManager)
        {
            List<string> cycle = ResolveCycle(catalog);
            int count = cycle.Count;
            if (count == 0) return "";
            int start = _cycleIndex % count;
            for (int step = 0; step < count; step++)
            {
                string id = cycle[(start + step) % count];
                if (stockManager == null || stockManager.GetIngredientCount(id) > 0) return id;
            }
            return "";
        }

        private string NextCycleIngredientId(WorldCatalog catalog)
        {
            List<string> cycle = ResolveCycle(catalog);
            if (cycle.Count == 0) return "";
            return cycle[_cycleIndex % cycle.Count];
        }

        private List<string> ResolveCycle(WorldCatalog catalog)
        {
            if (_cycleCache != null && ReferenceEquals(_cycleCatalog, catalog)) return _cycleCache;

            List<string> cycle = new List<string>();
            if (interactIngredientCycle != null)
            {
                for (int i = 0; i < interactIngredientCycle.Count; i++)
                {
                    string id = interactIngredientCycle[i];
                    if (!string.IsNullOrEmpty(id) && catalog.FindIngredient(id) != null && !cycle.Contains(id)) cycle.Add(id);
                }
            }
            if (cycle.Count == 0 && catalog.ingredients != null)
            {
                for (int i = 0; i < catalog.ingredients.Count; i++)
                {
                    IngredientData ingredient = catalog.ingredients[i];
                    if (ingredient != null && !string.IsNullOrEmpty(ingredient.id) && !cycle.Contains(ingredient.id)) cycle.Add(ingredient.id);
                }
            }

            _cycleCatalog = catalog;
            _cycleCache = cycle;
            return cycle;
        }

        private string DefaultProductIdOrFallback()
        {
            return string.IsNullOrEmpty(defaultProductId) ? DefaultProductId : defaultProductId;
        }

        private void SetState(MixStationState next)
        {
            if (State == next) return;
            MixStationState previous = State;
            State = next;
            Action<MixStationState, MixStationState> handler = StateChanged;
            if (handler != null) handler(previous, next);
        }

        private bool Reject(string error)
        {
            LastError = error ?? "";
            return false;
        }

        private static bool TryGetContext(out BalanceConfig cfg, out WorldCatalog catalog)
        {
            cfg = null;
            catalog = null;
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.Config == null || manager.Catalog == null) return false;
            cfg = manager.Config;
            catalog = manager.Catalog;
            return true;
        }

        /// <summary>
        /// Active Core ingredient stock for the station: only when requireStock is on and a
        /// GameManager with an active State, Config and Catalog exists. Returns false (manager
        /// null -> no stock check, behaviour as before) for sandbox benches (requireStock off)
        /// and for a missing manager or a manager before its first NewGame/LoadGame.
        /// </summary>
        private bool TryGetStockContext(out GameManager manager)
        {
            manager = null;
            if (!requireStock) return false;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Config == null || gm.Catalog == null) return false;
            manager = gm;
            return true;
        }

        private static string NoStockError(string ingredientId)
        {
            return "no " + (string.IsNullOrEmpty(ingredientId) ? "ingredient" : ingredientId) + " in stock";
        }

        private static long CurrentTick(BalanceConfig cfg)
        {
            GameManager manager = GameManager.Instance;
            if (manager != null && manager.State != null) return manager.State.tickIndex;
            return GameClock.StartTick(cfg);
        }

        private static int EffectiveMaxIngredients(ProductData product, BalanceConfig cfg)
        {
            // Mirrors MixCalculator.Evaluate's cap: min(config cap, product cap; product <= 0 means config).
            int maxFromConfig = cfg.maxIngredientsPerBottle < 0 ? 0 : cfg.maxIngredientsPerBottle;
            if (product == null) return maxFromConfig;
            int maxFromProduct = product.maxIngredients > 0 ? product.maxIngredients : maxFromConfig;
            return Math.Min(maxFromConfig, maxFromProduct);
        }

        private static float SafePeriod(float value, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f) return fallback;
            return value;
        }

        private static int QualityPercent(float quality)
        {
            return (int)Math.Round((double)quality * 100.0, MidpointRounding.AwayFromZero);
        }

        private static MixedBatch CopyOf(MixedBatch source)
        {
            if (source == null) return null;
            return new MixedBatch(source.productId, source.ingredientIds, source.quality);
        }

        private static float ClampUnit(float value)
        {
            if (float.IsNaN(value) || value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }
    }
}
