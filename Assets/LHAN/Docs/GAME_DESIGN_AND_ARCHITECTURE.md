# RELIC RUN — Game Design & Systems Architecture (LHAN)

Version 1.3 · 2026-12-24 (1.1: title, hero select and ability select; 1.2: one scene split into four, §5.1; 1.3: dark-fantasy UI, no sound, human characters, readable melee, thinking enemies, skins) · Owner: LHAN · Engine: Unity 6000.3, URP 17.3, macOS (Apple Silicon), Editor + standalone macOS build.

This document is the **single source of truth** for the LHAN game. Implementation agents build from it ticket by ticket
(§8). Every number, state, string, layout and file path here is final. If a value is wrong in play-testing, change it
**here first**, then in the matching ScriptableObject asset, in the same commit.

---

## 0. Conventions (read first)

| Topic | Rule |
|---|---|
| Units | Distance metres (m), time seconds (s), angles degrees (°), speed m/s, cadence RPM. |
| Damage | Integers. Enemy HP and player weapon damage are integers; player HP / Armor are integer pips. |
| Randomness | Only through `LHAN.Core.Rng` (System.Random wrappers, §5.2). Never `UnityEngine.Random` in gameplay. |
| Coordinates | Unity world: +X east, +Z north, +Y up. Room grid cell (gx, gz): +gx east, +gz north. |
| Vision coords | Normalised [0,1], origin **bottom-left**, +y up (Apple Vision convention). Converted once in `VisionBridgeSource`. |
| Frame rate | Game 60 fps cap (`Application.targetFrameRate = 60`), physics 50 Hz, tracking bridge 30 Hz. |
| Text | **English only** in game, HUD, debug and editor windows. All player-facing strings live in `Strings.cs` (§1.2). |
| Workspace | Everything lives under `Assets/LHAN/`. Nothing outside it is created, moved or edited, except the layer names (§5.7) and the build scene list (§5.1), which `SceneBuilder` writes to `ProjectSettings/`. |
| Legacy | The current contents of `Assets/LHAN/` (Scripts/CrankKnight, Scripts/UI, Editor/LHANSetup.cs, Scenes/LHAN.unity, Art/, Resources/) are **not used** by this design. Ticket P0.1 moves them to `Assets/LHAN/Legacy/` with GUIDs preserved. New code never references them. |
| Namespaces | `LHAN.Core`, `LHAN.Tracking`, `LHAN.Player`, `LHAN.Combat`, `LHAN.Dungeon`, `LHAN.UI`, `LHAN.Audio`, `LHAN.EditorTools`, `LHAN.Tests`. |
| Wording in this doc | "must" = acceptance-tested. Tables are normative. Code blocks are exact signatures (bodies may be added, signatures may not change). |
| "The knight" | Everywhere in this doc, "the knight" means the player's character, whichever hero (§2.20) is selected. "Crank Knight" means that one hero. |
| Scenes | Four scenes: `Boot`, `Title`, `Hub`, `Dungeon` (§5.1). Never build the whole game in one scene. Only `SceneFlow` loads or unloads scenes. |
| "Hub" | The Hub is the hero select room. Players see "Pick a Hero"; code, docs and `RunState` say `Hub`. |

---

## 1. Game Vision, Core Loop & Casual Storyline

### 1.1 Premise (shown on the Hub loading card)

> The Gloomkeep, a very rude castle, swallowed the Ember Relic and now refuses to give it back. Pick a hero,
> strap into your pedal-powered rig, pump those legs, wave your hands to sling spells, and clear three floors of random
> rooms full of guards who have opinions. Grab shinies. Bonk the boss. Lose? Run it back. It takes eight minutes.

Visual contrast rule: the world is dark, foggy and torch-lit (Dark Souls mood, §3.9); every text string is short and silly.

### 1.2 Micro-text string table (`Assets/LHAN/Scripts/UI/Strings.cs`, `public static class Strings`)

All strings are `public const string`. IDs are the constant names. Max lengths are hard limits (UI boxes are sized for them).

**Hub & system**

| ID | Text | Max |
|---|---|---|
| `HubTitle` | RELIC RUN (title screen) | 12 |
| `HubSubtitle` | A Crank Knight Situation (title screen) | 28 |
| `TitlePrompt` | Pinch and hold to begin | 40 |
| `HeroSelectTitle` | Pick a Hero | 16 |
| `HeroPrompt` | Hold pinch: play as {0} | 32 |
| `AbilityTitle` | Pick an Ability | 16 |
| `AbilityHint` | Look or point at a card, pinch and hold | 44 |
| `AbilityBack` | Change Hero | 12 |
| `HubPrompt` | Pinch and hold to start pedalling | 40 |
| `HubCalibrate` | Look at the relic and sit still... | 40 |
| `HubCalibrated` | Calibrated. Your face is lovely. | 40 |
| `HubNoCrank` | No crank found. Keys W / Shift work too. | 44 |
| `HubNoCamera` | No camera feed. Using keyboard hands. | 44 |
| `HubBestRun` | Best run: {0} | 24 |
| `HubWins` | Relics returned: {0} | 24 |
| `PauseTitle` | Catching Breath | 20 |
| `PauseResume` | Resume | 12 |
| `PauseRecalibrate` | Recalibrate | 12 |
| `PauseRestart` | Restart Run | 12 |
| `PauseQuit` | Choose Hero | 12 |
| `AutoPauseNoFace` | Where did you go? Paused. | 32 |
| `TrackingLostHand` | Hand lost - show me your hand | 32 |
| `BuffTitle` | Pick a Boon | 16 |
| `BuffHint` | Look or point at a card, pinch and hold | 44 |
| `PortalPrompt` | Pinch to jump in | 24 |
| `ChestPrompt` | Pinch to open | 24 |
| `PickupPrompt` | Pinch: take {0} | 32 |
| `ShopPrompt` | Hold pinch: buy {0} ({1}g) | 36 |
| `ShopBroke` | Not enough gold, legend. | 28 |
| `RoomCleared` | Room cleared! | 16 |
| `DoorsLocked` | Doors locked. Skeletons incoming. | 36 |
| `FloorLabel` | {0}-{1} · {2} | 32 |
| `LowEnergy` | Out of juice! Melee or find orbs. | 36 |
| `SkillReady` | Skill ready! | 16 |

**Floor names** (`FloorName1..3`): `Bone Lobby`, `The Rattling Halls`, `Relic Penthouse`.

**Boss intros** (shown as a 2.5 s title card, line 1 = name 48 px, line 2 = quip 28 px)

| ID | Line 1 | Line 2 |
|---|---|---|
| `BossA_Name` / `BossA_Quip` | SIR RATTLEBONES | Holds the relic. Will not share. |
| `BossB_Name` / `BossB_Quip` | CHANCELLOR HEXLEY | Taxes your HP. Audits your soul. |

**Run end quips** (one picked at random with `Rng.Stream.Ui`)

| ID | Victory quips (`VictoryQuips[]`) | Death quips (`DeathQuips[]`) |
|---|---|---|
| 0 | Relic returned. Legs: destroyed. | You died. The skeletons say gg. |
| 1 | The castle apologised. Kind of. | Skill issue? No. Leg issue. |
| 2 | Shiny secured. Hydrate, hero. | Respawn is free. Pride is not. |
| 3 | Boss bonked. Pedals smoking. | The floor was lava. It was skeletons. |
| 4 | Ember Relic: 1, Gloomkeep: 0. | Your rig needs a nap. Run it back! |

Run end titles: `VictoryTitle` = `RELIC RETURNED`, `DeathTitle` = `YOU GOT BONKED`. Run end buttons: `RunEndChooseHero` = `Choose Hero`, `RunEndRestart` = `Run it back`. Prompt `RestartPrompt` = `Look at a button, pinch and hold`.

**Room name tags** (shown 1.5 s top-centre when entering a room, picked per room type with `Rng.Stream.Ui`)

| Room type | Names |
|---|---|
| Combat | Skull Lounge · Rattle Pit · Femur Forum · Crypt Gym · Spooky Cubicles · The Bone Zone |
| Champion | VIP Bonepit · Big Bone Energy |
| Chest | Treasure Closet · Shiny Corner |
| Shop | Bone Bazaar · Pawn & Bones |
| Special | Weird Room (!) · Suspicious Vibes (!) |
| Portal | Exit, Probably |
| Boss | Relic Penthouse |

Weapon, spell, skill, buff, event and hero lines are in their tables (§2.10–§2.18, §2.20) and go into each asset's `flavor` field.

### 1.3 Run flow (start to end)

```
Title screen (app launch only)
 └─ Hub = hero select (calibrate, walk up to a hero to play as them, start portal)
     └─ Ability select: pick 1 of the hero's 2 skills
         └─ Starter Boon: pick 1 of 3
             └─ Floor 1 "Bone Lobby"       : Spawn → Combat ×2 (+0–2 optional) / Chest / Special (!) → Portal
                 └─ Boon: pick 1 of 3
                     └─ Floor 2 "The Rattling Halls": Spawn → Combat ×2 (+1–2 optional) / Shop / Special (!) → Portal
                         └─ Boon: pick 1 of 3
                             └─ Floor 3 "Relic Penthouse": Spawn → Combat ×3 (+0–1 optional) / Shop / Special (!) → Boss
                                 └─ Victory screen → Hub (default) or Instant Restart
Death at any point → Death screen → Hub (default) or Instant Restart
```

- The loop is Hub → ability → run → end screen → Hub. The title screen is not shown again until the app is relaunched.
- Total boons per run: 3 (starter + after F1 + after F2).
- **Choose Hero** is the default button on the Run End screen and returns to the Hub, with the last hero still selected.
- Instant restart (**Run it back**): from Run End screen, pinch-hold 0.8 s → new run with a new seed and the **same hero and ability**, starting at the Floor 1 **Starter Boon** with no Hub, under 1.0 s of loading (no scene load: the run restarts inside `Dungeon.unity`, §5.1).
- No meta-progression. All 5 heroes and all 10 abilities are available from the first launch. The Hub shows best time and win count only, and the game remembers the last hero and ability (`PlayerPrefs`, §5.11).

### 1.4 Run duration & pacing targets

| Segment | Target time | Rule that enforces it |
|---|---|---|
| Hub → first boon | 0:20 keeping the same hero, 0:40 changing hero | Calibration 2.0 s; start portal 8 m from spawn; last hero and ability are preselected. |
| Floor 1 | 2:00 | 2–4 combat rooms × 2 waves; room 28 m. |
| Floor 2 | 2:30 | 3–4 combat rooms × 3 waves. |
| Floor 3 incl. boss | 3:00 | 3–4 combat rooms × 3 waves + boss ≈ 1:30. |
| **Total** | **~8:00 (range 5–10 min)** | Telemetry `RunStats.duration`; acceptance P4.8 checks a bot run lands 5–10 min. |

Pacing rules:
1. Every combat room is followed by at least one non-combat beat: corridor walk (12 m ≈ 3 s) and the cleared room's energy regen (§2.7).
2. Never two Champion rooms adjacent.
3. Special (!) and Chest/Shop rooms are always off the main path (branches), so they are optional detours.
4. Boss room is a dead end attached only to the last required combat room.

### 1.5 Physical ergonomics (crank fatigue & gesture rest)

| Rule | Value | Where enforced |
|---|---|---|
| Combat rooms never require movement to progress waves; the player can fight standing still. | — | Enemies come to the player (§2.14). |
| Max continuous combat per room | ≤ 60 s typical; wave timer forces next wave at 20 s so rooms never stall. | `WaveDirector` |
| Rest beat between rooms | Cleared rooms: +3 energy/s regen, no enemies; doors open. | `PlayerVitals` |
| Boon and ability screens | Game time frozen; crank input ignored. Natural leg rest of 5–15 s. | `RunManager` (`BoonChoice`, `AbilitySelect`) |
| Gesture rest | Melee and ranged are **hold** gestures (Fist, Point) — no repeated flicking. Any hand can be the active hand (§2.3); the other arm rests. | `GestureRouter` |
| Long-hold cap | Open-palm charge auto-releases at 4.0 s so the arm is never held up indefinitely. | `SpellCaster` |
| Fatigue nudge | If average cadence over last 60 s < 25 RPM during combat, show toast "Legs tired? Keys work too." once per run. | `HudToasts` |
| Session cap reminder | After 3 consecutive runs (≈25 min) show "Great session. Stretch your legs!" on the Run End screen. | `RunEndScreen` |

### 1.6 Run state machine (`LHAN.Core.RunManager`)

```mermaid
stateDiagram-v2
    [*] --> Boot
    Boot --> Title: services ready, Title scene loaded
    Title --> Hub: confirm (pinch-hold 0.8 s), Hub scene loaded
    Hub --> Calibrating: first face frame OR menu Recalibrate
    Calibrating --> Hub: 2.0 s stable capture
    Hub --> Hub: hero picked (swap in place)
    Hub --> AbilitySelect: start portal entered (pinch-hold 0.8 s)
    AbilitySelect --> BoonChoice: ability picked (new run), Dungeon scene loaded
    AbilitySelect --> Hub: Change Hero
    BoonChoice --> FloorLoading: boon picked
    FloorLoading --> FloorPlay: generation + spawn done
    FloorPlay --> RoomCombat: player enters uncleared combat room
    RoomCombat --> FloorPlay: last wave cleared
    FloorPlay --> BoonChoice: portal used (floor 1 or 2)
    FloorPlay --> BossIntro: boss room entered (floor 3)
    BossIntro --> BossFight: 2.5 s title card
    BossFight --> Victory: boss HP = 0
    RoomCombat --> Death: player HP = 0
    BossFight --> Death: player HP = 0
    FloorPlay --> Paused: pause input
    RoomCombat --> Paused: pause input
    BossFight --> Paused: pause input
    Paused --> FloorPlay: resume (returns to previous state)
    Victory --> Hub: Choose Hero (default), Hub scene loaded
    Death --> Hub: Choose Hero (default), Hub scene loaded
    Victory --> BoonChoice: Run it back (new seed, floor 1, same hero and ability)
    Death --> BoonChoice: Run it back (new seed, floor 1, same hero and ability)
    Paused --> BoonChoice: Restart Run (confirmed)
    Paused --> Hub: Choose Hero, Hub scene loaded
```

Transition table (normative). **Load X** means `SceneFlow.Load(X)` (§5.1): the state changes only when the new scene is ready, and input is ignored until then. Rows without it stay in the same scene.

| From | To | Trigger | Actions on enter of target |
|---|---|---|---|
| Boot | Title | `GameRoot.Awake` finished, all services registered | Load last hero and ability (§5.11). **Load Title**, play `Music_Hub`, show the title screen. |
| Title | Hub | Pinch-hold 0.8 s, Enter, or click | **Load Hub**: build the Hub area (§3.10), apply the last hero, show the Hub UI. Music continues without a restart. |
| Hub | Calibrating | First valid `HeadPoseFrame`, or Pause ▸ Recalibrate | Show `HubCalibrate`; capture 2.0 s of head yaw/pitch/roll and gaze; store as neutral. Fails (variance yaw > 4°) → restart capture. |
| Hub | Hub | Pinch-hold 0.8 s within 2.0 m of a hero | `RunManager.SelectHero(hero)`: the player takes that hero's model, stats and loadout, the previous hero takes the freed spot, and the hero is saved. The ability resets to the new hero's first one. |
| Hub | AbilitySelect | Player in start portal trigger + pinch-hold 0.8 s | `Time.timeScale = 0`; show the selected hero's two skills, last used one preselected. |
| AbilitySelect | Hub | "Change Hero" confirmed, or Esc | `Time.timeScale = 1`; player is placed at the Hub spawn. |
| AbilitySelect | BoonChoice | Ability card confirmed | Save the ability; **Load Dungeon**; `RunContext.NewRun(seed)`; reset the player to the hero's start stats and loadout; floor = 1; boon kind = Starter. |
| BoonChoice | FloorLoading | Boon card confirmed | Apply boon; `Time.timeScale` back to 1. |
| FloorLoading | FloorPlay | `DungeonBuilder.Build(floorPlan)` complete | Teleport player to Spawn room centre facing the only door; play floor explore music. |
| FloorPlay | RoomCombat | Player 2.5 m inside an uncleared Combat/Champion room | Lock doors, `WaveDirector.Begin(room)`, crossfade to combat music 0.75 s. |
| RoomCombat | FloorPlay | `WaveDirector` reports all waves dead | Unlock doors, room cleared bonus (§2.19), `RoomCleared` toast, crossfade explore 2.0 s. |
| FloorPlay | BoonChoice | Portal used on floor 1 or 2 | floor++; boon kind = Floor. |
| FloorPlay | BossIntro | Player 3.0 m inside boss room | Lock doors, boss `Skeletons_Awaken_Floor_Long` anim, title card 2.5 s, music hard-switch. |
| BossIntro | BossFight | 2.5 s elapsed | Boss AI starts phase 1, boss HP bar shown. |
| BossFight | Victory | Boss HP reaches 0 | Boss death anim 2.0 s, then Run End (victory). Save stats. |
| any combat state | Death | Player HP reaches 0 | Player `Death_A` anim 1.5 s, slow-mo 0.3× for 1.0 s, then Run End (death). Save stats. |
| FloorPlay/RoomCombat/BossFight | Paused | Esc / P key, both-palms 1.0 s, or no face for 3.0 s | `Time.timeScale = 0`, show Pause menu. |
| Paused | previous | Resume | `Time.timeScale = 1` after a 0.5 s "3-2-1" fade (unscaled). |
| Victory/Death | Hub | "Choose Hero" (default button) | **Load Hub** (this removes the whole dungeon), with the last hero selected and at full health. |
| Victory/Death/Paused | BoonChoice | "Run it back", or Pause ▸ Restart Run after its confirmation | No scene load. `DungeonBuilder.Clear()`, return all pooled objects, `RunContext.NewRun(newSeed)`, reset the player to the hero's start stats and loadout. Hero and ability are kept. |
| Paused | Hub | "Choose Hero" button | Same as Victory/Death → Hub. The run is lost and no stats are saved. |

`RunState` enum: `Boot, Title, Hub, Calibrating, AbilitySelect, BoonChoice, FloorLoading, FloorPlay, RoomCombat, BossIntro, BossFight, Paused, Victory, Death`.

### 1.7 Player state machine (`LHAN.Player.PlayerStateMachine`)

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> Moving: speed > 0.2 m/s
    Moving --> Idle: speed <= 0.2 m/s
    Moving --> Sprinting: rpm >= 100 for 0.6 s
    Sprinting --> Moving: rpm < 95
    Idle --> Attacking: Fist or Point stable
    Moving --> Attacking: Fist or Point stable
    Attacking --> Idle: gesture released
    Idle --> Charging: Open palm held 0.25 s
    Moving --> Charging: Open palm held 0.25 s
    Charging --> Casting: palm released after >= 0.6 s charge
    Charging --> Idle: released < 0.6 s (fizzle) or hand lost > 1.0 s
    Casting --> Idle: 0.45 s cast animation
    Idle --> Dodging: dodge trigger and charge available
    Moving --> Dodging: dodge trigger
    Attacking --> Dodging: dodge trigger
    Charging --> Dodging: dodge trigger (charge kept)
    Dodging --> Idle: 0.25 s
    Idle --> Interacting: pinch tap near interactable
    Interacting --> Idle: 0.5 s
    Idle --> Hurt: damage taken
    Moving --> Hurt: damage taken
    Attacking --> Hurt: damage taken
    Hurt --> Idle: 0.25 s (i-frames continue to 0.8 s)
    Idle --> Dead: HP = 0
    Hurt --> Dead: HP = 0
    Dead --> [*]
```

Rules:
- Movement (crank) continues in every state except `Dead`, `Interacting` (speed × 0.3) and `Casting` (speed × 0.5).
- `Hurt` does **not** cancel `Charging`; it only plays `Hit_A` on the upper body layer.
- `Attacking` is an upper-body layer state; legs keep the locomotion blend.
- `PlayerState` enum: `Idle, Moving, Sprinting, Attacking, Charging, Casting, Dodging, Interacting, Hurt, Dead`.

---

## 2. Combat, Magic, Progression & Balance

### 2.1 Body-to-game mapping (overview)

| Body channel | Source | Drives |
|---|---|---|
| Legs (crank cadence) | `LegCrankFrame.Rpm` | Forward speed along the knight's facing, sprint, crank-dash. No backward pedalling. |
| Head yaw | `HeadPoseFrame.YawDeg` | Turning (steering) rate of the knight. Works standing still (turn in place). |
| Head pitch | `HeadPoseFrame.PitchDeg` | Camera tilt only. |
| Head roll flick | `HeadPoseFrame.RollDeg` | Side dodge (left/right). |
| Eye gaze | `EyeGazeFrame.Gaze` | Soft-aim target choice, target lock, camera lead, UI card selection. |
| Long blink | `EyeGazeFrame.LeftOpen/RightOpen` | Back dodge. |
| Active hand pose | `HandPoseFrame` → `GestureRecognizer` | Attack, spell, interact, swap, potion, skill. Arm of the knight mirrors the hand (§5.6). |

### 2.2 Hand pose classifier (exact)

Input: 21 Vision joints per hand, converted to Vision coords (x right, y up, normalised). Joint indices:
`0 Wrist · 1 ThumbCMC 2 ThumbMP 3 ThumbIP 4 ThumbTip · 5 IndexMCP 6 IndexPIP 7 IndexDIP 8 IndexTip · 9 MiddleMCP 10 MiddlePIP 11 MiddleDIP 12 MiddleTip · 13 RingMCP 14 RingPIP 15 RingDIP 16 RingTip · 17 LittleMCP 18 LittlePIP 19 LittleDIP 20 LittleTip`.

Distances are 2D, measured after correcting for frame aspect: `p.x *= frameW / frameH`.

```
handSize = dist(J0, J9)                                       // wrist → middle MCP
if handSize < 0.035 (normalised height units) → pose None, reason "hand too small"
for finger f in {Index(5..8), Middle(9..12), Ring(13..16), Little(17..20)}:
    ratio_f = dist(Tip_f, J0) / dist(PIP_f, J0)
    ext_f   = smoothstep(1.05, 1.30, ratio_f)                 // 0 = curled, 1 = extended
thumb:
    t = dist(J4, J5) / handSize
    ext_thumb = smoothstep(0.45, 0.80, t)
