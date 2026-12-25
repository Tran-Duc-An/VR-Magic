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
- `LHAN/` offline 3D dungeon game — now lives entirely under `Assets/LHAN` (scene `Assets/LHAN/Scenes/LHAN.unity`,
  `Assets/LHAN/Editor/LHANSetup.cs`; scripts `Assets/LHAN/Scripts/CrankKnight`; UI `Assets/LHAN/Scripts/UI`;
  art `Assets/LHAN/Art`; dark-fantasy UI kit `Assets/LHAN/Resources/LHAN/UI`, built by `UiPrefabBuilder`). **English only, no Vietnamese**
  in the game, HUD or debug windows. `CrankFeedClient` reads the CrankLink app feed (`http://localhost:8765/latest`, see `docs/CRANK_KNIGHT.md`);
  enemies implement `IDamageable` + `IAimTarget` (`SpellCaster.ResolveAim` and projectile homing use `AimTargets.All`;
  `SpellCaster.castOrigin` spawns spells at the player instead of the tracked hand).
- **LHAN (RELIC RUN) has no magic**: no staffs, wands, spells, elements, mana or energy, no wizards (GDD intro, `NoMagicTests`). The spell system above is HandSpells only.
- LHAN screens, transitions, objective line, settings = `docs/UX_FLOW.md`. Menus derive from `MenuList` and are built in code; only `SceneFlow` loads scenes or draws the curtain. Every place is sunny for now (`Resources/LHAN/Daylight.asset`).
- LHAN menu bar + tool windows = `Assets/LHAN/Scripts/UI/Menu` (docs §6.8). Read game keys and mouse through `UiInputGate`, never `Keyboard.current` directly;
  new keys need a `KeyGuide` entry. Separate macOS windows = plugin `Assets/LHAN/Native~/MacWindows` (rebuild → restart Unity).
- Mac camera hand pose = native Apple Vision bridge `scripts/vision_hand/run.sh` (swiftc, same HSB1 UDP 5065 packet
  as `scripts/hand_bridge`), started by `HandBridgeLauncher`.
- Mac camera face / head / eyes = same Vision bridge, second packet HSF1 on UDP 5066 (`VNDetectFaceLandmarksRequest`:
  head yaw/pitch/roll, eye openness from eye contours, pupil position as rough gaze, mouth open). `UdpFaceTracker` reads it;
  `CrankFaceController` maps it to eye-tracking style look control (eyes + head -> look X/Y: look left/right = turn knight + camera lead + spell aim, look up/down = camera tilt), Blink Dash, Shout. There is no true eye-gaze API on Mac;
  ARKit face/eye tracking (`lookAtPoint`) is iPhone / Vision Pro only.
- Debug / simulator windows (scene debug bar in `CrankKnightDebugViews.cs`): three separate macOS windows
  `HAND POSE`, `HEAD`, `EYES` (AppKit) drawn by the Swift bridge itself; the debug bar sends `VCW1` on UDP 5068
  (byte 4 = window 0/1/2, byte 5 = show 0/1). `LHANSimulator` + menu `Tools ▸ LHAN ▸ Hand Simulator` restart the
  bridge on a bundled clip in `scripts/vision_hand/test_videos` or a custom video (`--video --loop --show-debug`)
  and switch back to the live Mac camera; the in-game SIM panel lists clips (all English labels).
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
