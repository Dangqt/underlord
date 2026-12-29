using System;
using Underlord.Gameplay.Characters.Nameplates;
using UnityEngine;

namespace Underlord.Gameplay.WorldUI
{
    /// <summary>
    /// Single source of truth for the floating world label (title + subtitle + "[E] prompt" pill +
    /// optional alt-hint line under the pill, see IInteractAltHint) — T-061,
    /// docs/narrative/world-labels-spec.md, docs/narrative/nameplate-spec.md §12. Every distance, size,
    /// colour, offset and sorting order lives here so WorldTitleTag / WorldLabelWidget /
    /// WorldLabelDirector contain no magic numbers.
    ///
    /// Units: metres (billboard-local, 1 unit = 1 m), degrees, TextMesh font units.
    /// Pure helpers (TitleAlpha, PromptInRange, EstimateTextWidth, PillWidth, CenterBelow) are
    /// engine-free maths; the builders (BuildPillTexture, BuildPillMesh) touch only UnityEngine data types.
    /// </summary>
    public static class WorldLabelStyle
    {
        // ---- proximity (3D distance from the viewer position to the label anchor, metres) ----
        public const float DefaultTitleFarMeters = 9f;        // title + subtitle hidden at and beyond this
        public const float DefaultTitleNearMeters = 5f;       // fully opaque inside this; linear fade 5 -> 9 m
        public const float DefaultPromptRangeMeters = 3.4f;   // "[E] ..." pill range (PlayerInteractor ray is 3 m)
        public const float DefaultHeightOffsetMeters = 0f;    // root + heightOffset when there is no anchor/collider

        // ---- prompt-only labels (interactable doors/crates: no title, no subtitle) readability polish (AAA Wave 5) ----
        // Applied ONLY to labels whose title AND subtitle are both empty (the "[E] ..." pill alone): the prompt fades
        // out toward the screen edge / behind the viewer, and dims gently when the viewer is almost on top of it.
        // Character / building / site names (any title or subtitle) are never touched by these.
        public const float PromptViewFadeFullDot = 0.25f;     // facing dot at/above this: full opacity (~75 deg off-axis)
        public const float PromptViewFadeZeroDot = 0.05f;     // facing dot at/below this: faded out / hidden (~87 deg, behind)
        public const float PromptNearFadeFullMeters = 1.1f;   // viewer at/beyond this distance: full opacity
        public const float PromptNearFadeMinMeters = 0.5f;    // viewer at/inside this distance: dimmed to PromptNearFadeMinAlpha
        public const float PromptNearFadeMinAlpha = 0.35f;    // close-approach floor: pill stays legible, stops filling the view

        // ---- timing ----
        public const float ViewerRetrySeconds = 0.5f;         // Camera.main lookup retry while missing
        public const float InteractorRetrySeconds = 0.5f;     // PlayerInteractor lookup retry while missing
        public const float PromptPollSeconds = 0.2f;          // GetPromptText() poll interval (~5 Hz)
        public const float OpacityWriteEpsilon = 0.002f;
        public const float AngleWriteEpsilon = 0.02f;

        // ---- typography (legacy TextMesh, fontSize 56 everywhere) ----
        public const int FontSize = 56;
        public const float TitleCharacterSize = 0.022f;      // ~0.17 m line box at fontSize 56
        public const float SubtitleScale = 0.65f;
        public const float PromptScale = 0.80f;
        public const float AltHintScale = 0.55f;              // alt-hint line under the pill: 0.55x title size
        public const float SubtitleCharacterSize = TitleCharacterSize * SubtitleScale;  // 0.0143
        public const float PromptCharacterSize = TitleCharacterSize * PromptScale;      // 0.0176
        public const float AltHintCharacterSize = TitleCharacterSize * AltHintScale;    // 0.0121
        public const float TitleLineHeightMeters = 0.17f;     // fallback when the TextMesh mesh bounds are not readable yet
        public const float SubtitleLineHeightMeters = TitleLineHeightMeters * SubtitleScale; // 0.1105
        public const float AltHintLineHeightMeters = TitleLineHeightMeters * AltHintScale;   // 0.0935
        public const float OutlineOffsetMeters = 0.010f;      // dark copy shifted right/down in the billboard plane
        public const float OutlineDepthMeters = 0.003f;       // pushed away from the viewer (+Z local)
        public const float EstimatedGlyphAdvanceFactor = 0.05f; // width estimate: chars * fontSize * characterSize * this

