# UNDERLORD

**A *Schedule I* hands-on hustle loop wrapped in a *Tulsa King* turf war.**

You play an exiled old-school mobster dumped into a sun-baked small town with a cheap motel room, a sharp suit, and a weekly tribute owed to the bosses back East. Mix absurd small-batch product by hand, sell it on the street, launder the dirty cash through a front business, pay your tribute — then take the map, city by city, while the world keeps moving whether you show up or not.

> Working title. Built as a school project in **Unity 6 LTS (6000.x) + URP**; default skin is campus-safe (bootleg bourbon + slapstick mix-ins), designed to swap to a dispensary skin through data assets alone.

---

## Status

| | |
|---|---|
| **Design** | v3.0 complete — open-world slice plan + Level 10 North Star (`plan.html` in the planning workspace) |
| **Code** | None yet — this repo is the Unity project skeleton |
| **Unity Editor** | Not installed on the authoring machine yet (only `Unity Hub.app`), so `Packages/`, `ProjectSettings/`, `Library/` are not generated |
| **Next step** | Install Unity 6 LTS, open this folder, then start **M1 · First-person core & mixing** |

---

## The game

### The loop
Mix → sell (dirty cash, hard-capped at **$500** until you own a front) → launder (**The Rusty Spur**: $300 dirty to buy, converts up to **$250/day** dirty → clean) → pay the weekly tribute (**$1,000 clean by Day 7, 22:00**) → level up → unlock the next city → capture it and leave an underling in charge.

- **Tactile production** — load a base, add up to 3 ingredients, cap and shake with a timing bar (`quality 0.8 / 1.0 / 1.2`). Price = `round((baseValue + Σ valueAdd) × quality × phaseMult)`, night `×1.5`.
- **Consequences with a punchline** — three starting effects (Big Head, Neon Glow, Hoppy) driven by `EffectData`, growable into the Level 10 mutation graph.
- **The Tulsa King layer** — Charm / Cut Them In / Intimidate dialogue with Respect and Heat; one recruitable underling (Darlene); one buyout target (Randy).
- **A world that never stops** — one tick = 1 in-game hour = 10 real seconds while running; offline catch-up runs up to **72 missed ticks** on load and reports what happened in a "While you were away…" digest. The `WorldSimulator` is pure deterministic C# — no `UnityEngine.Random`, no `Time.deltaTime`.
- **Open-world structure** — 6–8 cities on a 2D map, at most 2 fully playable (Ashford built by hand, City B kitbashed), the rest simulated nodes with real income, ruling factions and rival underlinks. Unlock cities by level; tribute scales as `baseQuota × (1 + 0.5 × ownedCities)`.

### The ceiling
The **Level 10 North Star** — the Heartland Corridor with 8 cities, 5 production verticals, 40+ ingredients, a Nemesis-style underworld of 100+ persistent characters, 12+ front archetypes, a 4-tier law ladder ending in a federal RICO case file, a 30-hour 4-act campaign and 4 endings — is the design ceiling this architecture is built for. It is **not** the assignment; only the cheap foundation hooks are built now.

---

## Milestones (shipping plan)

| # | Milestone | Est. | Demo test |
|---|---|---|---|
| **M1** | First-person core & mixing | 3–4 d | Walk the block, gather ingredients, mix a bottle, see its computed price, save and reload; first smoke build |
| **M2** | Economy & customers | 4–5 d | Run one day: ≥5 sales, dirty cash stops at $500, all 3 effects fire, night pays 1.5× |
| **M3** | The Tulsa King loop | 5–6 d | From new game: $1,000 clean by Day 7 → Win; miss twice → Lose |
| **M4** | Slice polish & builds | 3–4 d | Fresh Windows + macOS builds boot to a winnable, losable Ashford slice |
| **M5** | World map & levels | 4–5 d | Hit Level 2 → unlock → travel to City B, sell there, come back; save survives |
| **M6** | Living world | 5–6 d | Roll `lastSimUtc` back 3 days, reopen → digest shows rival expansion and raids; 1,000-tick unit test passes deterministically |
| **M7** | Territory war | 5–6 d | Capture City B, hold it while away, miss a tribute → strike; lose every city → Lose |

**Total ≈ 29–36 focused days** (solo, part-time estimate).

---

## Repository layout

```
Assets/_Project/
  Art/        Models · Materials · Textures · VFX
  Audio/      SFX · Music
  Data/       Ingredients · Products · Effects · Businesses · Dialogue   (ScriptableObject assets)
  Editor/     editor generator scripts (scene builders, import rules)
  Prefabs/
  Scenes/     City_Ashford.unity · City_B.unity
  Scripts/
    Core/       WorldState · GameManager · WorldSimulator pipeline · SaveSystem · GameEvents · data contracts
    Gameplay/   Player · Mixing · Economy · Dialogue · Interactables · AI · City
    UI/         HUD · phone · world map · dialogue UI
  Settings/   URP assets, Input Action asset, BalanceConfig
  Tests/      EditMode · PlayMode
```

Empty folders are tracked with `.gitkeep`; leave the placeholder until real files land there.

### Engineering rules (locked)

- One `WorldState` owned by `GameManager`; state is mutated **only** through it and announced on `GameEvents`.
- `WorldSimulator` runs a six-stage pipeline (`EconomySim → LogisticsSim → FactionAISim → NemesisSim → LawSim → StoryletDirector`); the simulation files never reference `UnityEngine`.
- All content is `ScriptableObject` data; all tunables live in `BalanceConfig`; no hardcoded city names.
- Saves are `JsonUtility`-safe: flat lists only (no `Dictionary`), with `schemaVersion` from the first save.
- UI reads state and listens to events; it never contains gameplay logic.
- `UL.Core → UL.Gameplay → UL.UI` assembly boundaries; tests cover determinism, save round-trip and pricing.

---

## Getting started

1. Install **Unity 6 LTS (6000.x)** with the URP template.
2. Unity Hub → **Add → Add project from disk** → select this repo.
   If Hub refuses to open it without project settings, create a fresh Unity 6 URP project anywhere, copy its `ProjectSettings/` and `Packages/` here, then open this folder.
3. Add packages in Package Manager: **Universal RP**, **Input System**, **AI Navigation**, **Test Framework**.
4. Bake NavMesh at edit time only (`NavMeshSurface`). Keep art low-poly, 1K textures, URP Lit + emission, standard baked lighting.
5. Start M1: greybox Ashford (Motel · Hardware Store · Alley still · The Rusty Spur · one facade), `PlayerController`, `PlayerInteractor`, `MixStation`.

### Git

- `main` is protected by convention: small commits, only after verification.
- Never commit `Library/`, `Temp/`, `Logs/`, `Builds/`, `UserSettings/` or IDE files — `.gitignore` already excludes them.
- Line endings are normalised to LF via `.gitattributes`.

---

*Design docs, the team dashboard (`dashboard.html`), agent notebooks (`docs/notebooks/`) and the agent team (`.opencode/agents/`) live in the planning workspace alongside this repo, not yet committed here.*
