"""Compile local decompiled effect scripts to a portable, data-only AST."""
import json
import pathlib
import re


TOKEN = re.compile(
    r'\s+|//[^\n]*|/\*[\s\S]*?\*/|'
    r'\$?"(?:\\.|[^"\\])*"|\'(?:\\.|[^\'\\])*\'|'
    r'(?:0x[0-9a-fA-F]+|#[0-9a-fA-F]+|\d+(?:\.\d*)?(?:[eE][+-]?\d+)?|\.\d+)|'
    r'@@\w+@@|[A-Za-z_]\w*|'
    r'===|!==|<<=|>>=|\?\?=|\?\?|\+\+|--|\+=|-=|\*=|/=|%=|==|!=|<=|>=|&&|\|\||<<|>>|'
    r'[{}()\[\].,;:?+\-*/%=!~<>&|^@$]')
PREC = {"=": 1, "+=": 1, "-=": 1, "*=": 1, "/=": 1, "%=": 1, "??=": 1,
        "?": 2, "??": 3, "||": 3, "or": 3, "xor": 3, "&&": 4, "and": 4,
        "|": 5, "^": 6, "&": 7, "==": 8, "!=": 8, "===": 8, "!==": 8,
        "<": 9, ">": 9, "<=": 9, ">=": 9, "<<": 10, ">>": 10,
        "+": 11, "-": 11, "*": 12, "/": 12, "%": 12, "div": 12, "mod": 12}


def n(op, *nodes, text="", number=0):
    result = {"op": op}
    if nodes:
        result["nodes"] = list(nodes)
    if text:
        result["text"] = text
    if number:
        result["number"] = number
    return result


def quoted_end(text, start):
    template = text.startswith('$"', start)
    quote = '"' if template else text[start]
    pos = start + (2 if template else 1)
    depth = 0
    while pos < len(text):
        char = text[pos]
        if char == "\\":
            pos += 2
            continue
        if template and depth:
            if text.startswith('$"', pos) or char in "\"'":
                pos = quoted_end(text, pos)
                continue
            if char == "{":
                depth += 1
            elif char == "}":
                depth -= 1
        elif char == quote:
            return pos + 1
        elif template and char == "{":
            depth = 1
        pos += 1
    raise ValueError("Unterminated string at " + str(start))