        // ---- layout (billboard-local metres; origin = anchor point) ----
        public const float TitleCenterAboveAnchorMeters = 0.20f; // title line centre above the anchor
        public const float SubtitleGapMeters = 0.015f;
        public const float PillGapMeters = 0.07f;
        public const float AltHintGapMeters = 0.045f;           // gap between the pill's bottom edge and the alt-hint line box
        public const float PillHeightMeters = 0.22f;
        public const float PillPaddingHorizontalMeters = 0.16f;  // each side of the prompt text
        public const float PillMinWidthMeters = 0.30f;
        public const float PillCenterAboveAnchorWithoutTitleMeters = 0.14f; // pill-only (no title/subtitle) layout
        public const float PillDepthOffsetMeters = 0.004f;       // behind the prompt text (away from the viewer)
        public const float PillLocalScaleFocused = 1.06f;
        public const float MaxPitchDegrees = 25f;               // billboard lean, same rule as CharacterNameplate

        // ---- pill texture / mesh ----
        public const int PillTextureSize = 48;
        public const int PillBorderPixels = 2;
        public const float PillCornerRadiusPixels = 24f;        // half of the 48 px texture -> capsule ends
        public const int PillVertexCount = 16;                  // 4x4 9-slice grid
        public const int PillTriangleIndexCount = 54;           // 18 triangles

        // ---- prompt text ----
        public const string DefaultPromptKeyLabel = "E";         // the Interact action key shown inside [...]
        public const string PromptPrefixOpen = "[";
        public const string PromptPrefixClose = "] ";

        // ---- sorting / render queue ----
        // One transparent-sort priority per layer: pill lowest, then prompt, then subtitle, then title.
        public const int PillSortingOrder = 0;
        public const int PromptOutlineSortingOrder = 1;
        public const int PromptSortingOrder = 2;
        public const int SubtitleOutlineSortingOrder = 3;
        public const int SubtitleSortingOrder = 4;
        public const int TitleOutlineSortingOrder = 5;
        public const int TitleSortingOrder = 6;
        public const int AltHintOutlineSortingOrder = 7;       // alt-hint line sits below the pill (spatially disjoint; own orders keep draw order deterministic)
        public const int AltHintSortingOrder = 8;
        // Role accent bar (AAA Wave 3, docs/narrative/nameplate-spec.md §13): thin underline directly under
        // the title line (or the subtitle when there is no title). Built lazily only for non-Default roles.
        public const int AccentSortingOrder = 9;
        public const int AccentRenderQueue = 2980;
        public const float AccentHeightMeters = NameplateStyle.AccentHeightMeters;   // 0.022 m
        public const float AccentGapMeters = NameplateStyle.AccentGapMeters;         // 0.028 m
        public const float AccentMaxOpacity = NameplateStyle.AccentMaxOpacity;       // 0.95
        public const float AccentMinWidthMeters = NameplateStyle.AccentMinWidthMeters;
        public const float AccentMaxWidthMeters = NameplateStyle.AccentMaxWidthMeters;
        // The pill draws BEFORE the legacy TextMesh font material (built-in font material, queue 3000):
        // SRP transparent sorting is renderQueue first, sortingOrder second, so a queue above 3000 would
        // paint the pill over the prompt text.
        public const int PillRenderQueue = 2960;

