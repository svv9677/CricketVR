"""The fielders' calls (FieldingCalls): shouted "Mine!" and "Keeper's!", and the same said calmly
(soft_*), for a ground ball a team-mate close by is also going for.

Made with Chatterbox (Resemble AI, MIT licence, code and weights,
https://github.com/resemble-ai/chatterbox), so the clips can ship in a store release. Chatterbox
puts an inaudible watermark (Perth) in what it makes. Each take copies the voice of one of the
players' lines in Resources/Sounds/Voices (Kokoro-82M, Apache-2.0: see build_voices.py), so no real
person's recording is used and the takes are different men.

A one-word line often comes out wrong, so several seeds are rendered per take; only those a local
Whisper (faster-whisper, MIT) hears as the word and whose length is a shout's are kept, and the
most urgent (highest pitch) of them is written - for a soft take, the calmest (lowest).

Run from the repo root, with a venv outside the repo:
    python3.11 -m venv ~/.cache/cricketvr-tts/venv
    ~/.cache/cricketvr-tts/venv/bin/pip install chatterbox-tts faster-whisper soundfile scipy 'setuptools<81'
    ~/.cache/cricketvr-tts/venv/bin/python Tools/voices/build_calls.py [name prefix]

With a prefix (soft_) only the takes starting with it are made, the others left as they are.
"""
import glob
import os
import re
import sys
import tempfile

import numpy as np
import soundfile as sf
import torch
from chatterbox.tts import ChatterboxTTS
from faster_whisper import WhisperModel
from scipy.signal import butter, resample_poly, sosfilt

OUT = "Assets/Resources/Sounds/Calls"
VOICES = "Assets/Resources/Sounds/Voices"
RATE_OUT = 22050
SEEDS = 14
TARGET_RMS_DB, PEAK_DB = -14.0, -1.0

# name, text, the player voice it copies, the words Whisper may hear, shortest and longest (s)
TAKES = [
    ("mine_1", "Mine!", "v0", ("mine",), 0.25, 0.9),
    ("mine_2", "Mine!", "v2", ("mine",), 0.25, 0.9),
    ("mine_3", "Mine!", "v3", ("mine",), 0.25, 0.9),
    ("mine_4", "Mine!", "v4", ("mine",), 0.25, 0.9),
    ("keeper_1", "Keeper's!", "v4", ("keepers", "keeper"), 0.35, 1.1),
    ("keeper_2", "Keeper's!", "v3", ("keepers", "keeper"), 0.35, 1.1),
    ("soft_mine_1", "Mine.", "v0", ("mine",), 0.25, 0.9),
    ("soft_mine_2", "Mine.", "v2", ("mine",), 0.25, 0.9),
    ("soft_mine_3", "Mine.", "v3", ("mine",), 0.25, 0.9),
    ("soft_keeper_1", "Keeper's.", "v4", ("keepers", "keeper"), 0.35, 1.1),
]


def reference(voice, folder):
    """A few of one player's shouted lines end to end, as the voice to copy."""
    parts, rate = [], 22050
    for group in ("catch", "wicket", "chatter", "stop"):
        for path in sorted(glob.glob(f"{VOICES}/{group}_{voice}_*.wav"))[:3]:
            audio, rate = sf.read(path, dtype="float32")
            parts += [audio, np.zeros(int(0.15 * rate), np.float32)]
    path = os.path.join(folder, f"ref_{voice}.wav")
    sf.write(path, np.concatenate(parts), rate)
    return path


def trim(x, rate, floor_db=-35.0):
    above = np.where(np.abs(x) > np.abs(x).max() * 10 ** (floor_db / 20))[0]
    if len(above) == 0:
        return x
    return x[max(0, above[0] - int(0.01 * rate)): min(len(x), above[-1] + int(0.05 * rate))]


def finish(x, rate):
    x = sosfilt(butter(2, 140, "highpass", fs=rate, output="sos"), x)
    x = trim(x, rate)
    x = resample_poly(x, 147, 160)          # 24000 -> 22050
    x = x * (10 ** (TARGET_RMS_DB / 20) / (np.sqrt(np.mean(x ** 2)) + 1e-9))
    limit = 10 ** (PEAK_DB / 20)
    if np.abs(x).max() > limit:
        x = np.tanh(x / limit) * limit
    up, down = int(0.005 * RATE_OUT), int(0.02 * RATE_OUT)
    x[:up] *= np.linspace(0, 1, up)
    x[-down:] *= np.linspace(1, 0, down)
    return x.astype(np.float32)


def pitch_hz(x, rate):
    """Median fundamental of the voiced frames, by autocorrelation."""
    found, n = [], int(0.04 * rate)
    for i in range(0, len(x) - n, n // 2):
        f = x[i:i + n] - x[i:i + n].mean()
        ac = np.correlate(f, f, "full")[n - 1:]
        lo, hi = rate // 450, rate // 80
        k = lo + int(np.argmax(ac[lo:hi]))
        if ac[0] > 1e-3 and ac[k] > 0.5 * ac[0]:
            found.append(rate / k)
    return float(np.median(found)) if found else 0.0


def main():
    device = "mps" if torch.backends.mps.is_available() else "cpu"
    model = ChatterboxTTS.from_pretrained(device=device)
    whisper = WhisperModel("small.en", device="cpu", compute_type="int8")
    with tempfile.TemporaryDirectory() as folder:
        only = sys.argv[1] if len(sys.argv) > 1 else ""
        for name, text, voice, words, shortest, longest in TAKES:
            if not name.startswith(only):
                continue
            soft = name.startswith("soft_")
            ref, best = reference(voice, folder), None
            for seed in range(SEEDS):
                torch.manual_seed(1000 + seed)
                wav = model.generate(text, audio_prompt_path=ref, exaggeration=0.3 if soft else 1.0,
                                     cfg_weight=0.5 if soft else 0.35, temperature=0.8)
                x = finish(wav.squeeze(0).cpu().numpy(), model.sr)
                seconds = len(x) / RATE_OUT
                if not shortest <= seconds <= longest:
                    continue
                heard = " ".join(s.text for s in whisper.transcribe(
                    resample_poly(x, 320, 441).astype(np.float32), language="en")[0])
                said = re.sub(r"[^a-z ]", "", heard.lower()).split()
                if len(said) != 1 or said[0] not in words:
                    continue
                score = pitch_hz(x, RATE_OUT) * (-1 if soft else 1)
                if best is None or score > best[0]:
                    best = (score, seed, seconds, heard.strip(), x)
            if best is None:
                print(f"{name}: no seed passed")
                continue
            score, seed, seconds, heard, x = best
            sf.write(f"{OUT}/{name}.wav", x, RATE_OUT, subtype="PCM_16")
            print(f"{name}: seed {seed}, {seconds:.2f} s, pitch {abs(score):.0f} Hz, heard {heard!r}, "
                  f"peak {20 * np.log10(np.abs(x).max()):.1f} dB, rms {20 * np.log10(np.sqrt(np.mean(x ** 2))):.1f} dB")


if __name__ == "__main__":
    main()
