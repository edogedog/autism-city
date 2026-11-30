# Known issues

| ID | Area | Issue | Severity | Notes |
|---|---|---|---|---|
| B1 | Lighting | Night sky renders near-black: procedural skybox goes dark once the sun sets regardless of tint/exposure. | Low (cosmetic) | Replace with gradient/cubemap night sky + stars in polish pass. |
| B2 | Art | All characters, vehicles and buildings are primitive placeholders; character "animation" is procedural limb swinging. | Expected | No models/animations in project yet. Swap via BuildKit / Animator later. |
| B3 | Audio | Engine/skid sounds are synthesised placeholders. | Expected | Assign real clips on VehicleAudio. |
| B4 | Vehicles | No visual deformation on collision (health only); no damage smoke yet. | Low | Phase 13 polish. |
| B5 | World | Shops are closed boxes (no interiors yet). | Expected | Phase 9. |
| B6 | Editor | Batch-mode logs show `ArgumentOutOfRangeException` from `UnityEditor.Search` at startup. | None (Unity internal) | Ignored by smoke test. |
| B7 | Perf | ~4.7k renderers; static batching enabled but no LODs/occlusion bake yet; FPS not profiled on a GPU build yet. | Medium | Phase 13: occlusion bake, LOD groups, profile. |
| B8 | Doorbell | Ringing door 28 only shows a notice — cinematic blocked on owner's storyboard + audio. | Blocked | Phase 10. |
| B9 | Lighting | Camera-rotation light flicker: fixed shadow acne/SSAO noise/bloom sparkle — awaiting user confirmation. | Medium | If it persists, ask what flickers (shadows? glowing signs? whole scene?). |
| B10 | Traffic | Opposing left-turners share a green and rely on obstacle braking; possible fender-benders at intersections. | Low | Add protected-turn logic / yield rules. |
| B11 | NPC | Civilian "voice lines" are speech bubbles only (no audio yet). | Expected | Hook AudioSource when recordings exist. |
