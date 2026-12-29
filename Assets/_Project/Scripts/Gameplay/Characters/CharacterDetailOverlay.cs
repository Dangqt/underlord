using System;
using System.Collections.Generic;

namespace Underlord.Gameplay.Characters
{
    /// <summary>Meshes of the imported-model detail overlay (null when the corresponding list is empty).</summary>
    public struct DetailOverlayMeshes
    {
        /// <summary>Body-level details in model-local metres (child "DetailOverlay" of the FBX root); null when none.</summary>
        public MeshData Body;
        /// <summary>Head-level details in Head-local metres (child "DetailOverlayHead" of the FBX "Head" child); null when none.</summary>
        public MeshData Head;
        /// <summary>True when at least one detail piece was emitted.</summary>
        public bool HasAny { get { return Body.TriangleCount > 0 || Head.TriangleCount > 0; } }
        /// <summary>Total overlay triangles (body + head).</summary>
        public int TriangleCount { get { return Body.TriangleCount + Head.TriangleCount; } }
    }

    /// <summary>
    /// Visual-detail overlay for the imported Blender character models (ProceduralCharacter model path).
    /// The static FBX read-only models (Darlene, Randy, Shopkeeper, Cop, CustomerA, CustomerB, Player, Botanist;
    /// docs/art/characters/blender/build_characters.py) are authored in a shared 1.80 m reference frame and
    /// exported at scale naturalHeight/1.80. When a recipe carries Details (CharacterRecipe.Details), the
    /// same detail builders as the procedural kit (CharacterDetailKit.Emit) are evaluated against a per-key
    /// DetailFrame calibrated from build_characters.py (torso/hip widths, chest front, belts, apron ties,
    /// collar, hands, lens/ear anchors) and emitted as two separate meshes:
    ///   Body — model-local metres (authored x natural/1.80): child "DetailOverlay" of the FBX root instance
    ///          (localPosition zero, identity rotation, scale one; inherits the "Model" wrapper's uniform
    ///          recipe.Height / naturalHeight scale exactly like the FBX).
    ///   Head — Head-local metres relative to the neck pivot: child "DetailOverlayHead" of the FBX "Head"
    ///          child (localPosition zero), so it scales with CustomerEffects Big Head and rides any head motion.
    /// Details are filtered twice: CharacterDetails.IsKnown (unknown IDs skipped) + IsApplicable (recipe slots)
    /// + the model-path guards below (pieces already modelled on that FBX — e.g. gloves/bandana on Botanist,
    /// back pouches on Cop, tool pouches on Shopkeeper, a beanie over a baked cap/hat — are skipped, and hand
    /// items are skipped on Darlene's crate pose / Randy's crossed arms). Never throws; empty Details -> no
    /// overlay. Deterministic (depends only on recipe + model key). Engine-free (mesh data only).
    /// </summary>
    public static class CharacterDetailOverlay
    {
        public const string BodyObjectName = "DetailOverlay";
        public const string HeadObjectName = "DetailOverlayHead";
        /// <summary>Reference height of the FBX authored frame (build_characters.py: authored metres x height/1.80).</summary>
        public const float ModelReferenceHeight = 1.80f;
        /// <summary>Neck pivot of the FBX authored frame (build_characters.py NECK_PIVOT).</summary>
        public const float ModelNeckPivot = 1.50f;

        // ---- per-key authored (1.80 frame) detail frames -------------------------------------------------

        /// <summary>Authored (1.80 m reference frame) anchor table for one FBX model key.</summary>
        private sealed class Authored
        {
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
            // head (dy = offset above the neck pivot, authored metres)
            public float EarX, EarStudDy, EarDropDy;
            public float BeanieBaseDy, BeanieRingDy, BeanieRingR, BeanieRingH, BeanieKnotDy, BeanieRScale, BeanieZScale, BeanieYScale;
        }

        /// <summary>Common arm-down hand/belt defaults (overridden per key).</summary>
        private static Authored BaseDown(float armX, float handY, float handZ)
        {
            Authored a = new Authored();
            a.ArmX = armX; a.ArmRadius = 0.04f; a.HasFreeHands = 1f;
            a.HandY = handY; a.HandZ = handZ; a.PaperBagDx = 0.032f; a.PaperBagHandleDx = 0.020f;
            a.WatchX = armX - 0.008f; a.WatchY = handY + 0.086f; a.WatchZ = handZ - 0.014f; a.WatchW = 0.098f; a.WatchD = 0.10f;
            // generic head anchors (overridden where the head differs)
            a.EarX = 0.090f; a.EarStudDy = 0.120f; a.EarDropDy = 0.093f;
            a.BeanieBaseDy = 0.205f; a.BeanieRingDy = 0.212f; a.BeanieRingR = 0.120f; a.BeanieRingH = 0.05f;
            a.BeanieKnotDy = 0.335f; a.BeanieRScale = 1.14f; a.BeanieZScale = 1.05f; a.BeanieYScale = 2.35f;
            return a;
        }

        private static Authored Make(string key)
        {
            switch (key)
            {
                case CharacterModelLibrary.PlayerKey: return PlayerFrame();
                case CharacterModelLibrary.DarleneKey: return DarleneFrame();
                case CharacterModelLibrary.RandyKey: return RandyFrame();
                case CharacterModelLibrary.ShopkeeperKey: return ShopkeeperFrame();
                case CharacterModelLibrary.CopKey: return CopFrame();
                case CharacterModelLibrary.CustomerAKey: return CustomerAFrame();
                case CharacterModelLibrary.CustomerBKey: return CustomerBFrame();
                case CharacterModelLibrary.BotanistKey: return BotanistFrame();
                default: return CustomerAFrame();
            }
        }

