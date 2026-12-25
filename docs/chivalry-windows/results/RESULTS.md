# Results from the installed game

**read** = stands in the file. **inferred** = my conclusion. **not found** = with the place I looked.
Paths are under `TBL/Content/`. Distances in cm, times in seconds. An empty or absent setting has a default inside the game's program, which files do not show.

## The most useful new numbers

| What | Value | Status |
| --- | --- | --- |
| **Bot turn speed** | **130 degrees per second**, set when a bot takes control of a character | read |
| Turn rate setting of the character itself | 420 degrees per second (`RotationRate.Yaw`). It is unlikely to limit a human player, who turns with the mouse (inferred) | read |
| Speed sideways / backward | 0.775 / 0.575 of forward speed | read |
| Curve for slash, overhead and stab, light and heavy | `MeleeControlCurve`, scaled by `ScalingControlCurve` over degrees turned | read (default), inferred (that nothing else overrides it) |
| Turn limit covers | Holding, windup, release and also hit success and feint | read |
| Step forward | 450 cm/s for 0.15 s, about 60 cm, only when already moving | read; the 60 cm is inferred |

## Game and tool

| | |
| --- | --- |
| Date | 2026-12-24 |
| Store and build | Steam, `buildid` 21012305, `LastUpdated` 1798129066 (2026-12-24), from `appmanifest_1824220.acf` |
| Mods in the Paks folder | None. One archive: `pakchunk0-WindowsNoEditor.pak`, 26,866,942,690 bytes |
| Protection | Opened with the all-zero key. 1 archive mounted, 0 waiting for a key, 178,327 files visible |
| Tool version used and changes made | Default build, .NET SDK 10.0.405 (portable, inside this folder), CUE4Parse 1.2.2.202612. It compiled without code fixes. Changes are under Notes |
| Greatsword slash check, should be 0.325 / 0.55 / 1.1 | 0.325 / 0.55 / 1.1, correct (`Gameplay/AbilitiesOverride`, row `Weapon_Greatsword.Slash`) |

## Known numbers

| Table | Same | Changed | Missing |
| --- | --- | --- | --- |
| Attacks | 1741 | 1 | 0 |
| Movement | 60 | 0 | 0 |
| Bots | 78 | 0 | 0 |

Changed values: `Default.Jab`, `Release`: was -1 (inherit), now **0.25**. (`Gameplay/AbilitiesOverride`)

The game's attack table has 1037 rows and 29 columns. Only the 134 rows in `known_attacks.csv` were compared.

## Bots

