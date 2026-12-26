# The commentator's voice: where it comes from

Built by `Tools/voices/build_commentary.py` (2026-12-25); played by `Commentator`.

Every clip is spoken by **Kokoro-82M** (https://huggingface.co/hexgrad/Kokoro-82M), voice `bm_fable`
(British male), which no player has. Its weights and voices are released under **Apache-2.0**, like the
players' voices (`../Voices/SOURCES.md`). No recording of a real person is used.

`<group>_<n>.wav` is line n of a group in `Assets/Resources/Commentary/lines.json`, which the captions
read too: change a line there and render it again, or the voice and the caption will differ.

**Not auditioned by a person yet**: levels and lengths are checked, how it sounds is not.
