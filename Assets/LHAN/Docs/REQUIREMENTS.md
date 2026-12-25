# RELIC RUN — Functional & Non-Functional Requirements (LHAN)

Version 0.5 (draft) · 2026-12-24 · Covers the game under `Assets/LHAN/`, excluding `Legacy/`.

This document says **what** RELIC RUN must do and how well. The design doc,
[GAME_DESIGN_AND_ARCHITECTURE.md](GAME_DESIGN_AND_ARCHITECTURE.md) ("GDD"), says **how**, and stays the single source of
truth for exact values. If a number here disagrees with the GDD, the GDD wins and this file is corrected.
[TEST_REQUIREMENTS.md](TEST_REQUIREMENTS.md) says **which automated tests to write**, case by case.

## 1. How to read this document

| Item | Meaning |
|---|---|
| ID | `FR-` functional, `NFR-` non-functional, `CON-` constraint. IDs are permanent: never renumber or reuse one. |
| Priority | **Must** = the game is not shippable without it. **Should** = expected, can slip one release. **Could** = polish. **Later** = deferred, do not build or test at this stage. Priorities are proposed here; the GDD does not rank its features. |
| Source | GDD section, or **Proposed** when the GDD does not state it. Proposed items need the owner's approval. |
| Verify | An existing EditMode test class in `Tests/EditMode/`, a case ID (`T-…`) from [TEST_REQUIREMENTS.md](TEST_REQUIREMENTS.md), or the check still needed: *play test*, *profile*, *inspection*. A named test may cover only part of its requirement. |

## 2. Scope and context

**Product.** A third-person dungeon roguelike for one player. The player pedals a crank to move, turns their head to steer,
and makes hand poses to attack. The player picks a hero and an
ability, then plays three random floors ending in a boss. A run lasts about eight minutes and leads back to hero select.

**Actors**

| Actor | Role |
|---|---|
| Player | Plays with crank and camera, or with keyboard and mouse only. |
| Tester | Plays the whole game on keyboard and mouse, with no camera or crank. |
| Developer | Uses the editor windows to inspect tracking, replay videos and preview floors. |
| Mac camera + `LHANVision` bridge | Supplies hand, head and eye data over local UDP. |
| CrankLink feed | Supplies cadence over local HTTP (`http://localhost:8765/latest`). |

**Out of scope:** multiplayer, VR headset play, meta-progression between runs, languages other than English, platforms
other than macOS, saving a run in progress.

**Deferred until the owner specifically starts it:** ALL sound, music and sound effects. It is switched off by one switch and the
code is kept (GDD §5.10). Do not add, tune, generate or test new sound before the owner says to start the sound stage.

## 3. Functional requirements

### 3.1 Run flow

| ID | Requirement | Priority | Source | Verify |
|---|---|---|---|---|
| FR-RUN-01 | The Hub shall be the hero select room, where the player can calibrate, pick a hero, talk to the other heroes, see best time and wins, and start a run. | Must | §1.3, §3.10 | RunFlowTests; play test |
| FR-RUN-02 | A run shall be three floors in order: Bone Lobby, The Rattling Halls, Relic Penthouse. | Must | §1.3 | Play test |
| FR-RUN-03 | The player shall choose 1 of 3 boons at run start and after floors 1 and 2 (three choices per run). | Must | §1.3, §2.16 | RunFlowTests |
| FR-RUN-04 | Defeating the floor 3 boss shall end the run in victory; reaching 0 HP at any point shall end it in defeat. | Must | §1.6 | Play test |
| FR-RUN-05 | The run end screen shall show hero, ability, time, floor, rooms, kills, gold, seed and boons, and offer Choose Hero (default) and Run it back. | Must | §6.6 | Play test |
| FR-RUN-06 | Restart shall begin a new run with a new seed at the starter boon, without visiting the Hub, with the same hero and ability, and with health, loadout, gold and boons reset to that hero's start values. | Must | §1.3, §2.7, §2.20 | Play test |
| FR-RUN-07 | The player shall be able to pause during play, and resume to exactly the state that was paused. | Must | §1.6 | Play test |
| FR-RUN-08 | Restarting or choosing a hero from the pause menu shall ask for confirmation, with Cancel as the default. | Should | §6.4 | Play test |
| FR-RUN-09 | The game shall open on a title screen that leads to the dungeon, the campaign, How to Play, Settings and Quit, and that can be reached again from every pause and end screen. | Must | §1.3, §6.6 | Test needed |
| FR-RUN-10 | The player shall be able to play as any of four heroes, all available from the first launch, by picking one in the Hub. | Must | §2.20, §3.10 | Test needed |
| FR-RUN-11 | After hero select and before the starter boon, the player shall pick one of the hero's two abilities, or go back to change hero. | Must | §1.3, §6.6 | Test needed |
| FR-RUN-13 | Before a run the player shall choose any skin, one melee and one ranged weapon and a hero skill on one screen; the choice shall be worn in the run and kept between sessions. | Must | §2.24 | LoadoutTests; TempPlayDriver |
| FR-RUN-12 | After victory or death, Choose Hero shall return to hero select with the last hero still selected. | Must | §1.3, §1.6 | Test needed |

