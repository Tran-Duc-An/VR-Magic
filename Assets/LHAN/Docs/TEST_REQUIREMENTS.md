# RELIC RUN — Test Requirements (LHAN)

Version 0.2 (draft) · 2026-12-22 · For the agent (Sonnet) or person writing automated tests.

This document says **which tests to write and exactly what each must prove**. What the game must do is in
[REQUIREMENTS.md](REQUIREMENTS.md). Exact values are in [GAME_DESIGN_AND_ARCHITECTURE.md](GAME_DESIGN_AND_ARCHITECTURE.md) ("GDD").
If a number here disagrees with the GDD, the GDD wins: stop, and report the mismatch.

## 1. Rules for the test writer

1. **One batch at a time** (§8). A batch is one test file. Finish it, run it, report, then stop.
2. **Read the class under test first.** Use only members that exist. Never guess a signature. If a case needs a member that does not exist, skip that case and report it.
3. **Assert the requirement, not the code.** Take the expected value from this document or the GDD, never from what the code returns today.
4. **Never weaken a test to make it pass.** Do not widen a tolerance, delete an assertion or add `[Ignore]`.
5. **Do not change game code.** The only allowed exceptions are the seams in §3.2. Report bugs instead of fixing them.
6. **Red cases stay red.** Give a case marked Red `[Category("KnownGap")]` and a comment with its requirement ID. It must fail on the assertion for the reason given here, not on an exception or in setup.
7. **Do not write Blocked cases** until the named ticket (GDD §8, Phases 5 and 6) is merged. Their types do not exist, so they would break compilation.
8. **No reflection into private members, and no `Thread.Sleep`.** No network, camera or bridge process.
9. All files stay inside `Assets/LHAN/`. Never edit `Packages/manifest.json` (CON-02). Keep every `.meta` file.

**Expected column.** It comes from reading the code on 2026-12-22, not from running it.

| Value | Meaning |
|---|---|
| Green | Should pass now. If it fails, report a new bug. |
| Red | Should fail now, for the reason given. If it passes, report that the gap is closed. |
| Check | Not worked out. Write it and report the result. |
| Blocked | Needs a Phase 5 ticket first. |

## 2. Where tests go

| Level | Assembly | Folder | Use for |
|---|---|---|---|
| E (EditMode) | `LHAN.Tests.EditMode` (exists) | `Tests/EditMode/` | Pure logic, data assets, prefabs, anything driven by a clock you pass in. |
| P (PlayMode) | `LHAN.Tests.PlayMode` (create in batch 0) | `Tests/PlayMode/` | Anything needing `Awake`, `Update`, coroutines, physics or `Time.time`. |

- Unity does not call `Awake` or `Update` on components added in EditMode. If a case depends on them, it is a P case.
- Namespace `LHAN.Tests`. One `public sealed class` per file, named as in §8.
- Method names state the behaviour, as in the existing tests: `DamageConsumesArmorBeforeHealthAndRaisesDamageEvent`.
- Put the case ID in a property: `[Test, Property("Case", "T-VIT-01")]`. Use `[TestCase]` for value tables.
- Follow the style of `Tests/EditMode/CombatSystemTests.cs`: create objects in the test, destroy them in `finally` or `TearDown`.

## 3. Batch 0: shared setup

### 3.1 PlayMode assembly

`Tests/PlayMode/LHAN.Tests.PlayMode.asmdef`: references `LHAN.Runtime`, `Unity.InputSystem`, `Unity.TextMeshPro`,
`UnityEngine.UI`, `UnityEngine.TestRunner`, `UnityEditor.TestRunner`; `includePlatforms` empty (a list with only `Editor` would make it an
EditMode assembly); `overrideReferences` true with `nunit.framework.dll`; `defineConstraints` `UNITY_INCLUDE_TESTS`;
`autoReferenced` false.

### 3.2 Allowed seams in game code

| Seam | Why |
|---|---|
| `public static TrackingProfile TrackingInputHub.StartupProfileOverride` (default null). `Awake` uses it instead of `Profile` when set. | The scene that holds `TrackingInputHub` (`RelicRun` today, `Boot` after P6.5) is saved with `Profile_LiveRig`, and `Awake` starts its sources at once. Without this, every scene test would start the camera bridge. |

No other seam is approved. If a case seems to need one, skip the case and report it.

### 3.3 Helpers (`Tests/PlayMode/Support/`)

