using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Shared two-city content fixture for tests (not shipped content): Ashford (home, faction
    /// "reds") and City B (locked until level 2, faction "blues"), Darlene as recruitable crew,
    /// the Rusty Spur as the laundering front, one product, five ingredients, three effects.
    /// </summary>
    public static class Slice
    {
        public const string Ashford = "ashford";
        public const string CityB = "city_b";
        public const string FactionReds = "reds";
        public const string FactionBlues = "blues";
        public const string UnderlinkAce = "ace";
        public const string UnderlinkBruno = "bruno";
        public const string Darlene = "darlene";
        public const string ProductBourbon = "bourbon";
        public const string EffectBigHead = "big_head";
        public const string EffectNeonGlow = "neon_glow";
        public const string EffectHoppy = "hoppy";
        public const string HqAshford = "ashford_hq";
        public const string SpurAshford = "ashford_spur";
        public const string DinerAshford = "ashford_diner";
        public const string HqCityB = "city_b_hq";
        public const string StoreCityB = "city_b_store";
        public const string KindDiveBar = "dive_bar";
        public const string KindDiner = "diner";
        public const string KindHQ = "headquarters";
        public const string TreeRecruitDarlene = "recruit_darlene";
        public const string TreeBuyTheSpur = "buy_the_spur";

        public static BalanceConfig NewConfig()
        {
            // startingCityId is set explicitly here: BalanceConfig defaults it to "" (first catalog
            // city) so no city id literal lives in Core/Sim production code.
            return new BalanceConfig { startingCityId = Ashford };
        }

        public static WorldCatalog BuildCatalog()
        {
            WorldCatalog c = new WorldCatalog();

            c.cities.Add(new CityData
            {
                id = Ashford,
                displayName = "Ashford",
                sceneName = "City_Ashford",
                unlockLevel = 1,
                neighbors = new List<string> { CityB },
                startingFactionId = FactionReds,
                businessSites = new List<string> { HqAshford, SpurAshford, DinerAshford },
                mapPosition = new Vec2(0f, 0f),
                threat = 2
            });
            c.cities.Add(new CityData
            {
                id = CityB,
                displayName = "City B",
                sceneName = "City_B",
                unlockLevel = 2,
                neighbors = new List<string> { Ashford },
                startingFactionId = FactionBlues,
                businessSites = new List<string> { HqCityB, StoreCityB },
                mapPosition = new Vec2(100f, 0f),
                threat = 3
            });

            c.factions.Add(new FactionData
            {
                id = FactionReds,
                displayName = "The Reds",
                color = new ColorRGBA(0.8f, 0.2f, 0.2f, 1f),
                startingCityId = Ashford,
                rivalUnderlinkId = UnderlinkAce,
                aggressionBias = 10
            });
            c.factions.Add(new FactionData
            {
                id = FactionBlues,
                displayName = "The Blues",
                color = new ColorRGBA(0.2f, 0.3f, 0.8f, 1f),
                startingCityId = CityB,
                rivalUnderlinkId = UnderlinkBruno,
                aggressionBias = 0
            });

            c.underlinks.Add(new UnderlinkData
            {
                id = UnderlinkAce,
                displayName = "Ace",
                factionId = FactionReds,
                aggression = 45,
                greed = 30,
                competence = 40,
                dialogueTreeId = ""
            });
            c.underlinks.Add(new UnderlinkData
            {
                id = UnderlinkBruno,
                displayName = "Bruno",
                factionId = FactionBlues,
                aggression = 60,
                greed = 20,
                competence = 35,
                dialogueTreeId = ""
            });
            c.underlinks.Add(new UnderlinkData
            {
                id = Darlene,
                displayName = "Darlene",
                factionId = "",
                aggression = 0,
                greed = 0,
                competence = 70,
                dialogueTreeId = TreeRecruitDarlene,
                bottlesPerDay = 4,
                bottleQuality = 1.0f,
                productionProductId = ProductBourbon
            });

            c.sites.Add(new BusinessSiteData { siteId = HqAshford, cityId = Ashford, kind = KindHQ, incomePerTick = 0, integrityMax = 100, isHQ = true, sceneBindingId = "HQ" });
            c.sites.Add(new BusinessSiteData { siteId = SpurAshford, cityId = Ashford, kind = KindDiveBar, incomePerTick = 25, integrityMax = 100, isHQ = false, sceneBindingId = "Spur" });
            c.sites.Add(new BusinessSiteData { siteId = DinerAshford, cityId = Ashford, kind = KindDiner, incomePerTick = 12, integrityMax = 100, isHQ = false, sceneBindingId = "Diner" });
            c.sites.Add(new BusinessSiteData { siteId = HqCityB, cityId = CityB, kind = KindHQ, incomePerTick = 0, integrityMax = 100, isHQ = true, sceneBindingId = "HQ_B" });
            c.sites.Add(new BusinessSiteData { siteId = StoreCityB, cityId = CityB, kind = KindDiveBar, incomePerTick = 20, integrityMax = 100, isHQ = false, sceneBindingId = "Store_B" });

            c.businesses.Add(new BusinessData { id = "rusty_spur", displayName = "The Rusty Spur", kind = KindDiveBar, askPrice = 300, launderPerDay = 250, respectReqCharm = 40, intimidateDiscount = 100, heatOnIntimidate = 15 });
            c.businesses.Add(new BusinessData { id = "diner", displayName = "The Diner", kind = KindDiner, askPrice = 400, launderPerDay = 0, respectReqCharm = 40, intimidateDiscount = 100, heatOnIntimidate = 15 });
            c.businesses.Add(new BusinessData { id = "hq", displayName = "Headquarters", kind = KindHQ, askPrice = 0, launderPerDay = 0, respectReqCharm = 99, intimidateDiscount = 0, heatOnIntimidate = 15 });

            c.products.Add(new ProductData { id = ProductBourbon, displayName = "Small-Batch Bourbon", baseCost = 10, baseValue = 18, maxIngredients = 3 });

            c.effects.Add(new EffectData { id = EffectBigHead, displayName = "Big Head", durationSec = 20f, headScale = 2.5f, glowEmission = 0f, hopHeight = 0f });
            c.effects.Add(new EffectData { id = EffectNeonGlow, displayName = "Neon Glow", durationSec = 20f, headScale = 1f, glowEmission = 3f, hopHeight = 0f });
            c.effects.Add(new EffectData { id = EffectHoppy, displayName = "Hoppy", durationSec = 20f, headScale = 1f, glowEmission = 0f, hopHeight = 1.5f });

            c.ingredients.Add(new IngredientData { id = "energy_drink", displayName = "Energy Drink", cost = 3, valueAdd = 4, potency = 60, effectId = EffectNeonGlow, liquidColor = new ColorRGBA(0.1f, 0.9f, 0.2f, 1f) });
            c.ingredients.Add(new IngredientData { id = "hot_sauce", displayName = "Hot Sauce", cost = 2, valueAdd = 5, potency = 80, effectId = EffectBigHead, liquidColor = new ColorRGBA(0.9f, 0.1f, 0.1f, 1f) });
            c.ingredients.Add(new IngredientData { id = "cough_syrup", displayName = "Cough Syrup", cost = 4, valueAdd = 6, potency = 40, effectId = EffectHoppy, liquidColor = new ColorRGBA(0.8f, 0.2f, 0.8f, 1f) });
            c.ingredients.Add(new IngredientData { id = "pickle_juice", displayName = "Pickle Juice", cost = 1, valueAdd = 3, potency = 80, effectId = EffectHoppy, liquidColor = new ColorRGBA(0.5f, 0.7f, 0.2f, 1f) });
            c.ingredients.Add(new IngredientData { id = "chili_honey", displayName = "Chili Honey", cost = 5, valueAdd = 7, potency = 80, effectId = EffectBigHead, liquidColor = new ColorRGBA(0.9f, 0.6f, 0.1f, 1f), reactionPartnerId = "hot_sauce", reactionBonusValue = 6 });

            c.dialogueTrees.Add(BuildRecruitDarleneTree());
            c.dialogueTrees.Add(BuildBuyTheSpurTree());
            return c;
        }

        public static DialogueTree BuildRecruitDarleneTree()
        {
            DialogueTree tree = new DialogueTree { treeId = TreeRecruitDarlene };
            DialogueNode offer = new DialogueNode { id = "offer", speaker = "Darlene", text = "Go on, then." };
            offer.options.Add(new DialogueOption { text = "Charm", requiresRespect = 30, cashDelta = 0, respectDelta = 10, heatDelta = 0, action = DialogueActions.RecruitWorkerName, nextId = "charm_accept" });
            offer.options.Add(new DialogueOption { text = "Cut Them In", requiresRespect = 0, cashDelta = -100, respectDelta = 5, heatDelta = 0, action = DialogueActions.RecruitWorkerName, nextId = "cut_accept" });
            offer.options.Add(new DialogueOption { text = "Intimidate", requiresRespect = 0, cashDelta = 0, respectDelta = 0, heatDelta = 15, action = DialogueActions.NoneName, nextId = "intimidated" });
            tree.nodes.Add(offer);
            DialogueNode end = new DialogueNode { id = "charm_accept", speaker = "Darlene", text = "All right, suit." };
            end.options.Add(new DialogueOption { text = "Welcome aboard.", requiresRespect = 0, cashDelta = 0, respectDelta = 0, heatDelta = 0, action = DialogueActions.EndName, nextId = "" });
            tree.nodes.Add(end);
            return tree;
        }

        public static DialogueTree BuildBuyTheSpurTree()
        {
            DialogueTree tree = new DialogueTree { treeId = TreeBuyTheSpur };
            DialogueNode pitch = new DialogueNode { id = "pitch", speaker = "Randy", text = "Three hundred. Cash." };
            pitch.options.Add(new DialogueOption { text = "Charm", requiresRespect = 40, cashDelta = 0, respectDelta = 10, heatDelta = 0, action = DialogueActions.BuyBusinessName, nextId = "charm_accept" });
            pitch.options.Add(new DialogueOption { text = "Cut Them In", requiresRespect = 0, cashDelta = -300, respectDelta = 5, heatDelta = 0, action = DialogueActions.BuyBusinessName, nextId = "cut_accept" });
            pitch.options.Add(new DialogueOption { text = "Intimidate", requiresRespect = 0, cashDelta = 0, respectDelta = 0, heatDelta = 15, action = DialogueActions.NoneName, nextId = "intimidated" });
            pitch.options.Add(new DialogueOption { text = "I'll think about it.", requiresRespect = 0, cashDelta = 0, respectDelta = 0, heatDelta = 0, action = DialogueActions.EndName, nextId = "" });
            tree.nodes.Add(pitch);
            DialogueNode intimidated = new DialogueNode { id = "intimidated", speaker = "Randy", text = "Two hundred! Take it." };
            intimidated.options.Add(new DialogueOption { text = "Two hundred, then.", requiresRespect = 0, cashDelta = -200, respectDelta = 0, heatDelta = 0, action = DialogueActions.BuyBusinessName, nextId = "intimidated_accept" });
            tree.nodes.Add(intimidated);
            return tree;
        }

        public static GameManager NewGame(BalanceConfig config = null, WorldCatalog catalog = null, SaveSystem saves = null, Func<long> utcNow = null)
        {
            GameManager gm = new GameManager(config ?? NewConfig(), catalog ?? BuildCatalog(), saves, utcNow);
            gm.NewGame();
            return gm;
        }
    }

    /// <summary>
    /// Reflection helpers for tests without JsonUtility: a canonical text dump of a state graph
    /// (for equality) and a deep clone (for a serializer fake).
    /// </summary>
    public static class StateSnapshot
    {
        public static string Dump(object value)
        {
            StringBuilder sb = new StringBuilder();
            DumpValue(sb, value);
            return sb.ToString();
        }

        public static T Clone<T>(T value) where T : class
        {
            return (T)CloneValue(value);
        }

        private static void DumpValue(StringBuilder sb, object value)
        {
            if (value == null)
            {
                sb.Append("null");
                return;
            }
            Type type = value.GetType();
            if (value is string)
            {
                string s = (string)value;
                sb.Append("s").Append(s.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(s);
                return;
            }
            if (type.IsEnum)
            {
                sb.Append(Convert.ToInt64(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture));
                return;
            }
            if (type.IsPrimitive || value is decimal)
            {
                if (value is float) sb.Append(((float)value).ToString("R", CultureInfo.InvariantCulture));
                else if (value is double) sb.Append(((double)value).ToString("R", CultureInfo.InvariantCulture));
                else sb.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                return;
            }
            IList list = value as IList;
            if (list != null)
            {
                sb.Append('[').Append(list.Count.ToString(CultureInfo.InvariantCulture)).Append(':');
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0) sb.Append('|');
                    DumpValue(sb, list[i]);
                }
                sb.Append(']');
                return;
            }
            sb.Append(type.Name).Append('{');
            FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++)
            {
                if (i > 0) sb.Append(';');
                sb.Append(fields[i].Name).Append('=');
                DumpValue(sb, fields[i].GetValue(value));
            }
            sb.Append('}');
        }

        private static object CloneValue(object value)
        {
            if (value == null) return null;
            Type type = value.GetType();
            if (type.IsPrimitive || type.IsEnum || value is string || value is decimal) return value;
            IList list = value as IList;
            if (list != null)
            {
                IList copy = (IList)Activator.CreateInstance(type);
                for (int i = 0; i < list.Count; i++) copy.Add(CloneValue(list[i]));
                return copy;
            }
            object clone = Activator.CreateInstance(type);
            FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++)
            {
                fields[i].SetValue(clone, CloneValue(fields[i].GetValue(value)));
            }
            return clone;
        }
    }

    /// <summary>In-memory ISaveStore for SaveSystem tests.</summary>
    public sealed class MemorySaveStore : ISaveStore
    {
        public readonly Dictionary<string, string> Slots = new Dictionary<string, string>();
        public bool ThrowOnWrite;

        public bool Exists(string slot)
        {
            return Slots.ContainsKey(slot);
        }

        public string Read(string slot)
        {
            return Slots[slot];
        }

        public void Write(string slot, string content)
        {
            if (ThrowOnWrite) throw new System.IO.IOException("disk full");
            Slots[slot] = content;
        }

        public void Delete(string slot)
        {
            Slots.Remove(slot);
        }
    }

    /// <summary>
    /// Test ISaveSerializer that really round-trips through JSON text: Serialize writes field-based
    /// JSON with TestJson, Deserialize parses that text back into a fresh WorldState (null on
    /// malformed text). PostCloneHook can then mutate the parsed state to simulate legacy saves.
    /// No System.Text.Json dependency, so the same code runs under Unity's EditMode test runner;
    /// HarnessOnlyTests additionally runs the same WorldState through System.Text.Json.
    /// </summary>
    public sealed class FakeStateSerializer : ISaveSerializer
    {
        public int SerializeCalls;
        public int DeserializeCalls;
        public Action<WorldState> PostCloneHook;
        public string LastText { get; private set; }

        public string Serialize(WorldState state)
        {
            SerializeCalls++;
            LastText = TestJson.Write(state);
            return LastText;
        }

        public WorldState Deserialize(string text)
        {
            DeserializeCalls++;
            if (string.IsNullOrEmpty(text)) return null;
            WorldState state;
            try
            {
                state = TestJson.Read<WorldState>(text);
            }
            catch (FormatException)
            {
                return null;
            }
            if (state == null) return null;
            if (PostCloneHook != null) PostCloneHook(state);
            return state;
        }
    }

    /// <summary>
    /// Minimal field-based JSON writer/reader for save-shaped objects (public fields, primitives,
    /// strings, enums, List&lt;T&gt;, [Serializable] classes). Test-only; deliberately small.
    /// </summary>
    public static class TestJson
    {
        public static string Write(object value)
        {
            StringBuilder sb = new StringBuilder();
            WriteValue(sb, value);
            return sb.ToString();
        }

        public static T Read<T>(string json) where T : class
        {
            if (json == null) throw new FormatException("null json");
            int index = 0;
            object value = ReadValue(json, ref index, typeof(T));
            SkipWhitespace(json, ref index);
            if (index != json.Length) throw new FormatException("trailing characters at " + index);
            return value as T;
        }

        private static void WriteValue(StringBuilder sb, object value)
        {
            if (value == null)
            {
                sb.Append("null");
                return;
            }
            Type type = value.GetType();
            if (value is string)
            {
                WriteString(sb, (string)value);
                return;
            }
            if (value is bool)
            {
                sb.Append((bool)value ? "true" : "false");
                return;
            }
            if (value is int || value is long || value is short || value is byte)
            {
                sb.Append(Convert.ToInt64(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture));
                return;
            }
            if (value is float)
            {
                sb.Append(((float)value).ToString("R", CultureInfo.InvariantCulture));
                return;
            }
            if (value is double)
            {
                sb.Append(((double)value).ToString("R", CultureInfo.InvariantCulture));
                return;
            }
            if (type.IsEnum)
            {
                sb.Append(Convert.ToInt64(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture));
                return;
            }
            IList list = value as IList;
            if (list != null)
            {
                sb.Append('[');
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    WriteValue(sb, list[i]);
                }
                sb.Append(']');
                return;
            }
            sb.Append('{');
            FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
            bool first = true;
            for (int i = 0; i < fields.Length; i++)
            {
                if (!first) sb.Append(',');
                first = false;
                WriteString(sb, fields[i].Name);
                sb.Append(':');
                WriteValue(sb, fields[i].GetValue(value));
            }
            sb.Append('}');
        }

        private static void WriteString(StringBuilder sb, string value)
        {
            sb.Append('"');
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c == '"') sb.Append("\\\"");
                else if (c == '\\') sb.Append("\\\\");
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\t') sb.Append("\\t");
                else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else sb.Append(c);
            }
            sb.Append('"');
        }

        private static object ReadValue(string s, ref int i, Type type)
        {
            SkipWhitespace(s, ref i);
            if (i >= s.Length) throw new FormatException("unexpected end of json");
            char c = s[i];

            if (c == 'n')
            {
                ExpectLiteral(s, ref i, "null");
                if (type.IsValueType) throw new FormatException("null for value type " + type.Name);
                return null;
            }
            if (c == '"')
            {
                string text = ReadString(s, ref i);
                if (type != typeof(string)) throw new FormatException("string for " + type.Name);
                return text;
            }
            if (c == '[')
            {
                i++;
                IList list = (IList)Activator.CreateInstance(type);
                Type elementType = type.IsGenericType ? type.GetGenericArguments()[0] : typeof(object);
                SkipWhitespace(s, ref i);
                if (i < s.Length && s[i] == ']')
                {
                    i++;
                    return list;
                }
                while (true)
                {
                    list.Add(ReadValue(s, ref i, elementType));
                    SkipWhitespace(s, ref i);
                    if (i >= s.Length) throw new FormatException("unterminated array");
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == ']') { i++; break; }
                    throw new FormatException("expected ',' or ']' at " + i);
                }
                return list;
            }
            if (c == '{')
            {
                i++;
                object instance = Activator.CreateInstance(type);
                SkipWhitespace(s, ref i);
                if (i < s.Length && s[i] == '}')
                {
                    i++;
                    return instance;
                }
                while (true)
                {
                    SkipWhitespace(s, ref i);
                    if (i >= s.Length || s[i] != '"') throw new FormatException("expected field name at " + i);
                    string name = ReadString(s, ref i);
                    SkipWhitespace(s, ref i);
                    if (i >= s.Length || s[i] != ':') throw new FormatException("expected ':' at " + i);
                    i++;
                    FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.Instance);
                    if (field == null)
                    {
                        SkipValue(s, ref i);
                    }
                    else
                    {
                        object fieldValue = ReadValue(s, ref i, field.FieldType);
                        field.SetValue(instance, fieldValue);
                    }
                    SkipWhitespace(s, ref i);
                    if (i >= s.Length) throw new FormatException("unterminated object");
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == '}') { i++; break; }
                    throw new FormatException("expected ',' or '}' at " + i);
                }
                return instance;
            }

            // number / true / false
            if (c == 't') { ExpectLiteral(s, ref i, "true"); return true; }
            if (c == 'f') { ExpectLiteral(s, ref i, "false"); return false; }

            int start = i;
            while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '-' || s[i] == '+' || s[i] == '.' || s[i] == 'e' || s[i] == 'E')) i++;
            if (i == start) throw new FormatException("unexpected character '" + c + "' at " + i);
            string token = s.Substring(start, i - start);
            if (type == typeof(int)) return int.Parse(token, NumberStyles.Integer, CultureInfo.InvariantCulture);
            if (type == typeof(long)) return long.Parse(token, NumberStyles.Integer, CultureInfo.InvariantCulture);
            if (type == typeof(float)) return float.Parse(token, NumberStyles.Float, CultureInfo.InvariantCulture);
            if (type == typeof(double)) return double.Parse(token, NumberStyles.Float, CultureInfo.InvariantCulture);
            if (type == typeof(short)) return short.Parse(token, NumberStyles.Integer, CultureInfo.InvariantCulture);
            if (type == typeof(byte)) return byte.Parse(token, NumberStyles.Integer, CultureInfo.InvariantCulture);
            if (type.IsEnum) return Enum.ToObject(type, long.Parse(token, NumberStyles.Integer, CultureInfo.InvariantCulture));
            throw new FormatException("number for unsupported type " + type.Name);
        }

        private static void SkipValue(string s, ref int i)
        {
            SkipWhitespace(s, ref i);
            if (i >= s.Length) throw new FormatException("unexpected end of json");
            char c = s[i];
            if (c == '"') { ReadString(s, ref i); return; }
            if (c == '{' || c == '[')
            {
                char open = c;
                char close = c == '{' ? '}' : ']';
                int depth = 0;
                while (i < s.Length)
                {
                    char ch = s[i];
                    if (ch == '"') { ReadString(s, ref i); continue; }
                    if (ch == open) depth++;
                    else if (ch == close)
                    {
                        depth--;
                        i++;
                        if (depth == 0) return;
                        continue;
                    }
                    i++;
                }
                throw new FormatException("unterminated value");
            }
            while (i < s.Length && s[i] != ',' && s[i] != '}' && s[i] != ']' && !char.IsWhiteSpace(s[i])) i++;
        }

        private static string ReadString(string s, ref int i)
        {
            if (s[i] != '"') throw new FormatException("expected '\"' at " + i);
            i++;
            StringBuilder sb = new StringBuilder();
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= s.Length) break;
                char esc = s[i++];
                if (esc == '"') sb.Append('"');
                else if (esc == '\\') sb.Append('\\');
                else if (esc == '/') sb.Append('/');
                else if (esc == 'n') sb.Append('\n');
                else if (esc == 'r') sb.Append('\r');
                else if (esc == 't') sb.Append('\t');
                else if (esc == 'b') sb.Append('\b');
                else if (esc == 'f') sb.Append('\f');
                else if (esc == 'u')
                {
                    if (i + 4 > s.Length) throw new FormatException("bad \\u escape");
                    sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                    i += 4;
                }
                else throw new FormatException("bad escape '\\" + esc + "'");
            }
            throw new FormatException("unterminated string");
        }

        private static void ExpectLiteral(string s, ref int i, string literal)
        {
            if (i + literal.Length > s.Length || string.CompareOrdinal(s, i, literal, 0, literal.Length) != 0)
            {
                throw new FormatException("expected '" + literal + "' at " + i);
            }
            i += literal.Length;
        }

        private static void SkipWhitespace(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }
    }

    /// <summary>Records every GameEvents callback into counters/lists; call Reset() (or GameEvents.Reset).</summary>
    public sealed class EventRecorder : IDisposable
    {
        public int CashCount;
        public int HeatCount;
        public int RespectCount;
        public int TimeCount;
        public int DayRolledCount;
        public int TributeDueCount;
        public int WorldEventCount;
        public int XpCount;
        public int LevelUpCount;
        public int StateReplacedCount;
        public int PromptCount;
        public string LastPrompt;
        public int BottlesCount;
        public int LastCarriedBottles;
        public int LastCrateBottles;
        public int RunEndedCount;
        public string LastOutcome;
        public string LastReason;
        public int IngredientEvents;
        public string LastIngredientId;
        public int LastIngredientCount;
        public int StoryChangedCount;
        public int LastStoryIndex = -1;
        public string LastStoryStepId = "";
        public readonly List<int> StoryStepIndexes = new List<int>();
        public readonly List<string> StoryStepIds = new List<string>();
        public int CrewChangedCount;
        public string LastCrewId = "";
        public int LastCrewLoyalty = -1;
        public int LastCrewDaysUnpaid = -1;
        public readonly List<string> CrewEventIds = new List<string>();
        public readonly List<int> CrewEventLoyalties = new List<int>();

        public int LastClean;
        public int LastDirty;
        public int LastRespect;
        public long LastTick;
        public int LastDayRolled;
        public int LastTributeQuota;
        public int LastXp;
        public int LastLevel;
        public readonly List<string> HeatCityIds = new List<string>();
        public readonly List<int> HeatValues = new List<int>();
        public readonly List<WorldEvent> WorldEvents = new List<WorldEvent>();

        public EventRecorder()
        {
            GameEvents.Reset();
            GameEvents.OnCashChanged += HandleCash;
            GameEvents.OnHeatChanged += HandleHeat;
            GameEvents.OnRespectChanged += HandleRespect;
            GameEvents.OnTimeChanged += HandleTime;
            GameEvents.OnDayRolled += HandleDayRolled;
            GameEvents.OnTributeDue += HandleTributeDue;
            GameEvents.OnWorldEvent += HandleWorldEvent;
            GameEvents.OnXpChanged += HandleXp;
            GameEvents.OnLevelUp += HandleLevelUp;
            GameEvents.OnStateReplaced += HandleStateReplaced;
            GameEvents.OnInteractionPromptChanged += HandleInteractionPrompt;
            GameEvents.OnBottlesChanged += HandleBottles;
            GameEvents.OnRunEnded += HandleRunEnded;
            GameEvents.OnIngredientsChanged += HandleIngredients;
            GameEvents.OnStoryStepChanged += HandleStoryStepChanged;
            GameEvents.OnCrewChanged += HandleCrewChanged;
        }

        private void HandleCash(int clean, int dirty) { CashCount++; LastClean = clean; LastDirty = dirty; }
        private void HandleHeat(string cityId, int heat) { HeatCount++; HeatCityIds.Add(cityId); HeatValues.Add(heat); }
        private void HandleRespect(int respect) { RespectCount++; LastRespect = respect; }
        private void HandleTime(long tick) { TimeCount++; LastTick = tick; }
        private void HandleDayRolled(int day) { DayRolledCount++; LastDayRolled = day; }
        private void HandleTributeDue(int quota) { TributeDueCount++; LastTributeQuota = quota; }
        private void HandleWorldEvent(WorldEvent evt) { WorldEventCount++; WorldEvents.Add(evt); }
        private void HandleXp(int xp, int level) { XpCount++; LastXp = xp; LastLevel = level; }
        private void HandleLevelUp(int level) { LevelUpCount++; }
        private void HandleStateReplaced() { StateReplacedCount++; }
        private void HandleInteractionPrompt(string prompt) { PromptCount++; LastPrompt = prompt; }
        private void HandleBottles(int carried, int crate) { BottlesCount++; LastCarriedBottles = carried; LastCrateBottles = crate; }
        private void HandleRunEnded(string outcome, string reason) { RunEndedCount++; LastOutcome = outcome; LastReason = reason; }
        private void HandleIngredients(string ingredientId, int newCount) { IngredientEvents++; LastIngredientId = ingredientId; LastIngredientCount = newCount; }
        private void HandleStoryStepChanged(int index, string stepId) { StoryChangedCount++; LastStoryIndex = index; LastStoryStepId = stepId ?? ""; StoryStepIndexes.Add(index); StoryStepIds.Add(stepId ?? ""); }
        private void HandleCrewChanged(string underlingId, int loyalty, int daysUnpaid) { CrewChangedCount++; LastCrewId = underlingId ?? ""; LastCrewLoyalty = loyalty; LastCrewDaysUnpaid = daysUnpaid; CrewEventIds.Add(underlingId ?? ""); CrewEventLoyalties.Add(loyalty); }

        public void Dispose()
        {
            GameEvents.Reset();
        }
    }
}
