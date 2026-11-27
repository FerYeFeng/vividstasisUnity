"""Serialize the original character list as an overlay on the existing menu."""
import hashlib
import json
import pathlib
import shutil
from author_worldcross import PROJECT, author

CONTROLLER = "71fcb4bd914b475ba57d65b9122bd301"


def layout():
    data = json.loads((PROJECT/"Assets/StreamingAssets/Characters/characters.json").read_text())
    nodes,bindings = [],[]

    def node(name,parent,kind="node",rect=(0,0,320,180),**values):
        x,y,w,h = rect
        nodes.append(dict(name=name,parent=parent,kind=kind,x=x,y=y,width=w,height=h,
                          pivotX=0,pivotY=1,**values))
        return name

    def bind(field,names,component):
        array = isinstance(names,list)
        bindings.append(dict(field=field,names=names if array else [names],component=component,array=array))

    def text(name,parent,rect,value="",**values):
        return node(name,parent,"text",rect,text=value,font="fnt_phosphor",**values)

    root = node("Characters","@menu","mask",active=False)
    bind("view",root,"go")
    for i,entry in enumerate(data["portraits"]):
        row = node("CharacterRow"+str(i),root,rect=(14,77+30*i,120,25))
        node("CharacterBorder"+str(i),row,"raw",(0,0,120,25),texture="sp_cs_borders",frame=entry["border"],assetFolder="Shop")
        text("CharacterName"+str(i),row,(0,4,120,10),entry["name"],align=1)
        text("CharacterSubtype"+str(i),row,(0,14,120,10),entry["subtype"],align=1,color=[.5,.5,.5,1])
        node("CharacterEquipped"+str(i),row,"raw",(4,4,7,17),texture="sp_set",active=i == 0)
        node("CharacterButton"+str(i),row,"button",(0,0,120,25),color=[0,0,0,0])
    for field,prefix,component in [("rows","CharacterRow","rect"),("borders","CharacterBorder","raw"),
        ("names","CharacterName","text"),("subtypes","CharacterSubtype","text"),
        ("equipped","CharacterEquipped","raw"),("buttons","CharacterButton","button")]:
        bind(field,[prefix+str(i) for i in range(len(data["portraits"]))],component)
    node("CharacterBack",root,"button",(1,1,18,16),color=[0,0,0,0])
    text("CharacterBackLabel","CharacterBack",(0,0,18,16),"<",align=4)
    bind("back","CharacterBack","button")
    node("CharacterEffects","@controller","audio",(0,0,0,0))
    bind("effects","CharacterEffects",82)
    return dict(nodes=nodes,bindings=bindings)


def main():
    target = PROJECT/"Assets/Original/Characters"
    target.mkdir(exist_ok=True)
    for image in (PROJECT/"Assets/StreamingAssets/Characters").glob("*.png"):
        copied = target/image.name
        shutil.copyfile(image,copied)
        meta = pathlib.Path(str(copied)+".meta")
        if not meta.exists():
            ident = hashlib.md5(("vivid-characters/"+image.name).encode()).hexdigest()
            meta.write_text("fileFormatVersion: 2\nguid: "+ident+"\nTextureImporter:\n  serializedVersion: 13\n  mipmaps:\n    enableMipMap: 0\n  textureSettings:\n    filterMode: 0\n  nPOTScale: 0\n  maxTextureSize: 8192\n  textureCompression: 0\n  textureType: 0\n",encoding="utf-8")
    spec = layout()
    (PROJECT/"Assets/StreamingAssets/Characters/layout.json").write_text(json.dumps(spec,indent=2),encoding="utf-8")
    config = dict(firstId=9400000000,assetFolder="Characters",script=CONTROLLER,binding="characters",
                  standalone="Characters",root="Characters",parents={"@menu":"mainMenu"})
    report = [author(path,spec,config) for path in sorted((PROJECT/"Assets/Scenes").glob("*.unity"))]
    (PROJECT/"Verification/characters-authoring.json").write_text(json.dumps(report,indent=2),encoding="utf-8")
    print(json.dumps(report))


if __name__ == "__main__":
    main()
