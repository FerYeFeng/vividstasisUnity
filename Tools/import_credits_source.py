"""Compile original credit-list construction without rewriting its content or gates."""
import json
import pathlib
from gml_compile import Parser

project = pathlib.Path(__file__).resolve().parents[1]
source = pathlib.Path(r"E:\Documents\Codex\2026-10-12\ban\work\gml-all\CodeEntries")
flat = []


def flatten(node):
    index = len(flat)
    item = {key: value for key, value in node.items() if key != "nodes"}
    flat.append(item)
    item["children"] = [flatten(child) for child in node.get("nodes", [])]
    return index


scripts = []
for name in ["make_credits", "get_ver_num"]:
    root = flatten(Parser((source / f"gml_GlobalScript_{name}.gml").read_text(encoding="utf-8")).program())
    scripts.append(dict(name=name, root=root))
(project / "Assets/StreamingAssets/OriginalScenes/credits-scripts.json").write_text(
    json.dumps(dict(objects=[], nodes=flat, globals=scripts), ensure_ascii=False), encoding="utf-8")
print(f"Compiled original credits construction: {len(flat)} AST nodes.")
