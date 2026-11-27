"""Raster evidence of original character-list placement; not a runtime capture."""
import json
from PIL import Image, ImageChops
from author_worldcross import PROJECT
from render_shop_preview import text_layer

data = json.loads((PROJECT/"Assets/StreamingAssets/Characters/characters.json").read_text())


def render(cursor,selected):
    canvas = Image.new("RGBA",(320,180),(0,0,0,255))
    portrait = data["portraits"][selected]
    image = Image.open(PROJECT/f"Assets/StreamingAssets/Shop/sp_cs_{portrait['sprite']}_0.png").convert("RGBA")
    image = image.resize((round(image.width*.166),round(image.height*.166)),Image.Resampling.BILINEAR)
    canvas.alpha_composite(image,(0,0))
    # Only list and portrait composition is shown; animated menu background is not simulated.
    for index,entry in enumerate(data["portraits"]):
        x,y = 24 if index == cursor else 14,77+30*(index-cursor)
        if y+25 < 0 or y >= 180:
            continue
        border = Image.open(PROJECT/f"Assets/StreamingAssets/Shop/sp_cs_borders_{entry['border']}.png").convert("RGBA")
        canvas.alpha_composite(border,(x,y))
        for text,dy,color in [(entry["name"],4,(255,255,255,255)),(entry["subtype"],14,(128,128,128,255))]:
            node = dict(text=text,font="fnt_phosphor",width=120,height=10,align=1)
            label,offset = text_layer(node,color)
            canvas.alpha_composite(label,(x,y+dy+offset))
        if index == selected:
            marker = Image.open(PROJECT/"Assets/StreamingAssets/Characters/sp_set_0.png").convert("RGBA")
            canvas.alpha_composite(marker,(x+4,y+4))
    destination = PROJECT/"Verification/characters-preview"
    destination.mkdir(exist_ok=True)
    path = destination/("portrait-"+str(selected)+".png")
    canvas.convert("RGB").resize((1280,720),Image.Resampling.NEAREST).save(path)
    print(path)


if __name__ == "__main__":
    render(0,0)
    render(15,15)
    render(25,25)
