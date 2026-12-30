using System;
using System.Collections.Generic;
using UnityEngine;

namespace Underlord.Gameplay.Characters
{
    /// <summary>
    /// Pure geometry output of the procedural character builder: indexed per kit colour.
    /// Triangles are concatenated in submesh order; SubMeshCounts[s] is the number of triangle INDICES
    /// belonging to submesh s (a multiple of 3; the sum equals Triangles.Length) and SubMeshColors[s]
    /// is the KitColor that submesh paints (palette slot or fixed kit constant). Submeshes exist only
    /// for colours the recipe's pieces actually use, ascending by KitColor.
    /// </summary>
    public struct MeshData
    {
        public Vector3[] Vertices;
        public Vector3[] Normals;
        public Vector2[] UVs;
        public int[] Triangles;
        public int[] SubMeshCounts;
        public KitColor[] SubMeshColors;

        /// <summary>Total triangle count (Triangles.Length / 3).</summary>
        public int TriangleCount { get { return Triangles == null ? 0 : Triangles.Length / 3; } }

        public int VertexCount { get { return Vertices == null ? 0 : Vertices.Length; } }

        public int SubMeshCount { get { return SubMeshCounts == null ? 0 : SubMeshCounts.Length; } }
    }

    /// <summary>
    /// Engine-free geometry: PartPiece list -> MeshData. High-poly "Riot-look" forms: crisp planar
    /// bevels on boxes / prisms (chamfered octagonal cross-sections, beveled rims, hard-edged faces),
    /// tapered thick-to-thin capsules with rounded dome caps, smooth custom vertex normals across
    /// rounded surfaces (lathes, capsule/ring bands) with crease clamping so every normal stays close
    /// to its face, and flat faces everywhere a plane must read crisp. Simple per-face UVs, one submesh
    /// per used kit colour.
    ///
    /// Every triangle is emitted in the order (a, b, c) with Cross(b - a, c - a) pointing outward,
    /// which is Unity's front-facing convention (clockwise seen from outside). Stored vertex normals
    /// are unit length and always within 0.9 dot of their triangle's geometric normal.
    ///
    /// PartPiece.Style selects the detail level of box / prism pieces:
    ///   0 = kit default: octagonal chamfered cross-section + beveled top and bottom rims (box 60, prism 60 tris)
    ///   1 = light: rectangular cross-section, single top bevel (box 20) / octagonal flat-capped prism (28)
    ///   2 = light double bevel: rectangular, top + bottom bevel (box 28) / octagonal flat-capped prism (28)
    ///   3 = plain: the original 12-triangle box / prism (budget-tight detail pieces)
    ///   4 = vertical chamfer only: octagonal cross-section, flat caps (box 28)
    ///
    /// BuildBody and BuildHead are the two meshes ProceduralCharacter puts on the root and on the
    /// "Head" child (head vertices are relative to the neck pivot at (0, HeadPivotY * HeightScale, 0)
    /// so CustomerEffects' Big Head scales the head around the neck). BuildCombined is for bounds and
    /// triangle-budget checks. Pieces are already in final metres: CharacterKit applied HeightScale.
    /// </summary>
    public static class CharacterMeshBuilder
    {
        /// <summary>Hard triangle cap per character (body + head, all details included).</summary>
        public const int HardTriangleCap = 12000;

        /// <summary>Body mesh (base, top, apron, bottom, shoes, carried accessories) in character space, feet on y = 0.</summary>
        public static MeshData BuildBody(CharacterRecipe recipe)
        {
            if (recipe == null) throw new ArgumentNullException("recipe");
            List<PartPiece> pieces = CharacterKit.Build(recipe);
            KitColor[] colors = CharacterKit.UsedColors(pieces);
            return BuildFromPieces(pieces, colors, MeshGroup.Body, 0f);
        }

        /// <summary>Head mesh (head, hair, facial hair, hat, glasses) relative to the neck pivot (0, HeadPivotY * HeightScale, 0).</summary>
        public static MeshData BuildHead(CharacterRecipe recipe)
        {
            if (recipe == null) throw new ArgumentNullException("recipe");
            List<PartPiece> pieces = CharacterKit.Build(recipe);
            KitColor[] colors = CharacterKit.UsedColors(pieces);
            float pivotY = CharacterKit.HeadPivotY * (recipe.HeightScale > 0f ? recipe.HeightScale : 1f);
            return BuildFromPieces(pieces, colors, MeshGroup.Head, pivotY);
        }

        /// <summary>Body + head in character space (head NOT shifted), for bounds and total triangle counts.</summary>
        public static MeshData BuildCombined(CharacterRecipe recipe)
        {
            if (recipe == null) throw new ArgumentNullException("recipe");
            List<PartPiece> pieces = CharacterKit.Build(recipe);
            KitColor[] colors = CharacterKit.UsedColors(pieces);
            MeshData body = BuildFromPieces(pieces, colors, MeshGroup.Body, 0f);
            MeshData head = BuildFromPieces(pieces, colors, MeshGroup.Head, 0f);
            return Concat(body, head);
        }

