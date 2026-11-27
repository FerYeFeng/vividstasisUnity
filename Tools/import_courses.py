"""Read course literals through the existing GML parser, without executing game code."""
import json
import pathlib
from gml_compile import Parser

PROJECT = pathlib.Path(__file__).resolve().parents[1]
SOURCE = pathlib.Path(r"E:\Documents\Codex\2026-10-12\ban\work\gml-all\CodeEntries")


def walk(node):
    yield node
    for child in node.get("nodes", []):
        yield from walk(child)


def literal(node):
    if node["op"] == "number":
        return node.get("number", 0)
    if node["op"] == "string":
        return node.get("text", "")
    if node["op"] == "array":
        return [literal(child) for child in node.get("nodes", [])]
    if node["op"] == "name" and node["text"] in ("true", "false"):
        return node["text"] == "true"
    raise ValueError("Not a course literal: " + str(node))


def import_data():
    tree = Parser((SOURCE / "gml_GlobalScript_create_song_courses.gml").read_text()).program()
    assignments = {node["nodes"][0]["text"]: node["nodes"][1] for node in walk(tree)
                   if node["op"] == "assign" and node["nodes"][0]["op"] == "member"
                   and node["nodes"][0]["nodes"][0].get("text") == "global"}
    regular = literal(assignments["course_order"])
    horizon = literal(assignments["horizon_course_order"]) + ["scarlettrial1", "scarlettrial2"]
    definitions = {field["text"]: {value["text"]: value["nodes"][0]
                   for value in field["nodes"][0]["nodes"]}
                   for field in assignments["song_courses"]["nodes"]}
    courses = []
    for ident in regular + horizon:
        fields = definitions[ident]
        songs = literal(fields["songs"])
        assert songs and all(len(song) == 2 for song in songs)
        courses.append(dict(id=ident, name=literal(fields["name"]),
            rank=int(literal(fields["class"])), horizon=ident in horizon,
            life=literal(fields["life"]) if "life" in fields else 100,
            regen=literal(fields["regen"]) if "regen" in fields else 0,
            losses=literal(fields["gauge_amts"]) if "gauge_amts" in fields else [0, 0, 0, 0],
            hidden=literal(fields["hide_info"]) if "hide_info" in fields else False,
            songs=[dict(id=int(song[0]), difficulty=int(song[1])) for song in songs]))
    result = dict(regular=regular, horizon=horizon, courses=courses,
        references=["gml_GlobalScript_create_song_courses.gml",
                    "gml_Object_o_scarletdeathclearchecker_Step_0.gml"])
    path = PROJECT / "Assets/StreamingAssets/Courses/courses.json"
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(result, indent=2), encoding="utf-8")
    print(json.dumps(dict(regular=len(regular), horizon=len(horizon),
                         tracks=sum(len(course["songs"]) for course in courses))))
    return result


if __name__ == "__main__":
    import_data()
