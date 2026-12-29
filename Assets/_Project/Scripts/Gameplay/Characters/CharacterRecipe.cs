using System;
using System.Collections.Generic;
using UnityEngine;

namespace Underlord.Gameplay.Characters
{
    /// <summary>Who a generated character is. Drives presets, name pools and the arm pose row.</summary>
    public enum CharacterArchetype
    {
        Player = 0,
        Darlene = 1,
        Randy = 2,
        Shopkeeper = 3,
        Customer = 4,
        Cop = 5,
        /// <summary>Rosa the Botanist (Level 2 "Small Empire", L2-07): model key "Botanist", fixed preset, 1.66 m. Appended at 6 so the earlier values stay stable.</summary>
        Botanist = 6
    }

    /// <summary>
    /// The 8 colour slots of a character palette (docs/art/characters/modular-kit.json paletteSlotRoles).
    /// Skin = head, neck, hands, bare arm segments, bare shoulders (tank top); Hair = all hair, brows,
    /// facial hair; Top = main garment + cop cap crown; TopAccent = collar/placket/pockets/shirt V/
    /// uniform trim/cuffs/plaid bands/tank neckline/badge; Apron = apron canvas, and when no apron is
    /// worn the hat's secondary colour (trucker-cap mesh + snap strap, fedora band); Bottom = jeans /
    /// trousers / work pants; Shoes = shoes + the trousers' belt block; Accessory = tie, holster,
    /// tool-belt leather, glasses frame, radio body, bottle label, and when a hat is worn the hat's
    /// main colour (trucker / fedora crown + brim, cop-cap band + visor). Fixed kit colours that never
    /// follow the palette (crate wood, bottle amber, hard-hat yellow, ...) are <see cref="KitColor"/>
    /// values >= 8 (see <see cref="KitColors"/>).
    /// </summary>
    public enum PaletteSlot
    {
        Skin = 0,
        Hair = 1,
        Top = 2,
        TopAccent = 3,
        Apron = 4,
        Bottom = 5,
        Shoes = 6,
        Accessory = 7
    }

    /// <summary>
    /// Every colour a character mesh can use: values 0..7 are the recipe's <see cref="PaletteSlot"/>s,
    /// values 8..26 are fixed kit constants from modular-kit.json "constants" (never recipe-driven).
    /// KitColors.Hex resolves either to a hex string.
    /// </summary>
    public enum KitColor
    {
        Skin = 0,
        Hair = 1,
        Top = 2,
        TopAccent = 3,
        Apron = 4,
        Bottom = 5,
        Shoes = 6,
        Accessory = 7,
        EyeInk = 8,
        PlaidCream = 9,
        HardHatYellow = 10,
        SuitLapel = 11,
        DenimCuff = 12,
        DenimPatch = 13,
        CanvasDouble = 14,
        BootSole = 15,
        SneakerToe = 16,
        SneakerSole = 17,
        CrateWood = 18,
        BottleAmber = 19,
        LabelCream = 20,
        BottleCap = 21,
        RadioGrille = 22,
        GunMetal = 23,
        WoodHandle = 24,
        Steel = 25,
        LensGlass = 26
    }

    /// <summary>
    /// Fixed kit colour constants (modular-kit.json "constants"): $eyeInk, $plaidCream,
    /// $hardHatYellow, $suitLapel, $denimCuff, $denimPatch, $canvasDouble, $bootSole, $sneakerToe,
    /// $sneakerSole, $crateWood, $bottleAmber, $labelCream, $bottleCap, $radioGrille, $gunMetal,
    /// $woodHandle, $steel, $lensGlass. They are identical on every character (Darlene's crate wood
    /// and bottle amber, the hard-hat yellow, boot soles, ...).
    /// </summary>
    public static class KitColors
    {
        public const int PaletteSlotCount = 8;
        public const int Count = 27;

