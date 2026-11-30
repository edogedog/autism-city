# Roadmap

Order follows the brief. A phase is "done" only when it compiles, validates, passes the smoke test, and is documented in PROGRESS.md.

| # | Phase | Status |
|---|---|---|
| 1 | Inspect & establish foundation (project, packages, architecture, docs, tooling) | ✅ done |
| 2 | Player movement & camera | ✅ done (placeholder character, procedural limb animation) |
| 3 | Small neighbourhood | ✅ first pass (generated blockout with detail) |
| 4 | Lighting & graphical quality | 🟡 first pass (day/night, post-FX, neon, lamps); night sky + PBR textures pending |
| 5 | Vehicles & traffic | 🟡 vehicles done (6 types, drivable); **traffic AI next** |
| 6 | NPC AI | ⬜ NavMesh is baked; FSM pedestrians next |
| 7 | Combat & weapons | ⬜ |
| 8 | Police & wanted system | ⬜ |
| 9 | Stores & economy (Sunny Mart robbery, Sundown Arms shop, cash) | ⬜ |
| 10 | Don Culo cinematic & mission 1 | ⬜ **blocked on storyboard + audio recording from owner**; door 28 + doorbell hook ready |
| 11 | Missions 2–3 & activities (Ferris wheel ride, safehouse) | ⬜ |
| 12 | Saving, audio, full UI (minimap, map, weapon wheel, menus) | ⬜ |
| 13 | Test, profile, optimise, polish | ⬜ |

## Next up (phase 5b → 6)
1. Lane graph generated from road layout; TrafficVehicle AI driving VehicleController (respect TrafficLightController.CanGo, follow distance, despawn/respawn ring around player, pooled).
2. Pedestrian FSM (wander sidewalks → cross at crosswalks → idle/sit at benches → flee/react), NavMesh agents, pooled.
3. Then combat (phase 7).

## Asset needs (owner)
- Rigged character models + animations (Mixamo-style humanoids) to replace primitive characters.
- Vehicle models, building/prop models or a tropical city asset pack (optional — primitives work meanwhile).
- **Don Culo storyboard (6 shots) + recording** (doorbell + dialogue) — required for phase 10.
- Engine/gun/ambient sounds and licensed radio music (synthesised placeholders until then).
