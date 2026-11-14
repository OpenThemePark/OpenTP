#!/usr/bin/env python3
"""SHA-bound original-instruction structural oracle; never generates terrain.

Runs 004a6e50's accepted HMP-cache branch and 004d6f20's 0xdd model
relocation. IO/allocation are fixture services reading caller-selected immutable
asset bytes. No geometry rasterizer, Windows runtime, x87 claim, or runtime-ID
mapping is implied. Manifests contain {kind: hmp|model, path, source} rows.
"""
import argparse
import hashlib
import json
from pathlib import Path
import struct
import pefile
import unicorn
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_EIP, UC_X86_REG_ESP

SHA = '6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7'
REPO = Path(__file__).resolve().parents[1]
STACK, HEAP, OWNER, WRAPPER, DESCRIPTOR, STOP = 0x2000000, 0x3000000, 0x5000000, 0x5001000, 0x5002000, 0x5003000


def require(ok, message):
    if not ok:
        raise ValueError(message)


def digest(b):
    return hashlib.sha256(b).hexdigest()


def u32(b, offset=0):
    return struct.unpack_from('<I', b, offset)[0]


def run(image, row):
    data = Path(row['path']).read_bytes()
    kind = row['kind']
    require(kind in ('hmp', 'model'), 'unknown manifest kind')
    uc = Uc(UC_ARCH_X86, UC_MODE_32)
    uc.mem_map(0x400000, (len(image) + 4095) & ~4095)
    uc.mem_write(0x400000, image)
    uc.mem_map(STACK, 0x10000)
    uc.mem_map(HEAP, (len(data) + 0x3000) & ~4095)
    uc.mem_map(OWNER, 0x4000)
    uc.mem_write(OWNER + 8, struct.pack('<I', WRAPPER))
    uc.mem_write(WRAPPER + 4, struct.pack('<I', DESCRIPTOR))
    calls = []
    instructions = 0
    allocated = False
    base = HEAP + 0x100

    def read32(addr):
        return u32(uc.mem_read(addr, 4))

    def ret(value):
        esp = uc.reg_read(UC_X86_REG_ESP)
        uc.reg_write(UC_X86_REG_EAX, value & 0xffffffff)
        uc.reg_write(UC_X86_REG_EIP, read32(esp))
        uc.reg_write(UC_X86_REG_ESP, esp + 4)

    def hook(machine, address, size, unused):
        nonlocal instructions, allocated
        instructions += 1
        require(instructions <= 500000, 'instruction budget exceeded')
        if address == STOP:
            machine.emu_stop()
            return
        esp = machine.reg_read(UC_X86_REG_ESP)
        arg = lambda n: read32(esp + 4 + 4*n)
        if address == 0x4038a0:  # 00770800: archive-aware fopen fixture
            calls.append('open'); ret(1)
        elif address == 0x4039b3:  # 004d9d00: file size
            calls.append('size'); ret(len(data))
        elif address == 0x402cf2:  # 004b6df0: allocation
            require(not allocated and arg(0) <= len(data) + 8, 'unexpected allocation/generation')
            allocated = True
            calls.append('allocate'); ret(base)
        elif address == 0x407950:  # 00770aa0: fread
            require(arg(1) == len(data) and arg(2) == 1, 'unexpected fread shape')
            calls.append('read'); machine.mem_write(arg(0), data); ret(1)
        elif address == 0x405ef7:  # 00770ad0: close
            calls.append('close'); ret(0)
        elif address == 0x8714e0 and kind == 'model':  # strchr, exact byte search
            p, char = arg(0), arg(1) & 255
            result = 0
            for index in range(len(data)):
                b = machine.mem_read(p + index, 1)[0]
                if b == char:
                    result = p + index; break
                if b == 0:
                    break
            else:
                raise ValueError('unterminated model string')
            ret(result)
        else:
            allowed = (0x4a6e50 <= address <= 0x4a7087) if kind == 'hmp' else (0x4d6f20 <= address <= 0x4d7650)
            require(allowed, f'unadmitted instruction {address:#x}: cache regeneration or engine boundary')

    uc.hook_add(UC_HOOK_CODE, hook)
    if kind == 'hmp':
        require(len(data) >= 48 and u32(data) == 0xab1e0003 and u32(data, 4) == 0x640005, 'not native HMP')
        width, depth = struct.unpack_from('<HH', data, 8)
        args = [OWNER, width, depth, 0x5003100, 0, 0]
        entry = 0x4a6e50
    else:
        require(len(data) >= 0xb8 and u32(data) == 0x1cd15d46 and u32(data, 4) == 0xdd, 'not admitted 0xdd model')
        args = [0x5003100, 2]
        entry = 0x4d6f20
    sp = STACK + 0x8000
    uc.mem_write(sp, struct.pack('<' + 'I' * (1 + len(args)), STOP, *args))
    uc.reg_write(UC_X86_REG_ESP, sp)
    uc.emu_start(entry, STOP + 1, count=500001)
    require(uc.reg_read(UC_X86_REG_EIP) == STOP, 'oracle did not return')
    require(calls == ['open', 'size', 'allocate', 'read', 'close'], 'unexpected IO order')
    result = dict(source=row.get('source'), kind=kind, input_sha256=digest(data), instructions=instructions, calls=calls)
    if kind == 'hmp':
        require(read32(OWNER + 0xcc) == base, 'owner +cc is not loaded HMP')
        expected = bytearray(data)
        for cell in (12, 16, 20):
            struct.pack_into('<I', expected, cell, u32(data, cell) + base)
        require(bytes(uc.mem_read(base, len(data))) == expected, 'HMP bytes differ beyond three relocation cells')
        require(bytes(uc.mem_read(DESCRIPTOR + 0x80, 24)) == data[0x18:0x30], 'descriptor bounds copy mismatch')
        samples = u32(data, 16)
        result.update(width=width, depth=depth, sample_file_offset=samples,
                      sample_sha256=digest(bytes(uc.mem_read(base + samples, width*depth))))
    else:
        require(uc.reg_read(UC_X86_REG_EAX) == base, 'model rejected by original loader')
        record = u32(data, 0x78)
        require(read32(base + 0x78) == base + record, 'model +78 did not relocate from file-relative offset')
        require(bytes(uc.mem_read(base + record + 0x40, 12)) == data[record + 0x40:record + 0x4c], 'descriptor triple bits changed')
        result.update(record_file_offset=record, triple_bits=[read32(base + record + cell) for cell in (0x40, 0x44, 0x48)])
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--manifest', required=True, type=Path)
    parser.add_argument('--output', required=True, type=Path)
    args = parser.parse_args()
    require(unicorn.__version__ == '2.1.4' and pefile.__version__ == '2024.8.26', 'oracle dependency versions differ')
    pe = (REPO / 'OGData/Game.exe').read_bytes()
    require(digest(pe) == SHA, 'original PE SHA-256 mismatch')
    image = pefile.PE(data=pe).get_memory_mapped_image()
    rows = json.loads(args.manifest.read_text())
    results = [run(image, row) for row in rows]
    report = dict(pe_sha256=SHA, backend='Unicorn 2.1.4 x86-32 original instructions; fixture IO/allocation',
                  hmp_count=sum(r['kind'] == 'hmp' for r in results),
                  model_count=sum(r['kind'] == 'model' for r in results), results=results)
    with args.output.open('x') as f:
        json.dump(report, f, indent=2)
    require(json.loads(args.output.read_text()) == report, 'output readback mismatch')
    print(json.dumps({k: v for k, v in report.items() if k != 'results'}))


if __name__ == '__main__':
    main()
