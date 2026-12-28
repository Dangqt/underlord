using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Underlord.Core;
using Underlord.Gameplay;
using Underlord.UI;

namespace Underlord.Tests.PlayMode
{
    /// <summary>
    /// PlayMode smoke tests (T-044): load the real City_Ashford scene and prove the wired runtime
    /// exists and works end to end.
    ///
    /// DEPENDS ON T-043 (Mika's project setup + SceneWiringBuilder.WireAshford):
    ///   - City_Ashford.unity added to Build Settings (EditorBuildSettings.scenes), so
    ///     SceneManager.LoadScene("City_Ashford") works in PlayMode;
    ///   - CoreHost in the scene with database = Assets/_Project/Data/GameDatabase.asset (created by
    ///     Underlord/Seed Core Data) + CoreTickDriver.host = CoreHost;
    ///   - player rig (PlayerController + CharacterController + PlayerInteractor + PlayerBody),
    ///     main camera, HUD_Canvas instance (HudController, MinigameHudController, PhoneController,
    ///     DialogueUI x2, GraphicRaycaster), MixStation (+ Collider) + MixStationInput,
    ///     DialogueRunner x2 (recruit_darlene/darlene, buy_the_spur/ashford_spur), BedInteractable,
    ///     ShopCounterInteractable, SaleCounterInteractable, BackRoomCrateInteractable, SalePoint,
    ///     CustomerSpawner, CopSpawner, 3 x NpcCharacterPresenter, EconomySystem,
    ///     CityRuntimeBinder, CityTravelService.
    /// Components are found by TYPE, so object names do not matter. Until T-043 is wired these
    /// tests fail with a message naming the missing piece.
    /// </summary>
    public class PlayModeSmokeTests
    {
        private const string SceneName = "City_Ashford";
        private const string SaveFileName = "save.json";

        [SetUp]
        public void SetUp()
        {
            // Start every smoke test from a clean slate: no save left over by an earlier run/test,
            // so CoreHost.Start() takes the NewGame() path.
            string savePath = Path.Combine(Application.persistentDataPath, SaveFileName);
            if (File.Exists(savePath)) File.Delete(savePath);
        }

        private static T FindFirst<T>() where T : Object
        {
            T[] found = UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None);
            return found.Length > 0 ? found[0] : null;
        }

