using System;
using System.Collections.Generic;
using System.IO;
using Underlord.Gameplay;
using Underlord.UI;

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// Still minigame prompt copy (hints pass): the keycap badge must say the input is a HOLD for the
    /// pour ("X" + "HOLD TO POUR") and a TAP for the shake ("S" + "TAP TO SHAKE"), matching the real
    /// input handlers:
    ///   Pour  = PlayerControls "Pour" (X), held: MixStationInput.Update -> station.SetPourHeld(IsPressed)
    ///           every frame; releasing pauses the fill (MixStation.SetPourHeld / PourTiming).
    ///   Shake = PlayerControls "Shake" (S), press: MixStationInput.OnShakePerformed -> BeginShake()
    ///           (when Prompt == Shake) or LockShake() (while Shaking). A release does nothing.
    /// So "HOLD S" would be a lie. Also guards the label-box fit contract and that the generated
    /// HUD_Canvas.prefab + Editor/HudPrefabBuilder.cs stay in sync with MinigameHudFormat, and that
    /// the prefab placeholder hints for the phone / ending match the runtime copy.
    /// </summary>
    public static partial class Tests
    {
        public static void RegisterMinigameHints(List<KeyValuePair<string, Action>> l)
        {
            l.Add(T("StillHints_PourIsHold_ShakeIsTap_KeysAndLabels", StillHints_PourIsHold_ShakeIsTap_KeysAndLabels));
            l.Add(T("StillHints_LabelFit_And_SourceSync", StillHints_LabelFit_And_SourceSync));
            l.Add(T("PrefabPlaceholders_PhoneAndEnding_MatchRuntimeCopy", PrefabPlaceholders_PhoneAndEnding_MatchRuntimeCopy));
            l.Add(T("PauseLegend_SourceGuard_LegendInRuntimePanel", PauseLegend_SourceGuard_LegendInRuntimePanel));
        }

        // ------------------------------------------------------------------ 4. pause controls legend (source guard)

        private static void PauseLegend_SourceGuard_LegendInRuntimePanel()
        {
            // PauseMenuFormat (UL.Gameplay) is compiled + tested by Tools/WarRoomVerifier (EditMode
            // PauseMenuFormatTests.ControlsLegend_*). AAA Wave 5: sectioned two-column legend. Here:
            // source guards that the runtime pause panel renders both columns inside the widened
            // card with no overlap (detailed format guards live in TestsHudPolish.PauseMenuLegend).
            string format = ReadSource("Gameplay/Economy/PauseMenuFormat.cs");
            Check.True(format.IndexOf("public const string LegendMovementRow = \"[WASD] Move · [Shift] Sprint\";", StringComparison.Ordinal) >= 0, "Movement row copy");
            Check.True(format.IndexOf("public const string LegendInteractRow = \"[E] Interact · [I] Bag · [Tab] Phone\";", StringComparison.Ordinal) >= 0, "Interact row copy (incl. [I] Bag inventory)");
            Check.True(format.IndexOf("public const string LegendMenusRow = \"[M] Map · [R] War Room · [J] Charter\";", StringComparison.Ordinal) >= 0, "Menus row copy");
            Check.True(format.IndexOf("public const string LegendScreensRow = \"[O] Contacts · [K] Clipboard · [V] Reading\";", StringComparison.Ordinal) >= 0, "Screens row copy");
            Check.True(format.IndexOf("public const string LegendExtrasRow = \"[Esc] Pause · Still: hold [X] pour, tap [S] shake\";", StringComparison.Ordinal) >= 0, "Extras row copy");
            Check.True(format.IndexOf("public const string Hint = \"[W/S] select · [Enter] confirm · [Esc] resume\";", StringComparison.Ordinal) >= 0, "Pause hint copy unchanged");

            string ui = ReadSource("UI/PauseMenuUI.cs");
            Check.True(ui.IndexOf("UiKit.MakeText(frame, \"PAUSE_Controls_Headers\", PauseMenuFormat.LegendHeaders, 16, UiKit.Amber, true, TextAnchor.UpperLeft,", StringComparison.Ordinal) >= 0, "PAUSE_Controls_Headers built: 16 Bold amber headers");
            Check.True(ui.IndexOf("0.5f, 1f, 0f, 1f, -218f, -584f, 100f, 108f);", StringComparison.Ordinal) >= 0, "header rect: x -218, y -584, 100 x 108");
            Check.True(ui.IndexOf("UiKit.MakeText(frame, \"PAUSE_Controls\", PauseMenuFormat.LegendEntries, 16, UiKit.Muted, false, TextAnchor.UpperLeft,", StringComparison.Ordinal) >= 0, "PAUSE_Controls built: 16 muted entries");
            Check.True(ui.IndexOf("0.5f, 1f, 0f, 1f, -104f, -584f, 420f, 108f);", StringComparison.Ordinal) >= 0, "entries rect: x -104, y -584, 420 x 108");
            Check.True(ui.IndexOf("0f, 0f, 760f, 760f, true);", StringComparison.Ordinal) >= 0, "PAUSE_Frame 760 x 760");
            Check.True(ui.IndexOf("0f, 0f, 760f, 760f, false);", StringComparison.Ordinal) >= 0, "PAUSE_Outline 760 x 760");
            Check.True(ui.IndexOf("SetText(controlsHeadersText, PauseMenuFormat.LegendHeaders);", StringComparison.Ordinal) >= 0, "Refresh writes the headers");
            Check.True(ui.IndexOf("SetText(controlsText, PauseMenuFormat.LegendEntries);", StringComparison.Ordinal) >= 0, "Refresh writes the entries");
            Check.True(ui.IndexOf("UiKit.MakeText(frame, \"PAUSE_Hint\", PauseMenuFormat.Hint, 17, UiKit.Muted, false, TextAnchor.MiddleCenter,\n                0.5f, 0f, 0.5f, 0f, 0f, 22f, 660f, 26f);", StringComparison.Ordinal) >= 0, "PAUSE_Hint stays bottom-anchored y 22");
            // No overlap inside the 760 card: feedback -540..-566, legend -584..-692, hint -712..-738.
            Check.True(584f + 108f <= 760f - 22f - 26f - 20f, "legend block clears PAUSE_Hint by >= 20 px");
            Check.True(540f + 26f <= 584f, "legend block starts below the feedback band");
            // The legend only lists real world hotkeys; pour is hold, shake is tap.
            Check.True(ui.IndexOf("stillPrompt\"", StringComparison.Ordinal) < 0, "no stray stillPrompt field");
        }

        // ------------------------------------------------------------------ 1. MinigameHudFormat copy

        private static void StillHints_PourIsHold_ShakeIsTap_KeysAndLabels()
        {
            // Copy.
            Check.Equal("HOLD TO POUR", MinigameHudFormat.PromptLabelPour, "pour label says HOLD");
            Check.Equal("TAP TO SHAKE", MinigameHudFormat.PromptLabelShake, "shake label says TAP (press, not hold)");
            Check.Equal("X", MinigameHudFormat.PromptKeyPour, "pour key glyph X");
            Check.Equal("S", MinigameHudFormat.PromptKeyShake, "shake key glyph S");
            Check.True(MinigameHudFormat.PromptLabelPour.IndexOf("HOLD", StringComparison.Ordinal) == 0, "pour label starts with HOLD");
            Check.False(MinigameHudFormat.PromptLabelShake.IndexOf("HOLD", StringComparison.Ordinal) >= 0, "shake label never says HOLD");
            Check.Equal("SWEET SPOT", MinigameHudFormat.MeterLabel, "meter label unchanged");

            // Mapping for every MixPrompt value.
            Check.Equal("X", MinigameHudFormat.PromptKey(MixPrompt.Pour), "PromptKey(Pour)");
            Check.Equal("HOLD TO POUR", MinigameHudFormat.PromptLabel(MixPrompt.Pour), "PromptLabel(Pour)");
            Check.Equal("S", MinigameHudFormat.PromptKey(MixPrompt.Shake), "PromptKey(Shake)");
            Check.Equal("TAP TO SHAKE", MinigameHudFormat.PromptLabel(MixPrompt.Shake), "PromptLabel(Shake)");
            Check.Equal("", MinigameHudFormat.PromptKey(MixPrompt.None), "PromptKey(None) empty");
            Check.Equal("", MinigameHudFormat.PromptKey(MixPrompt.LoadBase), "PromptKey(LoadBase) empty");
            Check.Equal("", MinigameHudFormat.PromptKey(MixPrompt.Collect), "PromptKey(Collect) empty");
            Check.Equal("", MinigameHudFormat.PromptLabel(MixPrompt.None), "PromptLabel(None) empty");
            Check.Equal("", MinigameHudFormat.PromptLabel(MixPrompt.LoadBase), "PromptLabel(LoadBase) empty (generic [E] prompt owns it)");
            Check.Equal("", MinigameHudFormat.PromptLabel(MixPrompt.Collect), "PromptLabel(Collect) empty (generic [E] prompt owns it)");

            // Visibility unchanged: the badge shows only for Pour / Shake.
            Check.True(MinigameHudFormat.ShowsPrompt(MixPrompt.Pour), "ShowsPrompt(Pour)");
            Check.True(MinigameHudFormat.ShowsPrompt(MixPrompt.Shake), "ShowsPrompt(Shake)");
            Check.False(MinigameHudFormat.ShowsPrompt(MixPrompt.None), "ShowsPrompt(None)");
            Check.False(MinigameHudFormat.ShowsPrompt(MixPrompt.LoadBase), "ShowsPrompt(LoadBase)");
            Check.False(MinigameHudFormat.ShowsPrompt(MixPrompt.Collect), "ShowsPrompt(Collect)");

            // The runtime controller writes exactly these format strings, and its comments no longer say "X POUR" / "S SHAKE".
            string controller = ReadSource("UI/MinigameHudController.cs");
            Check.True(controller.IndexOf("MinigameHudFormat.PromptLabel(prompt)", StringComparison.Ordinal) >= 0, "controller reads PromptLabel(prompt)");
            Check.True(controller.IndexOf("MinigameHudFormat.PromptKey(prompt)", StringComparison.Ordinal) >= 0, "controller reads PromptKey(prompt)");
            Check.False(controller.IndexOf("\"X POUR\"", StringComparison.Ordinal) >= 0, "controller no longer mentions X POUR");
            Check.False(controller.IndexOf("\"S SHAKE\"", StringComparison.Ordinal) >= 0, "controller no longer mentions S SHAKE");
            Check.False(controller.IndexOf("(\"POUR\" / \"SHAKE\")", StringComparison.Ordinal) >= 0, "controller label comment updated");

            // TEMPLATE minigames (MinigameTemplateFormat, separate system) already say HOLD only where a hold exists:
            // HoldFill = HOLD SPACE / CLICK · RELEASE IN THE BAND; TimingBar = SPACE / CLICK (tap); ClickSort / SpotTheTell = keys.
            Check.Equal("HOLD SPACE / CLICK · RELEASE IN THE BAND", MinigameTemplateFormat.HintHoldFill, "HoldFill hint still says HOLD");
            Check.Equal("SPACE / CLICK", MinigameTemplateFormat.HintTimingBar, "TimingBar hint");
            Check.Equal("1-6 OR CLICK A SLOT", MinigameTemplateFormat.HintClickSort, "ClickSort hint");
            Check.Equal("[A] APPROVE · [D] FLAG", MinigameTemplateFormat.HintSpotTheTell, "SpotTheTell hint");
        }

        // ------------------------------------------------------------------ 2. label box fit + builder/prefab sync

        internal static string Block(string yaml, string name)
        {
            // Unity YAML: each object / component is its own "--- !u!<class> &<id>" document. Find the GameObject
            // document whose m_Name is <name>, read its fileID, then return that document plus every component
            // document that points back at it (m_GameObject: {fileID: <id>}).
            string[] docs = yaml.Split(new string[] { "\n--- !u!" }, StringSplitOptions.None);
            string nameLine = "\n  m_Name: " + name + "\n";
            string id = null;
            string gameObjectDoc = null;
            for (int i = 0; i < docs.Length; i++)
            {
                string d = docs[i];
                if (d.IndexOf("\nGameObject:\n", StringComparison.Ordinal) < 0) continue;
                if (d.IndexOf(nameLine, StringComparison.Ordinal) < 0) continue;
                int amp = d.IndexOf('&');
                Check.True(amp >= 0, "GameObject document for " + name + " has a fileID");
                int eol = d.IndexOf('\n', amp);
                id = d.Substring(amp + 1, eol - amp - 1).Trim();
                gameObjectDoc = d;
                break;
            }
            Check.True(id != null, "prefab has GameObject m_Name: " + name);
            string back = "m_GameObject: {fileID: " + id + "}";
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.Append(gameObjectDoc);
            for (int i = 0; i < docs.Length; i++)
            {
                if (docs[i].IndexOf(back, StringComparison.Ordinal) >= 0) sb.Append("\n").Append(docs[i]);
            }
            return sb.ToString();
        }

        internal static string PrefabText()
        {
            string path = Path.GetFullPath(Path.Combine(ScriptsDir, "../Prefabs/UI/HUD_Canvas.prefab"));
            Check.True(File.Exists(path), "HUD_Canvas.prefab exists at " + path);
            return File.ReadAllText(path);
        }

        private static void StillHints_LabelFit_And_SourceSync()
        {
            // Geometry contract: 34 Bold; "HOLD TO POUR" measures ~260.0 px, "TAP TO SHAKE" ~249.4 px in Arial Bold 34
            // (PIL, /System/Library/Fonts/Supplemental/Arial Bold.ttf), so the label box is 326 px (14 px right margin
            // inside the 420 px badge). Budget check: 12 chars x 22 px = 264 px <= 326 px with slack.
            Check.Equal(34, MinigameHudFormat.PromptLabelFontSize, "label font size 34 Bold (17 px at 960x540 half scale)");
            Check.Equal(420f, MinigameHudFormat.PromptBadgeWidth, "badge width 420");
            Check.Equal(64f, MinigameHudFormat.PromptBadgeHeight, "badge height 64");
            Check.Equal(326f, MinigameHudFormat.PromptLabelWidth, "label width 326");
            Check.Equal(56f, MinigameHudFormat.PromptLabelHeight, "label height 56");
            Check.True(MinigameHudFormat.PromptLabelPour.Length <= 12, "pour label <= 12 chars");
            Check.True(MinigameHudFormat.PromptLabelShake.Length <= 12, "shake label <= 12 chars");
            Check.True(MinigameHudFormat.PromptLabelPour.Length * 22f <= MinigameHudFormat.PromptLabelWidth - 30f, "pour label fits 326 px with 30 px slack");
            Check.True(MinigameHudFormat.PromptLabelShake.Length * 22f <= MinigameHudFormat.PromptLabelWidth - 30f, "shake label fits 326 px with 30 px slack");
            Check.True(80f + MinigameHudFormat.PromptLabelWidth <= MinigameHudFormat.PromptBadgeWidth - 14f, "label box ends >= 14 px inside the badge");

            // Prefab (string/number-only edit): placeholder text + rects match the format + builder.
            string prefab = PrefabText();
            string badge = Block(prefab, "MG_Prompt_Badge");
            Check.True(badge.IndexOf("m_AnchoredPosition: {x: 0, y: 184}", StringComparison.Ordinal) >= 0, "badge stays at bottom-centre y 184");
            Check.True(badge.IndexOf("m_SizeDelta: {x: 420, y: 64}", StringComparison.Ordinal) >= 0, "prefab MG_Prompt_Badge 420 x 64");
            Check.False(badge.IndexOf("m_SizeDelta: {x: 340, y: 64}", StringComparison.Ordinal) >= 0, "prefab badge no longer 340 wide");
            string label = Block(prefab, "MG_Prompt_Label");
            Check.True(label.IndexOf("m_SizeDelta: {x: 326, y: 56}", StringComparison.Ordinal) >= 0, "prefab MG_Prompt_Label 326 x 56");
            Check.True(label.IndexOf("m_AnchoredPosition: {x: 80, y: 0}", StringComparison.Ordinal) >= 0, "prefab label stays at x 80 (left-mid)");
            Check.True(label.IndexOf("m_FontSize: 34", StringComparison.Ordinal) >= 0, "prefab label font 34");
            Check.True(label.IndexOf("m_Text: HOLD TO POUR", StringComparison.Ordinal) >= 0, "prefab MG_Prompt_Label placeholder = HOLD TO POUR");
            Check.False(label.IndexOf("m_Text: POUR", StringComparison.Ordinal) >= 0, "prefab MG_Prompt_Label no longer says POUR");
            string keyLabel = Block(prefab, "MG_Prompt_Key_Text");
            Check.True(keyLabel.IndexOf("m_Text: X", StringComparison.Ordinal) >= 0, "prefab keycap glyph stays X");

            // Builder source: uses the format constants, so a rebuild produces the same badge + placeholder.
            string builder = ReadSource("../Editor/HudPrefabBuilder.cs");
            Check.True(builder.IndexOf("Underlord.UI.MinigameHudFormat.PromptBadgeWidth", StringComparison.Ordinal) >= 0, "builder badge width from format");
            Check.True(builder.IndexOf("Underlord.UI.MinigameHudFormat.PromptBadgeHeight", StringComparison.Ordinal) >= 0, "builder badge height from format");
            Check.True(builder.IndexOf("Underlord.UI.MinigameHudFormat.PromptLabelWidth", StringComparison.Ordinal) >= 0, "builder label width from format");
            Check.True(builder.IndexOf("Underlord.UI.MinigameHudFormat.PromptLabelHeight", StringComparison.Ordinal) >= 0, "builder label height from format");
            Check.True(builder.IndexOf("Underlord.UI.MinigameHudFormat.PromptLabelPour", StringComparison.Ordinal) >= 0, "builder placeholder = PromptLabelPour");
            Check.True(builder.IndexOf("Underlord.UI.MinigameHudFormat.PromptKeyPour", StringComparison.Ordinal) >= 0, "builder key glyph = PromptKeyPour");
            Check.False(builder.IndexOf("\"POUR\", 34", StringComparison.Ordinal) >= 0, "builder no longer hardcodes POUR");
            Check.False(builder.IndexOf("V2(340f, 64f)", StringComparison.Ordinal) >= 0, "builder no longer hardcodes 340 x 64");
            Check.False(builder.IndexOf("V2(246f, 56f)", StringComparison.Ordinal) >= 0, "builder no longer hardcodes 246 x 56");
        }

        // ------------------------------------------------------------------ 3. stale prefab placeholder hints

        private static void PrefabPlaceholders_PhoneAndEnding_MatchRuntimeCopy()
        {
            // Runtime copy: PhoneController.ApplyHint writes "[Tab] close" (toggleKey Tab; + " · [C] Crew/[C] Feed" with a crew page);
            // EndingUI.ApplyStaticText writes SyndicateFormat.EndingHint = "[Enter] return to title".
            string phone = Block(PrefabText(), "PHONE_Hint");
            Check.True(phone.IndexOf("m_Text: '[Tab] close'", StringComparison.Ordinal) >= 0, "prefab PHONE_Hint placeholder = '[Tab] close'");
            Check.False(phone.IndexOf("m_Text: '[Tab] Close'", StringComparison.Ordinal) >= 0, "prefab PHONE_Hint no longer '[Tab] Close'");
            string ending = Block(PrefabText(), "ENDING_Hint");
            Check.True(ending.IndexOf("m_Text: '[Enter] return to title'", StringComparison.Ordinal) >= 0, "prefab ENDING_Hint placeholder = '[Enter] return to title'");
            Check.False(ending.IndexOf("m_Text: '[Enter] Return to title'", StringComparison.Ordinal) >= 0, "prefab ENDING_Hint no longer '[Enter] Return to title'");

            // The builder that regenerates the prefab carries the same copy.
            string builder = ReadSource("../Editor/HudPrefabBuilder.cs");
            Check.True(builder.IndexOf("\"[Tab] close\"", StringComparison.Ordinal) >= 0, "builder PHONE_Hint placeholder '[Tab] close'");
            Check.False(builder.IndexOf("\"[Tab] Close\"", StringComparison.Ordinal) >= 0, "builder no longer writes '[Tab] Close'");
            Check.True(builder.IndexOf("\"[Enter] return to title\"", StringComparison.Ordinal) >= 0, "builder ENDING_Hint placeholder '[Enter] return to title'");
            Check.False(builder.IndexOf("\"[Enter] Return to title\"", StringComparison.Ordinal) >= 0, "builder no longer writes '[Enter] Return to title'");

            // Runtime sources: PhoneController builds "[Tab] close"; SyndicateFormat.EndingHint is the lowercase copy.
            string phoneController = ReadSource("UI/PhoneController.cs");
            Check.True(phoneController.IndexOf("\"] close\"", StringComparison.Ordinal) >= 0, "PhoneController hint word is lowercase 'close'");
            Check.True(ReadSource("Gameplay/Economy/SyndicateFormat.cs").IndexOf("public const string EndingHint = \"[Enter] return to title\";", StringComparison.Ordinal) >= 0, "SyndicateFormat.EndingHint lowercase copy");
            Check.True(ReadSource("UI/EndingUI.cs").IndexOf("SyndicateFormat.EndingHint", StringComparison.Ordinal) >= 0, "EndingUI writes SyndicateFormat.EndingHint");
        }
    }
}
