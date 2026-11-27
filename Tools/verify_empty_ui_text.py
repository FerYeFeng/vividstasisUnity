"""Check authored text scalars and normalization without a running editor."""
import json
from normalize_empty_ui_text import PROJECT, EMPTY_TEXT, normalize_empty_ui_text

fixture = "  value: null\n  text: 'null'\n  m_Text: \"null\"\n  other: null\n  value: nullify\n  m_Texture: {fileID: 0}\n"
expected = "  value: ''\n  text: ''\n  m_Text: ''\n  other: null\n  value: nullify\n  m_Texture: {fileID: 0}\n"
assert normalize_empty_ui_text(fixture) == expected
assert normalize_empty_ui_text(expected) == expected
for path in sorted((PROJECT / "Assets/Scenes").glob("*.unity")):
    text = path.read_text(encoding="utf-8")
    assert not EMPTY_TEXT.search(text), path.name
    print("PASS:", path.name, "contains no null UI text scalars")
catalog = json.loads((PROJECT / "Assets/StreamingAssets/Library/catalog.json").read_text(encoding="utf-8"))["songs"]
checked = 0
fallbacks = []
for song in catalog:
    for item in [song] + song["charts"]:
        art = item.get("art")
        if art:
            if not (PROJECT / "Assets/StreamingAssets/Library" / art).is_file():
                assert song["id"] == "tutorial" and art == "Art/tutorial.png", art
                assert (PROJECT / "Assets/StreamingAssets/Library/Art/generic.png").is_file()
                fallbacks.append(song["id"])
            checked += 1
print("PASS:", checked, "song and chart jackets resolve; existing generic fallback:", fallbacks)
