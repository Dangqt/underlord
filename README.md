# UNDERLORD

**A *Schedule I* hands-on hustle loop wrapped in a *Tulsa King* turf war.**

You play an exiled old-school mobster dumped into a sun-baked small town with a cheap motel room, a sharp suit, and a weekly tribute owed to the bosses back East. Mix absurd small-batch product by hand, sell it on the street, launder the dirty cash through a front business, pay your tribute — then take the map, city by city, while the world keeps moving whether you show up or not.

> Working title. Built as a school project in **Unity 6 LTS (6000.7.1f1) + URP**; default skin is campus-safe (bootleg bourbon + slapstick mix-ins), designed to swap to a dispensary skin through data assets alone.

---

## Status

| | |
|---|---|
| **Code** | Playable vertical slice — the full core loop works in the real `City_Ashford` scene: buy base + ingredients at the Hardware Store (paged icon-grid store), pour/shake/collect at the alley still, serve walk-in customers at The Rusty Spur till, launder at the front, pay the weekly tribute, sleep/roll the day, save/load, travel to Red Mesa (`City_B`) |
| **Content** | 44 ingredients · 12 products · 28 effects · 6 mutation rules · 8 cities (2 hand-built playable scenes) · 17 businesses · 9 underlinks · 6 traits · 8 crises · 12 storylets · 20 playable characters · 154 UI icons · ~1,100 street/store dressing parts across the two scenes |
| **Unity** | Opened, built and tested locally — macOS build `Builds/Mac/Underlord.app` (≈138 MB) boots to the title screen. Windows build not produced yet (no Windows module installed) |
| **Verification** | EditMode ≈1,297 tests · PlayMode 10 tests (incl. a real-scene agent playthrough and a headless checkpoint-search test) · offline C# verifiers (`Tools/*Verifier`, Core 901 / WarRoom 995 / Hands 162 / Leap2 43 / WorldLabel 2,646 / CityLayout 206 / Character 112) · `BalanceSim` 60/90-day bot checks 14/14 |
| **Audio** | Disabled project-wide for now: `ProjectSettings/AudioManager.asset` has `m_DisableAudio: 1` (set `0` to re-enable; SFX clips are already wired) |

### How to run

- **Play (macOS):** open `Builds/Mac/Underlord.app` (or `game/Builds/Mac/Underlord.app` from the repo root).
- **Headless simulation (no window, no Unity Editor):**
  `tools/playtest/sim.sh tools/playtest/scripts/ch1-loop.sim` — runs the built app with `-batchmode -nographics -ulsim <script>` and prints a step-by-step transcript (`echo state goto look interact page grid bulk select buy close pour shake wait serve tick sleep wait_screen quit`); see `tools/playtest/README.md`. Audio is muted in every headless/batch session and with `-ulmute` / `UL_MUTE=1`.
- **Unity Editor:** open `game/` with Unity **6000.7.1f1**; scenes `Assets/_Project/Scenes/City_Ashford.unity` and `City_B.unity`. Editor builders live under the `Underlord/` menu (wire scenes, build HUD prefabs, dress the city, import icons, build the Mac player).
- **Tests (batch):** `Unity -batchmode -nographics -projectPath game -runTests -testPlatform EditMode|PlayMode -testResults <xml> -logFile <log>`; offline verifiers: `dotnet run --project game/Tools/<Name>Verifier`.

### Controls

| Context | Keys |
|---|---|
| On foot | `W/A/S/D` move · mouse look · `Shift` sprint · `E` interact · `Tab` phone · `M` map · `R` War Room · `J` charter board · `O` contacts · `K` clipboard · `V` reading · `Esc` pause |
| Alley still | `E` load base / add ingredient / collect · **hold** `X` to pour · **tap** `S` to shake |
| Shop counters | `W/A/S/D` pick cell · `Q` / `Tab` page · `Z/X` bulk · `Enter` buy · `Esc` / `E` close |
| Checkpoint search | `E` cooperate · `R` run · `F` shove · `G` strike |
| Dialogue | `1–4` option · `W/S` move · `Enter` confirm · `Esc` leave |

### The loop

Mix → sell (dirty cash, hard-capped at **$500** until you own a front) → launder (**The Rusty Spur**: buyout, converts up to **$250/day** dirty → clean) → pay the weekly tribute (**$1,000 clean by Day 7, 22:00**) → level up → unlock the next city → capture it and leave an underling in charge.

