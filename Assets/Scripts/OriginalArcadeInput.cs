using System;
using System.Collections.Generic;
using System.Linq;

namespace VividUnity
{
    public static class OriginalArcadeInput
    {
        static double Number(GmlObject obj, string key) => GmlRuntime.Number(GmlRuntime.Member(obj, key));
        static bool Flag(GmlObject obj, string key) => GmlRuntime.Truth(GmlRuntime.Member(obj, key));
        static bool Inside(double x, double y, double left, double top, double width, double height) =>
            x >= left && x < left + width && y >= top && y < top + height;
        static void Select(GmlRuntime runtime, GmlObject obj, string key, int index, Action<int> press)
        {
            if (Number(obj, key) == index) { press(4); return; }
            obj[key] = (double)index;
            if (key == "selected_path") { obj["redraw"] = true; obj["redraw_paths"] = true; }
            runtime.Invoke("play_se", obj, "sfx_songsel_cursor");
        }
        // Coordinates follow the original 320x180 Draw/Draw GUI surfaces, including their moving origins.
        public static bool TryHandle(GmlRuntime runtime, double x, double y, bool clicked, int wheel, Action<int> press)
        {
            if (runtime.room != "scene_soundscan") return false;
            if (clicked) wheel = 0;
            GmlObject Find(string type) => runtime.instances.LastOrDefault(obj =>
                !obj.destroyed && !obj.inactive && obj.type == type);
            var reward = Find("o_soundscan_arcadereward");
            var vice = Find("o_soundscan_arcadeviceselect");
            var map = Find("o_soundscan_arcademap");
            var menu = Find("o_soundscan_arcademapselect");
            if (reward == null && vice == null && map == null && menu == null) return false;
            if (!Inside(x, y, 0, 0, 320, 180)) return true;
            if (reward != null) {
                if (wheel != 0) press(wheel > 0 ? 11 : 12);
                if (clicked && reward.TryGetValue("cursor_x", out var positions) && positions is List<object> centers) {
                    double top = 124 + 9 * Number(reward, "image_index");
                    for (int i = 0; i < centers.Count; i++)
                        if (Inside(x, y, GmlRuntime.Number(centers[i]) - 8, top, 24, 20)) {
                            Select(runtime, reward, "cursor_pos", i, press); break;
                        }
                }
                return true;
            }
            if (vice != null) {
                if (!Flag(vice, "active")) return true;
                if (wheel != 0) press(wheel > 0 ? 13 : 14);
                double localX = x - Number(vice, "x"), localY = y - Number(vice, "y");
                int index = (int)Math.Floor((localY - 4) / 12);
                if (clicked && index >= 0 && index <= Number(vice, "unlocked_level") &&
                    Inside(localX, localY, 4, 4 + index * 12, 172, 12))
                    Select(runtime, vice, "cursor_pos", index, press);
                return true;
            }
            if (map != null) {
                if (map.TryGetValue("unlock_queue", out var queue) && queue is List<object> messages && messages.Count > 0) {
                    if (clicked && Number(map, "unlock_box_alpha") >= .99 &&
                        Number(map, "unlock_box_yscale") >= .99 && Inside(x, y, 65, 76, 190, 29)) press(4);
                    return true;
                }
                if (!Flag(map, "active")) return true;
                if (wheel != 0) press(wheel > 0 ? 11 : 12);
                double localX = x - Number(map, "x"), localY = y - Number(map, "y");
                if (!clicked) return true;
                string reroll = "Reroll (" + Number(map, "reroll_cost").ToString(System.Globalization.CultureInfo.InvariantCulture) + " AP)";
                double rerollWidth = runtime.MeasureText?.Invoke(
                    GmlRuntime.String(GmlRuntime.Member(runtime.global, "default_font")), reroll) ?? reroll.Length * 5d;
                if (Inside(localX, localY, 135, 8, 40 + rerollWidth, 12)) { press(10); return true; }
                if (GmlRuntime.Number(GmlRuntime.Member(runtime.global, "soundscan_arcade_vice_level")) < 6 &&
                    Inside(localX, localY, 165, 167, 155, 13)) { press(8); return true; }
                for (int i = 0; i < 3; i++)
                    if (Inside(localX, localY, 23 + i * 92, 29, 90, 120)) {
                        Select(runtime, map, "selected_path", i, press); break;
                    }
                return true;
            }
            if (!Flag(menu, "active") || Number(menu, "openness") < .99) return true;
            if (wheel != 0) press(wheel > 0 ? 13 : 14);
            if (clicked) {
                double localX = x - Number(menu, "x") - 245 * (1 - Number(menu, "openness"));
                double localY = y - Number(menu, "y");
                int count = (int)Number(menu, "max_options");
                double top = Flag(menu, "challenge") ? 8 : 25;
                for (int i = 0; i < count; i++)
                    if (Inside(localX, localY, 120, top + 33 * i, 180, 31)) {
                        Select(runtime, menu, "cursor_pos", i, press); break;
                    }
            }
            return true;
        }
    }
}
