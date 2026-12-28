# Unity EditMode tests (mirror — canonical copy lives in the project)

`CharacterModelTests.cs` here is a **byte-identical mirror** of
`game/Assets/_Project/Tests/EditMode/CharacterModelTests.cs` (T-054 + T-077 + L2-07). Keep both in sync and
verify with:

    cmp Tools/CharacterVerifier/UnityEditMode/CharacterModelTests.cs \
        Assets/_Project/Tests/EditMode/CharacterModelTests.cs

It runs against the real imported FBX assets in `Resources/Characters/` (the Canonical copy needs
`"UL.Gameplay"` in the references of `Assets/_Project/Tests/EditMode/UL.Tests.EditMode.asmdef`,
which the project now has). CharacterVerifier does not compile it (`*.cs` in the parent folder only).

Coverage:
- T-054 / L2-07: Resources load for all 8 keys (Botanist = Rosa, 1.66 m), `<Key>` root + `Head` child, neck-pivot origin, upright
  bounds / feet at y=0, `M_<Key>_<role>` material names, scale 1 / customer scaling, MPB palette
  paint, nameplate & HeadAnchor wiring, rebuild.
- T-077: split limb hierarchy (`Darlene` → `LegL`, `LegR`; `CustomerA`/`CustomerB`/`Cop` →
  `LegL`, `LegR`, `ArmL`, `ArmR`; `Botanist` → `LegL`, `LegR`, `ArmL`, `ArmR`; `Player`/`Randy`/
  `Shopkeeper` → none; renderer totals 4 / 6 / 2), spawn of Rosa via `SpawnBotanist` / `SpawnArchetype`
  (6 renderers, 4-limb animator, nameplate "Rosa", palette painted), `CharacterWalkAnimator` presence and `Configure` results, real `Step()` swing on the
  imported limbs (28° legs, 0.65× opposite-phase arms, bob, 3.5° lean, idle breath, `ResetPose`).

L2-07 note: `CharacterImportBuilder` (Mika) must include `Botanist` in its key list; until it does
and Unity re-imports, the Botanist rows + `ImportedMaterialAssets_AreMappedTo_M_Key_Role` fail.

## LieutenantVisualTests.cs (Leap 2 / L6)

Byte-identical mirror of `game/Assets/_Project/Tests/EditMode/LieutenantVisualTests.cs` (same `cmp`
rule). Covers the 26 lieutenant looks: `Resources/Characters/lieutenants.json` (TextAsset) loaded by
`LieutenantVisualLibrary` (real `Resources.Load` + `JsonUtility`), ids `lt_01..lt_26`, archetype
round-robin (`index % 6` over bookkeeper, enforcer, connector, chemist, driver, muscle), distinct
seeds / heights / palette sets, and `Apply` → `NpcCharacterPresenter` custom-recipe mode spawning 26
distinct real characters (6 renderers, 4-limb walk animator, nameplate = the Core name passed in).
