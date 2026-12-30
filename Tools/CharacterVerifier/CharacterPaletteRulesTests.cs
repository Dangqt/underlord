// Riot-look palette rules for the 36 imported Char_* character recipes (CharacterFamilyStyle):
// top-to-bottom value gradient (min-max luma ladder), hue-shifted shadows + saturation bounds per
// family, determinism / null-safety, and the family silhouette language (DetailTable vocabulary,
// counts <= 3, overlay compatibility). All 36 manifest palettes are exercised through ApplyToRecipe.
using System;
using System.Collections.Generic;
using System.IO;
using Underlord.Gameplay.Characters;
using UnityEngine;

namespace Underlord.CharacterVerifier
{
    public sealed class CharacterPaletteRulesTests
    {
        private static readonly string[] SlotNames =
        {
            "skin", "hair", "top", "topAccent", "apron", "bottom", "shoes", "accessory"
        };
        private static readonly PaletteSlot[] GarmentSlots =
        {
            PaletteSlot.Top, PaletteSlot.TopAccent, PaletteSlot.Apron, PaletteSlot.Bottom, PaletteSlot.Shoes, PaletteSlot.Accessory
        };
        private static readonly PaletteSlot[] ShadowSlots =
        {
            PaletteSlot.Bottom, PaletteSlot.Shoes, PaletteSlot.Accessory
        };
        private static readonly string[] AsymmetricDetails =
        {
            CharacterDetails.Earrings, CharacterDetails.HipFlask, CharacterDetails.Satchel, CharacterDetails.ToolPouch
        };
        private static readonly string[] ForbiddenOnCharModels =
        {
            CharacterDetails.PaperBag, CharacterDetails.ToteBag, CharacterDetails.GardenGloves, CharacterDetails.WristWatch
        };

        // 8-bit hex rounding moves a computed luma by at most ~0.003 and a hue by a few degrees on dark colours.
        private const float LumaEps = 0.007f;
        private const float SatEps = 0.015f;
        private const float HueEps = 8f;

        private static string ManifestJson()
        {
            Check.True(Models.Loaded && !string.IsNullOrEmpty(Models.FilePath), "character-models.json located");
            return File.ReadAllText(Models.FilePath);
        }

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

        private static float Luma(string hex)
        {
            Check.True(CharacterPalette.IsHex(hex), "valid hex: " + (hex ?? "null"));
            return CharacterFamilyStyle.RelativeLuma(hex);
        }

        private static void Hsv(string hex, out float h, out float s, out float v)
        {
            Check.True(CharacterFamilyStyle.TryHsv(hex, out h, out s, out v), "TryHsv on " + (hex ?? "null"));
        }

        private static CharacterPalette Applied(string key)
        {
            CharacterRecipe recipe = CharacterPresets.CustomerDefault();
            CharacterFamilyStyle.ApplyToRecipe(recipe, key);
            return recipe.Palette;
        }

        private static bool Contains(string[] values, string value)
        {
            for (int i = 0; i < values.Length; i++) if (string.Equals(values[i], value, StringComparison.Ordinal)) return true;
            return false;
        }

        private static bool PaletteEqual(CharacterPalette a, CharacterPalette b)
        {
            if (a == null || b == null) return a == b;
            for (int i = 0; i < CharacterPalette.SlotCount; i++)
            {
                if (!string.Equals(a.Get((PaletteSlot)i), b.Get((PaletteSlot)i), StringComparison.Ordinal)) return false;
            }
            return true;
        }