        public const string EyeInkHex = "#1E1A18";
        public const string PlaidCreamHex = "#E3D2AE";
        public const string HardHatYellowHex = "#D9A227";
        public const string SuitLapelHex = "#3A404E";
        public const string DenimCuffHex = "#5B7898";
        public const string DenimPatchHex = "#9C8A6B";
        public const string CanvasDoubleHex = "#6B5B45";
        public const string BootSoleHex = "#1E1A17";
        public const string SneakerToeHex = "#E3D2AE";
        public const string SneakerSoleHex = "#D8D2C4";
        public const string CrateWoodHex = "#5A3E2B";
        public const string BottleAmberHex = "#8A5A1E";
        public const string LabelCreamHex = "#E3D2AE";
        public const string BottleCapHex = "#2E2A26";
        public const string RadioGrilleHex = "#3A3A3E";
        public const string GunMetalHex = "#26262A";
        public const string WoodHandleHex = "#6B4A2E";
        public const string SteelHex = "#9A968C";
        public const string LensGlassHex = "#1E2A33";

        public static bool IsPaletteSlot(KitColor color)
        {
            return (int)color >= 0 && (int)color < PaletteSlotCount;
        }

        /// <summary>Fixed hex of a constant colour (KitColor values >= 8); null for palette slots.</summary>
        public static string ConstantHex(KitColor color)
        {
            switch (color)
            {
                case KitColor.EyeInk: return EyeInkHex;
                case KitColor.PlaidCream: return PlaidCreamHex;
                case KitColor.HardHatYellow: return HardHatYellowHex;
                case KitColor.SuitLapel: return SuitLapelHex;
                case KitColor.DenimCuff: return DenimCuffHex;
                case KitColor.DenimPatch: return DenimPatchHex;
                case KitColor.CanvasDouble: return CanvasDoubleHex;
                case KitColor.BootSole: return BootSoleHex;
                case KitColor.SneakerToe: return SneakerToeHex;
                case KitColor.SneakerSole: return SneakerSoleHex;
                case KitColor.CrateWood: return CrateWoodHex;
                case KitColor.BottleAmber: return BottleAmberHex;
                case KitColor.LabelCream: return LabelCreamHex;
                case KitColor.BottleCap: return BottleCapHex;
                case KitColor.RadioGrille: return RadioGrilleHex;
                case KitColor.GunMetal: return GunMetalHex;
                case KitColor.WoodHandle: return WoodHandleHex;
                case KitColor.Steel: return SteelHex;
                case KitColor.LensGlass: return LensGlassHex;
                default: return null;
            }
        }

        /// <summary>Catalogue constant name ("eyeInk", "plaidCream", "hardHatYellow", ...) for KitColor values >= 8; null for palette slots.</summary>
        public static string NameOf(KitColor color)
        {
            switch (color)
            {
                case KitColor.EyeInk: return "eyeInk";
                case KitColor.PlaidCream: return "plaidCream";
                case KitColor.HardHatYellow: return "hardHatYellow";
                case KitColor.SuitLapel: return "suitLapel";
                case KitColor.DenimCuff: return "denimCuff";
                case KitColor.DenimPatch: return "denimPatch";
                case KitColor.CanvasDouble: return "canvasDouble";
                case KitColor.BootSole: return "bootSole";
                case KitColor.SneakerToe: return "sneakerToe";
                case KitColor.SneakerSole: return "sneakerSole";
                case KitColor.CrateWood: return "crateWood";
                case KitColor.BottleAmber: return "bottleAmber";
                case KitColor.LabelCream: return "labelCream";
                case KitColor.BottleCap: return "bottleCap";
                case KitColor.RadioGrille: return "radioGrille";
                case KitColor.GunMetal: return "gunMetal";
                case KitColor.WoodHandle: return "woodHandle";
                case KitColor.Steel: return "steel";
                case KitColor.LensGlass: return "lensGlass";
                default: return null;
            }
        }

        /// <summary>Hex for any mesh colour: palette slot -> recipe palette, constant -> fixed hex.</summary>
        public static string Hex(KitColor color, CharacterPalette palette)
        {
            if (IsPaletteSlot(color)) return palette != null ? palette.Get((PaletteSlot)(int)color) : null;
            return ConstantHex(color);
        }
    }

