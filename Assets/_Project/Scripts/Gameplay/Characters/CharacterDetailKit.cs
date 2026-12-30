using System;
using System.Collections.Generic;

namespace Underlord.Gameplay.Characters
{
    /// <summary>
    /// Placement frame for the shared visual-detail builders (CharacterDetails catalogue): every field is a
    /// final-space metre value in the target the details are emitted into. Two frames exist:
    ///   ForKit   — the procedural modular kit (1.98 m skeleton scaled by HeightScale; widths from BuildProfile).
    ///              Values reproduce the original detail anchors / extents exactly (high-poly forms keep them).
    ///   ForModel — the imported FBX character models (authored at the 1.80 m reference frame by
    ///              docs/art/characters/blender/build_characters.py, local metres = authored x natural/1.80).
    ///              Built per model key in CharacterDetailOverlay.
    /// Head anchors (EarStudY, BeanieBaseY, ...) are absolute in the frame's y space: the kit frame puts them
    /// above the kit neck pivot (1.68 * HeightScale); the overlay head frame is Head-local (pivot at 0).
    /// </summary>
    public struct DetailFrame
    {
        /// <summary>Vertical reference unit: procedural HeightScale (S = height/1.98) or overlay k (natural/1.80).</summary>
        public float Unit;

        // ---- horizontal extents ----
        public float TorsoWidth, TorsoDepth, HipWidth, ChestFront, BackZ, ChestHalfWidth, NeckRadius;
        public float ArmX, ArmRadius, HasFreeHands;
        public float HandY, HandZ, WatchX, WatchY, WatchZ, WatchW, WatchD, PaperBagDx, PaperBagHandleDx;
        public float ChestTopY, CollarY, CollarFront, BowTieY, BowTieZ;
        public float SusFrontY, SusClipY, SusBackY, SusBridgeY;
        public float LanyardCardY, LanyardStrapY, LanyardStrapZ;
        public float ApronPanelZ, ApronBibZ, ApronPocketZ, TieY, TieFront;
        public float NameTagX, NameTagY, PensX, PensY, ShearsX, ShearsY, RagX, RagY, RagZ, TowelX, TowelY;
        public float WaBottomY, WaTopY, WaBandY, WaPanelZ, WaKnotX, WaKnotZ;
        public float BeltY, BeltFront, BeltBack, BeltSideX;
        public float PouchX, PouchY, PouchZ, FlaskX, FlaskY, FlaskZ, TorchX, TorchY, TorchZ, BatonX, BatonY, BatonZ;
        public float BackPouchX, BackPouchY, BackPouchZ;
        public float DutyY, DutyW, DutyD, DutyFront, DutyPouchX1, DutyPouchX2, DutyPouchY1, DutyPouchY2, DutyPouchZ, DutyHasBakedBelt;
        public float MicX, MicY, MicZ, MicCordY, MicCordZ;
        public float PadX, PadY, PadZ;
        public float PocketPenShirtX, PocketPenShirtY, PocketPenShirtZ, PocketPenJacketX, PocketPenJacketY, PocketPenJacketZ;
        public float HoodY, HoodFoldY, HoodBackZ, HoodFoldZ, StringY, StringZ, AgletY;
        public float SatchelStrapY, SatchelStrapLen, SatchelPadX, SatchelPadY, SatchelBagX, SatchelBagY, SatchelBagZ;
        public float ToteStrapX, ToteStrapY, ToteBridgeX, ToteBridgeY, ToteBagX, ToteBagY, ToteBagZ;
        // ---- head anchors ----
        public float EarX, EarStudY, EarDropY;
        public float BeanieBaseY, BeanieRingY, BeanieRingR, BeanieRingH, BeanieKnotY, BeanieRScale, BeanieZScale, BeanieYScale;

