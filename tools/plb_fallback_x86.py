"""Run the original 004064ec → 004557c0 chain with explicit virtual responders."""
import hashlib
import json
from pathlib import Path
import struct
import sys

import pefile
import unicorn as u
from unicorn.x86_const import (UC_X86_REG_EIP, UC_X86_REG_ESP, UC_X86_REG_EAX,
                               UC_X86_REG_ECX, UC_X86_REG_EDX, UC_X86_REG_ESI,
                               UC_X86_REG_EDI, UC_X86_REG_EBX)
from decompilation_progress import EXPECTED_SHA256

raw = Path(sys.argv[1] if len(sys.argv)>1 else 'OGData/Game.exe').read_bytes()
if hashlib.sha256(raw).hexdigest() != EXPECTED_SHA256:
    raise ValueError('wrong Game.exe')
pe = pefile.PE(data=raw, fast_load=True)
DATA, STACK, STUB = 0x2000000, 0x3000000, 0x4000000
END = 0x455ff0


def probe(mode, replies):
    m = u.Uc(u.UC_ARCH_X86,u.UC_MODE_32)
    for base in (0x406000,0x455000):
        m.mem_map(base,4096,u.UC_PROT_READ | u.UC_PROT_EXEC)
        m.mem_write(base,pe.get_data(base-pe.OPTIONAL_HEADER.ImageBase,4096))
    m.mem_map(STUB,4096,u.UC_PROT_READ | u.UC_PROT_EXEC)
    for base in (DATA,STACK):
        m.mem_map(base,4096,u.UC_PROT_READ | u.UC_PROT_WRITE)
    root, header, first, second = DATA, DATA+32, DATA+64, DATA+96
    objects = [DATA+128+i*32 for i in range(3)]
    args = [DATA+0x200, DATA+0x300]
    def put(addr,*words):
        m.mem_write(addr,struct.pack('<'+'I'*len(words),*words))
    put(root,0 if mode=='null-root' else header)
    put(header+4,0 if mode=='empty' else first)
    put(first,objects[0],second)
    put(second,objects[1],0)
    for i, owner in enumerate(objects):
        put(owner,owner+8)
        put(owner+16,STUB+16*i)
    initial = bytearray(m.mem_read(DATA,4096))
    call_log=[]
    sp=STACK+0xf00
    put(sp,END,*args)
    preserved={UC_X86_REG_ESI:0x11111111, UC_X86_REG_EDI:0x22222222, UC_X86_REG_EBX:0x33333333}
    for reg,value in preserved.items():
        m.reg_write(reg,value)
    m.reg_write(UC_X86_REG_ESP,sp)
    m.reg_write(UC_X86_REG_ECX,root)

    def responder(cpu,pc,size,_):
        pos=cpu.reg_read(UC_X86_REG_ESP)
        ret,a,b,flags=struct.unpack('<4I',cpu.mem_read(pos,16))
        index=(pc-STUB)//16
        if (index>=3 or pc!=STUB+index*16 or cpu.reg_read(UC_X86_REG_ECX)!=objects[index]
                or ret!=0x4557eb or [a,b]!=args or flags!=0x80000001):
            raise ValueError(('virtual ABI',pc,ret,a,b,flags))
        call_log.append([index,a,b,flags,replies[index]])
        if index==0 and mode in ('detach','replace'):
            put(first+4,0)
            if mode=='replace':
                put(second,objects[2])
        cpu.reg_write(UC_X86_REG_EAX,replies[index])
        cpu.reg_write(UC_X86_REG_ECX,0xcccccccc)
        cpu.reg_write(UC_X86_REG_EDX,0xdddddddd)
        cpu.reg_write(UC_X86_REG_ESP,pos+16)
        cpu.reg_write(UC_X86_REG_EIP,ret)

    m.hook_add(u.UC_HOOK_CODE,responder,begin=STUB,end=STUB+4095)
    m.emu_start(0x4064ec,END,count=128)
    expected=[]
    if mode not in ('null-root','empty'):
        expected.append(0)
        if replies[0]!=1:
            expected.append(2 if mode=='replace' else 1)
    if mode in ('detach','replace'):
        struct.pack_into('<I',initial,first+4-DATA,0)
    if mode=='replace':
        struct.pack_into('<I',initial,second-DATA,objects[2])
    if m.mem_read(DATA,4096)!=initial:
        raise ValueError('unexpected fixture mutation')
    actual=m.reg_read(UC_X86_REG_EAX)
    if (m.reg_read(UC_X86_REG_EIP)!=END or m.reg_read(UC_X86_REG_ESP)!=sp+12
            or any(m.reg_read(k)!=v for k,v in preserved.items())
            or [e[0] for e in call_log]!=expected or actual!=int(any(replies[i]==1 for i in expected))):
        raise ValueError((mode,replies,call_log,actual))
    return dict(mode=mode,answers=replies,calls=call_log,eax=actual)


cases=[probe(mode,[0,0,0]) for mode in ('null-root','empty')]
cases.extend(probe('pair',answers) for answers in ([1,0,0],[0,1,0],[2,1,0],[0xffffffff,0,0],[0,2,0]))
cases.extend([probe('detach',[0,1,0]),probe('replace',[0,0,1]),probe('replace',[0,1,0])])
print(json.dumps(dict(binary=EXPECTED_SHA256,unicorn=u.__version__,cases=cases),indent=2))
