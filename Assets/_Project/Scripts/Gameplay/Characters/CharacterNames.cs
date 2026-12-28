using System;

namespace Underlord.Gameplay.Characters
{
    /// <summary>
    /// Display-name pools and fallbacks for procedurally generated characters
    /// (docs/art/characters/modular-kit.json: customerVariation.firstNames, copNames, presets).
    /// Customers draw from <see cref="CustomerFirstNames"/> (36), cops from <see cref="OfficerNames"/>
    /// (10, "Officer &lt;Surname&gt;"); fixed characters keep their preset name ("The Suit", "Darlene",
    /// "Randy", "Shopkeeper", "Rosa"). A missing / blank name resolves to a role fallback ("Regular"
    /// for customers, "Night cop" for cops) so a nameplate never shows an empty label.
    /// </summary>
    public static class CharacterNames
    {
        public const string CustomerFallback = "Regular";
        public const string CopFallback = "Night cop";
        public const string PlayerName = "The Suit";
        public const string DarleneName = "Darlene";
        public const string RandyName = "Randy";
        public const string ShopkeeperName = "Shopkeeper";
        public const string BotanistName = "Rosa";
        public const string CustomerDefaultName = "Customer";
        public const string CopDefaultName = "Officer";

        /// <summary>Customer first names (36, modular-kit.json customerVariation.firstNames). Deterministic pick: index = rng.NextInt(Length).</summary>
        public static readonly string[] CustomerFirstNames =
        {
            "Earl", "Marla", "Dottie", "Wayne", "Loretta", "Roy",
            "Verna", "Clyde", "Bonnie", "Dwight", "Jolene", "Harlan",
            "Otis", "Delma", "Kay", "Merle", "Tammy", "Grady",
            "Nadine", "Chester", "Patsy", "Lyle", "Wanda", "Everett",
            "June", "Dale", "Faye", "Leon", "Rita", "Boyd",
            "Charlene", "Emmett", "Trudy", "Virgil", "Norma", "Rufus"
        };

        /// <summary>Night-cop officer names (10, modular-kit.json copNames). Deterministic pick: index = rng.NextInt(Length).</summary>
        public static readonly string[] OfficerNames =
        {
            "Officer Tatum", "Officer Hollis", "Officer Driskell", "Officer Pruitt", "Officer Cutler",
            "Officer Mabry", "Officer Stroud", "Officer Wexler", "Officer Fenwick", "Officer Garrity"
        };

        /// <summary>
        /// Returns <paramref name="displayName"/> trimmed when it has content, otherwise the role
        /// fallback for <paramref name="archetype"/> ("Regular", "Night cop", "Darlene", ...).
        /// </summary>
        public static string Resolve(string displayName, CharacterArchetype archetype)
        {
            if (!string.IsNullOrEmpty(displayName))
            {
                string trimmed = displayName.Trim();
                if (trimmed.Length > 0) return trimmed;
            }
            return Fallback(archetype);
        }

        /// <summary>Role fallback name used when a character has no display name.</summary>
        public static string Fallback(CharacterArchetype archetype)
        {
            switch (archetype)
            {
                case CharacterArchetype.Player: return PlayerName;
                case CharacterArchetype.Darlene: return DarleneName;
                case CharacterArchetype.Randy: return RandyName;
                case CharacterArchetype.Shopkeeper: return ShopkeeperName;
                case CharacterArchetype.Cop: return CopFallback;
                case CharacterArchetype.Botanist: return BotanistName;
                case CharacterArchetype.Customer: return CustomerFallback;
                default: return CustomerFallback;
            }
        }

        /// <summary>Name at <paramref name="index"/> (wrapped into the pool; safe for negative indices and empty pools).</summary>
        public static string CustomerNameAt(int index)
        {
            if (CustomerFirstNames.Length == 0) return CustomerFallback;
            int i = index % CustomerFirstNames.Length;
            if (i < 0) i += CustomerFirstNames.Length;
            return CustomerFirstNames[i];
        }

        /// <summary>Officer name at <paramref name="index"/> (wrapped into the pool; safe for negative indices).</summary>
        public static string OfficerNameAt(int index)
        {
            if (OfficerNames.Length == 0) return CopFallback;
            int i = index % OfficerNames.Length;
            if (i < 0) i += OfficerNames.Length;
            return OfficerNames[i];
        }

        /// <summary>True when <paramref name="name"/> is one of the customer names or the "Regular" fallback.</summary>
        public static bool IsValidCustomerName(string name)
        {
            if (string.Equals(name, CustomerFallback, StringComparison.Ordinal)) return true;
            return IndexOf(CustomerFirstNames, name) >= 0;
        }

        /// <summary>True when <paramref name="name"/> is one of the officer names or the "Night cop" fallback.</summary>
        public static bool IsValidOfficerName(string name)
        {
            if (string.Equals(name, CopFallback, StringComparison.Ordinal)) return true;
            return IndexOf(OfficerNames, name) >= 0;
        }

        private static int IndexOf(string[] pool, string value)
        {
            if (value == null) return -1;
            for (int i = 0; i < pool.Length; i++)
            {
                if (string.Equals(pool[i], value, StringComparison.Ordinal)) return i;
            }
            return -1;
        }
    }
}