        // ---- colours (never colour-only: the prompt text and the pill scale also change on focus) ----
        public static readonly Color TitleColor = new Color32(0xF1, 0xEC, 0xE0, 0xFF);        // cream #F1ECE0
        public static readonly Color SubtitleColor = new Color32(0xBE, 0xC8, 0xD8, 0xFF);     // muted #BEC8D8
        public static readonly Color OutlineColor = new Color32(0x0F, 0x10, 0x16, 0xFF);      // near-black #0F1016
        public static readonly Color PromptIdleColor = new Color32(0xF1, 0xEC, 0xE0, 0xFF);   // cream
        public static readonly Color PromptFocusedColor = new Color32(0xF2, 0xB8, 0x4B, 0xFF); // amber #F2B84B
        public static readonly Color PillIdleBackground = WithAlpha((Color)new Color32(0x0A, 0x0B, 0x10, 0xFF), 0.86f);   // #0A0B10 @ 0.86
        public static readonly Color PillIdleBorder = new Color32(0x46, 0x50, 0x6A, 0xFF);                               // slate #46506A
        public static readonly Color PillFocusedBackground = WithAlpha((Color)new Color32(0x1A, 0x14, 0x08, 0xFF), 0.92f); // #1A1408 @ 0.92
        public static readonly Color PillFocusedBorder = new Color32(0xF2, 0xB8, 0x4B, 0xFF);                            // amber #F2B84B
        public static readonly Color AltHintIdleColor = new Color32(0xBE, 0xC8, 0xD8, 0xFF);                              // muted #BEC8D8 (same as SubtitleColor)
        public static readonly Color AltHintFocusedColor = new Color32(0xF2, 0xB8, 0x4B, 0xFF);                           // amber #F2B84B (same as PromptFocusedColor)

        private static Color WithAlpha(Color c, float a)
        {
            c.a = a;
            return c;
        }

        // ===================================================================================== pure rules

        /// <summary>
        /// Title/subtitle opacity 0..1 at <paramref name="distance"/> metres: 1 inside <paramref name="nearDistance"/>,
        /// linear 1 -> 0 up to <paramref name="farDistance"/>, 0 at and beyond it. Same guards as the character
        /// nameplate (NaN / negative / infinite distance -> 0; far &lt;= 0 or non-finite -> 0).
        /// </summary>
        public static float TitleAlpha(float distance, float nearDistance, float farDistance)
        {
            return NameplateVisibility.Opacity01(distance, nearDistance, farDistance);
        }

        /// <summary>
        /// Eased title presentation (AAA Wave 3, docs/narrative/nameplate-spec.md §13.5): alpha = smoothstep of
        /// the band progress p (p = 0 at the far edge → alpha 0, p = 1 at the near edge → alpha 1; soft landing at
        /// both ends instead of a linear ramp), scale = 0.92 → 1.0 ramp (same curve as NameplateStyle.Evaluate with
        /// plateau 1: fully opaque inside the near band, no dimmed plateau). Range guards identical to TitleAlpha:
        /// NaN / negative / infinite distance → (0, 0.92); far ≤ 0 → hidden.
        /// </summary>
        public static NameplatePresentation TitlePresentation(float distance, float nearDistance, float farDistance)
        {
            float p = NameplateVisibility.Opacity01(distance, nearDistance, farDistance);
            if (float.IsNaN(p) || p <= 0f) return new NameplatePresentation(0f, NameplateStyle.MinScale);
            if (p >= 1f) return new NameplatePresentation(1f, 1f);
            float alpha = NameplateStyle.SmoothStep01(p);
            float sT = p <= NameplateStyle.ScaleRampStart ? 0f : (p - NameplateStyle.ScaleRampStart) / (1f - NameplateStyle.ScaleRampStart);
            float scale = NameplateStyle.MinScale + (1f - NameplateStyle.MinScale) * NameplateStyle.SmoothStep01(sT);
            return new NameplatePresentation(alpha, scale);
        }

        /// <summary>Eased title opacity only (0..1); endpoints identical to <see cref="TitleAlpha"/> (1 at near, 0 at far).</summary>
        public static float EasedTitleAlpha(float distance, float nearDistance, float farDistance)
        {
            return TitlePresentation(distance, nearDistance, farDistance).Alpha;
        }

        /// <summary>Eased label scale only (0.92..1.0) from <see cref="TitlePresentation"/>.</summary>
        public static float EasedTitleScale(float distance, float nearDistance, float farDistance)
        {
            return TitlePresentation(distance, nearDistance, farDistance).Scale;
        }

