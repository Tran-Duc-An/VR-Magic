#!/usr/bin/env python3
"""
HandSpells hand bridge: camera -> MediaPipe Tasks HandLandmarker (native) -> UDP -> Unity.

Runs the tracker outside Unity so it gets a full CPU core pool, MediaPipe's own tracking and
no GPU readback stalls. Unity side: UdpHandLandmarkProvider (IHandLandmarkProvider), which feeds
WebcamHandSource exactly like the in-Unity model did.

Packet (little endian), one per processed frame:
  header : 4s magic "HSB1", uint32 seq, float64 capture_time, uint16 width, uint16 height,
           float32 horizontal_fov, uint8 hand_count
  hand   : float32 presence, float32 right_probability (the USER's right hand),
           21 x (float32 u, float32 v)        image, normalized 0..1, y down
           21 x (float32 x, float32 y, float32 z)  world meters, x right, y down, z away, origin hand center

Usage:
  scripts/hand_bridge/run.sh                                  # phone stream from the default URL
  scripts/hand_bridge/run.sh --source 0 --show                # PC webcam, preview window
  scripts/hand_bridge/run.sh --mirrored --show                # only if the camera app sends a selfie (mirrored) view
  scripts/hand_bridge/run.sh --source http://192.168.1.23:8080/video --show
"""
import argparse
import os
import struct
import socket
import threading
import time

import cv2
import numpy as np
from mediapipe import Image, ImageFormat
from mediapipe.tasks.python import BaseOptions, vision

MAGIC = b"HSB1"
HEADER = struct.Struct("<4sIdHHfB")
HAND = struct.Struct("<ff" + "f" * (21 * 2) + "f" * (21 * 3))
HERE = os.path.dirname(os.path.abspath(__file__))
CONNECTIONS = [(c.start, c.end) for c in vision.HandLandmarksConnections.HAND_CONNECTIONS]


class LatestFrameReader:
    """Reads the camera on its own thread and keeps only the newest frame: the tracker never works on
    a stale, queued frame (queued frames are what make fast motion lag and drop out)."""

    def __init__(self, source, width, height, fps):
        self.source = source
        self.width, self.height, self.fps = width, height, fps
        self.lock = threading.Lock()
        self.frame = None
        self.time = 0.0
        self.seq = 0
        self.frames = 0
        self.running = True
        self.status = "starting"
        self.thread = threading.Thread(target=self._run, daemon=True)
        self.thread.start()

    def _open(self):
        src = int(self.source) if str(self.source).isdigit() else self.source
        cap = cv2.VideoCapture(src, cv2.CAP_V4L2) if isinstance(src, int) else cv2.VideoCapture(src)
        cap.set(cv2.CAP_PROP_BUFFERSIZE, 1)
        if isinstance(src, int) or str(src).startswith("/dev/"):
            cap.set(cv2.CAP_PROP_FOURCC, cv2.VideoWriter_fourcc(*"MJPG"))
            if self.width: cap.set(cv2.CAP_PROP_FRAME_WIDTH, self.width)
            if self.height: cap.set(cv2.CAP_PROP_FRAME_HEIGHT, self.height)
            if self.fps: cap.set(cv2.CAP_PROP_FPS, self.fps)
        return cap

    def _run(self):
        while self.running:
            cap = self._open()
            if not cap.isOpened():
                self.status = f"cannot open {self.source}, retrying"
                time.sleep(1.0)
                continue
            self.status = "streaming"
            while self.running:
                ok, frame = cap.read()
                if not ok:
                    self.status = "stream ended, reconnecting"
                    break
                with self.lock:
                    self.frame = frame
                    self.time = time.monotonic()
                    self.seq += 1
                    self.frames += 1
            cap.release()
            time.sleep(0.5)

    def latest(self, after_seq):
        with self.lock:
            if self.frame is None or self.seq == after_seq:
                return None, after_seq, 0.0
            return self.frame, self.seq, self.time

    def stop(self):
        self.running = False


