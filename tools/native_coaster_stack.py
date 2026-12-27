"""Inc. Exercise live instructions that select the stack nodes and position the
next floor. Original MD2 tables and .cos records, synthetic instance pointers
and matrix Y. Stop before updating the display. No patched instructions or hooks.
"""
from collections import Counter
import os
from pathlib import Path
import re
import struct
from native_loop_loft import (EXE_SHA256, EXTRA, IP, SP, asset, control, first, head, model,
                              nodes, handles, matrix, before, put, get, u, sp)
from unicorn.x86_const import (UC_X86_REG_EAX as AX, UC_X86_REG_EBX as BX, UC_X86_REG_ECX as CX, UC_X86_REG_EDX as DX,
                               UC_X86_REG_ESI as SI, UC_X86_REG_EBP as BP)

root = Path(os.environ.get('P', str(Path(__file__).resolve().parents[1])))
md = EXTRA + 0x10000

def run(a, end):
    u.reg_write(SP, sp)
    u.emu_start(a, end, count=1500)
    assert u.reg_read(IP) == end, hex(u.reg_read(IP))

def model_table(raw):
    u.mem_write(md, raw)
    for field in [0x70, 0x74, 0x78, 0x7c]:
        put(md+field,'I',md+get(md+field))
    put(asset+8,'I',model)
    put(model+4,'I',md)
    put(model+0x28,'I',nodes)
    put(nodes+4,'I',handles)
    u.mem_write(control,bytes(0x100))
    put(sp+0x10,'I',asset)
    u.reg_write(SI,control)
    run(0x46ea6a,0x46eb29)
    marker=get(control+0x18)
    assert marker!=0xffffffff and get(get(md+0x7c)+20*marker)&0x100000
    put(handles+20*marker+4,'I',matrix)
    result=[]
    for i in range(get(md+0x48,'H')):
        row=get(md+0x7c)+20*i
        if not get(row)&0x80000: continue
        key=get(row+4)
        assert get(control)&(0x200<<key) and get(control+0x18+4*key)==i
        n=get(md+0x46,'H')+i
        assert n<get(md+0x44,'H')
        result.append((key,get(md+0x70)+160*n))
    assert result
    return result

def check(raw,count):
    records=model_table(raw)
    put(0xa327a4+42*4,'I',asset)
    put(head+0x70,'I',42)
    put(before+0x70,'I',42)
    put(first+0x18,'I',control)
    put(first+0x20,'f',-5.75)
    put(first+0x30,'I',count)
    for k in range(count):
        put(first+0x34+4*k,'I',before)
    for k in range(count):
        # The previous animated stack marker is deliberately distinct from its
        # rail height and from the terrain, to disambiguate all three.
        put(matrix+0x34,'f',20.5+10*k)
        put(before+0x50,'f',99.0)
        put(before+8,'I',0)
        put(head+8,'I',0)
        u.reg_write(BP,first)
        u.reg_write(BX,control)
        u.reg_write(CX,k)
        u.reg_write(SI,head)
        # 00471a95 expects ECX to be the level index and ESI the current head.
        u.reg_write(AX,0)
        run(0x471a95,0x471b11 if k else 0x471b4f)
        assert get(get(md+0x78)+0x44,'f')==(-5.75 if k==0 else 20.5+10*k)
        put(sp+0x1c,'I',k)
        run(0x471b87,0x471e52)
        for key,node in records:
            visible=not bool(get(node)&0x10)
            assert visible=={1:k<count-1,2:k==count-1,3:k>0,4:k==0}[key],(count,k,key,hex(get(node)))
    return sorted(key for key,_ in records)

def corpus():
    counts=Counter()
    for path in (root/'OGData/Data').glob('*[Cc]oasters/*.cos'):
        b=path.read_bytes()
        kind=struct.unpack_from('<i',b,140)[0]
        n=struct.unpack_from('<i',b,12964)[0]
        pos=12968+10*n
        groups={}
        for i in range(n):
            tile=struct.unpack_from('<ii',b,12968+10*i)
            flags,level=struct.unpack_from('<ii',b,pos)
            pos+=28+4*struct.unpack_from('<i',b,pos+24)[0]
            groups.setdefault(tile,[]).append((level,flags&0xc0))
        for rows in groups.values():
            if len(rows)<2:continue
            assert sorted(rows)==[(j,0) for j in range(len(rows))]
            counts[kind,len(rows)]+=1
    return counts

if __name__=='__main__':
    print(EXE_SHA256)
    counts=corpus()
    seen=set()
    for folder in sorted((root/'extracted/Data/levels').glob('*/rides/*')):
        if not folder.is_dir():continue
        files={p.name.lower():p for p in folder.iterdir()}
        if 'coaster.sam' not in files:continue
        sam=files[folder.name.lower()+'.sam'].read_text('latin1')
        kind=int(re.search(r'(?m)^Info\.Id\s+(\d+)',sam)[1])
        sizes={n for ride,n in counts if ride==kind}
        if not sizes:continue
        control_sam=files['coaster.sam'].read_text('latin1')
        filename=re.search(r'asPylonControls\[0\]\.pcMeshFilename\s+"([^"]+)"',control_sam)[1].lower()
        raw=files[filename+'.md2'].read_bytes()
        for n in sorted(sizes|{1}):
            keys=check(raw,n)
            assert keys==([3,4] if kind==3185 else [1])
            if n>1:seen.add((kind,n))
        print(kind,folder.name,keys,sorted(sizes))
    assert seen==set(counts)
    print('STACK_OK cells',sum(counts.values()),'levels',sum(n*v for (_,n),v in counts.items()))
