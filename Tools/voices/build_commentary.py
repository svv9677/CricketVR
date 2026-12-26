"""The commentator's voice (Commentary, Commentator): every line of Assets/Resources/Commentary/lines.json
as a clip, "<group>_<n>.wav" in Assets/Resources/Sounds/Commentary, line n of its group. The game reads
the same file for its captions, so change a line there and run this again.

Rendered with Kokoro-82M like the players' voices; see build_voices.py for what to install and for the
licence. One voice no player has, at reading pace.
Run from the repo root:
    ESPEAK_DATA_PATH=/opt/homebrew/share/espeak-ng-data <venv>/bin/python Tools/voices/build_commentary.py
"""
import json
import os
import sys

import soundfile as sf

import build_voices as v

LINES = "Assets/Resources/Commentary/lines.json"
OUT = "Assets/Resources/Sounds/Commentary"
LANG, VOICE = "b", "bm_fable"


def main():
    from kokoro import KPipeline
    v.SPEED = 1.05
    os.makedirs(OUT, exist_ok=True)
    pipe = KPipeline(lang_code=LANG, repo_id="hexgrad/Kokoro-82M")
    with open(LINES, encoding="utf-8") as f:
        groups = json.load(f)["groups"]
    for group in groups:
        for n, text in enumerate(group["lines"], 1):
            path = f"{OUT}/{group['name']}_{n}.wav"
            sf.write(path, v.finish(v.render(pipe, VOICE, text)), v.RATE_OUT, subtype="PCM_16")
            print(path, text, flush=True)


if __name__ == "__main__":
    sys.exit(main())
