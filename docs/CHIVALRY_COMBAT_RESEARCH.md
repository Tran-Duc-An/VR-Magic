# Chivalry 2-style combat: research findings

Dec 24, 2026. Answers the questions in [CHIVALRY_COMBAT_PLAN.md](CHIVALRY_COMBAT_PLAN.md) from published sources, and compares them with the
melee code already in RELIC RUN (`Assets/LHAN`).

This is desk research. Nobody has recorded or measured Chivalry 2 footage yet, so plan phase 1 is still open.

## Main findings

1. **The plan's timing guess has the wrong shape.** Chivalry 2 winds up quickly and swings for a long time. A longsword slash is listed as 0.225 s windup,
   0.475 s release, 0.80 s recovery. The plan guessed 0.45 / 0.35 / 0.60.
2. **RELIC RUN has the same wrong shape.** The Rusty Sword is 0.45 / 0.25 / 0.45, and the blow lands at one instant in the middle of the strike. There is
   nothing for the player to steer.
3. **The body turns by share as well as by delay.** Torn Banner says the hips turn a little, the upper torso more, and the arms and head most. The plan covers
   only the delay.
4. **RELIC RUN turns the whole body at once with the mouse.** That is how Torn Banner describes the first Chivalry, and what they rebuilt for the second.
5. **Much of the plan is already built:** three-part attacks, durations stored as data, an upper-body layer, enemy reaction delay, spacing, feints, and a limit
   of two attackers.
6. **Four things have no published number:** turn limit, hit stop, movement speed in m/s, and bot reaction time. These need your recordings.

## How sure each fact is

| Mark | Meaning |
| --- | --- |
| **Official** | Read directly on a Torn Banner page, or in an interview they answered |
| **Wiki** | Community wiki. It blocks automated reading, so the numbers come from search results, not from the page itself |
| **Code** | Read in this repository on the date above |
| **Inferred** | My conclusion from the facts, not stated by any source |

## Answers to the eight questions

| # | Question | Answer so far | Still to measure |
| --- | --- | --- | --- |
| 1 | Attack timing | Found for several weapons, see below | What the eye sees, which can differ from the listed values |
| 2 | Body turning order | Share per body part is known; delays are not | Delay of head, chest, hips and feet |
| 3 | Mouse control of a hit | Allowed but limited; limits differ by attack | The limit in degrees per second |
| 4 | Movement | Relative class speeds only | Speed, acceleration, step length when attacking |
| 5 | First frames after a hit | Nothing published on hit stop | Everything on the impact checklist |
| 6 | Readable poses | Design rules found, no pose sheet | Screenshots of the last windup frame |
| 7 | Opponent footwork | Advice for players only | Distance and direction per attack phase |
| 8 | Opponent reaction | Nothing published on bots | Turn speed and reaction delay |

### 1. Attack timing

Slash timings in seconds. The wiki does not state the unit. Seconds is a safe reading, because Torn Banner's patch 2.4.2 gives the longsword stab windup as 0.275 and
the Messer's as 0.3, and the wiki lists the same two values.

| Weapon | Windup | Release | Recovery | Total | Heavy windup | Mark |
| --- | --- | --- | --- | --- | --- | --- |
| Sword (one hand) | 0.15 | 0.425 | 0.75 | 1.325 | 0.50 | Wiki |
| Longsword | 0.225 | 0.475 | 0.80 | 1.50 | 0.575 | Wiki |
| Messer | 0.325 | 0.525 | 0.95 | 1.80 | 0.675 | Wiki |
| Battle Axe | 0.3255 | 0.55 | 0.90 | 1.776 | 0.6755 | Wiki |
| Maul | 0.375 | 0.55 | 1.15 | 2.075 | not found | Wiki |
| *Plan's guess* | 0.45 | 0.35 | 0.60 | 1.40 | | |
| *RELIC RUN Rusty Sword* | 0.45 | 0.25 | 0.45 | 1.15 | | Code |
| *RELIC RUN Greataxe* | 0.75 | 0.32 | 0.80 | 1.87 | | Code |

Share of the whole attack spent in each part:

| | Windup | Release | Recovery |
| --- | --- | --- | --- |
| Chivalry 2, five weapons above | 11 to 18 % | 27 to 32 % | 51 to 57 % |
| Plan's guess | 32 % | 25 % | 43 % |
| RELIC RUN Rusty Sword | 39 % | 22 % | 39 % |

