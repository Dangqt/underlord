using System;
using System.Collections.Generic;
using UnityEngine;

namespace Underlord.Gameplay.Characters
{
    /// <summary>
    /// Shared material factory for procedural characters: one flat-colour URP Lit material per
    /// palette hex, cached in a static dictionary (never MaterialPropertyBlock, never per-instance
    /// clones). Shader resolution: "Universal Render Pipeline/Lit" -> "Universal Render Pipeline/Simple Lit"
    /// -> "Standard". Colour = the palette hex (#RRGGBB), smoothness 0.10, metallic 0, no emission
    /// (docs/art/palette.md sec. 1: cloth/skin smoothness 0.05-0.15, metallic 0).
    ///
    /// UNITY-UNVERIFIED (no Editor on this machine): shader names, _BaseColor / _Smoothness / _Metallic
    /// property names (each write is behind HasProperty, so a renamed property degrades to "not set").
    /// </summary>
    public static class CharacterMaterials
    {
        public const float DefaultSmoothness = 0.10f;
        public const float DefaultMetallic = 0.0f;

        public const string LitShaderName = "Universal Render Pipeline/Lit";
        public const string SimpleLitShaderName = "Universal Render Pipeline/Simple Lit";
        public const string StandardShaderName = "Standard";

        private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>(StringComparer.Ordinal);
        private static Shader _shader;

        /// <summary>Number of distinct palette materials currently cached.</summary>
        public static int CachedCount { get { return Cache.Count; } }

        /// <summary>First shader found: URP Lit, then URP Simple Lit, then Standard (null when none exists).</summary>
        public static Shader ResolveShader()
        {
            if (_shader != null) return _shader;
            _shader = Shader.Find(LitShaderName);
            if (_shader == null) _shader = Shader.Find(SimpleLitShaderName);
            if (_shader == null) _shader = Shader.Find(StandardShaderName);
            return _shader;
        }

        /// <summary>Shared material for a palette hex ("#RRGGBB"); invalid hexes map to white. Cached.</summary>
        public static Material Get(string hex)
        {
            string key = NormaliseKey(hex);
            Material cached;
            if (Cache.TryGetValue(key, out cached) && cached != null) return cached;

            Material created = Create(key);
            if (created != null) Cache[key] = created;
            return created;
        }

        /// <summary>Creates a fresh material (not cached).</summary>
        public static Material Create(string hex)
        {
            string key = NormaliseKey(hex);
            Shader shader = ResolveShader();
            if (shader == null)
            {
                Debug.LogWarning("Underlord: no character shader found (URP Lit / Simple Lit / Standard all missing); character material for " + key + " not created.");
                return null;
            }

            Material mat = new Material(shader);
            mat.name = "Char_" + key;
            Color color = CharacterPalette.ToColor(key);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else mat.color = color;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", DefaultSmoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", DefaultSmoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", DefaultMetallic);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", new Color(0f, 0f, 0f, 1f));
            return mat;
        }

        /// <summary>Drops the shader + material cache (e.g. on play-mode exit with domain reload disabled).</summary>
        public static void ClearCache()
        {
            Cache.Clear();
            _shader = null;
        }

        private static string NormaliseKey(string hex)
        {
            if (!CharacterPalette.IsHex(hex)) return "#FFFFFF";
            string trimmed = hex.Trim().ToUpperInvariant();
            if (trimmed[0] != '#') trimmed = "#" + trimmed;
            return trimmed;
        }
    }
}