        // ---------------------------------------------------------------------------------------------
        //  1. style-bible constants + family tables
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Rules_StyleBibleConstants_AndFamilyTables()
        {
            // shadow hues: O'Kane deep bottle-green/teal (~160-180), Beaumont plum/indigo (~265-285), Halloran umber/olive (~30-60)
            Check.InRange(CharacterFamilyStyle.OkaneShadowHueDeg, 160f, 180f, "O'Kane shadow hue in teal/bottle-green range");
            Check.InRange(CharacterFamilyStyle.BeaumontShadowHueDeg, 265f, 285f, "Beaumont shadow hue in plum/indigo range");
            Check.InRange(CharacterFamilyStyle.HalloranShadowHueDeg, 30f, 60f, "Halloran shadow hue in warm umber range");
            Check.Equal(CharacterFamilyStyle.OkaneShadowHueDeg, CharacterFamilyStyle.ShadowHueDegFor(CharacterFamilyStyle.FamilyOkane), "ShadowHueDegFor(okane)");
            Check.Equal(CharacterFamilyStyle.BeaumontShadowHueDeg, CharacterFamilyStyle.ShadowHueDegFor(CharacterFamilyStyle.FamilyBeaumont), "ShadowHueDegFor(beaumont)");
            Check.Equal(CharacterFamilyStyle.HalloranShadowHueDeg, CharacterFamilyStyle.ShadowHueDegFor(CharacterFamilyStyle.FamilyHalloran), "ShadowHueDegFor(halloran)");
            Check.Equal(-1f, CharacterFamilyStyle.ShadowHueDegFor("nope"), "ShadowHueDegFor unknown");
            Check.Equal(-1f, CharacterFamilyStyle.ShadowHueDegFor(null), "ShadowHueDegFor null");
            Check.True(CharacterFamilyStyle.HueDistance(170f, 275f) >= 90f, "O'Kane and Beaumont shadow hues are far apart");
            Check.True(CharacterFamilyStyle.HueDistance(275f, 45f) >= 90f, "Beaumont and Halloran shadow hues are far apart");
            Check.True(CharacterFamilyStyle.HueDistance(170f, 45f) >= 90f, "O'Kane and Halloran shadow hues are far apart");

            // saturation ceilings (style bible) + lookup
            Check.Equal(0.70f, CharacterFamilyStyle.OkaneMaxSaturation, "O'Kane saturation ceiling");
            Check.Equal(0.66f, CharacterFamilyStyle.BeaumontMaxSaturation, "Beaumont saturation ceiling");
            Check.Equal(0.60f, CharacterFamilyStyle.HalloranMaxSaturation, "Halloran saturation ceiling");
            Check.Equal(CharacterFamilyStyle.OkaneMaxSaturation, CharacterFamilyStyle.MaxSaturationFor(CharacterFamilyStyle.FamilyOkane), "MaxSaturationFor(okane)");
            Check.Equal(CharacterFamilyStyle.BeaumontMaxSaturation, CharacterFamilyStyle.MaxSaturationFor(CharacterFamilyStyle.FamilyBeaumont), "MaxSaturationFor(beaumont)");
            Check.Equal(CharacterFamilyStyle.HalloranMaxSaturation, CharacterFamilyStyle.MaxSaturationFor(CharacterFamilyStyle.FamilyHalloran), "MaxSaturationFor(halloran)");
            Check.Equal(-1f, CharacterFamilyStyle.MaxSaturationFor("nope"), "MaxSaturationFor unknown");

            // value ladder deltas
            Check.Equal(0.03f, CharacterFamilyStyle.SkinLeadLuma, "skin lead");
            Check.InRange(CharacterFamilyStyle.TopFloorLuma, 0.24f, 0.30f, "top tier floor");
            Check.InRange(CharacterFamilyStyle.AccentFloorLuma, 0.30f, 0.36f, "accent tier floor");
            Check.InRange(CharacterFamilyStyle.BottomDarkenFraction, 0.10f, 0.20f, "bottom darkened 10-20 %");
            Check.InRange(CharacterFamilyStyle.TopBottomGapLuma, 0.095f, 0.11f, "top-bottom gap ~0.10");
            Check.InRange(CharacterFamilyStyle.ShoeDarkenFraction, 0.25f, 0.40f, "shoes darkened 25-40 %");
            Check.Equal(0.08f, CharacterFamilyStyle.ShoeFloorLuma, "shoe luma floor");
            Check.InRange(CharacterFamilyStyle.ShoeBottomGapLuma, 0.005f, 0.03f, "shoe-bottom gap");
            Check.InRange(CharacterFamilyStyle.ApronTopGapLuma, 0.01f, 0.04f, "apron top gap");
            Check.InRange(CharacterFamilyStyle.ApronBottomGapLuma, 0.01f, 0.04f, "apron bottom gap");
            Check.InRange(CharacterFamilyStyle.AccentAboveBottomLuma, 0.02f, 0.06f, "accent above bottom");
            Check.InRange(CharacterFamilyStyle.AccessoryDropLuma, 0.03f, 0.08f, "accessory drop below accent");
            Check.InRange(CharacterFamilyStyle.AccessoryBandLuma, 0.05f, 0.15f, "accessory band");
            Check.True(CharacterFamilyStyle.AccessoryDropLuma + CharacterFamilyStyle.AccessoryBandLuma <= 0.20f, "accessory stays 'slightly' darker than topAccent");
            Check.InRange(CharacterFamilyStyle.AccessoryMinLuma, 0.15f, 0.22f, "accessory min luma");

            // hue-shift + saturation floors
            Check.InRange(CharacterFamilyStyle.ShadowHueBlend, 0.35f, 0.55f, "hue blend 35-55 %");
            Check.Equal(0.45f, CharacterFamilyStyle.ShadowHueBlend, "hue blend");
            Check.Equal(0.45f, CharacterFamilyStyle.AccentSatFloor, "accent saturation floor");
            Check.Equal(0.18f, CharacterFamilyStyle.BottomSatFloor, "bottom saturation floor");
            Check.Equal(0.18f, CharacterFamilyStyle.AccessorySatFloor, "accessory saturation floor");
            Check.Equal(0.12f, CharacterFamilyStyle.ShoeSatFloor, "shoe saturation floor");
            Check.True(CharacterFamilyStyle.ShoeSatFloor < CharacterFamilyStyle.BottomSatFloor, "near-black shoes keep a lower floor than bottom");
            Check.True(CharacterFamilyStyle.BottomSatFloor < CharacterFamilyStyle.AccentSatFloor, "accent floor above shadow floors");
            Check.InRange(CharacterFamilyStyle.NeutralSatThreshold, 0.10f, 0.25f, "neutral saturation threshold");

            // helpers are safe on garbage
            Check.Equal(0f, CharacterFamilyStyle.RelativeLuma(null), "RelativeLuma(null)");
            Check.Equal(0f, CharacterFamilyStyle.RelativeLuma("nope"), "RelativeLuma(garbage)");
            Check.Equal(0f, CharacterFamilyStyle.RelativeLuma("#ABC"), "RelativeLuma(short)");
            float h, s, v;
            Check.False(CharacterFamilyStyle.TryHsv(null, out h, out s, out v), "TryHsv(null) false");
            Check.False(CharacterFamilyStyle.TryHsv("#12345", out h, out s, out v), "TryHsv(short) false");
            Check.InRange(CharacterFamilyStyle.RelativeLuma("#FFFFFF"), 0.999f, 1.001f, "white luma");
            Check.Equal(0f, CharacterFamilyStyle.RelativeLuma("#000000"), "black luma");
            Check.True(CharacterFamilyStyle.HueDistance(350f, 10f) <= 20.0001f, "HueDistance wraps (350 vs 10 = 20)");
            Check.True(CharacterFamilyStyle.HueDistance(10f, 350f) <= 20.0001f, "HueDistance symmetric");

            // family detail vocabularies: non-empty, known ids only, never the hand-held items Char_* cannot wear
            string[] families = { CharacterFamilyStyle.FamilyOkane, CharacterFamilyStyle.FamilyBeaumont, CharacterFamilyStyle.FamilyHalloran };
            for (int f = 0; f < families.Length; f++)
            {
                string[] vocab = CharacterFamilyStyle.DetailVocabularyFor(families[f]);
                Check.InRange(vocab.Length, 4, 10, families[f] + " detail vocabulary size");
                for (int i = 0; i < vocab.Length; i++)
                {
                    Check.True(CharacterDetails.IsKnown(vocab[i]), families[f] + " vocab id known: " + vocab[i]);
                    Check.False(Contains(ForbiddenOnCharModels, vocab[i]), families[f] + " vocab never lists " + vocab[i]);
                }
                Check.Equal(vocab.Length, new HashSet<string>(vocab).Count, families[f] + " vocab ids unique");
            }
            Check.Equal(0, CharacterFamilyStyle.DetailVocabularyFor("nope").Length, "unknown family vocabulary empty");
            string[] coreOkane = CharacterFamilyStyle.DetailVocabularyFor(CharacterFamilyStyle.FamilyOkane);
            string[] coreBeaumont = CharacterFamilyStyle.DetailVocabularyFor(CharacterFamilyStyle.FamilyBeaumont);
            string[] coreHalloran = CharacterFamilyStyle.DetailVocabularyFor(CharacterFamilyStyle.FamilyHalloran);
            string[] okaneCore = { CharacterDetails.Suspenders, CharacterDetails.BarTowel, CharacterDetails.HipFlask, CharacterDetails.Scarf };
            string[] beaumontCore = { CharacterDetails.BowTie, CharacterDetails.Lanyard, CharacterDetails.Scarf, CharacterDetails.Earrings, CharacterDetails.PocketPen };
            string[] halloranCore = { CharacterDetails.Beanie, CharacterDetails.Bandana, CharacterDetails.WaistApron, CharacterDetails.Satchel, CharacterDetails.ToolPouch };
            for (int i = 0; i < okaneCore.Length; i++) Check.True(Contains(coreOkane, okaneCore[i]), "O'Kane vocab has signature " + okaneCore[i]);
            for (int i = 0; i < beaumontCore.Length; i++) Check.True(Contains(coreBeaumont, beaumontCore[i]), "Beaumont vocab has signature " + beaumontCore[i]);
            for (int i = 0; i < halloranCore.Length; i++) Check.True(Contains(coreHalloran, halloranCore[i]), "Halloran vocab has signature " + halloranCore[i]);
            // vocabulary flavour stays distinct: no hip flask in Beaumont, no beanie/bow tie cross-over
            Check.False(Contains(coreBeaumont, CharacterDetails.HipFlask), "Beaumont vocabulary has no saloon hip flask");
            Check.False(Contains(coreBeaumont, CharacterDetails.Beanie), "Beaumont vocabulary has no garden beanie");
            Check.False(Contains(coreHalloran, CharacterDetails.BowTie), "Halloran vocabulary has no bow tie");
            Check.False(Contains(coreOkane, CharacterDetails.BowTie), "O'Kane vocabulary has no bow tie");
        }

