"""Bind existing authored result widgets and original Soundscan frames, without rebuilding scenes."""
import json
from author_results import PROJECT, CONTROLLER
from author_worldcross import parse_blocks, ref, guid, yaml

if hasattr(yaml, "CSafeLoader"):
    yaml.safe_load = lambda value: yaml.load(value, Loader=yaml.CSafeLoader)
    yaml.safe_dump = lambda value, **kw: yaml.dump(value, Dumper=yaml.CSafeDumper, **kw)


def augment():
    layout_path = PROJECT / "Assets/StreamingAssets/Results/layout.json"
    layout = json.loads(layout_path.read_text(encoding="utf-8"))
    if not any(binding["field"] == "earningWindow" for binding in layout["bindings"]):
        layout["bindings"].append(dict(field="earningWindow", names=["ResultEarningWindow"], component="raw", array=False))
    layout_path.write_text(json.dumps(layout, ensure_ascii=False, indent=2), encoding="utf-8")
    for path in sorted((PROJECT / "Assets/Scenes").glob("*.unity")):
        original = path.read_text(encoding="utf-8")
        blocks = parse_blocks(original)
        earning_go = next(yaml.safe_load(body)["GameObject"] for kind, _, body in blocks
                          if kind == 1 and "m_Name: ResultEarningWindow\n" in body)
        earning_ids = {component["component"]["fileID"] for component in earning_go["m_Component"]}
        earning_id = next(ident for kind, ident, _ in blocks if kind == 114 and ident in earning_ids)
        changes = {}
        for kind, ident, body in blocks:
            if kind == 114 and CONTROLLER in body:
                data = yaml.safe_load(body)
                data["MonoBehaviour"]["earningWindow"] = ref(earning_id)
                data["MonoBehaviour"]["earningFrames"] = [ref(2800000, guid(PROJECT /
                    f"Assets/Original/Results/sp_2023res_earningwindow_{frame}.png")) for frame in range(3)]
                changes[ident] = yaml.safe_dump(data, sort_keys=False, width=200)
        path.write_text(original[:original.index("--- !u!")] + "".join(
            f"--- !u!{kind} &{ident}\n" + changes.get(ident, body) for kind, ident, body in blocks), encoding="utf-8")
    print("Bound original Soundscan result earning frames in all eight scenes.")


if __name__ == "__main__":
    augment()
