using System.Collections.Generic;

namespace Underlord.Gameplay.Characters
{
    /// <summary>
    /// The catalogue presets (docs/art/characters/modular-kit.json "presets") and the palette swatch
    /// sets the seeded generator draws from. Every call returns a fresh CharacterRecipe.
    ///
    /// The six presets (modular-kit.json §4, recipe cards):
    ///   Player      "The Suit"  1.80 m  average square  short       none        hat none       suit         trousers   dress_shoes tie
    ///   Darlene     "Darlene"   1.68 m  slim    round   ponytail    none        trucker_cap    plaid_flannel jeans     work_boots  crate
    ///   Randy       "Randy"     1.80 m  burly   square  grey_short  full_grey   hat none       shirt        canvas_apron trousers work_boots none
    ///   Shopkeeper  "Shopkeeper" 1.74 m average long    bald_thin   stubble     hat none       shirt        canvas_apron work_pants work_boots glasses
    ///   Customer*   "Customer"  1.76 m  average long    short       stubble     trucker_cap    denim_jacket jeans      work_boots  none
    ///   Cop         "Officer"   1.84 m  average square  short       moustache   cop_cap        cop_uniform  trousers   dress_shoes holster
    ///   (* CustomerDefault: Customer spawns replace the name, parts and palette from the pools.)
    ///   Botanist    "Rosa"      1.66 m  slim    round   bun         none        hat none       shirt        canvas_apron work_pants work_boots  none
    ///   Details (docs/art/characters/details.md): every preset carries its archetype's signature detail list
    ///   in CharacterRecipe.Details (Player + CustomerDefault: none; Cop(seed) appends one seeded extra; Customer(seed)
    ///   gets 1-3 seeded details from CharacterDetails.CustomerPool). Details are additive kit primitives — no slot part
    ///   and no palette slot changes.
    ///   (Botanist is Level 2 "Small Empire" / L2-07: not in modular-kit.json — its recipe cards +
    ///   Rosa's 8 palette hexes come from docs/design/level2-botanicals.md §1; the shipped Botanist.fbx
    ///   is the real look, the preset feeds the procedural fallback, the nameplate and the palette.)
    ///
    /// Height: the catalogue skeleton is authored at a 1.98 m reference stature; every vertical
    /// length is multiplied by HeightScale = heightMeters / 1.98 (so CharacterRecipe.Height ==
    /// heightMeters; Darlene's head top is 1.68 m and her trucker cap top reaches ~1.78 m; hats and
    /// hair sit above head top). Widths come from the build part (slim / average / burly).
    /// </summary>
    public static class CharacterPresets
    {
        // ---- catalogue heights (metres; CharacterRecipe.HeightScale = height / 1.98) ----
        public const float PlayerHeight = 1.80f;
        public const float DarleneHeight = 1.68f;
        public const float RandyHeight = 1.80f;
        public const float ShopkeeperHeight = 1.74f;
        public const float CustomerDefaultHeight = 1.76f;
        public const float CopHeight = 1.84f;
        /// <summary>Rosa the Botanist (L2): 1.66 m, model key "Botanist".</summary>
        public const float BotanistHeight = 1.66f;

        // ---- Darlene swatches (palette.md sec. 3.3, all 8 drawn by her kit) ----
        public const string DarleneSkin = "#D9A17C";          // Char_Darlene_Skin
        public const string DarleneHair = "#5A3A26";          // Char_Darlene_Hair
        public const string DarleneFlannelRed = "#A8322A";    // Char_Darlene_Flannel_Red  (top)
        public const string DarlenePlaidDark = "#6E211F";     // Char_Darlene_Flannel_Dark (topAccent: plaid bands)
        public const string DarleneCapMeshDark = "#2E2A26";   // Char_Darlene_Cap_Mesh     (apron: trucker-cap mesh)
        public const string DarleneDenim = "#3E5878";         // Char_Darlene_Denim        (bottom)
        public const string DarleneBoot = "#4A3628";          // Char_Darlene_Boot         (shoes)
        public const string DarleneCap = "#7A4A2E";           // Char_Darlene_Cap          (accessory: trucker-cap crown + brim)
        public const string DarleneFlannelCream = "#E3D2AE";  // Char_Darlene_Flannel_Cream (constant $plaidCream)

