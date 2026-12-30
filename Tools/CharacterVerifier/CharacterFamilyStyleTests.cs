// Family colour stories + design details + manifest palette parser for the 36 Char_* models
// (CharacterFamilyStyle): roster/family mapping, manifest parsing (real character-models.json),
// family colour identity, look-signature uniqueness, and detail applicability after ApplyToRecipe.
using System;
using System.Collections.Generic;
using System.IO;
using Underlord.Gameplay.Characters;
using UnityEngine;

namespace Underlord.CharacterVerifier
{
    public sealed class CharacterFamilyStyleTests
    {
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
        private static readonly string[] Bonds =
        {
            "griff_doyle", "rosie_quintero", "hattie_brennan", "gwen_corrigan", "lavinia_cross",
            "et_landry", "ruthie_callahan", "beck_shore", "sylvie_marchand", "romy_fang",
            "tansy_halloran", "abel_teller", "trix_salazar", "tam_weir", "kiran_raman", "mel_osei"
        };
        private static readonly string[] Playables = Concat(Concat(OkanePlayable, BeaumontPlayable), HalloranPlayable);

        private static string[] Concat(string[] a, string[] b)
        {
            string[] r = new string[a.Length + b.Length];
            Array.Copy(a, 0, r, 0, a.Length);
            Array.Copy(b, 0, r, a.Length, b.Length);
            return r;
        }

        private static readonly string[] SlotNames =
        {
            "skin", "hair", "top", "topAccent", "apron", "bottom", "shoes", "accessory"
        };

        private static string ManifestJson()
        {
            Check.True(Models.Loaded && !string.IsNullOrEmpty(Models.FilePath), "character-models.json located");
            return File.ReadAllText(Models.FilePath);
        }

        /// <summary>Registers the real manifest as Resources/Characters/character-models (what Unity sees) for one test body.</summary>
        private static void WithManifestRegistered(Action body)
        {
            Resources.Clear();
            Resources.Register(CharacterFamilyStyle.ManifestResourcePath, new TextAsset(ManifestJson()));
            try
            {
                body();
            }
            finally
            {
                Resources.Clear();
            }
        }

        private static void Rgb(string hex, out int r, out int g, out int b)
        {
            Check.True(CharacterPalette.IsHex(hex), "hex is #RRGGBB: " + (hex ?? "null"));
            r = Convert.ToInt32(hex.Substring(1, 2), 16);
            g = Convert.ToInt32(hex.Substring(3, 2), 16);
            b = Convert.ToInt32(hex.Substring(5, 2), 16);
        }

        // Family colour predicates (explicit, simple; every palette in character-models.json passes its own).
        private static bool IsGreenish(string hex)
        {
            int r, g, b; Rgb(hex, out r, out g, out b);
            return g > r && g > b;
        }

        private static bool IsPurpleOrMagenta(string hex)
        {
            int r, g, b; Rgb(hex, out r, out g, out b);
            return r > g && b > g && (r - g) >= 30;
        }

        private static bool IsCrimsonOrRed(string hex)
        {
            int r, g, b; Rgb(hex, out r, out g, out b);
            return r >= 140 && (r - g) >= 60 && (r - b) >= 40;
        }

        private static bool IsMustard(string hex)
        {
            int r, g, b; Rgb(hex, out r, out g, out b);
            return r >= 190 && g >= 140 && b <= 110 && (r - b) >= 80 && (g - b) >= 50;
        }

