// Leap 2 / L6 "lieutenants in the world": LieutenantRosterSpawner — pure VisibleRosterIndices selection,
// refresh/despawn/reuse reconciliation, anchor slot placement, hire/dismiss/betray/quit/state-replaced
// events, throttled Update refresh, unknown-id warning, null GameManager. Runs the REAL spawner +
// LieutenantVisualLibrary + NpcCharacterPresenter + CharacterAssembler + Core GameManager (real
// GameManager state via new GameManager(cfg, catalog).NewGame()) against the stubs in UnityStubs.cs.
// EditMode does not run Awake/OnEnable/Update, so the tests call RefreshNow() / the private hooks via
// reflection exactly like the EditMode mirror (UnityEditMode/LieutenantSpawnerTests.cs).
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using Underlord.Core;
using Underlord.Gameplay;
using Underlord.Gameplay.Characters;
using Underlord.Gameplay.Characters.Nameplates;
using Underlord.Gameplay.WorldUI;

namespace Underlord.CharacterVerifier
{
    public class LieutenantSpawnerTests
    {
        private const string ResourcePath = "Characters/lieutenants";
        private const string JsonRelPath = "Assets/_Project/Resources/Characters/lieutenants.json";
        private const string Ashford = "ashford";
        private const string CityB = "city_b";

        private static readonly MethodInfo OnEnableMethod = typeof(LieutenantRosterSpawner).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo OnDisableMethod = typeof(LieutenantRosterSpawner).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo OnDestroyMethod = typeof(LieutenantRosterSpawner).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo UpdateMethod = typeof(LieutenantRosterSpawner).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly PropertyInfo InstanceProperty = typeof(GameManager).GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);

        private static string _jsonText;
        private static bool _probed;

        private static string JsonText
        {
            get
            {
                if (!_probed)
                {
                    _probed = true;
                    string found = FindFile();
                    if (found != null) _jsonText = File.ReadAllText(found);
                    Console.WriteLine(found != null
                        ? "  [lieutenants] loaded " + JsonRelPath + " (" + _jsonText.Length + " bytes)"
                        : "  [lieutenants] " + JsonRelPath + " not found - spawner look tests use the library fallback");
                }
                return _jsonText;
            }
        }

        private static string FindFile()
        {
            string[] starts = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            for (int s = 0; s < starts.Length; s++)
            {
                if (string.IsNullOrEmpty(starts[s])) continue;
                DirectoryInfo dir;
                try { dir = new DirectoryInfo(starts[s]); }
                catch (Exception) { continue; }
                for (int depth = 0; depth < 12 && dir != null; depth++)
                {
                    string direct = Path.Combine(dir.FullName, JsonRelPath.Replace('/', Path.DirectorySeparatorChar));
                    if (File.Exists(direct)) return direct;
                    string underGame = Path.Combine(dir.FullName, "game", JsonRelPath.Replace('/', Path.DirectorySeparatorChar));
                    if (File.Exists(underGame)) return underGame;
                    dir = dir.Parent;
                }
            }
            return null;
        }

        // ---------------------------------------------------------------------------------------------
        //  helpers
        // ---------------------------------------------------------------------------------------------

        private static void Reset()
        {
            GameEvents.Reset();
            InstanceProperty.SetValue(null, null);
            Resources.Clear();
            CharacterModelLibrary.ResetCache();
            CharacterMaterials.ClearCache();
            LieutenantVisualLibrary.ResetCache();
            NemesisVisualLibrary.ResetCache();
            NameplateAttacher.Calls.Clear();
            Debug.Logs.Clear();
            Debug.Warnings.Clear();
            if (JsonText != null) Resources.Register(ResourcePath, new TextAsset(JsonText));
            Resources.Register("Characters/CustomerA", MakeLimbedModel("CustomerA"));
            Resources.Register("Characters/CustomerB", MakeLimbedModel("CustomerB"));
            CharacterModelLibrary.ResetCache();
        }

        private static Material[] Mats(params string[] names)
        {
            Material[] arr = new Material[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                Material m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                m.name = names[i];
                arr[i] = m;
            }
            return arr;
        }

        private static void AddLimb(GameObject root, string name, Vector3 pivot, string materialName)
        {
            GameObject limb = new GameObject(name);
            limb.transform.SetParent(root.transform, false);
            limb.transform.localPosition = pivot;
            limb.AddComponent<MeshRenderer>().sharedMaterials = Mats(materialName);
        }