        private static Authored PlayerFrame()
        {
            Authored a = BaseDown(0.202f, 0.844f, 0.048f);
            a.WatchW = 0.124f; a.WatchD = 0.116f; // long suit sleeve at the wrist
            a.TorsoWidth = 0.33f; a.TorsoDepth = 0.21f; a.HipWidth = 0.345f; a.ChestFront = 0.113f; a.BackZ = -0.118f;
            a.ChestHalfWidth = 0.176f; a.NeckRadius = 0.058f;
            a.ChestTopY = 1.45f; a.CollarY = 1.50f; a.CollarFront = 0.100f; a.BowTieY = 1.475f; a.BowTieZ = 0.120f;
            a.SusFrontY = 1.28f; a.SusClipY = 1.432f; a.SusBackY = 1.26f; a.SusBridgeY = 1.485f;
            a.LanyardCardY = 1.30f; a.LanyardStrapY = 1.437f; a.LanyardStrapZ = 0.113f;
            a.ApronPanelZ = 0.132f; a.ApronBibZ = 0.118f; a.ApronPocketZ = 0.132f; a.TieY = 1.0f; a.TieFront = 0.120f;
            a.NameTagX = 0.085f; a.NameTagY = 1.28f; a.PensX = -0.012f; a.PensY = 0.93f; a.ShearsX = 0.042f; a.ShearsY = 1.2f;
            a.RagX = 0.198f; a.RagY = 0.875f; a.RagZ = 0.025f; a.TowelX = 0.128f; a.TowelY = 0.88f;
            a.WaBottomY = 0.62f; a.WaTopY = 0.96f; a.WaBandY = 0.985f; a.WaPanelZ = 0.136f; a.WaKnotX = 0.20f; a.WaKnotZ = -0.015f;
            a.BeltY = 1.00f; a.BeltFront = 0.112f; a.BeltBack = -0.112f; a.BeltSideX = 0.172f;
            a.PouchX = 0.118f; a.PouchY = 0.955f; a.PouchZ = 0.124f; a.FlaskX = 0.135f; a.FlaskY = 0.945f; a.FlaskZ = -0.132f;
            a.TorchX = -0.195f; a.TorchY = 0.955f; a.TorchZ = -0.025f; a.BatonX = -0.205f; a.BatonY = 0.875f; a.BatonZ = -0.02f;
            a.BackPouchX = 0.05f; a.BackPouchY = 0.966f; a.BackPouchZ = -0.142f;
            a.DutyY = 1.0f; a.DutyW = 0.385f; a.DutyD = 0.255f; a.DutyFront = 0.126f; a.DutyPouchX1 = -0.155f; a.DutyPouchX2 = -0.08f;
            a.DutyPouchY1 = 0.96f; a.DutyPouchY2 = 0.965f; a.DutyPouchZ = 0.122f; a.DutyHasBakedBelt = 0f;
            a.MicX = -0.10f; a.MicY = 1.40f; a.MicZ = 0.125f; a.MicCordY = 1.33f; a.MicCordZ = 0.121f;
            a.PadX = 0.14f; a.PadY = 1.45f; a.PadZ = 0.096f;
            a.PocketPenShirtX = -0.09f; a.PocketPenShirtY = 1.36f; a.PocketPenShirtZ = 0.118f;
            a.PocketPenJacketX = 0.08f; a.PocketPenJacketY = 1.37f; a.PocketPenJacketZ = 0.118f;
            a.HoodY = 1.43f; a.HoodFoldY = 1.52f; a.HoodBackZ = -0.15f; a.HoodFoldZ = -0.105f; a.StringY = 1.37f; a.StringZ = 0.146f; a.AgletY = 1.31f;
            a.SatchelStrapY = 1.235f; a.SatchelStrapLen = 0.58f; a.SatchelPadX = 0.15f; a.SatchelPadY = 1.485f;
            a.SatchelBagX = -0.238f; a.SatchelBagY = 0.985f; a.SatchelBagZ = -0.145f;
            a.ToteStrapX = -0.119f; a.ToteStrapY = 1.31f; a.ToteBridgeX = -0.17f; a.ToteBridgeY = 1.485f; a.ToteBagX = -0.21f; a.ToteBagY = 1.05f; a.ToteBagZ = -0.15f;
            a.EarX = 0.086f; a.BeanieBaseDy = 0.20f; a.BeanieRingDy = 0.207f; a.BeanieRingR = 0.112f; a.BeanieRScale = 1.05f;
            a.BeanieKnotDy = 0.338f; a.BeanieYScale = 1.9f;
            return a;
        }

        private static Authored DarleneFrame()
        {
            Authored a = BaseDown(0f, 0f, 0f);
            a.HasFreeHands = 0f; // crate pose baked into the model
            a.TorsoWidth = 0.30f; a.TorsoDepth = 0.19f; a.HipWidth = 0.335f; a.ChestFront = 0.113f; a.BackZ = -0.108f;
            a.ChestHalfWidth = 0.178f; a.NeckRadius = 0.055f;
            a.ChestTopY = 1.44f; a.CollarY = 1.50f; a.CollarFront = 0.098f; a.BowTieY = 1.475f; a.BowTieZ = 0.115f;
            a.SusFrontY = 1.27f; a.SusClipY = 1.42f; a.SusBackY = 1.25f; a.SusBridgeY = 1.48f;
            a.LanyardCardY = 1.30f; a.LanyardStrapY = 1.43f; a.LanyardStrapZ = 0.114f;
            a.ApronPanelZ = 0.132f; a.ApronBibZ = 0.118f; a.ApronPocketZ = 0.132f; a.TieY = 0.955f; a.TieFront = 0.118f;
            a.NameTagX = 0.085f; a.NameTagY = 1.27f; a.PensX = -0.012f; a.PensY = 0.87f; a.ShearsX = 0.042f; a.ShearsY = 1.2f;
            a.RagX = 0.19f; a.RagY = 0.83f; a.RagZ = 0.02f; a.TowelX = 0.128f; a.TowelY = 0.835f;
            a.WaBottomY = 0.585f; a.WaTopY = 0.925f; a.WaBandY = 0.945f; a.WaPanelZ = 0.126f; a.WaKnotX = 0.18f; a.WaKnotZ = -0.015f;
            a.BeltY = 0.955f; a.BeltFront = 0.106f; a.BeltBack = -0.106f; a.BeltSideX = 0.168f;
            a.PouchX = 0.112f; a.PouchY = 0.91f; a.PouchZ = 0.118f; a.FlaskX = 0.132f; a.FlaskY = 0.90f; a.FlaskZ = -0.126f;
            a.TorchX = -0.19f; a.TorchY = 0.91f; a.TorchZ = -0.025f; a.BatonX = -0.20f; a.BatonY = 0.83f; a.BatonZ = -0.02f;
            a.BackPouchX = 0.047f; a.BackPouchY = 0.923f; a.BackPouchZ = -0.135f;
            a.DutyY = 0.955f; a.DutyW = 0.375f; a.DutyD = 0.24f; a.DutyFront = 0.12f; a.DutyPouchX1 = -0.15f; a.DutyPouchX2 = -0.075f;
            a.DutyPouchY1 = 0.915f; a.DutyPouchY2 = 0.92f; a.DutyPouchZ = 0.116f; a.DutyHasBakedBelt = 0f;
            a.MicX = -0.10f; a.MicY = 1.39f; a.MicZ = 0.124f; a.MicCordY = 1.32f; a.MicCordZ = 0.12f;
            a.PadX = 0.135f; a.PadY = 1.44f; a.PadZ = 0.094f;
            a.PocketPenShirtX = -0.09f; a.PocketPenShirtY = 1.36f; a.PocketPenShirtZ = 0.118f;
            a.PocketPenJacketX = 0.08f; a.PocketPenJacketY = 1.37f; a.PocketPenJacketZ = 0.118f;
            a.HoodY = 1.43f; a.HoodFoldY = 1.52f; a.HoodBackZ = -0.14f; a.HoodFoldZ = -0.095f; a.StringY = 1.37f; a.StringZ = 0.146f; a.AgletY = 1.31f;
            a.SatchelStrapY = 1.22f; a.SatchelStrapLen = 0.56f; a.SatchelPadX = 0.15f; a.SatchelPadY = 1.475f;
            a.SatchelBagX = -0.235f; a.SatchelBagY = 0.95f; a.SatchelBagZ = -0.14f;
            a.ToteStrapX = -0.108f; a.ToteStrapY = 1.30f; a.ToteBridgeX = -0.155f; a.ToteBridgeY = 1.475f; a.ToteBagX = -0.195f; a.ToteBagY = 1.02f; a.ToteBagZ = -0.14f;
            a.EarX = 0.084f; a.BeanieBaseDy = 0.20f; a.BeanieRingDy = 0.207f; a.BeanieRingR = 0.112f; a.BeanieRScale = 1.05f;
            a.BeanieKnotDy = 0.33f; a.BeanieYScale = 1.9f;
            return a;
        }