        /// <summary>Accent bar width (metres) for the measured title/subtitle line width (clamped like NameplateStyle).</summary>
        public static float AccentWidth(float lineWidthMeters)
        {
            return NameplateStyle.AccentWidth(lineWidthMeters);
        }

        /// <summary>Accent bar centre Y (billboard-local metres) directly under <paramref name="lineBottomY"/>.</summary>
        public static float AccentCenterY(float lineBottomY)
        {
            return NameplateStyle.AccentCenterY(lineBottomY, AccentGapMeters, AccentHeightMeters);
        }

        /// <summary>True while the prompt pill may be shown at this distance: 0 &lt;= distance &lt;= promptRange.</summary>
        public static bool PromptInRange(float distance, float promptRange)
        {
            if (float.IsNaN(distance) || float.IsNaN(promptRange)) return false;
            if (float.IsInfinity(distance) || float.IsInfinity(promptRange)) return false;
            if (distance < 0f || promptRange <= 0f) return false;
            return distance <= promptRange;
        }

        /// <summary>Fallback prompt width estimate (metres) when the TextMesh mesh bounds are not readable yet.</summary>
        public static float EstimateTextWidth(int charCount, int fontSize, float characterSize)
        {
            if (charCount <= 0) return 0f;
            return charCount * fontSize * characterSize * EstimatedGlyphAdvanceFactor;
        }

        /// <summary>Pill width = prompt text width + padding on both sides, never below the minimum.</summary>
        public static float PillWidth(float textWidthMeters, float paddingPerSideMeters, float minWidthMeters)
        {
            if (float.IsNaN(textWidthMeters) || float.IsInfinity(textWidthMeters) || textWidthMeters < 0f) textWidthMeters = 0f;
            if (float.IsNaN(paddingPerSideMeters) || paddingPerSideMeters < 0f) paddingPerSideMeters = 0f;
            float w = textWidthMeters + 2f * paddingPerSideMeters;
            return w < minWidthMeters ? minWidthMeters : w;
        }

        /// <summary>Centre Y (billboard-local metres) of a line placed directly below <paramref name="lowerEdgeY"/>.</summary>
        public static float CenterBelow(float lowerEdgeY, float gapMeters, float lineHeightMeters)
        {
            return lowerEdgeY - gapMeters - lineHeightMeters * 0.5f;
        }

        /// <summary>
        /// True while the alt-hint line (IInteractAltHint.AltHintLine, already fitted) is drawn: only together with
        /// the interact pill — its own visibility is gated by the prompt pill being visible and the line being non-empty.
        /// Null / empty / whitespace-only text never shows.
        /// </summary>
        public static bool AltHintVisible(bool promptVisible, string altHintLine)
        {
            if (!promptVisible) return false;
            if (string.IsNullOrEmpty(altHintLine)) return false;
            for (int i = 0; i < altHintLine.Length; i++)
            {
                if (!char.IsWhiteSpace(altHintLine[i])) return true;
            }
            return false;
        }

        /// <summary>
        /// True for a prompt-only label: both the title and the subtitle are empty, so the label is just an
        /// interactable's "[E] ..." pill (doors, crates, boards). Only these get the AAA Wave 5 view-angle fade and
        /// near-range fade; character names, building names and site markers (any title or subtitle) never do.
        /// </summary>
        public static bool IsPromptOnlyLabel(string title, string subtitle)
        {
            return string.IsNullOrEmpty(title) && string.IsNullOrEmpty(subtitle);
        }

