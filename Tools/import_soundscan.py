"""Import Soundscan constructors and challenge definitions from original GML."""
import json
from import_courses import PROJECT, SOURCE, walk, literal
from import_profile import assignments
from gml_compile import Parser


def value(node):
    if node["op"] == "member" and node["nodes"][0].get("text") == "UnknownEnum":
        return int(node["text"].removeprefix("Value_"))
    if node["op"] == "struct":
        return {field["text"]: value(field["nodes"][0]) for field in node.get("nodes", [])}
    return literal(node)


def constructor(node, name):
    assert node["op"] == "new", node
    call = node["nodes"][0]
    assert call["op"] == "call" and call["nodes"][0]["text"] == name, call
    return call["nodes"][1:]


def import_data():
    definitions = assignments("gml_GlobalScript_create_soundscan_maps.gml")
    maps = []
    for index, node in enumerate(definitions["soundscan_maps"]["nodes"]):
        args = constructor(node, "ss_map")
        rewards, gates = [], []
        for entry in args[1]["nodes"]:
            requirement, kind, detail = constructor(entry, "ss_reward")
            detail_value = value(detail)
            rewards.append(dict(requirement=int(value(requirement)), type=value(kind),
                                amount=detail_value if isinstance(detail_value, (int, float)) else 0,
                                key=detail_value if isinstance(detail_value, str) else ""))
        for entry in args[2].get("nodes", []):
            requirement, song, requirements, cost = constructor(entry, "ss_gate")
            req = value(requirements)
            assert set(req) <= {"grade", "difficulty", "decrypt"}, req
            bypassable = not (cost["op"] == "name" and cost["text"] == "infinity")
            gates.append(dict(requirement=int(value(requirement)), song=int(value(song)),
                              grade=req.get("grade", -1), difficulty=req.get("difficulty", -1),
                              decrypt=req.get("decrypt", -1), bypassable=bypassable,
                              cost=int(value(cost)) if bypassable else 0))
        # ss_map deliberately ignores its fourth argument: max_ep is the final reward's EP.
        maps.append(dict(id=index, name=value(args[0]), maximum=rewards[-1]["requirement"],
                         rewards=rewards, gates=gates))
    challenges = {}
    source = SOURCE / "gml_GlobalScript_create_soundscan_challenges.gml"
    for node in walk(Parser(source.read_text(encoding="utf-8")).program()):
        if node["op"] != "assign":
            continue
        left, right = node["nodes"]
        if left["op"] != "index" or left["nodes"][0].get("text") != "c":
            continue
        index = value(left["nodes"][1])
        fields = value(right)
        challenges[index] = dict(id=index, tier=fields["tier"],
                                 description=fields["description"], shortDescription=fields["short_description"])
    assert set(challenges) == set(range(31))
    order = [int(item) for item in literal(definitions["ss_map_list"])]
    assert len(order) == len(set(order)) and all(0 <= item < len(maps) for item in order)
    substitutions = []
    source_maps = SOURCE / "gml_GlobalScript_create_soundscan_maps.gml"
    for node in walk(Parser(source_maps.read_text(encoding="utf-8")).program()):
        if node["op"] == "new" and node["nodes"][0]["nodes"][0].get("text") == "ss_reward_substitute":
            args = [value(arg) for arg in constructor(node, "ss_reward_substitute")]
            substitutions.append(dict(map=args[0], legacyIndex=args[1], rewardIndex=args[2],
                                      type=args[3], amount=args[4]))
    result = dict(order=order, maps=maps, challenges=[challenges[index] for index in sorted(challenges)],
                  boostMultipliers=literal(definitions["ss_boost_multipliers"]),
                  pathMultipliers=literal(definitions["ss_path_multipliers"]),
                  difficultyMultipliers=literal(definitions["ss_diff_multipliers"]),
                  challengeMultipliers=literal(definitions["ss_challenge_multipliers"]),
                  legacySubstitutions=substitutions,
                  sources=[source_maps.name, source.name, "gml_Object_o_soundscan_map_Create_0.gml"])
    folder = PROJECT / "Assets/StreamingAssets/Soundscan"
    folder.mkdir(parents=True, exist_ok=True)
    (folder / "soundscan.json").write_text(json.dumps(result, indent=2, ensure_ascii=False), encoding="utf-8")
    rooms = json.loads((PROJECT / "Assets/StreamingAssets/OriginalScenes/rooms.json").read_text(encoding="utf-8"))
    room = next(item for item in rooms["rooms"] if item["name"] == "scene_soundscan")
    (folder / "room.json").write_text(json.dumps(room, indent=2), encoding="utf-8")
    print(json.dumps(dict(maps=len(maps), visibleMaps=len(order), challenges=len(challenges),
                         gates=sum(len(item["gates"]) for item in maps),
                         rewards=sum(len(item["rewards"]) for item in maps),
                         legacySubstitutions=len(substitutions))))
    return result


if __name__ == "__main__":
    import_data()