What this shows:

- **Heavier weapons mostly gain windup and recovery.** From Sword to Maul, windup grows by 0.225 s and recovery by 0.40 s, but release by only 0.125 s.
- **A heavy attack adds 0.35 s of windup.** That holds for all four weapons with a listed value.
- **Time until the blade reaches the target matters more than windup alone.** To the middle of the release, the longsword takes 0.225 + 0.475 / 2 = 0.46 s. The Rusty
  Sword takes 0.45 + 0.25 / 2 = 0.58 s.
- **Combos have their own, shorter timing.** Official notes list combo values such as 0.2 s for the Rapier and 0.175 s for the Dane Axe. I read these as the windup of
  the next swing, which would mean a combo skips most of the recovery (Inferred).

A second fan site, the Arms Compendium, does not explain its "speed" score, but it ranks these five weapons in the same order. The wiki numbers may still be
older than the current patch.

### 2. Body turning

- The first game put all rotation at the hips at once. The second spreads it: hips a little, upper torso more, arms and head most. (Official, NoFrag interview)
- Another interview describes mouse movement passing through ankles, knee and hip. (Wccftech, read through search results)
- Swings carry momentum, and dragging the blade backwards is deliberately limited. (Official FAQ)

The two interviews fit together: the upper body leads and covers most of the angle, then the legs catch up (Inferred). No source gives angles or delays.

### 3. Mouse control and turn limits

- Turn limits ("turn caps") exist and are set per attack type. Patch 2.1.0 lowered slash and overhead turning to stop spinning; patch 2.2.0 changed stab and overhead.
- Parrying has its own turn limit, also lowered in 2.1.0.
- Turning while sprinting is limited more as speed rises.
- No official source gives degrees per second.

A longer release gives more steering for the same limit. At the plan's 180° per second, a 0.35 s release allows 63°, and a 0.475 s release allows 86°.

### 4. Movement

Published class speeds are only relative: Knight 80, Footman 100, Vanguard 120. A dodge and a jump each cost 12 stamina (Official, 2.2.0).

### 5. Impact

I found nothing on Chivalry 2's hit stop, so 0.06 s stays a guess. General evidence:

- Obsidian tuned hit stop separately for every weapon in Avowed, and also changed the animation by type of hit.
- One hobby guide suggests 2 to 3 frames for daggers, 4 to 6 for swords, and 6 to 10 for hammers and greatswords, at 60 fps. Treat these as rough.

The plan's 0.06 s is about 4 frames, the low end for a sword. Use one value per weapon, not one for the whole game.

### 6. Readability

Torn Banner's patches repeatedly fix the same problem, a hit that lands before it looks like it should:

- Stab specials deal damage only after 0.10 s, so the weapon visibly arrives first (2.2.0).
- Early damage on sprint attacks was switched off (2.3), then on overheads (2.4).
- Weapon handles stopped counting as the blade (2.8).
- One-handed windups were lengthened (2.2.0). Sprint attack windup grew by 0.115 s (2.10).

**Rule to copy:** damage starts when the blade visibly moves forward, and only the blade hurts.

### 7 and 8. Opponents

No source describes how the bots move or react. For players, Torn Banner advises keeping every opponent in front of you, because a parry covers one direction. Record human
players rather than bots if the enemies should look skilled.

## Defense rules, for phase 9

| Rule | Detail | Mark |
| --- | --- | --- |
| Riposte | A fast attack straight after a parry, which also protects you briefly | PC Gamer |
| Counter | Match the attacker's type just before the hit lands | PC Gamer |
| Counter window | Varies with weapon speed; faster weapons get a slightly smaller window | Official, 2.4 |
| Wrong counter | Within 0.10 s of the hit it becomes a parry and riposte, not damage | Official, 2.2.3 |
| Feint | Almost any attack into another, including jab and kick | Official, combat recap |
| Heavy attack | Costs stamina, and a dash cannot cancel its windup | Official, 2.2.0 |
| Kick and jab | Each blocks its own kind. A kick does not interrupt attacks | Official, combat recap |
| Hitting a wall | 0.5 s before the next action | Official, 2.3 |

The 0.10 s forgiveness is worth copying early. It is cheap to add, and it matters more here because camera gestures arrive later than key presses.

## What RELIC RUN already has

