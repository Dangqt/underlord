#if UNITY_EDITOR
// UNITY_EDITOR guard (same as SettingsFormatTests): CreditsFormat lives in
// Scripts/Gameplay/Economy/CreditsFormat.cs (namespace Underlord.UI, assembly UL.Gameplay, BCL only).
// Tools/CoreVerifier compiles Tests/EditMode/** engine-free WITHOUT the gameplay assembly, so this file
// is compiled out there; Unity's EditMode assembly references UL.Gameplay, so the fixture runs in
// Unity's Test Runner (and in the Lux Phase 4 harness via the NUnit shim).
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>Pure tests for the Phase 4 Credits screen copy (CreditsFormat; mirrors CREDITS.md).</summary>
    [TestFixture]
    public class CreditsFormatTests
    {
        private static CreditsSection Section(string title)
        {
            CreditsSection[] sections = CreditsFormat.Sections();
            for (int i = 0; i < sections.Length; i++)
            {
                if (sections[i].Title == title) return sections[i];
            }
            return null;
        }

        private static string Join(string[] lines)
        {
            return string.Join("\n", lines);
        }

        private static void AssertStrings(string[] expected, string[] actual, string what)
        {
            Assert.AreEqual(expected.Length, actual.Length, what + " length");
            for (int i = 0; i < expected.Length; i++) Assert.AreEqual(expected[i], actual[i], what + " [" + i + "]");
        }

        [Test]
        public void Sections_AllPresentInOrder()
        {
            CreditsSection[] sections = CreditsFormat.Sections();
            Assert.AreEqual(CreditsFormat.SectionCount, sections.Length);
            Assert.AreEqual(CreditsFormat.SectionCount, 7);
            string[] titles = new string[sections.Length];
            for (int i = 0; i < sections.Length; i++) titles[i] = sections[i].Title;
            AssertStrings(new[]
            {
                "UNDERLORD", "TEAM", "ENGINE", "TEXTURES", "FONTS & SHADERS", "OPEN SOURCE", "TOOLS"
            }, titles, "section order");
            for (int i = 0; i < sections.Length; i++)
            {
                Assert.AreEqual(sections[i].Title.ToUpperInvariant(), sections[i].Title, "section title upper case: " + sections[i].Title);
                Assert.IsNotNull(sections[i].Lines);
                Assert.GreaterOrEqual(sections[i].Lines.Length, 1, "section has lines: " + sections[i].Title);
            }
        }

        [Test]
        public void Lines_AreSingleLine_AndWithin64Chars()
        {
            CreditsSection[] sections = CreditsFormat.Sections();
            int total = 0;
            for (int s = 0; s < sections.Length; s++)
            {
                for (int i = 0; i < sections[s].Lines.Length; i++)
                {
                    string line = sections[s].Lines[i];
                    total++;
                    Assert.IsNotNull(line);
                    Assert.GreaterOrEqual(line.Length, 1, "non-empty line in " + sections[s].Title);
                    Assert.LessOrEqual(line.Length, CreditsFormat.MaxLineLength, "line <= 64 chars: " + line);
                    Assert.AreEqual(line.Trim(), line, "trimmed: " + line);
                    Assert.IsFalse(line.IndexOf('\n') >= 0 || line.IndexOf('\r') >= 0, "single line: " + line);
                }
            }
            Assert.GreaterOrEqual(total, 25);
        }

        [Test]
        public void TitleAndHint_WithinBudget()
        {
            Assert.AreEqual("CREDITS", CreditsFormat.Title);
            Assert.AreEqual("[Esc] Back · [Enter] Close", CreditsFormat.Hint);
            Assert.LessOrEqual(CreditsFormat.Hint.Length, 48, "hint <= 48 chars");
            Assert.IsTrue(CreditsFormat.Hint.Contains("Esc"));
            Assert.IsTrue(CreditsFormat.Hint.Contains("Enter"));
            Assert.LessOrEqual(CreditsFormat.GameTitle.Length, CreditsFormat.MaxLineLength);
        }

        [Test]
        public void Textures_ListAllTenAmbientCgSurfaces()
        {
            Assert.AreEqual(10, CreditsFormat.SurfaceNames.Length);
            Assert.AreEqual(10, CreditsFormat.Surfaces.Length);
            string textures = Join(Section("TEXTURES").Lines);
            for (int i = 0; i < CreditsFormat.SurfaceNames.Length; i++)
            {
                Assert.IsTrue(textures.Contains(CreditsFormat.SurfaceNames[i]), "surface listed: " + CreditsFormat.SurfaceNames[i]);
                Assert.IsTrue(CreditsFormat.Surfaces[i].Contains(CreditsFormat.SurfaceNames[i]), "surface line names: " + CreditsFormat.SurfaceNames[i]);
                Assert.IsTrue(CreditsFormat.Surfaces[i].Contains("ambientCG"), "surface line cites ambientCG: " + CreditsFormat.Surfaces[i]);
            }
            AssertStrings(new[]
            {
                "Stucco", "Brick", "Wood", "Corrugated", "MetalRust", "Asphalt", "Sidewalk", "DustGround", "Siding", "RoofShingle"
            }, CreditsFormat.SurfaceNames, "surface names");
            Assert.IsTrue(CreditsFormat.Surfaces[0].Contains("Plaster001"));
            Assert.IsTrue(CreditsFormat.Surfaces[1].Contains("Bricks105"));
            Assert.IsTrue(CreditsFormat.Surfaces[2].Contains("Planks037A"));
            Assert.IsTrue(CreditsFormat.Surfaces[3].Contains("CorrugatedSteel009"));
            Assert.IsTrue(CreditsFormat.Surfaces[4].Contains("Rust009"));
            Assert.IsTrue(CreditsFormat.Surfaces[5].Contains("Asphalt031"));
            Assert.IsTrue(CreditsFormat.Surfaces[6].Contains("Concrete034"));
            Assert.IsTrue(CreditsFormat.Surfaces[7].Contains("Ground106"));
            Assert.IsTrue(CreditsFormat.Surfaces[8].Contains("WoodSiding008"));
            Assert.IsTrue(CreditsFormat.Surfaces[9].Contains("RoofingTiles013A"));
        }

        [Test]
        public void Textures_CarryTheCc0Attribution()
        {
            string textures = Join(Section("TEXTURES").Lines);
            Assert.IsTrue(textures.Contains("ambientCG"));
            Assert.IsTrue(textures.Contains("CC0 1.0 Universal"));
            Assert.IsTrue(textures.Contains("public domain"));
            Assert.IsTrue(textures.Contains("cc0_sources.json"));
        }

        [Test]
        public void Team_ListsEveryNamedMemberAndCraft()
        {
            string team = Join(Section("TEAM").Lines);
            string[] names = { "Sal", "Rocco", "Frankie", "Nadia", "Mika", "Ada", "Juno", "Theo", "Lux", "Dom", "PM" };
            for (int i = 0; i < names.Length; i++)
            {
                Assert.IsTrue(team.Contains(names[i] + " — "), "team credits mention " + names[i]);
            }
            Assert.AreEqual(names.Length, CreditsFormat.Team.Length);
            Assert.IsTrue(team.Contains("Core"));
            Assert.IsTrue(team.Contains("Gameplay"));
            Assert.IsTrue(team.Contains("QA"));
            Assert.IsTrue(team.Contains("Character art"));
            Assert.IsTrue(team.Contains("Procedural characters"));
            Assert.IsTrue(team.Contains("Production"));
            Assert.IsTrue(team.Contains("Direction"));
        }

        [Test]
        public void Engine_FontsAndPackages_AreCited()
        {
            string engine = Join(Section("ENGINE").Lines);
            Assert.IsTrue(engine.Contains("Unity 6 LTS"));
            Assert.IsTrue(engine.Contains("Universal Render Pipeline"));
            Assert.IsTrue(engine.Contains("uGUI"));

            string fonts = Join(Section("FONTS & SHADERS").Lines);
            Assert.IsTrue(fonts.Contains("LegacyRuntime"));
            Assert.IsTrue(fonts.Contains("URP"));

            string packages = Join(Section("OPEN SOURCE").Lines);
            Assert.IsTrue(packages.Contains("com.unity.inputsystem"));
            Assert.IsTrue(packages.Contains("com.unity.ugui"));
            Assert.IsTrue(packages.Contains("com.unity.render-pipelines.universal"));
            Assert.IsTrue(packages.Contains("com.unity.test-framework"));
            Assert.IsTrue(packages.Contains("Unity Companion License"));
            Assert.AreEqual(4, CreditsFormat.Packages.Length);

            string tools = Join(Section("TOOLS").Lines);
            Assert.IsTrue(tools.Contains("Blender"));
            Assert.IsTrue(tools.Contains("Python/PIL"));
            Assert.IsTrue(tools.Contains("MIT-CMU"));
        }

        [Test]
        public void FlatLines_HeadingsThenBody_MatchesSections()
        {
            CreditsSection[] sections = CreditsFormat.Sections();
            CreditsLine[] flat = CreditsFormat.BuildLines();
            int expected = 0;
            for (int i = 0; i < sections.Length; i++) expected += 1 + sections[i].Lines.Length;
            Assert.AreEqual(expected, flat.Length);
            Assert.AreEqual(flat.Length, CreditsFormat.TotalLines());
            Assert.AreEqual("UNDERLORD", flat[0].Text);
            Assert.IsTrue(flat[0].Heading);
            Assert.IsFalse(flat[1].Heading);
            int index = 0;
            for (int s = 0; s < sections.Length; s++)
            {
                Assert.IsTrue(flat[index].Heading, "heading flag at " + index);
                Assert.AreEqual(sections[s].Title, flat[index].Text);
                index++;
                for (int i = 0; i < sections[s].Lines.Length; i++)
                {
                    Assert.IsFalse(flat[index].Heading);
                    Assert.AreEqual(sections[s].Lines[i], flat[index].Text);
                    index++;
                }
            }
            Assert.AreEqual(flat.Length, index);
        }

        [Test]
        public void Scroll_MaxAndClamp_AndPageText()
        {
            Assert.AreEqual(39, CreditsFormat.MaxScroll(16, 55));
            Assert.AreEqual(0, CreditsFormat.MaxScroll(16, 10));
            Assert.AreEqual(0, CreditsFormat.MaxScroll(16, 16));
            Assert.AreEqual(0, CreditsFormat.ClampScroll(-5, 16, 55));
            Assert.AreEqual(39, CreditsFormat.ClampScroll(999, 16, 55));
            Assert.AreEqual(12, CreditsFormat.ClampScroll(12, 16, 55));
            Assert.AreEqual("1–16 / 55", CreditsFormat.PageText(0, 16, 55));
            Assert.AreEqual("40–55 / 55", CreditsFormat.PageText(39, 16, 55));
            Assert.AreEqual("1–10 / 10", CreditsFormat.PageText(99, 16, 10));
            Assert.AreEqual("", CreditsFormat.PageText(0, 16, 0));
        }
    }
}
#endif