        private static GameObject MakeLimbedModel(string key)
        {
            string prefix = "M_" + key + "_";
            GameObject root = new GameObject(key);
            root.AddComponent<MeshRenderer>().sharedMaterials = Mats(prefix + "skin", prefix + "top", prefix + "topAccent", prefix + "eye");
            GameObject head = new GameObject("Head");
            head.transform.SetParent(root.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.50f, 0f);
            head.AddComponent<MeshRenderer>().sharedMaterials = Mats(prefix + "skin", prefix + "hair", prefix + "mouth");
            AddLimb(root, "LegL", new Vector3(-0.088f, 0.955f, 0.006f), prefix + "bottom");
            AddLimb(root, "LegR", new Vector3(0.088f, 0.955f, 0.006f), prefix + "bottom");
            AddLimb(root, "ArmL", new Vector3(-0.154f, 1.422f, 0f), prefix + "top");
            AddLimb(root, "ArmR", new Vector3(0.154f, 1.422f, 0f), prefix + "top");
            return root;
        }

        /// <summary>Real Core GameManager with a two-city minimal catalog: ashford + city_b, 26-strong lieutenant roster.</summary>
        private static GameManager NewGame()
        {
            WorldCatalog catalog = new WorldCatalog();
            catalog.cities.Add(new CityData { id = Ashford, displayName = "Ashford", sceneName = "City_Ashford", unlockLevel = 1 });
            catalog.cities.Add(new CityData { id = CityB, displayName = "City B", sceneName = "City_B", unlockLevel = 1 });
            GameManager gm = new GameManager(new BalanceConfig { startingCityId = Ashford }, catalog);
            gm.NewGame();
            return gm;
        }

        private static void Hire(GameManager gm, string id, string cityId)
        {
            CoreResult r = gm.TryHireLieutenant(id, cityId);
            Check.True(r.success, "hire " + id + " in " + cityId + " (" + r.error + ")");
        }

        private static LieutenantRosterSpawner NewSpawner(string name, Vector3 position, float yawDeg, Transform anchor = null, float spacing = 1.4f, int maxVisible = 6, string cityOverride = "", bool followGameClock = true, float refreshSeconds = 1.5f)
        {
            GameObject go = new GameObject(name);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            go.SetActive(false);
            LieutenantRosterSpawner spawner = go.AddComponent<LieutenantRosterSpawner>();
            spawner.Configure(anchor, spacing, maxVisible, cityOverride, followGameClock, refreshSeconds);
            return spawner;
        }

        private static GameObject Child(LieutenantRosterSpawner spawner, string lieutenantId)
        {
            Transform t = spawner.Anchor; // children are parented to the anchor (own transform when no override)
            for (int i = 0; i < t.childCount; i++)
            {
                if (t.GetChild(i).gameObject.name == LieutenantRosterSpawner.SpawnedPrefix + lieutenantId) return t.GetChild(i).gameObject;
            }
            return null;
        }

        private static int ChildCount(LieutenantRosterSpawner spawner)
        {
            int n = 0;
            Transform t = spawner.Anchor;
            for (int i = 0; i < t.childCount; i++)
            {
                if (t.GetChild(i).gameObject.name.StartsWith(LieutenantRosterSpawner.SpawnedPrefix, StringComparison.Ordinal)) n++;
            }
            return n;
        }

        private static void Invoke(MethodInfo method, object target)
        {
            method.Invoke(target, null);
        }

        private static int CountWarnings(string contains)
        {
            int n = 0;
            for (int i = 0; i < Debug.Warnings.Count; i++)
            {
                if (Debug.Warnings[i] != null && Debug.Warnings[i].IndexOf(contains, StringComparison.Ordinal) >= 0) n++;
            }
            return n;
        }

        private static WorldState ManualState(params LieutenantState[] roster)
        {
            WorldState state = new WorldState();
            state.player = new PlayerProgress();
            state.player.currentCityId = Ashford;
            state.player.lieutenants = new List<LieutenantState>();
            for (int i = 0; i < roster.Length; i++) state.player.lieutenants.Add(roster[i]);
            return state;
        }

        private static LieutenantState Lt(string id, string cityId, string status)
        {
            LieutenantState lt = new LieutenantState();
            lt.id = id;
            lt.name = "Name " + id;
            lt.cityId = cityId;
            lt.status = status;
            return lt;
        }