    /// <summary>
    /// The modular-kit part IDs (same strings as docs/art/characters/modular-kit.json) per slot.
    /// A recipe is valid when every slot holds one of these strings.
    /// </summary>
    public static class CharacterPartIds
    {
        public const string BuildSlim = "slim";
        public const string BuildAverage = "average";
        public const string BuildBurly = "burly";

        public const string HeadRound = "round";
        public const string HeadLong = "long";
        public const string HeadSquare = "square";
        public const string HeadSoft = "soft";

        public const string HairBaldThin = "bald_thin";
        public const string HairShort = "short";
        public const string HairParted = "parted";
        public const string HairBun = "bun";
        public const string HairPonytail = "ponytail";
        public const string HairCurly = "curly";
        public const string HairGreyShort = "grey_short";
        public const string HairMop = "mop";

        public const string FacialHairNone = "none";
        public const string FacialHairMoustache = "moustache";
        public const string FacialHairFullGrey = "full_grey";
        public const string FacialHairStubble = "stubble";

        public const string HatNone = "none";
        public const string HatTruckerCap = "trucker_cap";
        public const string HatFedora = "fedora";
        public const string HatHardHat = "hard_hat";
        public const string HatCopCap = "cop_cap";

        public const string TopShirt = "shirt";
        public const string TopPlaidFlannel = "plaid_flannel";
        public const string TopSuit = "suit";
        public const string TopCopUniform = "cop_uniform";
        public const string TopTankTop = "tank_top";
        public const string TopDenimJacket = "denim_jacket";

        public const string ApronNone = "none";
        public const string ApronCanvas = "canvas_apron";

        public const string BottomJeans = "jeans";
        public const string BottomTrousers = "trousers";
        public const string BottomWorkPants = "work_pants";

        public const string ShoesWorkBoots = "work_boots";
        public const string ShoesDressShoes = "dress_shoes";
        public const string ShoesSneakers = "sneakers";

        public const string AccessoryNone = "none";
        public const string AccessoryTie = "tie";
        public const string AccessoryCrate = "crate";
        public const string AccessoryRadio = "radio";
        public const string AccessoryHolster = "holster";
        public const string AccessoryGlasses = "glasses";
        public const string AccessoryToolBelt = "tool_belt";

        /// <summary>The 10 recipe slot names, in modular-kit.json order.</summary>
        public static readonly string[] SlotNames =
        {
            "build", "head", "hair", "facial_hair", "hat", "top", "apron", "bottom", "shoes", "accessory"
        };

        public static readonly string[] Build = { BuildSlim, BuildAverage, BuildBurly };
        public static readonly string[] Head = { HeadRound, HeadLong, HeadSquare, HeadSoft };
        public static readonly string[] Hair = { HairBaldThin, HairShort, HairParted, HairBun, HairPonytail, HairCurly, HairGreyShort, HairMop };
        public static readonly string[] FacialHair = { FacialHairNone, FacialHairMoustache, FacialHairFullGrey, FacialHairStubble };
        public static readonly string[] Hat = { HatNone, HatTruckerCap, HatFedora, HatHardHat, HatCopCap };
        public static readonly string[] Top = { TopShirt, TopPlaidFlannel, TopSuit, TopCopUniform, TopTankTop, TopDenimJacket };
        public static readonly string[] Apron = { ApronNone, ApronCanvas };
        public static readonly string[] Bottom = { BottomJeans, BottomTrousers, BottomWorkPants };
        public static readonly string[] Shoes = { ShoesWorkBoots, ShoesDressShoes, ShoesSneakers };
        public static readonly string[] Accessory = { AccessoryNone, AccessoryTie, AccessoryCrate, AccessoryRadio, AccessoryHolster, AccessoryGlasses, AccessoryToolBelt };

        /// <summary>Allowed part IDs for one slot name ("facial_hair" etc.); null for an unknown slot.</summary>
        public static string[] Allowed(string slotName)
        {
            switch (slotName)
            {
                case "build": return Build;
                case "head": return Head;
                case "hair": return Hair;
                case "facial_hair": return FacialHair;
                case "hat": return Hat;
                case "top": return Top;
                case "apron": return Apron;
                case "bottom": return Bottom;
                case "shoes": return Shoes;
                case "accessory": return Accessory;
                default: return null;
            }
        }

