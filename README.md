# UNDERLORD — Unity working folder

This folder is the game build: a Unity 6 LTS (6000.x) URP project and its own git repository.
Planning lives one level up: [`../plan.html`](../plan.html) (design), [`../dashboard.html`](../dashboard.html) (team board), [`../docs/notebooks/`](../docs/notebooks/) (agent notebooks).

## Status

Skeleton only. **No Unity Editor is installed on this machine yet** (only `Unity Hub.app`), so `Packages/`, `ProjectSettings/` and `Library/` have not been generated.

## First open (once a Unity 6 LTS editor is installed)

1. Unity Hub → **Add → Add project from disk** → select this `game/` folder.
2. If Hub will not open it without project settings, create a new Unity 6 project (URP template) anywhere, copy its `ProjectSettings/` and `Packages/` into `game/`, then open `game/` from Hub.
3. Add packages via Package Manager: Universal RP, Input System, AI Navigation, Test Framework (exact names/versions are whatever the installed Unity 6 LTS ships).
4. Save scenes to `Assets/_Project/Scenes/` — `City_Ashford.unity`, `City_B.unity` (see `plan.html` §07).

## Layout (`plan.html` §07)

```
Assets/_Project/
  Art/        Models · Materials · Textures · VFX
  Audio/      SFX · Music
  Data/       Ingredients · Products · Effects · Businesses · Dialogue   (ScriptableObject assets)
  Editor/     editor generator scripts (scene builders, import rules)
  Prefabs/
  Scenes/     City_Ashford.unity · City_B.unity
  Scripts/
    Core/       WorldState · GameManager · WorldSimulator · SaveSystem · GameEvents · data contracts
    Gameplay/   Player · Mixing · Economy · Dialogue · Interactables · AI · City
    UI/         HUD · phone · world map · dialogue UI
  Settings/   URP assets, Input Action assets, BalanceConfig
  Tests/      EditMode · PlayMode
```

Empty folders are tracked with `.gitkeep`; leave the placeholder in place until real files land in a folder.

## Git

- Default branch: `main`. Commits are deliberate: make them after Ada's audit / user approval.
- No remote is configured yet. To back up online:
  `git remote add origin <your-repo-url>` then `git push -u origin main`.
- `Library/`, `Temp/`, `Logs/`, `Builds/`, `UserSettings/` and IDE files are ignored by `.gitignore` — never commit them.
- Line endings are normalised to LF by `.gitattributes`.
