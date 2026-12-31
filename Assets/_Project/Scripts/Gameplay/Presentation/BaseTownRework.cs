using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// ASHFORD BASE-TOWN REWORK (runtime, City_Ashford only).
    ///
    /// The old authored 120x60 "one straight Main Street" block is DISSOLVED: its street-layer world (old ground,
    /// boundaries, old road dressing, old street lamps/props/houses) is switched off here and GrandTownBuilder /
    /// GrandTownPlan build the new regular town grid across the whole area (Main St, South Street, North Street,
    /// Founders Avenue, Center Street, East Avenue, ... — v5 compact layout, docs/team/ashford-compact-v5-lod-nav.md
    /// section A: Main St 7 m, core grid 6 m, boulevards 7.5 m, outer 6.5 m, 1.5 m sidewalks). The authored landmark
    /// clusters are relocated as rigid groups (translation only, no rotation — every interior prop, collider,
    /// interactable, anchor, light and probe keeps its relative place) so the gameplay buildings sit naturally on
    /// Main Street:
    ///
    ///   row_a    (Rusty Spur + alley still + Hardware + diner gap)      dx -25   dz +3.0   old 6..62, 2..22    -> -19..37, 5.0..25.0   (fronts Main St south sidewalk back edge z=25.0)
    ///   carwash  (Car Wash facade)                                      dx  -7   dz +3.0   old 62..90, 8..22   -> 55..83, 11.0..25.0   (fronts Main St south sidewalk back edge z=25.0)
    ///   kiosks   (vape / chop / kitchen / press / warehouse strip)      dx  -7   dz +3.0   old 91..115, 15..21.4 -> 84..108, 18.0..24.4 (fronts Main St south sidewalk)
    ///   motel    (motel rooms + court + walkway + Grow room cluster)   dx -23   dz -3.0   old 4..52, 38..57.6 -> -19..29, 35.0..54.6 (court fronts Main St north sidewalk back edge z=35.0)
    ///   shroom   (Shroom Cellar — runtime group, moved by BusinessInteriorsDressing) dx -4.4 dz +34.3  old 32.4..37.6, 50.2..55.4 -> 28..33.2, 84.5..89.7 (fronts North St north sidewalk back edge z=84.5)
    /// v5 compact layout (docs/team/ashford-compact-v5-lod-nav.md): Main St asphalt z 26.5..33.5, 1.5 m sidewalks (25.0..26.5 / 33.5..35.0).
    ///
    /// Runs from RuntimeInitializeOnLoadMethod(AfterSceneLoad) immediately (before any Start of the scene's
    /// MonoBehaviours). Never writes WorldState, takes no input, never touches Time.timeScale. Idempotent per
    /// scene load; safe when an object is missing (logs one summary line instead of throwing).
    /// </summary>
    [DefaultExecutionOrder(-2000)]
    public sealed class BaseTownRework : MonoBehaviour
    {
        public const string RootName = "BaseTownRework";

        // Cluster deltas (shared with the runtime builders that create their groups procedurally).
        public const float MotelDx = -23f, MotelDz = -3.0f;
        public const float RowADx = -25f, RowADz = 3.0f;
        public const float CarWashDx = -7f, CarWashDz = 3.0f;
        public const float KiosksDx = -7f, KiosksDz = 3.0f;
        public const float ShroomDx = -4.4f, ShroomDz = 34.3f;

        public static Vector3 Offset(float dx, float dz) { return new Vector3(dx, 0f, dz); }

        public static BaseTownRework Instance { get; private set; }
        /// <summary>True while the rework has been applied to the active Ashford scene.</summary>
        public static bool Applied { get { return Instance != null && Instance._applied; } }

        public int MovedGroups { get; private set; }
        public int MovedObjects { get; private set; }
        public int HiddenGroups { get; private set; }
        public int Missing { get; private set; }

        private bool _applied;
        private readonly List<string> _missingNames = new List<string>();

        // ------------------------------------------------------------------ bootstrap

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureInActiveScene();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { EnsureInActiveScene(); }

        private static void EnsureInActiveScene()
        {
            string name = SceneManager.GetActiveScene().name ?? "";
            if (name.IndexOf("Ashford", StringComparison.OrdinalIgnoreCase) < 0) return;
            if (Instance != null) { if (!Instance._applied) Instance.Apply(); return; }
            GameObject go = new GameObject(RootName);
            go.AddComponent<BaseTownRework>().Apply();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------------ apply

        /// <summary>Applies the base-town rework once (idempotent).</summary>
        public void Apply()
        {
            if (_applied) return;
            _applied = true;
            MovedGroups = 0; MovedObjects = 0; HiddenGroups = 0; Missing = 0;
            _missingNames.Clear();

            HideOldStreetWorld();
            MoveClusterGroups();
            MoveChildLights();
            MoveNamedObjects();
            TrimClusterFloorAprons();

            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "[BaseTownRework] applied: {0} groups moved, {1} objects moved, {2} old-world groups hidden, {3} missing",
                MovedGroups, MovedObjects, HiddenGroups, Missing)
                + (Missing > 0 ? " (" + string.Join(",", _missingNames.ToArray()) + ")" : ""));
        }

        // ------------------------------------------------------------------ hide list

        private static readonly string[] HidePaths =
        {
            // old street-layer geometry (ground, boundary walls, street props)
            "Ashford_Geometry/Ground",
            "Ashford_Geometry/Boundary",
            "Ashford_Geometry/Zone_Dressing",
            // old street dressing
            "City_Dressing/CD_Sidewalk_South",
            "City_Dressing/CD_Road",
            "City_Dressing/CD_PowerLine",
            "City_Dressing/CD_North_Lot",
            "City_Dressing/CD_East_Lot",
            // old street signage
            "Signage/Billboard_Green",
            "Signage/Billboard_Heartland",
            "Signage/Sign_Lane_Residential_Post",
            // old street-level hero dressing
            "Visual_HeroUpgrades/Street_Decals",
            "Visual_HeroUpgrades/Perimeter_Trees",
            "Visual_HeroUpgrades/Highway_PowerPoles",
            "Visual_HeroUpgrades/Hero_GooseneckLamps",
            "Visual_HeroUpgrades/Hero_StreetAmenities",
            "Visual_HeroUpgrades/Hero_OakBarrels",
            // ALL old houses of the dissolved lanes: the root holds the two lane groups AND twelve house
            // prefab instances (House_17, House_54, ...) whose colliders sat inside the relocated Motel /
            // Hardware footprints (the old House_17 trapped the player spawn). The plan fills the blocks now.
            "House_District",
            // old puddles + street lamp sockets
            "Wet_Puddles",
            "Ashford_Lighting/StreetLamps",
            // old 120x60 horizon skirt (Env_Ashford_HorizonTerrain.obj: flat dust plains + fake 840 m road strip
            // at z 24..36 + mesas/plains hills up to 57 m + floating silos at z 125..154): sized for the dissolved
            // block, it buried the new grass ground in brown dirt, z-fought the real Main St asphalt and poked
            // 54 mesa + 70 plains vertices through plan buildings/streets of the 640x460 Grand Town (v5).
            "Visual_HeroUpgrades/Ashford_HorizonTerrain"
        };

        private void HideOldStreetWorld()
        {
            for (int i = 0; i < HidePaths.Length; i++) Hide(HidePaths[i]);
            // Lighting_Dusk: old street lamp lights (Lamp_Street_*) are hidden; interior / sign lights move below.
            Transform dusk = FindPath("Lighting_Dusk");
            if (dusk != null)
            {
                for (int i = 0; i < dusk.childCount; i++)
                {
                    Transform c = dusk.GetChild(i);
                    if (c != null && c.name.StartsWith("Lamp_Street", StringComparison.Ordinal)) HideTransform(c, "Lighting_Dusk/" + c.name);
                }
            }
        }

        private void Hide(string path)
        {
            Transform t = FindPath(path);
            if (t == null) { NoteMissing(path); return; }
            HideTransform(t, path);
        }

        private void HideTransform(Transform t, string label)
        {
            if (t == null) { NoteMissing(label); return; }
            if (t.gameObject.activeSelf) t.gameObject.SetActive(false);
            HiddenGroups++;
        }

        // ------------------------------------------------------------------ cluster groups (rigid translation)

        private struct MoveRule
        {
            public string path;
            public float dx, dz;
            public MoveRule(string path, float dx, float dz) { this.path = path; this.dx = dx; this.dz = dz; }
        }

        private static List<MoveRule> GroupRules()
        {
            List<MoveRule> r = new List<MoveRule>();
            // ---- motel + grow room (-23, -3.0): old 4..52, 38..57.6 -> -19..29.3, 35.0..54.6
            Add(r, "Ashford_Geometry/Zone_Motel", MotelDx, MotelDz);
            Add(r, "City_Dressing/CD_Motel", MotelDx, MotelDz);
            Add(r, "Visual_HeroUpgrades/Hero_MotelInterior", MotelDx, MotelDz);
            Add(r, "Signage/Sign_MotelOffice_Board", MotelDx, MotelDz);
            Add(r, "Signage/Sign_Lane_Motel_Post", MotelDx, MotelDz);
            Add(r, "Signage/Sign_GrowRoom_Board", MotelDx, MotelDz);
            Add(r, "Visual_HeroUpgrades/Hero_TexturedSigns/Hero_Sign_MotelPylon_F", MotelDx, MotelDz);
            Add(r, "Visual_HeroUpgrades/Hero_TexturedSigns/Hero_Sign_MotelPylon_B", MotelDx, MotelDz);
            Add(r, "GrowRoom", MotelDx, MotelDz);
            Add(r, "Store_Furniture/Ashford_GrowRoom_Furniture", MotelDx, MotelDz);
            Add(r, "Lighting_Probes/ReflectionProbe_MotelRoom", MotelDx, MotelDz);
            Add(r, "Lighting_Probes/ReflectionProbe_GrowRoom", MotelDx, MotelDz);
            Add(r, "Ashford_Anchors/Motel_Spawn", MotelDx, MotelDz);
            Add(r, "Ashford_Anchors/Motel_Bed", MotelDx, MotelDz);
            Add(r, "RuntimeRoot/Player", MotelDx, MotelDz);
            Add(r, "RuntimeRoot/Sites/Site_ashford_motel_hq", MotelDx, MotelDz);
            Add(r, "RuntimeRoot/Sites/Site_ashford_grow", MotelDx, MotelDz);
            Add(r, "RuntimeRoot/Interactables/Bed", MotelDx, MotelDz);
            Add(r, "RuntimeRoot/Interactables/GrowStation", MotelDx, MotelDz);
            Add(r, "RuntimeRoot/Interactables/LabUpgrade", MotelDx, MotelDz);
            Add(r, "RuntimeRoot/Hands/Hands_RoomStash", MotelDx, MotelDz);
            Add(r, "RuntimeRoot/Hands/Hands_NoticeBoard", MotelDx, MotelDz);
            Add(r, "RuntimeRoot/Hands/Hands_GrowTent", MotelDx, MotelDz);
            Add(r, "RuntimeRoot/Hands/Hands_ShroomChamber", MotelDx, MotelDz);
            Add(r, "RuntimeRoot/Hands/Hands_LabOven", MotelDx, MotelDz);
            Add(r, "RuntimeRoot/Npcs/Rosa", MotelDx, MotelDz);
            Add(r, "RuntimeRoot/GameRoot/BondRoster", MotelDx, MotelDz);

            // ---- row_a: Rusty Spur + alley still + Hardware + diner gap/PackShop (-25, +3.0): old 6..62, 2..22 -> -19..37, 5.0..25.0
            Add(r, "Ashford_Geometry/Zone_RustySpur", RowADx, RowADz);
            Add(r, "Ashford_Geometry/Zone_AlleyStill", RowADx, RowADz);
            Add(r, "Ashford_Geometry/Zone_HardwareStore", RowADx, RowADz);
            Add(r, "City_Dressing/CD_Spur_Front", RowADx, RowADz);
            Add(r, "City_Dressing/CD_Alley", RowADx, RowADz);
            Add(r, "City_Dressing/CD_Hardware_Front", RowADx, RowADz);
            Add(r, "City_Dressing/CD_Diner_Gap", RowADx, RowADz);
            Add(r, "Store_Furniture/Ashford_Spur_Furniture", RowADx, RowADz);
            Add(r, "Store_Furniture/Ashford_Hardware_Furniture", RowADx, RowADz);
            Add(r, "Visual_HeroUpgrades/Hero_SpurSeating", RowADx, RowADz);
            Add(r, "Visual_HeroUpgrades/Hero_TexturedSigns/Hero_Sign_SpurRoof", RowADx, RowADz);
            Add(r, "Signage/Sign_Spur_Board", RowADx, RowADz);
            Add(r, "Signage/Sign_Hardware_Board", RowADx, RowADz);
            Add(r, "Signage/Sign_Diner_Board", RowADx, RowADz);
            Add(r, "Lighting_Probes/ReflectionProbe_SpurBar", RowADx, RowADz);
            Add(r, "Lighting_Probes/ReflectionProbe_AlleyStill", RowADx, RowADz);
            Add(r, "Lighting_Probes/ReflectionProbe_Hardware", RowADx, RowADz);
            Add(r, "Ashford_Anchors/Spur_SaleCounter", RowADx, RowADz);
            Add(r, "Ashford_Anchors/Spur_RustySpurDoor", RowADx, RowADz);
            Add(r, "Ashford_Anchors/Spur_RandyPoint", RowADx, RowADz);
            Add(r, "Ashford_Anchors/Spur_DarlenePoint", RowADx, RowADz);
            Add(r, "Ashford_Anchors/Spur_BackRoomCrate", RowADx, RowADz);
            Add(r, "Ashford_Anchors/Alley_Still", RowADx, RowADz);
            Add(r, "Ashford_Anchors/Hardware_NpcPoint", RowADx, RowADz);
            Add(r, "Ashford_Anchors/Hardware_Counter", RowADx, RowADz);
            Add(r, "RuntimeRoot/Sites/Site_ashford_spur", RowADx, RowADz);
            Add(r, "RuntimeRoot/Sites/Site_ashford_hardware", RowADx, RowADz);
            Add(r, "RuntimeRoot/Sites/Site_ashford_pack_shop", RowADx, RowADz);
            Add(r, "RuntimeRoot/Interactables/SalePoint", RowADx, RowADz);
            Add(r, "RuntimeRoot/Interactables/SaleCounter", RowADx, RowADz);
            Add(r, "RuntimeRoot/Interactables/BackRoomCrate", RowADx, RowADz);
            Add(r, "RuntimeRoot/Interactables/HardwareCounter", RowADx, RowADz);
            Add(r, "RuntimeRoot/Interactables/StillValve", RowADx, RowADz);
            Add(r, "RuntimeRoot/Interactables/Still_Interactable", RowADx, RowADz);
            Add(r, "RuntimeRoot/Interactables/SchemeStation_Packs", RowADx, RowADz);
            Add(r, "RuntimeRoot/Interactables/PropertySign_ashford_pack_shop", RowADx, RowADz);
            Add(r, "RuntimeRoot/Hands/Hands_TrashBag", RowADx, RowADz);
            Add(r, "RuntimeRoot/Hands/Hands_TrashCollector", RowADx, RowADz);
            Add(r, "RuntimeRoot/Hands/Hands_StashLocker", RowADx, RowADz);
            Add(r, "RuntimeRoot/Hands/Hands_CashDrop", RowADx, RowADz);
            Add(r, "RuntimeRoot/Npcs/Randy", RowADx, RowADz);
            Add(r, "RuntimeRoot/Npcs/Darlene", RowADx, RowADz);
            Add(r, "RuntimeRoot/Npcs/Shopkeeper", RowADx, RowADz);
            Add(r, "RuntimeRoot/Npcs/June", RowADx, RowADz);
            // Leap-2 stations that were placed on the old sidewalk in front of the Hardware / Spur (old z 23.0 / 23.1):
            // they were missing from the row_a relocation and stayed at old-block coordinates (inside the relocated
            // Hardware store interior -> their world labels + interact pills floated in mid-air). row_a -25/+3.0 puts
            // the 4 civic desks on the new south sidewalk in front of the Spur (-13.5..-3, z 26.0) and the two notice
            // boards + wiretap in front of the Hardware east front (24 / 26.5 / 29, z 26.1); visible props under each
            // station are built by Leap2PromptProps.
            Add(r, "RuntimeRoot/Interactables/CivicDesk_sheriff", RowADx, RowADz);
            Add(r, "RuntimeRoot/Interactables/CivicDesk_judge", RowADx, RowADz);
            Add(r, "RuntimeRoot/Interactables/CivicDesk_mayor", RowADx, RowADz);
            Add(r, "RuntimeRoot/Interactables/CivicDesk_union_boss", RowADx, RowADz);
            Add(r, "RuntimeRoot/Interactables/ConvoyBoard", RowADx, RowADz);
            Add(r, "RuntimeRoot/Interactables/MarketBoard", RowADx, RowADz);
            Add(r, "RuntimeRoot/Interactables/Wiretap", RowADx, RowADz);

            // ---- carwash (-7, +3.0): old 62..90, 8..22 -> 55..83, 11.0..25.0
            Add(r, "Ashford_Geometry/Zone_CarWash", CarWashDx, CarWashDz);
            Add(r, "City_Dressing/CD_CarWash_Front", CarWashDx, CarWashDz);
            Add(r, "Signage/Sign_CarWash_Board", CarWashDx, CarWashDz);
            Add(r, "Visual_HeroUpgrades/Hero_TexturedSigns/Hero_Sign_CarWash", CarWashDx, CarWashDz);
            Add(r, "Ashford_Anchors/Storefront_Marker", CarWashDx, CarWashDz);
            Add(r, "RuntimeRoot/Sites/Site_ashford_carwash", CarWashDx, CarWashDz);

            // ---- kiosk strip (-7, +3.0): old 91..115, 15..21.4 -> 84..108, 18.0..24.4
            Add(r, "RuntimeRoot/Interactables/SchemeStation_Vape", KiosksDx, KiosksDz);
            Add(r, "RuntimeRoot/Interactables/SchemeStation_Chop", KiosksDx, KiosksDz);
            Add(r, "RuntimeRoot/Interactables/PropertySign_ashford_vape_kiosk", KiosksDx, KiosksDz);
            Add(r, "RuntimeRoot/Interactables/PropertySign_ashford_chop_shop", KiosksDx, KiosksDz);
            Add(r, "RuntimeRoot/Sites/Site_ashford_vape_kiosk", KiosksDx, KiosksDz);
            Add(r, "RuntimeRoot/Sites/Site_ashford_chop_shop", KiosksDx, KiosksDz);
            Add(r, "RuntimeRoot/Npcs/Lena", KiosksDx, KiosksDz);
            Add(r, "RuntimeRoot/Hands/Hands_ChemStation", KiosksDx, KiosksDz);
            Add(r, "RuntimeRoot/Hands/Hands_ShatterBench", KiosksDx, KiosksDz);
            Add(r, "RuntimeRoot/Hands/Hands_Press", KiosksDx, KiosksDz);
            Add(r, "RuntimeRoot/Hands/Hands_SoakVat", KiosksDx, KiosksDz);
            Add(r, "RuntimeRoot/Hands/Hands_WarehouseStash", KiosksDx, KiosksDz);

            // ---- authored street furniture that was positioned against the old block footprints
            r.Add(new MoveRule("RuntimeRoot/Hands/Hands_Sedan", -10.5f, 2.0f));             // old (5.5, 25.4) -> (-5.0, 27.4) parked on the Main St south kerb lane (asphalt z 26.5..33.5) in front of the Spur
            r.Add(new MoveRule("Ashford_Anchors/Customer_Spawn_A", -6.5f, -11.25f));         // old (8, 37) -> (1.5, 25.75) Main St south sidewalk (25.0..26.5) in front of the relocated Spur door (front z=25.0)
            r.Add(new MoveRule("Ashford_Anchors/Cop_Spawn_A", -8f, -2.75f));                  // old (112, 37) -> (104, 34.25) Main St north sidewalk (33.5..35.0), clear of the East Ave corner zone (111.5..120.5)
            r.Add(new MoveRule("RuntimeRoot/Spawners/Checkpoint_Spot_2_Fallback", 0f, 17.75f)); // old (93, 16.5) was in the old kiosk strip -> (93, 34.25) Main St north sidewalk (clear of Center St 39.5..48.5 and East Ave 111.5..120.5)
            r.Add(new MoveRule("RuntimeRoot/Sites/Site_ashford_diner", -25f, -4.25f));       // old (60, 30) on the road -> (35, 25.75) Main St south sidewalk by the diner gap / PackShop kiosk (33..37)
            return r;
        }

        private static void Add(List<MoveRule> list, string path, float dx, float dz)
        {
            list.Add(new MoveRule(path, dx, dz));
        }

        private void MoveClusterGroups()
        {
            List<MoveRule> rules = GroupRules();
            for (int i = 0; i < rules.Count; i++)
            {
                Transform t = FindPath(rules[i].path);
                if (t == null) { NoteMissing(rules[i].path); continue; }
                t.position = t.position + new Vector3(rules[i].dx, 0f, rules[i].dz);
                MovedGroups++;
            }
            // Hero doors: twelve prefab doors, assigned by their old footprint (motel room doors / Spur door /
            // Hardware double door / Car Wash service door). The Hero_Doors group root stays at the origin.
            Transform doors = FindPath("Visual_HeroUpgrades/Hero_Doors");
            if (doors != null)
            {
                for (int i = 0; i < doors.childCount; i++)
                {
                    Transform d = doors.GetChild(i);
                    if (d == null) continue;
                    Vector3 p = d.position;
                    float dx, dz;
                    DeltaForOldPosition(p.x, p.z, out dx, out dz);
                    d.position = p + new Vector3(dx, 0f, dz);
                    MovedObjects++;
                }
            }
            else NoteMissing("Visual_HeroUpgrades/Hero_Doors");
        }

        /// <summary>Cluster delta for an object by its OLD world position (used for the prefab doors).</summary>
        private static void DeltaForOldPosition(float x, float z, out float dx, out float dz)
        {
            if (z >= 38f) { dx = MotelDx; dz = MotelDz; return; }                 // motel rooms + grow room (z ~ 50)
            if (x >= 80f) { dx = CarWashDx; dz = CarWashDz; return; }            // car wash service door (x 87) + kiosk strip (x >= 90): both share the -7/+3.0 delta (KiosksDx/Dz are the same values)
            dx = RowADx; dz = RowADz;                                            // Spur / Hardware / alley row
        }

        // ------------------------------------------------------------------ lights (interior + sign lights)

        private void MoveChildLights()
        {
            // Lighting_Dusk: interior / exterior-sign lights per cluster prefix; street lamps are hidden above.
            MoveChildrenByPrefix("Lighting_Dusk", "Interior_Spur", RowADx, RowADz);
            MoveChildrenByPrefix("Lighting_Dusk", "Interior_Hardware", RowADx, RowADz);
            MoveChildrenByPrefix("Lighting_Dusk", "Interior_AlleyStill", RowADx, RowADz);
            MoveChildrenByPrefix("Lighting_Dusk", "Sign_Hardware", RowADx, RowADz);
            MoveChildrenByPrefix("Lighting_Dusk", "Sign_SpurNeon", RowADx, RowADz);
            MoveChildrenByPrefix("Lighting_Dusk", "Interior_Motel", MotelDx, MotelDz);
            MoveChildrenByPrefix("Lighting_Dusk", "Interior_GrowRoom", MotelDx, MotelDz);
            MoveChildrenByPrefix("Lighting_Dusk", "Sign_CarWash", CarWashDx, CarWashDz);
            MoveChildrenByPrefix("Lighting_Dusk", "Exterior_CarWash", CarWashDx, CarWashDz);

            // Ashford_Lighting/Interior: nine greybox interior lamps (Hardware / Spur / Alley / Motel / CarWash).
            Transform interior = FindPath("Ashford_Lighting/Interior");
            if (interior != null)
            {
                for (int i = 0; i < interior.childCount; i++)
                {
                    Transform c = interior.GetChild(i);
                    if (c == null) continue;
                    float dx, dz;
                    string n = c.name;
                    if (n.StartsWith("Hardware", StringComparison.Ordinal) || n.StartsWith("Spur", StringComparison.Ordinal) || n.StartsWith("Alley", StringComparison.Ordinal)) { dx = RowADx; dz = RowADz; }
                    else if (n.StartsWith("Motel", StringComparison.Ordinal)) { dx = MotelDx; dz = MotelDz; }
                    else if (n.StartsWith("CarWash", StringComparison.Ordinal)) { dx = CarWashDx; dz = CarWashDz; }
                    else { dx = 0f; dz = 0f; }
                    if (dx == 0f && dz == 0f) continue;
                    c.position = c.position + new Vector3(dx, 0f, dz);
                    MovedObjects++;
                }
            }
            else NoteMissing("Ashford_Lighting/Interior");
        }

        private void MoveChildrenByPrefix(string rootPath, string prefix, float dx, float dz)
        {
            Transform root = FindPath(rootPath);
            if (root == null) { NoteMissing(rootPath); return; }
            for (int i = 0; i < root.childCount; i++)
            {
                Transform c = root.GetChild(i);
                if (c == null || !c.name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                c.position = c.position + new Vector3(dx, 0f, dz);
                MovedObjects++;
            }
        }

        // ------------------------------------------------------------------ misc named objects

        private void MoveNamedObjects()
        {
            // (Reserved for future pinned objects; the explicit moves live in GroupRules().)
        }

        /// <summary>Trims the 0.2 m floor skirt of the four free-standing authored store floors (Spur, Hardware,
        /// Car Wash, Motel). The authored floors (top 0.10 = SlabTop) extend 0.2 m past their walls; after the
        /// relocation that skirt lies inside the new 1.5 m sidewalk slabs (top SidewalkTopY 0.10) at the exact same
        /// height, so the two concrete surfaces z-fight along the whole storefront strip (and the skirt overlaps the
        /// neighbouring floor). Trimming localScale by 0.4 in x and z ends each floor exactly at its wall lines.
        /// The alley floor already fits between its two walls with its front flush to the sidewalk back edge, so
        /// it is left alone.</summary>
        private void TrimClusterFloorAprons()
        {
            string[] paths =
            {
                "Ashford_Geometry/Zone_RustySpur/Spur_Floor",
                "Ashford_Geometry/Zone_HardwareStore/Hardware_Floor",
                "Ashford_Geometry/Zone_CarWash/CarWash_Floor",
                "Ashford_Geometry/Zone_Motel/Motel_Floor"
            };
            for (int i = 0; i < paths.Length; i++)
            {
                Transform t = FindPath(paths[i]);
                if (t == null) { NoteMissing(paths[i]); continue; }
                Vector3 s = t.localScale;
                t.localScale = new Vector3(Mathf.Max(0.5f, s.x - 0.4f), s.y, Mathf.Max(0.5f, s.z - 0.4f));
            }
        }

        // ------------------------------------------------------------------ helpers

        private static Transform FindPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            try
            {
                GameObject go = GameObject.Find(path);
                return go != null ? go.transform : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private void NoteMissing(string name)
        {
            Missing++;
            if (_missingNames.Count < 24) _missingNames.Add(name);
        }
    }
}
