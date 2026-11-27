"""Import local installed vivid/stasis charts, metadata and embedded music."""
import argparse
import json
import pathlib
import shutil
import struct
from gml_compile import Parser


def backstage_overrides():
    source = pathlib.Path(r"E:\Documents\Codex\2026-10-12\ban\work\gml-all\CodeEntries")
    ast = Parser((source / "gml_GlobalScript_create_song_backstages.gml").read_text()).program()
    def literal(node):
        op = node["op"]
        if op == "number":
            return node.get("number", 0)
        if op in ("string", "name"):
            return node["text"]
        if op == "struct":
            return {n["text"]: literal(n["nodes"][0]) for n in node["nodes"]}
        if op == "array":
            return [literal(n) for n in node["nodes"]]
        raise ValueError("Unexpected backstage metadata: " + op)
    def find(node):
        if node["op"] == "declare" and node["text"] == "backstages":
            return literal(node["nodes"][0])
        for child in node.get("nodes", []):
            result = find(child)
            if result is not None:
                return result
    return {int(r["song_id"]): r for r in find(ast)}


class Reader:
    def __init__(self, data):
        self.data, self.pos = data, 0

    def take(self, n):
        value = self.data[self.pos:self.pos + n]
        if len(value) != n:
            raise ValueError("Truncated data")
        self.pos += n
        return value

    def byte(self):
        return self.take(1)[0]

    def string(self):
        end = self.data.index(0, self.pos)
        value = self.data[self.pos:end].decode("utf-8")
        self.pos = end + 1
        return value

    def number(self, fmt):
        return struct.unpack("<" + fmt, self.take(struct.calcsize("<" + fmt)))[0]


