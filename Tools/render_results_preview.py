"""Offline layout preview with illustrative values, never a runtime capture or saved record."""
import json
from PIL import Image, ImageDraw
from author_results import layout, PROJECT
from render_rating_preview import label
from render_original_backgrounds import room_background


def render(detailed=False):
    spec=layout()
    canvas,_=room_background("scene_results_2023","Results",2)
    positions={"@results":(0,0,True)}
    title=json.loads((PROJECT/"Assets/StreamingAssets/Rating/titles.json").read_text())["titles"][0]
    overrides={"PlayerName":"A","ResultTitle":"LORELEI","ResultArtist":"Camellia","ResultDifficulty":"FINALE",
        "ResultLevel":"14+","ResultScore":"1010000","ResultGrade":"VS","ResultRecord":"0",
        "ResultStat0":"3000","ResultStat1":"MAX","ResultStat2":"1000","ResultStat3":"Extra",
        "PlayerTitle":title["name"] if title["drawName"] else ""}
    for n in spec["nodes"]:
        if n["parent"] not in positions: continue
        px,py,active=positions[n["parent"]]
        active=active and n.get("active",True)
        if n["name"]=="ResultSimpleJudges": active=not detailed
        if n["name"]=="ResultDetailedJudges": active=detailed
        x,y=px+n["x"],py+n["y"]
        positions[n["name"]]=(x,y,active)
        if not active: continue
        if n["kind"]=="raw":
            if n["name"]=="ResultsBackdrop": continue
            sprite=n.get("texture")
            folder="Results"
            frame=1 if n["name"]=="ResultJudgeWindow" and detailed else 2 if n["name"]=="ResultSongWindow" else n.get("frame",0)
            if n["name"]=="ResultJacket": sprite="collab_7boss"; folder="Library/Art"; frame=None
            if n["name"]=="PlayerTitleIcon": sprite=title["sprite"]; folder="Rating"
            if not sprite: continue
            path=PROJECT/"Assets/StreamingAssets"/folder/(sprite+(("_"+str(frame)) if frame is not None else "")+".png")
            image=Image.open(path).convert("RGBA").resize((int(n["width"]),int(n["height"])),Image.Resampling.NEAREST)
            canvas.alpha_composite(image,(int(x),int(y)))
        if n["kind"]=="text":
            value=overrides.get(n["name"],n.get("text",""))
            color=tuple(round(c*255) for c in n.get("color",[1,1,1,1]))
            if n.get("outline"):
                radius=n["outline"]
                offsets=[(-radius,-radius),(0,-radius),(radius,-radius),(-radius,radius),
                    (0,radius),(radius,radius),(-radius,0),(radius,0)]
                if n.get("shadow"):
                    for dx,dy in offsets+[(0,0)]:
                        label(canvas,value,x+dx+1,y+dy+1,n["width"],n.get("align",0),n["font"],(64,64,64,255))
                outline=(0,0,0,255) if n["name"] in ("ResultDifficulty","ResultLevel") else (128,128,128,255)
                for dx,dy in offsets:
                    label(canvas,value,x+dx,y+dy,n["width"],n.get("align",0),n["font"],outline)
            label(canvas,value,x,y,n["width"],n.get("align",0),n["font"],color)
    output=PROJECT/("Verification/results-preview/"+("detailed" if detailed else "normal")+".png")
    output.parent.mkdir(exist_ok=True)
    canvas.convert("RGB").resize((1280,720),Image.Resampling.NEAREST).save(output)
    return str(output)


if __name__=="__main__":
    print(json.dumps(dict(previews=[render(),render(True)],runtimeCapture=False,savedScores=False)))
