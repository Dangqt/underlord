using System;
using UnityEngine;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Runtime UI kit for the UNDERLORD runtime-built panels (CharacterSelectUI, PhoneTabsUI,
    /// PauseMenuUI and any other self-building panel): the shared design tokens + the UI sprite
    /// set + small legacy-uGUI (Image / Text / RectTransform) builders. No TextMeshPro, no prefab
    /// dependency, no gameplay state.
    ///
    /// Palette tokens (hud-spec section 18 / the UI upgrade):
    ///   Bg      #0F0D0C  a1.00     Panel   #14110F  a0.92     Panel2  #1C1815  a0.95
    ///   Line    #3A322C  a1.00     Cream   #F5F1E6  a1.00     Amber   #FFD27A  a1.00
    ///   Muted   #BEC8D8  a1.00     Red     #FF9A8C  a1.00     Green   #9AD6A0  a1.00
    /// plus Ink (#14110F a1, dark text on amber), Dim (#000000 a0.55, full-screen dimmer) and
    /// PanelOpaque (#14110F a0.96, modal card frame).
    ///
    /// Sprites live in Assets/_Project/Resources/UI (white, tintable PNGs imported as Sprites):
    ///   ui_round_16, ui_round_8, ui_pill, ui_outline_16, ui_ring, ui_disc, ui_shade_v, ui_shade_h
    /// They are loaded lazily through Resources.Load&lt;Sprite&gt;("UI/ui_…") and cached (one attempt
    /// per sprite). Every getter is null-safe: when the sprite is missing (not imported yet, or the
    /// loader returns null / throws) the getter returns null and Style() falls back to a plain
    /// rectangle of the same colour (sprite = null, Image.Type.Simple).
    ///
    /// Style(Image, Sprite, Color, raycastTarget = false): sets sprite, type (Sliced for the
    /// 9-slice kit sprites ui_round_16 / ui_round_8 / ui_pill / ui_outline_16, Simple otherwise),
    /// colour and raycastTarget (default false: decoration never blocks clicks).
    ///
    /// Test seam: SpriteLoader (default Resources.Load&lt;Sprite&gt;) + ResetCache(). Engine-free
    /// tests live in the temp harness (rocco_t069_verify); the Unity EditMode assembly does not
    /// reference UL.UI, so there is no EditMode fixture for this file.
    /// </summary>
    public static class UiKit
    {
        // ------------------------------------------------------------------ palette tokens

        public const string BgHex = "#0F0D0C";
        public const string PanelHex = "#14110F";
        public const string Panel2Hex = "#1C1815";
        public const string LineHex = "#3A322C";
        public const string CreamHex = "#F5F1E6";
        public const string AmberHex = "#FFD27A";
        public const string MutedHex = "#BEC8D8";
        public const string RedHex = "#FF9A8C";
        public const string GreenHex = "#9AD6A0";

        private static readonly Color BgColor = Rgb(0x0F, 0x0D, 0x0C, 1f);
        private static readonly Color PanelColor = Rgb(0x14, 0x11, 0x0F, 0.92f);
        private static readonly Color Panel2Color = Rgb(0x1C, 0x18, 0x15, 0.95f);
        private static readonly Color LineColor = Rgb(0x3A, 0x32, 0x2C, 1f);
        private static readonly Color CreamColor = Rgb(0xF5, 0xF1, 0xE6, 1f);
        private static readonly Color AmberColor = Rgb(0xFF, 0xD2, 0x7A, 1f);
        private static readonly Color MutedColor = Rgb(0xBE, 0xC8, 0xD8, 1f);
        private static readonly Color RedColor = Rgb(0xFF, 0x9A, 0x8C, 1f);
        private static readonly Color GreenColor = Rgb(0x9A, 0xD6, 0xA0, 1f);
        private static readonly Color InkColor = Rgb(0x14, 0x11, 0x0F, 1f);
        private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.55f);
        private static readonly Color PanelOpaqueColor = Rgb(0x14, 0x11, 0x0F, 0.96f);

        /// <summary>#0F0D0C opaque — the darkest backing.</summary>
        public static Color Bg { get { return BgColor; } }
        /// <summary>#14110F alpha 0.92 — panel surface.</summary>
        public static Color Panel { get { return PanelColor; } }
        /// <summary>#1C1815 alpha 0.95 — second-level surface (rows, cards).</summary>
        public static Color Panel2 { get { return Panel2Color; } }
        /// <summary>#3A322C — hairline / outline.</summary>
        public static Color Line { get { return LineColor; } }
        /// <summary>#F5F1E6 — primary text.</summary>
        public static Color Cream { get { return CreamColor; } }
        /// <summary>#FFD27A — accent / selection / kicker.</summary>
        public static Color Amber { get { return AmberColor; } }
        /// <summary>#BEC8D8 — secondary text.</summary>
        public static Color Muted { get { return MutedColor; } }
        /// <summary>#FF9A8C — errors.</summary>
        public static Color Red { get { return RedColor; } }
        /// <summary>#9AD6A0 — success / confirmation.</summary>
        public static Color Green { get { return GreenColor; } }
        /// <summary>#14110F opaque — dark text drawn on an amber fill.</summary>
        public static Color Ink { get { return InkColor; } }
        /// <summary>#000000 alpha 0.55 — full-screen dimmer behind a modal card.</summary>
        public static Color Dim { get { return DimColor; } }
        /// <summary>#14110F alpha 0.96 — modal card frame.</summary>
        public static Color PanelOpaque { get { return PanelOpaqueColor; } }

        private static Color Rgb(int r, int g, int b, float a)
        {
            return new Color(r / 255f, g / 255f, b / 255f, a);
        }

        // ------------------------------------------------------------------ sprites (lazy, cached, null-safe)

        public const string ResourceFolder = "UI/";

        private static Sprite _round16, _round8, _pill, _outline16, _ring, _disc, _shadeV, _shadeH;
        private static bool _round16Tried, _round8Tried, _pillTried, _outline16Tried, _ringTried, _discTried, _shadeVTried, _shadeHTried;
        private static Font _font;
        private static bool _fontTried;

        /// <summary>
        /// Test seam. When set, called with the full resource path ("UI/ui_round_16") instead of
        /// Resources.Load&lt;Sprite&gt;. Null result = missing sprite (plain-rectangle fallback).
        /// </summary>
        public static Func<string, Sprite> SpriteLoader { get; set; }

        /// <summary>Drops every cached sprite + the font so the next getter loads again (tests / hot reload).</summary>
        public static void ResetCache()
        {
            _round16 = _round8 = _pill = _outline16 = _ring = _disc = _shadeV = _shadeH = null;
            _round16Tried = _round8Tried = _pillTried = _outline16Tried = _ringTried = _discTried = _shadeVTried = _shadeHTried = false;
            _font = null;
            _fontTried = false;
        }

        /// <summary>ui_round_16 — 16 px corner radius card / panel (9-slice).</summary>
        public static Sprite Round16() { return LoadSprite(ref _round16, ref _round16Tried, "ui_round_16"); }
        /// <summary>ui_round_8 — 8 px corner radius row / pill (9-slice).</summary>
        public static Sprite Round8() { return LoadSprite(ref _round8, ref _round8Tried, "ui_round_8"); }
        /// <summary>ui_pill — full pill / tab / button (9-slice).</summary>
        public static Sprite Pill() { return LoadSprite(ref _pill, ref _pillTried, "ui_pill"); }
        /// <summary>ui_outline_16 — rounded outline frame (9-slice).</summary>
        public static Sprite Outline16() { return LoadSprite(ref _outline16, ref _outline16Tried, "ui_outline_16"); }
        /// <summary>ui_ring — ring (Simple).</summary>
        public static Sprite Ring() { return LoadSprite(ref _ring, ref _ringTried, "ui_ring"); }
        /// <summary>ui_disc — filled disc (Simple).</summary>
        public static Sprite Disc() { return LoadSprite(ref _disc, ref _discTried, "ui_disc"); }
        /// <summary>ui_shade_v — vertical shade gradient (Simple).</summary>
        public static Sprite ShadeV() { return LoadSprite(ref _shadeV, ref _shadeVTried, "ui_shade_v"); }
        /// <summary>ui_shade_h — horizontal shade gradient (Simple).</summary>
        public static Sprite ShadeH() { return LoadSprite(ref _shadeH, ref _shadeHTried, "ui_shade_h"); }

        private static Sprite LoadSprite(ref Sprite cache, ref bool tried, string resourceName)
        {
            if (tried) return cache;
            tried = true;
            try
            {
                string path = ResourceFolder + resourceName;
                Func<string, Sprite> loader = SpriteLoader;
                cache = loader != null ? loader(path) : Resources.Load<Sprite>(path);
            }
            catch (Exception)
            {
                cache = null;
            }
            return cache;
        }

        /// <summary>True for the 9-slice kit sprites (Round16 / Round8 / Pill / Outline16) — Style() picks Image.Type.Sliced for those.</summary>
        public static bool IsSliced(Sprite sprite)
        {
            if (sprite == null) return false;
            return ReferenceEquals(sprite, _round16) || ReferenceEquals(sprite, _round8)
                || ReferenceEquals(sprite, _pill) || ReferenceEquals(sprite, _outline16);
        }

        // ------------------------------------------------------------------ styling

        /// <summary>
        /// Applies a kit sprite + tint to an Image: sprite, type (Sliced for the 9-slice kit
        /// sprites, else Simple), color, raycastTarget (default false). A null sprite leaves the
        /// Image a plain tinted rectangle (Image.Type.Simple).
        /// </summary>
        public static void Style(Image img, Sprite sprite, Color color, bool raycastTarget = false)
        {
            Style(img, sprite, color, IsSliced(sprite), raycastTarget);
        }

        /// <summary>Style overload with an explicit slice flag (for prefab sprites whose border is not a kit sprite).</summary>
        public static void Style(Image img, Sprite sprite, Color color, bool sliced, bool raycastTarget)
        {
            if (img == null) return;
            img.sprite = sprite;
            img.type = sprite != null && sliced ? Image.Type.Sliced : Image.Type.Simple;
            img.color = color;
            img.raycastTarget = raycastTarget;
        }

        /// <summary>Tints a Text (no-op on null).</summary>
        public static void Style(Text text, Color color)
        {
            if (text != null) text.color = color;
        }

        // ------------------------------------------------------------------ rect / object helpers

        /// <summary>Creates a RectTransform GameObject under parent (parented with worldPositionStays = false).</summary>
        public static GameObject NewUiObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            Transform t = go.transform;
            if (t != null && parent != null) t.SetParent(parent, false);
            return go;
        }

        /// <summary>The RectTransform of a UI GameObject (null when go is null).</summary>
        public static RectTransform RectOf(GameObject go)
        {
            if (go == null) return null;
            RectTransform rt = go.GetComponent<RectTransform>();
            if (rt != null) return rt;
            Transform t = go.transform;
            return t as RectTransform;
        }

        /// <summary>Anchors to the full parent rect with the given insets (left, top, right, bottom).</summary>
        public static void Stretch(RectTransform rt, float left = 0f, float top = 0f, float right = 0f, float bottom = 0f)
        {
            if (rt == null) return;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>Fixed-size placement: anchors at (ax, ay), pivot at (px, py), anchoredPosition (x, y), size (w, h).</summary>
        public static void Place(RectTransform rt, float ax, float ay, float px, float py, float x, float y, float w, float h)
        {
            if (rt == null) return;
            rt.anchorMin = new Vector2(ax, ay);
            rt.anchorMax = new Vector2(ax, ay);
            rt.pivot = new Vector2(px, py);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        // ------------------------------------------------------------------ builders

        /// <summary>
        /// Creates an Image child with arbitrary anchors and offsets (offsetMin / offsetMax in
        /// parent space). Sets sprite + tint through Style(). Returns the Image.
        /// </summary>
        public static Image MakeImage(Transform parent, string name, Sprite sprite, Color color, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax, bool raycastTarget = false)
        {
            GameObject go = NewUiObject(name, parent);
            RectTransform rt = RectOf(go);
            if (rt != null)
            {
                rt.anchorMin = anchorMin;
                rt.anchorMax = anchorMax;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.offsetMin = offsetMin;
                rt.offsetMax = offsetMax;
            }
            Image img = go.AddComponent<Image>();
            Style(img, sprite, color, raycastTarget);
            return img;
        }

        /// <summary>Full-stretch Image child (anchors 0..1, zero offsets).</summary>
        public static Image MakeStretchedImage(Transform parent, string name, Sprite sprite, Color color, bool raycastTarget = false)
        {
            return MakeImage(parent, name, sprite, color, Vector2.zero, new Vector2(1f, 1f), Vector2.zero, Vector2.zero, raycastTarget);
        }

        /// <summary>Fixed-size Image child: anchor (ax, ay), pivot (px, py), anchoredPosition (x, y), size (w, h).</summary>
        public static Image MakeSizedImage(Transform parent, string name, Sprite sprite, Color color,
            float ax, float ay, float px, float py, float x, float y, float width, float height, bool raycastTarget = false)
        {
            GameObject go = NewUiObject(name, parent);
            Place(RectOf(go), ax, ay, px, py, x, y, width, height);
            Image img = go.AddComponent<Image>();
            Style(img, sprite, color, raycastTarget);
            return img;
        }

        /// <summary>Built-in legacy uGUI font (LegacyRuntime.ttf, Arial.ttf fallback), cached. Null when neither exists.</summary>
        public static Font BuiltinFont()
        {
            if (_fontTried) return _font;
            _fontTried = true;
            try { _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
            catch (Exception) { _font = null; }
            if (_font != null) return _font;
            try { _font = Resources.GetBuiltinResource<Font>("Arial.ttf"); }
            catch (Exception) { _font = null; }
            return _font;
        }

        /// <summary>Smallest font size BestFit may shrink a label to (never above the authored size).</summary>
        public const int BestFitMinSize = 10;

        /// <summary>
        /// Creates a Text child with fixed placement (anchor, pivot, position, size), font size,
        /// weight, alignment and colour. The text never escapes its rect:
        ///   verticalOverflow = VerticalWrapMode.Truncate always (legacy Text clips extra lines);
        ///   horizontalOverflow = HorizontalWrapMode.Wrap always — legacy uGUI only has Wrap and
        ///   Overflow for the horizontal axis (there is no HorizontalWrapMode.Truncate), so Wrap
        ///   is the only value that keeps a label inside its own width; anything that still does
        ///   not fit is clipped vertically by the Truncate above / by the parent RectMask2D.
        /// The wrap flag is kept for signature compatibility (both values produce Wrap).
        /// bestFit = true enables resizeTextForBestFit with min = BestFitMinSize (or fontSize when
        /// smaller) and max = fontSize — for titles / headlines that must never clip.
        /// Never a raycast target.
        /// </summary>
        public static Text MakeText(Transform parent, string name, string content, int fontSize, Color color, bool bold, TextAnchor alignment,
            float ax, float ay, float px, float py, float x, float y, float w, float h, bool wrap = false, bool bestFit = false)
        {
            GameObject go = NewUiObject(name, parent);
            Place(RectOf(go), ax, ay, px, py, x, y, w, h);
            Text text = go.AddComponent<Text>();
            Font font = BuiltinFont();
            if (font != null) text.font = font;
            text.fontSize = fontSize;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.alignment = alignment;
            text.color = color;
            text.text = content ?? "";
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            if (bestFit)
            {
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = fontSize < BestFitMinSize ? fontSize : BestFitMinSize;
                text.resizeTextMaxSize = fontSize;
            }
            else
            {
                text.resizeTextForBestFit = false;
            }
            text.raycastTarget = false;
            return text;
        }

        /// <summary>
        /// Idempotent, allocation-free overflow guard for any legacy uGUI Text (prefab or runtime):
        /// vertical always Truncate; horizontal always Wrap (legacy uGUI has no horizontal truncate,
        /// so an Overflow value becomes Wrap — the only mode that stays inside the width); raycast
        /// target false. Never changes the font, rect, alignment or colour.
        /// </summary>
        public static void ClampText(Text text)
        {
            if (text == null) return;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
        }

        /// <summary>
        /// Idempotent RectMask2D guard: returns the existing RectMask2D on the GameObject or adds
        /// one. Put it on a content container / card (never on a full-screen dimmer or root) so
        /// children clip to the container rect.
        /// </summary>
        public static RectMask2D EnsureMask(GameObject go)
        {
            if (go == null) return null;
            RectMask2D mask = go.GetComponent<RectMask2D>();
            if (mask == null) mask = go.AddComponent<RectMask2D>();
            return mask;
        }

        /// <summary>Component overload of EnsureMask (Image / Text / RectTransform / MonoBehaviour).</summary>
        public static RectMask2D EnsureMask(Component target)
        {
            return target == null ? null : EnsureMask(target.gameObject);
        }

        /// <summary>Transform overload of EnsureMask.</summary>
        public static RectMask2D EnsureMask(Transform target)
        {
            return target == null ? null : EnsureMask(target.gameObject);
        }
    }
}
