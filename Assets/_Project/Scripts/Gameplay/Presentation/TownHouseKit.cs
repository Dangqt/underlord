// TownHouseKit.cs - UNDERLORD: real-house kit for the Ashford rework visual pass (docs/team/ashford-rework-visual-spec.md section 2).
//
// Replaces the plain filler cube on House lots with one of the 64 imported single-mesh house models
// (Resources/Buildings/Houses/House_01..64.fbx) and dresses the lot with a light procedural yard.
//
// Verified import convention (Editor/HouseDistrictBuilder.cs + Houses/House_01.fbx.meta):
//   - resource path "Buildings/Houses/House_<key:00>" (Assets/_Project/Resources/Buildings/Houses/House_01.fbx .. House_64.fbx);
//   - globalScale 1, useFileScale 1, useFileUnits 1, bakeAxisConversion 0 -> the imported mesh is already in metres,
//     so HouseDistrictBuilder places the FBX asset with localScale = Vector3.one;
//   - yaw 0 = front +Z, yaw 180 = front -Z, yaw 90 = front +X, yaw 270 = front -X (lot.yaw);
//   - house origin at the footprint centre on the ground; HouseDistrictBuilder used y = 0.02 and a BoxCollider on the
//     main footprint body; this kit grounds at y = 0.025 (lot ground -0.02) and derives its BoxCollider from the
//     instantiated renderers' local bounds (85 % of the footprint on X/Z, bottom at ground);
//   - the .fbx.meta maps the model's materials through externalObjects (project material assets), so the instance
//     renders with the imported palette out of the box.
//
// Everything here is world-space computed (works whether `parent` sits at the lot centre or at the origin),
// parented under the given per-building root. Yard parts are deterministic per (seed, houseKey). No Light
// components, no Update loops; materials are cached statically (rebuilt whenever Unity has destroyed them on a
// scene unload) and registered in `owned`.
using System.Collections.Generic;
using UnityEngine;
using Underlord.Core;

namespace Underlord.Gameplay
{
    public static class TownHouseKit
    {
        public const float HouseY = 0.025f;
        public const float GroundTopY = -0.02f;
        public const float SidewalkTopY = 0.10f;
        public const int MinHouseKey = 1;
        public const int MaxHouseKey = 64;

        private const string ResourcePrefix = "Buildings/Houses/House_";

        // Only booleans are cached: never Unity object references (they would survive past a scene unload).
        private static readonly Dictionary<int, bool> ModelLookup = new Dictionary<int, bool>(16);

        // Shared material cache (one material per colour for the whole town; fake-null after teardown -> rebuilt).
        private static Shader _litShader;
        private static Shader _glowShader;
        private static Material _pathMat;
        private static Material _driveMat;
        private static Material _fenceWhite;
        private static Material _fenceBlue;
        private static Material _fenceTan;
        private static Material _chainMat;
        private static Material _postMat;
        private static Material _hedgeA;
        private static Material _hedgeB;
        private static Material _hedgeC;
        private static Material _barkMat;
        private static Material _leafA;
        private static Material _leafB;
        private static Material _leafC;
        private static Material _mailRed;
        private static Material _mailBlue;
        private static Material _mailCream;
        private static Material _porchGlow;

        private static string ResourceName(int houseKey)
        {
            return ResourcePrefix + houseKey.ToString("00");
        }

        // =====================================================================================================
        //  PUBLIC API
        // =====================================================================================================

        /// <summary>True when houseKey is 1..64 and Resources/Buildings/Houses/House_&lt;key:00&gt; loads. Caches only booleans.</summary>
        public static bool HasHouseModel(int houseKey)
        {
            if (houseKey < MinHouseKey || houseKey > MaxHouseKey) return false;
            bool known;
            if (ModelLookup.TryGetValue(houseKey, out known) && known) return true;
            GameObject prefab = Resources.Load<GameObject>(ResourceName(houseKey));
            if (prefab == null)
            {
                ModelLookup.Remove(houseKey);
                return false;
            }
            ModelLookup[houseKey] = true;
            return true;
        }

