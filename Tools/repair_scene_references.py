"""Use Unity's canonical flow form for generated scene object references."""
import pathlib
import re

PROJECT = pathlib.Path(__file__).resolve().parents[1]
for path in sorted((PROJECT/"Assets/Scenes").glob("*.unity")):
    text = path.read_text(encoding="utf-8")
    count = [0]
    def field(match):
        if int(match[2]) < 9000000000:
            return match[0]
        count[0] += 1
        return match[1]+": {fileID: "+match[2]+"}\n"
    text = re.sub(r"(?m)^([ ]*(?:- )?\w+):\n[ ]+fileID: (\d+)\n",field,text)
    text, arrays = re.subn(r"(?m)^([ ]*)- fileID: (9\d{9,})$",r"\1- {fileID: \2}",text)
    path.write_text(text,encoding="utf-8")
    print(path.name, "canonical generated references:",count[0]+arrays)
