// The 36 Char_<id> models (story-bible.md §5 playable mains + §6 NPC bond side characters):
// manifest entries (44 keys = 8 NPC / preset + 20 playable + 16 bond), FBX files on disk, material-slot
// tokens (M_<role>, scanned from the FBX bytes exactly like CharacterImportBuilder.FbxContainsSlot),
// bounds / tri / role budgets that keep CharacterImportBuilder at warnings=0, palette distinctness,
// the CharacterImportBuilder.ExpectedKeys list and the cast-sheet artefacts (tiles + PNG headers).
// Pure file/JSON checks: no Unity, no Blender.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Underlord.CharacterVerifier
{
    public class PlayableCharacterModelTests
    {
        // manifest order (character-models.json writes Darlene before Player; the importer's ExpectedKeys lists Player first -
        // the importer matches by name, not index)
        private static readonly string[] BaseKeys = { "Darlene", "Randy", "Player", "Shopkeeper", "Cop", "CustomerA", "CustomerB", "Botanist" };
        private static readonly string[] PlayableIds =
        {
            "mac_tulley", "bridie_okane", "tessa_mae_keenan", "roz_kavanagh", "desmond_okane", "jules_corrigan",
            "hart_winslow", "dash_beaumont", "simone_beaumont", "lorna_bouchard", "ezra_colton", "nicky_trevino",
            "connie_duchamp", "milo_fang", "wren_halloran", "joe_teller", "ines_montoya", "sy_mcallister",
            "priya_raman", "mo_baptiste"
        };
        private static readonly string[] BondIds =
        {
            "griff_doyle", "rosie_quintero", "hattie_brennan", "gwen_corrigan", "lavinia_cross", "et_landry",
            "ruthie_callahan", "beck_shore", "sylvie_marchand", "romy_fang", "tansy_halloran", "abel_teller",
            "trix_salazar", "tam_weir", "kiran_raman", "mel_osei"
        };
        // roles every Char_* model uses (face + hair brows + mouth + shoes' soles + top / bottom)
        private static readonly string[] RequiredRoles = { "skin", "hair", "top", "topAccent", "bottom", "shoes", "eye", "sclera", "mouth", "sole" };

        private static readonly Regex Hex = new Regex("^#[0-9A-Fa-f]{6}$");

        private static bool _probed;
        private static string _charsDir;
        private static string _playablesDir;
        private static string _shotsDir;

        private static void Probe()
        {
            if (_probed) return;
            _probed = true;
            if (Models.Loaded && Models.FilePath != null)
            {
                _charsDir = Path.GetDirectoryName(Models.FilePath);
                _playablesDir = FindUp(Path.Combine("docs", "art", "characters", "blender", "out", "playables"), "playables.json");
                _shotsDir = FindUp(Path.Combine("docs", "art", "preview", "shots"), "ch-10-playables.png");
            }
            Console.WriteLine("  [char models] dir=" + (_charsDir ?? "(not found)") + " playables=" + (_playablesDir ?? "(not found)") + " shots=" + (_shotsDir ?? "(not found)"));
        }

        private static string FindUp(string relativeDir, string probeFile)
        {
            if (_charsDir == null) return null;
            DirectoryInfo dir = new DirectoryInfo(_charsDir);
            for (int depth = 0; depth < 12 && dir != null; depth++)
            {
                string candidate = Path.Combine(dir.FullName, relativeDir);
                if (File.Exists(Path.Combine(candidate, probeFile))) return candidate;
                dir = dir.Parent;
            }
            return null;
        }

        private static string Key(string id)
        {
            return "Char_" + id;
        }

        private static string[] AllCharKeys()
        {
            List<string> keys = new List<string>();
            for (int i = 0; i < PlayableIds.Length; i++) keys.Add(Key(PlayableIds[i]));
            for (int i = 0; i < BondIds.Length; i++) keys.Add(Key(BondIds[i]));
            return keys.ToArray();
        }

        /// <summary>Whole-token scan identical to CharacterImportBuilder.FbxContainsSlot (so "M_top" does not match "M_topAccent").</summary>
        private static bool FbxContainsSlot(byte[] fbx, string slot)
        {
            if (fbx == null || string.IsNullOrEmpty(slot)) return false;
            byte[] pat = Encoding.ASCII.GetBytes(slot);
            int n = pat.Length;
            if (fbx.Length < n) return false;
            for (int i = 0; i <= fbx.Length - n; i++)
            {
                int j = 0;
                while (j < n && fbx[i + j] == pat[j]) j++;
                if (j != n) continue;
                int after = i + n;
                if (after < fbx.Length)
                {
                    byte c = fbx[after];
                    bool ident = (c >= (byte)'A' && c <= (byte)'Z') || (c >= (byte)'a' && c <= (byte)'z') || (c >= (byte)'0' && c <= (byte)'9') || c == (byte)'_';
                    if (ident) continue;
                }
                return true;
            }
            return false;
        }

        private static int[] PngSize(string path)
        {
            byte[] head = new byte[24];
            using (FileStream fs = File.OpenRead(path))
            {
                int read = 0;
                while (read < head.Length)
                {
                    int n = fs.Read(head, read, head.Length - read);
                    if (n <= 0) break;
                    read += n;
                }
            }
            if (head[0] != 0x89 || head[1] != 0x50 || head[2] != 0x4E || head[3] != 0x47) return null;
            int w = (head[16] << 24) | (head[17] << 16) | (head[18] << 8) | head[19];
            int h = (head[20] << 24) | (head[21] << 16) | (head[22] << 8) | head[23];
            return new int[] { w, h };
        }

        private static string F(double v)
        {
            return v.ToString("0.###", CultureInfo.InvariantCulture);
        }

        // ---------------------------------------------------------------------------------------------
        //  1. manifest contract: 44 keys = 8 + 20 + 16, budgets that keep the importer at warnings=0
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Manifest_Has44Keys_Base8_Plus20Playables_Plus16Bonds_WithinBudgets()
        {
            Probe();
            if (!Models.Loaded)
            {
                Console.WriteLine("  [char models] manifest not found - manifest checks skipped");
                return;
            }
            string[] keys = Models.Keys;
            Check.Equal(44, keys.Length, "manifest has 44 models (8 NPC / preset + 20 playables + 16 bonds)");
            string[] baseKeys = Models.BaseKeys;
            Check.Equal(8, baseKeys.Length, "8 base (NPC / preset) keys");
            for (int i = 0; i < BaseKeys.Length; i++) Check.Equal(BaseKeys[i], baseKeys[i], "base key " + i + " unchanged");
            string[] charKeys = Models.CharKeys;
            Check.Equal(36, charKeys.Length, "36 Char_* keys");
            string[] expected = AllCharKeys();
            for (int i = 0; i < expected.Length; i++) Check.Equal(expected[i], charKeys[i], "Char_* key order at " + i + " (20 playables then 16 bonds)");

            HashSet<string> ids = new HashSet<string>(PlayableIds);
            Check.Equal(20, ids.Count, "20 unique playable ids");
            HashSet<string> bids = new HashSet<string>(BondIds);
            Check.Equal(16, bids.Count, "16 unique bond ids");
            foreach (string id in BondIds) Check.False(ids.Contains(id), "bond id " + id + " is not a playable id (the 4 playable bonds reuse the playable models)");
            foreach (string main in new[] { "bridie_okane", "simone_beaumont", "desmond_okane", "connie_duchamp" })
            {
                Check.True(ids.Contains(main), "cross-linked playable bond " + main + " has its Char_ model");
                Check.False(bids.Contains(main), "playable bond " + main + " is not duplicated as an NPC bond");
            }

            int newRoles = 0;
            int minTris = int.MaxValue, maxTris = 0;
            float minH = 99f, maxH = 0f;
            for (int i = 0; i < charKeys.Length; i++)
            {
                string key = charKeys[i];
                string id = key.Substring("Char_".Length);
                Check.True(id == id.ToLowerInvariant(), key + ": id is lower_snake_case");
                Check.Equal(key, (string)Models.Raw(key, "key"), key + ": key field == manifest key");
                string note = Models.Raw(key, "rootNote") as string;
                Check.False(string.IsNullOrEmpty(note), key + ": rootNote present");

                float h = Models.Height(key);
                Check.InRange(h, 1.60f, 1.84f, key + ": height in the cast range");
                minH = Math.Min(minH, h); maxH = Math.Max(maxH, h);
                int tris = Models.Tris(key);
                Check.InRange(tris, 2500, 5000, key + ": tris inside the 2,500-5,000 painted-hero budget");
                minTris = Math.Min(minTris, tris); maxTris = Math.Max(maxTris, tris);

                // bounds (manifest is in Unity axes: x width, y depth, z height; feet at z ~ 0)
                JsonObject b = Models.Raw(key, "bounds") as JsonObject;
                Check.NotNull(b, key + ": bounds object");
                float x0 = (float)(double)((List<object>)b["x"])[0], x1 = (float)(double)((List<object>)b["x"])[1];
                float y0 = (float)(double)((List<object>)b["y"])[0], y1 = (float)(double)((List<object>)b["y"])[1];
                float z0 = (float)(double)((List<object>)b["z"])[0], z1 = (float)(double)((List<object>)b["z"])[1];
                Check.InRange(z0, -0.02f, 0.03f, key + ": feet on the ground (min y ~ 0; CharacterImportBuilder warns above 0.03)");
                Check.InRange(x1 - x0, 0.35f, 0.75f, key + ": width inside the importer's 0.35-0.75 m band");
                Check.InRange(y1 - y0, 0.30f, 1.00f, key + ": depth inside the importer's 0.30-1.00 m band");
                Check.InRange(z1 - h, 0.0f, 0.149f, key + ": hat / hair adds at most 0.149 m over the authored height (importer tolerance 0.15)");
                Check.InRange(Math.Abs((z1 - z0) - h), 0f, 0.149f, key + ": bounds height within 0.15 m of the manifest height (importer check)");

                // palette: all mandatory roles, valid hexes, 10-18 roles
                string[] roles = Models.RolesOf(key);
                Check.InRange(roles.Length, 10, 18, key + ": palette role count");
                newRoles += roles.Length;
                for (int r = 0; r < roles.Length; r++)
                {
                    string hex = Models.PaletteHex(key, roles[r]);
                    Check.True(hex != null && Hex.IsMatch(hex), key + ": palette role '" + roles[r] + "' is #RRGGBB (" + (hex ?? "null") + ")");
                }
                for (int r = 0; r < RequiredRoles.Length; r++)
                {
                    Check.NotNull(Models.PaletteHex(key, RequiredRoles[r]), key + ": palette has required role '" + RequiredRoles[r] + "'");
                }
                // static models: 2 renderers (root body + Head), no limb parts
                Check.Equal(0, Models.PartNames(key).Length, key + ": no split limb parts (static 2-renderer model)");
            }
            int baseRoles = 0;
            for (int i = 0; i < BaseKeys.Length; i++) baseRoles += Models.PaletteCount(BaseKeys[i]);
            Check.Equal(134, baseRoles, "base 8 models keep their 134 palette roles (unchanged)");
            Check.Equal(455, newRoles, "36 Char_* models contribute 455 palette roles");
            Check.Equal(589, baseRoles + newRoles, "materials total 589 (134 base + 455 new)");
            Console.WriteLine("  [char models] 44 manifest keys: 8 base (134 roles) + 20 playables + 16 bonds (455 roles, " + minTris + "-" + maxTris + " tris, heights " + F(minH) + "-" + F(maxH) + " m)");
        }

        // ---------------------------------------------------------------------------------------------
        //  2. FBX files: exist, carry <Key> + Head + every M_<role> slot token (remaps == roles)
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void CharFbxFiles_Exist_AndContainEveryMaterialSlot()
        {
            Probe();
            if (!Models.Loaded)
            {
                Console.WriteLine("  [char models] manifest not found - FBX checks skipped");
                return;
            }
            string[] charKeys = Models.CharKeys;
            int newRoles = 0, newRemaps = 0, totalBytes = 0;
            for (int i = 0; i < charKeys.Length; i++)
            {
                string key = charKeys[i];
                string path = Path.Combine(_charsDir, key + ".fbx");
                Check.True(File.Exists(path), key + ".fbx exists in Resources/Characters");
                byte[] data = File.ReadAllBytes(path);
                Check.InRange(data.Length, 30000, 300000, key + ".fbx size (bytes)");
                totalBytes += data.Length;
                Check.True(FbxContainsSlot(data, key), key + ".fbx carries its root object name '" + key + "'");
                Check.True(FbxContainsSlot(data, "Head"), key + ".fbx carries the child mesh 'Head'");
                string[] roles = Models.RolesOf(key);
                newRoles += roles.Length;
                for (int r = 0; r < roles.Length; r++)
                {
                    string slot = "M_" + roles[r];
                    if (FbxContainsSlot(data, slot)) newRemaps++;
                    else Check.Fail(key + ".fbx has no material slot token '" + slot + "' (role would not be remapped by CharacterImportBuilder)");
                }
            }
            Check.Equal(455, newRoles, "36 models reference 455 palette roles");
            Check.Equal(455, newRemaps, "every Char_* palette role is an FBX material slot (remaps == roles)");

            // base 8 (unchanged): count the slots the importer remaps (127 of 134 roles)
            int baseRemaps = 0;
            for (int i = 0; i < BaseKeys.Length; i++)
            {
                string key = BaseKeys[i];
                byte[] data = File.ReadAllBytes(Path.Combine(_charsDir, key + ".fbx"));
                string[] roles = Models.RolesOf(key);
                for (int r = 0; r < roles.Length; r++) if (FbxContainsSlot(data, "M_" + roles[r])) baseRemaps++;
            }
            Check.Equal(127, baseRemaps, "base 8 models keep 127 FBX material slots");
            int materials = 134 + newRoles;
            int remaps = baseRemaps + newRemaps;
            Check.Equal(589, materials, "expected materials total 589");
            Check.Equal(582, remaps, "expected remaps total 582");
            Console.WriteLine("  [CharacterImportBuilder] EXPECTED: imported 44 models, " + materials + " materials, " + remaps + " remaps; warnings=0  (Char_* FBX " + (totalBytes / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture) + " MB)");
        }

        // ---------------------------------------------------------------------------------------------
        //  3. distinctness across the 36 models
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void CharModels_AreDistinct_LooksAndHeights()
        {
            Probe();
            if (!Models.Loaded) return;
            string[] charKeys = Models.CharKeys;
            HashSet<string> looks = new HashSet<string>();
            HashSet<string> tops = new HashSet<string>();
            HashSet<int> heights = new HashSet<int>();
            HashSet<string> notes = new HashSet<string>();
            for (int i = 0; i < charKeys.Length; i++)
            {
                string key = charKeys[i];
                string look = Models.PaletteHex(key, "skin") + "|" + Models.PaletteHex(key, "hair") + "|" + Models.PaletteHex(key, "top") + "|"
                    + Models.PaletteHex(key, "topAccent") + "|" + Models.PaletteHex(key, "bottom") + "|" + Models.PaletteHex(key, "shoes");
                Check.True(looks.Add(look), key + ": palette look signature unique (" + look + ")");
                tops.Add(Models.PaletteHex(key, "top"));
                heights.Add((int)Math.Round(Models.Height(key) * 100f));
                notes.Add((string)Models.Raw(key, "rootNote"));
            }
            Check.Equal(36, looks.Count, "36 distinct palette looks (skin / hair / top / topAccent / bottom / shoes)");
            Check.Equal(36, notes.Count, "36 distinct rootNote descriptions");
            Check.True(tops.Count >= 32, "top colours nearly all different (" + tops.Count + " distinct of 36)");
            Check.True(heights.Count >= 12, "heights varied (" + heights.Count + " distinct heights across 1.60-1.84 m)");
            Console.WriteLine("  [char models] distinct: looks=" + looks.Count + " tops=" + tops.Count + " heights=" + heights.Count + " notes=" + notes.Count);
        }

        // ---------------------------------------------------------------------------------------------
        //  4. CharacterImportBuilder.ExpectedKeys covers exactly the manifest keys (44)
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void ImporterExpectedKeys_MatchManifest()
        {
            Probe();
            if (!Models.Loaded || _charsDir == null) return;
            string editorPath = Path.GetFullPath(Path.Combine(_charsDir, "..", "..", "Editor", "CharacterImportBuilder.cs"));
            Check.True(File.Exists(editorPath), "Editor/CharacterImportBuilder.cs found next to Resources/Characters");
            string text = File.ReadAllText(editorPath);
            int a = text.IndexOf("ExpectedKeys =", StringComparison.Ordinal);
            int b = text.IndexOf("};", a, StringComparison.Ordinal);
            Check.True(a >= 0 && b > a, "ExpectedKeys array found");
            string block = text.Substring(a, b - a);
            MatchCollection matches = Regex.Matches(block, "\"([A-Za-z0-9_]+)\"");
            List<string> keys = new List<string>();
            for (int i = 0; i < matches.Count; i++) keys.Add(matches[i].Groups[1].Value);
            Check.Equal(44, keys.Count, "ExpectedKeys has 44 entries");
            Check.Equal(44, new HashSet<string>(keys).Count, "ExpectedKeys entries unique");
            string[] manifestKeys = Models.Keys;
            HashSet<string> set = new HashSet<string>(manifestKeys);
            for (int i = 0; i < keys.Count; i++) Check.True(set.Contains(keys[i]), "ExpectedKeys entry '" + keys[i] + "' exists in character-models.json");
            for (int i = 0; i < manifestKeys.Length; i++) Check.True(keys.Contains(manifestKeys[i]), "manifest key '" + manifestKeys[i] + "' is listed in ExpectedKeys");
            HashSet<string> baseSet = new HashSet<string>(BaseKeys);
            for (int i = 0; i < BaseKeys.Length; i++) Check.True(baseSet.Contains(keys[i]), "ExpectedKeys starts with the 8 base keys (" + i + " = " + keys[i] + ")");
            Check.Equal(baseSet.Count, new HashSet<string>(keys.GetRange(0, 8)).Count, "ExpectedKeys first 8 are exactly the 8 base keys");
            for (int i = 0; i < PlayableIds.Length; i++) Check.Equal(Key(PlayableIds[i]), keys[8 + i], "ExpectedKeys playable " + i);
            for (int i = 0; i < BondIds.Length; i++) Check.Equal(Key(BondIds[i]), keys[28 + i], "ExpectedKeys bond " + i);
            // Wave 5 (docs/design/character-material-consolidation.md §5c): the summary line's material count changes
            // with consolidation (589 per-role materials on main today -> 87 distinct shared materials in Plan B′).
            // The role/slot counts above stay 589 / 582 (manifest roles / FBX slots, unaffected by consolidation); the
            // builder header comment must carry "imported 44 models, <N> materials, 582 remaps; warnings=0" on one line.
            Regex summaryLine = new Regex(@"imported 44 models, \d+ materials, 582 remaps;\s*warnings=0");
            string[] summaryLines = text.Replace("\r\n", "\n").Split('\n');
            string matchedSummary = null;
            for (int i = 0; i < summaryLines.Length; i++)
            {
                if (summaryLine.IsMatch(summaryLines[i])) { matchedSummary = summaryLines[i].Trim(); break; }
            }
            Check.True(matchedSummary != null, "CharacterImportBuilder comments carry the expected 44-model summary line (imported 44 models, <N> materials, 582 remaps; warnings=0 — 589 before consolidation, 87 after Plan B′)");
            Console.WriteLine("  [CharacterImportBuilder] header summary: " + matchedSummary);
        }

        // ---------------------------------------------------------------------------------------------
        //  5. cast artefacts: rows JSON + tiles + PNG sheets (when the docs tree is present)
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void CastRows_Tiles_AndSheets_Exist()
        {
            Probe();
            if (!Models.Loaded) return;
            Check.NotNull(_playablesDir, "docs/art/characters/blender/out/playables present");
            Check.NotNull(_shotsDir, "docs/art/preview/shots present");

            JsonObject playables = MiniJson.Parse(File.ReadAllText(Path.Combine(_playablesDir, "playables.json"))) as JsonObject;
            JsonObject bonds = MiniJson.Parse(File.ReadAllText(Path.Combine(_playablesDir, "bonds.json"))) as JsonObject;
            List<object> pRows = (List<object>)playables["rows"];
            List<object> bRows = (List<object>)bonds["rows"];
            Check.Equal(20, pRows.Count, "playables.json: 20 rows");
            Check.Equal(16, bRows.Count, "bonds.json: 16 rows");
            Check.Equal(20, (int)(double)playables["count"], "playables.json count");
            Check.Equal(16, (int)(double)bonds["count"], "bonds.json count");

            HashSet<string> playableLabels = new HashSet<string>();
            int[] famP = new int[3], famB = new int[3];
            string[] famNames = { "O'Kane", "Beaumont", "Halloran" };
            for (int i = 0; i < pRows.Count; i++)
            {
                JsonObject r = (JsonObject)pRows[i];
                string key = Key(PlayableIds[i]);
                Check.Equal(key, (string)r["key"], "playables.json row " + i + " key");
                Check.True(Models.Has(key), "playables.json row " + i + " key exists in the manifest");
                Check.Equal((double)Models.Tris(key), (double)r["tris"], "playables.json row " + key + " tris == manifest tris");
                Check.Equal((double)Models.Height(key), (double)(float)(double)r["height"], "playables.json row " + key + " height == manifest height");
                playableLabels.Add((string)r["label"]);
                int fi = Array.IndexOf(famNames, (string)r["family"]);
                Check.True(fi >= 0, key + ": family is O'Kane / Beaumont / Halloran");
                famP[fi]++;
            }
            Check.Equal(7, famP[0], "O'Kane playables: 7");
            Check.Equal(7, famP[1], "Beaumont playables: 7");
            Check.Equal(6, famP[2], "Halloran playables: 6");

            for (int i = 0; i < bRows.Count; i++)
            {
                JsonObject r = (JsonObject)bRows[i];
                string key = Key(BondIds[i]);
                Check.Equal(key, (string)r["key"], "bonds.json row " + i + " key");
                Check.True(Models.Has(key), "bonds.json row " + i + " key exists in the manifest");
                Check.Equal((double)Models.Tris(key), (double)r["tris"], "bonds.json row " + key + " tris == manifest tris");
                Check.True(playableLabels.Contains((string)r["bondOf"]), key + ": bondOf '" + r["bondOf"] + "' is a playable label");
                int fi = Array.IndexOf(famNames, (string)r["family"]);
                Check.True(fi >= 0, key + ": family is O'Kane / Beaumont / Halloran");
                famB[fi]++;
            }
            Check.Equal(5, famB[0], "O'Kane bonds: 5");
            Check.Equal(5, famB[1], "Beaumont bonds: 5");
            Check.Equal(6, famB[2], "Halloran bonds: 6");

            // tiles (400 x 768 PNG) for all 36 keys
            string[] all = AllCharKeys();
            for (int i = 0; i < all.Length; i++)
            {
                string tile = Path.Combine(_playablesDir, "tiles", all[i] + ".png");
                Check.True(File.Exists(tile), "tile " + all[i] + ".png exists");
                int[] size = PngSize(tile);
                Check.NotNull(size, "tile " + all[i] + " is a PNG");
                Check.Equal(400, size[0], "tile " + all[i] + " width 400");
                Check.Equal(768, size[1], "tile " + all[i] + " height 768");
            }
            // sheets
            int[] png10 = PngSize(Path.Combine(_shotsDir, "ch-10-playables.png"));
            Check.NotNull(png10, "ch-10-playables.png is a PNG");
            Check.Equal(1400, png10[0], "ch-10-playables.png width 1400 (7 columns)");
            Check.Equal(1586, png10[1], "ch-10-playables.png height 1586 (3 family rows)");
            int[] png11 = PngSize(Path.Combine(_shotsDir, "ch-11-bonds.png"));
            Check.NotNull(png11, "ch-11-bonds.png is a PNG");
            Check.Equal(1200, png11[0], "ch-11-bonds.png width 1200 (6 columns)");
            Check.Equal(1586, png11[1], "ch-11-bonds.png height 1586 (3 family rows)");
        }
    }
}