        /// <summary>
        /// Builds the real house (Resources/Buildings/Houses/House_&lt;key:00&gt;) for a plan lot of kind House plus its yard
        /// dressing under `parent`. Returns false when the lot is not a House lot, the key is out of range or the model
        /// is missing (caller falls back to a box).
        /// </summary>
        public static bool Build(Transform parent, TownBuildingLot lot, List<Material> owned, int seed)
        {
            if (parent == null || lot == null) return false;
            if (lot.kind != TownLotKind.House) return false;
            int key = lot.houseKey;
            if (key < MinHouseKey || key > MaxHouseKey) return false;

            GameObject prefab = Resources.Load<GameObject>(ResourceName(key));
            if (prefab == null) return false;
            ModelLookup[key] = true;

            // ---------------------------------------------------------------- real house instance
            Vector3 lotCentre = new Vector3(lot.rect.CenterX, HouseY, lot.rect.CenterZ);
            Quaternion lotRot = Quaternion.Euler(0f, lot.yaw, 0f);

            GameObject house = UnityEngine.Object.Instantiate(prefab);
            house.name = "House_" + key.ToString("00");
            Transform ht = house.transform;
            ht.SetParent(parent, true);
            ht.SetPositionAndRotation(lotCentre, lotRot);
            ht.localScale = Vector3.one;
            house.layer = 0;

            Bounds bounds;
            if (!TryLocalBounds(house, out bounds))
                bounds = new Bounds(new Vector3(0f, 2.5f, 0f), new Vector3(6f, 5f, 6f));

            if (house.GetComponentInChildren<Collider>(true) == null)
            {
                float bw = Mathf.Max(1f, bounds.size.x);
                float bd = Mathf.Max(1f, bounds.size.z);
                float y0 = Mathf.Min(bounds.min.y, 0f);
                float y1 = Mathf.Max(bounds.max.y, 0.5f);
                BoxCollider box = house.AddComponent<BoxCollider>();
                box.size = new Vector3(bw * 0.85f, y1 - y0, bd * 0.85f);
                box.center = new Vector3(bounds.center.x, (y0 + y1) * 0.5f, bounds.center.z);
            }

            // ---------------------------------------------------------------- yard root (world identity, under parent)
            Transform yard = new GameObject("HouseYard_" + key.ToString("00")).transform;
            yard.position = Vector3.zero;
            yard.rotation = Quaternion.identity;
            yard.localScale = Vector3.one;
            yard.SetParent(parent, true); // keeps world position/rotation/scale 1 whatever the parent's transform is

            // Lot-local frame: +Z = front (faces the street, lot.yaw 0 -> world +Z), +X = right, origin = lot centre.
            float yawRad = lot.yaw * Mathf.Deg2Rad;
            float sin = Mathf.Sin(yawRad);
            float cos = Mathf.Cos(yawRad);
            float fx = sin, fz = cos;      // front axis in world XZ
            float rx = cos, rz = -sin;     // right axis in world XZ
            float cx = lot.rect.CenterX, cz = lot.rect.CenterZ;
            float rw = lot.rect.Width, rd = lot.rect.Depth;
            bool frontAlongX = Mathf.Abs(sin) > 0.5f; // yaw 90 / 270
            float frontHalf = (frontAlongX ? rw : rd) * 0.5f;
            float sideHalf = (frontAlongX ? rd : rw) * 0.5f;

            int h = Hash(seed, key, 17);
            Material pathMat = Get(ref _pathMat, new Color(0.62f, 0.58f, 0.52f), 0.02f, 0.22f, owned);
            Material postMat = Get(ref _postMat, new Color(0.16f, 0.16f, 0.17f), 0.45f, 0.36f, owned);
            Material glowMat = GetGlow(ref _porchGlow, new Color(1f, 0.86f, 0.58f), new Color(2.1f, 1.65f, 0.80f), owned);

            // House bounds in the lot-local frame.
            float bx0 = bounds.min.x, bx1 = bounds.max.x, bz0 = bounds.min.z, bz1 = bounds.max.z;
            float hx0 = bx0 - 0.25f, hx1 = bx1 + 0.25f, hz0 = bz0 - 0.25f, hz1 = bz1 + 0.25f;

            // ---------------------------------------------------------------- walkway (porch -> lot front -> sidewalk apron)
            const float walkHalf = 0.75f;
            const float gateHalf = 1.0f;
            float zPorch = bz1 + 0.06f;
            float yardEnd = frontHalf - 0.06f;
            float apronEnd = frontHalf + 1.35f;
            float apronTop = SidewalkTopY + 0.015f;

            if (frontHalf > 0.6f)
            {
                if (zPorch < yardEnd - 0.35f)
                {
                    float mid = (zPorch + yardEnd) * 0.5f;
                    WalkSlab(yard, "Walk_1", zPorch, mid, walkHalf, cx, cz, rx, rz, fx, fz, lotRot, pathMat);
                    WalkSlab(yard, "Walk_2", mid, yardEnd, walkHalf, cx, cz, rx, rz, fx, fz, lotRot, pathMat);
                }
                else if (zPorch < yardEnd - 0.05f)
                {
                    WalkSlab(yard, "Walk_1", zPorch, yardEnd, walkHalf, cx, cz, rx, rz, fx, fz, lotRot, pathMat);
                }
                float apronStart = Mathf.Max(yardEnd, Mathf.Min(zPorch, frontHalf + 0.55f));
                if (apronEnd - apronStart > 0.15f)
                    WalkSlab(yard, "Walk_Apron", apronStart, apronEnd, walkHalf, cx, cz, rx, rz, fx, fz, lotRot, pathMat, apronTop, 0.06f);
            }

            // ---------------------------------------------------------------- fence (picket 75 % / chain-link 25 %)
            bool picket = (h & 3) != 0;
            Material fenceMat = picket ? FenceMat((h >> 2) % 3, owned) : Get(ref _chainMat, new Color(0.56f, 0.58f, 0.61f), 0.70f, 0.48f, owned);
            Material fencePostMat = picket ? fenceMat : postMat;

            float fenceFront = frontHalf - 0.22f;
            float fenceBack = -frontHalf + 0.22f;
            float fenceSide = sideHalf - 0.18f;

            // ---------------------------------------------------------------- driveway (optional, before fence/trees so they can avoid it)
            bool hasDrive = false;
            float dx0 = 0f, dx1 = 0f, dz0 = 0f, dz1 = 0f;
            if (((h >> 4) & 1) == 0 && sideHalf > 2.4f && frontHalf > 1.4f)
            {
                int driveSide = ((h >> 5) & 1) == 0 ? 1 : -1;
                float edge = driveSide > 0 ? bx1 + 0.3f : -(bx0 - 0.3f);
                float limit = sideHalf - 0.24f;
                float room = limit - edge;
                if (room >= 1.7f)
                {
                    float width = Mathf.Min(room, 3.2f);
                    float dcx = driveSide * (edge + width * 0.5f);
                    dz0 = -frontHalf + 0.35f;
                    dz1 = frontHalf - 0.05f;
                    dx0 = dcx - width * 0.5f;
                    dx1 = dcx + width * 0.5f;
                    if (dz1 - dz0 > 0.8f)
                    {
                        Material driveMat = Get(ref _driveMat, new Color(0.40f, 0.39f, 0.38f), 0.02f, 0.24f, owned);
                        Vector3 dp = World(cx, cz, rx, rz, fx, fz, dcx, GroundTopY, (dz0 + dz1) * 0.5f);
                        Part(yard, PrimitiveType.Cube, "Driveway", dp, lotRot, new Vector3(width, 0.08f, dz1 - dz0), driveMat, false);
                        hasDrive = true;
                    }
                }
            }

            if (fenceSide > gateHalf + 0.5f && fenceFront - fenceBack > 0.8f)
            {
                bool anyFront = false;

                // front left segment: x -fenceSide .. -gateHalf
                if (NoOverlap(-fenceSide, -gateHalf, fenceFront - 0.15f, fenceFront + 0.15f, hx0, hx1, hz0, hz1)
                    && !(hasDrive && NoOverlap(-fenceSide, -gateHalf, fenceFront - 0.15f, fenceFront + 0.15f, dx0, dx1, dz0, dz1)))
                {
                    FenceSeg(yard, "Fence_FrontL", -fenceSide, -gateHalf, fenceFront, fenceFront, picket, fenceMat, cx, cz, rx, rz, fx, fz, lotRot);
                    anyFront = true;
                }
                // front right segment: x gateHalf .. fenceSide
                if (NoOverlap(gateHalf, fenceSide, fenceFront - 0.15f, fenceFront + 0.15f, hx0, hx1, hz0, hz1)
                    && !(hasDrive && NoOverlap(gateHalf, fenceSide, fenceFront - 0.15f, fenceFront + 0.15f, dx0, dx1, dz0, dz1)))
                {
                    FenceSeg(yard, "Fence_FrontR", gateHalf, fenceSide, fenceFront, fenceFront, picket, fenceMat, cx, cz, rx, rz, fx, fz, lotRot);
                    anyFront = true;
                }

                // side fences
                bool anySide = false;
                if (NoOverlap(-fenceSide - 0.15f, -fenceSide + 0.15f, fenceBack, fenceFront, hx0, hx1, hz0, hz1)
                    && !(hasDrive && NoOverlap(-fenceSide - 0.15f, -fenceSide + 0.15f, fenceBack, fenceFront, dx0, dx1, dz0, dz1)))
                {
                    FenceSeg(yard, "Fence_SideL", -fenceSide, -fenceSide, fenceBack, fenceFront, picket, fenceMat, cx, cz, rx, rz, fx, fz, lotRot);
                    anySide = true;
                }
                if (NoOverlap(fenceSide - 0.15f, fenceSide + 0.15f, fenceBack, fenceFront, hx0, hx1, hz0, hz1)
                    && !(hasDrive && NoOverlap(fenceSide - 0.15f, fenceSide + 0.15f, fenceBack, fenceFront, dx0, dx1, dz0, dz1)))
                {
                    FenceSeg(yard, "Fence_SideR", fenceSide, fenceSide, fenceBack, fenceFront, picket, fenceMat, cx, cz, rx, rz, fx, fz, lotRot);
                    anySide = true;
                }

                // back fence
                if (NoOverlap(-fenceSide, fenceSide, fenceBack - 0.15f, fenceBack + 0.15f, hx0, hx1, hz0, hz1))
                {
                    FenceSeg(yard, "Fence_Back", -fenceSide, fenceSide, fenceBack, fenceBack, picket, fenceMat, cx, cz, rx, rz, fx, fz, lotRot);
                }

                // gate posts at the walkway gap (colliders)
                if (anyFront)
                {
                    float postH = picket ? 1.02f : 1.42f;
                    float postW = picket ? 0.11f : 0.08f;
                    if (NoOverlap(-gateHalf - 0.1f, -gateHalf + 0.1f, fenceFront - 0.1f, fenceFront + 0.1f, hx0, hx1, hz0, hz1))
                        Post(yard, "Fence_PostL", -gateHalf, fenceFront, postW, postH, fencePostMat, cx, cz, rx, rz, fx, fz, lotRot);
                    if (NoOverlap(gateHalf - 0.1f, gateHalf + 0.1f, fenceFront - 0.1f, fenceFront + 0.1f, hx0, hx1, hz0, hz1))
                        Post(yard, "Fence_PostR", gateHalf, fenceFront, postW, postH, fencePostMat, cx, cz, rx, rz, fx, fz, lotRot);
                }
                // chain-link: back corner posts (the picket panels already close the corners)
                if (!picket && anySide)
                {
                    Post(yard, "Fence_CornerL", -fenceSide, fenceBack, 0.08f, 1.42f, postMat, cx, cz, rx, rz, fx, fz, lotRot);
                    Post(yard, "Fence_CornerR", fenceSide, fenceBack, 0.08f, 1.42f, postMat, cx, cz, rx, rz, fx, fz, lotRot);
                }
            }

            // ---------------------------------------------------------------- hedges (no colliders)
            Material hedgeMat = HedgeMat((h >> 8) % 3, owned);
            float hedgeH = 0.72f;
            if (bz1 + 0.72f < frontHalf - 0.12f && sideHalf > gateHalf + 0.9f)
            {
                float hz = bz1 + 0.42f;
                float lx0 = Mathf.Max(bx0 + 0.25f, -(sideHalf - 0.45f));
                float lx1 = -(gateHalf + 0.18f);
                if (lx1 - lx0 >= 0.8f)
                {
                    float len = Mathf.Min(lx1 - lx0, 3.2f);
                    Vector3 hp = World(cx, cz, rx, rz, fx, fz, (lx0 + lx1) * 0.5f, GroundTopY + hedgeH * 0.5f, hz);
                    Part(yard, PrimitiveType.Cube, "Hedge_L", hp, lotRot, new Vector3(len, hedgeH, 0.52f), hedgeMat, false);
                }
                float rx0 = gateHalf + 0.18f;
                float rx1 = Mathf.Min(bx1 - 0.25f, sideHalf - 0.45f);
                if (rx1 - rx0 >= 0.8f)
                {
                    float len = Mathf.Min(rx1 - rx0, 3.2f);
                    Vector3 hp = World(cx, cz, rx, rz, fx, fz, (rx0 + rx1) * 0.5f, GroundTopY + hedgeH * 0.5f, hz);
                    Part(yard, PrimitiveType.Cube, "Hedge_R", hp, lotRot, new Vector3(len, hedgeH, 0.52f), hedgeMat, false);
                }
            }
            else if (sideHalf > 1.6f && frontHalf > 1.4f)
            {
                // shallow front yard: low hedges along the side walls instead
                float hzc = Mathf.Clamp(bz1 - 0.9f, -frontHalf + 0.9f, frontHalf - 0.9f);
                float hedgeX = sideHalf - 0.55f;
                if (NoOverlap(-hedgeX - 0.3f, -hedgeX + 0.3f, hzc - 0.85f, hzc + 0.85f, bx0 - 0.1f, bx1 + 0.1f, bz0 - 0.1f, bz1 + 0.1f)
                    && !(hasDrive && NoOverlap(-hedgeX - 0.3f, -hedgeX + 0.3f, hzc - 0.85f, hzc + 0.85f, dx0, dx1, dz0, dz1)))
                {
                    Vector3 hp = World(cx, cz, rx, rz, fx, fz, -hedgeX, GroundTopY + hedgeH * 0.5f, hzc);
                    Part(yard, PrimitiveType.Cube, "Hedge_L", hp, lotRot, new Vector3(0.55f, hedgeH, 1.7f), hedgeMat, false);
                }
                if (NoOverlap(hedgeX - 0.3f, hedgeX + 0.3f, hzc - 0.85f, hzc + 0.85f, bx0 - 0.1f, bx1 + 0.1f, bz0 - 0.1f, bz1 + 0.1f)
                    && !(hasDrive && NoOverlap(hedgeX - 0.3f, hedgeX + 0.3f, hzc - 0.85f, hzc + 0.85f, dx0, dx1, dz0, dz1)))
                {
                    Vector3 hp = World(cx, cz, rx, rz, fx, fz, hedgeX, GroundTopY + hedgeH * 0.5f, hzc);
                    Part(yard, PrimitiveType.Cube, "Hedge_R", hp, lotRot, new Vector3(0.55f, hedgeH, 1.7f), hedgeMat, false);
                }
            }

            // ---------------------------------------------------------------- mailbox at the curb (inside lot + 1.5 m toward the street)
            {
                float mailX = ((h & 1) == 0 ? 1f : -1f) * (gateHalf + 0.5f);
                float maxMailX = Mathf.Max(0.2f, sideHalf - 0.05f);
                if (Mathf.Abs(mailX) > maxMailX) mailX = Mathf.Sign(mailX) * maxMailX;
                float mailZ = frontHalf + 1.15f;
                Vector3 mp = World(cx, cz, rx, rz, fx, fz, mailX, GroundTopY + 0.525f, mailZ);
                Part(yard, PrimitiveType.Cube, "Mail_Post", mp, lotRot, new Vector3(0.10f, 1.05f, 0.10f), postMat, false);
                Material mailMat = MailMat((h >> 11) % 3, owned);
                Vector3 mb = World(cx, cz, rx, rz, fx, fz, mailX, GroundTopY + 1.12f, mailZ);
                Part(yard, PrimitiveType.Cube, "Mail_Box", mb, lotRot, new Vector3(0.26f, 0.24f, 0.44f), mailMat, false);
            }

            // ---------------------------------------------------------------- trees (trunk cylinder + 1-2 foliage spheres, no colliders)
            if (sideHalf > 1.7f && frontHalf > 1.5f)
            {
                float tx = sideHalf - 1.15f;
                float tzF = frontHalf - 1.25f;
                float tzB = -frontHalf + 1.15f;
                float[] candX = { -tx, tx, -tx, tx, -tx, tx };
                float[] candZ = { tzF, tzF, tzB, tzB, 0f, 0f };
                int start = h % 6;
                int pick1 = -1, pick2 = -1;
                Material bark = Get(ref _barkMat, new Color(0.30f, 0.22f, 0.15f), 0.02f, 0.18f, owned);
                Material leaf = LeafMat((h >> 3) % 3, owned);
                for (int i = 0; i < 6; i++)
                {
                    int idx = (start + i) % 6;
                    float px = candX[idx], pz = candZ[idx];
                    if (Mathf.Abs(px) > sideHalf - 0.5f || Mathf.Abs(pz) > frontHalf - 0.5f) continue;
                    if (!NoOverlap(px - 0.55f, px + 0.55f, pz - 0.55f, pz + 0.55f, hx0, hx1, hz0, hz1)) continue; // trunk clear of the walls; canopy may overhang
                    if (pz > bz1 - 0.5f && Mathf.Abs(px) < gateHalf + 1.05f) continue; // keep the walkway clear
                    if (hasDrive && NoOverlap(px - 1.1f, px + 1.1f, pz - 1.1f, pz + 1.1f, dx0, dx1, dz0, dz1)) continue;
                    if (pick1 < 0)
                    {
                        pick1 = idx;
                        continue;
                    }
                    // second tree only for some seeds and only if it is far enough from the first
                    if (((h >> 6) & 3) == 0 && Mathf.Abs(candX[idx] - candX[pick1]) + Mathf.Abs(candZ[idx] - candZ[pick1]) >= 3.0f)
                    {
                        pick2 = idx;
                        break;
                    }
                }
                if (pick1 >= 0)
                {
                    float height = 2.7f + ((h >> 9) % 5) * 0.16f;
                    float thick = 0.24f + ((h >> 12) % 3) * 0.03f;
                    BuildTree(yard, "Tree_1", candX[pick1], candZ[pick1], height, thick, 2.3f + ((h >> 14) & 3) * 0.12f, 2, bark, leaf, cx, cz, rx, rz, fx, fz, lotRot);
                }
                if (pick2 >= 0)
                {
                    float height = 2.1f + ((h >> 16) & 3) * 0.14f;
                    float thick = 0.19f;
                    BuildTree(yard, "Tree_2", candX[pick2], candZ[pick2], height, thick, 1.85f, 1, bark, leaf, cx, cz, rx, rz, fx, fz, lotRot);
                }
            }

            // ---------------------------------------------------------------- porch light (emissive box on the porch edge, no Light)
            if (glowMat != null && frontHalf > 0.8f && sideHalf > 0.8f)
            {
                float plx = ((h >> 7) & 1) == 0 ? 1f : -1f;
                plx *= Mathf.Min(0.95f, sideHalf * 0.4f);
                Vector3 lp = World(cx, cz, rx, rz, fx, fz, plx, HouseY + 2.05f, bz1 + 0.05f);
                Part(yard, PrimitiveType.Cube, "PorchLight", lp, lotRot, new Vector3(0.16f, 0.24f, 0.14f), glowMat, false);
            }

            return true;
        }

