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

## 2026-11-30 (night) — Session 3: Don Culo cutscene + mission 1, armed civilians, diversity

### Verified (automated) — smoke test **30/30 PASS**, compile 0 errors / 0 warnings, validate OK
- Doorbell 28 starts the cutscene (input locked) · Cinemachine Timeline cuts to shot 3 on time (camera exactly on the shot cam) ·
  Don holds the bottle until the throw · bottle smashed at 15.1 s · cutscene lasts 27.2 s real time (audio 27.06 s) · control returns outside door 28
- Mission 1 end to end: pet store → E takes the dog → dog released at the Perros house → 3 crew spawn → real punch (virtual gamepad) 60→38 HP →
  crew beaten → back to Don → **MISSION PASSED, wallet = $300**
- Armed civilians: forced gun branch → pistol drawn + Confront; forced fist branch → no gun + Confront
- Visual review: 12 rendered cutscene frames checked against the storyboard (fixed: giant mouth scale bug, hourglass plant, shot-5 framing, head pitch in shot 3, blown-out robe)

### Implemented
- **Don Culo flat:** north wing of Sunset Palms carved open behind door 28 (generic box-subtraction tool), hinged green door, red walls + 80s dark wood wainscot,
  terracotta floor, filthy green carpet (dirt, blood splats + smear), 14 trash bags, cans/bottles/pizza boxes, orange velour couch with striped blanket,
  CRT TV, coffee table, kitchenette + 80s fridge, plant by the door, sunburst mirror, poster, photos, spinning ceiling fan, warm lighting.
- **Don Culo model:** light olive skin, black moustache, long black ponytail, yellow straw hat with red crown/band, crooked twisted teeth (upper + lower), light-blue
  robe with sash/lapels/pockets, red sandals, green beer bottle in the LEFT hand, angry brows, beer drool. Jaw + mouth driven by lip sync.
- **Cutscene (Timeline + Cinemachine):** `Assets/_Project/Data/Cutscene_DonCulo.playable` — audio track = owner's `Assets/donculo.mp3`, Cinemachine shot track with
  6 shots (0–4.2 door bust · 4.2–8.6 let in/show around · 8.6–12.6 mess + pointing · 12.6–14.5 close, arms up · 14.5–20 over Don's shoulder, bottle thrown at the
  wall behind the player, smash at 15.1 · 20–27.4 from behind both, Don turns and points: go get the dog). Handheld noise, slow camera drift, letterbox bars.
  Actor performances are keyframed (`CutsceneActor`) with automatic walk cycles, voice-driven "improvised" body agitation, poses stepped at 20 fps for a slight
  rotoscoped feel, and lip sync baked from the recording's loudness from 2.0 s. Fade back to gameplay, camera snaps behind the player.
- **Mission 1 "Don Culo: Get the Dog"** (`Mission_DonCuloIntro`, checkpoints, fail on death → retry from checkpoint): ring door 28 → cutscene → drive to
  **Paws & Claws** pet store (replaces the laundromat) → E to take the dog → dog follows / rides in the passenger seat → **Perros crew house** (north row, graffiti,
  red door) → E to let the dog loose at the doorstep → 3 crew members spill out and brawl → return to Don at door 28 → **$300**.
- Systems added: `MissionManager`/`MissionBase` (objective text, marker beam + ring, HUD arrow with distance), `PlayerWallet` + cash HUD, `PlayerMelee`
  (LMB/RT jab with soft-lock), `EnemyBrawler` (chase, punch, stagger, KO by fists or car), `DogCompanion`, HUD banner MISSION PASSED/FAILED/WASTED.
- **Civilians:** 10 pedestrian looks with more skin-tone variety, including more Black residents. Aggressive civilians now 50/50 when provoked: pull a pistol +
  signature line ("Wrong county, wrong day, homie!") and shoot (hit chance falls with distance, gunfire scares everyone), or fistfight. Choice is personality-
  based only. Civilians take damage (punches/gunfire) and can be knocked out.