        /// <summary>
        /// Procedural kit frame (final kit metres). Reproduces the detail anchors of the modular kit exactly:
        /// vertical anchors = kit reference metres * s, widths from the build profile.
        /// </summary>
        public static DetailFrame ForKit(CharacterRecipe recipe, float s,
            float torsoWidth, float torsoDepth, float hipWidth, float chestFront, float neckRadius,
            float armXProfile, float armRadius, string headPart)
        {
            DetailFrame f = new DetailFrame();
            float tw = torsoWidth, td = torsoDepth, hw = hipWidth, cf = chestFront, nr = neckRadius;
            f.Unit = s;
            f.TorsoWidth = tw; f.TorsoDepth = td; f.HipWidth = hw; f.ChestFront = cf;
            f.BackZ = -cf - 0.008f; f.ChestHalfWidth = tw * 0.5f; f.NeckRadius = nr;
            f.ArmX = armXProfile + 0.035f; f.ArmRadius = armRadius; f.HasFreeHands = 1f;
            f.HandY = 0.825f * s; f.HandZ = 0.075f; f.WatchX = armXProfile + 0.033f; f.WatchY = 0.925f * s; f.WatchZ = 0.059f; f.WatchW = 0.098f; f.WatchD = 0.10f;
            f.PaperBagDx = 0.055f; f.PaperBagHandleDx = 0.028f;
            f.ChestTopY = 1.50f * s; f.CollarY = 1.668f * s; f.CollarFront = cf * 0.66f;
            f.BowTieY = 1.692f * s; f.BowTieZ = cf * 0.66f + 0.032f;
            f.SusFrontY = 1.33f * s; f.SusClipY = 1.482f * s; f.SusBackY = 1.31f * s; f.SusBridgeY = 1.535f * s;
            f.LanyardCardY = 1.43f * s; f.LanyardStrapY = 1.565f * s; f.LanyardStrapZ = cf * 0.87f + 0.008f;
            f.ApronPanelZ = cf + 0.061f; f.ApronBibZ = cf + 0.040f; f.ApronPocketZ = cf + 0.073f;
            f.TieY = 1.17f * s; f.TieFront = td * 0.54f + 0.03f;
            f.NameTagX = 0.085f; f.NameTagY = 1.468f * s; f.PensX = 0.052f; f.PensY = 1.122f * s;
            f.ShearsX = 0.042f; f.ShearsY = 1.152f * s;
            f.RagX = tw * 0.5f + 0.042f; f.RagY = 1.045f * s; f.RagZ = td * 0.12f; f.TowelX = 0.128f; f.TowelY = 1.05f * s;
            f.WaBottomY = 0.50f * s; f.WaTopY = 0.93f * s; f.WaBandY = 0.945f * s; f.WaPanelZ = td * 0.45f + 0.028f;
            f.WaKnotX = tw * 0.5f + 0.036f; f.WaKnotZ = -0.015f;
            f.BeltY = 0.90f * s; f.BeltFront = td * 0.48f + 0.015f; f.BeltBack = -f.BeltFront; f.BeltSideX = hw * 0.5f + 0.015f;
            f.PouchX = hw * 0.5f - 0.055f; f.PouchY = 0.855f * s; f.PouchZ = td * 0.45f + 0.032f;
            f.FlaskX = hw * 0.5f - 0.035f; f.FlaskY = 0.865f * s; f.FlaskZ = -(td * 0.45f + 0.035f);
            f.TorchX = -(hw * 0.5f + 0.038f); f.TorchY = 0.855f * s; f.TorchZ = -0.025f;
            f.BatonX = -(hw * 0.5f + 0.045f); f.BatonY = 0.775f * s; f.BatonZ = 0.02f;
            f.BackPouchX = hw * 0.14f; f.BackPouchY = 0.868f * s; f.BackPouchZ = -(td * 0.5f + 0.04f);
            f.DutyY = 0.897f * s; f.DutyW = hw + 0.05f; f.DutyD = td + 0.055f; f.DutyFront = td * 0.5f + 0.038f;
            f.DutyPouchX1 = -(hw * 0.5f - 0.01f); f.DutyPouchX2 = -(hw * 0.5f - 0.085f);
            f.DutyPouchY1 = 0.86f * s; f.DutyPouchY2 = 0.865f * s; f.DutyPouchZ = td * 0.43f + 0.044f; f.DutyHasBakedBelt = 0f;
            f.MicX = -(tw * 0.5f - 0.075f); f.MicY = 1.50f * s; f.MicZ = cf * 0.95f + 0.016f; f.MicCordY = 1.42f * s; f.MicCordZ = cf * 0.97f + 0.01f;
            f.PadX = tw * 0.5f - 0.09f; f.PadY = 1.48f * s; f.PadZ = cf + 0.016f;
            f.PocketPenShirtX = -0.092f; f.PocketPenShirtY = 1.405f * s; f.PocketPenShirtZ = cf + 0.012f;
            f.PocketPenJacketX = 0.095f; f.PocketPenJacketY = 1.445f * s; f.PocketPenJacketZ = cf + 0.05f;
            f.HoodY = 1.635f * s; f.HoodFoldY = 1.705f * s; f.HoodBackZ = -(td * 0.5f + 0.045f); f.HoodFoldZ = -(td * 0.5f + 0.012f);
            f.StringY = 1.545f * s; f.StringZ = cf + 0.024f; f.AgletY = 1.487f * s;
            f.SatchelStrapY = 1.285f * s; f.SatchelStrapLen = 0.58f * s; f.SatchelPadX = tw * 0.22f; f.SatchelPadY = 1.535f * s;
            f.SatchelBagX = -(hw * 0.5f + 0.065f); f.SatchelBagY = 0.95f * s; f.SatchelBagZ = -(td * 0.4f + 0.03f);
            f.ToteStrapX = -(tw * 0.36f); f.ToteStrapY = 1.36f * s; f.ToteBridgeX = -(tw * 0.5f + 0.005f); f.ToteBridgeY = 1.535f * s;
            f.ToteBagX = -(tw * 0.5f + 0.045f); f.ToteBagY = 1.08f * s; f.ToteBagZ = -0.13f;
            // head (absolute kit y: reference metres * s)
            f.EarX = EarXForPart(headPart) + 0.003f;
            f.EarStudY = 1.806f * s; f.EarDropY = 1.784f * s;
            f.BeanieBaseY = 1.948f * s; f.BeanieRingY = 1.952f * s; f.BeanieRingR = 0.118f; f.BeanieRingH = 0.05f;
            f.BeanieKnotY = 2.018f * s; f.BeanieRScale = 1.1f; f.BeanieZScale = 1.06f; f.BeanieYScale = 1f;
            return f;
        }

        /// <summary>Ear x (final metres) per head part: the ear box centre in AddHead* (0.1045 / 0.096 / 0.1095 / 0.102).</summary>
        public static float EarXForPart(string head)
        {
            switch (head)
            {
                case CharacterPartIds.HeadLong: return 0.096f;
                case CharacterPartIds.HeadSquare: return 0.1095f;
                case CharacterPartIds.HeadSoft: return 0.102f;
                default: return 0.1045f;
            }
        }