        // =====================================================================================================
        //  YARD HELPERS
        // =====================================================================================================

        private static Vector3 World(float cx, float cz, float rx, float rz, float fx, float fz, float lx, float y, float lz)
        {
            return new Vector3(cx + rx * lx + fx * lz, y, cz + rz * lx + fz * lz);
        }

        private static void WalkSlab(Transform yard, string name, float z0, float z1, float halfWidth, float cx, float cz,
            float rx, float rz, float fx, float fz, Quaternion rot, Material mat, float topY = -1f, float thickness = 0.08f)
        {
            if (topY < 0f) topY = GroundTopY + 0.05f;
            float mid = (z0 + z1) * 0.5f;
            Vector3 p = World(cx, cz, rx, rz, fx, fz, 0f, topY - thickness * 0.5f, mid);
            Part(yard, PrimitiveType.Cube, name, p, rot, new Vector3(halfWidth * 2f, thickness, z1 - z0), mat, false);
        }

        private static void FenceSeg(Transform yard, string name, float x0, float x1, float z0, float z1, bool picket, Material mat,
            float cx, float cz, float rx, float rz, float fx, float fz, Quaternion rot)
        {
            float lenX = Mathf.Abs(x1 - x0);
            float lenZ = Mathf.Abs(z1 - z0);
            float h = picket ? 0.85f : 1.15f;
            float thickness = picket ? 0.09f : 0.05f;
            Vector3 size = lenX > lenZ ? new Vector3(lenX, h, thickness) : new Vector3(thickness, h, lenZ);
            float y = GroundTopY + (picket ? 0.90f : 1.20f) - h * 0.5f;
            Vector3 p = World(cx, cz, rx, rz, fx, fz, (x0 + x1) * 0.5f, y, (z0 + z1) * 0.5f);
            Part(yard, PrimitiveType.Cube, name, p, rot, size, mat, picket);
        }

