using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using UnityEngine;
using VividUnity;

public static class VerifyBetweenspaceMaps
{
    sealed class Rooms { public Room[] rooms; }
    sealed class Room { public string name; public Layer[] layers; }
    sealed class Layer { public string name; public double depth, x, y; public bool visible, tilemapLayer; public GmlTilemapRecord tilemap; }
    sealed class Sprites { public Sprite[] sprites; }
    sealed class Sprite { public string name; public int width, height, count; }
    static int assertions;
    static void Check(bool value, string message) { assertions++; if (!value) throw new Exception(message); }
    static GmlRuntime Runtime(GmlNode script = null)
    {
        return new GmlRuntime(new GmlLibrary {
            objects = new[] {new GmlDefinition {name="obj_rpg_controller", events=Array.Empty<GmlEvent>()}},
            globals = script == null ? Array.Empty<GmlEvent>() : new[] {new GmlEvent {name="can_move_to_tile", ast=script}}
        }, true) {GameplayContext=false, TilemapViewport=null};
    }
    public static int Main(string[] args)
    {
        try {
            var emptyRuntime=Runtime();
            foreach(string layer in new[]{"Textbox_Text","FX_glow","Instances","Background"}) {
                foreach(var empty in new[]{null,new GmlTilemapRecord(),new GmlTilemapRecord {
                    tileset="",sprite="",cells=Array.Empty<uint>(),frameIds=Array.Empty<int>()
                }}) {
                    emptyRuntime.LoadLayerTilemap(layer,empty,false);
                    Check(GmlRuntime.Number(emptyRuntime.Invoke("layer_tilemap_get_id",emptyRuntime.global,layer))==-1,
                        "Ordinary layer became a tilemap after nested-record deserialization: "+layer);
                }
                bool rejected=false;
                try { emptyRuntime.LoadLayerTilemap(layer,new GmlTilemapRecord(),true); }
                catch(ArgumentException) {rejected=true;}
                Check(rejected,"Explicit empty tilemap must remain invalid.");
                rejected=false;
                try { emptyRuntime.LoadLayerTilemap(layer,new GmlTilemapRecord {width=1},false); }
                catch(ArgumentException) {rejected=true;}
                Check(rejected,"Malformed legacy tilemap was silently skipped.");
            }
            string project=args[0];
            var json=new JavaScriptSerializer {MaxJsonLength=int.MaxValue, RecursionLimit=4096};
            var gameplayRooms=json.Deserialize<Rooms>(File.ReadAllText(Path.Combine(project,
                "Assets/StreamingAssets/Effects/rooms.json"))).rooms;
            foreach(var gameplayRoom in gameplayRooms) {
                var runtime=Runtime();
                foreach(var layer in gameplayRoom.layers) {
                    runtime.LoadLayerTilemap(layer.name,layer.tilemap ?? new GmlTilemapRecord {
                        tileset="",sprite="",cells=Array.Empty<uint>(),frameIds=Array.Empty<int>()
                    },layer.tilemapLayer);
                    Check(GmlRuntime.Number(runtime.Invoke("layer_tilemap_get_id",runtime.global,layer.name))==-1,
                        "Gameplay layer was mistaken for a tilemap: "+gameplayRoom.name+"/"+layer.name);
                }
            }
            var rooms=json.Deserialize<Rooms>(File.ReadAllText(Path.Combine(project,"Assets/StreamingAssets/Betweenspace/rooms.json"))).rooms;
            var sprites=json.Deserialize<Sprites>(File.ReadAllText(Path.Combine(project,"Assets/StreamingAssets/Story/Art/sprites.json"))).sprites.ToDictionary(s=>s.name);
            foreach(var room in rooms) {
                var runtime=Runtime(); runtime.room=room.name;
                runtime.SpriteSize=name=>sprites.TryGetValue(name,out var sprite)?new Vector2(sprite.width,sprite.height):Vector2.zero;
                foreach(var layer in room.layers.Where(l=>l.tilemap!=null)) {
                    var map=layer.tilemap;
                    var sprite=sprites[map.sprite];
                    Check(sprite.width%map.tileWidth==0 && sprite.height%map.tileHeight==0,"Wrong unpadded tileset dimensions: "+map.sprite);
                    Check(map.frameIds.All(id=>id>=0 && id<(sprite.width/map.tileWidth)*(sprite.height/map.tileHeight)),"Animation reads outside atlas.");
                    for(int frame=0;frame<sprite.count;frame++)
                        Check(File.Exists(Path.Combine(project,"Assets/StreamingAssets/Story/Art",map.sprite+"_"+frame+".png")),"Missing tileset PNG.");
                    runtime.Invoke("layer_create",runtime.global,layer.depth,layer.name);
                    runtime.Invoke("layer_x",runtime.global,layer.name,layer.x);
                    runtime.Invoke("layer_y",runtime.global,layer.name,layer.y);
                    runtime.LoadLayerTilemap(layer.name,map,layer.tilemapLayer);
                    Check((string)runtime.Invoke("layer_tilemap_get_id",runtime.global,layer.name)==layer.name,"Map handle lost.");
                    for(int y=0;y<map.height;y++) for(int x=0;x<map.width;x++)
                        Check(GmlRuntime.Number(runtime.Invoke("tilemap_get",runtime.global,layer.name,(double)x,(double)y))==map.cells[y*map.width+x],"Tile coordinates were transposed.");
                    foreach(var point in new[]{new[]{-1,0},new[]{0,-1},new[]{map.width,0},new[]{0,map.height}})
                        Check(GmlRuntime.Number(runtime.Invoke("tilemap_get",runtime.global,layer.name,(double)point[0],(double)point[1]))==-1,"Out-of-bounds map lookup.");
                    runtime.Invoke("layer_set_visible",runtime.global,layer.name,layer.visible);
                }
                Check(GmlRuntime.Number(runtime.Invoke("layer_tilemap_get_id",runtime.global,"missing-map"))==-1,"Missing map fabricated a handle.");
                Check(GmlRuntime.Number(runtime.Invoke("tilemap_get",runtime.global,"missing-map",0d,0d))==-1,"Missing map was treated as empty floor.");
                runtime.Draw();
                foreach(var layer in room.layers.Where(l=>l.tilemap!=null)) {
                    var commands=runtime.draws.Where(d=>d.owner=="original-tilemap:"+layer.name).ToArray();
                    Check(commands.Length==(layer.visible?layer.tilemap.cells.Count(v=>v!=0):0),"Empty/hidden tile rendering: "+room.name+"/"+layer.name);
                    Check(commands.All(d=>d.depth==layer.depth && d.texture==layer.tilemap.sprite && d.shader==null && d.phase==0),"Tile rendering inherited unrelated shader or GUI state.");
                    Check(commands.All(d=>d.uv.xMin>=0 && d.uv.yMin>=-0.00001 && d.uv.xMax<=1.00001 && d.uv.yMax<=1.00001),"Tile UV outside atlas.");
                    if(layer.visible) {
                        int next=0;
                        for(int cell=0;cell<layer.tilemap.cells.Length;cell++) {
                            if(layer.tilemap.cells[cell]==0) continue;
                            var command=commands[next++];
                            int columns=sprites[layer.tilemap.sprite].width/layer.tilemap.tileWidth;
                            int tile=layer.tilemap.frameIds[layer.tilemap.cells[cell]*layer.tilemap.frames];
                            Check(command.points[0].x==(float)(layer.x+cell%layer.tilemap.width*layer.tilemap.tileWidth) &&
                                command.points[0].y==(float)(layer.y+cell/layer.tilemap.width*layer.tilemap.tileHeight),"Tile world position changed.");
                            Check(Math.Abs(command.uv.xMin-(float)(tile%columns*layer.tilemap.tileWidth)/sprites[layer.tilemap.sprite].width)<.00001 &&
                                Math.Abs(command.uv.yMin-(1-(float)((tile/columns+1)*layer.tilemap.tileHeight)/sprites[layer.tilemap.sprite].height))<.00001,
                                "Original tile reads the wrong atlas cell.");
                        }
                    }
                }
                Check(runtime.missing.Count==0,"Missing tilemap native.");
            }
            var movement=json.Deserialize<GmlNode>(File.ReadAllText(Path.Combine(project,"Verification/betweenspace-movement-fixture.json")));
            var collision=Runtime(movement);
            var hub=rooms.Single(r=>r.name=="rpg_hub_1").layers.Single(l=>l.name=="collision").tilemap;
            collision.LoadTilemap("collision",hub);
            var controller=collision.Create("obj_rpg_controller"); controller["collisionMap"]="collision";
            var actor=new GmlObject {type="test-actor"}; actor["tx"]=12d; actor["ty"]=17d;
            bool blocked=false;
            collision.BindHostFunction("check_entity_collision",a=>blocked);
            Check(!GmlRuntime.Truth(collision.Invoke("can_move_to_tile",actor,12d,17d)),"Original movement allowed moving to self.");
            Check(GmlRuntime.Truth(collision.Invoke("can_move_to_tile",actor,12d,16d)),"Original hub floor blocked.");
            Check(!GmlRuntime.Truth(collision.Invoke("can_move_to_tile",actor,0d,0d)),"Original hub wall passable.");
            Check(!GmlRuntime.Truth(collision.Invoke("can_move_to_tile",actor,-1d,17d)),"Original movement left map bounds.");
            blocked=true;
            Check(!GmlRuntime.Truth(collision.Invoke("can_move_to_tile",actor,12d,16d)),"Entity collision ignored by original script.");
            blocked=false;
            controller.destroyed=true;
            Check(!GmlRuntime.Truth(collision.Invoke("can_move_to_tile",actor,12d,16d)),"Movement without controller.");
            controller.destroyed=false;
            var levels=(System.Collections.Generic.List<object>)collision.global["collisionLevels"];
            for(uint old=0;old<=20;old++) for(uint next=0;next<=20;next++) {
                var map=new GmlTilemapRecord {width=2,height=1,tileWidth=16,tileHeight=16,columns=21,frames=1,
                    sprite="synthetic",frameIds=Enumerable.Range(0,21).ToArray(),cells=new[]{old,next}};
                collision.LoadTilemap("collision",map); actor["tx"]=0d; actor["ty"]=0d;
                bool expected=next!=6 && levels.Cast<System.Collections.Generic.List<object>>().Any(l=>l.Any(v=>GmlRuntime.Number(v)==old)&&l.Any(v=>GmlRuntime.Number(v)==next));
                Check(GmlRuntime.Truth(collision.Invoke("can_move_to_tile",actor,1d,0d))==expected,"Original multi-level collision mismatch.");
            }
            var animated=rooms.SelectMany(r=>r.layers).First(l=>l.tilemap!=null && l.tilemap.frames>1).tilemap;
            var animation=Runtime();
            animation.SpriteSize=name=>new Vector2(sprites[name].width,sprites[name].height);
            animation.LoadTilemap("animated",animated);
            foreach(double seconds in new[]{0d,.499d,.5d,1d,1.5d,2d}) {
                animation.Step(seconds,1d/60); animation.Draw();
                int frame=(int)(Math.Floor(seconds*1000000/animated.frameMicroseconds)%animated.frames);
                var commands=animation.draws.Where(d=>d.owner=="original-tilemap:animated").ToArray();
                int draw=0;
                foreach(uint cell in animated.cells.Where(v=>v!=0)) {
                    int tile=animated.frameIds[cell*animated.frames+frame];
                    int columns=sprites[animated.sprite].width/animated.tileWidth;
                    var command=commands[draw++];
                    Check(Math.Abs(command.uv.xMin-(float)(tile%columns*animated.tileWidth)/sprites[animated.sprite].width)<.00001 &&
                        Math.Abs(command.uv.yMin-(1-(float)((tile/columns+1)*animated.tileHeight)/sprites[animated.sprite].height))<.00001,
                        "Tile animation timing differs from original.");
                }
            }
            Check(collision.missing.Count==0 && animation.missing.Count==0,"Missing movement/animation native.");
            var culling=Runtime();
            culling.SpriteSize=name=>new Vector2(64,64);
            culling.LoadTilemap("offset",new GmlTilemapRecord {width=4,height=4,tileWidth=16,tileHeight=16,
                columns=4,frames=1,sprite="synthetic",frameIds=Enumerable.Range(0,16).ToArray(),cells=Enumerable.Repeat(1u,16).ToArray()});
            culling.Invoke("layer_x",culling.global,"offset",8d); culling.Invoke("layer_y",culling.global,"offset",12d);
            culling.TilemapViewport=new Rect(25,29,16,16); culling.Draw();
            Check(culling.draws.Count==4 && culling.draws.All(d=>d.points[0].x>=24 && d.points[0].y>=28),"Viewport culling lost partially visible tiles or layer offsets.");
            culling.TilemapViewport=new Rect(24,28,16,16); culling.Draw();
            Check(culling.draws.Count==1,"Exact viewport edges draw outside tiles.");
            culling.TilemapViewport=new Rect(-100,-100,1,1); culling.Draw();
            Check(culling.draws.Count==0,"Off-map viewport draws unrelated tiles.");
            culling.TilemapViewport=null; culling.Draw();
            Check(culling.draws.Count==16,"Unbounded offline map inspection lost tiles.");
            culling.Invoke("layer_set_visible",culling.global,"offset",false); culling.Draw();
            Check(culling.draws.Count==0,"Hidden collision layer rendered after culling.");
            Console.WriteLine("PASS: "+assertions+" Betweenspace map, atlas, animation and original movement assertions. Room scripts/camera not yet integrated.");
            return 0;
        }
        catch(Exception error) {Console.Error.WriteLine(error);return 1;}
    }
}