class Parser:
    def __init__(self, text, instance_statics=False):
        self.instance_statics = instance_statics
        self.tokens = []
        pos = 0
        while pos < len(text):
            if text.startswith('$"', pos):
                end = quoted_end(text, pos)
                self.tokens.append(text[pos:end])
                pos = end
                continue
            match = TOKEN.match(text, pos)
            if match is None:
                raise ValueError("Unrecognized token: " + text[pos:pos+100])
            word = match.group()
            if not word.isspace() and not word.startswith(("//", "/*")):
                self.tokens.append(word)
            pos = match.end()
        self.tokens.append("<eof>")
        self.i = 0

    def peek(self):
        return self.tokens[self.i]

    def take(self, expected=None):
        value = self.peek()
        if expected is not None and value != expected:
            raise ValueError(f"Expected {expected}, got {value}; near {self.tokens[max(0, self.i-8):self.i+10]}")
        self.i += 1
        return value

    def accept(self, value):
        if self.peek() != value:
            return False
        self.i += 1
        return True

    def program(self, end="<eof>"):
        body = []
        while self.peek() != end:
            body.append(self.statement())
        return n("block", *body)

    def template(self, token):
        parts, literal = [], ""
        pos, end = 2, len(token) - 1

        def flush():
            nonlocal literal
            if literal or not parts:
                parts.append(n("string", text=json.loads('"' + literal + '"')))
            literal = ""

        while pos < end:
            char = token[pos]
            if char == "\\":
                escaped = token[pos + 1]
                literal += escaped if escaped in "{}" else token[pos:pos + 2]
                pos += 2
            elif char == "{":
                flush()
                start = pos + 1
                depth = 1
                pos += 1
                while pos < end and depth:
                    if token.startswith('$"', pos) or token[pos] in "\"'":
                        pos = quoted_end(token, pos)
                        continue
                    if token[pos] == "{":
                        depth += 1
                    elif token[pos] == "}":
                        depth -= 1
                    if depth:
                        pos += 1
                if depth:
                    raise ValueError("Unclosed interpolation")
                parser = Parser(token[start:pos], instance_statics=self.instance_statics)
                value = parser.expr()
                parser.take("<eof>")
                parts.append(n("call", n("name", text="string"), value))
                pos += 1
            else:
                literal += char
                pos += 1
        flush()
        result = parts[0]
        for part in parts[1:]:
            result = n("binary", result, part, text="+")
        return result

    def statement(self):
        token = self.peek()
        if self.accept(";"):
            return n("block")
        if self.accept("{"):
            result = self.program("}")
            self.take("}")
            return result
        if self.accept("if"):
            self.take("(")
            cond = self.expr()
            self.take(")")
            yes = self.statement()
            no = self.statement() if self.accept("else") else n("block")
            return n("if", cond, yes, no)
        if token in ("while", "with", "repeat"):
            self.take()
            if self.accept("("):
                cond = self.expr()
                self.take(")")
            else:
                cond = self.expr()
            return n(token, cond, self.statement())
        if self.accept("for"):
            self.take("(")
            initial = self.statement()
            cond = self.expr() if self.peek() != ";" else n("number", number=1)
            self.take(";")
            step = self.expr() if self.peek() != ")" else n("number")
            self.take(")")
            return n("for", initial, cond, step, self.statement())
        if self.accept("do"):
            body = self.statement()
            self.take("until")
            self.take("(")
            cond = self.expr()
            self.take(")")
            self.accept(";")
            return n("until", cond, body)
        if self.accept("switch"):
            self.take("(")
            value = self.expr()
            self.take(")")
            self.take("{")
            cases = []
            while self.peek() != "}":
                label = self.take()
                if label not in ("case", "default"):
                    raise ValueError("Invalid case " + label)
                key = self.expr() if label == "case" else n("default")
                self.take(":")
                body = []
                while self.peek() not in ("case", "default", "}"):
                    body.append(self.statement())
                cases.append(n("case", key, n("block", *body)))
            self.take("}")
            return n("switch", value, *cases)
        if token in ("var", "static", "globalvar"):
            self.take()
            definitions = []
            while True:
                name = self.take()
                value = self.expr(2) if self.accept("=") else n("undefined")
                if token == "static" and self.instance_statics:
                    definitions.append(n("static", value, text=name))
                else:
                    definitions.append(n("declare", value, text=name))
                if not self.accept(","):
                    break
            self.accept(";")
            return n("block", *definitions)
        if self.accept("enum"):
            name = self.take()
            self.take("{")
            fields = []
            previous = -1
            while self.peek() != "}":
                field = self.take()
                value = self.expr(2) if self.accept("=") else n("number", number=previous + 1)
                if value["op"] == "number":
                    previous = value.get("number", 0)
                elif value["op"] == "unary" and value["text"] == "-":
                    previous = -value["nodes"][0].get("number", 0)
                fields.append(n("field", value, text=field))
                if not self.accept(","):
                    break
            self.take("}")
            self.accept(";")
            return n("declare", n("struct", *fields), text=name)
        if token in ("break", "continue", "exit"):
            self.take()
            self.accept(";")
            return n(token)
        if token in ("return", "throw"):
            self.take()
            value = self.expr() if self.peek() not in (";", "}", "<eof>") else n("undefined")
            self.accept(";")
            return n(token, value)
        result = self.expr()
        self.accept(";")
        if result["op"] == "function" and result.get("text"):
            return n("declare", result, text=result["text"])
        return n("eval", result)

    def expr(self, minimum=1):
        token = self.take()
        if token in ("-", "+", "!", "~", "not", "++", "--"):
            left = n("unary", self.expr(13), text=token)
        elif token == "(":
            left = self.expr()
            self.take(")")
        elif token == "[":
            items = []
            while self.peek() != "]":
                items.append(self.expr(2))
                if not self.accept(","):
                    break
            self.take("]")
            left = n("array", *items)
        elif token == "{":
            fields = []
            while self.peek() != "}":
                key = self.take().strip('"')
                self.take(":")
                fields.append(n("field", self.expr(2), text=key))
                if not self.accept(","):
                    break
            self.take("}")
            left = n("struct", *fields)
        elif token == "function":
            name = self.take() if self.peek() != "(" else ""
            self.take("(")
            args = []
            while self.peek() != ")":
                arg = self.take()
                default = self.expr(2) if self.accept("=") else n("undefined")
                args.append(n("parameter", default, text=arg))
                if not self.accept(","):
                    break
            self.take(")")
            base = self.expr(13) if self.accept(":") else None
            constructor_flag = self.accept("constructor")
            body = self.statement()
            if base is not None:
                body = n("block", n("eval", base), body)
            left = n("function", n("parameters", *args), body, text=name, number=1 if constructor_flag else 0)
        elif token == "new":
            if self.accept("("):
                constructor = self.expr()
                self.take(")")
            else:
                constructor = n("name", text=self.take())
            while self.accept("."):
                constructor = n("member", constructor, text=self.take())
            self.take("(")
            args = []
            while self.peek() != ")":
                args.append(self.expr(2))
                if not self.accept(","):
                    break
            self.take(")")
            left = n("new", n("call", constructor, *args))
        elif token.startswith(('"', "'")):
            left = n("string", text=json.loads(token) if token.startswith('"') else token[1:-1])
        elif token.startswith('$"'):
            left = self.template(token)
        elif re.match(r'^(?:\d|\.\d|#)', token):
            left = n("number", number=int(token[1:], 16) if token.startswith("#") else
                     int(token, 16) if token.startswith("0x") else float(token))
        elif re.match(r"^(?:@@\w+@@|[A-Za-z_]\w*)$", token):
            left = n("name", text=token)
        else:
            raise ValueError("Invalid expression " + token)
        while True:
            token = self.peek()
            if token == ".":
                self.take()
                left = n("member", left, text=self.take())
            elif token == "[":
                self.take()
                self.accept("@")
                self.accept("?")
                index = self.expr(2)
                self.take("]")
                left = n("index", left, index)
            elif token == "(":
                self.take()
                args = []
                while self.peek() != ")":
                    args.append(self.expr(2))
                    if not self.accept(","):
                        break
                self.take(")")
                left = n("call", left, *args)
            elif token in ("++", "--"):
                left = n("post", left, text=self.take())
            elif token in PREC and PREC[token] >= minimum:
                self.take()
                if token == "?":
                    yes = self.expr()
                    self.take(":")
                    left = n("conditional", left, yes, self.expr(PREC[token]))
                else:
                    right = self.expr(PREC[token] if PREC[token] == 1 else PREC[token] + 1)
                    left = n("assign" if PREC[token] == 1 else "binary", left, right, text=token)
            else:
                break
        return left


