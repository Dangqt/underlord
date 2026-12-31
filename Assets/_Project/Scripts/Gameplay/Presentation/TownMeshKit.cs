using System;
using System.Collections.Generic;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Shared HIGH-POLY procedural meshes for the reworked town (round 3 "clean look, high poly models").
    /// Replaces the faceted low-poly primitive look (20-side cylinders, boxy spheres, cube cars) with smooth,
    /// rounded meshes that every town builder shares through a static cache:
    ///   - SmoothSphere(lon, lat)          unit-diameter smooth-normal sphere (tree crowns, domes, lamp globes)
    ///   - SmoothCylinder(sides)           unit-diameter / unit-height smooth cylinder with caps (wheels, tanks, poles)
    ///   - TaperedCylinder(sides, topScale) unit-height tapered smooth cylinder (trunks, chimneys, funnels)
    ///   - BeveledBox(bevel)               unit chamfered cube, flat crisp bevels (cornices, awnings, plinths, car parts)
    ///   - CurvedAwning(width, depth, drop, thickness, segs)  curved canvas awning panel (quarter-ellipse arc)
    ///   - ArchPanel(segs)                 unit arched window / door panel (semicircular top, thickness along Z)
    ///   - CarShell()                      smooth 2-submesh sedan body: submesh 0 = paint, submesh 1 = tinted glass
    /// Every mesh is generated once, cached by key (HideFlags.HideAndDontSave) and destroyed by ResetCache()
    /// (same lifecycle as TownTextureLibrary: cached Unity objects are rebuilt lazily if Unity tore them down).
    /// Pure geometry; never throws (returns null when Unity refuses a mesh).
    /// </summary>
    public static class TownMeshKit
    {
        private static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>(32);

        /// <summary>Destroys every cached mesh (domain / scene reset). Safe any time; next call rebuilds lazily.</summary>
        public static void ResetCache()
        {
            foreach (KeyValuePair<string, Mesh> kv in Cache)
            {
                Mesh m = kv.Value;
                if (m == null) continue;
                if (Application.isPlaying) UnityEngine.Object.Destroy(m);
                else UnityEngine.Object.DestroyImmediate(m);
            }
            Cache.Clear();
        }

        /// <summary>Number of live cached meshes (tests / diagnostics).</summary>
        public static int CachedCount
        {
            get
            {
                int n = 0;
                foreach (KeyValuePair<string, Mesh> kv in Cache) if (kv.Value != null) n++;
                return n;
            }
        }

        private static Mesh Get(string key, Func<Mesh> build)
        {
            Mesh m;
            if (Cache.TryGetValue(key, out m) && m != null) return m;
            try { m = build(); }
            catch (Exception) { m = null; }
            if (m == null) return null;
            m.name = "TownMesh_" + key;
            m.hideFlags = HideFlags.HideAndDontSave;
            Cache[key] = m;
            return m;
        }

        /// <summary>GameObject carrying a cached mesh + one material (MeshFilter + MeshRenderer only).</summary>
        public static GameObject MeshObject(string name, Mesh mesh, Material material, Transform parent)
        {
            if (mesh == null) return null;
            GameObject go = new GameObject(string.IsNullOrEmpty(name) ? mesh.name : name);
            if (parent != null) go.transform.SetParent(parent, false);
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            if (material != null) mr.sharedMaterial = material;
            return go;
        }

        /// <summary>GameObject carrying a cached multi-submesh mesh + material array (e.g. CarShell: paint, glass).</summary>
        public static GameObject MeshObject(string name, Mesh mesh, Material[] materials, Transform parent)
        {
            if (mesh == null) return null;
            GameObject go = new GameObject(string.IsNullOrEmpty(name) ? mesh.name : name);
            if (parent != null) go.transform.SetParent(parent, false);
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            if (materials != null && materials.Length > 0) mr.sharedMaterials = materials;
            return go;
        }

        // ------------------------------------------------------------------ orientation helpers

        private static void TriOrient(List<int> tris, int ia, int ib, int ic, List<Vector3> verts, Vector3 inside)
        {
            Vector3 a = verts[ia], b = verts[ib], c = verts[ic];
            Vector3 fn = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(fn, (a + b + c) / 3f - inside) < 0f) { tris.Add(ia); tris.Add(ic); tris.Add(ib); }
            else { tris.Add(ia); tris.Add(ib); tris.Add(ic); }
        }

        private static void FlatTriRef(List<Vector3> v, List<Vector3> n, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 outRef)
        {
            Vector3 fn = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(fn, outRef) < 0f) { Vector3 t = b; b = c; c = t; fn = -fn; }
            float len = fn.magnitude;
            fn = len > 1e-9f ? fn / len : outRef;
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            n.Add(fn); n.Add(fn); n.Add(fn);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
        }

        private static void FlatQuadRef(List<Vector3> v, List<Vector3> n, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outRef)
        {
            FlatTriRef(v, n, tris, a, b, c, outRef);
            FlatTriRef(v, n, tris, a, c, d, outRef);
        }

        private static void FlatQuadInside(List<Vector3> v, List<Vector3> n, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside)
        {
            FlatTriRef(v, n, tris, a, b, c, (a + b + c) / 3f - inside);
            FlatTriRef(v, n, tris, a, c, d, (a + c + d) / 3f - inside);
        }

        private static List<Vector3> AccumulateNormals(List<Vector3> verts, List<int>[] trisPerSub)
        {
            List<Vector3> norms = new List<Vector3>(verts.Count);
            for (int i = 0; i < verts.Count; i++) norms.Add(Vector3.zero);
            for (int s = 0; s < trisPerSub.Length; s++)
            {
                List<int> tris = trisPerSub[s];
                for (int i = 0; i + 2 < tris.Count; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                    Vector3 fn = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
                    norms[a] += fn; norms[b] += fn; norms[c] += fn;
                }
            }
            for (int i = 0; i < norms.Count; i++)
            {
                Vector3 nn = norms[i];
                float len = nn.magnitude;
                norms[i] = len > 1e-9f ? nn / len : Vector3.up;
            }
            return norms;
        }

        /// <summary>Planar-projected unit-face UVs for a vertex from its normal (dominant axis projection):
        /// box faces map 0..1 across the unit shape so TownTextureLibrary albedo + normal maps tile per face
        /// (same convention as Unity primitives used before round 3).</summary>
        private static Vector2 ProjUV(Vector3 p, Vector3 n)
        {
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            if (az >= ax && az >= ay) return new Vector2(p.x + 0.5f, p.y + 0.5f);
            if (ax >= ay) return new Vector2(p.z + 0.5f, p.y + 0.5f);
            return new Vector2(p.x + 0.5f, p.z + 0.5f);
        }

        private static Mesh FinishMesh(List<Vector3> verts, List<Vector3> norms, List<int>[] trisPerSub)
        {
            Mesh m = new Mesh();
            if (verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(verts);
            m.SetNormals(norms);
            // UV0 + tangents: every generated mesh gets planar UVs so _BaseMap / _BumpMap (TownTextureLibrary
            // albedo + tangent-space normal maps) sample and light correctly in URP Lit.
            List<Vector2> uvs = new List<Vector2>(verts.Count);
            for (int i = 0; i < verts.Count; i++) uvs.Add(ProjUV(verts[i], norms[i]));
            m.SetUVs(0, uvs);
            m.subMeshCount = trisPerSub.Length;
            for (int s = 0; s < trisPerSub.Length; s++) m.SetTriangles(trisPerSub[s], s);
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }

        // ------------------------------------------------------------------ spheres / cylinders

        /// <summary>Unit-diameter (radius 0.5) smooth-normal sphere centered at the origin (default 24 x 14).</summary>
        public static Mesh SmoothSphere(int lon = 24, int lat = 14)
        {
            lon = Mathf.Clamp(lon, 4, 48);
            lat = Mathf.Clamp(lat, 2, 32);
            string key = "sph" + lon + "x" + lat;
            return Get(key, () =>
            {
                List<Vector3> v = new List<Vector3>(2 + (lat - 1) * lon);
                List<Vector3> n = new List<Vector3>(2 + (lat - 1) * lon);
                List<int> tris = new List<int>(lon * lat * 6);
                v.Add(new Vector3(0f, 0.5f, 0f)); n.Add(Vector3.up);
                for (int y = 1; y < lat; y++)
                {
                    float phi = Mathf.PI * y / lat;
                    float sy = Mathf.Cos(phi), sr = Mathf.Sin(phi);
                    for (int x = 0; x < lon; x++)
                    {
                        float th = 2f * Mathf.PI * x / lon;
                        Vector3 p = new Vector3(Mathf.Cos(th) * sr, sy, Mathf.Sin(th) * sr) * 0.5f;
                        v.Add(p); n.Add(p.normalized);
                    }
                }
                int bottom = v.Count; v.Add(new Vector3(0f, -0.5f, 0f)); n.Add(Vector3.down);
                for (int x = 0; x < lon; x++)
                {
                    int a = 1 + x, b = 1 + (x + 1) % lon;
                    TriOrient(tris, 0, a, b, v, Vector3.zero);
                    // bottom ring (lat-1) -> bottom pole
                    int ra = 1 + (lat - 2) * lon + x, rb = 1 + (lat - 2) * lon + (x + 1) % lon;
                    TriOrient(tris, bottom, ra, rb, v, Vector3.zero);
                }
                for (int y = 1; y < lat - 1; y++)
                {
                    int r0 = 1 + (y - 1) * lon, r1 = 1 + y * lon;
                    for (int x = 0; x < lon; x++)
                    {
                        int a = r0 + x, b = r0 + (x + 1) % lon, c = r1 + (x + 1) % lon, d = r1 + x;
                        TriOrient(tris, a, b, c, v, Vector3.zero);
                        TriOrient(tris, a, c, d, v, Vector3.zero);
                    }
                }
                return FinishMesh(v, n, new List<int>[] { tris });
            });
        }

        /// <summary>
        /// Unit-diameter FACETED, FLAT-SHADED icosphere for the stylized low-poly tree canopies ("hybrid geometry":
        /// chunky mid-poly buildings + blatantly faceted clustered-icosphere crowns on smooth trunks). Icosahedron
        /// subdivided <paramref name="subdivisions"/> times (0 = 20 tris, 1 = 80 tris, 2 = 320 tris), projected to
        /// radius 0.5, deterministically jittered (+-22 % radial, salted by <paramref name="variant"/> 0..3) so the
        /// silhouette reads hand-cut, and emitted with 3 fresh vertices per triangle carrying the face normal (hard
        /// edges, no smoothing). Cached per (subdivisions, variant); UVs/tangents come from FinishMesh (planar).
        /// </summary>
        public static Mesh FacetedIcoSphere(int subdivisions = 1, int variant = 0)
        {
            subdivisions = Mathf.Clamp(subdivisions, 0, 3);
            variant = ((variant % 4) + 4) % 4;
            string key = "ico" + subdivisions + "v" + variant;
            return Get(key, () =>
            {
                float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
                List<Vector3> p = new List<Vector3>(12)
                {
                    new Vector3(-1f, t, 0f), new Vector3(1f, t, 0f), new Vector3(-1f, -t, 0f), new Vector3(1f, -t, 0f),
                    new Vector3(0f, -1f, t), new Vector3(0f, 1f, t), new Vector3(0f, -1f, -t), new Vector3(0f, 1f, -t),
                    new Vector3(t, 0f, -1f), new Vector3(t, 0f, 1f), new Vector3(-t, 0f, -1f), new Vector3(-t, 0f, 1f)
                };
                List<int> f = new List<int>(60)
                {
                    0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
                    1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                    3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
                    4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
                };
                for (int i = 0; i < p.Count; i++) p[i] = p[i].normalized;
                for (int sd = 0; sd < subdivisions; sd++)
                {
                    Dictionary<long, int> mid = new Dictionary<long, int>();
                    List<int> nf = new List<int>(f.Count * 4);
                    for (int i = 0; i < f.Count; i += 3)
                    {
                        int a = f[i], b = f[i + 1], c = f[i + 2];
                        int ab = IcoMid(p, mid, a, b), bc = IcoMid(p, mid, b, c), ca = IcoMid(p, mid, c, a);
                        nf.Add(a); nf.Add(ab); nf.Add(ca);
                        nf.Add(b); nf.Add(bc); nf.Add(ab);
                        nf.Add(c); nf.Add(ca); nf.Add(bc);
                        nf.Add(ab); nf.Add(bc); nf.Add(ca);
                    }
                    f = nf;
                }
                for (int i = 0; i < p.Count; i++)
                {
                    Vector3 d = p[i];
                    uint h = unchecked((uint)(Mathf.RoundToInt(d.x * 1000f) * 73856093) ^ (uint)(Mathf.RoundToInt(d.y * 1000f) * 19349663)
                        ^ (uint)(Mathf.RoundToInt(d.z * 1000f) * 83492791) ^ (uint)(variant * 265443576 + 0x632BE5A));
                    h ^= h >> 13; h *= 0x85EBCA6Bu; h ^= h >> 16;
                    // +-22 % radial jitter: enough for flat-shaded facets to read as blatantly faceted icosphere lumps.
                    float j = 1f + (((h & 0xFFFF) / 65535f) - 0.5f) * 0.44f;
                    p[i] = d * (0.5f * j);
                }
                List<Vector3> v = new List<Vector3>(f.Count);
                List<Vector3> n = new List<Vector3>(f.Count);
                List<int> tris = new List<int>(f.Count);
                for (int i = 0; i < f.Count; i += 3)
                {
                    Vector3 a = p[f[i]], b = p[f[i + 1]], c = p[f[i + 2]];
                    Vector3 fn = Vector3.Cross(b - a, c - a);
                    Vector3 cen = (a + b + c) / 3f;
                    if (Vector3.Dot(fn, cen) < 0f) { Vector3 tmp = b; b = c; c = tmp; fn = -fn; }
                    fn = fn.sqrMagnitude > 1e-12f ? fn.normalized : cen.normalized;
                    int k = v.Count;
                    v.Add(a); v.Add(b); v.Add(c);
                    n.Add(fn); n.Add(fn); n.Add(fn);
                    tris.Add(k); tris.Add(k + 1); tris.Add(k + 2);
                }
                return FinishMesh(v, n, new List<int>[] { tris });
            });
        }

        private static int IcoMid(List<Vector3> p, Dictionary<long, int> mid, int a, int b)
        {
            long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            int idx;
            if (mid.TryGetValue(key, out idx)) return idx;
            p.Add(((p[a] + p[b]) * 0.5f).normalized);
            idx = p.Count - 1;
            mid[key] = idx;
            return idx;
        }

        /// <summary>Unit-diameter, unit-height smooth cylinder centered at the origin (Y up, flat caps).</summary>
        public static Mesh SmoothCylinder(int sides = 24)
        {
            sides = Mathf.Clamp(sides, 3, 48);
            string key = "cyl" + sides;
            return Get(key, () =>
            {
                List<Vector3> v = new List<Vector3>(sides * 6 + 2);
                List<Vector3> n = new List<Vector3>(sides * 6 + 2);
                List<int> tris = new List<int>(sides * 12);
                for (int i = 0; i < sides; i++)
                {
                    float a = 2f * Mathf.PI * i / sides;
                    Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    v.Add(d * 0.5f + new Vector3(0f, 0.5f, 0f)); n.Add(d);
                    v.Add(d * 0.5f + new Vector3(0f, -0.5f, 0f)); n.Add(d);
                }
                for (int i = 0; i < sides; i++)
                {
                    int a = i * 2, b = ((i + 1) % sides) * 2, c = ((i + 1) % sides) * 2 + 1, d = i * 2 + 1;
                    TriOrient(tris, a, b, c, v, Vector3.zero);
                    TriOrient(tris, a, c, d, v, Vector3.zero);
                }
                // flat caps (own vertices so the rim normals stay smooth on the side only)
                for (int s = -1; s <= 1; s += 2)
                {
                    int center = v.Count;
                    v.Add(new Vector3(0f, 0.5f * s, 0f)); n.Add(new Vector3(0f, s, 0f));
                    int ringBase = v.Count;
                    for (int i = 0; i < sides; i++)
                    {
                        float a = 2f * Mathf.PI * i / sides;
                        v.Add(new Vector3(Mathf.Cos(a) * 0.5f, 0.5f * s, Mathf.Sin(a) * 0.5f)); n.Add(new Vector3(0f, s, 0f));
                    }
                    for (int i = 0; i < sides; i++)
                    {
                        int a = ringBase + i, b = ringBase + (i + 1) % sides;
                        TriOrient(tris, center, a, b, v, Vector3.zero);
                    }
                }
                return FinishMesh(v, n, new List<int>[] { tris });
            });
        }

        /// <summary>Unit-height tapered smooth cylinder centered at the origin: radius 0.5 at y -0.5, 0.5*topScale at y +0.5.</summary>
        public static Mesh TaperedCylinder(int sides = 20, float topScale = 0.55f)
        {
            sides = Mathf.Clamp(sides, 3, 48);
            topScale = Mathf.Clamp(topScale, 0.05f, 1.5f);
            string key = "tap" + sides + "_" + Mathf.RoundToInt(topScale * 100f);
            return Get(key, () =>
            {
                List<Vector3> v = new List<Vector3>(sides * 2 + sides * 2 + 2);
                List<int> tris = new List<int>(sides * 12);
                float rt = 0.5f * topScale;
                for (int i = 0; i < sides; i++)
                {
                    float a = 2f * Mathf.PI * i / sides;
                    float cx = Mathf.Cos(a), sz = Mathf.Sin(a);
                    v.Add(new Vector3(cx * rt, 0.5f, sz * rt));
                    v.Add(new Vector3(cx * 0.5f, -0.5f, sz * 0.5f));
                }
                for (int i = 0; i < sides; i++)
                {
                    int a = i * 2, b = ((i + 1) % sides) * 2, c = ((i + 1) % sides) * 2 + 1, d = i * 2 + 1;
                    TriOrient(tris, a, b, c, v, Vector3.zero);
                    TriOrient(tris, a, c, d, v, Vector3.zero);
                }
                for (int s = -1; s <= 1; s += 2)
                {
                    float rad = s > 0 ? rt : 0.5f;
                    int center = v.Count;
                    v.Add(new Vector3(0f, 0.5f * s, 0f));
                    int ringBase = v.Count;
                    for (int i = 0; i < sides; i++)
                    {
                        float a = 2f * Mathf.PI * i / sides;
                        v.Add(new Vector3(Mathf.Cos(a) * rad, 0.5f * s, Mathf.Sin(a) * rad));
                    }
                    for (int i = 0; i < sides; i++)
                    {
                        int a = ringBase + i, b = ringBase + (i + 1) % sides;
                        TriOrient(tris, center, a, b, v, Vector3.zero);
                    }
                }
                List<Vector3> norms = AccumulateNormals(v, new List<int>[] { tris });
                return FinishMesh(v, norms, new List<int>[] { tris });
            });
        }

        // ------------------------------------------------------------------ beveled box

        /// <summary>Unit cube (1 x 1 x 1, centered) with chamfered edges &amp; corners; bevel is the chamfer size as a
        /// fraction of the half-size (0.08 = 8 % of 0.5). Crisp flat faces with flat bevel faces (44 triangles).</summary>
        public static Mesh BeveledBox(float bevel = 0.08f)
        {
            float b = Mathf.Clamp(bevel, 0.01f, 0.32f);
            int bk = Mathf.RoundToInt(b * 1000f);
            return Get("bev" + bk, () =>
            {
                float h = 0.5f, i = 0.5f - b;
                List<Vector3> v = new List<Vector3>(256);
                List<Vector3> n = new List<Vector3>(256);
                List<int> tris = new List<int>(132);
                Vector3 inside = Vector3.zero;
                // 6 main faces (inset squares)
                FlatQuadInside(v, n, tris, new Vector3(-i, -i, h), new Vector3(-i, i, h), new Vector3(i, i, h), new Vector3(i, -i, h), inside);   // +Z
                FlatQuadInside(v, n, tris, new Vector3(i, -i, -h), new Vector3(i, i, -h), new Vector3(-i, i, -h), new Vector3(-i, -i, -h), inside); // -Z
                FlatQuadInside(v, n, tris, new Vector3(h, -i, -i), new Vector3(h, i, -i), new Vector3(h, i, i), new Vector3(h, -i, i), inside);     // +X
                FlatQuadInside(v, n, tris, new Vector3(-h, -i, i), new Vector3(-h, i, i), new Vector3(-h, i, -i), new Vector3(-h, -i, -i), inside); // -X
                FlatQuadInside(v, n, tris, new Vector3(-i, h, -i), new Vector3(-i, h, i), new Vector3(i, h, i), new Vector3(i, h, -i), inside);     // +Y
                FlatQuadInside(v, n, tris, new Vector3(-i, -h, i), new Vector3(-i, -h, -i), new Vector3(i, -h, -i), new Vector3(i, -h, i), inside); // -Y
                // 12 edge bevels
                for (int sa = -1; sa <= 1; sa += 2)
                {
                    for (int sb = -1; sb <= 1; sb += 2)
                    {
                        float fa = sa * h, fb = sb * h, ia = sa * i, ib = sb * i;
                        // edges along Z (faces X and Y)
                        FlatQuadInside(v, n, tris,
                            new Vector3(fa, ib, -i), new Vector3(fa, ib, i), new Vector3(ia, fb, i), new Vector3(ia, fb, -i), inside);
                        // edges along Y (faces X and Z)
                        FlatQuadInside(v, n, tris,
                            new Vector3(fa, -i, ib), new Vector3(fa, i, ib), new Vector3(ia, i, fb), new Vector3(ia, -i, fb), inside);
                        // edges along X (faces Y and Z)
                        FlatQuadInside(v, n, tris,
                            new Vector3(-i, fa, ib), new Vector3(i, fa, ib), new Vector3(i, ia, fb), new Vector3(-i, ia, fb), inside);
                    }
                }
                // 8 corner triangles
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    for (int sy = -1; sy <= 1; sy += 2)
                    {
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Vector3 px = new Vector3(sx * h, sy * i, sz * i);
                            Vector3 py = new Vector3(sx * i, sy * h, sz * i);
                            Vector3 pz = new Vector3(sx * i, sy * i, sz * h);
                            FlatTriRef(v, n, tris, px, py, pz, (px + py + pz) / 3f - inside);
                        }
                    }
                }
                return FinishMesh(v, n, new List<int>[] { tris });
            });
        }

        // ------------------------------------------------------------------ curved awning + arch panel

        /// <summary>Curved canvas awning panel in its own local frame: X = width (centered), top edge attached at
        /// y = 0 / z = 0, curving down (-Y) and out (+Z) along a quarter ellipse to (y = -drop, z = depth).
        /// Outer + inner skins, front lip, wall lip and both end caps; thickness centered on the arc.</summary>
        public static Mesh CurvedAwning(float width, float depth, float drop, float thickness = 0.05f, int segs = 10)
        {
            float w = Mathf.Max(0.2f, width), dp = Mathf.Max(0.1f, depth), dr = Mathf.Max(0.1f, drop), th = Mathf.Clamp(thickness, 0.01f, 0.4f);
            segs = Mathf.Clamp(segs, 4, 24);
            string key = "awn" + Mathf.RoundToInt(w * 20f) + "_" + Mathf.RoundToInt(dp * 20f) + "_" + Mathf.RoundToInt(dr * 20f) + "_" + Mathf.RoundToInt(th * 200f) + "_" + segs;
            return Get(key, () =>
            {
                List<Vector3> v = new List<Vector3>((segs + 1) * 4 * 6);
                List<Vector3> n = new List<Vector3>((segs + 1) * 4 * 6);
                List<int> tris = new List<int>(segs * 48);
                float xl = -w * 0.5f, xr = w * 0.5f;
                Vector3[] poL = new Vector3[segs + 1], poR = new Vector3[segs + 1], piL = new Vector3[segs + 1], piR = new Vector3[segs + 1];
                Vector3[] nrm = new Vector3[segs + 1];
                for (int i = 0; i <= segs; i++)
                {
                    float t = (float)i / segs;
                    float ang = t * Mathf.PI * 0.5f;
                    float y = -dr * Mathf.Sin(ang);
                    float z = dp * (1f - Mathf.Cos(ang));
                    Vector3 tyz = new Vector3(0f, -dr * Mathf.Cos(ang), dp * Mathf.Sin(ang));
                    Vector3 nv = new Vector3(0f, tyz.z, -tyz.y);
                    float nl = nv.magnitude;
                    nv = nl > 1e-6f ? nv / nl : Vector3.forward;
                    nrm[i] = nv;
                    Vector3 c = new Vector3(0f, y, z);
                    Vector3 outer = c + nv * (th * 0.5f), inner = c - nv * (th * 0.5f);
                    poL[i] = outer + new Vector3(xl, 0f, 0f); poR[i] = outer + new Vector3(xr, 0f, 0f);
                    piL[i] = inner + new Vector3(xl, 0f, 0f); piR[i] = inner + new Vector3(xr, 0f, 0f);
                }
                for (int i = 0; i < segs; i++)
                {
                    Vector3 nm = nrm[i] + nrm[i + 1];
                    FlatQuadRef(v, n, tris, poL[i], poR[i], poR[i + 1], poL[i + 1], nm);       // outer skin
                    FlatQuadRef(v, n, tris, piL[i], piR[i], piR[i + 1], piL[i + 1], -nm);      // inner skin
                    // side caps
                    FlatQuadRef(v, n, tris, poL[i], piL[i], piL[i + 1], poL[i + 1], Vector3.left);
                    FlatQuadRef(v, n, tris, poR[i], piR[i], piR[i + 1], poR[i + 1], Vector3.right);
                }
                // front lip (arc end) + wall lip (arc start)
                FlatQuadRef(v, n, tris, poL[segs], poR[segs], piR[segs], piL[segs], Vector3.forward);
                FlatQuadRef(v, n, tris, poL[0], poR[0], piR[0], piL[0], Vector3.up);
                return FinishMesh(v, n, new List<int>[] { tris });
            });
        }

        /// <summary>Unit arched panel (X -0.5..0.5, Y -0.5..0.5 with semicircular top above y = 0, Z -0.5..0.5):
        /// scale it to (width, height, thickness). Used for arched windows / doors / fanlights.</summary>
        public static Mesh ArchPanel(int segs = 10)
        {
            segs = Mathf.Clamp(segs, 4, 24);
            string key = "arch" + segs;
            return Get(key, () =>
            {
                List<Vector3> outline = new List<Vector3>(segs + 3);
                outline.Add(new Vector3(-0.5f, -0.5f, 0f));
                outline.Add(new Vector3(0.5f, -0.5f, 0f));
                for (int i = 0; i <= segs; i++)
                {
                    float a = Mathf.PI * i / segs;
                    outline.Add(new Vector3(0.5f * Mathf.Cos(a), 0.5f * Mathf.Sin(a), 0f));
                }
                Vector3 inside = new Vector3(0f, -0.15f, 0f);
                List<Vector3> v = new List<Vector3>(256);
                List<Vector3> n = new List<Vector3>(256);
                List<int> tris = new List<int>(160);
                for (int side = 0; side < 2; side++)
                {
                    float z = side == 0 ? 0.5f : -0.5f;
                    Vector3 outRef = new Vector3(0f, 0f, side == 0 ? 1f : -1f);
                    Vector3 c = new Vector3(0f, -0.1f, z);
                    for (int i = 0; i < outline.Count; i++)
                    {
                        Vector3 a = outline[i] + new Vector3(0f, 0f, z);
                        Vector3 b = outline[(i + 1) % outline.Count] + new Vector3(0f, 0f, z);
                        FlatTriRef(v, n, tris, c, a, b, outRef);
                    }
                }
                int oc = outline.Count;
                for (int i = 0; i < oc; i++)
                {
                    Vector3 a = outline[i], b = outline[(i + 1) % oc];
                    Vector3 a0 = a + new Vector3(0f, 0f, 0.5f), a1 = a + new Vector3(0f, 0f, -0.5f);
                    Vector3 b0 = b + new Vector3(0f, 0f, 0.5f), b1 = b + new Vector3(0f, 0f, -0.5f);
                    Vector3 mid = (a + b) * 0.5f;
                    FlatQuadRef(v, n, tris, a0, b0, b1, a1, mid - inside);
                }
                return FinishMesh(v, n, new List<int>[] { tris });
            });
        }

        // ------------------------------------------------------------------ high-poly sedan shell

        /// <summary>Smooth 2-submesh sedan shell (metres, origin at ground center, +Z front, ~4.5 m long, 1.84 m wide,
        /// 1.45 m tall): submesh 0 = body paint (lower body loft + roof band), submesh 1 = dark glass (sloped
        /// windshield, rear glass, side windows). Wheels / bumpers / lights are added by the caller.</summary>
        public static Mesh CarShell()
        {
            return Get("carshell", () =>
            {
                List<Vector3> verts = new List<Vector3>(512);
                List<int> paint = new List<int>(900);
                List<int> glass = new List<int>(600);
                AddLoft(verts, paint, glass, 0.42f, 18,
                    new float[] { -2.24f, -2.10f, -1.55f, -0.55f, 0.55f, 1.55f, 2.10f, 2.24f },
                    new float[] { 0.62f, 0.80f, 0.87f, 0.88f, 0.88f, 0.86f, 0.79f, 0.62f },
                    new float[] { 0.62f, 0.60f, 0.58f, 0.57f, 0.57f, 0.55f, 0.53f, 0.52f },
                    new float[] { 0.16f, 0.25f, 0.28f, 0.28f, 0.28f, 0.25f, 0.21f, 0.14f },
                    -999f);
                int bodyVerts = verts.Count;
                AddLoft(verts, paint, glass, 0.50f, 18,
                    new float[] { 1.10f, 0.54f, 0.05f, -0.52f, -1.02f, -1.38f },
                    new float[] { 0.76f, 0.70f, 0.68f, 0.70f, 0.76f, 0.72f },
                    new float[] { 0.85f, 1.12f, 1.17f, 1.14f, 0.93f, 0.86f },
                    new float[] { 0.05f, 0.26f, 0.28f, 0.26f, 0.10f, 0.04f },
                    1.23f);
                // keep body normals from bleeding into the cabin: recompute each block separately
                RecomputeNormalsRange(verts, new List<int>[] { paint, glass }, 0, bodyVerts);
                RecomputeNormalsRange(verts, new List<int>[] { paint, glass }, bodyVerts, verts.Count);
                return FinishMesh(verts, _lastNormals, new List<int>[] { paint, glass });
            });
        }

        private static List<Vector3> _lastNormals;

        private static void RecomputeNormalsRange(List<Vector3> verts, List<int>[] trisPerSub, int from, int to)
        {
            if (_lastNormals == null || _lastNormals.Count != verts.Count)
            {
                _lastNormals = new List<Vector3>(verts.Count);
                for (int i = 0; i < verts.Count; i++) _lastNormals.Add(Vector3.up);
            }
            for (int i = from; i < to; i++) _lastNormals[i] = Vector3.zero;
            for (int s = 0; s < trisPerSub.Length; s++)
            {
                List<int> tris = trisPerSub[s];
                for (int i = 0; i + 2 < tris.Count; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                    if ((a < from || a >= to) && (b < from || b >= to) && (c < from || c >= to)) continue;
                    Vector3 fn = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
                    if (a >= from && a < to) _lastNormals[a] += fn;
                    if (b >= from && b < to) _lastNormals[b] += fn;
                    if (c >= from && c < to) _lastNormals[c] += fn;
                }
            }
            for (int i = from; i < to; i++)
            {
                Vector3 nn = _lastNormals[i];
                float len = nn.magnitude;
                _lastNormals[i] = len > 1e-9f ? nn / len : Vector3.up;
            }
        }

        /// <summary>Adds one superellipse loft (rings along Z) to verts; triangles go to paint (avg y >= glassBelowY)
        /// or glass (avg y &lt; glassBelowY). Caps always glass for cabin lofts / paint when glassBelowY is tiny.</summary>
        private static void AddLoft(List<Vector3> verts, List<int> paint, List<int> glass, float power, int ringPts,
            float[] zs, float[] hws, float[] ycs, float[] hys, float glassBelowY)
        {
            int rings = zs.Length;
            int baseIdx = verts.Count;
            for (int r = 0; r < rings; r++)
            {
                for (int k = 0; k < ringPts; k++)
                {
                    float t = 2f * Mathf.PI * k / ringPts;
                    float cx = Mathf.Cos(t), sy = Mathf.Sin(t);
                    float ex = Mathf.Sign(cx) * Mathf.Pow(Mathf.Abs(cx), power);
                    float ey = Mathf.Sign(sy) * Mathf.Pow(Mathf.Abs(sy), power);
                    verts.Add(new Vector3(hws[r] * ex, ycs[r] + hys[r] * ey, zs[r]));
                }
            }
            bool hasGlass = glassBelowY > -900f;
            for (int r = 0; r < rings - 1; r++)
            {
                Vector3 inside = new Vector3(0f, (ycs[r] + ycs[r + 1]) * 0.5f, (zs[r] + zs[r + 1]) * 0.5f);
                for (int k = 0; k < ringPts; k++)
                {
                    int a = baseIdx + r * ringPts + k;
                    int b = baseIdx + r * ringPts + (k + 1) % ringPts;
                    int c = baseIdx + (r + 1) * ringPts + (k + 1) % ringPts;
                    int d = baseIdx + (r + 1) * ringPts + k;
                    float avgY = (verts[a].y + verts[b].y + verts[c].y + verts[d].y) * 0.25f;
                    List<int> sub = (hasGlass && avgY < glassBelowY) ? glass : paint;
                    TriOrient(sub, a, b, c, verts, inside);
                    TriOrient(sub, a, c, d, verts, inside);
                }
            }
            // end caps
            for (int e = 0; e < 2; e++)
            {
                int r = e == 0 ? 0 : rings - 1;
                int ci = verts.Count;
                verts.Add(new Vector3(0f, ycs[r], zs[r]));
                Vector3 inside = new Vector3(0f, ycs[r], zs[r] + (e == 0 ? 0.05f : -0.05f));
                List<int> sub = hasGlass ? glass : paint;
                for (int k = 0; k < ringPts; k++)
                {
                    int a = baseIdx + r * ringPts + k;
                    int b = baseIdx + r * ringPts + (k + 1) % ringPts;
                    TriOrient(sub, ci, a, b, verts, inside);
                }
            }
        }
    }
}
