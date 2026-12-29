using System;
using System.Collections.Generic;
using UnityEngine;

namespace Underlord.Gameplay.Characters
{
    /// <summary>
    /// Pure geometry output of the procedural character builder: flat-shaded, indexed per kit colour.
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
    /// Engine-free geometry: PartPiece list -> MeshData. Flat-shaded (one normal per face, no shared
    /// vertices across faces), simple per-face UVs, one submesh per used kit colour.
    ///
    /// Every triangle is emitted in the order (a, b, c) with Cross(b - a, c - a) pointing outward,
    /// which is Unity's front-facing convention (clockwise seen from outside).
    /// Triangle counts match docs/art/characters/modular-kit.json trisRules: box 12, tapered prism 12,
    /// capsule 4*seg, ring 2*seg, lathe 2*seg*(profile points - 1) with zero-radius rings as fans.
    ///
    /// BuildBody and BuildHead are the two meshes ProceduralCharacter puts on the root and on the
    /// "Head" child (head vertices are relative to the neck pivot at (0, HeadPivotY * HeightScale, 0)
    /// so CustomerEffects' Big Head scales the head around the neck). BuildCombined is for bounds and
    /// triangle-budget checks. Pieces are already in final metres: CharacterKit applied HeightScale.
    /// </summary>
    public static class CharacterMeshBuilder
    {
        /// <summary>Hard triangle cap per character (body + head).</summary>
        public const int HardTriangleCap = 5000;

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

        private static void EmitBox(Writer w, PartPiece p, PieceTransform t)
        {
            float hx = p.SizeX * 0.5f, hy = p.SizeY * 0.5f, hz = p.SizeZ * 0.5f;
            if (hx <= 0f || hy <= 0f || hz <= 0f) return;
            KitColor s = p.Color;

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

        private static void EmitPrism(Writer w, PartPiece p, PieceTransform t)
        {
            float hx0 = p.SizeX * 0.5f, hz0 = p.SizeZ * 0.5f, hy = p.SizeY * 0.5f;
            float hx1 = hx0 * p.TopScaleX, hz1 = hz0 * p.TopScaleZ;
            if (hx0 <= 0f || hz0 <= 0f || hy <= 0f || hx1 <= 0f || hz1 <= 0f) return;
            KitColor s = p.Color;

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

        private static void EmitCapsule(Writer w, PartPiece p, PieceTransform t)
        {
            float rA = p.SizeX, rB = p.SizeZ > 0f ? p.SizeZ : p.SizeX;
            float h = p.SizeY;
            if (rA <= 0f || rB <= 0f || h <= 0f) return;
            int sides = ClampSides(p.Sides, 8);

            float cA = rA * 0.66f;
            float cB = rB * 0.66f;
            float capLimit = h * 0.3f;
            if (cA > capLimit) cA = capLimit;
            if (cB > capLimit) cB = capLimit;
            if (cA + cB > h) { cA = h * 0.25f; cB = h * 0.25f; }

            float[] radii = { 0f, rA, rB, 0f };
            float[] ys = { -h * 0.5f, -h * 0.5f + cA, h * 0.5f - cB, h * 0.5f };
            EmitRings(w, p.Color, t, radii, ys, sides, true);
        }

        private static void EmitRing(Writer w, PartPiece p, PieceTransform t)
        {
            float r = p.SizeX;
            float h = p.SizeY;
            if (r <= 0f || h <= 0f) return;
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

        /// <summary>
        /// Emits a lathe / capsule / ring from rings (radius, y) bottom to top. Angle a is measured from
        /// +Z towards +X: point = (r sin a * zRadiusScaleOnZ? , y, r cos a * zScale). Zero-radius rings
        /// become poles (fans) when <paramref name="capped"/>; open rings emit side quads only.
        /// </summary>
        private static void EmitRings(Writer w, KitColor color, PieceTransform t, float[] radii, float[] ys, int sides, bool capped, float zScale = 1f)
        {
            int rings = radii.Length;
            const float eps = 1e-6f;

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
                    for (int j = 0; j < sides; j++)
                    {
                        double a0 = 2.0 * Math.PI * j / sides;
                        double a1 = 2.0 * Math.PI * (j + 1) / sides;
                        Vector3 b0 = t.Map(r1 * (float)Math.Sin(a0), y1, r1 * (float)Math.Cos(a0) * zScale);
                        Vector3 b1 = t.Map(r1 * (float)Math.Sin(a1), y1, r1 * (float)Math.Cos(a1) * zScale);
                        w.AddTri(color, pole, b1, b0);
                    }
                }
                else if (pole1)
                {
                    Vector3 pole = t.Map(0f, y1, 0f);
                    for (int j = 0; j < sides; j++)
                    {
                        double a0 = 2.0 * Math.PI * j / sides;
                        double a1 = 2.0 * Math.PI * (j + 1) / sides;
                        Vector3 a0p = t.Map(r0 * (float)Math.Sin(a0), y0, r0 * (float)Math.Cos(a0) * zScale);
                        Vector3 a1p = t.Map(r0 * (float)Math.Sin(a1), y0, r0 * (float)Math.Cos(a1) * zScale);
                        w.AddTri(color, pole, a0p, a1p);
                    }
                }
                else
                {
                    for (int j = 0; j < sides; j++)
                    {
                        double a0 = 2.0 * Math.PI * j / sides;
                        double a1 = 2.0 * Math.PI * (j + 1) / sides;
                        float sin0 = (float)Math.Sin(a0), cos0 = (float)Math.Cos(a0);
                        float sin1 = (float)Math.Sin(a1), cos1 = (float)Math.Cos(a1);
                        Vector3 a0p = t.Map(r0 * sin0, y0, r0 * cos0 * zScale);
                        Vector3 a1p = t.Map(r0 * sin1, y0, r0 * cos1 * zScale);
                        Vector3 b1p = t.Map(r1 * sin1, y1, r1 * cos1 * zScale);
                        Vector3 b0p = t.Map(r1 * sin0, y1, r1 * cos0 * zScale);
                        w.AddQuad(color, a0p, a1p, b1p, b0p);
                    }
                }
            }
        }

        private static int ClampSides(int sides, int fallback)
        {
            if (sides <= 0) return fallback;
            if (sides < 3) return 3;
            if (sides > 16) return 16;
            return sides;
        }
    }
}