| Helper | Must do |
|---|---|
| `PrefsSandbox` | On start, record and delete every key the game uses: `LHAN.Best.v1`, `LHAN.Wins.v1`, `LHAN.Runs.v1`, `LHAN.Vol.Music`, `LHAN.Vol.Sfx`, `LHAN.DominantHand`, `LHAN.Profile`, `LHAN.MoveWithHead.v1`, `LHAN.Hero.v1`, `LHAN.Skill.v1`. On dispose, restore them exactly, including keys that were absent. Editor PlayerPrefs are the developer's real save, so **every** test that loads a game scene or touches saves must use it. |
| `GameScene` | Set `StartupProfileOverride = TrackingProfile.CreateKeyboardOnly()`, load the scene named in the constant `EntryScene`, press Enter if the state is `Title`, and wait until `RunManager.Instance.State == Hub` (at most 5 s). `EntryScene` is `RelicRun` until P6.5 is merged, then `Boot`; no other file may name a scene to load, except `SceneFlowTests`. On teardown: `Time.timeScale = 1`, clear the override, destroy the `GameRoot` object if it still exists, load an empty scene in `Single` mode. |
| `Keys` | `Press`, `Release`, `Tap`, `Hold(key, seconds)` and the mouse equivalents, using `InputSystem.QueueStateEvent` on `Keyboard.current` / `Mouse.current` (add a device if null). Release everything on teardown. If input is ignored while the Game view is unfocused, set `InputSystem.settings.editorInputBehaviorInPlayMode` and `backgroundBehavior` for the test and restore both. Do not use `InputTestFixture`: it can need a `testables` entry in the manifest. |
| `FakeSource` | An `ITrackingSource` with public frames the test sets. Stamp each frame with the `now` passed to `Poll`. See `FakeHeadSource` in `TrackingRecognitionTests`. |
| `Hands` | Builds a `HandPoseFrame` for a pose and hand side. Reuse the landmark sets in `TrackingRecognitionTests`; do not invent new ones. Also needed by EditMode, so keep a copy in `Tests/EditMode/Support/`. |
| `Wait` | `Until(condition, timeoutSeconds)` that fails with a message naming what it waited for. |

### 3.4 Time

- E cases pass their own `now`, stepping 1/30 s for tracking. No waiting.
- P cases on `Time.time` may set `Time.captureDeltaTime = 1f / 60f` for even frames; reset it to 0 on teardown.
- Do **not** set it where the code uses `Time.unscaledTime` or `TrackingInputHub.Now` (real time): UI holds, menus, keyboard input, run duration. Wait in real time there.
- Tolerance is ±2 frames (0.034 s) for game-time durations and ±0.10 s for real-time ones, unless a case says otherwise.
- `Time.timeScale` stays 1 unless the case is about pausing.

### 3.5 Randomness

- Always use fixed seeds. Default run seed: **12345**.
- Damage tests must allow for crits: weapon attacks crit 5 % of the time for ×2. Check the hit's `DamageInfo.Crit` flag and compare with the matching value.

## 4. Test cases that can be written now

### 4.1 Vitals, damage and status — `VitalsTests` (P)

| Case | Requirement | Do | Must be true | Expected |
|---|---|---|---|---|
| T-VIT-01 | FR-CMB-01 | Player `Health` 6 HP, 4 armor; take 1, 4 and 6 damage in separate tests | 1 → 6 HP / 3 armor; 4 → 6 HP / 0 armor; 6 → 4 HP / 0 armor | Green |
| T-VIT-02 | FR-CMB-01 | Hit once, wait | No armor back at 2.4 s; +1 pip by 2.5 s, next 0.8 s later; never above max | Green |
| T-VIT-03 | FR-CMB-01 | Hit at 0 s, 0.5 s and 0.9 s | The 0.5 s hit is ignored, the 0.9 s hit lands | Green |
| T-VIT-04 | FR-CMB-02 | 100 energy, `FloorPlay`, 4.0 s, no recent damage | 112 energy, ±1 | Green |
| T-VIT-05 | FR-CMB-02 | Same in `RoomCombat`, `BossIntro` and `BossFight` | Still 100 | Green |
| T-VIT-06 | FR-CMB-03 | Spend dodge charges three times in one frame | true, true, false | Green |
| T-VIT-07 | FR-CMB-03 | Spend both charges, wait | First charge is back at 2.0 s, the second at 4.0 s: they recharge one at a time (GDD §2.7) | Red: both return at 2.0 s |
| T-VIT-08 | FR-CMB-03 | `TryDodge(Left)` on open floor | Moves 3.5 m ±0.1 to the left in 0.25 s | Check |
| T-VIT-09 | FR-CMB-03 | Dodge, take damage at 0.10 s and (separate test) at 0.35 s | Hit at 0.10 s ignored; hit at 0.35 s lands | Red: no dodge immunity |
| T-VIT-10 | FR-CMB-09 | Apply Burn to a 20 HP target | 4 damage over 2.0 s, 1 every 0.5 s; re-applying refreshes and does not stack | Check |
| T-VIT-11 | FR-CMB-09 | Apply Chill once | Speed multiplier 0.6 for 1.5 s, then 1.0 | Check |
| T-VIT-12 | FR-CMB-09 | Apply Chill twice within 1.5 s | Frozen 1.2 s; another Chill in the next 3 s has no effect | Check |
| T-VIT-13 | FR-CMB-09 | Apply Shock, call `ConsumeShockBonus` twice | 3, then 0. Separate test: 0 after 3.0 s without a hit | Green |

