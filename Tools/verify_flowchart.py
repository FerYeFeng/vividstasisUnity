"""Verify imported graph indices and exported art against original file metadata."""
import hashlib
import json
from collections import Counter
from PIL import Image
from import_flowchart import PROJECT, TABLE


def main():
    folder = PROJECT / "Assets/StreamingAssets/Flowchart"
    data = json.loads((folder / "nodes.json").read_text(encoding="utf-8"))
    assert data["sourceSha256"] == hashlib.sha256(TABLE.read_bytes()).hexdigest()
    counts = Counter(node["id"] for node in data["nodes"])
    assert set(counts) == set(range(276))
    assert sorted(index for index, count in counts.items() if count > 1) == [169, 177, 184, 190, 219, 220, 230]
    assert len(data["episodes"]) == 78
    assert len({episode["property"] for episode in data["episodes"]}) == 78
    metadata = json.loads((folder / "sprites.json").read_text(encoding="utf-8"))
    sprites = {sprite["name"]: sprite for sprite in metadata["sprites"]}
    assert sprites["sp_eventnode"]["count"] == 28
    assert sprites["sp_eventline_hud"]["count"] == 10
    assert sprites["sp_nodeinfo"]["count"] == 6
    frames = 0
    for sprite in sprites.values():
        for frame in range(sprite["count"]):
            with Image.open(folder / f"{sprite['name']}_{frame}.png") as image:
                assert image.size == (sprite["width"], sprite["height"]), (sprite["name"], frame)
            frames += 1
    for music in range(1, 6):
        assert (PROJECT / f"Assets/StreamingAssets/OriginalAudio/flowloop_{music}_true.ogg").stat().st_size > 0
    room = json.loads((folder / "room.json").read_text(encoding="utf-8"))
    assert room["name"] == "scene_eventline" and room["creationCode"] == "gml_Room_scene_eventline_Create"
    profile = json.loads((PROJECT / "Assets/StreamingAssets/Profile/profile.json").read_text(encoding="utf-8"))
    assert profile["eventNodeCount"] == len(counts)
    report = dict(nodes=len(counts), rows=len(data["nodes"]), variantIds=sorted(i for i in counts if counts[i] > 1),
                  storyDescriptions=len(data["episodes"]), spriteSets=len(sprites), verifiedFrames=frames,
                  originalTableHashVerified=True, roomMetadataPreserved=True,
                  scope="original data and exported art", launchedGame=False)
    (PROJECT / "Verification/flowchart-data.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
    print(json.dumps(report))


if __name__ == "__main__":
    main()
