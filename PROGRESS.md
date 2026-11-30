# Progress log

## 2026-11-30 — Session 1: phases 1–3 (+ first pass of 4 and vehicles from 5)

### Verified (automated, Unity 6000.6.10f1 batch mode)
- **Compile:** 0 errors, 0 warnings.
- **Scene generation + reload + dependency validation:** `[Validate] OK — no problems found` (player, camera, 7 vehicles with 4 wheels/seat/exit each, signals wired, water, no missing scripts). NavMesh baked.
- **Play-mode smoke test (virtual keyboard): 10/10 PASS**
  - spawns grounded (y = 0.23) · W runs 8.5 m in 2 s · sprint 7.4 m/s · jump +0.48 m
  - F enters Caldera GT · W reaches 47 km/h in 3.5 s · S brakes to 3 km/h in 1.6 s
  - F exits, player grounded on the sidewalk · no errors/exceptions in log
- **Visual review:** 7 screenshots (sunset streets, door 28, beach/Ferris wheel, night store/pier, aerial) inspected; fixed over-saturated grading, wrong sun arc, drooping palms, sign text rendering through walls, blown-out night glow.

### Implemented
- Project: URP template + Cinemachine 3.1.8, Timeline 1.8.13, AI Navigation, Input System. Product name "Sundown County". Shadow distance 120 m.
- Core: `IInteractable`, `IDamageable`, `GameEvents` bus.
- Player: input reader (KB/M + gamepad, global disable for cutscenes), CharacterController motor (walk/run/sprint/crouch/jump/swim, camera-relative, aim strafing, grounded grace), health/fall damage/death/respawn, interactor (E / F prompts), procedural limb animation for the placeholder body.
- Camera: custom GTA-style orbit cam — collision, over-shoulder aim, zoom, vehicle mode with auto-align, C recenter, V wide view, smooth (non-snapping) walk↔drive transitions, speed FOV.
- Vehicles: data-driven `VehicleDefinition` (6 types), WheelCollider physics, handbrake drift, steering falloff, downforce, headlights/brake lights, collision damage, enter/exit with door-side blocking check, synthesized engine + skid audio.
- World: day/night cycle (sunrise 06:00 / sunset 20:00, golden hour start 18:24), post-FX volume (ACES, bloom, grading, vignette) + SSAO, street lamps that switch on at night, 9 traffic signals cycling, Ferris wheel rotation, palm sway, ocean water volume (swimming), world location registry.
- Neighbourhood generator (`Sundown County ▸ Build Neighborhood Scene`): roads/markings/crosswalks, 12 blocks, Sunset Palms apartments with door 28 + doorbell, Sunny Mart, gas station, safehouse, Sundown Arms, residential rows, alleys, parking lots, beach + boardwalk + Ferris wheel, natural boundaries, distant skyline, ~120 palms, lamps, benches.
- UI: basic HUD (prompt, clock, health, speedometer, notices, controls help).
- Custom HLSL shader `SundownCounty/WorldText` for depth-tested glowing signs.
- Editor tools: generator, validator, smoke test, screenshot capture, auto-open game scene.

### Not done / not verified
- Not profiled for FPS on a real GPU build (batch tests run headless).
- Camera feel, drift handling and swimming verified only by code review — not covered by the smoke test; needs a human play session.
- Everything in ROADMAP phases 5b–13.

## 2026-11-30 — Session 2: light flicker fix, traffic (phase 5b), civilians (phase 6)

### Verified (automated)
- Compile 0 errors / 0 warnings · scene validate OK · **smoke test 15/15 PASS**
  - previous 9 player/vehicle checks still pass
  - 12 AI cars spawned, 10/12 drove >15 m in 10 s (others plausibly at red lights), 12/12 upright
  - 26 civilians spawned, 26/26 walked >3 m in 10 s · clean log

### Implemented
- **Flicker fix** (user report: lights twitch when rotating camera): shadow depth bias 0.1→1, normal bias 0.5→1.2 (shadow acne at low golden-hour sun), shadowmap 4096, SSAO switched from blue-noise to interleaved-gradient, bloom threshold 1.35 + clamp + HQ filtering (thin window strips no longer sparkle). *Needs user confirmation in a real play session.*
- **Traffic:** `TrafficNetwork` road graph (18 junctions, 2 lanes each way, right-hand), `TrafficDriver` AI (pure-pursuit steering, obeys signals, stops for cars/people/player ahead, bezier turns, U-turns at map-edge dead ends), `TrafficManager` (pooled, 12 cars, spawns out of view 45–170 m, despawns far/stuck/flipped when unseen). 6 traffic prefabs.
- **Carjacking:** F on an AI car ejects the driver (`IVehicleAI`, `GameEvents.Carjacked`), who appears on foot and yells/flees or confronts.
- **Civilians:** `PedestrianAI` FSM — walk sidewalks, idle, hang out at shops, sit on benches, chat in pairs, dodge speeding player cars, flee danger (crashes, carjacks), knocked down by cars (gets up hurt/angry or dies at >54 km/h), remembers hostility (aggressive types confront after repeated shoves), E to talk. Personalities: Calm/Chatty/Nervous/Aggressive. Humorous lines as speech bubbles. `PedestrianManager` pooled 26. 8 pedestrian prefabs.
- NavMesh: roads are a high-cost area except crosswalk zones → civilians use crosswalks. Parked/stopped cars carve the NavMesh.
- Physics layers Vehicle(8)/Pedestrian(9): cars don't crash into pedestrian bodies; hits detected by triggers. Camera ignores pedestrians.

### Not verified
- Traffic behaviour over long sessions (gridlock, intersection collisions on left turns), civilians' crosswalk use, knockdown/confront/talk flows — code-reviewed only, not covered by the smoke test.
