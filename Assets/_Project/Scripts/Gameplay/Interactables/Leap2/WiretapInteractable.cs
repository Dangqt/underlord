using System;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Leap 2 (L5) wiretap: places a city wiretap (CityState.wiretapUntilTick / WiretapRules)
    /// through Core. Put it on a desk/terminal proxy (BoxCollider on the Interactable layer +
    /// optional WorldTitleTag).
    ///
    /// Serialized `cityId` (empty = the player's current city).
    ///
    /// Prompt (GetPromptText(), "" without an active game / config, with a city that is not in
    /// the world state, or while a minigame is running):
    ///   wiretap active (tick < wiretapUntilTick) -> "Wiretap active — 72h left"
    ///       (WiretapRules.TicksRemaining, whole hours, remainder rounds up)
    ///   otherwise                                -> "Place wiretap — $150 clean (3 d)"
    ///       (cost = BalanceConfig.wiretapCost; duration = wiretapDurationTicks in days when it
    ///       is a whole number of days, else hours)
    ///
    /// Interact() -> GameManager.TryPlaceWiretap(cityId) (Core spends wiretapCost clean cash,
    /// sets/extents wiretapUntilTick to tick + wiretapDurationTicks and logs wiretap_placed).
    /// Outcome in LastResult / LastError (Core's message, e.g. "insufficient clean cash: ...").
    /// On success Placed(cityId, wiretapUntilTick) is raised with the end tick read back from
    /// State. A no-op while a minigame is running. No WorldState field is written here; cost and
    /// duration come from BalanceConfig.
    ///
    /// Optional copy-table prompts ("" = built-in wording above; filled with
    /// Leap2PromptFormat.Fill): `promptPlace` ({cost} = "$150", {duration} = "3 d"),
    /// `promptActive` ({hours}). E.g. world-labels-spec §7 wording: "Plant a wiretap" /
    /// "Check the wiretap".
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class WiretapInteractable : MonoBehaviour, IInteractable
    {
        [Tooltip("City the wiretap is placed in. Empty = the player's current city.")]
        [SerializeField] private string cityId = "";

        [Header("Optional copy-table prompts (empty = built-in wording)")]
        [Tooltip("Optional template while no wiretap is active; {cost} = \"$150\", {duration} = \"3 d\". Empty = \"Place wiretap — $150 clean (3 d)\". Copy-table (world-labels-spec §7): \"Plant a wiretap\".")]
        [SerializeField] private string promptPlace = "";

        [Tooltip("Optional template while a wiretap is active; {hours} = whole hours left. Empty = \"Wiretap active — 72h left\". Copy-table: \"Check the wiretap\".")]
        [SerializeField] private string promptActive = "";

        /// <summary>Raised after a successful placement: (cityId, new wiretapUntilTick read from State).</summary>
        public event Action<string, long> Placed;

        /// <summary>CoreResult of the last Interact (default(CoreResult) before the first call).</summary>
        public CoreResult LastResult { get; private set; }

        /// <summary>Why the last Interact did nothing ("" after a successful placement).</summary>
        public string LastError { get; private set; } = "";

        /// <summary>Serialized city id ("" = current city).</summary>
        public string CityId { get { return cityId; } }

        public string GetPromptText()
        {
            if (MinigameDirector.IsActive) return "";
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.State == null || manager.State.player == null || manager.Config == null) return "";

            CityState city = manager.State.FindCity(ResolveCity(manager));
            if (city == null) return "";

            long tick = manager.State.tickIndex;
            int ticksPerHour = manager.Config.ticksPerHour;
            if (WiretapRules.IsActive(city, tick))
            {
                long left = WiretapRules.TicksRemaining(city, tick);
                return Leap2PromptFormat.Fill(promptActive, Leap2PromptFormat.WiretapActive(left, ticksPerHour),
                    "{hours}", Leap2PromptFormat.WholeHours(left, ticksPerHour));
            }
            int cost = manager.Config.wiretapCost;
            int duration = manager.Config.wiretapDurationTicks;
            return Leap2PromptFormat.Fill(promptPlace,
                Leap2PromptFormat.PlaceWiretap(cost, duration, ticksPerHour, manager.Config.hoursPerDay),
                "{cost}", Leap2PromptFormat.Money(cost),
                "{duration}", Leap2PromptFormat.Duration(duration, ticksPerHour, manager.Config.hoursPerDay));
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

            string city = ResolveCity(manager);
            if (string.IsNullOrEmpty(city))
            {
                LastError = "no city selected";
                LastResult = CoreResult.Fail(LastError);
                return;
            }

            CoreResult result = manager.TryPlaceWiretap(city);
            LastResult = result;
            if (!result.success)
            {
                LastError = string.IsNullOrEmpty(result.error) ? "could not place wiretap" : result.error;
                return;
            }

            LastError = "";
            long untilTick = 0;
            CityState state = manager.State.FindCity(city);
            if (state != null) untilTick = state.wiretapUntilTick;
            Action<string, long> handler = Placed;
            if (handler != null) handler(city, untilTick);
        }

        private string ResolveCity(GameManager manager)
        {
            if (!string.IsNullOrEmpty(cityId)) return cityId;
            if (manager == null || manager.State == null || manager.State.player == null) return "";
            return manager.State.player.currentCityId ?? "";
        }
    }
}
