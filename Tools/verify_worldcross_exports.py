"""Inspect the installed Steam DLL's PE export table without loading it."""
import pathlib
import re
import struct

PROJECT=pathlib.Path(__file__).resolve().parents[1]


def exports(path):
    data=path.read_bytes()
    def u32(offset): return struct.unpack_from("<I",data,offset)[0]
    pe=u32(0x3c)
    assert data[pe:pe+4]==b"PE\0\0"
    sections,optional_size=struct.unpack_from("<H12xH",data,pe+6)
    optional=pe+24
    assert struct.unpack_from("<H",data,optional)[0]==0x20b,"expected x64 Steam DLL"
    table=optional+optional_size
    def offset(rva):
        for i in range(sections):
            size,address,raw_size,raw=struct.unpack_from("<IIII",data,table+i*40+8)
            if address<=rva<address+max(size,raw_size): return raw+rva-address
        raise ValueError("unmapped PE RVA")
    directory=offset(u32(optional+112))
    count=u32(directory+24)
    pointers=offset(u32(directory+32))
    result=set()
    for i in range(count):
        start=offset(u32(pointers+i*4))
        result.add(data[start:data.index(b"\0",start)].decode("ascii"))
    return result


if __name__=="__main__":
    source=(PROJECT/"Assets/Scripts/WorldcrossSteam.cs").read_text()
    required=set(re.findall(r"static extern [\w<>]+ (SteamAPI_\w+)\(",source))
    found=exports(PROJECT/"Assets/Plugins/Worldcross/x86_64/steam_api64.dll")
    assert required and not required-found,sorted(required-found)
    print("PASS: all "+str(len(required))+" Steam native exports exist; DLL was not loaded and Steam was not initialized.")