        // ---------------------------------------------------------------------------------------------
        //  1. family mapping
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Family_RosterMapping_Counts_Titles_Accents()
        {
            Check.Equal(7, OkanePlayable.Length, "okane roster size");
            Check.Equal(7, BeaumontPlayable.Length, "beaumont roster size");
            Check.Equal(6, HalloranPlayable.Length, "halloran roster size");
            Check.Equal(20, Playables.Length, "20 playable ids");
            Check.Equal(16, Bonds.Length, "16 bond ids");

            for (int i = 0; i < OkanePlayable.Length; i++)
            {
                Check.Equal(CharacterFamilyStyle.FamilyOkane, CharacterFamilyStyle.FamilyOf(OkanePlayable[i]), OkanePlayable[i] + " FamilyOf");
                Check.Equal(CharacterFamilyStyle.FamilyOkane, CharacterFamilyStyle.FamilyOfModel("Char_" + OkanePlayable[i]), OkanePlayable[i] + " FamilyOfModel(Char_)");
                Check.Equal(CharacterFamilyStyle.FamilyOkane, CharacterFamilyStyle.FamilyOfModel(OkanePlayable[i]), OkanePlayable[i] + " FamilyOfModel(bare)");
            }
            for (int i = 0; i < BeaumontPlayable.Length; i++)
            {
                Check.Equal(CharacterFamilyStyle.FamilyBeaumont, CharacterFamilyStyle.FamilyOf(BeaumontPlayable[i]), BeaumontPlayable[i] + " FamilyOf");
                Check.Equal(CharacterFamilyStyle.FamilyBeaumont, CharacterFamilyStyle.FamilyOfModel("Char_" + BeaumontPlayable[i]), BeaumontPlayable[i] + " FamilyOfModel(Char_)");
            }
            for (int i = 0; i < HalloranPlayable.Length; i++)
            {
                Check.Equal(CharacterFamilyStyle.FamilyHalloran, CharacterFamilyStyle.FamilyOf(HalloranPlayable[i]), HalloranPlayable[i] + " FamilyOf");
                Check.Equal(CharacterFamilyStyle.FamilyHalloran, CharacterFamilyStyle.FamilyOfModel("Char_" + HalloranPlayable[i]), HalloranPlayable[i] + " FamilyOfModel(Char_)");
            }

            // 16 bonds map to a family (5 okane + 5 beaumont + 6 halloran per the "bond (Main)" rootNotes)
            int[] counts = new int[3];
            for (int i = 0; i < Bonds.Length; i++)
            {
                string fam = CharacterFamilyStyle.FamilyOfModel("Char_" + Bonds[i]);
                Check.True(fam.Length > 0, Bonds[i] + " bond maps to a family");
                Check.Equal(fam, CharacterFamilyStyle.FamilyOfModel(Bonds[i]), Bonds[i] + " bare bond id");
                counts[fam == CharacterFamilyStyle.FamilyOkane ? 0 : fam == CharacterFamilyStyle.FamilyBeaumont ? 1 : 2]++;
            }
            Check.Equal(5, counts[0], "5 O'Kane bonds");
            Check.Equal(5, counts[1], "5 Beaumont bonds");
            Check.Equal(6, counts[2], "6 Halloran bonds");

            // unknown ids
            Check.Equal("", CharacterFamilyStyle.FamilyOf("nobody"), "unknown FamilyOf");
            Check.Equal("", CharacterFamilyStyle.FamilyOf(""), "empty FamilyOf");
            Check.Equal("", CharacterFamilyStyle.FamilyOf(null), "null FamilyOf");
            Check.Equal("", CharacterFamilyStyle.FamilyOfModel("Char_nobody"), "unknown FamilyOfModel");
            Check.Equal("", CharacterFamilyStyle.FamilyOfModel("Player"), "non-Char model key");
            Check.Equal("", CharacterFamilyStyle.FamilyOfModel(null), "null FamilyOfModel");
            Check.Equal("", CharacterFamilyStyle.FamilyOfModel(""), "empty FamilyOfModel");
            // bonds are not playable ids for FamilyOf
            Check.Equal("", CharacterFamilyStyle.FamilyOf("griff_doyle"), "bond is not a playable id");

            // titles + accents
            Check.Equal("O'Kane", CharacterFamilyStyle.FamilyTitle(CharacterFamilyStyle.FamilyOkane), "okane title");
            Check.Equal("Beaumont", CharacterFamilyStyle.FamilyTitle(CharacterFamilyStyle.FamilyBeaumont), "beaumont title");
            Check.Equal("Halloran", CharacterFamilyStyle.FamilyTitle(CharacterFamilyStyle.FamilyHalloran), "halloran title");
            Check.Equal("", CharacterFamilyStyle.FamilyTitle("nope"), "unknown title");
            Check.Equal("", CharacterFamilyStyle.FamilyTitle(null), "null title");

            string[] accents = { CharacterFamilyStyle.AccentHex(CharacterFamilyStyle.FamilyOkane), CharacterFamilyStyle.AccentHex(CharacterFamilyStyle.FamilyBeaumont), CharacterFamilyStyle.AccentHex(CharacterFamilyStyle.FamilyHalloran) };
            HashSet<string> accentSet = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < accents.Length; i++)
            {
                Check.True(CharacterPalette.IsHex(accents[i]) && accents[i][0] == '#', "accent hex #RRGGBB: " + accents[i]);
                Check.True(accentSet.Add(accents[i]), "accent colours distinct: " + accents[i]);
            }
            Check.Equal(3, accentSet.Count, "3 distinct family accent colours");
            Check.Equal("", CharacterFamilyStyle.AccentHex("nope"), "unknown accent");
            Check.Equal("", CharacterFamilyStyle.AccentHex(null), "null accent");
        }

