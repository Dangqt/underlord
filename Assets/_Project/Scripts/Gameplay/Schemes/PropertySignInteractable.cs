using System;
using System.Globalization;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// For-sale property sign (Level 3/4 scheme fronts: pack shop, vape kiosk, card room,
    /// protection office, VIP lounge...). Put it on a "PropertySign_&lt;siteId&gt;" object with a
    /// collider on the Interactable layer near the site.
    ///
    /// Prompt (GetPromptText()):
    ///   site owned by the player        -> "&lt;name&gt; — yours"        (Interact is a no-op, LastError "")
    ///   site owned by someone else      -> "Buy &lt;name&gt; — $&lt;ask&gt; dirty"
    ///   site not in the world / no game -> ""                         (Interact sets LastError)
    ///   any minigame active             -> ""
    ///
    /// Interact(): GameManager.TryBuyBusiness(siteId) (dirty-cash only; Core validates ownership,
    /// price and business kind). On success Purchased(siteId) is raised and the prompt flips to
    /// "&lt;name&gt; — yours"; on failure LastError = Core's result.error (e.g. "insufficient dirty
    /// cash: need $220, have $40", "unknown business kind '...' for site '...'") and nothing
    /// changes. The price shown is the price charged: the catalog BusinessData.askPrice for the
    /// site's kind when it is &gt; 0 (the same price the one-argument TryBuyBusiness charges), else
    /// the serialized askPrice through TryBuyBusiness(siteId, askPrice) (0 = free).
    ///
    /// Serialized: `siteId` (e.g. "ashford_pack_shop"), `displayName` (prompt name; empty = the
    /// catalog BusinessData.displayName for the site's kind, else the site id), `askPrice`
    /// (fallback price, dirty cash; used only when the catalog has no askPrice for the kind).
    /// Read-only: SiteId, SiteName, AskPrice, IsOwned, CanAfford (dirty cash covers the price),
    /// LastError. No WorldState writes; the purchase goes through GameManager only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PropertySignInteractable : MonoBehaviour, IInteractable
    {
        [Tooltip("BusinessSiteData.siteId in the world state (e.g. ashford_pack_shop, redmesa_card_room).")]
        [SerializeField] private string siteId = "";

        [Tooltip("Name shown in the prompts. Empty = the catalog BusinessData.displayName for the site's business kind, else the site id.")]
        [SerializeField] private string displayName = "";

        [Tooltip("Fallback asking price in dirty cash, used only when the catalog has no askPrice (> 0) for the site's business kind. 0 or less = catalog price only.")]
        [SerializeField] private int askPrice = 0;

        /// <summary>Raised after a successful purchase, with the site id.</summary>
        public event Action<string> Purchased;

        /// <summary>Why the last Interact did nothing ("" after a purchase or an "already yours" no-op).</summary>
        public string LastError { get; private set; } = "";

        /// <summary>Serialized site id.</summary>
        public string SiteId { get { return siteId; } }

        /// <summary>Resolved prompt name (serialized displayName, else catalog business name, else the site id).</summary>
        public string SiteName
        {
            get { SignInfo info = Resolve(); return info.name; }
        }

        /// <summary>Asking price in dirty cash that Interact will charge (0 when unknown / free).</summary>
        public int AskPrice
        {
            get { SignInfo info = Resolve(); return info.price; }
        }

        /// <summary>True when the site exists in the world state and the player owns it.</summary>
        public bool IsOwned
        {
            get { SignInfo info = Resolve(); return info.business != null && info.business.owner == OwnerIds.Player; }
        }

        /// <summary>True when the site is for sale and the player's dirty cash covers <see cref="AskPrice"/>.</summary>
        public bool CanAfford
        {
            get
            {
                SignInfo info = Resolve();
                if (info.gm == null || info.business == null || info.business.owner == OwnerIds.Player) return false;
                return info.gm.State.player.dirtyCash >= info.price;
            }
        }

        /// <summary>Prompt for the HUD (see the class summary for the forms); "" when unknown or busy.</summary>
        public string GetPromptText()
        {
            if (MinigameDirector.IsActive) return "";
            SignInfo info = Resolve();
            if (info.gm == null || info.business == null) return "";
            if (info.business.owner == OwnerIds.Player) return info.name + " — yours";
            return "Buy " + info.name + " — $" + info.price.ToString(CultureInfo.InvariantCulture) + " dirty";
        }

        /// <summary>Buys the site through GameManager.TryBuyBusiness (dirty cash only).</summary>
        public void Interact()
        {
            if (MinigameDirector.IsActive) return;
            SignInfo info = Resolve();
            if (info.gm == null)
            {
                LastError = "no active game";
                return;
            }
            if (info.business == null)
            {
                LastError = "unknown site: '" + (siteId ?? "") + "'";
                return;
            }
            if (info.business.owner == OwnerIds.Player)
            {
                LastError = "";
                return;
            }

            // The one-argument Core call charges the catalog askPrice; use the priced overload only
            // when the catalog has no price and the sign's serialized fallback supplies one.
            bool catalogPrice = info.definition != null && info.definition.askPrice > 0;
            CoreResult result = catalogPrice
                ? info.gm.TryBuyBusiness(siteId)
                : info.gm.TryBuyBusiness(siteId, info.price);
            if (!result.success)
            {
                LastError = string.IsNullOrEmpty(result.error) ? "could not buy site" : result.error;
                return;
            }

            LastError = "";
            Action<string> handler = Purchased;
            if (handler != null) handler(siteId);
        }

        // ------------------------------------------------------------------ internals

        private struct SignInfo
        {
            public GameManager gm;
            public BusinessState business;
            public BusinessData definition;
            public string name;
            public int price;
        }

        private SignInfo Resolve()
        {
            SignInfo info = new SignInfo();
            info.name = !string.IsNullOrEmpty(displayName) ? displayName : (siteId ?? "");
            info.price = askPrice > 0 ? askPrice : 0;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Catalog == null) return info;
            info.gm = gm;
            info.business = gm.State.FindBusiness(siteId, out _);
            if (info.business != null)
            {
                info.definition = gm.Catalog.FindBusinessByKind(info.business.kind);
                if (info.definition != null && !string.IsNullOrEmpty(info.definition.displayName)) info.name = info.definition.displayName;
            }
            if (!string.IsNullOrEmpty(displayName)) info.name = displayName;
            if (info.definition != null && info.definition.askPrice > 0) info.price = info.definition.askPrice;
            return info;
        }
    }
}
