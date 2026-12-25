# RELIC RUN: UX flow

Version 1.0, 25 December 2026. How a player moves through the game, from launch to quit. The design doc (GDD,
`Assets/LHAN/Docs/GAME_DESIGN_AND_ARCHITECTURE.md`) holds the numbers of the game itself; this page holds the screens.

## 1. Rules

1. **Always know what to do.** Every moment of play has one line saying the next step, and a marker over the place.
2. **Always a way back.** Esc goes exactly one step back on every screen. It never loses progress.
3. **Losing progress asks first.** The question starts on the safe answer ("Stay").
4. **Nothing jumps.** Screens fade, places change behind a curtain, the last blow plays out before the end screen.
5. **Choose with the world in view.** Menus lie over the live courtyard or floor, not over a black page.
6. **No dead rows.** A setting that cannot work now says why.
7. **Every input everywhere.** Keys, mouse, and a raised hand with a held pinch work on every screen.

## 2. The flow

```mermaid
flowchart TD
    T[Title: live courtyard] -->|Dungeon Run| H[Courtyard: walk, change hero]
    T -->|Campaign| M[Map: four battles]
    T -->|How to Play| P[The game plays itself, Esc stops]
    T -->|Settings| S[Settings]
    T -->|Quit| Q{Leave the game?}
    H -->|gate, F| G[Get Ready: look, melee, ranged, skill]
    G -->|Enter| L[Loading card]
    L --> B[Boon cards in front of the floor]
    B --> F[Floor: name banner, then play]
    F -->|gate| C[Curtain with the next floor's name]
    C --> B
    F -->|boss beaten or death| E[Slow motion, then end screen]
    E -->|Choose Hero| H
    E -->|Run it back| B
    E -->|Main Menu| T
    M --> W[Briefing] --> LW[Loading card] --> K[Battle] --> EW[End screen] --> M
```

Esc: Get Ready → courtyard. Briefing → map → title. Settings and questions → the screen below. Courtyard, floor and battle → pause.
Pause → play. On the title Esc asks whether to leave the game.

## 3. Screens

Every list of choices is a `MenuList`: one row is chosen, it is brighter and slightly larger, and the mouse, keys, head or hand move
the choice. The screens are built in code when a scene starts (`HudController.BuildScreen`), so a scene file never holds an old copy.

| Screen | Class | Rows | Starts on |
|---|---|---|---|
| Title | `TitleScreen` | Dungeon Run (best time), Campaign (battles won), How to Play, Settings, Quit | The mode played last |
| Get Ready | `LoadoutScreen` | Look, melee, ranged, hero skill, Start the Run | Look |
| Boon | `BoonChoiceScreen` | Three cards | The middle card |
| Pause | `PauseMenu` | Resume, Settings, Restart Run, Choose Hero, Main Menu. In the courtyard: Resume, Settings, Main Menu | Resume |
| Settings | `SettingsScreen` | Webcam, move with head, recalibrate, mouse speed, full screen, show HUD, control tips, Done. The controls are listed beside them | The first row that works |
| Question | `ConfirmDialog` | Stay, and the act itself | Stay |
| End | `RunEndScreen` | Choose Hero, Run it back, Main Menu. After a lost battle: Try Again first | The first row |

Settings and questions lie on a stack (`HudController.OpenSettings`, `Ask`, `CloseOverlay`). Closing one gives the screen below its
old choice back. Settings hides the screen below; a question leaves it in view.

Settings work at once and are saved. There is no sound in this build, so there is no volume row; one line says so.

## 4. Transitions

| Change | What you see | Time |
|---|---|---|
| Screen opens | Fades in and settles from 104.5 % (`ScreenMotion`) | 0.26 s |
| Screen closes | Fades out in place | 0.14 s |
| Title ↔ courtyard | Plain fade: it is the same courtyard | 0.25 s each way |
| Into the dungeon or a battle | Curtain with a card: place, one line, progress bar, a tip (`LoadingCard`) | At least 1.1 s |
| Next floor, run it back | The same curtain, no scene load (`SceneFlow.Curtain`) | At least 1.1 s |
| Floor begins | The floor's name on a banner (`BattleBanner`) | about 3 s |
| Death, boss beaten | 40 % speed before the end screen | 1.5 s, 1.8 s |

The run clock starts when the first boon is taken, not while choosing.

## 5. Guidance

- **Objective line** (`Objective`), under the floor name: "Walk to the gate to start a run", "Go through the marked doorway",
  "Wave 1 of 2 · 3 left", "Open the gate to floor 2", "Raise the banner".
- **Marker**: a round badge with the distance, over the gate, the next doorway or the battle's goal. When the place is out of view it slides to
  the edge of the screen and its arrow points there. On floors it follows the shortest way to the exit.
- **Control tips** (`ControlTips`): one line at the bottom, only when it is needed: moving, striking, blocking, skill. It goes away once you have
  done it and does not come back. *Settings ▸ Control tips* shows them all again. Saved in `LHAN.Hints.v1`.
- **HUD**: the crank dial shows only when a crank is connected, the hand chip only with the webcam on. The two dodge pips always show in a run.

## 6. The places

**Sunny everywhere, for now.** While the game is being built every place is in clear daylight, so mistakes are easy to see. One asset decides
it: `Assets/LHAN/Resources/LHAN/Daylight.asset`. Switch `Everywhere` off to give the battles their own moods back; the dungeon's look per floor is in the
same asset. Menu *LHAN ▸ Build ▸ World Kit and Daylight* makes it again.

- **Courtyard** (title and hero select): stone walls, trees, benches, and the big gate straight ahead of where you start.
- **Floors**: the same stone kit without a roof, under the sky, with a forest around. Doors are portcullises.
- **Exit**: a wooden gate in the wall. There are no portals; the game has no magic.
