using System;

namespace Underlord.Gameplay.Characters.Nameplates
{
    /// <summary>
    /// Pure, engine-free rules for floating character nameplates (T-021, docs/narrative/nameplate-spec.md).
    /// No UnityEngine types on purpose: compiled and exercised by a plain dotnet harness.
    ///
    /// Units: distances are metres (same space as Transform.position), angles are degrees,
    /// yaw/pitch follow Unity's Quaternion.Euler(pitch, yaw, 0) (YXZ) convention.
    ///
    /// This file also holds the pure styling layer shared with <see cref="CharacterNameplate"/> and the world-label
    /// widget (AAA Wave 3, nameplate-spec.md §13): <see cref="NameplateRole"/>,
    /// <see cref="NameplateStyle.AccentFor(NameplateRole)"/> (role palette + keyword classifier) and
    /// <see cref="NameplateStyle.Evaluate(float, float, float)"/> (eased alpha / scale curve). Kept in the same
    /// compiled unit as the visibility rules so every harness that compiles NameplateVisibility gets them.
    /// </summary>
    public static class NameplateVisibility
    {
        /// <summary>Opacity (0..1) of a nameplate at <paramref name="distance"/> metres from the viewer.</summary>
        /// <remarks>
        /// <list type="bullet">
        /// <item>1 inside <paramref name="fullOpacityDistance"/> (inclusive), 1 -> 0 linear fade up to <paramref name="hideDistance"/>, 0 at and beyond it.</item>
        /// <item>Negative, NaN or infinite distance -> 0 (invalid input never reads as "very close").</item>
        /// <item>hide &lt;= 0 or non-finite -> 0: nothing to show.</item>
        /// <item>Negative fullOpacityDistance is clamped to 0.</item>
        /// <item>Guard fullOpacityDistance &gt;= hideDistance: no fade band; 1 strictly inside hideDistance, 0 at/beyond it (instant hide).</item>
        /// </list>
        /// </remarks>
        public static float Opacity01(float distance, float fullOpacityDistance, float hideDistance)
        {
            if (float.IsNaN(distance) || float.IsNaN(fullOpacityDistance) || float.IsNaN(hideDistance)) return 0f;
            if (distance < 0f || float.IsInfinity(distance)) return 0f;
            if (hideDistance <= 0f || float.IsInfinity(hideDistance)) return 0f;
            if (float.IsNegativeInfinity(fullOpacityDistance)) fullOpacityDistance = 0f;
            else if (fullOpacityDistance < 0f) fullOpacityDistance = 0f;

            if (distance >= hideDistance) return 0f;
            if (fullOpacityDistance >= hideDistance) return 1f;      // no fade band: inside hide radius = full
            if (distance <= fullOpacityDistance) return 1f;
            return (hideDistance - distance) / (hideDistance - fullOpacityDistance);
        }

        /// <summary>True when a nameplate at this distance should be drawn at all (opacity &gt; 0).</summary>
        public static bool ShouldShow(float distance, float fullOpacityDistance, float hideDistance)
        {
            return Opacity01(distance, fullOpacityDistance, hideDistance) > 0f;
        }

        /// <summary>
        /// Y rotation in degrees (Unity Quaternion.Euler(0, yaw, 0)) for a legacy TextMesh label so its
        /// readable face looks at the viewer. Unity TextMesh reads correctly when its local +Z points AWAY
        /// from the viewer (the same orientation as the camera itself), i.e. the readable face is local -Z,
        /// so forward = normalize(label - viewer) in the XZ plane. Viewer == label returns 0.
        /// </summary>
        public static float YawDegrees(float viewerX, float viewerZ, float labelX, float labelZ)
        {
            float dx = labelX - viewerX;
            float dz = labelZ - viewerZ;
            if (float.IsNaN(dx) || float.IsNaN(dz) || float.IsInfinity(dx) || float.IsInfinity(dz)) return 0f;
            if (dx == 0f && dz == 0f) return 0f;
            return (float)(Math.Atan2(dx, dz) * (180.0 / Math.PI));
        }

