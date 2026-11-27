"""Read original tab-separated menu portraits in their original order."""
import csv
import json
from author_worldcross import PROJECT

SOURCE = r"E:\SteamLibrary\steamapps\common\vividstasis\menuports.vsd"


def main():
    with open(SOURCE,encoding="utf-8-sig",newline="") as stream:
        rows = list(csv.reader(stream,delimiter="\t"))
    entries = []
    for index,row in enumerate(rows):
        assert len(row) == 6, (index,row)
        name,subtype,border,description,sprite,key = row
        assert (PROJECT/f"Assets/StreamingAssets/Shop/sp_cs_{sprite}_0.png").is_file(), sprite
        entries.append(dict(name=name,subtype=subtype,border=int(border),description=description,
                            sprite=sprite,key=key))
    folder = PROJECT/"Assets/StreamingAssets/Characters"
    folder.mkdir(exist_ok=True)
    (folder/"characters.json").write_text(json.dumps(dict(portraits=entries,source="menuports.vsd"),indent=2),encoding="utf-8")
    print(json.dumps(dict(portraits=len(entries),borders=sorted({entry["border"] for entry in entries}))))


if __name__ == "__main__":
    main()
