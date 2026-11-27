"""Inventory original narrative literals and verify authored Chinese batches."""
import argparse
import hashlib
import json
import sys
from pathlib import Path
from gml_compile import Parser

PROJECT = Path(__file__).resolve().parents[1]
FOLDER = PROJECT / "Assets/StreamingAssets/Story"
SOURCE = Path(r"E:/Documents/Codex/2026-10-12/ban/work/gml-all/CodeEntries")


def extract():
    library = json.loads((FOLDER / "scripts.json").read_text(encoding="utf-8"))
    imported = {script["name"] for script in library["globals"]}

    def walk(node):
        yield node
        for child in node.get("nodes", []):
            yield from walk(child)

    episodes = []
    labels = []
    for path in sorted(SOURCE.glob("gml_GlobalScript_ss_*.gml")):
        name = path.stem.removeprefix("gml_GlobalScript_")
        ast = Parser(path.read_text(encoding="utf-8"), instance_statics=True).program()
        sources = []
        for node in walk(ast):
            children = node.get("nodes", [])
            if node["op"] == "assign" and len(children) == 2 and children[0]["op"] == "member" and \
                    children[0].get("text") in ("location", "date", "time") and children[1]["op"] == "string":
                label = children[1].get("text", "")
                if label and label not in labels:
                    labels.append(label)
            if node["op"] != "call" or len(children) < 2:
                continue
            callee = children[0]
            if callee["op"] != "name" or callee.get("text") not in ("text", "text_pos", "name_set"):
                continue
            for literal in walk(children[1]):
                text = literal.get("text", "")
                if literal["op"] == "string" and text and text not in sources:
                    sources.append(text)
        if not sources:
            continue
        digest = hashlib.sha256(json.dumps(sources, ensure_ascii=False, separators=(",", ":"))
                                .encode("utf-8")).hexdigest()
        episodes.append(dict(episode=name, sourceHash=digest, sources=sources, imported=name in imported))
    episodes.append(dict(episode="narrative_labels", sources=labels, imported=True,
                         sourceHash=hashlib.sha256(json.dumps(labels, ensure_ascii=False, separators=(",", ":"))
                                                  .encode("utf-8")).hexdigest()))
    for path in sorted(SOURCE.glob("gml_GlobalScript_bs_*.gml")):
        name = path.stem.removeprefix("gml_GlobalScript_")
        if name not in imported:
            continue
        ast = Parser(path.read_text(encoding="utf-8"), instance_statics=True).program()
        sources = []
        for node in walk(ast):
            children = node.get("nodes", [])
            if node["op"] == "assign" and len(children) == 2 and \
                    children[0].get("text") == "strings" and children[1]["op"] == "array":
                for literal in walk(children[1]):
                    text = literal.get("text", "")
                    if literal["op"] == "string" and text and text not in sources:
                        sources.append(text)
        if sources:
            episodes.append(dict(episode=name, sources=sources, imported=True,
                sourceHash=hashlib.sha256(json.dumps(sources, ensure_ascii=False, separators=(",", ":"))
                                         .encode("utf-8")).hexdigest()))
    manifest = dict(episodes=episodes)
    (FOLDER / "translation-source.json").write_text(
        json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")
    return episodes


def verify(episodes):
    translations = {}
    japanese = {}
    for entry in json.loads((FOLDER / "localization.json").read_text(encoding="utf-8"))["entries"]:
        if entry.get("zh"):
            translations[entry["source"]] = entry["zh"]
        if entry.get("ja"):
            japanese[entry["source"]] = entry["ja"]
    lookup = {item["episode"]: item for item in episodes}
    for path in sorted((FOLDER / "Translations").glob("*.json")):
        batch = json.loads(path.read_text(encoding="utf-8"))
        original = lookup[batch["episode"]]
        assert original["sourceHash"] == batch["sourceHash"], f"Stale original text: {path}"
        assert len(batch["zh"]) == len(original["sources"]), f"Wrong translation count: {path}"
        for source, translated in zip(original["sources"], batch["zh"], strict=True):
            assert translated.strip(), f"Empty translation: {path}: {source}"
            if source in translations:
                assert translations[source] == translated, f"Conflicting translation: {path}: {source}"
            translations[source] = translated
        if batch.get("ja") is not None:
            assert len(batch["ja"]) == len(original["sources"]), f"Wrong Japanese count: {path}"
            for source, translated in zip(original["sources"], batch["ja"], strict=True):
                assert translated.strip(), f"Empty Japanese translation: {path}: {source}"
                if source in japanese:
                    assert japanese[source] == translated, f"Conflicting Japanese translation: {path}: {source}"
                japanese[source] = translated
    for entry in json.loads((FOLDER / "localization-supplement.json").read_text(encoding="utf-8"))["entries"]:
        translations.setdefault(entry["source"], entry["zh"])
        japanese.setdefault(entry["source"], entry["ja"])
    rows = [dict(episode=item["episode"], imported=item["imported"], total=len(item["sources"]),
                 translated=sum(source in translations for source in item["sources"]),
                 japaneseTranslated=sum(source in japanese for source in item["sources"]),
                 japaneseMissing=[source for source in item["sources"] if source not in japanese],
                 missing=[source for source in item["sources"] if source not in translations])
            for item in episodes]
    report = dict(uniqueTotal=len({source for item in episodes for source in item["sources"]}),
                  uniqueTranslated=len({source for item in episodes for source in item["sources"]
                                        if source in translations}),
                  uniqueJapaneseTranslated=len({source for item in episodes for source in item["sources"]
                                                 if source in japanese}), episodes=rows)
    (PROJECT / "Verification/narrative-translation-coverage.json").write_text(
        json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8")
    print(f"Chinese: {report['uniqueTranslated']}/{report['uniqueTotal']} unique narrative literals.")
    return report


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser()
    parser.add_argument("--show", nargs="*", default=[])
    args = parser.parse_args()
    episodes = extract()
    verify(episodes)
    for item in episodes:
        if item["episode"] in args.show:
            print(item["episode"], item["sourceHash"], len(item["sources"]))
            for index, source in enumerate(item["sources"]):
                print(f"{index}: {source}")
