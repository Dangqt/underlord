using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// -batchmode -nographics has no graphics device (NullGfxDevice): URP's SSAO compute pass cannot create its
    /// render targets there and logs engine-level errors that fail PlayMode tests. Before the first scene loads,
    /// when the device is Null, switch the ScreenSpaceAmbientOcclusion renderer feature off for this session only
    /// (real GPU runs are untouched). In the same Null-device session the audio is silenced for the whole run
    /// (AudioListener.pause + volume 0 + every scene AudioSource muted, re-applied after each scene load) so a
    /// headless / batch session never plays sound on the machine. Never throws.
    /// </summary>
    internal static class HeadlessRenderGuard
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null) return;
            try
            {
                SceneManager.sceneLoaded -= OnSceneLoaded;
                SceneManager.sceneLoaded += OnSceneLoaded;
            }
            catch (Exception)
            {
                // best effort: the session is still usable without the per-scene hook
            }
            MuteAudio(false);
            try
            {
                RenderPipelineAsset rp = GraphicsSettings.currentRenderPipeline ?? GraphicsSettings.defaultRenderPipeline;
                UniversalRenderPipelineAsset urp = rp as UniversalRenderPipelineAsset;
                if (urp == null) return;
                FieldInfo field = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", BindingFlags.Instance | BindingFlags.NonPublic);
                Array list = field != null ? field.GetValue(urp) as Array : null;
                if (list == null) return;
                int disabled = 0;
                foreach (object o in list)
                {
                    ScriptableRendererData data = o as ScriptableRendererData;
                    if (data == null) continue;
                    var features = data.rendererFeatures;
                    if (features == null) continue;
                    for (int i = 0; i < features.Count; i++)
                    {
                        ScriptableRendererFeature f = features[i];
                        if (f != null && f.GetType().Name == "ScreenSpaceAmbientOcclusion")
                        {
                            f.SetActive(false);
                            disabled++;
                        }
                    }
                }
                if (disabled > 0) Debug.Log("[HeadlessRenderGuard] Null graphics device: disabled " + disabled + " SSAO feature(s) for this session.");
            }
            catch (Exception e)
            {
                Debug.Log("[HeadlessRenderGuard] skipped: " + e.Message);
            }
        }

        /// <summary>
        /// Null graphics device (batch / -nographics): silence the session. AudioListener.pause = true,
        /// AudioListener.volume = 0 and every AudioSource in the loaded scenes muted (inactive included).
        /// Returns the number of AudioSources found and muted on this pass. Never throws.
        /// </summary>
        private static int MuteAudio(bool log)
        {
            int muted = 0;
            try { AudioListener.pause = true; } catch (Exception) { }
            try { AudioListener.volume = 0f; } catch (Exception) { }
            try
            {
                AudioSource[] sources = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include);
                if (sources != null)
                {
                    for (int i = 0; i < sources.Length; i++)
                    {
                        AudioSource s = sources[i];
                        if (s == null) continue;
                        try { s.mute = true; muted++; } catch (Exception) { }
                    }
                }
            }
            catch (Exception)
            {
                // audio API unavailable: the listener flags above still keep the session silent
            }
            if (log) Debug.Log("[HeadlessRenderGuard] Null graphics device: audio muted (" + muted + " sources)");
            return muted;
        }

        /// <summary>After each scene load in a Null-device session: realtime ReflectionProbes tick the render loop and fail RT creation there — switch them off for this session; re-apply the audio mute to the newly loaded AudioSources.</summary>
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null) return;
            try
            {
                int off = 0;
                GameObject[] roots = scene.GetRootGameObjects();
                for (int r = 0; r < roots.Length; r++)
                {
                    if (roots[r] == null) continue;
                    ReflectionProbe[] probes = roots[r].GetComponentsInChildren<ReflectionProbe>(true);
                    for (int i = 0; i < probes.Length; i++)
                    {
                        ReflectionProbe p = probes[i];
                        if (p != null && p.mode == ReflectionProbeMode.Realtime && p.enabled)
                        {
                            p.enabled = false;
                            off++;
                        }
                    }
                }
                if (off > 0) Debug.Log("[HeadlessRenderGuard] Null graphics device: disabled " + off + " realtime reflection probe(s) for this session.");
            }
            catch (Exception e)
            {
                Debug.Log("[HeadlessRenderGuard] probe pass skipped: " + e.Message);
            }
            try
            {
                MuteAudio(true);
            }
            catch (Exception)
            {
                // never let audio muting break a headless scene load
            }
        }
    }
}
