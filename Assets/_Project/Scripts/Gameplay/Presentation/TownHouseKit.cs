// TownHouseKit.cs - UNDERLORD: real-house kit for the Ashford rework visual pass (docs/team/ashford-rework-visual-spec.md section 2).
//
// Replaces the plain filler cube on House lots with one of the 64 imported single-mesh house models
// (Resources/Buildings/Houses/House_01..64.fbx) and dresses the lot with a lived-in procedural yard:
//   concrete walkway + sidewalk apron, [driveway + ribbed garage door], bright green lawn slabs, white/cream
//   picket fence (chain-link rare) with gate posts, front hedges, flower beds / vegetable garden rows with
//   colour blooms, big round leafy trees (2-3 crown lobes) + porch shrubs, mailbox, trash bins, stepping stones,
//   optional front stoop canopy (2 posts + slab), porch light (emissive box, no Light component) and a
//   house-number plate.
// Schedule-I residential paint: every house instance is re-skinned from a deterministic 12-entry exterior
// palette (seeded by seed + houseKey): painted clapboard Siding walls, pitched Shingle roof, white/cream
// Wood trim and a painted door. The instance's renderer slots are classified wall / roof / trim / door /
// other from the imported material's name (M_House_Siding_*, _Brick_*, _Roof_*, _Trim_*, _Porch*, _Door_*)
// or colour; other slots (glass, foundation, metal, asphalt) keep their imported material. The imported
// shared FBX materials are NEVER mutated - only renderer.sharedMaterials is replaced on the instance, with
// cloned Lit materials cached by (surface, colour, smoothness) and registered in `owned` once per creation.
// Yard materials are cached (one per colour + surface) and textured through the lead-owned TownTextureLibrary
// (Concrete / Asphalt / Wood / Grass / Dirt / Siding / Shingle); every yard geometry part goes through
// Yard.Part, which hard-caps the yard at MaxYardParts (46) primitives per house.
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
        /// <summary>Hard cap on yard primitives (house excluded) per lot.</summary>
        public const int MaxYardParts = 46;

        private const string ResourcePrefix = "Buildings/Houses/House_";

        // Only booleans are cached: never Unity object references (they would survive past a scene unload).
        private static readonly Dictionary<int, bool> ModelLookup = new Dictionary<int, bool>(16);

        // Shared material cache (one material per colour + surface for the whole town; fake-null after teardown -> rebuilt).
        private static Shader _litShader;
        private static Shader _glowShader;
        private static Material _pathMat;
        private static Material _driveConcrete;
        private static Material _driveAsphalt;
        private static Material _fenceWhite;
        private static Material _fenceCream;
        private static Material _fenceWood;
        private static Material _chainMat;
        private static Material _postMat;
        private static Material _woodPost;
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
        private static Material _numberGlow;
        private static Material _lawnA;
        private static Material _lawnB;
        private static Material _garagePanel;
        private static Material _garageSlatMetal;
        private static Material _garageSlatWood;
        private static Material _soilMat;
        private static Material _bloomRed;
        private static Material _bloomYellow;
        private static Material _bloomWhite;
        private static Material _bloomGreen;
        private static Material _binA;
        private static Material _binB;
        private static Material _binLid;
        private static Material _stoneMat;

        // ---------------------------------------------------------------- house paint palettes (Schedule-I residential)
        // 12 exterior palettes: painted clapboard wall + shingle roof + white/cream trim + painted door.
        // Colours are sRGB hex values stored as raw /255 component floats (same convention as the project materials).
        private struct HousePalette
        {
            public Color Wall, Roof, Trim, Door;
        }

        private enum HouseSlot { Other, Wall, Roof, Trim, Door }

        private const float SidingTiling = 2f;
        private const float ShingleTiling = 3f;
        private const float TrimTiling = 2f;
        private const float DoorTiling = 1f;

        private static readonly HousePalette[] Palettes = BuildPalettes();

        // Cloned painted Lit materials keyed by packed (surface, colour, smoothness, metallic, tiling); fake-null after
        // teardown -> rebuilt on the next Build. Every created material is added to `owned` exactly once (creation branch).
        private static readonly Dictionary<long, Material> PaletteCache = new Dictionary<long, Material>(64);

        private static HousePalette[] BuildPalettes()
        {
            HousePalette[] p = new HousePalette[12];
            p[0] = MakePalette(0xE8DCC0, 0x3A3D42, 0xF0ECE0, 0x8E3528);  // cream / charcoal / white trim / barn red
            p[1] = MakePalette(0xEDE7D9, 0x3A3D42, 0xEFE2C2, 0x2E4059);  // white / charcoal / cream trim / navy
            p[2] = MakePalette(0xE4CF8F, 0x5A4636, 0xF0ECE0, 0x2F6B46);  // pale yellow / brown / white trim / green
            p[3] = MakePalette(0xA9C6D9, 0x3A3D42, 0xF0ECE0, 0x8E3528);  // pale blue / charcoal / white trim / barn red
            p[4] = MakePalette(0x9DB08A, 0x5A4636, 0xEFE2C2, 0x6B4A2E);  // sage / brown / cream trim / wood
            p[5] = MakePalette(0x9CC5B0, 0x3A3D42, 0xF0ECE0, 0x8E3528);  // mint / charcoal / white trim / barn red
            p[6] = MakePalette(0xD9B0A6, 0x3A3D42, 0xF0ECE0, 0x2F6B6B);  // soft pink / charcoal / white trim / teal
            p[7] = MakePalette(0xC9C7C0, 0x6E3A32, 0xF0ECE0, 0x2E4059);  // light grey / dark red / white trim / navy
            p[8] = MakePalette(0xD9C39A, 0x3F5344, 0xF0ECE0, 0x6B4A2E);  // tan / dark green / white trim / wood
            p[9] = MakePalette(0xB7D3E0, 0x6E3A32, 0xEFE2C2, 0x8E3528);  // sky / dark red / cream trim / barn red
            p[10] = MakePalette(0xE8DCC0, 0x3F5344, 0xF0ECE0, 0x2F6B6B); // cream / dark green / white trim / teal
            p[11] = MakePalette(0xE4CF8F, 0x3A3D42, 0xF0ECE0, 0x2E4059); // pale yellow / charcoal / white trim / navy
            return p;
        }

        private static HousePalette MakePalette(int wall, int roof, int trim, int door)
        {
            HousePalette p;
            p.Wall = HexColor(wall);
            p.Roof = HexColor(roof);
            p.Trim = HexColor(trim);
            p.Door = HexColor(door);
            return p;
        }

        private static Color HexColor(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }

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

            // Schedule-I residential paint: re-skin the instance's renderer slots from the seeded exterior palette
            // (shared FBX materials are never mutated; only renderer.sharedMaterials is replaced on the instance).
            int palIdx = PaintHouse(house, key, seed, owned);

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
            Transform yardRoot = new GameObject("HouseYard_" + key.ToString("00")).transform;
            yardRoot.position = Vector3.zero;
            yardRoot.rotation = Quaternion.identity;
            yardRoot.localScale = Vector3.one;
            yardRoot.SetParent(parent, true); // keeps world position/rotation/scale 1 whatever the parent's transform is

            // Lot-local frame: +Z = front (faces the street, lot.yaw 0 -> world +Z), +X = right, origin = lot centre.
            float yawRad = lot.yaw * Mathf.Deg2Rad;
            float sin = Mathf.Sin(yawRad);
            float cos = Mathf.Cos(yawRad);
            bool frontAlongX = Mathf.Abs(sin) > 0.5f; // yaw 90 / 270
            float frontHalf = (frontAlongX ? lot.rect.Width : lot.rect.Depth) * 0.5f;
            float sideHalf = (frontAlongX ? lot.rect.Depth : lot.rect.Width) * 0.5f;

            Yard y = new Yard
            {
                root = yardRoot,
                cx = lot.rect.CenterX,
                cz = lot.rect.CenterZ,
                rx = cos,
                rz = -sin,
                fx = sin,
                fz = cos,
                rot = lotRot
            };

            int h = Hash(seed, key, 17);

            Material pathMat = GetTex(ref _pathMat, new Color(0.64f, 0.60f, 0.54f), 0.02f, 0.22f, TownSurface.Concrete, 2f, owned);
            Material postMat = Get(ref _postMat, new Color(0.15f, 0.15f, 0.16f), 0.45f, 0.36f, owned);
            Material woodPostMat = GetTex(ref _woodPost, new Color(0.36f, 0.26f, 0.18f), 0.02f, 0.20f, TownSurface.Wood, 2f, owned);
            Material glowMat = GetGlow(ref _porchGlow, new Color(1f, 0.86f, 0.58f), new Color(2.1f, 1.65f, 0.80f), owned);

            // House bounds in the lot-local frame.
            float bx0 = bounds.min.x, bx1 = bounds.max.x, bz0 = bounds.min.z, bz1 = bounds.max.z;
            float hx0 = bx0 - 0.25f, hx1 = bx1 + 0.25f, hz0 = bz0 - 0.25f, hz1 = bz1 + 0.25f;

            const float walkHalf = 0.55f;    // 1.1 m walkway
            const float apronHalf = 0.68f;
            const float gateHalf = 0.95f;
            const float walkThick = 0.08f;
            float zPorch = bz1 + 0.06f;
            float yardEnd = frontHalf - 0.06f;
            float apronEnd = frontHalf + 1.35f;
            float apronTop = SidewalkTopY + 0.015f;
            float walkTop = GroundTopY + 0.065f;

            // ---------------------------------------------------------------- walkway (porch -> lot front -> sidewalk apron)
            if (frontHalf > 0.6f)
            {
                if (zPorch < yardEnd - 0.35f)
                {
                    float span = yardEnd - zPorch;
                    int slabs = span > 3.6f ? 3 : 2;
                    float gap = 0.035f;
                    float slabLen = (span - gap * (slabs - 1)) / slabs;
                    for (int i = 0; i < slabs; i++)
                    {
                        float z0 = zPorch + i * (slabLen + gap);
                        y.Part(PrimitiveType.Cube, "Walk_" + (i + 1), 0f, walkTop - walkThick * 0.5f, z0 + slabLen * 0.5f,
                            new Vector3(walkHalf * 2f, walkThick, slabLen), pathMat, false);
                    }
                }
                else if (zPorch < yardEnd - 0.05f)
                {
                    y.Part(PrimitiveType.Cube, "Walk_1", 0f, walkTop - walkThick * 0.5f, (zPorch + yardEnd) * 0.5f,
                        new Vector3(walkHalf * 2f, walkThick, yardEnd - zPorch), pathMat, false);
                }
                float apronStart = Mathf.Max(yardEnd, Mathf.Min(zPorch, frontHalf + 0.55f));
                if (apronEnd - apronStart > 0.15f)
                {
                    y.Part(PrimitiveType.Cube, "Walk_Apron", 0f, apronTop - 0.07f, (apronStart + apronEnd) * 0.5f,
                        new Vector3(apronHalf * 2f, 0.14f, apronEnd - apronStart), pathMat, false);
                }
            }

            // ---------------------------------------------------------------- driveway + garage (before fence/trees so they can avoid it)
            bool hasDrive = false, driveFront = false;
            int driveSide = ((h >> 5) & 1) == 0 ? 1 : -1;
            float dx0 = 0f, dx1 = 0f, dz0 = 0f, dz1 = 0f;
            bool driveOk = ((h >> 4) & 1) == 0 || sideHalf * 2f >= 11.5f;
            if (driveOk && sideHalf > 2.4f && frontHalf > 1.4f)
            {
                float limit = sideHalf - 0.28f;
                float xInner = gateHalf + 0.52f;               // leaves a stepping-stone gap beside the walkway
                float houseEdge = driveSide > 0 ? bx1 : -bx0;
                const float want = 2.6f;
                if (limit - xInner >= 2.02f && houseEdge - xInner >= 1.5f && frontHalf - bz1 > 0.75f)
                {
                    // front-facing garage driveway: street edge -> house front wall, door panel on the wall above it
                    float width = Mathf.Min(want, limit - xInner);
                    dx0 = driveSide > 0 ? xInner : -(xInner + width);
                    dx1 = driveSide > 0 ? xInner + width : -xInner;
                    dz0 = bz1 + 0.05f;
                    dz1 = frontHalf - 0.06f;
                    driveFront = true;
                }
                else
                {
                    // narrow house: strip driveway alongside the house from the street edge to the back lot line
                    float edge = houseEdge + 0.3f;
                    float room = limit - edge;
                    if (room >= 1.9f)
                    {
                        float width = Mathf.Min(room, want);
                        dx0 = driveSide > 0 ? edge : -(edge + width);
                        dx1 = driveSide > 0 ? edge + width : -edge;
                        dz0 = -frontHalf + 0.35f;
                        dz1 = frontHalf - 0.06f;
                    }
                }
                if (dx1 - dx0 >= 1.5f && dz1 - dz0 > 0.8f)
                {
                    Material driveMat = ((h >> 6) & 1) == 0
                        ? GetTex(ref _driveConcrete, new Color(0.56f, 0.55f, 0.53f), 0.02f, 0.22f, TownSurface.Concrete, 1.6f, owned)
                        : GetTex(ref _driveAsphalt, new Color(0.33f, 0.33f, 0.34f), 0.02f, 0.24f, TownSurface.Asphalt, 2f, owned);
                    y.Part(PrimitiveType.Cube, "Driveway", (dx0 + dx1) * 0.5f, GroundTopY + 0.02f, (dz0 + dz1) * 0.5f,
                        new Vector3(dx1 - dx0, 0.08f, dz1 - dz0), driveMat, false);
                    hasDrive = true;
                }
                else
                {
                    driveFront = false;
                }
            }
            if (hasDrive && driveFront)
            {
                // ribbed garage door: dark backing panel + 4 horizontal slats, only where the house front wall leaves room
                float doorH = 2.05f;
                float doorBottom = HouseY + 0.06f;
                float doorW = driveSide > 0
                    ? Mathf.Min(dx1 - 0.08f, bx1 - 0.14f) - (dx0 + 0.08f)
                    : (dx1 - 0.08f) - Mathf.Max(dx0 + 0.08f, bx0 + 0.14f);
                if (doorW >= 1.5f && y.HasRoom(5))
                {
                    doorW = Mathf.Min(doorW, 2.35f);
                    float doorCx = driveSide > 0 ? dx0 + 0.08f + doorW * 0.5f : dx1 - 0.08f - doorW * 0.5f;
                    Material panelMat = Get(ref _garagePanel, new Color(0.17f, 0.17f, 0.19f), 0.30f, 0.34f, owned);
                    Material slatMat = ((h >> 7) & 1) == 0
                        ? Get(ref _garageSlatMetal, new Color(0.42f, 0.43f, 0.46f), 0.45f, 0.42f, owned)
                        : GetTex(ref _garageSlatWood, new Color(0.50f, 0.36f, 0.24f), 0.02f, 0.26f, TownSurface.Wood, 2f, owned);
                    float doorZ = bz1 + 0.035f;
                    y.Part(PrimitiveType.Cube, "GarageDoor", doorCx, doorBottom + doorH * 0.5f, doorZ, new Vector3(doorW, doorH, 0.07f), panelMat, false);
                    const float slatH = 0.30f;
                    const float margin = 0.16f;
                    float gap = (doorH - 2f * margin - 4f * slatH) / 3f;
                    for (int i = 0; i < 4; i++)
                    {
                        float sy = doorBottom + margin + slatH * 0.5f + i * (slatH + gap);
                        y.Part(PrimitiveType.Cube, "GarageSlat" + (i + 1), doorCx, sy, doorZ + 0.045f, new Vector3(doorW - 0.12f, slatH, 0.05f), slatMat, false);
                    }
                }
            }

            // ---------------------------------------------------------------- fence plan
            bool picket = (h & 7) != 0; // white/cream picket fence on 7 of 8 houses; chain-link is rare
            Material fenceMat = picket ? FenceMat((h >> 2) % 5, owned) : Get(ref _chainMat, new Color(0.56f, 0.58f, 0.61f), 0.70f, 0.48f, owned);
            Material fencePostMat = picket ? fenceMat : postMat;
            float fenceFront = frontHalf - 0.22f;
            float fenceBack = -frontHalf + 0.22f;
            float fenceSide = sideHalf - 0.18f;
            bool fenceBoxOk = fenceSide > gateHalf + 0.5f && fenceFront - fenceBack > 0.8f;

            bool fFrontL = fenceBoxOk
                && NoOverlap(-fenceSide, -gateHalf, fenceFront - 0.15f, fenceFront + 0.15f, hx0, hx1, hz0, hz1)
                && !(hasDrive && Overlap(dx0, dx1, dz0, dz1, -fenceSide, -gateHalf, fenceFront - 0.15f, fenceFront + 0.15f));
            bool fFrontR = fenceBoxOk
                && NoOverlap(gateHalf, fenceSide, fenceFront - 0.15f, fenceFront + 0.15f, hx0, hx1, hz0, hz1)
                && !(hasDrive && Overlap(dx0, dx1, dz0, dz1, gateHalf, fenceSide, fenceFront - 0.15f, fenceFront + 0.15f));
            bool fSideL = fenceBoxOk
                && NoOverlap(-fenceSide - 0.15f, -fenceSide + 0.15f, fenceBack, fenceFront, hx0, hx1, hz0, hz1)
                && !(hasDrive && Overlap(dx0, dx1, dz0, dz1, -fenceSide - 0.15f, -fenceSide + 0.15f, fenceBack, fenceFront));
            bool fSideR = fenceBoxOk
                && NoOverlap(fenceSide - 0.15f, fenceSide + 0.15f, fenceBack, fenceFront, hx0, hx1, hz0, hz1)
                && !(hasDrive && Overlap(dx0, dx1, dz0, dz1, fenceSide - 0.15f, fenceSide + 0.15f, fenceBack, fenceFront));
            bool fBack = fenceBoxOk
                && NoOverlap(-fenceSide, fenceSide, fenceBack - 0.15f, fenceBack + 0.15f, hx0, hx1, hz0, hz1)
                && !(hasDrive && Overlap(dx0, dx1, dz0, dz1, -fenceSide, fenceSide, fenceBack - 0.15f, fenceBack + 0.15f));
            bool anyFront = fFrontL || fFrontR;
            bool anySide = fSideL || fSideR;
            bool postL = anyFront
                && NoOverlap(-gateHalf - 0.1f, -gateHalf + 0.1f, fenceFront - 0.1f, fenceFront + 0.1f, hx0, hx1, hz0, hz1)
                && !(hasDrive && Overlap(dx0, dx1, dz0, dz1, -gateHalf - 0.1f, -gateHalf + 0.1f, fenceFront - 0.1f, fenceFront + 0.1f));
            bool postR = anyFront
                && NoOverlap(gateHalf - 0.1f, gateHalf + 0.1f, fenceFront - 0.1f, fenceFront + 0.1f, hx0, hx1, hz0, hz1)
                && !(hasDrive && Overlap(dx0, dx1, dz0, dz1, gateHalf - 0.1f, gateHalf + 0.1f, fenceFront - 0.1f, fenceFront + 0.1f));

            // ---------------------------------------------------------------- hedge plan (front of the house / side walls on shallow lots)
            Material hedgeMat = HedgeMat((h >> 8) % 3, owned);
            const float hedgeH = 0.70f;
            bool hedgeL = false, hedgeR = false;
            bool frontHedgeBranch = bz1 + 0.72f < frontHalf - 0.12f && sideHalf > gateHalf + 0.9f;
            float hedLx0 = 0f, hedLx1 = 0f, hedRx0 = 0f, hedRx1 = 0f, hedZ0 = 0f, hedZ1 = 0f;
            if (frontHedgeBranch)
            {
                float hz = bz1 + 0.42f;
                float lx0 = Mathf.Max(bx0 + 0.25f, -(sideHalf - 0.45f));
                float lx1 = -(gateHalf + 0.18f);
                if (lx1 - lx0 >= 0.8f)
                {
                    float len = Mathf.Min(lx1 - lx0, 3.2f);
                    float x0 = lx1 - len, x1 = lx1;
                    if (!(hasDrive && Overlap(dx0, dx1, dz0, dz1, x0, x1, hz - 0.28f, hz + 0.28f)))
                    {
                        hedLx0 = x0; hedLx1 = x1; hedZ0 = hz - 0.28f; hedZ1 = hz + 0.28f; hedgeL = true;
                    }
                }
                float rx0 = gateHalf + 0.18f;
                float rx1 = Mathf.Min(bx1 - 0.25f, sideHalf - 0.45f);
                if (rx1 - rx0 >= 0.8f)
                {
                    float len = Mathf.Min(rx1 - rx0, 3.2f);
                    float x0 = rx0, x1 = rx0 + len;
                    if (!(hasDrive && Overlap(dx0, dx1, dz0, dz1, x0, x1, hz - 0.28f, hz + 0.28f)))
                    {
                        hedRx0 = x0; hedRx1 = x1; hedZ0 = hz - 0.28f; hedZ1 = hz + 0.28f; hedgeR = true;
                    }
                }
            }
            else if (sideHalf > 1.6f && frontHalf > 1.4f)
            {
                // shallow front yard: low hedges along the side walls instead
                float hzc = Mathf.Clamp(bz1 - 0.9f, -frontHalf + 0.9f, frontHalf - 0.9f);
                float hedgeX = sideHalf - 0.55f;
                float ez0 = hzc - 0.85f, ez1 = hzc + 0.85f;
                if (NoOverlap(-hedgeX - 0.3f, -hedgeX + 0.3f, ez0, ez1, hx0, hx1, hz0, hz1)
                    && !(hasDrive && Overlap(dx0, dx1, dz0, dz1, -hedgeX - 0.3f, -hedgeX + 0.3f, ez0, ez1)))
                {
                    hedLx0 = -hedgeX - 0.275f; hedLx1 = -hedgeX + 0.275f; hedZ0 = ez0; hedZ1 = ez1; hedgeL = true;
                }
                if (NoOverlap(hedgeX - 0.3f, hedgeX + 0.3f, ez0, ez1, hx0, hx1, hz0, hz1)
                    && !(hasDrive && Overlap(dx0, dx1, dz0, dz1, hedgeX - 0.3f, hedgeX + 0.3f, ez0, ez1)))
                {
                    hedRx0 = hedgeX - 0.275f; hedRx1 = hedgeX + 0.275f; hedZ0 = ez0; hedZ1 = ez1; hedgeR = true;
                }
            }

            // ---------------------------------------------------------------- lawn plan (front-yard strips beside the walkway)
            float lz0 = bz1 + 0.16f, lz1 = frontHalf - 0.30f;
            bool lawnL = false, lawnR = false;
            float laL0 = 0f, laL1 = 0f, laR0 = 0f, laR1 = 0f;
            if (lz1 - lz0 >= 0.7f)
            {
                laL0 = -sideHalf + 0.30f; laL1 = -walkHalf - 0.10f;
                lawnL = ClipLawn(ref laL0, ref laL1, lz0, lz1, hasDrive, dx0, dx1, dz0, dz1);
                laR0 = walkHalf + 0.10f; laR1 = sideHalf - 0.30f;
                lawnR = ClipLawn(ref laR0, ref laR1, lz0, lz1, hasDrive, dx0, dx1, dz0, dz1);
            }

            // ---------------------------------------------------------------- garden plan (2-4 rows on some seeds, wider lawn side)
            bool hasGarden = false;
            float gx0 = 0f, gx1 = 0f, gz0 = 0f, gz1 = 0f;
            int gardenRows = 0;
            if (((h >> 18) & 1) == 0 && (lawnL || lawnR))
            {
                bool useLeft = lawnL && (!lawnR || (laL1 - laL0) >= (laR1 - laR0) - 0.05f);
                float gx0c = useLeft ? laL0 : laR0;
                float gx1c = useLeft ? laL1 : laR1;
                bool sideHedge = useLeft ? hedgeL : hedgeR;
                if (gx1c - gx0c >= 0.95f)
                {
                    float zStart = (frontHedgeBranch && sideHedge) ? bz1 + 0.80f : Mathf.Max(lz0 + 0.10f, bz1 + 0.28f);
                    float avail = lz1 - 0.06f - zStart - 0.34f;
                    int maxByZ = avail >= 0f ? (int)(avail / 0.50f) + 1 : 0;
                    int wantRows = 2 + ((h >> 21) % 3);
                    gardenRows = Mathf.Min(wantRows, maxByZ);
                    if (gardenRows >= 2)
                    {
                        gx0 = gx0c + 0.07f;
                        gx1 = gx1c - 0.07f;
                        gz0 = zStart;
                        gz1 = zStart + (gardenRows - 1) * 0.50f + 0.34f;
                        hasGarden = true;
                    }
                    else
                    {
                        gardenRows = 0;
                    }
                }
            }

            // ---------------------------------------------------------------- flower bed plan (compact bed along the walk when the row garden did not fit)
            bool hasBed = false;
            float bdx0 = 0f, bdx1 = 0f, bdz0 = 0f, bdz1 = 0f;
            if (!hasGarden && (lawnL || lawnR))
            {
                bool bedLeft = lawnL && (!lawnR || (laL1 - laL0) >= (laR1 - laR0) - 0.05f);
                float bxA = bedLeft ? laL0 : laR0;
                float bxB = bedLeft ? laL1 : laR1;
                float bedLen = Mathf.Min(1.5f, bxB - bxA - 0.02f);
                if (bedLen >= 0.7f)
                {
                    float sideSign = bedLeft ? -1f : 1f;
                    float edge = walkHalf + 0.12f;
                    bdx0 = sideSign > 0 ? edge : -(edge + bedLen);
                    bdx1 = sideSign > 0 ? edge + bedLen : -edge;
                    float bedZc = lz1 - 0.22f; // near the sidewalk end of the walkway
                    bdz0 = bedZc - 0.17f;
                    bdz1 = bedZc + 0.17f;
                    if (!(hasDrive && Overlap(dx0, dx1, dz0, dz1, bdx0 - 0.05f, bdx1 + 0.05f, bdz0 - 0.05f, bdz1 + 0.05f)))
                        hasBed = true;
                }
            }

            // ---------------------------------------------------------------- trash bin plan (tucked beside the house, non-drive side)
            int binSide = hasDrive ? -driveSide : (((h >> 14) & 1) == 0 ? 1 : -1);
            float binEdge = binSide > 0 ? bx1 : -bx0;
            float binX = binSide * (binEdge + 0.52f);
            float binZ = bz0 + 0.85f;
            int binCount = 0;
            if (Mathf.Abs(binX) < fenceSide - 0.35f && binZ > -frontHalf + 0.45f && binZ < frontHalf - 0.7f
                && NoOverlap(binX - 0.28f, binX + 0.28f, binZ - 0.28f, binZ + 0.92f, bx0 - 0.15f, bx1 + 0.15f, bz0 - 0.15f, bz1 + 0.15f)
                && !(hasDrive && Overlap(dx0, dx1, dz0, dz1, binX - 0.32f, binX + 0.32f, binZ - 0.32f, binZ + 0.95f)))
            {
                binCount = ((h >> 13) & 3) == 0 ? 2 : 1;
                if (binCount == 2 && binZ + 0.60f + 0.35f > frontHalf - 0.4f) binCount = 1;
            }

            // ---------------------------------------------------------------- tree plan (1 big shade tree + 1 small ornamental tree)
            int pick1 = -1, pick2 = -1;
            float[] candX = new float[6];
            float[] candZ = new float[6];
            if (sideHalf > 1.7f && frontHalf > 1.5f)
            {
                float tx = sideHalf - 1.15f;
                float tzF = frontHalf - 1.25f;
                float tzB = -frontHalf + 1.15f;
                candX[0] = -tx; candZ[0] = tzF;
                candX[1] = tx; candZ[1] = tzF;
                candX[2] = -tx; candZ[2] = tzB;
                candX[3] = tx; candZ[3] = tzB;
                candX[4] = -tx; candZ[4] = 0f;
                candX[5] = tx; candZ[5] = 0f;
                int start = h % 6;
                for (int i = 0; i < 6; i++)
                {
                    int idx = (start + i) % 6;
                    float px = candX[idx], pz = candZ[idx];
                    float r = pick1 < 0 ? 0.55f : 0.45f;
                    if (Mathf.Abs(px) > sideHalf - 0.5f || Mathf.Abs(pz) > frontHalf - 0.5f) continue;
                    if (!NoOverlap(px - r, px + r, pz - r, pz + r, hx0, hx1, hz0, hz1)) continue; // trunk clear of the walls; canopy may overhang
                    if (pz > bz1 - 0.5f && Mathf.Abs(px) < gateHalf + 1.05f) continue;             // keep the walkway clear
                    if (hasDrive && Overlap(dx0, dx1, dz0, dz1, px - r - 0.35f, px + r + 0.35f, pz - r - 0.35f, pz + r + 0.35f)) continue;
                    if (hasGarden && Overlap(gx0 - 0.25f, gx1 + 0.25f, gz0 - 0.25f, gz1 + 0.25f, px - r, px + r, pz - r, pz + r)) continue;
                    if (hedgeL && Overlap(hedLx0, hedLx1, hedZ0, hedZ1, px - r, px + r, pz - r, pz + r)) continue;
                    if (hedgeR && Overlap(hedRx0, hedRx1, hedZ0, hedZ1, px - r, px + r, pz - r, pz + r)) continue;
                    if (binCount > 0 && Overlap(binX - 0.45f, binX + 0.45f, binZ - 0.45f, binZ + 1.05f, px - r, px + r, pz - r, pz + r)) continue;
                    if (pick1 < 0)
                    {
                        pick1 = idx;
                        continue;
                    }
                    if (Mathf.Abs(px - candX[pick1]) + Mathf.Abs(pz - candZ[pick1]) >= 2.6f)
                    {
                        pick2 = idx;
                        break;
                    }
                }
            }

            // ---------------------------------------------------------------- porch shrubs (round leafy spheres flanking the walk at the front wall)
            float shrubX = walkHalf + 0.30f;
            float shrubZ = bz1 + 0.30f;
            bool shrubL = false, shrubR = false;
            if (frontHalf - bz1 >= 0.85f && sideHalf >= shrubX + 0.30f)
            {
                shrubL = lawnL
                    && !(hasDrive && Overlap(dx0, dx1, dz0, dz1, -shrubX - 0.26f, -shrubX + 0.26f, shrubZ - 0.26f, shrubZ + 0.26f))
                    && !(hasGarden && Overlap(gx0 - 0.05f, gx1 + 0.05f, gz0 - 0.05f, gz1 + 0.05f, -shrubX - 0.25f, -shrubX + 0.25f, shrubZ - 0.25f, shrubZ + 0.25f))
                    && !(hasBed && Overlap(bdx0 - 0.05f, bdx1 + 0.05f, bdz0 - 0.05f, bdz1 + 0.05f, -shrubX - 0.25f, -shrubX + 0.25f, shrubZ - 0.25f, shrubZ + 0.25f));
                shrubR = lawnR
                    && !(hasDrive && Overlap(dx0, dx1, dz0, dz1, shrubX - 0.26f, shrubX + 0.26f, shrubZ - 0.26f, shrubZ + 0.26f))
                    && !(hasGarden && Overlap(gx0 - 0.05f, gx1 + 0.05f, gz0 - 0.05f, gz1 + 0.05f, shrubX - 0.25f, shrubX + 0.25f, shrubZ - 0.25f, shrubZ + 0.25f))
                    && !(hasBed && Overlap(bdx0 - 0.05f, bdx1 + 0.05f, bdz0 - 0.05f, bdz1 + 0.05f, shrubX - 0.25f, shrubX + 0.25f, shrubZ - 0.25f, shrubZ + 0.25f));
            }

            // =================================================================================================
            //  BUILD (priority order; Yard.Part refuses anything past MaxYardParts)
            // =================================================================================================

            // ---------------------------------------------------------------- lawn slabs (low grass, top 0.03)
            if (lawnL || lawnR)
            {
                Material lawnMat = LawnMat((h >> 19) & 1, owned);
                float lc = (lz0 + lz1) * 0.5f;
                if (lawnL)
                {
                    y.Part(PrimitiveType.Cube, "Lawn_L", (laL0 + laL1) * 0.5f, 0.005f, lc,
                        new Vector3(laL1 - laL0, 0.05f, lz1 - lz0), lawnMat, false);
                }
                if (lawnR)
                {
                    y.Part(PrimitiveType.Cube, "Lawn_R", (laR0 + laR1) * 0.5f, 0.005f, lc,
                        new Vector3(laR1 - laR0, 0.05f, lz1 - lz0), lawnMat, false);
                }
            }

            // ---------------------------------------------------------------- fence segments + posts (colliders: picket panels + posts)
            if (fFrontL) FenceSeg(y, "Fence_FrontL", -fenceSide, -gateHalf, fenceFront, fenceFront, picket, fenceMat);
            if (fFrontR) FenceSeg(y, "Fence_FrontR", gateHalf, fenceSide, fenceFront, fenceFront, picket, fenceMat);
            if (fSideL) FenceSeg(y, "Fence_SideL", -fenceSide, -fenceSide, fenceBack, fenceFront, picket, fenceMat);
            if (fSideR) FenceSeg(y, "Fence_SideR", fenceSide, fenceSide, fenceBack, fenceFront, picket, fenceMat);
            if (fBack) FenceSeg(y, "Fence_Back", -fenceSide, fenceSide, fenceBack, fenceBack, picket, fenceMat);
            if (anyFront)
            {
                float postH = picket ? 1.04f : 1.16f;
                float postW = picket ? 0.11f : 0.08f;
                if (postL) Post(y, "Fence_PostL", -gateHalf, fenceFront, postW, postH, fencePostMat);
                if (postR) Post(y, "Fence_PostR", gateHalf, fenceFront, postW, postH, fencePostMat);
            }
            if (!picket && anySide)
            {
                Post(y, "Fence_CornerL", -fenceSide, fenceBack, 0.08f, 1.10f, postMat);
                Post(y, "Fence_CornerR", fenceSide, fenceBack, 0.08f, 1.10f, postMat);
            }

            // ---------------------------------------------------------------- trees (big shade 2.55-3.03 m + small ornamental 2.2-2.56 m)
            if (pick1 >= 0 && y.HasRoom(4))
            {
                Material bark = Get(ref _barkMat, new Color(0.30f, 0.22f, 0.15f), 0.02f, 0.18f, owned);
                int tone = (h >> 3) % 3;
                Material bigLeafA = LeafMat(tone, owned);
                Material bigLeafB = LeafMat((tone + 1) % 3, owned);
                float trunkH = 2.75f + ((h >> 9) % 4) * 0.16f;
                float thick = 0.28f + ((h >> 12) % 3) * 0.03f;
                float canopy = 2.62f + ((h >> 14) & 3) * 0.14f;
                float bias = ((h >> 16) & 1) == 0 ? 1f : -1f;
                BuildTree(y, "Tree_1", candX[pick1], candZ[pick1], trunkH, thick, canopy, 3, bark, bigLeafA, bigLeafB, bias);
            }
            if (pick2 >= 0 && y.HasRoom(3))
            {
                Material bark = Get(ref _barkMat, new Color(0.30f, 0.22f, 0.15f), 0.02f, 0.18f, owned);
                int tone = ((h >> 3) + 2) % 3;
                Material smallLeafA = LeafMat(tone, owned);
                Material smallLeafB = LeafMat((tone + 1) % 3, owned);
                float trunkH = 2.35f + ((h >> 17) & 3) * 0.12f;
                float bias = ((h >> 18) & 1) == 0 ? 1f : -1f;
                BuildTree(y, "Tree_2", candX[pick2], candZ[pick2], trunkH, 0.19f, 1.82f, 2, bark, smallLeafA, smallLeafB, bias);
            }

            // ---------------------------------------------------------------- mailbox at the curb (inside lot + 1.35 m toward the street)
            {
                float mailX = ((h & 1) == 0 ? 1f : -1f) * (gateHalf + 0.5f);
                float maxMailX = Mathf.Max(0.2f, sideHalf - 0.05f);
                if (Mathf.Abs(mailX) > maxMailX) mailX = Mathf.Sign(mailX) * maxMailX;
                float mailZ = frontHalf + 1.15f;
                y.Part(PrimitiveType.Cube, "Mail_Post", mailX, GroundTopY + 0.525f, mailZ, new Vector3(0.10f, 1.05f, 0.10f), woodPostMat, false);
                Material mailMat = MailMat((h >> 11) % 3, owned);
                y.Part(PrimitiveType.Cube, "Mail_Box", mailX, GroundTopY + 1.12f, mailZ, new Vector3(0.26f, 0.24f, 0.44f), mailMat, false);
            }

            // ---------------------------------------------------------------- porch light (emissive box, no Light) + house number plate
            if (glowMat != null && frontHalf > 0.8f && sideHalf > 0.8f)
            {
                float plx = ((h >> 7) & 1) == 0 ? 1f : -1f;
                plx *= Mathf.Min(0.95f, sideHalf * 0.4f);
                y.Part(PrimitiveType.Cube, "PorchLight", plx, HouseY + 2.05f, bz1 + 0.05f, new Vector3(0.16f, 0.24f, 0.14f), glowMat, false);
            }
            if (bx1 - bx0 >= 1.0f && frontHalf > 0.8f)
            {
                Material numberMat = GetGlow(ref _numberGlow, new Color(0.94f, 0.82f, 0.46f), new Color(0.60f, 0.46f, 0.20f), owned);
                if (numberMat != null)
                {
                    float nx = ((h >> 12) & 1) == 0 ? -(walkHalf + 0.22f) : (walkHalf + 0.22f);
                    nx = Mathf.Clamp(nx, bx0 + 0.22f, bx1 - 0.22f);
                    y.Part(PrimitiveType.Cube, "HouseNumber", nx, HouseY + 1.52f, bz1 + 0.04f, new Vector3(0.36f, 0.22f, 0.05f), numberMat, false);
                }
            }

            // ---------------------------------------------------------------- front stoop canopy (2 posts + slab) + porch shrubs
            // Clear of the house bounds (the slab starts at the front wall plane bz1, posts stand in the yard in front of
            // bz1) and clear of the walkway (posts at x = +/-0.80 sit outside the 1.1 m walk). No colliders.
            if (frontHalf - bz1 >= 1.62f && sideHalf >= 1.05f && y.HasRoom(3)
                && !(hasDrive && Overlap(dx0, dx1, dz0, dz1, -1.0f, 1.0f, bz1 - 0.05f, bz1 + 1.30f)))
            {
                Material trimMat = HouseTrimMat(palIdx, owned);
                if (trimMat != null)
                {
                    float slabY = HouseY + 2.58f;
                    y.Part(PrimitiveType.Cube, "PorchCanopy_Slab", 0f, slabY, bz1 + 0.62f, new Vector3(1.90f, 0.12f, 1.24f), trimMat, false);
                    float postTop = slabY - 0.06f;
                    float postH = postTop - GroundTopY;
                    float postZ = bz1 + 1.12f;
                    y.Part(PrimitiveType.Cube, "PorchCanopy_PostL", -0.80f, GroundTopY + postH * 0.5f, postZ, new Vector3(0.12f, postH, 0.12f), trimMat, false);
                    y.Part(PrimitiveType.Cube, "PorchCanopy_PostR", 0.80f, GroundTopY + postH * 0.5f, postZ, new Vector3(0.12f, postH, 0.12f), trimMat, false);
                }
            }
            if (shrubL || shrubR)
            {
                Material shrubMat = LeafMat((h >> 19) & 1, owned);
                if (shrubMat != null)
                {
                    if (shrubL && y.HasRoom(1))
                        y.Part(PrimitiveType.Sphere, "Shrub_L", -shrubX, GroundTopY + 0.24f, shrubZ, new Vector3(0.50f, 0.46f, 0.50f), shrubMat, false);
                    if (shrubR && y.HasRoom(1))
                        y.Part(PrimitiveType.Sphere, "Shrub_R", shrubX, GroundTopY + 0.24f, shrubZ, new Vector3(0.50f, 0.46f, 0.50f), shrubMat, false);
                }
            }

            // ---------------------------------------------------------------- hedges (no colliders; skipped when the part cap is reached)
            if (hedgeL && y.HasRoom(1))
            {
                y.Part(PrimitiveType.Cube, "Hedge_L", (hedLx0 + hedLx1) * 0.5f, GroundTopY + hedgeH * 0.5f + 0.02f, (hedZ0 + hedZ1) * 0.5f,
                    new Vector3(hedLx1 - hedLx0, hedgeH, hedZ1 - hedZ0), hedgeMat, false);
            }
            if (hedgeR && y.HasRoom(1))
            {
                y.Part(PrimitiveType.Cube, "Hedge_R", (hedRx0 + hedRx1) * 0.5f, GroundTopY + hedgeH * 0.5f + 0.02f, (hedZ0 + hedZ1) * 0.5f,
                    new Vector3(hedRx1 - hedRx0, hedgeH, hedZ1 - hedZ0), hedgeMat, false);
            }

            // ---------------------------------------------------------------- trash bins beside the house (cylinder + lid, no colliders)
            if (binCount > 0)
            {
                Material binMat = BinMat((h >> 13) & 1, owned);
                Material lidMat = Get(ref _binLid, new Color(0.15f, 0.16f, 0.17f), 0.10f, 0.30f, owned);
                for (int i = 0; i < binCount; i++)
                {
                    if (!y.HasRoom(2)) break;
                    float bz = binZ + i * 0.60f;
                    y.Part(PrimitiveType.Cylinder, "Bin_" + (i + 1), binX, 0.41f, bz, new Vector3(0.46f, 0.41f, 0.46f), binMat, false);
                    y.Part(PrimitiveType.Cylinder, "BinLid_" + (i + 1), binX, 0.875f, bz, new Vector3(0.52f, 0.035f, 0.52f), lidMat, false);
                }
            }

            // ---------------------------------------------------------------- garden rows (soil strip + 2 coloured bloom dots each)
            Material soil = (hasGarden || hasBed)
                ? GetTex(ref _soilMat, new Color(0.26f, 0.18f, 0.12f), 0.02f, 0.10f, TownSurface.Dirt, 1.5f, owned)
                : null;
            if (hasGarden)
            {
                int rowsBudget = (MaxYardParts - y.parts) / 3;
                int rows = Mathf.Min(gardenRows, rowsBudget);
                if (rows < 2) rows = 0;
                float gcx = (gx0 + gx1) * 0.5f;
                float len = gx1 - gx0;
                for (int r = 0; r < rows; r++)
                {
                    float zc = gz0 + 0.17f + r * 0.50f;
                    y.Part(PrimitiveType.Cube, "Garden_Soil" + (r + 1), gcx, GroundTopY + 0.075f, zc,
                        new Vector3(len, 0.06f, 0.34f), soil, false);
                    int bloomIdx = ((h >> 21) + r * 2 + (h & 1)) & 3;
                    Material bloomA = BloomMat(bloomIdx, owned);
                    Material bloomB = BloomMat((bloomIdx + 1 + ((h >> (r + 3)) & 1)) & 3, owned);
                    float jitterA = (((h >> (r + 2)) & 3) - 1.5f) * 0.025f;
                    float jitterB = (((h >> (r + 4)) & 3) - 1.5f) * 0.025f;
                    y.Part(PrimitiveType.Sphere, "Garden_Bloom" + (r + 1) + "a", gcx - len * 0.22f, GroundTopY + 0.155f, zc + jitterA,
                        new Vector3(0.18f, 0.15f, 0.18f), bloomA, false);
                    y.Part(PrimitiveType.Sphere, "Garden_Bloom" + (r + 1) + "b", gcx + len * 0.22f, GroundTopY + 0.15f, zc + jitterB,
                        new Vector3(0.16f, 0.14f, 0.16f), bloomB, false);
                }
            }

            // ---------------------------------------------------------------- flower bed (soil strip + 2 colour blooms alongside the walk)
            if (hasBed && y.HasRoom(3))
            {
                float bCx = (bdx0 + bdx1) * 0.5f;
                float bLen = bdx1 - bdx0;
                float bZc = (bdz0 + bdz1) * 0.5f;
                y.Part(PrimitiveType.Cube, "FlowerBed_Soil", bCx, GroundTopY + 0.075f, bZc, new Vector3(bLen, 0.06f, 0.34f), soil, false);
                int bloomIdx = ((h >> 21) + (h & 1) + 1) & 3;
                float jA = (((h >> 5) & 3) - 1.5f) * 0.025f;
                float jB = (((h >> 7) & 3) - 1.5f) * 0.025f;
                y.Part(PrimitiveType.Sphere, "FlowerBed_BloomA", bCx - bLen * 0.26f, GroundTopY + 0.155f, bZc + jA,
                    new Vector3(0.20f, 0.16f, 0.20f), BloomMat(bloomIdx, owned), false);
                y.Part(PrimitiveType.Sphere, "FlowerBed_BloomB", bCx + bLen * 0.26f, GroundTopY + 0.150f, bZc + jB,
                    new Vector3(0.18f, 0.15f, 0.18f), BloomMat((bloomIdx + 1 + ((h >> 9) & 1)) & 3, owned), false);
            }

            // ---------------------------------------------------------------- stepping stones from the driveway to the walkway (some seeds)
            if (driveFront && ((h >> 15) & 1) == 0 && y.HasRoom(2))
            {
                float inner = walkHalf + 0.08f;
                float outer = (driveSide > 0 ? dx0 : -dx1) - 0.06f;
                float gapW = outer - inner;
                float sz = bz1 + 0.85f;
                if (gapW > 0.55f && sz + 0.68f + 0.32f < frontHalf - 0.25f)
                {
                    Material stoneMat = GetTex(ref _stoneMat, new Color(0.70f, 0.67f, 0.62f), 0.02f, 0.20f, TownSurface.Concrete, 1.5f, owned);
                    float s0x = driveSide * (inner + gapW * 0.28f);
                    float s1x = driveSide * (inner + gapW * 0.72f);
                    y.Part(PrimitiveType.Cube, "StepStone_1", s0x, GroundTopY + 0.05f, sz, new Vector3(0.42f, 0.05f, 0.58f), stoneMat, false);
                    y.Part(PrimitiveType.Cube, "StepStone_2", s1x, GroundTopY + 0.05f, sz + 0.68f, new Vector3(0.42f, 0.05f, 0.58f), stoneMat, false);
                }
            }

            return true;
        }

        // =====================================================================================================
        //  YARD BUILDER + HELPERS
        // =====================================================================================================

        /// <summary>Lot-local placement frame + part budget for one house yard.</summary>
        private sealed class Yard
        {
            public Transform root;
            public float cx, cz, rx, rz, fx, fz;
            public Quaternion rot;
            public int parts;

            public Vector3 World(float lx, float y, float lz)
            {
                return new Vector3(cx + rx * lx + fx * lz, y, cz + rz * lx + fz * lz);
            }

            public bool HasRoom(int n)
            {
                return parts + n <= MaxYardParts;
            }

            public GameObject Part(PrimitiveType type, string name, float lx, float y, float lz, Vector3 scale, Material mat, bool keepCollider)
            {
                if (parts >= MaxYardParts) return null;
                parts++;
                GameObject go = GameObject.CreatePrimitive(type);
                if (!keepCollider)
                {
                    Collider col = go.GetComponent<Collider>();
                    if (col != null) DestroyOrImmediate(col);
                }
                go.name = name;
                Transform t = go.transform;
                t.SetParent(root, false);
                t.SetPositionAndRotation(World(lx, y, lz), rot);
                t.localScale = scale;
                Renderer r = go.GetComponent<Renderer>();
                if (r != null && mat != null) r.sharedMaterial = mat;
                return go;
            }
        }

        private static void FenceSeg(Yard y, string name, float x0, float x1, float z0, float z1, bool picket, Material mat)
        {
            float lenX = Mathf.Abs(x1 - x0);
            float lenZ = Mathf.Abs(z1 - z0);
            float h = picket ? 0.86f : 1.15f;
            float thickness = picket ? 0.09f : 0.05f;
            Vector3 size = lenX > lenZ ? new Vector3(lenX, h, thickness) : new Vector3(thickness, h, lenZ);
            float top = picket ? 0.94f : 1.20f;
            y.Part(PrimitiveType.Cube, name, (x0 + x1) * 0.5f, top - h * 0.5f, (z0 + z1) * 0.5f, size, mat, picket);
        }

        private static void Post(Yard y, string name, float lx, float lz, float width, float height, Material mat)
        {
            y.Part(PrimitiveType.Cube, name, lx, GroundTopY + height * 0.5f, lz, new Vector3(width, height, width), mat, true);
        }

        private static void BuildTree(Yard y, string name, float lx, float lz, float trunkHeight, float trunkWidth, float canopySize,
            int canopyCount, Material bark, Material leafA, Material leafB, float sideBias)
        {
            y.Part(PrimitiveType.Cylinder, name + "_Trunk", lx, GroundTopY + trunkHeight * 0.5f, lz, new Vector3(trunkWidth, trunkHeight * 0.5f, trunkWidth), bark, false);
            y.Part(PrimitiveType.Sphere, name + "_CrownA", lx, GroundTopY + trunkHeight + canopySize * 0.20f, lz,
                new Vector3(canopySize, canopySize * 0.86f, canopySize), leafA, false);
            if (canopyCount >= 2)
            {
                y.Part(PrimitiveType.Sphere, name + "_CrownB", lx + sideBias * canopySize * 0.26f, GroundTopY + trunkHeight + canopySize * 0.46f, lz + canopySize * 0.10f,
                    new Vector3(canopySize * 0.70f, canopySize * 0.62f, canopySize * 0.70f), leafB, false);
            }
            if (canopyCount >= 3)
            {
                y.Part(PrimitiveType.Sphere, name + "_CrownC", lx - sideBias * canopySize * 0.30f, GroundTopY + trunkHeight + canopySize * 0.14f, lz - canopySize * 0.12f,
                    new Vector3(canopySize * 0.64f, canopySize * 0.56f, canopySize * 0.64f), leafB, false);
            }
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

        private static bool Overlap(float ax0, float ax1, float az0, float az1, float bx0, float bx1, float bz0, float bz1)
        {
            return ax0 < bx1 && ax1 > bx0 && az0 < bz1 && az1 > bz0;
        }

        // Clips a lawn strip around the driveway: keeps the wider of the two remaining pieces, false if neither is >= 0.55 m wide.
        private static bool ClipLawn(ref float x0, ref float x1, float z0, float z1, bool hasDrive, float dx0, float dx1, float dz0, float dz1)
        {
            if (hasDrive && Overlap(x0, x1, z0, z1, dx0, dx1, dz0, dz1))
            {
                float leftW = Mathf.Min(x1, dx0 - 0.10f) - x0;
                float rightW = x1 - Mathf.Max(x0, dx1 + 0.10f);
                if (leftW < 0.55f && rightW < 0.55f) return false;
                if (leftW >= rightW) x1 = Mathf.Min(x1, dx0 - 0.10f);
                else x0 = Mathf.Max(x0, dx1 + 0.10f);
            }
            return x1 - x0 >= 0.55f;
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

        // Lit material + procedural surface texture from the shared TownTextureLibrary (keeps _BaseColor tint).
        private static Material GetTex(ref Material slot, Color color, float metallic, float smoothness, TownSurface surface, float tiling, List<Material> owned)
        {
            if (slot != null) return slot;
            Material m = Get(ref slot, color, metallic, smoothness, owned);
            if (m != null) TownTextureLibrary.Apply(m, surface, tiling);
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

        // Picket paints: mostly white, then cream, stained wood rare (all carry the Wood plank texture).
        private static Material FenceMat(int choice, List<Material> owned)
        {
            int c = ((choice % 5) + 5) % 5;
            if (c <= 2) return GetTex(ref _fenceWhite, HexColor(0xEEEBE0), 0.02f, 0.26f, TownSurface.Wood, 2f, owned);
            if (c == 3) return GetTex(ref _fenceCream, HexColor(0xEFE3C4), 0.02f, 0.26f, TownSurface.Wood, 2f, owned);
            return GetTex(ref _fenceWood, new Color(0.62f, 0.45f, 0.29f), 0.02f, 0.24f, TownSurface.Wood, 2f, owned);
        }

        private static Material HedgeMat(int choice, List<Material> owned)
        {
            int c = choice % 3;
            if (c == 0) return GetTex(ref _hedgeA, new Color(0.22f, 0.42f, 0.22f), 0.02f, 0.16f, TownSurface.Grass, 1.6f, owned);
            if (c == 1) return GetTex(ref _hedgeB, new Color(0.28f, 0.46f, 0.22f), 0.02f, 0.16f, TownSurface.Grass, 1.6f, owned);
            return GetTex(ref _hedgeC, new Color(0.18f, 0.36f, 0.24f), 0.02f, 0.16f, TownSurface.Grass, 1.6f, owned);
        }

        private static Material LawnMat(int choice, List<Material> owned)
        {
            // bright mid-green lawns: #5E8C4A / #6FA055 (Schedule-I palette)
            if ((choice & 1) == 0) return GetTex(ref _lawnA, HexColor(0x5E8C4A), 0.02f, 0.10f, TownSurface.Grass, 2.6f, owned);
            return GetTex(ref _lawnB, HexColor(0x6FA055), 0.02f, 0.10f, TownSurface.Grass, 3.0f, owned);
        }

        // Leaf tones: 0 green, 1 lime, 2 autumn gold.
        private static Material LeafMat(int choice, List<Material> owned)
        {
            int c = choice % 3;
            if (c == 0) return Get(ref _leafA, HexColor(0x3A7A3C), 0.02f, 0.16f, owned);
            if (c == 1) return Get(ref _leafB, HexColor(0x6E9A3E), 0.02f, 0.16f, owned);
            return Get(ref _leafC, HexColor(0xC0902E), 0.02f, 0.16f, owned);
        }

        private static Material MailMat(int choice, List<Material> owned)
        {
            int c = choice % 3;
            if (c == 0) return Get(ref _mailRed, new Color(0.62f, 0.14f, 0.12f), 0.20f, 0.42f, owned);
            if (c == 1) return Get(ref _mailBlue, new Color(0.20f, 0.32f, 0.48f), 0.20f, 0.42f, owned);
            return Get(ref _mailCream, new Color(0.80f, 0.76f, 0.62f), 0.10f, 0.36f, owned);
        }

        // Garden bloom colours: 0 red, 1 yellow, 2 white, 3 green.
        private static Material BloomMat(int choice, List<Material> owned)
        {
            int c = choice & 3;
            if (c == 0) return Get(ref _bloomRed, new Color(0.78f, 0.22f, 0.20f), 0.02f, 0.25f, owned);
            if (c == 1) return Get(ref _bloomYellow, new Color(0.86f, 0.72f, 0.22f), 0.02f, 0.25f, owned);
            if (c == 2) return Get(ref _bloomWhite, new Color(0.90f, 0.88f, 0.82f), 0.02f, 0.25f, owned);
            return Get(ref _bloomGreen, new Color(0.26f, 0.52f, 0.24f), 0.02f, 0.20f, owned);
        }

        private static Material BinMat(int choice, List<Material> owned)
        {
            if ((choice & 1) == 0) return GetTex(ref _binA, new Color(0.26f, 0.34f, 0.30f), 0.05f, 0.30f, TownSurface.Concrete, 1f, owned);
            return Get(ref _binB, new Color(0.24f, 0.25f, 0.28f), 0.05f, 0.32f, owned);
        }

        // =====================================================================================================
        //  HOUSE PAINT (Schedule-I residential: painted siding walls + shingle roof + white/cream trim + door)
        // =====================================================================================================

        /// <summary>
        /// Re-skins one instantiated house from the seeded exterior palette (deterministic from seed + houseKey).
        /// The imported shared materials are never mutated: each renderer only gets a new sharedMaterials array whose
        /// wall / roof / trim / door slots are cached cloned Lit materials textured through TownTextureLibrary; other
        /// slots (glass, foundation, metal, asphalt) keep the imported material. Returns the palette index used.
        /// </summary>
        private static int PaintHouse(GameObject house, int houseKey, int seed, List<Material> owned)
        {
            int palIdx = Hash(seed, houseKey, 613) % Palettes.Length;
            HousePalette pal = Palettes[palIdx];
            Renderer[] renderers = house.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return palIdx;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                Material[] src = r.sharedMaterials;
                if (src == null || src.Length == 0) continue;
                Material[] dst = null;
                for (int s = 0; s < src.Length; s++)
                {
                    Material original = src[s];
                    Material painted = PaintedSlot(original, pal, owned);
                    if (ReferenceEquals(painted, original)) continue;
                    if (dst == null)
                    {
                        dst = new Material[src.Length];
                        for (int k = 0; k < src.Length; k++) dst[k] = src[k];
                    }
                    dst[s] = painted;
                }
                if (dst != null) r.sharedMaterials = dst;
            }
            return palIdx;
        }

        private static Material PaintedSlot(Material original, HousePalette pal, List<Material> owned)
        {
            Material m;
            switch (ClassifySlot(original))
            {
                case HouseSlot.Wall: m = PaletteMat(TownSurface.Siding, pal.Wall, 0.16f, 0f, SidingTiling, owned); break;
                case HouseSlot.Roof: m = PaletteMat(TownSurface.Shingle, pal.Roof, 0.16f, 0f, ShingleTiling, owned); break;
                case HouseSlot.Trim: m = PaletteMat(TownSurface.Wood, pal.Trim, 0.22f, 0f, TrimTiling, owned); break;
                case HouseSlot.Door: m = PaletteMat(TownSurface.Wood, pal.Door, 0.30f, 0f, DoorTiling, owned); break;
                default: return original;
            }
            return m != null ? m : original;
        }

        // Classifies an imported FBX material slot by name (M_House_* project materials / M_<role> raw slots) with a
        // colour fallback for generically named slots; unknown slots return Other and keep their imported material.
        private static HouseSlot ClassifySlot(Material m)
        {
            if (m == null) return HouseSlot.Other;
            string n = m.name;
            if (!string.IsNullOrEmpty(n))
            {
                n = n.ToLowerInvariant();
                if (n.Contains("roof") || n.Contains("shingle")) return HouseSlot.Roof;
                if (n.Contains("siding") || n.Contains("clapboard") || n.Contains("brick") || n.Contains("stucco") || n.Contains("wall")) return HouseSlot.Wall;
                if (n.Contains("trim") || n.Contains("porch") || n.Contains("cornice") || n.Contains("fascia") || n.Contains("frame")) return HouseSlot.Trim;
                if (n.Contains("door")) return HouseSlot.Door;
                if (n.Contains("glass") || n.Contains("window") || n.Contains("foundation") || n.Contains("metal")
                    || n.Contains("asphalt") || n.Contains("concrete")) return HouseSlot.Other;
            }
            Color c;
            if (!TryBaseColor(m, out c)) return HouseSlot.Other;
            float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            float min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            float range = max - min;
            if (max < 0.42f) return HouseSlot.Roof;                    // dark generic slot = roof
            if (min > 0.62f && range < 0.16f) return HouseSlot.Trim;   // near-white / cream = trim
            if (max > 0.45f && range > 0.08f) return HouseSlot.Wall;   // tinted generic slot = painted siding
            return HouseSlot.Other;
        }

        private static bool TryBaseColor(Material m, out Color c)
        {
            c = Color.white;
            if (m.HasProperty("_BaseColor")) { c = m.GetColor("_BaseColor"); return true; }
            if (m.HasProperty("_Color")) { c = m.GetColor("_Color"); return true; }
            return false;
        }

        // Palette trim material (white/cream painted wood) reused by the porch canopy.
        private static Material HouseTrimMat(int palIdx, List<Material> owned)
        {
            int idx = ((palIdx % Palettes.Length) + Palettes.Length) % Palettes.Length;
            return PaletteMat(TownSurface.Wood, Palettes[idx].Trim, 0.22f, 0f, TrimTiling, owned);
        }

        private static long PaletteKey(TownSurface surface, Color color, float smoothness, float metallic, float tiling)
        {
            Color32 c = color;
            long sm = Mathf.Clamp(Mathf.RoundToInt(smoothness * 100f), 0, 255);
            long me = Mathf.Clamp(Mathf.RoundToInt(metallic * 100f), 0, 255);
            long ti = Mathf.Clamp(Mathf.RoundToInt(tiling * 10f), 0, 255);
            return (((long)((int)surface & 0xF)) << 56) | (((long)c.r) << 48) | (((long)c.g) << 40) | (((long)c.b) << 32)
                | (sm << 24) | (me << 16) | (ti << 8);
        }

        // Cloned Lit material factory for house paint: cached by (surface, colour, smoothness, metallic, tiling);
        // the texture is applied ONLY here through TownTextureLibrary; each created material joins `owned` once.
        private static Material PaletteMat(TownSurface surface, Color color, float smoothness, float metallic, float tiling, List<Material> owned)
        {
            long key = PaletteKey(surface, color, smoothness, metallic, tiling);
            Material cached;
            if (PaletteCache.TryGetValue(key, out cached) && cached != null) return cached;
            Shader sh = LitShader();
            if (sh == null) return null;
            Material m = new Material(sh);
            m.name = "HousePaint_" + surface;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            TownTextureLibrary.Apply(m, surface, tiling);
            PaletteCache[key] = m;
            if (owned != null) owned.Add(m);
            return m;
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
