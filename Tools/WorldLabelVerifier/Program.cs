// Lux T-061 harness: WorldLabelStyle / WorldTitleTag / WorldLabelWidget / WorldLabelDirector against
// hand-written UnityEngine stubs. Pure logic + component behaviour; nothing here runs in real Unity.
using System;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using Underlord.Core;
using Underlord.Gameplay;
using Underlord.Gameplay.Characters;
using Underlord.Gameplay.Characters.Nameplates;
using Underlord.Gameplay.WorldUI;

internal static class Program
{
    private static int _pass;
    private static int _fail;

    private static void Check(bool ok, string what)
    {
        if (ok) { _pass++; }
        else { _fail++; Console.WriteLine("FAIL: " + what); }
    }

    private static void Near(float got, float want, float eps, string what)
    {
        bool ok = Math.Abs(got - want) <= eps && !float.IsNaN(got);
        if (ok) { _pass++; }
        else { _fail++; Console.WriteLine("FAIL: " + what + " — got " + got.ToString("R") + ", want " + want.ToString("R")); }
    }

    private static void EqStr(string got, string want, string what)
    {
        bool ok = string.Equals(got, want, StringComparison.Ordinal);
        if (ok) { _pass++; }
        else { _fail++; Console.WriteLine("FAIL: " + what + " — got '" + got + "', want '" + want + "'"); }
    }

    private static void EqInt(int got, int want, string what)
    {
        bool ok = got == want;
        if (ok) { _pass++; }
        else { _fail++; Console.WriteLine("FAIL: " + what + " — got " + got + ", want " + want); }
    }

    private static bool ColorClose(Color got, Color want, float eps)
    {
        return Math.Abs(got.r - want.r) <= eps && Math.Abs(got.g - want.g) <= eps && Math.Abs(got.b - want.b) <= eps && Math.Abs(got.a - want.a) <= eps;
    }

    private static void NearColor(Color got, Color want, float eps, string what)
    {
        bool ok = ColorClose(got, want, eps);
        if (ok) { _pass++; }
        else { _fail++; Console.WriteLine("FAIL: " + what + " — got " + got + ", want " + want); }
    }

    private static void NearC(Color got, Color want, float eps, string what)
    {
        bool ok = ColorClose(got, want, eps);
        if (ok) { _pass++; }
        else { _fail++; Console.WriteLine("FAIL: " + what + " — got " + got + ", want " + want); }
    }

    // ------------------------------------------------------------------ environment

    private static void ResetWorld()
    {
        Camera.main = null;
        Shader.FindEnabled = true;
        Shader.Disabled.Clear();
        TextMesh.BuildMeshBounds = true;
        Resources.Handler = null;
        Time.unscaledTime = 0f;
        Time.time = 0f;
        UnityEngine.Object.ResetRegistry();
        Debug.WarningCount = 0;
        Debug.LastWarning = null;
        SetStaticField(typeof(WorldLabelWidget), "s_builtinFont", null);
        SetStaticField(typeof(WorldLabelWidget), "s_warnedNoFont", false);
    }

    private static void SetStaticField(Type t, string name, object value)
    {
        FieldInfo f = t.GetField(name, BindingFlags.Static | BindingFlags.NonPublic);
        f.SetValue(null, value);
    }

    private static T Field<T>(object target, string name)
    {
        FieldInfo f = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        return (T)f.GetValue(target);
    }

    private static void SetField(object target, string name, object value)
    {
        FieldInfo f = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        f.SetValue(target, value);
    }

    /// <summary>Resolves a repo-relative file by walking up from the build output and the working directory.</summary>
    private static string FindRepoFile(string relative)
    {
        string[] roots = { AppContext.BaseDirectory, Environment.CurrentDirectory };
        for (int r = 0; r < roots.Length; r++)
        {
            if (string.IsNullOrEmpty(roots[r])) continue;
            DirectoryInfo d = new DirectoryInfo(roots[r]);
            for (int i = 0; i < 9 && d != null; i++, d = d.Parent)
            {
                string candidate = Path.Combine(d.FullName, relative);
                if (File.Exists(candidate)) return candidate;
            }
        }
        return null;
    }

    private static string ReadRepoText(string relative)
    {
        string path = FindRepoFile(relative);
        return path == null ? null : File.ReadAllText(path);
    }

    private static GameObject Go(string name, Transform parent = null, float x = 0f, float y = 0f, float z = 0f)
    {
        GameObject go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(x, y, z);
        return go;
    }

    private static Transform FindT(Transform t, string path)
    {
        if (t == null) return null;
        string[] parts = path.Split('/');
        Transform cur = t;
        for (int p = 0; p < parts.Length; p++)
        {
            Transform next = null;
            for (int i = 0; i < cur.childCount; i++)
            {
                if (cur.GetChild(i).name == parts[p]) { next = cur.GetChild(i); break; }
            }
            if (next == null) return null;
            cur = next;
        }
        return cur;
    }

    private static TextMesh Tm(WorldLabelWidget w, string part) { return FindT(w.transform, "Billboard/" + part).GetComponent<TextMesh>(); }
    private static Renderer Rn(WorldLabelWidget w, string part) { return FindT(w.transform, "Billboard/" + part).GetComponent<Renderer>(); }

    private static Camera MakeCamera(float x, float y, float z, Transform parent = null)
    {
        GameObject cg = Go("PlayerCamera", parent, x, y, z);
        Camera cam = cg.AddComponent<Camera>();
        Camera.main = cam;
        return cam;
    }

