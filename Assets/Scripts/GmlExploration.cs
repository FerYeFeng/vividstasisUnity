using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace VividUnity
{
    [Serializable] public sealed class ExplorationCatalog
    {
        public ExplorationRoom[] rooms;
        public ExplorationSprite[] sprites;
        public string[] sounds, roomsAll;
        public ExplorationObject[] objects;
    }
    [Serializable] public sealed class ExplorationObject { public string name; public bool visible, persistent; }
    [Serializable] public sealed class ExplorationRoom { public string name; public ExplorationView[] views; }
    [Serializable] public sealed class ExplorationView
    {
        public string follow;
        public ExplorationCamera values;
    }
    [Serializable] public sealed class ExplorationCamera
    {
        public bool Enabled;
        public double ViewX, ViewY, ViewWidth, ViewHeight, BorderX, BorderY, SpeedX, SpeedY;
    }
    [Serializable] public sealed class ExplorationSprite
    {
        public string name;
        public int width, height, x, y;
        public ExplorationBounds bounds;
    }
    [Serializable] public sealed class ExplorationBounds
    {
        public int MarginLeft, MarginRight, MarginTop, MarginBottom;
    }
    public sealed partial class GmlRuntime
    {
        ExplorationCatalog exploration;
        Dictionary<string, ExplorationSprite> explorationSprites;
        ExplorationCamera camera;
        string cameraFollow;
        public void ConfigureExploration(ExplorationCatalog catalog)
        {
            exploration = catalog;
            explorationSprites = catalog.sprites.ToDictionary(s => s.name);
            var view = catalog.rooms.FirstOrDefault(r => r.name == room)?.views.FirstOrDefault(v => v.values.Enabled);
            if (view == null) return;
            var source = view.values;
            camera = new ExplorationCamera {
                ViewX=source.ViewX, ViewY=source.ViewY, ViewWidth=source.ViewWidth, ViewHeight=source.ViewHeight,
                BorderX=source.BorderX, BorderY=source.BorderY, SpeedX=source.SpeedX, SpeedY=source.SpeedY
            };
            cameraFollow = view.follow;
        }
        public bool IsObject(GmlObject instance, string type)
        {
            if (instance == null) return false;
            for (string current = instance.type; !string.IsNullOrEmpty(current);)
            {
                if (current == type || type == "all") return true;
                current = definitions.TryGetValue(current, out var definition) ? definition.parent : null;
            }
            return false;
        }
        IEnumerable<GmlObject> MatchingInstances(object target) => instances.Where(o =>
            !o.destroyed && !o.inactive && (target is GmlObject instance ? ReferenceEquals(instance, o) :
                IsObject(o, String(target))));
        Rect InstanceBounds(GmlObject instance, double dx = 0, double dy = 0)
        {
            string sprite = String(Member(instance, "mask_index"));
            if (sprite.Length == 0 || sprite == "-1") sprite = String(Member(instance, "sprite_index"));
            if (explorationSprites == null || !explorationSprites.TryGetValue(sprite, out var metadata))
                return new Rect((float)(Number(Member(instance,"x"))+dx),
                    (float)(Number(Member(instance,"y"))+dy), 0, 0);
            double sx=Number(Member(instance,"image_xscale")), sy=Number(Member(instance,"image_yscale"));
            double angle=-Number(Member(instance,"image_angle"))*Math.PI/180;
            var bounds=metadata.bounds;
            var points=new[] {
                new Vector2(bounds.MarginLeft-metadata.x,bounds.MarginTop-metadata.y),
                new Vector2(bounds.MarginRight+1-metadata.x,bounds.MarginTop-metadata.y),
                new Vector2(bounds.MarginRight+1-metadata.x,bounds.MarginBottom+1-metadata.y),
                new Vector2(bounds.MarginLeft-metadata.x,bounds.MarginBottom+1-metadata.y)
            }.Select(p => new Vector2((float)(Number(Member(instance,"x"))+dx+p.x*sx*Math.Cos(angle)-p.y*sy*Math.Sin(angle)),
                (float)(Number(Member(instance,"y"))+dy+p.x*sx*Math.Sin(angle)+p.y*sy*Math.Cos(angle)))).ToArray();
            return Rect.MinMaxRect(points.Min(p=>p.x),points.Min(p=>p.y),points.Max(p=>p.x),points.Max(p=>p.y));
        }
        void StepExplorationCamera()
        {
            if (camera == null) return;
            var follow=MatchingInstances(cameraFollow).FirstOrDefault();
            if (follow != null)
            {
                double bx=Math.Min(camera.BorderX,camera.ViewWidth/2), by=Math.Min(camera.BorderY,camera.ViewHeight/2);
                double x=Number(Member(follow,"x")), y=Number(Member(follow,"y"));
                double desiredX=x<camera.ViewX+bx?x-bx:x>camera.ViewX+camera.ViewWidth-bx?x-camera.ViewWidth+bx:camera.ViewX;
                double desiredY=y<camera.ViewY+by?y-by:y>camera.ViewY+camera.ViewHeight-by?y-camera.ViewHeight+by:camera.ViewY;
                camera.ViewX=MoveCamera(camera.ViewX,Math.Max(0,Math.Min(RoomWidth-camera.ViewWidth,desiredX)),camera.SpeedX);
                camera.ViewY=MoveCamera(camera.ViewY,Math.Max(0,Math.Min(RoomHeight-camera.ViewHeight,desiredY)),camera.SpeedY);
            }
            TilemapViewport = new Rect((float)camera.ViewX,(float)camera.ViewY,(float)camera.ViewWidth,(float)camera.ViewHeight);
        }
        static double MoveCamera(double from,double to,double speed) =>
            speed<0?to:from+Math.Max(-speed,Math.Min(speed,to-from));
        void ProjectExploration()
        {
            if (camera == null) return;
            foreach (var command in draws.Where(c=>c.phase==0 && c.target==null))
            {
                command.points=command.points.Select(p=>new Vector2(
                    (float)((p.x-camera.ViewX)*320/camera.ViewWidth),
                    (float)((p.y-camera.ViewY)*180/camera.ViewHeight))).ToArray();
                command.scale=new Vector2(command.scale.x*(float)(320/camera.ViewWidth),
                    command.scale.y*(float)(180/camera.ViewHeight));
            }
        }
        object AssetIndex(string name)
        {
            if (globalFunctions.TryGetValue(name,out var function)) return CallableId(function);
            if (animationIds.TryGetValue(name,out double curve)) return curve;
            if (exploration == null) return name;
            return explorationSprites.ContainsKey(name) || definitions.ContainsKey(name) ||
                exploration.sounds.Contains(name) || exploration.roomsAll.Contains(name) ? (object)name : -1d;
        }
        void SetupExplorationNatives()
        {
            Register("point_direction",a=>(Math.Atan2(Arg(a,1)-Arg(a,3),Arg(a,2)-Arg(a,0))*180/Math.PI+360)%360);
            Register("room_get_name",a=>TextArg(a,0));
            Register("script_exists",a=>Callable(a[0]) is GmlFunction || Callable(a[0]) is GmlNative ||
                globalFunctions.ContainsKey(TextArg(a,0)));
            Register("asset_get_index",a=>AssetIndex(TextArg(a,0)));
            Register("asset_get_type",a=>exploration?.sounds.Contains(TextArg(a,0))==true?2d:
                explorationSprites?.ContainsKey(TextArg(a,0))==true?0d:
                definitions.ContainsKey(TextArg(a,0))?1d:exploration?.roomsAll.Contains(TextArg(a,0))==true?3d:-1d);
            Register("camera_set_view_speed",a=> {
                if(camera!=null) {camera.SpeedX=Arg(a,1);camera.SpeedY=Arg(a,2);} return null;
            });
            Register("camera_get_view_x",a=>camera?.ViewX??0);
            Register("camera_get_view_y",a=>camera?.ViewY??0);
            Register("camera_get_view_width",a=>camera?.ViewWidth??320);
            Register("camera_get_view_height",a=>camera?.ViewHeight??180);
            Register("camera_set_view_pos",a=> {
                if(camera!=null) {camera.ViewX=Arg(a,1);camera.ViewY=Arg(a,2);} return null;
            });
            Register("camera_set_view_target",a=> {cameraFollow=TextArg(a,1);return null;});
            Register("instance_position",a=>(object)MatchingInstances(a[2]).FirstOrDefault(o=>
                InstanceBounds(o).Contains(new Vector2((float)Arg(a,0),(float)Arg(a,1))))??-4d);
            natives["instance_place"]=(env,a)=> {
                var bounds=InstanceBounds(env.self,Arg(a,0)-Number(Member(env.self,"x")),
                    Arg(a,1)-Number(Member(env.self,"y")));
                return (object)MatchingInstances(a[2]).FirstOrDefault(o=>o!=env.self&&bounds.Overlaps(InstanceBounds(o)))??-4d;
            };
            natives["place_meeting"]=(env,a)=>Number(natives["instance_place"](env,a))!=-4;
            Register("collision_rectangle",a=>(object)MatchingInstances(a[4]).FirstOrDefault(o=>
                Rect.MinMaxRect((float)Math.Min(Arg(a,0),Arg(a,2)),(float)Math.Min(Arg(a,1),Arg(a,3)),
                    (float)Math.Max(Arg(a,0),Arg(a,2)),(float)Math.Max(Arg(a,1),Arg(a,3))).Overlaps(InstanceBounds(o)))??-4d);
        }
    }
}
