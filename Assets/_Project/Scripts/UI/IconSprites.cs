using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Runtime loader + applier for the UNDERLORD UI icon set (icons are authored as SVG in
    /// docs/art/ui/svg/icons/&lt;id&gt;.svg and rasterized to white 64 x 64 tintable PNGs at
    /// Assets/_Project/Resources/UI/Icons/ui_icon_&lt;id&gt;.png; manifest docs/art/ui/svg/icons.json).
    ///
    /// White glyph + Image.color tint: every PNG is #FFFFFF on transparent, so the tint passed to
    /// Apply() is the icon colour. Palette tints below mirror the UiKit tokens (Cream #F5F1E6,
    /// Amber #FFD27A, Muted #BEC8D8, Red #FF9A8C, Green #9AD6A0).
    ///
    /// Loading is lazy and cached per id (one Resources.Load attempt per id; a miss is remembered
    /// so a missing icon never re-spams the loader). Every member is null-safe: Get(null / "" /
    /// unknown id) returns null and Apply() on a missing icon sets sprite = null (the Image stays
    /// a plain tinted rectangle - never throws).
    ///
    /// Test seam: SpriteLoader (default Resources.Load&lt;Sprite&gt;("UI/Icons/ui_icon_" + id)) +
    /// ResetCache(). Engine-free tests can point SpriteLoader at a fake and call ResetCache().
    ///
    /// Usage in a runtime-built panel:
    ///     Image img = UiKit.MakeSizedImage(parent, "Hud_CashIcon", null, IconSprites.Cream, ...);
    ///     IconSprites.Apply(img, "cash", IconSprites.Amber, 24f);   // id from docs/art/ui/svg/icons.json
    /// </summary>
    public static class IconSprites
    {
        /// <summary>Resources folder (relative to Resources/, with trailing slash).</summary>
        public const string ResourceFolder = "UI/Icons/";
        /// <summary>File prefix: Resource path = "UI/Icons/" + "ui_icon_" + id.</summary>
        public const string FilePrefix = "ui_icon_";

        // ---------------------------------------------------------------- palette tints (UiKit tokens)

        /// <summary>#F5F1E6 - primary text / default icon tint.</summary>
        public static readonly Color Cream = UiKit.Cream;
        /// <summary>#FFD27A - accent / selection / kicker.</summary>
        public static readonly Color Amber = UiKit.Amber;
        /// <summary>#BEC8D8 - secondary text / inactive icons.</summary>
        public static readonly Color Muted = UiKit.Muted;
        /// <summary>#FF9A8C - errors / heat / danger.</summary>
        public static readonly Color Red = UiKit.Red;
        /// <summary>#9AD6A0 - success / confirmation / cash.</summary>
        public static readonly Color Green = UiKit.Green;

        // ---------------------------------------------------------------- cache + test seam

        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private static readonly HashSet<string> MissingIds = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// Test seam. When set, called with the full resource path ("UI/Icons/ui_icon_cash")
        /// instead of Resources.Load&lt;Sprite&gt;. Null result = missing icon.
        /// </summary>
        public static Func<string, Sprite> SpriteLoader { get; set; }

        /// <summary>Drops every cached sprite + remembered misses so the next Get() loads again (tests / hot reload).</summary>
        public static void ResetCache()
        {
            Cache.Clear();
            MissingIds.Clear();
        }

        /// <summary>Number of icons currently resolved and cached (diagnostics / tests).</summary>
        public static int CachedCount { get { return Cache.Count; } }

        /// <summary>Full Resources path for an icon id: "UI/Icons/ui_icon_" + id (null -&gt; "UI/Icons/ui_icon_").</summary>
        public static string ResourcePath(string id)
        {
            return ResourceFolder + FilePrefix + (id ?? string.Empty);
        }

        // ---------------------------------------------------------------- lookup

        /// <summary>True when the icon id resolves to a sprite (null / empty / unknown -&gt; false).</summary>
        public static bool Has(string id)
        {
            return Get(id) != null;
        }

        /// <summary>
        /// The sprite for an icon id ("cash", "dirty_cash", "wanted_dead_or_alive", ... - see
        /// docs/art/ui/svg/icons.json). Loads once through Resources.Load&lt;Sprite&gt;("UI/Icons/ui_icon_" + id)
        /// and caches the result. Null when id is null / empty / whitespace / unknown, or when the
        /// loader returns null or throws - never throws.
        /// </summary>
        public static Sprite Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            string key = id.Trim();
            if (key.Length == 0) return null;

            Sprite cached;
            if (Cache.TryGetValue(key, out cached)) return cached;
            if (MissingIds.Contains(key)) return null;

            Sprite sprite = null;
            try
            {
                string path = ResourceFolder + FilePrefix + key;
                Func<string, Sprite> loader = SpriteLoader;
                sprite = loader != null ? loader(path) : Resources.Load<Sprite>(path);
            }
            catch (Exception)
            {
                sprite = null;
            }

            if (sprite != null) Cache[key] = sprite;
            else MissingIds.Add(key);
            return sprite;
        }

        // ---------------------------------------------------------------- applying to an Image

        /// <summary>
        /// Applies an icon to an Image: sprite (Get(id), null when missing), Image.Type.Simple,
        /// tint colour, preserveAspect = true, raycastTarget = false. size &gt; 0 also sets
        /// rectTransform.sizeDelta = (size, size) (square icon, placed by the existing anchors /
        /// pivot). No-op on a null Image; a missing icon leaves the Image a plain tinted
        /// rectangle. Never throws.
        /// </summary>
        public static void Apply(Image img, string id, Color tint, float size = 0f)
        {
            if (img == null) return;
            img.sprite = Get(id);
            img.type = Image.Type.Simple;
            img.color = tint;
            img.preserveAspect = true;
            img.raycastTarget = false;
            if (size > 0f)
            {
                RectTransform rt = img.rectTransform;
                if (rt != null) rt.sizeDelta = new Vector2(size, size);
            }
        }

        /// <summary>Apply with the default Cream (#F5F1E6) tint.</summary>
        public static void Apply(Image img, string id, float size = 0f)
        {
            Apply(img, id, Cream, size);
        }
    }
}
