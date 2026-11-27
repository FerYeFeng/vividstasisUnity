"""Read filter definitions through the original FEDS string pointers."""
import json
import pathlib
import struct

project = pathlib.Path(__file__).resolve().parents[1]
chunks = json.loads(pathlib.Path(
    r"E:\Documents\Codex\2026-10-12\ban\work\chunks.json").read_text())

with pathlib.Path(r"E:\SteamLibrary\steamapps\common\vividstasis\data.win").open("rb") as stream:
    def integer():
        return struct.unpack("<I", stream.read(4))[0]

    def string(pointer):
        stream.seek(pointer - 4)
        return stream.read(integer()).decode("utf-8")

    stream.seek(chunks["FEDS"][0])
    version = integer()
    assert version == 1, version
    pointers = [integer() for _ in range(integer())]
    filters = []
    for pointer in pointers:
        stream.seek(pointer)
        name_pointer, definition_pointer = integer(), integer()
        name = string(name_pointer)
        definition = json.loads(string(definition_pointer))
        assert definition["name"] == name
        parameters = []
        for parameter in definition["parameters"]:
            parameters.append({
                "name": parameter["name"],
                "timeModulated": "convertValueToTimeModulated" in parameter,
                "timeScale": parameter.get("convertValueToTimeModulated", 1),
                "samplerOptions": parameter.get("options", "")
            })
        filters.append({"name": name, "parameters": parameters})

target = project / "Assets/StreamingAssets/OriginalScenes/filters.json"
target.write_text(json.dumps({"filters": filters}, indent=2), encoding="utf-8")
print("Imported", len(filters), "original filter definitions")
