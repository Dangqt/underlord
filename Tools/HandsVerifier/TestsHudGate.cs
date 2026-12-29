using System;
using System.Collections.Generic;
using Underlord.UI;

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// Ada UI/UX audit defect M-1 (HUD layering): runtime HUD roots (HUD_Hotbar + HUD_Pouch, HUD_LawChip,
    /// HUD_VehicleChip, HUD_Minimap) are the last children of HUD_Canvas and used to draw above every
    /// prefab/runtime modal. Fix: HudTitleGate (on HUD_Canvas, [DefaultExecutionOrder(10000)] LateUpdate)
    /// now also fades every active direct "HUD_*" child (CanvasGroup alpha 0, interactable/blocksRaycasts
    /// off) while UIScreenStack.CurrentLayer >= UILayer.LiveOverlay and the top screen is NOT a minigame
    /// ("minigame" / "minigame_template"), and restores the recorded CanvasGroup values when the screen
    /// closes — without ever touching activeSelf (so legitimately inactive widgets stay inactive).
    ///
    /// HudTitleGate.cs needs real UnityEngine/TitleScreenUI/CharacterSelectUI/UIScreenStack, so the
    /// behavioural proof lives in the temp stub harness (T/opencode/theo_hudgate_harness, 712 checks —
    /// real HudTitleGate.cs + real UIScreenRules.cs, 200-frame hidden LateUpdate = 0 bytes allocated).
    /// Here: source guards on the real file + the real UIScreenRules classification table.
    /// </summary>
    public static partial class Tests
    {
        public static void RegisterHudGate(List<KeyValuePair<string, Action>> l)
        {
            l.Add(T("HudGate_Source_LayerMinigameRestoreSemantics", HudGate_Source_LayerMinigameRestoreSemantics));
            l.Add(T("HudGate_RuntimeRoots_AreDirectHudChildren_MinigameIdsMatchRules", HudGate_RuntimeRoots_AreDirectHudChildren_MinigameIdsMatchRules));
        }

        // ------------------------------------------------------------------ 1. gate source guards
        private static void HudGate_Source_LayerMinigameRestoreSemantics()
        {
            string gateSource = ReadSource("UI/HudTitleGate.cs");
            // Code-only view for the "never touches" guards (the class doc explains what it does not touch).
            System.Text.StringBuilder codeBuilder = new System.Text.StringBuilder();
            string[] lines = gateSource.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].TrimStart();
                if (line.StartsWith("///", StringComparison.Ordinal) || line.StartsWith("//", StringComparison.Ordinal)) continue;
                codeBuilder.AppendLine(lines[i]);
            }
            string gate = codeBuilder.ToString();

            // Class shape: on HUD_Canvas, LateUpdate last (after owners' Update/LateUpdate, before render).
            Check.True(gate.IndexOf("[DefaultExecutionOrder(10000)]", StringComparison.Ordinal) >= 0, "gate runs at execution order 10000");
            Check.True(gate.IndexOf("public sealed class HudTitleGate : MonoBehaviour", StringComparison.Ordinal) >= 0, "HudTitleGate class kept");
            Check.True(gate.IndexOf("private void LateUpdate()", StringComparison.Ordinal) >= 0, "LateUpdate driver");
            Check.True(gate.IndexOf("public const string WidgetPrefix = \"HUD_\";", StringComparison.Ordinal) >= 0, "WidgetPrefix kept");
            Check.True(gate.IndexOf("public const float DefaultPollSeconds = 0.15f;", StringComparison.Ordinal) >= 0, "DefaultPollSeconds kept");

            // Public API kept (SceneWiringBuilder wires it; harnesses drive HideWidgets/RestoreWidgets).
            Check.True(gate.IndexOf("public bool HudHidden { get { return _hidden; } }", StringComparison.Ordinal) >= 0, "HudHidden kept");
            Check.True(gate.IndexOf("public int RestoreCount { get { return _hiddenWidgets.Count; } }", StringComparison.Ordinal) >= 0, "RestoreCount kept");
            Check.True(gate.IndexOf("public void HideWidgets()", StringComparison.Ordinal) >= 0, "HideWidgets public");
            Check.True(gate.IndexOf("public void RestoreWidgets()", StringComparison.Ordinal) >= 0, "RestoreWidgets public");

            // Condition: hidden while Title/CSEL shown OR layer >= LiveOverlay and top screen not a minigame.
            Check.True(gate.IndexOf("public const string MinigameScreenId = \"minigame\";", StringComparison.Ordinal) >= 0, "MinigameScreenId const");
            Check.True(gate.IndexOf("public const string MinigameTemplateScreenId = \"minigame_template\";", StringComparison.Ordinal) >= 0, "MinigameTemplateScreenId const");
            Check.True(gate.IndexOf("public static bool HidesForScreen(UILayer layer, string topScreenId)", StringComparison.Ordinal) >= 0, "pure HidesForScreen exposed");
            Check.True(gate.IndexOf("if ((int)layer < (int)UILayer.LiveOverlay) return false;", StringComparison.Ordinal) >= 0, "layer threshold is LiveOverlay");
            Check.True(gate.IndexOf("return !IsMinigameScreen(topScreenId);", StringComparison.Ordinal) >= 0, "minigame top screen excluded");
            Check.True(gate.IndexOf("string.Equals(screenId, MinigameScreenId, StringComparison.Ordinal)", StringComparison.Ordinal) >= 0, "minigame id ordinal compare");
            Check.True(gate.IndexOf("string.Equals(screenId, MinigameTemplateScreenId, StringComparison.Ordinal)", StringComparison.Ordinal) >= 0, "minigame_template id ordinal compare");
            Check.True(gate.IndexOf("bool screenShown = HidesForScreen(UIScreenStack.CurrentLayer, UIScreenStack.TopScreenId);", StringComparison.Ordinal) >= 0, "LateUpdate reads UIScreenStack.CurrentLayer + TopScreenId every frame");
            Check.True(gate.IndexOf("bool hide = _titleShown || screenShown;", StringComparison.Ordinal) >= 0, "title/CSEL and screen conditions combine with OR");
            Check.True(gate.IndexOf("_titleShown = IsTitleShown();", StringComparison.Ordinal) >= 0, "title/CSEL scan kept");
            // The screen condition must NOT sit behind the poll throttle: it is computed after the poll block.
            int pollBlock = gate.IndexOf("if (now >= _nextPoll)", StringComparison.Ordinal);
            int screenRead = gate.IndexOf("bool screenShown = HidesForScreen(", StringComparison.Ordinal);
            Check.True(pollBlock >= 0 && screenRead > pollBlock, "screen check runs after/outside the throttled title poll");

            // Transitions: restore on hide=false, hide every LateUpdate while hidden.
            Check.True(gate.IndexOf("if (!hide) RestoreWidgets();", StringComparison.Ordinal) >= 0, "restore on dismissing");
            Check.True(gate.IndexOf("if (_hidden) HideWidgets();", StringComparison.Ordinal) >= 0, "hide every LateUpdate while hidden");
            Check.True(gate.IndexOf("private void OnDisable()", StringComparison.Ordinal) >= 0 && gate.IndexOf("if (_hidden) RestoreWidgets();", StringComparison.Ordinal) >= 0, "OnDisable restores");

            // Hide mechanism: CanvasGroup fade (never SetActive) — owners keep owning activeSelf.
            Check.True(gate.IndexOf("go.GetComponent<CanvasGroup>()", StringComparison.Ordinal) >= 0, "reuses an owner CanvasGroup");
            Check.True(gate.IndexOf("go.AddComponent<CanvasGroup>()", StringComparison.Ordinal) >= 0, "adds a CanvasGroup when the node has none");
            Check.True(gate.IndexOf("if (group.alpha != 0f) group.alpha = 0f;", StringComparison.Ordinal) >= 0, "fade: alpha 0");
            Check.True(gate.IndexOf("if (group.interactable) group.interactable = false;", StringComparison.Ordinal) >= 0, "fade: interactable off");
            Check.True(gate.IndexOf("if (group.blocksRaycasts) group.blocksRaycasts = false;", StringComparison.Ordinal) >= 0, "fade: blocksRaycasts off");
            Check.True(gate.IndexOf("group.alpha = record.Alpha;", StringComparison.Ordinal) >= 0, "restore: saved alpha");
            Check.True(gate.IndexOf("group.interactable = record.Interactable;", StringComparison.Ordinal) >= 0, "restore: saved interactable");
            Check.True(gate.IndexOf("group.blocksRaycasts = record.BlocksRaycasts;", StringComparison.Ordinal) >= 0, "restore: saved blocksRaycasts");
            Check.True(gate.IndexOf("if (go == null || !go.activeSelf) continue;", StringComparison.Ordinal) >= 0, "inactive widgets are skipped and never recorded");
            Check.True(gate.IndexOf("public float Alpha;", StringComparison.Ordinal) >= 0 && gate.IndexOf("public bool Interactable;", StringComparison.Ordinal) >= 0 && gate.IndexOf("public bool BlocksRaycasts;", StringComparison.Ordinal) >= 0, "per-widget record stores the overwritten values");
            Check.True(gate.IndexOf("_hiddenWidgets.Clear();", StringComparison.Ordinal) >= 0, "restore clears the record");
            Check.True(gate.IndexOf("SetActive(", StringComparison.Ordinal) < 0, "the gate never calls SetActive on HUD widgets");
            Check.True(gate.IndexOf(".activeInHierarchy", StringComparison.Ordinal) < 0, "no activeInHierarchy tricks");

            // Direct-children scan by prefix; late roots picked up because the loop runs every hidden frame.
            Check.True(gate.IndexOf("child.name.StartsWith(WidgetPrefix, StringComparison.Ordinal)", StringComparison.Ordinal) >= 0, "direct HUD_* children scanned by ordinal prefix");
            Check.True(gate.IndexOf("for (int i = 0; i < transform.childCount; i++)", StringComparison.Ordinal) >= 0, "walks transform children");
            Check.True(gate.IndexOf("ReferenceEquals(record.Go, go)", StringComparison.Ordinal) >= 0, "same node is never recorded twice");

            // Deterministic / read-only / presentational only.
            Check.True(gate.IndexOf("UnityEngine.Random", StringComparison.Ordinal) < 0, "no UnityEngine.Random");
            Check.True(gate.IndexOf("DateTime", StringComparison.Ordinal) < 0, "no DateTime");
            Check.True(gate.IndexOf("Guid", StringComparison.Ordinal) < 0, "no Guid");
            Check.True(gateSource.IndexOf("Time.timeScale", StringComparison.Ordinal) < 0 || gate.IndexOf("Time.timeScale", StringComparison.Ordinal) < 0, "never touches Time.timeScale");
            Check.True(gate.IndexOf("timeScale", StringComparison.Ordinal) < 0, "no timeScale in code");
            Check.True(gate.IndexOf("WorldState", StringComparison.Ordinal) < 0 && gate.IndexOf("GameManager", StringComparison.Ordinal) < 0, "no WorldState / GameManager access");
            Check.True(gate.IndexOf("Input.", StringComparison.Ordinal) < 0, "reads no input");
            Check.True(gate.IndexOf("new List<HiddenWidget>", StringComparison.Ordinal) >= 0 && gate.IndexOf("new HiddenWidget", StringComparison.Ordinal) >= 0, "records allocated only for a newly hidden widget");
            Check.True(gate.IndexOf("System.Linq", StringComparison.Ordinal) < 0 && gate.IndexOf("using System.Linq", StringComparison.Ordinal) < 0, "no LINQ (no per-frame allocations)");
            Check.True(CountOf(gate, "foreach") == 0, "no foreach in the gate");
        }

        private static int CountOf(string text, string needle)
        {
            int n = 0, i = 0;
            while ((i = text.IndexOf(needle, i, StringComparison.Ordinal)) >= 0) { n++; i += needle.Length; }
            return n;
        }

        // ------------------------------------------------------------------ 2. runtime roots + minigame ids
        private static void HudGate_RuntimeRoots_AreDirectHudChildren_MinigameIdsMatchRules()
        {
            // Runtime roots are built directly under the HUD_Canvas transform with "HUD_*" names, so the
            // gate's direct-child scan covers them (HUD_Pouch is a child of HUD_Hotbar and hides with it).
            string hotbar = ReadSource("UI/HotbarHudUI.cs");
            string law = ReadSource("UI/LawStatusHudUI.cs");
            string vehicle = ReadSource("UI/VehicleHudUI.cs");
            string minimap = ReadSource("UI/MinimapHudUI.cs");
            string hud = ReadSource("UI/HudController.cs");
            Check.True(hotbar.IndexOf("public const string RootName = \"HUD_Hotbar\";", StringComparison.Ordinal) >= 0, "HotbarHudUI root HUD_Hotbar");
            Check.True(hotbar.IndexOf("public const string KeycapBadgeName = \"HUD_Keycap\";", StringComparison.Ordinal) >= 0, "HotbarHudUI keycap badge HUD_Keycap");
            Check.True(hotbar.IndexOf("public const string PouchName = \"HUD_Pouch\";", StringComparison.Ordinal) >= 0, "HotbarHudUI pouch HUD_Pouch (child of HUD_Hotbar)");
            Check.True(law.IndexOf("public const string RootName = \"HUD_LawChip\";", StringComparison.Ordinal) >= 0, "LawStatusHudUI root HUD_LawChip");
            Check.True(vehicle.IndexOf("public const string RootName = \"HUD_VehicleChip\";", StringComparison.Ordinal) >= 0, "VehicleHudUI root HUD_VehicleChip");
            Check.True(minimap.IndexOf("public const string RootName = \"HUD_Minimap\";", StringComparison.Ordinal) >= 0, "MinimapHudUI root HUD_Minimap");
            Check.True(minimap.IndexOf("Transform parent = _parentOverride != null ? _parentOverride : transform;", StringComparison.Ordinal) >= 0, "MinimapHudUI builds HUD_Minimap directly under its own transform (HUD_Canvas)");
            Check.True(minimap.IndexOf("_root = UiKit.RectOf(UiKit.NewUiObject(RootName, parent));", StringComparison.Ordinal) >= 0, "HUD_Minimap is a direct child of HUD_Canvas");
            Check.True(law.IndexOf("Transform parent = _parentOverride != null ? _parentOverride : transform;", StringComparison.Ordinal) >= 0, "LawStatusHudUI builds HUD_LawChip directly under HUD_Canvas");
            Check.True(vehicle.IndexOf("if (parent.GetComponentInParent<Canvas>() == null)", StringComparison.Ordinal) >= 0, "VehicleHudUI builds HUD_VehicleChip under the canvas ancestor");
            // The prefab's still-minigame widget is MG_Panel (not "HUD_*"), so the gate's HUD_* scan never touches it.
            Check.True(hud.IndexOf("HudTitleGate", StringComparison.Ordinal) < 0, "HudController does not reference the gate (owner-agnostic)");

            // Gate wired on HUD_Canvas by SceneWiringBuilder.
            string wiring = ReadSource("../Editor/SceneWiringBuilder.cs");
            Check.True(wiring.IndexOf("Add<HudTitleGate>(hud, ctx);", StringComparison.Ordinal) >= 0, "SceneWiringBuilder still adds HudTitleGate on the HUD canvas");

            // Gate's minigame exclusion ids == the real UIScreenRules ids for the minigame panels, and only
            // those two built-in types are minigame-flagged.
            Check.Equal("minigame", UIScreenRules.ScreenIdFor("MinigameHudController"), "MinigameHudController id");
            Check.Equal("minigame_template", UIScreenRules.ScreenIdFor("MinigameTemplateHud"), "MinigameTemplateHud id");
            Check.True(UIScreenRules.IsMinigameType("MinigameHudController") && UIScreenRules.IsMinigameType("MinigameTemplateHud"), "both minigame panels flagged minigame");
            string rules = ReadSource("Gameplay/Economy/UIScreenRules.cs");
            Check.Equal(2, CountOf(rules, "minigame = true;"), "exactly two minigame-flagged built-in screen types in UIScreenRules");
            Check.True(rules.IndexOf("case \"minigamehudcontroller\": layer = UILayer.LiveOverlay; screenId = \"minigame\"; minigame = true; return true;", StringComparison.Ordinal) >= 0, "MinigameHudController classified minigame/LiveOverlay");
            Check.True(rules.IndexOf("case \"minigametemplatehud\": layer = UILayer.LiveOverlay; screenId = \"minigame_template\"; minigame = true; return true;", StringComparison.Ordinal) >= 0, "MinigameTemplateHud classified minigame_template/LiveOverlay");

            // Every other built-in screen the gate must hide for sits at LiveOverlay+ and is not a minigame.
            string[] hideTypes = { "PhoneController", "PhoneTabsUI", "DialogueUI", "DialogueRunner", "WorldMapController", "ContainerScreenUI", "VendorScreenUI", "RecipeBenchUI",
                "TitleScreenUI", "WarRoomUI", "CrisisModalUI", "CharacterSelectUI", "SitDownUI", "EndingUI", "AwayDigestUI", "RunOutcomeUI", "WorldReportUI",
                "SleepSummaryUI", "BustedUI", "StaffClipboardUI", "TributePromptUI", "ReadingUI", "CharterBoardUI", "ContactsDossierUI", "CreditsUI",
                "PauseMenuUI", "SettingsUI", "SaveSlotsUI", "SaveLoadUI", "ConfirmModalUI", "ConfirmDialogUI" };
            for (int i = 0; i < hideTypes.Length; i++)
            {
                string type = hideTypes[i];
                Check.True(UIScreenRules.IsKnownScreenType(type), type + " is a known built-in screen");
                Check.False(UIScreenRules.IsMinigameType(type), type + " is not a minigame screen (gate hides the HUD for it)");
                Check.True((int)UIScreenRules.LayerFor(type) >= (int)UILayer.LiveOverlay, type + " is at LiveOverlay or above");
                Check.True(UIScreenRules.ScreenIdFor(type) != "minigame" && UIScreenRules.ScreenIdFor(type) != "minigame_template", type + " id is neither minigame id");
            }
        }
    }
}
