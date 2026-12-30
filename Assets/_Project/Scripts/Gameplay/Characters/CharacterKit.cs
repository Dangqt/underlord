using System;
using System.Collections.Generic;

namespace Underlord.Gameplay.Characters
{
    /// <summary>Primitive kinds the kit emits; CharacterMeshBuilder turns each into crisp beveled / smoothly shaded triangles.</summary>
    public enum PrimitiveKind
    {
        /// <summary>Axis box centred on (X, Y, Z), SizeX x SizeY x SizeZ. Style 0: 60 tris (chamfered octagonal, beveled rims); Style 1/2/3/4 for detail pieces.</summary>
        Box = 0,
        /// <summary>Tapered box centred on (X, Y, Z): bottom SizeX x SizeZ, height SizeY, top = bottom * TopScale. Style 0: 60 tris (lofted octagonal, beveled rims).</summary>
        TaperedPrism = 1,
        /// <summary>Capsule between two points: centre (X, Y, Z), length SizeY, end radii SizeX (-Y end) and SizeZ (+Y end), rot aligns +Y with the segment. 8 * Sides tris (rounded dome caps).</summary>
        Capsule = 2,
        /// <summary>Open cylinder band (no caps): centre (X, Y, Z), radius SizeX, height SizeY. 2 * Sides tris (smooth normals).</summary>
        Ring = 3,
        /// <summary>Lathe of CharacterKit.LatheProfiles[Profile], bottom-centre (X, Y, Z): point = (r sin a * SizeX, y * SizeY, r cos a * SizeZ). Smooth normals; poles become fans.</summary>
        Lathe = 4
    }

    /// <summary>Body = root mesh; Head = "Head" child mesh (scaled by CustomerEffects Big Head around the neck pivot).</summary>
    public enum MeshGroup
    {
        Body = 0,
        Head = 1
    }

    /// <summary>One primitive of a character in final metres (the kit has already applied HeightScale to vertical values).</summary>
    public struct PartPiece
    {
        public PrimitiveKind Kind;
        public KitColor Color;
        public MeshGroup Group;
        public float X, Y, Z;           // centre (Lathe: bottom centre)
        public float RotX, RotY, RotZ;  // Unity Euler degrees (applied Z, then X, then Y)
        public float SizeX, SizeY, SizeZ;
        public float TopScaleX, TopScaleZ;
        public int Sides;
        public int Profile;
        /// <summary>Box / prism detail level: 0 kit default (chamfered octagonal, beveled rims), 1 light top bevel, 2 light double bevel, 3 plain, 4 vertical chamfer only. Rounded kinds ignore it.</summary>
        public byte Style;
    }

    /// <summary>Build-derived width bases in final metres (docs/art/characters/modular-kit.json parts.build).</summary>
    public struct BuildProfile
    {
        public string Name;
        public float WidthScale;   // catalogue informational widthScale (0.9 / 1.0 / 1.1)
        public float TorsoWidth;
        public float ChestWidth;
        public float TorsoDepth;
        public float HipWidth;
        public float ShoulderSpan;
        public float ArmRadius;
        public float LegRadius;
        public float NeckRadius;
        public float ArmX;         // chestWidth / 2 + armRadius
        public float ChestFront;   // 0.54 * torsoDepth
        public float LegX;         // hipWidth / 2 - legRadius + 0.005
        public float LegOuterX;    // hipWidth / 2 + 0.005
    }

    /// <summary>
    /// The modular kit in code: CharacterKit.Build(recipe) returns the ordered PartPiece list of one
    /// character, ported 1:1 from docs/art/characters/modular-kit.json v1.0 (slot IDs, part IDs,
    /// primitives, palette slot roles, constants, arm poses, sleeve styles and build bases).
    ///
    /// Coordinates: feet on y = 0, front = +Z, +X = the character's right; pivot between the feet.
    /// Vertical reference metres (1.98 m stature) are multiplied by HeightScale = heightMeters / 1.98
    /// inside the kit; horizontal values are final metres from the build profile. Hats and hair add
    /// above heightMeters. The Head group (head, hair, facial hair, hat, glasses) is the child mesh.
    ///
    /// Palette colour resolution: slots 0..7 read recipe.Palette; the fixed kit constants (KitColor
    /// values >= 8: eye ink, plaid cream, hard-hat yellow, crate wood, bottle amber, ...) never change
    /// with the recipe (KitColors.Hex). Adding an archetype is a data row: a preset in
    /// CharacterPresets (+ pool entries in CharacterRecipeGenerator).
    ///
    /// Visual details: recipe.Details (CharacterDetails IDs, default "") appends high-poly accessory
    /// primitives after the slot parts (AppendDetails). They are additive and palette-driven — with
    /// Details empty the piece list and mesh are exactly the slot-part output (same piece inventory as
    /// the v1.0 catalogue, rendered with the high-poly beveled / smooth geometry).
    /// </summary>
    public static class CharacterKit
    {
        /// <summary>Reference stature of the catalogue skeleton (metres). CharacterRecipe.Height = ReferenceHeight * HeightScale.</summary>
        public const float ReferenceHeight = 1.98f;

        /// <summary>Neck pivot in reference metres: the "Head" child sits at (0, HeadPivotY * HeightScale, 0).</summary>
        public const float HeadPivotY = 1.68f;

        /// <summary>Arm capsule sides (smooth silhouette: 12 sides around the tapered upper arm / forearm).</summary>
        public const int ArmSides = 12;

        private const double Deg2Rad = Math.PI / 180.0;

        // Lathe profiles: flattened (radius final metres, y reference metres) pairs, bottom to top.
        // Lathe piece fields: SizeX = radius scale, SizeY = vertical scale, SizeZ = z scale.
        public const int CraniumRound = 0;
        public const int CraniumLong = 1;
        public const int CraniumSquare = 2;
        public const int CraniumSoft = 3;
        public const int DomeShort = 4;
        public const int DomeParted = 5;
        public const int DomeBun = 6;
        public const int Bun = 7;
        public const int DomePonytail = 8;
        public const int DomeCurly = 9;
        public const int CurlBlobA = 10;
        public const int CurlBlobB = 11;
        public const int DomeGrey = 12;
        public const int DomeMop = 13;
        public const int TruckerDome = 14;
        public const int FedoraBrim = 15;
        public const int HardHatShell = 16;
        public const int HardHatBrim = 17;
        public const int CopCapCrown = 18;
        public const int Bottle = 19;
        public const int ElbowBlob = 20;
        public const int EarBead = 21;
        public const int BeanieDome = 22;
        // High-poly sculpted profiles: same extents as the catalogue v1.0 profiles, with extra rings so
        // heads, hair lobes, hat crowns and bottles read as smooth tapered forms.
        public static readonly float[][] LatheProfiles =
        {
            new float[] { 0.0585f, 0f, 0.0755f, 0.018f, 0.0897f, 0.045f, 0.096f, 0.074f, 0.0975f, 0.105f, 0.097f, 0.135f, 0.0955f, 0.165f, 0.089f, 0.193f, 0.078f, 0.215f, 0.055f, 0.2325f, 0.0312f, 0.24f }, // CraniumRound
            new float[] { 0.0534f, 0f, 0.0689f, 0.018f, 0.0819f, 0.045f, 0.0876f, 0.074f, 0.089f, 0.105f, 0.0885f, 0.135f, 0.0872f, 0.165f, 0.0812f, 0.193f, 0.0712f, 0.215f, 0.0502f, 0.2325f, 0.0285f, 0.24f }, // CraniumLong
            new float[] { 0.0615f, 0f, 0.0793f, 0.018f, 0.0943f, 0.045f, 0.1009f, 0.074f, 0.1025f, 0.105f, 0.1019f, 0.135f, 0.1004f, 0.165f, 0.0935f, 0.193f, 0.082f, 0.215f, 0.0578f, 0.2325f, 0.0328f, 0.24f }, // CraniumSquare
            new float[] { 0.057f, 0f, 0.0736f, 0.018f, 0.0874f, 0.045f, 0.0935f, 0.074f, 0.095f, 0.105f, 0.0945f, 0.135f, 0.0931f, 0.165f, 0.0867f, 0.193f, 0.076f, 0.215f, 0.0536f, 0.2325f, 0.0304f, 0.24f }, // CraniumSoft
            new float[] { 0.104f, 0f, 0.1028f, 0.014f, 0.0998f, 0.0277f, 0.0912f, 0.04f, 0.077f, 0.0515f, 0.0565f, 0.06f, 0.0333f, 0.066f }, // DomeShort
            new float[] { 0.105f, 0f, 0.1038f, 0.0135f, 0.1008f, 0.0269f, 0.092f, 0.0385f, 0.0777f, 0.0499f, 0.0565f, 0.058f, 0.0336f, 0.064f }, // DomeParted
            new float[] { 0.104f, 0f, 0.1026f, 0.0126f, 0.0998f, 0.0252f, 0.091f, 0.036f, 0.077f, 0.0468f, 0.056f, 0.0545f, 0.0333f, 0.06f }, // DomeBun
            new float[] { 0.012f, 0f, 0.03f, 0.004f, 0.04f, 0.012f, 0.046f, 0.023f, 0.046f, 0.035f, 0.038f, 0.049f, 0.03f, 0.062f, 0.008f, 0.07f }, // Bun
            new float[] { 0.104f, 0f, 0.1026f, 0.013f, 0.0998f, 0.026f, 0.091f, 0.0375f, 0.077f, 0.0484f, 0.056f, 0.056f, 0.0333f, 0.062f }, // DomePonytail
            new float[] { 0.1f, 0f, 0.0986f, 0.0122f, 0.096f, 0.0244f, 0.0875f, 0.035f, 0.074f, 0.0452f, 0.054f, 0.0525f, 0.032f, 0.058f }, // DomeCurly
            new float[] { 0.012f, 0f, 0.033f, 0.008f, 0.042f, 0.022f, 0.033f, 0.036f, 0.012f, 0.046f }, // CurlBlobA
            new float[] { 0.012f, 0f, 0.031f, 0.007f, 0.04f, 0.02f, 0.031f, 0.033f, 0.012f, 0.042f }, // CurlBlobB
            new float[] { 0.106f, 0f, 0.1046f, 0.013f, 0.1018f, 0.026f, 0.0928f, 0.0375f, 0.0784f, 0.0484f, 0.057f, 0.056f, 0.0339f, 0.062f }, // DomeGrey
            new float[] { 0.108f, 0f, 0.1066f, 0.0126f, 0.1037f, 0.0252f, 0.0945f, 0.036f, 0.0799f, 0.0468f, 0.058f, 0.0545f, 0.0346f, 0.06f }, // DomeMop
            new float[] { 0.118f, 0f, 0.1145f, 0.015f, 0.108f, 0.03f, 0.088f, 0.042f, 0.06f, 0.052f, 0.04f, 0.058f, 0.02f, 0.062f }, // TruckerDome
            new float[] { 0.1f, 0f, 0.155f, 0.006f, 0.205f, 0.008f, 0.205f, 0f }, // FedoraBrim
            new float[] { 0.128f, 0f, 0.1266f, 0.022f, 0.122f, 0.045f, 0.1105f, 0.066f, 0.09f, 0.085f, 0.067f, 0.097f, 0.04f, 0.105f }, // HardHatShell
            new float[] { 0.128f, 0f, 0.15f, 0.0025f, 0.172f, 0.004f, 0.172f, -0.008f }, // HardHatBrim
            new float[] { 0.1f, 0f, 0.103f, 0.02f, 0.105f, 0.04f, 0.122f, 0.058f, 0.142f, 0.075f, 0.085f, 0.081f, 0.03f, 0.082f }, // CopCapCrown
            new float[] { 0.037f, 0f, 0.037f, 0.12f, 0.037f, 0.14f, 0.03f, 0.172f, 0.016f, 0.2f, 0.016f, 0.27f, 0.018f, 0.298f }, // Bottle
            new float[] { 0.012f, 0f, 0.034f, 0.007f, 0.044f, 0.02f, 0.034f, 0.033f, 0.012f, 0.04f }, // ElbowBlob
            new float[] { 0f, 0f, 0.0052f, 0.0078f, 0.007f, 0.0143f, 0.0052f, 0.0208f, 0f, 0.026f }, // EarBead
            new float[] { 0.104f, 0f, 0.1f, 0.02f, 0.082f, 0.04f, 0.05f, 0.056f, 0.02f, 0.062f }, // BeanieDome
        };