| Question | Answer | Source |
| --- | --- | --- |
| Reaction time, frame delay, turn limits as known? | **Same**, read. For all six rows: `ReactionTimeEvents` 0, `TurnLimit` 0, `BlockReactionTurnLimit` 0, `DragTurnLimit` 0, both `FrameDelay...` 10. `AccuracyHandleIncomingAttack`: `Normal` 0.2, `NormalSmart` 1.0. What 0 means (no limit, or not used) is decided in the program | `AI/Utility/AIPersonalities` |
| Personality used by ordinary bots | **`Normal`, inferred.** The standard game mode uses `Chiv2AIController_Utility`. That controller reads `AIPersonalities` and names no fixed row. Only `Normal` has a `Weight` above 0. The tutorial and arena bots do name a fixed row (`Tutorial`, `TutorialFight`, `WaveArena`). The random choice itself is in the program | `GameModes/Modes/StagedGameMode` `AIControllerClass`; `AI/Utility/Chiv2AIController_Utility` `PersonalityTable`; `AI/Utility/Tutorial/*` and `GameModes/Tutorial/Chiv2AIController_Utility_WaveArena` `PersonalityRowOverride` |
| Distances as known? | **All same**, read. `FacehugRange` 120, `DefaultDistanceToKeep` 250, `EngagementMin` 250, `AttackOkayMax` 250, `OutsideAttackRange` 380, `DisengagementMax` 1400, sprint attack 200 to 600. Also: `CloseAttackRange` 20, `MediumAttackRange` 50, `FarAttackRange` 120, `CombatMovementMaxDistance` 400, `EngageSprintStartOkayMin` 800, `EngageSprintStopMax` 200 | `AI/Utility/Chiv2AIController_Utility` |
| Block hold time, proactive | **0.5** (`BC_Block`). Read. Two considerations raise or lower the chance: distance (`RangeMax` 375) and time since the last such block (`RangeMax` 6.0) | `AI/Utility/Behaviors/Combat/BC_Block`, `Hold Time` |
| Block hold time, as a reaction | **1.0** (`BC_BlockIncomingAttack`). Against a shove: 1.0 with chance 0.25 (`BC_BlockIncomingShove`). Action default is 2.0. Read | `Behaviors/Combat/Event/...`, `Hold Time` |
| Delay before blocking | Random, evenly spread: **0 to 0.05** for an incoming attack, 0 to 0.1 otherwise. The hold time starts after the delay. Read, from settings and the script in `AC_Block` | `Actions/Combat/AC_Block` and `BC_BlockIncomingAttack`, `BlockDelay` |
| Waiting | `BC_Wait` 0.75 to 1.5, `AC_EngagedWait` default 0.5 to 1.25. Same as known, read | `WaitTime` |
| Delay before a riposte | 0.2 to 0.35, read | `Actions/Combat/AC_Riposte`, `RiposteDelay` |
| Turn speed | **130 degrees per second** (yaw), read. When the controller takes over a character, its script sets `RotationRate` to Yaw 130, `bUseControllerDesiredRotation` true, `bOrientRotationToMovement` false, and asks the character to stop copying the controller's direction directly. The character's own value is 420. Not known: whether the program changes this again later, or combines it with the swing limits below | `AI/Utility/Chiv2AIController_Utility`, script of `ReceivePossess`; `Characters/BaseCharacter`, `CharMoveComp.RotationRate` |

What `Normal` bots can do (read, `AI/Utility/BehaviorSets/Abilities`):

- In combat (`BS_Combat_Melee_Dumb`): slash, overhead or stab, block, wait, shove. No feints. `NormalSmart` uses `BS_Combat_Melee_Normal`, which adds feints.
- Incoming attack (`BS_Event_AttackIncoming_Dumb`): block or dodge back.
- After a successful parry (`BS_Event_ParrySuccess_Dumb`): riposte or shove.

`AccuracyHandleIncomingAttack` 0.2 probably means that a normal bot reacts to about 1 in 5 incoming attacks (inferred from the name). So the block delay is short, but the reaction is rare.

## Turning during a swing