        // ---------------------------------------------------------------------------------------------
        //  2. manifest palette parser (real character-models.json)
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void ManifestPalettes_ParseEveryCharKey_AndFailSafely()
        {
            string json = ManifestJson();
            string[] charKeys = Models.CharKeys;
            Check.Equal(36, charKeys.Length, "36 Char_* keys in the manifest");
            for (int i = 0; i < charKeys.Length; i++)
            {
                string key = charKeys[i];
                CharacterPalette pal;
                Check.True(CharacterFamilyStyle.TryPaletteForModel(key, json, out pal), key + " TryPaletteForModel");
                Check.NotNull(pal, key + " palette non-null");
                Check.Equal(8, CharacterPalette.SlotCount, "8 palette slots");
                Check.True(pal.IsValid(), key + " palette is 8 valid #RRGGBB hexes");
                for (int s = 0; s < CharacterPalette.SlotCount; s++)
                {
                    string slot = SlotNames[s];
                    string manifestHex = Models.PaletteHex(key, slot);
                    if (manifestHex != null)
                    {
                        Check.Equal(manifestHex, pal.Get((PaletteSlot)s), key + " palette." + slot + " matches manifest");
                    }
                    else
                    {
                        Check.Equal(CharacterPresets.CustomerDefaultPalette().Get((PaletteSlot)s), pal.Get((PaletteSlot)s), key + " missing role " + slot + " keeps CustomerDefault fallback");
                    }
                }
                CharacterPalette pal2 = CharacterFamilyStyle.PaletteForModel(key, json);
                Check.NotNull(pal2, key + " PaletteForModel(json)");
                for (int s = 0; s < CharacterPalette.SlotCount; s++)
                {
                    Check.Equal(pal.Get((PaletteSlot)s), pal2.Get((PaletteSlot)s), key + " PaletteForModel equals TryPaletteForModel");
                }
                // bare id resolves to the same palette
                string bare = key.Substring(5);
                CharacterPalette barePal = CharacterFamilyStyle.PaletteForModel(bare, json);
                Check.NotNull(barePal, key + " bare id PaletteForModel");
                Check.Equal(pal.top, barePal.top, key + " bare id top");
            }

            // missing key / null / empty / garbage -> false / null, never throws
            CharacterPalette none;
            Check.False(CharacterFamilyStyle.TryPaletteForModel("Char_nobody", json, out none), "missing key -> false");
            Check.Equal(null, none, "missing key -> null palette");
            Check.Equal(null, CharacterFamilyStyle.PaletteForModel("Char_nobody", json), "missing key -> null");
            Check.Equal(null, CharacterFamilyStyle.PaletteForModel("Char_not_a_key", json), "missing Char_ key -> null");
            // a non-Char manifest key ("Player") parses its own manifest palette if asked directly
            CharacterPalette playerPal = CharacterFamilyStyle.PaletteForModel("Player", json);
            Check.NotNull(playerPal, "Player manifest palette parses");
            Check.Equal(Models.PaletteHex("Player", "top"), playerPal.top, "Player top matches manifest");
            Check.False(CharacterFamilyStyle.TryPaletteForModel(null, json, out none), "null key -> false");
            Check.False(CharacterFamilyStyle.TryPaletteForModel("", json, out none), "empty key -> false");
            Check.False(CharacterFamilyStyle.TryPaletteForModel("Char_mac_tulley", null, out none), "null json -> false");
            Check.False(CharacterFamilyStyle.TryPaletteForModel("Char_mac_tulley", "", out none), "empty json -> false");
            Check.False(CharacterFamilyStyle.TryPaletteForModel("Char_mac_tulley", "{ not json", out none), "garbage json -> false");
            Check.False(CharacterFamilyStyle.TryPaletteForModel("Char_mac_tulley", "{\"key\":\"Char_mac_tulley\"}", out none), "key without palette -> false");
            Check.Equal(null, CharacterFamilyStyle.PaletteForModel(null, json), "null key PaletteForModel");
            Check.Equal(null, CharacterFamilyStyle.PaletteForModel("Char_mac_tulley", null), "null json PaletteForModel");

            // one key's palette is not stolen by a neighbour / partial hex falls back per slot
            string mini = "{\"Char_mac_tulley\":{\"key\":\"Char_mac_tulley\",\"palette\":{\"skin\":\"#112233\",\"hair\":\"bad\",\"top\":\"#445566\",\"accessory\":\"#778899\"}},"
                + "\"Char_bridie_okane\":{\"key\":\"Char_bridie_okane\",\"palette\":{\"skin\":\"#AABBCC\",\"top\":\"#DDEEFF\"}}}";
            CharacterPalette mac;
            Check.True(CharacterFamilyStyle.TryPaletteForModel("Char_mac_tulley", mini, out mac), "mini manifest parses mac");
            Check.Equal("#112233", mac.skin, "mini skin");
            Check.Equal("#445566", mac.top, "mini top");
            Check.Equal("#778899", mac.accessory, "mini accessory");
            CharacterPalette def = CharacterPresets.CustomerDefaultPalette();
            Check.Equal(def.hair, mac.hair, "invalid hair hex falls back to CustomerDefault hair");
            Check.Equal(def.bottom, mac.bottom, "missing bottom role falls back to CustomerDefault bottom");
            Check.Equal(def.topAccent, mac.topAccent, "missing topAccent role falls back");
            CharacterPalette bridie;
            Check.True(CharacterFamilyStyle.TryPaletteForModel("Char_bridie_okane", mini, out bridie), "mini parses bridie");
            Check.Equal("#AABBCC", bridie.skin, "bridie skin from its own block");
            Check.Equal("#DDEEFF", bridie.top, "bridie top from its own block");
        }