        /// <summary>
        /// Emits every piece of <paramref name="pieces"/> (any MeshGroup) as one mesh in the pieces' own final
        /// space (no pivot shift, no group filter). Used for the imported-model detail overlay
        /// (CharacterDetailOverlay), whose pieces are already in model-local / Head-local metres.
        /// Submeshes exist only for colours the pieces use, ascending by KitColor (CharacterKit.UsedColors).
        /// </summary>
        public static MeshData BuildPieces(List<PartPiece> pieces)
        {
            if (pieces == null) throw new ArgumentNullException("pieces");
            KitColor[] colors = CharacterKit.UsedColors(pieces);
            Writer w = new Writer(colors);
            for (int i = 0; i < pieces.Count; i++) EmitPiece(w, pieces[i], 0f);
            return w.ToMeshData();
        }

        /// <summary>
        /// Emits one mesh group in final metres. <paramref name="colors"/> fixes the submesh order (use
        /// CharacterKit.UsedColors on the full piece list); <paramref name="pivotY"/> shifts every vertex
        /// down by that many metres (the head mesh uses the neck pivot so Big Head scales around the neck).
        /// </summary>
        public static MeshData BuildFromPieces(List<PartPiece> pieces, KitColor[] colors, MeshGroup group, float pivotY)
        {
            if (pieces == null) throw new ArgumentNullException("pieces");
            Writer w = new Writer(colors);
            for (int i = 0; i < pieces.Count; i++)
            {
                PartPiece p = pieces[i];
                if (p.Group != group) continue;
                EmitPiece(w, p, pivotY);
            }
            return w.ToMeshData();
        }

        /// <summary>Concatenates two MeshData with the same submesh layout (b's indices offset, counts added per submesh).</summary>
        public static MeshData Concat(MeshData a, MeshData b)
        {
            int av = a.Vertices != null ? a.Vertices.Length : 0;
            int bv = b.Vertices != null ? b.Vertices.Length : 0;
            int at = a.Triangles != null ? a.Triangles.Length : 0;
            int bt = b.Triangles != null ? b.Triangles.Length : 0;
            int sub = a.SubMeshCounts != null ? a.SubMeshCounts.Length : 0;

            MeshData result = new MeshData();
            result.Vertices = new Vector3[av + bv];
            result.Normals = new Vector3[av + bv];
            result.UVs = new Vector2[av + bv];
            result.Triangles = new int[at + bt];
            result.SubMeshCounts = new int[sub];
            result.SubMeshColors = new KitColor[sub];

            for (int i = 0; i < av; i++)
            {
                result.Vertices[i] = a.Vertices[i];
                result.Normals[i] = a.Normals[i];
                result.UVs[i] = a.UVs[i];
            }
            for (int i = 0; i < bv; i++)
            {
                result.Vertices[av + i] = b.Vertices[i];
                result.Normals[av + i] = b.Normals[i];
                result.UVs[av + i] = b.UVs[i];
            }
            for (int i = 0; i < at; i++) result.Triangles[i] = a.Triangles[i];
            for (int i = 0; i < bt; i++) result.Triangles[at + i] = b.Triangles[i] + av;

            for (int s = 0; s < sub; s++)
            {
                int bc = b.SubMeshCounts != null && s < b.SubMeshCounts.Length ? b.SubMeshCounts[s] : 0;
                result.SubMeshCounts[s] = a.SubMeshCounts[s] + bc;
                result.SubMeshColors[s] = a.SubMeshColors[s];
            }
            return result;
        }

        // ---------------------------------------------------------------------------------------------
        //  Emission
        // ---------------------------------------------------------------------------------------------

        private sealed class Writer
        {
            private readonly int _subMeshCount;
            private readonly KitColor[] _order;
            private readonly int[] _slotToSubMesh = new int[KitColors.Count];
            public readonly List<Vector3>[] Verts;
            public readonly List<Vector3>[] Normals;
            public readonly List<Vector2>[] Uvs;
            public readonly List<int>[] Tris;

            public Writer(KitColor[] colors)
            {
                KitColor[] order = colors ?? new KitColor[0];
                _order = order;
                _subMeshCount = order.Length;
                Verts = new List<Vector3>[_subMeshCount];
                Normals = new List<Vector3>[_subMeshCount];
                Uvs = new List<Vector2>[_subMeshCount];
                Tris = new List<int>[_subMeshCount];
                for (int s = 0; s < KitColors.Count; s++) _slotToSubMesh[s] = -1;
                for (int i = 0; i < _subMeshCount; i++)
                {
                    Verts[i] = new List<Vector3>(64);
                    Normals[i] = new List<Vector3>(64);
                    Uvs[i] = new List<Vector2>(64);
                    Tris[i] = new List<int>(128);
                    int c = (int)order[i];
                    if (c >= 0 && c < _slotToSubMesh.Length) _slotToSubMesh[c] = i;
                }
            }