        /// <summary>Multiplies every field by a scalar (authored 1.80-frame table -> model-local metres: x natural/1.80).</summary>
        public DetailFrame Scaled(float k)
        {
            DetailFrame f = this;
            f.Unit *= k;
            f.TorsoWidth *= k; f.TorsoDepth *= k; f.HipWidth *= k; f.ChestFront *= k; f.BackZ *= k; f.ChestHalfWidth *= k; f.NeckRadius *= k;
            f.ArmX *= k; f.ArmRadius *= k; f.HandY *= k; f.HandZ *= k; f.WatchX *= k; f.WatchY *= k; f.WatchZ *= k; f.WatchW *= k; f.WatchD *= k;
            f.PaperBagDx *= k; f.PaperBagHandleDx *= k;
            f.ChestTopY *= k; f.CollarY *= k; f.CollarFront *= k; f.BowTieY *= k; f.BowTieZ *= k;
            f.SusFrontY *= k; f.SusClipY *= k; f.SusBackY *= k; f.SusBridgeY *= k;
            f.LanyardCardY *= k; f.LanyardStrapY *= k; f.LanyardStrapZ *= k;
            f.ApronPanelZ *= k; f.ApronBibZ *= k; f.ApronPocketZ *= k; f.TieY *= k; f.TieFront *= k;
            f.NameTagX *= k; f.NameTagY *= k; f.PensX *= k; f.PensY *= k; f.ShearsX *= k; f.ShearsY *= k;
            f.RagX *= k; f.RagY *= k; f.RagZ *= k; f.TowelX *= k; f.TowelY *= k;
            f.WaBottomY *= k; f.WaTopY *= k; f.WaBandY *= k; f.WaPanelZ *= k; f.WaKnotX *= k; f.WaKnotZ *= k;
            f.BeltY *= k; f.BeltFront *= k; f.BeltBack *= k; f.BeltSideX *= k;
            f.PouchX *= k; f.PouchY *= k; f.PouchZ *= k; f.FlaskX *= k; f.FlaskY *= k; f.FlaskZ *= k;
            f.TorchX *= k; f.TorchY *= k; f.TorchZ *= k; f.BatonX *= k; f.BatonY *= k; f.BatonZ *= k;
            f.BackPouchX *= k; f.BackPouchY *= k; f.BackPouchZ *= k;
            f.DutyY *= k; f.DutyW *= k; f.DutyD *= k; f.DutyFront *= k; f.DutyPouchX1 *= k; f.DutyPouchX2 *= k;
            f.DutyPouchY1 *= k; f.DutyPouchY2 *= k; f.DutyPouchZ *= k;
            f.MicX *= k; f.MicY *= k; f.MicZ *= k; f.MicCordY *= k; f.MicCordZ *= k;
            f.PadX *= k; f.PadY *= k; f.PadZ *= k;
            f.PocketPenShirtX *= k; f.PocketPenShirtY *= k; f.PocketPenShirtZ *= k;
            f.PocketPenJacketX *= k; f.PocketPenJacketY *= k; f.PocketPenJacketZ *= k;
            f.HoodY *= k; f.HoodFoldY *= k; f.HoodBackZ *= k; f.HoodFoldZ *= k; f.StringY *= k; f.StringZ *= k; f.AgletY *= k;
            f.SatchelStrapY *= k; f.SatchelStrapLen *= k; f.SatchelPadX *= k; f.SatchelPadY *= k;
            f.SatchelBagX *= k; f.SatchelBagY *= k; f.SatchelBagZ *= k;
            f.ToteStrapX *= k; f.ToteStrapY *= k; f.ToteBridgeX *= k; f.ToteBridgeY *= k;
            f.ToteBagX *= k; f.ToteBagY *= k; f.ToteBagZ *= k;
            f.EarX *= k; f.EarStudY *= k; f.EarDropY *= k;
            f.BeanieBaseY *= k; f.BeanieRingY *= k; f.BeanieRingR *= k; f.BeanieRingH *= k; f.BeanieKnotY *= k;
            return f;
        }
    }

    /// <summary>
    /// Collects the detail primitives (final-space metres, no reference-unit scaling) for either the
    /// procedural kit (appended to the body/head builder's piece list) or the standalone model-path overlay.
    /// Group = Head marks pieces that belong to the head mesh (earrings, beanie: scale with Big Head).
    /// </summary>
    public sealed class DetailWriter
    {
        public readonly List<PartPiece> Parts;
        public MeshGroup Group;
        public int StartCount;

        public DetailWriter(List<PartPiece> parts)
        {
            Parts = parts ?? new List<PartPiece>(32);
            StartCount = Parts.Count;
            Group = MeshGroup.Body;
        }

        /// <summary>Detail box. <paramref name="style"/> selects the bevel: 2 = top + bottom bevel (28 tris, default), 1 = top bevel (20), 3 = plain (12), 0 = full chamfered octagonal box (60), 4 = vertical chamfer only (28).</summary>
        public void Box(KitColor color, float x, float y, float z, float sx, float sy, float sz, float rx = 0f, float ry = 0f, float rz = 0f, int style = 2)
        {
            PartPiece p = new PartPiece();
            p.Kind = PrimitiveKind.Box;
            p.Color = color;
            p.Group = Group;
            p.X = x; p.Y = y; p.Z = z;
            p.SizeX = sx; p.SizeY = sy; p.SizeZ = sz;
            p.RotX = rx; p.RotY = ry; p.RotZ = rz;
            p.TopScaleX = 1f; p.TopScaleZ = 1f;
            p.Style = (byte)style;
            Parts.Add(p);
        }