| Question | Answer | Source |
| --- | --- | --- |
| Curves as known? | **Same**, read. `MeleeControlCurve`: 0 → 0.9, 0.363 → 0.9875, 0.535 → 1.0, 0.7 → 0.9875, 1.0 → 0.9. `ScalingControlCurve`: 0 → 1.0, 100 → 1.15, 190 → 1.275 | `Abilities/Melee/MeleeControlCurve`, `ScalingControlCurve` |
| Curve for one-handed slash, overhead, stab, and heavy versions | **`MeleeControlCurve` for all of them.** The base class of all weapons sets it as default (read). The asset table has no row for `Default.Slash`, `Default.Overhead`, their heavy versions, `Default.StabHeavy` or `Weapon_Sword`. `Default.Stab` has a row but no curve. So the default applies (inferred). No other weapon file sets a turn curve | `Inventory/Weapons/BaseInventoryItem` `TurnLimitCurve`; `Gameplay/DataTables/AbilitiesOverrideAsset` |
| Curve for turning against the swing | **`MeleeControlCurve`** as well, read. Strength 50 for `Default.Slash`, `SlashHeavy`, `Overhead`, `OverheadHeavy`. Stabs have -1 in the table and -1 in the base weapon, so probably no reverse limit (inferred) | `BaseInventoryItem` `ReverseTurnLimitCurve`, `ReverseTurnLimitStrength`; `AbilitiesOverride` |
| Curve for up and down | No `VerticalTurnLimitCurve` is set in any table row or in `BaseInventoryItem`. Strength is 50 for the default slash, overhead and stab rows | same files |
| Where the scaling by degrees turned is used | `BaseInventoryItem`, setting **`TurnLimitScaleByDegreesTurned`** = `ScalingControlCurve`. So it is on for every weapon. Read | `Inventory/Weapons/BaseInventoryItem` |
| Which phases it covers | `bUseAttackCurve` is true in **`Holding`, `Windup`, `Release`, `HitSuccess`, `Feint`** (also `Draw`, `Fire`, `ChargeStab`). Read. `Recovery` and `Idle` set no turn limit. After a miss, block or hit, other states use a fixed strength: `Thwack` 30, `Blocked` 30, `Interrupt` 30, `ParrySuccess` 30, `WorldHit` 30, `ParryBreak` 45 | `Gameplay/CombatStates/*`, `TurnLimit`. All states: `turn_settings_by_state.csv` |
| What time 0 to 1 spans | **Not found.** Each state carries its own switch, which would fit 0 to 1 per state, but nothing in the files says so. Only `Draw` has a time setting (`OverrideTime` 1.0) | combat states, `BaseInventoryItem`, `MeleeAttack` |
| Any limit in degrees per second | For attacks: **not found**. Searched all 52,523 asset and map headers for `TurnLimit`, `TurnRate`, `RotationRate`. For characters, only `RotationRate` 420 and the bots' 130 are per second. The other hits are siege engines, horses, a chicken, gates, cutscenes, particles and thrown weapons. After a hit, `HitSuccess` has `TurnLock.HorizontalLimit` 75, which looks like a total angle, but it does not set `bUseTurnLock`, so it may be off | `BaseCharacter`, `CombatStates/HitSuccess` |
| Parry | `ParryControlCurve`: 0 → 0.5, 0.65 → 1.0, 1.0 → 1.0. Strength 0.85. Read. Bows and crossbows have a similar small value, 0.7. So these may be a fraction and not a percent (inferred) | `AbilitiesOverrideAsset` `Default.Parry`; `AbilitiesOverride` |

Other curves in the asset table (read):

- `Default.Special` uses `SpecialAttackControlCurve`: 0 → 0.85, 0.4 → 1.0, 0.7 → 1.25, 0.9 → 0.
- `Default.SprintAttack` uses `SprintAttackControlCurve`: 0 → 1.0, 0.4 → 1.1, 0.7 → 1.2, 0.9 → 0.
- `Default.SprintShove` uses `TackleAttackControlCurve1`: 0 → 0.9, 0.5 → 1.0, 0.7 → 1.1, 0.9 → 0.

Turning while sprinting (read, `BaseCharacter` `SprintTurnParams`): `SprintTurnLimitCurve` is 35 at every speed, `MaxAngle` 67.5, `DecelerationTurnLimit` 0.8. The unit of 35 is not stated. `Holding`, `Windup` and `Release` set `bDisableSprintTurn` true, so this seems to be off during an attack (inferred).

**Your formula** (percent removed = strength × curve × scaling): the parts fit, because one weapon file holds strength, curve and scaling together. The calculation itself is in the game's program, so it stays **not proven**.
If it is right, note two things: a base weapon has strength 50 as fallback, and heavy overhead and heavy stab are 42.5, not 45.

## Missing numbers