pinchDist = dist(J4, J8) / handSize
E(f) = ext_f >= 0.6   C(f) = ext_f <= 0.4                     // E = extended, C = curled
jointConf = min confidence of the joints used by the rule
```

Rules, evaluated in this priority order (first match wins); `score` = the rule's margin, `confidence = score × jointConf`:

| # | Pose | Rule | score |
|---|---|---|---|
| 1 | `Pinch` (OK sign) | pinchDist ≤ 0.28 (stay while ≤ 0.40) AND at least 2 of {Middle, Ring, Little} are E | `1 - pinchDist/0.40` |
| 2 | `Horns` | E(Index) AND E(Little) AND C(Middle) AND C(Ring) | min(ext_I, ext_L, 1-ext_M, 1-ext_R) |
| 3 | `Victory` | E(Index) AND E(Middle) AND C(Ring) AND C(Little) | min of the four |
| 4 | `Point` | E(Index) AND C(Middle) AND C(Ring) AND C(Little) | min of the four |
| 5 | `ThumbsUp` | ext_thumb ≥ 0.6 AND C(all four fingers) AND (J4.y − J5.y) ≥ 0.30 × handSize | min(ext_thumb, 1-ext of each finger) |
| 6 | `Fist` | C(all four fingers) | min(1-ext of each finger) |
| 7 | `OpenPalm` | E(all four fingers) AND ext_thumb ≥ 0.5 | min of the five |
| 8 | `None` | anything else | — |

`HandPose` enum: `None, OpenPalm, Fist, Point, Pinch, Victory, ThumbsUp, Horns`.

**Debounce / hysteresis (per hand, `PoseDebouncer`)**

| Parameter | Value |
|---|---|
| Min confidence to count a frame | 0.55 |
| Frames to enter a new stable pose | 3 consecutive (≈100 ms at 30 Hz) |
| Frames of a *different* pose to leave a stable pose | 4 consecutive (≈133 ms) |
| Frames of `None` / low confidence to leave a stable pose | 6 consecutive (≈200 ms) |
| Output | `StablePose`, `StableSince` (timestamp), `HeldSeconds`, events `PoseStarted(pose)`, `PoseEnded(pose, heldSeconds)` |

**Active hand.** Setting `DominantHand` (Right default, Left optional; Pause ▸ Options). Each frame: if the dominant hand is tracked (confidence ≥ 0.5) it is active; else the other hand, if tracked, becomes active after 0.3 s; switching back to dominant needs 0.5 s of dominant tracking. Vision's chirality is the user's real hand (camera image is mirrored in §5.4 conversion, so the user's right hand drives the knight's right arm).

### 2.3 Gesture-to-action mapping (normative)

| Pose | Input type | Timing rule | Action | Cooldown / lockout | Notes |
|---|---|---|---|---|---|
| `Fist` | **Hold** | Starts a swing at once, then repeats while held. Height of the fist picks the swing (§2.22) | Melee attack with active weapon if it is melee; if active weapon is ranged, performs a **Shove** (dmg 1, knockback 3 m, 0.6 s cadence) | Weapon cadence | Auto-targets per §2.5. |
| `Point` | **Hold** | Fires immediately, repeats at weapon cadence while held | Ranged attack with active weapon if ranged; if melee weapon active, fires the hero's **Spark** (dmg 2, 0 energy, 2.0/s, 16 m) | Weapon cadence; no fire if energy < cost (toast `LowEnergy`, once per 5 s) | Arm aims at target. |
| `OpenPalm` | **Hold → release** | Charge starts after 0.25 s held. Release (pose change or hand lost > 0.25 s) with charge ≥ 0.60 s casts. Charge caps at 1.50 s. Auto-release at 4.00 s held. | Cast equipped spell; power = 1.0 at 0.60 s → 1.5 at 1.50 s, linear | Spell cooldown 1.5 s after a cast; energy paid on release | Release < 0.60 s = fizzle, no cost, no cooldown. |
| `Pinch` | **Tap** | Stable for 0.10–0.70 s, then released | Interact with nearest interactable in 2.0 m (chest, pickup, portal, NPC, special-room object) | 0.4 s | Tap does nothing if no interactable. |
| `Pinch` | **Hold** | Stable ≥ 0.80 s (radial fill shown from 0.10 s) | Confirm: shop purchase, swap weapon from floor when both slots full, play as a hero (Hub), UI confirm (title, ability or boon card, menu button, restart) | 0.6 s | Prevents accidental buys. |
| `Victory` | **Hold** | Stable ≥ 0.30 s | Swap active ↔ secondary weapon | 0.8 s, and pose must be released before the next swap | Plays `Use_Item` (upper body). |
| `ThumbsUp` | **Hold** | Stable ≥ 0.50 s | Drink potion from potion slot | 1.0 s | No effect if slot empty (toast "No potions."). |
| `Horns` | **Hold** | Stable ≥ 0.40 s | The hero skill picked at ability select (§2.12), if ready | Per skill (§2.12) | Plays `Ranged_Magic_Raise`. |
| both `OpenPalm` | **Hold** | Both hands stable OpenPalm ≥ 1.00 s simultaneously | Pause | — | Only when two hands tracked. Cancels any charge without cost. |
| `None` | — | — | Rest. Arm returns to animation after 0.3 s. | — | — |

Global action rules:
1. Only one hand-driven action category runs at a time (attack, charge, interact, swap, potion, skill). A new stable pose ends the previous category.
2. During `Dodging` (0.25 s) no attack fires; held Fist/Point resume after the dodge without re-gesturing.
3. During `Title`, `AbilitySelect`, `BoonChoice`, `Paused`, `Victory`, `Death` the router sends poses to the UI (§6.7) instead of combat. During `Hub` only pinch works, and it goes to the world (heroes, start portal).

### 2.4 Tracking loss fallback (normative)

| Channel lost | Time since last valid frame | Behaviour |
|---|---|---|
| Active hand | 0–0.25 s | Grace: keep last stable pose. |
| Active hand | 0.25–1.00 s | Stop held attacks; freeze charge level (no release, no cancel); pinch-hold fill pauses. HUD chip turns orange. |
| Active hand | > 1.00 s | Cancel charge (no cost); pose = None; HUD chip red + toast `TrackingLostHand` (once per 10 s). Other hand takes over per §2.2. |
| Head | 0–0.5 s | Hold last yaw (turn rate continues). |
| Head | > 0.5 s | Turn rate eases to 0 over 0.3 s; camera tilt returns to base pitch. |
| Face (head + eyes) | > 3.0 s during play | Auto-pause with `AutoPauseNoFace`. |
| Eyes | any | Gaze = 0 (forward), lock-on keeps current target until normal break rule; blink-dodge disabled. |
| Crank | 0–1.0 s | Hold last RPM. |
| Crank | > 1.0 s | RPM decays to 0 at 60 RPM/s; HUD gauge shows "NO CRANK". Keyboard W/Shift fallback always active. |
| Bridge process exits | — | `TrackingInputHub` raises `SourceFailed`; HUD toast "Tracking bridge stopped. Restarting..."; auto-restart once after 2.0 s; second failure → switch to `KeyboardMouseSource` for hands/head with toast `HubNoCamera`. |

### 2.5 Head, eye and aim rules

**Calibration** (`TrackingCalibration`): neutral `yaw0, pitch0, roll0, gaze0` and `handScale0`. Never saved: it is taken once per session, when the camera has seen the player hold still for a second, and `yaw0` then follows the head slowly (5 s).

**Move with Head** (*Game ▸ Move with Head*, `LHAN.MoveWithHead.v1`, off by default): only when it is on do the live webcam's head turn, tilt, nod, duck, jump and gaze move the player. The camera ignores the first 10° of a turn (keyboard: 5°). Hand gestures work either way.

The neutral pose is captured from, and applied to, camera channels only. The keyboard's rest is always straight ahead (`TrackingInputHub.ActiveCalibration`).

**Steering (turn rate)**
```
yawRel  = EMA(yaw − yaw0, tau = 0.12 s)
n       = clamp01((|yawRel| − 5°) / 20°)          // dead zone 5°, full at 25°
turnRateDegPerSec = 140 × sign(yawRel) × n^1.5
knightYaw += turnRateDegPerSec × dt
```
Head yaw right (user turns head to their right) turns the knight right.

**Camera tilt**: `cameraPitch = 26° + clamp(EMA(pitch − pitch0, 0.15 s), −15°, 15°) × 0.6` (looking down tilts camera down).

**Gaze**: `gaze = EMA(Gaze − gaze0, tau = 0.15 s)`, each axis clamped to [−1, 1].
- Camera lead: camera yaw offset `= 12° × gaze.x`.
- Aim yaw: `aimYaw = knightYaw + 20° × gaze.x`.

**Soft-aim & lock-on** (`AimResolver`)
- Candidates: alive `IAimTarget`s within `weapon.range × 1.0` and inside a 30° half-angle cone around `aimYaw` (horizontal), with clear line of sight (raycast on layer `Wall` and `Cover`).
- Score = `angleDeg / 30 + 0.5 × distance / range`; lowest wins.
- Lock: the same best candidate for 0.5 s becomes `LockedTarget` (red reticle). Lock breaks when target dies, leaves the cone for 1.0 s, or is beyond `1.2 × range`.
- No candidate → attacks go straight along `aimYaw` (melee arcs centred on knight facing).
- Projectiles fired at a locked target get homing turn rate 90°/s for their first 0.5 s.

**Side dodge (head roll flick)**: `rollRel = roll − roll0` (unsmoothed). Trigger when `|rollRel|` goes from ≤ 8° to ≥ 18° within ≤ 0.25 s. Direction = tilt side (user tilts head left → dodge left). Refractory 0.35 s.

**Back dodge (long blink)**: both `LeftOpen` and `RightOpen` < 0.25 for 0.35–0.90 s, then open again (> 0.5). Natural blinks (< 0.30 s) are ignored. Refractory 0.8 s.

**Crank dash (forward dodge)**: smoothed RPM rises by ≥ 30 within 0.40 s while RPM ≥ 60.

**Duck and jump (quick head move), block (both hands up):** see §2.22. They use the face box, measured in face heights, so distance to the camera does not matter, and slow leaning never triggers them.

All three dashes consume a dash charge (§2.7). Without a charge, the trigger is ignored and the charge icon blinks.

### 2.6 Keyboard & mouse fallback (always on, also the dev simulator)

| Key | Simulates |
|---|---|
| W / A / S / D | Walk forward, left, back, right, relative to where the knight faces: 3.65 m/s, sideways ×0.85, back ×0.7. Not a simulated crank; a real crank adds forward speed |
| Shift with W | Run, 5.95 m/s. Not sideways or backwards |
| Mouse movement | Turns the knight and tilts the camera (`MouseLook`), 0.1° per count × *Game ▸ Mouse Speed* |
| Option (left Alt) | Frees the mouse pointer for the menu bar and windows. Option again, or a click in the game, catches it. Menus, pauses and windows with controls free it by themselves |
| Z | Dash the way you walk; back when standing still |
| Space | Jump |
| X or left Ctrl | Duck (hold to stay down) |
| K, C or middle mouse (hold) | Block |
| Q / E | Side dodge left / right |
| Mouse Left (hold) | Fist: slash |
| U / I, or mouse wheel up / down | One thrust / one overhead |
| J / L / O | Same as left mouse / right mouse / R: slash, shoot, spell |
| Mouse Right (hold) | Point |
| R (hold) | OpenPalm |
| F | Pinch (tap / hold) |
| 1 | Victory · 2 ThumbsUp · 3 Horns |
| ← / → / ↑ / ↓ (or A / D for cards and buttons) | Move the selection on any screen |
| Enter | Confirm the selection at once (no hold) |
| Mouse Left (click, on a screen) | Select and confirm the clicked card or button |
| Esc / P | Pause; Esc on Ability select = Change Hero |
| 0 | Recalibrate |
| F1 | Help overlay listing every key (Big Sur rule: every key is listed) |

**The whole game must be playable with keyboard and mouse only**, with no camera, crank or calibration. This is how the game is tested day to day. One full loop on keys:

| Step | Keys |
|---|---|
| Title | Enter, or click |
| Hub: change hero (optional) | WASD and the mouse to walk up to a hero, hold F 0.8 s |
| Hub: start | WASD and the mouse into the start portal, hold F 0.8 s |
| Arm yourself | Up / Down row, Left / Right change, Enter on Continue |
| Ability select, boon choice | ← / → then Enter, or click a card |
| Floors and boss | WASD move, Shift run, mouse turn, Q / E / Z dash, X duck, Space jump, K or C block, J / U / I or Left / wheel melee, L or Right ranged, O or R spell, F interact, 1 swap, 2 potion, 3 skill |
| Run End | Enter = Choose Hero (back to the Hub); → then Enter = Run it back |

- Keys work in every tracking profile at any time, with no mode switch.
- Calibration is skipped when there is no face, and never blocks the start portal.
- A missing camera or crank shows `HubNoCamera` / `HubNoCrank` once and never pauses the game.

Keyboard input uses the Input System (`Keyboard.current`, `Mouse.current`), never `UnityEngine.Input`.

### 2.7 Player stats

Max HP, Armor, Energy and the start loadout come from the selected hero (§2.20). Every other row is the same for all heroes.

| Stat | Value |
|---|---|
| Max HP | Per hero, 4–8 integer pips (Crank Knight 6) |
| Max Armor (shield) | Per hero, 2–4 pips (Crank Knight 4). Damage hits Armor first, then HP. |
| Armor regen | Starts 2.5 s after last damage; +1 pip every 0.8 s. |
| Max Energy (mana) | Per hero, 140–240 (Crank Knight 180) |
| Energy regen | 0 in combat; +3/s when the current room has no live enemies. |
| Energy orbs | +8 energy each (drop table §2.19). |
| Hit invulnerability | 0.5 s after any damage. |
| Stamina | 100; pays for duck, jump, block and missed swings (§2.22) |
| Dodge charges | 2; each recharges in 2.0 s (one at a time). |
| Dash | 3.5 m over 0.25 s (side/back/forward). Safe from arrows and blasts for 0.30 s, never from blades (§2.21). |
| Collider | CharacterController radius 0.30, height 1.8, centre y 0.9. Layer `Player`. |
| Interact radius | 2.0 m |
| Pickup magnet | Gold / orbs inside 3.0 m fly to player at 12 m/s. |
| Max turn rate | 140 °/s |
| Weapon slots | 2 (active + secondary). Picking a third swaps it with active (pinch-hold) and drops the old one. |
| Spell slots | 1 |
| Potion slot | 1 type, stack max 3. Picking another type replaces (drops old stack). |
| Start loadout | Two weapons and a spell per hero (§2.20), plus 1 Red Potion and 0 gold for everyone. |

### 2.8 Crank locomotion curve (`CrankLocomotion`)

```
rpmRaw  = TrackingInputHub.Crank.Rpm               (0 if invalid, decays per §2.4)
rpm     = EMA(rpmRaw, tau = 0.30 s)
target speed v*(rpm):
    rpm < 12                 → 0
    12 ≤ rpm ≤ 90            → piecewise-linear through the normative sample table below
    90 < rpm ≤ 120           → 4.8 + 1.7 × (rpm − 90) / 30          (sprint zone, up to 6.5)
    rpm > 120                → 6.5
speed  moves toward v* with:
    accel   9 m/s² when v* > speed
    brake  10 m/s² when v* < speed and rpm ≥ 12
    coast   7 m/s² when rpm < 12