        public void BoxM(KitColor color, float x, float y, float z, float sx, float sy, float sz, float rx = 0f, float ry = 0f, float rz = 0f, int style = 2)
        {
            Box(color, x, y, z, sx, sy, sz, rx, ry, rz, style);
            Box(color, -x, y, z, sx, sy, sz, rx, -ry, -rz, style);
        }

        /// <summary>Detail tapered prism. <paramref name="style"/>: 1 = octagonal flat-capped (28 tris, default), 3 = plain 12-tri prism.</summary>
        public void Prism(KitColor color, float x, float y, float z, float bottomX, float bottomZ, float topX, float topZ, float h, float rx = 0f, float ry = 0f, float rz = 0f, int style = 1)
        {
            PartPiece p = new PartPiece();
            p.Kind = PrimitiveKind.TaperedPrism;
            p.Color = color;
            p.Group = Group;
            p.X = x; p.Y = y; p.Z = z;
            p.SizeX = bottomX; p.SizeZ = bottomZ; p.SizeY = h;
            p.TopScaleX = topX / bottomX; p.TopScaleZ = topZ / bottomZ;
            p.RotX = rx; p.RotY = ry; p.RotZ = rz;
            p.Style = (byte)style;
            Parts.Add(p);
        }

        public void Ring(KitColor color, float x, float y, float z, float radius, float height, int sides)
        {
            PartPiece p = new PartPiece();
            p.Kind = PrimitiveKind.Ring;
            p.Color = color;
            p.Group = Group;
            p.X = x; p.Y = y; p.Z = z;
            p.SizeX = radius; p.SizeY = height;
            p.Sides = sides;
            p.TopScaleX = 1f; p.TopScaleZ = 1f;
            Parts.Add(p);
        }

        public void LatheScaled(KitColor color, int profile, float x, float y, float z, int sides, float radiusScale, float zScale, float yScale)
        {
            PartPiece p = new PartPiece();
            p.Kind = PrimitiveKind.Lathe;
            p.Color = color;
            p.Group = Group;
            p.X = x; p.Y = y; p.Z = z;
            p.Profile = profile;
            p.Sides = sides;
            p.SizeX = radiusScale; p.SizeY = yScale; p.SizeZ = zScale;
            p.TopScaleX = 1f; p.TopScaleZ = 1f;
            Parts.Add(p);
        }
    }

    /// <summary>
    /// Shared visual-detail builders (docs/art/characters/details.md): one primitive recipe per detail ID in
    /// CharacterDetails, emitted through a DetailWriter against a DetailFrame. Both the procedural kit
    /// (CharacterKit.AppendDetails) and the imported-model overlay (CharacterDetailOverlay) call Emit; only
    /// the frame differs (procedural proportions vs the FBX 1.80 m reference proportions).
    /// High-poly detail pieces: beveled boxes (style 2 top+bottom bevel by default, 1/3 budget-light), octagonal
    /// tapered prisms, 8/12-sided smooth rings and rounded lathe beads/dome caps (each detail stays inside
    /// CharacterDetails.MaxDetailTriangles = 96 tris); palette slots + fixed kit constants only.
    /// </summary>
    public static class CharacterDetailKit
    {
        /// <summary>Emits the primitives of detail <paramref name="id"/> into <paramref name="w"/> (unknown IDs are ignored).</summary>
        public static void Emit(string id, DetailFrame f, CharacterRecipe recipe, DetailWriter w)
        {
            if (string.IsNullOrEmpty(id) || w == null) return;
            MeshGroup restore = w.Group;
            switch (id)
            {
                case CharacterDetails.Earrings: Earrings(f, w); break;
                case CharacterDetails.Beanie: Beanie(f, w); break;
                case CharacterDetails.Bandana: Bandana(f, w); break;
                case CharacterDetails.Scarf: Scarf(f, w); break;
                case CharacterDetails.BowTie: BowTie(f, w); break;
                case CharacterDetails.Lanyard: Lanyard(f, w); break;
                case CharacterDetails.NameTag: NameTag(f, w); break;
                case CharacterDetails.PocketPens: PocketPens(f, w); break;
                case CharacterDetails.PocketPen: PocketPen(f, recipe, w); break;
                case CharacterDetails.ApronShears: ApronShears(f, w); break;
                case CharacterDetails.HipRag: HipRag(f, w); break;
                case CharacterDetails.BarTowel: BarTowel(f, w); break;
                case CharacterDetails.WaistApron: WaistApron(f, w); break;
                case CharacterDetails.Suspenders: Suspenders(f, w); break;
                case CharacterDetails.Hood: Hood(f, w); break;
                case CharacterDetails.Satchel: Satchel(f, w); break;
                case CharacterDetails.ToteBag: ToteBag(f, w); break;
                case CharacterDetails.PaperBag: PaperBag(f, w); break;
                case CharacterDetails.ToolPouch: ToolPouch(f, w); break;
                case CharacterDetails.HipFlask: HipFlask(f, w); break;
                case CharacterDetails.WristWatch: WristWatch(f, w); break;
                case CharacterDetails.GardenGloves: GardenGloves(f, w); break;
                case CharacterDetails.DutyBelt: DutyBelt(f, w); break;
                case CharacterDetails.ShoulderMic: ShoulderMic(f, w); break;
                case CharacterDetails.Flashlight: Flashlight(f, w); break;
                case CharacterDetails.Notepad: Notepad(f, w); break;
                case CharacterDetails.BeltPouches: BeltPouches(f, w); break;
                case CharacterDetails.Baton: Baton(f, w); break;
            }
            w.Group = restore;
        }

