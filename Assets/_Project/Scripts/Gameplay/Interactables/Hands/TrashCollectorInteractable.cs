using System;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Wave A hands-loop trash collector (hands-loop.md §1.4). Put it on the `Hands_TrashCollector`
    /// prop with a BoxCollider on the Interactable layer and a WorldTitleTag
    /// (WorldLabelPresets.Hands("trash_collector"): "Trash Collector" / "Bag it · recycle it · get paid").
    ///
    /// Serialized `siteId` (one producing site: BusinessState.siteId, e.g. a grow room / chop shop;
    /// non-empty = site mode -> GameManager.TryCollectTrashSite(siteId)) or, when `siteId` is empty,
    /// `cityId` for city-wide mode (empty = the player's current city -> GameManager.TryCollectTrash).
    /// Optional `title` overrides the status-line name (default "Trash Collector") and
    /// `promptOverride` replaces the positive prompt copy.
    ///
    /// Preview (read-only, mirrors Core's eligibility: only player-owned sites with waste > 0):
    ///   WasteBags      sum of waste bags at the site / across the city
    ///   PreviewPayout  WasteBags * BalanceConfig.trashCashPerBag (the nominal payout; the actual
    ///                  paid cash may be lower when dirty cash is at its cap - Core caps AddDirtyCash)
    ///   StatusLine     "Trash Collector — 6 bags · $24" / "Trash Collector — yard clean"
    ///
    /// Prompt (GetPromptText(), "" without an active game or while a minigame runs):
    ///   waste > 0  -> "Recycle the trash" (or promptOverride)
    ///   waste == 0 -> "Nothing to collect — yard clean."
    ///
    /// Interact() -> GameManager.TryCollectTrashSite(siteId) / TryCollectTrash(city). Core pays
    /// waste * trashCashPerBag dirty cash, resets the site's waste to 0 and care to careMax and
    /// logs one trash_collected event per site. Outcome: LastResult (Ok once bags were taken,
    /// Fail("nothing to collect") on an empty yard / without a game), LastError ("" on success,
    /// the empty-yard line or "no active game"), LastCash (dirty dollars actually added, 0 at the
    /// dirty cap or when trashCashPerBag is 0), LastWaste (bags taken, read before the call);
    /// Collected(cash, waste) is raised on every collection (cash can be 0). Nothing is written
    /// to WorldState here and no payout is computed locally: Core owns the payment, the reset,
    /// the care recompute and the event.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class TrashCollectorInteractable : MonoBehaviour, IInteractable
    {
        [Tooltip("BusinessState.siteId of one producing site (grow room / chop shop). Non-empty = site mode (TryCollectTrashSite).")]
        [SerializeField] private string siteId = "";
        [Tooltip("City for city-wide mode (siteId empty): every player-owned site with waste in that city (TryCollectTrash). Empty = the player's current city.")]
        [SerializeField] private string cityId = "";
        [Tooltip("Optional status-line title (empty = 'Trash Collector', WorldLabelPresets.TrashCollectorTitle).")]
        [SerializeField] private string title = "";
        [Tooltip("Optional copy-table prompt override for the positive prompt (empty = 'Recycle the trash').")]
        [SerializeField] private string promptOverride = "";

        /// <summary>Raised after Core collected the trash: (dirtyCashAdded, wasteBagsTaken).</summary>
        public event Action<int, int> Collected;

        /// <summary>Ok once Core took the bags (LastCash / LastWaste set); Fail("nothing to collect") on an empty yard or without a game.</summary>
        public CoreResult LastResult { get; private set; }

        /// <summary>Why the last Interact took nothing ("" after a collection; the empty-yard line or "no active game" otherwise).</summary>
        public string LastError { get; private set; } = "";

        /// <summary>Dirty dollars actually added by the last collection (0 before the first / when the dirty cap swallowed it).</summary>
        public int LastCash { get; private set; }

        /// <summary>Waste bags taken by the last collection, read before Core cleared them (0 before the first).</summary>
        public int LastWaste { get; private set; }

        /// <summary>Serialized site id ("" = city-wide mode).</summary>
        public string SiteId { get { return siteId; } }

        /// <summary>Serialized city id for city-wide mode ("" = current city).</summary>
        public string CityId { get { return cityId; } }

        /// <summary>Status-line title: serialized `title`, else "Trash Collector".</summary>
        public string Title { get { return string.IsNullOrEmpty(title) ? HandsPromptFormat.TrashTitle : title; } }

        /// <summary>Waste bags Core would collect right now (player-owned sites with waste > 0 at the site / across the city).</summary>
        public int WasteBags
        {
            get
            {
                string error;
                return PreviewBags(GameManager.Instance, out error);
            }
        }

        /// <summary>Nominal payout of <see cref="WasteBags"/>: bags * BalanceConfig.trashCashPerBag (capped only when Core pays).</summary>
        public int PreviewPayout
        {
            get
            {
                GameManager manager = GameManager.Instance;
                if (manager == null || manager.State == null || manager.State.player == null || manager.Config == null) return 0;
                int perBag = manager.Config.trashCashPerBag;
                if (perBag < 0) perBag = 0;
                string error;
                return PreviewBags(manager, out error) * perBag;
            }
        }

        /// <summary>"Trash Collector — 6 bags · $24" / "Trash Collector — yard clean".</summary>
        public string StatusLine { get { return HandsPromptFormat.TrashPreview(Title, WasteBags, PreviewPayout); } }

        public string GetPromptText()
        {
            if (MinigameDirector.IsActive) return "";
            string error;
            int bags = PreviewBags(GameManager.Instance, out error);
            if (error.Length > 0) return ""; // no active game
            if (bags <= 0) return HandsPromptFormat.TrashEmpty;
            return string.IsNullOrEmpty(promptOverride) ? HandsPromptFormat.TrashCollectPrompt : promptOverride;
        }

        public void Interact()
        {
            if (MinigameDirector.IsActive) return;
            LastCash = 0;
            LastWaste = 0;

            GameManager manager = GameManager.Instance;
            string error;
            int bags = PreviewBags(manager, out error);
            if (error.Length > 0)
            {
                LastError = "no active game";
                LastResult = CoreResult.Fail(LastError);
                return;
            }
            if (bags <= 0)
            {
                LastError = HandsPromptFormat.TrashEmpty;
                LastResult = CoreResult.Fail("nothing to collect");
                return;
            }

            int cash = !string.IsNullOrEmpty(siteId)
                ? manager.TryCollectTrashSite(siteId)
                : manager.TryCollectTrash(ResolveCity(manager));

            LastCash = cash;
            LastWaste = bags;
            LastError = "";
            LastResult = CoreResult.Ok();
            Action<int, int> handler = Collected;
            if (handler != null) handler(cash, bags);
        }

        // ------------------------------------------------------------------ read-only preview

        /// <summary>
        /// Bags Core would collect right now: site mode = the site's waste when the player owns it;
        /// city-wide = sum over player-owned sites in the city. error = "no active game" without one.
        /// </summary>
        private int PreviewBags(GameManager manager, out string error)
        {
            error = "";
            if (manager == null || manager.State == null || manager.State.player == null || manager.Config == null)
            {
                error = "no active game";
                return 0;
            }
            if (!string.IsNullOrEmpty(siteId))
            {
                BusinessState business = manager.State.FindBusiness(siteId, out _);
                if (business == null || business.owner != OwnerIds.Player) return 0;
                return business.waste > 0 ? business.waste : 0;
            }
            CityState city = manager.State.FindCity(ResolveCity(manager));
            if (city == null || city.businesses == null) return 0;
            int bags = 0;
            for (int i = 0; i < city.businesses.Count; i++)
            {
                BusinessState business = city.businesses[i];
                if (business == null || business.owner != OwnerIds.Player || business.waste <= 0) continue;
                bags += business.waste;
            }
            return bags;
        }

        private string ResolveCity(GameManager manager)
        {
            if (!string.IsNullOrEmpty(cityId)) return cityId;
            if (manager == null || manager.State == null || manager.State.player == null) return "";
            return manager.State.player.currentCityId ?? "";
        }
    }
}