        // ---------------------------------------------------------------------------------------------
        //  Slot part tables (ported 1:1 from docs/art/characters/modular-kit.json v1.0)
        //  b.Box/Prism/Ring/Capsule/Lathe take horizontal values in final metres and vertical values
        //  in reference metres (1.98 m stature); KitBuilder multiplies vertical values by HeightScale.
        // ---------------------------------------------------------------------------------------------

        private static void AddHeadRound(KitBuilder b)
        {
            b.Lathe(KitColor.Skin, CraniumRound, 0f, 1.74f, 0f, 16, 1.051f);
            b.Prism(KitColor.Skin, 0f, 1.7825f, 0.0087f, 0.15f, 0.17f, 0.1814f, 0.1947f, 0.085f);
            b.BoxM(KitColor.Skin, 0.066f, 1.8f, 0.0272f, 0.03f, 0.06f, 0.06f);
            b.Box(KitColor.Skin, 0f, 1.757f, 0.0835f, 0.062f, 0.032f, 0.04f);
            b.Prism(KitColor.Skin, 0f, 1.805f, 0.1065f, 0.036f, 0.046f, 0.022f, 0.02f, 0.058f);
            b.Box(KitColor.Skin, 0f, 1.842f, 0.0985f, 0.026f, 0.05f, 0.024f);
            b.Box(KitColor.Skin, 0f, 1.884f, 0.0965f, 0.13f, 0.026f, 0.032f);
            b.BoxM(KitColor.EyeInk, 0.043f, 1.85f, 0.1035f, 0.024f, 0.013f, 0.008f);
            b.BoxM(KitColor.Hair, 0.043f, 1.874f, 0.1095f, 0.05f, 0.012f, 0.012f);
            b.BoxM(KitColor.Skin, 0.1045f, 1.84f, -0.005f, 0.02f, 0.05f, 0.036f);
            b.Box(KitColor.EyeInk, 0f, 1.772f, 0.0947f, 0.052f, 0.009f, 0.008f);
        }

        private static void AddHeadLong(KitBuilder b)
        {
            b.Lathe(KitColor.Skin, CraniumLong, 0f, 1.74f, 0f, 16, 1.208f);
            b.Prism(KitColor.Skin, 0f, 1.7825f, 0.01f, 0.132f, 0.175f, 0.1655f, 0.2042f, 0.085f);
            b.BoxM(KitColor.Skin, 0.0581f, 1.8f, 0.028f, 0.03f, 0.06f, 0.06f);
            b.Box(KitColor.Skin, 0f, 1.757f, 0.087f, 0.062f, 0.032f, 0.04f);
            b.Prism(KitColor.Skin, 0f, 1.805f, 0.1115f, 0.036f, 0.046f, 0.022f, 0.02f, 0.058f);
            b.Box(KitColor.Skin, 0f, 1.842f, 0.1035f, 0.026f, 0.05f, 0.024f);
            b.Box(KitColor.Skin, 0f, 1.884f, 0.1015f, 0.13f, 0.026f, 0.032f);
            b.BoxM(KitColor.EyeInk, 0.043f, 1.85f, 0.1085f, 0.024f, 0.013f, 0.008f);
            b.BoxM(KitColor.Hair, 0.043f, 1.874f, 0.1145f, 0.05f, 0.012f, 0.012f);
            b.BoxM(KitColor.Skin, 0.096f, 1.84f, -0.005f, 0.02f, 0.05f, 0.036f);
            b.Box(KitColor.EyeInk, 0f, 1.772f, 0.0985f, 0.052f, 0.009f, 0.008f);
        }

        private static void AddHeadSquare(KitBuilder b)
        {
            b.Lathe(KitColor.Skin, CraniumSquare, 0f, 1.74f, 0f, 16, 1.024f);
            b.Prism(KitColor.Skin, 0f, 1.7825f, 0.0037f, 0.188f, 0.195f, 0.1906f, 0.1995f, 0.085f);
            b.BoxM(KitColor.Skin, 0.0827f, 1.8f, 0.0312f, 0.03f, 0.06f, 0.06f);
            b.Box(KitColor.Skin, 0f, 1.757f, 0.0895f, 0.062f, 0.032f, 0.04f);
            b.Prism(KitColor.Skin, 0f, 1.805f, 0.109f, 0.036f, 0.046f, 0.022f, 0.02f, 0.058f);
            b.Box(KitColor.Skin, 0f, 1.842f, 0.101f, 0.026f, 0.05f, 0.024f);
            b.Box(KitColor.Skin, 0f, 1.884f, 0.099f, 0.13f, 0.026f, 0.032f);
            b.BoxM(KitColor.EyeInk, 0.043f, 1.85f, 0.106f, 0.024f, 0.013f, 0.008f);
            b.BoxM(KitColor.Hair, 0.043f, 1.874f, 0.112f, 0.05f, 0.012f, 0.012f);
            b.BoxM(KitColor.Skin, 0.1095f, 1.84f, -0.005f, 0.02f, 0.05f, 0.036f);
            b.Box(KitColor.EyeInk, 0f, 1.772f, 0.1022f, 0.052f, 0.009f, 0.008f);
        }

        private static void AddHeadSoft(KitBuilder b)
        {
            b.Lathe(KitColor.Skin, CraniumSoft, 0f, 1.74f, 0f, 16, 1.053f);
            b.Prism(KitColor.Skin, 0f, 1.7825f, 0.0095f, 0.14f, 0.162f, 0.1767f, 0.19f, 0.085f);
            b.BoxM(KitColor.Skin, 0.0616f, 1.8f, 0.0259f, 0.03f, 0.06f, 0.06f);
            b.Box(KitColor.Skin, 0f, 1.757f, 0.0808f, 0.062f, 0.032f, 0.04f);
            b.Prism(KitColor.Skin, 0f, 1.805f, 0.104f, 0.036f, 0.046f, 0.022f, 0.02f, 0.058f);
            b.Box(KitColor.Skin, 0f, 1.842f, 0.096f, 0.026f, 0.05f, 0.024f);
            b.Box(KitColor.Skin, 0f, 1.884f, 0.094f, 0.13f, 0.026f, 0.032f);
            b.BoxM(KitColor.EyeInk, 0.043f, 1.85f, 0.101f, 0.024f, 0.013f, 0.008f);
            b.BoxM(KitColor.Hair, 0.043f, 1.874f, 0.107f, 0.05f, 0.012f, 0.012f);
            b.BoxM(KitColor.Skin, 0.102f, 1.84f, -0.005f, 0.02f, 0.05f, 0.036f);
            b.Box(KitColor.EyeInk, 0f, 1.772f, 0.0915f, 0.052f, 0.009f, 0.008f);
        }

        private static void AddHairBaldThin(KitBuilder b)
        {
            b.BoxM(KitColor.Hair, 0.097f, 1.888f, -0.025f, 0.022f, 0.075f, 0.13f);
            b.Box(KitColor.Hair, 0f, 1.888f, -0.1f, 0.2f, 0.08f, 0.026f);
            b.BoxM(KitColor.Hair, 0.078f, 1.972f, -0.055f, 0.05f, 0.014f, 0.08f);
        }

        private static void AddHairShort(KitBuilder b)
        {
            b.Lathe(KitColor.Hair, DomeShort, 0f, 1.943f, -0.012f, 14, 1.06f);
            b.Box(KitColor.Hair, 0f, 1.955f, 0.092f, 0.175f, 0.034f, 0.03f);
            b.Box(KitColor.Hair, 0f, 1.905f, -0.098f, 0.2f, 0.085f, 0.04f);
        }

        private static void AddHairParted(KitBuilder b)
        {
            b.Lathe(KitColor.Hair, DomeParted, 0f, 1.943f, -0.012f, 14, 1.06f);
            b.Box(KitColor.Hair, 0.04f, 1.952f, 0.094f, 0.13f, 0.034f, 0.036f, 0f, 0f, 8f);
            b.Box(KitColor.Hair, -0.095f, 1.925f, 0.025f, 0.02f, 0.06f, 0.075f);
            b.Box(KitColor.Hair, 0.096f, 1.915f, 0.04f, 0.018f, 0.05f, 0.04f);
            b.Box(KitColor.Hair, 0f, 1.905f, -0.098f, 0.2f, 0.085f, 0.04f);
        }

