# Chivalry 2-style combat research plan

Dec 24, 2026 · @Le Hoang An

The goal is a player and enemies that move, turn and hit like Chivalry 2, starting with one slash and building the rest of the combat on top of it. The plan assumes Unity, a humanoid character and single-player.

## Research questions

Eight questions decide whether the result looks like Chivalry 2. Each one ends in something you can use in the game.

| # | Question | How to answer it | Result |
| --- | --- | --- | --- |
| 1 | How long are the windup, release and recovery of each attack? | Count frames in recorded footage | Timing table |
| 2 | In what order do the feet, hips, chest and arms turn, and how far behind the camera is each? | Step through a quick turn in third person | Delay per body part |
| 3 | How much can the mouse speed up or delay a hit? | Swing at a still target while turning with, against and not at all | Turn speed limit during release |
| 4 | How does the character speed up, slow down and step forward when attacking? | Record movement beside evenly spaced marks | Movement settings |
| 5 | What happens on screen in the first 10 frames after a hit? | Step through hits on body, shield and wall | Impact checklist |
| 6 | Which poses make each attack recognizable during windup? | Screenshot the last windup frame of every attack | Pose reference sheet |
| 7 | How do opponents move around you before, during and after an attack? | Record one opponent, then a group, and note distance and direction in each attack phase | Enemy footwork rules |
| 8 | How quickly do opponents turn toward you and react to your attack? | Circle an opponent, then attack, and count frames until they turn or defend | Enemy turn speed and reaction delay |

**Windup** is pulling the weapon back, **release** is when the blade can do damage, and **recovery** is returning to a ready pose.

## Measuring Chivalry 2

Record at a constant 60 frames per second, so one frame lasts 1000 ÷ 60 = 16.7 ms. Step through the video and convert frame counts to time:

```latex
\text{time in ms} = \text{number of frames} \times \frac{1000}{60}
```

For example, a windup lasting 27 frames takes 27 × 16.7 = 450 ms. A single count can be wrong by about one frame, so measure each move 5 times and use the average.

1. **Pick one weapon.** Use a one-handed or two-handed sword that matches your character, and measure only that weapon.
2. **Record attacks.** Stand still in third person and do each attack 5 times: slash, overhead, stab, then the heavy version of each.
3. **Mark three frames per attack.** Mark the first frame the weapon moves back, the first frame it swings forward, and the frame the character is ready again. When the blade starts and stops doing damage is not visible, so the release end is an estimate.
4. **Record turning.** Stand still and flick the mouse about 90°. Write down the frame when the camera, head, chest, hips and first foot each start moving.
5. **Record mouse control.** Slash a still target three ways: no mouse movement, turning with the swing, turning against it. Count frames from the start of the swing to the hit.
6. **Record hits.** Hit a body, a shield and a wall. Note any pause, the blade’s movement after contact, the flinch, the camera shake and the effects.

**Record opponents as well.** Film both human players and bots, because they may move differently. Decide which one your enemies should copy. For each clip, note the distance to you, the walking direction, and what the opponent does during windup, release and recovery.

These are measurements of what is visible on screen, not the game’s internal values.

## Phases

Work through the phases in order, and move on only when the test passes. Phases 1 to 8 use one slash; more attacks wait until that slash feels right.

### 1. Reference and setup

- [ ] Record and measure Chivalry 2 as described above
- [ ] Import a humanoid character with idle, walk, sprint and slash clips
- [ ] Attach a sword to the right-hand bone

**Test:** the timing table is filled in, and the character idles with the sword in hand.

### 2. Movement

- [ ] Study `CharacterController.Move` and 2D blend trees, which mix walk clips by sideways and forward speed
- [ ] Move the character from code, with gradual acceleration and slower backward movement
- [ ] Match clip speed to movement speed

**Test:** the feet do not visibly slide in any of 8 directions.

### 3. Attack timing

- [ ] Study state machines: one state at a time, with rules for switching
- [ ] Build Idle → Windup → Release → Recovery → Idle
- [ ] Store the durations in a `ScriptableObject` per attack
- [ ] Set each phase’s playback speed to its length in the clip ÷ the length you want

**Test:** changing a duration changes the attack without editing the clip.

### 4. Hit detection

- [ ] Study `Physics.SphereCast`, which moves a sphere along a line and reports what it touches
- [ ] Place 5 points along the blade, and cast each from its previous position to its current one during release
- [ ] Run `Physics.OverlapSphere` when release starts, because a sphere cast misses colliders it already overlaps
- [ ] Record who was hit so one swing damages each enemy once

**Test:** 50 swings through a thin target at 30 frames per second give 50 hits.

### 5. Impact

- [ ] Study hit stop, a very short pause on contact
- [ ] Pause both characters and the attack timer on a hit
- [ ] Add a flinch for each hit direction, sound, particles and camera shake
- [ ] Stop the blade on walls and parries

**Test:** with sound off, you can still tell a body hit from a parry.

### 6. Turning and layers

- [ ] Study `Mathf.SmoothDampAngle`, Animator layers, Avatar Masks and the Two Bone IK constraint
- [ ] Turn the camera at once, then the chest, then the hips, and step the feet last
- [ ] Split the chest rotation across the spine bones, and keep the feet planted with IK
- [ ] Play attacks on an upper-body layer while the legs walk
- [ ] Limit turn speed during release

Inverse kinematics (IK) means you set the foot position and Unity computes the leg rotation.

**Test:** a fast 90° turn shows the same body order as your Chivalry 2 recording.

### 7. Enemy movement

