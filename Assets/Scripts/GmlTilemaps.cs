using System;
using System.Collections.Generic;
using UnityEngine;

namespace VividUnity
{
    [Serializable] public sealed class GmlTilemapRecord
    {
        public string tileset, sprite;
        public int width, height, tileWidth, tileHeight, columns, frames;
        public double frameMicroseconds;
        public int[] frameIds;
        public uint[] cells;
        public bool HasData => !string.IsNullOrEmpty(tileset) || !string.IsNullOrEmpty(sprite) ||
            width != 0 || height != 0 || tileWidth != 0 || tileHeight != 0 || columns != 0 || frames != 0 ||
            frameMicroseconds != 0 || (frameIds != null && frameIds.Length != 0) ||
            (cells != null && cells.Length != 0);
    }

    public sealed partial class GmlRuntime
    {
        readonly Dictionary<string, GmlTilemapRecord> tilemaps = new Dictionary<string, GmlTilemapRecord>();
        public Rect? TilemapViewport { get; set; } = new Rect(0, 0, 320, 180);

        public void LoadLayerTilemap(string layerName, GmlTilemapRecord map, bool tilemapLayer)
        {
            // JsonUtility can instantiate omitted nested records as empty objects.
            if (!tilemapLayer && (map == null || !map.HasData)) return;
            LoadTilemap(layerName, map);
        }

        public void LoadTilemap(string layerName, GmlTilemapRecord map)
        {
            if (map == null || map.width <= 0 || map.height <= 0 || map.tileWidth <= 0 ||
                map.tileHeight <= 0 || map.columns <= 0 || map.frames <= 0 || map.cells == null ||
                (long)map.width * map.height != map.cells.Length || map.frameIds == null ||
                map.frameIds.Length == 0 || map.frameIds.Length % map.frames != 0)
                throw new ArgumentException("Invalid original tilemap: " + layerName);
            Layer(layerName);
            tilemaps[layerName] = map;
        }

        void SetupTilemapNatives()
        {
            Register("layer_tilemap_get_id", args => tilemaps.ContainsKey(TextArg(args, 0)) ? args[0] : (object)(-1d));
            Register("tilemap_get", args => {
                if (!tilemaps.TryGetValue(TextArg(args, 0), out var map)) return -1d;
                int x = (int)Math.Floor(Arg(args, 1)), y = (int)Math.Floor(Arg(args, 2));
                return x < 0 || y < 0 || x >= map.width || y >= map.height ? -1d : map.cells[y * map.width + x];
            });
        }

        void DrawTilemap(string layerName, GmlObject layer)
        {
            if (!tilemaps.TryGetValue(layerName, out var map)) return;
            Vector2 size = DrawingSize(map.sprite);
            if (size.x <= 0 || size.y <= 0) return;
            // The exported source sheet has different columns than the packed GameMaker atlas.
            int columns = (int)size.x / map.tileWidth;
            if (columns <= 0 || (int)size.x % map.tileWidth != 0)
                throw new InvalidOperationException("Invalid source tileset dimensions: " + map.sprite);
            int frame = map.frameMicroseconds <= 0 ? 0 :
                (int)(Math.Floor(time * 1000 / map.frameMicroseconds) % map.frames);
            double x = Number(Member(layer, "x")), y = Number(Member(layer, "y"));
            var color = Color.white;
            color.a = (float)Number(Member(layer, "alpha"));
            Rect view = TilemapViewport ?? new Rect((float)x, (float)y, map.width * map.tileWidth, map.height * map.tileHeight);
            int firstColumn = Math.Max(0, (int)Math.Floor((view.xMin - x) / map.tileWidth));
            int firstRow = Math.Max(0, (int)Math.Floor((view.yMin - y) / map.tileHeight));
            int endColumn = Math.Min(map.width, (int)Math.Ceiling((view.xMax - x) / map.tileWidth));
            int endRow = Math.Min(map.height, (int)Math.Ceiling((view.yMax - y) / map.tileHeight));
            for (int row = firstRow; row < endRow; row++)
                for (int column = firstColumn; column < endColumn; column++) {
                    uint cell = map.cells[row * map.width + column];
                    if (cell == 0) continue;
                    // Original exploration maps contain untransformed tile indices only.
                    long slot = (long)cell * map.frames + frame;
                    if (slot >= map.frameIds.Length)
                        throw new InvalidOperationException("Unsupported tile data in " + room + "/" + layerName);
                    int tile = map.frameIds[slot];
                    float px = (float)(x + column * map.tileWidth), py = (float)(y + row * map.tileHeight);
                    draws.Add(new GmlDraw {
                        kind = "sprite", texture = map.sprite, owner = "original-tilemap:" + layerName,
                        depth = Number(Member(layer, "depth")), color = color,
                        points = new[] {new Vector2(px, py), new Vector2(px + map.tileWidth, py),
                            new Vector2(px + map.tileWidth, py + map.tileHeight), new Vector2(px, py + map.tileHeight)},
                        uv = new Rect((float)(tile % columns * map.tileWidth) / size.x,
                            1 - (float)((tile / columns + 1) * map.tileHeight) / size.y,
                            map.tileWidth / size.x, map.tileHeight / size.y)
                    });
                }
        }
    }
}
