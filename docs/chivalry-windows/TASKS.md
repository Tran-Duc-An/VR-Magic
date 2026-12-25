# Tasks for the Windows agent

Read `CLAUDE.md` first. Do the tasks in order. Tasks 1 to 5 are the main job, 6 is useful, 7 is optional.

## Background

We are giving a Unity melee game the feel of Chivalry 2. Most numbers are already known, from two sources that agree with each other: a timing table supplied by the developers,
and the data tables in the modding community's public kit, [ArgonSDK](https://github.com/Chiv2-Community/ArgonSDK). The kit may be older than the current game, and some files are missing from it.

So this job has two parts:

1. **Confirm** the known numbers against the installed game.
2. **Find** the few that are missing.

Facts that save time:

- The game uses Unreal Engine 4.25. Its archives are `*.pak` files in `TBL\Content\Paks`. According to the
  [community notes](https://github.com/SageFlare/Chivalry2-Mod-Wiki/blob/main/game-research/level-script-research.md), they open with an all-zero key.
- Distances are in Unreal units. 1 unit = 1 cm, so 280 = 2.80 m. Times are in seconds.
- **In attack tables, -1 means "inherit".** Look at the weapon's parent, then at the `Default.` row. `Weapon_Sword.Slash` has turn limit -1, and `Default.Slash` has 40.
- **Blueprints store only what differs from their parent.** A setting that is absent has the parent's value, or a default inside the game's program that cannot be read from files.
- Extra mod archives in the `Paks` folder can override the game's own data.

## Task 1: Set up and check the tool

1. Find the game folder. Usual Steam path: `C:\Program Files (x86)\Steam\steamapps\common\Chivalry 2\TBL\Content\Paks`. For Epic, or another drive, search for a folder ending in
   `TBL\Content\Paks`, or ask the user.
2. Record the version. For Steam, take `buildid` and `LastUpdated` from `steamapps\appmanifest_1824220.acf`. Otherwise use the date of the newest `.pak` file.
3. List the `.pak` names and sizes. If any look like mods, tell the user before you go on.
4. Run `dotnet --list-sdks`. The tool needs .NET SDK 10 or newer. If it is missing, ask the user, then use the [Microsoft download page](https://dotnet.microsoft.com/download).
5. In PowerShell, from this folder:

```powershell
$paks = "C:\Program Files (x86)\Steam\steamapps\common\Chivalry 2\TBL\Content\Paks"   # change if needed
dotnet build tool -c Release -o tool\bin\app
$chiv = ".\tool\bin\app\ChivExtract.exe"
& $chiv list $paks "/Gameplay/AbilitiesOverride\.uasset$"
```

The first build downloads the open source parser [CUE4Parse](https://github.com/FabianFG/CUE4Parse) and its parts from nuget.org, so ask the user once before it.

**Done when** the last command prints one path.

**What was tested on the Mac:** the fallback build (`-p:Legacy=true`, .NET 8 or 9) ran tasks 1 to 3 on an uncompressed test archive laid out like the game's. A compressed archive opened,
but could not be decompressed there. The game's real archives were never tried. The default build was not compiled or run, because that Mac has no .NET 10. Its calls were only checked
against the parser's source. Small compile errors are possible. Fix them in `tool/Program.cs` and note what you changed.

If it does not work:

| Problem | Try |
| --- | --- |
| Compile error in `Program.cs` | The parser's functions may have changed. Check its current source on GitHub |
| .NET 10 cannot be installed | Add `-p:Legacy=true` to the build. It downloads two decompression DLLs from GitHub on first use, so ask the user first |
| "decompression failed" on every file | Use the fallback build. If it also fails, try a newer CUE4Parse version |
| "waiting for a key" is not 0 | Stop and report. See the rule about protection |
| No files visible | Wrong folder. It must be the one that contains the `.pak` files |
| One file fails, others work | Note it and go on |
| The tool cannot be made to work | [FModel](https://github.com/4sval/FModel) is a program with a window that uses the same parser. Set the version to UE 4.25 and save the listed files as JSON |

## Task 2: Export

```powershell
& $chiv export $paks exports tool\patterns.txt
Get-Content exports\_index.csv | Select-String "NO MATCH|FAILED"
```

`patterns.txt` lists the files we want. A pattern without a match is a finding, so note it. Search for a similar name with `list` before giving up.

**Done when** `AbilitiesOverride`, `AIPersonalities` and `CharacterStats` are exported, and `_index.csv` is copied to `results\`.

## Task 3: Confirm the known numbers

```powershell
$g = "exports\TBL\Content\Gameplay"
& $chiv table "$g\AbilitiesOverride.json" exports\attacks.csv
& $chiv table "$g\CharacterStats.json"    exports\movement.csv
& $chiv table "exports\TBL\Content\AI\Utility\AIPersonalities.json" exports\bots.csv

& $chiv diff known\known_attacks.csv  exports\attacks.csv  results\diff_attacks.csv
& $chiv diff known\known_movement.csv exports\movement.csv results\diff_movement.csv
& $chiv diff known\known_bots.csv     exports\bots.csv     results\diff_bots.csv
```

First check one row by eye. `Weapon_Greatsword.Slash` should have windup 0.325, release 0.55 and recovery 1.1. The developers published these, so if they are completely different or
all zero, the tool is reading the file wrongly. Fix that before you trust anything else.

**Done when** the three diff files exist and `RESULTS.md` says how many values are the same, changed and missing, with every changed value listed.

## Task 4: Bots

From `AIPersonalities`, the known files say this, which is surprising enough to check with care:

- `ReactionTimeEvents`, `TurnLimit`, `BlockReactionTurnLimit` and `DragTurnLimit` are 0 for all six personalities.
- `FrameDelayEnemyLocationMovement` and `FrameDelayEnemyLocationAttacks` are 10 for all.
- `AccuracyHandleIncomingAttack` is 0.2 for `Normal` and 1.0 for `NormalSmart`.

Answer:

1. Are these values the same in the installed game?
2. Which personality do ordinary bots use? `Weight` is 1 for `Normal` and 0 for the rest. Look for what reads this table.
3. From `Chiv2AIController_Utility`, confirm the distances. Known: `FacehugRange` 120, `DefaultDistanceToKeep` 250, `EngagementMin` 250, `AttackOkayMax` 250, `OutsideAttackRange` 380,
   `DisengagementMax` 1400, sprint attack between 200 and 600.
4. From `Actions/Combat` and `Behaviors/Combat`: how long does a bot hold a block, how long does it wait, and is there a delay before it blocks? Known: `AC_Block` hold time 2.0 and
   `BlockDelay` 0 to 0.1, `AC_EngagedWait` 0.5 to 1.25. Behaviors override them: `BC_BlockIncomingAttack` hold 1.0 and delay 0 to 0.05, `BC_Block` hold 0.5,
   `BC_Wait` 0.75 to 1.5.
5. Is there any turn speed for bots? Search the controller and the character for `RotationRate`, `TurnRate` and `TurnLimit`.

## Task 5: Turning during a swing

This is the most valuable open question. Known so far:

- Each attack has `TurnLimitStrength`, for example 40 for a one-handed slash and 45 for a heavy one. The developers say a higher number is a tighter limit.
- `ReverseTurnLimitStrength` is 50 for slashes and overheads.
- `MeleeControlCurve` over the attack: 0 → 0.9, 0.363 → 0.987, 0.535 → 1.0, 0.7 → 0.987, 1.0 → 0.9.
- `ScalingControlCurve` over degrees already turned: 0 → 1.0, 100 → 1.15, 190 → 1.275.

Our reading, **not proven**: percent of normal turning removed = strength × curve × scaling. A one-handed slash would then remove 36 to 40 %, and more after a large turn.

Answer:

1. Are the curves the same in the installed game?
2. Which curve does each attack use? This is in a table whose name starts with `AbilitiesOverrideAsset` (fields `TurnLimitCurve`, `VerticalTurnLimitCurve`, `ReverseTurnLimitCurve`).
   The public kit does not have it. Check the rows `Default.Slash`, `Default.Overhead`, `Default.Stab`, their heavy versions, and `Weapon_Sword`.
3. Where is `ScalingControlCurve` used?
4. Does the limit cover windup, release or both, and what does time 0 to 1 span? Look in `MeleeAttack` for turn limit settings (`TurnLimitParams`, `TurnLimitState`, `Section`, `bUseAttackCurve`).
5. Does any setting give an absolute limit in degrees per second?
6. `Default.Parry` has strength 0.85, unlike the 40 to 60 of attacks. What curve does it use?

If the calculation itself is in the game's program and not in its data, say so and stop there. Do not decompile the program.

## Task 6: What is still missing

Look for each one, using `list` with the words given and then `export` with a small pattern file of your own. Spend a reasonable effort, then write "not found".

| Wanted | Where to look |
| --- | --- |
| **Heavy attack hold.** `Holding` is 0.35 on nearly every row, light and heavy. Is it the time the button must be held for a heavy, and is it added to the heavy windup? On video a heavy overhead took 0.35 s longer than a light one in all | `MeleeAttack`, combat states for holding and windup |
| **Sideways and backward speed.** `ForwardSpeedModifier`, `StrafeSpeedModifier`, `BackSpeedModifier` | The character blueprint's movement component. `list` with `Character` |
| **Step forward during attacks.** Distance and duration | `MS_Lunge`, `MS_LeftLunge`, `MS_RightLunge`, `Curve_MeleeLunge`, and the `Lunge` columns of the asset table |
| **Push back when hit** | `MS_Knockback*`, `Curve_Knockback` |
| **Pause on hit.** On video there is none on people, and about 0.05 to 0.08 s on a statue | `list` with `HitStop`, `HitPause`, `HitFeedback`, `Slowdown`, and `WorldHit` settings |
| **Camera kick on hit.** Size in degrees and duration | `list` with `Shake` |
| **Body and feet when turning on the spot.** Mesh lock (`LockMeshParams`: `TurnLimit`, `Offset`, `BlendInTime`), any turn-in-place angle, spine or aim offset share per bone | Combat state blueprints and the character's animation blueprint. Only settings, no animation tracks |

The last row may not be readable from files. That is fine.

## Task 7: Optional video, only if the user wants to

The feet cannot be seen in normal gameplay videos, because the camera cuts them off. Ask the user whether they want to record this. The user plays, you do not control the game.

- 60 fps, 1080p, motion blur off, no slow motion, the whole body with both feet in view. Watching another character works well, for example as a spectator or against a bot.
- Clip A, 30 seconds: a character standing still who turns left and right in steps of about 90°.
- Clip B, 30 seconds: a one-handed sword slash from standing, about ten times, seen from the side.

Leave the clips where the user saves them and tell the user the path. Do not put them in `results/`.

## Finish

1. Fill in `results/RESULTS.md`. Give every number its source: file, row and field.
2. Check that `results/` holds only `.md` and `.csv` files with numbers and setting names. The Mac needs nothing from `exports/`.
3. Tell the user in a few short sentences what was confirmed, what changed, what was found and what was not, and that the `results` folder should go back to the Mac.