- **Tactile production** — load a base, add up to 3 ingredients, pour and cap-and-shake with a timing bar (`quality 0.8 / 1.0 / 1.2`). Price = `round((baseValue + Σ valueAdd) × quality × phaseMult)`, night `×1.5`.
- **Consequences with a punchline** — effects driven by `EffectData` (Big Head, Neon Glow, Hoppy, … 28 in data); mutation rules chain effects; regulars have favourite products and effects.
- **The Tulsa King layer** — Charm / Cut Them In / Intimidate dialogue with Respect and Heat; recruitable underling Darlene; Randy's buyout; staff, crews, lieutenants, shells and fronts.
- **A world that never stops** — 1,800 s per in-game day / 24 ticks (30 real minutes per day, 75 s per hour) while running; offline catch-up runs missed ticks and reports what happened in a "While you were away…" digest. The `WorldSimulator` is pure deterministic C# — no `UnityEngine.Random`, no `Time.deltaTime`.
- **Open-world structure** — 8 cities on the world map; Ashford and Red Mesa (`City_B`) are walkable hand-built scenes, the rest are simulated nodes with income, ruling factions and rival underlinks. Unlock cities by level; tribute scales as `baseQuota × (1 + 0.5 × ownedCities)`.

### The ceiling

The **Level 10 North Star** — the Heartland Corridor with 8 cities, 5 production verticals, 40+ ingredients, a Nemesis-style underworld of 100+ persistent characters, 12+ front archetypes, a 4-tier law ladder ending in a federal RICO case file, a 30-hour 4-act campaign and 4 endings — is the design ceiling this architecture is built for. It is **not** the assignment; the cheap foundation hooks are built.

---

## Repository layout

```
Assets/_Project/
  Art/        Materials (Kit_*, Furniture/, Dressing/), characters, pre-generated scenes
  Audio/      SFX clips (mixer pour/shake, cash register, …)
  Data/Core/  ScriptableObject content: Ingredients · Products · Effects · Businesses · Cities · … · BalanceConfig
  Editor/     generator/wiring scripts (SceneWiringBuilder, HudPrefabBuilder, Ashford/CityB greybox,
              StoreFurnitureBuilder, CityDressingBuilder, RenderProbe, BuildScript, …)
  Prefabs/    UI/HUD_Canvas.prefab, …
  Resources/  Characters/ (FBX models) · UI/Icons/ (154 ui_icon_*.png) · CityLayouts/
  Scenes/     City_Ashford.unity · City_B.unity
  Scripts/
    Core/     WorldState · GameManager · WorldSimulator pipeline · rules · SaveSystem · GameEvents · data contracts
    Gameplay/ Player · Mixing · Economy (+ *Format pure view-models) · Dialogue · Interactables · AI · City · Characters · WorldUI
    UI/       IScreen/UIScreenStack · HUD · hotbar (+ pouch, minimap) · phone · world map · dialogue · every modal · HeadlessSimRunner
  Tests/      EditMode · PlayMode
ProjectSettings/  including AudioManager.asset (m_DisableAudio: 1)
Packages/    manifest.json
Builds/Mac/  Underlord.app (tracked build)
Tools/       offline C# verifiers (CoreVerifier, WarRoomVerifier, HandsVerifier, Leap2Verifier,
             WorldLabelVerifier, CityLayoutVerifier, CharacterVerifier, BalanceSim) — run with `dotnet run`
```

### Engineering rules (locked)

- One `WorldState` owned by `GameManager`; state is mutated **only** through it and announced on `GameEvents`.
- `WorldSimulator` runs a six-stage pipeline (`EconomySim → LogisticsSim → FactionAISim → NemesisSim → LawSim → StoryletDirector`); the simulation files never reference `UnityEngine`.
- All content is `ScriptableObject` data; all tunables live in `BalanceConfig`; no hardcoded city names.
- Saves are `JsonUtility`-safe: flat lists only (no `Dictionary`), with `schemaVersion` (currently 13) and migrations from earlier versions.
- UI reads state and listens to events; it never contains gameplay logic. One `MonoBehaviour` per file for scene-wired components.
- `UL.Core → UL.Gameplay → UL.UI` assembly boundaries; tests cover determinism, save round-trip, pricing, UI view-models and source guards.

### Git

- `main` is protected by convention: small commits, only after verification.
- `Library/`, `Temp/`, `Logs/`, `UserSettings/` and IDE files are ignored; the macOS build under `Builds/Mac/` is tracked.
- Line endings are normalised to LF via `.gitattributes`.

---

*Design docs (`docs/`), the team dashboard (`dashboard.html`), the plan (`plan.html`) and playtest logs live in the planning workspace alongside this repo.*