def make_landmarker(args):
    model = args.model or os.path.join(HERE, "models", "hand_landmarker.task")
    delegate = BaseOptions.Delegate.GPU if args.gpu else BaseOptions.Delegate.CPU
    try:
        base = BaseOptions(model_asset_path=model, delegate=delegate,
                           cpu_num_threads=args.threads if not args.gpu else None)
        options = vision.HandLandmarkerOptions(
            base_options=base,
            running_mode=vision.RunningMode.VIDEO,
            num_hands=args.hands,
            min_hand_detection_confidence=args.detection,
            min_hand_presence_confidence=args.presence,
            min_tracking_confidence=args.tracking,
        )
        return vision.HandLandmarker.create_from_options(options), "GPU" if args.gpu else "CPU"
    except Exception as e:  # GPU delegate is not available in every build
        if not args.gpu:
            raise
        print(f"[bridge] GPU delegate failed ({e}); falling back to CPU")
        args.gpu = False
        return make_landmarker(args)


def right_probability(handedness, flip):
    """MediaPipe Tasks (measured with mediapipe 1.4 on an unmirrored image) labels the user's real hand,
    so no flip by default. --flip-handedness inverts it if a camera/version ever labels the other way."""
    if not handedness:
        return 0.5
    top = handedness[0]
    p_right_label = top.score if top.category_name == "Right" else 1.0 - top.score
    return 1.0 - p_right_label if flip else p_right_label


def pack(seq, t, w, h, fov, result, flip):
    hands = result.hand_landmarks or []
    worlds = result.hand_world_landmarks or []
    sides = result.handedness or []
    count = min(len(hands), len(worlds))
    out = bytearray(HEADER.pack(MAGIC, seq & 0xFFFFFFFF, t, w, h, fov, count))
    for i in range(count):
        image = hands[i]
        world = worlds[i]
        # HandLandmarker only returns hands that passed min_hand_presence_confidence and does not
        # expose that score; per-landmark presence/visibility are not filled for hands (they read
        # as ~0.3 noise). Sending them made Unity scale every pose score by ~0.36, so a returned
        # hand is sent at full confidence.
        presence = 1.0
        values = [presence, right_probability(sides[i] if i < len(sides) else None, flip)]
        for p in image:
            values += [p.x, p.y]
        for p in world:
            values += [p.x, p.y, p.z]
        out += HAND.pack(*values)
    return bytes(out)


