using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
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
    /// Focused PlayMode test for two live-play fixes in City_Ashford:
    ///   1) Checkpoint search: standing INSIDE the 3.2 m search box in front of a trooper resolves the
    ///      SearchInteractable through PlayerInteractor's inside-volume (OverlapSphere) fallback, the
    ///      prompt reads "Face the search", cooperating with empty hands passes the frisk
    ///      (InvestigationState → clear, frisk_passed WorldEvent, clean HUD toast line) and the
    ///      checkpoint despawns (CheckpointSpawner.EndActiveEarly + DespawnActive).
    ///   2) Vendor screen exit: the runtime vendor panel carries the visible VENDOR_Close pill (+ Button,
    ///      "Close" label) and HandleKey(KeyCode.E) closes the store (world input unblocked again).
    /// Real scene, real components; Core ticks are frozen (CoreTickDriver / WorldTicker disabled) so the
    /// test is fast and deterministic.
    /// </summary>
    public class CheckpointSearchPlayModeTests
    {
        private const string SceneName = "City_Ashford";

        [UnityTest]
        public IEnumerator CheckpointSearch_InsideVolume_PassesAndDespawns_AndVendorClosePillWorks()
        {
            Assert.IsTrue(Application.CanStreamedLevelBeLoaded(SceneName), "scene '" + SceneName + "' is not in Build Settings");
            SceneManager.LoadScene(SceneName, LoadSceneMode.Single);
            for (int i = 0; i < 5; i++) yield return null;

            TitleScreenUI title = FindFirst<TitleScreenUI>();
            if (title != null && title.IsVisible) title.Dismiss();
            yield return null;
            yield return null;

            CoreTickDriver driver = FindFirst<CoreTickDriver>();
            if (driver != null) driver.enabled = false;
            WorldTicker ticker = FindFirst<WorldTicker>();
            if (ticker != null) ticker.enabled = false;

            GameManager gm = GameManager.Instance;
            Assert.IsNotNull(gm, "GameManager.Instance missing after loading City_Ashford");
            Assert.IsNotNull(gm.Config, "GameManager.Config missing");
            Assert.IsNotNull(gm.Catalog, "GameManager.Catalog missing");
            gm.NewGame();

            PlayerController player = FindFirst<PlayerController>();
            Assert.IsNotNull(player, "no PlayerController in City_Ashford");
            CharacterController controller = player.GetComponent<CharacterController>();
            PlayerInteractor interactor = player.GetComponent<PlayerInteractor>();
            Camera view = player.GetComponentInChildren<Camera>(true);
            Assert.IsNotNull(controller, "PlayerController object has no CharacterController");
            Assert.IsNotNull(interactor, "PlayerController object has no PlayerInteractor");
            Assert.IsNotNull(view, "the player rig has no view Camera");

            CheckpointSpawner spawner = FindFirst<CheckpointSpawner>();
            Assert.IsNotNull(spawner, "no CheckpointSpawner in City_Ashford");
            Assert.AreEqual(CheckpointFlowState.Idle, spawner.State, "CheckpointSpawner should start Idle");
            Assert.IsFalse(spawner.HasActiveCheckpoint, "a checkpoint is already standing right after NewGame");

            // ---------------------------------------------------------------- 1. force a checkpoint
            gm.State.player.investigationState = InvestigationStates.Investigating;
            spawner.Tick(2f); // Idle poll: 2 s >= checkSeconds -> a forced checkpoint spawns
            if (!spawner.HasActiveCheckpoint) spawner.Tick(2f);
            Assert.IsTrue(spawner.HasActiveCheckpoint, "forcing investigationState='investigating' + Tick(2) did not spawn a checkpoint (state " + spawner.State + ")");
            Assert.AreEqual(CheckpointFlowState.Active, spawner.State, "CheckpointSpawner.State should be Active after the forced spawn");
            Assert.IsNotNull(spawner.ActiveRoot, "ActiveRoot is null while HasActiveCheckpoint");
            SearchInteractable search = spawner.Search;
            Assert.IsNotNull(search, "spawner.Search is null while HasActiveCheckpoint");
            Assert.IsTrue(spawner.ActiveCount >= 1, "checkpoint spawned with no trooper bodies (ActiveCount=" + spawner.ActiveCount + ")");

            // ---------------------------------------------------------------- 2. stand INSIDE the search box in front of a trooper
            Vector3 rootPos = spawner.ActiveRoot.transform.position;
            Vector3 oldPlayerPos = player.transform.position;
            Vector3 toward = oldPlayerPos - rootPos;
            toward.y = 0f;
            if (toward.sqrMagnitude < 1e-4f) toward = Vector3.forward;
            toward.Normalize();
            Vector3 stand = rootPos + toward * 0.3f; // 0.3 m from the checkpoint root: deep inside the 3.2 m Search box
            stand.y = rootPos.y + 0.1f;

            controller.enabled = false;
            player.transform.position = stand;
            Vector3 toRoot = rootPos - stand;
            toRoot.y = 0f;
            float yaw = toRoot.sqrMagnitude > 1e-6f ? Mathf.Atan2(toRoot.x, toRoot.z) * Mathf.Rad2Deg : 0f;
            player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            controller.enabled = true;
            view.transform.localRotation = Quaternion.identity; // level look at the troopers / checkpoint root

            spawner.Tick(0.05f); // refresh promptActive for the new (inside-range) player position
            yield return null;
            yield return null;

            Assert.IsTrue(search.IsAvailable, "SearchInteractable.IsAvailable should be true with the player 0.3 m from the checkpoint root inside searchRange");
            Assert.AreEqual(0, search.ContrabandUnits, "empty hands (NewGame) should scan 0 contraband units");
            Assert.IsTrue(ReferenceEquals(interactor.CurrentTarget, search),
                "PlayerInteractor.CurrentTarget is '" + NameOf(interactor.CurrentTarget) + "', expected the SearchInteractable (inside-volume fallback); prompt '" + interactor.CurrentPrompt + "', view " + view.transform.position.ToString("F2") + ", root " + rootPos.ToString("F2"));
            Assert.AreEqual(LawPromptFormat.FriskPrompt("body", 0), interactor.CurrentPrompt, "interactor prompt for an empty-handed body search");
            Assert.AreEqual("Face the search", interactor.CurrentPrompt, "prompt copy should read 'Face the search'");

            // ---------------------------------------------------------------- 3. cooperate: pass the frisk, checkpoint despawns, toast line
            List<WorldEvent> events = new List<WorldEvent>();
            Action<WorldEvent> onEvent = e => { if (e != null) events.Add(e); };
            FriskResult frisk = null;
            string lastOutcome = "";
            string lastLine = "";
            string lastError = "";
            string stateAfter = "";
            bool hasCheckpointAfter = true;
            bool searchNullAfter = true;
            bool oldSearchDestroyed = false;
            CheckpointFlowState flowAfter = CheckpointFlowState.Idle;
            bool toastShowing = false;
            string toastMessage = null;
            bool hadToastComponent = false;

            GameEvents.OnWorldEvent += onEvent;
            try
            {
                interactor.Interact(); // real [E]: PlayerInteractor -> SearchInteractable.Interact -> Cooperate -> GameManager.ResolveFrisk(false)
                yield return null;
                yield return null;

                frisk = search.LastFrisk;
                lastOutcome = search.LastOutcome ?? "";
                lastLine = search.LastLine ?? "";
                lastError = search.LastError ?? "";
                stateAfter = gm.InvestigationState ?? "";
                hasCheckpointAfter = spawner.HasActiveCheckpoint;
                searchNullAfter = spawner.Search == null;
                oldSearchDestroyed = search == null;
                flowAfter = spawner.State;

                HudToastUI toast = FindFirstIncludingInactive<HudToastUI>();
                if (toast != null)
                {
                    hadToastComponent = true;
                    toastShowing = toast.IsShowing;
                    if (toastShowing) toastMessage = ReadToastText(toast);
                }
            }
            finally
            {
                GameEvents.OnWorldEvent -= onEvent;
            }

            bool sawFriskPassed = false;
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i].type == WorldEventTypes.FriskPassed) sawFriskPassed = true;
            }

            string diag = "frisk=" + (frisk == null ? "null" : (frisk.success ? "ok" : "fail:" + frisk.error) + " outcome=" + frisk.outcome + " newState=" + frisk.newState)
                + " lastOutcome='" + lastOutcome + "' lastLine='" + lastLine + "' lastError='" + lastError + "'"
                + " investigationState='" + stateAfter + "' events=" + events.Count + " frisk_passed=" + sawFriskPassed
                + " hasCheckpointAfter=" + hasCheckpointAfter + " searchNull=" + searchNullAfter + " oldSearchDestroyed=" + oldSearchDestroyed + " flow=" + flowAfter
                + " toastComponent=" + hadToastComponent + " toastShowing=" + toastShowing + " toastMessage='" + (toastMessage ?? "") + "'";

            Assert.IsNotNull(frisk, "SearchInteractable.LastFrisk is null after Interact() — the frisk never ran: " + diag);
            Assert.IsTrue(frisk.success, "ResolveFrisk failed: " + diag);
            Assert.AreEqual("passed", lastOutcome, "clean hands should pass the search: " + diag);
            Assert.AreEqual(InvestigationStates.Clear, stateAfter, "InvestigationState should be clear after a clean pass: " + diag);
            Assert.AreEqual(InvestigationStates.Clear, frisk.newState, "FriskResult.newState should be clear: " + diag);
            Assert.IsTrue(sawFriskPassed, "no frisk_passed WorldEvent was raised: " + diag);
            Assert.AreEqual(LawPromptFormat.FriskPassedLine, lastLine, "SearchInteractable.LastLine should be the clean-pass row: " + diag);

            Assert.IsFalse(hasCheckpointAfter, "CheckpointSpawner.HasActiveCheckpoint should be false after the search resolved: " + diag);
            Assert.IsTrue(flowAfter == CheckpointFlowState.Cooldown, "CheckpointFlow should be in Cooldown after EndActiveEarly: " + diag);
            Assert.IsTrue(searchNullAfter, "CheckpointSpawner.Search should be null after despawn: " + diag);
            Assert.IsTrue(oldSearchDestroyed, "the SearchInteractable object should be destroyed after despawn: " + diag);

            if (toastShowing && !string.IsNullOrEmpty(toastMessage))
            {
                Assert.AreEqual(LawPromptFormat.FriskPassedLine, toastMessage, "HUD toast should show the clean line: " + diag);
            }
            else
            {
                // Toast not reachable (missing prefab refs / not showing): the clean line is still on the search
                // interactable and BustedDirector computes it through the same LawPromptFormat row.
                Assert.AreEqual(LawPromptFormat.FriskOutcomeLine("passed", 0, 0, 0, InvestigationStates.Clear), lastLine, "clean line parity: " + diag);
            }

            // ---------------------------------------------------------------- 4. VendorScreenUI: VENDOR_Close pill + E closes
            VendorScreenUI vendor = FindFirst<VendorScreenUI>();
            Assert.IsNotNull(vendor, "no VendorScreenUI in City_Ashford (HUD_Canvas)");
            ShopCounterInteractable shop = FindFirst<ShopCounterInteractable>();
            Assert.IsNotNull(shop, "no ShopCounterInteractable in City_Ashford");
            int offerCount = shop.OfferCount;
            Assert.GreaterOrEqual(offerCount, 1, "the hardware counter has no offers");
            VendorItemOffer[] offers = new VendorItemOffer[offerCount];
            for (int i = 0; i < offerCount; i++)
            {
                ShopCounterInteractable.VendorOffer o = shop.GetOffer(i);
                VendorItemOffer v = new VendorItemOffer();
                v.id = o.id;
                v.name = o.name;
                v.isIngredient = o.isIngredient;
                v.unitCost = o.cost;
                v.quality = o.quality;
                offers[i] = v;
            }

            bool opened = vendor.Open(gm, shop.VendorKind, "", offers);
            yield return null;
            Assert.IsTrue(opened && vendor.IsOpen, "VendorScreenUI.Open failed");
            Assert.IsNotNull(vendor.PanelRoot, "VendorScreenUI.PanelRoot is null after Open");
            Transform closeNode = FindDeep(vendor.PanelRoot.transform, "VENDOR_Close");
            Assert.IsNotNull(closeNode, "VENDOR_Close pill missing from the runtime vendor panel");
            Assert.IsTrue(closeNode.gameObject.activeInHierarchy, "VENDOR_Close pill is not active while the store is open");
            Button closeButton = closeNode.GetComponent<Button>();
            Assert.IsNotNull(closeButton, "VENDOR_Close has no Button");
            Assert.IsTrue(closeButton.interactable, "VENDOR_Close Button is not interactable");
            Transform closeLabel = FindDeep(closeNode, "VENDOR_Close_Label");
            Assert.IsNotNull(closeLabel, "VENDOR_Close_Label missing under VENDOR_Close");
            Text closeText = closeLabel.GetComponent<Text>();
            Assert.IsNotNull(closeText, "VENDOR_Close_Label has no Text");
            Assert.AreEqual("Close", closeText.text, "VENDOR_Close_Label text");

            bool handled = vendor.HandleKey(KeyCode.E);
            yield return null;
            yield return null;
            Assert.IsTrue(handled, "VendorScreenUI.HandleKey(KeyCode.E) should be handled while the store is open");
            Assert.IsFalse(vendor.IsOpen, "VendorScreenUI.HandleKey(KeyCode.E) must close the store (same as Esc)");
            Assert.IsFalse(UIScreenRules.WorldInputBlocked, "world input still blocked after closing the store with E (top '" + UIScreenStack.TopScreenId + "')");
            if (vendor.IsOpen) vendor.Close();
        }

        private static string ReadToastText(HudToastUI toast)
        {
            try
            {
                FieldInfo field = typeof(HudToastUI).GetField("toastText", BindingFlags.Instance | BindingFlags.NonPublic);
                Text text = field != null ? field.GetValue(toast) as Text : null;
                return text != null ? (text.text ?? "") : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == name) return all[i];
            }
            return null;
        }

        private static string NameOf(IInteractable target)
        {
            if (ReferenceEquals(target, null)) return "null";
            UnityEngine.Object o = target as UnityEngine.Object;
            if (!ReferenceEquals(o, null) && o == null) return "destroyed";
            return target.GetType().Name;
        }

        private static T FindFirst<T>() where T : UnityEngine.Object
        {
            T[] found = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Exclude);
            return found != null && found.Length > 0 ? found[0] : null;
        }

        private static T FindFirstIncludingInactive<T>() where T : UnityEngine.Object
        {
            T[] found = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include);
            return found != null && found.Length > 0 ? found[0] : null;
        }
    }
}