| Wanted | Value | Source |
| --- | --- | --- |
| What `Holding` 0.35 means | It is the length of a **state before the windup** (inferred). Its script decides at the end of the `Holding` state: if the button is still held, and has been held for at least `MinimumHoldTime` 0.1, the heavy attack starts, otherwise the light one (read). So the button must be held through the whole state, 0.35 s (inferred). The heavy choice comes before the windup, and both rows have `Holding` 0.35, so it does **not explain a difference** between light and heavy, unless the program skips the state on a quick tap (not visible in the files) | `Gameplay/CombatStates/Holding`, scripts `EventEndAnimation` and `ShouldDoHeavyAttack`; `AbilitiesOverride` `Holding` |
| Heavy overhead 0.35 longer on video | The table explains it without `Holding`. Heavy minus light for `Weapon_Greatsword.Overhead`: windup +0.25, release 0, recovery +0.1, together **+0.35**. Other weapons differ by +0.15 to +0.5, most by +0.35 to +0.475. That this is the cause is inferred | `AbilitiesOverride` |
| Sideways / backward speed | Sideways **0.775**, backward **0.575**. Diagonal forward X 0.725 Y 0.81, diagonal back X 0.825 Y 0.75, diagonal sprint 0.707 / 0.707. Archer backward 0.58. Botman backward 0.5, sideways 0.65. `ForwardSpeedModifier` is not set for normal classes. Read. That these are factors of forward speed is inferred | `Characters/BaseCharacter` `CharMoveComp`; `Characters/Classes/Archer`, `Botman` |
| Step forward: slash, overhead, stab | The same for all three: speed **450 for 0.15 s**, shaped by a curve 0.6 → 1.0 → 0.6. Moving left or right adds 175 sideways. It starts with the **release**, and only if the character is moving, walking on ground, not crouched and not looking down. It does not go below sprint speed. Read. Distance about **60 cm** (450 × 0.15 × curve average 0.88, inferred). Katars slash: 0.25 s, about 100 cm. Special attack: strength × 1.3 | `Abilities/Melee/MeleeAttack`, `MS_Lunge`, `MS_LeftLunge`, `MS_RightLunge`, `Curve_MeleeLunge`, `SpecialAttack` |
| Push back when hit | Speed **500 for 0.2 s**, × 1.25 in a normal melee hit, curve 1.0 → 0.85 at half → 0.2 at 0.6. Read. Distance about **77 cm** (inferred). Small 250 for 0.25 s, medium 350 for 0.25 s, large 450 for 0.35 s (shove). Some weapons use another size, listed below | `MS_Knockback*`, `Curve_Knockback`, `MeleeAttack` `StrengthScaling` |
| Push back when blocked | Attacker: 700 backward for 0.05 s, about 22 cm. Defender after a parry: 375 backward for 0.2 s, about 46 cm. Speeds read, distances inferred | `MS_Blocked`, `MS_ParrySuccess` |
| Pause on hit: person, shield, wall | **Not found.** No `HitStop`, `HitPause`, `HitLag`, `HitFreeze` or `FreezeFrame` in any of the 52,523 headers. `CustomTimeDilation` is only on burning props and in some maps and cutscenes, not on characters, weapons or combat states. `WorldHitStartPercentage` and `WorldHitStopPercentage` are -1 or 0 in every row. A pause would be in the program | name search; `AbilitiesOverride` |
| What happens on a hit instead | The **attacker's movement** is cut: scale 0.1 in the `HitSuccess` state (full effect until 40 % of the state, gone at 50 %), and a push back of 700 × 0.25 for 0.05 s when the enemy survives (about 5 cm, inferred). There is also a `CharacterControl` entry `MovementSpeed` 0 for 0.35 s on damage, but the files do not say whether 0 means "stop" or "no change". Hitting a wall: state `WorldHit`, 0.5 s, movement scale 0.5. Read. What the scale does exactly is inferred from the name | `CombatStates/HitSuccess`, `WorldHit`, `HitFeedbackMovementCurve`; `MeleeAttack` `CharacterControl` |
| Camera kick: degrees, duration | A file exists: `CS_DamageCaused`, **0.4 s**, peak up/down **2.0°**, then -0.4°, sideways +0.6° to -0.9°, all × `AnimScale` 1.25 (so about 2.5° and 1.1°). Blend in and out 0.05 s. A second version: one kick of 1.2° at 0.05 s, × 1.25. Read. **But no other game file refers to either one,** so they may be unused, or started by the program. Do not treat this as proof that the game kicks the camera | `Animation/CameraAnimations/Combat/CS_DamageCaused`, `CS_DamageCaused1` |
| Mesh lock and turn on the spot | See below | |