def draw(frame, result, fps, ms, mirror):
    """Preview only. mirror=True shows a selfie view (your right hand on the right), the way people
    expect to see themselves; tracking itself always runs on the camera's own image."""
    if mirror:
        frame = cv2.flip(frame, 1)
    h, w = frame.shape[:2]
    for i, hand in enumerate(result.hand_landmarks or []):
        pts = [(int(((1.0 - p.x) if mirror else p.x) * w), int(p.y * h)) for p in hand]
        color = (80, 220, 80) if i == 0 else (80, 160, 255)
        for a, b in CONNECTIONS:
            cv2.line(frame, pts[a], pts[b], color, 2)
        for p in pts:
            cv2.circle(frame, p, 3, (255, 255, 255), -1)
        if result.handedness and i < len(result.handedness):
            top = result.handedness[i][0]
            cv2.putText(frame, f"{top.category_name} {top.score:.2f}", (pts[0][0] + 8, pts[0][1]),
                        cv2.FONT_HERSHEY_SIMPLEX, 0.5, color, 1)
    cv2.putText(frame, f"{fps:.0f} fps  {ms:.1f} ms", (8, 20), cv2.FONT_HERSHEY_SIMPLEX, 0.6, (0, 255, 255), 2)
    return frame


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--source", default="http://192.168.1.23:8080/video",
                    help="camera index (0), device (/dev/video0) or stream URL (MJPEG/RTSP)")
    ap.add_argument("--width", type=int, default=640)
    ap.add_argument("--height", type=int, default=480)
    ap.add_argument("--cam-fps", type=int, default=60, help="requested fps for local cameras")
    ap.add_argument("--fov", type=float, default=65.0, help="horizontal FOV of the camera (degrees)")
    ap.add_argument("--max-width", type=int, default=640,
                    help="downscale wider frames to this width before tracking (keeps aspect)")
    ap.add_argument("--host", default="127.0.0.1")
    ap.add_argument("--port", type=int, default=5065)
    ap.add_argument("--hands", type=int, default=2)
    ap.add_argument("--detection", type=float, default=0.5, help="min hand detection confidence")
    ap.add_argument("--presence", type=float, default=0.4, help="min hand presence confidence")
    ap.add_argument("--tracking", type=float, default=0.4, help="min tracking confidence (lower = re-detect less)")
    ap.add_argument("--threads", type=int, default=4)
    ap.add_argument("--gpu", action="store_true", help="try the GPU delegate (falls back to CPU)")
    ap.add_argument("--mirrored", action="store_true",
                    help="camera delivers a mirrored (selfie) image, e.g. a phone front camera: flip it back "
                         "so left/right motion and handedness are correct")
    ap.add_argument("--flip-handedness", action="store_true",
                    help="invert MediaPipe's left/right label (use only if hands come out swapped after --mirrored)")
    ap.add_argument("--model", default=None)
    ap.add_argument("--show", action="store_true", help="preview window with landmarks")
    ap.add_argument("--preview-raw", action="store_true",
                    help="preview the camera image as-is instead of as a mirror (selfie) view")
    args = ap.parse_args()

    landmarker, device = make_landmarker(args)
    reader = LatestFrameReader(args.source, args.width, args.height, args.cam_fps)
    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    target = (args.host, args.port)
    flip = args.flip_handedness
    print(f"[bridge] {args.source}{' (unmirrored)' if args.mirrored else ''} -> MediaPipe HandLandmarker ({device}) -> udp://{args.host}:{args.port}")

    seq, sent = 0, 0
    last_ts = 0
    stats_t = time.monotonic()
    stats = {"processed": 0, "ms": 0.0, "h0": 0, "h1": 0, "h2": 0, "cam0": reader.frames}
    fps, ms_avg = 0.0, 0.0
    try:
        while True:
            frame, seq, cap_t = reader.latest(seq)
            if frame is None:
                time.sleep(0.001)
                if time.monotonic() - stats_t > 3.0 and stats["processed"] == 0:
                    print(f"[bridge] waiting for camera: {reader.status}")
                    stats_t = time.monotonic()
                continue

            h, w = frame.shape[:2]
            if args.max_width and w > args.max_width:
                s = args.max_width / w
                frame = cv2.resize(frame, (args.max_width, int(round(h * s))), interpolation=cv2.INTER_AREA)
                h, w = frame.shape[:2]
            if args.mirrored:
                frame = cv2.flip(frame, 1)

            t0 = time.perf_counter()
            rgb = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
            ts = max(int(cap_t * 1000), last_ts + 1)  # VIDEO mode needs strictly increasing timestamps
            last_ts = ts
            result = landmarker.detect_for_video(Image(image_format=ImageFormat.SRGB, data=rgb), ts)
            ms = (time.perf_counter() - t0) * 1000.0

            sock.sendto(pack(sent, cap_t, w, h, args.fov, result, flip), target)
            sent += 1

            n = len(result.hand_landmarks or [])
            stats["processed"] += 1
            stats["ms"] += ms
            stats["h%d" % min(n, 2)] += 1

            now = time.monotonic()
            span = now - stats_t
            if span >= 3.0:
                p = stats["processed"]
                fps = p / span
                ms_avg = stats["ms"] / max(p, 1)
                cam_fps = (reader.frames - stats["cam0"]) / span
                seen = ", ".join(
                    f"{hd[0].category_name} {hd[0].score:.2f} at u={lm[0].x:.2f} -> sent right_p="
                    f"{right_probability(hd, flip):.2f}"
                    for hd, lm in zip(result.handedness or [], result.hand_landmarks or []))
                print(f"[bridge] camera {cam_fps:.0f} fps, tracked {fps:.0f} fps, {ms_avg:.1f} ms/frame, "
                      f"hands 0/1/2: {stats['h0']}/{stats['h1']}/{stats['h2']}  ({w}x{h}, {reader.status})"
                      + (f" | now: {seen}" if seen else ""))
                stats = {"processed": 0, "ms": 0.0, "h0": 0, "h1": 0, "h2": 0, "cam0": reader.frames}
                stats_t = now

            if args.show:
                cv2.imshow("HandSpells bridge (q to quit)", draw(frame.copy(), result, fps, ms_avg, not args.preview_raw))
                if cv2.waitKey(1) & 0xFF == ord("q"):
                    break
    except KeyboardInterrupt:
        pass
    finally:
        reader.stop()
        landmarker.close()
        cv2.destroyAllWindows()


if __name__ == "__main__":
    main()