        // ---------------------------------------------------------------------------------------------
        //  1. pure helper
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Spawner_VisibleRosterIndices_PureSelection()
        {
            WorldState roster = ManualState(
                Lt("lt_01", Ashford, LieutenantStatuses.Active),        // 0  visible
                Lt("lt_02", "", LieutenantStatuses.Unassigned),         // 1  not active
                Lt("lt_03", CityB, LieutenantStatuses.Active),          // 2  other city
                Lt("lt_04", Ashford, LieutenantStatuses.Active),        // 3  visible
                Lt("lt_05", Ashford, LieutenantStatuses.Quit),          // 4  quit
                Lt("lt_06", Ashford, LieutenantStatuses.Betrayed),      // 5  betrayed
                Lt("lt_07", Ashford, LieutenantStatuses.Active),        // 6  visible
                null,                                                   // 7  null entry tolerated
                Lt("lt_09", Ashford, LieutenantStatuses.Active));       // 8  visible
            Check.Equal("0,3,6,8", Join(LieutenantRosterSpawner.VisibleRosterIndices(roster, Ashford, 6)), "active in ashford, roster order");
            Check.Equal("0,3", Join(LieutenantRosterSpawner.VisibleRosterIndices(roster, Ashford, 2)), "maxVisible caps the list (first in roster order)");
            Check.Equal("0", Join(LieutenantRosterSpawner.VisibleRosterIndices(roster, Ashford, 1)), "maxVisible 1");
            Check.Equal("2", Join(LieutenantRosterSpawner.VisibleRosterIndices(roster, CityB, 6)), "other city");
            Check.Equal("", Join(LieutenantRosterSpawner.VisibleRosterIndices(roster, "nowhere", 6)), "unknown city -> empty");
            Check.Equal("", Join(LieutenantRosterSpawner.VisibleRosterIndices(roster, "", 6)), "empty city -> empty");
            Check.Equal("", Join(LieutenantRosterSpawner.VisibleRosterIndices(roster, null, 6)), "null city -> empty");
            Check.Equal("", Join(LieutenantRosterSpawner.VisibleRosterIndices(roster, Ashford, 0)), "maxVisible 0 -> empty");
            Check.Equal("", Join(LieutenantRosterSpawner.VisibleRosterIndices(roster, Ashford, -3)), "negative maxVisible -> empty");
            Check.Equal("", Join(LieutenantRosterSpawner.VisibleRosterIndices(null, Ashford, 6)), "null state -> empty");

            WorldState noPlayer = new WorldState();
            noPlayer.player = null;
            Check.Equal("", Join(LieutenantRosterSpawner.VisibleRosterIndices(noPlayer, Ashford, 6)), "null player -> empty");
            WorldState noRoster = new WorldState();
            noRoster.player = new PlayerProgress();
            noRoster.player.lieutenants = null;
            Check.Equal("", Join(LieutenantRosterSpawner.VisibleRosterIndices(noRoster, Ashford, 6)), "null roster -> empty");

            // against the real Core GameManager roster (26 generated lieutenants, ids lt_01..lt_26)
            Reset();
            GameManager gm = NewGame();
            Check.Equal(26, gm.State.player.lieutenants.Count, "real roster has 26 lieutenants");
            Check.Equal("", Join(LieutenantRosterSpawner.VisibleRosterIndices(gm.State, Ashford, 6)), "fresh game: nobody active");
            Hire(gm, "lt_01", Ashford);
            Hire(gm, "lt_05", Ashford);
            Hire(gm, "lt_03", CityB);
            Hire(gm, "lt_10", Ashford);
            Check.Equal("0,4,9", Join(LieutenantRosterSpawner.VisibleRosterIndices(gm.State, Ashford, 6)), "hired in ashford -> roster indices 0,4,9");
            Check.Equal("0,4", Join(LieutenantRosterSpawner.VisibleRosterIndices(gm.State, Ashford, 2)), "capped to 2");
            Check.Equal("2", Join(LieutenantRosterSpawner.VisibleRosterIndices(gm.State, CityB, 6)), "city_b -> lt_03 (index 2)");
            Check.Equal(26, gm.State.player.lieutenants.Count, "selection never mutates the roster");
            InstanceProperty.SetValue(null, null);
            GameEvents.Reset();
        }

        private static string Join(IReadOnlyList<int> values)
        {
            if (values == null || values.Count == 0) return "";
            string s = "";
            for (int i = 0; i < values.Count; i++) s += (i == 0 ? "" : ",") + values[i];
            return s;
        }

