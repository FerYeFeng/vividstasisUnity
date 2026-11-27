"""Check FMOD original-audio call sites and serialized AudioClip assets offline."""
import json
import pathlib
import re

project = pathlib.Path(__file__).resolve().parents[1]
audio = project/"Assets/StreamingAssets/OriginalAudio"
required = {"sfx_count"+str(index) for index in range(1,4)}
required.add("arcade_results_loop")
calls = {}
for path in (project/"Assets/Scripts").glob("*.cs"):
    names = set(re.findall(r'(?:PlayOriginal|FmodAudio\.Original)\(\s*"([^"]+)"', path.read_text(encoding="utf-8")))
    # This prefix is expanded by the countdown callback above.
    names.discard("sfx_count")
    if path.name == "OriginalShop.cs":
        names.update(re.findall(r'\bSound\(\s*"([^"]+)"',path.read_text(encoding="utf-8")))
        names.discard("weh")
        names.update("weh"+str(index) for index in range(1,5))
    required.update(names)
    if names:
        calls[path.name] = sorted(names)
scene_text = "\n".join(path.read_text(encoding="utf-8") for path in (project/"Assets/Scenes").glob("*.unity"))
serialized = []
for path in (project/"Assets/Original").rglob("*.ogg"):
    meta = pathlib.Path(str(path)+".meta")
    if not meta.exists():
        continue
    guid = re.search(r"^guid: (\w+)",meta.read_text(),re.M)[1]
    if guid in scene_text:
        serialized.append(path.stem)
        required.add(path.stem)
missing = sorted(name for name in required if not (audio/(name+".ogg")).is_file())
assert not missing, "Missing FMOD original audio: " + ", ".join(missing)
empty = sorted(name for name in required if (audio/(name+".ogg")).stat().st_size == 0)
assert not empty, "Empty original audio: " + ", ".join(empty)
report = dict(required=sorted(required), callSites=calls, serializedClips=sorted(set(serialized)),
              installed=len(list(audio.glob("*.ogg"))), missing=missing, launchedGame=False)
(project/"Verification/original-audio-references.json").write_text(json.dumps(report,indent=2),encoding="utf-8")
print(json.dumps(dict(required=len(required),installed=report["installed"],missing=missing)))