        /// <summary>
        /// View-angle fade 0..1 for a prompt-only label (AAA Wave 5): <paramref name="facingDot"/> = dot of the
        /// camera's flattened (XZ) forward and the flattened direction from the viewer to the label anchor
        /// (1 = straight ahead, 0 = at the screen edge, negative = behind). 1 at/above <paramref name="fullAt"/>,
        /// 0 at/below <paramref name="zeroAt"/>, smoothstep (3t^2 - 2t^3) between; degenerate fullAt &lt;= zeroAt
        /// becomes a hard step at fullAt. Non-finite dot -> 1 (no fade: missing camera / zero vectors / NaN);
        /// non-finite thresholds fall back to the PromptViewFade* defaults. Monotonic non-decreasing in the dot.
        /// </summary>
        public static float ViewFade(float facingDot, float fullAt, float zeroAt)
        {
            if (float.IsNaN(fullAt) || float.IsInfinity(fullAt)) fullAt = PromptViewFadeFullDot;
            if (float.IsNaN(zeroAt) || float.IsInfinity(zeroAt)) zeroAt = PromptViewFadeZeroDot;
            if (float.IsNaN(facingDot) || float.IsPositiveInfinity(facingDot)) return 1f;
            if (float.IsNegativeInfinity(facingDot)) return 0f;
            if (fullAt <= zeroAt) return facingDot >= fullAt ? 1f : 0f;
            if (facingDot >= fullAt) return 1f;
            if (facingDot <= zeroAt) return 0f;
            float t = (facingDot - zeroAt) / (fullAt - zeroAt);
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// Near-range fade for a prompt-only label (AAA Wave 5): 1 at/beyond <paramref name="fullDistance"/>,
        /// <paramref name="minAlpha"/> at/inside <paramref name="minDistance"/> (and for negative distances),
        /// smoothstep between. Guards: NaN / +inf distance -> 1 (no fade); non-finite tunables fall back to the
        /// PromptNearFade* defaults; minAlpha is clamped to 0..1; degenerate fullDistance &lt;= minDistance becomes a
        /// hard step at fullDistance. Monotonic non-decreasing in the distance.
        /// </summary>
        public static float NearFade(float distance, float minDistance, float fullDistance, float minAlpha)
        {
            if (float.IsNaN(minAlpha) || float.IsInfinity(minAlpha)) minAlpha = PromptNearFadeMinAlpha;
            minAlpha = Mathf.Clamp01(minAlpha);
            if (float.IsNaN(minDistance) || float.IsInfinity(minDistance)) minDistance = PromptNearFadeMinMeters;
            if (float.IsNaN(fullDistance) || float.IsInfinity(fullDistance)) fullDistance = PromptNearFadeFullMeters;
            if (float.IsNaN(distance) || float.IsPositiveInfinity(distance)) return 1f;
            if (fullDistance <= minDistance) return distance >= fullDistance ? 1f : minAlpha;
            if (distance >= fullDistance) return 1f;
            if (distance <= minDistance) return minAlpha;
            float t = (distance - minDistance) / (fullDistance - minDistance);
            return minAlpha + (1f - minAlpha) * (t * t * (3f - 2f * t));
        }

        // ===================================================================================== builders

        /// <summary>
        /// 48x48 RGBA32 rounded-rect (capsule) pill texture: background colour with a 2 px border ring, anti-aliased
        /// by 1 px on the outside, bilinear, clamped, no mipmaps. Colours and alphas are baked into the pixels, so
        /// the idle and focused looks are two pre-built textures swapped on focus change (no per-frame texture work).
        /// </summary>
        public static Texture2D BuildPillTexture(Color background, Color border)
        {
            int n = PillTextureSize;
            float half = n * 0.5f;
            float radius = PillCornerRadiusPixels;
            if (radius > half) radius = half;
            float inset = half - radius;
            Color[] pixels = new Color[n * n];
            for (int y = 0; y < n; y++)
            {
                float py = y + 0.5f - half;
                float qy = Mathf.Abs(py) - inset;
                for (int x = 0; x < n; x++)
                {
                    float px = x + 0.5f - half;
                    float qx = Mathf.Abs(px) - inset;
                    float ox = qx > 0f ? qx : 0f;
                    float oy = qy > 0f ? qy : 0f;
                    float d = (float)Math.Sqrt(ox * ox + oy * oy) + Mathf.Min(qx > qy ? qx : qy, 0f) - radius;
                    float shape = Mathf.Clamp01(0.5f - d);                       // outside edge coverage
                    float inside = Mathf.Clamp01(0.5f - (d + PillBorderPixels)); // 1 = fill, 0 = border ring
                    float borderMix = 1f - inside;
                    Color c;
                    c.r = background.r + (border.r - background.r) * borderMix;
                    c.g = background.g + (border.g - background.g) * borderMix;
                    c.b = background.b + (border.b - background.b) * borderMix;
                    c.a = (background.a + (border.a - background.a) * borderMix) * shape;
                    pixels[y * n + x] = c;
                }
            }
            Texture2D texture = new Texture2D(n, n, TextureFormat.RGBA32, false);
            texture.name = "WorldLabelPill";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>
        /// Rebuilds the pill quad as a 9-slice mesh: 4x4 vertices, 18 triangles, width x height metres, centred on the
        /// origin in the local XY plane (front normal -Z, toward the viewer). Corner slices map the rounded texture
        /// ends 1:1 (no corner distortion); only the middle row/column stretches.
        /// </summary>
        public static void BuildPillMesh(Mesh mesh, float widthMeters, float heightMeters)
        {
            if (mesh == null) return;
            float h = heightMeters > 0f ? heightMeters : PillHeightMeters;
            float f = PillCornerRadiusPixels / PillTextureSize;    // 0.5
            float radius = f * h;                                  // physical corner radius
            float w = widthMeters;
            if (float.IsNaN(w) || w < 2f * radius) w = 2f * radius;
            float halfW = w * 0.5f;
            float halfH = h * 0.5f;

            float[] xs = { -halfW, -halfW + radius, halfW - radius, halfW };
            float[] ys = { -halfH, -halfH + radius, halfH - radius, halfH };
            float[] us = { 0f, f, 1f - f, 1f };
            float[] vs = { 0f, f, 1f - f, 1f };

            Vector3[] vertices = new Vector3[PillVertexCount];
            Vector2[] uvs = new Vector2[PillVertexCount];
            for (int iy = 0; iy < 4; iy++)
            {
                for (int ix = 0; ix < 4; ix++)
                {
                    int i = iy * 4 + ix;
                    vertices[i] = new Vector3(xs[ix], ys[iy], 0f);
                    uvs[i] = new Vector2(us[ix], vs[iy]);
                }
            }

            int[] triangles = new int[PillTriangleIndexCount];
            int t = 0;
            for (int iy = 0; iy < 3; iy++)
            {
                for (int ix = 0; ix < 3; ix++)
                {
                    int a = iy * 4 + ix;
                    int b = a + 1;
                    int c = a + 4;
                    int d = a + 5;
                    triangles[t++] = a; triangles[t++] = c; triangles[t++] = b;   // normal -Z (faces the viewer)
                    triangles[t++] = b; triangles[t++] = c; triangles[t++] = d;
                }
            }

            mesh.Clear();
            mesh.name = "WorldLabelPill";
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
        }

        /// <summary>
        /// Builds the role accent bar as a 4-vertex, 2-triangle quad, width x height metres, centred on the origin
        /// in the billboard-local XY plane with the same facing (normal -Z, toward the viewer) as the pill.
        /// </summary>
        public static void BuildAccentMesh(Mesh mesh, float widthMeters, float heightMeters)
        {
            if (mesh == null) return;
            float h = heightMeters > 0f ? heightMeters : AccentHeightMeters;
            float w = widthMeters;
            if (float.IsNaN(w) || w < 0f) w = AccentMinWidthMeters;
            float halfW = w * 0.5f;
            float halfH = h * 0.5f;

            Vector3[] vertices =
            {
                new Vector3(-halfW, -halfH, 0f),
                new Vector3(halfW, -halfH, 0f),
                new Vector3(-halfW, halfH, 0f),
                new Vector3(halfW, halfH, 0f),
            };
            Vector2[] uvs =
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
            };
            int[] triangles = { 0, 2, 1, 1, 2, 3 };

            mesh.Clear();
            mesh.name = "WorldLabelAccent";
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
        }

        /// <summary>White 2x2 RGBA32 texture (accent bar base map; tinted by _Color). Destroyed by the widget.</summary>
        public static Texture2D BuildWhiteTexture()
        {
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.name = "WorldLabelAccentWhite";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            Color[] pixels = { Color.white, Color.white, Color.white, Color.white };
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