        private static Authored RandyFrame()
        {
            Authored a = BaseDown(0f, 0f, 0f);
            a.HasFreeHands = 0f; // arms crossed
            a.TorsoWidth = 0.46f; a.TorsoDepth = 0.31f; a.HipWidth = 0.42f; a.ChestFront = 0.130f; a.BackZ = -0.175f;
            a.ChestHalfWidth = 0.235f; a.NeckRadius = 0.070f;
            a.ChestTopY = 1.455f; a.CollarY = 1.50f; a.CollarFront = 0.102f; a.BowTieY = 1.480f; a.BowTieZ = 0.124f;
            a.SusFrontY = 1.285f; a.SusClipY = 1.437f; a.SusBackY = 1.265f; a.SusBridgeY = 1.49f;
            a.LanyardCardY = 1.30f; a.LanyardStrapY = 1.437f; a.LanyardStrapZ = 0.142f;
            a.ApronPanelZ = 0.222f; a.ApronBibZ = 0.166f; a.ApronPocketZ = 0.226f; a.TieY = 1.082f; a.TieFront = 0.216f;
            a.NameTagX = 0.085f; a.NameTagY = 1.31f; a.PensX = -0.012f; a.PensY = 0.975f; a.ShearsX = 0.042f; a.ShearsY = 1.20f;
            a.RagX = 0.268f; a.RagY = 0.957f; a.RagZ = 0.03f; a.TowelX = 0.128f; a.TowelY = 0.962f;
            a.WaBottomY = 0.62f; a.WaTopY = 1.0f; a.WaBandY = 1.04f; a.WaPanelZ = 0.20f; a.WaKnotX = 0.265f; a.WaKnotZ = -0.04f;
            a.BeltY = 1.02f; a.BeltFront = 0.178f; a.BeltBack = -0.18f; a.BeltSideX = 0.258f;
            a.PouchX = 0.165f; a.PouchY = 0.96f; a.PouchZ = 0.21f; a.FlaskX = 0.19f; a.FlaskY = 0.96f; a.FlaskZ = -0.20f;
            a.TorchX = -0.27f; a.TorchY = 0.96f; a.TorchZ = -0.03f; a.BatonX = -0.28f; a.BatonY = 0.88f; a.BatonZ = -0.03f;
            a.BackPouchX = 0.06f; a.BackPouchY = 0.98f; a.BackPouchZ = -0.20f;
            a.DutyY = 1.02f; a.DutyW = 0.51f; a.DutyD = 0.37f; a.DutyFront = 0.196f; a.DutyPouchX1 = -0.20f; a.DutyPouchX2 = -0.12f;
            a.DutyPouchY1 = 0.98f; a.DutyPouchY2 = 0.985f; a.DutyPouchZ = 0.196f; a.DutyHasBakedBelt = 0f;
            a.MicX = -0.155f; a.MicY = 1.40f; a.MicZ = 0.142f; a.MicCordY = 1.33f; a.MicCordZ = 0.138f;
            a.PadX = 0.14f; a.PadY = 1.44f; a.PadZ = 0.14f;
            a.PocketPenShirtX = -0.14f; a.PocketPenShirtY = 1.385f; a.PocketPenShirtZ = 0.138f;
            a.PocketPenJacketX = 0.13f; a.PocketPenJacketY = 1.38f; a.PocketPenJacketZ = 0.138f;
            a.HoodY = 1.43f; a.HoodFoldY = 1.53f; a.HoodBackZ = -0.20f; a.HoodFoldZ = -0.14f; a.StringY = 1.37f; a.StringZ = 0.168f; a.AgletY = 1.31f;
            a.SatchelStrapY = 1.22f; a.SatchelStrapLen = 0.52f; a.SatchelPadX = 0.20f; a.SatchelPadY = 1.49f;
            a.SatchelBagX = -0.285f; a.SatchelBagY = 1.0f; a.SatchelBagZ = -0.185f;
            a.ToteStrapX = -0.166f; a.ToteStrapY = 1.30f; a.ToteBridgeX = -0.235f; a.ToteBridgeY = 1.49f; a.ToteBagX = -0.275f; a.ToteBagY = 1.06f; a.ToteBagZ = -0.17f;
            a.EarX = 0.090f; a.EarStudDy = 0.130f; a.EarDropDy = 0.104f;
            a.BeanieBaseDy = 0.215f; a.BeanieRingDy = 0.222f; a.BeanieRingR = 0.120f; a.BeanieRingH = 0.05f;
            a.BeanieKnotDy = 0.395f; a.BeanieRScale = 1.14f; a.BeanieZScale = 1.06f; a.BeanieYScale = 2.75f;
            return a;
        }

