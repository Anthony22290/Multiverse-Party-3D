"""Audio original sintetizado (sin muestras) para Tiempo Exacto, Gravedad Loca, Francotirador, Cartas Locas y Muro Loco (2026-11-21).
Uso: python Tools/generate_nuevos5_audio.py
Salida: Assets/003_Scripts/<Juego>/Resources/<Juego>Audio/*.wav"""
import os, sys, wave
import numpy as np
SR = 22050
HERE = os.path.dirname(os.path.abspath(__file__))


rng = np.random.default_rng(97)

def save(name, x, gain=.85):
    x = np.asarray(x, dtype=np.float64); peak = np.max(np.abs(x)) or 1
    x = np.clip(x / peak * gain, -1, 1)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x * 32767).astype(np.int16).tobytes())
def hz(n): return 440 * 2 ** ((n - 69) / 12)
def t(sec): return np.arange(int(SR * sec)) / SR
def tone(f, sec, kind="sine", decay=6, attack=.004, duty=.5, f2=None):
    tt = t(sec); freq = np.linspace(f, f2 if f2 else f, len(tt)); ph = np.cumsum(freq) / SR % 1
    w = {"sine": np.sin(2*np.pi*ph), "square": np.where(ph < duty, 1., -1.), "saw": 2*ph-1, "tri": 4*np.abs(ph-.5)-1}[kind]
    e = np.exp(-decay*tt); a = max(1, int(SR*attack)); e[:a] *= np.linspace(0, 1, a); r = max(1, int(SR*.01)); e[-r:] *= np.linspace(1, 0, r)
    return w * e
def M(*xs):
    n = max(len(x) for x in xs); out = np.zeros(n)
    for x in xs: out[:len(x)] += x
    return out
def noise(sec, decay=8): tt = t(sec); return rng.standard_normal(len(tt)) * np.exp(-decay*tt)
def lp(x, k=20): return np.convolve(x, np.ones(k)/k, mode="same")
def add(buf, at, x):
    s = int(at*SR); e = min(len(buf), s+len(x))
    if s < len(buf): buf[s:e] += x[:e-s]

ROOT = os.path.join(HERE, "..", "Assets", "003_Scripts")
OUT = ROOT
def use(game):
    global OUT
    OUT = os.path.join(ROOT, game, "Resources", game + "Audio"); os.makedirs(OUT, exist_ok=True)

def common(base):
    save("beep", tone(hz(81 + base), .12, "square", 25, duty=.5) * .35)
    save("go", M(tone(hz(84 + base), .4, "square", 5, duty=.5) * .4, tone(hz(79 + base), .4, "square", 5, duty=.25) * .3))
    w = np.zeros(int(SR * 1.8))
    for i, n in enumerate([72, 76, 79, 84, 83, 84, 88, 91]): add(w, i * .12, M(tone(hz(n + base), .3, "square", 7, duty=.5) * .4, tone(hz(n - 12 + base), .3, "tri", 7) * .3))
    save("win", w)
    l = np.zeros(int(SR * 1.4))
    for i, n in enumerate([67, 64, 62, 60]): add(l, i * .22, tone(hz(n + base), .38, "tri", 5) * .6)
    save("lose", l)

def music(bpm, prog, scale, lead="square", bass="tri", drums=True, seed=1, bars=16, swing=0.0):
    r = np.random.default_rng(seed); beat = 60 / bpm; L = beat * 4 * bars
    mus = np.zeros(int(SR * L) + SR)
    for b in range(bars):
        root = prog[b % len(prog)]; t0 = b * beat * 4
        for k in range(4):
            add(mus, t0 + k * beat, tone(hz(root - 12 + (7 if k % 2 else 0)), beat * .9, bass, 5) * .35)
            if drums:
                add(mus, t0 + k * beat, tone(110, .15, "sine", 30, f2=45) * (.5 if k % 2 == 0 else .2))
                if k % 2: add(mus, t0 + k * beat, lp(noise(.12, 30), 2) * .18)
                add(mus, t0 + k * beat + beat / 2 + swing, lp(noise(.04, 90), 1) * .07)
            add(mus, t0 + k * beat + beat / 2, M(tone(hz(root + 12), beat * .4, "tri", 9), tone(hz(root + 16 if root % 12 in (0, 5, 7) else root + 15), beat * .4, "tri", 9)) * .09)
        for k in range(8):
            if r.random() < .7:
                n = root + 12 + scale[r.integers(len(scale))]
                add(mus, t0 + k * beat / 2, tone(hz(n), beat * .45, lead, 7, duty=.3) * .16)
    n = int(SR * L); x = mus[:n]; f = int(SR * .02); x[:f] *= np.linspace(0, 1, f); x[-f:] *= np.linspace(1, 0, f)
    save("music", x, .6)


