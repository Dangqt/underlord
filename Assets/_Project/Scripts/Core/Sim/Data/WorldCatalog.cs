using System;
using System.Collections.Generic;
using Underlord.Core.Minigames;

namespace Underlord.Core
{
    /// <summary>
    /// Engine-free, read-only view of all authored content. Built once at runtime from the
    /// asset database (GameDatabaseAsset) and passed into GameManager. This is NOT
    /// saved: saves reference content by string id only.
    /// </summary>
    public sealed class WorldCatalog
    {
        public List<CityData> cities = new List<CityData>();
        /// <summary>System 9 (T-01): vehicle definitions (VehicleData; the starting car).</summary>
        public List<VehicleData> vehicles = new List<VehicleData>();
        public List<FactionData> factions = new List<FactionData>();
        public List<UnderlinkData> underlinks = new List<UnderlinkData>();
        public List<BusinessSiteData> sites = new List<BusinessSiteData>();
        public List<BusinessData> businesses = new List<BusinessData>();
        public List<ProductData> products = new List<ProductData>();
        public List<IngredientData> ingredients = new List<IngredientData>();
        public List<EffectData> effects = new List<EffectData>();
        public List<DialogueTree> dialogueTrees = new List<DialogueTree>();

        // Level 10 hooks: authored, empty-schema. traits is read since L2 (CrewRules: chemistryMod,
        // loyaltyDeltaPerDay via FindTrait); the other three lists are still unread by any logic.
        public List<MutationRuleData> mutationRules = new List<MutationRuleData>();
        public List<TraitData> traits = new List<TraitData>();
        public List<StoryletData> storylets = new List<StoryletData>();
        public List<RouteData> routes = new List<RouteData>();
        /// <summary>L7 procedural crises (CrisisRules / GameManager.ResolveCrisis).</summary>
        public List<CrisisData> crises = new List<CrisisData>();
        /// <summary>L8 nemesis definitions (NemesisData; NemesisRules.GenerateRoster seeds PlayerProgress.nemeses from this).</summary>
        public List<NemesisData> nemeses = new List<NemesisData>();
        /// <summary>Narrative update: the 20 playable main characters (PlayableCharacterData; CharacterSelectRules).</summary>
        public List<PlayableCharacterData> playableCharacters = new List<PlayableCharacterData>();
        /// <summary>Narrative update: the 16 NPC side characters (bonds) of the 20 mains (BondCharacterData; the 4 playable cross-links live in playableCharacters).</summary>
        public List<BondCharacterData> bondCharacters = new List<BondCharacterData>();

        public CityData FindCity(string id)
        {
            return FindById(cities, id, c => c.id);
        }

        public FactionData FindFaction(string id)
        {
            return FindById(factions, id, f => f.id);
        }

        public UnderlinkData FindUnderlink(string id)
        {
            return FindById(underlinks, id, u => u.id);
        }

        public UnderlinkData FindUnderlinkByDialogueTreeId(string treeId)
        {
            if (string.IsNullOrEmpty(treeId)) return null;
            for (int i = 0; i < underlinks.Count; i++)
            {
                UnderlinkData u = underlinks[i];
                if (u != null && u.dialogueTreeId == treeId) return u;
            }
            return null;
        }

        public BusinessSiteData FindSite(string siteId)
        {
            return FindById(sites, siteId, s => s.siteId);
        }

        public ProductData FindProduct(string id)
        {
            return FindById(products, id, p => p.id);
        }

        public IngredientData FindIngredient(string id)
        {
            return FindById(ingredients, id, i => i.id);
        }

        public EffectData FindEffect(string id)
        {
            return FindById(effects, id, e => e.id);
        }

        /// <summary>The authored route between two cities (RouteData.fromCityId/toCityId), or null.</summary>
        public RouteData FindRoute(string fromCityId, string toCityId)
        {
            if (routes == null || string.IsNullOrEmpty(fromCityId) || string.IsNullOrEmpty(toCityId)) return null;
            for (int i = 0; i < routes.Count; i++)
            {
                RouteData r = routes[i];
                if (r != null && r.fromCityId == fromCityId && r.toCityId == toCityId) return r;
            }
            return null;
        }

