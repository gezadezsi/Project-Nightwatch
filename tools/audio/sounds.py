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

def band(x, lo, hi, slope=2.0):
    """Keeps the frequencies between lo and hi, rolling off gently on both sides."""
    f = np.fft.rfftfreq(len(x), 1 / RATE) + 1e-6
    keep = 1 / np.sqrt((1 + (lo / f) ** (2 * slope)) * (1 + (f / hi) ** (2 * slope)))
    return np.fft.irfft(np.fft.rfft(x) * keep, len(x))

def burst(s, lo, hi, rate, attack=.0004):
    """A puff of noise at full strength 1, dying away at the given rate."""
    x = band(noise(s), lo, hi)
    return fade(x / np.abs(x).max(), rate, attack)

def drive(x, hard):
    """Soft clipping: makes a bang dense and loud instead of thin."""
    return np.tanh(x / np.abs(x).max() * hard)

def echo(x, s, level, hz=2500, rate=7):
    """The report coming back off walls and ground: a dull, dying wash after the sound."""
    wash = band(noise(s), 80, hz) * np.exp(-time(s) * rate)
    wash[:int(.012 * RATE)] = 0
    n = len(x) + len(wash)
    back = np.fft.irfft(np.fft.rfft(x, n) * np.fft.rfft(wash, n), n)
    y = back / np.abs(back).max() * level
    y[:len(x)] += x / np.abs(x).max()
    y[-int(.05 * RATE):] *= np.linspace(1, 0, int(.05 * RATE))
    return y

def gun(crack, body, boom, weight, tail):
    """A firearm is nearly all noise: a snap, a blast of gas and a low punch, with no tune to it."""
    shot = mix((0, burst(.03, 1800, 11000, 220), crack),
               (0, burst(.22, 150, body, 34), 1.0),
               (0, burst(.3, 35, boom, 20, .002), weight),
               (.018, burst(.05, 900, 4000, 110), .25))  # the action cycling
    return echo(drive(shot, 3.2), tail, .22)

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
    "pistol": (gun(.9, 4200, 230, .7, .35), .75),
    "rifle": (gun(1.0, 3200, 170, 1.1, .55), .9),
    "cannon": (gun(.6, 1800, 120, 1.9, .9), .95),
    # An energy weapon: an electric snap and a sizzle, not a whistle.
    "laser": (echo(drive(mix((0, burst(.03, 3000, 12000, 180), .8), (0, burst(.28, 1200, 7000, 16) * (.6 + .4 * tone(.28, 95, shape="square")), .9),
                             (0, fade(tone(.28, 110, 90, "saw"), 14), .5)), 2.2), .3, .15, 5000, 12), .65),
    "plasma": (echo(drive(mix((0, burst(.05, 700, 5000, 90), .7), (0, burst(.45, 90, 1400, 9, .004) * (1 + .6 * tone(.45, 37)), 1.1),
                              (0, fade(tone(.4, 130, 45), 9), .8)), 2.6), .45, .2, 1800, 9), .75),
    "rocket": (echo(mix((0, burst(.08, 100, 2500, 45), .9), (.02, burst(.8, 200, 3500, 4, .12), .8), (0, burst(.5, 30, 180, 9, .01), .8)), .4, .15), .75),
    "reload": (mix((0, click(500, 300, .05), 1), (.13, fade(low(noise(.08), 3500), 30), .7), (.27, click(900, 500, .06), 1)), .55),
    "throw": (fade(high(low(noise(.32), 1800), 400) * np.sin(np.pi * time(.32) / .32), 1), .4),
    "blast": (echo(drive(mix((0, burst(.06, 800, 9000, 60), .5), (0, burst(1.1, 30, 900, 4.5, .003), 1.2), (0, burst(1.2, 20, 110, 3), 1.3),
                             (.09, burst(.7, 300, 2500, 8, .02), .4)), 2.8), 1.1, .35, 900, 3.5), .95),
    "hit": (mix((0, burst(.16, 90, 900, 30, .001), 1), (0, burst(.05, 900, 3500, 120), .35)), .6),
    # A body and its kit going down.
    "die": (mix((0, burst(.3, 300, 3000, 14, .03), .35), (.16, burst(.3, 50, 500, 16, .002), 1), (.3, burst(.25, 70, 700, 22, .002), .6),
                (.31, burst(.08, 1500, 6000, 70), .2)), .55),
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
