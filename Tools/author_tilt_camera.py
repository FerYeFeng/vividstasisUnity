"""Add an editable perspective track camera to each authored gameplay scene."""
import copy
import json
from author_worldcross import PROJECT, parse_blocks, guid, ref, yaml

FIRST = 9810000000


def author(path):
    text = path.read_text(encoding="utf-8")
    blocks = parse_blocks(text)
    existing = {ident: (kind, body) for kind, ident, body in blocks}
    director_guid = guid(PROJECT / "Assets/Scripts/EffectDirector.cs")
    director_id = next(ident for kind, ident, body in blocks if kind == 114 and director_guid in body)
    director = yaml.safe_load(existing[director_id][1])
    source = director["MonoBehaviour"]["sourceCamera"]["fileID"]
    camera = copy.deepcopy(yaml.safe_load(existing[source][1]))
    source_go = camera["Camera"]["m_GameObject"]["fileID"]
    go = copy.deepcopy(yaml.safe_load(existing[source_go][1]))
    transform_id = next(item["component"]["fileID"] for item in go["GameObject"]["m_Component"]
                        if existing[item["component"]["fileID"]][0] in (4, 224))
    transform = copy.deepcopy(yaml.safe_load(existing[transform_id][1]))
    transform_kind = existing[transform_id][0]
    transform_data = next(iter(transform.values()))
    parent_id = transform_data["m_Father"]["fileID"]
    parent = yaml.safe_load(existing[parent_id][1]) if parent_id else None
    transform_data.update(m_GameObject=ref(FIRST), m_Children=[])
    go["GameObject"].update(m_Name="TiltedGameplayPerspectiveCamera",
                            m_Component=[dict(component=ref(FIRST+1)), dict(component=ref(FIRST+2))])
    camera["Camera"].update(m_GameObject=ref(FIRST), orthographic=0, **{"field of view": 50})
    camera["Camera"]["m_Enabled"] = 0
    camera["Camera"]["m_ClearFlags"] = 4
    director["MonoBehaviour"]["tiltedCamera"] = ref(FIRST+2)
    replacements = {director_id: director}
    if parent is not None:
        children = next(iter(parent.values()))["m_Children"]
        children[:] = [item for item in children if item["fileID"] != FIRST+1]
        children.append(ref(FIRST+1))
        replacements[parent_id] = parent
    def emit(kind, ident, data):
        return f"--- !u!{kind} &{ident}\n" + yaml.safe_dump(data, sort_keys=False, allow_unicode=True, width=200)
    output = [text[:text.index("--- !u!")]]
    for kind, ident, body in blocks:
        if FIRST <= ident <= FIRST+2:
            continue
        output.append(emit(kind, ident, replacements[ident]) if ident in replacements
                      else f"--- !u!{kind} &{ident}\n{body}")
    output.extend((emit(1, FIRST, go), emit(transform_kind, FIRST+1, transform), emit(20, FIRST+2, camera)))
    path.write_text("".join(output), encoding="utf-8", newline="\n")
    return dict(scene=path.name, camera=FIRST+2, perspective=True, fieldOfView=50, director=director_id)


if __name__ == "__main__":
    report = [author(path) for path in sorted((PROJECT / "Assets/Scenes").glob("*.unity"))]
    (PROJECT / "Verification/tilted-camera-authoring.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
    print(json.dumps(report))
