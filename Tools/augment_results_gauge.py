"""Serialize the original results life bar alongside existing result objects."""
import copy
import pathlib
from author_worldcross import PROJECT, parse_blocks, ref, guid, yaml
from author_results import CONTROLLER

FIRST=9920000000
if hasattr(yaml,"CSafeLoader"):
    yaml.safe_load=lambda value: yaml.load(value,Loader=yaml.CSafeLoader)
    yaml.safe_dump=lambda value,**kw: yaml.dump(value,Dumper=yaml.CSafeDumper,**kw)


def augment():
    for path in sorted((PROJECT/"Assets/Scenes").glob("*.unity")):
        original=path.read_text(encoding="utf-8")
        blocks=[b for b in parse_blocks(original) if not FIRST<=b[1]<FIRST+10000]
        target_names={"ResultsRateStar","ResultGauge","OriginalResults"}
        templates={}
        for kind,ident,body in blocks:
            if kind==1 and any("m_Name: "+name+"\n" in body for name in target_names):
                go=yaml.safe_load(body)["GameObject"]
                templates[go["m_Name"]]=(ident,go)
        needed={c["component"]["fileID"] for _,go in templates.values() for c in go["m_Component"]}
        data={ident:(kind,yaml.safe_load(body)) for kind,ident,body in blocks if ident in needed}
        parent=templates["OriginalResults"][1]["m_Component"][0]["component"]["fileID"]
        children=data[parent][1]["RectTransform"]["m_Children"]
        children[:]=[c for c in children if not FIRST<=c["fileID"]<FIRST+10000]
        added=[]; fields={}; next_id=FIRST
        for name,template,rect,field in [("ResultGaugeBar","ResultsRateStar",(229,112,65,10),"gaugeBar"),
                                      ("ResultGaugeValue","ResultGauge",(289,113,32,10),"gaugeValue")]:
            new_go=next_id; next_id+=1
            go=copy.deepcopy(templates[template][1])
            go.update(m_Name=name,m_IsActive=0,m_Component=[])
            added.append((1,new_go,dict(GameObject=go)))
            for c in templates[template][1]["m_Component"]:
                old_id=c["component"]["fileID"]
                kind,body=copy.deepcopy(data[old_id])
                item=next(iter(body.values()))
                ident=next_id; next_id+=1
                go["m_Component"].append(dict(component=ref(ident)))
                item["m_GameObject"]=ref(new_go)
                if kind==224:
                    item.update(m_Father=ref(parent),m_Children=[],
                        m_AnchoredPosition=dict(x=rect[0],y=-rect[1]),m_SizeDelta=dict(x=rect[2],y=rect[3]))
                    children.insert(len(children)-1,ref(ident))
                if kind==114:
                    fields[field]=ref(ident)
                    if field=="gaugeBar":
                        item["m_Texture"]=ref(2800000,guid(PROJECT/"Assets/Original/Results/sp_2023res_earningbar_0.png"))
                    else:
                        item.update(value="0",alignment=1,fit=0,m_Color=dict(r=1,g=0,b=0,a=1))
                added.append((kind,ident,body))
        particle_references=[]
        for number in range(128):
            new_go=next_id; next_id+=1
            go=copy.deepcopy(templates["ResultsRateStar"][1])
            go.update(m_Name="ResultParticle"+str(number),m_IsActive=0,m_Component=[])
            added.append((1,new_go,dict(GameObject=go)))
            for c in templates["ResultsRateStar"][1]["m_Component"]:
                kind,body=copy.deepcopy(data[c["component"]["fileID"]])
                item=next(iter(body.values())); ident=next_id; next_id+=1
                go["m_Component"].append(dict(component=ref(ident))); item["m_GameObject"]=ref(new_go)
                if kind==224:
                    item.update(m_Father=ref(parent),m_Children=[],m_AnchoredPosition=dict(x=0,y=0),
                        m_SizeDelta=dict(x=9,y=9),m_Pivot=dict(x=.5,y=.5))
                    children.insert(2+number,ref(ident))
                if kind==114:
                    item["m_Texture"]=ref(2800000,guid(PROJECT/"Assets/Original/pt_diamonddust_0.png"))
                    particle_references.append(ref(ident))
                added.append((kind,ident,body))
        fields["particles"]=particle_references
        fields["particleFrames"]=[ref(2800000,guid(PROJECT/f"Assets/Original/pt_diamonddust_{i}.png")) for i in range(4)]
        changes={parent:yaml.safe_dump(data[parent][1],sort_keys=False,width=200)}
        for kind,ident,body in blocks:
            if kind==114 and CONTROLLER in body:
                item=yaml.safe_load(body); item["MonoBehaviour"].update(fields)
                changes[ident]=yaml.safe_dump(item,sort_keys=False,width=200)
        path.write_text(original[:original.index("--- !u!")]+
            "".join(f"--- !u!{kind} &{ident}\n"+changes.get(ident,body) for kind,ident,body in blocks)+
            "".join(f"--- !u!{kind} &{ident}\n"+yaml.safe_dump(body,sort_keys=False,width=200) for kind,ident,body in added),encoding="utf-8")
    print("Serialized original course result life bars in eight scenes.")


if __name__=="__main__":
    augment()
