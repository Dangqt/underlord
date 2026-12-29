#if UNITY_EDITOR
// UNITY_EDITOR guard (same as MinimapFormatTests / HudPolishTests): this fixture is engine-free
// source-guard + (in Unity only) reflection runtime checks. Tools/CoreVerifier compiles
// Tests/EditMode/** WITHOUT UNITY_EDITOR, so it is compiled out there; Tools/WarRoomVerifier
// defines UNITY_EDITOR + UNDERLORD_WARROOM_VERIFIER (which excludes the Unity-only runtime block
// that needs a live UnityEngine) and Unity's EditMode Test Runner compile it in.
// UiKit itself lives in UL.UI, which UL.Tests.EditMode does not reference, so the runtime block
// reaches it by reflection and makes no compile-time UL.UI dependency.
//
// IMPORTANT Unity API fact (verified against Unity 6's UnityEngine.UI assembly): legacy
// HorizontalWrapMode only defines Wrap and Overflow — there is NO horizontal Truncate value
// (only VerticalWrapMode has Truncate). So the only horizontal value that keeps a label inside
// its own width is Wrap; vertical containment is VerticalWrapMode.Truncate.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Text-overflow regression guards (Polish &amp; Bugfix Sprint Task 3): legacy uGUI text must
    /// never escape its rect. UiKit.MakeText truncates vertically and wraps horizontally (legacy
    /// uGUI has no horizontal truncate) and only shrinks via explicit BestFit; UiKit.ClampText is
    /// the idempotent repair for prefab/runtime Texts; UiKit.EnsureMask is the idempotent
    /// RectMask2D guard; the confirmed direct offenders stay on Truncate/Wrap; and no file under
    /// Scripts/UI assigns VerticalWrapMode.Overflow / HorizontalWrapMode.Overflow.
    /// </summary>
    [TestFixture]
    public class TextOverflowTests
    {
        private static readonly string[] FixedOffenders =
        {
            "UiKit.cs", "PhoneTabsUI.cs", "MinigameHudController.cs", "MinigameTemplateHud.cs", "CharacterSelectUI.cs"
        };

        // Files under Scripts/UI that this task owns and masks: card / content containers call UiKit.EnsureMask.
        private static readonly string[] MaskedOwnedFiles =
        {
            "PhoneTabsUI.cs", "CharacterSelectUI.cs", "MinigameTemplateHud.cs", "MinigameHudController.cs",
            "ReadingUI.cs", "SettingsUI.cs", "StaffClipboardUI.cs", "CreditsUI.cs", "SaveLoadUI.cs",
            "ConfirmModalUI.cs", "ContactsDossierUI.cs", "VehiclePanelUI.cs", "CharterBoardUI.cs",
            "TributePromptUI.cs", "BustedUI.cs", "SleepSummaryUI.cs", "RecipeBenchUI.cs",
            "ContainerScreenUI.cs", "LoadingScreenUI.cs"
        };

        private static string FindUiDir()
        {
            var starts = new List<string> { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            foreach (string s in starts)
            {
                DirectoryInfo dir = null;
                try { dir = new DirectoryInfo(s); } catch (Exception) { dir = null; }
                for (int up = 0; up < 12 && dir != null; up++, dir = dir.Parent)
                {
                    string a = Path.Combine(dir.FullName, "Assets", "_Project", "Scripts", "UI");
                    if (Directory.Exists(a) && File.Exists(Path.Combine(a, "UiKit.cs"))) return a;
                    string b = Path.Combine(dir.FullName, "game", "Assets", "_Project", "Scripts", "UI");
                    if (Directory.Exists(b) && File.Exists(Path.Combine(b, "UiKit.cs"))) return b;
                }
            }
            return null;
        }

        private static string ReadUi(string file)
        {
            string dir = FindUiDir();
            Assert.IsNotNull(dir, "Scripts/UI folder found from the test working directory");
            string path = Path.Combine(dir, file);
            Assert.IsTrue(File.Exists(path), file + " on disk");
            return File.ReadAllText(path);
        }

        // Drops // and /// comment lines so doc comments that name the forbidden API never trip a guard.
        private static string CodeOnly(string source)
        {
            var sb = new StringBuilder(source.Length);
            using (var reader = new StringReader(source))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string trimmed = line.TrimStart();
                    if (trimmed.StartsWith("//", StringComparison.Ordinal)) continue;
                    sb.AppendLine(line);
                }
            }
            return sb.ToString();
        }

        [Test]
        public void MakeText_Vertical_IsTruncate()
        {
            string code = ReadUi("UiKit.cs");
            Assert.IsTrue(code.Contains("text.verticalOverflow = VerticalWrapMode.Truncate;"), "UiKit.MakeText vertical Truncate");
        }

        [Test]
        public void MakeText_Horizontal_IsWrap_NeverOverflow()
        {
            // Legacy uGUI HorizontalWrapMode has NO Truncate member (Wrap/Overflow only; csc
            // CS0117 against the real Unity 6000.7 ref assemblies) — Wrap is the only value that
            // keeps text inside its width, so both wrap modes land on Wrap + vertical Truncate.
            string code = ReadUi("UiKit.cs");
            Assert.IsTrue(code.Contains("text.horizontalOverflow = HorizontalWrapMode.Wrap;"), "UiKit.MakeText horizontal Wrap");
            Assert.IsFalse(Regex.IsMatch(code, @"\.\s*(vertical|horizontal)Overflow\s*=\s*(Vertical|Horizontal)WrapMode\s*\.\s*Overflow"), "UiKit.MakeText never assigns Overflow");
        }

        [Test]
        public void MakeText_NeverRaycastTarget()
        {
            Assert.IsTrue(ReadUi("UiKit.cs").Contains("text.raycastTarget = false;"), "UiKit.MakeText never a raycast target");
        }

        [Test]
        public void MakeText_Signature_KeepsOldParams_AddsOptionalBestFit()
        {
            string code = ReadUi("UiKit.cs");
            Assert.IsTrue(code.Contains("public static Text MakeText(Transform parent, string name, string content, int fontSize, Color color, bool bold, TextAnchor alignment,"), "MakeText head unchanged");
            Assert.IsTrue(code.Contains("float ax, float ay, float px, float py, float x, float y, float w, float h, bool wrap = false, bool bestFit = false)"), "MakeText gains optional bool bestFit = false, nothing renamed/removed");
        }

        [Test]
        public void MakeText_BestFit_OffByDefault_MinTenMaxFontSize()
        {
            string code = ReadUi("UiKit.cs");
            Assert.IsTrue(code.Contains("public const int BestFitMinSize = 10;"), "BestFitMinSize = 10");
            Assert.IsTrue(code.Contains("text.resizeTextForBestFit = true;"), "bestFit enables resizeTextForBestFit");
            Assert.IsTrue(code.Contains("text.resizeTextMaxSize = fontSize;"), "bestFit max = authored fontSize");
            Assert.IsTrue(code.Contains("text.resizeTextForBestFit = false;"), "default path explicitly disables BestFit");
        }

        [Test]
        public void ClampText_Exists_AndNullGuards()
        {
            string code = ReadUi("UiKit.cs");
            Assert.IsTrue(code.Contains("public static void ClampText(Text text)"), "UiKit.ClampText(Text) exists");
            Assert.IsTrue(code.Contains("if (text == null) return;"), "ClampText null-guards (idempotent-safe)");
        }

        [Test]
        public void ClampText_ForcesWrapAndTruncate()
        {
            string code = ReadUi("UiKit.cs");
            Assert.IsTrue(code.Contains("text.horizontalOverflow = HorizontalWrapMode.Wrap;"), "ClampText horizontal Wrap (Overflow becomes Wrap; no horizontal Truncate in API)");
            Assert.IsTrue(code.Contains("text.verticalOverflow = VerticalWrapMode.Truncate;"), "ClampText vertical Truncate");
        }

        [Test]
        public void SourceGuard_NoOverflowAssignment_AnywhereInScriptsUI()
        {
            string dir = FindUiDir();
            Assert.IsNotNull(dir, "Scripts/UI folder found");
            var offenders = new StringBuilder();
            foreach (string path in Directory.GetFiles(dir, "*.cs"))
            {
                string code = File.ReadAllText(path);
                var rx = new Regex(@"\.\s*(vertical|horizontal)Overflow\s*=\s*(Vertical|Horizontal)WrapMode\s*\.\s*Overflow");
                foreach (Match m in rx.Matches(code))
                    offenders.Append(Path.GetFileName(path)).Append(": ").Append(m.Value).Append("; ");
            }
            Assert.AreEqual("", offenders.ToString(), "zero Overflow assignments under Scripts/UI");
        }

        [Test]
        public void Offender_PhoneTabsUI_TruncateVerticalWrapHorizontal()
        {
            string code = ReadUi("PhoneTabsUI.cs");
            Assert.IsTrue(code.Contains("text.verticalOverflow = VerticalWrapMode.Truncate;"), "PhoneTabsUI vertical Truncate");
            Assert.IsTrue(code.Contains("text.horizontalOverflow = HorizontalWrapMode.Wrap;"), "PhoneTabsUI horizontal Wrap (page body)");
        }

        [Test]
        public void Offender_MinigameHudController_FlavourClamped()
        {
            string code = ReadUi("MinigameHudController.cs");
            Assert.IsTrue(code.Contains("t.horizontalOverflow = HorizontalWrapMode.Wrap;"), "MinigameHudController flavour horizontal Wrap");
            Assert.IsTrue(code.Contains("t.verticalOverflow = VerticalWrapMode.Truncate;"), "MinigameHudController flavour vertical Truncate");
        }

        [Test]
        public void Offender_MinigameTemplateHud_ClampedBestFitOff()
        {
            string code = ReadUi("MinigameTemplateHud.cs");
            Assert.IsTrue(code.Contains("text.horizontalOverflow = HorizontalWrapMode.Wrap;"), "MinigameTemplateHud horizontal Wrap");
            Assert.IsTrue(code.Contains("text.verticalOverflow = VerticalWrapMode.Truncate;"), "MinigameTemplateHud vertical Truncate");
            Assert.IsTrue(code.Contains("text.resizeTextForBestFit = false;"), "MinigameTemplateHud BestFit stays off");
        }

        [Test]
        public void Offender_CharacterSelectUI_Clamped()
        {
            string code = ReadUi("CharacterSelectUI.cs");
            Assert.IsTrue(code.Contains("text.horizontalOverflow = HorizontalWrapMode.Wrap;"), "CharacterSelectUI horizontal Wrap");
            Assert.IsTrue(code.Contains("text.verticalOverflow = VerticalWrapMode.Truncate;"), "CharacterSelectUI vertical Truncate");
        }

        [Test]
        public void EnsureMask_Helper_IsIdempotent()
        {
            string kit = ReadUi("UiKit.cs");
            Assert.IsTrue(kit.Contains("public static RectMask2D EnsureMask(GameObject go)"), "UiKit.EnsureMask(GameObject) helper");
            Assert.IsTrue(kit.Contains("RectMask2D mask = go.GetComponent<RectMask2D>();"), "EnsureMask reuses an existing mask");
            Assert.IsTrue(kit.Contains("if (mask == null) mask = go.AddComponent<RectMask2D>();"), "EnsureMask adds only when missing");
        }

        [Test]
        public void EnsureMask_UsedOnContentContainers()
        {
            Assert.IsTrue(ReadUi("PhoneTabsUI.cs").Contains("EnsureMask("), "PhoneTabsUI masks its strip/card");
            Assert.IsTrue(ReadUi("CharacterSelectUI.cs").Contains("EnsureMask("), "CharacterSelectUI masks frame/detail card");
            Assert.IsTrue(ReadUi("MinigameTemplateHud.cs").Contains("EnsureMask("), "MinigameTemplateHud masks DEF_Panel");
            Assert.IsTrue(ReadUi("MinigameHudController.cs").Contains("EnsureMask("), "MinigameHudController masks the flavour panel");
        }

        [Test]
        public void MaskOn_PhoneTabs_MasksRuntimeStrip_AndWiredStrip()
        {
            string code = ReadUi("PhoneTabsUI.cs");
            Assert.IsTrue(code.Contains("stripRoot = tabs;\n            UiKit.EnsureMask(tabs);"), "runtime PHONE_Tabs strip (380x600) masked on build");
            Assert.IsTrue(code.Contains("if (stripRoot != null) UiKit.EnsureMask(stripRoot);"), "wired/prefab strip masked in EnsureStrip (idempotent)");
            Assert.IsFalse(code.Contains("UiKit.EnsureMask(root)"), "never masks the phone root");
        }

        [Test]
        public void MaskOn_CharacterSelect_MasksCardAndColumns()
        {
            string code = ReadUi("CharacterSelectUI.cs");
            Assert.IsTrue(code.Contains("UiKit.EnsureMask(frameImage);"), "CSEL_Frame card masked before children are added");
            Assert.IsTrue(code.Contains("columns[c] = col;\n                UiKit.EnsureMask(col);"), "each CSEL_Col family column masked");
            Assert.IsFalse(code.Contains("UiKit.EnsureMask(panel)"), "never masks the full-screen CSEL_Panel root");
        }

        [Test]
        public void MaskOn_MinigameTemplateHud_MasksDefPanel()
        {
            string code = ReadUi("MinigameTemplateHud.cs");
            Assert.IsTrue(code.Contains("_panel = panel;\n            UiKit.EnsureMask(panel.gameObject);"), "DEF_Panel (760x184) masked");
        }

        [Test]
        public void MaskOn_NamedCards_MaskCallsPresent()
        {
            Assert.IsTrue(ReadUi("SettingsUI.cs").Contains("UiKit.EnsureMask(_frameImage);"), "SettingsUI card masked");
            Assert.IsTrue(ReadUi("StaffClipboardUI.cs").Contains("UiKit.EnsureMask(_frameImage);"), "StaffClipboardUI card masked");
            Assert.IsTrue(ReadUi("CreditsUI.cs").Contains("UiKit.EnsureMask(_frameImage);"), "CreditsUI card masked");
            Assert.IsTrue(ReadUi("SaveLoadUI.cs").Contains("UiKit.EnsureMask(frame);"), "SaveLoadUI card masked");
            Assert.IsTrue(ReadUi("ConfirmModalUI.cs").Contains("UiKit.EnsureMask(frame);"), "ConfirmModalUI card masked");
            Assert.IsTrue(ReadUi("LoadingScreenUI.cs").Contains("UiKit.EnsureMask(p.panel);"), "LoadingScreenUI card masked");
            Assert.IsTrue(ReadUi("RecipeBenchUI.cs").Contains("UiKit.EnsureMask(cellBg);"), "RecipeBenchUI slot cells masked");
            Assert.IsTrue(ReadUi("ContainerScreenUI.cs").Contains("UiKit.EnsureMask(detail);"), "ContainerScreenUI detail pane masked");
            Assert.IsTrue(ReadUi("ContainerScreenUI.cs").Contains("UiKit.EnsureMask(bg);"), "ContainerScreenUI slot cells masked");
            Assert.IsTrue(ReadUi("ContactsDossierUI.cs").Contains("UiKit.EnsureMask(bg);"), "ContactsDossierUI card masked");
            Assert.IsTrue(ReadUi("VehiclePanelUI.cs").Contains("UiKit.EnsureMask(bg);"), "VehiclePanelUI card masked");
            Assert.IsTrue(ReadUi("CharterBoardUI.cs").Contains("UiKit.EnsureMask(bg);"), "CharterBoardUI card masked");
            Assert.IsTrue(ReadUi("TributePromptUI.cs").Contains("UiKit.EnsureMask(_panel);"), "TributePromptUI card masked");
            Assert.IsTrue(ReadUi("BustedUI.cs").Contains("UiKit.EnsureMask(_panel);"), "BustedUI card masked");
            Assert.IsTrue(ReadUi("SleepSummaryUI.cs").Contains("UiKit.EnsureMask(_panel);"), "SleepSummaryUI card masked");
        }

        [Test]
        public void ClampText_DoesNotTouchTypographyOrLayout()
        {
            string body = CodeOnly(ReadUi("UiKit.cs"));
            int at = body.IndexOf("public static void ClampText(Text text)", StringComparison.Ordinal);
            int end = body.IndexOf("\n        }", at, StringComparison.Ordinal);
            string clamp = body.Substring(at, end - at);
            foreach (string forbidden in new[] { "fontSize", "font ", "color", "alignment", "lineSpacing", "rectTransform", "sizeDelta", "resizeText" })
                Assert.IsFalse(clamp.Contains(forbidden), "ClampText leaves " + forbidden.Trim() + " alone");
            Assert.IsTrue(clamp.Contains("raycastTarget = false"), "ClampText turns raycastTarget off");
        }

        [Test]
        public void OwnedFiles_BestFit_OnlyWhereAuthored()
        {
            // BestFit stays off by default in every owned file; direct offenders never enable it.
            foreach (string f in new[] { "PhoneTabsUI.cs", "MinigameHudController.cs", "MinigameTemplateHud.cs", "CharacterSelectUI.cs" })
            {
                string code = ReadUi(f);
                Assert.IsFalse(code.Contains("resizeTextForBestFit = true"), f + " keeps BestFit off");
            }
            string kit = ReadUi("UiKit.cs");
            Assert.IsTrue(kit.Contains("bool wrap = false, bool bestFit = false"), "bestFit defaults to false");
        }

        [Test]
        public void FixedOffenders_List_CoversTheConfirmedFive()
        {
            Assert.AreEqual(5, FixedOffenders.Length, "five confirmed Overflow sites (UiKit + 4 direct)");
            foreach (string f in FixedOffenders)
                Assert.IsTrue(File.Exists(Path.Combine(FindUiDir(), f)), f + " exists");
        }

