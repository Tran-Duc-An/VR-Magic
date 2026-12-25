# Overnight plan: 24 December 2026, 02:05 (Asia/Saigon)

Written 23 December 2026. Source: `note.txt` (there was no TODO.md). Later edits by An to note.txt or TODO.md win over this plan.
Project root: `/Users/lehoangan/Documents/GitHub/VR-Magic`. Game: RELIC RUN, under `Assets/LHAN` (not `Legacy/`).

## Goal
RELIC RUN plays as a slow, readable, strategic melee game: normally proportioned human characters, a dark-fantasy UI
(Chivalry 2 look, Soul Knight layout), no sound, enemies that think and can be read, blocked and dodged, and a choice of
skins (including Vietnamese soldiers) and weapons. The full keyboard-and-mouse run still works from title to run end.

## Questions for An (defaults apply until answered)
| # | Question | Default | Answer |
|---|---|---|---|
| Q1 | Buy the Barbarian pack (from $4.99)? | Skip it unless its zip is in ~/Downloads. Never buy. | Default |
| Q2 | May the run download the free packs and install the Unity skills? | No: use only what is in ~/Downloads; list the rest in the report. | YES (An, 23 Dec): download the free Quaternius outfits, Quaternius base characters + Universal Animation Library (free versions), and the PSX sampler, from their official pages; install the two Unity skills named in note.txt after reading their contents. Free only: pay 0, no sign-in, no account. |
| Q3 | Are first-pass Vietnamese outfits acceptable? | Yes: Blender-built first pass, labelled as such, no paid generation. | Default |
| Q4 | What does "semi sentient" mean? | See "Enemy AI default" below. | Default |
| Q5 | Which body gestures are duck, jump and block? | Quick head down = duck, quick head up = jump, both hands raised = block. | Default |

## Tasks, in order
- [ ] 0. Safety and baseline. Branch `overnight-2026-12-24`; first commit is a separate snapshot of An's uncommitted work.
      Open Unity 6000.3.16f1 on this project; record baseline EditMode results and console errors.
      Check: snapshot commit holds every file from the earlier `git status`; baseline numbers in the progress file.
- [ ] 1. Unity skills (Q2). Read the contents, including any hooks, before installing `tjboudreaux/cc-plugin-unity-gamedev` and
      "unity-testing-expert" (mcpmarket returned HTTP 429 on 23 Dec). Check: skill files present and listed.
- [ ] 2. Sound off. Disable music AND sound effects behind one switch, keep the code. REQUIREMENTS.md (FR-AUD-02/03 and scope), the GDD
      audio section and TEST_REQUIREMENTS.md say sound is deferred until An specifically starts it.
      Check: test that no AudioSource plays in a run; docs agree.
- [ ] 3. UI. Replace Sprout Lands with "Classic Dark Fantasy RPG UI Kit" (in ~/Downloads, CC0; use its nine_slice_margins.json) on
      every screen. Vitals follow An's screenshot: round heraldic crest at left, worn-edged stacked bars (green above, yellow below).
      Soul Knight layout: vitals top left, minimap top right, weapon/skill cluster bottom right. Through UiPrefabBuilder/UiTheme.
      Check: UiLayoutTests at all 4 resolutions; a screenshot of every screen looked at; no Sprout reference outside Legacy.
- [ ] 4. Human characters. Replace the 5 heroes, 7 enemies, 2 bosses and NPCs with normal-proportion humans.
      Quaternius (CC0) is the main style; PSX sampler for variety only if it looks consistent in screenshots; Barbarian per Q1.
      Humanoid rig, animations retargeted, weapons in hand, colliders and camera refitted to the new height.
      Raw PSX files must not be pushed as a reusable pack (licence): keep them git-ignored and note it.
      Check: no KayKit body used by game prefabs; head-to-height about 1:7 to 1:8; screenshots of each in idle, run, attack, death.
- [ ] 5. Combat. Attack types: thrust, horizontal swing, vertical/overhead swing. Correct answers: sidestep a vertical swing;
      duck or dash back from a horizontal swing; sidestep a thrust; jump a low sweep; block with a cost. Enemy wind-ups about
      0.6-0.9 s, heavy 1.0-1.3 s, with visible arm and leg poses. Player attack and move timing near Chivalry 2, weapon dependent.
      All on keyboard/mouse and body input (Q5). Update the GDD first, then REQUIREMENTS.md.
      Check: tests for each attack type x each answer, wind-up minimums and block cost; played in the real scene.
