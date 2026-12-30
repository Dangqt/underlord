using System;
using System.Collections.Generic;
using UnityEngine;

namespace Underlord.Gameplay.Characters
{
    /// <summary>
    /// Family identity + authored manifest palette for the 36 imported <c>Char_*</c> character models
    /// (20 playable mains + 16 bonds). Three families, three colour stories:
    ///   O'Kane    "Emerald &amp; Whiskey"  — emerald / kelly / bottle green + whiskey amber / gold + cream / oxblood
    ///   Beaumont  "Royal Flush"           — royal purple / plum + crimson / berry + gold + teal / ivory
    ///   Halloran  "Green Thumb"           — leaf / lime green + sunflower mustard + terracotta + sky / denim + cream
    ///
    /// The authored per-character colours live ONLY in Assets/_Project/Resources/Characters/character-models.json
    /// (each key's "palette" object; the FBX materials are the shared placeholders M_CharShared_&lt;role&gt;).
    /// <see cref="TryPaletteForModel"/> parses the 8 palette roles (skin, hair, top, topAccent, apron, bottom,
    /// shoes, accessory) straight from that manifest text with the same scanner style as
    /// BondRosterSpawner.HeightFromManifest — pure string work, engine-free, never throws.
    /// <see cref="ApplyToRecipe"/> is the one call the game (hero select stage, preview, bond NPCs) needs:
    /// it paints the recipe palette from the manifest, sets the family design details, and adjusts only the
    /// part slots those details require so <see cref="CharacterDetails.IsApplicable"/> and
    /// <see cref="CharacterDetailOverlay.IsApplicableOnModel"/> pass on the imported model.
    ///
    /// Deterministic: pure tables + a pure parser (no RNG, no Unity objects beyond Resources.Load of the
    /// manifest TextAsset — never cached, so the string is re-read each call).
    /// </summary>
    public static class CharacterFamilyStyle
    {
        public const string FamilyOkane = "okane";
        public const string FamilyBeaumont = "beaumont";
        public const string FamilyHalloran = "halloran";

        /// <summary>Resources path of the model manifest (Assets/_Project/Resources/Characters/character-models.json).</summary>
        public const string ManifestResourcePath = "Characters/character-models";

        /// <summary>Signature accent colour per family (UI chips, nameplates, select glow): #RRGGBB; "" unknown.</summary>
        public const string OkaneAccentHex = "#2E9E5B";
        public const string BeaumontAccentHex = "#8E44D0";
        public const string HalloranAccentHex = "#7DB33A";

        private const string ModelPrefix = "Char_";

        // ---- roster: 20 playable mains + 16 bonds, grouped by family (manifest key = "Char_" + id) ----

        private static readonly string[] OkanePlayable =
        {
            "mac_tulley", "bridie_okane", "tessa_mae_keenan", "roz_kavanagh", "desmond_okane", "jules_corrigan", "hart_winslow"
        };
        private static readonly string[] BeaumontPlayable =
        {
            "dash_beaumont", "simone_beaumont", "lorna_bouchard", "ezra_colton", "nicky_trevino", "connie_duchamp", "milo_fang"
        };
        private static readonly string[] HalloranPlayable =
        {
            "wren_halloran", "joe_teller", "ines_montoya", "sy_mcallister", "priya_raman", "mo_baptiste"
        };

        // Bonds harmonised to the family of the main they are bonded to (rootNote "X bond (Main)").
        private static readonly string[] OkaneBonds =
        {
            "griff_doyle",       // Ashford bond (Bridie)
            "rosie_quintero",    // Red Mesa bond (Tessa Mae)
            "hattie_brennan",    // Millport bond (Roz)
            "gwen_corrigan",     // Cedar Crest bond (Jules)
            "lavinia_cross"      // Caldera bond (Hart)
        };
        private static readonly string[] BeaumontBonds =
        {
            "et_landry",         // Millport bond (Lorna)
            "ruthie_callahan",   // Timberline bond (Ezra)
            "beck_shore",        // Cedar Crest bond (Nicky)
            "sylvie_marchand",   // Caldera bond (Connie)
            "romy_fang"          // New York bond (Milo)
        };
        private static readonly string[] HalloranBonds =
        {
            "tansy_halloran",    // Timberline bond (Wren)
            "abel_teller",       // Ashford bond (Joe)
            "trix_salazar",      // Millport bond (Ines)
            "tam_weir",          // Timberline bond (Sy)
            "kiran_raman",       // Cedar Crest bond (Priya)
            "mel_osei"           // New York bond (Mo)
        };

