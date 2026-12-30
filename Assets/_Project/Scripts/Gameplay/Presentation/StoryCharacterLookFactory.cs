using System;
using System.Collections.Generic;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Stylized indie-AAA 3D procedural character rig factory for named story NPCs.
    /// Constructs unmistakable, articulated human figures (grounded boots, trousers, tailored
    /// Coat / Suit / Jacket / Vest / Hoodie torsos with lapels &amp; belts, shoulders/sleeves/hands,
    /// expressive sculpted heads with hair/hats &amp; eyewear, emissive lapel badge, and a clean 3D
    /// faction beacon ring) with zero colliders on visual limbs and full material tracking.
    /// </summary>
    public static class StoryCharacterLookFactory
    {
        private const string UrpLitShader = "Universal Render Pipeline/Lit";
        private const string UrpSimpleLitShader = "Universal Render Pipeline/Simple Lit";
        private const string StandardShader = "Standard";
        private const string EmissiveGlowShader = "Underlord/EmissiveGlow";

        private static readonly Color[] SkinTones =
        {
            new Color(0.92f, 0.77f, 0.66f, 1f), // Fair warm
            new Color(0.85f, 0.68f, 0.55f, 1f), // Light olive
            new Color(0.76f, 0.57f, 0.43f, 1f), // Golden tan
            new Color(0.64f, 0.45f, 0.33f, 1f), // Warm caramel
            new Color(0.49f, 0.33f, 0.23f, 1f), // Deep chestnut
            new Color(0.36f, 0.24f, 0.17f, 1f)  // Rich umber
        };

        private static readonly Color[] HairTones =
        {
            new Color(0.10f, 0.09f, 0.09f, 1f), // Jet black
            new Color(0.22f, 0.14f, 0.09f, 1f), // Espresso
            new Color(0.38f, 0.23f, 0.13f, 1f), // Chestnut
            new Color(0.56f, 0.39f, 0.22f, 1f), // Sandy blonde
            new Color(0.46f, 0.18f, 0.11f, 1f), // Auburn
            new Color(0.55f, 0.56f, 0.59f, 1f), // Salt & pepper silver
            new Color(0.17f, 0.16f, 0.18f, 1f)  // Charcoal
        };

        private enum ArchetypeKind
        {
            Coat = 0,
            Suit = 1,
            Jacket = 2,
            Vest = 3,
            Hoodie = 4
        }

        private enum HeadwearKind
        {
            Fedora = 0,
            Beanie = 1,
            SlickHair = 2,
            BobHair = 3
        }

        private enum EyewearKind
        {
            None = 0,
            Sunglasses = 1,
            Glasses = 2
        }

        private struct PaletteSet
        {
            public Material PrimaryCloth;
            public Material PrimaryDark;
            public Material AccentCloth;
            public Material Shirt;
            public Material Trouser;
            public Material Leather;
            public Material Boot;
            public Material Skin;
            public Material SkinShadow;
            public Material Hair;
            public Material HatMain;
            public Material Metal;
            public Material EyeDark;
            public Material EyeWhite;
            public Material LensDark;
            public Material LensClear;
            public Material EmissiveBadge;
            public Material EmissiveBeacon;
        }

        /// <summary>
        /// Builds a complete stylized 3D human character rig under <paramref name="parent"/>,
        /// tracks every created <see cref="Material"/> in <paramref name="ownedMaterials"/>,
        /// and attaches a configured <see cref="StoryNpcIdleAnimator"/>.
        /// </summary>
        public static GameObject BuildCharacter(
            string characterId,
            string archetype,
            Color primary,
            Color accent,
            Transform parent,
            List<Material> ownedMaterials)
        {
            string safeId = string.IsNullOrEmpty(characterId) ? "story_npc" : characterId;
            uint hash = StableHash(safeId);
            ArchetypeKind kind = ParseArchetype(archetype, hash);
            bool feminineStyle = IsFeminineSilhouette(safeId, hash);

            GameObject root = new GameObject("StoryRig_" + safeId);
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;

            // Subtle deterministic stature variation while staying firmly grounded at y = 0.
            float heightScale = 0.96f + ((hash & 0xFFu) / 255f) * 0.08f;
            float widthScale = (feminineStyle ? 0.93f : 1.00f) + (((hash >> 8) & 0xFFu) / 255f) * 0.07f;
            root.transform.localScale = new Vector3(widthScale, heightScale, widthScale);

            PaletteSet pal = CreatePalette(primary, accent, kind, hash, ownedMaterials);

            // 1. Clean 3D Faction Color Beacon Ring at feet + subtle floating pip above head.
            Transform feetBeacon = BuildFeetBeaconRing(root.transform, pal.EmissiveBeacon);
            Transform headBeacon = BuildOverheadBeacon(root.transform, pal.EmissiveBeacon);

            // 2. Articulated Body Pivot (grounded at y = 0).
            Transform bodyPivot = CreatePivot(root.transform, "BodyPivot", Vector3.zero);

            // 3. Grounded Boots & Trousers (hips at y = 0.86, boot soles flush at y = 0.00).
            Transform leftLeg = BuildLeg(bodyPivot, "LeftLegPivot", -0.115f, pal);
            Transform rightLeg = BuildLeg(bodyPivot, "RightLegPivot", 0.115f, pal);

            // 4. Tailored Torso (Coat / Suit / Jacket / Vest / Hoodie) with belt, lapels, scarf/collar, badge.
            Transform torsoPivot = CreatePivot(bodyPivot, "TorsoPivot", new Vector3(0f, 0.86f, 0f));
            BuildTorso(torsoPivot, kind, feminineStyle, pal);

            // 5. Shoulders, Sleeves & Hands (pivoted at shoulder height y = 0.51 above torso waist -> world y = 1.37).
            float shoulderX = feminineStyle ? 0.235f : 0.265f;
            Material upperSleeveMat = (kind == ArchetypeKind.Vest) ? pal.Shirt : pal.PrimaryCloth;
            Material cuffMat = (kind == ArchetypeKind.Jacket || kind == ArchetypeKind.Hoodie) ? pal.PrimaryDark : pal.Shirt;
            Transform leftArm = BuildArm(torsoPivot, "LeftArmPivot", -shoulderX, 0.51f, kind, upperSleeveMat, cuffMat, pal);
            Transform rightArm = BuildArm(torsoPivot, "RightArmPivot", shoulderX, 0.51f, kind, upperSleeveMat, cuffMat, pal);

            // 6. Neck & Sculpted Head Pivot (world y = 1.48).
            BuildNeck(torsoPivot, pal);
            Transform headPivot = CreatePivot(torsoPivot, "HeadPivot", new Vector3(0f, 0.62f, 0f));
            BuildHeadAndFace(headPivot, feminineStyle, pal);

            // 7. Distinct Hair / Hat (Fedora, Beanie, Slick Hair, Bob) & Eyewear (Sunglasses / Glasses).
            HeadwearKind headwear = ChooseHeadwear(kind, feminineStyle, hash);
            BuildHeadwear(headPivot, headwear, pal);

            EyewearKind eyewear = ChooseEyewear(kind, hash);
            BuildEyewear(headPivot, eyewear, pal);

            // 8. Lightweight Idle & Walk Animator.
            StoryNpcIdleAnimator animator = root.AddComponent<StoryNpcIdleAnimator>();
            float phaseOffset = ((hash >> 16) & 0xFFFFu) / 65535f * Mathf.PI * 2f;
            animator.Initialize(
                bodyPivot,
                torsoPivot,
                headPivot,
                leftArm,
                rightArm,
                leftLeg,
                rightLeg,
                feetBeacon,
                headBeacon,
                pal.EmissiveBeacon,
                pal.EmissiveBadge,
                phaseOffset);

            return root;
        }

        // ---------------------------------------------------------------------
        // Legs & Grounded Boots
        // ---------------------------------------------------------------------

        private static Transform BuildLeg(Transform parent, string name, float xOffset, PaletteSet pal)
        {
            Transform hip = CreatePivot(parent, name, new Vector3(xOffset, 0.86f, 0f));

            // Upper trouser (thigh)
            AddCyl(hip, "Thigh", new Vector3(0f, -0.20f, 0f), new Vector3(0.145f, 0.21f, 0.155f), Quaternion.identity, pal.Trouser);
            // Knee joint blend
            AddSphere(hip, "Knee", new Vector3(0f, -0.39f, 0.008f), new Vector3(0.132f, 0.11f, 0.138f), pal.Trouser);
            // Lower trouser (tapered calf)
            AddCyl(hip, "Calf", new Vector3(0f, -0.56f, -0.005f), new Vector3(0.122f, 0.18f, 0.128f), Quaternion.identity, pal.Trouser);
            // Trouser cuff hem
            AddCyl(hip, "TrouserCuff", new Vector3(0f, -0.715f, -0.005f), new Vector3(0.128f, 0.025f, 0.134f), Quaternion.identity, pal.PrimaryDark);

            // Grounded leather boot (bottom sits cleanly at local y = -0.86 -> world y = 0.00)
            AddCyl(hip, "BootAnkle", new Vector3(0f, -0.765f, 0f), new Vector3(0.115f, 0.065f, 0.125f), Quaternion.identity, pal.Boot);
            AddBox(hip, "BootVamp", new Vector3(0f, -0.818f, 0.042f), new Vector3(0.118f, 0.064f, 0.225f), Quaternion.identity, pal.Boot);
            AddSphere(hip, "BootToe", new Vector3(0f, -0.822f, 0.145f), new Vector3(0.112f, 0.056f, 0.090f), pal.Boot);
            // Thick rubber/leather sole flush at y = -0.86
            AddBox(hip, "BootSole", new Vector3(0f, -0.848f, 0.048f), new Vector3(0.124f, 0.024f, 0.255f), Quaternion.identity, pal.Leather);

            return hip;
        }

        // ---------------------------------------------------------------------
        // Tailored Torso Archetypes
        // ---------------------------------------------------------------------

        private static void BuildTorso(Transform torso, ArchetypeKind kind, bool feminineStyle, PaletteSet pal)
        {
            float chestW = feminineStyle ? 0.36f : 0.42f;
            float waistW = feminineStyle ? 0.29f : 0.35f;

            // Pelvis / hip block
            AddBox(torso, "Pelvis", new Vector3(0f, 0.03f, 0f), new Vector3(waistW + 0.02f, 0.14f, 0.21f), Quaternion.identity, pal.Trouser);

            // Leather belt & metallic buckle (shared tailored grounding)
            AddBox(torso, "BeltStrap", new Vector3(0f, 0.075f, 0f), new Vector3(waistW + 0.045f, 0.045f, 0.232f), Quaternion.identity, pal.Leather);
            AddBox(torso, "BeltBuckle", new Vector3(0f, 0.075f, 0.122f), new Vector3(0.068f, 0.052f, 0.018f), Quaternion.identity, pal.Metal);

            switch (kind)
            {
                case ArchetypeKind.Coat:
                    BuildCoatTorso(torso, chestW, waistW, pal);
                    break;
                case ArchetypeKind.Suit:
                    BuildSuitTorso(torso, chestW, waistW, pal);
                    break;
                case ArchetypeKind.Jacket:
                    BuildJacketTorso(torso, chestW, waistW, pal);
                    break;
                case ArchetypeKind.Vest:
                    BuildVestTorso(torso, chestW, waistW, pal);
                    break;
                case ArchetypeKind.Hoodie:
                    BuildHoodieTorso(torso, chestW, waistW, pal);
                    break;
            }
        }

        private static void BuildCoatTorso(Transform torso, float chestW, float waistW, PaletteSet pal)
        {
            // Tailored trench/overcoat torso
            AddBox(torso, "CoatChest", new Vector3(0f, 0.34f, 0f), new Vector3(chestW + 0.03f, 0.44f, 0.245f), Quaternion.identity, pal.PrimaryCloth);
            AddBox(torso, "CoatWaist", new Vector3(0f, 0.13f, 0f), new Vector3(waistW + 0.04f, 0.18f, 0.235f), Quaternion.identity, pal.PrimaryCloth);

            // Flared lower coat skirt (split panels so legs swing cleanly)
            AddBox(torso, "CoatSkirtBack", new Vector3(0f, -0.17f, -0.095f), new Vector3(waistW + 0.08f, 0.44f, 0.055f), Quaternion.Euler(4f, 0f, 0f), pal.PrimaryCloth);
            AddBox(torso, "CoatSkirtLeft", new Vector3(-0.145f, -0.16f, 0.025f), new Vector3(0.14f, 0.42f, 0.20f), Quaternion.Euler(0f, 0f, -5f), pal.PrimaryCloth);
            AddBox(torso, "CoatSkirtRight", new Vector3(0.145f, -0.16f, 0.025f), new Vector3(0.14f, 0.42f, 0.20f), Quaternion.Euler(0f, 0f, 5f), pal.PrimaryCloth);

            // Crisp shirt V-front + accent scarf tucked into collar
            AddBox(torso, "ShirtFront", new Vector3(0f, 0.42f, 0.118f), new Vector3(0.13f, 0.24f, 0.025f), Quaternion.identity, pal.Shirt);
            AddBox(torso, "ScarfCollar", new Vector3(0f, 0.54f, 0.02f), new Vector3(0.24f, 0.075f, 0.22f), Quaternion.identity, pal.AccentCloth);
            AddBox(torso, "ScarfDrape", new Vector3(0.03f, 0.41f, 0.132f), new Vector3(0.085f, 0.24f, 0.024f), Quaternion.Euler(0f, 0f, -6f), pal.AccentCloth);

            // Wide popped coat lapels
            AddBox(torso, "LapelLeft", new Vector3(-0.095f, 0.42f, 0.128f), new Vector3(0.095f, 0.24f, 0.026f), Quaternion.Euler(0f, 0f, 16f), pal.PrimaryDark);
            AddBox(torso, "LapelRight", new Vector3(0.095f, 0.42f, 0.128f), new Vector3(0.095f, 0.24f, 0.026f), Quaternion.Euler(0f, 0f, -16f), pal.PrimaryDark);

            // Shoulder epaulettes & double-breasted buttons
            AddBox(torso, "EpauletteL", new Vector3(-chestW * 0.46f, 0.568f, 0f), new Vector3(0.11f, 0.022f, 0.065f), Quaternion.Euler(0f, 0f, 8f), pal.PrimaryDark);
            AddBox(torso, "EpauletteR", new Vector3(chestW * 0.46f, 0.568f, 0f), new Vector3(0.11f, 0.022f, 0.065f), Quaternion.Euler(0f, 0f, -8f), pal.PrimaryDark);
            for (int i = 0; i < 3; i++)
            {
                float by = 0.19f + i * 0.085f;
                AddCyl(torso, "BtnL_" + i, new Vector3(-0.048f, by, 0.126f), new Vector3(0.022f, 0.008f, 0.022f), Quaternion.Euler(90f, 0f, 0f), pal.Metal);
                AddCyl(torso, "BtnR_" + i, new Vector3(0.048f, by, 0.126f), new Vector3(0.022f, 0.008f, 0.022f), Quaternion.Euler(90f, 0f, 0f), pal.Metal);
            }

            // Tiny emissive faction lapel pin
            AddBox(torso, "FactionPin", new Vector3(-0.105f, 0.455f, 0.145f), new Vector3(0.032f, 0.032f, 0.012f), Quaternion.Euler(0f, 0f, 45f), pal.EmissiveBadge);
        }

        private static void BuildSuitTorso(Transform torso, float chestW, float waistW, PaletteSet pal)
        {
            // Sharp tapered blazer
            AddBox(torso, "SuitChest", new Vector3(0f, 0.36f, 0f), new Vector3(chestW + 0.02f, 0.40f, 0.23f), Quaternion.identity, pal.PrimaryCloth);
            AddBox(torso, "SuitWaist", new Vector3(0f, 0.14f, 0f), new Vector3(waistW + 0.02f, 0.18f, 0.215f), Quaternion.identity, pal.PrimaryCloth);
            AddBox(torso, "SuitHem", new Vector3(0f, 0.02f, -0.01f), new Vector3(waistW + 0.035f, 0.13f, 0.22f), Quaternion.identity, pal.PrimaryCloth);

            // Crisp dress shirt V + silk accent tie
            AddBox(torso, "DressShirt", new Vector3(0f, 0.40f, 0.112f), new Vector3(0.145f, 0.28f, 0.022f), Quaternion.identity, pal.Shirt);
            AddBox(torso, "TieKnot", new Vector3(0f, 0.515f, 0.126f), new Vector3(0.044f, 0.042f, 0.022f), Quaternion.identity, pal.AccentCloth);
            AddBox(torso, "TieBlade", new Vector3(0f, 0.365f, 0.125f), new Vector3(0.052f, 0.26f, 0.014f), Quaternion.identity, pal.AccentCloth);

            // Notched suit lapels + back collar
            AddBox(torso, "SuitCollar", new Vector3(0f, 0.555f, -0.01f), new Vector3(0.22f, 0.055f, 0.19f), Quaternion.identity, pal.PrimaryDark);
            AddBox(torso, "LapelLeft", new Vector3(-0.088f, 0.405f, 0.120f), new Vector3(0.080f, 0.26f, 0.022f), Quaternion.Euler(0f, 0f, 15f), pal.PrimaryDark);
            AddBox(torso, "LapelRight", new Vector3(0.088f, 0.405f, 0.120f), new Vector3(0.080f, 0.26f, 0.022f), Quaternion.Euler(0f, 0f, -15f), pal.PrimaryDark);

            // Pocket square + suit buttons + emissive lapel pin
            AddBox(torso, "PocketSquare", new Vector3(0.122f, 0.405f, 0.120f), new Vector3(0.052f, 0.022f, 0.012f), Quaternion.Euler(0f, 0f, -10f), pal.AccentCloth);
            AddCyl(torso, "SuitBtn1", new Vector3(0f, 0.21f, 0.118f), new Vector3(0.020f, 0.008f, 0.020f), Quaternion.Euler(90f, 0f, 0f), pal.Metal);
            AddCyl(torso, "SuitBtn2", new Vector3(0f, 0.13f, 0.118f), new Vector3(0.020f, 0.008f, 0.020f), Quaternion.Euler(90f, 0f, 0f), pal.Metal);
            AddBox(torso, "FactionPin", new Vector3(-0.095f, 0.445f, 0.136f), new Vector3(0.028f, 0.028f, 0.012f), Quaternion.Euler(0f, 0f, 45f), pal.EmissiveBadge);
        }

        private static void BuildJacketTorso(Transform torso, float chestW, float waistW, PaletteSet pal)
        {
            // Cropped street / leather bomber jacket over tee
            AddBox(torso, "UnderShirt", new Vector3(0f, 0.31f, 0.01f), new Vector3(chestW - 0.04f, 0.44f, 0.205f), Quaternion.identity, pal.Shirt);
            AddBox(torso, "JacketLeft", new Vector3(-chestW * 0.27f, 0.34f, 0f), new Vector3(chestW * 0.52f, 0.44f, 0.242f), Quaternion.identity, pal.PrimaryCloth);
            AddBox(torso, "JacketRight", new Vector3(chestW * 0.27f, 0.34f, 0f), new Vector3(chestW * 0.52f, 0.44f, 0.242f), Quaternion.identity, pal.PrimaryCloth);
            AddBox(torso, "JacketBack", new Vector3(0f, 0.34f, -0.055f), new Vector3(chestW + 0.02f, 0.44f, 0.13f), Quaternion.identity, pal.PrimaryCloth);

            // Ribbed hem & stand collar with accent trim
            AddBox(torso, "JacketHem", new Vector3(0f, 0.125f, 0f), new Vector3(waistW + 0.05f, 0.065f, 0.238f), Quaternion.identity, pal.PrimaryDark);
            AddBox(torso, "StandCollar", new Vector3(0f, 0.555f, -0.015f), new Vector3(0.24f, 0.070f, 0.21f), Quaternion.identity, pal.PrimaryDark);
            AddBox(torso, "CollarAccent", new Vector3(0f, 0.562f, 0.085f), new Vector3(0.18f, 0.036f, 0.045f), Quaternion.identity, pal.AccentCloth);

            // Asymmetric leather lapels & zipper strip
            AddBox(torso, "ZipStripL", new Vector3(-0.048f, 0.33f, 0.124f), new Vector3(0.016f, 0.41f, 0.012f), Quaternion.identity, pal.Metal);
            AddBox(torso, "ZipStripR", new Vector3(0.048f, 0.33f, 0.124f), new Vector3(0.016f, 0.41f, 0.012f), Quaternion.identity, pal.Metal);
            AddBox(torso, "ShoulderStripeL", new Vector3(-chestW * 0.40f, 0.545f, 0f), new Vector3(0.085f, 0.028f, 0.246f), Quaternion.identity, pal.AccentCloth);
            AddBox(torso, "ShoulderStripeR", new Vector3(chestW * 0.40f, 0.545f, 0f), new Vector3(0.085f, 0.028f, 0.246f), Quaternion.identity, pal.AccentCloth);

            // Emissive chest patch
            AddBox(torso, "FactionBadge", new Vector3(0.115f, 0.43f, 0.126f), new Vector3(0.048f, 0.026f, 0.012f), Quaternion.identity, pal.EmissiveBadge);
        }

        private static void BuildVestTorso(Transform torso, float chestW, float waistW, PaletteSet pal)
        {
            // Tailored waistcoat over crisp shirt
            AddBox(torso, "ShirtBase", new Vector3(0f, 0.35f, 0f), new Vector3(chestW - 0.01f, 0.44f, 0.205f), Quaternion.identity, pal.Shirt);
            AddBox(torso, "VestBody", new Vector3(0f, 0.30f, 0f), new Vector3(chestW + 0.01f, 0.38f, 0.228f), Quaternion.identity, pal.PrimaryCloth);
            AddBox(torso, "VestWaist", new Vector3(0f, 0.13f, 0f), new Vector3(waistW + 0.02f, 0.12f, 0.220f), Quaternion.identity, pal.PrimaryCloth);

            // Shirt collar + accent cravat/necktie
            AddBox(torso, "ShirtCollar", new Vector3(0f, 0.555f, 0f), new Vector3(0.21f, 0.055f, 0.19f), Quaternion.identity, pal.Shirt);
            AddBox(torso, "AccentTie", new Vector3(0f, 0.46f, 0.116f), new Vector3(0.060f, 0.17f, 0.022f), Quaternion.identity, pal.AccentCloth);

            // Vest V-lapel trim
            AddBox(torso, "VestTrimL", new Vector3(-0.075f, 0.445f, 0.118f), new Vector3(0.045f, 0.19f, 0.018f), Quaternion.Euler(0f, 0f, 18f), pal.PrimaryDark);
            AddBox(torso, "VestTrimR", new Vector3(0.075f, 0.445f, 0.118f), new Vector3(0.045f, 0.19f, 0.018f), Quaternion.Euler(0f, 0f, -18f), pal.PrimaryDark);

            // Brass buttons + pocket-watch chain
            for (int i = 0; i < 4; i++)
            {
                AddCyl(torso, "VestBtn_" + i, new Vector3(0f, 0.14f + i * 0.065f, 0.118f), new Vector3(0.018f, 0.008f, 0.018f), Quaternion.Euler(90f, 0f, 0f), pal.Metal);
            }
            AddBox(torso, "WatchChain", new Vector3(0.072f, 0.19f, 0.120f), new Vector3(0.11f, 0.012f, 0.012f), Quaternion.Euler(0f, 0f, -16f), pal.Metal);

            // Emissive vest pin
            AddBox(torso, "FactionBadge", new Vector3(-0.105f, 0.41f, 0.122f), new Vector3(0.032f, 0.032f, 0.012f), Quaternion.Euler(0f, 0f, 45f), pal.EmissiveBadge);
        }

        private static void BuildHoodieTorso(Transform torso, float chestW, float waistW, PaletteSet pal)
        {
            // Structured street hoodie
            AddBox(torso, "HoodieBody", new Vector3(0f, 0.32f, 0f), new Vector3(chestW + 0.035f, 0.46f, 0.255f), Quaternion.identity, pal.PrimaryCloth);
            AddBox(torso, "HoodieHem", new Vector3(0f, 0.10f, 0f), new Vector3(waistW + 0.045f, 0.075f, 0.242f), Quaternion.identity, pal.PrimaryDark);

            // Kangaroo front pocket
            AddBox(torso, "KangarooPocket", new Vector3(0f, 0.19f, 0.132f), new Vector3(waistW - 0.02f, 0.13f, 0.032f), Quaternion.identity, pal.PrimaryDark);

            // Draped hood behind neck & drawstring cords
            AddBox(torso, "HoodDrape", new Vector3(0f, 0.545f, -0.045f), new Vector3(0.27f, 0.11f, 0.23f), Quaternion.Euler(14f, 0f, 0f), pal.PrimaryDark);
            AddBox(torso, "HoodCollarAccent", new Vector3(0f, 0.545f, 0.065f), new Vector3(0.22f, 0.065f, 0.085f), Quaternion.identity, pal.AccentCloth);
            AddCyl(torso, "DrawstringL", new Vector3(-0.045f, 0.455f, 0.134f), new Vector3(0.012f, 0.095f, 0.012f), Quaternion.identity, pal.Shirt);
            AddCyl(torso, "DrawstringR", new Vector3(0.045f, 0.455f, 0.134f), new Vector3(0.012f, 0.095f, 0.012f), Quaternion.identity, pal.Shirt);

            // Chest accent stripe & glowing street insignia
            AddBox(torso, "ChestStripe", new Vector3(0f, 0.37f, 0.130f), new Vector3(chestW + 0.038f, 0.048f, 0.012f), Quaternion.identity, pal.AccentCloth);
            AddBox(torso, "FactionEmblem", new Vector3(0f, 0.37f, 0.138f), new Vector3(0.055f, 0.032f, 0.012f), Quaternion.identity, pal.EmissiveBadge);
        }

        // ---------------------------------------------------------------------
        // Arms, Sleeves & Hands
        // ---------------------------------------------------------------------

        private static Transform BuildArm(
            Transform parent,
            string name,
            float xOffset,
            float yOffset,
            ArchetypeKind kind,
            Material sleeveMat,
            Material cuffMat,
            PaletteSet pal)
        {
            Transform shoulder = CreatePivot(parent, name, new Vector3(xOffset, yOffset, 0f));

            // Rounded shoulder cap
            AddSphere(shoulder, "ShoulderCap", new Vector3(0f, -0.02f, 0f), new Vector3(0.135f, 0.135f, 0.135f), sleeveMat);
            // Upper arm sleeve
            AddCyl(shoulder, "UpperArm", new Vector3(0f, -0.15f, 0f), new Vector3(0.110f, 0.145f, 0.110f), Quaternion.identity, sleeveMat);
            // Elbow bend
            AddSphere(shoulder, "Elbow", new Vector3(0f, -0.285f, 0.005f), new Vector3(0.096f, 0.096f, 0.096f), sleeveMat);

            // Forearm (rolled sleeves for Vest reveal skin forearm!)
            Material forearmMat = (kind == ArchetypeKind.Vest) ? pal.Skin : sleeveMat;
            if (kind == ArchetypeKind.Vest)
            {
                AddCyl(shoulder, "RolledCuff", new Vector3(0f, -0.315f, 0.008f), new Vector3(0.104f, 0.035f, 0.104f), Quaternion.identity, pal.Shirt);
            }
            AddCyl(shoulder, "Forearm", new Vector3(0f, -0.415f, 0.016f), new Vector3(0.088f, 0.130f, 0.088f), Quaternion.Euler(5f, 0f, 0f), forearmMat);

            if (kind != ArchetypeKind.Vest)
            {
                AddCyl(shoulder, "WristCuff", new Vector3(0f, -0.525f, 0.024f), new Vector3(0.092f, 0.024f, 0.092f), Quaternion.Euler(5f, 0f, 0f), cuffMat);
            }

            // Expressive stylized hand (palm + thumb silhouette)
            AddBox(shoulder, "HandPalm", new Vector3(0f, -0.585f, 0.030f), new Vector3(0.056f, 0.095f, 0.072f), Quaternion.identity, pal.Skin);
            float thumbSide = xOffset < 0f ? 0.026f : -0.026f;
            AddBox(shoulder, "HandThumb", new Vector3(thumbSide, -0.575f, 0.058f), new Vector3(0.024f, 0.048f, 0.030f), Quaternion.Euler(18f, 0f, 0f), pal.Skin);

            return shoulder;
        }

        // ---------------------------------------------------------------------
        // Neck, Sculpted Head, Hair / Hat & Eyewear
        // ---------------------------------------------------------------------

        private static void BuildNeck(Transform torso, PaletteSet pal)
        {
            AddCyl(torso, "Neck", new Vector3(0f, 0.595f, 0.005f), new Vector3(0.098f, 0.075f, 0.102f), Quaternion.identity, pal.SkinShadow);
        }

        private static void BuildHeadAndFace(Transform head, bool feminineStyle, PaletteSet pal)
        {
            // Sculpted cranium + tapered jaw
            float jawW = feminineStyle ? 0.145f : 0.172f;
            AddSphere(head, "Cranium", new Vector3(0f, 0.145f, 0f), new Vector3(0.228f, 0.258f, 0.238f), pal.Skin);
            AddBox(head, "Jaw", new Vector3(0f, 0.062f, 0.020f), new Vector3(jawW, 0.095f, 0.165f), Quaternion.identity, pal.Skin);

            // Ears
            AddSphere(head, "EarL", new Vector3(-0.114f, 0.132f, -0.005f), new Vector3(0.034f, 0.058f, 0.042f), pal.SkinShadow);
            AddSphere(head, "EarR", new Vector3(0.114f, 0.132f, -0.005f), new Vector3(0.034f, 0.058f, 0.042f), pal.SkinShadow);

            // Nose
            AddBox(head, "Nose", new Vector3(0f, 0.125f, 0.120f), new Vector3(0.032f, 0.058f, 0.042f), Quaternion.Euler(-12f, 0f, 0f), pal.SkinShadow);

            // Expressive eyes & eyebrows
            AddSphere(head, "EyeWhiteL", new Vector3(-0.044f, 0.156f, 0.102f), new Vector3(0.034f, 0.024f, 0.018f), pal.EyeWhite);
            AddSphere(head, "EyeWhiteR", new Vector3(0.044f, 0.156f, 0.102f), new Vector3(0.034f, 0.024f, 0.018f), pal.EyeWhite);
            AddSphere(head, "PupilL", new Vector3(-0.044f, 0.156f, 0.111f), new Vector3(0.019f, 0.019f, 0.012f), pal.EyeDark);
            AddSphere(head, "PupilR", new Vector3(0.044f, 0.156f, 0.111f), new Vector3(0.019f, 0.019f, 0.012f), pal.EyeDark);

            AddBox(head, "BrowL", new Vector3(-0.045f, 0.184f, 0.106f), new Vector3(0.046f, 0.014f, 0.018f), Quaternion.Euler(0f, 0f, 5f), pal.Hair);
            AddBox(head, "BrowR", new Vector3(0.045f, 0.184f, 0.106f), new Vector3(0.046f, 0.014f, 0.018f), Quaternion.Euler(0f, 0f, -5f), pal.Hair);

            // Subtle mouth line
            AddBox(head, "Mouth", new Vector3(0f, 0.068f, 0.105f), new Vector3(0.056f, 0.012f, 0.014f), Quaternion.identity, pal.SkinShadow);
        }

        private static void BuildHeadwear(Transform head, HeadwearKind style, PaletteSet pal)
        {
            switch (style)
            {
                case HeadwearKind.Fedora:
                    // Short hair nape under hat
                    AddSphere(head, "HairUnder", new Vector3(0f, 0.165f, -0.025f), new Vector3(0.232f, 0.175f, 0.225f), pal.Hair);
                    // Classic noir fedora brim + pinched crown + accent hatband
                    AddCyl(head, "FedoraBrim", new Vector3(0f, 0.235f, 0.006f), new Vector3(0.39f, 0.014f, 0.42f), Quaternion.Euler(4f, 0f, 0f), pal.HatMain);
                    AddCyl(head, "FedoraCrown", new Vector3(0f, 0.295f, 0.002f), new Vector3(0.235f, 0.068f, 0.265f), Quaternion.Euler(4f, 0f, 0f), pal.HatMain);
                    AddCyl(head, "FedoraBand", new Vector3(0f, 0.254f, 0.004f), new Vector3(0.244f, 0.018f, 0.274f), Quaternion.Euler(4f, 0f, 0f), pal.AccentCloth);
                    break;

                case HeadwearKind.Beanie:
                    // Side tufts + folded ribbed knit beanie
                    AddSphere(head, "HairBack", new Vector3(0f, 0.145f, -0.032f), new Vector3(0.230f, 0.165f, 0.220f), pal.Hair);
                    AddCyl(head, "BeanieCuff", new Vector3(0f, 0.222f, -0.008f), new Vector3(0.252f, 0.038f, 0.262f), Quaternion.Euler(-8f, 0f, 0f), pal.PrimaryDark);
                    AddSphere(head, "BeanieDome", new Vector3(0f, 0.255f, -0.020f), new Vector3(0.240f, 0.165f, 0.255f), pal.HatMain);
                    AddBox(head, "BeanieTag", new Vector3(0.075f, 0.222f, 0.118f), new Vector3(0.042f, 0.026f, 0.014f), Quaternion.Euler(0f, 28f, 0f), pal.AccentCloth);
                    break;

                case HeadwearKind.BobHair:
                    // Stylized layered bob haircut
                    AddSphere(head, "HairCrown", new Vector3(0f, 0.195f, -0.010f), new Vector3(0.252f, 0.195f, 0.256f), pal.Hair);
                    AddBox(head, "BobSideL", new Vector3(-0.112f, 0.105f, 0.005f), new Vector3(0.056f, 0.215f, 0.185f), Quaternion.Euler(0f, 0f, 7f), pal.Hair);
                    AddBox(head, "BobSideR", new Vector3(0.112f, 0.105f, 0.005f), new Vector3(0.056f, 0.215f, 0.185f), Quaternion.Euler(0f, 0f, -7f), pal.Hair);
                    AddBox(head, "BobBack", new Vector3(0f, 0.100f, -0.095f), new Vector3(0.225f, 0.225f, 0.085f), Quaternion.Euler(6f, 0f, 0f), pal.Hair);
                    AddBox(head, "BobBangs", new Vector3(-0.022f, 0.218f, 0.092f), new Vector3(0.175f, 0.055f, 0.068f), Quaternion.Euler(14f, 0f, -9f), pal.Hair);
                    break;

                case HeadwearKind.SlickHair:
                default:
                    // Slicked-back mobster / pompadour hair
                    AddSphere(head, "HairCap", new Vector3(0f, 0.195f, -0.016f), new Vector3(0.238f, 0.175f, 0.245f), pal.Hair);
                    AddBox(head, "HairSweepTop", new Vector3(0.010f, 0.255f, 0.012f), new Vector3(0.190f, 0.072f, 0.235f), Quaternion.Euler(-10f, 0f, -4f), pal.Hair);
                    AddBox(head, "HairSideL", new Vector3(-0.106f, 0.170f, -0.018f), new Vector3(0.032f, 0.095f, 0.155f), Quaternion.identity, pal.Hair);
                    AddBox(head, "HairSideR", new Vector3(0.106f, 0.170f, -0.018f), new Vector3(0.032f, 0.095f, 0.155f), Quaternion.identity, pal.Hair);
                    break;
            }
        }

        private static void BuildEyewear(Transform head, EyewearKind eyewear, PaletteSet pal)
        {
            if (eyewear == EyewearKind.None) return;

            bool isShades = eyewear == EyewearKind.Sunglasses;
            Material lensMat = isShades ? pal.LensDark : pal.LensClear;
            float lensH = isShades ? 0.044f : 0.038f;
            float lensW = isShades ? 0.068f : 0.060f;

            // Lenses
            AddBox(head, "LensL", new Vector3(-0.048f, 0.156f, 0.119f), new Vector3(lensW, lensH, 0.010f), Quaternion.identity, lensMat);
            AddBox(head, "LensR", new Vector3(0.048f, 0.156f, 0.119f), new Vector3(lensW, lensH, 0.010f), Quaternion.identity, lensMat);

            // Metallic bridge & top brow bar + side temple arms
            AddBox(head, "GlassesBridge", new Vector3(0f, 0.162f, 0.121f), new Vector3(0.032f, 0.010f, 0.010f), Quaternion.identity, pal.Metal);
            AddBox(head, "GlassesBrow", new Vector3(0f, 0.176f, 0.121f), new Vector3(0.168f, 0.010f, 0.010f), Quaternion.identity, pal.Metal);
            AddBox(head, "TempleL", new Vector3(-0.106f, 0.158f, 0.062f), new Vector3(0.010f, 0.010f, 0.125f), Quaternion.identity, pal.Metal);
            AddBox(head, "TempleR", new Vector3(0.106f, 0.158f, 0.062f), new Vector3(0.010f, 0.010f, 0.125f), Quaternion.identity, pal.Metal);
        }

        // ---------------------------------------------------------------------
        // Clean 3D Faction Color Beacon Ring (Feet + Subtle Overhead Pip)
        // ---------------------------------------------------------------------

        private static Transform BuildFeetBeaconRing(Transform parent, Material beaconMat)
        {
            Transform ringRoot = CreatePivot(parent, "FactionBeaconRing", new Vector3(0f, 0.035f, 0f));
            const int segments = 16;
            const float radius = 0.44f;
            float segLen = 2f * Mathf.PI * radius / segments * 0.92f;

            for (int i = 0; i < segments; i++)
            {
                float angle = (i / (float)segments) * Mathf.PI * 2f;
                Vector3 pos = new Vector3(Mathf.Sin(angle) * radius, 0f, Mathf.Cos(angle) * radius);
                Quaternion rot = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);
                AddBox(ringRoot, "RingSeg_" + i, pos, new Vector3(segLen, 0.018f, 0.034f), rot, beaconMat);
            }

            return ringRoot;
        }

        private static Transform BuildOverheadBeacon(Transform parent, Material beaconMat)
        {
            Transform topRoot = CreatePivot(parent, "FactionOverheadPip", new Vector3(0f, 2.02f, 0f));
            // Clean rotated diamond marker
            AddBox(topRoot, "BeaconDiamond", Vector3.zero, new Vector3(0.075f, 0.075f, 0.075f), Quaternion.Euler(45f, 0f, 45f), beaconMat);
            return topRoot;
        }

        // ---------------------------------------------------------------------
        // Materials (URP Lit + EmissiveGlow, all tracked in ownedMaterials)
        // ---------------------------------------------------------------------

        private static PaletteSet CreatePalette(
            Color primary,
            Color accent,
            ArchetypeKind kind,
            uint hash,
            List<Material> ownedMaterials)
        {
            Shader lit = ResolveLitShader();
            Shader glow = ResolveGlowShader(lit);

            Color safePrimary = EnsureVisibleColor(primary, new Color(0.24f, 0.28f, 0.36f, 1f));
            Color safeAccent = EnsureVisibleColor(accent, new Color(0.88f, 0.68f, 0.24f, 1f));
            Color primaryDark = Color.Lerp(safePrimary, new Color(0.06f, 0.06f, 0.08f, 1f), 0.42f);
            Color skin = SkinTones[hash % (uint)SkinTones.Length];
            Color skinShadow = Color.Lerp(skin, new Color(0.24f, 0.14f, 0.10f, 1f), 0.22f);
            Color hair = HairTones[(hash >> 4) % (uint)HairTones.Length];

            Color trouserColor = (kind == ArchetypeKind.Suit)
                ? Color.Lerp(safePrimary, new Color(0.08f, 0.08f, 0.10f, 1f), 0.18f)
                : new Color(0.14f, 0.15f, 0.18f, 1f);

            Color shirtColor = (kind == ArchetypeKind.Jacket || kind == ArchetypeKind.Hoodie)
                ? new Color(0.86f, 0.85f, 0.82f, 1f)
                : new Color(0.93f, 0.92f, 0.89f, 1f);

            Color bootColor = (kind == ArchetypeKind.Suit || kind == ArchetypeKind.Vest)
                ? new Color(0.12f, 0.09f, 0.07f, 1f)
                : new Color(0.18f, 0.12f, 0.08f, 1f);

            Color hatColor = (kind == ArchetypeKind.Hoodie)
                ? Color.Lerp(safeAccent, primaryDark, 0.45f)
                : Color.Lerp(safePrimary, new Color(0.10f, 0.09f, 0.09f, 1f), 0.35f);

            float clothSmooth = (kind == ArchetypeKind.Jacket) ? 0.42f : 0.16f;

            PaletteSet pal = new PaletteSet
            {
                PrimaryCloth = MakeLit(lit, safePrimary, 0.04f, clothSmooth, ownedMaterials),
                PrimaryDark = MakeLit(lit, primaryDark, 0.05f, clothSmooth + 0.04f, ownedMaterials),
                AccentCloth = MakeLit(lit, safeAccent, 0.06f, 0.26f, ownedMaterials),
                Shirt = MakeLit(lit, shirtColor, 0.0f, 0.14f, ownedMaterials),
                Trouser = MakeLit(lit, trouserColor, 0.02f, 0.14f, ownedMaterials),
                Leather = MakeLit(lit, new Color(0.14f, 0.10f, 0.08f, 1f), 0.08f, 0.44f, ownedMaterials),
                Boot = MakeLit(lit, bootColor, 0.10f, 0.48f, ownedMaterials),
                Skin = MakeLit(lit, skin, 0.0f, 0.18f, ownedMaterials),
                SkinShadow = MakeLit(lit, skinShadow, 0.0f, 0.15f, ownedMaterials),
                Hair = MakeLit(lit, hair, 0.04f, 0.24f, ownedMaterials),
                HatMain = MakeLit(lit, hatColor, 0.04f, 0.18f, ownedMaterials),
                Metal = MakeLit(lit, new Color(0.78f, 0.66f, 0.36f, 1f), 0.82f, 0.78f, ownedMaterials),
                EyeDark = MakeLit(lit, new Color(0.06f, 0.06f, 0.07f, 1f), 0.05f, 0.75f, ownedMaterials),
                EyeWhite = MakeLit(lit, new Color(0.95f, 0.94f, 0.92f, 1f), 0.0f, 0.35f, ownedMaterials),
                LensDark = MakeLit(lit, new Color(0.05f, 0.06f, 0.08f, 1f), 0.35f, 0.92f, ownedMaterials),
                LensClear = MakeLit(lit, new Color(0.68f, 0.78f, 0.86f, 1f), 0.20f, 0.90f, ownedMaterials),
                EmissiveBadge = MakeGlow(glow, safeAccent, safeAccent * 2.1f, ownedMaterials),
                EmissiveBeacon = MakeGlow(glow, safeAccent, safeAccent * 1.85f, ownedMaterials)
            };

            return pal;
        }

        private static Shader ResolveLitShader()
        {
            Shader s = Shader.Find(UrpLitShader);
            if (s == null) s = Shader.Find(UrpSimpleLitShader);
            if (s == null) s = Shader.Find(StandardShader);
            return s;
        }

        private static Shader ResolveGlowShader(Shader fallbackLit)
        {
            Shader s = Shader.Find(EmissiveGlowShader);
            return s != null ? s : fallbackLit;
        }

        private static Material MakeLit(Shader shader, Color color, float metallic, float smoothness, List<Material> owned)
        {
            if (shader == null) return null;
            Material m = new Material(shader);
            color.a = 1f;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            else if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            if (owned != null) owned.Add(m);
            return m;
        }

        private static Material MakeGlow(Shader shader, Color baseColor, Color emissionColor, List<Material> owned)
        {
            if (shader == null) return null;
            Material m = new Material(shader);
            baseColor.a = 1f;
            emissionColor.a = 1f;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseColor);
            if (m.HasProperty("_Color")) m.SetColor("_Color", baseColor);
            if (m.HasProperty("_EmissionColor"))
            {
                m.SetColor("_EmissionColor", emissionColor);
                m.EnableKeyword("_EMISSION");
            }
            if (owned != null) owned.Add(m);
            return m;
        }

        private static Color EnsureVisibleColor(Color c, Color fallback)
        {
            if (c.a <= 0.01f && c.r <= 0.01f && c.g <= 0.01f && c.b <= 0.01f) return fallback;
            return new Color(c.r, c.g, c.b, 1f);
        }

        // ---------------------------------------------------------------------
        // Archetype & Trait Selection Helpers
        // ---------------------------------------------------------------------

        private static ArchetypeKind ParseArchetype(string archetype, uint hash)
        {
            if (!string.IsNullOrEmpty(archetype))
            {
                string a = archetype.Trim();
                if (a.IndexOf("coat", StringComparison.OrdinalIgnoreCase) >= 0) return ArchetypeKind.Coat;
                if (a.IndexOf("suit", StringComparison.OrdinalIgnoreCase) >= 0) return ArchetypeKind.Suit;
                if (a.IndexOf("jacket", StringComparison.OrdinalIgnoreCase) >= 0) return ArchetypeKind.Jacket;
                if (a.IndexOf("vest", StringComparison.OrdinalIgnoreCase) >= 0) return ArchetypeKind.Vest;
                if (a.IndexOf("hoodie", StringComparison.OrdinalIgnoreCase) >= 0) return ArchetypeKind.Hoodie;
            }
            return (ArchetypeKind)(hash % 5u);
        }

        private static bool IsFeminineSilhouette(string id, uint hash)
        {
            string lower = id.ToLowerInvariant();
            if (lower.Contains("bridie") || lower.Contains("tessa") || lower.Contains("roz") ||
                lower.Contains("simone") || lower.Contains("lorna") || lower.Contains("connie") ||
                lower.Contains("wren") || lower.Contains("ines") || lower.Contains("priya"))
            {
                return true;
            }
            if (lower.Contains("mac") || lower.Contains("desmond") || lower.Contains("jules") ||
                lower.Contains("hart") || lower.Contains("dash") || lower.Contains("ezra") ||
                lower.Contains("nicky") || lower.Contains("milo") || lower.Contains("joe") ||
                lower.Contains("sy_") || lower.Contains("mo_"))
            {
                return false;
            }
            return ((hash >> 3) & 1u) == 1u;
        }

        private static HeadwearKind ChooseHeadwear(ArchetypeKind kind, bool feminineStyle, uint hash)
        {
            uint roll = (hash >> 6) % 4u;
            switch (kind)
            {
                case ArchetypeKind.Coat:
                    return roll == 0u ? (feminineStyle ? HeadwearKind.BobHair : HeadwearKind.SlickHair) : HeadwearKind.Fedora;
                case ArchetypeKind.Hoodie:
                    return roll == 0u ? (feminineStyle ? HeadwearKind.BobHair : HeadwearKind.SlickHair) : HeadwearKind.Beanie;
                case ArchetypeKind.Suit:
                    if (roll == 0u) return HeadwearKind.Fedora;
                    return feminineStyle ? HeadwearKind.BobHair : HeadwearKind.SlickHair;
                case ArchetypeKind.Jacket:
                    if (roll == 0u) return HeadwearKind.Beanie;
                    return feminineStyle ? HeadwearKind.BobHair : HeadwearKind.SlickHair;
                case ArchetypeKind.Vest:
                default:
                    if (roll == 0u) return HeadwearKind.Fedora;
                    return feminineStyle ? HeadwearKind.BobHair : HeadwearKind.SlickHair;
            }
        }

        private static EyewearKind ChooseEyewear(ArchetypeKind kind, uint hash)
        {
            uint roll = (hash >> 10) % 4u;
            switch (kind)
            {
                case ArchetypeKind.Suit:
                    return roll < 2u ? EyewearKind.Sunglasses : (roll == 2u ? EyewearKind.Glasses : EyewearKind.None);
                case ArchetypeKind.Coat:
                    return roll == 0u ? EyewearKind.Sunglasses : (roll == 1u ? EyewearKind.Glasses : EyewearKind.None);
                case ArchetypeKind.Vest:
                    return roll < 2u ? EyewearKind.Glasses : EyewearKind.None;
                case ArchetypeKind.Jacket:
                    return roll == 0u ? EyewearKind.Sunglasses : EyewearKind.None;
                default:
                    return EyewearKind.None;
            }
        }

        private static uint StableHash(string text)
        {
            unchecked
            {
                uint h = 2166136261u;
                for (int i = 0; i < text.Length; i++)
                {
                    h ^= text[i];
                    h *= 16777619u;
                }
                return h;
            }
        }

        // ---------------------------------------------------------------------
        // Collider-Free Primitive Helpers
        // ---------------------------------------------------------------------

        private static Transform CreatePivot(Transform parent, string name, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            return go.transform;
        }

        private static void AddBox(Transform parent, string name, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            AddPrimitive(parent, name, PrimitiveType.Cube, pos, scale, rot, mat);
        }

        private static void AddCyl(Transform parent, string name, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            AddPrimitive(parent, name, PrimitiveType.Cylinder, pos, scale, rot, mat);
        }

        private static void AddSphere(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            AddPrimitive(parent, name, PrimitiveType.Sphere, pos, scale, Quaternion.identity, mat);
        }

        private static void AddPrimitive(
            Transform parent,
            string name,
            PrimitiveType kind,
            Vector3 pos,
            Vector3 scale,
            Quaternion rot,
            Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(kind);
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(col);
                else UnityEngine.Object.DestroyImmediate(col);
            }

            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;

            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null)
            {
                r.sharedMaterial = mat;
            }
        }
    }

    /// <summary>
    /// Lightweight procedural idle &amp; walk animator for stylized story NPC rigs:
    ///   - Subtle breathing torso bob
    ///   - Gentle head-turn looking toward the player when within 7 m
    ///   - Natural counter-phase arm &amp; leg sway when walking
    ///   - Subtle rotation/hover on the 3D faction beacon ring
    /// </summary>
    public sealed class StoryNpcIdleAnimator : MonoBehaviour
    {
        public const float PlayerLookRange = 7.0f;

        private Transform _bodyPivot;
        private Transform _torsoPivot;
        private Transform _headPivot;
        private Transform _leftArmPivot;
        private Transform _rightArmPivot;
        private Transform _leftLegPivot;
        private Transform _rightLegPivot;
        private Transform _feetBeacon;
        private Transform _headBeacon;
        private Material _beaconMat;
        private Material _badgeMat;

        private Vector3 _torsoBasePos;
        private Vector3 _headBeaconBasePos;
        private Vector3 _lastWorldPos;
        private bool _hasLastPos;
        private float _phaseOffset;
        private float _walkCycle;
        private float _smoothedSpeed;
        private float _externalSpeed = -1f;

        private Transform _cachedPlayer;
        private float _nextPlayerLookupTime;

        /// <summary>Optional override speed (m/s) set by a movement controller; negative uses transform velocity.</summary>
        public float ExternalWalkSpeed
        {
            get { return _externalSpeed; }
            set { _externalSpeed = value; }
        }

        public void Initialize(
            Transform bodyPivot,
            Transform torsoPivot,
            Transform headPivot,
            Transform leftArmPivot,
            Transform rightArmPivot,
            Transform leftLegPivot,
            Transform rightLegPivot,
            Transform feetBeacon,
            Transform headBeacon,
            Material beaconMat,
            Material badgeMat,
            float phaseOffset)
        {
            _bodyPivot = bodyPivot;
            _torsoPivot = torsoPivot;
            _headPivot = headPivot;
            _leftArmPivot = leftArmPivot;
            _rightArmPivot = rightArmPivot;
            _leftLegPivot = leftLegPivot;
            _rightLegPivot = rightLegPivot;
            _feetBeacon = feetBeacon;
            _headBeacon = headBeacon;
            _beaconMat = beaconMat;
            _badgeMat = badgeMat;
            _phaseOffset = phaseOffset;

            if (_torsoPivot != null) _torsoBasePos = _torsoPivot.localPosition;
            if (_headBeacon != null) _headBeaconBasePos = _headBeacon.localPosition;
            _lastWorldPos = transform.position;
            _hasLastPos = true;
        }

        /// <summary>Updates the glowing 3D faction beacon ring &amp; lapel badge color dynamically (e.g. Allied / Rival / AtWar).</summary>
        public void SetBeaconColor(Color color)
        {
            color.a = 1f;
            ApplyGlowColor(_beaconMat, color, color * 1.85f);
            ApplyGlowColor(_badgeMat, color, color * 2.1f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0.00001f) return;

            float t = Time.time + _phaseOffset;

            // 1. Measure horizontal walking speed smoothly.
            float speed = MeasureSpeed(dt);
            _smoothedSpeed = Mathf.Lerp(_smoothedSpeed, speed, Mathf.Clamp01(dt * 8f));
            float walkBlend = Mathf.Clamp01(_smoothedSpeed / 1.8f);

            if (walkBlend > 0.02f)
            {
                _walkCycle += dt * Mathf.Lerp(4.5f, 9.2f, walkBlend);
            }

            // 2. Subtle breathing bob + stride bounce.
            float breath = Mathf.Sin(t * 2.2f);
            if (_torsoPivot != null)
            {
                float bobY = breath * 0.011f;
                _torsoPivot.localPosition = new Vector3(_torsoBasePos.x, _torsoBasePos.y + bobY, _torsoBasePos.z);
                float breathPitch = breath * 1.1f;
                float walkLean = walkBlend * 3.5f;
                _torsoPivot.localRotation = Quaternion.Euler(breathPitch + walkLean, 0f, Mathf.Sin(_walkCycle) * 1.6f * walkBlend);
            }

            if (_bodyPivot != null)
            {
                float strideBounce = Mathf.Abs(Mathf.Sin(_walkCycle)) * 0.028f * walkBlend;
                _bodyPivot.localPosition = new Vector3(0f, strideBounce, 0f);
            }

            // 3. Arm & leg sway when walking (gentle idle arm drift when stationary).
            float swing = Mathf.Sin(_walkCycle);
            float armWalkAngle = swing * 28f * walkBlend;
            float legWalkAngle = swing * 24f * walkBlend;
            float idleArmSway = Mathf.Sin(t * 1.4f) * 2.2f * (1f - walkBlend);

            if (_leftArmPivot != null)
            {
                _leftArmPivot.localRotation = Quaternion.Euler(-armWalkAngle + idleArmSway, 0f, -3.5f);
            }
            if (_rightArmPivot != null)
            {
                _rightArmPivot.localRotation = Quaternion.Euler(armWalkAngle - idleArmSway, 0f, 3.5f);
            }
            if (_leftLegPivot != null)
            {
                _leftLegPivot.localRotation = Quaternion.Euler(legWalkAngle, 0f, 0f);
            }
            if (_rightLegPivot != null)
            {
                _rightLegPivot.localRotation = Quaternion.Euler(-legWalkAngle, 0f, 0f);
            }

            // 4. Gentle idle head-turn looking toward the player when within 7 m.
            UpdateHeadLook(dt, t);

            // 5. Subtle 3D faction beacon ring motion.
            if (_feetBeacon != null)
            {
                _feetBeacon.Rotate(0f, 18f * dt, 0f, Space.Self);
            }
            if (_headBeacon != null)
            {
                float hover = Mathf.Sin(t * 2.6f) * 0.032f;
                _headBeacon.localPosition = new Vector3(_headBeaconBasePos.x, _headBeaconBasePos.y + hover, _headBeaconBasePos.z);
                _headBeacon.Rotate(0f, 52f * dt, 0f, Space.Self);
            }
        }

        private float MeasureSpeed(float dt)
        {
            if (_externalSpeed >= 0f) return _externalSpeed;

            Vector3 currentPos = transform.position;
            if (!_hasLastPos)
            {
                _lastWorldPos = currentPos;
                _hasLastPos = true;
                return 0f;
            }

            Vector3 delta = currentPos - _lastWorldPos;
            delta.y = 0f;
            _lastWorldPos = currentPos;

            float spd = delta.magnitude / dt;
            // Ignore teleports / scene warps.
            return spd > 18f ? 0f : spd;
        }

        private void UpdateHeadLook(float dt, float t)
        {
            if (_headPivot == null) return;

            Quaternion targetRot = Quaternion.Euler(
                Mathf.Sin(t * 0.9f) * 2.5f,
                Mathf.Sin(t * 0.55f) * 8.0f,
                0f);

            Transform player = ResolvePlayerTransform();
            if (player != null)
            {
                Vector3 headWorld = _headPivot.position;
                Vector3 toPlayer = player.position - headWorld;
                Vector3 flat = new Vector3(toPlayer.x, 0f, toPlayer.z);
                float distSq = flat.sqrMagnitude;

                if (distSq > 0.04f && distSq <= PlayerLookRange * PlayerLookRange)
                {
                    // Convert direction into torso/root local space for natural neck yaw & pitch clamping.
                    Transform refSpace = _torsoPivot != null ? _torsoPivot : transform;
                    Vector3 localDir = refSpace.InverseTransformDirection(toPlayer.normalized);

                    // Only turn head when player is in front or to the sides (not directly behind).
                    if (localDir.z > -0.25f)
                    {
                        float yaw = Mathf.Atan2(localDir.x, Mathf.Max(0.05f, localDir.z)) * Mathf.Rad2Deg;
                        float pitch = -Mathf.Asin(Mathf.Clamp(localDir.y, -0.8f, 0.8f)) * Mathf.Rad2Deg;
                        yaw = Mathf.Clamp(yaw, -52f, 52f);
                        pitch = Mathf.Clamp(pitch, -16f, 16f);
                        targetRot = Quaternion.Euler(pitch, yaw, 0f);
                    }
                }
            }

            _headPivot.localRotation = Quaternion.Slerp(_headPivot.localRotation, targetRot, Mathf.Clamp01(dt * 4.5f));
        }

        private Transform ResolvePlayerTransform()
        {
            if (_cachedPlayer != null && _cachedPlayer.gameObject.activeInHierarchy)
            {
                return _cachedPlayer;
            }

            if (Time.time < _nextPlayerLookupTime) return null;
            _nextPlayerLookupTime = Time.time + 1.0f;

            Camera cam = Camera.main;
            if (cam != null)
            {
                _cachedPlayer = cam.transform;
                return _cachedPlayer;
            }

            PlayerController pc = FindAnyObjectByType<PlayerController>();
            if (pc != null)
            {
                _cachedPlayer = pc.transform;
                return _cachedPlayer;
            }

            return null;
        }

        private static void ApplyGlowColor(Material mat, Color baseColor, Color emissionColor)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissionColor);
        }
    }
}