        private static Authored ShopkeeperFrame()
        {
            Authored a = BaseDown(0.199f, 0.844f, 0.048f);
            a.TorsoWidth = 0.316f; a.TorsoDepth = 0.20f; a.HipWidth = 0.36f; a.ChestFront = 0.110f; a.BackZ = -0.112f;
            a.ChestHalfWidth = 0.178f; a.NeckRadius = 0.054f;
            a.ChestTopY = 1.445f; a.CollarY = 1.50f; a.CollarFront = 0.096f; a.BowTieY = 1.475f; a.BowTieZ = 0.114f;
            a.SusFrontY = 1.27f; a.SusClipY = 1.425f; a.SusBackY = 1.25f; a.SusBridgeY = 1.485f;
            a.LanyardCardY = 1.30f; a.LanyardStrapY = 1.43f; a.LanyardStrapZ = 0.112f;
            a.ApronPanelZ = 0.200f; a.ApronBibZ = 0.158f; a.ApronPocketZ = 0.210f; a.TieY = 1.080f; a.TieFront = 0.194f;
            a.NameTagX = 0.085f; a.NameTagY = 1.30f; a.PensX = -0.012f; a.PensY = 0.932f; a.ShearsX = 0.042f; a.ShearsY = 1.18f;
            a.RagX = 0.238f; a.RagY = 0.955f; a.RagZ = 0.03f; a.TowelX = 0.128f; a.TowelY = 0.96f;
            a.WaBottomY = 0.62f; a.WaTopY = 1.0f; a.WaBandY = 1.04f; a.WaPanelZ = 0.19f; a.WaKnotX = 0.205f; a.WaKnotZ = -0.04f;
            a.BeltY = 1.015f; a.BeltFront = 0.120f; a.BeltBack = -0.120f; a.BeltSideX = 0.192f;
            a.PouchX = 0.125f; a.PouchY = 0.97f; a.PouchZ = 0.132f; a.FlaskX = 0.145f; a.FlaskY = 0.96f; a.FlaskZ = -0.142f;
            a.TorchX = -0.21f; a.TorchY = 0.96f; a.TorchZ = -0.025f; a.BatonX = -0.22f; a.BatonY = 0.88f; a.BatonZ = -0.02f;
            a.BackPouchX = 0.052f; a.BackPouchY = 0.975f; a.BackPouchZ = -0.152f;
            a.DutyY = 1.015f; a.DutyW = 0.37f; a.DutyD = 0.245f; a.DutyFront = 0.132f; a.DutyPouchX1 = -0.158f; a.DutyPouchX2 = -0.085f;
            a.DutyPouchY1 = 0.975f; a.DutyPouchY2 = 0.98f; a.DutyPouchZ = 0.13f; a.DutyHasBakedBelt = 1f;
            a.MicX = -0.103f; a.MicY = 1.395f; a.MicZ = 0.124f; a.MicCordY = 1.325f; a.MicCordZ = 0.12f;
            a.PadX = 0.142f; a.PadY = 1.445f; a.PadZ = 0.094f;
            a.PocketPenShirtX = -0.09f; a.PocketPenShirtY = 1.355f; a.PocketPenShirtZ = 0.116f;
            a.PocketPenJacketX = 0.08f; a.PocketPenJacketY = 1.36f; a.PocketPenJacketZ = 0.116f;
            a.HoodY = 1.425f; a.HoodFoldY = 1.515f; a.HoodBackZ = -0.145f; a.HoodFoldZ = -0.10f; a.StringY = 1.365f; a.StringZ = 0.142f; a.AgletY = 1.305f;
            a.SatchelStrapY = 1.225f; a.SatchelStrapLen = 0.56f; a.SatchelPadX = 0.148f; a.SatchelPadY = 1.48f;
            a.SatchelBagX = -0.245f; a.SatchelBagY = 0.975f; a.SatchelBagZ = -0.14f;
            a.ToteStrapX = -0.114f; a.ToteStrapY = 1.30f; a.ToteBridgeX = -0.163f; a.ToteBridgeY = 1.48f; a.ToteBagX = -0.203f; a.ToteBagY = 1.04f; a.ToteBagZ = -0.14f;
            a.EarX = 0.088f; a.BeanieBaseDy = 0.195f; a.BeanieRingDy = 0.202f; a.BeanieRingR = 0.109f; a.BeanieRingH = 0.05f;
            a.BeanieKnotDy = 0.315f; a.BeanieRScale = 1.05f; a.BeanieZScale = 1.06f; a.BeanieYScale = 1.85f;
            return a;
        }

        private static Authored CopFrame()
        {
            Authored a = BaseDown(0.204f, 0.844f, 0.048f);
            a.TorsoWidth = 0.33f; a.TorsoDepth = 0.21f; a.HipWidth = 0.37f; a.ChestFront = 0.104f; a.BackZ = -0.108f;
            a.ChestHalfWidth = 0.188f; a.NeckRadius = 0.058f;
            a.ChestTopY = 1.45f; a.CollarY = 1.50f; a.CollarFront = 0.100f; a.BowTieY = 1.475f; a.BowTieZ = 0.118f;
            a.SusFrontY = 1.28f; a.SusClipY = 1.432f; a.SusBackY = 1.26f; a.SusBridgeY = 1.485f;
            a.LanyardCardY = 1.30f; a.LanyardStrapY = 1.437f; a.LanyardStrapZ = 0.110f;
            a.ApronPanelZ = 0.16f; a.ApronBibZ = 0.14f; a.ApronPocketZ = 0.16f; a.TieY = 1.015f; a.TieFront = 0.14f;
            a.NameTagX = 0.085f; a.NameTagY = 1.28f; a.PensX = -0.012f; a.PensY = 0.95f; a.ShearsX = 0.042f; a.ShearsY = 1.2f;
            a.RagX = 0.21f; a.RagY = 0.89f; a.RagZ = 0.02f; a.TowelX = 0.128f; a.TowelY = 0.895f;
            a.WaBottomY = 0.64f; a.WaTopY = 0.97f; a.WaBandY = 1.015f; a.WaPanelZ = 0.13f; a.WaKnotX = 0.20f; a.WaKnotZ = -0.015f;
            a.BeltY = 1.0175f; a.BeltFront = 0.137f; a.BeltBack = -0.137f; a.BeltSideX = 0.202f;
            a.PouchX = 0.132f; a.PouchY = 0.972f; a.PouchZ = 0.148f; a.FlaskX = 0.15f; a.FlaskY = 0.965f; a.FlaskZ = -0.15f;
            a.TorchX = -0.225f; a.TorchY = 0.972f; a.TorchZ = -0.03f; a.BatonX = -0.232f; a.BatonY = 0.892f; a.BatonZ = -0.02f;
            a.BackPouchX = 0.052f; a.BackPouchY = 0.985f; a.BackPouchZ = -0.165f;
            a.DutyY = 1.0175f; a.DutyW = 0.40f; a.DutyD = 0.272f; a.DutyFront = 0.145f;
            a.DutyPouchX1 = -0.162f; a.DutyPouchX2 = -0.088f; a.DutyPouchY1 = 0.978f; a.DutyPouchY2 = 0.983f; a.DutyPouchZ = 0.137f;
            a.DutyHasBakedBelt = 1f;
            a.MicX = -0.113f; a.MicY = 1.425f; a.MicZ = 0.115f; a.MicCordY = 1.35f; a.MicCordZ = 0.111f;
            a.PadX = 0.148f; a.PadY = 1.455f; a.PadZ = 0.088f;
            a.PocketPenShirtX = -0.09f; a.PocketPenShirtY = 1.35f; a.PocketPenShirtZ = 0.112f;
            a.PocketPenJacketX = 0.08f; a.PocketPenJacketY = 1.35f; a.PocketPenJacketZ = 0.112f;
            a.HoodY = 1.43f; a.HoodFoldY = 1.52f; a.HoodBackZ = -0.14f; a.HoodFoldZ = -0.095f; a.StringY = 1.37f; a.StringZ = 0.134f; a.AgletY = 1.31f;
            a.SatchelStrapY = 1.225f; a.SatchelStrapLen = 0.56f; a.SatchelPadX = 0.155f; a.SatchelPadY = 1.48f;
            a.SatchelBagX = -0.25f; a.SatchelBagY = 0.98f; a.SatchelBagZ = -0.14f;
            a.ToteStrapX = -0.119f; a.ToteStrapY = 1.30f; a.ToteBridgeX = -0.17f; a.ToteBridgeY = 1.48f; a.ToteBagX = -0.21f; a.ToteBagY = 1.04f; a.ToteBagZ = -0.14f;
            a.EarX = 0.091f; a.BeanieBaseDy = 0.20f; a.BeanieRingDy = 0.207f; a.BeanieRingR = 0.112f; a.BeanieRScale = 1.06f;
            a.BeanieKnotDy = 0.335f; a.BeanieYScale = 2.0f;
            return a;
        }

