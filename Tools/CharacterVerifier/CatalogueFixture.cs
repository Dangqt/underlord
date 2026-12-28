// Catalogue fixture for CharacterVerifier: reads docs/art/characters/modular-kit.json (Juno's
// catalogue, the single source of truth for presets, pools, palettes, constants and presetTris)
// when the file can be found by walking up from the working directory / app base directory.
// When it is missing, the tests fall back to the hardcoded goldens below (and say so on stdout)
// so the harness still runs from an exported copy without the docs tree.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Underlord.CharacterVerifier
{
    /// <summary>Insertion-ordered JSON object (key order matters for the constants list and palette keys).</summary>
    public sealed class JsonObject
    {
        private readonly List<string> _keys = new List<string>();
        private readonly Dictionary<string, object> _values = new Dictionary<string, object>(StringComparer.Ordinal);

        public IList<string> Keys { get { return _keys; } }
        public int Count { get { return _keys.Count; } }

        public void Add(string key, object value)
        {
            if (!_values.ContainsKey(key)) _keys.Add(key);
            _values[key] = value;
        }

        public bool Has(string key)
        {
            return _values.ContainsKey(key);
        }

        public object this[string key]
        {
            get
            {
                object v;
                return _values.TryGetValue(key, out v) ? v : null;
            }
        }
    }

    /// <summary>Minimal JSON reader (objects, arrays, strings, numbers, booleans, null) — no external packages.</summary>
    public static class MiniJson
    {
        public static object Parse(string text)
        {
            int i = 0;
            object value = ParseValue(text, ref i);
            SkipWs(text, ref i);
            if (i != text.Length) throw new FormatException("trailing content at " + i);
            return value;
        }

        private static void SkipWs(string s, ref int i)
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\n' || s[i] == '\r')) i++;
        }

        private static object ParseValue(string s, ref int i)
        {
            SkipWs(s, ref i);
            if (i >= s.Length) throw new FormatException("unexpected end of JSON");
            char c = s[i];
            if (c == '{') return ParseObject(s, ref i);
            if (c == '[') return ParseArray(s, ref i);
            if (c == '"') return ParseString(s, ref i);
            if (c == 't') { Expect(s, ref i, "true"); return true; }
            if (c == 'f') { Expect(s, ref i, "false"); return false; }
            if (c == 'n') { Expect(s, ref i, "null"); return null; }
            return ParseNumber(s, ref i);
        }

        private static void Expect(string s, ref int i, string literal)
        {
            if (i + literal.Length > s.Length || string.CompareOrdinal(s, i, literal, 0, literal.Length) != 0)
            {
                throw new FormatException("expected " + literal + " at " + i);
            }
            i += literal.Length;
        }

        private static JsonObject ParseObject(string s, ref int i)
        {
            JsonObject obj = new JsonObject();
            i++; // {
            SkipWs(s, ref i);
            if (i < s.Length && s[i] == '}') { i++; return obj; }
            while (true)
            {
                SkipWs(s, ref i);
                if (i >= s.Length || s[i] != '"') throw new FormatException("expected key at " + i);
                string key = ParseString(s, ref i);
                SkipWs(s, ref i);
                if (i >= s.Length || s[i] != ':') throw new FormatException("expected ':' at " + i);
                i++;
                obj.Add(key, ParseValue(s, ref i));
                SkipWs(s, ref i);
                if (i >= s.Length) throw new FormatException("unterminated object");
                if (s[i] == ',') { i++; continue; }
                if (s[i] == '}') { i++; return obj; }
                throw new FormatException("expected ',' or '}' at " + i);
            }
        }

        private static List<object> ParseArray(string s, ref int i)
        {
            List<object> list = new List<object>();
            i++; // [
            SkipWs(s, ref i);
            if (i < s.Length && s[i] == ']') { i++; return list; }
            while (true)
            {
                list.Add(ParseValue(s, ref i));
                SkipWs(s, ref i);
                if (i >= s.Length) throw new FormatException("unterminated array");
                if (s[i] == ',') { i++; continue; }
                if (s[i] == ']') { i++; return list; }
                throw new FormatException("expected ',' or ']' at " + i);
            }
        }

        private static string ParseString(string s, ref int i)
        {
            StringBuilder sb = new StringBuilder();
            i++; // opening quote
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\')
                {
                    sb.Append(c);
                    continue;
                }
                if (i >= s.Length) break;
                char e = s[i++];
                switch (e)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (i + 4 > s.Length) throw new FormatException("bad \\u escape");
                        sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        i += 4;
                        break;
                    default: throw new FormatException("bad escape \\" + e);
                }
            }
            throw new FormatException("unterminated string");
        }

        private static double ParseNumber(string s, ref int i)
        {
            int start = i;
            while (i < s.Length && ("+-0123456789.eE".IndexOf(s[i]) >= 0)) i++;
            if (i == start) throw new FormatException("unexpected character '" + s[i] + "' at " + i);
            return double.Parse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
        }
    }

    public struct PresetCard
    {
        public string DisplayName;
        public string Archetype;
        public float HeightMeters;
        public string[] Slots;    // build, head, hair, facial_hair, hat, top, apron, bottom, shoes, accessory
        public string[] Palette;  // skin, hair, top, topAccent, apron, bottom, shoes, accessory
    }

    /// <summary>
    /// Access to the catalogue values the tests compare the C# generator against. Loaded from
    /// docs/art/characters/modular-kit.json when present (walking up from the current directory and
    /// the app base directory); otherwise the hardcoded fallback goldens below are returned.
    /// </summary>
    public static class Catalogue
    {
        public const string RelativePath = "docs/art/characters/modular-kit.json";

        public static readonly string[] PresetNames = { "Player", "Darlene", "Randy", "Shopkeeper", "CustomerDefault", "Cop" };
        public static readonly string[] SlotNames = { "build", "head", "hair", "facial_hair", "hat", "top", "apron", "bottom", "shoes", "accessory" };
        public static readonly string[] PaletteSlotNames = { "skin", "hair", "top", "topAccent", "apron", "bottom", "shoes", "accessory" };

        public static bool Loaded { get; private set; }
        public static string LoadedPath { get; private set; }
        public static string FailedReason { get; private set; }
        public static string StatusLine { get; private set; }

        private static JsonObject _root;

        static Catalogue()
        {
            Load();
        }

        // ---------------------------------------------------------------------------------------------
        //  Loading
        // ---------------------------------------------------------------------------------------------

        private static void Load()
        {
            string found = FindCatalogueFile();
            if (found == null)
            {
                StatusLine = "  [catalogue] " + RelativePath + " not found (searched up from cwd and app base) - using hardcoded fallback goldens";
                Console.WriteLine(StatusLine);
                return;
            }
            try
            {
                JsonObject root = MiniJson.Parse(File.ReadAllText(found)) as JsonObject;
                if (root == null) throw new FormatException("root is not a JSON object");
                _root = root;
                Loaded = true;
                LoadedPath = found;
                StatusLine = "  [catalogue] loaded " + RelativePath + " v" + GetString(_root, "version") + " - comparing against the live catalogue";
            }
            catch (Exception ex)
            {
                _root = null;
                Loaded = false;
                FailedReason = ex.Message;
                StatusLine = "  [catalogue] could not read " + found + " (" + ex.Message + ") - using hardcoded fallback goldens";
            }
            Console.WriteLine(StatusLine);
        }

        private static string FindCatalogueFile()
        {
            string[] starts = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            for (int s = 0; s < starts.Length; s++)
            {
                if (string.IsNullOrEmpty(starts[s])) continue;
                DirectoryInfo dir;
                try
                {
                    dir = new DirectoryInfo(starts[s]);
                }
                catch (Exception)
                {
                    continue;
                }
                for (int depth = 0; depth < 12 && dir != null; depth++)
                {
                    string candidate = Path.Combine(dir.FullName, RelativePath.Replace('/', Path.DirectorySeparatorChar));
                    if (File.Exists(candidate)) return candidate;
                    dir = dir.Parent;
                }
            }
            return null;
        }

        private static string GetString(JsonObject o, string key)
        {
            if (o == null) throw new FormatException("missing object for key " + key);
            if (!o.Has(key)) throw new FormatException("missing key '" + key + "'");
            string s = o[key] as string;
            if (s == null) throw new FormatException("key '" + key + "' is not a string");
            return s;
        }

        private static double GetNumber(JsonObject o, string key)
        {
            if (o == null) throw new FormatException("missing object for key " + key);
            if (!o.Has(key)) throw new FormatException("missing key '" + key + "'");
            object v = o[key];
            if (!(v is double)) throw new FormatException("key '" + key + "' is not a number");
            return (double)v;
        }

        private static string[] GetStringList(object value, string what)
        {
            List<object> list = value as List<object>;
            if (list == null) throw new FormatException(what + " is not an array");
            string[] result = new string[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                result[i] = list[i] as string;
                if (result[i] == null) throw new FormatException(what + "[" + i + "] is not a string");
            }
            return result;
        }

        // ---------------------------------------------------------------------------------------------
        //  Accessors (live JSON when loaded, fallback goldens otherwise)
        // ---------------------------------------------------------------------------------------------

        /// <summary>paletteSlots (8 keys, in order).</summary>
        public static string[] GetPaletteSlots()
        {
            if (_root != null && _root.Has("paletteSlots")) return GetStringList(_root["paletteSlots"], "paletteSlots");
            return (string[])PaletteSlotNames.Clone();
        }

        /// <summary>Allowed part IDs of one slot from the catalogue "slots" object.</summary>
        public static string[] GetSlotPartIds(string slot)
        {
            if (_root != null)
            {
                JsonObject slots = _root["slots"] as JsonObject;
                if (slots == null || !slots.Has(slot)) throw new FormatException("slots." + slot + " missing in catalogue");
                return GetStringList(slots[slot], "slots." + slot);
            }
            int idx = Array.IndexOf(SlotNames, slot);
            return idx >= 0 ? (string[])FallbackSlotPartIds[idx].Clone() : new string[0];
        }

        /// <summary>Preset names in catalogue file order (Player, Darlene, Randy, Shopkeeper, CustomerDefault, Cop).</summary>
        public static string[] GetPresetNames()
        {
            if (_root != null)
            {
                JsonObject presets = _root["presets"] as JsonObject;
                if (presets == null) throw new FormatException("presets missing in catalogue");
                string[] names = new string[presets.Keys.Count];
                for (int i = 0; i < names.Length; i++) names[i] = presets.Keys[i];
                return names;
            }
            return (string[])PresetNames.Clone();
        }

        /// <summary>One preset card (displayName, archetype, heightMeters, 10 slot IDs, 8 palette hexes in paletteSlots order).</summary>
        public static PresetCard GetPreset(string presetName)
        {
            int fallbackIndex = Array.IndexOf(PresetNames, presetName);
            if (_root != null)
            {
                JsonObject presets = _root["presets"] as JsonObject;
                JsonObject p = presets != null ? presets[presetName] as JsonObject : null;
                if (p == null) throw new FormatException("presets." + presetName + " missing in catalogue");
                PresetCard card = new PresetCard();
                card.DisplayName = GetString(p, "displayName");
                card.Archetype = GetString(p, "archetype");
                card.HeightMeters = (float)GetNumber(p, "heightMeters");
                card.Slots = new string[SlotNames.Length];
                for (int i = 0; i < SlotNames.Length; i++) card.Slots[i] = GetString(p, SlotNames[i]);
                JsonObject pal = p["palette"] as JsonObject;
                if (pal == null) throw new FormatException("presets." + presetName + ".palette missing");
                string[] paletteSlots = GetPaletteSlots();
                if (pal.Keys.Count != paletteSlots.Length) throw new FormatException("presets." + presetName + ".palette has " + pal.Keys.Count + " keys, expected " + paletteSlots.Length);
                card.Palette = new string[paletteSlots.Length];
                for (int i = 0; i < paletteSlots.Length; i++)
                {
                    if (pal.Keys[i] != paletteSlots[i]) throw new FormatException("presets." + presetName + ".palette key " + i + " is '" + pal.Keys[i] + "', expected '" + paletteSlots[i] + "'");
                    card.Palette[i] = GetString(pal, paletteSlots[i]);
                }
                return card;
            }
            if (fallbackIndex < 0) throw new ArgumentException("unknown preset " + presetName);
            return FallbackPresets[fallbackIndex];
        }

        /// <summary>catalogue presetTris[presetName].total (the catalogue's own tri count, before our rolled-sleeve +64).</summary>
        public static int GetPresetTrisTotal(string presetName)
        {
            if (_root != null)
            {
                JsonObject presetTris = _root["presetTris"] as JsonObject;
                JsonObject p = presetTris != null ? presetTris[presetName] as JsonObject : null;
                if (p == null) throw new FormatException("presetTris." + presetName + " missing in catalogue");
                return (int)Math.Round(GetNumber(p, "total"));
            }
            int fallbackIndex = Array.IndexOf(PresetNames, presetName);
            if (fallbackIndex < 0) throw new ArgumentException("unknown preset " + presetName);
            return FallbackPresetTris[fallbackIndex];
        }

        /// <summary>customerVariation[pool] (build, head, hair, facial_hair, hat, top, apron, bottom, shoes, accessory).</summary>
        public static string[] GetPool(string pool)
        {
            if (_root != null)
            {
                JsonObject variation = _root["customerVariation"] as JsonObject;
                if (variation == null || !variation.Has(pool)) throw new FormatException("customerVariation." + pool + " missing in catalogue");
                return GetStringList(variation[pool], "customerVariation." + pool);
            }
            for (int i = 0; i < SlotNames.Length; i++)
            {
                if (SlotNames[i] == pool) return (string[])FallbackPools[i].Clone();
            }
            throw new ArgumentException("unknown pool " + pool);
        }

        public static string[] GetCustomerPaletteLabels()
        {
            if (_root != null)
            {
                List<object> palettes = CustomerVariationPalettes();
                string[] labels = new string[palettes.Count];
                for (int i = 0; i < palettes.Count; i++) labels[i] = GetString(palettes[i] as JsonObject, "label");
                return labels;
            }
            return (string[])FallbackPaletteLabels.Clone();
        }

        /// <summary>customerVariation.palettes: [set][slot] hex strings in paletteSlots order.</summary>
        public static string[][] GetCustomerPalettes()
        {
            if (_root != null)
            {
                List<object> palettes = CustomerVariationPalettes();
                string[] slots = GetPaletteSlots();
                string[][] result = new string[palettes.Count][];
                for (int i = 0; i < palettes.Count; i++)
                {
                    JsonObject pal = palettes[i] as JsonObject;
                    if (pal == null) throw new FormatException("customerVariation.palettes[" + i + "] is not an object");
                    if (pal.Keys.Count != slots.Length + 1) throw new FormatException("customerVariation.palettes[" + i + "] key count " + pal.Keys.Count);
                    result[i] = new string[slots.Length];
                    for (int k = 0; k < slots.Length; k++) result[i][k] = GetString(pal, slots[k]);
                }
                return result;
            }
            return (string[][])FallbackCustomerPalettes.Clone();
        }

        private static List<object> CustomerVariationPalettes()
        {
            JsonObject variation = _root["customerVariation"] as JsonObject;
            List<object> palettes = variation != null ? variation["palettes"] as List<object> : null;
            if (palettes == null) throw new FormatException("customerVariation.palettes missing in catalogue");
            return palettes;
        }

        public static string[] GetFirstNames()
        {
            if (_root != null)
            {
                JsonObject variation = _root["customerVariation"] as JsonObject;
                if (variation == null) throw new FormatException("customerVariation missing in catalogue");
                return GetStringList(variation["firstNames"], "customerVariation.firstNames");
            }
            return (string[])FallbackFirstNames.Clone();
        }

        public static string[] GetCopNames()
        {
            if (_root != null) return GetStringList(_root["copNames"], "copNames");
            return (string[])FallbackCopNames.Clone();
        }

        /// <summary>catalogue "constants" object: names in file order (eyeInk, plaidCream, ...).</summary>
        public static string[] GetConstantNames()
        {
            if (_root != null)
            {
                JsonObject constants = _root["constants"] as JsonObject;
                if (constants == null) throw new FormatException("constants missing in catalogue");
                string[] names = new string[constants.Keys.Count];
                for (int i = 0; i < names.Length; i++) names[i] = constants.Keys[i];
                return names;
            }
            return (string[])FallbackConstantNames.Clone();
        }

        /// <summary>catalogue "constants" hexes in the same order as GetConstantNames().</summary>
        public static string[] GetConstantHexes()
        {
            if (_root != null)
            {
                JsonObject constants = _root["constants"] as JsonObject;
                if (constants == null) throw new FormatException("constants missing in catalogue");
                string[] hexes = new string[constants.Keys.Count];
                for (int i = 0; i < hexes.Length; i++) hexes[i] = GetString(constants[constants.Keys[i]] as JsonObject, "hex");
                return hexes;
            }
            return (string[])FallbackConstantHexes.Clone();
        }

        public static float GetHeightMin()
        {
            if (_root != null)
            {
                JsonObject h = _root["heightMeters"] as JsonObject;
                if (h == null) throw new FormatException("heightMeters missing in catalogue");
                return (float)GetNumber(h, "min");
            }
            return 1.58f;
        }

        public static float GetHeightMax()
        {
            if (_root != null)
            {
                JsonObject h = _root["heightMeters"] as JsonObject;
                if (h == null) throw new FormatException("heightMeters missing in catalogue");
                return (float)GetNumber(h, "max");
            }
            return 1.88f;
        }

        // ---------------------------------------------------------------------------------------------
        //  Fallback goldens (only used when modular-kit.json cannot be found)
        // ---------------------------------------------------------------------------------------------

        private static readonly PresetCard[] FallbackPresets =
        {
            new PresetCard
            {
                DisplayName = "The Suit", Archetype = "Player", HeightMeters = 1.80f,
                Slots = new[] { "average", "square", "short", "none", "none", "suit", "none", "trousers", "dress_shoes", "tie" },
                Palette = new[] { "#CFA07F", "#2B2420", "#2E323D", "#E8E3D8", "#20242E", "#2E323D", "#1D1B19", "#17191F" }
            },
            new PresetCard
            {
                DisplayName = "Darlene", Archetype = "Darlene", HeightMeters = 1.68f,
                Slots = new[] { "slim", "round", "ponytail", "none", "trucker_cap", "plaid_flannel", "none", "jeans", "work_boots", "crate" },
                Palette = new[] { "#D9A17C", "#5A3A26", "#A8322A", "#6E211F", "#2E2A26", "#3E5878", "#4A3628", "#7A4A2E" }
            },
            new PresetCard
            {
                DisplayName = "Randy", Archetype = "Randy", HeightMeters = 1.80f,
                Slots = new[] { "burly", "square", "grey_short", "full_grey", "none", "shirt", "canvas_apron", "trousers", "work_boots", "none" },
                Palette = new[] { "#C98F6B", "#B8B6B0", "#7FA3C4", "#5A7896", "#3A322C", "#2E2C2A", "#3A2A1E", "#C9C7C0" }
            },
            new PresetCard
            {
                DisplayName = "Shopkeeper", Archetype = "Shopkeeper", HeightMeters = 1.74f,
                Slots = new[] { "average", "long", "bald_thin", "stubble", "none", "shirt", "canvas_apron", "work_pants", "work_boots", "glasses" },
                Palette = new[] { "#C99B78", "#8E8478", "#B4A07A", "#8C7A58", "#6B5742", "#5A5148", "#3E2E22", "#2A2622" }
            },
            new PresetCard
            {
                DisplayName = "Customer", Archetype = "Customer", HeightMeters = 1.76f,
                Slots = new[] { "average", "long", "short", "stubble", "trucker_cap", "denim_jacket", "none", "jeans", "work_boots", "none" },
                Palette = new[] { "#C99A76", "#4A3A2C", "#4F6B8A", "#C9B594", "#2E2A26", "#3E5878", "#4A3628", "#8A5A44" }
            },
            new PresetCard
            {
                DisplayName = "Officer", Archetype = "Cop", HeightMeters = 1.84f,
                Slots = new[] { "average", "square", "short", "moustache", "cop_cap", "cop_uniform", "none", "trousers", "dress_shoes", "holster" },
                Palette = new[] { "#C68E6C", "#3B3129", "#27344F", "#C29B5F", "#1B2338", "#27344F", "#1D1B19", "#15171C" }
            }
        };

        private static readonly int[] FallbackPresetTris = { 1168, 1636, 1300, 1336, 1216, 1232 };

        private static readonly string[][] FallbackSlotPartIds =
        {
            new[] { "slim", "average", "burly" },
            new[] { "round", "long", "square", "soft" },
            new[] { "bald_thin", "short", "parted", "bun", "ponytail", "curly", "grey_short", "mop" },
            new[] { "none", "moustache", "full_grey", "stubble" },
            new[] { "none", "trucker_cap", "fedora", "hard_hat", "cop_cap" },
            new[] { "shirt", "plaid_flannel", "suit", "cop_uniform", "tank_top", "denim_jacket" },
            new[] { "none", "canvas_apron" },
            new[] { "jeans", "trousers", "work_pants" },
            new[] { "work_boots", "dress_shoes", "sneakers" },
            new[] { "none", "tie", "crate", "radio", "holster", "glasses", "tool_belt" }
        };

        private static readonly string[][] FallbackPools =
        {
            new[] { "slim", "average", "burly" },
            new[] { "round", "long", "square", "soft" },
            new[] { "bald_thin", "short", "parted", "bun", "ponytail", "curly", "grey_short", "mop" },
            new[] { "none", "moustache", "full_grey", "stubble" },
            new[] { "none", "trucker_cap", "fedora", "hard_hat" },
            new[] { "shirt", "plaid_flannel", "tank_top", "denim_jacket" },
            new[] { "none" },
            new[] { "jeans", "trousers", "work_pants" },
            new[] { "work_boots", "dress_shoes", "sneakers" },
            new[] { "none", "tie", "radio", "glasses", "tool_belt" }
        };

        private static readonly string[] FallbackPaletteLabels =
        {
            "Dust Denim", "Oilfield Khaki", "Spur Regular", "Sunday Best", "Tank Summer",
            "Hardware Clerk", "Ranch Tan", "Night Shift", "Old Timer"
        };

        private static readonly string[][] FallbackCustomerPalettes =
        {
            new[] { "#C99A76", "#4A3A2C", "#4F6B8A", "#C9B594", "#2E2A26", "#3E5878", "#4A3628", "#8A5A44" },
            new[] { "#B98562", "#2E2620", "#B49B6A", "#7A6240", "#2E2A26", "#5E5446", "#3A2A1E", "#7A4A2E" },
            new[] { "#D4A585", "#7A5A3A", "#B4532A", "#6E3418", "#3A322C", "#404857", "#3B2C20", "#6B4A32" },
            new[] { "#D6AA88", "#3A2E26", "#6E6A62", "#E3D2AE", "#3A2A24", "#2E2C2A", "#1D1B19", "#5A2622" },
            new[] { "#C08C68", "#241E1A", "#7E8C6A", "#4F5A42", "#2E2A26", "#4A4F58", "#3E3A36", "#9A6A3C" },
            new[] { "#C69B7A", "#6B5A48", "#6F8C7A", "#48604F", "#3A322C", "#4A433C", "#3A2A1E", "#6B5742" },
            new[] { "#A9744F", "#5A3A26", "#C9B594", "#8A6A46", "#2E2A26", "#5A4632", "#3A2A1E", "#7A4A2E" },
            new[] { "#B7835F", "#8E8478", "#3E4A5C", "#8E9AA8", "#2E2A26", "#2E2C2A", "#2A2622", "#4F5661" },
            new[] { "#C99B78", "#C2BFB8", "#7A6A55", "#5C4E3E", "#3A322C", "#4A4238", "#3A2A1E", "#6E6258" }
        };

        private static readonly string[] FallbackFirstNames =
        {
            "Earl", "Marla", "Dottie", "Wayne", "Loretta", "Roy", "Verna", "Clyde", "Bonnie", "Dwight", "Jolene", "Harlan",
            "Otis", "Delma", "Kay", "Merle", "Tammy", "Grady", "Nadine", "Chester", "Patsy", "Lyle", "Wanda", "Everett",
            "June", "Dale", "Faye", "Leon", "Rita", "Boyd", "Charlene", "Emmett", "Trudy", "Virgil", "Norma", "Rufus"
        };

        private static readonly string[] FallbackCopNames =
        {
            "Officer Tatum", "Officer Hollis", "Officer Driskell", "Officer Pruitt", "Officer Cutler",
            "Officer Mabry", "Officer Stroud", "Officer Wexler", "Officer Fenwick", "Officer Garrity"
        };

        private static readonly string[] FallbackConstantNames =
        {
            "eyeInk", "plaidCream", "hardHatYellow", "suitLapel", "denimCuff", "denimPatch", "canvasDouble", "bootSole",
            "sneakerToe", "sneakerSole", "crateWood", "bottleAmber", "labelCream", "bottleCap", "radioGrille", "gunMetal",
            "woodHandle", "steel", "lensGlass"
        };

        private static readonly string[] FallbackConstantHexes =
        {
            "#1E1A18", "#E3D2AE", "#D9A227", "#3A404E", "#5B7898", "#9C8A6B", "#6B5B45", "#1E1A17", "#E3D2AE", "#D8D2C4",
            "#5A3E2B", "#8A5A1E", "#E3D2AE", "#2E2A26", "#3A3A3E", "#26262A", "#6B4A2E", "#9A968C", "#1E2A33"
        };
    }
}
