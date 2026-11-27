"""Declare Unity Rect version 2 so width/height aren't interpreted as legacy bounds."""
import pathlib
import re

PROJECT = pathlib.Path(__file__).resolve().parents[1]
for path in sorted((PROJECT/"Assets/Scenes").glob("*.unity")):
    source = path.read_text(encoding="utf-8")
    source, count = re.subn(r"(?m)^  m_UVRect:\n(?!    serializedVersion:)",
                           "  m_UVRect:\n    serializedVersion: 2\n", source)
    if count:
        path.write_text(source,encoding="utf-8")
    print(path.name, "repaired UV Rect schemas:",count)
