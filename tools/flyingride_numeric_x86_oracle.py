#!/usr/bin/env python3
"""SHA-bound original-instruction numeric capture; no synthetic trigonometry.

Unicorn 2.1.4 executes the initializer and sqrt/ftol instructions. --native-x87
also runs a purpose-built Linux i386 ELF containing the same admitted PE image,
with only allocation and the post-sqrt continuation replaced by harness stubs.
Native capture is necessary: Unicorn FSIN/FPATAN use host double libm.
"""
from __future__ import annotations
import argparse
import base64
import hashlib
import json
import os
from pathlib import Path
import platform
import re
import struct
import subprocess
import tempfile
from importlib.metadata import version
import pefile
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_EDX, UC_X86_REG_ESP, UC_X86_REG_EIP, UC_X86_REG_FPCW

ROOT = Path(__file__).resolve().parents[1]
SHA = '6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7'
TABLE, STACK, STOP, RUNNER = 0x3000000, 0x4000000, 0x400f000, 0x2000000
INIT, FTOL, SQRT, AFTER_SQRT = 0x6b1ea0, 0x86fab0, 0x6b2780, 0x6b278b
FTOL_BITS = [0, 0x8000000000000000, 0x3ff8000000000000, 0xbff8000000000000,
             0x41e0000000000000, 0x41f0000000000000, 0xc1f0000000100000,
             0x43e0000000000000, 0xc3e0000000000000, 0x7ff0000000000000,
             0xfff0000000000000, 0x7ff8000000000000, 0xfff8000000000000]

def require(ok, message):
    if not ok:
        raise RuntimeError(message)

def load():
    for package, expected in [('unicorn', '2.1.4'), ('pefile', '2024.8.26')]:
        require(version(package) == expected, f'{package}: expected {expected}')
    data = (ROOT / 'OGData/Game.exe').read_bytes()
    require(hashlib.sha256(data).hexdigest() == SHA, 'Game.exe SHA mismatch')
    pe = pefile.PE(data=data)
    image = bytearray(pe.get_memory_mapped_image())
    image.extend(bytes(pe.OPTIONAL_HEADER.SizeOfImage - len(image)))
    return pe.OPTIONAL_HEADER.ImageBase, image

def inputs():
    # Every nonnegative int32 square boundary, both immediate neighbors, and
    # wrapped signed negatives. No host sqrt is used to generate expected data.
    return sorted({n for k in range(46341) for n in (k*k-1, k*k, k*k+1) if 0 <= n <= 0x7fffffff}
                  | {0x7fffffff, -1, -2, -0x80000000, -123456789})

def unicorn_capture(base, image, values, cw):
    uc = Uc(UC_ARCH_X86, UC_MODE_32)
    uc.mem_map(base, (len(image)+4095)&~4095)
    uc.mem_write(base, bytes(image))
    uc.mem_map(TABLE, 0x5000)
    uc.mem_map(STACK, 0x10000)
    def hook(machine, address, size, data):
        if address == 0x7cbb70:
            sp = machine.reg_read(UC_X86_REG_ESP)
            require(struct.unpack('<I', machine.mem_read(sp+4,4))[0] == 0x4000, 'allocation size')
            target = struct.unpack('<I', machine.mem_read(sp,4))[0]
            machine.reg_write(UC_X86_REG_EAX,TABLE)
            machine.reg_write(UC_X86_REG_ESP,sp+4)
            machine.reg_write(UC_X86_REG_EIP,target)
        elif not (INIT <= address <= 0x6b1f1e or FTOL <= address <= 0x86fad6
                  or SQRT <= address < AFTER_SQRT):
            raise RuntimeError(f'execution escaped whitelist: {address:08x}')
    uc.hook_add(UC_HOOK_CODE,hook)
    def start(address, end):
        uc.reg_write(UC_X86_REG_FPCW,cw)
        uc.emu_start(address,end,count=300000)
        require(uc.reg_read(UC_X86_REG_EIP)==end,'instruction cap reached')
    sp=STACK+0x8000
    uc.reg_write(UC_X86_REG_ESP,sp)
    uc.mem_write(sp,struct.pack('<I',STOP))
    start(INIT,STOP)
    table=bytes(uc.mem_read(TABLE,16384))
    rows=[]
    for n in values:
        uc.reg_write(UC_X86_REG_ESP,sp)
        uc.mem_write(sp+0x18,struct.pack('<i',n))
        start(SQRT,AFTER_SQRT)
        rows.append([n,uc.reg_read(UC_X86_REG_EAX),uc.reg_read(UC_X86_REG_EDX)])
    return table, rows