| Plan phase | State | What exists | What is missing |
| --- | --- | --- | --- |
| 1 Reference | Partly | Characters, clips and weapons | Recordings |
| 2 Movement | Partly | 2D blend tree, acceleration, slower backward and sideways | Clips at the real sideways and backward speeds |
| 3 Timing | Done | `MeleeAttack` data; `FighterAnimator` fits clips to durations | Chivalry-like proportions |
| 4 Hit detection | Different method | One reach-and-angle test at mid-strike (`MeleeRules`) | Damage along the blade's path |
| 5 Impact | Partly | Knockback, stagger, block reaction, sound, damage numbers, shake when the player is hurt | Hit stop, flinch by direction, shake when you land a hit, blade stopping on walls |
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

1. **Record Chivalry 2 (you).** Only the turn limit, body delays and hit stop are essential now.
2. **Turn limit and body cascade.** Keep the camera instant. Limit body yaw during the strike, and split the remaining angle over hips, spine, chest and head. This changes the
   look most, and the attack rules stay the same.
3. **Damage along the blade.** Replace the single mid-strike test with a sweep during the whole strike. Do this before step 4, because a longer strike with one hit instant only
   feels late.
4. **New proportions.** Shorter windup and longer strike for the player's weapons.
5. **Hit stop and directional flinch.**
6. **Sideways and backward clips** at the real speeds.
7. **Parry, riposte, then counter.**

### Starting values to replace the plan's

| Setting | Plan | Use instead | Basis |
| --- | --- | --- | --- |
| Player sword windup | 0.45 s | 0.25 s | Near the longsword's 0.225 s |
| Player sword strike | 0.35 s | 0.45 s | Near the longsword's 0.475 s |
| Player sword recovery | 0.60 s | 0.70 s | Slightly under the longsword's 0.80 s, for single-player pace |
| Heavy attack | not set | +0.35 s windup | Same in four weapons |
| Turn limit in the strike | 180°/s | 180°/s, unconfirmed | No published value |
| Share of the turn | not set | Hips 15 %, spine 25 %, chest 30 %, head and arms 30 % | Guess that follows the published order |
| Hit stop | 0.06 s | Dagger 0.04 s, sword 0.07 s, hammer and greataxe 0.12 s | One rough guide; tune per weapon |
| Enemy windup | 0.45 s | Keep 0.6 s light, 1.0 s heavy | Requirement FR-CMB-10 |
| Enemy reaction | 0.25 to 0.40 s | Keep | See below |

**Pace check.** With the current rule that a landed hit shortens recovery by 30 %, repeated sword hits would come every 0.25 + 0.45 + 0.49 = 1.19 s. Today it is
0.45 + 0.25 + 0.315 = 1.02 s. If that feels slow, shorten recovery after a hit further, as combos seem to do in Chivalry 2.

**Do not copy the short windup to enemies.** The game's own rule guarantees at least 0.6 s, and a duck or block made in front of the camera needs that time.

**Enemy blocking changes with a 0.25 s windup.** Enemies react after 0.25 to 0.40 s, so the block goes up during the strike, not the windup. It still comes before mid-strike at
0.25 + 0.45 / 2 = 0.475 s, but a player who turns into the swing can beat it. That matches Chivalry 2's idea of dragging. Test that it is not too easy.

## Unity notes (project version 6000.3)

- **The plan links the wrong versions.** This project uses Unity 6000.3, whose Animation Rigging version is 1.4.1. The package is not installed.
- **Animation Rigging may not be needed.** `Animator.SetBoneLocalRotation` inside `OnAnimatorIK` can turn the hips and spine, and Unity's page names that exact use. The layer needs
  **IK Pass** switched on, which `HumanAnimatorFactory` does not do yet.
- **`Physics.SphereCast` ignores colliders it already overlaps.** Unity's documentation confirms the plan's extra `OverlapSphere` at the start.
- **Five blade points are enough.** On a 0.9 m blade they are 0.225 m apart, so a cast radius of at least 0.1125 m leaves no gaps.
- **Low frame rates are safe with a sweep.** A 150° slash with 2 m reach lasting 0.25 s moves the tip about 0.70 m per frame at 30 fps. That could skip a thin target without a sweep.
  Over 0.45 s it is about 0.39 m.
- **Hit stop needs its own clock per fighter.** Setting `Animator.speed` to 0 freezes only the pose. Swings run on `WaitForSeconds` and `Time.time`, so the damage timer would run on. Do not
  use `Time.timeScale`, because the menus and pause already control it, and it would freeze every enemy.
