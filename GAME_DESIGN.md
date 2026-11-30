# Sundown County — Game Design

Original third-person open-world crime game set in a fictional Florida-style beach town. Dark comedy, eccentric criminals, unpredictable civilians. Vertical slice = **one small, dense, polished neighbourhood** (~300 × 300 m playable) that can grow into a larger world later.

## Pillars
1. Small map, big possibilities: every block has something to do.
2. Atmosphere: golden-hour sunsets, neon nights, palm-lined streets.
3. Emergent chaos: civilians, traffic and police react to the player and to each other.
4. Personality: memorable characters (Don Culo) and humorous voice lines.

## The neighbourhood (as generated)
Roads: north–south at x = −100, −20, 60 (x = 60 is **Ocean Drive**, the coastal boulevard); east–west at z = −90, 0, 90. 12 m roads, 3 m sidewalks, crosswalks and signals at all 9 intersections.

| Area | Contents |
|---|---|
| NW block | **Sunset Palms** yellow motel-style apartment complex (L-shape, exterior walkways). Ground-floor doors 20–29; **door 28 = Don Culo** (doorbell, welcome mat). Courtyard palms, parking lot. Player spawns here next to the Caldera GT. |
| NE block | **Sunny Mart** 24/7 convenience store (robbable — phase 9), **Gulf Breeze Gas** station with canopy and pumps, pink mid-rise with balconies. |
| SW block | Pastel houses, back alley with dumpsters, **player safehouse** (teal house, garage, green save marker). |
| SE block | **Sundown Arms** gun store, teal apartment tower, parking lot, alley, laundromat. |
| Outer strips | Rows of houses north, south and west. |
| Beachfront | Boardwalk, sand, umbrellas, lifeguard tower, **Sundown Pier Ferris wheel** (rotating, neon rim), ocean (swimmable). |
| Boundaries | Ocean (east), elevated freeway embankments (north/south), sound wall + hedge (west); distant skyline sells a bigger city. |

## Characters
**Don Culo** — eccentric, short-tempered Mexican crime boss. Light olive skin, black moustache, long black ponytail, yellow-and-red straw hat, crooked twisted teeth, light-blue bathrobe, red sandals, green beer bottle in **left** hand, constantly yelling. Introduced in mission 1 via a six-shot cinematic that follows the **player-supplied storyboard and audio recording exactly** (not yet supplied).

## Vehicles (VehicleDefinition assets)
| Name | Style | Notes |
|---|---|---|
| Caldera GT | Sports | fastest, grippy, RWD |
| Marlin Sedan | Sedan | everyday civilian car |
| Thunderhorse | Muscle | big torque, loose rear |
| Tidewater SUV | SUV | AWD, heavy |
| Gator Pickup | Pickup | heavy, open bed |
| County Interceptor | Police | lightbar, fast |

## Controls (keyboard/mouse; gamepad mapped too)
WASD move · Shift sprint · Alt walk · Space jump / handbrake · Ctrl crouch · RMB aim (over-shoulder) · Wheel camera distance · **C** recenter camera · **V** wide view · **F** enter/exit vehicle · **E** interact · L headlights · hold T fast-forward time · Esc release mouse.

## Systems overview
See ROADMAP.md for build order; PROGRESS.md for what is actually implemented and verified.
Missions planned: (1) Don Culo introduction, (2) vehicle job + confrontation, (3) cinematic robbery + getaway. Free roam: store robberies, car theft, gun shop, police escapes, Ferris wheel ride, safehouse, hidden spots.
