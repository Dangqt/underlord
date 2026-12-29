using System;
using System.Collections.Generic;

namespace Underlord.UI
{
    /// <summary>One credits section: a heading plus its body lines (display order).</summary>
    public sealed class CreditsSection
    {
        public string Title = "";
        public string[] Lines = new string[0];
    }

    /// <summary>One flat display line of the Credits screen: heading lines are amber bold, body lines cream.</summary>
    public sealed class CreditsLine
    {
        public string Text = "";
        public bool Heading;
    }

    /// <summary>
    /// Pure copy for the Phase 4 Credits screen (CreditsUI): the team, engine, CC0 texture attributions,
    /// fonts/shaders, Unity packages (from game/Packages/manifest.json) and asset-authoring tools.
    /// Mirrors CREDITS.md (repo root — the source document) and docs/art/textures/cc0_sources.json:
    /// the 10 ambientCG CC0 surface sets and their asset ids are listed one per line.
    ///
    /// Contract (checked by Tests/EditMode/CreditsFormatTests.cs): section titles are UPPER CASE, every
    /// line is single-line and at most MaxLineLength (64) characters, every section has at least one line,
    /// Hint is at most 48 characters ("[Esc/Enter] close"), and the attributions (ambientCG, CC0 1.0, Unity, all 10 surface
    /// names, the team names) are present. Pure BCL, no UnityEngine, no file IO.
    /// </summary>
    public static class CreditsFormat
    {
        public const string Title = "CREDITS";
        /// <summary>Footer hint: 17 chars (&lt;= 48 budget). Both keys close the panel and return to the screen below.</summary>
        public const string Hint = "[Esc/Enter] close";
        public const string GameTitle = "UNDERLORD · a Heartland crime story";
        public const int MaxLineLength = 64;
        public const int SectionCount = 7;

        // ---- section titles ----
        public const string SectionGame = "UNDERLORD";
        public const string SectionTeam = "TEAM";
        public const string SectionEngine = "ENGINE";
        public const string SectionTextures = "TEXTURES";
        public const string SectionFonts = "FONTS & SHADERS";
        public const string SectionPackages = "OPEN SOURCE";
        public const string SectionTools = "TOOLS";

        /// <summary>The 10 ambientCG CC0 surface sets (name — ambientCG asset id), one line each.</summary>
        public static readonly string[] Surfaces =
        {
            "Stucco — ambientCG Plaster001",
            "Brick — ambientCG Bricks105",
            "Wood — ambientCG Planks037A",
            "Corrugated — ambientCG CorrugatedSteel009",
            "MetalRust — ambientCG Rust009",
            "Asphalt — ambientCG Asphalt031",
            "Sidewalk — ambientCG Concrete034",
            "DustGround — ambientCG Ground106",
            "Siding — ambientCG WoodSiding008",
            "RoofShingle — ambientCG RoofingTiles013A"
        };

        /// <summary>The 10 surface short names (Stucco .. RoofShingle) in attribution order.</summary>
        public static readonly string[] SurfaceNames =
        {
            "Stucco", "Brick", "Wood", "Corrugated", "MetalRust",
            "Asphalt", "Sidewalk", "DustGround", "Siding", "RoofShingle"
        };

        /// <summary>The team credits (name — craft) in board order, one line each.</summary>
        public static readonly string[] Team =
        {
            "Sal — Core systems, save and data contracts",
            "Rocco — Gameplay, player, interaction and mixing",
            "Frankie — AI, city runtime, spawners and travel",
            "Nadia — Narrative, HUD spec and UI copy",
            "Mika — Art, levels, prefabs, lighting and audio",
            "Ada — QA and review",
            "Juno — Character art and the icon set",
            "Theo — Procedural characters",
            "Lux — Nameplates, labels and UI screens",
            "Dom — Production, docs and board",
            "PM — Direction, plan and gates"
        };

        /// <summary>The Unity packages listed from game/Packages/manifest.json (open-source note).</summary>
        public static readonly string[] Packages =
        {
            "com.unity.inputsystem 6.7.0 · com.unity.ugui 2.7.0",
            "com.unity.render-pipelines.universal 17.7.0 · Timeline 6.7.0",
            "com.unity.2d.sprite 1.0.0 · com.unity.test-framework 1.9.0",
            "Unity packages © Unity Technologies — Unity Companion License."
        };

