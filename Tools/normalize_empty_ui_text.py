"""Replace UI string null scalars with explicit empty strings, preserving all IDs."""
import pathlib
import re

PROJECT = pathlib.Path(__file__).resolve().parents[1]
EMPTY_TEXT = re.compile(r"^([ \t]+(?:value|text|m_Text):)[ \t]*(?:null|'null'|\"null\")[ \t]*$", re.M)


def normalize_empty_ui_text(serialized):
    return EMPTY_TEXT.sub(lambda match: match[1] + " ''", serialized)


if __name__ == "__main__":
    for path in sorted((PROJECT / "Assets/Scenes").glob("*.unity")):
        before = path.read_text(encoding="utf-8")
        count = len(EMPTY_TEXT.findall(before))
        if count:
            path.write_text(normalize_empty_ui_text(before), encoding="utf-8", newline="\n")
        print(path.name, "empty UI strings repaired:", count)