        /// <summary>
        /// X rotation in degrees (tilt around the label's local X, clamped to +/-<paramref name="maxPitchDegrees"/>)
        /// so the label leans toward a viewer that is above (positive) or below (negative) it. 0 keeps the text
        /// strictly upright. Pass the horizontal (XZ) distance between viewer and label; maxPitch &lt;= 0 or NaN = 0.
        /// </summary>
        public static float PitchDegrees(float viewerY, float labelY, float horizontalDistance, float maxPitchDegrees)
        {
            if (float.IsNaN(viewerY) || float.IsNaN(labelY) || float.IsNaN(horizontalDistance) || float.IsNaN(maxPitchDegrees)) return 0f;
            if (maxPitchDegrees <= 0f) return 0f;
            if (maxPitchDegrees > 89f) maxPitchDegrees = 89f;
            float rise = viewerY - labelY;   // viewer above the label -> forward dips toward it, readable face turns up
            if (horizontalDistance <= 0f || float.IsNaN(horizontalDistance))
            {
                if (rise > 0f) return maxPitchDegrees;
                if (rise < 0f) return -maxPitchDegrees;
                return 0f;
            }
            float pitch = (float)(Math.Atan2(rise, horizontalDistance) * (180.0 / Math.PI));
            if (pitch > maxPitchDegrees) return maxPitchDegrees;
            if (pitch < -maxPitchDegrees) return -maxPitchDegrees;
            return pitch;
        }

        /// <summary>
        /// Optional view-cone test. <paramref name="cosineOfAngle"/> is dot(viewerForward, normalize(label - viewer)).
        /// maxAngleDegrees &lt;= 0, &gt;= 180 or NaN disables the check (always true). NaN cosine with the check on -> false.
        /// </summary>
        public static bool InViewCone(float cosineOfAngle, float maxAngleDegrees)
        {
            if (float.IsNaN(maxAngleDegrees) || maxAngleDegrees <= 0f || maxAngleDegrees >= 180f) return true;
            if (float.IsNaN(cosineOfAngle)) return false;
            double limit = Math.Cos(maxAngleDegrees * (Math.PI / 180.0));
            return cosineOfAngle >= (float)limit;
        }

        /// <summary>
        /// Final label text: trimmed display name, else trimmed role word ("Regular", "Night cop"), else "".
        /// Empty text means the nameplate never shows (docs/narrative/nameplate-spec.md §4).
        /// </summary>
        public static string ResolveText(string displayName, string roleFallback)
        {
            if (!string.IsNullOrWhiteSpace(displayName)) return displayName.Trim();
            if (!string.IsNullOrWhiteSpace(roleFallback)) return roleFallback.Trim();
            return string.Empty;
        }
    }

    /// <summary>
    /// Role families for the thin accent bar under a proximity nameplate (docs/narrative/nameplate-spec.md §13).
    /// The accent is decoration only: the name text (and the role word when the name is blank) always carries
    /// the information, never colour alone.
    /// </summary>
    public enum NameplateRole
    {
        /// <summary>Unknown / neutral: muted parchment accent; no accent bar is drawn.</summary>
        Default = 0,
        /// <summary>Shopkeeper / trader / barkeep: warm gold.</summary>
        Shopkeeper = 1,
        /// <summary>Cops, troopers, sheriff, law: steel blue.</summary>
        Law = 2,
        /// <summary>Botanist, handler, dealer, chemist: olive green.</summary>
        Worker = 3,
        /// <summary>Customers, regulars, civilians, diners / hostesses: soft warm white.</summary>
        Civilian = 4,
        /// <summary>Bonds, contacts, informants: liberty teal.</summary>
        Contact = 5,
        /// <summary>Rivals, nemeses, lieutenants, enforcers: crimson.</summary>
        Rival = 6,
        /// <summary>Darlene, Randy, crew allies: emerald.</summary>
        Ally = 7
    }