        private static Authored CustomerAFrame()
        {
            Authored a = BaseDown(0.202f, 0.844f, 0.048f);
            a.WatchW = 0.124f; a.WatchD = 0.116f; // long denim sleeve at the wrist
            a.TorsoWidth = 0.335f; a.TorsoDepth = 0.225f; a.HipWidth = 0.36f; a.ChestFront = 0.112f; a.BackZ = -0.116f;
            a.ChestHalfWidth = 0.182f; a.NeckRadius = 0.058f;
            a.ChestTopY = 1.45f; a.CollarY = 1.50f; a.CollarFront = 0.100f; a.BowTieY = 1.475f; a.BowTieZ = 0.120f;
            a.SusFrontY = 1.28f; a.SusClipY = 1.432f; a.SusBackY = 1.26f; a.SusBridgeY = 1.485f;
            a.LanyardCardY = 1.30f; a.LanyardStrapY = 1.437f; a.LanyardStrapZ = 0.114f;
            a.ApronPanelZ = 0.14f; a.ApronBibZ = 0.122f; a.ApronPocketZ = 0.14f; a.TieY = 1.0f; a.TieFront = 0.124f;
            a.NameTagX = 0.085f; a.NameTagY = 1.28f; a.PensX = -0.012f; a.PensY = 0.93f; a.ShearsX = 0.042f; a.ShearsY = 1.2f;
            a.RagX = 0.202f; a.RagY = 0.875f; a.RagZ = 0.025f; a.TowelX = 0.128f; a.TowelY = 0.88f;
            a.WaBottomY = 0.62f; a.WaTopY = 0.96f; a.WaBandY = 1.005f; a.WaPanelZ = 0.136f; a.WaKnotX = 0.205f; a.WaKnotZ = -0.015f;
            a.BeltY = 1.00f; a.BeltFront = 0.112f; a.BeltBack = -0.112f; a.BeltSideX = 0.178f;
            a.PouchX = 0.125f; a.PouchY = 0.955f; a.PouchZ = 0.124f; a.FlaskX = 0.14f; a.FlaskY = 0.945f; a.FlaskZ = -0.132f;
            a.TorchX = -0.20f; a.TorchY = 0.955f; a.TorchZ = -0.025f; a.BatonX = -0.21f; a.BatonY = 0.875f; a.BatonZ = -0.02f;
            a.BackPouchX = 0.05f; a.BackPouchY = 0.966f; a.BackPouchZ = -0.142f;
            a.DutyY = 1.0f; a.DutyW = 0.40f; a.DutyD = 0.26f; a.DutyFront = 0.126f; a.DutyPouchX1 = -0.16f; a.DutyPouchX2 = -0.085f;
            a.DutyPouchY1 = 0.96f; a.DutyPouchY2 = 0.965f; a.DutyPouchZ = 0.122f; a.DutyHasBakedBelt = 0f;
            a.MicX = -0.107f; a.MicY = 1.40f; a.MicZ = 0.128f; a.MicCordY = 1.33f; a.MicCordZ = 0.124f;
            a.PadX = 0.145f; a.PadY = 1.45f; a.PadZ = 0.095f;
            a.PocketPenShirtX = -0.09f; a.PocketPenShirtY = 1.36f; a.PocketPenShirtZ = 0.118f;
            a.PocketPenJacketX = 0.074f; a.PocketPenJacketY = 1.375f; a.PocketPenJacketZ = 0.118f;
            a.HoodY = 1.43f; a.HoodFoldY = 1.52f; a.HoodBackZ = -0.15f; a.HoodFoldZ = -0.105f; a.StringY = 1.37f; a.StringZ = 0.146f; a.AgletY = 1.31f;
            a.SatchelStrapY = 1.235f; a.SatchelStrapLen = 0.58f; a.SatchelPadX = 0.15f; a.SatchelPadY = 1.485f;
            a.SatchelBagX = -0.245f; a.SatchelBagY = 0.985f; a.SatchelBagZ = -0.145f;
            a.ToteStrapX = -0.121f; a.ToteStrapY = 1.31f; a.ToteBridgeX = -0.1725f; a.ToteBridgeY = 1.485f; a.ToteBagX = -0.2125f; a.ToteBagY = 1.05f; a.ToteBagZ = -0.15f;
            a.EarX = 0.090f; a.BeanieBaseDy = 0.205f; a.BeanieRingDy = 0.212f; a.BeanieRingR = 0.118f; a.BeanieRScale = 1.10f;
            a.BeanieKnotDy = 0.335f; a.BeanieYScale = 2.35f;
            return a;
        }

