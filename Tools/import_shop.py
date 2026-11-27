"""Import shop definitions from original GML literals without running game code."""
import json
from import_courses import PROJECT, SOURCE, walk, literal
from gml_compile import Parser


def import_data():
    tree = Parser((SOURCE/"gml_GlobalScript_create_store_objects.gml").read_text()).program()
    arrays = {}
    for node in walk(tree):
        if node["op"] == "assign" and node["nodes"][0]["op"] == "member":
            left, right = node["nodes"]
            if left["nodes"][0].get("text") == "global" and right["op"] == "array":
                arrays[left["text"]] = right["nodes"]
    catalog = json.loads((PROJECT/"Assets/StreamingAssets/Library/catalog.json").read_text(encoding="utf-8"))
    selection = json.loads((PROJECT/"Assets/StreamingAssets/Library/selection.json").read_text(encoding="utf-8"))
    by_title = {song["title"]: song for song in catalog["songs"]}
    metadata = {song["id"]: song for song in selection["songs"]}
    songs, outfits = [], []
    for entry in arrays["store_songs"]:
        fields = {field["text"]: field["nodes"][0] for field in entry["nodes"]}
        title = literal(fields["song_name"])
        song = by_title[title]
        requirement = int(fields["unlockreq"]["text"].split("_")[-1]) if "unlockreq" in fields else 0
        songs.append(dict(id=song["id"], originalId=metadata[song["id"]]["originalId"],
                          title=title, cost=int(literal(fields["cost"])), requirement=requirement))
    for entry in arrays["store_outfits"]:
        fields = {field["text"]: field["nodes"][0] for field in entry["nodes"]}
        outfits.append({key: literal(fields[key]) for key in ("title", "key", "cost", "unlock_hint")})
    result = dict(songs=songs, outfits=outfits,
                  source="gml_GlobalScript_create_store_objects.gml")
    folder = PROJECT/"Assets/StreamingAssets/Shop"
    folder.mkdir(exist_ok=True)
    (folder/"shop.json").write_text(json.dumps(result, indent=2), encoding="utf-8")
    print(json.dumps(dict(songs=len(songs), outfits=len(outfits))))
    return result


if __name__ == "__main__":
    import_data()
