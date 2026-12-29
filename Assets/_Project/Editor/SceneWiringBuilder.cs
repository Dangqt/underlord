// SceneWiringBuilder.cs - UNDERLORD T-043 runtime scene wiring.
//
// Menu:  Underlord/Wire Ashford Runtime        (-executeMethod Underlord.EditorTools.SceneWiringBuilder.WireAshford)
//        Underlord/Wire City B Runtime (minimal) (-executeMethod Underlord.EditorTools.SceneWiringBuilder.WireCityB)
//
// Opens the generated greybox scene with EditorSceneManager, deletes any existing root named "RuntimeRoot" and
// builds a fresh RuntimeRoot (idempotent - re-run it after re-running the greybox builder). The greybox builder's
// roots (Ashford_Geometry / Ashford_Anchors / Ashford_Lighting) are never modified; anchors are read by exact name
// (docs/art/ashford-greybox.md sec. 7) and used as world positions.
//
// Fields are bound by their REAL serialized names via SerializedObject.FindProperty on the component types
// (Scripts/Core/Unity, Scripts/Gameplay/{Player,Mixing,Dialogue,Interactables,Economy,AI,City}, Scripts/UI).
// Any field that no longer exists logs "[Wire] MISSING FIELD <Type>.<field>" and lands in the final summary.
//
// RuntimeRoot layout:
//   RuntimeRoot
//     GameRoot        CoreHost, CoreTickDriver, EconomySystem, WorldTicker (L3/L4 live clock: 1800 s / 24 ticks (30 min = 1 in-game day), running,
//                     reportUi -> the HUD WorldReportUI), CityRuntimeBinder, CityTravelService
//     HUD_Canvas      prefab instance of Assets/_Project/Prefabs/UI/HUD_Canvas.prefab (MinigameHudController.station,
//                     2 DialogueUI runners, WorldMapController.travelService = GameRoot's CityTravelService bound,
//                     WorldCycleHud.ticker = GameRoot's WorldTicker bound; extra DialogueUI forwarders for every other
//                     DialogueRunner in the scene)
//     EventSystem     EventSystem + InputSystemUIInputModule (AssignDefaultActions)
//     Player          CharacterController, PlayerController, PlayerInteractor, PlayerBody, MixStationInput
//       PlayerCamera  Camera (tag MainCamera) + AudioListener, local (0, 1.6, 0)
//         Viewmodel   MixViewmodel (station, cameraRoot, audioSource, pourLoop, shakeClip)
//     Interactables   Still_Interactable (MixStation), StillValve (StillPressureValve, T-071) -> StillValve_Wheel +
//                     StillValve_Hub (rust wheel prop), GrowStation (GrowStationInteractable, L2-05, at the grow-room
//                     tray table), SalePoint (+ queue slots, serve point), SaleCounter, Bed, HardwareCounter,
//                     BackRoomCrate; Leap 1 (L3) Ashford: SchemeStation_Packs (PackOpening / "Pack Cutter" / packs, prop
//                     Prop_Scheme_PackBin), SchemeStation_Vape (Vape / "Vape Counter" / pods, prop Prop_Scheme_VapeRack),
//                     PropertySign_ashford_pack_shop, PropertySign_ashford_vape_kiosk; Leap 1 (L4) City B (Red Mesa):
//                     SchemeStation_CardRoom (Gambling / "Card Table" / chips, Prop_Scheme_CardTable),
//                     SchemeStation_Protection (Protection / "Collection Round" / envelopes, Prop_Scheme_EnvelopeBox),
//                     SchemeStation_VIP (Brothel / "VIP Lounge" / tabs, Prop_Scheme_VIPDoor), SchemeStation_VapeB (Vape /
//                     "Vape Counter" / pods, Prop_Scheme_VapeRack) + PropertySign_<siteId> for each
//     Npcs            Darlene, Randy, Shopkeeper, Rosa (Botanist presenter, DialogueRunner recruit_rosa / rosa, L2-05,
//                     at the grow-room doorway - world/anchor constants from GrowRoomBuilder); Leap 1 recruits (custom
//                     recipe Customer bodies, NpcCharacterPresenter.useCustomRecipe + customSeed/Name/Height):
//                     Ashford June (seed 25, 1.64, recruit_june) + Lena (seed 5, 1.66, recruit_lena); City B Mick (seed 14,
//                     1.78, recruit_mick), Tobias (seed 12, 1.92, recruit_tobias), Vivian (seed 41, 1.68, recruit_vivian)
//     Spawners        CustomerSpawner, CopSpawner, Customer_Exit, Cop_Waypoint_0..3
//     Sites           Ashford (8): Site_ashford_motel_hq, Site_ashford_spur, Site_ashford_diner, Site_ashford_hardware,
//                     Site_ashford_carwash, Site_ashford_grow, Site_ashford_pack_shop, Site_ashford_vape_kiosk; City B (8):
//                     Site_cityb_hq, Site_cityb_bar, Site_cityb_store, Site_cityb_motel, Site_redmesa_card_room,
//                     Site_redmesa_club, Site_redmesa_protection, Site_redmesa_vape_kiosk (BusinessSite)
//     Hands           HandsPropsBuilder props (Wave A, L11): empty holders Hands_<Key> (ChildAt, layer 0) -> child prefab instances
//                     Prop_Hands_<Key> (imported FBX, layer 0, no collider). Ashford 13: ShroomChamber, LabOven, GrowTent (grow-op
//                     yard east / north of the GrowRoom, x 48.4..52.2, z 53.2..58.1), ChemStation, ShatterBench, SoakVat, Press
//                     (east row on the SE lot facing the south sidewalk, x 99.7..110.7, z 19.9..20.7), TrashCollector, TrashBag
//                     (alley), StashLocker, CashDrop (Spur), NoticeBoard (motel walkway), Sedan (Main Street south kerb, west end).
//                     City B 5: TrashCollector, TrashBag, ChemStation (alley), StashLocker (Blue Lantern back room), NoticeBoard
//                     (motel walkway).
//     WorldLabels     WorldLabelDirector (T-061): the director scans in Start(); Ashford 22 WorldTitleTag components
//                     (16 from T-066 / T-071 / L2-05 + 2 stations + 2 property signs + 2 recruits of Leap 1), City B 15
//                     (4 old site tags + 4 stations + 4 property signs + 3 recruits) - no serialized refs to bind
//
// Not in this pass: NavMeshAgent on the NPCs
// (needs an edit-time NavMesh bake), CustomerEffects stingers / PhoneController buzz / ambience AudioSources.
// Ran in Unity 6000.7.1f1 on 2026-12-27: [SceneWiring] wired City_Ashford: 45 components, 64 fields bound,
// Interactable layer 8, missed fields: none (T-045 build incl. WorldMapController.travelService). With T-066 + T-071 +
// L2-05 + L2-09 the expected summary was: 69 components, 70 fields, world labels 16. With Leap 1 (L3/L4) wired:
//   City_Ashford (dialogue = true): 85 components, 98 fields bound, world labels 22 (director + 22 WorldTitleTag)
//     = 69 + 2 BusinessSite (pack shop, vape kiosk) + 2 SchemeStation (BoxCollider + SchemeStationInteractable each) +
//     2 PropertySign (BoxCollider + PropertySignInteractable each) + 2 recruits x (CapsuleCollider +
//     NpcCharacterPresenter + DialogueRunner) = 85; fields 70 + 4 sites + 6 stations (scheme, stationName, productId)
//     + 2 signs (siteId) + 12 recruits (useCustomRecipe, customArchetype, customSeed, customDisplayName, customHeight,
//     treeId, targetId, displayName) = 98; labels 16 + 6 (2 stations, 2 property signs, 2 recruits) = 22.
//   City_B (dialogue = false): 75 components, 100 fields bound, world labels 15 (director + 15 WorldTitleTag)
//     = 46 + 4 BusinessSite + 8 station comps + 8 sign comps + 9 recruit comps = 75; fields 52 + 8 sites + 12 stations
//     + 4 signs + 24 recruits = 100; labels 4 (old site tags) + 4 stations + 4 property signs + 3 recruits = 15.
// The scheme props are imported at the start of every run (SchemePropsBuilder.EnsureImported -> [SchemeProps] logs).
// L3/L4 live clock (Rocco's WorldTicker / WorldReportUI / WorldCycleHud): this builder adds +1 component per scene
// (WorldTicker on GameRoot) and +5 bound fields per scene (WorldTicker.secondsPerCycle / ticksPerCycle / running,
// WorldTicker.reportUi -> WorldReportUI, WorldCycleHud.ticker -> WorldTicker) on top of the last measured counts; the
// DialogueUI forwarder block (Leap 1 fix, Ada audit Major 1) is unchanged. Labels unchanged.
// L8-L10 + N-05 pass (both scenes; no new components, no label changes): WorldTicker.pauseWhileOpen = [SIT_Move_1, ENDING_Return]
// (+1 field per scene; the gating controls inside SITDOWN_Panel / ENDING_Panel - see BuildHud for why not the SitDownUI /
// EndingUI scripts themselves); N-05 prompt overrides from WorldLabelPresets: CivicDesk.promptBribe (4 desks per scene),
// LabBench.promptUpgrade + promptMaxed (Ashford only), Wiretap.promptPlace + promptActive (one per scene). Expected deltas
// on top of the last measured counts (Ashford 120 comps / 129 fields / 33 labels, City_B 111 / 130 / 25):
//   City_Ashford: 120 comps, 138 fields, 33 labels (+9 = 1 pauseWhileOpen + 4 promptBribe + 2 LabBench + 2 Wiretap);
//   City_B:       111 comps, 137 fields, 25 labels (+7 = 1 pauseWhileOpen + 4 promptBribe + 2 Wiretap).
// Hands props (Wave A, L11): ctx.handsModels = HandsPropsBuilder.EnsureImported() ([HandsProps] 20 props / 21 materials / 142 remaps);
// BuildAshfordHands / BuildCityBHands place 13 / 5 plain prop holders under RuntimeRoot/Hands - no components, no colliders, no
// labels, no fields, so the summary counts stay at the last measured values (Ashford 122 comps / 139 fields / 33 labels,
// City_B 113 / 138 / 25) plus one [Wire] Hands <scene> log line per scene.
// System 6 (stash kinds, sec. 4p): after AttachHandsInteractables, AttachExtraStashes adds the room / trunk / warehouse
// containers - Ashford: Hands_RoomStash (motel room 8), Hands_Sedan/Hands_Trunk, Hands_WarehouseStash (SE lot);
// City_B: Hands_RoomStash (motel room 1). Each container: StashContainerInteractable + WorldTitleTag (+2 components),
// cityId + kind (+2 fields), 1 label. Expected on top of Gate I (Ashford 141 / 170 / 42, City_B 118 / 141 / 27):
//   City_Ashford: 147 components, 176 fields, 45 labels (+6 / +6 / +3); City_B: 120 / 143 / 28 (+2 / +2 / +1).
// The Wave A AABBs / clearances in the Hands comments below use the FBX axis mapping Unity z = -JSON y (FBX vertices:
// z = -Blender y, front +Z); the first sec. 4o table had the mirrored z sign (corrected in sec. 4p).
// Re-run after every prefab / greybox rebuild; run BakeBuilder.BakeAshford afterwards (City B lighting optional).
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Underlord.Core;
using Underlord.Gameplay;
using Underlord.Gameplay.WorldUI;
using Underlord.UI;
using Object = UnityEngine.Object;

namespace Underlord.EditorTools
{
    public static class SceneWiringBuilder
    {
        public const string SceneAshford = "Assets/_Project/Scenes/City_Ashford.unity";
        public const string SceneCityB = "Assets/_Project/Scenes/City_B.unity";
        public const string DatabasePath = "Assets/_Project/Data/GameDatabase.asset";
        public const string InputPath = "Assets/_Project/Settings/Input/PlayerControls.inputactions";
        public const string HudPrefabPath = "Assets/_Project/Prefabs/UI/HUD_Canvas.prefab";
        public const string SfxRoot = "Assets/_Project/Audio/SFX/";
        public const string RootName = "RuntimeRoot";
        public const string HudObjectName = "HUD_Canvas";
        public const string InteractableLayerName = "Interactable";

        private static readonly string[] AshfordSites =
        {
            "ashford_motel_hq", "ashford_spur", "ashford_diner", "ashford_hardware", "ashford_carwash",
            "ashford_grow",       // L2-05: grow_op site (CoreDataSeeder id "ashford_grow"), marker at the GrowRoom (GrowRoomBuilder.GrowSiteWorld)
            "ashford_pack_shop",  // Leap 1 (L3): Pack & Card Shop (360) - SchemeStation_Packs + June + property sign
            "ashford_vape_kiosk", // Leap 1 (L3): Vape Kiosk (300) - SchemeStation_Vape + Lena + property sign
            "ashford_chop_shop"   // Leap 2 (L5): Chop Shop (480) - SchemeStation_Chop (Contraband / Chop Bench / parts) + property sign
        };
        private static readonly string[] CityBSites =
        {
            "cityb_hq", "cityb_bar", "cityb_store", "cityb_motel",
            "redmesa_card_room", "redmesa_club", "redmesa_protection", "redmesa_vape_kiosk", // Leap 1 (L4): Red Mesa scheme fronts
            "redmesa_chop_shop" // Leap 2 (L5): Red Mesa Chop Shop
        };

        private sealed class Ctx
        {
            public string sceneName = "";
            public bool dialogue;          // true: DialogueRunner + WorkerBrain on the NPCs (Ashford only this pass)
            public Transform root;
            public int layer;
            public int components;
            public int bound;
            public int labels;
            public Dictionary<string, GameObject> schemeModels; // Leap 1: Resources/Props/Schemes FBX models (SchemePropsBuilder.EnsureImported)
            public Dictionary<string, GameObject> handsModels; // Hands props (Wave A): Resources/Props/Hands FBX models (HandsPropsBuilder.EnsureImported)
            public WorldTicker ticker; // L3/L4 live clock: WorldTicker on GameRoot (BuildGameRoot) -> WorldCycleHud.ticker / reportUi (BuildHud)
            public readonly List<string> missing = new List<string>();
            public readonly List<string> notes = new List<string>();
        }

        [MenuItem("Underlord/Wire Ashford Runtime", false, 40)]
        public static void WireAshford()
        {
            WireScene(SceneAshford, AshfordSites, true);
        }

        [MenuItem("Underlord/Wire City B Runtime (minimal)", false, 41)]
        public static void WireCityB()
        {
            WireScene(SceneCityB, CityBSites, false);
        }

        // ============================================================================================ helpers
        private static GameObject Child(Transform parent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            return go;
        }

        private static GameObject ChildAt(Transform parent, string name, Vector3 worldPos, float yaw = 0f)
        {
            GameObject go = Child(parent, name);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        private static Transform FindIn(Transform t, string name)
        {
            if (t == null) return null;
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                Transform r = FindIn(t.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }

        private static Transform FindDeep(string name)
        {
            Scene scene = SceneManager.GetActiveScene();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                Transform r = FindIn(root.transform, name);
                if (r != null) return r;
            }
            return null;
        }

        /// <summary>World position of a greybox anchor (exact GameObject name); fallback when the anchor is gone.</summary>
        private static Vector3 AnchorPos(string anchor, Vector3 fallback, Ctx ctx)
        {
            Transform t = FindDeep(anchor);
            if (t != null) return t.position;
            ctx.notes.Add("anchor '" + anchor + "' not found - used fallback " + fallback.ToString("F2"));
            return fallback;
        }

        private static Transform AnchorTransform(string anchor, Transform fallbackParent, Vector3 fallbackPos, Ctx ctx)
        {
            Transform t = FindDeep(anchor);
            if (t != null) return t;
            ctx.notes.Add("anchor '" + anchor + "' not found - created fallback empty");
            return ChildAt(fallbackParent, anchor + "_Fallback", fallbackPos).transform;
        }

        /// <summary>Layer index of "Interactable"; creates it in the first free user layer (8..31) when missing.</summary>
        private static int EnsureInteractableLayer(Ctx ctx)
        {
            int existing = LayerMask.NameToLayer(InteractableLayerName);
            if (existing >= 0) { ctx.notes.Add("layer 'Interactable' = " + existing + " (existing)"); return existing; }
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0) { ctx.notes.Add("TagManager.asset not readable - layer left Default"); return 0; }
            SerializedObject tm = new SerializedObject(assets[0]);
            SerializedProperty layers = tm.FindProperty("layers");
            if (layers == null || !layers.isArray) { ctx.notes.Add("TagManager layers not found - layer left Default"); return 0; }
            for (int i = 8; i < 32 && i < layers.arraySize; i++)
            {
                if (layers.GetArrayElementAtIndex(i).stringValue == InteractableLayerName)
                {
                    ctx.notes.Add("layer 'Interactable' = " + i + " (existing in TagManager)");
                    return i;
                }
            }
            for (int i = 8; i < 32 && i < layers.arraySize; i++)
            {
                SerializedProperty slot = layers.GetArrayElementAtIndex(i);
                if (string.IsNullOrEmpty(slot.stringValue))
                {
                    slot.stringValue = InteractableLayerName;
                    tm.ApplyModifiedPropertiesWithoutUndo();
                    AssetDatabase.SaveAssets();
                    ctx.notes.Add("layer 'Interactable' = " + i + " (created)");
                    return i;
                }
            }
            ctx.notes.Add("no free user layer for 'Interactable' - layer left Default");
            return 0;
        }