### 4.2 Weapons, spells, aim and skill — `CombatActionTests` (P)

| Case | Requirement | Do | Must be true | Expected |
|---|---|---|---|---|
| T-ACT-01 | FR-CMB-05 | Hold fire for 3.0 s with each weapon at a target in range with 10,000 HP | First attack at once; attack count = 1 + floor(3.0 × rate), ±1; energy spent = shots × cost | Check |
| T-ACT-02 | FR-CMB-05 | One hit from each weapon | Damage equals the GDD §2.10 value (double if crit) | Check |
| T-ACT-03 | FR-CMB-05 | Ranged weapon with cost 2, energy 1 | No shot, energy still 1 | Green |
| T-ACT-04 | FR-CMB-05 | Point with a melee weapon active; Fist with a ranged one | Spark: 2 dmg, 0 energy, 2.0/s. Shove: 1 dmg, every 0.6 s | Check |
| T-ACT-05 | FR-CMB-07 | Charge Ember Burst 0.50 s, release | No cast, energy unchanged, can charge again at once | Green |
| T-ACT-06 | FR-CMB-07 | Charge 0.60, 1.05 and 1.50 s in separate tests at a target | Damage 14, 17–18, 21 (±1); energy −30 each | Check |
| T-ACT-07 | FR-CMB-07 | Cast, then try to charge again | Refused until 1.5 s after the release | Green |
| T-ACT-08 | FR-CMB-07 | Charge and never release | Casts by itself at 4.0 s | Green |
| T-ACT-09 | FR-CMB-05 | Cast Pedal Prayer three times on one floor, then change floor | Two heals, third refused with no energy spent; works again on the next floor | Check |
| T-ACT-10 | FR-CMB-06 | Targets at 20° and 40° off centre, range 10 m | Candidate is the 20° one; with only the 40° one, none | Green |
| T-ACT-11 | FR-CMB-06 | Keep one target in the cone, resolving every frame | Not locked at 0.4 s; locked by 0.5 s | Green |
| T-ACT-12 | FR-CMB-06 | Locked target moves to 45° | Still locked at 0.9 s, released by 1.0 s. Separate tests: released at once when dead or beyond 1.2 × range | Green |
| T-ACT-13 | FR-CMB-06 | Wall between player and target | Not a candidate | Check |
| T-ACT-14 | FR-CMB-08 | Activate Rally Crank | Rate ×1.6 and move ×1.2 for 5.0 s, then both back to 1.0; not ready until 15 s after the effect ends | Green |
| T-ACT-15 | FR-CMB-08 | Spend both dodges, activate Rally Crank | Two charges available at once | Red: nothing listens to the refill event |

### 4.3 Boons — `BoonEffectTests` (P)

Load the real boon assets with `DataCatalog.FindAll<BoonDef>()`. Start each from a fresh player with 6 HP, 4 armor, 180 energy.

| Case | Requirement | Do | Must be true | Expected |
|---|---|---|---|---|
| T-BOON-01 | FR-ECO-04 | Take Thick Bones at 3 HP | Max 7, HP 4 | Green |
| T-BOON-02 | FR-ECO-04 | Iron Rig; Big Juice Tank at 100 energy | Max armor 5; max energy 220 and energy 220 | Red: energy is not refilled (asset `value2` is 0) |
| T-BOON-03 | FR-ECO-04 | Quick Calves twice | Move multiplier 1.21 | Green |
| T-BOON-04 | FR-ECO-04 | Sharp Stuff; Steady Aim | Melee bonus 2; ranged bonus 1 and projectile speed ×1.2 | Green |
| T-BOON-05 | FR-ECO-04 | Coin Magnet | Magnet ×2.5; each gold drop worth 1 more | Check |
| T-BOON-06 | FR-ECO-04 | Second Wind | Three dodges can be spent in a row | Red: always two charges |
| T-BOON-07 | FR-ECO-04 | Spark Plug | Cost 2 → 1, cost 0 → 0 | Green |
| T-BOON-08 | FR-ECO-04 | Spark Plug, then cast Ember Burst | Still costs 30: the boon covers ranged weapons only | Red: spells are reduced too |
| T-BOON-09 | FR-ECO-04 | Crit Happens with the Rusty Sword | Crit chance 0.20 | Green |
| T-BOON-10 | FR-ECO-04 | Hot Hands: hit with melee, ranged and spell | Target has Burn each time | Check |
| T-BOON-11 | FR-ECO-04 | Cold Feet: dodge beside an enemy within 2.0 m | Enemy has Chill | Red: no effect |
| T-BOON-12 | FR-ECO-04 | Quick Charge | Casts from 0.35 s; full power at 1.00 s | Green |
| T-BOON-13 | FR-ECO-04 | Snack Vampire at 3 HP, 25 kills | 3 HP after 24, 4 HP after 25 | Check |
| T-BOON-14 | FR-ECO-04 | Fast Patch, take a hit | Armor back after 1.5 s, then every 0.5 s | Green |
| T-BOON-15 | FR-ECO-04 | Rally Plus | Skill ready 10 s after the effect ends, ±0.1 | Red: asset value 5 is used as a multiplier, so 75 s |
| T-BOON-16 | FR-ECO-04 | Echo Spell with Ember Burst at minimum charge | Two hits 0.3 s apart, 14 and 8 (±1); energy −30 once | Check |
| T-BOON-17 | FR-ECO-04 | Angel Pedal: lethal hit, another at 1.5 s, another at 2.1 s | 2 HP and alive; the 1.5 s hit is ignored; the 2.1 s hit lands. Works once per run | Red: immunity is overwritten to 0.8 s in `Health.ApplyDamage` |
| T-BOON-18 | FR-ECO-04 | Two Hands Two Swords, melee attack | Also fires one Spark for 2 dmg | Check |
| T-BOON-19 | FR-ECO-04 | Gold Rush | Room bonus 5 → 15; prices 15 → 12, 45 → 34 (rounded up) | Red: asset value 0.25 is used as a multiplier, so 45 → 12 |
| T-BOON-20 | FR-RUN-06 | Apply all 20 boons, then `ResetForNewRun` | Every value above is back to its starting value, gold 0 | Check |

