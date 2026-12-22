# Simulator test clips

Front-camera clips for the hand simulator (`--video <file>`). Each clip shows one person who faces the
camera and moves their hands, so the same input gives the same gesture test every run.

| File | What it shows | Length / size | Source |
|---|---|---|---|
| `gestures_woman_1080p.mp4` | Woman talking with open hands toward the camera, face close to the lens. Good for both hands, seals, and eyes / blink / mouth. | 13 s, 1920x1080, 25 fps | Pexels video 8135472, ANTONI SHKRABA production |
| `gestures_man_suit_1080p.mp4` | Man in a suit doing small hand gestures on a plain white background. Hands are small and low: use it to test weak or far tracking. | 32 s, 2560x1440, 24 fps | Pexels video 10149181, "A frame in motion" |

Both clips come from [Pexels](https://www.pexels.com/license/) under the free Pexels licence: free to
use, no attribution needed, no reselling the clips as they are.

Start them from **Tools ▸ Hand Spells ▸ Hand Simulator** in Unity, or from a terminal:

```bash
scripts/vision_hand/run.sh --video scripts/vision_hand/test_videos/gestures_woman_1080p.mp4 --loop --show-debug
```