        // ---------------------------------------------------------------------------------------------
        //  2. value gradient across all 36 applied palettes
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void ValueGradient_All36_ApplyToRecipe_Holds()
        {
            WithManifestRegistered(ValueGradientBody);
        }

        private void ValueGradientBody()
        {
            string json = ManifestJson();
            string[] keys = Models.CharKeys;
            Check.Equal(36, keys.Length, "36 Char_* keys");
            int checkedRoles = 0;
            for (int k = 0; k < keys.Length; k++)
            {
                string key = keys[k];
                CharacterPalette raw = CharacterFamilyStyle.PaletteForModel(key, json);
                Check.NotNull(raw, key + " raw manifest palette (PaletteForModel stays raw)");
                CharacterPalette pal = Applied(key);
                Check.NotNull(pal, key + " applied palette");
                Check.True(pal.IsValid(), key + " applied palette is 8 valid hexes");

                // skin + hair untouched; skin stays the brightest value overall
                Check.Equal(raw.skin, pal.skin, key + " skin untouched");
                Check.Equal(raw.hair, pal.hair, key + " hair untouched");
                float ls = Luma(pal.skin);
                float lt = Luma(pal.top);
                float la = Luma(pal.topAccent);
                float lp = Luma(pal.apron);
                float lb = Luma(pal.bottom);
                float lsh = Luma(pal.shoes);
                float lx = Luma(pal.accessory);

                Check.True(ls >= la + CharacterFamilyStyle.SkinLeadLuma - LumaEps, key + " skin brightest: skin ≥ topAccent + SkinLeadLuma (" + ls.ToString("0.###") + " vs " + la.ToString("0.###") + ")");
                Check.True(ls >= lt + CharacterFamilyStyle.SkinLeadLuma - LumaEps, key + " skin brightest: skin ≥ top + SkinLeadLuma (" + ls.ToString("0.###") + " vs " + lt.ToString("0.###") + ")");
                for (int g = 0; g < GarmentSlots.Length; g++)
                {
                    float lg = Luma(pal.Get(GarmentSlots[g]));
                    Check.True(ls > lg + 0.01f, key + " skin brighter than garment " + SlotNames[(int)GarmentSlots[g]]);
                }

                // top tier: top and topAccent are the brightest garment values (floors lowered only when skin is very dark)
                float topMax = Math.Max(0.10f, ls - CharacterFamilyStyle.SkinLeadLuma);
                float topFloor = Math.Min(CharacterFamilyStyle.TopFloorLuma, topMax);
                float accentFloor = Math.Min(CharacterFamilyStyle.AccentFloorLuma, topMax);
                Check.True(lt >= topFloor - LumaEps, key + " top ≥ effective top floor");
                Check.True(la >= accentFloor - LumaEps, key + " topAccent ≥ effective accent floor");
                Check.True(la >= CharacterFamilyStyle.AccentFloorLuma - LumaEps || la >= topMax - LumaEps - 0.005f, key + " topAccent either at AccentFloorLuma or capped by skin");
                // top ≥ apron/bottom/shoes; topAccent ≥ every other garment (accessory is anchored to topAccent,
                // so on dark-top characters it may sit between top and topAccent)
                for (int g = 0; g < GarmentSlots.Length; g++)
                {
                    PaletteSlot slot = GarmentSlots[g];
                    if (slot == PaletteSlot.Top || slot == PaletteSlot.TopAccent) continue;
                    float lg = Luma(pal.Get(slot));
                    if (slot != PaletteSlot.Accessory)
                    {
                        Check.True(lt >= lg - 0.004f, key + " top ≥ " + SlotNames[(int)slot]);
                    }
                    Check.True(la >= lg - 0.004f, key + " topAccent ≥ " + SlotNames[(int)slot]);
                }

                // top vs bottom: luma(top) >= luma(bottom) + 0.09 (constant 0.10)
                Check.True(lt >= lb + 0.09f, key + " luma(top) ≥ luma(bottom) + 0.09 (" + lt.ToString("0.###") + " vs " + lb.ToString("0.###") + ")");
                Check.True(lt >= lb + CharacterFamilyStyle.TopBottomGapLuma - LumaEps, key + " top-bottom gap = TopBottomGapLuma");

                // apron mid: bottom < apron < top and apron ≤ topAccent
                Check.True(lp >= lb + CharacterFamilyStyle.ApronBottomGapLuma - LumaEps, key + " apron above bottom");
                Check.True(lp <= lt - CharacterFamilyStyle.ApronTopGapLuma + LumaEps, key + " apron below top");
                Check.True(lp <= la + 0.004f, key + " apron ≤ topAccent");

                // accessory slightly darker than topAccent
                Check.True(lx <= la - CharacterFamilyStyle.AccessoryDropLuma + LumaEps, key + " accessory ≤ topAccent − AccessoryDropLuma");
                Check.True(lx >= la - CharacterFamilyStyle.AccessoryDropLuma - CharacterFamilyStyle.AccessoryBandLuma - LumaEps, key + " accessory within the band below topAccent");

                // bottom darkened 15 % from manifest, clamped down to top − 0.10
                float rawBottom = Luma(raw.bottom);
                float bottomDarkened = rawBottom * (1f - CharacterFamilyStyle.BottomDarkenFraction);
                Check.True(lb <= bottomDarkened + LumaEps, key + " bottom at least BottomDarkenFraction darker than manifest (" + lb.ToString("0.###") + " vs raw " + rawBottom.ToString("0.###") + ")");
                Check.True(lb >= Math.Min(bottomDarkened, lt - CharacterFamilyStyle.TopBottomGapLuma) - LumaEps - 0.004f, key + " bottom not darker than the clamp min(0.85·raw, top − 0.10)");

                // shoes darkest: luma floor ~0.08, below bottom, below every garment, 32.5 % darker (floor wins for near-black)
                float rawShoes = Luma(raw.shoes);
                Check.True(lsh >= CharacterFamilyStyle.ShoeFloorLuma - 0.004f, key + " shoes luma floor ≥ ~0.08 (" + lsh.ToString("0.###") + ")");
                Check.True(lsh <= lb - 0.008f, key + " shoes below bottom (" + lsh.ToString("0.###") + " vs " + lb.ToString("0.###") + ")");
                for (int g = 0; g < GarmentSlots.Length; g++)
                {
                    PaletteSlot slot = GarmentSlots[g];
                    float lg = Luma(pal.Get(slot));
                    Check.True(lsh <= lg + 0.002f, key + " shoes darkest garment (shoes " + lsh.ToString("0.###") + " vs " + SlotNames[(int)slot] + " " + lg.ToString("0.###") + ")");
                }
                float shoeTarget = rawShoes * (1f - CharacterFamilyStyle.ShoeDarkenFraction);
                Check.True(lsh <= shoeTarget + LumaEps || lsh <= CharacterFamilyStyle.ShoeFloorLuma + 0.004f, key + " shoes at least ShoeDarkenFraction darker unless at the luma floor");
                Check.True(lsh <= rawShoes * 0.90f + 0.004f, key + " shoes at least ~10 % darker than manifest");

                checkedRoles += 6;
            }
            Console.WriteLine("  [palette rules] value gradient holds on 36 applied palettes (" + checkedRoles + " garment roles)");
        }

