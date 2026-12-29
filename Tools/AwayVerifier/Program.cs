using System;
using System.Collections.Generic;
using System.Reflection;
using Underlord.Core;
using Underlord.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Underlord.AwayVerifier
{
    /// <summary>
    /// Offline runtime harness for AwayDigestUI (the "While you were away…" digest): compiles the
    /// REAL AwayDigestUI.cs + AwayDigestFormat.cs + DigestFormat.cs + PhoneFormat.cs + HudFormat.cs
    /// + UIScreenRules.cs against minimal UnityEngine/uGUI/UiKit/UIScreenStack stubs and drives the
    /// real Core GameManager. Covers: pending crisis -> runtime decision block built with the
    /// CrisisData copy, click / 1 / 2 -> GameManager.ResolveCrisis, outcome line, feed update,
    /// top-screen guards, no crisis -> unchanged, Continue / key dismiss, personality header.
    /// Engine-free (no UnityEngine): dotnet run --project game/Tools/AwayVerifier
    /// </summary>
    public static class Program
    {
        private static int _passed;
        private static int _failed;
        private static readonly List<string> _failures = new List<string>();

        private static void Check(bool cond, string name)
        {
            if (cond) { _passed++; return; }
            _failed++;
            _failures.Add(name);
            Console.WriteLine("  FAIL " + name);
        }

        private static void Eq(string actual, string expected, string name)
        {
            Check(actual == expected, name + " (actual='" + actual + "' expected='" + expected + "')");
        }

        private static void EqNum(float actual, float expected, string name)
        {
            Check(Math.Abs(actual - expected) < 0.001f, name + " (actual=" + actual + " expected=" + expected + ")");
        }

        private static void Run(string name, Action body)
        {
            UIScreenStack.ResetForTests();
            GameEvents.Reset();
            UnityEngine.Debug.Warnings.Clear();
            try
            {
                body();
                Console.WriteLine("PASS " + name);
            }
            catch (Exception ex)
            {
                _failed++;
                Exception inner = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
                _failures.Add(name + " threw " + inner.GetType().Name + ": " + inner.Message);
                Console.WriteLine("FAIL " + name + " :: " + inner.GetType().Name + ": " + inner.Message);
            }
        }

        // ------------------------------------------------------------------ fixtures

        private static BalanceConfig NewConfig()
        {
            BalanceConfig cfg = new BalanceConfig();
            cfg.startingCityId = "ashford";
            cfg.startingCleanCash = 200;
            cfg.startingDirtyCash = 500;
            cfg.dirtyCap = 5000;
            return cfg;
        }

        private static WorldCatalog NewCatalog()
        {
            WorldCatalog c = new WorldCatalog();
            c.cities.Add(new CityData
            {
                id = "ashford",
                displayName = "Ashford",
                sceneName = "City_Ashford",
                unlockLevel = 1,
                neighbors = new List<string>(),
                startingFactionId = "reds",
                businessSites = new List<string>()
            });
            c.crises.Add(new CrisisData
            {
                id = "crisis_01",
                title = "Shakedown crew",
                description = "A crew of freelancers wants a cut of the corner.",
                choiceAText = "Pay them off",
                choiceBText = "Refuse",
                choiceA = new CrisisEffect { dirtyCash = -150 },
                choiceB = new CrisisEffect { heat = 15 }
            });
            return c;
        }

        private static GameManager NewGame()
        {
            GameManager gm = new GameManager(NewConfig(), NewCatalog());
            gm.NewGame();
            return gm;
        }

        private sealed class DigestRig
        {
            public AwayDigestUI Ui;
            public GameObject Hud;
            public GameObject Panel;
            public GameObject Frame;
            public Text Title;
            public Text Ticks;
            public Text[] Rows;
            public Button Continue;
            public Text Hint;
            public RectTransform FeedRect;
        }

        private static DigestRig BuildRig()
        {
            DigestRig r = new DigestRig();
            r.Hud = new GameObject("HUD_Canvas", typeof(RectTransform));
            r.Panel = UiKit.NewUiObject("AWAY_Panel", r.Hud.transform);
            UiKit.Stretch(UiKit.RectOf(r.Panel));
            // prefab AWAY_Frame: 980 x 820 centred
            Image frameImg = UiKit.MakeSizedImage(r.Panel.transform, "AWAY_Frame", UiKit.Round16(), UiKit.Panel, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 980f, 820f, true);
            r.Frame = frameImg.gameObject;
            r.Title = UiKit.MakeText(r.Frame.transform, "AWAY_Title", "While you were away…", 36, UiKit.Amber, true, TextAnchor.MiddleCenter,
                0.5f, 1f, 0.5f, 1f, 0f, -28f, 900f, 52f);
            r.Ticks = UiKit.MakeText(r.Frame.transform, "AWAY_Ticks", "—", 26, UiKit.Cream, false, TextAnchor.MiddleCenter,
                0.5f, 1f, 0.5f, 1f, 0f, -86f, 900f, 36f);
            // prefab AWAY_Feed: Stretch(40, 140, 40, 116) -> offsetMin (40,116), offsetMax (-40,-140)
            Image feedImg = UiKit.MakeImage(r.Frame.transform, "AWAY_Feed", UiKit.Round8(), UiKit.Panel, Vector2.zero, new Vector2(1f, 1f),
                new Vector2(40f, 116f), new Vector2(-40f, -140f), false);
            r.FeedRect = UiKit.RectOf(feedImg.gameObject);
            r.Rows = new Text[8];
            for (int i = 0; i < 8; i++)
            {
                r.Rows[i] = UiKit.MakeText(feedImg.transform, "AWAY_Row_" + (i + 1), "", 22, UiKit.Cream, false, TextAnchor.UpperLeft,
                    0f, 1f, 0.5f, 1f, 16f, -(10f + i * 66f), -32f, 56f);
            }
            // prefab AWAY_Continue: bottom centre (0, 52), 320 x 56
            Image contImg = UiKit.MakeSizedImage(r.Frame.transform, "AWAY_Continue", UiKit.Pill(), UiKit.Amber, 0.5f, 0f, 0.5f, 0f, 0f, 52f, 320f, 56f, true);
            r.Continue = contImg.gameObject.AddComponent<Button>();
            r.Continue.targetGraphic = contImg;
            UiKit.MakeText(contImg.transform, "AWAY_Continue_Text", "Continue", 26, UiKit.Ink, true, TextAnchor.MiddleCenter, 0f, 0f, 0f, 0f, 0f, 0f, 320f, 56f);
            r.Hint = UiKit.MakeText(r.Frame.transform, "AWAY_Hint", "[Enter] Continue", 20, UiKit.Muted, false, TextAnchor.MiddleCenter,
                0.5f, 0f, 0.5f, 0f, 0f, 20f, 600f, 28f);

            r.Ui = r.Hud.AddComponent<AwayDigestUI>();
            r.Ui.Wire(r.Panel, r.Title, r.Ticks, r.Rows, r.Continue, r.Hint);
            return r;
        }

        private static void Start(DigestRig r)
        {
            GameObject.Invoke(r.Ui, "Start");
        }

        private static Transform Find(Transform root, string name)
        {
            if (root == null || root.gameObject == null) return null;
            if (root.gameObject.name == name) return root;
            for (int i = 0; i < root.children.Count; i++)
            {
                Transform f = Find(root.children[i], name);
                if (f != null) return f;
            }
            return null;
        }

        private static Text FindText(DigestRig r, string name)
        {
            Transform t = Find(r.Frame.transform, name);
            return t != null ? t.GetComponent<Text>() : null;
        }

        private static void Tick(DigestRig r)
        {
            GameObject.Invoke(r.Ui, "Update");
        }

        private static void SetKey(KeyCode key)
        {
            Input.Down = delegate(KeyCode k) { return k == key; };
        }

        private static WorldEvent Evt(string type, string summary = "summary")
        {
            return new WorldEvent(12, "ashford", type, "", "", summary);
        }

        private static List<WorldEvent> Events(params string[] types)
        {
            List<WorldEvent> list = new List<WorldEvent>();
            for (int i = 0; i < types.Length; i++) list.Add(Evt(types[i]));
            return list;
        }

        // ------------------------------------------------------------------ tests

        public static int Main()
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;

            Run("NoCrisis_DigestUnchanged_NoDecisionBlock", NoCrisis_DigestUnchanged_NoDecisionBlock);
            Run("PendingCrisis_BuildsDecisionBlock_WithCrisisDataCopy", PendingCrisis_BuildsDecisionBlock_WithCrisisDataCopy);
            Run("PendingCrisis_Layout_FeedShortenedTo5Rows_CaptionPending", PendingCrisis_Layout_FeedShortenedTo5Rows_CaptionPending);
            Run("ClickChoiceA_ResolvesCrisis_Outcome_FeedUpdated_ContinueCloses", ClickChoiceA_ResolvesCrisis_Outcome_FeedUpdated_ContinueCloses);
            Run("Key1_Key2_Choose_ResolvesCrisis", Key1_Key2_Choose_ResolvesCrisis);
            Run("Keys_RequireTopScreen_AndNotClosedThisFrame", Keys_RequireTopScreen_AndNotClosedThisFrame);
            Run("Choose_BlockedWhenNotTop_AndClicksGuard", Choose_BlockedWhenNotTop_AndClicksGuard);
            Run("Hover_AmberHighlight_OnChoicePill", Hover_AmberHighlight_OnChoicePill);
            Run("UnknownPendingCrisis_NoDecisionBlock", UnknownPendingCrisis_NoDecisionBlock);
            Run("ResolveRefusal_KeepsDecisionBlock", ResolveRefusal_KeepsDecisionBlock);
            Run("Dismiss_AndReshow_ResetsOutcome_KeepsDecision", Dismiss_AndReshow_ResetsOutcome_KeepsDecision);
            Run("Show_ZeroTicksNoEvents_Hides", Show_ZeroTicksNoEvents_Hides);
            Run("Header_ReactsToEvents", Header_ReactsToEvents);
            Run("ShowSaveLoadResult_Overload_AndSuccessFalse", ShowSaveLoadResult_Overload_AndSuccessFalse);
            Run("ContinueButton_Click_Dismisses", ContinueButton_Click_Dismisses);
            Run("UiTransition_Activate_FadesAndScales_UnscaledTime_ThenStops", UiTransition_Activate_FadesAndScales_UnscaledTime_ThenStops);
            Run("UiTransition_Hide_ResetsInstantly_ReopenReplays", UiTransition_Hide_ResetsInstantly_ReopenReplays);
            Run("UiTransition_Activate_AlreadyActive_DoesNotRestart", UiTransition_Activate_AlreadyActive_DoesNotRestart);
            Run("UiTransition_ReducedMotion_Snaps_NoComponentsAdded", UiTransition_ReducedMotion_Snaps_NoComponentsAdded);
            Run("UiTransition_CardPicker_Rules", UiTransition_CardPicker_Rules);
            Run("UiTransition_EdgeToEdgePanel_FadesOnly", UiTransition_EdgeToEdgePanel_FadesOnly);

            Console.WriteLine();
            Console.WriteLine("TOTAL " + (_passed + _failed) + " PASSED " + _passed + " FAILED " + _failed);
            if (_failed > 0)
            {
                foreach (string f in _failures) Console.WriteLine(" - " + f);
                return 1;
            }
            return 0;
        }

        private static void NoCrisis_DigestUnchanged_NoDecisionBlock()
        {
            GameManager gm = NewGame();
            DigestRig r = BuildRig();
            Start(r);
            List<WorldEvent> events = Events(WorldEventTypes.Laundered, WorldEventTypes.DealerSold);
            r.Ui.Show(9, events);

            Check(r.Ui.IsShowing, "showing");
            Check(r.Panel.activeSelf, "panel active");
            Check(!r.Ui.DecisionVisible, "no decision block without a pending crisis");
            Check(r.Ui.DecisionCrisisId == "", "no crisis id");
            Check(r.Ui.DecisionRoot != null && !r.Ui.DecisionRoot.gameObject.activeSelf, "AWAY_Decision built but inactive");
            Check(r.Ui.OutcomeText != null && !r.Ui.OutcomeText.gameObject.activeSelf, "AWAY_Outcome hidden");
            Eq(r.Ui.CaptionLine, AwayDigestFormat.CaptionNone, "caption none");
            Eq(r.Ui.HeaderLine, AwayDigestFormat.MoneyLine, "money header (laundered + dealer sold)");
            Eq(r.Ticks.text, "9 ticks passed", "ticks line unchanged");
            // feed: newest first, 8 rows, all lines from DigestFormat.BuildFeed (delegating PhoneFormat.EventLine)
            List<string> expected = DigestFormat.BuildFeed(events, gm.Config, 8);
            Eq(r.Rows[0].text, expected[0], "row 1 = newest catch-up line");
            Eq(r.Rows[1].text, expected[1], "row 2");
            Eq(r.Rows[2].text, "", "row 3 empty");
            // feed rect restored to the prefab offsets (top -164 with Header+Caption, bottom 116)
            EqNum(r.FeedRect.offsetMin.y, 116f, "feed bottom offsetMin.y default");
            EqNum(r.FeedRect.offsetMax.y, -164f, "feed top offsetMax.y (Header+Caption room)");
            Check(r.Rows[7].gameObject.activeSelf == false, "row 8 empty -> hidden (only 2 lines)");
            Check(!r.Ui.Choose(0), "Choose is a no-op without a decision block");
            Check(gm.PendingCrisisId == "", "still no pending crisis");
        }

        private static void PendingCrisis_BuildsDecisionBlock_WithCrisisDataCopy()
        {
            GameManager gm = NewGame();
            gm.State.player.pendingCrisisId = "crisis_01";
            DigestRig r = BuildRig();
            Start(r);
            r.Ui.Show(6, new List<WorldEvent>());

            Check(r.Ui.DecisionVisible, "decision visible");
            Eq(r.Ui.DecisionCrisisId, "crisis_01", "crisis id");
            Check(r.Ui.DecisionRoot != null && r.Ui.DecisionRoot.gameObject.activeSelf, "AWAY_Decision active");
            Eq(r.Ui.DecisionRoot.gameObject.name, "AWAY_Decision", "node name AWAY_Decision");
            Text kicker = FindText(r, "AWAY_Decision_Kicker");
            Text title = FindText(r, "AWAY_Decision_Title");
            Text prompt = FindText(r, "AWAY_Decision_Prompt");
            Check(kicker != null && title != null && prompt != null, "kicker/title/prompt nodes exist");
            Eq(kicker.text, "A DECISION WAITS", "kicker copy");
            Eq(title.text, "Shakedown crew", "title from CrisisData.title");
            Eq(prompt.text, "A crew of freelancers wants a cut of the corner.", "prompt from CrisisData.description");
            Check(r.Ui.ChoiceAButton != null && r.Ui.ChoiceBButton != null, "choice buttons wired");
            Check(Find(r.Frame.transform, "AWAY_Choice_A") != null, "AWAY_Choice_A exists");
            Check(Find(r.Frame.transform, "AWAY_Choice_B") != null, "AWAY_Choice_B exists");
            Text labelA = FindText(r, "AWAY_Choice_A_Label");
            Text labelB = FindText(r, "AWAY_Choice_B_Label");
            Eq(labelA.text, "[1] Pay them off", "choice A label from CrisisData.choiceAText");
            Eq(labelB.text, "[2] Refuse", "choice B label from CrisisData.choiceBText");
            Check(labelA.fontSize >= 17 && labelA.fontSize <= 18, "choice label 17-18 px readable");
            Check(r.Ui.ChoiceAButton.targetGraphic == r.Ui.DecisionRoot.transform.Find("AWAY_Choice_A").GetComponent<Image>(), "choice A targetGraphic = its pill image");
            Check(Find(r.Frame.transform, "AWAY_Choice_A").GetComponent<Image>().raycastTarget, "choice A pill is a raycast target (clickable)");

            // geometry: 900 x 178 card bottom-centre at y 118; pills 422 x 46 at y 12, x 20 / 458; all inside the 980 x 820 frame
            RectTransform drt = r.Ui.DecisionRoot.rectTransform;
            EqNum(drt.sizeDelta.x, 900f, "decision width");
            EqNum(drt.sizeDelta.y, 178f, "decision height");
            EqNum(drt.anchoredPosition.y, 118f, "decision bottom y (above Continue top 108)");
            EqNum(drt.anchorMin.x, 0.5f, "decision bottom-centre anchor");
            EqNum(drt.pivot.y, 0f, "decision bottom pivot");
            RectTransform art = r.Ui.ChoiceAButton.transform as RectTransform;
            RectTransform brt = r.Ui.ChoiceBButton.transform as RectTransform;
            EqNum(art.sizeDelta.x, 422f, "choice A width");
            EqNum(art.sizeDelta.y, 46f, "choice A height");
            EqNum(art.anchoredPosition.x, 20f, "choice A x");
            EqNum(brt.anchoredPosition.x, 458f, "choice B x");
            EqNum(art.anchoredPosition.y, 12f, "choice y");
            Check(20f + 422f + 16f == 458f && 458f + 422f + 20f == 900f, "choices span the card with 20/16/20 margins");
            Check(art.anchoredPosition.x + art.sizeDelta.x <= 900f, "choice A inside card");
            // decision sits below the feed (feed bottom 312 -> card top 118+178=296 => 16 px gap)
            Check(312f > 118f + 178f, "decision card clear of the shortened feed");
            // outcome node exists under the frame, hidden
            Check(FindText(r, "AWAY_Outcome") != null && !FindText(r, "AWAY_Outcome").gameObject.activeSelf, "AWAY_Outcome exists hidden");
            Check(FindText(r, "AWAY_Header") != null && FindText(r, "AWAY_Caption") != null, "AWAY_Header + AWAY_Caption exist");
        }

        private static void PendingCrisis_Layout_FeedShortenedTo5Rows_CaptionPending()
        {
            GameManager gm = NewGame();
            gm.State.player.pendingCrisisId = "crisis_01";
            DigestRig r = BuildRig();
            Start(r);
            List<WorldEvent> events = Events(WorldEventTypes.Laundered, WorldEventTypes.DealerSold, WorldEventTypes.CopStop,
                WorldEventTypes.RivalExpand, WorldEventTypes.BankInterest, WorldEventTypes.SlotDone, WorldEventTypes.TrashCollected, WorldEventTypes.Packed);
            r.Ui.Show(12, events);

            Eq(r.Ui.CaptionLine, AwayDigestFormat.CaptionPending, "caption pending");
            EqNum(r.FeedRect.offsetMin.y, 312f, "feed bottom shortened to 312 while decision shown");
            EqNum(r.FeedRect.offsetMax.y, -164f, "feed top stays -164");
            for (int i = 0; i < 5; i++) Check(r.Rows[i].gameObject.activeSelf && r.Rows[i].text.Length > 0, "feed row " + (i + 1) + " visible (5 rows fit)");
            for (int i = 5; i < 8; i++) Check(!r.Rows[i].gameObject.activeSelf && r.Rows[i].text == "", "feed row " + (i + 1) + " hidden under the decision card");
            List<string> expected = DigestFormat.BuildFeed(events, gm.Config, 8);
            Eq(r.Rows[0].text, expected[0], "row 1 still the newest catch-up line");
            Eq(r.Rows[4].text, expected[4], "row 5 = 5th newest");
        }

        private static void ClickChoiceA_ResolvesCrisis_Outcome_FeedUpdated_ContinueCloses()
        {
            GameManager gm = NewGame();
            gm.State.player.pendingCrisisId = "crisis_01";
            int dirtyBefore = gm.State.player.dirtyCash;
            DigestRig r = BuildRig();
            Start(r);
            List<WorldEvent> events = Events(WorldEventTypes.Laundered, WorldEventTypes.DealerSold, WorldEventTypes.CopStop,
                WorldEventTypes.RivalExpand, WorldEventTypes.BankInterest, WorldEventTypes.SlotDone);
            r.Ui.Show(10, events);
            Check(r.Ui.DecisionVisible, "decision visible before click");

            // click AWAY_Choice_A through the real Button.onClick listener
            r.Ui.ChoiceAButton.onClick.Invoke();

            Check(gm.PendingCrisisId == "", "Core pending crisis cleared by ResolveCrisis(0)");
            EqNum(gm.State.player.dirtyCash, dirtyBefore - 150, "Core applied choice A effect (dirty -150)");
            Check(!r.Ui.DecisionVisible, "decision block hidden after resolve");
            Check(!r.Ui.DecisionRoot.gameObject.activeSelf, "AWAY_Decision inactive");
            Check(r.Ui.OutcomeVisible, "outcome visible");
            Eq(r.Ui.OutcomeLine, "Settled: Pay them off \u2014 -$150 dirty \u00B7 no Heat.", "outcome line copy");
            Text outcome = FindText(r, "AWAY_Outcome");
            Check(outcome.gameObject.activeSelf && outcome.text == r.Ui.OutcomeLine, "AWAY_Outcome active with the settled line");
            Check(outcome.fontSize >= 17, "outcome readable");
            Eq(r.Ui.CaptionLine, AwayDigestFormat.CaptionNone, "caption flips to none after resolving");
            // feed updated: the Core crisis_resolved row is prepended as row 1
            Check(r.Rows[0].text.IndexOf("Crisis resolved", StringComparison.Ordinal) >= 0, "feed row 1 = Core crisis_resolved line (" + r.Rows[0].text + ")");
            Check(r.Rows[0].text.IndexOf("Shakedown crew", StringComparison.Ordinal) >= 0, "crisis_resolved row names the crisis");
            Eq(r.Rows[1].text, DigestFormat.BuildFeed(events, gm.Config, 8)[0], "previous newest row shifts to row 2");
            // layout restored
            EqNum(r.FeedRect.offsetMin.y, 116f, "feed bottom restored to 116");
            Check(r.Rows[5].gameObject.activeSelf, "row 6 visible again (6 feed lines)");
            // Continue still closes
            r.Continue.onClick.Invoke();
            Check(!r.Ui.IsShowing && !r.Panel.activeSelf, "Continue closes the digest after resolving");
            Check(gm.PendingCrisisId == "", "nothing pending after close");
        }

        private static void Key1_Key2_Choose_ResolvesCrisis()
        {
            // Key 1 -> choice A
            GameManager gm = NewGame();
            gm.State.player.pendingCrisisId = "crisis_01";
            DigestRig r = BuildRig();
            Start(r);
            r.Ui.Show(4, new List<WorldEvent>());
            SetKey(KeyCode.Alpha1);
            Tick(r);
            Input.Down = null;
            Check(gm.PendingCrisisId == "", "key 1 resolved the crisis");
            Eq(r.Ui.OutcomeLine, "Settled: Pay them off \u2014 -$150 dirty \u00B7 no Heat.", "key 1 = choice A outcome");

            // Keypad 2 -> choice B (heat +15)
            GameManager gm2 = NewGame();
            gm2.State.player.pendingCrisisId = "crisis_01";
            int heatBefore = gm2.State.FindCity("ashford").heat;
            DigestRig r2 = BuildRig();
            Start(r2);
            r2.Ui.Show(4, new List<WorldEvent>());
            SetKey(KeyCode.Keypad2);
            Tick(r2);
            Input.Down = null;
            Check(gm2.PendingCrisisId == "", "keypad 2 resolved the crisis");
            EqNum(gm2.State.FindCity("ashford").heat, heatBefore + 15, "Core applied choice B (heat +15)");
            Eq(r2.Ui.OutcomeLine, "Settled: Refuse \u2014 Heat +15.", "key 2 = choice B outcome");
            Check(r2.Ui.OutcomeVisible && !r2.Ui.DecisionVisible, "outcome shown, decision hidden");
        }

        private static void Keys_RequireTopScreen_AndNotClosedThisFrame()
        {
            GameManager gm = NewGame();
            gm.State.player.pendingCrisisId = "crisis_01";
            DigestRig r = BuildRig();
            Start(r);
            r.Ui.Show(4, new List<WorldEvent>());
            Check(r.Ui.DecisionVisible, "decision visible");

            // a) ClosedThisFrame blocks the choice key
            UIScreenStack.SetClosedThisFrame();
            SetKey(KeyCode.Alpha1);
            Tick(r);
            Input.Down = null;
            Check(gm.PendingCrisisId == "crisis_01", "ClosedThisFrame: key 1 ignored");
            Check(r.Ui.DecisionVisible, "decision still visible after ignored key");
            UIScreenStack.ResetPendingClosed();

            // b) a screen above the digest blocks the choice key
            FakeScreen above = new FakeScreen("above", UILayer.System, 10);
            above.Open = true;
            UIScreenStack.Register(above);
            UIScreenStack.Sync(above);
            SetKey(KeyCode.Alpha1);
            Tick(r);
            Input.Down = null;
            Check(gm.PendingCrisisId == "crisis_01", "not top: key 1 ignored");
            // Enter when not top must not dismiss either
            SetKey(KeyCode.Return);
            Tick(r);
            Input.Down = null;
            Check(r.Ui.IsShowing, "not top: Enter ignored (digest not dismissed underneath)");

            // c) once the screen above closes, keys work again
            above.Open = false;
            UIScreenStack.Sync(above);
            UIScreenStack.ResetPendingClosed();
            SetKey(KeyCode.Alpha2);
            Tick(r);
            Input.Down = null;
            Check(gm.PendingCrisisId == "", "top again: key 2 resolves the crisis");
        }

        private static void Choose_BlockedWhenNotTop_AndClicksGuard()
        {
            GameManager gm = NewGame();
            gm.State.player.pendingCrisisId = "crisis_01";
            DigestRig r = BuildRig();
            Start(r);
            r.Ui.Show(4, new List<WorldEvent>());
            FakeScreen above = new FakeScreen("above", UILayer.Meta, 5);
            above.Open = true;
            UIScreenStack.Register(above);
            UIScreenStack.Sync(above);

            // click listener fires, but the block is not clickable while the digest is not top
            r.Ui.ChoiceAButton.onClick.Invoke();
            Check(gm.PendingCrisisId == "crisis_01", "click ignored while another screen is above");
            Check(!r.Ui.Choose(0), "Choose returns false while not top");
            Check(r.Ui.DecisionVisible, "decision block stays up");
            Check(!r.Ui.OutcomeVisible, "no outcome line");

            above.Open = false;
            UIScreenStack.Sync(above);
            UIScreenStack.ResetPendingClosed();
            r.Ui.ChoiceAButton.onClick.Invoke();
            Check(gm.PendingCrisisId == "", "click resolves once the digest is top again");
        }

        private static void Hover_AmberHighlight_OnChoicePill()
        {
            GameManager gm = NewGame();
            gm.State.player.pendingCrisisId = "crisis_01";
            DigestRig r = BuildRig();
            Start(r);
            r.Ui.Show(4, new List<WorldEvent>());
            Image aImg = Find(r.Frame.transform, "AWAY_Choice_A").GetComponent<Image>();
            Image bImg = Find(r.Frame.transform, "AWAY_Choice_B").GetComponent<Image>();
            Text aLabel = FindText(r, "AWAY_Choice_A_Label");
            Color amber = UiKit.Amber;
            Color ink = UiKit.Ink;
            Color panel = UiKit.Panel;
            Check(aImg.color.r == panel.r && aLabel.color.r == UiKit.Cream.r, "default: Panel bg / Cream label");

            AwayChoiceHover hoverA = Find(r.Frame.transform, "AWAY_Choice_A").GetComponent<AwayChoiceHover>();
            Check(hoverA != null && hoverA.owner == r.Ui && hoverA.index == 0, "AWAY_Choice_A has AwayChoiceHover(owner, index 0)");
            hoverA.OnPointerEnter(null);
            Check(aImg.color.r == amber.r && aImg.color.g == amber.g && aLabel.color.r == ink.r && aLabel.color.g == ink.g, "hover: amber pill / Ink label");
            Check(bImg.color.r == panel.r, "B not highlighted");
            hoverA.OnPointerExit(null);
            Check(aImg.color.r == panel.r && aLabel.color.r == UiKit.Cream.r, "exit: back to Panel / Cream");
        }

        private static void UnknownPendingCrisis_NoDecisionBlock()
        {
            GameManager gm = NewGame();
            gm.State.player.pendingCrisisId = "ghost_crisis";
            DigestRig r = BuildRig();
            Start(r);
            r.Ui.Show(3, new List<WorldEvent>());
            Check(r.Ui.IsShowing, "showing");
            Check(!r.Ui.DecisionVisible, "unknown pending crisis id -> no decision block");
            Eq(r.Ui.CaptionLine, AwayDigestFormat.CaptionNone, "caption none");
            EqNum(r.FeedRect.offsetMin.y, 116f, "feed full height");
            Eq(r.Ui.HeaderLine, "A quiet night in Ashford.", "unknown pending id -> treated as no decision (quiet header)");
        }

        private static void ResolveRefusal_KeepsDecisionBlock()
        {
            GameManager gm = NewGame();
            gm.State.player.pendingCrisisId = "crisis_01";
            DigestRig r = BuildRig();
            Start(r);
            r.Ui.Show(4, new List<WorldEvent>());
            Check(r.Ui.DecisionVisible, "decision visible");
            gm.State.player.pendingCrisisId = ""; // pending vanished behind the digest's back
            Check(!r.Ui.Choose(0), "Core refusal -> Choose false");
            Check(r.Ui.DecisionVisible, "decision block stays up on refusal");
            Check(!r.Ui.OutcomeVisible && r.Ui.OutcomeLine == "", "no outcome line on refusal");
        }

        private static void Dismiss_AndReshow_ResetsOutcome_KeepsDecision()
        {
            GameManager gm = NewGame();
            gm.State.player.pendingCrisisId = "crisis_01";
            DigestRig r = BuildRig();
            Start(r);
            r.Ui.Show(4, new List<WorldEvent>());
            r.Ui.ChoiceAButton.onClick.Invoke();
            Check(r.Ui.OutcomeVisible, "outcome shown");
            r.Ui.Dismiss();
            Check(!r.Ui.IsShowing && !r.Panel.activeSelf, "dismissed");
            Check(!r.Ui.DecisionVisible && !r.Ui.OutcomeVisible && r.Ui.OutcomeLine == "", "dismiss clears decision + outcome");
            Check(!r.Ui.DecisionRoot.gameObject.activeSelf && !r.Ui.OutcomeText.gameObject.activeSelf, "nodes hidden");

            // a new crisis arrives before the next digest: re-show builds fresh state
            gm.State.player.pendingCrisisId = "crisis_01";
            r.Ui.Show(5, new List<WorldEvent>());
            Check(r.Ui.DecisionVisible, "re-shown with a pending crisis -> decision visible again");
            Check(!r.Ui.OutcomeVisible && r.Ui.OutcomeLine == "", "no stale outcome on re-show");
            Eq(r.Ui.ChoiceALabel.text, "[1] Pay them off", "labels refilled");
            EqNum(r.FeedRect.offsetMin.y, 312f, "feed shortened again");
        }

        private static void Show_ZeroTicksNoEvents_Hides()
        {
            GameManager gm = NewGame();
            DigestRig r = BuildRig();
            Start(r);
            r.Ui.Show(0, new List<WorldEvent>());
            Check(!r.Ui.IsShowing && !r.Panel.activeSelf, "zero ticks + no events hides the digest");
            r.Ui.Show(0, Events(WorldEventTypes.DealerSold));
            Check(r.Ui.IsShowing, "events only still shows");
            r.Ui.Dismiss();
            r.Ui.Show(3, null);
            Check(r.Ui.IsShowing, "ticks only still shows");
            Eq(r.Rows[0].text, DigestFormat.EmptyEventsLine, "empty feed line unchanged");
        }

        private static void Header_ReactsToEvents()
        {
            GameManager gm = NewGame();
            DigestRig r = BuildRig();
            Start(r);
            string[][] cases =
            {
                new[] { "quiet", "A quiet night in Ashford." , "" },
                new[] { "money", AwayDigestFormat.MoneyLine, WorldEventTypes.Laundered },
                new[] { "rival", AwayDigestFormat.RivalLine, WorldEventTypes.RivalExpand },
                new[] { "trouble", AwayDigestFormat.TroubleLine, WorldEventTypes.CopStop },
                new[] { "jail", AwayDigestFormat.JailLine, WorldEventTypes.Jailed },
                new[] { "tribute", AwayDigestFormat.TributeLine, WorldEventTypes.TributeStalled },
                new[] { "other", AwayDigestFormat.OtherLine, "mystery_event" }
            };
            for (int i = 0; i < cases.Length; i++)
            {
                List<WorldEvent> evs = cases[i][2].Length == 0 ? new List<WorldEvent>() : Events(cases[i][2]);
                r.Ui.Show(5, evs);
                Eq(r.Ui.HeaderLine, cases[i][1], "header " + cases[i][0]);
                Eq(FindText(r, "AWAY_Header").text, cases[i][1], "AWAY_Header node " + cases[i][0]);
            }
            // pending crisis + quiet -> Trouble waited for you in Ashford.
            gm.State.player.pendingCrisisId = "crisis_01";
            r.Ui.Show(5, new List<WorldEvent>());
            Eq(r.Ui.HeaderLine, "Trouble waited for you in Ashford.", "pending crisis + quiet header");
            // pending crisis + money event -> the in-world mood line wins
            r.Ui.Show(5, Events(WorldEventTypes.DealerSold));
            Eq(r.Ui.HeaderLine, AwayDigestFormat.MoneyLine, "mood beats pending-quiet when events exist");
        }

        private static void ShowSaveLoadResult_Overload_AndSuccessFalse()
        {
            GameManager gm = NewGame();
            DigestRig r = BuildRig();
            Start(r);
            SaveLoadResult bad = new SaveLoadResult();
            bad.success = false;
            bad.catchUpTicks = 5;
            r.Ui.Show(bad);
            Check(!r.Ui.IsShowing, "failed load -> hidden");
            SaveLoadResult ok = new SaveLoadResult();
            ok.success = true;
            ok.catchUpTicks = 4;
            ok.catchUpEvents = new List<WorldEvent> { Evt(WorldEventTypes.BankInterest) };
            r.Ui.Show(ok);
            Check(r.Ui.IsShowing, "successful load with catch-up shows");
            Eq(r.Ticks.text, "4 ticks passed", "ticks from SaveLoadResult");
            Check(r.Rows[0].text.IndexOf("Bank interest", StringComparison.Ordinal) >= 0 || r.Rows[0].text.Length > 0, "event row from catch-up");
            Eq(r.Ui.HeaderLine, AwayDigestFormat.MoneyLine, "header from catch-up events");
        }

        private static void ContinueButton_Click_Dismisses()
        {
            GameManager gm = NewGame();
            gm.State.player.pendingCrisisId = "crisis_01";
            DigestRig r = BuildRig();
            Start(r);
            r.Ui.Show(4, new List<WorldEvent>());
            Check(r.Ui.DecisionVisible, "decision visible");
            r.Continue.onClick.Invoke(); // Continue without deciding: closes; the crisis modal takes over in the real scene
            Check(!r.Ui.IsShowing && !r.Panel.activeSelf, "Continue closes the digest");
            Check(gm.PendingCrisisId == "crisis_01", "unresolved crisis stays pending for the CrisisModalUI");
            // Enter also closes while top
            r.Ui.Show(4, new List<WorldEvent>());
            UIScreenStack.ResetPendingClosed();
            SetKey(KeyCode.Return);
            Tick(r);
            Input.Down = null;
            Check(!r.Ui.IsShowing, "Enter closes while top (after Show synced the stack)");
        }

        private static UiTransitionPlayer PlayerOf(GameObject panel) { return panel.GetComponent<UiTransitionPlayer>(); }

        private static void TickPlayer(GameObject panel, float dt)
        {
            Time.unscaledDeltaTime = dt;
            UiTransitionPlayer p = PlayerOf(panel);
            if (p != null) GameObject.Invoke(p, "Update");
            Time.unscaledDeltaTime = 0f;
        }

        private static void UiTransition_Activate_FadesAndScales_UnscaledTime_ThenStops()
        {
            AccessibilityState.CameraBob = true;
            GameManager gm = NewGame();
            DigestRig r = BuildRig();
            Start(r);
            r.Ui.Show(5, new List<WorldEvent>());
            Check(r.Panel.activeSelf, "panel shown");
            CanvasGroup group = r.Panel.GetComponent<CanvasGroup>();
            Check(group != null, "CanvasGroup added lazily on the panel root");
            EqNum(group.alpha, 0f, "alpha starts at 0");
            Check(group.blocksRaycasts && group.interactable, "input stays live while animating");
            Transform card = r.Frame.transform;
            EqNum(card.localScale.x, 0.985f, "card scale starts at 0.985");
            EqNum(card.localScale.y, 0.985f, "card scale y 0.985");
            UiTransitionPlayer p = PlayerOf(r.Panel);
            Check(p != null && p.Playing && p.enabled, "player added, playing, enabled");

            TickPlayer(r.Panel, 0.08f);
            EqNum(group.alpha, 0.875f, "mid alpha = ease-out cubic(0.5) = 0.875");
            EqNum(card.localScale.x, 0.998125f, "mid scale 0.998125");
            Check(p.Playing, "still playing at 0.08 s");

            TickPlayer(r.Panel, 0.08f);
            EqNum(group.alpha, 1f, "alpha 1 at 0.16 s");
            EqNum(card.localScale.x, 1f, "card scale 1 at 0.16 s");
            Check(!p.Playing, "player stopped");
            Check(!p.enabled, "player disabled itself when finished (no per-frame work when idle)");
            Check(group.blocksRaycasts && group.interactable, "raycasts + interactable still on at the end");

            // Further ticks are no-ops (Update with !_playing keeps the player disabled)
            TickPlayer(r.Panel, 0.5f);
            EqNum(group.alpha, 1f, "alpha stays 1");
        }

        private static void UiTransition_Hide_ResetsInstantly_ReopenReplays()
        {
            AccessibilityState.CameraBob = true;
            GameManager gm = NewGame();
            gm.State.player.pendingCrisisId = "crisis_01";
            DigestRig r = BuildRig();
            Start(r);
            r.Ui.Show(5, new List<WorldEvent>());
            TickPlayer(r.Panel, 0.04f);
            CanvasGroup group = r.Panel.GetComponent<CanvasGroup>();
            Check(group.alpha > 0f && group.alpha < 1f, "mid-animation alpha");
            r.Ui.Dismiss();
            Check(!r.Panel.activeSelf, "dismiss hides the panel instantly");
            EqNum(group.alpha, 1f, "Hide resets alpha to 1");
            EqNum(r.Frame.transform.localScale.x, 1f, "Hide resets card scale to 1");
            UiTransitionPlayer p = PlayerOf(r.Panel);
            Check(p != null && !p.Playing && !p.enabled, "Hide stops the player");

            r.Ui.Show(5, new List<WorldEvent>());
            Check(r.Panel.activeSelf, "re-shown");
            EqNum(group.alpha, 0f, "re-opening replays from alpha 0");
            EqNum(r.Frame.transform.localScale.x, 0.985f, "re-opening replays from scale 0.985");
            Check(p.Playing && p.enabled && p.Elapsed == 0f, "player restarted");
            TickPlayer(r.Panel, 0.16f);
            EqNum(group.alpha, 1f, "finishes to alpha 1");
            EqNum(r.Frame.transform.localScale.x, 1f, "finishes to scale 1");
        }

        private static void UiTransition_Activate_AlreadyActive_DoesNotRestart()
        {
            AccessibilityState.CameraBob = true;
            GameManager gm = NewGame();
            DigestRig r = BuildRig();
            Start(r);
            r.Ui.Show(5, new List<WorldEvent>());
            TickPlayer(r.Panel, 0.05f);
            UiTransitionPlayer p = PlayerOf(r.Panel);
            float elapsed = p.Elapsed;
            float alpha = r.Panel.GetComponent<CanvasGroup>().alpha;
            UiTransition.Activate(r.Panel); // already active -> no-op
            Check(p.Playing && p.Elapsed == elapsed, "Activate on an already-active panel does not restart");
            EqNum(r.Panel.GetComponent<CanvasGroup>().alpha, alpha, "alpha unchanged");
            // But Show()/Activate after Dismiss starts a new transition
            r.Ui.Dismiss();
            UiTransition.Activate(r.Panel);
            Check(r.Panel.activeSelf && p.Playing && p.Elapsed == 0f, "hidden -> Activate starts a fresh transition");
        }

        private static void UiTransition_ReducedMotion_Snaps_NoComponentsAdded()
        {
            AccessibilityState.CameraBob = false; // reduced motion proxy: camera bob off
            try
            {
                GameManager gm = NewGame();
                DigestRig r = BuildRig();
                Start(r);
                r.Ui.Show(5, new List<WorldEvent>());
                Check(r.Panel.activeSelf, "panel still shown");
                Check(r.Panel.GetComponent<CanvasGroup>() == null, "no CanvasGroup added in reduced motion");
                Check(PlayerOf(r.Panel) == null, "no player added in reduced motion");
                EqNum(r.Frame.transform.localScale.x, 1f, "card stays at scale 1");
                r.Ui.Dismiss();
                Check(!r.Panel.activeSelf, "dismiss works in reduced motion");
            }
            finally { AccessibilityState.CameraBob = true; }
        }

        private static void UiTransition_CardPicker_Rules()
        {
            // 1. stretched root with a fixed-size *_Frame child -> the frame
            GameObject root1 = new GameObject("TEST_Panel", typeof(RectTransform));
            UiKit.Stretch(UiKit.RectOf(root1));
            Image frame1 = UiKit.MakeSizedImage(root1.transform, "TEST_Frame", UiKit.Round16(), UiKit.Panel, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 800f, 600f, true);
            Check(UiTransition.FindCard(root1) == frame1.transform, "stretched root -> fixed *_Frame child");

            // 2. stretched root with only a stretched *_Frame outline -> null (fade only)
            GameObject root2 = new GameObject("STG_Panel", typeof(RectTransform));
            UiKit.Stretch(UiKit.RectOf(root2));
            UiKit.MakeImage(root2.transform, "STG_Frame", UiKit.Outline16(), UiKit.Line, Vector2.zero, new Vector2(1f, 1f), new Vector2(40f, 40f), new Vector2(-40f, -40f), false);
            Check(UiTransition.FindCard(root2) == null, "stretched root + stretched outline -> null");

            // 3. fixed-size root card with no *_Frame child -> the root itself
            GameObject root3 = new GameObject("CHARTER_Panel", typeof(RectTransform));
            UiKit.Place(UiKit.RectOf(root3), 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 1100f, 660f);
            Check(UiTransition.FindCard(root3) == root3.transform, "fixed-size card root -> itself");

            // 4. *_Card child (inventory card) picked
            GameObject root4 = new GameObject("INV_Panel", typeof(RectTransform));
            UiKit.Stretch(UiKit.RectOf(root4));
            Image card4 = UiKit.MakeSizedImage(root4.transform, "INV_Card", UiKit.Round16(), UiKit.Panel, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 1280f, 820f, true);
            Check(UiTransition.FindCard(root4) == card4.transform, "stretched root -> *_Card child");

            // 5. null-safe
            Check(UiTransition.FindCard(null) == null, "null panel -> null card");
        }

        private static void UiTransition_EdgeToEdgePanel_FadesOnly()
        {
            // Container/Recipe-style panel: full-screen stretched root, only a stretched outline "frame".
            AccessibilityState.CameraBob = true;
            GameObject root = new GameObject("STG_Panel", typeof(RectTransform));
            UiKit.Stretch(UiKit.RectOf(root));
            Image outline = UiKit.MakeImage(root.transform, "STG_Frame", UiKit.Outline16(), UiKit.Line, Vector2.zero, new Vector2(1f, 1f), new Vector2(40f, 40f), new Vector2(-40f, -40f), false);
            root.SetActive(false);
            UiTransition.Activate(root);
            Check(root.activeSelf, "activated");
            CanvasGroup group = root.GetComponent<CanvasGroup>();
            Check(group != null && group.alpha == 0f, "fade starts at 0");
            EqNum(outline.transform.localScale.x, 1f, "stretched outline frame is NOT scaled");
            TickPlayer(root, 0.08f);
            EqNum(group.alpha, 0.875f, "fade mid 0.875");
            EqNum(outline.transform.localScale.x, 1f, "outline still unscaled");
            TickPlayer(root, 0.08f);
            EqNum(group.alpha, 1f, "fade ends at 1");
            Check(PlayerOf(root) != null && !PlayerOf(root).enabled, "player self-disabled");
        }

        private sealed class FakeScreen : IScreen
        {
            public string Id;
            public UILayer L;
            public int Order;
            public bool Open;
            public FakeScreen(string id, UILayer layer, int order) { Id = id; L = layer; Order = order; }
            public string ScreenId { get { return Id; } }
            public UILayer Layer { get { return L; } }
            public bool IsOpen { get { return Open; } }
            public bool BlocksWorldInput { get { return true; } }
            public bool PausesTime { get { return L >= UILayer.Meta; } }
            public UIInputMap InputMap { get { return UIInputMap.UI_Modal; } }
            public int SortOrder { get { return Order; } }
        }
    }
}
