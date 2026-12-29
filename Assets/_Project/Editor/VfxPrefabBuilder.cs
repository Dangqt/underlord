// VfxPrefabBuilder.cs - UNDERLORD Visual Pipeline Phase 2: Art/VFX + Resources/VFX starter pack (Antigravity).
//
// Menu:  Underlord/Build VFX Prefabs   (-executeMethod Underlord.EditorTools.VfxPrefabBuilder.Build)
//
// Generates URP particle materials under Assets/_Project/Art/VFX/ and all 9 runtime-loadable prefabs under
// Assets/_Project/Resources/VFX/<Name>.prefab matching the published VFX contract in docs/team/antigravity-sync.md:
//   - VFX_StillSteam        (looping warm steam wisps, anchor: still pot top y+1.45)
//   - VFX_PourSplash        (one-shot 0.9s amber splash droplets, anchor: mix station pour point)
//   - VFX_GrowDust          (looping violet grow-lamp dust motes, anchor: grow tray center y+1.6)
//   - VFX_StreetDustMotes   (looping warm dusk dust motes, anchor: streetlamp head y-0.4)
//   - VFX_CashBurst         (one-shot 1.2s green bill/spark burst, anchor: sale counter / tribute)
//   - VFX_PoliceStrobe      (looping red/blue strobe emitter, anchor: cop/patrol)
//   - VFX_Effect_BigHead    (one-shot 1.0s cartoon pop burst, anchor: customer head)
//   - VFX_Effect_NeonGlow   (looping 6s cyan/magenta neon sparkle aura, anchor: customer torso)
//   - VFX_Effect_Hoppy      (one-shot 0.8s ground dust ring puff, anchor: customer feet)
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Underlord.EditorTools
{
    public static class VfxPrefabBuilder
    {
        public const string VfxArtFolder = "Assets/_Project/Art/VFX";
        public const string VfxResFolder = "Assets/_Project/Resources/VFX";
        public const string SoftTexPath = VfxArtFolder + "/T_VFX_SoftParticle.png";
        public const string MatAdditivePath = VfxArtFolder + "/M_VFX_SoftAdditive.mat";
        public const string MatAlphaPath = VfxArtFolder + "/M_VFX_SoftAlpha.mat";
        public const string ParticleShaderName = "Universal Render Pipeline/Particles/Unlit";

        public static readonly string[] ContractPrefabNames =
        {
            "VFX_StillSteam",
            "VFX_PourSplash",
            "VFX_GrowDust",
            "VFX_StreetDustMotes",
            "VFX_CashBurst",
            "VFX_PoliceStrobe",
            "VFX_Effect_BigHead",
            "VFX_Effect_NeonGlow",
            "VFX_Effect_Hoppy",
        };

        [MenuItem("Underlord/Build VFX Prefabs", false, 83)]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[VfxBuilder] Exit Play Mode before building VFX prefabs.");
                return;
            }

            AssetDatabase.Refresh();
            EnsureFolder(VfxArtFolder);
            EnsureFolder(VfxResFolder);

            Texture2D softTex = ConfigureSoftParticleTexture();
            Material matAdd = EnsureParticleMaterial(MatAdditivePath, softTex, additive: true);
            Material matAlpha = EnsureParticleMaterial(MatAlphaPath, softTex, additive: false);
            if (matAdd == null || matAlpha == null)
            {
                Debug.LogError("[VfxBuilder] URP particle shader '" + ParticleShaderName + "' not found - aborted.");
                return;
            }

            int built = 0;
            built += BuildStillSteam(matAlpha) ? 1 : 0;
            built += BuildPourSplash(matAdd) ? 1 : 0;
            built += BuildGrowDust(matAdd) ? 1 : 0;
            built += BuildStreetDustMotes(matAdd) ? 1 : 0;
            built += BuildCashBurst(matAdd) ? 1 : 0;
            built += BuildPoliceStrobe(matAdd) ? 1 : 0;
            built += BuildEffectBigHead(matAdd) ? 1 : 0;
            built += BuildEffectNeonGlow(matAdd) ? 1 : 0;
            built += BuildEffectHoppy(matAlpha) ? 1 : 0;

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[VfxBuilder] built " + built + "/" + ContractPrefabNames.Length + " VFX prefabs under " + VfxResFolder);
        }

        private static Texture2D ConfigureSoftParticleTexture()
        {
            TextureImporter ti = AssetImporter.GetAtPath(SoftTexPath) as TextureImporter;
            if (ti != null)
            {
                bool dirty = false;
                if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; dirty = true; }
                if (!ti.sRGBTexture) { ti.sRGBTexture = true; dirty = true; }
                if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
                if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; dirty = true; }
                if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
                if (ti.maxTextureSize != 128) { ti.maxTextureSize = 128; dirty = true; }
                if (ti.textureCompression != TextureImporterCompression.Compressed) { ti.textureCompression = TextureImporterCompression.Compressed; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(SoftTexPath);
        }

        private static Material EnsureParticleMaterial(string path, Texture2D tex, bool additive)
        {
            Shader sh = Shader.Find(ParticleShaderName);
            if (sh == null) sh = Shader.Find("Particles/Standard Unlit");
            if (sh == null) return null;

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(sh);
                mat.name = Path.GetFileNameWithoutExtension(path);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != sh)
            {
                mat.shader = sh;
            }

            if (tex != null) mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            // URP Particles/Unlit transparent surface setup
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", additive ? 2f : 0f); // 0=Alpha, 2=Additive
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", additive ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_ColorMode", 0f); // Multiply with vertex color
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (additive) mat.EnableKeyword("_BLENDMODE_ADD");
            else mat.DisableKeyword("_BLENDMODE_ADD");
            mat.renderQueue = 3000;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // -----------------------------------------------------------------------------------------------------
        //  THE 9 CONTRACT PREFABS
        // -----------------------------------------------------------------------------------------------------
        private static bool BuildStillSteam(Material mat)
        {
            GameObject go = new GameObject("VFX_StillSteam");
            ParticleSystem ps = ConfigureBase(go, mat, loop: true, duration: 3.0f, lifetime: new ParticleSystem.MinMaxCurve(1.8f, 2.8f),
                speed: new ParticleSystem.MinMaxCurve(0.22f, 0.45f), size: new ParticleSystem.MinMaxCurve(0.16f, 0.34f), maxParticles: 36);
            var main = ps.main;
            main.startColor = new Color(0.95f, 0.90f, 0.82f, 0.28f);
            main.gravityModifier = -0.04f;
            var em = ps.emission; em.rateOverTime = 9f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 16f; sh.radius = 0.14f;
            sh.rotation = new Vector3(-90f, 0f, 0f);
            ApplyFadeOverLifetime(ps, new Color(0.98f, 0.93f, 0.85f), 0f, 0.30f, 0f);
            ApplySizeGrow(ps, 0.65f, 1.85f);
            return SaveAndDestroy(go, "VFX_StillSteam");
        }

        private static bool BuildPourSplash(Material mat)
        {
            GameObject go = new GameObject("VFX_PourSplash");
            ParticleSystem ps = ConfigureBase(go, mat, loop: false, duration: 0.9f, lifetime: new ParticleSystem.MinMaxCurve(0.35f, 0.70f),
                speed: new ParticleSystem.MinMaxCurve(0.6f, 1.4f), size: new ParticleSystem.MinMaxCurve(0.035f, 0.075f), maxParticles: 40);
            var main = ps.main;
            main.startColor = new Color(1.0f, 0.70f, 0.22f, 0.90f);
            main.gravityModifier = 0.65f;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 18, 26) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 0.06f;
            sh.rotation = new Vector3(-90f, 0f, 0f);
            ApplyFadeOverLifetime(ps, new Color(1.0f, 0.76f, 0.28f), 0.95f, 0.75f, 0f);
            ApplySizeGrow(ps, 1.0f, 0.25f);
            return SaveAndDestroy(go, "VFX_PourSplash");
        }

        private static bool BuildGrowDust(Material mat)
        {
            GameObject go = new GameObject("VFX_GrowDust");
            ParticleSystem ps = ConfigureBase(go, mat, loop: true, duration: 5.0f, lifetime: new ParticleSystem.MinMaxCurve(2.5f, 4.5f),
                speed: new ParticleSystem.MinMaxCurve(0.03f, 0.09f), size: new ParticleSystem.MinMaxCurve(0.025f, 0.06f), maxParticles: 45);
            var main = ps.main;
            main.startColor = new Color(0.78f, 0.45f, 1.0f, 0.42f);
            main.gravityModifier = -0.008f;
            var em = ps.emission; em.rateOverTime = 10f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(1.5f, 1.1f, 1.2f);
            ApplyFadeOverLifetime(ps, new Color(0.82f, 0.52f, 1.0f), 0f, 0.45f, 0f);
            return SaveAndDestroy(go, "VFX_GrowDust");
        }

        private static bool BuildStreetDustMotes(Material mat)
        {
            GameObject go = new GameObject("VFX_StreetDustMotes");
            ParticleSystem ps = ConfigureBase(go, mat, loop: true, duration: 6.0f, lifetime: new ParticleSystem.MinMaxCurve(3.0f, 5.5f),
                speed: new ParticleSystem.MinMaxCurve(0.04f, 0.12f), size: new ParticleSystem.MinMaxCurve(0.035f, 0.08f), maxParticles: 36);
            var main = ps.main;
            main.startColor = new Color(1.0f, 0.80f, 0.48f, 0.36f);
            main.gravityModifier = 0.005f;
            var em = ps.emission; em.rateOverTime = 7f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 32f; sh.radius = 0.35f;
            sh.rotation = new Vector3(90f, 0f, 0f);
            ApplyFadeOverLifetime(ps, new Color(1.0f, 0.82f, 0.50f), 0f, 0.38f, 0f);
            return SaveAndDestroy(go, "VFX_StreetDustMotes");
        }

        private static bool BuildCashBurst(Material mat)
        {
            GameObject go = new GameObject("VFX_CashBurst");
            ParticleSystem ps = ConfigureBase(go, mat, loop: false, duration: 1.2f, lifetime: new ParticleSystem.MinMaxCurve(0.55f, 1.05f),
                speed: new ParticleSystem.MinMaxCurve(0.9f, 2.2f), size: new ParticleSystem.MinMaxCurve(0.06f, 0.13f), maxParticles: 48);
            var main = ps.main;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.35f, 0.92f, 0.48f, 0.95f), new Color(1.0f, 0.86f, 0.36f, 0.95f));
            main.gravityModifier = 0.45f;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 24, 34) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 38f; sh.radius = 0.12f;
            sh.rotation = new Vector3(-90f, 0f, 0f);
            ApplyFadeOverLifetime(ps, new Color(0.55f, 0.98f, 0.62f), 1f, 0.85f, 0f);
            ApplySizeGrow(ps, 1.1f, 0.35f);
            return SaveAndDestroy(go, "VFX_CashBurst");
        }

        private static bool BuildPoliceStrobe(Material mat)
        {
            GameObject go = new GameObject("VFX_PoliceStrobe");
            // Root red strobe
            ParticleSystem psRed = ConfigureBase(go, mat, loop: true, duration: 1.0f, lifetime: new ParticleSystem.MinMaxCurve(0.22f, 0.30f),
                speed: new ParticleSystem.MinMaxCurve(0.02f, 0.08f), size: new ParticleSystem.MinMaxCurve(0.45f, 0.72f), maxParticles: 16);
            var mr = psRed.main; mr.startColor = new Color(1.0f, 0.14f, 0.14f, 0.75f);
            var er = psRed.emission; er.rateOverTime = 0f; er.SetBursts(new[] { new ParticleSystem.Burst(0.0f, 2), new ParticleSystem.Burst(0.18f, 2) });
            var sr = psRed.shape; sr.shapeType = ParticleSystemShapeType.Sphere; sr.radius = 0.08f;
            ApplyFadeOverLifetime(psRed, new Color(1.0f, 0.15f, 0.15f), 0.9f, 0.4f, 0f);

            // Child blue alternating strobe
            GameObject blueGo = new GameObject("Strobe_Blue");
            blueGo.transform.SetParent(go.transform, false);
            blueGo.transform.localPosition = new Vector3(0.22f, 0f, 0f);
            ParticleSystem psBlue = ConfigureBase(blueGo, mat, loop: true, duration: 1.0f, lifetime: new ParticleSystem.MinMaxCurve(0.22f, 0.30f),
                speed: new ParticleSystem.MinMaxCurve(0.02f, 0.08f), size: new ParticleSystem.MinMaxCurve(0.45f, 0.72f), maxParticles: 16);
            var mb = psBlue.main; mb.startColor = new Color(0.16f, 0.45f, 1.0f, 0.75f);
            var eb = psBlue.emission; eb.rateOverTime = 0f; eb.SetBursts(new[] { new ParticleSystem.Burst(0.50f, 2), new ParticleSystem.Burst(0.68f, 2) });
            var sb = psBlue.shape; sb.shapeType = ParticleSystemShapeType.Sphere; sb.radius = 0.08f;
            ApplyFadeOverLifetime(psBlue, new Color(0.18f, 0.50f, 1.0f), 0.9f, 0.4f, 0f);
            return SaveAndDestroy(go, "VFX_PoliceStrobe");
        }

        private static bool BuildEffectBigHead(Material mat)
        {
            GameObject go = new GameObject("VFX_Effect_BigHead");
            ParticleSystem ps = ConfigureBase(go, mat, loop: false, duration: 1.0f, lifetime: new ParticleSystem.MinMaxCurve(0.45f, 0.85f),
                speed: new ParticleSystem.MinMaxCurve(1.1f, 2.4f), size: new ParticleSystem.MinMaxCurve(0.10f, 0.22f), maxParticles: 36);
            var main = ps.main;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.82f, 0.24f, 0.95f), new Color(1.0f, 0.44f, 0.20f, 0.95f));
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 22, 30) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.18f;
            ApplyFadeOverLifetime(ps, new Color(1.0f, 0.78f, 0.28f), 1f, 0.7f, 0f);
            ApplySizeGrow(ps, 1.25f, 0.2f);
            return SaveAndDestroy(go, "VFX_Effect_BigHead");
        }

        private static bool BuildEffectNeonGlow(Material mat)
        {
            GameObject go = new GameObject("VFX_Effect_NeonGlow");
            ParticleSystem ps = ConfigureBase(go, mat, loop: true, duration: 6.0f, lifetime: new ParticleSystem.MinMaxCurve(0.8f, 1.5f),
                speed: new ParticleSystem.MinMaxCurve(0.12f, 0.35f), size: new ParticleSystem.MinMaxCurve(0.06f, 0.14f), maxParticles: 60);
            var main = ps.main;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.18f, 0.95f, 1.0f, 0.80f), new Color(1.0f, 0.25f, 0.88f, 0.80f));
            main.gravityModifier = -0.05f;
            var em = ps.emission; em.rateOverTime = 18f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.ConeVolume; sh.angle = 0f; sh.radius = 0.38f; sh.length = 0.9f;
            ApplyFadeOverLifetime(ps, new Color(0.45f, 0.95f, 1.0f), 0f, 0.85f, 0f);
            ApplySizeGrow(ps, 0.5f, 1.15f);
            return SaveAndDestroy(go, "VFX_Effect_NeonGlow");
        }

        private static bool BuildEffectHoppy(Material mat)
        {
            GameObject go = new GameObject("VFX_Effect_Hoppy");
            ParticleSystem ps = ConfigureBase(go, mat, loop: false, duration: 0.8f, lifetime: new ParticleSystem.MinMaxCurve(0.35f, 0.70f),
                speed: new ParticleSystem.MinMaxCurve(0.9f, 1.8f), size: new ParticleSystem.MinMaxCurve(0.14f, 0.28f), maxParticles: 32);
            var main = ps.main;
            main.startColor = new Color(0.88f, 0.78f, 0.62f, 0.55f);
            main.gravityModifier = 0.08f;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 18, 24) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.25f;
            sh.rotation = new Vector3(-90f, 0f, 0f);
            ApplyFadeOverLifetime(ps, new Color(0.90f, 0.80f, 0.66f), 0.7f, 0.45f, 0f);
            ApplySizeGrow(ps, 0.7f, 1.9f);
            return SaveAndDestroy(go, "VFX_Effect_Hoppy");
        }

        // -----------------------------------------------------------------------------------------------------
        //  HELPERS
        // -----------------------------------------------------------------------------------------------------
        private static ParticleSystem ConfigureBase(GameObject go, Material mat, bool loop, float duration,
            ParticleSystem.MinMaxCurve lifetime, ParticleSystem.MinMaxCurve speed, ParticleSystem.MinMaxCurve size, int maxParticles)
        {
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = loop;
            main.duration = duration;
            main.startLifetime = lifetime;
            main.startSpeed = speed;
            main.startSize = size;
            main.maxParticles = maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = true;
            main.stopAction = loop ? ParticleSystemStopAction.None : ParticleSystemStopAction.Destroy;

            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.renderMode = ParticleSystemRenderMode.Billboard;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return ps;
        }

        private static void ApplyFadeOverLifetime(ParticleSystem ps, Color tint, float a0, float aMid, float a1)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(tint, 0f), new GradientColorKey(tint, 1f) },
                new[] { new GradientAlphaKey(a0, 0f), new GradientAlphaKey(aMid, 0.25f), new GradientAlphaKey(a1, 1f) }
            );
            col.color = new ParticleSystem.MinMaxGradient(g);
        }

        private static void ApplySizeGrow(ParticleSystem ps, float s0, float s1)
        {
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            AnimationCurve c = new AnimationCurve(new Keyframe(0f, s0), new Keyframe(1f, s1));
            sz.size = new ParticleSystem.MinMaxCurve(1f, c);
        }

        private static bool SaveAndDestroy(GameObject go, string name)
        {
            string path = VfxResFolder + "/" + name + ".prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab != null;
        }

        private static void EnsureFolder(string assetFolder)
        {
            if (AssetDatabase.IsValidFolder(assetFolder)) return;
            string[] parts = assetFolder.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }
    }
}