        private static void AddHairBun(KitBuilder b)
        {
            b.Lathe(KitColor.Hair, DomeBun, 0f, 1.943f, -0.012f, 14, 1.05f);
            b.Box(KitColor.Hair, 0f, 1.91f, -0.096f, 0.19f, 0.07f, 0.04f);
            b.Lathe(KitColor.Hair, Bun, 0f, 1.86f, -0.142f, 14);
        }

        private static void AddHairPonytail(KitBuilder b)
        {
            b.Lathe(KitColor.Hair, DomePonytail, 0f, 1.943f, -0.012f, 14, 1.05f);
            b.Box(KitColor.Hair, 0f, 1.92f, -0.094f, 0.19f, 0.07f, 0.045f);
            b.Prism(KitColor.Hair, 0f, 1.835f, -0.128f, 0.052f, 0.048f, 0.07f, 0.06f, 0.13f, -8f, 0f, 0f);
            b.Prism(KitColor.Hair, 0f, 1.72f, -0.15f, 0.026f, 0.028f, 0.05f, 0.048f, 0.11f, -10f, 0f, 0f);
        }

        private static void AddHairCurly(KitBuilder b)
        {
            b.Lathe(KitColor.Hair, DomeCurly, 0f, 1.943f, -0.012f, 14, 1.05f);
            b.Lathe(KitColor.Hair, CurlBlobA, 0f, 2f, 0f, 10);
            b.LatheM(KitColor.Hair, CurlBlobA, 0.08f, 1.985f, 0.035f, 10);
            b.LatheM(KitColor.Hair, CurlBlobA, 0.088f, 1.975f, -0.055f, 10);
            b.Lathe(KitColor.Hair, CurlBlobB, 0f, 1.955f, 0.088f, 10);
        }

        private static void AddHairGreyShort(KitBuilder b)
        {
            b.Lathe(KitColor.Hair, DomeGrey, 0f, 1.943f, -0.012f, 14, 1.06f);
            b.Box(KitColor.Hair, 0f, 1.99f, 0.072f, 0.165f, 0.036f, 0.05f, -14f, 0f, 0f);
            b.BoxM(KitColor.Hair, 0.098f, 1.9f, 0.012f, 0.02f, 0.065f, 0.045f);
            b.Box(KitColor.Hair, 0f, 1.905f, -0.098f, 0.2f, 0.09f, 0.04f);
        }

        private static void AddHairMop(KitBuilder b)
        {
            b.Lathe(KitColor.Hair, DomeMop, 0f, 1.943f, -0.012f, 14, 1.06f);
            b.Box(KitColor.Hair, 0f, 1.93f, 0.094f, 0.205f, 0.08f, 0.04f);
            b.BoxM(KitColor.Hair, 0.1f, 1.895f, 0f, 0.03f, 0.115f, 0.095f);
            b.Box(KitColor.Hair, 0f, 1.9f, -0.1f, 0.205f, 0.1f, 0.04f);
            b.Box(KitColor.Hair, 0.02f, 2.012f, 0.01f, 0.11f, 0.035f, 0.1f, 0f, 0f, -6f);
        }

        private static void AddFacialMoustache(KitBuilder b)
        {
            b.BoxM(KitColor.Hair, 0.029f, 1.786f, 0.108f, 0.055f, 0.022f, 0.024f, 0f, 0f, -14f);
        }

        private static void AddFacialFullGrey(KitBuilder b)
        {
            b.BoxM(KitColor.Hair, 0.046f, 1.778f, 0.112f, 0.085f, 0.042f, 0.036f, 0f, 0f, -16f);
            b.Box(KitColor.Hair, 0f, 1.79f, 0.114f, 0.05f, 0.032f, 0.032f);
        }

        private static void AddFacialStubble(KitBuilder b)
        {
            b.Box(KitColor.Hair, 0f, 1.758f, 0.092f, 0.09f, 0.03f, 0.016f);
            b.BoxM(KitColor.Hair, 0.078f, 1.782f, 0.03f, 0.014f, 0.07f, 0.085f);
            b.Box(KitColor.Hair, 0f, 1.779f, 0.104f, 0.075f, 0.013f, 0.01f);
        }

        private static void AddHatTruckerCap(KitBuilder b)
        {
            b.Box(KitColor.Accessory, 0f, 2f, 0.05f, 0.2f, 0.1f, 0.105f);
            b.Lathe(KitColor.Accessory, TruckerDome, 0f, 2.035f, 0f, 14);
            b.Box(KitColor.Accessory, 0f, 1.972f, 0.155f, 0.21f, 0.016f, 0.115f, 10f, 0f, 0f);
            b.Prism(KitColor.Apron, 0f, 2f, -0.055f, 0.185f, 0.1f, 0.17f, 0.085f, 0.1f);
            b.Box(KitColor.Apron, 0f, 1.958f, -0.108f, 0.11f, 0.018f, 0.014f);
            b.Box(KitColor.Accessory, 0f, 2.095f, 0.012f, 0.022f, 0.012f, 0.022f);
        }

        private static void AddHatFedora(KitBuilder b)
        {
            b.Lathe(KitColor.Accessory, FedoraBrim, 0f, 2.012f, 0.005f, 16);
            b.Prism(KitColor.Accessory, 0f, 2.018f, 0f, 0.19f, 0.18f, 0.16f, 0.15f, 0.115f);
            b.Box(KitColor.Apron, 0f, 2.032f, 0f, 0.196f, 0.028f, 0.186f);
        }

        private static void AddHatHardHat(KitBuilder b)
        {
            b.Lathe(KitColor.HardHatYellow, HardHatShell, 0f, 2.005f, 0f, 16);
            b.Lathe(KitColor.HardHatYellow, HardHatBrim, 0f, 2.01f, 0f, 16);
            b.Box(KitColor.HardHatYellow, 0f, 2.108f, 0f, 0.035f, 0.02f, 0.2f);
        }

        private static void AddHatCopCap(KitBuilder b)
        {
            b.Lathe(KitColor.Top, CopCapCrown, 0f, 2f, 0f, 14);
            b.Ring(KitColor.Accessory, 0f, 2.017f, 0f, 0.103f, 0.034f, 14);
            b.Box(KitColor.Accessory, 0f, 2f, 0.145f, 0.175f, 0.014f, 0.095f, 14f, 0f, 0f);
            b.Box(KitColor.TopAccent, 0f, 2.045f, 0.112f, 0.032f, 0.04f, 0.014f);
        }

        private static void AddTopShirt(KitBuilder b)
        {
            b.Prism(KitColor.Top, 0f, 1.21f, 0f, b.TorsoWidth, b.TorsoDepth, b.ChestWidth, b.TorsoDepth * 1.08f, 0.58f);
            b.Prism(KitColor.Top, 0f, 1.59f, -0.004f, b.ChestWidth, b.TorsoDepth * 1.08f, b.NeckRadius * 2f + 0.06f, b.TorsoDepth * 0.62f, 0.18f);
            b.BoxM(KitColor.Top, b.ArmX - 0.005f, 1.49f, 0f, b.ArmRadius * 2f + 0.035f, 0.07f, b.TorsoDepth * 0.92f);
            b.Box(KitColor.TopAccent, 0f, 1.235f, b.ChestFront + 0.004f, 0.03f, 0.5f, 0.012f);
            b.Box(KitColor.TopAccent, 0f, 1.688f, -0.022f, 0.145f, 0.045f, 0.032f);
            b.BoxM(KitColor.TopAccent, 0.062f, 1.652f, b.ChestFront * 0.64f + 0.014f, 0.075f, 0.05f, 0.022f, 0f, 0f, -20f);
            b.Box(KitColor.TopAccent, -0.085f, 1.335f, b.ChestFront + 0.004f, 0.072f, 0.078f, 0.01f);
            b.Box(KitColor.TopAccent, 0f, 1.665f, -0.03f, 0.19f, 0.07f, 0.022f);
            b.Box(KitColor.Top, 0f, 0.935f, 0f, b.TorsoWidth + 0.008f, 0.03f, b.TorsoDepth + 0.008f);
            // cuff (topAccent at foreFrac) is generated on the arm chain by AppendArm
        }

        private static void AddTopPlaidFlannel(KitBuilder b)
        {
            b.Prism(KitColor.Top, 0f, 1.21f, 0f, b.TorsoWidth, b.TorsoDepth, b.ChestWidth, b.TorsoDepth * 1.08f, 0.58f);
            b.Prism(KitColor.Top, 0f, 1.59f, -0.004f, b.ChestWidth, b.TorsoDepth * 1.08f, b.NeckRadius * 2f + 0.06f, b.TorsoDepth * 0.62f, 0.18f);
            b.BoxM(KitColor.Top, b.ArmX - 0.005f, 1.49f, 0f, b.ArmRadius * 2f + 0.035f, 0.07f, b.TorsoDepth * 0.92f);
            b.BoxM(KitColor.TopAccent, 0.085f, 1.212f, b.ChestFront + 0.003f, 0.055f, 0.555f, 0.012f);
            b.Box(KitColor.TopAccent, 0f, 1.165f, b.ChestFront + 0.004f, b.ChestWidth * 0.95f, 0.062f, 0.012f);
            b.BoxM(KitColor.PlaidCream, 0.085f, 1.212f, b.ChestFront + 0.004f, 0.014f, 0.555f, 0.014f);
            b.Box(KitColor.PlaidCream, 0f, 1.165f, b.ChestFront + 0.005f, b.ChestWidth * 0.94f, 0.014f, 0.014f);
            b.Box(KitColor.TopAccent, 0f, 1.688f, -0.022f, 0.145f, 0.045f, 0.032f);
            b.BoxM(KitColor.TopAccent, 0.062f, 1.652f, b.ChestFront * 0.64f + 0.014f, 0.075f, 0.05f, 0.022f, 0f, 0f, -20f);
            b.BoxM(KitColor.TopAccent, 0.085f, 1.335f, b.ChestFront + 0.005f, 0.066f, 0.07f, 0.012f);
            b.Box(KitColor.Top, 0f, 0.935f, 0f, b.TorsoWidth + 0.008f, 0.03f, b.TorsoDepth + 0.008f);
            // cuff (topAccent at foreFrac) is generated on the arm chain by AppendArm
        }

