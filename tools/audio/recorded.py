"""Cuts the recorded sounds out of two CC0 packs (see CREDITS.md). Needs ffmpeg and numpy.

python3 tools/audio/recorded.py "<Free Firearm Sound Library>/Prepared SFX" "<Kenney Sci-Fi Sounds>/Audio" [preview.wav]
"""
import pathlib, subprocess, sys, wave
import numpy as np

RATE = 44100
OUT = pathlib.Path(__file__).resolve().parents[2] / "game" / "assets" / "sounds"
guns, scifi = map(pathlib.Path, sys.argv[1:3])

def read(path, speed=1.0):
    """Any audio file as mono samples. A speed below 1 plays it slower and deeper."""
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(path), "-af", f"aresample={RATE},asetrate={int(RATE * speed)},aresample={RATE}",
                          "-ac", "1", "-f", "f32le", "-"], capture_output=True, check=True).stdout
    return np.frombuffer(raw, "<f4").astype(float)

def fade_out(x, s):
    n = min(len(x), int(s * RATE))
    x = x.copy()
    x[-n:] *= np.linspace(1, 0, n) ** 2
    return x

def first_shot(name, length, speed=1.0):
    """The first shot of a take: from just before the bang, for the given time."""
    x = read(guns / name, speed)
    start = max(0, int(np.argmax(np.abs(x) > .4 * np.abs(x).max())) - int(.006 * RATE))
    return fade_out(x[start:start + int(length * RATE)], length * .4)

def mix(*parts):
    y = np.zeros(max(len(x) for x, _ in parts))
    for x, level in parts:
        y[:len(x)] += x / np.abs(x).max() * level
    return y

def pack(name): return read(scifi / f"{name}.ogg")

def save(path, x):
    with wave.open(str(path), "wb") as f:
        f.setnchannels(1); f.setsampwidth(2); f.setframerate(RATE)
        f.writeframes((np.clip(x, -1, 1) * 32767).astype("<i2").tobytes())

# name: (signal, peak level, drive: above 1 lifts the body of the sound under the peak)
SOUNDS = {
    "rifle": (first_shot("AR-15/D_32P.wav", 1.1), .9, 1.8),
    "pistol": (first_shot("1911/A_42P.wav", .8), .8, 1.6),
    "cannon": (mix((first_shot("Mossberg/N_30P.wav", 1.6, .7), 1), (pack("lowFrequency_explosion_001"), .8)), .95, 2.0),
    "laser": (pack("laserLarge_000"), .65, 1.0),
    "plasma": (pack("laserLarge_001"), .75, 1.0),
    "blast": (mix((pack("explosionCrunch_000"), 1), (pack("lowFrequency_explosion_000"), .9)), .95, 1.6),
}

preview = []
for name, (x, peak, drive) in SOUNDS.items():
    x = x / np.abs(x).max()
    if drive > 1: x = np.tanh(x * drive) / np.tanh(drive)
    save(OUT / f"{name}.wav", x * peak)
    preview += [x * peak, np.zeros(int(.7 * RATE))]
    if name == "rifle": preview += [x * peak * .9, np.zeros(int(.1 * RATE))] * 3 + [np.zeros(int(.8 * RATE))]
if len(sys.argv) > 3: save(sys.argv[3], np.concatenate(preview))