        // ---- Randy swatches (palette.md sec. 3.3) ----
        public const string RandySkin = "#C98F6B";
        public const string RandyHair = "#B8B6B0";
        public const string RandyShirtBlue = "#7FA3C4";
        public const string RandyShirtShadow = "#5A7896";
        public const string RandyApron = "#3A322C";
        public const string RandyTrousers = "#2E2C2A";
        public const string RandyBoots = "#3A2A1E";
        public const string RandyMoustache = "#C9C7C0";

        // ---- Rosa the Botanist swatches (docs/design/level2-botanicals.md §1; L2-07) ----
        public const string BotanistSkin = "#B98562";        // sun-weathered tan
        public const string BotanistHair = "#9A8074";        // grey-auburn hair, bun, brows
        public const string BotanistShirt = "#5E7A8C";       // faded chambray shirt (top)
        public const string BotanistBandana = "#C99A3E";     // ochre bandana, hat band (topAccent)
        public const string BotanistApron = "#6B6A4A";       // olive canvas garden apron
        public const string BotanistTrousers = "#4A4338";    // dark work trousers
        public const string BotanistBoots = "#5A4532";       // muddy work boots
        public const string BotanistGloves = "#B08A55";      // work-glove leather (accessory)

        /// <summary>Converts a height in metres to CharacterRecipe.HeightScale against the 1.98 m skeleton (6-decimal rounded).</summary>
        public static float HeightScaleFor(float heightMetres)
        {
            double s = heightMetres / CharacterRecipe.ReferenceHeight;
            return (float)System.Math.Round(s, 6);
        }

        // ---- preset palettes: (skin, hair, top, topAccent, apron, bottom, shoes, accessory) ----

        public static CharacterPalette PlayerPalette()
        {
            return new CharacterPalette("#CFA07F", "#2B2420", "#2E323D", "#E8E3D8", "#20242E", "#2E323D", "#1D1B19", "#17191F");
        }

        public static CharacterPalette DarlenePalette()
        {
            return new CharacterPalette("#D9A17C", "#5A3A26", "#A8322A", "#6E211F", "#2E2A26", "#3E5878", "#4A3628", "#7A4A2E");
        }

        public static CharacterPalette RandyPalette()
        {
            return new CharacterPalette("#C98F6B", "#B8B6B0", "#7FA3C4", "#5A7896", "#3A322C", "#2E2C2A", "#3A2A1E", "#C9C7C0");
        }

        public static CharacterPalette ShopkeeperPalette()
        {
            return new CharacterPalette("#C99B78", "#8E8478", "#B4A07A", "#8C7A58", "#6B5742", "#5A5148", "#3E2E22", "#2A2622");
        }

        public static CharacterPalette CustomerDefaultPalette()
        {
            return CustomerPalettes[0].Clone(); // Dust Denim
        }

        public static CharacterPalette CopPalette()
        {
            return new CharacterPalette("#C68E6C", "#3B3129", "#27344F", "#C29B5F", "#1B2338", "#27344F", "#1D1B19", "#15171C");
        }

        /// <summary>Rosa's 8 palette slots (skin, hair, top, topAccent, apron, bottom, shoes, accessory) — equals the baked Botanist.fbx material palette for those roles.</summary>
        public static CharacterPalette BotanistPalette()
        {
            return new CharacterPalette(BotanistSkin, BotanistHair, BotanistShirt, BotanistBandana, BotanistApron, BotanistTrousers, BotanistBoots, BotanistGloves);
        }

