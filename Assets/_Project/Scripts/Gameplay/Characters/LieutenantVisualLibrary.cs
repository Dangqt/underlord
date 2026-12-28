using System;
using System.Globalization;
using UnityEngine;
using Underlord.Gameplay.Characters;

namespace Underlord.Gameplay
{
    /// <summary>One entry of Resources/Characters/lieutenants.json (JsonUtility shape; public fields).</summary>
    [Serializable]
    public class LieutenantVisualData
    {
        public string id;
        public string archetype;
        public int seed;
        public float height;
        public float yawOffset;
    }

    /// <summary>Root object of Resources/Characters/lieutenants.json.</summary>
    [Serializable]
    public class LieutenantRosterData
    {
        public int count;
        public LieutenantVisualData[] lieutenants;
    }

    /// <summary>
    /// One lieutenant's presentation look (Leap 2 / L6 "The Machine"). Derived from the 0-based roster
    /// <see cref="Index"/> (lt_01 -> 0 ... lt_26 -> 25) + Core archetype label; the seeded recipe is built
    /// by NpcCharacterPresenter custom-recipe mode from (Customer, Seed, displayName, Height).
    /// </summary>
    public struct LieutenantLook
    {
        /// <summary>0-based roster index (lt_01 -> 0).</summary>
        public int Index;
        /// <summary>Core id: "lt_01" .. "lt_26".</summary>
        public string Id;
        /// <summary>Core archetype label: bookkeeper / enforcer / connector / chemist / driver / muscle.</summary>
        public string Archetype;
        /// <summary>CharacterRecipeGenerator.Customer seed (even -> CustomerA model, odd -> CustomerB model).</summary>
        public int Seed;
        /// <summary>Body height in metres (1.58-1.94 in the shipped table; clamped 1.50-1.95 when applied).</summary>
        public float Height;
        /// <summary>Extra yaw in degrees added to the NPC root yaw (0 in the shipped table).</summary>
        public float YawOffset;
        /// <summary>Model key picked by the seed parity: even -> "CustomerA", odd -> "CustomerB".</summary>
        public string ModelKey
        {
            get { return (Seed & 1) == 0 ? CharacterModelLibrary.CustomerAKey : CharacterModelLibrary.CustomerBKey; }
        }
        /// <summary>Palette set label of the seeded customer recipe (CharacterPresets.CustomerPaletteLabels).</summary>
        public string PaletteLabel
        {
            get
            {
                CharacterRecipe r = CharacterRecipeGenerator.Customer(Seed);
                for (int i = 0; i < CharacterPresets.CustomerPalettes.Length; i++)
                {
                    CharacterPalette p = CharacterPresets.CustomerPalettes[i];
                    if (p.skin == r.Palette.skin && p.top == r.Palette.top && p.bottom == r.Palette.bottom && p.hair == r.Palette.hair)
                    {
                        return CharacterPresets.CustomerPaletteLabels[i];
                    }
                }
                return string.Empty;
            }
        }
    }

    /// <summary>
    /// Presentation table for the 26 lieutenants of "The Machine" (Leap 2, L6) — L6-xx (Theo).
    ///
    /// Data: Assets/_Project/Resources/Characters/lieutenants.json (next to character-models.json):
    ///   { "count": 26, "lieutenants": [ { "id": "lt_01", "archetype": "bookkeeper", "seed": 163,
    ///     "height": 1.62, "yawOffset": 0 }, ... ] }
    /// Ids lt_01..lt_26, Core archetype order rounds-robin over
    ///   bookkeeper, enforcer, connector, chemist, driver, muscle   (slot = index % 6, index 0-based).
    ///
    /// API (index is always the 0-based Core roster index: lt_01 -> 0, lt_26 -> 25; IdFor(i) = "lt_{i+1:00}"):
    ///   Count, TryGet(index, out look), TryGetById("lt_07", out look), IndexOfId(id),
    ///   ArchetypeFor(index), SeedFor(index), HeightFor(index), YawOffsetFor(index), IdFor(index),
    ///   Apply(NpcCharacterPresenter presenter, int index, string displayName),
    ///   ApplyById(NpcCharacterPresenter presenter, string id, string displayName), ResetCache().
    /// Apply switches the presenter to custom-recipe mode (CharacterArchetype.Customer, the seeded
    /// CustomerA/CustomerB civilian models), copies seed / height / yawOffset and sets the display name
    /// (Core owns the names; pass underling.name). It only writes fields — call it on the inactive NPC
    /// root before activation / first EnsureCharacter (the presenter's Awake then builds the body).
    ///
    /// Robustness: the JSON is loaded lazily with Resources.Load&lt;TextAsset&gt; + JsonUtility inside try/catch;
    /// a missing or malformed file never throws — one warning is logged and a deterministic built-in
    /// fallback table of 26 looks (same ids / archetype order, seeds 163 + 7*index, heights 1.62 + 0.05*(index % 6))
    /// is used instead so every lieutenant still renders distinctly. Missing presenter / out-of-range index
    /// returns false and logs a warning.
    ///
    /// UNITY-UNVERIFIED (no Editor on this machine): JsonUtility parsing of the file as imported by Unity,
    /// Resources.Load&lt;TextAsset&gt;("Characters/lieutenants") (the .json sits in Assets/_Project/Resources/Characters).
    /// </summary>
    public static class LieutenantVisualLibrary
    {
        /// <summary>Resources path (no extension) of the lieutenant look table.</summary>
        public const string ResourcePath = "Characters/lieutenants";

