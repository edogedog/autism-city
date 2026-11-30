# Roadmap

Order follows the brief. A phase is "done" only when it compiles, validates, passes the smoke test, and is documented in PROGRESS.md.

| # | Phase | Status |
|---|---|---|
| 1 | Inspect & establish foundation (project, packages, architecture, docs, tooling) | ✅ done |
| 2 | Player movement & camera | ✅ done (placeholder character, procedural limb animation) |
| 3 | Small neighbourhood | ✅ first pass (generated blockout with detail) |
| 4 | Lighting & graphical quality | 🟡 first pass (day/night, post-FX, neon, lamps); night sky + PBR textures pending |
| 5 | Vehicles & traffic | ✅ first pass (6 vehicles, AI traffic with signals, carjacking) |
| 6 | NPC AI | ✅ first pass (civilian FSM, personalities, reactions, memory, speech bubbles) |
| 7 | Combat & weapons | ✅ first pass (melee, 4 guns, NPC/police pistols) |
| 8 | Police & wanted system | ✅ first pass (witnesses, last-known search, cruisers, officers, busted) |
| 9 | Stores & economy (Sunny Mart robbery, Sundown Arms shop, cash) | ✅ first pass |
| 10 | Don Culo cinematic & mission 1 | ✅ (6-shot Timeline cutscene on owner audio, full mission with $300 payoff) |
| 11 | Missions 2–3 & activities (Ferris wheel ride, safehouse) | ⬜ |
| 12 | Saving, audio, full UI (minimap, map, weapon wheel, menus) | ⬜ |
| 13 | Test, profile, optimise, polish | ⬜ |

## Next up (phase 7 → 8)
1. Combat: pistol/shotgun/SMG/rifle with recoil, reload, muzzle flash, impacts, hit reactions, ragdoll-lite; melee. Gunfire raises GameEvents.Danger (civilians already react).
2. Armed/aggressive civilians: 50/50 draw weapon + signature line when provoked.
3. Police & 5-star wanted system (phase 8) using witnesses + last-known-position search.

## Asset needs (owner)
- Rigged character models + animations (Mixamo-style humanoids) to replace primitive characters.
- Vehicle models, building/prop models or a tropical city asset pack (optional — primitives work meanwhile).
- **Don Culo storyboard (6 shots) + recording** (doorbell + dialogue) — required for phase 10.
- Engine/gun/ambient sounds and licensed radio music (synthesised placeholders until then).