### 3.2 Body input

| ID | Requirement | Priority | Source | Verify |
|---|---|---|---|---|
| FR-INP-01 | Crank cadence shall set forward speed: no movement below 12 RPM, 4.8 m/s at 90 RPM, capped at 6.5 m/s from 120 RPM. | Must | §2.8 | PlayerLocomotionTests |
| FR-INP-02 | Holding at least 100 RPM for 0.6 s shall start a sprint, which ends below 95 RPM. | Should | §2.8 | Test needed |
| FR-INP-03 | Head yaw shall steer the knight, including while standing still, with a 5° dead zone and a 140°/s maximum. | Must | §2.5 | PlayerLocomotionTests |
| FR-INP-04 | Head pitch shall tilt the camera only. | Should | §2.5 | Play test |
| FR-INP-05 | Eye gaze shall bias aim by up to 20° and lead the camera by up to 12°. | Should | §2.5 | Test needed |
| FR-INP-06 | A quick head tilt shall dodge sideways, a long blink shall dodge back, and a sudden cadence rise shall dash forward. Natural blinks shall not trigger a dodge. | Must | §2.5 | Test needed |
| FR-INP-07 | The game shall recognise seven hand poses: open palm, fist, point, pinch, victory, thumbs up, horns. | Must | §2.2 | TrackingRecognitionTests |
| FR-INP-08 | Poses shall map to actions: fist = melee, point = ranged, pinch tap = interact, pinch hold = confirm, victory = swap weapon, thumbs up = potion, horns = the picked hero skill. | Must | §2.3 | GoldenRecordingTests |
| FR-INP-09 | A pose shall trigger only after 3 consecutive confident frames, never on a single frame. | Must | §2.2, §6.1 | TrackingRecognitionTests |
| FR-INP-10 | Either hand shall be usable. The player shall be able to set a dominant hand; the other takes over when the dominant hand is lost for 0.3 s. | Should | §2.2 | Test needed |
| FR-INP-11 | Calibration shall capture neutral head and gaze over 2.0 s, restart if the player moves too much, and be repeatable from the pause menu. | Must | §1.6, §2.5 | Test needed |
| FR-INP-12 | Every action and every screen shall also be usable on keyboard and mouse, at any time, with no mode switch. | Must | §2.6 | Play test |
| FR-INP-13 | The knight's arms shall mirror the player's tracked arms. | Should | §5.6 | Play test |
| FR-INP-15 | A quick head drop shall duck, a quick head rise shall jump, and both hands raised to the face shall block. Slow leaning and nodding shall do nothing. | Must | §2.5, §2.22 | BodyDefenseTests |
| FR-INP-14 | The full loop (title, hero select, Get Ready, three floors, boss, victory or death, back to hero select) shall be playable and testable with keyboard and mouse only, with no camera, crank or calibration. | Must | §2.6 | Play test with camera and crank unplugged |

### 3.3 Combat

