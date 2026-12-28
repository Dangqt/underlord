using System.Collections.Generic;
using UnityEngine;

namespace Underlord.Core
{
    /// <summary>
    /// One asset that lists every authored content asset and builds the engine-free WorldCatalog
    /// at runtime (CoreHost passes it to GameManager). Dialogue trees are loaded from the JSON
    /// files in Assets/_Project/Data/Dialogue/*.json with JsonUtility.
    /// Editor wiring: assign every data asset here (and to CoreHost.database on the scene's
    /// Core host object).
    /// </summary>
    [CreateAssetMenu(fileName = "GameDatabase", menuName = "Underlord/Game Database", order = 10)]
    public sealed class GameDatabaseAsset : ScriptableObject
    {
        public BalanceConfigAsset balanceConfig;

        public List<CityAsset> cities = new List<CityAsset>();
        public List<FactionAsset> factions = new List<FactionAsset>();
        public List<UnderlinkAsset> underlinks = new List<UnderlinkAsset>();
        public List<BusinessSiteAsset> businessSites = new List<BusinessSiteAsset>();
        public List<BusinessAsset> businesses = new List<BusinessAsset>();
        public List<ProductAsset> products = new List<ProductAsset>();
        public List<IngredientAsset> ingredients = new List<IngredientAsset>();
        public List<EffectAsset> effects = new List<EffectAsset>();
        public List<TextAsset> dialogueJsonFiles = new List<TextAsset>();

        // Level 10 hooks (empty schema in v2; traits is read since L2: CrewRules chemistryMod / loyaltyDeltaPerDay).
        public List<MutationRuleAsset> mutationRules = new List<MutationRuleAsset>();
        public List<TraitAsset> traits = new List<TraitAsset>();
        public List<StoryletAsset> storylets = new List<StoryletAsset>();
        public List<RouteAsset> routes = new List<RouteAsset>();
        /// <summary>L7 procedural crises (8 assets).</summary>
        public List<CrisisAsset> crises = new List<CrisisAsset>();
        /// <summary>L8 nemeses (6 assets nem_01..nem_06).</summary>
        public List<NemesisAsset> nemeses = new List<NemesisAsset>();
        /// <summary>Narrative update: the 20 playable main characters (mac_tulley .. mo_baptiste).</summary>
        public List<PlayableCharacterAsset> playableCharacters = new List<PlayableCharacterAsset>();
        /// <summary>System 9 (T-01): vehicle definitions (the starting car — VehicleAsset / VehicleData).</summary>
        public List<VehicleAsset> vehicles = new List<VehicleAsset>();

        public BalanceConfig BuildBalanceConfig()
        {
            return balanceConfig != null && balanceConfig.config != null ? balanceConfig.config.Clone() : new BalanceConfig();
        }

        public WorldCatalog BuildCatalog()
        {
            WorldCatalog catalog = new WorldCatalog();

            for (int i = 0; i < cities.Count; i++)
            {
                if (cities[i] != null) catalog.cities.Add(cities[i].ToData());
            }
            for (int i = 0; i < factions.Count; i++)
            {
                if (factions[i] != null) catalog.factions.Add(factions[i].ToData());
            }
            for (int i = 0; i < underlinks.Count; i++)
            {
                if (underlinks[i] != null) catalog.underlinks.Add(underlinks[i].ToData());
            }
            for (int i = 0; i < businessSites.Count; i++)
            {
                if (businessSites[i] != null) catalog.sites.Add(businessSites[i].ToData());
            }
            for (int i = 0; i < businesses.Count; i++)
            {
                if (businesses[i] != null) catalog.businesses.Add(businesses[i].ToData());
            }
            for (int i = 0; i < products.Count; i++)
            {
                if (products[i] != null) catalog.products.Add(products[i].ToData());
            }
            for (int i = 0; i < ingredients.Count; i++)
            {
                if (ingredients[i] != null) catalog.ingredients.Add(ingredients[i].ToData());
            }
            for (int i = 0; i < effects.Count; i++)
            {
                if (effects[i] != null) catalog.effects.Add(effects[i].ToData());
            }

            BalanceConfig driftConfig = balanceConfig != null && balanceConfig.config != null ? balanceConfig.config : new BalanceConfig();
            for (int i = 0; i < dialogueJsonFiles.Count; i++)
            {
                TextAsset file = dialogueJsonFiles[i];
                if (file == null) continue;
                try
                {
                    DialogueTree tree = JsonUtility.FromJson<DialogueTree>(file.text);
                    if (tree != null)
                    {
                        catalog.dialogueTrees.Add(tree);
                        List<string> drift = DialogueOfferRules.CheckDrift(tree, driftConfig);
                        for (int w = 0; w < drift.Count; w++)
                        {
                            Debug.LogWarning("Underlord: dialogue '" + file.name + "' differs from BalanceConfig dialogue defaults: " + drift[w]);
                        }
                    }
                    else
                    {
                        Debug.LogError("Underlord: dialogue JSON '" + file.name + "' parsed to null.");
                    }
                }
                catch (System.Exception ex)
                {
                    Debug.LogError("Underlord: failed to parse dialogue JSON '" + file.name + "': " + ex.Message);
                }
            }

            for (int i = 0; i < mutationRules.Count; i++)
            {
                if (mutationRules[i] != null) catalog.mutationRules.Add(mutationRules[i].ToData());
            }
            for (int i = 0; i < traits.Count; i++)
            {
                if (traits[i] != null) catalog.traits.Add(traits[i].ToData());
            }
            for (int i = 0; i < storylets.Count; i++)
            {
                if (storylets[i] != null) catalog.storylets.Add(storylets[i].ToData());
            }
            for (int i = 0; i < routes.Count; i++)
            {
                if (routes[i] != null) catalog.routes.Add(routes[i].ToData());
            }
            for (int i = 0; i < crises.Count; i++)
            {
                if (crises[i] != null) catalog.crises.Add(crises[i].ToData());
            }
            for (int i = 0; i < nemeses.Count; i++)
            {
                if (nemeses[i] != null) catalog.nemeses.Add(nemeses[i].ToData());
            }
            for (int i = 0; i < playableCharacters.Count; i++)
            {
                if (playableCharacters[i] != null) catalog.playableCharacters.Add(playableCharacters[i].ToData());
            }
            for (int i = 0; i < vehicles.Count; i++)
            {
                if (vehicles[i] != null) catalog.vehicles.Add(vehicles[i].ToData());
            }
            // The 16 NPC bond side characters are derived from the playable entries (bondIsPlayable
            // false); the 4 playable cross-links stay in playableCharacters only.
            for (int i = 0; i < catalog.playableCharacters.Count; i++)
            {
                PlayableCharacterData main = catalog.playableCharacters[i];
                if (main == null || main.bondIsPlayable || string.IsNullOrEmpty(main.bondId)) continue;
                BondCharacterData bond = new BondCharacterData();
                bond.id = main.bondId;
                bond.displayName = string.IsNullOrEmpty(main.bondDisplayName) ? (main.bondName ?? "") : main.bondDisplayName;
                bond.cityId = main.bondCityId ?? "";
                bond.glance = main.bondGlance ?? "";
                bond.modelKey = main.bondModelKey ?? "";
                bond.ownedBy = main.id ?? "";
                catalog.bondCharacters.Add(bond);
            }

            return catalog;
        }
    }
}
