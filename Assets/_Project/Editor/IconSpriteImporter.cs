// IconSpriteImporter.cs - UNDERLORD UI icon import (SVG icon system, docs/art/ui/README.md).
//
// Menu:  Underlord/Import Icons   (-executeMethod Underlord.EditorTools.IconSpriteImporter.Build)
// Also callable as IconSpriteImporter.EnsureImported() from HudPrefabBuilder / other builders.
//
// The PNGs are white, tintable 64 x 64 icon sprites generated from the SVG sources by
// docs/art/ui/svg/make_svg_icons.py (contact sheet docs/art/ui/pv_icons.png, manifest
// docs/art/ui/svg/icons.json) in Assets/_Project/Resources/UI/Icons/:
//   ui_icon_<id>.png    (e.g. ui_icon_cash.png, ui_icon_dirty_cash.png, ui_icon_grow_tent.png)
//
// Import settings (each ui_icon_*.png, applied only when a value differs - idempotent):
//   Texture Type = Sprite, Sprite Mode = Single, Pixels Per Unit 100, Alpha Is Transparency on,
//   sRGB on, Filter Bilinear, Wrap Clamp, mipmaps off, Max Size 128, NPOT None, Uncompressed,
//   spriteBorder (0, 0, 0, 0). SaveAndReimport only when dirty. Sprites are loaded with
//   AssetDatabase.LoadAssetAtPath<Sprite> (fallback LoadAllAssetsAtPath).
//
// Returns Dictionary<string, Sprite> keyed by asset name = "ui_icon_<id>" (same keying as
// UiKitBuilder.EnsureImported: ui_round_16, ...), in ordinal path order. A missing folder logs one
// warning and returns an empty map; a PNG that fails to yield a Sprite logs a warning and is left
// out. In Play Mode the import is skipped with a warning (same guard as UiKitBuilder).
//
// Log: [IconImporter] imported N icon sprites (M reimported, K skipped)
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Underlord.EditorTools
{
    /// <summary>Imports every Assets/_Project/Resources/UI/Icons/ui_icon_*.png as a tintable Sprite.</summary>
    public static class IconSpriteImporter
    {
        public const string IconsFolder = "Assets/_Project/Resources/UI/Icons";
        public const string FilePrefix = "ui_icon_";
        public const float PixelsPerUnit = 100f;
        public const int MaxSize = 128;

        [MenuItem("Underlord/Import Icons", false, 73)]
        public static void Build()
        {
            EnsureImported();
        }

        /// <summary>
        /// Imports every ui_icon_*.png under Resources/UI/Icons (idempotent) and returns
        /// asset name ("ui_icon_&lt;id&gt;") -&gt; Sprite. Empty when the folder is missing, no PNGs
        /// exist, or the Editor is in / entering Play Mode. Logs "[IconImporter] imported N icon sprites ...".
        /// </summary>
        public static Dictionary<string, Sprite> EnsureImported()
        {
            Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[IconImporter] Exit Play Mode before importing the icon sprites.");
                return sprites;
            }

            AssetDatabase.Refresh();
            if (!AssetDatabase.IsValidFolder(IconsFolder))
            {
                Debug.LogWarning("[IconImporter] folder not found: " + IconsFolder
                    + " - 0 icon sprites imported (run docs/art/ui/svg/make_svg_icons.py first)");
                return sprites;
            }

            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { IconsFolder });
            List<string> paths = new List<string>();
            for (int i = 0; i < guids.Length; i++)
            {
                string p = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(p)) continue;
                if (!p.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
                string file = Path.GetFileName(p);
                if (!file.StartsWith(FilePrefix, StringComparison.Ordinal)) continue;
                if (!paths.Contains(p)) paths.Add(p);
            }
            paths.Sort(StringComparer.Ordinal);

            int ok = 0, reimported = 0, skipped = 0;
            for (int i = 0; i < paths.Count; i++)
            {
                string path = paths[i];
                string name = Path.GetFileNameWithoutExtension(path);
                TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null)
                {
                    Debug.LogWarning("[IconImporter] " + path + " is not imported as a texture - icon '" + name + "' skipped");
                    skipped++;
                    continue;
                }

                bool dirty = false;
                if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; dirty = true; }
                if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; dirty = true; }
                if (Mathf.Abs(ti.spritePixelsPerUnit - PixelsPerUnit) > 0.0001f) { ti.spritePixelsPerUnit = PixelsPerUnit; dirty = true; }
                if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
                if (!ti.sRGBTexture) { ti.sRGBTexture = true; dirty = true; }
                if (ti.filterMode != FilterMode.Bilinear) { ti.filterMode = FilterMode.Bilinear; dirty = true; }
                if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; dirty = true; }
                if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
                if (ti.maxTextureSize != MaxSize) { ti.maxTextureSize = MaxSize; dirty = true; }
                if (ti.textureCompression != TextureImporterCompression.Compressed) { ti.textureCompression = TextureImporterCompression.Compressed; dirty = true; }
                if (ti.npotScale != TextureImporterNPOTScale.None) { ti.npotScale = TextureImporterNPOTScale.None; dirty = true; }
                if (ti.spriteBorder != Vector4.zero) { ti.spriteBorder = Vector4.zero; dirty = true; }
                if (dirty) { ti.SaveAndReimport(); reimported++; }

                Sprite sprite = LoadSprite(path);
                if (sprite == null)
                {
                    Debug.LogWarning("[IconImporter] " + path + " imported as Sprite but no Sprite asset was found - icon '" + name + "' skipped");
                    skipped++;
                    continue;
                }
                sprites[name] = sprite;
                ok++;
            }

            Debug.Log("[IconImporter] imported " + ok + " icon sprites at 128px Compressed (" + reimported + " reimported, " + skipped + " skipped); Resources/UI/Icons preserved for Resources.Load<Sprite>");
            return sprites;
        }

        private static Sprite LoadSprite(string path)
        {
            Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (s != null) return s;
            UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(path);
            if (all != null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    Sprite sp = all[i] as Sprite;
                    if (sp != null) return sp;
                }
            }
            return null;
        }
    }
}