| ID | Requirement | Priority | Source | Verify |
|---|---|---|---|---|
| FR-CMB-01 | The player shall have HP and regenerating armor; damage shall reduce armor before HP. | Must | §2.7 | CombatSystemTests |
| FR-CMB-02 | *Withdrawn on 2026-12-24: the game has no magic (GDD, "No magic").* | — | — | — |
| FR-CMB-03 | The player shall have two dash charges, each recharging in 2.0 s. A dash shall protect from arrows and blasts for 0.30 s, and never from a blade. | Must | §2.7, §2.21 | MeleeRulesTests |
| FR-CMB-04 | The player shall carry two weapons and one potion type (up to 3), starting with the selected hero's loadout. | Must | §2.7, §2.20 | Play test |
| FR-CMB-05 | The game shall provide the 11 weapons and 2 potions in the GDD catalogs. | Must | §2.10, §2.13 | DataAssetFactoryTests |
| FR-CMB-06 | Attacks shall assist aim toward a visible enemy inside a 30° half-angle cone, and lock on after 0.5 s. | Must | §2.5 | Test needed |
| FR-CMB-07 | *Withdrawn on 2026-12-24: the game has no magic (GDD, "No magic").* | — | — | — |
| FR-CMB-08 | The hero skill Rally Crank shall raise attack rate and speed for 5.0 s, refill dodges, then cool down for 15 s. | Should | §2.12 | Test needed |
| FR-CMB-09 | *Withdrawn on 2026-12-24: the game has no magic (GDD, "No magic").* | — | — | — |
| FR-CMB-10 | The game shall provide six enemy types, each showing a visible wind-up before it attacks: at least 0.6 s for light and 1.0 s for heavy blows, champions included. | Must | §2.14 | MeleeRulesTests |
| FR-CMB-11 | Champion rooms shall contain stronger, visibly marked enemies. | Should | §2.14 | Play test |
| FR-CMB-12 | Floor 3 shall end with a boss with three phases changing at 60 % and 25 % HP. | Must | §2.15 | Test needed |
| FR-CMB-13 | Each hero shall have its own HP, armor and two starting weapons (one melee, one ranged), as listed in the GDD. | Must | §2.20 | Test needed |
| FR-CMB-14 | The game shall provide eight hero skills, two per hero, with the effects, durations and cooldowns in the GDD. | Must | §2.12 | Test needed |
| FR-CMB-15 | Melee attacks shall be of four types (overhead, slash, thrust, low sweep), told apart by pose, each with its own right answers: side step, duck, jump or distance. | Must | §2.21 | MeleeRulesTests |
| FR-CMB-16 | The same rules shall decide blows by the player, soldiers and bosses. | Must | §2.21 | MeleeRulesTests |
| FR-CMB-17 | Blocking shall work from the front only, cost stamina by the weight of the blow, and break when stamina runs out. | Must | §2.22 | MeleeRulesTests |
| FR-CMB-18 | Player swings shall have a wind-up, strike and recovery that depend on the weapon; a missed swing shall cost more than a hit. | Must | §2.10 | MeleeRulesTests |
| FR-CMB-19 | At most two enemies shall attack at the same time. | Must | §2.23 | EnemyMindTests |
| FR-CMB-20 | Enemies shall act only on what they could see or hear, after a reaction time of 0.25–0.40 s, and never on player input. | Must | §2.23 | EnemyMindTests |
| FR-CMB-21 | Enemies shall search the last place they saw the player, circle at weapon distance, punish misses, feint, block, and adapt to repeated answers within a run. | Should | §2.23 | EnemyMindTests |
| FR-CMB-22 | Common soldiers shall back off when badly hurt or left alone; elites shall not. | Should | §2.23 | EnemyMindTests |
| FR-CMB-23 | Fights shall reward reading and positioning: standing still or only blocking shall lose the first room, and right answers shall clear it unhurt. | Must | Owner's note, 2026-12-23 | FightBot (editor): still, block, melee, skilled |
| FR-CMB-24 | The game shall contain no magic: no staffs, wands, spells, elements, mana or energy, and no magic users among heroes, enemies and bosses. | Must | GDD intro | DataAssetFactoryTests; NoMagicTests |
| FR-CMB-25 | Each ranged shot shall cost stamina, and shall not fire without enough. Attacking shall draw the melee or ranged weapon it needs. | Must | §2.3, §2.10 | LoadoutTests; NoMagicTests |
| FR-CMB-26 | An attack within 0.5 s after a blocked blow shall be a riposte: quicker, and guarded from the front for 0.5 s at no stamina. | Should | §2.22 | MeleeRulesTests; FightBot: riposte |
| FR-CMB-27 | The same attack type as the incoming blow, started out of a block up to 0.35 s before it lands, shall stop the blow for no stamina. | Should | §2.22 | MeleeRulesTests; FightBot: counter |
| FR-CMB-28 | Every blow shall land when the blade in the animation reaches the body, for the player, soldiers and bosses. | Must | §2.21 | MeleeRulesTests |

