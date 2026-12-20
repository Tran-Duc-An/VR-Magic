# Crank Knight — offline 3D dungeon crawler (Soul Knight style, third person)

LHAN build (own folder, does not touch other people's scenes): open `Assets/LHAN/Scenes/LHAN.unity` and press **Play**.
If the scene is missing, run **Tools ▸ LHAN ▸ Build LHAN Scene** (code in `Assets/LHAN/Scripts/CrankKnight`, art in `Assets/LHAN/Art`).
Press **V** in game to toggle first-person / third-person view. The run opens on the pixel-art **LHAN** title screen: press **Enter / Space** or click the big **PLAY** button to start.
Everything Crank Knight now lives under `Assets/LHAN` (scene `Assets/LHAN/Scenes/LHAN.unity`; the old `HandSpells/Scenes/CrankKnight.unity` was moved here).

## How you play

| Input | Action |
|---|---|
| Bike crank (CrankLink app) | Cadence moves the knight forward; backward pedalling moves back. About 70 rpm = 4.8 m/s. |
| `A` / `D` or arrow keys | Turn left / right. |
| `W` / `S` | Keyboard fallback (test without the board). |
| Right hand (Mac camera) | Hold a seal ~0.25 s, then swing / hold / circle to cast a spell at enemies. Aim assist locks the enemy in front of the camera. |
| Look left / right (eyes + head, Mac camera) | **Look = turn**: look left or right and the knight turns that way (up to full turn speed), so pedalling carries you in the new direction. The camera swings toward your look, and spells aim where you look. A/D still work. |
| Look up / down (eyes + head, Mac camera) | Tilts the camera up or down. |
| Blink (Mac camera) | Close both eyes quickly: **Blink Dash** — a short forward burst, cannot be hurt for 0.55 s. Cooldown 2.5 s. |
| Mouth open (Mac camera) | Hold your mouth open ~0.25 s: **Shout** — pushes and stuns enemies within 6.5 m. Cooldown 3.5 s. |
| `1`–`6` or the element chips in the left HUD card | Element for the right hand (Fire, Water, Earth, Wind, Lightning, Light). |
| `Enter` / `Space` / **PLAY** | Start the run from the title screen. |
| `R` or **PLAY AGAIN** | Restart after victory or defeat. |

## The run

One run is 3 floors (set `Total Floors` on `[LHAN]`). Each floor is a new random chain of
rooms: the Entrance, then fight rooms, then one boss room at the far end. The HUD shows the floor
as `F1/3` and the name of the room you are in.

- A room locks its doors when you enter and opens them when all its enemies die.
- Enemies drop coins; clearing a room heals you a little.
- Deeper floors have more rooms and more enemies, with more health and damage.
- Beat the boss of floors 1 and 2 to go down a floor. You keep coins and kills, and get a +50% heal.
- Beat the boss of the last floor: **VICTORY** screen (time, kills, coins, spells).
- Lose all your health: **YOU FELL** defeat screen.
- `R` starts a new run with a new random dungeon.

## Bike crank readings (CrankLink)

1. Open **CrankLink** (from `bike-crank-imu`) and connect the board over Bluetooth/USB, or pick
   **Device ▸ Demo Signal**.
2. Keep **Settings ▸ Sharing** on (default). CrankLink serves `http://localhost:8765/latest`.
3. Press Play. `CrankFeedClient` polls `/latest` about 12 times a second, smooths the cadence and
   feeds the knight. The top-right HUD shows `CrankLink: LIVE` with rpm, revs and phase, or
   `offline` when it cannot reach CrankLink.

The game only reads the HTTP feed; it never talks to the board. Custom port? Change `Latest Url`
on the `CrankFeedClient` component on `[LHAN]`.

## Hand simulator (a video instead of the camera)

Test hand and face input with a recorded front-camera clip. The bridge plays the file and runs the same
Vision requests on each frame. The two windows (`HAND TRACKING`, `LOOK CAM`) show the clip with the
tracking drawn on top.

1. Menu **Tools ▸ Hand Spells ▸ Hand Simulator ▸ Play Test Video (gestures)**.
2. Press **Play** in `LHAN.unity`. `HandBridgeLauncher` finds the running bridge and uses it.
3. The clip loops. **Tools ▸ Hand Spells ▸ Hand Simulator ▸ Stop Simulator** stops it.

`Play Other Test Video…` picks another clip from `scripts/vision_hand/test_videos/`;
`Play Custom Video File…` takes any `.mp4` / `.mov` the Mac can decode. The source of each test clip is
in `scripts/vision_hand/test_videos/README.md` (Pexels free licence).

From a terminal:

```bash
scripts/vision_hand/run.sh --video test.mp4 --loop --show-debug [--fps 15] [--no-face]
```

The clip plays at its own rate, at most 30 fps. Without `--video` the bridge uses the live camera.

## Hand pose on the Mac camera (Apple Vision)

`scripts/vision_hand/VisionHands.swift` is a small native Mac tool. It captures the camera with
AVFoundation, runs Apple's `VNDetectHumanHandPoseRequest` (WWDC 2020 session 10653) and sends the
21 hand joints to Unity as the same `HSB1` UDP packet on port 5065 that the MediaPipe Python bridge
uses. `UdpHandLandmarkProvider` → `WebcamHandSource` → `GestureEngine` → `SpellCaster` stay the same.

- `scripts/vision_hand/run.sh` compiles the tool once with `swiftc` (no downloads, no Python) and
  runs it. `HandBridgeLauncher` on the `Hand Sources` object starts it on Play and stops it on Stop.
- First run: macOS asks for camera access. Allow **Unity Editor** (or the built LHAN app).
  If you do not see the prompt: System Settings ▸ Privacy & Security ▸ Camera.
- Vision gives 2D joints. Depth is estimated from the apparent palm size (9 cm palm); curls are
  read from the joint angles in the image. If the pose is too sensitive/too loose, tune
  `DepthScale` / `fingerFullCurlDegrees` on `WebcamHandSource` or the curl ranges on the pose assets.
- Options: `scripts/vision_hand/run.sh --fov 65 --port 5065 --mirrored --flip-handedness`
  (pass them in the `Arguments` box of `HandBridgeLauncher`).
- Only the right hand is used (`HandTrackingHub.rightHandOnly`).

The old MediaPipe Python bridge (`scripts/hand_bridge/run.sh`) still works: put
`scripts/hand_bridge/run.sh` and `--source 0` in `HandBridgeLauncher` instead.

## Face, head and eyes on the Mac camera (Apple Vision)

The same Vision tool also runs `VNDetectFaceLandmarksRequest` on each camera frame and sends a
second `HSF1` UDP packet on port 5066. `UdpFaceTracker` reads it; `CrankFaceController` turns the
numbers into controls (only while a face is tracked and the game is Playing):

**Look control (eye-tracking game style).** Eyes and head make one look value per axis:
`look X = clamp(head yaw / 26° × 0.7 + gaze X × 0.7, -1..1)`, then a small centre deadzone (0.12)
and smoothing (0.10 s).

- **Look left / right = turn + aim.** `look X` is added as turn input (full look = full turn speed,
same as holding A/D). Pedalling always moves the knight forward, so the movement direction
follows where you look. The camera also swings up to 14° toward your look at once (camera lead),
and spells aim along the camera, so you cast where you look.
- **Look up / down = camera tilt.** `look Y = clamp(head pitch / 16° × 0.8 + gaze Y × 0.5, -1..1)`;
full look tilts the camera 14°.

| Number from Vision | How it is measured | In the game |
|---|---|---|
| Head yaw / pitch / roll | `VNFaceObservation.yaw`, `.pitch`, `.roll` (radians → degrees, changed to your point of view) | Yaw and pitch feed the look values (see above). Roll is sent but not used yet. |
| Eye open | Eye contour height ÷ width (`leftEye`, `rightEye` landmarks) | Both eyes under 0.22 for 0.05–0.8 s, then open = **Blink Dash**. |
| Gaze | Pupil position (`leftPupil`, `rightPupil`) inside the eye contour, -1..1 per axis | Gaze X and gaze Y feed the look values (see above). This is approximate: a webcam has no real gaze sensor and Vision has no gaze API. |
| Mouth open | Inner lips height ÷ width | Mouth above 0.55 held 0.25 s = **Shout**. |

The HUD (top-right, INPUTS box) shows `LOOK TRACKED` with `LOOK L/R`, `UP/DN`, yaw and pitch, or
`NO FACE IN VIEW`. All tuning values (`Head Yaw Full`, `Gaze Weight`, `Look Deadzone`, `Max Turn Assist`,
`Camera Lead Degrees`, `Camera Pitch Degrees`, thresholds) and the `Flip Look X`, `Flip Look Y` switches are
on the `Crank Face Controller` component on `[LHAN]` — tick a Flip switch if look left/right or
up/down acts backwards for your camera. For the built app, start `scripts/vision_hand/run.sh` yourself
(see above).

### Apple developer resources

- Hand pose (used here): [Detect body and hand pose with Vision — WWDC20 session 10653](https://developer.apple.com/videos/play/wwdc2020/10653/) · [`VNDetectHumanHandPoseRequest`](https://developer.apple.com/documentation/vision/vndetecthumanhandposerequest)
- Face landmarks (eyes, pupils, lips): [`VNDetectFaceLandmarksRequest`](https://developer.apple.com/documentation/vision/vndetectfacelandmarksrequest) · [`VNFaceLandmarks2D`](https://developer.apple.com/documentation/vision/vnfacelandmarks2d)
- Head pose (yaw, pitch, roll): [Detect people, faces, and poses using Vision — WWDC21 session 10040](https://developer.apple.com/videos/play/wwdc2021/10040) (face pose section, continuous pitch/yaw/roll) · [`VNFaceObservation`](https://developer.apple.com/documentation/vision/vnfaceobservation)
- Face tracking sample code: [Tracking the user's face in real time](https://developer.apple.com/documentation/vision/tracking-the-user-s-face-in-real-time) · [Analyzing a selfie and visualizing its content](https://developer.apple.com/documentation/vision/analyzing-a-selfie-and-visualizing-its-content)
- New Swift Vision API (macOS 15+): [`DetectFaceLandmarksRequest`](https://developer.apple.com/documentation/vision/detectfacelandmarksrequest) · [Discover Swift enhancements in the Vision framework — WWDC24 session 10163](https://developer.apple.com/videos/play/wwdc2024/10163)
- 3D body and head position: [`VNDetectHumanBodyPose3DRequest`](https://developer.apple.com/documentation/vision/vndetecthumanbodypose3drequest) ([WWDC23 session 111241](https://developer.apple.com/videos/play/wwdc2023/111241))
- True eye / gaze tracking on Apple platforms: **ARKit face tracking** with `ARFaceAnchor.lookAtPoint` and `blendShapes` (eyeBlinkLeft/Right, jawOpen). ARKit face tracking runs on iPhone/iPad (TrueDepth camera) and Apple Vision Pro — **not on Mac**. On a Mac, a face landmarks request (what this project uses) is the closest Apple API. On Vision Pro, ARKit gives true eye gaze; on iPhone, ARKit gives face blendshapes + lookAtPoint.

## UI (Sprout Lands pixel style)

The LHAN HUD, title/victory/defeat screens and debug bar use the free **Sprout Lands – UI Pack** by Cup
Nooble (non-commercial license, keep `Assets/LHAN/Resources/SproutUI/read_me.txt`). Assets are copied to
`Assets/LHAN/Resources/SproutUI/` and set to pixel-art import settings by **Tools ▸ LHAN ▸ Apply Sprout
UI Import Settings** (`Assets/LHAN/Editor/SproutUIImport.cs`: PNGs Point/Uncompressed/no mipmaps, font
Dynamic 18 px). `SproutUI` draws 9-slice cream dialog panels, wood strips, tinted chips, buttons and the
big PLAY button with one integer pixel scale from the view height (`round(height / 720)`, 1–4×).
Colours mean one thing: mint = tracked/ready, butter = coins/primary, coral = HP/danger, sky = spells/info,
peach = warning.

Layout: top-left **LHAN** card (floor tag, HP bar, COINS/KILLS/SPELLS chips, speed + BACKPEDAL, room + enemies
left, clickable element chips, hint); top-right **INPUTS** card (CrankLink badge/device/rpm/cadence/revs,
right-hand seal, look/eyes); bottom wood strip with the key hints. On narrow windows the right card stacks
under the left one, and the debug bar sits above the strip. Transient spell-name flash and event banner
sit in the centre; title and end screens are dimmed overlays with a centred big dialog panel.

## Debug windows + simulator (separate macOS windows)

A small pixel-art wood menu bar sits at the top centre of the game (or just above the controls strip on a
narrow window) with **HAND / HEAD / EYES / SIM** buttons. It is hidden on the title screen. HAND, HEAD and
EYES each open their own **separate macOS window** on the desktop, made by the Vision bridge (AppKit) —
not panels inside the game window. The windows float over other apps and close when Play stops.

- **HAND** — "LHAN — HAND POSE": mirrored camera image with the right-hand skeleton (21 joints in finger
  colours and bones). Lines below: hand count, right-hand probability, frame count, or `NO HAND IN VIEW`.
- **HEAD** — "LHAN — HEAD": mirrored camera image with the face box, head-centre cross and roll-tilted red
  axis; numbers below: `YAW`, `PITCH`, `ROLL`, `GAZE`, `MOUTH`.
- **EYES** — "LHAN — EYES": mirrored camera image with the face box, both eye contours, pupil dots and the
  gaze marker (pink cross); numbers below: left/right eye openness, average, gaze, mouth.

**SIM** opens a panel listing the recordings in `scripts/vision_hand/test_videos/` (`gestures_man_suit`,
`gestures_woman`) and **PLAY CUSTOM VIDEO…** (file picker in the Editor; any `.mp4/.mov/.m4v`). It replaces
the running bridge with `scripts/vision_hand/run.sh --video <clip> --loop --show-debug` (opens all three
debug windows for the clip) and status shows `CLIP <name>`; **LIVE CAMERA** kills it and restarts the live
camera bridge. Stopping Play kills the bridge the simulator started.

How it works: the bridge draws the three windows (top right of the main screen, wrapping to a second row)
and listens on UDP 5068 for `VCW1` packets from `CrankKnightDebugViews`: byte 4 = window (0 hand pose,
1 head, 2 eyes), byte 5 = 1 show / 0 hide. No camera image is converted while all three windows are
closed. Start the bridge with `--show-debug` to open all three windows without the game. The face packet
(`HSF1`) has 28 floats per face.

## Build a stand-alone Mac app

Menu **Tools ▸ LHAN ▸ Build LHAN (macOS app)** builds `Builds/LHAN/LHAN.app`
(scene `LHAN`; offline, no network needed except the local CrankLink feed).

Note: in the built app the Vision tracker is started from `scripts/vision_hand/run.sh` relative to
the project folder (editor only). For a stand-alone build, start
`scripts/vision_hand/run.sh` yourself before you play; `HandBridgeLauncher` reuses a bridge that is
already sending packets.

## Code map

| Path | What |
|---|---|
| `Assets/LHAN/Scripts/CrankKnight/CrankFeedClient.cs` | Reads the CrankLink HTTP feed (rpm, revs, phase) on a background thread, smooths cadence. |
| `.../CrankKnightPlayer.cs` | Knight: crank cadence → speed, A/D turning, health, knight visual (shield on the left side); third-person follow camera and first-person eye camera (V toggles, `FirstPerson` property) — in first person you see your own right arm / hand matching your gesture. |
| `.../CrankKnightHandRig.cs` | Right arm and hand of the knight repeat the tracked hand in third person: the arm points where the fingers point (raise / left-right up to 80° / 105°, elbow bends), the wrist keeps the tracked palm orientation (up to 150° from rest), every finger bends to the tracked curl. No tracked hand: arm rests at the side with a soft fist. The floating `HandVisualizer` overlay is disabled in this scene; `ChargeVisualizer.RightHandAnchor` is bound to the knight's hand so charge FX comes from its palm. |
| `.../CrankKnightGame.cs` | Builds the dungeon from primitives at startup; title → playing → victory/defeat state, `StartRun()` / `RestartRun()`, doors, room lock/clear flow, enemy spawns, coins, win/lose. |
| `.../CrankEnemy.cs` | Enemies (Melee, Caster, Boss) implementing `IDamageable` + `IAimTarget`; statuses, damage flash, health bar. |
| `.../CrankEnemyProjectile.cs` | Slow orbs fired by casters and the boss. |
| `.../CrankKnightHUD.cs` | Sprout Lands pixel HUD: title screen, player card (HP, chips, speed, room, clickable element chips), inputs card (crank/hand/face), wood controls strip, spell flash, event banner, victory/defeat screens. Drawn in IMGUI via `SproutUI`. |
| `Assets/LHAN/Scripts/UI/SproutUI.cs` | Sprout UI helper: palette, integer pixel scale, 9-slice panels/chips/buttons, big play button, bars, textured labels with pixel font. |
| `Assets/LHAN/Scripts/UI/LHANSimulator.cs` | In-game simulator control: lists clips, swaps the Vision bridge for a looping video (`--video --loop --show-debug`) or restarts the live camera; stops only the bridge it launched. |
| `Assets/LHAN/Editor/SproutUIImport.cs` | Menu **Tools ▸ LHAN ▸ Apply Sprout UI Import Settings**: point-filtered uncompressed PNGs, dynamic 18 px font. |
| `Assets/LHAN/Resources/SproutUI/` | Copied Sprout Lands pack assets (dialog boxes, buttons, play button, icons, pixel font, `read_me.txt`). |
| `.../UdpFaceTracker.cs` | Reads the `HSF1` face packet on UDP 5066: head yaw/pitch/roll, eye open, gaze, mouth open, face box and eye/pupil boxes. |
| `.../CrankKnightDebugViews.cs` | Sprout debug bar (`HAND`, `HEAD`, `EYES`, `SIM`): sends `VCW1` on UDP 5068 to open/close the three separate macOS debug windows, draws the simulator clip panel, closes windows and the simulator bridge when the game stops. |
| `.../CrankFaceController.cs` | Face numbers → steering assist, camera pitch, Blink Dash, Shout. |
| `Assets/LHAN/Editor/LHANSetup.cs` | Menu items that create the LHAN materials and the `LHAN` scene, and the Mac build. |
| `scripts/vision_hand/VisionHands.swift` | Native Apple Vision bridge: hand pose → UDP 5065, face / head / eyes → UDP 5066, three separate macOS debug windows (`HAND POSE`, `HEAD`, `EYES`) toggled by `VCW1` (0/1/2) on UDP 5068; video simulator (`--video --loop`). |
