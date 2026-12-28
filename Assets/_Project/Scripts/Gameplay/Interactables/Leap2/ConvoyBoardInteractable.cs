using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Leap 2 (L6/L7) convoy board: dispatches a basic convoy from one city's back-room crate to
    /// another city (ConvoyRules / PlayerProgress.convoys) through Core. Put it on a board proxy
    /// (BoxCollider on the Interactable layer + optional WorldTitleTag).
    ///
    /// Serialized: `fromCityId` (empty = the player's current city), `toCityId` (empty = the
    /// first neighbouring city of `fromCityId` in CityData.neighbors), `productId` (empty = the
    /// first product in WorldCatalog.products that has units in the source city's crate, else
    /// the first catalog product) and `units` (per dispatch, default 4).
    ///
    /// Prompt (GetPromptText(), "" without an active game / config, with no resolvable source,
    /// destination neighbour or product, or while a minigame is running):
    ///   route exists (ConvoyRules.TravelTicks > 0) -> "Dispatch 4 Herb to Red Mesa — ETA 2h"
    ///   (product = ProductData.displayName, city = CityData.displayName, hours = ticks /
    ///   BalanceConfig.ticksPerHour rounded up)
    ///   no usable route (unreachable / unknown destination) -> "No route to Red Mesa"
    ///
    /// Interact() -> GameManager.TryDispatchConvoy(from, to, product, units) (Core validates both
    /// cities, product, units >= 1, reachability and the source crate stock, removes the units
    /// from the source crate and appends an en_route ConvoyState). Outcome in LastResult /
    /// LastError (Core's message). On success Dispatched(convoyId) is raised with the id of the
    /// convoy Core just appended (last entry of State.player.convoys). A no-op while a minigame
    /// is running.
    ///
    /// ActiveConvoys() is a read-only snapshot of the en_route convoys (copies of the
    /// PlayerProgress.convoys entries with status ConvoyStatuses.EnRoute) for HUD/debug/tests;
    /// it never mutates state. This component writes no WorldState field and holds no money or
    /// stock logic: all of it is Core's (ConvoyRules.Dispatch / ConvoyRules.Tick).
    ///
    /// Optional copy-table prompts ("" = built-in wording above; filled with
    /// Leap2PromptFormat.Fill): `promptDispatch` ({units}, {product}, {city}, {eta} = "2h"),
    /// `promptNoRoute` ({city}). E.g. world-labels-spec §7 wording: "Open the convoy board".
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class ConvoyBoardInteractable : MonoBehaviour, IInteractable
    {
        [Tooltip("Source city the convoy leaves from. Empty = the player's current city.")]
        [SerializeField] private string fromCityId = "";

        [Tooltip("Destination city. Empty = the first neighbour of the source city in CityData.neighbors.")]
        [SerializeField] private string toCityId = "";

        [Tooltip("Product id moved per dispatch. Empty = the first catalog product with units in the source city's crate, else the first catalog product.")]
        [SerializeField] private string productId = "";

        [Tooltip("Units per dispatch (must be >= 1; Core refuses anything else).")]
        [SerializeField] private int units = 4;

        [Header("Optional copy-table prompts (empty = built-in wording)")]
        [Tooltip("Optional template for a dispatchable route; {units}, {product}, {city}, {eta} (\"2h\"). Empty = \"Dispatch 4 Herb to Red Mesa — ETA 2h\". Copy-table (world-labels-spec §7): \"Open the convoy board\".")]
        [SerializeField] private string promptDispatch = "";

        [Tooltip("Optional template when there is no usable route; {city} = destination name. Empty = \"No route to Red Mesa\".")]
        [SerializeField] private string promptNoRoute = "";

        /// <summary>Raised after a successful dispatch: convoy id appended by Core ("" when the list could not be read back).</summary>
        public event Action<string> Dispatched;

        /// <summary>CoreResult of the last Interact (default(CoreResult) before the first call).</summary>
        public CoreResult LastResult { get; private set; }

        /// <summary>Why the last Interact did nothing ("" after a successful dispatch).</summary>
        public string LastError { get; private set; } = "";

        /// <summary>Units per dispatch (serialized, default 4).</summary>
        public int Units { get { return units; } }

        /// <summary>Serialized product id ("" = auto).</summary>
        public string ProductId { get { return productId; } }

        /// <summary>
        /// Read-only snapshot of the en_route convoys in State.player.convoys (fresh copies, so a
        /// caller cannot mutate the world state through it). Empty without an active game.
        /// </summary>
        public IReadOnlyList<ConvoyState> ActiveConvoys()
        {
            List<ConvoyState> snapshot = new List<ConvoyState>();
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.State == null || manager.State.player == null || manager.State.player.convoys == null) return snapshot;
            List<ConvoyState> convoys = manager.State.player.convoys;
            for (int i = 0; i < convoys.Count; i++)
            {
                ConvoyState convoy = convoys[i];
                if (convoy == null || convoy.status != ConvoyStatuses.EnRoute) continue;
                ConvoyState copy = new ConvoyState();
                copy.id = convoy.id ?? "";
                copy.productId = convoy.productId ?? "";
                copy.units = convoy.units;
                copy.fromCityId = convoy.fromCityId ?? "";
                copy.toCityId = convoy.toCityId ?? "";
                copy.departTick = convoy.departTick;
                copy.arriveTick = convoy.arriveTick;
                copy.status = convoy.status ?? "";
                snapshot.Add(copy);
            }
            return snapshot;
        }

        public string GetPromptText()
        {
            if (MinigameDirector.IsActive) return "";
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.State == null || manager.State.player == null || manager.Catalog == null || manager.Config == null) return "";

            string from = ResolveFrom(manager);
            if (string.IsNullOrEmpty(from)) return "";
            string to = ResolveTo(manager, from);
            if (string.IsNullOrEmpty(to)) return "";
            string product = ResolveProduct(manager, from);
            if (string.IsNullOrEmpty(product)) return "";

            string cityName = CityLabel(manager.Catalog, to);
            int travelTicks = ConvoyRules.TravelTicks(manager.Catalog, manager.Config, from, to);
            if (travelTicks <= 0)
            {
                return Leap2PromptFormat.Fill(promptNoRoute, Leap2PromptFormat.NoRoute(cityName), "{city}", cityName);
            }
            string productName = ProductLabel(manager.Catalog, product);
            return Leap2PromptFormat.Fill(promptDispatch,
                Leap2PromptFormat.Dispatch(units, productName, cityName, travelTicks, manager.Config.ticksPerHour),
                "{units}", units.ToString(CultureInfo.InvariantCulture),
                "{product}", productName,
                "{city}", cityName,
                "{eta}", Leap2PromptFormat.Eta(travelTicks, manager.Config.ticksPerHour));
        }

        public void Interact()
        {
            if (MinigameDirector.IsActive) return;

            GameManager manager = GameManager.Instance;
            if (manager == null || manager.State == null || manager.State.player == null)
            {
                LastError = "no active game";
                LastResult = CoreResult.Fail(LastError);
                return;
            }
            if (units < 1)
            {
                LastError = "units must be at least 1";
                LastResult = CoreResult.Fail(LastError);
                return;
            }

            string from = ResolveFrom(manager);
            if (string.IsNullOrEmpty(from))
            {
                LastError = "no source city";
                LastResult = CoreResult.Fail(LastError);
                return;
            }
            string to = ResolveTo(manager, from);
            if (string.IsNullOrEmpty(to))
            {
                LastError = "no destination city";
                LastResult = CoreResult.Fail(LastError);
                return;
            }
            string product = ResolveProduct(manager, from);
            if (string.IsNullOrEmpty(product))
            {
                LastError = "no product selected";
                LastResult = CoreResult.Fail(LastError);
                return;
            }

            CoreResult result = manager.TryDispatchConvoy(from, to, product, units);
            LastResult = result;
            if (!result.success)
            {
                LastError = string.IsNullOrEmpty(result.error) ? "could not dispatch convoy" : result.error;
                return;
            }

            LastError = "";
            string convoyId = "";
            List<ConvoyState> convoys = manager.State.player.convoys;
            if (convoys != null && convoys.Count > 0)
            {
                ConvoyState last = convoys[convoys.Count - 1];
                if (last != null) convoyId = last.id ?? "";
            }
            Action<string> handler = Dispatched;
            if (handler != null) handler(convoyId);
        }

        // ------------------------------------------------------------------ resolution (read-only)

        private string ResolveFrom(GameManager manager)
        {
            if (!string.IsNullOrEmpty(fromCityId)) return fromCityId;
            return manager.State.player.currentCityId ?? "";
        }

        private string ResolveTo(GameManager manager, string from)
        {
            if (!string.IsNullOrEmpty(toCityId)) return toCityId;
            CityData city = manager.Catalog != null ? manager.Catalog.FindCity(from) : null;
            if (city == null || city.neighbors == null) return "";
            for (int i = 0; i < city.neighbors.Count; i++)
            {
                string neighbor = city.neighbors[i];
                if (!string.IsNullOrEmpty(neighbor) && neighbor != from) return neighbor;
            }
            return "";
        }

        private string ResolveProduct(GameManager manager, string from)
        {
            if (!string.IsNullOrEmpty(productId)) return productId;
            if (manager.Catalog == null || manager.Catalog.products == null) return "";
            CityState city = manager.State.FindCity(from);
            if (city != null && city.crate != null)
            {
                for (int i = 0; i < manager.Catalog.products.Count; i++)
                {
                    ProductData product = manager.Catalog.products[i];
                    if (product == null || string.IsNullOrEmpty(product.id)) continue;
                    if (ConvoyRules.UnitsOf(city.crate, product.id) > 0) return product.id;
                }
            }
            for (int i = 0; i < manager.Catalog.products.Count; i++)
            {
                ProductData product = manager.Catalog.products[i];
                if (product != null && !string.IsNullOrEmpty(product.id)) return product.id;
            }
            return "";
        }

        private static string ProductLabel(WorldCatalog catalog, string id)
        {
            ProductData product = catalog != null ? catalog.FindProduct(id) : null;
            if (product != null && !string.IsNullOrEmpty(product.displayName)) return product.displayName;
            return id ?? "";
        }

        private static string CityLabel(WorldCatalog catalog, string id)
        {
            CityData city = catalog != null ? catalog.FindCity(id) : null;
            if (city != null && !string.IsNullOrEmpty(city.displayName)) return city.displayName;
            return id ?? "";
        }
    }
}