### 3.4 Dungeon

| ID | Requirement | Priority | Source | Verify |
|---|---|---|---|---|
| FR-DUN-01 | Each floor shall be generated from the run seed and its floor recipe. | Must | §3.2, §3.3 | DungeonGraphTests |
| FR-DUN-02 | Every floor shall be fully connected, with its exit at a dead end on the main path. | Must | §3.3 | DungeonGraphTests |
| FR-DUN-03 | Loot, shop and special rooms shall be optional branches, never on the main path. | Must | §1.4, §3.3 | DungeonGraphTests |
| FR-DUN-04 | If generation fails 50 times, the game shall use a valid fallback layout. | Must | §3.3 | Test needed (fallback plan) |
| FR-DUN-05 | Entering an uncleared combat room shall lock its doors and start its waves; clearing it shall unlock them and grant the reward. | Must | §1.6, §3.8 | Play test |
| FR-DUN-06 | The next wave shall start when one enemy or fewer is alive, or after 20 s, so a room never stalls. | Must | §1.5, §3.8 | Test needed |
| FR-DUN-07 | Enemies shall route around walls and cover to reach the player. | Must | §3.8 | Play test |
| FR-DUN-08 | Room contents shall come from validated templates that keep every door lane clear. | Must | §3.5–3.7 | RoomTemplateTests |

### 3.5 Loot, shop and events

| ID | Requirement | Priority | Source | Verify |
|---|---|---|---|---|
| FR-ECO-01 | Enemies, chests and cleared rooms shall drop gold, health or items by the GDD drop tables. | Must | §2.17, §2.19 | CombatSystemTests |
| FR-ECO-02 | The shop shall offer four items. Buying shall need a 0.8 s pinch hold and enough gold, and each item shall sell once. | Must | §2.17 | Test needed |
| FR-ECO-03 | Each floor shall have one special room running one of seven events, with no repeats in a run while unused events remain. | Should | §2.18 | RunFlowTests |
| FR-ECO-04 | The game shall provide 20 boons, honour their stack limits, and apply every boon's stated effect. | Must | §2.16 | RunFlowTests (draw only) |

### 3.6 User interface and audio

| ID | Requirement | Priority | Source | Verify |
|---|---|---|---|---|
| FR-UI-01 | The HUD shall show health, armor, stamina, gold, floor, minimap, crank gauge, hand state and loadout, plus a boss bar in boss fights. | Must | §6.3 | UiLayoutTests; play test |
| FR-UI-02 | HUD values shall reflect current maximums, including those raised by boons. | Must | §2.16, §6.3 | Test needed |
| FR-UI-03 | The minimap shall reveal only visited rooms and their direct neighbours. | Should | §6.3 | Test needed |
| FR-UI-04 | Every screen shall be fully operable by gesture, by keyboard and by mouse. | Must | §6.7, §8 P3.4 | Play test |
| FR-UI-05 | Every hold gesture shall show visible fill progress. | Must | §6.1 | Play test |
| FR-UI-06 | Short messages shall announce room cleared, tracking lost, low stamina, not enough gold and skill ready. | Should | §1.2, §2.4 | Play test |
| FR-UI-07 | Settings, open from the title and from pause, shall let the player change webcam, head movement, mouse speed, full screen, HUD and control tips, and, once sound is started, music and sound volume. | Should | §6.4 | Play test |
| FR-UI-08 | F1 shall list every control. | Should | §2.6 | Play test |
| FR-UI-11 | Skins that are not finished, or whose history is guessed, shall say so on the selection screen. | Should | §2.24 | Inspection |
| FR-UI-10 | Every person in the game shall have normal human proportions. | Must | §4.3 | Inspection (character sheets) |
| FR-UI-09 | Hero select shall show the hero's stats, weapons and skills before the player commits; Get Ready shall show each skill's effect and cooldown. | Must | §6.6 | Play test |
| FR-UI-12 | Any choice that loses progress or closes the game shall ask first, with the safe answer selected. | Must | `docs/UX_FLOW.md` §1 | Play test |
| FR-UI-13 | During play one line shall always say the next step, with a marker over the place when there is one. | Must | `docs/UX_FLOW.md` §5 | Play test |
| FR-UI-14 | Every change of scene, floor or screen shall be covered by a fade, a curtain or a loading card. | Must | `docs/UX_FLOW.md` §4 | Play test |
| FR-UI-15 | While the daylight stage lasts, every place shall be sunny and well lit. | Must | §3.9 | Play test |
| FR-AUD-01 | **Deferred.** When music is added, it shall change with game state (title and Hub, ability and boon choice, explore, combat, shop, special, boss, victory, death), with the GDD fades. | Later | §5.10 | MusicDirectorTests |
| FR-AUD-02 | **Deferred.** When the owner starts the sound stage, combat, pickup and UI actions shall play sound effects generated at startup. | Later | §5.10 | AudioRecipeTests |
| FR-AUD-03 | Until the owner starts the sound stage, all sound shall be disabled by one switch (`AudioManager.SoundEnabled`, default off): no music, sting, sound effect or UI sound plays, and no missing-music warning is logged. | Must | §5.10 | SoundOffTests; T-RUN-14 |

