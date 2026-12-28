using System;

namespace Underlord.Gameplay.Characters.Nameplates
{
    /// <summary>
    /// Pure, engine-free rules for floating character nameplates (T-021, docs/narrative/nameplate-spec.md).
    /// No UnityEngine types on purpose: compiled and exercised by a plain dotnet harness.
    ///
    /// Units: distances are metres (same space as Transform.position), angles are degrees,
    /// yaw/pitch follow Unity's Quaternion.Euler(pitch, yaw, 0) (YXZ) convention.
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
}
