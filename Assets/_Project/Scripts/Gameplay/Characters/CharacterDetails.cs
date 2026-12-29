using System;
using System.Collections.Generic;
using Underlord.Core;

namespace Underlord.Gameplay.Characters
{
    /// <summary>
    /// Visual-detail accessory catalogue for the procedural character kit (docs/art/characters/details.md).
    /// A recipe carries an optional comma-separated list of detail IDs in <see cref="CharacterRecipe.Details"/>
    /// (default "" = none, so every pre-detail recipe — the catalogue presets / cards — builds exactly the
    /// same mesh and triangle count as before). The kit appends each listed detail's primitives after the
    /// ten slot parts (CharacterKit.AppendDetails); details never replace a slot part and never change a
    /// palette slot, so the 10-slot catalogue contract (modular-kit.json) stays intact.
    ///
    /// Determinism: the seeded detail choices use their own DeterministicRng streams (key + salt below),
    /// separate from the slot/palette/name stream in CharacterRecipeGenerator, so adding details never
    /// disturbs a customer's name, parts, palette, height, model key or palette label. Same (archetype,
    /// seed) always yields the same detail list.
    ///
    /// This class is engine-free (only Underlord.Core.DeterministicRng): pure, allocation-light and
    /// unit-testable under dotnet.
    /// </summary>
    public static class CharacterDetails
    {
        /// <summary>No details (the default on every CharacterRecipe).</summary>
        public const string None = "";

        // ---- detail IDs (stable contract: never rename without telling the runtime + tests) ----
        // head
        public const string Earrings = "earrings";
        public const string Beanie = "beanie";
        // neck
        public const string Bandana = "bandana";
        public const string Scarf = "scarf";
        public const string BowTie = "bow_tie";
        public const string Lanyard = "lanyard";
        // torso / apron
        public const string NameTag = "name_tag";
        public const string PocketPens = "pocket_pens";
        public const string PocketPen = "pocket_pen";
        public const string ApronShears = "apron_shears";
        public const string HipRag = "hip_rag";
        public const string BarTowel = "bar_towel";
        public const string WaistApron = "waist_apron";
        public const string Suspenders = "suspenders";
        public const string Hood = "hood";
        // carried / hip
        public const string Satchel = "satchel";
        public const string ToteBag = "tote_bag";
        public const string PaperBag = "paper_bag";
        public const string ToolPouch = "tool_pouch";
        public const string HipFlask = "hip_flask";
        public const string WristWatch = "wrist_watch";
        public const string GardenGloves = "garden_gloves";
        // duty belt (cop)
        public const string DutyBelt = "duty_belt";
        public const string ShoulderMic = "shoulder_mic";
        public const string Flashlight = "flashlight";
        public const string Notepad = "notepad";
        public const string BeltPouches = "belt_pouches";
        public const string Baton = "baton";

        /// <summary>Every known detail ID (order = catalogue order in docs/art/characters/details.md).</summary>
        public static readonly string[] All =
        {
            Earrings, Beanie, Bandana, Scarf, BowTie, Lanyard,
            NameTag, PocketPens, PocketPen, ApronShears, HipRag, BarTowel, WaistApron, Suspenders, Hood,
            Satchel, ToteBag, PaperBag, ToolPouch, HipFlask, WristWatch, GardenGloves,
            DutyBelt, ShoulderMic, Flashlight, Notepad, BeltPouches, Baton
        };

        /// <summary>Seeded pool customers draw from (1-3 per customer, filtered by <see cref="IsApplicable"/> + <see cref="Conflicts"/>).</summary>
        public static readonly string[] CustomerPool =
        {
            Earrings, Beanie, Scarf, Bandana, Lanyard, Hood, Suspenders, WaistApron,
            Satchel, ToteBag, PaperBag, ToolPouch, HipFlask, PocketPen, WristWatch
        };

        /// <summary>Fourth cop detail (on top of the fixed duty belt + shoulder mic) picked by seed.</summary>
        public static readonly string[] CopExtras = { Flashlight, Notepad, BeltPouches, Baton };

        // ---- seeded RNG domains (separate from the slot stream: "character:customer"/1101, "character:cop"/1102) ----
        public const string CustomerRngKey = "character:customer:detail";
        public const int CustomerRngSalt = 1103;
        public const string CopRngKey = "character:cop:detail";
        public const int CopRngSalt = 1104;