- **One rule for everyone.** FR-CMB-16 says the player, soldiers and bosses share the same hit rules, so a blade sweep must serve all three. Keep duck, jump and side step as the
  answers on top of it.

## What to record next

1. Record at a constant 60 fps, longsword, third person.
2. Flick the camera 90° while standing, 5 times. Note the first moving frame of head, chest, hips and foot. This gives the body delays.
3. Slash while turning as fast as possible, 5 times. Divide the degrees the body turned by the release time. This gives the turn limit.
4. Hit a body, a shield and a wall, 5 times each. Count the frames in which the blade does not move. This gives hit stop.
5. Do one still slash and compare it with 13.5 / 28.5 / 48 frames, the wiki's longsword values at 60 fps. If they agree within 2 frames, the other weapons need no measuring.

## Sources

| Source | Used for | How it was read |
| --- | --- | --- |
| [NoFrag interview, 2019](https://nofrag.com/interview-chivalry-2-bigger-better-stronger/) | Body rotation shares, limits on dragging | Page |
| [Chivalry 2 FAQ](https://chivalry2.com/faq/) | Dragging and momentum | Page |
| [Advanced combat recap](https://chivalry2.com/2022/03/24/advanced-combat-twitch-stream-recap) | Feint, kick, jab, positioning | Page |
| [Patch 2.1.0](https://chivalry2.com/2021/08/10/update-house-galencourt/) | Turn limits, sprint turning | Page |
| [Patch 2.2.0](https://chivalry2.com/2021/10/25/chivalry-2-content-update-fight-knight-2-2/) | Windups, stamina, stab delay | Page |
| [Patch 2.2.3](https://chivalry2.com/2021/11/10/chivalry-2-hotfix-2-2-3-animation-fixes/) | Parry forgiveness | Page |
| [Patch 2.3](https://chivalry2.com/2021/11/26/merry-chivmas-patch-notes-2-3/) | Wall hit delay, sprint attack damage | Page |
| [Patch 2.4](https://chivalry2.com/2022/01/26/house-aberfell-patch-notes) | Counter windows, overhead damage | Page |
| [Patch 2.4.2](https://chivalry2.com/2022/03/28/patch-2-4-2/) | Checks the wiki timings; combo values | Page |
| [Patch 2.8](https://chivalry2.com/2023/04/26/patch-notes-2-8/) | Weapon handles | Page |
| [Patch 2.10](https://chivalry2.com/2024/03/05/chivalry-2-duel-of-the-fetes/) | Sprint attack windup | Page |
| [Chivalry II wiki, weapons](https://chivalry.wiki.gg/wiki/Category:Weapons_(Chivalry_II)) | Attack timings | Search results only |
| [Arms Compendium](https://chivalry2.rule2k.com/) | Speed ranking | Page |
| [Wccftech interview](https://wccftech.com/chivalry-ii-interview-with-torn-banner-studios-steve-piggott-and-alex-hayter/) | Ankles, knee and hip | Search results only |
| [PC Gamer combat guide](https://www.pcgamer.com/chivalry-2-weapons-classes-guide) | Riposte, counter | Page |
| [PlayStation Blog, classes](https://blog.playstation.com/?p=349985) and class guides | Relative class speeds | Search results only |
| [PC Gamer on Avowed](https://www.pcgamer.com/games/rpg/if-youve-been-worried-about-avowed-not-looking-punchy-enough-obsidians-combat-designer-has-a-hitstop-animation-superpower-that-might-reassure-you) | Hit stop per weapon | Page |
| [Hit stop guide for 2D games](https://freegamesprites.com/es/news/game-feel-2d-combat-juice-tricks) | Rough hit stop frames | Page |
| [80 Level on strikes](https://80.lv/articles/separation-compensation-principle-in-strikes-animation) | Phase 8: legs and body nearly stop before the weapon speeds up | Page |
| [SphereCast, 6000.3](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Physics.SphereCast.html) | Overlap limitation | Page |
| [SetBoneLocalRotation, 6000.3](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Animator.SetBoneLocalRotation.html) | Turning hips and spine | Page |
| [OnAnimatorIK, 6000.3](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/MonoBehaviour.OnAnimatorIK.html) | IK Pass | Page |
| [Animation Rigging, 6000.3](https://docs.unity3d.com/6000.3/Documentation/Manual/com.unity.animation.rigging.html) | Package version | Page |
