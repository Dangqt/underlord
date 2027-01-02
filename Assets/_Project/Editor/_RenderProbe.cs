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

        // NOTE: authored (pre-rework) edit-mode coordinates: in edit mode the scene still holds the old 120x60 block
        // (BaseTownRework is runtime-only), so these frame the authored clusters where they sit before the rework.
        // Live reworked-town views (v5 compact layout) are in CaptureReworkedTown below.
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
    
        // ---- character-lighting diagnostic: spawns live character models (FBX mains + procedural presets/customers)
        // at known spots in the city and renders the standard views with them into <UL_PROBE_DIR>/chars/ ----------
        private static GameObject SpawnNpcModel(string modelKey, string displayName, Vector3 pos, float yaw)
        {
            Underlord.Gameplay.Characters.CharacterRecipe r = Underlord.Gameplay.Characters.CharacterPresets.CustomerDefault();
            r.ModelKey = modelKey;
            r.DisplayName = displayName;
            return Underlord.Gameplay.Characters.CharacterAssembler.Spawn(r, null, pos, yaw);
        }

        [MenuItem("Underlord/Render Probe With Characters")]
        public static void CaptureWithCharacters()
        {
            string dir = Environment.GetEnvironmentVariable("UL_PROBE_DIR");
            if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "render-probe");
            string outDir = Path.Combine(dir, "chars");
            Directory.CreateDirectory(outDir);
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/City_Ashford.unity", OpenSceneMode.Single);
            Underlord.Gameplay.DayNightLightingRig.ApplyAll(0.30f);

            var spawned = new System.Collections.Generic.List<GameObject>();
            void Spawn(string label, Func<GameObject> make)
            {
                try { GameObject g = make(); if (g != null) { g.name = "ProbeChar_" + label; spawned.Add(g); } }
                catch (Exception e) { Debug.LogWarning("[RenderProbe] spawn " + label + " failed: " + e.GetType().Name + ": " + e.Message); }
            }
            Spawn("mac_street", () => SpawnNpcModel("Char_mac_tulley", "Mac Tulley", new Vector3(48.0f, 0.10f, 36.6f), 90f));
            Spawn("bridie_street", () => SpawnNpcModel("Char_bridie_okane", "Bridie O'Kane", new Vector3(50.2f, 0.10f, 37.2f), 95f));
            Spawn("darlene_street", () => Underlord.Gameplay.Characters.CharacterAssembler.SpawnDarlene(null, new Vector3(46.2f, 0.10f, 36.0f), 90f));
            Spawn("customer_street", () => Underlord.Gameplay.Characters.CharacterAssembler.SpawnCustomer(7, null, new Vector3(44.6f, 0.10f, 37.4f), 90f));
            Spawn("dash_grow", () => SpawnNpcModel("Char_dash_beaumont", "Dash Beaumont", new Vector3(46.8f, 0.10f, 55.4f), 180f));
            Spawn("randy_grow", () => Underlord.Gameplay.Characters.CharacterAssembler.SpawnRandy(null, new Vector3(47.7f, 0.10f, 54.6f), 195f));
            Spawn("darlene_motel", () => Underlord.Gameplay.Characters.CharacterAssembler.SpawnDarlene(null, new Vector3(41.4f, 0.10f, 53.0f), 180f));
            Spawn("bridie_spur", () => SpawnNpcModel("Char_bridie_okane", "Bridie O'Kane", new Vector3(17.5f, 0.10f, 15.0f), 60f));
            int logged = 0;
            foreach (GameObject g in spawned)
            {
                foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true))
                {
                    Material m = r.sharedMaterial; if (m == null || logged >= 8) continue;
                    Debug.Log("[ProbeDiag] char " + g.name + " renderer=" + r.name + " mat=" + m.name + " shader=" + m.shader.name + " baseColor=" + (m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString() : "-") + " kw=" + string.Join(",", m.shaderKeywords));
                    logged++;
                }
            }

            string[] names = { "street", "street_close", "grow", "motel", "spur" };
            Vector3[] pos = { new Vector3(57f, 1.7f, 36.8f), new Vector3(52.5f, 1.55f, 36.2f), new Vector3(45.5f, 1.6f, 53.8f), new Vector3(41.6f, 1.62f, 51.45f), new Vector3(21.0f, 1.65f, 16.4f) };
            Vector3[] look = { new Vector3(20f, 2.4f, 37.4f), new Vector3(48f, 1.1f, 36.6f), new Vector3(47.1f, 0.9f, 56.5f), new Vector3(41.2f, 1.05f, 54.6f), new Vector3(15.6f, 1.15f, 13.2f) };
            float[] fov = { 62f, 55f, 76f, 72f, 72f };

            GameObject camGo = new GameObject("ProbeCameraChars");
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 400f; cam.allowHDR = true; cam.clearFlags = CameraClearFlags.Skybox; cam.depth = 0;
            UniversalAdditionalCameraData data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true; data.renderShadows = true; data.requiresColorOption = CameraOverrideOption.On; data.requiresDepthOption = CameraOverrideOption.On;
            const int w = 1280, h = 720;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); rt.Create();
            cam.targetTexture = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            int ok = 0;
            try
            {
                for (int i = 0; i < names.Length; i++)
                {
                    cam.transform.position = pos[i];
                    cam.transform.rotation = Quaternion.LookRotation((look[i] - pos[i]).normalized, Vector3.up);
                    cam.fieldOfView = fov[i];
                    cam.Render();
                    RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); tex.Apply(false); RenderTexture.active = null;
                    string path = Path.Combine(outDir, "char_" + names[i] + ".png");
                    File.WriteAllBytes(path, tex.EncodeToPNG()); ok++;
                    Debug.Log("[RenderProbe] wrote " + path);
                }
            }
            catch (Exception e) { Debug.LogError("[RenderProbe] characters failed: " + e); }
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(camGo);
            rt.Release();
            foreach (GameObject g in spawned) if (g != null) UnityEngine.Object.DestroyImmediate(g);
            Debug.Log("[RenderProbe] character probe: " + ok + "/" + names.Length + " views into " + outDir);
        }
    
        // ---- player-eye building tour (main-menu / building model check): 9 views around Ashford ---------------
        [MenuItem("Underlord/Render Building Tour")]
        public static void CaptureBuildingTour()
        {
            string dir = Environment.GetEnvironmentVariable("UL_PROBE_DIR");
            if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "render-probe");
            string outDir = Path.Combine(dir, "tour");
            Directory.CreateDirectory(outDir);
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/City_Ashford.unity", OpenSceneMode.Single);
            Underlord.Gameplay.DayNightLightingRig.ApplyAll(0.30f);
            string[] names = { "spawn", "court", "main_w", "main_mid", "spur_front", "hardware_front", "carwash", "east_lane", "east_wide" };
            Vector3[] pos = { new Vector3(41.6f, 1.6f, 51.3f), new Vector3(41.6f, 1.6f, 44.5f), new Vector3(20f, 1.6f, 37.6f), new Vector3(60f, 1.6f, 36.8f), new Vector3(20f, 1.6f, 25f), new Vector3(46f, 1.6f, 25f), new Vector3(70f, 1.6f, 30f), new Vector3(55f, 1.6f, 44f), new Vector3(85f, 1.7f, 42f) };
            Vector3[] look = { new Vector3(41.6f, 1.3f, 44f), new Vector3(20f, 2.0f, 44f), new Vector3(90f, 2.5f, 36f), new Vector3(30f, 2.2f, 37f), new Vector3(20f, 2.0f, 15f), new Vector3(46f, 2.6f, 10f), new Vector3(75f, 2.2f, 18f), new Vector3(95f, 2.5f, 48f), new Vector3(70f, 3.0f, 25f) };
            float[] fov = { 72f, 72f, 68f, 66f, 70f, 70f, 70f, 70f, 66f };
            GameObject camGo = new GameObject("ProbeCameraTour");
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 400f; cam.allowHDR = true; cam.clearFlags = CameraClearFlags.Skybox; cam.depth = 0;
            UniversalAdditionalCameraData data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true; data.renderShadows = true; data.requiresColorOption = CameraOverrideOption.On; data.requiresDepthOption = CameraOverrideOption.On;
            const int w = 1280, h = 720;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); rt.Create(); cam.targetTexture = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            int ok = 0;
            try
            {
                for (int i = 0; i < names.Length; i++)
                {
                    cam.transform.position = pos[i];
                    cam.transform.rotation = Quaternion.LookRotation((look[i] - pos[i]).normalized, Vector3.up);
                    cam.fieldOfView = fov[i];
                    cam.Render();
                    RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); tex.Apply(false); RenderTexture.active = null;
                    string path = Path.Combine(outDir, "tour_" + names[i] + ".png");
                    File.WriteAllBytes(path, tex.EncodeToPNG()); ok++;
                }
            }
            catch (Exception e) { Debug.LogError("[RenderProbe] tour failed: " + e); }
            cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(camGo); rt.Release();
            Debug.Log("[RenderProbe] building tour: " + ok + "/" + names.Length + " views into " + outDir);
        }
    
        // ---- house-row model check: each placed house from its own front + 3/4 angle ----------------------------
        [MenuItem("Underlord/Render House Check")]
        public static void CaptureHouses()
        {
            string dir = Environment.GetEnvironmentVariable("UL_PROBE_DIR");
            if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "render-probe");
            string outDir = Path.Combine(dir, "houses"); Directory.CreateDirectory(outDir);
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/City_Ashford.unity", OpenSceneMode.Single);
            Underlord.Gameplay.DayNightLightingRig.ApplyAll(0.30f);
            GameObject district = GameObject.Find("House_District");
            var houses = new System.Collections.Generic.List<Transform>();
            if (district != null)
            {
                foreach (Transform c in district.transform) { if (c == null || c.GetComponentInChildren<MeshRenderer>() == null) continue; houses.Add(c); }
            }
            Debug.Log("[RenderProbe] house check: " + houses.Count + " houses under House_District");
            GameObject camGo = new GameObject("ProbeCameraHouses");
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 400f; cam.allowHDR = true; cam.clearFlags = CameraClearFlags.Skybox; cam.depth = 0;
            UniversalAdditionalCameraData data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true; data.renderShadows = true; data.requiresColorOption = CameraOverrideOption.On; data.requiresDepthOption = CameraOverrideOption.On;
            const int w = 1280, h = 720;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); rt.Create(); cam.targetTexture = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            int ok = 0;
            try
            {
                for (int i = 0; i < houses.Count; i++)
                {
                    Transform t = houses[i];
                    Bounds b = new Bounds(t.position, Vector3.zero); bool first = true;
                    foreach (Renderer r in t.GetComponentsInChildren<Renderer>()) { if (r == null) continue; if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
                    Vector3 fwd = t.forward; fwd.y = 0f; if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward; fwd.Normalize();
                    float depth = Mathf.Abs(fwd.x) * b.size.x + Mathf.Abs(fwd.z) * b.size.z;
                    float dist = depth * 0.5f + 5.5f;
                    Vector3 target = new Vector3(b.center.x, b.center.y, b.center.z);
                    Vector3 camPos = target + fwd * dist + Vector3.up * 2.4f;
                    for (int shot = 0; shot < 2; shot++)
                    {
                        Vector3 p = shot == 0 ? camPos : target + (Quaternion.Euler(0f, 28f, 0f) * fwd) * (dist + 1.5f) + Vector3.up * 3.0f;
                        cam.transform.position = p;
                        cam.transform.rotation = Quaternion.LookRotation((target - p).normalized, Vector3.up);
                        cam.fieldOfView = shot == 0 ? 62f : 58f;
                        cam.Render();
                        RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); tex.Apply(false); RenderTexture.active = null;
                        string nm = "h" + i.ToString("D2") + "_" + t.name + (shot == 0 ? "_front" : "_q");
                        File.WriteAllBytes(Path.Combine(outDir, nm + ".png"), tex.EncodeToPNG()); ok++;
                    }
                    Debug.Log("[RenderProbe] house " + i + " " + t.name + " pos=(" + t.position.x.ToString("F1", CultureInfo.InvariantCulture) + "," + t.position.z.ToString("F1", CultureInfo.InvariantCulture) + ") size=(" + b.size.x.ToString("F1", CultureInfo.InvariantCulture) + "," + b.size.y.ToString("F1", CultureInfo.InvariantCulture) + "," + b.size.z.ToString("F1", CultureInfo.InvariantCulture) + ")");
                }
            }
            catch (Exception e) { Debug.LogError("[RenderProbe] houses failed: " + e); }
            cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(camGo); rt.Release();
            Debug.Log("[RenderProbe] house check: " + ok + " views into " + outDir);
        }
    
        [MenuItem("Underlord/Render Aerial Check")]
        public static void CaptureAerial()
        {
            string dir = Environment.GetEnvironmentVariable("UL_PROBE_DIR");
            if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "render-probe");
            string outDir = Path.Combine(dir, "aerial"); Directory.CreateDirectory(outDir);
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/City_Ashford.unity", OpenSceneMode.Single);
            Underlord.Gameplay.DayNightLightingRig.ApplyAll(0.30f);
            string[] names = { "ne", "nw", "sw", "se", "east", "top" };
            Vector3[] pos = { new Vector3(120f, 42f, 100f), new Vector3(0f, 42f, 100f), new Vector3(10f, 34f, -12f), new Vector3(125f, 34f, -12f), new Vector3(135f, 22f, 30f), new Vector3(60f, 100f, 30.01f) };
            Vector3[] look = { new Vector3(60f, 0f, 32f), new Vector3(60f, 0f, 32f), new Vector3(60f, 0f, 30f), new Vector3(60f, 0f, 30f), new Vector3(60f, 2f, 30f), new Vector3(60f, 0f, 30f) };
            float[] fov = { 50f, 50f, 50f, 50f, 55f, 60f };
            GameObject camGo = new GameObject("ProbeCameraAerial");
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 600f; cam.allowHDR = true; cam.clearFlags = CameraClearFlags.Skybox; cam.depth = 0;
            UniversalAdditionalCameraData data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true; data.renderShadows = true; data.requiresColorOption = CameraOverrideOption.On; data.requiresDepthOption = CameraOverrideOption.On;
            const int w = 1280, h = 720;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); rt.Create(); cam.targetTexture = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            int ok = 0;
            try
            {
                for (int i = 0; i < names.Length; i++)
                {
                    cam.transform.position = pos[i];
                    Vector3 d = look[i] - pos[i];
                    cam.transform.rotation = Quaternion.LookRotation(d.normalized, i == 5 ? Vector3.forward : Vector3.up);
                    cam.fieldOfView = fov[i];
                    cam.Render();
                    RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); tex.Apply(false); RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(outDir, "aerial_" + names[i] + ".png"), tex.EncodeToPNG()); ok++;
                }
            }
            catch (Exception e) { Debug.LogError("[RenderProbe] aerial failed: " + e); }
            cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(camGo); rt.Release();
            Debug.Log("[RenderProbe] aerial: " + ok + "/" + names.Length + " views into " + outDir);
        }
    
        [MenuItem("Underlord/Dump Region Objects")]
        public static void DumpRegion()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/City_Ashford.unity", OpenSceneMode.Single);
            Bounds region = new Bounds(new Vector3(86f, 4f, 8f), new Vector3(12f, 12f, 22f));
            foreach (MeshRenderer r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (r == null) continue;
                if (!r.bounds.Intersects(region)) continue;
                Bounds b = r.bounds;
                if (b.size.y < 1.5f && b.size.x < 3f && b.size.z < 3f) continue;
                Debug.Log("[Region] " + r.name + " | root=" + (r.transform.root != null ? r.transform.root.name : "") + " parent=" + (r.transform.parent != null ? r.transform.parent.name : "") + " pos=(" + b.center.x.ToString("F1", CultureInfo.InvariantCulture) + "," + b.center.y.ToString("F1", CultureInfo.InvariantCulture) + "," + b.center.z.ToString("F1", CultureInfo.InvariantCulture) + ") size=(" + b.size.x.ToString("F1", CultureInfo.InvariantCulture) + "," + b.size.y.ToString("F1", CultureInfo.InvariantCulture) + "," + b.size.z.ToString("F1", CultureInfo.InvariantCulture) + ") mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name : "-"));
            }
        }
    
        // Edit-mode authored-block coordinates (see the note above Views[]); the live reworked town is rendered by
        // CaptureReworkedTown.
        [MenuItem("Underlord/Render Store Furniture Tour")]
        public static void CaptureFurnitureTour()
        {
            string dir = Environment.GetEnvironmentVariable("UL_PROBE_DIR");
            if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "render-probe");
            string outDir = Path.Combine(dir, "furn"); Directory.CreateDirectory(outDir);
            int ok = 0, total = 0;

            // ---- City_Ashford interiors at dusk (t = 0.30): 6 original + 4 depth-pass + 9 wave-5 views (5 grow room, 4 hardware) ----
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/City_Ashford.unity", OpenSceneMode.Single);
            Underlord.Gameplay.DayNightLightingRig.ApplyAll(0.30f);
            string[] names = { "hw_door", "hw_west", "hw_east", "spur_front", "spur_pool", "spur_dart", "hw_paint", "hw_counter", "spur_bar", "spur_back",
                "grow_door", "grow_nutrient_wall", "grow_supply_rack", "grow_fan_east", "grow_back_duct",
                "grow_timer_lintel", "hw_pegboard", "hw_rope_coil", "hw_counter_paint" };
            Vector3[] pos = {
                new Vector3(46f, 1.65f, 20.6f), new Vector3(45.5f, 1.6f, 16.6f), new Vector3(50.5f, 1.6f, 15.6f),
                new Vector3(26f, 1.65f, 20.2f), new Vector3(12.8f, 1.65f, 18.0f), new Vector3(11.8f, 1.6f, 15.8f),
                new Vector3(51.0f, 1.6f, 9.0f), new Vector3(46.5f, 1.65f, 16.2f), new Vector3(13.0f, 1.65f, 18.6f), new Vector3(17.2f, 1.6f, 9.6f),
                new Vector3(46.3f, 1.62f, 51.6f), new Vector3(46.55f, 1.52f, 54.30f), new Vector3(46.75f, 1.50f, 54.95f),
                new Vector3(46.0f, 1.55f, 54.9f), new Vector3(45.6f, 1.50f, 54.6f),
                new Vector3(46.45f, 1.55f, 55.40f), new Vector3(37.6f, 1.62f, 18.05f), new Vector3(36.6f, 1.62f, 13.50f), new Vector3(44.35f, 1.65f, 12.45f) };
            Vector3[] look = {
                new Vector3(46f, 1.15f, 6f), new Vector3(36.2f, 1.0f, 16.5f), new Vector3(57.6f, 1.1f, 13.5f),
                new Vector3(9f, 1.0f, 15f), new Vector3(7.9f, 0.85f, 16.9f), new Vector3(8.0f, 1.5f, 11.2f),
                new Vector3(57.6f, 1.45f, 13.6f), new Vector3(46.0f, 2.1f, 10.6f), new Vector3(15.5f, 1.95f, 13.4f), new Vector3(8.6f, 1.15f, 2.9f),
                new Vector3(46.45f, 1.25f, 55.6f), new Vector3(44.95f, 1.08f, 53.20f), new Vector3(44.86f, 1.05f, 55.40f),
                new Vector3(47.75f, 2.15f, 53.95f), new Vector3(46.9f, 2.40f, 57.35f),
                new Vector3(46.30f, 2.05f, 53.00f), new Vector3(34.28f, 1.78f, 18.05f), new Vector3(34.30f, 1.85f, 13.50f), new Vector3(44.35f, 1.32f, 10.55f) };
            float[] fov = { 74f, 72f, 70f, 74f, 68f, 68f, 66f, 70f, 72f, 72f, 70f, 68f, 68f, 62f, 74f, 64f, 62f, 58f, 60f };
            total += names.Length;
            ok += FurnShoot(outDir, names, pos, look, fov);

            // ---- City_B (Blue Lantern / hardware) depth-pass clutter views ----
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/City_B.unity", OpenSceneMode.Single);
            try { Underlord.Gameplay.DayNightLightingRig.ApplyAll(0.30f); } catch (Exception e) { Debug.LogWarning("[RenderProbe] furniture tour: City_B DayNightLightingRig.ApplyAll skipped: " + e.Message); }
            // wave 3: +6 City_B cantina views (Red Mesa clutter: west wall, counter/backbar, arch + dart wall, door wall,
            // back room wheel, back-room keg/crate stack)
            // wave 5: +3 City_B hardware views (east pegboard, west rope coil, counter display)
            string[] bNames = { "cb_hw_east", "cb_hw_mid", "cb_bar_front", "cb_bar_back", "cb_bar_dart",
                "cb_bar_cantina_west", "cb_bar_cantina_counter", "cb_bar_cantina_arch", "cb_bar_cantina_door", "cb_bar_cantina_backroom", "cb_bar_cantina_backstack",
                "cb_hw_pegboard", "cb_hw_west_coil", "cb_hw_counter_paint" };
            Vector3[] bPos = { new Vector3(53.0f, 1.6f, 15.0f), new Vector3(51.0f, 1.65f, 16.2f), new Vector3(84.5f, 1.65f, 19.2f), new Vector3(79.5f, 1.6f, 9.8f), new Vector3(72.4f, 1.6f, 15.5f),
                new Vector3(71.6f, 1.6f, 19.6f), new Vector3(77.6f, 1.65f, 17.4f), new Vector3(72.4f, 1.65f, 14.6f), new Vector3(72.8f, 1.65f, 16.4f), new Vector3(77.6f, 1.65f, 8.4f), new Vector3(73.6f, 1.6f, 6.2f),
                new Vector3(57.2f, 1.60f, 16.90f), new Vector3(41.0f, 1.60f, 16.35f), new Vector3(51.5f, 1.62f, 12.4f) };
            Vector3[] bLook = { new Vector3(61.6f, 1.3f, 19.2f), new Vector3(50.0f, 2.1f, 10.6f), new Vector3(79.5f, 1.95f, 13.4f), new Vector3(69.2f, 1.15f, 2.9f), new Vector3(69.4f, 1.6f, 11.2f),
                new Vector3(66.3f, 1.55f, 19.2f), new Vector3(79.6f, 2.6f, 11.1f), new Vector3(68.2f, 2.4f, 11.1f), new Vector3(68.6f, 2.2f, 21.75f), new Vector3(82.4f, 1.7f, 2.3f), new Vector3(70.7f, 0.8f, 4.4f),
                new Vector3(61.72f, 1.80f, 16.90f), new Vector3(38.3f, 1.75f, 16.45f), new Vector3(51.5f, 1.28f, 10.55f) };
            float[] bFov = { 68f, 70f, 72f, 72f, 66f, 68f, 74f, 70f, 70f, 68f, 66f, 62f, 62f, 62f };
            total += bNames.Length;
            ok += FurnShoot(outDir, bNames, bPos, bLook, bFov);
            Debug.Log("[RenderProbe] furniture tour: " + ok + "/" + total + " views into " + outDir);
        }

        private static int FurnShoot(string outDir, string[] names, Vector3[] pos, Vector3[] look, float[] fov)
        {
            GameObject camGo = new GameObject("ProbeCameraFurn");
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 400f; cam.allowHDR = true; cam.clearFlags = CameraClearFlags.Skybox; cam.depth = 0;
            UniversalAdditionalCameraData data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true; data.renderShadows = true; data.requiresColorOption = CameraOverrideOption.On; data.requiresDepthOption = CameraOverrideOption.On;
            const int w = 1280, h = 720;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); rt.Create();
            cam.targetTexture = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            int ok = 0;
            try
            {
                for (int i = 0; i < names.Length; i++)
                {
                    cam.transform.position = pos[i];
                    cam.transform.rotation = Quaternion.LookRotation((look[i] - pos[i]).normalized, Vector3.up);
                    cam.fieldOfView = fov[i];
                    cam.Render();
                    RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); tex.Apply(false); RenderTexture.active = null;
                    string path = Path.Combine(outDir, "furn_" + names[i] + ".png");
                    File.WriteAllBytes(path, tex.EncodeToPNG()); ok++;
                    Debug.Log("[RenderProbe] wrote " + path);
                }
            }
            catch (Exception e) { Debug.LogError("[RenderProbe] furniture tour failed: " + e); }
            cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(camGo); rt.Release();
            return ok;
        }

        // ---- street dressing tour (CityDressingBuilder): 13 Ashford views + 8 City_B views into <UL_PROBE_DIR>/dress/ --
        private static void DressProbeRig(out Camera cam, out RenderTexture rt, out Texture2D tex)
        {
            GameObject camGo = new GameObject("ProbeCameraDress");
            cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 400f; cam.allowHDR = true; cam.clearFlags = CameraClearFlags.Skybox; cam.depth = 0;
            UniversalAdditionalCameraData data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true; data.renderShadows = true; data.requiresColorOption = CameraOverrideOption.On; data.requiresDepthOption = CameraOverrideOption.On;
            rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); rt.Create();
            cam.targetTexture = rt;
            tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        }

        private static void ReleaseDressProbeRig(Camera cam, RenderTexture rt)
        {
            if (cam != null) { cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(cam.gameObject); }
            if (rt != null) rt.Release();
        }

        private static int DressShoot(string outDir, string[] names, Vector3[] pos, Vector3[] look, float[] fov)
        {
            Camera cam; RenderTexture rt; Texture2D tex;
            DressProbeRig(out cam, out rt, out tex);
            int ok = 0;
            try
            {
                for (int i = 0; i < names.Length; i++)
                {
                    cam.transform.position = pos[i];
                    cam.transform.rotation = Quaternion.LookRotation((look[i] - pos[i]).normalized, Vector3.up);
                    cam.fieldOfView = fov[i];
                    cam.Render();
                    RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0, false); tex.Apply(false); RenderTexture.active = null;
                    string path = Path.Combine(outDir, "dress_" + names[i] + ".png");
                    File.WriteAllBytes(path, tex.EncodeToPNG()); ok++;
                    Debug.Log("[RenderProbe] wrote " + path);
                }
            }
            catch (Exception e) { Debug.LogError("[RenderProbe] dressing tour failed: " + e); }
            ReleaseDressProbeRig(cam, rt);
            return ok;
        }

        [MenuItem("Underlord/Render Dressing Tour")]
        public static void CaptureDressingTour()
        {
            string dir = Environment.GetEnvironmentVariable("UL_PROBE_DIR");
            if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "render-probe");
            string outDir = Path.Combine(dir, "dress"); Directory.CreateDirectory(outDir);
            int ok = 0, total = 0;

            // ---- City_Ashford at dusk (t = 0.30) ----
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/City_Ashford.unity", OpenSceneMode.Single);
            Underlord.Gameplay.DayNightLightingRig.ApplyAll(0.30f);
            // wave 3: +2 Ashford motel-court views of the hero Heartland trees (a_motel_tree_a / a_motel_tree_b)
            // wave 5: +6 street-sidewalk views (Spur corner mailbox / ash bin, hardware corner trash can + news box, car wash
            // curb trash can + express box, motel court-edge trash can + hydrant, Spur west parking sign)
            string[] aNames = { "a_street_dusk", "a_hardware_front", "a_spur_front", "a_alley_still", "a_alley_back", "a_motel_court", "a_east_lot",
                "a_motel_walkway", "a_motel_rooms", "a_hardware_windows", "a_spur_windows", "a_spur_door", "a_carwash_office",
                "a_motel_tree_a", "a_motel_tree_b",
                "a_spur_corner_curb", "a_hw_corner_curb", "a_carwash_curb", "a_motel_edge_w", "a_motel_edge_e", "a_parking_sign_spurw" };
            Vector3[] aPos = {
                new Vector3(58.0f, 1.70f, 36.6f), new Vector3(44.0f, 1.65f, 29.5f), new Vector3(15.8f, 1.65f, 26.8f),
                new Vector3(32.6f, 1.65f, 21.8f), new Vector3(32.9f, 1.65f, 20.4f), new Vector3(20.5f, 1.70f, 40.0f),
                new Vector3(97.8f, 1.70f, 15.0f),
                new Vector3(10.0f, 1.60f, 44.2f), new Vector3(24.5f, 1.60f, 44.5f), new Vector3(46.0f, 1.65f, 30.0f),
                new Vector3(16.2f, 1.65f, 28.8f), new Vector3(27.0f, 1.65f, 27.5f), new Vector3(63.6f, 1.65f, 27.0f),
                new Vector3(20.0f, 1.70f, 44.6f), new Vector3(31.5f, 1.65f, 36.8f),
                new Vector3(26.3f, 1.70f, 28.6f), new Vector3(56.0f, 1.70f, 28.4f), new Vector3(81.3f, 1.65f, 27.6f),
                new Vector3(14.6f, 1.70f, 41.8f), new Vector3(38.4f, 1.65f, 41.0f), new Vector3(11.6f, 1.60f, 26.4f) };
            Vector3[] aLook = {
                new Vector3(26.0f, 2.2f, 23.5f), new Vector3(46.5f, 2.0f, 22.0f), new Vector3(15.4f, 2.2f, 22.0f),
                new Vector3(32.5f, 1.2f, 9.5f), new Vector3(32.5f, 1.3f, 9.0f), new Vector3(9.0f, 2.6f, 46.5f),
                new Vector3(105.5f, 1.3f, 18.3f),
                new Vector3(17.5f, 1.90f, 50.0f), new Vector3(30.5f, 2.00f, 50.0f), new Vector3(46.0f, 2.15f, 21.9f),
                new Vector3(16.0f, 2.05f, 22.0f), new Vector3(27.2f, 1.90f, 22.0f), new Vector3(63.8f, 1.90f, 22.0f),
                new Vector3(13.5f, 1.80f, 38.8f), new Vector3(35.8f, 1.90f, 38.78f),
                new Vector3(26.4f, 0.95f, 23.5f), new Vector3(56.2f, 0.95f, 23.4f), new Vector3(81.4f, 1.05f, 23.4f),
                new Vector3(11.0f, 0.85f, 38.3f), new Vector3(41.2f, 0.80f, 38.3f), new Vector3(9.1f, 2.0f, 23.75f) };
            float[] aFov = { 62f, 62f, 66f, 66f, 68f, 70f, 64f, 66f, 62f, 60f, 64f, 60f, 58f, 58f, 58f, 74f, 74f, 68f, 58f, 54f, 50f };
            total += aNames.Length;
            ok += DressShoot(outDir, aNames, aPos, aLook, aFov);

            // ---- City_B (3 views; its saved neon-dusk lighting, DayNight rig applied if present) ----
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/City_B.unity", OpenSceneMode.Single);
            try { Underlord.Gameplay.DayNightLightingRig.ApplyAll(0.30f); } catch (Exception e) { Debug.LogWarning("[RenderProbe] dressing tour: City_B DayNightLightingRig.ApplyAll skipped: " + e.Message); }
            // wave 3: +9 City_B views (b_motel_tree_a, b_bar_cantina, b_bar_cantina_w, b_bar_cantina_e, b_gap_wheel,
            // b_store_redmesa, b_north_redmesa, b_motel_redmesa, b_store_bay1_r)
            // wave 5: +6 City_B sidewalk views (hardware corner teal mailbox + parking sign, storefront west/east curb,
            // bar east corner ash bin + street-name pole, motel court-edge trash can + hydrant)
            string[] bNames = { "b_storefront", "b_bar", "b_motel", "b_storefront_bays", "b_storefront_bay3", "b_motel_walkway", "b_bar_windows", "b_hardware_windows",
                "b_motel_tree_a", "b_bar_cantina", "b_bar_cantina_w", "b_bar_cantina_e", "b_gap_wheel", "b_store_redmesa", "b_north_redmesa", "b_motel_redmesa", "b_store_bay1_r",
                "b_hw_curb", "b_store_curb_w", "b_store_curb_e", "b_bar_corner_curb", "b_motel_edge_w", "b_motel_edge_e" };
            Vector3[] bPos = {
                new Vector3(22.0f, 1.65f, 28.4f), new Vector3(77.5f, 1.65f, 27.6f), new Vector3(86.0f, 1.70f, 41.5f),
                new Vector3(20.0f, 1.65f, 31.5f), new Vector3(12.4f, 1.65f, 28.2f), new Vector3(74.5f, 1.60f, 44.3f),
                new Vector3(78.0f, 1.65f, 28.6f), new Vector3(50.0f, 1.65f, 30.0f),
                new Vector3(86.0f, 1.70f, 44.2f), new Vector3(79.6f, 1.65f, 29.0f), new Vector3(70.8f, 1.65f, 28.4f), new Vector3(85.6f, 1.65f, 28.4f),
                new Vector3(64.2f, 1.65f, 6.5f), new Vector3(21.5f, 1.65f, 30.2f), new Vector3(21.5f, 1.80f, 48.4f), new Vector3(89.2f, 1.70f, 44.6f), new Vector3(14.5f, 1.65f, 27.6f),
                new Vector3(50.2f, 1.70f, 28.6f), new Vector3(9.6f, 1.70f, 27.2f), new Vector3(27.3f, 1.65f, 27.4f),
                new Vector3(85.4f, 1.70f, 28.6f), new Vector3(78.2f, 1.70f, 41.4f), new Vector3(89.2f, 1.68f, 41.1f) };
            Vector3[] bLook = {
                new Vector3(21.0f, 2.8f, 22.0f), new Vector3(77.2f, 2.2f, 22.0f), new Vector3(74.0f, 2.6f, 46.5f),
                new Vector3(20.0f, 2.2f, 22.0f), new Vector3(12.4f, 2.0f, 22.0f), new Vector3(82.5f, 1.9f, 50.0f),
                new Vector3(79.5f, 2.0f, 22.0f), new Vector3(50.0f, 2.15f, 21.9f),
                new Vector3(79.5f, 1.80f, 38.8f), new Vector3(79.6f, 2.3f, 22.0f), new Vector3(71.5f, 2.25f, 22.0f), new Vector3(86.6f, 2.2f, 22.0f),
                new Vector3(65.9f, 0.85f, 8.5f), new Vector3(21.5f, 2.9f, 22.0f), new Vector3(28.0f, 1.5f, 42.5f), new Vector3(82.0f, 1.5f, 47.4f), new Vector3(14.2f, 1.2f, 22.3f),
                new Vector3(50.0f, 1.05f, 23.4f), new Vector3(9.9f, 0.95f, 23.4f), new Vector3(25.6f, 1.1f, 23.4f),
                new Vector3(86.2f, 1.15f, 23.5f), new Vector3(75.9f, 0.85f, 38.4f), new Vector3(92.5f, 0.8f, 38.35f) };
            float[] bFov = { 68f, 68f, 72f, 68f, 64f, 66f, 66f, 60f, 58f, 64f, 66f, 62f, 62f, 62f, 70f, 62f, 58f, 76f, 72f, 66f, 74f, 54f, 52f };
            total += bNames.Length;
            ok += DressShoot(outDir, bNames, bPos, bLook, bFov);

            Debug.Log("[RenderProbe] dressing tour: " + ok + "/" + total + " views into " + outDir);
        }

        // ---- Reworked base town (Ashford rework probe): applies BaseTownRework + GrandTownBuilder in edit mode
        //      (never saved) and renders the new street grid + relocated landmark clusters to $UL_PROBE_DIR/rework.
        [MenuItem("Underlord/Render Reworked Base Town")]
        public static void CaptureReworkedTown()
        {
            string dir = Environment.GetEnvironmentVariable("UL_PROBE_DIR");
            if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "render-probe");
            string outDir = Path.Combine(dir, "rework"); Directory.CreateDirectory(outDir);
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/City_Ashford.unity", OpenSceneMode.Single);

            GameObject reworkGo = new GameObject("Probe_BaseTownRework");
            Underlord.Gameplay.BaseTownRework rework = reworkGo.AddComponent<Underlord.Gameplay.BaseTownRework>();
            rework.Apply();
            GameObject builderGo = new GameObject("Probe_GrandTownBuilder");
            Underlord.Gameplay.GrandTownBuilder builder = builderGo.AddComponent<Underlord.Gameplay.GrandTownBuilder>();
            System.Reflection.MethodInfo build = typeof(Underlord.Gameplay.GrandTownBuilder).GetMethod("Build",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (build != null) build.Invoke(builder, null);
            // Leap-2 station props (runtime builder runs from Start in play mode; in edit mode invoke Build directly).
            try
            {
                Underlord.Gameplay.Leap2PromptProps props = new GameObject("Probe_Leap2PromptProps").AddComponent<Underlord.Gameplay.Leap2PromptProps>();
                System.Reflection.MethodInfo pb = typeof(Underlord.Gameplay.Leap2PromptProps).GetMethod("Build", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (pb != null) pb.Invoke(props, null);
            }
            catch (Exception e) { Debug.LogWarning("[RenderProbe] leap2 props: " + e.Message); }
            LogLodStats("rework");
            Underlord.Gameplay.DayNightLightingRig.ApplyAll(0.52f);
            string[] names = { "top_core", "top_wide", "aerial_sw", "aerial_se", "main_st_east", "main_st_spur", "motel_court", "kiosk_strip",
                "civic_desks", "notice_boards", "lab_bench" };
            Vector3[] pos = {
                new Vector3(35f, 90f, 30f), new Vector3(35f, 220f, 35f),
                new Vector3(-50f, 55f, -70f), new Vector3(150f, 60f, -75f),
                new Vector3(2f, 1.75f, 31.5f), new Vector3(-46f, 1.75f, 32f),
                new Vector3(30f, 1.9f, 41f), new Vector3(46f, 1.7f, 29.5f),
                new Vector3(-8f, 1.75f, 31.8f), new Vector3(26.5f, 1.75f, 32.2f), new Vector3(25.5f, 1.7f, 45.6f) };
            Vector3[] look = {
                new Vector3(35f, 0f, 30f), new Vector3(35f, 0f, 35f),
                new Vector3(40f, 0f, 30f), new Vector3(50f, 0f, 30f),
                new Vector3(90f, 2.4f, 30f), new Vector3(24f, 2.3f, 26.5f),
                new Vector3(4f, 2.6f, 48.5f), new Vector3(86f, 2.2f, 17f),
                new Vector3(-8f, 0.9f, 25.9f), new Vector3(26.5f, 0.9f, 26.0f), new Vector3(25.5f, 0.8f, 49.3f) };
            float[] fov = { 40f, 40f, 55f, 55f, 62f, 66f, 64f, 64f, 62f, 62f, 62f };
            bool[] ortho = { true, true, false, false, false, false, false, false, false, false, false };
            float[] orthoSize = { 46f, 125f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f };

            GameObject camGo = new GameObject("ProbeCameraRework");
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 900f; cam.allowHDR = true;
            // Real skybox (DayNightLightingRig sets RenderSettings.skybox for the applied phase) instead of a black
            // backdrop, so probe shots show the in-game sky + ambient light exactly as the player sees them.
            if (RenderSettings.skybox != null) cam.clearFlags = CameraClearFlags.Skybox;
            else { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.52f, 0.62f, 0.74f, 1f); }
            cam.depth = 0;
            UniversalAdditionalCameraData data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true; data.renderShadows = true; data.requiresColorOption = CameraOverrideOption.On; data.requiresDepthOption = CameraOverrideOption.On;
            const int w = 1280, h = 720;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); rt.Create(); cam.targetTexture = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            int ok = 0;
            try
            {
                for (int i = 0; i < names.Length; i++)
                {
                    if (ortho[i]) { cam.orthographic = true; cam.orthographicSize = orthoSize[i]; }
                    else { cam.orthographic = false; cam.fieldOfView = fov[i]; }
                    cam.transform.position = pos[i];
                    Vector3 d = look[i] - pos[i];
                    cam.transform.rotation = ortho[i] ? Quaternion.LookRotation(Vector3.down, Vector3.forward) : Quaternion.LookRotation(d.normalized, Vector3.up);
                    cam.Render();
                    RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); tex.Apply(false); RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(outDir, "rework_" + names[i] + ".png"), tex.EncodeToPNG()); ok++;
                }
                // Visibility-culling pass: same street cameras with TownVisibilityCuller applied (occlusion + fog-vista),
                // logged with hidden / occluded / distance-culled counts; images written as rework_culled_<view>.png.
                try
                {
                    GameObject cullGo = new GameObject("Probe_TownVisibilityCuller");
                    Underlord.Gameplay.TownVisibilityCuller culler = cullGo.AddComponent<Underlord.Gameplay.TownVisibilityCuller>();
                    culler.BuildNow();
                    int[] cullViews = { 4, 5, 7, 8, 9, 6 };
                    for (int q = 0; q < cullViews.Length; q++)
                    {
                        int i = cullViews[q];
                        cam.orthographic = false; cam.fieldOfView = fov[i];
                        cam.transform.position = pos[i];
                        cam.transform.rotation = Quaternion.LookRotation((look[i] - pos[i]).normalized, Vector3.up);
                        culler.EvaluateNow(cam);
                        Debug.Log(string.Format(CultureInfo.InvariantCulture,
                            "[RenderProbe] viscull {0}: entries={1} occluders={2} hidden={3} occluded={4} far={5} vista={6:F0}m ms={7:F2}",
                            names[i], culler.EntryCount, culler.OccluderCount, culler.LastHidden, culler.LastOccluded, culler.LastDistanceCulled, culler.LastVistaDistance, culler.LastEvalMs));
                        cam.Render();
                        RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); tex.Apply(false); RenderTexture.active = null;
                        File.WriteAllBytes(Path.Combine(outDir, "rework_culled_" + names[i] + ".png"), tex.EncodeToPNG());
                    }
                    culler.SetAllVisible();
                    UnityEngine.Object.DestroyImmediate(cullGo);
                }
                catch (Exception e) { Debug.LogWarning("[RenderProbe] viscull pass failed: " + e.Message); }
                // Dusk sun/sky pass (phase 0.30 = the calibrated dusk look): the street-level views + one aerial.
                Underlord.Gameplay.DayNightLightingRig.ApplyAll(0.30f);
                if (RenderSettings.skybox != null) cam.clearFlags = CameraClearFlags.Skybox;
                int[] dusk = { 2, 4, 5, 6, 7, 8, 9 };
                for (int q = 0; q < dusk.Length; q++)
                {
                    int i = dusk[q];
                    if (ortho[i]) { cam.orthographic = true; cam.orthographicSize = orthoSize[i]; }
                    else { cam.orthographic = false; cam.fieldOfView = fov[i]; }
                    cam.transform.position = pos[i];
                    Vector3 d = look[i] - pos[i];
                    cam.transform.rotation = ortho[i] ? Quaternion.LookRotation(Vector3.down, Vector3.forward) : Quaternion.LookRotation(d.normalized, Vector3.up);
                    cam.Render();
                    RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); tex.Apply(false); RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(outDir, "rework_dusk_" + names[i] + ".png"), tex.EncodeToPNG());
                }
                Underlord.Gameplay.DayNightLightingRig.ApplyAll(0.52f);
            }
            catch (Exception e) { Debug.LogError("[RenderProbe] rework failed: " + e); }
            cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(camGo); rt.Release();
            Debug.Log("[RenderProbe] rework: " + ok + "/" + names.Length + " views into " + outDir);
        }

        // ---- Rework diagnostics: apply BaseTownRework + GrandTownBuilder in edit mode and report colliders around key anchors.
        public static void ReworkDiag()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/City_Ashford.unity", OpenSceneMode.Single);
            Underlord.Gameplay.BaseTownRework rework = new GameObject("Probe_BaseTownRework").AddComponent<Underlord.Gameplay.BaseTownRework>();
            rework.Apply();
            Underlord.Gameplay.GrandTownBuilder builder = new GameObject("Probe_GrandTownBuilder").AddComponent<Underlord.Gameplay.GrandTownBuilder>();
            System.Reflection.MethodInfo build = typeof(Underlord.Gameplay.GrandTownBuilder).GetMethod("Build",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (build != null) build.Invoke(builder, null);
            Physics.SyncTransforms();
            string[] anchors = { "RuntimeRoot/Player", "Ashford_Anchors/Motel_Spawn", "Ashford_Anchors/Motel_Bed", "Ashford_Anchors/Hardware_Counter", "Ashford_Anchors/Spur_SaleCounter", "Ashford_Anchors/Alley_Still", "RuntimeRoot/Interactables/HardwareCounter", "RuntimeRoot/Interactables/Still_Interactable", "RuntimeRoot/Interactables/SalePoint" };
            for (int i = 0; i < anchors.Length; i++)
            {
                GameObject go = GameObject.Find(anchors[i]);
                if (go == null) { Debug.Log("[ReworkDiag] MISSING " + anchors[i]); continue; }
                Vector3 p = go.transform.position;
                Collider[] hits = Physics.OverlapSphere(p + Vector3.up * 0.9f, 0.35f, ~0, QueryTriggerInteraction.Ignore);
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                for (int k = 0; k < hits.Length; k++)
                {
                    if (hits[k] == null || hits[k].gameObject == go) continue;
                    bool isPlayer = hits[k].transform.root != null && hits[k].transform.root.name == "Player";
                    if (isPlayer) continue;
                    sb.Append(hits[k].name).Append(" [").Append(PathOf(hits[k].transform)).Append("] ");
                }
                RaycastHit hit;
                bool ground = Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out hit, 4f, ~0, QueryTriggerInteraction.Ignore);
                Debug.Log("[ReworkDiag] " + anchors[i] + " pos=" + p.ToString("F2") + " nearColliders(" + hits.Length + "): " + sb.ToString() + " ground=" + (ground ? (hit.collider.name + "@" + hit.point.y.ToString("F2")) : "NONE"));
            }
            // residual active colliders inside the dissolved old block that are NOT plan/rework/new-build objects
            Collider[] all = UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsSortMode.None);
            int residual = 0;
            for (int i = 0; i < all.Length; i++)
            {
                Collider c = all[i];
                if (c == null || !c.gameObject.activeInHierarchy) continue;
                Vector3 p = c.bounds.center;
                if (p.x < 0f || p.x > 120f || p.z < 0f || p.z > 60f) continue;
                string path = PathOf(c.transform);
                if (path.StartsWith("GrandTown_Geometry/", StringComparison.Ordinal) || path.StartsWith("Probe_", StringComparison.Ordinal)) continue;
                residual++;
                if (residual <= 40) Debug.Log("[ReworkDiag] oldblock-collider: " + c.name + " [" + path + "] c=" + c.bounds.center.ToString("F1"));
            }
            Debug.Log("[ReworkDiag] residual active colliders inside old block rect (excluding GrandTown_Geometry): " + residual);
        }

        /// <summary>LOD read-out for a built town: how many LODGroups exist, levels, bad (empty) groups, renderers per level.</summary>
        private static void LogLodStats(string tag)
        {
            LODGroup[] groups = UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int oneLevel = 0, twoLevel = 0, bad = 0, lod0Renderers = 0, lod1Renderers = 0, allListed = 0;
            for (int gi = 0; gi < groups.Length; gi++)
            {
                LODGroup lg = groups[gi];
                if (lg == null) continue;
                LOD[] lods = lg.GetLODs();
                if (lods == null || lods.Length == 0) { bad++; continue; }
                int live = 0;
                for (int li = 0; li < lods.Length; li++) live += lods[li].renderers != null ? lods[li].renderers.Length : 0;
                int all = lg.GetComponentsInChildren<Renderer>(true).Length;
                if (live == 0) bad++;
                if (all - live == 0) allListed++;
                if (lods.Length == 1) oneLevel++; else if (lods.Length == 2) twoLevel++;
                if (lods.Length >= 1 && lods[0].renderers != null) lod0Renderers += lods[0].renderers.Length;
                if (lods.Length >= 2 && lods[1].renderers != null) lod1Renderers += lods[1].renderers.Length;
            }
            Debug.Log("[RenderProbe] lod " + tag + " groups=" + groups.Length + " oneLevel=" + oneLevel + " twoLevel=" + twoLevel +
                " bad=" + bad + " lod0Renderers=" + lod0Renderers + " lod1Renderers=" + lod1Renderers + " allListed=" + allListed);
        }

        // ---- F1 procedural town probe: builds one F1 city in edit mode (ProceduralCityBuilder.BuildAndTeleport)
        //      and renders aerial + street + plaza + district hub views into <UL_PROBE_DIR>/f1_<city>/ ------------
        [MenuItem("Underlord/Render Procedural F1 Town")]
        public static void CaptureProceduralTown()
        {
            string dir = Environment.GetEnvironmentVariable("UL_PROBE_DIR");
            if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "render-probe");
            string cityId = Environment.GetEnvironmentVariable("UL_PROBE_CITY");
            if (string.IsNullOrEmpty(cityId)) cityId = "millport";
            string outDir = Path.Combine(dir, "f1_" + cityId); Directory.CreateDirectory(outDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.68f, 0.78f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.48f, 0.50f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.28f, 0.26f, 1f);
            RenderSettings.fog = false;
            GameObject sunGo = new GameObject("ProbeSun");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = new Color(1f, 0.95f, 0.86f); sun.intensity = 1.15f; sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(46f, 215f, 0f);
            RenderSettings.sun = sun;

            GameObject bcGo = new GameObject("ProbeProcBuilder");
            Underlord.Gameplay.ProceduralCityBuilder b = bcGo.AddComponent<Underlord.Gameplay.ProceduralCityBuilder>();
            Underlord.Core.GeneratedCityLayout layout = null;
            try { b.BuildAndTeleport(cityId, 1); layout = b.ActiveLayout; }
            catch (Exception e) { Debug.LogError("[RenderProbe] f1 build failed: " + e); }
            if (layout == null) { Debug.Log("[RenderProbe] f1 " + cityId + ": no layout (cityId unknown?)"); UnityEngine.Object.DestroyImmediate(bcGo); return; }
            Vector3 origin = Underlord.Gameplay.ProceduralCityBuilder.ProceduralOrigin;
            float tw = layout.totalWidth, td = layout.totalDepth;
            Debug.Log("[RenderProbe] f1 " + cityId + " built: buildings=" + layout.buildings.Count + " roads=" + layout.roads.Count + " districts=" + layout.districts.Count + " size=" + tw.ToString("F0") + "x" + td.ToString("F0") + " spawn=(" + layout.spawnX.ToString("F0") + "," + layout.spawnZ.ToString("F0") + ")");
            LogLodStats("f1_" + cityId);

            // primary EW boulevard for the street view
            float roadZ = 0f; bool foundRoad = false;
            for (int i = 0; i < layout.roads.Count; i++)
            {
                Underlord.Core.RoadArterySpec r = layout.roads[i];
                if (r.isEastWest && r.isPrimary) { roadZ = r.centerCoord; foundRoad = true; break; }
            }
            if (!foundRoad) { for (int i = 0; i < layout.roads.Count; i++) { Underlord.Core.RoadArterySpec r = layout.roads[i]; if (r.isEastWest) { roadZ = r.centerCoord; break; } } }
            float hubX = 0f, hubZ = 0f;
            if (layout.districts.Count > 1) { hubX = layout.districts[1].centerX; hubZ = layout.districts[1].centerZ; }

            string[] names = { "aerial_sw", "aerial_se", "street_main", "plaza", "district2" };
            Vector3[] pos =
            {
                new Vector3(origin.x - tw * 0.24f, 62f, origin.z - td * 0.40f),
                new Vector3(origin.x + tw * 0.26f, 68f, origin.z - td * 0.44f),
                new Vector3(origin.x - tw * 0.20f, 1.75f, origin.z + roadZ + 3.2f),
                new Vector3(origin.x, 1.8f, origin.z + layout.plazaHalfSize + 9f),
                new Vector3(origin.x + hubX + 9f, 1.75f, origin.z + hubZ + 9f)
            };
            Vector3[] look =
            {
                new Vector3(origin.x, 0f, origin.z), new Vector3(origin.x, 0f, origin.z),
                new Vector3(origin.x + tw * 0.12f, 2.4f, origin.z + roadZ + 3.2f),
                new Vector3(origin.x, 2.6f, origin.z),
                new Vector3(origin.x + hubX, 2.4f, origin.z + hubZ)
            };
            float[] fov = { 55f, 55f, 62f, 60f, 62f };

            GameObject camGo = new GameObject("ProbeF1Cam");
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 900f; cam.allowHDR = true; cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.11f, 0.13f, 1f); cam.depth = 0;
            UniversalAdditionalCameraData data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false; data.renderShadows = true;
            const int w = 1280, h = 720;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); rt.Create(); cam.targetTexture = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            int ok = 0;
            try
            {
                for (int v = 0; v < names.Length; v++)
                {
                    cam.fieldOfView = fov[v];
                    cam.transform.position = pos[v];
                    cam.transform.rotation = Quaternion.LookRotation((look[v] - pos[v]).normalized, Vector3.up);
                    cam.Render();
                    RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); tex.Apply(false); RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(outDir, "f1_" + cityId + "_" + names[v] + ".png"), tex.EncodeToPNG()); ok++;
                }
            }
            catch (Exception e) { Debug.LogError("[RenderProbe] f1 capture failed: " + e); }
            cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(camGo); rt.Release();
            Debug.Log("[RenderProbe] f1 " + cityId + ": " + ok + "/" + names.Length + " views into " + outDir);
        }

        // ---- character lookdev sheet: hero models on a clean neutral stage into <UL_PROBE_DIR>/chars/ -------
        private static GameObject SpawnForProbe(string modelKey, Vector3 pos, float yaw)
        {
            Underlord.Gameplay.Characters.CharacterRecipe r = Underlord.Gameplay.Characters.CharacterPresets.CustomerDefault();
            r.ModelKey = modelKey;
            Underlord.Gameplay.Characters.CharacterFamilyStyle.ApplyToRecipe(r, modelKey);
            r.DisplayName = "";
            GameObject m = Underlord.Gameplay.Characters.CharacterAssembler.Spawn(r, null, pos, yaw);
            if (m == null) return null;
            Underlord.Gameplay.Characters.Nameplates.CharacterNameplate[] plates = m.GetComponentsInChildren<Underlord.Gameplay.Characters.Nameplates.CharacterNameplate>(true);
            for (int i = 0; i < plates.Length; i++) if (plates[i] != null) UnityEngine.Object.DestroyImmediate(plates[i].gameObject);
            Underlord.Gameplay.Characters.CharacterFillLight[] fills = m.GetComponentsInChildren<Underlord.Gameplay.Characters.CharacterFillLight>(true);
            for (int i = 0; i < fills.Length; i++) if (fills[i] != null) fills[i].gameObject.SetActive(false);
            Collider[] cols = m.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++) if (cols[i] != null) cols[i].enabled = false;
            return m;
        }

        private static Light MakeDirLight(Transform parent, string name, Vector3 euler, Color color, float intensity)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.Euler(euler);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = color;
            l.intensity = intensity;
            l.shadows = LightShadows.Soft;
            return l;
        }

        [MenuItem("Underlord/Render Character Lineup")]
        public static void CaptureCharacterLineup()
        {
            string dir = Environment.GetEnvironmentVariable("UL_PROBE_DIR");
            if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "render-probe");
            string outDir = Path.Combine(dir, "chars"); Directory.CreateDirectory(outDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.66f, 0.72f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.46f, 0.48f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.26f, 0.25f, 0.24f, 1f);
            RenderSettings.fog = false;
            RenderSettings.sun = null;

            GameObject stage = new GameObject("ProbeCharStage");
            // character faces +Z (camera at +Z). Key from front-right-top (yaw ~195 = travels toward -Z), fill front-left, rim behind.
            MakeDirLight(stage.transform, "Key", new Vector3(32f, 200f, 0f), new Color(1f, 0.94f, 0.86f), 1.15f);
            MakeDirLight(stage.transform, "Fill", new Vector3(18f, 150f, 0f), new Color(0.72f, 0.82f, 1f), 0.40f);
            MakeDirLight(stage.transform, "Rim", new Vector3(16f, 20f, 0f), new Color(1f, 0.80f, 0.55f), 0.85f);

            string[] keys =
            {
                "Char_bridie_okane", "Char_mac_tulley", "Char_tessa_mae_keenan",
                "Char_dash_beaumont", "Char_simone_beaumont", "Char_lorna_bouchard",
                "Char_wren_halloran", "Char_joe_teller", "Char_ines_montoya"
            };
            float[] xs = new float[keys.Length];
            int spawnedOk = 0;
            for (int i = 0; i < keys.Length; i++)
            {
                float x = (i - 4) * 1.12f;
                xs[i] = x;
                GameObject m = SpawnForProbe(keys[i], new Vector3(x, 0f, 0f), 0f);
                if (m != null) spawnedOk++;
                else Debug.LogWarning("[RenderProbe] lineup: model missing " + keys[i]);
            }
            Debug.Log("[RenderProbe] lineup spawned " + spawnedOk + "/" + keys.Length);
            GameObject camGo = new GameObject("ProbeCharCam");
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 200f; cam.allowHDR = true; cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.085f, 0.095f, 0.115f, 1f); cam.depth = 0;
            UniversalAdditionalCameraData data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false; data.renderShadows = true;
            const int w = 1280, h = 720;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); rt.Create(); cam.targetTexture = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);

            string[] names = { "lineup", "trio_okane", "trio_beaumont", "trio_halloran", "bust_bridie", "bust_dash", "bust_wren", "bust_bridie_34" };
            Vector3[] pos =
            {
                new Vector3(0f, 1.0f, 9.6f), new Vector3(-3.36f, 0.95f, 3.9f), new Vector3(1.12f, 0.95f, 3.9f), new Vector3(3.36f, 0.95f, 3.9f),
                new Vector3(-4.48f, 1.42f, 1.55f), new Vector3(0f, 1.42f, 1.55f), new Vector3(2.24f, 1.42f, 1.55f), new Vector3(-3.62f, 1.42f, 1.32f)
            };
            Vector3[] look =
            {
                new Vector3(0f, 0.96f, 0f), new Vector3(-3.36f, 0.92f, 0f), new Vector3(1.12f, 0.92f, 0f), new Vector3(3.36f, 0.92f, 0f),
                new Vector3(-4.48f, 1.38f, 0f), new Vector3(0f, 1.38f, 0f), new Vector3(2.24f, 1.38f, 0f), new Vector3(-4.48f, 1.38f, 0f)
            };
            float[] fov = { 34f, 36f, 36f, 36f, 30f, 30f, 30f, 30f };
            int ok = 0;
            try
            {
                for (int v = 0; v < names.Length; v++)
                {
                    cam.fieldOfView = fov[v];
                    cam.transform.position = pos[v];
                    cam.transform.rotation = Quaternion.LookRotation((look[v] - pos[v]).normalized, Vector3.up);
                    cam.Render();
                    RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); tex.Apply(false); RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(outDir, "chars_" + names[v] + ".png"), tex.EncodeToPNG()); ok++;
                }
            }
            catch (Exception e) { Debug.LogError("[RenderProbe] lineup failed: " + e); }
            cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(camGo); rt.Release();
            Debug.Log("[RenderProbe] lineup: " + ok + "/" + names.Length + " views into " + outDir);
        }

        private static string PathOf(Transform t)
        {
            string s = t.name;
            Transform p = t.parent;
            int guard = 0;
            while (p != null && guard++ < 8) { s = p.name + "/" + s; p = p.parent; }
            return s;
        }

    }
}