        private static void Post(Transform yard, string name, float lx, float lz, float width, float height, Material mat,
            float cx, float cz, float rx, float rz, float fx, float fz, Quaternion rot)
        {
            Vector3 p = World(cx, cz, rx, rz, fx, fz, lx, GroundTopY + height * 0.5f, lz);
            Part(yard, PrimitiveType.Cube, name, p, rot, new Vector3(width, height, width), mat, true);
        }

        private static void BuildTree(Transform yard, string name, float lx, float lz, float trunkHeight, float trunkWidth, float canopySize,
            int canopyCount, Material bark, Material leaf, float cx, float cz, float rx, float rz, float fx, float fz, Quaternion rot)
        {
            Vector3 tp = World(cx, cz, rx, rz, fx, fz, lx, GroundTopY + trunkHeight * 0.5f, lz);
            Part(yard, PrimitiveType.Cylinder, name + "_Trunk", tp, rot, new Vector3(trunkWidth, trunkHeight * 0.5f, trunkWidth), bark, false);
            Vector3 cp = World(cx, cz, rx, rz, fx, fz, lx, GroundTopY + trunkHeight + canopySize * 0.22f, lz);
            Part(yard, PrimitiveType.Sphere, name + "_CrownA", cp, rot, new Vector3(canopySize, canopySize * 0.82f, canopySize), leaf, false);
            if (canopyCount >= 2)
            {
                float side = lx >= 0f ? -1f : 1f;
                Vector3 cp2 = World(cx, cz, rx, rz, fx, fz, lx + side * 0.5f, GroundTopY + trunkHeight + canopySize * 0.48f, lz + 0.35f);
                Part(yard, PrimitiveType.Sphere, name + "_CrownB", cp2, rot, new Vector3(canopySize * 0.68f, canopySize * 0.56f, canopySize * 0.68f), leaf, false);
            }
        }