        // ---------------------------------------------------------------------------------------------
        //  2. RefreshNow: spawn / place / reuse
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Spawner_RefreshNow_SpawnsPresenterChildren_AtAnchorSlots()
        {
            Reset();
            GameManager gm = NewGame();
            Vector3 pos = new Vector3(2f, 0f, 3f);
            LieutenantRosterSpawner spawner = NewSpawner("LieutenantRoster", pos, 90f, null, 1.4f, 6);
            GameObject root = spawner.gameObject;
            root.SetActive(true);

            Check.Equal(0, spawner.RefreshNow(), "no active lieutenants -> 0");
            Check.Equal(0, spawner.SpawnedCount, "SpawnedCount 0");
            Check.Equal(0, ChildCount(spawner), "no children");
            Check.True(ReferenceEquals(root.transform, spawner.Anchor), "anchor defaults to own transform");

            Hire(gm, "lt_01", Ashford);   // roster index 0 -> look 0 (bookkeeper, seed 163 odd -> CustomerB)
            Hire(gm, "lt_05", Ashford);   // roster index 4 -> look 4 (driver, seed 129 odd -> CustomerB)
            Hire(gm, "lt_03", CityB);     // other city -> never shown in ashford
            int n = spawner.RefreshNow();
            Check.Equal(2, n, "RefreshNow returns the 2 visible ashford lieutenants");
            Check.Equal(2, spawner.SpawnedCount, "SpawnedCount 2");
            Check.Equal(2, ChildCount(spawner), "two spawned children");

            GameObject child1 = Child(spawner, "lt_01");
            GameObject child5 = Child(spawner, "lt_05");
            Check.NotNull(child1, "child Lieutenant_lt_01");
            Check.NotNull(child5, "child Lieutenant_lt_05");
            Check.Equal(null, Child(spawner, "lt_03"), "city_b lieutenant not spawned in ashford");
            Check.True(ReferenceEquals(child1.transform.parent, root.transform), "child parented to the anchor");

            // slots: lt_01 at -0.7, lt_05 at +0.7 along anchor.right (anchor yaw 90 deg)
            Vector3 right = root.transform.right;
            Check.InRange(right.x, 0f - 1e-4f, 0f + 1e-4f, "anchor.right x (yaw 90)");
            Check.InRange(right.z, -1f, -1e-4f, "anchor.right z (yaw 90)");
            float spacing = 1.4f;
            Check.InRange((child1.transform.position - pos).x, right.x * -0.5f * spacing - 1e-3f, right.x * -0.5f * spacing + 1e-3f, "child1 slot x");
            Check.InRange((child1.transform.position - pos).z, right.z * -0.5f * spacing - 1e-3f, right.z * -0.5f * spacing + 1e-3f, "child1 slot z");
            Check.InRange((child5.transform.position - pos).x, right.x * 0.5f * spacing - 1e-3f, right.x * 0.5f * spacing + 1e-3f, "child5 slot x");
            Check.InRange((child5.transform.position - pos).z, right.z * 0.5f * spacing - 1e-3f, right.z * 0.5f * spacing + 1e-3f, "child5 slot z");
            Check.InRange(child1.transform.position.y, pos.y, 1e-4f, "slot keeps anchor height");
            Check.InRange(child1.transform.rotation.eulerY, 90f - 0.01f, 90f + 0.01f, "child1 faces the anchor yaw");
            Check.InRange(child5.transform.rotation.eulerY, 90f - 0.01f, 90f + 0.01f, "child5 faces the anchor yaw");

            // presenter + character: look applied through LieutenantVisualLibrary, built via EnsureCharacter
            NpcCharacterPresenter p1 = child1.GetComponent<NpcCharacterPresenter>();
            Check.NotNull(p1, "NpcCharacterPresenter on the child");
            Check.True(p1.UseCustomRecipe, "custom-recipe mode on");
            Check.Equal(CharacterArchetype.Customer, p1.CustomArchetype, "civilian Customer archetype");
            Check.Equal(LieutenantVisualLibrary.SeedFor(0), p1.CustomSeed, "lt_01 seed = look 0");
            Check.Equal(163, p1.CustomSeed, "look 0 seed 163");
            Check.Equal(1.62f, p1.CustomHeight, "look 0 height 1.62");
            LieutenantState lt1 = gm.FindLieutenant("lt_01");
            Check.False(string.IsNullOrEmpty(lt1.name), "Core roster has a real name for lt_01");
            Check.Equal(lt1.name, p1.CustomDisplayName, "presenter display name = the lieutenant's real roster name");
            ProceduralCharacter pc1 = p1.Character;
            Check.NotNull(pc1, "character built by the spawner (EnsureCharacter)");
            Check.Equal(lt1.name, pc1.DisplayName, "character DisplayName = roster name");
            Check.Equal("Character_Customer_" + lt1.name, pc1.gameObject.name, "body root name uses the roster name");
            Check.True(pc1.UsesModel, "model path (CustomerB)");
            Check.Equal("CustomerB", pc1.ModelKey, "lt_01 look 0 -> seed 163 odd -> CustomerB");
            Check.Equal(6, pc1.Renderers.Length, "6 renderers (body + head + 4 limbs)");
            CharacterWalkAnimator walk1 = pc1.gameObject.GetComponent<CharacterWalkAnimator>();
            Check.NotNull(walk1, "4-limb CharacterWalkAnimator on the spawned lieutenant");
            Check.Equal(4, walk1.LimbCount, "4 limbs");
            Check.InRange(pc1.Height, 1.619f, 1.621f, "lieutenant height 1.62 (look 0)");
            CharacterNameplate[] plates = pc1.gameObject.GetComponentsInChildren<CharacterNameplate>(true);
            Check.Equal(1, plates.Length, "one nameplate on the lieutenant");
            Check.Equal(lt1.name, plates[0].DisplayText, "nameplate shows the real roster name");
            WorldTitleTag tag1 = child1.GetComponent<WorldTitleTag>();
            Check.NotNull(tag1, "WorldTitleTag on the child (unified-label metadata)");
            Check.Equal(lt1.name, tag1.Title, "tag title = roster name");
            Check.Equal("Bookkeeper", tag1.Subtitle, "tag subtitle = archetype label");

            NpcCharacterPresenter p5 = child5.GetComponent<NpcCharacterPresenter>();
            Check.Equal("Driver", child5.GetComponent<WorldTitleTag>().Subtitle, "lt_05 subtitle = Driver");
            Check.Equal(LieutenantVisualLibrary.SeedFor(4), p5.CustomSeed, "lt_05 uses look 4 (roster index 4)");
            Check.Equal(gm.FindLieutenant("lt_05").name, p5.Character.DisplayName, "lt_05 real name");
            Check.Equal("CustomerB", p5.Character.ModelKey, "lt_05 look 4 -> seed 129 odd -> CustomerB");
            Check.Equal(2, NameplateAttacher.Calls.Count, "two nameplate attaches (one per lieutenant)");

            // idempotent refresh: same children reused, no re-attach, slots unchanged
            int callCount = NameplateAttacher.Calls.Count;
            Check.Equal(2, spawner.RefreshNow(), "second RefreshNow -> still 2");
            Check.True(ReferenceEquals(child1, Child(spawner, "lt_01")), "lt_01 child reused (same GameObject)");
            Check.True(ReferenceEquals(child5, Child(spawner, "lt_05")), "lt_05 child reused");
            Check.True(ReferenceEquals(pc1, child1.GetComponent<NpcCharacterPresenter>().Character), "lt_01 character reused (not rebuilt)");
            Check.Equal(callCount, NameplateAttacher.Calls.Count, "no extra nameplate attach on refresh");
            Check.Equal(2, ChildCount(spawner), "still 2 children");

            // Contract: the presenter's Character is the public build path; the body is NOT a player, no collider needed
            Check.False(pc1.IsPlayer, "lieutenant is not the player");
        }

