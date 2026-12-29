using System;
using System.Collections.Generic;
using System.Reflection;
using Underlord.Core;
using Underlord.Gameplay;
using UnityEngine;

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// VfxSpawner + VFX hooks (offline, UnityEngine stubbed): the static Play/Attach/Has/Stop/
    /// ClearCache contract Rocco's MixViewmodel calls, the missing-prefab no-op (LoadMiss once,
    /// warning once, no repeated Resources.Load), edit-mode no-op, cache reset, play lifetime
    /// formula, attach/stop semantics, the TributeDirector tribute_paid -> VFX_CashBurst hook on
    /// real Core, and source guards that each hook file calls the right prefab name at the right
    /// event. The real VFX prefabs (Resources/VFX/*, visual pipeline) are not present yet; the
    /// no-op path is what is verified here.
    /// </summary>
    public static partial class Tests
    {
        public static IEnumerable<KeyValuePair<string, Action>> VfxSpawnerTests()
        {
            List<KeyValuePair<string, Action>> l = new List<KeyValuePair<string, Action>>();
            l.Add(T("VfxSpawner_Contract_Signatures_And_Defaults", VfxSpawner_Contract_Signatures_And_Defaults));
            l.Add(T("VfxSpawner_EditMode_NotPlaying_PlayAttachNull_HasWorks", VfxSpawner_EditMode_NotPlaying_PlayAttachNull_HasWorks));
            l.Add(T("VfxSpawner_MissingPrefab_NoOp_MissOnce_WarnOnce_NoRetry", VfxSpawner_MissingPrefab_NoOp_MissOnce_WarnOnce_NoRetry));
            l.Add(T("VfxSpawner_Has_Cache_And_ClearCache_Resets", VfxSpawner_Has_Cache_And_ClearCache_Resets));
            l.Add(T("VfxSpawner_Play_Existing_Instantiate_Name_Pos_Scale_Play_DestroyDelay", VfxSpawner_Play_Existing_Instantiate_Name_Pos_Scale_Play_DestroyDelay));
            l.Add(T("VfxSpawner_Play_LifetimeFormula_And_Fallback", VfxSpawner_Play_LifetimeFormula_And_Fallback));
            l.Add(T("VfxSpawner_Attach_ParentOffset_Stop_Lifetime_NullAnchor", VfxSpawner_Attach_ParentOffset_Stop_Lifetime_NullAnchor));
            l.Add(T("VfxSpawner_Disabled_NoOp_NoLoad", VfxSpawner_Disabled_NoOp_NoLoad));
            l.Add(T("VfxSpawner_NeverThrows_BadInputs_And_LoadExceptions", VfxSpawner_NeverThrows_BadInputs_And_LoadExceptions));
            l.Add(T("VfxSpawner_PrefabNameContract_NineNames_Exact", VfxSpawner_PrefabNameContract_NineNames_Exact));
            l.Add(T("TributeDirector_TributePaid_PlaysCashBurst_OncePerEvent", TributeDirector_TributePaid_PlaysCashBurst_OncePerEvent));
            l.Add(T("VfxHooks_SourceGuards_RightPrefabs_AtRightEvents", VfxHooks_SourceGuards_RightPrefabs_AtRightEvents));
            l.Add(T("VfxSpawner_RuntimeInitialize_SubsystemRegistration_ResetsSessionState", VfxSpawner_RuntimeInitialize_SubsystemRegistration_ResetsSessionState));
            return l;
        }

        // ------------------------------------------------------------------ fixture

        private static void VfxFixtureReset()
        {
            VfxSpawner.Enabled = true;
            VfxSpawner.ClearCache();
            Application.isPlaying = true;
            Camera.main = null;
            UnityEngine.Resources.Clear();
            UnityEngine.Object.DestroyCalls.Clear();
            UnityEngine.Object.Instantiated.Clear();
            UnityEngine.Object.SceneObjects.Clear();
            UnityEngine.Debug.Clear();
            UnityEngine.Time.time = 0f;
            UnityEngine.Time.frameCount = 0;
            UnityEngine.Time.deltaTime = 0f;
        }

        private static void VfxFixtureTeardown()
        {
            VfxSpawner.Enabled = true;
            VfxSpawner.ClearCache();
            Application.isPlaying = false;
            Camera.main = null;
            UnityEngine.Resources.Clear();
            UnityEngine.Object.DestroyCalls.Clear();
            UnityEngine.Object.Instantiated.Clear();
            UnityEngine.Debug.Clear();
            UnityEngine.Time.time = 0f;
            UnityEngine.Time.frameCount = 0;
        }

        /// <summary>Builds a stub prefab (root ParticleSystem with duration/lifetime; extra emitters optional) and puts it at Resources/VFX/&lt;name&gt;.</summary>
        private static GameObject MakeVfxPrefab(string resourceName, float duration, float lifetime, int particleSystems = 1, int childEmitters = 0)
        {
            GameObject go = new GameObject("PrefabAsset_" + resourceName);
            for (int i = 0; i < particleSystems; i++)
            {
                ParticleSystem ps = go.AddComponent<ParticleSystem>();
                ps.main.duration = duration + i;
                ps.main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime);
            }
            for (int c = 0; c < childEmitters; c++)
            {
                GameObject child = new GameObject("Emitter_" + c);
                ParticleSystem ps = child.AddComponent<ParticleSystem>();
                ps.main.duration = duration + 10f + c;
                ps.main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime);
                child.transform.SetParent(go.transform, false);
            }
            UnityEngine.Resources.Store["VFX/" + resourceName] = go;
            return go;
        }

        private static int WarningCount(string needle)
        {
            int n = 0;
            for (int i = 0; i < UnityEngine.Debug.Warnings.Count; i++)
            {
                if (UnityEngine.Debug.Warnings[i] != null && UnityEngine.Debug.Warnings[i].Contains(needle)) n++;
            }
            return n;
        }

        // ------------------------------------------------------------------ 1. contract

        private static void VfxSpawner_Contract_Signatures_And_Defaults()
        {
            Type t = typeof(VfxSpawner);
            Check.True(t.IsAbstract && t.IsSealed, "VfxSpawner is a static class");

            MethodInfo play = t.GetMethod("Play", BindingFlags.Public | BindingFlags.Static, null,
                new[] { typeof(string), typeof(Vector3), typeof(Transform), typeof(float) }, null);
            Check.True(play != null, "Play(string, Vector3, Transform, float) exists");
            Check.Equal(typeof(GameObject), play.ReturnType, "Play returns GameObject");
            ParameterInfo[] pp = play.GetParameters();
            Check.True(pp[2].HasDefaultValue && pp[2].DefaultValue == null, "Play parent default null");
            Check.True(pp[3].HasDefaultValue && (float)pp[3].DefaultValue == 1f, "Play scale default 1");

            MethodInfo attach = t.GetMethod("Attach", BindingFlags.Public | BindingFlags.Static, null,
                new[] { typeof(string), typeof(Transform), typeof(Vector3), typeof(float), typeof(float) }, null);
            Check.True(attach != null, "Attach(string, Transform, Vector3, float, float) exists");
            Check.Equal(typeof(GameObject), attach.ReturnType, "Attach returns GameObject");
            ParameterInfo[] ap = attach.GetParameters();
            Check.True(ap[3].HasDefaultValue && (float)ap[3].DefaultValue == 1f, "Attach scale default 1");
            Check.True(ap[4].HasDefaultValue && (float)ap[4].DefaultValue == 0f, "Attach lifetime default 0");

            MethodInfo has = t.GetMethod("Has", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
            Check.True(has != null && has.ReturnType == typeof(bool), "Has(string) -> bool");
            MethodInfo stop = t.GetMethod("Stop", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(GameObject) }, null);
            Check.True(stop != null && stop.ReturnType == typeof(void), "Stop(GameObject) -> void");
            MethodInfo clear = t.GetMethod("ClearCache", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
            Check.True(clear != null && clear.ReturnType == typeof(void), "ClearCache() -> void");

            PropertyInfo lastError = t.GetProperty("LastError", BindingFlags.Public | BindingFlags.Static);
            Check.True(lastError != null && lastError.PropertyType == typeof(string) && lastError.CanRead, "LastError string read-out");
            PropertyInfo spawn = t.GetProperty("SpawnCount", BindingFlags.Public | BindingFlags.Static);
            Check.True(spawn != null && spawn.PropertyType == typeof(int), "SpawnCount int read-out");
            PropertyInfo miss = t.GetProperty("LoadMissCount", BindingFlags.Public | BindingFlags.Static);
            Check.True(miss != null && miss.PropertyType == typeof(int), "LoadMissCount int read-out");
            PropertyInfo enabled = t.GetProperty("Enabled", BindingFlags.Public | BindingFlags.Static);
            Check.True(enabled != null && enabled.PropertyType == typeof(bool) && enabled.CanRead && enabled.CanWrite, "Enabled bool read/write, default true");

            Check.True(VfxSpawner.Enabled, "Enabled defaults to true");
            Check.Equal("", VfxSpawner.LastError, "LastError starts empty");
            Check.Equal(0, VfxSpawner.SpawnCount, "SpawnCount starts 0");
            Check.Equal(0, VfxSpawner.LoadMissCount, "LoadMissCount starts 0");

            // no Update loop / no coroutine runner in the static class: source-level guard
            string src = ReadSource("Gameplay/Presentation/VfxSpawner.cs");
            Check.False(src.Contains("void Update("), "VfxSpawner has no Update method");
            Check.False(src.Contains("IEnumerator"), "VfxSpawner has no coroutine");
            Check.False(src.Contains("MonoBehaviour"), "VfxSpawner adds no MonoBehaviour");
        }

        // ------------------------------------------------------------------ 2. edit mode

        private static void VfxSpawner_EditMode_NotPlaying_PlayAttachNull_HasWorks()
        {
            try
            {
                VfxFixtureReset();
                MakeVfxPrefab("VFX_CashBurst", 1f, 1f);
                Application.isPlaying = false;
                Transform anchor = new GameObject("Anchor").transform;

                Check.True(VfxSpawner.Play("VFX_CashBurst", new Vector3(1f, 2f, 3f)) == null, "Play is null in edit mode");
                Check.True(VfxSpawner.Play("VFX_CashBurst", Vector3.zero, anchor, 2f) == null, "Play(parent) is null in edit mode");
                Check.True(VfxSpawner.Attach("VFX_CashBurst", anchor, Vector3.zero) == null, "Attach is null in edit mode");
                Check.Equal(0, VfxSpawner.SpawnCount, "edit mode: nothing spawned");
                Check.Equal(0, UnityEngine.Object.Instantiated.Count, "edit mode: nothing instantiated");
                Check.True(VfxSpawner.LastError.Length > 0, "edit mode: LastError explains the no-op");
                Check.Equal(0, UnityEngine.Resources.LoadsAttempted, "edit mode: Play/Attach never hit Resources.Load");

                // Has only checks prefab existence (works in the editor)
                Check.True(VfxSpawner.Has("VFX_CashBurst"), "Has true in edit mode when the prefab exists");
                Check.Equal(1, UnityEngine.Resources.LoadsAttempted, "Has loaded once");
            }
            finally
            {
                VfxFixtureTeardown();
            }
        }

        // ------------------------------------------------------------------ 3. missing prefab

        private static void VfxSpawner_MissingPrefab_NoOp_MissOnce_WarnOnce_NoRetry()
        {
            try
            {
                VfxFixtureReset();
                // no prefabs in Resources.Store: the normal state until the visual pipeline authors them
                for (int i = 0; i < 6; i++)
                {
                    Check.True(VfxSpawner.Play("VFX_CashBurst", new Vector3(i, 0f, 0f)) == null, "missing prefab: Play returns null");
                }
                Check.Equal(0, VfxSpawner.SpawnCount, "missing prefab: SpawnCount 0");
                Check.Equal(1, VfxSpawner.LoadMissCount, "missing prefab: LoadMissCount increments once");
                Check.Equal(1, UnityEngine.Resources.LoadsAttempted, "missing prefab: Resources.Load attempted once (miss remembered)");
                Check.Equal("VFX/VFX_CashBurst", UnityEngine.Resources.LoadCalls[0], "load path is VFX/ + name");
                Check.Equal(1, WarningCount("VFX_CashBurst"), "missing prefab: Debug.LogWarning once");
                Check.True(VfxSpawner.LastError.Contains("VFX_CashBurst"), "LastError names the missing prefab");
                Check.Equal(0, UnityEngine.Object.DestroyCalls.Count, "missing prefab: nothing scheduled for destroy");

                // remembered miss: Has / Attach do not retry or re-warn
                Check.False(VfxSpawner.Has("VFX_CashBurst"), "Has false for a missing prefab");
                Transform anchor = new GameObject("Anchor").transform;
                Check.True(VfxSpawner.Attach("VFX_CashBurst", anchor, Vector3.zero) == null, "Attach null for a missing prefab");
                Check.Equal(1, UnityEngine.Resources.LoadsAttempted, "missing prefab: still one Load after Has/Attach");
                Check.Equal(1, VfxSpawner.LoadMissCount, "missing prefab: still one miss after Has/Attach");
                Check.Equal(1, WarningCount("VFX_CashBurst"), "missing prefab: still one warning");
                Check.Equal(1, VfxSpawner.MissingCount, "one missing name remembered");

                // a second missing name gets its own miss + warning
                Check.True(VfxSpawner.Play("VFX_GrowDust", Vector3.zero) == null, "second missing prefab: null");
                Check.Equal(2, VfxSpawner.LoadMissCount, "two misses");
                Check.Equal(2, UnityEngine.Resources.LoadsAttempted, "two loads");
                Check.Equal(1, WarningCount("VFX_GrowDust"), "second name warned once");
                Check.Equal(2, VfxSpawner.MissingCount, "two missing names remembered");

                // a present prefab is unaffected by the remembered misses
                MakeVfxPrefab("VFX_PoliceStrobe", 0.4f, 0.3f);
                Check.True(VfxSpawner.Has("VFX_PoliceStrobe"), "present prefab Has true");
                Check.Equal(2, VfxSpawner.LoadMissCount, "present prefab does not add a miss");
                Check.Equal(0, WarningCount("VFX_PoliceStrobe"), "present prefab does not warn");
            }
            finally
            {
                VfxFixtureTeardown();
            }
        }

        // ------------------------------------------------------------------ 4. Has / cache / ClearCache

        private static void VfxSpawner_Has_Cache_And_ClearCache_Resets()
        {
            try
            {
                VfxFixtureReset();
                MakeVfxPrefab("VFX_CashBurst", 0.5f, 0.5f);

                Check.True(VfxSpawner.Has("VFX_CashBurst"), "Has true");
                Check.Equal(1, UnityEngine.Resources.LoadsAttempted, "Has loads once");
                Check.Equal(1, VfxSpawner.CachedCount, "CachedCount 1");
                Check.True(VfxSpawner.Has("VFX_CashBurst"), "Has true again");
                Check.Equal(1, UnityEngine.Resources.LoadsAttempted, "second Has served from the cache");

                Check.True(VfxSpawner.Play("VFX_CashBurst", Vector3.zero) != null, "Play from cache");
                Check.Equal(1, UnityEngine.Resources.LoadsAttempted, "Play served from the cache");
                Check.Equal(1, VfxSpawner.SpawnCount, "SpawnCount 1");
                Check.Equal(0, VfxSpawner.LoadMissCount, "no miss");

                Check.True(VfxSpawner.Play("VFX_Nope", Vector3.zero) == null, "miss recorded");
                Check.Equal(1, VfxSpawner.LoadMissCount, "miss counted");

                VfxSpawner.ClearCache();
                Check.Equal(0, VfxSpawner.CachedCount, "ClearCache drops cached prefabs");
                Check.Equal(0, VfxSpawner.MissingCount, "ClearCache drops remembered misses");
                Check.Equal(0, VfxSpawner.SpawnCount, "ClearCache resets SpawnCount");
                Check.Equal(0, VfxSpawner.LoadMissCount, "ClearCache resets LoadMissCount");
                Check.Equal("", VfxSpawner.LastError, "ClearCache resets LastError");
                Check.True(VfxSpawner.Enabled, "ClearCache leaves Enabled true");

                // after the reset the same names are looked up again
                Check.True(VfxSpawner.Has("VFX_CashBurst"), "Has after ClearCache");
                Check.Equal(3, UnityEngine.Resources.LoadsAttempted, "reloaded after ClearCache (2 before + 1 now)");
                Check.False(VfxSpawner.Has("VFX_Nope"), "miss after ClearCache");
                Check.Equal(4, UnityEngine.Resources.LoadsAttempted, "miss retried once after ClearCache (1 load)");
                Check.Equal(1, VfxSpawner.LoadMissCount, "miss counted again after ClearCache");
                Check.False(VfxSpawner.Has("VFX_Nope"), "miss remembered again");
                Check.Equal(4, UnityEngine.Resources.LoadsAttempted, "second remembered miss after ClearCache does not reload");
                Check.Equal(2, WarningCount("VFX_Nope"), "warning allowed once again after ClearCache (teardown semantics)");

                VfxSpawner.Enabled = false;
                VfxSpawner.ClearCache();
                Check.False(VfxSpawner.Enabled, "ClearCache does not re-enable the spawner");
            }
            finally
            {
                VfxFixtureTeardown();
            }
        }

        // ------------------------------------------------------------------ 5. Play

        private static void VfxSpawner_Play_Existing_Instantiate_Name_Pos_Scale_Play_DestroyDelay()
        {
            try
            {
                VfxFixtureReset();
                // prefab asset has an internal name; the spawned object must use the prefab NAME (deterministic naming)
                GameObject prefab = MakeVfxPrefab("VFX_CashBurst", 1f, 2f, 2);
                prefab.name = "CashBurst_SourceAsset";
                ParticleSystem source0 = prefab.GetComponentsInChildren<ParticleSystem>(true)[0];

                GameObject holder = new GameObject("Till");
                holder.transform.position = new Vector3(10f, 0f, 5f);

                GameObject fx = VfxSpawner.Play("VFX_CashBurst", new Vector3(1.5f, 2.25f, -3f), holder.transform, 1.5f);
                Check.True(fx != null, "Play returns the instance");
                Check.Equal("VFX_CashBurst", fx.name, "child object name = prefab name");
                Check.True(ReferenceEquals(fx.transform.parent, holder.transform), "parented under the given parent");
                Check.Near(1.5f, fx.transform.position.x, 1e-4f, "world x");
                Check.Near(2.25f, fx.transform.position.y, 1e-4f, "world y");
                Check.Near(-3f, fx.transform.position.z, 1e-4f, "world z");
                Check.Near(1.5f, fx.transform.localScale.x, 1e-4f, "scale x");
                Check.Near(1.5f, fx.transform.localScale.y, 1e-4f, "scale y");
                Check.Near(1.5f, fx.transform.localScale.z, 1e-4f, "scale z");

                ParticleSystem[] systems = fx.GetComponentsInChildren<ParticleSystem>(true);
                Check.Equal(2, systems.Length, "both emitters cloned");
                for (int i = 0; i < systems.Length; i++)
                {
                    Check.True(systems[i].playCalls >= 1, "ParticleSystem.Play called on emitter " + i);
                    Check.True(systems[i].playing, "emitter " + i + " playing");
                }
                Check.Equal(0, source0.playCalls, "the prefab asset itself is never played");

                Check.Equal(1, VfxSpawner.SpawnCount, "SpawnCount 1");
                Check.Equal(1, UnityEngine.Object.DestroyCalls.Count, "one auto-destroy scheduled");
                Check.True(ReferenceEquals(UnityEngine.Object.DestroyCalls[0].Key, fx), "auto-destroy targets the instance");
                // emitters: durations 1 and 2, lifetime 2 -> max(3, 4) = 4 -> +0.5 = 4.5 s
                Check.Near(4.5f, UnityEngine.Object.DestroyCalls[0].Value, 1e-4f, "destroy delay = max(duration + lifetime) + 0.5");

                // root spawn (parent null) + scale default
                GameObject root = VfxSpawner.Play("VFX_CashBurst", new Vector3(7f, 8f, 9f));
                Check.True(root != null && root.transform.parent == null, "no parent -> root instance");
                Check.Near(7f, root.transform.position.x, 1e-4f, "root world x");
                Check.Near(1f, root.transform.localScale.x, 1e-4f, "default scale 1");
                Check.Equal(2, VfxSpawner.SpawnCount, "SpawnCount 2");
            }
            finally
            {
                VfxFixtureTeardown();
            }
        }

        // ------------------------------------------------------------------ 6. lifetime formula

        private static void VfxSpawner_Play_LifetimeFormula_And_Fallback()
        {
            try
            {
                VfxFixtureReset();

                // no particle system at all -> fallback 2.5 s
                UnityEngine.Resources.Store["VFX/VFX_Empty"] = new GameObject("Empty");
                Check.True(VfxSpawner.Play("VFX_Empty", Vector3.zero) != null, "empty prefab spawns");
                Check.Near(2.5f, UnityEngine.Object.DestroyCalls[0].Value, 1e-4f, "no emitters -> fallback 2.5 s");

                // below the 0.5 s floor -> 0.5 + 0.5 = 1.0 s
                MakeVfxPrefab("VFX_Short", 0.2f, 0.1f);
                VfxSpawner.Play("VFX_Short", Vector3.zero);
                Check.Near(1.0f, UnityEngine.Object.DestroyCalls[1].Value, 1e-4f, "0.3 s total clamps to the 0.5 s floor + 0.5 s");

                // exact formula: duration 0.5 + lifetime 0.5 = 1.0 -> +0.5 = 1.5 s
                MakeVfxPrefab("VFX_Fifty", 0.5f, 0.5f);
                VfxSpawner.Play("VFX_Fifty", Vector3.zero);
                Check.Near(1.5f, UnityEngine.Object.DestroyCalls[2].Value, 1e-4f, "0.5 + 0.5 -> 1.5 s");

                // child emitters count: root 1+1=2 s, child 11+1=12 s -> 12.5 s
                MakeVfxPrefab("VFX_ChildEmitter", 1f, 1f, 1, 1);
                VfxSpawner.Play("VFX_ChildEmitter", Vector3.zero);
                Check.Near(12.5f, UnityEngine.Object.DestroyCalls[3].Value, 1e-4f, "child emitter with the longest lifetime wins");

                // negative / NaN values are treated as 0 (never a negative destroy delay)
                MakeVfxPrefab("VFX_Bad", 0.5f, 2f);
                ParticleSystem bad = UnityEngine.Resources.Store["VFX/VFX_Bad"] as GameObject != null
                    ? ((GameObject)UnityEngine.Resources.Store["VFX/VFX_Bad"]).GetComponent<ParticleSystem>()
                    : null;
                bad.main.startLifetime = new ParticleSystem.MinMaxCurve(float.NaN);
                VfxSpawner.Play("VFX_Bad", Vector3.zero);
                Check.Near(1.0f, UnityEngine.Object.DestroyCalls[4].Value, 1e-4f, "NaN lifetime treated as 0 -> 0.5 floor + 0.5");
            }
            finally
            {
                VfxFixtureTeardown();
            }
        }

        // ------------------------------------------------------------------ 7. Attach / Stop

        private static void VfxSpawner_Attach_ParentOffset_Stop_Lifetime_NullAnchor()
        {
            try
            {
                VfxFixtureReset();
                MakeVfxPrefab("VFX_GrowDust", 2f, 1f);
                Transform anchor = new GameObject("GrowStation").transform;

                // null anchor: silent no-op, no load
                Check.True(VfxSpawner.Attach("VFX_GrowDust", null, Vector3.zero) == null, "null anchor -> null");
                Check.Equal(0, UnityEngine.Resources.LoadsAttempted, "null anchor: no Resources.Load");

                // looping attach: parented, offset, scale, played, NO timed destroy (lifetime 0)
                GameObject fx = VfxSpawner.Attach("VFX_GrowDust", anchor, new Vector3(0f, 1.6f, 0f), 1f, 0f);
                Check.True(fx != null, "Attach returns the instance");
                Check.Equal("VFX_GrowDust", fx.name, "attached object name = prefab name");
                Check.True(ReferenceEquals(fx.transform.parent, anchor), "parented under the anchor");
                Check.Near(0f, fx.transform.localPosition.x, 1e-4f, "local offset x");
                Check.Near(1.6f, fx.transform.localPosition.y, 1e-4f, "local offset y");
                Check.Near(0f, fx.transform.localPosition.z, 1e-4f, "local offset z");
                Check.Near(1f, fx.transform.localScale.x, 1e-4f, "scale 1");
                ParticleSystem ps = fx.GetComponent<ParticleSystem>();
                Check.True(ps != null && ps.playCalls >= 1 && ps.playing, "attached emitter played");
                Check.Equal(0, UnityEngine.Object.DestroyCalls.Count, "lifetime 0 -> no timed destroy (dies with the anchor)");
                Check.Equal(1, VfxSpawner.SpawnCount, "SpawnCount 1");

                // lifetime > 0 -> timed destroy + scale + looping emitter stays alive until then
                GameObject glowed = VfxSpawner.Attach("VFX_GrowDust", anchor, new Vector3(0f, 1.1f, 0f), 2f, 6f);
                Check.True(glowed != null, "second attach");
                Check.Near(2f, glowed.transform.localScale.x, 1e-4f, "scale 2");
                Check.Near(1.1f, glowed.transform.localPosition.y, 1e-4f, "offset 1.1");
                Check.Equal(1, UnityEngine.Object.DestroyCalls.Count, "timed destroy scheduled");
                Check.True(ReferenceEquals(UnityEngine.Object.DestroyCalls[0].Key, glowed), "timed destroy targets the attached instance");
                Check.Near(6f, UnityEngine.Object.DestroyCalls[0].Value, 1e-4f, "lifetime 6 s");
                Check.Equal(2, VfxSpawner.SpawnCount, "SpawnCount 2");

                // Stop: stops every emitter and destroys the instance now
                VfxSpawner.Stop(fx);
                Check.Equal(1, ps.stopCalls, "Stop stops the emitter");
                Check.False(ps.playing, "emitter no longer playing");
                Check.Equal(2, UnityEngine.Object.DestroyCalls.Count, "Stop destroys the instance");
                Check.True(ReferenceEquals(UnityEngine.Object.DestroyCalls[1].Key, fx), "Stop destroys the right object");
                Check.Near(0f, UnityEngine.Object.DestroyCalls[1].Value, 1e-4f, "Stop destroys immediately (delay 0)");

                // Stop(null) is a no-op
                VfxSpawner.Stop(null);
                Check.Equal(2, UnityEngine.Object.DestroyCalls.Count, "Stop(null) adds no destroy");

                // missing prefab Attach: null, counted as a miss once
                Check.True(VfxSpawner.Attach("VFX_NotThere", anchor, Vector3.zero, 1f, 2f) == null, "missing attach -> null");
                Check.True(VfxSpawner.Attach("VFX_NotThere", anchor, Vector3.zero, 1f, 2f) == null, "missing attach again -> null");
                Check.Equal(1, VfxSpawner.LoadMissCount, "missing attach: one miss");
                Check.Equal(1, WarningCount("VFX_NotThere"), "missing attach: one warning");
            }
            finally
            {
                VfxFixtureTeardown();
            }
        }

        // ------------------------------------------------------------------ 8. Enabled

        private static void VfxSpawner_Disabled_NoOp_NoLoad()
        {
            try
            {
                VfxFixtureReset();
                MakeVfxPrefab("VFX_CashBurst", 1f, 1f);
                Transform anchor = new GameObject("Anchor").transform;
                VfxSpawner.Enabled = false;

                Check.True(VfxSpawner.Play("VFX_CashBurst", Vector3.zero) == null, "disabled: Play null");
                Check.True(VfxSpawner.Attach("VFX_CashBurst", anchor, Vector3.zero) == null, "disabled: Attach null");
                Check.False(VfxSpawner.Has("VFX_CashBurst"), "disabled: Has false");
                Check.Equal(0, UnityEngine.Resources.LoadsAttempted, "disabled: no load");
                Check.Equal(0, VfxSpawner.SpawnCount, "disabled: nothing spawned");
                Check.Equal(0, VfxSpawner.LoadMissCount, "disabled: no miss counted");
                Check.Equal(0, UnityEngine.Debug.Warnings.Count, "disabled: no warning");

                VfxSpawner.Enabled = true;
                Check.True(VfxSpawner.Has("VFX_CashBurst"), "re-enabled: Has true");
                Check.Equal(1, UnityEngine.Resources.LoadsAttempted, "re-enabled: loads once");
                Check.True(VfxSpawner.Play("VFX_CashBurst", Vector3.zero) != null, "re-enabled: Play works");
                Check.Equal(1, VfxSpawner.SpawnCount, "re-enabled: SpawnCount 1");
            }
            finally
            {
                VfxFixtureTeardown();
            }
        }

        // ------------------------------------------------------------------ 9. never throws

        private static void VfxSpawner_NeverThrows_BadInputs_And_LoadExceptions()
        {
            try
            {
                VfxFixtureReset();
                Check.True(VfxSpawner.Play(null, Vector3.zero) == null, "Play(null) -> null, no throw");
                Check.True(VfxSpawner.Play("", Vector3.zero) == null, "Play(\"\") -> null, no throw");
                Check.True(VfxSpawner.Attach(null, new GameObject("A").transform, Vector3.zero) == null, "Attach(null) -> null, no throw");
                Check.True(VfxSpawner.Attach("", new GameObject("A").transform, Vector3.zero) == null, "Attach(\"\") -> null, no throw");
                Check.False(VfxSpawner.Has(null), "Has(null) false");
                Check.False(VfxSpawner.Has(""), "Has(\"\") false");
                VfxSpawner.Stop(null);
                Check.Equal(0, UnityEngine.Resources.LoadsAttempted, "empty names never reach Resources.Load");
                Check.Equal(0, VfxSpawner.LoadMissCount, "empty names are not counted as missing prefabs");
                Check.Equal(0, UnityEngine.Debug.Warnings.Count, "empty names do not warn");

                // scale <= 0 / NaN normalises to 1
                MakeVfxPrefab("VFX_CashBurst", 1f, 1f);
                GameObject a = VfxSpawner.Play("VFX_CashBurst", Vector3.zero, null, 0f);
                Check.Near(1f, a.transform.localScale.x, 1e-4f, "scale 0 -> 1");
                GameObject b = VfxSpawner.Play("VFX_CashBurst", Vector3.zero, null, float.NaN);
                Check.Near(1f, b.transform.localScale.x, 1e-4f, "scale NaN -> 1");

                // Resources.Load throwing is swallowed (returns null, no exception escapes)
                VfxSpawner.ClearCache();
                UnityEngine.Resources.ThrowOnLoad = true;
                GameObject c = null;
                bool threw = false;
                try { c = VfxSpawner.Play("VFX_Boom", Vector3.zero); }
                catch (Exception) { threw = true; }
                Check.False(threw, "Play never throws even when Resources.Load throws");
                Check.True(c == null, "Play null when the load throws");
                Check.Equal(1, VfxSpawner.LoadMissCount, "a throwing load counts as one miss");
                UnityEngine.Resources.ThrowOnLoad = false;
            }
            finally
            {
                VfxFixtureTeardown();
            }
        }

        // ------------------------------------------------------------------ 10. prefab names

        private static void VfxSpawner_PrefabNameContract_NineNames_Exact()
        {
            string[] expected =
            {
                "VFX_StillSteam", "VFX_PourSplash", "VFX_GrowDust", "VFX_StreetDustMotes", "VFX_CashBurst",
                "VFX_PoliceStrobe", "VFX_Effect_BigHead", "VFX_Effect_NeonGlow", "VFX_Effect_Hoppy"
            };
            Check.Seq(expected, VfxSpawner.PrefabNames, "VfxSpawner.PrefabNames = the 9 contract names");
            Check.Equal("VFX/", VfxSpawner.ResourceFolder, "ResourceFolder is VFX/");
            Check.Equal("VFX_StillSteam", VfxSpawner.PrefabStillSteam, "PrefabStillSteam");
            Check.Equal("VFX_PourSplash", VfxSpawner.PrefabPourSplash, "PrefabPourSplash");
            Check.Equal("VFX_GrowDust", VfxSpawner.PrefabGrowDust, "PrefabGrowDust");
            Check.Equal("VFX_StreetDustMotes", VfxSpawner.PrefabStreetDustMotes, "PrefabStreetDustMotes");
            Check.Equal("VFX_CashBurst", VfxSpawner.PrefabCashBurst, "PrefabCashBurst");
            Check.Equal("VFX_PoliceStrobe", VfxSpawner.PrefabPoliceStrobe, "PrefabPoliceStrobe");
            Check.Equal("VFX_Effect_BigHead", VfxSpawner.PrefabEffectBigHead, "PrefabEffectBigHead");
            Check.Equal("VFX_Effect_NeonGlow", VfxSpawner.PrefabEffectNeonGlow, "PrefabEffectNeonGlow");
            Check.Equal("VFX_Effect_Hoppy", VfxSpawner.PrefabEffectHoppy, "PrefabEffectHoppy");
        }

        // ------------------------------------------------------------------ 11. TributeDirector hook (real Core)

        private static void TributeDirector_TributePaid_PlaysCashBurst_OncePerEvent()
        {
            TributeDirector director = null;
            try
            {
                VfxFixtureReset();
                MakeVfxPrefab("VFX_CashBurst", 0.5f, 0.5f);

                GameManager gm = NewGame();
                gm.State.tickIndex = 142;
                gm.State.player.cleanCash = 1240;
                SetInstance(gm);

                GameObject playerGo = new GameObject("Player");
                playerGo.transform.position = new Vector3(2f, 0f, 3f);
                GameObject camGo = new GameObject("PlayerCamera");
                Camera cam = camGo.AddComponent<Camera>();
                cam.transform.SetParent(playerGo.transform, false);
                Camera.main = cam;

                director = Attach<TributeDirector>("TributeDirectorFx");
                InvokePrivate(director, "OnEnable");

                // no burst before any payment
                Check.Equal(0, VfxSpawner.SpawnCount, "no burst before a payment");

                // non-payment events do nothing
                GameEvents.RaiseWorldEvent(new WorldEvent(142, "ashford", WorldEventTypes.TributeStalled, "", "", "x"));
                GameEvents.RaiseWorldEvent(new WorldEvent(142, "ashford", WorldEventTypes.TributeDefaulted, "", "", "x"));
                GameEvents.RaiseWorldEvent(null);
                Check.Equal(0, VfxSpawner.SpawnCount, "other / null world events do not spawn");

                // the real payment: GameManager.TryPayTributeClean -> Core PayClean -> tribute_paid world event
                CoreResult paid = gm.TryPayTributeClean();
                Check.True(paid.success, "TryPayTributeClean succeeds");
                Check.Equal(1, VfxSpawner.SpawnCount, "one cash burst per successful payment");
                Check.Equal(1, UnityEngine.Object.Instantiated.Count, "one cash burst instance");
                GameObject burst = UnityEngine.Object.Instantiated[0];
                Check.Equal("VFX_CashBurst", burst.name, "burst prefab is VFX_CashBurst");
                Check.Near(2f, burst.transform.position.x, 1e-4f, "burst x = player x");
                Check.Near(1.2f, burst.transform.position.y, 1e-4f, "burst y = player y + 1.2");
                Check.Near(3f, burst.transform.position.z, 1e-4f, "burst z = player z");
                Check.Near(1.5f, UnityEngine.Object.DestroyCalls[0].Value, 1e-4f, "burst auto-destroy = 0.5 + 0.5 + 0.5");

                // same-frame duplicate tribute_paid is guarded
                GameEvents.RaiseWorldEvent(new WorldEvent(142, "ashford", WorldEventTypes.TributePaid, "", "", "dup"));
                Check.Equal(1, VfxSpawner.SpawnCount, "same-frame duplicate would not double-spawn");

                // a payment event in a later frame plays again (second week)
                UnityEngine.Time.frameCount = 1;
                GameEvents.RaiseWorldEvent(new WorldEvent(310, "ashford", WorldEventTypes.TributePaid, "", "", "week 2"));
                Check.Equal(2, VfxSpawner.SpawnCount, "next-frame tribute_paid plays again");

                // no player / camera: silent no-op (no spawn, no throw). Drop the cached probe and
                // throttle the re-lookup so ResolveFxPlayer sees no Camera.main during this event.
                UnityEngine.Time.frameCount = 2;
                Camera.main = null;
                SetField(director, "_fxPlayerProbe", null);
                SetField(director, "_fxPlayerProbeRetry", UnityEngine.Time.time + 10f);
                GameEvents.RaiseWorldEvent(new WorldEvent(400, "ashford", WorldEventTypes.TributePaid, "", "", "no camera"));
                Check.Equal(2, VfxSpawner.SpawnCount, "no player/camera: skipped silently");
                Check.True(UnityEngine.Debug.Errors.Count == 0, "no player/camera: no error logged");

                // a refused payment (not enough clean cash) raises no tribute_paid -> no burst
                Camera.main = cam;
                SetField(director, "_fxPlayerProbe", null);
                SetField(director, "_fxPlayerProbeRetry", 0f);
                GameManager poor = NewGame();
                poor.State.tickIndex = 142;
                poor.State.player.cleanCash = 10;
                SetInstance(poor);
                UnityEngine.Time.frameCount = 3;
                Check.False(poor.TryPayTributeClean().success, "poor fixture: payment refused");
                Check.Equal(2, VfxSpawner.SpawnCount, "refused payment plays no burst");

                // unsubscribed after OnDisable
                InvokePrivate(director, "OnDisable");
                UnityEngine.Time.frameCount = 4;
                GameEvents.RaiseWorldEvent(new WorldEvent(500, "ashford", WorldEventTypes.TributePaid, "", "", "after disable"));
                Check.Equal(2, VfxSpawner.SpawnCount, "no burst after OnDisable");
            }
            finally
            {
                if (director != null) { try { InvokePrivate(director, "OnDisable"); } catch { } }
                VfxFixtureTeardown();
            }
        }

        // ------------------------------------------------------------------ 12. source guards

        private static void VfxHooks_SourceGuards_RightPrefabs_AtRightEvents()
        {
            // SaleCounterInteractable: VFX_CashBurst from the SalePoint.Sold handler (HandleSold)
            string sale = ReadSource("Gameplay/Interactables/SaleCounterInteractable.cs");
            int saleSold = sale.IndexOf("private void HandleSold(SaleResult sale)", StringComparison.Ordinal);
            int salePlay = sale.IndexOf("VfxSpawner.Play(\"VFX_CashBurst\"", StringComparison.Ordinal);
            Check.True(saleSold >= 0 && salePlay > saleSold, "sale counter: cash burst plays inside HandleSold (SalePoint.Sold)");
            Check.True(sale.Contains("PlaySaleFx();"), "sale counter: HandleSold calls PlaySaleFx");
            Check.True(sale.Contains("if (frame == _lastFxFrame) return;"), "sale counter: same-frame guard");
            Check.True(sale.Contains("cashBurstHeight = 1f"), "sale counter: slight y lift serialized (default 1 m)");
            Check.Equal(1, CountOccurrences(sale, "VfxSpawner.Play("), "sale counter: one spawn call site");

            // TributeDirector: VFX_CashBurst on the real tribute_paid world event
            string tribute = ReadSource("Gameplay/AI/TributeDirector.cs");
            Check.True(tribute.Contains("GameEvents.OnWorldEvent += HandleWorldEvent;"), "tribute: subscribes to GameEvents.OnWorldEvent");
            Check.True(tribute.Contains("GameEvents.OnWorldEvent -= HandleWorldEvent;"), "tribute: unsubscribes");
            Check.True(tribute.Contains("worldEvent.type != WorldEventTypes.TributePaid"), "tribute: keys on WorldEventTypes.TributePaid");
            Check.True(tribute.Contains("VfxSpawner.Play(\"VFX_CashBurst\", player.position + Vector3.up * TributeFxHeight)"), "tribute: cash burst near the player + 1.2 m");
            Check.True(tribute.Contains("public const float TributeFxHeight = 1.2f;"), "tribute: TributeFxHeight 1.2");
            Check.Equal(1, CountOccurrences(tribute, "VfxSpawner.Play("), "tribute: one spawn call site");

            // CustomerEffects: the three starting effects -> their prefabs, once per Apply
            string fx = ReadSource("Gameplay/AI/CustomerEffects.cs");
            Check.True(fx.Contains("public const string BigHeadEffectId = \"big_head\";"), "effects: big_head id");
            Check.True(fx.Contains("public const string NeonGlowEffectId = \"neon_glow\";"), "effects: neon_glow id");
            Check.True(fx.Contains("public const string HoppyEffectId = \"hoppy\";"), "effects: hoppy id");
            Check.True(fx.Contains("VfxSpawner.Play(\"VFX_Effect_BigHead\", headPos, transform, 1f)"), "effects: BigHead -> VFX_Effect_BigHead at the head, parented to the customer root");
            Check.True(fx.Contains("VfxSpawner.Attach(\"VFX_Effect_NeonGlow\", transform, NeonGlowOffset, 1f, NeonGlowLifetimeSeconds)"), "effects: NeonGlow -> VFX_Effect_NeonGlow attached to the torso for 6 s");
            Check.True(fx.Contains("new Vector3(0f, 1.1f, 0f)") && fx.Contains("NeonGlowLifetimeSeconds = 6f"), "effects: torso offset (0, 1.1, 0) and lifetime 6 s");
            Check.True(fx.Contains("VfxSpawner.Play(\"VFX_Effect_Hoppy\", feetPos, transform, 1f)"), "effects: Hoppy -> VFX_Effect_Hoppy at the feet");
            int applyCall = fx.IndexOf("PlayEffectFx(data);", StringComparison.Ordinal);
            int applyActive = fx.IndexOf("_active = true;", StringComparison.Ordinal);
            Check.True(applyActive >= 0 && applyCall > applyActive, "effects: PlayEffectFx called from Apply (once per activation, not per frame)");
            Check.True(fx.Contains("StopEffectFx();"), "effects: RestoreNow stops the attached NeonGlow emitter");
            Check.False(fx.Contains("private void Update()"), "effects: no per-frame Update hook");
            Check.Equal(2, CountOccurrences(fx, "VfxSpawner.Play("), "effects: two one-shot call sites (BigHead, Hoppy)");
            Check.Equal(1, CountOccurrences(fx, "VfxSpawner.Attach("), "effects: one attach call site (NeonGlow)");

            // CustomerEffects reaction beat (AAA Wave 4): one "react" gesture per fresh Apply for the three wild ids
            Check.True(fx.Contains("PlayEffectFx(data);\n                PlayReactBeat(data);"), "effects: reaction beat runs once right after the VFX hook inside the durationSec > 0 gate");
            int reactGate = fx.IndexOf("if (data.durationSec > 0f)", StringComparison.Ordinal);
            int reactCall = fx.IndexOf("PlayReactBeat(data);", StringComparison.Ordinal);
            int reactStart = fx.IndexOf("_running = StartCoroutine(RunEffect(data.durationSec));", StringComparison.Ordinal);
            Check.True(reactGate >= 0 && reactCall > reactGate && reactCall < reactStart, "effects: reaction beat gated by durationSec > 0 before the coroutine starts");
            Check.Equal(2, CountOccurrences(fx, "PlayReactBeat("), "effects: PlayReactBeat declared once + called once from Apply");
            string reactBody = MethodBody(fx, "private void PlayReactBeat(EffectData data)");
            Check.True(reactBody.Contains("AmbientTownRules.ShouldReactOnEffect(data != null ? data.id : null, _reactedThisApply)"), "effects: react gated by the once-per-Apply pure rule");
            Check.True(reactBody.Contains("_reactedThisApply = true;"), "effects: react latched after the first gesture");
            Check.True(reactBody.Contains("if (body == null) return;"), "effects: null body is skipped");
            Check.True(reactBody.Contains("body.PlayGesture(AmbientTownRules.ReactGestureKind);"), "effects: plays the ruled 'react' gesture once");
            Check.False(fx.Contains("public const string ReactGestureKind"), "effects: gesture kind comes from AmbientTownRules (no duplicate literal)");
            string resolveBody = MethodBody(fx, "private ProceduralCharacter ResolveBody()");
            Check.True(resolveBody.Contains("if (_body != null) return _body;") && resolveBody.Contains("GetComponentInParent<ProceduralCharacter>()"), "effects: body cached, looked up in parent once");
            Check.True(fx.Contains("_body = character;") && fx.Contains("_bodyLookedUp = true;"), "effects: Bind caches the ProceduralCharacter");
            Check.True(MethodBody(fx, "public void RestoreNow()").Contains("_reactedThisApply = false;"), "effects: once-per-Apply latch reset in RestoreNow");
            Check.False(fx.Contains("private void Update()"), "effects: reaction beat adds no per-frame Update hook");

            // GrowStationInteractable: VFX_GrowDust attached while Caring, stopped when idle/off
            string grow = ReadSource("Gameplay/Grow/GrowStationInteractable.cs");
            Check.True(grow.Contains("VfxSpawner.Attach(\"VFX_GrowDust\", transform, growDustOffset, 1f, 0f)"), "grow: VFX_GrowDust attached at the tray offset");
            Check.True(grow.Contains("growDustOffset = new Vector3(0f, 1.6f, 0f)"), "grow: tray centre offset (0, 1.6, 0)");
            Check.True(grow.Contains("if (State == GrowStationState.Caring)"), "grow: only while Caring (active/working)");
            Check.True(grow.Contains("VfxSpawner.Stop(fx);"), "grow: stopped when leaving Caring / disabled");
            Check.True(grow.Contains("if (_growFx == null)") && grow.Contains("_growFx = VfxSpawner.Attach"), "grow: never more than one instance");
            Check.Equal(1, CountOccurrences(grow, "VfxSpawner.Attach("), "grow: one attach call site");
            Check.True(CountOccurrences(grow, "SyncGrowFx();") >= 4, "grow: SyncGrowFx called on plant / complete / abort / harvest (+ OnEnable)");
            Check.False(grow.Contains("private void Update()"), "grow: no per-frame Update hook");

            // CopBrain: VFX_PoliceStrobe while stopping / wanted only (street dust moved to CityRuntimeBinder)
            string cop = ReadSource("Gameplay/AI/CopBrain.cs");
            Check.True(cop.Contains("VfxSpawner.Attach(\"VFX_PoliceStrobe\", transform, strobeOffset, scale, 0f)"), "cop: VFX_PoliceStrobe attached near the cop at the ruled scale");
            Check.True(cop.Contains("strobeOffset = new Vector3(0f, 1.9f, 0f)"), "cop: strobe offset (0, 1.9, 0)");
            Check.True(cop.Contains("bool wanted = InvestigationProbe.IsWanted();"), "cop: wanted read from InvestigationProbe only");
            Check.True(cop.Contains("bool want = State != NpcState.Leave && (State == NpcState.Work || wanted);"), "cop: strobe while in Work (stop) or while wanted");
            Check.False(cop.Contains("GameManager"), "cop: CopBrain never touches GameManager (pure-brain guard)");
            string probe = ReadSource("Gameplay/AI/InvestigationProbe.cs");
            Check.True(probe.Contains("CheckpointFlow.IsWantedState(gm.State.player.investigationState)"), "probe: wanted state read from Core's investigationState");
            Check.True(probe.Contains("if (gm == null || gm.State == null || gm.State.player == null) return false;"), "probe: IsWanted null-safe");
            Check.True(probe.Contains("public static bool GameActive()"), "probe: GameActive() for the ambient-town gate");
            Check.True(cop.Contains("VfxSpawner.Stop(fx);"), "cop: strobe stopped when the state clears");
            Check.Equal(1, CountOccurrences(cop, "VfxSpawner.Attach(\"VFX_PoliceStrobe\""), "cop: one strobe attach call site");
            Check.Equal(0, CountOccurrences(cop, "VfxSpawner.Attach(\"VFX_StreetDustMotes\""), "cop: street dust attach call site removed from CopBrain");
            Check.False(cop.Contains("StreetDust"), "cop: no street-dust retry state left in CopBrain");
            Check.False(cop.Contains("Lamp_Street"), "cop: CopBrain no longer looks up lamps");
            Check.False(cop.Contains("InvestigationProbe.GameActive"), "cop: street dust retry gate removed from CopBrain");
            Check.True(cop.Contains("UpdateStrobe();"), "cop: strobe kept in step from OnStateEnter");
            Check.True(cop.Contains("TickPresentationFx();"), "cop: throttled poll in OnStateUpdate");

            // CityRuntimeBinder now owns the street-lamp dust (see TestsAmbientTown for the full guards)
            string binder = ReadSource("Gameplay/City/CityRuntimeBinder.cs");
            Check.True(binder.Contains("AttachStreetLampDust"), "binder: street lamp dust owner");
            Check.Equal(1, CountOccurrences(binder, "VfxSpawner.Attach(StreetDustPrefab"), "binder: one dust attach call site");
            Check.True(binder.Contains("\"VFX_StreetDustMotes\""), "binder: VFX_StreetDustMotes prefab name");

            // VfxSpawner: Resource.Load is only in Resolve (cached + miss-remembered), guarded
            string spawner = ReadSource("Gameplay/Presentation/VfxSpawner.cs");
            Check.Equal(1, CountOccurrences(spawner, "Resources.Load<GameObject>"), "spawner: single Resources.Load site");
            Check.True(spawner.Contains("if (Missing.Contains(name))"), "spawner: remembered miss short-circuits the load");
            Check.True(spawner.Contains("if (Warned.Add(name))"), "spawner: warning gated once per name");
            Check.True(spawner.Contains("if (!Application.isPlaying)"), "spawner: edit-mode guard");
            Check.True(spawner.Contains("catch (Exception"), "spawner: never throws");
        }

        // ------------------------------------------------------------------ 13. domain-reload-disabled reset

        private static void VfxSpawner_RuntimeInitialize_SubsystemRegistration_ResetsSessionState()
        {
            try
            {
                VfxFixtureReset();
                MakeVfxPrefab("VFX_CashBurst", 0.5f, 0.5f);
                Check.True(VfxSpawner.Play("VFX_CashBurst", Vector3.zero) != null, "session fixture: play");
                Check.True(VfxSpawner.Play("VFX_Later", Vector3.zero) == null, "session fixture: miss for a prefab not authored yet");
                VfxSpawner.Enabled = false;

                // the reset hook: a private static method marked [RuntimeInitializeOnLoadMethod(SubsystemRegistration)]
                MethodInfo reset = null;
                MethodInfo[] methods = typeof(VfxSpawner).GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                for (int i = 0; i < methods.Length; i++)
                {
                    object[] attrs = methods[i].GetCustomAttributes(typeof(RuntimeInitializeOnLoadMethodAttribute), false);
                    if (attrs == null || attrs.Length == 0) continue;
                    RuntimeInitializeOnLoadMethodAttribute attr = (RuntimeInitializeOnLoadMethodAttribute)attrs[0];
                    if (attr.LoadType == RuntimeInitializeLoadType.SubsystemRegistration)
                    {
                        Check.True(reset == null, "at most one SubsystemRegistration reset hook");
                        reset = methods[i];
                    }
                }
                Check.True(reset != null, "VfxSpawner has a [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] reset");
                Check.True(reset.IsPrivate && reset.GetParameters().Length == 0 && reset.ReturnType == typeof(void), "reset hook is a private static void with no parameters (public API unchanged)");

                reset.Invoke(null, null);
                Check.Equal(0, VfxSpawner.CachedCount, "reset clears the prefab cache");
                Check.Equal(0, VfxSpawner.MissingCount, "reset clears the remembered misses");
                Check.Equal(0, VfxSpawner.SpawnCount, "reset zeroes SpawnCount");
                Check.Equal(0, VfxSpawner.LoadMissCount, "reset zeroes LoadMissCount");
                Check.Equal("", VfxSpawner.LastError, "reset clears LastError");
                Check.True(VfxSpawner.Enabled, "reset re-enables the spawner");

                // the stale miss does not hide a prefab now present; warning memory was cleared too
                UnityEngine.Debug.Clear();
                MakeVfxPrefab("VFX_Later", 0.5f, 0.5f);
                int loadsBefore = UnityEngine.Resources.LoadsAttempted;
                Check.True(VfxSpawner.Has("VFX_Later"), "prefab authored later resolves after the session reset");
                Check.Equal(loadsBefore + 1, UnityEngine.Resources.LoadsAttempted, "one fresh load after the reset");
                Check.True(VfxSpawner.Play("VFX_Later", Vector3.zero) != null, "play after reset");
                Check.Equal(1, VfxSpawner.SpawnCount, "SpawnCount counts afresh after the reset");
                Check.Equal(0, UnityEngine.Debug.Warnings.Count, "no warning for the resolved prefab");

                // source guard: the attribute sits on the reset and calls ClearCache
                string src = ReadSource("Gameplay/Presentation/VfxSpawner.cs");
                Check.True(src.Contains("[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]"), "source: SubsystemRegistration attribute");
                Check.True(src.Contains("private static void ResetForPlaySession()"), "source: private reset method");
            }
            finally
            {
                VfxFixtureTeardown();
            }
        }

        private static int CountOccurrences(string text, string needle)
        {
            int n = 0, i = 0;
            while ((i = text.IndexOf(needle, i, StringComparison.Ordinal)) >= 0) { n++; i += needle.Length; }
            return n;
        }
    }
}