### 4.4 Gestures and head — `GestureTimingTests` (E)

Drive `GestureRecognizer.Tick` and `HeadGestureDetector.Tick` with synthetic frames. Times are counted from when the pose becomes stable.

| Case | Requirement | Do | Must be true | Expected |
|---|---|---|---|---|
| T-GES-01 | FR-INP-09 | Show each pose for 2 frames, then none | No action fires | Green |
| T-GES-02 | FR-INP-08 | Hold each pose: Victory 0.30 s, Horns 0.40 s, ThumbsUp 0.50 s, Pinch 0.80 s | Its action fires once, within one frame of the threshold, and not again while held | Green |
| T-GES-03 | FR-INP-08 | Release Pinch at 0.05, 0.40 and 0.75 s | Only 0.40 s gives `InteractTap` | Check |
| T-GES-04 | FR-INP-08 | Fist, then Point, with no gap | `MeleeHoldStart`, `MeleeHoldEnd`, `RangedHoldStart`, in order | Green |
| T-GES-05 | FR-INP-08 | Open palm released at 0.40 s and 0.80 s | `ChargeCancel`; `ChargeRelease` | Green |
| T-GES-06 | NFR-REL-02 | Lose the hand 0.20 s during a Fist hold | No `MeleeHoldEnd` | Green |
| T-GES-07 | NFR-REL-02 | Lose the hand 0.60 s during a charge, then return with an open palm | No cancel, no release; the lost time after 0.25 s is not counted | Check |
| T-GES-08 | NFR-REL-02 | Lose the hand 1.1 s during a charge | One `ChargeCancel`, no `ChargeRelease` | Green |
| T-GES-09 | FR-INP-10 | Right dominant and lost, left visible | Left active after 0.3 s; right active again 0.5 s after it returns | Green |
| T-GES-10 | FR-RUN-07 | Both palms open 1.0 s | One `Pause`, no `ChargeRelease` | Green |
| T-GES-11 | FR-INP-06 | Roll 0° → 20° in 0.20 s, left and right; then 0° → 20° over 0.50 s | One dodge to the tilt side; none for the slow tilt | Green |
| T-GES-12 | FR-INP-06 | Both eyes closed 0.20, 0.50 and 1.20 s | Only 0.50 s gives a back dodge | Green |
| T-GES-13 | FR-INP-06 | Cadence 60 → 95 RPM within 0.40 s from a crank source (P) | `CrankDashRequested` fires once | Red: Space key only |
| T-GES-14 | NFR-REL-04 | Face valid, then missing 2.9 s and 3.1 s | `AutoPauseNoFace` only after 3.0 s, once | Green |
| T-GES-15 | FR-INP-11 | Calibrate at yaw 10°, then hold yaw 10° | Turn rate 0 | Green |

### 4.5 Input fallback — `InputFallbackTests` (P)

| Case | Requirement | Do | Must be true | Expected |
|---|---|---|---|---|
| T-INP-01 | FR-INP-12 | Each key in GDD §2.6 alone, in `FloorPlay` | The mapped action or motion happens, and only that one | Check |
| T-INP-02 | FR-INP-12 | A higher-priority fake source gives a valid head and crank; press W and D | Keyboard still moves and turns the knight | Check |
| T-INP-03 | FR-INP-02 | Crank at 100 RPM for 0.5 s, then 0.7 s; then 94 RPM | Sprint only after 0.6 s; ends below 95 | Check |
| T-INP-04 | NFR-REL-03 | Fake crank at 60 RPM stops sending | RPM still 60 at 0.9 s; about 30 at 1.5 s; 0 by 2.1 s | Check |
| T-INP-05 | FR-INP-05 | Gaze full right, targets 20° left and 20° right | Aims at the right one | Red: gaze never reaches `AimResolver` |
| T-INP-06 | NFR-REL-04 | Face valid in play, then lost 3.1 s | State is `Paused` | Red: no listener |
| T-INP-07 | NFR-REL-05 | A source fails twice, 2.0 s apart | One restart, then keyboard input works, and a toast each time | Red: no toast |
| T-INP-08 | NFR-MNT-04 | Call `SetProfile` during play | New source is used next frame, same scene, no errors | Check |
| T-INP-09 | NFR-REL-01 | Keyboard-only profile, no calibration saved, start a run | Reaches `FloorPlay`; never pauses itself in 10 s | Check |

