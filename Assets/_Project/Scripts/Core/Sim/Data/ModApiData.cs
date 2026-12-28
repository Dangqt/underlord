using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace Underlord.Core
{
    /// <summary>
    /// L10 Mod API pack (pure [Serializable] content; Core has no file I/O). One ModPack is one
    /// JSON file on the Unity side (Core/Unity/ModJsonLoader.cs reads mods/*.json via
    /// JsonUtility.FromJson&lt;ModPack&gt;). Lists follow the catalog content types; every entry
    /// is identified by its content id (MutationRuleData by baseEffectId + ingredientId).
    /// </summary>
    [Serializable]
    public class ModPack
    {
        public string id = "";
        public string displayName = "";
        public string version = "";
        public List<ProductData> products = new List<ProductData>();
        public List<IngredientData> ingredients = new List<IngredientData>();
        public List<EffectData> effects = new List<EffectData>();
        public List<BusinessData> businesses = new List<BusinessData>();
        public List<BusinessSiteData> sites = new List<BusinessSiteData>();
        public List<CityData> cities = new List<CityData>();
        public List<MutationRuleData> mutations = new List<MutationRuleData>();
        public List<CrisisData> crises = new List<CrisisData>();
        public List<StoryletData> storylets = new List<StoryletData>();
    }

    /// <summary>
    /// L10 mod applier. ModApplier.Apply(baseCatalog, mods) returns a NEW WorldCatalog: the base
    /// is deep-copied (nothing in the base catalog is mutated or shared), then each pack is
    /// applied in list order (deterministic):
    ///   - an entry whose content id already exists in the target list REPLACES that entry in
    ///     place (same index, the new entry cloned from the pack);
    ///   - an unknown id is APPENDED at the end of the list in pack order;
    ///   - nothing is ever deleted; mods are applied in the order given and their lists in field
    ///     order.
    /// Keys: ProductData.id, IngredientData.id, EffectData.id, BusinessData.id,
    /// BusinessSiteData.siteId, CityData.id, MutationRuleData (baseEffectId + "|" + ingredientId),
    /// CrisisData.id, StoryletData.id. Entries with an empty key are skipped. Applying the same
    /// mods twice yields the same catalog (idempotent), and the base catalog is untouched.
    /// </summary>
    public static class ModApplier
    {
        /// <summary>Returns a new catalog = deep copy of baseCatalog with each ModPack applied in order.</summary>
        public static WorldCatalog Apply(WorldCatalog baseCatalog, IList<ModPack> mods)
        {
            WorldCatalog result = CloneCatalog(baseCatalog ?? new WorldCatalog());
            if (mods == null) return result;
            for (int i = 0; i < mods.Count; i++)
            {
                ModPack pack = mods[i];
                if (pack == null) continue;
                Merge(result.products, pack.products, delegate (ProductData p) { return p.id; });
                Merge(result.ingredients, pack.ingredients, delegate (IngredientData p) { return p.id; });
                Merge(result.effects, pack.effects, delegate (EffectData p) { return p.id; });
                Merge(result.businesses, pack.businesses, delegate (BusinessData p) { return p.id; });
                Merge(result.sites, pack.sites, delegate (BusinessSiteData p) { return p.siteId; });
                Merge(result.cities, pack.cities, delegate (CityData p) { return p.id; });
                Merge(result.mutationRules, pack.mutations, delegate (MutationRuleData p) { return (p.baseEffectId ?? "") + "|" + (p.ingredientId ?? ""); });
                Merge(result.crises, pack.crises, delegate (CrisisData p) { return p.id; });
                Merge(result.storylets, pack.storylets, delegate (StoryletData p) { return p.id; });
            }
            return result;
        }

        private static void Merge<T>(List<T> target, List<T> incoming, Func<T, string> keyOf) where T : class
        {
            if (target == null || incoming == null) return;
            for (int i = 0; i < incoming.Count; i++)
            {
                T item = incoming[i];
                if (item == null) continue;
                string key = keyOf(item) ?? "";
                if (key.Length == 0) continue;
                int existing = -1;
                for (int j = 0; j < target.Count; j++)
                {
                    T t = target[j];
                    if (t == null) continue;
                    if ((keyOf(t) ?? "") == key) { existing = j; break; }
                }
                T copy = (T)CloneValue(item);
                if (existing >= 0) target[existing] = copy;
                else target.Add(copy);
            }
        }

        /// <summary>Deep copy of a catalog: new lists and new entry objects (no reference shared with the source).</summary>
        public static WorldCatalog CloneCatalog(WorldCatalog source)
        {
            WorldCatalog c = new WorldCatalog();
            if (source == null) return c;
            c.cities = CloneList(source.cities);
            c.factions = CloneList(source.factions);
            c.underlinks = CloneList(source.underlinks);
            c.sites = CloneList(source.sites);
            c.businesses = CloneList(source.businesses);
            c.products = CloneList(source.products);
            c.ingredients = CloneList(source.ingredients);
            c.effects = CloneList(source.effects);
            c.dialogueTrees = CloneList(source.dialogueTrees);
            c.mutationRules = CloneList(source.mutationRules);
            c.traits = CloneList(source.traits);
            c.storylets = CloneList(source.storylets);
            c.routes = CloneList(source.routes);
            c.crises = CloneList(source.crises);
            c.nemeses = CloneList(source.nemeses);
            return c;
        }

        private static List<T> CloneList<T>(List<T> source) where T : class
        {
            List<T> copy = new List<T>();
            if (source == null) return copy;
            for (int i = 0; i < source.Count; i++)
            {
                copy.Add(source[i] == null ? null : (T)CloneValue(source[i]));
            }
            return copy;
        }

        private static object CloneValue(object value)
        {
            if (value == null) return null;
            Type type = value.GetType();
            if (type.IsPrimitive || type.IsEnum || value is string || value is decimal) return value;
            IList list = value as IList;
            if (list != null)
            {
                IList copy = (IList)Activator.CreateInstance(type);
                for (int i = 0; i < list.Count; i++) copy.Add(CloneValue(list[i]));
                return copy;
            }
            object clone = Activator.CreateInstance(type);
            FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++)
            {
                fields[i].SetValue(clone, CloneValue(fields[i].GetValue(value)));
            }
            return clone;
        }
    }
}