        // ---------------------------------------------------------------------------------------------
        //  3. despawn: dismiss / move / betray / quit + reposition of the rest
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Spawner_Despawns_OnDismiss_Move_Betray_Quit_AndRepositionsTheRest()
        {
            Reset();
            GameManager gm = NewGame();
            Vector3 pos = new Vector3(0f, 0f, 0f);
            LieutenantRosterSpawner spawner = NewSpawner("Roster", pos, 0f, null, 2f, 6);
            spawner.gameObject.SetActive(true);

            Hire(gm, "lt_01", Ashford);   // index 0
            Hire(gm, "lt_04", Ashford);   // index 3
            Hire(gm, "lt_07", Ashford);   // index 6
            Check.Equal(3, spawner.RefreshNow(), "3 active in ashford");
            GameObject c1 = Child(spawner, "lt_01");
            GameObject c4 = Child(spawner, "lt_04");
            GameObject c7 = Child(spawner, "lt_07");
            Check.NotNull(c1, "lt_01 spawned");
            Check.NotNull(c4, "lt_04 spawned");
            Check.NotNull(c7, "lt_07 spawned");
            // anchor yaw 0 -> right = +X; 3 slots at -2, 0, +2
            Check.InRange(c1.transform.position.x, -2f - 1e-3f, -2f + 1e-3f, "slot 0 at -2");
            Check.InRange(c4.transform.position.x, 0f - 1e-3f, 0f + 1e-3f, "slot 1 at 0");
            Check.InRange(c7.transform.position.x, 2f - 1e-3f, 2f + 1e-3f, "slot 2 at +2");

            // dismiss lt_04 -> 2 left, re-centred at -1 / +1, same instances reused
            CoreResult dismissed = gm.TryDismissLieutenant("lt_04");
            Check.True(dismissed.success, "dismiss lt_04 (" + dismissed.error + ")");
            Check.Equal(2, spawner.RefreshNow(), "2 after dismissing lt_04");
            Check.Equal(null, Child(spawner, "lt_04"), "lt_04 child despawned");
            Check.True(ReferenceEquals(c1, Child(spawner, "lt_01")), "lt_01 instance reused after dismiss");
            Check.True(ReferenceEquals(c7, Child(spawner, "lt_07")), "lt_07 instance reused after dismiss");
            Check.InRange(c1.transform.position.x, -1f - 1e-3f, -1f + 1e-3f, "lt_01 re-centred at -1");
            Check.InRange(c7.transform.position.x, 1f - 1e-3f, 1f + 1e-3f, "lt_07 re-centred at +1");

            // betrayed (as the daily rollover marks it): status + city cleared -> despawn
            LieutenantState lt7 = gm.FindLieutenant("lt_07");
            lt7.status = LieutenantStatuses.Betrayed;
            lt7.cityId = "";
            Check.Equal(1, spawner.RefreshNow(), "1 after lt_07 betrayed");
            Check.Equal(null, Child(spawner, "lt_07"), "betrayed lt_07 despawned");
            Check.InRange(c1.transform.position.x, 0f - 1e-3f, 0f + 1e-3f, "lt_01 centred at 0 alone");

            // quit status -> despawn; a new hire joins and is placed next to the survivor
            Hire(gm, "lt_02", Ashford);   // index 1
            Check.Equal(2, spawner.RefreshNow(), "2 after hiring lt_02");
            GameObject c2 = Child(spawner, "lt_02");
            Check.NotNull(c2, "lt_02 spawned");
            Check.InRange(c1.transform.position.x, -1f - 1e-3f, -1f + 1e-3f, "lt_01 at -1 with lt_02");
            Check.InRange(c2.transform.position.x, 1f - 1e-3f, 1f + 1e-3f, "lt_02 at +1");
            gm.FindLieutenant("lt_02").status = LieutenantStatuses.Quit;
            gm.FindLieutenant("lt_02").cityId = "";
            Check.Equal(1, spawner.RefreshNow(), "1 after lt_02 quit");
            Check.Equal(null, Child(spawner, "lt_02"), "quit lt_02 despawned");

            // moved city: dismiss + hire in city_b -> no longer visible in ashford
            Check.True(gm.TryDismissLieutenant("lt_01").success, "dismiss lt_01 to move it");
            Hire(gm, "lt_01", CityB);
            Check.Equal(0, spawner.RefreshNow(), "0 after lt_01 moved to city_b");
            Check.Equal(0, spawner.SpawnedCount, "SpawnedCount 0");
            Check.Equal(0, ChildCount(spawner), "no children left");
        }