        private static Authored CustomerBFrame()
        {
            Authored a = BaseDown(0.190f, 0.844f, 0.048f);
            a.TorsoWidth = 0.29f; a.TorsoDepth = 0.19f; a.HipWidth = 0.345f; a.ChestFront = 0.106f; a.BackZ = -0.106f;
            a.ChestHalfWidth = 0.170f; a.NeckRadius = 0.052f;
            a.ChestTopY = 1.44f; a.CollarY = 1.495f; a.CollarFront = 0.092f; a.BowTieY = 1.470f; a.BowTieZ = 0.112f;
            a.SusFrontY = 1.27f; a.SusClipY = 1.422f; a.SusBackY = 1.25f; a.SusBridgeY = 1.478f;
            a.LanyardCardY = 1.29f; a.LanyardStrapY = 1.427f; a.LanyardStrapZ = 0.104f;
            a.ApronPanelZ = 0.13f; a.ApronBibZ = 0.114f; a.ApronPocketZ = 0.13f; a.TieY = 1.0f; a.TieFront = 0.112f;
            a.NameTagX = 0.085f; a.NameTagY = 1.27f; a.PensX = -0.012f; a.PensY = 0.92f; a.ShearsX = 0.042f; a.ShearsY = 1.19f;
            a.RagX = 0.185f; a.RagY = 0.875f; a.RagZ = 0.022f; a.TowelX = 0.128f; a.TowelY = 0.88f;
            a.WaBottomY = 0.615f; a.WaTopY = 0.955f; a.WaBandY = 1.0f; a.WaPanelZ = 0.122f; a.WaKnotX = 0.18f; a.WaKnotZ = -0.015f;
            a.BeltY = 1.00f; a.BeltFront = 0.100f; a.BeltBack = -0.100f; a.BeltSideX = 0.160f;
            a.PouchX = 0.112f; a.PouchY = 0.955f; a.PouchZ = 0.112f; a.FlaskX = 0.125f; a.FlaskY = 0.945f; a.FlaskZ = -0.118f;
            a.TorchX = -0.18f; a.TorchY = 0.955f; a.TorchZ = -0.025f; a.BatonX = -0.19f; a.BatonY = 0.875f; a.BatonZ = -0.02f;
            a.BackPouchX = 0.045f; a.BackPouchY = 0.966f; a.BackPouchZ = -0.128f;
            a.DutyY = 1.0f; a.DutyW = 0.36f; a.DutyD = 0.23f; a.DutyFront = 0.114f; a.DutyPouchX1 = -0.145f; a.DutyPouchX2 = -0.075f;
            a.DutyPouchY1 = 0.96f; a.DutyPouchY2 = 0.965f; a.DutyPouchZ = 0.11f; a.DutyHasBakedBelt = 0f;
            a.MicX = -0.095f; a.MicY = 1.395f; a.MicZ = 0.117f; a.MicCordY = 1.325f; a.MicCordZ = 0.113f;
            a.PadX = 0.135f; a.PadY = 1.44f; a.PadZ = 0.090f;
            a.PocketPenShirtX = -0.09f; a.PocketPenShirtY = 1.35f; a.PocketPenShirtZ = 0.112f;
            a.PocketPenJacketX = 0.075f; a.PocketPenJacketY = 1.36f; a.PocketPenJacketZ = 0.112f;
            a.HoodY = 1.42f; a.HoodFoldY = 1.51f; a.HoodBackZ = -0.14f; a.HoodFoldZ = -0.095f; a.StringY = 1.365f; a.StringZ = 0.138f; a.AgletY = 1.305f;
            a.SatchelStrapY = 1.225f; a.SatchelStrapLen = 0.56f; a.SatchelPadX = 0.14f; a.SatchelPadY = 1.475f;
            a.SatchelBagX = -0.238f; a.SatchelBagY = 0.98f; a.SatchelBagZ = -0.138f;
            a.ToteStrapX = -0.104f; a.ToteStrapY = 1.30f; a.ToteBridgeX = -0.15f; a.ToteBridgeY = 1.475f; a.ToteBagX = -0.19f; a.ToteBagY = 1.045f; a.ToteBagZ = -0.14f;
            a.EarX = 0.085f; a.EarStudDy = 0.120f; a.EarDropDy = 0.093f;
            a.BeanieBaseDy = 0.205f; a.BeanieRingDy = 0.212f; a.BeanieRingR = 0.120f; a.BeanieRingH = 0.05f;
            a.BeanieKnotDy = 0.340f; a.BeanieRScale = 1.14f; a.BeanieZScale = 1.05f; a.BeanieYScale = 2.35f;
            return a;
        }

        private static Authored BotanistFrame()
        {
            Authored a = BaseDown(0.194f, 0.844f, 0.048f);
            a.TorsoWidth = 0.306f; a.TorsoDepth = 0.196f; a.HipWidth = 0.34f; a.ChestFront = 0.108f; a.BackZ = -0.11f;
            a.ChestHalfWidth = 0.168f; a.NeckRadius = 0.054f;
            a.ChestTopY = 1.44f; a.CollarY = 1.50f; a.CollarFront = 0.094f; a.BowTieY = 1.47f; a.BowTieZ = 0.114f;
            a.SusFrontY = 1.27f; a.SusClipY = 1.422f; a.SusBackY = 1.25f; a.SusBridgeY = 1.475f;
            a.LanyardCardY = 1.29f; a.LanyardStrapY = 1.427f; a.LanyardStrapZ = 0.108f;
            a.ApronPanelZ = 0.152f; a.ApronBibZ = 0.134f; a.ApronPocketZ = 0.170f; a.TieY = 1.10f; a.TieFront = 0.144f;
            a.NameTagX = 0.085f; a.NameTagY = 1.30f; a.PensX = -0.012f; a.PensY = 0.922f; a.ShearsX = -0.105f; a.ShearsY = 1.20f;
            a.RagX = 0.198f; a.RagY = 0.975f; a.RagZ = 0.03f; a.TowelX = 0.128f; a.TowelY = 0.98f;
            a.WaBottomY = 0.62f; a.WaTopY = 0.95f; a.WaBandY = 1.03f; a.WaPanelZ = 0.125f; a.WaKnotX = 0.185f; a.WaKnotZ = -0.015f;
            a.BeltY = 1.036f; a.BeltFront = 0.108f; a.BeltBack = -0.108f; a.BeltSideX = 0.168f;
            a.PouchX = 0.115f; a.PouchY = 0.991f; a.PouchZ = 0.12f; a.FlaskX = 0.13f; a.FlaskY = 0.98f; a.FlaskZ = -0.128f;
            a.TorchX = -0.19f; a.TorchY = 0.991f; a.TorchZ = -0.025f; a.BatonX = -0.20f; a.BatonY = 0.91f; a.BatonZ = -0.02f;
            a.BackPouchX = 0.047f; a.BackPouchY = 1.004f; a.BackPouchZ = -0.14f;
            a.DutyY = 1.036f; a.DutyW = 0.375f; a.DutyD = 0.25f; a.DutyFront = 0.12f; a.DutyPouchX1 = -0.15f; a.DutyPouchX2 = -0.075f;
            a.DutyPouchY1 = 0.996f; a.DutyPouchY2 = 1.001f; a.DutyPouchZ = 0.116f; a.DutyHasBakedBelt = 1f;
            a.MicX = -0.093f; a.MicY = 1.40f; a.MicZ = 0.118f; a.MicCordY = 1.33f; a.MicCordZ = 0.114f;
            a.PadX = 0.14f; a.PadY = 1.435f; a.PadZ = 0.095f;
            a.PocketPenShirtX = -0.09f; a.PocketPenShirtY = 1.35f; a.PocketPenShirtZ = 0.114f;
            a.PocketPenJacketX = 0.075f; a.PocketPenJacketY = 1.355f; a.PocketPenJacketZ = 0.114f;
            a.HoodY = 1.42f; a.HoodFoldY = 1.51f; a.HoodBackZ = -0.14f; a.HoodFoldZ = -0.095f; a.StringY = 1.36f; a.StringZ = 0.138f; a.AgletY = 1.30f;
            a.SatchelStrapY = 1.22f; a.SatchelStrapLen = 0.55f; a.SatchelPadX = 0.138f; a.SatchelPadY = 1.475f;
            a.SatchelBagX = -0.235f; a.SatchelBagY = 0.98f; a.SatchelBagZ = -0.132f;
            a.ToteStrapX = -0.11f; a.ToteStrapY = 1.30f; a.ToteBridgeX = -0.158f; a.ToteBridgeY = 1.475f; a.ToteBagX = -0.198f; a.ToteBagY = 1.04f; a.ToteBagZ = -0.14f;
            a.EarX = 0.084f; a.BeanieBaseDy = 0.205f; a.BeanieRingDy = 0.212f; a.BeanieRingR = 0.112f; a.BeanieRScale = 1.08f;
            a.BeanieKnotDy = 0.335f; a.BeanieYScale = 2.1f;
            return a;
        }