        private static void AddTopSuit(KitBuilder b)
        {
            b.Prism(KitColor.Top, 0f, 1.18f, 0f, b.TorsoWidth + 0.02f, b.TorsoDepth + 0.02f, b.ChestWidth + 0.02f, b.TorsoDepth * 1.08f + 0.02f, 0.64f);
            b.Prism(KitColor.Top, 0f, 1.59f, -0.004f, b.ChestWidth + 0.015f, b.TorsoDepth * 1.08f + 0.02f, b.NeckRadius * 2f + 0.05f, b.TorsoDepth * 0.64f + 0.02f, 0.18f);
            b.BoxM(KitColor.Top, b.ArmX - 0.005f, 1.49f, 0f, b.ArmRadius * 2f + 0.035f, 0.07f, b.TorsoDepth * 0.92f);
            b.Box(KitColor.TopAccent, 0f, 1.385f, b.ChestFront + 0.026f, 0.115f, 0.34f, 0.014f);
            b.BoxM(KitColor.Top, 0.062f, 1.135f, b.ChestFront + 0.032f, 0.07f, 0.52f, 0.018f);
            b.BoxM(KitColor.SuitLapel, 0.062f, 1.405f, b.ChestFront + 0.036f, 0.06f, 0.31f, 0.02f, 0f, 0f, -13f);
            b.Box(KitColor.SuitLapel, -0.095f, 1.37f, b.ChestFront + 0.036f, 0.075f, 0.014f, 0.012f);
            b.Box(KitColor.Top, 0f, 1.15f, b.TorsoDepth * -0.54f - 0.032f, 0.012f, 0.5f, 0.016f);
            b.Box(KitColor.Top, 0f, 0.92f, b.TorsoDepth * -0.54f - 0.03f, 0.14f, 0.12f, 0.02f);
            b.Box(KitColor.Top, 0f, 1.69f, -0.016f, 0.155f, 0.045f, 0.036f);
            b.Box(KitColor.TopAccent, 0f, 1.69f, 0.015f, 0.12f, 0.035f, 0.024f);
            b.BoxM(KitColor.TopAccent, 0.047f, 1.652f, b.ChestFront * 0.66f + 0.028f, 0.055f, 0.042f, 0.022f, 0f, 0f, -20f);
            b.BoxM(KitColor.SuitLapel, 0.1f, 1.01f, b.TorsoDepth * 0.5f + 0.036f, 0.085f, 0.035f, 0.014f);
            b.Box(KitColor.SuitLapel, 0.012f, 1.09f, b.ChestFront + 0.037f, 0.022f, 0.022f, 0.014f);
            b.Box(KitColor.SuitLapel, 0.012f, 1.02f, b.ChestFront + 0.037f, 0.022f, 0.022f, 0.014f);
            // cuff (topAccent at wrist) is generated on the arm chain by AppendArm
        }

        private static void AddTopCopUniform(KitBuilder b)
        {
            b.Prism(KitColor.Top, 0f, 1.21f, 0f, b.TorsoWidth, b.TorsoDepth, b.ChestWidth, b.TorsoDepth * 1.08f, 0.58f);
            b.Prism(KitColor.Top, 0f, 1.59f, -0.004f, b.ChestWidth, b.TorsoDepth * 1.08f, b.NeckRadius * 2f + 0.06f, b.TorsoDepth * 0.62f, 0.18f);
            b.BoxM(KitColor.Top, b.ArmX - 0.005f, 1.49f, 0f, b.ArmRadius * 2f + 0.035f, 0.07f, b.TorsoDepth * 0.92f);
            b.Box(KitColor.TopAccent, 0f, 1.235f, b.ChestFront + 0.004f, 0.03f, 0.5f, 0.012f);
            b.Box(KitColor.TopAccent, 0f, 1.688f, -0.022f, 0.145f, 0.045f, 0.032f);
            b.BoxM(KitColor.TopAccent, 0.062f, 1.652f, b.ChestFront * 0.64f + 0.014f, 0.075f, 0.05f, 0.022f, 0f, 0f, -20f);
            b.BoxM(KitColor.TopAccent, 0.125f, 1.585f, -0.004f, 0.1f, 0.016f, 0.05f, 0f, 0f, -8f);
            b.Box(KitColor.TopAccent, -0.095f, 1.392f, b.ChestFront + 0.006f, 0.036f, 0.044f, 0.012f);
            b.BoxM(KitColor.TopAccent, 0.1f, 1.3f, b.ChestFront + 0.004f, 0.075f, 0.045f, 0.01f);
            b.Box(KitColor.Top, 0f, 0.935f, 0f, b.TorsoWidth + 0.008f, 0.03f, b.TorsoDepth + 0.008f);
            // cuff (topAccent at elbow) is generated on the arm chain by AppendArm
        }

        private static void AddTopTankTop(KitBuilder b)
        {
            b.Prism(KitColor.Top, 0f, 1.17f, 0f, b.TorsoWidth + 0.004f, b.TorsoDepth + 0.006f, b.ChestWidth + 0.002f, b.TorsoDepth * 1.06f + 0.006f, 0.5f);
            b.Prism(KitColor.Skin, 0f, 1.59f, -0.004f, b.ChestWidth + 0.002f, b.TorsoDepth * 1.08f + 0.006f, b.NeckRadius * 2f + 0.06f, b.TorsoDepth * 0.62f + 0.006f, 0.18f);
            b.BoxM(KitColor.Top, 0.125f, 1.492f, 0f, 0.06f, 0.075f, b.TorsoDepth * 0.95f);
            b.Box(KitColor.TopAccent, 0f, 1.418f, b.ChestFront * 0.98f + 0.006f, 0.17f, 0.024f, 0.02f);
            b.Box(KitColor.Top, 0f, 0.935f, 0f, b.TorsoWidth + 0.006f, 0.03f, b.TorsoDepth + 0.006f);
        }

        private static void AddTopDenimJacket(KitBuilder b)
        {
            b.Prism(KitColor.Top, 0f, 1.195f, 0f, b.TorsoWidth + 0.03f, b.TorsoDepth + 0.03f, b.ChestWidth + 0.03f, b.TorsoDepth * 1.1f + 0.03f, 0.61f);
            b.Prism(KitColor.Top, 0f, 1.59f, -0.004f, b.ChestWidth + 0.02f, b.TorsoDepth * 1.08f + 0.02f, b.NeckRadius * 2f + 0.06f, b.TorsoDepth * 0.64f + 0.02f, 0.18f);
            b.BoxM(KitColor.Top, b.ArmX - 0.005f, 1.49f, 0f, b.ArmRadius * 2f + 0.035f, 0.07f, b.TorsoDepth * 0.92f);
            b.Box(KitColor.TopAccent, 0f, 1.24f, b.ChestFront + 0.034f, 0.1f, 0.5f, 0.014f);
            b.BoxM(KitColor.TopAccent, 0.072f, 1.47f, b.ChestFront + 0.04f, 0.06f, 0.16f, 0.024f, 0f, 0f, -12f);
            b.Box(KitColor.Top, 0f, 1.69f, -0.014f, 0.15f, 0.045f, 0.036f);
            b.BoxM(KitColor.TopAccent, 0.1f, 1.34f, b.ChestFront + 0.038f, 0.065f, 0.04f, 0.012f);
            b.Box(KitColor.DenimCuff, 0f, 0.925f, 0f, b.TorsoWidth + 0.038f, 0.035f, b.TorsoDepth + 0.04f);
            // cuff (topAccent at wrist) is generated on the arm chain by AppendArm
        }

        private static void AddApronCanvasApron(KitBuilder b)
        {
            b.Box(KitColor.Apron, 0f, 1.36f, b.ChestFront + 0.024f, 0.28f, 0.34f, 0.02f);
            b.Box(KitColor.Apron, 0f, 1.515f, b.ChestFront + 0.025f, 0.29f, 0.03f, 0.024f);
            b.Prism(KitColor.Apron, 0f, 0.87f, b.ChestFront + 0.05f, 0.3f, 0.022f, 0.28f, 0.022f, 0.64f);
            b.PrismM(KitColor.Apron, 0.185f, 0.87f, b.ChestFront + 0.033f, 0.085f, 0.022f, 0.075f, 0.022f, 0.64f, 0f, 18f, 0f);
            b.Box(KitColor.Apron, 0f, 1.02f, b.ChestFront + 0.066f, 0.22f, 0.17f, 0.014f);
            b.Box(KitColor.Apron, 0f, 1.095f, b.ChestFront + 0.067f, 0.22f, 0.03f, 0.016f);
            b.Box(KitColor.Apron, 0f, 1.02f, b.ChestFront + 0.074f, 0.012f, 0.17f, 0.018f);
            b.BoxM(KitColor.Apron, 0.105f, 1.6f, b.ChestFront * 0.42f + 0.02f, 0.04f, 0.25f, 0.02f, -32f, 0f, 0f);
            b.Box(KitColor.Apron, 0f, 1.69f, b.ChestFront * -0.62f - 0.01f, 0.25f, 0.035f, 0.02f);
            b.Box(KitColor.Apron, 0f, 1.17f, 0f, b.TorsoWidth + 0.05f, 0.042f, b.TorsoDepth * 1.08f + 0.06f);
            b.Box(KitColor.Apron, 0f, 1.16f, b.TorsoDepth * -0.54f - 0.03f, 0.07f, 0.07f, 0.032f);
            b.BoxM(KitColor.Apron, 0.032f, 1.065f, b.TorsoDepth * -0.54f - 0.032f, 0.032f, 0.17f, 0.016f, 0f, 0f, -8f);
        }