Enemies use the same movement, turning, attack and hit code as the player. Only the input differs: the player’s comes from the mouse and keyboard, and the enemy’s comes from AI code.

- [ ] Separate input from the character code. Input is a move direction, an aim direction and an action such as attack or parry
- [ ] Study `NavMeshAgent`, Unity’s pathfinding component, and use it only to choose a direction while your movement code moves the body
- [ ] Turn the enemy’s aim gradually, so its chest, hips and feet follow in the same order as the player’s
- [ ] Add footwork: wait just outside weapon reach, step in during windup, back away during recovery, and sidestep between attacks
- [ ] Add a reaction delay, and vary it and the waiting distance per enemy
- [ ] For groups, keep enemies spaced apart and limit how many attack at once

**Test:** in a third-person recording, an enemy’s walk, turn and slash look the same as the player’s, and three enemies can surround you without overlapping or sliding.

### 8. Final slash animation

- [ ] Study how strikes are animated: the legs and body build rotation first, then nearly stop as the weapon speeds up
- [ ] Film yourself doing the slash and convert it to motion capture
- [ ] Clean it up in Blender against the pose sheet

**Test:** the slash passes the comparison described below.

### 9. More attacks and defense

- [ ] Add overhead, stab, heavy versions and the opposite-side swing
- [ ] Add parry, then riposte: a faster attack straight after a parry
- [ ] Add feint, which cancels an attack during windup only
- [ ] Add counter: blocking, then answering with the same attack type
- [ ] Add jab, kick, dodge and duck

**Test:** you can finish a fight against a simple AI that attacks, parries and feints.

## Starting values

These are guesses to begin tuning from, not Chivalry 2’s real numbers. Replace them with your measurements after phase 1.

| Setting | Start with | Why |
| --- | --- | --- |
| Windup | 450 ms | 27 frames at 60 fps, long enough to read |
| Release | 350 ms | 21 frames at 60 fps |
| Recovery | 600 ms | Longest phase, so missing has a cost |
| Chest smooth time | 0.06 s | About 4 frames behind the camera |
| Hip smooth time | 0.15 s | About 9 frames, so the hips follow the chest |
| Feet step angle | 60° | Feet stay planted during small aim changes |
| Turn limit during release | 180° per second | Allows 180 × 0.35 = 63° of turning per swing |
| Hit stop | 0.06 s | About 4 frames at 60 fps |
| Points along the blade | 5 | A 0.9 m blade gives 0.9 ÷ 4 gaps = 0.225 m spacing |
| Enemy reaction delay | 0.25 to 0.40 s | Shorter than the 0.45 s windup, so enemies can parry but not instantly |
| Enemy waiting distance | Weapon reach + 0.5 m | The enemy must step in to hit you, which shows its intent |
| Enemies attacking at once | 2 | Keeps group fights readable; raise it for more chaos |

Smooth time is the value given to `Mathf.SmoothDampAngle`: roughly how long the angle takes to reach its target.

## Comparing with Chivalry 2

The slash matches when its timing is within 2 frames of your measurements and other people rate it close to the original.

1. **Record the same shot.** Use the same camera distance, angle and 60 fps in both games.
2. **Compare side by side.** Line both videos up on the first windup frame and step through them. Note the first pose that differs.
3. **Change one value at a time.** Record again after each change, and keep a log of the value and what it did.
4. **Ask 3 to 5 players.** Show both clips, then let them play yours. Ask them to rate weight, responsiveness and readability from 1 to 5, and to say what feels wrong.
5. **Fix the lowest rating first.** Stop when every average is 4 or higher.

Check timing first, then body rotation, then impact, then the animation itself. A timing error can make a good animation look wrong.

## Sources

| Source | Use it for | Phase |
| --- | --- | --- |
| [Torn Banner interview, Wccftech](https://wccftech.com/chivalry-ii-interview-with-torn-banner-studios-steve-piggott-and-alex-hayter) | How mouse turning passes through the ankles, knees and hips | 6 |
| [Advanced combat recap, Torn Banner](https://chivalry2.com/2022/03/24/advanced-combat-twitch-stream-recap) | Feints, jabs, kicks, ripostes and counters | 9 |
| [SphereCast, Unity](https://docs.unity.com/en-us/engine/6000.7/script-reference/unityengine/physics/spherecast) | Blade hit detection and the overlap limitation | 4 |
| [Animation Layers, Unity](https://docs.unity.com/en-us/engine/6000.7/manual/animation-section/animation-mecanim/animation-animator-controller/animation-state-machines/animation-layers) | Attacking with the upper body while walking | 6 |
| [Two Bone IK, Unity](https://docs.unity3d.com/Packages/com.unity.animation.rigging@1.1/manual/constraints/TwoBoneIKConstraint.html) | Keeping the feet planted | 6 |
| [Coupling Animation and Navigation, Unity](https://docs.unity3d.com/Packages/com.unity.ai.navigation@1.1/manual/CouplingAnimationAndNavigation.html) | Matching an enemy’s walk clips to its pathfinding | 7 |
| [Strike animation, 80 Level](https://80.lv/articles/separation-compensation-principle-in-strikes-animation?amp=1) | How the body and weapon share the motion of a strike | 8 |
| [Avowed hit stop, PC Gamer](https://www.pcgamer.com/games/rpg/if-youve-been-worried-about-avowed-not-looking-punchy-enough-obsidians-combat-designer-has-a-hitstop-animation-superpower-that-might-reassure-you) | Why hit stop is tuned per weapon and hit type | 5 |

The Unity pages cover version 6000.7 and Animation Rigging 1.1, so switch to your installed versions.