#if !UNDERLORD_WARROOM_VERIFIER
        // ---- Unity-only runtime checks (live UnityEngine + UL.UI assembly; reflection, no asmdef ref).
        // Excluded in Tools/WarRoomVerifier (engine-free) via UNDERLORD_WARROOM_VERIFIER.

        private static Type LoadUiKitType()
        {
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (a.GetName().Name == "UL.UI")
                {
                    Type t = a.GetType("Underlord.UI.UiKit");
                    if (t != null) return t;
                }
            }
            Assembly loaded = null;
            try { loaded = Assembly.Load("UL.UI"); } catch (Exception) { loaded = null; }
            return loaded != null ? loaded.GetType("Underlord.UI.UiKit") : null;
        }

        private static object CallMakeText(Type kit, UnityEngine.Transform parent, bool wrap, bool bestFit, int fontSize)
        {
            MethodInfo m = kit.GetMethod("MakeText", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(m, "UiKit.MakeText found by reflection (signature compiles)");
            object[] args = new object[]
            {
                parent, "T_TextOverflowProbe", "probe", fontSize,
                UnityEngine.Color.white, false, UnityEngine.TextAnchor.UpperLeft,
                0f, 0f, 0f, 0f, 0f, 0f, 200f, 40f, wrap, bestFit
            };
            return m.Invoke(null, args);
        }

        private static string Prop(object target, string name)
        {
            PropertyInfo p = target.GetType().GetProperty(name);
            Assert.IsNotNull(p, "Text." + name + " readable");
            object v = p.GetValue(target, null);
            return v == null ? "<null>" : v.ToString();
        }

        private static void PropSet(object target, string name, object value)
        {
            PropertyInfo p = target.GetType().GetProperty(name);
            Assert.IsNotNull(p, "Text." + name + " writable");
            p.SetValue(target, value, null);
        }

        [Test]
        public void Runtime_MakeText_WrapAndTruncateModes()
        {
            Type kit = LoadUiKitType();
            if (kit == null) Assert.Inconclusive("UL.UI assembly not loaded in this test domain");
            var go = new UnityEngine.GameObject("T_TextOverflowRoot");
            try
            {
                object wrapped = CallMakeText(kit, go.transform, true, false, 20);
                Assert.AreEqual("Wrap", Prop(wrapped, "horizontalOverflow"), "wrap=true -> Horizontal Wrap");
                Assert.AreEqual("Truncate", Prop(wrapped, "verticalOverflow"), "wrap=true -> Vertical Truncate");
                Assert.AreEqual("False", Prop(wrapped, "resizeTextForBestFit"), "BestFit off by default");
                Assert.AreEqual("False", Prop(wrapped, "raycastTarget"), "never a raycast target");

                // Legacy HorizontalWrapMode has no Truncate: wrap=false is also Wrap (never Overflow).
                object single = CallMakeText(kit, go.transform, false, false, 20);
                Assert.AreEqual("Wrap", Prop(single, "horizontalOverflow"), "wrap=false -> Horizontal Wrap (never Overflow)");
                Assert.AreEqual("Truncate", Prop(single, "verticalOverflow"), "wrap=false -> Vertical Truncate");
                Assert.AreEqual("False", Prop(single, "resizeTextForBestFit"), "wrap=false keeps BestFit off");

                object fitted = CallMakeText(kit, go.transform, false, true, 24);
                Assert.AreEqual("True", Prop(fitted, "resizeTextForBestFit"), "bestFit=true enables BestFit");
                Assert.AreEqual("24", Prop(fitted, "resizeTextMaxSize"), "BestFit max = fontSize");
                Assert.AreEqual("10", Prop(fitted, "resizeTextMinSize"), "BestFit min = 10");
                Assert.AreEqual("Truncate", Prop(fitted, "verticalOverflow"), "bestFit still Truncate vertically");

                object tiny = CallMakeText(kit, go.transform, false, true, 8);
                Assert.AreEqual("8", Prop(tiny, "resizeTextMinSize"), "BestFit min never exceeds a tiny fontSize");
                Assert.AreEqual("8", Prop(tiny, "resizeTextMaxSize"), "BestFit max stays the authored size");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void Runtime_ClampText_IsIdempotent()
        {
            Type kit = LoadUiKitType();
            if (kit == null) Assert.Inconclusive("UL.UI assembly not loaded in this test domain");
            MethodInfo clamp = kit.GetMethod("ClampText", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(clamp, "UiKit.ClampText found by reflection");
            var go = new UnityEngine.GameObject("T_TextOverflowRoot");
            try
            {
                object text = CallMakeText(kit, go.transform, false, false, 20);
                // Dirty the Text with Overflow vertically + raycast target on.
                PropertyInfo v = text.GetType().GetProperty("verticalOverflow");
                v.SetValue(text, Enum.Parse(v.PropertyType, "Overflow"), null);
                Assert.AreEqual("Overflow", Prop(text, "verticalOverflow"), "probe started on Overflow");
                PropSet(text, "raycastTarget", true);
                for (int i = 0; i < 3; i++)
                {
                    clamp.Invoke(null, new object[] { text });
                    Assert.AreEqual("Truncate", Prop(text, "verticalOverflow"), "ClampText pass " + i + " vertical Truncate");
                    Assert.AreEqual("Wrap", Prop(text, "horizontalOverflow"), "ClampText pass " + i + " horizontal Wrap");
                    Assert.AreEqual("False", Prop(text, "raycastTarget"), "ClampText pass " + i + " raycastTarget false");
                }
                clamp.Invoke(null, new object[] { null }); // null-safe, no throw
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        // Reflection-only (no compile-time UnityEngine.UI reference needed in UL.Tests.EditMode).
        private static UnityEngine.Component InvokeEnsureMask(Type kit, UnityEngine.GameObject go)
        {
            foreach (MethodInfo m in kit.GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                if (m.Name != "EnsureMask") continue;
                ParameterInfo[] ps = m.GetParameters();
                if (ps.Length == 1 && ps[0].ParameterType == typeof(UnityEngine.GameObject))
                    return (UnityEngine.Component)m.Invoke(null, new object[] { go });
            }
            Assert.Fail("UiKit.EnsureMask(GameObject) not found");
            return null;
        }

        private static int CountRectMask2D(UnityEngine.GameObject go)
        {
            int n = 0;
            foreach (UnityEngine.Component c in go.GetComponents<UnityEngine.Component>())
                if (c != null && c.GetType().Name == "RectMask2D") n++;
            return n;
        }

        [Test]
        public void Runtime_EnsureMask_IsIdempotent_RectMask2D()
        {
            Type kit = LoadUiKitType();
            if (kit == null) Assert.Inconclusive("UL.UI assembly not loaded in this test domain");
            var go = new UnityEngine.GameObject("T_TextOverflowMask");
            go.AddComponent<UnityEngine.RectTransform>();
            try
            {
                UnityEngine.Component a = InvokeEnsureMask(kit, go);
                UnityEngine.Component b = InvokeEnsureMask(kit, go);
                Assert.IsNotNull(a, "EnsureMask returns a RectMask2D component");
                Assert.AreEqual("RectMask2D", a.GetType().Name, "component type is RectMask2D");
                Assert.AreSame(a, b, "EnsureMask is idempotent (same instance)");
                Assert.AreEqual(1, CountRectMask2D(go), "exactly one RectMask2D on the container");
                Assert.IsNull(InvokeEnsureMask(kit, null), "EnsureMask(null) is null-safe");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
#endif
    }
}
#endif
