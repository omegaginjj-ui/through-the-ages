#!/usr/bin/env python3
"""Generated placeholder sounds and music for the Lyra alpha (Engineering, CC0). Audio (Riko) replaces these
by dropping real files with the same names into /mnt/project-files/audio/alpha/ and running sync_alpha_assets.py.
Writes OGG via ffmpeg into Assets/Resources/Alpha/Audio/{sfx,music}/ (skips names Audio already delivered)."""
import os, subprocess, tempfile, wave
import numpy as np
SR = 44100
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets/Resources/Alpha/Audio")
rng = np.random.default_rng(42)
LIST = os.path.join(ROOT, "Tools/placeholder_audio.txt")
GENERATED = set(open(LIST).read().split()) if os.path.exists(LIST) else set()

def t(d): return np.arange(int(SR * d)) / SR
def env(n, a=0.005, r=None):
    e = np.ones(n); ai = max(1, int(a * SR)); e[:ai] = np.linspace(0, 1, ai)
    r = r or n / SR; ri = min(n, int(r * SR)); e[-ri:] *= np.linspace(1, 0, ri) ** 2
    return e
def noise(d): return rng.uniform(-1, 1, int(SR * d))
def lowpass(x, k):
    k = max(1, int(k)); return np.convolve(x, np.ones(k) / k, mode="same")
def sweep(f0, f1, d, wave_="sine"):
    tt = t(d); f = np.geomspace(f0, f1, len(tt)); ph = 2 * np.pi * np.cumsum(f) / SR
    return np.sin(ph) if wave_ == "sine" else np.sign(np.sin(ph)) * 0.6
def tone(f, d, kind="sine"):
    tt = t(d); x = np.sin(2 * np.pi * f * tt)
    if kind == "saw": x = 2 * ((f * tt) % 1) - 1
    if kind == "tri": x = 2 * np.abs(2 * ((f * tt) % 1) - 1) - 1
    return x

def write(name, x, stereo=False, sub="sfx", gain=0.8):
    path = os.path.join(OUT, sub, name + ".ogg")
    if os.path.exists(path) and f"{sub}/{name}" not in GENERATED:
        return  # a real file from Audio is already there
    GENERATED.add(f"{sub}/{name}")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    x = np.asarray(x, dtype=float)
    peak = np.max(np.abs(x)) or 1
    x = x / peak * gain
    data = (np.clip(x, -1, 1) * 32767).astype(np.int16)
    ch = 2 if data.ndim == 2 else 1
    with tempfile.NamedTemporaryFile(suffix=".wav", delete=False) as f:
        tmp = f.name
    with wave.open(tmp, "wb") as w:
        w.setnchannels(ch); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes(data.tobytes() if ch == 1 else data.reshape(-1).tobytes())
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", tmp, "-c:a", "libvorbis", "-q:a", "4", path], check=True)
    os.remove(tmp)

# --- card verbs, plain and per element ---
def strike(base=1.0):
    d = 0.35; n = int(SR * d)
    return (sweep(900 * base, 120 * base, d) * 0.6 + lowpass(noise(d), 4) * 0.5) * env(n, 0.002, 0.3)
def volley(base=1.0):
    out = np.zeros(int(SR * 0.6))
    for i in range(3):
        s = strike(base * (1 + 0.1 * i))[: int(SR * 0.2)] * 0.8; o = int(SR * 0.16 * i); out[o:o + len(s)] += s
    return out
def wave_(base=1.0):
    d = 0.9; n = int(SR * d)
    return (lowpass(noise(d), 30) * np.sin(np.pi * t(d) / d) + sweep(200 * base, 60 * base, d) * 0.3) * env(n, 0.05, 0.4)
def ward(base=1.0):
    d = 0.6; n = int(SR * d)
    return (tone(660 * base, d) + 0.5 * tone(990 * base, d) + 0.3 * tone(1320 * base, d)) * env(n, 0.01, 0.55)
