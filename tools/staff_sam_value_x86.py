"""Feed the original MaxExperience line to the bound native parser, no file backend."""
import hashlib,json,struct,sys
from pathlib import Path
from unittest.mock import patch
from unicorn import Uc,UC_HOOK_MEM_WRITE
from unicorn.x86_const import UC_X86_REG_EAX,UC_X86_REG_ECX,UC_X86_REG_EIP,UC_X86_REG_ESP
from token45_reader_x86 import mapped_pe, STACK, require
import staff_sam_binding_x86 as binding


def run(image,line,want):
    instances=[]
    def factory(*args):
        instances.append(Uc(*args))
        return instances[-1]
    with patch.object(binding,'Uc',factory):
        binding.run(image,0x5000000)
    u,=instances
    sp,buf,name,end=STACK+32768,STACK+4096,STACK+2048,0x401000
    target=0xa02260
    u.mem_write(name,b'Standard.sam\0');u.mem_write(buf,line+b'\0')
    u.mem_write(sp,struct.pack('<4I',end,name,buf,1))
    u.mem_write(target-4,b'\xa5'*12)
    writes=[]
    def record(cpu,access,a,size,value,data):
        writes.append([cpu.reg_read(UC_X86_REG_EIP),a,size,value])
    u.hook_add(UC_HOOK_MEM_WRITE,record,begin=target-4,end=target+7)
    u.reg_write(UC_X86_REG_ESP,sp);u.reg_write(UC_X86_REG_ECX,0xa01a60)
    try: u.emu_start(0x40a5ce,end,count=500000)
    except Exception as e: raise RuntimeError((hex(u.reg_read(UC_X86_REG_EIP)),writes)) from e
    require(u.reg_read(UC_X86_REG_EIP)==end and u.reg_read(UC_X86_REG_ESP)==sp+16,'parser return')
    require(u.reg_read(UC_X86_REG_EAX)==1,'parse status')
    require(bytes(u.mem_read(target-4,12))==struct.pack('<III',0xa5a5a5a5,want,0xa5a5a5a5),str(writes))
    require(writes==[[0x41a256,target,4,want]],'writer')
    return writes


if __name__=='__main__':
    digest,image=mapped_pe(sys.argv[1])
    raw=Path(sys.argv[2]).read_bytes();sha=hashlib.sha256(raw).hexdigest()
    require(sha=='8966c8647104feb1878ff3c3d43f3b2ac6dc89856570f9aa5a5a0bf040e6749e','SAM hash')
    line,=[v for v in raw.splitlines(True) if v.startswith(b'AllStaffConstants.MaxExperience\t')]
    print(json.dumps(dict(binary=digest,sam=sha,original=run(image,line,100000),changed=run(image,line.replace(b'100000',b'76543'),76543))))