### 4.6 Dungeon, waves and enemies — `WaveAndEnemyTests` (P)

Use a room built by `DungeonBuilder` from a real recipe, as in `RunFlowTests`.

| Case | Requirement | Do | Must be true | Expected |
|---|---|---|---|---|
| T-WAV-01 | FR-DUN-05 | In the scene, teleport the player 3 m inside a combat room | Doors lock, state `RoomCombat`, first enemy within 3 s | Green |
| T-WAV-02 | FR-DUN-05 | Kill every enemy in every wave | Doors open, `Cleared` true, state `FloorPlay`, gold +5; champion room +10 and a gold chest | Check |
| T-WAV-03 | FR-DUN-06 | Leave exactly 1 enemy of wave 1 alive | Wave 2 starts within 1 s | Red: waits for 0 alive |
| T-WAV-04 | FR-DUN-06 | Leave 3 alive | Wave 2 starts 20 s (±1) after wave 1 finished spawning | Red: no timer |
| T-WAV-05 | NFR-PER-06 | Recipe copy with a budget of 40, kill nothing | Never more than 12 alive | Green |
| T-WAV-06 | FR-CMB-10 | Spawn 200 waves, fixed seeds | At most 1 Bone Brute and 2 Barrel Buddies per wave | Red: `maxPerWave` is never read |
| T-WAV-07 | FR-CMB-10 | Each of the 7 enemies in reach of the player | Time from telegraph start to first damage is at least its GDD §2.14 telegraph | Check |
| T-WAV-08 | FR-CMB-11 | Champion and normal Rattle Guard on floor 2 | HP 63 and 25; scale ×1.15 | Green |
| T-WAV-09 | FR-DUN-07 | Enemy and player with a cover block between them | Enemy gets within its attack range in 10 s | Check |
| T-WAV-10 | FR-DUN-04 | (E) Recipe copy that cannot be satisfied | `UsedFallback` true, all rooms connected, spawn and exit set | Check |

### 4.7 Boss — `BossTests` (P)

| Case | Requirement | Do | Must be true | Expected |
|---|---|---|---|---|
| T-BOSS-01 | FR-RUN-04 | Floor 3, teleport 3.5 m inside the boss room | `BossIntro` for 2.5 s, then `BossFight` with one live boss | Green |
| T-BOSS-02 | FR-CMB-12 | For each boss, damage to 61 %, 60 %, 26 %, 25 % | Phase 1, 2, 2, 3; no damage taken for 1.5 s after each change | Check |
| T-BOSS-03 | FR-CMB-12 | Boss for seeds 1–200 | Both appear, each 70–130 times; same seed, same boss | Check |
| T-BOSS-04 | FR-RUN-04 | Reduce the boss to 0 HP | State `Victory`, `Stats.victory` true | Check |

### 4.8 Loot and shop — `ShopAndLootTests` (P)

| Case | Requirement | Do | Must be true | Expected |
|---|---|---|---|---|
| T-ECO-01 | FR-ECO-02 | Buy a 25 g weapon with 24, then 25 gold | Refused, gold 24; bought, gold 0, weapon held | Green |
| T-ECO-02 | FR-ECO-02 | Buy the same slot twice | Second refused, gold unchanged | Green |
| T-ECO-03 | FR-ECO-02 | At a pedestal in the scene: tap F, then hold F 0.8 s | Tap buys nothing; hold buys | Red: tap buys at once |
| T-ECO-04 | FR-ECO-01 | (E) 10,000 rolls of each chest table and weapon rarity per floor | Within ±2 points of GDD §2.17 | Check |
| T-ECO-05 | FR-CMB-04 | Pick up a third weapon; add a fourth potion | Active weapon replaced; count stays 3 | Check |
| T-ECO-06 | FR-CMB-05 | Use each potion | +2 HP; +80 energy; armor full +1 for 10 s. Never above max except the bonus armor pip | Check |

### 4.9 Run flow, saves and screens — `RunLoopTests` (P)