        // ---------------------------------------------------------------------------------------------
        //  3. colour stories + distinctness
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void PlayablePalettes_Colourful_FamilyIdentity_UniqueLooks()
        {
            string json = ManifestJson();
            CharacterPalette def = CharacterPresets.CustomerDefaultPalette();
            string[] charKeys = Models.CharKeys;
            Check.Equal(36, charKeys.Length, "36 Char_* keys");

            HashSet<string> looks = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> tops = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < charKeys.Length; i++)
            {
                string key = charKeys[i];
                CharacterPalette pal = CharacterFamilyStyle.PaletteForModel(key, json);
                Check.NotNull(pal, key + " palette");
                string look = pal.skin + "|" + pal.hair + "|" + pal.top + "|" + pal.topAccent + "|" + pal.bottom + "|" + pal.shoes;
                Check.True(looks.Add(look), key + ": look signature unique (" + look + ")");
                tops.Add(pal.top);
            }
            Check.Equal(36, looks.Count, "36 distinct look signatures across Char_*");
            Check.True(tops.Count >= 32, "top colours nearly all different (" + tops.Count + " distinct of 36)");

            for (int i = 0; i < Playables.Length; i++)
            {
                string id = Playables[i];
                string key = "Char_" + id;
                CharacterPalette pal = CharacterFamilyStyle.PaletteForModel(key, json);
                Check.NotNull(pal, key + " palette");
                Check.NotEqual(def.top, pal.top, key + " top differs from CustomerDefault");
                Check.NotEqual(def.topAccent, pal.topAccent, key + " topAccent differs from CustomerDefault");

                string fam = CharacterFamilyStyle.FamilyOf(id);
                if (fam == CharacterFamilyStyle.FamilyOkane)
                {
                    Check.True(IsGreenish(pal.top) || IsGreenish(pal.topAccent), key + " O'Kane green-ish top or accent (" + pal.top + " / " + pal.topAccent + ")");
                }
                else if (fam == CharacterFamilyStyle.FamilyBeaumont)
                {
                    bool purple = IsPurpleOrMagenta(pal.top) || IsPurpleOrMagenta(pal.topAccent);
                    bool red = IsCrimsonOrRed(pal.top) || IsCrimsonOrRed(pal.topAccent);
                    Check.True(purple || red, key + " Beaumont purple/magenta or crimson top or accent (" + pal.top + " / " + pal.topAccent + ")");
                }
                else
                {
                    bool ok = IsGreenish(pal.top) || IsGreenish(pal.topAccent) || IsMustard(pal.top) || IsMustard(pal.topAccent);
                    Check.True(ok, key + " Halloran green/mustard/lime top or accent (" + pal.top + " / " + pal.topAccent + ")");
                }
            }

