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
    /// it paints the recipe palette from the manifest (passed through <see cref="StylizePalette"/>, the
    /// Riot-look value gradient + hue-shifted shadows), sets the family design details, and adjusts only the
    /// part slots those details require so <see cref="CharacterDetails.IsApplicable"/> and
    /// <see cref="CharacterDetailOverlay.IsApplicableOnModel"/> pass on the imported model.
    ///
    /// Riot-look palette rules (style bible; all numbers are public constants below):
    ///   1. Top-to-bottom value gradient as min–max luma constraints (never blind multipliers):
    ///      skin (untouched) stays the brightest value; top &amp; topAccent are the top garment tier
    ///      (topAccent ≥ AccentFloorLuma, top ≥ TopFloorLuma, both ≤ skin − SkinLeadLuma); apron sits between
    ///      top and bottom; bottom is darkened BottomDarkenFraction (15 %) and clamped to top − TopBottomGapLuma;
    ///      shoes are the darkest, clamped into [ShoeFloorLuma, bottom − ShoeBottomGapLuma]; accessory is
    ///      slightly darker than topAccent (AccessoryDropLuma..AccessoryDropLuma + AccessoryBandLuma).
    ///      Hair is untouched.
    ///   2. Hue-shifted shadows: bottom, shoes and accessory never collapse to muddy neutral grey — their hue
    ///      is blended ShadowHueBlend (45 %) toward the family shadow hue (O'Kane 170° bottle-green/teal,
    ///      Beaumont 275° royal plum/indigo, Halloran 45° warm umber) and kept at or above a saturation floor
    ///      (0.18 bottom/accessory, 0.12 shoes); every garment is clamped to the family saturation ceiling
    ///      (0.70 / 0.66 / 0.60) and topAccent has a saturation floor (0.45). Skin and hair are never
    ///      hue-shifted or resaturated.
    /// All of this is pure, deterministic, engine-free hex/HSV math and never throws.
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

        // ---- Riot-look 3D-model colour guide: value ladder + hue-shifted shadow constants ----
        // (public so tests + docs assert the exact style-bible numbers; luma = Rec.709 relative luma
        //  0.2126 R + 0.7152 G + 0.0722 B on 0..1 channels, hue in degrees 0..360, HSV S/V in 0..1.)

        /// <summary>Skin stays the brightest value: skin luma ≥ top/topAccent luma + this lead.</summary>
        public const float SkinLeadLuma = 0.03f;
        /// <summary>Top-tier garment floor for top (lowered automatically when skin is very dark).</summary>
        public const float TopFloorLuma = 0.27f;
        /// <summary>Top-tier garment floor for topAccent (lowered automatically when skin is very dark).</summary>
        public const float AccentFloorLuma = 0.33f;
        /// <summary>Bottom is darkened this fraction (15 %) from its manifest luma before clamping.</summary>
        public const float BottomDarkenFraction = 0.15f;
        /// <summary>Value ladder: luma(top) − luma(bottom) ≥ this gap.</summary>
        public const float TopBottomGapLuma = 0.10f;
        /// <summary>Apron mid: apron luma sits at least this far below top.</summary>
        public const float ApronTopGapLuma = 0.02f;
        /// <summary>Apron mid: apron luma sits at least this far above bottom.</summary>
        public const float ApronBottomGapLuma = 0.02f;
        /// <summary>topAccent is kept at least this far above bottom (light-bottom palettes lift the accent).</summary>
        public const float AccentAboveBottomLuma = 0.04f;
        /// <summary>Accessory is at least this far darker than topAccent ("slightly darker").</summary>
        public const float AccessoryDropLuma = 0.05f;
        /// <summary>Accessory band width: accessory is at most Drop + Band = 0.15 below topAccent.</summary>
        public const float AccessoryBandLuma = 0.10f;
        /// <summary>Lowest accessory luma the band pulls a dark accessory up to.</summary>
        public const float AccessoryMinLuma = 0.18f;
        /// <summary>Shoes are darkened this fraction (32.5 %) from their manifest luma before clamping.</summary>
        public const float ShoeDarkenFraction = 0.325f;
        /// <summary>Shoes never go pure black: luma floor.</summary>
        public const float ShoeFloorLuma = 0.08f;
        /// <summary>Shoes are the darkest garment: at least this far below bottom.</summary>
        public const float ShoeBottomGapLuma = 0.015f;
        /// <summary>Hue blend fraction toward the family shadow hue for bottom / shoes / accessory.</summary>
        public const float ShadowHueBlend = 0.45f;
        /// <summary>Raw saturation below this = neutral: hue snaps straight to the family shadow hue.</summary>
        public const float NeutralSatThreshold = 0.20f;
        /// <summary>Saturation floor for topAccent (cream accents gain a little colour).</summary>
        public const float AccentSatFloor = 0.45f;
        /// <summary>Saturation floor for bottom.</summary>
        public const float BottomSatFloor = 0.18f;
        /// <summary>Saturation floor for accessory.</summary>
        public const float AccessorySatFloor = 0.18f;
        /// <summary>Saturation floor for near-black shoes.</summary>
        public const float ShoeSatFloor = 0.12f;
        /// <summary>Headroom added to saturation floors so 8-bit rounding never drops below the floor.</summary>
        public const float SatFloorEpsilon = 0.01f;

        /// <summary>O'Kane shadow hue: deep bottle-green / teal-blue.</summary>
        public const float OkaneShadowHueDeg = 170f;
        /// <summary>Beaumont shadow hue: royal plum / indigo-violet.</summary>
        public const float BeaumontShadowHueDeg = 275f;
        /// <summary>Halloran shadow hue: warm umber / olive.</summary>
        public const float HalloranShadowHueDeg = 45f;

        /// <summary>Style-bible saturation ceiling, O'Kane.</summary>
        public const float OkaneMaxSaturation = 0.70f;
        /// <summary>Style-bible saturation ceiling, Beaumont.</summary>
        public const float BeaumontMaxSaturation = 0.66f;
        /// <summary>Style-bible saturation ceiling, Halloran.</summary>
        public const float HalloranMaxSaturation = 0.60f;

        // Family detail vocabularies on the imported Char_* models (silhouette language; every DetailTable
        // entry draws only from its family's list — 2-3 details, asymmetric accents preferred).
        // O'Kane = saloon / workwear; Beaumont = tailored / dapper; Halloran = garden / outdoor.
        private static readonly string[] OkaneDetailVocab =
        {
            CharacterDetails.Suspenders, CharacterDetails.BarTowel, CharacterDetails.HipFlask, CharacterDetails.Scarf,
            CharacterDetails.WaistApron, CharacterDetails.NameTag, CharacterDetails.PocketPen, CharacterDetails.PocketPens,
            CharacterDetails.HipRag, CharacterDetails.Earrings
        };
        private static readonly string[] BeaumontDetailVocab =
        {
            CharacterDetails.BowTie, CharacterDetails.Lanyard, CharacterDetails.Scarf, CharacterDetails.Earrings,
            CharacterDetails.PocketPen
        };
        private static readonly string[] HalloranDetailVocab =
        {
            CharacterDetails.Beanie, CharacterDetails.Bandana, CharacterDetails.WaistApron, CharacterDetails.Satchel,
            CharacterDetails.ToolPouch, CharacterDetails.Earrings
        };

        /// <summary>Detail vocabulary (CharacterDetails ids) allowed for a family's Char_* look; empty for unknown.</summary>
        public static string[] DetailVocabularyFor(string familyId)
        {
            switch (familyId)
            {
                case FamilyOkane: return (string[])OkaneDetailVocab.Clone();
                case FamilyBeaumont: return (string[])BeaumontDetailVocab.Clone();
                case FamilyHalloran: return (string[])HalloranDetailVocab.Clone();
                default: return new string[0];
            }
        }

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
            // O'Kane — saloon / workwear: suspenders, bar towel, hip flask, scarf (+ waist apron, name tag, pocket pen(s), hip rag, earrings)
            { "mac_tulley", "suspenders,hip_flask" },
            { "bridie_okane", "name_tag,earrings" },
            { "tessa_mae_keenan", "bar_towel,earrings" },
            { "roz_kavanagh", "waist_apron,hip_flask" },
            { "desmond_okane", "suspenders,pocket_pen,hip_flask" },
            { "jules_corrigan", "scarf,hip_flask" },
            { "hart_winslow", "pocket_pens,hip_flask" },
            { "griff_doyle", "suspenders,hip_flask" },
            { "rosie_quintero", "bar_towel,earrings" },
            { "hattie_brennan", "scarf,hip_flask" },
            { "gwen_corrigan", "waist_apron,earrings" },
            { "lavinia_cross", "scarf,earrings" },

            // Beaumont — tailored / dapper: bow tie, lanyard, scarf, earrings, pocket pen (no hip flask — that is O'Kane saloon kit)
            { "dash_beaumont", "bow_tie,pocket_pen" },
            { "simone_beaumont", "earrings,scarf" },
            { "lorna_bouchard", "earrings,pocket_pen" },
            { "ezra_colton", "lanyard,pocket_pen" },
            { "nicky_trevino", "earrings,bow_tie" },
            { "connie_duchamp", "earrings,pocket_pen" },
            { "milo_fang", "scarf,pocket_pen" },
            { "et_landry", "bow_tie,pocket_pen" },
            { "ruthie_callahan", "earrings,pocket_pen" },
            { "beck_shore", "bow_tie,pocket_pen" },
            { "sylvie_marchand", "earrings,scarf" },
            { "romy_fang", "lanyard,pocket_pen" },

            // Halloran — garden / outdoor: beanie, bandana, waist apron, satchel, tool pouch (+ earrings as asymmetric accent)
            { "wren_halloran", "waist_apron,bandana" },
            { "joe_teller", "beanie,tool_pouch" },
            { "ines_montoya", "beanie,waist_apron" },
            { "sy_mcallister", "beanie,satchel" },
            { "priya_raman", "waist_apron,satchel" },
            { "mo_baptiste", "waist_apron,bandana,tool_pouch" },
            { "tansy_halloran", "bandana,satchel" },
            { "abel_teller", "satchel,tool_pouch" },
            { "trix_salazar", "bandana,earrings" },
            { "tam_weir", "beanie,tool_pouch" },
            { "kiran_raman", "beanie,waist_apron" },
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
        /// palette = manifest palette passed through <see cref="StylizePalette"/> (Riot-look value gradient +
        /// hue-shifted shadows; the raw manifest palette stays available via <see cref="PaletteForModel"/>;
        /// the recipe palette is kept when the manifest is missing), Details = the family design details, and
        /// only the part slots those details need (Top / Apron / Hat / Hair) so every detail passes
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
            if (palette != null) recipe.Palette = StylizePalette(palette, family);

            string details = DetailsFor(NormalizeId(modelKey));
            recipe.Details = details;
            string[] ids = CharacterDetails.Parse(details);
            for (int i = 0; i < ids.Length; i++) MakeDetailApplicable(recipe, ids[i]);
        }

        // ---- Riot-look palette rules: pure hex/HSV math (engine-free, deterministic, never throws) ----

        /// <summary>Rec.709 relative luma (0..1) of a #RRGGBB hex; 0 for null / invalid hex.</summary>
        public static float RelativeLuma(string hex)
        {
            double r, g, b;
            if (!TryRgb(hex, out r, out g, out b)) return 0f;
            return (float)(0.2126 * r + 0.7152 * g + 0.0722 * b);
        }

        /// <summary>HSV of a #RRGGBB hex: hue 0..360, saturation 0..1, value 0..1. False for invalid hex.</summary>
        public static bool TryHsv(string hex, out float hueDeg, out float saturation, out float value)
        {
            double r, g, b;
            if (!TryRgb(hex, out r, out g, out b))
            {
                hueDeg = 0f; saturation = 0f; value = 0f;
                return false;
            }
            double h, s, v;
            RgbToHsv(r, g, b, out h, out s, out v);
            hueDeg = (float)h; saturation = (float)s; value = (float)v;
            return true;
        }

        /// <summary>Shortest angular distance between two hues in degrees (0..180).</summary>
        public static float HueDistance(float hueA, float hueB)
        {
            return (float)Math.Abs(ShortestHueDelta(hueA, hueB));
        }

        /// <summary>Family shadow hue in degrees (O'Kane 170, Beaumont 275, Halloran 45); -1 for unknown family.</summary>
        public static float ShadowHueDegFor(string familyId)
        {
            switch (familyId)
            {
                case FamilyOkane: return OkaneShadowHueDeg;
                case FamilyBeaumont: return BeaumontShadowHueDeg;
                case FamilyHalloran: return HalloranShadowHueDeg;
                default: return -1f;
            }
        }

        /// <summary>Family garment saturation ceiling (O'Kane 0.70, Beaumont 0.66, Halloran 0.60); -1 for unknown family.</summary>
        public static float MaxSaturationFor(string familyId)
        {
            switch (familyId)
            {
                case FamilyOkane: return OkaneMaxSaturation;
                case FamilyBeaumont: return BeaumontMaxSaturation;
                case FamilyHalloran: return HalloranMaxSaturation;
                default: return -1f;
            }
        }

        /// <summary>
        /// Riot-look palette pass: returns a new palette with the top-to-bottom value gradient (value ladder
        /// constants above) and hue-shifted shadows applied to the raw manifest <paramref name="raw"/> palette.
        /// Skin and hair are copied untouched. Unknown family / null raw -> a plain copy (unknown family) or
        /// null (null raw); invalid role hex is left as authored. Pure + deterministic: same input, same hex.
        /// </summary>
        public static CharacterPalette StylizePalette(CharacterPalette raw, string family)
        {
            if (raw == null) return null;
            CharacterPalette result = raw.Clone();
            float shadowHueF = ShadowHueDegFor(family);
            float maxSatF = MaxSaturationFor(family);
            if (shadowHueF < 0f || maxSatF <= 0f) return result;

            double shadowHue = shadowHueF;
            double maxSat = maxSatF;
            double skinLuma = RelativeLuma(raw.skin);
            double tRaw = RelativeLuma(raw.top);
            double aRaw = RelativeLuma(raw.topAccent);
            double bRaw = RelativeLuma(raw.bottom);
            double pRaw = RelativeLuma(raw.apron);
            double shRaw = RelativeLuma(raw.shoes);
            double xRaw = RelativeLuma(raw.accessory);
            if (skinLuma <= 0.0 || tRaw <= 0.0 || aRaw <= 0.0 || bRaw <= 0.0 || pRaw <= 0.0 || shRaw <= 0.0 || xRaw <= 0.0) return result;

            // 1. Value ladder (min-max luma constraints, not blind multipliers).
            double topMax = Math.Max(0.10, skinLuma - SkinLeadLuma);
            double topFloor = Math.Min(TopFloorLuma, topMax);
            double accentFloor = Math.Min(AccentFloorLuma, topMax);

            double topLuma = Clamp(tRaw, topFloor, topMax);
            double bottomLuma = Clamp(bRaw * (1.0 - BottomDarkenFraction), 0.0, Math.Max(0.0, topLuma - TopBottomGapLuma));
            double accentLuma = Clamp(aRaw, accentFloor, topMax);
            accentLuma = Math.Max(accentLuma, Math.Min(topMax, bottomLuma + AccentAboveBottomLuma));
            if (xRaw > accentLuma - AccessoryDropLuma) accentLuma = Math.Min(topMax, xRaw + AccessoryDropLuma);

            double apronLo = bottomLuma + ApronBottomGapLuma;
            double apronHi = Math.Max(apronLo, Math.Min(topLuma - ApronTopGapLuma, accentLuma));
            double apronLuma = Clamp(pRaw, apronLo, apronHi);

            double shoeHi = Math.Max(ShoeFloorLuma, bottomLuma - ShoeBottomGapLuma);
            double shoeLuma = Clamp(shRaw * (1.0 - ShoeDarkenFraction), ShoeFloorLuma, shoeHi);

            double accessoryHi = accentLuma - AccessoryDropLuma;
            double accessoryLo = Math.Min(accessoryHi, Math.Max(AccessoryMinLuma, accentLuma - AccessoryBandLuma));
            double accessoryLuma = Clamp(xRaw, accessoryLo, accessoryHi);

            // 2. Restyle each garment role to its target luma with the family saturation limits; darker roles
            // (bottom, shoes, accessory) additionally shift hue toward the family shadow hue.
            result.top = RestyleRole(raw.top, topLuma, false, 0.0, maxSat, shadowHue);
            result.topAccent = RestyleRole(raw.topAccent, accentLuma, false, AccentSatFloor, maxSat, shadowHue);
            result.apron = RestyleRole(raw.apron, apronLuma, false, 0.0, maxSat, shadowHue);
            result.bottom = RestyleRole(raw.bottom, bottomLuma, true, BottomSatFloor, maxSat, shadowHue);
            result.shoes = RestyleRole(raw.shoes, shoeLuma, true, ShoeSatFloor, maxSat, shadowHue);
            result.accessory = RestyleRole(raw.accessory, accessoryLuma, true, AccessorySatFloor, maxSat, shadowHue);
            return result;
        }

        private static string RestyleRole(string rawHex, double targetLuma, bool shadowShift, double satFloor, double satCeiling, double shadowHueDeg)
        {
            double r, g, b;
            if (!TryRgb(rawHex, out r, out g, out b)) return rawHex;
            double h, s, v;
            RgbToHsv(r, g, b, out h, out s, out v);
            if (shadowShift)
            {
                if (s < NeutralSatThreshold) h = shadowHueDeg;
                else h = NormalizeHue(h + ShortestHueDelta(h, shadowHueDeg) * ShadowHueBlend);
            }
            double floor = satFloor > 0.0 ? Math.Min(satFloor + SatFloorEpsilon, satCeiling) : 0.0;
            s = Clamp(s, floor, satCeiling);
            return HexForLuma(h, s, targetLuma);
        }

        private static string HexForLuma(double h, double s, double targetLuma)
        {
            s = Clamp(s, 0.0, 1.0);
            double lumaUnit = UnitLuma(h, s);
            if (lumaUnit < targetLuma)
            {
                // Saturation too high to reach the target luma at V = 1: pull s down until it fits.
                double lo = 0.0;
                double hi = s;
                for (int i = 0; i < 32; i++)
                {
                    double mid = (lo + hi) * 0.5;
                    if (UnitLuma(h, mid) >= targetLuma) lo = mid; else hi = mid;
                }
                s = lo;
                lumaUnit = UnitLuma(h, s);
            }
            double v = lumaUnit > 1e-9 ? targetLuma / lumaUnit : 0.0;
            v = Clamp(v, 0.0, 1.0);
            double r, g, b;
            HsvToRgb(h, s, v, out r, out g, out b);
            return ToHex(r, g, b);
        }

        private static double UnitLuma(double h, double s)
        {
            double r, g, b;
            HsvToRgb(h, s, 1.0, out r, out g, out b);
            return 0.2126 * r + 0.7152 * g + 0.0722 * b;
        }

        private static bool TryRgb(string hex, out double r, out double g, out double b)
        {
            r = 0.0; g = 0.0; b = 0.0;
            if (!CharacterPalette.IsHex(hex)) return false;
            r = Convert.ToInt32(hex.Substring(1, 2), 16) / 255.0;
            g = Convert.ToInt32(hex.Substring(3, 2), 16) / 255.0;
            b = Convert.ToInt32(hex.Substring(5, 2), 16) / 255.0;
            return true;
        }

        private static void RgbToHsv(double r, double g, double b, out double h, out double s, out double v)
        {
            double max = Math.Max(r, Math.Max(g, b));
            double min = Math.Min(r, Math.Min(g, b));
            double delta = max - min;
            if (delta <= 1e-12) h = 0.0;
            else if (max == r) h = 60.0 * (((g - b) / delta) % 6.0);
            else if (max == g) h = 60.0 * ((b - r) / delta + 2.0);
            else h = 60.0 * ((r - g) / delta + 4.0);
            h = NormalizeHue(h);
            s = max <= 1e-12 ? 0.0 : delta / max;
            v = max;
        }

        private static void HsvToRgb(double h, double s, double v, out double r, out double g, out double b)
        {
            double hh = NormalizeHue(h) / 60.0;
            double c = v * s;
            double x = c * (1.0 - Math.Abs((hh % 2.0) - 1.0));
            double m = v - c;
            double r1, g1, b1;
            if (hh < 1.0) { r1 = c; g1 = x; b1 = 0.0; }
            else if (hh < 2.0) { r1 = x; g1 = c; b1 = 0.0; }
            else if (hh < 3.0) { r1 = 0.0; g1 = c; b1 = x; }
            else if (hh < 4.0) { r1 = 0.0; g1 = x; b1 = c; }
            else if (hh < 5.0) { r1 = x; g1 = 0.0; b1 = c; }
            else { r1 = c; g1 = 0.0; b1 = x; }
            r = r1 + m; g = g1 + m; b = b1 + m;
        }

        private static double NormalizeHue(double h)
        {
            double wrapped = h % 360.0;
            return wrapped < 0.0 ? wrapped + 360.0 : wrapped;
        }

        /// <summary>Signed shortest turn (degrees, -180..180) from <paramref name="fromDeg"/> to <paramref name="toDeg"/>.</summary>
        private static double ShortestHueDelta(double fromDeg, double toDeg)
        {
            double d = (toDeg - fromDeg + 180.0) % 360.0;
            if (d < 0.0) d += 360.0;
            return d - 180.0;
        }

        private static double Clamp(double value, double min, double max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private const string HexDigits = "0123456789ABCDEF";

        private static string ToHex(double r, double g, double b)
        {
            char[] chars = new char[7];
            chars[0] = '#';
            WriteHexByte(chars, 1, r);
            WriteHexByte(chars, 3, g);
            WriteHexByte(chars, 5, b);
            return new string(chars);
        }

        private static void WriteHexByte(char[] chars, int offset, double channel)
        {
            int value = (int)Math.Round(Clamp(channel, 0.0, 1.0) * 255.0);
            if (value < 0) value = 0;
            if (value > 255) value = 255;
            chars[offset] = HexDigits[value >> 4];
            chars[offset + 1] = HexDigits[value & 15];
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
