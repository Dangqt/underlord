using System;

namespace Underlord.Gameplay
{
    /// <summary>Primitive kinds the runtime bottle rig is built from (mirrors UnityEngine.PrimitiveType without the engine type).</summary>
    public enum RigPrimitive
    {
        Cube = 0,
        Sphere = 1,
        Cylinder = 2
    }

    /// <summary>
    /// One primitive of the runtime first-person bottle rig (MixViewmodel builds it when no
    /// bottleRoot is wired in the scene). Positions are local to the bottle root, whose pivot is
    /// the bottle BASE (so the pour tilt/sake burst rotate around the hand). Unity primitives:
    /// Cylinder = 2 units tall x 1 unit diameter at scale 1, Sphere = 1 unit diameter, Cube = 1 unit.
    /// </summary>
    public struct RigPartSpec
    {
        public string Name;
        public RigPrimitive Primitive;
        public float X, Y, Z;
        public float SX, SY, SZ;
        public string MaterialKey;

        public RigPartSpec(string name, RigPrimitive primitive, float x, float y, float z, float sx, float sy, float sz, string materialKey)
        {
            Name = name;
            Primitive = primitive;
            X = x; Y = y; Z = z;
            SX = sx; SY = sy; SZ = sz;
            MaterialKey = materialKey;
        }
    }

    /// <summary>One runtime-created material of the bottle rig (URP Lit / Standard input values).</summary>
    public struct RigMaterialSpec
    {
        public string Key;
        public string Hex;
        public float R, G, B, A;
        public float Metallic;
        public float Smoothness;
        /// <summary>Best-effort URP transparent surface (glass body); falls back to opaque when the shader has no surface properties.</summary>
        public bool Transparent;
        /// <summary>Enable the _EMISSION keyword at creation so the MaterialPropertyBlock _EmissionColor drives the Perfect-tier glow.</summary>
        public bool Emissive;
    }

    /// <summary>
    /// Pure specification of the runtime first-person bottle rig that MixViewmodel builds when the
    /// scene wires no bottleRoot (SceneWiringBuilder only assigns station / cameraRoot / audioSource
    /// / clips). No UnityEngine types here so the numbers are unit-testable:
    ///
    ///   BottleRoot  (child of the viewmodel transform = camera space: +X right, +Y up, +Z forward)
    ///     at (0.30, -0.26, 0.58) rotated (0, -18, 8), uniform scale RootScale 0.80 — lower-right of
    ///     the view, ~0.58 m from the lens, pivot at the bottle base so the tilt / burst / sway
    ///     rotate around the hand. Only shown while the minigame window is open (MixViewmodel hides
    ///     the rig / renderers / light completely when the window is closed and after the lower slide).
    ///     Bottle_Body      cylinder 0.075 dia x 0.22 tall   glass (dark green-brown, 0.15 metallic, 0.65 smooth)
    ///     Bottle_Shoulder  cylinder 0.052 dia x 0.045       glass (tapered shoulder on top of the body)
    ///     Bottle_Neck      cylinder 0.032 dia x 0.07        glass (above the shoulder)
    ///     Bottle_Cap       cylinder 0.038 dia x 0.022       cap (dark #17130F)
    ///     Bottle_Liquid    cylinder 0.062 dia x 0.15        liquid (amber #D98C33) inside the body, 12 mm off the base
    ///     Bottle_Label     cube 0.050 x 0.062 x 0.004       label (cream #E8E0D1) on the camera-facing (-Z) face
    ///     Bottle_Glow      sphere 0.040 dia                 glow (#FFD27A, emissive) beside the liquid — shown for Solid / Perfect
    ///     BottleQualityLight (Point, range 0.9, intensity 0.8, shadows None, warm) at the liquid height —
    ///                        assigned to MixViewmodel.qualityLight when none is wired, so the tier light
    ///                        scale (Flat 0.85 / Solid 1.0 + 0.15 / Perfect 1.10 + 0.55) actually runs.
    ///
    /// Vertical stack (metres from the base): body 0..0.22, shoulder 0.22..0.265, neck 0.265..0.335,
    /// cap 0.335..0.357; liquid 0.012..0.162 (inside the body); label 0.064..0.126 at z -0.040
    /// (body radius 0.0375, so the label is proud of the surface); glow at (0, 0.105, -0.030)
    /// right of the label (label spans x -0.025..0.025, glow x 0.028..0.068).
    /// </summary>
    public static class MixBottleRig
    {
        public const string RootName = "BottleRoot";
        public const string BodyName = "Bottle_Body";
        public const string ShoulderName = "Bottle_Shoulder";
        public const string NeckName = "Bottle_Neck";
        public const string CapName = "Bottle_Cap";
        public const string LiquidName = "Bottle_Liquid";
        public const string LabelName = "Bottle_Label";
        public const string GlowName = "Bottle_Glow";
        public const string LightName = "BottleQualityLight";
        public const string MaterialPrefix = "MixBottleRig_";

