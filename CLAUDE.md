# HandSpells

Unity 6000.3.16f1, URP 17.3, OpenXR 1.15.1 + XR Hands 1.10, Quest via Link.
Hand-gesture spell casting: seal (hand shape) × hand count × motion → technique × element → VFX.
**Right hand only for now** (`HandTrackingHub.rightHandOnly`, default on): left hand is always untracked,
no two-hand moves; webcam sources map any detected hand to Right. Moveset: docs §2.11 "Chiêu tay phải".
Webcam tracking = Python MediaPipe bridge (`scripts/hand_bridge/run.sh`, UDP 5065); `HandBridgeLauncher` on the
Webcam GO starts it on Play and kills it on Stop (reuses a bridge already running).
Split out of Cycling-to-Walking; must stay independent of it (hardware feedback goes through
`SpellCast` / `SpellImpact` events, never direct references). Full design: `docs/HAND_GESTURE_SPELL_PLAN.md`.

## Architecture (Assets/HandSpells/Scripts, asmdef `CyclingToWalking.HandSpells`)

Data flow: `Sources` → `HandTrackingHub` → `Gestures/GestureEngine` → `Spells/SpellCaster` → `SpellBook` → `Spells/Forms/*Effect` → `VFX`.

- `Core/` hand types. `Sources/` `IHandSource`: `XRHandsSource` (Quest), `SimulatedHandSource` (keyboard/mouse test).
- `Gestures/` seal arming + trigger tokens (Stroke, Contact, Transition, Circle, Hold), soft scores × tracking confidence.
- `Defs/` ScriptableObjects: `HandPoseDef`, `MotionDef`, `AbilityDef`, `TechniqueDef`, `ElementDef`, `ReactionDef`, `BimanualRelationDef`, `FusionTable`, `SpellBook`, `VfxLibrary`.
- `Spells/` `SpellEffect` base (Release → Travel → Impact → Aftermath, power scales size/light/sound). Forms: Projectile, Beam, Cone, Area, Wall, Shield, Sweep, Vortex, Crush.
- `VFX/` `VfxKit` (procedural textures, URP particle materials, particle presets), `VfxArt`, `VfxComponents`, `ProceduralAudio`.
- `World/` reactive props: Burnable, Puddle, Swayable, LampPost, PhysicsProp.
- `Presentation/` HUD, hand + charge visualizers.
- `Editor/HandSpellsSetup.cs`: menu `Tools/Hand Spells/{Create Default Assets, Build Test Scene, Build Arena Scene (realistic)}`.

Data assets: `Assets/HandSpells/Data/{Poses,Motions,Abilities,Techniques,Elements,Reactions,Relations}`.
Scenes: `Assets/HandSpells/Scenes/HandSpellTest.unity`, `HandSpellArena.unity`.
Arena reuses scanned models under `Assets/Environment/Photogrammetry` and materials in `Assets/Environment/Scenarios/Materials`.

## Rules

- New seal / motion / spell = new ScriptableObject asset, not new code, unless a new Form or trigger type is needed.
- Element behavior lives only in the hit pipeline (`SpellEffect.Damage`) and trait reads; Forms decide only where/when.
- After any C# change: check the Unity console for compile errors before using new types.
- Keep `.meta` files with their assets; never regenerate GUIDs.

## Orchestration (main session = Opus, planner)

The main session plans, decides architecture, writes briefs, and reviews results.
It delegates execution to subagents in `.claude/agents/` and keeps its own context small.

| Agent | Model | Use for |
|---|---|---|
| `unity-scout` | haiku | Find code, assets, GUIDs, scene objects, API signatures. Read-only. |
| `light-task` | haiku | Small, fully specified jobs: tweak data asset values, 1–2 file edits with exact instructions, console check, run tests, menu items. |
| `vfx-builder` | sonnet | New or reworked effects, Forms, particle/material/shader work, visual iteration with screenshots. |
| `model-pipeline` | sonnet | 3D models: Blender, asset import, scale, URP materials, prefabs, placing in scenes. |

Delegation rules:
- Do it inline when it is a few tool calls; a subagent starts cold and re-reads context.
- Never take screenshots or Blender `look` images in the main session; subagents look and report in text.
- Each brief states: goal, exact files/assets, constraints from this file, and what "done" means (e.g. "compiles, console clean, screenshot shows X").
- Independent briefs can run in parallel, but never two writers on the same files.
- After a builder finishes, send `light-task` to verify (console + tests) if the builder did not.
- `model-pipeline` must not use paid generation (`generate_3d`, `generate_image`, `generate_video`) unless the brief says it is allowed.