state multipliers: Interacting ×0.3, Casting ×0.5, Charging ×0.8, Dead ×0
boon multipliers apply after state multipliers (§2.16)
Sprinting: rpm ≥ 100 for ≥ 0.6 s → state Sprinting (anim Running_B, camera FOV 55° → 61° over 0.3 s); leaves when rpm < 95
```

Normative sample table (±0.05 m/s); interpolate linearly between points: 0→0 · 20→0.77 · 40→1.90 · 60→3.06 · 75→3.95 · 90→4.80 · 105→5.65 · 120→6.50.

Movement uses `CharacterController` (slope 35°, step 0.3 m, skin 0.05) moving along `knightForward × speed`, gravity −20 m/s². Animator float `Speed` = speed (blend: 0 Idle_A, 1.6 Walking_A, 4.0 Running_A, 6.0 Running_B).

### 2.9 Damage model

| Rule | Value |
|---|---|
| Crit chance (base) | 5 % for player; crit = ×2 damage, gold number popup. Enemies never crit. |
| Knockback | Per weapon (m), applied over 0.15 s, blocked by walls. Bosses immune. |
| Stagger | Each enemy has `staggerThreshold` damage within 1.5 s → interrupts its wind-up for 0.55 s. A broken guard staggers 1.1 s. |
| Status: Burn | 1 dmg every 0.5 s for 2.0 s (refreshes, does not stack). Orange tint. |
| Status: Chill | Move and attack speed −40 % for 1.5 s. Blue tint. Second Chill within 1.5 s = **Freeze** 1.2 s (no actions), then immune to Chill 3 s. |
| Status: Shock | Next hit on the target deals +3 dmg, consumed on hit, lasts 3 s. |
| Friendly fire | None. Enemy projectiles do not hurt enemies. Exploding barrels hurt everyone. |
| Damage numbers | World-space popups, white normal, gold crit, red on player. |
| Player damage taken | Always integer pips: most attacks 1, heavy attacks 2. |

### 2.10 Weapons catalog (`WeaponDef` assets in `Assets/LHAN/ScriptableObjects/Weapons/`)

Changed in v1.3. Every melee weapon has three swings; each is wind-up / strike / recovery, reach from the body centre, damage. The blow lands
halfway through the strike. Timings aim at the pace of Chivalry 2 (about one sword blow per second; heavy weapons near two seconds); they are our
own numbers, set by play, not copied values. Meshes: `Art/Characters/Weapons/<id>.fbx`; icons: `Resources/LHAN/WeaponIcons/<id>.png`.

| id | Name | Kind | Swings, or shot | Energy | Rarity | Price | Flavor |
|---|---|---|---|---|---|---|---|
| `w_rusty_sword` | Rusty Sword | Melee, one hand | Slash 0.45/0.25/0.45 s, 2 m, 9 · Overhead 0.52/0.25/0.52 s, 2 m, 12 · Thrust 0.42/0.25/0.48 s, 2.4 m, 9 | 0 | Starter | — | Smells like old victories. |
| `w_twin_daggers` | Twin Daggers | Melee, one hand | Slash 0.28/0.2/0.3 s, 1.5 m, 5 · Overhead 0.32/0.2/0.34 s, 1.5 m, 6 · Thrust 0.26/0.2/0.32 s, 1.8 m, 5 | 0 | Common | 25 | Stabby, then stabbier. |
| `w_bonk_hammer` | Big Bonk Hammer | Melee, two hands | Slash 0.72/0.3/0.75 s, 2.2 m, 18 · Overhead 0.8/0.3/0.85 s, 2.2 m, 24 heavy · Thrust 0.6/0.28/0.65 s, 2.1 m, 12 | 0 | Rare | 45 | Problems? Bonk. Solved. |
| `w_halberd` | Hall Monitor | Melee, two hands | Slash 0.65/0.3/0.7 s, 2.8 m, 13 · Overhead 0.7/0.3/0.75 s, 2.8 m, 17 heavy · Thrust 0.55/0.28/0.6 s, 3.4 m, 13 | 0 | Rare | 45 | Long stick. Long reach. Long story. |
| `w_greataxe` | Greataxe | Melee, two hands | Slash 0.75/0.32/0.8 s, 2.4 m, 18 · Overhead 0.82/0.32/0.85 s, 2.4 m, 24 heavy · Thrust 0.6/0.28/0.65 s, 2.1 m, 11 | 0 | Epic | 70 | Personal space enforcer. |
| `w_appr_wand` | Apprentice Wand | Ranged | 5 dmg, 1.6/s, 16 m, 26 m/s | 0 | Starter | — | Free sparkles, no refunds. |
| `w_crossbow` | Pocket Crossbow | Ranged | 10 dmg, 0.8/s, 18 m, 30 m/s | 1 | Common | 25 | Point. Click. Ouch. |
| `w_longbow` | Long-ish Bow | Ranged | 15 dmg, 0.7/s, 22 m, 34 m/s, pierces 1 | 2 | Rare | 45 | Arrows sold separately (not really). |
| `w_ember_staff` | Ember Staff | Ranged | 11 dmg, 0.9/s, 16 m, 18 m/s | 3 | Rare | 45 | Warm hugs for cold people. |
| `w_frost_staff` | Brr Staff | Ranged | 7 dmg, 1.3/s, 15 m, 22 m/s | 2 | Rare | 45 | Keeps your enemies fresh. |
| `w_throw_axes` | Boomer Axes | Ranged | 12 dmg, 0.7/s, 14 m, 16 m/s, returns | 2 | Common | 25 | They always come back. Like exes. |
| `w_spellbook` | Homework Tome | Ranged | 4 ×3 dmg, 0.7/s, 18 m, 14 m/s | 4 | Epic | 70 | Due yesterday. Hits today. |

Holding the attack repeats it. After a hit or a block the recovery is 30 % shorter; a miss pays the full recovery and 8 stamina. A block, dash or
stagger cancels a wind-up, never a strike. The Greataxe slash hits all around. Projectile rules: max lifetime = range / speed;
destroyed on `Wall`/`Cover`; pooled (`ProjectilePool`, 64 per prefab). A melee blow touches at most 6 targets.

### 2.11 Spells (`SpellDef` assets, `ScriptableObjects/Spells/`)

Power `p` ∈ [1.0, 1.5] from charge (§2.3). Values marked ×p scale with power; others do not.

| id | Name | Energy | Effect | Dmg | Radius / range | Status | Icon (Free Icon Pack) | Rarity | Price | Flavor |
|---|---|---|---|---|---|---|---|---|---|---|
| `s_ember_burst` | Ember Burst | 30 | Fireball to aim target; explodes on impact | 14 ×p | explosion r 3.0 ×p, range 18 | Burn | Main/Fire 2/Fire 64px | Starter | — | Pocket sun. Aim away from face. |
| `s_frost_nova` | Frost Nova | 35 | Ring around the knight | 8 ×p | r 5.0 ×p | Freeze (instant, 1.2 s) | Nature/Cloud/Cloud 1st 64px (tinted #64D2FF) | Rare | 40 | Chill out. Literally. |
| `s_chain_zap` | Chain Zap | 30 | Bolt to target, jumps to 4 more (×p rounded) within 6 m each | 10 ×p | range 16 | Shock | Main/Lighting/Blue Lighting 1st 64px | Rare | 40 | Shocking. Five times. |
| `s_meteor` | Polite Meteor | 50 | Marks target spot, impact after 1.0 s | 30 ×p | r 4.0, range 20 | Burn | Item/Bomb/Golden Bomb 1st 64px | Epic | 55 | Knocks first. Then crushes. |
| `s_bone_shield` | Crank Barrier | 40 | Grants +3 temporary armor pips (can exceed max) for 8 s ×p | — | self | — | Item/Shield/Shield 1st 64px | Rare | 40 | Bubble wrap for heroes. |
| `s_mend` | Pedal Prayer | 60 | Heal 2 HP (3 HP if p ≥ 1.4). Max 2 casts per floor. | — | self | — | Main/Heart/Heart 1st 64px | Epic | 55 | Free healthcare. Limited plan. |

All spells: cast animation `Ranged_Magic_Spellcasting` 0.45 s, then 1.5 s cooldown. Charge VFX: orb at `handslot` bone, scale 0.10 m → 0.25 m with power.

### 2.12 Hero skills (`HeroSkillDef`, `ScriptableObjects/Skills/`)

Each hero has two skills. The player picks one at ability select and keeps it for the whole run.

Common rules:
- Trigger: `Horns` held 0.40 s. No energy cost.
- Cooldown starts when the effect ends (instant skills: on use). Toast `SkillReady` when ready.
- Skill damage is not raised by weapon boons and cannot crit unless the row says so. It counts as player damage for kills and drops.
- VFX: golden ring under the knight for the duration (instant skills: 0.5 s). SFX `SkillRally` for all skills.

| id | Name | Hero | Effect (exact) | Duration (s) | Cooldown (s) | Icon (Free Icon Pack) | Flavor |
|---|---|---|---|---|---|---|---|
| `rally_crank` | Rally Crank | Crank Knight | Weapon rate ×1.6, move speed ×1.2, dodge charges refilled instantly | 5.0 | 15 | Exclusive/Aura/Aura 1st 64px | Legs say no. Heart says go. |
| `iron_curtain` | Iron Curtain | Crank Knight | Blocks all damage from the front 120° arc; move speed ×0.7; attacks still work | 3.0 | 15 | Item/Shield/Shield 2nd 64px | Talk to the shield. |
| `bone_blender` | Bone Blender | Barbarian | Spin: 5 dmg every 0.5 s to all enemies within 2.6 m, knockback 1.0 m; other hand actions are blocked | 3.0 | 15 | Main/Rebirth and Auto Open/Rebirth 1st 64px | Smoothie time. |
| `big_stomp` | Big Stomp | Barbarian | 12 dmg to all enemies within 5.0 m, knockback 4.0 m, always staggers | Instant | 12 | Item/Shoe/Red Shoe 1st 64px | Downstairs has complained. |
| `free_refill` | Free Refill | Mage | Weapons and spells cost 0 energy; spell cooldown 1.5 → 0.5 s | 5.0 | 18 | Currency/Crystal/Crystal Blue 64px | Bottomless sparkles. |
| `static_field` | Static Field | Mage | Every 1.0 s (first at 0 s, 5 pulses) hits the 3 nearest enemies within 8.0 m for 5 dmg + Shock | 5.0 | 15 | Nature/Thunderstorm/Thunderstorm 1st 64px | Do not touch the wizard. |
| `arrow_forecast` | Arrow Forecast | Ranger | After 0.5 s, arrows rain on the aim target's position (no target: 8 m ahead): 4 dmg every 0.5 s, r 3.5 m, range 18 m | 2.0 | 15 | Item/Target/Target 1st 64px | Cloudy, chance of ouch. |
| `eagle_eye` | Eagle Eye | Ranger | Ranged weapon attacks always crit and pierce 1 extra enemy | 5.0 | 18 | Main/Star/Golden Star 1st 64px | Saw that. Shot that. |
| `smoke_break` | Smoke Break | Rogue | Enemies stop attacking and lose the knight as a target; the next weapon attack deals ×3 dmg and ends the effect. Bosses ignore it, but the ×3 still applies | 3.0 | 15 | Nature/Cloud/Cloud 2nd 64px | Back in five. |
| `knife_party` | Knife Party | Rogue | 12 knives in a full circle, 30° apart: 5 dmg each, 26 m/s, range 10 m | Instant | 12 | Item/Sword/Sword 1st 64px | Everyone is invited. |

All icons are already in the import list (§4.5).

### 2.13 Consumables (`ConsumableDef`, `ScriptableObjects/Consumables/`)

| id | Name | Effect | Icon | Price | Flavor |
|---|---|---|---|---|---|
| `c_red_potion` | Red Potion | +2 HP | Item/Potion/Red Potion 1st 64px | 15 | Tastes like cherry and courage. |
| `c_blue_potion` | Blue Potion | +80 energy | Item/Potion/Blue Potion 1st 64px | 15 | Liquid sparkles. Shake well. |
| `c_green_potion` | Green Potion | Armor to full +1 temporary pip (10 s) | Item/Potion/Green Potion 1st 64px | 15 | Smells like a forest's armour. |

Mesh for floor pickups: Dungeon / `bottle_A_labeled_brown` (red, tinted #FF453A), `bottle_B_green` (green), `bottle_C_brown` (blue, tinted #0A84FF), each 0.6× scale, bobbing 0.1 m at 1 Hz.

### 2.14 Enemy roster (`EnemyDef` assets, `ScriptableObjects/Enemies/`)

Changed in v1.3: the garrison is human. Models: `Art/Characters/Models/<id>.fbx` (§4.3). The ids keep their old names so saves, floors and tests stay
valid. HP is scaled per floor: F1 ×1.0, F2 ×1.15, F3 ×1.3 (rounded up). Damage is not scaled.

| id | Name | In hand (R / L) | HP | Walk / run (m/s) | Attacks: wind-up, reach, damage | Stagger thr. | Budget | Notes; drops gold / orb / none |
|---|---|---|---|---|---|---|---|---|
| `e_bonelet` | Levy | p_club | 22 | 1.4 / 3 | Slash 0.75 s, 1.7 m, 1; Overhead 0.8 s, 1.7 m, 1 | 12 | 1 | 60 / 25 / 15 |
| `e_rattle_guard` | Shieldman | p_axe / p_shield | 40 | 1.3 / 2.6 | Overhead 0.8 s, 1.9 m, 1; Slash 0.75 s, 1.9 m, 1; Sweep (heavy) 1.05 s, 2 m, 2 | 24 | 3 | blocks; 70 / 25 / 5 |
| `e_sneak_bones` | Cutthroat | w_twin_daggers / w_twin_daggers | 24 | 1.9 / 4.4 | Thrust 0.62 s, 2 m, 1; Slash 0.62 s, 1.4 m, 1 | 12 | 2 | 60 / 30 / 10 |
| `e_bone_archer` | Crossbowman | w_crossbow | 18 | 1.5 / 2.8 | Aims 0.85 s, bolt at 16 m/s, keeps 7-11 m. Wind-up 0.85 s, 1 dmg | 12 | 2 | 60 / 30 / 10 |
| `e_hex_skull` | Hexer | w_frost_staff | 22 | 1.3 / 2.4 | Three slow bolts after a 1.0 s chant. Wind-up 1 s, 1 dmg | 12 | 3 | 55 / 40 / 5 |
| `e_barrel_mimic` | Powder Carrier | — | 16 | 1.6 / 3.4 | Runs in, lights the keg, blows up after 1.1 s in radius 2.5 m. Wind-up 1.1 s, 2 dmg | 12 | 1 | 80 / 20 / 0 |
| `e_bone_brute` | Executioner | p_execaxe | 90 | 1.2 / 2.2 | Overhead (heavy) 1.2 s, 2.8 m, 2; Slash (heavy) 1.1 s, 2.7 m, 2; Sweep (heavy) 1.1 s, 2.6 m, 2 | 48 | 6 | elite; 100 / 0 / 0 |

Wind-ups are never shorter than 0.6 s (light) or 1.0 s (heavy), for champions too. The attacker turns with the player during the wind-up and fixes
its aim 0.18 s before the strike. A blocked attacker is open for its recovery + 0.4 s. Damage of at least the stagger threshold within 1.5 s
interrupts any wind-up. How they think: §2.23.

**Champion variant** (Champion rooms only): HP ×2.5, +1 dmg, wind-up ×0.9 (never under the floor above), feints twice as often, never backs off, warm gold tint, scale ×1.15, drops +10 gold guaranteed.

Max simultaneous enemies alive: 12.

### 2.15 Bosses (floor 3, one per run, chosen with `Rng.Stream.Layout`: 50 / 50)

**Boss A — Sir Rattlebones** (`b_rattlebones`): a knight in black plate with a greatsword, scale ×1.25. HP **300**. Speed 2.4. Immune to knockback
and Freeze. Every blow follows the melee rules (§2.21), so each has a right answer. **Opening:** after a miss, a block or a wall he takes ×1.5 damage
until he recovers.

| Blow | Wind-up (s) | Reach (m) | Dmg | | Blow | Wind-up (s) | Reach (m) | Dmg |
|---|---|---|---|---|---|---|---|---|
| Chop (overhead) | 0.75 | 2.7 | 1 | | Reap (low sweep, heavy) | 1.05 | 2.9 | 2 |
| Cut (slash) | 0.75 | 2.6 | 1 | | Cleave (slash, heavy) | 1.10 | 3.0 | 2 |
| Lunge (thrust) | 0.80 | 3.0 + 1.2 step | 1 | | Hammer (overhead, heavy) | 1.15 | 3.2 | 2 |

| Phase | HP | Loop |
|---|---|---|
| P1 | 100–60 % | Chop + Cut, Lunge; every third round **Charge**: 1.0 s wind-up, 9 m/s for 1.1 s, dmg 2; a wall stuns him 1.8 s |
| P2 | 60–25 % | Cut + Reap, Lunge + Cleave, Hammer; every fourth round Charge |
| P3 | 25–0 % | Chop + Cut + Reap, Cleave + Lunge, Cut + Hammer; speed ×1.3, wind-ups ×0.85 but never under 0.6 / 1.0 s |

Between rounds he waits about 1.1 s. Each new phase starts with a 1.5 s roar: he is invulnerable and pushes the player back 4 m (walls respected).

**Boss B — Chancellor Hexley** (`b_hexley`): a robed old chancellor with a fire staff, scale ×1.2. HP **240**. Speed 2.0 (teleports). Same immunities.

| Phase | HP range | Moves | Transition |
|---|---|---|---|
| P1 | 100–60 % | (1) **Tax Bolts**: 0.8 s telegraph, 5-bolt fan 50°, 11 m/s, dmg 1, ×3 volleys 0.5 s apart. (2) **Audit Teleport**: fades 0.5 s, reappears 8 m from player at a random free spot. (3) **Paper Trail**: 6 homing skulls 7 m/s, turn 90°/s, lifetime 4 s, dmg 1, destroyable (HP 2). | 60 %: roar, summons 2 Hex Skulls + 2 Bone Archers. |
| P2 | 60–25 % | Adds **Floor Fine**: 5 purple circles r 2.0 under/around player, explode after 1.2 s, dmg 2. Teleports every 6 s. | 25 %: roar, arena darkens (fog density 0.06), two **Hex Pylons** spawn (Halloween / post_skull, HP 25 each); while any pylon lives Hexley takes 50 % damage. |
| P3 | 25–0 % | Telegraphs ×0.8; **Bolt Spiral**: spins firing 1 bolt every 0.08 s for 3 s, 8 m/s, dmg 1. Alternates with P1 (1) and P2 Floor Fine. | HP 0 → death, relic drop. |

Boss HP bar: top-centre, 900 × 36, shows name and phase pips. Boss music per §5.10.

### 2.16 Boon pool (1-of-3 choice; `BoonDef`, `ScriptableObjects/Boons/`)

Choice rules: draw 3 distinct boons by weight from those not yet owned (stackable ones excepted); at least one Common if any remain; starter boon draw excludes Legendary. Rarity weights: Common 60, Rare 30, Legendary 10 (individual weights below are already per-rarity).

| id | Name | Rarity | Weight | Effect (exact) | Stack | Icon (Free Icon Pack) | Flavor |
|---|---|---|---|---|---|---|---|
| `b_thick_bones` | Thick Bones | Common | 10 | Max HP +1 and heal 1 | ×3 | Main/Heart/Heart 2nd 64px | Calcium-certified. |
| `b_iron_rig` | Iron Rig | Common | 10 | Max Armor +1 | ×3 | Item/Shield/Shield 2nd 64px | Bolted on extra shiny. |
| `b_big_tank` | Big Juice Tank | Common | 10 | Max Energy +40, refill energy | ×2 | Currency/Crystal/Crystal Blue 64px | More sparkles per sip. |
| `b_quick_calves` | Quick Calves | Common | 10 | Move speed ×1.10 | ×2 | Item/Shoe/Red Shoe 1st 64px | Leg day paid off. |
| `b_sharp_stuff` | Sharp Stuff | Common | 10 | Melee damage +2 | ×2 | Item/Sword/Sword 1st 64px | Sharpened with spite. |
| `b_steady_aim` | Steady Aim | Common | 10 | Ranged damage +1, projectile speed ×1.2 | ×2 | Item/Target/Target 1st 64px | Squint harder. |
| `b_magnet` | Coin Magnet | Common | 8 | Pickup magnet radius ×2.5, gold drops +1 | ×1 | Item/Magnet/Magnet 1st 64px | Money is attracted to you. |
| `b_second_wind` | Second Wind | Common | 8 | Dodge charges +1 | ×1 | Nature/Cloud/Cloud 2nd 64px | Whoosh, but more. |
| `b_spark_plug` | Spark Plug | Rare | 10 | Ranged weapon energy cost −1 (min 0) | ×1 | Main/Lighting/Lighting 1st 64px | Runs on vibes. |
| `b_crit_happens` | Crit Happens | Rare | 10 | Crit chance +15 % | ×1 | Item/Dice/Dice 1st 64px | Lucky rolls only. |
| `b_hot_hands` | Hot Hands | Rare | 10 | All your attacks apply Burn | ×1 | Main/Fire/Purple Fire 1st 64px | Do not high-five. |
| `b_cold_feet` | Cold Feet | Rare | 10 | Dodging leaves a frost puddle r 2.0 for 2 s that Chills | ×1 | Main/Fire 2/Green Fire 64px (tinted #64D2FF) | Chill exit strategy. |
| `b_quick_charge` | Quick Charge | Rare | 10 | Spell min charge 0.60 → 0.35 s, max charge 1.50 → 1.00 s | ×1 | Item/Clock/Clock 1st 64px | Instant noodles, but magic. |
| `b_vampire` | Snack Vampire | Rare | 8 | Every 25th kill heals 1 HP | ×1 | Main/Broken Heart/Broken Heart 1st 64px | Kills are snacks. |
| `b_armor_regen` | Fast Patch | Rare | 8 | Armor regen delay 2.5 → 1.5 s, interval 0.8 → 0.5 s | ×1 | Main/Upgrade/Green Upgrade 1st 64px | Duct tape speedrun. |
| `b_rally_plus` | Rally Plus | Rare | 6 | Hero skill cooldown ×0.67 (15 → 10 s) | ×1 | Exclusive/Aura/Blue Aura 1st 64px | Hype on tap. |
| `b_double_cast` | Echo Spell | Legendary | 10 | Spells cast twice (second cast 0.3 s later, 60 % damage) | ×1 | Item/Book/Purple Book 1st 64px | Say it again, louder. |
| `b_angel` | Angel Pedal | Legendary | 10 | Once per run: lethal damage instead sets HP to 2 and grants 2 s invulnerability | ×1 | Exclusive/Angel Heart/Angel Heart 1st 64px | Death, but politely declined. |
| `b_dual_wield` | Two Hands Two Swords | Legendary | 8 | Melee attacks also fire a Spark bolt (dmg 2) toward the target | ×1 | Player/Arm/Red Arm 1st 64px | Why choose? |
| `b_gold_rush` | Gold Rush | Legendary | 6 | Room clear bonus ×3; shop prices −25 % | ×1 | Item/Crown/Crown 1st 64px | Rich and bony. |

Boon card shows: icon 96 × 96, name (28 px), rarity label (Common = grey #98989D, Rare = blue #0A84FF, Legendary = gold #FFD60A), effect line, flavor line (italic).

### 2.17 Chest & shop loot tables

**Small chest** (Dungeon / `chest`, combat room clear 30 % chance, centre of room): one roll — gold 10–15 (45 %), 2 energy orbs ×4 (30 %), random potion (25 %).

**Weapon chest** (Dungeon / `chest`, Chest room, opens with pinch tap): one roll — weapon (65 %), spell (20 %), 2 potions of one random type (15 %). Weapon rarity on F1: Common 70 / Rare 27 / Epic 3; F2: 45 / 45 / 10; F3: 30 / 50 / 20. Never offers a weapon already held.

**Gold chest** (Dungeon / `chest_gold`, Champion room clear and Ambush event): weapon with rarity Rare 60 / Epic 40, plus 15 gold.

**Shop** (Shop room, 4 pedestals = Dungeon / `table_small` with item floating 1.0 m above, price label above). Shopkeeper NPC: Adventurers / Rogue_Hooded with `Idle_B` loop, quip on enter: "Bones in, goods out. No refunds." Slots:

| Slot | Content | Price |
|---|---|---|
| 1 | Weapon by floor rarity table above | Common 25 · Rare 45 · Epic 70 |
| 2 | Red Potion | 15 |
| 3 | Random potion (Blue 50 / Green 50) | 15 |
| 4 | Spell (50 %) or a random Common/Rare boon (50 %) | Spell 40 (Epic 55) · Boon 60 |

Purchase = pinch-hold 0.8 s while within 2.0 m. Each slot sells once.

### 2.18 Special (!) room event table (`SpecialEventDef`, `ScriptableObjects/Events/`)

One event per Special room, weighted draw with `Rng.Stream.Layout`; no event repeats within a run (if all used, uniform among all).

| id | Name | Weight | Centrepiece (assets) | Interaction | Exact effect | Flavor (shown on enter) |
|---|---|---|---|---|---|---|
| `ev_blood_altar` | Questionable Altar | 15 | Halloween / shrine_candles + Dungeon / candle_lit ×4 | Pinch tap | Pay 2 HP (cannot kill; disabled at ≤ 2 HP) → random boon (Rare 70 / Legendary 30) | "It wants a little bit of you." |
| `ev_fountain` | Healing Puddle | 15 | Dungeon / barrel_large_decorated ×1 + floor_tile_grate_open, blue point light | Pinch tap (once) | Heal 3 HP, armor full, energy full | "Smells fine. Probably fine." |
| `ev_dice` | Bone Dice | 15 | Board Game / D20 (×4 scale) on Dungeon / table_medium | Pinch tap (once) | Roll d20 (`Rng.Stream.Loot`): 1–5 lose 15 gold (min 0) · 6–14 gain 20 gold · 15–19 weapon (Rare) · 20 Legendary boon | "Feeling lucky, punk?" |
| `ev_weapon_rack` | Weapon Rack | 15 | Dungeon / shelves + sword_shield | Pinch-hold on one of 2 weapons | Choose 1 of 2 weapons (rarity Rare 60 / Epic 40); the other vanishes | "Free samples. Take one." |
| `ev_ambush` | Crypt Ambush | 15 | Halloween / coffin_decorated ×3, crypt | Entering locks doors | Champion fight: 1 champion Shieldman + budget 6 wave; reward gold chest | "Something is knocking. From inside." |
| `ev_lectern` | Spell Lectern | 13 | Adventurers / spellbook_open on Dungeon / table_small + candle_triple | Pinch-hold | Replace your spell with a random different spell (Rare 70 / Epic 30) | "Read me. Out loud. Badly." |
| `ev_presents` | Suspicious Presents | 12 | Holiday / present_A_red, present_B_green, present_C_blue | Pinch tap one (others vanish) | 3 boxes, shuffled: 25 gold · random potion ×2 · Barrel Buddy pops out (one champion Barrel Buddy) | "Which one is the mimic?" |

### 2.19 Economy & drops

| Source | Reward |
|---|---|
| Enemy kill — gold roll | 1 gold (70 %) or 2 gold (30 %) when the drop table rolls gold |
| Enemy kill — orb roll | 1 energy orb (+8) |
| Enemy kill — HP orb | Independent 3 % chance, +1 HP |
| Combat room clear | +5 gold, 30 % small chest |
| Champion room clear | +10 gold, gold chest |
| Expected gold per run | F1 ≈ 35, F2 ≈ 50, F3 ≈ 60 (enough for 1 Rare + 2 potions across the two shops) |

Gold coin mesh: Dungeon / `coin` (×1.5 scale, spinning 360°/s). Energy orb: procedural sphere r 0.12, emissive #0A84FF. HP orb: emissive #FF453A.

### 2.20 Heroes (`HeroDef`, `ScriptableObjects/Heroes/`)

| id | Name | Model (Adventurers) | HP | Armor | Energy | Active weapon | Secondary weapon | Spell | Skills (first = default) | Tagline |
|---|---|---|---|---|---|---|---|---|---|---|
| `h_knight` | Crank Knight | Knight | 6 | 4 | 180 | `w_rusty_sword` | `w_appr_wand` | `s_ember_burst` | `rally_crank`, `iron_curtain` | Good at everything. Ask anyone. |
| `h_barbarian` | Barbarian | Barbarian | 8 | 2 | 140 | `w_rusty_sword` | `w_throw_axes` | `s_ember_burst` | `bone_blender`, `big_stomp` | Armor is for people who miss. |
| `h_mage` | Mage | Mage | 4 | 3 | 240 | `w_appr_wand` | `w_rusty_sword` | `s_chain_zap` | `free_refill`, `static_field` | Glass cannon. Mostly glass. |
| `h_ranger` | Ranger | Ranger | 5 | 4 | 180 | `w_crossbow` | `w_rusty_sword` | `s_ember_burst` | `arrow_forecast`, `eagle_eye` | Would rather not be near you. |
| `h_rogue` | Rogue | Rogue | 5 | 3 | 160 | `w_twin_daggers` | `w_appr_wand` | `s_ember_burst` | `smoke_break`, `knife_party` | Was never here. |

Rules:
- Every hero starts with one melee and one ranged weapon, so both `Fist` and `Point` work fully. Starting weapons are Starter or Common only, so chests stay worth opening.
- Heroes differ only in the columns above. Speed, steering, dodges, regeneration and gestures are identical, so a player never has to relearn the body controls.
- Weapons are not locked to heroes: any hero can pick up any weapon, spell or potion.
- Boons add to the hero's own maximums (Barbarian with Thick Bones ×3 = 11 HP).
- Default hero on first launch: `h_knight`.

### 2.21 Melee rules (`LHAN.Combat.MeleeRules`)

One function decides every blow, for the player, soldiers and bosses alike: attack type + distance + what the target is doing → miss, hit, blocked or
guard broken. Nothing else (no random miss, no hidden dodge frames) changes the result.

| Attack | Space it covers | Duck | Jump | Side step | Dash back | Block (front) |
|---|---|---|---|---|---|---|
| **Overhead** (vertical) | Lane ±0.55 m, to its reach | hit | hit | **safe** | safe if out of reach | costs stamina |
| **Slash** (horizontal) | Arc ±75° | **safe** | hit | hit | **safe** | costs stamina |
| **Thrust** | Lane ±0.40 m, longest reach, lunges | hit | hit | **safe** | safe only if far | costs stamina |
| **Sweep** (low) | Arc ±80° | hit | **safe** | hit | **safe** | costs stamina |

- A dash protects against arrows and blasts for 0.30 s. **Against a blade it gives no immunity**: only being somewhere else helps.
- After taking damage the player cannot be hurt again for 0.5 s.
- Poses tell the types apart at a glance: overhead = weapon above the head, slash = drawn back at the shoulder, thrust = point forward with the hand
  at the hip, sweep = crouched with the weapon low.

### 2.22 Defence and stamina (`LHAN.Player.PlayerDefense`)

| Move | Keyboard | Body | Time | Stamina |
|---|---|---|---|---|
| Duck | X or left Ctrl (hold to stay down) | Quick head drop: 0.35 face heights within 0.25 s | 0.75 s | 8 |
| Jump | Space | Quick head rise, same limits | 0.62 s, feet clear 0.25 m for the middle part | 12 |
| Block | K, C or middle mouse (hold) | Both hands raised to the face, 0.10 s | while held | 22 per light blow, 40 per heavy |
| Dash | Q / E / Z | Head tilt, long blink, cadence burst (§2.5) | 0.25 s, 3.5 m | none, uses a dash charge |

Stamina: 100, the yellow bar. It comes back at 20 per second, 0.9 s after the last use and not while blocking. A blow the stamina cannot pay for breaks
the guard: full damage and 0.8 s stagger. Move speed: blocking ×0.55, ducking ×0.45, wind-up ×0.75, strike ×0.6, recovery ×0.8.

**Choosing the swing.** Mouse: left button = slash, wheel up = thrust, wheel down = overhead. Fist: raised above the eyes = overhead, low in front of the
belly (1.6 face heights under the face) = thrust, anywhere between = slash. The choice is made when the fist closes.

### 2.23 How enemies think (`LHAN.Combat.EnemyMind`)

The mind is plain code without a scene, seeded per enemy, so tests can watch it. It is **fair**: it knows only what it can see or hear, acts after its
own reaction time (0.25–0.40 s), never reads input, and every blow keeps its visible wind-up.

| Behaviour | Rule |
|---|---|
| Sight | 16 m, 65° to each side, blocked by walls and cover; within 2.5 m it notices you anyway |
| Hearing | Swings 9 m, shots 7 m, spells 14 m; goes to look at the place, not at you |
| Memory | Loses sight for 0.6 s → searches the last place it saw you, then around it. In a locked room shouts narrow the search every 5 s, so a fight never stalls |
| Taking turns | `AttackDirector`: at most **two** attack at the same time, powder carriers and archers included. After its attack an enemy rests 1.2 s, so others get a turn |
| Without a turn | Holds 1.3 m outside its reach and circles, which brings the group around your sides |
| Learning | `PlayerHabits` remembers your last 8 answers in this run. Always ducking invites overheads; always side-stepping invites slashes; always stepping back invites thrusts; always jumping invites overheads; always blocking invites heavy blows. Forgotten when a new run starts |
| Blocking | Shieldmen block 35 % of the swings they see, +15 % for each repeat of the same swing, at most 80 %. Others may hop back instead |
| Punishing | A swing that hits nobody is answered by the quickest attack in 75 % of cases, if there is a free turn |
| Feints | 12 % (Cutthroat 22 %, champions double): breaks off at 60 % of the wind-up and follows with a different attack. Never twice in a row |
| Fear | Common soldiers back off for 1.8–3 s once under 35 % health, and once when the last of three or more. Elites, champions and the Executioner never do |

### 2.24 Skins and starting weapons (`LHAN.Core.Loadout`, `SkinDef`)

After the start portal and before ability select the player arms: **any skin**, **one melee weapon** and **one ranged weapon**. Every skin and weapon is
open from the first launch and fits every hero. A skin changes only the model. Choosing another hero in the Hub resets all three to that hero's own
(§2.20). The choice is saved (`LHAN.Skin.v1`, `LHAN.Melee.v1`, `LHAN.Ranged.v1`); an id that no longer exists falls back to the hero's own. Heroes whose
first weapon is ranged (Mage, Ranger) start with the ranged one in hand.

| Skins | |
|---|---|
| Heroes | Crank Knight, Barbarian, Mage, Ranger, Rogue |
| Vietnamese fighters, **first pass** | Twenty-five skins from the Dinh, Ly, Tran, Le, Trinh and Nguyen sides and the Bau lords, in order of time. List, sources and guesses: `DOMESTIC_SKINS_SOURCES.md` |

Text stays English without diacritics (§0), so the names are written Ly, Tran, Trinh, Nguyen, Bau.

---

## 3. Procedural Level Generation (Soul Knight style)

### 3.1 Grid constants (`DungeonConstants`)

| Constant | Value | Why |
|---|---|---|
| `Tile` | 4.0 m | KayKit Dungeon `floor_tile_large` is 4 × 4 m; `wall` is 4 m wide, 4 m tall, 1 m thick (measured from glTF bounds). |
| `GridSize` | 9 × 9 cells | Enough for the longest main path (4 steps) in any direction from the centre. |
| `CellPitch` | 40 m | Distance between room centres. |
| `SpawnCell` | (4, 4) | World origin of the dungeon = centre of cell (4,4) at `DungeonRoot` position (0, 0, 0). Cell centre world pos = ((gx − 4) × 40, 0, (gz − 4) × 40). |
| Room sizes (interior, tiles) | Small 5×5 (20 m) · Normal 7×7 (28 m) · Boss 9×9 (36 m) | Odd so each door is on a tile centre. |
| Corridor | 1 tile wide (4 m), length = 40 − halfA − halfB → always a whole number of tiles (8, 12, 16 or 20 m) | |
| Wall height | 4 m (one `wall` module) | |
| Door width | 1 tile (wall_doorway module) | |

Room type → size: Spawn Small · Combat Normal · Champion Normal · Chest Small · Shop Small · Special Normal (Ambush needs space) · Portal Small · Boss Boss.

### 3.2 Floor recipes (`FloorRecipe` assets, `ScriptableObjects/Floors/`)

| Field | Floor 1 | Floor 2 | Floor 3 |
|---|---|---|---|
| Name | Bone Lobby | The Rattling Halls | Relic Penthouse |
| Required combat (main path) | 2 | 2 | 3 |
| Optional combat (branches) | 0–2 (uniform) | 1–2 | 0–1 |
| Of optionals, Champion chance each | 0 % | 35 % | 50 % |
| Loot room | Chest | Shop | Shop |
| Special (!) room | 1 | 1 | 1 |
| Exit | Portal | Portal | Boss |
| Waves per combat room | 2 | 2 | 2 |
| Wave budgets (fewer, longer fights since v1.3) | [4, 5] | [5, 7] | [6, 7] |
| Enemy pool (allowed ids) | bonelet, sneak_bones, bone_archer, barrel_mimic | + rattle_guard, hex_skull | + bone_brute (max 1 per wave) |
| Enemy HP scale | 1.0 | 1.15 | 1.3 |
| Floor tile variant mix | large 80 % / large_rocks 15 % / big_grate 5 % | 70 / 20 / 10 | 75 / 15 / 10 |
| Banner colour | `banner_patternA_red` | `banner_patternB_blue` | `banner_triple_yellow` |
| Fog colour / density | #0B0D12 / 0.030 | #0D0B12 / 0.035 | #120B0B / 0.040 |

Total rooms per floor: F1 6–8, F2 7–8, F3 8–9 (always ≥ 5).

### 3.3 `DungeonGraphGenerator` algorithm (exact)

```csharp
namespace LHAN.Dungeon
{
    public enum RoomType { Spawn, Combat, Champion, Chest, Shop, Special, Portal, Boss }
    public enum Dir { North = 0, East = 1, South = 2, West = 3 }   // +gz, +gx, −gz, −gx

    public sealed class RoomNode
    {
        public int Id;
        public RoomType Type;
        public Vector2Int Cell;
        public int Depth;                   // steps from spawn along the graph
        public bool OnMainPath;
        public readonly bool[] Door = new bool[4];   // indexed by Dir
        public string TemplateId;
        public int Rotation;                // 0, 90, 180, 270
        public bool Mirror;
        public string EventId;              // Special rooms only
    }

    public sealed class FloorPlan
    {
        public int Seed;
        public int FloorIndex;              // 1..3
        public List<RoomNode> Rooms;
        public List<(int a, int b)> Edges;
        public RoomNode Spawn, Exit;
    }

    public static class DungeonGraphGenerator
    {
        public const int MaxAttempts = 50;
        public static FloorPlan Generate(int runSeed, int floorIndex, FloorRecipe recipe);
    }
}
```

Steps (all random calls use `var rng = Rng.For(runSeed, floorIndex, RngStream.Layout, attempt)`):

1. **Spawn**: place `Spawn` at (4,4), depth 0.
2. **Main path**: `L = recipe.requiredCombat + 1`. `dir = rng.Next(4)`. For i in 1..L: candidate directions = {dir (weight 60), turn left (20), turn right (20)} excluding cells outside the grid, occupied cells, and cells that are 4-adjacent to any occupied cell other than the previous room (keeps the path from touching itself). Pick by weight; if none, the attempt fails. Rooms 1..L−1 are `Combat`; room L is `Portal` or `Boss`. Mark `OnMainPath`.
3. **Exit dead end**: the exit room must have exactly one occupied 4-neighbour (the previous room). Otherwise attempt fails.
4. **Side rooms list**: `[Loot, Special] + optionals` where each optional is `Champion` with recipe chance else `Combat`. Shuffle with `rng` (Fisher–Yates).
5. **Branches**: `B = clamp(ceil(sideCount / 2.0), 1, 3)`. Split the shuffled list into B consecutive chunks as evenly as possible (first chunks get the extra). For each chunk: choose a root = random main-path **Combat** room (not Spawn, not Exit) that has a free 4-neighbour not adjacent to the Exit; place the chunk's rooms as a chain, each step choosing a random free direction with the same "no touching" rule, except a chain room may touch the Spawn room. If a chunk cannot be placed after trying all roots, attempt fails.
6. **Rules check** (attempt fails if any): two Champion rooms adjacent in the graph; Special or Loot on the main path; total rooms < 5; any room outside the grid.
7. **Retry**: on failure `attempt++` and restart from step 1 (new derived rng). After `MaxAttempts`, use the **fallback plan**: straight line east (Spawn, Combat…, Exit), Loot north of the first combat, Special south of the first combat, optionals north of later combats.
8. **Doors**: `Door[d] = true` only for graph edges. Rooms that are grid-adjacent without an edge get solid walls.
9. **Depth**: BFS from Spawn.
10. **Templates**: per room, pick a template id from the type's list (§3.6) with `rng`, never the same Combat template twice in a row along the main path. Rotation = uniformly from {0, 90, 180, 270}, Mirror = `rng.Next(2) == 1`. Doors are on tile centres of edges, and templates keep door lanes clear, so every rotation/mirror is legal.
11. **Special event**: weighted draw per §2.18.

Determinism contract: `Generate(seed, f, recipe)` returns an identical plan (room ids, cells, types, templates, rotations, events) for identical inputs on every machine. Acceptance test P4.1 compares plan hashes for seeds 1..200.

### 3.4 Room assembly (`RoomBuilder`)

For a room of `N × N` tiles with centre `c` (world):
- Tile (i, j), i, j ∈ [0, N−1], centre = `c + ((i − (N−1)/2) × 4, 0, (j − (N−1)/2) × 4)`.
- **Floor**: one floor module per tile from the recipe mix, random Y rotation in 90° steps (floor tiles are square). Collider: one BoxCollider for the whole room floor (N×4, 0.2, N×4) at y −0.1, layer `Ground`.
- **Walls**: for each edge, N wall modules centred on each edge tile, offset 0.5 m outward (`wall` is 1 m thick, so its inner face sits exactly on the room edge). Edge middle tile index `m = (N−1)/2` uses: `wall_doorway` if `Door[d]`, else `wall`. Every 3rd non-door wall module (index 1 and N−2) uses `wall_cracked` (F2/F3: 30 % `wall_broken` instead of `wall_cracked`). Walls face inward (module +Z toward room centre). Layer `Wall`, one BoxCollider per module (4 × 4 × 1).
- **Corners**: `pillar` at each of the 4 outer corners (offset 0.5 m outward on both axes).
- **Torches**: `torch_mounted` on wall modules at index 1 and N−2 of each edge (skipping doors), 2.6 m high, with a Point Light child (colour #FF8A3D, intensity 6, range 9, shadows Off; flicker intensity ±15 % Perlin 3 Hz). Boss room: 2 additional Spot lights with soft shadows.
- **Banners**: recipe banner on the wall opposite the entry door at index m ± 2.
- **Corridors** (`CorridorBuilder`): straight between door tiles; each tile = floor module + `wall` on both long sides; a `torch_mounted` every 2 tiles on alternating sides. Corridors have no ceiling and no enemies.
- **Ceiling**: none. Camera never sees the sky because of fog + black skybox (§3.9).

**Door states** (`DoorController` on each `wall_doorway`; the module's child node `wall_doorway_door` is the door leaf):

| State | Visual | Collision | When |
|---|---|---|---|
| `Open` | Door leaf rotated 95° (open) over 0.4 s | Doorway passable | Default; room cleared; non-combat rooms. |
| `WaveLocked` | Door leaf closed (0°) + red rune quad (procedural texture) on both sides + `door_close` SFX | Box collider 4 × 4 × 0.3 enabled | While `RoomCombat` / `BossFight` / Ambush. |
| `Walled` | `wall` module used instead of `wall_doorway` | Wall collider | No graph edge on that side. |

Lock trigger: when the player is 2.5 m (3.0 m for boss) inside the interior from any door, measured from the room edge.

### 3.5 Room template grid & legend

Templates are 7×7 (Normal), 5×5 (Small) or 9×9 (Boss) ASCII grids stored in `RoomTemplate` assets (`ScriptableObjects/Rooms/`), field `string[] rows` (row 0 = north edge, top line). Each character = one 4 m tile. Content is placed at the tile centre unless noted.

| Char | Meaning | Asset(s) (Dungeon pack unless noted) | Collider / layer |
|---|---|---|---|
| `.` | Empty floor | — | — |
| `+` | Door lane (must stay empty) | — | — |
| `P` | Pillar | `pillar` | Capsule r 0.6, `Cover` |
| `p` | Decorated pillar | `pillar_decorated` | Capsule r 0.6, `Cover` |
| `B` | Barrel cluster | `barrel_large` + `barrel_small_stack` (offset 0.9 m) | Box 2 × 1.6 × 2, `Cover` |
| `X` | Explosive barrel (hp 4, explodes r 2.5, dmg 2 to all) | `keg_decorated` tinted #FF453A | Box 1.2³, `Cover` |
| `C` | Crates | `crates_stacked` | Box 2 × 2 × 2, `Cover` |
| `c` | Small crate | `box_small_decorated` | Box 1 × 1 × 1, `Cover` (low, projectiles pass over) |
| `T` | Long table (along template X; rotates with room) | `table_long_broken` | Box 3.6 × 1 × 1.2, `Cover` (low) |
| `R` | Rubble (low cover) | `rubble_large` | Box 2.4 × 0.8 × 2.4, `Cover` (low) |
| `W` | Low wall | `wall_half` | Box 4 × 2 × 1, `Cover` |
| `L` | Floor torch + light | `torch_lit` + Point Light (#FF8A3D, 5, range 7) | Capsule r 0.3, `Cover` |
| `G` | Grate (decor, walkable) | `floor_tile_big_grate` replaces the floor tile | — |
| `K` | Spike trap (1.0 s up / 2.0 s down, dmg 1) | `floor_tile_big_spikes` replaces the floor tile | Trigger |
| `S` | Enemy spawn point | — (`SpawnPoint` marker) | — |
| `@` | Room centrepiece anchor (chest, portal, altar, shop table row, boss start) | per room type | — |
| `$` | Shop pedestal | `table_small` | Box 1.2³ |
| `s` | Bones decor (no collision) | Halloween / `bone_A`, `bone_B`, `skull` random | — |

Validation (`RoomTemplateValidator`, editor + test): grid size matches room size; the 4 edge-middle tiles and the tile next to each are `+`; at least 6 `S` in combat templates; every `.`/`S`/`+`/`s`/`G`/`K` tile is 4-connected. `HUB1` is exempt from the door-lane and spawn rules (it has no doors). The small clear-chest (§2.17) spawns on the free tile (`.` or `s`) nearest the centre.

### 3.6 Room templates (complete list)

Normal combat (7×7), list `Combat`: C01–C08. Champion uses C01–C08 too, plus forced `L` replaced by `p`.

```
C01 Four Pillars      C02 Barrel Alley     C03 Crossroads       C04 Table Mess
. . . + . . .         B . . + . . B        . S . + . S .        T . . + . . T
. P S + S P .         . S . + . S .        S W . + . W S        . S . + . S .
. S . . . S .         . B S . S B .        . . . . . . .        . S c . c S .
+ + . . . + +         + + . s . + +        + + . R . + +        + + . . . + +
. S . . . S .         . B S . S B .        . . . . . . .        . S c . c S .
. P S + S P .         . S . + . S .        S W . + . W S        . S . + . S .
. . . + . . .         B . . + . . B        . S . + . S .        T . . + . . T