        // material keys
        public const string MatGlass = "glass";
        public const string MatCap = "cap";
        public const string MatLiquid = "liquid";
        public const string MatLabel = "label";
        public const string MatGlow = "glow";

        // root placement relative to the viewmodel transform (camera space)
        public const float RootX = 0.30f;
        public const float RootY = -0.26f;
        public const float RootZ = 0.58f;
        public const float RootPitchDegrees = 0f;
        public const float RootYawDegrees = -18f;
        public const float RootRollDegrees = 8f;

        /// <summary>Uniform scale applied to the bottle root: the 0.357 m stack reads as 0.286 m at 0.58 m
        /// (about half the view height at focused FOV 52, a third at FOV 60-85) instead of dominating the frame.</summary>
        public const float RootScale = 0.80f;

        /// <summary>
        /// Most the rig may be raised when lowered out of frame (metres, negative = down). MixViewmodel
        /// clamps the serialized hiddenOffset.y to at most this, so a closed window always slides the
        /// bottle fully below the view even at the widest settings FOV (110). Check with LoweredOutOfView:
        /// top of the scaled bottle = RootY + drop + ScaledHeight = -0.9244 m, below the bottom edge of the
        /// view at 0.58 m for FOV 60 (-0.335), 80 (-0.487), 85 (-0.531) and 110 (-0.828). 0.58 m * tan(fov/2).</summary>
        public const float MinHiddenOffsetY = -0.95f;

        // bottle dimensions (metres)
        public const float BodyDiameter = 0.075f;
        public const float BodyHeight = 0.22f;
        public const float ShoulderDiameter = 0.052f;
        public const float ShoulderHeight = 0.045f;
        public const float NeckDiameter = 0.032f;
        public const float NeckHeight = 0.07f;
        public const float CapDiameter = 0.038f;
        public const float CapHeight = 0.022f;
        public const float LiquidDiameter = 0.062f;
        public const float LiquidHeight = 0.15f;
        public const float LiquidBottom = 0.012f;
        public const float LabelWidth = 0.050f;
        public const float LabelHeight = 0.062f;
        public const float LabelThickness = 0.004f;
        public const float LabelHeightFromBase = 0.095f;   // label centre Y
        public const float LabelFrontZ = -0.040f;          // centre Z (front face toward the camera)
        public const float GlowDiameter = 0.040f;
        public const float GlowX = 0.048f;
        public const float GlowY = 0.105f;
        public const float GlowZ = -0.030f;

        // quality light (child of the bottle root, at the liquid)
        public const float LightX = 0f;
        public const float LightY = 0.11f;
        public const float LightZ = -0.04f;
        public const float LightRange = 0.9f;
        public const float LightIntensity = 0.8f;

        /// <summary>Derived Y positions (metres from the bottle base).</summary>
        public const float BodyCenterY = BodyHeight * 0.5f;                                        // 0.11
        public const float ShoulderBottomY = BodyHeight;                                           // 0.22
        public const float ShoulderCenterY = ShoulderBottomY + ShoulderHeight * 0.5f;              // 0.2425
        public const float NeckBottomY = ShoulderBottomY + ShoulderHeight;                         // 0.265
        public const float NeckCenterY = NeckBottomY + NeckHeight * 0.5f;                          // 0.30
        public const float CapBottomY = NeckBottomY + NeckHeight;                                  // 0.335
        public const float CapCenterY = CapBottomY + CapHeight * 0.5f;                             // 0.346
        public const float TotalHeight = CapBottomY + CapHeight;                                   // 0.357
        public const float LiquidCenterY = LiquidBottom + LiquidHeight * 0.5f;                     // 0.087

        /// <summary>Height of the scaled bottle (TotalHeight * RootScale = 0.2856 m).</summary>
        public static float ScaledHeight { get { return TotalHeight * RootScale; } }

        /// <summary>World-camera-space Y of the bottle top when the root is lowered by <paramref name="dropMeters"/> (negative = down).</summary>
        public static float HiddenTopY(float dropMeters)
        {
            return RootY + dropMeters + ScaledHeight;
        }

        /// <summary>Half the vertical view height at <paramref name="depth"/> metres for a vertical field of view (Unity FOV is vertical; aspect does not change it).</summary>
        public static float HalfViewHeight(float depth, float fovDegrees)
        {
            if (depth <= 0f || fovDegrees <= 0f || fovDegrees >= 179f) return 0f;
            return (float)(depth * Math.Tan(fovDegrees * 0.5 * Math.PI / 180.0));
        }

        /// <summary>
        /// True when a bottle lowered by <paramref name="dropMeters"/> (negative = down) at RootZ from the
        /// lens sits fully below the vertical view at <paramref name="fovDegrees"/> with a safety margin.
        /// The old default drop (-0.30 m) fails at FOV 60 (top -0.2744 vs bottom edge -0.335); MinHiddenOffsetY
        /// (-0.95 m) passes for every FOV from 60 to 110 (max settings FOV).
        /// </summary>
        public static bool LoweredOutOfView(float dropMeters, float fovDegrees, float marginMeters = 0.03f)
        {
            if (float.IsNaN(dropMeters) || float.IsNaN(fovDegrees) || float.IsNaN(marginMeters)) return false;
            return HiddenTopY(dropMeters) <= -HalfViewHeight(RootZ, fovDegrees) - marginMeters;
        }