| Case | Requirement | Do | Must be true | Expected |
|---|---|---|---|---|
| T-RUN-01 | FR-RUN-02, FR-RUN-03 | Seed 12345; use portals to floor 3 | Floors 1, 2, 3 in order; exactly 3 boon choices | Check |
| T-RUN-02 | FR-RUN-06 | Die on floor 2 with a boon, a new weapon and gold; restart | Alive at full starting health, starting loadout, 0 gold, no boons, new seed, state `BoonChoice` | Green |
| T-RUN-03 | FR-RUN-07 | Pause and resume from `FloorPlay`, `RoomCombat`, `BossIntro`, `BossFight` | Same state returns; `timeScale` 0 while paused, 1 after | Green |
| T-RUN-04 | FR-RUN-05 | Finish a run with known kills, rooms and gold | End screen shows those numbers, the seed, and a time above 0:00 | Check |
| T-RUN-05 | FR-RUN-08 | Pause ▸ Restart Run, confirm once with Enter | A question appears with Cancel selected; the run continues | Check |
| T-RUN-06 | FR-SAV-02 | Win in 300 s, then 400 s, then 200 s; then die at 100 s | Best 300, 300, 200, 200; wins 3 | Check |
| T-RUN-07 | FR-SAV-01 | Finish a run, change volume, reload the game with `GameScene` | Run count +1 and volume kept | Red: `SaveData.Save` has no caller |
| T-RUN-08 | FR-SAV-01 | (E) `SaveData.Load` with no keys | Music 0.5, SFX 0.8, dominant hand 0 (right), as in GDD §5.10–5.11 | Red: loads 1, 1 and 2 |
| T-RUN-09 | FR-UI-02 | Take Thick Bones, Iron Rig and Big Juice Tank | HUD shows max 7 hearts, 5 armor, 220 energy | Check |
| T-RUN-10 | FR-UI-06 | Clear a room; lose the hand; shoot with no energy; buy with no gold; skill becomes ready | The matching GDD §1.2 toast each time | Red: messages not connected |
| T-RUN-11 | FR-UI-03 | Enter the first two rooms of a floor | Only visited rooms and their direct neighbours are shown | Check |
| T-RUN-12 | FR-UI-04, FR-UI-05 | On Boon, Pause and Run End: arrows + Enter; hold F 0.8 s; mouse click | Each selects and confirms; hold progress goes 0 → 1; release at 0.5 s does nothing | Check |
| T-RUN-13 | FR-AUD-02 | **Deferred** until the owner starts the sound stage. Attack, pick up gold, confirm a menu | A sound effect source plays each time | Deferred |
| T-RUN-14 | FR-AUD-03 | Visit Hub, boon, floor, combat, boss and end states with sound disabled | No `AudioSource` of any kind ever plays; no missing-music warning | EditMode part: `SoundOffTests` |

### 4.10 Project rules — `ProjectRuleTests` (E)

| Case | Requirement | Do | Must be true | Expected |
|---|---|---|---|---|
| T-PRJ-01 | NFR-MNT-01 | Scan `Scripts/**/*.cs` for `UnityEngine.Random` use, qualified or not, except `Scripts/Audio/` | None. Do not match `System.Random` | Red: `WeaponRunner`, `HexleyBrain`, `Npc` |
| T-PRJ-02 | NFR-MNT-02 | Read the `LHAN.Runtime` asmdef | References only `Unity.*` assemblies; no script mentions `CyclingToWalking` | Green |
| T-PRJ-03 | NFR-USA-06 | Every string in `Strings` that has a limit in GDD §1.2 | Within its limit, with no Vietnamese letters. Format strings are checked with their longest real value | Check |
| T-PRJ-04 | FR-CMB-05 | All weapon, spell and potion assets | 12, 6 and 3, with every number matching GDD §2.10, §2.11 and §2.13 | Check |
| T-PRJ-05 | FR-CMB-10 | All enemy and boss assets | 7 and 2, matching GDD §2.14 and §2.15 | Check |
| T-PRJ-06 | NFR-SEC-04 | `BridgeProtocol` parsers: empty, truncated at every length, wrong magic, oversized, 1,000 random buffers (seeded) | Returns failure; never throws | Check |
| T-PRJ-07 | NFR-SEC-04 | `CrankHttpSource.TryParseJson`: empty, null, broken JSON, text or huge numbers | Returns false or a finite value; never throws | Check |
| T-PRJ-08 | NFR-PER-05 | (P) `TrackingInputHub.Tick` 300 times after 60 warm-up ticks, keyboard source | 0 bytes of GC allocation | Check |

### 4.11 Full keyboard run — `KeyboardRunTests` (P)

| Case | Requirement | Do | Must be true | Expected |
|---|---|---|---|---|
| T-E2E-01 | FR-INP-14 | From the Hub, using **only** simulated keys: walk into the start portal, hold F, pick a boon with arrows + Enter, then walk 3 m on floor 1 | `FloorPlay` on floor 1, player has moved | Check |
| T-E2E-02 | FR-INP-14, NFR-REL-08 | Seed 12345. Keys for movement and menus; the test may teleport between rooms and kill enemies with player-sourced `ApplyDamage` | Hub → three floors → `Victory` → Hub, within 120 s real time, no console errors | Check |
| T-E2E-03 | FR-INP-14 | As above, but let the player die on floor 1 | `Death` → Hub, then a second run starts at full health | Check |