        private static void AddBottomJeans(KitBuilder b)
        {
            b.Prism(KitColor.Bottom, 0f, 0.87f, 0f, b.HipWidth * 0.96f, b.TorsoDepth * 0.9f, b.HipWidth, b.TorsoDepth * 0.94f, 0.22f);
            b.PrismM(KitColor.Bottom, b.LegX, 0.7f, 0f, b.LegRadius * 1.8f, b.LegRadius * 1.9f, b.LegRadius * 2.12f, b.LegRadius * 2.2f, 0.44f);
            b.PrismM(KitColor.Bottom, b.LegX, 0.31f, 0f, b.LegRadius * 1.44f, b.LegRadius * 1.56f, b.LegRadius * 1.8f, b.LegRadius * 1.9f, 0.34f);
            b.Box(KitColor.Shoes, 0f, 0.9f, 0f, b.HipWidth + 0.03f, 0.045f, b.TorsoDepth * 0.96f + 0.03f);
            b.Box(KitColor.Steel, 0f, 0.9f, b.TorsoDepth * 0.48f + 0.024f, 0.045f, 0.05f, 0.018f);
            b.BoxM(KitColor.DenimCuff, b.LegX, 0.185f, 0f, b.LegRadius * 1.96f + 0.03f, 0.055f, b.LegRadius * 2.06f + 0.035f);
            b.BoxM(KitColor.DenimPatch, b.LegX + 0.004f, 0.5f, b.LegRadius * 0.96f + 0.006f, 0.075f, 0.09f, 0.014f);
            b.BoxM(KitColor.DenimCuff, b.HipWidth * 0.3f, 0.86f, b.TorsoDepth * 0.48f + 0.012f, 0.055f, 0.05f, 0.012f);
        }

        private static void AddBottomTrousers(KitBuilder b)
        {
            b.Prism(KitColor.Bottom, 0f, 0.87f, 0f, b.HipWidth * 0.96f, b.TorsoDepth * 0.9f, b.HipWidth, b.TorsoDepth * 0.94f, 0.22f);
            b.PrismM(KitColor.Bottom, b.LegX, 0.7f, 0f, b.LegRadius * 1.8f, b.LegRadius * 1.9f, b.LegRadius * 2.12f, b.LegRadius * 2.2f, 0.44f);
            b.PrismM(KitColor.Bottom, b.LegX, 0.31f, 0f, b.LegRadius * 1.44f, b.LegRadius * 1.56f, b.LegRadius * 1.8f, b.LegRadius * 1.9f, 0.34f);
            b.Box(KitColor.Shoes, 0f, 0.9f, 0f, b.HipWidth + 0.03f, 0.045f, b.TorsoDepth * 0.96f + 0.03f);
            b.Box(KitColor.Steel, 0f, 0.9f, b.TorsoDepth * 0.48f + 0.024f, 0.045f, 0.05f, 0.018f);
            b.BoxM(KitColor.Bottom, b.LegX, 0.68f, b.LegRadius * 0.96f + 0.004f, 0.012f, 0.4f, 0.012f);
            b.BoxM(KitColor.Bottom, b.LegX, 0.165f, 0f, b.LegRadius * 1.84f + 0.02f, 0.035f, b.LegRadius * 1.94f + 0.025f);
            b.BoxM(KitColor.Bottom, b.HipWidth * 0.24f, 0.865f, b.TorsoDepth * -0.47f - 0.012f, 0.07f, 0.065f, 0.012f);
        }

        private static void AddBottomWorkPants(KitBuilder b)
        {
            b.Prism(KitColor.Bottom, 0f, 0.87f, 0f, b.HipWidth * 0.96f, b.TorsoDepth * 0.9f, b.HipWidth, b.TorsoDepth * 0.94f, 0.22f);
            b.PrismM(KitColor.Bottom, b.LegX, 0.7f, 0f, b.LegRadius * 1.8f, b.LegRadius * 1.9f, b.LegRadius * 2.12f, b.LegRadius * 2.2f, 0.44f);
            b.PrismM(KitColor.Bottom, b.LegX, 0.31f, 0f, b.LegRadius * 1.44f, b.LegRadius * 1.56f, b.LegRadius * 1.8f, b.LegRadius * 1.9f, 0.34f);
            b.Box(KitColor.Shoes, 0f, 0.9f, 0f, b.HipWidth + 0.03f, 0.045f, b.TorsoDepth * 0.96f + 0.03f);
            b.Box(KitColor.Steel, 0f, 0.9f, b.TorsoDepth * 0.48f + 0.024f, 0.045f, 0.05f, 0.018f);
            b.BoxM(KitColor.CanvasDouble, b.LegOuterX + 0.002f, 0.66f, 0f, 0.024f, 0.135f, 0.105f);
            b.BoxM(KitColor.CanvasDouble, b.LegX + 0.004f, 0.49f, b.LegRadius * 0.94f + 0.006f, 0.1f, 0.125f, 0.014f);
            b.BoxM(KitColor.Bottom, b.LegX, 0.165f, 0f, b.LegRadius * 1.9f + 0.025f, 0.04f, b.LegRadius * 2f + 0.03f);
        }

        private static void AddShoesWorkBoots(KitBuilder b)
        {
            b.BoxM(KitColor.Shoes, b.LegX, 0.115f, -0.005f, 0.115f, 0.17f, 0.15f);
            b.BoxM(KitColor.Shoes, b.LegX, 0.0625f, 0.115f, 0.12f, 0.085f, 0.16f);
            b.BoxM(KitColor.Shoes, b.LegX, 0.058f, 0.17f, 0.124f, 0.055f, 0.06f);
            b.BoxM(KitColor.Shoes, b.LegX, 0.195f, -0.005f, 0.128f, 0.045f, 0.165f);
            b.BoxM(KitColor.BootSole, b.LegX, 0.14f, 0.075f, 0.075f, 0.045f, 0.018f, 28f, 0f, 0f);
            b.BoxM(KitColor.BootSole, b.LegX, 0.016f, 0.05f, 0.13f, 0.032f, 0.3f);
            b.BoxM(KitColor.BootSole, b.LegX, 0.022f, -0.065f, 0.12f, 0.032f, 0.07f);
        }

        private static void AddShoesDressShoes(KitBuilder b)
        {
            b.BoxM(KitColor.Shoes, b.LegX, 0.062f, 0.045f, 0.098f, 0.07f, 0.2f);
            b.BoxM(KitColor.Shoes, b.LegX, 0.05f, 0.175f, 0.088f, 0.05f, 0.08f);
            b.BoxM(KitColor.Shoes, b.LegX, 0.088f, 0.095f, 0.1f, 0.016f, 0.028f);
            b.BoxM(KitColor.Shoes, b.LegX, 0.072f, -0.048f, 0.094f, 0.095f, 0.06f);
            b.BoxM(KitColor.BootSole, b.LegX, 0.011f, -0.05f, 0.078f, 0.022f, 0.055f);
            b.BoxM(KitColor.BootSole, b.LegX, 0.009f, 0.055f, 0.1f, 0.018f, 0.28f);
        }

        private static void AddShoesSneakers(KitBuilder b)
        {
            b.BoxM(KitColor.Shoes, b.LegX, 0.075f, 0.04f, 0.108f, 0.085f, 0.24f);
            b.BoxM(KitColor.Shoes, b.LegX, 0.13f, -0.02f, 0.112f, 0.055f, 0.115f);
            b.BoxM(KitColor.SneakerToe, b.LegX, 0.06f, 0.172f, 0.114f, 0.062f, 0.07f);
            b.BoxM(KitColor.SneakerToe, b.LegX, 0.125f, 0.085f, 0.06f, 0.05f, 0.03f);
            b.BoxM(KitColor.SneakerSole, b.LegX, 0.016f, 0.05f, 0.118f, 0.032f, 0.29f);
        }

        private static void AddAccessoryTie(KitBuilder b)
        {
            b.Box(KitColor.Accessory, 0f, 1.62f, b.ChestFront + 0.03f, 0.038f, 0.036f, 0.026f);
            b.Prism(KitColor.Accessory, 0f, 1.42f, b.ChestFront + 0.031f, 0.06f, 0.016f, 0.036f, 0.016f, 0.35f);
        }

        private static void AddAccessoryCrate(KitBuilder b)
        {
            b.Box(KitColor.CrateWood, 0f, 0.945f, 0.31f, 0.46f, 0.02f, 0.32f);
            b.BoxM(KitColor.CrateWood, 0.245f, 1.06f, 0.31f, 0.03f, 0.26f, 0.36f);
            b.Box(KitColor.CrateWood, 0f, 1f, 0.479f, 0.46f, 0.068f, 0.022f);
            b.Box(KitColor.CrateWood, 0f, 1.06f, 0.479f, 0.46f, 0.068f, 0.022f);
            b.Box(KitColor.CrateWood, 0f, 1.12f, 0.479f, 0.46f, 0.068f, 0.022f);
            b.Box(KitColor.CrateWood, 0f, 1f, 0.141f, 0.41f, 0.068f, 0.022f);
            b.Box(KitColor.CrateWood, 0f, 1.06f, 0.141f, 0.41f, 0.068f, 0.022f);
            b.Box(KitColor.CrateWood, 0f, 1.12f, 0.141f, 0.41f, 0.068f, 0.022f);
            b.Lathe(KitColor.BottleAmber, Bottle, -0.165f, 0.955f, 0.31f, 10);
            b.Box(KitColor.LabelCream, -0.165f, 1.03f, 0.31f, 0.064f, 0.075f, 0.084f);
            b.Ring(KitColor.BottleCap, -0.165f, 1.238f, 0.31f, 0.02f, 0.03f, 10);
            b.Lathe(KitColor.BottleAmber, Bottle, -0.055f, 0.955f, 0.31f, 10);
            b.Box(KitColor.LabelCream, -0.055f, 1.03f, 0.31f, 0.064f, 0.075f, 0.084f);
            b.Ring(KitColor.BottleCap, -0.055f, 1.238f, 0.31f, 0.02f, 0.03f, 10);
            b.Lathe(KitColor.BottleAmber, Bottle, 0.055f, 0.955f, 0.31f, 10);
            b.Box(KitColor.LabelCream, 0.055f, 1.03f, 0.31f, 0.064f, 0.075f, 0.084f);
            b.Ring(KitColor.BottleCap, 0.055f, 1.238f, 0.31f, 0.02f, 0.03f, 10);
            b.Lathe(KitColor.BottleAmber, Bottle, 0.165f, 0.955f, 0.31f, 10);
            b.Box(KitColor.LabelCream, 0.165f, 1.03f, 0.31f, 0.064f, 0.075f, 0.084f);
            b.Ring(KitColor.BottleCap, 0.165f, 1.238f, 0.31f, 0.02f, 0.03f, 10);
        }

