using System;
using System.Collections.Generic;
using Underlord.Gameplay;

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// Pure unit tests for MixFeel (Scripts/Gameplay/Mixing/MixFeel.cs, BCL only) — the tactile
    /// polish math of the still pour/shake minigame: hit feedback (Flash01 / PulseScale /
    /// WobbleDegrees / ShakeBurstWave), phase motion (BobOffset / SwayDegrees / EaseOutToward),
    /// quality tiers (Flat 0.8 / Solid 1.0 / Perfect 1.2 — labels, colours, tint, emission,
    /// light scale), and the deterministic funny miss copy. The viewmodel / HUD wiring of these
    /// helpers is exercised by the temp harness rocco_mixfeel_verify; this file pins the math.
    /// </summary>
    public static partial class Tests
    {
        public static void RegisterMixFeel(List<KeyValuePair<string, Action>> l)
        {
            l.Add(T("MixFeel_Flash01_And_PulseScale", MixFeel_Flash01_And_PulseScale));
            l.Add(T("MixFeel_FlashParams_PerStamp_Colors", MixFeel_FlashParams_PerStamp_Colors));
            l.Add(T("MixFeel_Wobble_And_ShakeBurst", MixFeel_Wobble_And_ShakeBurst));
            l.Add(T("MixFeel_Bob_And_Sway", MixFeel_Bob_And_Sway));
            l.Add(T("MixFeel_EaseOutToward", MixFeel_EaseOutToward));
            l.Add(T("MixFeel_Tiers_FromQuality_Percent_Stamp", MixFeel_Tiers_FromQuality_Percent_Stamp));
            l.Add(T("MixFeel_TierTint_Emission_Light", MixFeel_TierTint_Emission_Light));
            l.Add(T("MixFeel_MissLines_Funny_Deterministic_Bounded", MixFeel_MissLines_Funny_Deterministic_Bounded));
            l.Add(T("MixFeel_Wiring_MixViewmodel_And_MinigameHud_SourceGuards", MixFeel_Wiring_MixViewmodel_And_MinigameHud_SourceGuards));
            l.Add(T("MixBottleRig_Parts_Stack_Placement", MixBottleRig_Parts_Stack_Placement));
            l.Add(T("MixBottleRig_Materials_Light_GlowRule", MixBottleRig_Materials_Light_GlowRule));
            l.Add(T("MixBottleRig_Wiring_MixViewmodel_FallbackRig_SourceGuard", MixBottleRig_Wiring_MixViewmodel_FallbackRig_SourceGuard));
            l.Add(T("MixBottleRig_HiddenDrop_ClearsViewFov60To110_And_VisibilityWiring", MixBottleRig_HiddenDrop_ClearsViewFov60To110_And_VisibilityWiring));
        }

        private static void MixBottleRig_HiddenDrop_ClearsViewFov60To110_And_VisibilityWiring()
        {
            // root scale 0.80: 0.357 m stack reads ~0.286 m at 0.58 m
            Check.Near(0.80f, MixBottleRig.RootScale, 1e-6f, "root scale 0.80 (slight reduction)");
            Check.Near(MixBottleRig.TotalHeight * 0.80f, MixBottleRig.ScaledHeight, 1e-5f, "scaled height = TotalHeight * RootScale (0.2856 m)");
            Check.True(MixBottleRig.ScaledHeight > 0.25f && MixBottleRig.ScaledHeight < 0.30f, "scaled bottle ~0.29 m tall");

            // the old lowered default (-0.30) left the bottle on screen at FOV 60 (the live gate bug)
            float oldTop = MixBottleRig.HiddenTopY(-0.30f);
            float fov60Half = MixBottleRig.HalfViewHeight(MixBottleRig.RootZ, 60f);
            Check.True(oldTop > -fov60Half, "old -0.30 drop: bottle top (-0.274) is above the FOV 60 bottom edge (-0.335) -> was visible at spawn");
            Check.False(MixBottleRig.LoweredOutOfView(-0.30f, 60f), "old -0.30 drop is NOT out of view at FOV 60");

            // MinHiddenOffsetY (-0.95) clears the vertical view for every FOV 60..110 (settings max 110)
            Check.Near(-0.95f, MixBottleRig.MinHiddenOffsetY, 1e-6f, "MinHiddenOffsetY -0.95");
            Check.True(MixBottleRig.MinHiddenOffsetY < -0.90f, "hidden drop at least 0.90 m so FOV 110 clears the view");
            Check.Near(0.58f, MixBottleRig.RootZ, 1e-6f, "root depth 0.58 m");
            Check.Near(MixBottleRig.RootY + MixBottleRig.MinHiddenOffsetY + MixBottleRig.ScaledHeight, MixBottleRig.HiddenTopY(MixBottleRig.MinHiddenOffsetY), 1e-5f, "HiddenTopY = RootY + drop + ScaledHeight");
            Check.Near(0.58f * (float)Math.Tan(30.0 * Math.PI / 180.0), MixBottleRig.HalfViewHeight(0.58f, 60f), 0.002f, "HalfViewHeight at FOV 60 ~ 0.335 m");
            Check.Near(0.58f * (float)Math.Tan(55.0 * Math.PI / 180.0), MixBottleRig.HalfViewHeight(0.58f, 110f), 0.002f, "HalfViewHeight at FOV 110 ~ 0.828 m");
            Check.Near(0f, MixBottleRig.HalfViewHeight(0.58f, 0f), 1e-6f, "bad FOV -> 0 half height");
            Check.Near(0f, MixBottleRig.HalfViewHeight(0f, 60f), 1e-6f, "bad depth -> 0 half height");
            float[] fovs = { 60f, 65f, 70f, 75f, 80f, 85f, 90f, 95f, 100f, 105f, 110f };
            for (int i = 0; i < fovs.Length; i++)
            {
                Check.True(MixBottleRig.LoweredOutOfView(MixBottleRig.MinHiddenOffsetY, fovs[i]), "MinHiddenOffsetY drop leaves the view at FOV " + fovs[i]);
            }
            // aspect does not matter: Unity FOV is vertical (16:9 and 16:10 share the same half height)
            Check.True(!MixBottleRig.LoweredOutOfView(MixBottleRig.MinHiddenOffsetY, 120f), "FOV 120 (beyond the 110 settings cap) is not guaranteed");
            Check.False(MixBottleRig.LoweredOutOfView(float.NaN, 60f), "NaN drop -> false (never claimed hidden)");
            Check.False(MixBottleRig.LoweredOutOfView(-0.95f, float.NaN), "NaN FOV -> false");
            // with the margin parameter: MinHiddenOffsetY passes at the max FOV
            Check.True(MixBottleRig.HiddenTopY(MixBottleRig.MinHiddenOffsetY) <= -MixBottleRig.HalfViewHeight(MixBottleRig.RootZ, 110f) - 0.03f, "FOV 110: top of the hidden bottle is >= 3 cm below the bottom edge");

            // ---- MixViewmodel visibility wiring (source guards)
            string vm = ReadSource("Gameplay/Mixing/MixViewmodel.cs");
            string vmCode = CodeOnly(vm);
            Check.True(vm.Contains("private void ApplyBottleVisibility(bool visible)"), "ApplyBottleVisibility exists");
            Check.True(vm.Contains("ApplyBottleVisibility(windowOpen || _window01 > 0.0001f);"), "Update hides only when the window target is closed AND the slide finished (windowOpen || _window01 > 0.0001)");
            int winLine = vmCode.IndexOf("ApplyBottleVisibility(windowOpen || _window01 > 0.0001f);", StringComparison.Ordinal);
            int posLine = vmCode.IndexOf("bottleRoot.localPosition = _bottleBasePos + EffectiveHiddenOffset() * (1f - _window01)", StringComparison.Ordinal);
            Check.True(winLine > 0 && posLine > winLine, "visibility is decided before the bottle pose is written (no 1-frame flash at the base pose)");
            string vis = CodeOnly(vm.Substring(vm.IndexOf("private void ApplyBottleVisibility(bool visible)", StringComparison.Ordinal)));
            int visEnd = vis.IndexOf("private void EnsureRuntimeBottleRig()", StringComparison.Ordinal);
            if (visEnd > 0) vis = vis.Substring(0, visEnd);
            Check.True(vis.Contains("if (_bottleVisibilityApplied && _bottleVisible == visible) return;"), "visibility change is a cheap no-op when unchanged");
            Check.True(vis.Contains("if (_runtimeRigRoot != null && _runtimeRigRoot.activeSelf != visible) _runtimeRigRoot.SetActive(visible);"), "runtime rig root is SetActive(false/true)");
            Check.True(vis.Contains("Renderer[] renderers = ResolveQualityRenderers();") && vis.Contains("if (r != null) r.enabled = visible;"), "every bottle renderer (runtime or wired) gets enabled = visible");
            Check.True(vis.Contains("if (qualityLight != null) qualityLight.enabled = visible;"), "quality light enabled = visible (off while hidden)");
            Check.False(vis.Contains("SetActive(false)") && visCodeSetsWiredInactive(vm), "never deactivates a wired bottleRoot GameObject");
            Check.True(vm.Contains("root.SetActive(false);") && vm.Contains("if (qualityLight != null) qualityLight.enabled = false;"), "runtime rig starts hidden + light off at build (no spawn flash)");
            int aw = vmCode.IndexOf("private void OnDisable()", StringComparison.Ordinal);
            Check.True(aw > 0 && vmCode.IndexOf("ApplyBottleVisibility(false);", aw, StringComparison.Ordinal) > aw, "OnDisable hides the bottle");
            Check.True(vm.Contains("hiddenOffset = new Vector3(0f, -0.95f, 0f);"), "hiddenOffset default -0.95 m");
            Check.True(vm.Contains("public float EffectiveHiddenDropY") && vm.Contains("MixBottleRig.MinHiddenOffsetY"), "serialized hiddenOffset.y is clamped to MinHiddenOffsetY at runtime (older scenes with -0.30 still hide)");
            Check.True(vm.Contains("return new Vector3(hiddenOffset.x, y, hiddenOffset.z);"), "EffectiveHiddenOffset keeps the tuned X/Z, clamps only Y");
            Check.True(vm.Contains("root.transform.localScale = Vector3.one * MixBottleRig.RootScale;"), "runtime rig root uses RootScale 0.80");
            Check.True(vm.Contains("public bool BottleVisible") && vm.Contains("public float EffectiveHiddenDropY"), "visibility read-outs");
        }

        private static bool visCodeSetsWiredInactive(string vm)
        {
            // only the runtime-owned root may be SetActive(false); wired roots are only renderer-toggled
            int wired = vm.IndexOf("bottleRoot.gameObject.SetActive", StringComparison.Ordinal);
            return wired >= 0;
        }

        private static RigPartSpec RigPart(string name)
        {
            RigPartSpec[] parts = MixBottleRig.Parts();
            for (int i = 0; i < parts.Length; i++) if (parts[i].Name == name) return parts[i];
            throw new Exception("rig part not found: " + name);
        }

        private static void MixBottleRig_Parts_Stack_Placement()
        {
            RigPartSpec[] parts = MixBottleRig.Parts();
            Check.Equal(7, parts.Length, "7 primitives: body, shoulder, neck, cap, liquid, label, glow");
            Check.Equal(MixBottleRig.BodyName, parts[0].Name, "part 0 Bottle_Body");
            Check.Equal(MixBottleRig.ShoulderName, parts[1].Name, "part 1 Bottle_Shoulder");
            Check.Equal(MixBottleRig.NeckName, parts[2].Name, "part 2 Bottle_Neck");
            Check.Equal(MixBottleRig.CapName, parts[3].Name, "part 3 Bottle_Cap");
            Check.Equal(MixBottleRig.LiquidName, parts[4].Name, "part 4 Bottle_Liquid");
            Check.Equal(MixBottleRig.LabelName, parts[5].Name, "part 5 Bottle_Label");
            Check.Equal(MixBottleRig.GlowName, parts[6].Name, "part 6 Bottle_Glow");

            // root placement: lower-right of the view, 0.58 m out, slightly turned
            Check.Near(0.30f, MixBottleRig.RootX, 1e-6f, "root X 0.30 (lower right of the view)");
            Check.Near(-0.26f, MixBottleRig.RootY, 1e-6f, "root Y -0.26");
            Check.Near(0.58f, MixBottleRig.RootZ, 1e-6f, "root Z 0.58 (0.58 m from the lens)");
            Check.Near(0f, MixBottleRig.RootPitchDegrees, 1e-6f, "root pitch 0");
            Check.Near(-18f, MixBottleRig.RootYawDegrees, 1e-6f, "root yaw -18 deg");
            Check.Near(8f, MixBottleRig.RootRollDegrees, 1e-6f, "root roll 8 deg");

            // primitive kinds
            Check.Equal(RigPrimitive.Cylinder, RigPart(MixBottleRig.BodyName).Primitive, "body cylinder");
            Check.Equal(RigPrimitive.Cylinder, RigPart(MixBottleRig.ShoulderName).Primitive, "shoulder cylinder");
            Check.Equal(RigPrimitive.Cylinder, RigPart(MixBottleRig.NeckName).Primitive, "neck cylinder");
            Check.Equal(RigPrimitive.Cylinder, RigPart(MixBottleRig.CapName).Primitive, "cap cylinder");
            Check.Equal(RigPrimitive.Cylinder, RigPart(MixBottleRig.LiquidName).Primitive, "liquid cylinder");
            Check.Equal(RigPrimitive.Cube, RigPart(MixBottleRig.LabelName).Primitive, "label cube");
            Check.Equal(RigPrimitive.Sphere, RigPart(MixBottleRig.GlowName).Primitive, "glow sphere");

            // vertical stack: body 0..0.22, shoulder 0.22..0.265, neck 0.265..0.335, cap 0.335..0.357
            Check.Near(0.075f, MixBottleRig.BodyDiameter, 1e-6f, "body 0.075 dia");
            Check.Near(0.22f, MixBottleRig.BodyHeight, 1e-6f, "body 0.22 tall");
            RigPartSpec body = RigPart(MixBottleRig.BodyName);
            Check.Near(0f, body.X, 1e-6f, "body on axis X"); Check.Near(0f, body.Z, 1e-6f, "body on axis Z");
            Check.Near(0.11f, body.Y, 1e-6f, "body centre at half its height (pivot at the base)");
            Check.Near(MixBottleRig.BodyDiameter, body.SX, 1e-6f, "body scale X = diameter");
            Check.Near(MixBottleRig.BodyHeight * 0.5f, body.SY, 1e-6f, "body scale Y = height / 2 (Unity cylinder is 2 units tall)");
            Check.Near(MixBottleRig.BodyDiameter, body.SZ, 1e-6f, "body scale Z = diameter");

            RigPartSpec shoulder = RigPart(MixBottleRig.ShoulderName);
            RigPartSpec neck = RigPart(MixBottleRig.NeckName);
            RigPartSpec cap = RigPart(MixBottleRig.CapName);
            Check.Near(MixBottleRig.BodyHeight, MixBottleRig.ShoulderBottomY, 1e-6f, "shoulder sits on the body top (0.22)");
            Check.Near(MixBottleRig.ShoulderBottomY + MixBottleRig.ShoulderHeight, MixBottleRig.NeckBottomY, 1e-6f, "neck sits on the shoulder top (0.265)");
            Check.Near(MixBottleRig.NeckBottomY + MixBottleRig.NeckHeight, MixBottleRig.CapBottomY, 1e-6f, "cap sits on the neck top (0.335)");
            Check.Near(MixBottleRig.CapBottomY + MixBottleRig.CapHeight, MixBottleRig.TotalHeight, 1e-6f, "total height 0.357");
            Check.Near(MixBottleRig.ShoulderHeight * 0.5f + MixBottleRig.BodyHeight, shoulder.Y, 1e-6f, "shoulder centre Y 0.2425");
            Check.Near(MixBottleRig.NeckHeight * 0.5f + MixBottleRig.NeckBottomY, neck.Y, 1e-6f, "neck centre Y 0.30");
            Check.Near(MixBottleRig.CapHeight * 0.5f + MixBottleRig.CapBottomY, cap.Y, 1e-6f, "cap centre Y 0.346");
            Check.Near(MixBottleRig.NeckHeight * 0.5f, neck.SY, 1e-6f, "neck scale Y = height / 2");
            Check.Near(MixBottleRig.CapHeight * 0.5f, cap.SY, 1e-6f, "cap scale Y = height / 2");
            // shoulder narrower than body, neck narrower than shoulder, cap slightly wider than the neck
            Check.True(MixBottleRig.ShoulderDiameter < MixBottleRig.BodyDiameter && MixBottleRig.NeckDiameter < MixBottleRig.ShoulderDiameter, "shoulder / neck taper");
            Check.True(MixBottleRig.CapDiameter > MixBottleRig.NeckDiameter && MixBottleRig.CapHeight > 0.01f, "cap slightly wider than the neck");
            Check.True(Math.Abs(MixBottleRig.TotalHeight - 0.22f) < 0.15f, "about 0.22 m of bottle plus neck/cap (0.357) at 0.58 m");

            // liquid inside the body, slightly above the base
            RigPartSpec liquid = RigPart(MixBottleRig.LiquidName);
            Check.Near(0.062f, MixBottleRig.LiquidDiameter, 1e-6f, "liquid 0.062 dia");
            Check.Near(0.15f, MixBottleRig.LiquidHeight, 1e-6f, "liquid 0.15 tall");
            Check.Near(0.012f, MixBottleRig.LiquidBottom, 1e-6f, "liquid sits 12 mm off the base");
            Check.Near(MixBottleRig.LiquidBottom + MixBottleRig.LiquidHeight * 0.5f, liquid.Y, 1e-6f, "liquid centre Y 0.087");
            Check.True(MixBottleRig.LiquidDiameter < MixBottleRig.BodyDiameter, "liquid inside the body");
            Check.True(liquid.Y - MixBottleRig.LiquidHeight * 0.5f >= 0f && liquid.Y + MixBottleRig.LiquidHeight * 0.5f <= MixBottleRig.BodyHeight + 1e-6f, "liquid spans inside the body height (0.012..0.162)");

            // label on the camera-facing (-Z) face, proud of the body radius, inside the body height
            RigPartSpec label = RigPart(MixBottleRig.LabelName);
            Check.Near(0f, label.X, 1e-6f, "label centred on X");
            Check.Near(0.095f, label.Y, 1e-6f, "label centre Y 0.095");
            Check.True(label.Y - label.SY * 0.5f > 0f && label.Y + label.SY * 0.5f < MixBottleRig.BodyHeight, "label fits on the body height (0.064..0.126)");
            Check.Near(-0.040f, label.Z, 1e-6f, "label on the camera-facing -Z side");
            float labelOut = -label.Z - MixBottleRig.BodyDiameter * 0.5f;   // 0.040 - 0.0375
            Check.True(labelOut > 0f && labelOut < 0.005f, "label centre 2.5 mm proud of the body radius (0.0375): " + labelOut.ToString("0.0000"));
            Check.True(-label.Z - label.SZ * 0.5f > MixBottleRig.BodyDiameter * 0.5f, "label back face clears the body surface");
            Check.Near(0.050f, label.SX, 1e-6f, "label 0.050 wide"); Check.Near(0.062f, label.SY, 1e-6f, "label 0.062 tall"); Check.Near(0.004f, label.SZ, 1e-6f, "label 4 mm thick");

            // glow sphere beside the liquid, clear of the label
            RigPartSpec glow = RigPart(MixBottleRig.GlowName);
            Check.Near(0.040f, glow.SX, 1e-6f, "glow 0.040 dia");
            Check.Near(glow.SX, glow.SY, 1e-6f, "glow sphere scale Y = dia"); Check.Near(glow.SX, glow.SZ, 1e-6f, "glow sphere scale Z = dia");
            Check.True(glow.X - glow.SX * 0.5f > label.SX * 0.5f, "glow clear of the label to the right (x 0.028..0.068 vs label 0.025)");
            Check.True(glow.Y > MixBottleRig.LiquidBottom && glow.Y < MixBottleRig.LiquidBottom + MixBottleRig.LiquidHeight, "glow at the liquid height");
            Check.True(glow.Z < 0f, "glow in front of the bottle (camera side)");

            // material keys
            for (int i = 0; i < parts.Length; i++)
            {
                string key = MixBottleRig.MaterialKeyFor(parts[i].Name);
                Check.Equal(parts[i].MaterialKey, key, parts[i].Name + " material key matches MaterialKeyFor");
                Check.Equal(MixBottleRig.MaterialFor(key).Key, key, parts[i].Name + " material exists: " + key);
            }
            Check.Equal(MixBottleRig.MatGlass, MixBottleRig.MaterialKeyFor(MixBottleRig.BodyName), "body uses glass");
            Check.Equal(MixBottleRig.MatGlass, MixBottleRig.MaterialKeyFor(MixBottleRig.ShoulderName), "shoulder uses glass");
            Check.Equal(MixBottleRig.MatGlass, MixBottleRig.MaterialKeyFor(MixBottleRig.NeckName), "neck uses glass");
            Check.Equal(MixBottleRig.MatCap, MixBottleRig.MaterialKeyFor(MixBottleRig.CapName), "cap uses cap");
            Check.Equal(MixBottleRig.MatLiquid, MixBottleRig.MaterialKeyFor(MixBottleRig.LiquidName), "liquid uses liquid");
            Check.Equal(MixBottleRig.MatLabel, MixBottleRig.MaterialKeyFor(MixBottleRig.LabelName), "label uses label");
            Check.Equal(MixBottleRig.MatGlow, MixBottleRig.MaterialKeyFor(MixBottleRig.GlowName), "glow uses glow");
            Check.Equal("", MixBottleRig.MaterialKeyFor("nope"), "unknown part -> no material key");

            // light placement under the bottle root at the liquid
            Check.True(MixBottleRig.LightY > 0f && MixBottleRig.LightY < MixBottleRig.BodyHeight, "quality light at the liquid height (0.11)");
            Check.True(MixBottleRig.LightZ < -MixBottleRig.BodyDiameter * 0.5f, "quality light just in front of the body surface (-0.04 vs radius 0.0375)");
            Check.True(MixBottleRig.LightRange <= 1.0f, "quality light range tiny (0.9) for URP additional-light limits");
            Check.Near(0.9f, MixBottleRig.LightRange, 1e-6f, "light range 0.9");
            Check.Near(0.8f, MixBottleRig.LightIntensity, 1e-6f, "light intensity 0.8");
        }

        private static void MixBottleRig_Materials_Light_GlowRule()
        {
            RigMaterialSpec[] mats = MixBottleRig.Materials();
            Check.Equal(5, mats.Length, "5 materials: glass, cap, liquid, label, glow");
            HashSet<string> keys = new HashSet<string>();
            for (int i = 0; i < mats.Length; i++)
            {
                RigMaterialSpec m = mats[i];
                Check.True(keys.Add(m.Key), "unique material key " + m.Key);
                Check.True(m.R > 0f && m.R <= 1f && m.G > 0f && m.G <= 1f && m.B > 0f && m.B <= 1f, m.Key + " colour in 0..1");
                Check.True(m.A > 0f && m.A <= 1f, m.Key + " alpha in 0..1");
                Check.True(m.Emissive, m.Key + " enables _EMISSION (MPB _EmissionColor drives the tier glow)");
                Check.True(!string.IsNullOrEmpty(m.Hex) && m.Hex[0] == '#' && m.Hex.Length == 7, m.Key + " has a #RRGGBB hex");
            }
            RigMaterialSpec glass = MixBottleRig.MaterialFor(MixBottleRig.MatGlass);
            Check.Equal("#2A3324", glass.Hex, "glass hex #2A3324 (dark green-brown)");
            Check.Near(0.165f, glass.R, 1e-4f, "glass R"); Check.Near(0.200f, glass.G, 1e-4f, "glass G"); Check.Near(0.141f, glass.B, 1e-4f, "glass B");
            Check.Near(0.15f, glass.Metallic, 1e-6f, "glass metallic 0.15");
            Check.Near(0.65f, glass.Smoothness, 1e-6f, "glass smoothness 0.65");
            Check.True(glass.Transparent && glass.A < 1f, "glass best-effort transparent (alpha < 1)");
            Check.True(glass.G > glass.R && glass.G > glass.B, "glass is green-leaning dark");
            RigMaterialSpec liquid = MixBottleRig.MaterialFor(MixBottleRig.MatLiquid);
            Check.Equal("#D98C33", liquid.Hex, "liquid amber #D98C33");
            Check.Near(0.851f, liquid.R, 1e-4f, "liquid R"); Check.Near(0.549f, liquid.G, 1e-4f, "liquid G"); Check.Near(0.200f, liquid.B, 1e-4f, "liquid B");
            Check.True(liquid.R > liquid.G && liquid.G > liquid.B, "liquid is amber (R > G > B)");
            Check.True(!liquid.Transparent && liquid.A == 1f, "liquid opaque");
            RigMaterialSpec label = MixBottleRig.MaterialFor(MixBottleRig.MatLabel);
            Check.Equal("#E8E0D1", label.Hex, "label cream #E8E0D1");
            Check.Near(0.9098f, label.R, 1e-4f, "label R"); Check.Near(0.8784f, label.G, 1e-4f, "label G"); Check.Near(0.8196f, label.B, 1e-4f, "label B");
            Check.True(label.R > label.B && label.R > 0.85f, "label cream (warm light)");
            RigMaterialSpec cap = MixBottleRig.MaterialFor(MixBottleRig.MatCap);
            Check.Equal("#17130F", cap.Hex, "cap dark #17130F");
            Check.True(cap.R < 0.15f && cap.G < 0.15f && cap.B < 0.15f, "cap is dark");
            RigMaterialSpec glow = MixBottleRig.MaterialFor(MixBottleRig.MatGlow);
            Check.Equal("#FFD27A", glow.Hex, "glow warm gold #FFD27A");
            Check.True(glow.R == 1f && glow.G > 0.75f && glow.B > 0.4f, "glow is warm");
            Check.Equal(MixBottleRig.MatLabel, MixBottleRig.MaterialFor("unknown-key").Key, "unknown material key falls back to label");
            // keys are the documented words; the Unity side prefixes them with MixBottleRig_
            Check.Equal("MixBottleRig_", MixBottleRig.MaterialPrefix, "material prefix");

            MixRgb lc = MixBottleRig.LightColor();
            Check.Near(1f, lc.R, 1e-6f, "light colour R 1.0"); Check.Near(0.88f, lc.G, 1e-6f, "light colour G 0.88"); Check.Near(0.70f, lc.B, 1e-6f, "light colour B 0.70");
            Check.True(lc.R >= lc.G && lc.G >= lc.B, "light is warm");

            // glow visibility rule: Solid / Perfect only
            Check.True(!MixBottleRig.GlowVisibleFor(-1), "no tier: glow hidden");
            Check.True(!MixBottleRig.GlowVisibleFor((int)MixTier.Flat), "Flat: glow hidden");
            Check.True(MixBottleRig.GlowVisibleFor((int)MixTier.Solid), "Solid: glow shown (faint)");
            Check.True(MixBottleRig.GlowVisibleFor((int)MixTier.Perfect), "Perfect: glow shown (bright)");
            // the glow uses MixFeel tier emission, so Solid is faint and Perfect is strong
            Check.True(MixFeel.TierEmission(MixTier.Solid) > MixFeel.TierEmission(MixTier.Flat) && MixFeel.TierEmission(MixTier.Perfect) > MixFeel.TierEmission(MixTier.Solid), "tier emission drives the glow strength");
            // names
            Check.Equal("BottleRoot", MixBottleRig.RootName, "root node name");
            Check.Equal("Bottle_Body", MixBottleRig.BodyName, "body node name");
            Check.Equal("Bottle_Shoulder", MixBottleRig.ShoulderName, "shoulder node name");
            Check.Equal("Bottle_Neck", MixBottleRig.NeckName, "neck node name");
            Check.Equal("Bottle_Cap", MixBottleRig.CapName, "cap node name");
            Check.Equal("Bottle_Liquid", MixBottleRig.LiquidName, "liquid node name");
            Check.Equal("Bottle_Label", MixBottleRig.LabelName, "label node name");
            Check.Equal("Bottle_Glow", MixBottleRig.GlowName, "glow node name");
            Check.Equal("BottleQualityLight", MixBottleRig.LightName, "quality light node name");
        }

        private static void MixBottleRig_Wiring_MixViewmodel_FallbackRig_SourceGuard()
        {
            string vm = ReadSource("Gameplay/Mixing/MixViewmodel.cs");
            string vmCode = CodeOnly(vm);
            Check.True(vm.Contains("private void EnsureRuntimeBottleRig()"), "EnsureRuntimeBottleRig exists");
            Check.True(vm.Contains("if (bottleRoot != null || _runtimeRigBuilt) return;"), "rig built only when no bottleRoot is wired (once)");
            int capture = vmCode.IndexOf("private void CaptureBasePose()", StringComparison.Ordinal);
            Check.True(capture > 0 && vmCode.IndexOf("EnsureRuntimeBottleRig();", capture, StringComparison.Ordinal) > capture, "CaptureBasePose builds the rig before capturing the base pose");
            Check.True(vm.Contains("root.transform.SetParent(transform, false);"), "BottleRoot parented to the viewmodel's own transform (camera space)");
            Check.True(vm.Contains("new Vector3(MixBottleRig.RootX, MixBottleRig.RootY, MixBottleRig.RootZ)"), "root placed from MixBottleRig.RootX/Y/Z");
            Check.True(vm.Contains("Quaternion.Euler(MixBottleRig.RootPitchDegrees, MixBottleRig.RootYawDegrees, MixBottleRig.RootRollDegrees)"), "root rotated from MixBottleRig yaw/roll");
            Check.True(vm.Contains("GameObject.CreatePrimitive(ToPrimitive(part.Primitive))"), "parts from GameObject.CreatePrimitive");
            Check.True(vm.Contains("col.enabled = false;") && vm.Contains("Destroy(col);"), "primitive colliders disabled and destroyed");
            Check.True(vm.Contains("mr.shadowCastingMode = ShadowCastingMode.Off;") && vm.Contains("mr.receiveShadows = false;"), "rig renderers cast no shadows");
            Check.True(vm.Contains("cameraRoot != null && cameraRoot.gameObject != null) layer = cameraRoot.gameObject.layer;"), "rig layer = cameraRoot's layer (else the viewmodel's)");
            Check.True(vm.Contains("mr.sharedMaterial = mat;"), "materials assigned as sharedMaterial");
            Check.True(vm.Contains("Shader.Find(\"Universal Render Pipeline/Lit\")") && vm.Contains("Shader.Find(\"Standard\")") && vm.Contains("Shader.Find(\"Sprites/Default\")"), "shader fallback chain URP Lit -> Standard -> Sprites/Default");
            Check.True(vm.Contains("m.EnableKeyword(\"_EMISSION\")"), "_EMISSION enabled on the runtime materials");
            Check.True(vm.Contains("m.EnableKeyword(\"_SURFACE_TYPE_TRANSPARENT\")") && vm.Contains("m.renderQueue = 3000;"), "glass best-effort URP transparent surface");
            Check.True(vm.Contains("bottleRoot = root.transform;"), "bottleRoot assigned to the rig root");
            Check.True(vm.Contains("qualityLight = l;"), "BottleQualityLight assigned to qualityLight when none is wired");
            Check.True(vm.Contains("l.type = LightType.Point;") && vm.Contains("l.shadows = LightShadows.None;"), "rig light: Point, shadows None");
            Check.True(vm.Contains("l.range = MixBottleRig.LightRange;") && vm.Contains("l.intensity = MixBottleRig.LightIntensity;"), "rig light range / intensity from MixBottleRig");
            Check.True(vm.Contains("if (_rigGlow != null) _rigGlow.SetActive(false);"), "glow hidden at rest");
            Check.True(vm.Contains("MixBottleRig.GlowVisibleFor(tier)"), "glow toggled by tier (Solid / Perfect)");
            int destroy = vmCode.IndexOf("private void ReleaseRuntimeBottleRig()", StringComparison.Ordinal);
            Check.True(destroy > 0 && vmCode.IndexOf("Destroy(m);", destroy, StringComparison.Ordinal) > destroy, "OnDestroy destroys the runtime materials");
            Check.True(vm.Contains("Destroy(_runtimeRigRoot);"), "OnDestroy destroys the runtime rig root");
            Check.True(vm.Contains("private void OnDestroy()") && vm.Contains("ReleaseRuntimeBottleRig();"), "OnDestroy calls ReleaseRuntimeBottleRig");
            Check.False(vmCode.Contains("Destroy(gameObject)"), "never destroys the viewmodel's own GameObject");
            Check.False(vmCode.Contains("Time.timeScale"), "viewmodel never touches timeScale");
        }

        private static void MixFeel_Wiring_MixViewmodel_And_MinigameHud_SourceGuards()
        {
            // --- MixViewmodel: tier tint via MaterialPropertyBlock only, unscaled flash, eased sway, restore
            string vm = ReadSource("Gameplay/Mixing/MixViewmodel.cs");
            string vmCode = CodeOnly(vm);
            Check.True(vm.Contains("private void ApplyBottleTier(int tier)"), "MixViewmodel.ApplyBottleTier");
            Check.True(vm.Contains("new MaterialPropertyBlock()"), "uses a MaterialPropertyBlock");
            Check.True(vm.Contains("_tintBlock.SetColor(\"_BaseColor\", baseColor)"), "sets _BaseColor");
            Check.True(vm.Contains("_tintBlock.SetColor(\"_Color\", baseColor)"), "sets _Color");
            Check.True(vm.Contains("_tintBlock.SetColor(\"_EmissionColor\", emissionColor)"), "sets _EmissionColor");
            Check.True(vm.Contains("renderers[i].SetPropertyBlock(null)"), "clear restores with SetPropertyBlock(null)");
            Check.False(vmCode.Contains(".material =") || vmCode.Contains(".material."), "never touches a renderer's .material instance (tint is via MaterialPropertyBlock)");
            int rigNewMat = vmCode.IndexOf("new Material(shader)", StringComparison.Ordinal);
            int rigCreateFn = vmCode.IndexOf("private static Material CreateRigMaterial(", StringComparison.Ordinal);
            Check.True(rigNewMat > rigCreateFn && rigCreateFn > 0, "the only new Material(...) is the runtime rig's own material inside CreateRigMaterial");
            Check.Equal(rigNewMat, vmCode.IndexOf("new Material(", StringComparison.Ordinal), "no other new Material( call in MixViewmodel");
            Check.True(vm.Contains("MixFeel.TierForStamp(station.ShakeResult)"), "tier derived from the locked ShakeStamp in Ready");
            Check.True(vm.Contains("state == MixStationState.Ready && station.ShakeResult != ShakeStamp.None"), "tint only for a locked Ready batch (cleared on reset / collect)");
            Check.True(vm.Contains("MixFeel.TierTint(mixTier)") && vm.Contains("MixFeel.TierEmission(mixTier)"), "tint + emission from MixFeel");
            Check.True(vm.Contains("MixFeel.TierLightScale(tier, flash01)") && vm.Contains("MixFeel.TierLightColor(tier, baseRgb)"), "optional light tier colour / pulse from MixFeel");
            Check.True(vm.Contains("_lockFlashStart = Time.unscaledTime;"), "lock flash uses the unscaled clock");
            Check.True(vm.Contains("MixFeel.Flash01(flashElapsed, MixFeel.FlashSeconds(_lockStamp))"), "lock flash decay via MixFeel.Flash01");
            Check.True(vm.Contains("MixFeel.EaseOutToward(_sway01, pouring ? 1f : 0f, dt, MixFeel.SwayHalfLifeSeconds)"), "pour sway amount eased out via MixFeel.EaseOutToward");
            Check.True(vm.Contains("MixFeel.SwayDegrees(_swayTime, _sway01)") && vm.Contains("MixFeel.BobOffset(_swayTime, _sway01)"), "sway / bob via MixFeel");
            Check.True(vm.Contains("MixFeel.ShakeBurstWave(t, shakeBurstFrequencyHz)"), "shake burst wave via MixFeel");
            int onDisable = vmCode.IndexOf("private void OnDisable()", StringComparison.Ordinal);
            Check.True(onDisable > 0 && vmCode.IndexOf("ApplyBottleTier(-1);", onDisable, StringComparison.Ordinal) > onDisable, "OnDisable restores the bottle tint");
            Check.True(vm.Contains("public MixTier QualityTier") && vm.Contains("public float LockFlash01") && vm.Contains("public float Sway01"), "MixViewmodel read-outs");

            // --- MinigameHudController: lock flash on bands, pulse, miss wobble, meter stays through flash, miss line
            string hud = ReadSource("UI/MinigameHudController.cs");
            Check.True(hud.Contains("if (!_stampShown || _shownStamp != stamp)"), "existing new-stamp branch kept");
            Check.True(hud.Contains("BeginLockFlash(stamp);"), "BeginLockFlash called when a new stamp shows");
            Check.True(hud.Contains("MixFeel.Flash01(elapsed, duration)"), "flash strength via MixFeel.Flash01");
            Check.True(hud.Contains("MixFeel.PulseScale(elapsed, MixFeel.FlashSeconds(_flashStamp), MixFeel.PulseAmount(_flashStamp))"), "bar / stamp pulse via MixFeel.PulseScale");
            Check.True(hud.Contains("MixFeel.Wobbles(_flashStamp) ? MixFeel.WobbleDegrees(elapsed) : 0f"), "miss wobble via MixFeel.WobbleDegrees");
            Check.True(hud.Contains("SetFlashBand(bandPerfect, p.SweetR"), "flash blends from the Access-tab SweetSpotPalette");
            Check.True(hud.Contains("ApplySweetSpotPalette();") && hud.Contains("SetActiveSafe(meterRoot, MinigameHudFormat.ShowsMeter(state));"), "EndLockFlash restores the palette and hides the meter unless Shaking");
            Check.True(hud.Contains("if (meterRoot != null) SetActiveSafe(meterRoot, true);"), "meter stays visible through the lock flash");
            Check.True(hud.Contains("Time.unscaledTime - _flashStart"), "flash clock is unscaled");
            Check.True(hud.Contains("MixFeel.HasFeedbackLine(stamp)") && hud.Contains("MixFeel.MissLine(seed, _lockCount - 1)"), "miss flavour line via MixFeel (Miss only)");
            Check.True(hud.Contains("public const string FlavourNodeName = \"MG_Stamp_Flavour\";"), "runtime flavour node name MG_Stamp_Flavour");
            Check.True(hud.Contains("MinigameHudFormat.StampText(stamp, config)"), "stamp text still MinigameHudFormat.StampText (strings unchanged)");
            Check.True(hud.Contains("public bool FlashActive") && hud.Contains("public float Flash01") && hud.Contains("public string FlavourText"), "MinigameHudController read-outs");
            Check.False(hud.Contains("Time.timeScale"), "HUD never touches timeScale");
        }

        private static void MixFeel_Flash01_And_PulseScale()
        {
            float d = MixFeel.PerfectFlashSeconds;
            Check.Near(1f, MixFeel.Flash01(0f, d), 1e-6f, "Flash01 at the hit frame is 1");
            Check.Near(1f, MixFeel.Flash01(-0.01f, d), 1e-6f, "negative elapsed counts as the hit frame");
            Check.Near(0.25f, MixFeel.Flash01(0.5f * d, d), 1e-5f, "half-way: (1 - 0.5)^2 = 0.25 (ease-out)");
            Check.Near(0.04f, MixFeel.Flash01(0.8f * d, d), 1e-5f, "80%: (1 - 0.8)^2 = 0.04");
            Check.Near(0f, MixFeel.Flash01(d, d), 0f, "at duration the flash is over");
            Check.Near(0f, MixFeel.Flash01(d + 1f, d), 0f, "after duration 0");
            Check.Near(0f, MixFeel.Flash01(0.1f, 0f), 0f, "zero duration -> 0");
            Check.Near(0f, MixFeel.Flash01(0.1f, -1f), 0f, "negative duration -> 0");
            Check.Near(0f, MixFeel.Flash01(float.NaN, d), 0f, "NaN elapsed -> 0");
            Check.Near(0f, MixFeel.Flash01(0.1f, float.NaN), 0f, "NaN duration -> 0");
            Check.Near(0f, MixFeel.Flash01(0.1f, float.PositiveInfinity), 0f, "infinite duration -> 0");
            // strictly decreasing inside the window
            float prev = 2f;
            for (int i = 0; i <= 10; i++)
            {
                float v = MixFeel.Flash01(i * d / 10f, d);
                Check.True(v < prev, "Flash01 decreases monotonically at step " + i);
                Check.True(v >= 0f && v <= 1f, "Flash01 stays in 0..1");
                prev = v;
            }

            Check.Near(1.10f, MixFeel.PulseScale(0f, d, MixFeel.PerfectPulseAmount), 1e-6f, "PulseScale pops to 1 + amount at elapsed 0");
            Check.Near(1.025f, MixFeel.PulseScale(0.5f * d, d, 0.10f), 1e-5f, "PulseScale mid-window = 1 + amount * Flash01(0.5d) = 1 + 0.10 * 0.25");
            Check.Near(1f, MixFeel.PulseScale(d, d, 0.10f), 1e-6f, "PulseScale settles at 1");
            Check.Near(1f, MixFeel.PulseScale(0.1f, d, float.NaN), 1f, "NaN amount -> 1");
            Check.Near(0.9f, MixFeel.PulseScale(0f, d, -0.1f), 1e-6f, "negative amount is a squash");
        }

        private static void MixFeel_FlashParams_PerStamp_Colors()
        {
            Check.Near(0.45f, MixFeel.FlashSeconds(ShakeStamp.Perfect), 1e-6f, "Perfect flash 0.45 s");
            Check.Near(0.34f, MixFeel.FlashSeconds(ShakeStamp.Good), 1e-6f, "Good flash 0.34 s");
            Check.Near(0.42f, MixFeel.FlashSeconds(ShakeStamp.Miss), 1e-6f, "Miss flash 0.42 s");
            Check.Near(0f, MixFeel.FlashSeconds(ShakeStamp.None), 0f, "None: no flash");
            Check.Near(0.10f, MixFeel.PulseAmount(ShakeStamp.Perfect), 1e-6f, "Perfect pulse 0.10");
            Check.Near(0.05f, MixFeel.PulseAmount(ShakeStamp.Good), 1e-6f, "Good pulse 0.05");
            Check.Near(0f, MixFeel.PulseAmount(ShakeStamp.Miss), 0f, "Miss does not pulse (it wobbles)");
            Check.True(MixFeel.Wobbles(ShakeStamp.Miss), "Miss wobbles");
            Check.False(MixFeel.Wobbles(ShakeStamp.Perfect) || MixFeel.Wobbles(ShakeStamp.Good) || MixFeel.Wobbles(ShakeStamp.None), "only Miss wobbles");
            Check.True(MixFeel.FlashSeconds(ShakeStamp.Perfect) > MixFeel.FlashSeconds(ShakeStamp.Miss), "Perfect flash outlasts Miss");
            Check.True(MixFeel.FlashSeconds(ShakeStamp.Miss) < 0.8f && MixFeel.FlashSeconds(ShakeStamp.Perfect) < 0.8f, "flashes end inside the 0.8 s stamp");

            // flash colours: Perfect amber, Good cream, Miss red, None white
            MixRgb p = MixFeel.FlashColor(ShakeStamp.Perfect), g = MixFeel.FlashColor(ShakeStamp.Good), m = MixFeel.FlashColor(ShakeStamp.Miss);
            Check.Near(1f, p.R, 1e-4f, "Perfect flash R 1.0"); Check.Near(0.82353f, p.G, 1e-4f, "Perfect flash G (amber)"); Check.Near(0.47843f, p.B, 1e-4f, "Perfect flash B (amber)");
            Check.True(p.R > p.G && p.G > p.B, "amber: R > G > B");
            Check.Near(0.96078f, g.R, 1e-4f, "Good flash cream R"); Check.Near(0.94510f, g.G, 1e-4f, "Good flash cream G"); Check.Near(0.90196f, g.B, 1e-4f, "Good flash cream B");
            Check.True(m.R > m.G && m.B < m.G && m.R > 0.9f, "Miss flash is red (R high, G/B lower)");
            MixRgb white = MixFeel.FlashColor(ShakeStamp.None);
            Check.Near(1f, white.R + white.G + white.B, 3f, "None -> white");
            Check.Equal("#FFD27A", MixFeel.FlashHex(ShakeStamp.Perfect), "Perfect hex");
            Check.Equal("#F5F1E6", MixFeel.FlashHex(ShakeStamp.Good), "Good hex");
            Check.Equal("#FF9A8C", MixFeel.FlashHex(ShakeStamp.Miss), "Miss hex");
            Check.Equal("#FFFFFF", MixFeel.FlashHex(ShakeStamp.None), "None hex");
            Check.True(MixFeel.PerfectCompanionWeight > 0f && MixFeel.PerfectCompanionWeight < 0.5f, "Perfect companion weight subtle");
            Check.True(MixFeel.GoodCompanionWeight > 0f && MixFeel.GoodCompanionWeight < 0.5f, "Good companion weight subtle");
        }

        private static void MixFeel_Wobble_And_ShakeBurst()
        {
            Check.Near(0f, MixFeel.WobbleDegrees(0f), 1e-6f, "wobble 0 at the hit frame");
            Check.Near(0f, MixFeel.WobbleDegrees(MixFeel.WobbleSeconds), 0f, "wobble ends at duration");
            Check.Near(0f, MixFeel.WobbleDegrees(MixFeel.WobbleSeconds + 0.5f), 0f, "wobble 0 after duration");
            Check.Near(0f, MixFeel.WobbleDegrees(-0.05f), 0f, "negative elapsed -> 0");
            Check.Near(0f, MixFeel.WobbleDegrees(float.NaN), 0f, "NaN -> 0");
            float w04 = MixFeel.WobbleDegrees(0.04f);
            Check.True(Math.Abs(w04) > 0.5f && Math.Abs(w04) <= MixFeel.WobbleAmplitudeDegrees, "non-zero wobble at 0.04 s inside +-5 deg: " + w04.ToString("0.000"));
            Check.Near(MixFeel.WobbleDegrees(0.04f, MixFeel.WobbleSeconds, MixFeel.WobbleAmplitudeDegrees, MixFeel.WobbleFrequencyHz), w04, 1e-6f, "default overload == explicit constants");
            Check.Near(0f, MixFeel.WobbleDegrees(0.05f), 1e-4f, "10 Hz wobble crosses zero at 0.05 s (sin(pi))");
            // damped: later half-cycle peaks are smaller than earlier ones
            float early = 0f, late = 0f;
            for (int i = 0; i < 150; i++)
            {
                float t = i * 0.002f;
                float v = Math.Abs(MixFeel.WobbleDegrees(t));
                Check.True(v <= MixFeel.WobbleAmplitudeDegrees + 1e-4f, "wobble never exceeds its amplitude");
                if (t < 0.15f && v > early) early = v;
                if (t >= 0.15f && v > late) late = v;
            }
            Check.True(late < early, "wobble is damped (second half smaller than the first)");
            Check.Near(0f, MixFeel.WobbleDegrees(0.04f, 0.3f, float.NaN, 10f), 0f, "NaN amplitude -> 0");
            Check.Near(0f, MixFeel.WobbleDegrees(0.04f, 0f, 5f, 10f), 0f, "zero duration -> 0");

            Check.Near(1f, MixFeel.ShakeBurstWave(0.25f / 3.5f, 3.5f), 1e-4f, "burst wave peaks at a quarter period");
            Check.Near(0f, MixFeel.ShakeBurstWave(0f, 3.5f), 0f, "burst wave 0 at t 0");
            Check.Near(-1f, MixFeel.ShakeBurstWave(0.75f / 3.5f, 3.5f), 1e-4f, "burst wave trough at three quarters");
            Check.Near(0f, MixFeel.ShakeBurstWave(float.NaN, 3.5f), 0f, "burst NaN -> 0");
        }

        private static void MixFeel_Bob_And_Sway()
        {
            Check.Near(0f, MixFeel.BobOffset(0f, 0.01f, 2f), 0f, "bob 0 at t 0");
            Check.Near(0.01f, MixFeel.BobOffset(0.25f / 2f, 0.01f, 2f), 1e-5f, "bob = amplitude * sin(2*pi*f*t)");
            Check.Near(0f, MixFeel.BobOffset(float.NaN, 0.01f, 2f), 0f, "bob NaN t -> 0");
            Check.Near(0f, MixFeel.BobOffset(0.1f, float.NaN, 2f), 0f, "bob NaN amplitude -> 0");
            Check.Near(0f, MixFeel.BobOffset(0.1f, 0.01f, float.PositiveInfinity), 0f, "bob infinite frequency -> 0");
            // default overload scaled by amount01
            Check.Near(0f, MixFeel.BobOffset(0.3f, 0f), 0f, "amount 0 -> no bob");
            float maxBob = 0f;
            for (int i = 0; i < 200; i++)
            {
                float v = Math.Abs(MixFeel.BobOffset(i * 0.01f, 0.5f));
                if (v > maxBob) maxBob = v;
            }
            Check.True(maxBob <= MixFeel.PourBobAmplitude * 0.5f + 1e-6f && maxBob > MixFeel.PourBobAmplitude * 0.45f, "default bob bounded by amplitude * amount01");
            Check.Near(MixFeel.BobOffset(0.3f, 1f), MixFeel.BobOffset(0.3f, MixFeel.PourBobAmplitude, MixFeel.PourBobFrequencyHz), 1e-6f, "BobOffset(t, 1) == full amplitude");
            Check.Near(MixFeel.BobOffset(0.3f, 5f), MixFeel.BobOffset(0.3f, 1f), 1e-6f, "amount clamped to 1");

            Check.Near(0f, MixFeel.SwayDegrees(0f, 1f), 0f, "sway 0 at t 0");
            Check.Near(0f, MixFeel.SwayDegrees(0.3f, 0f), 0f, "amount 0 -> no sway");
            float maxSway = 0f, atQuarter = 0f;
            for (int i = 0; i < 400; i++)
            {
                float t = i * 0.005f;
                float v = Math.Abs(MixFeel.SwayDegrees(t, 1f));
                if (v > maxSway) maxSway = v;
            }
            atQuarter = MixFeel.SwayDegrees(0.25f / MixFeel.PourSwayFrequencyHz, 1f);
            Check.Near(MixFeel.PourSwayAmplitudeDegrees, atQuarter, 1e-3f, "sway peaks at +1.4 deg a quarter period in");
            Check.True(maxSway <= MixFeel.PourSwayAmplitudeDegrees + 1e-4f, "sway bounded by +-1.4 deg");
            Check.True(MixFeel.SwayDegrees(0.14f, 0.5f) < MixFeel.SwayDegrees(0.14f, 1f), "sway scales with amount01");
            Check.Near(0f, MixFeel.SwayDegrees(float.NaN, 1f), 0f, "sway NaN -> 0");
            Check.Near(MixFeel.SwayDegrees(0.14f, 3f), MixFeel.SwayDegrees(0.14f, 1f), 1e-6f, "amount clamped to 1");
        }

        private static void MixFeel_EaseOutToward()
        {
            float half = MixFeel.SwayHalfLifeSeconds;
            Check.Near(1f, MixFeel.EaseOutToward(1f, 0f, 0f, half), 0f, "dt 0 -> unchanged");
            Check.Near(1f, MixFeel.EaseOutToward(1f, 0f, -0.1f, half), 0f, "negative dt -> unchanged");
            Check.Near(0f, MixFeel.EaseOutToward(1f, 0f, 0.016f, 0f), 0f, "bad half-life snaps to target");
            Check.Near(0f, MixFeel.EaseOutToward(1f, 0f, 0.016f, float.NaN), 0f, "NaN half-life snaps to target");
            Check.Near(0.5f, MixFeel.EaseOutToward(1f, 0f, half, half), 1e-5f, "after one half-life half the distance remains");
            Check.Near(0.25f, MixFeel.EaseOutToward(1f, 0f, 2f * half, half), 1e-5f, "after two half-lives a quarter remains");
            Check.Near(0.75f, MixFeel.EaseOutToward(0f, 1f, 2f * half, half), 1e-5f, "eases up to a target too (75% there after two half-lives)");
            Check.Near(0.7f, MixFeel.EaseOutToward(0.7f, 0.7f, 0.016f, half), 0f, "already at target stays exact");
            // frame-rate independence: 10 small steps == one big step
            float big = MixFeel.EaseOutToward(1f, 0f, 0.1f, half);
            float small = 1f;
            for (int i = 0; i < 10; i++) small = MixFeel.EaseOutToward(small, 0f, 0.01f, half);
            Check.Near(big, small, 1e-4f, "frame-rate independent (10 x 0.01 s == 0.1 s)");
            // monotone approach + eventual snap to exact target
            float v = 1f, prev = 1f;
            bool monotone = true;
            for (int i = 0; i < 200; i++)
            {
                v = MixFeel.EaseOutToward(v, 0f, 0.016f, half);
                if (v > prev + 1e-7f) monotone = false;
                prev = v;
            }
            Check.True(monotone, "eases monotonically toward the target");
            Check.True(v == 0f, "snaps exactly to the target once inside the epsilon: " + v.ToString("0.######"));
            Check.Near(0.5f, MixFeel.EaseOutToward(float.NaN, 0.5f, 0.016f, half), 1e-6f, "NaN current -> target");
            Check.Near(0.3f, MixFeel.EaseOutToward(0.3f, float.NaN, 0.016f, half), 1e-6f, "NaN target -> current");
        }

        private static void MixFeel_Tiers_FromQuality_Percent_Stamp()
        {
            Check.Equal(MixTier.Flat, MixFeel.TierFor(0.8f), "0.8 -> Flat");
            Check.Equal(MixTier.Solid, MixFeel.TierFor(1.0f), "1.0 -> Solid");
            Check.Equal(MixTier.Perfect, MixFeel.TierFor(1.2f), "1.2 -> Perfect");
            Check.Equal(MixTier.Flat, MixFeel.TierFor(0.899f), "just under 0.9 -> Flat");
            Check.Equal(MixTier.Solid, MixFeel.TierFor(0.9f), "0.9 midpoint -> Solid");
            Check.Equal(MixTier.Solid, MixFeel.TierFor(1.099f), "just under 1.1 -> Solid");
            Check.Equal(MixTier.Perfect, MixFeel.TierFor(1.1f), "1.1 midpoint -> Perfect");
            Check.Equal(MixTier.Perfect, MixFeel.TierFor(1.25f), "Legend 1.25 -> Perfect");
            Check.Equal(MixTier.Flat, MixFeel.TierFor(float.NaN), "NaN quality -> Flat");
            Check.Equal(MixTier.Flat, MixFeel.TierFor(0f), "zero quality -> Flat");
            Check.Equal(MixTier.Flat, MixFeel.TierFor(-1f), "negative quality -> Flat");

            Check.Equal(MixTier.Flat, MixFeel.TierForPercent(80f), "80% -> Flat");
            Check.Equal(MixTier.Solid, MixFeel.TierForPercent(100f), "100% -> Solid");
            Check.Equal(MixTier.Perfect, MixFeel.TierForPercent(120f), "120% -> Perfect");
            Check.Equal(MixTier.Flat, MixFeel.TierForPercent(89.9f), "89.9% -> Flat");
            Check.Equal(MixTier.Solid, MixFeel.TierForPercent(90f), "90% -> Solid");
            Check.Equal(MixTier.Solid, MixFeel.TierForPercent(109.9f), "109.9% -> Solid");
            Check.Equal(MixTier.Perfect, MixFeel.TierForPercent(110f), "110% -> Perfect");
            Check.Equal(MixTier.Flat, MixFeel.TierForPercent(float.NaN), "NaN percent -> Flat");

            Check.Equal(MixTier.Perfect, MixFeel.TierForStamp(ShakeStamp.Perfect), "Perfect stamp -> Perfect tier");
            Check.Equal(MixTier.Solid, MixFeel.TierForStamp(ShakeStamp.Good), "Good stamp -> Solid tier");
            Check.Equal(MixTier.Flat, MixFeel.TierForStamp(ShakeStamp.Miss), "Miss stamp -> Flat tier");
            Check.Equal(MixTier.Flat, MixFeel.TierForStamp(ShakeStamp.None), "None -> Flat (safe default)");
            Check.Equal(MixTier.Flat, MixFeel.TierForStamp((ShakeStamp)99), "unknown stamp -> Flat");

            Check.Equal("Flat", MixFeel.TierLabel(MixTier.Flat), "label Flat");
            Check.Equal("Solid", MixFeel.TierLabel(MixTier.Solid), "label Solid");
            Check.Equal("Perfect", MixFeel.TierLabel(MixTier.Perfect), "label Perfect");
            Check.Equal("Flat", MixFeel.TierLabel((MixTier)99), "unknown tier label -> Flat");
            Check.Equal("#B3A486", MixFeel.TierHex(MixTier.Flat), "Flat hex");
            Check.Equal("#F5F1E6", MixFeel.TierHex(MixTier.Solid), "Solid hex (cream)");
            Check.Equal("#FFD27A", MixFeel.TierHex(MixTier.Perfect), "Perfect hex (gold)");
            MixRgb flat = MixFeel.TierColor(MixTier.Flat), solid = MixFeel.TierColor(MixTier.Solid), perfect = MixFeel.TierColor(MixTier.Perfect);
            Check.Near(0.70196f, flat.R, 1e-4f, "Flat colour #B3A486 R"); Check.Near(0.64314f, flat.G, 1e-4f, "Flat colour G"); Check.Near(0.52549f, flat.B, 1e-4f, "Flat colour B");
            Check.Near(0.96078f, solid.R, 1e-4f, "Solid colour cream R"); Check.Near(0.90196f, solid.B, 1e-4f, "Solid colour cream B");
            Check.Near(1f, perfect.R, 1e-4f, "Perfect colour gold R"); Check.Near(0.47843f, perfect.B, 1e-4f, "Perfect colour gold B");
        }

        private static void MixFeel_TierTint_Emission_Light()
        {
            MixRgb flat = MixFeel.TierTint(MixTier.Flat), solid = MixFeel.TierTint(MixTier.Solid), perfect = MixFeel.TierTint(MixTier.Perfect);
            // all in 0..1
            MixTier[] tiers = { MixTier.Flat, MixTier.Solid, MixTier.Perfect };
            MixRgb[] tints = { flat, solid, perfect };
            for (int i = 0; i < tiers.Length; i++)
            {
                MixRgb t = tints[i];
                Check.True(t.R >= 0f && t.R <= 1f && t.G >= 0f && t.G <= 1f && t.B >= 0f && t.B <= 1f, MixFeel.TierLabel(tiers[i]) + " tint stays in 0..1");
            }
            // Flat = darker, duller; Solid = near-neutral; Perfect = warm gold
            Check.True(flat.R + flat.G + flat.B < solid.R + solid.G + solid.B - 0.2f, "Flat tint is clearly darker than Solid");
            Check.True(flat.R < 0.75f && flat.G < 0.75f && flat.B < 0.7f, "Flat tint is dull (< 0.75 channels)");
            Check.True(solid.R > 0.95f && solid.G > 0.95f && solid.B > 0.9f, "Solid tint is near-neutral cream");
            Check.True(solid.R - solid.B < 0.1f, "Solid stays close to neutral (subtle)");
            Check.True(perfect.R - perfect.B > solid.R - solid.B + 0.15f, "Perfect is visibly warmer (gold) than Solid");
            Check.True(perfect.R > perfect.G && perfect.G > perfect.B, "Perfect tint is warm: R > G > B");
            Check.Near(1f, perfect.R, 0.002f, "Perfect tint keeps full R");
            Check.True(MixFeel.TierTintBlend(MixTier.Perfect) > MixFeel.TierTintBlend(MixTier.Solid), "Perfect tint blend stronger than Solid");
            Check.True(MixFeel.TierTintBlend(MixTier.Flat) > MixFeel.TierTintBlend(MixTier.Solid), "Flat tint rewrites the bottle more than Solid");

            Check.Near(0f, MixFeel.TierEmission(MixTier.Flat), 0f, "Flat: no emission");
            Check.Near(0.10f, MixFeel.TierEmission(MixTier.Solid), 1e-6f, "Solid: faint emission 0.10");
            Check.Near(0.42f, MixFeel.TierEmission(MixTier.Perfect), 1e-6f, "Perfect: glow emission 0.42");
            Check.True(MixFeel.TierEmission(MixTier.Flat) < MixFeel.TierEmission(MixTier.Solid) && MixFeel.TierEmission(MixTier.Solid) < MixFeel.TierEmission(MixTier.Perfect), "emission rises with tier");
            Check.Near(0f, MixFeel.TierEmission((MixTier)99), 0f, "unknown tier -> no emission");

            Check.Near(0.85f, MixFeel.TierLightScale(MixTier.Flat, 0f), 1e-5f, "Flat light rests dim (0.85)");
            Check.Near(0.85f, MixFeel.TierLightScale(MixTier.Flat, 1f), 1e-5f, "Flat light does not pulse");
            Check.Near(1.0f, MixFeel.TierLightScale(MixTier.Solid, 0f), 1e-5f, "Solid light rests at 1.0");
            Check.Near(1.15f, MixFeel.TierLightScale(MixTier.Solid, 1f), 1e-5f, "Solid light pulses +0.15");
            Check.Near(1.10f, MixFeel.TierLightScale(MixTier.Perfect, 0f), 1e-5f, "Perfect light rests at 1.10");
            Check.Near(1.65f, MixFeel.TierLightScale(MixTier.Perfect, 1f), 1e-5f, "Perfect light pulses +0.55");
            Check.Near(1.65f, MixFeel.TierLightScale(MixTier.Perfect, 5f), 1e-5f, "pulse clamped to 1");
            Check.Near(1.10f, MixFeel.TierLightScale(MixTier.Perfect, -2f), 1e-5f, "pulse clamped to 0");
            Check.Near(1.10f, MixFeel.TierLightScale(MixTier.Perfect, float.NaN), 1e-5f, "NaN pulse -> rest");
            MixRgb baseL = new MixRgb(0.9f, 0.9f, 0.9f);
            MixRgb lc = MixFeel.TierLightColor(MixTier.Perfect, baseL);
            MixRgb expect = MixFeel.Blend(baseL, MixFeel.TierColor(MixTier.Perfect), MixFeel.TierTintBlend(MixTier.Perfect));
            Check.Near(expect.R, lc.R, 1e-6f, "light colour = base blended toward the tier colour (R)");
            Check.Near(expect.G, lc.G, 1e-6f, "light colour (G)");
            Check.Near(expect.B, lc.B, 1e-6f, "light colour (B)");
            Check.True(lc.R > lc.B, "Perfect light blends warm");
            MixRgb blend = MixFeel.Blend(new MixRgb(0f, 0f, 0f), new MixRgb(1f, 0.5f, 0f), 0.5f);
            Check.Near(0.5f, blend.R, 1e-6f, "Blend midpoint R"); Check.Near(0.25f, blend.G, 1e-6f, "Blend midpoint G");
            Check.Near(1f, MixFeel.Blend(new MixRgb(0f, 0f, 0f), new MixRgb(1f, 1f, 1f), 7f).R, 1e-6f, "Blend clamps t to 1");
            Check.Near(0f, MixFeel.Blend(new MixRgb(0f, 0f, 0f), new MixRgb(1f, 1f, 1f), float.NaN).R, 1e-6f, "Blend NaN t -> a");
            Check.Near(0f, MixFeel.Clamp01(float.NaN), 0f, "Clamp01 NaN -> 0"); Check.Near(1f, MixFeel.Clamp01(3f), 0f, "Clamp01 high"); Check.Near(0.3f, MixFeel.Clamp01(0.3f), 0f, "Clamp01 mid");
        }

        private static void MixFeel_MissLines_Funny_Deterministic_Bounded()
        {
            Check.True(MixFeel.MissLineCount >= 6, "at least 6 miss flavour lines: " + MixFeel.MissLineCount);
            Check.True(MixFeel.MaxMissLineChars <= 44, "miss lines fit under the stamp (<= 44 chars)");
            HashSet<string> seen = new HashSet<string>();
            for (int i = 0; i < MixFeel.MissLineCount; i++)
            {
                string line = MixFeel.MissLine(i);
                Check.False(string.IsNullOrEmpty(line), "line " + i + " non-empty");
                Check.True(line.Length <= MixFeel.MaxMissLineChars, "line " + i + " within MaxMissLineChars: " + line.Length);
                Check.Equal(line.Trim(), line, "line " + i + " trimmed");
                Check.True(seen.Add(line), "line " + i + " distinct");
            }
            // deterministic + wraps both ways
            Check.Equal(MixFeel.MissLine(3), MixFeel.MissLine(3), "deterministic");
            Check.Equal(MixFeel.MissLine(1), MixFeel.MissLine(1 + MixFeel.MissLineCount), "seed wraps over the list");
            Check.Equal(MixFeel.MissLine(MixFeel.MissLineCount - 1), MixFeel.MissLine(-1), "negative seed wraps");
            Check.Equal(MixFeel.MissLine(0), MixFeel.MissLine(-MixFeel.MissLineCount), "negative multiple wraps to 0");
            // every slot is reachable
            HashSet<string> cycled = new HashSet<string>();
            for (int i = 0; i < MixFeel.MissLineCount; i++) cycled.Add(MixFeel.MissLine(i));
            Check.Equal(MixFeel.MissLineCount, cycled.Count, "all lines reachable by seed");
            // streak varies the pick deterministically
            Check.Equal(MixFeel.MissLine(7 + 2 * 3), MixFeel.MissLine(7, 2), "MissLine(seed, streak) = MissLine(seed + streak*3)");
            Check.Equal(MixFeel.MissLine(7 + (-5 < 0 ? 0 : -5) * 3), MixFeel.MissLine(7, -5), "negative streak clamps to 0");
            Check.True(MixFeel.MissLine(0) != MixFeel.MissLine(0, 1), "a miss streak changes the line (variety)");
            // FeedbackLine: Miss only; existing stamp texts stay untouched for Perfect / Good
            Check.True(MixFeel.HasFeedbackLine(ShakeStamp.Miss), "Miss has a flavour line");
            Check.False(MixFeel.HasFeedbackLine(ShakeStamp.Perfect) || MixFeel.HasFeedbackLine(ShakeStamp.Good) || MixFeel.HasFeedbackLine(ShakeStamp.None), "Perfect / Good / None keep the plain stamp");
            Check.Equal("", MixFeel.FeedbackLine(ShakeStamp.Perfect, 4), "no line for Perfect");
            Check.Equal("", MixFeel.FeedbackLine(ShakeStamp.Good, 4), "no line for Good");
            Check.Equal("", MixFeel.FeedbackLine(ShakeStamp.None, 4), "no line for None");
            string miss = MixFeel.FeedbackLine(ShakeStamp.Miss, 4);
            Check.False(string.IsNullOrEmpty(miss), "Miss feedback line non-empty");
            Check.Equal(MixFeel.MissLine(4), miss, "Miss feedback line = MissLine(seed)");
            // two known starters are in the rotation (funny, not punishing)
            HashSet<string> all = new HashSet<string>();
            for (int i = 0; i < MixFeel.MissLineCount; i++) all.Add(MixFeel.MissLine(i));
            Check.True(all.Contains("Ugly pour — still sells."), "includes 'Ugly pour — still sells.'");
            Check.True(all.Contains("Shaken like a paint mixer."), "includes 'Shaken like a paint mixer.'");
        }
    }
}