## 5. Blocked cases (write after Phases 5 and 6)

| Case | Requirement | Must be true | Needs |
|---|---|---|---|
| T-HERO-01 | FR-CMB-13 | 5 hero assets match every column of GDD §2.20; each has one melee weapon, one ranged weapon, 2 skills | P5.1 |
| T-HERO-02 | FR-CMB-14 | 10 skill assets match GDD §2.12; each belongs to exactly one hero | P5.1 |
| T-HERO-03 | FR-CMB-13 | `ApplyHero` gives each hero its own HP, armor, energy, weapons and spell; 20 swaps leave exactly one model | P5.2 |
| T-SKL-01 … T-SKL-10 | FR-CMB-14 | One test per skill, in GDD §2.12 order: exact effect, duration, end of effect and cooldown. Boss exception included for Smoke Break | P5.3 |
| T-FLOW-01 | FR-RUN-09 | Launch shows `Title`; Enter leads to `Hub`; no later path returns to `Title` | P5.4 |
| T-FLOW-02 | FR-RUN-11 | Portal → `AbilitySelect` with that hero's 2 skills; picking one → `BoonChoice` with it active; Change Hero and Esc → `Hub` | P5.4 |
| T-FLOW-03 | FR-RUN-12 | After victory and after death, the default button returns to `Hub` with the same hero | P5.5 |
| T-FLOW-04 | FR-RUN-06 | Run it back keeps hero and ability and resets to that hero's start values | P5.4 |
| T-FLOW-05 | FR-SAV-01 | Last hero and ability survive reloading the game with `GameScene`; an unknown or mismatched ID falls back as in GDD §5.11 | P5.4 |
| T-FLOW-06 | FR-RUN-10 | Hub shows the 4 unplayed heroes; hold F swaps, tap F only talks; no hero appears twice after 20 swaps | P5.6 |
| T-FLOW-07 | FR-UI-09 | Hero card and ability cards show the values from the assets | P5.5 |
| T-FLOW-08 | NFR-USA-05 | Title, hero card, ability select and an 11-heart row: no overlap, no cut-off text at the four resolutions | P5.5 |
| T-E2E-04 | FR-INP-14 | T-E2E-02 for each hero, keys only in every menu: Title → Hub → Ability → run → Run End → Hub | P5.7 |
| T-SCN-01 | NFR-MNT-07 | Play one full loop. `Boot` stays loaded throughout, with exactly one content scene whenever `SceneFlow.IsLoading` is false: `Title`, `Hub`, `Dungeon`, `Hub` | P6.3 |
| T-SCN-02 | NFR-MNT-07, FR-RUN-06 | Run it back and the portal to floor 2 load no scene; a second `SceneFlow.Load` during a load returns `false` and changes nothing | P6.3 |
| T-SCN-03 | NFR-MNT-09 | After 10 Hub ↔ Dungeon round trips: same root object count in `Boot` and `Hub` as after the first, one player, one `AudioListener`, one `EventSystem`; one gold change updates one HUD, with no errors | P6.5 |
| T-SCN-04 | NFR-MNT-08 | Load `Title`, `Hub` and `Dungeon` directly, one per test: `Boot` is added, the scene is kept, and the state becomes `Title`, `Hub` or `BoonChoice` | P6.4 |
| T-SCN-05 | FR-RUN-10, FR-RUN-11 | Pick a hero and ability other than the defaults: the player in `Dungeon` has that hero's stats, loadout and skill | P6.3 |

## 6. Not for this stage

All sound (music and sound effects) is disabled until the owner specifically starts the sound stage (GDD §5.10). Keep the existing `MusicDirectorTests`: they check the
event table and need no music files. Write **no new tests** for tracks, fades, stings or the music credit. FR-AUD-01, NFR-REL-07 and
CON-04 are deferred. The only sound tests now are `SoundOffTests` and T-RUN-14, which prove sound stays off.

## 7. Coverage of every requirement

### 7.1 Already tested

Do not rewrite these. Extend the file if a case is missing.

| Requirement | Test class |
|---|---|
| FR-INP-01, FR-INP-03 | `PlayerLocomotionTests` |
| FR-INP-07 | `TrackingRecognitionTests` |
| FR-DUN-01, FR-DUN-02, FR-DUN-03 | `DungeonGraphTests` |
| FR-DUN-08 | `RoomTemplateTests` |
| FR-ECO-03 | `RunFlowTests` |
| FR-UI-01 | `UiLayoutTests` |
| FR-DEV-03, NFR-MNT-05 | `GoldenRecordingTests` |
| FR-DEV-04, NFR-MNT-03, NFR-MNT-06 | `DataAssetFactoryTests`, `RoomTemplateTests` |
| NFR-PER-02 | `DungeonBuilderTests` |