        // ---------------------------------------------------------------------------------------------
        //  3. hue-shifted shadows + saturation bounds across all 36 applied palettes
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void HueShiftedShadows_SaturationBounds_All36()
        {
            WithManifestRegistered(HueShiftBody);
        }

        private void HueShiftBody()
        {
            string json = ManifestJson();
            string[] keys = Models.CharKeys;
            Check.Equal(36, keys.Length, "36 Char_* keys");
            int shifted = 0;
            int snapped = 0;
            for (int k = 0; k < keys.Length; k++)
            {
                string key = keys[k];
                string family = CharacterFamilyStyle.FamilyOfModel(key);
                float shadowHue = CharacterFamilyStyle.ShadowHueDegFor(family);
                float maxSat = CharacterFamilyStyle.MaxSaturationFor(family);
                Check.True(shadowHue >= 0f && maxSat > 0f, key + " family rules exist for " + family);
                CharacterPalette raw = CharacterFamilyStyle.PaletteForModel(key, json);
                CharacterPalette pal = Applied(key);

                // skin/hair never hue-shifted or resaturated
                Check.Equal(raw.skin, pal.skin, key + " skin never hue-shifted");
                Check.Equal(raw.hair, pal.hair, key + " hair never hue-shifted");

                // every garment role is clamped to the family saturation ceiling
                for (int g = 0; g < GarmentSlots.Length; g++)
                {
                    string hex = pal.Get(GarmentSlots[g]);
                    float h, s, v;
                    Hsv(hex, out h, out s, out v);
                    Check.True(s <= maxSat + SatEps, key + " " + SlotNames[(int)GarmentSlots[g]] + " saturation " + s.ToString("0.###") + " ≤ family ceiling " + maxSat.ToString("0.###"));
                }

                // floors: accent ≥ 0.45, bottom/accessory ≥ 0.18, shoes ≥ 0.12
                float ah, asat, av;
                Hsv(pal.topAccent, out ah, out asat, out av);
                Check.True(asat >= CharacterFamilyStyle.AccentSatFloor - SatEps, key + " topAccent saturation ≥ " + CharacterFamilyStyle.AccentSatFloor + " (got " + asat.ToString("0.###") + ")");
                float bh, bsat, bv;
                Hsv(pal.bottom, out bh, out bsat, out bv);
                Check.True(bsat >= CharacterFamilyStyle.BottomSatFloor - SatEps, key + " bottom saturation ≥ " + CharacterFamilyStyle.BottomSatFloor + " (got " + bsat.ToString("0.###") + ")");
                float xh, xsat, xv;
                Hsv(pal.accessory, out xh, out xsat, out xv);
                Check.True(xsat >= CharacterFamilyStyle.AccessorySatFloor - SatEps, key + " accessory saturation ≥ " + CharacterFamilyStyle.AccessorySatFloor + " (got " + xsat.ToString("0.###") + ")");
                float shh, shsat, shv;
                Hsv(pal.shoes, out shh, out shsat, out shv);
                Check.True(shsat >= CharacterFamilyStyle.ShoeSatFloor - SatEps, key + " shoes saturation ≥ " + CharacterFamilyStyle.ShoeSatFloor + " (got " + shsat.ToString("0.###") + ")");

                // bottom / shoes / accessory: hue moved toward (or snapped to) the family shadow hue
                for (int r = 0; r < ShadowSlots.Length; r++)
                {
                    PaletteSlot slot = ShadowSlots[r];
                    string role = SlotNames[(int)slot];
                    string rawHex = raw.Get(slot);
                    string outHex = pal.Get(slot);
                    float hr, sr, vr, ho, so, vo;
                    Hsv(rawHex, out hr, out sr, out vr);
                    Hsv(outHex, out ho, out so, out vo);
                    float dIn = CharacterFamilyStyle.HueDistance(hr, shadowHue);
                    float dOut = CharacterFamilyStyle.HueDistance(ho, shadowHue);
                    if (sr < CharacterFamilyStyle.NeutralSatThreshold - 0.005f)
                    {
                        // neutral raw colour (muddy grey/brown): hue snaps to the family shadow hue
                        Check.True(dOut <= 20f, key + " " + role + " neutral raw hue snaps to family shadow hue " + shadowHue + " (got " + ho.ToString("0.#") + "°, distance " + dOut.ToString("0.#") + "°)");
                        snapped++;
                    }
                    else
                    {
                        // authored hue is kept readable but blended toward the shadow hue (45 % design blend)
                        Check.True(dOut <= dIn + HueEps, key + " " + role + " hue does not move away from family shadow hue (raw " + hr.ToString("0.#") + "°, out " + ho.ToString("0.#") + "°, shadow " + shadowHue + "°)");
                        if (dIn >= 20f)
                        {
                            Check.True(dOut <= dIn * 0.80f + HueEps, key + " " + role + " hue moved meaningfully toward family shadow hue (dIn " + dIn.ToString("0.#") + "°, dOut " + dOut.ToString("0.#") + "°)");
                        }
                        shifted++;
                    }
                }
            }
            Console.WriteLine("  [palette rules] hue-shifted shadows: " + shifted + " blended toward family shadow hue, " + snapped + " neutral snaps");
        }

