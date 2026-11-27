"""Import original profile title literals for the rating image and profile view."""
import json
from import_courses import PROJECT, SOURCE, walk, literal
from gml_compile import Parser


def main():
    source = (SOURCE/"gml_GlobalScript_create_profile_titles.gml").read_text()
    source = source.replace('{ini_read_real("soundscan", "medals", 0)}',"{soundscan_medals}")
    tree = Parser(source).program()
    titles = None
    for node in walk(tree):
        if node["op"] != "assign" or node["nodes"][0]["op"] != "member":
            continue
        left,right = node["nodes"]
        if left["text"] != "profile_titles" or right["op"] != "array":
            continue
        titles = []
        for entry in right["nodes"]:
            fields = {field["text"]:field["nodes"][0] for field in entry["nodes"]}
            def value(node):
                return node["text"] if node["op"] == "template" else literal(node)
            titles.append(dict(name=value(fields["name"]),key=literal(fields["internal"]),
                description=value(fields["desc"]),sprite=fields["sprite"]["text"],
                drawName=literal(fields["draw_name"]) if "draw_name" in fields else True))
    assert titles and titles[0]["key"] == "default"
    (PROJECT/"Assets/StreamingAssets/Rating/titles.json").write_text(
        json.dumps(dict(titles=titles),indent=2,ensure_ascii=False),encoding="utf-8")
    print(json.dumps(dict(titles=len(titles))))


if __name__ == "__main__":
    main()