### 3.7 Saved data

| ID | Requirement | Priority | Source | Verify |
|---|---|---|---|---|
| FR-SAV-01 | The game shall keep best victory time, wins, run count, calibration, volumes, dominant hand, input profile, and last hero and ability between sessions. | Must | §5.11 | Test needed |
| FR-SAV-02 | Best time shall be recorded only on victory, and only when it beats the previous best. | Must | §5.11 | Test needed |
| FR-SAV-03 | Temporary tracking failures and simulated input shall never be saved. | Should | §5.11 | Inspection |

### 3.8 Developer tools

| ID | Requirement | Priority | Source | Verify |
|---|---|---|---|---|
| FR-DEV-01 | Editor windows shall show live hand, head and eye tracking with the recognised results. | Should | §7.1, §7.2 | Inspection |
| FR-DEV-02 | A video simulator shall drive the full tracking pipeline from a video file, with play, pause, step, seek, loop and rate. | Should | §7.3 | Inspection |
| FR-DEV-03 | Tracking sessions shall be recordable to `.lhtrec` and replayable without a camera or the bridge. | Must | §5.4, §7.1 | GoldenRecordingTests |
| FR-DEV-04 | Menu commands shall rebuild data assets, prefabs and the game scenes (all or one at a time), preview any floor by seed, and validate room templates. | Should | §7.4 | DataAssetFactoryTests; RoomTemplateTests |

## 4. Non-functional requirements

### 4.1 Performance

| ID | Requirement | Priority | Source | Verify |
|---|---|---|---|---|
| NFR-PER-01 | The game shall hold at least 60 fps at 1920×1080 on an M-series Mac, in the boss room with 12 enemies. | Must | §8 P4.10 | Profile |
| NFR-PER-02 | Building a 9-room floor shall take under 150 ms. | Must | §5.9 | DungeonBuilderTests |
| NFR-PER-03 | Instant restart shall take under 1.0 s. | Must | §1.3 | Profile |
| NFR-PER-04 | The bridge shall process up to 30 frames per second, and deliver at least 20 packets per second on the bundled test clip. | Must | §5.4, §8 P1.1 | Profile |
| NFR-PER-05 | Reading tracking data each frame shall not allocate memory. | Should | §5.3 | Profile |
| NFR-PER-06 | No more than 12 enemies shall be alive at once. | Must | §2.14 | Test needed |
| NFR-PER-07 | Time from a physical pose change to the game action shall be at most 200 ms at the 95th percentile. The 3-frame rule alone uses about 100 ms. | Must | Proposed | Measure with high-speed video |
| NFR-PER-08 | Changing scene shall take under 1.5 s, fades included, with input ignored meanwhile. | Should | §5.1 | Profile |

### 4.2 Reliability and recovery

