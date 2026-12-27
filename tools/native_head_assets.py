"""Inc: read-only head variant and animation inventory. No assets exported."""
from pathlib import Path
import struct
def inflate(b):
    assert b[:2]==bytes((16,251))
    n=int.from_bytes(b[2:5],'big')
    k=5
    out=bytearray()
    while k<len(b):
        c=b[k];k+=1
        if c>=224:
            l=c&3 if c>=252 else ((c&31)+1)*4
            out.extend(b[k:k+l]);k+=l
            if c>=252:break
            continue
        if c<128:
            l=c&3;length=((c>>2)&7)+3;dist=((c&96)<<3)+b[k]+1;k+=1
        elif c<192:
            l=b[k]>>6;length=(c&63)+4;dist=((b[k]&63)<<8)+b[k+1]+1;k+=2
        else:
            l=c&3;length=((c&12)<<6)+b[k+2]+5;dist=((c&16)<<12)+(b[k]<<8)+b[k+1]+1;k+=3
        out.extend(b[k:k+l]);k+=l
        for i in range(length):out.append(out[-dist])
    assert n==len(out)
    return bytes(out)
def heads():
    b=Path("OGData/Data/esprites.wad").read_bytes()
    for i in range(struct.unpack_from('<I',b,72)[0]):
        n,l,o,s,c,d=struct.unpack_from('<6I',b,92+i*40)
        name=b[n:n+l-1].decode().replace(chr(92),'/')
        if '/' in name:folder,name=name.rsplit('/',1)
        if 'heads' in folder.lower():
            data=inflate(b[o:o+s]) if c==4 else b[o:o+s]
            assert len(data)==d
            yield folder,name,data
if __name__=='__main__':
    for folder,name,data in heads():
        if name.lower().endswith('.esp'):
            items=[(i,*struct.unpack_from('<HBB',data,o)) for i,o in enumerate(range(270,len(data)-3,4)) if data[o+2]]
            print(folder,name,items)
        else:
            print(folder,name,struct.unpack_from('<HHI',data),struct.unpack_from('<IHHhhii',data,1032))
