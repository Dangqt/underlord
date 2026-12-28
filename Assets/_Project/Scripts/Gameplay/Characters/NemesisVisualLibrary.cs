using System;
using System.Globalization;
using UnityEngine;
using Underlord.Gameplay.Characters;

namespace Underlord.Gameplay
{
    /// <summary>Root object of Resources/Characters/nemeses.json (JsonUtility shape; one entry per rival boss).</summary>
    [Serializable]
    public class NemesisRosterData
    {
        public int count;
        public LieutenantVisualData[] nemeses;
    }

    /// <summary>
    /// Presentation table for the six rival bosses of L8 "Nemesis" (Leap 2) — N8 (Theo).
    ///
    /// Data: Assets/_Project/Resources/Characters/nemeses.json (next to lieutenants.json / character-models.json):
    ///   { "count": 6, "nemeses": [ { "id": "nem_01", "archetype": "kingpin", "seed": 214, "height": 1.92,
    ///     "yawOffset": 0 }, ... ] }
    /// Ids nem_01..nem_06, Core archetype order 1:1 with the index (no round-robin):
    ///   kingpin, fixer, butcher, ghost, warden, heiress.
    /// Every boss is a seeded Customer recipe painted onto the CustomerA (even seed) / CustomerB (odd seed)
    /// model — the same look pipeline as the 26 lieutenants (LieutenantVisualLibrary); the look type is
    /// the shared <see cref="LieutenantLook"/> struct (Index, Id, Archetype, Seed, Height, YawOffset,
    /// ModelKey, PaletteLabel). Names are owned by Core — pass the boss name to Apply / ApplyById.
    ///
    /// API (index is always the 0-based roster index: nem_01 -> 0, nem_06 -> 5; IdFor(i) = "nem_{i+1:00}"):
    ///   Count, LoadedFromJson, TryGet(index, out LieutenantLook look), TryGetById("nem_03", out look),
    ///   IndexOfId(id), ArchetypeFor(index), SeedFor(index), HeightFor(index), YawOffsetFor(index),
    ///   IdFor(index), Apply(NpcCharacterPresenter presenter, int index, string displayName),
    ///   ApplyById(NpcCharacterPresenter presenter, string id, string displayName), ResetCache().
    /// Apply switches the presenter to custom-recipe mode (CharacterArchetype.Customer, the seeded
    /// CustomerA/CustomerB boss models), copies seed / height / yawOffset and sets the display name.
    /// It only writes presenter fields — call it on the inactive NPC root before activation / first
    /// EnsureCharacter (the presenter's Awake then builds the body + nameplate).
    ///
    /// Robustness: the JSON is loaded lazily with Resources.Load&lt;TextAsset&gt; + JsonUtility inside
    /// try/catch; a missing or malformed file never throws — one warning is logged and a deterministic
    /// built-in fallback of 6 looks is used (same ids / archetypes; seeds 401 + 3*index — distinct,
    /// parity alternating CustomerB / CustomerA / CustomerB / ..., never a lieutenant / recruit /
    /// preset seed; heights 1.90 / 1.76 / 1.92 / 1.66 / 1.86 / 1.70 in archetype order). Missing
    /// presenter / out-of-range index or id returns false and logs a warning.
    ///
    /// UNITY-UNVERIFIED (no Editor on this machine): JsonUtility parsing of the file as imported by
    /// Unity, Resources.Load&lt;TextAsset&gt;("Characters/nemeses") (nemeses.json sits in
    /// Assets/_Project/Resources/Characters with a TextScriptImporter .meta).
    /// </summary>
    public static class NemesisVisualLibrary
    {
        /// <summary>Resources path (no extension) of the nemesis look table.</summary>
        public const string ResourcePath = "Characters/nemeses";

        /// <summary>Number of rival bosses (nem_01..nem_06).</summary>
        public const int ExpectedCount = 6;

        /// <summary>Number of Core nemesis archetypes.</summary>
        public const int ArchetypeCount = 6;

        /// <summary>Height override range accepted by NpcCharacterPresenter (metres).</summary>
        public const float MinHeight = 1.50f;
        public const float MaxHeight = 1.95f;

        /// <summary>Core nemesis archetype labels in index order (1:1, slot = index).</summary>
        public static readonly string[] Archetypes = { "kingpin", "fixer", "butcher", "ghost", "warden", "heiress" };

        // Built-in fallback heights per archetype slot (inside each boss's design band).
        private static readonly float[] FallbackHeights = { 1.90f, 1.76f, 1.92f, 1.66f, 1.86f, 1.70f };

        private static LieutenantLook[] _looks;
        private static bool _loaded;
        private static bool _loadWarned;
        private static bool _fromJson;

        /// <summary>Number of looks (6; the code fallback keeps the same count when the JSON is missing).</summary>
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

