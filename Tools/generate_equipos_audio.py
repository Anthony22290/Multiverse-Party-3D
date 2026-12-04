"""Audio original sintetizado (sin muestras) para los 15 juegos por equipos (2026-11-29).
Uso: python Tools/generate_equipos_audio.py
Salida: Assets/003_Scripts/Equipos/Resources/EquiposAudio/*.wav (efectos comunes + music_0..music_4)"""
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

def music(bpm, prog, scale, lead="square", bass="tri", drums=True, seed=1, bars=16, swing=0.0, name="music"):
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
    save(name, x, .6)



use("Equipos"); common(0)
# Silbato (inicio / fin / gol)
wh = M(tone(2600, .5, "square", 3, duty=.5) * .25, tone(2650, .5, "sine", 3) * .3)
wh *= (1 + .35 * np.sin(2 * np.pi * 28 * t(.5)))
save("whistle", wh)
save("kick", M(tone(160, .14, "sine", 26, f2=60) * .9, lp(noise(.06, 70), 2) * .5))
save("hit", M(lp(noise(.12, 35), 2) * .7, tone(320, .12, "square", 30, f2=110) * .35))
save("bump", M(tone(200, .16, "sine", 20, f2=90) * .7, lp(noise(.08, 45), 4) * .4))
save("throw", M(lp(noise(.25, 12), 8) * .5, tone(500, .2, "sine", 12, f2=900) * .2))
ch = np.zeros(int(SR * 1.6))
for i in range(30): add(ch, rng.random() * .4, lp(noise(.9, 3.5), 6) * .12)
for i, n in enumerate([72, 76, 79, 84]): add(ch, .05 + i * .09, tone(hz(n), .45, "square", 6, duty=.3) * .22)
save("goal", ch)
save("point", M(tone(hz(84), .1, "square", 18, duty=.3) * .35, tone(hz(91), .25, "square", 9, duty=.3) * .35))
save("round", M(tone(hz(72), .14, "square", 12) * .35, tone(hz(79), .3, "square", 8) * .35))
save("freeze", M(tone(2400, .5, "sine", 6, f2=900) * .35, lp(noise(.4, 8), 1) * .25, tone(3200, .3, "tri", 10) * .15))
th = np.zeros(int(SR * .7))
for i, n in enumerate([76, 81, 88]): add(th, i * .07, tone(hz(n), .3, "tri", 8) * .5)
save("thaw", th)
save("splash", M(lp(noise(.5, 7), 4) * .8, tone(300, .3, "sine", 10, f2=120) * .3))
save("coin", M(tone(hz(88), .07, "square", 25, duty=.25) * .35, tone(hz(95), .35, "square", 8, duty=.25) * .35))
st = np.zeros(int(SR * .6))
for i, n in enumerate([79, 74, 79, 74]): add(st, i * .08, tone(hz(n), .12, "square", 16, duty=.3) * .3)
save("steal", st)
save("stroke", M(lp(noise(.25, 12), 10) * .6, tone(180, .2, "sine", 14, f2=120) * .3))
save("crab", M(tone(hz(50), .35, "square", 7, duty=.5) * .35, tone(hz(49), .35, "square", 7, duty=.5) * .3))
sy = np.zeros(int(SR * .8))
for i, n in enumerate([79, 84, 88, 91]): add(sy, i * .05, tone(hz(n), .35, "tri", 7) * .45)
save("sync", sy)
save("crack", M(lp(noise(.3, 14), 1) * .7, tone(120, .3, "sine", 12, f2=60) * .4))
save("fall", M(tone(800, .9, "tri", 2.5, f2=90) * .5, lp(noise(.6, 5), 10) * .2))
save("zap", M(tone(1200, .3, "saw", 10, f2=300) * .3, tone(1250, .3, "square", 12, f2=280, duty=.3) * .2, lp(noise(.2, 20), 1) * .2))
bm = np.zeros(int(SR * 1.4)); add(bm, 0, lp(noise(1.2, 3.5), 14) * 1.0); add(bm, 0, tone(90, 1.0, "sine", 4, f2=30) * .9)
save("boom", bm)
save("ding", M(tone(hz(91), .6, "sine", 5) * .5, tone(hz(103), .6, "sine", 6) * .25))
save("tick", M(tone(2400, .03, "square", 120, duty=.3) * .5, lp(noise(.02, 150), 1) * .3))
# 5 músicas (cada juego elige una)
music(140, [60, 65, 67, 65], [0, 2, 4, 7, 9, 12], "square", seed=61, name="music_0")   # deporte, enérgica
music(118, [57, 53, 55, 52], [0, 2, 3, 7, 10], "tri", seed=62, name="music_1")         # estrategia
music(112, [62, 67, 69, 67], [0, 2, 4, 7, 9], "tri", seed=63, swing=.05, name="music_2")   # playa / agua
music(150, [57, 57, 53, 55], [0, 3, 5, 7, 10], "saw", seed=64, name="music_3")        # tensión
music(128, [65, 62, 60, 67], [0, 2, 4, 7, 9, 12], "square", seed=65, swing=.03, name="music_4")   # caos divertido
print("ok")
