# Overnight report, 24 December 2026

**Goal: met in the keyboard-and-mouse checks**, with three limits: the skins are first passes, `unity-testing-expert` is not installed, and no person has yet judged the feel or tried the body gestures on camera.

Branch `overnight-2026-12-24`, local commits only, nothing pushed. Your uncommitted work is the first commit, `0bb017a`.

## Try it first
Open `Assets/LHAN/Scenes/Boot.unity`, press Play. Enter, walk to the purple portal, hold F, choose a skin and weapons, Enter, pick an ability, pick a boon.

| Key | Does |
|---|---|
| Left mouse / wheel up / wheel down | Slash / thrust / overhead |
| C or middle mouse | Block |
| X or left Ctrl | Duck (wide swings) |
| Space | Jump (low sweeps) |
| Q, E, S, Z | Dash left, right, back, forward |

**Changed keys:** Space was dash and is now jump (dash forward is Z). C was recalibrate and is now block (recalibrate is K).

## What was done

| Task | Result | How it was checked |
|---|---|---|
| 1. Unity skills | 21 skills from `tjboudreaux/cc-plugin-unity-gamedev` read, then copied to `.claude/skills` for this project only. `unity-testing-expert` **not installed** (see below) | Files match the repository; no hooks or scripts in it |
| 2. Sound off | One switch, `AudioManager.SoundEnabled = false`; code kept; three docs say sound waits until you start it | Tests; no source played during the full run |
| 3. UI | Your dark-fantasy kit on every screen; round crest with worn green, yellow and blue bars; Soul Knight layout. No Sprout Lands outside `Legacy` | Layout tests at 4 resolutions; every screen looked at |
| 4. Humans | 5 heroes, 7 enemies, 2 bosses and the shopkeeper are normal-proportion humans on one Humanoid rig, with 21 new weapons and shields | Each one viewed in idle, run, wind-up, strike and death |
| 5. Combat | Overhead, slash, thrust and low sweep, each with its own right answers; stamina; three swings per weapon; keyboard and body input | A test for every attack against every answer, and observed fights |
| 6. Enemy AI | Sight, hearing, memory, circling, learning your habits, punishing misses, feints, blocking, fear; at most 2 attack at once | 18 seeded tests, and observed fights |
| 7. Vietnamese skins | Ly, Tran, Le Trung Hung, Trinh, Nguyen, Bau, all labelled **first pass** in the game | Compared beside the references; all animate |
| 8. Selection | "Arm Yourself" screen: 11 skins, 8 melee, 7 ranged weapons; saved between sessions | Tests, and played by keyboard |
| 9. Final check | A scripted keyboard-and-mouse run of all 5 heroes, title to run end: 237 checks passed, 0 failed. Four heroes won; the Rogue run ended in death on purpose, to test that path. The script speeds up room clearing, so this proves the game loop, not the difficulty | 135 of 135 EditMode tests passed. The console showed no game errors, only Unity's account warning and messages from the MCP bridge and renderer |

### Observed fights
A bot played the first combat room and the boss with a 0.3 s human reaction time:

| Way of playing | First room (10-11 health and armour) | Sir Rattlebones |
|---|---|---|
| Stand still | Dies in 36 s | not tried |
| Only block | Dies in 73 s, guard broken 7 times | not tried |
| Only attack | Wins, loses 4 | Dies, with him at 7 of 300 health |
| Give the right answers | Wins, loses 0 | Wins, loses 0, in 53 s |

Hexley, the other boss, beat the attack bot with 33 of 240 health left. The bot cannot dodge projectiles, and this was before his floor circles
became visible, so his difficulty still needs a real try.

These are single runs of a bot, so they show the shape of the balance, not how it feels in your hands. The body gestures (head drop, head rise,
raised hands) were tested with simulated tracking only, never with a camera and a person.

## What needs you
1. **Play it and judge the feel.** Speeds are my own numbers aimed at Chivalry 2, not measured from it.
2. **`unity-testing-expert`:** mcpmarket.com shows a browser check that I did not bypass. Download it yourself if you still want it.
3. **References for two skins.** The Bau soldier is a complete guess, because I found no source for their dress, and the Nguyen soldier is mostly a
   guess. Your Facebook, Instagram and TikTok links need a sign-in, so I did not use them. Put pictures in `ArtSource/References/`. Every source and
   guess is listed in [VIETNAM_SOURCES.md](ArtSource/Characters/VIETNAM_SOURCES.md).
4. **Faces and cloth** are generic and built by script. Finishing them needs hand work, as your character pipeline skill says.
5. **Old files you may want to delete** (now unused, I left them): 5 KayKit prefabs in `Assets/LHAN/Prefabs/NPC` (Barbarian, Mage, Ranger, Rogue,
   Rogue_Hooded), the KayKit controllers in `Assets/LHAN/Animation`, KayKit characters and Sprout files in `Imported/`.
6. **Delete the scheduled task `vr-magic-overnight-backup-2`.** I tried, but the app needs a person's approval for that. It should pause itself at its
   next run, because the progress file says `STATUS: FINISHED`.

## Decisions I made
- **Barbarian pack:** not bought, as planned. **PSX sampler:** downloaded but not used; its 256-pixel PS1 look clashes with the other characters. It stays
  git-ignored because its licence forbids redistribution.
- **The free outfit pack holds only 2 of the 12 outfits** (Peasant and Ranger), so the armour, robes and hats are my own, built in Blender.
- **Universal Animation Library 2** was already in your `itch-assets`, so I used it. It has no clear thrust or sweep, so I made 32 combat clips.
- **A dash no longer makes you immune to blades**, only to arrows and blasts. Otherwise position would not matter.
- **Enemies renamed** to fit humans (Levy, Shieldman, Cutthroat, Crossbowman, Hexer, Powder Carrier, Executioner); their ids are unchanged. Waves are
  smaller because fights are longer.
- **All weapons are open from the start**, since you asked for free selection. Chests therefore matter less than before.
- The two-handed `Greataxe` lost the word "Spinny"; its slash still hits all around.

## Good to know
- `TempPlayDriver.cs`, from your earlier session, was starting itself on every Play because of a leftover flag file. It now runs only when
  `Logs/playtest/drive.flag` exists. Before I found this, it overwrote a few of its own old screenshots in that session's temp folder.
- Unity's MCP bridge is in HTTP mode, which Claude's own Unity tools could not see, so I used the same local server directly.
- About 60 MB of new models, clips and textures are stored as normal git objects, like your earlier art. Consider Git LFS before pushing.
- Rebuild everything: **LHAN > Build > Rebuild Data + Scenes**. The Blender sources are in `ArtSource/Characters`.
- Your in-editor save (wins, runs, best time, hero, skill) was changed by the test runs. I put back the values from before the run.
