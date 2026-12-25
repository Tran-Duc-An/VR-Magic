# Campaign mode: Four Wars

Version 0.3, 24 December 2026. Status: **all four battles are built and playable from the title screen, in simple shapes and with stand-in soldiers.**

Menus, transitions and guidance are described in `docs/UX_FLOW.md`. For now every battle is shown in daylight; the moods below come back when `Everywhere` in `Resources/LHAN/Daylight.asset` is switched off.
Only a test bot has played them so far. Section 12 lists what is built, what is a stand-in and what is still open.

This document describes a new campaign mode for RELIC RUN, from the menu to the final ending. It adds to the main design document,
[GAME_DESIGN_AND_ARCHITECTURE.md](../Assets/LHAN/Docs/GAME_DESIGN_AND_ARCHITECTURE.md) (called "GDD" below). Where this document says nothing,
the GDD rules apply. The random dungeon mode does not change.

All numbers here are starting values to test in play. When one changes, change it here first.

## Contents

1. [The idea](#1-the-idea)
2. [How a player goes through it](#2-how-a-player-goes-through-it)
3. [Rules shared by all battles](#3-rules-shared-by-all-battles)
4. [Battle 1: Nhu Nguyet, 1077](#4-battle-1-nhu-nguyet-1077)
5. [Battle 2: Bach Dang, 1288 (full detail)](#5-battle-2-bach-dang-1288-full-detail)
6. [Battle 3: Chi Lang, 1427](#6-battle-3-chi-lang-1427)
7. [Battle 4: Thang Long, 1592](#7-battle-4-thang-long-1592)
8. [Enemies and bosses](#8-enemies-and-bosses)
9. [Look and art](#9-look-and-art)
10. [Screens and text](#10-screens-and-text)
11. [How it fits the code](#11-how-it-fits-the-code)
12. [What is built and what is next](#12-what-is-built-and-what-is-next)
13. [How we know it works](#13-how-we-know-it-works)
14. [Risks and open decisions](#14-risks-and-open-decisions)
15. [History: what is real and what is invented](#15-history-what-is-real-and-what-is-invented)

---

## 1. The idea

**Pedal through four battles that shaped Vietnam. Each battle has one idea the player will remember.**

| # | Battle | Player's side | Enemy | Core idea | Big moment |
|---|---|---|---|---|---|
| 1 | Nhu Nguyet, 1077 | Ly | Song | Hold the wall | The floating bridge burns |
| 2 | Bach Dang, 1288 | Tran | Yuan | Survive the tide | The river drains and the stakes appear |
| 3 | Chi Lang, 1427 | Lam Son | Ming | Spring the ambush | The enemy follows you into the marsh |
| 4 | Thang Long, 1592 | Le and Trinh | Mac | Break the citadel | The brick wall falls |

### Design rules

1. **One idea per battle.** If a feature does not support the core idea, leave it out.
2. **Same body controls everywhere.** Nothing new to learn with the hands, head or pedals.
3. **The place is the special weapon.** Tide, wall, marsh and fire make each battle different, not new button moves.
4. **Respect the history.** Enemies are soldiers, not monsters. Each battle ends with a card saying what really happened.
5. **Readable without sound.** Sound is off in the current build, so every warning must be visible.
6. **Rest matters.** The player is pedalling. A fight is always followed by a rest.

### Dungeon mode and campaign mode

| | Dungeon (exists) | Campaign (new) |
|---|---|---|
| Goal | Replay with random rooms and loot | Finish four battles |
| Map | Generated from a seed | Built by hand, the same every time |
| Character | Any hero | A soldier of that war |
| Upgrades | Boons, gold, shops, chests | One boon at each checkpoint; no gold or shops |
| Losing | Start again | Continue from the last checkpoint |
| Length | About 8 minutes | About 9 minutes per battle |

---

## 2. How a player goes through it

```mermaid
flowchart TD
    A[Title screen] -->|Dungeon Run| B[Hub: pick a hero]
    B --> C[Dungeon mode]
    B -->|main menu| A
    A -->|Campaign| D[Campaign map]
    D -->|back| A
    D --> E[Battle briefing]
    E --> F[Start area]
    F --> G[Fight area 1]
    G --> H[Checkpoint: rest and boon]
    H --> I[Fight area 2: the big moment]
    I --> J[Checkpoint: rest and boon]
    J --> K[Fight area 3]
    K --> L[Checkpoint: rest and boon]
    L --> M[Boss]
    M --> N[Ending and history card]
    N --> D
    G -->|defeat| O[Defeat screen]
    I -->|defeat| O
    K -->|defeat| O
    M -->|defeat| O
    O -->|try again| P[Last checkpoint]
    O -->|leave| D
```

1. **Title screen.** Dungeon Run and Campaign are its first two rows. See "Title screen" below. The campaign does not go through the Hub, because each battle has
   its own soldier and there is no hero to pick.
2. **Campaign map.** A map of Vietnam with four markers. Only battle 1 is open at first. Winning a battle opens the next one. Finished battles can be
   replayed at any time.
3. **Briefing.** One picture, three short sentences, the soldier you will play, and a Start button.
4. **Battle.** Start area, three fight areas, boss. Section 3 has the shared rules.
5. **Ending.** The big image of the victory, then a history card, then back to the map.
6. **Campaign end.** After battle 4, a closing screen shows all four soldiers side by side. Text: "Four wars. Five hundred years. One land."

For development, all four battles can be opened from an editor menu. While only Bach Dang exists, it is open from the start and the other three
markers say "Coming later".

### Title screen

```
        RELIC RUN
   -------------------
   [   DUNGEON RUN   ]   Random rooms, any hero
   [    CAMPAIGN     ]   Four historic battles
   Pinch and hold, or press Enter
```

| Topic | Rule |
|---|---|
| Buttons | Dungeon Run replaces today's PLAY button. Campaign sits right under it. |
| Choosing | Up and Down keys, the existing hand controls for moving between choices, or a mouse click |
| Confirming | Same as today: pinch-hold 0.8 s, Enter or click |
| Selected on open | Campaign the first time, then the mode played last |
| Before Bach Dang is playable | The Campaign button is hidden and Dungeon Run is the only choice |

### Moving between modes

The title screen used to appear only once per launch (GDD §1.3). With two modes, players need a way back to it.

| From | Way back |
|---|---|
| Campaign map | Back button, or Esc |
| Hub | "Main Menu" option |
| Dungeon run | Return to Hub, then Main Menu, or the top menu bar |
| Battle | Pause, then "Leave battle", which opens the campaign map |
| Top menu bar | Game > Return to Main Menu. It warns first if a run or battle would be lost |

During a battle, the menu bar shows "Return to Campaign Map" instead of "Return to Hub", and "Restart Battle" instead of "Restart Run". The menu bar
is never the only way to do something, because it is awkward to use while pedalling.

---

## 3. Rules shared by all battles

### 3.1 Shape of a battle

| Part | Purpose | Target time |
|---|---|---|
| Start area | Look around, no enemies | 0:20 |
| Fight area 1 | Teach the place gently | 1:00 |
| Checkpoint and ride | Rest, choose a boon | 0:25 |
| Fight area 2 | The core idea and the big moment | 2:15 |
| Checkpoint and ride | Rest, choose a boon | 0:25 |
| Fight area 3 | Use what you learned under pressure | 1:30 |
| Checkpoint and ride | Rest, choose a boon | 0:25 |
| Boss | A duel, using the place | 1:45 |
| Ending | Victory image and history card | 0:30 |
| **Total** | | **about 8:35** |

These times are estimates. The first playable version must measure them.

### 3.2 Fight areas

- Each fight area is a flat rectangle, at most 36 × 36 m, because enemy movement works on a flat grid.
- The area closes when the player is 2.5 m inside, as dungeon rooms do. Closing is shown by something natural: a gate, shields, fire or a boat.
- It opens again when the last enemy is beaten.
- Every area has an 8 m wide clear lane from entrance to exit.
- Enemies come to the player, so nobody must pedal during a fight (GDD §1.5).
- At most 12 living enemies. Bigger armies are scenery.

### 3.3 Between areas

- Paths are 8 m wide and about 40 m long. At 75 RPM (3.95 m/s) that is about 10 seconds of riding.
- No enemies on paths. This is the place for views and story.
- Paths are flat or have slopes under 10°, with no steps above 0.3 m.

### 3.4 Checkpoints

A checkpoint is a war banner after each fight area. When the player reaches it:

1. The banner rises. Health, armour, energy, stamina and dodge charges are filled.
2. Time stops and the player picks 1 of 3 boons on the existing boon screen. This is also a leg rest.
3. The game saves the checkpoint for this play session.

After defeat, "Try again" restarts at the last banner with the boons and potions the player had there. Any fight after it starts from its first wave.
Closing the app keeps finished battles but not a checkpoint inside a battle.

The boon list leaves out Gold Rush (`b_gold_rush`), because the campaign has no gold or shops, and Magnet (`b_magnet`), because it only
helps with pickups and gold.

### 3.5 The player's soldier

The campaign uses one soldier per battle, so the character always fits the war. They share the same stats, so difficulty comes from the battle.

| Stat | Value |
|---|---|
| Health / armour / energy | 6 / 4 / 180 (same as Crank Knight) |
| Potions at the start | 2 Red Potions |

| Battle | Soldier | Model | Melee | Ranged |
|---|---|---|---|---|
| 1 | Ly Guard | `v_ly` (exists) | Tassel Spear | Pocket Crossbow |
| 2 | Tran Vanguard | `v_tran` (exists) | Curved Saber | Long-ish Bow |
| 3 | Lam Son Fighter | `v_nguyen` for now; `v_lamson` is **still to be made** | Long Glaive | Long-ish Bow |
| 4 | Le Revival Soldier | `v_letrunghung` (exists) | Curved Saber | Pocket Crossbow |

Not built yet: replaying a finished battle with any skin.

**Spells and skills.** Hand gestures are the heart of the game, so they stay. In the campaign they look like battlefield tools instead of magic. The
rules, damage and gestures are the same; only names and effects change. **Not built yet:** the battles still use the dungeon names and effects.

| Existing ability | Campaign version |
|---|---|
| Ember Burst (open palm, hold, release) | Fire Pot: throw a clay pot of burning oil |
| Rally Crank (horns) | War Drum: attack and move faster for 5 s |

### 3.6 Difficulty

- Enemy health: battle 1 ×1.0, battle 2 ×1.0, battle 3 ×1.15, battle 4 ×1.25.
- Enemy damage never grows.
- After two defeats at the same checkpoint the fight gets easier by itself: enemy health ×0.8 until the next checkpoint. One line on screen says so.
  Nothing is taken away for it. (The first design offered this as a choice. Automatic is one menu less for a tired player.)

### 3.7 Place effects

| Effect | Battles | Rule | Warning |
|---|---|---|---|
| High water | 2 | Everyone moves at ×0.85 | Water is visible at knee height |
| Stakes | 2 | Player loses 1 pip per second of contact; enemies take 10 damage per 2.5 s | Water drops for 4 s before they become dangerous |
| Mud | 3 | Player ×0.75 speed; heavy enemies ×0.4 | Dark, wet ground with a clear edge |
| Falling rocks | 3 | 20 damage to enemies, 2 to the player, radius 3 m | Shadow on the ground for 1.5 s |
| Fire patch | 1, 4 | 1 pip per second to the player; burn on enemies | Embers for 1.5 s before flames |
| Missile volley | 1, 2, 4 | 1 pip in circles of radius 2 m | Circles on the ground for 1.2 s |

Rules for all of them: the 8 m clear lane is never blocked, the 0.5 s safe time after a hit still applies, and a place effect never deals the only
possible damage in a fight.

---

## 4. Battle 1: Nhu Nguyet, 1077

**Core idea: hold the wall.** The player starts as the defender, which makes this the best first battle.

- **Mood:** cold dawn, grey-green mist, breath in the air. Night for the last part.
- **Landmark:** a long earth rampart with a bamboo fence on the south bank.

| Part | What happens |
|---|---|
| Start: the camp | Tents, cooking fires, soldiers sharpening spears. The river is only a sound and a glow in the mist. |
| Area 1: the rampart gap (28 × 24 m) | Wave 1: Song foot soldiers through a gap in the fence. Wave 2: the same with shieldmen. |
| Area 2: the river bank (36 × 28 m) | Wave 1: soldiers pour off a floating bridge. The player holds the bank. **Big moment:** fire arrows light the bridge and it burns from end to end. Wave 2: the Song troops left on this side fight on with no way back. |
| Ride: the night crossing | A poem is read to the army. Then the player crosses in a line of small boats. The boat moves as the player pedals. |
| Area 3: the Song camp (36 × 28 m) | Fight between tents under catapult and arrow circles. Small fires spread. |
| Boss: Song vanguard commander | An armoured officer with a halberd, in front of the command tent. |
| Ending | Dawn. Both armies are tired. A messenger offers peace, and the Song army leaves. |

**Boss choice:** the real Song commander, Guo Kui, went home after the peace. So the boss is an unnamed officer and Guo Kui is not killed.

**The poem:** "Nam quoc son ha" is shown as text, in Vietnamese with an English translation written for this game.

---

## 5. Battle 2: Bach Dang, 1288 (full detail)

**Core idea: survive the tide.** This battle is built first. It has the clearest big moment and proves whether campaign mode is fun.

### 5.1 Story

> The Yuan fleet is sailing home along the Bach Dang river. Tran Hung Dao has filled the riverbed with iron-tipped stakes. At high tide, nobody can see
> them. Lead the enemy in. Hold them until the water falls.

The battle reportedly ran from sunrise to sundown, so the level does too. Each part has its own light, and the light shows the player how far they are.

| Part | Time of day | Water |
|---|---|---|
| Start: hidden cove | Sunrise, pink and cold | High |
| Area 1: mangrove landing | Early morning, gold mist | High |
| Area 2: stake field | Noon turning to afternoon | High, then falls |
| Area 3: stranded fleet | Late afternoon, smoke | Low |
| Boss: the flagship | Sunset, deep orange | Low |
| Ending | Last light | Low, calm |

### 5.2 Map

The route runs west to east, about 300 m in total. X is metres from the start.

```
 START        AREA 1            AREA 2              AREA 3           BOSS
 Hidden       Mangrove          Stake field         Stranded         Flagship
 cove         landing                               fleet            deck
 20x20        28x24             36x32               36x24            30x18
[  o  ]=====[        ]=(P)=====[          ]=(P)====[         ]=(P)==[       ]
x -10..10    50..78             118..154            194..230         270..300

 o = player start     === = path, 40 m, no enemies     (P) = checkpoint banner
```

| Path | What the player rides through |
|---|---|
| Cove → landing | A narrow mud path between mangrove roots. Small Tran boats hide on both sides. Yuan sails pass behind the trees. |
| Landing → stake field | The trees open. First full view of the river, the limestone hills and the whole Yuan fleet. |
| Stake field → stranded fleet | The empty riverbed. Wet mud, stakes all around, ships leaning over the path. |
| Stranded fleet → flagship | A fallen mast and a wide wooden ramp up to the flagship. |

**Scenery outside the play area** (never reachable): limestone hills 80–200 m away, 10 to 15 Yuan ships, Tran boats, smoke columns, birds.

### 5.3 Minute by minute

| Time | Event |
|---|---|
| 0:00 | Sunrise. The player stands among six Tran soldiers in the cove. Text: "Wait for the tide." |
| 0:20 | A scout waves the player on. Path 1. |
| 0:30 | **Area 1.** A Yuan landing party blocks the way. Two waves. |
| 1:30 | Banner, boon, path 2 with the view of the fleet. |
| 1:55 | **Area 2.** Knee-deep water. Boats close the way behind. Wave 1. |
| 2:35 | Wave 2. Text: "Hold on. The tide is turning." |
| 3:05 | **The tide falls.** See 5.5. |
| 3:20 | Wave 3 at low water, with the stakes showing. |
| 4:10 | Banner, boon, path 3 along the riverbed. |
| 4:35 | **Area 3.** Fight between two stranded ships while Tran boats attack around you. |
| 6:05 | Banner, boon, ramp to the flagship. |
| 6:30 | **Boss.** Omar, the fleet commander. |
| 8:15 | Omar kneels and is taken prisoner. The camera rises over the river at sunset. |
| 8:35 | History card. |

### 5.4 Area 1: mangrove landing

**Job:** warm up and teach that water slows everyone.

- 28 × 24 m. Mud with shallow water at both sides. Edges: mangrove roots and a beached landing boat.
- Cover: 2 crate stacks, 1 overturned small boat.
- Closes with a fallen tree behind and Yuan shields in front.

| Wave | Enemies | Total health |
|---|---|---|
| 1 | 4 Yuan foot soldiers | 88 |
| 2 | 3 Yuan foot soldiers, 2 Yuan archers | 102 |

### 5.5 Area 2: stake field

**Job:** the heart of the battle.

36 × 32 m. Each letter is one 4 × 4 m tile. West is left, where the player enters.

```
   1 2 3 4 5 6 7 8 9
 A . S . . S . . S .        S = enemy entry point
 B . K K . . K K . S        K = stakes (hidden at high water)
 C . K K C . K K . .        C = crates from a broken boat
 D > . . . . . . . >        R = rocks
 E > . . . . . . . >        > = entrance and exit
 F . K K R . K K . .        . = open ground
 G . K K . . K K . S
 H . S . . S . . S .
```

- 16 of 72 tiles have stakes. Rows D and E are the 8 m clear lane.
- Column 5 is an open 4 m cross path, so the player can always leave the lane without touching stakes.
- Edges: mud banks, moored Tran boats, and the sides of Yuan ships.

**Waves**

| Wave | Water | Enemies | Total health |
|---|---|---|---|
| 1 | High | 4 foot soldiers, 1 archer | 106 |
| 2 | High | 2 shieldmen, 2 archers | 116 |
| Tide falls | Falling | Survivors only, no new enemies | — |
| 3 | Low | 1 heavy guard, 4 foot soldiers, 1 archer | 196 |

**The tide, step by step**

| Second | What the player sees |
|---|---|
| 0 | Wave 2 has one enemy left, or 30 s have passed. Text: "The tide is going out!" Foam lines start running east. |
| 0–2 | Water level begins to drop. Stake tips break the surface. |
| 2–4 | Stakes stand clear of the water. Mud appears. Stakes are still harmless. |
| 4 | Stakes become dangerous. Their iron tips glint once, all together. |
| 4–8 | Yuan ships in the background tilt and stop. Tran boats row out from the coves. |
| 8 | Wave 3 enters. |

- Water height: 0.8 m at high tide, 0.3 m under the ground at low tide.
- Stakes in the play area are about 0.7 m tall, so high water covers them. Scenery stakes outside it can be 2–3 m tall and are placed in deeper water.
- During high water, a few stake tips show faintly when small waves pass. A careful player can guess what is coming.
- The water never comes back in this battle.

**Using the stakes.** Enemies walk toward the player without understanding the stakes. A player who stands behind a stake tile makes them cross it, and
knockback can push them in. Target: stakes deal 20–35 % of all enemy damage in wave 3. Below that they are only decoration. Above that, standing still
wins the fight.

### 5.6 Area 3: stranded fleet

**Job:** pressure and spectacle.

- 36 × 24 m of dry riverbed between two tilted ship hulls. Edges are the hulls, so the space feels like a street.
- Cover: broken masts, crates, a torn sail lying on the ground.
- Four stake tiles, two near each long side.
- Arrow volleys from a ship: 3 circles every 12 s, never during the last 3 enemies.

| Wave | Enemies | Total health |
|---|---|---|
| 1 | 3 foot soldiers, 2 raiders, 1 archer | 132 |
| 2 | 2 shieldmen, 2 raiders, 1 archer | 146 |

At the start of wave 2, Tran boats set one background ship on fire. This is scenery only. The sources we read do not mention fire.

### 5.7 Boss: Omar, fleet commander

- **Place:** flagship deck, 30 × 18 m. The deck is flat to fight on. Masts, ropes and the horizon are tilted, so it looks stranded. A real deck would be
  narrower; this one is wide so there is room to dodge.
- **Look:** Yuan commander, long lamellar coat, helmet with a plume, curved sword. Scale ×1.15.
- **Health:** 280. Cannot be knocked back or frozen, like other bosses.
- **Opening:** after a miss, a block or a wall hit he takes ×1.5 damage, as in GDD §2.15.

| Phase | Health | What he does | Place |
|---|---|---|---|
| 1. Duel | 100–60 % | Cut, overhead, thrust. Every third round: Deck Rush, a straight charge. If he hits a mast or rail he is stunned for 1.8 s. | Clear deck |
| 2. Signal | 60–25 % | Adds a low sweep. Every fourth round he raises a flag: 5 arrow circles, 1.2 s warning. Calls 2 foot soldiers once. | Arrows stick in the deck |
| 3. Last stand | 25–0 % | Faster combinations. No more soldiers. | A mast falls at the start and leaves a long piece of cover |

**Defeat:** at zero health he drops his sword and kneels. Tran soldiers climb aboard. He is captured, not killed, because that is what the sources say.

### 5.8 Allies

Tran soldiers appear at the cove, the banners and the ending. In fights they stay outside the play area, in boats and on the banks. They do not count
toward the 12-enemy limit, cannot be hurt and do not take kills from the player.

### 5.9 What Bach Dang needs

| Type | Items | Exists? |
|---|---|---|
| Player | Tran Vanguard, Curved Saber, Long-ish Bow | Yes; the skin is a first pass |
| Enemies | Yuan foot soldier, archer, shieldman, raider, heavy guard | No, new models on existing behaviour |
| Boss | Omar | No |
| Large models | Yuan ship (whole, tilted, broken), flagship deck, limestone hill × 3 | No |
| Medium models | Tran boat, landing boat, mangrove × 3, fallen mast, torn sail, ramp | No |
| Small models | Stake × 3, crates, baskets, shields, war banner, flags | Crates only, as plain boxes |
| Surfaces | Wet mud, dry riverbed, brown water, foam, ship wood | No |
| Effects | Tide, foam, splash at feet, smoke, arrow volley, iron glint | No |
| Pictures | Briefing picture, map marker, history card | No |

---

## 6. Battle 3: Chi Lang, 1427

**Core idea: spring the ambush.** The player is the bait. This works because the sources describe a pretended retreat into marshland.

- **Mood:** wet green valley after rain, low cloud, grey cliffs on both sides.
- **Landmark:** the narrow pass with red Lam Son flags hidden on the cliffs.

| Part | What happens |
|---|---|
| Start: hidden camp | Fighters wait behind rocks. The leader points at the road: "Let them see you. Then run." |
| Area 1: the gate of the pass (28 × 24 m) | A short fight with the Ming vanguard. After wave 2 the exit opens and the text says "Fall back!" |
| Ride: the pretended retreat | The player pedals away while Ming soldiers chase at a distance and never catch up. Any pedalling speed works. |
| Area 2: the marsh (36 × 32 m) | The player's lane is firm ground. The rest is mud. Heavy Ming soldiers follow and get stuck. **Big moment:** flags rise along both cliffs, all at once, and rocks fall on marked places. |
| Area 3: the blocked road (36 × 24 m) | Broken carts and frightened supply troops. The Ming rear guard tries to break out. |
| Boss: Lieu Thang (Liu Sheng) | Foot of Ma Yen hill, half firm ground and half mud. He is strong on firm ground and slow in mud, so the player should lead him there. |
| Ending | The valley is quiet. Rain starts. The road home is open. |

**Horses:** the sources mention cavalry in the marsh, but the game has no horses. Ming riders are shown already on foot. No dying horses are shown.

---

## 7. Battle 4: Thang Long, 1592

**Core idea: break the citadel.** The only battle where the player attacks. It is also a **civil war**, so its tone is different.

- **Mood:** night, red firelight, falling ash.
- **Landmark:** the broken brick wall and the palace gate behind it.

| Part | What happens |
|---|---|
| Start: siege camp | Le and Trinh soldiers wait beside cannon. The city is dark. |
| Area 1: the outer wall (28 × 24 m) | Mac soldiers defend a ditch and a barricade. **First big moment:** after wave 2 the wall falls. |
| Area 2: the burning street (36 × 28 m) | Houses on both sides. Fire patches close parts of the street in a fixed order, so the player keeps moving. The clear lane always stays open. |
| Area 3: the market square (36 × 32 m) | Mac elite guards. Civilians have already left; empty stalls and dropped baskets show it. |
| Boss: Mac gate commander | A skilled swordsman of equal size to the player. No helpers. A fair duel at the palace gate. |
| Ending | Dawn over smoke. Nobody cheers. Text: "The war between brothers is over. For now." |

**Allies:** Trinh soldiers appear in the siege camp. Nguyen and Bau soldiers can appear as small groups in the camp only. We have not confirmed that
either group took part in this battle (section 15).

---

## 8. Enemies and bosses

### 8.1 Ordinary enemies

Every army uses the same six fighter types. They keep the existing behaviour and health, so each war needs new models, not new enemy code.

| Type | Based on | Health | Role | Song | Yuan | Ming | Mac |
|---|---|---|---|---|---|---|---|
| Foot soldier | `e_bonelet` | 22 | Basic melee | Yes | Yes | Yes | Yes |
| Shieldman | `e_rattle_guard` | 40 | Blocks | Yes | Yes | Yes | Yes |
| Raider | `e_sneak_bones` | 24 | Fast, two blades | — | Yes | — | Yes |
| Archer | `e_bone_archer` | 18 | Keeps distance | Yes | Yes | Yes | Yes |
| Powder carrier | `e_barrel_mimic` | 16 | Runs in and explodes | — | — | Yes | Yes |
| Heavy guard | `e_bone_brute` | 90 | Slow, hard hits | Yes | Yes | Yes | Yes |

The magic enemy (`e_hex_skull`) is not used in the campaign.

**Telling the armies apart:** by outline first, colour second.

| Army | Outline to aim for | Main colour |
|---|---|---|
| Song | Tall helmet, long armour skirt, big shield | Dark red |
| Yuan | Round helmet with side flaps, long coat, curved sword | Blue-grey |
| Ming | Wide-brim helmet with plume, bright armour coat | Deep red and gold |
| Mac | Head cloth or low helmet, lighter armour | Dark green |

These are art targets, not researched facts. Do picture research before modelling, and record it as in `ArtSource/Characters/VIETNAM_SOURCES.md`.

### 8.2 Bosses

| Battle | Boss | Built from | Health | Special |
|---|---|---|---|---|
| 1 | Song vanguard commander | `RattlebonesBrain` moves | 260 | Long reach; calls catapult circles |
| 2 | Omar | `RattlebonesBrain` moves + marked circles | 280 | Deck Rush; is captured |
| 3 | Lieu Thang (Liu Sheng) | `RattlebonesBrain` moves | 300 | Slowed in mud |
| 4 | Mac gate commander | `RattlebonesBrain` moves | 300 | Blocks and feints more; no helpers |

---

## 9. Look and art

### 9.1 Style

**Simple shapes, strong outlines, flat colours.** Low-poly, but not plain boxes. A player should recognise a roof, a boat or a stake from its outline.
The soldiers are more detailed than this, so characters stay easy to see.

### 9.2 Colour and light

| Battle | Sky and mist | Ground | Accent |
|---|---|---|---|
| Nhu Nguyet | Grey-green | Wet grass, brown earth | Fire orange |
| Bach Dang | Pink → gold → orange | Brown mud, brown water | Tran flag red |
| Chi Lang | Pale grey | Deep green, black mud | Lam Son flag red |
| Thang Long | Dark violet | Brick red, ash grey | Fire orange |

- Player, enemies and warnings must stand out from the ground at all times. Check with a grey-scale screenshot.
- Danger circles have the same shape and colour in all battles.
- Never use colour alone: stakes have shape, mud has an edge, fire moves.

### 9.3 Making big battles cheaply

| Trick | Use |
|---|---|
| Distant armies | Simple figures in groups, two or three poses, no enemy code |
| Ships | One hull model, reused with different tilt, sail and damage |
| Hills | Three hill shapes, turned and scaled |
| Smoke and mist | Hides the edge of the world |

### 9.4 Speed limits

- 60 frames per second on the Apple Silicon Mac used for development.
- The camera sees 120 m today. Campaign scenes need about 250 m for the hills and fleet, set per scene. The dungeon keeps 120 m.
- Shadows stay at 45 m. Scenery does not cast shadows.
- Scenery has no colliders except the edges of play areas.

---

## 10. Screens and text

Game text is English without Vietnamese accents, following GDD §0. So the game says "Bach Dang", not "Bạch Đằng". The one exception to decide is the
poem in battle 1 (section 14).

| Screen | Content | New or reused |
|---|---|---|
| Title screen | Dungeon Run and Campaign buttons, one line under each | Changed |
| Hub | Adds "Main Menu" | Changed |
| Top menu bar | Return to Main Menu; battle versions of Restart and Return | Changed |
| Campaign map | Map, four markers, state of each: locked, open, won; best time | New |
| Briefing | Picture, three sentences, soldier, Start, Back | New |
| In battle | Existing HUD without gold and minimap; a five-step progress line instead | Changed |
| Big-moment text | One line, 3 s, centre top | New, larger than a toast |
| Boon choice | As now | Reused |
| Defeat | "Try Again" (default), "Campaign Map" | Based on the run end screen |
| Victory | Time, enemies beaten, defeats, then the history card | Based on the run end screen |
| History card | "What happened", "What we invented", one picture | New |

Every screen works with the existing hand gestures and with the keyboard.

### Text for Bach Dang

| Key | Text |
|---|---|
| Briefing | The Yuan fleet is sailing home. We have filled the riverbed with iron-tipped stakes. Lead them in, and hold them until the tide falls. |
| Start | Wait for the tide. |
| Area 1 | Clear the landing. |
| Area 2, wave 1 | Keep them here! |
| Area 2, wave 2 | Hold on. The tide is turning. |
| Tide | The tide is going out! |
| Stakes active | Watch the stakes! |
| Area 3 | Their ships are stuck. Attack! |
| Boss title | Omar, Commander of the Yuan Fleet |
| Victory | The river has won. |
| History: what happened | On 9 April 1288, Tran Hung Dao's forces trapped a Yuan fleet on the Bach Dang river. Iron-tipped stakes held the ships as the tide fell. Its commander Omar was captured. |
| History: what we invented | The duel on the flagship, the people you fought and the exact places are made for this game. |

---

## 11. How it fits the code

This section describes the code as built, on top of commit `6d9e32e`.

### 11.1 What is reused

Player, weapons, spells, defence, enemy thinking, boss base class, boon screen, tracking and scene loading all stay as they are.

### 11.2 What changed in shared code

| Part | Change |
|---|---|
| `RunManager` | Return to title, open the map and a briefing, start a battle, retry from a checkpoint. `RunContext.War` holds the battle, and is empty in the dungeon |
| `RunState`, `SceneId` | New values at the **end** of the lists, because scenes store the numbers |
| `TitleScreen`, `HubScreen`, `PauseMenu`, `RunEndScreen`, `GameMenus`, `HowToPlay` | Two modes, ways back, and battle versions of the texts. Help > How to Play always shows the dungeon |
| `BossDef.campaignOnly` | The dungeon never picks a campaign commander |
| `WaveDirector` | Takes an exact list of enemies, and tells who listens when one appears |
| `StatusEffects`, `PlayerController` | A speed factor for the ground: high water and mud |
| `ThirdPersonCameraRig` | View distance per scene, collision with scenery, and `Glance`: the camera looks at a big moment for 2 to 4.5 seconds, then back. The player does not turn |
| `HudController` | Battles do not count as dungeon runs or best times |

### 11.3 New parts

| Part | Job |
|---|---|
| `CampaignDef`, `WarDef` | The ordered list, and one battle: soldier, texts, areas with their exact waves, boss, history card |
| `WarDirector` | Runs a battle: areas, checkpoints, big moments, light, boss, ending |
| `WarZone`, `WarGate`, `WarBanner` | Scene objects: a fight area, what closes it, and the checkpoint |
| `BattleMoment` | Base for `TideController`, `BridgeFire`, `CliffAmbush`, `WallFall`, `FireStreet` |
| `HazardField`, `StrikeZone` | Stakes, mud and fire on the ground; arrows, stones and rocks from above |
| `WarBossBrain` | The four commanders, one style each |
| `ArmyDress` | Army colour and helmet on the shared soldier models |
| `FerryBoat`, `Pursuers` | The night crossing and the pretended retreat |
| `CampaignMapScreen`, `WarBriefingScreen` | In the `Title` scene, so opening the campaign needs no loading |
| `CampaignSave` | Finished battles and best times |

The order of play inside a battle:

```mermaid
stateDiagram-v2
    [*] --> Briefing
    Briefing --> Travel: start
    Travel --> Fight: player enters an area
    Fight --> BigMoment: scripted trigger
    BigMoment --> Fight
    Fight --> Rest: last wave beaten
    Rest --> Travel: boon chosen
    Travel --> Boss: player enters the last area
    Boss --> Ending: boss beaten
    Fight --> Defeat: health 0
    Boss --> Defeat: health 0
    Defeat --> Travel: try again
    Ending --> [*]
```

### 11.4 Files and scenes

```
Assets/LHAN/
├─ Scenes/Campaign/War_<battle>.unity      one dedicated scene per battle, open and edit like any other
├─ Scripts/Campaign/                       namespace LHAN.Campaign
├─ Editor/Campaign/                        builders: WarKit (shared pieces), one file per scene, CampaignFactory (data)
├─ ScriptableObjects/Campaign/             battles and commanders
├─ Prefabs/Campaign/                       helmets and commanders
├─ Resources/LHAN/Campaign.asset           the ordered list
└─ Art/Campaign/                           meshes and materials
```

- `LHAN > Campaign > Play ...` starts one battle straight away.
- `LHAN > Campaign > Create Battle Data and Missing Scenes` never overwrites a scene that exists, so hand edits are safe. To rebuild one from its
  builder, delete the `.unity` file but keep its `.meta` file.

### 11.5 Saving

| Key | Content |
|---|---|
| `LHAN.Campaign.v1` | For each battle: won or not, best time, number of wins |
| `LHAN.LastMode.v1` | Dungeon or Campaign, for the title screen |

Use `PlayerPrefs`, like the rest of the game. Checkpoints stay in memory only.

---

## 12. What is built and what is next

| Step | State |
|---|---|
| Tide test | Built, now area 2 of Bach Dang |
| Whole route of all four battles, with checkpoints and bosses | Built |
| Title screen, map, briefing, defeat, victory, history card, saving | Built |
| Play it with pedals and hands, and decide what is fun | **Next. Nobody has done this yet** |
| Own models for the four armies, the commanders and the Lam Son fighter | Open. Today they are existing models in army colours with new helmets |
| Fire Pot and War Drum | Open |
| Final look: water, ships, houses, crowds | Open. Today it is simple low-poly shapes |
| Sound for the big moments | Open. Sound is off in the current build |
| Campaign ending after the fourth battle | Open. The last battle shows its own ending only |

**Test bot results** (24 December 2026). A bot with good reactions played every battle from start to finish several times. It won every fight
except the ones where it was made to lose on purpose, and those retries started at the last banner with their boon.

| Battle | Bot's time, start to victory |
|---|---|
| Nhu Nguyet | 5:07 to 5:40 |
| Bach Dang | 5:01 to 6:31 |
| Chi Lang | 4:56 to 5:11 |
| Thang Long | 5:19 to 6:21 |

The bot never stops to look, chooses boons at once and hardly gets hit, so people will take longer. It says nothing about fun or difficulty.
Nobody has measured the 7 to 11 minute target yet.

**Known rough spots in the look** (from still pictures, not from play):

- Nhu Nguyet: the Song helmet still hides part of the face, and the army is one red from head to toe.
- Bach Dang: the stakes read well, but the falling water hardly shows as movement.
- Chi Lang: the fighters on the cliffs are small, and the falling rocks are easy to miss.
- Thang Long: the dust of the falling wall looks like glass, and flames are simple cones.
- All battles: damage numbers are thin and hard to see on red uniforms, and archers still shoot the game's yellow ball.

**Earlier results of the tide test alone** (one run each, before the change below):

| Test fight | Result | Stakes' share of wave 3 damage |
|---|---|---|
| Chases enemies, dodges well | Won | 31 % |
| Chases enemies, dodges well (second run) | Won | 12 % |
| Waits behind the stakes, dodges well | Won | 75 % |
| Waits behind the stakes, dodges well | Lost | 52 % when it ended |

The first stake strength (12 damage per 1.5 s) gave 91 % when waiting, so it was lowered. Results vary a lot between fights,
and waiting is still above the 20–35 % target. A play test must check
whether that feels clever or too easy.

---

## 13. How we know it works

### Automatic tests

- Every area: flat, at most 36 × 36 m, has an 8 m clear lane, at least 6 entry points (boss areas excluded), and all open ground is connected.
- Waves contain exactly the listed enemies and never more than 12 alive.
- Stakes do nothing before second 4 of the tide, and damage player and enemies after it at the listed rate.
- A checkpoint restores health, armour, energy, potions and boons.
- Winning a battle opens the next one and is still saved after a restart.
- The title screen opens the right mode, remembers the last one, and can be reached again from the Hub and the campaign map.
- The dungeon mode still passes all its current tests, and campaign bosses never appear in it.

### Play tests

| Question | Target |
|---|---|
| Length of Bach Dang | 7–11 minutes |
| Longest time without a rest | Under 2:30 |
| Player understands the stakes without being told | 4 of 5 people |
| Player can say what the battle was about afterwards | 4 of 5 people |
| Defeats before the first win | 1–3 |
| Playable with sound off | Yes |
| Playable while never pedalling during a fight | Yes |

---

## 14. Risks and open decisions

### Risks

| Risk | What we do |
|---|---|
| Too much art: four armies, four places | Give Bach Dang its final look first; reuse fighter types, hulls and hills |
| Stakes make fights too easy or annoying | Decide after the first play test with people |
| Dodging is hard among stakes | Clear lane and cross path; warnings before danger |
| History mistakes | Section 15, and a check by someone who knows the period |

### Decisions still open

| Decision | Suggestion |
|---|---|
| Show Vietnamese accents in the campaign? | Yes for names and the poem, if the fonts support it. It breaks a current GDD rule, so it needs a clear yes |
| Vietnamese language option? | Later, but keep all text in one place now |
| Fire Pot and War Drum instead of magic? | Yes, it suits the history |
| Can finished battles be replayed with fantasy heroes? | Yes, as a fun extra |
| Name for the mode | "Four Wars" for now |

---

## 15. History: what is real and what is invented

This was checked quickly on 24 December 2026, mostly in English Wikipedia. That is enough for design, **not enough for the final history cards**. Check
those against Vietnamese historical works first.

| Battle | Supported by the sources read | Invented or not confirmed |
|---|---|---|
| Nhu Nguyet | Fighting from 18 January to 28 February 1077; earth ramparts and bamboo on the south bank; floating bridges that burned; a poem before the counterattack; a night crossing; peace afterwards, with the result listed as inconclusive [1][2] | The boss, the boat ride, exact places. The night crossing did not end in a clear victory |
| Bach Dang | 9 April 1288; Tran Hung Dao; a small force attacked and withdrew; iron-tipped stakes; falling tide; fighting from sunrise to sundown; Omar captured [3][4] | The duel, the flagship fight, burning ships |
| Chi Lang | 1427; Le Loi; a pretended retreat; Ming cavalry stuck in marshland; Liu Sheng killed [5] | Falling rocks, exact places, the boss fight. Ma Yen hill as the place of his death is a common account we have not confirmed. Source [5] gives 18 September; other dates are also used, so show only the year |
| Thang Long | Trinh Tung's army took the capital from the Mac in 1592 [6] | Falling wall, burning street, boss, Nguyen and Bau soldiers present |

**Known clothing problems**

- All six Vietnamese skins are first passes with guesses, listed in `ArtSource/Characters/VIETNAM_SOURCES.md`.
- The Trinh skin comes from an 18th-century soldier, so it is too late for 1592.
- The Bau skin is fully imagined.
- The game's name for the year 1592 battle side is "Le and Trinh". One study says a Bau lord sent 10,000 men to the Ming army against the Mac [7], so do
  not describe the Bau lords as simple Le allies.

**Sources**

1. [Battle of Nhu Nguyet River, Wikipedia](https://en.wikipedia.org/wiki/Battle_of_Nh%C6%B0_Nguy%E1%BB%87t_River_(1077))
2. [Nhu Nguyet defence line sites, quanlynhanuoc.vn, in Vietnamese](https://www.quanlynhanuoc.vn/2026/10/13/he-thong-di-tich-phong-tuyen-song-nhu-nguyet-trong-khang-chien-chong-tong-1075-1077-goc-nhin-lien-nganh-su-hoc-khao-co-hoc/)
3. [Battle of Bach Dang (1288), Wikipedia](https://en.wikipedia.org/wiki/Battle_of_B%E1%BA%A1ch_%C4%90%E1%BA%B1ng_(1288))
4. [Tran army stake field, Viet Nam News](https://vietnamnews.vn/life-style/570377/ancient-war-trap-shows-great-campaign-by-tran-army-in-13th-century.html) (found in search, not read in full)
5. [Battle of Chi Lang, Wikipedia](https://en.wikipedia.org/wiki/Battle_of_Chi_L%C4%83ng) (a short article)
6. [Trinh Tung, Wikipedia](https://en.wikipedia.org/wiki/Tr%E1%BB%8Bnh_T%C3%B9ng) and [Mac dynasty, Wikipedia](https://en.wikipedia.org/wiki/M%E1%BA%A1c_dynasty) (read as search summaries)
7. [Study in Humanities and Social Sciences Communications, Nature](https://www.nature.com/articles/s41599-022-01281-7) (read as a search summary)