        /// <summary>Which material is used for a part ("" for unknown).</summary>
        public static string MaterialKeyFor(string partName)
        {
            switch (partName)
            {
                case BodyName:
                case ShoulderName:
                case NeckName: return MatGlass;
                case CapName: return MatCap;
                case LiquidName: return MatLiquid;
                case LabelName: return MatLabel;
                case GlowName: return MatGlow;
                default: return "";
            }
        }

        /// <summary>Light tint of the runtime quality light (warm white, RGB 1.0 / 0.88 / 0.70).</summary>
        public static MixRgb LightColor()
        {
            return new MixRgb(1f, 0.88f, 0.70f);
        }

        /// <summary>
        /// The 7 primitive parts of the rig in creation order: Body, Shoulder, Neck, Cap, Liquid,
        /// Label, Glow. Scale assumes the Unity cylinder primitive (2 units tall, 1 unit dia).
        /// </summary>
        public static RigPartSpec[] Parts()
        {
            return new RigPartSpec[]
            {
                new RigPartSpec(BodyName, RigPrimitive.Cylinder, 0f, BodyCenterY, 0f, BodyDiameter, BodyHeight * 0.5f, BodyDiameter, MatGlass),
                new RigPartSpec(ShoulderName, RigPrimitive.Cylinder, 0f, ShoulderCenterY, 0f, ShoulderDiameter, ShoulderHeight * 0.5f, ShoulderDiameter, MatGlass),
                new RigPartSpec(NeckName, RigPrimitive.Cylinder, 0f, NeckCenterY, 0f, NeckDiameter, NeckHeight * 0.5f, NeckDiameter, MatGlass),
                new RigPartSpec(CapName, RigPrimitive.Cylinder, 0f, CapCenterY, 0f, CapDiameter, CapHeight * 0.5f, CapDiameter, MatCap),
                new RigPartSpec(LiquidName, RigPrimitive.Cylinder, 0f, LiquidCenterY, 0f, LiquidDiameter, LiquidHeight * 0.5f, LiquidDiameter, MatLiquid),
                new RigPartSpec(LabelName, RigPrimitive.Cube, 0f, LabelHeightFromBase, LabelFrontZ, LabelWidth, LabelHeight, LabelThickness, MatLabel),
                new RigPartSpec(GlowName, RigPrimitive.Sphere, GlowX, GlowY, GlowZ, GlowDiameter, GlowDiameter, GlowDiameter, MatGlow)
            };
        }

        /// <summary>The 5 runtime materials (glass, cap, liquid, label, glow) with colour / PBR values.</summary>
        public static RigMaterialSpec[] Materials()
        {
            return new RigMaterialSpec[]
            {
                // dark green-brown glass (slightly transparent best-effort; opaque fallback). 0.15 metallic, 0.65 smoothness.
                MakeMaterial(MatGlass, "#2A3324", 0.165f, 0.200f, 0.141f, 0.90f, 0.15f, 0.65f, true),
                MakeMaterial(MatCap, "#17130F", 0.090f, 0.075f, 0.060f, 1f, 0.10f, 0.45f, false),
                MakeMaterial(MatLiquid, "#D98C33", 0.851f, 0.549f, 0.200f, 1f, 0.00f, 0.78f, false),
                MakeMaterial(MatLabel, "#E8E0D1", 0.9098f, 0.8784f, 0.8196f, 1f, 0.00f, 0.20f, false),
                MakeMaterial(MatGlow, "#FFD27A", 1.000f, 0.8235f, 0.4784f, 1f, 0.00f, 0.30f, false)
            };
        }

        private static RigMaterialSpec MakeMaterial(string key, string hex, float r, float g, float b, float a, float metallic, float smoothness, bool transparent)
        {
            RigMaterialSpec m = new RigMaterialSpec();
            m.Key = key;
            m.Hex = hex;
            m.R = r; m.G = g; m.B = b; m.A = a;
            m.Metallic = metallic;
            m.Smoothness = smoothness;
            m.Transparent = transparent;
            m.Emissive = true;   // _EMISSION keyword on: MaterialPropertyBlock _EmissionColor drives the tier glow
            return m;
        }

        /// <summary>Material spec by key; unknown key returns the label spec (safe fallback).</summary>
        public static RigMaterialSpec MaterialFor(string key)
        {
            RigMaterialSpec[] all = Materials();
            for (int i = 0; i < all.Length; i++) if (all[i].Key == key) return all[i];
            return all[3];
        }

        /// <summary>True when the glow child is shown for a tier: Solid and Perfect (hidden for Flat / no tier).</summary>
        public static bool GlowVisibleFor(int tier)
        {
            return tier >= (int)MixTier.Solid;
        }
    }
}