        // ---------------------------------------------------------------------------------------------
        //  4. determinism + null / unknown / invalid safety
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Determinism_NullSafe_UnknownFamily_AndInvalidRoles()
        {
            WithManifestRegistered(DeterminismBody);
        }

        private void DeterminismBody()
        {
            string json = ManifestJson();
            string[] keys = Models.CharKeys;
            for (int k = 0; k < keys.Length; k++)
            {
                string key = keys[k];
                CharacterRecipe a = CharacterPresets.CustomerDefault();
                CharacterRecipe b = CharacterPresets.CustomerDefault();
                CharacterFamilyStyle.ApplyToRecipe(a, key);
                CharacterFamilyStyle.ApplyToRecipe(b, key);
                Check.True(a.SameAs(b), key + " two ApplyToRecipe calls give identical recipes");
                CharacterPalette raw = CharacterFamilyStyle.PaletteForModel(key, json);
                string family = CharacterFamilyStyle.FamilyOfModel(key);
                CharacterPalette s1 = CharacterFamilyStyle.StylizePalette(raw, family);
                CharacterPalette s2 = CharacterFamilyStyle.StylizePalette(raw, family);
                Check.True(PaletteEqual(s1, s2), key + " StylizePalette deterministic");
                Check.True(PaletteEqual(a.Palette, s1), key + " ApplyToRecipe palette = StylizePalette(manifest palette)");
                // the raw manifest palette is never mutated by the stylize pass
                CharacterPalette rawAgain = CharacterFamilyStyle.PaletteForModel(key, json);
                Check.True(PaletteEqual(rawAgain, raw), key + " manifest palette unchanged after styling");
                // calling StylizePalette on an already styled palette is stable (idempotent within 1 luma/hue step is not required, but it must not throw)
                CharacterPalette again = CharacterFamilyStyle.StylizePalette(s1, family);
                Check.NotNull(again, key + " restyling a styled palette returns a palette");
                Check.True(again.IsValid(), key + " restyled palette valid");
            }

            // unknown family: StylizePalette returns an unchanged copy
            CharacterPalette macRaw = CharacterFamilyStyle.PaletteForModel("Char_mac_tulley", json);
            CharacterPalette unknownFamily = CharacterFamilyStyle.StylizePalette(macRaw, "nope");
            Check.NotNull(unknownFamily, "StylizePalette unknown family non-null");
            Check.True(PaletteEqual(macRaw, unknownFamily), "StylizePalette unknown family leaves palette unchanged");
            Check.False(ReferenceEquals(macRaw, unknownFamily), "StylizePalette returns a copy");
            Check.Equal(null, CharacterFamilyStyle.StylizePalette(null, CharacterFamilyStyle.FamilyOkane), "StylizePalette(null) -> null");
            Check.Equal(null, CharacterFamilyStyle.StylizePalette(null, null), "StylizePalette(null, null) -> null");
            Check.True(PaletteEqual(macRaw, CharacterFamilyStyle.StylizePalette(macRaw, null)), "StylizePalette null family unchanged");

            // unknown key leaves the recipe untouched (including palette)
            CharacterRecipe untouched = CharacterPresets.CustomerDefault();
            CharacterRecipe snapshot = untouched.Clone();
            CharacterFamilyStyle.ApplyToRecipe(untouched, "Char_nobody");
            Check.True(snapshot.SameAs(untouched), "unknown key leaves recipe untouched");
            CharacterFamilyStyle.ApplyToRecipe(untouched, "Player");
            Check.True(snapshot.SameAs(untouched), "non-Char key leaves recipe untouched");
            CharacterFamilyStyle.ApplyToRecipe(null, "Char_mac_tulley");

            // invalid role hex stays as authored; other roles still style; never throws
            CharacterPalette broken = new CharacterPalette("#D9A17C", "#3A2A1E", "bad", "#D98E2B", "#5A4A3A", "#2E3B33", "#3A2A20", "#8C2F2A");
            CharacterPalette bstyled = CharacterFamilyStyle.StylizePalette(broken, CharacterFamilyStyle.FamilyOkane);
            Check.NotNull(bstyled, "broken palette styled");
            Check.Equal("bad", bstyled.top, "invalid role hex left as authored");
            Check.Equal("#D9A17C", bstyled.skin, "broken palette skin untouched");
            Check.True(CharacterPalette.IsHex(bstyled.bottom), "broken palette other roles still valid hex");
            CharacterPalette allBad = new CharacterPalette("x", "y", "z", "a", "b", "c", "d", "e");
            CharacterPalette allBadStyled = CharacterFamilyStyle.StylizePalette(allBad, CharacterFamilyStyle.FamilyBeaumont);
            Check.Equal("z", allBadStyled.top, "all-invalid palette returns authored strings unchanged");

            // hardcoded representative before/after (mac_tulley = O'Kane, dash_beaumont = Beaumont, wren_halloran = Halloran)
            CharacterPalette mac = Applied("Char_mac_tulley");
            Check.Equal("#1F6B4A", macRaw.top, "mac raw top pinned");
            Check.Equal("#2E3B33", macRaw.bottom, "mac raw bottom pinned");
            Check.Equal("#3A2A20", macRaw.shoes, "mac raw shoes pinned");
            Check.Equal("#8C2F2A", macRaw.accessory, "mac raw accessory pinned");
            Check.NotEqual(macRaw.top, mac.top, "mac top adjusted");
            Check.NotEqual(macRaw.bottom, mac.bottom, "mac bottom adjusted");
            Check.NotEqual(macRaw.shoes, mac.shoes, "mac shoes adjusted");
            Check.NotEqual(macRaw.accessory, mac.accessory, "mac accessory adjusted");
            CharacterPalette dashRaw = CharacterFamilyStyle.PaletteForModel("Char_dash_beaumont", json);
            CharacterPalette dash = Applied("Char_dash_beaumont");
            Check.Equal("#5B2A9E", dashRaw.top, "dash raw top pinned");
            Check.Equal("#3A1E6E", dashRaw.bottom, "dash raw bottom pinned");
            Check.Equal("#1D1B19", dashRaw.shoes, "dash raw shoes pinned");
            Check.Equal("#B0263C", dashRaw.accessory, "dash raw accessory pinned");
            CharacterPalette wrenRaw = CharacterFamilyStyle.PaletteForModel("Char_wren_halloran", json);
            CharacterPalette wren = Applied("Char_wren_halloran");
            Check.Equal("#B8DC4A", wrenRaw.top, "wren raw top pinned");
            Check.Equal("#6B5A3A", wrenRaw.bottom, "wren raw bottom pinned");
            Check.Equal("#5A4532", wrenRaw.shoes, "wren raw shoes pinned");
            Check.Equal("#4E6B2C", wrenRaw.apron, "wren raw apron pinned");
            Console.WriteLine("  [palette rules] before/after mac_tulley top " + macRaw.top + "->" + mac.top + ", bottom " + macRaw.bottom + "->" + mac.bottom + ", shoes " + macRaw.shoes + "->" + mac.shoes + ", accessory " + macRaw.accessory + "->" + mac.accessory);
            Console.WriteLine("  [palette rules] before/after dash_beaumont top " + dashRaw.top + "->" + dash.top + ", bottom " + dashRaw.bottom + "->" + dash.bottom + ", shoes " + dashRaw.shoes + "->" + dash.shoes + ", accessory " + dashRaw.accessory + "->" + dash.accessory);
            Console.WriteLine("  [palette rules] before/after wren_halloran top " + wrenRaw.top + "->" + wren.top + ", apron " + wrenRaw.apron + "->" + wren.apron + ", bottom " + wrenRaw.bottom + "->" + wren.bottom + ", shoes " + wrenRaw.shoes + "->" + wren.shoes);
        }

