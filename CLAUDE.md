# CLAUDE.md — Sundown County (Unity project "autism city")

Guidance for AI/dev agents working in this repo. Read GAME_DESIGN.md (what), ROADMAP.md (order), PROGRESS.md (state), BUGS.md (known issues).

## Project
- Unity **6000.6.10f1**, URP 17.6 (PC_RPAsset, Forward+, SSAO renderer feature), Input System (new only), Cinemachine 3.1.8, Timeline 1.8.13, AI Navigation 2.0.16.
- All game content lives in `Assets/_Project/`. `Assets/Settings/` holds URP assets from the template.
- Game scene: `Assets/_Project/Scenes/SundownCounty.unity` — **generated**, do not hand-edit; change the generator instead.

## Layout
```
Assets/_Project/
  Scripts/<System>/      runtime code, namespace SundownCounty.<System>
    Core/                interfaces (IInteractable, IDamageable), GameEvents bus
    Player/ Camera/ Vehicles/ World/ UI/   (implemented)
    Traffic/ NPC/ Police/ Combat/ Weapons/ Missions/ Cinematics/ Economy/ Audio/ SaveSystem/  (empty, upcoming)
  Editor/                SundownCounty.EditorTools: BuildKit (geometry helpers), SundownWorldBuilder (scene generator),
                         SundownProjectTools (validator, auto-open), SundownSmokeTest, SundownScreenshots
  Shaders/               WorldText.shader (depth-tested TextMesh signs, HLSL)
  Data/                  VehicleDefinition assets, post-FX profile, NavMesh data (generated)
  Materials/Generated/   generated URP Lit materials
```

## Rules
- One MonoBehaviour/ScriptableObject per file, file name == class name (Unity serialization).
- Systems talk through `GameEvents` / interfaces, not direct references, where practical.
- Input only via `PlayerInputReader` (set `PlayerInputReader.InputEnabled = false` for cutscenes).
- Never mutate material assets at runtime; `DayNightCycle` clones glow materials.
- Don't hardcode map dimensions in gameplay systems; use `WorldLocation` ids (`player_spawn`, `safehouse`, `doncul_door`, `store_sunnymart`, `store_gunstore`, `ferris_wheel`).
- Placeholder art is built from primitives in `BuildKit`. Never claim models/animations/audio exist when they don't.
- Use `FindAnyObjectByType` / `FindObjectsByType<T>()` (the sort-mode overloads are obsolete in 6000.6).

## Verify every change (batch mode; Unity must NOT have the project open)
```bash
U="/c/Program Files/Unity/Hub/Editor/6000.6.10f1/Editor/Unity.exe"; P="C:/Users/edgar/Documents/unitt/unityprojs/autism city"
# 1. compile + regenerate scene + reload + validate (exit 0 = OK)
"$U" -batchmode -nographics -quit -projectPath "$P" -executeMethod SundownCounty.EditorTools.SundownProjectTools.BuildAndValidateFromCommandLine -logFile build.log
# 2. play-mode smoke test with virtual keyboard (no -quit; exit 0 = PASS)
"$U" -batchmode -nographics -projectPath "$P" -executeMethod SundownCounty.EditorTools.SundownSmokeTest.Run -logFile smoke.log
# 3. review screenshots -> <project>/Screenshots (needs GPU, so no -nographics)
"$U" -batchmode -quit -projectPath "$P" -executeMethod SundownCounty.EditorTools.SundownScreenshots.Capture -logFile shots.log
```
grep logs for `error CS`, `warning CS`, `[Validate]`, `[SmokeTest]`. The `UnityEditor.Search` ArgumentOutOfRange in batch logs is a Unity editor-internal issue, not ours.