        private static T[] FindAll<T>() where T : Object
        {
            return UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None);
        }

        private static void AssertSceneLoadable()
        {
            Assert.IsTrue(
                Application.CanStreamedLevelBeLoaded(SceneName),
                "Scene '" + SceneName + "' is not loadable: add Assets/_Project/Scenes/City_Ashford.unity to Build Settings (T-043 ProjectSetupBuilder).");
        }

        // ------------------------------------------------------------------ 1

        [UnityTest]
        public IEnumerator Scene_Loads_With_Core_Running()
        {
            AssertSceneLoadable();
            SceneManager.LoadScene(SceneName, LoadSceneMode.Single);
            for (int i = 0; i < 5; i++) yield return null;

            Assert.AreEqual(SceneName, SceneManager.GetActiveScene().name, "Active scene is not City_Ashford.");
            Assert.IsNotNull(GameManager.Instance, "GameManager.Instance is null - no CoreHost ran in the scene.");
            GameManager gm = GameManager.Instance;
            Assert.IsNotNull(gm.State, "GameManager.State is null - CoreHost.Awake/Start did not start or load a game.");
            Assert.IsTrue(gm.State.cities.Count >= 2, "WorldState has " + gm.State.cities.Count + " cities (expected >= 2) - is CoreHost.database set to Assets/_Project/Data/GameDatabase.asset?");
            Assert.IsNotNull(FindFirst<CoreHost>(), "No CoreHost in City_Ashford.");
            Assert.IsNotNull(FindFirst<CoreTickDriver>(), "No CoreTickDriver in City_Ashford.");
            Assert.IsNotNull(FindFirst<CityRuntimeBinder>(), "No CityRuntimeBinder in City_Ashford.");
            Assert.IsNotNull(FindFirst<CityTravelService>(), "No CityTravelService in City_Ashford.");

            long before = gm.State.tickIndex;
            gm.AdvanceTicks(3);
            Assert.IsTrue(gm.State.tickIndex >= before + 3, "AdvanceTicks(3) did not advance the clock (before=" + before + ", after=" + gm.State.tickIndex + ").");
        }

        // ------------------------------------------------------------------ 2

        [UnityTest]
        public IEnumerator Player_Hud_And_MixStation_Exist()
        {
            AssertSceneLoadable();
            SceneManager.LoadScene(SceneName, LoadSceneMode.Single);
            for (int i = 0; i < 5; i++) yield return null;

            PlayerController playerController = FindFirst<PlayerController>();
            Assert.IsNotNull(playerController, "No PlayerController in City_Ashford.");
            GameObject rig = playerController.gameObject;
            Assert.IsNotNull(rig.GetComponent<CharacterController>(), "The PlayerController object has no CharacterController.");
            Assert.IsNotNull(rig.GetComponent<PlayerInteractor>(), "The PlayerController object has no PlayerInteractor.");
            Assert.IsNotNull(rig.GetComponentInChildren<PlayerBody>(true), "The player rig has no PlayerBody.");

            Camera[] cameras = FindAll<Camera>();
            bool hasMainCamera = false;
            for (int i = 0; i < cameras.Length; i++)
            {
                if (cameras[i] != null && cameras[i].CompareTag("MainCamera")) hasMainCamera = true;
            }
            Assert.IsTrue(hasMainCamera, "No Camera tagged MainCamera in City_Ashford.");

            Assert.IsTrue(FindAll<HudController>().Length >= 1, "No HudController in City_Ashford (HUD_Canvas instance missing?).");
            Assert.IsTrue(FindAll<MinigameHudController>().Length >= 1, "No MinigameHudController in City_Ashford.");
            Assert.IsTrue(FindAll<PhoneController>().Length >= 1, "No PhoneController in City_Ashford.");
            Assert.IsTrue(FindAll<DialogueUI>().Length >= 2, "Expected >= 2 DialogueUI components (Darlene + Randy), found " + FindAll<DialogueUI>().Length + ".");
            Assert.IsTrue(FindAll<GraphicRaycaster>().Length >= 1, "No GraphicRaycaster in City_Ashford (HUD_Canvas).");

            MixStation[] stations = FindAll<MixStation>();
            Assert.IsTrue(stations.Length >= 1, "No MixStation in City_Ashford.");
            bool stationHasCollider = false;
            for (int i = 0; i < stations.Length; i++)
            {
                if (stations[i].GetComponent<Collider>() != null || stations[i].GetComponentInChildren<Collider>(true) != null) stationHasCollider = true;
            }
            Assert.IsTrue(stationHasCollider, "The MixStation has no Collider (raycast interaction needs one).");
            Assert.IsTrue(FindAll<MixStationInput>().Length >= 1, "No MixStationInput in City_Ashford.");
        }

        // ------------------------------------------------------------------ 3

        [UnityTest]
        public IEnumerator Npcs_Interactables_And_SalePoint_Exist()
        {
            AssertSceneLoadable();
            SceneManager.LoadScene(SceneName, LoadSceneMode.Single);
            for (int i = 0; i < 5; i++) yield return null;

            DialogueRunner[] runners = FindAll<DialogueRunner>();
            Assert.IsTrue(runners.Length >= 2, "Expected >= 2 DialogueRunner components, found " + runners.Length + ".");
            bool hasDarlene = false;
            bool hasRandy = false;
            for (int i = 0; i < runners.Length; i++)
            {
                if (runners[i].TreeId == "recruit_darlene" && runners[i].TargetId == "darlene") hasDarlene = true;
                if (runners[i].TreeId == "buy_the_spur" && runners[i].TargetId == "ashford_spur") hasRandy = true;
            }
            Assert.IsTrue(hasDarlene, "No DialogueRunner with TreeId 'recruit_darlene' and TargetId 'darlene'.");
            Assert.IsTrue(hasRandy, "No DialogueRunner with TreeId 'buy_the_spur' and TargetId 'ashford_spur'.");

            Assert.IsTrue(FindAll<BedInteractable>().Length >= 1, "No BedInteractable in City_Ashford.");
            Assert.IsTrue(FindAll<ShopCounterInteractable>().Length >= 1, "No ShopCounterInteractable in City_Ashford.");
            Assert.IsTrue(FindAll<SaleCounterInteractable>().Length >= 1, "No SaleCounterInteractable in City_Ashford.");
            Assert.IsTrue(FindAll<BackRoomCrateInteractable>().Length >= 1, "No BackRoomCrateInteractable in City_Ashford.");
            Assert.IsTrue(FindAll<SalePoint>().Length >= 1, "No SalePoint in City_Ashford.");
            Assert.IsTrue(FindAll<CustomerSpawner>().Length >= 1, "No CustomerSpawner in City_Ashford.");
            Assert.IsTrue(FindAll<CopSpawner>().Length >= 1, "No CopSpawner in City_Ashford.");
            Assert.IsTrue(FindAll<NpcCharacterPresenter>().Length >= 3, "Expected >= 3 NpcCharacterPresenter (Darlene, Randy, shopkeeper), found " + FindAll<NpcCharacterPresenter>().Length + ".");
            Assert.IsTrue(FindAll<EconomySystem>().Length >= 1, "No EconomySystem in City_Ashford.");
        }

        // ------------------------------------------------------------------ 4

        [UnityTest]
        public IEnumerator Save_And_Reload_RoundTrip_In_PlayMode()
        {
            AssertSceneLoadable();
            SceneManager.LoadScene(SceneName, LoadSceneMode.Single);
            for (int i = 0; i < 5; i++) yield return null;

            GameManager gm = GameManager.Instance;
            Assert.IsNotNull(gm, "GameManager.Instance is null.");
            Assert.IsNotNull(gm.State, "GameManager.State is null.");
            Assert.IsNotNull(gm.SaveSystem, "GameManager has no SaveSystem - CoreHost did not create one.");

            gm.AdvanceTicks(2);
            long tick = gm.State.tickIndex;
            int clean = gm.State.player.cleanCash;
            int dirty = gm.State.player.dirtyCash;
            int xp = gm.State.player.xp;

            Assert.IsTrue(gm.SaveNow(), "SaveNow() failed: " + (gm.SaveSystem != null ? gm.SaveSystem.LastError : "no SaveSystem"));
            SaveLoadResult result = gm.LoadGame();
            Assert.IsTrue(result.success, "LoadGame() failed: " + result.error);
            Assert.AreEqual(SaveMigration.CurrentVersion, result.fromSchemaVersion, "A save written by this build must carry the current schemaVersion (SaveMigration.CurrentVersion).");
            Assert.IsFalse(result.migrated, "A fresh save must not need migration.");
            Assert.IsNotNull(gm.LastLoad, "GameManager.LastLoad was not set by LoadGame().");
            Assert.AreSame(result, gm.LastLoad, "GameManager.LastLoad should be the result returned by LoadGame().");
            Assert.AreEqual(tick + result.catchUpTicks, gm.State.tickIndex, "tickIndex did not round-trip through save.json.");
            Assert.AreEqual(clean, gm.State.player.cleanCash, "cleanCash did not round-trip through save.json.");
            Assert.AreEqual(dirty, gm.State.player.dirtyCash, "dirtyCash did not round-trip through save.json.");
            Assert.AreEqual(xp, gm.State.player.xp, "xp did not round-trip through save.json.");
            Assert.AreEqual(RunOutcomes.InProgress, gm.State.player.runOutcome, "A fresh run should load as InProgress.");
        }

        // ------------------------------------------------------------------ 5

        [UnityTest]
        public IEnumerator Dialogue_Opens_And_Closes()
        {
            AssertSceneLoadable();
            SceneManager.LoadScene(SceneName, LoadSceneMode.Single);
            for (int i = 0; i < 5; i++) yield return null;

            Assert.IsNotNull(GameManager.Instance, "GameManager.Instance is null.");
            Assert.IsNotNull(GameManager.Instance.Catalog.FindDialogueTree("recruit_darlene"), "Catalog has no 'recruit_darlene' dialogue tree - is CoreHost.database wired to GameDatabase.asset (with the dialogue JSON listed)?");

            DialogueRunner[] runners = FindAll<DialogueRunner>();
            DialogueRunner darlene = null;
            for (int i = 0; i < runners.Length; i++)
            {
                if (runners[i].TreeId == "recruit_darlene" && runners[i].TargetId == "darlene")
                {
                    darlene = runners[i];
                    break;
                }
            }
            Assert.IsNotNull(darlene, "No DialogueRunner with TreeId 'recruit_darlene' and TargetId 'darlene'.");

            string reason;
            Assert.IsTrue(darlene.CanStart(out reason), "Darlene's DialogueRunner.CanStart failed: " + reason);
            Assert.IsTrue(darlene.StartDialogue(), "StartDialogue() failed: " + darlene.LastError);
            Assert.IsTrue(darlene.IsOpen, "DialogueRunner.IsOpen is false after StartDialogue().");
            Assert.IsNotNull(darlene.CurrentNode, "DialogueRunner.CurrentNode is null after StartDialogue().");
            Assert.AreEqual("Darlene", darlene.CurrentNode.speaker, "The first node of recruit_darlene should be spoken by Darlene.");

            // Close without selecting any option: no state is mutated by this test.
            darlene.Close();
            Assert.IsFalse(darlene.IsOpen, "DialogueRunner.IsOpen is still true after Close().");
        }
    }
}