    private static readonly Action<WorldLabelWidget> s_lateUpdate = (Action<WorldLabelWidget>)Delegate.CreateDelegate(
        typeof(Action<WorldLabelWidget>),
        typeof(WorldLabelWidget).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic));

    private static void Tick(WorldLabelWidget w, float dt)
    {
        Time.unscaledTime += dt;
        s_lateUpdate(w); // same call Unity makes each frame, without the reflection overhead of the stub tick
    }

    private static WorldLabelWidget MakeWidget(GameObject root, string title, string subtitle, IInteractable inter, WorldTitleTag tag = null)
    {
        GameObject wg = Go("WorldLabel", root.transform);
        WorldLabelWidget w = wg.AddComponent<WorldLabelWidget>();
        w.Attach(tag, inter, title, subtitle);
        return w;
    }

    private static Vector3 ReadableFace(WorldLabelWidget w)
    {
        Transform bb = FindT(w.transform, "Billboard");
        return bb.rotation * new Vector3(0f, 0f, -1f); // readable face looks along local -Z
    }

    private static void AddHeadAnchor(GameObject parent, float x, float y, float z)
    {
        Go("HeadAnchor", parent.transform, x, y, z);
    }

    // ==================================================================================== tests

    private static void TestStyleConstants()
    {
        ResetWorld();
        Near(WorldLabelStyle.DefaultTitleFarMeters, 9f, 1e-6f, "far 9");
        Near(WorldLabelStyle.DefaultTitleNearMeters, 5f, 1e-6f, "near 5");
        Near(WorldLabelStyle.DefaultPromptRangeMeters, 3.4f, 1e-6f, "prompt range 3.4");
        EqInt(WorldLabelStyle.FontSize, 56, "fontSize 56");
        Near(WorldLabelStyle.TitleCharacterSize, 0.022f, 1e-6f, "title char size 0.022");
        Near(WorldLabelStyle.SubtitleCharacterSize, 0.022f * 0.65f, 1e-6f, "subtitle char size 0.65x");
        Near(WorldLabelStyle.PromptCharacterSize, 0.022f * 0.80f, 1e-6f, "prompt char size 0.80x");
        Near(WorldLabelStyle.TitleCenterAboveAnchorMeters, 0.20f, 1e-6f, "title 0.20 above anchor");
        Near(WorldLabelStyle.PillLocalScaleFocused, 1.06f, 1e-6f, "focus scale 1.06");
        NearC(WorldLabelStyle.TitleColor, new Color(0xF1 / 255f, 0xEC / 255f, 0xE0 / 255f, 1f), 1e-4f, "title cream F1ECE0");
        NearC(WorldLabelStyle.SubtitleColor, new Color(0xBE / 255f, 0xC8 / 255f, 0xD8 / 255f, 1f), 1e-4f, "subtitle BEC8D8");
        NearC(WorldLabelStyle.OutlineColor, new Color(0x0F / 255f, 0x10 / 255f, 0x16 / 255f, 1f), 1e-4f, "outline 0F1016");
        NearC(WorldLabelStyle.PromptFocusedColor, new Color(0xF2 / 255f, 0xB8 / 255f, 0x4B / 255f, 1f), 1e-4f, "focused amber F2B84B");
        NearC(WorldLabelStyle.PillIdleBackground, new Color(0x0A / 255f, 0x0B / 255f, 0x10 / 255f, 0.86f), 1e-4f, "idle bg 0A0B10@0.86");
        NearC(WorldLabelStyle.PillIdleBorder, new Color(0x46 / 255f, 0x50 / 255f, 0x6A / 255f, 1f), 1e-4f, "idle border 46506A");
        NearC(WorldLabelStyle.PillFocusedBackground, new Color(0x1A / 255f, 0x14 / 255f, 0x08 / 255f, 0.92f), 1e-4f, "focused bg 1A1408@0.92");
        NearC(WorldLabelStyle.PillFocusedBorder, new Color(0xF2 / 255f, 0xB8 / 255f, 0x4B / 255f, 1f), 1e-4f, "focused border F2B84B");
        Check(WorldLabelStyle.PillRenderQueue < 3000, "pill render queue below transparent 3000");
        Check(WorldLabelStyle.PillSortingOrder < WorldLabelStyle.PromptSortingOrder, "pill sorting order below prompt");
        Check(WorldLabelStyle.PromptOutlineSortingOrder < WorldLabelStyle.PromptSortingOrder, "prompt outline below prompt");
        Check(WorldLabelStyle.TitleOutlineSortingOrder < WorldLabelStyle.TitleSortingOrder, "title outline below title");
        // alt-hint line (second small line under the pill)
        Near(WorldLabelStyle.AltHintScale, 0.55f, 1e-6f, "alt hint scale 0.55x title");
        Near(WorldLabelStyle.AltHintCharacterSize, 0.022f * 0.55f, 1e-6f, "alt hint char size 0.55x title");
        Near(WorldLabelStyle.AltHintLineHeightMeters, 0.17f * 0.55f, 1e-6f, "alt hint fallback line height 0.55x");
        Near(WorldLabelStyle.AltHintGapMeters, 0.045f, 1e-6f, "alt hint gap 0.045 under the pill");
        NearC(WorldLabelStyle.AltHintIdleColor, new Color(0xBE / 255f, 0xC8 / 255f, 0xD8 / 255f, 1f), 1e-4f, "alt hint idle muted BEC8D8");
        NearC(WorldLabelStyle.AltHintFocusedColor, new Color(0xF2 / 255f, 0xB8 / 255f, 0x4B / 255f, 1f), 1e-4f, "alt hint focused amber F2B84B");
        Check(WorldLabelStyle.AltHintOutlineSortingOrder < WorldLabelStyle.AltHintSortingOrder, "alt hint outline below alt hint");
        int[] orders = { WorldLabelStyle.PillSortingOrder, WorldLabelStyle.PromptOutlineSortingOrder, WorldLabelStyle.PromptSortingOrder,
            WorldLabelStyle.SubtitleOutlineSortingOrder, WorldLabelStyle.SubtitleSortingOrder, WorldLabelStyle.TitleOutlineSortingOrder,
            WorldLabelStyle.TitleSortingOrder, WorldLabelStyle.AltHintOutlineSortingOrder, WorldLabelStyle.AltHintSortingOrder };
        bool distinctOrders = true;
        for (int i = 0; i < orders.Length; i++) for (int j = i + 1; j < orders.Length; j++) if (orders[i] == orders[j]) distinctOrders = false;
        Check(distinctOrders, "9 distinct sorting orders (pill, prompt, subtitle, title, alt hint)");
    }

    private static void TestPureHelpers()
    {
        ResetWorld();
        // TitleAlpha mirrors NameplateVisibility.Opacity01: 1 inside 5 m, linear 5 -> 9 m, 0 at 9 m
        Near(WorldLabelStyle.TitleAlpha(0f, 5f, 9f), 1f, 1e-6f, "alpha 0 m");
        Near(WorldLabelStyle.TitleAlpha(5f, 5f, 9f), 1f, 1e-6f, "alpha 5 m (inclusive)");
        Near(WorldLabelStyle.TitleAlpha(6f, 5f, 9f), 0.75f, 1e-6f, "alpha 6 m");
        Near(WorldLabelStyle.TitleAlpha(7f, 5f, 9f), 0.5f, 1e-6f, "alpha 7 m");
        Near(WorldLabelStyle.TitleAlpha(8f, 5f, 9f), 0.25f, 1e-6f, "alpha 8 m");
        Near(WorldLabelStyle.TitleAlpha(9f, 5f, 9f), 0f, 1e-6f, "alpha 9 m = hidden");
        Near(WorldLabelStyle.TitleAlpha(12f, 5f, 9f), 0f, 1e-6f, "alpha 12 m");
        Near(WorldLabelStyle.TitleAlpha(float.NaN, 5f, 9f), 0f, 1e-6f, "alpha NaN");
        Near(WorldLabelStyle.TitleAlpha(float.PositiveInfinity, 5f, 9f), 0f, 1e-6f, "alpha +inf");
        Near(WorldLabelStyle.TitleAlpha(-1f, 5f, 9f), 0f, 1e-6f, "alpha negative");
        Near(WorldLabelStyle.TitleAlpha(1f, 9f, 9f), 1f, 1e-6f, "near == far inside = 1");
        Near(WorldLabelStyle.TitleAlpha(9f, 9f, 9f), 0f, 1e-6f, "near == far at far = 0");
        Near(WorldLabelStyle.TitleAlpha(1f, 5f, 0f), 0f, 1e-6f, "far 0 = hidden");
        Near(WorldLabelStyle.TitleAlpha(1f, 5f, float.NaN), 0f, 1e-6f, "far NaN = hidden");

        // PromptInRange
        Check(WorldLabelStyle.PromptInRange(0f, 3.4f), "prompt 0 m");
        Check(WorldLabelStyle.PromptInRange(3.4f, 3.4f), "prompt at range inclusive");
        Check(!WorldLabelStyle.PromptInRange(3.41f, 3.4f), "prompt beyond range");
        Check(!WorldLabelStyle.PromptInRange(-0.1f, 3.4f), "prompt negative distance");
        Check(!WorldLabelStyle.PromptInRange(1f, 0f), "prompt range 0");
        Check(!WorldLabelStyle.PromptInRange(1f, -2f), "prompt range negative");
        Check(!WorldLabelStyle.PromptInRange(float.NaN, 3.4f), "prompt NaN distance");
        Check(!WorldLabelStyle.PromptInRange(1f, float.NaN), "prompt NaN range");
        Check(!WorldLabelStyle.PromptInRange(float.PositiveInfinity, 3.4f), "prompt +inf distance");
        Check(!WorldLabelStyle.PromptInRange(1f, float.PositiveInfinity), "prompt +inf range");
        // AltHintVisible: only together with the prompt pill and non-empty text
        Check(WorldLabelStyle.AltHintVisible(true, "[E] Cooperate"), "alt visible: pill on + text");
        Check(!WorldLabelStyle.AltHintVisible(false, "[E] Cooperate"), "alt hidden: pill off");
        Check(!WorldLabelStyle.AltHintVisible(true, ""), "alt hidden: empty text");
        Check(!WorldLabelStyle.AltHintVisible(true, null), "alt hidden: null text");
        Check(!WorldLabelStyle.AltHintVisible(true, "   "), "alt hidden: whitespace text");
        Check(WorldLabelStyle.AltHintVisible(true, " x "), "alt visible: single glyph");

        // EstimateTextWidth / PillWidth / CenterBelow
        Near(WorldLabelStyle.EstimateTextWidth(0, 56, 0.022f), 0f, 1e-9f, "estimate 0 chars");
        Near(WorldLabelStyle.EstimateTextWidth(-3, 56, 0.022f), 0f, 1e-9f, "estimate negative chars");
        Near(WorldLabelStyle.EstimateTextWidth(10, 56, 0.022f), 10 * 56 * 0.022f * 0.05f, 1e-6f, "estimate 10 chars");
        Near(WorldLabelStyle.PillWidth(1.0f, 0.16f, 0.30f), 1.32f, 1e-6f, "pill width text + padding");
        Near(WorldLabelStyle.PillWidth(0.0f, 0.16f, 0.30f), 0.32f, 1e-6f, "pill width min (padding wins)");
        Near(WorldLabelStyle.PillWidth(float.NaN, 0.16f, 0.30f), 0.32f, 1e-6f, "pill width NaN text");
        Near(WorldLabelStyle.PillWidth(-5f, 0.16f, 0.30f), 0.32f, 1e-6f, "pill width negative text");
        Near(WorldLabelStyle.PillWidth(0f, 0.01f, 0.30f), 0.30f, 1e-6f, "pill width clamped to min");
        Near(WorldLabelStyle.CenterBelow(0.1f, 0.07f, 0.22f), 0.1f - 0.07f - 0.11f, 1e-6f, "center below");
    }

    private static void TestPillTextureAndMesh()
    {
        ResetWorld();
        Texture2D idle = WorldLabelStyle.BuildPillTexture(WorldLabelStyle.PillIdleBackground, WorldLabelStyle.PillIdleBorder);
        EqInt(idle.width, 48, "pill tex width 48");
        EqInt(idle.height, 48, "pill tex height 48");
        Check(idle.format == TextureFormat.RGBA32, "pill tex RGBA32");
        Check(idle.wrapMode == TextureWrapMode.Clamp, "pill tex clamp");
        Check(idle.filterMode == FilterMode.Bilinear, "pill tex bilinear");
        Check(!idle.mipChain, "pill tex no mipmaps");
        Check(idle.applied && idle.noLongerReadable, "pill tex applied (not readable)");
        // centre = background colour at 0.86 alpha
        NearColor(idle.GetPixel(24, 24), new Color(0x0A / 255f, 0x0B / 255f, 0x10 / 255f, 0.86f), 0.01f, "idle centre = bg @0.86");
        NearColor(idle.GetPixel(23, 23), new Color(0x0A / 255f, 0x0B / 255f, 0x10 / 255f, 0.86f), 0.01f, "idle centre (23,23) = bg");
        // corners outside the capsule -> alpha 0
        Near(idle.GetPixel(0, 0).a, 0f, 1e-6f, "idle corner alpha 0");
        Near(idle.GetPixel(47, 47).a, 0f, 1e-6f, "idle corner (47,47) alpha 0");
        Near(idle.GetPixel(0, 24).a, 1f, 0.02f, "idle leftmost mid pixel fully covered (capsule edge)");
        NearColor(idle.GetPixel(0, 24), new Color(0x46 / 255f, 0x50 / 255f, 0x6A / 255f, 1f), 0.03f, "idle leftmost mid pixel is border colour");
        Near(idle.GetPixel(0, 10).a, 0f, 1e-6f, "idle pixel (0,10) outside the capsule -> alpha 0");
        // border ring: 1.5 px inside the left edge -> slate border, alpha 1
        Color borderPx = idle.GetPixel(1, 24);
        Near(borderPx.r, 0x46 / 255f, 0.01f, "idle border px r");
        Near(borderPx.g, 0x50 / 255f, 0.01f, "idle border px g");
        Near(borderPx.b, 0x6A / 255f, 0.01f, "idle border px b");
        Near(borderPx.a, 1f, 0.01f, "idle border px alpha 1");
        // 4.5 px inside -> fill
        NearColor(idle.GetPixel(4, 24), new Color(0x0A / 255f, 0x0B / 255f, 0x10 / 255f, 0.86f), 0.01f, "idle 4.5px inside = fill");
        // top edge at x=24, y=47 -> 0.5 px inside the circle edge -> partial coverage, border colour
        Color edge = idle.GetPixel(24, 47);
        Check(edge.a > 0.0f && edge.a < 1.0f, "idle edge pixel anti-aliased");
        Near(edge.r, 0x46 / 255f, 0.05f, "idle edge is border colour");

        Texture2D focus = WorldLabelStyle.BuildPillTexture(WorldLabelStyle.PillFocusedBackground, WorldLabelStyle.PillFocusedBorder);
        NearColor(focus.GetPixel(24, 24), new Color(0x1A / 255f, 0x14 / 255f, 0x08 / 255f, 0.92f), 0.01f, "focused centre = bg @0.92");
        Color fb = focus.GetPixel(1, 24);
        Near(fb.r, 0xF2 / 255f, 0.01f, "focused border r F2");
        Near(fb.g, 0xB8 / 255f, 0.01f, "focused border g B8");
        Near(fb.b, 0x4B / 255f, 0.01f, "focused border b 4B");

        // 9-slice mesh
        Mesh m = new Mesh();
        WorldLabelStyle.BuildPillMesh(m, 2.0f, 0.22f);
        EqInt(m.vertices.Length, 16, "pill mesh 16 verts");
        EqInt(m.uv.Length, 16, "pill mesh 16 uvs");
        EqInt(m.triangles.Length, 54, "pill mesh 54 indices");
        Near(m.bounds.size.x, 2.0f, 1e-4f, "pill mesh bounds x = width");
        Near(m.bounds.size.y, 0.22f, 1e-4f, "pill mesh bounds y = height");
        Near(m.bounds.size.z, 0f, 1e-6f, "pill mesh flat (z=0)");
        Check(m.uv[0] == new Vector2(0f, 0f), "pill uv[0] = (0,0)");
        Check(m.uv[15] == new Vector2(1f, 1f), "pill uv[15] = (1,1)");
        Check(m.uv[1] == new Vector2(0.5f, 0f), "pill uv[1] = (0.5,0) corner slice half");
        Check(m.uv[4] == new Vector2(0f, 0.5f), "pill uv[4] = (0,0.5)");
        float radius = 0.5f * 0.22f;
        Near(m.vertices[1].x, -1.0f + radius, 1e-5f, "pill vertex x1 = -w/2 + r");
        Near(m.vertices[2].x, 1.0f - radius, 1e-5f, "pill vertex x2 = w/2 - r");
        Near(m.vertices[0].x, -1.0f, 1e-5f, "pill vertex x0 = -w/2");
        Near(m.vertices[3].x, 1.0f, 1e-5f, "pill vertex x3 = w/2");
        bool inRange = true;
        for (int i = 0; i < m.triangles.Length; i++) if (m.triangles[i] < 0 || m.triangles[i] >= 16) inRange = false;
        Check(inRange, "pill triangle indices in range");
        // winding: first triangle normal must point toward the viewer (local -Z)
        Vector3 a = m.vertices[m.triangles[0]], b = m.vertices[m.triangles[1]], c = m.vertices[m.triangles[2]];
        Vector3 n = Vector3.Dot(Vector3.right, Vector3.zero) == 0f ? Cross(b - a, c - a) : Vector3.zero;
        Check(n.z < 0f, "pill first triangle normal -Z (faces viewer)");

        // width below 2 * radius clamps to the capsule minimum (no inverted slices)
        Mesh m2 = new Mesh();
        WorldLabelStyle.BuildPillMesh(m2, 0.05f, 0.22f);
        Near(m2.bounds.size.x, 2f * radius, 1e-5f, "pill mesh clamps width to 2r");
        WorldLabelStyle.BuildPillMesh(m2, float.NaN, 0.22f);
        Near(m2.bounds.size.x, 2f * radius, 1e-5f, "pill mesh NaN width clamps to 2r");
        WorldLabelStyle.BuildPillMesh(null, 1f, 0.22f); // null-safe
        Check(true, "BuildPillMesh(null) is a no-op");
    }

    private static Vector3 Cross(Vector3 a, Vector3 b)
    {
        return new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
    }

    private static void TestTagApi()
    {
        ResetWorld();
        GameObject go = Go("Tagged");
        WorldTitleTag tag = go.AddComponent<WorldTitleTag>();
        EqStr(tag.Title, "", "tag default title empty (never null)");
        EqStr(tag.Subtitle, "", "tag default subtitle empty (never null)");
        Near(tag.HeightOffset, 0f, 1e-6f, "tag default heightOffset 0");
        Near(tag.PromptRange, 3.4f, 1e-6f, "tag default promptRange 3.4");
        Check(tag.ShowPrompt, "tag default showPrompt true");
        tag.Title = null; tag.Subtitle = null;
        Check(tag.Title != null && tag.Subtitle != null, "tag setters null-safe");
        tag.Title = "Darlene"; tag.Subtitle = "Back Room"; tag.HeightOffset = 0.4f; tag.PromptRange = 2.5f; tag.ShowPrompt = false;
        EqStr(tag.Title, "Darlene", "tag Title setter");
        EqStr(tag.Subtitle, "Back Room", "tag Subtitle setter");
        Near(tag.HeightOffset, 0.4f, 1e-6f, "tag HeightOffset setter");
        Near(tag.PromptRange, 2.5f, 1e-6f, "tag PromptRange setter");
        Check(!tag.ShowPrompt, "tag ShowPrompt setter");
        tag.Configure("Randy", "Owner, The Rusty Spur");
        EqStr(tag.Title, "Randy", "Configure title");
        EqStr(tag.Subtitle, "Owner, The Rusty Spur", "Configure subtitle");
        Near(tag.HeightOffset, 0f, 1e-6f, "Configure heightOffset default");
        Near(tag.PromptRange, 3.4f, 1e-6f, "Configure promptRange default");
        Check(tag.ShowPrompt, "Configure showPrompt default");
    }

    private static void TestAttachAndStructure()
    {
        ResetWorld();
        MakeCamera(0f, 1.6f, -3f);
        GameObject root = Go("Darlene", null, 0f, 0f, 0f);
        TestInteractable inter = root.AddComponent<TestInteractable>();
        inter.PromptText = "Talk to Darlene";
        WorldTitleTag tag = root.AddComponent<WorldTitleTag>();
        tag.Configure("Darlene", "Back Room");
        WorldLabelWidget w = MakeWidget(root, " Darlene ", " Back Room ", inter, tag);

        EqStr(w.Title, "Darlene", "attach: title trimmed");
        EqStr(w.Subtitle, "Back Room", "attach: subtitle trimmed");
        Check(ReferenceEquals(w.BoundInteractable, inter), "attach: BoundInteractable");
        Check(ReferenceEquals(w.Tag, tag), "attach: Tag");
        Check(ReferenceEquals(w.LabelRoot, root.transform), "attach: LabelRoot = parent");
        Check(w.IsVisible && w.TitleVisible, "attach: visible at 3 m");
        Check(w.IsPromptVisible, "attach: prompt visible at 3 m");
        Check(w.HasPrompt, "attach: HasPrompt");
        EqStr(w.PromptLine, "[E] Talk to Darlene", "attach: PromptLine");
        Check(!w.IsFocused, "attach: not focused");

        // hierarchy: WorldLabel -> Billboard -> Pill, Title, TitleOutline, Subtitle, SubtitleOutline, Prompt, PromptOutline, AltHint, AltHintOutline (+ Accent lazily for role-accented labels; Darlene = Ally)
        Transform bb = FindT(w.transform, "Billboard");
        Check(bb != null, "hierarchy: Billboard child");
        EqInt(bb.childCount, 10, "hierarchy: 9 base children + Accent under Billboard");
        string[] expected = { "Pill", "Title", "TitleOutline", "Subtitle", "SubtitleOutline", "Prompt", "PromptOutline", "AltHint", "AltHintOutline", "Accent" };
        for (int i = 0; i < expected.Length; i++) EqStr(bb.GetChild(i).name, expected[i], "hierarchy child " + i);

        TextMesh title = Tm(w, "Title");
        TextMesh titleOutline = Tm(w, "TitleOutline");
        TextMesh sub = Tm(w, "Subtitle");
        TextMesh subOutline = Tm(w, "SubtitleOutline");
        TextMesh prompt = Tm(w, "Prompt");
        TextMesh promptOutline = Tm(w, "PromptOutline");
        EqStr(title.text, "Darlene", "Title text");
        EqStr(titleOutline.text, "Darlene", "TitleOutline text");
        EqStr(sub.text, "Back Room", "Subtitle text");
        EqStr(subOutline.text, "Back Room", "SubtitleOutline text");
        EqStr(prompt.text, "[E] Talk to Darlene", "Prompt text");
        EqStr(promptOutline.text, "[E] Talk to Darlene", "PromptOutline text");
        TextMesh altHint = Tm(w, "AltHint");
        TextMesh altHintOutline = Tm(w, "AltHintOutline");
        EqStr(altHint.text, "", "AltHint text empty for a plain interactable");
        EqStr(altHintOutline.text, "", "AltHintOutline text empty for a plain interactable");
        Check(!altHint.GetComponent<Renderer>().enabled && !altHintOutline.GetComponent<Renderer>().enabled, "AltHint renderers off by default");
        Check(!w.IsAltHintVisible && !w.HasAltHint && w.AltHintLine == "", "no alt hint flags on a plain interactable");

        Check(title.font != null && title.font.name == "LegacyRuntime.ttf", "title font LegacyRuntime.ttf");
        EqInt(title.fontSize, 56, "title fontSize 56");
        Near(title.characterSize, 0.022f, 1e-6f, "title characterSize 0.022");
        Check(title.fontStyle == FontStyle.Bold, "title bold");
        Check(title.anchor == TextAnchor.MiddleCenter && title.alignment == TextAlignment.Center, "title centred");
        Check(!title.richText, "title richText off");
        Near(sub.characterSize, 0.022f * 0.65f, 1e-6f, "subtitle characterSize 0.65x");
        Near(prompt.characterSize, 0.022f * 0.80f, 1e-6f, "prompt characterSize 0.80x");
        Check(sub.fontStyle == FontStyle.Bold && prompt.fontStyle == FontStyle.Bold, "subtitle/prompt bold");

        EqInt(title.GetComponent<Renderer>().sortingOrder, WorldLabelStyle.TitleSortingOrder, "title sortingOrder");
        EqInt(titleOutline.GetComponent<Renderer>().sortingOrder, WorldLabelStyle.TitleOutlineSortingOrder, "title outline sortingOrder");
        EqInt(sub.GetComponent<Renderer>().sortingOrder, WorldLabelStyle.SubtitleSortingOrder, "subtitle sortingOrder");
        EqInt(prompt.GetComponent<Renderer>().sortingOrder, WorldLabelStyle.PromptSortingOrder, "prompt sortingOrder");
        Renderer pillR = Rn(w, "Pill");
        EqInt(pillR.sortingOrder, WorldLabelStyle.PillSortingOrder, "pill sortingOrder");
        Check(pillR.sortingOrder < prompt.GetComponent<Renderer>().sortingOrder, "pill order below prompt order");

        NearC(title.color, WorldLabelStyle.TitleColor, 1e-4f, "title colour cream");
        NearC(titleOutline.color, WorldLabelStyle.OutlineColor, 1e-4f, "title outline dark");
        NearC(sub.color, WorldLabelStyle.SubtitleColor, 1e-4f, "subtitle colour muted");
        NearC(prompt.color, WorldLabelStyle.PromptIdleColor, 1e-4f, "prompt colour cream idle");
        Check(title.GetComponent<Renderer>().enabled && titleOutline.GetComponent<Renderer>().enabled, "title renderers on");
        Check(sub.GetComponent<Renderer>().enabled && prompt.GetComponent<Renderer>().enabled, "subtitle+prompt renderers on");
        Check(pillR.enabled, "pill renderer on");

        // layout: title centre 0.20 above anchor, subtitle under it, pill under the text
        Transform titleT = title.transform, subT = sub.transform, promptT = prompt.transform, pillT = pillR.transform;
        Near(titleT.localPosition.y, 0.20f, 1e-5f, "title local y = 0.20");
        Near(titleT.localPosition.x, 0f, 1e-6f, "title local x = 0");
        Near(titleOutline.transform.localPosition.x, WorldLabelStyle.OutlineOffsetMeters, 1e-6f, "outline x offset");
        Near(titleOutline.transform.localPosition.y, 0.20f - WorldLabelStyle.OutlineOffsetMeters, 1e-6f, "outline y offset");
        Near(titleOutline.transform.localPosition.z, WorldLabelStyle.OutlineDepthMeters, 1e-6f, "outline z offset");
        // stub mesh height = 0.022*56*0.13 = 0.16016
        float titleH = 0.022f * 56f * 0.13f;
        float subH = 0.022f * 0.65f * 56f * 0.13f;
        float expectSubY = 0.20f - titleH * 0.5f - WorldLabelStyle.SubtitleGapMeters - subH * 0.5f;
        Near(subT.localPosition.y, expectSubY, 1e-4f, "subtitle directly under title");
        float expectPillY = 0.20f - titleH * 0.5f - WorldLabelStyle.SubtitleGapMeters - subH - WorldLabelStyle.PillGapMeters - WorldLabelStyle.PillHeightMeters * 0.5f;
        Near(pillT.localPosition.y, expectPillY, 1e-4f, "pill under subtitle");
        Near(pillT.localPosition.z, WorldLabelStyle.PillDepthOffsetMeters, 1e-6f, "pill behind prompt text (+z)");
        Near(promptT.localPosition.y, expectPillY, 1e-4f, "prompt centred on pill");
        Near(promptT.localPosition.z, 0f, 1e-6f, "prompt at z 0");
        Check(pillT.localScale == Vector3.one, "pill idle scale 1");

        // pill width = measured prompt text width + 2 * padding
        float promptTextW = 19 * 0.022f * 0.80f * 56f * 0.06f; // stub mesh: chars * charSize * fontSize * 0.06
        Near(w.PillWidthMeters, promptTextW + 2f * WorldLabelStyle.PillPaddingHorizontalMeters, 1e-4f, "pill width adapts to measured prompt width");
        Mesh pillMesh = Field<Mesh>(w, "_pillMesh");
        Near(pillMesh.bounds.size.x, w.PillWidthMeters, 1e-4f, "pill mesh width matches PillWidthMeters");

        // billboard at the anchor (root + heightOffset 0), facing the viewer
        Transform bbT = bb;
        Check(bbT.position == new Vector3(0f, 0f, 0f), "billboard at anchor (root + 0)");
        Vector3 face = ReadableFace(w);
        Vector3 toViewer = new Vector3(0f, 1.6f, -3f);
        Near(Vector3.Dot(face, toViewer.normalized), Mathf.Cos((float)((Math.Atan2(1.6f, 3f) * 180.0 / Math.PI - 25.0) * Math.PI / 180.0)), 1e-3f, "readable face looks at viewer (pitch clamped to 25 deg at 3 m)");
        Near(w.DistanceToViewer, toViewer.magnitude, 1e-4f, "DistanceToViewer = |anchor - viewer|");
        Near(w.Opacity, 1f, 1e-6f, "Opacity 1 inside 5 m");
        Near(bbT.localScale.x, 1f, 1e-6f, "billboard world scale 1");
    }

    private static void TestMaterial()
    {
        ResetWorld();
        MakeCamera(0f, 1.6f, -3f);
        GameObject root = Go("Still_Interactable");
        TestInteractable inter = root.AddComponent<TestInteractable>();
        inter.PromptText = "LOAD BASE";
        WorldLabelWidget w = MakeWidget(root, "Alley Still", "Load base · pour · shake · collect", inter);

        Material m = Field<Material>(w, "_pillMaterial");
        Check(m != null, "pill material created");
        Check(m.shader != null && m.shader.name == "Universal Render Pipeline/Unlit", "pill material uses URP Unlit");
        Near(m.floats["_Surface"], 1f, 1e-6f, "URP _Surface = 1 (transparent)");
        Near(m.floats["_Blend"], 0f, 1e-6f, "URP _Blend = 0 (alpha)");
        Near(m.floats["_SrcBlend"], (float)BlendMode.SrcAlpha, 1e-6f, "_SrcBlend SrcAlpha");
        Near(m.floats["_DstBlend"], (float)BlendMode.OneMinusSrcAlpha, 1e-6f, "_DstBlend OneMinusSrcAlpha");
        Near(m.floats["_ZWrite"], 0f, 1e-6f, "_ZWrite 0");
        Near(m.floats["_Cull"], (float)CullMode.Off, 1e-6f, "_Cull Off");
        Check(m.keywords.Contains("_SURFACE_TYPE_TRANSPARENT"), "keyword _SURFACE_TYPE_TRANSPARENT");
        Check(!m.keywords.Contains("_ALPHATEST_ON"), "keyword _ALPHATEST_ON off");
        EqInt(m.renderQueue, WorldLabelStyle.PillRenderQueue, "pill renderQueue 2960");
        Check(m.textures.ContainsKey("_BaseMap"), "_BaseMap set");
        Check(ReferenceEquals(m.textures["_BaseMap"], Field<Texture2D>(w, "_pillTexIdle")), "_BaseMap = idle texture initially");
        NearC(m.colors["_BaseColor"], new Color(1f, 1f, 1f, 1f), 1e-5f, "_BaseColor white @ alpha 1");
        MeshRenderer pillR = (MeshRenderer)Rn(w, "Pill");
        Check(ReferenceEquals(pillR.sharedMaterial, m), "pill renderer uses the created material (sharedMaterial, no .material copy)");
        Check(pillR.shadowCastingMode == ShadowCastingMode.Off && !pillR.receiveShadows, "pill casts no shadows");
        EqStr(w.PromptLine, "[E] LOAD BASE", "prompt line for LOAD BASE");

        // fallbacks: without URP Unlit -> Unlit/Transparent; without any shader -> no material, pill quad off, prompt text still shown
        ResetWorld();
        Shader.Disabled.Add("Universal Render Pipeline/Unlit");
        MakeCamera(0f, 1.6f, -3f);
        root = Go("Bed");
        inter = root.AddComponent<TestInteractable>();
        inter.PromptText = "Sleep until 07:00 — save";
        w = MakeWidget(root, "Motel Bed", "", inter);
        m = Field<Material>(w, "_pillMaterial");
        Check(m != null && m.shader.name == "Unlit/Transparent", "fallback shader Unlit/Transparent");
        Check(m.textures.ContainsKey("_MainTex"), "fallback sets _MainTex");
        EqInt(m.renderQueue, WorldLabelStyle.PillRenderQueue, "fallback renderQueue kept");
        Check(w.IsPromptVisible && Rn(w, "Pill").enabled, "fallback: pill visible");

        ResetWorld();
        Shader.FindEnabled = false;
        MakeCamera(0f, 1.6f, -3f);
        root = Go("Bed");
        inter = root.AddComponent<TestInteractable>();
        inter.PromptText = "Sleep";
        w = MakeWidget(root, "Motel Bed", "", inter);
        Check(Field<Material>(w, "_pillMaterial") == null, "no shader -> no material (null)");
        Check(!Rn(w, "Pill").enabled, "no shader -> pill quad renderer off");
        Check(w.IsPromptVisible && Rn(w, "Prompt").enabled && Rn(w, "PromptOutline").enabled, "no shader -> prompt text still drawn with outline");
        NearC(Tm(w, "Prompt").color, WorldLabelStyle.PromptIdleColor, 1e-4f, "no shader -> prompt colour written");
    }

    private static void TestDistanceGating()
    {
        ResetWorld();
        Camera cam = MakeCamera(0f, 0f, 0f);
        GameObject root = Go("Darlene", null, 0f, 0f, 0f);
        TestInteractable inter = root.AddComponent<TestInteractable>();
        inter.PromptText = "Talk to Darlene";
        WorldTitleTag tag = root.AddComponent<WorldTitleTag>();
        tag.Configure("Darlene", "Back Room");
        WorldLabelWidget w = MakeWidget(root, "Darlene", "Back Room", inter, tag);

        // 8 m: title faded (alpha 0.25), still visible; prompt hidden
        cam.transform.position = new Vector3(8f, 0f, 0f);
        w.RefreshNow();
        Check(w.TitleVisible && w.IsVisible, "8 m: title visible");
        Check(!w.IsPromptVisible, "8 m: prompt hidden");
        Check(w.HasPrompt, "8 m: HasPrompt still true (prompt text polled)");
        EqStr(w.PromptLine, "[E] Talk to Darlene", "8 m: PromptLine cached");
        Check(!Rn(w, "Prompt").enabled && !Rn(w, "Pill").enabled && !Rn(w, "PromptOutline").enabled, "8 m: prompt+pill renderers off");
        // AAA Wave 3: eased title curve — smoothstep(p) instead of linear (p = 0.25 at 8 m -> 0.15625)
        Near(w.Opacity, 0.15625f, 1e-4f, "8 m: eased opacity 0.15625");
        Near(Tm(w, "Title").color.a, 0.15625f, 1e-4f, "8 m: title colour alpha 0.15625");
        Near(Tm(w, "TitleOutline").color.a, 0.15625f, 1e-4f, "8 m: title outline alpha 0.15625");
        Near(Tm(w, "Subtitle").color.a, 0.15625f, 1e-4f, "8 m: subtitle alpha 0.15625");
        Near(Tm(w, "SubtitleOutline").color.a, 0.15625f, 1e-4f, "8 m: subtitle outline alpha 0.15625");
        Near(w.DistanceToViewer, 8f, 1e-4f, "8 m: DistanceToViewer");
        Near(w.PillWidthMeters, 0f, 1e-6f, "8 m: PillWidthMeters 0 while hidden");

        // 7 m: alpha 0.5
        cam.transform.position = new Vector3(7f, 0f, 0f);
        w.RefreshNow();
        Near(w.Opacity, 0.5f, 1e-4f, "7 m: opacity 0.5");
        Near(Tm(w, "Title").color.a, 0.5f, 1e-4f, "7 m: title colour alpha 0.5");

        // 5 m: alpha 1, prompt hidden (5 > 3.4)
        cam.transform.position = new Vector3(5f, 0f, 0f);
        w.RefreshNow();
        Near(w.Opacity, 1f, 1e-6f, "5 m: opacity 1");
        Check(!w.IsPromptVisible, "5 m: prompt hidden");

        // 3.4 m boundary: prompt visible
        cam.transform.position = new Vector3(3.4f, 0f, 0f);
        w.RefreshNow();
        Check(w.IsPromptVisible, "3.4 m: prompt visible (inclusive range)");

        // 3.41 m: prompt hidden
        cam.transform.position = new Vector3(3.41f, 0f, 0f);
        w.RefreshNow();
        Check(!w.IsPromptVisible, "3.41 m: prompt hidden");

        // 3 m: both visible, alpha 1
        cam.transform.position = new Vector3(3f, 0f, 0f);
        w.RefreshNow();
        Check(w.TitleVisible && w.IsPromptVisible && w.IsVisible, "3 m: title + prompt visible");
        Near(Tm(w, "Title").color.a, 1f, 1e-5f, "3 m: title alpha 1");
        Near(Tm(w, "Prompt").color.a, 1f, 1e-5f, "3 m: prompt alpha 1");
        Check(Rn(w, "Prompt").enabled && Rn(w, "Pill").enabled && Rn(w, "PromptOutline").enabled, "3 m: prompt+pill renderers on");
        Near(w.PillWidthMeters, w.PillWidthMeters, 1e-6f, "3 m: PillWidthMeters exposed");
        Check(w.PillWidthMeters > 0.3f, "3 m: PillWidthMeters > min");

        // 9 m boundary: hidden
        cam.transform.position = new Vector3(9f, 0f, 0f);
        w.RefreshNow();
        Check(!w.TitleVisible && !w.IsVisible && !w.IsPromptVisible, "9 m: everything hidden");
        Near(w.Opacity, 0f, 1e-6f, "9 m: opacity 0");
        Check(!Rn(w, "Title").enabled && !Rn(w, "TitleOutline").enabled && !Rn(w, "Subtitle").enabled && !Rn(w, "SubtitleOutline").enabled
              && !Rn(w, "Prompt").enabled && !Rn(w, "Pill").enabled, "9 m: all renderers off");

        // 10 m: hidden
        cam.transform.position = new Vector3(10f, 0f, 0f);
        w.RefreshNow();
        Check(!w.TitleVisible && !w.IsPromptVisible && !w.IsVisible, "10 m: hidden");
        Near(w.DistanceToViewer, 10f, 1e-4f, "10 m: distance");

        // 3D distance, not planar: viewer at (3, 4, 0) -> 5 m -> alpha 1, prompt hidden
        cam.transform.position = new Vector3(3f, 4f, 0f);
        w.RefreshNow();
        Near(w.DistanceToViewer, 5f, 1e-4f, "3D distance (3,4) = 5 m");
        Near(w.Opacity, 1f, 1e-6f, "5 m 3D: opacity 1");
        Check(!w.IsPromptVisible, "5 m 3D: prompt hidden");

        // back to 3 m: everything shows again
        cam.transform.position = new Vector3(3f, 0f, 0f);
        w.RefreshNow();
        Check(w.TitleVisible && w.IsPromptVisible, "back at 3 m: re-shown");
        Near(Tm(w, "Title").color.a, 1f, 1e-5f, "re-shown: title alpha 1");
    }

    private static void TestEmptyPromptAndPolling()
    {
        ResetWorld();
        Camera cam = MakeCamera(0f, 0f, 0f);
        Check(cam != null, "empty prompt test: camera created");
        GameObject root = Go("Crate", null, 2f, 0f, 0f);
        TestInteractable inter = root.AddComponent<TestInteractable>();
        inter.PromptText = "";
        WorldTitleTag tag = root.AddComponent<WorldTitleTag>();
        tag.Configure("Back-Room Crate", "Darlene's daily output");
        WorldLabelWidget w = MakeWidget(root, "Back-Room Crate", "Darlene's daily output", inter, tag);

        // empty prompt -> no pill, title still visible at 2 m
        Check(!w.HasPrompt, "empty prompt: HasPrompt false");
        EqStr(w.PromptLine, "", "empty prompt: PromptLine empty");
        Check(!w.IsPromptVisible, "empty prompt: pill hidden");
        Check(!Rn(w, "Prompt").enabled && !Rn(w, "PromptOutline").enabled && !Rn(w, "Pill").enabled, "empty prompt: renderers off (prompt, outline, pill)");
        Check(w.TitleVisible && Rn(w, "Title").enabled, "empty prompt: title still shown");
        Near(w.PillWidthMeters, 0f, 1e-6f, "empty prompt: PillWidthMeters 0");
        EqStr(Tm(w, "Prompt").text, "", "empty prompt: Prompt TextMesh empty");

        // prompt appears later: picked up by the 0.2 s poll, not before
        inter.PromptText = "Collect 2 bottles";
        Tick(w, 0.05f);
        Check(!w.IsPromptVisible, "poll: not picked up at 0.05 s");
        Tick(w, 0.10f);
        Check(!w.IsPromptVisible, "poll: not picked up at 0.15 s");
        Tick(w, 0.06f); // now 0.21 s after the previous poll
        Check(w.IsPromptVisible, "poll: picked up at ~0.2 s");
        EqStr(w.PromptLine, "[E] Collect 2 bottles", "poll: PromptLine updated");
        Check(w.HasPrompt, "poll: HasPrompt true");
        Check(Rn(w, "Prompt").enabled && Rn(w, "Pill").enabled, "poll: renderers on");
        Near(Tm(w, "Prompt").color.a, 1f, 1e-5f, "poll: prompt alpha written after appearing");

        // unchanged text: no TextMesh writes while polling
        int promptWrites = Tm(w, "Prompt").TextWriteCount;
        int outlineWrites = Tm(w, "PromptOutline").TextWriteCount;
        for (int i = 0; i < 100; i++) Tick(w, 0.01f); // 1 s -> ~5 polls
        EqInt(Tm(w, "Prompt").TextWriteCount, promptWrites, "poll: unchanged prompt writes no TextMesh text");
        EqInt(Tm(w, "PromptOutline").TextWriteCount, outlineWrites, "poll: unchanged outline writes no TextMesh text");

        // poll cadence: ~5 Hz (not every frame)
        inter.PromptTextCalls = 0;
        for (int i = 0; i < 100; i++) Tick(w, 0.01f);
        Check(inter.PromptTextCalls >= 4 && inter.PromptTextCalls <= 6, "poll: ~5 GetPromptText calls per second (got " + inter.PromptTextCalls + ")");

        // prompt text change picked up on the next poll, pill width follows the new text
        float widthBefore = w.PillWidthMeters;
        int meshBuildsBefore = Field<Mesh>(w, "_pillMesh").VerticesWriteCount;
        inter.PromptText = "Move Darlene to this back room";
        Tick(w, 0.01f);
        EqStr(w.PromptLine, "[E] Collect 2 bottles", "poll: old line kept before next poll");
        for (int i = 0; i < 21; i++) Tick(w, 0.01f); // > 0.2 s
        EqStr(w.PromptLine, "[E] Move Darlene to this back room", "poll: new line after next poll");
        Check(w.PillWidthMeters > widthBefore, "poll: wider text -> wider pill");
        Check(Field<Mesh>(w, "_pillMesh").VerticesWriteCount > meshBuildsBefore, "poll: pill mesh rebuilt for the new width");
        Near(Field<Mesh>(w, "_pillMesh").bounds.size.x, w.PillWidthMeters, 1e-4f, "poll: mesh width == PillWidthMeters");

        // prompt becomes empty -> pill hides on the next poll
        inter.PromptText = "";
        for (int i = 0; i < 21; i++) Tick(w, 0.01f);
        Check(!w.HasPrompt && !w.IsPromptVisible, "poll: cleared prompt hides pill");
        EqStr(w.PromptLine, "", "poll: cleared PromptLine");
        Check(!Rn(w, "Prompt").enabled && !Rn(w, "Pill").enabled, "poll: renderers off after clear");

        // title/subtitle/outline alpha writes continue while only the title is shown
        cam.transform.position = new Vector3(2f + 6f, 0f, 0f); // 6 m
        w.RefreshNow();
        Near(w.Opacity, 0.84375f, 1e-4f, "6 m: eased opacity 0.84375");
        Near(Tm(w, "Title").color.a, 0.84375f, 1e-4f, "6 m: title alpha 0.84375");
        Near(Tm(w, "TitleOutline").color.a, 0.84375f, 1e-4f, "6 m: outline alpha 0.84375");
        Near(Tm(w, "Subtitle").color.a, 0.84375f, 1e-4f, "6 m: subtitle alpha 0.84375");
    }

    private static void TestFocus()
    {
        ResetWorld();
        MakeCamera(0f, 1.6f, -3f);
        GameObject player = Go("Player");
        PlayerInteractor interactor = player.AddComponent<PlayerInteractor>();
        GameObject root = Go("Darlene");
        TestInteractable inter = root.AddComponent<TestInteractable>();
        inter.PromptText = "Talk to Darlene";
        WorldTitleTag tag = root.AddComponent<WorldTitleTag>();
        tag.Configure("Darlene", "Back Room");
        WorldLabelWidget w = MakeWidget(root, "Darlene", "Back Room", inter, tag);

        Material m = Field<Material>(w, "_pillMaterial");
        Texture2D idleTex = Field<Texture2D>(w, "_pillTexIdle");
        Texture2D focusTex = Field<Texture2D>(w, "_pillTexFocus");
        Transform pillT = FindT(w.transform, "Billboard/Pill");

        Check(w.IsPromptVisible && !w.IsFocused, "focus: idle at start");
        Check(ReferenceEquals(m.textures["_BaseMap"], idleTex), "focus: idle texture bound");
        NearC(Tm(w, "Prompt").color, WorldLabelStyle.PromptIdleColor, 1e-4f, "focus: idle prompt colour cream");
        Check(pillT.localScale == Vector3.one, "focus: idle pill scale 1");

        // focus: interactor targets this interactable
        interactor.CurrentTarget = inter;
        w.RefreshNow();
        Check(w.IsFocused, "focus: IsFocused true when CurrentTarget == bound interactable");
        Check(w.IsPromptVisible, "focus: prompt still visible");
        NearC(Tm(w, "Prompt").color, WorldLabelStyle.PromptFocusedColor, 1e-4f, "focus: prompt colour amber #F2B84B");
        NearC(Tm(w, "PromptOutline").color, WorldLabelStyle.OutlineColor, 1e-4f, "focus: prompt outline dark");
        NearC(Tm(w, "Title").color, WorldLabelStyle.TitleColor, 1e-4f, "focus: title stays cream (not colour-only)");
        Check(ReferenceEquals(m.textures["_BaseMap"], focusTex), "focus: focused texture bound");
        NearC(m.textures["_BaseMap"] != null ? ((Texture2D)m.textures["_BaseMap"]).GetPixel(24, 24) : Color.clear, new Color(0x1A / 255f, 0x14 / 255f, 0x08 / 255f, 0.92f), 0.01f, "focus: focused texture is the amber-bordered dark pill");
        Near(pillT.localScale.x, 1.06f, 1e-5f, "focus: pill scale x 1.06");
        Near(pillT.localScale.y, 1.06f, 1e-5f, "focus: pill scale y 1.06");
        Check(w.TitleVisible, "focus: title visible");

        // a different interactable targeted -> unfocus
        TestInteractable other = Go("Other").AddComponent<TestInteractable>();
        interactor.CurrentTarget = other;
        w.RefreshNow();
        Check(!w.IsFocused, "focus: other target -> not focused");
        Check(ReferenceEquals(m.textures["_BaseMap"], idleTex), "focus: idle texture restored");
        NearC(Tm(w, "Prompt").color, WorldLabelStyle.PromptIdleColor, 1e-4f, "focus: idle prompt colour restored");
        Check(pillT.localScale == Vector3.one, "focus: pill scale restored");
        Check(w.IsPromptVisible, "focus: prompt still visible when unfocused");

        // focus change polls the prompt IMMEDIATELY (well inside the 0.2 s window)
        interactor.CurrentTarget = null;
        Tick(w, 0.01f);
        inter.PromptText = "Talk to Darlene";
        inter.PromptTextCalls = 0;
        interactor.CurrentTarget = inter;
        Tick(w, 0.01f); // 0.02 s after the last poll at most
        Check(w.IsFocused, "focus change: focused");
        EqStr(w.PromptLine, "[E] Talk to Darlene", "focus change: prompt polled immediately");
        EqInt(inter.PromptTextCalls, 1, "focus change: exactly one immediate poll");

        // prompt updates on focus change even when the text got longer
        interactor.CurrentTarget = null;
        Tick(w, 0.01f);
        inter.PromptText = "Recruit Darlene";
        interactor.CurrentTarget = inter;
        Tick(w, 0.01f);
        EqStr(w.PromptLine, "[E] Recruit Darlene", "focus change: new prompt text immediately");
        NearC(Tm(w, "Prompt").color, WorldLabelStyle.PromptFocusedColor, 1e-4f, "focus change: amber after immediate poll");

        // focused but prompt text empty -> pill hides, IsFocused stays a raw reference match
        inter.PromptText = "";
        interactor.CurrentTarget = null;
        Tick(w, 0.01f);
        interactor.CurrentTarget = inter;
        Tick(w, 0.01f);
        Check(w.IsFocused, "focus + empty prompt: IsFocused raw match");
        Check(!w.IsPromptVisible && !Rn(w, "Pill").enabled, "focus + empty prompt: pill hidden");
        Check(!w.IsFocused || pillT.localScale.x == 1.06f, "focus visuals applied regardless of pill visibility");

        // non-interactable target / null interactor: no focus
        interactor.CurrentTarget = inter;
        inter.PromptText = "Talk to Darlene";
        w.RefreshNow();
        Check(w.IsFocused && w.IsPromptVisible, "focus restored");
        w.SetInteractor(null);
        UnityEngine.Object.Destroy(interactor);
        w.RefreshNow();
        Check(!w.IsFocused, "focus: interactor gone -> not focused");
        NearC(Tm(w, "Prompt").color, WorldLabelStyle.PromptIdleColor, 1e-4f, "focus: idle after interactor gone");
    }

    private static void TestInteractorLookupLater()
    {
        ResetWorld();
        MakeCamera(0f, 1.6f, -3f);
        GameObject root = Go("Darlene");
        TestInteractable inter = root.AddComponent<TestInteractable>();
        inter.PromptText = "Talk to Darlene";
        WorldLabelWidget w = MakeWidget(root, "Darlene", "", inter);
        Check(w.IsPromptVisible && !w.IsFocused, "late interactor: prompt visible, unfocused");

        Time.unscaledTime += 0.3f;
        GameObject player = Go("Player");
        PlayerInteractor interactor = player.AddComponent<PlayerInteractor>();
        interactor.CurrentTarget = inter;
        Tick(w, 0.01f); // 0.31 s after attach -> not retried yet (retry window 0.5 s)
        Check(!w.IsFocused, "late interactor: not looked up before 0.5 s");
        Tick(w, 0.2f); // 0.51 s
        Check(w.IsFocused, "late interactor: found at the 0.5 s retry");
        NearC(Tm(w, "Prompt").color, WorldLabelStyle.PromptFocusedColor, 1e-4f, "late interactor: focused colours");
    }

    private static void TestViewerResolution()
    {
        ResetWorld();
        GameObject root = Go("Darlene");
        TestInteractable inter = root.AddComponent<TestInteractable>();
        inter.PromptText = "Talk";
        WorldTitleTag tag = root.AddComponent<WorldTitleTag>();
        tag.Configure("Darlene", "");
        WorldLabelWidget w = MakeWidget(root, "Darlene", "", inter, tag);

        // no camera at all: hidden, +inf distance, renderers off
        Check(!w.IsVisible && !w.TitleVisible && !w.IsPromptVisible, "no viewer: hidden");
        Check(float.IsPositiveInfinity(w.DistanceToViewer), "no viewer: DistanceToViewer +inf");
        Check(!Rn(w, "Title").enabled && !Rn(w, "Pill").enabled, "no viewer: renderers off");

        // 0.25 s later: still no retry (retry window 0.5 s)
        Camera cam = MakeCamera(0f, 0f, -2f);
        Tick(w, 0.25f);
        Check(!w.IsVisible, "no viewer: camera appearing before 0.5 s is not picked up yet");
        Tick(w, 0.26f); // 0.51 s
        Check(w.IsVisible && w.TitleVisible && w.IsPromptVisible, "viewer: Camera.main resolved at the 0.5 s retry");
        Near(w.DistanceToViewer, 2f, 1e-4f, "viewer: distance uses Camera.main position");

        // explicit viewCamera wins over Camera.main
        Camera other = Go("OtherCam", null, 0f, 0f, -5f).AddComponent<Camera>();
        w.ViewCamera = other;
        w.RefreshNow();
        Near(w.DistanceToViewer, 5f, 1e-4f, "viewer: ViewCamera override used");
        Check(!w.IsPromptVisible, "viewer: 5 m via override -> prompt hidden");
        w.ViewCamera = null;

        // playerOverride used when no viewCamera
        GameObject eye = Go("Eye", null, 0f, 0f, -2.5f);
        w.PlayerOverride = eye.transform;
        w.RefreshNow();
        Near(w.DistanceToViewer, 2.5f, 1e-4f, "viewer: PlayerOverride used");
        Check(w.IsPromptVisible, "viewer: 2.5 m via override -> prompt visible");
        w.PlayerOverride = null;
        w.RefreshNow();
        Near(w.DistanceToViewer, 2f, 1e-4f, "viewer: back to Camera.main");
        Check(cam != null, "viewer: camera alive");
    }

    private static void TestOwnBodyAndPlayerRoot()
    {
        ResetWorld();
        // player root: ProceduralCharacter.IsPlayer -> the director skips it entirely
        GameObject playerRoot = Go("Player");
        ProceduralCharacter playerPc = playerRoot.AddComponent<ProceduralCharacter>();
        playerPc.IsPlayer = true;
        playerPc.DisplayName = "Player";
        WorldTitleTag tag = playerRoot.AddComponent<WorldTitleTag>();
        tag.Configure("Me", "Player");
        Camera cam = MakeCamera(0f, 1.6f, 0f, playerRoot.transform);
        int created = WorldLabelDirector.Scan();
        EqInt(created, 0, "own body: director creates nothing for the player root");
        Check(FindT(playerRoot.transform, "WorldLabel") == null, "own body: no WorldLabel under the player root");

        // own-body guard inside the widget: viewer inside the label root's hierarchy -> hidden
        TestInteractable inter = playerRoot.AddComponent<TestInteractable>();
        inter.PromptText = "Interact";
        WorldLabelWidget w = MakeWidget(playerRoot, "Player", "", inter, tag);
        Check(!w.IsVisible && !w.TitleVisible && !w.IsPromptVisible, "own body: widget hidden when the viewer is a child of the label root");
        Check(!Rn(w, "Title").enabled && !Rn(w, "Pill").enabled && !Rn(w, "Prompt").enabled, "own body: renderers off");
        Near(w.DistanceToViewer, 1.6f, 1e-4f, "own body: distance still reported");
        Check(cam != null, "own body: camera alive");

        // other NPC unaffected by the player's camera
        GameObject npc = Go("Darlene", null, 0f, 0f, -3f);
        TestInteractable npcInter = npc.AddComponent<TestInteractable>();
        npcInter.PromptText = "Talk";
        WorldLabelWidget w2 = MakeWidget(npc, "Darlene", "", npcInter);
        Check(w2.TitleVisible && w2.IsPromptVisible, "own body: other NPC visible from the player camera");
        Near(w2.DistanceToViewer, new Vector3(0f, 1.6f, 3f).magnitude, 1e-4f, "own body: other NPC distance 3.4 m (3 m + eye height 1.6)");

        // label root under playerOverride -> hidden
        GameObject sub = Go("Held", playerRoot.transform, 5f, 0f, 0f);
        WorldLabelWidget w3 = MakeWidget(sub, "Held", "", null);
        w3.PlayerOverride = playerRoot.transform;
        w3.RefreshNow();
        Check(!w3.IsVisible, "own body: label root under playerOverride hidden");
    }

    private static void TestCharacterAnchorAndNameplateDisable()
    {
        ResetWorld();
        MakeCamera(0f, 1.6f, -3f);
        GameObject npc = Go("Darlene");
        NpcCharacterPresenter presenter = npc.AddComponent<NpcCharacterPresenter>();
        presenter.Preset = NpcCharacterPreset.Darlene;
        TestInteractable dialogue = npc.AddComponent<TestInteractable>();
        dialogue.PromptText = "Talk to Darlene";
        WorldTitleTag tag = npc.AddComponent<WorldTitleTag>();
        tag.Configure("Darlene", "Back Room");

        // generated body (child) + HeadAnchor + the T-021 nameplate the ProceduralCharacter would attach
        GameObject body = Go("Darlene_Body", npc.transform);
        ProceduralCharacter pc = body.AddComponent<ProceduralCharacter>();
        pc.DisplayName = "Darlene";
        Go("HeadAnchor", body.transform, 0.3f, 1.95f, 0f);
        GameObject plateGo = Go("Nameplate", body.transform);
        CharacterNameplate plate = plateGo.AddComponent<CharacterNameplate>();
        Check(plate.enabled, "nameplate: enabled before the scan");
        Renderer plateRenderer = FindT(plateGo.transform, "Label").GetComponent<Renderer>();
        Check(plateRenderer.enabled, "nameplate: its label renderer is on before the scan");

        int created = WorldLabelDirector.Scan();
        EqInt(created, 1, "character: one widget for the NPC root");
        WorldLabelWidget w = npc.GetComponentInChildren<WorldLabelWidget>(true);
        Check(w != null, "character: widget created");
        Check(ReferenceEquals(w.LabelRoot, npc.transform), "character: label root is the NPC root (not the generated body)");
        EqStr(w.Title, "Darlene", "character: title from tag");
        EqStr(w.Subtitle, "Back Room", "character: subtitle from tag");
        Check(ReferenceEquals(w.BoundInteractable, dialogue), "character: interactable = DialogueRunner on the root");

        // nameplate component disabled (not destroyed), its renderers off
        Check(!plate.enabled, "nameplate: CharacterNameplate component disabled");
        Check(plateGo != null && FindT(npc.transform, "Darlene_Body/Nameplate") != null, "nameplate: object still exists");
        Check(!plateRenderer.enabled, "nameplate: its label renderer disabled by OnDisable");
        Check(plateRenderer.StubDestroyed == false, "nameplate: renderer not destroyed");
        Check(ReferenceEquals(plateGo.GetComponent<CharacterNameplate>(), plate), "nameplate: component still findable for EditMode tests");
        EqStr(Tm(w, "Title").text, "Darlene", "character: widget title text");
        Check(w.TitleVisible && w.IsPromptVisible, "character: widget visible at 3 m");

        // anchor = HeadAnchor (0.3, 1.95, 0)
        Check(ReferenceEquals(w.AnchorTransform, FindT(npc.transform, "Darlene_Body/HeadAnchor")), "character: anchor = ProceduralCharacter HeadAnchor");
        Transform bb = FindT(w.transform, "Billboard");
        Check(bb.position == new Vector3(0.3f, 1.95f, 0f), "character: billboard at the HeadAnchor");
        float expect = new Vector3(0.3f, 0.35f, -3f).magnitude;
        Near(w.DistanceToViewer, expect, 1e-4f, "character: distance measured to the head anchor");
        Vector3 toViewer = new Vector3(0f, 1.6f, -3f) - new Vector3(0.3f, 1.95f, 0f);
        Near(Vector3.Dot(ReadableFace(w), toViewer.normalized), 1f, 1e-4f, "character: billboard faces the viewer");

        // idle time: a few frames of steady state
        for (int i = 0; i < 5; i++) { Time.unscaledTime += 0.01f; npc.TickLateUpdate(); }

        // re-scan is idempotent: nothing new, nameplate stays disabled
        EqInt(WorldLabelDirector.Scan(), 0, "character: second scan creates nothing");
        EqInt(npc.GetComponentsInChildren<WorldLabelWidget>(true).Length, 1, "character: still one widget");
    }

    private static void TestAnchors()
    {
        // (b) collider bounds max.y
        ResetWorld();
        MakeCamera(5f, 1.6f, -3f);
        GameObject crate = Go("Crate", null, 5f, 0f, 0f);
        TestInteractable inter = crate.AddComponent<TestInteractable>();
        inter.PromptText = "Collect 2 bottles";
        BoxCollider box = crate.AddComponent<BoxCollider>();
        box.bounds = new Bounds(new Vector3(5f, 1f, 0f), new Vector3(1f, 2f, 1f)); // top = y 2
        WorldTitleTag tag = crate.AddComponent<WorldTitleTag>();
        tag.Configure("Back-Room Crate", "Darlene's daily output");
        WorldLabelWidget w = MakeWidget(crate, "Back-Room Crate", "Darlene's daily output", inter, tag);
        Check(w.AnchorTransform == null, "collider anchor: no HeadAnchor");
        Transform bb = FindT(w.transform, "Billboard");
        Check(bb.position == new Vector3(5f, 2f, 0f), "collider anchor: billboard at (root.x, bounds.max.y, root.z)");
        Near(w.DistanceToViewer, new Vector3(0f, 0.4f, -3f).magnitude, 1e-4f, "collider anchor: distance to the anchor");

        // disabled collider is ignored -> falls back to root + heightOffset
        box.enabled = false;
        tag.HeightOffset = 0.5f;
        w.RefreshNow();
        Check(bb.position == new Vector3(5f, 0.5f, 0f), "collider anchor: disabled collider -> root + tag heightOffset");

        // additional collider under a child raises the anchor
        box.enabled = true;
        GameObject lid = Go("Lid", crate.transform, 5f, 0f, 0f);
        CapsuleCollider cap = lid.AddComponent<CapsuleCollider>();
        cap.bounds = new Bounds(new Vector3(5f, 1.5f, 0f), new Vector3(1f, 1f, 1f)); // top = 2.0 equal
        cap.bounds = new Bounds(new Vector3(5f, 2f, 0f), new Vector3(1f, 1f, 1f)); // top = 2.5
        w.RefreshNow();
        Check(bb.position == new Vector3(5f, 2.5f, 0f), "collider anchor: child collider included (max.y 2.5)");

        // (c) no collider, no anchor -> root + heightOffset
        ResetWorld();
        MakeCamera(2f, 1.6f, -1f);
        GameObject prop = Go("Prop", null, 2f, 0.1f, 2f);
        WorldTitleTag tag2 = prop.AddComponent<WorldTitleTag>();
        tag2.Configure("The Rusty Spur", "Dive bar — for sale $300 dirty", 0.5f);
        WorldLabelWidget w2 = MakeWidget(prop, "The Rusty Spur", "Dive bar — for sale $300 dirty", null, tag2);
        Transform bb2 = FindT(w2.transform, "Billboard");
        Check(bb2.position == new Vector3(2f, 0.6f, 2f), "height offset anchor: root + tag heightOffset");
        Check(!w2.IsPromptVisible, "tag-only root: no pill");
        Check(w2.TitleVisible, "tag-only root: title visible");
        Check(w2.Subtitle.Length > 0, "tag-only root: subtitle set");
        Near(Tm(w2, "Subtitle").color.a, 1f, 1e-5f, "tag-only root: subtitle at alpha 1 inside 5 m");

        // anchor found by child name "HeadAnchor" even without a ProceduralCharacter
        ResetWorld();
        MakeCamera(0f, 1.6f, -3f);
        GameObject npc = Go("PlainNpc");
        Go("Body", npc.transform).transform.SetParent(npc.transform, false);
        Go("HeadAnchor", npc.transform.GetChild(0), 0f, 1.9f, 0f);
        WorldLabelWidget w3 = MakeWidget(npc, "Regular", "", null);
        Check(w3.AnchorTransform != null && w3.AnchorTransform.name == "HeadAnchor", "anchor: child named HeadAnchor found without ProceduralCharacter");
        Check(FindT(w3.transform, "Billboard").position == new Vector3(0f, 1.9f, 0f), "anchor: named HeadAnchor position used");

        // root-position fallback with widget heightOffset serialized override (no tag)
        ResetWorld();
        MakeCamera(0f, 1.6f, -3f);
        GameObject bare = Go("Bare", null, 0f, 0.25f, 0f);
        WorldLabelWidget w4 = MakeWidget(bare, "Bare", "", null);
        Check(FindT(w4.transform, "Billboard").position == new Vector3(0f, 0.25f, 0f), "anchor: root position when nothing else");
    }

    private static void TestBillboardMath()
    {
        ResetWorld();
        Camera cam = MakeCamera(0f, 0f, 0f);
        GameObject root = Go("Root", null, 0f, 0f, 0f);
        WorldTitleTag tag = root.AddComponent<WorldTitleTag>();
        tag.Configure("Sign", "");
        WorldLabelWidget w = MakeWidget(root, "Sign", "", null, tag);
        Transform bb = FindT(w.transform, "Billboard");

        // viewer east: readable face looks toward the viewer
        cam.transform.position = new Vector3(3f, 0f, 0f);
        w.RefreshNow();
        Near(Vector3.Dot(ReadableFace(w), new Vector3(1f, 0f, 0f)), 1f, 1e-4f, "billboard: viewer east");
        Near(Vector3.Dot(bb.up, Vector3.up), 1f, 1e-4f, "billboard: upright for level viewer (east)");

        cam.transform.position = new Vector3(-3f, 0f, 0f);
        w.RefreshNow();
        Near(Vector3.Dot(ReadableFace(w), new Vector3(-1f, 0f, 0f)), 1f, 1e-4f, "billboard: viewer west");

        cam.transform.position = new Vector3(0f, 0f, -3f);
        w.RefreshNow();
        Near(Vector3.Dot(ReadableFace(w), new Vector3(0f, 0f, -1f)), 1f, 1e-4f, "billboard: viewer south");

        cam.transform.position = new Vector3(2f, 0f, 2f);
        w.RefreshNow();
        Near(Vector3.Dot(ReadableFace(w), new Vector3(1f, 0f, 1f).normalized), 1f, 1e-4f, "billboard: viewer north-east");

        // viewer above: pitch leans toward the viewer, clamped to 25 degrees
        cam.transform.position = new Vector3(0f, 6f, -3f);
        w.RefreshNow();
        Vector3 dir = (new Vector3(0f, 6f, -3f) - new Vector3(0f, 0f, 0f)).normalized;
        // true elevation atan2(6, 3) = 63.4 deg, clamped to 25 -> 38.4 deg off the viewer direction
        Near(Vector3.Dot(ReadableFace(w), dir), Mathf.Cos((float)((Math.Atan2(6f, 3f) * 180.0 / Math.PI - 25.0) * Math.PI / 180.0)), 1e-3f, "billboard: readable face leans up toward a viewer above (clamped at 25 deg)");
        Near(Vector3.Dot(bb.up, Vector3.up), Mathf.Cos(25f * Mathf.Deg2Rad), 1e-3f, "billboard: pitch clamped to 25 deg");
        float upNoRoll = Vector3.Dot(bb.up, Cross(dir, Vector3.up).normalized);
        Near(Math.Abs(upNoRoll), 0f, 1e-4f, "billboard: no roll (up stays in the vertical plane)");

        // slight rise: pitch = atan2(rise, horizontal) = atan2(0.5, 2) = 14.0 deg (inside the clamp)
        cam.transform.position = new Vector3(0f, 0.5f, -2f);
        w.RefreshNow();
        Vector3 dir2 = (new Vector3(0f, 0.5f, -2f) - new Vector3(0f, 0f, 0f)).normalized;
        Near(Vector3.Dot(ReadableFace(w), dir2), 1f, 1e-4f, "billboard: exact aim within the pitch clamp");
    }

    private static void TestScaledRoot()
    {
        ResetWorld();
        MakeCamera(0f, 1.6f, -3f);
        GameObject root = Go("Scaled", null, 0f, 0f, 0f);
        root.transform.localScale = new Vector3(2f, 2f, 2f);
        WorldTitleTag tag = root.AddComponent<WorldTitleTag>();
        tag.Configure("Big", "");
        WorldLabelWidget w = MakeWidget(root, "Big", "", null, tag);
        Transform bb = FindT(w.transform, "Billboard");
        Near(bb.localScale.x, 0.5f, 1e-5f, "scaled root: billboard localScale x 0.5 (world 2 * 0.5 = 1)");
        Near(bb.lossyScale.x, 1f, 1e-5f, "scaled root: billboard world scale 1");
        root.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);
        w.RefreshNow();
        Near(bb.localScale.x, 2f, 1e-5f, "scaled root: re-applied when parent scale changes");
    }

    private static void TestSteadyStateAndAllocations()
    {
        ResetWorld();
        Camera cam = MakeCamera(0f, 1.6f, -3f);
        GameObject root = Go("Darlene");
        TestInteractable inter = root.AddComponent<TestInteractable>();
        inter.PromptText = "Talk to Darlene";
        WorldTitleTag tag = root.AddComponent<WorldTitleTag>();
        tag.Configure("Darlene", "Back Room");
        GameObject player = Go("Player");
        PlayerInteractor interactor = player.AddComponent<PlayerInteractor>();
        interactor.CurrentTarget = inter;
        WorldLabelWidget w = MakeWidget(root, "Darlene", "Back Room", inter, tag);

        // settle
        for (int i = 0; i < 20; i++) Tick(w, 0.016f);

        Transform bb = FindT(w.transform, "Billboard");
        int cTitle = Tm(w, "Title").ColorWriteCount, cTitleO = Tm(w, "TitleOutline").ColorWriteCount;
        int cSub = Tm(w, "Subtitle").ColorWriteCount, cSubO = Tm(w, "SubtitleOutline").ColorWriteCount;
        int cPrompt = Tm(w, "Prompt").ColorWriteCount, cPromptO = Tm(w, "PromptOutline").ColorWriteCount;
        int tTitle = Tm(w, "Title").TextWriteCount, tPrompt = Tm(w, "Prompt").TextWriteCount;
        int pos = bb.PositionWriteCount, rot = bb.RotationWriteCount, scl = bb.LocalScaleWriteCount;
        Mesh mesh = Field<Mesh>(w, "_pillMesh");
        int builds = mesh.VerticesWriteCount;
        Texture2D texBefore = (Texture2D)Field<Material>(w, "_pillMaterial").textures["_BaseMap"];

        for (int i = 0; i < 30; i++) Tick(w, 0.016f); // 0.48 s: 2 prompt polls, no change

        EqInt(Tm(w, "Title").ColorWriteCount, cTitle, "steady: no title colour writes");
        EqInt(Tm(w, "TitleOutline").ColorWriteCount, cTitleO, "steady: no title outline colour writes");
        EqInt(Tm(w, "Subtitle").ColorWriteCount, cSub, "steady: no subtitle colour writes");
        EqInt(Tm(w, "SubtitleOutline").ColorWriteCount, cSubO, "steady: no subtitle outline colour writes");
        EqInt(Tm(w, "Prompt").ColorWriteCount, cPrompt, "steady: no prompt colour writes");
        EqInt(Tm(w, "PromptOutline").ColorWriteCount, cPromptO, "steady: no prompt outline colour writes");
        EqInt(Tm(w, "Title").TextWriteCount, tTitle, "steady: no title text writes");
        EqInt(Tm(w, "Prompt").TextWriteCount, tPrompt, "steady: no prompt text writes");
        EqInt(bb.PositionWriteCount, pos, "steady: no billboard position writes");
        EqInt(bb.RotationWriteCount, rot, "steady: no billboard rotation writes");
        EqInt(bb.LocalScaleWriteCount, scl, "steady: no billboard scale writes");
        EqInt(mesh.VerticesWriteCount, builds, "steady: no pill mesh rebuilds");
        Check(ReferenceEquals(Field<Material>(w, "_pillMaterial").textures["_BaseMap"], texBefore), "steady: texture not re-set");

        // moving the viewer sideways: rotation written once, then quiet again
        cam.transform.position = new Vector3(1.5f, 1.6f, -3f);
        Tick(w, 0.016f);
        EqInt(bb.RotationWriteCount, rot + 1, "moving viewer: rotation written once");
        Tick(w, 0.016f);
        Tick(w, 0.016f);
        EqInt(bb.RotationWriteCount, rot + 1, "moving viewer: quiet afterwards");

        // moving closer through the title (still outside prompt range): colours written only while alpha moves
        int colBefore = Tm(w, "Prompt").ColorWriteCount;
        int titleColBefore = Tm(w, "Title").ColorWriteCount;
        cam.transform.position = new Vector3(1.5f, 1.6f, -4f); // ~4.2 m -> alpha 1
        Tick(w, 0.016f);
        Check(Tm(w, "Title").ColorWriteCount >= titleColBefore, "fade: colour writes allowed when alpha changes");
        int titleColAfter = Tm(w, "Title").ColorWriteCount;
        for (int i = 0; i < 10; i++) Tick(w, 0.016f);
        EqInt(Tm(w, "Title").ColorWriteCount, titleColAfter, "fade: quiet after alpha settled");
        EqInt(Tm(w, "Prompt").ColorWriteCount, colBefore, "fade: prompt colour untouched while out of range");

        // no allocations over 1000 steady frames (16 s, ~80 prompt polls); first run warms up JIT / tiering
        for (int i = 0; i < 1000; i++) Tick(w, 0.016f);
        inter.PromptTextCalls = 0;
        long bytes0 = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) Tick(w, 0.016f);
        long bytes1 = GC.GetAllocatedBytesForCurrentThread();
        EqInt((int)(bytes1 - bytes0), 0, "alloc: 0 bytes over 1000 steady frames");
        Check(inter.PromptTextCalls >= 70 && inter.PromptTextCalls <= 90, "alloc: ~5 polls/s during the 16 s run (got " + inter.PromptTextCalls + ")");

        // hidden steady state: 0 bytes as well
        cam.transform.position = new Vector3(0f, 1.6f, -30f);
        Tick(w, 0.016f);
        Check(!w.IsVisible, "hidden steady: hidden at 30 m");
        for (int i = 0; i < 200; i++) Tick(w, 0.016f); // warm-up again for the hidden path
        bytes0 = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) Tick(w, 0.016f);
        bytes1 = GC.GetAllocatedBytesForCurrentThread();
        EqInt((int)(bytes1 - bytes0), 0, "alloc: 0 bytes over 1000 hidden frames");
    }

    private static void TestDirectorScan()
    {
        ResetWorld();
        Camera cam = MakeCamera(0f, 1.6f, -3f);
        GameObject runtimeRoot = Go("RuntimeRoot");
        GameObject directorGo = Go("WorldLabels", runtimeRoot.transform);
        WorldLabelDirector director = directorGo.AddComponent<WorldLabelDirector>();

        // NPC root with presenter + tag + DialogueRunner-like interactable + generated body
        GameObject darlene = Go("Darlene", runtimeRoot.transform, 0f, 0f, 0f);
        NpcCharacterPresenter dPres = darlene.AddComponent<NpcCharacterPresenter>();
        dPres.Preset = NpcCharacterPreset.Darlene;
        TestInteractable dTalk = darlene.AddComponent<TestInteractable>();
        dTalk.PromptText = "Talk to Darlene";
        WorldTitleTag dTag = darlene.AddComponent<WorldTitleTag>();
        dTag.Configure("Darlene", "Back Room");
        GameObject dBody = Go("Darlene_Body", darlene.transform);
        ProceduralCharacter dPc = dBody.AddComponent<ProceduralCharacter>();
        dPc.DisplayName = "Darlene";
        Go("HeadAnchor", dBody.transform, 0f, 1.95f, 0f);
        CharacterNameplate dPlate = Go("Nameplate", dBody.transform).AddComponent<CharacterNameplate>();

        // NPC without a tag: title from ProceduralCharacter.DisplayName
        GameObject randy = Go("Randy", runtimeRoot.transform, 1f, 0f, -2f);
        NpcCharacterPresenter rPres = randy.AddComponent<NpcCharacterPresenter>();
        rPres.Preset = NpcCharacterPreset.Randy;
        ProceduralCharacter rPc = Go("Randy_Body", randy.transform).AddComponent<ProceduralCharacter>();
        rPc.DisplayName = "Randy";
        Transform rHead = Go("HeadAnchor", rPc.transform, 1f, 1.95f, -2f).transform;
        rPc.HeadAnchor = rHead;
        CharacterNameplate rPlate = Go("Nameplate", rPc.transform).AddComponent<CharacterNameplate>();

        // presenter without a built body and without a tag: NpcCharacterPresenter.DisplayNameFor fallback
        GameObject shopkeeper = Go("Shopkeeper", runtimeRoot.transform, 2f, 0f, 0f);
        NpcCharacterPresenter sPres = shopkeeper.AddComponent<NpcCharacterPresenter>();
        sPres.Preset = NpcCharacterPreset.Shopkeeper;
        WorldTitleTag sTag = shopkeeper.AddComponent<WorldTitleTag>();
        sTag.Configure("Shopkeeper", "Ashford Hardware");

        // site marker: tag only, no interactable, no character
        GameObject sites = Go("Sites", runtimeRoot.transform);
        GameObject spurSite = Go("Site_ashford_spur", sites.transform, 21f, 0.1f, 15f);
        WorldTitleTag spurTag = spurSite.AddComponent<WorldTitleTag>();
        spurTag.Configure("The Rusty Spur", "Dive bar — for sale $300 dirty");

        // interactable-only root: pill, no title
        GameObject propOnly = Go("LooseCrate", runtimeRoot.transform, -5f, 0f, 0f);
        TestInteractable propInter = propOnly.AddComponent<TestInteractable>();
        propInter.PromptText = "Open";

        // presenter without body or tag -> presenter-name fallback
        GameObject nameless = Go("Unbuilt", runtimeRoot.transform, 9f, 0f, 0f);
        NpcCharacterPresenter nPres = nameless.AddComponent<NpcCharacterPresenter>();
        nPres.Preset = NpcCharacterPreset.Randy;

        // a root with nothing on it: ignored
        Go("Empty", runtimeRoot.transform, 12f, 0f, 0f);

        // Start() runs the scan and fills Widgets
        StubLifecycle.Call(director, "Start");
        EqInt(director.Widgets.Count, 6, "director: 6 widgets after Start (Darlene, Randy, Shopkeeper, spur site, crate, unbuilt)");
        WorldLabelWidget dW = darlene.GetComponentInChildren<WorldLabelWidget>(true);
        Check(dW != null, "director: widget under Darlene root");
        Check(dW.LabelRoot == darlene.transform, "director: Darlene widget parented to the NPC root");
        EqStr(dW.Title, "Darlene", "director: Darlene title = tag");
        EqStr(dW.Subtitle, "Back Room", "director: Darlene subtitle = tag");
        Check(ReferenceEquals(dW.BoundInteractable, dTalk), "director: Darlene interactable bound");
        Check(!dPlate.enabled, "director: Darlene CharacterNameplate disabled");
        Check(dW.AnchorTransform != null && dW.AnchorTransform.name == "HeadAnchor", "director: Darlene anchored at the body HeadAnchor");
        Check(dW.TitleVisible && dW.IsPromptVisible, "director: Darlene title + prompt visible at 3 m");

        WorldLabelWidget rW = randy.GetComponentInChildren<WorldLabelWidget>(true);
        Check(rW != null, "director: widget under Randy root");
        EqStr(rW.Title, "Randy", "director: Randy title = ProceduralCharacter.DisplayName");
        EqStr(rW.Subtitle, "", "director: Randy subtitle empty (no tag)");
        Check(rW.BoundInteractable == null, "director: Randy has no interactable");
        Check(!rW.IsPromptVisible, "director: Randy shows no pill");
        Check(!rPlate.enabled, "director: Randy CharacterNameplate disabled");
        Check(ReferenceEquals(rW.AnchorTransform, rHead), "director: Randy anchor = ProceduralCharacter.HeadAnchor");
        Check(FindT(rW.transform, "Billboard").position == new Vector3(1f, 1.95f, -2f), "director: Randy billboard at the HeadAnchor (1, 1.95, -2)");

        WorldLabelWidget sW = shopkeeper.GetComponentInChildren<WorldLabelWidget>(true);
        Check(sW != null, "director: widget under Shopkeeper root");
        EqStr(sW.Title, "Shopkeeper", "director: Shopkeeper title = tag");
        EqStr(sW.Subtitle, "Ashford Hardware", "director: Shopkeeper subtitle = tag");
        Check(sW.BoundInteractable == null && !sW.IsPromptVisible, "director: Shopkeeper (no interactable) shows no pill");

        WorldLabelWidget siteW = spurSite.GetComponentInChildren<WorldLabelWidget>(true);
        Check(siteW != null, "director: widget under the site marker");
        EqStr(siteW.Title, "The Rusty Spur", "director: site title");
        EqStr(siteW.Subtitle, "Dive bar — for sale $300 dirty", "director: site subtitle");
        Check(siteW.BoundInteractable == null, "director: site has no interactable");
        Check(!siteW.IsPromptVisible, "director: site shows no pill");
        Check(!siteW.TitleVisible, "director: site too far at Start (21 m)");
        cam.transform.position = new Vector3(21f, 1.6f, 11f); // 4.27 m from the site marker (inside 5 m)
        siteW.RefreshNow();
        Check(siteW.TitleVisible, "director: site title visible when the viewer is near");
        Near(Tm(siteW, "Subtitle").color.a, siteW.Opacity, 1e-4f, "director: site subtitle alpha follows the ramp");

        WorldLabelWidget pW = propOnly.GetComponentInChildren<WorldLabelWidget>(true);
        Check(pW != null, "director: widget under the interactable-only root");
        EqStr(pW.Title, "", "director: interactable-only root has no title");
        Check(!pW.TitleVisible, "director: no title rendered for the interactable-only root");
        Check(ReferenceEquals(pW.BoundInteractable, propInter), "director: interactable-only root bound");
        EqStr(pW.PromptLine, "[E] Open", "director: interactable-only root prompt line");
        cam.transform.position = new Vector3(-5f, 1.6f, -2.5f);
        pW.RefreshNow();
        Check(pW.IsPromptVisible && !pW.TitleVisible, "director: interactable-only root shows the pill alone at 2.5 m");

        WorldLabelWidget nW = nameless.GetComponentInChildren<WorldLabelWidget>(true);
        Check(nW != null, "director: widget under the unbuilt presenter root");
        EqStr(nW.Title, "Randy", "director: presenter-name fallback (NpcCharacterPresenter.DisplayNameFor)");

        // second Start / Scan: idempotent
        EqInt(WorldLabelDirector.Scan(), 0, "director: second scan creates nothing");
        EqInt(director.Widgets.Count, 6, "director: Widgets list unchanged after re-scan");
        int totalWidgets = UnityEngine.Object.FindObjectsByType<WorldLabelWidget>(FindObjectsInactive.Exclude).Length;
        EqInt(totalWidgets, 6, "director: six widgets in the whole scene");

        // subtree scan from a fresh director on a not-yet-scanned branch
        GameObject branch = Go("Branch", runtimeRoot.transform, 30f, 0f, 0f);
        GameObject taggedChild = Go("Counter", branch.transform, 30f, 0f, 0f);
        WorldTitleTag cTag = taggedChild.AddComponent<WorldTitleTag>();
        cTag.Configure("Hardware Store Counter", "Buy base & ingredients");
        TestInteractable cInter = Go("CounterTop", taggedChild.transform, 30f, 1.2f, 0f).AddComponent<TestInteractable>();
        cInter.PromptText = "Buy Bourbon";
        BoxCollider cBox = cInter.gameObject.AddComponent<BoxCollider>();
        cBox.bounds = new Bounds(new Vector3(30f, 1.5f, 0f), new Vector3(1.6f, 0.4f, 0.8f));
        EqInt(WorldLabelDirector.Scan(branch.transform), 1, "director: subtree scan creates 1 widget");
        WorldLabelWidget cW = taggedChild.GetComponentInChildren<WorldLabelWidget>(true);
        Check(cW != null, "director: widget created under the tagged parent");
        EqStr(cW.Title, "Hardware Store Counter", "director: parent tag title");
        EqStr(cW.Subtitle, "Buy base & ingredients", "director: parent tag subtitle");
        Check(ReferenceEquals(cW.BoundInteractable, cInter), "director: interactable on a child under the tagged parent is bound to the parent's widget");
        EqInt(director.Widgets.Count, 7, "director: Widgets list synced after the subtree scan");
        EqInt(WorldLabelDirector.Scan(branch.transform), 0, "director: subtree re-scan idempotent");

        // collider on a child under the tagged parent feeds the anchor (max.y 1.7)
        cam.transform.position = new Vector3(30f, 1.6f, -2f);
        cW.RefreshNow();
        Check(FindT(cW.transform, "Billboard").position == new Vector3(30f, 1.7f, 0f), "director: anchor uses a child collider's top (1.7)");
        Check(cW.TitleVisible && cW.IsPromptVisible, "director: counter title + prompt visible at 2 m");
    }

    private static void TestTwoInteractablesOneRoot()
    {
        ResetWorld();
        MakeCamera(0f, 1.6f, -2.5f);
        GameObject root = Go("Multi");
        WorldTitleTag tag = root.AddComponent<WorldTitleTag>();
        tag.Configure("Multi", "two interactables");
        TestInteractable first = root.AddComponent<TestInteractable>();
        first.PromptText = "First";
        GameObject child = Go("Child", root.transform);
        TestInteractable second = child.AddComponent<TestInteractable>();
        second.PromptText = "Second";

        EqInt(WorldLabelDirector.Scan(), 1, "two interactables: one widget for the root");
        EqInt(root.GetComponentsInChildren<WorldLabelWidget>(true).Length, 1, "two interactables: exactly one widget object");
        WorldLabelWidget w = root.GetComponentInChildren<WorldLabelWidget>(true);
        Check(ReferenceEquals(w.BoundInteractable, first), "two interactables: first interactable on the root bound");
        EqStr(w.PromptLine, "[E] First", "two interactables: prompt from the bound interactable");
        EqInt(WorldLabelDirector.Scan(), 0, "two interactables: re-scan creates nothing");
    }

    private static void TestRuntimeChangesAndDestroy()
    {
        ResetWorld();
        Camera cam = MakeCamera(0f, 1.6f, -2.5f);
        GameObject root = Go("Crate");
        TestInteractable inter = root.AddComponent<TestInteractable>();
        inter.PromptText = "Collect 1 bottle";
        WorldTitleTag tag = root.AddComponent<WorldTitleTag>();
        tag.Configure("Back-Room Crate", "Darlene's daily output", 0.2f);
        BoxCollider box = root.AddComponent<BoxCollider>();
        box.bounds = new Bounds(new Vector3(0f, 0.8f, 0f), new Vector3(1f, 0.8f, 1f)); // top 1.2
        WorldLabelWidget w = MakeWidget(root, "Back-Room Crate", "Darlene's daily output", inter, tag);
        Check(FindT(w.transform, "Billboard").position == new Vector3(0f, 1.2f, 0f), "runtime: collider anchor at start");

        // tag.showPrompt = false hides the pill while the title stays
        tag.ShowPrompt = false;
        w.RefreshNow();
        Check(w.TitleVisible && !w.IsPromptVisible, "runtime: tag.ShowPrompt false hides the pill, keeps the title");
        Check(!Rn(w, "Pill").enabled, "runtime: pill renderer off when ShowPrompt false");
        tag.ShowPrompt = true;
        w.RefreshNow();
        Check(w.IsPromptVisible, "runtime: tag.ShowPrompt true shows the pill again");

        // tag.promptRange overrides the widget range
        tag.PromptRange = 2.0f;
        cam.transform.position = new Vector3(0f, 1.6f, -2.5f); // distance to anchor (0,1.2,0) = sqrt(2.5^2+0.4^2) = 2.532
        w.RefreshNow();
        Near(w.DistanceToViewer, 2.532f, 2e-3f, "runtime: 2.53 m to the anchor");
        Check(!w.IsPromptVisible, "runtime: tag.promptRange 2.0 hides the pill at 2.53 m");
        cam.transform.position = new Vector3(0f, 1.2f, -1.9f); // 1.9 m, still inside the title range and the collider anchor height
        w.RefreshNow();
        Check(w.IsPromptVisible, "runtime: pill visible inside tag.promptRange");
        tag.PromptRange = 3.4f;

        // second Attach with new text swaps the TextMeshes (and clears with null)
        w.Attach(tag, inter, "Renamed Crate", null);
        EqStr(w.Title, "Renamed Crate", "reattach: new title");
        EqStr(w.Subtitle, "", "reattach: null subtitle -> empty");
        EqStr(Tm(w, "Title").text, "Renamed Crate", "reattach: TextMesh title updated");
        EqStr(Tm(w, "TitleOutline").text, "Renamed Crate", "reattach: TextMesh outline updated");
        EqStr(Tm(w, "Subtitle").text, "", "reattach: TextMesh subtitle cleared");
        Check(!Rn(w, "Subtitle").enabled && !Rn(w, "SubtitleOutline").enabled, "reattach: subtitle renderers off");
        // subtitle gone -> pill moves up under the title
        float titleH = 0.022f * 56f * 0.13f;
        float expectPillY = 0.20f - titleH * 0.5f - WorldLabelStyle.PillGapMeters - WorldLabelStyle.PillHeightMeters * 0.5f;
        Near(FindT(w.transform, "Billboard/Pill").localPosition.y, expectPillY, 1e-4f, "reattach: pill moves up when the subtitle is removed");

        // Attach with no interactable: pill disappears, prompt cleared
        w.Attach(tag, null, "Title only", "");
        Check(!w.HasPrompt && !w.IsPromptVisible, "reattach: no interactable -> no prompt");
        EqStr(w.PromptLine, "", "reattach: PromptLine cleared");

        // Attach with a tag and null texts: title/subtitle empty, tag kept
        // AAA Wave 5: prompt-only labels now fade when the viewer camera looks away from them or stands on top of
        // them — stand in front of the label (camera forward = +Z, label at z = -2, viewer at z = -4.5 -> 2.5 m,
        // facing dot 1, fully opaque) instead of leaving the camera 0.1 m past it from the previous check.
        cam.transform.position = new Vector3(0f, 1.2f, -4.5f);
        WorldLabelWidget w2 = MakeWidget(Go("Other", null, 0f, 1.2f, -2f), null, null, inter, tag);
        EqStr(w2.Title, "", "attach: null title -> empty");
        EqStr(w2.Subtitle, "", "attach: null subtitle -> empty");
        Check(ReferenceEquals(w2.Tag, tag), "attach: tag kept");
        Check(w2.IsPromptVisible && !w2.TitleVisible, "attach: prompt-only label at 2 m");
        // pill-only layout: no title/subtitle -> pill centre 0.14 above the anchor
        Near(FindT(w2.transform, "Billboard/Pill").localPosition.y, WorldLabelStyle.PillCenterAboveAnchorWithoutTitleMeters, 1e-5f, "pill-only layout y = 0.14");

        // destroyed interactable (fake-null): prompt cleared, pill hidden, no exception
        UnityEngine.Object.Destroy(inter);
        w2.RefreshNow();
        Check(!w2.HasPrompt && !w2.IsPromptVisible, "destroyed interactable: prompt cleared and pill hidden");
        EqStr(w2.PromptLine, "", "destroyed interactable: PromptLine cleared");

        // OnDestroy destroys the created material, textures and mesh (no leaks)
        Material m = Field<Material>(w, "_pillMaterial");
        Texture2D t1 = Field<Texture2D>(w, "_pillTexIdle"), t2 = Field<Texture2D>(w, "_pillTexFocus");
        Mesh mesh = Field<Mesh>(w, "_pillMesh");
        StubLifecycle.Call(w, "OnDestroy");
        Check(m.StubDestroyed && t1.StubDestroyed && t2.StubDestroyed && mesh.StubDestroyed, "OnDestroy: material, textures and mesh destroyed");
    }

    private static void TestDisableEnableAndNoFont()
    {
        ResetWorld();
        MakeCamera(0f, 1.6f, -2.5f);
        GameObject root = Go("Crate");
        TestInteractable inter = root.AddComponent<TestInteractable>();
        inter.PromptText = "Collect";
        WorldLabelWidget w = MakeWidget(root, "Crate", "sub", inter);
        Check(w.TitleVisible && w.IsPromptVisible, "enable: visible before disabling");
        w.enabled = false; // stub Behaviour setter calls OnDisable
        Check(!w.IsVisible && !w.TitleVisible && !w.IsPromptVisible, "disable: flags cleared");
        Check(!Rn(w, "Title").enabled && !Rn(w, "Subtitle").enabled && !Rn(w, "Prompt").enabled && !Rn(w, "Pill").enabled, "disable: all renderers off");
        w.enabled = true; // OnEnable
        Tick(w, 0.01f);   // next LateUpdate
        Check(w.TitleVisible && w.IsPromptVisible && Rn(w, "Title").enabled && Rn(w, "Pill").enabled, "enable: visible again after OnEnable");
        Near(Tm(w, "Title").color.a, 1f, 1e-5f, "enable: title colour rewritten");
        Check(Tm(w, "Prompt").text == "[E] Collect", "enable: prompt line kept");

        // no font available: labels stay blank but nothing throws; one warning only
        ResetWorld();
        Resources.Handler = delegate(string path) { return null; };
        MakeCamera(0f, 1.6f, -2.5f);
        root = Go("Crate");
        inter = root.AddComponent<TestInteractable>();
        inter.PromptText = "Collect";
        w = MakeWidget(root, "Crate", "sub", inter);
        Check(Tm(w, "Title").font == null, "no font: font stays null");
        EqStr(Debug.LastWarning != null ? "warned" : "none", "warned", "no font: warning logged once");
        EqInt(Debug.WarningCount, 1, "no font: exactly one warning");
        MakeWidget(Go("Second"), "Second", "", null);
        EqInt(Debug.WarningCount, 1, "no font: still one warning for the next label");

        // legacy Arial fallback when LegacyRuntime is missing
        ResetWorld();
        Resources.Handler = delegate(string path)
        {
            if (path == "Arial.ttf") { Font f = new Font(); f.name = "Arial.ttf"; return f; }
            return null;
        };
        MakeCamera(0f, 1.6f, -2.5f);
        root = Go("Crate");
        w = MakeWidget(root, "Crate", "", null);
        Check(Tm(w, "Title").font != null && Tm(w, "Title").font.name == "Arial.ttf", "font fallback: Arial.ttf");
        EqInt(Debug.WarningCount, 0, "font fallback: no warning when Arial works");
    }

    private static void TestMeasureFallback()
    {
        ResetWorld();
        TextMesh.BuildMeshBounds = false; // mesh bounds unreadable -> per-char estimate
        MakeCamera(0f, 1.6f, -3f);
        GameObject root = Go("Darlene");
        TestInteractable inter = root.AddComponent<TestInteractable>();
        inter.PromptText = "Talk to Darlene";
        WorldTitleTag tag = root.AddComponent<WorldTitleTag>();
        tag.Configure("Darlene", "Back Room");
        WorldLabelWidget w = MakeWidget(root, "Darlene", "Back Room", inter, tag);

        float estTitleW = WorldLabelStyle.EstimateTextWidth("Darlene".Length, 56, 0.022f);
        float estPromptW = WorldLabelStyle.EstimateTextWidth("[E] Talk to Darlene".Length, 56, 0.022f * 0.80f);
        float expectPillW = WorldLabelStyle.PillWidth(estPromptW, WorldLabelStyle.PillPaddingHorizontalMeters, WorldLabelStyle.PillMinWidthMeters);
        Near(w.PillWidthMeters, expectPillW, 1e-5f, "fallback: pill width from per-char estimate");
        Check(estTitleW > 0f, "fallback: title estimate > 0");

        // vertical layout uses the nominal line heights
        float expectSubY = 0.20f - WorldLabelStyle.TitleLineHeightMeters * 0.5f - WorldLabelStyle.SubtitleGapMeters - WorldLabelStyle.SubtitleLineHeightMeters * 0.5f;
        Near(Tm(w, "Subtitle").transform.localPosition.y, expectSubY, 1e-5f, "fallback: subtitle y from nominal title line height");
        float expectPillY = 0.20f - WorldLabelStyle.TitleLineHeightMeters * 0.5f - WorldLabelStyle.SubtitleGapMeters - WorldLabelStyle.SubtitleLineHeightMeters - WorldLabelStyle.PillGapMeters - WorldLabelStyle.PillHeightMeters * 0.5f;
        Near(Tm(w, "Prompt").transform.localPosition.y, expectPillY, 1e-5f, "fallback: pill y from nominal heights");

        // pill never narrower than the capsule minimum
        inter.PromptText = "E";
        w.RefreshNow();
        Check(w.PillWidthMeters >= WorldLabelStyle.PillMinWidthMeters - 1e-6f, "fallback: pill width >= minimum for short text");
    }

    private static void TestPromptKeyLabel()
    {
        ResetWorld();
        MakeCamera(0f, 0f, -2f);
        GameObject root = Go("Crate");
        TestInteractable inter = root.AddComponent<TestInteractable>();
        inter.PromptText = "LOAD BASE";
        WorldLabelWidget w = MakeWidget(root, "Alley Still", "Load base · pour · shake · collect", inter);
        EqStr(w.PromptLine, "[E] LOAD BASE", "default key label E");

        ResetWorld();
        MakeCamera(0f, 0f, -2f);
        root = Go("Crate");
        inter = root.AddComponent<TestInteractable>();
        inter.PromptText = "Shake";
        GameObject wg = Go("WorldLabel", root.transform);
        WorldLabelWidget w2 = wg.AddComponent<WorldLabelWidget>();
        typeof(WorldLabelWidget).GetField("promptKeyLabel", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(w2, "F");
        w2.Attach(null, inter, "Still", "");
        EqStr(w2.PromptLine, "[F] Shake", "custom key label F");
        // empty key label falls back to "E"
        typeof(WorldLabelWidget).GetField("promptKeyLabel", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(w2, "");
        w2.RefreshNow();
        EqStr(w2.PromptLine, "[F] Shake", "prompt line rebuilt only when the prompt text changes");
        inter.PromptText = "Pour";
        w2.RefreshNow();
        EqStr(w2.PromptLine, "[E] Pour", "empty key label falls back to E");
    }

    // ==================================================================================== WorldLabelFit (world-label fit for long titles)

    private static readonly string[] LiveTitles_Ashford = {
        "Pressure Valve",
        "Corner Store",
        "Alley Still",
        "Motel HQ",
        "Rosa",
        "June",
        "Randy",
        "Pack Cutter",
        "Diner",
        "Back-Room Crate",
        "Shopkeeper",
        "For Sale — Pack & Card Shop",
        "Hardware Store Counter",
        "Vape Counter",
        "Car Wash",
        "Lena",
        "Darlene",
        "Back-Room Grow",
        "For Sale — Vape Kiosk",
        "Rusty Spur Till",
        "Motel Bed",
        "The Rusty Spur",
    };

    private static readonly string[] LiveSubtitles_Ashford = {
        "Steady the needle — vent in the green band",
        "Store — for sale $350",
        "Load base · pour · shake · collect",
        "Headquarters",
        "Botanist — Back-Room Grow",
        "Pack runner",
        "Owner, The Rusty Spur",
        "Rip · peel · sleeve · reseal",
        "Diner — for sale $400",
        "Darlene's daily output",
        "Ashford Hardware",
        "Property sign · $360 dirty",
        "Buy base & ingredients",
        "Fill · wrap · label · distract",
        "Car wash — for sale $500",
        "Vape chemist",
        "Back Room",
        "Plant · care · harvest",
        "Property sign · $300 dirty",
        "Sell bottles to customers",
        "Sleep to the next morning · saves",
        "Dive bar — for sale $300 dirty",
    };

    private static readonly string[] LiveTitles_CityB = {
        "Card Table",
        "Motel",
        "For Sale — Red Mesa VIP Lounge",
        "Tobias",
        "Mick",
        "Corner Store",
        "Vivian",
        "Collection Round",
        "For Sale — Vape Kiosk",
        "Motel HQ",
        "Dive Bar",
        "VIP Lounge",
        "For Sale — Back-Room Card Room",
        "Vape Counter",
        "For Sale — Protection Racket",
    };

    private static readonly string[] LiveSubtitles_CityB = {
        "Shuffle · deal · read · cash out",
        "Motel — for sale $350",
        "Property sign · $520 dirty",
        "Collector",
        "Card sharp",
        "Store — for sale $350",
        "Lounge hostess",
        "Knock · press · collect · leave",
        "Property sign · $300 dirty",
        "Headquarters",
        "Bar — for sale $450",
        "Greet · seat · pour · bill",
        "Property sign · $420 dirty",
        "Fill · wrap · label · distract",
        "Property sign · $380 dirty",
    };

    private static void TestFitConstants()
    {
        EqInt(WorldLabelFit.TitleMaxChars, 30, "fit: TitleMaxChars 30");
        EqInt(WorldLabelFit.SubtitleMaxChars, 44, "fit: SubtitleMaxChars 44");
        EqInt(WorldLabelFit.PillMaxChars, 36, "fit: PillMaxChars 36");
        EqInt(WorldLabelFit.CopyRuleTitleMaxChars, 16, "fit: copy-rule title 16 (guideline, not enforced)");
        EqInt(WorldLabelFit.CopyRuleSubtitleMaxChars, 44, "fit: copy-rule subtitle 44");
        EqInt(WorldLabelFit.CopyRulePillMaxChars, 36, "fit: copy-rule pill 36");
        EqInt(WorldLabelFit.DefaultMaxLines, 2, "fit: DefaultMaxLines 2");
        EqStr(WorldLabelFit.Ellipsis, "\u2026", "fit: ellipsis is U+2026");
        EqStr(WorldLabelFit.DefaultKey, "E", "fit: default key E");
        Check(WorldLabelFit.Pill("E", "x") == WorldLabelStyle.PromptPrefixOpen + "E" + WorldLabelStyle.PromptPrefixClose + "x", "fit: pill prefix matches WorldLabelStyle [E]_ format");
    }

    private static void TestFitNormalize()
    {
        EqStr(WorldLabelFit.Normalize(null), "", "norm: null -> empty");
        EqStr(WorldLabelFit.Normalize(""), "", "norm: empty -> empty");
        EqStr(WorldLabelFit.Normalize("   \t \n "), "", "norm: whitespace only -> empty");
        EqStr(WorldLabelFit.Normalize("  Spaced   Out  "), "Spaced Out", "norm: trims + collapses");
        EqStr(WorldLabelFit.Normalize("For   Sale —\tVape\nKiosk"), "For Sale — Vape Kiosk", "norm: tabs/newlines collapse to one space");
        string plain = "Darlene";
        Check(ReferenceEquals(WorldLabelFit.Normalize(plain), plain), "norm: already-normal text returns the same instance");
        EqStr(WorldLabelFit.Title("  Darlene  "), "Darlene", "title: trims");
        EqStr(WorldLabelFit.Subtitle(null), "", "subtitle: null -> empty");
    }

    private static void TestFitTitle()
    {
        // short / exact-cap text passes through unchanged
        EqStr(WorldLabelFit.Title("Darlene"), "Darlene", "title: short unchanged");
        EqStr(WorldLabelFit.Title("For Sale — Pack & Card Shop"), "For Sale — Pack & Card Shop", "title: 27 chars unchanged");
        EqStr(WorldLabelFit.Title("For Sale — Red Mesa VIP Lounge"), "For Sale — Red Mesa VIP Lounge", "title: exactly 30 unchanged");
        EqStr(WorldLabelFit.Title("Collection Round"), "Collection Round", "title: exactly 16 unchanged");
        Check(ReferenceEquals(WorldLabelFit.Title("Darlene"), "Darlene"), "title: in-range literal returned as-is");
        EqStr(WorldLabelFit.Title("For Sale — Back-Room Card Room", 30), "For Sale — Back-Room Card Room", "title: 30 at custom cap 30 unchanged");
        EqStr(WorldLabelFit.Title("For Sale — Pack & Card Shop", 27), "For Sale — Pack & Card Shop", "title: 27 at custom cap 27 unchanged");
        // over the cap: word-boundary ellipsis, never mid-word
        EqStr(WorldLabelFit.Title("For Sale — Red Mesa VIP Lounge", 29), "For Sale — Red Mesa VIP…", "title: 30 -> cap 29 cuts at a word boundary");
        EqStr(WorldLabelFit.Title("For Sale — Pack & Card Shop", 16), "For Sale — Pack…", "title: 27 -> cap 16 (word boundary)");
        EqStr(WorldLabelFit.Title("Hardware Store Counter", 16), "Hardware Store…", "title: 22 -> cap 16");
        EqStr(WorldLabelFit.Title("Front Desk Assistant", 12), "Front Desk…", "title: cap 12 word boundary");
        EqStr(WorldLabelFit.Title("Pack & Card Shop — Open Late", 17), "Pack & Card Shop…", "title: cap 17 lands on a space");
        EqStr(WorldLabelFit.Title("one two three four five six", 14), "one two three…", "title: cap 14 word boundary");
        EqStr(WorldLabelFit.Title("one two three four five six", 15), "one two three…", "title: cap 15 leaves room for the ellipsis, not a partial word");
        // dangling separator dropped instead of ending on "—…" / "·…"
        EqStr(WorldLabelFit.Title("For Sale — Protection Racket", 20), "For Sale…", "title: dangling em-dash dropped at cut");
        // single word longer than the cap: hard cut at the cap (only case allowed mid-word)
        EqStr(WorldLabelFit.Title("Supercalifragilisticexpialidocious", 10), "Supercali…", "title: single long word hard-cut at 10");
        EqStr(WorldLabelFit.Title("Extraordinary Thing", 10), "Extraordi…", "title: first word longer than the cap hard-cut");
        EqStr(WorldLabelFit.Title("AB CDEFGHIJ", 4), "AB…", "title: second word too long -> cut after the first word");
        EqStr(WorldLabelFit.Title("A BCDEFGH", 2), "A…", "title: cap 2 keeps one letter + ellipsis");
        // tiny / invalid caps
        EqStr(WorldLabelFit.Title("abc", 1), "…", "title: cap 1 -> ellipsis only");
        EqStr(WorldLabelFit.Title("abc", 0), "", "title: cap 0 -> empty");
        EqStr(WorldLabelFit.Title("abc", -3), "", "title: negative cap -> empty");
        EqStr(WorldLabelFit.Title(null), "", "title: null -> empty");
        EqStr(WorldLabelFit.Title("   "), "", "title: whitespace -> empty");
        EqStr(WorldLabelFit.Title("For Sale — Red Mesa VIP Lounge With Extra Words"), "For Sale — Red Mesa VIP…", "title: default cap 30 on a 46-char title");
        EqStr(WorldLabelFit.Title("An Extremely Long Title That Nobody Should Ever See On Screen"), "An Extremely Long Title That…", "title: 60-char title -> 29 chars");
        Check(WorldLabelFit.Title("For Sale — Red Mesa VIP Lounge With Extra Words").Length <= WorldLabelFit.TitleMaxChars, "title: never exceeds the cap");
        Check(WorldLabelFit.Title("An Extremely Long Title That Nobody Should Ever See On Screen").EndsWith("\u2026"), "title: over-cap result ends with U+2026");
        Check(WorldLabelFit.Title("For Sale — Pack & Card Shop").IndexOf('\u2026') < 0, "title: in-cap result has no ellipsis");
        // ASCII + em-dash + ampersand + middle dot preserved verbatim
        EqStr(WorldLabelFit.Title("Rip & Tear — Live · Loud"), "Rip & Tear — Live · Loud", "title: & — · preserved");
    }

    private static void TestFitSubtitle()
    {
        EqStr(WorldLabelFit.Subtitle("Steady the needle — vent in the green band"), "Steady the needle — vent in the green band", "subtitle: live 42-char unchanged");
        string exact44 = new string('A', 44);
        EqStr(WorldLabelFit.Subtitle(exact44), exact44, "subtitle: exactly 44 unchanged");
        string over45 = new string('A', 45);
        EqStr(WorldLabelFit.Subtitle(over45), new string('A', 43) + "…", "subtitle: 45 -> 43 + ellipsis (44)");
        Check(WorldLabelFit.Subtitle(over45).Length == 44, "subtitle: capped at 44");
        EqStr(WorldLabelFit.Subtitle("Lieutenants · civic · convoys · market · quests"), "Lieutenants · civic · convoys · market…", "subtitle: 47-char example -> 39 (dangling dot dropped)");
        EqStr(WorldLabelFit.Subtitle("State Troopers — inspections on the highway"), "State Troopers — inspections on the highway", "subtitle: §7 weigh station 43 unchanged");
        EqStr(WorldLabelFit.Subtitle("Shuffle · deal · read · cash out", 20), "Shuffle · deal…", "subtitle: cap 20");
        EqStr(WorldLabelFit.Subtitle(null), "", "subtitle: null -> empty");
        EqStr(WorldLabelFit.Subtitle("   "), "", "subtitle: whitespace -> empty");
        EqStr(WorldLabelFit.Subtitle("And a subtitle that also runs past the forty-four character cap."), "And a subtitle that also runs past the…", "subtitle: 64 -> 39 at default 44");
    }

    private static void TestFitPill()
    {
        EqStr(WorldLabelFit.Pill("E", "Talk to Darlene"), "[E] Talk to Darlene", "pill: short unchanged");
        EqStr(WorldLabelFit.Pill("E", "LOAD BASE"), "[E] LOAD BASE", "pill: LOAD BASE");
        EqStr(WorldLabelFit.Pill("E", "Read the Still Pressure Valve"), "[E] Read the Still Pressure Valve", "pill: 33-char valve prompt unchanged");
        EqStr(WorldLabelFit.Pill("E", "Move Darlene to this back room"), "[E] Move Darlene to this back room", "pill: 34 unchanged");
        EqStr(WorldLabelFit.Pill("E", "Stock bottle for sale — $300"), "[E] Stock bottle for sale — $300", "pill: 32 unchanged");
        EqStr(WorldLabelFit.Pill("", "Collect 2 bottles"), "[E] Collect 2 bottles", "pill: empty key -> E");
        EqStr(WorldLabelFit.Pill(null, "Collect 2 bottles"), "[E] Collect 2 bottles", "pill: null key -> E");
        EqStr(WorldLabelFit.Pill("   ", "Collect 2 bottles"), "[E] Collect 2 bottles", "pill: whitespace key -> E");
        EqStr(WorldLabelFit.Pill("F", "Shake"), "[F] Shake", "pill: custom key preserved");
        EqStr(WorldLabelFit.Pill("E", null), "", "pill: null label -> empty");
        EqStr(WorldLabelFit.Pill("E", "   "), "", "pill: whitespace label -> empty");
        EqStr(WorldLabelFit.Pill("E", "  Collect   2   bottles "), "[E] Collect 2 bottles", "pill: label normalized");
        EqStr(WorldLabelFit.Pill("E", "Talk", 0), "", "pill: cap 0 -> empty");
        // over the cap: "[E] " always preserved, label best-fitted
        EqStr(WorldLabelFit.Pill("E", "Put Darlene to work in the back room"), "[E] Put Darlene to work in the back…", "pill: 40 -> 36 (word boundary)");
        Check(WorldLabelFit.Pill("E", "Put Darlene to work in the back room").Length == 36, "pill: capped at exactly 36");
        EqStr(WorldLabelFit.Pill("E", "Buy Pack & Card Shop — $360 dirty"), "[E] Buy Pack & Card Shop — $360…", "pill: property sign, price kept, 'dirty' dropped");
        EqStr(WorldLabelFit.Pill("E", "Buy Red Mesa VIP Lounge — $520 dirty"), "[E] Buy Red Mesa VIP Lounge — $520…", "pill: VIP Lounge sign kept through the price");
        EqStr(WorldLabelFit.Pill("E", "Collect from the Collection Round"), "[E] Collect from the Collection…", "pill: live 37-char station collect prompt clamped to 32");
        EqStr(WorldLabelFit.Pill("E", "Play the Collection Round"), "[E] Play the Collection Round", "pill: live 29-char station play prompt unchanged");
        EqStr(WorldLabelFit.Pill("E", "Collect from the VIP Lounge"), "[E] Collect from the VIP Lounge", "pill: live 31-char VIP collect prompt unchanged");
        EqStr(WorldLabelFit.Pill("E", "Check the still pressure"), "[E] Check the still pressure", "pill: live valve prompt 28 unchanged");
        EqStr(WorldLabelFit.Pill("E", "Collect from the Pack Cutter"), "[E] Collect from the Pack Cutter", "pill: live pack station collect prompt 32 unchanged");
        EqStr(WorldLabelFit.Pill("E", "Collect 2 bottles", 15), "[E] Collect 2…", "pill: custom cap 15");
        EqStr(WorldLabelFit.Pill("E", "Talk", 4), "[E]", "pill: cap == prefix -> prefix only (trailing space trimmed)");
        EqStr(WorldLabelFit.Pill("E", "Talk", 5), "[E] …", "pill: cap == prefix + 1 -> prefix + ellipsis");
        EqStr(WorldLabelFit.Pill("E", "Talk", 2), "[E]", "pill: cap below prefix keeps [E]");
        string exact36 = "12345678901234567890123456789012";   // 32 chars + "[E] " = 36
        EqStr(WorldLabelFit.Pill("E", exact36), "[E] " + exact36, "pill: exactly 36 unchanged");
        EqStr(WorldLabelFit.Pill("E", exact36 + "X"), "[E] " + "1234567890123456789012345678901…", "pill: 37 -> label hard-cut to 31 + ellipsis");
        Check(WorldLabelFit.Pill("E", exact36 + "X").Length == 36, "pill: 37-char input capped at 36");
        Check(WorldLabelFit.Pill("E", "Supercalifragilisticexpialidocious").StartsWith("[E] "), "pill: prefix always preserved");
        EqStr(WorldLabelFit.Pill("E", "Supercalifragilisticexpialidocious"), "[E] Supercalifragilisticexpialidoci…", "pill: single long word hard-cut inside the label budget (32)");
        Check(WorldLabelFit.Pill("E", "Supercalifragilisticexpialidocious").Length == 36, "pill: single long word result is exactly 36");
        // all §7 planned pills fit
        EqStr(WorldLabelFit.Pill("E", "Union Boss in your pocket — 50"), "[E] Union Boss in your pocket — 50", "pill: §7 longest planned unchanged");
        EqStr(WorldLabelFit.Pill("E", "Lab at max level — Level 3"), "[E] Lab at max level — Level 3", "pill: §7 lab pill unchanged");
        EqStr(WorldLabelFit.Pill("E", "Buy Chop Shop — $480 dirty"), "[E] Buy Chop Shop — $480 dirty", "pill: §7 chop shop sign unchanged");
    }

    private static void TestFitWrap()
    {
        string[] w1 = WorldLabelFit.Wrap("For Sale — Back-Room Card Room", 16, 2);
        EqInt(w1.Length, 2, "wrap: 2 lines");
        EqStr(w1[0], "For Sale —", "wrap: line 1");
        EqStr(w1[1], "Back-Room Card…", "wrap: last line ellipsized");

        string[] w2 = WorldLabelFit.Wrap("For Sale — Red Mesa VIP Lounge", 16, 2);
        EqInt(w2.Length, 2, "wrap: 2 lines (Red Mesa)");
        EqStr(w2[0], "For Sale — Red", "wrap: Red Mesa line 1");
        EqStr(w2[1], "Mesa VIP Lounge", "wrap: Red Mesa line 2 fits whole -> no ellipsis");

        string[] w3 = WorldLabelFit.Wrap("Hardware Store Counter", 16, 2);
        EqInt(w3.Length, 2, "wrap: Hardware Store Counter -> 2 lines");
        EqStr(w3[0], "Hardware Store", "wrap: HSC line 1");
        EqStr(w3[1], "Counter", "wrap: HSC line 2");

        string[] w4 = WorldLabelFit.Wrap("one two three four five six seven eight", 12, 2);
        EqInt(w4.Length, 2, "wrap: limited to maxLines 2");
        EqStr(w4[0], "one two", "wrap: greedy line 1");
        EqStr(w4[1], "three four…", "wrap: last line fitted with ellipsis");

        string[] w5 = WorldLabelFit.Wrap("one two three four five six seven eight", 12, 3);
        EqInt(w5.Length, 3, "wrap: 3 lines allowed");
        EqStr(w5[2], "five six…", "wrap: 3rd line ellipsized");

        string[] w6 = WorldLabelFit.Wrap("Supercalifragilistic ok then", 8, 2);
        EqInt(w6.Length, 2, "wrap: long word -> own line + rest");
        EqStr(w6[0], "Superca…", "wrap: over-long word hard-cut on its own line");
        EqStr(w6[1], "ok then", "wrap: words after the long word continue");

        string[] w7 = WorldLabelFit.Wrap("short", 16, 2);
        EqInt(w7.Length, 1, "wrap: short text -> one line");
        EqStr(w7[0], "short", "wrap: short text unchanged");

        string[] w8 = WorldLabelFit.Wrap("For Sale — Pack & Card Shop", 16, 1);
        EqInt(w8.Length, 1, "wrap: maxLines 1 -> single line");
        EqStr(w8[0], "For Sale — Pack…", "wrap: maxLines 1 == Title(cap)");

        string[] w9 = WorldLabelFit.Wrap(null, 16, 2);
        EqInt(w9.Length, 0, "wrap: null -> empty array");
        EqInt(WorldLabelFit.Wrap("   ", 16, 2).Length, 0, "wrap: whitespace -> empty array");
        EqInt(WorldLabelFit.Wrap("abc def", 0, 2).Length, 0, "wrap: maxChars 0 -> empty array");
        EqInt(WorldLabelFit.Wrap("abc def", 5, 0).Length, 0, "wrap: maxLines 0 -> empty array");

        string[] w10 = WorldLabelFit.Wrap("a b c d e f g h i j", 3, 3);
        EqInt(w10.Length, 3, "wrap: 3 lines of 1-letter words");
        EqStr(w10[0], "a b", "wrap: cap 3 line 1");
        EqStr(w10[2], "e…", "wrap: last line fitted");

        // invariants over a spread of inputs: every line <= maxChars, never an empty line, last line ellipsized iff cut
        string[] samples = {
            "For Sale — Pack & Card Shop", "Steady the needle — vent in the green band", "Load base · pour · shake · collect",
            "one two three four five six seven eight nine ten", "Supercalifragilisticexpialidocious is a word", "a b c"
        };
        bool allOk = true, noEmpty = true;
        for (int i = 0; i < samples.Length; i++)
        {
            for (int cap = 4; cap <= 24; cap += 3)
            {
                for (int lines = 1; lines <= 4; lines++)
                {
                    string[] r = WorldLabelFit.Wrap(samples[i], cap, lines);
                    if (r.Length == 0 || r.Length > lines) { allOk = false; continue; }
                    for (int k = 0; k < r.Length; k++)
                    {
                        if (r[k].Length > cap) allOk = false;
                        if (r[k].Length == 0) noEmpty = false;
                    }
                }
            }
        }
        Check(allOk, "wrap: every line <= maxChars and <= maxLines for all samples/caps");
        Check(noEmpty, "wrap: never emits an empty line");
    }

    private static void TestFitsAndLiveLabels()
    {
        Check(WorldLabelFit.Fits("For Sale — Pack & Card Shop", 30), "fits: 27 <= 30");
        Check(WorldLabelFit.Fits("For Sale — Red Mesa VIP Lounge", 30), "fits: 30 <= 30");
        Check(!WorldLabelFit.Fits("For Sale — Pack & Card Shop", 16), "fits: 27 > 16 (copy rule not met)");
        Check(WorldLabelFit.Fits("  Darlene  ", 7), "fits: normalized length used");
        Check(WorldLabelFit.Fits(null, 0), "fits: null fits cap 0");
        Check(WorldLabelFit.Fits("", 0), "fits: empty fits cap 0");
        Check(!WorldLabelFit.Fits("abc", 2), "fits: 3 > 2");
        Check(!WorldLabelFit.Fits("abc", -1), "fits: negative cap never fits");
        Check(WorldLabelFit.Fits(new string('A', 44), 44), "fits: 44 <= 44");

        // 37 live tags from the two scenes (City_Ashford 22 + City_B 15): the fit must leave every one untouched
        int titles = 0, subtitles = 0, overCopy = 0, maxTitle = 0, maxSub = 0;
        for (int scene = 0; scene < 2; scene++)
        {
            string[] ts = scene == 0 ? LiveTitles_Ashford : LiveTitles_CityB;
            string[] ss = scene == 0 ? LiveSubtitles_Ashford : LiveSubtitles_CityB;
            for (int i = 0; i < ts.Length; i++)
            {
                string t = ts[i];
                titles++;
                if (t.Length > maxTitle) maxTitle = t.Length;
                if (t.Length > WorldLabelFit.CopyRuleTitleMaxChars) overCopy++;
                EqStr(WorldLabelFit.Title(t), t, "live title unchanged: " + t);
                Check(WorldLabelFit.Fits(t, WorldLabelFit.TitleMaxChars), "live title fits 30: " + t);
            }
            for (int i = 0; i < ss.Length; i++)
            {
                string sub = ss[i];
                subtitles++;
                if (sub.Length > maxSub) maxSub = sub.Length;
                EqStr(WorldLabelFit.Subtitle(sub), sub, "live subtitle unchanged: " + sub);
                Check(WorldLabelFit.Fits(sub, WorldLabelFit.SubtitleMaxChars), "live subtitle fits 44: " + sub);
            }
        }
        EqInt(LiveTitles_Ashford.Length, 22, "live: 22 Ashford titles");
        EqInt(LiveTitles_CityB.Length, 15, "live: 15 City B titles");
        EqInt(titles, 37, "live: 37 titles audited");
        EqInt(subtitles, 37, "live: 37 subtitles audited");
        EqInt(maxTitle, 30, "live: longest title is 30 chars");
        EqInt(maxSub, 42, "live: longest subtitle is 42 chars");
        EqInt(overCopy, 7, "live: 7 of 37 titles exceed the 16-char copy rule (why it is not enforced)");

        // planned L5–L7 copy from world-labels-spec.md §7: titles all fit, the one 47-char subtitle is fitted, pills fit
        string[] plannedTitles = { "Sheriff's Desk", "Judge's Bench", "Mayor's Office", "Union Hall Desk", "Phone Junction", "Weigh Station", "Chop Bench", "Lab Bench", "Convoy Board", "Market Board", "Chop Shop", "War Room" };
        for (int i = 0; i < plannedTitles.Length; i++)
        {
            EqStr(WorldLabelFit.Title(plannedTitles[i]), plannedTitles[i], "planned title unchanged: " + plannedTitles[i]);
        }
        string overLong = "Lieutenants · civic · convoys · market · quests"; // the superseded 47-char War Room wording, kept as a fit example
        EqInt(overLong.Length, 47, "fit example: 47-char subtitle");
        EqStr(WorldLabelFit.Subtitle(overLong), "Lieutenants · civic · convoys · market…", "fit example: 47-char subtitle fitted to 44 (dangling dot dropped)");
        Check(WorldLabelFit.Subtitle(overLong).Length <= 44, "fit example: fitted <= 44");
        EqStr(WorldLabelFit.Subtitle(WorldLabelPresets.WarRoomSubtitle), WorldLabelPresets.WarRoomSubtitle, "planned: WarRoom preset subtitle fits 44 unchanged");
        string[] plannedSubs = { "Civic pillar — county law", "Civic pillar — the docket", "Civic pillar — City Hall", "Civic pillar — the docks", "Upgrade the lab (L1–L3)", "Dispatch · track · inspect", "Demand · prices · crazes", "Wiretap — listen or leave it", "State Troopers — inspections on the highway", "Hot Parts — for sale $480 dirty", "Chop Shop — yours" };
        for (int i = 0; i < plannedSubs.Length; i++)
        {
            EqStr(WorldLabelFit.Subtitle(plannedSubs[i]), plannedSubs[i], "planned subtitle unchanged: " + plannedSubs[i]);
        }
        EqStr(WorldLabelFit.Pill("E", "Union Boss in your pocket — 50"), "[E] Union Boss in your pocket — 50", "planned pill: Union Boss unchanged");
        EqStr(WorldLabelFit.Pill("E", "Sheriff in your pocket — 64"), "[E] Sheriff in your pocket — 64", "planned pill: Sheriff unchanged");
        EqStr(WorldLabelFit.Pill("E", "Read the Still Pressure Valve"), "[E] Read the Still Pressure Valve", "live pill: valve unchanged (33)");
    }

    private static void TestFitWiring()
    {
        // widget: Attach fits title/subtitle; prompt line is fitted through WorldLabelFit.Pill; pill width follows the fitted line
        ResetWorld();
        MakeCamera(0f, 1.6f, -3f);
        GameObject root = Go("Darlene");
        TestInteractable inter = root.AddComponent<TestInteractable>();
        inter.PromptText = "Put Darlene to work in the back room";
        WorldTitleTag tag = root.AddComponent<WorldTitleTag>();
        tag.Configure("For Sale — Red Mesa VIP Lounge With Extra Words", "Steady the needle — vent in the green band and keep it there for a while");
        WorldLabelWidget w = MakeWidget(root, tag.Title, tag.Subtitle, inter, tag);

        EqStr(w.Title, "For Sale — Red Mesa VIP…", "fitW: widget title fitted at Attach");
        Check(w.Title.Length <= WorldLabelFit.TitleMaxChars, "fitW: widget title <= 30");
        EqStr(Tm(w, "Title").text, w.Title, "fitW: Title TextMesh carries the fitted title");
        EqStr(Tm(w, "TitleOutline").text, w.Title, "fitW: TitleOutline carries the fitted title");
        EqStr(w.Subtitle, "Steady the needle — vent in the green band…", "fitW: widget subtitle fitted at Attach");
        Check(w.Subtitle.Length <= WorldLabelFit.SubtitleMaxChars, "fitW: widget subtitle <= 44");
        EqStr(Tm(w, "Subtitle").text, w.Subtitle, "fitW: Subtitle TextMesh carries the fitted subtitle");
        EqStr(w.PromptLine, "[E] Put Darlene to work in the back…", "fitW: prompt pill fitted at 36 chars");
        Check(w.PromptLine.Length == WorldLabelFit.PillMaxChars, "fitW: prompt line exactly 36");
        EqStr(Tm(w, "Prompt").text, w.PromptLine, "fitW: Prompt TextMesh carries the fitted line");
        EqStr(Tm(w, "PromptOutline").text, w.PromptLine, "fitW: PromptOutline carries the fitted line");
        float expectPillW = w.PromptLine.Length * WorldLabelStyle.PromptCharacterSize * 56f * 0.06f + 2f * WorldLabelStyle.PillPaddingHorizontalMeters;
        Near(w.PillWidthMeters, expectPillW, 1e-3f, "fitW: pill width measured from the fitted line (not the raw 40-char prompt)");
        Near(Field<Mesh>(w, "_pillMesh").bounds.size.x, expectPillW, 1e-3f, "fitW: pill mesh matches the fitted line width");

        // prompt change to a property-sign style prompt: polled, clamped, price kept
        inter.PromptText = "Buy Red Mesa VIP Lounge — $520 dirty";
        w.RefreshNow();
        EqStr(w.PromptLine, "[E] Buy Red Mesa VIP Lounge — $520…", "fitW: sign pill fitted on poll (price kept)");
        Check(w.PromptLine.Length <= 36, "fitW: sign pill <= 36");

        // a short label is unchanged by the fit
        inter.PromptText = "Talk to Darlene";
        w.Attach(tag, inter, "Darlene", "Back Room");
        EqStr(w.Title, "Darlene", "fitW: short title unchanged");
        EqStr(w.Subtitle, "Back Room", "fitW: short subtitle unchanged");
        EqStr(w.PromptLine, "[E] Talk to Darlene", "fitW: short prompt unchanged");
        EqStr(Tm(w, "Title").text, "Darlene", "fitW: TextMesh short title unchanged");
        // null-safe
        w.Attach(null, null, null, null);
        EqStr(w.Title, "", "fitW: null title -> empty");
        EqStr(w.Subtitle, "", "fitW: null subtitle -> empty");
        Check(!w.TitleVisible && !w.IsPromptVisible, "fitW: null texts hide title and prompt");

        // director: over-long tag text reaches the widget fitted
        ResetWorld();
        MakeCamera(0f, 1.6f, -3f);
        GameObject npc = Go("LongName");
        NpcCharacterPresenter npcPresenter = npc.AddComponent<NpcCharacterPresenter>();
        npcPresenter.Preset = NpcCharacterPreset.Darlene;
        WorldTitleTag ltag = npc.AddComponent<WorldTitleTag>();
        ltag.Configure("An Extremely Long Title That Nobody Should Ever See On Screen", "And a subtitle that also runs past the forty-four character cap.");
        ProceduralCharacter pc = Go("Body", npc.transform).AddComponent<ProceduralCharacter>();
        pc.DisplayName = "Darlene";
        EqInt(WorldLabelDirector.Scan(), 1, "fitW: director creates one widget");
        WorldLabelWidget lw = npc.GetComponentInChildren<WorldLabelWidget>(true);
        EqStr(lw.Title, "An Extremely Long Title That…", "fitW: director tag title fitted (29)");
        EqStr(lw.Subtitle, "And a subtitle that also runs past the…", "fitW: director tag subtitle fitted (39)");
        EqStr(Tm(lw, "Title").text, lw.Title, "fitW: director widget TextMesh fitted");

        // no tag: title comes from the character DisplayName and is fitted the same way
        ResetWorld();
        MakeCamera(0f, 1.6f, -3f);
        GameObject npc2 = Go("Bartholomew");
        ProceduralCharacter bodyPc = Go("Body", npc2.transform).AddComponent<ProceduralCharacter>();
        bodyPc.DisplayName = "Bartholomew Montgomery Fitzgerald III";
        EqInt(WorldLabelDirector.Scan(), 1, "fitW: director creates one widget for the untagged character");
        WorldLabelWidget lw2 = npc2.GetComponentInChildren<WorldLabelWidget>(true);
        EqStr(lw2.Title, "Bartholomew Montgomery…", "fitW: long DisplayName title fitted (23)");
        EqStr(lw2.Subtitle, "", "fitW: no subtitle");
        EqStr(Tm(lw2, "Title").text, "Bartholomew Montgomery…", "fitW: untagged character TextMesh fitted");
    }

    // ==================================================================================== WorldLabelPresets (Leap 2 L5–L7 label presets)

    private static void CheckPreset(WorldLabelPresets.Copy c, string wantTitle, string wantSubtitle, string what)
    {
        EqStr(c.Title, wantTitle, what + ": title");
        EqStr(c.Subtitle, wantSubtitle, what + ": subtitle");
        Check(!string.IsNullOrEmpty(c.Title) && !string.IsNullOrEmpty(c.Subtitle), what + ": non-empty");
        Check(c.Title.Length <= WorldLabelFit.TitleMaxChars, what + ": title <= 30");
        Check(c.Subtitle.Length <= WorldLabelFit.SubtitleMaxChars, what + ": subtitle <= 44");
        EqStr(c.Title, WorldLabelFit.Title(c.Title), what + ": title already fitted");
        EqStr(c.Subtitle, WorldLabelFit.Subtitle(c.Subtitle), what + ": subtitle already fitted");
    }

    private static void TestPresetsTable()
    {
        // Every L5–L7 preset pair, exact copy from world-labels-spec.md §7 / frankie.md Leap 2 sheet (fitted through WorldLabelFit)
        CheckPreset(WorldLabelPresets.WarRoom, "War Room", "Crew · civic · convoys · market · quests", "preset WarRoom");
        CheckPreset(WorldLabelPresets.ChopBench, "Chop Bench", "Strip · sort · re-shell", "preset ChopBench");
        CheckPreset(WorldLabelPresets.ChopShop, "Chop Shop", "Hot Parts — for sale $480 dirty", "preset ChopShop");
        CheckPreset(WorldLabelPresets.ChopShopOwned, "Chop Shop", "Chop Shop — yours", "preset ChopShopOwned");
        CheckPreset(WorldLabelPresets.LabBench, "Lab Bench", "Upgrade the lab (L1–L3)", "preset LabBench");
        CheckPreset(WorldLabelPresets.ConvoyBoard, "Convoy Board", "Dispatch · track · inspect", "preset ConvoyBoard");
        CheckPreset(WorldLabelPresets.MarketBoard, "Market Board", "Demand · prices · crazes", "preset MarketBoard");
        CheckPreset(WorldLabelPresets.Wiretap, "Phone Junction", "Wiretap — listen or leave it", "preset Wiretap");
        CheckPreset(WorldLabelPresets.WeighStation, "Weigh Station", "State Troopers — inspections on the highway", "preset WeighStation");

        // §7 raw copy constants: copy-conformance pass — WarRoomSubtitle is now <= 44 chars so nothing is trimmed
        EqStr(WorldLabelPresets.WarRoomTitle, "War Room", "raw WarRoomTitle");
        EqStr(WorldLabelPresets.WarRoomSubtitle, "Crew · civic · convoys · market · quests", "raw WarRoomSubtitle (copy-conformance wording)");
        EqInt(WorldLabelPresets.WarRoomSubtitle.Length, 40, "raw WarRoomSubtitle is 40 chars (<= 44)");
        Check(WorldLabelFit.Fits(WorldLabelPresets.WarRoomSubtitle, 44), "raw WarRoomSubtitle fits the 44 cap untrimmed");
        Check(WorldLabelPresets.WarRoomSubtitle.IndexOf('…') < 0, "raw copy carries no ellipsis");
        Check(WorldLabelPresets.WarRoom.Subtitle == WorldLabelPresets.WarRoomSubtitle, "WarRoom accessor subtitle == raw constant (nothing trimmed)");
        EqInt(WorldLabelPresets.WarRoom.Subtitle.Length, 40, "WarRoom Copy subtitle is 40 chars");
        Check(WorldLabelPresets.WarRoomSubtitle != "Lieutenants · civic · convoys · market · quests", "old 47-char WarRoom wording superseded");

        Check(WorldLabelPresets.WarRoom.Subtitle == WorldLabelFit.Subtitle(WorldLabelPresets.WarRoomSubtitle), "WarRoom accessor subtitle == WorldLabelFit.Subtitle(raw)");
        Check(WorldLabelPresets.ChopBench.Title == WorldLabelFit.Title(WorldLabelPresets.ChopBenchTitle), "ChopBench accessor == WorldLabelFit.Title(raw)");
        Check(WorldLabelPresets.LabBench.Subtitle == "Upgrade the lab (L1\u2013L3)", "LabBench subtitle uses the en dash L1–L3 (U+2013)");
        EqInt(WorldLabelPresets.LabBench.Subtitle[19], (int)'\u2013', "LabBench subtitle char 19 is U+2013");

        // every raw title / subtitle constant fits its cap untrimmed (copy-conformance: nothing is over any more)
        string[] rawTitles = { WorldLabelPresets.WarRoomTitle, WorldLabelPresets.ChopBenchTitle, WorldLabelPresets.ChopShopTitle, WorldLabelPresets.ChopShopSignTitle,
            WorldLabelPresets.CivicSheriffTitle, WorldLabelPresets.CivicJudgeTitle, WorldLabelPresets.CivicMayorTitle, WorldLabelPresets.CivicUnionBossTitle,
            WorldLabelPresets.CivicFallbackTitle, WorldLabelPresets.LabBenchTitle, WorldLabelPresets.ConvoyBoardTitle, WorldLabelPresets.MarketBoardTitle,
            WorldLabelPresets.WiretapTitle, WorldLabelPresets.WeighStationTitle };
        bool rawTitlesFit = true;
        for (int i = 0; i < rawTitles.Length; i++) if (!WorldLabelFit.Fits(rawTitles[i], WorldLabelFit.TitleMaxChars)) rawTitlesFit = false;
        Check(rawTitlesFit, "all raw title constants fit 30");
        string[] rawSubs = { WorldLabelPresets.WarRoomSubtitle, WorldLabelPresets.ChopBenchSubtitle, WorldLabelPresets.ChopShopSubtitle, WorldLabelPresets.ChopShopOwnedSubtitle, WorldLabelPresets.ChopShopSignSubtitle,
            WorldLabelPresets.CivicSheriffSubtitle, WorldLabelPresets.CivicJudgeSubtitle, WorldLabelPresets.CivicMayorSubtitle, WorldLabelPresets.CivicUnionBossSubtitle,
            WorldLabelPresets.CivicFallbackSubtitle, WorldLabelPresets.LabBenchSubtitle, WorldLabelPresets.ConvoyBoardSubtitle, WorldLabelPresets.MarketBoardSubtitle,
            WorldLabelPresets.WiretapSubtitle, WorldLabelPresets.WeighStationSubtitle };
        bool rawSubsFit = true;
        for (int i = 0; i < rawSubs.Length; i++) if (!WorldLabelFit.Fits(rawSubs[i], WorldLabelFit.SubtitleMaxChars)) rawSubsFit = false;
        Check(rawSubsFit, "all raw subtitle constants (WarRoom included) fit 44");
        EqInt(WorldLabelPresets.WeighStationSubtitle.Length, 43, "Weigh Station subtitle is 43 chars (fits 44)");

        // Copy struct is null-safe and printable
        WorldLabelPresets.Copy empty = new WorldLabelPresets.Copy(null, null);
        EqStr(empty.Title, "", "Copy: null title -> empty");
        EqStr(empty.Subtitle, "", "Copy: null subtitle -> empty");
        EqStr(WorldLabelPresets.ConvoyBoard.ToString(), "[Convoy Board | Dispatch · track · inspect]", "Copy: ToString");
    }

    private static void TestPresetsCivicDesk()
    {
        CheckPreset(WorldLabelPresets.CivicDesk("sheriff"), "Sheriff's Desk", "Civic pillar — county law", "civic sheriff");
        CheckPreset(WorldLabelPresets.CivicDesk("judge"), "Judge's Bench", "Civic pillar — the docket", "civic judge");
        CheckPreset(WorldLabelPresets.CivicDesk("mayor"), "Mayor's Office", "Civic pillar — City Hall", "civic mayor");
        CheckPreset(WorldLabelPresets.CivicDesk("union_boss"), "Union Hall Desk", "Civic pillar — the docks", "civic union_boss");

        // the four pillar ids of the Leap 2 sheet in order
        string[] ids = WorldLabelPresets.PillarIds();
        EqInt(ids.Length, 4, "PillarIds: 4 ids");
        EqStr(ids[0], "sheriff", "PillarIds[0]");
        EqStr(ids[1], "judge", "PillarIds[1]");
        EqStr(ids[2], "mayor", "PillarIds[2]");
        EqStr(ids[3], "union_boss", "PillarIds[3]");
        ids[0] = "mutated";
        EqStr(WorldLabelPresets.PillarIds()[0], "sheriff", "PillarIds returns a fresh array");
        EqStr(WorldLabelPresets.PillarSheriff, "sheriff", "PillarSheriff const");
        EqStr(WorldLabelPresets.PillarJudge, "judge", "PillarJudge const");
        EqStr(WorldLabelPresets.PillarMayor, "mayor", "PillarMayor const");
        EqStr(WorldLabelPresets.PillarUnionBoss, "union_boss", "PillarUnionBoss const");

        // case / whitespace tolerant, matching CivicDeskInteractable.pillarId use
        CheckPreset(WorldLabelPresets.CivicDesk("  Sheriff  "), "Sheriff's Desk", "Civic pillar — county law", "civic '  Sheriff  '");
        CheckPreset(WorldLabelPresets.CivicDesk("UNION_BOSS"), "Union Hall Desk", "Civic pillar — the docks", "civic UNION_BOSS");
        CheckPreset(WorldLabelPresets.CivicDesk("Judge"), "Judge's Bench", "Civic pillar — the docket", "civic Judge");

        bool known = true;
        for (int i = 0; i < 4; i++)
        {
            string id = WorldLabelPresets.PillarIds()[i];
            if (!WorldLabelPresets.IsKnownPillar(id)) known = false;
            WorldLabelPresets.Copy c = WorldLabelPresets.CivicDesk(id);
            if (c.Title.Length == 0 || c.Subtitle.Length == 0 || c.Title.Length > 30 || c.Subtitle.Length > 44) known = false;
        }
        Check(known, "IsKnownPillar true and CivicDesk non-empty/in-cap for all 4 ids");
        Check(!WorldLabelPresets.IsKnownPillar("treasurer"), "IsKnownPillar false for unknown id");
        Check(!WorldLabelPresets.IsKnownPillar(null), "IsKnownPillar false for null");
        Check(!WorldLabelPresets.IsKnownPillar(""), "IsKnownPillar false for empty");

        // unknown / null / whitespace pillar -> safe fallback (never null, always fits), never a wrong pillar
        CheckPreset(WorldLabelPresets.CivicDesk("treasurer"), "Civic Desk", "Civic pillar", "civic unknown 'treasurer'");
        CheckPreset(WorldLabelPresets.CivicDesk("sherif"), "Civic Desk", "Civic pillar", "civic typo 'sherif'");
        CheckPreset(WorldLabelPresets.CivicDesk(null), "Civic Desk", "Civic pillar", "civic null");
        CheckPreset(WorldLabelPresets.CivicDesk(""), "Civic Desk", "Civic pillar", "civic empty");
        CheckPreset(WorldLabelPresets.CivicDesk("   "), "Civic Desk", "Civic pillar", "civic whitespace");
        EqStr(WorldLabelPresets.CivicFallbackTitle, "Civic Desk", "CivicFallbackTitle const");
        EqStr(WorldLabelPresets.CivicFallbackSubtitle, "Civic pillar", "CivicFallbackSubtitle const");

        // the four presets are distinct
        string[] titles = { WorldLabelPresets.CivicDesk("sheriff").Title, WorldLabelPresets.CivicDesk("judge").Title, WorldLabelPresets.CivicDesk("mayor").Title, WorldLabelPresets.CivicDesk("union_boss").Title };
        bool distinct = true;
        for (int i = 0; i < titles.Length; i++)
            for (int j = i + 1; j < titles.Length; j++)
                if (titles[i] == titles[j]) distinct = false;
        Check(distinct, "civic desk titles are distinct");
    }

    private static void TestPresetsChopShopSign()
    {
        CheckPreset(WorldLabelPresets.ChopShopSign(), "For Sale — Chop Shop", "Property sign · $480 dirty", "chop sign default");
        CheckPreset(WorldLabelPresets.ChopShopSign(null), "For Sale — Chop Shop", "Property sign · $480 dirty", "chop sign null city");
        CheckPreset(WorldLabelPresets.ChopShopSign(""), "For Sale — Chop Shop", "Property sign · $480 dirty", "chop sign empty city");
        CheckPreset(WorldLabelPresets.ChopShopSign("   "), "For Sale — Chop Shop", "Property sign · $480 dirty", "chop sign whitespace city");
        CheckPreset(WorldLabelPresets.ChopShopSign("Ashford"), "For Sale — Ashford Chop Shop", "Property sign · $480 dirty", "chop sign Ashford");
        CheckPreset(WorldLabelPresets.ChopShopSign("Red Mesa"), "For Sale — Red Mesa Chop Shop", "Property sign · $480 dirty", "chop sign Red Mesa");
        CheckPreset(WorldLabelPresets.ChopShopSign("Millport"), "For Sale — Millport Chop Shop", "Property sign · $480 dirty", "chop sign Millport");
        CheckPreset(WorldLabelPresets.ChopShopSign("  Red   Mesa "), "For Sale — Red Mesa Chop Shop", "Property sign · $480 dirty", "chop sign normalizes the city");
        EqInt(WorldLabelPresets.ChopShopSign("Red Mesa").Title.Length, 29, "chop sign Red Mesa title is 29 chars (<= 30)");
        EqInt(WorldLabelPresets.ChopShopSign("Ashford").Title.Length, 28, "chop sign Ashford title is 28 chars");
        EqInt(WorldLabelPresets.ChopShopSign("Millport").Title.Length, 29, "chop sign Millport title is 29 chars");

        // a city name long enough to overflow is fitted, never over the cap
        WorldLabelPresets.Copy longCity = WorldLabelPresets.ChopShopSign("San Cristobal de la Frontera");
        Check(longCity.Title.Length <= WorldLabelFit.TitleMaxChars, "chop sign long city title <= 30");
        Check(longCity.Title.EndsWith("…"), "chop sign long city title fitted with ellipsis");
        Check(longCity.Title.StartsWith("For Sale — San"), "chop sign long city keeps the For Sale — prefix and city start");
        EqStr(longCity.Subtitle, "Property sign · $480 dirty", "chop sign long city subtitle unchanged");

        // constants behind the sign
        EqStr(WorldLabelPresets.ChopShopSignTitle, "For Sale — Chop Shop", "ChopShopSignTitle const");
        EqStr(WorldLabelPresets.SignPrefix, "For Sale — ", "SignPrefix const");
        Check(WorldLabelPresets.ChopShopSignTitle == WorldLabelPresets.SignPrefix + WorldLabelPresets.ChopShopTitle, "ChopShopSignTitle == SignPrefix + ChopShopTitle");
        EqStr(WorldLabelPresets.ChopShopSignSubtitle, "Property sign · $480 dirty", "ChopShopSignSubtitle const");
        EqInt(WorldLabelPresets.ChopShopPriceDirty, 480, "ChopShopPriceDirty const");
        Check(WorldLabelPresets.ChopShopSign().Subtitle.IndexOf("$480", StringComparison.Ordinal) >= 0, "sign subtitle carries the $480 price");
    }

    private static void TestPresetsPrompts()
    {
        // §7 prompt overrides for the Leap 2 interactable copy-table fields
        EqStr(WorldLabelPresets.ConvoyBoardPrompt, "Open the convoy board", "ConvoyBoardPrompt const (promptDispatch)");
        EqStr(WorldLabelPresets.MarketBoardPrompt, "Read the market board", "MarketBoardPrompt const (prompt)");
        EqStr(WorldLabelPresets.WiretapPromptPlace, "Plant a wiretap", "WiretapPromptPlace const (promptPlace)");
        EqStr(WorldLabelPresets.WiretapPromptActive, "Check the wiretap", "WiretapPromptActive const (promptActive)");
        EqStr(WorldLabelPresets.LabBenchPromptUpgrade, "Upgrade the lab", "LabBenchPromptUpgrade const (promptUpgrade)");
        EqStr(WorldLabelPresets.LabBenchPromptMaxed, "Lab at max level — Level {level}", "LabBenchPromptMaxed template (promptMaxed)");
        EqStr(WorldLabelPresets.CivicDeskPromptBribe, "Court the {name}", "CivicDeskPromptBribe template (promptBribe)");
        EqStr(WorldLabelPresets.CivicDeskPromptInPocket, "{name} in your pocket — {favor}", "CivicDeskPromptInPocket template (promptInPocket)");
        EqStr(WorldLabelPresets.WarRoomPrompt, "Open the War Room", "WarRoomPrompt const");
        EqStr(WorldLabelPresets.ChopBenchPrompt, "Play the Chop Bench", "ChopBenchPrompt const");
        EqStr(WorldLabelPresets.ChopShopPromptBuy, "Buy Chop Shop — $480 dirty", "ChopShopPromptBuy const");
        EqStr(WorldLabelPresets.ChopShopPromptOwned, "Chop Shop — yours", "ChopShopPromptOwned const");
        EqStr(WorldLabelPresets.WeighStationPrompt, "Face the inspection", "WeighStationPrompt const");

        // every non-template prompt fits a 36-char pill unchanged
        string[] prompts =
        {
            WorldLabelPresets.ConvoyBoardPrompt, WorldLabelPresets.MarketBoardPrompt, WorldLabelPresets.WiretapPromptPlace, WorldLabelPresets.WiretapPromptActive,
            WorldLabelPresets.LabBenchPromptUpgrade, WorldLabelPresets.WarRoomPrompt, WorldLabelPresets.ChopBenchPrompt, WorldLabelPresets.ChopShopPromptBuy,
            WorldLabelPresets.ChopShopPromptOwned, WorldLabelPresets.WeighStationPrompt
        };
        bool allFit = true;
        for (int i = 0; i < prompts.Length; i++)
        {
            string line = WorldLabelFit.Pill("E", prompts[i]);
            if (line != "[E] " + prompts[i]) allFit = false;
            if (line.Length > WorldLabelFit.PillMaxChars) allFit = false;
        }
        Check(allFit, "all non-template prompt constants fit '[E] ' + prompt within 36 unchanged");
        EqStr(WorldLabelFit.Pill("E", WorldLabelPresets.ConvoyBoardPrompt), "[E] Open the convoy board", "pill: [E] Open the convoy board");
        EqInt(WorldLabelFit.Pill("E", WorldLabelPresets.ConvoyBoardPrompt).Length, 25, "pill: convoy prompt is 25 chars");
        EqStr(WorldLabelFit.Pill("E", WorldLabelPresets.MarketBoardPrompt), "[E] Read the market board", "pill: [E] Read the market board");
        EqStr(WorldLabelFit.Pill("E", WorldLabelPresets.ChopShopPromptBuy), "[E] Buy Chop Shop — $480 dirty", "pill: chop shop buy line is 30 chars");
        EqInt(WorldLabelFit.Pill("E", WorldLabelPresets.ChopShopPromptBuy).Length, 30, "pill: chop shop buy line length 30");
        EqStr(WorldLabelFit.Pill("E", WorldLabelPresets.WeighStationPrompt), "[E] Face the inspection", "pill: weigh station prompt");

        // templates filled with the worst-case §7 examples still fit 36
        EqStr(WorldLabelFit.Pill("E", "Court the Union Boss"), "[E] Court the Union Boss", "pill: filled Court the {name} (Union Boss)");
        EqStr(WorldLabelFit.Pill("E", "Union Boss in your pocket — 50"), "[E] Union Boss in your pocket — 50", "pill: filled in-pocket template with Union Boss / 50 (34)");
        EqInt(WorldLabelFit.Pill("E", "Union Boss in your pocket — 50").Length, 34, "pill: in-pocket worst case is 34 <= 36");
        EqStr(WorldLabelFit.Pill("E", "Lab at max level — Level 3"), "[E] Lab at max level — Level 3", "pill: filled LabBenchPromptMaxed with level 3");
        EqInt(WorldLabelFit.Pill("E", "Lab at max level — Level 3").Length, 30, "pill: lab maxed line is 30 chars (<= 36)");
        EqInt(WorldLabelFit.Pill("E", "Lab at max level — Level 12").Length, 31, "pill: lab maxed line with a two-digit level is 31 chars (<= 36)");
        EqStr(WorldLabelFit.Pill("E", "Court the Sheriff"), "[E] Court the Sheriff", "pill: filled Court the Sheriff");
    }

    // ==================================================================================== WorldLabelPresets — L8–L10 (Leap 3, spec §8)

    private static readonly string[] L8NemesisIds = { "nem_01", "nem_02", "nem_03", "nem_04", "nem_05", "nem_06" };

    // Canonical = the seeded Core Nemesis data (Data/Core/Nemeses/Nem01..06.asset, CoreDataSeeder.cs SetNemesis,
    // Resources/Characters/nemeses.json): Don Marchetti kingpin/skimmer/Ashford; Sylvia Vane fixer/grudge_keeper/city_b
    // (Red Mesa); Big Earl butcher/snitch/Millport; The Ghost ghost/coup_plotter/st_jude (St. Jude); Warden Kroll
    // warden/kingmaker/Timberline; Heiress Calloway heiress/cold_blooded/new_york (New York).
    private static readonly string[] L8NemesisSubtitles = {
        "Don Marchetti · Ashford · Skimmer",
        "Sylvia Vane · Red Mesa · Grudge Keeper",
        "Big Earl · Millport · Snitch",
        "The Ghost · St. Jude · Coup Plotter",
        "Warden Kroll · Timberline · Kingmaker",
        "Heiress Calloway · New York · Cold Blooded",
    };

    private static readonly string[] L8NemesisArchetypes = { "kingpin", "fixer", "butcher", "ghost", "warden", "heiress" };

    private static readonly string[] L8EvidenceIds = { "ev_01", "ev_02", "ev_03", "ev_04", "ev_05", "ev_06", "ev_07", "ev_08", "ev_09", "ev_10" };

    // Core canonical: CaseFileRules.Labels ("wiretap transcript" ... "booking sheet") + BalanceConfig.evidenceWeights
    // {3,2,2,3,2,2,2,2,1,1} (sum 20). Subtitle = "<label, first letter capitalised> · weight N".
    private static readonly string[] L8EvidenceSubtitles = {
        "Wiretap transcript · weight 3",
        "Undercover buyer · weight 2",
        "Convoy manifest · weight 2",
        "Informant statement · weight 3",
        "Shell ledger · weight 2",
        "Bribe receipts · weight 2",
        "RICO seizure record · weight 2",
        "Coup witness statement · weight 2",
        "Sit-down witness · weight 1",
        "Booking sheet · weight 1",
    };

    private static readonly int[] L8EvidenceWeights = { 3, 2, 2, 3, 2, 2, 2, 2, 1, 1 };

    /// <summary>CheckPreset plus the §8 title rule (title &lt;= 16 chars) that every L8–L10 title keeps.</summary>
    private static void CheckPreset8(WorldLabelPresets.Copy c, string wantTitle, string wantSubtitle, string what)
    {
        CheckPreset(c, wantTitle, wantSubtitle, what);
        Check(c.Title.Length <= 16, what + ": §8 title <= 16");
    }

    private static void TestL8FixedPresets()
    {
        CheckPreset8(WorldLabelPresets.SitDownBooth, "Sit-Down Booth", "Talk it out · or don't", "L8 SitDownBooth");
        CheckPreset8(WorldLabelPresets.ShellOffice, "Shell Office", "Paper companies, clean money", "L8 ShellOffice");
        CheckPreset8(WorldLabelPresets.CashDrop, "Cash Drop", "Shell laundry · Tier II capacity", "L8 CashDrop");
        CheckPreset8(WorldLabelPresets.CaseFileBoard, "Case File Board", "Known evidence · 3 of 10 · weight 7/20", "L8 CaseFileBoard");
        CheckPreset8(WorldLabelPresets.NoticeBoard, "Notice Board", "Side work, odd jobs, small wars", "L8 NoticeBoard");
        CheckPreset8(WorldLabelPresets.NewYorkGate, "New York Gate", "The old neighborhood — Act IV", "L8 NewYorkGate");
        CheckPreset8(WorldLabelPresets.CommissionPhone, "Commission Phone", "The East Coast wants its cut", "L8 CommissionPhone");
        CheckPreset8(WorldLabelPresets.ModTerminal, "Mod Terminal", "Loaded overrides from Mods/", "L8 ModTerminal");

        // §8 raw copy constants match the fitted Copy for the static labels (all within caps)
        EqStr(WorldLabelPresets.SitDownBoothTitle, "Sit-Down Booth", "raw SitDownBoothTitle");
        EqStr(WorldLabelPresets.SitDownBoothSubtitle, "Talk it out · or don't", "raw SitDownBoothSubtitle");
        EqStr(WorldLabelPresets.ShellOfficeTitle, "Shell Office", "raw ShellOfficeTitle");
        EqStr(WorldLabelPresets.ShellOfficeSubtitle, "Paper companies, clean money", "raw ShellOfficeSubtitle");
        EqStr(WorldLabelPresets.CashDropTitle, "Cash Drop", "raw CashDropTitle");
        EqStr(WorldLabelPresets.CashDropSubtitle, "Shell laundry · Tier II capacity", "raw CashDropSubtitle");
        EqStr(WorldLabelPresets.CaseFileBoardTitle, "Case File Board", "raw CaseFileBoardTitle");
        EqStr(WorldLabelPresets.CaseFileBoardSubtitle, "Known evidence · 3 of 10 · weight 7/20", "raw CaseFileBoardSubtitle (weight-based)");
        EqStr(WorldLabelPresets.NoticeBoardTitle, "Notice Board", "raw NoticeBoardTitle");
        EqStr(WorldLabelPresets.NoticeBoardSubtitle, "Side work, odd jobs, small wars", "raw NoticeBoardSubtitle");
        EqStr(WorldLabelPresets.NewYorkGateTitle, "New York Gate", "raw NewYorkGateTitle");
        EqStr(WorldLabelPresets.NewYorkGateSubtitle, "The old neighborhood — Act IV", "raw NewYorkGateSubtitle");
        EqStr(WorldLabelPresets.CommissionPhoneTitle, "Commission Phone", "raw CommissionPhoneTitle");
        EqStr(WorldLabelPresets.CommissionPhoneSubtitle, "The East Coast wants its cut", "raw CommissionPhoneSubtitle");
        EqStr(WorldLabelPresets.ModTerminalTitle, "Mod Terminal", "raw ModTerminalTitle");
        EqStr(WorldLabelPresets.ModTerminalSubtitle, "Loaded overrides from Mods/", "raw ModTerminalSubtitle");

        // Case File Board: weight-based (Core RICO case weight 0..20; thresholds lawTierRicoCaseWeight 12, caseWeightFallThreshold 18)
        EqInt(WorldLabelPresets.CaseFileBoard.Subtitle.Length, 38, "L8 CaseFileBoard example subtitle is 38 chars");
        EqInt(WorldLabelPresets.CaseFileWeightTotal, 20, "L8 CaseFileWeightTotal const 20");
        Check(WorldLabelPresets.CaseFileBoardSubtitle.IndexOf("%") < 0 && WorldLabelPresets.CaseFileBoardSubtitleTemplate.IndexOf("%") < 0, "L8 CaseFileBoard copy is weight-based, no percent sign");
        EqStr(WorldLabelPresets.CaseFileBoardSubtitleTemplate, "Known evidence · {known} of {total} · weight {weight}/20", "L8 CaseFileBoard subtitle template (weight)");
        // filled template corners: known 0..10, total 10, weight 0..20 - every combination fits 44 untrimmed
        string c0 = "Known evidence · 0 of 10 · weight 0/20";
        string cWorst = "Known evidence · 10 of 10 · weight 20/20";
        string cMid = "Known evidence · 3 of 10 · weight 7/20";
        EqInt(c0.Length, 38, "CaseFileBoard filled template (0/10, 0/20) is 38");
        EqInt(cMid.Length, 38, "CaseFileBoard filled template (3/10, 7/20) is 38");
        EqInt(cWorst.Length, 40, "CaseFileBoard filled template worst case (10/10, 20/20) is 40");
        Check(WorldLabelFit.Fits(c0, 44) && WorldLabelFit.Fits(cMid, 44) && WorldLabelFit.Fits(cWorst, 44), "CaseFileBoard filled template fits 44 in every corner");
        EqStr(WorldLabelFit.Subtitle(cWorst), cWorst, "CaseFileBoard worst case unchanged by WorldLabelFit.Subtitle");
        EqStr(WorldLabelFit.Subtitle("Known evidence · 5 of 10 · weight 12/20"), "Known evidence · 5 of 10 · weight 12/20", "CaseFileBoard two-digit weight (12/20) fits 44 unchanged");
        EqInt(WorldLabelPresets.CommissionPhone.Title.Length, 16, "L8 CommissionPhone title is exactly 16");
        EqStr(WorldLabelPresets.ShellOfficeSubtitleFormed, "2 of 4 shells formed", "L8 ShellOffice formed state copy");
        EqStr(WorldLabelPresets.CashDropSubtitleNoShell, "No shell formed yet", "L8 CashDrop no-shell state copy");
        Check(WorldLabelFit.Fits(WorldLabelPresets.ShellOfficeSubtitleFormed, 44), "L8 ShellOffice formed state fits 44");

        // §8 state templates (braces mark owning-component tokens; the example values above fit the caps)
        EqStr(WorldLabelPresets.ShellOfficeSubtitleFormedTemplate, "{formed} of {total} shells formed", "L8 ShellOffice formed template");
        EqStr(WorldLabelPresets.EvidenceStateKnown, "Known", "L8 EvidenceStateKnown");
        EqStr(WorldLabelPresets.EvidenceStateDismissed, "Dismissed", "L8 EvidenceStateDismissed");

        // every raw §8 title / static subtitle constant is non-empty and inside the enforced caps
        string[] titles = { WorldLabelPresets.RivalTableTitle, WorldLabelPresets.SitDownBoothTitle, WorldLabelPresets.ShellOfficeTitle, WorldLabelPresets.CashDropTitle,
            WorldLabelPresets.CaseFileBoardTitle, WorldLabelPresets.EvidenceTitle, WorldLabelPresets.NoticeBoardTitle, WorldLabelPresets.NewYorkGateTitle,
            WorldLabelPresets.CommissionPhoneTitle, WorldLabelPresets.ModTerminalTitle };
        bool titlesOk = true;
        for (int i = 0; i < titles.Length; i++)
        {
            if (string.IsNullOrEmpty(titles[i])) titlesOk = false;
            if (!WorldLabelFit.Fits(titles[i], 16)) titlesOk = false;      // §8 title rule
            if (!WorldLabelFit.Fits(titles[i], WorldLabelFit.TitleMaxChars)) titlesOk = false;
        }
        Check(titlesOk, "L8: all 10 §8 titles non-empty and <= 16 (<= 30 enforced cap)");
        EqInt(titles.Length, 10, "L8: 10 §8 title constants");

        string[] subtitles = { WorldLabelPresets.SitDownBoothSubtitle, WorldLabelPresets.ShellOfficeSubtitle, WorldLabelPresets.ShellOfficeSubtitleFormed,
            WorldLabelPresets.CashDropSubtitle, WorldLabelPresets.CashDropSubtitleNoShell, WorldLabelPresets.CaseFileBoardSubtitle,
            WorldLabelPresets.NoticeBoardSubtitle, WorldLabelPresets.NewYorkGateSubtitle, WorldLabelPresets.CommissionPhoneSubtitle, WorldLabelPresets.ModTerminalSubtitle,
            WorldLabelPresets.RivalTableSubtitleRequested, WorldLabelPresets.RivalTablePromptSitDown, WorldLabelPresets.RivalTablePromptAtWar,
            WorldLabelPresets.ShellOfficePromptOpen, WorldLabelPresets.CashDropPromptLaunder, WorldLabelPresets.CashDropPromptNoShell,
            WorldLabelPresets.CaseFileBoardPromptRead, WorldLabelPresets.EvidencePromptWork, WorldLabelPresets.EvidencePromptDismissed,
            WorldLabelPresets.NoticeBoardPromptCheck, WorldLabelPresets.NewYorkGatePromptFly, WorldLabelPresets.CommissionPhonePromptAnswer,
            WorldLabelPresets.ModTerminalPromptView };
        bool subsOk = true;
        for (int i = 0; i < subtitles.Length; i++)
        {
            if (string.IsNullOrEmpty(subtitles[i])) subsOk = false;
            if (!WorldLabelFit.Fits(subtitles[i], 44)) subsOk = false;
        }
        Check(subsOk, "L8: all §8 static subtitle/state/prompt constants non-empty and <= 44");
    }

    private static void TestL8RivalTable()
    {
        // the six nemeses: id -> §8 subtitle pattern "<Boss> · <City> · <Trait>" (level8-10-syndicate.md §1)
        for (int i = 0; i < 6; i++)
        {
            string id = L8NemesisIds[i];
            string sub = L8NemesisSubtitles[i];
            int n = i + 1;
            CheckPreset8(WorldLabelPresets.RivalTable(id), "Rival's Table", sub, "L8 RivalTable(" + id + ")");
            CheckPreset8(WorldLabelPresets.RivalTable(n), "Rival's Table", sub, "L8 RivalTable(" + n + ")");
            CheckPreset8(WorldLabelPresets.RivalTable(L8NemesisArchetypes[i]), "Rival's Table", sub, "L8 RivalTable archetype " + L8NemesisArchetypes[i]);
            Check(WorldLabelPresets.IsKnownNemesis(id), "L8 IsKnownNemesis " + id);
            Check(WorldLabelPresets.IsKnownNemesis(L8NemesisArchetypes[i]), "L8 IsKnownNemesis archetype " + L8NemesisArchetypes[i]);
            Check(WorldLabelPresets.RivalTable(id).Subtitle.Split('·').Length == 3, "L8 RivalTable " + id + " has Boss · City · Trait (two separators)");
            Check(WorldLabelPresets.RivalTable(id).Subtitle.Length <= 44, "L8 RivalTable " + id + " subtitle <= 44");
            Check(WorldLabelPresets.RivalTable(id).Title.Length <= 16, "L8 RivalTable " + id + " title <= 16");
        }
        EqStr(WorldLabelPresets.RivalTable(1).Subtitle, "Don Marchetti · Ashford · Skimmer", "L8 nem_01 Don Marchetti Ashford Skimmer (kingpin)");
        EqStr(WorldLabelPresets.RivalTable(2).Subtitle, "Sylvia Vane · Red Mesa · Grudge Keeper", "L8 nem_02 Sylvia Vane Red Mesa Grudge Keeper (fixer)");
        EqStr(WorldLabelPresets.RivalTable(3).Subtitle, "Big Earl · Millport · Snitch", "L8 nem_03 Big Earl Millport Snitch (butcher)");
        EqStr(WorldLabelPresets.RivalTable(4).Subtitle, "The Ghost · St. Jude · Coup Plotter", "L8 nem_04 The Ghost St. Jude Coup Plotter (ghost)");
        EqStr(WorldLabelPresets.RivalTable(5).Subtitle, "Warden Kroll · Timberline · Kingmaker", "L8 nem_05 Warden Kroll Timberline Kingmaker (warden)");
        EqStr(WorldLabelPresets.RivalTable(6).Subtitle, "Heiress Calloway · New York · Cold Blooded", "L8 nem_06 Heiress Calloway New York Cold Blooded (heiress)");
        // archetype aliases follow the canonical nem_01..06 order (kingpin=1, fixer=2, butcher=3, ghost=4, warden=5, heiress=6)
        EqStr(WorldLabelPresets.RivalTable("kingpin").Subtitle, "Don Marchetti · Ashford · Skimmer", "L8 archetype kingpin -> nem_01");
        EqStr(WorldLabelPresets.RivalTable("fixer").Subtitle, "Sylvia Vane · Red Mesa · Grudge Keeper", "L8 archetype fixer -> nem_02");
        EqStr(WorldLabelPresets.RivalTable("butcher").Subtitle, "Big Earl · Millport · Snitch", "L8 archetype butcher -> nem_03");
        EqStr(WorldLabelPresets.RivalTable("ghost").Subtitle, "The Ghost · St. Jude · Coup Plotter", "L8 archetype ghost -> nem_04");
        EqStr(WorldLabelPresets.RivalTable("warden").Subtitle, "Warden Kroll · Timberline · Kingmaker", "L8 archetype warden -> nem_05");
        EqStr(WorldLabelPresets.RivalTable("heiress").Subtitle, "Heiress Calloway · New York · Cold Blooded", "L8 archetype heiress -> nem_06");
        EqStr(WorldLabelPresets.RivalTableTitle, "Rival's Table", "raw RivalTableTitle");
        EqInt(WorldLabelPresets.RivalTableTitle.Length, 13, "Rival's Table title is 13 chars (<= 16)");
        EqStr(WorldLabelPresets.RivalTableSubtitleRequested, "Sit-Down requested", "raw RivalTableSubtitleRequested");
        EqStr(WorldLabelPresets.RivalTableFallbackSubtitle, "Unknown rival", "raw RivalTableFallbackSubtitle");
        EqStr(WorldLabelPresets.Nem01Subtitle, "Don Marchetti · Ashford · Skimmer", "raw Nem01Subtitle");
        EqStr(WorldLabelPresets.Nem02Subtitle, "Sylvia Vane · Red Mesa · Grudge Keeper", "raw Nem02Subtitle");
        EqStr(WorldLabelPresets.Nem03Subtitle, "Big Earl · Millport · Snitch", "raw Nem03Subtitle");
        EqStr(WorldLabelPresets.Nem04Subtitle, "The Ghost · St. Jude · Coup Plotter", "raw Nem04Subtitle");
        EqStr(WorldLabelPresets.Nem05Subtitle, "Warden Kroll · Timberline · Kingmaker", "raw Nem05Subtitle");
        EqStr(WorldLabelPresets.Nem06Subtitle, "Heiress Calloway · New York · Cold Blooded", "raw Nem06Subtitle");
        Check(WorldLabelPresets.RivalTable(1).Subtitle == WorldLabelPresets.Nem01Subtitle && WorldLabelPresets.RivalTable("nem_06").Subtitle == WorldLabelPresets.Nem06Subtitle,
            "L8 RivalTable subtitles equal the raw NemXXSubtitle constants");

        // lengths: all <= 44, distinct
        int[] expectedLengths = { 33, 38, 28, 35, 37, 42 };
        bool lenOk = true, distinct = true;
        for (int i = 0; i < 6; i++)
        {
            if (WorldLabelPresets.RivalTable(i + 1).Subtitle.Length != expectedLengths[i]) lenOk = false;
            for (int j = i + 1; j < 6; j++)
                if (L8NemesisSubtitles[i] == L8NemesisSubtitles[j]) distinct = false;
        }
        Check(lenOk, "L8 nemesis subtitle lengths are 33/38/28/35/37/42");
        EqInt(WorldLabelPresets.RivalTable(6).Subtitle.Length, 42, "L8 nem_06 subtitle is 42 chars (closest to the 44 cap)");
        Check(WorldLabelPresets.RivalTable(6).Subtitle.Length <= 44 && !WorldLabelPresets.RivalTable(6).Subtitle.EndsWith("…"), "L8 nem_06 fits 44 whole (no ellipsis)");
        Check(distinct, "L8 nemesis subtitles are distinct");

        // id list
        string[] ids = WorldLabelPresets.NemesisIds();
        EqInt(ids.Length, 6, "L8 NemesisIds: 6 ids");
        EqInt(WorldLabelPresets.NemesisCount, 6, "L8 NemesisCount const");
        bool idsOk = true;
        for (int i = 0; i < 6; i++) if (ids[i] != L8NemesisIds[i]) idsOk = false;
        Check(idsOk, "L8 NemesisIds order nem_01..nem_06");
        ids[0] = "mutated";
        EqStr(WorldLabelPresets.NemesisIds()[0], "nem_01", "L8 NemesisIds returns a fresh array");

        // case / whitespace tolerant
        CheckPreset8(WorldLabelPresets.RivalTable("  NEM_03  "), "Rival's Table", "Big Earl · Millport · Snitch", "L8 RivalTable('  NEM_03  ')");
        CheckPreset8(WorldLabelPresets.RivalTable("Kingpin"), "Rival's Table", "Don Marchetti · Ashford · Skimmer", "L8 RivalTable('Kingpin')");

        // §8 state: Sit-Down requested replaces the subtitle
        CheckPreset8(WorldLabelPresets.RivalTable("nem_01", true), "Rival's Table", "Sit-Down requested", "L8 RivalTable nem_01 requested");
        CheckPreset8(WorldLabelPresets.RivalTable(6, true), "Rival's Table", "Sit-Down requested", "L8 RivalTable(6) requested");

        // unknown / null / empty / out-of-range -> safe fallback ("Rival's Table" / "Unknown rival")
        string[] bad = { "nem_00", "nem_07", "nem_1", "nem_10", "kingpinn", "tull", "", "   " };
        for (int i = 0; i < bad.Length; i++)
            CheckPreset8(WorldLabelPresets.RivalTable(bad[i]), "Rival's Table", "Unknown rival", "L8 RivalTable fallback '" + bad[i] + "'");
        CheckPreset8(WorldLabelPresets.RivalTable((string)null), "Rival's Table", "Unknown rival", "L8 RivalTable(null)");
        CheckPreset8(WorldLabelPresets.RivalTable(0), "Rival's Table", "Unknown rival", "L8 RivalTable(0) fallback");
        CheckPreset8(WorldLabelPresets.RivalTable(-1), "Rival's Table", "Unknown rival", "L8 RivalTable(-1) fallback");
        CheckPreset8(WorldLabelPresets.RivalTable(7), "Rival's Table", "Unknown rival", "L8 RivalTable(7) fallback");
        CheckPreset8(WorldLabelPresets.RivalTable("nem_07", true), "Rival's Table", "Sit-Down requested", "L8 RivalTable unknown + requested keeps the state copy");
        Check(!WorldLabelPresets.IsKnownNemesis("nem_07"), "L8 IsKnownNemesis false for nem_07");
        Check(!WorldLabelPresets.IsKnownNemesis("tull"), "L8 IsKnownNemesis false for 'tull'");
        Check(!WorldLabelPresets.IsKnownNemesis(null), "L8 IsKnownNemesis false for null");
        Check(!WorldLabelPresets.IsKnownNemesis(""), "L8 IsKnownNemesis false for empty");
    }

    private static void TestL8Evidence()
    {
        int weightSum = 0;
        for (int i = 0; i < L8EvidenceWeights.Length; i++) weightSum += L8EvidenceWeights[i];
        EqInt(weightSum, 20, "L8 evidence weights sum to 20 (Core evidenceWeights {3,2,2,3,2,2,2,2,1,1})");
        EqInt(WorldLabelPresets.EvidenceWeightTotal, 20, "L8 EvidenceWeightTotal const 20");

        for (int i = 0; i < 10; i++)
        {
            string id = L8EvidenceIds[i];
            string sub = L8EvidenceSubtitles[i];
            CheckPreset8(WorldLabelPresets.Evidence(id), "Evidence", sub, "L8 Evidence(" + id + ")");
            Check(WorldLabelPresets.IsKnownEvidence(id), "L8 IsKnownEvidence " + id);
            Check(WorldLabelPresets.Evidence(id).Subtitle.Length <= 36, "L8 Evidence " + id + " base subtitle <= 36");
            Check(WorldLabelPresets.Evidence(id).Subtitle.EndsWith("weight " + L8EvidenceWeights[i].ToString()), "L8 Evidence " + id + " ends with its Core weight " + L8EvidenceWeights[i]);
            // dismissed: "<label> · Dismissed" (weight dropped; the appended-weight form reached 45 on ev_08)
            string label = sub.Substring(0, sub.LastIndexOf(" · ", StringComparison.Ordinal));
            string dismissed = label + " · Dismissed";
            CheckPreset8(WorldLabelPresets.Evidence(id, true), "Evidence", dismissed, "L8 Evidence(" + id + ", dismissed)");
            Check(WorldLabelPresets.Evidence(id, true).Subtitle.Length <= 44, "L8 Evidence " + id + " dismissed subtitle <= 44");
            Check(WorldLabelPresets.Evidence(id, true).Subtitle.IndexOf("weight", StringComparison.Ordinal) < 0, "L8 Evidence " + id + " dismissed drops the weight");
        }
        // Core CaseFileRules.Labels + evidenceWeights, ev_01..ev_10
        EqStr(WorldLabelPresets.Evidence("ev_01").Subtitle, "Wiretap transcript · weight 3", "L8 ev_01 wiretap transcript weight 3");
        EqStr(WorldLabelPresets.Evidence("ev_02").Subtitle, "Undercover buyer · weight 2", "L8 ev_02 undercover buyer weight 2");
        EqStr(WorldLabelPresets.Evidence("ev_03").Subtitle, "Convoy manifest · weight 2", "L8 ev_03 convoy manifest weight 2");
        EqStr(WorldLabelPresets.Evidence("ev_04").Subtitle, "Informant statement · weight 3", "L8 ev_04 informant statement weight 3");
        EqStr(WorldLabelPresets.Evidence("ev_05").Subtitle, "Shell ledger · weight 2", "L8 ev_05 shell ledger weight 2");
        EqStr(WorldLabelPresets.Evidence("ev_06").Subtitle, "Bribe receipts · weight 2", "L8 ev_06 bribe receipts weight 2");
        EqStr(WorldLabelPresets.Evidence("ev_07").Subtitle, "RICO seizure record · weight 2", "L8 ev_07 RICO seizure record weight 2");
        EqStr(WorldLabelPresets.Evidence("ev_08").Subtitle, "Coup witness statement · weight 2", "L8 ev_08 coup witness statement weight 2");
        EqStr(WorldLabelPresets.Evidence("ev_09").Subtitle, "Sit-down witness · weight 1", "L8 ev_09 sit-down witness weight 1");
        EqStr(WorldLabelPresets.Evidence("ev_10").Subtitle, "Booking sheet · weight 1", "L8 ev_10 booking sheet weight 1");
        // dismissed (weight swapped for the state word)
        EqStr(WorldLabelPresets.Evidence("ev_01", true).Subtitle, "Wiretap transcript · Dismissed", "L8 ev_01 dismissed");
        EqStr(WorldLabelPresets.Evidence("ev_02", true).Subtitle, "Undercover buyer · Dismissed", "L8 ev_02 dismissed");
        EqStr(WorldLabelPresets.Evidence("ev_03", true).Subtitle, "Convoy manifest · Dismissed", "L8 ev_03 dismissed");
        EqStr(WorldLabelPresets.Evidence("ev_04", true).Subtitle, "Informant statement · Dismissed", "L8 ev_04 dismissed");
        EqStr(WorldLabelPresets.Evidence("ev_05", true).Subtitle, "Shell ledger · Dismissed", "L8 ev_05 dismissed");
        EqStr(WorldLabelPresets.Evidence("ev_06", true).Subtitle, "Bribe receipts · Dismissed", "L8 ev_06 dismissed");
        EqStr(WorldLabelPresets.Evidence("ev_07", true).Subtitle, "RICO seizure record · Dismissed", "L8 ev_07 dismissed");
        EqStr(WorldLabelPresets.Evidence("ev_08", true).Subtitle, "Coup witness statement · Dismissed", "L8 ev_08 dismissed");
        EqStr(WorldLabelPresets.Evidence("ev_09", true).Subtitle, "Sit-down witness · Dismissed", "L8 ev_09 dismissed");
        EqStr(WorldLabelPresets.Evidence("ev_10", true).Subtitle, "Booking sheet · Dismissed", "L8 ev_10 dismissed");
        EqInt(WorldLabelPresets.Evidence("ev_08", true).Subtitle.Length, 34, "L8 ev_08 dismissed is 34 chars (longest dismissed line; was 45 with the weight kept)");
        Check(WorldLabelFit.Fits("Coup witness statement · weight 2 · Dismissed", 44) == false, "L8 the old weight + Dismissed form would have overflowed 44 (45)");
        EqInt(WorldLabelPresets.Evidence("ev_08").Subtitle.Length, 33, "L8 ev_08 base subtitle is the longest at 33 chars");
        EqInt(WorldLabelPresets.Evidence("ev_05").Subtitle.Length, 23, "L8 ev_05 base subtitle is the shortest at 23 chars");
        EqStr(WorldLabelPresets.EvidenceTitle, "Evidence", "raw EvidenceTitle");
        EqStr(WorldLabelPresets.EvidenceFallbackSubtitle, "Unknown evidence", "raw EvidenceFallbackSubtitle");
        EqStr(WorldLabelPresets.Ev01Subtitle, "Wiretap transcript · weight 3", "raw Ev01Subtitle");
        EqStr(WorldLabelPresets.Ev02Subtitle, "Undercover buyer · weight 2", "raw Ev02Subtitle");
        EqStr(WorldLabelPresets.Ev03Subtitle, "Convoy manifest · weight 2", "raw Ev03Subtitle");
        EqStr(WorldLabelPresets.Ev04Subtitle, "Informant statement · weight 3", "raw Ev04Subtitle");
        EqStr(WorldLabelPresets.Ev05Subtitle, "Shell ledger · weight 2", "raw Ev05Subtitle");
        EqStr(WorldLabelPresets.Ev06Subtitle, "Bribe receipts · weight 2", "raw Ev06Subtitle");
        EqStr(WorldLabelPresets.Ev07Subtitle, "RICO seizure record · weight 2", "raw Ev07Subtitle");
        EqStr(WorldLabelPresets.Ev08Subtitle, "Coup witness statement · weight 2", "raw Ev08Subtitle");
        EqStr(WorldLabelPresets.Ev09Subtitle, "Sit-down witness · weight 1", "raw Ev09Subtitle");
        EqStr(WorldLabelPresets.Ev10Subtitle, "Booking sheet · weight 1", "raw Ev10Subtitle");
        Check(WorldLabelPresets.Evidence("ev_10").Subtitle == WorldLabelPresets.Ev10Subtitle, "L8 Evidence(ev_10) == Ev10Subtitle");
        Check(WorldLabelPresets.Evidence("ev_07").Subtitle == WorldLabelPresets.Ev07Subtitle, "L8 Evidence(ev_07) == Ev07Subtitle");
        EqInt(WorldLabelPresets.EvidenceNodeCount, 10, "L8 EvidenceNodeCount const");

        // id list ev_01..ev_10, fresh array
        string[] ids = WorldLabelPresets.EvidenceNodeIds();
        EqInt(ids.Length, 10, "L8 EvidenceNodeIds: 10 ids");
        bool idsOk = true;
        for (int i = 0; i < 10; i++) if (ids[i] != L8EvidenceIds[i]) idsOk = false;
        Check(idsOk, "L8 EvidenceNodeIds order ev_01..ev_10");
        ids[0] = "mutated";
        EqStr(WorldLabelPresets.EvidenceNodeIds()[0], "ev_01", "L8 EvidenceNodeIds returns a fresh array");

        // case / whitespace tolerant
        CheckPreset8(WorldLabelPresets.Evidence("  EV_05 "), "Evidence", "Shell ledger · weight 2", "L8 Evidence('  EV_05 ')");

        // unknown / null / empty -> fallback (dismissed flag does not leak into the fallback)
        string[] bad = { "ev_00", "ev_11", "ev_1", "ev_010", "ev_99", "", "   " };
        for (int i = 0; i < bad.Length; i++)
        {
            CheckPreset8(WorldLabelPresets.Evidence(bad[i]), "Evidence", "Unknown evidence", "L8 Evidence fallback '" + bad[i] + "'");
            CheckPreset8(WorldLabelPresets.Evidence(bad[i], true), "Evidence", "Unknown evidence", "L8 Evidence fallback dismissed '" + bad[i] + "'");
        }
        CheckPreset8(WorldLabelPresets.Evidence(null), "Evidence", "Unknown evidence", "L8 Evidence(null) fallback");
        CheckPreset8(WorldLabelPresets.Evidence(null, true), "Evidence", "Unknown evidence", "L8 Evidence(null, dismissed) fallback");
        Check(!WorldLabelPresets.IsKnownEvidence("ev_11"), "L8 IsKnownEvidence false for ev_11");
        Check(!WorldLabelPresets.IsKnownEvidence("ev_1"), "L8 IsKnownEvidence false for ev_1");
        Check(!WorldLabelPresets.IsKnownEvidence(null), "L8 IsKnownEvidence false for null");
        Check(!WorldLabelPresets.IsKnownEvidence(""), "L8 IsKnownEvidence false for empty");
    }

    private static void TestL8Prompts()
    {
        // §8 prompt copy constants (no "[E] " prefix — WorldLabelFit.Pill adds it)
        EqStr(WorldLabelPresets.RivalTablePromptSitDown, "Call a Sit-Down", "L8 RivalTablePromptSitDown");
        EqStr(WorldLabelPresets.RivalTablePromptAtWar, "Call a Sit-Down — at war", "L8 RivalTablePromptAtWar");
        EqStr(WorldLabelPresets.RivalTablePromptDefeated, "Empty table — {city} is yours", "L8 RivalTablePromptDefeated template");
        EqStr(WorldLabelPresets.SitDownBoothPromptTake, "Take the booth", "L8 SitDownBoothPromptTake");
        EqStr(WorldLabelPresets.SitDownBoothPromptFree, "The booth is free tonight", "L8 SitDownBoothPromptFree");
        EqStr(WorldLabelPresets.ShellOfficePromptOpen, "Open the shell office", "L8 ShellOfficePromptOpen");
        EqStr(WorldLabelPresets.CashDropPromptLaunder, "Launder cash", "L8 CashDropPromptLaunder");
        EqStr(WorldLabelPresets.CashDropPromptNoShell, "No shell — form a Corner Store", "L8 CashDropPromptNoShell");
        EqStr(WorldLabelPresets.CaseFileBoardPromptRead, "Read the case file", "L8 CaseFileBoardPromptRead");
        EqStr(WorldLabelPresets.EvidencePromptWork, "Work the evidence", "L8 EvidencePromptWork");
        EqStr(WorldLabelPresets.EvidencePromptDismissed, "Dismissed — sweep the tap", "L8 EvidencePromptDismissed");
        EqStr(WorldLabelPresets.NoticeBoardPromptCheck, "Check the notice board", "L8 NoticeBoardPromptCheck");
        EqStr(WorldLabelPresets.NoticeBoardPromptActive, "Notice board — {count} active", "L8 NoticeBoardPromptActive template");
        EqStr(WorldLabelPresets.NewYorkGatePromptFly, "Fly east — New York", "L8 NewYorkGatePromptFly");
        EqStr(WorldLabelPresets.NewYorkGatePromptLocked, "New York — requires Level {level}", "L8 NewYorkGatePromptLocked template");
        EqStr(WorldLabelPresets.CommissionPhonePromptAnswer, "Answer the Commission", "L8 CommissionPhonePromptAnswer");
        EqStr(WorldLabelPresets.ModTerminalPromptView, "View loaded mods", "L8 ModTerminalPromptView");
        EqStr(WorldLabelPresets.ModTerminalPromptNone, "View loaded mods — {count} loaded", "L8 ModTerminalPromptNone template");

        // every non-template prompt fits a 36-char pill unchanged
        string[] prompts =
        {
            WorldLabelPresets.RivalTablePromptSitDown, WorldLabelPresets.RivalTablePromptAtWar, WorldLabelPresets.SitDownBoothPromptTake,
            WorldLabelPresets.SitDownBoothPromptFree, WorldLabelPresets.ShellOfficePromptOpen, WorldLabelPresets.CashDropPromptLaunder,
            WorldLabelPresets.CashDropPromptNoShell, WorldLabelPresets.CaseFileBoardPromptRead, WorldLabelPresets.EvidencePromptWork,
            WorldLabelPresets.EvidencePromptDismissed, WorldLabelPresets.NoticeBoardPromptCheck, WorldLabelPresets.NewYorkGatePromptFly,
            WorldLabelPresets.CommissionPhonePromptAnswer, WorldLabelPresets.ModTerminalPromptView
        };
        bool allFit = true;
        for (int i = 0; i < prompts.Length; i++)
        {
            string line = WorldLabelFit.Pill("E", prompts[i]);
            if (line != "[E] " + prompts[i]) allFit = false;
            if (line.Length > WorldLabelFit.PillMaxChars) allFit = false;
        }
        Check(allFit, "L8: all 14 non-template prompts fit '[E] ' + prompt within 36 unchanged");
        EqInt(prompts.Length, 14, "L8: 14 non-template prompt constants");

        // exact §8 pill lines
        EqStr(WorldLabelFit.Pill("E", WorldLabelPresets.RivalTablePromptSitDown), "[E] Call a Sit-Down", "L8 pill Call a Sit-Down");
        EqStr(WorldLabelFit.Pill("E", WorldLabelPresets.RivalTablePromptAtWar), "[E] Call a Sit-Down — at war", "L8 pill at war (28)");
        EqInt(WorldLabelFit.Pill("E", WorldLabelPresets.RivalTablePromptAtWar).Length, 28, "L8 at-war pill length 28");
        EqStr(WorldLabelFit.Pill("E", WorldLabelPresets.SitDownBoothPromptFree), "[E] The booth is free tonight", "L8 pill booth free");
        EqStr(WorldLabelFit.Pill("E", WorldLabelPresets.CashDropPromptNoShell), "[E] No shell — form a Corner Store", "L8 pill no shell (34)");
        EqInt(WorldLabelFit.Pill("E", WorldLabelPresets.CashDropPromptNoShell).Length, 34, "L8 no-shell pill length 34");
        EqStr(WorldLabelFit.Pill("E", WorldLabelPresets.EvidencePromptDismissed), "[E] Dismissed — sweep the tap", "L8 pill dismissed evidence");
        EqStr(WorldLabelFit.Pill("E", WorldLabelPresets.NewYorkGatePromptFly), "[E] Fly east — New York", "L8 pill fly east");
        EqStr(WorldLabelFit.Pill("E", WorldLabelPresets.CommissionPhonePromptAnswer), "[E] Answer the Commission", "L8 pill answer the Commission");

        // templates filled with the §8 example values
        EqStr(WorldLabelFit.Pill("E", "Empty table — Red Mesa is yours"), "[E] Empty table — Red Mesa is yours", "L8 pill defeated Red Mesa (35)");
        EqInt(WorldLabelFit.Pill("E", "Empty table — Red Mesa is yours").Length, 35, "L8 defeated Red Mesa pill length 35");
        EqStr(WorldLabelFit.Pill("E", "Notice board — 2 active"), "[E] Notice board — 2 active", "L8 pill notice board 2 active");
        EqInt(WorldLabelFit.Pill("E", "Notice board — 2 active").Length, 27, "L8 notice board 2 active length 27");
        EqStr(WorldLabelFit.Pill("E", "New York — requires Level 8"), "[E] New York — requires Level 8", "L8 pill New York locked");
        EqInt(WorldLabelFit.Pill("E", "New York — requires Level 8").Length, 31, "L8 New York locked length 31");
        EqStr(WorldLabelFit.Pill("E", "View loaded mods — 0 loaded"), "[E] View loaded mods — 0 loaded", "L8 pill mods 0 loaded");
        EqInt(WorldLabelFit.Pill("E", "View loaded mods — 0 loaded").Length, 31, "L8 mods 0 loaded length 31");
        // a long city name in the defeated template is still bounded by the pill cap (never over 36)
        string caldera = WorldLabelFit.Pill("E", "Empty table — Caldera City is yours");
        Check(caldera.Length <= 36 && caldera.StartsWith("[E] Empty table"), "L8 defeated template with a long city stays <= 36");
        Check(caldera.EndsWith("…"), "L8 defeated template with a long city is ellipsized");
        Check(WorldLabelFit.Fits("Empty table — Red Mesa is yours", 44), "L8 defeated template example fits 44");
        Check(WorldLabelFit.Fits("Notice board — 2 active", 44), "L8 notice board example fits 44");
        Check(WorldLabelFit.Fits("New York — requires Level 8", 44), "L8 New York locked example fits 44");
        Check(WorldLabelFit.Fits("View loaded mods — 0 loaded", 44), "L8 mods example fits 44");
        Check(WorldLabelFit.Fits("2 of 4 shells formed", 44), "L8 shell formed example fits 44");
    }

    // ==================================================================================== WorldLabelPresets — Hands loop (Wave A)

    private static readonly string[] HandsKeyList =
    {
        "grow_tent", "shroom_chamber", "chem_station", "lab_oven", "shatter_bench", "soak_vat", "brick_press",
        "trash_collector", "trash_bag", "stash_locker", "storage_locker", "room_stash", "warehouse_stash", "trunk",
        "checkpoint", "your_car", "dealer_post"
    };

    private static void TestHandsPresets()
    {
        // (copy accessor, title, subtitle, prompt const) — copy from the Hands loop plan; titles <= 16, pills <= 36
        WorldLabelPresets.Copy[] copies =
        {
            WorldLabelPresets.GrowTent, WorldLabelPresets.ShroomChamber, WorldLabelPresets.ChemStation, WorldLabelPresets.LabOven,
            WorldLabelPresets.ShatterBench, WorldLabelPresets.SoakVat, WorldLabelPresets.BrickPress,
            WorldLabelPresets.TrashCollector, WorldLabelPresets.TrashBag, WorldLabelPresets.StashLocker, WorldLabelPresets.StorageLocker,
            WorldLabelPresets.RoomStash, WorldLabelPresets.WarehouseStash, WorldLabelPresets.Trunk,
            WorldLabelPresets.Checkpoint, WorldLabelPresets.YourCar, WorldLabelPresets.DealerPost
        };
        string[] titles =
        {
            "Grow Tent", "Shroom Chamber", "Chem Station", "Lab Oven", "Shatter Bench", "Soak Vat", "Brick Press",
            "Trash Collector", "Trash Bag", "Stash Locker", "Storage Locker", "Room Stash", "Warehouse Stash", "Trunk",
            "Checkpoint", "Your Car", "Dealer Post"
        };
        string[] subtitles =
        {
            "Water · feed · watch the light", "Mist · vent · flush", "Measure · mix · heat", "Bake · watch the gauge",
            "Scrape · shatter · brick", "Soak · strain · press", "Load · press · cure",
            "Bag it · recycle it · get paid", "Bag the waste", "Store · take · count", "Store what you can't carry",
            "Your room · limited space", "Big space · big rent", "In the car · small stash",
            "Troopers — bags and trunks", "Trunk · fuel · drive", "Assign a dealer route"
        };
        string[] prompts =
        {
            "Tend the Grow Tent", "Mist the Shroom Chamber", "Cook at the Chem Station", "Bake in the Lab Oven",
            "Work the Shatter Bench", "Soak at the Vat", "Press a Brick",
            "Recycle the trash", "Grab the trash bag", "Open the stash locker", "Open the storage locker",
            "Open your room stash", "Open the warehouse stash", "Open the trunk",
            "Stop at the checkpoint", "Get in your car", "Assign a dealer route"
        };
        EqInt(copies.Length, 17, "hands: 17 presets");
        EqInt(WorldLabelPresets.HandsPresetCount, 17, "hands: HandsPresetCount const 17");
        EqInt(titles.Length, 17, "hands: 17 title expectations");
        EqInt(subtitles.Length, 17, "hands: 17 subtitle expectations");
        EqInt(prompts.Length, 17, "hands: 17 prompt expectations");

        int maxTitle = 0, maxSubtitle = 0, maxPill = 0;
        for (int i = 0; i < copies.Length; i++)
        {
            string what = "hands[" + HandsKeyList[i] + "]";
            CheckPreset8(copies[i], titles[i], subtitles[i], what);
            CheckPreset8(WorldLabelPresets.Hands(HandsKeyList[i]), titles[i], subtitles[i], what + " via Hands(key)");
            Check(WorldLabelPresets.IsKnownHands(HandsKeyList[i]), what + ": IsKnownHands true");
            // prompt constant + pill fit (<= 36 including "[E] ")
            string line = WorldLabelFit.Pill("E", prompts[i]);
            EqStr(line, "[E] " + prompts[i], what + ": pill");
            Check(line.Length <= WorldLabelFit.PillMaxChars, what + ": pill <= 36");
            Check(!copies[i].Title.EndsWith("…") && !copies[i].Subtitle.EndsWith("…"), what + ": neither line is trimmed");
            if (copies[i].Title.Length > maxTitle) maxTitle = copies[i].Title.Length;
            if (copies[i].Subtitle.Length > maxSubtitle) maxSubtitle = copies[i].Subtitle.Length;
            if (line.Length > maxPill) maxPill = line.Length;
        }

        // raw constants match the Copy accessors (nothing trimmed by the fit)
        EqStr(WorldLabelPresets.GrowTentTitle, "Grow Tent", "raw GrowTentTitle");
        EqStr(WorldLabelPresets.GrowTentSubtitle, "Water · feed · watch the light", "raw GrowTentSubtitle");
        EqStr(WorldLabelPresets.GrowTentPrompt, "Tend the Grow Tent", "raw GrowTentPrompt");
        EqStr(WorldLabelPresets.ShroomChamberTitle, "Shroom Chamber", "raw ShroomChamberTitle");
        EqStr(WorldLabelPresets.ShroomChamberSubtitle, "Mist · vent · flush", "raw ShroomChamberSubtitle");
        EqStr(WorldLabelPresets.ShroomChamberPrompt, "Mist the Shroom Chamber", "raw ShroomChamberPrompt");
        EqStr(WorldLabelPresets.ChemStationTitle, "Chem Station", "raw ChemStationTitle");
        EqStr(WorldLabelPresets.ChemStationSubtitle, "Measure · mix · heat", "raw ChemStationSubtitle");
        EqStr(WorldLabelPresets.ChemStationPrompt, "Cook at the Chem Station", "raw ChemStationPrompt");
        EqStr(WorldLabelPresets.LabOvenTitle, "Lab Oven", "raw LabOvenTitle");
        EqStr(WorldLabelPresets.LabOvenSubtitle, "Bake · watch the gauge", "raw LabOvenSubtitle");
        EqStr(WorldLabelPresets.LabOvenPrompt, "Bake in the Lab Oven", "raw LabOvenPrompt");
        EqStr(WorldLabelPresets.ShatterBenchTitle, "Shatter Bench", "raw ShatterBenchTitle");
        EqStr(WorldLabelPresets.ShatterBenchSubtitle, "Scrape · shatter · brick", "raw ShatterBenchSubtitle");
        EqStr(WorldLabelPresets.ShatterBenchPrompt, "Work the Shatter Bench", "raw ShatterBenchPrompt");
        EqStr(WorldLabelPresets.SoakVatTitle, "Soak Vat", "raw SoakVatTitle");
        EqStr(WorldLabelPresets.SoakVatSubtitle, "Soak · strain · press", "raw SoakVatSubtitle");
        EqStr(WorldLabelPresets.SoakVatPrompt, "Soak at the Vat", "raw SoakVatPrompt");
        EqStr(WorldLabelPresets.BrickPressTitle, "Brick Press", "raw BrickPressTitle");
        EqStr(WorldLabelPresets.BrickPressSubtitle, "Load · press · cure", "raw BrickPressSubtitle");
        EqStr(WorldLabelPresets.BrickPressPrompt, "Press a Brick", "raw BrickPressPrompt");
        EqStr(WorldLabelPresets.TrashCollectorTitle, "Trash Collector", "raw TrashCollectorTitle");
        EqStr(WorldLabelPresets.TrashCollectorSubtitle, "Bag it · recycle it · get paid", "raw TrashCollectorSubtitle");
        EqStr(WorldLabelPresets.TrashCollectorPrompt, "Recycle the trash", "raw TrashCollectorPrompt");
        EqStr(WorldLabelPresets.TrashBagTitle, "Trash Bag", "raw TrashBagTitle");
        EqStr(WorldLabelPresets.TrashBagSubtitle, "Bag the waste", "raw TrashBagSubtitle");
        EqStr(WorldLabelPresets.TrashBagPrompt, "Grab the trash bag", "raw TrashBagPrompt");
        EqStr(WorldLabelPresets.StashLockerTitle, "Stash Locker", "raw StashLockerTitle");
        EqStr(WorldLabelPresets.StashLockerSubtitle, "Store · take · count", "raw StashLockerSubtitle");
        EqStr(WorldLabelPresets.StashLockerPrompt, "Open the stash locker", "raw StashLockerPrompt");
        EqStr(WorldLabelPresets.StorageLockerTitle, "Storage Locker", "raw StorageLockerTitle");
        EqStr(WorldLabelPresets.StorageLockerSubtitle, "Store what you can't carry", "raw StorageLockerSubtitle");
        EqStr(WorldLabelPresets.StorageLockerPrompt, "Open the storage locker", "raw StorageLockerPrompt");
        EqStr(WorldLabelPresets.RoomStashTitle, "Room Stash", "raw RoomStashTitle");
        EqStr(WorldLabelPresets.RoomStashSubtitle, "Your room · limited space", "raw RoomStashSubtitle");
        EqStr(WorldLabelPresets.RoomStashPrompt, "Open your room stash", "raw RoomStashPrompt");
        EqStr(WorldLabelPresets.WarehouseStashTitle, "Warehouse Stash", "raw WarehouseStashTitle");
        EqStr(WorldLabelPresets.WarehouseStashSubtitle, "Big space · big rent", "raw WarehouseStashSubtitle");
        EqStr(WorldLabelPresets.WarehouseStashPrompt, "Open the warehouse stash", "raw WarehouseStashPrompt");
        EqStr(WorldLabelPresets.TrunkTitle, "Trunk", "raw TrunkTitle");
        EqStr(WorldLabelPresets.TrunkSubtitle, "In the car · small stash", "raw TrunkSubtitle");
        EqStr(WorldLabelPresets.TrunkPrompt, "Open the trunk", "raw TrunkPrompt");
        EqStr(WorldLabelPresets.CheckpointTitle, "Checkpoint", "raw CheckpointTitle");
        EqStr(WorldLabelPresets.CheckpointSubtitle, "Troopers — bags and trunks", "raw CheckpointSubtitle");
        EqStr(WorldLabelPresets.CheckpointPrompt, "Stop at the checkpoint", "raw CheckpointPrompt");
        EqStr(WorldLabelPresets.YourCarTitle, "Your Car", "raw YourCarTitle");
        EqStr(WorldLabelPresets.YourCarSubtitle, "Trunk · fuel · drive", "raw YourCarSubtitle");
        EqStr(WorldLabelPresets.YourCarPrompt, "Get in your car", "raw YourCarPrompt");
        EqStr(WorldLabelPresets.DealerPostTitle, "Dealer Post", "raw DealerPostTitle");
        EqStr(WorldLabelPresets.DealerPostSubtitle, "Assign a dealer route", "raw DealerPostSubtitle");
        EqStr(WorldLabelPresets.DealerPostPrompt, "Assign a dealer route", "raw DealerPostPrompt");
        Check(WorldLabelPresets.GrowTent.Title == WorldLabelPresets.GrowTentTitle && WorldLabelPresets.DealerPost.Subtitle == WorldLabelPresets.DealerPostSubtitle, "hands: Copy accessors equal the raw constants (untrimmed)");

        // distinct titles, pairs and prompts
        bool distinctTitles = true, distinctPairs = true, distinctPrompts = true;
        for (int i = 0; i < titles.Length; i++)
        {
            for (int j = i + 1; j < titles.Length; j++)
            {
                if (titles[i] == titles[j]) distinctTitles = false;
                if (subtitles[i] == subtitles[j]) distinctPairs = false;
                if (prompts[i] == prompts[j]) distinctPrompts = false;
            }
        }
        Check(distinctTitles, "hands: 17 distinct titles");
        Check(distinctPairs, "hands: 17 distinct subtitles");
        Check(distinctPrompts, "hands: 17 distinct prompts");

        // caps: every title <= 16 (§ copy rule), every subtitle <= 44, every pill <= 36; record the section maxima
        EqInt(maxTitle, 15, "hands: longest title is 15 (Trash Collector / Warehouse Stash)");
        EqInt(maxSubtitle, 30, "hands: longest subtitle is 30 (Grow Tent / Trash Collector)");
        EqInt(maxPill, 28, "hands: longest pill is 28 (Chem Station / Warehouse Stash)");
        // exact-cap edges: a 16-char title in the same style lands exactly on the cap; an over-cap suffix is trimmed
        EqStr(WorldLabelFit.Title("Trash Collector Annex", 16), "Trash Collector…", "hands edge: 16-char title cap lands on the word boundary");
        EqInt(WorldLabelFit.Title("Trash Collector Annex", 16).Length, 16, "hands edge: 16-char result");
        Check(WorldLabelFit.Fits(WorldLabelPresets.WarehouseStashPrompt, 32) && WorldLabelFit.Pill("E", WorldLabelPresets.WarehouseStashPrompt).Length == 28, "hands edge: prompt fits the 32-char label budget of the 36 pill");
        Check(WorldLabelFit.Fits(WorldLabelPresets.TrashCollectorSubtitle, 44) && !WorldLabelFit.Fits("Bag it · recycle it · get paid today", 30), "hands edge: subtitle 30 fits 44; a longer variant exceeds 30");
        Check(WorldLabelFit.Fits(WorldLabelPresets.CheckpointSubtitle, 44), "hands edge: Checkpoint subtitle (em dash) fits 44");
        Check(WorldLabelPresets.CheckpointSubtitle[9] == '\u2014', "hands: Checkpoint subtitle uses the em dash U+2014");

        // keyed lookup: order, freshness, case/whitespace tolerance, unknown fallback
        string[] keys = WorldLabelPresets.HandsKeys();
        EqInt(keys.Length, 17, "hands: HandsKeys 17");
        bool keysOk = true;
        for (int i = 0; i < 17; i++) if (keys[i] != HandsKeyList[i]) keysOk = false;
        Check(keysOk, "hands: HandsKeys order matches the 17 presets");
        keys[0] = "mutated";
        EqStr(WorldLabelPresets.HandsKeys()[0], "grow_tent", "hands: HandsKeys returns a fresh array");
        CheckPreset8(WorldLabelPresets.Hands("  GROW_TENT  "), "Grow Tent", "Water · feed · watch the light", "hands lookup '  GROW_TENT  '");
        CheckPreset8(WorldLabelPresets.Hands("Dealer_Post"), "Dealer Post", "Assign a dealer route", "hands lookup 'Dealer_Post'");
        string[] badKeys = { "nope", "grow-tent", "growtent", "cash_drop", "cashdrop", "property_sign", "grow_tent_2", "", "   " };
        foreach (string k in badKeys)
        {
            CheckPreset8(WorldLabelPresets.Hands(k), "Station", "Unknown station", "hands unknown '" + k + "'");
            Check(!WorldLabelPresets.IsKnownHands(k), "hands: IsKnownHands false for '" + k + "'");
        }
        CheckPreset8(WorldLabelPresets.Hands((string)null), "Station", "Unknown station", "hands null fallback");
        Check(!WorldLabelPresets.IsKnownHands(null), "hands: IsKnownHands false for null");
        Check(WorldLabelPresets.Hands("trunk ").Title == "Trunk", "hands: 'trunk ' normalises to trunk");
        Check(WorldLabelPresets.Hands("cash_drop").Title == "Station" && WorldLabelPresets.CashDrop.Title == "Cash Drop", "hands: §8 Cash Drop is not duplicated in the Hands keyed lookup (unknown -> fallback)");
    }

    // ==================================================================================== alt hint line (IInteractAltHint)

    private const string AltKeys = "[E] Cooperate \u00B7 [R] Run \u00B7 [F] Shove \u00B7 [G] Strike";

    private static void TestFitAltHint()
    {
        // limits: 0.55x title -> 0.0339 m/char -> 56 chars = 1.90 m
        EqInt(WorldLabelFit.AltHintMaxChars, 56, "fitAlt: AltHintMaxChars 56");
        Near(WorldLabelStyle.EstimateTextWidth(WorldLabelFit.AltHintMaxChars, WorldLabelStyle.FontSize, WorldLabelStyle.AltHintCharacterSize), 1.89728f, 1e-3f, "fitAlt: 56 chars = 1.897 m");
        Check(WorldLabelStyle.EstimateTextWidth(WorldLabelFit.AltHintMaxChars, WorldLabelStyle.FontSize, WorldLabelStyle.AltHintCharacterSize) <= 1.9f, "fitAlt: 56-char box fits the 1.9 m line budget");
        Check(WorldLabelStyle.EstimateTextWidth(WorldLabelFit.AltHintMaxChars + 1, WorldLabelStyle.FontSize, WorldLabelStyle.AltHintCharacterSize) > 1.9f, "fitAlt: 57 chars exceed the 1.9 m line budget");

        // the real checkpoint line is 48 chars and passes through unchanged
        EqInt(AltKeys.Length, 48, "fitAlt: AltKeysLine is 48 chars");
        EqStr(WorldLabelFit.AltHint(AltKeys), AltKeys, "fitAlt: AltKeysLine unchanged");
        Check(ReferenceEquals(WorldLabelFit.AltHint(AltKeys), AltKeys), "fitAlt: unchanged line returns the same instance");
        Check(WorldLabelFit.Fits(AltKeys, WorldLabelFit.AltHintMaxChars), "fitAlt: AltKeysLine fits");
        Check(WorldLabelStyle.EstimateTextWidth(AltKeys.Length, WorldLabelStyle.FontSize, WorldLabelStyle.AltHintCharacterSize) <= 1.9f, "fitAlt: 48-char checkpoint line = 1.63 m <= 1.9 m");

        // null / whitespace / normalisation
        EqStr(WorldLabelFit.AltHint(null), "", "fitAlt: null -> empty");
        EqStr(WorldLabelFit.AltHint("   "), "", "fitAlt: whitespace -> empty");
        EqStr(WorldLabelFit.AltHint("  [E] Cooperate \u00B7   [R] Run  "), "[E] Cooperate \u00B7 [R] Run", "fitAlt: trims + collapses whitespace");

        // exact cap passes, one over cuts on a word boundary with the ellipsis
        string exact = new string('a', 56);
        EqStr(WorldLabelFit.AltHint(exact), exact, "fitAlt: 56 chars unchanged");
        string over = "Cooperate with the search \u00B7 Run for the hills \u00B7 Shove the trooper \u00B7 Strike hard now";
        string fitted = WorldLabelFit.AltHint(over);
        Check(fitted.Length <= WorldLabelFit.AltHintMaxChars, "fitAlt: over-cap fitted <= 56");
        Check(fitted.EndsWith(WorldLabelFit.Ellipsis, StringComparison.Ordinal), "fitAlt: over-cap ends with ellipsis");
        Check(over.StartsWith(fitted.Substring(0, fitted.Length - 1), StringComparison.Ordinal), "fitAlt: prefix kept");
        // single word longer than the cap: hard cut at the cap with the ellipsis
        string hard = WorldLabelFit.AltHint(new string('z', 80));
        EqInt(hard.Length, 56, "fitAlt: single long word hard-cut to 56");
        Check(hard.EndsWith(WorldLabelFit.Ellipsis, StringComparison.Ordinal), "fitAlt: hard cut ends with ellipsis");
        // custom cap: never longer than asked, dangling separator dropped
        string few = WorldLabelFit.AltHint("[E] Cooperate \u00B7 [R] Run \u00B7 [F] Shove", 24);
        Check(few.Length <= 24, "fitAlt: custom cap 24 respected");
        Check(few.EndsWith(WorldLabelFit.Ellipsis, StringComparison.Ordinal), "fitAlt: custom cap cuts with ellipsis");
        Check(!few.EndsWith(" \u00B7 " + WorldLabelFit.Ellipsis, StringComparison.Ordinal), "fitAlt: no dangling separator before the ellipsis");
        EqStr(WorldLabelFit.AltHint("anything", 0), "", "fitAlt: cap 0 -> empty");
        EqStr(WorldLabelFit.AltHint("anything", -3), "", "fitAlt: negative cap -> empty");
    }

    private static void TestAltHintLine()
    {
        ResetWorld();
        Camera cam = MakeCamera(0f, 1.6f, -3f);
        GameObject root = Go("Checkpoint");
        TestInteractable inter = root.AddComponent<TestInteractable>();
        inter.PromptText = "Face the search";
        inter.AltHintLine = AltKeys;
        WorldTitleTag tag = root.AddComponent<WorldTitleTag>();
        tag.Configure("Checkpoint", "Troopers \u2014 bags and trunks");
        WorldLabelWidget w = MakeWidget(root, "Checkpoint", "Troopers \u2014 bags and trunks", inter, tag);

        Check(w.IsPromptVisible, "alt: prompt visible at 3.4 m");
        Check(w.HasAltHint, "alt: HasAltHint true");
        Check(w.IsAltHintVisible, "alt: alt hint visible with the pill");
        EqStr(w.AltHintLine, AltKeys, "alt: AltHintLine = the 48-char checkpoint line");
        EqStr(w.PromptLine, "[E] Face the search", "alt: pill line unchanged");
        TextMesh alt = Tm(w, "AltHint");
        TextMesh altOutline = Tm(w, "AltHintOutline");
        EqStr(alt.text, AltKeys, "alt: AltHint TextMesh carries the line");
        EqStr(altOutline.text, AltKeys, "alt: AltHintOutline TextMesh carries the line");
        Near(alt.characterSize, 0.022f * 0.55f, 1e-6f, "alt: characterSize 0.55x title");
        Near(altOutline.characterSize, 0.022f * 0.55f, 1e-6f, "alt: outline characterSize 0.55x title");
        EqInt(alt.fontSize, 56, "alt: fontSize 56");
        Check(alt.fontStyle == FontStyle.Bold && altOutline.fontStyle == FontStyle.Bold, "alt: bold");
        Check(alt.anchor == TextAnchor.MiddleCenter && alt.alignment == TextAlignment.Center && !alt.richText, "alt: centred, richText off");
        Check(alt.font != null && alt.font.name == "LegacyRuntime.ttf", "alt: built-in legacy font");
        EqInt(alt.GetComponent<Renderer>().sortingOrder, WorldLabelStyle.AltHintSortingOrder, "alt: AltHint sortingOrder");
        EqInt(altOutline.GetComponent<Renderer>().sortingOrder, WorldLabelStyle.AltHintOutlineSortingOrder, "alt: AltHintOutline sortingOrder");
        Check(WorldLabelStyle.AltHintOutlineSortingOrder < WorldLabelStyle.AltHintSortingOrder, "alt: outline order below text order");
        NearC(alt.color, new Color(0xBE / 255f, 0xC8 / 255f, 0xD8 / 255f, 1f), 1e-4f, "alt: idle muted #BEC8D8");
        NearC(altOutline.color, WorldLabelStyle.OutlineColor, 1e-4f, "alt: dark outline #0F1016");
        Check(alt.GetComponent<Renderer>().enabled && altOutline.GetComponent<Renderer>().enabled, "alt: renderers on with the pill");
        Check(ReferenceEquals(alt.GetComponent<Renderer>().sharedMaterial, Tm(w, "Prompt").GetComponent<Renderer>().sharedMaterial), "alt: shares the prompt text material slot (overlay shader)");
        Check(ReferenceEquals(alt.GetComponent<Renderer>().sharedMaterial, altOutline.GetComponent<Renderer>().sharedMaterial), "alt: outline shares the same text material");

        // layout: directly under the pill's bottom edge, centred, never overlapping the pill
        Transform pillT = FindT(w.transform, "Billboard/Pill");
        float pillY = pillT.localPosition.y;
        float pillBottom = pillY - WorldLabelStyle.PillHeightMeters * 0.5f;
        float altH = WorldLabelStyle.AltHintLineHeightMeters;   // single line: fixed box height 0.55 * 0.17 m
        float expectAltY = pillBottom - WorldLabelStyle.AltHintGapMeters - altH * 0.5f;
        Near(alt.transform.localPosition.y, expectAltY, 1e-4f, "alt: centre directly under the pill bottom edge (gap 0.045)");
        Near(alt.transform.localPosition.x, 0f, 1e-6f, "alt: centred horizontally");
        Near(alt.transform.localPosition.z, 0f, 1e-6f, "alt: z 0 (in front of the pill quad)");
        Check(alt.transform.localPosition.y + altH * 0.5f < pillBottom, "alt: top of the alt line sits below the pill bottom edge");
        Near(altOutline.transform.localPosition.x, WorldLabelStyle.OutlineOffsetMeters, 1e-6f, "alt outline: x offset");
        Near(altOutline.transform.localPosition.y, expectAltY - WorldLabelStyle.OutlineOffsetMeters, 1e-6f, "alt outline: y offset");
        Near(altOutline.transform.localPosition.z, WorldLabelStyle.OutlineDepthMeters, 1e-6f, "alt outline: z offset");
        Near(pillT.localPosition.y, pillY, 1e-6f, "alt: pill position unaffected by the alt line");
        Near(Tm(w, "Prompt").transform.localPosition.y, pillY, 1e-6f, "alt: prompt still centred on the pill");

        // focus: amber alt-hint text (not colour-only: pill texture + scale + prompt colour also change)
        GameObject player = Go("Player");
        PlayerInteractor interactor = player.AddComponent<PlayerInteractor>();
        interactor.CurrentTarget = inter;
        w.RefreshNow();
        Check(w.IsFocused, "alt: focused");
        NearC(alt.color, new Color(0xF2 / 255f, 0xB8 / 255f, 0x4B / 255f, 1f), 1e-4f, "alt: focused amber #F2B84B");
        NearC(altOutline.color, WorldLabelStyle.OutlineColor, 1e-4f, "alt: focused outline dark");
        NearC(Tm(w, "Title").color, WorldLabelStyle.TitleColor, 1e-4f, "alt: title stays cream on focus");
        interactor.CurrentTarget = null;
        w.RefreshNow();
        NearC(alt.color, new Color(0xBE / 255f, 0xC8 / 255f, 0xD8 / 255f, 1f), 1e-4f, "alt: unfocused -> muted again");
        Check(w.IsAltHintVisible, "alt: still visible after unfocus");

        // alpha fade follows the label (only reachable if a tag widens promptRange beyond 5 m)
        tag.PromptRange = 7f;
        cam.transform.position = new Vector3(0f, 0f, -6f);   // 6 m from the anchor -> eased alpha 0.84375
        w.RefreshNow();
        Near(w.Opacity, 0.84375f, 1e-4f, "alt fade: label alpha 0.84375 at 6 m");
        Check(w.IsPromptVisible && w.IsAltHintVisible, "alt fade: pill + alt visible at 6 m (range 7)");
        Near(alt.color.a, 0.84375f, 1e-4f, "alt fade: alt hint alpha 0.84375");
        Near(alt.color.r, 0xBE / 255f, 1e-4f, "alt fade: alt hint keeps its hue while fading");
        Near(altOutline.color.a, 0.84375f, 1e-4f, "alt fade: outline alpha 0.84375");
        tag.PromptRange = WorldLabelStyle.DefaultPromptRangeMeters;
        cam.transform.position = new Vector3(0f, 1.6f, -3f);
        w.RefreshNow();
        Check(w.IsAltHintVisible, "alt: back in range visible again");

        // out of prompt range: pill + alt hidden together, line stays cached
        cam.transform.position = new Vector3(0f, 0f, -5f);
        w.RefreshNow();
        Check(!w.IsPromptVisible, "alt range: pill hidden at 5 m");
        Check(!w.IsAltHintVisible, "alt range: alt hidden at 5 m");
        Check(!Rn(w, "AltHint").enabled && !Rn(w, "AltHintOutline").enabled, "alt range: alt renderers off at 5 m");
        EqStr(w.AltHintLine, AltKeys, "alt range: line cached while hidden");
        Check(w.HasAltHint, "alt range: HasAltHint still true (text cached)");
        cam.transform.position = new Vector3(0f, 1.6f, -3f);
        w.RefreshNow();
        Check(w.IsAltHintVisible && Rn(w, "AltHint").enabled && Rn(w, "AltHintOutline").enabled, "alt range: alt shown again in range");

        // empty prompt hides the alt line even when AltHintLine is non-empty
        inter.PromptText = "";
        w.RefreshNow();
        Check(!w.IsPromptVisible && !w.IsAltHintVisible, "alt empty prompt: pill + alt hidden");
        Check(!Rn(w, "AltHint").enabled && !Rn(w, "AltHintOutline").enabled, "alt empty prompt: alt renderers off");
        EqStr(Tm(w, "AltHint").text, AltKeys, "alt empty prompt: alt text kept");
        inter.PromptText = "Face the search";
        w.RefreshNow();
        Check(w.IsAltHintVisible, "alt empty prompt: back when the prompt returns");

        // plain interactable: no alt line, renderers off, TextMeshes cleared
        inter.AltHintLine = "";
        w.RefreshNow();
        Check(w.IsPromptVisible, "alt none: pill still visible");
        Check(!w.HasAltHint && !w.IsAltHintVisible, "alt none: flags false");
        EqStr(w.AltHintLine, "", "alt none: AltHintLine empty");
        EqStr(Tm(w, "AltHint").text, "", "alt none: AltHint text cleared");
        EqStr(Tm(w, "AltHintOutline").text, "", "alt none: AltHintOutline text cleared");
        Check(!Rn(w, "AltHint").enabled && !Rn(w, "AltHintOutline").enabled, "alt none: renderers off");

        // poll: alt line appears with the next ~5 Hz prompt poll, no TextMesh writes before that
        inter.AltHintLine = AltKeys;
        Tick(w, 0.05f);
        Check(!w.IsAltHintVisible, "alt poll: not shown at 0.05 s");
        for (int i = 0; i < 20; i++) Tick(w, 0.01f);
        Check(w.IsAltHintVisible, "alt poll: shown after ~0.2 s");
        EqStr(w.AltHintLine, AltKeys, "alt poll: line picked up");
        EqStr(Tm(w, "AltHint").text, AltKeys, "alt poll: TextMesh updated");
        Near(alt.color.a, 1f, 1e-5f, "alt poll: colour written when it appears");

        // over-cap alt text is fitted through WorldLabelFit.AltHint
        inter.AltHintLine = "Cooperate with the search \u00B7 Run for the hills \u00B7 Shove the trooper \u00B7 Strike hard now";
        w.RefreshNow();
        Check(w.AltHintLine.Length <= WorldLabelFit.AltHintMaxChars, "alt fit: fitted to <= 56");
        Check(w.AltHintLine.EndsWith(WorldLabelFit.Ellipsis, StringComparison.Ordinal), "alt fit: ellipsis");
        EqStr(Tm(w, "AltHint").text, w.AltHintLine, "alt fit: TextMesh carries the fitted line");
        EqStr(Tm(w, "AltHintOutline").text, w.AltHintLine, "alt fit: outline carries the fitted line");
        inter.AltHintLine = AltKeys;
        w.RefreshNow();

        // steady state with the alt line visible: no colour/text writes, no allocations
        for (int i = 0; i < 20; i++) Tick(w, 0.016f);
        int cAlt = alt.ColorWriteCount, cAltO = altOutline.ColorWriteCount;
        int tAlt = alt.TextWriteCount, tAltO = altOutline.TextWriteCount;
        int cPromptNow = Tm(w, "Prompt").ColorWriteCount;
        for (int i = 0; i < 30; i++) Tick(w, 0.016f);
        EqInt(alt.ColorWriteCount, cAlt, "alt steady: no AltHint colour writes");
        EqInt(altOutline.ColorWriteCount, cAltO, "alt steady: no AltHintOutline colour writes");
        EqInt(alt.TextWriteCount, tAlt, "alt steady: no AltHint text writes");
        EqInt(altOutline.TextWriteCount, tAltO, "alt steady: no AltHintOutline text writes");
        EqInt(Tm(w, "Prompt").ColorWriteCount, cPromptNow, "alt steady: prompt untouched");
        for (int i = 0; i < 1000; i++) Tick(w, 0.016f);   // warm-up (JIT)
        int calls = inter.PromptTextCalls;
        long bytes0 = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) Tick(w, 0.016f);
        long bytes1 = GC.GetAllocatedBytesForCurrentThread();
        EqInt((int)(bytes1 - bytes0), 0, "alt steady: 0 bytes over 1000 frames with the alt line visible");
        Check(inter.PromptTextCalls - calls >= 70 && inter.PromptTextCalls - calls <= 90, "alt steady: ~5 polls/s (got " + (inter.PromptTextCalls - calls) + ")");

        // hiding the whole label (beyond title range) hides the alt line too
        cam.transform.position = new Vector3(0f, 0f, -12f);
        w.RefreshNow();
        Check(!w.IsVisible && !w.IsPromptVisible && !w.IsAltHintVisible, "alt far: everything hidden at 12 m");
        Check(!Rn(w, "AltHint").enabled && !Rn(w, "AltHintOutline").enabled, "alt far: alt renderers off");
        cam.transform.position = new Vector3(0f, 1.6f, -3f);
        w.RefreshNow();
        Check(w.IsAltHintVisible, "alt far: visible again at 3.4 m");

        // OnDisable turns the alt renderers off and clears the flag
        StubLifecycle.Call(w, "OnDisable");
        Check(!w.IsAltHintVisible && !Rn(w, "AltHint").enabled && !Rn(w, "AltHintOutline").enabled, "alt disable: hidden with the widget");

        // rebinding to an interactable without an alt hint clears the line
        TestInteractable other = Go("Other").AddComponent<TestInteractable>();
        other.PromptText = "Talk";
        w.Attach(null, other, "Other", "");
        Check(w.IsPromptVisible, "alt rebind: other prompt visible");
        Check(!w.HasAltHint && !w.IsAltHintVisible, "alt rebind: no alt hint on the other interactable");
        EqStr(w.AltHintLine, "", "alt rebind: AltHintLine cleared");
        EqStr(Tm(w, "AltHint").text, "", "alt rebind: AltHint text cleared");
        EqStr(Tm(w, "AltHintOutline").text, "", "alt rebind: AltHintOutline text cleared");
        Check(!Rn(w, "AltHint").enabled && !Rn(w, "AltHintOutline").enabled, "alt rebind: renderers off");

        // null interactable: cleared as well
        w.Attach(null, null, null, null);
        Check(!w.HasAltHint && w.AltHintLine == "" && !w.IsAltHintVisible, "alt null bind: cleared");
    }


    // ==================================================================================== AAA Wave 5: prompt-only doorway readability polish
    private static void TestPromptOnlyReadability()
    {
        // ---- pure: constants ----
        Near(WorldLabelStyle.PromptViewFadeFullDot, 0.25f, 1e-6f, "wave5 pure: view fade full dot 0.25");
        Near(WorldLabelStyle.PromptViewFadeZeroDot, 0.05f, 1e-6f, "wave5 pure: view fade zero dot 0.05");
        Near(WorldLabelStyle.PromptNearFadeFullMeters, 1.1f, 1e-6f, "wave5 pure: near fade full 1.1 m");
        Near(WorldLabelStyle.PromptNearFadeMinMeters, 0.5f, 1e-6f, "wave5 pure: near fade min 0.5 m");
        Near(WorldLabelStyle.PromptNearFadeMinAlpha, 0.35f, 1e-6f, "wave5 pure: near fade floor 0.35");
        Check(WorldLabelStyle.PromptViewFadeZeroDot < WorldLabelStyle.PromptViewFadeFullDot, "wave5 pure: view fade zero dot < full dot");
        Check(WorldLabelStyle.PromptNearFadeMinMeters < WorldLabelStyle.PromptNearFadeFullMeters, "wave5 pure: near fade min < full");
        Check(WorldLabelStyle.PromptNearFadeFullMeters < WorldLabelStyle.DefaultPromptRangeMeters, "wave5 pure: near fade band sits inside the prompt range");
        Check(WorldLabelStyle.PromptNearFadeMinAlpha > 0f && WorldLabelStyle.PromptNearFadeMinAlpha < 1f, "wave5 pure: near fade floor is a partial dim");

        // ---- pure: IsPromptOnlyLabel ----
        Check(WorldLabelStyle.IsPromptOnlyLabel("", ""), "wave5 pure: empty title + empty subtitle -> prompt-only");
        Check(WorldLabelStyle.IsPromptOnlyLabel(null, null), "wave5 pure: null title + null subtitle -> prompt-only");
        Check(WorldLabelStyle.IsPromptOnlyLabel("", null), "wave5 pure: '' title + null subtitle -> prompt-only");
        Check(!WorldLabelStyle.IsPromptOnlyLabel("Darlene", ""), "wave5 pure: any title -> not prompt-only");
        Check(!WorldLabelStyle.IsPromptOnlyLabel("", "Back Room"), "wave5 pure: any subtitle -> not prompt-only");
        Check(!WorldLabelStyle.IsPromptOnlyLabel("Darlene", "Back Room"), "wave5 pure: title + subtitle -> not prompt-only");

        // ---- pure: ViewFade (0..1 smoothstep over the facing dot) ----
        Near(WorldLabelStyle.ViewFade(1f, 0.25f, 0.05f), 1f, 1e-6f, "wave5 view: dot 1 -> 1");
        Near(WorldLabelStyle.ViewFade(0.25f, 0.25f, 0.05f), 1f, 1e-6f, "wave5 view: dot at fullAt -> 1");
        Near(WorldLabelStyle.ViewFade(0.3f, 0.25f, 0.05f), 1f, 1e-6f, "wave5 view: dot above fullAt -> 1");
        Near(WorldLabelStyle.ViewFade(0.15f, 0.25f, 0.05f), 0.5f, 1e-6f, "wave5 view: dot 0.15 (midpoint) -> 0.5");
        Near(WorldLabelStyle.ViewFade(0.05f, 0.25f, 0.05f), 0f, 1e-6f, "wave5 view: dot at zeroAt -> 0");
        Near(WorldLabelStyle.ViewFade(0f, 0.25f, 0.05f), 0f, 1e-6f, "wave5 view: dot 0 (screen edge) -> 0");
        Near(WorldLabelStyle.ViewFade(-1f, 0.25f, 0.05f), 0f, 1e-6f, "wave5 view: dot -1 (behind) -> 0");
        Near(WorldLabelStyle.ViewFade(0.175f, 0.25f, 0.05f), 0.68359375f, 1e-6f, "wave5 view: dot 0.175 (t=0.625) smoothstep 0.68359375");
        Near(WorldLabelStyle.ViewFade(0.20f, 0.25f, 0.05f), 0.84375f, 1e-6f, "wave5 view: dot 0.20 (t=0.75) smoothstep 0.84375");
        Near(WorldLabelStyle.ViewFade(0.10f, 0.25f, 0.05f), 0.15625f, 1e-6f, "wave5 view: dot 0.10 (t=0.25) smoothstep 0.15625");
        Near(WorldLabelStyle.ViewFade(float.NaN, 0.25f, 0.05f), 1f, 1e-6f, "wave5 view: NaN dot -> 1 (no fade)");
        Near(WorldLabelStyle.ViewFade(float.PositiveInfinity, 0.25f, 0.05f), 1f, 1e-6f, "wave5 view: +inf dot -> 1");
        Near(WorldLabelStyle.ViewFade(float.NegativeInfinity, 0.25f, 0.05f), 0f, 1e-6f, "wave5 view: -inf dot -> 0");
        Near(WorldLabelStyle.ViewFade(0.15f, float.NaN, float.NaN), 0.5f, 1e-6f, "wave5 view: NaN thresholds -> defaults (0.5 at dot 0.15)");
        Near(WorldLabelStyle.ViewFade(0.15f, float.PositiveInfinity, float.NegativeInfinity), 0.5f, 1e-6f, "wave5 view: inf thresholds -> defaults");
        Near(WorldLabelStyle.ViewFade(0.25f, 0.25f, 0.25f), 1f, 1e-6f, "wave5 view: degenerate fullAt == zeroAt -> step 1 at dot 0.25");
        Near(WorldLabelStyle.ViewFade(0.24f, 0.25f, 0.25f), 0f, 1e-6f, "wave5 view: degenerate fullAt == zeroAt -> 0 just below");
        Near(WorldLabelStyle.ViewFade(0.05f, 0.05f, 0.25f), 1f, 1e-6f, "wave5 view: inverted thresholds -> hard step at fullAt (1)");
        Near(WorldLabelStyle.ViewFade(0.04f, 0.05f, 0.25f), 0f, 1e-6f, "wave5 view: inverted thresholds -> 0 below fullAt");
        Near(WorldLabelStyle.ViewFade(0.25f, 0.5f, 0f), 0.5f, 1e-6f, "wave5 view: custom thresholds 0..0.5 -> 0.5 at dot 0.25");
        Near(WorldLabelStyle.ViewFade(0.5f, 0.5f, 0f), 1f, 1e-6f, "wave5 view: custom thresholds -> 1 at dot 0.5");
        Near(WorldLabelStyle.ViewFade(0f, 0.5f, 0f), 0f, 1e-6f, "wave5 view: custom thresholds -> 0 at dot 0");
        float prevV = -1f;
        bool monoV = true, boundV = true;
        for (float dot = -1f; dot <= 1.0001f; dot += 0.01f)
        {
            float v = WorldLabelStyle.ViewFade(dot, 0.25f, 0.05f);
            if (v < prevV - 1e-6f) monoV = false;
            if (v < 0f || v > 1f) boundV = false;
            prevV = v;
        }
        Check(monoV, "wave5 view: monotonic non-decreasing across dot -1..1");
        Check(boundV, "wave5 view: bounded 0..1 across dot -1..1");

        // ---- pure: NearFade (0.35..1 smoothstep over the distance) ----
        Near(WorldLabelStyle.NearFade(0.5f, 0.5f, 1.1f, 0.35f), 0.35f, 1e-6f, "wave5 near pure: 0.5 m -> floor 0.35");
        Near(WorldLabelStyle.NearFade(0.3f, 0.5f, 1.1f, 0.35f), 0.35f, 1e-6f, "wave5 near pure: 0.3 m clamped to floor 0.35");
        Near(WorldLabelStyle.NearFade(0f, 0.5f, 1.1f, 0.35f), 0.35f, 1e-6f, "wave5 near pure: 0 m -> floor 0.35");
        Near(WorldLabelStyle.NearFade(-2f, 0.5f, 1.1f, 0.35f), 0.35f, 1e-6f, "wave5 near pure: negative distance -> floor 0.35");
        Near(WorldLabelStyle.NearFade(float.NegativeInfinity, 0.5f, 1.1f, 0.35f), 0.35f, 1e-6f, "wave5 near pure: -inf distance -> floor 0.35");
        Near(WorldLabelStyle.NearFade(0.8f, 0.5f, 1.1f, 0.35f), 0.675f, 1e-6f, "wave5 near pure: 0.8 m (t=0.5) -> 0.675");
        Near(WorldLabelStyle.NearFade(0.65f, 0.5f, 1.1f, 0.35f), 0.35f + 0.65f * 0.15625f, 1e-6f, "wave5 near pure: 0.65 m (t=0.25) smoothstep");
        Near(WorldLabelStyle.NearFade(1.1f, 0.5f, 1.1f, 0.35f), 1f, 1e-6f, "wave5 near pure: 1.1 m -> 1");
        Near(WorldLabelStyle.NearFade(1.5f, 0.5f, 1.1f, 0.35f), 1f, 1e-6f, "wave5 near pure: 1.5 m -> 1");
        Near(WorldLabelStyle.NearFade(3.4f, 0.5f, 1.1f, 0.35f), 1f, 1e-6f, "wave5 near pure: 3.4 m -> 1");
        Near(WorldLabelStyle.NearFade(float.NaN, 0.5f, 1.1f, 0.35f), 1f, 1e-6f, "wave5 near pure: NaN distance -> 1 (no fade)");
        Near(WorldLabelStyle.NearFade(float.PositiveInfinity, 0.5f, 1.1f, 0.35f), 1f, 1e-6f, "wave5 near pure: +inf distance -> 1");
        Near(WorldLabelStyle.NearFade(0.8f, float.NaN, float.NaN, float.NaN), 0.675f, 1e-6f, "wave5 near pure: NaN tunables -> defaults (0.675 at 0.8 m)");
        Near(WorldLabelStyle.NearFade(0.8f, float.PositiveInfinity, float.NegativeInfinity, float.PositiveInfinity), 0.675f, 1e-6f, "wave5 near pure: inf tunables -> defaults");
        Near(WorldLabelStyle.NearFade(0.5f, 0.5f, 1.1f, 2f), 1f, 1e-6f, "wave5 near pure: minAlpha 2 clamps to 1");
        Near(WorldLabelStyle.NearFade(0.5f, 0.5f, 1.1f, -1f), 0f, 1e-6f, "wave5 near pure: minAlpha -1 clamps to 0");
        Near(WorldLabelStyle.NearFade(0.8f, 0.5f, 1.1f, 0f), 0.5f, 1e-6f, "wave5 near pure: minAlpha 0 -> 0.5 at the midpoint");
        Near(WorldLabelStyle.NearFade(1f, 1f, 1f, 0.35f), 1f, 1e-6f, "wave5 near pure: degenerate min == full -> 1 at full");
        Near(WorldLabelStyle.NearFade(0.99f, 1f, 1f, 0.35f), 0.35f, 1e-6f, "wave5 near pure: degenerate min == full -> floor below");
        Near(WorldLabelStyle.NearFade(0.5f, 1.5f, 0.5f, 0.4f), 1f, 1e-6f, "wave5 near pure: inverted tunables -> hard step 1 at full");
        Near(WorldLabelStyle.NearFade(0.49f, 1.5f, 0.5f, 0.4f), 0.4f, 1e-6f, "wave5 near pure: inverted tunables -> floor below");
        Near(WorldLabelStyle.NearFade(1.5f, 1f, 2f, 0.5f), 0.75f, 1e-6f, "wave5 near pure: custom band 1..2 m, floor 0.5 -> 0.75 at 1.5 m");
        float prevN = -1f;
        bool monoN = true, boundN = true;
        for (float d = -0.5f; d <= 3.5f; d += 0.05f)
        {
            float n = WorldLabelStyle.NearFade(d, 0.5f, 1.1f, 0.35f);
            if (n < prevN - 1e-6f) monoN = false;
            if (n < 0.35f - 1e-6f || n > 1f + 1e-6f) boundN = false;
            prevN = n;
        }
        Check(monoN, "wave5 near pure: monotonic non-decreasing across -0.5..3.5 m");
        Check(boundN, "wave5 near pure: bounded 0.35..1 across -0.5..3.5 m");

        // ---- widget: prompt-only door label facing the camera is fully opaque ----
        ResetWorld();
        Camera cam = MakeCamera(0f, 1.6f, -2.5f);
        GameObject door = Go("Door", null, 0f, 0f, 0f);
        TestInteractable doorInter = door.AddComponent<TestInteractable>();
        doorInter.PromptText = "Enter Rusty Spur";
        WorldTitleTag doorTag = door.AddComponent<WorldTitleTag>();
        doorTag.Configure("", "");
        WorldLabelWidget w = MakeWidget(door, "", "", doorInter, doorTag);
        Check(w.PromptOnly, "wave5 widget: empty title + subtitle -> PromptOnly");
        EqStr(w.PromptLine, "[E] Enter Rusty Spur", "wave5 widget: prompt line unchanged");
        Check(w.IsPromptVisible && !w.TitleVisible && !w.SubtitleVisible && w.IsVisible, "wave5 widget: pill alone drawn, facing camera at 2.97 m");
        Near(w.ViewFade, 1f, 1e-5f, "wave5 widget: facing camera -> ViewFade 1");
        Near(w.NearFade, 1f, 1e-5f, "wave5 widget: 2.97 m -> NearFade 1");
        Near(w.Opacity, 1f, 1e-5f, "wave5 widget: opacity 1 facing camera");
        Near(Tm(w, "Prompt").color.a, 1f, 1e-5f, "wave5 widget: prompt alpha 1");
        Check(Rn(w, "Pill").enabled && Rn(w, "Prompt").enabled && Rn(w, "PromptOutline").enabled, "wave5 widget: pill + prompt renderers on");

        // oblique: 30 deg and 75 deg are still inside the full-opacity cone (dot >= 0.25)
        cam.transform.rotation = Quaternion.Euler(0f, 30f, 0f);
        w.RefreshNow();
        Near(w.ViewFade, 1f, 1e-4f, "wave5 widget: 30 deg off-axis -> ViewFade 1");
        Near(w.Opacity, 1f, 1e-4f, "wave5 widget: 30 deg off-axis -> opacity 1");
        cam.transform.rotation = Quaternion.Euler(0f, 75f, 0f);
        w.RefreshNow();
        Near(w.ViewFade, 1f, 2e-3f, "wave5 widget: 75 deg off-axis (dot 0.259) -> ViewFade 1");
        Near(w.Opacity, 1f, 2e-3f, "wave5 widget: 75 deg off-axis -> opacity 1");

        // 80 deg (dot 0.174): partial fade, matching the pure helper
        cam.transform.rotation = Quaternion.Euler(0f, 80f, 0f);
        w.RefreshNow();
        float want80 = WorldLabelStyle.ViewFade((float)Math.Cos(80.0 * Math.PI / 180.0), 0.25f, 0.05f);
        Check(want80 > 0.5f && want80 < 0.9f, "wave5 widget: 80 deg lands in the partial-fade band");
        Near(w.ViewFade, want80, 2e-3f, "wave5 widget: 80 deg ViewFade matches pure ViewFade");
        Near(w.Opacity, want80, 2e-3f, "wave5 widget: 80 deg opacity = view fade");
        Near(Tm(w, "Prompt").color.a, want80, 2e-3f, "wave5 widget: 80 deg prompt colour alpha follows the view fade");
        Near(Tm(w, "PromptOutline").color.a, want80, 2e-3f, "wave5 widget: 80 deg prompt outline alpha follows the view fade");
        Check(w.IsVisible && w.IsPromptVisible && Rn(w, "Pill").enabled && Rn(w, "Prompt").enabled, "wave5 widget: still drawn during a partial fade");

        // 90 deg (dot 0, screen edge): faded out completely -> hidden, renderers off
        cam.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        w.RefreshNow();
        Near(w.ViewFade, 0f, 1e-4f, "wave5 widget: side-on (dot 0) -> ViewFade 0");
        Near(w.Opacity, 0f, 1e-6f, "wave5 widget: side-on -> opacity 0");
        Check(!w.IsVisible && !w.IsPromptVisible, "wave5 widget: hidden side-on");
        Check(!Rn(w, "Pill").enabled && !Rn(w, "Prompt").enabled && !Rn(w, "PromptOutline").enabled, "wave5 widget: prompt renderers off side-on");

        // behind the viewer (180 deg): hidden
        cam.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        w.RefreshNow();
        Near(w.ViewFade, 0f, 1e-4f, "wave5 widget: behind (dot -1) -> ViewFade 0");
        Check(!w.IsVisible && !w.IsPromptVisible && !Rn(w, "Pill").enabled && !Rn(w, "Prompt").enabled, "wave5 widget: hidden from behind");

        // facing again: everything restored
        cam.transform.rotation = Quaternion.identity;
        w.RefreshNow();
        Near(w.ViewFade, 1f, 1e-5f, "wave5 widget: facing again -> ViewFade 1");
        Near(w.Opacity, 1f, 1e-5f, "wave5 widget: facing again -> opacity 1");
        Check(w.IsVisible && w.IsPromptVisible && Rn(w, "Pill").enabled && Rn(w, "Prompt").enabled && Rn(w, "PromptOutline").enabled, "wave5 widget: shown again facing the camera");
        Near(Tm(w, "Prompt").color.a, 1f, 1e-5f, "wave5 widget: prompt alpha restored to 1");
        Near(w.LabelScale, 1f, 1e-6f, "wave5 widget: view fade never changes the scale");

        // ---- widget: title / subtitle labels are NOT affected by either fade ----
        ResetWorld();
        Camera tcam = MakeCamera(0f, 1.6f, -3f);
        GameObject npc = Go("Darlene", null, 0f, 0f, 0f);
        TestInteractable talk = npc.AddComponent<TestInteractable>();
        talk.PromptText = "Talk to Darlene";
        WorldTitleTag nTag = npc.AddComponent<WorldTitleTag>();
        nTag.Configure("Darlene", "Back Room");
        WorldLabelWidget tw = MakeWidget(npc, "Darlene", "Back Room", talk, nTag);
        Check(!tw.PromptOnly, "wave5 titled: Darlene is not prompt-only");
        tcam.transform.rotation = Quaternion.Euler(0f, 180f, 0f);   // looking away from the NPC
        tw.RefreshNow();
        Near(tw.ViewFade, 1f, 1e-6f, "wave5 titled: ViewFade stays 1 looking away");
        Near(tw.NearFade, 1f, 1e-6f, "wave5 titled: NearFade stays 1 looking away");
        Near(tw.Opacity, 1f, 1e-6f, "wave5 titled: opacity stays 1 looking away");
        Check(tw.TitleVisible && tw.SubtitleVisible && tw.IsPromptVisible && tw.IsVisible, "wave5 titled: title + subtitle + pill still shown looking away");
        Near(Tm(tw, "Title").color.a, 1f, 1e-5f, "wave5 titled: title alpha 1 looking away");
        Near(Tm(tw, "Subtitle").color.a, 1f, 1e-5f, "wave5 titled: subtitle alpha 1 looking away");
        Near(Tm(tw, "Prompt").color.a, 1f, 1e-5f, "wave5 titled: prompt alpha 1 looking away");
        // close approach: a titled label stays full at 0.3 m (near fade is prompt-only)
        tcam.transform.rotation = Quaternion.identity;
        tcam.transform.position = new Vector3(0f, 0f, -0.3f);
        tw.RefreshNow();
        Near(tw.NearFade, 1f, 1e-6f, "wave5 titled: NearFade stays 1 at 0.3 m");
        Near(tw.Opacity, 1f, 1e-6f, "wave5 titled: opacity stays 1 at 0.3 m");
        Near(Tm(tw, "Title").color.a, 1f, 1e-5f, "wave5 titled: title alpha 1 at 0.3 m");

        // subtitle-only and title-only labels are not prompt-only either
        ResetWorld();
        Camera sc = MakeCamera(0f, 0f, -1f);   // 1.0 m: inside the prompt-only near-fade band
        GameObject subRoot = Go("SubOnly", null, 0f, 0f, 0f);
        TestInteractable subInter = subRoot.AddComponent<TestInteractable>();
        subInter.PromptText = "Inspect";
        WorldLabelWidget subW = MakeWidget(subRoot, "", "Back Room", subInter);
        sc.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        subW.RefreshNow();
        Check(!subW.PromptOnly, "wave5 titled: subtitle-only label is not prompt-only");
        Near(subW.ViewFade, 1f, 1e-6f, "wave5 titled: subtitle-only ViewFade 1 looking away");
        Near(subW.NearFade, 1f, 1e-6f, "wave5 titled: subtitle-only NearFade 1 at 1 m");
        Near(subW.Opacity, 1f, 1e-6f, "wave5 titled: subtitle-only opacity 1 looking away at 1 m");
        Near(Tm(subW, "Subtitle").color.a, 1f, 1e-5f, "wave5 titled: subtitle-only subtitle alpha 1");
        Near(Tm(subW, "Prompt").color.a, 1f, 1e-5f, "wave5 titled: subtitle-only prompt alpha 1");

        GameObject titleRoot = Go("TitleOnly", null, 0f, 0f, 2f);   // 3 m ahead of the camera
        WorldLabelWidget titleW = MakeWidget(titleRoot, "Hardware", "", null);
        sc.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        titleW.RefreshNow();
        Check(!titleW.PromptOnly, "wave5 titled: title-only label is not prompt-only");
        Near(titleW.ViewFade, 1f, 1e-6f, "wave5 titled: title-only ViewFade 1 side-on");
        Near(titleW.Opacity, 1f, 1e-6f, "wave5 titled: title-only opacity 1 side-on");
        Near(Tm(titleW, "Title").color.a, 1f, 1e-5f, "wave5 titled: title-only title alpha 1 side-on");

        // ---- widget: near-range fade (prompt-only) ----
        ResetWorld();
        Camera ncam = MakeCamera(0f, 0f, -0.5f);
        GameObject bolt = Go("DoorBolt", null, 0f, 0f, 0f);
        TestInteractable bInter = bolt.AddComponent<TestInteractable>();
        bInter.PromptText = "Enter Motel Room";
        WorldTitleTag bTag = bolt.AddComponent<WorldTitleTag>();
        bTag.Configure("", "");
        WorldLabelWidget nw = MakeWidget(bolt, "", "", bInter, bTag);
        Check(nw.PromptOnly && nw.IsPromptVisible && nw.IsVisible, "wave5 near: pill still shown at 0.5 m");
        Near(nw.ViewFade, 1f, 1e-5f, "wave5 near: facing -> ViewFade 1 at 0.5 m");
        Near(nw.NearFade, 0.35f, 1e-4f, "wave5 near: 0.5 m -> NearFade floor 0.35");
        Near(nw.Opacity, 0.35f, 1e-4f, "wave5 near: 0.5 m -> opacity floor 0.35");
        Near(Tm(nw, "Prompt").color.a, 0.35f, 1e-4f, "wave5 near: prompt alpha 0.35 at 0.5 m");
        Near(Tm(nw, "PromptOutline").color.a, 0.35f, 1e-4f, "wave5 near: prompt outline alpha 0.35 at 0.5 m");
        Color pillCol;
        bool hasPillCol = Field<Material>(nw, "_pillMaterial").colors.TryGetValue("_BaseColor", out pillCol);
        Check(hasPillCol, "wave5 near: pill material has _BaseColor");
        if (hasPillCol) Near(pillCol.a, 0.35f, 1e-4f, "wave5 near: pill backdrop alpha 0.35 at 0.5 m");
        Near(nw.LabelScale, 1f, 1e-6f, "wave5 near: near fade never changes the scale");

        ncam.transform.position = new Vector3(0f, 0f, -0.3f);
        nw.RefreshNow();
        Near(nw.NearFade, 0.35f, 1e-6f, "wave5 near: 0.3 m clamped to the 0.35 floor");
        Near(nw.Opacity, 0.35f, 1e-6f, "wave5 near: opacity floor at 0.3 m");
        Check(nw.IsVisible && nw.IsPromptVisible, "wave5 near: still legible (visible) at the floor");

        ncam.transform.position = new Vector3(0f, 0f, -0.8f);
        nw.RefreshNow();
        float want08 = WorldLabelStyle.NearFade(0.8f, 0.5f, 1.1f, 0.35f);
        Near(want08, 0.675f, 1e-5f, "wave5 near: pure 0.8 m = 0.675");
        Near(nw.NearFade, want08, 1e-4f, "wave5 near: 0.8 m NearFade matches pure helper");
        Near(nw.Opacity, want08, 1e-4f, "wave5 near: 0.8 m opacity 0.675");
        Near(Tm(nw, "Prompt").color.a, want08, 1e-4f, "wave5 near: 0.8 m prompt alpha 0.675");

        ncam.transform.position = new Vector3(0f, 0f, -1.1f);
        nw.RefreshNow();
        Near(nw.NearFade, 1f, 1e-5f, "wave5 near: 1.1 m -> NearFade 1");
        Near(nw.Opacity, 1f, 1e-5f, "wave5 near: 1.1 m -> opacity 1");
        ncam.transform.position = new Vector3(0f, 0f, -1.5f);
        nw.RefreshNow();
        Near(nw.NearFade, 1f, 1e-6f, "wave5 near: 1.5 m -> NearFade 1");
        Near(nw.Opacity, 1f, 1e-6f, "wave5 near: 1.5 m -> opacity 1");
        Near(Tm(nw, "Prompt").color.a, 1f, 1e-5f, "wave5 near: 1.5 m prompt alpha 1");
        ncam.transform.position = new Vector3(0f, 0f, -2.5f);
        nw.RefreshNow();
        Near(nw.NearFade, 1f, 1e-6f, "wave5 near: 2.5 m -> NearFade 1");
        Near(nw.Opacity, 1f, 1e-6f, "wave5 near: 2.5 m -> opacity 1");

        // monotonic sweep 0.2 -> 3.0 m, matching the pure helper at every step
        float prevOp = -1f;
        bool monoSweep = true, boundsSweep = true, matchSweep = true;
        for (float d = 0.2f; d <= 3.01f; d += 0.1f)
        {
            ncam.transform.position = new Vector3(0f, 0f, -d);
            nw.RefreshNow();
            float op = nw.Opacity;
            if (op < prevOp - 1e-6f) monoSweep = false;
            if (op < 0.35f - 1e-4f || op > 1f + 1e-6f) boundsSweep = false;
            float expected = WorldLabelStyle.NearFade(nw.DistanceToViewer, 0.5f, 1.1f, 0.35f);
            if (Math.Abs(op - expected) > 1e-3f) matchSweep = false;
            prevOp = op;
        }
        Check(monoSweep, "wave5 near: opacity monotonic non-decreasing as the viewer backs off 0.2 -> 3 m");
        Check(boundsSweep, "wave5 near: opacity stays within [0.35, 1] across the sweep");
        Check(matchSweep, "wave5 near: opacity equals pure NearFade(distance) at every step");

        // prompt-only label past the prompt range: the title-range eased fade still applies (nothing is drawn)
        ncam.transform.position = new Vector3(0f, 0f, -7f);
        nw.RefreshNow();
        float s7 = 0.92f + 0.08f * NameplateStyle.SmoothStep01((0.5f - 0.35f) / 0.65f);
        Near(nw.NearFade, 1f, 1e-6f, "wave5 near: 7 m -> NearFade 1");
        Near(nw.Opacity, 0.5f, 1e-4f, "wave5 near: 7 m prompt-only label still follows the eased title-range fade (0.5)");
        Near(nw.LabelScale, s7, 1e-4f, "wave5 near: 7 m prompt-only label keeps the eased scale");
        Check(!nw.IsPromptVisible, "wave5 near: 7 m -> pill out of range");

        // composition: close + diagonal -> both factors engaged and multiply
        ncam.transform.position = new Vector3(1.0f, 0f, -0.2f);
        ncam.transform.rotation = Quaternion.identity;
        nw.RefreshNow();
        float distC = nw.DistanceToViewer;
        float dotC = 0.2f / distC;
        float wantVC = WorldLabelStyle.ViewFade(dotC, 0.25f, 0.05f);
        float wantNC = WorldLabelStyle.NearFade(distC, 0.5f, 1.1f, 0.35f);
        Check(wantVC > 0.1f && wantVC < 1f && wantNC < 1f, "wave5 combo: both factors partially engaged");
        Near(nw.ViewFade, wantVC, 1e-3f, "wave5 combo: ViewFade matches pure ViewFade at the diagonal");
        Near(nw.NearFade, wantNC, 1e-3f, "wave5 combo: NearFade matches pure NearFade at the diagonal");
        Near(nw.Opacity, wantVC * wantNC, 1e-3f, "wave5 combo: opacity = view fade x near fade");
        Near(Tm(nw, "Prompt").color.a, wantVC * wantNC, 1e-3f, "wave5 combo: prompt alpha = view fade x near fade");

        // guards: camera looking straight down (zero-length XZ forward) -> no view fade
        ncam.transform.position = new Vector3(0f, 3f, 0f);
        ncam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        nw.RefreshNow();
        Near(nw.ViewFade, 1f, 1e-5f, "wave5 guard: camera looking straight down (zero XZ forward) -> ViewFade 1");
        Near(nw.NearFade, 1f, 1e-5f, "wave5 guard: 3 m straight above -> NearFade 1");
        Near(nw.Opacity, 1f, 1e-5f, "wave5 guard: 3 m straight above -> opacity 1");
        Check(nw.IsPromptVisible, "wave5 guard: prompt still visible looking straight down at the door");

        // guards: viewer exactly on the anchor (zero-length anchor direction) -> view fade 1, near floor
        ncam.transform.position = new Vector3(0f, 0f, 0f);
        ncam.transform.rotation = Quaternion.identity;
        nw.RefreshNow();
        Near(nw.ViewFade, 1f, 1e-5f, "wave5 guard: viewer on the anchor (zero XZ direction) -> ViewFade 1");
        Near(nw.NearFade, 0.35f, 1e-5f, "wave5 guard: viewer on the anchor -> NearFade floor 0.35");
        Near(nw.Opacity, 0.35f, 1e-5f, "wave5 guard: viewer on the anchor -> opacity floor");

        // ---- widget: playerOverride with no viewer camera -> no view fade (old behaviour) ----
        ResetWorld();
        Transform playerEye = Go("PlayerEye", null, 0f, 0f, -2f).transform;
        GameObject ocrate = Go("Crate", null, 0f, 0f, 0f);
        TestInteractable oInter = ocrate.AddComponent<TestInteractable>();
        oInter.PromptText = "Open";
        WorldLabelWidget ow = MakeWidget(ocrate, "", "", oInter);
        ow.PlayerOverride = playerEye;
        ow.RefreshNow();
        Check(ow.PromptOnly && ow.IsPromptVisible, "wave5 override: prompt-only label visible via playerOverride");
        Near(ow.ViewFade, 1f, 1e-6f, "wave5 override: no viewer camera -> ViewFade 1");
        Near(ow.NearFade, 1f, 1e-6f, "wave5 override: 2 m -> NearFade 1");
        Near(ow.Opacity, 1f, 1e-6f, "wave5 override: 2 m -> opacity 1");

        // NaN tunables fall back to the defaults
        SetField(ow, "promptNearFadeMinAlpha", float.NaN);
        SetField(ow, "promptNearFadeMinMeters", float.NaN);
        SetField(ow, "promptNearFadeFullMeters", float.NaN);
        SetField(ow, "promptViewFadeFullDot", float.NaN);
        SetField(ow, "promptViewFadeZeroDot", float.NaN);
        playerEye.position = new Vector3(0f, 0f, -0.5f);
        ow.RefreshNow();
        Near(ow.NearFade, 0.35f, 1e-5f, "wave5 tunables: NaN min alpha / distances -> defaults (0.35 at 0.5 m)");
        Near(ow.Opacity, 0.35f, 1e-5f, "wave5 tunables: NaN tunables -> default floor");

        // custom serialized near-fade tunables
        SetField(ow, "promptNearFadeMinMeters", 1f);
        SetField(ow, "promptNearFadeFullMeters", 2f);
        SetField(ow, "promptNearFadeMinAlpha", 0.5f);
        playerEye.position = new Vector3(0f, 0f, -1.5f);
        ow.RefreshNow();
        Near(ow.NearFade, 0.75f, 1e-4f, "wave5 tunables: serialized near band 1..2 m / floor 0.5 -> 0.75 at 1.5 m");
        Near(ow.Opacity, 0.75f, 1e-4f, "wave5 tunables: opacity follows the serialized near tunables");

        // custom serialized view-fade tunables with an explicit viewer camera
        ResetWorld();
        Camera vcam = MakeCamera(0f, 1.6f, -2.5f);
        GameObject vdoor = Go("TunedDoor", null, 0f, 0f, 0f);
        TestInteractable vInter = vdoor.AddComponent<TestInteractable>();
        vInter.PromptText = "Open";
        WorldLabelWidget vw = MakeWidget(vdoor, "", "", vInter);
        SetField(vw, "promptViewFadeFullDot", 0.6f);
        SetField(vw, "promptViewFadeZeroDot", 0.2f);
        vcam.transform.rotation = Quaternion.Euler(0f, 50f, 0f);   // cos 50 = 0.643 >= 0.6 -> full
        vw.RefreshNow();
        Near(vw.ViewFade, 1f, 1e-4f, "wave5 tunables: serialized view band 0.2..0.6 -> full at 50 deg (dot 0.643)");
        Near(vw.Opacity, 1f, 1e-4f, "wave5 tunables: opacity 1 at 50 deg");
        vcam.transform.rotation = Quaternion.Euler(0f, 65f, 0f);   // cos 65 = 0.4226 -> partial
        vw.RefreshNow();
        float want65 = WorldLabelStyle.ViewFade((float)Math.Cos(65.0 * Math.PI / 180.0), 0.6f, 0.2f);
        Check(want65 > 0.2f && want65 < 0.9f, "wave5 tunables: 65 deg is a partial fade in the 0.2..0.6 band");
        Near(vw.ViewFade, want65, 2e-3f, "wave5 tunables: serialized view band partial fade matches pure ViewFade");
        Near(vw.Opacity, want65, 2e-3f, "wave5 tunables: opacity follows the serialized view tunables");
        vcam.transform.rotation = Quaternion.Euler(0f, 80f, 0f);   // cos 80 = 0.174 <= 0.2 -> 0
        vw.RefreshNow();
        Near(vw.ViewFade, 0f, 1e-4f, "wave5 tunables: serialized view band -> hidden at 80 deg (dot 0.174)");
        Check(!vw.IsVisible && !vw.IsPromptVisible, "wave5 tunables: label hidden outside the serialized view band");

        // ---- widget: steady state, write guards and allocations (prompt-only label) ----
        ResetWorld();
        Camera scam = MakeCamera(0f, 1.6f, -2.5f);
        GameObject sdoor = Go("SteadyDoor", null, 0f, 0f, 0f);
        TestInteractable sInter = sdoor.AddComponent<TestInteractable>();
        sInter.PromptText = "Enter Rusty Spur";
        WorldTitleTag sTag = sdoor.AddComponent<WorldTitleTag>();
        sTag.Configure("", "");
        // A PlayerInteractor exists in the scene (no current target) so the widget stops re-scanning for one every
        // 0.5 s — the stub lookup allocates an array, and that is pre-existing widget behaviour, not the fade.
        PlayerInteractor steadyInteractor = Go("Player").AddComponent<PlayerInteractor>();
        steadyInteractor.CurrentTarget = null;
        WorldLabelWidget sw = MakeWidget(sdoor, "", "", sInter, sTag);
        for (int i = 0; i < 20; i++) Tick(sw, 0.016f);   // settle

        Transform sbb = FindT(sw.transform, "Billboard");
        int cPrompt = Tm(sw, "Prompt").ColorWriteCount, cPromptO = Tm(sw, "PromptOutline").ColorWriteCount;
        int cPill = Field<Material>(sw, "_pillMaterial").colors.Count;
        int cPos = sbb.PositionWriteCount, cRot = sbb.RotationWriteCount, cScl = sbb.LocalScaleWriteCount;
        for (int i = 0; i < 30; i++) Tick(sw, 0.016f);
        EqInt(Tm(sw, "Prompt").ColorWriteCount, cPrompt, "wave5 steady: no prompt colour writes over 30 steady frames");
        EqInt(Tm(sw, "PromptOutline").ColorWriteCount, cPromptO, "wave5 steady: no prompt outline writes over 30 steady frames");
        EqInt(sbb.PositionWriteCount, cPos, "wave5 steady: no billboard position writes");
        EqInt(sbb.RotationWriteCount, cRot, "wave5 steady: no billboard rotation writes");
        EqInt(sbb.LocalScaleWriteCount, cScl, "wave5 steady: no billboard scale writes");

        // turning the camera inside the full-opacity cone (dot >= 0.25) changes nothing -> no colour writes
        scam.transform.rotation = Quaternion.Euler(0f, 30f, 0f);
        Tick(sw, 0.016f);
        scam.transform.rotation = Quaternion.Euler(0f, 60f, 0f);
        Tick(sw, 0.016f);
        EqInt(Tm(sw, "Prompt").ColorWriteCount, cPrompt, "wave5 steady: turning within the full-fade cone writes no colour");

        // oblique partial fade settles and then stops writing
        scam.transform.rotation = Quaternion.Euler(0f, 86f, 0f);
        for (int i = 0; i < 6; i++) Tick(sw, 0.016f);
        int cOblique = Tm(sw, "Prompt").ColorWriteCount;
        Check(cOblique > cPrompt, "wave5 steady: entering the fade band writes the prompt colour");
        for (int i = 0; i < 30; i++) Tick(sw, 0.016f);
        EqInt(Tm(sw, "Prompt").ColorWriteCount, cOblique, "wave5 steady: settled partial view fade writes no more colour");
        Near(sw.Opacity, WorldLabelStyle.ViewFade((float)Math.Cos(86.0 * Math.PI / 180.0), 0.25f, 0.05f), 2e-3f, "wave5 steady: oblique opacity matches pure ViewFade");

        // allocations: static, rotating through the fade, and hidden
        scam.transform.rotation = Quaternion.identity;
        for (int i = 0; i < 1000; i++) Tick(sw, 0.016f);   // warm-up (JIT)
        long b0 = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) Tick(sw, 0.016f);
        long b1 = GC.GetAllocatedBytesForCurrentThread();
        EqInt((int)(b1 - b0), 0, "wave5 alloc: 0 bytes over 1000 steady frames (prompt-only, camera fixed)");

        for (int i = 0; i < 1000; i++) Tick(sw, 0.016f);   // warm-up for the rotating path
        b0 = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++)
        {
            scam.transform.rotation = Quaternion.Euler(0f, 60f + 60f * (float)Math.Sin(i * 0.05f), 0f);   // 0..120 deg: fades in/out every cycle
            Tick(sw, 0.016f);
        }
        b1 = GC.GetAllocatedBytesForCurrentThread();
        EqInt((int)(b1 - b0), 0, "wave5 alloc: 0 bytes over 1000 frames rotating the camera through the view fade");

        scam.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        for (int i = 0; i < 200; i++) Tick(sw, 0.016f);   // warm-up for the hidden-away path
        Check(!sw.IsVisible, "wave5 hidden: prompt-only label hidden looking away");
        b0 = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) Tick(sw, 0.016f);
        b1 = GC.GetAllocatedBytesForCurrentThread();
        EqInt((int)(b1 - b0), 0, "wave5 alloc: 0 bytes over 1000 hidden frames looking away");

        // ---- source guards (read the real files on disk) ----
        string widgetPath = "Assets/_Project/Scripts/Gameplay/WorldUI/WorldLabelWidget.cs";
        string stylePath = "Assets/_Project/Scripts/Gameplay/WorldUI/WorldLabelStyle.cs";
        string shaderPath = "Assets/_Project/Shaders/WorldLabelOverlay.shader";
        string widgetSrc = ReadRepoText(widgetPath);
        string styleSrc = ReadRepoText(stylePath);
        string shaderSrc = ReadRepoText(shaderPath);
        Check(widgetSrc != null, "wave5 source: WorldLabelWidget.cs found on disk");
        Check(styleSrc != null, "wave5 source: WorldLabelStyle.cs found on disk");
        Check(shaderSrc != null, "wave5 source: WorldLabelOverlay.shader found on disk");

        if (widgetSrc != null)
        {
            Check(widgetSrc.Contains("WorldLabelStyle.IsPromptOnlyLabel(_title, _subtitle)"), "wave5 source: polish gated on prompt-only labels");
            Check(widgetSrc.Contains("WorldLabelStyle.ViewFade(FacingDot(dx, dz), promptViewFadeFullDot, promptViewFadeZeroDot)"), "wave5 source: Evaluate calls pure ViewFade with the serialized thresholds");
            Check(widgetSrc.Contains("WorldLabelStyle.NearFade(distance, promptNearFadeMinMeters, promptNearFadeFullMeters, promptNearFadeMinAlpha)"), "wave5 source: Evaluate calls pure NearFade with the serialized tunables");
            Check(widgetSrc.Contains("alpha *= viewFade * nearFade;"), "wave5 source: both factors multiply the label alpha");

            int fd = widgetSrc.IndexOf("private float FacingDot(float dx, float dz)", StringComparison.Ordinal);
            Check(fd >= 0, "wave5 source: FacingDot helper present");
            if (fd >= 0)
            {
                int fdEnd = widgetSrc.IndexOf("private void PlaceAndBillboard", fd, StringComparison.Ordinal);
                string body = fdEnd > fd ? widgetSrc.Substring(fd, fdEnd - fd) : string.Empty;
                Check(body.Contains("if (_viewerCamera == null) return 1f;"), "wave5 source: FacingDot falls back to 1 without a viewer camera (playerOverride)");
                Check(body.Contains("_viewerCamera.transform"), "wave5 source: FacingDot uses the cached viewer camera");
                Check(body.Contains("vt.forward"), "wave5 source: FacingDot reads the camera forward");
                Check(body.Contains("Math.Sqrt(fl * al)"), "wave5 source: FacingDot normalises both flattened vectors");
                Check(!body.Contains("Camera.main"), "wave5 source: FacingDot never touches Camera.main");
                Check(!body.Contains("new "), "wave5 source: FacingDot has no allocations");
            }

            int ev = widgetSrc.IndexOf("private void Evaluate()", StringComparison.Ordinal);
            int evEnd = ev >= 0 ? widgetSrc.IndexOf("private void SetPromptLine", ev, StringComparison.Ordinal) : -1;
            Check(ev >= 0 && evEnd > ev, "wave5 source: Evaluate method located");
            if (ev >= 0 && evEnd > ev)
            {
                string body = widgetSrc.Substring(ev, evEnd - ev);
                Check(!body.Contains("Camera.main"), "wave5 source: no Camera.main in Evaluate");
                Check(!body.Contains("FindObjectOfType"), "wave5 source: no FindObjectOfType in Evaluate");
                Check(!body.Contains("new "), "wave5 source: no allocations in Evaluate");
                Check(!body.Contains(".ToString("), "wave5 source: no string building in Evaluate");
            }

            int lu = widgetSrc.IndexOf("private void LateUpdate()", StringComparison.Ordinal);
            int luEnd = lu >= 0 ? widgetSrc.IndexOf("// ===================================================================================== build", lu, StringComparison.Ordinal) : -1;
            Check(lu >= 0 && luEnd > lu, "wave5 source: LateUpdate method located");
            if (lu >= 0 && luEnd > lu)
            {
                string body = widgetSrc.Substring(lu, luEnd - lu);
                Check(!body.Contains("Camera.main"), "wave5 source: no Camera.main in LateUpdate");
                Check(!body.Contains("new "), "wave5 source: no allocations in LateUpdate");
            }
            Check(!widgetSrc.Contains("FindObjectOfType"), "wave5 source: no FindObjectOfType in WorldLabelWidget");
            Check(!widgetSrc.Contains("FindFirstObjectByType"), "wave5 source: no deprecated FindFirstObjectByType in WorldLabelWidget");

            string[] tunables = { "promptViewFadeFullDot", "promptViewFadeZeroDot", "promptNearFadeMinMeters", "promptNearFadeFullMeters", "promptNearFadeMinAlpha" };
            bool allSerialized = true;
            for (int i = 0; i < tunables.Length; i++)
            {
                if (!widgetSrc.Contains("[SerializeField] private float " + tunables[i] + " = WorldLabelStyle.")) allSerialized = false;
            }
            Check(allSerialized, "wave5 source: all five prompt-only tunables are serialized floats defaulted from WorldLabelStyle");
            Check(widgetSrc.Contains("[Header(\"Prompt-only labels (no title, no subtitle) — AAA Wave 5 readability polish\")]"), "wave5 source: tunables grouped under their own inspector header");
        }

        if (styleSrc != null)
        {
            Check(styleSrc.Contains("public const float PromptViewFadeFullDot = 0.25f;"), "wave5 source: style constant PromptViewFadeFullDot = 0.25");
            Check(styleSrc.Contains("public const float PromptViewFadeZeroDot = 0.05f;"), "wave5 source: style constant PromptViewFadeZeroDot = 0.05");
            Check(styleSrc.Contains("public const float PromptNearFadeFullMeters = 1.1f;"), "wave5 source: style constant PromptNearFadeFullMeters = 1.1");
            Check(styleSrc.Contains("public const float PromptNearFadeMinMeters = 0.5f;"), "wave5 source: style constant PromptNearFadeMinMeters = 0.5");
            Check(styleSrc.Contains("public const float PromptNearFadeMinAlpha = 0.35f;"), "wave5 source: style constant PromptNearFadeMinAlpha = 0.35");
            Check(styleSrc.Contains("public static float ViewFade(float facingDot, float fullAt, float zeroAt)"), "wave5 source: pure ViewFade signature");
            Check(styleSrc.Contains("public static float NearFade(float distance, float minDistance, float fullDistance, float minAlpha)"), "wave5 source: pure NearFade signature");
            Check(styleSrc.Contains("public static bool IsPromptOnlyLabel(string title, string subtitle)"), "wave5 source: pure IsPromptOnlyLabel signature");
        }

        if (shaderSrc != null)
        {
            Check(shaderSrc.Contains("ZTest Always"), "wave5 shader: WorldLabelOverlay stays deliberately ZTest Always");
            Check(shaderSrc.Contains("ZWrite Off"), "wave5 shader: WorldLabelOverlay stays ZWrite Off");
        }
    }

    // ==================================================================================== main

    private static int Main()
    {
        TestStyleConstants();
        TestPureHelpers();
        TestPillTextureAndMesh();
        TestTagApi();
        TestAttachAndStructure();
        TestMaterial();
        TestDistanceGating();
        TestEmptyPromptAndPolling();
        TestFocus();
        TestInteractorLookupLater();
        TestViewerResolution();
        TestOwnBodyAndPlayerRoot();
        TestCharacterAnchorAndNameplateDisable();
        TestAnchors();
        TestBillboardMath();
        TestScaledRoot();
        TestSteadyStateAndAllocations();
        TestDirectorScan();
        TestTwoInteractablesOneRoot();
        TestRuntimeChangesAndDestroy();
        TestDisableEnableAndNoFont();
        TestMeasureFallback();
        TestPromptKeyLabel();
        TestFitConstants();
        TestFitNormalize();
        TestFitTitle();
        TestFitSubtitle();
        TestFitPill();
        TestFitWrap();
        TestFitsAndLiveLabels();
        TestFitWiring();
        TestFitAltHint();
        TestAltHintLine();
        TestPresetsTable();
        TestPresetsCivicDesk();
        TestPresetsChopShopSign();
        TestPresetsPrompts();
        TestL8FixedPresets();
        TestL8RivalTable();
        TestL8Evidence();
        TestL8Prompts();
        TestHandsPresets();
        TestRoleAccentAndEasing();
        TestPromptOnlyReadability();
        Console.WriteLine("TOTAL PASSED " + _pass + " FAILED " + _fail);
        return _fail == 0 ? 0 : 1;
    }

    // ==================================================================================== AAA Wave 3: role accent + eased distance presentation
    private static void TestRoleAccentAndEasing()
    {
        // ---- pure: TitlePresentation (smoothstep alpha + 0.92..1.0 scale) ----
        NameplatePresentation settled = WorldLabelStyle.TitlePresentation(3f, 5f, 9f);
        Near(settled.Alpha, 1f, 1e-6f, "eased: inside near -> alpha 1");
        Near(settled.Scale, 1f, 1e-6f, "eased: inside near -> scale 1");
        NameplatePresentation hidden = WorldLabelStyle.TitlePresentation(9f, 5f, 9f);
        Near(hidden.Alpha, 0f, 1e-6f, "eased: at far -> alpha 0");
        Near(hidden.Scale, NameplateStyle.MinScale, 1e-6f, "eased: at far -> scale 0.92");
        Near(WorldLabelStyle.TitlePresentation(float.NaN, 5f, 9f).Alpha, 0f, 1e-6f, "eased: NaN -> alpha 0");
        Near(WorldLabelStyle.TitlePresentation(6f, 5f, 9f).Alpha, 0.84375f, 1e-5f, "eased: 6 m (p=0.75) smoothstep 0.84375");
        Near(WorldLabelStyle.TitlePresentation(7f, 5f, 9f).Alpha, 0.5f, 1e-5f, "eased: 7 m (p=0.5) smoothstep 0.5");
        Near(WorldLabelStyle.TitlePresentation(8f, 5f, 9f).Alpha, 0.15625f, 1e-5f, "eased: 8 m (p=0.25) smoothstep 0.15625");
        Near(WorldLabelStyle.EasedTitleAlpha(6f, 5f, 9f), 0.84375f, 1e-5f, "eased: EasedTitleAlpha 6 m");
        float s7 = 0.92f + 0.08f * NameplateStyle.SmoothStep01((0.5f - 0.35f) / 0.65f);
        Near(WorldLabelStyle.TitlePresentation(7f, 5f, 9f).Scale, s7, 1e-5f, "eased: 7 m scale ramp");
        Near(WorldLabelStyle.EasedTitleScale(7f, 5f, 9f), s7, 1e-5f, "eased: EasedTitleScale 7 m");
        Near(WorldLabelStyle.TitleAlpha(7f, 5f, 9f), 0.5f, 1e-6f, "linear TitleAlpha kept (7 m 0.5)");
        Near(WorldLabelStyle.TitleAlpha(6f, 5f, 9f), 0.75f, 1e-6f, "linear TitleAlpha kept (6 m 0.75)");
        float prevA = 0f, prevS = 0.92f;
        bool mono = true;
        for (float d = 9f; d >= 4.5f; d -= 0.25f)
        {
            NameplatePresentation pr = WorldLabelStyle.TitlePresentation(d, 5f, 9f);
            if (pr.Alpha < prevA - 1e-6f || pr.Scale < prevS - 1e-6f) mono = false;
            if (pr.Alpha > 1f || pr.Scale < 0.92f - 1e-6f || pr.Scale > 1f + 1e-6f) mono = false;
            prevA = pr.Alpha; prevS = pr.Scale;
        }
        Check(mono, "eased: alpha and scale monotonic non-decreasing as the viewer approaches");

        // ---- pure: accent width / centre ----
        Near(WorldLabelStyle.AccentWidth(0.01f), WorldLabelStyle.AccentMinWidthMeters, 1e-6f, "accent width clamps to min 0.16");
        Near(WorldLabelStyle.AccentWidth(99f), WorldLabelStyle.AccentMaxWidthMeters, 1e-6f, "accent width clamps to max 1.90");
        Near(WorldLabelStyle.AccentWidth(0.8f), 0.8f, 1e-6f, "accent width passes through 0.8");
        Near(WorldLabelStyle.AccentWidth(float.NaN), WorldLabelStyle.AccentMinWidthMeters, 1e-6f, "accent width NaN -> min");
        Near(WorldLabelStyle.AccentCenterY(0f), -(WorldLabelStyle.AccentGapMeters + WorldLabelStyle.AccentHeightMeters * 0.5f), 1e-6f, "accent centre Y = -gap - h/2");

        // ---- builders: accent mesh ----
        Mesh am = new Mesh();
        WorldLabelStyle.BuildAccentMesh(am, 0.8f, 0.022f);
        EqInt(am.vertexCount, 4, "accent mesh: 4 verts");
        EqInt(am.triangles.Length, 6, "accent mesh: 6 indices");
        Near(am.bounds.size.x, 0.8f, 1e-5f, "accent mesh: bounds width 0.8");
        Near(am.bounds.size.y, 0.022f, 1e-6f, "accent mesh: bounds height 0.022");
        WorldLabelStyle.BuildAccentMesh(am, float.NaN, float.NaN);
        Near(am.bounds.size.x, WorldLabelStyle.AccentMinWidthMeters, 1e-6f, "accent mesh: NaN width -> min");
        Near(am.bounds.size.y, WorldLabelStyle.AccentHeightMeters, 1e-6f, "accent mesh: NaN height -> default");
        Texture2D white = WorldLabelStyle.BuildWhiteTexture();
        Check(white != null && white.width == 2 && white.height == 2, "accent white texture 2x2");

        // ---- WorldTitleTag role override ----
        ResetWorld();
        GameObject troot = Go("TagRoot");
        WorldTitleTag tag = troot.AddComponent<WorldTitleTag>();
        tag.Configure("Officer Tatum", "Night cop");
        Check(tag.Role == NameplateRole.Default && !tag.HasRole, "tag: empty role override -> Default / no HasRole");
        tag.SetRole(NameplateRole.Law);
        Check(tag.Role == NameplateRole.Law && tag.HasRole, "tag: SetRole(Law)");
        EqStr(tag.RoleName, "Law", "tag: RoleName serialises enum name");
        tag.SetRole(NameplateRole.Default);
        Check(tag.Role == NameplateRole.Default && !tag.HasRole && tag.RoleName.Length == 0, "tag: SetRole(Default) clears override");
        tag.RoleName = "Officer";
        Check(tag.Role == NameplateRole.Law, "tag: keyword RoleName 'Officer' -> Law");
        tag.RoleName = "Rival";
        Check(tag.Role == NameplateRole.Rival, "tag: 'Rival' -> Rival");
        tag.RoleName = "zzz unrecognised";
        Check(tag.Role == NameplateRole.Default && !tag.HasRole, "tag: unknown RoleName -> Default");
        tag.Configure("Darlene", "Back Room", 0f, true, WorldLabelStyle.DefaultPromptRangeMeters, "Shopkeeper");
        Check(tag.Role == NameplateRole.Shopkeeper, "tag: Configure roleName override");
        tag.Configure("Darlene", "Back Room");
        Check(tag.Role == NameplateRole.Shopkeeper, "tag: Configure without roleName keeps previous role");

        // ---- widget: buildings/unknown labels stay accent-free (hierarchy unchanged) ----
        ResetWorld();
        MakeCamera(0f, 1.6f, -3f);
        GameObject site = Go("RustySpur", null, 0f, 0f, 0f);
        WorldLabelWidget siteW = MakeWidget(site, "The Rusty Spur", "Dive bar — neutral spot", null);
        Check(siteW.Role == NameplateRole.Default, "widget: neutral label role Default");
        Check(!siteW.AccentVisible, "widget: Default role -> no accent visible");
        EqInt(FindT(siteW.transform, "Billboard").childCount, 9, "widget: Default role keeps 9 Billboard children (no Accent built)");
        Check(FindT(siteW.transform, "Billboard/Accent") == null, "widget: Default role builds no Accent child");

        // ---- widget: title keyword -> Law accent bar (lazy child, tinted, eased alpha) ----
        GameObject off = Go("Tatum", null, 0f, 0f, 0f);
        WorldLabelWidget w = MakeWidget(off, "Officer Tatum", "Night cop", null);
        Check(w.Role == NameplateRole.Law, "widget: 'Officer Tatum' -> Law");
        Transform bb = FindT(w.transform, "Billboard");
        Transform acc = FindT(w.transform, "Billboard/Accent");
        Check(acc != null, "widget: Accent child built lazily for Law role");
        if (acc != null)
        {
            EqInt(bb.childCount, 10, "widget: 9 base + Accent children under Billboard");
            EqStr(bb.GetChild(9).name, "Accent", "widget: Accent is the last Billboard child");
            Renderer ar = acc.GetComponent<Renderer>();
            MeshRenderer amr = ar as MeshRenderer;
            Check(amr != null && amr.enabled, "widget: accent renderer enabled at 3 m");
            EqInt(ar.sortingOrder, WorldLabelStyle.AccentSortingOrder, "widget: accent sortingOrder 9");
            Material amat = ar.sharedMaterial;
            Color ac;
            Check(amat != null && amat.colors.TryGetValue("_Color", out ac), "widget: accent material has _Color");
            if (amat != null && amat.colors.TryGetValue("_Color", out ac))
            {
                Near(ac.r, 0x7F / 255f, 1e-4f, "widget: Law accent R steel blue");
                Near(ac.g, 0xA8 / 255f, 1e-4f, "widget: Law accent G steel blue");
                Near(ac.b, 0xDC / 255f, 1e-4f, "widget: Law accent B steel blue");
                Near(ac.a, WorldLabelStyle.AccentMaxOpacity, 1e-4f, "widget: accent alpha = label alpha * 0.95");
            }
            Check(amat != null && amat.textures.ContainsKey("_MainTex"), "widget: accent material uses white _MainTex");
            MeshFilter mf = acc.GetComponent<MeshFilter>();
            Check(mf != null && mf.sharedMesh != null && mf.sharedMesh.vertexCount == 4, "widget: accent mesh has 4 verts");
            TextMesh titleMesh = Tm(w, "Title");
            MeshFilter tmf = titleMesh.GetComponent<MeshFilter>();
            float titleH = tmf != null && tmf.sharedMesh != null && tmf.sharedMesh.bounds.size.y > 0.005f ? tmf.sharedMesh.bounds.size.y : WorldLabelStyle.TitleLineHeightMeters;
            float titleBottom = titleMesh.transform.localPosition.y - titleH * 0.5f;
            Near(acc.localPosition.y, WorldLabelStyle.AccentCenterY(titleBottom), 1e-4f, "widget: accent sits directly under the title line");
            Near(acc.localPosition.x, 0f, 1e-6f, "widget: accent centred horizontally");
            Check(w.AccentVisible, "widget: AccentVisible true at 3 m");
        }

        // ---- tag explicit override beats keywords ----
        GameObject off2 = Go("Override", null, 0f, 0f, 0f);
        WorldTitleTag otag = off2.AddComponent<WorldTitleTag>();
        otag.Configure("Shopkeeper", "Vendor");
        otag.SetRole(NameplateRole.Rival);
        WorldLabelWidget ow = MakeWidget(off2, "Shopkeeper", "Vendor", null, otag);
        Check(ow.Role == NameplateRole.Rival, "widget: tag role override beats title keywords");
        Material om = Field<Material>(ow, "_accentMaterial");
        Color oc;
        if (om != null && om.colors.TryGetValue("_Color", out oc))
        {
            Near(oc.r, 0xD9 / 255f, 1e-4f, "widget: Rival accent R crimson");
            Near(oc.g, 0x64 / 255f, 1e-4f, "widget: Rival accent G crimson");
            Near(oc.b, 0x5E / 255f, 1e-4f, "widget: Rival accent B crimson");
        }
        else Check(false, "widget: override accent material _Color set");

        // ---- archetype auto-resolution (ProceduralCharacter child) ----
        GameObject copRoot = Go("CopRoot", null, 0f, 0f, 0f);
        GameObject body = Go("Body", copRoot.transform, 0f, 0f, 0f);
        ProceduralCharacter pc = body.AddComponent<ProceduralCharacter>();
        pc.Archetype = CharacterArchetype.Cop;
        WorldLabelWidget cw = MakeWidget(copRoot, "Tatum", "", null);
        Check(cw.Role == NameplateRole.Law, "widget: archetype Cop -> Law (even without keywords)");
        Check(cw.AccentVisible && Field<MeshRenderer>(cw, "_accentRenderer") != null && Field<MeshRenderer>(cw, "_accentRenderer").enabled, "widget: archetype accent visible at 3 m");

        // ---- SetRole retints and hides, keeps the child ----
        cw.SetRole(NameplateRole.Rival);
        Check(cw.Role == NameplateRole.Rival && cw.AccentVisible, "widget: SetRole(Rival) keeps bar visible");
        Material cm = Field<Material>(cw, "_accentMaterial");
        Color cc;
        if (cm != null && cm.colors.TryGetValue("_Color", out cc)) Near(cc.r, 0xD9 / 255f, 1e-4f, "widget: SetRole retints accent (Crimson R)");
        else Check(false, "widget: SetRole retint colour");
        cw.SetRole(NameplateRole.Default);
        Check(cw.Role == NameplateRole.Default && !cw.AccentVisible, "widget: SetRole(Default) hides accent");
        Check(!Field<MeshRenderer>(cw, "_accentRenderer").enabled, "widget: Default disables accent renderer");
        Check(FindT(cw.transform, "Billboard/Accent") != null, "widget: SetRole(Default) keeps Accent child (hidden, no rebuild)");

        // ---- eased presentation on the widget: alpha + billboard scale follow TitlePresentation ----
        ResetWorld();
        MakeCamera(0f, 0f, -7f);   // 7 m from anchor -> p = 0.5
        GameObject eas = Go("EasedLabel", null, 0f, 0f, 0f);
        WorldLabelWidget ew = MakeWidget(eas, "Officer Tatum", "Night cop", null);
        Near(ew.Opacity, 0.5f, 1e-4f, "widget: 7 m eased opacity 0.5");
        Near(ew.LabelScale, s7, 1e-4f, "widget: 7 m LabelScale = 0.9307...");
        Transform ebb = FindT(ew.transform, "Billboard");
        Near(ebb.localScale.x, s7, 1e-4f, "widget: billboard localScale.x follows eased scale at 7 m");
        Near(ebb.localScale.y, s7, 1e-4f, "widget: billboard localScale.y follows eased scale at 7 m");
        Material eam = Field<Material>(ew, "_accentMaterial");
        Color eac;
        if (eam != null && eam.colors.TryGetValue("_Color", out eac))
            Near(eac.a, 0.5f * WorldLabelStyle.AccentMaxOpacity, 1e-4f, "widget: 7 m accent alpha follows eased label alpha * 0.95");
        else Check(false, "widget: 7 m accent colour");
        // near edge -> settled 1.0 scale
        Camera.main.transform.position = new Vector3(0f, 0f, -4f);
        ew.RefreshNow();
        Near(ew.LabelScale, 1f, 1e-6f, "widget: 4 m inside near -> scale 1");
        Near(ebb.localScale.x, 1f, 1e-6f, "widget: billboard scale 1 inside near band");
        // far edge -> hidden, accent renderer off
        Camera.main.transform.position = new Vector3(0f, 0f, -9f);
        ew.RefreshNow();
        Check(!ew.IsVisible && !ew.AccentVisible, "widget: 9 m hidden -> accent hidden");
        Check(!Field<MeshRenderer>(ew, "_accentRenderer").enabled, "widget: 9 m accent renderer disabled");
        // scaled root: billboard localScale = eased / parentScale
        ResetWorld();
        MakeCamera(0f, 0f, -7f);
        GameObject sroot = Go("ScaledEased", null, 0f, 0f, 0f);
        sroot.transform.localScale = new Vector3(2f, 2f, 2f);
        WorldLabelWidget sw = MakeWidget(sroot, "Officer Tatum", "", null);
        Near(FindT(sw.transform, "Billboard").localScale.x, 0.5f * s7, 1e-4f, "widget: scaled root billboard scale = eased / 2");
    }
}
