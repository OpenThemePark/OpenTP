"""Independent 0065c320 boundary probe: real reads, not just return values."""
import hashlib
import json
from pathlib import Path
import struct
import sys
import pefile
import unicorn as u
from unicorn.x86_const import UC_X86_REG_EIP, UC_X86_REG_ESP, UC_X86_REG_EAX
from decompilation_progress import EXPECTED_SHA256

raw = Path(sys.argv[1] if len(sys.argv)>1 else 'OGData/Game.exe').read_bytes()
if hashlib.sha256(raw).hexdigest() != EXPECTED_SHA256:
    raise ValueError('wrong Game.exe')
pe = pefile.PE(data=raw, fast_load=True)
m = u.Uc(u.UC_ARCH_X86, u.UC_MODE_32)
CODE, DATA, STACK = 0x65c000, 0xae9000, 0x3000000
BASE, ENABLE, END = 0xae9b34, 0xaf3978, CODE+0xff0
m.mem_map(CODE,4096,u.UC_PROT_READ | u.UC_PROT_EXEC)
m.mem_write(CODE,pe.get_data(CODE-pe.OPTIONAL_HEADER.ImageBase,4096))
m.mem_map(DATA,0xb000,u.UC_PROT_READ | u.UC_PROT_WRITE)
m.mem_map(STACK,4096,u.UC_PROT_READ | u.UC_PROT_WRITE)
serials = [(0x8001+257*i) & 0xffff for i in range(120)]
serials[3], serials[119] = 0, 0xffff
for slot, serial in enumerate(serials):
    m.mem_write(BASE+320*slot+10,struct.pack('<H', serial))
reads=[]


def access(cpu, kind, addr, size, value, context):
    if kind != u.UC_MEM_READ:
        raise ValueError(('unexpected write',hex(addr)))
    reads.append((addr,size))


m.hook_add(u.UC_HOOK_MEM_READ | u.UC_HOOK_MEM_WRITE,access,begin=DATA,end=DATA+0xafff)


def execute(handle, enabled):
    reads.clear()
    m.mem_write(ENABLE,struct.pack('<I',enabled))
    m.mem_write(STACK+256,struct.pack('<II',END,handle))
    m.reg_write(UC_X86_REG_ESP,STACK+256)
    m.reg_write(UC_X86_REG_EAX,0xdeadbeef)
    m.emu_start(0x65c320,END,count=32)
    result=m.reg_read(UC_X86_REG_EAX)
    if m.reg_read(UC_X86_REG_EIP)!=END or m.reg_read(UC_X86_REG_ESP)!=STACK+260:
        raise ValueError('return')
    slot=handle & 0xffff
    expected=[(ENABLE,4)] if handle else []
    accepted=0
    if handle and enabled and slot<len(serials):
        expected.append((BASE+320*slot+10,2))
        accepted=int(serials[slot]==handle>>16)
    if reads!=expected or result!=accepted:
        raise ValueError((handle,enabled,reads,result,expected,accepted))
    return [handle,enabled,result,len(reads)]


handles={0,120,0xffff,0x80010078,0xffffffff}
for i, s in enumerate(serials):
    handles.update([(s<<16)|i,((s^0x8000)<<16)|i])
cases=[execute(h,e) for h in sorted(handles) for e in (0,1,0x80000000)]
print(json.dumps(dict(binary=EXPECTED_SHA256,unicorn=u.__version__,serials=serials,
                      columns=['handle','enabled','eax','data_reads'],cases=cases),separators=(',',':')))