        /// <summary>Canonical Core id for a 0-based index: "nem_01" .. "nem_06".</summary>
        public static string IdFor(int index)
        {
            return "nem_" + (index + 1).ToString("00", CultureInfo.InvariantCulture);
        }

        /// <summary>0-based index for a Core id ("nem_03" -> 2); -1 when not a nemesis id.</summary>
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

        /// <summary>Core archetype label for the 0-based index (slot = index; wraps for out-of-range indices).</summary>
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

        /// <summary>Look for the 0-based roster index (nem_01 -> 0). False when out of range.</summary>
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

        /// <summary>Look for a Core id ("nem_01" .. "nem_06"). False when unknown / null.</summary>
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
        /// <paramref name="displayName"/> as the nameplate text (Core's boss name; blank keeps the generated
        /// customer name). Call on the inactive NPC root before activation / first EnsureCharacter.
        /// Returns false (with a warning) for a null presenter or a bad index.
        /// </summary>
        public static bool Apply(NpcCharacterPresenter presenter, int index, string displayName)
        {
            try
            {
                if (presenter == null)
                {
                    Debug.LogWarning("[NemesisVisualLibrary] Apply called with a null presenter (index " + index + ")");
                    return false;
                }
                LieutenantLook look;
                if (!TryGet(index, out look))
                {
                    Debug.LogWarning("[NemesisVisualLibrary] no nemesis look for index " + index + " (Count " + Count + ", valid 0.." + (Count - 1) + ")");
                    return false;
                }
                presenter.ConfigureCustom(CharacterArchetype.Customer, look.Seed, displayName ?? string.Empty, look.Height, look.YawOffset);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[NemesisVisualLibrary] Apply failed for index " + index + ": " + ex.GetType().Name + ": " + ex.Message);
                return false;
            }
        }

        /// <summary>Same as Apply but by Core id ("nem_01" .. "nem_06").</summary>
        public static bool ApplyById(NpcCharacterPresenter presenter, string id, string displayName)
        {
            try
            {
                if (presenter == null)
                {
                    Debug.LogWarning("[NemesisVisualLibrary] ApplyById called with a null presenter (id " + (id ?? "null") + ")");
                    return false;
                }
                LieutenantLook look;
                if (!TryGetById(id, out look))
                {
                    Debug.LogWarning("[NemesisVisualLibrary] no nemesis look for id '" + (id ?? "null") + "'");
                    return false;
                }
                presenter.ConfigureCustom(CharacterArchetype.Customer, look.Seed, displayName ?? string.Empty, look.Height, look.YawOffset);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[NemesisVisualLibrary] ApplyById failed for id " + (id ?? "null") + ": " + ex.GetType().Name + ": " + ex.Message);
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
                    NemesisRosterData data = JsonUtility.FromJson<NemesisRosterData>(asset.text);
                    if (data != null && data.nemeses != null && data.nemeses.Length > 0)
                    {
                        result = BuildFromData(data);
                        fromJson = true;
                    }
                    else
                    {
                        WarnLoadOnce("no nemeses in the JSON");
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
            Debug.LogWarning("[NemesisVisualLibrary] " + reason + " — using the built-in 6-look fallback table");
        }

        private static LieutenantLook[] BuildFromData(NemesisRosterData data)
        {
            int n = data.nemeses.Length;
            LieutenantLook[] looks = new LieutenantLook[n];
            for (int i = 0; i < n; i++)
            {
                LieutenantVisualData d = data.nemeses[i];
                if (d == null) d = new LieutenantVisualData();
                LieutenantLook look = new LieutenantLook();
                look.Index = i;
                look.Id = !string.IsNullOrEmpty(d.id) ? d.id : IdFor(i);
                look.Archetype = !string.IsNullOrEmpty(d.archetype) ? d.archetype : Archetypes[i % ArchetypeCount];
                look.Seed = d.seed;
                look.Height = d.height > 0f ? Mathf.Clamp(d.height, MinHeight, MaxHeight) : FallbackHeights[i % ArchetypeCount];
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
                look.Height = FallbackHeights[i % ArchetypeCount];
                look.YawOffset = 0f;
                looks[i] = look;
            }
            return looks;
        }

        // Built-in fallback: 401 + 3*index -> 401, 404, 407, 410, 413, 416 (distinct, parity alternating
        // CustomerB / CustomerA, far from every lieutenant seed 65..246, recruit 5/12/14/25/41 and preset 0).
        private static int FallbackSeed(int index)
        {
            return 401 + index * 3;
        }

        private static float FallbackHeight(int index)
        {
            int slot = ((index % ArchetypeCount) + ArchetypeCount) % ArchetypeCount;
            return FallbackHeights[slot];
        }
    }
}