        private static void AddAccessoryRadio(KitBuilder b)
        {
            b.Box(KitColor.Accessory, b.HipWidth * 0.5f + 0.07f, 1f, 0.085f, 0.055f, 0.125f, 0.032f, 0f, 0f, -8f);
            b.Box(KitColor.RadioGrille, b.HipWidth * 0.5f + 0.066f, 1.02f, 0.103f, 0.038f, 0.05f, 0.012f, 0f, 0f, -8f);
            b.Box(KitColor.RadioGrille, b.HipWidth * 0.5f + 0.078f, 1.042f, 0.102f, 0.018f, 0.018f, 0.018f, 0f, 0f, -8f);
            b.Capsule(KitColor.Accessory, b.HipWidth * 0.5f + 0.048f, 1.105f, 0.085f, 0.008f, 0.085f, 4);
        }

        private static void AddAccessoryHolster(KitBuilder b)
        {
            b.Box(KitColor.Accessory, b.HipWidth * 0.5f + 0.08f, 0.93f, 0.07f, 0.07f, 0.15f, 0.04f, 0f, 0f, -10f);
            b.Box(KitColor.Accessory, b.HipWidth * 0.5f + 0.075f, 1.01f, 0.07f, 0.085f, 0.034f, 0.05f, 0f, 0f, -10f);
            b.Box(KitColor.GunMetal, b.HipWidth * 0.5f + 0.092f, 1.06f, 0.058f, 0.036f, 0.08f, 0.048f, 0f, 0f, -20f);
            b.Box(KitColor.GunMetal, b.HipWidth * 0.5f + 0.078f, 1.095f, 0.045f, 0.022f, 0.022f, 0.03f, 0f, 0f, -20f);
        }

        private static void AddAccessoryGlasses(KitBuilder b)
        {
            b.BoxM(KitColor.LensGlass, 0.043f, 1.847f, 0.111f, 0.058f, 0.04f, 0.012f);
            b.BoxM(KitColor.Accessory, 0.073f, 1.852f, 0.052f, 0.01f, 0.01f, 0.115f);
            b.Box(KitColor.Accessory, 0f, 1.852f, 0.113f, 0.028f, 0.009f, 0.01f);
        }

        private static void AddAccessoryToolBelt(KitBuilder b)
        {
            b.Box(KitColor.Accessory, 0f, 0.975f, 0f, b.TorsoWidth + 0.04f, 0.055f, b.TorsoDepth * 1.08f + 0.045f);
            b.BoxM(KitColor.Accessory, 0.14f, 0.9f, b.TorsoDepth * 0.54f + 0.022f, 0.075f, 0.11f, 0.055f);
            b.Box(KitColor.Accessory, -0.03f, 0.915f, b.TorsoDepth * 0.54f + 0.022f, 0.085f, 0.09f, 0.05f);
            b.Box(KitColor.WoodHandle, 0.155f, 1.03f, b.TorsoDepth * 0.54f + 0.03f, 0.026f, 0.17f, 0.028f, 0f, 0f, -6f);
            b.Box(KitColor.Steel, 0.146f, 1.115f, b.TorsoDepth * 0.54f + 0.03f, 0.075f, 0.035f, 0.035f, 0f, 0f, -6f);
        }


        // ---------------------------------------------------------------------------------------------
        //  Build profiles, rotation helpers, colour order
        // ---------------------------------------------------------------------------------------------

        /// <summary>Build width bases (slim / average / burly; unknown ids fall back to average).</summary>
        public static BuildProfile Profile(string build)
        {
            switch (build)
            {
                case CharacterPartIds.BuildSlim:
                    return new BuildProfile
                    {
                        Name = CharacterPartIds.BuildSlim, WidthScale = 0.9f,
                        TorsoWidth = 0.36f, ChestWidth = 0.40f, TorsoDepth = 0.20f, HipWidth = 0.34f,
                        ShoulderSpan = 0.496f, ArmRadius = 0.048f, LegRadius = 0.060f, NeckRadius = 0.048f,
                        ArmX = 0.248f, ChestFront = 0.108f, LegX = 0.115f, LegOuterX = 0.175f
                    };
                case CharacterPartIds.BuildBurly:
                    return new BuildProfile
                    {
                        Name = CharacterPartIds.BuildBurly, WidthScale = 1.1f,
                        TorsoWidth = 0.46f, ChestWidth = 0.52f, TorsoDepth = 0.30f, HipWidth = 0.42f,
                        ShoulderSpan = 0.644f, ArmRadius = 0.062f, LegRadius = 0.077f, NeckRadius = 0.060f,
                        ArmX = 0.322f, ChestFront = 0.162f, LegX = 0.138f, LegOuterX = 0.215f
                    };
                default:
                    return new BuildProfile
                    {
                        Name = CharacterPartIds.BuildAverage, WidthScale = 1.0f,
                        TorsoWidth = 0.40f, ChestWidth = 0.45f, TorsoDepth = 0.23f, HipWidth = 0.38f,
                        ShoulderSpan = 0.558f, ArmRadius = 0.054f, LegRadius = 0.067f, NeckRadius = 0.054f,
                        ArmX = 0.279f, ChestFront = 0.1242f, LegX = 0.128f, LegOuterX = 0.195f
                    };
            }
        }

        /// <summary>Rotation used by the kit and the mesh builder: Unity Euler (z, then x, then y).</summary>
        public static void RotateEuler(float x, float y, float z, float rxDeg, float ryDeg, float rzDeg, out float ox, out float oy, out float oz)
        {
            double cz = Math.Cos(rzDeg * Deg2Rad), sz = Math.Sin(rzDeg * Deg2Rad);
            double x1 = x * cz - y * sz;
            double y1 = x * sz + y * cz;
            double z1 = z;
            double cx = Math.Cos(rxDeg * Deg2Rad), sx = Math.Sin(rxDeg * Deg2Rad);
            double y2 = y1 * cx - z1 * sx;
            double z2 = y1 * sx + z1 * cx;
            double x2 = x1;
            double cy = Math.Cos(ryDeg * Deg2Rad), sy = Math.Sin(ryDeg * Deg2Rad);
            double x3 = x2 * cy + z2 * sy;
            double z3 = -x2 * sy + z2 * cy;
            ox = (float)x3;
            oy = (float)y2;
            oz = (float)z3;
        }

        /// <summary>Euler angles that rotate local +Y onto direction (dx, dy, dz): RotX = acos(dy), RotY = atan2(dx, dz).</summary>
        public static void LookEuler(float dx, float dy, float dz, out float rotX, out float rotY)
        {
            rotX = 0f;
            rotY = 0f;
            float len = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (len < 1e-6f) return;
            float ux = dx / len, uy = dy / len, uz = dz / len;
            if (uy > 0.99999f) { rotX = 0f; rotY = 0f; return; }
            if (uy < -0.99999f) { rotX = 180f; rotY = 0f; return; }
            rotX = (float)(Math.Acos(uy) / Deg2Rad);
            rotY = (float)(Math.Atan2(ux, uz) / Deg2Rad);
        }

        /// <summary>Distinct KitColors used by <paramref name="pieces"/>, ascending (the submesh order of the mesh).</summary>
        public static KitColor[] UsedColors(List<PartPiece> pieces)
        {
            bool[] used = new bool[KitColors.Count];
            if (pieces != null)
            {
                for (int i = 0; i < pieces.Count; i++)
                {
                    int c = (int)pieces[i].Color;
                    if (c >= 0 && c < used.Length) used[c] = true;
                }
            }
            int n = 0;
            for (int i = 0; i < used.Length; i++) if (used[i]) n++;
            KitColor[] result = new KitColor[n];
            int k = 0;
            for (int i = 0; i < used.Length; i++) if (used[i]) result[k++] = (KitColor)i;
            return result;
        }

        /// <summary>Pose row: crate accessory holds a crate, Randy crosses his arms, everyone else hangs arms at the sides.</summary>
        public static string ArmPoseFor(CharacterRecipe recipe)
        {
            if (recipe.Accessory == CharacterPartIds.AccessoryCrate) return "crate";
            if (recipe.Archetype == CharacterArchetype.Randy) return "crossed";
            return "down";
        }

        // ---------------------------------------------------------------------------------------------
        //  Public entry point
        // ---------------------------------------------------------------------------------------------

