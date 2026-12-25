"""Cut, layer and level the CC0 source recordings into the clips under Assets/HandSpells/Audio.

    python3 build.py SOURCE_DIR OUT_DIR      (needs numpy and ffmpeg)

SOURCE_DIR holds the Freesound files, named by their id (see docs/CREDITS.md).
"""
import glob
import os
import subprocess
import sys

import numpy as np

RATE = 44100
src, out = sys.argv[1:3]


def load(sound_id, start=0.0, length=None, filters=None, channels=1):
    path = glob.glob(os.path.join(src, f"{sound_id}*"))[0]
    cmd = ["ffmpeg", "-v", "error", "-ss", str(start)] + (["-t", str(length)] if length else []) + ["-i", path]
    cmd += (["-af", filters] if filters else []) + ["-ac", str(channels), "-ar", str(RATE), "-f", "f32le", "-"]
    raw = subprocess.run(cmd, check=True, capture_output=True).stdout
    return np.frombuffer(raw, np.float32).reshape(-1, channels).copy()


def fade(x, fade_in=0.003, fade_out=0.2):
    i, o = int(fade_in * RATE), int(fade_out * RATE)
    x[:i] *= np.linspace(0, 1, i)[:, None]
    x[-o:] *= np.linspace(1, 0, o)[:, None] ** 2
    return x


def loop(x, blend):
    """Cross-fade the tail into the head (equal power), so that the clip repeats without a seam."""
    n = int(blend * RATE)
    w = np.linspace(0, np.pi / 2, n)[:, None]
    head = x[:n] * np.sin(w) + x[-n:] * np.cos(w)
    return np.concatenate([head, x[n:-n]])


def mix(*layers):
    y = np.zeros((max(len(x) for x, _ in layers), 1), np.float32)
    for x, gain in layers:
        y[:len(x)] += x / np.abs(x).max() * gain
    return y


def save(name, x, peak=0.85):
    x = x / np.abs(x).max() * peak
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(RATE), "-ac", str(x.shape[1]), "-i", "-",
                    "-c:a", "pcm_s16le", os.path.join(out, name + ".wav")], input=x.astype(np.float32).tobytes(), check=True)
    rms = 20 * np.log10(np.sqrt((x ** 2).mean()))
    print(f"{name:20s} {len(x) / RATE:6.2f} s  rms {rms:6.1f} dB  first/last sample {x[0, 0]:+.3f} {x[-1, 0]:+.3f}")


save("Fire_Charge_Loop", loop(load(387924, 1, 16, "lowpass=f=2600"), 2.0))
save("Fire_Ready", fade(load(534702, 0, 1.3), fade_out=0.9))
save("Fire_Release", fade(load(267887), fade_out=0.2))
save("Fire_Travel_Loop", loop(load(522705, 1.1, 1.3), 0.35))
save("Fire_Stream_Loop", loop(load(563138), 0.5))
save("Fire_Burning_Loop", loop(load(813328), 0.5))
save("Fire_Tail", fade(load(534702, 0.9, 4.5), fade_in=0.05, fade_out=2.5))
blast, boom = fade(load(231765, 0, 5.0), fade_out=2.5), fade(load(853281), fade_out=0.3)
for i, start in enumerate((0.0, 4.0, 7.95), 1):
    stones = fade(load(554148, start, 2.8), fade_out=0.8)
    save(f"Fire_Impact_{i}", mix((blast, 0.9), (boom, 0.75), (stones, 0.4)))
save("Target_Break", fade(load(651473), fade_out=0.15))
save("Ruins_Ambience_Loop", loop(load(475654, 0, 60, "highpass=f=70", 2), 4.0), peak=0.7)
