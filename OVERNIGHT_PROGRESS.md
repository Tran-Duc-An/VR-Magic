STATUS: RUNNING
HEARTBEAT: 2026-12-24 03:04:04

## Done
- [x] 0. Baseline. Snapshot commit 0bb017a holds all 58 changed files. EditMode baseline 82/82 pass (9.9 s). Console: 1 error,
      MCP websocket "connection.state_change" (not game code). Unity MCP is in HTTP mode at 127.0.0.1:8080 (the session's stdio client cannot see it),
      so the run talks to that local server directly.
- [x] 1. Unity skills: 21 SKILL.md files of tjboudreaux/cc-plugin-unity-gamedev (3c7670a, MIT, no hooks or scripts) read and copied to .claude/skills
      (git-ignored). unity-testing-expert BLOCKED: mcpmarket.com shows a browser verification check (HTTP 429), not bypassed.
- [x] Downloads (Q2): Quaternius outfits + base characters, PSX sampler, all free, in itch-assets/ (git-ignored). Both Universal Animation
      Libraries were already there. The free outfits pack only holds Peasant and Ranger, male and female.
- [x] 2. Sound off: AudioManager.SoundEnabled=false, docs updated, SoundOffTests. EditMode 85/85.
- [x] 3. UI: Classic Dark Fantasy kit + own crest/worn bars, Soul Knight layout, every screen screenshotted (title, hub, ability, boon,
      pause, HUD, boss, end). UiLayoutTests at 4 resolutions; EditMode 86/86. No Sprout reference outside Legacy (docs history aside).
- [x] 4. Human characters: every hero, enemy, boss and the shopkeeper is a normal-proportion human (humanoid rig, own + Quaternius clips);
      contact sheets of idle, run, wind-up, strike, sweep, death looked at; played in the real scene, console clean.

## Current
- [ ] 5 + 6 code is in (MeleeRules, PlayerDefense, WeaponRunner phases, EnemyMind, PlayerHabits, AttackDirector, EnemyBrain, bosses).
      Next: stamina bar, lighting, tests for every attack x answer and every AI behaviour, GDD + REQUIREMENTS, strings, balance by observed fights.

## Failed approaches
(none)
