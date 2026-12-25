# Realistic spell VFX and ruins arena: design

Status: approved in chat on 2026-12-25.

## Intent

Spells should look and sound like Elden Ring: realistic, heavy, with sound and visuals working together.
The current look reads as "animated", and the surroundings do not feel real.

## Goals

- A new scene: a collapsed gothic chapel at dusk, with mist, cliffs and dead trees.
- Spells built from a small bright core, dense lit smoke, embers, heat distortion, light cast on nearby
  stone, and marks left behind. Less saturated color, less bloom. Magic circles stay, thinner and dimmer.
- Impacts: a very short hitstop, dust and stone fragments.
- Dummies: no full-body flash. Scorching, frost and breaking apart show the damage. Damage numbers are off by default.
- Sound: layered CC0 recordings (charge, release, impact, tail) with reverb that fits the ruins.

## Non-goals

- No change to gestures, seals, the moveset, damage values or the LHAN game's look.
- No replacement of `HandSpellArena.unity`; it stays as it is.

## Anti-goals

- No camera shake: it causes motion sickness in VR.
- No non-commercial (NC), no-derivatives (ND) or unclear licences.

## Constraints

- Unity 6000.3, URP 17.3, Quest via Link (rendered on the PC).
- Element behavior stays in the hit pipeline. Forms decide only where and when.
- Every authored asset keeps its procedural fallback.
- CC-BY assets are credited in a credits file in the repository.
- The user approves the list of audio files before anything is downloaded.
- No paid generation.

## Approaches

1. **Simulate in Blender, render to flipbooks for Unity (chosen).** Most realistic, and it fits the existing
   flipbook support. Costs render time.
2. Tune the current shaders and particles only. Fast, but the code-drawn look remains.
3. Buy an Asset Store VFX pack. Fast and good-looking, but costs money and fits the element system poorly.

## Order

1. Vertical slice: the full Fire spell set in the new scene. The user reviews it.
2. After approval: Lightning, Water/Ice, Earth, Wind, Light.

## Candidate assets

| Use | Asset | Source | Licence |
|---|---|---|---|
| Dummy | Medieval Combat Dummy, `0b3ab64360374a0e9ee3a5923c437995` | Sketchfab | CC-BY |
| Armored target | Old king armor, `f5a4479d211e49d49937b55fd9478e85` | Sketchfab | CC-BY |
| Ruins | Collapsed Gothic Chapel Ruin, `993a5bada2bd4f34846051f497eb38b3` (needs decimation) | Sketchfab | CC-BY |
| Ruins | Stone Arch Pillars - Ruins, `a1a8e633c9aa40c08b4d2a0631ac61d2` | Sketchfab | CC-BY |
| Ice (after the slice) | Ice Cluster, `4d2271f8bf7f400e9a5c8f10812a32de` | Sketchfab | CC-BY |
| Sky, cliffs, dead trees | `rock_face_02`, `dead_tree_trunk_02`, `tree_stump_01`, and an overcast or dusk HDRI | Poly Haven | CC0 |

These were chosen by name, licence and face count. Check how each one looks before using it.

## Left to the builder

Particle counts, exact timings, texture sizes, decimation targets and scene layout.
