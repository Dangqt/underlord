using System;

namespace Underlord.Gameplay
{
    /// <summary>Local axis a pumpjack beam rocks about. Right = local X (hero WalkingBeam / Horsehead pitch), Forward = local Z (primitive Pumpjack_Prop lean).</summary>
    public enum PumpjackRockAxis
    {
        Right = 0,
        Forward = 1
    }

    /// <summary>
    /// Pure ambient pumpjack nod maths + name / axis conventions (BCL only, no UnityEngine). The
    /// runtime applier is AmbientPumpjackMotion (same folder). Two hierarchies are supported:
    ///
    ///   PRIMITIVE (already in both shipping scenes): root "Pumpjack_Prop" (under Zone_Dressing)
    ///     with direct children Skid, Frame_L, Frame_R, Saddle, **Pumpjack_Beam** (scale 7.2 x 0.35
    ///     x 0.4 — long axis local X — pre-tilted about Z by ~7 deg), Pumpjack_HorseHead,
    ///     Pumpjack_Counterweight, Pumpjack_Wellhead, Pumpjack_Rod. Its beam is a lever lying
    ///     along X that tilts in the XY plane, so the nod rocks about local Z (Vector3.forward).
    ///
    ///   HERO (Antigravity's Wave 4 hero pass): root "Prop_Hero_Pumpjack*" with a WalkingBeam /
    ///     Horsehead child oriented for pitch about local X (Vector3.right).
    ///
    /// Axis rule (RockAxisFor(rootName, beamName)):
    ///   hero root (IsHeroRootName: contains "hero_pumpjack" / "hero pumpjack" /
    ///     "prop_hero_pumpjack", case-insensitive)                          -> Right (X)
    ///   primitive root (IsPrimitiveRootName: contains "pumpjack_prop")     -> Forward (Z)
    ///   primitive beam name (IsPrimitiveBeamName: contains "pumpjack_")    -> Forward (Z)
    ///   anything else                                                     -> Right (X) (default)
    /// Hero beats primitive: a hero root whose beam is named "Pumpjack_Beam" still rocks about X.
    /// AmbientPumpjackMotion additionally prefers hero roots over the primitive at discovery time.
    ///
    /// Motion: the beam child rocks by +-AmplitudeDegrees (3 deg, inside the 2.5..3.5 deg spec
    /// range) at FrequencyHz (0.18 Hz, one nod every ~5.56 s) — the same frequency / time base for
    /// every pumpjack with a small per-index phase offset (index * PhaseOffsetPerIndexRad = 0.37 rad)
    /// so two rigs side by side do not lockstep. Time is a scaled clock (the runner accumulates
    /// Time.deltaTime, so the nod pauses with the game at Time.timeScale 0) wrapped every
    /// ClockWrapSeconds (500 periods) so the float phase never drifts after hours.
    ///
    /// Reduced motion: AccessibilityState.CameraBob == false -> amplitude 0 (fully still, the beam
    /// returns to its captured base rotation). Chosen over a partial 40 % amplitude for motion
    /// comfort consistency with the camera / sway / flicker gates; documented in the runner.
    ///
    /// Naming: IsPumpjackName = name contains "pumpjack" (case-insensitive); IsBeamName = name
    /// contains "walkingbeam", "walking", "horsehead" or "beam" (case-insensitive).
    /// PickBeamChild returns the first matching child index or -1 (no beam child -> the runner
    /// treats the pumpjack as a static prop and leaves it alone).
    /// </summary>
    public static class AmbientPumpjackRules
    {
        /// <summary>Peak nod angle in degrees around the beam's rock axis (spec 2.5..3.5).</summary>
        public const float AmplitudeDegrees = 3.0f;
        /// <summary>Nod frequency in Hz (one full nod every ~5.56 s).</summary>
        public const float FrequencyHz = 0.18f;
        /// <summary>Seconds for one full nod cycle (1 / FrequencyHz).</summary>
        public const float PeriodSeconds = 1f / FrequencyHz;
        /// <summary>Extra phase (radians) added per pumpjack index so neighbouring rigs are not in lockstep.</summary>
        public const float PhaseOffsetPerIndexRad = 0.37f;
        /// <summary>Amplitude factor under reduced motion (AccessibilityState.CameraBob == false): 0 = fully still.</summary>
        public const float ReducedMotionFactor = 0f;
        /// <summary>The scaled clock wraps after this many seconds (500 periods, ~46 min) to keep float phase precise.</summary>
        public const float ClockWrapSeconds = PeriodSeconds * 500f;

