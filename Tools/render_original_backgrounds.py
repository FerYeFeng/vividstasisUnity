"""Software reference for extracted room backgrounds, not a Unity GPU capture."""
import json
import pathlib
import numpy as np
from PIL import Image

PROJECT=pathlib.Path(__file__).resolve().parents[1]
ROOT=PROJECT/"Assets/StreamingAssets"
U,V=np.meshgrid((np.arange(320)+.5)/320,1-(np.arange(180)+.5)/180)


def sample(image,u,v,repeat=True,linear=False):
    height,width=image.shape[:2]
    x=u*width-.5
    y=(1-v)*height-.5
    def fetch(ix,iy):
        if repeat:
            ix=ix%width; iy=iy%height
        else:
            ix=np.clip(ix,0,width-1); iy=np.clip(iy,0,height-1)
        return image[iy,ix]
    if not linear:
        return fetch(np.floor(x+.5).astype(int),np.floor(y+.5).astype(int))
    ix=np.floor(x).astype(int); iy=np.floor(y).astype(int)
    fx=(x-ix)[...,None]; fy=(y-iy)[...,None]
    return (fetch(ix,iy)*(1-fx)+fetch(ix+1,iy)*fx)*(1-fy)+(fetch(ix,iy+1)*(1-fx)+fetch(ix+1,iy+1)*fx)*fy


def texture(folder,name):
    return np.asarray(Image.open(ROOT/folder/(name+"_0.png")).convert("RGBA"),dtype=float)/255


def room_background(room_name,folder,time):
    rooms=json.loads((ROOT/"OriginalScenes/rooms.json").read_text())["rooms"]
    room=next(r for r in rooms if r["name"]==room_name)
    layers=[l for l in room["layers"] if l["LayerType"]==1 and l["IsVisible"] and l["Data"].get("Sprite")]
    layers.sort(key=lambda l:l["LayerDepth"],reverse=True)
    canvas=Image.new("RGBA",(320,180),(0,0,0,255))
    reports=[]
    for layer in layers:
        name=layer["Data"]["Sprite"]
        path=ROOT/folder/(name+"_0.png")
        if not path.exists():
            # The result room's two rain gradients sit behind an opaque 320x992
            # main-menu sprite; their absence cannot change the reference image.
            assert room_name=="scene_results_2023" and name=="sp_raingrad"
            continue
        image=texture(folder,name)
        height,width=image.shape[:2]
        data=layer["Data"]
        x=layer["XOffset"]+data["XOffset"]+layer["HSpeed"]*time*60
        y=layer["YOffset"]+data["YOffset"]+layer["VSpeed"]*time*60
        su=U*320/width-x/width
        sv=1-(1-V)*180/height+y/height
        rgba=sample(image,su,sv)
        inside=(np.ones(U.shape,dtype=bool) if data["TiledHorizontally"] else (su>=0)&(su<=1))
        inside&=(np.ones(U.shape,dtype=bool) if data["TiledVertically"] else (sv>=0)&(sv<=1))
        rgba[~inside]=0
        if layer.get("EffectEnabled") and layer.get("EffectType")=="_filter_heathaze":
            fields={}
            for p in layer["EffectProperties"]:
                if p["Kind"]==0: fields.setdefault(p["Name"],[]).append(float(p["Value"]))
            noise=texture(folder,"_filter_heathaze_noise_sprite")
            nh,nw=noise.shape[:2]
            offset=np.zeros((180,320,2))
            for index in (1,2):
                scale=fields["g_Distort"+str(index)+"Scale"]
                speed=fields["g_Distort"+str(index)+"Speed"][0]
                amount=fields["g_Distort"+str(index)+"Amount"][0]
                coordU=U*320/nw/scale[0]
                coordV=V*180/nh/scale[1]+speed*time
                offset+=(sample(noise,coordU,coordV,linear=True)[...,:2]-.5)*amount
            spread=fields["g_ChromaSpreadAmount"][0]
            red=sample(rgba,U+offset[...,0]/320*(1+spread),V+offset[...,1]/180*(1+spread),repeat=False)
            green=sample(rgba,U+offset[...,0]/320*(1+spread*.5),V+offset[...,1]/180*(1+spread*.5),repeat=False)
            blue=sample(rgba,U+offset[...,0]/320,V+offset[...,1]/180,repeat=False)
            rgba=np.stack((red[...,0],green[...,1],blue[...,2],red[...,3]),axis=-1)
        rgba[...,3]*=((data["Color"]>>24)&255)/255
        rendered=Image.fromarray(np.clip(np.round(rgba*255),0,255).astype(np.uint8),"RGBA")
        canvas.alpha_composite(rendered)
        reports.append(dict(name=name,depth=layer["LayerDepth"],x=x,y=y,effect=layer.get("EffectType")))
    return canvas,reports


if __name__=="__main__":
    output=PROJECT/"Verification/background-reference"
    output.mkdir(exist_ok=True)
    report=[]
    for room,folder in [("scene_results_2023","Results"),("scene_multiplayer_lobby","Worldcross")]:
        images=[]
        for time in (0,2,7):
            image,layers=room_background(room,folder,time)
            path=output/(room+"-"+str(time)+".png")
            image.resize((1280,720),Image.Resampling.NEAREST).save(path)
            images.append(np.asarray(image))
            report.append(dict(room=room,time=time,layers=layers,path=str(path)))
        assert not np.array_equal(images[0],images[1]),room+" has no moving background"
        assert np.unique(images[1].reshape(-1,4),axis=0).shape[0]>64,room+" is blank or flat"
    (output/"report.json").write_text(json.dumps(dict(softwareReference=True,gpuVerified=False,frames=report),indent=2))
    print("PASS: extracted results/Worldcross layer geometry, motion and heat-haze software references.")