C05 Crypt Garden      C06 Pillar Ring      C07 Hot Floor        C08 Rubble Yard
L s . + . s L         . . S + S . .        . S . + . S .        R . . + . . R
s S . + . S s         . p . + . p .        S . K + K . S        . S . + . S .
. S R . R S .         S . . . . . S        . K . . . K .        . S C . R S .
+ + . . . + +         + + . X . + +        + + . . . + +        + + . . . + +
. S R . R S .         S . . . . . S        . K . . . K .        . S R . C S .
s S . + . S s         . p . + . p .        S . K + K . S        . S . + . S .
L s . + . s L         . . S + S . .        . S . + . S .        R . . + . . R
```

Small rooms (5×5):

```
SP1 Spawn (Hub reuse)  CH1 Chest            SH1 Shop             PO1 Portal
L . + . L              c . + . c            $ . + . $            L . + . L
. . + . .              . . + . .            . . + . .            . s + s .
+ + @ + +              + + @ + +            + + @ + +            + + @ + +
. . + . .              . . + . .            . . + . .            . s + s .
L . + . L              c . + . c            $ . + . $            L . + . L
```
- SP1 `@` = player spawn point, facing the first door.
- CH1 `@` = weapon chest.
- SH1: `$` = 4 pedestals (slots 1–4 clockwise from north-west), `@` = shopkeeper (Rogue_Hooded) standing 1.5 m north of centre.
- PO1 `@` = exit portal (§4.8 gap: built from a ring of 8 `candle_lit` r 1.6 m + procedural swirl disc r 1.4 m + Point Light #AF52DE intensity 8).

Special room (7×7), one template, centrepiece per event (§2.18):
```
SP7 Odd Room
L . . + . . L
. s . + . s .
. . . . . . .
+ + . @ . + +
. . . . . . .
. s . + . s .
L . . + . . L
```
Ambush adds 6 implicit spawn points at tiles (1,1) (5,1) (1,5) (5,5) (3,1) (3,5) (x, row).

Boss arena (9×9), `BOSS1`, the same for both bosses:
```
L . . . + . . . L
. P . . + . . P .
. . . . . . . . .
. . . S . S . . .
+ + . . @ . . + +
. . . S . S . . .
. . . . . . . . .
. P . . + . . P .
L . . . + . . . L
```
- `@` = boss start; boss faces the entry door. `S` = add-summon points. Spike tiles for Rattlebones P2 transition: tiles (2,2) (6,2) (2,6) (6,6).

Hub (`HUB1`, 7×7, not part of floors):
```
L . . . . . L
. N . . . N .
. . . . . . .
. . . @ . . .
. . . . . . .
. N . O . N .
L . . . . . L
```
`@` = player spawn, facing north. `O` = start portal (same build as PO1 `@`) at tile (3,5), 8 m south of the spawn; the player turns around (head yaw) and pedals in: a natural tutorial for steering + crank. `N` = the four heroes not being played (§3.10).

### 3.7 Transform rules

- Rotation `r` and mirror apply to template coordinates before placement: mirror flips columns (x → N−1−x), then rotate clockwise by r around the centre tile. Props rotate by the same angle; `T` tables and `W` walls keep their along-X orientation relative to the template.
- Door lanes are invariant under all 8 transforms (they are the edge middles), so doors never get blocked.
- Spawn points are transformed with the grid.
- Random prop jitter: ±0.3 m position, ±10° Y rotation for `B`, `C`, `c`, `R`, `s` only (`Rng.Stream.Decor`).

### 3.8 Waves & navigation

**`WaveDirector`** (per combat room):
1. For wave k, budget = recipe.waveBudgets[k]. Fill by repeatedly picking an enemy id uniformly from the floor pool whose budget cost ≤ remaining budget (Executioner max 1 per wave), until remaining = 0 or nothing fits.
2. Spawn points: the room's `S` tiles sorted by distance to player descending; use points ≥ 7 m from the player first; one enemy per point per wave; if more enemies than points, reuse farthest points with 1.2 m offsets.
3. Spawn telegraph: summoning circle decal (procedural, red, r 0.8) for 1.0 s, then enemy enters `Spawning`.
4. Next wave starts when alive ≤ 1 **or** 20 s after the current wave finished spawning, whichever is first. Final wave must be fully killed.
5. Room cleared when the last wave is fully dead.

**Flow field** (`RoomFlowField`): when a combat room is entered, bake a 1 m grid over the interior: blocked cells = overlap with `Cover` or `Wall` colliders (Physics.CheckBox 0.45 m half-extents). BFS distance field from the player cell, rebuilt every 0.25 s (≤ 36 × 36 = 1 296 cells, BFS < 0.2 ms). Enemies move toward the lowest neighbour (8-neighbourhood), blended with separation. No NavMesh package is used.

### 3.9 Atmosphere & rendering (Dark Souls mood)

| Setting | Value |
|---|---|
| Skybox | None; camera Clear = Solid Color #05060A |
| Ambient | Gradient: sky #1A1E2A, equator #121418, ground #08090B |
| Directional light | Colour #5A6B8C, intensity 0.25, rotation (50°, −30°, 0), soft shadows, shadow distance 45 m |
| Fog | Exponential squared, per-floor colour/density (§3.2) |
| URP Volume (global) | Tonemapping ACES; Bloom threshold 1.0, intensity 0.6, scatter 0.65; Vignette 0.32 smooth 0.4; Color Adjustments post-exposure −0.2, contrast +15, saturation −15; Film Grain type Thin1 intensity 0.15 |
| Materials | All KayKit meshes share their pack's atlas texture on URP/Lit (smoothness 0.15, metallic 0); emissive pickups use URP/Lit with emission |
| Render scale | URP asset render scale 0.8 on Retina; UI on Screen Space Overlay (native resolution) |
| Max additional lights per object | 8 |

Pipeline asset rule: the project's URP assets in `Assets/Settings/` are **never edited**. Every scene uses the project's active URP asset plus the LHAN Volume profile `Assets/LHAN/Settings/LHAN_Volume.asset`. For render scale 0.8, `GameRoot.Awake` stores `QualitySettings.renderPipeline`, assigns an in-memory `Instantiate` copy of the active `UniversalRenderPipelineAsset` with `renderScale = 0.8f`, and restores the original in `GameRoot.OnDestroy` (also on play-mode exit). Nothing is saved to disk.

### 3.10 Hub area (hero select)

- Lives in its own scene, `Hub.unity` (§5.1).
- Built from `HUB1` with the F1 materials and banners `banner_shield_red`.
- The player is always one of the 5 heroes (§2.20): the last one played, or the Crank Knight on first launch. The other 4 stand on the `N` tiles (`Idle_A`/`Idle_B`, facing the centre), in §2.20 table order.
- Within 2.0 m of a hero, the hero card (§6.6) and `HeroPrompt` appear:
  - **Pinch-hold 0.8 s** = play as that hero. The two swap: the player's model, stats and loadout change on the spot, and the previous hero appears on that `N` tile. Plays `UiConfirm`; the new hero plays `Cheering` once.
  - **Pinch tap** = speech bubble (`panel_parchment_clean`) with one random line:
    - Crank Knight: "I was here first. Technically." / "Pedals are just stairs that gave up."
    - Barbarian: "Pedal harder. Then pedal more." / "I bench-pressed a skeleton once."
    - Mage: "Open palm, hold, release. Magic is just patience." / "Point to shoot. Pointing is rude, but effective."
    - Ranger: "Tilt your head to dodge. Like a pigeon." / "Look at what you want to hit. Eyes are aim."
    - Rogue: "Shops take gold. Skeletons drop gold. Circle of life." / "Thumbs up drinks a potion. Very positive."
- Start portal at `O`. Entering it: `HubPrompt` + pinch-hold 0.8 s → Ability select. A player happy with their hero can go straight there.
- Hub shows a stone plaque (Halloween / `plaque_candles`) with best time and win count (world-space TMP text).

---

## 4. Asset-to-Unity Mapping

### 4.1 Import policy (repo size, licences, `.gitignore`)

| Group | Licence (from the pack's own file) | Imported to | In git? | How code references it |
|---|---|---|---|---|
| KayKit packs (Dungeon, Adventurers, Skeletons, Fantasy Weapons, Character Animations, Halloween, Holiday, Board Game, Resource, Forest, Block, City) | CC0 | `Assets/LHAN/Imported/Models/<Pack>/` (only the files listed in §4.3–4.4) | **Yes** (≈ 25 MB) | Normal GUID references from prefabs. |
| Classic Dark Fantasy RPG UI Kit | CC0 1.0 (fonts: SIL OFL 1.1) | `Assets/LHAN/Resources/LHAN/UI/`, `Assets/LHAN/Art/UI/` | Yes | `Resources.Load` by name (§4.6) |
| Free Icon Pack v3.1 (Basic) | Use allowed; no resale; no derivative packs | `Assets/LHAN/Imported/Resources/LHAN/Icons/` | **No** | `Resources.Load<Sprite>(AssetKeys.Icon(...))`. |
| Yet Another Free Music Pack | Free download, credit Clement Panchout | `Assets/LHAN/Imported/Resources/LHAN/Music/` as `.ogg` | **No** | `Resources.Load<AudioClip>(AssetKeys.Music.*)`. |
| Universal Animation Library 1 & 2 | (Quaternius, standard licence) | **Not imported** | — | Different skeleton (UAL mannequin) from KayKit `Rig_Medium`; every needed clip exists in KayKit (§4.4). |

Rules:
1. `Assets/LHAN/.gitignore` (new file, inside the LHAN workspace) contains exactly:
   ```
   /Imported/Resources/
   /Imported/Resources.meta
   /Native~/LHANVision/.build/
   ```
2. Nothing in a committed asset (scene, prefab, ScriptableObject) may reference an asset under `Imported/Resources/` by GUID. Those are loaded at runtime by string key, so a fresh clone works after one menu click.
3. Importer: menu **LHAN ▸ Assets ▸ Import From itch-assets** (`LHAN.EditorTools.ItchImporter`). It reads `Assets/LHAN/Editor/Import/ImportManifest.json`; copy the licensed source archives and the extracted music folders to `Library/LHANSourcePacks` using the relative paths in the manifest (source packs are not committed). The manifest has zip `groups` and loose/individual `items`; zip entries are extracted with `System.IO.Compression.ZipFile`. WAVs are converted with `/opt/homebrew/bin/ffmpeg -y -i <wav> -c:a libvorbis -q:a 5 -ar 44100 <ogg>` (a missing executable produces a dialog with "Install ffmpeg: brew install ffmpeg"). It refreshes the AssetDatabase and stores source size/mtime stamps in `Library/LHANImportState.json`; unchanged inputs are skipped on rerun. The current manifest enumerates 203 input files; the log reports changed inputs, failures, and skipped inputs (`Imported 0 files` on a no-change rerun).
4. Import settings are applied by `LHAN.EditorTools.LHANImportPostprocessor` (an `AssetPostprocessor`) by path, never by hand:

| Path rule | Settings |
|---|---|
| `Imported/Models/**/*.fbx` | Scale factor 1, Convert Units on, Read/Write off, Import Cameras/Lights off, Materials: *Import via MaterialDescription*, then remapped to the pack's shared URP/Lit material (`Imported/Models/<Pack>/<Pack>_Mat.mat`) by `OnPostprocessMaterial`/`OnAssignMaterialModel`. |
| `Imported/Models/Characters/*.fbx` and `Imported/Models/Animations/*.fbx` | Rig: **Generic**, Avatar: *Create From This Model* for `Knight.fbx`; every other character and animation FBX: *Copy From Other Avatar* = Knight avatar. Root node `root`. Animation: Import on for `Animations/*`, off for characters. Loop Time on for clips whose name contains `Idle`, `Walking`, `Running`, `Blocking`, `Spellcasting`, `Sneaking`, `Crouching`, `Aiming`, `Shooting` (continuous). Root motion off (Bake Into Pose for all). |
| `Imported/Models/**/*.png` (pack atlases) | Texture type Default, sRGB, Filter **Bilinear**, mipmaps on, max size 1024, compression High Quality. |
| `Imported/Resources/LHAN/Icons/**/*.png` | Sprite Single, PPU 64, Filter Bilinear, Compression None, Mipmaps off. |
| `Imported/Resources/LHAN/Music/*.ogg` | Load Type **Streaming**, Compression Vorbis quality 70, Load In Background on, Force Mono off. |
| `Art/Icons/Weapons/*.png` (baked) | Sprite Single, PPU 128, Bilinear, Compression None. |

### 4.2 Pack audit (all 16 itch.io collection items)

| # | Folder / file | Role in Relic Run | Imported? |
|---|---|---|---|
| 1 | `yet-another-free-music-pack/` (51 WAV + 2 zip) | All music (§4.7). `2018 ... Shooting on Sight (3 Layers).zip` → floor-1 explore/combat layers. `Free Music Pack (1-50).zip` = re-labelled duplicates of the loose WAVs → not imported. | 15 tracks |
| 2 | `block-bits/KayKit_BlockBits_1.0_FREE.zip` | Not used: voxel block style clashes with the dungeon tiles. | No |
| 3 | `holiday-bits/KayKit_Holiday_Bits_1.0_FREE.zip` | `present_A_red`, `present_B_green`, `present_C_blue` for the Suspicious Presents event. | 3 files + texture |
| 4 | `halloween-bits/KayKit_HalloweenBits_1.0_FREE.zip` | Bones, skulls, coffins, crypt, shrine, graves, lanterns, plaque, post_skull (decor + events + Hexley pylons). | 17 files + texture |
| 5 | `free-icon-pack/Free Icon Pack v3.1 (Basic).zip` | HUD/minimap/boon/spell/consumable icons (64 px variants, §4.5). | 52 PNGs |
| 6 | `city-builder-bits/KayKit_City_Builder_Bits_1.0_FREE.zip` | Modern city props — off-theme. | No |
| 7 | `board-game-bits/KayKit_BoardGameBits_1.0_FREE.zip` | `D20` for the Bone Dice event. | 1 file + texture |
| 8 | `kaykit-skeletons/KayKit_Skeletons_1.1_FREE.zip` | All enemies and bosses (4 characters) + enemy weapons/shields. | 4 characters + 7 props + texture |
| 9 | `fantasy-weapons-bits/KayKit_FantasyWeaponsBits_1.0_FREE.zip` | Player weapons (§2.10). | 7 files + texture |
| 10 | `resource-bits/KayKit_ResourceBits_1.0_FREE.zip` | `Gold_Nuggets` as gold-chest burst decor, `Stone_Chunks_Small` as rubble debris on boss slam. | 2 files + texture |
| 11 | `kaykit-forest/KayKit_Forest_Nature_Pack_1.0_FREE.zip` | Not used: outdoor nature style clashes with the dungeon. | No |
| 12 | `kaykit-adventurers/KayKit_Adventurers_2.0_FREE.zip` | Playable heroes (Knight, Barbarian, Mage, Ranger, Rogue), shopkeeper (Rogue_Hooded), player weapons. | 6 characters + 8 props + textures |
| 13 | `kaykit-dungeon-pack/KayKit_Dungeon_Pack_1.1_FREE.zip` | Every room tile, wall, door, prop, chest, coin, torch, banner. | 43 files + texture |
| 14 | `kaykit-character-animations/KayKit_Character_Animations_1.1.zip` | All `Rig_Medium` clip FBX (8 sets). `Rig_Large` sets not used (no Large characters in the free packs). Mannequins not used. | 8 files |
| 15 | `universal-animation-library-2/...zip` | Not used (different skeleton). | No |
| 16 | `universal-animation-library/...zip` | Not used (different skeleton). | No |
| 17 | `Classic Dark Fantasy RPG UI Kit.zip` | Whole game UI skin and fonts (§4.6). | 60 sprites, 3 fonts |

(Rows 2, 6, 11: the decision is final — **not used**. Their only candidate uses are cosmetic and off-style.)

### 4.3 Model mapping (zip entry → Unity path → use)

**People (v1.3).** Every hero, enemy, boss and the shopkeeper is a human of normal proportions (about 7.5 heads tall), all on one 65-bone skeleton with a
Humanoid avatar. KayKit characters and skeletons are no longer used by any game prefab; the KayKit rows below apply to **props only**.

| Step | Where |
|---|---|
| Sources (CC0, Quaternius): Universal Base Characters, Modular Character Outfits - Fantasy, hair | `itch-assets/` (git-ignored) |
| Recipes: outfit parts + armour, robes and hats grown or lathed from the body | `ArtSource/Characters/charlib.py`, `make_characters.py`, `make_vietnam.py` |
| Weapons and shields (original) | `ArtSource/Characters/make_weapons.py` |
| Material patterns: cloth, leather, metal, mail, scale, lamellar, fur, wicker, wood (original) | `ArtSource/Characters/make_patterns.py` |
| Exports | `Art/Characters/{Models,Weapons,Animations,Textures}` |
| Import: avatars, URP materials from material names, weapon sockets | **LHAN ▸ Build ▸ Import Characters** (`CharacterFactory`), part of Rebuild Prefabs |

The PSX Characters Sampler was tried on paper and left out: 256 px PS1 textures clash with these models.

Source root inside each zip is the `fbx(unity)` folder where it exists (pre-scaled for Unity); characters come from `Characters/fbx` (Adventurers) and `characters/fbx` (Skeletons); clips from `Animations/fbx/Rig_Medium`. Each pack's atlas PNG is imported next to its meshes.

**Dungeon** (`KayKit_Dungeon_Pack_1.1_FREE/Assets/fbx(unity)/` → `Imported/Models/Dungeon/`), atlas `dungeon_texture.png`:

| Files | Use |
|---|---|
| `floor_tile_large`, `floor_tile_large_rocks`, `floor_tile_big_grate`, `floor_tile_big_grate_open`, `floor_tile_big_spikes` | Room/corridor floors, grates, spike traps. (Importer asserts 4 × 4 m bounds for all five; any that fails is dropped from the floor mix and logged.) |
| `wall`, `wall_doorway`, `wall_cracked`, `wall_broken`, `wall_half`, `pillar`, `pillar_decorated` | Walls, doors, low walls, corners, pillars. |
| `torch_mounted`, `torch_lit`, `candle_lit`, `candle_triple`, `candle_thin_lit` | Lights and portal ring. |
| `banner_patternA_red`, `banner_patternB_blue`, `banner_triple_yellow`, `banner_shield_red` | Floor banners / Hub. |
| `barrel_large`, `barrel_large_decorated`, `barrel_small_stack`, `keg_decorated`, `crates_stacked`, `box_small_decorated`, `rubble_large`, `rubble_half` | Cover props, Barrel Buddy, explosive keg. |
| `table_long_broken`, `table_medium`, `table_small`, `shelves`, `sword_shield` | Cover, events, shop pedestals. |
| `chest`, `chest_gold`, `coin`, `coin_stack_small` | Loot. |
| `bottle_A_labeled_brown`, `bottle_B_green`, `bottle_C_brown` | Potion pickups. |
| `stairs` | Hub decor (behind the start portal). |
| `floor_tile_grate_open` | Healing Puddle event floor. |

**Adventurers** (`Characters/fbx/` → `Imported/Models/Characters/`; `Assets/fbx(unity)/` → `Imported/Models/Adventurers/`), atlases `knight_texture.png`, `barbarian_texture.png`, `mage_texture.png`, `ranger_texture.png`, `rogue_texture.png`:

| Files | Use |
|---|---|
| `Knight.fbx` | Hero `h_knight` (default player). Meshes: Knight_Body, Knight_Head, Knight_Helmet, Knight_HelmetVisor, Knight_Cape, Knight_ArmLeft/Right, Knight_LegLeft/Right. |
| `Barbarian.fbx`, `Mage.fbx`, `Ranger.fbx`, `Rogue.fbx` | Heroes `h_barbarian`, `h_mage`, `h_ranger`, `h_rogue` (player model, and standing in the Hub). |
| `Rogue_Hooded.fbx` | Shopkeeper. |
| `sword_1handed`, `axe_2handed`, `axe_1handed`, `wand`, `crossbow_1handed`, `spellbook_open`, `sword_2handed`, `shield_round_color` | Player weapons; boss A sword; the knight's back shield (decor on `chest` bone). |

**Skeletons** (`characters/fbx/` → `Imported/Models/Characters/`; `assets/fbx(unity)/` → `Imported/Models/Skeletons/`), atlas `skeleton_texture.png`:

| Files | Use |
|---|---|
| `Skeleton_Minion`, `Skeleton_Warrior`, `Skeleton_Rogue`, `Skeleton_Mage` | Enemies & bosses (§2.14–2.15). |
| `Skeleton_Axe`, `Skeleton_Blade`, `Skeleton_Crossbow`, `Skeleton_Staff`, `Skeleton_Shield_Large_A`, `Skeleton_Shield_Large_B`, `Skeleton_Arrow` | Enemy weapons, archer bolt mesh. |

**Fantasy Weapons** (`Assets/fbx(unity)/` → `Imported/Models/FantasyWeapons/`), atlas `weapons_bits_texture.png`: `dagger_A`, `hammer_B`, `halberd`, `bow_A_withString`, `staff_A`, `staff_B`, `arrow_A` (longbow arrow).

**Halloween** (`Assets/fbx(unity)/` → `Imported/Models/Halloween/`), atlas `halloweenbits_texture.png`: `bone_A`, `bone_B`, `skull`, `skull_candle`, `ribcage`, `coffin`, `coffin_decorated`, `crypt`, `shrine_candles`, `gravestone`, `grave_A`, `lantern_standing`, `lantern_hanging`, `plaque_candles`, `post_skull`, `candle_melted`, `pumpkin_orange_jackolantern` (Hub easter egg on one `L` tile).

**Holiday** (`Assets/fbx(unity)/` → `Imported/Models/Holiday/`): `present_A_red`, `present_B_green`, `present_C_blue`. **Board Game** (`Assets/fbx(unity)/` → `Imported/Models/BoardGame/`): `D20`. **Resource** (`Assets/fbx(unity)/` → `Imported/Models/Resource/`): `Gold_Nuggets`, `Stone_Chunks_Small`.

**Prefabs** (built by **LHAN ▸ Build ▸ Rebuild Prefabs**, `PrefabFactory`, into `Assets/LHAN/Prefabs/`): `Player/CrankKnight.prefab` (all player logic, model in child `Model`), `Heroes/<id>.prefab` (5, model only: swapped into `Model`, and used for the Hub heroes), `Enemies/<id>.prefab` (7), `Bosses/<id>.prefab` (2), `Weapons/<id>.prefab` (12, world pickups + held versions), `Props/<template char>.prefab` (one per legend char), `Rooms/Tiles/{Floor,Wall,Doorway,Pillar,Torch}.prefab`, `Pickups/{Coin,EnergyOrb,HpOrb,Potion_<id>}.prefab`, `Interactables/{Chest,GoldChest,Portal,ShopPedestal,EventAltar...}.prefab`, `NPC/<name>.prefab`.

**Clothes.** `ClothRigBuilder` (editor) finishes every character when its prefab is built: it sorts the separate pieces of the model from the skin outwards around the Under every domestic outfit lies a thin lining where the body was cut away, and a flat ring closes the top of each skirt, so no gap shows an empty shell. `CharacterSheet.Holes` measures this and `ClothTests` fails above 0.6 percent. The `LHAN/Build` commands are disabled during Play.
torso and each limb, moves each layer 6 mm clear of the one beneath, drops inner faces nobody can see, and skins skirts, sashes and capes to rings of cloth bones.
`ClothChains` moves those bones with gravity and lag, and keeps them outside the legs and above the floor. All layers of a skirt share the bones, so they cannot cross.
The finished meshes are in `Art/Characters/ClothMeshes`. *LHAN ▸ Build ▸ Rebuild Prefabs* makes them again.

### 4.4 Animation mapping (Humanoid, one controller for every fighter)

`Fighter.controller` is built by `HumanAnimatorFactory`; `FighterAnimator` enters its states by name and stretches each clip to the time the design
gives it, so what the player sees is what the rules use.

| Layer | State | Clip | Source |
|---|---|---|---|
| Base | `Guard_1H`, `Guard_2H`: 2D blend on `MoveX`, `MoveZ` (m/s) | Guard, Step_F/B/L/R at 1.4, Jog at 3.6, Sprint at 6.2 | Own; Jog and Sprint: UAL |
| Base | `Relaxed` (Hub): 1D blend | Idle, Walk, Jog, Sprint | UAL |
| Both | `<Slash, Overhead, Thrust, Sweep>_<1H, 2H>_<Windup, Strike, Recover>` | One 60-frame clip per attack and grip, cut at frames 24 and 36 | Own |
| Both | Block, BlockHit, Duck (1H, 2H), Dash_L/R/B/F, Jump, Stagger, Bow | same | Own |
| Both | Hurt, Death, Spawn, Roar, Cast, Cast_Hold, Cast_Raise, Throw, Shoot, Aim, Drink, Interact | Hit_Chest, Death01, LayToIdle, Yes, Spell_Simple_*, OverhandThrow, Pistol_* | UAL |

Own clips: `ArtSource/Characters/make_combat_anims.py`. UAL = Quaternius Universal Animation Library 1 and 2 (CC0), trimmed by `trim_library.py`.
The `Upper` layer (humanoid mask: body, head, arms) plays the same states over walking legs. `HubPerson.controller` serves the Hub and the shopkeeper.

### 4.5 Icon mapping (Free Icon Pack → `Imported/Resources/LHAN/Icons/<Category>/<File>`)

Only the 64 px PNGs named in this document are imported (52 files, all verified present in the zip). Key = `Category/Folder/File` without `.png`.

| Use | Icon file (folder `…/64px/` or `…/64w/`) |
|---|---|
| Minimap: Spawn | Main/House/Green House 1st 64px |
| Minimap: Combat | Item/Sword/Sword White 64px |
| Minimap: Champion | Item/Crown/Crown 1st 64px |
| Minimap: Chest | Item/Chest/Chest 1st 64px |
| Minimap: Shop | Main/Shopping Bag/Golden Shopping Bag 1st 64px |
| Minimap: Special (!) | UI/Exclamation Mark/Exclamation Mark 1st 64px |
| Minimap: Portal | Item/Teleporter/Teleporter 1st 64px |
| Minimap: Boss | Player/Skull/Skull 1st 64px |
| Minimap: player marker | Item/Location Pin/Location Pin 1st 64px |
| HUD gold | Currency/Coin/Golden Coin 1st 64px |
| HUD energy | Currency/Crystal/Crystal Blue 64px |
| HUD armor | Item/Shield/Shield 1st 64px |
| HUD skill | the picked skill's icon (§2.12) |
| HUD crank | Main/Wheel/Wheel 1st 64px |
| Locked door toast | Item/Lock/Lock 1st 64px |
| Run end: victory | Item/Trophy/Golden Trophy 1st 64px |
| Run end: death | Player/RIP/RIP 1st 64px |
| Run end: stats | Item/Medal/Golden Medal 1st 64px |
| Pause: settings | Main/Settings/Settings 1 1st 64px |
| Pause: recalibrate | Main/Rebirth and Auto Open/Rebirth 1st 64px |
| Hand pose chip: lost | UI/Question Mark/Question Mark 1st 64px |
| Spells, skills, consumables, boons | as named in §2.11, §2.12, §2.13, §2.16 |
| Key prompt (pinch) | Item/Key/Golden Key 1st 64px |
| Toast: upgrade | Main/Upgrade/Golden Upgrade 1st 64px |
| Toast: thunder (Chain Zap ready) | Nature/Thunderstorm/Thunderstorm 1st 64px |
| Hub plaque | Main/Star/Golden Star 1st 64px |
| Lucky / dice event | Item/Lucky Block/Lucky Block 1st 64px |

The exact import list is the union of every icon key in this document; `ItchImporter` builds it from `AssetKeys.AllIconKeys` (a `static readonly string[]` in `AssetKeys.cs`) and fails if any key is missing in the zip.

### 4.6 Classic Dark Fantasy RPG UI Kit

Changed in v1.3: this kit replaces Sprout Lands on every screen. By amompharetus (itch.io). Graphics CC0 1.0; the bundled fonts Cinzel and
Crimson Text are SIL OFL 1.1. Both may be committed and sold with the game.

| What | Where |
|---|---|
| Sprites in use (panels, buttons, slots, bars, minimap frame and markers) | `Resources/LHAN/UI/*.png`, loaded by file name with `UiTheme.Sprite("panel_stone_ornate")` |
| Nine-slice borders | `Art/UI/nine_slice_margins.json`, straight from the kit; `UiKitImporter` applies them (kit order left, top, right, bottom) |
| Fonts | `Art/UI/Fonts/`; `UiKitImporter` bakes `LHAN_Title SDF` (Cinzel) and `LHAN_Body SDF` (Crimson Text SemiBold) into `Resources/LHAN/UIFonts/` |
| Hero crests, worn-edged bars, armour pip, disc, ring | Original art drawn by `ArtSource/UI/make_hud_art.py`, because the kit has none |

Import settings: Sprite, PPU 100, bilinear, uncompressed, full-rect mesh. The old Sprout files stay in `Legacy/` and `Imported/`, unused.

### 4.7 Music (all 51 loose WAVs + the 3-layer zip)

Durations measured from WAV headers (all 44.1 kHz stereo). Imported tracks are converted to OGG and renamed to the **Key**.

| WAV | Length | Role | Key (`AssetKeys.Music`) |
|---|---|---|---|
| 16-Bit Beat Em All _Clement Panchout.wav | 57.8 s | — | — |
| 16-Bit RGP Music Ice Lands _Clement Panchout.wav | 64.0 s | — | — |
| 16-Bit Sim Strategy Hospital _Clement Panchout.wav | 52.8 s | — | — |
| 2014 07_ … Partycles OST_ Cheerful Title Screen.wav | 82.3 s | — | — |
| 2014 07_ … Partycles OST_ The Chillout Factory.wav | 123.4 s | — | — |
| 2016_ Clement Panchout_ Life is full of Joy.wav | 79.1 s | — | — |
| 2017 12_ … Omno (Demo)_ Contemplative.wav | 170.2 s | — | — |
| 2019 09_ … Shadowl OST_ Shadowl.wav | 114.0 s | — | — |
| 2023 _ Clement Panchout - Unrecord.wav | 82.9 s | — | — |
| 2025 03 _ … 16 Bit GEN Death metalwav.wav | 61.7 s | Boss A (Sir Rattlebones) loop | `Music_Boss_Rattlebones` |
| Clement Panchout (Feat Katcho)_ Desert_ 2002.wav | 199.7 s | — | — |
| Clement Panchout (feat Katcho)_ Gothic Picture_ 2002.wav | 184.3 s | Floor 2 explore | `Music_F2_Explore` |
| Clement Panchout - Sweet 70s.wav | 115.2 s | Shop room | `Music_Shop` |
| Clement Panchout _ 2022 _ By the river.wav | 68.6 s | — | — |
| Clement Panchout _ 2024 _ A look at what has been lost.wav | 180.8 s | — | — |
| Clement Panchout _ 80s Zombies Movie _ 2018.wav | 64.0 s | — | — |
| Clement Panchout _ Another Light (Intro).wav | 29.1 s | — | — |
| Clement Panchout _ Danse Contemporaine.wav | 82.3 s | — | — |
| Clement Panchout _ Dark _ 2004.wav | 48.0 s | Death screen loop | `Music_Death` |
| Clement Panchout _ Fluttering in the Sun _ (The GodMOTHer).wav | 132.9 s | — | — |
| Clement Panchout _ I want to believe _ 2004.wav | 100.8 s | — | — |
| Clement Panchout _ Jelly Blob _ 2017.wav | 66.0 s | — | — |
| Clement Panchout _ Journey _ 2017.wav | 56.6 s | — | — |
| Clement Panchout _ LJ_Tel_Breakbeat.wav | 101.7 s | — | — |
| Clement Panchout _ LJ_Tel_DnB.wav | 112.9 s | — | — |
| Clement Panchout _ LJ_Tel_HipHop.wav | 112.9 s | — | — |
| Clement Panchout _ MW FUP _ Chaotic Boss.wav | 89.1 s | Boss B (Chancellor Hexley) loop | `Music_Boss_Hexley` |
| Clement Panchout _ Revenge.wav | 96.0 s | — | — |
| Clement Panchout _ Round Glasses _ 2016.wav | 61.3 s | Hub loop | `Music_Hub` |
| Clement Panchout _ The Rite.wav | 120.0 s | — | — |
| Clement Panchout _ The Sicko Gecko.wav | 132.9 s | — | — |
| Clement Panchout _ The Young Priest.wav | 48.0 s | Special (!) room | `Music_Special` |
| Clement Panchout _ There is no 7th floor.wav | 96.0 s | — | — |
| Clement Panchout _ Unsettling victory _ 2019.wav | 24.0 s | Victory sting (one-shot) | `Sting_Victory` |
| Clement Panchout _ Violence.wav | 52.5 s | Floor 3 combat | `Music_F3_Combat` |
| Clement Panchout_ A new dawn, the traveler LOOP.wav | 112.0 s | — | — |
| Clement Panchout_ A sticky encounter LOOP.wav | 30.0 s | Boon choice screen loop | `Music_Boon` |
| Clement Panchout_ Best Party Ever _ 2019.wav | 84.7 s | Victory screen loop (after sting) | `Music_Victory` |
| Clement Panchout_ Cultic.wav | 80.0 s | Floor 2 combat | `Music_F2_Combat` |
| Clement Panchout_ Forest Of A Thousand Masks.wav | 158.9 s | — | — |
| Clement Panchout_ Kick Me Harder_ 2001.wav | 253.5 s | — | — |
| Clement Panchout_ Shadows.wav | 103.2 s | — | — |
| Clement Panchout_ Union of the Damned.wav | 136.9 s | — | — |
| Clement Panchout_ Village_ 2002.wav | 204.8 s | — | — |
| Modern _ Eastern _ Arabian Princess _ Clement Panchout 2019.wav | 96.0 s | — | — |
| Retro_ Spooky Soundscape_ The Whispering Shadows Dungeon _Clement Panchout 2016.wav | 106.6 s | Floor 3 explore | `Music_F3_Explore` |
| Space Horror Boss Music _Clement Panchout.wav | 54.9 s | — | — |
| Space Horror InGame Music (Exploration) _Clement Panchout.wav | 192.0 s | — | — |
| Space Horror InGame Music (Tense) _Clement Panchout.wav | 192.0 s | — | — |
| Time Flies _Clement Panchout _2016.wav | 100.8 s | — | — |
| [CINEMATIC Peaceful In-Space] Another World.wav | 192.0 s | — | — |
| zip `2018 … Shooting on Sight (3 Layers).zip` → `… PRE FIGHT LOOP.wav` | — | Floor 1 explore (layer A) | `Music_F1_Explore` |
| zip `2018 … Shooting on Sight (3 Layers).zip` → `… FIGHT LOOP.wav` | — | Floor 1 combat (layer B, beat-synced to A) | `Music_F1_Combat` |
| zip `2018 … Shooting on Sight (3 Layers).zip` → `… FULL.wav` | — | — | — |
| zip `Free Music Pack (1-50).zip` (50 files) | — | Duplicates of loose files | — |

"—" means **not imported** (style mismatch: sci-fi, pop, jazz, oriental, western, or redundant). 15 tracks imported. Credits line in Hub and Run End: "Music: Clement Panchout · Models: Kay Lousberg (KayKit) · UI: amompharetus · Icons: gvesster".

### 4.8 Asset gaps & exact workarounds

| Gap | Workaround (final) |
|---|---|
| **No finger bones** in KayKit `Rig_Medium` (hand = `hand.r` → `handslot.r` only) | Arm mirroring drives upperarm/lowerarm/hand via two-bone IK + wrist roll (§5.6). Hand *shape* is shown by (a) a pose-coloured glow ring (procedural particle) at `handslot`, (b) the HUD hand-pose chip with a live 21-point mini skeleton (§6.3), (c) pose-specific held-item motion (fist = weapon swing, point = aim line). |
| No sound effects in any pack | `ProcSfx` synthesises every SFX at startup from recipes (§5.10). |
| No particle/VFX textures | `VfxTextures` generates soft circle, ring, spark, smoke (Perlin) and rune textures at startup (128 px) into a static cache; all particles use one URP `Particles/Unlit` material per blend mode. |
| No portal mesh | Ring of 8 `candle_lit` + swirl disc (procedural shader-free: particle system, ring texture, rotation 180°/s, colour #AF52DE) + point light. |
| Weapon icons missing for most weapons (pack has only generic Sword/Axe/Hammer) | `IconBaker` (menu **LHAN ▸ Assets ▸ Bake Weapon Icons**) renders each weapon mesh in an isolated preview scene (orthographic camera, 30° tilt, 3-point light, transparent background) into 256×256 PNGs at `Assets/LHAN/Art/Icons/Weapons/<id>.png` (committed; derived from CC0 meshes). |
| No hand-pose icons | Pose chip draws the live landmark skeleton + pose name text instead of an icon. |
| No large-rig boss model | Bosses = Skeleton_Warrior ×2.2 and Skeleton_Mage ×2.0 with the same `Rig_Medium` clips. |
| No shield-charge / spin clips for skeleton bosses beyond KayKit melee set | Uses `Melee_Block_Attack` (charge) and `Melee_2H_Attack_Spinning` (spin) from CombatMelee. |
| No summon circle / telegraph decals | Procedural decal quads (URP Unlit, additive) using generated ring/rune textures, laid flat 0.02 m above floor. |
| Free Icon Pack lacks a "stats" icon in the imported set | Medal icon used (§4.5). |
| No hold ring in the UI kit | Radial fill = uGUI `Image` (Filled, Radial360) using the procedural ring texture tinted #FFD60A. |

---

## 5. Systems Architecture (clean slate)

### 5.1 Folder structure, assemblies, scenes

```
Assets/LHAN/
├─ .gitignore                      (§4.1)
├─ Docs/
│  ├─ GAME_DESIGN_AND_ARCHITECTURE.md   (this file)
│  └─ Skills/(older modded UI skill, superseded by §6.1)
├─ Scripts/                        asmdef LHAN.Runtime (Assets/LHAN/Scripts/LHAN.Runtime.asmdef)
│  ├─ Core/        GameRoot, SceneFlow, SceneContext, RunManager, RunContext, GameEvents, Rng, AssetKeys, SaveData, Services, Timers
│  ├─ Tracking/    ITrackingSource, frames, TrackingInputHub, sources, bridge protocol, BridgeProcess,
│  │               Gestures/ (HandPoseClassifier, PoseDebouncer, GestureRecognizer, HeadGestureDetector, OneEuroFilter)
│  ├─ Player/      PlayerController, CrankLocomotion, SteeringController, PlayerStateMachine, PlayerVitals,
│  │               ThirdPersonCameraRig, ArmMirror, TwoBoneIK, GestureRouter, AimResolver, Inventory
│  ├─ Combat/      IDamageable, IAimTarget, Health, DamageInfo, StatusEffects, WeaponRunner, SpellCaster,
│  │               Projectile, ProjectilePool, MeleeHitbox, Enemies/ (EnemyBrain, EnemyAttacks, Bosses/), Loot/, Vfx/
│  ├─ Dungeon/     DungeonGraphGenerator, FloorPlan, RoomBuilder, CorridorBuilder, DoorController, WaveDirector,
│  │               RoomFlowField, RoomRuntime, Interactables/ (Chest, Portal, ShopPedestal, EventObject, Npc)
│  ├─ UI/          Strings, UiTheme, HudController, Minimap, CrankGauge, HandPoseChip, BoonChoiceScreen, PauseMenu,
│  │               RunEndScreen, TitleScreen, HubScreen, AbilitySelectScreen, Toasts, Prompt, DamageNumbers, WorldReticle, UiPoseNavigator
│  └─ Audio/       AudioManager, MusicDirector, ProcSfx, SfxRecipe, SfxId
├─ Editor/                         asmdef LHAN.Editor (Editor only, refs LHAN.Runtime)
│  ├─ Import/      ItchImporter, ImportManifest.json, LHANImportPostprocessor
│  ├─ Build/       PrefabFactory, AnimatorFactory, SceneBuilder, IconBaker, UiPrefabBuilder
│  ├─ Tracking/    HandPoseTrackingWindow, HeadTrackingWindow, EyeTrackingWindow, VideoSimulatorWindow,
│  │               EditorTrackingSession, TrackingDrawing
│  └─ Dungeon/     FloorPreviewWindow, RoomTemplateValidator
├─ Tests/
│  ├─ EditMode/    asmdef LHAN.Tests.EditMode (refs LHAN.Runtime, LHAN.Editor, nunit)
│  └─ Recordings/  woman_1080p.lhtrec, man_suit_1080p.lhtrec  (golden tracking recordings, §7.3)
├─ ScriptableObjects/  Heroes/ Skills/ Weapons/ Spells/ Consumables/ Enemies/ Bosses/ Boons/ Events/ Floors/ Rooms/ Tracking/ Audio/
├─ Prefabs/        (generated, §4.3)
├─ Animation/      CrankKnight.controller, Enemy.controller, Npc.controller, masks
├─ Art/            Icons/Weapons/ (baked), Materials/ (pack materials, decal, particle), Textures/ (none committed: procedural)
├─ Settings/       LHAN_Volume.asset
├─ Scenes/         Boot.unity, Title.unity, Hub.unity, Dungeon.unity  (see Scenes below)
├─ Imported/       Models/ (committed CC0), Resources/LHAN/ (ignored)
├─ Native~/        LHANVision/ (Swift bridge source; "~" folder is ignored by Unity)
└─ Legacy/         (moved old LHAN content; not referenced)
```

Assembly references: `LHAN.Runtime` → `Unity.TextMeshPro`, `Unity.InputSystem`, `Unity.RenderPipelines.Universal.Runtime`, `Unity.RenderPipelines.Core.Runtime`. It must **not** reference `CyclingToWalking.HandSpells` or any assembly outside Unity packages. `allowUnsafeCode: false`.

Required packages (verified in P0.2, not added by this project): `com.unity.inputsystem`, `com.unity.ugui` (includes TextMeshPro in Unity 6), `com.unity.render-pipelines.universal`, `com.unity.test-framework`. If one is missing, P0.2 stops and reports to the user (package manifest is outside the LHAN workspace).

#### Scenes

The game is split into four scenes. **Never put the whole game in one scene**: each scene owns only what it needs, can be
opened and tested alone, and is removed completely when the player leaves it.

| Scene | Build index | Loaded | Owns | Run states |
|---|---|---|---|---|
| `Boot.unity` | 0 | At launch, never unloaded | Services, tracking, audio, fader, toasts | `Boot` |
| `Title.unity` | 1 | Once per launch | Title screen and its backdrop | `Title` |
| `Hub.unity` | 2 | Each visit to hero select | Hub room, heroes, start portal, ability select | `Hub`, `Calibrating`, `AbilitySelect` |
| `Dungeon.unity` | 3 | Each time a run starts from the Hub | Floors, enemies, boss, pools, HUD, boon, pause and run end screens | `BoonChoice` to `Death` |

The three floors and the boss room share `Dungeon.unity`. They are generated from a seed and differ only by `FloorRecipe`, so
a scene per floor would be three copies of the same empty scene.

```
Boot                         (persistent)
├─ GameRoot                  (GameRoot, SceneFlow, RunManager, TrackingInputHub, AudioManager, MusicDirector)
├─ AudioListener             (the only listener; follows the content scene's camera, so music never cuts out)
├─ BootCamera                (depth −100, clears to black, draws nothing; covers the gap between scenes)
├─ UI                        (Canvas: Toasts, Fader; EventSystem with InputSystemUIInputModule; UiPoseNavigator)
└─ Debug                     (TrackingDebugOverlay, hidden by default, F3 toggles)

Title
├─ SceneContext              (id = Title)
└─ Content                   (saved inactive)
   ├─ Lighting               (Directional Light, Global Volume → LHAN_Volume)
   ├─ Main Camera            (fixed view, URP)
   ├─ Backdrop               (static HUB1 dressing, no gameplay scripts)
   └─ UI                     (Canvas: TitleScreen)

Hub
├─ SceneContext              (id = Hub; references to Player, CameraRig, DungeonBuilder)
└─ Content                   (saved inactive)
   ├─ Lighting
   ├─ CameraRig              (ThirdPersonCameraRig) → YawPivot → PitchPivot → Main Camera (URP)
   ├─ Player                 (CrankKnight.prefab instance)
   ├─ HubRoot                (DungeonBuilder; HUB1 built at runtime, §3.10)
   └─ UI                     (Canvas: HubScreen, AbilitySelectScreen, HandPoseChip, CrankGauge, WorldOverlay)

Dungeon
├─ SceneContext              (id = Dungeon; references to Player, CameraRig, DungeonBuilder, WaveDirector)
└─ Content                   (saved inactive)
   ├─ Lighting
   ├─ CameraRig              (as in Hub)
   ├─ Player                 (CrankKnight.prefab instance)
   ├─ DungeonRoot            (DungeonBuilder, WaveDirector; rooms built at runtime, cleared between floors and on restart)
   ├─ Pools                  (ProjectilePool, PickupPool, VfxPool, DamageNumberPool)
   └─ UI                     (Canvas: HUD, WorldOverlay, BoonChoiceScreen, PauseMenu, RunEndScreen)
```

**Scene change** (`SceneFlow.Load`, the only code allowed to load or unload a scene):

1. Ignore the call and return `false` if a load is already running. Block all game and UI input until step 6.
2. Fade to black, 0.2 s unscaled.
3. Unload the current content scene, then `Resources.UnloadUnusedAssets`. At most one content scene is ever loaded.
4. Load the new scene with `LoadSceneAsync(…, LoadSceneMode.Additive)` and make it the active scene, so its fog and ambient settings apply and new objects are created in it.
5. Set `Time.timeScale = 1`, activate the scene's `Content`, then call `onReady`. `RunManager` applies the hero and changes `RunState` here, never earlier.
6. Fade in, 0.2 s unscaled.

A scene change takes under 1.5 s, both fades included. Run it back, Restart Run and moving between floors stay inside
`Dungeon.unity` and load no scene.

**Rules**

- **What crosses scenes:** only `RunContext`, `SaveData` and the Boot services. The player object does not. Each scene has its own prefab instance, set up with `ApplyHero` from `RunContext.Hero` and `RunContext.Skill`.
- **References:** never drag a reference from one scene to another. Boot services reach scene objects through `SceneFlow.Context`; scene objects reach services through `Instance` or `Services`. Boot code must handle `Context == null` during a load.
- **Events:** scene objects unsubscribe from `GameEvents` in `OnDisable`, so an unloaded scene leaves no listeners.
- **Persistence:** no `DontDestroyOnLoad`. Boot persists because it is never unloaded.
- **Atmosphere:** fog and ambient settings are saved in each content scene. Per-floor fog (§3.2) is applied after `Dungeon` is active. `GameRoot` does not set them.
- **Playing one scene in the Editor:** press Play in any content scene. Its `SceneContext` finds no `SceneFlow`, loads `Boot` additively, and Boot adopts the open scene instead of loading `Title`. `Hub` starts in `Hub`; `Dungeon` starts a run with the last hero and ability and seed 12345.
- **Building:** **LHAN ▸ Build ▸ Build All Scenes** (`SceneBuilder`) builds all four; there is also one command per scene. Shared parts (lighting, camera rig, player) come from the same helper methods or prefabs, so they cannot drift apart. Re-running keeps each scene's GUID.
- **Build list:** `SceneBuilder` puts the four scenes at indices 0–3 and keeps any other scene already in the list after them.

### 5.2 Core

```csharp
namespace LHAN.Core
{
    public enum RngStream { Layout = 1, Waves = 2, Loot = 3, Decor = 4, Ui = 5, Combat = 6 }

    public static class Rng
    {
        /// SplitMix32-based hash of (seed, floor, stream, salt); deterministic on all platforms.
        public static int Derive(int runSeed, int floorIndex, RngStream stream, int salt = 0);
        public static System.Random For(int runSeed, int floorIndex, RngStream stream, int salt = 0)
            => new System.Random(Derive(runSeed, floorIndex, stream, salt));
        public static uint Mix(uint x);   // x += 0x9E3779B9; x ^= x >> 16; x *= 0x85EBCA6B; x ^= x >> 13; x *= 0xC2B2AE35; x ^= x >> 16;
    }
    // Derive = (int)Mix(Mix(Mix((uint)runSeed) ^ (uint)floorIndex * 0x27D4EB2Fu) ^ (uint)stream * 0x165667B1u ^ (uint)salt)

    public sealed class RunContext
    {
        public int Seed { get; private set; }
        public HeroDef Hero;                   // set in the Hub; kept by NewRun
        public HeroSkillDef Skill;             // set at ability select; kept by NewRun
        public int FloorIndex;                 // 1..3
        public RunStats Stats = new RunStats();
        public List<BoonDef> Boons = new List<BoonDef>();
        public FloorPlan CurrentFloor;
        public BossDef ChosenBoss;
        public void NewRun(int seed);          // resets all fields except Hero and Skill, Stats.startTime = Time.unscaledTime
    }

    [System.Serializable] public sealed class RunStats
    {
        public float startTime, endTime; public int kills, roomsCleared, goldEarned, damageTaken, floorReached; public bool victory;
        public float Duration => endTime - startTime;
    }

    public enum RunState { Boot, Title, Hub, Calibrating, AbilitySelect, BoonChoice, FloorLoading, FloorPlay, RoomCombat, BossIntro, BossFight, Paused, Victory, Death }

    public sealed class RunManager : MonoBehaviour
    {
        public static RunManager Instance { get; private set; }
        public RunState State { get; private set; }
        public RunContext Context { get; } = new RunContext();
        public void LeaveTitle();                    // Title → Hub
        public void SelectHero(HeroDef hero);        // Hub only; applies and saves the hero, resets Skill to hero.skills[0]
        public void OpenAbilitySelect();             // Hub → AbilitySelect (start portal)
        public void CancelAbilitySelect();           // AbilitySelect → Hub
        public void SelectSkill(HeroSkillDef skill); // AbilitySelect; saves the skill, then StartRun()
        public void StartRun(int? seed = null);   // seed null → Environment.TickCount
        public void RequestPause(); public void Resume(); public void RestartRun(); public void BackToHub();
        public void NotifyRoomEntered(RoomRuntime room); public void NotifyRoomCleared(RoomRuntime room);
        public void NotifyPortalUsed(); public void NotifyBossDefeated(); public void NotifyPlayerDied();
        public void NotifyBoonPicked(BoonDef boon);
    }

    public enum GameSceneId { Title, Hub, Dungeon }   // Boot is not listed: it is never loaded or unloaded by SceneFlow

    /// In Boot. The only class that loads or unloads scenes (§5.1).
    public sealed class SceneFlow : MonoBehaviour
    {
        public static SceneFlow Instance { get; private set; }
        public SceneContext Context { get; }          // the loaded content scene; null while loading
        public bool IsLoading { get; }
        public bool Load(GameSceneId id, Action onReady = null);   // false if a load is already running
    }

    /// One per content scene, on an always-active root. Holds that scene's references; unused ones are null.
    public sealed class SceneContext : MonoBehaviour
    {
        public GameSceneId id; public GameObject content;
        public PlayerController player; public ThirdPersonCameraRig cameraRig;
        public DungeonBuilder dungeonBuilder; public WaveDirector waveDirector;
    }

    /// Global typed event bus. Payloads are structs; subscribe in OnEnable, unsubscribe in OnDisable.
    public static class GameEvents
    {
        public static event Action<RunState, RunState> RunStateChanged;           // (from, to)
        public static event Action<DamageEvent> DamageDealt;                       // any IDamageable hit
        public static event Action<EnemyKilledEvent> EnemyKilled;
        public static event Action<int> GoldChanged;                               // new total
        public static event Action<VitalsSnapshot> VitalsChanged;
        public static event Action<WeaponDef, WeaponDef> WeaponsChanged;           // (active, secondary)
        public static event Action<SpellDef> SpellChanged;
        public static event Action<HeroDef, HeroSkillDef> HeroChanged;             // hero or skill changed
        public static event Action<HandPose, float> GestureStarted;                // (pose, time)
        public static event Action<GestureAction> GestureActionFired;
        public static event Action<RoomRuntime> RoomEntered;
        public static event Action<RoomRuntime> RoomCleared;
        public static event Action<int, int> WaveStarted;                          // (waveIndex, waveCount)
        public static event Action<BossPhaseEvent> BossPhaseChanged;
        public static event Action<string, Sprite> Toast;                          // (text, icon or null)
        public static event Action<TrackingStatus> TrackingStatusChanged;
        // Raise* static methods for each event (null-safe). Only the owning system raises each event.
    }
}
```

`GameRoot` (execution order −1000) creates/locates services in `Awake`, sets `Application.targetFrameRate = 60`, `QualitySettings.vSyncCount = 0`, `Time.fixedDeltaTime = 0.02`, then asks `SceneFlow` to load `Title`; `RunState.Title` starts when that scene is ready.

### 5.3 Tracking & input abstraction

```csharp
namespace LHAN.Tracking
{
    public enum Handedness { Unknown = 0, Left = 1, Right = 2 }
    public enum TrackingSourceKind { VisionCamera, VisionVideo, Recording, KeyboardMouse, CrankHttp }
    [System.Flags] public enum TrackingChannels { None = 0, Crank = 1, Head = 2, Eyes = 4, Hands = 8 }
    public enum SourceStatus { Stopped, Starting, Running, Stale, Failed }

    public struct LegCrankFrame
    {
        public double Timestamp;      // seconds, Time.realtimeSinceStartupAsDouble when received
        public float Rpm;             // >= 0
        public float Revolutions;     // cumulative, may be NaN if unknown
        public bool Valid;
    }

    public struct HeadPoseFrame
    {
        public double Timestamp;
        public float YawDeg, PitchDeg, RollDeg;  // + yaw = user turns head to their right, + pitch = looks up, + roll = tilts to their right
        public Vector2 FaceCenter;               // Vision normalised coords, already mirrored (x' = 1 − x)
        public Vector2 FaceSize;                 // normalised width, height
        public float Confidence;                 // 0..1
        public bool Valid;
    }

    public struct EyeGazeFrame
    {
        public double Timestamp;
        public Vector2 Gaze;                     // −1..1 each axis, + x = user looks to their right, + y = up
        public float LeftOpen, RightOpen;        // 0 closed .. 1 open (user's left/right eye)
        public float MouthOpen;                  // 0..1 (unused by gameplay, shown in Eye window)
        public float Confidence;
        public bool Valid;
    }

    public sealed class HandPoseFrame
    {
        public const int JointCount = 21;
        public double Timestamp;
        public Handedness Hand;                  // user's real hand
        public bool Valid;
        public float Confidence;                 // Vision observation confidence
        public readonly Vector2[] Points = new Vector2[JointCount];       // mirrored Vision coords
        public readonly float[] JointConfidence = new float[JointCount];
        public void CopyFrom(HandPoseFrame other);
    }

    public sealed class TrackingSnapshot
    {
        public LegCrankFrame Crank;
        public HeadPoseFrame Head;
        public EyeGazeFrame Eyes;
        public readonly HandPoseFrame Left = new HandPoseFrame { Hand = Handedness.Left };
        public readonly HandPoseFrame Right = new HandPoseFrame { Hand = Handedness.Right };
        public Vector2Int FrameSize;             // camera/video pixels
        public float VideoTime = -1;             // seconds, −1 for live
    }

    public interface ITrackingSource : System.IDisposable
    {
        string DisplayName { get; }
        TrackingSourceKind Kind { get; }
        TrackingChannels Channels { get; }
        SourceStatus Status { get; }
        string StatusDetail { get; }             // human-readable, shown in debug windows
        void Start();
        void Stop();
        /// Copies the newest frames this source owns into the snapshot. Called once per Update on the main thread.
        /// Must not allocate. Must leave channels it does not own untouched.
        void Poll(double now, TrackingSnapshot snapshot);
    }

    [CreateAssetMenu(menuName = "LHAN/Tracking Profile")]
    public sealed class TrackingProfile : ScriptableObject
    {
        [System.Serializable] public struct Entry { public TrackingSourceKind kind; public TrackingChannels channels; public int priority; }
        public Entry[] sources;                  // higher priority wins per channel when fresh
        public string videoPath;                 // for VisionVideo, project-relative or absolute
        public string crankUrl = "http://localhost:8765/latest";
        public int dataPort = 5070, controlPort = 5071, previewPort = 5072;
    }

    public sealed class TrackingInputHub : MonoBehaviour
    {
        public static TrackingInputHub Instance { get; private set; }
        public TrackingProfile Profile;
        public TrackingSnapshot Current { get; }              // merged result, read by everyone
        public IReadOnlyList<ITrackingSource> Sources { get; }
        public GestureRecognizer Gestures { get; }            // fed every Update after merging
        public HeadGestureDetector HeadGestures { get; }
        public TrackingCalibration Calibration { get; }
        public event System.Action<ITrackingSource> SourceFailed;
        public void SetProfile(TrackingProfile profile);      // hot swap: stops old sources, starts new ones, no scene reload
        public ITrackingSource OwnerOf(TrackingChannels channel);  // which source currently feeds a channel
        public static double Now => Time.realtimeSinceStartupAsDouble;
    }
}
```

Merge rule (each `Update`, execution order −900): for each channel, iterate sources by descending priority; the first source whose frame for that channel is `Valid` and younger than 0.5 s (hands: 0.25 s) wins. `KeyboardMouseSource` has priority 0 for all channels, so it fills only what nothing else supplies; any key press of a simulated channel makes its frames "fresh" for 2.0 s. Dev override: while a simulated key of a channel is held (or for 2.0 s after it), `KeyboardMouseSource` wins that channel regardless of priority. Crank exception: when both a live crank and the keyboard crank are fresh, merged RPM = max of the two. Profiles (assets in `ScriptableObjects/Tracking/`):

| Profile | Sources (priority) |
|---|---|
| `Profile_LiveRig` (default) | VisionCamera: Head+Eyes+Hands (20) · CrankHttp: Crank (20) · KeyboardMouse: all (0) |
| `Profile_VideoSim` | VisionVideo: Head+Eyes+Hands (20) · KeyboardMouse: all (0) |
| `Profile_Recording` | Recording: all present in file (20) · KeyboardMouse: all (0) |
| `Profile_KeyboardOnly` | KeyboardMouse: all (0) |

Concrete sources:

| Class | Kind | Channels | Notes |
|---|---|---|---|
| `VisionBridgeSource` | VisionCamera / VisionVideo | Head, Eyes, Hands | Owns a `BridgeProcess` (launch/kill) and a `UdpClient` on `dataPort` with a background receive thread writing into a lock-free double buffer; `Poll` swaps buffers. Converts Vision coords: mirror `x' = 1 − x` for hands and face. Chirality labels are kept as Vision reports them (they already name the user's real hand). |
| `CrankHttpSource` | CrankHttp | Crank | `UnityWebRequest` GET every 50 ms (one in flight max, timeout 0.5 s). JSON parse with `JsonUtility` into `{ float rpm; float cadence; float revolutions; }`: RPM = `rpm` if > 0 else `cadence` if > 0 else derived from `revolutions` delta over the last 1.0 s ×60. |
| `RecordingSource` | Recording | from file header | Replays `.lhtrec` (§5.4) with original timing, loop on/off, seekable; used by tests and the Video Simulator "Play recording" mode. |
| `KeyboardMouseSource` | KeyboardMouse | all | §2.6 key map; synthesises 21 hand points from a template pose per key (so the classifier path is exercised too). |

`BridgeProcess`: starts `Assets/LHAN/Native~/LHANVision/.build/lhan-vision` with args `--port 5070 --control 5071 --preview 5072 [--video <abs path> --loop]`; if the binary is missing or older than `main.swift`, runs `Assets/LHAN/Native~/LHANVision/build.sh` first (shows progress in the debug windows, §7). Kills the child on `Stop`, on play-mode exit and on `AssemblyReloadEvents.beforeAssemblyReload`. Reuses a bridge that already answers `Ping` on the control port.

### 5.4 Native bridge `LHANVision` (Swift, `Assets/LHAN/Native~/LHANVision/`)

Files: `main.swift` (single file), `build.sh` (`swiftc -O -o .build/lhan-vision main.swift -framework AVFoundation -framework Vision -framework CoreMedia -framework CoreImage -framework AppKit`), `README.md`.

| Aspect | Spec |
|---|---|
| Camera | `AVCaptureSession` preset 1280×720, 30 fps, front/built-in camera (first `.builtInWideAngleCamera`, else first video device). |
| Video | `AVPlayer` + `AVPlayerItemVideoOutput` (BGRA), pulled by a 30 Hz `DispatchSourceTimer`; supports play/pause/seek/rate/loop via control packets. |
| Requests per frame | `VNDetectHumanHandPoseRequest` (`maximumHandCount = 2`, revision 1), `VNDetectFaceRectanglesRequest` (revision 3) → yaw, pitch, roll from `VNFaceObservation` (landmarks alone give steps of 30-45°; Vision's yaw and pitch are negated for the player's view), then `VNDetectFaceLandmarksRequest` on that face, landmarks for eyes/pupils/lips. |
| Eye openness | Eye aspect ratio `EAR = height / width` of each eye contour; `open = clamp01((EAR − 0.12) / (0.28 − 0.12))`. |
| Gaze | Pupil position relative to the eye contour's centre, divided by half the eye width (x) and half height (y), averaged over both eyes, clamped to [−1, 1]. X is mirrored to the user's perspective (+ = user looks to their right). |
| Rate | Processes at most 30 frames/s; drops frames while busy. |
| Data out | UDP to 127.0.0.1:dataPort, one `LHT1` packet per processed frame; `LHS1` status packet every 0.5 s and after every control command. |
| Preview out | JPEG (quality 0.5) of the processed frame scaled to 320×180, `LHP1` packet at 10 Hz to 127.0.0.1:previewPort (< 20 KB). |
| Exit | Exits when it receives `Quit`, or when no control packet (`Ping`) arrives for 10 s (Unity pings every 2 s) — never orphaned. |

**`LHT1` data packet** (little-endian, max 600 bytes):

| Offset | Type | Field |
|---|---|---|
| 0 | char[4] | `'L','H','T','1'` |
| 4 | u8 | version = 1 |
| 5 | u8 | flags: bit0 face present, bit1 video mode |
| 6 | u32 | sequence |
| 10 | f64 | capture timestamp (s, monotonic) |
| 18 | f32 | video time (s), −1 live |
| 22 | u16, u16 | frame width, height (px) |
| 26 | f32 ×3 | head yaw, pitch, roll (degrees, user perspective: + yaw = turned right, + pitch = up, + roll = tilted right) |
| 38 | f32 ×4 | face rect x, y, w, h (Vision normalised, **not** mirrored) |
| 54 | f32 | face confidence |
| 58 | f32 ×2 | left eye open, right eye open (user's eyes) |
| 66 | f32 ×2 | gaze x, gaze y |
| 74 | f32 | mouth open (0..1, lip gap / mouth width normalised by 0.35) |
| 78 | u8 | hand count (0–2) |
| 79 | per hand: u8 chirality (0 unknown, 1 left, 2 right) · f32 confidence · 21 × (f32 x, f32 y, f32 conf) | 257 bytes per hand |

**`LHC1` control packet**: `'L','H','C','1'`, u8 command, payload. Commands: 1 Play · 2 Pause · 3 Seek (f32 seconds) · 4 SetLoop (u8) · 5 SetRate (f32, 0.25–2.0) · 6 OpenVideo (u16 length + UTF-8 absolute path) · 7 UseCamera · 8 Quit · 9 Ping · 10 StepFrame (i8 direction).

**`LHS1` status packet**: `'L','H','S','1'`, u8 mode (0 camera, 1 video), u8 playing, u8 loop, f32 duration, f32 time, f32 rate, f32 processed fps, u16 path length + UTF-8 path, u16 error length + UTF-8 error ("" if none).

**`LHP1` preview packet**: `'L','H','P','1'`, u32 sequence, f32 video time, then JPEG bytes.

**`.lhtrec` recording file**: header `'L','H','R','1'`, u8 version 1, u32 packet count; then per packet: f64 receive time (s from first packet), u16 length, raw `LHT1` bytes. Written by the Hand Pose window's Record button (§7.1).

### 5.5 Gesture pipeline

```csharp
namespace LHAN.Tracking
{
    public enum HandPose { None, OpenPalm, Fist, Point, Pinch, Victory, ThumbsUp, Horns }

    public struct PoseResult { public HandPose Pose; public float Confidence; public float HandSize; public float PinchDistance;
                               public float ExtThumb, ExtIndex, ExtMiddle, ExtRing, ExtLittle; public string RejectReason; }

    public static class HandPoseClassifier
    {
        public static PoseResult Classify(HandPoseFrame frame, Vector2Int frameSize, bool wasPinching); // exact rules §2.2
    }

    public sealed class PoseDebouncer
    {
        public HandPose StablePose { get; }  public double StableSince { get; }
        public float HeldSeconds(double now);
        public event System.Action<HandPose, double> PoseStarted;          // (pose, time)
        public event System.Action<HandPose, float> PoseEnded;             // (pose, heldSeconds)
        public void Push(PoseResult r, double now);                       // constants §2.2
        public void ForceNone(double now);                                // tracking loss > 1.0 s
    }

    public enum GestureAction { MeleeHoldStart, MeleeHoldEnd, RangedHoldStart, RangedHoldEnd, ChargeStart, ChargeRelease, ChargeCancel,
                                InteractTap, ConfirmHold, SwapWeapon, UsePotion, UseSkill, Pause }

    public sealed class GestureRecognizer
    {
        public Handedness ActiveHand { get; }
        public PoseDebouncer Left { get; }  public PoseDebouncer Right { get; }
        public float ChargeSeconds { get; }          // 0 if not charging
        public float ConfirmProgress { get; }        // 0..1 pinch-hold fill
        public float HoldProgress { get; }           // 0..1 for Victory/ThumbsUp/Horns hold thresholds
        public event System.Action<GestureAction> ActionFired;
        public void Tick(TrackingSnapshot s, double now, DominantHand setting);   // timings §2.3, loss rules §2.4
    }

    public sealed class HeadGestureDetector
    {
        public event System.Action<int> SideDodge;   // −1 left, +1 right
        public event System.Action BackDodge;        // long blink
        public float SteeringTurnRate { get; }       // deg/s (§2.5)
        public Vector2 GazeSmoothed { get; }
        public void Tick(TrackingSnapshot s, TrackingCalibration c, double now);
    }

    public sealed class OneEuroFilter { public OneEuroFilter(float minCutoff, float beta, float dCutoff); public Vector3 Filter(Vector3 x, double t); public void Reset(); }
}
```

`LHAN.Player.GestureRouter` subscribes to `ActionFired` and routes to `WeaponRunner`, `SpellCaster`, `Interactor`, `Inventory`, `HeroSkill`, or (in menu states) `UiPoseNavigator`.

### 5.6 Player, third-person camera & arm mirroring

**`PlayerController`** (on CrankKnight prefab; requires `CharacterController`, `Animator`, `PlayerVitals`, `Inventory`, `WeaponRunner`, `SpellCaster`, `ArmMirror`, `PlayerStateMachine`):
```csharp
public sealed class PlayerController : MonoBehaviour, IDamageable
{
    public float Speed { get; }  public float Yaw { get; }  public Vector3 Forward { get; }
    public void Teleport(Vector3 position, float yawDeg);
    public void ApplyHero(HeroDef hero);         // swaps child `Model`, rebinds Animator, hand slots and arm bones, then ResetForNewRun()
    public void ResetForNewRun();                // hero's max stats and start loadout, 0 gold, no boon effects, alive
    public bool TryDodge(DodgeDirection dir);    // consumes a charge, 3.5 m over 0.25 s, i-frames 0.30 s
    public void ApplyDamage(in DamageInfo info);
}
```
Update order: `TrackingInputHub` (−900) → `SteeringController` (−100: yaw) → `CrankLocomotion` (−90: speed) → `PlayerController` (0: move) → `Animator` → `ArmMirror` (LateUpdate, order 100) → `ThirdPersonCameraRig` (LateUpdate, order 200).

**`ThirdPersonCameraRig`** (exact constants):

| Parameter | Value |
|---|---|
| Follow target | Player position + (0, 1.5, 0) |
| Position smoothing | `Vector3.SmoothDamp`, 0.08 s |
| Yaw | `SmoothDampAngle(camYaw, playerYaw + 12° × gaze.x, 0.18 s)` |
| Pitch | `SmoothDampAngle(camPitch, 26° + clamp(pitchRel, −15°, 15°) × 0.6, 0.20 s)` |
| Distance | 7.0 m (boss room 8.5 m) |
| Shoulder offset | 0.6 m to the right (camera local x) |
| FOV | 55° (Sprinting 61°, lerp 0.3 s) |
| Collision | `SphereCast` radius 0.3 from pivot toward desired position on layers `Wall`, `Cover`; distance = hit − 0.2, min 2.0 m; recover outward at 4 m/s |
| Shake | Perlin 25 Hz; player hit 0.15 m / 0.20 s; boss slam 0.30 m / 0.35 s; explosion within 6 m 0.20 m / 0.25 s |
| Near / far clip | 0.1 / 120 m |

**Arm mirroring** (`ArmMirror`, both arms; uses `TwoBoneIK` analytic solver on bones `upperarm.X → lowerarm.X → wrist.X`, hand bone `hand.X`, weapon on `handslot.X`):

```
Inputs per tracked hand (mirrored Vision coords, aspect-corrected):
  W   = wrist point J0
  F   = face centre, fw = face width          (from HeadPoseFrame; if no face for 2 s: F = (0.5, 0.72), fw = 0.12)
  S_right = F + (+1.3 fw, −1.4 fw)   S_left = F + (−1.3 fw, −1.4 fw)
            (the mirrored image shows the user's right hand on the image right, like a mirror;
             the knight is seen from behind, so its right arm is also on screen right)
  u   = (W − S) / (2.2 fw)                    // ≈ arm-length units, x right, y up
  r   = handSize / fw ;  r0 = Calibration.handScale0
  z   = clamp(0.55 + 0.6 × (r / r0 − 1), 0.20, 0.95)   // forward reach fraction (bigger hand = closer to camera = more forward)
Target in character space (shoulder bone origin, character right/up/forward axes), arm length L = |upper| + |lower|:
  T = shoulder + L × ( 0.9 × clamp(u.x, −1, 1) × right + 0.9 × clamp(u.y, −1, 1) × up + z × forward )
  if |T − shoulder| > 0.98 L → T = shoulder + 0.98 L × normalize(T − shoulder)
Filter: OneEuroFilter(minCutoff 1.2 Hz, beta 0.02, dCutoff 1.0) on T in character space.
Elbow pole: shoulder + (side × 0.5, −0.6, −0.3) × L   (side = +1 right arm, −1 left arm)
Wrist roll: angle of (J9 − J0) in the image relative to straight up, applied to hand bone around the forearm axis, clamped ±80°.
Palm facing: if palm normal (2D cross of J5−J0 and J17−J0, sign flipped for left hand) points to camera → hand bone yaw 0°, else 180°.
```

IK weight per arm (blended at 1 / 0.15 s up, 1 / 0.30 s down):

| Situation | IK weight | Target |
|---|---|---|
| Hand tracked (conf ≥ 0.5), pose None / OpenPalm / Pinch / Victory / ThumbsUp / Horns | 1.0 | Mirrored target T |
| Pose Point (ranged) | 1.0 | Aim target: `shoulder + 0.95 L × normalize(aimPoint − shoulder)` (aimPoint = locked target chest, else 10 m ahead) |
| Pose Fist (melee swing playing) | 0.25 | Mirrored T (the swing clip dominates) |
| Hand lost > 0.25 s, or Dodging / Hurt / Dead | 0.0 | — (animation only) |

Pose glow ring colours at `handslot`: Fist #FF5A3C · Point #FFD23C · OpenPalm #4CC3FF · Pinch #FFFFFF · Victory #6CFF7A · ThumbsUp #FF6FB1 · Horns #B06CFF; radius 0.12 m, pulse 0.6 s on pose start, then 30 % alpha while held.

### 5.7 Combat

```csharp
namespace LHAN.Combat
{
    public enum Team { Player, Enemy, Neutral }
    public enum DamageKind { Melee, Projectile, Spell, Explosion, Trap, Contact }
    public enum StatusKind { Burn, Chill, Freeze, Shock }

    public readonly struct DamageInfo
    {
        public readonly int Amount; public readonly Team Source; public readonly DamageKind Kind;
        public readonly Vector3 Point, Direction; public readonly float Knockback; public readonly StatusKind? Status; public readonly bool Crit;
        public DamageInfo(int amount, Team source, DamageKind kind, Vector3 point, Vector3 direction, float knockback, StatusKind? status, bool crit);
    }

    public interface IDamageable { Team Team { get; } bool IsAlive { get; } void ApplyDamage(in DamageInfo info); }
    public interface IAimTarget  { Transform AimPoint { get; } bool IsAlive { get; } float AimPriority { get; } }   // enemies 1, bosses 2, pylons 1.5

    public static class AimTargets { public static IReadOnlyList<IAimTarget> All { get; } public static void Register(IAimTarget t); public static void Unregister(IAimTarget t); }

    public sealed class Health : MonoBehaviour, IDamageable { public int Max; public int Current; public event System.Action<DamageInfo> Damaged; public event System.Action Died; }
    public sealed class StatusEffects : MonoBehaviour { public void Apply(StatusKind kind); public bool Has(StatusKind kind); public float SpeedMultiplier { get; } }

    public sealed class WeaponRunner : MonoBehaviour   // fires the active WeaponDef while a hold gesture is active
    { public void BeginHold(bool ranged); public void EndHold(); public float RateMultiplier { get; set; } }

    public sealed class SpellCaster : MonoBehaviour
    { public void BeginCharge(); public void ReleaseCharge(); public void CancelCharge(); public float ChargeNormalized { get; } }

    public sealed class Projectile : MonoBehaviour { public void Launch(ProjectileSpec spec, Vector3 origin, Vector3 dir, IAimTarget homingTarget, Team team); }
    public sealed class ProjectilePool : MonoBehaviour { public Projectile Get(GameObject prefab); public void Release(Projectile p); }

    public sealed class EnemyBrain : MonoBehaviour, IAimTarget, IDamageable { public EnemyDef Def; public void Init(EnemyDef def, float hpScale, bool champion, RoomRuntime room); }
    public abstract class BossBrain : MonoBehaviour, IAimTarget, IDamageable { public BossDef Def; public int Phase { get; } protected abstract IEnumerator PhaseLoop(int phase); }
    public sealed class RattlebonesBrain : BossBrain { }
    public sealed class HexleyBrain : BossBrain { }
}
```

Physics layers (created by `SceneBuilder` via `TagManager` only if absent; indices 20–27 reserved for LHAN): `LHAN_Player` 20, `LHAN_Enemy` 21, `LHAN_PlayerProjectile` 22, `LHAN_EnemyProjectile` 23, `LHAN_Wall` 24, `LHAN_Cover` 25, `LHAN_Ground` 26, `LHAN_Pickup` 27. (Earlier sections call them `Player`, `Wall`, `Cover` etc. for short.) Collision matrix: projectiles collide only with Wall, Cover and the opposing team; Pickup collides only with Player; enemies collide with each other, walls, cover, player. Low cover (`c`, `T`, `R`) is on `LHAN_Cover` but has collider height ≤ 1.0 m and projectiles fly at y = 1.2 m, so they pass over low cover.

### 5.8 ScriptableObject schemas (`[CreateAssetMenu(menuName = "LHAN/...")]`)

```csharp
public enum Rarity { Starter, Common, Rare, Epic, Legendary }
public enum WeaponKind { Melee, Ranged }
public enum HitShape { Arc, Circle, ThrustBox, Projectile, ArcThrow, Homing }

public sealed class WeaponDef : ScriptableObject {
    public string id, displayName, flavor; public WeaponKind kind; public Rarity rarity; public int price;
    public GameObject heldPrefab, pickupPrefab; public string iconPath;          // baked icon, Art/Icons/Weapons/<id>.png
    public bool dualWield;                                                     // Twin Daggers: mirror prefab in left hand
    public int damage; public int projectilesPerShot = 1; public float rate; public int energyCost; public float range;
    public HitShape shape; public float arcDegrees; public Vector2 thrustBox; public float knockback; public float critBonus;
    public ProjectileSpec projectile; public StatusKind? status; public bool alwaysStagger; public int pierce; public bool returns;
    public string animClip; public float hitTime = 0.4f;                       // fraction of clip
    public SfxId fireSfx, hitSfx;
}
[System.Serializable] public struct ProjectileSpec { public GameObject prefab; public float speed, radius, gravity, homingTurnRate, explodeRadius, lifetime; }

public sealed class SpellDef : ScriptableObject {
    public string id, displayName, flavor, iconKey; public Rarity rarity; public int price; public int energyCost;
    public SpellEffectKind effect;  // Fireball, Nova, Chain, Meteor, Barrier, Mend
    public int damage; public float radius, range; public int chainCount; public float delay, duration; public int amount;
    public StatusKind? status; public int maxCastsPerFloor;  // 0 = unlimited
    public SfxId castSfx;
}

public sealed class HeroDef : ScriptableObject {
    public string id, displayName, tagline; public GameObject modelPrefab; public int maxHp, maxArmor, maxEnergy;
    public WeaponDef activeWeapon, secondaryWeapon; public SpellDef spell; public HeroSkillDef[] skills;  // exactly 2, first = default
    public string[] quips;                                                     // exactly 2
}

public enum HeroSkillKind { Rally, FrontBlock, Spin, Stomp, FreeEnergy, ShockPulse, ArrowRain, EagleEye, Vanish, KnifeRing }
public sealed class HeroSkillDef : ScriptableObject {
    public string id, displayName, flavor, effectDescription, iconKey; public HeroSkillKind kind;
    public float triggerHoldSeconds = 0.4f, duration, cooldown;                // duration 0 = instant
    public float weaponRateMultiplier = 1f, moveSpeedMultiplier = 1f; public bool refillDodgeCharges;
    public int damage; public float tickInterval, radius, range, knockback, arcDegrees, delay, projectileSpeed;
    public int count; public float damageMultiplier = 1f; public float spellCooldown; public StatusKind? status;
    public SfxId sfx;
}

public sealed class ConsumableDef : ScriptableObject { public string id, displayName, flavor, iconKey; public int price; public int heal, energy, armorFill, tempArmor; public float tempDuration; public GameObject pickupPrefab; }

public sealed class EnemyDef : ScriptableObject {
    public string id, displayName; public GameObject prefab; public int hp; public float speed, aggroRange; public int budget;
    public EnemyAttackKind attack; public int damage; public float telegraph, recovery; public int staggerThreshold;
    public float attackRange, preferredMin, preferredMax, projectileSpeed; public int projectileCount; public float spreadDegrees;
    public Vector3 hitbox; public int dropGold, dropOrb, dropNone;   // weights
}

public sealed class BossDef : ScriptableObject { public string id, nameLine, quipLine; public GameObject prefab; public int hp; public float speed; public string musicKey; public float[] phaseThresholds = { 0.6f, 0.25f }; }

public enum BoonEffect { MaxHp, MaxArmor, MaxEnergy, MoveSpeed, MeleeDamage, RangedDamage, Magnet, DodgeCharges, EnergyCostDown, Crit,
                         BurnOnHit, FrostDodge, QuickCharge, Vampire, ArmorRegen, SkillCooldown, EchoSpell, Angel, MeleeSpark, GoldRush }
public sealed class BoonDef : ScriptableObject { public string id, displayName, flavor, iconKey; public Rarity rarity; public int weight; public int maxStacks; public BoonEffect effect; public float value, value2; public Color iconTint = Color.white; }

public enum SpecialEventKind { BloodAltar, Fountain, Dice, WeaponRack, Ambush, Lectern, Presents }
public sealed class SpecialEventDef : ScriptableObject { public string id, displayName, flavor; public int weight; public SpecialEventKind kind; public GameObject centrepiecePrefab; }

public sealed class FloorRecipe : ScriptableObject {
    public int floorIndex; public string displayName; public int requiredCombat; public Vector2Int optionalCombat; public float championChance;
    public RoomType lootRoom; public RoomType exitRoom; public int[] waveBudgets; public EnemyDef[] enemyPool; public float enemyHpScale;
    public float[] floorMix;  // large, large_rocks, big_grate
    public GameObject bannerPrefab; public Color fogColor; public float fogDensity; public string exploreMusicKey, combatMusicKey;
    public RoomTemplate[] combatTemplates, smallTemplates; public RoomTemplate specialTemplate, bossTemplate;
}

public sealed class RoomTemplate : ScriptableObject { public string id; public RoomSize size; public string[] rows; }   // §3.5–3.6

public sealed class LootTable : ScriptableObject { [System.Serializable] public struct Entry { public LootKind kind; public int weight; public int min, max; } public Entry[] entries; }
```

Assets are generated by **LHAN ▸ Build ▸ Rebuild Data Assets** (`DataAssetFactory`) from `Assets/LHAN/Editor/Import/lhan_data_manifest.json`. The manifest is the import source for §2.10–§2.18, §2.20 and §3.2; generated assets are persistent, GUID-stable on re-run, and checked for a loadable `m_Script` binding. ScriptableObject types live in same-name `.cs` files so Unity can bind each asset to its concrete MonoScript. Serialized status values use `hasStatus`/`statusKind` backing fields while retaining the nullable `status` API for gameplay code.

### 5.9 Dungeon runtime

```csharp
namespace LHAN.Dungeon
{
    public sealed class DungeonBuilder : MonoBehaviour
    {
        public FloorPlan Plan { get; }  public IReadOnlyList<RoomRuntime> Rooms { get; }
        public void Build(FloorPlan plan, FloorRecipe recipe);   // synchronous, < 150 ms for 9 rooms
        public void Clear();                                     // destroys DungeonRoot children
        public RoomRuntime RoomAt(Vector3 worldPos);
    }
    public sealed class RoomRuntime : MonoBehaviour
    {
        public RoomNode Node; public Bounds Interior; public bool Cleared; public bool Visited;
        public IReadOnlyList<DoorController> Doors { get; } public IReadOnlyList<Vector3> SpawnPoints { get; }
        public void Lock(); public void Unlock();
    }
    public sealed class DoorController : MonoBehaviour { public DoorState State { get; } public void SetState(DoorState s); }
    public enum DoorState { Open, WaveLocked, Walled }
    public sealed class WaveDirector : MonoBehaviour { public void Begin(RoomRuntime room, FloorRecipe recipe, bool champion); public bool Running { get; } }
    public sealed class RoomFlowField { public void Bake(Bounds interior, int layerMask); public void Update(Vector3 playerPos); public Vector3 NextStep(Vector3 from); }
}
```

### 5.10 Audio

> **Stage note (2026-12-24): ALL sound is disabled, music and sound effects, until the owner specifically starts the sound stage.**
> Do not implement, tune or generate sound before that. `AudioManager.SoundEnabled` (static, default `false`) is the one switch: it
> stops every track, sting, sound effect, loop and UI sound, with no missing-file warning. `MusicDirector` and every `Play` caller
> still send their events, so turning sound on later needs no change in game code. While it is off, the Pause menu hides the volume
> rows and credits lines leave out the music credit. Every other mention of music or sound effects in this document describes the
> later stage.

`AudioManager` owns: 2 music `AudioSource`s (A/B for crossfades, `ignoreListenerPause = true`), 1 sting source, a pool of 24 SFX sources (3D, spatialBlend 0.8, rolloff Linear 2–30 m) and 4 UI sources (2D). Master volumes in `PlayerPrefs` (`LHAN.Vol.Music` 0.5, `LHAN.Vol.Sfx` 0.8).

**`MusicDirector`** event → track mapping and fades:

| Event | Track | Fade |
|---|---|---|
| Enter Title or Hub | `Music_Hub` | 1.5 s crossfade; keeps playing if already on |
| Ability or boon screen | `Music_Boon` | 0.8 s crossfade, continuous from ability select into the starter boon; previous track resumes from its position after (for floor tracks) |
| Floor N explore | `Music_F{N}_Explore` | 1.5 s crossfade on floor start |
| Combat starts | `Music_F{N}_Combat` | 0.75 s crossfade. Floor 1 combat layer starts at the explore track's current `timeSamples` (beat-synced layers). |
| Room cleared | back to explore | 2.0 s crossfade |
| Shop room entered | `Music_Shop` | 1.0 s; leaving the room returns to explore 1.0 s |
| Special room entered | `Music_Special` | 1.0 s; same |
| Boss intro | `Music_Boss_Rattlebones` or `Music_Boss_Hexley` | Hard cut with 0.3 s fade-out of previous |
| Victory | `Sting_Victory` once (music ducked to 0), then `Music_Victory` | Sting starts immediately; loop fades in 1.0 s after the sting ends |
| Death | `Music_Death` | 0.5 s fade-out, 1.0 s fade-in |
| Pause | all music −10 dB (lowpass 800 Hz on mixer snapshot `Paused`) | 0.3 s |

Mixer: `Assets/LHAN/Settings/LHAN_Mixer.mixer` with groups Master → Music, Sfx, Ui and snapshots `Default`, `Paused`, `Duck` (Music −12 dB during stings and boss title card).

**`ProcSfx`** — every SFX is generated at startup (44.1 kHz mono, cached `AudioClip`s). Recipe fields: wave (Sine, Square, Saw, Triangle, Noise), f0 → f1 (Hz, exponential sweep), duration (s), attack/decay (s), noise mix (0..1), lowpass (Hz), volume (0..1), random pitch ±%.

| SfxId | Wave | f0 → f1 | Dur | A / D | Noise | LP | Vol | Pitch ± |
|---|---|---|---|---|---|---|---|---|
| `Swing` | Noise | — | 0.18 | 0.01 / 0.17 | 1.0 | 2500→600 sweep | 0.5 | 10 % |
| `HitBone` | Square | 420 → 180 | 0.12 | 0.0 / 0.12 | 0.4 | 3000 | 0.6 | 12 % |
| `HitPlayer` | Saw | 220 → 90 | 0.25 | 0.0 / 0.25 | 0.3 | 1800 | 0.8 | 5 % |
| `ShotWand` | Sine | 1400 → 700 | 0.10 | 0.0 / 0.10 | 0.0 | 6000 | 0.4 | 8 % |
| `ShotBow` | Noise+Triangle | 300 → 120 | 0.14 | 0.0 / 0.14 | 0.6 | 2000 | 0.5 | 8 % |
| `Fireball` | Noise | — | 0.35 | 0.02 / 0.33 | 1.0 | 900 | 0.6 | 6 % |
| `Explosion` | Noise | — | 0.70 | 0.0 / 0.70 | 1.0 | 1200→200 sweep | 0.9 | 5 % |
| `FrostCast` | Triangle | 1800 → 2600 | 0.40 | 0.05 / 0.35 | 0.3 | 8000 | 0.5 | 5 % |
| `Zap` | Square | 900 → 2400 | 0.20 | 0.0 / 0.20 | 0.5 | 9000 | 0.5 | 10 % |
| `ChargeLoop` | Sine | 220 → 440 (over charge) | loop 1.0 | — | 0.1 | 3000 | 0.35 | — |
| `Coin` | Square | 1320 then 1760 (two 0.06 s notes) | 0.12 | 0.0 / 0.06 each | 0.0 | 8000 | 0.4 | 3 % |
| `Orb` | Sine | 880 → 1320 | 0.15 | 0.0 / 0.15 | 0.0 | 8000 | 0.35 | 5 % |
| `DoorClose` | Noise+Square | 80 → 50 | 0.50 | 0.0 / 0.50 | 0.7 | 600 | 0.8 | 3 % |
| `DoorOpen` | Noise | — | 0.40 | 0.05 / 0.35 | 1.0 | 800 | 0.5 | 3 % |
| `ChestOpen` | Square | 523 → 784 → 1047 arpeggio (3 × 0.07 s) | 0.21 | — | 0.0 | 6000 | 0.5 | 0 % |
| `Dodge` | Noise | — | 0.20 | 0.02 / 0.18 | 1.0 | 4000→1000 sweep | 0.45 | 8 % |
| `EnemySpawn` | Saw | 60 → 180 | 0.80 | 0.3 / 0.5 | 0.5 | 900 | 0.5 | 5 % |
| `EnemyDie` | Noise+Square (rattle: 12 clicks over 0.4 s) | 600 | 0.40 | — | 0.8 | 3500 | 0.55 | 10 % |
| `BossRoar` | Saw | 110 → 55 | 1.40 | 0.1 / 1.3 | 0.6 | 1200 | 1.0 | 0 % |
| `UiTick` | Square | 1200 | 0.03 | 0.0 / 0.03 | 0.0 | 8000 | 0.25 | 0 % |
| `UiConfirm` | Square | 660 → 990 | 0.12 | 0.0 / 0.12 | 0.0 | 8000 | 0.35 | 0 % |
| `SkillRally` | Saw | 330 → 660 | 0.60 | 0.05 / 0.55 | 0.2 | 5000 | 0.6 | 0 % |
| `Heal` | Sine | 523 → 1047 | 0.50 | 0.05 / 0.45 | 0.0 | 8000 | 0.45 | 0 % |

### 5.11 Persistence

`PlayerPrefs` only (no files): `LHAN.Best.v1` (best victory duration in seconds, float), `LHAN.Wins.v1` (int), `LHAN.Runs.v1` (int), `LHAN.Hero.v1` (last hero id), `LHAN.Skill.v1` (last skill id; an unknown id, or one not belonging to the hero, falls back to the hero's first skill), `LHAN.Vol.Music`, `LHAN.Vol.Sfx`, `LHAN.DominantHand` (0 right, 1 left), `LHAN.Profile` (profile asset name). Live conditions (tracking source failures, simulated keys) are never persisted.

---

## 6. UI (Chivalry 2 look, Soul Knight layout)

### 6.1 Style

Changed in v1.3. The **look** follows Chivalry 2: dark iron and brass, a round heraldic crest, worn-edged bars, engraved capitals. The
**layout** follows Soul Knight: vitals top left, minimap top right, a round weapon and skill cluster bottom right, and a clear centre.

| Topic | Rule |
|---|---|
| Fonts | Cinzel for titles, names and buttons (36 and up, buttons at any size). Crimson Text SemiBold for body text and numbers. Sizes: 28 body, 42 numbers, 60 titles, 112 game title; nothing below 18. |
| Text colour | Ivory #ECE4D4 on dark panels, gold #F0CE82 for titles and names, near-black #120B06 on parchment, #A89E90 for hints. |
| Meaning of colour | Player health green #7CB84A, stamina yellow #CDB04A, energy blue #6FA4F0, enemy and boss health red #DA2C34, selection and hold progress amber #F5A623. Colour never stands alone: a number, icon, position or size says the same. |
| Selection | Buttons switch to the brass hover art; cards scale 1.06 against 0.94 and brighten. |
| Holds | Every hold shows a visible fill. Nothing triggers on a single frame. |
| Motion | 150-250 ms ease-out. After a hit the lost health stays visible 0.35 s, then drains. |
| Spacing | 4-unit grid; screen edge inset 24. |

### 6.2 Technology choice & global setup (final)

- **uGUI Canvas + TextMeshPro** (not UI Toolkit): sliced sprites, world-space reticles and damage numbers, and per-frame meters are simplest in uGUI.
- One root Canvas **per scene** (§5.1), all with the same settings: Screen Space - Overlay, sort order 0. `CanvasScaler`: Scale With Screen Size, reference **1920 × 1080**, Match **1.0 (height)**, Reference Pixels Per Unit **100**.
- `UiTheme` (static): sprites and icons by name, fonts, colours (§6.1), sizes. `UiPrefabBuilder` builds the prefabs: **LHAN ▸ Build ▸ Build UI Prefabs Only**, then **Build All Scenes**.
- Child canvases (each its own `Canvas` component to limit rebuilds, with the same sort order in every scene):

| Canvas | Sort | Scene |
|---|---|---|
| `HUD` | 0 | Dungeon. The Hub has only the hand chip and crank gauge, from the same prefabs. |
| `WorldOverlay` (reticles, prompts) | 1 | Hub, Dungeon |
| `Screens` | 10 | Title: Title · Hub: Hub, Ability · Dungeon: Boon, Pause, RunEnd |
| `Toasts` | 20 | Boot |
| `Fader` | 100 | Boot |

- All buttons: `Navigation = None` (Big Sur §14 rule). Mouse works in every screen for development; gestures are the primary input.

### 6.3 HUD (working style) — layout in canvas units (1920 × 1080, origin top-left)

```
┌────────────────────────────────────────────────────────────────────────────────────────────┐
│[24,24] VITALS 520×168                 [FLOOR RIBBON 560×72, x 680, y 24]    [MINIMAP 312×312]│
│ (crest)  ⛨⛨⛨⛨                          or, in a boss fight,                  at [1584,24]   │
│ (148 px) ▓▓▓▓▓▓▓▓▓▓▓▓▓> health green    [BOSS BAR 800×48 at 560,108]                         │
│          ▓▓▓▓▓▓▓▓▓▓▓▓/  stamina yellow                                                       │
│          ▓▓▓▓▓▓▓▓▓      energy blue                                                          │
│ ● 37 gold [24,200]                                                                           │
│                                  (3D view, reticle on target)                                │
│[24,872] CRANK GAUGE             [HAND CHIP 360×96, x 780, y 960]        [1504,808] CLUSTER  │
│                                                                    spell (o)   (o) secondary │
│                                                                    skill (o) (  O  ) weapon  │
│                                                                 potion (o)                   │
└────────────────────────────────────────────────────────────────────────────────────────────┘
```

| Element | Prefab path (`Assets/LHAN/Prefabs/UI/`) | Sprites | Content & behaviour |
|---|---|---|---|
| Vitals | `HUD_Vitals.prefab` | `crest_<hero>`, `bar_worn_*`, `pip_shield` | Round crest of the hero. Health bar with `6 / 6`, stamina bar, thin energy bar with its number. One shield pip per armour point (up to 8, then a number). After a hit the lost part stays visible, then drains. |
| Gold | `HUD_Gold.prefab` | `panel_tooltip`, `disc` | Coin and amount. |
| Floor label | `HUD_FloorLabel.prefab` | `header_ribbon_gold` | `Strings.FloorLabel`; the room name replaces it for 1.5 s on entry. Hidden in menus and boss fights. |
| Minimap | `HUD_Minimap.prefab` | `minimap_square_frame` | Rooms on a 56-unit pitch, corridors 8-unit brass lines. Revealed = visited or next to a visited room. Centred on the current room. |
| Crank gauge | `HUD_CrankGauge.prefab` | `panel_tooltip`, `ring` | Semicircle 0–140 RPM, needle smoothed 0.1 s; sprint zone 100–140 tinted #FF9500; text `72 RPM · 4.1 m/s`; "NO CRANK" (#C93400) when crank stale; 2 dodge pips (●/○) below, recharge fill. |
| Hand chip | `HUD_HandChip.prefab` | `panel_tooltip` | Pose name (28 px), live 21-point skeleton (UI line mesh, 2-unit lines, joints 6-unit dots, colour by pose §5.6), tracking dot green (conf ≥ 0.7) / orange (lost 0.25–1 s or conf < 0.7) / red (lost > 1 s); radial hold ring (`Image` Radial360, #FF9500) for any hold threshold (Victory 0.3 s, ThumbsUp 0.5 s, Horns 0.4 s, Pinch-hold 0.8 s, charge 0.6→1.5 s in #4CC3FF). Active-hand label "R" / "L". |
| Loadout | `HUD_Loadout.prefab` | `disc` + `minimap_circle_frame` | Big round button = active weapon, with its name below. Around it: secondary weapon (key 1), spell with energy cost, hero skill, potion with count. A dark wedge covers the spell and skill while they cool down. |
| Boss bar | `HUD_BossBar.prefab` | `boss_bar_frame`, `bar_worn_boss` | Name above, white marks at 60 % and 25 %, phase below. |
| Reticle | `World_Reticle.prefab` (WorldOverlay canvas) | ring texture | Soft-aim candidate: white 48×48; locked: red #FF453A 56×56 rotating 90°/s. Follows `AimPoint` projected to screen. |
| Interact prompt | `World_Prompt.prefab` | `panel_tooltip` | Above the interactable (screen-projected), text from §1.2, pinch glyph, hold ring when a hold is needed. |
| Toasts | `Toast.prefab` | `panel_tooltip` | Stack at top-centre below floor label (y 112), max 3, each 2.0 s, slide 200 ms. |
| Damage numbers | `World_DamageNumber.prefab` | — | 42 px, rise 60 units over 0.6 s, fade last 0.2 s; colours §2.9. Pooled (48). |

No HUD element may overlap another at 1280×720, 1920×1080, 2560×1440 and 3840×2160 (acceptance P3.7 checks rects).

### 6.4 Pause menu (working style)

```
           ┌──────────── panel_stone_ornate, 760×680, centred ────────────┐
           │  Catching Breath                                   (56 px)   │
           │  [ Resume        ]   btn_primary 480×72                        │
           │  [ Recalibrate   ]                                             │
           │  [ Restart Run   ]   (both ask: "This run is lost." —            │
           │  [ Choose Hero   ]    safe default = Cancel; Big Sur §11)      │
           │  ─────────────                                                │
           │  (volume rows come back with the sound stage, §5.10)          │
           │  Hand   [Right | Left]  toggle_off/on                          │
           │  Input  [Live rig ▾]    Live rig / Video sim / Keyboard        │
           │  Seed 184467 · F1 help                         (28 px, #6E6E73)│
           └──────────────────────────────────────────────────────────────┘
```
Background: full-screen #000000 at 55 % (no blur). Navigation: head yaw or hand height selects rows (§6.7); pinch-hold confirms; keyboard arrows + Enter; mouse.

### 6.5 Boon choice (greeting style)

```
                         Pick a Boon   (56 px, centred, y 120)
     ┌──── card 440×600 ────┐  ┌──── card ────┐  ┌──── card ────┐      gap 48, centred
     │   icon 128×128       │  │              │  │              │      panel_stone_ornate
     │   Thick Bones (42)   │  │              │  │              │      selected: brighter,
     │   COMMON (28, grey)  │  │              │  │              │      scale 1.06, others 0.94 alpha 0.7
     │   Max HP +1 and      │  │              │  │              │
     │   heal 1  (28)       │  │              │  │              │
     │   "Calcium-          │  │              │  │              │
     │    certified." (28,  │  │              │  │              │
     │    italic, #6E6E73)  │  │              │  │              │
     │   [hold ring]        │  │              │  │              │
     └──────────────────────┘  └──────────────┘  └──────────────┘
                 Look or point at a card, pinch and hold   (28 px, y 980)
```
Game time is paused (`timeScale 0`), music `Music_Boon`. Cards animate in left to right, 120 ms apart.

### 6.6 Title, Hub, Ability select and Run End (greeting style)

**Title** — a dark strip 860 wide on the left holds `HubTitle` (112), `HubSubtitle` (36), the brass divider, a PLAY button with hold bar and `TitlePrompt`; the five heroes stand in view on the right. Nothing else: calibration and tracking status belong to the Hub.

**Hub (hero select)** — the Hub is a 3D room; the overlay shows: top-centre `HeroSelectTitle` (56 px); bottom-centre status card (`panel_stone_ornate` 720×200): calibration line (`HubCalibrate` / `HubCalibrated`), tracking line ("Camera OK · Crank OK" with green/red dots), `HubPrompt` with pinch glyph; top-right plaque: `HubBestRun`, `HubWins`. No other HUD elements in the Hub except the hand chip and crank gauge (so players learn them).

*Hero card* (`panel_stone_ornate` 480×580, left edge x 36, vertically centred) shows the hero within 2.0 m, or the current hero when none is near: name (42 px) · tagline (28 px, italic) · HP, Armor, Energy rows with number and bar (bars scaled to 8, 4 and 240) · two weapon icons and the spell icon (64×64) · the two skill names (28 px).

**Arm yourself** (`LoadoutScreen`, state `Loadout`) — a dark strip 860 wide on the left with three rows (skin, melee, ranged) and a Continue button, selected on open. The fighter stands live on the right, seen from the front, holding the weapon of the selected row. Up / Down pick a row, Left / Right change it, Enter continues, Esc goes back. By hand: raise or lower the hand to a row, hold a pinch to step it.

**Ability select** — same layout, sizes and animation as Boon choice (§6.5), title `AbilityTitle`, hint `AbilityHint`. Three cards:

| Card | Content |
|---|---|
| Left | Skill 1: icon, name, `15 s cooldown`, effect line, flavor |
| Middle | Skill 2: same |
| Right | `AbilityBack`: the hero's portrait-style name card, returns to the Hub |

The last used skill is selected on open. The right card is never selected on open.

**Run End** — centred column 760 wide: icon 160×160 (Golden Trophy / RIP) · title (`VictoryTitle` / `DeathTitle`, 112 px) · quip (42 px) · stats panel (`panel_parchment_framed`, rows 28 px, tabular numbers: Hero `Crank Knight · Rally Crank`, Time `7:42`, Floor `3`, Rooms `17`, Kills `86`, Gold `143`, Seed `184467`) · boon icons row (64×64 each) · two buttons side by side, each with a hold ring: left, primary 340×84 "Choose Hero"; right, secondary 340×84 "Run it back" · credits line (28 px, #6E6E73) at y 1040. "Choose Hero" is selected on open.

### 6.7 Gesture navigation in screens (`UiPoseNavigator`)

| Screen | Select | Confirm | Back |
|---|---|---|---|
| Title | — (one button) | Pinch-hold 0.8 s | — |
| Boon choice, Ability select | Head yaw zones: < −8° left card, −8..8 middle, > 8° right card; **or** active-hand x (mirrored) thirds of the frame — the input that changed last wins | Pinch-hold 0.8 s | — |
| Pause | Head pitch zones (rows) or active-hand y position (rows spread over 0.25–0.85 of frame height) | Pinch-hold 0.8 s | both palms 1.0 s = Resume |
| Run End | Two buttons: left (Choose Hero, default) / right (Run it back) by head yaw or hand x | Pinch-hold 0.8 s | — |
| Hub | Walk within 2.0 m of a hero, or into the start portal | Pinch-hold 0.8 s | — |

Keyboard and mouse work on every screen (§2.6). Hold timers and selection use unscaled time, because several screens freeze the game.

When a screen opens, its default selection stays until the head or hand has moved to another zone; a pinch already held when it opens does not count until released.

Selection changes play `UiTick`; confirm plays `UiConfirm`. A selection must be stable for 0.2 s before it moves (prevents jitter).

### 6.8 Menu bar and windows (`Scripts/UI/Menu`)

A Mac menu bar drawn in the game's iron and brass: **Relic Run, Game, View, Window, Help**. Every command is listed in `GameMenus.cs`.

- Click, or press, drag and release. Sliding along the bar switches menus. F2 opens it by keyboard; arrows, Enter and Esc work as on a Mac.
- Always visible on menu screens. During play it hides and returns when the pointer rests on the top edge for 0.25 s, or with *View ▸ Always Show Menu Bar*.
- Game time stops while a menu or alert is open. `UiInputGate` gives a key or click to the menu, a window or the game, never to two of them.
- Commands that end a run ask first; Cancel is the default.

| Window | Opens with | Shows |
|---|---|---|
| Domestic Skins | *Window ▸ Domestic Skins*, F4 | The twenty-five Vietnamese fighters, one page each. Left drag turns, wheel zooms, double click faces front, *Wear This Skin* in the Hub and on the loadout screen |
| Keyboard Control | *Window ▸ Debug ▸ View Keyboard Control*, F3 | Every key and mouse button, lit while down, with its action (`KeyGuide`) and recent inputs |
| Webcam | *Window ▸ Show Webcam*, F5 | The mirrored picture with the hands, face and gaze found in it, or why there is no picture |
| Crank Control | *View ▸ Show Crank Control*, F6 | Pedal speed, its source, whether CrankLink answers, and a bar that pedals without a crank (stops when the window closes) |
| Hand Pose / Head Pose / Eye Pose | *View ▸ Show …*, F7 / F8 / F9 | What the game reads from the hands, head and eyes, and what it causes |

Each window is either inside the game (default) or a real macOS window: *Window ▸ Separate Windows*, the *Separate Window* button in its title bar, or
*Move into Game* on the Mac window. The choice, position and Mac window size are remembered. The Mac windows come from `Native~/MacWindows` (run
`build.sh`, then restart Unity); they never take the keyboard from the game and hide while another app is in front. Other platforms have only the
windows inside the game.

*Help ▸ How to Play* (`HowToPlay`): the game plays itself slowly from the title or hub to the end of floor 1, with captions and the keyboard on screen. It only
presses keys and moves the mouse. Esc or *Help ▸ Stop How to Play* ends it at any time and returns to the hub. The first fight runs at 60 % speed. While it
runs, `RunManager.Practice` keeps hero, look, weapons, wins and best time from being saved, and tracking uses the keyboard profile.

*Game ▸ Play with Webcam* (on by default) switches the camera off and on; keyboard, mouse and crank always work. *Game ▸ Move with Head* (off by default)
lets head and eyes steer; 0 or *Game ▸ Recalibrate Tracking* then sets straight ahead again.

A new window is a `GameWindow` subclass, one entry in `GameMenuBar.windows` and one command in `GameMenus.cs`. A new game key also needs a `KeyGuide` entry; a test checks this.

---

## 7. Unity Editor Debug & Video Simulation Tooling

All windows follow the original Big Sur skill for editor UI (13 px IMGUI, compact, one shared state, single instance via `GetWindow`, `titleContent` set in `OnEnable`, status text wraps, primary buttons at top). They share `EditorTrackingSession` (a `ScriptableSingleton<EditorTrackingSession>`), which in **Edit mode** owns its own `TrackingInputHub`-equivalent (sources + recognizer, ticked by `EditorApplication.update` at 60 Hz) and in **Play mode** forwards `TrackingInputHub.Instance`. Changing the source in any window changes it for all of them. Windows repaint at 30 Hz while data arrives (`Repaint()` from the update callback, throttled).

Common toolbar (top of every tracking window, 22 px controls):
`[Source ▾ Live Camera | Video | Recording | Play Mode Hub]  [● Start] [■ Stop]  [Recalibrate]  status text (wraps): "Bridge running · 29.7 fps · packet age 18 ms · drops 0"`

Bridge status colours: green running, orange "no data for N s" after 2 s, red "Bridge exited (code X): <last stderr line>" with a **Show Log** button (opens the bridge stderr capture, last 500 lines).

### 7.1 `LHAN ▸ Tracking ▸ Hand Pose Tracking` (`HandPoseTrackingWindow`, shortcut ⌥⌘1)

Layout (min size 900 × 560):
```
[toolbar]
┌ Preview 640×360 (LHP1 JPEG) ─────────────────┐ ┌ Inspector 240 wide ─────────────┐
│ both hands drawn: bones 2 px, joints 5 px     │ │ Active hand: Right               │
│ colour = joint confidence (red 0 → green 1)    │ │ Right ▸ conf 0.93 · size 0.081   │
│ label at wrist: "R · FIST 0.88"                │ │   Thumb  ▓▓▓░░ 0.62              │
│ face rect (thin grey)                          │ │   Index  ▓░░░░ 0.12              │
└───────────────────────────────────────────────┘ │   Middle ░░░░░ 0.03  …           │
┌ Timeline (last 10 s) ─────────────────────────┐ │   Pinch dist 0.71                │
│ stable pose strip per hand (colour per pose)   │ │   Raw pose  FIST (0.88)          │
│ confidence line                                │ │   Stable    FIST · 1.42 s        │
└───────────────────────────────────────────────┘ │   Reject    —                    │
┌ Actions log (last 50, newest first) ──────────┐ │ Left ▸ (same, greyed if lost)    │
│ 12:04:31.220  RangedHoldStart (Right)          │ │ ▸ Advanced (thresholds, r/o)     │
└───────────────────────────────────────────────┘ └──────────────────────────────────┘
Bottom bar: [● Record .lhtrec] [Open Recording…] [Clear Log]   "Keys: R record, L clear"
```
Data fields per hand: chirality, observation confidence, handSize, five extension values (bars + numbers), pinch distance, raw classified pose + confidence, stable pose + held seconds, reject reason, active-hand flag, IK weight (Play mode only), mirrored target T (Play mode only). Record writes to `Assets/LHAN/Tests/Recordings/<yyyyMMdd-HHmmss>.lhtrec` (choose path with `EditorUtility.SaveFilePanel`).

### 7.2 `LHAN ▸ Tracking ▸ Head Tracking` (`HeadTrackingWindow`, ⌥⌘2) and `LHAN ▸ Tracking ▸ Eye Tracking` (`EyeTrackingWindow`, ⌥⌘3)

**Head Tracking** (min 760 × 520): preview 480×270 with face rect and a yaw/pitch arrow from the face centre; three stacked 10-second graphs (yaw, pitch, roll; ±45° range) with the calibrated neutral line, dead-zone band (±5° yaw) and full-turn lines (±25°); numeric readouts: raw yaw/pitch/roll, calibrated relative values, EMA-smoothed yaw, steering turn rate (°/s, with a horizontal bar −140..140), camera pitch output, face confidence, packet age; event markers on the roll graph for side dodges (triangles) with refractory shading; buttons Recalibrate, Reset Graphs.

**Eye Tracking** (min 760 × 520): preview 480×270 cropped/zoomed ×2 on the eye region (from face rect) with pupil and eye contour points; left/right eye openness bars + 10 s graph with the 0.25 closed threshold line and blink classifier state (`Open`, `Blink (ignored)`, `LongBlink → BackDodge`); gaze plot 200×200 (unit circle, raw point grey, smoothed point orange, 1 s trail, calibrated centre cross); readouts: raw gaze, smoothed gaze, aim yaw offset (°), camera lead (°), current lock target name and lock timer (Play mode), mouth open bar, confidence.

### 7.3 `LHAN ▸ Simulation ▸ Video Simulator` (`VideoSimulatorWindow`, ⌥⌘4)

Purpose: drive the whole pipeline from prerecorded footage instead of a live camera; the native bridge decodes the video and runs Vision, so results match the live path exactly.

Layout (min 820 × 600):
```
[ Clips ▾ ]  Bundled: gestures_woman_1080p.mp4 (13 s, 25 fps) | gestures_man_suit_1080p.mp4 (32 s, 24 fps) | Recent… | Custom…
[ Open Custom Video… ]  [ Use Live Camera ]  [x] Apply to Play Mode
┌ Preview 640×360 (LHP1, landmarks + face overlay as in 7.1) ┐
└────────────────────────────────────────────────────────────┘
[⏮ -1f] [▶ Play / ❚❚ Pause] [+1f ⏭]   ──────●──────────  04.36 / 13.00 s   [x] Loop   Rate [1.0× ▾]
Status: "Video · bridge 24.0 fps · gestures_woman_1080p.mp4"
Live classification strip: stable pose per hand, head yaw, gaze x, crank (keyboard)
[ Record to .lhtrec ]  [ Play Recording… ]
Hint: "Space play/pause · ←/→ step · L loop · O open"
```
Controls → actions:

| Control | Action |
|---|---|
| Bundled clip | Path = `Path.GetFullPath(Path.Combine(Application.dataPath, "../scripts/vision_hand/test_videos/<file>"))` (read-only use; files are never copied or modified). Sends `OpenVideo` + `Play`. |
| Open Custom Video… | `EditorUtility.OpenFilePanel("Choose a video", EditorPrefs.GetString("LHAN.Sim.LastDir", Application.dataPath), "mp4,mov,m4v")`; sends `OpenVideo`; adds to Recent (max 8, `EditorPrefs` key `LHAN.Sim.Recent`). |
| Use Live Camera | Sends `UseCamera`. |
| Play / Pause | `Play` / `Pause`. |
| ±1 frame | Pauses, then `StepFrame(±1)`. |
| Scrub slider | While dragging: `Seek(t)` at most every 100 ms; bridge processes the seeked frame immediately so the overlay updates. |
| Loop | `SetLoop`. |
| Rate | 0.25×, 0.5×, 1.0×, 1.5×, 2.0× → `SetRate`. |
| Apply to Play Mode | When on, entering Play mode sets `TrackingInputHub` to `Profile_VideoSim` with this video path (and back to the saved profile when Play mode exits). |
| Record to .lhtrec | Records incoming `LHT1` packets while playing (used to create golden test recordings: P2.5). |
| Play Recording… | Switches source to `RecordingSource` with the chosen file (no bridge needed — works on CI). |

Time display comes from `LHS1` status (`time / duration`); the slider never fights the user's drag (Big Sur §11 pending-change rule: ignore status time for 300 ms after a user seek).

**Notes on additional reference videos** (optional, not in the repo): put extra clips anywhere and open them with *Open Custom Video…*. Good extra cases to test: (1) one person, both hands, signing slowly at 1 m (clean baseline); (2) low light / backlit window (confidence drop); (3) hand partly out of frame (tracking-loss rules); (4) glasses and head turns ±30° (head/eye robustness); (5) fast fist ↔ point switching (debounce). Free sources: Pexels videos (search "sign language", "hand gestures close up", "person talking to camera"); keep clips ≤ 60 s, ≤ 1080p.

### 7.4 Other editor menus

| Menu | Class | Purpose |
|---|---|---|
| LHAN ▸ Assets ▸ Import From itch-assets | `ItchImporter` | §4.1 |
| LHAN ▸ Assets ▸ Bake Weapon Icons | `IconBaker` | §4.8 |
| LHAN ▸ Build ▸ Rebuild Data Assets | `DataAssetFactory` | §5.8 |
| LHAN ▸ Build ▸ Rebuild Prefabs | `PrefabFactory` + `AnimatorFactory` + `UiPrefabBuilder` | §4.3, §4.4, §6.3 |
| LHAN ▸ Build ▸ Build All Scenes | `SceneBuilder` | Builds `Boot`, `Title`, `Hub` and `Dungeon` (§5.1). |
| LHAN ▸ Build ▸ Scenes ▸ Boot / Title / Hub / Dungeon | `SceneBuilder` | Rebuilds that scene only. |
| LHAN ▸ Dungeon ▸ Floor Preview | `FloorPreviewWindow` | Seed field + floor 1–3 + Generate; draws the grid graph (room type icons, edges, depth numbers, template id + rotation), "Build in Scene" button (Edit mode preview under a temporary root), "Random Seed", plan hash. |
| LHAN ▸ Dungeon ▸ Validate Room Templates | `RoomTemplateValidator` | §3.5 rules; reports per template. |
| LHAN ▸ Help ▸ Open Design Doc | — | Opens this file. |

---

## 8. Implementation Work Order

Rules for every ticket: work only inside `Assets/LHAN/`; keep `.meta` files with assets; after any C# change check the Unity console for compile errors (zero errors, zero new warnings from `LHAN.*`); English only; values come from this document. "Done" = every acceptance item is true.

### Phase 0 — Groundwork (prerequisite for all phases)

| ID | Ticket | Files | Depends | Acceptance (pass/fail) |
|---|---|---|---|---|
| P0.1 | Move legacy LHAN content | `AssetDatabase.MoveAsset` of `Scripts/CrankKnight`, `Scripts/UI`, `Editor/LHANSetup.cs`, `Scenes/LHAN.unity`, `Art/`, `Resources/` → `Assets/LHAN/Legacy/…` | — | GUIDs unchanged (diff of `.meta` guid lines = 0); project compiles; `Legacy/Scenes/LHAN.unity` opens without missing scripts. |
| P0.2 | Assemblies & folders | `Scripts/LHAN.Runtime.asmdef`, `Editor/LHAN.Editor.asmdef`, `Tests/EditMode/LHAN.Tests.EditMode.asmdef`, empty folders from §5.1, `Assets/LHAN/.gitignore` | P0.1 | Compiles; required packages present (else report and stop); `git status` shows no files under `Imported/Resources/`. |
| P0.3 | Core | `Core/Rng.cs`, `RunContext.cs`, `RunStats.cs`, `GameEvents.cs`, `AssetKeys.cs`, `Strings.cs` (UI folder), `GameRoot.cs` | P0.2 | EditMode test: `Rng.Derive(1,1,Layout)` stable across runs (golden value recorded in the test); `Strings` has every ID in §1.2. |
| P0.4 | Asset importer | `Editor/Import/ItchImporter.cs`, `ImportManifest.json`, `LHANImportPostprocessor.cs` | P0.2 | Menu runs from a clean clone, imports all files of §4.3–4.7 (count logged = manifest count, 0 failed); re-run imports 0 (idempotent); dungeon floor/wall bounds asserted 4 m; music OGGs stream. |

### Phase 1 — Third-person view, arm/hand mirroring, macOS Vision + head/eye/crank pipeline

| ID | Ticket | Files | Depends | Acceptance |
|---|---|---|---|---|
| P1.1 | Native bridge | `Native~/LHANVision/main.swift`, `build.sh`, `README.md` | P0.2 | `build.sh` exits 0; `lhan-vision --video <woman clip> --loop` sends `LHT1` ≥ 20 packets/s with face present in ≥ 90 % and ≥ 1 hand in ≥ 60 % of packets (checked by P1.3's test harness); responds to `Ping`; exits within 10 s of missing pings. |
| P1.2 | Tracking data layer | `Tracking/ITrackingSource.cs`, frames, `TrackingSnapshot.cs`, `TrackingProfile.cs`, `TrackingInputHub.cs`, `BridgeProtocol.cs` (parse/build LHT1/LHC1/LHS1/LHP1), 4 profile assets | P0.3 | EditMode tests: round-trip build→parse of each packet type is byte-exact; merge priority rule (§5.3) verified with fake sources. |
| P1.3 | Sources | `VisionBridgeSource.cs`, `BridgeProcess.cs`, `CrankHttpSource.cs`, `RecordingSource.cs`, `KeyboardMouseSource.cs` | P1.1, P1.2 | Play mode with `Profile_VideoSim`: hub `Current.Right.Valid` true within 3 s; stopping Play kills the bridge (no `lhan-vision` process after 2 s); `CrankHttpSource` parses the three JSON shapes (tests with fixed strings); unplugged crank → RPM decays to 0 per §2.4. |
| P1.4 | Gesture recognition | `Gestures/HandPoseClassifier.cs`, `PoseDebouncer.cs`, `GestureRecognizer.cs`, `HeadGestureDetector.cs`, `OneEuroFilter.cs`, `TrackingCalibration.cs` | P1.2 | EditMode tests with synthetic hands: each of the 8 poses classified correctly from canonical landmark sets; debounce frame counts exact; hold timings (Victory 0.30 s, ThumbsUp 0.50 s, Horns 0.40 s, Pinch tap/hold, charge 0.6/1.5/4.0 s) fire at the right frame ±1; loss rules §2.4 table rows each covered by a test; side-dodge and long-blink detectors pass/fail cases. |
| P1.5 | Player locomotion & steering | `Player/CrankLocomotion.cs`, `SteeringController.cs`, `PlayerController.cs`, `PlayerStateMachine.cs` | P1.4 | Speed table §2.8 matches ±0.05 m/s (test); turn rate at yawRel 15° = 140 × 0.5^1.5 ≈ 49.5 °/s (test); sprint enters after 0.6 s at ≥ 100 RPM; state machine transitions of §1.7 covered by tests. |
| P1.6 | Knight prefab & animator | `PrefabFactory` (player part), `AnimatorFactory` (CrankKnight.controller), `Player/CrankKnight.prefab` | P0.4 | Prefab has every component of §5.6; locomotion blend visibly walks/runs; upper-body layer plays an attack while legs run (screenshot by a subagent); no missing clips. |
| P1.7 | Third-person camera | `Player/ThirdPersonCameraRig.cs` | P1.5 | Constants §5.6 present; camera never inside a wall in a scripted walk along all four walls of a test room (raycast check every frame); FOV changes on sprint. |
| P1.8 | Arm mirroring | `Player/ArmMirror.cs`, `TwoBoneIK.cs` | P1.4, P1.6 | With the woman clip: right-arm IK weight reaches 1 when her right hand is up; knight's hand world position tracks image motion direction (raising hand in clip → hand bone y increases; correlation ≥ 0.8 over the clip); arm never hyper-extends (|T − shoulder| ≤ 0.98 L); pose glow colours per §5.6. |
| P1.9 | Phase-1 sandbox scene flow (`RelicRun.unity` is replaced in Phase 6) | `SceneBuilder` (scene skeleton only), test room from `C01` | P1.5–P1.8 | Open `RelicRun.unity`, press Play with `Profile_KeyboardOnly`: W moves, A/D turn, Q/E/S dodge, mouse buttons swing/aim; with `Profile_VideoSim`: knight arm mirrors the clip. Console clean. |

### Phase 2 — Editor debug windows & video simulation

| ID | Ticket | Files | Depends | Acceptance |
|---|---|---|---|---|
| P2.1 | Shared editor session | `Editor/Tracking/EditorTrackingSession.cs`, `TrackingDrawing.cs` | P1.3 | Edit mode: starting from any window starts exactly one bridge; all windows show the same source; leaving Edit→Play hands over without a second bridge. |
| P2.2 | Hand Pose Tracking window | `HandPoseTrackingWindow.cs` | P2.1 | Every field of §7.1 present; landmarks overlay aligns with the preview (visual check by subagent screenshot); Record produces a readable `.lhtrec`. |
| P2.3 | Head Tracking window | `HeadTrackingWindow.cs` | P2.1 | §7.2 fields and graphs present; turn-rate bar matches `HeadGestureDetector.SteeringTurnRate` to 0.1 °/s. |
| P2.4 | Eye Tracking window | `EyeTrackingWindow.cs` | P2.1 | §7.2 fields present; blink classifier state updates; gaze plot moves with the woman clip. |
| P2.5 | Video Simulator window | `VideoSimulatorWindow.cs` | P2.1 | Both bundled clips play, pause, step, scrub, loop, change rate; custom file via `OpenFilePanel` works; Apply-to-Play-Mode switches the hub profile and restores it on exit; golden recordings `Tests/Recordings/woman_1080p.lhtrec` and `man_suit_1080p.lhtrec` committed (≤ 2 MB each). |
| P2.6 | Recording-based regression tests | `Tests/EditMode/GoldenRecordingTests.cs` | P2.5 | Replaying each golden file through the recognizer yields the same stable-pose timeline as the stored expectation JSON (`<name>.expected.json`) — test passes without the bridge. |

### Phase 3 — UI overhaul + modded UI skill copy

| ID | Ticket | Files | Depends | Acceptance |
|---|---|---|---|---|
| P3.1 | Modded skill copy (superseded by §6.1) | `Docs/Skills/` | — | File exists with the §6.1 changes; original `/Users/lehoangan/Downloads/big-sur-ui/SKILL.md` unchanged (checksum before/after). |
| P3.2 | Theme & font | `UI/UiTheme.cs`, TMP font generation in `ItchImporter` | P0.4 | Every sprite key in §4.6 resolves; font renders crisp at 28/42/56/112 (zoomed screenshot check by subagent: no blurred edges). |
| P3.3 | HUD | `HudController.cs`, `CrankGauge.cs`, `HandPoseChip.cs`, `Minimap.cs`, loadout/vitals/gold/floor label/boss bar components, prefabs `Prefabs/UI/HUD_*.prefab` (built by `UiPrefabBuilder`) | P3.2, P1.4 | All elements of §6.3 at the listed rects; values update from `GameEvents`; minimap reveal rule correct in a generated floor (test with plan fixture). |
| P3.4 | Screens | `HubScreen.cs`, `BoonChoiceScreen.cs`, `PauseMenu.cs`, `RunEndScreen.cs`, `Toasts.cs`, `Prompt.cs`, `WorldReticle.cs`, `DamageNumbers.cs` | P3.3 | Layouts per §6.4–6.6; each screen fully operable by keyboard, mouse and gestures (Video sim or keyboard pose keys); restart confirm defaults to Cancel. |
| P3.5 | Gesture UI navigation | `UiPoseNavigator.cs` | P3.4, P1.4 | §6.7 rules; selection stable 0.2 s; pinch-hold 0.8 s confirm with visible ring. |
| P3.6 | UI audio hooks | `ProcSfx` UI subset | P3.4 | `UiTick`/`UiConfirm` play on selection/confirm. |
| P3.7 | Overlap & scale check | `Tests/EditMode/UiLayoutTests.cs` | P3.3, P3.4 | At 1280×720, 1920×1080, 2560×1440, 3840×2160 no two HUD rects overlap and all text fits (TMP `isTextOverflowing == false`). |

### Phase 4 — Complete randomized start-to-end roguelike loop & polish

| ID | Ticket | Files | Depends | Acceptance |
|---|---|---|---|---|
| P4.1 | Data assets | `DataAssetFactory` + all `ScriptableObjects/**` | P0.3 | Every row of §2.10–§2.18, §3.2, §3.6 exists as an asset with matching values (test samples ≥ 1 field per asset). |
| P4.2 | Graph generator | `Dungeon/DungeonGraphGenerator.cs`, `FloorPlan.cs` | P4.1 | Tests over seeds 1–200 × floors 1–3: room counts per recipe; exit is a dead end on the main path; Loot/Special off main path; no adjacent champions; ≥ 5 rooms; identical plan hash on repeated runs; fallback never needed for ≥ 95 % of seeds (log). |
| P4.3 | Room & corridor building | `RoomBuilder.cs`, `CorridorBuilder.cs`, `DoorController.cs`, `RoomTemplateValidator.cs`, `FloorPreviewWindow.cs` | P4.2, P0.4 | All templates validate; a built floor has no gaps (subagent screenshot from top view) and every door connects to a corridor; build < 150 ms. |
| P4.4 | Combat core | `Combat/*` (Health, DamageInfo, StatusEffects, WeaponRunner, MeleeHitbox, Projectile, ProjectilePool, SpellCaster, AimResolver, Inventory, HeroSkill) | P1.9, P4.1 | Each weapon and spell from §2.10–2.11 fires with the right damage/rate/cost (play-mode tests against a dummy `IDamageable`); soft-aim and lock rules §2.5 tested. |
| P4.5 | Enemies & waves | `EnemyBrain.cs`, `EnemyAttacks.cs`, `WaveDirector.cs`, `RoomFlowField.cs`, enemy prefabs | P4.3, P4.4 | Each enemy's telegraph/recovery timings match §2.14 ±1 frame; wave budgets filled per §3.8; doors lock/unlock correctly; max 12 alive. |
| P4.6 | Bosses | `RattlebonesBrain.cs`, `HexleyBrain.cs`, boss prefabs | P4.5 | Phase thresholds trigger at 60 % / 25 %; each listed move runs; boss defeat → Victory. |
| P4.7 | Loot, shop, events, boons | `Loot/*`, `Interactables/*`, boon application in `PlayerVitals`/`Inventory` | P4.4 | Chest/shop/event tables match §2.17–2.18 (statistical test, 10 000 rolls, each weight within ±2 %); every boon effect unit-tested. |
| P4.8 | Run loop | `RunManager.cs` full state machine, Hub build | all above | A scripted bot run (keyboard source, god-mode off, auto-aim, fixed seed 12345) completes Hub → F1 → F2 → F3 → Victory; run duration 5–10 min of game time; Death path and instant restart (< 1.0 s) verified. |
| P4.9 | Audio (**music part deferred**, §5.10; sound effects now) | `AudioManager.cs`, `MusicDirector.cs`, `ProcSfx.cs`, mixer | P4.8 | Every event in §5.10 plays its track/SFX with the listed fade (log assertions); missing OGG (not imported) → warning once, game continues silent. |
| P4.10 | Atmosphere & polish | Volume profile, lights, fog per floor, VFX (`VfxTextures`, particles), screen shake, damage numbers, hit flash | P4.8 | §3.9 values applied; ≥ 60 fps on an M-series Mac at 1920×1080 in the boss room with 12 enemies (Profiler capture by subagent); console clean during a full run. |

### Phase 5 — Title, hero select and ability select (added in v1.1)

Changes behaviour built in P1.6, P3.4, P4.1, P4.4 and P4.8. Where an earlier ticket disagrees with this phase, this phase wins.

| ID | Ticket | Files | Depends | Acceptance |
|---|---|---|---|---|
| P5.1 | Hero and skill data | `Combat/HeroDef.cs`, `HeroSkillDef.cs`, `DataAssetFactory`, `ScriptableObjects/{Heroes,Skills}/` | P4.1 | 5 hero and 10 skill assets match §2.12 and §2.20; every hero has 2 skills, one melee and one ranged weapon; `rally_crank` keeps its GUID. |
| P5.2 | Hero models | `PrefabFactory`, `Prefabs/Heroes/*`, `PlayerController.ApplyHero` | P5.1 | Each hero walks, attacks, casts and mirrors arms with no missing clips or detached weapons (subagent screenshot per hero); swapping 20 times leaks no objects. |
| P5.3 | Hero skills | `Combat/HeroSkill.cs` | P5.1 | Each of the 10 skills has a test for effect, duration and cooldown; Rally Plus shortens every skill's cooldown. |
| P5.4 | Flow states | `RunState.cs`, `RunManager.cs`, `RunContext.cs`, `SaveData.cs` | P5.1 | Every §1.6 transition is tested; Run it back keeps hero and ability; Choose Hero returns to the Hub; last hero and ability survive a relaunch. |
| P5.5 | Screens | `TitleScreen.cs`, `HubScreen.cs`, `AbilitySelectScreen.cs`, `RunEndScreen.cs`, `PauseMenu.cs`, `HudVitals.cs`, `UiPrefabBuilder` | P5.4 | Layouts per §6.6; each operable by gesture, keyboard and mouse; `UiLayoutTests` cover the new screens and an 11-heart row. |
| P5.6 | Hub hero select | `Interactables/Npc.cs`, Hub build in `RunManager` | P5.2, P5.4 | The 4 unplayed heroes stand on the `N` tiles; pinch-hold swaps, pinch tap talks; no hero ever appears twice. |
| P5.7 | Full loop check | — | P5.1–P5.6 | Bot run, once per hero, with `Profile_KeyboardOnly`: Title → Hub → Ability → F1 → F2 → F3 → Run End → Hub. A person also completes the §2.6 loop on keyboard and mouse with camera and crank unplugged. Console clean. |

### Phase 6 — Split the single scene (added in v1.2)

The code still builds one scene, `RelicRun.unity`, that holds the whole game. This phase replaces it with the four scenes of
§5.1. Where an earlier ticket disagrees with this phase, this phase wins. `RelicRun.unity` stays playable until P6.5.

| ID | Ticket | Files | Depends | Acceptance |
|---|---|---|---|---|
| P6.1 | Scene loading | `Core/SceneFlow.cs`, `Core/SceneContext.cs`, `GameRoot.cs` | P5.4 | Steps 1–6 of §5.1 run in order; a second `Load` during a load returns `false`; at most one content scene is loaded; `GameRoot` no longer uses `DontDestroyOnLoad` or sets fog and ambient. |
| P6.2 | Scene builders | `SceneBuilder.cs`, `UiPrefabBuilder.cs`, `Scenes/{Boot,Title,Hub,Dungeon}.unity` | P6.1 | Each scene has exactly the objects of §5.1; re-running keeps GUIDs; the build list has the four scenes at 0–3 and keeps other entries; no cross-scene references. |
| P6.3 | Run flow across scenes | `RunManager.cs`, UI screens, code that finds the player with `FindFirstObjectByType` | P6.2 | Every **Load** row of §1.6 changes scene, and no other row does; restart stays in `Dungeon` and takes < 1.0 s; scene changes take < 1.5 s. |
| P6.4 | Play from any scene | `SceneContext.cs`, `SceneFlow.cs` | P6.3 | Play works from each of the four scenes with `Profile_KeyboardOnly`; each has one Boot, one `AudioListener` and one `EventSystem`; console clean. |
| P6.5 | Remove the old scene | `Scenes/RelicRun.unity` | P6.4 | The P5.7 loop passes from `Boot`; 10 Hub ↔ Dungeon round trips leave no extra objects or `GameEvents` listeners; nothing references `RelicRun`; the scene is deleted. |

---

## Appendix A — Acceptance glossary

- **Subagent screenshot check**: per project `CLAUDE.md`, screenshots are taken by a builder/verifier subagent, which reports pass/fail in text.
- **±1 frame**: at 60 fps game time (16.7 ms) unless stated.
- **Console clean**: no errors; no warnings originating from `LHAN.*` namespaces.

## Appendix B — Number index (quick lookup)

| System | Key numbers |
|---|---|
| Heroes (HP / Armor / Energy) | Crank Knight 6/4/180 · Barbarian 8/2/140 · Mage 4/3/240 · Ranger 5/4/180 · Rogue 5/3/160 · 2 skills each |
| Player | Armor regen 2.5 s / 0.8 s · Energy (+3/s out of combat, orb +8) · i-frames 0.8 s · 2 dodges, 2.0 s recharge, 3.5 m / 0.25 s |
| Crank | dead 12 RPM · walk max 4.8 m/s at 90 · sprint ≥ 100 RPM for 0.6 s · cap 6.5 m/s at 120 · EMA 0.30 s · accel 9 / brake 10 / coast 7 m/s² |
| Head | dead 5° · full 25° · 140 °/s · roll flick 8°→18° in 0.25 s |
| Eyes | gaze EMA 0.15 s · aim offset 20° · cone 30° · lock 0.5 s / break 1.0 s · long blink 0.35–0.90 s |
| Gestures | enter 3 frames · leave 4 / 6 frames · conf 0.55 · pinch 0.28/0.40 · charge 0.25 / 0.60 / 1.50 / 4.00 s · swap 0.30 s · potion 0.50 s · skill 0.40 s · confirm 0.80 s |
| Scenes | Boot (persistent) + one of Title / Hub / Dungeon · fade 0.2 s out, 0.2 s in · change < 1.5 s · restart < 1.0 s, no load |
| Rooms | tile 4 m · pitch 40 m · rooms 5/7/9 tiles · grid 9×9 |
| Bosses | Rattlebones 520 HP · Hexley 460 HP · phases 60 % / 25 % |