        private static T Add<T>(GameObject go, Ctx ctx) where T : Component
        {
            T c = go.AddComponent<T>();
            ctx.components++;
            return c;
        }

        private static void Assign(SerializedProperty p, object value)
        {
            if (p == null) return;
            Array arr = value as Array;
            if (arr != null)
            {
                p.arraySize = arr.Length;
                for (int i = 0; i < arr.Length; i++) Assign(p.GetArrayElementAtIndex(i), arr.GetValue(i));
                return;
            }
            switch (p.propertyType)
            {
                case SerializedPropertyType.ObjectReference:
                    p.objectReferenceValue = value as Object;
                    break;
                case SerializedPropertyType.Integer:
                case SerializedPropertyType.LayerMask:
                case SerializedPropertyType.Enum:
                    p.intValue = value == null ? 0 : Convert.ToInt32(value);
                    break;
                case SerializedPropertyType.Float:
                    p.floatValue = value == null ? 0f : Convert.ToSingle(value);
                    break;
                case SerializedPropertyType.Boolean:
                    p.boolValue = value != null && Convert.ToBoolean(value);
                    break;
                case SerializedPropertyType.String:
                    p.stringValue = value as string ?? "";
                    break;
                default:
                    p.objectReferenceValue = value as Object;
                    break;
            }
        }

        /// <summary>
        /// Binds one serialized field by real name through SerializedObject (works for scene objects and for
        /// prefab-instance overrides). Logs "[Wire] MISSING FIELD Type.field" when the property no longer exists.
        /// </summary>
        private static bool SetField(object target, string name, object value, Ctx ctx)
        {
            Object uo = target as Object;
            if (uo == null)
            {
                ctx.missing.Add(name + " (target null)");
                Debug.LogWarning("[Wire] MISSING FIELD " + name + ": target is null");
                return false;
            }
            SerializedObject so = new SerializedObject(uo);
            SerializedProperty p = so.FindProperty(name);
            if (p == null)
            {
                ctx.missing.Add(uo.GetType().Name + "." + name);
                Debug.LogWarning("[Wire] MISSING FIELD " + uo.GetType().Name + "." + name);
                return false;
            }
            Assign(p, value);
            so.ApplyModifiedPropertiesWithoutUndo();
            if (PrefabUtility.IsPartOfPrefabInstance(uo)) PrefabUtility.RecordPrefabInstancePropertyModifications(uo);
            EditorUtility.SetDirty(uo);
            ctx.bound++;
            return true;
        }

        // ============================================================================================ main
        private static void WireScene(string scenePath, string[] siteIds, bool dialogue)
        {
            Ctx ctx = new Ctx();
            ctx.sceneName = System.IO.Path.GetFileNameWithoutExtension(scenePath);
            ctx.dialogue = dialogue;
            string error = null;
            try
            {
                Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                if (!scene.IsValid() || !scene.isLoaded)
                {
                    Debug.LogError("[SceneWiring] could not open " + scenePath);
                    return;
                }

                // A fresh RuntimeRoot replaces the old one (the HUD_Canvas prefab instance is its child, so it goes
                // with it); any stray root-level HUD_Canvas instance is removed too so a rebuilt prefab (new MAP /
                // AWAY / RUNOUTCOME nodes) is picked up cleanly.
                foreach (GameObject rootGo in scene.GetRootGameObjects())
                {
                    if (rootGo.name == RootName || rootGo.name == HudObjectName) Object.DestroyImmediate(rootGo);
                }

                ctx.root = new GameObject(RootName).transform;
                ctx.layer = EnsureInteractableLayer(ctx);
                ctx.schemeModels = SchemePropsBuilder.EnsureImported(); // Leap 1: idempotent scheme prop import ([SchemeProps] logs) before any station instantiates a prop
                ctx.handsModels = HandsPropsBuilder.EnsureImported();   // Hands props (Wave A): idempotent import of the 20 Resources/Props/Hands FBX ([HandsProps] logs)

                GameDatabaseAsset database = AssetDatabase.LoadAssetAtPath<GameDatabaseAsset>(DatabasePath);
                if (database == null)
                {
                    ctx.missing.Add("GameDatabase.asset (run Underlord/Seed Core Data first)");
                    Debug.LogError("[Wire] " + DatabasePath + " not found - run Underlord/Seed Core Data first; CoreHost.database left empty");
                }
                InputActionAsset inputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath);
                if (inputActions == null)
                {
                    ctx.missing.Add("PlayerControls.inputactions (" + InputPath + ")");
                    Debug.LogWarning("[Wire] " + InputPath + " not found - player input actions left empty");
                }

                // --- interactables -------------------------------------------------------------------------
                Transform interactables = Child(ctx.root, "Interactables").transform;
                MixStation mixStation = BuildStill(interactables, ctx);
                if (ctx.dialogue) BuildStillValve(interactables, ctx); // T-071: Ashford only (ctx.dialogue == true); City B has no valve
                if (ctx.dialogue) BuildGrowStation(interactables, ctx); // L2-05: Ashford only (GrowRoomBuilder.GrowStationWorld)
                if (ctx.dialogue) BuildAshfordLeap1(interactables, ctx); // Leap 1 (L3): SchemeStation_Packs / _Vape + PropertySign_ashford_pack_shop / _vape_kiosk
                else BuildCityBLeap1(interactables, ctx);                 // Leap 1 (L4): Red Mesa stations (CardRoom, Protection, VIP, VapeB) + property signs
                if (ctx.dialogue) BuildAshfordLeap2(interactables, ctx);  // Leap 2 (L5): chop shop, lab bench, civic desks, convoy/market boards, wiretap
                else BuildCityBLeap2(interactables, ctx);                 // Leap 2 (L5): Red Mesa chop shop, civic desks, boards, wiretap
                Transform hands = Child(ctx.root, "Hands").transform;     // Hands props (Wave A, L11): plain scenery, no colliders / components yet
                if (ctx.dialogue) BuildAshfordHands(hands, ctx);           // 13 props: 7 production stations, trash, stash, board, cash drop, sedan
                else BuildCityBHands(hands, ctx);                          // 5 props: trash, chem station, stash locker, notice board
                SalePoint salePoint = BuildSalePoint(interactables, ctx);
                BuildSaleCounter(interactables, salePoint, ctx);
                BuildBed(interactables, ctx);
                BuildHardwareCounter(interactables, ctx);
                Transform crate = BuildCrate(interactables, ctx);

                // --- npcs, sites, spawners ------------------------------------------------------------------
                DialogueRunner darleneRunner, randyRunner;
                BuildNpcs(ctx, crate, out darleneRunner, out randyRunner);
                List<BusinessSite> sites = BuildSites(ctx, siteIds);
                BuildSpawners(ctx, salePoint);

                // --- player, game root, HUD, event system ----------------------------------------------------
                // GameRoot first: WorldMapController.travelService on the HUD instance points at its CityTravelService.

                BuildPlayer(ctx, mixStation, inputActions);

                {

                    // System 4 (Frankie): hooked regulars find the player on the street (DemandingCustomerDirector).

                    Transform spawnersRoot = ctx.root.Find("Spawners");

                    GameObject demandGo = ChildAt(spawnersRoot != null ? spawnersRoot : ctx.root, "DemandingCustomerDirector", new Vector3(0f, 0.10f, 0f));

                    DemandingCustomerDirector demand = Add<DemandingCustomerDirector>(demandGo, ctx);

                    Transform playerT = ctx.root.Find("Player");

                    if (playerT != null) SetField(demand, "playerTransform", playerT, ctx);

                    SetField(demand, "poolRoot", ctx.root, ctx);

                }

                {
                    // System 8 (Frankie, PM T-28): street checkpoints - the spawner builds the Checkpoint_<n> root, its
                    // Search child (BoxCollider + SearchInteractable), two trooper bodies and the WorldTitleTag at runtime.
                    Transform spawnersRoot = ctx.root.Find("Spawners");
                    Transform cpParent = spawnersRoot != null ? spawnersRoot : ctx.root;
                    GameObject cpGo = ChildAt(cpParent, "CheckpointSpawner", new Vector3(0f, 0.10f, 0f));
                    CheckpointSpawner cp = Add<CheckpointSpawner>(cpGo, ctx);
                    Transform playerT = ctx.root.Find("Player");
                    if (playerT != null) SetField(cp, "playerTransform", playerT, ctx);
                    SetField(cp, "poolRoot", ctx.root, ctx);
                    Vector3[] spotPos = ctx.dialogue
                        ? new Vector3[] { new Vector3(46f, 0.1f, 23.2f), new Vector3(93f, 0.1f, 16.5f), new Vector3(20f, 0.1f, 25.0f), new Vector3(8f, 0.1f, 37.0f) }
                        : new Vector3[] { new Vector3(76f, 0.1f, 37f), new Vector3(96f, 0.1f, 37f), new Vector3(112f, 0.1f, 37f) };
                    Transform[] spots = new Transform[spotPos.Length];
                    for (int i = 0; i < spotPos.Length; i++)
                        spots[i] = AnchorTransform("Checkpoint_Spot_" + (i + 1), cpParent, spotPos[i], ctx);
                    SetField(cp, "checkpointSpots", spots, ctx);
                    ctx.notes.Add("CheckpointSpawner on Spawners with " + spots.Length + " street checkpoints (Checkpoint_Spot_1.." + spots.Length + ")");
                }
                CityTravelService travelService = BuildGameRoot(ctx, database, salePoint, sites);
                {
                    // Phase 2 (Theo): BustedDirector watches SearchInteractable.Resolved / InvestigationState under_arrest and shows BustedUI.
                    Transform gameRootT = ctx.root.Find("GameRoot");
                    Transform bdParent = gameRootT != null ? gameRootT : ctx.root;
                    GameObject bdGo = ChildAt(bdParent, "BustedDirector", new Vector3(0f, 0.10f, 0f));
                    Add<BustedDirector>(bdGo, ctx);
                    // Phase 2 (Theo): TributeDirector opens the weekly tribute prompt once per due period (snooze on Esc).
                    GameObject tdGo = ChildAt(bdParent, "TributeDirector", new Vector3(0f, 0.10f, 0f));
                    Add<TributeDirector>(tdGo, ctx);
                }
                BuildHud(ctx, mixStation, darleneRunner, randyRunner, travelService);
                BuildEventSystem(ctx);
                BuildWorldLabels(ctx); // after everything is built: WorldLabels director + WorldTitleTag on Interactables / Npcs / Sites

                EditorSceneManager.MarkSceneDirty(scene);
                bool saved = EditorSceneManager.SaveScene(scene, scenePath);
                if (!saved) ctx.notes.Add("SaveScene returned false");
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace;
                Debug.LogError("[SceneWiring] failed: " + error);
            }

            string missing = ctx.missing.Count == 0 ? "none" : string.Join(", ", ctx.missing.ToArray());
            Debug.Log("[SceneWiring] wired " + ctx.sceneName + ": " + ctx.components + " components, " + ctx.bound + " fields bound, Interactable layer " + ctx.layer
                + ", world labels " + ctx.labels + " (director + " + ctx.labels + " WorldTitleTag)"
                + ", missed fields: " + missing + (error != null ? " | ERROR " + error : ""));
            for (int i = 0; i < ctx.notes.Count; i++) Debug.Log("[SceneWiring] note: " + ctx.notes[i]);
        }

