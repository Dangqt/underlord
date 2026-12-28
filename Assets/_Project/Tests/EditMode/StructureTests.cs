using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Code-review invariants that can be checked mechanically:
    ///   - no UnityEngine / UnityEngine.Random / Time / JsonUtility / System.Random in Sim/
    ///   - saved types contain only primitives, strings, enums, List&lt;T&gt; and [Serializable] classes
    ///     (no Dictionary, no arrays, no engine types)
    /// </summary>
    [TestFixture]
    public class StructureTests
    {
        private static readonly string[] ForbiddenInSim =
        {
            "UnityEngine",
            "UnityEditor",
            "JsonUtility",
            "System.Random",
            "new Random",
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset",
            "Stopwatch",
            "Time.deltaTime",
            "Time.unscaledTime",
            "MonoBehaviour",
            "ScriptableObject",
            "Dictionary<",
            "IDictionary",
            "Hashtable"
        };

        private static string FindSimDirectory()
        {
            List<string> roots = new List<string>();
            roots.Add(AppContext.BaseDirectory);
            try
            {
                roots.Add(Directory.GetCurrentDirectory());
            }
            catch (Exception)
            {
            }
            for (int r = 0; r < roots.Count; r++)
            {
                string dir = roots[r];
                for (int depth = 0; depth < 10 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = Path.Combine(dir, "Assets", "_Project", "Scripts", "Core", "Sim");
                    if (Directory.Exists(candidate)) return candidate;
                    candidate = Path.Combine(dir, "game", "Assets", "_Project", "Scripts", "Core", "Sim");
                    if (Directory.Exists(candidate)) return candidate;
                    DirectoryInfo parent = Directory.GetParent(dir);
                    if (parent == null) break;
                    dir = parent.FullName;
                }
            }
            return null;
        }

        /// <summary>Strips // line comments and /* block */ comments so prose never trips the token scan.</summary>
        private static string StripComments(string source)
        {
            StringBuilder sb = new StringBuilder(source.Length);
            int i = 0;
            while (i < source.Length)
            {
                char c = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';
                if (c == '/' && next == '/')
                {
                    while (i < source.Length && source[i] != '\n') i++;
                    continue;
                }
                if (c == '/' && next == '*')
                {
                    i += 2;
                    while (i + 1 < source.Length && !(source[i] == '*' && source[i + 1] == '/')) i++;
                    i += 2;
                    continue;
                }
                // Keep string literals intact but skip their content for token matching by replacing with spaces.
                if (c == '"')
                {
                    sb.Append('"');
                    i++;
                    while (i < source.Length && source[i] != '"')
                    {
                        if (source[i] == '\\' && i + 1 < source.Length) i += 2;
                        else i++;
                    }
                    if (i < source.Length) sb.Append('"');
                    i++;
                    continue;
                }
                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }

        [Test]
        public void SimSources_ContainNoEngineOrForbiddenReferences()
        {
            string simDir = FindSimDirectory();
            Assert.IsNotNull(simDir, "could not locate Assets/_Project/Scripts/Core/Sim from " + AppContext.BaseDirectory + " or " + Directory.GetCurrentDirectory());

            string[] files = Directory.GetFiles(simDir, "*.cs", SearchOption.AllDirectories);
            Assert.IsTrue(files.Length >= 20, "expected the Sim sources to be present, found " + files.Length + " files");

            List<string> violations = new List<string>();
            for (int f = 0; f < files.Length; f++)
            {
                string[] lines = File.ReadAllLines(files[f]);
                string stripped = StripComments(string.Join("\n", lines));
                string[] strippedLines = stripped.Split('\n');
                for (int t = 0; t < ForbiddenInSim.Length; t++)
                {
                    for (int l = 0; l < strippedLines.Length; l++)
                    {
                        if (strippedLines[l].IndexOf(ForbiddenInSim[t], StringComparison.Ordinal) >= 0)
                        {
                            violations.Add(Path.GetFileName(files[f]) + ":" + (l + 1) + " contains '" + ForbiddenInSim[t] + "' -> " + strippedLines[l].Trim());
                        }
                    }
                }
            }
            Assert.AreEqual(0, violations.Count, "forbidden tokens in Sim:\n" + string.Join("\n", violations.ToArray()));
        }

        [Test]
        public void SimSources_DeclareUnderlordCoreNamespaceOnly()
        {
            // Core is one namespace (Underlord.Core) with ONE exception: the T-067 minigame core
            // lives in Underlord.Core.Minigames under Sim/Minigames/ (its own folder, its own
            // namespace). Every other Sim file must stay in plain Underlord.Core; Minigames files
            // must not nest any deeper.
            string simDir = FindSimDirectory();
            Assert.IsNotNull(simDir);
            string minigamesDir = Path.Combine(simDir, "Minigames") + Path.DirectorySeparatorChar;
            string[] files = Directory.GetFiles(simDir, "*.cs", SearchOption.AllDirectories);
            int minigameFiles = 0;
            for (int f = 0; f < files.Length; f++)
            {
                string fileName = Path.GetFileName(files[f]);
                bool inMinigames = files[f].StartsWith(minigamesDir, StringComparison.Ordinal);
                if (inMinigames) minigameFiles++;
                string[] lines = File.ReadAllLines(files[f]);
                int declarations = 0;
                for (int l = 0; l < lines.Length; l++)
                {
                    string line = lines[l].Trim();
                    if (!line.StartsWith("namespace ", StringComparison.Ordinal)) continue;
                    declarations++;
                    string name = line.Substring("namespace ".Length).Trim().TrimEnd('{').Trim();
                    if (inMinigames)
                    {
                        Assert.AreEqual("Underlord.Core.Minigames", name, fileName + ":" + (l + 1) + " — files under Sim/Minigames/ must declare namespace Underlord.Core.Minigames");
                    }
                    else
                    {
                        Assert.AreEqual("Underlord.Core", name, fileName + ":" + (l + 1) + " — Core is one namespace; only Sim/Minigames/ may use Underlord.Core.Minigames");
                    }
                }
                Assert.IsTrue(declarations >= 1, fileName + " declares no namespace");
            }
            Assert.IsTrue(minigameFiles >= 8, "expected the T-067 minigame core under Sim/Minigames/, found " + minigameFiles + " files");
        }

        [Test]
        public void UnityAdapters_AreSeparateFromSim()
        {
            string simDir = FindSimDirectory();
            Assert.IsNotNull(simDir);
            string coreDir = Directory.GetParent(simDir).FullName; // .../Scripts/Core
            string unityDir = Path.Combine(coreDir, "Unity");
            Assert.IsTrue(Directory.Exists(unityDir), "expected a Unity adapter folder next to Sim/ at " + unityDir);
            string[] simFiles = Directory.GetFiles(simDir, "*.cs", SearchOption.AllDirectories);
            string[] unityFiles = Directory.GetFiles(unityDir, "*.cs", SearchOption.AllDirectories);
            Assert.IsTrue(unityFiles.Length > 0, "expected Unity adapter files");
            for (int i = 0; i < simFiles.Length; i++)
            {
                Assert.IsFalse(simFiles[i].Contains(Path.DirectorySeparatorChar + "Unity" + Path.DirectorySeparatorChar), "engine adapter inside Sim: " + simFiles[i]);
            }
            // The reset hook must exist outside Sim.
            bool foundHook = false;
            for (int i = 0; i < unityFiles.Length; i++)
            {
                string text = File.ReadAllText(unityFiles[i]);
                if (text.Contains("RuntimeInitializeOnLoadMethod") && text.Contains("SubsystemRegistration") && text.Contains("GameEvents.Reset()")) foundHook = true;
            }
            Assert.IsTrue(foundHook, "expected [RuntimeInitializeOnLoadMethod(SubsystemRegistration)] calling GameEvents.Reset() in Core/Unity");
        }

        [Test]
        public void SimSources_ContainNoCityIdLiterals()
        {
            // A5 guard: Core/Sim production code must be city-agnostic. Scans the RAW text (comments
            // and string literals included) of every Sim file, case-insensitively, for every city id
            // used by the catalog/test fixture plus the known slice ids. Test files are exempt.
            //
            // StoryRules.cs and EmpireRules.cs are the two exceptions to the RAW scan: their locked
            // step ids and player-facing copy are string literals that name cities (StoryRules:
            // step id "take_ashford", title "Take Ashford: ..."; EmpireRules: "Travel to Red Mesa",
            // "Reach Millport", ...). They are display/handle strings, never predicate inputs —
            // city predicates resolve city ids through state + catalog (StoryRules: homeCityId /
            // capturedCityIds; EmpireRules: LadderCity(catalog, rank) from unlockLevel order).
            // For those two files the scan therefore (a) strips comments AND string-literal
            // contents and checks the remaining code for city ids (so no identifier/type/branch
            // can be city-specific), and (b) checks that no string literal is exactly a city id
            // (so no `== "ashford"` lookup hides in a literal). Every other Sim file keeps the
            // raw-text scan unchanged.
            string simDir = FindSimDirectory();
            Assert.IsNotNull(simDir);

            List<string> cityIds = new List<string> { "ashford", "city_b" };
            WorldCatalog catalog = Slice.BuildCatalog();
            for (int i = 0; i < catalog.cities.Count; i++)
            {
                if (!string.IsNullOrEmpty(catalog.cities[i].id) && !cityIds.Contains(catalog.cities[i].id)) cityIds.Add(catalog.cities[i].id);
            }

            string[] files = Directory.GetFiles(simDir, "*.cs", SearchOption.AllDirectories);
            Assert.IsTrue(files.Length >= 40, "expected the Sim sources to be present, found " + files.Length + " files");
            List<string> violations = new List<string>();
            int storyFiles = 0;
            for (int f = 0; f < files.Length; f++)
            {
                string fileName = Path.GetFileName(files[f]);
                if (string.Equals(fileName, "StoryRules.cs", StringComparison.Ordinal) || string.Equals(fileName, "EmpireRules.cs", StringComparison.Ordinal))
                {
                    storyFiles++;
                    string storyText = File.ReadAllText(files[f]);
                    string storyCode = StripComments(storyText); // comments and string-literal contents removed
                    string[] storyLines = storyCode.Split('\n');
                    for (int l = 0; l < storyLines.Length; l++)
                    {
                        for (int c = 0; c < cityIds.Count; c++)
                        {
                            if (storyLines[l].IndexOf(cityIds[c], StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                violations.Add(fileName + "(code):" + (l + 1) + " contains city id '" + cityIds[c] + "' -> " + storyLines[l].Trim());
                            }
                        }
                    }
                    List<string> literals = ExtractStringLiterals(storyText);
                    for (int s = 0; s < literals.Count; s++)
                    {
                        string literal = literals[s].Trim();
                        for (int c = 0; c < cityIds.Count; c++)
                        {
                            if (string.Equals(literal, cityIds[c], StringComparison.OrdinalIgnoreCase))
                            {
                                violations.Add(fileName + "(literal): string literal is exactly the city id '" + cityIds[c] + "'");
                            }
                        }
                    }
                    continue;
                }
                string[] lines = File.ReadAllLines(files[f]);
                for (int l = 0; l < lines.Length; l++)
                {
                    for (int c = 0; c < cityIds.Count; c++)
                    {
                        if (lines[l].IndexOf(cityIds[c], StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            violations.Add(fileName + ":" + (l + 1) + " contains city id '" + cityIds[c] + "' -> " + lines[l].Trim());
                        }
                    }
                }
            }
            Assert.AreEqual(2, storyFiles, "expected StoryRules.cs and EmpireRules.cs under Core/Sim (the two copy-carrying rule files)");
            Assert.AreEqual(0, violations.Count, "city id literals in Core/Sim production code:\n" + string.Join("\n", violations.ToArray()));
            Assert.AreEqual("", new BalanceConfig().startingCityId);
        }

        [Test]
        public void SimSources_ContainNoProducingUnderlingIdStringLiterals()
        {
            // T-050 guard: the Autonomy Arc predicates must find the producing underling from the
            // catalog (UnderlinkData.bottlesPerDay > 0), never by an id literal such as "darlene".
            // Scans the string literals of every Sim source (comments skipped): no literal may be
            // exactly an underling id that produces bottles in the test catalog. Identifiers like
            // BalanceConfig.darleneCutInCost are config names, not underling-id literals; the
            // StoryRules tracker copy ("Recruit Darlene to your side") is prose, not an exact id.
            string simDir = FindSimDirectory();
            Assert.IsNotNull(simDir);

            WorldCatalog catalog = Slice.BuildCatalog();
            List<string> producingIds = new List<string>();
            for (int i = 0; i < catalog.underlinks.Count; i++)
            {
                UnderlinkData u = catalog.underlinks[i];
                if (u != null && u.bottlesPerDay > 0 && !string.IsNullOrEmpty(u.id) && !producingIds.Contains(u.id)) producingIds.Add(u.id);
            }
            Assert.IsTrue(producingIds.Count > 0, "test setup: expected at least one producing underling in the fixture catalog");

            string[] files = Directory.GetFiles(simDir, "*.cs", SearchOption.AllDirectories);
            Assert.IsTrue(files.Length >= 40, "expected the Sim sources to be present, found " + files.Length + " files");
            List<string> violations = new List<string>();
            for (int f = 0; f < files.Length; f++)
            {
                List<string> literals = ExtractStringLiterals(File.ReadAllText(files[f]));
                for (int s = 0; s < literals.Count; s++)
                {
                    string literal = literals[s].Trim();
                    for (int u = 0; u < producingIds.Count; u++)
                    {
                        if (string.Equals(literal, producingIds[u], StringComparison.OrdinalIgnoreCase))
                        {
                            violations.Add(Path.GetFileName(files[f]) + ": string literal is exactly the producing underling id '" + producingIds[u] + "'");
                        }
                    }
                }
            }
            Assert.AreEqual(0, violations.Count, "producing underling id literals in Core/Sim production code:\n" + string.Join("\n", violations.ToArray()));
        }

        [Test]
        public void SimSources_ContainNoL2ContentLiterals()
        {
            // L2 guard: the botanicals line, grow-op front and second crew member are CONTENT. Their
            // ids must live in the seeder / catalog data / tests only — no Core/Sim source may name
            // them (raw text, case-insensitive, comments included), so rules stay data-driven:
            // ProductionQuality reads UnderlinkData.traitId -> TraitData.chemistryMod,
            // HasProductionSite reads UnderlinkData.productionSiteKind, MixCalculator reads
            // ProductData.harvestQuality, CrewRules reads UnderlinkData.wagePerDay.
            string simDir = FindSimDirectory();
            Assert.IsNotNull(simDir);
            string[] tokens =
            {
                "herb", "rosa", "grow_op", "seed_clone", "bloom_tonic", "green_thumb",
                "ashford_grow", "recruit_rosa", "flaming", "munchies"
            };
            string[] files = Directory.GetFiles(simDir, "*.cs", SearchOption.AllDirectories);
            List<string> violations = new List<string>();
            for (int f = 0; f < files.Length; f++)
            {
                string[] lines = File.ReadAllLines(files[f]);
                for (int l = 0; l < lines.Length; l++)
                {
                    for (int t = 0; t < tokens.Length; t++)
                    {
                        if (lines[l].IndexOf(tokens[t], StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            violations.Add(Path.GetFileName(files[f]) + ":" + (l + 1) + " contains '" + tokens[t] + "' -> " + lines[l].Trim());
                        }
                    }
                }
            }
            Assert.AreEqual(0, violations.Count, "L2 content literals in Core/Sim production code (must stay data-driven):\n" + string.Join("\n", violations.ToArray()));
        }

        [Test]
        public void SimSources_ContainNoSchemeContentLiterals()
        {
            // L3/L4 guard: the five new scheme families (products, fronts, producers, traits) and the
            // new corridor cities are CONTENT. Their ids live in the seeder / catalog data / tests
            // only — no Core/Sim rule may name them (raw text, case-insensitive, comments included).
            // EmpireRules.cs is the one exempt file: its locked step ids ("open_card_room",
            // "first_chips", "millport", "st_jude", "new_york", ...) and copy contain those words.
            // For EmpireRules.cs the scan strips comments AND string-literal contents and checks
            // the remaining code for any token (so no identifier/branch can compare against one),
            // and allows an exact-quoted content id only on an EmpireStepDef table line.
            // "chips" is a generic English word (the MinigameCatalog flavour text "Count the chips
            // and skim..." uses it), so for every OTHER file the token list is checked against the
            // string-literal-exact rule and the stripped-code scan, plus the raw scan for the
            // remaining content ids.
            string simDir = FindSimDirectory();
            Assert.IsNotNull(simDir);
            string[] tokens =
            {
                "card_room", "pack_shop", "vape_kiosk", "chips", "packs", "envelopes", "pods", "tabs",
                "mick", "june", "tobias", "lena", "vivian", "cool_hand", "foil_thumb", "heavy_hand",
                "steady_hands", "silver_tongue", "millport", "st_jude", "timberline", "cedar_crest",
                "caldera", "new_york"
            };
            string[] wordLike = { "chips" }; // generic English word: allowed in prose strings, not as an exact id literal
            string[] files = Directory.GetFiles(simDir, "*.cs", SearchOption.AllDirectories);
            List<string> violations = new List<string>();
            int exemptFiles = 0;
            for (int f = 0; f < files.Length; f++)
            {
                string fileName = Path.GetFileName(files[f]);
                string text = File.ReadAllText(files[f]);
                bool exempt = string.Equals(fileName, "EmpireRules.cs", StringComparison.Ordinal);
                if (exempt)
                {
                    exemptFiles++;
                    string code = StripComments(text);
                    string[] codeLines = code.Split('\n');
                    for (int l = 0; l < codeLines.Length; l++)
                    {
                        for (int t = 0; t < tokens.Length; t++)
                        {
                            if (codeLines[l].IndexOf(tokens[t], StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                violations.Add(fileName + "(code):" + (l + 1) + " contains '" + tokens[t] + "' -> " + codeLines[l].Trim());
                            }
                        }
                    }
                    // Locked step ids like "millport" / "st_jude" / "new_york" are equal to content ids:
                    // an exact-quoted content id is allowed ONLY on a line of the EmpireStepDef table
                    // (the id/copy table); anywhere else in the file it is a violation.
                    string[] rawLines = text.Split('\n');
                    for (int l = 0; l < rawLines.Length; l++)
                    {
                        string line = rawLines[l];
                        if (line.IndexOf("new EmpireStepDef(", StringComparison.Ordinal) >= 0) continue;
                        for (int t = 0; t < tokens.Length; t++)
                        {
                            if (line.IndexOf("\"" + tokens[t] + "\"", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                violations.Add(fileName + "(literal): quoted content id '" + tokens[t] + "' outside the step table -> " + line.Trim());
                            }
                        }
                    }
                }
                else
                {
                    string[] lines = text.Split('\n');
                    for (int l = 0; l < lines.Length; l++)
                    {
                        for (int t = 0; t < tokens.Length; t++)
                        {
                            if (Array.IndexOf(wordLike, tokens[t]) >= 0) continue;
                            if (lines[l].IndexOf(tokens[t], StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                violations.Add(fileName + ":" + (l + 1) + " contains '" + tokens[t] + "' -> " + lines[l].Trim());
                            }
                        }
                    }
                    // No string literal may be exactly a content id (catches `== "chips"` etc.).
                    List<string> literals = ExtractStringLiterals(text);
                    for (int s = 0; s < literals.Count; s++)
                    {
                        string literal = literals[s].Trim();
                        for (int t = 0; t < tokens.Length; t++)
                        {
                            if (string.Equals(literal, tokens[t], StringComparison.OrdinalIgnoreCase))
                            {
                                violations.Add(fileName + "(literal): string literal is exactly the content id '" + tokens[t] + "'");
                            }
                        }
                    }
                }
            }
            Assert.AreEqual(1, exemptFiles, "expected exactly one EmpireRules.cs under Core/Sim");
            Assert.AreEqual(0, violations.Count, "L3/L4 content literals in Core/Sim production code (must stay data-driven):\n" + string.Join("\n", violations.ToArray()));
        }

        /// <summary>String-literal contents in source order; line and block comments are skipped (escapes decoded for \\ " n r t).</summary>
        private static List<string> ExtractStringLiterals(string source)
        {
            List<string> literals = new List<string>();
            int i = 0;
            while (i < source.Length)
            {
                char c = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';
                if (c == '/' && next == '/')
                {
                    while (i < source.Length && source[i] != '\n') i++;
                    continue;
                }
                if (c == '/' && next == '*')
                {
                    i += 2;
                    while (i + 1 < source.Length && !(source[i] == '*' && source[i + 1] == '/')) i++;
                    i += 2;
                    continue;
                }
                if (c == '\'')
                {
                    // char literal: skip it whole so a quote character inside does not open a string
                    i++;
                    while (i < source.Length && source[i] != '\'')
                    {
                        if (source[i] == '\\' && i + 1 < source.Length) i += 2;
                        else i++;
                    }
                    i++;
                    continue;
                }
                if (c == '"')
                {
                    i++;
                    StringBuilder sb = new StringBuilder();
                    while (i < source.Length && source[i] != '"')
                    {
                        if (source[i] == '\\' && i + 1 < source.Length)
                        {
                            char esc = source[i + 1];
                            if (esc == 'n') sb.Append('\n');
                            else if (esc == 'r') sb.Append('\r');
                            else if (esc == 't') sb.Append('\t');
                            else sb.Append(esc);
                            i += 2;
                            continue;
                        }
                        sb.Append(source[i]);
                        i++;
                    }
                    literals.Add(sb.ToString());
                    i++;
                    continue;
                }
                i++;
            }
            return literals;
        }

        [Test]
        public void BalanceConfig_EveryPublicFieldIsReadByProductionCore()
        {
            // One home per number: every public field of BalanceConfig must be read (as ".field")
            // by production code under Scripts/Core (Sim/ rules + the Core/Unity adapters, e.g.
            // CoreTickDriver reads maxTicksPerFrameGuard) other than BalanceConfig.cs itself.
            // Comments and string literals are stripped first so prose never counts as a reader.
            string simDir = FindSimDirectory();
            Assert.IsNotNull(simDir);
            string coreDir = Directory.GetParent(simDir).FullName; // .../Scripts/Core
            string[] files = Directory.GetFiles(coreDir, "*.cs", SearchOption.AllDirectories);
            StringBuilder corpus = new StringBuilder();
            bool foundBalanceFile = false;
            int simFiles = 0;
            int unityFiles = 0;
            for (int f = 0; f < files.Length; f++)
            {
                if (string.Equals(Path.GetFileName(files[f]), "BalanceConfig.cs", StringComparison.Ordinal))
                {
                    foundBalanceFile = true;
                    continue;
                }
                if (files[f].StartsWith(simDir, StringComparison.Ordinal)) simFiles++;
                else unityFiles++;
                corpus.Append(StripComments(File.ReadAllText(files[f]))).Append('\n');
            }
            Assert.IsTrue(foundBalanceFile, "BalanceConfig.cs not found under " + coreDir);
            Assert.IsTrue(simFiles >= 40, "expected Sim sources to be scanned, found " + simFiles);
            Assert.IsTrue(unityFiles >= 15, "expected Core/Unity adapters to be scanned, found " + unityFiles);
            string code = corpus.ToString();

            FieldInfo[] fields = typeof(BalanceConfig).GetFields(BindingFlags.Public | BindingFlags.Instance);
            Assert.IsTrue(fields.Length >= 50, "expected the full BalanceConfig field set, found " + fields.Length);
            List<string> unread = new List<string>();
            for (int i = 0; i < fields.Length; i++)
            {
                string name = fields[i].Name;
                if (!Regex.IsMatch(code, "\\." + Regex.Escape(name) + "(?![A-Za-z0-9_])")) unread.Add(name);
            }
            Assert.AreEqual(0, unread.Count, "BalanceConfig fields never read by production Core code: " + string.Join(", ", unread.ToArray()));
        }

        [Test]
        public void SavedTypes_AreJsonUtilitySafe_NoDictionaryOrUnsupportedFields()
        {
            List<string> errors = new List<string>();
            Type[] roots =
            {
                typeof(WorldState), typeof(CityState), typeof(BusinessState), typeof(WorldEvent),
                typeof(PlayerProgress), typeof(UnderlingAssignment), typeof(BottleStock), typeof(IngredientStock), typeof(MixedBatch),
                typeof(IngredientData), typeof(EffectData), typeof(ProductData), typeof(BusinessData),
                typeof(CityData), typeof(FactionData), typeof(UnderlinkData), typeof(BusinessSiteData),
                typeof(DialogueTree), typeof(DialogueNode), typeof(DialogueOption),
                typeof(MutationRuleData), typeof(TraitData), typeof(StoryletData), typeof(RouteData),
                typeof(DistrictData), typeof(DistrictState), typeof(ProductDemand), typeof(ConvoyState),
                typeof(LieutenantState), typeof(PillarState), typeof(QuestState), typeof(CrisisData), typeof(CrisisEffect),
                typeof(NemesisState), typeof(SitDownState), typeof(ShellState), typeof(CaseEvidence), typeof(StoryletRecord),
                typeof(NemesisData), typeof(ModPack),
                typeof(PlayableCharacterData), typeof(BondCharacterData), typeof(RivalClaimant), typeof(StashState), typeof(VehicleState), typeof(VehicleData), typeof(ReturnTrackState), typeof(ContactState), typeof(ProductionSlot), typeof(DealOffer), typeof(PendingDeal), typeof(RegularState), typeof(ProductPreference), typeof(StaffMember), typeof(ItemStack), typeof(ContainerState),
                typeof(Vec2), typeof(ColorRGBA)
            };
            HashSet<Type> visited = new HashSet<Type>();
            for (int i = 0; i < roots.Length; i++)
            {
                ValidateSavedType(roots[i], visited, errors, roots[i].Name);
            }
            Assert.AreEqual(0, errors.Count, "saved-type problems:\n" + string.Join("\n", errors.ToArray()));
        }

        private static void ValidateSavedType(Type type, HashSet<Type> visited, List<string> errors, string path)
        {
            if (type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal)) return;
            if (typeof(IDictionary).IsAssignableFrom(type) || (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Dictionary<,>)))
            {
                errors.Add(path + ": Dictionary/IDictionary is not JsonUtility-safe");
                return;
            }
            if (type.IsArray)
            {
                errors.Add(path + ": arrays are not in the save contract (use List<T>)");
                return;
            }
            if (type.IsGenericType)
            {
                if (type.GetGenericTypeDefinition() == typeof(List<>))
                {
                    ValidateSavedType(type.GetGenericArguments()[0], visited, errors, path + "[]");
                    return;
                }
                errors.Add(path + ": unsupported generic type " + type.Name);
                return;
            }
            if (type == typeof(object) || type.Assembly != typeof(WorldState).Assembly)
            {
                errors.Add(path + ": type " + type.FullName + " is outside Underlord.Core (unsupported by JsonUtility)");
                return;
            }
            if (!type.IsSerializable || type.GetCustomAttribute<SerializableAttribute>() == null)
            {
                errors.Add(path + ": " + type.Name + " is missing [Serializable]");
            }
            if (!visited.Add(type)) return;

            FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++)
            {
                FieldInfo f = fields[i];
                if (f.IsPrivate && !f.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false))
                {
                    errors.Add(path + "." + f.Name + ": non-public field on a saved type will not be serialized by JsonUtility");
                }
                if (f.IsStatic) continue;
                ValidateSavedType(f.FieldType, visited, errors, path + "." + f.Name);
            }
        }

        [Test]
        public void SavedTypeAssemblies_DoNotContainDictionaryFields()
        {
            // Belt and braces: no public field anywhere on the saved roots is a dictionary type.
            Type[] roots = { typeof(WorldState), typeof(CityState), typeof(BusinessState), typeof(WorldEvent), typeof(PlayerProgress), typeof(MixedBatch) };
            for (int r = 0; r < roots.Length; r++)
            {
                FieldInfo[] fields = roots[r].GetFields(BindingFlags.Public | BindingFlags.Instance);
                for (int i = 0; i < fields.Length; i++)
                {
                    string name = fields[i].FieldType.Name;
                    Assert.IsFalse(name.Contains("Dictionary") || name.Contains("Hashtable"), roots[r].Name + "." + fields[i].Name + " is " + name);
                }
            }
        }
    }
}