        // ---- head group (earrings / beanie: emitted with Group = Head) ----

        private static void Earrings(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit;
            w.Group = MeshGroup.Head;
            // stud: plain block; drop: rounded 6-sided bead lathe tapering to its tips (24 + 2 x 36 = 96 tris)
            w.BoxM(KitColor.Steel, f.EarX, f.EarStudY, -0.004f, 0.014f, 0.02f * u, 0.014f, 0f, 0f, 0f, 3);
            w.LatheScaled(KitColor.Steel, CharacterKit.EarBead, f.EarX, f.EarDropY - 0.013f * u, -0.004f, 6, 1f, 1f, u);
            w.LatheScaled(KitColor.Steel, CharacterKit.EarBead, -f.EarX, f.EarDropY - 0.013f * u, -0.004f, 6, 1f, 1f, u);
        }

        private static void Beanie(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit;
            w.Group = MeshGroup.Head;
            w.LatheScaled(KitColor.TopAccent, CharacterKit.BeanieDome, 0f, f.BeanieBaseY, -0.008f, 8, f.BeanieRScale, f.BeanieZScale, f.BeanieYScale * u);
            w.Ring(KitColor.Apron, 0f, f.BeanieRingY, -0.006f, f.BeanieRingR, f.BeanieRingH * u, 8);
            w.Box(KitColor.Apron, 0f, f.BeanieKnotY, -0.008f, 0.05f, 0.02f * u, 0.05f, 0f, 0f, 0f, 3);
        }

        // ---- neck / torso / waist ----

        private static void Bandana(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit;
            w.Ring(KitColor.TopAccent, 0f, f.CollarY, 0f, f.NeckRadius + 0.042f, 0.036f * u, 12);
            w.Box(KitColor.TopAccent, 0f, f.CollarY - 0.028f * u, f.NeckRadius + 0.046f, 0.055f, 0.034f * u, 0.028f);
            w.Prism(KitColor.TopAccent, 0f, f.CollarY - 0.108f * u, f.ChestFront * 0.9f + 0.012f, 0.035f, 0.02f, 0.16f, 0.02f, 0.15f * u, -14f, 0f, 0f);
        }

        private static void Scarf(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit; float cf = f.ChestFront;
            w.Ring(KitColor.TopAccent, 0f, f.CollarY - 0.006f * u, 0f, f.NeckRadius + 0.046f, 0.07f * u, 12);
            w.Box(KitColor.TopAccent, -0.06f, f.CollarY - 0.213f * u, cf + 0.022f, 0.085f, 0.30f * u, 0.026f, -7f, 0f, 3f);
            w.Box(KitColor.TopAccent, -0.063f, f.CollarY - 0.363f * u, cf + 0.042f, 0.088f, 0.035f * u, 0.03f, 0f, 0f, 0f, 3);
            w.Box(KitColor.TopAccent, 0.065f, f.CollarY - 0.168f * u, cf + 0.02f, 0.08f, 0.21f * u, 0.026f, -7f, 0f, -4f);
        }

        private static void BowTie(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit; float z = f.BowTieZ;
            w.Box(KitColor.TopAccent, 0f, f.BowTieY, z, 0.04f, 0.042f * u, 0.03f);
            w.BoxM(KitColor.TopAccent, 0.055f, f.BowTieY, z - 0.004f, 0.078f, 0.055f * u, 0.026f, 0f, 0f, -10f);
        }

        private static void Lanyard(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit; float cf = f.ChestFront; float y = f.LanyardCardY;
            float zCard = cf + 0.018f;
            w.Box(KitColor.Steel, 0f, y, zCard, 0.08f, 0.10f * u, 0.012f, 0f, 0f, 0f, 1);
            w.Box(KitColor.LabelCream, 0f, y + 0.022f * u, zCard + 0.008f, 0.062f, 0.032f * u, 0.006f, 0f, 0f, 0f, 3);
            w.Box(KitColor.EyeInk, 0f, y - 0.012f * u, zCard + 0.008f, 0.05f, 0.012f * u, 0.006f, 0f, 0f, 0f, 3);
            w.Box(KitColor.Steel, 0f, y + 0.054f * u, zCard + 0.004f, 0.03f, 0.02f * u, 0.016f, 0f, 0f, 0f, 3);
            w.BoxM(KitColor.TopAccent, 0.042f, f.LanyardStrapY, f.LanyardStrapZ, 0.018f, 0.17f * u, 0.01f, 0f, 0f, -24f, 1);
        }

        private static void NameTag(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit;
            w.Box(KitColor.Steel, f.NameTagX, f.NameTagY, f.ApronBibZ + 0.006f, 0.088f, 0.034f * u, 0.012f);
            w.Box(KitColor.LabelCream, f.NameTagX, f.NameTagY, f.ApronBibZ + 0.014f, 0.064f, 0.018f * u, 0.006f, 0f, 0f, 0f, 2);
        }

