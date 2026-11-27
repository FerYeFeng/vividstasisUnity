using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
EnsureDataLoaded();
var room = Data.Rooms.First(r => r.Name.Content == "rpg_hub_1");
Func<object, object> viewData = view => view.GetType().GetProperties()
    .Where(p => p.PropertyType.IsPrimitive || p.PropertyType.IsEnum)
    .ToDictionary(p => p.Name, p => p.GetValue(view));
File.WriteAllText(@"E:\UnityDLProject\vividstasisUnity\Assets\StreamingAssets\Story\exploration.json",
    JsonConvert.SerializeObject(new {
        rooms = Data.Rooms.Where(r => r != null && r.Name.Content.StartsWith("rpg_")).Select(r => new {
            name = r.Name.Content, views = r.Views.Select(v => new {
                values = viewData(v), follow = v.ObjectId?.Name?.Content
            })
        }),
        sprites = Data.Sprites.Where(s => s != null).Select(s => new {
            name = s.Name.Content, width = s.Width, height = s.Height,
            x = s.OriginX, y = s.OriginY,
            bounds = s.GetType().GetProperties().Where(p => p.Name.StartsWith("Margin"))
                .ToDictionary(p => p.Name, p => p.GetValue(s))
        }),
        sounds = Data.Sounds.Where(s => s != null).Select(s => s.Name.Content),
        roomsAll = Data.Rooms.Where(r => r != null).Select(r => r.Name.Content),
        objects = Data.GameObjects.Where(o => o != null).Select(o => new {
            name = o.Name.Content, visible = o.Visible, persistent = o.Persistent
        })
    }, Formatting.Indented));