        /// <summary>Number of lieutenants in the roster (lt_01..lt_26).</summary>
        public const int ExpectedCount = 26;

        /// <summary>Number of Core lieutenant archetypes.</summary>
        public const int ArchetypeCount = 6;

        /// <summary>Height override range accepted by NpcCharacterPresenter (metres).</summary>
        public const float MinHeight = 1.50f;
        public const float MaxHeight = 1.95f;

        /// <summary>Core archetype labels in round-robin order (slot = index % 6).</summary>
        public static readonly string[] Archetypes = { "bookkeeper", "enforcer", "connector", "chemist", "driver", "muscle" };

        private static LieutenantLook[] _looks;
        private static bool _loaded;
        private static bool _loadWarned;
        private static bool _fromJson;

        /// <summary>Number of looks (26; the code fallback keeps the same count when the JSON is missing).</summary>
        public static int Count
        {
            get
            {
                EnsureLoaded();
                return _looks.Length;
            }
        }

        /// <summary>True when the JSON asset was loaded (false = deterministic code fallback in use).</summary>
        public static bool LoadedFromJson
        {
            get
            {
                EnsureLoaded();
                return _fromJson;
            }
        }

        /// <summary>Drops the cached table + the one-time load warning (tests / play-mode exit).</summary>
        public static void ResetCache()
        {
            _looks = null;
            _loaded = false;
            _loadWarned = false;
            _fromJson = false;
        }

        /// <summary>Canonical Core id for a 0-based index: "lt_01" .. "lt_26".</summary>
        public static string IdFor(int index)
        {
            return "lt_" + (index + 1).ToString("00", CultureInfo.InvariantCulture);
        }

        /// <summary>0-based index for a Core id ("lt_07" -> 6); -1 when not a lieutenant id.</summary>
        public static int IndexOfId(string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            EnsureLoaded();
            for (int i = 0; i < _looks.Length; i++)
            {
                if (string.Equals(_looks[i].Id, id, StringComparison.Ordinal)) return i;
            }
            return -1;
        }

        /// <summary>Core archetype label for the 0-based index (round-robin when out of range).</summary>
        public static string ArchetypeFor(int index)
        {
            if (index < 0) return Archetypes[0];
            EnsureLoaded();
            if (index < _looks.Length) return _looks[index].Archetype;
            return Archetypes[index % ArchetypeCount];
        }

        /// <summary>Customer seed for the 0-based index (deterministic even when the JSON is missing).</summary>
        public static int SeedFor(int index)
        {
            EnsureLoaded();
            if (index >= 0 && index < _looks.Length) return _looks[index].Seed;
            return FallbackSeed(index);
        }

        /// <summary>Height in metres for the 0-based index.</summary>
        public static float HeightFor(int index)
        {
            EnsureLoaded();
            if (index >= 0 && index < _looks.Length) return _looks[index].Height;
            return FallbackHeight(index);
        }

        /// <summary>Extra yaw in degrees for the 0-based index (0 when out of range).</summary>
        public static float YawOffsetFor(int index)
        {
            EnsureLoaded();
            if (index >= 0 && index < _looks.Length) return _looks[index].YawOffset;
            return 0f;
        }

        /// <summary>Look for the 0-based roster index (lt_01 -> 0). False when out of range.</summary>
        public static bool TryGet(int index, out LieutenantLook look)
        {
            EnsureLoaded();
            if (index >= 0 && index < _looks.Length)
            {
                look = _looks[index];
                return true;
            }
            look = default(LieutenantLook);
            return false;
        }

        /// <summary>Look for a Core id ("lt_01" .. "lt_26"). False when unknown / null.</summary>
        public static bool TryGetById(string id, out LieutenantLook look)
        {
            EnsureLoaded();
            if (!string.IsNullOrEmpty(id))
            {
                for (int i = 0; i < _looks.Length; i++)
                {
                    if (string.Equals(_looks[i].Id, id, StringComparison.Ordinal))
                    {
                        look = _looks[i];
                        return true;
                    }
                }
            }
            look = default(LieutenantLook);
            return false;
        }