def native_capture(base, image, values, cw):
    require(platform.system()=='Linux' and platform.machine() in ('x86_64','i386','i686'),
            '--native-x87 requires Linux with i386 ELF execution support')
    mapped=bytearray(image)
    # Sole engine replacement: allocator returns reserved private table storage.
    mapped[0x7cbb70-base:0x7cbb70-base+6]=b'\xb8'+struct.pack('<I',TABLE)+b'\xc3'
    # Stop before movement SHL/branch; original FILD, FSQRT and ftol are intact.
    mapped[AFTER_SQRT-base]=0xc3
    data=bytearray(16384)
    for n in values:
        data.extend(struct.pack('<iII',n,0,0))
    ftol_start=TABLE+len(data)
    for bits in FTOL_BITS:
        data.extend(struct.pack('<QII',bits,0,0))
    code=bytearray()
    def emit(raw): code.extend(raw)
    def mov(reg,n): emit(bytes([0xb8+reg])+struct.pack('<I',n))
    def call(address): mov(0,address); emit(b'\xff\xd0')
    emit(b'\x83\xec\x20\xc7\x04\x24'+struct.pack('<I',cw)+b'\xd9\x2c\x24')
    call(INIT)
    mov(6,TABLE+16384); mov(7,len(values))
    loop=len(code)
    emit(b'\x8b\x06\x89\x44\x24\x14')
    call(SQRT)
    emit(b'\x89\x46\x04\x89\x56\x08\x83\xc6\x0c\x4f\x0f\x85')
    emit(struct.pack('<i',loop-(len(code)+4)))
    mov(6,ftol_start); mov(7,len(FTOL_BITS))
    loop=len(code)
    emit(b'\xdd\x06') # Harness input load; only conversion executes original ftol.
    call(FTOL)
    emit(b'\x89\x46\x08\x89\x56\x0c\x83\xc6\x10\x4f\x0f\x85')
    emit(struct.pack('<i',loop-(len(code)+4)))
    mov(0,4);mov(3,1);mov(1,TABLE);mov(2,len(data));emit(b'\xcd\x80')
    mov(0,1);mov(3,0);emit(b'\xcd\x80')
    segments=[(base,bytes(mapped),7),(RUNNER,bytes(code),5),(TABLE,bytes(data),6)]
    # Standalone ELF32: no interpreter, imports, Windows initialization or game loop.
    header=struct.pack('<16sHHIIIIIHHHHHH',b'\x7fELF\x01\x01\x01'+bytes(9),2,3,1,RUNNER,52,0,0,52,32,3,0,0,0)
    ph=bytearray();body=bytearray();offset=4096
    for address,payload,flags in segments:
        ph.extend(struct.pack('<IIIIIIII',1,offset,address,address,len(payload),len(payload),flags,4096))
        body.extend(payload);pad=(-len(payload))%4096;body.extend(bytes(pad));offset+=len(payload)+pad
    elf=header+ph+bytes(4096-len(header)-len(ph))+body
    scratch = Path(os.environ.get('TMPDIR', str(Path.home()/'.hermes/cache/scratch')))
    scratch.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='opentpi-native-numeric-',dir=scratch) as directory:
        path=Path(directory)/'numeric.elf';path.write_bytes(elf);path.chmod(0o700)
        result=subprocess.run([str(path)],capture_output=True,timeout=15,check=True)
    require(len(result.stdout)==len(data),f'native capture length {len(result.stdout)} != {len(data)}')
    blob=result.stdout
    rows=[list(struct.unpack_from('<iII',blob,16384+i*12)) for i in range(len(values))]
    nonfinite=[list(struct.unpack_from('<QII',blob,ftol_start-TABLE+i*16)) for i in range(len(FTOL_BITS))]
    return blob[:16384],rows,nonfinite

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--native-x87',action='store_true')
    parser.add_argument('--check',action='store_true')
    parser.add_argument('--output',type=Path)
    args=parser.parse_args()
    base,image=load();values=inputs()
    # The broad native boundary sweep is cheap; keep instrumented emulation bounded.
    sample=sorted(set(values[::503]+[-0x80000000,-1,0,1,2,3,4,15,16,17,2147395599,2147395600,2147395601,0x7fffffff]))
    utable,urows=unicorn_capture(base,image,sample,0x27f)
    table=utable;report={'exe_sha256':SHA,'unicorn_version':version('unicorn'),'unicorn_sqrt':urows,
                         'unicorn_table_sha256':hashlib.sha256(utable).hexdigest()}
    if args.native_x87:
        table,rows,ftol=native_capture(base,image,values,0x27f)
        table64,rows64,ftol64=native_capture(base,image,values,0x37f)
        require(table==table64,'native sine table differs at PC53/PC64')
        require(rows==rows64 and ftol==ftol64,'native numeric outputs differ at PC53/PC64')
        require(table==utable,'native x87 and Unicorn sine tables differ')
        lookup={r[0]:r for r in rows}
        require(all(lookup[r[0]]==r for r in urows),'native/Unicorn sqrt difference')
        for n,lo,hi in rows:
            if n<0:
                require((lo,hi)==(0,0x80000000),'negative sqrt indefinite contract')
            else:
                require(hi==0 and lo*lo<=n<(lo+1)*(lo+1),'native sqrt floor contract')
        report.update(native_sqrt_rows=rows,native_sqrt_count=len(rows),native_sqrt_sha256=hashlib.sha256(json.dumps(rows,separators=(',',':')).encode()).hexdigest(),
                      native_ftol=ftol,native_control_words=[0x27f,0x37f],native_machine=platform.machine(),
                      native_cpu=next((line.split(':',1)[1].strip() for line in Path('/proc/cpuinfo').read_text().splitlines() if line.startswith('model name')),'unknown'))
    report['sine_table_base64']=base64.b64encode(table).decode()
    report['sine_table_sha256']=hashlib.sha256(table).hexdigest()
    if args.check:
        require(args.native_x87,'--check requires --native-x87, not host-libm-only evidence')
        source=(ROOT/'source/OpenTP.Simulation/FlyingRides/FlyingRideNumericCore.cs').read_text()
        encoded=re.search(r'// BEGIN ORIGINAL SINE TABLE\s*(.*?)\s*// END ORIGINAL SINE TABLE',source,re.S)
        if encoded is None:
            raise RuntimeError('missing embedded original sine table')
        checked=base64.b64decode(''.join(re.findall(r'"([A-Za-z0-9+/=]+)"',encoded.group(1))))
        require(checked==table,'embedded sine table mismatch')
        tests=(ROOT/'source/OpenTP.Simulation.Tests/FlyingRideNumericCoreTests.cs').read_text()
        golden=re.search(r'// BEGIN NUMERIC GOLDENS\s*private const string Goldens = """\s*(.*?)\s*""";\s*// END NUMERIC GOLDENS',tests,re.S)
        if golden is None:
            raise RuntimeError('missing numeric goldens')
        require(json.loads(golden.group(1))=={'exe_sha256':SHA,'sqrt':urows,'ftol':report['native_ftol']},'numeric golden mismatch')
    if args.output:
        with args.output.open('x') as stream: json.dump(report,stream,indent=2)
    print(json.dumps({k:v for k,v in report.items() if k not in ('sine_table_base64','unicorn_sqrt','native_ftol','native_sqrt_rows')},indent=2))

if __name__=='__main__':
    main()