        // Family design details (1-3 per character, all valid on the imported Char_* models after
        // ApplyToRecipe's part adjustments). NOTE: the detail overlay's HasFreeHands() is false for
        // Char_* keys, so paper_bag / tote_bag / garden_gloves / wrist_watch are intentionally NEVER
        // listed here — they would be skipped by CharacterDetailOverlay.IsApplicableOnModel.
        private static readonly Dictionary<string, string> DetailTable = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // O'Kane — pub / still: suspenders, bar towel, apron pens, hip flask, scarf, waist apron
            { "mac_tulley", "suspenders,hip_flask" },
            { "bridie_okane", "name_tag,earrings" },
            { "tessa_mae_keenan", "bar_towel,hip_rag" },
            { "roz_kavanagh", "waist_apron,hip_flask" },
            { "desmond_okane", "suspenders,pocket_pen,hip_flask" },
            { "jules_corrigan", "scarf,suspenders" },
            { "hart_winslow", "pocket_pens,hip_flask" },
            { "griff_doyle", "suspenders,hip_flask" },
            { "rosie_quintero", "bar_towel,earrings" },
            { "hattie_brennan", "scarf,hip_flask" },
            { "gwen_corrigan", "waist_apron,earrings" },
            { "lavinia_cross", "scarf,earrings" },

            // Beaumont — casino / turf: bow tie, earrings, pocket pen, lanyard, hip flask, scarf
            { "dash_beaumont", "bow_tie,pocket_pen" },
            { "simone_beaumont", "earrings,scarf" },
            { "lorna_bouchard", "earrings,hip_flask" },
            { "ezra_colton", "lanyard,pocket_pen" },
            { "nicky_trevino", "earrings,bow_tie" },
            { "connie_duchamp", "earrings,pocket_pen" },
            { "milo_fang", "hip_flask,scarf" },
            { "et_landry", "bow_tie,pocket_pen" },
            { "ruthie_callahan", "earrings,hip_flask" },
            { "beck_shore", "bow_tie,pocket_pen" },
            { "sylvie_marchand", "earrings,scarf" },
            { "romy_fang", "lanyard,hip_flask" },

            // Halloran — garden / bud: bandana, beanie, satchel, tool pouch, waist apron, lanyard, name tag
            { "wren_halloran", "waist_apron,bandana" },
            { "joe_teller", "beanie,tool_pouch" },
            { "ines_montoya", "name_tag,pocket_pens,earrings" },
            { "sy_mcallister", "beanie,satchel" },
            { "priya_raman", "lanyard,waist_apron" },
            { "mo_baptiste", "waist_apron,bandana,tool_pouch" },
            { "tansy_halloran", "bandana,satchel" },
            { "abel_teller", "beanie,lanyard" },
            { "trix_salazar", "earrings,pocket_pens" },
            { "tam_weir", "beanie,tool_pouch" },
            { "kiran_raman", "lanyard,tool_pouch" },
            { "mel_osei", "earrings,satchel" }
        };

        // ---- family lookup ----

        /// <summary>Family id ("okane" / "beaumont" / "halloran") of a playable character id; "" when unknown.</summary>
        public static string FamilyOf(string characterId)
        {
            if (string.IsNullOrEmpty(characterId)) return string.Empty;
            string id = characterId.Trim();
            if (id.Length == 0) return string.Empty;
            if (Contains(OkanePlayable, id)) return FamilyOkane;
            if (Contains(BeaumontPlayable, id)) return FamilyBeaumont;
            if (Contains(HalloranPlayable, id)) return FamilyHalloran;
            return string.Empty;
        }