        public static bool IsAllowed(string slotName, string partId)
        {
            string[] allowed = Allowed(slotName);
            if (allowed == null || partId == null) return false;
            for (int i = 0; i < allowed.Length; i++)
            {
                if (string.Equals(allowed[i], partId, StringComparison.Ordinal)) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// 8 hex colour strings of one character, keyed by <see cref="PaletteSlot"/>. Plain data + a
    /// pure "#RRGGBB" parser (no ColorUtility, so it is testable under dotnet and in Unity).
    /// </summary>
    [Serializable]
    public sealed class CharacterPalette
    {
        public const int SlotCount = 8;

        public string skin = "#D9A17C";
        public string hair = "#3A2A1E";
        public string top = "#7A7F86";
        public string topAccent = "#4A4E55";
        public string apron = "#5A4A3A";
        public string bottom = "#3E5878";
        public string shoes = "#3A2A1E";
        public string accessory = "#2E2A26";

        public CharacterPalette()
        {
        }

        public CharacterPalette(string skin, string hair, string top, string topAccent, string apron, string bottom, string shoes, string accessory)
        {
            this.skin = skin;
            this.hair = hair;
            this.top = top;
            this.topAccent = topAccent;
            this.apron = apron;
            this.bottom = bottom;
            this.shoes = shoes;
            this.accessory = accessory;
        }

        public string Get(PaletteSlot slot)
        {
            switch (slot)
            {
                case PaletteSlot.Skin: return skin;
                case PaletteSlot.Hair: return hair;
                case PaletteSlot.Top: return top;
                case PaletteSlot.TopAccent: return topAccent;
                case PaletteSlot.Apron: return apron;
                case PaletteSlot.Bottom: return bottom;
                case PaletteSlot.Shoes: return shoes;
                default: return accessory;
            }
        }

        public void Set(PaletteSlot slot, string hex)
        {
            switch (slot)
            {
                case PaletteSlot.Skin: skin = hex; break;
                case PaletteSlot.Hair: hair = hex; break;
                case PaletteSlot.Top: top = hex; break;
                case PaletteSlot.TopAccent: topAccent = hex; break;
                case PaletteSlot.Apron: apron = hex; break;
                case PaletteSlot.Bottom: bottom = hex; break;
                case PaletteSlot.Shoes: shoes = hex; break;
                default: accessory = hex; break;
            }
        }

        public CharacterPalette Clone()
        {
            return new CharacterPalette(skin, hair, top, topAccent, apron, bottom, shoes, accessory);
        }

        /// <summary>True when every one of the 8 slots is a valid "#RRGGBB" string.</summary>
        public bool IsValid()
        {
            for (int i = 0; i < SlotCount; i++) if (!IsHex(Get((PaletteSlot)i))) return false;
            return true;
        }

        /// <summary>Validation messages (empty list = valid).</summary>
        public List<string> Validate()
        {
            List<string> errors = new List<string>();
            for (int i = 0; i < SlotCount; i++)
            {
                PaletteSlot slot = (PaletteSlot)i;
                string hex = Get(slot);
                if (!IsHex(hex)) errors.Add("palette slot " + slot + " is not #RRGGBB: '" + (hex ?? "null") + "'");
            }
            return errors;
        }

        public static bool IsHex(string hex)
        {
            float r, g, b;
            return TryParseHex(hex, out r, out g, out b);
        }

        /// <summary>Parses "#RRGGBB" (or "RRGGBB") into sRGB floats 0..1. No alpha, no shorthand.</summary>
        public static bool TryParseHex(string hex, out float r, out float g, out float b)
        {
            r = 0f; g = 0f; b = 0f;
            if (string.IsNullOrEmpty(hex)) return false;
            int start = hex[0] == '#' ? 1 : 0;
            if (hex.Length - start != 6) return false;
            int rr, gg, bb;
            if (!TryHexByte(hex, start, out rr)) return false;
            if (!TryHexByte(hex, start + 2, out gg)) return false;
            if (!TryHexByte(hex, start + 4, out bb)) return false;
            r = rr / 255f;
            g = gg / 255f;
            b = bb / 255f;
            return true;
        }

        private static bool TryHexByte(string s, int index, out int value)
        {
            value = 0;
            int hi = HexDigit(s[index]);
            int lo = HexDigit(s[index + 1]);
            if (hi < 0 || lo < 0) return false;
            value = (hi << 4) | lo;
            return true;
        }

        private static int HexDigit(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }

        /// <summary>Hex -> UnityEngine.Color (white when unparsable; callers validate palettes first).</summary>
        public static Color ToColor(string hex)
        {
            float r, g, b;
            if (!TryParseHex(hex, out r, out g, out b)) return new Color(1f, 1f, 1f, 1f);
            return new Color(r, g, b, 1f);
        }

        public Color ColorOf(PaletteSlot slot)
        {
            return ToColor(Get(slot));
        }
    }

    /// <summary>
    /// One character: archetype, seed, display name, the 10 kit slot part IDs, an 8-colour palette and
    /// the vertical scale (catalogue skeleton: reference stature 1.98 m, HeightScale = heightMeters / 1.98,
    /// so Height = heightMeters). Widths come from the build part; WidthScale is kept for API
    /// compatibility and is 1.0 on every recipe. Pure data (engine-free apart from colour helpers);
    /// same archetype + seed always produces the same recipe (see CharacterRecipeGenerator).
    /// </summary>
    [Serializable]
    public sealed class CharacterRecipe
    {
        /// <summary>Reference stature of the catalogue skeleton in metres: Height = ReferenceHeight * HeightScale.</summary>
        public const float ReferenceHeight = 1.98f;

        public const int SlotCount = 10;

        public CharacterArchetype Archetype { get; set; }
        public int Seed { get; set; }
        public string DisplayName { get; set; } = "";

        /// <summary>
        /// Optional explicit model key (e.g. "Char_mac_tulley" for a playable-character model under
        /// Resources/Characters/). Empty = the archetype/seed key from CharacterModelLibrary.ModelKeyFor
        /// (Player, Darlene, CustomerA/B, ...). A key with no imported model falls back to the
        /// procedural mesh inside ProceduralCharacter, so callers that need the default model should
        /// only set a key whose model exists (CharacterModelLibrary.Load(key) != null).
        /// </summary>
        public string ModelKey { get; set; } = "";

        public string Build { get; set; } = CharacterPartIds.BuildAverage;
        public string Head { get; set; } = CharacterPartIds.HeadRound;
        public string Hair { get; set; } = CharacterPartIds.HairShort;
        public string FacialHair { get; set; } = CharacterPartIds.FacialHairNone;
        public string Hat { get; set; } = CharacterPartIds.HatNone;
        public string Top { get; set; } = CharacterPartIds.TopShirt;
        public string Apron { get; set; } = CharacterPartIds.ApronNone;
        public string Bottom { get; set; } = CharacterPartIds.BottomTrousers;
        public string Shoes { get; set; } = CharacterPartIds.ShoesWorkBoots;
        public string Accessory { get; set; } = CharacterPartIds.AccessoryNone;

        /// <summary>
        /// Optional visual-detail accessories (comma-separated IDs from <see cref="CharacterDetails"/>, e.g.
        /// "duty_belt,shoulder_mic,baton"); empty = none. Additive: details are appended after the ten slot
        /// parts by CharacterKit and never change a slot part or palette slot (default "" keeps every
        /// pre-detail recipe's mesh and triangle count identical).
        /// </summary>
        public string Details { get; set; } = CharacterDetails.None;

        public CharacterPalette Palette { get; set; } = new CharacterPalette();
        public float HeightScale { get; set; } = 1f;
        public float WidthScale { get; set; } = 1f;

        /// <summary>Final character height in metres (ReferenceHeight * HeightScale).</summary>
        public float Height { get { return ReferenceHeight * HeightScale; } }

        /// <summary>Part ID for a slot name ("build", "facial_hair", ...); null for unknown slot names.</summary>
        public string GetSlot(string slotName)
        {
            switch (slotName)
            {
                case "build": return Build;
                case "head": return Head;
                case "hair": return Hair;
                case "facial_hair": return FacialHair;
                case "hat": return Hat;
                case "top": return Top;
                case "apron": return Apron;
                case "bottom": return Bottom;
                case "shoes": return Shoes;
                case "accessory": return Accessory;
                default: return null;
            }
        }

        /// <summary>Sets one slot by name. Unknown slot names are ignored (use Validate to catch typos).</summary>
        public void SetSlot(string slotName, string partId)
        {
            switch (slotName)
            {
                case "build": Build = partId; break;
                case "head": Head = partId; break;
                case "hair": Hair = partId; break;
                case "facial_hair": FacialHair = partId; break;
                case "hat": Hat = partId; break;
                case "top": Top = partId; break;
                case "apron": Apron = partId; break;
                case "bottom": Bottom = partId; break;
                case "shoes": Shoes = partId; break;
                case "accessory": Accessory = partId; break;
            }
        }

        public CharacterRecipe Clone()
        {
            return new CharacterRecipe
            {
                Archetype = Archetype,
                Seed = Seed,
                DisplayName = DisplayName,
                Build = Build,
                Head = Head,
                Hair = Hair,
                FacialHair = FacialHair,
                Hat = Hat,
                Top = Top,
                Apron = Apron,
                Bottom = Bottom,
                Shoes = Shoes,
                Accessory = Accessory,
                Details = Details,
                ModelKey = ModelKey,
                Palette = Palette != null ? Palette.Clone() : null,
                HeightScale = HeightScale,
                WidthScale = WidthScale
            };
        }

        /// <summary>Value equality over every field (palette hexes compared case-insensitively).</summary>
        public bool SameAs(CharacterRecipe other)
        {
            if (other == null) return false;
            if (Archetype != other.Archetype || Seed != other.Seed) return false;
            if (!string.Equals(DisplayName, other.DisplayName, StringComparison.Ordinal)) return false;
            for (int i = 0; i < SlotCount; i++)
            {
                string slot = CharacterPartIds.SlotNames[i];
                if (!string.Equals(GetSlot(slot), other.GetSlot(slot), StringComparison.Ordinal)) return false;
            }
            if (!string.Equals(Details ?? "", other.Details ?? "", StringComparison.Ordinal)) return false;
            if (HeightScale != other.HeightScale || WidthScale != other.WidthScale) return false;
            if (Palette == null || other.Palette == null) return Palette == other.Palette;
            for (int i = 0; i < CharacterPalette.SlotCount; i++)
            {
                string a = Palette.Get((PaletteSlot)i);
                string b = other.Palette.Get((PaletteSlot)i);
                if (!string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return false;
            }
            return true;
        }

        /// <summary>Validation messages (empty list = valid): slot IDs in the kit, known detail IDs, palette hexes, positive scales.</summary>
        public List<string> Validate()
        {
            List<string> errors = new List<string>();
            for (int i = 0; i < SlotCount; i++)
            {
                string slot = CharacterPartIds.SlotNames[i];
                string id = GetSlot(slot);
                if (!CharacterPartIds.IsAllowed(slot, id))
                {
                    errors.Add("slot " + slot + " has unknown part id '" + (id ?? "null") + "'");
                }
            }
            string[] details = CharacterDetails.Parse(Details);
            for (int i = 0; i < details.Length; i++)
            {
                if (!CharacterDetails.IsKnown(details[i])) errors.Add("unknown detail id '" + details[i] + "'");
            }
            if (Palette == null) errors.Add("palette is null");
            else errors.AddRange(Palette.Validate());
            if (!(HeightScale > 0f) || float.IsInfinity(HeightScale)) errors.Add("HeightScale must be > 0");
            if (!(WidthScale > 0f) || float.IsInfinity(WidthScale)) errors.Add("WidthScale must be > 0");
            return errors;
        }

        public override string ToString()
        {
            string details = string.IsNullOrEmpty(Details) ? "" : " +[" + Details + "]";
            return Archetype + " '" + DisplayName + "' seed=" + Seed + " [" + Build + "/" + Head + "/" + Hair + "/" + FacialHair + "/" + Hat + "/" + Top + "/" + Apron + "/" + Bottom + "/" + Shoes + "/" + Accessory + "]" + details + " h=" + Height.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
