using System;
using System.Linq;

namespace VividUnity
{
    public static class OriginalTamasatchiInput
    {
        static bool Inside(double x, double y, double left, double top, double width, double height) =>
            x >= left && x < left + width && y >= top && y < top + height;
        static int Value(GmlObject obj, string key) => (int)GmlRuntime.Number(GmlRuntime.Member(obj, key));
        public static bool TryHandle(GmlRuntime runtime, double x, double y, bool clicked, bool down,
            int wheel, Action<int> press, Action<int> hold)
        {
            if (runtime.room != "scene_tamasatchi") return false;
            runtime.MouseWheel = 0;
            var tama = runtime.instances.FirstOrDefault(obj => !obj.destroyed && !obj.inactive &&
                obj.type == "o_tamasatchi_master");
            if (tama == null || !GmlRuntime.Truth(GmlRuntime.Member(tama, "active")) ||
                !Inside(x, y, 0, 0, 320, 180)) return true;
            int mode = Value(tama, "mode"), index = -1;
            string cursor = mode == 0 ? "cursor_pos" : "cursor_pos_2";
            if (clicked) wheel = 0;
            if (wheel != 0 && (mode < 4 || mode == 5 && Value(tama, "battle_state") == 1))
                press(mode == 0 ? (wheel > 0 ? 11 : 12) : (wheel > 0 ? 13 : 14));
            switch (mode)
            {
                case 0:
                    if (Inside(x, y, 61, 131, 198, 31)) {
                        double localX = x - 61, localY = y - 131;
                        int column = (int)(localX / 67), row = (int)(localY / 18);
                        if (localX - column * 67 < 64 && localY - row * 18 < 13)
                            index = row * 3 + column;
                    }
                    break;
                case 1:
                    if (Inside(x, y, 140, 40, 130, 81)) index = (int)((y - 40) / 9);
                    break;
                case 2:
                    if (Inside(x, y, 62, 38, 196, 45)) index = (int)((y - 38) / 15) * 2 + (x < 160 ? 0 : 1);
                    break;
                case 3:
                    if (Inside(x, y, 140, 44, 130, 50)) index = (int)((y - 44) / 10);
                    break;
                case 4:
                    if (down && Inside(x, y, 61, 35, 198, 91)) hold(4);
                    break;
                case 5:
                    if (Value(tama, "battle_state") == 1 && Inside(x, y, 20, 126, 86, 24))
                        index = (int)((y - 126) / 8);
                    break;
            }
            if (clicked && index >= 0) {
                if (Value(tama, cursor) == index) press(4);
                else {
                    tama[cursor] = (double)index;
                    runtime.Invoke("play_se", tama, "sfx_songsel_cursor");
                }
            }
            return true;
        }
    }
}