        private static readonly string[] EngineLines =
        {
            "Unity 6 LTS (6000.7.1f1) · Universal Render Pipeline 17.7.0",
            "Legacy uGUI (Text / Image / Button) — no TextMeshPro.",
            "Built for macOS; Unity targets Windows and Linux too."
        };

        private static readonly string[] FontShaderLines =
        {
            "Fonts: Unity built-in LegacyRuntime (Arial fallback).",
            "Shaders: Unity URP Lit / Simple Lit / Emission materials.",
            "Sprites: project-drawn SVG icons rasterized to 64 px PNG."
        };

        private static readonly string[] ToolLines =
        {
            "Blender (GPL) · Python/PIL (MIT-CMU)",
            "Unity 6000.7.1f1 — asset authoring (not shipped)."
        };

        private static readonly string[] GameLines =
        {
            "UNDERLORD · a Heartland crime story",
            "Built by the UNDERLORD AI team on Unity 6 LTS.",
            "Thank you for playing."
        };

        private static readonly string[] TextureIntro =
        {
            "Surface PBR sets — ambientCG, CC0 1.0 Universal (public domain)",
            "Converted to 512 px PBR tiles under Art/Textures/Proc/",
        };

        private static readonly string[] TextureOutro =
        {
            "Source list: docs/art/textures/cc0_sources.json"
        };

        /// <summary>All sections in display order (fresh copies; do not mutate the static arrays).</summary>
        public static CreditsSection[] Sections()
        {
            List<CreditsSection> list = new List<CreditsSection>();
            list.Add(NewSection(SectionGame, GameLines));
            list.Add(NewSection(SectionTeam, Team));
            list.Add(NewSection(SectionEngine, EngineLines));
            List<string> textures = new List<string>();
            textures.AddRange(TextureIntro);
            textures.AddRange(Surfaces);
            textures.AddRange(TextureOutro);
            list.Add(NewSection(SectionTextures, textures.ToArray()));
            list.Add(NewSection(SectionFonts, FontShaderLines));
            list.Add(NewSection(SectionPackages, Packages));
            list.Add(NewSection(SectionTools, ToolLines));
            return list.ToArray();
        }

        private static CreditsSection NewSection(string title, string[] lines)
        {
            CreditsSection s = new CreditsSection();
            s.Title = title ?? "";
            s.Lines = lines ?? new string[0];
            return s;
        }

        /// <summary>Flat display lines: each section heading (Heading = true) followed by its body lines (Heading = false).</summary>
        public static CreditsLine[] BuildLines()
        {
            CreditsSection[] sections = Sections();
            List<CreditsLine> lines = new List<CreditsLine>();
            for (int s = 0; s < sections.Length; s++)
            {
                CreditsLine head = new CreditsLine();
                head.Text = sections[s].Title;
                head.Heading = true;
                lines.Add(head);
                for (int i = 0; i < sections[s].Lines.Length; i++)
                {
                    CreditsLine body = new CreditsLine();
                    body.Text = sections[s].Lines[i];
                    body.Heading = false;
                    lines.Add(body);
                }
            }
            return lines.ToArray();
        }

        /// <summary>Total number of flat display lines (headings + body).</summary>
        public static int TotalLines()
        {
            return BuildLines().Length;
        }

        /// <summary>Highest valid first-visible line index for a window of `visibleLines` lines (0 when everything fits).</summary>
        public static int MaxScroll(int visibleLines, int totalLines)
        {
            int visible = visibleLines < 1 ? 1 : visibleLines;
            int total = totalLines < 0 ? 0 : totalLines;
            int max = total - visible;
            return max < 0 ? 0 : max;
        }

        /// <summary>Clamps a requested first-visible line index into 0..MaxScroll.</summary>
        public static int ClampScroll(int index, int visibleLines, int totalLines)
        {
            int max = MaxScroll(visibleLines, totalLines);
            if (index < 0) return 0;
            if (index > max) return max;
            return index;
        }

        /// <summary>"1–16 / 48" page read-out for the top-right corner ("" when there are no lines).</summary>
        public static string PageText(int firstLine, int visibleLines, int totalLines)
        {
            if (totalLines <= 0) return "";
            int visible = visibleLines < 1 ? 1 : visibleLines;
            int first = ClampScroll(firstLine, visible, totalLines);
            int last = first + visible;
            if (last > totalLines) last = totalLines;
            return (first + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)
                + "–" + last.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + " / " + totalLines.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
