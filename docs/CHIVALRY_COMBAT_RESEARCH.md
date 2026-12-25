# Chivalry 2-style combat: research findings

Dec 24, 2026, updated Dec 25 with values read from the installed game. Answers the questions in [CHIVALRY_COMBAT_PLAN.md](CHIVALRY_COMBAT_PLAN.md) from published sources, and compares them with the
melee code already in RELIC RUN (`Assets/LHAN`).

It combines published sources, including a timing table supplied by the developers, with frame counts from two gameplay videos, a quarterstaff at 30 fps and a Highland Sword at 60 fps.

## Main findings

1. **Chivalry 2 winds up quickly and swings for a long time.** Torn Banner's own figures give the one-handed sword a 0.15 s windup, 0.425 s release and 0.75 s recovery. The plan
   guessed 0.45 / 0.35 / 0.60.
   **Before the windup comes a hold phase of up to 0.35 s,** in which the game waits to see whether you want a heavy attack. So the time from button press to swing is longer than the windup.
2. **RELIC RUN has the opposite shape.** The Rusty Sword is 0.45 / 0.25 / 0.45. The blow also lands at one instant in the middle, so there is nothing for the player to steer.
3. **The body turns by share as well as by delay.** Torn Banner says the hips turn a little, the upper torso more, and the arms and head most. The plan covers
   only the delay.
4. **RELIC RUN turns the whole body at once with the mouse.** That is how Torn Banner describes the first Chivalry, and what they rebuilt for the second.
5. **Much of the plan is already built:** three-part attacks, durations stored as data, an upper-body layer, enemy reaction delay, spacing, feints, and a limit
   of two attackers.
6. **Hits on people do not pause, hits on hard objects probably do.** At 60 fps no freeze was seen on characters, and about 3 to 5 frames on a statue. Some overhead hits kick the camera for about 0.2 s.
7. **Walking speed is known: 2.80 m/s, sprinting from 3.00 up to 4.62 m/s.** RELIC RUN walks and runs about 30 % faster.
8. **Bots react without a built-in delay and make mistakes instead.** The installed game has reaction time 0 for every bot, positions seen 10 frames late, and an ordinary bot handling
   an incoming attack with accuracy 0.2 out of 1. They turn at 130° per second.
9. **The hips do not visibly lag while moving.** They turn with the camera, so the plan's 0.15 s hip delay is not supported.

## How sure each fact is

| Mark | Meaning |
| --- | --- |
| **Official** | Read directly on a Torn Banner page, or in an interview they answered |
| **Developer data** | Timing table on the community wiki. The page says Torn Banner provided it, as of 8/29/2022, in seconds |
| **Wiki** | Written by players on the community wiki, not confirmed by the developers |
| **Game data** | Tables and setting names taken from the game's files by its modding community, not published by Torn Banner. The 1,880 values we use were compared with the installed game, and all but one were the same |
| **Installed game** | Read from the files of the Steam version, build 21012305, on Dec 24, 2026. Details and sources in [RESULTS.md](chivalry-windows/results/RESULTS.md) |
| **Video** | Counted by eye, by a Claude subagent, from a 30 fps quarterstaff video (one frame is 33 ms) and a 60 fps Highland Sword video (17 ms) |
| **Code** | Read in this repository on the date above |
| **Inferred** | My conclusion from the facts, not stated by any source |

## Answers to the eight questions

| # | Question | Answer so far | Still to measure |
| --- | --- | --- | --- |
| 1 | Attack timing | Answered by developer data for 37 weapon entries | Nothing essential |
| 2 | Body turning order | Head, chest, arms and hips follow the camera with almost no delay while moving | Feet, and hips when turning on the spot |
| 3 | Mouse control of a hit | Turn cap, curves and covered phases known for every weapon | Proof of how cap and curve combine |
| 4 | Movement | Speeds in all directions, sprint build-up and attack step known | Nothing essential |
| 5 | First frames after a hit | Sequence known, see below; no pause on characters | Hits on shields |
| 6 | Readable poses | Design rules found, no pose sheet | Screenshots of the last windup frame |
| 7 | Opponent footwork | Advice for players only | Distance and direction per attack phase |
| 8 | Opponent reaction | Known, with cooldowns, reaction, accuracy, block times and turn speed | Nothing essential |

### 1. Attack timing