        private static GameObject Part(Transform yard, PrimitiveType type, string name, Vector3 worldPos, Quaternion worldRot, Vector3 scale, Material mat, bool keepCollider)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            if (!keepCollider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null) DestroyOrImmediate(col);
            }
            go.name = name;
            Transform t = go.transform;
            t.SetParent(yard, false);
            t.SetPositionAndRotation(worldPos, worldRot);
            t.localScale = scale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go;
        }

        private static void DestroyOrImmediate(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }

        private static bool NoOverlap(float ax0, float ax1, float az0, float az1, float bx0, float bx1, float bz0, float bz1)
        {
            return !(ax0 < bx1 && ax1 > bx0 && az0 < bz1 && az1 > bz0);
        }

        // Renderer local bounds of the whole instantiated FBX expressed in the root's local space
        // (accounts for any importer root rotation/scale and nested mesh nodes).
        private static bool TryLocalBounds(GameObject root, out Bounds local)
        {
            local = new Bounds(Vector3.zero, Vector3.zero);
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return false;
            Transform rt = root.transform;
            bool has = false;
            float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                Bounds lb = r.localBounds;
                if (lb.size.x <= 0f && lb.size.y <= 0f && lb.size.z <= 0f) continue;
                Vector3 min = lb.min, max = lb.max;
                Transform t = r.transform;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = new Vector3((c & 1) == 0 ? min.x : max.x, (c & 2) == 0 ? min.y : max.y, (c & 4) == 0 ? min.z : max.z);
                    Vector3 l = rt.InverseTransformPoint(t.TransformPoint(corner));
                    if (l.x < minX) minX = l.x; if (l.x > maxX) maxX = l.x;
                    if (l.y < minY) minY = l.y; if (l.y > maxY) maxY = l.y;
                    if (l.z < minZ) minZ = l.z; if (l.z > maxZ) maxZ = l.z;
                    has = true;
                }
            }
            if (!has) return false;
            local.SetMinMax(new Vector3(minX, minY, minZ), new Vector3(maxX, maxY, maxZ));
            return true;
        }

        // =====================================================================================================
        //  MATERIALS (shared static cache, rebuilt when Unity has destroyed them)
        // =====================================================================================================

        private static Shader LitShader()
        {
            if (_litShader == null)
            {
                _litShader = Shader.Find("Universal Render Pipeline/Lit");
                if (_litShader == null) _litShader = Shader.Find("Standard");
            }
            return _litShader;
        }

        private static Shader GlowShader()
        {
            if (_glowShader == null)
            {
                _glowShader = Shader.Find("Underlord/EmissiveGlow");
                if (_glowShader == null) _glowShader = LitShader();
            }
            return _glowShader;
        }

        private static Material Get(ref Material slot, Color color, float metallic, float smoothness, List<Material> owned)
        {
            if (slot != null) return slot;
            Shader sh = LitShader();
            if (sh == null) return null;
            Material m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            slot = m;
            if (owned != null) owned.Add(m);
            return m;
        }

        private static Material GetGlow(ref Material slot, Color baseCol, Color emission, List<Material> owned)
        {
            if (slot != null) return slot;
            Shader sh = GlowShader();
            if (sh == null) return null;
            Material m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
            if (m.HasProperty("_Color")) m.SetColor("_Color", baseCol);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission);
            m.EnableKeyword("_EMISSION");
            slot = m;
            if (owned != null) owned.Add(m);
            return m;
        }

        private static Material FenceMat(int choice, List<Material> owned)
        {
            int c = choice % 3;
            if (c == 0) return Get(ref _fenceWhite, new Color(0.86f, 0.84f, 0.78f), 0.02f, 0.28f, owned);
            if (c == 1) return Get(ref _fenceBlue, new Color(0.60f, 0.69f, 0.75f), 0.02f, 0.28f, owned);
            return Get(ref _fenceTan, new Color(0.72f, 0.61f, 0.46f), 0.02f, 0.26f, owned);
        }

        private static Material HedgeMat(int choice, List<Material> owned)
        {
            int c = choice % 3;
            if (c == 0) return Get(ref _hedgeA, new Color(0.16f, 0.36f, 0.18f), 0.02f, 0.16f, owned);
            if (c == 1) return Get(ref _hedgeB, new Color(0.22f, 0.42f, 0.20f), 0.02f, 0.16f, owned);
            return Get(ref _hedgeC, new Color(0.13f, 0.30f, 0.20f), 0.02f, 0.16f, owned);
        }

        private static Material LeafMat(int choice, List<Material> owned)
        {
            int c = choice % 3;
            if (c == 0) return Get(ref _leafA, new Color(0.18f, 0.40f, 0.20f), 0.02f, 0.16f, owned);
            if (c == 1) return Get(ref _leafB, new Color(0.26f, 0.46f, 0.22f), 0.02f, 0.16f, owned);
            return Get(ref _leafC, new Color(0.15f, 0.34f, 0.24f), 0.02f, 0.16f, owned);
        }

        private static Material MailMat(int choice, List<Material> owned)
        {
            int c = choice % 3;
            if (c == 0) return Get(ref _mailRed, new Color(0.62f, 0.14f, 0.12f), 0.20f, 0.42f, owned);
            if (c == 1) return Get(ref _mailBlue, new Color(0.20f, 0.32f, 0.48f), 0.20f, 0.42f, owned);
            return Get(ref _mailCream, new Color(0.80f, 0.76f, 0.62f), 0.10f, 0.36f, owned);
        }

        // =====================================================================================================
        //  DETERMINISTIC HASH
        // =====================================================================================================

        private static int Hash(int a, int b, int c)
        {
            unchecked
            {
                uint h = (uint)a * 2654435761u;
                h = (h ^ ((uint)b * 2246822519u)) + 0x9E3779B9u + (h << 6) + (h >> 2);
                h = (h ^ ((uint)c * 3266489917u)) + 0x85EBCA6Bu + (h << 6) + (h >> 2);
                h ^= h >> 15;
                h *= 2246822519u;
                h ^= h >> 13;
                h *= 3266489917u;
                h ^= h >> 16;
                return (int)(h & 0x7FFFFFFFu);
            }
        }
    }
}
