#!/usr/bin/env python3
"""Original replay write -> block construction -> seek/read -> clear instructions.

Backend/wrapper initial fields admitted from constructor evidence. Only CRT
allocation/free boundaries are synthetic; block headers/links are native writes.
No production implementation, whole-session replay, or Windows heap claim.
"""
import hashlib
import json
from pathlib import Path
import struct
from importlib.metadata import version
import pefile
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_ESP, UC_X86_REG_EIP
from person_replay_stream_x86_probe import SHA, require

ROOT = Path(__file__).resolve().parents[1]
W, B, HEAP, SRC, DST = 0x2000000, 0x2000100, 0x2000200, 0x2001000, 0x2001200
STACK, STOP, CAP = 0x3000000, 0x2001f00, 8


def run(image, base, size, fail_at=None, overwrite=False):
    u = Uc(UC_ARCH_X86, UC_MODE_32)
    u.mem_map(base, (len(image)+4095) & ~4095)
    u.mem_write(base, image)
    u.mem_map(W, 0x2000)
    u.mem_map(STACK, 0x10000)
    u.mem_write(W, b'\xa5'*0x2000)
    def put(a, v):
        u.mem_write(a, struct.pack('<I', v & 0xffffffff))
    def get(a):
        return struct.unpack('<I', u.mem_read(a, 4))[0]
    put(W, 0x93a0f0)
    put(W+4, B)
    put(B, 0x941a10)
    for off in range(0xc, 0x24, 4):
        put(B+off, 0)
    put(B+0x24, CAP)
    payload = bytes(range(65, 65+size))
    u.mem_write(SRC, payload or b'\xa5')
    initial = bytearray(u.mem_read(W, 0x2000))
    events, allocated, freed = [], [], []
    attempts = 0
    def hook(uc, address, length, user):
        nonlocal attempts
        if address not in (0x86fed9, 0x86fece):
            return
        sp = uc.reg_read(UC_X86_REG_ESP)
        arg = get(sp+4)
        if address == 0x86fed9:
            attempts += 1
            require(arg == CAP+0x14, 'allocation size')
            result = 0 if attempts == fail_at else HEAP+len(allocated)*0x40
            events.append(['allocate', arg, result, get(B+0xc), get(B+0x10), get(B+0x1c), get(B+0x20)])
            if result:
                allocated.append(result)
            uc.reg_write(UC_X86_REG_EAX, result)
        else:
            require(arg in allocated and arg not in freed, 'exactly-once block free')
            freed.append(arg)
            events.append(['free', arg])
            # Poison freed allocations; native cleanup must have cached next first.
            uc.mem_write(arg, b'\xdd'*(CAP+0x14))
        uc.reg_write(UC_X86_REG_EIP, get(sp))
        uc.reg_write(UC_X86_REG_ESP, sp+4)
    u.hook_add(UC_HOOK_CODE, hook)
    def invoke(entry, receiver, *args):
        sp = STACK+0x8000
        for i, v in enumerate((STOP,)+args):
            put(sp+4*i, v)
        u.reg_write(UC_X86_REG_ESP, sp)
        u.reg_write(UC_X86_REG_ECX, receiver)
        u.emu_start(entry, STOP, count=20000)
        require(u.reg_read(UC_X86_REG_EIP) == STOP, 'bounded return')
        require(u.reg_read(UC_X86_REG_ESP) == sp+4*(len(args)+1), 'stack cleanup')
        return u.reg_read(UC_X86_REG_EAX)
    returned = invoke(0x40704a, W, SRC, size)
    written = size if fail_at is None else min(size, (fail_at-1)*CAP)
    require(returned == written, 'write count')
    expected = bytearray(initial)
    def expect(a, value):
        struct.pack_into('<I', expected, a-W, value)
    count = (written+CAP-1)//CAP
    require(len(allocated) == count, 'allocated block count')
    expected_events = []
    for i, node in enumerate(allocated):
        prev = allocated[i-1] if i else 0
        nxt = allocated[i+1] if i+1<count else 0
        for off, value in [(0,prev),(4,nxt),(8,node+20),(12,i*CAP),(16,(i+1)*CAP)]:
            expect(node+off,value)
        chunk = payload[i*CAP:(i+1)*CAP]
        expected[node+20-W:node+20-W+len(chunk)] = chunk
        expected_events.append(['allocate',28,node,allocated[0] if i else 0,prev,i*CAP,i*CAP])
    if fail_at is not None and size > written:
        expected_events.append(['allocate',28,0,allocated[0] if count else 0,allocated[-1] if count else 0,written,written])
    require(events == expected_events, 'ordered allocation boundary snapshots')
    active = allocated[-1] if count and written % CAP else 0
    for off,value in [(12,allocated[0] if count else 0),(16,allocated[-1] if count else 0),
                      (20,active),(24,active+20+written%CAP if active else 0),(28,written),(32,written)]:
        expect(B+off,value)
    require(bytes(u.mem_read(W,0x2000)) == expected, 'complete write image')
    if overwrite:
        require(written == 20, 'overwrite admission')
        require(invoke(0x7ce6d0,W,6,0) == 6, 'overwrite seek')
        require(invoke(0x40704a,W,SRC,5) == 5, 'overwrite count')
        payload = payload[:6]+payload[:5]+payload[11:]
        require(get(B+32) == 20 and len(allocated) == 3, 'overwrite preserves length and allocation')
    require(invoke(0x7ce6d0,W,0,0) == 0, 'rewind')
    require(invoke(0x4026c1,W,DST,size+3) == written, 'read-back count')
    require(bytes(u.mem_read(DST,written)) == payload[:written], 'read-back payload')
    require(bytes(u.mem_read(DST+written,3)) == b'\xa5'*3, 'read-back guard')
    require(get(B+28) == written and get(B+32) == written and get(B+20) == 0, 'EOF state')
    before_clear = bytearray(u.mem_read(W,0x2000))
    # Actual vtable slot+24 is a thunk to block clear (not reference decrement).
    require(get(0x941a10+0x24) == 0x7f8dc0, 'clear vtable binding')
    invoke(get(0x941a10+0x24),B)
    require(freed == allocated, 'ordered block reclamation')
    for off in range(12,36,4):
        struct.pack_into('<I',before_clear,B-W+off,0)
    for node in allocated:
        before_clear[node-W:node-W+28] = b'\xdd'*28
    require(bytes(u.mem_read(W,0x2000)) == before_clear, 'complete cleared image')
    invoke(0x7f90e0,B)
    require(freed == allocated, 'idempotent clear')
    final_image = bytes(u.mem_read(W,0x2000))
    require(final_image == before_clear, 'idempotent clear image')
    return {'size':size,'fail_at':fail_at,'overwrite':overwrite,'written':written,
            'events':events,'final_image_sha256':hashlib.sha256(final_image).hexdigest()}