        public const int CustomerMinDetails = 1;
        public const int CustomerMaxDetails = 3;

        /// <summary>Upper bound on the triangles any single detail adds (asserted per detail in CharacterVerifier).</summary>
        public const int MaxDetailTriangles = 96;

        /// <summary>True when <paramref name="id"/> is one of <see cref="All"/>.</summary>
        public static bool IsKnown(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            for (int i = 0; i < All.Length; i++)
            {
                if (string.Equals(All[i], id, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        /// <summary>Splits "a, b,,c" into trimmed, non-empty IDs. Null / blank -> empty array. Never null.</summary>
        public static string[] Parse(string details)
        {
            if (string.IsNullOrEmpty(details)) return new string[0];
            string[] raw = details.Split(',');
            List<string> ids = new List<string>(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                string id = raw[i].Trim();
                if (id.Length > 0) ids.Add(id);
            }
            return ids.ToArray();
        }

        /// <summary>Canonical comma-separated form ("a,b"); blank / empty list -> "" (<see cref="None"/>).</summary>
        public static string Join(IList<string> ids)
        {
            if (ids == null || ids.Count == 0) return None;
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < ids.Count; i++)
            {
                string id = ids[i] != null ? ids[i].Trim() : "";
                if (id.Length == 0) continue;
                if (sb.Length > 0) sb.Append(',');
                sb.Append(id);
            }
            return sb.ToString();
        }

        /// <summary>True when <paramref name="details"/> lists <paramref name="id"/>.</summary>
        public static bool Contains(string details, string id)
        {
            if (string.IsNullOrEmpty(details) || string.IsNullOrEmpty(id)) return false;
            string[] ids = Parse(details);
            for (int i = 0; i < ids.Length; i++)
            {
                if (string.Equals(ids[i], id, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        /// <summary>Arms hang at the sides (not Randy's crossed arms, not Darlene's crate pose).</summary>
        public static bool PoseIsDown(CharacterRecipe recipe)
        {
            if (recipe == null) return true;
            return recipe.Accessory != CharacterPartIds.AccessoryCrate && recipe.Archetype != CharacterArchetype.Randy;
        }

        /// <summary>
        /// Compatibility of a detail with the recipe's slot parts (e.g. a name tag needs the canvas apron,
        /// a hood needs the denim jacket, a beanie needs a bare head with short-ish hair, hand-held bags
        /// need the arms-down pose). Determined from the recipe alone (no other detail), so the seeded
        /// selector and the kit builder agree.
        /// </summary>
        public static bool IsApplicable(CharacterRecipe recipe, string id)
        {
            if (recipe == null || string.IsNullOrEmpty(id)) return false;
            bool down = PoseIsDown(recipe);
            bool apron = recipe.Apron == CharacterPartIds.ApronCanvas;
            switch (id)
            {
                case NameTag:
                case PocketPens:
                case ApronShears:
                case HipRag:
                case BarTowel:
                    return apron;
                case BowTie:
                    return (recipe.Top == CharacterPartIds.TopShirt || recipe.Top == CharacterPartIds.TopPlaidFlannel) && recipe.Archetype != CharacterArchetype.Cop;
                case WaistApron:
                    return !apron; // tied over the waist/hips, under a carried crate too
                case Beanie:
                    if (recipe.Hat != CharacterPartIds.HatNone) return false;
                    return recipe.Hair == CharacterPartIds.HairBaldThin || recipe.Hair == CharacterPartIds.HairShort
                        || recipe.Hair == CharacterPartIds.HairParted || recipe.Hair == CharacterPartIds.HairGreyShort
                        || recipe.Hair == CharacterPartIds.HairPonytail;
                case Hood:
                    return recipe.Top == CharacterPartIds.TopDenimJacket;
                case Suspenders:
                    return recipe.Top == CharacterPartIds.TopShirt && !apron;
                case PaperBag:
                case GardenGloves:
                    return down;
                case ToteBag:
                    return down;
                case PocketPen:
                    return recipe.Top == CharacterPartIds.TopShirt || recipe.Top == CharacterPartIds.TopPlaidFlannel || recipe.Top == CharacterPartIds.TopDenimJacket;
                case Earrings:
                case Scarf:
                case Bandana:
                case Lanyard:
                case Satchel:
                case ToolPouch:
                case HipFlask:
                case WristWatch:
                case DutyBelt:
                case ShoulderMic:
                case Flashlight:
                case Notepad:
                case BeltPouches:
                case Baton:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>True when two details occupy the same spot / read wrong together (symmetric).</summary>
        public static bool Conflicts(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            if (a == b) return true;
            string x = a, y = b;
            if (string.CompareOrdinal(x, y) > 0) { x = b; y = a; }
            // neck pieces: at most one
            if (IsNeck(x) && IsNeck(y)) return true;
            // hood / suspenders / satchel straps share the shoulders
            if (x == Suspenders && (y == Satchel || y == ToteBag || y == Lanyard || y == Hood)) return true;
            if (x == Hood && y == Lanyard) return true;
            if (x == Satchel && (y == ToteBag || y == Lanyard)) return true;
            if (x == ToteBag && y == Lanyard) return true;
            // hip hardware
            if (x == BeltPouches && (y == HipFlask || y == ToolPouch)) return true;
            if (x == Flashlight && (y == Baton || y == BeltPouches)) return true;
            if (x == Baton && y == BeltPouches) return true;
            if (x == ToolPouch && y == Flashlight) return true;
            return false;
        }

        private static bool IsNeck(string id)
        {
            return id == Bandana || id == Scarf || id == BowTie || id == Lanyard;
        }

        /// <summary>
        /// Fixed signature details per archetype (the preset recipes carry these): Darlene bandana +
        /// waist apron, Randy bow tie + bar towel, Shopkeeper name tag + pocket pens + hip rag, Cop
        /// duty belt + shoulder mic (+ one seeded extra via <see cref="ForCop"/>), Botanist garden gloves
        /// + bandana + apron shears. Player / Customer / CustomerDefault carry none here.
        /// </summary>
        public static string Signature(CharacterArchetype archetype)
        {
            switch (archetype)
            {
                case CharacterArchetype.Darlene: return Join(new[] { Bandana, WaistApron });
                case CharacterArchetype.Randy: return Join(new[] { BowTie, BarTowel });
                case CharacterArchetype.Shopkeeper: return Join(new[] { NameTag, PocketPens, HipRag });
                case CharacterArchetype.Cop: return Join(new[] { DutyBelt, ShoulderMic });
                case CharacterArchetype.Botanist: return Join(new[] { GardenGloves, Bandana, ApronShears });
                default: return None;
            }
        }

        /// <summary>Seeded cop details: signature (duty_belt, shoulder_mic) + one of <see cref="CopExtras"/> picked by seed.</summary>
        public static string ForCop(int seed)
        {
            string signature = Signature(CharacterArchetype.Cop);
            DeterministicRng rng = DeterministicRng.Create(CopRngKey, seed, CopRngSalt);
            string extra = CopExtras[rng.NextInt(CopExtras.Length)];
            return signature + "," + extra;
        }

        /// <summary>
        /// Seeded customer details: 1-3 IDs from <see cref="CustomerPool"/> (deterministic from recipe.Seed
        /// only), skipping IDs that are not <see cref="IsApplicable"/> and those that <see cref="Conflicts"/>
        /// with an already-picked ID. Independent RNG stream from the slot pools.
        /// </summary>
        public static string ForCustomer(CharacterRecipe recipe)
        {
            if (recipe == null) return None;
            return ForCustomer(recipe.Seed, recipe);
        }

        /// <summary>Seeded customer details for an explicit seed; <paramref name="recipe"/> supplies the slot parts the choice is filtered by.</summary>
        public static string ForCustomer(int seed, CharacterRecipe recipe)
        {
            DeterministicRng rng = DeterministicRng.Create(CustomerRngKey, seed, CustomerRngSalt);
            int want = CustomerMinDetails + rng.NextInt(CustomerMaxDetails - CustomerMinDetails + 1);
            int offset = rng.NextInt(CustomerPool.Length);
            int stride = 1 + rng.NextInt(CustomerPool.Length - 1);
            List<string> picked = new List<string>(want);
            for (int attempt = 0; attempt < CustomerPool.Length && picked.Count < want; attempt++)
            {
                string id = CustomerPool[(offset + attempt * stride) % CustomerPool.Length];
                if (!IsApplicable(recipe, id)) continue;
                bool clash = false;
                for (int j = 0; j < picked.Count; j++)
                {
                    if (Conflicts(id, picked[j])) { clash = true; break; }
                }
                if (clash) continue;
                picked.Add(id);
            }
            return Join(picked);
        }
    }
}
