"""Adapt the original TextDrawer for measured Unicode wrapping and bounded pages."""
from gml_compile import Parser


def walk(node):
    yield node
    for child in node.get("nodes", []):
        yield from walk(child)


def statements(text):
    return Parser(text, instance_statics=True).program()["nodes"]


def apply_layout(stem, ast):
    if stem == "gml_Object_o_trigger_warp_tag_Create_0":
        function = next(node for node in walk(ast) if node["op"] == "function" and node.get("text") == "warp")
        function["nodes"][1]["nodes"][:0] = statements("""
with (o_trigger_zone_warp) activated = true;
""")
    if stem == "gml_RoomCC_rpg_temple_9_3_PreCreate":
        # The shipped target asks for fromTemple, absent from the mountain.
        # Its original external entrance is fromChrono; all other tags join the cave.
        matches = [node for node in walk(ast) if node["op"] == "string" and node.get("text") == "fromTemple"]
        assert len(matches) == 1
        matches[0]["text"] = "fromChrono"
    if stem == "gml_GlobalScript_ss_c1_e4_1":
        repaired = 0
        for block in list(walk(ast)):
            if block["op"] != "block":
                continue
            expanded = []
            for statement in block.get("nodes", []):
                expanded.append(statement)
                if statement["op"] != "eval":
                    continue
                call = statement["nodes"][0]
                if (call["op"] != "call" or call["nodes"][0].get("text") != "__CoroutineAwait"
                        or len(call["nodes"]) != 2 or call["nodes"][1]["op"] != "function"):
                    continue
                body = call["nodes"][1]["nodes"][1]["nodes"]
                if len(body) > 1 and body[0]["op"] == "return":
                    # The decompiler merged Kotomi's next dialogue action into
                    # the await callback, after its unconditional return.
                    following = statements("__CoroutineThen(function() {});")[0]
                    following["nodes"][0]["nodes"][1]["nodes"][1]["nodes"] = body[1:]
                    del body[1:]
                    expanded.append(following)
                    repaired += 1
            block["nodes"] = expanded
        assert repaired == 1, (stem, repaired)
    if stem == "gml_GlobalScript_TextDrawer":
        parse = next(node for node in walk(ast) if node["op"] == "static" and node.get("text") == "parse")
        body = parse["nodes"][0]["nodes"][1]["nodes"]
        body[:0] = statements("self.txt = unity_story_wrap(self.txt, self.width);")
    elif stem == "gml_Object_obj_rpg_dialogue_window_Create_0":
        function = next(node for node in walk(ast) if node["op"] == "function" and node.get("text") == "setMessage")
        function["nodes"][1]["nodes"][:0] = statements("""
unity_pages = unity_story_pages(arg0, 294, 4);
unity_page = 0;
""")
        constructor = next(node for node in walk(function) if node["op"] == "call" and
                           node["nodes"][0].get("text") == "TextDrawer")
        constructor["nodes"][1] = Parser("unity_pages[unity_page]").expr()
    elif stem == "gml_Object_obj_rpg_dialogue_window_Step_0":
        ast["nodes"][:0] = statements("""
if (finishedWriting && input_check_pressed(4) && unity_page + 1 < array_length(unity_pages)) {
    unity_page++;
    finishedWriting = false;
    finished = false;
    drawer = new TextDrawer(unity_pages[unity_page]).setGradual(true).setDefaultColor(16777215).setBounds(10, 294).parse();
    exit;
}
""")
        for node in walk(ast):
            if node["op"] == "assign" and node["nodes"][0].get("text") == "finished" and \
                    node["nodes"][1].get("text") == "true":
                node["nodes"][1] = Parser("unity_page + 1 >= array_length(unity_pages)").expr()
    elif stem == "gml_Object_obj_textboxHandler_Other_10":
        body = ast["nodes"]
        body[:0] = statements("""
if (!variable_instance_exists(self, "unity_pages")) {
    unity_pages = unity_story_pages(feedstr, 308 + (70 * is_vector), 10);
    unity_page = 0;
}
""")
        constructor = next(node for node in walk(ast) if node["op"] == "call" and
                           node["nodes"][0].get("text") == "TextDrawer")
        constructor["nodes"][1] = Parser("unity_pages[unity_page]").expr()
    elif stem == "gml_Object_obj_textboxHandler_Step_0":
        ast["nodes"][:0] = statements("""
if (!global.skip && !global.story_paused && done &&
    (auto_advance || input_check_pressed(4)) && unity_page + 1 < array_length(unity_pages)) {
    unity_page++;
    done = false;
    confirmed = false;
    event_user(0);
    exit;
}
""")
    elif stem == "gml_GlobalScript_Dialogue_Box_Handling":
        function = next(node for node in walk(ast) if node["op"] == "function" and
                        node.get("text") == "check_textbox_done_auto")
        checks = [node for node in walk(function) if node["op"] == "member" and node.get("text") == "done"]
        assert len(checks) == 1
        checks[0].clear()
        checks[0].update(Parser("unity_story_auto_done(global.textbox)").expr())
    elif stem == "gml_Object_o_fullscreen_textbox_Create_0":
        ast["nodes"][:0] = statements("unity_keep_pages = false;")
        function = next(node for node in walk(ast) if node["op"] == "function" and node.get("text") == "addMessage")
        function["nodes"][1]["nodes"][:0] = statements("""
if (!unity_keep_pages) {
    unity_pages = unity_story_pages(arg0, 308, 13);
    unity_page = 0;
}
unity_keep_pages = false;
unity_page_speed = arg1;
""")
        constructor = next(node for node in walk(function) if node["op"] == "call" and
                           node["nodes"][0].get("text") == "TextDrawer")
        constructor["nodes"][1] = Parser("unity_pages[unity_page]").expr()
        function = next(node for node in walk(ast) if node["op"] == "function" and node.get("text") == "finishedLine")
        check = next(node for node in walk(function) if node["op"] == "return" and
                     node["nodes"][0].get("text") == "done")
        check["nodes"][0] = Parser("unity_story_fullscreen_done(self)").expr()
    elif stem == "gml_Object_o_fullscreen_textbox_Step_0":
        ast["nodes"][:0] = statements("""
if (!global.skip && !global.story_paused && done && input_check_pressed(4) &&
    unity_story_fullscreen_next(self)) exit;
""")
    elif stem == "gml_Object_o_fullscreen_textbox_Draw_64":
        ast["nodes"][:0] = statements("""
var unity_start = array_length(messages);
var unity_height = 0;
while (unity_start > 0) {
    var unity_drawer = messages[unity_start - 1];
    var unity_size = unity_drawer.lineCount * 10 + (unity_drawer.isName ? 0 : 10);
    if (unity_height + unity_size > 150 && unity_start < array_length(messages)) break;
    unity_start--;
    unity_height += unity_size;
}
""")
        loop = next(node for node in ast["nodes"] if node["op"] == "for")
        loop["nodes"][0]["nodes"][0]["nodes"][0] = Parser("unity_start").expr()
    return ast
