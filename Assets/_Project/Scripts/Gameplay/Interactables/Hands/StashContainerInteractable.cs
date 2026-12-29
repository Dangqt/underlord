using System;
using System.Collections.Generic;
using System.Reflection;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Wave A hands-loop stash container (hands-loop.md §1.4). Put it on the `Hands_StashLocker`
    /// prop (or a room / trunk / warehouse prop) with a BoxCollider on the Interactable layer and a
    /// WorldTitleTag (WorldLabelPresets.Hands("stash_locker") = "Stash Locker" / "Store · take ·
    /// count"; "room_stash" = "Room Stash"; "trunk" = "Trunk"; "warehouse_stash" = "Warehouse Stash").
    ///
    /// Serialized `stashId` (StashState.id "stash_<n>"), `cityId` (empty = the player's current
    /// city), `kind` (StashKinds: locker default, room, trunk, warehouse) and `productId` (empty =
    /// the stash's current product when it holds one, else the first catalog product with units in
    /// the city's crate).
    ///
    /// Single-prompt contract (PlayerInteractor calls one Interact):
    ///   Prompt (GetPromptText(), "" without an active game / while a minigame runs):
    ///     stash missing (or stashId empty) -> "Open the stash locker" (kind phrasing)
    ///     stash exists                     -> "Stash Locker — 12/48" (title from the label preset
    ///                                         or the kind, count / capacity from the Core stash)
    ///     warehouse kind outside Dusk      -> "Warehouse closed — opens 18:00" (IsWarehouseOpenNow)
    ///   Interact() = CREATE + DEPOSIT:
    ///     1. when `stashId` is empty or not in the state (e.g. after New Game / a load without it)
    ///        -> GameManager.TryCreateStash(cityId, kind, out id); the new id is remembered in
    ///        `stashId`, LastResult / LastError carry the outcome, Created(id) is raised;
    ///     2. deposits city crate product units into the stash, up to the free capacity
    ///        (min(capacity - count, crate units of the product)) via GameManager.TryDepositStash;
    ///        Deposited(productId, units) on success. No crate units -> "Nothing in the crate to
    ///        stash."; stash full -> "Stash full — sell, move, or upgrade."; a stash that already
    ///        holds another product -> Core's "stash '<id>' holds '<product>'".
    ///   Withdraw(productId, count) (public, for a transfer panel / UI / tests) = the other half:
    ///     GameManager.TryWithdrawStash(stashId, productId, count) moves units back to the city
    ///     crate as plain bottles; productId empty = the stash's product; returns the CoreResult
    ///     and raises Withdrawn(productId, units). Withdraw is NOT bound to Interact (one prompt,
    ///     one verb) - a StashPanelUI can call it (hands-loop.md §1.4 suggested Take / Put panel).
    ///   Warehouse kind: prompt, Interact AND Withdraw are gated by GameManager.IsWarehouseOpenNow
    ///     (Dusk, 18:00–21:00 by default); refusal LastError = "The warehouse is open 18:00 to
    ///     21:00." (hands-loop §1.1: warehouse stash deposit / bulk draw in Dusk). Room / locker /
    ///     trunk kinds are not time-gated (Core Wave A has no schedule gate on stash verbs). The
    ///     schedule only limits the interactable, not TryCreateStash / TryDepositStash /
    ///     TryWithdrawStash themselves.
    ///
    /// Read-only: StashId, Stash (the live StashState or null), Kind, LastResult, LastError,
    /// LastDeposited (units moved by the last Interact deposit), LastWithdrawn (units moved by the
    /// last Withdraw). No WorldState field is written here; Core owns capacity, product lock,
    /// crate availability, the move and the events.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class StashContainerInteractable : MonoBehaviour, IInteractable
    {
        [Tooltip("StashState.id ('stash_<n>'). Empty (or not found in the current state, e.g. after New Game) = created on the first Interact via TryCreateStash(cityId, kind) and remembered here.")]
        [SerializeField] private string stashId = "";
        [Tooltip("City the stash sits in (deposit / withdraw move units between this city's crate and the stash). Empty = the player's current city.")]
        [SerializeField] private string cityId = "";
        [Tooltip("Stash kind used when the stash is created: locker (default), room, trunk or warehouse (StashKinds).")]
        [SerializeField] private string kind = StashKinds.Locker;
        [Tooltip("Product deposited by Interact. Empty = the stash's current product when it holds one, else the first catalog product with units in the city crate.")]
        [SerializeField] private string productId = "";
        [Tooltip("When a storage screen (Underlord.UI.ContainerScreenUI) exists in the scene, Interact() opens it on this stash's mirrored container instead of auto-depositing (the screen is the transfer UI: hotbar <-> stash container, quick-move, split). No screen in the scene = legacy deposit behaviour.")]
        [SerializeField] private bool openScreenOnInteract = true;

        /// <summary>Full type name of the storage screen (UL.Gameplay cannot reference UL.UI; duck-typed like WorldTicker's AwayDigestUI).</summary>
        private const string ContainerScreenTypeName = "Underlord.UI.ContainerScreenUI";
        /// <summary>Public instance method on ContainerScreenUI: bool OpenForContainer(string containerId).</summary>
        private const string ContainerScreenOpenMethod = "OpenForContainer";

        /// <summary>Raised when Interact created the stash: new stash id ("stash_&lt;n&gt;").</summary>
        public event Action<string> Created;

        /// <summary>Raised after a successful deposit: (productId, units).</summary>
        public event Action<string, int> Deposited;

        /// <summary>Raised after a successful Withdraw: (productId, units).</summary>
        public event Action<string, int> Withdrawn;

        /// <summary>CoreResult of the last Interact / Withdraw (default(CoreResult) before the first call).</summary>
        public CoreResult LastResult { get; private set; }

        /// <summary>Why the last Interact / Withdraw did nothing ("" after success).</summary>
        public string LastError { get; private set; } = "";

        /// <summary>Units deposited by the last Interact (0 before the first / on failure / reset by Withdraw).</summary>
        public int LastDeposited { get; private set; }

        /// <summary>Units withdrawn by the last Withdraw (0 before the first / on failure / reset by Interact).</summary>
        public int LastWithdrawn { get; private set; }

        /// <summary>Stash id ("stash_&lt;n&gt;"); "" until the first Interact creates it.</summary>
        public string StashId { get { return stashId; } }

        /// <summary>Serialized stash kind (StashKinds value; default locker).</summary>
        public string Kind { get { return kind; } }

        /// <summary>The live StashState in the current world state, or null (not created yet / unknown id / no game).</summary>
        public StashState Stash
        {
            get
            {
                GameManager manager = GameManager.Instance;
                if (manager == null || manager.State == null || manager.State.player == null) return null;
                TryRebindExistingStash(manager);
                if (string.IsNullOrEmpty(stashId)) return null;
                return manager.FindStash(stashId);
            }
        }

        private void OnEnable()
        {
            GameEvents.OnStateReplaced += HandleStateReplaced;
            GameManager manager = GameManager.Instance;
            if (manager != null) TryRebindExistingStash(manager);
        }

        private void OnDisable()
        {
            GameEvents.OnStateReplaced -= HandleStateReplaced;
        }

        private void HandleStateReplaced()
        {
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.State == null || manager.State.player == null) return;
            if (!string.IsNullOrEmpty(stashId) && manager.FindStash(stashId) == null)
            {
                stashId = "";
            }
            TryRebindExistingStash(manager);
        }

        public string GetPromptText()
        {
            if (MinigameDirector.IsActive) return "";
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.State == null || manager.State.player == null || manager.Config == null) return "";
            if (kind == StashKinds.Warehouse && !manager.IsWarehouseOpenNow)
            {
                return HandsPromptFormat.WarehouseClosed(manager.Config.warehouseOpenHour);
            }
            TryRebindExistingStash(manager);
            StashState stash = string.IsNullOrEmpty(stashId) ? null : manager.FindStash(stashId);
            if (stash == null)
            {
                return HandsPromptFormat.StashPrompt(kind, false, 0, 0);
            }
            return HandsPromptFormat.StashPrompt(kind, true, stash.count, stash.capacity);
        }

        public void Interact()
        {
            if (MinigameDirector.IsActive) return;
            LastDeposited = 0;

            GameManager manager = GameManager.Instance;
            if (manager == null || manager.State == null || manager.State.player == null)
            {
                LastError = "no active game";
                LastResult = CoreResult.Fail(LastError);
                return;
            }
            if (kind == StashKinds.Warehouse && !manager.IsWarehouseOpenNow)
            {
                int open = manager.Config != null ? manager.Config.warehouseOpenHour : 18;
                int close = manager.Config != null ? manager.Config.curfewHour : 21;
                LastError = HandsPromptFormat.WarehouseShut(open, close);
                LastResult = CoreResult.Fail(LastError);
                return;
            }

            StashState stash;
            if (!EnsureStash(manager, out stash)) return;

            // Additive Phase 1 hook: when a storage screen exists in the scene, open it on the
            // stash's mirrored container (wave D containerId) and let the screen handle transfers.
            // No screen (or a screen that cannot open the container) -> legacy deposit below.
            if (TryOpenContainerScreen(stash)) return;

            string product = ResolveDepositProduct(manager, stash);
            if (string.IsNullOrEmpty(product))
            {
                LastError = HandsPromptFormat.StashNothingToDeposit;
                LastResult = CoreResult.Fail(LastError);
                return;
            }
            if (!string.IsNullOrEmpty(stash.productId) && stash.productId != product)
            {
                LastError = HandsPromptFormat.StashHolds(stash.id, stash.productId);
                LastResult = CoreResult.Fail(LastError);
                return;
            }
            int free = stash.capacity - stash.count;
            if (free <= 0)
            {
                LastError = HandsPromptFormat.StashFull;
                LastResult = CoreResult.Fail(LastError);
                return;
            }
            int available = CrateUnits(manager, stash.cityId, product);
            if (available <= 0)
            {
                LastError = HandsPromptFormat.StashNothingToDeposit;
                LastResult = CoreResult.Fail(LastError);
                return;
            }

            int count = Math.Min(free, available);
            CoreResult result = manager.TryDepositStash(stash.id, product, count);
            LastResult = result;
            if (!result.success)
            {
                LastError = string.IsNullOrEmpty(result.error) ? "could not deposit" : result.error;
                return;
            }

            LastError = "";
            LastDeposited = count;
            LastWithdrawn = 0;
            Action<string, int> handler = Deposited;
            if (handler != null) handler(product, count);
        }

        /// <summary>
        /// Takes <paramref name="count"/> units of <paramref name="productId"/> out of the stash back
        /// into the stash city's crate (plain bottles, Core's standard quality). Empty productId =
        /// the stash's current product. Returns the CoreResult; updates LastResult / LastError /
        /// LastWithdrawn and raises Withdrawn(productId, units) on success. Not bound to Interact.
        /// </summary>
        public CoreResult Withdraw(string productId, int count)
        {
            LastWithdrawn = 0;
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.State == null || manager.State.player == null)
            {
                LastError = "no active game";
                LastResult = CoreResult.Fail(LastError);
                return LastResult;
            }
            if (kind == StashKinds.Warehouse && !manager.IsWarehouseOpenNow)
            {
                int open = manager.Config != null ? manager.Config.warehouseOpenHour : 18;
                int close = manager.Config != null ? manager.Config.curfewHour : 21;
                LastError = HandsPromptFormat.WarehouseShut(open, close);
                LastResult = CoreResult.Fail(LastError);
                return LastResult;
            }
            StashState stash = string.IsNullOrEmpty(stashId) ? null : manager.FindStash(stashId);
            if (stash == null)
            {
                LastError = "no stash yet";
                LastResult = CoreResult.Fail(LastError);
                return LastResult;
            }
            string product = !string.IsNullOrEmpty(productId) ? productId : (stash.productId ?? "");
            if (string.IsNullOrEmpty(product))
            {
                LastError = HandsPromptFormat.StashEmpty;
                LastResult = CoreResult.Fail(LastError);
                return LastResult;
            }
            if (count <= 0)
            {
                LastError = "count must be at least 1";
                LastResult = CoreResult.Fail(LastError);
                return LastResult;
            }

            CoreResult result = manager.TryWithdrawStash(stash.id, product, count);
            LastResult = result;
            if (!result.success)
            {
                LastError = string.IsNullOrEmpty(result.error) ? "could not withdraw" : result.error;
                return result;
            }

            LastError = "";
            LastDeposited = 0;
            LastWithdrawn = count;
            Action<string, int> handler = Withdrawn;
            if (handler != null) handler(product, count);
            return result;
        }

        // ------------------------------------------------------------------ internals

        /// <summary>
        /// Opens the scene's storage screen (Underlord.UI.ContainerScreenUI) on the stash's mirrored
        /// ContainerState through reflection (UL.Gameplay cannot reference UL.UI): scans
        /// FindObjectsByType&lt;MonoBehaviour&gt; for the full type name and invokes
        /// bool OpenForContainer(string containerId). Returns true when the screen opened (Interact
        /// then stops; the screen is the transfer UI), false to fall through to the legacy deposit.
        /// </summary>
        private bool TryOpenContainerScreen(StashState stash)
        {
            if (!openScreenOnInteract || stash == null || string.IsNullOrEmpty(stash.containerId)) return false;
            MonoBehaviour[] all;
            try { all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include); }
            catch (Exception) { return false; }
            if (all == null) return false;
            for (int i = 0; i < all.Length; i++)
            {
                MonoBehaviour mb = all[i];
                if (mb == null || mb.GetType().FullName != ContainerScreenTypeName) continue;
                MethodInfo open;
                try
                {
                    open = mb.GetType().GetMethod(ContainerScreenOpenMethod, BindingFlags.Instance | BindingFlags.Public,
                        null, new Type[] { typeof(string) }, null);
                }
                catch (Exception) { open = null; }
                if (open == null) continue;
                object result;
                try { result = open.Invoke(mb, new object[] { stash.containerId }); }
                catch (Exception) { continue; }
                if (result is bool && (bool)result) return true;
            }
            return false;
        }

        /// <summary>
        /// Rebinds this scene interactable to an already-saved StashState (matching city + kind)
        /// after loading a save or reloading the scene, so stored items are never orphaned.
        /// </summary>
        private void TryRebindExistingStash(GameManager manager)
        {
            if (manager == null || manager.State == null || manager.State.player == null) return;
            if (!string.IsNullOrEmpty(stashId) && manager.FindStash(stashId) != null) return;

            List<StashState> list = manager.State.player.stashes;
            if (list == null || list.Count == 0) return;

            string targetCity = ResolveCity(manager);
            StashContainerInteractable[] others = null;
            try { others = FindObjectsByType<StashContainerInteractable>(FindObjectsInactive.Include); }
            catch (Exception) { others = null; }

            for (int i = 0; i < list.Count; i++)
            {
                StashState candidate = list[i];
                if (candidate == null || string.IsNullOrEmpty(candidate.id)) continue;
                if (!string.Equals(candidate.kind, kind, StringComparison.Ordinal)) continue;
                if (!string.IsNullOrEmpty(targetCity) && !string.Equals(candidate.cityId, targetCity, StringComparison.Ordinal)) continue;

                bool claimedByOther = false;
                if (others != null)
                {
                    for (int j = 0; j < others.Length; j++)
                    {
                        StashContainerInteractable other = others[j];
                        if (other != null && other != this && string.Equals(other.stashId, candidate.id, StringComparison.Ordinal))
                        {
                            claimedByOther = true;
                            break;
                        }
                    }
                }
                if (claimedByOther) continue;

                stashId = candidate.id;
                return;
            }
        }

        /// <summary>Finds the serialized stash (or rebinds an existing saved stash) or creates it in ResolveCity.</summary>
        private bool EnsureStash(GameManager manager, out StashState stash)
        {
            TryRebindExistingStash(manager);
            stash = string.IsNullOrEmpty(stashId) ? null : manager.FindStash(stashId);
            if (stash != null) return true;

            string newId;
            CoreResult created = manager.TryCreateStash(ResolveCity(manager), kind, out newId);
            LastResult = created;
            if (!created.success)
            {
                LastError = string.IsNullOrEmpty(created.error) ? "could not create stash" : created.error;
                return false;
            }
            stashId = newId;
            LastError = "";
            stash = manager.FindStash(newId);
            Action<string> handler = Created;
            if (handler != null) handler(newId);
            if (stash == null)
            {
                LastError = "stash '" + newId + "' was not found after creation";
                LastResult = CoreResult.Fail(LastError);
                return false;
            }
            return true;
        }

        /// <summary>Serialized productId, else the stash's product, else the first catalog product with units in the stash city's crate.</summary>
        private string ResolveDepositProduct(GameManager manager, StashState stash)
        {
            if (!string.IsNullOrEmpty(productId)) return productId;
            if (!string.IsNullOrEmpty(stash.productId)) return stash.productId;
            if (manager.Catalog == null || manager.Catalog.products == null) return "";
            List<ProductData> products = manager.Catalog.products;
            for (int i = 0; i < products.Count; i++)
            {
                ProductData product = products[i];
                if (product == null || string.IsNullOrEmpty(product.id)) continue;
                if (CrateUnits(manager, stash.cityId, product.id) > 0) return product.id;
            }
            return "";
        }

        private static int CrateUnits(GameManager manager, string cityId, string productId)
        {
            if (manager == null || manager.State == null || string.IsNullOrEmpty(productId)) return 0;
            CityState city = manager.State.FindCity(cityId);
            if (city == null || city.crate == null) return 0;
            return StashRules.UnitsOf(city.crate, productId);
        }

        private string ResolveCity(GameManager manager)
        {
            if (!string.IsNullOrEmpty(cityId)) return cityId;
            if (manager == null || manager.State == null || manager.State.player == null) return "";
            return manager.State.player.currentCityId ?? "";
        }
    }
}