def compile_library(source, project):
    objects = json.loads((source.parent.parent / "fidelity/objects.json").read_text())
    records = {o["name"]: o for o in objects if o["name"]}
    inventory = json.loads((project / "Verification/effect-inventory.json").read_text())
    wanted = {p["obj"] for p in inventory if p["obj"]}
    wanted.update(("obj_supernova_gimmick", "obj_angelstar_gimmick", "obj_marenol_gimmick",
                   "obj_multigrode_gimmick", "obj_ram_gimmick", "obj_pictured_gimmick",
                   "obj_firstbreath_gimmick", "obj_libertia_gimmick", "obj_dracula_gimmick",
                   "obj_convergence_gimmick", "obj_00_gimmick", "obj___gimmick"))
    room_data = json.loads((project / "Assets/StreamingAssets/Effects/rooms.json").read_text())
    for room in room_data["rooms"]:
        if room["name"] not in {"scene_gameplay", "scene_gameplay_opt", "scene_gameplay_shw_hao",
                               "scene_gameplay_shw_faux", "scene_gameplay_lastwish", "scene_gameplay_plaudite",
                               "scene_gameplay_angelstar", "scene_gameplay_scarletdeath",
                               "scene_gameplay_starcrashers", "scene_gameplay_sekaisen",
                               "scene_gameplay_extendnova"}:
            continue
        for layer in room["layers"]:
            wanted.update(obj["name"] for obj in layer["instances"])
    wanted.update(("obj_base_gimmick", "obj_note_rendering", "obj_pressed_holds", "obj_storyportrait", "o_bg", "o_story_tint",
                   "o_combodisplay","o_judgement_ingame","o_earlylate_display","obj_judgement_display",
                   "o_pressindicator"))
    forbidden = {"cc", "o_textbox",
                 "obj_noteIndicatorNew", "obj_noteIndicatorWideNew",
                 "oCoroutineManager", "o_songgameplay_particlesystem"}
    all_scripts = {p.stem: p.read_text(encoding="utf-8") for p in source.glob("*.gml")}
    empty_path = pathlib.Path(__file__).with_name("original_empty_events.json")
    empty_events = {item["name"]: item["emptyEvents"] for item in
                    json.loads(empty_path.read_text(encoding="utf-8-sig"))}
    processed, failures = {}, {}
    while wanted:
        name = wanted.pop()
        if name in processed or name in forbidden or name not in records:
            continue
        record = records[name]
        scripts = []
        prefix = "gml_Object_" + name + "_"
        for stem, text in all_scripts.items():
            if not stem.startswith(prefix):
                continue
            event = stem[len(prefix):]
            if name == "obj_base_gimmick" and event not in ("Draw_64", "Draw_75", "Other_20", "Other_21"):
                continue
            if name in ("obj_note_rendering", "obj_pressed_holds") and event not in ("Draw_0", "Create_0"):
                continue
            if name == "obj_pressed_holds" and event == "Create_0":
                continue
            if event.startswith(("CleanUp", "Destroy")):
                continue
            try:
                ast = Parser(text).program()
                scripts.append(dict(name=event, ast=ast))
            except Exception as error:
                failures[stem] = str(error)
            for dependency in re.findall(r"\b(?:obj|o)_\w+\b", text):
                if dependency not in processed:
                    wanted.add(dependency)
        processed[name] = dict(name=name, sprite=record["sprite"], parent=record["parent"],
                               depth=record["depth"], events=scripts,
                               emptyEvents=empty_events.get(name, []))
        if record["parent"] and record["parent"] not in processed:
            wanted.add(record["parent"])
    target = project / "Assets/StreamingAssets/Effects"
    target.mkdir(parents=True, exist_ok=True)
    flat = []
    def flatten(node):
        index = len(flat)
        item = {key: value for key, value in node.items() if key != "nodes"}
        flat.append(item)
        item["children"] = [flatten(child) for child in node.get("nodes", [])]
        return index
    serialized = []
    for record in processed.values():
        serialized.append(dict(record, events=[dict(name=event["name"], root=flatten(event["ast"]))
                                               for event in record["events"]]))
    globals_compiled = []
    global_names = {f"ss_en_story{i}" for i in range(1, 9)}
    global_names.update(("ss_starcrashers", "ss_plaudite_sect4", "ss_plaudite_sect6",
                        "ss_plaudite_sect8", "ss_plaudite_sect12", "ss_plaudite_sect14",
                        "ss_plaudite_end", "ss_plaudite_sect1", "draw_text_outlined", "create_input_icon", "Portrait_Handling", "Tint_Handling"))
    for name in sorted(global_names):
        stem = "gml_GlobalScript_" + name
        try:
            ast = Parser(all_scripts[stem]).program()
            globals_compiled.append(dict(name=name, root=flatten(ast)))
        except Exception as error:
            failures[stem] = str(error)
    (target / "scripts.json").write_text(json.dumps(dict(objects=serialized, nodes=flat, globals=globals_compiled),
                                                  separators=(",", ":")), encoding="utf-8")
    calls = set()
    def visit(node):
        if node["op"] == "call" and node["nodes"][0]["op"] in ("name", "member"):
            calls.add(node["nodes"][0]["text"])
        for child in node.get("nodes", []):
            visit(child)
    for record in processed.values():
        for event in record["events"]:
            visit(event["ast"])
    (project / "Verification/effect-calls.json").write_text(json.dumps(sorted(calls), indent=2), encoding="utf-8")
    (project / "Verification/effect-compile.json").write_text(json.dumps(
        dict(objects=len(processed), events=sum(len(p["events"]) for p in processed.values()),
             failures=failures), indent=2), encoding="utf-8")
    print("Objects:", len(processed), "Events:", sum(len(p["events"]) for p in processed.values()),
          "Failures:", len(failures))
    for name, error in failures.items():
        print(name, error[:200])


if __name__ == "__main__":
    import argparse
    ap = argparse.ArgumentParser()
    ap.add_argument("--source", type=pathlib.Path,
                    default=pathlib.Path(r"E:\Documents\Codex\2026-10-12\ban\work\gml-all\CodeEntries"))
    args = ap.parse_args()
    compile_library(args.source, pathlib.Path(__file__).resolve().parents[1])