        /// <summary>Customer palette set labels (modular-kit.json customerVariation.palettes order).</summary>
        public static readonly string[] CustomerPaletteLabels =
        {
            "Dust Denim", "Oilfield Khaki", "Spur Regular", "Sunday Best", "Tank Summer",
            "Hardware Clerk", "Ranch Tan", "Night Shift", "Old Timer"
        };

        /// <summary>Customer palette swatch sets (9, modular-kit.json customerVariation.palettes). Picked by seed.</summary>
        public static readonly CharacterPalette[] CustomerPalettes =
        {
            new CharacterPalette("#C99A76", "#4A3A2C", "#4F6B8A", "#C9B594", "#2E2A26", "#3E5878", "#4A3628", "#8A5A44"), // Dust Denim
            new CharacterPalette("#B98562", "#2E2620", "#B49B6A", "#7A6240", "#2E2A26", "#5E5446", "#3A2A1E", "#7A4A2E"), // Oilfield Khaki
            new CharacterPalette("#D4A585", "#7A5A3A", "#B4532A", "#6E3418", "#3A322C", "#404857", "#3B2C20", "#6B4A32"), // Spur Regular
            new CharacterPalette("#D6AA88", "#3A2E26", "#6E6A62", "#E3D2AE", "#3A2A24", "#2E2C2A", "#1D1B19", "#5A2622"), // Sunday Best
            new CharacterPalette("#C08C68", "#241E1A", "#7E8C6A", "#4F5A42", "#2E2A26", "#4A4F58", "#3E3A36", "#9A6A3C"), // Tank Summer
            new CharacterPalette("#C69B7A", "#6B5A48", "#6F8C7A", "#48604F", "#3A322C", "#4A433C", "#3A2A1E", "#6B5742"), // Hardware Clerk
            new CharacterPalette("#A9744F", "#5A3A26", "#C9B594", "#8A6A46", "#2E2A26", "#5A4632", "#3A2A1E", "#7A4A2E"), // Ranch Tan
            new CharacterPalette("#B7835F", "#8E8478", "#3E4A5C", "#8E9AA8", "#2E2A26", "#2E2C2A", "#2A2622", "#4F5661"), // Night Shift
            new CharacterPalette("#C99B78", "#C2BFB8", "#7A6A55", "#5C4E3E", "#3A322C", "#4A4238", "#3A2A1E", "#6E6258")  // Old Timer
        };

        // ---- the preset recipes (six catalogue presets + CustomerDefault + L2 Botanist) ----

        /// <summary>The playable character ("The Suit"): charcoal suit, white shirt V, dark tie, dress shoes.</summary>
        public static CharacterRecipe Player()
        {
            return new CharacterRecipe
            {
                Archetype = CharacterArchetype.Player,
                Seed = 0,
                DisplayName = CharacterNames.PlayerName,
                Build = CharacterPartIds.BuildAverage,
                Head = CharacterPartIds.HeadSquare,
                Hair = CharacterPartIds.HairShort,
                FacialHair = CharacterPartIds.FacialHairNone,
                Hat = CharacterPartIds.HatNone,
                Top = CharacterPartIds.TopSuit,
                Apron = CharacterPartIds.ApronNone,
                Bottom = CharacterPartIds.BottomTrousers,
                Shoes = CharacterPartIds.ShoesDressShoes,
                Accessory = CharacterPartIds.AccessoryTie,
                Palette = PlayerPalette(),
                HeightScale = HeightScaleFor(PlayerHeight),
                WidthScale = 1f
            };
        }