        /// <summary>Builds the full ordered piece list (base + all slot parts, body + head) for a recipe.</summary>
        public static List<PartPiece> Build(CharacterRecipe recipe)
        {
            if (recipe == null) throw new ArgumentNullException("recipe");
            KitBuilder b = new KitBuilder();
            BuildProfile bp = Profile(recipe.Build);
            float s = recipe.HeightScale > 0f ? recipe.HeightScale : 1f;
            b.S = s;
            b.TorsoWidth = bp.TorsoWidth; b.ChestWidth = bp.ChestWidth; b.TorsoDepth = bp.TorsoDepth; b.HipWidth = bp.HipWidth;
            b.ArmRadius = bp.ArmRadius; b.LegRadius = bp.LegRadius; b.NeckRadius = bp.NeckRadius;
            b.ArmX = bp.ArmX; b.ChestFront = bp.ChestFront; b.LegX = bp.LegX; b.LegOuterX = bp.LegOuterX;

            b.Group = MeshGroup.Body;
            AppendBase(b, recipe);

            // --- Head group: head, hair, facial hair, hat, glasses (the "Head" child mesh) ---
            b.Group = MeshGroup.Head;
            switch (recipe.Head)
            {
                case CharacterPartIds.HeadLong: AddHeadLong(b); break;
                case CharacterPartIds.HeadSquare: AddHeadSquare(b); break;
                case CharacterPartIds.HeadSoft: AddHeadSoft(b); break;
                default: AddHeadRound(b); break;
            }
            switch (recipe.Hair)
            {
                case CharacterPartIds.HairBaldThin: AddHairBaldThin(b); break;
                case CharacterPartIds.HairParted: AddHairParted(b); break;
                case CharacterPartIds.HairBun: AddHairBun(b); break;
                case CharacterPartIds.HairPonytail: AddHairPonytail(b); break;
                case CharacterPartIds.HairCurly: AddHairCurly(b); break;
                case CharacterPartIds.HairGreyShort: AddHairGreyShort(b); break;
                case CharacterPartIds.HairMop: AddHairMop(b); break;
                default: AddHairShort(b); break;
            }
            switch (recipe.FacialHair)
            {
                case CharacterPartIds.FacialHairMoustache: AddFacialMoustache(b); break;
                case CharacterPartIds.FacialHairFullGrey: AddFacialFullGrey(b); break;
                case CharacterPartIds.FacialHairStubble: AddFacialStubble(b); break;
            }
            switch (recipe.Hat)
            {
                case CharacterPartIds.HatTruckerCap: AddHatTruckerCap(b); break;
                case CharacterPartIds.HatFedora: AddHatFedora(b); break;
                case CharacterPartIds.HatHardHat: AddHatHardHat(b); break;
                case CharacterPartIds.HatCopCap: AddHatCopCap(b); break;
            }
            if (recipe.Accessory == CharacterPartIds.AccessoryGlasses) AddAccessoryGlasses(b);

            // --- Body parts ---
            b.Group = MeshGroup.Body;
            switch (recipe.Top)
            {
                case CharacterPartIds.TopPlaidFlannel: AddTopPlaidFlannel(b); break;
                case CharacterPartIds.TopSuit: AddTopSuit(b); break;
                case CharacterPartIds.TopCopUniform: AddTopCopUniform(b); break;
                case CharacterPartIds.TopTankTop: AddTopTankTop(b); break;
                case CharacterPartIds.TopDenimJacket: AddTopDenimJacket(b); break;
                default: AddTopShirt(b); break;
            }
            if (recipe.Apron == CharacterPartIds.ApronCanvas) AddApronCanvasApron(b);
            switch (recipe.Bottom)
            {
                case CharacterPartIds.BottomJeans: AddBottomJeans(b); break;
                case CharacterPartIds.BottomWorkPants: AddBottomWorkPants(b); break;
                default: AddBottomTrousers(b); break;
            }
            switch (recipe.Shoes)
            {
                case CharacterPartIds.ShoesDressShoes: AddShoesDressShoes(b); break;
                case CharacterPartIds.ShoesSneakers: AddShoesSneakers(b); break;
                default: AddShoesWorkBoots(b); break;
            }
            switch (recipe.Accessory)
            {
                case CharacterPartIds.AccessoryTie: AddAccessoryTie(b); break;
                case CharacterPartIds.AccessoryCrate: AddAccessoryCrate(b); break;
                case CharacterPartIds.AccessoryRadio: AddAccessoryRadio(b); break;
                case CharacterPartIds.AccessoryHolster: AddAccessoryHolster(b); break;
                case CharacterPartIds.AccessoryToolBelt: AddAccessoryToolBelt(b); break;
            }

            // --- Visual details (CharacterRecipe.Details, docs/art/characters/details.md) ---
            // Additive primitives appended after the ten slot parts; empty Details = nothing (pre-detail mesh).
            b.Group = MeshGroup.Body;
            AppendDetails(b, recipe);
            return b.Parts;
        }

        // ---------------------------------------------------------------------------------------------
        //  Visual details (docs/art/characters/details.md): accessory primitives appended after the
        //  ten slot parts. The builders live in CharacterDetailKit (shared with the imported-model
        //  overlay, CharacterDetailOverlay); this method supplies the procedural kit frame
        //  (DetailFrame.ForKit) and appends the pieces to the kit's part list. Pieces of the Head group
        //  (earrings, beanie) are emitted in kit final space and land in the "Head" child mesh via
        //  BuildHead's pivot shift. With Details empty (or nothing applicable) nothing is appended and
        //  the mesh and piece list equal the slot-part kit output exactly (no extra pieces).
        // ---------------------------------------------------------------------------------------------

        private static void AppendDetails(KitBuilder b, CharacterRecipe recipe)
        {
            string[] ids = CharacterDetails.Parse(recipe.Details);
            if (ids.Length == 0) return;
            DetailFrame frame = DetailFrame.ForKit(recipe, b.S, b.TorsoWidth, b.TorsoDepth, b.HipWidth, b.ChestFront,
                b.NeckRadius, b.ArmX, b.ArmRadius, recipe.Head);
            DetailWriter writer = new DetailWriter(b.Parts);
            for (int i = 0; i < ids.Length; i++)
            {
                string id = ids[i];
                if (!CharacterDetails.IsApplicable(recipe, id)) continue;
                CharacterDetailKit.Emit(id, frame, recipe, writer);
            }
            b.Group = MeshGroup.Body;
        }

        // ---------------------------------------------------------------------------------------------
        //  Base body: neck, 4 arm capsules + elbow blobs + cuffs, 2 hands (3 boxes each)
        // ---------------------------------------------------------------------------------------------

        private struct SleeveStyle
        {
            public KitColor Upper;
            public KitColor Fore;
            public float UpperAdd;
            public float ForeAdd;
            public float ForeSplit;   // rolled: fraction of the forearm still covered by the sleeve (then skin)
            public string CuffAt;     // null | "elbow" | "foreFrac" | "wrist"
            public float CuffWidth;   // reference metres
            public float CuffAdd;     // final metres
        }

        /// <summary>Sleeve style table (modular-kit.json sleeveStyles) chosen by the top part.</summary>
        private static SleeveStyle SleeveFor(string top)
        {
            switch (top)
            {
                case CharacterPartIds.TopTankTop:
                    return new SleeveStyle { Upper = KitColor.Skin, Fore = KitColor.Skin, CuffAt = null };
                case CharacterPartIds.TopSuit:
                    return new SleeveStyle { Upper = KitColor.Top, Fore = KitColor.Top, UpperAdd = 0.018f, ForeAdd = 0.015f, CuffAt = "wrist", CuffWidth = 0.035f, CuffAdd = 0.022f };
                case CharacterPartIds.TopDenimJacket:
                    return new SleeveStyle { Upper = KitColor.Top, Fore = KitColor.Top, UpperAdd = 0.018f, ForeAdd = 0.015f, CuffAt = "wrist", CuffWidth = 0.035f, CuffAdd = 0.022f };
                case CharacterPartIds.TopCopUniform:
                    return new SleeveStyle { Upper = KitColor.Top, Fore = KitColor.Skin, UpperAdd = 0.018f, ForeAdd = 0.0f, CuffAt = "elbow", CuffWidth = 0.035f, CuffAdd = 0.026f };
                case CharacterPartIds.TopPlaidFlannel:
                    return new SleeveStyle { Upper = KitColor.Top, Fore = KitColor.Top, UpperAdd = 0.018f, ForeAdd = 0.016f, ForeSplit = 0.46f, CuffAt = "foreFrac", CuffWidth = 0.05f, CuffAdd = 0.03f };
                default: // shirt
                    return new SleeveStyle { Upper = KitColor.Top, Fore = KitColor.Top, UpperAdd = 0.018f, ForeAdd = 0.016f, ForeSplit = 0.46f, CuffAt = "foreFrac", CuffWidth = 0.05f, CuffAdd = 0.03f };
            }
        }

        private static void AppendBase(KitBuilder b, CharacterRecipe recipe)
        {
            // neck column y 1.61..1.77 (reference metres), hidden inside the head above the chin
            b.Prism(KitColor.Skin, 0f, 1.69f, 0f, b.NeckRadius * 2f, b.NeckRadius * 1.9f, b.NeckRadius * 1.84f, b.NeckRadius * 1.8f, 0.16f);

            SleeveStyle style = SleeveFor(recipe.Top);
            string pose = ArmPoseFor(recipe);
            float ax = b.ArmX;
            float cf = b.ChestFront;

            if (pose == "crossed")
            {
                // Randy at rest: forearms folded across the chest (R inner layer, L outer layer)
                AppendArm(b, style,
                    ax * 0.7f - 0.01f, 1.455f, 0.01f, ax + 0.05f, 1.25f, cf + 0.065f,
                    -ax + 0.10f, 1.30f, cf + 0.085f, -ax + 0.118f, 1.30f, cf + 0.085f, 0f, 90f, 90f);
                AppendArm(b, style,
                    -ax * 0.7f + 0.01f, 1.455f, 0.01f, -ax - 0.05f, 1.25f, cf + 0.15f,
                    ax + 0.085f, 1.225f, cf + 0.15f, ax + 0.105f, 1.225f, cf + 0.15f, 0f, -90f, 90f);
            }
            else if (pose == "crate")
            {
                // Darlene carrying the crate: hands grip the crate end panels at x = +-0.29, z = 0.345
                AppendArm(b, style,
                    ax * 0.7f - 0.01f, 1.46f, 0.01f, ax + 0.03f, 1.17f, 0.07f,
                    0.285f, 1.12f, 0.33f, 0.29f, 1.115f, 0.345f, 90f, 90f, 0f);
                AppendArm(b, style,
                    -ax * 0.7f + 0.01f, 1.46f, 0.01f, -ax - 0.03f, 1.17f, 0.07f,
                    -0.285f, 1.12f, 0.33f, -0.29f, 1.115f, 0.345f, 90f, -90f, 0f);
            }
            else
            {
                // default idle: slight A-pose, soft forward elbow bend
                AppendArm(b, style,
                    ax * 0.72f - 0.01f, 1.465f, 0.005f, ax + 0.02f, 1.165f, 0.02f,
                    ax + 0.035f, 0.885f, 0.065f, ax + 0.035f, 0.825f, 0.075f, 0f, 0f, 0f);
                AppendArm(b, style,
                    -ax * 0.72f + 0.01f, 1.465f, 0.005f, -ax - 0.02f, 1.165f, 0.02f,
                    -ax - 0.035f, 0.885f, 0.065f, -ax - 0.035f, 0.825f, 0.075f, 0f, 0f, 0f);
            }
        }