            private int SubMeshOf(KitColor color)
            {
                int c = (int)color;
                if (c < 0 || c >= _slotToSubMesh.Length) return -1;
                return _slotToSubMesh[c];
            }

            public void AddTri(KitColor color, Vector3 a, Vector3 b, Vector3 c)
            {
                int s = SubMeshOf(color);
                if (s < 0) return;
                Vector3 n = Vector3.Cross(b - a, c - a);
                float len = n.magnitude;
                if (!(len > 1e-12f) || float.IsNaN(len) || float.IsInfinity(len)) return;
                n = n / len;

                List<Vector3> v = Verts[s];
                List<Vector3> nr = Normals[s];
                List<Vector2> uv = Uvs[s];
                List<int> tr = Tris[s];
                int b0 = v.Count;

                v.Add(a); v.Add(b); v.Add(c);
                nr.Add(n); nr.Add(n); nr.Add(n);
                uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(1f, 0f)); uv.Add(new Vector2(0.5f, 1f));
                tr.Add(b0); tr.Add(b0 + 1); tr.Add(b0 + 2);
            }

            /// <summary>Triangle with custom (smooth) vertex normals; each normal is clamped to within 0.9 dot of the face normal.</summary>
            public void AddTriSmooth(KitColor color, Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc)
            {
                int s = SubMeshOf(color);
                if (s < 0) return;
                Vector3 face = Vector3.Cross(b - a, c - a);
                float len = face.magnitude;
                if (!(len > 1e-12f) || float.IsNaN(len) || float.IsInfinity(len)) return;
                face = face / len;
                na = SanitizeNormal(na, face);
                nb = SanitizeNormal(nb, face);
                nc = SanitizeNormal(nc, face);

                List<Vector3> v = Verts[s];
                List<Vector3> nr = Normals[s];
                List<Vector2> uv = Uvs[s];
                List<int> tr = Tris[s];
                int b0 = v.Count;

                v.Add(a); v.Add(b); v.Add(c);
                nr.Add(na); nr.Add(nb); nr.Add(nc);
                uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(1f, 0f)); uv.Add(new Vector2(0.5f, 1f));
                tr.Add(b0); tr.Add(b0 + 1); tr.Add(b0 + 2);
            }