        private static void PocketPens(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit; float z = f.ApronPocketZ + 0.006f; float x = f.PensX; float y = f.PensY;
            w.Box(KitColor.WoodHandle, x, y, z, 0.015f, 0.085f * u, 0.013f, 0f, 0f, 3f, 1);
            w.Box(KitColor.TopAccent, x + 0.02f, y - 0.004f * u, z, 0.015f, 0.075f * u, 0.013f, 0f, 0f, -2f, 1);
            w.Box(KitColor.Steel, x + 0.038f, y - 0.006f * u, z, 0.013f, 0.07f * u, 0.013f, 0f, 0f, 2f, 1);
        }

        private static void PocketPen(DetailFrame f, CharacterRecipe recipe, DetailWriter w)
        {
            float u = f.Unit;
            bool jacket = recipe != null && recipe.Top == CharacterPartIds.TopDenimJacket;
            float px = jacket ? f.PocketPenJacketX : f.PocketPenShirtX;
            float py = jacket ? f.PocketPenJacketY : f.PocketPenShirtY;
            float pz = jacket ? f.PocketPenJacketZ : f.PocketPenShirtZ;
            w.Box(KitColor.WoodHandle, px, py, pz, 0.013f, 0.075f * u, 0.012f, 0f, 0f, 4f, 2);
            w.Box(KitColor.Steel, px + 0.007f, py + 0.005f * u, pz + 0.007f, 0.008f, 0.035f * u, 0.006f, 0f, 0f, 0f, 1);
        }

        private static void ApronShears(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit; float z = f.ApronPocketZ + 0.006f; float x = f.ShearsX; float y = f.ShearsY;
            w.Box(KitColor.WoodHandle, x, y, z, 0.024f, 0.085f * u, 0.02f, 0f, 0f, 14f);
            w.Box(KitColor.WoodHandle, x + 0.038f, y, z, 0.024f, 0.085f * u, 0.02f, 0f, 0f, -10f);
            w.Box(KitColor.Steel, x + 0.019f, y - 0.044f * u, z + 0.004f, 0.026f, 0.02f * u, 0.014f, 0f, 0f, 4f, 3);
        }

        private static void HipRag(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit; float x = f.RagX; float y = f.RagY; float z = f.RagZ;
            w.Box(KitColor.PlaidCream, x, y, z, 0.024f, 0.23f * u, 0.085f);
            w.Box(KitColor.TopAccent, x + 0.002f, y - 0.093f * u, z, 0.027f, 0.035f * u, 0.088f, 0f, 0f, 0f, 1);
            w.Box(KitColor.PlaidCream, x - 0.004f, y + 0.12f * u, z, 0.052f, 0.034f * u, 0.095f);
        }

        private static void BarTowel(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit; float z = f.ApronPanelZ + 0.015f; float x = f.TowelX; float y = f.TowelY;
            w.Box(KitColor.PlaidCream, x, y, z, 0.088f, 0.24f * u, 0.022f, 0f, 0f, 2f);
            w.Box(KitColor.TopAccent, x - 0.001f, y - 0.095f * u, z + 0.008f, 0.09f, 0.032f * u, 0.01f, 0f, 0f, 0f, 1);
            w.Box(KitColor.PlaidCream, x, f.TieY - 0.002f * u, f.TieFront + 0.028f, 0.094f, 0.046f * u, 0.05f);
        }

        private static void WaistApron(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit; float z = f.WaPanelZ;
            float mid = (f.WaTopY + f.WaBottomY) * 0.5f;
            float h = f.WaTopY - f.WaBottomY;
            w.Prism(KitColor.Apron, 0f, mid, z, f.HipWidth * 0.92f, 0.022f, f.TorsoWidth * 0.92f, 0.022f, h, 0f, 0f, 0f, 3);
            w.Box(KitColor.Apron, 0f, f.WaBandY, 0f, f.TorsoWidth + 0.05f, 0.042f * u, f.TorsoDepth * 1.02f + 0.05f, 0f, 0f, 0f, 1);
            w.Box(KitColor.Apron, 0f, f.WaBottomY + 0.24f * u, z + 0.018f, f.HipWidth * 0.42f, 0.15f * u, 0.014f, 0f, 0f, 0f, 3);
            w.Box(KitColor.CanvasDouble, 0f, f.WaBottomY + 0.312f * u, z + 0.02f, f.HipWidth * 0.44f, 0.024f * u, 0.016f, 0f, 0f, 0f, 3);
            float kx = f.WaKnotX; float kz = f.WaKnotZ;
            w.Box(KitColor.Apron, kx, f.WaBandY - 0.005f * u, kz, 0.048f, 0.055f * u, 0.055f, 0f, 0f, 0f, 3);
            w.Box(KitColor.Apron, kx + 0.014f, f.WaBandY - 0.083f * u, kz, 0.03f, 0.14f * u, 0.042f, 0f, 0f, -8f, 3);
            w.Box(KitColor.Apron, kx + 0.03f, f.WaBandY - 0.075f * u, kz, 0.03f, 0.12f * u, 0.042f, 0f, 0f, 10f, 3);
        }

        private static void Suspenders(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit; float x = f.TorsoWidth * 0.24f;
            w.BoxM(KitColor.TopAccent, x, f.SusFrontY, f.ChestFront + 0.005f, 0.044f, 0.46f * u, 0.014f, 0f, 0f, 0f, 3);
            w.BoxM(KitColor.Steel, x, f.SusClipY, f.ChestFront + 0.016f, 0.048f, 0.03f * u, 0.014f, 0f, 0f, 0f, 3);
            w.BoxM(KitColor.TopAccent, x, f.SusBackY, f.BackZ, 0.044f, 0.44f * u, 0.014f, 0f, 0f, 0f, 3);
            w.BoxM(KitColor.TopAccent, x, f.SusBridgeY, 0f, 0.046f, 0.022f * u, 0.21f, 0f, 0f, 0f, 3);
        }