def read_catalog(path):
    r = Reader(path.read_bytes())
    if r.take(5) != b"VSD\x01\x00":
        raise ValueError("Unsupported song metadata")
    fields = ["song_id", "name", "formatted_name", "artist", "chart_id",
              "bpm_display", "version", "has_encore", "is_original",
              "jacket_artist", "is_published"]
    songs = []
    while r.byte() == 0xA0:
        song, diffs = {}, []
        while True:
            tag = r.byte()
            if tag == 0xA1:
                break
            if tag == 0xA2:
                datatype, key = r.byte(), r.byte()
                if datatype == 0xB8:
                    value = r.string()
                elif datatype == 0xB2:
                    value = r.number("I")
                elif datatype == 0xB7:
                    value = bool(r.byte())
                else:
                    raise ValueError(f"Unsupported metadata type {datatype}")
                song[fields[key]] = value
            elif tag == 0xC0:
                label, constant, designer = r.string(), r.number("f"), r.string()
                diffs.append({"level": label, "constant": constant, "designer": designer})
            else:
                raise ValueError(f"Unknown metadata tag {tag}")
        song["diffs"] = diffs
        songs.append(song)
    return songs


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--source", default=r"E:\SteamLibrary\steamapps\common\vividstasis")
    ap.add_argument("--project", default=str(pathlib.Path(__file__).resolve().parents[1]))
    ap.add_argument("--content-variants", action="store_true")
    args = ap.parse_args()
    source = pathlib.Path(args.source)
    library = pathlib.Path(args.project) / "Assets/StreamingAssets/Library"
    for folder in ("Audio", "Charts", "Art"):
        (library / folder).mkdir(parents=True, exist_ok=True)
    songs = read_catalog(source / "song_information.bin")
    backstages = backstage_overrides()
    sound_entries = {}
    with (source / "data.win").open("rb") as f:
        if f.read(4) != b"FORM":
            raise ValueError("Not a GameMaker resource")
        f.read(4)
        chunks, pos = {}, 8
        while pos < (source / "data.win").stat().st_size:
            f.seek(pos)
            tag, size = struct.unpack("<4sI", f.read(8))
            chunks[tag.decode()] = pos + 8
            pos += 8 + size

        def pointers(tag):
            f.seek(chunks[tag])
            count = struct.unpack("<I", f.read(4))[0]
            return struct.unpack("<" + "I" * count, f.read(4 * count))

        audio_ptrs = {0: pointers("AUDO")}
        group_names = {}
        for group, ptr in enumerate(pointers("AGRP")):
            f.seek(ptr)
            nameptr = struct.unpack("<I", f.read(4))[0]
            f.seek(nameptr)
            group_names[group] = f.read(300).split(b"\0")[0].decode("utf-8")
        group_files = {0: f}
        for group, name in group_names.items():
            file = source / (name + ".dat")
            if group == 0 or not file.exists():
                continue
            g = file.open("rb")
            if g.read(4) != b"FORM":
                raise ValueError("Invalid external audio group")
            g.seek(8)
            if g.read(4) != b"AUDO":
                raise ValueError("External group has no audio")
            g.read(4)
            count = struct.unpack("<I", g.read(4))[0]
            audio_ptrs[group] = struct.unpack("<" + "I" * count, g.read(count * 4))
            group_files[group] = g
        for ptr in pointers("SOND"):
            f.seek(ptr)
            raw = f.read(40)
            nameptr, = struct.unpack_from("<I", raw)
            f.seek(nameptr)
            name = f.read(300).split(b"\0")[0].decode("utf-8")
            group, index, duration = struct.unpack_from("<IIf", raw, 28)
            if group in audio_ptrs and index < len(audio_ptrs[group]):
                sound_entries[name] = (group_files[group], audio_ptrs[group][index], duration)

        def extract(name, target):
            if name not in sound_entries:
                return None
            audio_file, ptr, duration = sound_entries[name]
            audio_file.seek(ptr)
            count = struct.unpack("<I", audio_file.read(4))[0]
            data = audio_file.read(count)
            if not data.startswith((b"OggS", b"RIFF")):
                raise ValueError(f"Unsupported audio {name}")
            suffix = ".ogg" if data.startswith(b"OggS") else ".wav"
            target = target.with_suffix(suffix)
            target.write_bytes(data)
            return str(target.relative_to(library)).replace("\\", "/"), duration

        if args.content_variants:
            originals = []
            for chart in sorted((source / "Charts").rglob("*.vsb")):
                relative = chart.relative_to(source)
                target = library / relative
                target.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(chart, target)
                originals.append(relative.as_posix())
            original_audio = []
            for name in sorted(sound_entries):
                if not name.startswith("music_chart_"):
                    continue
                target = library / "Audio/Original" / name
                target.parent.mkdir(parents=True, exist_ok=True)
                audio = extract(name, target)
                original_audio.append(dict(name=name, file=audio[0], duration=audio[1]))
            (library / "original-content.json").write_text(json.dumps(
                dict(charts=originals, audio=original_audio), ensure_ascii=False, indent=2), encoding="utf-8")
            for group, audio_file in group_files.items():
                if group != 0:
                    audio_file.close()
            print(f"Imported {len(originals)} original chart variants and {len(original_audio)} original song audio files.")
            return

        entries, missing = [], []
        difficulty_names = ["OPENING", "MIDDLE", "FINALE", "ENCORE"]
        for song in songs:
            songid = song["chart_id"]
            charts = []
            for i, diff in enumerate(song["diffs"]):
                if i >= len(difficulty_names):
                    break
                difficulty = difficulty_names[i]
                chart = source / "Charts" / songid / (difficulty + ".vsb")
                if not chart.exists() or diff["constant"] <= 0:
                    continue
                target = library / "Charts" / songid / chart.name
                target.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(chart, target)
                charts.append(dict(diff, difficulty=difficulty,
                                   file=f"Charts/{songid}/{chart.name}"))
            if not charts:
                continue
            audio = extract("music_chart_" + songid, library / "Audio" / songid)
            if audio is None:
                missing.append(songid)
                continue
            preview = extract("preview_" + songid, library / "Audio" / (songid + "_preview"))
            entry = {
                "id": songid, "title": song["name"].replace("#", " "),
                "artist": song["artist"], "bpm": song["bpm_display"],
                "audio": audio[0], "duration": audio[1],
                "preview": preview[0] if preview else audio[0],
                "art": "Art/" + songid + ".png", "charts": charts
            }
            override = backstages.get(song["song_id"])
            encore = next((c for c in charts if c["difficulty"] == "ENCORE"), None)
            if override and encore:
                for src, dst in (("name", "title"), ("artist", "artist"), ("bpm_display", "bpm")):
                    if src in override:
                        encore[dst] = override[src]
                if "audio_id" in override:
                    audio_enc = extract(override["audio_id"], library / "Audio" / (songid + "_encore"))
                    if audio_enc:
                        encore["audio"], encore["duration"] = audio_enc
                if "preview_id" in override:
                    preview_enc = extract(override["preview_id"], library / "Audio" / (songid + "_encore_preview"))
                    if preview_enc:
                        encore["preview"] = preview_enc[0]
                if "jacket" in override:
                    sprite_file = pathlib.Path(args.project) / "Assets/Original" / (override["jacket"] + "_0.png")
                    encore["art"] = "Art/" + songid + "_encore.png"
                    if sprite_file.exists():
                        shutil.copy2(sprite_file, library / encore["art"])
                    else:
                        raise ValueError("Missing original backstage jacket: " + str(sprite_file))
            entries.append(entry)
        hit = extract("critical", library / "Audio" / "_hit")
        sounds = []
        for name in ("snd_timeshutdown", "snd_times_startup"):
            result = extract(name, library / "Audio" / name)
            if result:
                sounds.append(dict(name=name, file=result[0]))
        for group, file in group_files.items():
            if group != 0:
                file.close()
    entries.sort(key=lambda s: s["title"].casefold())
    catalog = {"songs": entries, "hitSound": hit[0] if hit else "", "sounds": sounds}
    (library / "catalog.json").write_text(json.dumps(catalog, ensure_ascii=False, indent=2), encoding="utf-8")
    report = {"songs": len(entries), "charts": sum(len(s["charts"]) for s in entries),
              "missingAudio": missing, "source": str(source)}
    (library / "import-report.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
    print(json.dumps(report, ensure_ascii=False))


if __name__ == "__main__":
    main()