# ---------------- Tiempo Exacto
use("Reloj"); common(0)
save("tick", M(tone(2400, .03, "square", 120, duty=.3) * .5, lp(noise(.02, 150), 1) * .3))
save("stop", M(tone(hz(76), .18, "square", 14, duty=.5) * .5, lp(noise(.06, 50), 2) * .4, tone(180, .15, "sine", 20, f2=90) * .5))
save("hide", M(tone(hz(64), .35, "tri", 6, f2=hz(52)) * .6, lp(noise(.3, 10), 6) * .25))
save("round", M(tone(hz(79), .12, "square", 16) * .4, tone(hz(84), .25, "square", 9) * .4))
rv = np.zeros(int(SR * 1.0))
for i, n in enumerate([72, 76, 79]): add(rv, i * .09, tone(hz(n), .5, "tri", 6) * .5)
save("reveal", rv)
ex = np.zeros(int(SR * 1.4))
for i, n in enumerate([84, 88, 91, 96, 100]): add(ex, i * .07, M(tone(hz(n), .5, "square", 6, duty=.25) * .3, tone(hz(n + 12), .5, "sine", 6) * .2))
save("exact", ex)
music(108, [60, 57, 53, 55], [0, 2, 4, 7, 9, 12], "tri", seed=11)

# ---------------- Gravedad Loca
use("Gravedad"); common(3)
save("flip", M(tone(300, .16, "sine", 10, f2=900) * .5, tone(600, .16, "square", 14, f2=1500, duty=.2) * .15))
save("fall", M(tone(700, .9, "tri", 2.5, f2=80) * .5, lp(noise(.6, 5), 10) * .2))
save("spike", M(lp(noise(.15, 30), 1) * .6, tone(1400, .12, "square", 30, f2=400) * .3))
save("lose_one", M(tone(hz(67), .25, "square", 8) * .35, tone(hz(60), .45, "square", 6) * .35))
fin = np.zeros(int(SR * 1.2))
for i, n in enumerate([79, 83, 86, 91]): add(fin, i * .08, tone(hz(n), .4, "square", 7, duty=.3) * .35)
save("finish", fin)
music(150, [62, 62, 58, 60], [0, 3, 5, 7, 10], "square", seed=21)

# ---------------- Francotirador
use("Franco"); common(-2)
save("shot", M(lp(noise(.35, 14), 2) * .9, tone(140, .25, "sine", 14, f2=50) * .8, lp(noise(.05, 90), 1) * .6))
save("empty", M(tone(1800, .04, "square", 90, duty=.3) * .4, tone(900, .05, "square", 80, duty=.3) * .3))
save("hit", M(tone(500, .2, "square", 18, f2=150) * .4, lp(noise(.12, 30), 3) * .5))
bm = np.zeros(int(SR * 1.6)); add(bm, 0, lp(noise(1.4, 3.5), 14) * 1.0); add(bm, 0, tone(90, 1.0, "sine", 4, f2=30) * .9)
for i in range(8): add(bm, .05 + i * .1, lp(noise(.15, 20), 4) * (.4 - i * .04))
save("boom", bm)
save("round", M(tone(hz(70), .15, "square", 12) * .35, tone(hz(77), .3, "square", 8) * .35))
save("end", M(tone(hz(72), .2, "tri", 8) * .5, tone(hz(67), .4, "tri", 6) * .5))
music(96, [55, 55, 51, 53], [0, 3, 5, 7, 10], "saw", seed=31, swing=.04)

# ---------------- Cartas Locas
use("Cartas"); common(5)
save("card", M(lp(noise(.08, 40), 3) * .7, tone(900, .04, "sine", 60) * .2))
save("pick", tone(hz(84), .08, "sine", 30) * .5)
save("no", M(tone(hz(55), .2, "square", 12, duty=.5) * .35, tone(hz(54), .2, "square", 12, duty=.5) * .3))
rf = np.zeros(int(SR * .7))
for i in range(4): add(rf, i * .06, lp(noise(.07, 40), 3) * .6)
add(rf, .3, tone(hz(84), .3, "tri", 8) * .4)
save("refill", rf)
music(118, [53, 55, 57, 60], [0, 2, 4, 7, 9], "tri", seed=41, swing=.05)

# ---------------- Muro Loco
use("Muro"); common(1)
save("wall", M(lp(noise(.8, 3), 30) * .6, tone(60, .8, "sine", 3) * .6))
save("push", M(lp(noise(.12, 25), 6) * .5, tone(220, .1, "square", 25, f2=120) * .3))
save("pass", M(tone(hz(79), .1, "sine", 20) * .4, tone(hz(86), .2, "sine", 12) * .4))
save("fall", M(tone(800, 1.0, "tri", 2.2, f2=90) * .5, lp(noise(.7, 4), 10) * .2))
music(126, [57, 53, 55, 52], [0, 2, 3, 7, 10], "square", seed=51)
print("ok")