        private static void Hood(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit;
            w.Box(KitColor.Top, 0f, f.HoodY, f.HoodBackZ, 0.24f, 0.10f * u, 0.095f, -12f, 0f, 0f, 1);
            w.Box(KitColor.Top, 0f, f.HoodFoldY, f.HoodFoldZ, 0.19f, 0.05f * u, 0.07f, 20f, 0f, 0f, 2);
            w.BoxM(KitColor.LabelCream, 0.045f, f.StringY, f.StringZ, 0.013f, 0.11f * u, 0.013f, 0f, 0f, 0f, 3);
            w.BoxM(KitColor.Steel, 0.045f, f.AgletY, f.StringZ, 0.015f, 0.014f * u, 0.015f, 0f, 0f, 0f, 3);
        }

        private static void Satchel(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit;
            w.Box(KitColor.Accessory, 0f, f.SatchelStrapY, f.ChestFront + 0.012f, 0.05f, f.SatchelStrapLen, 0.014f, 0f, 0f, -38f, 3);
            w.Box(KitColor.Accessory, 0f, f.SatchelStrapY, f.BackZ - 0.006f, 0.05f, f.SatchelStrapLen, 0.014f, 0f, 0f, -38f, 3);
            w.Box(KitColor.Accessory, f.SatchelPadX, f.SatchelPadY, 0f, 0.06f, 0.026f * u, 0.22f, 0f, 0f, 0f, 1);
            float bx = f.SatchelBagX; float by = f.SatchelBagY; float bz = f.SatchelBagZ;
            w.Box(KitColor.Apron, bx, by, bz, 0.105f, 0.25f * u, 0.24f);
            w.Box(KitColor.Accessory, bx, by + 0.09f * u, bz, 0.113f, 0.075f * u, 0.25f, 0f, 0f, 0f, 3);
            w.Box(KitColor.Steel, bx - 0.054f, by + 0.04f * u, bz, 0.01f, 0.045f * u, 0.05f, 0f, 0f, 0f, 3);
        }

        private static void ToteBag(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit;
            w.Box(KitColor.Accessory, f.ToteStrapX, f.ToteStrapY, f.ChestFront + 0.006f, 0.03f, 0.36f * u, 0.012f, 0f, 0f, 0f, 1);
            w.Box(KitColor.Accessory, f.ToteStrapX, f.ToteStrapY, f.BackZ, 0.03f, 0.36f * u, 0.012f, 0f, 0f, 0f, 1);
            w.Box(KitColor.Accessory, f.ToteBridgeX, f.ToteBridgeY, 0f, 0.03f, 0.022f * u, 0.22f, 0f, 0f, 0f, 1);
            w.Box(KitColor.Apron, f.ToteBagX, f.ToteBagY, f.ToteBagZ, 0.075f, 0.30f * u, 0.25f, 0f, 0f, 0f, 1);
            w.Box(KitColor.TopAccent, f.ToteBagX, f.ToteBagY + 0.125f * u, f.ToteBagZ, 0.082f, 0.07f * u, 0.256f, 0f, 0f, 0f, 3);
        }

        private static void PaperBag(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit;
            float bx = f.ArmX + f.PaperBagDx; float hx = f.PaperBagHandleDx;
            float hy = f.HandY; float hz = f.HandZ + 0.03f;
            w.Box(KitColor.PlaidCream, bx, hy - 0.22f * u, hz, 0.17f, 0.30f * u, 0.10f);
            w.Box(KitColor.TopAccent, bx, hy - 0.083f * u, hz, 0.176f, 0.03f * u, 0.106f, 0f, 0f, 0f, 1);
            w.Box(KitColor.WoodHandle, bx - hx, hy - 0.025f * u, hz, 0.014f, 0.10f * u, 0.05f, 0f, 0f, 0f, 3);
            w.Box(KitColor.WoodHandle, bx + hx, hy - 0.025f * u, hz, 0.014f, 0.10f * u, 0.05f, 0f, 0f, 0f, 3);
            w.Box(KitColor.BottleAmber, bx + 0.045f, hy - 0.025f * u, hz - 0.005f, 0.045f, 0.13f * u, 0.045f, 0f, 0f, 0f, 3);
            w.Box(KitColor.LabelCream, bx + 0.045f, hy - 0.02f * u, hz - 0.005f, 0.05f, 0.03f * u, 0.05f, 0f, 0f, 0f, 3);
        }

        private static void ToolPouch(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit; float x = f.PouchX; float y = f.PouchY; float z = f.PouchZ;
            w.Box(KitColor.Accessory, x, y, z, 0.085f, 0.135f * u, 0.07f);
            w.Box(KitColor.Accessory, x, y + 0.055f * u, z + 0.004f, 0.09f, 0.035f * u, 0.076f);
            w.Box(KitColor.Steel, x, y + 0.038f * u, z + 0.043f, 0.022f, 0.022f * u, 0.01f);
        }

