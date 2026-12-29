using System;
using UnityEngine;

namespace Underlord.Gameplay.Characters.Nameplates
{
    /// <summary>
    /// Serialized tunables for <see cref="CharacterNameplate"/> (T-021, docs/narrative/nameplate-spec.md §2).
    /// One place for every default: no magic numbers in the component's code paths.
    /// Units: metres for all distances/heights/offsets, degrees for angles, TextMesh units for font.
    /// Edit a copy on the component in the Inspector (or change these defaults for new nameplates).
    /// </summary>
    [Serializable]
    public sealed class NameplateSettings
    {
        // ---- default constants (single source of truth) ----
        public const float DefaultShowDistanceMeters = 6f;
        public const float DefaultFullOpacityDistanceMeters = 4f;
        public const float DefaultHeightAboveRootMeters = 2.15f;
        public const int DefaultFontSize = 48;
        public const float DefaultCharacterSize = 0.03f;
        public const float DefaultLabelScale = 1f;
        public const float DefaultOutlineOffsetMeters = 0.008f;   // ~2 px at 4 m, 60° vFOV, 1080p
        public const float DefaultOutlineDepthMeters = 0.003f;    // pushed away from the viewer so the text wins depth sorting
        public const float DefaultMaxPitchDegrees = 25f;          // 0 = yaw only (strictly upright)
        public const float DefaultMaxViewAngleDegrees = 0f;       // 0 = view-cone check off
        public const int DefaultLabelLayer = 0;                   // 0 = Unity "Default" layer; -1 = leave layers untouched
        public const float DefaultViewerRetrySeconds = 0.5f;      // how often a missing Camera.main is looked up again
        public const float DefaultAccentHeightMeters = NameplateStyle.AccentHeightMeters;   // thin role accent bar height
        public const float DefaultAccentGapMeters = NameplateStyle.AccentGapMeters;         // gap under the name line box

        // ---- proximity (3D distance from the viewer/camera position to the head anchor) ----
        [Header("Proximity (metres)")]
        [Tooltip("Nameplate is hidden at and beyond this distance from the viewer, in metres.")]
        public float showDistanceMeters = DefaultShowDistanceMeters;
        [Tooltip("Fully opaque within this distance from the viewer, in metres. Linear fade from here to showDistanceMeters.")]
        public float fullOpacityDistanceMeters = DefaultFullOpacityDistanceMeters;
        [Tooltip("On (default): proximity fade as above. Off: always on at opacity 1 while a viewer exists and the name is non-empty.")]
        public bool onlyWhenPlayerClose = true;

        // ---- placement & size ----
        [Header("Placement & size")]
        [Tooltip("Label height above the character root in metres, used when there is no headAnchor.")]
        public float heightAboveRootMeters = DefaultHeightAboveRootMeters;
        [Tooltip("TextMesh font size (glyph pixels). World line height is roughly characterSize * fontSize * 0.1.")]
        public int fontSize = DefaultFontSize;
        [Tooltip("TextMesh character size (world scale of the font). 0.03 * 48 px ~= 0.14 m tall glyphs.")]
        public float characterSize = DefaultCharacterSize;
        [Tooltip("TextMesh font style. Bold reads best on a busy 3D backdrop.")]
        public FontStyle fontStyle = FontStyle.Bold;
        [Tooltip("Uniform world-space scale multiplier for the label (the label compensates for a scaled character root).")]
        public float labelScale = DefaultLabelScale;

        // ---- colour ----
        [Header("Colour (never colour-only: the name text itself carries the information)")]
        [Tooltip("Name text colour. Default cream #F1ECE0.")]
        public Color textColor = new Color32(0xF1, 0xEC, 0xE0, 0xFF);
        [Tooltip("Outline/shadow copy colour, drawn behind the text. Default near-black #0F1016.")]
        public Color outlineColor = new Color32(0x0F, 0x10, 0x16, 0xFF);
        [Tooltip("Add a dark drop-shadow copy under the text so the name stays legible over bright or busy surfaces.")]
        public bool outlineEnabled = true;
        [Tooltip("Outline copy offset in metres (to the viewer's right and down, in the billboard's local XY plane).")]
        public float outlineOffsetMeters = DefaultOutlineOffsetMeters;
        [Tooltip("Outline copy depth offset in metres along local +Z (away from the viewer), so the main text draws in front.")]
        public float outlineDepthMeters = DefaultOutlineDepthMeters;

        // ---- role accent (thin underline bar; default role draws nothing) ----
        [Header("Role accent (docs/narrative/nameplate-spec.md §13)")]
        [Tooltip("Draw the thin role accent bar under the name when a NameplateRole is known. Default role never draws it.")]
        public bool accentEnabled = true;
        [Tooltip("Accent bar height in metres (default 0.022 m).")]
        public float accentHeightMeters = DefaultAccentHeightMeters;
        [Tooltip("Gap in metres between the name line box bottom and the accent bar top (default 0.028 m).")]
        public float accentGapMeters = DefaultAccentGapMeters;
        [Tooltip("Accent opacity multiplier at full label opacity (default 0.95 — accent sits just behind the name).")]
        public float accentOpacity = NameplateStyle.AccentMaxOpacity;

        // ---- viewer & billboard ----
        [Header("Viewer & billboard")]
        [Tooltip("When no viewCamera / playerOverride is assigned, use Camera.main (cached, retried every 0.5 s while missing).")]
        public bool useMainCameraIfNoTarget = true;
        [Tooltip("Maximum lean toward the viewer in degrees (0 = yaw only, text strictly upright).")]
        public float maxPitchDegrees = DefaultMaxPitchDegrees;
        [Tooltip("Optional view-cone culling: hide when the label is more than this many degrees off the viewer's forward. 0 = off.")]
        public float maxViewAngleDegrees = DefaultMaxViewAngleDegrees;
        [Tooltip("Layer for the nameplate objects and TextMeshes. -1 = leave layers untouched. A custom layer must be in every camera's culling mask.")]
        public int labelLayer = DefaultLabelLayer;

        /// <summary>A fresh copy of the defaults (handy for tests and runtime overrides).</summary>
        public static NameplateSettings CreateDefault()
        {
            return new NameplateSettings();
        }
    }
}
