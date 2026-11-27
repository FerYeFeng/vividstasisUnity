"""Bind the original narrative and Neutron Hexima to the existing scene renderer."""
import json
from author_worldcross import PROJECT, author, guid

if __name__ == "__main__":
    nodes = [dict(name="NarrativeAudio"+str(i), parent="@controller", kind="audio",
                  x=0, y=0, width=0, height=0) for i in range(8)]
    spec = dict(nodes=nodes, bindings=[dict(field="sounds", names=[node["name"] for node in nodes],
                                           component=82, array=True)])
    folder = PROJECT / "Assets/StreamingAssets/Narrative"
    folder.mkdir(exist_ok=True)
    (folder / "layout.json").write_text(json.dumps(spec, indent=2), encoding="utf-8")
    config = dict(firstId=9820000000, script=guid(PROJECT / "Assets/Scripts/OriginalNarrative.cs"),
                  binding="narrative", bindingFields=dict(director="director"), standalone="Narrative")
    report = [author(path, spec, config) for path in sorted((PROJECT / "Assets/Scenes").glob("*.unity"))]
    (PROJECT / "Verification/narrative-authoring.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
    print(json.dumps(report))