            // bond palettes also carry their family colour
            for (int i = 0; i < Bonds.Length; i++)
            {
                string id = Bonds[i];
                CharacterPalette pal = CharacterFamilyStyle.PaletteForModel("Char_" + id, json);
                Check.NotNull(pal, id + " bond palette");
                string fam = CharacterFamilyStyle.FamilyOfModel("Char_" + id);
                if (fam == CharacterFamilyStyle.FamilyOkane)
                {
                    Check.True(IsGreenish(pal.top) || IsGreenish(pal.topAccent), id + " bond O'Kane green-ish (" + pal.top + " / " + pal.topAccent + ")");
                }
                else if (fam == CharacterFamilyStyle.FamilyBeaumont)
                {
                    bool purple = IsPurpleOrMagenta(pal.top) || IsPurpleOrMagenta(pal.topAccent);
                    bool red = IsCrimsonOrRed(pal.top) || IsCrimsonOrRed(pal.topAccent);
                    Check.True(purple || red, id + " bond Beaumont purple/crimson (" + pal.top + " / " + pal.topAccent + ")");
                }
                else
                {
                    bool ok = IsGreenish(pal.top) || IsGreenish(pal.topAccent) || IsMustard(pal.top) || IsMustard(pal.topAccent);
                    Check.True(ok, id + " bond Halloran green/mustard (" + pal.top + " / " + pal.topAccent + ")");
                }
            }
            Console.WriteLine("  [family style] 36 looks unique, " + tops.Count + " distinct tops; family checks passed for 20 playables + 16 bonds");
        }

        // ---------------------------------------------------------------------------------------------
        //  4. details + ApplyToRecipe
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Details_AreKnown_ApplicableOnModel_AndApplySetsPalette()
        {
            WithManifestRegistered(DetailsBody);
        }

        private void DetailsBody()
        {
            string json = ManifestJson();
            CharacterPalette def = CharacterPresets.CustomerDefaultPalette();
            string[] all = Concat(Playables, Bonds);
            for (int i = 0; i < all.Length; i++)
            {
                string id = all[i];
                string key = "Char_" + id;
                string details = CharacterFamilyStyle.DetailsFor(id);
                Check.False(string.IsNullOrEmpty(details), id + " has family details");
                Check.Equal(details, CharacterFamilyStyle.DetailsForModel(key), id + " DetailsForModel(Char_) matches DetailsFor");
                Check.Equal(details, CharacterFamilyStyle.DetailsForModel(id), id + " DetailsForModel(bare) matches DetailsFor");
                string[] ids = CharacterDetails.Parse(details);
                Check.InRange(ids.Length, 1, 3, id + " 1-3 details");
                for (int a = 0; a < ids.Length; a++)
                {
                    Check.True(CharacterDetails.IsKnown(ids[a]), id + " detail id known: " + ids[a]);
                    for (int b = a + 1; b < ids.Length; b++)
                    {
                        Check.False(CharacterDetails.Conflicts(ids[a], ids[b]), id + " details do not conflict: " + ids[a] + " / " + ids[b]);
                    }
                }

                CharacterRecipe recipe = CharacterPresets.CustomerDefault();
                CharacterFamilyStyle.ApplyToRecipe(recipe, key);
                Check.NotNull(recipe.Palette, key + " recipe palette");
                Check.NotEqual(def.top, recipe.Palette.top, key + " applied top differs from CustomerDefault");
                Check.NotEqual(def.topAccent, recipe.Palette.topAccent, key + " applied accent differs from CustomerDefault");
                // PaletteForModel stays the raw manifest palette; ApplyToRecipe assigns the Riot-look styled
                // palette (value gradient + hue-shifted shadows) built from it. Skin/hair are untouched.
                CharacterPalette manifestPal = CharacterFamilyStyle.PaletteForModel(key, json);
                CharacterPalette styledPal = CharacterFamilyStyle.StylizePalette(manifestPal, CharacterFamilyStyle.FamilyOfModel(key));
                for (int s = 0; s < CharacterPalette.SlotCount; s++)
                {
                    Check.Equal(styledPal.Get((PaletteSlot)s), recipe.Palette.Get((PaletteSlot)s), key + " applied palette slot = styled manifest palette " + (PaletteSlot)s);
                }
                Check.Equal(manifestPal.skin, recipe.Palette.skin, key + " applied skin = raw manifest skin (untouched)");
                Check.Equal(manifestPal.hair, recipe.Palette.hair, key + " applied hair = raw manifest hair (untouched)");
                Check.Equal(details, recipe.Details, key + " recipe Details set");

                for (int a = 0; a < ids.Length; a++)
                {
                    Check.True(CharacterDetails.IsApplicable(recipe, ids[a]), key + " IsApplicable(" + ids[a] + ") after ApplyToRecipe");
                    Check.True(CharacterDetailOverlay.IsApplicableOnModel(recipe, key, ids[a]), key + " IsApplicableOnModel(" + ids[a] + ") after ApplyToRecipe");
                }
            }

            // unknown ids -> no details
            Check.Equal("", CharacterFamilyStyle.DetailsFor("nobody"), "unknown DetailsFor");
            Check.Equal("", CharacterFamilyStyle.DetailsFor(null), "null DetailsFor");
            Check.Equal("", CharacterFamilyStyle.DetailsForModel("Char_nobody"), "unknown DetailsForModel");
            Check.Equal("", CharacterFamilyStyle.DetailsForModel(null), "null DetailsForModel");
        }

        [Test]
        private void ApplyToRecipe_NullSafe_UnknownUnchanged_BareIdSame_ApronRecipe()
        {
            WithManifestRegistered(ApplyBody);
        }

        private void ApplyBody()
        {
            // null recipe / null key / unknown key never throw and leave the recipe untouched
            CharacterFamilyStyle.ApplyToRecipe(null, "Char_mac_tulley");
            CharacterRecipe r = CharacterPresets.CustomerDefault();
            CharacterRecipe snapshot = r.Clone();
            CharacterFamilyStyle.ApplyToRecipe(r, null);
            Check.True(snapshot.SameAs(r), "null key leaves recipe unchanged");
            CharacterFamilyStyle.ApplyToRecipe(r, "");
            Check.True(snapshot.SameAs(r), "empty key leaves recipe unchanged");
            CharacterFamilyStyle.ApplyToRecipe(r, "Char_nobody");
            Check.True(snapshot.SameAs(r), "unknown Char_ key leaves recipe unchanged");
            CharacterFamilyStyle.ApplyToRecipe(r, "Player");
            Check.True(snapshot.SameAs(r), "non-Char key (Player) leaves recipe unchanged");
            CharacterFamilyStyle.ApplyToRecipe(r, "griff_doyle_unknown");
            Check.True(snapshot.SameAs(r), "unknown bare id leaves recipe unchanged");

            // bare id and Char_ key give the same result
            CharacterRecipe a = CharacterPresets.CustomerDefault();
            CharacterRecipe b = CharacterPresets.CustomerDefault();
            CharacterFamilyStyle.ApplyToRecipe(a, "Char_mac_tulley");
            CharacterFamilyStyle.ApplyToRecipe(b, "mac_tulley");
            Check.True(a.SameAs(b), "ApplyToRecipe(Char_id) == ApplyToRecipe(id)");
            Check.True(a.Validate().Count == 0, "applied recipe validates");

            // a recipe that starts as a suit with a fedora / bun still passes after ApplyToRecipe for every character
            string[] all = Concat(Playables, Bonds);
            for (int i = 0; i < all.Length; i++)
            {
                string key = "Char_" + all[i];
                CharacterRecipe tough = CharacterPresets.Player();
                tough.Top = CharacterPartIds.TopSuit;
                tough.Hat = CharacterPartIds.HatFedora;
                tough.Hair = CharacterPartIds.HairBun;
                tough.Apron = CharacterPartIds.ApronCanvas;
                CharacterRecipe before = tough.Clone();
                CharacterFamilyStyle.ApplyToRecipe(tough, key);
                // palette & details change; nothing outside Palette/Details/Top/Apron/Hat/Hair/Archetype is touched
                Check.Equal(before.Build, tough.Build, key + " Build untouched");
                Check.Equal(before.Head, tough.Head, key + " Head untouched");
                Check.Equal(before.FacialHair, tough.FacialHair, key + " FacialHair untouched");
                Check.Equal(before.Bottom, tough.Bottom, key + " Bottom untouched");
                Check.Equal(before.Shoes, tough.Shoes, key + " Shoes untouched");
                Check.Equal(before.Accessory, tough.Accessory, key + " Accessory untouched");
                Check.Equal(before.DisplayName, tough.DisplayName, key + " DisplayName untouched");
                Check.Equal(before.HeightScale, tough.HeightScale, key + " HeightScale untouched");
                Check.True(tough.Validate().Count == 0, key + " applied tough recipe validates");
                string[] ids = CharacterDetails.Parse(tough.Details);
                for (int d = 0; d < ids.Length; d++)
                {
                    Check.True(CharacterDetails.IsApplicable(tough, ids[d]), key + " tough IsApplicable(" + ids[d] + ")");
                    Check.True(CharacterDetailOverlay.IsApplicableOnModel(tough, key, ids[d]), key + " tough IsApplicableOnModel(" + ids[d] + ")");
                }
            }
        }

        [Test]
        private void ManifestText_ReadsResources_AndIsNullSafe()
        {
            string json = ManifestJson();
            Resources.Clear();
            try
            {
                // nothing registered -> "", null-safe; PaletteForModel(key) -> null
                Check.Equal("", CharacterFamilyStyle.ManifestText(), "no TextAsset -> empty ManifestText");
                Check.Equal(null, CharacterFamilyStyle.PaletteForModel("Char_mac_tulley"), "no TextAsset -> null palette");

                Resources.Register(CharacterFamilyStyle.ManifestResourcePath, new TextAsset(json));
                Check.Equal(json, CharacterFamilyStyle.ManifestText(), "ManifestText reads Resources/Characters/character-models");
                CharacterPalette viaResources = CharacterFamilyStyle.PaletteForModel("Char_wren_halloran");
                Check.NotNull(viaResources, "PaletteForModel(key) via Resources");
                CharacterPalette expected = CharacterFamilyStyle.PaletteForModel("Char_wren_halloran", json);
                Check.Equal(expected.top, viaResources.top, "Resources palette top (raw manifest)");
                Check.Equal(expected.apron, viaResources.apron, "Resources palette apron (raw manifest)");
                Check.Equal(expected.topAccent, viaResources.topAccent, "Resources palette accent (raw manifest)");
                Check.Equal("#B8DC4A", viaResources.top, "wren raw manifest top pinned");
                Check.Equal("#6B5A3A", viaResources.bottom, "wren raw manifest bottom pinned");

                // ApplyToRecipe pulls the manifest palette through Resources and applies the Riot-look gradient
                CharacterRecipe r = CharacterPresets.CustomerDefault();
                CharacterFamilyStyle.ApplyToRecipe(r, "Char_bridie_okane");
                CharacterPalette bridieRaw = CharacterFamilyStyle.PaletteForModel("Char_bridie_okane", json);
                CharacterPalette bridieStyled = CharacterFamilyStyle.StylizePalette(bridieRaw, CharacterFamilyStyle.FamilyOkane);
                Check.Equal("#1FA05A", bridieRaw.top, "bridie raw manifest top pinned");
                Check.Equal(bridieStyled.top, r.Palette.top, "bridie applied top = styled manifest top via Resources");
                Check.NotEqual(bridieRaw.top, r.Palette.top, "bridie applied top is gradient/hue adjusted from raw manifest");
                Check.Equal(bridieStyled.topAccent, r.Palette.topAccent, "applied accent = styled manifest accent");
                Check.Equal(bridieRaw.skin, r.Palette.skin, "bridie applied skin = raw manifest skin (untouched)");
            }
            finally
            {
                Resources.Clear();
            }
        }
    }
}