        /// <summary>Family id of a model key ("Char_&lt;id&gt;") or bare character id (20 mains + 16 bonds); "" when unknown.</summary>
        public static string FamilyOfModel(string modelKey)
        {
            if (string.IsNullOrEmpty(modelKey)) return string.Empty;
            string id = NormalizeId(modelKey);
            if (id.Length == 0) return string.Empty;
            if (Contains(OkanePlayable, id) || Contains(OkaneBonds, id)) return FamilyOkane;
            if (Contains(BeaumontPlayable, id) || Contains(BeaumontBonds, id)) return FamilyBeaumont;
            if (Contains(HalloranPlayable, id) || Contains(HalloranBonds, id)) return FamilyHalloran;
            return string.Empty;
        }

        /// <summary>Display title of a family ("O'Kane" / "Beaumont" / "Halloran"); "" when unknown.</summary>
        public static string FamilyTitle(string familyId)
        {
            switch (familyId)
            {
                case FamilyOkane: return "O'Kane";
                case FamilyBeaumont: return "Beaumont";
                case FamilyHalloran: return "Halloran";
                default: return string.Empty;
            }
        }

        /// <summary>Signature colour #RRGGBB of a family; "" when unknown.</summary>
        public static string AccentHex(string familyId)
        {
            switch (familyId)
            {
                case FamilyOkane: return OkaneAccentHex;
                case FamilyBeaumont: return BeaumontAccentHex;
                case FamilyHalloran: return HalloranAccentHex;
                default: return string.Empty;
            }
        }

        /// <summary>Comma-separated CharacterDetails ids for the hero / select look of a character; "" when unknown.</summary>
        public static string DetailsFor(string characterId)
        {
            if (string.IsNullOrEmpty(characterId)) return string.Empty;
            string id = characterId.Trim();
            string details;
            return DetailTable.TryGetValue(id, out details) ? details : string.Empty;
        }

        /// <summary>Comma-separated CharacterDetails ids for "Char_&lt;id&gt;" or a bare character id; "" when unknown.</summary>
        public static string DetailsForModel(string modelKey)
        {
            if (string.IsNullOrEmpty(modelKey)) return string.Empty;
            return DetailsFor(NormalizeId(modelKey));
        }

        // ---- manifest palette (pure string parser over character-models.json) ----

