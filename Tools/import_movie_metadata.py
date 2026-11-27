"""Record the installed movies' timing for deterministic script tests."""
import json
import pathlib
import shutil
import subprocess

project = pathlib.Path(__file__).resolve().parents[1]
probe = shutil.which("ffprobe")
rows = []
for path in sorted((project / "Assets/StreamingAssets/MOVIE").glob("*.mp4")):
    data = json.loads(subprocess.check_output([
        probe, "-v", "error", "-show_entries", "format=duration",
        "-of", "json", str(path)], encoding="utf-8"))
    rows.append(path.name + "\t" + data["format"]["duration"])
(project / "Verification/movie-durations.tsv").write_text("\n".join(rows), encoding="utf-8")
print("Recorded", len(rows), "original movie durations.")
