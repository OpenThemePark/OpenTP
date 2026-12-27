"""Inc. Enumerate seat node 0x80 frames of SAM-selected Bumper vehicles."""
from pathlib import Path
import math,re,struct,json

def mul(l,r):
    return [sum(l[i*4+k]*r[k*4+j] for k in range(4)) for i in range(4) for j in range(4)]
def markers(path):
    b=path.read_bytes()
    m,f,n=struct.unpack_from('<3H',b,0x44)
    p,q,_,t=struct.unpack_from('<4I',b,0x70)
    for i in range(n):
        flags,number=struct.unpack_from('<II',b,t+i*20)
        if not flags&0x80:continue
        pos=p+(f+i)*160 if f+i<m else q+(f+i-m)*88
        node_flags=struct.unpack_from('<I',b,pos)[0]
        M=[int(j%5==0) for j in range(16)]
        seen=set()
        while pos:
            assert pos not in seen
            seen.add(pos)
            M=mul(M,struct.unpack_from('<16f',b,pos+16))
            pos=struct.unpack_from('<I',b,pos+4)[0]
        yield dict(seat=number,node=hex(node_flags),kind=hex(flags),x=M[0:3],y=M[4:7],z=M[8:11],position=M[12:15])
if __name__=='__main__':
    root=Path('extracted/Data/levels')
    result={}
    for f in root.glob('*/rides/*/*.[sS][aA][mM]'):
        s=f.read_text('latin1')
        if not re.search(r'(?im)^\s*Bumper\.BumperType\s+-',s):continue
        children={p.name.lower():p for p in f.parent.iterdir()}
        for name in re.findall(r'(?im)^\s*SupplementalMeshes\[\d+\].FileName\s+"([^"]+)"',s):
            if name.lower() not in children:continue
            path=children[name.lower()]
            seats=list(markers(path))
            if seats:result[str(path.relative_to(root))]=seats
    print(json.dumps(result,indent=2,sort_keys=True))