        /// <summary>
        /// Parses the "palette" object of <paramref name="modelKey"/> in <paramref name="manifestJson"/>
        /// (character-models.json text). Reads the 8 palette roles (skin, hair, top, topAccent, apron, bottom,
        /// shoes, accessory); a missing or invalid hex keeps the CustomerDefault value for that slot. Accepts a
        /// "Char_&lt;id&gt;" key or a bare known character id. Returns false when the key / palette is not found;
        /// null / empty inputs return false; never throws.
        /// </summary>
        public static bool TryPaletteForModel(string modelKey, string manifestJson, out CharacterPalette palette)
        {
            palette = null;
            if (string.IsNullOrEmpty(modelKey) || string.IsNullOrEmpty(manifestJson)) return false;
            string key = ManifestKeyFor(modelKey);
            if (key.Length == 0) return false;

            int pos = 0;
            while (true)
            {
                int k = manifestJson.IndexOf("\"key\"", pos, StringComparison.Ordinal);
                if (k < 0) return false;
                int colon = manifestJson.IndexOf(':', k + 5);
                if (colon < 0) return false;
                int q1 = manifestJson.IndexOf('"', colon + 1);
                if (q1 < 0) return false;
                int q2 = manifestJson.IndexOf('"', q1 + 1);
                if (q2 < 0) return false;
                string found = manifestJson.Substring(q1 + 1, q2 - q1 - 1);
                int entryStart = q2 + 1;
                pos = entryStart;
                if (!string.Equals(found, key, StringComparison.Ordinal)) continue;

                int nextKey = manifestJson.IndexOf("\"key\"", pos, StringComparison.Ordinal);
                int p = manifestJson.IndexOf("\"palette\"", pos, StringComparison.Ordinal);
                if (p < 0) return false;
                if (nextKey >= 0 && nextKey < p) return false; // this entry has no palette object
                int pc = manifestJson.IndexOf(':', p + 9);
                if (pc < 0) return false;
                int open = manifestJson.IndexOf('{', pc + 1);
                if (open < 0) return false;
                for (int i = pc + 1; i < open; i++)
                {
                    if (!char.IsWhiteSpace(manifestJson[i])) return false;
                }
                int close = manifestJson.IndexOf('}', open + 1);
                if (close < 0) return false;
                if (nextKey >= 0 && nextKey < close) return false;

                CharacterPalette fallback = CharacterPresets.CustomerDefaultPalette();
                CharacterPalette pal = new CharacterPalette(fallback.skin, fallback.hair, fallback.top, fallback.topAccent,
                    fallback.apron, fallback.bottom, fallback.shoes, fallback.accessory);

                bool anyRole = false;
                int i2 = open + 1;
                while (i2 < close)
                {
                    while (i2 < close && (char.IsWhiteSpace(manifestJson[i2]) || manifestJson[i2] == ',')) i2++;
                    if (i2 >= close) break;
                    if (manifestJson[i2] != '"') break;
                    int k2 = manifestJson.IndexOf('"', i2 + 1);
                    if (k2 < 0 || k2 > close) break;
                    string role = manifestJson.Substring(i2 + 1, k2 - i2 - 1);
                    int c2 = manifestJson.IndexOf(':', k2 + 1);
                    if (c2 < 0 || c2 > close) break;
                    int v1 = manifestJson.IndexOf('"', c2 + 1);
                    if (v1 < 0 || v1 > close) break;
                    int v2 = manifestJson.IndexOf('"', v1 + 1);
                    if (v2 < 0 || v2 > close) break;
                    string hex = manifestJson.Substring(v1 + 1, v2 - v1 - 1);
                    i2 = v2 + 1;

                    PaletteSlot slot;
                    if (!TrySlot(role, out slot)) continue;
                    anyRole = true;
                    if (CharacterPalette.IsHex(hex)) pal.Set(slot, hex);
                }

                if (!anyRole) return false;
                palette = pal;
                return true;
            }
        }

        /// <summary>Parsed manifest palette of <paramref name="modelKey"/>; null when absent / invalid. Never throws.</summary>
        public static CharacterPalette PaletteForModel(string modelKey, string manifestJson)
        {
            CharacterPalette palette;
            if (!TryPaletteForModel(modelKey, manifestJson, out palette)) return null;
            return palette;
        }