        // ---------------------------------------------------------------------------------------------
        //  4. maxVisible cap, city override, current-city following
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Spawner_MaxVisible_CityOverride_AndCurrentCity()
        {
            Reset();
            GameManager gm = NewGame();
            LieutenantRosterSpawner spawner = NewSpawner("Roster", Vector3.zero, 0f, null, 1.5f, 2);
            spawner.gameObject.SetActive(true);

            Hire(gm, "lt_01", Ashford);   // index 0
            Hire(gm, "lt_03", Ashford);   // index 2
            Hire(gm, "lt_05", Ashford);   // index 4
            Hire(gm, "lt_08", Ashford);   // index 7
            Hire(gm, "lt_06", CityB);     // index 5, city_b

            Check.Equal(2, spawner.RefreshNow(), "maxVisible 2 caps 4 active lieutenants to 2");
            Check.NotNull(Child(spawner, "lt_01"), "lt_01 shown (first in roster order)");
            Check.NotNull(Child(spawner, "lt_03"), "lt_03 shown (second in roster order)");
            Check.Equal(null, Child(spawner, "lt_05"), "lt_05 hidden by the cap");
            Check.Equal(null, Child(spawner, "lt_08"), "lt_08 hidden by the cap");
            Check.Equal(2, ChildCount(spawner), "two children under the anchor");

            // lift the cap -> all four ashford lieutenants appear, slots centred
            spawner.Configure(null, 1.5f, 10, "", true, 1.5f);
            Check.Equal(4, spawner.RefreshNow(), "cap lifted -> 4");
            Check.InRange(Child(spawner, "lt_01").transform.position.x, -2.25f - 1e-3f, -2.25f + 1e-3f, "slot 0 of 4 at -2.25 (spacing 1.5)");
            Check.InRange(Child(spawner, "lt_03").transform.position.x, -0.75f - 1e-3f, -0.75f + 1e-3f, "slot 1 of 4 at -0.75");
            Check.InRange(Child(spawner, "lt_05").transform.position.x, 0.75f - 1e-3f, 0.75f + 1e-3f, "slot 2 of 4 at +0.75");
            Check.InRange(Child(spawner, "lt_08").transform.position.x, 2.25f - 1e-3f, 2.25f + 1e-3f, "slot 3 of 4 at +2.25");

            // cityIdOverride = city_b -> only the city_b lieutenant (lt_06, look 5: muscle, seed 74 even -> CustomerA)
            spawner.Configure(null, 1.5f, 10, CityB, true, 1.5f);
            Check.Equal(1, spawner.RefreshNow(), "cityIdOverride city_b -> 1");
            Check.NotNull(Child(spawner, "lt_06"), "lt_06 spawned for city_b");
            Check.Equal(null, Child(spawner, "lt_01"), "ashford lieutenants despawned under the override");
            NpcCharacterPresenter p6 = Child(spawner, "lt_06").GetComponent<NpcCharacterPresenter>();
            Check.Equal("CustomerA", p6.Character.ModelKey, "lt_06 look 5 -> seed 74 even -> CustomerA");
            Check.Equal(LieutenantVisualLibrary.SeedFor(5), p6.CustomSeed, "lt_06 uses look 5");
            Check.Equal("Muscle", Child(spawner, "lt_06").GetComponent<WorldTitleTag>().Subtitle, "lt_06 subtitle = Muscle");

            // empty override -> follow State.player.currentCityId
            spawner.Configure(null, 1.5f, 10, "", true, 1.5f);
            Check.Equal(4, spawner.RefreshNow(), "back to current city ashford -> 4");
            gm.State.player.currentCityId = CityB;
            Check.Equal(1, spawner.RefreshNow(), "player now in city_b -> 1 (lt_06)");
            Check.NotNull(Child(spawner, "lt_06"), "lt_06 shown while the player is in city_b");
            Check.Equal(null, Child(spawner, "lt_01"), "ashford lieutenants hidden while the player is in city_b");
            gm.State.player.currentCityId = Ashford;
            Check.Equal(4, spawner.RefreshNow(), "player back in ashford -> 4 again");
        }