        private static void HipFlask(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit; float x = f.FlaskX; float y = f.FlaskY; float z = f.FlaskZ;
            w.Box(KitColor.Steel, x, y, z, 0.04f, 0.14f * u, 0.07f, 0f, 0f, 0f, 0);
            w.Box(KitColor.Accessory, x, y + 0.078f * u, z, 0.034f, 0.03f * u, 0.045f);
        }

        private static void WristWatch(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit; float x = f.WatchX; float y = f.WatchY; float z = f.WatchZ;
            w.Box(KitColor.Steel, -x, y, z, f.WatchW, 0.03f * u, f.WatchD);
            w.Box(KitColor.LensGlass, -(x + f.WatchW * 0.5f + 0.001f), y, z, 0.01f, 0.026f * u, 0.036f);
        }

        private static void GardenGloves(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit; float hx = f.ArmX; float hy = f.HandY; float hz = f.HandZ;
            w.BoxM(KitColor.Accessory, hx, hy + 0.008f * u, hz + 0.007f, 0.09f, 0.085f * u, 0.064f, 0f, 0f, 0f, 1);
            w.BoxM(KitColor.Accessory, hx, hy + 0.067f * u, hz - 0.003f, 0.096f, 0.046f * u, 0.074f, 0f, 0f, 0f, 3);
            w.BoxM(KitColor.TopAccent, hx, hy + 0.08f * u, hz - 0.004f, 0.1f, 0.018f * u, 0.078f, 0f, 0f, 0f, 3);
        }

        private static void DutyBelt(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit;
            if (f.DutyHasBakedBelt < 0.5f)
            {
                w.Box(KitColor.Accessory, 0f, f.DutyY, 0f, f.DutyW, 0.064f * u, f.DutyD, 0f, 0f, 0f, 1);
            }
            w.Box(KitColor.Steel, 0f, f.DutyY, f.DutyFront, 0.07f, 0.052f * u, 0.014f, 0f, 0f, 0f, 1);
            float pz = f.DutyPouchZ;
            float px = f.DutyPouchX1;
            w.Box(KitColor.Accessory, px, f.DutyPouchY1, pz, 0.075f, 0.125f * u, 0.055f, 0f, 0f, 0f, 1);
            w.Box(KitColor.Steel, px, f.DutyPouchY1 + 0.032f * u, pz + 0.03f, 0.022f, 0.022f * u, 0.012f, 0f, 0f, 0f, 3);
            float qx = f.DutyPouchX2;
            w.Box(KitColor.Accessory, qx, f.DutyPouchY2, pz - 0.012f, 0.062f, 0.10f * u, 0.05f, 0f, 0f, 0f, 3);
            w.Box(KitColor.Steel, qx, f.DutyPouchY2 + 0.027f * u, pz + 0.015f, 0.02f, 0.02f * u, 0.012f, 0f, 0f, 0f, 3);
        }

        private static void ShoulderMic(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit;
            w.Box(KitColor.Accessory, f.MicX, f.MicY, f.MicZ, 0.046f, 0.075f * u, 0.024f, 0f, 0f, 8f);
            w.Box(KitColor.RadioGrille, f.MicX, f.MicY, f.MicZ + 0.016f, 0.032f, 0.038f * u, 0.008f, 0f, 0f, 8f, 1);
            w.Box(KitColor.Accessory, f.MicX + 0.03f, f.MicCordY, f.MicCordZ, 0.012f, 0.14f * u, 0.012f, 0f, 0f, 14f);
        }

        private static void Flashlight(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit; float x = f.TorchX; float y = f.TorchY; float z = f.TorchZ;
            w.Box(KitColor.Steel, x, y, z, 0.042f, 0.13f * u, 0.042f);
            w.Box(KitColor.Accessory, x, y + 0.07f * u, z, 0.06f, 0.05f * u, 0.06f);
            w.Box(KitColor.LensGlass, x, y + 0.098f * u, z, 0.05f, 0.008f * u, 0.05f, 0f, 0f, 0f, 1);
        }

        private static void Notepad(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit; float x = f.PadX; float y = f.PadY; float z = f.PadZ;
            w.Box(KitColor.LabelCream, x, y, z, 0.062f, 0.09f * u, 0.014f, 0f, 0f, -6f);
            w.Box(KitColor.EyeInk, x + 0.026f, y + 0.035f * u, z + 0.002f, 0.012f, 0.075f * u, 0.012f, 0f, 0f, 5f, 1);
        }

        private static void BeltPouches(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit; float x = f.BackPouchX; float y = f.BackPouchY; float z = f.BackPouchZ;
            w.BoxM(KitColor.Accessory, x, y, z, 0.085f, 0.105f * u, 0.055f, 0f, 0f, 0f, 1);
            w.BoxM(KitColor.Steel, x, y + 0.024f * u, z - 0.03f, 0.02f, 0.02f * u, 0.012f, 0f, 0f, 0f, 3);
        }

        private static void Baton(DetailFrame f, DetailWriter w)
        {
            float u = f.Unit; float x = f.BatonX; float y = f.BatonY; float z = f.BatonZ;
            w.Box(KitColor.WoodHandle, x, y, z, 0.032f, 0.30f * u, 0.032f, 0f, 0f, -7f);
            w.Box(KitColor.Accessory, x + 0.022f, y + 0.15f * u, z, 0.05f, 0.04f * u, 0.05f, 0f, 0f, -7f, 1);
            w.Box(KitColor.Steel, x + 0.004f, y - 0.145f * u, z, 0.036f, 0.03f * u, 0.036f, 0f, 0f, -7f, 1);
        }
    }
}