### Decisions made overnight (owner asleep) — easy to change
- Shot 5 follows the written instruction ("behind Don, player's face"); bottle is thrown at the wall *behind the player* so the throw is readable in that framing.
- Shot 6 starts like storyboard panel 6 (both from behind, facing the stain) then Don turns and points (written instruction).
- Rival crew named "Perros" (from Don's line); no subtitles for the cutscene (lines are in the recording only).
- "Famous line" wasn't specified → `NPCLines.SignatureLine` (one constant, change freely).
- Character animation is keyframed poses on the primitive rigs (no imported Animator clips exist yet); Timeline drives audio + cameras, actors are sampled from it.

## Session 3b — player weapons, Sundown Arms shop, traffic deadlock fix
- Verified: smoke test **37/37 PASS** (adds: buy pistol with keys $300→$100, shop closes/input returns, 3 shots use 3 rounds, bullets damage a parked car 1000→922, R reloads 12/33, no gridlocked traffic over 15 s).
- Weapons: `WeaponDefinition` assets — Pistol $200, Pump Shotgun $650, Micro SMG $900, Assault Rifle $1500 (ammo per mag $40–90). `PlayerWeapons`: 1–4 / Q switch, 0 or ` holster, LMB fire (hold for SMG/rifle), RMB aim, R reload, crosshair-accurate shots traced from the muzzle (walls block), recoil, muzzle flash light, pooled impacts (dust/blood + bullet holes), synthesized gunshots per weapon. Gunfire scares civilians (Danger 35 m) and raises `PlayerWeapons.ShotFired` for the wanted system.
- Shop: E at Sundown Arms → panel with prices/owned state; 1–4 buys gun or a magazine; E/Esc leaves; movement frozen while shopping.
- HUD: crosshair, ammo/reserve/RELOADING, shop panel.
- Traffic: honest stuck detection (only waiting at a red counts as legit; queues behind a red propagate), deadlock breaker (blocked by a non-waiting traffic car >5 s → creep 2.5 s ignoring cars, never through a red, never through people).

## Session 3c — Sunny Mart robbery, traffic overhaul (soak-tested)
- Verified: full smoke test **38/38 PASS**; focused robbery test (6 drops in 5.6 s, $484 collected); **60 s traffic soak: 0 stuck**.
- Sunny Mart is enterable: carved interior with tiled floor, fluorescent lights, 3 product aisles, glowing coolers, counter/register/lottery,
  cigarette wall, clerk. **Robbery:** aim a gun at the clerk inside → hands up + pleading, a cash stack every second while you keep aiming
  (6 × $45–95), stop aiming → "I'm calling the cops!"; shoot the clerk → no payout. Store refills after 4 min. Raises Robbery/Murder crimes.
- New `GameEvents.Crime` (Gunfire, Assault, Carjack, Robbery, Murder…) for the wanted system; `CashPickup` (walk over to collect).
- **Traffic bugs found by a new 60 s soak test and fixed:**
  1. All initially spawned cars appeared at the world origin and exploded apart (interpolated Rigidbody moved via transform) → instantiate at pose + set rb.position.
  2. Dead-end U-turns failed (cars drove into walls / off the map) → **perimeter frontage roads** now join every street end into loops (no dead ends).
  3. Missed turn waypoints caused circling → waypoints behind the car count as passed; off-route cars (>8–10 m) are recycled when unseen.
  4. Intersection jams → left turns yield to oncoming traffic, "don't block the box" exit check, all-red 2.5 s, standoff right-of-way, reverse-and-retry when hung on static obstacles.
- Street lamps moved out of the old dead-end turnarounds. Smoke test has focused modes: `RunRobbery`, `RunTraffic`.

## Session 3d — police + 5-star wanted system
- Verified: full smoke test **40/40 PASS** (robbery → 2★, police respond); focused police test (`RunPolice`): crime report → 2★ · cruisers route in and
  park on the nearest street · officers deploy and open fire · escaping out of the search zone clears the stars · 1★ unarmed arrest → BUSTED
  (−$100, released at the County Sheriff substation, stars cleared).
- `WantedSystem`: crimes count only when witnessed (civilians in view report after 2.5 s; police see/hear immediately; robberies always reported).
  Stars: gunfire/assault/carjack 1★, robbery/murder 2★ (repeat murders escalate), attacking a cop 3★, killing cops 4★+. Police hunt the
  **last known position**; stars clear after staying unseen *outside the search zone* (35 + 15/★ m) for 10 + 6/★ s. HUD stars flash while searching.
- `PoliceManager`: 1 cruiser per star (max 4), 4★+ mixes in faster SUV units; spawn out of sight on the road graph, recycled when the heat is off.
- `PoliceUnit`: Dijkstra routing on the road graph (planned from the junction ahead), direct pursuit + ramming when chasing the player's car,
  parks on the nearest road point and deploys 2 officers when the suspect is on foot, shoves through traffic after 1.5 s (never through people),
  reverse-unstick, siren + flashing lightbar, can be carjacked (counts as attacking a cop).
- `PoliceOfficer`: arrest at 1★ vs an unarmed player on foot (2.5 s in range → BUSTED); otherwise holds a firing distance and shoots (accuracy grows
  with stars; shoots your car if you're driving); can be shot (AttackCop/KillCop) or run over.
- Missions: getting busted fails the mission and retries from the checkpoint. Civilians now report assault/murder (incl. hit-and-run).
- Test harness: exceptions inside a step fail the run once instead of looping; focused modes `RunRobbery`, `RunTraffic`, `RunPolice`.

## Session 3e — save/load, menus, minimap (IN PROGRESS at usage limit)
- Implemented, compiles (0 errors/warnings), scene validates: JSON `SaveManager` (position, health, cash, weapons/ammo, missions + checkpoint,
  time of day, persistent world vehicles; cars left at the safehouse are flagged owned), safehouse `SavePoint` (E to save), title screen
  (New Game / Continue / Quit), pause menu on Esc (Resume / Save / Load / Settings / Quit to title), settings (quality, volume, mouse
  sensitivity; PlayerPrefs), rotating minimap + full map on M with player/objective/police blips and a GPS route along the road graph.
- Regression smoke test re-run after these changes (see commit message for result).
- **Not yet verified by automated tests:** save→load round trip, pause/settings buttons, minimap rendering/visuals. Next step: add those checks.