        private static AudioClip LoadClip(string file, Ctx ctx)
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxRoot + file);
            if (clip == null)
            {
                ctx.notes.Add("audio clip missing: " + SfxRoot + file + " (generated by docs/art/tools/synth_audio.py)");
                Debug.LogWarning("[Wire] audio clip not found: " + SfxRoot + file);
            }
            return clip;
        }

        // ============================================================================================ interactables
        private static MixStation BuildStill(Transform parent, Ctx ctx)
        {
            // Still_Prop proxy box (ashford-greybox.md sec. 4.3): world centre = Alley_Still + (1.0, 0.875, -0.05),
            // size (0.90, 1.75, 2.60) in world axes, Interactable layer. Kept under RuntimeRoot so a greybox rebuild
            // (which replaces Ashford_Geometry) never takes the collider or the MixStation with it.
            Vector3 spot = AnchorPos("Alley_Still", new Vector3(32.2f, 0.10f, 12.0f), ctx);
            GameObject go = ChildAt(parent, "Still_Interactable", spot + new Vector3(1.0f, 0.875f, -0.05f));
            go.layer = ctx.layer;
            BoxCollider box = Add<BoxCollider>(go, ctx);
            box.center = Vector3.zero;
            box.size = new Vector3(0.90f, 1.75f, 2.60f);
            EditorUtility.SetDirty(box);
            // MixStation defaults: defaultProductId "bourbon", interactIngredientCycle empty = catalog order,
            // requireStock true, pour/shake tunables at PourTiming / ShakeTiming defaults.
            return Add<MixStation>(go, ctx);
        }

        // T-071: StillValve - the pressure-valve interactable on the player-facing WEST face of Still_Pot.
        // Still_Prop geometry (AshfordGreyboxBuilder.BuildAlleyStill): Still_Base x 32.8..33.6, z 11.6..12.4, top y 0.55;
        // Still_Pot cylinder at (33.2, 0.55..1.35, 12.0) radius 0.32 -> surface x = 33.2 - 0.32 = 32.88. The valve sits
        // just proud of that surface at chest height: world (32.86, 0.98, 12.0). The player stands on Alley_Still
        // (32.2, 0.10, 12.0) facing +X, so the 3 m PlayerInteractor ray (Interactable layer, QueryTriggerInteraction.Collide)
        // hits the valve's BoxCollider (x 32.71..33.01) before the Still_Interactable proxy box (x 32.75..33.65) ->
        // StillPressureValve's prompt "Check the still pressure" (minigame "still_pressure").
        private static void BuildStillValve(Transform parent, Ctx ctx)
        {
            GameObject go = ChildAt(parent, "StillValve", new Vector3(32.86f, 0.98f, 12.0f));
            go.layer = ctx.layer; // Interactable (8)

            // BoxCollider (0.30 x 0.30 x 0.26, centre default, isTrigger false) on the same object as the interactable
            // (PlayerInteractor resolves hitCollider.GetComponentInParent<IInteractable>()). Added directly (not via
            // Add<T>) so the component counter increases by exactly the StillPressureValve component (59 -> 60).
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = new Vector3(0.30f, 0.30f, 0.26f);
            box.isTrigger = false;
            EditorUtility.SetDirty(box);

            // Serialized defaults untouched: minigameId "still_pressure", heatRelief 4, heatPenaltyMax 2,
            // cooldownSeconds 20, applyHeatPenaltyOnFail true.
            Add<StillPressureValve>(go, ctx);

            BuildValveWheel(go.transform, ctx);
        }

        /// <summary>Rust valve wheel so the player sees what to aim at: built-in Cylinder, axis along X (rot Z 90) so the
        /// disc faces the player at -X, 0.05 m thick; Unity's cylinder is 1 unit wide / 2 units tall, so scale
        /// (0.15, 0.025, 0.15) gives a 0.15 m disc. The primitive's auto CapsuleCollider is destroyed so it can never
        /// shadow the valve's BoxCollider. Plus a hub cylinder (0.045, 0.045, 0.045) on the same axis. Both are layer 0
        /// (Default), no colliders, rust material (Kit_Metal_Rust.mat, fallback Ashford_Accent_Rust.mat).</summary>
        private static void BuildValveWheel(Transform valve, Ctx ctx)
        {
            Material rust = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Kit_Metal_Rust.mat");
            if (rust == null) rust = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Ashford_Accent_Rust.mat");
            if (rust == null)
            {
                ctx.notes.Add("StillValve_Wheel: no rust material found (Kit_Metal_Rust.mat / Ashford_Accent_Rust.mat) - wheel keeps the default material");
                Debug.LogWarning("[Wire] StillValve_Wheel: no rust material found - wheel keeps the default material");
            }

            GameObject wheel = BuildValveWheelPart(valve, "StillValve_Wheel", new Vector3(0.15f, 0.025f, 0.15f), rust);
            if (wheel == null)
            {
                ctx.notes.Add("StillValve_Wheel: CreatePrimitive(Cylinder) returned null - valve has no visible wheel");
                return;
            }
            BuildValveWheelPart(valve, "StillValve_Hub", new Vector3(0.045f, 0.045f, 0.045f), rust); // hub cap, optional
        }

        private static GameObject BuildValveWheelPart(Transform parent, string name, Vector3 localScale, Material mat)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            if (part == null) { Debug.LogWarning("[Wire] " + name + ": GameObject.CreatePrimitive(Cylinder) returned null - skipped"); return null; }
            part.name = name;
            Collider auto = part.GetComponent<Collider>();
            if (auto != null) UnityEngine.Object.DestroyImmediate(auto); // never let the primitive collider shadow the valve BoxCollider
            part.transform.SetParent(parent, false);
            part.transform.localPosition = Vector3.zero;
            part.transform.localRotation = Quaternion.Euler(0f, 0f, 90f); // cylinder axis (local Y) along X -> the disc faces the player
            part.transform.localScale = localScale;
            part.layer = 0;
            MeshRenderer mr = part.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                if (mat != null) mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            EditorUtility.SetDirty(part);
            return part;
        }

        // L2-05: GrowStation interactable proxy at the grow-room tray table (world = GrowRoomBuilder.GrowStationWorld =
        // (47.52, 0.97, 55.40); the grow room interior is world x 44.7..47.9, z 53.0..57.6, the tray bench x 47.22..47.82 /
        // z 54.6..56.2, the player stands in the aisle at x ~46.5 facing +X). BoxCollider 0.9 x 0.6 x 0.5, not a trigger,
        // layer 8 (Interactable) + GrowStationInteractable (Rocco L2-04; serialized defaults: seedId "seed_clone",
        // tonicId "bloom_tonic", productId "herb", careStack soil_tamp / uv_humidity / leaf_trim / jar_burp,
        // harvestUnits 4). Ashford only; the prop itself needs no collider on this layer.
        private static void BuildGrowStation(Transform parent, Ctx ctx)
        {
            GameObject go = ChildAt(parent, "GrowStation", GrowRoomBuilder.GrowStationWorld);
            go.layer = ctx.layer;
            BoxCollider box = Add<BoxCollider>(go, ctx);
            box.center = Vector3.zero;
            box.size = new Vector3(0.9f, 0.6f, 0.5f);
            box.isTrigger = false;
            EditorUtility.SetDirty(box);
            Add<GrowStationInteractable>(go, ctx);
        }

        // ============================================================================================ Leap 1 (L3/L4): scheme stations + property signs
        // SchemeStationInteractable: scheme / stationName / productId bound (minigameIds left empty = auto from
        // MinigameCatalog.ForScheme; bonusUnits 2, cooldownSeconds 15, minQuality 0.75, maxQuality 1.15 stay at their
        // serialized defaults). BoxCollider 1.0 x 1.0 x 0.8, not a trigger, layer 8. The prop (prefab instance of the
        // imported EFB, no collider, layer 0) is a child of the station object positioned next to it.
        private static GameObject BuildSchemeStation(Transform parent, Ctx ctx, string child, Vector3 pos, float yaw, string scheme, string stationName, string productId,
            string propKey, Vector3 propPos, float propYaw)
        {
            GameObject go = ChildAt(parent, child, pos, yaw);
            go.layer = ctx.layer;
            BoxCollider box = Add<BoxCollider>(go, ctx);
            box.center = Vector3.zero;
            box.size = new Vector3(1.0f, 1.0f, 0.8f);
            box.isTrigger = false;
            EditorUtility.SetDirty(box);
            SchemeStationInteractable station = Add<SchemeStationInteractable>(go, ctx);
            SetField(station, "scheme", scheme, ctx);
            SetField(station, "stationName", stationName, ctx);
            SetField(station, "productId", productId, ctx);

            GameObject model = null;
            if (string.IsNullOrEmpty(propKey)) return go; // Leap 2: stations without a scheme prop (Chop Bench)
            if (ctx.schemeModels != null) ctx.schemeModels.TryGetValue(propKey, out model);
            if (model == null)
            {
                ctx.notes.Add(child + ": scheme prop '" + propKey + "' not imported (SchemePropsBuilder) - prop skipped, station still works");
                Debug.LogWarning("[Wire] " + child + ": scheme prop '" + propKey + "' not imported - prop skipped");
            }
            else
            {
                GameObject prop = PrefabUtility.InstantiatePrefab(model, go.scene) as GameObject;
                if (prop != null)
                {
                    prop.name = propKey;
                    prop.transform.SetParent(go.transform, false);
                    prop.transform.position = propPos;
                    prop.transform.rotation = Quaternion.Euler(0f, propYaw, 0f);
                    prop.transform.localScale = Vector3.one;
                    prop.layer = 0;
                }
                else Debug.LogWarning("[Wire] " + child + ": could not instantiate scheme prop '" + propKey + "' - prop skipped");
            }
            return go;
        }

        // PropertySignInteractable: siteId bound; displayName "" and askPrice 0 stay at their serialized defaults (the
        // prompt / price come from the catalog: "Buy <name> - $<ask> dirty"). BoxCollider 0.45 x 0.60 x 0.25, layer 8.
        private static void BuildPropertySign(Transform parent, Ctx ctx, string child, Vector3 pos, float yaw, string siteId)
        {
            GameObject go = ChildAt(parent, child, pos, yaw);
            go.layer = ctx.layer;
            BoxCollider box = Add<BoxCollider>(go, ctx);
            box.center = Vector3.zero;
            box.size = new Vector3(0.45f, 0.60f, 0.25f);
            box.isTrigger = false;
            EditorUtility.SetDirty(box);
            PropertySignInteractable sign = Add<PropertySignInteractable>(go, ctx);
            SetField(sign, "siteId", siteId, ctx);
        }

        /// <summary>Leap 1 (L3) Ashford scheme fronts. Pack &amp; Card Shop in the gap x 58..62 between the hardware (x 58) and
        /// the car wash (x 62) - ground y 0, 0.5 m clear of the diner board posts (Signage, z 21.36..21.46); Vape Kiosk in
        /// the open strip east of the car wash (x 92..95, z 19..21: car wash obstacle ends x 90.3, lane B z 13.2..16.2,
        /// pumpjack x 100.3+). Props (front +Z): PackBin 0.96 x 0.73 x 1.59, VapeRack 0.68 x 0.49 x 1.77.</summary>
        private static void BuildAshfordLeap1(Transform interactables, Ctx ctx)
        {
            // Pack & Card Shop (ashford_pack_shop)
            BuildSchemeStation(interactables, ctx, "SchemeStation_Packs", new Vector3(59.70f, 0.75f, 19.20f), 0f,
                "PackOpening", "Pack Cutter", "packs", "Prop_Scheme_PackBin", new Vector3(60.35f, 0f, 20.20f), 0f);
            BuildPropertySign(interactables, ctx, "PropertySign_ashford_pack_shop", new Vector3(59.00f, 0.70f, 20.95f), 0f, "ashford_pack_shop");
            // Vape Kiosk (ashford_vape_kiosk)
            BuildSchemeStation(interactables, ctx, "SchemeStation_Vape", new Vector3(93.20f, 0.75f, 19.60f), 0f,
                "Vape", "Vape Counter", "pods", "Prop_Scheme_VapeRack", new Vector3(93.90f, 0f, 20.50f), 0f);
            BuildPropertySign(interactables, ctx, "PropertySign_ashford_vape_kiosk", new Vector3(92.60f, 0.70f, 21.20f), 0f, "ashford_vape_kiosk");
            Debug.Log("[Wire] Leap 1 Ashford: SchemeStation_Packs (59.70, 0.75, 19.20) + Prop_Scheme_PackBin (60.35, 0, 20.20) + PropertySign_ashford_pack_shop (59.00, 0.70, 20.95) in the gap x 58..62; SchemeStation_Vape (93.20, 0.75, 19.60) + Prop_Scheme_VapeRack (93.90, 0, 20.50) + PropertySign_ashford_vape_kiosk (92.60, 0.70, 21.20) east of the car wash");
        }

        /// <summary>Leap 1 (L4) Red Mesa scheme fronts (City B greybox, ground y 0): Card Room + Protection Racket in the
        /// gap x 62..66 between the hardware (x 62) and the Blue Lantern bar (x 66, west wall); VIP Lounge + Vape Kiosk in
        /// the open SE lot east of the bar (x 92.4..98.6, z 18.2..21.35: bar ends x 90, pumpjack x 100.6+, sidewalk z 22+).
        /// Props: CardTable 1.36 x 1.34 x 0.91, EnvelopeBox 0.84 x 0.56 x 1.04, VIPDoor 2.34 x 1.90 x 2.41, VapeRack
        /// 0.68 x 0.49 x 1.77.</summary>
        private static void BuildCityBLeap1(Transform interactables, Ctx ctx)
        {
            // Back-Room Card Room (redmesa_card_room) - gap south end
            BuildSchemeStation(interactables, ctx, "SchemeStation_CardRoom", new Vector3(63.35f, 0.75f, 19.30f), 0f,
                "Gambling", "Card Table", "chips", "Prop_Scheme_CardTable", new Vector3(64.35f, 0f, 20.50f), 0f);
            BuildPropertySign(interactables, ctx, "PropertySign_redmesa_card_room", new Vector3(63.30f, 0.70f, 20.95f), 0f, "redmesa_card_room");
            // Protection Racket (redmesa_protection) - gap north half
            BuildSchemeStation(interactables, ctx, "SchemeStation_Protection", new Vector3(63.35f, 0.75f, 10.60f), 0f,
                "Protection", "Collection Round", "envelopes", "Prop_Scheme_EnvelopeBox", new Vector3(64.20f, 0f, 11.40f), 0f);
            BuildPropertySign(interactables, ctx, "PropertySign_redmesa_protection", new Vector3(64.60f, 0.70f, 12.10f), 0f, "redmesa_protection");
            // VIP Lounge (redmesa_club) - SE lot east of the bar
            BuildSchemeStation(interactables, ctx, "SchemeStation_VIP", new Vector3(97.40f, 0.80f, 18.60f), 0f,
                "Brothel", "VIP Lounge", "tabs", "Prop_Scheme_VIPDoor", new Vector3(97.40f, 0f, 20.40f), 0f);
            BuildPropertySign(interactables, ctx, "PropertySign_redmesa_club", new Vector3(95.85f, 0.70f, 19.40f), 0f, "redmesa_club");
            // Vape Kiosk (redmesa_vape_kiosk) - SE lot west side
            BuildSchemeStation(interactables, ctx, "SchemeStation_VapeB", new Vector3(93.60f, 0.75f, 19.60f), 0f,
                "Vape", "Vape Counter", "pods", "Prop_Scheme_VapeRack", new Vector3(94.30f, 0f, 20.50f), 0f);
            BuildPropertySign(interactables, ctx, "PropertySign_redmesa_vape_kiosk", new Vector3(92.70f, 0.70f, 20.90f), 0f, "redmesa_vape_kiosk");
            Debug.Log("[Wire] Leap 1 Red Mesa: SchemeStation_CardRoom (63.35, 0.75, 19.30) + PropertySign_redmesa_card_room (63.30, 0.70, 20.95); SchemeStation_Protection (63.35, 0.75, 10.60) + PropertySign_redmesa_protection (64.60, 0.70, 12.10) in the gap x 62..66; SchemeStation_VIP (97.40, 0.80, 18.60) + PropertySign_redmesa_club (95.85, 0.70, 19.40); SchemeStation_VapeB (93.60, 0.75, 19.60) + PropertySign_redmesa_vape_kiosk (92.70, 0.70, 20.90) in the SE lot east of the bar");
        }

        // ============================================================================================ Leap 2 (L5/L6/L7): chop shop, lab bench, civic desks, boards, wiretap
        // Generic box interactable: BoxCollider (layer 8, not a trigger) first, then the component (Frankie's Leap 2
        // interactables are [RequireComponent(typeof(BoxCollider))]); returns the component so fields can be bound.
        private static T BuildBoxInteractable<T>(Transform parent, Ctx ctx, string child, Vector3 pos, float yaw, Vector3 boxSize) where T : Component
        {
            GameObject go = ChildAt(parent, child, pos, yaw);
            go.layer = ctx.layer;
            T c = Add<T>(go, ctx);
            BoxCollider box = go.GetComponent<BoxCollider>();
            if (box == null) box = Add<BoxCollider>(go, ctx);
            box.center = Vector3.zero;
            box.size = boxSize;
            box.isTrigger = false;
            EditorUtility.SetDirty(box);
            return c;
        }

        private static readonly string[] PillarIds = { "sheriff", "judge", "mayor", "union_boss" };

        private static void BuildAshfordLeap2(Transform interactables, Ctx ctx)
        {
            // Chop Shop east of the vape kiosk (open strip x 96..99, z 18..21; pumpjack skid x 101.6+)
            BuildSchemeStation(interactables, ctx, "SchemeStation_Chop", new Vector3(97.00f, 0.75f, 19.60f), 0f,
                "Contraband", "Chop Bench", "parts", "", Vector3.zero, 0f);
            BuildPropertySign(interactables, ctx, "PropertySign_ashford_chop_shop", new Vector3(95.90f, 0.70f, 20.95f), 0f, "ashford_chop_shop");
            // Lab Bench in front of the GrowRoom door (front wall z 52.85, door x 45.8..46.8)
            // Gate D audit Major A: moved east of the door (door x 45.8..46.8; wall outer face z 52.85; lane slab z < 51.5) - was (46.3, 51.7) overlapping Rosa + the door path
            LabBenchInteractable lab = BuildBoxInteractable<LabBenchInteractable>(interactables, ctx, "LabUpgrade", new Vector3(48.50f, 0.75f, 52.35f), 0f, new Vector3(0.9f, 1.0f, 0.5f));
            SetField(lab, "siteId", "ashford_grow", ctx);
            // N-05 (Lux / Nadia): world-labels-spec sec. 7 copy-table prompt overrides. Tokens checked against the real
            // interactable: LabBenchInteractable fills {cost} in promptUpgrade and {level} in promptMaxed ("Lab at max level
            // - Level {level}" -> "Lab at max level - Level 3"); "Upgrade the lab" has no tokens.
            SetField(lab, "promptUpgrade", WorldLabelPresets.LabBenchPromptUpgrade, ctx);
            SetField(lab, "promptMaxed", WorldLabelPresets.LabBenchPromptMaxed, ctx);
            // Gate D audit Major A: desks were at x 29.4..33.0 z 18.7 (sheriff inside the Spur x<=30, others blocking the alley
            // mouth). Now on the south sidewalk in front of the Spur (z 22..24; boxes z 22.75..23.25, 3 m apart, clear of the
            // Spur door x 26.6..27.7 and the street lamp at x 20 / z 24.85).
            float[] deskX = { 11.5f, 15.0f, 18.5f, 22.0f };
            for (int i = 0; i < PillarIds.Length; i++)
            {
                CivicDeskInteractable desk = BuildBoxInteractable<CivicDeskInteractable>(interactables, ctx, "CivicDesk_" + PillarIds[i], new Vector3(deskX[i], 0.75f, 23.00f), 180f, new Vector3(0.7f, 1.0f, 0.5f));
                SetField(desk, "cityId", "ashford", ctx);
                SetField(desk, "pillarId", PillarIds[i], ctx);
                SetField(desk, "promptBribe", WorldLabelPresets.CivicDeskPromptBribe, ctx);       // N-05: "Court the {name}" ({name}/{cost} filled by CivicDeskInteractable)
                SetField(desk, "promptInPocket", WorldLabelPresets.CivicDeskPromptInPocket, ctx); // Lux: built-in in-pocket prompt exceeded the 36-char pill cap
            }
            // Boards + wiretap on the hardware sidewalk (facade z 22.0, sidewalk z 22..24)
            ConvoyBoardInteractable convoy = BuildBoxInteractable<ConvoyBoardInteractable>(interactables, ctx, "ConvoyBoard", new Vector3(49.0f, 0.80f, 23.10f), 180f, new Vector3(1.0f, 1.1f, 0.4f));
            SetField(convoy, "promptDispatch", WorldLabelPresets.ConvoyBoardPrompt, ctx);
            MarketBoardInteractable market = BuildBoxInteractable<MarketBoardInteractable>(interactables, ctx, "MarketBoard", new Vector3(51.5f, 0.80f, 23.10f), 180f, new Vector3(1.0f, 1.1f, 0.4f));
            SetField(market, "cityId", "ashford", ctx);
            SetField(market, "prompt", WorldLabelPresets.MarketBoardPrompt, ctx);
            WiretapInteractable wire = BuildBoxInteractable<WiretapInteractable>(interactables, ctx, "Wiretap", new Vector3(54.0f, 0.80f, 23.10f), 180f, new Vector3(0.6f, 1.1f, 0.4f));
            SetField(wire, "cityId", "ashford", ctx);
            // N-05: sec. 7 prompt overrides ("Plant a wiretap" / "Check the wiretap"); {cost}/{duration}/{hours} are unused by these strings (WiretapInteractable supports them).
            SetField(wire, "promptPlace", WorldLabelPresets.WiretapPromptPlace, ctx);
            SetField(wire, "promptActive", WorldLabelPresets.WiretapPromptActive, ctx);
            Debug.Log("[Wire] Leap 2 Ashford: SchemeStation_Chop + PropertySign_ashford_chop_shop (97.0/19.6, 95.9,20.95), LabUpgrade (48.5,0.75,52.35), 4 civic desks (11.5..22.0,0.75,23.0), ConvoyBoard/MarketBoard/Wiretap (49/51.5/54,0.8,23.1)");
        }

        private static void BuildCityBLeap2(Transform interactables, Ctx ctx)
        {
            // Red Mesa Chop Shop in the gap x 62..66 between the Protection Racket (z 10.6) and the Card Room (z 19.3)
            BuildSchemeStation(interactables, ctx, "SchemeStation_ChopRoom", new Vector3(63.50f, 0.75f, 15.00f), 0f,
                "Contraband", "Chop Bench", "parts", "", Vector3.zero, 0f);
            BuildPropertySign(interactables, ctx, "PropertySign_redmesa_chop_shop", new Vector3(64.55f, 0.70f, 16.20f), 0f, "redmesa_chop_shop");
            // Civic desks + boards on the sidewalk in front of the Blue Lantern bar (x 66..90, facade z 22)
            float[] deskX = { 74.0f, 75.2f, 76.4f, 77.6f };
            for (int i = 0; i < PillarIds.Length; i++)
            {
                CivicDeskInteractable desk = BuildBoxInteractable<CivicDeskInteractable>(interactables, ctx, "CivicDesk_" + PillarIds[i], new Vector3(deskX[i], 0.75f, 23.00f), 180f, new Vector3(0.7f, 1.0f, 0.5f));
                SetField(desk, "cityId", "city_b", ctx);
                SetField(desk, "pillarId", PillarIds[i], ctx);
                SetField(desk, "promptBribe", WorldLabelPresets.CivicDeskPromptBribe, ctx);       // N-05: "Court the {name}"
                SetField(desk, "promptInPocket", WorldLabelPresets.CivicDeskPromptInPocket, ctx);
            }
            ConvoyBoardInteractable convoy = BuildBoxInteractable<ConvoyBoardInteractable>(interactables, ctx, "ConvoyBoard", new Vector3(81.0f, 0.80f, 23.20f), 180f, new Vector3(1.0f, 1.1f, 0.4f));
            SetField(convoy, "promptDispatch", WorldLabelPresets.ConvoyBoardPrompt, ctx);
            MarketBoardInteractable market = BuildBoxInteractable<MarketBoardInteractable>(interactables, ctx, "MarketBoard", new Vector3(83.5f, 0.80f, 23.20f), 180f, new Vector3(1.0f, 1.1f, 0.4f));
            SetField(market, "cityId", "city_b", ctx);
            SetField(market, "prompt", WorldLabelPresets.MarketBoardPrompt, ctx);
            WiretapInteractable wire = BuildBoxInteractable<WiretapInteractable>(interactables, ctx, "Wiretap", new Vector3(86.0f, 0.80f, 23.20f), 180f, new Vector3(0.6f, 1.1f, 0.4f));
            SetField(wire, "cityId", "city_b", ctx);
            SetField(wire, "promptPlace", WorldLabelPresets.WiretapPromptPlace, ctx);   // N-05
            SetField(wire, "promptActive", WorldLabelPresets.WiretapPromptActive, ctx); // N-05
            Debug.Log("[Wire] Leap 2 Red Mesa: SchemeStation_ChopRoom + PropertySign_redmesa_chop_shop (63.5,15.0 / 64.55,16.2), 4 civic desks (74.0..77.6,0.75,23.0), ConvoyBoard/MarketBoard/Wiretap (81/83.5/86,0.8,23.2)");
        }

        // ============================================================================================ Hands props (Wave A, L11): 20 props of
        // Resources/Props/Hands (Juno's set; imported by HandsPropsBuilder.EnsureImported -> ctx.handsModels) placed as scenery under
        // RuntimeRoot/Hands. Plain visual props: NO collider, NO interactable component yet (Frankie's TrashCollectorInteractable /
        // StashContainerInteractable come in a follow-up pass - the holders are named Hands_<Key> exactly as those scripts expect).
        // Each placement is a ChildAt holder "Hands_<Key>" (layer 0) with the imported FBX prefab instance "Prop_<...>" as its child at
        // local zero; the yaw sits on the holder (FBX front = +Z, origin = footprint centre, feet at y = 0). No ctx.components++ /
        // ctx.bound++ here (ChildAt and prefab instances are not Add<T> fields), so the wire summary counts do not change.
        private static GameObject BuildHandsProp(Transform parent, Ctx ctx, string key, Vector3 pos, float yaw)
        {
            GameObject model = null;
            if (ctx.handsModels != null) ctx.handsModels.TryGetValue(key, out model);
            string shortName = key.StartsWith("Prop_Hands_", StringComparison.Ordinal) ? key.Substring("Prop_Hands_".Length)
                : (key.StartsWith("Prop_Item_", StringComparison.Ordinal) ? key.Substring("Prop_Item_".Length) : key);
            string holderName = "Hands_" + shortName;
            if (model == null)
            {
                ctx.notes.Add(holderName + ": Hands prop '" + key + "' not imported (HandsPropsBuilder) - skipped");
                Debug.LogWarning("[Wire] " + holderName + ": Hands prop '" + key + "' not imported - skipped");
                return null;
            }
            GameObject holder = ChildAt(parent, holderName, pos, yaw);
            holder.layer = 0;
            GameObject prop = PrefabUtility.InstantiatePrefab(model, holder.scene) as GameObject;
            if (prop == null)
            {
                ctx.notes.Add(holderName + ": could not instantiate " + key);
                Debug.LogWarning("[Wire] " + holderName + ": could not instantiate Hands prop '" + key + "'");
                return holder;
            }
            prop.name = key;
            prop.transform.SetParent(holder.transform, false);
            prop.transform.localPosition = Vector3.zero;
            prop.transform.localRotation = Quaternion.identity;
            prop.transform.localScale = Vector3.one;
            prop.layer = 0;
            return holder;
        }

        /// <summary>Hands props (Wave A) in City_Ashford: 13 plain holders. Every prop stands on its floor (dust ground y 0,
        /// alley / Spur / walkway slab top 0.10, road asphalt top 0.03); AABBs below are the hands_props.json bounds in the
        /// FBX axis mapping (Unity local x = -bounds.x, z = -bounds.y; FBX z = -JSON y, front +Z) rotated by the yaw.
        /// Cleared against the greybox, dressing, signage, scheme stations, desks, boards, houses, grow room.
        ///   Grow-op yard (east and north of the GrowRoom shell x 44.55..48.05, z 52.85..57.75; lane A slab z 48.5..51.5;
        ///     first north-row house x >= 52.66; north boundary inner face z 59.70): ShroomChamber 0.34 m east of the
        ///     GrowRoom, LabOven 0.27 m west of the houses, GrowTent 1.62 m south of the boundary - station centres
        ///     3.29 / 4.45 / 4.54 m apart.
        ///   East row on the SE lot dust (lane B slab z 13.2..16.2, pumpjack z 8.3..11.7, House_36 z <= 13.2, south sidewalk
        ///     z 22..24, SchemeStation_Chop x 96.5..97.5 z 19.2..20.0): 4 stations 1.29-1.38 m north of the sidewalk,
        ///     2.20 m east of the chop station, centres 3.60 / 3.28 / 3.12 m apart, facing the sidewalk (yaw 0).
        ///   Alley (x 30..34, z 6..22; dumpster x 30.15..31.45 z 19.0..20.1; still crate z <= 13.25; Wet_Puddle_1 z <= 14.4):
        ///     TrashCollector 0.05 m from the Hardware west wall, 1.44 m east of the dumpster (1.44 m walk lane);
        ///     TrashBag 0.61 m from the Spur east wall, 0.16 m north of the dumpster.
        ///   Spur back room: StashLocker 0.15 m from the partition wall z 10.9 (x 20.19..20.81, wall runs x 6.2..24.0).
        ///   Spur bartender aisle: CashDrop 0.14 m in front of the back-bar cabinet (z 11.75), 1.92 m behind the counter
        ///     (z 14.2), 0.76 m east of the till (x 19.8..20.6).
        ///   Motel walkway: NoticeBoard 0.02 m off the front wall z 50.0 between room 5 window (x 27.4..28.6) and room 6
        ///     door (x 31.05..31.95), 2.16 m of walkway left.
        ///   Main Street: Sedan parked on the south kerb at the west end (yaw 270, facing west), 0.40 m off the kerb z 24,
        ///     2.98 m from the west road barrier, 7.49 m west of Wet_Puddle_2, clear of the Customer_Spawn_A (8, 37) crossing.
        /// </summary>
        private static void BuildAshfordHands(Transform hands, Ctx ctx)
        {
            BuildHandsProp(hands, ctx, "Prop_Hands_ShroomChamber", new Vector3(48.70f, 0f, 53.50f), 180f);    // x 48.39..49.01, z 53.16..53.73
            BuildHandsProp(hands, ctx, "Prop_Hands_LabOven", new Vector3(51.90f, 0f, 53.50f), 180f);          // x 51.59..52.39, z 53.01..53.76
            BuildHandsProp(hands, ctx, "Prop_Hands_GrowTent", new Vector3(50.30f, 0f, 57.60f), 180f);         // x 49.83..50.80, z 57.12..58.08
            BuildHandsProp(hands, ctx, "Prop_Hands_ChemStation", new Vector3(100.40f, 0f, 20.35f), 0f);       // x 99.70..101.10, z 20.04..20.66
            BuildHandsProp(hands, ctx, "Prop_Hands_ShatterBench", new Vector3(104.00f, 0f, 20.40f), 0f);      // x 103.45..104.55, z 20.12..20.68
            BuildHandsProp(hands, ctx, "Prop_Hands_SoakVat", new Vector3(107.30f, 0f, 20.30f), 0f);           // x 106.92..107.64, z 19.97..20.71
            BuildHandsProp(hands, ctx, "Prop_Hands_Press", new Vector3(110.40f, 0f, 20.40f), 0f);             // x 110.12..110.68, z 20.18..20.62
            BuildHandsProp(hands, ctx, "Prop_Hands_TrashCollector", new Vector3(33.42f, 0.10f, 19.55f), 0f);   // x 32.89..33.95, z 19.17..19.96
            BuildHandsProp(hands, ctx, "Prop_Hands_TrashBag", new Vector3(30.90f, 0.10f, 20.55f), 0f);        // x 30.61..31.21, z 20.26..20.84
            BuildHandsProp(hands, ctx, "Prop_Hands_StashLocker", new Vector3(20.50f, 0.10f, 10.45f), 180f);   // x 20.19..20.81, z 10.12..10.75
            BuildHandsProp(hands, ctx, "Prop_Hands_CashDrop", new Vector3(21.60f, 0.10f, 12.10f), 180f);      // x 21.36..21.84, z 11.89..12.28
            BuildHandsProp(hands, ctx, "Prop_Hands_NoticeBoard", new Vector3(29.40f, 0.10f, 49.75f), 180f);   // x 28.84..29.96, z 49.56..49.98
            BuildHandsProp(hands, ctx, "Prop_Hands_Sedan", new Vector3(5.50f, 0.03f, 25.40f), 270f);          // x 3.28..7.91, z 24.40..26.40
            AttachHandsInteractables(hands, ctx, "ashford");
            AttachExtraStashes(hands, ctx, "ashford"); // System 6: room / trunk / warehouse stash containers (locker is attached above)
            AttachProductionStations(hands, ctx); // Wave A2: 7 production stations (GrowTent, ShroomChamber, ChemStation, LabOven, ShatterBench, SoakVat, Press)
            Debug.Log("[Wire] Hands Ashford: 13 props under RuntimeRoot/Hands - grow yard ShroomChamber (48.70, 0, 53.50) / LabOven (51.90, 0, 53.50) / GrowTent (50.30, 0, 57.60); east row ChemStation (100.40, 0, 20.35) / ShatterBench (104.00, 0, 20.40) / SoakVat (107.30, 0, 20.30) / Press (110.40, 0, 20.40); alley TrashCollector (33.42, 0.10, 19.55) / TrashBag (30.90, 0.10, 20.55); Spur StashLocker (20.50, 0.10, 10.45) / CashDrop (21.60, 0.10, 12.10); motel walkway NoticeBoard (29.40, 0.10, 49.75); street Sedan (5.50, 0.03, 25.40)");
        }

        /// <summary>Hands props (Wave A) in City_B (Red Mesa): 5 plain holders on the alley / Blue Lantern / motel walkway
        /// (floors: alley + interior slab top 0.10). Cleared against the city's greybox, scheme stations, desks, boards.
        ///   Alley (x 34..38, z 6..22; dumpster x 34.15..35.45 z 19.0..20.1; still crate z <= 13.25; workbench x 34.15..34.75
        ///     z 10.4..13.2; poster x 33.98..34.02 z 14.8..16.0): TrashCollector 0.05 m from the Hardware west wall, 1.44 m
        ///     east of the dumpster; TrashBag 0.61 m from the storefront east wall, 0.16 m north of the dumpster; ChemStation
        ///     against the Hardware west wall facing into the alley (yaw 270), 2.35 m south of the still crate (2.00 m in z /
        ///     2.75 m diagonal north-east of the dumpster; 3.33 m walk lane to the west wall).
        ///   Blue Lantern back room: StashLocker 0.15 m from the partition wall z 10.9 (partition runs x 68.5..89.75 there).
        ///   Motel walkway: NoticeBoard 0.02 m off the front wall z 50.0 between room 3 window (x 83.4..84.6) and room 4
        ///     door (x 87.05..87.95), 2.16 m of walkway left.
        /// </summary>
        private static void BuildCityBHands(Transform hands, Ctx ctx)
        {
            BuildHandsProp(hands, ctx, "Prop_Hands_TrashCollector", new Vector3(37.42f, 0.10f, 19.55f), 0f);   // x 36.89..37.95, z 19.17..19.96
            BuildHandsProp(hands, ctx, "Prop_Hands_TrashBag", new Vector3(34.90f, 0.10f, 20.55f), 0f);        // x 34.62..35.22, z 20.26..20.84
            BuildHandsProp(hands, ctx, "Prop_Hands_ChemStation", new Vector3(37.64f, 0.10f, 16.30f), 270f);   // x 37.33..37.95, z 15.60..17.00
            BuildHandsProp(hands, ctx, "Prop_Hands_StashLocker", new Vector3(80.50f, 0.10f, 10.45f), 180f);   // x 80.19..80.81, z 10.12..10.75
            BuildHandsProp(hands, ctx, "Prop_Hands_NoticeBoard", new Vector3(85.90f, 0.10f, 49.75f), 180f);   // x 85.34..86.46, z 49.56..49.98
            AttachHandsInteractables(hands, ctx, "city_b");
            AttachExtraStashes(hands, ctx, "city_b"); // System 6: room stash container (locker is attached above; no trunk / warehouse in City_B)
            Debug.Log("[Wire] Hands Red Mesa: 5 props under RuntimeRoot/Hands - alley TrashCollector (37.42, 0.10, 19.55) / TrashBag (34.90, 0.10, 20.55) / ChemStation (37.64, 0.10, 16.30); Blue Lantern back room StashLocker (80.50, 0.10, 10.45); motel walkway NoticeBoard (85.90, 0.10, 49.75)");
        }

        /// <summary>Hands Wave A interactables (Frankie's TrashCollectorInteractable / StashContainerInteractable) on the placed
        /// holders RuntimeRoot/Hands/Hands_TrashCollector and Hands_StashLocker, + their WorldLabelPresets.Hands labels.
        /// City-wide trash collection (siteId empty, cityId set); stash kind "locker" (stash created on first Interact).</summary>
        private static void AttachHandsInteractables(Transform hands, Ctx ctx, string cityId)
        {
            Transform trash = hands.Find("Hands_TrashCollector");
            if (trash != null)
            {
                trash.gameObject.layer = ctx.layer;
                TrashCollectorInteractable tc = Add<TrashCollectorInteractable>(trash.gameObject, ctx);
                BoxCollider tb = trash.GetComponent<BoxCollider>();
                if (tb == null) tb = Add<BoxCollider>(trash.gameObject, ctx);
                tb.center = new Vector3(0f, 0.6f, 0f);
                tb.size = new Vector3(1.06f, 1.2f, 0.8f);
                tb.isTrigger = false;
                EditorUtility.SetDirty(tb);
                SetField(tc, "cityId", cityId, ctx);
                WorldLabelPresets.Copy ct = WorldLabelPresets.Hands("trash_collector");
                TagLabel(ctx, "Hands/Hands_TrashCollector", ct.Title, ct.Subtitle);
            }
            else ctx.notes.Add("Hands_TrashCollector holder not found - trash interactable skipped");

            Transform locker = hands.Find("Hands_StashLocker");
            if (locker != null)
            {
                locker.gameObject.layer = ctx.layer;
                StashContainerInteractable sc = Add<StashContainerInteractable>(locker.gameObject, ctx);
                BoxCollider sb = locker.GetComponent<BoxCollider>();
                if (sb == null) sb = Add<BoxCollider>(locker.gameObject, ctx);
                sb.center = new Vector3(0f, 0.6f, 0f);
                sb.size = new Vector3(0.7f, 1.2f, 0.7f);
                sb.isTrigger = false;
                EditorUtility.SetDirty(sb);
                SetField(sc, "cityId", cityId, ctx);
                SetField(sc, "kind", "locker", ctx);
                WorldLabelPresets.Copy cs = WorldLabelPresets.Hands("stash_locker");
                TagLabel(ctx, "Hands/Hands_StashLocker", cs.Title, cs.Subtitle);
            }
            else ctx.notes.Add("Hands_StashLocker holder not found - stash interactable skipped");
        }

        /// <summary>Hands Wave A2 production stations (Frankie's ProductionStationInteractable) on the 7 placed station
        /// holders in Ashford + their WorldLabelPresets.Hands labels. Site/line/stage map from Frankie's workbook:
        /// GrowTent -> ashford_grow/bud (tend water); ShroomChamber -> ashford_shroom_cellar/shroom (mist); ChemStation ->
        /// ashford_kitchen_lab/elixir stage 0 (heat); LabOven -> elixir stage 1 (heat); ShatterBench -> elixir stages 2-3
        /// (vent); SoakVat -> ashford_press_room/block stage 0 (water); BrickPress (Hands_Press) -> block stages 1-3 (heat).</summary>
        private static void AttachProductionStation(Transform hands, Ctx ctx, string holder, string siteId, string lineId,
            int stageIndex, int stageIndexEnd, string tendKind, string labelKey, Vector3 boxSize)
        {
            Transform t = hands.Find(holder);
            if (t == null)
            {
                ctx.notes.Add(holder + " holder not found - production station skipped");
                return;
            }
            t.gameObject.layer = ctx.layer;
            ProductionStationInteractable st = Add<ProductionStationInteractable>(t.gameObject, ctx);
            BoxCollider box = t.GetComponent<BoxCollider>();
            if (box == null) box = Add<BoxCollider>(t.gameObject, ctx);
            box.center = new Vector3(0f, boxSize.y * 0.5f, 0f);
            box.size = boxSize;
            box.isTrigger = false;
            EditorUtility.SetDirty(box);
            SetField(st, "siteId", siteId, ctx);
            SetField(st, "lineId", lineId, ctx);
            if (stageIndex >= 0) SetField(st, "stageIndex", stageIndex, ctx);
            if (stageIndexEnd >= 0) SetField(st, "stageIndexEnd", stageIndexEnd, ctx);
            if (!string.IsNullOrEmpty(tendKind)) SetField(st, "tendKind", tendKind, ctx);
            WorldLabelPresets.Copy c = WorldLabelPresets.Hands(labelKey);
            TagLabel(ctx, "Hands/" + holder, c.Title, c.Subtitle);
        }

        private static void AttachProductionStations(Transform hands, Ctx ctx)
        {
            AttachProductionStation(hands, ctx, "Hands_GrowTent", "ashford_grow", "bud", -1, -1, "water", "grow_tent", new Vector3(1.4f, 2.0f, 1.0f));
            AttachProductionStation(hands, ctx, "Hands_ShroomChamber", "ashford_shroom_cellar", "shroom", -1, -1, "mist", "shroom_chamber", new Vector3(1.2f, 1.6f, 1.0f));
            AttachProductionStation(hands, ctx, "Hands_ChemStation", "ashford_kitchen_lab", "elixir", 0, -1, "heat", "chem_station", new Vector3(1.2f, 1.0f, 0.6f));
            AttachProductionStation(hands, ctx, "Hands_LabOven", "ashford_kitchen_lab", "elixir", 1, -1, "heat", "lab_oven", new Vector3(0.8f, 0.8f, 0.7f));
            AttachProductionStation(hands, ctx, "Hands_ShatterBench", "ashford_kitchen_lab", "elixir", 2, 3, "vent", "shatter_bench", new Vector3(1.4f, 0.9f, 0.7f));
            AttachProductionStation(hands, ctx, "Hands_SoakVat", "ashford_press_room", "block", 0, -1, "water", "soak_vat", new Vector3(1.2f, 1.0f, 1.2f));
            AttachProductionStation(hands, ctx, "Hands_Press", "ashford_press_room", "block", 1, 3, "heat", "brick_press", new Vector3(0.9f, 1.2f, 0.9f));
        }

        // ============================================================================================ System 6: stash kinds
        // (complete the stash kinds in the scenes: room / trunk / warehouse; AttachHandsInteractables above attaches the two
        // "locker" holders). Each container = Frankie's StashContainerInteractable on a non-trigger BoxCollider (layer 8) +
        // a WorldTitleTag from WorldLabelPresets.Hands(...). stashId / productId stay "" (the script creates the stash via
        // TryCreateStash(cityId, kind) on first Interact; kind "warehouse" is gated 18:00-21:00 by IsWarehouseOpenNow).
        private const string StashLockerModelKey = "Prop_Hands_StashLocker";

        /// <summary>Stash holder "Hands_<name>" (ChildAt, layer 0) with the imported Prop_Hands_StashLocker model as its
        /// child (local zero; visualScale on the prefab instance only, so the holder's BoxCollider stays in metres).
        /// Missing model: note + warning, the holder is still created so the interactable / label can attach.</summary>
        private static GameObject BuildStashHolder(Transform parent, Ctx ctx, string holderName, Vector3 pos, float yaw, float visualScale)
        {
            GameObject model = null;
            if (ctx.handsModels != null) ctx.handsModels.TryGetValue(StashLockerModelKey, out model);
            GameObject holder = ChildAt(parent, holderName, pos, yaw);
            holder.layer = 0;
            GameObject prop = model != null ? PrefabUtility.InstantiatePrefab(model, holder.scene) as GameObject : null;
            if (prop == null)
            {
                ctx.notes.Add(holderName + ": " + StashLockerModelKey + " not imported (HandsPropsBuilder) - visual skipped");
                Debug.LogWarning("[Wire] " + holderName + ": " + StashLockerModelKey + " not imported - visual skipped");
                return holder;
            }
            prop.name = StashLockerModelKey;
            prop.transform.SetParent(holder.transform, false);
            prop.transform.localPosition = Vector3.zero;
            prop.transform.localRotation = Quaternion.identity;
            prop.transform.localScale = new Vector3(visualScale, visualScale, visualScale);
            prop.layer = 0;
            return holder;
        }

        /// <summary>Stash container on a holder: layer 8, non-trigger BoxCollider (boxCenter / boxSize in the holder's local
        /// frame), StashContainerInteractable with cityId + kind (stashId / productId stay ""), WorldTitleTag from
        /// WorldLabelPresets.Hands(labelKey) at RuntimeRoot/labelPath. Per container: +2 components (StashContainerInteractable
        /// + WorldTitleTag), +2 bound fields (cityId, kind), +1 label.</summary>
        private static void AttachStashContainer(Transform holder, Ctx ctx, string cityId, string kind, string labelKey, string labelPath, Vector3 boxCenter, Vector3 boxSize)
        {
            if (holder == null) { ctx.notes.Add(labelPath + " holder not found - " + kind + " stash skipped"); return; }
            holder.gameObject.layer = ctx.layer;
            StashContainerInteractable sc = Add<StashContainerInteractable>(holder.gameObject, ctx);
            BoxCollider box = holder.GetComponent<BoxCollider>();
            if (box == null) box = Add<BoxCollider>(holder.gameObject, ctx);
            box.center = boxCenter;
            box.size = boxSize;
            box.isTrigger = false;
            EditorUtility.SetDirty(box);
            SetField(sc, "cityId", cityId, ctx);
            SetField(sc, "kind", kind, ctx);
            WorldLabelPresets.Copy c = WorldLabelPresets.Hands(labelKey);
            TagLabel(ctx, labelPath, c.Title, c.Subtitle);
        }

        /// <summary>System 6: the stash kinds that have no locker holder yet - room / trunk / warehouse. Called after
        /// AttachHandsInteractables. Ashford: Hands_RoomStash in Motel room 8 (the player's / HQ room: interior x 39.1..43.8,
        /// z 50.2..55.8, back-east corner at 43.15, 0.10, 55.40), Hands_Trunk under Hands_Sedan at the open boot (sedan
        /// local (0, 0.95, -1.80) = world 7.30, 0.98, 25.40), Hands_WarehouseStash on the SE lot east of the Press
        /// (114.60, 0, 19.50). City_B: Hands_RoomStash in Motel room 1 (the player's / HQ room: interior x 70.2..74.9,
        /// z 50.2..55.8, back-west corner at 70.65, 0.10, 55.40). AABBs / clearances: docs/art/scene-wiring.md sec. 4p.</summary>
        private static void AttachExtraStashes(Transform hands, Ctx ctx, string cityId)
        {
            bool ashford = cityId == "ashford";
            // Room stash: the locker model scaled 0.8 (0.50 x 0.51 x 1.01 m) against the HQ room's back wall, yaw 180
            // (front -Z, into the room); collider 0.5 x 1.0 x 0.45.
            Vector3 roomPos = ashford ? new Vector3(43.15f, 0.10f, 55.40f) : new Vector3(70.65f, 0.10f, 55.40f);
            GameObject roomStash = BuildStashHolder(hands, ctx, "Hands_RoomStash", roomPos, 180f, 0.8f);
            AttachStashContainer(roomStash.transform, ctx, cityId, "room", "room_stash", "Hands/Hands_RoomStash",
                new Vector3(0f, 0.5f, 0f), new Vector3(0.5f, 1.0f, 0.45f));

            if (ashford)
            {
                // Trunk: empty holder under Hands_Sedan. The boot is at the sedan's local -Z (front +Z; FBX vertices scanned:
                // z = -JSON y -> trunk well local z -2.07..-1.25, open lid to -2.41); at yaw 270 the front points world -X,
                // so the trunk is the car's east end. Holder local (0, 0.95, -1.80) = world (7.30, 0.98, 25.40); box
                // 0.9 x 0.5 x 0.5 -> world x 7.05..7.55, y 0.73..1.23, z 24.95..25.85 (inside the sedan AABB x 3.28..7.91,
                // z 24.40..26.40).
                Transform sedan = hands.Find("Hands_Sedan");
                Transform trunk = null;
                if (sedan != null)
                {
                    GameObject t = Child(sedan, "Hands_Trunk");
                    t.transform.localPosition = new Vector3(0f, 0.95f, -1.80f);
                    t.layer = 0;
                    trunk = t.transform;
                }
                AttachStashContainer(trunk, ctx, cityId, "trunk", "trunk", "Hands/Hands_Sedan/Hands_Trunk",
                    Vector3.zero, new Vector3(0.9f, 0.5f, 0.5f));

                // System 9 runtime (Frankie, H-27): the sedan body is interactable (fuel / drive panel, VehicleInteractable).
                // Body box excludes the boot AABB (local z ~ -1.8) so Hands_Trunk's child collider stays the first raycast hit.
                if (sedan != null)
                {
                    sedan.gameObject.layer = ctx.layer;
                    Add<VehicleInteractable>(sedan.gameObject, ctx);
                    BoxCollider bodyBox = sedan.GetComponent<BoxCollider>();
                    if (bodyBox == null) bodyBox = Add<BoxCollider>(sedan.gameObject, ctx);
                    bodyBox.center = new Vector3(0f, 0.80f, 0.36f);
                    bodyBox.size = new Vector3(2.0f, 1.5f, 3.7f);
                    bodyBox.isTrigger = false;
                    ctx.notes.Add("VehicleInteractable + body BoxCollider on Hands_Sedan (layer " + ctx.layer + ", center (0,0.80,0.36), size (2.0,1.5,3.7); boot box untouched)");
                }

                // Warehouse stash: full-size locker on the SE lot east of the Press production row (yaw 0, facing the
                // south sidewalk); collider 0.7 x 1.2 x 0.7.
                GameObject warehouse = BuildStashHolder(hands, ctx, "Hands_WarehouseStash", new Vector3(114.60f, 0f, 19.50f), 0f, 1.0f);
                AttachStashContainer(warehouse.transform, ctx, cityId, "warehouse", "warehouse_stash", "Hands/Hands_WarehouseStash",
                    new Vector3(0f, 0.6f, 0f), new Vector3(0.7f, 1.2f, 0.7f));
            }

            Debug.Log("[Wire] Hands stashes " + ctx.sceneName + ": " + (ashford
                ? "Hands_RoomStash (43.15, 0.10, 55.40), Hands_Sedan/Hands_Trunk (7.30, 0.98, 25.40), Hands_WarehouseStash (114.60, 0, 19.50)"
                : "Hands_RoomStash (70.65, 0.10, 55.40)")
                + " - kind room" + (ashford ? "/trunk/warehouse" : "") + ", cityId " + cityId + "; locker unchanged");
        }

        private static SalePoint BuildSalePoint(Transform parent, Ctx ctx)
        {
            Vector3 spot = AnchorPos("Spur_SaleCounter", new Vector3(21.0f, 0.10f, 16.3f), ctx);
            GameObject go = ChildAt(parent, "SalePoint", spot);
            Transform q1 = ChildAt(go.transform, "QueueSlot_1", spot + new Vector3(0.0f, 0f, 0.7f)).transform;
            Transform q2 = ChildAt(go.transform, "QueueSlot_2", spot + new Vector3(-0.8f, 0f, 1.3f)).transform;
            Transform q3 = ChildAt(go.transform, "QueueSlot_3", spot + new Vector3(0.8f, 0f, 1.3f)).transform;
            Transform serve = ChildAt(go.transform, "ServePoint", spot + new Vector3(0f, 0f, -0.7f)).transform;
            SalePoint sp = Add<SalePoint>(go, ctx);
            SetField(sp, "queueSlots", new Transform[] { q1, q2, q3 }, ctx);
            SetField(sp, "servePoint", serve, ctx);
            SetField(sp, "autoServe", true, ctx);
            return sp;
        }

        private static SaleCounterInteractable BuildSaleCounter(Transform parent, SalePoint salePoint, Ctx ctx)
        {
            Vector3 spot = AnchorPos("Spur_SaleCounter", new Vector3(21.0f, 0.10f, 16.3f), ctx) + new Vector3(0f, 1.0f, -1.3f);
            GameObject go = ChildAt(parent, "SaleCounter", spot);
            go.layer = ctx.layer;
            BoxCollider box = Add<BoxCollider>(go, ctx);
            box.center = Vector3.zero;
            box.size = new Vector3(1.6f, 0.4f, 0.8f);
            EditorUtility.SetDirty(box);
            SaleCounterInteractable counter = Add<SaleCounterInteractable>(go, ctx);
            SetField(counter, "salePoint", salePoint, ctx);
            AudioSource src = Add<AudioSource>(go, ctx);
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 1f;
            SetField(counter, "audioSource", src, ctx);
            SetField(counter, "soldClip", LoadClip("SFX_CashRegister.wav", ctx), ctx);
            return counter;
        }

        private static void BuildBed(Transform parent, Ctx ctx)
        {
            Vector3 spot = AnchorPos("Motel_Bed", new Vector3(39.8f, 0.62f, 54.4f), ctx);
            GameObject go = ChildAt(parent, "Bed", spot);
            go.layer = ctx.layer;
            BoxCollider box = Add<BoxCollider>(go, ctx);
            box.center = Vector3.zero;
            box.size = new Vector3(1.1f, 0.4f, 2.2f);
            EditorUtility.SetDirty(box);
            Add<BedInteractable>(go, ctx); // promptText stays at its default "Sleep until 07:00 - save"
        }

        private static void BuildHardwareCounter(Transform parent, Ctx ctx)
        {
            // 0.90 m below the counter top, 1.55 m south of the standing spot (Hardware_Counter anchor).
            Vector3 spot = AnchorPos("Hardware_Counter", new Vector3(46.0f, 0.10f, 12.1f), ctx) + new Vector3(0f, 0.90f, -1.55f);
            GameObject go = ChildAt(parent, "HardwareCounter", spot);
            go.layer = ctx.layer;
            BoxCollider box = Add<BoxCollider>(go, ctx);
            box.center = Vector3.zero;
            box.size = new Vector3(10.0f, 0.5f, 0.9f);
            EditorUtility.SetDirty(box);
            // Defaults: productId "" = the catalog default base product, quality 1.0, offerBaseBottle true,
            // ingredientIds empty = every ingredient in catalog order (ShopCounterInteractable.TryBuildOffers).
            Add<ShopCounterInteractable>(go, ctx);
        }

        private static Transform BuildCrate(Transform parent, Ctx ctx)
        {
            Vector3 spot = AnchorPos("Spur_BackRoomCrate", new Vector3(24.5f, 0.10f, 7.0f), ctx) + new Vector3(0f, 0.45f, -1.5f);
            GameObject go = ChildAt(parent, "BackRoomCrate", spot);
            go.layer = ctx.layer;
            BoxCollider box = Add<BoxCollider>(go, ctx);
            box.center = Vector3.zero;
            box.size = new Vector3(1.0f, 0.8f, 1.0f);
            EditorUtility.SetDirty(box);
            Add<BackRoomCrateInteractable>(go, ctx); // cityId "" = the player's current city
            return go.transform;
        }

        // ============================================================================================ npcs
        private static void BuildNpcs(Ctx ctx, Transform crate, out DialogueRunner darleneRunner, out DialogueRunner randyRunner)
        {
            Transform npcs = Child(ctx.root, "Npcs").transform;
            darleneRunner = BuildNpc(npcs, ctx, "Darlene",
                AnchorPos("Spur_DarlenePoint", new Vector3(14.3f, 0.10f, 8.6f), ctx),
                ctx.dialogue ? "recruit_darlene" : null, ctx.dialogue ? "darlene" : null, "Darlene",
                NpcCharacterPreset.Darlene);
            if (darleneRunner != null)
            {
                // Darlene plays the back-room loop between her rest point (here) and the crate.
                WorkerBrain worker = darleneRunner.gameObject.GetComponent<WorkerBrain>();
                if (worker == null) worker = Add<WorkerBrain>(darleneRunner.gameObject, ctx);
                SetField(worker, "restPoint", darleneRunner.transform, ctx);
                SetField(worker, "workPoint", crate, ctx);
            }
            randyRunner = BuildNpc(npcs, ctx, "Randy",
                AnchorPos("Spur_RandyPoint", new Vector3(17.0f, 0.10f, 13.4f), ctx),
                ctx.dialogue ? "buy_the_spur" : null, ctx.dialogue ? "ashford_spur" : null, "Randy",
                NpcCharacterPreset.Randy);
            BuildNpc(npcs, ctx, "Shopkeeper",
                AnchorPos("Hardware_NpcPoint", new Vector3(46.0f, 0.10f, 9.5f), ctx),
                null, null, "", NpcCharacterPreset.Shopkeeper);
            if (ctx.dialogue)
            {
                // L2-05: Rosa the Botanist at the grow-room doorway (world = GrowRoomBuilder.RosaWorld = (46.30, 0.02,
                // 52.10), outside the door, yaw 180 facing the lane). Presenter preset Botanist (NpcCharacterPresenter
                // spawns CharacterAssembler.SpawnBotanist at Awake); DialogueRunner tree "recruit_rosa", target "rosa".
                BuildNpc(npcs, ctx, "Rosa", GrowRoomBuilder.RosaWorld,
                    "recruit_rosa", "rosa", "Rosa", BotanistPreset(), GrowRoomBuilder.RosaYaw);
                // Leap 1 (L3): scheme recruits - custom-recipe Customer bodies (NpcCharacterPresenter.useCustomRecipe =
                // true + customArchetype Customer / customSeed / customDisplayName / customHeight) + DialogueRunner
                // recruit_<id> / targetId <id>. Positions: June beside the Pack Cutter station at the pack shop
                // (gap x 58..62), Lena beside the Vape Counter east of the car wash (strip x 92..95, z 19..21).
                BuildCustomNpc(npcs, ctx, "June", new Vector3(58.90f, 0f, 20.30f), 15f, 25, "June", 1.64f, "recruit_june", "june");
                BuildCustomNpc(npcs, ctx, "Lena", new Vector3(92.30f, 0f, 20.40f), 10f, 5, "Lena", 1.66f, "recruit_lena", "lena");
            }
            else
            {
                // Leap 1 (L4): Red Mesa recruits (Mick at the Card Room front in the gap x 62..66, Tobias at the
                // Protection Racket round, Vivian in front of the VIP Lounge station in the SE lot).
                BuildCustomNpc(npcs, ctx, "Mick", new Vector3(62.80f, 0f, 20.10f), 0f, 14, "Mick", 1.78f, "recruit_mick", "mick");
                BuildCustomNpc(npcs, ctx, "Tobias", new Vector3(62.85f, 0f, 11.90f), 0f, 12, "Tobias", 1.92f, "recruit_tobias", "tobias");
                BuildCustomNpc(npcs, ctx, "Vivian", new Vector3(95.40f, 0f, 18.60f), 0f, 41, "Vivian", 1.68f, "recruit_vivian", "vivian");
            }
        }

        /// <summary>Leap 1 recruit: CapsuleCollider (r 0.3, h 1.7) on the Interactable layer + NpcCharacterPresenter in
        /// custom-recipe mode (useCustomRecipe true, customArchetype Customer, customSeed, customDisplayName, customHeight
        /// -> NpcCharacterPresenter.ConfigureCustom) + DialogueRunner (treeId recruit_&lt;id&gt;, targetId &lt;id&gt;,
        /// displayName). 3 components, 8 bound fields.</summary>
        private static DialogueRunner BuildCustomNpc(Transform parent, Ctx ctx, string name, Vector3 pos, float yaw, int seed, string displayName, float height, string treeId, string targetId)
        {
            GameObject go = ChildAt(parent, name, pos, yaw);
            go.layer = ctx.layer;

            CapsuleCollider capsule = Add<CapsuleCollider>(go, ctx);
            capsule.radius = 0.3f;
            capsule.height = 1.7f;
            capsule.center = new Vector3(0f, 0.85f, 0f);
            capsule.direction = 1; // Y axis
            EditorUtility.SetDirty(capsule);

            NpcCharacterPresenter presenter = Add<NpcCharacterPresenter>(go, ctx);
            SetField(presenter, "useCustomRecipe", true, ctx);
            SetField(presenter, "customArchetype", Underlord.Gameplay.Characters.CharacterArchetype.Customer, ctx);
            SetField(presenter, "customSeed", seed, ctx);
            SetField(presenter, "customDisplayName", displayName, ctx);
            SetField(presenter, "customHeight", height, ctx);

            DialogueRunner runner = Add<DialogueRunner>(go, ctx);
            SetField(runner, "treeId", treeId, ctx);
            SetField(runner, "targetId", targetId, ctx);
            SetField(runner, "displayName", displayName, ctx);
            return runner;
        }

        /// <summary>NpcCharacterPreset.Botanist (= 3) resolved by name: the serialized int 3 is identical, and the Editor
        /// assembly also compiles against a UL.Gameplay.dll that predates the enum member (Darlene 0, Randy 1,
        /// Shopkeeper 2, Botanist 3).</summary>
        private static object BotanistPreset()
        {
            Type t = typeof(NpcCharacterPreset);
            if (Enum.IsDefined(t, "Botanist")) return Enum.Parse(t, "Botanist");
            return 3;
        }

        private static DialogueRunner BuildNpc(Transform parent, Ctx ctx, string name, Vector3 pos, string treeId, string targetId, string displayName, object preset, float yaw = 0f)
        {
            GameObject go = ChildAt(parent, name, pos, yaw);
            go.layer = ctx.layer;

            // Capsule proxy on the Interactable layer (feet at the anchor): the 3 m prompt ray hits the root and
            // PlayerInteractor.GetComponentInParent<IInteractable>() finds the DialogueRunner. NpcCharacterPresenter
            // also spawns the preset body (with its own child capsule) at runtime; this root capsule works before that.
            CapsuleCollider capsule = Add<CapsuleCollider>(go, ctx);
            capsule.radius = 0.3f;
            capsule.height = 1.7f;
            capsule.center = new Vector3(0f, 0.85f, 0f);
            capsule.direction = 1; // Y axis
            EditorUtility.SetDirty(capsule);

            NpcCharacterPresenter presenter = Add<NpcCharacterPresenter>(go, ctx);
            SetField(presenter, "preset", preset, ctx);

            if (string.IsNullOrEmpty(treeId)) return null;
            DialogueRunner runner = Add<DialogueRunner>(go, ctx);
            SetField(runner, "treeId", treeId, ctx);
            SetField(runner, "targetId", targetId, ctx);
            SetField(runner, "displayName", displayName, ctx);
            // contextCityId "" = player's current city; promptText "Talk to {name}"; doneMessage default.
            return runner;
        }

        // ============================================================================================ sites
        private static List<BusinessSite> BuildSites(Ctx ctx, string[] siteIds)
        {
            Transform sitesRoot = Child(ctx.root, "Sites").transform;
            // Index-aligned with AshfordSites / CityBSites (Leap 1: per-scene tables - City B sites used to sit at the
            // Ashford fallbacks). City B coordinates are the CityBGreyboxBuilder anchors (Motel_Spawn 72.5/51.3,
            // Hardware_Counter 50/12.1, Spur_SaleCounter 83/16.3, walkway 48.8) + the new Red Mesa scheme fronts.
            Vector3[] fallbackPositions = ctx.dialogue
                ? new Vector3[]
                {
                    new Vector3(41.6f, 0.10f, 52.0f),  // motel HQ
                    new Vector3(21.0f, 0.10f, 15.0f),  // spur (till)
                    new Vector3(60.0f, 0.10f, 30.0f),  // diner (no Ashford block geometry - marker only)
                    new Vector3(46.0f, 0.10f, 10.55f), // hardware
                    new Vector3(76.0f, 0.10f, 23.4f),  // car wash (Storefront_Marker)
                    GrowRoomBuilder.GrowSiteWorld,     // L2-05 grow op marker at the GrowRoom (46.30, 0.02, 55.30)
                    new Vector3(60.0f, 0.0f, 17.6f),   // Leap 1: ashford_pack_shop (gap x 58..62 between hardware and car wash)
                    new Vector3(93.2f, 0.0f, 19.2f),   // Leap 1: ashford_vape_kiosk (open strip x 92..95, z 19..21 east of the car wash, north of lane B)
                    new Vector3(97.0f, 0.0f, 19.0f),   // Leap 2: ashford_chop_shop (east of the vape kiosk, x 96..99, pumpjack x 101.6+)
                }
                : new Vector3[]
                {
                    new Vector3(72.5f, 0.10f, 52.0f),  // cityb_hq - motel room 1 (Motel_Spawn 72.5, 0.10, 51.3)
                    new Vector3(80.0f, 0.10f, 16.0f),  // cityb_bar - Blue Lantern bar room in front of the counter (till 83.0, 16.3)
                    new Vector3(50.0f, 0.10f, 12.1f),  // cityb_store - hardware counter (Hardware_Counter anchor)
                    new Vector3(90.0f, 0.10f, 48.8f),  // cityb_motel - covered walkway centre (x 70..110)
                    new Vector3(63.5f, 0.0f, 19.0f),   // redmesa_card_room - gap x 62..66 at the bar's west wall (south end)
                    new Vector3(97.4f, 0.0f, 19.2f),   // redmesa_club - SE lot east of the bar (x 92..98.6, z 18.2..21.35)
                    new Vector3(63.5f, 0.0f, 10.6f),   // redmesa_protection - gap x 62..66 (north half)
                    new Vector3(93.6f, 0.0f, 19.2f),   // redmesa_vape_kiosk - SE lot (x 92.5..94.6)
                    new Vector3(63.5f, 0.0f, 14.6f),   // Leap 2: redmesa_chop_shop - gap x 62..66, between protection (z 10.6) and card room (z 19.3)
                };
            List<BusinessSite> list = new List<BusinessSite>();
            for (int i = 0; i < siteIds.Length; i++)
            {
                Vector3 pos = i < fallbackPositions.Length ? fallbackPositions[i] : new Vector3(0f, 0.10f, 0f);
                GameObject go = ChildAt(sitesRoot, "Site_" + siteIds[i], pos);
                BusinessSite site = Add<BusinessSite>(go, ctx);
                SetField(site, "siteId", siteIds[i], ctx);           // matches CoreDataSeeder BusinessSiteAsset.siteId
                SetField(site, "sceneBindingId", siteIds[i], ctx);   // == the seeder's BusinessSiteAsset.sceneBindingId (SetSite: null -> siteId); L2-05
                list.Add(site);
            }
            return list;
        }

        // ============================================================================================ spawners
        private static void BuildSpawners(Ctx ctx, SalePoint salePoint)
        {
            Transform spawners = Child(ctx.root, "Spawners").transform;

            Transform customerSpawnA = AnchorTransform("Customer_Spawn_A", spawners, new Vector3(8.0f, 0.10f, 37.0f), ctx);
            Transform copSpawnA = AnchorTransform("Cop_Spawn_A", spawners, new Vector3(112.0f, 0.10f, 37.0f), ctx);
            Vector3 cPos = customerSpawnA.position;
            Vector3 kPos = copSpawnA.position;

            GameObject exitGo = ChildAt(spawners, "Customer_Exit", new Vector3(cPos.x, cPos.y, cPos.z));
            Transform exit = exitGo.transform;

            float z = cPos.z;
            float xMin = Mathf.Min(cPos.x, kPos.x);
            float xMax = Mathf.Max(cPos.x, kPos.x);
            float step = (xMax - xMin - 20f) / 3f; // 8 m in from each end, 4 points: Ashford -> 16 / 44 / 72 / 100
            Transform[] waypoints = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                float x = xMin + 8f + step * i;
                waypoints[i] = ChildAt(spawners, "Cop_Waypoint_" + i, new Vector3(x, cPos.y, z)).transform;
            }

            GameObject csGo = Child(spawners, "CustomerSpawner").gameObject;
            CustomerSpawner cs = Add<CustomerSpawner>(csGo, ctx);
            SetField(cs, "proceduralBodies", true, ctx);
            SetField(cs, "salePoint", salePoint, ctx);
            SetField(cs, "spawnPoints", new Transform[] { customerSpawnA }, ctx);
            SetField(cs, "customerPrefabs", new GameObject[0], ctx);
            SetField(cs, "exitPoint", exit, ctx);
            SetField(cs, "poolRoot", ctx.root, ctx);
            // maxConcurrent 6, dayIntervalSec 10, nightIntervalSec 6 stay at their defaults.

            GameObject ksGo = Child(spawners, "CopSpawner").gameObject;
            CopSpawner ks = Add<CopSpawner>(ksGo, ctx);
            SetField(ks, "proceduralBodies", true, ctx);
            SetField(ks, "patrolWaypoints", waypoints, ctx);
            SetField(ks, "patrolPingPong", true, ctx);
            SetField(ks, "spawnPoints", new Transform[] { copSpawnA }, ctx);
            SetField(ks, "exitPoint", copSpawnA, ctx);
            SetField(ks, "poolRoot", ctx.root, ctx);
            ctx.notes.Add("cop patrol waypoints at x " + waypoints[0].position.x.ToString("F1") + " / " + waypoints[1].position.x.ToString("F1") + " / " + waypoints[2].position.x.ToString("F1") + " / " + waypoints[3].position.x.ToString("F1") + " (z " + z.ToString("F1") + ")");
        }

        // ============================================================================================ player
        private static void BuildPlayer(Ctx ctx, MixStation mixStation, InputActionAsset inputActions)
        {
            Vector3 spawn = AnchorPos("Motel_Spawn", new Vector3(41.6f, 0.10f, 51.3f), ctx);
            GameObject player = ChildAt(ctx.root, "Player", spawn, 180f);

            CharacterController cc = Add<CharacterController>(player, ctx);
            cc.height = 1.8f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.25f;
            cc.slopeLimit = 45f;
            EditorUtility.SetDirty(cc);

            GameObject camGo = Child(player.transform, "PlayerCamera");
            camGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            camGo.transform.localRotation = Quaternion.identity;
            camGo.tag = "MainCamera";
            Camera cam = Add<Camera>(camGo, ctx);
            cam.fieldOfView = 60f;      // MixViewmodel.restingFov default 60
            cam.nearClipPlane = 0.05f;  // first-person rig: keep the viewmodel out of the near clip
            Add<AudioListener>(camGo, ctx);

            // Viewmodel root under the camera (minigames.md sec. 2 meshes come with the art pass; all refs optional).
            GameObject vmGo = Child(camGo.transform, "Viewmodel");
            MixViewmodel vm = Add<MixViewmodel>(vmGo, ctx);
            AudioSource vmAudio = Add<AudioSource>(vmGo, ctx);
            vmAudio.playOnAwake = false;
            vmAudio.loop = false;       // MixViewmodel sets loop = true when the pour starts
            vmAudio.spatialBlend = 0f;  // 2D first-person
            EditorUtility.SetDirty(vmAudio);
            SetField(vm, "station", mixStation, ctx);
            SetField(vm, "cameraRoot", cam, ctx);
            SetField(vm, "audioSource", vmAudio, ctx);
            SetField(vm, "pourLoop", LoadClip("SFX_Pour.wav", ctx), ctx);
            SetField(vm, "shakeClip", LoadClip("SFX_ShakeCap.wav", ctx), ctx);

            PlayerController controller = Add<PlayerController>(player, ctx);
            SetField(controller, "inputActions", inputActions, ctx);
            SetField(controller, "cameraTransform", camGo.transform, ctx);

            PlayerInteractor interactor = Add<PlayerInteractor>(player, ctx);
            SetField(interactor, "inputActions", inputActions, ctx);
            SetField(interactor, "viewCamera", cam, ctx);
            SetField(interactor, "range", 3f, ctx);
            SetField(interactor, "interactableMask", 1 << ctx.layer, ctx);
            SetField(interactor, "drawDebugRay", false, ctx);

            Add<PlayerBody>(player, ctx); // spawnOnStart true, hideHeadInFirstPerson true, disableGeneratedCollider true
            Add<PlayerCharacterVisual>(player, ctx); // playable-character player model: PlayerProgress.characterId -> Char_<id> (fallback Player)

            MixStationInput mixInput = Add<MixStationInput>(player, ctx);
            SetField(mixInput, "station", mixStation, ctx);
            SetField(mixInput, "interactor", interactor, ctx);
            SetField(mixInput, "inputActions", inputActions, ctx);
        }

        // ============================================================================================ HUD / event system
        private static void BuildHud(Ctx ctx, MixStation mixStation, DialogueRunner darleneRunner, DialogueRunner randyRunner, CityTravelService travelService)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
            if (prefab == null)
            {
                ctx.missing.Add("HUD_Canvas.prefab (" + HudPrefabPath + ")");
                Debug.LogWarning("[Wire] HUD prefab not found - run Underlord/Build HUD Prefabs first");
                return;
            }
            Scene scene = SceneManager.GetActiveScene();
            // Drop any existing HUD_Canvas instance before instantiating (idempotent; picks up new prefab nodes).
            for (int i = 0; i < scene.rootCount; i++)
            {
                GameObject existing = scene.GetRootGameObjects()[i];
                if (existing != null && existing.name == HudObjectName) Object.DestroyImmediate(existing);
            }
            GameObject hud = PrefabUtility.InstantiatePrefab(prefab, scene) as GameObject;
            if (hud == null) { ctx.missing.Add("HUD_Canvas instance"); return; }
            hud.transform.SetParent(ctx.root, false);
            hud.transform.localPosition = Vector3.zero;
            hud.transform.localRotation = Quaternion.identity;
            hud.transform.localScale = Vector3.one;
            PrefabUtility.RecordPrefabInstancePropertyModifications(hud.transform);
            ctx.components++;

            MinigameHudController mg = hud.GetComponent<MinigameHudController>();
            if (mg != null) SetField(mg, "station", mixStation, ctx);
            else ctx.missing.Add("MinigameHudController on HUD_Canvas");

            // WorldMapController (root or MAP_Panel - found anywhere under the HUD): travelService = the CityTravelService
            // on RuntimeRoot/GameRoot, so map travel goes through CityTravelService.TryTravel (state + scene load).
            WorldMapController map = hud.GetComponentInChildren<WorldMapController>(true);
            if (map != null)
            {
                if (travelService != null) SetField(map, "travelService", travelService, ctx);
                else { ctx.missing.Add("CityTravelService for WorldMapController.travelService"); Debug.LogWarning("[Wire] travelService missing - WorldMapController.travelService left empty (map travel falls back to GameManager.Travel)"); }
            }
            else
            {
                ctx.missing.Add("WorldMapController on HUD_Canvas (rebuild the prefab: Underlord/Build HUD Prefabs)");
                Debug.LogWarning("[Wire] HUD_Canvas has no WorldMapController - rebuild the prefab with Underlord/Build HUD Prefabs");
            }
            // AwayDigestUI (auto-pickup from GameManager.LastLoad, digestSource null) and RunOutcomeUI need no scene refs.

            // L3/L4 live clock (both scenes): WorldCycleHud.ticker -> the GameRoot WorldTicker; WorldTicker.reportUi -> the
            // WorldReportUI component on the prefab root (MonoBehaviour field: the component itself). WorldCycleHud's
            // ring / phase / paused node refs and WorldReportUI's panel refs are bound in the prefab (HudPrefabBuilder).
            WorldCycleHud cycleHud = hud.GetComponent<WorldCycleHud>();
            WorldReportUI reportUi = hud.GetComponent<WorldReportUI>();
            if (cycleHud != null)
            {
                if (ctx.ticker != null) SetField(cycleHud, "ticker", ctx.ticker, ctx);
                else { ctx.missing.Add("WorldTicker for WorldCycleHud.ticker"); Debug.LogWarning("[Wire] WorldTicker missing on GameRoot - WorldCycleHud.ticker left empty"); }
            }
            else
            {
                ctx.missing.Add("WorldCycleHud on HUD_Canvas (rebuild the prefab: Underlord/Build HUD Prefabs)");
                Debug.LogWarning("[Wire] HUD_Canvas has no WorldCycleHud - rebuild the prefab with Underlord/Build HUD Prefabs");
            }
            if (reportUi != null)
            {
                if (ctx.ticker != null) SetField(ctx.ticker, "reportUi", reportUi, ctx); // MonoBehaviour reportUi = the WorldReportUI component
            }
            else
            {
                ctx.missing.Add("WorldReportUI on HUD_Canvas (rebuild the prefab: Underlord/Build HUD Prefabs)");
                ctx.notes.Add("WorldTicker.reportUi left empty - the ticker auto-finds the first IWorldReportView in the scene");
            }
            if (cycleHud != null && reportUi != null && ctx.ticker != null)
                ctx.notes.Add("live clock: WorldTicker on GameRoot (1800 s / 24 ticks = 30 min per day, 75 s per hour tick, running) -> WorldCycleHud.ticker + WorldTicker.reportUi -> WorldReportUI on HUD_Canvas");

            // L8-L10 live-clock pause (both scenes). Rocco's handoff: add SitDownUI + EndingUI to WorldTicker.pauseWhileOpen.
            // WorldTicker.IsBlocked pauses while a pauseWhileOpen entry isActiveAndEnabled; SitDownUI / EndingUI live on the
            // always-active HUD_Canvas root (they toggle SITDOWN_Panel / ENDING_Panel with SetActive), so putting the scripts
            // themselves in the array would hold the clock paused permanently. The gating controls INSIDE the modal panels
            // are bound instead: SIT_Move_1 (Button under SITDOWN_Panel) and ENDING_Return (Button under ENDING_Panel) are
            // active and enabled exactly while their panel is active. Swap to [SitDownUI, EndingUI] once WorldTicker checks
            // their IsVisible (duck-typed like AwayDigestUI.IsShowing).
            SitDownUI sitDownUi = hud.GetComponent<SitDownUI>();
            EndingUI endingUi = hud.GetComponent<EndingUI>();
            if (sitDownUi == null || endingUi == null)
            {
                ctx.missing.Add("SitDownUI / EndingUI on HUD_Canvas (rebuild the prefab: Underlord/Build HUD Prefabs)");
                Debug.LogWarning("[Wire] HUD_Canvas is missing SitDownUI and/or EndingUI - rebuild the prefab with Underlord/Build HUD Prefabs");
            }
            // Playable characters (Rocco): CharacterSelectUI on HUD_Canvas (self-builds its panel when no nodes are wired),
            // TitleScreenUI.characterSelect -> it (New Game opens the 20-character select), characters sit in pauseWhileOpen
            // (WorldTicker now honours a public bool IsVisible on pauseWhileOpen entries, so always-enabled HUD scripts pause
            // only while their panel is actually open).
            CharacterSelectUI characterSelect = Add<CharacterSelectUI>(hud, ctx);
            // Wave B phone tabs (Rocco): 5-tab strip (Messages/Products/Deliveries/Map/Dealers), runtime-built when no prefab
            // nodes are wired; auto-finds PhoneController + WorldMapController on the HUD.
            Add<PhoneTabsUI>(hud, ctx);
            // Phase 1 UI (Theo): bottom 8-slot hotbar + prompt keycap badge, runtime-built under HUD_Canvas (zero serialized fields).
            Add<HotbarHudUI>(hud, ctx);
            // Inventory ("Duffel Bag") screen + [I] hotkey (own-file MonoBehaviour, Meta "inventory" IScreen).
            Add<InventoryUI>(hud, ctx);
            Add<InventoryHotkey>(hud, ctx);
            // Rocco (user request): always-on HUD minimap (street plan + store markers + player dot), runtime-built under HUD_Canvas.
            Add<MinimapHudUI>(hud, ctx);
            // Esc pause menu (Rocco): self-building runtime panel; pauses via Time.timeScale = 0 and WorldTicker.pauseWhileOpen (IsVisible-aware).
            PauseMenuUI pauseMenu = Add<PauseMenuUI>(hud, ctx);
            // Phase 1 UI (Theo): Sleep / End-of-Day summary (SLEEP_Panel, IScreen Meta -> timeScale 0; ticker uses scaled deltaTime, no pauseWhileOpen needed).
            Add<SleepSummaryUI>(hud, ctx);
            // Phase 2 UI (Theo): Busted / arrested screen (IScreen Meta -> timeScale 0 owned; ticker scaled deltaTime, no pauseWhileOpen).
            Add<BustedUI>(hud, ctx);
            // Phase 2 UI (Theo): Weekly Tribute / Collection prompt (IScreen Meta -> timeScale 0 owned; Pay Clean / Stall / Default).
            Add<TributePromptUI>(hud, ctx);
            // Phase 3 UI (Rocco): HUD law-status chip (wanted / jail / wake), Reading council [V] + auto-offer, Confirm modal (self-creates via Ask).
            Add<LawStatusHudUI>(hud, ctx);
            Add<ReadingUI>(hud, ctx);
            Add<ReadingHotkey>(hud, ctx);
            Add<ConfirmModalUI>(hud, ctx);
            // Phase 1 UI (Lux): tabbed Settings modal (Video / Audio / Controls), runtime-built, IScreen System layer.
            Add<SettingsUI>(hud, ctx);
            // Save/Load slot screen (System layer, runtime panel under HUD_Canvas). Was never wired: it self-created a
            // bare root object without a Canvas -> invisible screen that still paused time / took Enter (Ada UI/UX audit B-1).
            Add<SaveLoadUI>(hud, ctx);
            // Phase 1 UI (Frankie): container / storage transfer screen (split grid, Shift+Click quick-move, split). Layer 1 (time live).
            Add<ContainerScreenUI>(hud, ctx);
            // Phase 2 UI (Rocco): vendor / shop counter screen (bulk +1/+5/+10, capacity check); LiveOverlay (time runs, shops shut at 18:00; not in pauseWhileOpen).
            Add<VendorScreenUI>(hud, ctx);
            // Phase 2 UI (Frankie): mixing / recipe bench (base + 1-3 mix-ins, predicted effects, batch name, Start Mix); LiveOverlay.
            Add<RecipeBenchUI>(hud, ctx);
            // Phase 3/9 UI (Frankie): vehicles panel + HUD fuel chip (LiveOverlay), Charter board [J] + Contacts dossier [O] (Meta).
            Add<VehiclePanelUI>(hud, ctx);
            Add<VehicleHudUI>(hud, ctx);
            Add<CharterBoardUI>(hud, ctx);
            Add<CharterBoardHotkey>(hud, ctx);
            Add<ContactsDossierUI>(hud, ctx);
            Add<ContactsDossierHotkey>(hud, ctx);
            // Phase 2 UI (Lux): Property & Handler clipboard ([K] hotkey, Meta layer, timeScale 0 owned) + its hotkey component.
            Add<StaffClipboardUI>(hud, ctx);
            Add<StaffClipboardHotkey>(hud, ctx);
            // Phase 4 UI (Lux): Credits screen (IScreen Meta sort 30, timeScale 0 owned; opened from Title [C] via TitleScreenUI.CreditsHandler).
            Add<CreditsUI>(hud, ctx);
            // Main-menu hygiene: fades the live-run HUD widgets (HUD_* children of HUD_Canvas) while the Title screen is shown.
            Add<HudTitleGate>(hud, ctx);
            // Phase 4 UI (Theo): boot/splash (System, skippable, then Title), city loading overlay (auto-binds CityTravelService), F9 dev overlay.
            Add<BootSplashUI>(hud, ctx);
            Add<LoadingScreenUI>(hud, ctx);
            Add<DevProbeOverlay>(hud, ctx);
            // Phase 1 UI (Rocco): runtime hooks binder - PauseMenuUI/TitleScreenUI -> SettingsUI, SaveLoadUI, Continue (zero serialized fields).
            Add<UiHooksBinder>(hud, ctx);
            TitleScreenUI titleUi = hud.GetComponent<TitleScreenUI>();
            if (titleUi != null) SetField(titleUi, "characterSelect", characterSelect, ctx);
            else ctx.missing.Add("TitleScreenUI on HUD_Canvas (character select hook)");
            UnityEngine.UI.Button sitGate = FindButtonDeep(hud.transform, "SIT_Move_1");
            UnityEngine.UI.Button endGate = FindButtonDeep(hud.transform, "ENDING_Return");
            MonoBehaviour sitBlocker = (MonoBehaviour)sitDownUi != null ? sitDownUi : sitGate;
            MonoBehaviour endBlocker = (MonoBehaviour)endingUi != null ? endingUi : endGate;
            if (ctx.ticker != null && sitBlocker != null && endBlocker != null)
            {
                // Layer contract (user's four-phase UI spec, audited by Ada): only Layer 2 (Meta: SitDown, Ending, CharacterSelect) and
                // Layer 3 (Pause) pause the clock. Layer 1 Live overlays (map, container screen, vendor, recipe bench, phone, dialogue)
                // keep timeScale 1.0 AND the ticker running ("keeps curfew/patrol tension live") - Map/ContainerScreen were removed
                // from pauseWhileOpen; their own panels stay IsVisible-aware and pause the clock only through timeScale when Meta.
                System.Collections.Generic.List<MonoBehaviour> pause = new System.Collections.Generic.List<MonoBehaviour> { sitBlocker, endBlocker, characterSelect, pauseMenu };
                if (SetField(ctx.ticker, "pauseWhileOpen", pause.ToArray(), ctx))
                    ctx.notes.Add("live clock pauseWhileOpen: SitDownUI + EndingUI + CharacterSelectUI + PauseMenuUI (IsVisible-aware: pause only while the panel is open; Layer 2 Meta + Layer 3 System. Layer 1 overlays - map, container, vendor, recipe bench, phone, dialogue - keep the clock running)");
            }
            else if (ctx.ticker != null)
            {
                ctx.missing.Add("SIT_Move_1 / ENDING_Return Button under HUD_Canvas (WorldTicker.pauseWhileOpen)");
                Debug.LogWarning("[Wire] SIT_Move_1 or ENDING_Return Button not found under HUD_Canvas - WorldTicker.pauseWhileOpen left empty");
            }

            DialogueUI[] uis = hud.GetComponents<DialogueUI>();
            if (uis.Length >= 2)
            {
                if (darleneRunner != null) SetField(uis[0], "runner", darleneRunner, ctx);
                if (randyRunner != null) SetField(uis[1], "runner", randyRunner, ctx);
                ctx.notes.Add("HUD_Canvas DialogueUI[0].runner -> Darlene, DialogueUI[1].runner -> Randy (both sit on the prefab root)" + (ctx.dialogue ? "" : "; City B minimal pass leaves them empty"));
            }
            else
            {
                ctx.notes.Add("HUD_Canvas has " + uis.Length + " DialogueUI component(s), expected 2");
            }
            // Leap 1 fix (Ada audit Major 1, 2026-12-28): every DialogueRunner in the scene needs its own
            // DialogueUI subscribed to it - the components share one panel and each forwards clicks/keys to
            // its own runner (DialogueUI.BindButtons keeps per-instance listeners). The prefab ships 2
            // (Darlene / Randy); bind any unbound DialogueUI first, then duplicate DialogueUI[0] as new for
            // each remaining runner (Rosa + the 5 recruits: June, Lena, Mick, Tobias, Vivian).
            if (uis.Length > 0)
            {
                UnityEngine.Object[] found = UnityEngine.Object.FindObjectsByType(typeof(DialogueRunner), FindObjectsInactive.Include, FindObjectsSortMode.None);
                DialogueRunner[] allRunners = new DialogueRunner[found.Length];
                for (int i = 0; i < found.Length; i++) allRunners[i] = found[i] as DialogueRunner;
                System.Array.Sort(allRunners, (a, b) => string.CompareOrdinal(a != null ? a.name : "", b != null ? b.name : ""));
                int added = 0, forwarded = 0;
                for (int r = 0; r < allRunners.Length; r++)
                {
                    DialogueRunner run = allRunners[r];
                    if (run == null) continue;
                    DialogueUI[] current = hud.GetComponents<DialogueUI>();
                    DialogueUI bound = null, free = null;
                    for (int u = 0; u < current.Length; u++)
                    {
                        SerializedObject uso = new SerializedObject(current[u]);
                        SerializedProperty up = uso.FindProperty("runner");
                        DialogueRunner assigned = up != null ? up.objectReferenceValue as DialogueRunner : null;
                        if (assigned == run) { bound = current[u]; break; }
                        if (assigned == null && free == null) free = current[u];
                    }
                    if (bound != null) continue;
                    if (free == null)
                    {
                        UnityEditorInternal.ComponentUtility.CopyComponent(uis[0]);
                        UnityEditorInternal.ComponentUtility.PasteComponentAsNew(hud);
                        current = hud.GetComponents<DialogueUI>();
                        free = current.Length > 0 ? current[current.Length - 1] : null;
                        if (free == null) continue;
                        ctx.components++;
                        added++;
                    }
                    if (SetField(free, "runner", run, ctx)) forwarded++;
                }
                if (added > 0 || forwarded > 0)
                    ctx.notes.Add("DialogueUI forwarders: " + allRunners.Length + " DialogueRunner(s) in scene, " + added + " extra DialogueUI added, " + forwarded + " bound (" + (uis.Length) + " in prefab)");
            }
            // HudController and PhoneController are fully bound in the prefab (no scene references).
        }

        /// <summary>First Button with this GameObject name under root (inactive children included) - used for the modal
        /// gating controls (SIT_Move_1, ENDING_Return) that WorldTicker.pauseWhileOpen watches.</summary>
        private static UnityEngine.UI.Button FindButtonDeep(Transform root, string name)
        {
            if (root == null) return null;
            UnityEngine.UI.Button[] buttons = root.GetComponentsInChildren<UnityEngine.UI.Button>(true);
            for (int i = 0; i < buttons.Length; i++)
                if (buttons[i] != null && buttons[i].gameObject.name == name) return buttons[i];
            return null;
        }

        private static void BuildEventSystem(Ctx ctx)
        {
            GameObject go = Child(ctx.root, "EventSystem");
            Add<EventSystem>(go, ctx);
            try
            {
                Type moduleType = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
                if (moduleType == null)
                {
                    ctx.notes.Add("InputSystemUIInputModule type not found (Unity.InputSystem) - EventSystem has no input module; add it by hand");
                    Debug.LogWarning("[Wire] InputSystemUIInputModule type not found");
                    return;
                }
                Component module = go.AddComponent(moduleType);
                ctx.components++;
                MethodInfo assign = moduleType.GetMethod("AssignDefaultActions", BindingFlags.Public | BindingFlags.Instance);
                if (assign != null) assign.Invoke(module, null);
                else ctx.notes.Add("InputSystemUIInputModule.AssignDefaultActions not found - module actions left unassigned");
                EditorUtility.SetDirty(module);
            }
            catch (Exception ex)
            {
                ctx.notes.Add("EventSystem input module skipped: " + ex.GetType().Name + ": " + ex.Message);
                Debug.LogWarning("[Wire] InputSystemUIInputModule skipped: " + ex);
            }
        }

        // ============================================================================================ world labels (T-061 / T-066)
        /// <summary>Adds RuntimeRoot/WorldLabels with the WorldLabelDirector and a WorldTitleTag (title / subtitle) on every
        /// interactable, NPC and business-site marker. The director's own object name is WorldLabelDirector.DirectorObjectName
        /// ("WorldLabels"). Tags are configured with WorldTitleTag.Configure(title, subtitle): heightOffset 0, promptRange 3.4
        /// and showPrompt true (the WorldLabelStyle defaults) - the '[E] ...' pill comes from the IInteractable on the root,
        /// so the Shopkeeper and the site markers (no interactable) simply show no pill. City B gets its four site tags.</summary>
        private static void BuildWorldLabels(Ctx ctx)
        {
            GameObject wl = Child(ctx.root, WorldLabelDirector.DirectorObjectName);
            Add<WorldLabelDirector>(wl, ctx); // scans in Start(); no fields to bind

            if (ctx.dialogue)
            {
                TagLabel(ctx, "Interactables/Still_Interactable", "Alley Still", "Load base \u00B7 pour \u00B7 shake \u00B7 collect");
                TagLabel(ctx, "Interactables/StillValve", "Pressure Valve", "Steady the needle \u2014 vent in the green band"); // T-071
                TagLabel(ctx, "Interactables/GrowStation", "Back-Room Grow", "Plant \u00B7 care \u00B7 harvest"); // L2-05
                TagLabel(ctx, "Interactables/SaleCounter", "Rusty Spur Till", "Sell bottles to customers");
                TagLabel(ctx, "Interactables/Bed", "Motel Bed", "Sleep to the next morning \u00B7 saves");
                TagLabel(ctx, "Interactables/HardwareCounter", "Hardware Store Counter", "Buy base & ingredients");
                TagLabel(ctx, "Interactables/BackRoomCrate", "Back-Room Crate", "Darlene's daily output");
                TagLabel(ctx, "Npcs/Darlene", "Darlene", "Back Room");
                TagLabel(ctx, "Npcs/Randy", "Randy", "Owner, The Rusty Spur");
                TagLabel(ctx, "Npcs/Shopkeeper", "Shopkeeper", "Ashford Hardware");
                TagLabel(ctx, "Npcs/Rosa", "Rosa", "Botanist \u2014 Back-Room Grow"); // L2-05
                // Leap 1 (L3): scheme stations, property signs and recruits.
                TagLabel(ctx, "Interactables/SchemeStation_Packs", "Pack Cutter", "Rip \u00B7 peel \u00B7 sleeve \u00B7 reseal");
                TagLabel(ctx, "Interactables/SchemeStation_Vape", "Vape Counter", "Fill \u00B7 wrap \u00B7 label \u00B7 distract");
                TagLabel(ctx, "Interactables/PropertySign_ashford_pack_shop", "For Sale \u2014 Pack & Card Shop", "Property sign \u00B7 $360 dirty");
                TagLabel(ctx, "Interactables/PropertySign_ashford_vape_kiosk", "For Sale \u2014 Vape Kiosk", "Property sign \u00B7 $300 dirty");
                TagLabel(ctx, "Npcs/June", "June", "Pack runner");
                TagLabel(ctx, "Npcs/Lena", "Lena", "Vape chemist");
                TagLabel(ctx, "Sites/Site_ashford_motel_hq", "Motel HQ", "Headquarters");
                TagLabel(ctx, "Sites/Site_ashford_spur", "The Rusty Spur", "Dive bar \u2014 for sale $300 dirty");
                TagLabel(ctx, "Sites/Site_ashford_diner", "Diner", "Diner \u2014 for sale $400");
                TagLabel(ctx, "Sites/Site_ashford_hardware", "Corner Store", "Store \u2014 for sale $350");
                TagLabel(ctx, "Sites/Site_ashford_carwash", "Car Wash", "Car wash \u2014 for sale $500");
                // Leap 2 (L5): chop shop, lab bench, civic desks, convoy/market boards, wiretap (WorldLabelPresets).
                WorldLabelPresets.Copy c = WorldLabelPresets.ChopBench;
                TagLabel(ctx, "Interactables/SchemeStation_Chop", c.Title, c.Subtitle);
                c = WorldLabelPresets.ChopShopSign("Ashford");
                TagLabel(ctx, "Interactables/PropertySign_ashford_chop_shop", c.Title, c.Subtitle);
                c = WorldLabelPresets.ChopShop;
                TagLabel(ctx, "Sites/Site_ashford_chop_shop", c.Title, c.Subtitle);
                c = WorldLabelPresets.LabBench;
                TagLabel(ctx, "Interactables/LabUpgrade", c.Title, c.Subtitle);
                string[] leap2Pillars = { "sheriff", "judge", "mayor", "union_boss" };
                for (int i = 0; i < leap2Pillars.Length; i++)
                {
                    c = WorldLabelPresets.CivicDesk(leap2Pillars[i]);
                    TagLabel(ctx, "Interactables/CivicDesk_" + leap2Pillars[i], c.Title, c.Subtitle);
                }
                c = WorldLabelPresets.ConvoyBoard;
                TagLabel(ctx, "Interactables/ConvoyBoard", c.Title, c.Subtitle);
                c = WorldLabelPresets.MarketBoard;
                TagLabel(ctx, "Interactables/MarketBoard", c.Title, c.Subtitle);
                c = WorldLabelPresets.Wiretap;
                TagLabel(ctx, "Interactables/Wiretap", c.Title, c.Subtitle);
            }
            else
            {
                TagLabel(ctx, "Sites/Site_cityb_hq", "Motel HQ", "Headquarters");
                TagLabel(ctx, "Sites/Site_cityb_bar", "Dive Bar", "Bar \u2014 for sale $450");
                TagLabel(ctx, "Sites/Site_cityb_store", "Corner Store", "Store \u2014 for sale $350");
                TagLabel(ctx, "Sites/Site_cityb_motel", "Motel", "Motel \u2014 for sale $350");
                // Leap 1 (L4): Red Mesa scheme stations, property signs and recruits.
                TagLabel(ctx, "Interactables/SchemeStation_CardRoom", "Card Table", "Shuffle \u00B7 deal \u00B7 read \u00B7 cash out");
                TagLabel(ctx, "Interactables/SchemeStation_VIP", "VIP Lounge", "Greet \u00B7 seat \u00B7 pour \u00B7 bill");
                TagLabel(ctx, "Interactables/SchemeStation_Protection", "Collection Round", "Knock \u00B7 press \u00B7 collect \u00B7 leave");
                TagLabel(ctx, "Interactables/SchemeStation_VapeB", "Vape Counter", "Fill \u00B7 wrap \u00B7 label \u00B7 distract");
                TagLabel(ctx, "Interactables/PropertySign_redmesa_card_room", "For Sale \u2014 Back-Room Card Room", "Property sign \u00B7 $420 dirty");
                TagLabel(ctx, "Interactables/PropertySign_redmesa_club", "For Sale \u2014 Red Mesa VIP Lounge", "Property sign \u00B7 $520 dirty");
                TagLabel(ctx, "Interactables/PropertySign_redmesa_protection", "For Sale \u2014 Protection Racket", "Property sign \u00B7 $380 dirty");
                TagLabel(ctx, "Interactables/PropertySign_redmesa_vape_kiosk", "For Sale \u2014 Vape Kiosk", "Property sign \u00B7 $300 dirty");
                TagLabel(ctx, "Npcs/Mick", "Mick", "Card sharp");
                TagLabel(ctx, "Npcs/Tobias", "Tobias", "Collector");
                TagLabel(ctx, "Npcs/Vivian", "Vivian", "Lounge hostess");
                // Leap 2 (L5): Red Mesa chop shop, civic desks, boards, wiretap.
                WorldLabelPresets.Copy c = WorldLabelPresets.ChopBench;
                TagLabel(ctx, "Interactables/SchemeStation_ChopRoom", c.Title, c.Subtitle);
                c = WorldLabelPresets.ChopShopSign("Red Mesa");
                TagLabel(ctx, "Interactables/PropertySign_redmesa_chop_shop", c.Title, c.Subtitle);
                c = WorldLabelPresets.ChopShop;
                TagLabel(ctx, "Sites/Site_redmesa_chop_shop", c.Title, c.Subtitle);
                string[] leap2Pillars = { "sheriff", "judge", "mayor", "union_boss" };
                for (int i = 0; i < leap2Pillars.Length; i++)
                {
                    c = WorldLabelPresets.CivicDesk(leap2Pillars[i]);
                    TagLabel(ctx, "Interactables/CivicDesk_" + leap2Pillars[i], c.Title, c.Subtitle);
                }
                c = WorldLabelPresets.ConvoyBoard;
                TagLabel(ctx, "Interactables/ConvoyBoard", c.Title, c.Subtitle);
                c = WorldLabelPresets.MarketBoard;
                TagLabel(ctx, "Interactables/MarketBoard", c.Title, c.Subtitle);
                c = WorldLabelPresets.Wiretap;
                TagLabel(ctx, "Interactables/Wiretap", c.Title, c.Subtitle);
            }
        }

        private static void TagLabel(Ctx ctx, string path, string title, string subtitle)
        {
            Transform t = ctx.root.Find(path); // path relative to RuntimeRoot
            if (t == null)
            {
                ctx.missing.Add("WorldTitleTag target RuntimeRoot/" + path);
                Debug.LogWarning("[Wire] MISSING world label object RuntimeRoot/" + path);
                return;
            }
            WorldTitleTag tag = t.GetComponent<WorldTitleTag>();
            if (tag == null) tag = Add<WorldTitleTag>(t.gameObject, ctx);
            tag.Configure(title, subtitle); // heightOffset 0, promptRange 3.4, showPrompt true
            EditorUtility.SetDirty(tag);
            ctx.labels++;
        }

        // ============================================================================================ game root
        private static CityTravelService BuildGameRoot(Ctx ctx, GameDatabaseAsset database, SalePoint salePoint, List<BusinessSite> sites)
        {
            GameObject go = Child(ctx.root, "GameRoot");

            CoreHost host = Add<CoreHost>(go, ctx);
            if (database != null) SetField(host, "database", database, ctx);
            SetField(host, "loadSavedGameOnStart", true, ctx);

            CoreTickDriver tick = Add<CoreTickDriver>(go, ctx);
            tick.SetHost(host);
            SetField(tick, "host", host, ctx);
            SetField(tick, "run", true, ctx);

            EconomySystem economy = Add<EconomySystem>(go, ctx);
            SetField(economy, "salePoint", salePoint, ctx);

            // L3/L4 live clock (Rocco's WorldTicker, UL.Gameplay): one in-game day = 30 real minutes (1800 s cycle, 24 Core
            // hour ticks, 75 s per tick); running by default. reportUi is bound in BuildHud (WorldReportUI on the HUD);
            // pauseWhileOpen stays empty (report / minigame / dialogue / digest blockers are built in).
            WorldTicker ticker = Add<WorldTicker>(go, ctx);
            SetField(ticker, "secondsPerCycle", 1800f, ctx);
            SetField(ticker, "ticksPerCycle", 24, ctx);
            SetField(ticker, "running", true, ctx);
            ctx.ticker = ticker;

            // L8 (Theo): active lieutenants assigned to this city stand in the world as real characters (up to 6, roster
            // order, 1.4 m apart) on a strip by the street - Ashford in front of the Rusty Spur, Red Mesa by the bar.
            GameObject roster = Child(go.transform, "LieutenantRoster");
            roster.transform.position = ctx.dialogue ? new Vector3(14.0f, 0.10f, 25.60f) : new Vector3(78.0f, 0.10f, 25.60f);
            roster.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            LieutenantRosterSpawner rosterSpawner = Add<LieutenantRosterSpawner>(roster, ctx);
            rosterSpawner.Configure(roster.transform, 1.4f, 6, "", true, 1.5f);

            // T-14 (Theo): the current character's bond NPC spawns in its own city (BondRosterSpawner on GameRoot/BondRoster).
            // Ashford position faces the street near the motel walkway; City_B near the bar front. Defaults (no serialized refs).
            GameObject bond = Child(go.transform, "BondRoster");
            bond.transform.position = ctx.dialogue ? new Vector3(29.4f, 0.10f, 50.60f) : new Vector3(80.0f, 0.10f, 23.60f);
            bond.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            Add<BondRosterSpawner>(bond, ctx);

            CityRuntimeBinder binder = Add<CityRuntimeBinder>(go, ctx);
            SetField(binder, "sites", sites.ToArray(), ctx);

            // sceneOverrides empty: CityData.sceneName maps ashford -> City_Ashford, city_b -> City_B.
            // Returned so BuildHud can bind WorldMapController.travelService to it.
            return Add<CityTravelService>(go, ctx);
        }
    }
}
