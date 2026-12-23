"""Synthesises every sound in the sim (stdlib only). Loops hold whole cycles, so they repeat seamlessly.
Base frequencies matter: src/Game/HeliAudio.cs pitches the loops from them."""
import math, random, struct, sys, wave, os
R = 32000; out = sys.argv[1]; os.makedirs(out, exist_ok=True); rnd = random.Random(4)
def save(name, x, peak=0.85):
    dc = sum(x) / len(x); x = [v - dc for v in x]
    m = max(abs(v) for v in x) or 1; k = peak / m * 32767
    with wave.open(f"{out}/{name}.wav", "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(R); w.writeframes(b"".join(struct.pack("<h", int(v * k)) for v in x))
def band(n, lo, hi):  # looping noise: filter runs one lap first so the seam is continuous
    src = [rnd.uniform(-1, 1) for _ in range(n)]; a = 1 - math.exp(-2*math.pi*hi/R); b = 1 - math.exp(-2*math.pi*lo/R); y = y2 = z = 0; o = []
    for lap in range(2):
        for v in src:
            y += (v - y) * a; y2 += (y - y2) * a; z += (y2 - z) * b
            if lap: o.append(y2 - z)
    return o
n = 2 * R
# blade slap, 60 passes a second
# a sharp pressure pulse (harmonics to ~1.4 kHz, so small speakers can play it too) plus a burst of turbulence
hit = band(n, 250, 3800); low = band(n, 40, 300); amps = [1 + rnd.uniform(-.12, .12) for _ in range(120)]; L = 4096
pulse = [sum((.55 if k == 1 else 1) * math.sin(2*math.pi*k*j/L + .35*k) * k ** -.7 * math.exp(-k / 11) for k in range(1, 25)) for j in range(L)]
x = []
for i in range(n):
    p = i * 60 / R; k = int(p); f = p - k; e = math.exp(-f * 5) * min(1, f * 25); a, a2 = amps[k % 120], amps[(k + 1) % 120]
    x.append((a + (a2 - a) * f) * (.5 * pulse[int(f * L)] + e * hit[i] * 2.4) + low[i] * .35)
save("rotor", x)
# loaded blades: hiss gated by blade passing, 60 a second
h = band(n, 500, 5200); save("load", [h[i] * (.35 + .65 * max(0, math.cos(2*math.pi*60*i/R)) ** 2) for i in range(n)])
# motor and gears, 300 turns a second
parts = [(300, .25), (600, .10), (1500, .30), (3000, .15), (3900, .20), (4200, .08), (7800, .05)]; ph = [rnd.uniform(0, 6.28) for _ in parts]; g = band(n, 2500, 6000)
save("motor", [sum(a * math.sin(2*math.pi*f*i/R + p + f/1500*math.sin(2*math.pi*3.5*i/R + p) + f/2600*math.sin(2*math.pi*11*i/R)) for (f, a), p in zip(parts, ph)) + g[i] * .4 for i in range(n)], .7)
# tail rotor, 270 blade passes a second
g = band(n, 600, 3500); save("tail", [sum(math.sin(2*math.pi*270*k*i/R) / k ** 1.25 for k in range(1, 9)) * .5 + g[i] * .5 * (1 + math.sin(2*math.pi*270*i/R)) for i in range(n)], .7)
# field ambience: slow wind
n = 6 * R; a = band(n, 60, 500); b = band(n, 900, 2600)
save("ambience", [a[i] * (1 + .4*math.sin(2*math.pi*i/n*2)) + b[i] * .25 * (1 + .7*math.sin(2*math.pi*i/n*3 + 1)) for i in range(n)], .6)
# crash: snap, clatter, settling parts
n = int(1.8 * R); c = band(n, 300, 6500); d = band(n, 50, 260); ev = [(0, 1.0)] + [(rnd.uniform(.05, 1.0), rnd.uniform(.15, .5)) for _ in range(16)]; x = [0] * n
for t, a in ev:
    s = int(t * R); f = rnd.uniform(500, 2400)
    for i in range(s, min(n, s + R // 3)): u = (i - s) / R; x[i] += a * (c[i] * 2.5 * math.exp(-u * 32) + .5 * math.sin(2*math.pi*f*u) * math.exp(-u * 45) + d[i] * 3 * math.exp(-u * 14) * (t == 0))
save("crash", x, .95)
