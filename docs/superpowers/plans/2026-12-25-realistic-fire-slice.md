# Realistic Fire Slice Implementation Plan

> **For agentic workers:** execute task by task using the agents in `.claude/agents/`, as CLAUDE.md
> ("Orchestration") prescribes. Steps use checkbox (`- [ ]`) syntax.

**Goal:** A gothic ruins scene in which every Fire spell looks, lands and sounds realistic, for the user to review.

**Architecture:** The new look is switched on by data. A second `VfxLibrary` asset with `realistic = true` is
assigned to the `SpellCaster` of the new scene only, so the arena, the test scene and the LHAN game keep their
look. Models and flipbooks come from Blender. Sounds override the procedural clips per `SfxKind`.

**Tech Stack:** Unity 6000.3.16f1, URP 17.3, Blender 5.3.1, Sketchfab, Poly Haven.

**Spec:** `docs/superpowers/specs/2026-12-25-realistic-spell-vfx-design.md`

## Global Constraints

- No camera shake. No paid generation. No NC, ND or unclear licences.
- `HandSpellArena.unity`, `HandSpellTest.unity` and everything under `Assets/LHAN` stay unchanged.
- Every authored asset keeps its procedural fallback.
- Element behavior stays in the hit pipeline. Forms decide only where and when.
- No audio is downloaded before the user approves the list.
- Textures are 2K at most, except the HDRI (4K at most). The disk has about 15 GB free.
- Only one agent uses the live Blender at a time. Nobody commits unless the user asks.

## Review Focus

- Library with `realistic = true` but no flipbooks, haze material or clips: falls back, no exceptions.
- Switching between a realistic and a normal scene: cached materials must not carry over the wrong look.
- Many Fire casts in a row: lights, particles and marks are recycled, not accumulated.
- A dummy that is burned, breaks and respawns: comes back clean, without scorch.
- URP asset without an opaque texture: heat haze is skipped, not drawn as a grey quad.

### Task 1: Ruins and dummy models (`model-pipeline`)

**Files:** create `Assets/HandSpells/Art/Models/{CombatDummy,KingArmor,GothicChapel,StoneArches,RockFace,DeadTree}/`,
`Assets/HandSpells/Art/Sky/`, `docs/CREDITS.md`.

**Produces:** one prefab per model, `<folder>/<Name>.prefab`, real-world meters, pivot at the base, URP Lit
materials with albedo, normal and occlusion/roughness maps, and a dusk or overcast HDRI in `Art/Sky`.

- [ ] Import each candidate from the spec into Blender and look at it. Replace a poor one with another CC0/CC-BY model.
- [ ] Decimate: chapel at most 150k triangles, arches 60k, armor 40k. Bake or keep the texture detail.
- [ ] Heights: dummy about 1.8 m, armor about 1.9 m, chapel walls 8 to 12 m.
- [ ] Export FBX and textures into the project, create materials and prefabs.
- [ ] Record title, author, source URL and licence of every asset in `docs/CREDITS.md`.
- [ ] Console has no new errors.

### Task 2: Realistic look switch and materials (`vfx-builder`)

**Files:** modify `Defs/VfxLibrary.cs`, `VFX/VfxKit.cs`, `VFX/VfxArt.cs`, `VFX/VfxComponents.cs`, `VFX/MagicCircle.cs`,
`Spells/SpellEffect.cs`, `Spells/TargetDummy.cs`; create `VFX/Shaders/HS_HeatHaze.shader`, `Data/VfxLibraryRealistic.asset`,
`Tests/RealisticLookTests.cs`.

**Produces:** `VfxLibrary.realistic` (bool), `VfxLibrary.heatHazeMaterial` (Material),
`VfxLibrary.showDamageNumbers` (bool, default true; false in the realistic asset), `VfxArt.Realistic` (static bool).

- [ ] Tests first: `Realistic_IsFalse_WhenLibraryMissing`, `SmokeMat_IsLit_WhenRealistic`,
      `SmokeMat_Rebuilds_WhenLibraryChanges`, `Haze_Skipped_WithoutOpaqueTexture`.
- [ ] Lit smoke when realistic. Flash and fire lights must visibly light nearby stone.
- [ ] Fire: small bright core, fewer and darker sparks, denser smoke, embers, heat haze, longer-lived scorch.
- [ ] No expanding additive ring in the realistic look: use a ground dust ring instead.
- [ ] Magic circles thinner and at about 40% of the current brightness.
- [ ] Dummy: no emission flash; scorch darkens with burn damage, frost tint while frozen, stone and wood fragments
      on break, clean on respawn.
- [ ] Tests pass, console clean, normal look unchanged in `HandSpellTest`.

### Task 3: Fire, smoke and explosion flipbooks (Blender, after Task 1)

**Files:** create `scripts/vfx_flipbooks/render_flipbook.py`, `Assets/HandSpells/Art/Flipbooks/HS_FB_{Fire,Smoke,Explosion}_Real.png`.

- [ ] Simulate with the gas solver, render 64 frames, pack into 8x8 sheets of 2048 px with straight alpha.
- [ ] Fire loops without a visible jump. No frame touches its cell border.
- [ ] Assign them in `VfxLibraryRealistic.asset`. Keep the old sheets if the new ones do not look better.

### Task 4: Ruins scene (`vfx-builder`, after Tasks 1 and 2)

**Files:** create `Assets/HandSpells/Editor/HandSpellsRuinsSetup.cs`, `Assets/HandSpells/Scenes/HandSpellRuins.unity`,
`Assets/HandSpells/Art/HS_PostFX_Ruins.asset`; make shared helpers in `HandSpellsSetup.cs` `internal`.

**Produces:** menu `Tools/Hand Spells/Build Ruins Scene`.

- [ ] Dusk light, HDRI sky, mist, puddles, chapel around the cast line, 5 targets (dummies and armor) 6 to 14 m away.
- [ ] Bloom intensity at most 0.5 with threshold at least 1.1, saturation at most -5, ACES.
- [ ] Assign `VfxLibraryRealistic` to the `SpellCaster`. Reverb zone sized for the ruins.
- [ ] Cast each Fire spell and check release, travel, impact and aftermath in screenshots.

### Task 5: Recorded sound (after the user approves the list)

**Files:** modify `Defs/VfxLibrary.cs`, `VFX/ProceduralAudio.cs`; create `Assets/HandSpells/Audio/`, tests.

**Produces:** `VfxLibrary.sounds`, an array of `SfxClips { SfxKind kind; AudioClip[] clips; }`.

- [ ] Tests first: `Get_ReturnsAuthoredClip_WhenAssigned`, `Get_FallsBackToProcedural_WhenEmpty`.
- [ ] Layers for Fire: charge loop, release, travel loop, impact, tail.

### Task 6: Final check (`light-task`)

- [ ] All edit-mode tests pass, console clean, `git status` shows no change to the arena, test scene or LHAN.
