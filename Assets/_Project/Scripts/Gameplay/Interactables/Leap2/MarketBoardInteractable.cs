using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Leap 2 (L6) market board: a READ-ONLY display of the regional supply/demand modifiers in
    /// a city (CityState.marketDemand, MarketRules.ModifierFor). Put it on a board proxy
    /// (BoxCollider on the Interactable layer + optional WorldTitleTag).
    ///
    /// Serialized `cityId` (empty = the player's current city).
    ///
    /// Prompt: "Check market demand" ("" without an active game or while a minigame is running).
    ///
    /// Interact() (and the public Refresh(), same work) re-reads every product in
    /// WorldCatalog.products in catalog order and fills SummaryLines with one line per product:
    ///   "&lt;displayName&gt; ▲ +12%"  modifier above 1.00 (whole percent, rounded away from zero)
    ///   "&lt;displayName&gt; ▼ -8%"   modifier below 1.00
    ///   "&lt;displayName&gt; • 0%"    neutral (rounds to 0%)
    /// then raises Refreshed. A missing product entry reads as 1.0 (MarketRules.ModifierFor). No
    /// active game -> empty SummaryLines + LastError "no active game"; unknown city -> empty
    /// SummaryLines + LastError "unknown city: '...'"; Refreshed is raised in both cases so a HUD
    /// listener always re-reads the (empty) lines.
    ///
    /// This component NEVER mutates state: it only reads GameManager.Instance.State / Catalog /
    /// Config and MarketRules.ModifierFor. Read-only: SummaryLines (new array per refresh),
    /// LastError, LastCityId, Refreshed. Optional serialized `prompt` overrides the copy
    /// (empty = "Check market demand"; world-labels-spec §7 wording: "Read the market board").
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class MarketBoardInteractable : MonoBehaviour, IInteractable
    {
        private static readonly string[] NoLines = new string[0];

        [Tooltip("City whose market demand is shown. Empty = the player's current city.")]
        [SerializeField] private string cityId = "";

        [Tooltip("Optional prompt override (copy-table wording, e.g. \"Read the market board\"). Empty = \"Check market demand\".")]
        [SerializeField] private string prompt = "";

        /// <summary>Raised after every refresh (Interact or Refresh), also when the lines are empty.</summary>
        public event Action Refreshed;

        /// <summary>One line per catalog product from the last refresh ("&lt;name&gt; ▲ +12%"); empty before the first refresh.</summary>
        public string[] SummaryLines { get; private set; } = NoLines;

        /// <summary>Why the last refresh produced no lines ("" after a successful refresh).</summary>
        public string LastError { get; private set; } = "";

        /// <summary>The city id the last refresh read ("" before the first refresh).</summary>
        public string LastCityId { get; private set; } = "";

        /// <summary>Serialized city id ("" = current city).</summary>
        public string CityId { get { return cityId; } }

        public string GetPromptText()
        {
            if (MinigameDirector.IsActive) return "";
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.State == null || manager.State.player == null) return "";
            return string.IsNullOrEmpty(prompt) ? Leap2PromptFormat.MarketPrompt : prompt;
        }

        public void Interact()
        {
            if (MinigameDirector.IsActive) return;
            Refresh();
        }

        /// <summary>Re-reads the city's market demand into <see cref="SummaryLines"/> and raises <see cref="Refreshed"/>. Read-only.</summary>
        public void Refresh()
        {
            List<string> lines = new List<string>();
            LastError = "";
            LastCityId = "";

            GameManager manager = GameManager.Instance;
            if (manager == null || manager.State == null || manager.State.player == null || manager.Catalog == null)
            {
                LastError = "no active game";
                SummaryLines = lines.ToArray();
                RaiseRefreshed();
                return;
            }

            string city = !string.IsNullOrEmpty(cityId) ? cityId : (manager.State.player.currentCityId ?? "");
            LastCityId = city;
            CityState state = manager.State.FindCity(city);
            if (state == null)
            {
                LastError = "unknown city: '" + city + "'";
                SummaryLines = lines.ToArray();
                RaiseRefreshed();
                return;
            }

            List<ProductData> products = manager.Catalog.products;
            if (products != null)
            {
                for (int i = 0; i < products.Count; i++)
                {
                    ProductData product = products[i];
                    if (product == null || string.IsNullOrEmpty(product.id)) continue;
                    float modifier = MarketRules.ModifierFor(state, product.id);
                    string label = string.IsNullOrEmpty(product.displayName) ? product.id : product.displayName;
                    lines.Add(Leap2PromptFormat.MarketLine(label, modifier));
                }
            }

            SummaryLines = lines.ToArray();
            RaiseRefreshed();
        }

        private void RaiseRefreshed()
        {
            Action handler = Refreshed;
            if (handler != null) handler();
        }
    }
}
