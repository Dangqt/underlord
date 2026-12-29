using System;
using Underlord.Core;

namespace Underlord.Gameplay.Characters
{
    /// <summary>
    /// Deterministic recipe factory: archetype + seed -> CharacterRecipe
    /// (docs/art/characters/modular-kit.json v1.0 presets + customerVariation + copNames).
    ///
    ///   ForArchetype(Player | Darlene | Randy | Shopkeeper, seed) -> the fixed preset (seed ignored).
    ///   ForArchetype(Cop, seed)     -> the Cop preset (uniform coat, cop cap, holster, 1.84 m) with
    ///                                 displayName from OfficerNames picked by seed and Details =
    ///                                 CharacterDetails.ForCop(seed) (duty_belt, shoulder_mic + 1 seeded extra).
    ///   ForArchetype(Customer, seed)-> one part from each flat customerVariation pool (apron is
    ///                                 always none), one of the 9 palette sets, one of the 36 first
    ///                                 names, height 1.58 + ((seed >>> 8) % 31) / 100 m (1.58-1.88 m),
    ///                                 Details = CharacterDetails.ForCustomer(seed, r) (1-3 seeded accessories).
    ///   ForArchetype(Botanist, seed)-> the fixed Rosa preset (CharacterPresets.Botanist(), 1.66 m,
    ///                                 seed ignored) — Level 2 "Small Empire", L2-07.
    ///
    /// Randomness comes only from Underlord.Core.DeterministicRng (SplitMix64 seeded from key + seed +
    /// salt: "character:customer"/1101, "character:cop"/1102), so the same (archetype, seed) always
    /// yields an identical recipe, name included, on every platform. Never UnityEngine.Random,
    /// DateTime or Guid.
    /// </summary>
    public static class CharacterRecipeGenerator
    {
        public const string RngKeyPrefix = "character";
        public const int CustomerRngSalt = 1101;
        public const int CopRngSalt = 1102;

        public const float CustomerMinHeight = 1.58f;
        public const float CustomerMaxHeight = 1.88f;

        // ---- customer pools (flat sets, modular-kit.json customerVariation) ----
        public static readonly string[] CustomerBuilds = { "slim", "average", "burly" };
        public static readonly string[] CustomerHeads = { "round", "long", "square", "soft" };
        public static readonly string[] CustomerHair = { "bald_thin", "short", "parted", "bun", "ponytail", "curly", "grey_short", "mop" };
        public static readonly string[] CustomerFacialHair = { "none", "moustache", "full_grey", "stubble" };
        public static readonly string[] CustomerHat = { "none", "trucker_cap", "fedora", "hard_hat" };
        public static readonly string[] CustomerTop = { "shirt", "plaid_flannel", "tank_top", "denim_jacket" };
        /// <summary>Customers never wear the canvas apron (reserved for Randy + Shopkeeper); the apron palette slot carries the hat secondary colour instead.</summary>
        public static readonly string[] CustomerApron = { "none" };
        public static readonly string[] CustomerBottom = { "jeans", "trousers", "work_pants" };
        public static readonly string[] CustomerShoes = { "work_boots", "dress_shoes", "sneakers" };
        public static readonly string[] CustomerAccessory = { "none", "tie", "radio", "glasses", "tool_belt" };

        /// <summary>
        /// Recipe for <paramref name="archetype"/> + <paramref name="seed"/>. Fixed presets ignore the seed;
        /// Customer draws parts, palette, name and height from the seeded pools; Cop uses the Cop preset
        /// with an officer name from the pool.
        /// </summary>
        public static CharacterRecipe ForArchetype(CharacterArchetype archetype, int seed)
        {
            switch (archetype)
            {
                case CharacterArchetype.Player: return CharacterPresets.Player();
                case CharacterArchetype.Darlene: return CharacterPresets.Darlene();
                case CharacterArchetype.Randy: return CharacterPresets.Randy();
                case CharacterArchetype.Shopkeeper: return CharacterPresets.Shopkeeper();
                case CharacterArchetype.Cop: return Cop(seed);
                case CharacterArchetype.Botanist: return CharacterPresets.Botanist();
                case CharacterArchetype.Customer: return Customer(seed);
                default: return Customer(seed);
            }
        }

        /// <summary>
        /// Seeded customer: one part from each customerVariation pool, one of the 9 palette sets, a
        /// first name from the 36-name pool, and height 1.58 + ((seed >>> 8) % 31) / 100 m.
        /// </summary>
        public static CharacterRecipe Customer(int seed)
        {
            DeterministicRng rng = DeterministicRng.Create(RngKeyPrefix + ":customer", seed, CustomerRngSalt);
            CharacterRecipe r = new CharacterRecipe();
            r.Archetype = CharacterArchetype.Customer;
            r.Seed = seed;
            r.Build = CustomerBuilds[rng.NextInt(CustomerBuilds.Length)];
            r.Head = CustomerHeads[rng.NextInt(CustomerHeads.Length)];
            r.Hair = CustomerHair[rng.NextInt(CustomerHair.Length)];
            r.FacialHair = CustomerFacialHair[rng.NextInt(CustomerFacialHair.Length)];
            r.Hat = CustomerHat[rng.NextInt(CustomerHat.Length)];
            r.Top = CustomerTop[rng.NextInt(CustomerTop.Length)];
            r.Apron = CustomerApron[rng.NextInt(CustomerApron.Length)];
            r.Bottom = CustomerBottom[rng.NextInt(CustomerBottom.Length)];
            r.Shoes = CustomerShoes[rng.NextInt(CustomerShoes.Length)];
            r.Accessory = CustomerAccessory[rng.NextInt(CustomerAccessory.Length)];
            r.Palette = CharacterPresets.CustomerPalettes[rng.NextInt(CharacterPresets.CustomerPalettes.Length)].Clone();
            r.DisplayName = CharacterNames.CustomerNameAt(rng.NextInt(CharacterNames.CustomerFirstNames.Length));
            r.HeightScale = CharacterPresets.HeightScaleFor(CustomerHeightMeters(seed));
            r.WidthScale = 1f;
            // Visual details (1-3 from CharacterDetails.CustomerPool, filtered by the slots above): own RNG stream
            // ("character:customer:detail"/1103) so the slot/palette/name sequence above is unchanged.
            r.Details = CharacterDetails.ForCustomer(seed, r);
            return r;
        }

        /// <summary>The catalogue height rule: 1.58 + ((seed >>> 8) % 31) / 100 metres (1.58 .. 1.88).</summary>
        public static float CustomerHeightMeters(int seed)
        {
            uint steps = ((uint)seed >> 8) % 31u;
            return CustomerMinHeight + steps * 0.01f;
        }

        /// <summary>The Cop preset (uniform coat, cop cap, holster, 1.84 m) with an officer name from the 10-name pool picked by seed.</summary>
        public static CharacterRecipe Cop(int seed)
        {
            DeterministicRng rng = DeterministicRng.Create(RngKeyPrefix + ":cop", seed, CopRngSalt);
            CharacterRecipe r = CharacterPresets.Cop();
            r.Seed = seed;
            r.DisplayName = CharacterNames.OfficerNameAt(rng.NextInt(CharacterNames.OfficerNames.Length));
            // Visual details: duty_belt + shoulder_mic (signature) + one seeded extra from CharacterDetails.CopExtras
            // (own RNG stream "character:cop:detail"/1104 — the officer-name draw above is unchanged).
            r.Details = CharacterDetails.ForCop(seed);
            return r;
        }
    }
}