    /// <summary>Engine-free RGBA colour (0..1 floats) + packed <see cref="Rgb"/> (0xRRGGBB) and Rec.709 <see cref="Luma"/>.</summary>
    public struct NameplateAccent : IEquatable<NameplateAccent>
    {
        public readonly float R;
        public readonly float G;
        public readonly float B;
        public readonly float A;

        /// <summary>Packed 0xRRGGBB (alpha ignored).</summary>
        public readonly int Rgb;

        public NameplateAccent(byte r, byte g, byte b, float a = 1f)
        {
            R = r / 255f;
            G = g / 255f;
            B = b / 255f;
            A = a;
            Rgb = (r << 16) | (g << 8) | b;
        }

        /// <summary>Rec.709 relative-ish luma (0..1) used for the contrast checks.</summary>
        public float Luma { get { return 0.2126f * R + 0.7152f * G + 0.0722f * B; } }

        public bool Equals(NameplateAccent other)
        {
            return Rgb == other.Rgb && A == other.A;
        }

        public override bool Equals(object obj)
        {
            return obj is NameplateAccent && Equals((NameplateAccent)obj);
        }

        public override int GetHashCode()
        {
            return Rgb * 31 + A.GetHashCode();
        }
    }

    /// <summary>Eased proximity presentation of one label: opacity 0..1 and gentle world scale (0.92..1.0).</summary>
    public struct NameplatePresentation
    {
        public readonly float Alpha;
        public readonly float Scale;

        public NameplatePresentation(float alpha, float scale)
        {
            Alpha = alpha;
            Scale = scale;
        }
    }

    /// <summary>
    /// Pure, engine-free styling rules for the proximity nameplates (T-021 / AAA Wave 3,
    /// docs/narrative/nameplate-spec.md §13): role → accent colour + keyword classifier, and the eased
    /// distance curve (crisp fade-in just inside the show edge, settle to full opacity before the
    /// full-opacity band, gentle 0.92 → 1.0 scale ramp). No UnityEngine types: compiled and exercised by
    /// the WorldLabelVerifier dotnet harness (offline only).
    ///
    /// Easing constants (metres, same space as <see cref="NameplateVisibility"/>):
    ///   - FadeInMeters = 0.6  : alpha rises 0 → PlateauAlpha (0.55) over the first 0.6 m inside the far edge.
    ///   - SettleMeters = 1.2  : alpha eases PlateauAlpha → 1 over the last 1.2 m before the near edge.
    ///   - PlateauAlpha = 0.55 : held between the two ramps (never a long ghost of half-faded text).
    ///   - MinScale = 0.92     : scale at the far edge; eases 0.92 → 1.0 once p passes ScaleRampStart (0.35).
    /// All curves are smoothstep (3t² − 2t³), monotonic, clamped and NaN-safe; identical numbers every call.
    /// </summary>
    public static class NameplateStyle
    {
        // ---- easing constants ----
        public const float FadeInMeters = 0.6f;
        public const float SettleMeters = 1.2f;
        public const float PlateauAlpha = 0.55f;
        public const float MinScale = 0.92f;
        public const float MaxScale = 1.0f;
        public const float ScaleRampStart = 0.35f;

        // ---- accent bar geometry (metres; thin underline directly under the first text line) ----
        public const float AccentHeightMeters = 0.022f;      // ~2.2 cm bar: readable at 6 m, never a slab
        public const float AccentGapMeters = 0.028f;         // gap between the line box bottom and the bar top
        public const float AccentMinWidthMeters = 0.16f;     // short names still get a visible pip
        public const float AccentMaxWidthMeters = 1.90f;     // same ~1.9 m line budget as title / pill / alt hint
        public const float AccentGlyphAdvanceFactor = 0.05f; // width estimate: chars * fontSize * characterSize * this
        public const float AccentMaxOpacity = 0.95f;         // just under full: sits behind the name, never competes

