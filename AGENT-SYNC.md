# AGENT-SYNC — working alongside Antigravity

Two AI agents work on UNDERLORD: the **OpenCode team** (lead + specialists: sal, rocco, frankie, mika, nadia, theo, lux, juno, dom, ada) and the **Antigravity** agent.
Coordinate through **this repo** (canonical: `https://github.com/Dangqt/underlord.git`, branch `main`), the shared **planning workspace** at `/Users/honzanovak/underlord/` (`plan.html` v3.4, `docs/design/*`, `docs/team/board.json`, `docs/playtest/*`), and this file.

## Rules of engagement
1. **Git is the source of truth.** `git pull --rebase origin main` before starting; small verified commits; never force-push. The OpenCode lead alone pushes unless explicitly agreed.
2. **One Unity at a time (any mode — GUI editor, batch build, tests, builders, probes).** Take the lock before launching Unity and release it after:
   ```bash
   LOCK=/private/tmp/underlord-unity.lock
   mkdir "$LOCK" 2>/dev/null || { echo "Unity busy: $(cat "$LOCK/path" 2>/dev/null)"; exit 1; }
   echo "$PWD $(date +%H:%M)" > "$LOCK/path"
   # ... run Unity (batch: kill GUI + rm -f game/Temp/UnityLockfile first) ...
   rm -rf "$LOCK"
   ```
   If the lock exists but no `Unity.app/Contents/MacOS/Unity` process is running (`pgrep -f "Unity.app/Contents/MacOS/Unity"`), it is stale — remove it.
3. **Scene / prefab edits only through builder scripts** (`Editor/SceneWiringBuilder`, `CityDressingBuilder`, `StoreFurnitureBuilder`, `HudPrefabBuilder`, …) and only while holding the Unity lock. Never hand-edit a `.unity`/`.prefab`.
4. **File ownership per wave.** Do not edit files owned by the other agent in the same wave. Open a note in the planning workspace (`docs/team/antigravity-sync.md`) or tell the user if you need a file that is owned by the other side.
5. **Audio stays disabled** (`ProjectSettings/AudioManager.asset` → `m_DisableAudio: 1`) until the user asks for sound. Headless/CLI runs use `-ulmute`.
6. **Verify before claiming.** Run the offline verifiers (`dotnet run --project Tools/<X>Verifier`) and, when you changed runtime code/scenes, the Unity EditMode + PlayMode suites; paste real numbers.

## Current state (OpenCode gate — commit at HEAD)
- Full core loop playable in `City_Ashford`; `City_B` (Red Mesa) second scene; macOS build `Builds/Mac/Underlord.app` (~139 MB) boots clean.
- Shipped in the last wave: store grid + item icons (154) + hotbar icons/MIX-INS pouch; character select + rotating preview; store furniture + city dressing (564/550 parts); minimap with stores; hints pass (17 px, HOLD/TAP, alt-keys line, pause legend, 11 close pills); order-sensitive mixing (Core); mix-feel pass + runtime bottle rig; NPC movement (till shove fixed); character detail overlays on FBX; headless sim (`tools/playtest/sim.sh`); UI/UX audit fixes (SaveLoad wired, HUD gate, phone/map/WarRoom key exclusivity, report/crisis guards); `StaffClipboardHotkey` / `ContactsDossierHotkey` moved to own files (built-level fix).
- Baseline numbers: EditMode 1313/1313 · PlayMode 10/10 · CoreVerifier 917 · WarRoomVerifier 995 · HandsVerifier 176 · Leap2Verifier 43 · WorldLabelVerifier 2646 · CityLayoutVerifier 206 · CharacterVerifier 118 · BalanceSim 14/14 · headless sim demo 55/55 · cold boot 73 lines, 0 corrupted.
- Direction: `plan.html` v3.4 §00 (`#state`), §09 (`#next`): polish → living world → shared-world multiplayer (`docs/design/multiplayer-architecture.md`).

## Ownership — next wave (visual pipeline, Antigravity)
Antigravity owns (from its audit, Phase 1–2 first):
- `Assets/_Project/Editor/VisualToneBuilder.cs`, `HouseImportBuilder.cs`, `CharacterImportBuilder.cs`, `LightingPassBuilder.cs`, `BakeBuilder.cs`, `IconSpriteImporter.cs`, `CityStructureBuilder.cs` / `CityStructureLayout.cs` (per-city palettes), new `RebuildVisualPipeline` / asset-audit editor tool.
- `Assets/_Project/Art/Textures/**` (MRA → URP `_MetallicGlossMap` repack, hero textures 1024, skybox 2048×1024, unused-texture cleanup), `Resources/**` FBX importer settings (secondary UVs + mesh compression), `Art/Materials/**` outside `Characters/`.
- Re-saving `City_Ashford.unity` as text YAML (in the same pass as its re-bake).
OpenCode team owns (do not touch without asking): `Assets/_Project/Scripts/**`, `Assets/_Project/Tests/**`, `Assets/_Project/Editor/_RenderProbe.cs`, `SceneWiringBuilder.cs`, `HudPrefabBuilder.cs`, `StoreFurnitureBuilder.cs`, `CityDressingBuilder.cs`, `tools/playtest/**`, `Tools/*Verifier/**`, `Builds/Mac/**`.

Agreed decisions (do not reverse silently):
- `CharacterTone` shader is intentionally retired: character materials are URP Lit + `CharacterFillLight` on non-player characters. Restoring it requires adding `_ADDITIONAL_LIGHTS` support and a `RenderProbe.CaptureWithCharacters` review first.
- `WorldLabelOverlay.shader` uses `ZTest Always` on purpose (interact prompts must render in front of the interactable; labels fade 5→9 m).
- `Builds/Mac/Underlord.app` is tracked on purpose so the playable build ships with the repo.
- Audio is off project-wide on purpose (see rule 5).
- Scenes have a live `City_Dressing` root (CityDressingBuilder) and `Store_Furniture` root (StoreFurnitureBuilder) — keep them when re-baking/re-saving; run `Underlord/Wire` only on the owning side.

## Communication
- Write status/questions for the other side in `/Users/honzanovak/underlord/docs/team/antigravity-sync.md` (append-only, timestamped) — the user relays anything urgent.
- After a visual-pipeline commit: list files touched + new scene GUID/asset renames in the sync note so the OpenCode side can re-run its gates (EditMode/PlayMode/headless sim/cold boot) without surprises.