        private static DetailFrame ToBodyFrame(Authored a, float k)
        {
            DetailFrame f = new DetailFrame();
            f.Unit = 1f;
            f.TorsoWidth = a.TorsoWidth; f.TorsoDepth = a.TorsoDepth; f.HipWidth = a.HipWidth; f.ChestFront = a.ChestFront;
            f.BackZ = a.BackZ; f.ChestHalfWidth = a.ChestHalfWidth; f.NeckRadius = a.NeckRadius;
            f.ArmX = a.ArmX; f.ArmRadius = a.ArmRadius; f.HasFreeHands = a.HasFreeHands;
            f.HandY = a.HandY; f.HandZ = a.HandZ; f.WatchX = a.WatchX; f.WatchY = a.WatchY; f.WatchZ = a.WatchZ; f.WatchW = a.WatchW; f.WatchD = a.WatchD;
            f.PaperBagDx = a.PaperBagDx; f.PaperBagHandleDx = a.PaperBagHandleDx;
            f.ChestTopY = a.ChestTopY; f.CollarY = a.CollarY; f.CollarFront = a.CollarFront; f.BowTieY = a.BowTieY; f.BowTieZ = a.BowTieZ;
            f.SusFrontY = a.SusFrontY; f.SusClipY = a.SusClipY; f.SusBackY = a.SusBackY; f.SusBridgeY = a.SusBridgeY;
            f.LanyardCardY = a.LanyardCardY; f.LanyardStrapY = a.LanyardStrapY; f.LanyardStrapZ = a.LanyardStrapZ;
            f.ApronPanelZ = a.ApronPanelZ; f.ApronBibZ = a.ApronBibZ; f.ApronPocketZ = a.ApronPocketZ; f.TieY = a.TieY; f.TieFront = a.TieFront;
            f.NameTagX = a.NameTagX; f.NameTagY = a.NameTagY; f.PensX = a.PensX; f.PensY = a.PensY; f.ShearsX = a.ShearsX; f.ShearsY = a.ShearsY;
            f.RagX = a.RagX; f.RagY = a.RagY; f.RagZ = a.RagZ; f.TowelX = a.TowelX; f.TowelY = a.TowelY;
            f.WaBottomY = a.WaBottomY; f.WaTopY = a.WaTopY; f.WaBandY = a.WaBandY; f.WaPanelZ = a.WaPanelZ; f.WaKnotX = a.WaKnotX; f.WaKnotZ = a.WaKnotZ;
            f.BeltY = a.BeltY; f.BeltFront = a.BeltFront; f.BeltBack = a.BeltBack; f.BeltSideX = a.BeltSideX;
            f.PouchX = a.PouchX; f.PouchY = a.PouchY; f.PouchZ = a.PouchZ; f.FlaskX = a.FlaskX; f.FlaskY = a.FlaskY; f.FlaskZ = a.FlaskZ;
            f.TorchX = a.TorchX; f.TorchY = a.TorchY; f.TorchZ = a.TorchZ; f.BatonX = a.BatonX; f.BatonY = a.BatonY; f.BatonZ = a.BatonZ;
            f.BackPouchX = a.BackPouchX; f.BackPouchY = a.BackPouchY; f.BackPouchZ = a.BackPouchZ;
            f.DutyY = a.DutyY; f.DutyW = a.DutyW; f.DutyD = a.DutyD; f.DutyFront = a.DutyFront; f.DutyPouchX1 = a.DutyPouchX1; f.DutyPouchX2 = a.DutyPouchX2;
            f.DutyPouchY1 = a.DutyPouchY1; f.DutyPouchY2 = a.DutyPouchY2; f.DutyPouchZ = a.DutyPouchZ; f.DutyHasBakedBelt = a.DutyHasBakedBelt;
            f.MicX = a.MicX; f.MicY = a.MicY; f.MicZ = a.MicZ; f.MicCordY = a.MicCordY; f.MicCordZ = a.MicCordZ;
            f.PadX = a.PadX; f.PadY = a.PadY; f.PadZ = a.PadZ;
            f.PocketPenShirtX = a.PocketPenShirtX; f.PocketPenShirtY = a.PocketPenShirtY; f.PocketPenShirtZ = a.PocketPenShirtZ;
            f.PocketPenJacketX = a.PocketPenJacketX; f.PocketPenJacketY = a.PocketPenJacketY; f.PocketPenJacketZ = a.PocketPenJacketZ;
            f.HoodY = a.HoodY; f.HoodFoldY = a.HoodFoldY; f.HoodBackZ = a.HoodBackZ; f.HoodFoldZ = a.HoodFoldZ; f.StringY = a.StringY; f.StringZ = a.StringZ; f.AgletY = a.AgletY;
            f.SatchelStrapY = a.SatchelStrapY; f.SatchelStrapLen = a.SatchelStrapLen; f.SatchelPadX = a.SatchelPadX; f.SatchelPadY = a.SatchelPadY;
            f.SatchelBagX = a.SatchelBagX; f.SatchelBagY = a.SatchelBagY; f.SatchelBagZ = a.SatchelBagZ;
            f.ToteStrapX = a.ToteStrapX; f.ToteStrapY = a.ToteStrapY; f.ToteBridgeX = a.ToteBridgeX; f.ToteBridgeY = a.ToteBridgeY;
            f.ToteBagX = a.ToteBagX; f.ToteBagY = a.ToteBagY; f.ToteBagZ = a.ToteBagZ;
            // head anchors as offsets above the neck pivot: unused when a Head child exists; the caller adds
            // the pivot (1.50 * k) when a model without a Head child folds these pieces into the body mesh
            f.EarX = a.EarX; f.EarStudY = a.EarStudDy; f.EarDropY = a.EarDropDy;
            f.BeanieBaseY = a.BeanieBaseDy; f.BeanieRingY = a.BeanieRingDy; f.BeanieRingR = a.BeanieRingR; f.BeanieRingH = a.BeanieRingH;
            f.BeanieKnotY = a.BeanieKnotDy; f.BeanieRScale = a.BeanieRScale; f.BeanieZScale = a.BeanieZScale; f.BeanieYScale = a.BeanieYScale;
            return f.Scaled(k);
        }