def main():
    require(version('unicorn') == '2.1.4' and version('pefile') == '2024.8.26', 'dependency versions')
    raw = (ROOT/'OGData/Game.exe').read_bytes()
    require(hashlib.sha256(raw).hexdigest() == SHA, 'original PE hash')
    pe = pefile.PE(data=raw)
    image, base = pe.get_memory_mapped_image(), pe.OPTIONAL_HEADER.ImageBase
    required_records = {
        'person-replay-write-20261215-evidence-r2': {
            'writer-bytes': (0x7f8ea0,262), 'allocation-bytes': (0x7f9050,384),
            'wrapper-bytes': (0x40704a,5)},
        'person-replay-write-callees-20261215-evidence': {
            'backend-vtable': (0x941a10,44), 'constructor': (0x7f8ce0,128),
            'allocator-boundary': (0x86fece,22)}}
    for folder, records in required_records.items():
        for name, (address, length) in records.items():
            data = json.loads((ROOT/'tools/rea'/folder/(name+'.json')).read_text())
            require(data.get('operation') == 'read_bytes', 'required byte evidence operation')
            require(data['subject']['digest']['sha256'] == SHA, 'evidence artifact identity')
            n = data['normalized_result']; start = address-base
            require(int(n['address'],16) == address and n['requested_bytes'] == length
                    and n['returned_bytes'] == length and n['complete'], 'evidence range completeness')
            require(bytes.fromhex(n['bytes_hex']) == image[start:start+length], 'REA/PE byte equality')
    rows = [run(image,base,n) for n in (0,1,8,9,16,20)]
    rows += [run(image,base,20,fail_at=n) for n in (1,2,3)]
    rows.append(run(image,base,20,overwrite=True))
    require(len(rows) == 10, 'scenario count')
    mutated = bytearray(image)
    require(mutated[0x7f8f8f-base:0x7f8f92-base] == bytes.fromhex('894320'), 'mutation bytes')
    mutated[0x7f8f8f-base:0x7f8f92-base] = b'\x90'*3
    try:
        run(bytes(mutated),base,1)
    except RuntimeError as error:
        require(str(error) == 'complete write image', 'negative control reason')
    else:
        raise RuntimeError('negative control escaped')
    print(json.dumps({'sha256':SHA,'cases':rows,'negative_control':'detected missing logical-end publication',
                      'admission':'constructor-derived initial fields; synthetic CRT allocation/free; native block construction/write/read/clear'},indent=2))


if __name__ == '__main__':
    main()