        /// <summary>
        /// Applies the look of the 0-based <paramref name="index"/> to an NPC presenter: switches it to
        /// custom-recipe mode with CharacterArchetype.Customer, the look's seed, height and yaw offset, and
        /// <paramref name="displayName"/> as the nameplate text (pass Core's lieutenant name; blank keeps
        /// the generated customer name). Call on the inactive NPC root before activation /
        /// first EnsureCharacter. Returns false (with a warning) for a null presenter or a bad index.
        /// </summary>
        public static bool Apply(NpcCharacterPresenter presenter, int index, string displayName)
        {
            try
            {
                if (presenter == null)
                {
                    Debug.LogWarning("[LieutenantVisualLibrary] Apply called with a null presenter (index " + index + ")");
                    return false;
                }
                LieutenantLook look;
                if (!TryGet(index, out look))
                {
                    Debug.LogWarning("[LieutenantVisualLibrary] no lieutenant look for index " + index + " (Count " + Count + ", valid 0.." + (Count - 1) + ")");
                    return false;
                }
                presenter.ConfigureCustom(CharacterArchetype.Customer, look.Seed, displayName ?? string.Empty, look.Height, look.YawOffset);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[LieutenantVisualLibrary] Apply failed for index " + index + ": " + ex.GetType().Name + ": " + ex.Message);
                return false;
            }
        }

        /// <summary>Same as Apply but by Core id ("lt_01" .. "lt_26" / underlingId).</summary>
        public static bool ApplyById(NpcCharacterPresenter presenter, string id, string displayName)
        {
            try
            {
                if (presenter == null)
                {
                    Debug.LogWarning("[LieutenantVisualLibrary] ApplyById called with a null presenter (id " + (id ?? "null") + ")");
                    return false;
                }
                LieutenantLook look;
                if (!TryGetById(id, out look))
                {
                    Debug.LogWarning("[LieutenantVisualLibrary] no lieutenant look for id '" + (id ?? "null") + "'");
                    return false;
                }
                presenter.ConfigureCustom(CharacterArchetype.Customer, look.Seed, displayName ?? string.Empty, look.Height, look.YawOffset);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[LieutenantVisualLibrary] ApplyById failed for id " + (id ?? "null") + ": " + ex.GetType().Name + ": " + ex.Message);
                return false;
            }
        }

        // ------------------------------------------------------------------ loading

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;

            LieutenantLook[] result = null;
            bool fromJson = false;
            try
            {
                TextAsset asset = Resources.Load<TextAsset>(ResourcePath);
                if (asset != null && !string.IsNullOrEmpty(asset.text))
                {
                    LieutenantRosterData data = JsonUtility.FromJson<LieutenantRosterData>(asset.text);
                    if (data != null && data.lieutenants != null && data.lieutenants.Length > 0)
                    {
                        result = BuildFromData(data);
                        fromJson = true;
                    }
                    else
                    {
                        WarnLoadOnce("no lieutenants in the JSON");
                    }
                }
                else
                {
                    WarnLoadOnce("asset not found (Resources/" + ResourcePath + ".json)");
                }
            }
            catch (Exception ex)
            {
                result = null;
                WarnLoadOnce("could not parse the JSON (" + ex.GetType().Name + ": " + ex.Message + ")");
            }

            if (result == null)
            {
                result = BuildFallback();
                fromJson = false;
            }
            _looks = result;
            _fromJson = fromJson;
        }

        private static void WarnLoadOnce(string reason)
        {
            if (_loadWarned) return;
            _loadWarned = true;
            Debug.LogWarning("[LieutenantVisualLibrary] " + reason + " — using the built-in 26-look fallback table");
        }

        private static LieutenantLook[] BuildFromData(LieutenantRosterData data)
        {
            int n = data.lieutenants.Length;
            LieutenantLook[] looks = new LieutenantLook[n];
            for (int i = 0; i < n; i++)
            {
                LieutenantVisualData d = data.lieutenants[i];
                if (d == null) d = new LieutenantVisualData();
                LieutenantLook look = new LieutenantLook();
                look.Index = i;
                look.Id = !string.IsNullOrEmpty(d.id) ? d.id : IdFor(i);
                look.Archetype = !string.IsNullOrEmpty(d.archetype) ? d.archetype : Archetypes[i % ArchetypeCount];
                look.Seed = d.seed;
                look.Height = d.height > 0f ? Mathf.Clamp(d.height, MinHeight, MaxHeight) : 1.70f;
                look.YawOffset = d.yawOffset;
                looks[i] = look;
            }
            return looks;
        }

        private static LieutenantLook[] BuildFallback()
        {
            LieutenantLook[] looks = new LieutenantLook[ExpectedCount];
            for (int i = 0; i < ExpectedCount; i++)
            {
                LieutenantLook look = new LieutenantLook();
                look.Index = i;
                look.Id = IdFor(i);
                look.Archetype = Archetypes[i % ArchetypeCount];
                look.Seed = FallbackSeed(i);
                look.Height = FallbackHeight(i);
                look.YawOffset = 0f;
                looks[i] = look;
            }
            return looks;
        }

        // Built-in fallback: distinct seeds stepping by 7 (parity alternates -> CustomerA/CustomerB 13/13,
        // never one of the recruit/preset seeds 0/5/12/14/25/41), heights 1.62 .. 1.87.
        private static int FallbackSeed(int index)
        {
            return 163 + index * 7;
        }

        private static float FallbackHeight(int index)
        {
            return 1.62f + (index % ArchetypeCount) * 0.05f;
        }
    }
}