        private static DetailFrame ToHeadFrame(Authored a, float k)
        {
            DetailFrame f = new DetailFrame();
            f.Unit = 1f;
            f.EarX = a.EarX; f.EarStudY = a.EarStudDy; f.EarDropY = a.EarDropDy;
            f.BeanieBaseY = a.BeanieBaseDy; f.BeanieRingY = a.BeanieRingDy; f.BeanieRingR = a.BeanieRingR; f.BeanieRingH = a.BeanieRingH;
            f.BeanieKnotY = a.BeanieKnotDy; f.BeanieRScale = a.BeanieRScale; f.BeanieZScale = a.BeanieZScale; f.BeanieYScale = a.BeanieYScale;
            return f.Scaled(k);
        }

        // ---- model-path guards ---------------------------------------------------------------------------

        /// <summary>Model key has free hanging hands (arm-down rest pose): Player, Shopkeeper, Cop, CustomerA, CustomerB, Botanist.</summary>
        public static bool HasFreeHands(string modelKey)
        {
            switch (modelKey)
            {
                case CharacterModelLibrary.PlayerKey:
                case CharacterModelLibrary.ShopkeeperKey:
                case CharacterModelLibrary.CopKey:
                case CharacterModelLibrary.CustomerAKey:
                case CharacterModelLibrary.CustomerBKey:
                case CharacterModelLibrary.BotanistKey:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>True when the FBX model already wears a cap / hat / heavy head hair where a beanie overlay would clip.</summary>
        public static bool HasBakedHeadgear(string modelKey)
        {
            switch (modelKey)
            {
                case CharacterModelLibrary.DarleneKey:      // trucker cap
                case CharacterModelLibrary.CopKey:          // police cap
                case CharacterModelLibrary.CustomerAKey:    // trucker cap
                case CharacterModelLibrary.BotanistKey:     // wide straw hat
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Model-path applicability: the catalogue's recipe-level <see cref="CharacterDetails.IsApplicable"/>
        /// PLUS the overlay guards — unknown IDs, hand items without free hands, a beanie over baked headgear,
        /// and pieces the FBX already models itself (Botanist gloves + ochre bandana, Cop back pouches,
        /// Shopkeeper tool pouches) are skipped so nothing is drawn twice.
        /// </summary>
        public static bool IsApplicableOnModel(CharacterRecipe recipe, string modelKey, string id)
        {
            if (recipe == null || string.IsNullOrEmpty(id)) return false;
            if (!CharacterDetails.IsKnown(id)) return false;
            if (!CharacterDetails.IsApplicable(recipe, id)) return false;
            switch (id)
            {
                case CharacterDetails.PaperBag:
                case CharacterDetails.ToteBag:
                case CharacterDetails.GardenGloves:
                case CharacterDetails.WristWatch:
                    if (!HasFreeHands(modelKey)) return false;
                    break;
            }
            if (id == CharacterDetails.Beanie) return !HasBakedHeadgear(modelKey);
            if (id == CharacterDetails.BeltPouches) return modelKey != CharacterModelLibrary.CopKey;           // baked on the Cop belt back
            if (id == CharacterDetails.ToolPouch) return modelKey != CharacterModelLibrary.ShopkeeperKey;      // baked tool-belt pouches
            if (id == CharacterDetails.GardenGloves) return modelKey != CharacterModelLibrary.BotanistKey;     // baked leather gloves
            if (id == CharacterDetails.Bandana) return modelKey != CharacterModelLibrary.BotanistKey;          // baked ochre bandana
            return true;
        }

        /// <summary>True when at least one listed detail would be emitted on <paramref name="modelKey"/>.</summary>
        public static bool HasOverlay(CharacterRecipe recipe, string modelKey)
        {
            string[] ids = CharacterDetails.Parse(recipe != null ? recipe.Details : null);
            for (int i = 0; i < ids.Length; i++)
            {
                if (IsApplicableOnModel(recipe, modelKey, ids[i])) return true;
            }
            return false;
        }

        /// <summary>
        /// Builds the overlay meshes for <paramref name="recipe"/> on the imported model <paramref name="modelKey"/>.
        /// <paramref name="modelScale"/> is the model's authored-to-local factor (naturalHeight / 1.80; 1 for the
        /// prefabs, whose local space is already authored x natural/1.80). When <paramref name="headUnderHeadChild"/>
        /// is true the head pieces are emitted in Head-local space (child of the FBX "Head" transform); when false
        /// (a model without a "Head" child) they are folded into the body mesh at the authored neck pivot 1.50.
        /// Unknown keys fall back to the CustomerA frame. Never throws; empty / all-skipped Details -> empty result.
        /// </summary>
        public static DetailOverlayMeshes Build(CharacterRecipe recipe, string modelKey, float modelScale, bool headUnderHeadChild)
        {
            DetailOverlayMeshes result = new DetailOverlayMeshes();
            if (recipe == null) return result;
            string[] ids = CharacterDetails.Parse(recipe.Details);
            if (ids.Length == 0) return result;
            string key = modelKey ?? string.Empty;
            float k = modelScale > 0f ? modelScale : 1f;
            Authored a = Make(key);
            DetailFrame bodyFrame = ToBodyFrame(a, k);
            DetailFrame headFrame = headUnderHeadChild ? ToHeadFrame(a, k) : ToBodyFrame(a, k);
            if (!headUnderHeadChild)
            {
                // no Head child: head pieces sit above the authored neck pivot in body space
                headFrame.EarStudY += ModelNeckPivot * k; headFrame.EarDropY += ModelNeckPivot * k;
                headFrame.BeanieBaseY += ModelNeckPivot * k; headFrame.BeanieRingY += ModelNeckPivot * k; headFrame.BeanieKnotY += ModelNeckPivot * k;
            }
            List<PartPiece> bodyParts = new List<PartPiece>(32);
            List<PartPiece> headParts = new List<PartPiece>(8);
            DetailWriter bodyWriter = new DetailWriter(bodyParts);
            DetailWriter headWriter = headUnderHeadChild ? new DetailWriter(headParts) : bodyWriter;
            for (int i = 0; i < ids.Length; i++)
            {
                string id = ids[i];
                if (!IsApplicableOnModel(recipe, key, id)) continue;
                bool headDetail = id == CharacterDetails.Beanie || id == CharacterDetails.Earrings;
                if (headDetail) CharacterDetailKit.Emit(id, headFrame, recipe, headWriter);
                else CharacterDetailKit.Emit(id, bodyFrame, recipe, bodyWriter);
            }
            if (bodyParts.Count > 0) result.Body = CharacterMeshBuilder.BuildPieces(bodyParts);
            if (headUnderHeadChild && headParts.Count > 0) result.Head = CharacterMeshBuilder.BuildPieces(headParts);
            return result;
        }
    }
}