        /// <summary>One arm: upper capsule, elbow blob, forearm (full or rolled split), cuff ring, hand.</summary>
        private static void AppendArm(KitBuilder b, SleeveStyle style,
            float sx, float sy, float sz, float ex, float ey, float ez,
            float wx, float wy, float wz, float hx, float hy, float hz, float hrx, float hry, float hrz)
        {
            float s = b.S;
            float armR = b.ArmRadius;
            float sX = sx, sY = sy * s, sZ = sz;
            float eX = ex, eY = ey * s, eZ = ez;
            float wX = wx, wY = wy * s, wZ = wz;

            // upper arm capsule (r0 = armRadius, r1 = 0.9 * armRadius, + sleeve radiusAdd)
            AddCapsuleSegment(b, style.Upper, sX, sY, sZ, eX, eY, eZ, armR + style.UpperAdd, armR * 0.9f + style.UpperAdd, ArmSides);

            // elbow joint blob (lathe seg 6, radius scaled by armRadius / 0.054)
            float blobScale = armR / 0.054f;
            b.LatheScaled(style.Upper, ElbowBlob, eX, ey - 0.02f, eZ, 10, blobScale, blobScale);

            float fdx = wX - eX, fdy = wY - eY, fdz = wZ - eZ;

            if (style.ForeSplit > 0f)
            {
                // rolled sleeve: cloth from the elbow to ForeSplit down the forearm, then bare skin
                float f = style.ForeSplit;
                float mX = eX + fdx * f, mY = eY + fdy * f, mZ = eZ + fdz * f;
                float midR = armR * (0.88f + (0.72f - 0.88f) * f);
                AddCapsuleSegment(b, style.Fore, eX, eY, eZ, mX, mY, mZ, armR * 0.88f + style.ForeAdd, midR + style.ForeAdd, ArmSides);
                AddCapsuleSegment(b, KitColor.Skin, mX, mY, mZ, wX, wY, wZ, midR, armR * 0.72f, ArmSides);
                if (style.CuffAt == "foreFrac")
                {
                    AddCuffBox(b, mX, mY, mZ, fdx, fdy, fdz, midR + style.ForeAdd + style.CuffAdd, style.CuffWidth);
                }
            }
            else
            {
                AddCapsuleSegment(b, style.Fore, eX, eY, eZ, wX, wY, wZ, armR * 0.88f + style.ForeAdd, armR * 0.72f + style.ForeAdd, ArmSides);
                if (style.CuffAt == "elbow")
                {
                    AddCuffBox(b, eX, eY, eZ, fdx, fdy, fdz, armR * 0.88f + style.ForeAdd + style.CuffAdd, style.CuffWidth);
                }
                else if (style.CuffAt == "wrist")
                {
                    AddCuffBox(b, wX, wY, wZ, fdx, fdy, fdz, armR * 0.72f + style.ForeAdd + style.CuffAdd, style.CuffWidth);
                }
            }

            AppendHand(b, hx, hy * s, hz, hrx, hry, hrz);
        }

        /// <summary>Tapered capsule from A to B (final-space endpoints), radius rA at A and rB at B.</summary>
        private static void AddCapsuleSegment(KitBuilder b, KitColor color, float ax, float ay, float az, float bx, float by, float bz, float rA, float rB, int sides)
        {
            float dx = bx - ax, dy = by - ay, dz = bz - az;
            float len = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            float rotX, rotY;
            LookEuler(dx, dy, dz, out rotX, out rotY);
            PartPiece p = new PartPiece();
            p.Kind = PrimitiveKind.Capsule;
            p.Color = color;
            p.Group = b.Group;
            p.X = (ax + bx) * 0.5f; p.Y = (ay + by) * 0.5f; p.Z = (az + bz) * 0.5f;
            p.RotX = rotX; p.RotY = rotY; p.RotZ = 0f;
            p.SizeX = rA; p.SizeY = len; p.SizeZ = rB;
            p.Sides = sides;
            p.TopScaleX = 1f; p.TopScaleZ = 1f;
            b.Parts.Add(p);
        }

        /// <summary>Cuff: short box band around the arm, oriented along (dx, dy, dz).</summary>
        private static void AddCuffBox(KitBuilder b, float cx, float cy, float cz, float dx, float dy, float dz, float radius, float widthRef)
        {
            float rotX, rotY;
            LookEuler(dx, dy, dz, out rotX, out rotY);
            b.BoxF(KitColor.TopAccent, cx, cy, cz, 2f * radius, widthRef * b.S, 2f * radius, rotX, rotY, 0f);
        }

        /// <summary>Hand: mitten block + thumb (inward side) + knuckle ridge, placed at pose.hand.pos with pose.hand.rot.</summary>
        private static void AppendHand(KitBuilder b, float x, float y, float z, float rx, float ry, float rz)
        {
            b.BoxF(KitColor.Skin, x, y, z, 0.075f, 0.105f * b.S, 0.046f, rx, ry, rz);
            float thumbX = x >= 0f ? -0.048f : 0.048f;
            AddChildBox(b, KitColor.Skin, x, y, z, rx, ry, rz, thumbX, 0f, 0.012f, 0.028f, 0.05f * b.S, 0.03f);
            AddChildBox(b, KitColor.Skin, x, y, z, rx, ry, rz, 0f, -0.045f, 0.018f, 0.052f, 0.03f * b.S, 0.032f);
        }

        /// <summary>Box at an offset expressed in the local frame of a rotated parent.</summary>
        private static void AddChildBox(KitBuilder b, KitColor color, float cx, float cy, float cz, float rx, float ry, float rz, float ox, float oy, float oz, float sx, float sy, float sz)
        {
            float wx, wy, wz;
            RotateEuler(ox, oy, oz, rx, ry, rz, out wx, out wy, out wz);
            b.BoxF(color, cx + wx, cy + wy, cz + wz, sx, sy, sz, rx, ry, rz);
        }

        // ---------------------------------------------------------------------------------------------
        //  Kit builder: accumulates PartPiece rows; converts reference-metre verticals to final metres
        // ---------------------------------------------------------------------------------------------

        private sealed class KitBuilder
        {
            public readonly List<PartPiece> Parts = new List<PartPiece>(360);
            public MeshGroup Group = MeshGroup.Body;
            public float S;   // HeightScale = heightMeters / 1.98 (vertical reference -> final metres)
            public float TorsoWidth, ChestWidth, TorsoDepth, HipWidth, ArmRadius, LegRadius, NeckRadius;
            public float ArmX, ChestFront, LegX, LegOuterX;

            // ---- Box: x/z and sizes 0/2 final metres; y position and size[1] reference metres ----
            public void Box(KitColor color, float x, float yRef, float z, float sx, float syRef, float sz, float rx = 0f, float ry = 0f, float rz = 0f)
            {
                BoxF(color, x, yRef * S, z, sx, syRef * S, sz, rx, ry, rz);
            }

            public void BoxF(KitColor color, float x, float y, float z, float sx, float sy, float sz, float rx = 0f, float ry = 0f, float rz = 0f)
            {
                PartPiece p = new PartPiece();
                p.Kind = PrimitiveKind.Box;
                p.Color = color;
                p.Group = Group;
                p.X = x; p.Y = y; p.Z = z;
                p.SizeX = sx; p.SizeY = sy; p.SizeZ = sz;
                p.RotX = rx; p.RotY = ry; p.RotZ = rz;
                p.TopScaleX = 1f; p.TopScaleZ = 1f;
                Parts.Add(p);
            }

            public void BoxM(KitColor color, float x, float yRef, float z, float sx, float syRef, float sz, float rx = 0f, float ry = 0f, float rz = 0f)
            {
                Box(color, x, yRef, z, sx, syRef, sz, rx, ry, rz);
                Box(color, -x, yRef, z, sx, syRef, sz, rx, -ry, -rz);
            }

            // ---- Prism: bottom/top x/z final metres, h reference metres ----
            public void Prism(KitColor color, float x, float yRef, float z, float bottomX, float bottomZ, float topX, float topZ, float hRef, float rx = 0f, float ry = 0f, float rz = 0f)
            {
                PartPiece p = new PartPiece();
                p.Kind = PrimitiveKind.TaperedPrism;
                p.Color = color;
                p.Group = Group;
                p.X = x; p.Y = yRef * S; p.Z = z;
                p.SizeX = bottomX; p.SizeZ = bottomZ; p.SizeY = hRef * S;
                p.TopScaleX = topX / bottomX; p.TopScaleZ = topZ / bottomZ;
                p.RotX = rx; p.RotY = ry; p.RotZ = rz;
                Parts.Add(p);
            }

            public void PrismM(KitColor color, float x, float yRef, float z, float bottomX, float bottomZ, float topX, float topZ, float hRef, float rx = 0f, float ry = 0f, float rz = 0f)
            {
                Prism(color, x, yRef, z, bottomX, bottomZ, topX, topZ, hRef, rx, ry, rz);
                Prism(color, -x, yRef, z, bottomX, bottomZ, topX, topZ, hRef, rx, -ry, -rz);
            }

            // ---- Ring: open cylinder band, radius final metres, h reference metres ----
            public void Ring(KitColor color, float x, float yRef, float z, float radius, float hRef, int sides)
            {
                PartPiece p = new PartPiece();
                p.Kind = PrimitiveKind.Ring;
                p.Color = color;
                p.Group = Group;
                p.X = x; p.Y = yRef * S; p.Z = z;
                p.SizeX = radius; p.SizeY = hRef * S;
                p.Sides = sides;
                p.TopScaleX = 1f; p.TopScaleZ = 1f;
                Parts.Add(p);
            }

            // ---- Capsule (axis-aligned): radius final metres, len reference metres ----
            public void Capsule(KitColor color, float x, float yRef, float z, float radius, float lenRef, int sides)
            {
                PartPiece p = new PartPiece();
                p.Kind = PrimitiveKind.Capsule;
                p.Color = color;
                p.Group = Group;
                p.X = x; p.Y = yRef * S; p.Z = z;
                p.SizeX = radius; p.SizeY = lenRef * S; p.SizeZ = radius;
                p.Sides = sides;
                p.TopScaleX = 1f; p.TopScaleZ = 1f;
                Parts.Add(p);
            }

            // ---- Lathe: bottom-centre; profile radii final metres, profile y reference metres ----
            public void Lathe(KitColor color, int profile, float x, float yRef, float z, int sides, float zScale = 1f)
            {
                LatheScaled(color, profile, x, yRef, z, sides, 1f, zScale);
            }

            public void LatheM(KitColor color, int profile, float x, float yRef, float z, int sides, float zScale = 1f)
            {
                LatheScaled(color, profile, x, yRef, z, sides, 1f, zScale);
                LatheScaled(color, profile, -x, yRef, z, sides, 1f, zScale);
            }

            public void LatheScaled(KitColor color, int profile, float x, float yRef, float z, int sides, float radiusScale, float zScale)
            {
                PartPiece p = new PartPiece();
                p.Kind = PrimitiveKind.Lathe;
                p.Color = color;
                p.Group = Group;
                p.X = x; p.Y = yRef * S; p.Z = z;
                p.Profile = profile;
                p.Sides = sides;
                p.SizeX = radiusScale; p.SizeY = S; p.SizeZ = zScale;
                p.TopScaleX = 1f; p.TopScaleZ = 1f;
                Parts.Add(p);
            }
        }
    }
}