- [ ] 6. Enemy AI (Q4). Check: seeded tests for each behaviour, plus an observed fight; at most 2 attack at once.
- [ ] 7. Vietnamese soldier skins, using the `game-character-pipeline` skill: Ly, Tran, Le Trung Hung, Trinh, Nguyen (Dang Trong), Chua Bau.
      Finish one era through to Unity first, then the others. Search for Chua Bau references. Blender:
      /Volumes/Baracuda/apps/Blender.app (external drive). References in ArtSource/References/ if An put them there;
      never sign in to Facebook/Instagram. Record source and guesses for each outfit.
      Check: each compared with its reference by render; animates without obvious clipping; label "first pass" where true.
- [ ] 8. Skin and weapon selection at hero select: any skin, one melee and one ranged weapon; saved between sessions.
      Check: tests for save/load and for the chosen loadout appearing in the run; played by keyboard.
- [ ] 9. Final check: all EditMode tests, clean console, full keyboard-and-mouse run title -> floor 3 boss -> run end -> hero select.

### Enemy AI default
Sees and hears (vision cone, noise), remembers the last seen position, searches. Circles and keeps weapon range; at most 2 attack
at once while others flank. Reads the player: punishes missed swings, answers repeated moves within the same run, sometimes
feints, blocks. Common soldiers may back off when hurt or when their group dies; elites do not. Fair: no input reading, human
reaction delay (about 0.25-0.4 s), always a visible wind-up.

## Rules for every run
1. Read this file, note.txt, TODO.md and OVERNIGHT_PROGRESS.md, then `git status`. If neither note.txt nor TODO.md exists: write that
   in OVERNIGHT_REPORT.md, set STATUS: FINISHED, stop. Resume half-done steps; never redo finished work.
2. One writer only. Progress file line 1 is `STATUS: RUNNING` or `STATUS: FINISHED`, line 2 is `HEARTBEAT: <date time>`.
   Update the heartbeat at every meaningful step, at least every 15 minutes. Below: done, current, exact next step, failed approaches.
3. Work continuously, one task after another, without pausing to summarise or ask. Commit locally after each finished task;
   tick TODO.md if listed there. A failed check is fixed and rechecked; after 3 different approaches record it, move on, return at the end.
   Stop only when the goal is met and checked, or everything left is blocked or needs An. No work outside the goal.
4. Save quota: no large re-reads, no parallel agents unless a task needs them. `.claude/agents` is empty, so look at screenshots directly.
5. Decide alone: naming, layout, formatting, implementation, tests, builds, normal dependencies, blocking bugs, local commits.
6. Leave for An: push, deploy, publish, messages, spending, deleting files the run did not create, passwords and keys, sign-ins, CAPTCHAs.
   Do not delete An's KayKit or Sprout files; stop using them and list them in the report.
7. Follow CLAUDE.md: check the console after C# changes, keep .meta files and GUIDs, English only in LHAN.
8. Finish: write OVERNIGHT_REPORT.md (goal met or not, done and how checked, failed/blocked and why, decisions, what needs An),
   commit, set STATUS: FINISHED, and as the very last action delete the scheduled task `vr-magic-overnight-backup-2`.
   The app may refuse deletion while nobody is watching. Then a backup run pauses itself instead (update_scheduled_task, enabled: false);
   the main run just notes it in the report. STATUS: FINISHED makes later checks stop at once either way.

## Permissions needed
Shell (git, Unity, Blender, unzip, python), file edits in this project, reading ~/Downloads, all unityMCP tools including play mode
and execute_code, starting Unity, web reading, and the scheduled-task list/runs/delete tools. Downloads and skill install: approved, see Q2.
Put each downloaded archive in its own new folder outside Assets, check free disk space first (21 GB free on 23 Dec), import only what is used.

## Another run on the same night
A separate "Paddle boat" run is set for the same time and shares the Mac and the quota. If more than one Unity Editor is open, target
the VR-Magic instance on every unityMCP call (set_active_instance / unity_instance). Never touch the other project or its Editor.
