#!/usr/bin/env python3
"""Read only. Verify Inc's fixed Science station and replay purchase in isolated x86 memory.

The native park and model heap are not copied from the original process. The
registry node, variable array and model handle are rehydrated from each save.
"""
import hashlib
import json
from pathlib import Path
import re
import struct
import zlib

from native_path_search_x86_oracle import Native, ROOT, EXE_SHA256, TILES, EXTRA, STACK, STOP
from unicorn import UC_HOOK_CODE
from unicorn.x86_const import (UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_EBP, UC_X86_REG_EBX,
    UC_X86_REG_EIP, UC_X86_REG_ESI, UC_X86_REG_ESP, UC_X86_REG_FPCW)


def check(test, why):
    if not test:
        raise ValueError(why)


def dword(data, offset):
    return struct.unpack_from('<I', data, offset)[0]


def sha(b):
    return hashlib.sha256(b).hexdigest()


def main():
    directory = ROOT / 'extracted/Data/levels/science/rides/tourride'
    rse = (directory / 'TourRide.RSE').read_bytes()
    check(sha(rse) == 'a0413f444d8e37c14db5e340618626c632dded517c0b7c5aaaad3f521fb60271', 'RSE')
    station = (directory / 'tourride.MD2').read_bytes()
    words = rse[52:52 + dword(rse, 48) * 4]
    check(len(words) == 196*4, 'code length')
    n = Native()
    u = n.uc

    def put(address, value):
        u.mem_write(address, struct.pack('<I', value))

    def get(address):
        return dword(u.mem_read(address, 4), 0)

    def fragment(a, b):
        u.reg_write(UC_X86_REG_ESP, STACK + 0x8000)
        u.emu_start(a, b, count=5000)
        check(u.reg_read(UC_X86_REG_EIP) == b, (hex(a), 'fragment incomplete'))

    # 0064be19..0064c145. Replay mGameTick through mRandomSeed. As in
    # native_flyingride_science_owners just the logger and the stream are replaced.
    u.mem_write(0x441da0, b'\xc2\x0c\x00')
    u.mem_write(0x7cc930, b'\xc3')
    consumed = []

    def provide(uc, address, size, state):
        sp = uc.reg_read(UC_X86_REG_ESP)
        _, status, _, dest, length, done = struct.unpack('<6I',uc.mem_read(sp,24))
        at = world + sum(consumed)
        uc.mem_write(dest, d[at:at+length])
        put(status,0)
        put(done,length)
        uc.reg_write(UC_X86_REG_EAX,status)
        consumed.append(length)

    u.hook_add(UC_HOOK_CODE, provide, begin=0x7cc930, end=0x7cc930)

    # Fake addresses, actual archived marker directory. As in native_flyingride_science_ground.
    site, ctx, variables = EXTRA, EXTRA+0x1000, EXTRA+0x2000
    owner, wrapper, instance, parts = EXTRA+0x3000, EXTRA+0x4000, EXTRA+0x5000, EXTRA+0x6000
    u.mem_write(TILES, station)
    put(TILES+0x7c, TILES + dword(station, 0x7c))
    put(owner+8, wrapper)
    put(wrapper+4, TILES)
    put(wrapper+0x28, instance)
    put(instance+4, parts)
    u.reg_write(UC_X86_REG_FPCW, 0x027f)
    saves = [ROOT / 'OGData/Data/PreBuilt/prebuilt.TPWS']
    saves += sorted((ROOT / 'OGData/save').glob('users/*/science/*.TPW[IS]'))
    results = []
    for index, file in enumerate(saves):
        raw = file.read_bytes()
        d = zlib.decompress(raw[raw.index(b'BILZ')+28:])
        # Identify this Science layout through its adjacent fixed entity references,
        # without assuming a common world offset or any particular tick or seed.
        candidates = [i for i in range(len(d)-42) if
            d[i+4:i+8] == struct.pack('<2H',2,5) and
            d[i+16:i+22] == struct.pack('<3H',14,15,0) and
            d[i+28:i+38] == struct.pack('<5H',6,1,4,10,8)]
        check(len(candidates) == 1,'ambiguous world')
        world = candidates[0]
        consumed.clear()
        u.reg_write(UC_X86_REG_ESI,TILES)
        u.reg_write(UC_X86_REG_EBX,0)
        u.reg_write(UC_X86_REG_EBP,2)
        fragment(0x64be19,0x64c145)
        check(consumed == [4,2,2,4,4,2,2,2,2,4],consumed)
        turn, seed = get(TILES+0x1eab40),get(TILES+0x1eab3c)
        check((turn,seed) == (dword(d,world),dword(d,world+24)),'seed wire layout')
        u.reg_write(UC_X86_REG_ECX,TILES)
        draw = n.call(0x6493e0)
        value = (seed*0x19660d+0x3c6ef35f)&0xffffffff
        state = (value>>13 | value<<19)&0xffffffff
        check(get(TILES+0x1eab3c) == state and draw == min(state,2**32-state),'random')
        check(d.count(words) == 1, (file.name, 'non-unique script'))
        c = d.index(words)-0xf8
        pos = [m.end() for m in re.finditer(rb'LDMTEJBO', d)
               if struct.unpack_from('<H', d, m.end()+12)[0] == 1170]
        check(len(pos) == 1, (file.name, 'non-unique station'))
        p = pos[0]
        slot0, kind = struct.unpack_from('<II', d, p-16)
        check(kind == 3, 'object kind')
        # 005dc5eb / 005dd6ad model. Then 2-byte flags + 33 pairs of UTF-16
        # characters, then 005dc73b / 005dd830 mRideScriptHandle (ride+2c).
        handle, asset = dword(d,p+184), dword(d,p+46)
        angle = dword(d,p+8)
        x, z = d[p+1], d[p+3]
        serial, companion, pc, count, variables_count, budget, island, entity, speed, model = [
            dword(d,c+t) for t in (8,0x14,0x3c,0x50,0x8c,0x94,0x9c,0xac,0xc0,0xc8)]
        check((handle,slot0+1,asset) == (serial,entity,model), 'record links')
        check((serial,entity,model,companion,angle,x,z) == (6,19,39,22,0,78,23), 'Science layout differs')
        check((pc,count,variables_count,budget,island,speed) == (9,196,17,50,0,60), 'state differs')
        var = d[c+0x410:c+0x410+17*4]
        check(struct.unpack('<17I',var) == (0,0,6,40,0,0,1,0,0,0,0,0,0,0,0,0,0), 'not the closed station')
        u.mem_write(ctx,d[c:c+0xf8])
        put(ctx,0)
        put(ctx+0x1c,variables)
        u.mem_write(variables,var)
        put(site+0x2c,handle)
        put(0xb8c5b8,1)
        put(0xb8c5c8,ctx)
        put(0xa327a4+model*4,owner)
        put(wrapper+0x10,angle)
        # 005e8302..005e831b does the actual lookup and writes variable 10.
        u.reg_write(UC_X86_REG_ESI,site)
        fragment(0x5e8302,0x5e831b)
        check(bytes(u.mem_read(variables,68)) == var[:40]+struct.pack('<I',1)+var[44:], 'purchase')
        check((get(ctx+8),get(ctx+0xac),get(ctx+0xc8),get(ctx+0x9c)) == (6,19,39,0), 'context replaced')
        # Native TOUR 1 uses the same keys. Intentionally take the verified
        # null instance-matrix path, no assumption about the world translation.
        u.reg_write(UC_X86_REG_EBP,ctx)
        u.reg_write(UC_X86_REG_EAX,0)
        fragment(0x6a948b,0x6a9548)
        frame = u.reg_read(UC_X86_REG_ESP)
        params = struct.unpack('<7I',u.mem_read(frame,28))
        check(params == (19,6,0,0,0,0,0),params)
        results.append(dict(sample=index, sha256=sha(raw), kind=file.suffix, script=hex(c),
            object=hex(p), serial=serial, entity=entity, model=asset, companion=companion,
            pc=pc, initialSpeed=speed, angle=angle, specialAfter=get(variables+40),
            mapTurn=turn, seedOffset=hex(world+24), seed=seed, nextDraw=draw))
    print(json.dumps(dict(executable=EXE_SHA256, script=sha(rse), model=sha(station), samples=results), indent=2))


if __name__ == '__main__':
    main()
