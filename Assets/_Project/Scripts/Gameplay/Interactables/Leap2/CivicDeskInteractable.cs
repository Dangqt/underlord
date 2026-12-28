using System;
using System.Globalization;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Leap 2 (L6) civic desk: bribes one of a city's four civic pillars (sheriff, judge, mayor,
    /// union_boss; CityState.pillars / CivicRules) through Core. Put one desk per pillar (4 in
    /// Ashford, 4 in City B) with a BoxCollider on the Interactable layer and an optional
    /// WorldTitleTag.
    ///
    /// Serialized `cityId` (empty = the player's current city), `pillarId` (Core PillarIds:
    /// "sheriff" default, "judge", "mayor", "union_boss") and optional `pillarDisplayName`
    /// (empty = derived from pillarId: Sheriff / Judge / Mayor / Union Boss).
    ///
    /// Prompt (GetPromptText(), "" without an active game, with a blank pillarId, an unknown
    /// city or a missing pillar, or while a minigame is running):
    ///   pillar favor >= BalanceConfig.pillarFavorThreshold (50) -> "Bribe the Sheriff — in your pocket"
    ///   otherwise                                               -> "Bribe the Sheriff — $100"
    ///     (cost = BalanceConfig.pillarBribeCost; name = species from pillarDisplayName/pillarId)
    /// A pillar at or above the friendly threshold stays friendly; Core still decides whether a
    /// bribe is allowed (cooldown, cash) when Interact runs.
    ///
    /// Interact() -> GameManager.TryBribePillar(city, pillarId) (Core charges pillarBribeCost
    /// dirty cash, adds pillarBribeFavorGain favor, starts the cooldown and logs pillar_bribed).
    /// Outcome in LastResult / LastError (Core's message, e.g. the cooldown text). On success
    /// Bribed(cityId, pillarId, favor) is raised with the favor read back from State. No
    /// WorldState writes here; costs and threshold come from BalanceConfig.
    ///
    /// Optional copy-table prompts ("" = built-in wording above; filled with
    /// Leap2PromptFormat.Fill): `promptBribe` ({name}, {cost} = "$100"), `promptInPocket`
    /// ({name}, {favor}). E.g. world-labels-spec §7 wording: "Court the {name}" /
    /// "{name} in your pocket — {favor}".
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class CivicDeskInteractable : MonoBehaviour, IInteractable
    {
        [Tooltip("City whose pillar this desk bribes. Empty = the player's current city.")]
        [SerializeField] private string cityId = "";

        [Tooltip("Core PillarIds value: sheriff, judge, mayor or union_boss.")]
        [SerializeField] private string pillarId = "sheriff";

        [Tooltip("Optional prompt name override. Empty = derived from pillarId (Sheriff / Judge / Mayor / Union Boss).")]
        [SerializeField] private string pillarDisplayName = "";

        [Header("Optional copy-table prompts (empty = built-in wording)")]
        [Tooltip("Optional template while favor is below the friendly threshold; {name} = pillar name, {cost} = \"$100\". Empty = \"Bribe the Sheriff — $100\". Copy-table (world-labels-spec §7): \"Court the {name}\".")]
        [SerializeField] private string promptBribe = "";

        [Tooltip("Optional template at favor >= pillarFavorThreshold; {name} = pillar name, {favor} = current favor. Empty = \"Bribe the Sheriff — in your pocket\". Copy-table: \"{name} in your pocket — {favor}\".")]
        [SerializeField] private string promptInPocket = "";

        /// <summary>Raised after a successful bribe: (cityId, pillarId, favor read from State).</summary>
        public event Action<string, string, int> Bribed;

        /// <summary>CoreResult of the last Interact (default(CoreResult) before the first call).</summary>
        public CoreResult LastResult { get; private set; }

        /// <summary>Why the last Interact did nothing ("" after a successful bribe).</summary>
        public string LastError { get; private set; } = "";

        /// <summary>Serialized city id ("" = current city).</summary>
        public string CityId { get { return cityId; } }

        /// <summary>Serialized PillarIds value.</summary>
        public string PillarId { get { return pillarId; } }

        /// <summary>Prompt name: serialized pillarDisplayName, else the Leap2PromptFormat name for pillarId.</summary>
        public string PillarName
        {
            get { return !string.IsNullOrEmpty(pillarDisplayName) ? pillarDisplayName : Leap2PromptFormat.PillarName(pillarId); }
        }

        public string GetPromptText()
        {
            if (MinigameDirector.IsActive) return "";
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.State == null || manager.State.player == null || manager.Config == null) return "";
            if (string.IsNullOrEmpty(pillarId)) return "";

            CityState city = manager.State.FindCity(ResolveCity(manager));
            if (city == null) return "";
            PillarState pillar = CivicRules.FindPillar(city, pillarId);
            if (pillar == null) return "";

            string name = PillarName;
            if (pillar.favor >= manager.Config.pillarFavorThreshold)
            {
                return Leap2PromptFormat.Fill(promptInPocket, Leap2PromptFormat.BribeInPocket(name),
                    "{name}", name, "{favor}", pillar.favor.ToString(CultureInfo.InvariantCulture));
            }
            int cost = manager.Config.pillarBribeCost;
            return Leap2PromptFormat.Fill(promptBribe, Leap2PromptFormat.Bribe(name, cost),
                "{name}", name, "{cost}", Leap2PromptFormat.Money(cost));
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
            if (string.IsNullOrEmpty(pillarId))
            {
                LastError = "no pillar assigned";
                LastResult = CoreResult.Fail(LastError);
                return;
            }

            string city = ResolveCity(manager);
            CoreResult result = manager.TryBribePillar(city, pillarId);
            LastResult = result;
            if (!result.success)
            {
                LastError = string.IsNullOrEmpty(result.error) ? "could not bribe pillar" : result.error;
                return;
            }

            LastError = "";
            int favor = 0;
            CityState state = manager.State.FindCity(city);
            PillarState pillar = CivicRules.FindPillar(state, pillarId);
            if (pillar != null) favor = pillar.favor;
            Action<string, string, int> handler = Bribed;
            if (handler != null) handler(city, pillarId, favor);
        }

        private string ResolveCity(GameManager manager)
        {
            if (!string.IsNullOrEmpty(cityId)) return cityId;
            if (manager == null || manager.State == null || manager.State.player == null) return "";
            return manager.State.player.currentCityId ?? "";
        }
    }
}