        // ---- accent palette (readable on dusk/dark streets, matches the HUD token family) ----
        public static readonly NameplateAccent Parchment = new NameplateAccent(0xB9, 0xAE, 0x9A);   // #B9AE9A default / neutral
        public static readonly NameplateAccent Gold = new NameplateAccent(0xE8, 0xB4, 0x5E);        // #E8B45E shopkeeper
        public static readonly NameplateAccent SteelBlue = new NameplateAccent(0x7F, 0xA8, 0xDC);   // #7FA8DC law
        public static readonly NameplateAccent Olive = new NameplateAccent(0xA3, 0xB8, 0x6C);       // #A3B86C worker
        public static readonly NameplateAccent SoftWhite = new NameplateAccent(0xD9, 0xD2, 0xC0);   // #D9D2C0 civilian
        public static readonly NameplateAccent Teal = new NameplateAccent(0x5F, 0xC4, 0xBC);        // #5FC4BC contact / bond
        public static readonly NameplateAccent Crimson = new NameplateAccent(0xD9, 0x64, 0x5E);     // #D9645E rival / lieutenant
        public static readonly NameplateAccent Emerald = new NameplateAccent(0x6C, 0xC9, 0x8B);     // #6CC98B ally / crew

        /// <summary>Neutral accent used for <see cref="NameplateRole.Default"/> (and any out-of-range enum value).</summary>
        public static NameplateAccent DefaultAccent { get { return Parchment; } }

        /// <summary>Deterministic accent colour for a role family; unknown / out-of-range values fall back to parchment.</summary>
        public static NameplateAccent AccentFor(NameplateRole role)
        {
            switch (role)
            {
                case NameplateRole.Shopkeeper: return Gold;
                case NameplateRole.Law: return SteelBlue;
                case NameplateRole.Worker: return Olive;
                case NameplateRole.Civilian: return SoftWhite;
                case NameplateRole.Contact: return Teal;
                case NameplateRole.Rival: return Crimson;
                case NameplateRole.Ally: return Emerald;
                default: return Parchment;
            }
        }

        /// <summary>
        /// True when the role gets a visible accent bar. <see cref="NameplateRole.Default"/> (unknown / neutral)
        /// draws nothing, so every label without role metadata keeps its exact previous look and hierarchy.
        /// </summary>
        public static bool HasAccent(NameplateRole role)
        {
            return role >= NameplateRole.Shopkeeper && role <= NameplateRole.Ally;
        }

        /// <summary>
        /// Keyword classifier for role words, titles and subtitles ("Officer Tatum", "Shopkeeper", "Regular",
        /// "Bond · …", "Bookkeeper", "Rival's Table", "Botanist", "Darlene", …). Case-insensitive ordinal
        /// substring tests, no allocations, no regex. Unknown / null / blank → <see cref="NameplateRole.Default"/>.
        /// </summary>
        public static NameplateRole RoleFromText(string text)
        {
            if (string.IsNullOrEmpty(text)) return NameplateRole.Default;

            // Rival family first: "Rival's Table", lieutenants ("Bookkeeper", "Enforcer", "Lt. …") and nemeses.
            if (ContainsAny(text, RivalWords)) return NameplateRole.Rival;
            // Contact / bond.
            if (ContainsAny(text, ContactWords)) return NameplateRole.Contact;
            // Law.
            if (ContainsAny(text, LawWords)) return NameplateRole.Law;
            // Shopkeeper / service trade.
            if (ContainsAny(text, ShopkeeperWords)) return NameplateRole.Shopkeeper;
            // Workers / handlers.
            if (ContainsAny(text, WorkerWords)) return NameplateRole.Worker;
            // Crew allies.
            if (ContainsAny(text, AllyWords)) return NameplateRole.Ally;
            // Customers / civilians.
            if (ContainsAny(text, CivilianWords)) return NameplateRole.Civilian;
            return NameplateRole.Default;
        }