| ID | Requirement | Priority | Source | Verify |
|---|---|---|---|---|
| NFR-REL-01 | The game shall stay playable with no camera and no crank, by falling back to keyboard and mouse. | Must | §2.4, §2.6 | TrackingRecognitionTests (merge); play test |
| NFR-REL-02 | Losing the hand for up to 0.25 s shall not interrupt an action; after 1.0 s any held action shall end. | Must | §2.4 | Test needed |
| NFR-REL-03 | Losing the crank shall hold the last speed for 1.0 s, then slow to a stop. | Must | §2.4 | Test needed |
| NFR-REL-04 | The game shall pause itself after 3.0 s with no face, if face tracking was in use. | Must | §2.4 | Play test |
| NFR-REL-05 | If the bridge stops, the game shall restart it once after 2.0 s, then fall back to keyboard, telling the player each time. | Must | §2.4 | Play test |
| NFR-REL-06 | The bridge shall never outlive the game: it stops with the game, or within 10 s of losing contact. | Must | §5.4 | Play test |
| NFR-REL-07 | Missing optional assets, such as music, shall log one warning and not stop the game. | Should | §8 P4.9 | MusicDirectorTests |
| NFR-REL-08 | A full run shall produce no console errors and no warnings from `LHAN.*` code. | Must | §8, App. A | Play test |

### 4.3 Usability, comfort and accessibility

| ID | Requirement | Priority | Source | Verify |
|---|---|---|---|---|
| NFR-USA-01 | A typical run shall last 5–10 minutes. | Must | §1.4 | Play test |
| NFR-USA-02 | Combat shall be winnable without pedalling, so legs can rest. | Must | §1.5 | Play test |
| NFR-USA-03 | No gesture shall need an arm held up for more than 4.0 s, and no attack shall need repeated flicking. | Must | §1.5 | Inspection |
| NFR-USA-04 | The game shall suggest keyboard input when cadence stays low in combat, and suggest a break after three runs in a row. | Should | §1.5 | Play test |
| NFR-USA-05 | HUD elements shall not overlap and text shall not be cut off at 1280×720, 1920×1080, 2560×1440 and 3840×2160. | Must | §6.3, §8 P3.7 | UiLayoutTests |
| NFR-USA-06 | All text shall be in English and within the length limits in GDD §1.2. | Must | §0, §1.2 | CoreGoldenTests |
| NFR-USA-07 | A run shall be completable with one hand. | Should | §2.3 | Play test |
| NFR-USA-08 | Information carried by colour shall also be carried by text, shape or icon. | Should | Proposed | Inspection |
| NFR-USA-09 | An option shall reduce flashing and screen shake. The GDD's 10 Hz hit blink is above the common guideline of three flashes per second. | Should | Proposed | Inspection |

### 4.4 Privacy and security

| ID | Requirement | Priority | Source | Verify |
|---|---|---|---|---|
| NFR-SEC-01 | Camera images shall be processed on the Mac and never sent to another machine. | Must | Proposed (follows §5.4) | Inspection |
| NFR-SEC-02 | Camera images shall never be written to disk. Recordings shall hold landmarks and pose data only, and start only on a developer's action. | Must | Proposed (follows §5.4, §7.1) | Inspection |
| NFR-SEC-03 | Tracking ports shall accept traffic from the local machine only. | Must | Proposed (follows §5.4) | Inspection |
| NFR-SEC-04 | Malformed or oversized packets, crank replies and recordings shall be rejected without a crash. | Must | Proposed | GoldenRecordingTests (header only) |

### 4.5 Maintainability and testability

