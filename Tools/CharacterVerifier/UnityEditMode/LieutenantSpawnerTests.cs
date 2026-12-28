#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Underlord.Core;
using Underlord.Gameplay;
using Underlord.Gameplay.Characters;
using Underlord.Gameplay.Characters.Nameplates;
using Underlord.Gameplay.WorldUI;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Leap 2 / L6 "lieutenants in the world" — EditMode checks for LieutenantRosterSpawner driven by the
    /// REAL Core flow (Slice.NewGame() -> GameManager.TryHireLieutenant / TryDismissLieutenant) and the
    /// real Resources (Resources/Characters/lieutenants.json + the imported CustomerA / CustomerB models).
    ///
    /// EditMode rules: AddComponent / SetActive do NOT run Awake, OnEnable or Update outside play mode, so
    /// the tests call the spawner's public RefreshNow() and (for the event/hook checks) the private
    /// OnEnable / OnDisable / OnDestroy hooks via reflection; the spawner itself builds each lieutenant
    /// body through NpcCharacterPresenter.EnsureCharacter() (the public call Awake makes in play mode).
    ///
    /// CANONICAL COPY: Assets/_Project/Tests/EditMode/LieutenantSpawnerTests.cs; byte-identical mirror at
    /// Tools/CharacterVerifier/UnityEditMode/LieutenantSpawnerTests.cs (keep in sync with `cmp`).
    /// The whole file is wrapped in #if UNITY_EDITOR so Tools/CoreVerifier (no UnityEngine, no UNITY_EDITOR)
    /// compiles it to nothing and stays green without a csproj exclude.
    /// Nothing here modifies assets: created roots are destroyed in TearDown.
    /// </summary>
    [TestFixture]
    public class LieutenantSpawnerTests
    {
        private static readonly MethodInfo OnEnableMethod = typeof(LieutenantRosterSpawner).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo OnDisableMethod = typeof(LieutenantRosterSpawner).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo OnDestroyMethod = typeof(LieutenantRosterSpawner).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo UpdateMethod = typeof(LieutenantRosterSpawner).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly PropertyInfo InstanceProperty = typeof(GameManager).GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);

        private readonly List<GameObject> _spawnedRoots = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            GameEvents.Reset();
            InstanceProperty.SetValue(null, null);
            LieutenantVisualLibrary.ResetCache();
            _spawnedRoots.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _spawnedRoots.Count - 1; i >= 0; i--)
            {
                if (_spawnedRoots[i] != null) UnityEngine.Object.DestroyImmediate(_spawnedRoots[i]);
            }
            _spawnedRoots.Clear();
            GameEvents.Reset();
            InstanceProperty.SetValue(null, null);
            LieutenantVisualLibrary.ResetCache();
        }

        // ---------------------------------------------------------------------------------------------
        //  helpers
        // ---------------------------------------------------------------------------------------------

        private static void SetInstance(GameManager gm)
        {
            InstanceProperty.SetValue(null, gm);
        }

        private static void Hire(GameManager gm, string id, string cityId)
        {
            CoreResult r = gm.TryHireLieutenant(id, cityId);
            Assert.IsTrue(r.success, "hire " + id + " in " + cityId + " (" + r.error + ")");
        }

        private LieutenantRosterSpawner NewSpawner(string name, Vector3 position, float yawDeg, Transform anchor = null, float spacing = 1.4f, int maxVisible = 6, string cityOverride = "", bool followGameClock = true, float refreshSeconds = 1.5f)
        {
            GameObject go = new GameObject(name);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            _spawnedRoots.Add(go);
            go.SetActive(false);
            LieutenantRosterSpawner spawner = go.AddComponent<LieutenantRosterSpawner>();
            spawner.Configure(anchor, spacing, maxVisible, cityOverride, followGameClock, refreshSeconds);
            go.SetActive(true);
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

        private static string Join(IReadOnlyList<int> values)
        {
            if (values == null || values.Count == 0) return "";
            string s = "";
            for (int i = 0; i < values.Count; i++) s += (i == 0 ? "" : ",") + values[i];
            return s;
        }

        // ---------------------------------------------------------------------------------------------
        //  1. pure helper against the real roster
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void Spawner_VisibleRosterIndices_PureSelection_OnRealRoster()
        {
            GameManager gm = Slice.NewGame();
            Assert.AreEqual(26, gm.State.player.lieutenants.Count, "real roster: 26 lieutenants (lt_01..lt_26)");
            Assert.AreEqual("", Join(LieutenantRosterSpawner.VisibleRosterIndices(gm.State, Slice.Ashford, 6)), "fresh game: nobody active");

            Hire(gm, "lt_01", Slice.Ashford);
            Hire(gm, "lt_05", Slice.Ashford);
            Hire(gm, "lt_03", Slice.CityB);
            Hire(gm, "lt_10", Slice.Ashford);
            Assert.AreEqual("0,4,9", Join(LieutenantRosterSpawner.VisibleRosterIndices(gm.State, Slice.Ashford, 6)), "ashford actives in roster order");
            Assert.AreEqual("0,4", Join(LieutenantRosterSpawner.VisibleRosterIndices(gm.State, Slice.Ashford, 2)), "maxVisible caps the list");
            Assert.AreEqual("0", Join(LieutenantRosterSpawner.VisibleRosterIndices(gm.State, Slice.Ashford, 1)), "maxVisible 1");
            Assert.AreEqual("2", Join(LieutenantRosterSpawner.VisibleRosterIndices(gm.State, Slice.CityB, 6)), "city_b -> lt_03 (index 2)");
            Assert.AreEqual("", Join(LieutenantRosterSpawner.VisibleRosterIndices(gm.State, "nowhere", 6)), "unknown city -> empty");
            Assert.AreEqual("", Join(LieutenantRosterSpawner.VisibleRosterIndices(gm.State, "", 6)), "empty/null city -> empty");
            Assert.AreEqual("", Join(LieutenantRosterSpawner.VisibleRosterIndices(gm.State, Slice.Ashford, 0)), "maxVisible 0 -> empty");
            Assert.AreEqual("", Join(LieutenantRosterSpawner.VisibleRosterIndices(null, Slice.Ashford, 6)), "null state -> empty");

            // non-active statuses never show: quit / betrayed / unassigned
            gm.State.player.lieutenants[9].status = LieutenantStatuses.Quit;
            gm.State.player.lieutenants[9].cityId = "";
            gm.FindLieutenant("lt_05").status = LieutenantStatuses.Betrayed;
            gm.FindLieutenant("lt_05").cityId = "";
            Assert.AreEqual("0", Join(LieutenantRosterSpawner.VisibleRosterIndices(gm.State, Slice.Ashford, 6)), "only active lieutenants are visible");
            Assert.AreEqual(26, gm.State.player.lieutenants.Count, "selection never mutates the roster");
        }

        // ---------------------------------------------------------------------------------------------
        //  2. RefreshNow: spawn real lieutenant characters on the real models
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void Spawner_RefreshNow_SpawnsRealLieutenants_AtAnchorSlots_AndReusesThem()
        {
            GameManager gm = Slice.NewGame();
            Vector3 pos = new Vector3(2f, 0f, 3f);
            LieutenantRosterSpawner spawner = NewSpawner("LieutenantRoster", pos, 90f, null, 1.4f, 6);
            Transform root = spawner.transform;

            Assert.AreEqual(0, spawner.RefreshNow(), "no active lieutenants -> 0");
            Assert.AreEqual(0, spawner.SpawnedCount, "SpawnedCount 0");
            Assert.AreEqual(0, ChildCount(spawner), "no children");
            Assert.AreSame(root, spawner.Anchor, "anchor defaults to the own transform");

            Hire(gm, "lt_01", Slice.Ashford);   // look 0: bookkeeper, seed 163 (odd) -> CustomerB, 1.62 m
            Hire(gm, "lt_05", Slice.Ashford);   // look 4: driver, seed 129 (odd) -> CustomerB, 1.76 m
            Hire(gm, "lt_03", Slice.CityB);     // other city -> never shown here
            Assert.AreEqual(2, spawner.RefreshNow(), "RefreshNow returns the 2 visible ashford lieutenants");
            Assert.AreEqual(2, spawner.SpawnedCount, "SpawnedCount 2");
            Assert.AreEqual(2, ChildCount(spawner), "two spawned children");

            GameObject child1 = Child(spawner, "lt_01");
            GameObject child5 = Child(spawner, "lt_05");
            Assert.IsNotNull(child1, "child Lieutenant_lt_01");
            Assert.IsNotNull(child5, "child Lieutenant_lt_05");
            Assert.IsNull(Child(spawner, "lt_03"), "city_b lieutenant not spawned in ashford");
            Assert.AreSame(root, child1.transform.parent, "child parented to the anchor");

            // slots: ±0.7 m along anchor.right (anchor yaw 90 deg -> right = -Z)
            Vector3 right = root.right;
            Assert.That(right.x, Is.EqualTo(0f).Within(1e-4f), "anchor.right x (yaw 90)");
            Assert.That(right.z, Is.EqualTo(-1f).Within(1e-4f), "anchor.right z (yaw 90)");
            Assert.That((child1.transform.position - pos).x, Is.EqualTo(right.x * -0.7f).Within(1e-3f), "child1 slot x (-0.7 along right)");
            Assert.That((child1.transform.position - pos).z, Is.EqualTo(right.z * -0.7f).Within(1e-3f), "child1 slot z");
            Assert.That((child5.transform.position - pos).x, Is.EqualTo(right.x * 0.7f).Within(1e-3f), "child5 slot x (+0.7 along right)");
            Assert.That((child5.transform.position - pos).z, Is.EqualTo(right.z * 0.7f).Within(1e-3f), "child5 slot z");
            Assert.That(child1.transform.position.y, Is.EqualTo(pos.y).Within(1e-4f), "slot keeps the anchor height");
            Assert.That(Quaternion.Angle(child1.transform.rotation, Quaternion.Euler(0f, 90f, 0f)), Is.LessThan(0.01f), "child1 faces the anchor yaw");
            Assert.That(Quaternion.Angle(child5.transform.rotation, Quaternion.Euler(0f, 90f, 0f)), Is.LessThan(0.01f), "child5 faces the anchor yaw");

            // presenter + character: look applied through LieutenantVisualLibrary, built by the spawner (EditMode: no Awake)
            NpcCharacterPresenter p1 = child1.GetComponent<NpcCharacterPresenter>();
            Assert.IsNotNull(p1, "NpcCharacterPresenter on the child");
            Assert.IsTrue(p1.UseCustomRecipe, "custom-recipe mode on");
            Assert.AreEqual(CharacterArchetype.Customer, p1.CustomArchetype, "civilian Customer archetype");
            Assert.AreEqual(163, p1.CustomSeed, "lt_01 = look 0 (seed 163)");
            Assert.That(p1.CustomHeight, Is.EqualTo(1.62f).Within(1e-4f), "look 0 height 1.62");
            LieutenantState lt1 = gm.FindLieutenant("lt_01");
            Assert.IsFalse(string.IsNullOrEmpty(lt1.name), "Core roster has a real name for lt_01 (real names win)");
            Assert.AreEqual(lt1.name, p1.CustomDisplayName, "presenter display name = the lieutenant's real roster name");

            ProceduralCharacter pc1 = p1.Character;
            Assert.IsNotNull(pc1, "character built by the spawner in EditMode (EnsureCharacter, no Awake needed)");
            Assert.AreEqual(lt1.name, pc1.DisplayName, "character DisplayName = roster name");
            Assert.AreEqual("Character_Customer_" + lt1.name, pc1.gameObject.name, "body root name uses the roster name");
            Assert.IsTrue(pc1.UsesModel, "model path (Resources/Characters/CustomerB)");
            Assert.AreEqual("CustomerB", pc1.ModelKey, "lt_01 look 0 -> seed 163 odd -> CustomerB");
            Assert.AreEqual(6, pc1.Renderers.Length, "6 renderers (body + head + LegL + LegR + ArmL + ArmR)");
            CharacterWalkAnimator walk1 = pc1.gameObject.GetComponent<CharacterWalkAnimator>();
            Assert.IsNotNull(walk1, "4-limb CharacterWalkAnimator on the spawned lieutenant");
            Assert.AreEqual(4, walk1.LimbCount, "4 limbs");
            Assert.That(pc1.Height, Is.EqualTo(1.62f).Within(1e-3f), "lieutenant height 1.62 m (look 0)");
            Assert.IsNull(child1.GetComponent<Collider>(), "the spawned child root (what gameplay code finds) has no collider / interactable");
            CapsuleCollider bodyCollider = pc1.gameObject.GetComponent<CapsuleCollider>();
            Assert.IsNotNull(bodyCollider, "the body keeps the default CapsuleCollider from CharacterAssembler.Spawn (like every presenter NPC)");
            Assert.That(bodyCollider.height, Is.EqualTo(1.62f).Within(1e-3f), "body capsule height = lieutenant height 1.62");
            // decorative: the child root carries only the presenter + WorldTitleTag (no DialogueRunner / interactable)
            Assert.IsNull(child1.GetComponent<CharacterNameplate>(), "the nameplate lives on the spawned body, not on the presenter child root");
            CharacterNameplate[] plates = pc1.gameObject.GetComponentsInChildren<CharacterNameplate>(true);
            Assert.AreEqual(1, plates.Length, "one nameplate on the lieutenant");
            Assert.AreEqual(lt1.name, plates[0].DisplayText, "nameplate shows the real roster name");
            WorldTitleTag tag1 = child1.GetComponent<WorldTitleTag>();
            Assert.IsNotNull(tag1, "WorldTitleTag on the child (unified-label metadata)");
            Assert.AreEqual(lt1.name, tag1.Title, "tag title = roster name");
            Assert.AreEqual("Bookkeeper", tag1.Subtitle, "tag subtitle = archetype label");

            NpcCharacterPresenter p5 = child5.GetComponent<NpcCharacterPresenter>();
            Assert.IsNotNull(p5.Character, "lt_05 character built");
            Assert.AreEqual("Driver", child5.GetComponent<WorldTitleTag>().Subtitle, "lt_05 subtitle = Driver");
            Assert.AreEqual(129, p5.CustomSeed, "lt_05 uses look 4 (seed 129)");
            Assert.AreEqual(gm.FindLieutenant("lt_05").name, p5.Character.DisplayName, "lt_05 real name");
            Assert.AreEqual("CustomerB", p5.Character.ModelKey, "lt_05 look 4 -> seed 129 odd -> CustomerB");
            Assert.That(p5.Character.Height, Is.EqualTo(1.76f).Within(1e-3f), "lt_05 height 1.76 m (look 4)");

            // idempotent refresh: same children reused, same character (not rebuilt), still 2
            Assert.AreEqual(2, spawner.RefreshNow(), "second RefreshNow -> still 2");
            Assert.AreSame(child1, Child(spawner, "lt_01"), "lt_01 child reused (same GameObject)");
            Assert.AreSame(child5, Child(spawner, "lt_05"), "lt_05 child reused");
            Assert.AreSame(pc1, child1.GetComponent<NpcCharacterPresenter>().Character, "lt_01 character reused (not rebuilt)");
            Assert.AreEqual(2, ChildCount(spawner), "still 2 children");
            Assert.IsFalse(pc1.IsPlayer, "a lieutenant is not the player");
        }

        // ---------------------------------------------------------------------------------------------
        //  3. despawn on dismiss / betray / quit / move, cap, city override, current city
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void Spawner_Despawns_OnDismiss_Move_Betray_Quit_And_FollowsCityAndCap()
        {
            GameManager gm = Slice.NewGame();
            LieutenantRosterSpawner spawner = NewSpawner("Roster", Vector3.zero, 0f, null, 2f, 6);

            Hire(gm, "lt_01", Slice.Ashford);   // index 0
            Hire(gm, "lt_04", Slice.Ashford);   // index 3
            Hire(gm, "lt_07", Slice.Ashford);   // index 6
            Hire(gm, "lt_06", Slice.CityB);     // index 5 (city_b)
            Assert.AreEqual(3, spawner.RefreshNow(), "3 active in ashford (city_b one not shown)");
            GameObject c1 = Child(spawner, "lt_01");
            GameObject c4 = Child(spawner, "lt_04");
            GameObject c7 = Child(spawner, "lt_07");
            Assert.IsNotNull(c1, "lt_01 spawned");
            Assert.IsNotNull(c4, "lt_04 spawned");
            Assert.IsNotNull(c7, "lt_07 spawned");
            // anchor yaw 0 -> right = +X; 3 slots at -2, 0, +2
            Assert.That(c1.transform.position.x, Is.EqualTo(-2f).Within(1e-3f), "slot 0 at -2");
            Assert.That(c4.transform.position.x, Is.EqualTo(0f).Within(1e-3f), "slot 1 at 0");
            Assert.That(c7.transform.position.x, Is.EqualTo(2f).Within(1e-3f), "slot 2 at +2");

            // dismiss lt_04 -> 2 left, re-centred, the survivors are the same instances
            Assert.IsTrue(gm.TryDismissLieutenant("lt_04").success, "dismiss lt_04");
            Assert.AreEqual(2, spawner.RefreshNow(), "2 after dismissing lt_04");
            Assert.IsNull(Child(spawner, "lt_04"), "lt_04 child despawned");
            Assert.AreSame(c1, Child(spawner, "lt_01"), "lt_01 instance reused after dismiss");
            Assert.AreSame(c7, Child(spawner, "lt_07"), "lt_07 instance reused after dismiss");
            Assert.That(c1.transform.position.x, Is.EqualTo(-1f).Within(1e-3f), "lt_01 re-centred at -1");
            Assert.That(c7.transform.position.x, Is.EqualTo(1f).Within(1e-3f), "lt_07 re-centred at +1");

            // betrayed (what the daily rollover sets) -> despawn
            LieutenantState lt7 = gm.FindLieutenant("lt_07");
            lt7.status = LieutenantStatuses.Betrayed;
            lt7.cityId = "";
            Assert.AreEqual(1, spawner.RefreshNow(), "1 after lt_07 betrayed");
            Assert.IsNull(Child(spawner, "lt_07"), "betrayed lt_07 despawned");
            Assert.That(c1.transform.position.x, Is.EqualTo(0f).Within(1e-3f), "lt_01 centred alone");

            // quit -> despawn; moved city (dismiss + hire elsewhere) -> despawn from this city
            Hire(gm, "lt_02", Slice.Ashford);
            Assert.AreEqual(2, spawner.RefreshNow(), "2 after hiring lt_02");
            Assert.That(Child(spawner, "lt_02").transform.position.x, Is.EqualTo(1f).Within(1e-3f), "lt_02 at +1");
            gm.FindLieutenant("lt_02").status = LieutenantStatuses.Quit;
            gm.FindLieutenant("lt_02").cityId = "";
            Assert.AreEqual(1, spawner.RefreshNow(), "1 after lt_02 quit");
            Assert.IsNull(Child(spawner, "lt_02"), "quit lt_02 despawned");

            Assert.IsTrue(gm.TryDismissLieutenant("lt_01").success, "dismiss lt_01 to move it");
            Hire(gm, "lt_01", Slice.CityB);
            Assert.AreEqual(0, spawner.RefreshNow(), "0 after lt_01 moved to city_b");
            Assert.AreEqual(0, spawner.SpawnedCount, "SpawnedCount 0");
            Assert.AreEqual(0, ChildCount(spawner), "no children left");

            // city override -> city_b's lieutenant (lt_06, look 5: muscle, seed 74 even -> CustomerA)
            spawner.Configure(null, 1.4f, 6, Slice.CityB, true, 1.5f);
            Assert.AreEqual(2, spawner.RefreshNow(), "cityIdOverride city_b -> lt_01 (moved here) + lt_06");
            Assert.IsNotNull(Child(spawner, "lt_06"), "lt_06 spawned for city_b");
            Assert.IsNotNull(Child(spawner, "lt_01"), "lt_01 spawned for city_b (moved there)");
            NpcCharacterPresenter p6 = Child(spawner, "lt_06").GetComponent<NpcCharacterPresenter>();
            Assert.IsNotNull(p6.Character, "lt_06 character built");
            Assert.AreEqual("CustomerA", p6.Character.ModelKey, "lt_06 look 5 -> seed 74 even -> CustomerA");
            Assert.AreEqual(74, p6.CustomSeed, "lt_06 look 5 seed 74");
            Assert.AreEqual("Muscle", Child(spawner, "lt_06").GetComponent<WorldTitleTag>().Subtitle, "lt_06 subtitle = Muscle");
            Assert.That(p6.Character.Height, Is.EqualTo(1.90f).Within(1e-3f), "lt_06 height 1.90 m (look 5)");

            // empty override -> follow State.player.currentCityId
            spawner.Configure(null, 1.4f, 6, "", true, 1.5f);
            Assert.AreEqual(0, spawner.RefreshNow(), "back to current city ashford -> 0 active there now");
            gm.State.player.currentCityId = Slice.CityB;
            Assert.AreEqual(2, spawner.RefreshNow(), "player now in city_b -> 2 (lt_01, lt_06)");
            Assert.IsNotNull(Child(spawner, "lt_06"), "city_b lieutenant shown while the player is in city_b");
            gm.State.player.currentCityId = Slice.Ashford;
            Assert.AreEqual(0, spawner.RefreshNow(), "player back in ashford -> 0");

            // maxVisible cap: hire 3 in ashford, cap 2 -> first 2 in roster order
            Hire(gm, "lt_05", Slice.Ashford);  // index 4
            Hire(gm, "lt_08", Slice.Ashford);  // index 7
            Hire(gm, "lt_11", Slice.Ashford);  // index 10
            spawner.Configure(null, 1.4f, 2, "", true, 1.5f);
            Assert.AreEqual(2, spawner.RefreshNow(), "maxVisible 2 caps 3 active lieutenants to 2");
            Assert.IsNotNull(Child(spawner, "lt_05"), "lt_05 shown (first in roster order)");
            Assert.IsNotNull(Child(spawner, "lt_08"), "lt_08 shown (second)");
            Assert.IsNull(Child(spawner, "lt_11"), "lt_11 hidden by the cap");
            Assert.That(Child(spawner, "lt_05").transform.position.x, Is.EqualTo(-0.7f).Within(1e-3f), "2 visible slots at ±0.7 (spacing 1.4)");
            Assert.That(Child(spawner, "lt_08").transform.position.x, Is.EqualTo(0.7f).Within(1e-3f), "slot 1 at +0.7");
        }

        // ---------------------------------------------------------------------------------------------
        //  4. event hooks (OnEnable / OnWorldEvent / OnStateReplaced / OnDisable / OnDestroy) + Update
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void Spawner_Events_StateReplaced_DisableDestroy_AndThrottleHook()
        {
            GameManager gm = Slice.NewGame();
            LieutenantRosterSpawner spawner = NewSpawner("Roster", new Vector3(1f, 0f, 1f), 0f, null, 1.4f, 6);

            // OnEnable: subscribes + refreshes (EditMode never calls OnEnable by itself)
            Invoke(OnEnableMethod, spawner);
            Assert.AreEqual(0, spawner.SpawnedCount, "OnEnable with nobody active -> 0");

            // hire / dismiss events refresh immediately (raised synchronously by GameManager.TryHire/TryDismiss)
            Hire(gm, "lt_01", Slice.Ashford);
            Assert.AreEqual(1, spawner.SpawnedCount, "LieutenantHired event -> refreshed immediately");
            Assert.IsNotNull(Child(spawner, "lt_01"), "lt_01 spawned by the hire event");
            Assert.IsTrue(gm.TryDismissLieutenant("lt_01").success, "dismiss lt_01");
            Assert.AreEqual(0, spawner.SpawnedCount, "LieutenantDismissed event -> despawned immediately");
            Assert.AreEqual(0, ChildCount(spawner), "no children after the dismiss event");

            // silent roster edit (no event) is picked up by the next periodic Update in play mode; in EditMode
            // Time.deltaTime is 0, so Update() does not advance the timer and RefreshNow() does the refresh
            Hire(gm, "lt_02", Slice.Ashford);           // event -> 1
            Assert.AreEqual(1, spawner.SpawnedCount, "lt_02 hired (event)");
            LieutenantState lt4 = gm.FindLieutenant("lt_04");
            lt4.status = LieutenantStatuses.Active;     // silent edit
            lt4.cityId = Slice.Ashford;
            Invoke(UpdateMethod, spawner);              // deltaTime 0 in EditMode -> no refresh
            Assert.AreEqual(1, spawner.SpawnedCount, "Update in EditMode (deltaTime 0) does not refresh");
            Assert.AreEqual(2, spawner.RefreshNow(), "manual RefreshNow picks the silent edit up -> 2");

            // state replaced (NewGame) -> OnStateReplaced -> immediate reconciliation against the new state (nobody active)
            gm.NewGame();
            Assert.AreEqual(0, spawner.SpawnedCount, "OnStateReplaced -> refreshed against the new state (0 active)");
            Assert.AreEqual(0, ChildCount(spawner), "all children despawned on state replace");

            // OnDisable unsubscribes: events no longer refresh; manual RefreshNow still works
            Hire(gm, "lt_01", Slice.Ashford);
            Assert.AreEqual(1, spawner.SpawnedCount, "hired after NewGame (event)");
            Invoke(OnDisableMethod, spawner);
            Assert.IsTrue(gm.TryDismissLieutenant("lt_01").success, "dismiss lt_01 while disabled");
            Assert.AreEqual(1, spawner.SpawnedCount, "disabled spawner ignores the dismiss event");
            Assert.AreEqual(0, spawner.RefreshNow(), "manual RefreshNow still reconciles while disabled");

            // OnDestroy: unsubscribes + despawns everything
            Invoke(OnEnableMethod, spawner);
            Hire(gm, "lt_03", Slice.Ashford);
            Assert.AreEqual(1, spawner.SpawnedCount, "lt_03 hired after re-enable (event)");
            Assert.IsNotNull(Child(spawner, "lt_03"), "lt_03 spawned");
            Invoke(OnDestroyMethod, spawner);
            Assert.AreEqual(0, spawner.SpawnedCount, "OnDestroy despawns everything");
            Assert.AreEqual(0, ChildCount(spawner), "no children after OnDestroy");
            Hire(gm, "lt_04", Slice.Ashford);
            Assert.AreEqual(0, spawner.SpawnedCount, "after OnDestroy the hire event is ignored");
        }

        // ---------------------------------------------------------------------------------------------
        //  5. unknown ids, missing GameManager / state, anchor override
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void Spawner_UnknownId_Warns_Skipped_NullGameManager_AndAnchorOverride()
        {
            GameManager gm = Slice.NewGame();
            GameObject anchorGo = new GameObject("Anchor");
            anchorGo.transform.position = new Vector3(5f, 0f, -1f);
            _spawnedRoots.Add(anchorGo);
            LieutenantRosterSpawner spawner = NewSpawner("Roster", new Vector3(99f, 0f, 99f), 45f, anchorGo.transform, 1.0f, 6);

            Hire(gm, "lt_01", Slice.Ashford);
            LieutenantState bogus = new LieutenantState();
            bogus.id = "lt_99";
            bogus.name = "Ghost Id";
            bogus.cityId = Slice.Ashford;
            bogus.status = LieutenantStatuses.Active;
            gm.State.player.lieutenants.Add(bogus);
            gm.State.player.lieutenants.Add(null);

            LogAssert.Expect(LogType.Warning, new Regex("\\[LieutenantRosterSpawner\\] unknown lieutenant id 'lt_99'"));
            Assert.AreEqual(1, spawner.RefreshNow(), "unknown lt_99 skipped, lt_01 still spawned");
            Assert.IsNotNull(Child(spawner, "lt_01"), "lt_01 spawned");
            Assert.IsNull(Child(spawner, "lt_99"), "unknown id not spawned");

            // placed around the anchor override (not the component's own transform); lt_01 + lt_99 are the
            // two visible entries -> lt_01 sits at slot 0 of 2: anchor.position + anchor.right * (-0.5 * spacing)
            Vector3 expected = anchorGo.transform.position + anchorGo.transform.right * -0.5f;
            Assert.That(Child(spawner, "lt_01").transform.position.x, Is.EqualTo(expected.x).Within(1e-3f), "slot around the anchor override (x)");
            Assert.That(Child(spawner, "lt_01").transform.position.z, Is.EqualTo(expected.z).Within(1e-3f), "slot around the anchor override (z)");
            Assert.That(expected.x, Is.EqualTo(4.5f).Within(1e-3f), "anchor at x=5, right +X, slot 0 of 2, spacing 1 -> 4.5");
            Assert.That(Quaternion.Angle(Child(spawner, "lt_01").transform.rotation, Quaternion.identity), Is.LessThan(0.01f), "child faces the anchor yaw (0), not the component yaw (45)");
            Assert.AreSame(anchorGo.transform, Child(spawner, "lt_01").transform.parent, "child parented to the anchor override");

            // no GameManager: zero visible, existing children despawned, no throw
            SetInstance(null);
            Assert.AreEqual(0, spawner.RefreshNow(), "no GameManager -> 0");
            Assert.AreEqual(0, ChildCount(spawner), "children despawned when the game is gone");

            // GameManager without a state (NewGame not called yet): zero
            GameManager noState = new GameManager(Slice.NewConfig(), Slice.BuildCatalog());
            Assert.IsNull(noState.State, "GameManager without NewGame has no state");
            Assert.AreEqual(0, spawner.RefreshNow(), "GameManager without State -> 0");
            Assert.AreEqual(0, spawner.SpawnedCount, "SpawnedCount 0 without state");

            // back to the real game: the lieutenant spawns again
            SetInstance(gm);
            Assert.AreEqual(1, spawner.RefreshNow(), "real state again -> 1");
            Assert.IsNotNull(Child(spawner, "lt_01"), "lt_01 respawned");

            // no active lieutenants anywhere -> 0 and every child despawned
            Assert.IsTrue(gm.TryDismissLieutenant("lt_01").success, "dismiss lt_01");
            Assert.AreEqual(0, spawner.RefreshNow(), "nobody active -> 0");
            Assert.AreEqual(0, ChildCount(spawner), "no children");
        }
    }
}
#endif
