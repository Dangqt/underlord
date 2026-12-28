using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Hardware Store counter (anchor `Hardware_Counter`; put it on `Hardware_Counter_Prop` /
    /// `Hardware_Counter_Top` with the collider on the Interactable layer). It sells the base
    /// bottle and the drink ingredients, one press per item, in a fixed rotation:
    ///
    ///   offers = [ base bottle (when offerBaseBottle) ] + [ ingredients in rotation order ]
    ///
    ///   - base bottle: ProductData.baseCost / displayName (serialized productId; empty = the
    ///     first product in WorldCatalog.products), plain bottle at `quality` (1.0).
    ///   - ingredients: serialized `ingredientIds` in order; empty = every ingredient in
    ///     WorldCatalog.ingredients in catalog order. Unknown ids are skipped.
    ///
    /// The rotation starts at the base bottle (as before the ingredient stock existed), then
    /// walks the ingredients and wraps back to the base. Every Interact() buys exactly the item
    /// the prompt names ("Buy &lt;name&gt; — $&lt;cost&gt;"). A successful purchase advances the
    /// rotation. A failed press buys nothing: "not enough cash" and "bottle capacity reached"
    /// leave the same offer in front; an ingredient already at its Core stock cap
    /// (BalanceConfig.ingredientCapPerKind) reports "ingredient cap reached (N) for 'id'" and is
    /// skipped so it never dead-ends the rotation. All prices come from catalog data
    /// (ProductData.baseCost / IngredientData.cost; a cost of 0 is free and still works) - never
    /// from a hardcoded dollar amount.
    ///
    /// Interact() is atomic, in this order:
    ///   1. resolve the catalog offer (product / ingredient, id, cost);
    ///   2. capacity pre-checks, nothing charged yet:
    ///        base bottle -> BottleCount >= BottleCapacity -> "bottle capacity reached (N)";
    ///        ingredient  -> ingredientCapPerKind &gt; 0 and GetIngredientCount(id) >= cap
    ///                       -> "ingredient cap reached (N) for 'id'" (Core's own message);
    ///   3. pay with GameManager.TrySpend(cost) (dirty cash first, then clean);
    ///   4. GameManager.AddBottle(productId, quality) / GameManager.AddIngredient(id, 1);
    ///      if Core still refuses (defensive), the exact dirty/clean split TrySpend took is
    ///      refunded and LastError carries Core's message.
    ///
    /// Opening hours (Wave A, hands-loop.md §1.1): the counter only sells while the shops are
    /// open (GameManager.IsShopOpenNow = ScheduleRules.IsShopOpen, Day 08:00-17:59 by default;
    /// the hours come from BalanceConfig.shopsOpenHour / shopsCloseHour):
    ///   closed  -> GetPromptText() = "Shop closed — opens 08:00" (HandsPromptFormat.ShopClosed),
    ///              Interact() buys nothing and sets LastError = "Shops are shut — open 08:00 to
    ///              18:00." (HandsPromptFormat.ShopShut); the offer rotation / cursor is untouched.
    ///   open    -> the prompt and Interact() behave exactly as before.
    /// NOT gated here (follow-ups): SalePoint customers / SaleCounterInteractable, the mix station
    /// and the other counter-type interactables (property signs, civic desks, lab bench, market
    /// board, convoy board) are not phase-checked by this component.
    ///
    /// Read-only state: NextOfferLabel ("&lt;name&gt; — $&lt;cost&gt;" of the next press, "" when
    /// nothing is sellable), NextOfferId, LastError, LastPricePaid, PurchasesCompleted.
    /// No WorldState field is written here - only GameManager methods are called.
    /// </summary>
    public sealed class ShopCounterInteractable : MonoBehaviour, IInteractable
    {
        private struct Offer
        {
            public bool isIngredient;
            public string id;
            public string label;
            public int cost;
        }

        [Header("Base bottle")]
        [Tooltip("ProductData id of the base bottle. Empty = the first product in WorldCatalog.products (no hardcoded id in code).")]
        [SerializeField] private string productId = "";

        [Tooltip("Shake quality of the plain base bottle (1.0 = standard pour; one of BalanceConfig shakeQualityLow/Standard/High).")]
        [SerializeField] private float quality = 1.0f;

        [Tooltip("Offer the base bottle first in the rotation. Off = this counter sells ingredients only.")]
        [SerializeField] private bool offerBaseBottle = true;

        [Header("Ingredients (sold in rotation after the base bottle)")]
        [Tooltip("Ingredient ids sold in order. Empty = every ingredient in WorldCatalog.ingredients in catalog order. Unknown ids are skipped.")]
        [SerializeField] private List<string> ingredientIds = new List<string>();

        private readonly List<Offer> _offers = new List<Offer>();
        private readonly List<string> _resolvedIngredients = new List<string>();
        private int _offerCursor;

        /// <summary>"&lt;name&gt; — $&lt;cost&gt;" of the item the next Interact() buys; "" when nothing is sellable / no game.</summary>
        public string NextOfferLabel
        {
            get
            {
                Offer offer;
                if (!TryPeekOffer(out offer)) return "";
                return offer.label;
            }
        }

        /// <summary>Product id or ingredient id of the item the next Interact() buys; "" when none.</summary>
        public string NextOfferId
        {
            get
            {
                Offer offer;
                if (!TryPeekOffer(out offer)) return "";
                return offer.id;
            }
        }

        /// <summary>Why the last Interact did nothing ("" after a successful purchase).</summary>
        public string LastError { get; private set; } = "";

        /// <summary>Successful purchases (bottles + ingredients) since load.</summary>
        public int PurchasesCompleted { get; private set; }

        /// <summary>Dollar amount charged by the last successful purchase.</summary>
        public int LastPricePaid { get; private set; }

        public string GetPromptText()
        {
            GameManager manager = GameManager.Instance;
            if (manager != null && manager.State != null && manager.State.player != null && manager.Config != null && !manager.IsShopOpenNow)
            {
                return HandsPromptFormat.ShopClosed(manager.Config.shopsOpenHour);
            }
            Offer offer;
            if (!TryPeekOffer(out offer)) return "";
            return "Buy " + offer.label;
        }

        public void Interact()
        {
            GameManager manager = GameManager.Instance;
            string error;
            if (!TryBuildOffers(manager, out error))
            {
                LastError = string.IsNullOrEmpty(error) ? "no active game" : error;
                return;
            }
            if (!manager.IsShopOpenNow)
            {
                // Shut (Morning before shopsOpenHour, Dusk/Curfew, or the clock-locked night): nothing
                // is bought and the offer rotation / cursor stays where it was.
                LastError = HandsPromptFormat.ShopShut(manager.Config.shopsOpenHour, manager.Config.shopsCloseHour);
                return;
            }

            int index = _offerCursor % _offers.Count;
            Offer offer = _offers[index];
            bool skipOffer;
            if (!TryBuy(manager, offer, out skipOffer))
            {
                // A saturated ingredient is skipped after reporting the cap error so it never
                // dead-ends the rotation; other failures keep the same offer in front.
                if (skipOffer) _offerCursor = (index + 1) % _offers.Count;
                return;
            }

            LastError = "";
            LastPricePaid = offer.cost;
            PurchasesCompleted++;
            _offerCursor = (index + 1) % _offers.Count;
        }

        // ------------------------------------------------------------------ offers

        private bool TryPeekOffer(out Offer offer)
        {
            offer = default(Offer);
            GameManager manager = GameManager.Instance;
            string error;
            if (!TryBuildOffers(manager, out error)) return false;
            offer = _offers[_offerCursor % _offers.Count];
            return true;
        }

        private bool TryBuildOffers(GameManager manager, out string error)
        {
            _offers.Clear();
            error = "";
            if (manager == null || manager.State == null || manager.State.player == null || manager.Catalog == null || manager.Config == null)
            {
                error = "no active game";
                return false;
            }

            if (offerBaseBottle)
            {
                ProductData product = ResolveBaseProduct(manager, out error);
                if (product == null)
                {
                    if (string.IsNullOrEmpty(error)) error = "no product in catalog";
                    return false;
                }
                int cost = product.baseCost < 0 ? 0 : product.baseCost;
                _offers.Add(new Offer
                {
                    isIngredient = false,
                    id = product.id,
                    label = BaseName(product) + " — $" + cost.ToString(CultureInfo.InvariantCulture),
                    cost = cost
                });
            }

            ResolveIngredientIds(manager.Catalog, _resolvedIngredients);
            for (int i = 0; i < _resolvedIngredients.Count; i++)
            {
                IngredientData ingredient = manager.Catalog.FindIngredient(_resolvedIngredients[i]);
                if (ingredient == null) continue;
                int cost = ingredient.cost < 0 ? 0 : ingredient.cost;
                _offers.Add(new Offer
                {
                    isIngredient = true,
                    id = ingredient.id,
                    label = IngredientName(ingredient) + " — $" + cost.ToString(CultureInfo.InvariantCulture),
                    cost = cost
                });
            }

            if (_offers.Count == 0)
            {
                error = "nothing for sale";
                return false;
            }
            return true;
        }

        private ProductData ResolveBaseProduct(GameManager manager, out string error)
        {
            error = "";
            if (!string.IsNullOrEmpty(productId))
            {
                ProductData found = manager.Catalog.FindProduct(productId);
                if (found == null) error = "unknown product: '" + productId + "'";
                return found;
            }
            if (manager.Catalog.products != null)
            {
                for (int i = 0; i < manager.Catalog.products.Count; i++)
                {
                    ProductData product = manager.Catalog.products[i];
                    if (product != null && !string.IsNullOrEmpty(product.id)) return product;
                }
            }
            error = "no product in catalog";
            return null;
        }

        private void ResolveIngredientIds(WorldCatalog catalog, List<string> result)
        {
            result.Clear();
            if (ingredientIds != null && ingredientIds.Count > 0)
            {
                for (int i = 0; i < ingredientIds.Count; i++)
                {
                    string id = ingredientIds[i];
                    if (!string.IsNullOrEmpty(id) && catalog.FindIngredient(id) != null && !result.Contains(id)) result.Add(id);
                }
                return;
            }
            if (catalog.ingredients == null) return;
            for (int i = 0; i < catalog.ingredients.Count; i++)
            {
                IngredientData ingredient = catalog.ingredients[i];
                if (ingredient != null && !string.IsNullOrEmpty(ingredient.id) && !result.Contains(ingredient.id)) result.Add(ingredient.id);
            }
        }

        // ------------------------------------------------------------------ purchase

        private bool TryBuy(GameManager manager, Offer offer, out bool skipOffer)
        {
            if (offer.isIngredient) return TryBuyIngredient(manager, offer, out skipOffer);
            return TryBuyBase(manager, offer, out skipOffer);
        }

        private bool TryBuyBase(GameManager manager, Offer offer, out bool skipOffer)
        {
            skipOffer = false;
            BalanceConfig cfg = manager.Config;
            int qualityPercent;
            if (!MixCalculator.TryQualityPercent(quality, cfg, out qualityPercent))
            {
                LastError = "shake quality " + quality.ToString("0.###", CultureInfo.InvariantCulture) + " is not one of the allowed values";
                return false;
            }

            int capacity = manager.BottleCapacity;
            if (manager.BottleCount >= capacity)
            {
                LastError = "bottle capacity reached (" + capacity.ToString(CultureInfo.InvariantCulture) + ")";
                return false;
            }

            int dirtyBefore = manager.State.player.dirtyCash;
            int cleanBefore = manager.State.player.cleanCash;
            if (!manager.TrySpend(offer.cost))
            {
                LastError = NotEnoughCash(offer.cost, dirtyBefore, cleanBefore);
                return false;
            }

            CoreResult added = manager.AddBottle(offer.id, quality);
            if (!added.success)
            {
                RefundSplit(manager, dirtyBefore, cleanBefore);
                LastError = added.error;
                return false;
            }
            return true;
        }

        private bool TryBuyIngredient(GameManager manager, Offer offer, out bool skipOffer)
        {
            skipOffer = false;
            int cap = manager.IngredientCapacityPerKind;
            if (cap > 0 && manager.GetIngredientCount(offer.id) >= cap)
            {
                // Same wording as Core's TryAddIngredient refusal, checked BEFORE paying.
                // The offer is skipped afterwards so a saturated ingredient never blocks the rotation.
                LastError = "ingredient cap reached (" + cap.ToString(CultureInfo.InvariantCulture) + ") for '" + offer.id + "'";
                skipOffer = true;
                return false;
            }

            int dirtyBefore = manager.State.player.dirtyCash;
            int cleanBefore = manager.State.player.cleanCash;
            if (!manager.TrySpend(offer.cost))
            {
                LastError = NotEnoughCash(offer.cost, dirtyBefore, cleanBefore);
                return false;
            }

            CoreResult added = manager.AddIngredient(offer.id, 1);
            if (!added.success)
            {
                RefundSplit(manager, dirtyBefore, cleanBefore);
                LastError = added.error;
                return false;
            }
            return true;
        }

        private static void RefundSplit(GameManager manager, int dirtyBefore, int cleanBefore)
        {
            int paidDirty = dirtyBefore - manager.State.player.dirtyCash;
            int paidClean = cleanBefore - manager.State.player.cleanCash;
            if (paidDirty > 0) manager.AddDirtyCash(paidDirty);
            if (paidClean > 0) manager.AddCleanCash(paidClean);
        }

        private static string NotEnoughCash(int cost, int dirtyBefore, int cleanBefore)
        {
            return "not enough cash (need $" + cost.ToString(CultureInfo.InvariantCulture)
                + ", have $" + ((long)dirtyBefore + cleanBefore).ToString(CultureInfo.InvariantCulture) + ")";
        }

        private static string BaseName(ProductData product)
        {
            return string.IsNullOrEmpty(product.displayName) ? product.id : product.displayName;
        }

        private static string IngredientName(IngredientData ingredient)
        {
            return string.IsNullOrEmpty(ingredient.displayName) ? ingredient.id : ingredient.displayName;
        }
    }
}
