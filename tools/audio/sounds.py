"""Makes every sound effect from tones and noise: python3 tools/audio/sounds.py [preview.wav]

The results are this project's own. Replace any file in game/assets/sounds/ to change a sound.
"""
import pathlib, sys, wave
import numpy as np

RATE = 44100
OUT = pathlib.Path(__file__).resolve().parents[2] / "game" / "assets" / "sounds"
rng = np.random.default_rng(1)

def time(s): return np.arange(int(s * RATE)) / RATE
def noise(s): return rng.uniform(-1, 1, int(s * RATE))

def low(x, hz):
    """One-pole low-pass."""
    a = 1 - np.exp(-2 * np.pi * hz / RATE)
    y, held = np.empty_like(x), 0.0
    for i, v in enumerate(x):
        held += a * (v - held)
        y[i] = held
    return y

def high(x, hz): return x - low(x, hz)
def tone(s, a, b=None, shape="sine"):
    f = np.linspace(a, b or a, int(s * RATE))
    p = np.cumsum(f) / RATE
    if shape == "square": return np.sign(np.sin(2 * np.pi * p))
    if shape == "saw": return 2 * (p % 1) - 1
    return np.sin(2 * np.pi * p)

def fade(x, rate, attack=.002):
    t = np.arange(len(x)) / RATE
    y = x * np.exp(-t * rate) * np.minimum(1, t / attack)
    tail = min(len(y), int(.01 * RATE))
    y[-tail:] *= np.linspace(1, 0, tail)
    return y

def mix(*parts):
    """Each part is (start in seconds, signal, level)."""
    n = max(int(at * RATE) + len(x) for at, x, _ in parts)
    y = np.zeros(n)
    for at, x, level in parts:
        i = int(at * RATE)
        y[i:i + len(x)] += x * level
    return y

def gun(s, crack, body, thump):
    return mix((0, fade(high(noise(s), 1500), crack), .9), (0, fade(low(noise(s), body), 18), 1.6), (0, fade(tone(s, thump, 40), 22), .9))

def notes(freqs, each, shape="sine", rate=6):
    return mix(*[(i * each, fade(tone(each * 2.2, f, shape=shape), rate, .008), .6) for i, f in enumerate(freqs)])

def click(a, b, s=.045): return mix((0, fade(tone(s, a, b), 90), 1), (0, fade(high(noise(s), 3000), 160), .25))

# name: (signal, peak level)
SOUNDS = {
    # moving
    "step": (mix((0, fade(low(noise(.11), 900), 38), 2), (0, fade(tone(.11, 95, 55), 40), .8), (.012, fade(high(noise(.05), 2500), 90), .15)), .45),
    "engine": (fade(low(tone(.3, 62, 70, "saw") + noise(.3) * .7, 500) * (1 + .5 * tone(.3, 22)), 5, .03), .5),
    "hover": (fade(tone(.3, 180, 200) + .5 * tone(.3, 363, 395) + low(noise(.3), 1200), 5, .05), .35),
    "door": (mix((0, fade(low(noise(.35), 700) * (1 + tone(.35, 31)), 7, .03), 1.5), (.24, fade(tone(.12, 130, 80), 30), .8), (.24, fade(low(noise(.12), 2000), 40), .8)), .5),
    "kneel": (fade(low(noise(.2), 1400), 16, .04), .3),
    # shooting
    "pistol": (gun(.25, 45, 2500, 190), .75),
    "rifle": (gun(.35, 30, 1800, 140), .85),
    "laser": (mix((0, fade(tone(.3, 2600, 500, "square"), 12), .25), (0, fade(tone(.3, 1300, 250), 10), .8)), .65),
    "plasma": (mix((0, fade(tone(.4, 700, 120, "saw") * (1 + .7 * tone(.4, 55)), 9), .5), (0, fade(low(noise(.4), 3000), 14), .9)), .7),
    "rocket": (mix((0, fade(low(noise(.7), 1300), 4, .06), 1.6), (0, fade(tone(.5, 110, 60), 8), .7)), .75),
    "reload": (mix((0, click(500, 300, .05), 1), (.13, fade(low(noise(.08), 3500), 30), .7), (.27, click(900, 500, .06), 1)), .55),
    "throw": (fade(high(low(noise(.32), 1800), 400) * np.sin(np.pi * time(.32) / .32), 1), .4),
    "blast": (mix((0, fade(low(noise(1.3), 500), 3.5), 4), (0, fade(noise(.2), 25), .6), (0, fade(tone(1.0, 70, 28), 4), 1.2)), .95),
    "hit": (mix((0, fade(low(noise(.18), 1200), 25), 2), (0, fade(tone(.18, 230, 90), 22), .7)), .6),
    "die": (mix((0, fade(tone(.6, 330, 70, "saw"), 5, .02), .35), (.32, fade(low(noise(.2), 600), 18), 2)), .55),
    "mind": (fade((tone(.9, 240, 660) + tone(.9, 247, 675)) * (1 + .6 * tone(.9, 9)), 2.5, .15), .45),
    # menus and turns
    "click": (click(1100, 800), .4),
    "focus": (click(1700, 1700, .025), .18),
    "back": (click(700, 420, .07), .4),
    "tick": (click(1400, 1400, .02), .3),
    "denied": (mix((0, fade(tone(.09, 180, shape="square"), 14), 1), (.11, fade(tone(.12, 140, shape="square"), 14), 1)), .25),
    "end_turn": (notes([392, 294], .12, rate=9), .45),
    "alert": (notes([660, 880, 660, 880], .13, "square", 12), .3),
    "won": (notes([440, 554, 659, 880], .14), .5),
    "lost": (notes([392, 330, 262, 196], .2, rate=5), .5),
}

def save(path, x):
    with wave.open(str(path), "wb") as f:
        f.setnchannels(1); f.setsampwidth(2); f.setframerate(RATE)
        f.writeframes((np.clip(x, -1, 1) * 32767).astype("<i2").tobytes())

OUT.mkdir(parents=True, exist_ok=True)
preview = []
for name, (x, peak) in SOUNDS.items():
    x = x / np.abs(x).max() * peak
    save(OUT / f"{name}.wav", x)
    preview += [x, np.zeros(int(.6 * RATE))]
if len(sys.argv) > 1: save(sys.argv[1], np.concatenate(preview))