| ID | Requirement | Priority | Source | Verify |
|---|---|---|---|---|
| NFR-MNT-01 | The same seed shall give the same floor plan on every machine, and all gameplay randomness shall go through `LHAN.Core.Rng`. | Must | §0, §3.3 | DungeonGraphTests; CoreGoldenTests |
| NFR-MNT-02 | `LHAN.Runtime` shall depend on Unity packages only, never on HandSpells or `Legacy/`. | Must | §0, §5.1 | Inspection |
| NFR-MNT-03 | Balance values for heroes, skills, weapons, enemies, boons, events and floors shall live in data assets. | Must | §5.8 | DataAssetFactoryTests |
| NFR-MNT-04 | Input sources shall be swappable at runtime without reloading the scene. | Should | §5.3 | Test needed |
| NFR-MNT-05 | Gesture recognition shall be covered by regression tests that run with no camera and no bridge. | Must | §8 P2.6 | GoldenRecordingTests |
| NFR-MNT-06 | Rebuilding generated assets shall keep their GUIDs. | Must | §5.8 | DataAssetFactoryTests |
| NFR-MNT-07 | The game shall be split into a persistent Boot scene and separate Title, Hub and Dungeon scenes, with at most one of those three loaded at a time. | Must | §5.1 | T-SCN-01, T-SCN-02 |
| NFR-MNT-08 | Each scene shall be playable on its own from the Editor. | Should | §5.1 | T-SCN-04 |
| NFR-MNT-09 | Leaving a scene shall remove all its objects and event listeners. | Must | §5.1 | T-SCN-03 |

### 4.6 Constraints

| ID | Constraint | Source |
|---|---|---|
| CON-01 | Unity 6000.3, URP 17.3, macOS on Apple Silicon, in the Editor and as a standalone build. | GDD header |
| CON-02 | All LHAN work stays inside `Assets/LHAN/`. The project's shared URP assets are never edited. | §0, §3.9 |
| CON-03 | The UI kit is CC0 and its fonts are SIL OFL, so both are in git. The icon pack and the music stay out of git. The old Sprout Lands files (non-commercial) are unused and must not ship. | §4.1, §4.6 |
| CON-04 | Once music is enabled, the run end screen must credit Clement Panchout for the music. | §4.1, §6.6 |
| CON-05 | Eye tracking is an estimate from face landmarks, so no required action may depend on gaze alone. | Proposed (follows §2.4, §5.4) |

## 5. Known gaps in the current code

Updated on 2026-12-22 after a keyboard-and-mouse play-through of all five heroes across the four scenes (rooms were
teleported between and enemies finished off by script, so balance and feel are untested). This is not a full audit: a
requirement missing from this list has not been shown to be met.

| Requirement | Gap | Where |
|---|---|---|
| FR-INP-06 | Forward dash works from the Z key only, not from the crank. | `TrackingInputHub` |
| FR-INP-10 | The dominant hand is fixed to right. | `TrackingInputHub.Tick` |
| FR-INP-11 | The C key captures a single frame, not 2.0 s. | `PauseMenu`, `TrackingCalibration.Capture` |
| FR-UI-07 | There is no volume row, because there is no sound yet. | `SettingsScreen` |
| FR-SAV-01 | Volumes, dominant hand and input profile are never written. | `SaveData.Save` has no caller |
| NFR-USA-04 | The low-cadence keyboard suggestion is never shown. | `Strings.FatigueNudge` |
| CON-01 | The bridge is looked up under `Assets/LHAN/Native~`, which a standalone build does not contain, so camera tracking would work only in the Editor. | `BridgeProcess.Start` |
| CON-04 | **Deferred with music.** The credit line shows a joke or the stretch reminder, not the music credit. | `RunEndScreen.Refresh` |

The PlayMode cases in TEST_REQUIREMENTS.md are not written yet.

## 6. Open questions for the owner

1. **Proposed requirements.** Are NFR-PER-07, NFR-USA-08, NFR-USA-09, NFR-SEC-01 to 04 and CON-05 accepted?
2. **Minimum Mac.** "M-series" covers a wide range. Which exact model must reach 60 fps?
3. **Standalone build.** Is it needed for the first release? If so, the bridge must be packaged with the app.
4. **Release type.** Is this strictly non-commercial? The icon pack and character sampler licences depend on the answer.
5. **Hero and skill numbers.** The stats and skill values in GDD §2.12 and §2.20 are first proposals, not play-tested. Are the four heroes and eight skills the ones you want?
6. **Interaction range.** The GDD says 2.0 m; the code uses 2.5 m for everything except the shop. Which is right?

## 7. Keeping this current

- Change a value in the GDD first, then here if it is quoted.
- *Test needed* or *play test* here may already have a case in TEST_REQUIREMENTS.md: check there first (§4, §5, §7).
- When a gap is fixed, delete its row in the same commit and name the test that proves it in the Verify column.
- Add new requirements at the end of their group with the next free number.
