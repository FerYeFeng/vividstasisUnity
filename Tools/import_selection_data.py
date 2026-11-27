"""Import source-defined song packs and checksum-verified original chart stats."""
import configparser
import hashlib
import json
import math
import pathlib

from gml_compile import Parser
from import_library import Reader, read_catalog, backstage_overrides


def walk(node):
    yield node
    for child in node.get("nodes", []):
        yield from walk(child)


def literal(node):
    kind = node["op"]
    if kind == "number":
        return node.get("number", 0)
    if kind in ("string", "name"):
        return node["text"]
    if kind == "array":
        return [literal(child) for child in node.get("nodes", [])]
    if kind == "struct":
        return {child["text"]: literal(child["nodes"][0]) for child in node.get("nodes", [])}
    if kind == "member" and node["text"].startswith("Value_"):
        return int(node["text"][6:])
    if kind == "unary" and node["text"] == "-":
        return -literal(node["nodes"][0])
    raise ValueError("Non-literal metadata: " + kind)


def declaration(path, name):
    for node in walk(Parser(path.read_text(encoding="utf-8")).program()):
        if node["op"] == "declare" and node["text"] == name:
            return literal(node["nodes"][0])
        if node["op"] == "assign":
            target = node["nodes"][0]
            if target.get("text") == name:
                return literal(node["nodes"][1])
    raise ValueError("Missing source declaration: " + name)


def ini(path, section):
    parser = configparser.ConfigParser(interpolation=None)
    parser.optionxform = str
    parser.read(path, encoding="utf-8-sig")
    return {key: value.strip('"') for key, value in parser.items(section)} if parser.has_section(section) else {}


STAT_KEYS = ("normalNotes", "holdNotes", "bumpers", "holdPieces", "noteCount",
             "multiNoteCount", "averageDensity", "peakDensity", "jackStat", "chainStat")


def calculate_stats(path, duration):
    # Port of SongData and parseSongDataFromBinary, retaining file note order.
    reader = Reader(path.read_bytes())
    if reader.take(6) != b"VSC\x01\x00\xc0":
        raise ValueError("Unsupported chart: " + str(path))
    notes = []
    while (flag := reader.byte()) != 0xC1:
        if flag != 0xA0:
            raise ValueError("Missing note header")
        note = dict(kind=0, lane=0, time=0, extra={})
        while (flag := reader.byte()) != 0xA1:
            if flag == 0xA2:
                note["kind"] = reader.byte()
            elif flag == 0xA3:
                note["lane"] = reader.byte()
            elif flag == 0xA4:
                note["time"] = reader.number("f")
            elif flag == 0xA6:
                while (kind := reader.byte()) != 0xA7:
                    key = reader.byte()
                    note["extra"][key] = reader.number({0xB0: "B", 0xB1: "b", 0xB2: "I",
                        0xB3: "i", 0xB6: "f"}[kind])
            else:
                raise ValueError("Unknown note field: " + str(flag))
        notes.append(note)
    values = dict.fromkeys(STAT_KEYS, 0)
    buckets = [0.0] * int(duration)
    timings, all_notes = set(), []
    milliseconds_per_note = 1
    for note in notes:
        kind, lane, time = note["kind"], note["lane"], note["time"]
        density = 0
        if kind in (0, 6):
            values["normalNotes"] += 1
            values["noteCount"] += 1
            density = 1 - (0.2 if format(time, ".2f") in timings else 0)
            all_notes.append((lane, time))
        elif kind in (1, 7, 8):
            values["bumpers"] += 1
            values["noteCount"] += 1
            density = .75
            all_notes.append((lane + 4, time))
        elif kind == 2:
            values["holdNotes"] += 1
            parts = math.floor(max(0, note["extra"][1] - time - 150) / milliseconds_per_note)
            values["holdPieces"] += parts
            values["noteCount"] += 2 + parts
            density = .85
            all_notes.append((lane, time))
        elif kind == 3 and note["extra"].get(1, 0) != 0:
            milliseconds_per_note = 60000 / note["extra"][1]
        if density:
            key = format(time, ".2f")
            if key in timings:
                values["multiNoteCount"] += 1
            timings.add(key)
            index = math.floor(time / 1000)
            if index >= 0:
                for bucket in range(index, min(index + 4, len(buckets))):
                    buckets[bucket] += density
    for current, following in zip(all_notes, all_notes[1:]):
        lane, time = current
        next_lane, next_time = following
        if lane < 4 and lane == next_lane:
            values["jackStat"] += max(0, 1000 - (next_time - time))
        if (lane in (0, 1) and next_lane == 4) or (lane in (2, 3) and next_lane == 6):
            values["chainStat"] += max(0, 1000 - (next_time - time))
    values["averageDensity"] = sum(buckets) / len(buckets) if buckets else 0
    values["peakDensity"] = max(buckets, default=0)
    return values