        public const string PumpjackToken = "pumpjack";
        public const string BeamToken = "beam";
        public const string WalkingBeamToken = "walkingbeam";
        public const string HorseheadToken = "horsehead";
        public const string WalkingToken = "walking";
        /// <summary>Hero root token ("Prop_Hero_Pumpjack", "Hero_Pumpjack" ... contains "hero_pumpjack").</summary>
        public const string HeroRootToken = "hero_pumpjack";
        /// <summary>Hero root token with a space ("Hero Pumpjack").</summary>
        public const string HeroRootSpacedToken = "hero pumpjack";
        /// <summary>Full hero root token ("Prop_Hero_Pumpjack").</summary>
        public const string PropHeroRootToken = "prop_hero_pumpjack";
        /// <summary>Primitive scene root token ("Pumpjack_Prop"): its beam leans about local Z.</summary>
        public const string PrimitiveRootToken = "pumpjack_prop";
        /// <summary>Primitive beam-name prefix ("Pumpjack_Beam", "Pumpjack_HorseHead" ...): leans about local Z.</summary>
        public const string PrimitiveBeamToken = "pumpjack_";

        /// <summary>True when a GameObject / transform name marks a pumpjack ("pumpjack" anywhere, case-insensitive).</summary>
        public static bool IsPumpjackName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.IndexOf(PumpjackToken, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>True for a hero pumpjack root: name contains "hero_pumpjack", "hero pumpjack" or "prop_hero_pumpjack" (case-insensitive).</summary>
        public static bool IsHeroRootName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.IndexOf(PropHeroRootToken, StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf(HeroRootToken, StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf(HeroRootSpacedToken, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>True for the primitive scene pumpjack root ("Pumpjack_Prop" or any name containing "pumpjack_prop", case-insensitive).</summary>
        public static bool IsPrimitiveRootName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.IndexOf(PrimitiveRootToken, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>True for primitive beam / part names ("Pumpjack_Beam", "Pumpjack_HorseHead" ... contains "pumpjack_", case-insensitive).</summary>
        public static bool IsPrimitiveBeamName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.IndexOf(PrimitiveBeamToken, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Local rock axis for a pumpjack beam. Hero roots (and everything not recognised as the
        /// primitive hierarchy) -> Right (local X, pitch: WalkingBeam / Horsehead). The primitive
        /// root "Pumpjack_Prop" or a primitive beam name ("Pumpjack_*") -> Forward (local Z: the
        /// lever along X tilts in the XY plane). Hero wins over the primitive beam-name token.
        /// </summary>
        public static PumpjackRockAxis RockAxisFor(string rootName, string beamName)
        {
            if (IsHeroRootName(rootName)) return PumpjackRockAxis.Right;
            if (IsPrimitiveRootName(rootName)) return PumpjackRockAxis.Forward;
            if (IsPrimitiveBeamName(beamName)) return PumpjackRockAxis.Forward;
            return PumpjackRockAxis.Right;
        }

        /// <summary>True for a nodding part name: "walkingbeam", "walking", "horsehead" or "beam" anywhere (case-insensitive).</summary>
        public static bool IsBeamName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.IndexOf(WalkingBeamToken, StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf(WalkingToken, StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf(HorseheadToken, StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf(BeamToken, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Index of the first child whose name matches IsBeamName, or -1 when none does (static no-op).</summary>
        public static int PickBeamChild(string[] childNames)
        {
            if (childNames == null) return -1;
            for (int i = 0; i < childNames.Length; i++)
            {
                if (IsBeamName(childNames[i])) return i;
            }
            return -1;
        }

        /// <summary>
        /// Nod angle in degrees at scaled time `timeSeconds` for pumpjack `index`:
        /// AmplitudeDegrees * sin(2*pi*FrequencyHz*time + index*PhaseOffsetPerIndexRad).
        /// reducedMotion -> 0. NaN / infinite time -> 0. Range [-3, 3] degrees.
        /// </summary>
        public static float AngleDegrees(float timeSeconds, int index, bool reducedMotion)
        {
            if (reducedMotion) return ReducedMotionFactor;
            if (float.IsNaN(timeSeconds) || float.IsInfinity(timeSeconds)) return 0f;
            double phase = 2.0 * Math.PI * FrequencyHz * timeSeconds + index * PhaseOffsetPerIndexRad;
            return AmplitudeDegrees * (float)Math.Sin(phase);
        }

        /// <summary>Nod angle with motion allowed (reducedMotion = false).</summary>
        public static float AngleDegrees(float timeSeconds, int index)
        {
            return AngleDegrees(timeSeconds, index, false);
        }

        /// <summary>Wraps a scaled clock into [0, ClockWrapSeconds); NaN / negative -> 0.</summary>
        public static float WrapClock(float timeSeconds)
        {
            if (float.IsNaN(timeSeconds) || timeSeconds <= 0f) return 0f;
            if (timeSeconds < ClockWrapSeconds) return timeSeconds;
            return (float)(timeSeconds % ClockWrapSeconds);
        }
    }
}
