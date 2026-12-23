# The racing drone's motor loop: three-blade prop at 100 turns per second (300 Hz blade beat), seamless 1.2 s.
# One loop plays per motor, each at its own pitch: four slightly different speeds make the beating of a real quad.
import os, wave, numpy as np
SR = 44100; n = int(SR * 1.2); t = np.arange(n) / SR; r = np.random.default_rng(5); x = np.zeros(n)
for h in range(1, 46):                       # once per turn and up: every third is the blade beat
    blade = h % 3 == 0; k = h / 3; a = (1.0 / k ** 0.85 if blade else 0.16 / (1 + h * 0.12)) * (1.35 if h in (6, 9) else 1); x += a * np.sin(2 * np.pi * 100 * h * t + r.uniform(0, 6.28))
for h, a in ((14, .20), (28, .16), (42, .08)): x += a * np.sin(2 * np.pi * 100 * h * t + r.uniform(0, 6.28))   # motor whine, 14 poles
f = np.fft.rfftfreq(n, 1 / SR); s = np.fft.rfft(r.standard_normal(n)); s *= np.exp(-((np.log(np.maximum(f, 1)) - np.log(2600)) / 0.75) ** 2); air = np.fft.irfft(s, n); air /= air.std()
x += air * 0.42 * (1 + 0.45 * np.sin(2 * np.pi * 300 * t)); x = np.tanh(x / np.abs(x).max() * 1.5); x *= 0.85 / np.abs(x).max()
with wave.open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets", "audio", "prop.wav"), "wb") as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x * 32767).astype("<i2").tobytes())