Weapons with their own push back (read, `Inventory/Weapons/MeleeWeapons/*`): small for `Weapon_Katars` and `Weapon_Claw_Katars`, medium for `Weapon_Spear` and `Weapon_OneHandedSpear`, large for `Weapon_Glaive` and `Weapon_HighlandSword`. A row in `AbilitiesOverrideAsset` can set it per attack: large for `Default.Shove`, small for `Default.Downedpunch`, medium for `Weapon_Katars.Stab` and `StabHeavy`.

### Body and feet when turning

- **Normal slash, overhead and stab have no mesh lock setting** (`StandardAttack`, `HeavyAttack` and `Stabs` set no `TurnLockParams`). Read.
- Jab, headbutt and `InitiativeAttack` lock the mesh: `TurnLockParams` `HorizontalLimit` 90, `bLockMesh` true. Read, `Abilities/GeneralAssets/AttackTypes`.
- Dash: `HorizontalLimit` 100, `LockMeshParams.TurnLimit` 70. Read, `CombatStates/MovementStates/Dash`.
- When a mesh lock ends, it blends out in **0.5 s**, ease in and out. Read, `BaseCharacter` `LockMeshBlendOutParams`.
- Turn on the spot blend: poses at 0, ±60 and ±180 degrees, 0.2 s smoothing on its second axis, `Weight`. Read, `Animation/BlendSpaces/BS_CH_Male_Shared_Turn` and `1hSword/BS_CH_Male_1hSword_Turn`.
- Aim offset: poses at yaw 0, ±60 and ±135, pitch -75, 0 and +60. Read, `BS_CH_Male_Shared_AimOffset_Combat`.
- **Not found:** the angle at which the feet start to turn, and the share per spine bone. The character uses the animation class `BPA_BaseChar`, which is built into the program (`DynamicClass`) and has no file in the archive.

## Notes

- Files that failed to export: none. `_index.csv` lists the first pass, every pattern had a match.
- New file: `turn_settings_by_state.csv`, the turn settings of every combat state on foot that sets any.
- Tool changes: `._*` files from macOS are left out of the build, and the build command must name `tool\ChivExtract.csproj`. New modes `names` (search setting names in all files), `text` (read `.ini` files) and `export ... script`.
- The `script` option shows the small blueprint scripts stored in the game's data files. It was used for five files: the bot controller, `AC_Block`, `Holding`, `Windup` and `BPF_CombatStates`. The game's program was not opened or decompiled.
- Surprising: bots turn at 130 degrees per second, and the character's own value of 420 does not apply to them.
- All distances marked inferred assume speed = strength × curve, with nothing slowing it down.
- Video recorded? Yes, but it is not clip A or B. Path on the Windows PC: `C:\Users\LHA\Videos\2026-12-24 23-38-57.mkv` (not copied here).
  - What it is: the user's own run through the tutorial, 20 min 58 s, 1920x1080, **30 fps** (60 was asked for), motion blur quality `Off` in the menu, almost all third person from behind.
  - Checked by sampling about 260 still frames, not by watching every frame. In those, the player's own feet are cut off by the bottom of the picture. Opponents' feet are sometimes visible, but they are walking, fighting or far away. No sampled frame shows clip A (standing and turning in steps) or clip B (slash from the side).
  - So the foot turn angle is still **not found**. No number in this file comes from this video.
  - Settings changed during the recording: `First Person Field of View (FOV)` 110 to 120 between 5:15 and 5:18. The menu says it "only applies to first person perspective", so the third person picture should not change (inferred). `Frame Rate Cap` went from uncapped to 75 at about 8:02 to 8:05.
- Second video, suggested by the user: https://www.youtube.com/watch?v=bfMFa1NHK3I (15 min 10 s, 1080p, 60 fps, normal match played with the Highlands Sword). Looked at 134 still frames in the browser, most closely 10:38 to 10:50. Nothing was downloaded.
  - Not usable for clip A or B either. In normal play the player's feet are cut off. The first 3 seconds show the player almost whole, but walking forward with the legs partly hidden by grass. Other fighters' feet are visible at times, but they are moving in combat.
  - The foot turn angle stays **not found**. The user cannot record the two clips, so task 7 is closed without them.