def hex_(base=1.0):
    d = 0.7; n = int(SR * d); tt = t(d)
    return np.sin(2 * np.pi * (300 * base + 40 * np.sin(2 * np.pi * 7 * tt)) * tt) * env(n, 0.02, 0.5)
def channel(base=1.0):
    d = 0.6; n = int(SR * d)
    return sweep(300 * base, 1200 * base, d) * env(n, 0.05, 0.2) * 0.8
def power(base=1.0):
    d = 1.0; n = int(SR * d)
    return (tone(220 * base, d, "saw") * 0.3 + tone(330 * base, d) * 0.5 + tone(440 * base, d) * 0.4) * env(n, 0.1, 0.6)
def finisher(base=1.0):
    d = 1.4; n = int(SR * d)
    rise = sweep(150 * base, 900 * base, 0.6) * env(int(SR * 0.6), 0.05, 0.05)
    boom = (lowpass(noise(0.8), 6) + sweep(120, 40, 0.8)) * env(int(SR * 0.8), 0.002, 0.75)
    return np.concatenate([rise, boom])
VERBS = {"strike": strike, "volley": volley, "wave": wave_, "ward": ward, "hex": hex_, "channel": channel, "power": power, "finisher": finisher}
ELEM = {"fire": 0.9, "water": 0.75, "earth": 0.55, "lightning": 1.4, "prism": 1.15}
for v, f in VERBS.items():
    write(f"card_{v}", f())
    for e, b in ELEM.items():
        x = f(b)
        if e == "lightning": x = x + rng.uniform(-1, 1, len(x)) * 0.25 * env(len(x), 0.001, 0.1)
        if e == "fire": x = x + lowpass(rng.uniform(-1, 1, len(x)), 8) * 0.3 * env(len(x))
        write(f"card_{v}_{e}", x)

for name, f0 in {"steam": 500, "magma": 120, "thunderfire": 900, "mire": 90, "stormwater": 700, "shatter": 1600}.items():
    d = 0.8; n = int(SR * d)
    write(f"reaction_{name}", (sweep(f0 * 2, f0, d) + 0.5 * sweep(f0 * 3, f0 * 1.5, d) + lowpass(noise(d), 3) * 0.4) * env(n, 0.003, 0.7))
write("hit_light", (lowpass(noise(0.15), 3) + sweep(300, 90, 0.15)) * env(int(SR * .15), .001, .14), gain=0.6)
write("hit_heavy", (lowpass(noise(0.3), 6) + sweep(200, 50, 0.3)) * env(int(SR * .3), .001, .28), gain=0.8)
write("hit_massive", (lowpass(noise(0.7), 10) + sweep(150, 30, 0.7) * 1.5) * env(int(SR * .7), .001, .65), gain=0.95)
write("enemy_attack", (sweep(200, 700, 0.12, "square") * env(int(SR * .12), .01, .05)) , gain=0.5)
write("guard_gain", (tone(520, .25) + tone(780, .25)) * env(int(SR * .25), .002, .23), gain=0.5)
write("enemy_death", (sweep(400, 40, 0.9) + lowpass(noise(0.9), 20) * 0.5) * env(int(SR * .9), .01, .8))
write("ui_draw", lowpass(noise(0.08), 2) * env(int(SR * .08), .001, .07), gain=0.35)
write("ui_hover", tone(1800, .04) * env(int(SR * .04), .001, .035), gain=0.2)
write("ui_play_fail", (tone(180, .18, "saw")) * env(int(SR * .18), .002, .1), gain=0.4)
write("ui_end_turn", np.concatenate([tone(440, .08), tone(330, .12)]) * env(int(SR * .2), .002, .1), gain=0.45)
write("ui_shuffle", lowpass(noise(0.35), 2) * np.abs(np.sin(2 * np.pi * 14 * t(.35))) * env(int(SR * .35)), gain=0.35)
write("pip_gain", sweep(800, 1600, .12) * env(int(SR * .12), .002, .1), gain=0.35)
write("pip_fade", sweep(900, 400, .2) * env(int(SR * .2), .002, .18), gain=0.25)
def arp(notes, step, d):
    out = np.zeros(int(SR * d))
    for i, f in enumerate(notes):
        s = tone(f, step * 1.5, "tri") * env(int(SR * step * 1.5), .005, step * 1.4); o = int(SR * step * i); out[o:o + len(s)] += s[: len(out) - o]
    return out
