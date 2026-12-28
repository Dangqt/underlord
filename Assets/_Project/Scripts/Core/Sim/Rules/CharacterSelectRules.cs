using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// Narrative update — character select start rules (story-bible section 4). Picking one of the
    /// 20 playable characters (PlayableCharacterData in WorldCatalog.playableCharacters) at New
    /// Game applies:
    ///   - PlayerProgress.characterId = the character id;
    ///   - homeCityId = currentCityId = the character's start city (any tier);
    ///   - the start city is pre-unlocked even when its CityData.unlockLevel is above level 1:
    ///     it is added to PlayerProgress.unlockedCityIds and IsCityUnlocked accepts it (Travel
    ///     uses IsCityUnlocked; every other locked city still needs the level);
    ///   - PlayerProgress.rivalClaimants = the other 19 playable characters with their start
    ///     cities (characterId + cityId);
    ///   - the start boons through BoonRules.ApplyStartBoons (cash / Respect / Heat / bottles /
    ///     ingredient / pre-known recipe).
    ///
    /// Legacy runs: GameManager.NewGame() (parameterless) keeps the legacy behaviour —
    /// characterId stays "", no boon is applied and the start city is the config/catalog default.
    /// </summary>
    public static class CharacterSelectRules
    {
        /// <summary>Whether the player may travel to / use a city: its unlockLevel &lt;= level OR it is in PlayerProgress.unlockedCityIds.</summary>
        public static bool IsCityUnlocked(PlayerProgress player, CityData city)
        {
            if (city == null) return false;
            if (ProgressionSystem.IsCityUnlocked(city, player != null ? player.level : 1)) return true;
            if (player == null || player.unlockedCityIds == null || string.IsNullOrEmpty(city.id)) return false;
            for (int i = 0; i < player.unlockedCityIds.Count; i++)
            {
                if (player.unlockedCityIds[i] == city.id) return true;
            }
            return false;
        }

        /// <summary>
        /// Applies a playable character to a fresh state. Returns false (state untouched) when the
        /// id is unknown, the character has no start city, or that city is not in the catalog.
        /// On success fills characterId, home/current city, the pre-unlocked start city, the 19
        /// rival claimants and the start boons.
        /// </summary>
        public static bool Apply(WorldState state, BalanceConfig cfg, WorldCatalog catalog, string characterId)
        {
            if (state == null || state.player == null || catalog == null || string.IsNullOrEmpty(characterId)) return false;
            PlayableCharacterData character = catalog.FindPlayableCharacter(characterId);
            if (character == null || string.IsNullOrEmpty(character.startCityId)) return false;
            CityData startCity = catalog.FindCity(character.startCityId);
            if (startCity == null) return false;

            PlayerProgress p = state.player;
            p.characterId = character.id;
            p.homeCityId = character.startCityId;
            p.currentCityId = character.startCityId;

            if (p.unlockedCityIds == null) p.unlockedCityIds = new List<string>();
            if (!p.unlockedCityIds.Contains(character.startCityId)) p.unlockedCityIds.Add(character.startCityId);

            p.rivalClaimants = BuildRivalClaimants(catalog, character.id);

            BoonRules.ApplyStartBoons(state, cfg, catalog, character);
            return true;
        }

        /// <summary>The other playable characters, each as a rival claimant in their own start city (catalog order).</summary>
        public static List<RivalClaimant> BuildRivalClaimants(WorldCatalog catalog, string chosenCharacterId)
        {
            List<RivalClaimant> rivals = new List<RivalClaimant>();
            if (catalog == null || catalog.playableCharacters == null) return rivals;
            for (int i = 0; i < catalog.playableCharacters.Count; i++)
            {
                PlayableCharacterData other = catalog.playableCharacters[i];
                if (other == null || string.IsNullOrEmpty(other.id)) continue;
                if (other.id == chosenCharacterId) continue;
                RivalClaimant rival = new RivalClaimant();
                rival.characterId = other.id;
                rival.cityId = other.startCityId ?? "";
                rivals.Add(rival);
            }
            return rivals;
        }
    }
}