        // ---------------------------------------------------------------------------------------------
        //  5. events (OnEnable / OnWorldEvent / OnStateReplaced), throttled Update, OnDisable, OnDestroy
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Spawner_Events_ThrottledUpdate_And_DisableDestroy()
        {
            Reset();
            GameManager gm = NewGame();
            LieutenantRosterSpawner spawner = NewSpawner("Roster", new Vector3(1f, 0f, 1f), 0f, null, 1.4f, 6);
            spawner.gameObject.SetActive(true);
            Time.deltaTime = 0.5f;
            try
            {
                // OnEnable: subscribes + refreshes (EditMode/Harness never call OnEnable by themselves)
                Invoke(OnEnableMethod, spawner);
                Check.Equal(0, spawner.SpawnedCount, "OnEnable with nobody active -> 0");

                // hire event -> immediate refresh, no manual RefreshNow
                Hire(gm, "lt_01", Ashford);
                Check.Equal(1, spawner.SpawnedCount, "LieutenantHired event -> refreshed immediately");
                Check.NotNull(Child(spawner, "lt_01"), "lt_01 spawned by the hire event");

                // dismiss event -> immediate despawn
                Check.True(gm.TryDismissLieutenant("lt_01").success, "dismiss lt_01");
                Check.Equal(0, spawner.SpawnedCount, "LieutenantDismissed event -> despawned immediately");
                Check.Equal(0, ChildCount(spawner), "no children after the dismiss event");

                // throttled periodic refresh (followGameClock): a silent state edit is picked up by Update
                Hire(gm, "lt_02", Ashford);                 // event refresh -> 1
                Check.Equal(1, spawner.SpawnedCount, "lt_02 hired (event)");
                LieutenantState lt4 = gm.FindLieutenant("lt_04");
                lt4.status = LieutenantStatuses.Active;     // silent edit: no event
                lt4.cityId = Ashford;
                Check.Equal(1, spawner.SpawnedCount, "silent roster edit not yet picked up");
                Invoke(UpdateMethod, spawner);              // timer 0.5 < 1.5
                Invoke(UpdateMethod, spawner);              // timer 1.0 < 1.5
                Check.Equal(1, spawner.SpawnedCount, "Update throttled below refreshSeconds (1.5 s)");
                Invoke(UpdateMethod, spawner);              // timer 1.5 -> RefreshNow
                Check.Equal(2, spawner.SpawnedCount, "Update refreshed at refreshSeconds -> 2");

                // followGameClock = false: Update never refreshes
                spawner.Configure(null, 1.4f, 6, "", false, 1.5f);
                LieutenantState lt5 = gm.FindLieutenant("lt_05");
                lt5.status = LieutenantStatuses.Active;
                lt5.cityId = Ashford;
                Invoke(UpdateMethod, spawner);
                Invoke(UpdateMethod, spawner);
                Invoke(UpdateMethod, spawner);
                Invoke(UpdateMethod, spawner);
                Check.Equal(2, spawner.SpawnedCount, "followGameClock false -> Update does nothing");
                Check.Equal(3, spawner.RefreshNow(), "manual RefreshNow still works -> 3");
                spawner.Configure(null, 1.4f, 6, "", true, 1.5f);

                // state replaced (NewGame) -> immediate reconciliation against the fresh state (nobody active)
                gm.NewGame();
                Check.Equal(0, spawner.SpawnedCount, "OnStateReplaced -> refreshed against the new state (0 active)");
                Check.Equal(0, ChildCount(spawner), "all children despawned on state replace");

                // hire again, then OnDisable unsubscribes (events no longer refresh), manual RefreshNow still works
                Hire(gm, "lt_01", Ashford);
                Check.Equal(1, spawner.SpawnedCount, "hired after NewGame (event)");
                Invoke(OnDisableMethod, spawner);
                Check.True(gm.TryDismissLieutenant("lt_01").success, "dismiss lt_01 while disabled");
                Check.Equal(1, spawner.SpawnedCount, "disabled spawner ignores the dismiss event");
                Check.Equal(0, spawner.RefreshNow(), "manual RefreshNow still reconciles while disabled");

                // OnDestroy: unsubscribes + despawns
                Invoke(OnEnableMethod, spawner);
                Hire(gm, "lt_03", Ashford);
                Check.Equal(1, spawner.SpawnedCount, "lt_03 hired after re-enable (event)");
                Invoke(OnDestroyMethod, spawner);
                Check.Equal(0, spawner.SpawnedCount, "OnDestroy despawns everything");
                Check.Equal(0, ChildCount(spawner), "no children after OnDestroy");
                Hire(gm, "lt_04", Ashford);
                Check.Equal(0, spawner.SpawnedCount, "after OnDestroy events are ignored");
            }
            finally
            {
                Time.deltaTime = 0.016f;
            }
        }

