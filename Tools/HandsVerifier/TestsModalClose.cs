using System;
using System.Collections.Generic;
using Underlord.UI;

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// Ada UI/UX audit m-5 (MAJOR): every modal screen that frees the cursor must have a clickable exit.
    /// Source guards for the 11 screens that were Esc-only (CharterBoardUI, ContactsDossierUI, ContainerScreenUI,
    /// ReadingUI, VehiclePanelUI, RecipeBenchUI, SettingsUI, CreditsUI, SleepSummaryUI, BustedUI, TributePromptUI):
    /// each runtime builder creates one "&lt;PREFIX&gt;_Close" ui_pill (UiKit.Pill, UiKit.Panel2, 132x44, top-right
    /// anchor) with a "&lt;PREFIX&gt;_Close_Label" Text, a Button and an onClick listener that closes the screen
    /// (Tribute: the existing "Remind me later" handler, label "Later"). Also guards the SettingsUI ClosedThisFrame
    /// key guard and the ConfirmModalUI Canvas-host fallback. UI files need real uGUI, so these are source guards
    /// (the same files are compiled by the csc checker).
    /// </summary>
    public static partial class Tests
    {
        public static void RegisterModalClose(List<KeyValuePair<string, Action>> l)
        {
            l.Add(T("ModalClose_AllElevenScreens_HaveClickableExitPill_SourceGuard", ModalClose_AllElevenScreens_HaveClickableExitPill_SourceGuard));
            l.Add(T("ModalClose_Settings_ClosedThisFrameGuard_And_ConfirmFallbackHost_SourceGuard", ModalClose_Settings_ClosedThisFrameGuard_And_ConfirmFallbackHost_SourceGuard));
        }

        private static void ModalClose_Screen(string file, string prefix, string label)
        {
            string src = ReadSource("UI/" + file);
            Check.True(src.Contains("public const string CloseNodeName = \"" + prefix + "_Close\";"), file + ": CloseNodeName " + prefix + "_Close");
            Check.True(src.Contains("public const string CloseLabelNodeName = \"" + prefix + "_Close_Label\";"), file + ": CloseLabelNodeName " + prefix + "_Close_Label");
            Check.True(src.Contains("private Button _closeButton;"), file + ": _closeButton field");
            int i = src.IndexOf("CloseNodeName, UiKit.Pill(), UiKit.Panel2,", StringComparison.Ordinal);
            Check.True(i > 0, file + ": close pill uses UiKit.Pill() + UiKit.Panel2");
            string tail = src.Substring(i, Math.Min(700, src.Length - i));
            Check.True(tail.Contains("1f, 1f, 1f, 1f,"), file + ": close pill anchored top-right");
            Check.True(tail.Contains("132f, 44f, true);"), file + ": close pill 132x44 + raycast");
            Check.True(tail.Contains("_closeButton = closeChip.gameObject.AddComponent<Button>();"), file + ": close pill has a Button");
            Check.True(tail.Contains("UiKit.MakeText(closeChip.transform, CloseLabelNodeName, \"" + label + "\", 16, UiKit.Cream, true, TextAnchor.MiddleCenter,"), file + ": close label text \"" + label + "\" 16 Bold cream");
            Check.True(tail.Contains("UiKit.Stretch(UiKit.RectOf(closeLabel.gameObject), 4f, 2f, 4f, 2f);"), file + ": label stretched in the pill");
        }

        private static void ModalClose_AllElevenScreens_HaveClickableExitPill_SourceGuard()
        {
            // 9 "Close" screens (8 via HandleCloseClicked at build, Credits via OnCloseClicked, Reading/Settings via _closeAction).
            string[] closeScreens = { "CharterBoardUI.cs", "ContactsDossierUI.cs", "ContainerScreenUI.cs", "ReadingUI.cs", "VehiclePanelUI.cs", "RecipeBenchUI.cs", "SettingsUI.cs", "CreditsUI.cs", "SleepSummaryUI.cs", "BustedUI.cs" };
            string[] closePrefixes = { "CHARTER", "DOSSIER", "STG", "READING", "VEHICLE", "BENCH", "SETTINGS", "CREDITS", "SLEEP", "BUSTED" };
            for (int k = 0; k < closeScreens.Length; k++)
            {
                ModalClose_Screen(closeScreens[k], closePrefixes[k], "Close");
            }
            foreach (string f in new[] { "CharterBoardUI.cs", "ContactsDossierUI.cs", "ContainerScreenUI.cs", "VehiclePanelUI.cs", "RecipeBenchUI.cs", "SleepSummaryUI.cs", "BustedUI.cs" })
            {
                string src = ReadSource("UI/" + f);
                Check.True(src.Contains("private void HandleCloseClicked()\n        {\n            Close();\n        }"), f + ": HandleCloseClicked calls Close()");
                Check.True(src.Contains("_closeButton.onClick.AddListener(HandleCloseClicked);"), f + ": onClick wired to HandleCloseClicked");
            }
            foreach (string f in new[] { "ReadingUI.cs", "SettingsUI.cs" })
            {
                string src = ReadSource("UI/" + f);
                Check.True(src.Contains("_closeButton.onClick.AddListener(_closeAction);"), f + ": onClick wired via _closeAction in BindButtons");
                Check.True(src.Contains("_closeButton.onClick.RemoveListener(_closeAction);"), f + ": onClick removed in UnbindButtons");
                Check.True(src.Contains("_closeAction = delegate { Close(); };"), f + ": _closeAction calls Close()");
            }
            {
                string src = ReadSource("UI/CreditsUI.cs");
                Check.True(src.Contains("_closeButton.onClick.AddListener(_closeAction);") && src.Contains("_closeButton.onClick.RemoveListener(_closeAction);"), "CreditsUI: onClick bound/unbound");
                Check.True(src.Contains("_closeAction = OnCloseClicked;") && src.Contains("private void OnCloseClicked()\n        {\n            Close();\n        }"), "CreditsUI: OnCloseClicked calls Close()");
            }
            // Tribute: explicit exit is the snooze ("Remind me later"), same as Esc -> label "Later", bound to HandleLaterClicked.
            ModalClose_Screen("TributePromptUI.cs", "TRIBUTE", "Later");
            {
                string src = ReadSource("UI/TributePromptUI.cs");
                Check.True(src.Contains("_closeButton.onClick.AddListener(HandleLaterClicked);"), "TributePromptUI: Later pill uses the existing HandleLaterClicked (Close / snooze)");
                Check.True(src.Contains("private void HandleLaterClicked()\n        {\n            Close();\n        }"), "TributePromptUI: HandleLaterClicked calls Close()");
            }
            // Existing Esc handlers are untouched (the pill is an addition, not a replacement).
            Check.True(ReadSource("UI/CharterBoardUI.cs").Contains("CharterBoardFormat.KeyAction("), "CharterBoardUI keys unchanged");
            Check.True(ReadSource("UI/ContactsDossierUI.cs").Contains("ContactsDossierFormat.KeyAction("), "ContactsDossierUI keys unchanged");
            Check.True(ReadSource("UI/ContainerScreenUI.cs").Contains("ContainerScreenFormat.KeyAction("), "ContainerScreenUI keys unchanged");
            Check.True(ReadSource("UI/VehiclePanelUI.cs").Contains("VehicleFormat.KeyAction("), "VehiclePanelUI keys unchanged");
            Check.True(ReadSource("UI/RecipeBenchUI.cs").Contains("RecipeBenchFormat.KeyAction("), "RecipeBenchUI keys unchanged");
        }

        private static void ModalClose_Settings_ClosedThisFrameGuard_And_ConfirmFallbackHost_SourceGuard()
        {
            string settings = ReadSource("UI/SettingsUI.cs");
            int guard = settings.IndexOf("if (UIScreenStack.ClosedThisFrame) return;", StringComparison.Ordinal);
            int top = settings.IndexOf("if (!IsTopScreen()) return;", StringComparison.Ordinal);
            int update = settings.IndexOf("private void Update()", StringComparison.Ordinal);
            Check.True(update > 0 && guard > update && top > guard, "SettingsUI.Update: ClosedThisFrame guard sits before the IsTopScreen guard");

            string confirm = ReadSource("UI/ConfirmModalUI.cs");
            Check.True(confirm.Contains("GameObject.Find(\"HUD_Canvas\")"), "ConfirmModalUI fallback finds HUD_Canvas");
            Check.True(confirm.Contains("FindAnyObjectByType<Canvas>(FindObjectsInactive.Include)"), "ConfirmModalUI fallback falls back to any Canvas");
            Check.True(confirm.Contains("go.transform.SetParent(host, false);"), "ConfirmModalUI fallback parents under the canvas host");
            Check.True(confirm.Contains("if (host == null) return null;"), "ConfirmModalUI never creates a bare root GO without a Canvas");
        }
    }
}