def main():
    project = pathlib.Path(__file__).resolve().parents[1]
    source = pathlib.Path(r"E:\SteamLibrary\steamapps\common\vividstasis")
    gml = pathlib.Path(r"E:\Documents\Codex\2026-10-12\ban\work\gml-all\CodeEntries")
    output = project / "Assets/StreamingAssets/Library"
    catalog = json.loads((output / "catalog.json").read_text(encoding="utf-8"))
    original = read_catalog(source / "song_information.bin")
    by_number = {record["song_id"]: record for record in original}
    by_id = {record["chart_id"]: record for record in original}
    available = {song["id"]: song for song in catalog["songs"]}
    overrides = backstage_overrides()
    artists = {}
    for line in (source / "artists.vsd").read_text(encoding="utf-8-sig").splitlines():
        if ":" in line:
            key, value = line.split(":", 1)
            artists[key] = value.split(";")
    metadata = []
    statistics = []
    missing_stats = []
    recomputed = []
    cache_differences = []
    for song in catalog["songs"]:
        record = by_id[song["id"]]
        number = record["song_id"]
        metadata.append(dict(id=song["id"], originalId=number, version=record["version"],
            title=record["name"], artists=artists.get(str(number), [record["artist"]]),
            encoreArtists=artists.get(str(number) + "B", overrides.get(number, {}).get(
                "sort_artists", artists.get(str(number), [record["artist"]]))),
            backstage=number in overrides and not overrides[number].get("hide_backstage", False),
            original=bool(record.get("is_original", False))))
        for chart in song["charts"]:
            path = source / chart["file"]
            raw = ini(path.with_suffix(".stats"), "stats")
            digest = hashlib.sha1(path.read_bytes()).hexdigest()
            calculated = calculate_stats(path, chart.get("duration") or song["duration"])
            if raw.get("checksum") != digest:
                missing_stats.append(chart["file"])
                raw = calculated
                recomputed.append(chart["file"])
            else:
                for key in STAT_KEYS:
                    if abs(float(raw.get(key, 0)) - calculated[key]) > .0001:
                        cache_differences.append(dict(file=chart["file"], key=key,
                            cached=float(raw.get(key, 0)), calculated=calculated[key]))
            mods = ini(path.with_suffix(".vmv"), "mods")
            statistics.append(dict(file=chart["file"], checksum=digest,
                values=[float(raw.get(key, 0)) for key in STAT_KEYS],
                weight=float(mods.get("weight", 0))))
    packs = declaration(gml / "gml_GlobalScript_create_song_packs.gml", "packs")
    store = declaration(gml / "gml_GlobalScript_create_store_objects.gml", "store_songs")
    title_ids = {song["name"]: song["song_id"] for song in original}
    packs["single"]["songs"] = [title_ids[item["song_name"]] for item in store if item["song_name"] in title_ids]
    chapters = ["ch1", "ch2", "ch3", "ch4", "ch5", "ch6", "ch7"]
    packs["mainstory"]["songs"] = [number for key in chapters for number in packs[key]["songs"]]
    packs["cha"]["name"] = "Chapter Alpha / NEUTRON:HEXIMA"
    packs["cha"]["description"] = "Songs from Ch. Alpha + N:H"
    order = ["mainstory"] + chapters + ["cha", "single", "collaboration", "srshowdown"]
    records = []
    all_ids = []
    for key in order:
        pack = packs[key]
        ids = [by_number[int(number)]["chart_id"] for number in pack["songs"]
               if int(number) in by_number and by_number[int(number)]["chart_id"] in available]
        records.append(dict(id=key, name=pack["name"], songs=ids, color1=pack["color1"],
            color2=pack["color2"], description=pack.get("description", "")))
        all_ids.extend(song_id for song_id in ids if song_id not in all_ids)
    records.extend([
        dict(id="all", name="All Songs", songs=all_ids, color1=16777215, color2=16777215,
             description="Every song in the game."),
        dict(id="favourites", name="Favorites", songs=[], color1=16724480, color2=16711935,
             description="Songs marked as favorites.")])
    designers = {song["chart_id"]: song.get("jacket_artist", "") for song in original}
    for song in metadata:
        song["jacketDesigner"] = designers.get(song["id"], "")
    data = dict(packs=records, songs=metadata, stats=statistics)
    (output / "selection.json").write_text(json.dumps(data, ensure_ascii=False, indent=2), encoding="utf-8")
    report = dict(packs=len(records), songs=len(metadata), verifiedStats=len(statistics) - len(recomputed),
                  invalidOrMissingStats=missing_stats,
                  recalculatedStats=len(recomputed), cacheDifferences=cache_differences,
                  ungroupedSongs=sorted(set(available) - set(all_ids)))
    (project / "Verification/selection-import.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
    print(json.dumps(dict(packs=len(records), songs=len(metadata), stats=len(statistics),
        verifiedCaches=len(statistics) - len(recomputed), recomputed=len(recomputed),
        differingCacheFields=len(cache_differences))))


if __name__ == "__main__":
    main()