        /// <summary>Darlene: slim, red plaid flannel (dark bands + cream lines), jeans, work boots, trucker cap, ponytail, crate of 4 bottles.</summary>
        public static CharacterRecipe Darlene()
        {
            return new CharacterRecipe
            {
                Archetype = CharacterArchetype.Darlene,
                Seed = 0,
                DisplayName = CharacterNames.DarleneName,
                Build = CharacterPartIds.BuildSlim,
                Head = CharacterPartIds.HeadRound,
                Hair = CharacterPartIds.HairPonytail,
                FacialHair = CharacterPartIds.FacialHairNone,
                Hat = CharacterPartIds.HatTruckerCap,
                Top = CharacterPartIds.TopPlaidFlannel,
                Apron = CharacterPartIds.ApronNone,
                Bottom = CharacterPartIds.BottomJeans,
                Shoes = CharacterPartIds.ShoesWorkBoots,
                Accessory = CharacterPartIds.AccessoryCrate,
                Details = CharacterDetails.Signature(CharacterArchetype.Darlene), // bandana, waist_apron
                Palette = DarlenePalette(),
                HeightScale = HeightScaleFor(DarleneHeight),
                WidthScale = 1f
            };
        }

        /// <summary>Randy: burly, grey hair + full grey walrus moustache, light-blue rolled-sleeve shirt, dark canvas apron, arms crossed, boots.</summary>
        public static CharacterRecipe Randy()
        {
            return new CharacterRecipe
            {
                Archetype = CharacterArchetype.Randy,
                Seed = 0,
                DisplayName = CharacterNames.RandyName,
                Build = CharacterPartIds.BuildBurly,
                Head = CharacterPartIds.HeadSquare,
                Hair = CharacterPartIds.HairGreyShort,
                FacialHair = CharacterPartIds.FacialHairFullGrey,
                Hat = CharacterPartIds.HatNone,
                Top = CharacterPartIds.TopShirt,
                Apron = CharacterPartIds.ApronCanvas,
                Bottom = CharacterPartIds.BottomTrousers,
                Shoes = CharacterPartIds.ShoesWorkBoots,
                Accessory = CharacterPartIds.AccessoryNone,
                Details = CharacterDetails.Signature(CharacterArchetype.Randy), // bow_tie, bar_towel
                Palette = RandyPalette(),
                HeightScale = HeightScaleFor(RandyHeight),
                WidthScale = 1f
            };
        }

        /// <summary>Shopkeeper: khaki work shirt, tan canvas apron, work pants, boots, stubble, bald with thin fringe, glasses.</summary>
        public static CharacterRecipe Shopkeeper()
        {
            return new CharacterRecipe
            {
                Archetype = CharacterArchetype.Shopkeeper,
                Seed = 0,
                DisplayName = CharacterNames.ShopkeeperName,
                Build = CharacterPartIds.BuildAverage,
                Head = CharacterPartIds.HeadLong,
                Hair = CharacterPartIds.HairBaldThin,
                FacialHair = CharacterPartIds.FacialHairStubble,
                Hat = CharacterPartIds.HatNone,
                Top = CharacterPartIds.TopShirt,
                Apron = CharacterPartIds.ApronCanvas,
                Bottom = CharacterPartIds.BottomWorkPants,
                Shoes = CharacterPartIds.ShoesWorkBoots,
                Accessory = CharacterPartIds.AccessoryGlasses,
                Details = CharacterDetails.Signature(CharacterArchetype.Shopkeeper), // name_tag, pocket_pens, hip_rag
                Palette = ShopkeeperPalette(),
                HeightScale = HeightScaleFor(ShopkeeperHeight),
                WidthScale = 1f
            };
        }

        /// <summary>CustomerDefault preset: 1.76 m, denim jacket, trucker cap, jeans, work boots, Dust Denim palette. Customer spawns re-roll parts/palette/name from the pools.</summary>
        public static CharacterRecipe CustomerDefault()
        {
            return new CharacterRecipe
            {
                Archetype = CharacterArchetype.Customer,
                Seed = 0,
                DisplayName = CharacterNames.CustomerDefaultName,
                Build = CharacterPartIds.BuildAverage,
                Head = CharacterPartIds.HeadLong,
                Hair = CharacterPartIds.HairShort,
                FacialHair = CharacterPartIds.FacialHairStubble,
                Hat = CharacterPartIds.HatTruckerCap,
                Top = CharacterPartIds.TopDenimJacket,
                Apron = CharacterPartIds.ApronNone,
                Bottom = CharacterPartIds.BottomJeans,
                Shoes = CharacterPartIds.ShoesWorkBoots,
                Accessory = CharacterPartIds.AccessoryNone,
                Details = CharacterDetails.None, // catalogue preset: no details; seeded Customer() adds 1-3
                Palette = CustomerDefaultPalette(),
                HeightScale = HeightScaleFor(CustomerDefaultHeight),
                WidthScale = 1f
            };
        }

