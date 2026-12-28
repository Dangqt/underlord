using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Underlord.EditorTools
{
    /// <summary>
    /// Audit + one-click fix for emissive materials whose _EmissionColor is set but whose _EMISSION
    /// keyword never got persisted (URP Lit / Simple Lit gate emission on the keyword - Ada audit
    /// Minor 1, 2026-12-28: M_Scheme_Glow, Ashford_Sign_Neon, Kit_Glow_Warm had an empty
    /// m_ValidKeywords, so the glow was inert).
    ///
    /// Fix path (Ada Minor 3): Material.EnableKeyword + SetDirty did not persist in the builders,
    /// so this writes the keyword straight into the serialized material (`m_ValidKeywords` string
    /// array via SerializedObject) and clears the EmissiveIsBlack lightmap flag, then saves. The
    /// on-disk YAML is re-checked after SaveAssets. Idempotent; only touches materials under
    /// Assets/_Project/Art/Materials. Menu: Underlord/Audit Material Emission Keywords,
    /// executeMethod Underlord.EditorTools.MaterialKeywordAudit.Fix.
    /// </summary>
    public static class MaterialKeywordAudit
    {
        private const string MaterialRoot = "Assets/_Project/Art/Materials";
        private const string EmissionColor = "_EmissionColor";
        private const string EmissionKeyword = "_EMISSION";
        private const int EmissiveIsBlackBit = 4; // MaterialGlobalIlluminationFlags.EmissiveIsBlack

        [MenuItem("Underlord/Audit Material Emission Keywords")]
        public static void Fix()
        {
            if (!Directory.Exists(MaterialRoot))
            {
                Debug.LogWarning("[EmissionAudit] material root missing: " + MaterialRoot);
                return;
            }
            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { MaterialRoot });
            int scanned = 0, fixedCount = 0, stillBad = 0;
            List<string> names = new List<string>();
            List<string> patchedFiles = new List<string>();
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null || !mat.HasProperty(EmissionColor)) continue;
                scanned++;
                Color e = mat.GetColor(EmissionColor);
                bool wantsEmission = e.r > 0.01f || e.g > 0.01f || e.b > 0.01f;
                if (!wantsEmission) continue;
                if (SavedKeywordContains(path, EmissionKeyword)) continue;

                // 1. Serialized write of m_ValidKeywords (the path that actually persists on disk).
                SerializedObject so = new SerializedObject(mat);
                SerializedProperty valid = so.FindProperty("m_ValidKeywords");
                bool wrote = false;
                bool saved = false;
                if (valid != null && valid.isArray)
                {
                    bool present = false;
                    for (int k = 0; k < valid.arraySize; k++)
                    {
                        SerializedProperty el = valid.GetArrayElementAtIndex(k);
                        if (el != null && el.stringValue == EmissionKeyword) { present = true; break; }
                    }
                    if (!present)
                    {
                        valid.InsertArrayElementAtIndex(valid.arraySize);
                        valid.GetArrayElementAtIndex(valid.arraySize - 1).stringValue = EmissionKeyword;
                    }
                    SerializedProperty invalid = so.FindProperty("m_InvalidKeywords");
                    if (invalid != null && invalid.isArray)
                    {
                        for (int k = invalid.arraySize - 1; k >= 0; k--)
                        {
                            SerializedProperty el = invalid.GetArrayElementAtIndex(k);
                            if (el != null && el.stringValue == EmissionKeyword) invalid.DeleteArrayElementAtIndex(k);
                        }
                    }
                    SerializedProperty flags = so.FindProperty("m_LightmapFlags");
                    if (flags != null && flags.propertyType == SerializedPropertyType.Integer)
                        flags.intValue = flags.intValue & ~EmissiveIsBlackBit;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    wrote = true;
                }
                // 2. SerializedObject write alone does not persist for URP 17 Lit (observed: m_ValidKeywords
                // stays [] on disk after SaveAssets - Unity reconciles the keyword set against the in-memory
                // Material). Fall through to the on-disk text patch below for whatever is still missing.
                saved = SavedKeywordContains(path, EmissionKeyword);
                if (!saved)
                {
                    // 3. Text-level patch of the text-serialized .mat (Unity 6 materials are text YAML):
                    //    add "- _EMISSION" to m_ValidKeywords (or turn "m_ValidKeywords: []" into a list)
                    //    and drop it from m_InvalidKeywords if present. Then reimport.
                    if (PatchMaterialText(path, EmissionKeyword)) { saved = SavedKeywordContains(path, EmissionKeyword); if (saved) patchedFiles.Add(path); }
                }
                if (saved)
                {
                    fixedCount++;
                    names.Add(mat.name);
                }
                else
                {
                    stillBad++;
                    names.Add(mat.name + " (FAILED)");
                }
            }
            if (patchedFiles.Count > 0)
            {
                AssetDatabase.Refresh();
                for (int i = 0; i < patchedFiles.Count; i++)
                {
                    try { AssetDatabase.ImportAsset(patchedFiles[i], ImportAssetOptions.ForceUpdate); } catch { }
                }
            }
            // 4. Verify what actually landed on disk.
            if (fixedCount > 0)
            {
                stillBad = 0;
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (mat == null || !mat.HasProperty(EmissionColor)) continue;
                    Color e = mat.GetColor(EmissionColor);
                    if (e.r <= 0.01f && e.g <= 0.01f && e.b <= 0.01f) continue;
                    if (!SavedKeywordContains(path, EmissionKeyword)) stillBad++;
                }
            }
            Debug.Log("[EmissionAudit] scanned " + scanned + " material(s) with _EmissionColor; fixed " + fixedCount
                + (fixedCount > 0 ? " (" + string.Join(", ", names) + ")" : "")
                + "; on-disk verification: " + (stillBad == 0 ? "all emissive materials carry - _EMISSION" : stillBad + " STILL missing the keyword")
                + "; assets saved " + (fixedCount > 0));
        }

        private static bool PatchMaterialText(string assetPath, string keyword)
        {
            try
            {
                string full = Path.GetFullPath(assetPath);
                if (!File.Exists(full)) return false;
                string text = File.ReadAllText(full);
                if (text.Contains("- " + keyword)) return true;
                const string empty = "  m_ValidKeywords: []\n";
                const string head = "  m_ValidKeywords:\n";
                if (text.Contains(empty))
                {
                    text = text.Replace(empty, head + "  - " + keyword + "\n");
                }
                else if (text.Contains(head) && !text.Contains("- " + keyword + "\n"))
                {
                    text = text.Replace(head, head + "  - " + keyword + "\n");
                }
                else
                {
                    return false;
                }
                File.WriteAllText(full, text);
                return true;
            }
            catch
            {
                return false;
            }
        }

        // The YAML on disk is the source of truth for whether the keyword persisted.
        private static bool SavedKeywordContains(string assetPath, string keyword)
        {
            try
            {
                string full = Path.GetFullPath(assetPath);
                if (!File.Exists(full)) return false;
                string text = File.ReadAllText(full);
                return text.Contains("- " + keyword);
            }
            catch
            {
                return false;
            }
        }
    }
}
