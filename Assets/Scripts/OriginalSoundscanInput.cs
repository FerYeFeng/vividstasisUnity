using System;
using System.Collections.Generic;
using System.Linq;

namespace VividUnity
{
    public static class OriginalSoundscanInput
    {
        static double Number(GmlObject obj, string key) => GmlRuntime.Number(GmlRuntime.Member(obj, key));
        static bool Flag(GmlObject obj, string key) => GmlRuntime.Truth(GmlRuntime.Member(obj, key));
        static bool Inside(double x, double y, double left, double top, double width, double height) =>
            x >= left && x < left + width && y >= top && y < top + height;
        static void Select(GmlRuntime runtime, GmlObject obj, string key, int index, Action<int> press)
        {
            if (Number(obj, key) == index) { press(4); return; }
            obj[key] = (double)index;
            runtime.Invoke("play_se", obj, "sfx_songsel_cursor");
        }
        static void ConfirmCursor(GmlRuntime runtime, GmlObject confirm, List<object> options, int index)
        {
            int previous = (int)Number(confirm, "options_cursor");
            if (previous == index) return;
            if (previous >= 0 && previous < options.Count && GmlRuntime.Member(options[previous], "on_unselect") is object unselect)
                runtime.Invoke(unselect, confirm);
            confirm["options_cursor"] = (double)index;
            confirm["options_panel_target_cam_y"] = Math.Max(0, Math.Min(22 * (index - 2),
                options.Count * 22 + 13 - Number(confirm, "options_panel_height")));
            if (index < options.Count && GmlRuntime.Member(options[index], "on_select") is object select)
                runtime.Invoke(select, confirm);
        }
        static bool Confirmation(GmlRuntime runtime, GmlObject confirm, double x, double y, bool clicked, int wheel, Action<int> press)
        {
            if (!Inside(x, y, 0, 0, 320, 180) || !Flag(confirm, "is_active") || !Flag(confirm, "loaded_options") ||
                Number(confirm, "image_alpha") < .99 || Number(confirm, "options_panel_alpha") < .99) return true;
            if (!(GmlRuntime.Member(confirm, "options") is List<object> options)) return true;
            if (clicked) wheel = 0;
            double left = Math.Round(Number(confirm, "options_panel_x"), MidpointRounding.AwayFromZero) + 1;
            double top = Math.Round(Number(confirm, "options_panel_y"), MidpointRounding.AwayFromZero) + 1;
            if (!Inside(x, y, left, top, 106, Number(confirm, "options_panel_height") - 2)) {
                if (wheel != 0) press(wheel > 0 ? 13 : 14);
                return true;
            }
            double localY = y - top + Number(confirm, "options_panel_cam_y");
            int index = (int)Math.Floor(localY / 22);
            if (index < 0 || index > options.Count || (index == options.Count && localY >= index * 22 + 13)) return true;
            if (wheel != 0 && localY - index * 22 < 11) {
                press(wheel > 0 ? 13 : 14);
                return true;
            }
            if (clicked || wheel != 0) ConfirmCursor(runtime, confirm, options, index);
            if (index == options.Count) {
                if (clicked) press(4);
                return true;
            }
            if (wheel != 0) press(wheel > 0 ? 11 : 12);
            if (clicked && localY - index * 22 >= 11 && localY - index * 22 < 21)
                press(x < left + 53 ? 11 : 12);
            return true;
        }
        static bool Route(GmlRuntime runtime, GmlObject map, double x, double y, bool clicked, int wheel, Action<int> press)
        {
            if (!Inside(x, y, 0, 0, 320, 180)) return true;
            if (clicked) wheel = 0;
            if (GmlRuntime.Member(map, "unlock_queue") is List<object> messages && messages.Count > 0) {
                if (clicked && Number(map, "unlock_box_alpha") >= .99 && Number(map, "unlock_box_yscale") >= .99 &&
                    Inside(x, y, 65, 76, 190, 29) && !ReferenceEquals(GmlRuntime.Member(map, "unity_pointer_unlock"), messages[0])) {
                    map["unity_pointer_unlock"] = messages[0];
                    press(4);
                }
                return true;
            }
            map.Remove("unity_pointer_unlock");
            if (!Flag(map, "active")) return true;
            double localX = x - Number(map, "x"), localY = y - Number(map, "y");
            bool atGate = Flag(map, "at_gate");
            object gate = null;
            int gateIndex = (int)Number(map, "current_gate");
            if (GmlRuntime.Member(map, "all_gates") is List<object> gates && gateIndex >= 0 && gateIndex < gates.Count) gate = gates[gateIndex];
            bool fixedDifficulty = atGate && GmlRuntime.Member(gate, "requirements") is Dictionary<string, object> requirements &&
                requirements.ContainsKey("difficulty");
            if (wheel != 0) {
                bool overPaths = !atGate && Inside(localX, localY, 23, 29, 274, 120);
                if (overPaths) press(wheel > 0 ? 11 : 12);
                else if (!fixedDifficulty) press(wheel > 0 ? 13 : 14);
            }
            if (!clicked) return true;
            if (!fixedDifficulty && Inside(localX, localY, 66, 3, 68, 23)) {
                press(localY < 14.5 ? 13 : 14); return true;
            }
            double bypass = GmlRuntime.Number(GmlRuntime.Member(gate, "bypass_cost"));
            if (!atGate || !double.IsInfinity(bypass)) {
                string text = atGate ? "Bypass (" + GmlRuntime.String(bypass) + "P / " +
                    GmlRuntime.String(GmlRuntime.Member(runtime.global, "money")) + "P)" : "Reroll (" +
                    GmlRuntime.String(GmlRuntime.Member(runtime.global, "soundscan_reroll_tickets")) + " tickets)";
                double width = runtime.MeasureText?.Invoke(GmlRuntime.String(GmlRuntime.Member(runtime.global, "default_font")), text) ?? text.Length * 5d;
                if (Inside(localX, localY, 135, 8, 40 + width, 12)) { press(10); return true; }
            }
            for (int i = 0; i < (atGate ? 1 : 3); i++)
                if (Inside(localX, localY, 23 + i * 92, 29, atGate ? 274 : 90, 120)) {
                    Select(runtime, map, "selected_path", i, press);
                    map["redraw"] = true; map["redraw_paths"] = true;
                    break;
                }
            return true;
        }
        static bool Void(GmlRuntime runtime, GmlObject selector, double x, double y, bool clicked, int wheel, Action<int> press)
        {
            if (!Inside(x, y, 0, 0, 320, 180)) return true;
            if (GmlRuntime.Member(selector, "unlock_queue") is List<object> messages && messages.Count > 0) {
                if (clicked && Number(selector, "unlock_box_alpha") >= .99 && Number(selector, "unlock_box_yscale") >= .99 &&
                    Inside(x, y, 65, 76, 190, 29) && !ReferenceEquals(GmlRuntime.Member(selector, "unity_pointer_unlock"), messages[0])) {
                    selector["unity_pointer_unlock"] = messages[0];
                    press(4);
                }
                return true;
            }
            selector.Remove("unity_pointer_unlock");
            bool challenges = Flag(selector, "is_selecting_challenge");
            if (!challenges && !Flag(selector, "is_selecting")) {
                var confirm = runtime.instances.LastOrDefault(obj => !obj.destroyed && !obj.inactive && obj.type == "o_songselect_newconfirm");
                return confirm == null || Confirmation(runtime, confirm, x, y, clicked, wheel, press);
            }
            if (clicked) wheel = 0;
            if (wheel != 0) {
                // Keep the original wheel boundary behavior rather than converting to wrapping keyboard actions.
                runtime.MouseWheel = wheel;
                return true;
            }
            if (!clicked) return true;
            string objectsKey = challenges ? "challenge_objects" : "song_objects";
            string cursorKey = challenges ? "challenge_cursor_pos" : "cursor_pos";
            if (!(GmlRuntime.Member(selector, objectsKey) is List<object> objects)) return true;
            foreach (var value in objects) {
                if (!(value is GmlObject obj) || obj.destroyed || obj.inactive || (!challenges && !Flag(obj, "enabled"))) continue;
                string sprite = GmlRuntime.String(GmlRuntime.Member(obj, "sprite_index"));
                double width = GmlRuntime.Number(runtime.Invoke("sprite_get_width", obj, sprite));
                double height = GmlRuntime.Number(runtime.Invoke("sprite_get_height", obj, sprite));
                if (!Inside(x, y, Number(obj, "x"), Number(obj, "y"), width, height)) continue;
                int index = (int)Number(obj, challenges ? "index" : "position");
                if (Number(selector, cursorKey) == index) press(4);
                else if (challenges) {
                    int previous = (int)Number(selector, cursorKey);
                    if (previous >= 0 && previous < objects.Count && objects[previous] is GmlObject old) old["redraw"] = true;
                    selector[cursorKey] = (double)index;
                    obj["redraw"] = true;
                    runtime.Invoke("play_se", selector, "sfx_songsel_cursor");
                }
                else {
                    runtime.global["random_selection"] = false;
                    selector["random_list"] = new List<object>(); selector["random_index"] = -1d;
                    runtime.Invoke(GmlRuntime.Member(selector, "change_song"), selector, index - Number(selector, cursorKey));
                    selector["go_to_origin"] = false;
                    runtime.Invoke("play_se", selector, "sfx_songsel_cursor");
                }
                break;
            }
            return true;
        }
        public static bool TryHandle(GmlRuntime runtime, double x, double y, bool clicked, int wheel, Action<int> press)
        {
            if (runtime.room != "scene_soundscan") return false;
            runtime.MouseWheel = 0;
            GmlObject Find(string type) => runtime.instances.LastOrDefault(obj =>
                !obj.destroyed && !obj.inactive && obj.type == type);
            var confirm = Find("o_songselect_newconfirm_soundscan");
            if (confirm != null) return Confirmation(runtime, confirm, x, y, clicked, wheel, press);
            var voidSelector = Find("o_soundscan_voidsongselect");
            if (voidSelector != null) return Void(runtime, voidSelector, x, y, clicked, wheel, press);
            if (OriginalArcadeInput.TryHandle(runtime, x, y, clicked, wheel, press)) return true;
            var route = Find("o_soundscan_map");
            if (route != null) return Route(runtime, route, x, y, clicked, wheel, press);
            var shop = Find("o_soundscan_shop");
            var spec = Find("o_soundscan_spec");
            var list = Find("o_soundscan_mapselect");
            if (shop == null && spec == null && (list == null || !Flag(list, "active"))) return false;
            if (!Inside(x, y, 0, 0, 320, 180)) return true;
            if (clicked) wheel = 0;
            var panel = shop ?? spec;
            if (panel != null) {
                if (!Flag(panel, "active")) return true;
                if (wheel != 0) press(wheel > 0 ? 13 : 14);
                if (!clicked) return true;
                // Shop artwork and medal rows move vertically with the original opening/closing tween.
                double localY = y - Number(panel, "y");
                if (shop != null && GmlRuntime.Member(shop, "items") is List<object> items) {
                    for (int i = 0; i < items.Count; i++)
                        if (items[i] is List<object> item && item.Count > 0 &&
                            Inside(x, localY, 120, GmlRuntime.Number(item[0]), 157, 10)) {
                            Select(runtime, shop, "cursor_pos", i, press); break;
                        }
                }
                else if (spec != null) {
                    for (int i = 0; i < 3; i++)
                        if (Inside(x, localY, 44, 49 + i * 21, 228, 20)) {
                            Select(runtime, spec, "cursor_pos", i, press); return true;
                        }
                    if (Inside(x, localY, 44, 119, 228, 10)) Select(runtime, spec, "cursor_pos", 3, press);
                }
                return true;
            }
            if (wheel != 0) press(wheel > 0 ? 13 : 14);
            if (!clicked || !(GmlRuntime.Member(list, "maps") is List<object> maps)) return true;
            for (int i = 0; i < maps.Count; i++) {
                if (!Inside(x, y, 5, 75 + 30 * i - Number(list, "y"), 162, 29)) continue;
                double mapId = GmlRuntime.Number(GmlRuntime.Member(maps[i], "map_id"));
                if (mapId == 101 && (Number(list, "void_clears") <= 0 || Number(list, "void_alpha") <= .01)) return true;
                int previous = (int)Number(list, "selected");
                if (previous != i && previous >= 0 && previous < maps.Count && Flag(list, "void_open") &&
                    GmlRuntime.Number(GmlRuntime.Member(maps[previous], "map_id")) == 101)
                    runtime.RunEvent(list, "Other_10");
                Select(runtime, list, "selected", i, press);
                list["redraw_info_panel"] = true;
                break;
            }
            return true;
        }
    }
}