        /// <summary>Cop preset: 1.84 m, navy uniform shirt, cop cap, moustache, dress shoes, holster (swap holster for radio for the radio cop).</summary>
        public static CharacterRecipe Cop()
        {
            return new CharacterRecipe
            {
                Archetype = CharacterArchetype.Cop,
                Seed = 0,
                DisplayName = CharacterNames.CopDefaultName,
                Build = CharacterPartIds.BuildAverage,
                Head = CharacterPartIds.HeadSquare,
                Hair = CharacterPartIds.HairShort,
                FacialHair = CharacterPartIds.FacialHairMoustache,
                Hat = CharacterPartIds.HatCopCap,
                Top = CharacterPartIds.TopCopUniform,
                Apron = CharacterPartIds.ApronNone,
                Bottom = CharacterPartIds.BottomTrousers,
                Shoes = CharacterPartIds.ShoesDressShoes,
                Accessory = CharacterPartIds.AccessoryHolster,
                Details = CharacterDetails.Signature(CharacterArchetype.Cop), // duty_belt, shoulder_mic (+ seeded extra in Cop(seed))
                Palette = CopPalette(),
                HeightScale = HeightScaleFor(CopHeight),
                WidthScale = 1f
            };
        }

        /// <summary>Rosa the Botanist (L2-07): 1.66 m, slim, chambray shirt + rolled sleeves (shirt), olive canvas apron, work pants, work boots, bun, no hat, hands free; "Rosa". Model key "Botanist".</summary>
        public static CharacterRecipe Botanist()
        {
            return new CharacterRecipe
            {
                Archetype = CharacterArchetype.Botanist,
                Seed = 0,
                DisplayName = CharacterNames.BotanistName,
                Build = CharacterPartIds.BuildSlim,
                Head = CharacterPartIds.HeadRound,
                Hair = CharacterPartIds.HairBun,
                FacialHair = CharacterPartIds.FacialHairNone,
                Hat = CharacterPartIds.HatNone,
                Top = CharacterPartIds.TopShirt,
                Apron = CharacterPartIds.ApronCanvas,
                Bottom = CharacterPartIds.BottomWorkPants,
                Shoes = CharacterPartIds.ShoesWorkBoots,
                Accessory = CharacterPartIds.AccessoryNone,
                Details = CharacterDetails.Signature(CharacterArchetype.Botanist), // garden_gloves, bandana, apron_shears
                Palette = BotanistPalette(),
                HeightScale = HeightScaleFor(BotanistHeight),
                WidthScale = 1f
            };
        }

        /// <summary>Validation helper: every preset + palette set must be well-formed (used by the harness and tests).</summary>
        public static List<string> ValidateAll()
        {
            List<string> errors = new List<string>();
            CharacterRecipe[] fixedRecipes = { Player(), Darlene(), Randy(), Shopkeeper(), CustomerDefault(), Cop(), Botanist() };
            for (int i = 0; i < fixedRecipes.Length; i++)
            {
                List<string> e = fixedRecipes[i].Validate();
                for (int j = 0; j < e.Count; j++) errors.Add(fixedRecipes[i].Archetype + "/" + fixedRecipes[i].DisplayName + ": " + e[j]);
            }
            for (int i = 0; i < CustomerPalettes.Length; i++)
            {
                List<string> e = CustomerPalettes[i].Validate();
                for (int j = 0; j < e.Count; j++) errors.Add("CustomerPalettes[" + i + "]: " + e[j]);
            }
            return errors;
        }
    }
}
