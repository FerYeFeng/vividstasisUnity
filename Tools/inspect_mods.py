"""Inventory original chart effect programs without running the game."""
import collections
import json
import pathlib
import struct


def inspect(path):
    data = path.read_bytes()
    pos = 6
    def read(fmt):
        nonlocal pos
        value = struct.unpack_from("<" + fmt, data, pos)[0]
        pos += struct.calcsize("<" + fmt)
        return value
    def string():
        nonlocal pos
        end = data.index(0, pos)
        value = data[pos:end].decode("utf-8")
        pos = end + 1
        return value
    while read("B") != 0xc1:
        while (tag := read("B")) != 0xa1:
            if tag in (0xa2, 0xa3):
                read("B")
            elif tag == 0xa4:
                read("f")
            elif tag == 0xa6:
                while (kind := read("B")) != 0xa7:
                    read("B")
                    read({0xb0: "B", 0xb1: "b", 0xb2: "I", 0xb3: "i", 0xb6: "f"}[kind])
            else:
                raise ValueError((path, pos, tag))
    result = dict(file=str(path), obj="", proxies=1, mods=[], perFrame=[])
    while pos < len(data):
        tag = read("B")
        if tag == 0xff:
            break
        if tag == 0xe4:
            result["proxies"] = read("B")
        elif tag == 0xe5:
            result["obj"] = string()
        elif tag == 0xe9:
            result["mods"].append(dict(zip(
                ("beat", "duration", "ease", "from", "to", "id", "proxy"),
                (read("f"), read("f"), read("B"), read("f"), read("f"), read("B"), read("b")))))
        elif tag == 0xec:
            result["perFrame"].append(dict(begin=read("f"), end=read("f"), function=string()))
        elif tag not in (0xe0, 0xe1, 0xe2, 0xe3):
            raise ValueError((path, pos, hex(tag)))
    return result


if __name__ == "__main__":
    root = pathlib.Path(__file__).resolve().parents[1]
    programs = [inspect(p) for p in (root / "Assets/StreamingAssets/Library/Charts").rglob("*.vsb")]
    output = root / "Verification/effect-inventory.json"
    output.write_text(json.dumps(programs, indent=2), encoding="utf-8")
    counts = collections.Counter(p["obj"] for p in programs if p["obj"])
    print("Effect objects:", dict(counts))
    print("Mod IDs:", dict(collections.Counter(m["id"] for p in programs for m in p["mods"])))
    print("Per-frame:", dict(collections.Counter(m["function"] for p in programs for m in p["perFrame"])))
    print("Programs:", len(programs), "Mods:", sum(len(p["mods"]) for p in programs))