        private static readonly string[] RivalWords =
            { "rival", "nemesis", "lieutenant", "lt.", "enforcer", "muscle", "bookkeeper", "kingpin", "boss" };
        private static readonly string[] ContactWords =
            { "bond", "contact", "informant" };
        private static readonly string[] LawWords =
            { "officer", "night cop", "cop", "trooper", "sheriff", "deputy", "marshal", "police", "law", "constable", "patrol" };
        private static readonly string[] ShopkeeperWords =
            { "shopkeeper", "storekeeper", "merchant", "vendor", "bartender", "barkeep", "innkeeper" };
        private static readonly string[] WorkerWords =
            { "botanist", "worker", "handler", "dealer", "chemist", "grower", "cook", "laborer", "mechanic", "rosa" };
        private static readonly string[] AllyWords =
            { "ally", "darlene", "randy", "partner" };
        private static readonly string[] CivilianWords =
            { "regular", "customer", "civilian", "patron", "guest", "diner", "hostess", "waitress", "waiter", "wants " };

        private static bool ContainsAny(string text, string[] words)
        {
            for (int i = 0; i < words.Length; i++)
            {
                if (text.IndexOf(words[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        /// <summary>Classic smoothstep 3t² − 2t³ on t clamped to 0..1. NaN → 0.</summary>
        public static float SmoothStep01(float t)
        {
            if (float.IsNaN(t) || t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            return t * t * (3f - 2f * t);
        }

        private static readonly NameplatePresentation Hidden = new NameplatePresentation(0f, MinScale);
        private static readonly NameplatePresentation Settled = new NameplatePresentation(1f, MaxScale);

        /// <summary>
        /// Eased proximity presentation at <paramref name="distance"/> metres with the default curve
        /// (FadeInMeters 0.6, SettleMeters 1.2, PlateauAlpha 0.55, MinScale 0.92, ScaleRampStart 0.35).
        /// Range guards are exactly <see cref="NameplateVisibility.Opacity01"/>'s: 0 at/beyond far, 1 at/inside
        /// near, NaN / negative / infinite distance → (0, MinScale), far ≤ 0 → (0, MinScale), near ≥ far → settled
        /// strictly inside far.
        /// </summary>
        public static NameplatePresentation Evaluate(float distance, float near, float far)
        {
            return Evaluate(distance, near, far, FadeInMeters, SettleMeters, PlateauAlpha, MinScale, ScaleRampStart);
        }

        /// <summary>
        /// Eased proximity presentation with explicit tunables. p = 0 at the far (show/hide) edge, p = 1 at
        /// the near (full-opacity) edge. alpha = smoothstep(p / fadeInFraction) × (plateau + (1 − plateau) ×
        /// smoothstep((p − (1 − settleFraction)) / settleFraction)); scale = minScale + (1 − minScale) ×
        /// smoothstep((p − scaleRampStart) / (1 − scaleRampStart)). Monotonic in p (alpha and scale never
        /// decrease as the viewer approaches); alpha is exactly 0 at/beyond far and exactly 1 at/inside near.
        /// </summary>
        public static NameplatePresentation Evaluate(float distance, float near, float far,
            float fadeInMeters, float settleMeters, float plateauAlpha, float minScale, float scaleRampStart)
        {
            // Same guards as NameplateVisibility.Opacity01; linear p is reused as the band progress.
            float p = NameplateVisibility.Opacity01(distance, near, far);
            if (float.IsNaN(p) || p <= 0f) return Hidden;
            if (p >= 1f) return Settled;

            if (near >= far) return Settled;   // unreachable with the linear guard, kept for clarity

            // Negative near clamps to 0 exactly like Opacity01 (band must use the same clamped near).
            if (float.IsNegativeInfinity(near) || near < 0f) near = 0f;
            float band = far - near;

            if (float.IsNaN(fadeInMeters) || float.IsInfinity(fadeInMeters) || fadeInMeters < 0f) fadeInMeters = FadeInMeters;
            if (float.IsNaN(settleMeters) || float.IsInfinity(settleMeters) || settleMeters < 0f) settleMeters = SettleMeters;
            if (float.IsNaN(plateauAlpha) || float.IsInfinity(plateauAlpha)) plateauAlpha = PlateauAlpha;
            if (plateauAlpha < 0f) plateauAlpha = 0f;
            if (plateauAlpha > 1f) plateauAlpha = 1f;
            if (float.IsNaN(minScale) || float.IsInfinity(minScale)) minScale = MinScale;
            if (minScale < 0f) minScale = 0f;
            if (minScale > MaxScale) minScale = MaxScale;
            if (float.IsNaN(scaleRampStart) || float.IsInfinity(scaleRampStart)) scaleRampStart = ScaleRampStart;
            if (scaleRampStart < 0f) scaleRampStart = 0f;
            if (scaleRampStart > 0.999f) scaleRampStart = 0.999f;

            // --- alpha ---
            float fadeInFraction = band > 0f ? fadeInMeters / band : 0f;
            if (fadeInFraction > 1f) fadeInFraction = 1f;
            float wIn = fadeInFraction > 0f ? SmoothStep01(p / fadeInFraction) : 1f;

            float settleFraction = band > 0f ? settleMeters / band : 0f;
            if (settleFraction > 1f) settleFraction = 1f;
            float wSettle = 1f;
            if (settleFraction > 0f)
            {
                wSettle = SmoothStep01((p - (1f - settleFraction)) / settleFraction);
            }

            float alpha = wIn * (plateauAlpha + (1f - plateauAlpha) * wSettle);
            if (alpha < 0f) alpha = 0f;
            else if (alpha > 1f) alpha = 1f;

            // --- scale ---
            float sT = p <= scaleRampStart ? 0f : (p - scaleRampStart) / (1f - scaleRampStart);
            float scale = minScale + (MaxScale - minScale) * SmoothStep01(sT);
            if (scale < minScale) scale = minScale;
            else if (scale > MaxScale) scale = MaxScale;

            return new NameplatePresentation(alpha, scale);
        }

        /// <summary>
        /// Accent bar width (metres) for a line of <paramref name="lineWidthMeters"/>: clamped to
        /// [AccentMinWidthMeters, AccentMaxWidthMeters]; NaN / negative / infinite → AccentMinWidthMeters.
        /// </summary>
        public static float AccentWidth(float lineWidthMeters)
        {
            if (float.IsNaN(lineWidthMeters) || float.IsInfinity(lineWidthMeters) || lineWidthMeters <= 0f)
                return AccentMinWidthMeters;
            if (lineWidthMeters < AccentMinWidthMeters) return AccentMinWidthMeters;
            if (lineWidthMeters > AccentMaxWidthMeters) return AccentMaxWidthMeters;
            return lineWidthMeters;
        }

        /// <summary>Accent bar width estimate from a character count (fallback when no TextMesh bounds are readable).</summary>
        public static float AccentWidthForChars(int charCount, int fontSize, float characterSize)
        {
            if (charCount <= 0 || fontSize <= 0 || float.IsNaN(characterSize) || float.IsInfinity(characterSize) || characterSize <= 0f)
                return AccentMinWidthMeters;
            return AccentWidth(charCount * fontSize * characterSize * AccentGlyphAdvanceFactor);
        }

        /// <summary>Centre Y (billboard-local metres) of the accent bar placed directly under <paramref name="lineBottomY"/>.</summary>
        public static float AccentCenterY(float lineBottomY, float gapMeters, float heightMeters)
        {
            if (float.IsNaN(gapMeters) || float.IsInfinity(gapMeters) || gapMeters < 0f) gapMeters = AccentGapMeters;
            if (float.IsNaN(heightMeters) || float.IsInfinity(heightMeters) || heightMeters <= 0f) heightMeters = AccentHeightMeters;
            return lineBottomY - gapMeters - heightMeters * 0.5f;
        }

        /// <summary>Opacity only from <see cref="Evaluate(float,float,float)"/> (0..1).</summary>
        public static float AlphaAt(float distance, float near, float far)
        {
            return Evaluate(distance, near, far).Alpha;
        }

        /// <summary>World scale only from <see cref="Evaluate(float,float,float)"/> (0.92..1.0).</summary>
        public static float ScaleAt(float distance, float near, float far)
        {
            return Evaluate(distance, near, far).Scale;
        }
    }
}