        /// <summary>The product a scheme's producer makes (first producer whose productionProductId matches), or "" — no; see EmpireRules.SchemeProductId.</summary>

        /// <summary>L6: mutation rule that turns baseEffectId into another effect when ingredientId is in the batch (first match in catalog order), or null.</summary>
        public MutationRuleData FindMutationRule(string baseEffectId, string ingredientId)
        {
            if (mutationRules == null || string.IsNullOrEmpty(baseEffectId) || string.IsNullOrEmpty(ingredientId)) return null;
            for (int i = 0; i < mutationRules.Count; i++)
            {
                MutationRuleData r = mutationRules[i];
                if (r != null && r.baseEffectId == baseEffectId && r.ingredientId == ingredientId) return r;
            }
            return null;
        }

        /// <summary>L7: crisis definition by id (CrisisData.id), or null.</summary>
        public CrisisData FindCrisis(string id)
        {
            return FindById(crises, id, c => c.id);
        }

        /// <summary>L9: storylet definition by id (StoryletData.id), or null.</summary>
        public StoryletData FindStorylet(string id)
        {
            return FindById(storylets, id, s => s.id);
        }

        /// <summary>Playable main character by id (PlayableCharacterData.id), or null.</summary>
        public PlayableCharacterData FindPlayableCharacter(string id)
        {
            return FindById(playableCharacters, id, c => c.id);
        }

        /// <summary>The 16 NPC bond side characters by id (BondCharacterData.id), or null (playable cross-links are playable characters, not listed here).</summary>
        public BondCharacterData FindBondCharacter(string id)
        {
            return FindById(bondCharacters, id, b => b.id);
        }

        /// <summary>L8: nemesis definition by id (NemesisData.id), or null.</summary>
        public NemesisData FindNemesis(string id)
        {
            return FindById(nemeses, id, n => n.id);
        }

        /// <summary>Trait definition for a trait id (TraitData.id; L2: chemistryMod / loyaltyDeltaPerDay), or null.</summary>
        public TraitData FindTrait(string id)
        {
            return FindById(traits, id, t => t.id);
        }

        public DialogueTree FindDialogueTree(string treeId)
        {
            return FindById(dialogueTrees, treeId, t => t.treeId);
        }

        /// <summary>The first BusinessData tagged with this money scheme (BusinessData.scheme), or null (null for MoneyScheme.None).</summary>
        public BusinessData FindBusinessByScheme(MoneyScheme scheme)
        {
            if (scheme == MoneyScheme.None) return null;
            for (int i = 0; i < businesses.Count; i++)
            {
                BusinessData b = businesses[i];
                if (b != null && b.scheme == scheme && !string.IsNullOrEmpty(b.kind)) return b;
            }
            return null;
        }

        /// <summary>Business type definition for a site kind (matches BusinessData.kind).</summary>
        public BusinessData FindBusinessByKind(string kind)
        {
            if (string.IsNullOrEmpty(kind)) return null;
            for (int i = 0; i < businesses.Count; i++)
            {
                BusinessData b = businesses[i];
                if (b != null && b.kind == kind) return b;
            }
            return null;
        }

        public BusinessData FindBusinessById(string id)
        {
            return FindById(businesses, id, b => b.id);
        }

        /// <summary>Vehicle definition by id (VehicleData.id), or null.</summary>
        public VehicleData FindVehicle(string id)
        {
            return FindById(vehicles, id, v => v.id);
        }

        private static T FindById<T>(List<T> list, string id, Func<T, string> idSelector) where T : class
        {
            if (list == null || string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < list.Count; i++)
            {
                T item = list[i];
                if (item != null && idSelector(item) == id) return item;
            }
            return null;
        }
    }
}