### 7.2 Checked by a person

Do not fake these with an automated test.

| Requirement | Check |
|---|---|
| FR-RUN-01 | Hub: calibrate, talk, read best time and wins, start a run. The automated parts are T-FLOW-01, 02 and 06. |
| FR-INP-04, FR-INP-13 | With the camera: head pitch tilts the view only; the knight's arms follow yours. |
| FR-UI-07, FR-UI-08 | Change every pause setting and see it take effect; F1 lists every key in GDD §2.6. |
| FR-SAV-03, FR-DEV-01, FR-DEV-02 | Inspect saved keys after a tracking failure; open each editor window. |
| NFR-PER-01, NFR-PER-03, NFR-PER-04, NFR-PER-07, NFR-PER-08 | Profile on the target Mac. Not in the test run: results depend on the machine. |
| NFR-REL-06 | Stop Play mode, then confirm no `lhan-vision` process remains after 10 s. |
| NFR-USA-01, NFR-USA-02, NFR-USA-03, NFR-USA-04, NFR-USA-07, NFR-USA-08, NFR-USA-09 | Play a full run with the rig, and one with keyboard and mouse. |
| NFR-SEC-01, NFR-SEC-02, NFR-SEC-03 | Read the bridge code; list open ports with the bridge running: loopback only. |
| CON-01, CON-02, CON-03, CON-05 | Inspect at release. |

## 8. Batches

Do them in this order. One agent per batch; never two agents on the same file.

| Batch | File | Cases |
|---|---|---|
| 0 | Assembly, seam, helpers, plus one smoke test that loads the game and reaches the Hub | §3 |
| 1 | `Tests/EditMode/ProjectRuleTests.cs` (T-PRJ-08 goes in `Tests/PlayMode/TrackingAllocationTests.cs`) | §4.10 |
| 2 | `Tests/EditMode/GestureTimingTests.cs` (T-GES-13 goes in batch 6) | §4.4 |
| 3 | `Tests/PlayMode/VitalsTests.cs` | §4.1 |
| 4 | `Tests/PlayMode/CombatActionTests.cs` | §4.2 |
| 5 | `Tests/PlayMode/BoonEffectTests.cs` | §4.3 |
| 6 | `Tests/PlayMode/InputFallbackTests.cs` | §4.5, T-GES-13 |
| 7 | `Tests/PlayMode/WaveAndEnemyTests.cs` (T-WAV-10 goes in `Tests/EditMode/DungeonGraphTests.cs`) | §4.6 |
| 8 | `Tests/PlayMode/BossTests.cs` | §4.7 |
| 9 | `Tests/PlayMode/ShopAndLootTests.cs` (T-ECO-04 goes in `Tests/EditMode/CombatSystemTests.cs`) | §4.8 |
| 10 | `Tests/PlayMode/RunLoopTests.cs` (T-RUN-08 goes in `Tests/EditMode/CoreGoldenTests.cs`) | §4.9 |
| 11 | `Tests/PlayMode/KeyboardRunTests.cs` | §4.11 |
| 12+ | After Phase 5: T-HERO, T-SKL, T-FLOW and T-E2E-04 | §5 |
| 13+ | After Phase 6: `Tests/PlayMode/SceneFlowTests.cs` (T-SCN) | §5 |

**A batch is done when:**
- The project compiles, with no new console warnings from `LHAN.*`.
- Every case in the batch has a test, or a reported reason why not.
- The batch gives the same result three runs in a row, and existing tests give the same results as before.
- Each new Green test was seen to fail once when its expected value was changed on purpose, then changed back.
- Developer PlayerPrefs are unchanged, and no `lhan-vision` process was started.

**Report format:** a table of case ID, result (pass / fail / skipped) and, where it differs from the Expected column, one
sentence on why. List suspected game bugs separately. Do not fix them.

**Prompt to start a batch:**

> Read `Assets/LHAN/Docs/TEST_REQUIREMENTS.md` §1–§3, then do batch N from §8 and nothing else. Read each class under test
> before using it. Run the tests, meet the "done when" list, and reply in the report format.

## Added on 2026-12-24 (GDD v1.3)

| Class (EditMode) | Covers |
|---|---|
| `SoundOffTests` | No source starts while sound is off; the same calls do start one when it is on |
| `MeleeRulesTests` | Every attack type × every answer, block side and cost, wind-up floors, weapon pace, dash protection, fist height, animator states |
| `EnemyMindTests` | Reaction time, sight, hearing, memory, no stall, circling, turns, learning, blocking, punishing, feints, fear, archers, determinism |
| `BodyDefenseTests` | Head drop, rise, slow lean, nod, raised hands |

`LHAN.EditorTools.FightBot` plays real rooms in play mode ("still", "block", "melee", "skilled") and logs the result; use it after any balance change.
Case IDs above that name dodge immunity, old telegraph times or old enemy names follow GDD v1.3 instead.
