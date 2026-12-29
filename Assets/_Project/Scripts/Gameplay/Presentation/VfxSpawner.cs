using System;
using System.Collections.Generic;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// One static entry point for the scene's VFX prefabs (Resources/VFX/&lt;name&gt;, authored by
    /// the visual pipeline; prefab names in <see cref="PrefabStillSteam"/> .. <see cref="PrefabEffectHoppy"/>).
    /// Presentation only: no game state is read or written here. A missing prefab (the normal
    /// state until a VFX is authored), a null anchor, an edit-mode call or a disabled spawner are
    /// all a silent no-op returning null - callers never need a null check or a try/catch.
    ///
    ///   Play(name, worldPos, parent, scale)   one-shot burst: Instantiate (parent or root),
    ///                                         world position + scale, ParticleSystem.Play()
    ///                                         on every emitter, auto-Destroy after
    ///                                         max(duration + maxStartLifetime, 0.5) + 0.5 s
    ///                                         (2.5 s when the prefab has no particle system).
    ///   Attach(name, anchor, localOffset, scale, lifetime)
    ///                                         looping emitter parented to anchor at localOffset:
    ///                                         destroyed with the anchor, or after lifetime
    ///                                         when lifetime &gt; 0 (Object.Destroy(go, lifetime)).
    ///   Has(name)                             prefab resolvable (cached or via Resources)?
    ///   Stop(instance)                        stops every emitter on instance and Destroys it.
    ///   ClearCache()                          drops cached prefabs + remembered misses and
    ///                                         resets the read-outs (tests / teardown).
    ///
    /// Caching: prefabs are looked up once per name (Dictionary&lt;string, GameObject&gt;); a miss is
    /// remembered (HashSet) so Resources.Load is never retried and the warning is logged ONCE
    /// per missing name. No Update loop, no coroutine, no per-frame allocation: the only timers
    /// are Unity's own Object.Destroy(go, delay) and the particle systems themselves.
    /// Domain-reload-disabled hygiene: [RuntimeInitializeOnLoadMethod(SubsystemRegistration)]
    /// resets the static cache / miss / warned sets, the counters, LastError and Enabled before
    /// the first scene of every play session, so a prefab authored between sessions is never
    /// stuck on a previous session's missing list.
    ///
    /// Read-outs: Enabled (default true), SpawnCount, LoadMissCount, LastError, CachedCount,
    /// MissingCount. Every public method is wrapped so it can never throw into gameplay code.
    ///
    /// Prefab names (contract with the visual pipeline - do not rename):
    ///   VFX_StillSteam, VFX_PourSplash, VFX_GrowDust, VFX_StreetDustMotes, VFX_CashBurst,
    ///   VFX_PoliceStrobe, VFX_Effect_BigHead, VFX_Effect_NeonGlow, VFX_Effect_Hoppy.
    /// MixViewmodel plays StillSteam / PourSplash; the hooks in SaleCounterInteractable,
    /// TributeDirector, CustomerEffects, GrowStationInteractable and CopBrain (via this class,
    /// by literal name) play the rest.
    /// </summary>
    public static class VfxSpawner
    {
        /// <summary>Resources folder for VFX prefabs (Resources.Load path = ResourceFolder + name).</summary>
        public const string ResourceFolder = "VFX/";

        // ---- Prefab name contract (exact strings; Resources/VFX/<name>.prefab) ----
        public const string PrefabStillSteam = "VFX_StillSteam";
        public const string PrefabPourSplash = "VFX_PourSplash";
        public const string PrefabGrowDust = "VFX_GrowDust";
        public const string PrefabStreetDustMotes = "VFX_StreetDustMotes";
        public const string PrefabCashBurst = "VFX_CashBurst";
        public const string PrefabPoliceStrobe = "VFX_PoliceStrobe";
        public const string PrefabEffectBigHead = "VFX_Effect_BigHead";
        public const string PrefabEffectNeonGlow = "VFX_Effect_NeonGlow";
        public const string PrefabEffectHoppy = "VFX_Effect_Hoppy";

        /// <summary>Every prefab name in the contract (order matches the list above).</summary>
        public static readonly string[] PrefabNames =
        {
            PrefabStillSteam, PrefabPourSplash, PrefabGrowDust, PrefabStreetDustMotes, PrefabCashBurst,
            PrefabPoliceStrobe, PrefabEffectBigHead, PrefabEffectNeonGlow, PrefabEffectHoppy
        };

        /// <summary>Minimum play time before the padding is added (seconds).</summary>
        public const float MinPlayLifetimeSeconds = 0.5f;
        /// <summary>Extra time after the longest emitter finishes before the one-shot is destroyed.</summary>
        public const float PlayLifetimePaddingSeconds = 0.5f;
        /// <summary>Lifetime of a one-shot prefab that has no ParticleSystem at all (seconds).</summary>
        public const float FallbackLifetimeSeconds = 2.5f;

        private static readonly Dictionary<string, GameObject> Cache = new Dictionary<string, GameObject>(StringComparer.Ordinal);
        private static readonly HashSet<string> Missing = new HashSet<string>(StringComparer.Ordinal);
        private static readonly HashSet<string> Warned = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Master switch (default true). False makes Play/Attach return null and Has return false without loading.</summary>
        public static bool Enabled { get; set; } = true;

        /// <summary>Why the last call did nothing ("" after a successful spawn); never null.</summary>
        public static string LastError { get; private set; } = "";

        /// <summary>GameObjects successfully spawned (Play and Attach).</summary>
        public static int SpawnCount { get; private set; }

        /// <summary>Resources.Load calls that came back empty (one per missing prefab name).</summary>
        public static int LoadMissCount { get; private set; }

        /// <summary>Prefabs currently cached by name.</summary>
        public static int CachedCount { get { return Cache.Count; } }

        /// <summary>Missing prefab names remembered (no retry, no second warning).</summary>
        public static int MissingCount { get { return Missing.Count; } }

        /// <summary>
        /// Plays the one-shot prefab <paramref name="name"/> at <paramref name="worldPos"/>
        /// (parented under <paramref name="parent"/> when given, else at the root) and returns
        /// the instance, or null when nothing could be spawned. Never throws.
        /// </summary>
        public static GameObject Play(string name, Vector3 worldPos, Transform parent = null, float scale = 1f)
        {
            try
            {
                if (!Enabled) { LastError = "disabled"; return null; }
                if (string.IsNullOrEmpty(name)) { LastError = "empty prefab name"; return null; }
                if (!Application.isPlaying) { LastError = "not playing"; return null; }

                GameObject prefab = Resolve(name);
                if (prefab == null) return null;

                GameObject go = parent != null
                    ? UnityEngine.Object.Instantiate(prefab, parent, false)
                    : UnityEngine.Object.Instantiate(prefab);
                if (go == null) { LastError = "instantiate returned null: " + name; return null; }

                go.name = name;
                Transform t = go.transform;
                if (t != null)
                {
                    t.position = worldPos;
                    t.localScale = Vector3.one * NormalizeScale(scale);
                }

                PlayEmitters(go);
                UnityEngine.Object.Destroy(go, ComputePlayLifetime(go));
                SpawnCount++;
                LastError = "";
                return go;
            }
            catch (Exception ex)
            {
                LastError = ex.Message ?? "exception";
                return null;
            }
        }

        /// <summary>
        /// Attaches a looping emitter <paramref name="name"/> to <paramref name="anchor"/> at
        /// <paramref name="localOffset"/> (local scale); returns the instance or null. The
        /// instance dies with the anchor, and additionally after <paramref name="lifetime"/>
        /// seconds when lifetime &gt; 0. Never throws.
        /// </summary>
        public static GameObject Attach(string name, Transform anchor, Vector3 localOffset, float scale = 1f, float lifetime = 0f)
        {
            try
            {
                if (!Enabled) { LastError = "disabled"; return null; }
                if (string.IsNullOrEmpty(name)) { LastError = "empty prefab name"; return null; }
                if (anchor == null) { LastError = "no anchor"; return null; }
                if (!Application.isPlaying) { LastError = "not playing"; return null; }

                GameObject prefab = Resolve(name);
                if (prefab == null) return null;

                GameObject go = UnityEngine.Object.Instantiate(prefab, anchor, false);
                if (go == null) { LastError = "instantiate returned null: " + name; return null; }

                go.name = name;
                Transform t = go.transform;
                if (t != null)
                {
                    t.localPosition = localOffset;
                    t.localRotation = Quaternion.identity;
                    t.localScale = Vector3.one * NormalizeScale(scale);
                }

                PlayEmitters(go);
                if (lifetime > 0f) UnityEngine.Object.Destroy(go, lifetime);
                SpawnCount++;
                LastError = "";
                return go;
            }
            catch (Exception ex)
            {
                LastError = ex.Message ?? "exception";
                return null;
            }
        }

        /// <summary>True when the prefab <paramref name="name"/> exists (cached or in Resources/VFX). Never throws.</summary>
        public static bool Has(string name)
        {
            try
            {
                if (!Enabled) return false;
                if (string.IsNullOrEmpty(name)) return false;
                return Resolve(name) != null;
            }
            catch (Exception ex)
            {
                LastError = ex.Message ?? "exception";
                return false;
            }
        }

        /// <summary>Stops every emitter on <paramref name="instance"/> and Destroys it. Null-safe; never throws.</summary>
        public static void Stop(GameObject instance)
        {
            try
            {
                if (instance == null) return;
                ParticleSystem[] systems = instance.GetComponentsInChildren<ParticleSystem>(true);
                if (systems != null)
                {
                    for (int i = 0; i < systems.Length; i++)
                    {
                        ParticleSystem ps = systems[i];
                        if (ps != null) ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    }
                }
                if (Application.isPlaying) UnityEngine.Object.Destroy(instance);
            }
            catch (Exception ex)
            {
                LastError = ex.Message ?? "exception";
            }
        }

        /// <summary>
        /// Play-session reset (domain reload disabled): runs once before the first scene loads,
        /// clearing the cached prefabs, remembered misses, one-time warning marks, counters,
        /// LastError and re-enabling the spawner. Keeps a stale miss from a previous session from
        /// hiding a prefab that was authored since. ClearCache does the same minus Enabled.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForPlaySession()
        {
            ClearCache();
            Enabled = true;
        }

        /// <summary>
        /// Drops the cached prefabs, remembered misses and the one-time warning marks, and
        /// resets the read-outs (SpawnCount, LoadMissCount, LastError). Enabled is untouched.
        /// The prefabs themselves belong to Resources and are not destroyed. Tests / teardown.
        /// </summary>
        public static void ClearCache()
        {
            Cache.Clear();
            Missing.Clear();
            Warned.Clear();
            SpawnCount = 0;
            LoadMissCount = 0;
            LastError = "";
        }

        /// <summary>
        /// Seconds until a one-shot instance is destroyed:
        /// max(particle.duration + max start lifetime, 0.5) + 0.5, or 2.5 when the instance has
        /// no ParticleSystem. Null-safe.
        /// </summary>
        public static float ComputePlayLifetime(GameObject instance)
        {
            if (instance == null) return FallbackLifetimeSeconds;
            ParticleSystem[] systems = instance.GetComponentsInChildren<ParticleSystem>(true);
            if (systems == null || systems.Length == 0) return FallbackLifetimeSeconds;

            float best = 0f;
            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem ps = systems[i];
                if (ps == null) continue;
                ParticleSystem.MainModule main = ps.main;
                float duration = main.duration;
                if (float.IsNaN(duration) || float.IsInfinity(duration) || duration < 0f) duration = 0f;
                float life = main.startLifetime.constantMax;
                if (float.IsNaN(life) || float.IsInfinity(life) || life < 0f) life = 0f;
                float total = duration + life;
                if (total > best) best = total;
            }
            if (best < MinPlayLifetimeSeconds) best = MinPlayLifetimeSeconds;
            return best + PlayLifetimePaddingSeconds;
        }

        // ------------------------------------------------------------------ internals

        /// <summary>Cached prefab for name, else one Resources.Load; a miss is remembered (no retry) and warned once.</summary>
        private static GameObject Resolve(string name)
        {
            GameObject cached;
            if (Cache.TryGetValue(name, out cached))
            {
                if (cached != null) return cached;
                Cache.Remove(name);
            }
            if (Missing.Contains(name))
            {
                LastError = "missing VFX prefab: " + name;
                return null;
            }

            GameObject prefab = null;
            try
            {
                prefab = Resources.Load<GameObject>(ResourceFolder + name);
            }
            catch (Exception ex)
            {
                LastError = ex.Message ?? "exception";
                prefab = null;
            }

            if (prefab == null)
            {
                Missing.Add(name);
                LoadMissCount++;
                LastError = "missing VFX prefab: " + name;
                if (Warned.Add(name))
                {
                    Debug.LogWarning("Underlord: VfxSpawner found no VFX prefab at Resources/" + ResourceFolder + name
                        + "; spawns for it are skipped (this warning is shown once per name).");
                }
                return null;
            }

            Cache[name] = prefab;
            return prefab;
        }

        private static void PlayEmitters(GameObject go)
        {
            ParticleSystem[] systems = go.GetComponentsInChildren<ParticleSystem>(true);
            if (systems == null) return;
            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem ps = systems[i];
                if (ps != null) ps.Play(false);
            }
        }

        private static float NormalizeScale(float scale)
        {
            if (float.IsNaN(scale) || float.IsInfinity(scale) || scale <= 0f) return 1f;
            return scale;
        }
    }
}