            /// <summary>Quad corners in order a, b, c, d with Cross(b - a, c - a) pointing outward.</summary>
            public void AddQuad(KitColor color, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int s = SubMeshOf(color);
                if (s < 0) return;
                Vector3 n = Vector3.Cross(b - a, c - a);
                float len = n.magnitude;
                if (!(len > 1e-12f) || float.IsNaN(len) || float.IsInfinity(len)) return;
                n = n / len;

                List<Vector3> v = Verts[s];
                List<Vector3> nr = Normals[s];
                List<Vector2> uv = Uvs[s];
                List<int> tr = Tris[s];
                int b0 = v.Count;

                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                nr.Add(n); nr.Add(n); nr.Add(n); nr.Add(n);
                uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(1f, 0f)); uv.Add(new Vector2(1f, 1f)); uv.Add(new Vector2(0f, 1f));
                tr.Add(b0); tr.Add(b0 + 1); tr.Add(b0 + 2);
                tr.Add(b0); tr.Add(b0 + 2); tr.Add(b0 + 3);
            }

            public MeshData ToMeshData()
            {
                int totalVerts = 0;
                int totalTris = 0;
                for (int s = 0; s < _subMeshCount; s++)
                {
                    totalVerts += Verts[s].Count;
                    totalTris += Tris[s].Count;
                }

                MeshData m = new MeshData();
                m.Vertices = new Vector3[totalVerts];
                m.Normals = new Vector3[totalVerts];
                m.UVs = new Vector2[totalVerts];
                m.Triangles = new int[totalTris];
                m.SubMeshCounts = new int[_subMeshCount];
                m.SubMeshColors = new KitColor[_subMeshCount];
                for (int s = 0; s < _subMeshCount; s++) m.SubMeshColors[s] = _order[s];

                int vOffset = 0;
                int tOffset = 0;
                for (int s = 0; s < _subMeshCount; s++)
                {
                    List<Vector3> v = Verts[s];
                    for (int i = 0; i < v.Count; i++)
                    {
                        m.Vertices[vOffset + i] = v[i];
                        m.Normals[vOffset + i] = Normals[s][i];
                        m.UVs[vOffset + i] = Uvs[s][i];
                    }
                    List<int> tr = Tris[s];
                    for (int i = 0; i < tr.Count; i++) m.Triangles[tOffset + i] = tr[i] + vOffset;
                    m.SubMeshCounts[s] = tr.Count;
                    vOffset += v.Count;
                    tOffset += tr.Count;
                }
                return m;
            }
        }

        private struct PieceTransform
        {
            public float RotX, RotY, RotZ;
            public float Tx, Ty, Tz;

            public Vector3 Map(float lx, float ly, float lz)
            {
                float ox, oy, oz;
                CharacterKit.RotateEuler(lx, ly, lz, RotX, RotY, RotZ, out ox, out oy, out oz);
                return new Vector3(ox + Tx, oy + Ty, oz + Tz);
            }

            public Vector3 MapDir(float lx, float ly, float lz)
            {
                float ox, oy, oz;
                CharacterKit.RotateEuler(lx, ly, lz, RotX, RotY, RotZ, out ox, out oy, out oz);
                return new Vector3(ox, oy, oz);
            }
        }

        private static void EmitPiece(Writer w, PartPiece p, float pivotY)
        {
            if (!IsFinite(p.X) || !IsFinite(p.Y) || !IsFinite(p.Z) || !IsFinite(p.SizeX) || !IsFinite(p.SizeY) || !IsFinite(p.SizeZ)) return;

            PieceTransform t = new PieceTransform();
            t.RotX = p.RotX; t.RotY = p.RotY; t.RotZ = p.RotZ;
            t.Tx = p.X;
            t.Ty = p.Y - pivotY;
            t.Tz = p.Z;

            switch (p.Kind)
            {
                case PrimitiveKind.Box:
                    EmitBox(w, p, t);
                    break;
                case PrimitiveKind.TaperedPrism:
                    EmitPrism(w, p, t);
                    break;
                case PrimitiveKind.Capsule:
                    EmitCapsule(w, p, t);
                    break;
                case PrimitiveKind.Ring:
                    EmitRing(w, p, t);
                    break;
                case PrimitiveKind.Lathe:
                    EmitLathe(w, p, t);
                    break;
            }
        }

        private static bool IsFinite(float v)
        {
            return !float.IsNaN(v) && !float.IsInfinity(v);
        }

        // ---------------------------------------------------------------------------------------------
        //  Crisp beveled boxes / tapered prisms (flat faces, chamfered edges)
        // ---------------------------------------------------------------------------------------------

        /// <summary>Rectangle cross-section at height y, half extents ax / az, corner order +Z -> +X -> -Z -> -X.</summary>
        private static Vector3[] RectRing(float y, float ax, float az)
        {
            return new[]
            {
                new Vector3(ax, y, az),
                new Vector3(ax, y, -az),
                new Vector3(-ax, y, -az),
                new Vector3(-ax, y, az)
            };
        }

        /// <summary>Octagonal cross-section (rectangle with the 4 vertical edges chamfered by c) at height y.</summary>
        private static Vector3[] OctRing(float y, float ax, float az, float c)
        {
            float min = ax < az ? ax : az;
            float maxC = min * 0.45f;
            if (c > maxC) c = maxC;
            if (c < 1e-5f) c = min * 0.05f;
            float ix = ax - c, iz = az - c;
            return new[]
            {
                new Vector3(ix, y, az),
                new Vector3(ax, y, iz),
                new Vector3(ax, y, -iz),
                new Vector3(ix, y, -az),
                new Vector3(-ix, y, -az),
                new Vector3(-ax, y, -iz),
                new Vector3(-ax, y, iz),
                new Vector3(-ix, y, az)
            };
        }

        private static void EmitCap(Writer w, KitColor color, PieceTransform t, Vector3[] ring, bool top)
        {
            int n = ring.Length;
            if (n < 3) return;
            Vector3 p0 = t.Map(ring[0].x, ring[0].y, ring[0].z);
            for (int i = 1; i < n - 1; i++)
            {
                Vector3 pi = t.Map(ring[i].x, ring[i].y, ring[i].z);
                Vector3 pj = t.Map(ring[i + 1].x, ring[i + 1].y, ring[i + 1].z);
                if (top) w.AddTri(color, p0, pi, pj);
                else w.AddTri(color, p0, pj, pi);
            }
        }

        private static void EmitBand(Writer w, KitColor color, PieceTransform t, Vector3[] lower, Vector3[] upper)
        {
            int n = lower.Length;
            for (int j = 0; j < n; j++)
            {
                int k = j + 1 == n ? 0 : j + 1;
                Vector3 a = t.Map(lower[j].x, lower[j].y, lower[j].z);
                Vector3 b = t.Map(lower[k].x, lower[k].y, lower[k].z);
                Vector3 c = t.Map(upper[k].x, upper[k].y, upper[k].z);
                Vector3 d = t.Map(upper[j].x, upper[j].y, upper[j].z);
                w.AddQuad(color, a, b, c, d);
            }
        }

        private static void EmitPlainBox(Writer w, KitColor s, PieceTransform t, float hx, float hy, float hz)
        {
            // +Z front
            w.AddQuad(s, t.Map(-hx, -hy, hz), t.Map(hx, -hy, hz), t.Map(hx, hy, hz), t.Map(-hx, hy, hz));
            // -Z back
            w.AddQuad(s, t.Map(hx, -hy, -hz), t.Map(-hx, -hy, -hz), t.Map(-hx, hy, -hz), t.Map(hx, hy, -hz));
            // +X right
            w.AddQuad(s, t.Map(hx, -hy, hz), t.Map(hx, -hy, -hz), t.Map(hx, hy, -hz), t.Map(hx, hy, hz));
            // -X left
            w.AddQuad(s, t.Map(-hx, -hy, -hz), t.Map(-hx, -hy, hz), t.Map(-hx, hy, hz), t.Map(-hx, hy, -hz));
            // +Y top
            w.AddQuad(s, t.Map(-hx, hy, hz), t.Map(hx, hy, hz), t.Map(hx, hy, -hz), t.Map(-hx, hy, -hz));
            // -Y bottom
            w.AddQuad(s, t.Map(-hx, -hy, -hz), t.Map(hx, -hy, -hz), t.Map(hx, -hy, hz), t.Map(-hx, -hy, hz));
        }

        private static void EmitBox(Writer w, PartPiece p, PieceTransform t)
        {
            float hx = p.SizeX * 0.5f, hy = p.SizeY * 0.5f, hz = p.SizeZ * 0.5f;
            if (!(hx > 0f) || !(hy > 0f) || !(hz > 0f)) return;
            KitColor s = p.Color;
            int style = p.Style;
            float minH = hx < hz ? hx : hz;

            if (style == 3)
            {
                EmitPlainBox(w, s, t, hx, hy, hz);
                return;
            }

            if (style == 1 || style == 2)
            {
                // light bevel: rectangular cross-section, single (1) or double (2) beveled rim
                float e = hy * 0.3f;
                if (e > minH * 0.2f) e = minH * 0.2f;
                if (!(e > 1e-5f) || e >= hy * 0.8f || e >= minH * 0.7f)
                {
                    EmitPlainBox(w, s, t, hx, hy, hz);
                    return;
                }
                Vector3[] ltFull = RectRing(hy - e, hx, hz);
                Vector3[] ltCap = RectRing(hy, hx - e, hz - e);
                if (style == 2)
                {
                    Vector3[] lbCap = RectRing(-hy, hx - e, hz - e);
                    Vector3[] lbFull = RectRing(-hy + e, hx, hz);
                    EmitCap(w, s, t, lbCap, false);
                    EmitBand(w, s, t, lbCap, lbFull);
                    EmitBand(w, s, t, lbFull, ltFull);
                    EmitBand(w, s, t, ltFull, ltCap);
                    EmitCap(w, s, t, ltCap, true);
                }
                else
                {
                    Vector3[] lbFlat = RectRing(-hy, hx, hz);
                    EmitCap(w, s, t, lbFlat, false);
                    EmitBand(w, s, t, lbFlat, ltFull);
                    EmitBand(w, s, t, ltFull, ltCap);
                    EmitCap(w, s, t, ltCap, true);
                }
                return;
            }

            if (style == 4)
            {
                // vertical-edge chamfer only: octagonal box, flat caps
                float c4 = minH * 0.22f;
                Vector3[] b4 = OctRing(-hy, hx, hz, c4);
                Vector3[] u4 = OctRing(hy, hx, hz, c4);
                EmitCap(w, s, t, b4, false);
                EmitBand(w, s, t, b4, u4);
                EmitCap(w, s, t, u4, true);
                return;
            }

            // style 0 (kit default): octagonal chamfered box with beveled top and bottom rims
            float e0 = hy * 0.28f;
            if (e0 > minH * 0.18f) e0 = minH * 0.18f;
            if (e0 > 0.022f) e0 = 0.022f;
            float c0 = minH * 0.22f;
            float cx = hx - e0, cz = hz - e0;
            if (!(e0 > 1e-5f) || e0 >= hy * 0.85f || !(cx > 1e-5f) || !(cz > 1e-5f) || c0 >= cx * 0.9f || c0 >= cz * 0.9f)
            {
                EmitPlainBox(w, s, t, hx, hy, hz);
                return;
            }
            Vector3[] bcap = OctRing(-hy, cx, cz, c0);
            Vector3[] bfull = OctRing(-hy + e0, hx, hz, c0);
            Vector3[] tfull = OctRing(hy - e0, hx, hz, c0);
            Vector3[] tcap = OctRing(hy, cx, cz, c0);
            EmitCap(w, s, t, bcap, false);
            EmitBand(w, s, t, bcap, bfull);
            EmitBand(w, s, t, bfull, tfull);
            EmitBand(w, s, t, tfull, tcap);
            EmitCap(w, s, t, tcap, true);
        }

        private static void EmitPlainPrism(Writer w, KitColor s, PieceTransform t, float hx0, float hz0, float hy, float hx1, float hz1)
        {
            // +Z front
            w.AddQuad(s, t.Map(-hx0, -hy, hz0), t.Map(hx0, -hy, hz0), t.Map(hx1, hy, hz1), t.Map(-hx1, hy, hz1));
            // +X right
            w.AddQuad(s, t.Map(hx0, -hy, hz0), t.Map(hx0, -hy, -hz0), t.Map(hx1, hy, -hz1), t.Map(hx1, hy, hz1));
            // -Z back
            w.AddQuad(s, t.Map(hx0, -hy, -hz0), t.Map(-hx0, -hy, -hz0), t.Map(-hx1, hy, -hz1), t.Map(hx1, hy, -hz1));
            // -X left
            w.AddQuad(s, t.Map(-hx0, -hy, -hz0), t.Map(-hx0, -hy, hz0), t.Map(-hx1, hy, hz1), t.Map(-hx1, hy, -hz1));
            // +Y top
            w.AddQuad(s, t.Map(-hx1, hy, hz1), t.Map(hx1, hy, hz1), t.Map(hx1, hy, -hz1), t.Map(-hx1, hy, -hz1));
            // -Y bottom
            w.AddQuad(s, t.Map(-hx0, -hy, -hz0), t.Map(hx0, -hy, -hz0), t.Map(hx0, -hy, hz0), t.Map(-hx0, -hy, hz0));
        }

        private static void EmitPrism(Writer w, PartPiece p, PieceTransform t)
        {
            float hx0 = p.SizeX * 0.5f, hz0 = p.SizeZ * 0.5f, hy = p.SizeY * 0.5f;
            float hx1 = hx0 * p.TopScaleX, hz1 = hz0 * p.TopScaleZ;
            if (!(hx0 > 0f) || !(hz0 > 0f) || !(hy > 0f) || !(hx1 > 0f) || !(hz1 > 0f)) return;
            KitColor s = p.Color;
            int style = p.Style;

            if (style == 3)
            {
                EmitPlainPrism(w, s, t, hx0, hz0, hy, hx1, hz1);
                return;
            }

            float min0 = hx0 < hz0 ? hx0 : hz0;
            float min1 = hx1 < hz1 ? hx1 : hz1;
            float minAll = min0 < min1 ? min0 : min1;
            float c0 = min0 * 0.22f;
            float c1 = min1 * 0.22f;

            if (style == 1 || style == 2)
            {
                // octagonal flat-capped tapered prism
                Vector3[] b = OctRing(-hy, hx0, hz0, c0);
                Vector3[] u = OctRing(hy, hx1, hz1, c1);
                EmitCap(w, s, t, b, false);
                EmitBand(w, s, t, b, u);
                EmitCap(w, s, t, u, true);
                return;
            }

            // style 0 (kit default): octagonal lofted prism with beveled top and bottom rims
            float e = hy * 0.26f;
            if (e > minAll * 0.18f) e = minAll * 0.18f;
            if (e > 0.022f) e = 0.022f;
            if (!(e > 1e-5f) || e >= hy * 0.85f || e >= hx0 * 0.5f || e >= hz0 * 0.5f || e >= hx1 * 0.5f || e >= hz1 * 0.5f)
            {
                Vector3[] b0 = OctRing(-hy, hx0, hz0, c0);
                Vector3[] u0 = OctRing(hy, hx1, hz1, c1);
                EmitCap(w, s, t, b0, false);
                EmitBand(w, s, t, b0, u0);
                EmitCap(w, s, t, u0, true);
                return;
            }
            Vector3[] bcap = OctRing(-hy, hx0 - e, hz0 - e, c0);
            Vector3[] bfull = OctRing(-hy + e, hx0, hz0, c0);
            Vector3[] tfull = OctRing(hy - e, hx1, hz1, c1);
            Vector3[] tcap = OctRing(hy, hx1 - e, hz1 - e, c1);
            EmitCap(w, s, t, bcap, false);
            EmitBand(w, s, t, bcap, bfull);
            EmitBand(w, s, t, bfull, tfull);
            EmitBand(w, s, t, tfull, tcap);
            EmitCap(w, s, t, tcap, true);
        }

        // ---------------------------------------------------------------------------------------------
        //  Rounded surfaces: tapered capsules, rings, lathes (smooth normals, crease-clamped)
        // ---------------------------------------------------------------------------------------------

        private static void EmitCapsule(Writer w, PartPiece p, PieceTransform t)
        {
            float rA = p.SizeX, rB = p.SizeZ > 0f ? p.SizeZ : p.SizeX;
            float h = p.SizeY;
            if (!(rA > 0f) || !(rB > 0f) || !(h > 0f)) return;
            int sides = ClampSides(p.Sides, 8);

            float cA = rA * 0.66f;
            float cB = rB * 0.66f;
            float capLimit = h * 0.3f;
            if (cA > capLimit) cA = capLimit;
            if (cB > capLimit) cB = capLimit;
            if (cA + cB > h) { cA = h * 0.25f; cB = h * 0.25f; }

            // pole -> shoulder ring -> full radius ring -> ... -> opposite pole (rounded dome caps, 8 * sides tris)
            float[] radii = { 0f, rA * 0.52f, rA, rB, rB * 0.52f, 0f };
            float[] ys = { -h * 0.5f, -h * 0.5f + cA * 0.42f, -h * 0.5f + cA, h * 0.5f - cB, h * 0.5f - cB * 0.42f, h * 0.5f };
            EmitRings(w, p.Color, t, radii, ys, sides, true, 1f);
        }

        private static void EmitRing(Writer w, PartPiece p, PieceTransform t)
        {
            float r = p.SizeX;
            float h = p.SizeY;
            if (!(r > 0f) || !(h > 0f)) return;
            int sides = ClampSides(p.Sides, 8);
            float[] radii = { r, r };
            float[] ys = { -h * 0.5f, h * 0.5f };
            EmitRings(w, p.Color, t, radii, ys, sides, false);
        }

        private static void EmitLathe(Writer w, PartPiece p, PieceTransform t)
        {
            if (p.Profile < 0 || p.Profile >= CharacterKit.LatheProfiles.Length) return;
            float[] profile = CharacterKit.LatheProfiles[p.Profile];
            int ringCount = profile.Length / 2;
            if (ringCount < 2) return;

            float radiusScale = p.SizeX > 0f ? p.SizeX : 1f;
            float yScale = p.SizeY > 0f ? p.SizeY : 1f;
            float zScale = p.SizeZ > 0f ? p.SizeZ : 1f;

            float[] radii = new float[ringCount];
            float[] ys = new float[ringCount];
            for (int i = 0; i < ringCount; i++)
            {
                radii[i] = profile[i * 2] * radiusScale;
                ys[i] = profile[i * 2 + 1] * yScale;
            }
            int sides = ClampSides(p.Sides, 8);
            EmitRings(w, p.Color, t, radii, ys, sides, true, zScale);
        }

        private static Vector3 SanitizeNormal(Vector3 n, Vector3 face)
        {
            float len = n.magnitude;
            if (!(len > 1e-6f) || float.IsNaN(len) || float.IsInfinity(len)) return face;
            n = n / len;
            float d = n.x * face.x + n.y * face.y + n.z * face.z;
            if (d >= 0.9f) return n;
            // Blend toward the face normal just far enough that dot(normal, face) >= 0.9 (keeps soft
            // gradients on rounded parts, crisp edges where the surface turns sharply).
            float lo = 0f, hi = 1f;
            for (int i = 0; i < 10; i++)
            {
                float mid = (lo + hi) * 0.5f;
                Vector3 c = face * (1f - mid) + n * mid;
                float cl = c.magnitude;
                if (cl > 1e-6f)
                {
                    c = c / cl;
                    float cd = c.x * face.x + c.y * face.y + c.z * face.z;
                    if (cd >= 0.9f) lo = mid; else hi = mid;
                }
                else hi = mid;
            }
            Vector3 r = face * (1f - lo) + n * lo;
            float rl = r.magnitude;
            return rl > 1e-6f ? r / rl : face;
        }

        private static Vector3 RingNormal(PieceTransform t, float nr, float ny, float sinA, float cosA, float zScale)
        {
            float lx = nr * sinA;
            float ly = ny;
            float lz = nr * cosA / zScale;
            float len = (float)Math.Sqrt(lx * lx + ly * ly + lz * lz);
            if (len < 1e-9f) return t.MapDir(0f, 1f, 0f);
            return t.MapDir(lx / len, ly / len, lz / len);
        }

        private static Vector3 PoleNormal(PieceTransform t, float ny, float fallbackSign)
        {
            float s = ny < -1e-9f ? -1f : (ny > 1e-9f ? 1f : fallbackSign);
            return t.MapDir(0f, s, 0f);
        }

        /// <summary>
        /// Emits a lathe / capsule / ring from rings (radius, y) bottom to top. Angle a is measured from
        /// +Z towards +X: point = (r sin a, y, r cos a * zScale). Zero-radius rings become poles (fans)
        /// when <paramref name="capped"/>; open rings emit side quads only. Rounded bands carry smooth
        /// profile normals (clamped per triangle by the writer so sharp profile corners stay crisp).
        /// </summary>
        private static void EmitRings(Writer w, KitColor color, PieceTransform t, float[] radii, float[] ys, int sides, bool capped, float zScale = 1f)
        {
            int rings = radii.Length;
            const float eps = 1e-6f;
            if (rings < 2 || sides < 3) return;

            // profile normals per ring: tangent (dr, dy) -> radial normal (dy, -dr)
            float[] nr = new float[rings];
            float[] ny = new float[rings];
            for (int i = 0; i < rings; i++)
            {
                int a = i > 0 ? i - 1 : i;
                int b = i < rings - 1 ? i + 1 : i;
                int guard = 0;
                while (a > 0 && Math.Abs(radii[a] - radii[i]) < 1e-7f && Math.Abs(ys[a] - ys[i]) < 1e-7f && guard < rings) { a--; guard++; }
                guard = 0;
                while (b < rings - 1 && Math.Abs(radii[b] - radii[i]) < 1e-7f && Math.Abs(ys[b] - ys[i]) < 1e-7f && guard < rings) { b++; guard++; }
                float dr = radii[b] - radii[a];
                float dy = ys[b] - ys[a];
                nr[i] = dy;
                ny[i] = -dr;
                if (Math.Abs(nr[i]) < 1e-9f && Math.Abs(ny[i]) < 1e-9f) { nr[i] = 1f; ny[i] = 0f; }
            }

            float[] sn = new float[sides + 1];
            float[] cs = new float[sides + 1];
            for (int j = 0; j <= sides; j++)
            {
                double a = 2.0 * Math.PI * (j % sides) / sides;
                sn[j] = (float)Math.Sin(a);
                cs[j] = (float)Math.Cos(a);
            }

            for (int i = 0; i < rings - 1; i++)
            {
                float r0 = radii[i], y0 = ys[i];
                float r1 = radii[i + 1], y1 = ys[i + 1];
                bool pole0 = capped && r0 <= eps;
                bool pole1 = capped && r1 <= eps;
                if ((capped && pole0 && pole1) || (!capped && (r0 <= eps || r1 <= eps))) continue;

                if (pole0)
                {
                    Vector3 pole = t.Map(0f, y0, 0f);
                    Vector3 np = PoleNormal(t, ny[i], -1f);
                    for (int j = 0; j < sides; j++)
                    {
                        Vector3 b0 = t.Map(r1 * sn[j], y1, r1 * cs[j] * zScale);
                        Vector3 b1 = t.Map(r1 * sn[j + 1], y1, r1 * cs[j + 1] * zScale);
                        Vector3 n0 = RingNormal(t, nr[i + 1], ny[i + 1], sn[j], cs[j], zScale);
                        Vector3 n1 = RingNormal(t, nr[i + 1], ny[i + 1], sn[j + 1], cs[j + 1], zScale);
                        w.AddTriSmooth(color, pole, b1, b0, np, n1, n0);
                    }
                }
                else if (pole1)
                {
                    Vector3 pole = t.Map(0f, y1, 0f);
                    Vector3 np = PoleNormal(t, ny[i + 1], 1f);
                    for (int j = 0; j < sides; j++)
                    {
                        Vector3 a0p = t.Map(r0 * sn[j], y0, r0 * cs[j] * zScale);
                        Vector3 a1p = t.Map(r0 * sn[j + 1], y0, r0 * cs[j + 1] * zScale);
                        Vector3 n0 = RingNormal(t, nr[i], ny[i], sn[j], cs[j], zScale);
                        Vector3 n1 = RingNormal(t, nr[i], ny[i], sn[j + 1], cs[j + 1], zScale);
                        w.AddTriSmooth(color, pole, a0p, a1p, np, n0, n1);
                    }
                }
                else
                {
                    for (int j = 0; j < sides; j++)
                    {
                        Vector3 a0p = t.Map(r0 * sn[j], y0, r0 * cs[j] * zScale);
                        Vector3 a1p = t.Map(r0 * sn[j + 1], y0, r0 * cs[j + 1] * zScale);
                        Vector3 b1p = t.Map(r1 * sn[j + 1], y1, r1 * cs[j + 1] * zScale);
                        Vector3 b0p = t.Map(r1 * sn[j], y1, r1 * cs[j] * zScale);
                        Vector3 na0 = RingNormal(t, nr[i], ny[i], sn[j], cs[j], zScale);
                        Vector3 na1 = RingNormal(t, nr[i], ny[i], sn[j + 1], cs[j + 1], zScale);
                        Vector3 nb1 = RingNormal(t, nr[i + 1], ny[i + 1], sn[j + 1], cs[j + 1], zScale);
                        Vector3 nb0 = RingNormal(t, nr[i + 1], ny[i + 1], sn[j], cs[j], zScale);
                        w.AddTriSmooth(color, a0p, a1p, b1p, na0, na1, nb1);
                        w.AddTriSmooth(color, a0p, b1p, b0p, na0, nb1, nb0);
                    }
                }
            }
        }

        private static int ClampSides(int sides, int fallback)
        {
            if (sides <= 0) return fallback;
            if (sides < 3) return 3;
            if (sides > 24) return 24;
            return sides;
        }
    }
}