        /// <summary>
        /// Text of Resources/Characters/character-models ("", null-safe). Re-read each call: no Unity object
        /// is cached (the TextAsset stays owned by Resources).
        /// </summary>
        public static string ManifestText()
        {
            try
            {
                TextAsset asset = Resources.Load<TextAsset>(ManifestResourcePath);
                if (asset == null || asset.text == null) return string.Empty;
                return asset.text;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        /// <summary>Palette of <paramref name="modelKey"/> from the Resources manifest; null when absent / invalid.</summary>
        public static CharacterPalette PaletteForModel(string modelKey)
        {
            return PaletteForModel(modelKey, ManifestText());
        }

        // ---- recipe helper ----

        /// <summary>
        /// Applies the family style for a Char_* model key (or a bare character id) to <paramref name="recipe"/>:
        /// palette = manifest palette (kept when the manifest is missing), Details = the family design details,
        /// and only the part slots those details need (Top / Apron / Hat / Hair) so every detail passes
        /// CharacterDetails.IsApplicable + CharacterDetailOverlay.IsApplicableOnModel. Null-safe; unknown keys
        /// leave the recipe untouched. Never throws.
        /// </summary>
        public static void ApplyToRecipe(CharacterRecipe recipe, string modelKey)
        {
            if (recipe == null || string.IsNullOrEmpty(modelKey)) return;
            string family = FamilyOfModel(modelKey);
            if (family.Length == 0) return;

            string key = ManifestKeyFor(modelKey);
            CharacterPalette palette = PaletteForModel(key);
            if (palette != null) recipe.Palette = palette;

            string details = DetailsFor(NormalizeId(modelKey));
            recipe.Details = details;
            string[] ids = CharacterDetails.Parse(details);
            for (int i = 0; i < ids.Length; i++) MakeDetailApplicable(recipe, ids[i]);
        }

        /// <summary>Adjusts only the part slot slots a single detail needs to be applicable to the recipe.</summary>
        private static void MakeDetailApplicable(CharacterRecipe recipe, string id)
        {
            switch (id)
            {
                case CharacterDetails.Suspenders:
                    recipe.Top = CharacterPartIds.TopShirt;
                    recipe.Apron = CharacterPartIds.ApronNone;
                    break;
                case CharacterDetails.BowTie:
                    if (recipe.Top != CharacterPartIds.TopShirt && recipe.Top != CharacterPartIds.TopPlaidFlannel)
                    {
                        recipe.Top = CharacterPartIds.TopShirt;
                    }
                    if (recipe.Archetype == CharacterArchetype.Cop) recipe.Archetype = CharacterArchetype.Customer;
                    break;
                case CharacterDetails.PocketPen:
                    if (recipe.Top != CharacterPartIds.TopShirt && recipe.Top != CharacterPartIds.TopPlaidFlannel
                        && recipe.Top != CharacterPartIds.TopDenimJacket)
                    {
                        recipe.Top = CharacterPartIds.TopShirt;
                    }
                    break;
                case CharacterDetails.Beanie:
                    recipe.Hat = CharacterPartIds.HatNone;
                    if (recipe.Hair != CharacterPartIds.HairBaldThin && recipe.Hair != CharacterPartIds.HairShort
                        && recipe.Hair != CharacterPartIds.HairParted && recipe.Hair != CharacterPartIds.HairGreyShort
                        && recipe.Hair != CharacterPartIds.HairPonytail)
                    {
                        recipe.Hair = CharacterPartIds.HairShort;
                    }
                    break;
                case CharacterDetails.WaistApron:
                    recipe.Apron = CharacterPartIds.ApronNone;
                    break;
                case CharacterDetails.NameTag:
                case CharacterDetails.PocketPens:
                case CharacterDetails.ApronShears:
                case CharacterDetails.HipRag:
                case CharacterDetails.BarTowel:
                    recipe.Apron = CharacterPartIds.ApronCanvas;
                    break;
            }
        }

        // ---- helpers ----

        /// <summary>Strips the "Char_" model prefix from a key or id (trimmed; other strings returned trimmed).</summary>
        private static string NormalizeId(string keyOrId)
        {
            if (string.IsNullOrEmpty(keyOrId)) return string.Empty;
            string s = keyOrId.Trim();
            if (s.StartsWith(ModelPrefix, StringComparison.Ordinal)) s = s.Substring(ModelPrefix.Length);
            return s;
        }

        /// <summary>Manifest key form: "Char_" + id for bare known character ids, otherwise the trimmed input.</summary>
        private static string ManifestKeyFor(string modelKey)
        {
            if (string.IsNullOrEmpty(modelKey)) return string.Empty;
            string s = modelKey.Trim();
            if (s.Length == 0) return string.Empty;
            if (s.StartsWith(ModelPrefix, StringComparison.Ordinal)) return s;
            if (FamilyOfModel(s).Length > 0) return ModelPrefix + s;
            return s;
        }

        private static bool TrySlot(string role, out PaletteSlot slot)
        {
            switch (role)
            {
                case "skin": slot = PaletteSlot.Skin; return true;
                case "hair": slot = PaletteSlot.Hair; return true;
                case "top": slot = PaletteSlot.Top; return true;
                case "topAccent": slot = PaletteSlot.TopAccent; return true;
                case "apron": slot = PaletteSlot.Apron; return true;
                case "bottom": slot = PaletteSlot.Bottom; return true;
                case "shoes": slot = PaletteSlot.Shoes; return true;
                case "accessory": slot = PaletteSlot.Accessory; return true;
                default: slot = PaletteSlot.Skin; return false;
            }
        }

        private static bool Contains(string[] values, string id)
        {
            if (values == null || string.IsNullOrEmpty(id)) return false;
            for (int i = 0; i < values.Length; i++)
            {
                if (string.Equals(values[i], id, StringComparison.Ordinal)) return true;
            }
            return false;
        }
    }
}
