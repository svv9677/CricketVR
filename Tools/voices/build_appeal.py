"""The fielders' appeal (Appeal.cs): "Howzaaat!", five men, one clip each, shouted from their own places
on the field.

Synthesised from nothing but arithmetic - a voice's harmonics shaped by the mouth's resonances (the
formants) as they move through how-z-a-t - so there is no recording and no licence. Only Python's own
library is needed. A better take can be made with the voice tool (build_calls.py) and dropped in under
the same names.

Run from the repo root:  python3 Tools/voices/build_appeal.py [out folder]
"""
import math
import random
import struct
import sys
import wave

RATE = 22050
OUT = sys.argv[1] if len(sys.argv) > 1 else "Assets/Resources/Sounds/Voices"
PEAK = 10 ** (-1.0 / 20)

# Time (share of the word), voiced level, breath level, and the formants F1..F4 (Hz) at each moment.
WORD = [
    (0.00, 0.0, 0.5, (760, 1250, 2500, 3500)),   # h
    (0.06, 0.8, 0.2, (780, 1250, 2500, 3500)),   # ow
    (0.17, 1.0, 0.0, (700, 1080, 2450, 3450)),
    (0.27, 0.7, 0.0, (430, 920, 2350, 3400)),
    (0.31, 0.3, 0.9, (290, 1500, 2500, 3500)),   # z
    (0.36, 0.3, 0.9, (300, 1650, 2550, 3500)),
    (0.41, 1.0, 0.1, (720, 1650, 2550, 3550)),   # a
    (0.60, 1.0, 0.0, (830, 1600, 2500, 3550)),
    (0.88, 0.8, 0.0, (800, 1580, 2480, 3500)),
    (0.93, 0.0, 0.0, (500, 1750, 2600, 3500)),   # t, closed
    (0.96, 0.0, 0.0, (500, 1800, 2700, 3600)),
    (0.965, 0.0, 1.0, (500, 1800, 2700, 3600)),  # and let go
    (1.00, 0.0, 0.0, (500, 1800, 2700, 3600)),
]
WIDTHS = (110, 130, 190, 260)
GAINS = (1.0, 0.75, 0.45, 0.25)

# name, how high he shouts (Hz, the peak), his size (formant scale), seconds, seed
MEN = [
    ("appeal_1", 300, 1.00, 1.05, 11),
    ("appeal_2", 265, 0.95, 1.20, 12),
    ("appeal_3", 335, 1.05, 0.95, 13),
    ("appeal_4", 285, 0.98, 1.30, 14),
    ("appeal_5", 360, 1.08, 1.10, 15),
]


def at(share):
    for (t0, v0, b0, f0), (t1, v1, b1, f1) in zip(WORD, WORD[1:]):
        if share <= t1:
            k = (share - t0) / (t1 - t0)
            k = k * k * (3 - 2 * k)
            return v0 + (v1 - v0) * k, b0 + (b1 - b0) * k, [a + (b - a) * k for a, b in zip(f0, f1)]
    return 0.0, 0.0, list(WORD[-1][3])


def pitch(share, top):
    """Up into the second syllable, held, and falling away."""
    if share < 0.3:
        return top * (0.68 + 0.1 * share / 0.3)
    if share < 0.5:
        k = (share - 0.3) / 0.2
        return top * (0.78 + 0.22 * k * k * (3 - 2 * k))
    return top * (1.0 - 0.2 * ((share - 0.5) / 0.5) ** 1.6)


def mouth(f, formants):
    return sum(g / (1 + ((f - c) / w) ** 2) for g, c, w in zip(GAINS, formants, WIDTHS))


def man(top, size, seconds, seed):
    rng = random.Random(seed)
    n, phase, wobble = int(seconds * RATE), 0.0, 0.0
    out, b1, b2, harmonics = [], 0.0, 0.0, []
    for i in range(n):
        share = i / n
        if i % 64 == 0:   # the mouth moves slowly: worked out 340 times a second
            voiced, breath, formants = at(share)
            formants = [f * size for f in formants]
            wobble = wobble * 0.9 + rng.gauss(0, 0.004)
            f0 = pitch(share, top) * (1 + wobble + 0.012 * math.sin(2 * math.pi * 5.6 * i / RATE))
            harmonics = [(k, mouth(k * f0, formants) / k ** 0.35) for k in range(1, int(7000 / f0))]
            rough = 1 + rng.gauss(0, 0.08)
        phase += 2 * math.pi * f0 / RATE
        y = voiced * rough * sum(a * math.sin(k * phase) for k, a in harmonics)
        # Breath: noise about 4.5 kHz (s and t live there).
        x = rng.gauss(0, 1)
        r, w = 0.86, 2 * math.pi * 4500 / RATE
        b0 = x + 2 * r * math.cos(w) * b1 - r * r * b2
        b1, b2 = b0, b1
        out.append(math.tanh(1.1 * y) + 0.07 * breath * b0)
    # Out of doors: one late, dull echo off the stands.
    delay, dull = int(0.19 * RATE), 0.0
    out += [0.0] * int(0.35 * RATE)
    dry = list(out)
    for i in range(delay, len(out)):
        dull += 0.25 * (dry[i - delay] - dull)
        out[i] += 0.16 * dull
    top_level = max(abs(v) for v in out)
    return [v / top_level * PEAK for v in out]


def main():
    for name, top, size, seconds, seed in MEN:
        x = man(top, size, seconds, seed)
        with wave.open(f"{OUT}/{name}.wav", "wb") as w:
            w.setnchannels(1)
            w.setsampwidth(2)
            w.setframerate(RATE)
            w.writeframes(b"".join(struct.pack("<h", int(v * 32767)) for v in x))
        rms = math.sqrt(sum(v * v for v in x) / len(x))
        print(f"{name}: {len(x) / RATE:.2f} s, rms {20 * math.log10(rms):.1f} dB")


if __name__ == "__main__":
    main()