        // ---------------------------------------------------------------------------------------------
        //  5. DetailTable: family silhouette language, 2-3 details, overlay compatibility
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void DetailTable_FamilySilhouetteLanguage_Vocab_Counts_Overlay()
        {
            WithManifestRegistered(DetailTableBody);
        }

        private void DetailTableBody()
        {
            string[] keys = Models.CharKeys;
            Check.Equal(36, keys.Length, "36 Char_* keys");
            Dictionary<string, int> asymmetric = new Dictionary<string, int>(StringComparer.Ordinal);
            Dictionary<string, int> usage = new Dictionary<string, int>(StringComparer.Ordinal);
            string[] families = { CharacterFamilyStyle.FamilyOkane, CharacterFamilyStyle.FamilyBeaumont, CharacterFamilyStyle.FamilyHalloran };
            for (int f = 0; f < families.Length; f++) asymmetric[families[f]] = 0;
            int entries = 0;
            for (int k = 0; k < keys.Length; k++)
            {
                string key = keys[k];
                string id = key.Substring(5);
                string family = CharacterFamilyStyle.FamilyOfModel(key);
                Check.True(family.Length > 0, key + " has a family");
                string[] vocab = CharacterFamilyStyle.DetailVocabularyFor(family);
                string[] ids = CharacterDetails.Parse(CharacterFamilyStyle.DetailsFor(id));
                Check.InRange(ids.Length, 2, 3, key + " uses 2-3 details (never 4+, never 0)");
                Check.Equal(ids.Length, new HashSet<string>(ids).Count, key + " has no duplicate detail ids");

                CharacterRecipe recipe = CharacterPresets.CustomerDefault();
                CharacterFamilyStyle.ApplyToRecipe(recipe, key);
                Check.Equal(CharacterFamilyStyle.DetailsFor(id), recipe.Details, key + " recipe carries the table details");
                bool hasAsymmetric = false;
                for (int a = 0; a < ids.Length; a++)
                {
                    string d = ids[a];
                    Check.True(CharacterDetails.IsKnown(d), key + " detail id known: " + d);
                    Check.True(Contains(vocab, d), key + " detail '" + d + "' belongs to the " + family + " silhouette vocabulary");
                    Check.False(Contains(ForbiddenOnCharModels, d), key + " never lists overlay-incompatible hand item '" + d + "'");
                    Check.True(CharacterDetails.IsApplicable(recipe, d), key + " IsApplicable(" + d + ") after ApplyToRecipe");
                    Check.True(CharacterDetailOverlay.IsApplicableOnModel(recipe, key, d), key + " IsApplicableOnModel(" + d + ") after ApplyToRecipe");
                    if (Contains(AsymmetricDetails, d))
                    {
                        hasAsymmetric = true;
                        int prev;
                        usage.TryGetValue(d, out prev);
                        usage[d] = prev + 1;
                    }
                    for (int b = a + 1; b < ids.Length; b++)
                    {
                        Check.False(CharacterDetails.Conflicts(ids[a], ids[b]), key + " details do not conflict: " + ids[a] + " / " + ids[b]);
                    }
                }
                if (hasAsymmetric) asymmetric[family] = asymmetric[family] + 1;
                entries++;
            }
            Check.Equal(36, entries, "36 DetailTable entries reviewed");
            // every family prefers asymmetric accents on a good share of its cast
            for (int f = 0; f < families.Length; f++)
            {
                Check.True(asymmetric[families[f]] >= 4, families[f] + " has asymmetric accents on at least 4 characters (got " + asymmetric[families[f]] + ")");
            }
            // all four asymmetric accent IDs are actually used on the imported models
            for (int i = 0; i < AsymmetricDetails.Length; i++)
            {
                Check.True(usage.ContainsKey(AsymmetricDetails[i]) && usage[AsymmetricDetails[i]] >= 1, "asymmetric detail used: " + AsymmetricDetails[i]);
            }

            // each family actually wears its signature vocabulary (every core id appears at least once in its family)
            string[][] required = new string[3][];
            required[0] = new[] { CharacterDetails.Suspenders, CharacterDetails.BarTowel, CharacterDetails.HipFlask, CharacterDetails.Scarf };
            required[1] = new[] { CharacterDetails.BowTie, CharacterDetails.Lanyard, CharacterDetails.Scarf, CharacterDetails.Earrings, CharacterDetails.PocketPen };
            required[2] = new[] { CharacterDetails.Beanie, CharacterDetails.Bandana, CharacterDetails.WaistApron, CharacterDetails.Satchel, CharacterDetails.ToolPouch };
            for (int f = 0; f < families.Length; f++)
            {
                for (int r = 0; r < required[f].Length; r++)
                {
                    bool used = false;
                    for (int k = 0; k < keys.Length; k++)
                    {
                        if (CharacterFamilyStyle.FamilyOfModel(keys[k]) != families[f]) continue;
                        if (CharacterDetails.Contains(CharacterFamilyStyle.DetailsFor(keys[k].Substring(5)), required[f][r])) { used = true; break; }
                    }
                    Check.True(used, families[f] + " wears its signature detail " + required[f][r]);
                }
            }
            Console.WriteLine("  [palette rules] DetailTable: 36 entries in 2-3 details, family vocabularies only; asymmetric accents O'Kane " + asymmetric[families[0]] + " / Beaumont " + asymmetric[families[1]] + " / Halloran " + asymmetric[families[2]]);
        }
    }
}
