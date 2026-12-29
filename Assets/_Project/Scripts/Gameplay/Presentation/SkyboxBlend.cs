using System;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Pure phase -> skybox blend weights for the optional Underlord/SkyboxBlend skybox (BCL only,
    /// no UnityEngine; unit-tested offline by CameraFeelTests / WarRoomVerifier and used by
    /// DayNightLightingRig.ApplyNormalizedTime).
    ///
    /// The normalized time of day (0 = midnight, 0.30 = dusk reference, 0.55 = noon, 0.75 =
    /// evening dusk, 0.88..1.00 = night — the key frames of DayNightLightingRig's own sky-tint
    /// gradient) is split into three sky phases with smoothstep cross-fades:
    ///
    ///   phase t               day   dusk  night
    ///   0.00 .. 0.18          0     0     1      (night held through midnight)
    ///   0.18 .. 0.30          ->    ->    1 -> 0  (night -> dusk: dawn)
    ///   0.30 .. 0.55          0 -> 1 1 -> 0 0      (dusk reference -> noon: day)
    ///   0.55 .. 0.75          1 -> 0 0 -> 1 0      (noon -> evening dusk)
    ///   0.75 .. 0.88          0     1 -> 0 0 -> 1  (dusk -> night)
    ///   0.88 .. 1.00          0     0     1      (night)
    ///
    /// Weights always sum to 1 and each is in 0..1 (smoothstep on every transition). Out-of-range
    /// phases wrap (phase - floor(phase)); NaN counts as 0 (midnight).
    /// </summary>
    public static class SkyboxBlend
    {
        /// <summary>Night is held from phase 0.00 up to this phase (matches the rig's sky-tint night hold).</summary>
        public const float NightHoldEndPhase = 0.18f;
        /// <summary>Dusk reference phase (= DayNightLightingRig.ReferenceTime 0.30).</summary>
        public const float DuskReferencePhase = 0.30f;
        /// <summary>Noon phase (matches the rig's day sky-tint key 0.55).</summary>
        public const float NoonPhase = 0.55f;
        /// <summary>Evening dusk phase (matches the rig's dusk sky-tint key 0.75).</summary>
        public const float EveningDuskPhase = 0.75f;
        /// <summary>Night starts here and holds to 1.00 (matches the rig's night sky-tint key 0.90 minus margin).</summary>
        public const float NightStartPhase = 0.88f;

        /// <summary>Wraps a phase into 0..1 (NaN -> 0).</summary>
        public static float Wrap01(float phase01)
        {
            if (float.IsNaN(phase01) || float.IsInfinity(phase01)) return 0f;
            float p = phase01 - (float)Math.Floor(phase01);
            if (p < 0f) p += 1f;
            if (p >= 1f) p -= 1f;
            return p;
        }

        /// <summary>
        /// Sky blend weights for a normalized time of day: wDay + wDusk + wNight == 1, each 0..1,
        /// smoothstep cross-fades between night (0.00-0.18), dusk (0.30), day/noon (0.55), dusk
        /// (0.75) and night (0.88-1.00).
        /// </summary>
        public static void Weights(float phase01, out float wDay, out float wDusk, out float wNight)
        {
            float t = Wrap01(phase01);
            if (t <= NightHoldEndPhase) { wDay = 0f; wDusk = 0f; wNight = 1f; return; }
            if (t < DuskReferencePhase)
            {
                float x = Smooth01((t - NightHoldEndPhase) / (DuskReferencePhase - NightHoldEndPhase));
                wDay = 0f; wDusk = x; wNight = 1f - x; return;
            }
            if (t < NoonPhase)
            {
                float x = Smooth01((t - DuskReferencePhase) / (NoonPhase - DuskReferencePhase));
                wDay = x; wDusk = 1f - x; wNight = 0f; return;
            }
            if (t < EveningDuskPhase)
            {
                float x = Smooth01((t - NoonPhase) / (EveningDuskPhase - NoonPhase));
                wDay = 1f - x; wDusk = x; wNight = 0f; return;
            }
            if (t < NightStartPhase)
            {
                float x = Smooth01((t - EveningDuskPhase) / (NightStartPhase - EveningDuskPhase));
                wDay = 0f; wDusk = 1f - x; wNight = x; return;
            }
            wDay = 0f; wDusk = 0f; wNight = 1f;
        }

        /// <summary>"Day" / "Dusk" / "Night" — the phase with the largest weight (for HUD/debug read-outs; ties -> Day, then Dusk).</summary>
        public static string DominantPhase(float phase01)
        {
            float d, k, n;
            Weights(phase01, out d, out k, out n);
            if (n >= d && n >= k) return "Night";
            if (k >= d) return "Dusk";
            return "Day";
        }

        private static float Smooth01(float x)
        {
            if (x <= 0f) return 0f;
            if (x >= 1f) return 1f;
            return x * x * (3f - 2f * x);
        }
    }
}
