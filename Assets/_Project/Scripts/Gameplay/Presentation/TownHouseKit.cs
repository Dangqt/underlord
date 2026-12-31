// TownHouseKit.cs - UNDERLORD: real-house kit for the Ashford rework visual pass (docs/team/ashford-rework-visual-spec.md section 2).
// Round 3 "clean look - simplified colours - high-poly models" (docs/team/town-clean-highpoly-blueprint.md).
//
// Replaces the plain filler cube on House lots with one of the 64 imported single-mesh house models
// (Resources/Buildings/Houses/House_01..64.fbx) and dresses the lot with a clean procedural yard
// (<= MaxYardParts = 28 high-poly mesh parts, all built through the lead-owned TownMeshKit):
//   green lawn slabs (one grass tone), concrete walkway + sidewalk apron, [driveway + ribbed garage door],
//   WHITE picket fence only (one tone; panels + gate posts carry the yard BoxColliders), ONE big leafy tree
//   (hybrid geometry: tapered smooth trunk TaperedCylinder(14, 0.62) + 3 faceted flat-shaded icosphere crown lobes,
//   TownMeshKit.FacetedIcoSphere(1, variant) salted by the house key, two greens),
//   1-2 smooth shrubs (SmoothSphere(14, 10)) beside the walk, mailbox (smooth cylinder post + beveled box),
//   1-2 bins (smooth cylinder body + lid), a steady warm porch light (emissive box, NO Light component) and a
//   house-number plate. No garden rows, flower beds, stepping stones, hedges, stoop canopy, second tree,
//   chain-link fence or bloom spheres.
// Residential paint: every house instance is re-skinned from a deterministic 6-entry muted exterior palette
// (seeded by seed + houseKey): painted clapboard Siding walls (cream / white / sage / pale blue / sand / soft
// grey), pitched Shingle roof (charcoal / dark brown), off-white Wood trim and a muted painted door (navy /
// barn red). The instance's renderer slots are classified wall / roof / trim / door / other from the imported
// material's name (M_House_Siding_*, _Brick_*, _Roof_*, _Trim_*, _Porch*, _Door_*) or colour; other slots
// (glass, foundation, metal, asphalt) keep their imported material. The imported shared FBX materials are NEVER
// mutated - only renderer.sharedMaterials is replaced on the instance, with cloned Lit materials cached by
// (surface, colour, smoothness, metallic, tiling) and registered in `owned` once per creation.
// Yard materials are cached (one per colour + surface) and textured through the lead-owned TownTextureLibrary
// (Concrete / Wood / Grass / Siding / Shingle); every yard mesh goes through Yard.Part, which hard-caps the
// yard at MaxYardParts (28) parts per house (house excluded; every yard mesh incl. tree pieces counts).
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
// LOD (docs/team/ashford-compact-v5-lod-nav.md section B): Build adds ONE LODGroup on the house root `parent`.
//   - always visible (NOT listed in any LOD level): the imported FBX house renderers, lawn slabs, walkway +
//     sidewalk apron, driveway, white picket fence panels and gate posts (collider carriers stay visible);
//   - LOD0 (transition 0.09): yard detail parts - garage door panel + 4 slats, shrubs, mailbox post + box,
//     bins + lids, porch light, house number plate and the FULL tree (smooth trunk 14 + 3 faceted crowns);
//   - LOD1 (transition 0.025, culled below): low tree proxies - low smooth trunk TaperedCylinder(8, 0.62) (same scale /
//     bark material) + ONE low faceted crown FacetedIcoSphere(1, variant) scaled to the big tree's canopy bounds (leafA).
//     The 2 proxies are NOT counted against MaxYardParts (LOD0 budget stays <= 28; <= MaxYardParts + 2 yard meshes);
//     a lot without a tree gets a single-level LODGroup (LOD0 only) and no proxies.
//
// Everything here is world-space computed (works whether `parent` sits at the lot centre or at the origin),
// parented under the given per-building root. Yard parts are deterministic per (seed, houseKey). No Light
// components, no Update loops, no Random; materials are cached statically (rebuilt whenever Unity has destroyed
// them on a scene unload) and registered in `owned`.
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
        /// <summary>Hard cap on LOD0 yard parts (house excluded; every LOD0 yard mesh including full-tree pieces counts; the 2 LOD1 tree proxies are NOT counted).</summary>
        public const int MaxYardParts = 28;
        /// <summary>Max LOD1 low-tree proxy meshes per house (low trunk + one low crown), created only when the full tree was built.</summary>
        public const int MaxTreeProxies = 2;
        /// <summary>LODGroup screen-relative height where the house drops from LOD0 (yard details + full tree) to LOD1 (low tree proxy).</summary>
        public const float LOD0Transition = 0.09f;
        /// <summary>LODGroup screen-relative height below which the LOD1 low tree proxy is culled.</summary>
        public const float LOD1Transition = 0.025f;

        private const string ResourcePrefix = "Buildings/Houses/House_";

        // Only booleans are cached: never Unity object references (they would survive past a scene unload).
        private static readonly Dictionary<int, bool> ModelLookup = new Dictionary<int, bool>(16);

        // Shared material cache (one material per colour + surface for the whole town; fake-null after teardown -> rebuilt).
        private static Shader _litShader;
        private static Shader _glowShader;
        private static Material _pathMat;
        private static Material _fenceWhite;
        private static Material _woodPost;
        private static Material _barkMat;
        private static Material _leafA;
        private static Material _leafB;
        private static Material _mailBox;
        private static Material _porchGlow;
        private static Material _numberPlate;
        private static Material _lawnMat;
        private static Material _garagePanel;
        private static Material _garageSlat;
        private static Material _binMat;
        private static Material _binLid;

        // ---------------------------------------------------------------- house paint palettes (muted residential)
        // 6 exterior palettes: painted clapboard wall + shingle roof + off-white trim + muted painted door.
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
            // Muted set: walls cream / white / sage / pale blue / sand / soft grey; roofs charcoal / dark brown;
            // trim off-white #EDE8DC; doors navy #2E4A6B / barn red #8A3E34.
            HousePalette[] p = new HousePalette[6];
            p[0] = MakePalette(0xE4D8BE, 0x3A3D42, 0xEDE8DC, 0x2E4A6B);  // cream / charcoal roof / navy door
            p[1] = MakePalette(0xEDE7D9, 0x3A3D42, 0xEDE8DC, 0x8A3E34);  // white / charcoal roof / barn red door
            p[2] = MakePalette(0x9DAE94, 0x4E3F33, 0xEDE8DC, 0x8A3E34);  // sage / dark brown roof / barn red door
            p[3] = MakePalette(0x8FA3B0, 0x3A3D42, 0xEDE8DC, 0x2E4A6B);  // pale blue / charcoal roof / navy door
            p[4] = MakePalette(0xD8C49E, 0x4E3F33, 0xEDE8DC, 0x2E4A6B);  // sand / dark brown roof / navy door
            p[5] = MakePalette(0xC9C7C0, 0x4E3F33, 0xEDE8DC, 0x8A3E34);  // soft grey / dark brown roof / barn red door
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

            // Residential paint: re-skin the instance's renderer slots from the seeded exterior palette
            // (shared FBX materials are never mutated; only renderer.sharedMaterials is replaced on the instance).
            PaintHouse(house, key, seed, owned);

            Bounds bounds;
            if (!TryLocalBounds(house, out bounds))
                bounds = new Bounds(new Vector3(0f, 2.5f, 0f), new Vector3(6f, 5f, 6f));

            if (house.GetComponentInChildren<Collider>(true) == null)
            {
                float bw = Mathf.Max(1f, bounds.size.x);
                float bd = Mathf.Max(1f, bounds.size.z);
                float y0 = Mathf.Min(bounds.min.y, 0f);
                float y1 = Mathf.Max(bounds.max.y, 0.5f);
                BoxCollider footprint = house.AddComponent<BoxCollider>();
                footprint.size = new Vector3(bw * 0.85f, y1 - y0, bd * 0.85f);
                footprint.center = new Vector3(bounds.center.x, (y0 + y1) * 0.5f, bounds.center.z);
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
                rot = lotRot,
                lod0 = new List<Renderer>(16)
            };
            List<Renderer> lod1 = new List<Renderer>(2);

            int h = Hash(seed, key, 17);

            // Shared muted yard materials + high-poly meshes (cached by TownMeshKit / static material slots).
            Material concrete = GetTex(ref _pathMat, HexColor(0xBCB6AA), 0.02f, 0.22f, TownSurface.Concrete, 2f, owned);   // warm limestone walkway / apron
            Material woodPostMat = GetTex(ref _woodPost, HexColor(0x5C422E), 0.02f, 0.20f, TownSurface.Wood, 2f, owned);
            Material glowMat = GetGlow(ref _porchGlow, new Color(1f, 0.86f, 0.58f), new Color(2.1f, 1.65f, 0.80f), owned);

            Mesh slabBox = TownMeshKit.BeveledBox(0.02f);
            Mesh box = TownMeshKit.BeveledBox(0.08f);
            // Hybrid-geometry tree crowns: faceted flat-shaded icospheres (subdiv 1, 4 deterministic jitter variants),
            // indexed by the house key so neighbouring yards never share the same crown cut.
            Mesh[] crownIco = new Mesh[4];
            for (int i = 0; i < 4; i++) crownIco[i] = TownMeshKit.FacetedIcoSphere(1, i);
            int crownSalt = key & 3;
            Mesh shrubSphere = TownMeshKit.SmoothSphere(14, 10);
            Mesh trunkMesh = TownMeshKit.TaperedCylinder(14, 0.62f);
            Mesh cyl16 = TownMeshKit.SmoothCylinder(16);
            Mesh cyl12 = TownMeshKit.SmoothCylinder(12);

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
            float apronTop = SidewalkTopY + 0.035f;   // 35 mm proud of the sidewalk top (was 15 mm: z-fight shimmer at distance)
            float walkTop = GroundTopY + 0.065f;

            // ---------------------------------------------------------------- walkway (one clean concrete slab porch -> lot front + sidewalk apron)
            if (frontHalf > 0.6f)
            {
                if (zPorch < yardEnd - 0.05f)
                {
                    float span = yardEnd - zPorch;
                    y.Part("Walk", slabBox, 0f, walkTop - walkThick * 0.5f, zPorch + span * 0.5f,
                        new Vector3(walkHalf * 2f, walkThick, span), concrete, false);
                }
                float apronStart = Mathf.Max(yardEnd, Mathf.Min(zPorch, frontHalf + 0.55f));
                if (apronEnd - apronStart > 0.15f)
                {
                    y.Part("Walk_Apron", slabBox, 0f, apronTop - 0.07f, (apronStart + apronEnd) * 0.5f,
                        new Vector3(apronHalf * 2f, 0.14f, apronEnd - apronStart), concrete, false);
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
                float xInner = gateHalf + 0.52f;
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
                    y.Part("Driveway", slabBox, (dx0 + dx1) * 0.5f, GroundTopY + 0.02f, (dz0 + dz1) * 0.5f,
                        new Vector3(dx1 - dx0, 0.08f, dz1 - dz0), concrete, false);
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
                    Material slatMat = Get(ref _garageSlat, new Color(0.42f, 0.43f, 0.46f), 0.45f, 0.42f, owned);
                    float doorZ = bz1 + 0.035f;
                    y.Detail("GarageDoor", slabBox, doorCx, doorBottom + doorH * 0.5f, doorZ, new Vector3(doorW, doorH, 0.07f), panelMat);
                    const float slatH = 0.30f;
                    const float margin = 0.16f;
                    float gap = (doorH - 2f * margin - 4f * slatH) / 3f;
                    for (int i = 0; i < 4; i++)
                    {
                        float sy = doorBottom + margin + slatH * 0.5f + i * (slatH + gap);
                        y.Detail("GarageSlat" + (i + 1), slabBox, doorCx, sy, doorZ + 0.045f, new Vector3(doorW - 0.12f, slatH, 0.05f), slatMat);
                    }
                }
            }

            // ---------------------------------------------------------------- fence plan (WHITE picket only, one tone; front + sides)
            Material fenceMat = GetTex(ref _fenceWhite, HexColor(0xEDE8DC), 0.02f, 0.26f, TownSurface.Wood, 2f, owned);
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
            bool anyFront = fFrontL || fFrontR;
            bool postL = anyFront
                && NoOverlap(-gateHalf - 0.1f, -gateHalf + 0.1f, fenceFront - 0.1f, fenceFront + 0.1f, hx0, hx1, hz0, hz1)
                && !(hasDrive && Overlap(dx0, dx1, dz0, dz1, -gateHalf - 0.1f, -gateHalf + 0.1f, fenceFront - 0.1f, fenceFront + 0.1f));
            bool postR = anyFront
                && NoOverlap(gateHalf - 0.1f, gateHalf + 0.1f, fenceFront - 0.1f, fenceFront + 0.1f, hx0, hx1, hz0, hz1)
                && !(hasDrive && Overlap(dx0, dx1, dz0, dz1, gateHalf - 0.1f, gateHalf + 0.1f, fenceFront - 0.1f, fenceFront + 0.1f));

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
                // a driveway (and its garage door) already spends parts: one bin then, up to two otherwise
                binCount = hasDrive ? 1 : (((h >> 13) & 3) == 0 ? 2 : 1);
                if (binCount == 2 && binZ + 0.60f + 0.35f > frontHalf - 0.4f) binCount = 1;
            }

            // ---------------------------------------------------------------- tree plan (ONE big shade tree)
            int pick1 = -1;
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
                    const float r = 0.55f;
                    if (Mathf.Abs(px) > sideHalf - 0.5f || Mathf.Abs(pz) > frontHalf - 0.5f) continue;
                    if (!NoOverlap(px - r, px + r, pz - r, pz + r, hx0, hx1, hz0, hz1)) continue; // trunk clear of the walls; canopy may overhang
                    if (pz > bz1 - 0.5f && Mathf.Abs(px) < gateHalf + 1.05f) continue;             // keep the walkway clear
                    if (hasDrive && Overlap(dx0, dx1, dz0, dz1, px - r - 0.35f, px + r + 0.35f, pz - r - 0.35f, pz + r + 0.35f)) continue;
                    if (binCount > 0 && Overlap(binX - 0.45f, binX + 0.45f, binZ - 0.45f, binZ + 1.05f, px - r, px + r, pz - r, pz + r)) continue;
                    pick1 = idx;
                    break;
                }
            }

            // ---------------------------------------------------------------- porch shrubs (1-2 smooth shrubs beside the walk at the front wall)
            float shrubX = walkHalf + 0.30f;
            float shrubZ = bz1 + 0.30f;
            bool shrubL = false, shrubR = false;
            if (frontHalf - bz1 >= 0.85f && sideHalf >= shrubX + 0.30f)
            {
                shrubL = lawnL
                    && !(hasDrive && Overlap(dx0, dx1, dz0, dz1, -shrubX - 0.26f, -shrubX + 0.26f, shrubZ - 0.26f, shrubZ + 0.26f));
                shrubR = lawnR
                    && !(hasDrive && Overlap(dx0, dx1, dz0, dz1, shrubX - 0.26f, shrubX + 0.26f, shrubZ - 0.26f, shrubZ + 0.26f));
            }

            // =================================================================================================
            //  BUILD (priority order; Yard.Part refuses anything past MaxYardParts)
            // =================================================================================================

            // ---------------------------------------------------------------- lawn slabs (one grass tone #6E8A4B, top 0.03)
            if (lawnL || lawnR)
            {
                Material lawnMat = GetTex(ref _lawnMat, HexColor(0x6E8A4B), 0.02f, 0.10f, TownSurface.Grass, 2.6f, owned);   // Heartland olive, brighter than the old #5E8C4A
                float lc = (lz0 + lz1) * 0.5f;
                if (lawnL)
                {
                    y.Part("Lawn_L", slabBox, (laL0 + laL1) * 0.5f, 0.005f, lc,
                        new Vector3(laL1 - laL0, 0.05f, lz1 - lz0), lawnMat, false);
                }
                if (lawnR)
                {
                    y.Part("Lawn_R", slabBox, (laR0 + laR1) * 0.5f, 0.005f, lc,
                        new Vector3(laR1 - laR0, 0.05f, lz1 - lz0), lawnMat, false);
                }
            }

            // ---------------------------------------------------------------- white picket fence segments + gate posts (colliders: panels + posts)
            if (fFrontL) FenceSeg(y, box, "Fence_FrontL", -fenceSide, -gateHalf, fenceFront, fenceFront, fenceMat);
            if (fFrontR) FenceSeg(y, box, "Fence_FrontR", gateHalf, fenceSide, fenceFront, fenceFront, fenceMat);
            if (fSideL) FenceSeg(y, box, "Fence_SideL", -fenceSide, -fenceSide, fenceBack, fenceFront, fenceMat);
            if (fSideR) FenceSeg(y, box, "Fence_SideR", fenceSide, fenceSide, fenceBack, fenceFront, fenceMat);
            if (anyFront)
            {
                if (postL) y.Part("Fence_PostL", box, -gateHalf, GroundTopY + 0.52f, fenceFront, new Vector3(0.11f, 1.04f, 0.11f), fenceMat, true);
                if (postR) y.Part("Fence_PostR", box, gateHalf, GroundTopY + 0.52f, fenceFront, new Vector3(0.11f, 1.04f, 0.11f), fenceMat, true);
            }

            // ---------------------------------------------------------------- ONE big leafy tree (hybrid: smooth tapered trunk + 3 faceted crown lobes)
            if (pick1 >= 0 && y.HasRoom(4))
            {
                Material bark = Get(ref _barkMat, HexColor(0x524438), 0.02f, 0.18f, owned);
                Material leafA = Get(ref _leafA, HexColor(0x5E7A48), 0.02f, 0.16f, owned);
                Material leafB = Get(ref _leafB, HexColor(0x738F54), 0.02f, 0.16f, owned);
                float trunkH = 2.75f + ((h >> 9) % 4) * 0.16f;
                float thick = 0.28f + ((h >> 12) % 3) * 0.03f;
                float canopy = 2.62f + ((h >> 14) & 3) * 0.14f;
                float bias = ((h >> 16) & 1) == 0 ? 1f : -1f;
                float treeX = candX[pick1], treeZ = candZ[pick1];
                if (BuildTree(y, "Tree_1", treeX, treeZ, trunkH, thick, canopy, bias, trunkMesh, crownIco, crownSalt, bark, leafA, leafB))
                {
                    // LOD1 low tree proxies (not counted against MaxYardParts): low trunk + ONE low crown sized to the
                    // combined bounds of the three full-detail lobes (x ~ +-0.62c, y -0.23c..+0.77c about trunk top, z ~ +-0.50c).
                    Mesh lowTrunk = TownMeshKit.TaperedCylinder(8, 0.62f);          // stays smooth
                    Mesh lowCrown = CrownMesh(crownIco, crownSalt + 3);           // stays faceted (FacetedIcoSphere(1, v))
                    y.Proxy("Tree_1_LOD1_Trunk", lowTrunk, treeX, GroundTopY + trunkH * 0.5f, treeZ,
                        new Vector3(thick, trunkH, thick), bark, lod1);
                    y.Proxy("Tree_1_LOD1_Crown", lowCrown, treeX, GroundTopY + trunkH + canopy * 0.27f, treeZ,
                        new Vector3(canopy * 1.18f, canopy * 0.98f, canopy * 1.06f), leafA, lod1);
                }
            }

            // ---------------------------------------------------------------- porch shrubs (smooth spheres, no colliders)
            if (shrubL || shrubR)
            {
                Material shrubMat = Get(ref _leafB, HexColor(0x738F54), 0.02f, 0.16f, owned);
                if (shrubMat != null)
                {
                    if (shrubL && y.HasRoom(1))
                        y.Detail("Shrub_L", shrubSphere, -shrubX, GroundTopY + 0.25f, shrubZ, new Vector3(0.58f, 0.52f, 0.58f), shrubMat);
                    if (shrubR && y.HasRoom(1))
                        y.Detail("Shrub_R", shrubSphere, shrubX, GroundTopY + 0.25f, shrubZ, new Vector3(0.58f, 0.52f, 0.58f), shrubMat);
                }
            }

            // ---------------------------------------------------------------- mailbox at the curb (smooth cylinder post + beveled box)
            {
                float mailX = ((h & 1) == 0 ? 1f : -1f) * (gateHalf + 0.5f);
                float maxMailX = Mathf.Max(0.2f, sideHalf - 0.05f);
                if (Mathf.Abs(mailX) > maxMailX) mailX = Mathf.Sign(mailX) * maxMailX;
                float mailZ = frontHalf + 1.15f;
                y.Detail("Mail_Post", cyl12, mailX, GroundTopY + 0.525f, mailZ, new Vector3(0.10f, 1.05f, 0.10f), woodPostMat);
                Material mailMat = Get(ref _mailBox, HexColor(0x8A3E34), 0.15f, 0.38f, owned);
                y.Detail("Mail_Box", box, mailX, GroundTopY + 1.12f, mailZ, new Vector3(0.26f, 0.24f, 0.44f), mailMat);
            }

            // ---------------------------------------------------------------- trash bins beside the house (smooth cylinder body + lid, no colliders)
            if (binCount > 0)
            {
                Material binMat = Get(ref _binMat, HexColor(0x3E4A46), 0.05f, 0.30f, owned);
                Material lidMat = Get(ref _binLid, HexColor(0x24282A), 0.10f, 0.30f, owned);
                for (int i = 0; i < binCount; i++)
                {
                    if (!y.HasRoom(2)) break;
                    float bz = binZ + i * 0.60f;
                    y.Detail("Bin_" + (i + 1), cyl16, binX, 0.41f, bz, new Vector3(0.46f, 0.82f, 0.46f), binMat);
                    y.Detail("BinLid_" + (i + 1), cyl16, binX, 0.875f, bz, new Vector3(0.52f, 0.07f, 0.52f), lidMat);
                }
            }

            // ---------------------------------------------------------------- porch light (steady warm emissive box, no Light) + house number plate
            if (glowMat != null && frontHalf > 0.8f && sideHalf > 0.8f)
            {
                float plx = ((h >> 7) & 1) == 0 ? 1f : -1f;
                plx *= Mathf.Min(0.95f, sideHalf * 0.4f);
                y.Detail("PorchLight", box, plx, HouseY + 2.05f, bz1 + 0.05f, new Vector3(0.16f, 0.24f, 0.14f), glowMat);
            }
            if (bx1 - bx0 >= 1.0f && frontHalf > 0.8f)
            {
                Material numberMat = Get(ref _numberPlate, HexColor(0xEDE8DC), 0.02f, 0.30f, owned);
                if (numberMat != null)
                {
                    float nx = ((h >> 12) & 1) == 0 ? -(walkHalf + 0.22f) : (walkHalf + 0.22f);
                    nx = Mathf.Clamp(nx, bx0 + 0.22f, bx1 - 0.22f);
                    y.Detail("HouseNumber", box, nx, HouseY + 1.52f, bz1 + 0.04f, new Vector3(0.36f, 0.22f, 0.05f), numberMat);
                }
            }

            // ---------------------------------------------------------------- house LODGroup on the house root (parent)
            // One LODGroup per house lot: LOD0 = yard details + full tree (transition 0.09), LOD1 = low tree proxies
            // (transition 0.025, then cull). FBX house, lawn, walkway/apron, driveway and fence panels/posts are not
            // listed in any level -> always visible. Renderers appear in exactly one level; proxies stay activeSelf.
            Renderer[] lod0Renderers = y.lod0 != null ? y.lod0.ToArray() : new Renderer[0];
            Renderer[] lod1Renderers = lod1.ToArray();
            // Shadow budget: yard details (garage slats, shrubs, mailbox, bins, porch light, number) and the LOD1
            // low-tree proxies do not cast sun shadows; the full-detail tree (Tree_1_Trunk / Tree_1_Crown*) and the
            // always-visible house / fences keep casting.
            for (int i = 0; i < lod0Renderers.Length; i++)
            {
                Renderer r = lod0Renderers[i];
                if (r == null) continue;
                string rn = r.gameObject.name;
                if (rn.StartsWith("Tree_1_Trunk", System.StringComparison.Ordinal) || rn.StartsWith("Tree_1_Crown", System.StringComparison.Ordinal)) continue;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            for (int i = 0; i < lod1Renderers.Length; i++)
            {
                if (lod1Renderers[i] != null) lod1Renderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (lod0Renderers.Length > 0 || lod1Renderers.Length > 0)
            {
                LOD[] lods;
                if (lod1Renderers.Length > 0)
                {
                    lods = new LOD[2];
                    lods[0] = new LOD(LOD0Transition, lod0Renderers);
                    lods[1] = new LOD(LOD1Transition, lod1Renderers);
                }
                else
                {
                    lods = new LOD[1];
                    lods[0] = new LOD(LOD0Transition, lod0Renderers);
                }
                LODGroup lg = parent.GetComponent<LODGroup>();
                if (lg == null) lg = parent.gameObject.AddComponent<LODGroup>();
                lg.SetLODs(lods);
                lg.RecalculateBounds();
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
            public List<Renderer> lod0; // LOD0 detail renderers (hidden by the house LODGroup below LOD0Transition)

            public Vector3 World(float lx, float y, float lz)
            {
                return new Vector3(cx + rx * lx + fx * lz, y, cz + rz * lx + fz * lz);
            }

            public bool HasRoom(int n)
            {
                return parts + n <= MaxYardParts;
            }

            /// <summary>One high-poly yard mesh via TownMeshKit.MeshObject; optional BoxCollider (fence panels / posts only).</summary>
            public GameObject Part(string name, Mesh mesh, float lx, float y, float lz, Vector3 scale, Material mat, bool collider)
            {
                if (mesh == null || parts >= MaxYardParts) return null;
                GameObject go = TownMeshKit.MeshObject(name, mesh, mat, root);
                if (go == null) return null;
                parts++;
                Transform t = go.transform;
                t.SetPositionAndRotation(World(lx, y, lz), rot);
                t.localScale = scale;
                if (collider) go.AddComponent<BoxCollider>();
                return go;
            }

            /// <summary>One LOD0 yard detail part (same cap as Part) whose renderer is registered for the house LODGroup.</summary>
            public GameObject Detail(string name, Mesh mesh, float lx, float y, float lz, Vector3 scale, Material mat)
            {
                GameObject go = Part(name, mesh, lx, y, lz, scale, mat, false);
                if (go != null && lod0 != null)
                {
                    Renderer r = go.GetComponent<Renderer>();
                    if (r != null) lod0.Add(r);
                }
                return go;
            }

            /// <summary>One LOD1 tree proxy mesh (TownMeshKit.MeshObject, no collider): NOT counted against MaxYardParts.</summary>
            public GameObject Proxy(string name, Mesh mesh, float lx, float y, float lz, Vector3 scale, Material mat, List<Renderer> level)
            {
                if (mesh == null || mat == null) return null;
                GameObject go = TownMeshKit.MeshObject(name, mesh, mat, root);
                if (go == null) return null;
                Transform t = go.transform;
                t.SetPositionAndRotation(World(lx, y, lz), rot);
                t.localScale = scale;
                Renderer r = go.GetComponent<Renderer>();
                if (r != null && level != null) level.Add(r);
                return go;
            }
        }

        private static void FenceSeg(Yard y, Mesh box, string name, float x0, float x1, float z0, float z1, Material mat)
        {
            float lenX = Mathf.Abs(x1 - x0);
            float lenZ = Mathf.Abs(z1 - z0);
            const float h = 0.86f;
            const float thickness = 0.09f;
            const float top = 0.94f;
            Vector3 size = lenX > lenZ ? new Vector3(lenX, h, thickness) : new Vector3(thickness, h, lenZ);
            y.Part(name, box, (x0 + x1) * 0.5f, top - h * 0.5f, (z0 + z1) * 0.5f, size, mat, true);
        }

        // Hybrid-geometry tree: smooth TaperedCylinder trunk + 3 faceted FacetedIcoSphere(1, variant) crown lobes (two
        // muted greens) - all LOD0 details. Lobe positions / scales are unchanged from the old SmoothSphere(18, 12)
        // lobes; variants are salted by the house key (crownSalt + lobe index, folded into 0..3).
        // Returns true when at least one full-detail tree part was placed (so the LOD1 proxies are only built then).
        private static bool BuildTree(Yard y, string name, float lx, float lz, float trunkHeight, float trunkWidth, float canopySize,
            float sideBias, Mesh trunkMesh, Mesh[] crownIco, int crownSalt, Material bark, Material leafA, Material leafB)
        {
            bool built = false;
            if (trunkMesh != null)
                built |= y.Detail(name + "_Trunk", trunkMesh, lx, GroundTopY + trunkHeight * 0.5f, lz, new Vector3(trunkWidth, trunkHeight, trunkWidth), bark) != null;
            if (crownIco == null) return built;
            built |= y.Detail(name + "_CrownA", CrownMesh(crownIco, crownSalt), lx, GroundTopY + trunkHeight + canopySize * 0.20f, lz,
                new Vector3(canopySize, canopySize * 0.86f, canopySize), leafA) != null;
            built |= y.Detail(name + "_CrownB", CrownMesh(crownIco, crownSalt + 1), lx + sideBias * canopySize * 0.26f, GroundTopY + trunkHeight + canopySize * 0.46f, lz + canopySize * 0.10f,
                new Vector3(canopySize * 0.70f, canopySize * 0.62f, canopySize * 0.70f), leafB) != null;
            built |= y.Detail(name + "_CrownC", CrownMesh(crownIco, crownSalt + 2), lx - sideBias * canopySize * 0.30f, GroundTopY + trunkHeight + canopySize * 0.14f, lz - canopySize * 0.12f,
                new Vector3(canopySize * 0.64f, canopySize * 0.56f, canopySize * 0.64f), leafB) != null;
            return built;
        }

        // Faceted crown mesh for a salt value, folded into 0..crownIco.Length-1 (null when the array is empty / mesh missing).
        private static Mesh CrownMesh(Mesh[] crownIco, int salt)
        {
            if (crownIco == null || crownIco.Length == 0) return null;
            int i = ((salt % crownIco.Length) + crownIco.Length) % crownIco.Length;
            return crownIco[i];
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

        // =====================================================================================================
        //  HOUSE PAINT (muted residential: painted siding walls + shingle roof + off-white trim + muted door)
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
