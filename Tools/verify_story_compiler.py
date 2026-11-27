"""Source-based regression checks for narrative compilation and execution fixtures."""
import json
import pathlib
import unittest

from gml_compile import Parser
from story_layout_patch import apply_layout

PROJECT = pathlib.Path(__file__).resolve().parents[1]
SOURCE = pathlib.Path(r"E:\Documents\Codex\2026-10-12\ban\work\gml-all\CodeEntries")


def walk(node):
    yield node
    for child in node.get("nodes", []):
        yield from walk(child)


class StoryCompilerTests(unittest.TestCase):
    def test_episode_four_restores_the_action_after_await(self):
        stem = "gml_GlobalScript_ss_c1_e4_1"
        ast = apply_layout(stem, Parser((SOURCE / (stem + ".gml")).read_text(encoding="utf-8"),
                                       instance_statics=True).program())
        for node in walk(ast):
            if node["op"] == "call" and node["nodes"][0].get("text") == "__CoroutineAwait":
                callback = node["nodes"][1]
                if callback["op"] == "function":
                    body = callback["nodes"][1]["nodes"]
                    self.assertFalse(len(body) > 1 and body[0]["op"] == "return")
        self.assertTrue(any(node["op"] == "string" and node.get("text") == "Yeah, here." for node in walk(ast)))
    def test_static_option_preserves_existing_effect_compilation(self):
        source = "function Box() constructor { static set = function(v) { self.value = v; }; }"
        self.assertTrue(any(n["op"] == "declare" and n.get("text") == "set"
                            for n in walk(Parser(source).program())))
        ast = Parser(source, instance_statics=True).program()
        self.assertTrue(any(n["op"] == "static" and n.get("text") == "set" for n in walk(ast)))

    def test_nested_original_song_level_interpolation(self):
        ast = Parser('$"Level {struct_get(song, $"difficulty_display_{i + 1}")}"').expr()
        self.assertEqual([n.get("text") for n in walk(ast) if n["op"] == "string"],
                         ["Level ", "difficulty_display_"])
        self.assertTrue(any(n["op"] == "call" and n["nodes"][0].get("text") == "struct_get"
                            for n in walk(ast)))

    def test_escaped_color_tag_retains_literal_braces(self):
        ast = Parser(r'$"`c\{black}{line_1}"').expr()
        self.assertEqual(next(n["text"] for n in walk(ast) if n["op"] == "string"), "`c{black}")
        self.assertFalse(any(n["op"] == "name" and n.get("text") == "black" for n in walk(ast)))

    def test_original_textdrawer_and_final_episode_compile(self):
        for name in ("TextDrawer", "TextDrawerVariables", "ss_tvo_e22_4"):
            Parser((SOURCE / f"gml_GlobalScript_{name}.gml").read_text(encoding="utf-8"),
                   instance_statics=True).program()

    def test_constructor_precedes_fluent_method_calls(self):
        ast = Parser('new TextDrawer("abc").setGradual(true).parse()').expr()
        self.assertEqual(ast["op"], "call")
        self.assertEqual(ast["nodes"][0]["text"], "parse")
        constructor = next(n for n in walk(ast) if n["op"] == "new")
        self.assertEqual(constructor["nodes"][0]["nodes"][0]["text"], "TextDrawer")
        self.assertEqual(len(constructor["nodes"][0]["nodes"]), 2)


def write_fixture():
    flat = []

    def flatten(node):
        index = len(flat)
        item = {key: value for key, value in node.items() if key != "nodes"}
        flat.append(item)
        item["children"] = [flatten(child) for child in node.get("nodes", [])]
        return index

    globals_data = []
    for name in ("TextDrawer", "TextDrawerVariables", "Dialogue_Box_Handling"):
        ast = Parser((SOURCE / f"gml_GlobalScript_{name}.gml").read_text(encoding="utf-8"),
                     instance_statics=True).program()
        ast = apply_layout(f"gml_GlobalScript_{name}", ast)
        globals_data.append(dict(name=name, root=flatten(ast)))
    probe = r'''
function MakeDrawer(txt) {
    return new TextDrawer(txt).setGradual(true).setBounds(10, 25).parse();
}
function CallPortrait(port) { port.setPosition(77, 88); port.change("sat_neutral", false); }
function FormatLevel(song, i) { return $"Level {struct_get(song, $"difficulty_display_{i + 1}")}"; }
function FormatBlack(line_1) { return $"`c\{black}{line_1}"; }
function ChangeExplicit(port) { port.explicit(55); }
function BasePacket(value) constructor { self.value = value; }
function DerivedPacket(value) : BasePacket(value) constructor { self.ready = true; }
function MakePacket(value) { return new DerivedPacket(value); }
function Coalesce(value) { var count = 0; var fallback = function() { count++; return 99; };
    var result = value ?? fallback(); value ??= fallback(); return [result, value, count]; }
function StaticCounter() { static count = 0; count++; return count; }
function StaticCounterBox() constructor { static increment = function() {
    static count = 0; count++; return count; }; }
function MakeStaticBox() { return new StaticCounterBox(); }
function DefaultFirst(value) { switch (value) { default: return 9; case 2: return 2; } }
function ReadKeyboard() { return keyboard_string; }
function ResetKeyboard() { keyboard_string = ""; }
function FinishBox(box) { time_source_destroy(box.time_source); box.done = true; }
function AutoPage(box) { global.textbox = box; return check_textbox_done_auto(); }
function DrawingProbe() {
    var old = gpu_get_colorwriteenable();
    gpu_set_colorwriteenable(true, true, true, false);
    draw_sprite_part_ext("probe", 2, 10, 20, 40, 30, 5, 6, 2, 3, c_white, 0.2);
    gpu_set_colorwriteenable(old);
    draw_surface_part("application_surface", 10, 20, 40, 30, 5, 6);
    draw_set_valign(fa_middle);
    draw_text_ext(50, 60, "ABCDEFGH", 12, 20);
}
'''
    globals_data.append(dict(name="verification", root=flatten(Parser(probe, instance_statics=True).program())))
    portrait = Parser((SOURCE / "gml_Object_obj_storyportrait_Create_0.gml").read_text(
        encoding="utf-8")).program()
    objects = [dict(name="obj_storyportrait", sprite="", parent="", depth=0,
                    events=[dict(name="Create_0", root=flatten(portrait))])]
    for name, event_names in (
        ("obj_textboxHandler", ("Create_0", "Other_10", "Step_0")),
        ("o_ch1_opencreds", ("Create_0", "Alarm_0")),
        ("o_story_pause", ("Alarm_1",)),
        ("o_fullscreen_textbox", ("Create_0", "Step_0", "Draw_64")),
    ):
        events = []
        for event_name in event_names:
            ast = Parser((SOURCE / f"gml_Object_{name}_{event_name}.gml").read_text(
                encoding="utf-8"), instance_statics=True).program()
            ast = apply_layout(f"gml_Object_{name}_{event_name}", ast)
            events.append(dict(name=event_name, root=flatten(ast)))
        objects.append(dict(name=name, sprite="", parent="", depth=0, events=events))
    target = PROJECT / "Verification/story-text-tests.json"
    target.write_text(json.dumps(dict(objects=objects, nodes=flat, globals=globals_data),
                                separators=(",", ":")), encoding="utf-8")
    print("Wrote original TextDrawer/portrait execution fixture.")


if __name__ == "__main__":
    suite = unittest.defaultTestLoader.loadTestsFromTestCase(StoryCompilerTests)
    result = unittest.TextTestRunner(verbosity=2).run(suite)
    if not result.wasSuccessful():
        raise SystemExit(1)
    write_fixture()