write("victory", arp([392, 494, 587, 784, 988], 0.13, 1.6), gain=0.7)
write("defeat", arp([392, 311, 261, 196], 0.28, 1.8), gain=0.7)

# --- music: simple loops in D minor (seamless: whole bars, release tails wrapped around) ---
def loop(bpm, prog, bars_per_chord, arp_pattern, bass_oct=0.5, dark=1.0):
    beat = 60 / bpm; bar = beat * 4; total = bar * bars_per_chord * len(prog)
    n = int(SR * total); L = np.zeros(n); R = np.zeros(n)
    def add(buf, sig, start):
        i = int(SR * start) % n
        end = i + len(sig)
        if end <= n: buf[i:end] += sig
        else: buf[i:] += sig[: n - i]; buf[: end - n] += sig[n - i:]
    for ci, chord in enumerate(prog):
        t0 = ci * bar * bars_per_chord; dur = bar * bars_per_chord
        pad = sum(tone(f, dur, "saw") for f in chord); pad = lowpass(pad, 60 * dark) * env(len(pad), 0.4, 0.6) * 0.18
        add(L, pad, t0); add(R, pad, t0 + 0.01)
        for b in range(bars_per_chord * 4):
            bass = tone(chord[0] * bass_oct, beat * 0.9, "tri") * env(int(SR * beat * 0.9), .005, beat * 0.8) * 0.5
            add(L, bass, t0 + b * beat); add(R, bass, t0 + b * beat)
        steps = int(bars_per_chord * 4 * 2)
        for s in range(steps):
            f = chord[arp_pattern[s % len(arp_pattern)]] * 2
            note = tone(f, beat * 0.5, "tri") * env(int(SR * beat * 0.5), .003, beat * 0.45) * 0.22
            pan = 0.5 + 0.4 * np.sin(s)
            add(L, note * (1 - pan) * 2, t0 + s * beat / 2); add(R, note * pan * 2, t0 + s * beat / 2)
        for b in range(bars_per_chord * 4):        # soft kick on 1 and 3, hat on offbeats
            if b % 2 == 0:
                k = sweep(120, 45, 0.18) * env(int(SR * .18), .001, .17) * 0.6; add(L, k, t0 + b * beat); add(R, k, t0 + b * beat)
            h = lowpass(noise(0.04), 1) * env(int(SR * .04), .001, .035) * 0.08
            add(L, h, t0 + b * beat + beat / 2); add(R, h, t0 + b * beat + beat / 2)
    return np.stack([L, R], axis=1)
Dm, Bb, F, C, Gm, A = [146.83, 174.61, 220.0], [116.54, 146.83, 174.61], [174.61, 220.0, 261.63], [130.81, 164.81, 196.0], [98.0, 116.54, 146.83], [110.0, 138.59, 164.81]
write("elemental_battle_loop", loop(112, [Dm, Bb, F, C, Dm, Bb, Gm, A], 1, [0, 1, 2, 1, 0, 2, 1, 2]), sub="music", gain=0.6)
write("elemental_boss_loop", loop(132, [Dm, Dm, Bb, A, Dm, Gm, Bb, A], 1, [0, 2, 1, 2, 0, 2, 1, 0], bass_oct=0.25, dark=2.0), sub="music", gain=0.65)
write("reward_loop", loop(90, [F, C, Dm, Bb], 1, [0, 1, 2, 1]), sub="music", gain=0.5)
open(LIST, "w").write("\n".join(sorted(GENERATED)) + "\n")
print("done", len(GENERATED))
