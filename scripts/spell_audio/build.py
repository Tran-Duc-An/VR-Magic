"""Cut, layer and level the CC0 source recordings into the clips under Assets/HandSpells/Audio.

    python3 build.py fire|lightning|water|ice|earth|wind|light SOURCE_DIR OUT_DIR      (needs numpy and ffmpeg)

SOURCE_DIR holds the Freesound files, named by their id (see docs/CREDITS.md).
"""
import glob
import os
import subprocess
import sys

import numpy as np

RATE = 44100
spell, src, out = sys.argv[1:4]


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


def from_onset(x, seconds, level=0.15):
    """Cut everything before the first sample that reaches level x peak, so that the hit is heard at once."""
    start = int(np.argmax(np.abs(x).max(1) > level * np.abs(x).max()))
    return x[max(0, start - int(0.004 * RATE)):][:int(seconds * RATE)].copy()


def hits(x, count, seconds):
    """The loudest separate hits in a long take, each cut to start right at its attack."""
    w = int(0.02 * RATE)
    level = np.sqrt((x[:len(x) // w * w] ** 2).mean(1).reshape(-1, w).mean(1))
    found = []
    for i in np.argsort(-level):
        if len(found) == count:
            break
        if all(abs(i - j) * w > seconds * RATE for j in found) and (i * w + 0.4 * seconds * RATE) < len(x):
            found.append(i)
    cuts = []
    for i in found:
        a = i
        while a > 0 and i - a < 15 and level[a - 1] > 0.12 * level[i]:
            a -= 1
        cuts.append(x[max(0, a * w - w // 2):][:int(seconds * RATE)].copy())
    return cuts


def tame(x, drive=4.0):
    """Round off lone spikes, which would otherwise set the level of the whole clip."""
    return np.tanh(x / np.abs(x).max() * drive)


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


def fire():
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


def lightning():
    even = "acompressor=threshold=0.03:ratio=6:attack=1:release=120:makeup=4"  # evens out sparse discharges
    save("Lightning_Charge_Loop", loop(load(649260, 28, 14, "highpass=f=60"), 1.5))
    save("Lightning_Ready", fade(load(189630), fade_out=0.03))
    save("Lightning_Release", fade(load(512471), fade_out=0.05))
    save("Lightning_Travel_Loop", loop(load(531421), 0.4), peak=0.6)
    save("Lightning_Stream_Loop", loop(tame(mix((load(449013, 19, 12, "highpass=f=50," + even), 0.9), (load(871766), 0.3))[:int(10.2 * RATE)]), 0.5))
    save("Lightning_Ground_Loop", loop(load(871766, 0, 9), 0.5))
    save("Lightning_Tail", fade(load(871766, 1, 1.6), fade_out=1.3))
    strike, crack = from_onset(load(840628), 5.0), from_onset(load(574412), 5.0, 0.6)
    zap = load(512471)
    save("Lightning_Impact_1", mix((fade(strike.copy(), fade_out=3.5), 0.9), (zap, 0.3)))
    save("Lightning_Impact_2", mix((fade(crack.copy(), fade_out=4.0), 0.9), (zap, 0.3)))
    save("Lightning_Impact_3", mix((fade(strike.copy(), fade_out=3.5), 0.7), (fade(crack.copy(), fade_out=4.0), 0.5)))


def water():
    save("Water_Charge_Loop", loop(load(195509, 1, 14), 1.5))
    slaps = hits(load(637974), 3, 1.4)
    save("Water_Ready", fade(slaps[2], fade_out=0.8))
    save("Water_Release", fade(from_onset(load(469608), 1.0), fade_out=0.7))
    save("Water_Travel_Loop", loop(tame(load(368299), 3.0), 0.4), peak=0.7)
    save("Water_Stream_Loop", loop(load(432798, 4, 13), 1.0))
    save("Water_Ground_Loop", loop(tame(load(403049)), 0.6), peak=0.7)
    for i, (big, slap) in enumerate(((316744, slaps[0]), (676380, slaps[1]), (469608, slaps[0])), 1):
        save(f"Water_Impact_{i}", mix((fade(from_onset(load(big), 1.9), fade_out=0.7), 0.9), (fade(slap.copy(), fade_out=0.6), 0.4),
                                      (fade(load(853281, 0, 1.2, "lowpass=f=160"), fade_out=0.8), 0.5)))
        save(f"Water_Splash_{i}", fade(hits(load(637974), 6, 1.2)[i + 1], fade_out=0.6), peak=0.7)


def ice():
    save("Ice_Charge_Loop", loop(tame(load(844261), 2.0), 0.6), peak=0.7)
    save("Ice_Ready", fade(from_onset(load(719973), 0.7), fade_out=0.4))
    cracks, icicles = hits(load(677230), 3, 1.5), hits(load(677716), 3, 1.8)
    save("Ice_Release", fade(hits(load(263928), 1, 0.9)[0], fade_out=0.5))
    save("Ice_Stream_Loop", loop(tame(mix((load(844261), 0.9), (load(452645, 0, 4.9), 0.35)), 2.0), 0.6))
    save("Ice_Ground_Loop", loop(tame(load(452645)), 0.6), peak=0.6)
    for i in range(3):
        save(f"Ice_Impact_{i + 1}", mix((fade(cracks[i].copy(), fade_out=0.8), 0.9), (fade(icicles[i].copy(), fade_out=1.0), 0.6),
                                        (fade(load(853281, 0, 1.0, "lowpass=f=200"), fade_out=0.7), 0.45)))
        save(f"Ice_Crack_{i + 1}", fade(icicles[i].copy(), fade_out=1.0), peak=0.7)


def earth():
    save("Earth_Charge_Loop", loop(load(483287, 1, 16), 1.5))
    save("Earth_Ready", fade(load(807186), fade_out=0.3))
    save("Earth_Release", fade(from_onset(load(558216), 1.4), fade_out=0.5))
    save("Earth_Travel_Loop", loop(load(222521, 1, 8), 1.0), peak=0.6)
    save("Earth_Stream_Loop", loop(tame(load(222521, 1, 8), 2.0), 1.0))
    save("Earth_Ground_Loop", loop(load(483287, 3, 12), 1.0), peak=0.6)
    thumps, slides = hits(load(669719), 3, 0.9), hits(load(190505), 3, 2.6)
    stones = fade(load(567251), fade_out=1.0)
    for i in range(3):
        save(f"Earth_Impact_{i + 1}", mix((fade(load(853281), fade_out=0.6), 0.8), (fade(thumps[i], fade_out=0.4), 0.8),
                                          (fade(slides[i].copy(), fade_out=1.6), 0.6), (stones, 0.35)))
        save(f"Earth_Rumble_{i + 1}", fade(slides[i].copy(), fade_out=1.6), peak=0.7)


def wind():
    save("Wind_Charge_Loop", loop(load(591664, 1, 20), 2.0))
    whooshes, swings = hits(load(730959), 3, 2.2), hits(load(434871), 3, 0.7)
    save("Wind_Ready", fade(swings[2], fade_out=0.4))
    for i in range(3):
        save(f"Wind_Release_{i + 1}", fade(whooshes[i].copy(), fade_out=1.4))
        save(f"Wind_Impact_{i + 1}", mix((fade(whooshes[i].copy(), fade_out=1.4), 0.9), (fade(swings[i].copy(), fade_out=0.4), 0.4),
                                         (fade(load(853281, 0, 1.6, "lowpass=f=180"), fade_out=1.1), 0.6)))
    save("Wind_Travel_Loop", loop(load(864395, 3, 10), 1.5), peak=0.7)
    save("Wind_Stream_Loop", loop(load(675708, 4, 14), 1.5))
    save("Wind_Ground_Loop", loop(load(864395, 14, 14), 2.0), peak=0.6)


def light():
    bowl, bell = load(535950), from_onset(load(518706), 6.0)
    save("Light_Charge_Loop", loop(load(814340, 15.5, 7.5, "lowpass=f=3000"), 1.5))
    save("Light_Ready", fade(bowl[:int(2.0 * RATE)].copy(), fade_out=1.6))
    save("Light_Release", fade(load(880764, 0.4, 4.0), fade_in=0.01, fade_out=2.0))
    save("Light_Travel_Loop", loop(load(632762, 0.5, 9), 1.0), peak=0.7)
    save("Light_Stream_Loop", loop(mix((load(632762, 0.5, 9), 0.9), (load(814340, 15.5, 8.2, "lowpass=f=2500"), 0.4)), 1.0))
    save("Light_Ground_Loop", loop(load(632762, 0.5, 9), 1.0), peak=0.5)
    save("Light_Chime", fade(bowl[:int(3.5 * RATE)].copy(), fade_out=2.8), peak=0.7)
    boom = load(853281)
    save("Light_Impact_1", mix((fade(boom.copy(), fade_out=0.8), 0.8), (fade(bell.copy(), fade_out=4.0), 0.6)))
    save("Light_Impact_2", mix((fade(boom.copy(), fade_out=0.8), 0.8), (fade(bowl[:int(5 * RATE)].copy(), fade_out=4.0), 0.6)))


{"fire": fire, "lightning": lightning, "water": water, "ice": ice, "earth": earth, "wind": wind, "light": light}[spell]()