        // ---------------------------------------------------------------------------------------------
        //  6. unknown ids, null GameManager / null state, anchor override
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Spawner_UnknownId_WarnsOnce_Skipped_NullGameManager_AndAnchorOverride()
        {
            Reset();
            GameManager gm = NewGame();
            GameObject anchorGo = new GameObject("Anchor");
            anchorGo.transform.position = new Vector3(5f, 0f, -1f);
            anchorGo.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            LieutenantRosterSpawner spawner = NewSpawner("Roster", new Vector3(99f, 0f, 99f), 45f, anchorGo.transform, 1.0f, 6);
            spawner.gameObject.SetActive(true);

            Hire(gm, "lt_01", Ashford);
            // inject an unknown id into the roster (active in ashford) + a null entry before it
            LieutenantState bogus = new LieutenantState();
            bogus.id = "lt_99";
            bogus.name = "Ghost Id";
            bogus.cityId = Ashford;
            bogus.status = LieutenantStatuses.Active;
            gm.State.player.lieutenants.Add(bogus);
            gm.State.player.lieutenants.Add(null);

            Check.Equal(1, spawner.RefreshNow(), "lt_99 unknown -> skipped, lt_01 still spawned");
            Check.NotNull(Child(spawner, "lt_01"), "lt_01 spawned");
            Check.Equal(null, Child(spawner, "lt_99"), "lt_99 not spawned");
            Check.Equal(1, CountWarnings("[LieutenantRosterSpawner] unknown lieutenant id 'lt_99'"), "one warning for the unknown id");
            // lt_01 + the unknown lt_99 are the two visible entries -> lt_01 sits at slot 0 of 2 around the anchor override
            Vector3 expectedPos = LieutenantRosterSpawner.SlotPosition(anchorGo.transform, 0, 2, 1.0f);
            Check.InRange(Child(spawner, "lt_01").transform.position.x, expectedPos.x - 1e-3f, expectedPos.x + 1e-3f, "slot placed around the anchor override (x)");
            Check.InRange(Child(spawner, "lt_01").transform.position.z, expectedPos.z - 1e-3f, expectedPos.z + 1e-3f, "slot placed around the anchor override (z)");
            Check.InRange(expectedPos.x, 4.499f, 4.501f, "anchor override at x=5 with right=+X, slot 0 of 2, spacing 1 -> 4.5");
            Check.InRange(Child(spawner, "lt_01").transform.rotation.eulerY, 0f - 0.01f, 0f + 0.01f, "child faces the anchor yaw (0), not the component yaw");

            spawner.RefreshNow();
            spawner.RefreshNow();
            Check.Equal(1, CountWarnings("[LieutenantRosterSpawner] unknown lieutenant id 'lt_99'"), "unknown id warned only once");

            // no GameManager (Instance null): zero visible, existing children despawned, no throw
            InstanceProperty.SetValue(null, null);
            Check.Equal(0, spawner.RefreshNow(), "no GameManager -> 0");
            Check.Equal(0, ChildCount(spawner), "children despawned when the game is gone");

            // GameManager without a state (NewGame not called yet): zero
            GameManager empty = new GameManager(new BalanceConfig(), new WorldCatalog());
            InstanceProperty.SetValue(null, empty);
            Check.Equal(0, spawner.RefreshNow(), "GameManager without State -> 0");
            Check.Equal(0, spawner.SpawnedCount, "SpawnedCount 0 without state");

            // back to a real game: spawns again
            InstanceProperty.SetValue(null, gm);
            Check.Equal(1, spawner.RefreshNow(), "real state again -> 1");
            Check.NotNull(Child(spawner, "lt_01"), "lt_01 respawned");

            InstanceProperty.SetValue(null, null);
            GameEvents.Reset();
        }
    }
}
