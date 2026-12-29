// HudPrefabBuilder.cs - UNDERLORD Editor generator for the HUD prefab (T-027, board T-011).
//
// UI design pass (docs/art/scene-wiring.md sec. 4q): Editor/UiKitBuilder.cs imports the 8 Resources/UI/ui_*.png kit
// sprites (rounded 9-slice panels / pill / outline, ring, disc, shades); Build() calls UiKitBuilder.EnsureImported()
// first. The prefab is restyled with the design tokens (bg #0F0D0C, panel #14110F a0.92, panel-2 #1C1815 a0.95, line
// #3A322C, cream #F5F1E6, amber #FFD27A, muted #BEC8D8, red #FF9A8C, green #9AD6A0): Sliced kit panels / pills /
// buttons, ui_outline_16 outline images on the big frames (replacing the plain Outline components; MG_Meter_Back keeps
// its Outline), transparent TITLE_Background over the live dusk scene + left / bottom shades + the redesigned title
// block, compact HUD pills. Every node NAME and every serialized binding is unchanged (still 273/273 bindings):
// 640 -> 661 objects, the +21 purely visual nodes are HUD_Cash_Divider, HUD_RespectHeat_Divider, HUD_PhaseChip,
// HUD_Story_Bar, PHONE_Accent, TITLE_Shade, TITLE_ShadeBottom, TITLE_Bar, TITLE_Quit_Outline and the 12 frame outline
// images <Frame>_Outline (WORLDREPORT_Frame, DIALOGUE_Box, PHONE_Panel, MAP_Frame, AWAY_Frame, WAR_Frame,
// WAR_Convoy_Dispatch, WAR_Convoy_Weigh, SIT_Frame, ENDING_Frame, CRISIS_Frame, RUNOUTCOME_Frame); HUD_Phase moves
// from HUD_DayClock into HUD_PhaseChip; the plain Outline components of the frames are gone (MG_Meter_Back keeps its).
// Logs: [UIKit] imported 8 sprites (...) before the [HudPrefabBuilder] lines.
//
// Menu:  Underlord/Build HUD Prefabs
//
// Builds Assets/_Project/Prefabs/UI/HUD_Canvas.prefab from docs/narrative/hud-spec.md:
//   sec. 2-5  T-005 HUD    : HUD_Prompt, HUD_Cash, HUD_DayClock, HUD_RespectHeat (+ Texts)
//   sec. 8    T-013 HUD    : MG_Panel -> MG_Meter (label, back, 5 bands, needle), MG_Stamp, MG_Prompt_Badge
//                            (keycap + label), MG_Pips (MG_Pip_1..3), MG_Fill
//   sec. 9    T-026 dialog : DIALOGUE_Panel -> DIALOGUE_Box -> DIALOGUE_Speaker, DIALOGUE_Error, DIALOGUE_Line,
//                            DIALOGUE_Options (DIALOGUE_Option_1..4 [Button + Image] -> DIALOGUE_Option_N_Text), DIALOGUE_LockHint
//   sec. 10   T-026 phone  : PHONE_Panel -> PHONE_Header, PHONE_Cash, PHONE_Stats, PHONE_Tribute, PHONE_Xp,
//                            PHONE_Stock (T-038), PHONE_Feed (PHONE_Feed_Row_1..6), PHONE_Crew_Page (L2-09, see
//                            sec. 20), PHONE_Hint
//   sec. 12   T-031 map    : MAP_Panel -> MAP_Frame -> MAP_Title, MAP_Error, MAP_Nodes (MAP_Node_1..8 ->
//                            MAP_Node_i_Name / _State / _Detail, Button + Image), MAP_Hint
//   sec. 13   T-031 digest : AWAY_Panel -> AWAY_Frame -> AWAY_Title, AWAY_Ticks, AWAY_Feed (AWAY_Row_1..8),
//                            AWAY_Continue (Button + Image) -> AWAY_Continue_Text, AWAY_Hint
//   sec. 15   T-038 end    : RUNOUTCOME_Panel (last child of HUD_Canvas) -> RUNOUTCOME_Frame -> RUNOUTCOME_Title,
//                            RUNOUTCOME_Reason, RUNOUTCOME_Stats, RUNOUTCOME_NewGame (Button) -> _Text,
//                            RUNOUTCOME_Quit (Button) -> _Text, RUNOUTCOME_Hint
//   sec. 17   T-051 story  : HUD_Story (after HUD_RespectHeat) -> HUD_Story_Chapter, HUD_Story_Flash, HUD_Story_Title,
//                            HUD_Story_Detail, HUD_Story_Autonomy, HUD_Story_Counter
//   sec. 18   T-063 title  : TITLE_Panel (LAST child of HUD_Canvas) -> TITLE_Background (key art sprite), TITLE_Title,
//                            TITLE_Kicker, TITLE_Caption (TITLE_Tagline, TITLE_Hint), TITLE_Menu (TITLE_Start ->
//                            TITLE_Start_Label, TITLE_Quit -> TITLE_Quit_Label, TITLE_Credit)
//   sec. 20   L2-08 crew   : HUD_Toast (after HUD_Story) -> HUD_Toast_Text; PHONE_Crew_Page (under PHONE_Panel,
//                            after PHONE_Feed) -> PHONE_Crew_Title, PHONE_Crew_Row_1..4 (-> _Name, _Loyalty, _BarBack ->
//                            _BarFill, _Wage, _Warning), PHONE_Crew_Empty, PHONE_Crew_Hint  (+34 objects: 147 -> 181;
//                            CrewPageUI 28 + HudToastUI 2 + PhoneController.crewPageUI 1 bindings: 79 -> 110)
//   sec. 22   L3/L4 clock  : HUD_Cycle (after HUD_DayClock, top-right (-48, -152), 420 x 44) -> HUD_CycleRing (Image
//                            Filled Radial360, 28 x 28, amber #FFD27A), HUD_CyclePhase (Text 22 Bold), HUD_CyclePaused
//                            (Text 20 Bold #FF9A8C, hidden by WorldCycleHud while running); HUD_WorldReport after AWAY_Panel
//                            (before RUNOUTCOME_Panel / TITLE_Panel) -> WORLDREPORT_Panel (dimmer #000000 a0.45, raycast ON)
//                            -> WORLDREPORT_Frame (1080 x 760, #14110F a0.94 + Outline) -> WORLDREPORT_Title, WORLDREPORT_Body
//                            (one multi-line Text), WORLDREPORT_Continue (Button + Image) -> WORLDREPORT_Continue_Text,
//                            WORLDREPORT_Hint.  WorldReportUI (sec. 22.2) + WorldCycleHud (sec. 22.1) on the prefab root
//                            (+11 objects: 181 -> 192; WorldReportUI 6 + WorldCycleHud 3 bindings: 110 -> 119)
//   sec. 21   L5-L7 War    : WAR_Panel (dimmer #000000 a0.45) -> WAR_Frame (1500 x 940, #14110F a0.92 + Outline) ->
//                            WAR_Title ("War Room"), WAR_Error, WAR_Close -> WAR_Close_Label, WAR_Hint, WAR_Tab_1..6
//                            (Button -> WAR_Tab_N_Label) + 6 pages 1420 x 766 at (40, -122): WAR_Tab_Lieutenants
//                            (WAR_Lt_Count, _Alert, _Empty, _Action, WAR_Lt_Prev/_Next, WAR_Lt_Row_1..8 -> _Name/_City/_Stats/
//                            _Wage/_State + Button), WAR_Tab_Civic (WAR_Civic_City, _Empty, _Action, _Prev/_Next, 4 rows ->
//                            _Name/_Favor/_BarBack -> _Fill/_Role/_Benefit/_Action + Button), WAR_Tab_Convoys (WAR_Convoy_
//                            Summary, _Empty, 6 rows -> _Text, WAR_Convoy_Dispatch -> _Text/_Summary/_Confirm + 8 steppers,
//                            WAR_Convoy_Weigh -> _Title/_Text/_Option_1..3), WAR_Tab_Market (WAR_Market_City, _Empty,
//                            _Prev/_Next, 8 rows -> _Text), WAR_Tab_Fronts (WAR_Fronts_Count, _Empty, 10 rows -> _Text/_Detail),
//                            WAR_Tab_Quests (WAR_Quests_Tab, _Empty, WAR_Quest_Prev/_Next, _Claim, 4 rows -> _Text/_Detail);
//                            CRISIS_Panel (dimmer #000000 a0.45) -> CRISIS_Frame (1000 x 520, #14110F a0.94 + Outline) ->
//                            CRISIS_Title, CRISIS_Setup, CRISIS_Choice_1/_2 (Button -> CRISIS_Choice_N_Text), CRISIS_Hint.
//                            WarRoomUI (74 fields, 73 bound; toggleKey default R) + CrisisModalUI (8 fields) on the root
//                            (+244 objects: 192 -> 436; bindings 119 -> 200; sibling order WORLDREPORT_Panel -> WAR_Panel
//                            -> CRISIS_Panel -> RUNOUTCOME_Panel -> TITLE_Panel)
//   sec. 23   L8-L10       : War Room strip grown to WAR_Tab_1..11 (112 x 42 at x = 28 + (n-1)*118, 18 Bold labels,
//                            "7 Nemesis" / "8 Shells" / "9 Case File" / "0 Stories" / "M Mods") + 5 pages 1420 x 766:
//                            WAR_Tab_Nemesis (WAR_Nem_Count/_Empty, WAR_Nem_Row_1..6 -> _Name/_State/_Detail + Button,
//                            WAR_Nem_Dossier, WAR_Nem_Action, WAR_Nem_Strike/_SitDown), WAR_Tab_Shells (WAR_Shell_Count,
//                            _PrevCity/_NextCity, _Empty, WAR_Shell_Row_1..4 -> _Text/_Detail + Button, _Action, _Confirm),
//                            WAR_Tab_CaseFile (WAR_Case_Header, _BarBack -> _Fill, _Note, _Empty, WAR_Case_Row_1..10 ->
//                            _Text/_Detail + Button, _Detail, _Endings, _Action, _Dismiss), WAR_Tab_Stories
//                            (WAR_Story_Count, _Prev/_Next, _Empty, _Active, WAR_Side_Row_1..6 -> _Text/_Detail + Button,
//                            _Action, _Confirm), WAR_Tab_Mods (WAR_Mod_Count, _Folder, _Empty, WAR_Mod_Row_1..8 ->
//                            _Text/_Detail); SITDOWN_Panel (dimmer) -> SIT_Frame 1200 x 760 (+Outline) -> SIT_Kicker,
//                            SIT_Title, SIT_Round, SIT_Opening, SIT_YourLeverage, SIT_TheirLeverage, SIT_Cards,
//                            SIT_Move_1..6 (Button -> SIT_Move_N_Text), SIT_Confirm (Button), SIT_Error, SIT_Result,
//                            SIT_Log_1..5, SIT_Hint; ENDING_Panel (dimmer) -> ENDING_Frame 1200 x 760 (+Outline) ->
//                            ENDING_Kicker, ENDING_Title, ENDING_Tagline, ENDING_Epilogue, ENDING_Stats, ENDING_Return
//                            (Button) -> ENDING_Return_Label, ENDING_Hint.  WarRoomUI 123/123 fields (50 new) + SitDownUI
//                            15/15 + EndingUI 8/8 on the root (+204 objects: 436 -> 640; bindings 200 -> 273; sibling
//                            order CRISIS_Panel -> SITDOWN_Panel -> RUNOUTCOME_Panel -> ENDING_Panel -> TITLE_Panel)
//
//   HUD_Canvas                     Canvas (ScreenSpaceOverlay, sort 100) - CanvasScaler (1920x1080, match 0.5)
//                                  - HudController - MinigameHudController - PhoneController - WorldMapController
//                                  - AwayDigestUI - RunOutcomeUI - StoryTrackerUI - TitleScreenUI - WorldReportUI - WorldCycleHud
//                                  - WarRoomUI - CrisisModalUI - SitDownUI - EndingUI - CrewPageUI - HudToastUI - DialogueUI x2
//                                  - GraphicRaycaster
//   +- HUD_Prompt                  Image panel            +- HUD_Prompt_Text (Text)
//   +- HUD_Cash                    Image panel            +- HUD_Cash_Clean, HUD_Cash_Dirty (Text)
//   +- HUD_DayClock                Image panel            +- HUD_DayClock_Text, HUD_Phase (Text)
//   +- HUD_Cycle                   Image strip (L3/L4)    +- HUD_CycleRing (Image Filled Radial360), HUD_CyclePhase,
//                                                            HUD_CyclePaused (Text)
//   +- HUD_RespectHeat             Image panel            +- HUD_Respect, HUD_Heat (Text)
//   +- HUD_Story                   Image panel            +- HUD_Story_Chapter, HUD_Story_Flash, HUD_Story_Title,
//                                                            HUD_Story_Detail, HUD_Story_Autonomy, HUD_Story_Counter (Text)
//   +- HUD_Toast                   Image pill (L2-09)     +- HUD_Toast_Text (Text 22 Bold, shadow)
//   +- MG_Panel                    RectTransform only
//      +- MG_Meter                 RectTransform only     +- MG_Meter_Label (Text)
//      |  +- MG_Meter_Back         Image (+Outline)       +- 5 bands (Image) + MG_Meter_Needle (Image) -> MG_Meter_Needle_Core (Image)
//      +- MG_Stamp                 Text
//      +- MG_Prompt_Badge          Image panel            +- MG_Prompt_Key (Image) -> MG_Prompt_Key_Text (Text), MG_Prompt_Label (Text)
//      +- MG_Pips                  Image panel            +- MG_Pip_1..3 (Image)
//      +- MG_Fill                  Text
//   +- DIALOGUE_Panel              Image dimmer (alpha 0.45, raycast off)
//      +- DIALOGUE_Box             Image (+Outline)       +- DIALOGUE_Speaker, DIALOGUE_Error, DIALOGUE_Line, DIALOGUE_LockHint (Text)
//         +- DIALOGUE_Options      RectTransform only     +- DIALOGUE_Option_1..4 (Button + Image, raycast ON) -> DIALOGUE_Option_N_Text (Text)
//   +- PHONE_Panel                 Image (+Outline)
//      +- PHONE_Header, PHONE_Cash, PHONE_Stats, PHONE_Tribute, PHONE_Xp, PHONE_Stock, PHONE_Hint (Text)
//      +- PHONE_Feed               Image well             +- PHONE_Feed_Row_1..6 (Text)
//      +- PHONE_Crew_Page          Image well (L2-09)     +- PHONE_Crew_Title, PHONE_Crew_Empty, PHONE_Crew_Hint (Text)
//         +- PHONE_Crew_Row_1..4   Image card             +- _Name, _Loyalty, _Wage, _Warning (Text), _BarBack (Image) -> _BarFill (Image)
//   +- MAP_Panel                   Image dimmer (alpha 0.45)
//      +- MAP_Frame                Image (+Outline)       +- MAP_Title, MAP_Error, MAP_Hint (Text)
//         +- MAP_Nodes             RectTransform only     +- MAP_Node_1..8 (Button + Image, raycast ON)
//                                                         +- MAP_Node_i_Name, _Detail, _State (Text)
//   +- AWAY_Panel                  Image dimmer (alpha 0.55)
//      +- AWAY_Frame               Image (+Outline)       +- AWAY_Title, AWAY_Ticks, AWAY_Hint (Text)
//         +- AWAY_Feed             Image well             +- AWAY_Row_1..8 (Text)
//         +- AWAY_Continue         Button + Image         +- AWAY_Continue_Text (Text)
//   +- WORLDREPORT_Panel           Image dimmer (alpha 0.45, Raycast Target ON)   (L3/L4 cycle report, sec. 22.2)
//      +- WORLDREPORT_Frame        Image (+Outline)       +- WORLDREPORT_Title, WORLDREPORT_Body, WORLDREPORT_Hint (Text)
//         +- WORLDREPORT_Continue  Button + Image         +- WORLDREPORT_Continue_Text (Text)
//   +- WAR_Panel                   Image dimmer (alpha 0.45, Raycast Target ON)   (L5-L7 War Room, sec. 21.0-21.7)
//      +- WAR_Frame                Image #14110F a0.92 (+Outline), 1500 x 940, Raycast Target ON
//         +- WAR_Title, WAR_Error, WAR_Hint (Text), WAR_Close (Button) -> WAR_Close_Label (Text)
//         +- WAR_Tab_1..6          Button + Image -> WAR_Tab_N_Label (Text)   ["1 Lieutenants" .. "6 Quests"]
//         +- WAR_Tab_Lieutenants   RectTransform 1420 x 766: WAR_Lt_Count, WAR_Lt_Alert, WAR_Lt_Empty, WAR_Lt_Action (Text),
//                                  WAR_Lt_Prev / WAR_Lt_Next (Button); WAR_Lt_Row_1..8 (Image + Button, 1420 x 78) ->
//                                  WAR_Lt_Row_N_Name / _City / _Stats / _Wage / _State (Text)
//         +- WAR_Tab_Civic         WAR_Civic_City, _Empty, _Action (Text), WAR_Civic_Prev/_Next (Button);
//                                  WAR_Civic_Row_1..4 (Image + Button, 1420 x 150) -> _Name, _Favor, _BarBack -> _Fill,
//                                  _Role, _Benefit, _Action
//         +- WAR_Tab_Convoys       WAR_Convoy_Summary, _Empty (Text); WAR_Convoy_Row_1..6 (Image, 1420 x 58) -> _Text;
//                                  WAR_Convoy_Dispatch (Image + Outline, 1420 x 196) -> _Text, _Summary, _Confirm (Button),
//                                  WAR_Convoy_From/To/Product_Prev/Next + Units_Minus/Plus (8 Buttons) -> _Label (Text);
//                                  WAR_Convoy_Weigh (Image + Outline, on top) -> _Title, _Text, _Option_1..3 (Text)
//         +- WAR_Tab_Market        WAR_Market_City, _Empty (Text), WAR_Market_Prev/_Next (Button); WAR_Market_Row_1..8
//                                  (Image, 1420 x 54) -> _Text
//         +- WAR_Tab_Fronts        WAR_Fronts_Count, _Empty (Text); WAR_Front_Row_1..10 (Image, 1420 x 62) -> _Text, _Detail
//         +- WAR_Tab_Quests        WAR_Quests_Tab, _Empty (Text), WAR_Quest_Prev/_Next, WAR_Quest_Claim (Button) ->
//                                  _Label; WAR_Quest_Row_1..4 (Image, 1420 x 128) -> _Text, _Detail
//         +- WAR_Tab_Nemesis       WAR_Nem_Count, _Empty, _Dossier, _Action (Text); WAR_Nem_Row_1..6 (Image + Button,
//                                  1420 x 92) -> _Name, _State, _Detail; WAR_Nem_Strike / _SitDown (Button) -> _Label
//         +- WAR_Tab_Shells        WAR_Shell_Count, _Empty, _Action (Text), _PrevCity / _NextCity (Button);
//                                  WAR_Shell_Row_1..4 (Image + Button, 1420 x 110) -> _Text, _Detail; _Confirm (Button)
//         +- WAR_Tab_CaseFile      WAR_Case_Header, _Note, _Endings, _Detail, _Action, _Empty (Text), _BarBack ->
//                                  _Fill (Image); WAR_Case_Row_1..10 (Image + Button, 1420 x 54) -> _Text, _Detail;
//                                  WAR_Case_Dismiss (Button) -> _Label
//         +- WAR_Tab_Stories       WAR_Story_Count, _Empty, _Active, _Action (Text), _Prev / _Next (Button);
//                                  WAR_Side_Row_1..6 (Image + Button, 1420 x 64) -> _Text, _Detail; _Confirm (Button)
//         +- WAR_Tab_Mods          WAR_Mod_Count, _Folder, _Empty (Text); WAR_Mod_Row_1..8 (Image, 1420 x 64) -> _Text, _Detail
//   +- CRISIS_Panel                Image dimmer (alpha 0.45, Raycast Target ON)   (L7 crisis modal, sec. 21.6)
//      +- CRISIS_Frame             Image #14110F a0.94 (+Outline), 1000 x 520, Raycast Target ON
//         +- CRISIS_Title, CRISIS_Setup, CRISIS_Hint (Text); CRISIS_Choice_1 / CRISIS_Choice_2 (Button + Image,
//            920 x 92) -> CRISIS_Choice_N_Text (Text)
//   +- SITDOWN_Panel               Image dimmer (alpha 0.45, Raycast Target ON)   (L8 Sit-Down modal, sec. 23.2)
//      +- SIT_Frame                Image #14110F a0.94 (+Outline), 1200 x 760, Raycast Target ON
//         +- SIT_Kicker, SIT_Title, SIT_Round, SIT_Opening, SIT_YourLeverage, SIT_TheirLeverage, SIT_Cards (Text)
//         +- SIT_Move_1..6         Button + Image #1C1815 a0.90 (2 cols x 3 rows, 550 x 54) -> SIT_Move_N_Text (Text)
//         +- SIT_Confirm (Button) -> SIT_Confirm_Label; SIT_Error, SIT_Result (Text); SIT_Log_1..5 (Text); SIT_Hint
//   +- RUNOUTCOME_Panel            Image dimmer (alpha 0.72)
//      +- RUNOUTCOME_Frame         Image (+Outline)       +- RUNOUTCOME_Title, RUNOUTCOME_Reason, RUNOUTCOME_Stats,
//                                                            RUNOUTCOME_Hint (Text)
//         +- RUNOUTCOME_NewGame    Button + Image         +- RUNOUTCOME_NewGame_Text (Text)
//         +- RUNOUTCOME_Quit       Button + Image         +- RUNOUTCOME_Quit_Text (Text)
//   +- ENDING_Panel                Image dimmer (alpha 0.45, Raycast Target ON)   (L9 ending screen, sec. 23.5)
//      +- ENDING_Frame             Image #14110F a0.94 (+Outline), 1200 x 760, Raycast Target ON
//         +- ENDING_Kicker, ENDING_Title, ENDING_Tagline, ENDING_Epilogue, ENDING_Stats, ENDING_Hint (Text);
//            ENDING_Return (Button + Image #F5F1E6, 420 x 56) -> ENDING_Return_Label (Text)
//   +- TITLE_Panel                 RectTransform only (no Graphic), LAST child of HUD_Canvas
//      +- TITLE_Background         Image (sprite T_TitleBg_AshfordDusk, Raycast Target ON) - click-anywhere catcher
//      +- TITLE_Title, TITLE_Kicker (Text)
//      +- TITLE_Caption            Image strip            +- TITLE_Tagline, TITLE_Hint (Text)
//      +- TITLE_Menu               Image strip            +- TITLE_Start (Button) -> TITLE_Start_Label (Text)
//                                                          +- TITLE_Quit (Button)  -> TITLE_Quit_Label (Text)
//                                                          +- TITLE_Credit (Text)
//
// Greybox visuals only: legacy uGUI (UnityEngine.UI.Image colour panels, UnityEngine.UI.Text with the built-in
// LegacyRuntime.ttf (fallback Arial.ttf), Shadow / Outline, Button on the dialogue rows, map nodes, digest Continue
// and the run-outcome buttons). No TextMeshPro, no sprites, no layout groups. Raycast Target is OFF on every Image and
// Text except DIALOGUE_Option_1..4, MAP_Node_1..8, AWAY_Continue, WORLDREPORT_Panel/Continue, the WAR_ dimmer / frame /
// buttons / row cards (WAR_Tab_1..11, WAR_Close, the pagers, WAR_Quest_Claim, WAR_Convoy_Dispatch_Confirm + 8 steppers,
// WAR_Lt_Row_1..8, WAR_Civic_Row_1..4, WAR_Nem_Row_1..6 + Strike/SitDown, WAR_Shell_Row_1..4 + Confirm/PrevCity/NextCity,
// WAR_Case_Row_1..10 + Dismiss, WAR_Side_Row_1..6 + Prev/Next/Confirm), CRISIS_Panel / CRISIS_Frame / CRISIS_Choice_1..2,
// SITDOWN_Panel / SIT_Frame / SIT_Move_1..6 / SIT_Confirm and ENDING_Panel / ENDING_Frame / ENDING_Return (mouse clicks);
// GraphicRaycaster is on the root for those Buttons, the scene needs an EventSystem (hud-spec.md sec. 10.5).
//
// Serialized fields are bound by the REAL names read from Scripts/UI/{HudController,MinigameHudController,PhoneController,
// DialogueUI,WorldMapController,AwayDigestUI,RunOutcomeUI,StoryTrackerUI,TitleScreenUI,WorldReportUI,WorldCycleHud,WarRoomUI,CrisisModalUI,SitDownUI,EndingUI,CrewPageUI,HudToastUI}.cs via SerializedObject.FindProperty (WorldMapController.nodes
// is a MapNodeView[]: root / rect / button / nameText / stateText / detailText per MAP_Node_1..8). A missing property or
// node logs a warning naming it (no silent nulls). Scene references are deliberately NOT bound: MinigameHudController.
// station (the MixStation on Alley_Still), DialogueUI.runner (the Darlene / Randy DialogueRunner) and
// WorldMapController.travelService (the CityTravelService on GameRoot) - the prefab carries TWO DialogueUI components,
// each with every panel reference bound, runner empty; assign station / runners / travelService on the City_Ashford
// instance (SceneWiringBuilder does). AwayDigestUI.digestSource stays null (auto-pickup from GameManager.LastLoad);
// StoryTrackerUI has no scene references (flashLabel / completeFlashLabel / flashSeconds keep their script defaults);
// TitleScreenUI has none either (showOnStart true, dismissOnAnyKey true, blankBackdropColor #0A0B10 default).
// CrewPageUI and HudToastUI have no scene references either (GameManager.Instance / GameEvents only); PhoneController.
// crewPageUI points at the CrewPageUI component on this prefab root, PhoneController.crewToggleKey stays at its
// default KeyCode.C (Feed <-> Crew while the phone is open). The title
// key art T_TitleBg_AshfordDusk.png is switched to Texture Type Sprite (Single) and reimported before it is bound to
// TITLE_Background; if that fails the sprite stays null and TitleScreenUI paints the backdrop #0A0B10.
// String labels / hints, colours / KeyCode toggles and numeric tunables stay at their script defaults.
//
// Idempotent: if HUD_Canvas.prefab already exists the builder asks before overwriting; Cancel aborts without changes.
// The staging object is created in the open scene and destroyed right after PrefabUtility.SaveAsPrefabAsset, so no
// scene is saved or modified on disk. The prefab is never hand-edited as YAML.
//
// Editor-only. Uses UnityEngine / UnityEngine.UI / UnityEditor + Underlord.UI types only (Assembly-CSharp-Editor
// auto-references UL.Core / UL.Gameplay / UL.UI). Ran for real in Unity 6000.7.1f1 on 2026-12-27: 62 objects / 41
// bindings (T-027), 127 objects / 61 bindings (T-045, [HudPrefabBuilder] built log), later 147 objects / 79 bindings
// (T-066 title screen; T-075 stub-runs). L2-09 (crew page + toast): 181 objects / 110/110 bindings = CrewPageUI 28/28
// + HudToastUI 2/2 + PhoneController 10/10 (9 + crewPageUI). L3/L4 live clock (WorldReportUI 6/6, WorldCycleHud 3/3;
// WorldCycleHud.ticker is a scene reference bound by SceneWiringBuilder): 192 objects / 119/119 bindings. L5-L7 War Room
// + crisis modal (WarRoomUI 73/73 of 74 fields - toggleKey keeps KeyCode.R; CrisisModalUI 8/8; no scene references):
// 436 objects / 200/200 bindings = 192 + 244 (WAR_ 235 + CRISIS_ 9), 119 + 81. L8-L10 (sec. 23; WarRoomUI's 50 appended
// fields + SitDownUI 15/15 + EndingUI 8/8, no scene references): 640 objects / 273/273 bindings = 436 + 204 (the 11-tab strip
// + 5 pages + SITDOWN + ENDING), 200 + 73 (WarRoomUI 50 + SitDownUI 15 + EndingUI 8). The look of the panels in the Game
// view and play-mode clicks (EventSystem) remain human checks.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Underlord.EditorTools
{
    public static class HudPrefabBuilder
    {
        public const string PrefabFolder = "Assets/_Project/Prefabs/UI";
        public const string PrefabName = "HUD_Canvas";
        public const string PrefabPath = PrefabFolder + "/" + PrefabName + ".prefab";

        // ---- UI design tokens (UI design pass, sec. 4q) ----------------------------------------------------------
        const string KitBgHex = "#0F0D0C";          // page / well background, ink on amber
        const string KitPanelHex = "#14110F";       // panel fill (== PanelHex)
        const float KitPanelAlpha = 0.92f;
        const string KitPanel2Hex = "#1C1815";      // panel-2: cards, rows, buttons (== PhoneFeedHex)
        const float KitPanel2Alpha = 0.95f;
        const string KitLineHex = "#3A322C";        // dividers / dots
        const string KitCreamHex = "#F5F1E6";       // primary text (== TextNeutralHex)
        const string KitAmberHex = "#FFD27A";       // accent (== TextAmberHex)
        const string KitMutedHex = "#BEC8D8";       // secondary text
        const string KitRedHex = "#FF9A8C";         // error / alert (== DialogueErrorHex)
        const string KitGreenHex = "#9AD6A0";       // positive
        const string KitOutlineHex = "#B3A08A";     // frame outline image (== MeterBorderHex), alpha 0.5
        const float KitOutlineAlpha = 0.5f;
        // kit sprite names (UiKitBuilder): 9-sliced round_16 / round_8 / pill / outline_16; simple ring / disc / shades
        const string KitRound16 = "ui_round_16", KitRound8 = "ui_round_8", KitPill = "ui_pill", KitOutline16 = "ui_outline_16";
        const string KitRing = "ui_ring", KitDisc = "ui_disc", KitShadeV = "ui_shade_v", KitShadeH = "ui_shade_h";

        // ---- hud-spec.md sec. 2.3 / 8.3 colours -------------------------------------------------------------
        const string PanelHex = "#14110F";
        const float PanelAlpha = 0.92f;
        const float MeterBackAlpha = 0.92f;
        const string TextNeutralHex = "#F5F1E6";
        const string TextAmberHex = "#FFD27A";
        const string MeterBorderHex = "#B3A08A";
        const string MeterLabelHex = "#E3D2AE";
        const string BandMissHex = "#3A2E2A";
        const string BandGoodHex = "#D8B98A";
        const string BandPerfectHex = "#FFC178";
        const string NeedleOutlineHex = "#14110F";
        const string NeedleCoreHex = "#E3D2AE";
        const string KeycapHex = "#F5F1E6";
        const string KeycapTextHex = "#0F0D0C";
        const string PipEmptyHex = "#3A322C";
        const string StampInitialHex = "#FFD27A";
        const string ShadowHex = "#000000";
        const float ShadowAlpha = 0.85f;
        const string EmDash = "\u2014"; // prefab placeholder for every dynamic HUD text (hud-spec.md sec. 2.1)
        // ---- hud-spec.md sec. 9.3 (dialogue box) and sec. 10.3 (burner phone) ----
        const string OverlayDimmerHex = "#000000";
        const float OverlayDimmerAlpha = 0.45f;
        const float DialogueBoxAlpha = 0.92f;
        const string DialogueOptionHex = "#1C1815";
        const float DialogueOptionAlpha = 0.95f;
        const string DialogueErrorHex = "#FF9A8C";
        const string DialogueHintHex = "#BEC8D8";
        const string PhoneFeedHex = "#0F0D0C";
        const float PhoneFeedAlpha = 0.60f;
        const string PhoneTributeHex = "#FFD27A";
        const string PhoneHintHex = "#BEC8D8";
        // ---- hud-spec.md sec. 12.3 (world map), sec. 13.3 (away digest), sec. 15.3 (run outcome) ----
        const float MapFrameAlpha = 0.92f;
        const float MapDimmerAlpha = 0.45f;
        const float MapNodeAlpha = 0.95f;
        const string MapNodeHex = "#1C1815";
        const string LockedStateHex = "#BEC8D8";
        const float AwayDimmerAlpha = 0.55f;
        const float AwayFrameAlpha = 0.92f;
        const float RunOutcomeDimmerAlpha = 0.72f;
        const float RunOutcomeFrameAlpha = 0.92f;
        const float QuitButtonAlpha = 0.95f;
        // ---- hud-spec.md sec. 17.3 (story tracker, T-051) ----
        const string StoryPanelHex = "#14110F";
        const float StoryPanelAlpha = 0.92f;
        const string StoryAmberHex = "#FFD27A";
        const string StoryCreamHex = "#F5F1E6";
        const string StoryMutedHex = "#BEC8D8";
        // ---- hud-spec.md sec. 18.4 (title screen, T-063) ----
        const string TitlePanelHex = "#1C1815";
        const float TitleStripAlpha = 0.90f;
        const string TitleCreamHex = "#F5F1E6";
        const string TitleAmberHex = "#FFD27A";
        const string TitleMutedHex = "#BEC8D8";
        const string TitleQuitHex = "#1C1815";
        const float TitleQuitAlpha = 0.95f;
        public const string TitleBackgroundPath = "Assets/_Project/Art/Textures/T_TitleBg_AshfordDusk.png";
        // ---- hud-spec.md sec. 20.2-20.3 (crew page + toast, L2-08 / L2-09) ----
        const string CrewPageHex = "#0F0D0C";    // == PhoneFeedHex well (shares the PHONE_Feed well)
        const float CrewPageAlpha = 0.60f;
        const string CrewRowHex = "#1C1815";      // == KitPanel2Hex
        const float CrewRowAlpha = 0.95f;
        const string CrewBarBackHex = "#0F0D0C";
        const float CrewBarBackAlpha = 0.90f;
        const string CrewAmberHex = "#FFD27A";    // title + Devoted / Restless band (band set in code)
        const string CrewCreamHex = "#F5F1E6";    // name + Steady band (prefab placeholder for Loyalty / BarFill, rewritten in code)
        const string CrewMutedHex = "#BEC8D8";    // wage / empty / hint
        const string CrewWarnHex = "#FF9A8C";     // warning line + Mutinous / Gone band (set in code)
        const string ToastHex = "#0F0D0C";
        const float ToastAlpha = 0.86f;
        const string ToastCreamHex = "#F5F1E6";   // default tone of HudToastUI.Show (amber #FFD27A / red #FF9A8C in code)
        // ---- hud-spec.md sec. 22.1-22.2 (L3/L4 live clock: HUD_Cycle strip + WORLDREPORT panel) ----
        const string CycleRingHex = "#FFD27A";    // amber ring (muted #BEC8D8 while paused, set by WorldCycleHud)
        const string CyclePhaseHex = "#F5F1E6";
        const string CyclePausedHex = "#FF9A8C";  // paused chip text
        const float ReportDimmerAlpha = 0.45f;
        const float ReportFrameAlpha = 0.92f;
        const string ReportTitleHex = "#F5F1E6";
        const string ReportBodyHex = "#F5F1E6";
        const string ReportHintHex = "#BEC8D8";
        const int ReportMaxEventLines = 8;        // WorldReportUI.maxEventLines (bound as an int literal)
        // ---- hud-spec.md sec. 21.0-21.7 (L5-L7 War Room + crisis modal: WarRoomUI / CrisisModalUI palette) ----
        const string WarCreamHex = "#F5F1E6";      // body text (WarRoomUI Cream)
        const string WarAmberHex = "#FFD27A";      // title, headings, highlights (WarRoomUI Amber)
        const string WarMutedHex = "#BEC8D8";      // secondary lines, hints, weigh options (WarRoomUI Muted)
        const string WarRedHex = "#FF9A8C";        // WAR_Error + alert banner (WarRoomUI Red)
        const string WarGreenHex = "#9AD6A0";      // civic benefit line (WarRoomUI Green)
        const string WarCardHex = "#1C1815";       // rows, tabs, crisis choice boxes
        const float WarCardAlpha = 0.95f;
        const float WarRowAlpha = 0.50f;           // subtle list-row cards on the pages (ui_round_8)
        const float WarFrameAlpha = 0.92f;         // WAR_Frame #14110F a0.92 (hud-spec sec. 21.0)
        const string WarBarBackHex = "#0F0D0C";    // civic favour bar track
        const string WarButtonDarkHex = "#1C1815"; // pager / stepper / Close buttons
        const float WarButtonDarkAlpha = 0.95f;

        // ---- hud-spec.md sec. 2 reference resolution / canvas -----------------------------------------------
        const float RefWidth = 1920f;
        const float RefHeight = 1080f;
        const int CanvasSortOrder = 100;

        // TextArray / ButtonArray / ImageArray / GameObjectArray are the generic array kinds (L5-L7 War Room): the element
        // count and the per-element suffix come from the 5-argument Binding ctor; the node stem is Binding.Node, or an
        // explicit comma-separated node list when the elements are not numbered (WarRoomUI.pages).
        enum BindKind { GameObject, Text, Image, Button, RectTransform, ImageArray3, TextArray6, ButtonArray4, OptionTextArray4, TextArray8, MapNodesArray8, CrewPage, Int,
            TextArray, ButtonArray, ImageArray, GameObjectArray }

        struct Binding
        {
            public readonly string Field;   // serialized field name in the controller (Scripts/UI/*.cs)
            public readonly string Node;    // HUD object name (arrays: prefix, + _<i> + Suffix; or a comma-separated node list)
            public readonly BindKind Kind;
            public readonly int Count;      // generic arrays (TextArray / ButtonArray / ImageArray / GameObjectArray) only
            public readonly string Suffix;  // generic arrays only: appended after "_<i>" ("" = none)

            public Binding(string field, string node, BindKind kind) { Field = field; Node = node; Kind = kind; Count = 0; Suffix = ""; }
            public Binding(string field, string node, BindKind kind, int count, string suffix) { Field = field; Node = node; Kind = kind; Count = count; Suffix = suffix ?? ""; }
        }

        /// <summary>HudController fields (hud-spec.md sec. 5). Field names and types as in Scripts/UI/HudController.cs.</summary>
        static readonly Binding[] HudBindings =
        {
            new Binding("promptRoot",    "HUD_Prompt",        BindKind.GameObject),
            new Binding("promptText",    "HUD_Prompt_Text",   BindKind.Text),
            new Binding("cleanCashText", "HUD_Cash_Clean",    BindKind.Text),
            new Binding("dirtyCashText", "HUD_Cash_Dirty",    BindKind.Text),
            new Binding("dayClockText",  "HUD_DayClock_Text", BindKind.Text),
            new Binding("phaseText",     "HUD_Phase",         BindKind.Text),
            new Binding("respectText",   "HUD_Respect",       BindKind.Text),
            new Binding("heatText",      "HUD_Heat",          BindKind.Text),
        };

        /// <summary>MinigameHudController fields (hud-spec.md sec. 8.6). Names and types as in Scripts/UI/MinigameHudController.cs.
        /// `station` is NOT here: it is a scene MixStation reference assigned on the City_Ashford instance.</summary>
        static readonly Binding[] MinigameBindings =
        {
            new Binding("panelRoot",       "MG_Panel",              BindKind.GameObject),
            new Binding("promptBadge",     "MG_Prompt_Badge",       BindKind.GameObject),
            new Binding("promptKeyText",   "MG_Prompt_Key_Text",    BindKind.Text),
            new Binding("promptLabelText", "MG_Prompt_Label",       BindKind.Text),
            new Binding("pipsRoot",        "MG_Pips",               BindKind.GameObject),
            new Binding("pipImages",       "MG_Pip",                BindKind.ImageArray3), // MG_Pip_1, MG_Pip_2, MG_Pip_3
            new Binding("meterRoot",       "MG_Meter",              BindKind.GameObject),
            new Binding("meterBack",       "MG_Meter_Back",         BindKind.Image),
            new Binding("bandMissLeft",    "MG_Meter_Band_MissL",   BindKind.Image),
            new Binding("bandGoodLeft",    "MG_Meter_Band_GoodL",   BindKind.Image),
            new Binding("bandPerfect",     "MG_Meter_Band_Perfect", BindKind.Image),
            new Binding("bandGoodRight",   "MG_Meter_Band_GoodR",   BindKind.Image),
            new Binding("bandMissRight",   "MG_Meter_Band_MissR",   BindKind.Image),
            new Binding("needle",          "MG_Meter_Needle",       BindKind.RectTransform),
            new Binding("meterLabelText",  "MG_Meter_Label",        BindKind.Text),
            new Binding("stampRoot",       "MG_Stamp",              BindKind.GameObject),
            new Binding("stampText",       "MG_Stamp",              BindKind.Text),
            new Binding("fillText",        "MG_Fill",               BindKind.Text),
        };

        /// <summary>PhoneController fields (hud-spec.md sec. 10.4). Names and types as in Scripts/UI/PhoneController.cs.</summary>
        static readonly Binding[] PhoneBindings =
        {
            new Binding("panelRoot",   "PHONE_Panel",    BindKind.GameObject),
            new Binding("headerText",  "PHONE_Header",   BindKind.Text),
            new Binding("cashText",    "PHONE_Cash",     BindKind.Text),
            new Binding("statsText",   "PHONE_Stats",    BindKind.Text),
            new Binding("tributeText", "PHONE_Tribute",  BindKind.Text),
            new Binding("xpText",      "PHONE_Xp",       BindKind.Text),
            new Binding("stockText",   "PHONE_Stock",    BindKind.Text),       // T-038 carried-ingredient line (optional)
            new Binding("feedRows",    "PHONE_Feed_Row", BindKind.TextArray6), // PHONE_Feed_Row_1..6, index 0 = newest
            new Binding("hintText",    "PHONE_Hint",     BindKind.Text),
            new Binding("crewPageUI",  "HUD_Canvas",     BindKind.CrewPage),   // L2-09: the CrewPageUI component on this root (hud-spec sec. 20.5)
            // crewToggleKey (KeyCode, default C) is NOT bound: it stays at its serialized default (hud-spec sec. 20.5).
        };

        /// <summary>DialogueUI fields (hud-spec.md sec. 9.4). Names and types as in Scripts/UI/DialogueUI.cs.
        /// `runner` is NOT here: it is a scene DialogueRunner reference, assigned on the City_Ashford instance.
        /// Bound on BOTH DialogueUI components the builder adds to the root (one per NPC runner).</summary>
        static readonly Binding[] DialogueBindings =
        {
            new Binding("panelRoot",     "DIALOGUE_Panel",    BindKind.GameObject),
            new Binding("speakerText",   "DIALOGUE_Speaker",  BindKind.Text),
            new Binding("lineText",      "DIALOGUE_Line",     BindKind.Text),
            new Binding("optionButtons", "DIALOGUE_Option",   BindKind.ButtonArray4),    // DIALOGUE_Option_1..4 (Button)
            new Binding("optionTexts",   "DIALOGUE_Option",   BindKind.OptionTextArray4), // DIALOGUE_Option_1..4_Text (Text)
            new Binding("lockHintText",  "DIALOGUE_LockHint", BindKind.Text),
            new Binding("errorText",     "DIALOGUE_Error",    BindKind.Text),
        };

        /// <summary>WorldMapController fields (hud-spec.md sec. 12.4). Names as in Scripts/UI/WorldMapController.cs.
        /// `nodes[i]` is a MapNodeView { root, rect, button, nameText, stateText, detailText } for MAP_Node_1..8.
        /// `travelService` is NOT here: it is a scene CityTravelService reference assigned on the City_Ashford instance.</summary>
        static readonly Binding[] MapBindings =
        {
            new Binding("panelRoot", "MAP_Panel", BindKind.GameObject),
            new Binding("titleText", "MAP_Title", BindKind.Text),
            new Binding("errorText", "MAP_Error", BindKind.Text),
            new Binding("hintText",  "MAP_Hint",  BindKind.Text),
            new Binding("mapArea",   "MAP_Nodes", BindKind.RectTransform),
            new Binding("nodes",     "MAP_Node",  BindKind.MapNodesArray8), // MAP_Node_1..8 + _Name / _State / _Detail
        };

        /// <summary>AwayDigestUI fields (hud-spec.md sec. 13.4). Names as in Scripts/UI/AwayDigestUI.cs.
        /// `digestSource` stays null (auto-pickup from GameManager.Instance.LastLoad).</summary>
        static readonly Binding[] AwayBindings =
        {
            new Binding("panelRoot",      "AWAY_Panel",    BindKind.GameObject),
            new Binding("titleText",      "AWAY_Title",    BindKind.Text),
            new Binding("ticksText",      "AWAY_Ticks",    BindKind.Text),
            new Binding("feedRows",       "AWAY_Row",      BindKind.TextArray8), // AWAY_Row_1..8, index 0 = newest
            new Binding("continueButton", "AWAY_Continue", BindKind.Button),
            new Binding("hintText",       "AWAY_Hint",     BindKind.Text),
        };

        /// <summary>RunOutcomeUI fields (hud-spec.md sec. 15.4). Names as in Scripts/UI/RunOutcomeUI.cs.
        /// Title colours keep their script defaults (#FFD27A won / #EC8A7B lost).</summary>
        static readonly Binding[] RunOutcomeBindings =
        {
            new Binding("panelRoot",     "RUNOUTCOME_Panel",    BindKind.GameObject),
            new Binding("titleText",     "RUNOUTCOME_Title",    BindKind.Text),
            new Binding("reasonText",    "RUNOUTCOME_Reason",   BindKind.Text),
            new Binding("statsText",     "RUNOUTCOME_Stats",    BindKind.Text),
            new Binding("newGameButton", "RUNOUTCOME_NewGame",  BindKind.Button),
            new Binding("quitButton",    "RUNOUTCOME_Quit",     BindKind.Button),
            new Binding("hintText",      "RUNOUTCOME_Hint",     BindKind.Text),
        };

        /// <summary>StoryTrackerUI fields (hud-spec.md sec. 17.4, T-051). Names as in Scripts/UI/StoryTrackerUI.cs.
        /// flashLabel / completeFlashLabel / flashSeconds stay at their serialized defaults; no scene references.</summary>
        static readonly Binding[] StoryBindings =
        {
            new Binding("panelRoot",    "HUD_Story",          BindKind.GameObject),
            new Binding("chapterText",  "HUD_Story_Chapter",  BindKind.Text),
            new Binding("titleText",    "HUD_Story_Title",    BindKind.Text),
            new Binding("detailText",   "HUD_Story_Detail",   BindKind.Text),
            new Binding("autonomyText", "HUD_Story_Autonomy", BindKind.Text),
            new Binding("counterText",  "HUD_Story_Counter",  BindKind.Text),  // optional
            new Binding("flashText",    "HUD_Story_Flash",    BindKind.Text),  // optional
        };

        /// <summary>TitleScreenUI fields (hud-spec.md sec. 18.5, T-063). Names as in Scripts/UI/TitleScreenUI.cs.
        /// showOnStart / dismissOnAnyKey / blankBackdropColor stay at their serialized defaults; no scene references.</summary>
        static readonly Binding[] TitleBindings =
        {
            new Binding("panelRoot",   "TITLE_Panel",        BindKind.GameObject),
            new Binding("background",  "TITLE_Background",   BindKind.Image),
            new Binding("titleText",   "TITLE_Title",        BindKind.Text),
            new Binding("kickerText",  "TITLE_Kicker",       BindKind.Text),
            new Binding("taglineText", "TITLE_Tagline",      BindKind.Text),
            new Binding("hintText",    "TITLE_Hint",         BindKind.Text),
            new Binding("creditText",  "TITLE_Credit",       BindKind.Text),
            new Binding("startButton", "TITLE_Start",        BindKind.Button),
            new Binding("startLabel",  "TITLE_Start_Label",  BindKind.Text),
            new Binding("quitButton",  "TITLE_Quit",         BindKind.Button),
            new Binding("quitLabel",   "TITLE_Quit_Label",   BindKind.Text),
        };

        /// <summary>CrewPageUI fields (hud-spec.md sec. 20.4, L2-08 / L2-09): 4 page refs + 4 rows x 6 = 28 fields.
        /// Names and types as in Scripts/UI/CrewPageUI.cs. No scene references; every text starts "" (CrewPageUI
        /// writes CREW / the rows / the empty line / the hint at runtime).</summary>
        static readonly Binding[] CrewBindings =
        {
            new Binding("crewPage",      "PHONE_Crew_Page",           BindKind.GameObject),
            new Binding("crewTitle",     "PHONE_Crew_Title",          BindKind.Text),
            new Binding("emptyText",     "PHONE_Crew_Empty",          BindKind.Text),
            new Binding("hintText",      "PHONE_Crew_Hint",           BindKind.Text),
            new Binding("row1Root",      "PHONE_Crew_Row_1",          BindKind.GameObject),
            new Binding("row1Name",      "PHONE_Crew_Row_1_Name",     BindKind.Text),
            new Binding("row1Loyalty",   "PHONE_Crew_Row_1_Loyalty",  BindKind.Text),
            new Binding("row1BarFill",   "PHONE_Crew_Row_1_BarFill",  BindKind.Image),
            new Binding("row1Wage",      "PHONE_Crew_Row_1_Wage",     BindKind.Text),
            new Binding("row1Warning",   "PHONE_Crew_Row_1_Warning",  BindKind.Text),
            new Binding("row2Root",      "PHONE_Crew_Row_2",          BindKind.GameObject),
            new Binding("row2Name",      "PHONE_Crew_Row_2_Name",     BindKind.Text),
            new Binding("row2Loyalty",   "PHONE_Crew_Row_2_Loyalty",  BindKind.Text),
            new Binding("row2BarFill",   "PHONE_Crew_Row_2_BarFill",  BindKind.Image),
            new Binding("row2Wage",      "PHONE_Crew_Row_2_Wage",     BindKind.Text),
            new Binding("row2Warning",   "PHONE_Crew_Row_2_Warning",  BindKind.Text),
            new Binding("row3Root",      "PHONE_Crew_Row_3",          BindKind.GameObject),
            new Binding("row3Name",      "PHONE_Crew_Row_3_Name",     BindKind.Text),
            new Binding("row3Loyalty",   "PHONE_Crew_Row_3_Loyalty",  BindKind.Text),
            new Binding("row3BarFill",   "PHONE_Crew_Row_3_BarFill",  BindKind.Image),
            new Binding("row3Wage",      "PHONE_Crew_Row_3_Wage",     BindKind.Text),
            new Binding("row3Warning",   "PHONE_Crew_Row_3_Warning",  BindKind.Text),
            new Binding("row4Root",      "PHONE_Crew_Row_4",          BindKind.GameObject),
            new Binding("row4Name",      "PHONE_Crew_Row_4_Name",     BindKind.Text),
            new Binding("row4Loyalty",   "PHONE_Crew_Row_4_Loyalty",  BindKind.Text),
            new Binding("row4BarFill",   "PHONE_Crew_Row_4_BarFill",  BindKind.Image),
            new Binding("row4Wage",      "PHONE_Crew_Row_4_Wage",     BindKind.Text),
            new Binding("row4Warning",   "PHONE_Crew_Row_4_Warning",  BindKind.Text),
        };

        /// <summary>HudToastUI fields (hud-spec.md sec. 20.3 / 20.5, L2-08 / L2-09). Names as in Scripts/UI/HudToastUI.cs;
        /// no scene references (GameManager.Instance / GameEvents only).</summary>
        static readonly Binding[] ToastBindings =
        {
            new Binding("toastRoot", "HUD_Toast",      BindKind.GameObject),
            new Binding("toastText", "HUD_Toast_Text", BindKind.Text),
        };

        /// <summary>WorldReportUI fields (hud-spec.md sec. 22.2, L3/L4 live clock). Names as in Scripts/UI/WorldReportUI.cs.
        /// No scene references (reads GameManager / GameEvents only); maxEventLines is bound as an int literal (8).</summary>
        static readonly Binding[] WorldReportBindings =
        {
            new Binding("panel",         "WORLDREPORT_Panel",    BindKind.GameObject),
            new Binding("titleText",     "WORLDREPORT_Title",    BindKind.Text),
            new Binding("bodyText",      "WORLDREPORT_Body",     BindKind.Text),
            new Binding("dismissButton", "WORLDREPORT_Continue", BindKind.Button),
            new Binding("hintText",      "WORLDREPORT_Hint",     BindKind.Text),
            new Binding("maxEventLines", "8",                    BindKind.Int),
        };

        /// <summary>WorldCycleHud fields (hud-spec.md sec. 22.1, L3/L4 live clock). Names as in Scripts/UI/WorldCycleHud.cs.
        /// `ticker` is NOT here: it is the WorldTicker scene reference on RuntimeRoot/GameRoot (SceneWiringBuilder binds it);
        /// pausedChipBackground stays null (optional HUD_Cycle background tint).</summary>
        static readonly Binding[] CycleBindings =
        {
            new Binding("ringImage",  "HUD_CycleRing",   BindKind.Image),
            new Binding("phaseText",  "HUD_CyclePhase",  BindKind.Text),
            new Binding("pausedText", "HUD_CyclePaused", BindKind.Text),
        };

        /// <summary>WarRoomUI fields (hud-spec.md sec. 21.0-21.7, L5-L7; Scripts/UI/WarRoomUI.cs, 74 [SerializeField] fields).
        /// 73 are bound here; `toggleKey` (KeyCode, default R) stays at its serialized default. No scene references (reads
        /// GameManager / GameEvents / Catalog only). Generic arrays: node stem + element count + suffix (e.g. ltRowNames ->
        /// WAR_Lt_Row_1_Name..WAR_Lt_Row_8_Name); `pages` lists its six node names explicitly in tab order 0..5.</summary>
        static readonly Binding[] WarRoomBindings =
        {
            // frame
            new Binding("panelRoot",   "WAR_Panel",  BindKind.GameObject),
            new Binding("titleText",   "WAR_Title",  BindKind.Text),
            new Binding("errorText",   "WAR_Error",  BindKind.Text),
            new Binding("hintText",    "WAR_Hint",   BindKind.Text),
            new Binding("closeButton", "WAR_Close",  BindKind.Button),
            new Binding("tabButtons",  "WAR_Tab",    BindKind.ButtonArray, 11, ""),   // WAR_Tab_1..11 (sec. 23.0: 11 tabs)
            new Binding("tabLabels",   "WAR_Tab",    BindKind.TextArray, 11, "_Label"),
            new Binding("pages", "WAR_Tab_Lieutenants,WAR_Tab_Civic,WAR_Tab_Convoys,WAR_Tab_Market,WAR_Tab_Fronts,WAR_Tab_Quests,WAR_Tab_Nemesis,WAR_Tab_Shells,WAR_Tab_CaseFile,WAR_Tab_Stories,WAR_Tab_Mods", BindKind.GameObjectArray, 11, ""),
            // Lieutenants page
            new Binding("ltHeaderText", "WAR_Lt_Count",  BindKind.Text),
            new Binding("ltAlertText",  "WAR_Lt_Alert",  BindKind.Text),
            new Binding("ltEmptyText",  "WAR_Lt_Empty",  BindKind.Text),
            new Binding("ltActionText", "WAR_Lt_Action", BindKind.Text),
            new Binding("ltRowRoots",   "WAR_Lt_Row",    BindKind.GameObjectArray, 8, ""),
            new Binding("ltRowNames",   "WAR_Lt_Row",    BindKind.TextArray, 8, "_Name"),
            new Binding("ltRowCities",  "WAR_Lt_Row",    BindKind.TextArray, 8, "_City"),
            new Binding("ltRowStats",   "WAR_Lt_Row",    BindKind.TextArray, 8, "_Stats"),
            new Binding("ltRowWages",   "WAR_Lt_Row",    BindKind.TextArray, 8, "_Wage"),
            new Binding("ltRowStates",  "WAR_Lt_Row",    BindKind.TextArray, 8, "_State"),
            new Binding("ltRowButtons", "WAR_Lt_Row",    BindKind.ButtonArray, 8, ""),
            new Binding("ltPrevButton", "WAR_Lt_Prev",   BindKind.Button),
            new Binding("ltNextButton", "WAR_Lt_Next",   BindKind.Button),
            // Civic page
            new Binding("civicHeaderText",    "WAR_Civic_City",   BindKind.Text),
            new Binding("civicEmptyText",     "WAR_Civic_Empty",  BindKind.Text),
            new Binding("civicActionText",    "WAR_Civic_Action", BindKind.Text),
            new Binding("civicRowRoots",      "WAR_Civic_Row",    BindKind.GameObjectArray, 4, ""),
            new Binding("civicRowNames",      "WAR_Civic_Row",    BindKind.TextArray, 4, "_Name"),
            new Binding("civicRowFavors",     "WAR_Civic_Row",    BindKind.TextArray, 4, "_Favor"),
            new Binding("civicRowFavorFills", "WAR_Civic_Row",    BindKind.ImageArray, 4, "_Fill"),
            new Binding("civicRowRoles",      "WAR_Civic_Row",    BindKind.TextArray, 4, "_Role"),
            new Binding("civicRowBenefits",   "WAR_Civic_Row",    BindKind.TextArray, 4, "_Benefit"),
            new Binding("civicRowActions",    "WAR_Civic_Row",    BindKind.TextArray, 4, "_Action"),
            new Binding("civicRowButtons",    "WAR_Civic_Row",    BindKind.ButtonArray, 4, ""),
            new Binding("civicPrevButton",    "WAR_Civic_Prev",   BindKind.Button),
            new Binding("civicNextButton",    "WAR_Civic_Next",   BindKind.Button),
            // Convoys page
            new Binding("convoyHeaderText",  "WAR_Convoy_Summary", BindKind.Text),
            new Binding("convoyEmptyText",   "WAR_Convoy_Empty",   BindKind.Text),
            new Binding("convoyRowRoots",    "WAR_Convoy_Row",     BindKind.GameObjectArray, 6, ""),
            new Binding("convoyRowTexts",    "WAR_Convoy_Row",     BindKind.TextArray, 6, "_Text"),
            new Binding("dispatchPanel",     "WAR_Convoy_Dispatch", BindKind.GameObject),
            new Binding("dispatchText",      "WAR_Convoy_Dispatch_Text", BindKind.Text),
            new Binding("dispatchSummaryText", "WAR_Convoy_Dispatch_Summary", BindKind.Text),
            new Binding("dispatchConfirmButton", "WAR_Convoy_Dispatch_Confirm", BindKind.Button),
            new Binding("dispatchFromPrevButton", "WAR_Convoy_From_Prev", BindKind.Button),
            new Binding("dispatchFromNextButton", "WAR_Convoy_From_Next", BindKind.Button),
            new Binding("dispatchToPrevButton", "WAR_Convoy_To_Prev", BindKind.Button),
            new Binding("dispatchToNextButton", "WAR_Convoy_To_Next", BindKind.Button),
            new Binding("dispatchProductPrevButton", "WAR_Convoy_Product_Prev", BindKind.Button),
            new Binding("dispatchProductNextButton", "WAR_Convoy_Product_Next", BindKind.Button),
            new Binding("dispatchUnitsMinusButton", "WAR_Convoy_Units_Minus", BindKind.Button),
            new Binding("dispatchUnitsPlusButton", "WAR_Convoy_Units_Plus", BindKind.Button),
            new Binding("weighPanel",        "WAR_Convoy_Weigh",     BindKind.GameObject),
            new Binding("weighTitleText",    "WAR_Convoy_Weigh_Title", BindKind.Text),
            new Binding("weighText",         "WAR_Convoy_Weigh_Text", BindKind.Text),
            new Binding("weighOptionTexts",  "WAR_Convoy_Weigh_Option", BindKind.TextArray, 3, ""),
            // Market page
            new Binding("marketHeaderText", "WAR_Market_City",  BindKind.Text),
            new Binding("marketEmptyText",  "WAR_Market_Empty", BindKind.Text),
            new Binding("marketRowRoots",   "WAR_Market_Row",   BindKind.GameObjectArray, 8, ""),
            new Binding("marketRowTexts",   "WAR_Market_Row",   BindKind.TextArray, 8, "_Text"),
            new Binding("marketPrevButton", "WAR_Market_Prev",  BindKind.Button),
            new Binding("marketNextButton", "WAR_Market_Next",  BindKind.Button),
            // Fronts page
            new Binding("frontsHeaderText", "WAR_Fronts_Count", BindKind.Text),
            new Binding("frontsEmptyText",  "WAR_Fronts_Empty", BindKind.Text),
            new Binding("frontRowRoots",    "WAR_Front_Row",    BindKind.GameObjectArray, 10, ""),
            new Binding("frontRowTexts",    "WAR_Front_Row",    BindKind.TextArray, 10, "_Text"),
            new Binding("frontRowDetails",  "WAR_Front_Row",    BindKind.TextArray, 10, "_Detail"),
            // Quests page
            new Binding("questsHeaderText",  "WAR_Quests_Tab",   BindKind.Text),
            new Binding("questsEmptyText",   "WAR_Quests_Empty", BindKind.Text),
            new Binding("questRowRoots",     "WAR_Quest_Row",    BindKind.GameObjectArray, 4, ""),
            new Binding("questRowTexts",     "WAR_Quest_Row",    BindKind.TextArray, 4, "_Text"),
            new Binding("questRowDetails",   "WAR_Quest_Row",    BindKind.TextArray, 4, "_Detail"),
            new Binding("questsPrevButton",  "WAR_Quest_Prev",   BindKind.Button),
            new Binding("questsNextButton",  "WAR_Quest_Next",   BindKind.Button),
            new Binding("questsClaimButton", "WAR_Quest_Claim",  BindKind.Button),
            // ---- L8-L10 pages (hud-spec sec. 23.1-23.7; 50 additive fields appended to WarRoomUI.cs) ----
            // Nemesis page (tab 6)
            new Binding("nemesisHeaderText",  "WAR_Nem_Count",    BindKind.Text),
            new Binding("nemesisEmptyText",   "WAR_Nem_Empty",    BindKind.Text),
            new Binding("nemesisDossierText", "WAR_Nem_Dossier",  BindKind.Text),
            new Binding("nemesisActionText",  "WAR_Nem_Action",   BindKind.Text),
            new Binding("nemesisRows",        "WAR_Nem_Row",      BindKind.GameObjectArray, 6, ""),
            new Binding("nemesisRowNames",    "WAR_Nem_Row",      BindKind.TextArray, 6, "_Name"),
            new Binding("nemesisRowStates",   "WAR_Nem_Row",      BindKind.TextArray, 6, "_State"),
            new Binding("nemesisRowDetails",  "WAR_Nem_Row",      BindKind.TextArray, 6, "_Detail"),
            new Binding("nemesisRowButtons",  "WAR_Nem_Row",      BindKind.ButtonArray, 6, ""),
            new Binding("nemesisStrikeButton", "WAR_Nem_Strike",  BindKind.Button),
            new Binding("nemesisSitDownButton", "WAR_Nem_SitDown", BindKind.Button),
            // Shells page (tab 7)
            new Binding("shellHeaderText",    "WAR_Shell_Count",  BindKind.Text),
            new Binding("shellEmptyText",     "WAR_Shell_Empty",  BindKind.Text),
            new Binding("shellActionText",    "WAR_Shell_Action", BindKind.Text),
            new Binding("shellRows",          "WAR_Shell_Row",    BindKind.GameObjectArray, 4, ""),
            new Binding("shellRowTexts",      "WAR_Shell_Row",    BindKind.TextArray, 4, "_Text"),
            new Binding("shellRowDetails",    "WAR_Shell_Row",    BindKind.TextArray, 4, "_Detail"),
            new Binding("shellRowButtons",    "WAR_Shell_Row",    BindKind.ButtonArray, 4, ""),
            new Binding("shellConfirmButton", "WAR_Shell_Confirm", BindKind.Button),
            new Binding("shellPrevCityButton", "WAR_Shell_PrevCity", BindKind.Button),
            new Binding("shellNextCityButton", "WAR_Shell_NextCity", BindKind.Button),
            // Case file page (tab 8)
            new Binding("caseHeaderText",   "WAR_Case_Header",  BindKind.Text),
            new Binding("caseNoteText",     "WAR_Case_Note",    BindKind.Text),
            new Binding("caseFill",         "WAR_Case_Fill",    BindKind.Image),
            new Binding("caseEndingsText",  "WAR_Case_Endings", BindKind.Text),
            new Binding("caseDetailText",   "WAR_Case_Detail",  BindKind.Text),
            new Binding("caseActionText",   "WAR_Case_Action",  BindKind.Text),
            new Binding("caseEmptyText",    "WAR_Case_Empty",   BindKind.Text),
            new Binding("caseRows",         "WAR_Case_Row",     BindKind.GameObjectArray, 10, ""),
            new Binding("caseRowTexts",     "WAR_Case_Row",     BindKind.TextArray, 10, "_Text"),
            new Binding("caseRowDetails",   "WAR_Case_Row",     BindKind.TextArray, 10, "_Detail"),
            new Binding("caseRowButtons",   "WAR_Case_Row",     BindKind.ButtonArray, 10, ""),
            new Binding("caseDismissButton", "WAR_Case_Dismiss", BindKind.Button),
            // Stories page (tab 9)
            new Binding("storyHeaderText", "WAR_Story_Count",  BindKind.Text),
            new Binding("storyEmptyText",  "WAR_Story_Empty",  BindKind.Text),
            new Binding("storyActiveText", "WAR_Story_Active", BindKind.Text),
            new Binding("storyActionText", "WAR_Story_Action", BindKind.Text),
            new Binding("sideRows",        "WAR_Side_Row",     BindKind.GameObjectArray, 6, ""),
            new Binding("sideRowTexts",    "WAR_Side_Row",     BindKind.TextArray, 6, "_Text"),
            new Binding("sideRowDetails",  "WAR_Side_Row",     BindKind.TextArray, 6, "_Detail"),
            new Binding("sideRowButtons",  "WAR_Side_Row",     BindKind.ButtonArray, 6, ""),
            new Binding("sidePrevButton",  "WAR_Story_Prev",   BindKind.Button),
            new Binding("sideNextButton",  "WAR_Story_Next",   BindKind.Button),
            new Binding("sideConfirmButton", "WAR_Story_Confirm", BindKind.Button),
            // Mods page (tab 10, read-only)
            new Binding("modHeaderText", "WAR_Mod_Count",  BindKind.Text),
            new Binding("modFolderText", "WAR_Mod_Folder", BindKind.Text),
            new Binding("modEmptyText",  "WAR_Mod_Empty",  BindKind.Text),
            new Binding("modRows",       "WAR_Mod_Row",    BindKind.GameObjectArray, 8, ""),
            new Binding("modRowTexts",   "WAR_Mod_Row",    BindKind.TextArray, 8, "_Text"),
            new Binding("modRowDetails", "WAR_Mod_Row",    BindKind.TextArray, 8, "_Detail"),
        };

        /// <summary>CrisisModalUI fields (hud-spec.md sec. 21.6, L7; Scripts/UI/CrisisModalUI.cs, 8 [SerializeField] fields).
        /// All 8 bound. No scene references (reads GameManager / GameEvents only).</summary>
        static readonly Binding[] CrisisBindings =
        {
            new Binding("panelRoot",    "CRISIS_Panel",         BindKind.GameObject),
            new Binding("titleText",    "CRISIS_Title",         BindKind.Text),
            new Binding("setupText",    "CRISIS_Setup",         BindKind.Text),
            new Binding("choice1Button", "CRISIS_Choice_1",     BindKind.Button),
            new Binding("choice1Text",  "CRISIS_Choice_1_Text", BindKind.Text),
            new Binding("choice2Button", "CRISIS_Choice_2",     BindKind.Button),
            new Binding("choice2Text",  "CRISIS_Choice_2_Text", BindKind.Text),
            new Binding("hintText",     "CRISIS_Hint",          BindKind.Text),
        };

        /// <summary>SitDownUI fields (hud-spec.md sec. 23.2, L8; Scripts/UI/SitDownUI.cs, 15 [SerializeField] fields). All 15
        /// bound. No scene references (reads GameManager / GameEvents only). The wire layer adds the SitDownUI component to
        /// WorldTicker.pauseWhileOpen through the SIT_Move_1 Button (active only while SITDOWN_Panel is).</summary>
        static readonly Binding[] SitDownBindings =
        {
            new Binding("panelRoot",        "SITDOWN_Panel",      BindKind.GameObject),
            new Binding("kickerText",       "SIT_Kicker",         BindKind.Text),
            new Binding("titleText",        "SIT_Title",          BindKind.Text),
            new Binding("roundText",        "SIT_Round",          BindKind.Text),
            new Binding("openingText",      "SIT_Opening",        BindKind.Text),
            new Binding("yourLeverageText", "SIT_YourLeverage",   BindKind.Text),
            new Binding("theirLeverageText", "SIT_TheirLeverage", BindKind.Text),
            new Binding("cardsText",        "SIT_Cards",          BindKind.Text),
            new Binding("moveButtons",      "SIT_Move",           BindKind.ButtonArray, 6, ""),
            new Binding("moveTexts",        "SIT_Move",           BindKind.TextArray, 6, "_Text"),
            new Binding("confirmButton",    "SIT_Confirm",        BindKind.Button),
            new Binding("logTexts",         "SIT_Log",            BindKind.TextArray, 5, ""),
            new Binding("resultText",       "SIT_Result",         BindKind.Text),
            new Binding("hintText",         "SIT_Hint",           BindKind.Text),
            new Binding("errorText",        "SIT_Error",          BindKind.Text),
        };

        /// <summary>EndingUI fields (hud-spec.md sec. 23.5, L9; Scripts/UI/EndingUI.cs, 8 [SerializeField] fields). All 8 bound.
        /// No scene references (reads GameManager / GameEvents / TitleScreenUI only).</summary>
        static readonly Binding[] EndingBindings =
        {
            new Binding("panelRoot",    "ENDING_Panel",      BindKind.GameObject),
            new Binding("kickerText",   "ENDING_Kicker",     BindKind.Text),
            new Binding("titleText",    "ENDING_Title",      BindKind.Text),
            new Binding("taglineText",  "ENDING_Tagline",    BindKind.Text),
            new Binding("epilogueText", "ENDING_Epilogue",   BindKind.Text),
            new Binding("statsText",    "ENDING_Stats",      BindKind.Text),
            new Binding("returnButton", "ENDING_Return",     BindKind.Button),
            new Binding("hintText",     "ENDING_Hint",       BindKind.Text),
        };

        // =====================================================================================================
        //  MENU
        // =====================================================================================================
        [MenuItem("Underlord/Build HUD Prefabs", false, 110)]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[HudPrefabBuilder] Exit Play Mode before building the HUD prefab.");
                return;
            }
            if (File.Exists(PrefabPath))
            {
                bool overwrite = true;
                if (Application.isBatchMode)
                {
                    // DisplayDialog cannot show in -batchmode (returns false); a batch rebuild always overwrites.
                    Debug.Log("[HudPrefabBuilder] " + PrefabPath + " exists - batch mode: overwriting without the dialog.");
                }
                else
                {
                    overwrite = EditorUtility.DisplayDialog(
                        "Rebuild HUD_Canvas.prefab?",
                        "This regenerates " + PrefabPath + " from scratch.\n\nHand edits made to the prefab asset (layout, colours, extra children) are replaced; scene instances keep their own overrides. Continue?",
                        "Overwrite prefab", "Cancel");
                }
                if (!overwrite) return;
            }

            EnsureFolder(PrefabFolder);

            // UI kit (sec. 4q): the 8 Resources/UI/ui_*.png sprites -> tinted 9-slice / simple Sprites ([UIKit] log).
            Dictionary<string, Sprite> kitSprites = UiKitBuilder.EnsureImported();

            // Title key art -> Sprite (hud-spec.md sec. 18.6): TextureImporter Sprite / Single, sRGB, no mips, max 2048.
            string titleSpriteNote;
            Sprite titleSprite = PrepareTitleBackground(out titleSpriteNote);

            Context ctx = new Context();
            ctx.titleSprite = titleSprite;
            ctx.sprites = kitSprites;
            GameObject root = ctx.BuildRoot();

            int missingProps = 0;
            int boundHud = Bind(root.GetComponent<Underlord.UI.HudController>(), "HudController", HudBindings, ctx, ref missingProps);
            int boundMinigame = Bind(root.GetComponent<Underlord.UI.MinigameHudController>(), "MinigameHudController", MinigameBindings, ctx, ref missingProps);
            int boundPhone = Bind(root.GetComponent<Underlord.UI.PhoneController>(), "PhoneController", PhoneBindings, ctx, ref missingProps);
            int boundMap = Bind(root.GetComponent<Underlord.UI.WorldMapController>(), "WorldMapController", MapBindings, ctx, ref missingProps);
            int boundAway = Bind(root.GetComponent<Underlord.UI.AwayDigestUI>(), "AwayDigestUI", AwayBindings, ctx, ref missingProps);
            int boundOutcome = Bind(root.GetComponent<Underlord.UI.RunOutcomeUI>(), "RunOutcomeUI", RunOutcomeBindings, ctx, ref missingProps);
            int boundStory = Bind(root.GetComponent<Underlord.UI.StoryTrackerUI>(), "StoryTrackerUI", StoryBindings, ctx, ref missingProps);
            int boundTitle = Bind(root.GetComponent<Underlord.UI.TitleScreenUI>(), "TitleScreenUI", TitleBindings, ctx, ref missingProps);
            int boundCrew = Bind(root.GetComponent<Underlord.UI.CrewPageUI>(), "CrewPageUI", CrewBindings, ctx, ref missingProps);       // L2-09
            int boundToast = Bind(root.GetComponent<Underlord.UI.HudToastUI>(), "HudToastUI", ToastBindings, ctx, ref missingProps);    // L2-09
            int boundReport = Bind(root.GetComponent<Underlord.UI.WorldReportUI>(), "WorldReportUI", WorldReportBindings, ctx, ref missingProps); // L3/L4 live clock
            int boundCycle = Bind(root.GetComponent<Underlord.UI.WorldCycleHud>(), "WorldCycleHud", CycleBindings, ctx, ref missingProps);         // L3/L4 live clock
            int boundWar = Bind(root.GetComponent<Underlord.UI.WarRoomUI>(), "WarRoomUI", WarRoomBindings, ctx, ref missingProps);                // L5-L7 War Room (sec. 21.0-21.7)
            int boundCrisis = Bind(root.GetComponent<Underlord.UI.CrisisModalUI>(), "CrisisModalUI", CrisisBindings, ctx, ref missingProps);      // L7 crisis modal (sec. 21.6)
            int boundSit = Bind(root.GetComponent<Underlord.UI.SitDownUI>(), "SitDownUI", SitDownBindings, ctx, ref missingProps);                // L8 Sit-Down modal (sec. 23.2)
            int boundEnding = Bind(root.GetComponent<Underlord.UI.EndingUI>(), "EndingUI", EndingBindings, ctx, ref missingProps);               // L9 ending screen (sec. 23.5)
            Underlord.UI.DialogueUI[] dialogueUis = root.GetComponents<Underlord.UI.DialogueUI>();
            int boundDialogue = 0;
            for (int i = 0; i < dialogueUis.Length; i++)
                boundDialogue = Bind(dialogueUis[i], "DialogueUI", DialogueBindings, ctx, ref missingProps);

            bool success;
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out success);
            UnityEngine.Object.DestroyImmediate(root); // staging copy in the open scene; the scene itself is not saved
            AssetDatabase.SaveAssets();

            if (!success)
            {
                Debug.LogError("[HudPrefabBuilder] PrefabUtility.SaveAsPrefabAsset failed for " + PrefabPath);
                return;
            }

            int totalBindings = HudBindings.Length + MinigameBindings.Length + PhoneBindings.Length + MapBindings.Length + AwayBindings.Length + RunOutcomeBindings.Length + StoryBindings.Length + TitleBindings.Length + WorldReportBindings.Length + CycleBindings.Length + WarRoomBindings.Length + CrisisBindings.Length + SitDownBindings.Length + EndingBindings.Length + CrewBindings.Length + ToastBindings.Length + DialogueBindings.Length;
            int boundTotal = boundHud + boundMinigame + boundPhone + boundMap + boundAway + boundOutcome + boundStory + boundTitle + boundReport + boundCycle + boundWar + boundCrisis + boundSit + boundEnding + boundCrew + boundToast + boundDialogue;
            string summary = "[HudPrefabBuilder] Built " + PrefabPath + " (" + ctx.nodes.Count + " objects). Bound " + boundTotal + "/" + totalBindings + " serialized field bindings (HudController " + boundHud + "/" + HudBindings.Length + ", MinigameHudController " + boundMinigame + "/" + MinigameBindings.Length + ", PhoneController " + boundPhone + "/" + PhoneBindings.Length + ", WorldMapController " + boundMap + "/" + MapBindings.Length + ", AwayDigestUI " + boundAway + "/" + AwayBindings.Length + ", RunOutcomeUI " + boundOutcome + "/" + RunOutcomeBindings.Length + ", StoryTrackerUI " + boundStory + "/" + StoryBindings.Length + ", TitleScreenUI " + boundTitle + "/" + TitleBindings.Length + ", WorldReportUI " + boundReport + "/" + WorldReportBindings.Length + ", WorldCycleHud " + boundCycle + "/" + CycleBindings.Length + ", WarRoomUI " + boundWar + "/" + WarRoomBindings.Length + ", CrisisModalUI " + boundCrisis + "/" + CrisisBindings.Length + ", SitDownUI " + boundSit + "/" + SitDownBindings.Length + ", EndingUI " + boundEnding + "/" + EndingBindings.Length + ", CrewPageUI " + boundCrew + "/" + CrewBindings.Length + ", HudToastUI " + boundToast + "/" + ToastBindings.Length + ", DialogueUI " + boundDialogue + "/" + DialogueBindings.Length + " on " + dialogueUis.Length + " components).";
            Debug.Log("[HudPrefabBuilder] title background: " + titleSpriteNote);
            if (missingProps > 0 || ctx.MissingNodes > 0)
                Debug.LogWarning(summary + " MISSING: " + missingProps + " property/properties and " + ctx.MissingNodes + " node(s) - see the warnings above.");
            else
                Debug.Log(summary + " Left for scene wiring: MinigameHudController.station -> the MixStation on Alley_Still, DialogueUI.runner on the two DialogueUI components -> Darlene's / Randy's DialogueRunner, WorldMapController.travelService -> the CityTravelService on GameRoot, and WorldCycleHud.ticker -> the WorldTicker on GameRoot (all scene references; SceneWiringBuilder binds them; the scene also needs an EventSystem for button clicks). WarRoomUI, CrisisModalUI, SitDownUI and EndingUI have no scene references (GameManager / GameEvents only; the wire layer adds SIT_Move_1 and ENDING_Return to WorldTicker.pauseWhileOpen). Labels, colours and tunables keep their script defaults (WarRoomUI.toggleKey stays KeyCode.R).");

            if (ctx.font == null)
                Debug.LogWarning("[HudPrefabBuilder] No built-in font was found; the Text components have font = null. Assign a Font to every Text in the prefab (hud-spec.md sec. 2.2).");
        }

        // =====================================================================================================
        //  SERIALIZED FIELD BINDING (by the real field names; a missing property / node warns, never silent)
        // =====================================================================================================
        static int Bind(UnityEngine.Object target, string owner, Binding[] table, Context ctx, ref int missingProps)
        {
            if (target == null)
            {
                Debug.LogWarning("[HudPrefabBuilder] " + owner + " component is missing on HUD_Canvas - " + table.Length + " field(s) not bound.");
                missingProps += table.Length;
                return 0;
            }
            SerializedObject so = new SerializedObject(target);
            int bound = 0;
            for (int i = 0; i < table.Length; i++)
            {
                Binding b = table[i];
                SerializedProperty prop = so.FindProperty(b.Field);
                if (prop == null)
                {
                    Debug.LogWarning("[HudPrefabBuilder] " + owner + " has no serialized property '" + b.Field + "' - check Scripts/UI/" + owner + ".cs. Field skipped.");
                    missingProps++;
                    continue;
                }
                if (b.Kind == BindKind.Int)
                {
                    int literal;
                    if (!int.TryParse(b.Node, out literal))
                    {
                        Debug.LogWarning("[HudPrefabBuilder] " + owner + "." + b.Field + ": bad int literal '" + b.Node + "' - skipped.");
                        missingProps++;
                        continue;
                    }
                    prop.intValue = literal;
                    bound++;
                    continue;
                }
                if (b.Kind == BindKind.MapNodesArray8)
                {
                    if (!prop.isArray)
                    {
                        Debug.LogWarning("[HudPrefabBuilder] " + owner + "." + b.Field + " is not an array property - skipped.");
                        missingProps++;
                        continue;
                    }
                    prop.arraySize = 8;
                    for (int k = 0; k < 8; k++)
                    {
                        string baseName = b.Node + "_" + (k + 1);
                        UiNode card = ctx.Require(baseName, owner + "." + b.Field + "[" + k + "].root");
                        UiNode nameNode = ctx.Require(baseName + "_Name", owner + "." + b.Field + "[" + k + "].nameText");
                        UiNode stateNode = ctx.Require(baseName + "_State", owner + "." + b.Field + "[" + k + "].stateText");
                        UiNode detailNode = ctx.Require(baseName + "_Detail", owner + "." + b.Field + "[" + k + "].detailText");
                        SerializedProperty el = prop.GetArrayElementAtIndex(k);
                        if (!SetRel(el, "root", card != null ? card.Go : null, owner, b.Field, k)) missingProps++;
                        if (!SetRel(el, "rect", card != null ? card.Rt : null, owner, b.Field, k)) missingProps++;
                        if (!SetRel(el, "button", card != null ? card.Button : null, owner, b.Field, k)) missingProps++;
                        if (!SetRel(el, "nameText", nameNode != null ? nameNode.Text : null, owner, b.Field, k)) missingProps++;
                        if (!SetRel(el, "stateText", stateNode != null ? stateNode.Text : null, owner, b.Field, k)) missingProps++;
                        if (!SetRel(el, "detailText", detailNode != null ? detailNode.Text : null, owner, b.Field, k)) missingProps++;
                    }
                    bound++;
                    continue;
                }
                if (IsArrayKind(b.Kind))
                {
                    if (!prop.isArray)
                    {
                        Debug.LogWarning("[HudPrefabBuilder] " + owner + "." + b.Field + " is not an array property - skipped.");
                        missingProps++;
                        continue;
                    }
                    int count = ArrayCount(b);
                    prop.arraySize = count;
                    for (int k = 0; k < count; k++)
                    {
                        UiNode element = ctx.Require(ArrayNodeName(b, k), owner + "." + b.Field + "[" + k + "]");
                        prop.GetArrayElementAtIndex(k).objectReferenceValue = element != null ? ArrayValue(b.Kind, element) : null;
                    }
                    bound++;
                    continue;
                }
                UiNode node = ctx.Require(b.Node, owner + "." + b.Field);
                if (node == null) continue; // warning already logged by Require
                UnityEngine.Object value = null;
                switch (b.Kind)
                {
                    case BindKind.GameObject: value = node.Go; break;
                    case BindKind.Text: value = node.Text; break;
                    case BindKind.Image: value = node.Image; break;
                    case BindKind.Button: value = node.Button; break;
                    case BindKind.RectTransform: value = node.Rt; break;
                    case BindKind.CrewPage: value = ctx.crewPage; break; // L2-09: CrewPageUI component on the prefab root
                }
                prop.objectReferenceValue = value;
                bound++;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return bound;
        }

        /// <summary>Sets one sub-field of a MapNodeView array element; logs when the field is gone.</summary>
        static bool SetRel(SerializedProperty element, string relName, UnityEngine.Object value, string owner, string field, int index)
        {
            SerializedProperty p = element.FindPropertyRelative(relName);
            if (p == null)
            {
                Debug.LogWarning("[HudPrefabBuilder] " + owner + "." + field + "[" + index + "] has no sub-property '" + relName + "' - check MapNodeView in Scripts/UI/WorldMapController.cs. Skipped.");
                return false;
            }
            p.objectReferenceValue = value;
            return true;
        }

        static bool IsArrayKind(BindKind k)
        {
            return k == BindKind.ImageArray3 || k == BindKind.TextArray6 || k == BindKind.ButtonArray4 || k == BindKind.OptionTextArray4 || k == BindKind.TextArray8
                || k == BindKind.TextArray || k == BindKind.ButtonArray || k == BindKind.ImageArray || k == BindKind.GameObjectArray;
        }

        static bool IsGenericArrayKind(BindKind k)
        {
            return k == BindKind.TextArray || k == BindKind.ButtonArray || k == BindKind.ImageArray || k == BindKind.GameObjectArray;
        }

        static int ArrayCount(Binding b)
        {
            switch (b.Kind)
            {
                case BindKind.ImageArray3: return 3;   // MG_Pip_1..3
                case BindKind.TextArray6: return 6;    // PHONE_Feed_Row_1..6
                case BindKind.ButtonArray4: return 4;  // DIALOGUE_Option_1..4
                case BindKind.OptionTextArray4: return 4; // DIALOGUE_Option_1..4_Text
                case BindKind.TextArray8: return 8;       // AWAY_Row_1..8
            }
            return IsGenericArrayKind(b.Kind) ? b.Count : 0;
        }

        static string ArrayNodeName(Binding b, int i)
        {
            if (b.Kind == BindKind.OptionTextArray4) return b.Node + "_" + (i + 1) + "_Text";
            if (b.Node.IndexOf(',') >= 0) // explicit node list (WarRoomUI.pages: WAR_Tab_Lieutenants, WAR_Tab_Civic, ...)
            {
                string[] parts = b.Node.Split(',');
                return i < parts.Length ? parts[i].Trim() : b.Node;
            }
            if (IsGenericArrayKind(b.Kind)) return b.Node + "_" + (i + 1) + (b.Suffix ?? "");
            return b.Node + "_" + (i + 1);
        }

        static UnityEngine.Object ArrayValue(BindKind k, UiNode n)
        {
            if (k == BindKind.ImageArray3 || k == BindKind.ImageArray) return n.Image;
            if (k == BindKind.ButtonArray4 || k == BindKind.ButtonArray) return n.Button;
            if (k == BindKind.GameObjectArray) return n.Go;
            return n.Text;
        }

        // =====================================================================================================
        //  HIERARCHY BUILDER (runs in the open scene on a staging object)
        // =====================================================================================================
        sealed class UiNode
        {
            public string Name;
            public GameObject Go;
            public RectTransform Rt;
            public Image Image;
            public Text Text;
            public Button Button;
        }

        sealed class Context
        {
            public readonly Dictionary<string, UiNode> nodes = new Dictionary<string, UiNode>();
            public Font font;
            public Sprite titleSprite;
            public Dictionary<string, Sprite> sprites; // UiKitBuilder.EnsureImported(): ui_round_16 ... ui_shade_h (null / partial when a PNG is missing)
            public int MissingNodes;
            public Underlord.UI.CrewPageUI crewPage; // L2-09: PhoneController.crewPageUI -> this component on the root

            public UiNode Require(string nodeName, string forWhat)
            {
                UiNode n;
                if (nodes.TryGetValue(nodeName, out n)) return n;
                Debug.LogWarning("[HudPrefabBuilder] node '" + nodeName + "' not found for " + forWhat + " - left unassigned.");
                MissingNodes++;
                return null;
            }

            // ------------------------------------------------------------------ rect + graphic helpers
            RectTransform RectNode(string name, Transform parent)
            {
                GameObject go = new GameObject(name, typeof(RectTransform));
                RectTransform rt = (RectTransform)go.transform;
                rt.SetParent(parent, false);
                nodes[name] = new UiNode { Name = name, Go = go, Rt = rt };
                return rt;
            }

            public Image Panel(string name, Transform parent, string hex, float alpha, bool raycast = false)
            {
                RectTransform rt = RectNode(name, parent);
                Image img = rt.gameObject.AddComponent<Image>();
                img.sprite = null;            // no sprite: a plain colour quad
                img.color = Col(hex, alpha);
                img.raycastTarget = raycast;  // only the DIALOGUE_Option_* row Images may take pointer clicks (hud-spec.md sec. 10.5)
                nodes[name].Image = img;
                return img;
            }

            public Sprite Kit(string name)
            {
                Sprite s = null;
                if (sprites != null && !string.IsNullOrEmpty(name)) sprites.TryGetValue(name, out s);
                return s;
            }

            // Sprite + Image.Type on an Image: Sliced for the 9-slice kit sprites (round_16 / round_8 / pill / outline_16),
            // Simple for ring / disc / shades. No sprite imported (null name or missing PNG): the Image stays a plain quad.
            public void ApplyKit(Image img, string spriteName)
            {
                if (img == null || string.IsNullOrEmpty(spriteName)) return;
                Sprite s = Kit(spriteName);
                if (s == null) return;
                img.sprite = s;
                bool sliced = spriteName == KitRound16 || spriteName == KitRound8 || spriteName == KitPill || spriteName == KitOutline16;
                img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            }

            // Rounded 9-slice panel (ui_round_16 / ui_round_8 / ui_pill) or a plain colour rectangle without its sprite.
            public Image KitPanel(string name, Transform parent, string hex, float alpha, string spriteName, bool raycast = false)
            {
                Image img = Panel(name, parent, hex, alpha, raycast);
                ApplyKit(img, spriteName);
                return img;
            }

            // Frame outline: child Image <name> stretched over the frame, ui_outline_16 (Sliced), #B3A08A alpha 0.5, raycast
            // off. Call right after the frame Image is created so it is the frame's FIRST child (above the fill, below
            // the content) - it replaces the plain Outline component of the old frames.
            public Image AddKitOutline(Image frame, string name)
            {
                Image o = KitPanel(name, frame.transform, KitOutlineHex, KitOutlineAlpha, KitOutline16);
                Stretch(o.rectTransform, 0f, 0f, 0f, 0f);
                return o;
            }

            public Text Label(string name, Transform parent, string content, int fontSize, TextAnchor align, string hex, bool bold, bool shadow)
            {
                RectTransform rt = RectNode(name, parent);
                Text t = rt.gameObject.AddComponent<Text>();
                t.font = font;
                t.text = content;
                t.fontSize = fontSize;
                t.alignment = align;
                t.color = Col(hex, 1f);
                t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
                t.supportRichText = false;
                t.resizeTextForBestFit = false;
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                t.raycastTarget = false;
                if (shadow)
                {
                    Shadow sh = rt.gameObject.AddComponent<Shadow>();
                    sh.effectColor = Col(ShadowHex, ShadowAlpha);
                    sh.effectDistance = new Vector2(0f, -2f);
                }
                nodes[name].Text = t;
                return t;
            }

            static void Place(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta)
            {
                rt.anchorMin = anchorMin;
                rt.anchorMax = anchorMax;
                rt.pivot = pivot;
                rt.anchoredPosition = anchoredPosition;
                rt.sizeDelta = sizeDelta;
            }

            static void Stretch(RectTransform rt, float left, float right, float top, float bottom)
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(left, bottom);
                rt.offsetMax = new Vector2(-right, -top);
            }

            static void Band(RectTransform rt, float left01, float right01)
            {
                rt.anchorMin = new Vector2(left01, 0f);
                rt.anchorMax = new Vector2(right01, 1f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }

            static Vector2 V2(float x, float y) { return new Vector2(x, y); }
            static readonly Vector2 TopLeft = new Vector2(0f, 1f);
            static readonly Vector2 TopRight = new Vector2(1f, 1f);
            static readonly Vector2 BottomLeft = new Vector2(0f, 0f);
            static readonly Vector2 BottomRight = new Vector2(1f, 0f);
            static readonly Vector2 BottomCentre = new Vector2(0.5f, 0f);
            static readonly Vector2 Centre = new Vector2(0.5f, 0.5f);
            static readonly Vector2 LeftMid = new Vector2(0f, 0.5f);

            // Panel border: Outline #B3A08A (2, -2) (hud-spec.md sec. 12.3 / 13.3 / 15.3).
            static void AddOutline(Image img)
            {
                Outline border = img.gameObject.AddComponent<Outline>();
                border.effectColor = Col(MeterBorderHex, 1f);
                border.effectDistance = new Vector2(2f, -2f);
            }

            // Clickable panel button: Button + Image (Raycast Target ON), Transition None, Target Graphic = its
            // Image, no persistent onClick listeners (the controller adds its own in OnEnable).
            Button Clickable(string name, Transform parent, string hex, float alpha, string spriteName = null)
            {
                Image image = KitPanel(name, parent, hex, alpha, spriteName, true);
                Button b = image.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.targetGraphic = image;
                nodes[name].Button = b;
                return b;
            }

            // ------------------------------------------------------------------ the whole canvas
            public GameObject BuildRoot()
            {
                font = LoadBuiltinFont();

                GameObject rootGo = new GameObject(PrefabName, typeof(RectTransform));
                RectTransform rootRt = (RectTransform)rootGo.transform;
                nodes[PrefabName] = new UiNode { Name = PrefabName, Go = rootGo, Rt = rootRt };

                Canvas canvas = rootGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.pixelPerfect = false;
                canvas.sortingOrder = CanvasSortOrder;

                CanvasScaler scaler = rootGo.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(RefWidth, RefHeight);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;

                // GraphicRaycaster is on the root because DIALOGUE_Option_1..4 are Buttons (hud-spec.md sec. 10.5).
                // No EventSystem here - the scene (City_Ashford) owns it.
                rootGo.AddComponent<Underlord.UI.HudController>();
                rootGo.AddComponent<Underlord.UI.MinigameHudController>();
                rootGo.AddComponent<Underlord.UI.PhoneController>();
                rootGo.AddComponent<Underlord.UI.WorldMapController>(); // travelService is a scene ref (CityTravelService on GameRoot)
                rootGo.AddComponent<Underlord.UI.AwayDigestUI>();       // digestSource null = auto-pickup from GameManager.LastLoad
                rootGo.AddComponent<Underlord.UI.RunOutcomeUI>();
                rootGo.AddComponent<Underlord.UI.StoryTrackerUI>();     // no scene refs: GameManager.Instance / GameEvents only
                rootGo.AddComponent<Underlord.UI.TitleScreenUI>();      // title overlay (T-063): no scene refs either
                rootGo.AddComponent<Underlord.UI.WorldReportUI>();      // L3/L4 live clock: cycle report panel (sec. 22.2), no scene refs
                rootGo.AddComponent<Underlord.UI.WorldCycleHud>();      // L3/L4 live clock: HUD_Cycle strip (sec. 22.1); ticker bound at scene wiring
                rootGo.AddComponent<Underlord.UI.WarRoomUI>();          // L5-L7 War Room (sec. 21.0-21.7): no scene refs (GameManager / GameEvents only)
                rootGo.AddComponent<Underlord.UI.CrisisModalUI>();      // L7 crisis modal (sec. 21.6): no scene refs; draws over the War Room
                rootGo.AddComponent<Underlord.UI.SitDownUI>();          // L8 Sit-Down modal (sec. 23.2): no scene refs; draws after CRISIS_Panel
                rootGo.AddComponent<Underlord.UI.EndingUI>();           // L9 ending screen (sec. 23.5): no scene refs; draws after RUNOUTCOME_Panel, before TITLE_Panel
                crewPage = rootGo.AddComponent<Underlord.UI.CrewPageUI>(); // L2-09: phone crew page (sec. 20.4), no scene refs
                rootGo.AddComponent<Underlord.UI.HudToastUI>();         // L2-09: top-centre toast (sec. 20.5), no scene refs
                rootGo.AddComponent<Underlord.UI.DialogueUI>(); // two components: one per NPC runner; panel refs bound, runner empty
                rootGo.AddComponent<Underlord.UI.DialogueUI>();
                rootGo.AddComponent<GraphicRaycaster>();

                BuildHud(rootRt);
                BuildStory(rootRt); // sec. 17.2: sibling right after HUD_RespectHeat (top-left stack)
                BuildToast(rootRt); // L2-09 sec. 20.3: sibling after HUD_Story, before the modal panels and TITLE_Panel
                BuildMinigameHud(rootRt);
                BuildDialogue(rootRt);
                BuildPhone(rootRt);
                BuildMap(rootRt);
                BuildAway(rootRt);
                BuildWorldReport(rootRt); // L3/L4 sec. 22.2: sibling after AWAY_Panel, before RUNOUTCOME_Panel / TITLE_Panel
                BuildWarRoom(rootRt); // L5-L10 sec. 21.0 + 23.0: WAR_Panel after WORLDREPORT_Panel, before CRISIS_Panel / RUNOUTCOME_Panel / TITLE_Panel
                BuildCrisis(rootRt); // L7 sec. 21.6: CRISIS_Panel after WAR_Panel (draws over the War Room), before SITDOWN_Panel / RUNOUTCOME_Panel / TITLE_Panel
                BuildSitDown(rootRt); // L8 sec. 23.2: SITDOWN_Panel after CRISIS_Panel, before RUNOUTCOME_Panel / TITLE_Panel
                BuildRunOutcome(rootRt);
                BuildEnding(rootRt); // L9 sec. 23.5: ENDING_Panel after RUNOUTCOME_Panel, before TITLE_Panel
                BuildTitle(rootRt); // sec. 18.3: LAST child of HUD_Canvas (after ENDING_Panel): draws above everything
                return rootGo;
            }

            // ------------------------------------------------------------------ T-005 HUD (hud-spec.md sec. 2.1)
            void BuildHud(RectTransform root)
            {
                // HUD_Prompt: bottom-centre pill (ui_pill, #0F0D0C alpha 0.82, 30 Bold cream, 24 px side padding).
                // 24 px margin band at the bottom (y 48 = 2 x 24). Left active in the prefab; HudController.Start hides it.
                Image prompt = KitPanel("HUD_Prompt", root, KitBgHex, 0.82f, KitPill);
                Place(prompt.rectTransform, BottomCentre, BottomCentre, BottomCentre, V2(0f, 48f), V2(720f, 68f));
                Text promptText = Label("HUD_Prompt_Text", prompt.transform, "", 30, TextAnchor.MiddleCenter, TextNeutralHex, true, true);
                Stretch(promptText.rectTransform, 24f, 24f, 8f, 8f);

                // HUD_Cash: top-left pill (24 px margin), 440 x 64 (#14110F alpha 0.92, ui_pill): clean (cream 28) | dot |
                // dirty (amber 28), 188 px text columns, HUD_Cash_Divider = 6 x 6 ui_disc in the line colour.
                Image cash = KitPanel("HUD_Cash", root, PanelHex, KitPanelAlpha, KitPill);
                Place(cash.rectTransform, TopLeft, TopLeft, TopLeft, V2(24f, -24f), V2(440f, 64f));
                Text clean = Label("HUD_Cash_Clean", cash.transform, EmDash, 28, TextAnchor.MiddleLeft, TextNeutralHex, false, true);
                clean.horizontalOverflow = HorizontalWrapMode.Overflow;
                Place(clean.rectTransform, TopLeft, TopLeft, TopLeft, V2(22f, -12f), V2(188f, 40f));
                Image cashDot = KitPanel("HUD_Cash_Divider", cash.transform, KitLineHex, 1f, KitDisc);
                Place(cashDot.rectTransform, TopLeft, TopLeft, TopLeft, V2(218f, -29f), V2(6f, 6f));
                Text dirty = Label("HUD_Cash_Dirty", cash.transform, EmDash, 28, TextAnchor.MiddleLeft, TextAmberHex, false, true);
                dirty.horizontalOverflow = HorizontalWrapMode.Overflow;
                Place(dirty.rectTransform, TopLeft, TopLeft, TopLeft, V2(232f, -12f), V2(188f, 40f));

                // HUD_DayClock: top-right pill (24 px margin), 600 x 64, clock text 26 right-aligned cream, single line
                // (Overflow: "Day 3 \u00B7 14:00 \u2014 Day \u00B7 shops open").
                Image clock = KitPanel("HUD_DayClock", root, PanelHex, KitPanelAlpha, KitPill);
                Place(clock.rectTransform, TopRight, TopRight, TopRight, V2(-24f, -24f), V2(600f, 64f));
                Text clockText = Label("HUD_DayClock_Text", clock.transform, EmDash, 26, TextAnchor.MiddleRight, TextNeutralHex, false, true);
                clockText.horizontalOverflow = HorizontalWrapMode.Overflow;
                Place(clockText.rectTransform, TopRight, TopRight, TopRight, V2(-24f, -12f), V2(552f, 40f));

                BuildCycle(root); // 12 px below HUD_DayClock (sibling right after it); also creates the HUD_PhaseChip chip

                // HUD_RespectHeat: top-left pill 12 px below HUD_Cash (-24 - 64 - 12 = -100), 440 x 52 (#14110F alpha 0.92,
                // ui_pill): respect (cream 24) | dot | heat (amber 24), 188 px text columns.
                Image stats = KitPanel("HUD_RespectHeat", root, PanelHex, KitPanelAlpha, KitPill);
                Place(stats.rectTransform, TopLeft, TopLeft, TopLeft, V2(24f, -100f), V2(440f, 52f));
                Text respect = Label("HUD_Respect", stats.transform, EmDash, 24, TextAnchor.MiddleLeft, TextNeutralHex, false, true);
                respect.horizontalOverflow = HorizontalWrapMode.Overflow;
                Place(respect.rectTransform, TopLeft, TopLeft, TopLeft, V2(22f, -10f), V2(188f, 32f));
                Image statsDot = KitPanel("HUD_RespectHeat_Divider", stats.transform, KitLineHex, 1f, KitDisc);
                Place(statsDot.rectTransform, TopLeft, TopLeft, TopLeft, V2(218f, -23f), V2(6f, 6f));
                Text heat = Label("HUD_Heat", stats.transform, EmDash, 24, TextAnchor.MiddleLeft, TextAmberHex, false, true);
                heat.horizontalOverflow = HorizontalWrapMode.Overflow;
                Place(heat.rectTransform, TopLeft, TopLeft, TopLeft, V2(232f, -10f), V2(188f, 32f));
            }

            // ------------------------------------------------------------------ L3/L4 live clock strip (hud-spec.md sec. 22.1)
            void BuildCycle(RectTransform root)
            {
                // HUD_Cycle: pill 12 px below HUD_DayClock (-24 - 64 - 12 = -100), top-right (-24, -100), 600 x 44,
                // #14110F alpha 0.78, ui_pill, Raycast Target off. Always visible; WorldCycleHud drives ring / phase / paused.
                Image cycle = KitPanel("HUD_Cycle", root, PanelHex, 0.78f, KitPill);
                Place(cycle.rectTransform, TopRight, TopRight, TopRight, V2(-24f, -100f), V2(600f, 44f));

                // HUD_CycleRing: ui_ring Image Filled Radial360 (fillOrigin Top, clockwise), 28 x 28 at TL (16, -8), amber
                // #FFD27A; WorldCycleHud sets fillAmount = ticker.CycleProgress01 (and mutes the colour while paused).
                Image ring = Panel("HUD_CycleRing", cycle.transform, CycleRingHex, 1f);
                ApplyKit(ring, KitRing);
                ring.type = Image.Type.Filled;
                ring.fillMethod = Image.FillMethod.Radial360;
                ring.fillOrigin = (int)Image.Origin360.Top;
                ring.fillClockwise = true;
                ring.fillAmount = 1f;
                Place(ring.rectTransform, TopLeft, TopLeft, TopLeft, V2(16f, -8f), V2(28f, 28f));

                // HUD_CyclePhase: Text 22 Bold MiddleLeft at TL (56, -6), 200 x 32, #F5F1E6, placeholder "-" (no state);
                // single line ("Dusk \u00B7 42s left") -> Horizontal Overflow.
                Text phase = Label("HUD_CyclePhase", cycle.transform, EmDash, 22, TextAnchor.MiddleLeft, CyclePhaseHex, true, true);
                phase.horizontalOverflow = HorizontalWrapMode.Overflow;
                Place(phase.rectTransform, TopLeft, TopLeft, TopLeft, V2(56f, -6f), V2(200f, 32f));

                // HUD_CyclePaused: Text 20 Bold MiddleRight at TR (-16, -8), 280 x 28, #FF9A8C ("PAUSED \u00B7 REPORT");
                // WorldCycleHud keeps it hidden while the world runs and names the blocker while paused.
                Text paused = Label("HUD_CyclePaused", cycle.transform, "PAUSED \u00B7 REPORT", 20, TextAnchor.MiddleRight, CyclePausedHex, true, true);
                paused.horizontalOverflow = HorizontalWrapMode.Overflow;
                Place(paused.rectTransform, TopRight, TopRight, TopRight, V2(-16f, -8f), V2(280f, 28f));

                // HUD_PhaseChip: small pill 12 px below HUD_Cycle (-100 - 44 - 12 = -156), top-right, right-aligned 120 x 30
                // (#14110F alpha 0.92, ui_pill) carrying the HUD_Phase text (HudController.phaseText: "Day" / "Night"),
                // 18 Bold centred muted.
                Image chip = KitPanel("HUD_PhaseChip", root, PanelHex, KitPanelAlpha, KitPill);
                Place(chip.rectTransform, TopRight, TopRight, TopRight, V2(-24f, -156f), V2(120f, 30f));
                Text phaseChip = Label("HUD_Phase", chip.transform, EmDash, 18, TextAnchor.MiddleCenter, KitMutedHex, true, true);
                Stretch(phaseChip.rectTransform, 10f, 10f, 2f, 2f);
            }

            // ------------------------------------------------------------------ L3/L4 cycle report panel (hud-spec.md sec. 22.2)
            void BuildWorldReport(RectTransform root)
            {
                // WORLDREPORT_Panel: full-screen dimmer #000000 alpha 0.45, Raycast Target ON (blocks the HUD below while
                // the report is open); active in the prefab, WorldReportUI hides it in OnEnable / Start. Sibling after
                // AWAY_Panel, before RUNOUTCOME_Panel / TITLE_Panel (sec. 22.2: after WAR_Panel / CRISIS_Panel when those exist).
                Image dimmer = Panel("WORLDREPORT_Panel", root, OverlayDimmerHex, ReportDimmerAlpha, true);
                Stretch(dimmer.rectTransform, 0f, 0f, 0f, 0f);

                // WORLDREPORT_Frame: 1080 x 760, #14110F alpha 0.92, ui_round_16 + first-child outline image
                // WORLDREPORT_Frame_Outline (ui_outline_16, #B3A08A alpha 0.5), centred (same construction as RUNOUTCOME_Frame).
                Image frame = KitPanel("WORLDREPORT_Frame", dimmer.transform, PanelHex, ReportFrameAlpha, KitRound16);
                Place(frame.rectTransform, Centre, Centre, Centre, V2(0f, 0f), V2(1080f, 760f));
                AddKitOutline(frame, "WORLDREPORT_Frame_Outline");

                // WORLDREPORT_Title: Text 44 Bold MiddleLeft #F1ECE0 at TL (40, -28), 1000 x 56; WorldReportUI writes
                // "Day N \u2014 what happened". Single line -> Horizontal Overflow.
                Text title = Label("WORLDREPORT_Title", frame.transform, EmDash, 44, TextAnchor.MiddleLeft, ReportTitleHex, true, true);
                title.horizontalOverflow = HorizontalWrapMode.Overflow;
                Place(title.rectTransform, TopLeft, TopLeft, TopLeft, V2(40f, -28f), V2(1000f, 56f));

                // WORLDREPORT_Body: one multi-line Text 22 UpperLeft #F5F1E6 (Wrap, line spacing 1.1) at TL (40, -100),
                // 1000 x 520 - WorldReportUI fills it from TickReportFormat.Build (the landed UI collapses the sec. 22.2
                // rows into this block; empty in the prefab).
                Text body = Label("WORLDREPORT_Body", frame.transform, "", 22, TextAnchor.UpperLeft, ReportBodyHex, false, true);
                body.horizontalOverflow = HorizontalWrapMode.Wrap;
                body.lineSpacing = 1.1f;
                Place(body.rectTransform, TopLeft, TopLeft, TopLeft, V2(40f, -100f), V2(1000f, 520f));

                // WORLDREPORT_Continue: amber pill (Button + Image #FFD27A alpha 1, ui_pill, Raycast Target ON), bottom
                // centre (0, 30), 300 x 56 -> label "Continue" (Text 28 Bold #0F0D0C, no shadow).
                Clickable("WORLDREPORT_Continue", frame.transform, TextAmberHex, 1f, KitPill);
                Image cont = nodes["WORLDREPORT_Continue"].Image;
                Place(cont.rectTransform, BottomCentre, BottomCentre, BottomCentre, V2(0f, 30f), V2(300f, 56f));
                Text contText = Label("WORLDREPORT_Continue_Text", cont.transform, "Continue", 28, TextAnchor.MiddleCenter, KeycapTextHex, true, false);
                Stretch(contText.rectTransform, 0f, 0f, 0f, 0f);

                // WORLDREPORT_Hint: Text 20 MiddleCenter #BEC8D8 "[Enter] Continue" at bottom centre (0, 96), 800 x 28
                // (WorldReportUI.ApplyStaticText keeps it at TickReportFormat.Hint).
                Text hint = Label("WORLDREPORT_Hint", frame.transform, "[Enter] Continue", 20, TextAnchor.MiddleCenter, ReportHintHex, false, true);
                Place(hint.rectTransform, BottomCentre, BottomCentre, BottomCentre, V2(0f, 96f), V2(800f, 28f));
            }

            // ------------------------------------------------------------------ T-051 story tracker (hud-spec.md sec. 17.2-17.3)
            void BuildStory(RectTransform root)
            {
                // HUD_Story: rounded card 12 px below HUD_RespectHeat (-100 - 52 - 12 = -164), top-left (24, -164),
                // 360 x 204, ui_round_16, #14110F alpha 0.92, Raycast Target off; active in the prefab, StoryTrackerUI
                // hides it in Start. First child HUD_Story_Bar = 4 x 176 amber accent bar at (8, -14). Sibling right
                // after HUD_RespectHeat (BuildStory is called between BuildHud and BuildMinigameHud).
                Image panel = KitPanel("HUD_Story", root, StoryPanelHex, StoryPanelAlpha, KitRound16);
                Place(panel.rectTransform, TopLeft, TopLeft, TopLeft, V2(24f, -164f), V2(360f, 204f));
                Image bar = Panel("HUD_Story_Bar", panel.transform, KitAmberHex, 1f);
                Place(bar.rectTransform, TopLeft, TopLeft, TopLeft, V2(8f, -14f), V2(4f, 176f));

                // Row 1: chapter (muted, left) + optional step-change flash (amber, right), single line (Overflow).
                Text chapter = Label("HUD_Story_Chapter", panel.transform, "", 15, TextAnchor.MiddleLeft, KitMutedHex, true, true);
                chapter.horizontalOverflow = HorizontalWrapMode.Overflow;
                Place(chapter.rectTransform, TopLeft, TopLeft, TopLeft, V2(18f, -10f), V2(186f, 20f));

                Text flash = Label("HUD_Story_Flash", panel.transform, "", 15, TextAnchor.MiddleRight, StoryAmberHex, true, true);
                flash.horizontalOverflow = HorizontalWrapMode.Overflow;
                Place(flash.rectTransform, TopRight, TopRight, TopRight, V2(-14f, -10f), V2(150f, 20f));

                // Title (2 wrapped lines at 20 px, cream), detail (3 at 15 px, cream), autonomy line (2 at 15 px, amber):
                // Wrap + Overflow so nothing clips silently; heights per sec. 17.3 (do not reduce).
                Text title = Label("HUD_Story_Title", panel.transform, "", 20, TextAnchor.UpperLeft, StoryCreamHex, true, true);
                Place(title.rectTransform, TopLeft, TopLeft, TopLeft, V2(18f, -32f), V2(326f, 44f));

                Text detail = Label("HUD_Story_Detail", panel.transform, "", 15, TextAnchor.UpperLeft, StoryCreamHex, false, true);
                Place(detail.rectTransform, TopLeft, TopLeft, TopLeft, V2(18f, -78f), V2(326f, 56f));

                Text autonomy = Label("HUD_Story_Autonomy", panel.transform, "", 15, TextAnchor.UpperLeft, StoryAmberHex, false, true);
                Place(autonomy.rectTransform, TopLeft, TopLeft, TopLeft, V2(18f, -136f), V2(326f, 38f));

                // Optional step counter (bottom row, muted).
                Text counter = Label("HUD_Story_Counter", panel.transform, "", 15, TextAnchor.MiddleLeft, StoryMutedHex, false, true);
                Place(counter.rectTransform, TopLeft, TopLeft, TopLeft, V2(18f, -176f), V2(326f, 18f));
            }

            // ------------------------------------------------------------------ L2-09 crew toast (hud-spec.md sec. 20.3)
            void BuildToast(RectTransform root)
            {
                // HUD_Toast: top-centre pill (x 510..1410), 12 px below the 144 px top pill row (HUD_DayClock / HUD_Cycle)
                // at y -164 (aligned with HUD_Story's top edge; clear of the left stack x <= 384 and of HUD_PhaseChip at
                // x 1776..1896), sibling right after HUD_Story -> before DIALOGUE / PHONE / ... / TITLE_Panel (LAST).
                // Active in the prefab; HudToastUI hides it in OnEnable / Start. #0F0D0C alpha 0.86, ui_pill, raycast off.
                Image toast = KitPanel("HUD_Toast", root, ToastHex, ToastAlpha, KitPill);
                Place(toast.rectTransform, TopCentre(), TopCentre(), TopCentre(), V2(0f, -164f), V2(900f, 48f));
                // Text 22 Bold, MiddleCenter, Wrap (horizontal Wrap + vertical Overflow from Label), Shadow (0, -2), #F1ECE0.
                Text toastText = Label("HUD_Toast_Text", toast.transform, "", 22, TextAnchor.MiddleCenter, ToastCreamHex, true, true);
                Stretch(toastText.rectTransform, 12f, 12f, 4f, 4f);
            }

            // ------------------------------------------------------------------ T-013 minigame HUD (hud-spec.md sec. 8.2-8.3)
            void BuildMinigameHud(RectTransform root)
            {
                // MG_Panel: full-canvas stretch container, no graphic. Stays active in the prefab; the controller hides it.
                RectTransform panel = RectNode("MG_Panel", root);
                Stretch(panel, 0f, 0f, 0f, 0f);

                // ---- MG_Meter: centred at 72 % screen height (centre y 778 / 1080), 1190 x 86 (62 % of 1920) ----
                RectTransform meter = RectNode("MG_Meter", panel);
                Place(meter, Centre, Centre, Centre, V2(0f, 238f), V2(1190f, 86f));

                Text meterLabel = Label("MG_Meter_Label", meter, "SWEET SPOT", 26, TextAnchor.MiddleCenter, MeterLabelHex, true, true);
                Place(meterLabel.rectTransform, TopCentre(), TopCentre(), TopCentre(), V2(0f, 0f), V2(420f, 34f));

                Image meterBack = KitPanel("MG_Meter_Back", meter, PanelHex, MeterBackAlpha, KitRound8);
                RectTransform backRt = meterBack.rectTransform;
                Place(backRt, V2(0f, 0f), V2(1f, 0f), V2(0.5f, 0f), V2(0f, 0f), V2(0f, 44f));
                Outline border = meterBack.gameObject.AddComponent<Outline>();
                border.effectColor = Col(MeterBorderHex, 1f);
                border.effectDistance = new Vector2(2f, -2f);

                // Bands are children of MG_Meter_Back so the controller's fractional x-anchors span the bar itself.
                // Placeholder edges = defaults 0.12 / 0.35 -> 0.15 / 0.38 / 0.62 / 0.85; rewritten at runtime.
                Image bandMissL = Panel("MG_Meter_Band_MissL", backRt, BandMissHex, 1f);
                Band(bandMissL.rectTransform, 0f, 0.15f);
                Image bandGoodL = Panel("MG_Meter_Band_GoodL", backRt, BandGoodHex, 1f);
                Band(bandGoodL.rectTransform, 0.15f, 0.38f);
                Image bandPerfect = Panel("MG_Meter_Band_Perfect", backRt, BandPerfectHex, 1f);
                Band(bandPerfect.rectTransform, 0.38f, 0.62f);
                Image bandGoodR = Panel("MG_Meter_Band_GoodR", backRt, BandGoodHex, 1f);
                Band(bandGoodR.rectTransform, 0.62f, 0.85f);
                Image bandMissR = Panel("MG_Meter_Band_MissR", backRt, BandMissHex, 1f);
                Band(bandMissR.rectTransform, 0.85f, 1f);

                // Needle last so it draws above the bands: 10 x 38 dark outline + 4 x 34 cream core.
                Image needle = Panel("MG_Meter_Needle", backRt, NeedleOutlineHex, 1f);
                Place(needle.rectTransform, Centre, Centre, Centre, V2(0f, 0f), V2(10f, 38f));
                Image needleCore = Panel("MG_Meter_Needle_Core", needle.transform, NeedleCoreHex, 1f);
                Place(needleCore.rectTransform, Centre, Centre, Centre, V2(0f, 0f), V2(4f, 34f));

                // ---- MG_Stamp: result text at 62 % screen height, empty until the controller writes it ----
                Text stamp = Label("MG_Stamp", panel, "", 48, TextAnchor.MiddleCenter, StampInitialHex, true, true);
                Place(stamp.rectTransform, Centre, Centre, Centre, V2(0f, 120f), V2(720f, 80f));

                // ---- MG_Prompt_Badge: keycap + label, bottom centre at y 184 ----
                // 420 x 64 wide (was 340): the label now reads MinigameHudFormat.PromptLabelPour ("HOLD TO POUR",
                // ~260 px in Arial Bold 34) / PromptLabelShake ("TAP TO SHAKE"), so the label box is 326 px
                // (x 80..406, 14 px right margin). Geometry constants live in MinigameHudFormat.
                Image badge = KitPanel("MG_Prompt_Badge", panel, PanelHex, PanelAlpha, KitRound8);
                Place(badge.rectTransform, BottomCentre, BottomCentre, BottomCentre, V2(0f, 184f), V2(Underlord.UI.MinigameHudFormat.PromptBadgeWidth, Underlord.UI.MinigameHudFormat.PromptBadgeHeight));
                Image key = KitPanel("MG_Prompt_Key", badge.transform, KeycapHex, 1f, KitRound8);
                Place(key.rectTransform, LeftMid, LeftMid, LeftMid, V2(14f, 0f), V2(52f, 52f));
                Text keyText = Label("MG_Prompt_Key_Text", key.transform, Underlord.UI.MinigameHudFormat.PromptKeyPour, 34, TextAnchor.MiddleCenter, KeycapTextHex, true, false); // no shadow on the keycap glyph
                Stretch(keyText.rectTransform, 0f, 0f, 0f, 0f);
                Text promptLabel = Label("MG_Prompt_Label", badge.transform, Underlord.UI.MinigameHudFormat.PromptLabelPour, Underlord.UI.MinigameHudFormat.PromptLabelFontSize, TextAnchor.MiddleLeft, TextNeutralHex, true, true);
                Place(promptLabel.rectTransform, LeftMid, LeftMid, LeftMid, V2(80f, 0f), V2(Underlord.UI.MinigameHudFormat.PromptLabelWidth, Underlord.UI.MinigameHudFormat.PromptLabelHeight));

                // ---- MG_Pips: 3 ingredient pips (lit = IngredientsPoured), bottom centre at y 262 ----
                Image pips = KitPanel("MG_Pips", panel, PanelHex, PanelAlpha, KitRound8);
                Place(pips.rectTransform, BottomCentre, BottomCentre, BottomCentre, V2(0f, 262f), V2(224f, 40f));
                float[] pipX = { 16f, 88f, 160f };
                for (int i = 0; i < 3; i++)
                {
                    Image pip = KitPanel("MG_Pip_" + (i + 1), pips.transform, PipEmptyHex, 1f, KitRound8);
                    Place(pip.rectTransform, V2(0f, 0f), V2(0f, 0f), V2(0f, 0f), V2(pipX[i], 8f), V2(48f, 24f));
                }

                // ---- MG_Fill: optional fill readout, bottom centre at y 312 ----
                Text fill = Label("MG_Fill", panel, "", 24, TextAnchor.MiddleCenter, TextNeutralHex, false, true);
                Place(fill.rectTransform, BottomCentre, BottomCentre, BottomCentre, V2(0f, 312f), V2(240f, 32f));
            }

            static Vector2 TopCentre() { return new Vector2(0.5f, 1f); }

            // ------------------------------------------------------------------ T-026 dialogue box (hud-spec.md sec. 9.2-9.3)
            void BuildDialogue(RectTransform root)
            {
                // DIALOGUE_Panel: full-screen dimmer (raycast off); active in the prefab, DialogueUI hides it in Start.
                Image dimmer = Panel("DIALOGUE_Panel", root, OverlayDimmerHex, OverlayDimmerAlpha);
                Stretch(dimmer.rectTransform, 0f, 0f, 0f, 0f);

                Image box = KitPanel("DIALOGUE_Box", dimmer.transform, PanelHex, DialogueBoxAlpha, KitRound16);
                Place(box.rectTransform, BottomCentre, BottomCentre, BottomCentre, V2(0f, 64f), V2(1500f, 600f));
                AddKitOutline(box, "DIALOGUE_Box_Outline");

                Text speaker = Label("DIALOGUE_Speaker", box.transform, "", 32, TextAnchor.MiddleLeft, TextAmberHex, true, true);
                Place(speaker.rectTransform, TopLeft, TopLeft, TopLeft, V2(36f, -24f), V2(600f, 44f));

                Text error = Label("DIALOGUE_Error", box.transform, "", 24, TextAnchor.MiddleRight, DialogueErrorHex, true, true);
                Place(error.rectTransform, TopRight, TopRight, TopRight, V2(-36f, -24f), V2(720f, 40f));

                Text line = Label("DIALOGUE_Line", box.transform, "", 28, TextAnchor.UpperLeft, TextNeutralHex, false, true);
                Place(line.rectTransform, TopLeft, TopLeft, TopLeft, V2(36f, -76f), V2(1428f, 130f));

                // DIALOGUE_Options: container between the line and the lock hint (offsetMin 36,64 / offsetMax -36,-222).
                RectTransform options = RectNode("DIALOGUE_Options", box.transform);
                Stretch(options, 36f, 36f, 222f, 64f);

                // DIALOGUE_Option_1..4: Button rows, top to bottom at y 0, -80, -160, -240; only Images with Raycast Target ON.
                for (int i = 0; i < 4; i++)
                {
                    string rowName = "DIALOGUE_Option_" + (i + 1);
                    Image row = KitPanel(rowName, options, DialogueOptionHex, DialogueOptionAlpha, KitRound8, true);
                    RectTransform rowRt = row.rectTransform;
                    rowRt.anchorMin = new Vector2(0f, 1f);
                    rowRt.anchorMax = new Vector2(1f, 1f);
                    rowRt.pivot = new Vector2(0.5f, 1f);
                    rowRt.anchoredPosition = new Vector2(0f, -80f * i);
                    rowRt.sizeDelta = new Vector2(0f, 74f);
                    Button button = row.gameObject.AddComponent<Button>();
                    button.transition = Selectable.Transition.None;
                    button.targetGraphic = row; // no persistent onClick listeners - DialogueUI adds its own in OnEnable
                    nodes[rowName].Button = button;

                    Text rowText = Label(rowName + "_Text", row.transform, "", 24, TextAnchor.UpperLeft, TextNeutralHex, false, true);
                    Stretch(rowText.rectTransform, 16f, 16f, 6f, 6f);
                }

                // DIALOGUE_LockHint: bottom strip of the box (anchorMin (0,0), anchorMax (1,0), offsetMin (36,16), offsetMax (-36,48)).
                Text lockHint = Label("DIALOGUE_LockHint", box.transform, "", 20, TextAnchor.MiddleLeft, DialogueHintHex, false, true);
                RectTransform hintRt = lockHint.rectTransform;
                hintRt.anchorMin = new Vector2(0f, 0f);
                hintRt.anchorMax = new Vector2(1f, 0f);
                hintRt.pivot = new Vector2(0.5f, 0f);
                hintRt.offsetMin = new Vector2(36f, 16f);
                hintRt.offsetMax = new Vector2(-36f, 48f);
            }

            // ------------------------------------------------------------------ T-026 burner phone (hud-spec.md sec. 10.2-10.3)
            void BuildPhone(RectTransform root)
            {
                // PHONE_Panel: centred 760 x 940, panel-2 #1C1815 alpha 0.94, ui_round_16 + first-child outline image
                // PHONE_Panel_Outline + PHONE_Accent (thin amber top line 712 x 4 at TopCentre (0, 0), ui_round_8);
                // active in the prefab, PhoneController hides it in Start.
                Image panel = KitPanel("PHONE_Panel", root, KitPanel2Hex, 0.94f, KitRound16);
                Place(panel.rectTransform, Centre, Centre, Centre, V2(0f, 0f), V2(760f, 940f));
                AddKitOutline(panel, "PHONE_Panel_Outline");
                Image accent = KitPanel("PHONE_Accent", panel.transform, KitAmberHex, 1f, KitRound8);
                Place(accent.rectTransform, TopCentre(), TopCentre(), TopCentre(), V2(0f, 0f), V2(712f, 4f));

                Text header = Label("PHONE_Header", panel.transform, EmDash, 30, TextAnchor.MiddleCenter, TextAmberHex, true, true);
                Place(header.rectTransform, TopCentre(), TopCentre(), TopCentre(), V2(0f, -24f), V2(712f, 48f));
                Text cash = Label("PHONE_Cash", panel.transform, EmDash, 28, TextAnchor.MiddleCenter, TextNeutralHex, false, true);
                Place(cash.rectTransform, TopCentre(), TopCentre(), TopCentre(), V2(0f, -84f), V2(712f, 44f));
                Text stats = Label("PHONE_Stats", panel.transform, EmDash, 24, TextAnchor.MiddleCenter, TextNeutralHex, false, true);
                Place(stats.rectTransform, TopCentre(), TopCentre(), TopCentre(), V2(0f, -134f), V2(712f, 36f));
                Text tribute = Label("PHONE_Tribute", panel.transform, EmDash, 26, TextAnchor.MiddleCenter, PhoneTributeHex, true, true);
                Place(tribute.rectTransform, TopCentre(), TopCentre(), TopCentre(), V2(0f, -184f), V2(712f, 40f));
                Text xp = Label("PHONE_Xp", panel.transform, EmDash, 24, TextAnchor.MiddleCenter, TextNeutralHex, false, true);
                Place(xp.rectTransform, TopCentre(), TopCentre(), TopCentre(), V2(0f, -232f), V2(712f, 36f));
                // PHONE_Stock (T-038, hud-spec.md sec. 10.3 / 10.4): carried ingredients line between XP and the feed.
                Text stock = Label("PHONE_Stock", panel.transform, EmDash, 20, TextAnchor.MiddleCenter, TextNeutralHex, false, true);
                Place(stock.rectTransform, TopCentre(), TopCentre(), TopCentre(), V2(0f, -276f), V2(712f, 40f));

                // PHONE_Feed: feed well (offsetMin 24,64 / offsetMax -24,-332 -> 712 x 544), ui_round_8, #0F0D0C alpha 0.60,
                // with 6 fixed rows (21 pt), newest = row 1.
                Image feed = KitPanel("PHONE_Feed", panel.transform, PhoneFeedHex, PhoneFeedAlpha, KitRound8);
                Stretch(feed.rectTransform, 24f, 24f, 332f, 64f);
                for (int n = 1; n <= 6; n++)
                {
                    Text row = Label("PHONE_Feed_Row_" + n, feed.transform, "", 21, TextAnchor.UpperLeft, TextNeutralHex, false, true);
                    RectTransform rt = row.rectTransform;
                    rt.anchorMin = new Vector2(0f, 1f);
                    rt.anchorMax = new Vector2(1f, 1f);
                    rt.pivot = new Vector2(0.5f, 1f);
                    rt.offsetMin = new Vector2(14f, -(10f + (n - 1) * 88f + 78f));
                    rt.offsetMax = new Vector2(-14f, -(10f + (n - 1) * 88f));
                }

                // ---- L2-09 crew page (hud-spec.md sec. 20.2): shares the 712 x 544 feed well with PHONE_Feed (same
                //      anchors 24,64 / -24,-332), sibling right AFTER PHONE_Feed so it draws over the well. Active in the
                //      prefab; CrewPageUI deactivates it in Awake / OnEnable / Start and only PhoneController (C) or
                //      CrewPageUI.Show() opens it. A legacy Image + Text only; nothing interactive, every Raycast Target off.
                //      All texts start "" - CrewPageUI writes CREW / the rows / the empty line / the hint ("[C] close crew").
                Image crewPage = KitPanel("PHONE_Crew_Page", panel.transform, CrewPageHex, CrewPageAlpha, KitRound8);
                Stretch(crewPage.rectTransform, 24f, 24f, 332f, 64f);

                Text crewTitle = Label("PHONE_Crew_Title", crewPage.transform, "", 28, TextAnchor.MiddleLeft, CrewAmberHex, true, true);
                Place(crewTitle.rectTransform, TopLeft, TopLeft, TopLeft, V2(14f, -8f), V2(400f, 36f));

                for (int n = 1; n <= 4; n++)
                {
                    // Row card: anchorMin (0, 1), anchorMax (1, 1), pivot (0.5, 1), top = 56 + (n-1) * 112, height 104,
                    // 14 px inset left / right -> 684 x 104 at y 56..160, 168..272, 280..384, 392..496 (#14110F alpha 0.92).
                    Image row = KitPanel("PHONE_Crew_Row_" + n, crewPage.transform, CrewRowHex, CrewRowAlpha, KitRound8);
                    RectTransform rowRt = row.rectTransform;
                    rowRt.anchorMin = V2(0f, 1f);
                    rowRt.anchorMax = V2(1f, 1f);
                    rowRt.pivot = V2(0.5f, 1f);
                    float rowTop = 56f + (n - 1) * 112f;
                    rowRt.offsetMin = V2(14f, -(rowTop + 104f));
                    rowRt.offsetMax = V2(-14f, -rowTop);

                    string p = "PHONE_Crew_Row_" + n + "_";
                    Text rowName = Label(p + "Name", row.transform, "", 24, TextAnchor.MiddleLeft, CrewCreamHex, true, true);
                    Place(rowName.rectTransform, TopLeft, TopLeft, TopLeft, V2(12f, -8f), V2(330f, 30f));
                    // Loyalty text: band colour is written by CrewPageUI at runtime; the prefab placeholder is the Steady cream.
                    Text loyalty = Label(p + "Loyalty", row.transform, "", 20, TextAnchor.MiddleRight, CrewCreamHex, false, true);
                    Place(loyalty.rectTransform, TopRight, TopRight, TopRight, V2(-12f, -8f), V2(280f, 30f));
                    Image barBack = KitPanel(p + "BarBack", row.transform, CrewBarBackHex, CrewBarBackAlpha, KitRound8);
                    Place(barBack.rectTransform, TopLeft, TopLeft, TopLeft, V2(12f, -46f), V2(320f, 10f));
                    // BarFill: child of BarBack, anchored inside it (anchorMin (0, 0), anchorMax (fraction, 1), offsets 0).
                    // CrewPageUI writes anchorMax.x = loyalty / 100 and tints the Image by band; placeholder = full stretch,
                    // Steady cream.
                    Image barFill = Panel(p + "BarFill", barBack.transform, CrewCreamHex, 1f);
                    barFill.rectTransform.anchorMin = V2(0f, 0f);
                    barFill.rectTransform.anchorMax = V2(1f, 1f);
                    barFill.rectTransform.offsetMin = Vector2.zero;
                    barFill.rectTransform.offsetMax = Vector2.zero;
                    Text wage = Label(p + "Wage", row.transform, "", 20, TextAnchor.MiddleLeft, CrewMutedHex, false, true);
                    Place(wage.rectTransform, TopLeft, TopLeft, TopLeft, V2(12f, -68f), V2(250f, 26f));
                    // Warning line: red #FF9A8C; CrewPageUI hides the GameObject while the line is empty.
                    Text warning = Label(p + "Warning", row.transform, "", 20, TextAnchor.MiddleRight, CrewWarnHex, false, true);
                    Place(warning.rectTransform, TopRight, TopRight, TopRight, V2(-12f, -68f), V2(360f, 26f));
                }

                // PHONE_Crew_Empty: anchors (0, 1)-(1, 1), pivot (0.5, 1), offsetMin (46, -140), offsetMax (-46, -56) -> 620 x 84.
                Text crewEmpty = Label("PHONE_Crew_Empty", crewPage.transform, "", 22, TextAnchor.MiddleCenter, CrewMutedHex, false, true);
                RectTransform emptyRt = crewEmpty.rectTransform;
                emptyRt.anchorMin = V2(0f, 1f);
                emptyRt.anchorMax = V2(1f, 1f);
                emptyRt.pivot = V2(0.5f, 1f);
                emptyRt.offsetMin = V2(46f, -140f);
                emptyRt.offsetMax = V2(-46f, -56f);
                // PHONE_Crew_Hint: anchors (0, 0)-(1, 0), pivot (0.5, 0), offsetMin (14, 8), offsetMax (-14, 32) -> 684 x 24.
                Text crewHint = Label("PHONE_Crew_Hint", crewPage.transform, "", 20, TextAnchor.MiddleLeft, CrewMutedHex, false, true);
                RectTransform hintRt = crewHint.rectTransform;
                hintRt.anchorMin = V2(0f, 0f);
                hintRt.anchorMax = V2(1f, 0f);
                hintRt.pivot = V2(0.5f, 0f);
                hintRt.offsetMin = V2(14f, 8f);
                hintRt.offsetMax = V2(-14f, 32f);

                // Placeholder only: PhoneController.ApplyHint writes "[Tab] close" (+ " · [C] Crew" / " · [C] Feed" with a crew page).
                Text hint = Label("PHONE_Hint", panel.transform, "[Tab] close", 18, TextAnchor.MiddleCenter, PhoneHintHex, false, true);
                Place(hint.rectTransform, BottomCentre, BottomCentre, BottomCentre, V2(0f, 20f), V2(712f, 30f));
            }

            // ------------------------------------------------------------------ T-031 world map (hud-spec.md sec. 12.2-12.3)
            void BuildMap(RectTransform root)
            {
                // MAP_Panel: full-screen dimmer alpha 0.45 (raycast off); active in the prefab, WorldMapController hides it in Start.
                Image dimmer = Panel("MAP_Panel", root, OverlayDimmerHex, MapDimmerAlpha);
                Stretch(dimmer.rectTransform, 0f, 0f, 0f, 0f);

                Image frame = KitPanel("MAP_Frame", dimmer.transform, PanelHex, MapFrameAlpha, KitRound16);
                Place(frame.rectTransform, Centre, Centre, Centre, V2(0f, 0f), V2(1500f, 940f));
                AddKitOutline(frame, "MAP_Frame_Outline");

                Text title = Label("MAP_Title", frame.transform, "Map", 36, TextAnchor.MiddleLeft, TextAmberHex, true, true);
                Place(title.rectTransform, TopLeft, TopLeft, TopLeft, V2(40f, -24f), V2(400f, 48f));

                Text error = Label("MAP_Error", frame.transform, "", 24, TextAnchor.MiddleRight, DialogueErrorHex, true, true);
                Place(error.rectTransform, TopRight, TopRight, TopRight, V2(-40f, -26f), V2(900f, 44f));

                // MAP_Nodes: map area, offsetMin (40, 64) / offsetMax (-40, -96) -> 1420 x 780. Nodes are placed
                // relative to its centre; WorldMapController overwrites each MAP_Node_i.anchoredPosition from
                // CityData.mapPosition every refresh (placeholder position (0, 0) here).
                RectTransform nodesRt = RectNode("MAP_Nodes", frame.transform);
                Stretch(nodesRt, 40f, 40f, 96f, 64f);

                for (int i = 1; i <= 8; i++)
                {
                    string n = "MAP_Node_" + i;
                    Image card = KitPanel(n, nodesRt, MapNodeHex, MapNodeAlpha, KitRound8, true); // Raycast Target ON: node Button
                    Place(card.rectTransform, Centre, Centre, Centre, V2(0f, 0f), V2(220f, 88f));
                    Button b = card.gameObject.AddComponent<Button>();
                    b.transition = Selectable.Transition.None;
                    b.targetGraphic = card; // no persistent onClick listeners - WorldMapController adds its own in OnEnable
                    nodes[n].Button = b;

                    Text name = Label(n + "_Name", card.transform, "", 24, TextAnchor.MiddleLeft, TextNeutralHex, true, true);
                    Place(name.rectTransform, TopLeft, TopLeft, TopLeft, V2(12f, -6f), V2(196f, 30f));
                    Text detail = Label(n + "_Detail", card.transform, "", 18, TextAnchor.MiddleLeft, DialogueHintHex, false, true);
                    Place(detail.rectTransform, TopLeft, TopLeft, TopLeft, V2(12f, -36f), V2(196f, 20f));
                    Text state = Label(n + "_State", card.transform, "", 22, TextAnchor.MiddleLeft, LockedStateHex, true, true);
                    Place(state.rectTransform, BottomLeft, BottomLeft, BottomLeft, V2(12f, 6f), V2(196f, 26f));
                }

                // MAP_Hint: bottom strip (anchorMin (0,0), anchorMax (1,0), offsetMin (40,16), offsetMax (-40,44)).
                Text hint = Label("MAP_Hint", frame.transform, "", 20, TextAnchor.MiddleLeft, DialogueHintHex, false, true);
                RectTransform hintRt = hint.rectTransform;
                hintRt.anchorMin = new Vector2(0f, 0f);
                hintRt.anchorMax = new Vector2(1f, 0f);
                hintRt.pivot = new Vector2(0.5f, 0f);
                hintRt.offsetMin = new Vector2(40f, 16f);
                hintRt.offsetMax = new Vector2(-40f, 44f);
            }

            // ------------------------------------------------------------------ T-031 away digest (hud-spec.md sec. 13.2-13.3)
            void BuildAway(RectTransform root)
            {
                // AWAY_Panel: full-screen dimmer alpha 0.55 (raycast off); active in the prefab, AwayDigestUI hides it in Start.
                Image dimmer = Panel("AWAY_Panel", root, OverlayDimmerHex, AwayDimmerAlpha);
                Stretch(dimmer.rectTransform, 0f, 0f, 0f, 0f);

                Image frame = KitPanel("AWAY_Frame", dimmer.transform, PanelHex, AwayFrameAlpha, KitRound16);
                Place(frame.rectTransform, Centre, Centre, Centre, V2(0f, 0f), V2(980f, 820f));
                AddKitOutline(frame, "AWAY_Frame_Outline");

                Text title = Label("AWAY_Title", frame.transform, "While you were away\u2026", 36, TextAnchor.MiddleCenter, TextAmberHex, true, true);
                Place(title.rectTransform, TopCentre(), TopCentre(), TopCentre(), V2(0f, -28f), V2(900f, 52f));

                Text ticks = Label("AWAY_Ticks", frame.transform, EmDash, 26, TextAnchor.MiddleCenter, TextNeutralHex, false, true);
                Place(ticks.rectTransform, TopCentre(), TopCentre(), TopCentre(), V2(0f, -86f), V2(900f, 36f));

                // AWAY_Feed: feed well (offsetMin 40,116 / offsetMax -40,-140 -> 900 x 564) with 8 fixed rows, newest = row 1.
                Image feed = KitPanel("AWAY_Feed", frame.transform, PhoneFeedHex, PhoneFeedAlpha, KitRound8);
                Stretch(feed.rectTransform, 40f, 40f, 140f, 116f);
                for (int n = 1; n <= 8; n++)
                {
                    Text row = Label("AWAY_Row_" + n, feed.transform, "", 22, TextAnchor.UpperLeft, TextNeutralHex, false, true);
                    RectTransform rt = row.rectTransform;
                    rt.anchorMin = new Vector2(0f, 1f);
                    rt.anchorMax = new Vector2(1f, 1f);
                    rt.pivot = new Vector2(0.5f, 1f);
                    rt.offsetMin = new Vector2(16f, -(10f + (n - 1) * 66f + 56f));
                    rt.offsetMax = new Vector2(-16f, -(10f + (n - 1) * 66f));
                }

                // AWAY_Continue: amber pill (Button + Image #FFD27A, ui_pill, Raycast Target ON), bottom centre (0, 52), 320 x 56.
                Clickable("AWAY_Continue", frame.transform, TextAmberHex, 1f, KitPill);
                Image cont = nodes["AWAY_Continue"].Image;
                Place(cont.rectTransform, BottomCentre, BottomCentre, BottomCentre, V2(0f, 52f), V2(320f, 56f));
                Text contText = Label("AWAY_Continue_Text", cont.transform, "Continue", 26, TextAnchor.MiddleCenter, KeycapTextHex, true, false); // no shadow
                Stretch(contText.rectTransform, 0f, 0f, 0f, 0f);

                Text hint = Label("AWAY_Hint", frame.transform, "[Enter] Continue", 20, TextAnchor.MiddleCenter, DialogueHintHex, false, true);
                Place(hint.rectTransform, BottomCentre, BottomCentre, BottomCentre, V2(0f, 20f), V2(600f, 28f));
            }

            // ------------------------------------------------------------------ L5-L7 War Room (hud-spec.md sec. 21.0-21.7; Rocco's WarRoomUI.cs, 74 serialized fields)
            // One frame (WAR_Frame inside the WAR_Panel dimmer) with the title / error / hint / close row, the six
            // WAR_Tab_1..6 tab buttons and six tab pages (WAR_Tab_Lieutenants, _Civic, _Convoys, _Market, _Fronts,
            // _Quests), 1420 x 766 at (40, -122) each, laid out in the frame's top-left coordinates. The frame is 1500 x
            // 940 (hud-spec sec. 21.0) and hidden at runtime by WarRoomUI.Awake / OnEnable (panelRoot) - left active in
            // the prefab like AWAY_Panel / WORLDREPORT_Panel. Every dynamic Text starts "" (WarRoomUI writes the copy
            // from WarRoomFormat on Show / tab / state changes); the static captions (title, tab labels, hint) carry the
            // WarRoomFormat defaults so the prefab reads correctly in the editor. Row roots stay active in the prefab:
            // Show() -> Refresh() hides the unused rows. Raycast Target is ON only on the dimmer, the frame, the buttons
            // (WAR_Tab_1..6, WAR_Close, WAR_Lt/Civic/Market/Quest pager + claim, WAR_Convoy_Dispatch_Confirm + the 8
            // steppers, WAR_Civic/Row_n and WAR_Lt_Row_n row buttons) and the CRISIS_Choice_* buttons.
            //   +- WAR_Panel                 Image dimmer #000000 a0.45, Raycast Target ON, 1920 x 1080 stretch
            //      +- WAR_Frame              Image #14110F a0.92 (+Outline), 1500 x 940 centred, Raycast Target ON
            //         +- WAR_Title ("War Room"), WAR_Error (top-right, red, ""), WAR_Close (Button -> WAR_Close_Label), WAR_Hint
            //         +- WAR_Tab_1..6        Button + Image #1C1815 a0.90 -> WAR_Tab_N_Label (Text 20 Bold)
            //         +- WAR_Tab_Lieutenants RectTransform 1420 x 766
            //            +- WAR_Lt_Count, WAR_Lt_Alert, WAR_Lt_Empty, WAR_Lt_Action (Text), WAR_Lt_Prev / WAR_Lt_Next (Button)
            //            +- WAR_Lt_Row_1..8   Image card 1420 x 78 + Button -> _Name, _City, _Stats, _Wage, _State (Text)
            //         +- WAR_Tab_Civic       +- WAR_Civic_City, WAR_Civic_Empty, WAR_Civic_Action, WAR_Civic_Prev / _Next
            //            +- WAR_Civic_Row_1..4 Image card 1420 x 150 + Button -> _Name, _Favor, _BarBack -> _Fill,
            //                                 _Role, _Benefit, _Action (Text / Image)
            //         +- WAR_Tab_Convoys     +- WAR_Convoy_Summary, WAR_Convoy_Empty
            //            +- WAR_Convoy_Row_1..6 Image card 1420 x 58 -> WAR_Convoy_Row_N_Text
            //            +- WAR_Convoy_Dispatch Image panel 1420 x 196 -> _Text (5 lines), _Summary, _Confirm (Button),
            //                                    WAR_Convoy_From/To/Product_Prev/Next + Units_Minus/Plus (8 Buttons)
            //            +- WAR_Convoy_Weigh  Image panel 1420 x 196 (on top) -> _Title, _Text, _Option_1..3 (Text)
            //         +- WAR_Tab_Market      +- WAR_Market_City, _Empty, _Prev / _Next, WAR_Market_Row_1..8 (Image -> _Text)
            //         +- WAR_Tab_Fronts      +- WAR_Fronts_Count, _Empty, WAR_Front_Row_1..10 (Image -> _Text, _Detail)
            //         +- WAR_Tab_Quests      +- WAR_Quests_Tab, _Empty, WAR_Quest_Prev / _Next, WAR_Quest_Claim (Button),
            //                                    WAR_Quest_Row_1..4 (Image -> _Text, _Detail)
            void BuildWarRoom(RectTransform root)
            {
                // WAR_Panel: full-screen dimmer (Raycast Target ON: the frame is non-modal but clicks never reach the HUD
                // below). panelRoot -> WAR_Panel; WarRoomUI toggles its active state.
                Image panel = Panel("WAR_Panel", root, OverlayDimmerHex, OverlayDimmerAlpha, true);
                Stretch(panel.rectTransform, 0f, 0f, 0f, 0f);

                // WAR_Frame: 1500 x 940 centred, #14110F a0.92, ui_round_16 + first-child outline image WAR_Frame_Outline
                // (ui_outline_16, #B3A08A a0.5) - same construction as AWAY / RUNOUTCOME.
                Image frame = KitPanel("WAR_Frame", panel.transform, PanelHex, WarFrameAlpha, KitRound16, true);
                Place(frame.rectTransform, Centre, Centre, Centre, V2(0f, 0f), V2(1500f, 940f));
                AddKitOutline(frame, "WAR_Frame_Outline");

                // Title / error / close / hint.
                Text title = Label("WAR_Title", frame.transform, "War Room", 34, TextAnchor.MiddleLeft, WarAmberHex, true, true);
                Place(title.rectTransform, TopLeft, TopLeft, TopLeft, V2(28f, -16f), V2(560f, 44f));

                Text error = Label("WAR_Error", frame.transform, "", 22, TextAnchor.MiddleRight, WarRedHex, true, true);
                Place(error.rectTransform, TopLeft, TopLeft, TopLeft, V2(712f, -22f), V2(760f, 36f));

                WarButton("WAR_Close", frame.transform, WarButtonDarkHex, WarButtonDarkAlpha, 1356f, -58f, 120f, 32f, "Close", 20, WarCreamHex);

                // The hint placeholder is the v1 WarRoomFormat.Hint; with 11 tabs wired WarRoomUI.ApplyStaticText switches it to
                // SyndicateFormat.ExtendedHint (108 chars) - the box is 1300 wide with overflow so neither wraps.
                Text hint = Label("WAR_Hint", frame.transform, "[1-6] tab \u00B7 [Up/Down] row \u00B7 [A/D] act \u00B7 [Enter] confirm \u00B7 [Esc] close", 20, TextAnchor.MiddleCenter, WarMutedHex, false, true);
                hint.horizontalOverflow = HorizontalWrapMode.Overflow;
                Place(hint.rectTransform, BottomCentre, BottomCentre, BottomCentre, V2(0f, 12f), V2(1300f, 28f));

                // Tab strip (hud-spec sec. 23.0): WAR_Tab_1..11 (Button + Image, Raycast Target ON) -> WAR_Tab_N_Label, 112 x 42 at
                // x = 28 + (n-1)*118 (28..1320, clear of WAR_Close at 1356). Labels = the six WarRoomFormat.TabLabels + the five
                // SyndicateFormat.TabLabels placeholders ("7 Nemesis", "8 Shells", "9 Case File", "0 Stories", "M Mods");
                // WarRoomUI.ApplyStaticText rewrites them ("> " prefix + amber on the active tab, button locked).
                string[] tabLabels = { "1 Lieutenants", "2 Civic", "3 Convoys", "4 Market", "5 Fronts", "6 Quests", "7 Nemesis", "8 Shells", "9 Case File", "0 Stories", "M Mods" };
                for (int i = 0; i < 11; i++)
                {
                    float x = 28f + i * 118f;
                    WarButton("WAR_Tab_" + (i + 1), frame.transform, WarCardHex, WarCardAlpha, x, -70f, 112f, 42f, tabLabels[i], 18, WarCreamHex);
                    nodes["WAR_Tab_" + (i + 1) + "_Label"].Text.horizontalOverflow = HorizontalWrapMode.Overflow;
                }

                // Tab pages: 1420 x 766 at (40, -122); plain RectTransform containers (WarRoomUI toggles one active at a time).
                // 0..5 = L5-L7 (hud-spec sec. 21), 6..10 = L8-L10 (sec. 23: Nemesis, Shells, CaseFile, Stories, Mods).
                string[] pageNames = { "WAR_Tab_Lieutenants", "WAR_Tab_Civic", "WAR_Tab_Convoys", "WAR_Tab_Market", "WAR_Tab_Fronts", "WAR_Tab_Quests",
                    "WAR_Tab_Nemesis", "WAR_Tab_Shells", "WAR_Tab_CaseFile", "WAR_Tab_Stories", "WAR_Tab_Mods" };
                RectTransform[] pages = new RectTransform[11];
                for (int i = 0; i < 11; i++)
                {
                    pages[i] = RectNode(pageNames[i], frame.transform);
                    Place(pages[i], TopLeft, TopLeft, TopLeft, V2(40f, -122f), V2(1420f, 766f));
                }
                BuildWarLieutenants(pages[0]);
                BuildWarCivic(pages[1]);
                BuildWarConvoys(pages[2]);
                BuildWarMarket(pages[3]);
                BuildWarFronts(pages[4]);
                BuildWarQuests(pages[5]);
                BuildWarNemesis(pages[6]);
                BuildWarShells(pages[7]);
                BuildWarCaseFile(pages[8]);
                BuildWarStories(pages[9]);
                BuildWarMods(pages[10]);
            }

            // Shared WAR button: Button + Image (Raycast Target ON, Transition None, Target Graphic = Image) at a top-left
            // position with a centred child label <name>_Label (no shadow: coloured buttons stay crisp).
            void WarButton(string name, Transform parent, string hex, float alpha, float x, float y, float w, float h, string label, int fontSize, string labelHex, string spriteName = null)
            {
                Clickable(name, parent, hex, alpha, string.IsNullOrEmpty(spriteName) ? KitRound8 : spriteName);
                Image img = nodes[name].Image;
                Place(img.rectTransform, TopLeft, TopLeft, TopLeft, V2(x, y), V2(w, h));
                Text t = Label(name + "_Label", img.transform, label, fontSize, TextAnchor.MiddleCenter, labelHex, true, false);
                Stretch(t.rectTransform, 0f, 0f, 0f, 0f);
            }

            // Row card with a Button on the card itself (ltRowButtons / civicRowButtons): Image Raycast Target ON, Button
            // with Target Graphic = the card Image, Transition None; the texts inside keep Raycast Target off.
            void WarRowCard(string name, Transform parent, float y, float h)
            {
                // List row card: ui_round_8, #1C1815 alpha 0.5 (WarRowAlpha - subtle on the page).
                Image card = KitPanel(name, parent, WarCardHex, WarRowAlpha, KitRound8, true);
                Place(card.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, y), V2(1420f, h));
                Button b = card.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.targetGraphic = card;
                nodes[name].Button = b;
            }

            // Pager pair: <prefix>_Prev / <prefix>_Next at the top-right of a page header row (1124 / 1276, 144 x 32).
            void WarPager(string prefix, Transform page)
            {
                WarButton(prefix + "_Prev", page, WarButtonDarkHex, WarButtonDarkAlpha, 1124f, 0f, 144f, 32f, "\u25C0 Prev", 20, WarCreamHex);
                WarButton(prefix + "_Next", page, WarButtonDarkHex, WarButtonDarkAlpha, 1276f, 0f, 144f, 32f, "Next \u25B6", 20, WarCreamHex);
            }

            // Page 0: Lieutenants (hud-spec sec. 21.1) - header, alert, empty line, 8 row cards (1420 x 78, pitch 82), action line, pager.
            void BuildWarLieutenants(RectTransform page)
            {
                Text header = Label("WAR_Lt_Count", page, "", 24, TextAnchor.MiddleLeft, WarCreamHex, true, true);
                Place(header.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, 0f), V2(1000f, 34f));
                WarPager("WAR_Lt", page);
                Text alert = Label("WAR_Lt_Alert", page, "", 20, TextAnchor.MiddleLeft, WarRedHex, true, true);
                Place(alert.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -38f), V2(1420f, 28f));
                Text empty = Label("WAR_Lt_Empty", page, "", 24, TextAnchor.MiddleCenter, WarMutedHex, false, true);
                Place(empty.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -320f), V2(1420f, 40f));

                for (int n = 1; n <= 8; n++)
                {
                    string p = "WAR_Lt_Row_" + n;
                    WarRowCard(p, page, -(72f + (n - 1) * 82f), 78f);
                    Transform row = nodes[p].Image.transform;
                    Text name = Label(p + "_Name", row, "", 22, TextAnchor.MiddleLeft, WarCreamHex, true, true);
                    Place(name.rectTransform, TopLeft, TopLeft, TopLeft, V2(14f, -6f), V2(580f, 28f));
                    Text city = Label(p + "_City", row, "", 20, TextAnchor.MiddleLeft, WarMutedHex, false, true);
                    Place(city.rectTransform, TopLeft, TopLeft, TopLeft, V2(14f, -40f), V2(560f, 28f));
                    Text stats = Label(p + "_Stats", row, "", 20, TextAnchor.MiddleLeft, WarMutedHex, false, true);
                    Place(stats.rectTransform, TopLeft, TopLeft, TopLeft, V2(586f, -40f), V2(620f, 28f));
                    Text wage = Label(p + "_Wage", row, "", 20, TextAnchor.MiddleRight, WarAmberHex, false, true);
                    Place(wage.rectTransform, TopLeft, TopLeft, TopLeft, V2(1012f, -6f), V2(200f, 28f));
                    Text state = Label(p + "_State", row, "", 22, TextAnchor.MiddleRight, WarCreamHex, true, true);
                    Place(state.rectTransform, TopLeft, TopLeft, TopLeft, V2(1216f, -6f), V2(190f, 28f));
                }

                Text action = Label("WAR_Lt_Action", page, "", 22, TextAnchor.MiddleLeft, WarCreamHex, false, true);
                Place(action.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -730f), V2(1420f, 30f));
            }

            // Page 1: Civic pillars (hud-spec sec. 21.2) - header, 4 row cards (1420 x 150, pitch 156), empty + action lines, pager.
            void BuildWarCivic(RectTransform page)
            {
                Text header = Label("WAR_Civic_City", page, "", 24, TextAnchor.MiddleLeft, WarCreamHex, true, true);
                Place(header.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, 0f), V2(1000f, 34f));
                WarPager("WAR_Civic", page);

                for (int n = 1; n <= 4; n++)
                {
                    string p = "WAR_Civic_Row_" + n;
                    WarRowCard(p, page, -(44f + (n - 1) * 156f), 150f);
                    Transform row = nodes[p].Image.transform;
                    Text name = Label(p + "_Name", row, "", 22, TextAnchor.MiddleLeft, WarCreamHex, true, true);
                    Place(name.rectTransform, TopLeft, TopLeft, TopLeft, V2(14f, -6f), V2(620f, 30f));
                    Text favor = Label(p + "_Favor", row, "", 22, TextAnchor.MiddleRight, WarCreamHex, true, true);
                    Place(favor.rectTransform, TopLeft, TopLeft, TopLeft, V2(1150f, -6f), V2(256f, 30f));
                    // Favor bar: BarBack (Image) -> Fill (Image child). WarRoomUI.SetFill writes anchorMin (0,0), anchorMax
                    // (fraction, 1), offsets 0 and tints the Fill by pillar tone; placeholder = full stretch, cream.
                    Image barBack = KitPanel(p + "_BarBack", row, WarBarBackHex, 0.90f, KitRound8);
                    Place(barBack.rectTransform, TopLeft, TopLeft, TopLeft, V2(14f, -44f), V2(520f, 12f));
                    Image fill = Panel(p + "_Fill", barBack.transform, WarCreamHex, 1f);
                    fill.rectTransform.anchorMin = V2(0f, 0f);
                    fill.rectTransform.anchorMax = V2(1f, 1f);
                    fill.rectTransform.offsetMin = Vector2.zero;
                    fill.rectTransform.offsetMax = Vector2.zero;
                    Text role = Label(p + "_Role", row, "", 18, TextAnchor.MiddleLeft, WarMutedHex, false, true);
                    Place(role.rectTransform, TopLeft, TopLeft, TopLeft, V2(560f, -38f), V2(620f, 26f));
                    Text benefit = Label(p + "_Benefit", row, "", 18, TextAnchor.MiddleLeft, WarGreenHex, false, true);
                    Place(benefit.rectTransform, TopLeft, TopLeft, TopLeft, V2(14f, -62f), V2(1392f, 26f));
                    Text action = Label(p + "_Action", row, "", 20, TextAnchor.MiddleLeft, WarAmberHex, false, true);
                    Place(action.rectTransform, TopLeft, TopLeft, TopLeft, V2(14f, -112f), V2(1392f, 32f));
                }

                Text empty = Label("WAR_Civic_Empty", page, "", 20, TextAnchor.MiddleCenter, WarMutedHex, false, true);
                Place(empty.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -668f), V2(1420f, 26f));
                Text line = Label("WAR_Civic_Action", page, "", 22, TextAnchor.MiddleLeft, WarAmberHex, false, true);
                Place(line.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -700f), V2(1420f, 30f));
            }

            // Page 2: Convoys (hud-spec sec. 21.3) - header, empty line, 6 rows (1420 x 58, pitch 62), the Dispatch sub-panel
            // (text block + 8 stepper buttons + summary + Confirm) and the Weigh notice panel drawn on top of it.
            void BuildWarConvoys(RectTransform page)
            {
                Text header = Label("WAR_Convoy_Summary", page, "", 24, TextAnchor.MiddleLeft, WarCreamHex, true, true);
                Place(header.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, 0f), V2(1000f, 34f));
                Text empty = Label("WAR_Convoy_Empty", page, "", 22, TextAnchor.MiddleLeft, WarMutedHex, false, true);
                Place(empty.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -38f), V2(1420f, 26f));

                for (int n = 1; n <= 6; n++)
                {
                    string p = "WAR_Convoy_Row_" + n;
                    Image card = KitPanel(p, page, WarCardHex, WarRowAlpha, KitRound8);
                    Place(card.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -(70f + (n - 1) * 62f)), V2(1420f, 58f));
                    Text text = Label(p + "_Text", card.transform, "", 22, TextAnchor.MiddleLeft, WarCreamHex, false, true);
                    Stretch(text.rectTransform, 14f, 14f, 6f, 6f);
                }

                // WAR_Convoy_Dispatch: panel 1420 x 196 at (0, -448). WarRoomUI hides it while fewer than 2 cities are owned.
                Image dispatch = KitPanel("WAR_Convoy_Dispatch", page, WarCardHex, WarCardAlpha, KitRound8);
                Place(dispatch.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -448f), V2(1420f, 196f));
                AddKitOutline(dispatch, "WAR_Convoy_Dispatch_Outline");
                // Text block: From / To / Product / Units / summary (5 lines, 20 pt). Lines 1-4 align with the stepper rows.
                Text block = Label("WAR_Convoy_Dispatch_Text", dispatch.transform, "", 20, TextAnchor.UpperLeft, WarCreamHex, false, true);
                Place(block.rectTransform, TopLeft, TopLeft, TopLeft, V2(16f, -8f), V2(700f, 132f));
                // 8 stepper buttons: 4 rows (From / To / Product / Units) x [prev | next] at x 736 / 786, y -6 / -31 / -56 / -81.
                string[] steppers = { "From_Prev", "From_Next", "To_Prev", "To_Next", "Product_Prev", "Product_Next", "Units_Minus", "Units_Plus" };
                string[] glyphs = { "\u25C0", "\u25B6", "\u25C0", "\u25B6", "\u25C0", "\u25B6", "\u2212", "+" };
                for (int i = 0; i < 8; i++)
                {
                    float x = (i % 2 == 0) ? 736f : 786f;
                    float y = -6f - (i / 2) * 25f;
                    WarButton("WAR_Convoy_" + steppers[i], dispatch.transform, WarButtonDarkHex, WarButtonDarkAlpha, x, y, 44f, 26f, glyphs[i], 18, WarCreamHex);
                }
                Text summary = Label("WAR_Convoy_Dispatch_Summary", dispatch.transform, "", 20, TextAnchor.MiddleLeft, WarAmberHex, false, true);
                Place(summary.rectTransform, TopLeft, TopLeft, TopLeft, V2(16f, -158f), V2(1000f, 30f));
                // Confirm: Button + Image #F5F1E6 (light, Raycast Target ON) -> label "Dispatch" dark.
                WarButton("WAR_Convoy_Dispatch_Confirm", dispatch.transform, TextAmberHex, 1f, 1164f, -150f, 240f, 38f, "Dispatch", 22, KeycapTextHex, KitPill);

                // WAR_Convoy_Weigh: last child of the page (draws over the dispatch panel); shown only on a weigh-station event.
                Image weigh = KitPanel("WAR_Convoy_Weigh", page, PanelHex, ReportFrameAlpha, KitRound8);
                Place(weigh.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -448f), V2(1420f, 196f));
                AddKitOutline(weigh, "WAR_Convoy_Weigh_Outline");
                Text weighTitle = Label("WAR_Convoy_Weigh_Title", weigh.transform, "", 24, TextAnchor.MiddleLeft, WarAmberHex, true, true);
                Place(weighTitle.rectTransform, TopLeft, TopLeft, TopLeft, V2(16f, -10f), V2(1388f, 32f));
                Text weighText = Label("WAR_Convoy_Weigh_Text", weigh.transform, "", 20, TextAnchor.UpperLeft, WarCreamHex, false, true);
                weighText.lineSpacing = 1.1f;
                Place(weighText.rectTransform, TopLeft, TopLeft, TopLeft, V2(16f, -46f), V2(1388f, 54f));
                for (int i = 1; i <= 3; i++)
                {
                    Text option = Label("WAR_Convoy_Weigh_Option_" + i, weigh.transform, "", 20, TextAnchor.MiddleLeft, WarMutedHex, false, true);
                    Place(option.rectTransform, TopLeft, TopLeft, TopLeft, V2(16f, -104f - (i - 1) * 28f), V2(1388f, 26f));
                }
            }

            // Page 3: Market board (hud-spec sec. 21.4) - header, empty line, 8 rows (1420 x 54, pitch 58), pager.
            void BuildWarMarket(RectTransform page)
            {
                Text header = Label("WAR_Market_City", page, "", 24, TextAnchor.MiddleLeft, WarCreamHex, true, true);
                Place(header.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, 0f), V2(1000f, 34f));
                WarPager("WAR_Market", page);
                Text empty = Label("WAR_Market_Empty", page, "", 22, TextAnchor.MiddleLeft, WarMutedHex, false, true);
                Place(empty.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -38f), V2(1420f, 26f));

                for (int n = 1; n <= 8; n++)
                {
                    string p = "WAR_Market_Row_" + n;
                    Image card = KitPanel(p, page, WarCardHex, WarRowAlpha, KitRound8);
                    Place(card.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -(70f + (n - 1) * 58f)), V2(1420f, 54f));
                    Text text = Label(p + "_Text", card.transform, "", 22, TextAnchor.MiddleLeft, WarCreamHex, false, true);
                    Stretch(text.rectTransform, 14f, 14f, 6f, 6f);
                }
            }

            // Page 4: Fronts & perks (hud-spec sec. 21.5) - header, empty line, 10 rows (1420 x 62, pitch 66) with a detail line.
            void BuildWarFronts(RectTransform page)
            {
                Text header = Label("WAR_Fronts_Count", page, "", 24, TextAnchor.MiddleLeft, WarCreamHex, true, true);
                Place(header.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, 0f), V2(1000f, 34f));
                Text empty = Label("WAR_Fronts_Empty", page, "", 22, TextAnchor.MiddleLeft, WarMutedHex, false, true);
                Place(empty.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -38f), V2(1420f, 26f));

                for (int n = 1; n <= 10; n++)
                {
                    string p = "WAR_Front_Row_" + n;
                    Image card = KitPanel(p, page, WarCardHex, WarRowAlpha, KitRound8);
                    Place(card.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -(70f + (n - 1) * 66f)), V2(1420f, 62f));
                    Text text = Label(p + "_Text", card.transform, "", 22, TextAnchor.MiddleLeft, WarCreamHex, true, true);
                    Place(text.rectTransform, TopLeft, TopLeft, TopLeft, V2(14f, -4f), V2(1392f, 28f));
                    Text detail = Label(p + "_Detail", card.transform, "", 18, TextAnchor.MiddleLeft, WarMutedHex, false, true);
                    Place(detail.rectTransform, TopLeft, TopLeft, TopLeft, V2(14f, -32f), V2(1392f, 26f));
                }
            }

            // Page 5: Faction quests (hud-spec sec. 21.7) - header, pager, empty line, 4 rows (1420 x 128, pitch 134), Claim button.
            void BuildWarQuests(RectTransform page)
            {
                Text header = Label("WAR_Quests_Tab", page, "", 24, TextAnchor.MiddleLeft, WarCreamHex, true, true);
                Place(header.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, 0f), V2(1000f, 34f));
                WarPager("WAR_Quest", page);
                Text empty = Label("WAR_Quests_Empty", page, "", 22, TextAnchor.MiddleLeft, WarMutedHex, false, true);
                Place(empty.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -38f), V2(1420f, 26f));

                for (int n = 1; n <= 4; n++)
                {
                    string p = "WAR_Quest_Row_" + n;
                    Image card = KitPanel(p, page, WarCardHex, WarRowAlpha, KitRound8);
                    Place(card.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -(70f + (n - 1) * 134f)), V2(1420f, 128f));
                    Text text = Label(p + "_Text", card.transform, "", 24, TextAnchor.MiddleLeft, WarCreamHex, true, true);
                    Place(text.rectTransform, TopLeft, TopLeft, TopLeft, V2(14f, -6f), V2(1392f, 30f));
                    Text detail = Label(p + "_Detail", card.transform, "", 20, TextAnchor.UpperLeft, WarMutedHex, false, true);
                    detail.lineSpacing = 1.1f;
                    Place(detail.rectTransform, TopLeft, TopLeft, TopLeft, V2(14f, -40f), V2(1392f, 82f));
                }

                // WAR_Quest_Claim: Button + Image amber #F2B84B -> label "Claim" dark. WarRoomUI locks it while no quest is claimable.
                WarButton("WAR_Quest_Claim", page, WarAmberHex, 1f, 0f, -704f, 240f, 40f, "Claim", 22, KeycapTextHex, KitPill);
            }

            // ------------------------------------------------------------------ L8-L10 pages (hud-spec.md sec. 23.1-23.7; WarRoomUI.cs extended tabs 6-10)
            // Appended to WAR_Frame after WAR_Tab_Quests (tab strip grown to WAR_Tab_1..11, pages 11). v1 nodes untouched.
            // Page 6: Nemesis (sec. 23.1) - header, empty line, 6 row cards (1420 x 92, pitch 98) + dossier, action line and the
            // Strike / Sit-Down buttons.
            void BuildWarNemesis(RectTransform page)
            {
                Text header = Label("WAR_Nem_Count", page, "", 24, TextAnchor.MiddleLeft, WarCreamHex, true, true);
                Place(header.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, 0f), V2(1000f, 34f));
                Text empty = Label("WAR_Nem_Empty", page, "", 22, TextAnchor.MiddleLeft, WarMutedHex, false, true);
                Place(empty.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -38f), V2(1420f, 26f));

                for (int n = 1; n <= 6; n++)
                {
                    string p = "WAR_Nem_Row_" + n;
                    WarRowCard(p, page, -(70f + (n - 1) * 98f), 92f);
                    Transform row = nodes[p].Image.transform;
                    Text name = Label(p + "_Name", row, "", 24, TextAnchor.MiddleLeft, WarCreamHex, true, true);
                    Place(name.rectTransform, TopLeft, TopLeft, TopLeft, V2(14f, -6f), V2(900f, 30f));
                    Text state = Label(p + "_State", row, "", 22, TextAnchor.MiddleRight, WarCreamHex, true, true);
                    Place(state.rectTransform, TopLeft, TopLeft, TopLeft, V2(1080f, -6f), V2(326f, 30f));
                    Text detail = Label(p + "_Detail", row, "", 18, TextAnchor.UpperLeft, WarMutedHex, false, true);
                    detail.lineSpacing = 1.05f;
                    Place(detail.rectTransform, TopLeft, TopLeft, TopLeft, V2(14f, -42f), V2(1392f, 44f));
                }

                // Rows end at 70 + 5*98 + 92 = 652.
                Text dossier = Label("WAR_Nem_Dossier", page, "", 18, TextAnchor.UpperLeft, WarMutedHex, false, true);
                dossier.lineSpacing = 1.05f;
                Place(dossier.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -666f), V2(1420f, 54f));
                Text action = Label("WAR_Nem_Action", page, "", 20, TextAnchor.MiddleLeft, WarAmberHex, false, true);
                Place(action.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -726f), V2(1100f, 32f));
                WarButton("WAR_Nem_Strike", page, WarButtonDarkHex, WarButtonDarkAlpha, 1116f, -724f, 144f, 34f, "Strike", 18, WarCreamHex);
                WarButton("WAR_Nem_SitDown", page, WarButtonDarkHex, WarButtonDarkAlpha, 1270f, -724f, 150f, 34f, "Sit-Down", 18, WarCreamHex);
            }

            // Page 7: Shell companies (sec. 23.3) - header, city pager, empty line, 4 row cards (1420 x 110, pitch 116), action + Form.
            void BuildWarShells(RectTransform page)
            {
                Text header = Label("WAR_Shell_Count", page, "", 24, TextAnchor.MiddleLeft, WarCreamHex, true, true);
                Place(header.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, 0f), V2(1000f, 34f));
                WarButton("WAR_Shell_PrevCity", page, WarButtonDarkHex, WarButtonDarkAlpha, 1124f, 0f, 144f, 32f, "\u25C0 City", 18, WarCreamHex);
                WarButton("WAR_Shell_NextCity", page, WarButtonDarkHex, WarButtonDarkAlpha, 1276f, 0f, 144f, 32f, "City \u25B6", 18, WarCreamHex);
                Text empty = Label("WAR_Shell_Empty", page, "", 22, TextAnchor.MiddleLeft, WarMutedHex, false, true);
                Place(empty.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -38f), V2(1420f, 26f));

                for (int n = 1; n <= 4; n++)
                {
                    string p = "WAR_Shell_Row_" + n;
                    WarRowCard(p, page, -(70f + (n - 1) * 116f), 110f);
                    Transform row = nodes[p].Image.transform;
                    Text text = Label(p + "_Text", row, "", 22, TextAnchor.MiddleLeft, WarCreamHex, true, true);
                    Place(text.rectTransform, TopLeft, TopLeft, TopLeft, V2(14f, -6f), V2(1392f, 30f));
                    Text detail = Label(p + "_Detail", row, "", 18, TextAnchor.UpperLeft, WarMutedHex, false, true);
                    detail.lineSpacing = 1.05f;
                    Place(detail.rectTransform, TopLeft, TopLeft, TopLeft, V2(14f, -40f), V2(1392f, 60f));
                }

                // Rows end at 70 + 3*116 + 110 = 528.
                Text action = Label("WAR_Shell_Action", page, "", 20, TextAnchor.MiddleLeft, WarAmberHex, false, true);
                Place(action.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -542f), V2(1420f, 30f));
                WarButton("WAR_Shell_Confirm", page, TextAmberHex, 1f, 0f, -582f, 260f, 38f, "Form shell", 20, KeycapTextHex, KitPill);
            }

            // Page 8: Case file (sec. 23.4) - header + weight bar (WAR_Case_BarBack -> WAR_Case_Fill, anchor fill set by the
            // script), note, 10 row cards (1420 x 54, pitch 58), node detail, endings strip, action line + Dismiss.
            void BuildWarCaseFile(RectTransform page)
            {
                Text header = Label("WAR_Case_Header", page, "", 24, TextAnchor.MiddleLeft, WarCreamHex, true, true);
                Place(header.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, 0f), V2(1000f, 34f));
                Image barBack = KitPanel("WAR_Case_BarBack", page, WarBarBackHex, 0.90f, KitRound8);
                Place(barBack.rectTransform, TopLeft, TopLeft, TopLeft, V2(1036f, -11f), V2(384f, 14f));
                Image fill = Panel("WAR_Case_Fill", barBack.transform, WarAmberHex, 1f);
                fill.rectTransform.anchorMin = V2(0f, 0f);
                fill.rectTransform.anchorMax = V2(1f, 1f);
                fill.rectTransform.offsetMin = Vector2.zero;
                fill.rectTransform.offsetMax = Vector2.zero;
                Text note = Label("WAR_Case_Note", page, "", 20, TextAnchor.MiddleLeft, WarMutedHex, false, true);
                Place(note.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -38f), V2(1420f, 26f));
                Text empty = Label("WAR_Case_Empty", page, "", 24, TextAnchor.MiddleCenter, WarMutedHex, false, true);
                Place(empty.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -300f), V2(1420f, 40f));

                for (int n = 1; n <= 10; n++)
                {
                    string p = "WAR_Case_Row_" + n;
                    WarRowCard(p, page, -(66f + (n - 1) * 58f), 54f);
                    Transform row = nodes[p].Image.transform;
                    Text text = Label(p + "_Text", row, "", 20, TextAnchor.MiddleLeft, WarCreamHex, true, true);
                    Place(text.rectTransform, TopLeft, TopLeft, TopLeft, V2(14f, -3f), V2(900f, 26f));
                    Text detail = Label(p + "_Detail", row, "", 16, TextAnchor.MiddleLeft, WarMutedHex, false, true);
                    Place(detail.rectTransform, TopLeft, TopLeft, TopLeft, V2(14f, -28f), V2(1392f, 22f));
                }

                // Rows end at 66 + 9*58 + 54 = 642.
                Text nodeDetail = Label("WAR_Case_Detail", page, "", 18, TextAnchor.UpperLeft, WarMutedHex, false, true);
                Place(nodeDetail.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -648f), V2(1420f, 38f));
                Text endings = Label("WAR_Case_Endings", page, "", 17, TextAnchor.MiddleLeft, WarMutedHex, false, true);
                Place(endings.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -688f), V2(1420f, 24f));
                Text action = Label("WAR_Case_Action", page, "", 19, TextAnchor.MiddleLeft, WarAmberHex, false, true);
                Place(action.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -718f), V2(1140f, 28f));
                WarButton("WAR_Case_Dismiss", page, WarButtonDarkHex, WarButtonDarkAlpha, 1160f, -712f, 260f, 34f, "Dismiss", 18, WarCreamHex);
            }

            // Page 9: Stories / side-story board (sec. 23.6) - header, pager, empty line, pending card line, 6 row cards
            // (WAR_Side_Row_1..6, 1420 x 64, pitch 68), action line + Confirm.
            void BuildWarStories(RectTransform page)
            {
                Text header = Label("WAR_Story_Count", page, "", 24, TextAnchor.MiddleLeft, WarCreamHex, true, true);
                Place(header.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, 0f), V2(1000f, 34f));
                WarPager("WAR_Story", page);
                Text empty = Label("WAR_Story_Empty", page, "", 22, TextAnchor.MiddleLeft, WarMutedHex, false, true);
                Place(empty.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -38f), V2(1420f, 26f));
                Text active = Label("WAR_Story_Active", page, "", 18, TextAnchor.UpperLeft, WarAmberHex, false, true);
                active.lineSpacing = 1.05f;
                Place(active.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -68f), V2(1420f, 44f));

                for (int n = 1; n <= 6; n++)
                {
                    string p = "WAR_Side_Row_" + n;
                    WarRowCard(p, page, -(118f + (n - 1) * 68f), 64f);
                    Transform row = nodes[p].Image.transform;
                    Text text = Label(p + "_Text", row, "", 22, TextAnchor.MiddleLeft, WarCreamHex, true, true);
                    Place(text.rectTransform, TopLeft, TopLeft, TopLeft, V2(14f, -4f), V2(1392f, 28f));
                    Text detail = Label(p + "_Detail", row, "", 16, TextAnchor.MiddleLeft, WarMutedHex, false, true);
                    Place(detail.rectTransform, TopLeft, TopLeft, TopLeft, V2(14f, -32f), V2(1392f, 28f));
                }

                // Rows end at 118 + 5*68 + 64 = 522.
                Text action = Label("WAR_Story_Action", page, "", 20, TextAnchor.MiddleLeft, WarAmberHex, false, true);
                Place(action.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -534f), V2(1420f, 30f));
                WarButton("WAR_Story_Confirm", page, TextAmberHex, 1f, 0f, -576f, 260f, 38f, "Confirm", 20, KeycapTextHex, KitPill);
            }

            // Page 10: Mods (sec. 23.7; read-only) - header, folder line, empty line, 8 row cards (1420 x 64, pitch 68).
            void BuildWarMods(RectTransform page)
            {
                Text header = Label("WAR_Mod_Count", page, "", 24, TextAnchor.MiddleLeft, WarCreamHex, true, true);
                Place(header.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, 0f), V2(1000f, 34f));
                Text folder = Label("WAR_Mod_Folder", page, "", 18, TextAnchor.MiddleLeft, WarMutedHex, false, true);
                Place(folder.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -38f), V2(1420f, 26f));
                Text empty = Label("WAR_Mod_Empty", page, "", 20, TextAnchor.MiddleLeft, WarMutedHex, false, true);
                Place(empty.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -68f), V2(1420f, 26f));

                for (int n = 1; n <= 8; n++)
                {
                    string p = "WAR_Mod_Row_" + n;
                    Image card = KitPanel(p, page, WarCardHex, WarRowAlpha, KitRound8);
                    Place(card.rectTransform, TopLeft, TopLeft, TopLeft, V2(0f, -(100f + (n - 1) * 68f)), V2(1420f, 64f));
                    Text text = Label(p + "_Text", card.transform, "", 22, TextAnchor.MiddleLeft, WarCreamHex, true, true);
                    Place(text.rectTransform, TopLeft, TopLeft, TopLeft, V2(14f, -4f), V2(1392f, 28f));
                    Text detail = Label(p + "_Detail", card.transform, "", 16, TextAnchor.MiddleLeft, WarMutedHex, false, true);
                    Place(detail.rectTransform, TopLeft, TopLeft, TopLeft, V2(14f, -32f), V2(1392f, 28f));
                }
            }

            // ------------------------------------------------------------------ L8 Sit-Down negotiation modal (hud-spec.md sec. 23.2; SitDownUI.cs, 15 serialized fields)
            // SITDOWN_Panel (full-screen dimmer #000000 a0.45, Raycast Target ON - modal) -> SIT_Frame 1200 x 760 centred
            // (#14110F a0.94 + Outline) -> SIT_Kicker ("SIT-DOWN"), SIT_Title, SIT_Round, SIT_Opening, SIT_YourLeverage,
            // SIT_TheirLeverage, SIT_Cards (optional, stays empty), SIT_Move_1..6 (Button + Image #1C1815 a0.90 -> _Text),
            // SIT_Confirm (Button #F5F1E6), SIT_Error, SIT_Result, SIT_Log_1..5 (oldest first) and SIT_Hint.
            // Sibling after CRISIS_Panel, before RUNOUTCOME_Panel (SitDownUI hides SITDOWN_Panel in Awake / OnEnable).
            void BuildSitDown(RectTransform root)
            {
                Image panel = Panel("SITDOWN_Panel", root, OverlayDimmerHex, OverlayDimmerAlpha, true);
                Stretch(panel.rectTransform, 0f, 0f, 0f, 0f);

                Image frame = KitPanel("SIT_Frame", panel.transform, PanelHex, RunOutcomeFrameAlpha, KitRound16, true);
                Place(frame.rectTransform, Centre, Centre, Centre, V2(0f, 0f), V2(1200f, 760f));
                AddKitOutline(frame, "SIT_Frame_Outline");

                Text kicker = Label("SIT_Kicker", frame.transform, "SIT-DOWN", 20, TextAnchor.MiddleLeft, WarAmberHex, true, true);
                Place(kicker.rectTransform, TopLeft, TopLeft, TopLeft, V2(40f, -24f), V2(400f, 26f));
                Text title = Label("SIT_Title", frame.transform, "", 34, TextAnchor.MiddleLeft, WarCreamHex, true, true);
                Place(title.rectTransform, TopLeft, TopLeft, TopLeft, V2(40f, -54f), V2(760f, 46f));
                Text round = Label("SIT_Round", frame.transform, "", 20, TextAnchor.MiddleRight, WarMutedHex, true, true);
                Place(round.rectTransform, TopLeft, TopLeft, TopLeft, V2(820f, -60f), V2(340f, 30f));
                Text opening = Label("SIT_Opening", frame.transform, "", 20, TextAnchor.UpperLeft, WarCreamHex, false, true);
                opening.lineSpacing = 1.1f;
                Place(opening.rectTransform, TopLeft, TopLeft, TopLeft, V2(40f, -108f), V2(1120f, 64f));
                Text yours = Label("SIT_YourLeverage", frame.transform, "", 22, TextAnchor.MiddleLeft, WarCreamHex, true, true);
                Place(yours.rectTransform, TopLeft, TopLeft, TopLeft, V2(40f, -182f), V2(520f, 30f));
                Text theirs = Label("SIT_TheirLeverage", frame.transform, "", 22, TextAnchor.MiddleRight, WarAmberHex, true, true);
                Place(theirs.rectTransform, TopLeft, TopLeft, TopLeft, V2(640f, -182f), V2(520f, 30f));
                Text cards = Label("SIT_Cards", frame.transform, "", 18, TextAnchor.MiddleLeft, WarMutedHex, false, true);
                Place(cards.rectTransform, TopLeft, TopLeft, TopLeft, V2(40f, -216f), V2(1120f, 26f));

                // SIT_Move_1..6: 2 columns x 3 rows of Button + Image (Raycast Target ON) -> SIT_Move_n_Text (20 Bold, MiddleLeft).
                for (int i = 0; i < 6; i++)
                {
                    float x = 40f + (i % 2) * 570f;
                    float y = -256f - (i / 2) * 62f;
                    string b = "SIT_Move_" + (i + 1);
                    Clickable(b, frame.transform, WarCardHex, WarCardAlpha, KitRound8);
                    Image img = nodes[b].Image;
                    Place(img.rectTransform, TopLeft, TopLeft, TopLeft, V2(x, y), V2(550f, 54f));
                    Text mv = Label(b + "_Text", img.transform, "", 20, TextAnchor.MiddleLeft, WarCreamHex, true, false);
                    Stretch(mv.rectTransform, 14f, 14f, 4f, 4f);
                }

                // SIT_Confirm: Button + Image #F5F1E6 -> label "Confirm" dark.
                WarButton("SIT_Confirm", frame.transform, TextAmberHex, 1f, 40f, -444f, 260f, 40f, "Confirm", 20, KeycapTextHex, KitPill);
                Text error = Label("SIT_Error", frame.transform, "", 20, TextAnchor.MiddleRight, WarRedHex, true, true);
                Place(error.rectTransform, TopLeft, TopLeft, TopLeft, V2(320f, -450f), V2(840f, 28f));
                Text result = Label("SIT_Result", frame.transform, "", 22, TextAnchor.MiddleLeft, WarAmberHex, true, true);
                result.lineSpacing = 1.1f;
                Place(result.rectTransform, TopLeft, TopLeft, TopLeft, V2(40f, -500f), V2(1120f, 56f));
                for (int i = 1; i <= 5; i++)
                {
                    Text logLine = Label("SIT_Log_" + i, frame.transform, "", 18, TextAnchor.MiddleLeft, WarMutedHex, false, true);
                    Place(logLine.rectTransform, TopLeft, TopLeft, TopLeft, V2(40f, -566f - (i - 1) * 28f), V2(1120f, 26f));
                }
                Text hint = Label("SIT_Hint", frame.transform, "", 18, TextAnchor.MiddleCenter, WarMutedHex, false, true);
                Place(hint.rectTransform, BottomCentre, BottomCentre, BottomCentre, V2(0f, 16f), V2(800f, 26f));
            }

            // ------------------------------------------------------------------ L9 ending screen (hud-spec.md sec. 23.5; EndingUI.cs, 8 serialized fields)
            // ENDING_Panel (full-screen dimmer #000000 a0.45, Raycast Target ON) -> ENDING_Frame 1200 x 760 centred (#14110F
            // a0.94 + Outline) -> ENDING_Kicker, ENDING_Title, ENDING_Tagline, ENDING_Epilogue, ENDING_Stats, ENDING_Return
            // (Button #F5F1E6 -> label "Return to the title" dark) and ENDING_Hint ("[Enter] return to title").
            // Sibling after RUNOUTCOME_Panel, before TITLE_Panel: EndingUI draws above the run outcome (RunOutcomeUI hides
            // itself for the ending ids) and below the title screen it returns to.
            void BuildEnding(RectTransform root)
            {
                Image panel = Panel("ENDING_Panel", root, OverlayDimmerHex, OverlayDimmerAlpha, true);
                Stretch(panel.rectTransform, 0f, 0f, 0f, 0f);

                Image frame = KitPanel("ENDING_Frame", panel.transform, PanelHex, RunOutcomeFrameAlpha, KitRound16, true);
                Place(frame.rectTransform, Centre, Centre, Centre, V2(0f, 0f), V2(1200f, 760f));
                AddKitOutline(frame, "ENDING_Frame_Outline");

                Text kicker = Label("ENDING_Kicker", frame.transform, "", 22, TextAnchor.MiddleCenter, WarAmberHex, true, true);
                Place(kicker.rectTransform, TopLeft, TopLeft, TopLeft, V2(60f, -48f), V2(1080f, 32f));
                Text title = Label("ENDING_Title", frame.transform, "", 54, TextAnchor.MiddleCenter, WarAmberHex, true, true);
                Place(title.rectTransform, TopLeft, TopLeft, TopLeft, V2(60f, -92f), V2(1080f, 72f));
                Text tagline = Label("ENDING_Tagline", frame.transform, "", 24, TextAnchor.MiddleCenter, WarCreamHex, true, true);
                Place(tagline.rectTransform, TopLeft, TopLeft, TopLeft, V2(60f, -176f), V2(1080f, 40f));
                Text epilogue = Label("ENDING_Epilogue", frame.transform, "", 22, TextAnchor.UpperCenter, WarCreamHex, false, true);
                epilogue.lineSpacing = 1.15f;
                Place(epilogue.rectTransform, TopLeft, TopLeft, TopLeft, V2(120f, -238f), V2(960f, 180f));
                Text stats = Label("ENDING_Stats", frame.transform, "", 22, TextAnchor.MiddleCenter, WarMutedHex, false, true);
                Place(stats.rectTransform, TopLeft, TopLeft, TopLeft, V2(60f, -440f), V2(1080f, 40f));

                // ENDING_Return: Button + Image #F5F1E6 (Raycast Target ON), bottom centre -> label "Return to the title" dark.
                Clickable("ENDING_Return", frame.transform, TextAmberHex, 1f, KitPill);
                Image ret = nodes["ENDING_Return"].Image;
                Place(ret.rectTransform, BottomCentre, BottomCentre, BottomCentre, V2(0f, 108f), V2(420f, 56f));
                Text retText = Label("ENDING_Return_Label", ret.transform, "Return to the title", 24, TextAnchor.MiddleCenter, KeycapTextHex, true, false);
                Stretch(retText.rectTransform, 0f, 0f, 0f, 0f);

                // Placeholder only: EndingUI.ApplyStaticText writes SyndicateFormat.EndingHint ("[Enter] return to title").
                Text hint = Label("ENDING_Hint", frame.transform, "[Enter] return to title", 20, TextAnchor.MiddleCenter, WarMutedHex, false, true);
                Place(hint.rectTransform, BottomCentre, BottomCentre, BottomCentre, V2(0f, 64f), V2(600f, 28f));
            }

            // ------------------------------------------------------------------ L7 crisis modal (hud-spec.md sec. 21.6; CrisisModalUI.cs, 8 serialized fields)
            // CRISIS_Panel (full-screen dimmer #000000 a0.45, Raycast Target ON - modal: no Esc, no close) -> CRISIS_Frame
            // 1000 x 520 centred (#14110F a0.94 + Outline) -> CRISIS_Title, CRISIS_Setup, CRISIS_Choice_1 / CRISIS_Choice_2
            // (Button + Image #1C1815 a0.95 -> CRISIS_Choice_N_Text, 920 x 92) and CRISIS_Hint ("[1] / [2] choose").
            // Sibling after WAR_Panel, before RUNOUTCOME_Panel / TITLE_Panel: the modal draws over the War Room.
            void BuildCrisis(RectTransform root)
            {
                Image panel = Panel("CRISIS_Panel", root, OverlayDimmerHex, OverlayDimmerAlpha, true);
                Stretch(panel.rectTransform, 0f, 0f, 0f, 0f);

                Image frame = KitPanel("CRISIS_Frame", panel.transform, PanelHex, RunOutcomeFrameAlpha, KitRound16, true);
                Place(frame.rectTransform, Centre, Centre, Centre, V2(0f, 0f), V2(1000f, 520f));
                AddKitOutline(frame, "CRISIS_Frame_Outline");

                Text title = Label("CRISIS_Title", frame.transform, EmDash, 34, TextAnchor.MiddleLeft, WarAmberHex, true, true);
                Place(title.rectTransform, TopLeft, TopLeft, TopLeft, V2(40f, -28f), V2(920f, 48f));

                Text setup = Label("CRISIS_Setup", frame.transform, "", 22, TextAnchor.UpperLeft, WarCreamHex, false, true);
                setup.lineSpacing = 1.15f;
                Place(setup.rectTransform, TopLeft, TopLeft, TopLeft, V2(40f, -88f), V2(920f, 100f));

                // CRISIS_Choice_1 / _2: Button + Image (Raycast Target ON) 920 x 92; the label is the choice text + its stakes
                // (written by CrisisModalUI.Fill from WarRoomFormat.CrisisChoiceLine; placeholder "").
                for (int i = 1; i <= 2; i++)
                {
                    string b = "CRISIS_Choice_" + i;
                    Clickable(b, frame.transform, WarCardHex, 0.95f, KitRound8);
                    Image img = nodes[b].Image;
                    Place(img.rectTransform, TopLeft, TopLeft, TopLeft, V2(40f, i == 1 ? -200f : -300f), V2(920f, 92f));
                    Text choice = Label(b + "_Text", img.transform, "", 22, TextAnchor.UpperLeft, WarCreamHex, false, true);
                    choice.lineSpacing = 1.1f;
                    Stretch(choice.rectTransform, 18f, 18f, 10f, 10f);
                }

                Text hint = Label("CRISIS_Hint", frame.transform, "[1] / [2] choose", 20, TextAnchor.MiddleCenter, WarMutedHex, false, true);
                Place(hint.rectTransform, BottomCentre, BottomCentre, BottomCentre, V2(0f, 22f), V2(600f, 28f));
            }

            // ------------------------------------------------------------------ T-038 run outcome (hud-spec.md sec. 15.2-15.3)
            void BuildRunOutcome(RectTransform root)
            {
                // RUNOUTCOME_Panel: LAST child of HUD_Canvas (draws above AWAY / MAP / DIALOGUE / PHONE). Dimmer alpha 0.72.
                Image dimmer = Panel("RUNOUTCOME_Panel", root, OverlayDimmerHex, RunOutcomeDimmerAlpha);
                Stretch(dimmer.rectTransform, 0f, 0f, 0f, 0f);

                Image frame = KitPanel("RUNOUTCOME_Frame", dimmer.transform, PanelHex, RunOutcomeFrameAlpha, KitRound16);
                Place(frame.rectTransform, Centre, Centre, Centre, V2(0f, 0f), V2(940f, 620f));
                AddKitOutline(frame, "RUNOUTCOME_Frame_Outline");

                // Title colour: RunOutcomeUI sets #FFD27A (Won) / #EC8A7B (Lost) at runtime; initial "" and amber here.
                Text title = Label("RUNOUTCOME_Title", frame.transform, "", 64, TextAnchor.MiddleCenter, TextAmberHex, true, true);
                Place(title.rectTransform, TopCentre(), TopCentre(), TopCentre(), V2(0f, -36f), V2(860f, 84f));

                Text reason = Label("RUNOUTCOME_Reason", frame.transform, "", 28, TextAnchor.MiddleCenter, TextNeutralHex, false, true);
                Place(reason.rectTransform, TopCentre(), TopCentre(), TopCentre(), V2(0f, -132f), V2(820f, 80f));

                Text stats = Label("RUNOUTCOME_Stats", frame.transform, "", 26, TextAnchor.MiddleCenter, TextNeutralHex, false, true);
                stats.lineSpacing = 1.15f;
                Place(stats.rectTransform, TopCentre(), TopCentre(), TopCentre(), V2(0f, -232f), V2(760f, 150f));

                // RUNOUTCOME_NewGame: amber pill (Button + Image #FFD27A, ui_pill, Raycast Target ON), (-160, 96), 300 x 60.
                Clickable("RUNOUTCOME_NewGame", frame.transform, TextAmberHex, 1f, KitPill);
                Image newGame = nodes["RUNOUTCOME_NewGame"].Image;
                Place(newGame.rectTransform, BottomCentre, BottomCentre, BottomCentre, V2(-160f, 96f), V2(300f, 60f));
                Text newGameText = Label("RUNOUTCOME_NewGame_Text", newGame.transform, "New game", 28, TextAnchor.MiddleCenter, KeycapTextHex, true, false); // no shadow
                Stretch(newGameText.rectTransform, 0f, 0f, 0f, 0f);

                // RUNOUTCOME_Quit (optional): panel-2 pill (Button + Image #1C1815 alpha 0.95, ui_pill, Raycast Target ON),
                // (160, 96), 300 x 60.
                Clickable("RUNOUTCOME_Quit", frame.transform, MapNodeHex, QuitButtonAlpha, KitPill);
                Image quit = nodes["RUNOUTCOME_Quit"].Image;
                Place(quit.rectTransform, BottomCentre, BottomCentre, BottomCentre, V2(160f, 96f), V2(300f, 60f));
                Text quitText = Label("RUNOUTCOME_Quit_Text", quit.transform, "Quit", 24, TextAnchor.MiddleCenter, TextNeutralHex, true, true);
                Stretch(quitText.rectTransform, 0f, 0f, 0f, 0f);

                Text hint = Label("RUNOUTCOME_Hint", frame.transform, "[N] New game", 20, TextAnchor.MiddleCenter, DialogueHintHex, false, true);
                Place(hint.rectTransform, BottomCentre, BottomCentre, BottomCentre, V2(0f, 40f), V2(600f, 30f));
            }

            // ------------------------------------------------------------------ T-063 title screen (hud-spec.md sec. 18.2-18.4)
            void BuildTitle(RectTransform root)
            {
                // TITLE_Panel: full-screen RectTransform container, no Graphic; active in the prefab, TitleScreenUI hides it in OnEnable.
                RectTransform panel = RectNode("TITLE_Panel", root);
                Stretch(panel, 0f, 0f, 0f, 0f);

                // TITLE_Background: click-anywhere catcher for TitleScreenUI.OnPointerClick (Raycast Target ON). The key art
                // sprite stays assigned but the Image is fully transparent (alpha 0) so the full-bleed live dusk city shows
                // through; TitleScreenUI paints blankBackdropColor only when the sprite is null.
                Image bg = Panel("TITLE_Background", panel, "#FFFFFF", 0f, true);
                Stretch(bg.rectTransform, 0f, 0f, 0f, 0f);
                bg.sprite = titleSprite;
                bg.type = Image.Type.Simple;
                bg.preserveAspect = false;

                // TITLE_Shade: left shade, ui_shade_h (opaque left -> transparent right), #0F0D0C alpha 0.85, anchored left
                // 0..58 % width, full height, Raycast Target off.
                Image shade = KitPanel("TITLE_Shade", panel, KitBgHex, 0.85f, KitShadeH);
                RectTransform shadeRt = shade.rectTransform;
                shadeRt.anchorMin = new Vector2(0f, 0f);
                shadeRt.anchorMax = new Vector2(0.58f, 1f);
                shadeRt.offsetMin = Vector2.zero;
                shadeRt.offsetMax = Vector2.zero;

                // TITLE_ShadeBottom: bottom shade 320 px high, ui_shade_v flipped vertically (localScale.y = -1 -> opaque at
                // the bottom edge, fading up), #0F0D0C alpha 0.85, full width, Raycast Target off; grounds the credit line.
                Image shadeBottom = KitPanel("TITLE_ShadeBottom", panel, KitBgHex, 0.85f, KitShadeV);
                RectTransform sbRt = shadeBottom.rectTransform;
                sbRt.anchorMin = new Vector2(0f, 0f);
                sbRt.anchorMax = new Vector2(1f, 0f);
                sbRt.pivot = new Vector2(0.5f, 0f);
                sbRt.offsetMin = new Vector2(0f, 0f);
                sbRt.offsetMax = new Vector2(0f, 320f);
                sbRt.localScale = new Vector3(1f, -1f, 1f);

                // Left brand block at 8 % / 16 % of the 1920 x 1080 reference (x 154 = 8 % of 1920, top -173 = 16 % of 1080).
                // TITLE_Kicker: 24 Bold amber, single line (Overflow; TitleScreenUI supplies the copy).
                Text kicker = Label("TITLE_Kicker", panel, "", 24, TextAnchor.MiddleLeft, TitleAmberHex, true, true);
                kicker.horizontalOverflow = HorizontalWrapMode.Overflow;
                Place(kicker.rectTransform, TopLeft, TopLeft, TopLeft, V2(154f, -173f), V2(900f, 34f));

                // TITLE_Title: wordmark 132 Bold cream at (154, -219), 1100 x 320 (two lines allowed: Wrap + Overflow),
                // Shadow #000000 alpha 0.90 at (0, -4).
                Text title = Label("TITLE_Title", panel, "", 132, TextAnchor.UpperLeft, TitleCreamHex, true, true);
                Place(title.rectTransform, TopLeft, TopLeft, TopLeft, V2(154f, -219f), V2(1100f, 320f));
                Shadow titleShadow = title.GetComponent<Shadow>();
                if (titleShadow != null)
                {
                    titleShadow.effectColor = Col("#000000", 0.90f);
                    titleShadow.effectDistance = new Vector2(0f, -4f);
                }

                // TITLE_Bar: amber accent bar 120 x 10 at (154, -560), ui_round_8.
                Image bar = KitPanel("TITLE_Bar", panel, KitAmberHex, 1f, KitRound8);
                Place(bar.rectTransform, TopLeft, TopLeft, TopLeft, V2(154f, -560f), V2(120f, 10f));

                // TITLE_Caption: tagline + hint card, ui_round_16, panel-2 #1C1815 alpha 0.90, bottom-left (154, 84), 760 x 168.
                Image caption = KitPanel("TITLE_Caption", panel, TitlePanelHex, TitleStripAlpha, KitRound16);
                Place(caption.rectTransform, BottomLeft, BottomLeft, BottomLeft, V2(154f, 84f), V2(760f, 168f));
                Text tagline = Label("TITLE_Tagline", caption.transform, "", 30, TextAnchor.UpperLeft, TitleCreamHex, false, true);
                Place(tagline.rectTransform, TopLeft, TopLeft, TopLeft, V2(28f, -22f), V2(704f, 80f));
                Text hint = Label("TITLE_Hint", caption.transform, "", 22, TextAnchor.MiddleLeft, TitleMutedHex, false, true);
                hint.horizontalOverflow = HorizontalWrapMode.Overflow;
                Place(hint.rectTransform, TopLeft, TopLeft, TopLeft, V2(28f, -112f), V2(704f, 36f));

                // TITLE_Menu: start / quit card, ui_round_16, #14110F alpha 0.92, bottom-right (-154, 84), 468 x 240.
                // TITLE_Start = amber pill (ui_pill, #FFD27A, 420 x 70, 30 Bold dark label); TITLE_Quit = panel-2 pill with an
                // ui_outline_16 outline child (420 x 60, 26 Bold cream label), 16 px gap; TITLE_Credit below.
                Image menu = KitPanel("TITLE_Menu", panel, PanelHex, KitPanelAlpha, KitRound16);
                Place(menu.rectTransform, BottomRight, BottomRight, BottomRight, V2(-154f, 84f), V2(468f, 240f));
                Clickable("TITLE_Start", menu.transform, TitleAmberHex, 1f, KitPill);
                Image start = nodes["TITLE_Start"].Image;
                Place(start.rectTransform, TopLeft, TopLeft, TopLeft, V2(24f, -24f), V2(420f, 70f));
                Text startLabel = Label("TITLE_Start_Label", start.transform, "", 30, TextAnchor.MiddleCenter, KeycapTextHex, true, false); // dark on amber, no shadow
                Stretch(startLabel.rectTransform, 0f, 0f, 0f, 0f);

                Clickable("TITLE_Quit", menu.transform, TitleQuitHex, TitleQuitAlpha, KitPill);
                Image quit = nodes["TITLE_Quit"].Image;
                Place(quit.rectTransform, TopLeft, TopLeft, TopLeft, V2(24f, -110f), V2(420f, 60f));
                Image quitOutline = KitPanel("TITLE_Quit_Outline", quit.transform, KitOutlineHex, KitOutlineAlpha, KitOutline16);
                Stretch(quitOutline.rectTransform, 0f, 0f, 0f, 0f);
                Text quitLabel = Label("TITLE_Quit_Label", quit.transform, "", 26, TextAnchor.MiddleCenter, TitleCreamHex, true, true);
                Stretch(quitLabel.rectTransform, 0f, 0f, 0f, 0f);

                Text credit = Label("TITLE_Credit", menu.transform, "", 18, TextAnchor.MiddleCenter, TitleMutedHex, false, true);
                Place(credit.rectTransform, TopLeft, TopLeft, TopLeft, V2(24f, -186f), V2(420f, 26f));
            }
        }

        // =====================================================================================================
        //  HELPERS
        // =====================================================================================================
        /// <summary>
        /// Imports the title key art as a Sprite (Texture Type = Sprite, Sprite Mode = Single, sRGB, mipmaps off, max 2048)
        /// and returns the Sprite asset for TITLE_Background.sprite (hud-spec.md sec. 18.6). Returns null with a warning
        /// when the texture is missing or cannot be read as a Sprite - TitleScreenUI then paints the backdrop #0A0B10.
        /// </summary>
        static Sprite PrepareTitleBackground(out string note)
        {
            TextureImporter ti = AssetImporter.GetAtPath(TitleBackgroundPath) as TextureImporter;
            if (ti == null)
            {
                note = TitleBackgroundPath + " not found / not imported - TITLE_Background.sprite left null (TitleScreenUI paints #0A0B10)";
                Debug.LogWarning("[HudPrefabBuilder] title background: " + note);
                return null;
            }
            bool changed = false;
            if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; changed = true; }
            if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; changed = true; }
            if (!ti.sRGBTexture) { ti.sRGBTexture = true; changed = true; }
            if (ti.mipmapEnabled) { ti.mipmapEnabled = false; changed = true; }
            if (ti.maxTextureSize != 2048) { ti.maxTextureSize = 2048; changed = true; }
            if (changed) ti.SaveAndReimport(); // -> Texture Type Sprite (2D and UI), Single

            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(TitleBackgroundPath);
            if (sprite == null)
            {
                UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(TitleBackgroundPath);
                if (all != null)
                {
                    for (int i = 0; i < all.Length; i++)
                    {
                        Sprite sp = all[i] as Sprite;
                        if (sp != null) { sprite = sp; break; }
                    }
                }
            }
            if (sprite == null)
            {
                note = TitleBackgroundPath + " imported as Sprite but no Sprite asset was found - TITLE_Background.sprite left null (TitleScreenUI paints #0A0B10)";
                Debug.LogWarning("[HudPrefabBuilder] title background: " + note);
                return null;
            }
            note = "sprite '" + sprite.name + "' from " + TitleBackgroundPath + (changed ? " (TextureImporter set to Sprite / Single, reimported)" : " (already Sprite / Single)");
            return sprite;
        }

        static Font LoadBuiltinFont()
        {
            Font f = null;
            try { f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch (System.Exception) { f = null; }
            if (f == null)
            {
                try { f = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch (System.Exception) { f = null; }
            }
            return f;
        }

        static Color Col(string hex, float alpha)
        {
            Color c;
            if (!ColorUtility.TryParseHtmlString(hex, out c))
            {
                Debug.LogWarning("[HudPrefabBuilder] Bad hex colour '" + hex + "' - using magenta.");
                c = Color.magenta;
            }
            c.a = alpha;
            return c;
        }

        static void EnsureFolder(string assetFolder)
        {
            if (AssetDatabase.IsValidFolder(assetFolder)) return;
            string[] parts = assetFolder.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