Seconds, as windup / release / recovery. Developer data; the full table is on the [wiki](https://chivalry.wiki.gg/wiki/Category:Weapons_(Chivalry_II)).

| Weapon | Slash | Overhead | Stab |
| --- | --- | --- | --- |
| Sword (one hand) | 0.15 / 0.425 / 0.75 | 0.15 / 0.40 / 0.75 | 0.225 / 0.30 / 0.75 |
| Falchion | 0.20 / 0.475 / 0.80 | 0.20 / 0.45 / 0.80 | 0.20 / 0.30 / 0.80 |
| Axe (one hand) | 0.175 / 0.45 / 0.85 | 0.175 / 0.45 / 0.85 | 0.20 / 0.35 / 0.90 |
| Longsword | 0.225 / 0.475 / 0.80 | 0.20 / 0.45 / 0.80 | 0.275 / 0.40 / 0.80 |
| Messer | 0.325 / 0.525 / 0.95 | 0.325 / 0.50 / 0.95 | 0.30 / 0.425 / 0.95 |
| Greatsword | 0.325 / 0.55 / 1.10 | 0.325 / 0.525 / 1.10 | 0.35 / 0.425 / 1.00 |
| War Axe | 0.3255 / 0.55 / 1.00 | 0.325 / 0.50 / 1.00 | 0.35 / 0.40 / 1.00 |
| Halberd | 0.35 / 0.60 / 1.05 | 0.35 / 0.50 / 1.05 | 0.40 / 0.37 / 1.00 |
| Maul | 0.375 / 0.55 / 1.15 | 0.45 / 0.525 / 1.15 | 0.35 / 0.375 / 0.90 |
| *Plan's guess* | 0.45 / 0.35 / 0.60 | | |
| *RELIC RUN Rusty Sword* | 0.45 / 0.25 / 0.45 | 0.52 / 0.25 / 0.52 | 0.42 / 0.25 / 0.48 |

- **A heavy attack has 0.25 s more windup for most weapons,** and 0.15 to 0.30 s for most others. That is only part of the difference, see the hold phase below. (Game data)
- **Slashes and overheads always swing longer than they wind up.** Only some stabs do not.
- **Slashes follow one pattern:** 9 to 21 % windup, 26 to 35 % release, 50 to 58 % recovery. The Rusty Sword is 39 / 22 / 39 %.
- **Weight shows mostly in windup and recovery.** From Sword to Maul, slash windup grows by 0.225 s, recovery by 0.40 s, and release by only 0.125 s.

These percentages leave out spears, javelins and lances. The quarterstaff and dagger are not in the wiki's table, but are in the game data below. Later patches may have changed some values.

#### The hold phase before the windup

Every normal attack, light or heavy, starts in a separate `Holding` state with a value of 0.35 s, and the windup comes after it. When the hold ends, the game checks the button: still held means heavy, otherwise light.
(Installed game, script)

| Attack on video | Seen before the swing | Windup in the data | Hold + windup |
| --- | --- | --- | --- |
| Quarterstaff heavy overhead | 0.72 s | 0.40 s | 0.75 s |
| Highland Sword heavy overhead | 0.89 s | 0.625 s | 0.975 s |
| Quarterstaff light overhead | 0.45 s | 0.20 s | 0.55 s |
| Highland Sword light overhead | 0.54 s | 0.475 s | 0.825 s |

- **Heavy attacks fit the full hold plus the windup** to within 0.09 s. This explains the 0.35 s in the wiki and the video. (Inferred)
- **Light attacks fall in between,** 0.07 and 0.25 s above their windup. Letting go of the button probably ends the hold early. The script does not show this, so it is Inferred.
- **From button press to swing,** a Sword slash therefore takes 0.15 to 0.50 s when light, and about 0.75 s when heavy.
- The Windows report explains the video's 0.35 s with windup and recovery added together. That does not fit, because the video measured only the time before the swing.

#### More weapons, from game data

The modders' public kit holds the game's own attack table for 60 weapons. It matches the developer data for the Sword, Longsword, Greatsword, Messer, Halberd, War Axe and Maul.
A selection is in [known_attacks.csv](chivalry-windows/known/known_attacks.csv).

| Weapon | Slash | Overhead | Stab | Combo |
| --- | --- | --- | --- | --- |
| Dagger | 0.10 / 0.40 / 0.75 | 0.10 / 0.40 / 0.75 | 0.165 / 0.30 / 0.75 | 0.25 |
| Quarterstaff | 0.125 / 0.40 / 0.70 | 0.20 / 0.50 / 0.80 | 0.35 / 0.35 / 0.90 | 0.225, overhead 0.15, stab 0.325 |

Combo values for the weapons we copy: Sword 0.225, Halberd 0.15, War Axe 0.175, Maul 0.25 s (their slashes). In all weapons they run from 0.10 to 0.325 s.

#### Measured from video (quarterstaff)

Means of high and medium confidence counts, in ms. A and B are accurate to about 1 frame (33 ms), the ends of the swing and recovery to about 2.

| Attack | Count | Windup | Forward swing | Recovery |
| --- | --- | --- | --- | --- |
| Light overhead, right side, from ready | 4 | 450 | 400 | 417 (2 counts) |
| Heavy overhead, right side, from ready | 4 | 721 | 333 | 633 (3 counts) |
| Slash from ready, staff circles behind the back | 9 | 752 | 388 | 650 (7 counts) |
| Combo slash, no circle | 2 | 467 | 367 | 383 |
| Stab | 0 | not measurable, hidden behind the body | | |

How to read this next to the wiki table:

- **The totals agree.** Windup plus swing is 0.85 s for the light overhead on video. The developer data averages 0.84 s for 16 two-handed overheads. The quarterstaff's own overhead is 0.70 s in the game data, so this
  footage looks 0.15 s slower than its data. The hold phase explains it.
- **The split differs.** The game's release seems to begin while the weapon still looks held back, roughly 0.1 s before it visibly comes forward (Inferred). Use the developer numbers for
  the game rules, and let the animation hold its coil into the first part of the release.
- **The slash row is probably heavy slashes.** Hold plus heavy windup is 0.725 s, close to the 0.752 s seen (Inferred). It is not a guide for light slashes.
- **Heavy attacks are the same pose held longer.** The heavy overhead adds about 270 ms here, and about 350 ms with the Highland Sword below.
- **Contact comes 6 to 11 frames after the swing starts** (0.2 to 0.37 s), and later when the player is turning. One slash hit 16 frames in. That supports damage along the whole swing.

#### Measured from video (Highland Sword, 60 fps)

Overheads only, high and medium confidence counts. "Light" means no heavy attack label was shown.

| Overhead from ready | Count | Windup seen | Developer data | Contact after moving forward | Back to ready |
| --- | --- | --- | --- | --- | --- |
| Light | 2 | 0.54 s | 0.475 s | 0.28 s (1 count) | 0.35 s (1 count) |
| Heavy | 5 | 0.89 s (0.82 to 0.93) | 0.825 s | 0.22 s (4 counts) | 0.38 s (4 counts) |

- **Video and wiki agree.** Both windups look 0.065 s longer than the wiki's numbers, whose heavy value seems to be the light windup plus the 0.35 s hold. One heavy held for 1.32 s is
  left out, cause unknown.
- **The blade whips forward in 4 to 7 frames,** then the hands keep dropping for about 10 more. Contact falls in that later part.
- **Heavies reach the raised pose in about 25 frames and then hold almost still** for 25 to 30. Lights have no clear hold. That stillness is what makes a heavy readable.
- Back to ready is much shorter than the 1.4 s recovery in the data. The video cannot show when the game accepts the next attack, so use the data for the rules.

### 2. Body turning

- The first game put all rotation at the hips at once. The second spreads it: hips a little, upper torso more, arms and head most. (Official, NoFrag interview)
- Another interview describes mouse movement passing through ankles, knee and hip. (Wccftech, read through search results)
- Swings carry momentum, and dragging the blade backwards is deliberately limited. (Official FAQ)

- In five fast camera turns in the ready pose, chest, arms and staff turned with the camera from the first frame. In one, the head turned further than the chest. Hips and feet were
  out of view. (Video)

- **Hips, at 60 fps:** in seven camera turns of 32° to 59° while moving, head, chest and hips started within about 2 frames of the camera. The hips drifted 5° to 20° from the camera, sometimes ahead and
  sometimes behind, which looks like sway and not lag. Any real lag is under about 4 frames (0.07 s). (Video)
- **What visibly trails is cloth.** The side of the tabard swings out and settles later. (Video)
- **During attacks the chest twists 30° to 45° against the hips.** That comes from the attack animation, not from turning. (Video, rough)

So the whole body above the legs follows the camera at once while moving. A delay belongs in the feet at most, and in the hips only when turning on the spot, which neither video shows (Inferred).
The impression of weight comes from the chest twist in the attack, the slower turning during the swing, and loose cloth.

The game does have a tool for separating the two. The character's mesh can be held at its own angle, separate from the camera, with its own turn limit and blend time, and the animation code receives the
aim direction separately. The values are not in the public files. (Game data)

**How other games do the legs.** Developers on engine forums describe the same method: the upper body follows the camera at once, the feet stay planted, and a turning step plays when the
difference passes a threshold. The thresholds they mention run from 45° to 90°, so the plan's 60° is reasonable.

### 3. Mouse control and turn limits

- Turn limits ("turn caps") exist and are set per attack type. Patch 2.1.0 lowered slash and overhead turning to stop spinning; patch 2.2.0 changed stab and overhead.
- Parrying has its own turn limit, also lowered in 2.1.0.
- Turning while sprinting is limited more as speed rises.
- Patch 2.5 publishes turn cap values, and states that a higher number means a tighter limit. The unit is not explained.

| Attack | Turn cap after 2.5 |
| --- | --- |
| Greatsword stab / heavy stab | 52.5 / 55 |
| Messer stab / heavy stab | 50 / 52.5 |
| One Handed Spear slash / heavy slash | 47.5 / 50 |
| Special, one-handed / two-handed | 55 / 60 |
| Lance stab / heavy stab | 57.5 / 60 |

- **The pattern is useful without the unit:** heavy attacks are 2.5 tighter than light ones, long weapons are tighter, and special attacks are among the tightest.
- Sprint attacks use percentages in the same notes, 70 % for the charge and 72.5 % for the tackle, where higher also means less turning. The caps may therefore be the share of turning that is
  taken away, so 50 would halve it (Inferred).
- **Every attack's cap is now known** as `TurnLimitStrength` in the same table, and it matches the published values. (Game data)

| Turn cap | Slash | Overhead | Stab |
| --- | --- | --- | --- |
| Default, used by the Sword, dagger and other one-handed weapons | 40 | 40 | 40 |
| Same, heavy | 45 | 42.5 | 42.5 |
| Halberd | 50 | 47.5 | 47.5 |
| War Axe | 47.5 | 45 | 45 |
| Maul | 47.5 | 45 | 45 |

- **The kit also has the curves.** One follows the attack: 0.9 at the start, 1.0 in the middle, 0.9 at the end. Another follows how far you have turned: 1.0 at 0°, 1.15 at 100°, 1.275 at 190°.
  If cap, curve and turn are multiplied, a one-handed slash removes 36 to 40 % of your turning, and up to about half after a large turn. (Inferred, not proven)
- **The limit covers hold, windup and release,** and also a feint and the moment after a hit. Recovery has none. After a miss, a block or a wall hit, a fixed cap of 30 applies. (Installed game)
- Turning against the swing uses the same curve with a cap of 50 for slashes and overheads. Stabs probably have no such cap.
- No source gives degrees per second for attacks. Mordhau, a similar game, lists caps of 220 to 325 for sideways turning, higher for lighter weapons, also without a stated unit. (Mordhau wiki, search
  results only)
- **On screen, the camera turns more slowly in a swing.** Averages over 12 attacks: 55° per second late in the windup, 41 then 33 during the swing, 70 just after it. That is about half to three
  quarters of the speed around it. It does not prove the limit, because the mouse movement is unknown. Short peaks reached 271° per second in the windup and 170 in the swing. (Video)
- **The percent reading is now better supported.** The game's turn limiter stores separate left, right, up and down turn rates in percent, all 100 by default, plus a strength and a curve over
  the attack. It can also tighten the more you have already turned during the attack. (Game data) The published caps are this strength; that a cap of 50 means half is still Inferred.
- Players report the same from the outside: moving the mouse faster in a swing turns you less, a full 360° is not possible, and most of a big spin happens in the windup. (Steam discussion)
- Turning into the swing makes it land sooner, and turning away makes it land later. Both work during windup and release. (Wiki)

A longer release gives more steering for the same limit. At the plan's 180° per second, a 0.35 s release allows 63°, and a 0.475 s release allows 86°.

### 4. Movement

Game data, with Unreal's 1 unit = 1 cm:

| Speed | Chivalry 2 | RELIC RUN | Difference |
| --- | --- | --- | --- |
| Walk | 2.80 m/s | 3.65 m/s | 30 % faster |
| Sprint, start | 3.00 m/s | | |
| Sprint, full | 4.62 m/s, listed sprint time 3.875 s | 5.95 m/s | 29 % faster |
| Crawling when downed | 1.50 m/s | | |
| Bot, walk / full sprint | 2.50 / 4.30 m/s | | |

- **RELIC RUN already has the right proportion.** Full run is 1.63 times the walk, against 1.65 in Chivalry 2. Only the overall pace is higher.
- **Sprint builds slowly.** From 3.00 to 4.62 m/s in 3.875 s is about 0.42 m/s², if it rises evenly (Inferred).
- **All playable classes have the same speeds in this table.** Player tests of the sprint agree. Class guides and an older coaching video say Knight 80, Footman 100, Vanguard 120, so those numbers
  are either from an earlier version or not real speeds.
- **Heavier weapons slow you.** The table lists penalties of 0, 10, 20 and 30 for light, medium, heavy and super heavy weapons. The unit is not stated.
- **Sideways 0.775 and backward 0.575 of forward speed,** so about 2.17 and 1.61 m/s. RELIC RUN uses 0.85 and 0.70. (Installed game; that they multiply the walk is Inferred)
- **Attack step:** when the release begins, a character that is already moving is pushed forward at 4.5 m/s for 0.15 s, about 0.6 m. It does not happen when standing still. (Installed game; distance Inferred)
- **Chase bonus.** Running at an enemy's back makes you faster, so a slower class can catch a fleeing one. (Players, several sources)

A dodge and a jump each cost 12 stamina (Official, 2.2.0).

#### What makes walking feel good, and what was wrong (added for the movement work)

Measured in the game before the change: planted feet slid at 2.2 m/s while walking at 3.65 m/s and at about 3.8 m/s while running, the walk
began and ended within 0.15 s, the body turned on the spot without a single step, and turning at full run carried the whole speed round at once.

| Finding | Source | What RELIC RUN does |
| --- | --- | --- |
| Play rate and stride length are changed together; quality drops past about 15–20 % each | [Epic, Adapting Lyra animation](https://www.unrealengine.com/tech-blog/adapting-lyra-animation-to-your-ue5-game), [Pose Warping](https://dev.epicgames.com/documentation/en-us/unreal-engine/pose-warping-in-unreal-engine) | Clips sit at their measured speeds and play up to 1.25 times faster. Sideways goes to 1.6 because there is only one slow side step |
| Turning in place: the root turns back under the body, the chest follows the aim, the feet step after 45–90° | [Lyra animation docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/animation-in-lyra-sample-game-in-unreal-engine) | A foot steps at 55° or 0.24 m |
| Starting and stopping need their own numbers, and limited acceleration makes sharp turns cost speed | [Orange Duck, A New Movement Model](https://theorangeduck.com/page/new-movement-model), [Core character movement in 3D](https://gamedeveloper.com/design/analyzing-core-character-movement-in-3d) | 17 to start, 20 to stop, 27 to reverse, 11 m/s² at a full run |
| A few clips plus springs for lean and weight can carry a game, if the controls answer first | [Rosen, GDC](https://www.gdcvault.com/play/1020583/Advanced-Animation-with) | Lean is only on the bones. Hits, speed and camera do not wait for it |

Speeds were moved about halfway to Chivalry 2: walk 3.65 → 3.2, run 5.95 → 5.3, sideways 0.775 and backward 0.575 as in the game data. The run
takes 1.6 s to build up instead of 3.9 s, because the rooms are small. These are design choices, to be tuned by playing.

### 5. Impact

From the video:

| Time after contact | What happens |
| --- | --- |
| 0 to 1 frame | Health bar drops, damage number appears, camera kick starts on overheads |
| 0 to 2 frames | Blood on most hits; on a block, yellow sparks and a shield icon, no blood |
| 1 to 4 frames | X hit marker |
| 2 to 5 frames | The victim's head or torso bends |
| About 6 frames | Camera kick ends |

- **No pause on characters.** In four hits at 60 fps the weapon and picture kept moving in every frame. A pause of a single frame could still hide in the recording's own stutter.
- **A short pause on hard objects.** In three hits on a statue the player nearly stopped for about 3 to 5 frames (50 to 80 ms) before the debris appeared. Being blocked by the statue may explain
  part of it. Medium confidence.
- **Whether the weapon stops depends on its type.** Most cut and chop weapons pass through and can hit several enemies. Blunt weapons stop on the first one. (Wiki) The quarterstaff is
  blunt, but its follow-through was mostly hidden behind the body, so the video neither confirms nor rules this out.
- **Camera kick:** in the first video it appeared on overhead hits, not on the slashes or blocked overheads that were checked. In the second, two or three of four overhead hits pitched the camera by
  about 8° to 13° over 5 frames and back in about 5. Statue hits showed almost none. Low to medium confidence.

**From the installed game:**

- **No hit pause setting exists** in any file, which fits the video. A pause could only be in the program itself.
- **The attacker's own movement is cut to a tenth** for a moment after a hit. That may be the sense of contact.
- **Push back:** a person hit is pushed at about 6.25 m/s for 0.2 s, roughly 0.77 m. A blocked attacker slides back about 0.2 m, and a defender who parried about 0.45 m. (Distances Inferred)
- **Hitting a wall** stops you for 0.5 s at half movement speed.
- **A camera shake file exists:** 0.4 s, about 2.5° up and down and 1.1° sideways. Nothing refers to it, so it may be unused. The video suggested larger kicks.

For comparison, one hobby guide suggests 4 to 6 frames of hit stop for swords at 60 fps, and Obsidian tuned it per weapon in Avowed. Chivalry 2 seems to use none on people, so start with the camera kick
and keep pauses for walls, shields and other hard objects.

### 6. Readability

Torn Banner's patches repeatedly fix the same problem, a hit that lands before it looks like it should:

- Stab specials deal damage only after 0.10 s, so the weapon visibly arrives first (2.2.0).
- Early damage on sprint attacks was switched off (2.3), then on overheads (2.4).
- Weapon handles stopped counting as the blade (2.8).
- One-handed windups were lengthened (2.2.0). Sprint attack windup grew by 0.115 s (2.10).

**Rule to copy:** damage starts when the blade visibly moves forward, and only the blade hurts.

### 7 and 8. Opponents

**How bots choose.** Each possible action gets a score from the situation, and the best usable score normally wins. (Game data) The guide warns that a score is not a measured frequency.

| Action | Weight | When it becomes attractive |
| --- | --- | --- |
| Slash | 1 | Slowly after the last attack: 0.13 of full score at 2.5 s, full at 5 s |
| Overhead or stab | 2 | Fast, full score 1 s after the last attack; also looks at nearby teammates |
| Block | 1 | Within about 3 m, and not again until about 5 s after the last block |
| Shove | 2 | Rises with each time you recently blocked the bot |
| Feint | 1 | Random, with a cooldown |
| Wait | 1 | Always available at a low score, a quarter of full |

- **Reactions are separate lists.** An incoming attack offers block, dodge back, wait or jab. A successful block offers riposte, shove or riposte with feint.
- **Spacing has four named distances:** very close, own attack range, outside the enemy's range, and standoff. The distance also varies over time, so bots do not stand still.
- **Difficulty is a set of settings per personality:** reaction time to events, how many frames late the bot sees your position, a turn limit, a separate turn limit when blocking, another for dragging
  a swing, and accuracy values for blocking, combos and ripostes. Easier bots also lose the feint.

| Setting, confirmed in the installed game | Normal | NormalSmart |
| --- | --- | --- |
| Reaction time | 0 | 0 |
| Enemy position seen late by | 10 frames | 10 frames |
| Turn limits | 0, probably meaning none (Inferred) | 0 |
| Accuracy: incoming attack | 0.2 | 1.0 |
| Accuracy: after a successful parry | 0.2 | 1.0 |
| Accuracy: combos | 0.3 | 0.5 |

- Only Normal has a weight above 0, so ordinary bots probably use it (Inferred).
- **Blocking:** as a reaction, a bot waits 0 to 0.05 s and holds for 1.0 s. A block without an incoming attack is held for 0.5 s.
- **Waiting:** 0.75 to 1.5 s. **Riposte delay:** 0.2 to 0.35 s.
- **Turning:** 130° per second, set when a bot takes over a character. RELIC RUN enemies turn at 220° per second.
- **Ordinary bots do not feint** and answer an attack only with a block or a dodge back.
- **What this means:** difficulty comes from how often a bot answers correctly, not from how late it answers.

`EnemyMind` already covers the reaction delay, blocking and feints. Worth copying: seeing the player slightly late, and separate turn limits for moving, blocking and attacking.

**How they move.** One article says the developers wanted them to behave like players (secondhand, search results only). In the video, which looks like human players, opponents waited at roughly 3 to 5 body lengths, stepped in to about 1 to 1.5, and circled at
about 2. These distances are rough. In the one block that could be timed, the guard went up about 25 frames (0.83 s) after the player's heavy windup began. For players, Torn Banner advises keeping every opponent in front of you, because a parry covers one direction. Record human
players rather than bots if the enemies should look skilled.

## Defense rules, for phase 9

| Rule | Detail | Mark |
| --- | --- | --- |
| Combo | After an unblocked attack, the next one skips the windup. Costs stamina. A blocked attack cannot be comboed | Wiki |
| Combo timing | Separate short value per weapon: Rapier 0.20 s, One Handed Spear 0.25 s, Dane Axe 0.175 s | Official, 2.4.2 |
| Block | Costs stamina to raise and to hold. Blocked blows cost a third of their damage in stamina | Wiki |
| Riposte | Attack within 0.5 s after a block. Faster, free of stamina, and blocks hits from the front for about 0.5 s | Wiki |
| Counter | From block, start the same attack type after the enemy's release begins and before it lands. No stamina lost to the hit, then the same 0.5 s of protection | Wiki |
| Counter window | Varies with weapon speed; faster weapons get a slightly smaller window | Official, 2.4 |
| Wrong counter | Within 0.10 s of the hit it becomes a parry and riposte, not damage | Official, 2.2.3 |
| Feint | Switch attack during windup only, and only once. Costs stamina | Wiki |
| Cancel | During windup only, for a little stamina | Wiki |
| Heavy attack | Costs stamina, and a dash cannot cancel its windup | Official, 2.2.0 |
| Interruption | Being hit during windup or release stops your attack | Wiki |
| Miss | You are locked in for the whole release, and briefly after it | Wiki |
| Jab | Interrupts an attack still in windup. 10 damage, can be blocked | Wiki |
| Kick | Breaks a held block. 5 damage, does not interrupt attacks | Wiki |
| Hitting a wall | Ends the release at once, then 0.5 s before the next action | Wiki; Official, 2.3 |

The 0.10 s forgiveness is worth copying early. It is cheap to add, and it matters more here because camera gestures arrive later than key presses.

## What RELIC RUN already has

| Plan phase | State | What exists | What is missing |
| --- | --- | --- | --- |
| 1 Reference | Partly | Characters, clips and weapons | Recordings |
| 2 Movement | Partly | 2D blend tree, acceleration, slower backward and sideways | Clips at the real sideways and backward speeds |
| 3 Timing | Done | `MeleeAttack` data; `FighterAnimator` fits clips to durations | Chivalry-like proportions |
| 4 Hit detection | Different method | One reach-and-angle test at mid-strike (`MeleeRules`) | Damage along the blade's path |
| 5 Impact | Partly | Knockback, stagger, block reaction, sound, damage numbers, shake when the player is hurt | Camera kick when you land a hit, flinch by direction, blade stopping on walls, very short hit stop |
| 6 Turning | Partly | Upper-body layer | Body cascade, planted feet, mouse turn limit in the strike |
| 7 Enemies | Mostly done | `EnemyMind`, `AttackDirector`, 0.25 to 0.40 s reaction, circling, feints | Gradual body turning |
| 8 Final slash | Open | Own 60-frame clips | Motion capture pass |
| 9 Defense | Partly | Four attack types, block, duck, jump, dash, enemy feints | Parry, riposte, counter, player feint, jab, kick |

Details behind the table:

- **Turning.** `PlayerController` adds the mouse turn directly to the body's yaw, up to 60° in one frame, in every attack phase. Head steering is limited to 140° per second.
  Enemies turn at 220° per second during windup and stop 0.18 s before the strike.
- **Feet.** The step clips sit at 1.4 m/s in the blend tree, but the player walks sideways at 3.65 × 0.85 = 3.10 m/s and backward at 3.65 × 0.7 = 2.56 m/s. If the clips
  were made for 1.4 m/s, the feet slide by a factor of about 2.2 and 1.8. Check this by eye first.
- **Flinch.** Enemies play one flinch clip, and only when they are not already attacking or blocking.

## Recommended order of work

The plan starts from zero. This order starts from the current game and puts the largest visible gaps first.

1. **No more recording is needed.** Only the feet are still unseen, and they can be tuned by eye.
2. **Turn limit and planted feet.** Keep the camera instant. Limit turning during the strike, let the body follow the camera, and let the feet step after it when standing still.
   The attack rules stay the same.
3. **Damage along the blade.** Replace the single mid-strike test with a sweep during the whole strike. Do this before step 4, because a longer strike with one hit instant only
   feels late.
4. **New proportions:** shorter windup, longer strike and longer recovery for the player's weapons, with combos that skip the windup.
5. **Camera kick and directional flinch,** with a short pause only when the blade hits something hard.
6. **Sideways and backward clips** at the real speeds.
7. **Parry, riposte, then counter.**

### Starting values to replace the plan's

| Setting | Plan | Use instead | Basis |
| --- | --- | --- | --- |
| Rusty Sword slash | 0.45 / 0.35 / 0.60 s | 0.25 / 0.425 / 0.75 s | Sword, plus 0.10 s for the hold phase |
| Hall Monitor slash | not set | 0.45 / 0.60 / 1.05 s | Halberd, same addition |
| Greataxe slash | not set | 0.425 / 0.55 / 1.00 s | War Axe, same addition |
| Big Bonk Hammer slash | not set | 0.475 / 0.55 / 1.15 s | Maul, same addition |
| Twin Daggers slash | not set | 0.20 / 0.40 / 0.75 s | Dagger, same addition |
| Overhead and thrust | not set | Same weapon's overhead and stab, plus 0.10 s windup | Developer data |
| Heavy attack | not set | 0.35 s hold + the weapon's heavy windup, 0.75 s in all for the sword | Installed game; fits both videos |
| Combo after a hit | not set | Skip recovery, next strike after 0.225 s | Sword, game data |
| Turning in the strike | 180°/s | Keep 60 % of the mouse turn, about 50 % for the Hall Monitor and hammer, and never more than 180°/s | My reading of the turn caps; the video shows a similar slowdown |
| Turning in a heavy strike | not set | Keep about 55 % | Turn caps |
| Feet step angle | 60° | 60° | Forum range of 45° to 90° |
| Upper body delay | 0.06 s | None | None seen in either video |
| Hip delay | 0.15 s | None while moving; 0.15 s when turning on the spot, unconfirmed | Under 0.07 s in the 60 fps video |
| Sideways / backward factor | not set | 0.775 / 0.575 | Installed game |
| Step in a strike, only when moving | not set | About 0.6 m in 0.15 s | Installed game |
| Player walk / run | not set | 2.80 / 4.62 m/s for Chivalry 2's pace, or keep 3.65 / 5.95 | Game data; levels are built for the current speed |
| Enemy turn speed | not set | Try 130°/s instead of 220°/s | Installed game |
| Enemy mistakes | not set | Tune how often an enemy answers correctly, not only how fast | Installed game |
| Camera kick on overhead hits | not set | About 0.2 s in all | Video |
| Hit stop on characters | 0.06 s | None | None seen at 60 fps |
| Hit stop on walls and hard objects | not set | About 0.06 s | Statue hits, 3 to 5 frames |
| Enemy windup | 0.45 s | Keep 0.6 s light, 1.0 s heavy | Requirement FR-CMB-10 |
| Enemy reaction | 0.25 to 0.40 s | Keep | See below |

**This changes the balance.** A Rusty Sword that keeps hitting would land about every 0.425 + 0.225 = 0.65 s, against 1.02 s today, so about 60 % more damage. Chivalry 2 pays for this with stamina
on every combo. Add that cost in the same change, or lower the damage.

**Misses cost more.** Recovery after a miss grows from 0.45 s to 0.75 s, which fits requirement FR-CMB-18.

**Keep enemy windups at 0.6 s and 1.0 s.** This is requirement FR-CMB-10, and a duck or block made in front of the camera needs that time.

**Enemy blocking still works.** Enemies react after 0.25 to 0.40 s, and the middle of the new Rusty Sword strike comes at 0.25 + 0.425 / 2 = 0.46 s. Combos are faster: their next strike begins after
0.225 s, so the slowest enemies would block those too late.

**The 0.10 s for the hold phase is a judgment.** The two videos show 0.07 and 0.25 s. Tune it by feel, but do not use the bare 0.15 s windup, which is quicker than the attack looks in Chivalry 2.

## Unity notes (project version 6000.3)

- **The plan links the wrong versions.** This project uses Unity 6000.3, whose Animation Rigging version is 1.4.1. The package is not installed.
- **Animation Rigging may not be needed.** `Animator.SetBoneLocalRotation` inside `OnAnimatorIK` can turn the hips and spine, and Unity's page names that exact use. The layer needs
  **IK Pass** switched on, which `HumanAnimatorFactory` does not do yet.
- **`Physics.SphereCast` ignores colliders it already overlaps.** Unity's documentation confirms the plan's extra `OverlapSphere` at the start.
- **Five blade points are enough.** On a 0.9 m blade they are 0.225 m apart, so a cast radius of at least 0.1125 m leaves no gaps.
- **Low frame rates are safe with a sweep.** A 150° slash with 2 m reach lasting 0.25 s moves the tip about 0.70 m per frame at 30 fps. That could skip a thin target without a sweep.
  Over 0.40 s it is about 0.44 m.
- **Hit stop needs its own clock per fighter.** Setting `Animator.speed` to 0 freezes only the pose. Swings run on `WaitForSeconds` and `Time.time`, so the damage timer would run on. Do not
  use `Time.timeScale`, because the menus and pause already control it, and it would freeze every enemy.
- **One rule for everyone.** FR-CMB-16 says the player, soldiers and bosses share the same hit rules, so a blade sweep must serve all three. Keep duck, jump and side step as the
  answers on top of it.

## What is still unknown

1. How the feet follow a turn, and what the hips do when turning on the spot. The normal third-person camera cuts the picture at mid-thigh, so ordinary gameplay videos cannot show it.
2. How the turn cap and its curves combine. The parts are known, the calculation is in the game's program.
3. How quickly a light attack leaves the hold phase.
4. Whether the camera shake file is used.

The installed game was read on Windows for this, see [RESULTS.md](chivalry-windows/results/RESULTS.md). The rest is not in its files, or could not be found there.

## Where this search stopped

Checked: developer interviews and FAQ, all major patch notes from 2.0.1 to 2.11, the wiki's weapon and combat pages, the community modding guide and SDK, Steam discussions, a
making-of article, a 50 minute mechanics guide (no numbers in either), and two gameplay videos.

Not checked: Reddit threads, which Claude's browser is not allowed to open (search previews only), the community Discord, the developers' recorded
streams, and slashes and stabs at 60 fps.

## Sources

| Source | Used for | How it was read |
| --- | --- | --- |
| Quarterstaff gameplay video, YouTube id `JSQKToZPJAk`, downloaded at 720p and 30 fps | Measured timing, impact, turning | Frames, by a subagent |
| Highland Sword gameplay video, YouTube id `bfMFa1NHK3I`, 720p at 60 fps | Overhead timing, hips, turn speed, impact | Frames, by a subagent |
| [NoFrag interview, 2019](https://nofrag.com/interview-chivalry-2-bigger-better-stronger/) | Body rotation shares, limits on dragging | Page |
| [Chivalry 2 FAQ](https://chivalry2.com/faq/) | Dragging and momentum | Page |
| [Advanced combat recap](https://chivalry2.com/2022/03/24/advanced-combat-twitch-stream-recap) | Feint, kick, jab, positioning | Page |
| [Patch 2.1.0](https://chivalry2.com/2021/08/10/update-house-galencourt/) | Turn limits, sprint turning | Page |
| [Patch 2.2.0](https://chivalry2.com/2021/10/25/chivalry-2-content-update-fight-knight-2-2/) | Windups, stamina, stab delay | Page |
| [Patch 2.2.3](https://chivalry2.com/2021/11/10/chivalry-2-hotfix-2-2-3-animation-fixes/) | Parry forgiveness | Page |
| [Patch 2.3](https://chivalry2.com/2021/11/26/merry-chivmas-patch-notes-2-3/) | Wall hit delay, sprint attack damage | Page |
| [Patch 2.4](https://chivalry2.com/2022/01/26/house-aberfell-patch-notes) | Counter windows, overhead damage | Page |
| [Patch 2.4.2](https://chivalry2.com/2022/03/28/patch-2-4-2/) | Combo values; matches two stab windups in the table | Page |
| [Patch 2.5](https://chivalry2.com/2022/05/30/chivalry-2-content-update-tenosian-invasion-patch-notes-2-5/) | Turn caps, Warhammer windups | Page |
| [Patch 2.6](https://chivalry2.com/2022/10/04/reinforced-update-patch-notes/) | Highland Sword windups | Page |
| [Patch 2.7](https://chivalry2.com/2022/11/30/winter-war-patch-notes-2-7/) | Quarterstaff description | Page |
| [Patch 2.8](https://chivalry2.com/2023/04/26/patch-notes-2-8/) | Weapon handles | Page |
| [Patch 2.10](https://chivalry2.com/2024/03/05/chivalry-2-duel-of-the-fetes/) | Sprint attack windup | Page |
| [Chivalry II wiki, weapons](https://chivalry.wiki.gg/wiki/Category:Weapons_(Chivalry_II)) | Attack timings, provided by Torn Banner | Page, opened in the browser |
| [Chivalry II wiki, combat](https://chivalry.wiki.gg/wiki/Combat_(Chivalry_II)) | Combo, block, riposte, counter, feint rules | Page, opened in the browser |
| [ArgonSDK Field Guide](https://knutschbert.github.io/ArgonSDK-FieldGuide/) by Knutschbert and contributors, CC BY 4.0 | Speeds, weapon penalties, bot decisions | Page and its source files |
| [ArgonSDK](https://github.com/Chiv2-Community/ArgonSDK) by the Chivalry 2 modding community | Attack table, turn caps and curves, bot settings, setting names | Source files and about 30 asset files, read with CUE4Parse |
| [Chivalry 2 modding wiki](https://github.com/SageFlare/Chivalry2-Mod-Wiki/blob/main/game-modes/bots.md) | Cross-check of bot scoring | Source file |
| [Steam: turning during a swing](https://steamcommunity.com/app/1824220/discussions/0/3421062490373149258/) | How players experience the turn limit | Page |
| [All Things Chases, video](https://www.youtube.com/watch?v=wopEs8LDukg) | Chase bonus, older class speeds | Transcript |
| [Reddit: movement speed test](https://www.reddit.com/r/Chivalry2/comments/ohpwrs/all_classes_have_the_same_movement_speed) | Same sprint speed for all classes | Search results only |
| [Mordhau wiki, Arming Sword](https://mordhau.fandom.com/wiki/Arming_Sword) and [Polehammer](https://mordhau.fandom.com/wiki/Polehammer) | Turn caps in a similar game | Search results only |
| [ExpertBeacon on bots](https://expertbeacon.com/does-chivalry-2-have-bots-in-multiplayer/) | Aim of the bot design | Search results only |
| [Unreal forum 1](https://forums.unrealengine.com/t/proper-lower-body-leg-animation/12054), [Unreal forum 2](https://forums.unrealengine.com/t/first-person-turn-in-place/49875) | Planted feet and turning steps | Search results only |
| [Wccftech interview](https://wccftech.com/chivalry-ii-interview-with-torn-banner-studios-steve-piggott-and-alex-hayter/) | Ankles, knee and hip | Search results only |
| [PlayStation Blog, classes](https://blog.playstation.com/?p=349985) and class guides | Relative class speeds | Search results only |
| [PC Gamer on Avowed](https://www.pcgamer.com/games/rpg/if-youve-been-worried-about-avowed-not-looking-punchy-enough-obsidians-combat-designer-has-a-hitstop-animation-superpower-that-might-reassure-you) | Hit stop per weapon | Page |
| [Hit stop guide for 2D games](https://freegamesprites.com/es/news/game-feel-2d-combat-juice-tricks) | Rough hit stop frames | Page |
| [80 Level on strikes](https://80.lv/articles/separation-compensation-principle-in-strikes-animation) | Phase 8: legs and body nearly stop before the weapon speeds up | Page |
| [SphereCast, 6000.3](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Physics.SphereCast.html) | Overlap limitation | Page |
| [SetBoneLocalRotation, 6000.3](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Animator.SetBoneLocalRotation.html) | Turning hips and spine | Page |
| [OnAnimatorIK, 6000.3](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/MonoBehaviour.OnAnimatorIK.html) | IK Pass | Page |
| [Animation Rigging, 6000.3](https://docs.unity3d.com/6000.3/Documentation/Manual/com.unity.animation.rigging.html) | Package version | Page |
