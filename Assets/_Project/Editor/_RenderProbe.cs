using System;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Underlord.EditorTools
{
    /// <summary>
    /// Dev tool: renders fixed Camera probes of City_Ashford (title-independent in-world views) to PNGs so the
    /// lighting pass / houses / dusk look can be eyeballed without entering Play mode.
    ///   Unity -batchmode -projectPath game -executeMethod Underlord.EditorTools.RenderProbe.Capture -logFile probe.log
    /// (run WITHOUT -nographics so a real graphics device exists).
    /// Output: $UL_PROBE_DIR (env) or <project>/Temp/render-probe/probe_&lt;name&gt;.png
    ///
    /// Day/night contact sheet (L3/L4 rig): Underlord.EditorTools.RenderProbe.CaptureDayNight
    ///   (Unity -batchmode -projectPath game -executeMethod Underlord.EditorTools.RenderProbe.CaptureDayNight -logFile probe.log)
    /// applies DayNightLightingRig.ApplyAll(t) for t = 0.00 / 0.30 / 0.55 and renders 6 views (street_dusk, motel_room,
    /// spur_bar, hardware_wide, grow_room, houses_se) to <dir>/daynight/dn_&lt;t:0.00&gt;_&lt;view&gt;.png (18 PNGs), then restores
    /// ApplyAll(0.30f). The 11-view Capture above is unchanged.
    /// </summary>
    public static class RenderProbe
    {
        private struct View
        {
            public string Name; public Vector3 Pos; public Vector3 LookAt; public float Fov;
            public View(string n, Vector3 p, Vector3 l, float f = 65f) { Name = n; Pos = p; LookAt = l; Fov = f; }
        }

        private static readonly View[] Views =
        {
            new View("motel_room",   new Vector3(41.6f, 1.62f, 51.45f), new Vector3(41.2f, 1.05f, 54.6f), 72f),
            new View("spur_bar",     new Vector3(21.0f, 1.65f, 16.4f),  new Vector3(15.6f, 1.15f, 13.2f), 72f),
            new View("hardware",     new Vector3(46.0f, 1.65f, 12.10f), new Vector3(46.0f, 1.15f, 9.3f),  72f),
            new View("hardware_wide", new Vector3(50.2f, 1.65f, 13.2f), new Vector3(43.0f, 1.1f, 10.0f), 74f),
            new View("spur_bar_back", new Vector3(19.5f, 1.65f, 15.6f), new Vector3(14.8f, 1.1f, 11.5f), 72f),
            new View("alley_still",  new Vector3(32.2f, 1.65f, 12.0f),  new Vector3(33.5f, 1.10f, 12.0f), 68f),
            new View("street_dusk",  new Vector3(57.0f, 1.70f, 36.8f),  new Vector3(20.0f, 2.4f, 37.4f),  62f),
            new View("houses_ne",    new Vector3(75.5f, 1.70f, 50.0f),  new Vector3(55.0f, 3.0f, 49.8f),  62f),
            new View("houses_se",    new Vector3(104.0f, 1.70f, 15.0f), new Vector3(93.0f, 3.2f, 12.2f),  64f),
            new View("grow_room",     new Vector3(45.5f, 1.60f, 53.8f),  new Vector3(47.1f, 0.9f, 56.5f),  76f),
            new View("grow_room_out", new Vector3(46.3f, 1.65f, 50.4f),  new Vector3(46.3f, 1.35f, 53.2f), 66f),
        };

        [MenuItem("Underlord/Render Probe Shots")]
        public static void Capture()
        {
            string dir = Environment.GetEnvironmentVariable("UL_PROBE_DIR");
            if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "render-probe");
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/City_Ashford.unity", OpenSceneMode.Single);
            DumpLightingDiag();

            GameObject camGo = new GameObject("ProbeCamera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 65f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 400f;
            cam.allowHDR = true;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.depth = 0;
            UniversalAdditionalCameraData data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.renderShadows = true;
            data.requiresColorOption = CameraOverrideOption.On;
            data.requiresDepthOption = CameraOverrideOption.On;

            const int w = 1280, h = 720;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.Create();
            cam.targetTexture = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            int ok = 0;
            try
            {
                for (int i = 0; i < Views.Length; i++)
                {
                    View v = Views[i];
                    cam.transform.position = v.Pos;
                    cam.transform.rotation = Quaternion.LookRotation((v.LookAt - v.Pos).normalized, Vector3.up);
                    cam.fieldOfView = v.Fov;
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                    tex.Apply(false);
                    RenderTexture.active = null;
                    string path = Path.Combine(dir, "probe_" + v.Name + ".png");
                    File.WriteAllBytes(path, tex.EncodeToPNG());
                    ok++;
                    Debug.Log("[RenderProbe] wrote " + path);
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[RenderProbe] failed: " + e);
            }
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(camGo);
            rt.Release();
            Debug.Log("[RenderProbe] captured " + ok + "/" + Views.Length + " views into " + dir);
        }

        // ---- lighting diagnostics (logged before the shots: what the probe actually renders with) ----
        private static void DumpLightingDiag()
        {
            Debug.Log("[ProbeDiag] ambientMode=" + RenderSettings.ambientMode + " ambientIntensity=" + RenderSettings.ambientIntensity
                + " sky=" + RenderSettings.ambientSkyColor + " eq=" + RenderSettings.ambientEquatorColor + " gr=" + RenderSettings.ambientGroundColor
                + " fog=" + RenderSettings.fog + " fogColor=" + RenderSettings.fogColor + " reflIntensity=" + RenderSettings.reflectionIntensity
                + " defaultRefl=" + RenderSettings.defaultReflectionMode + " skybox=" + (RenderSettings.skybox != null ? RenderSettings.skybox.name : "null")
                + " sun=" + (RenderSettings.sun != null ? RenderSettings.sun.name + ":" + RenderSettings.sun.intensity.ToString("F2") + ":" + RenderSettings.sun.color : "null"));
            Light[] lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            int on = 0; float sumDir = 0f, sumDirShadow = 0f, sumLocal = 0f;
            foreach (Light l in lights)
            {
                if (l == null || !l.enabled || !l.gameObject.activeInHierarchy) continue;
                on++;
                if (l.type == LightType.Directional) { sumDir += l.intensity; if (l.shadows != LightShadows.None) sumDirShadow += l.intensity; }
                else sumLocal += l.intensity;
            }
            Debug.Log("[ProbeDiag] lights=" + lights.Length + " active=" + on + " dir=" + sumDir.ToString("F2") + " (shadowed " + sumDirShadow.ToString("F2") + ") local=" + sumLocal.ToString("F2"));
            foreach (Light l in lights)
            {
                if (l == null || !l.enabled) continue;
                if (l.type == LightType.Directional) Debug.Log("[ProbeDiag] dirLight " + l.name + " I=" + l.intensity.ToString("F2") + " col=" + l.color + " shadows=" + l.shadows + " mode=" + l.lightmapBakeType + " bakeType=" + l.bakingOutput.lightmapBakeType + " mixed=" + l.bakingOutput.mixedLightingMode);
            }
            foreach (UnityEngine.Rendering.Volume v in UnityEngine.Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None))
            {
                if (v == null || v.sharedProfile == null) continue;
                v.sharedProfile.TryGet(out ColorAdjustments ca); v.sharedProfile.TryGet(out Tonemapping tm); v.sharedProfile.TryGet(out Bloom bl);
                Debug.Log("[ProbeDiag] volume=" + v.name + " weight=" + v.weight + " profile=" + v.sharedProfile.name + " postExposure=" + (ca != null ? ca.postExposure.value.ToString("F2") : "none") + " tone=" + (tm != null ? tm.mode.value.ToString() : "none") + " bloom=" + (bl != null ? bl.intensity.value.ToString("F2") + "/" + bl.threshold.value.ToString("F2") : "none"));
            }
            Underlord.Gameplay.DayNightLightingRig rig = UnityEngine.Object.FindAnyObjectByType<Underlord.Gameplay.DayNightLightingRig>();
            if (rig != null) Debug.Log("[ProbeDiag] rig=" + rig.name + " tod=" + rig.TimeOfDay01 + " enabled=" + rig.enabled + " goActive=" + rig.gameObject.activeInHierarchy);
            int n = 0;
            foreach (MeshRenderer r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (r == null) continue;
                Material m = r.sharedMaterial;
                if (m == null) continue;
                Debug.Log("[ProbeDiag] renderer=" + r.name + " mat=" + m.name + " shader=" + m.shader.name
                    + " baseColor=" + (m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString() : "-")
                    + " smooth=" + (m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness").ToString("F2") : "-")
                    + " metallic=" + (m.HasProperty("_Metallic") ? m.GetFloat("_Metallic").ToString("F2") : "-")
                    + " baseMap=" + (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null ? m.GetTexture("_BaseMap").name : "null")
                    + " emission=" + (m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor").ToString() : "-")
                    + " lightmapIndex=" + r.lightmapIndex + " scale=" + r.lightmapScaleOffset.ToString("F1")
                    + " kw=" + string.Join(",", m.shaderKeywords));
                if (++n >= 5) break;
            }
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (MeshRenderer r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (r == null || r.sharedMaterial == null) continue;
                Material m = r.sharedMaterial;
                string nm = (r.name + " " + m.name).ToLowerInvariant();
                if (!(nm.Contains("wall") || nm.Contains("sidewalk") || nm.Contains("ground") || nm.Contains("road") || nm.Contains("floor") || nm.Contains("concrete") || nm.Contains("stucco") || nm.Contains("asphalt") || nm.Contains("dust") || nm.Contains("siding") || nm.Contains("brick"))) continue;
                if (!seen.Add(m.name)) continue;
                Debug.Log("[ProbeDiag] surf renderer=" + r.name + " mat=" + m.name + " baseColor=" + (m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString() : "-")
                    + " smooth=" + (m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness").ToString("F2") : "-")
                    + " metallic=" + (m.HasProperty("_Metallic") ? m.GetFloat("_Metallic").ToString("F2") : "-")
                    + " baseMap=" + (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null ? m.GetTexture("_BaseMap").name : "null")
                    + " lmIdx=" + r.lightmapIndex + " lmScale=" + r.lightmapScaleOffset.ToString("F2")
                    + " probe=" + (r.probeAnchor != null ? "custom" : "auto") + " refl=" + r.reflectionProbeUsage + " kw=" + string.Join(",", m.shaderKeywords));
                if (seen.Count >= 24) break;
            }
        }

        // ---- L3/L4 normalized day/night contact sheet (same camera rig as Capture) ----
        private static readonly float[] DayNightTimes = { 0.0f, 0.30f, 0.55f };
        private static readonly string[] DayNightViewNames = { "street_dusk", "motel_room", "spur_bar", "hardware_wide", "grow_room", "houses_se" };

        private static View FindView(string name)
        {
            for (int i = 0; i < Views.Length; i++) if (Views[i].Name == name) return Views[i];
            return new View(null, Vector3.zero, Vector3.forward, 65f);
        }

        [MenuItem("Underlord/Render Day-Night Contact Sheet")]
        public static void CaptureDayNight()
        {
            string dir = Environment.GetEnvironmentVariable("UL_PROBE_DIR");
            if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "render-probe");
            string outDir = Path.Combine(dir, "daynight");
            Directory.CreateDirectory(outDir);
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/City_Ashford.unity", OpenSceneMode.Single);

            // same camera rig as Capture (HDR, URP post-processing, shadows, 1280 x 720 sRGB RT)
            GameObject camGo = new GameObject("ProbeCamera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 65f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 400f;
            cam.allowHDR = true;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.depth = 0;
            UniversalAdditionalCameraData data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.renderShadows = true;
            data.requiresColorOption = CameraOverrideOption.On;
            data.requiresDepthOption = CameraOverrideOption.On;

            const int w = 1280, h = 720;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.Create();
            cam.targetTexture = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            int ok = 0, total = DayNightTimes.Length * DayNightViewNames.Length;
            Underlord.Gameplay.DayNightLightingRig[] rigsAtStart = UnityEngine.Object.FindObjectsByType<Underlord.Gameplay.DayNightLightingRig>(FindObjectsInactive.Include);
            if (rigsAtStart == null || rigsAtStart.Length == 0)
                Debug.LogWarning("[RenderProbe] day-night: no DayNightLightingRig in the scene (run Underlord/Build Day Night Rig) - the sheet will show the saved static lighting at every t");
            try
            {
                for (int ti = 0; ti < DayNightTimes.Length; ti++)
                {
                    float t = DayNightTimes[ti];
                    Underlord.Gameplay.DayNightLightingRig.ApplyAll(t);
                    for (int vi = 0; vi < DayNightViewNames.Length; vi++)
                    {
                        View v = FindView(DayNightViewNames[vi]);
                        if (v.Name == null) { Debug.LogWarning("[RenderProbe] unknown day-night view '" + DayNightViewNames[vi] + "' - skipped"); continue; }
                        cam.transform.position = v.Pos;
                        cam.transform.rotation = Quaternion.LookRotation((v.LookAt - v.Pos).normalized, Vector3.up);
                        cam.fieldOfView = v.Fov;
                        cam.Render();
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                        tex.Apply(false);
                        RenderTexture.active = null;
                        string path = Path.Combine(outDir, "dn_" + t.ToString("0.00", CultureInfo.InvariantCulture) + "_" + v.Name + ".png");
                        File.WriteAllBytes(path, tex.EncodeToPNG());
                        ok++;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[RenderProbe] day-night failed: " + e);
            }
            Underlord.Gameplay.DayNightLightingRig.ApplyAll(0.30f); // restore the calibration reference (dusk look)
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(camGo);
            rt.Release();
            Debug.Log("[RenderProbe] day-night contact sheet: " + ok + (ok == total ? "" : "/" + total) + " views (t=0.00/0.30/0.55) into " + outDir);
        }
    }
}
