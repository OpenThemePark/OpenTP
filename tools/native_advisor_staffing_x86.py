#!/usr/bin/env python3
"""Inc 104–108. Run from tools with the native path oracle dependencies.
Only allocation is replaced in the schema constructor. The five callbacks,
selection, category lookup, employee and ride lists execute unmodified.
Synthetic entities and values from the original SAM. No game or save is started.
"""
import json
import struct
from unicorn import UC_HOOK_CODE
from unicorn.x86_const import (UC_X86_REG_EAX as A, UC_X86_REG_EIP as IP,
                              UC_X86_REG_ECX as C, UC_X86_REG_ESP as SP)
from native_path_search_x86_oracle import Native, EXE_SHA256, ROOT, TILES, STACK, STOP, EXTRA, BUFFER

native = Native()
u = native.uc
sp = STACK + 0x8000
settings = BUFFER
rules = ((0x720530, 5, "LotsHandyman"), (0x7205c0, 6, "LotsEntertainers"),
         (0x720650, 4, "LotsMechanics"), (0x7206e0, 7, "LotsSecurity"),
         (0x720770, 8, "LotsResearchers"))


def put(address, value, fmt="I"):
    u.mem_write(address, struct.pack("<" + fmt, value))


def get(address):
    return struct.unpack("<I", u.mem_read(address, 4))[0]


def alloc(cpu, pc, size, arg):
    top = cpu.reg_read(SP)
    assert get(top) == 0x418f9a and get(top + 4) == 1006 * 12
    cpu.reg_write(A, EXTRA)
    cpu.reg_write(SP, top + 4)
    cpu.reg_write(IP, get(top))


def key(index):
    return bytes(u.mem_read(0x97c180 + 60 * index + 4, 32)).split(b"\0")[0].decode("ascii")


def bind():
    sam = {}
    for line in (ROOT / "OGData/Data/Advisor/Advisor.sam").read_text("latin1").splitlines():
        fields = line.split("#")[0].split()
        if len(fields) >= 2:
            sam[fields[0]] = fields[1]
    # 0071b6ce, 00440900, 00440930. Stop before SAM file I/O.
    put(settings + 12, 0x93a590)
    hook = u.hook_add(UC_HOOK_CODE, alloc, begin=0x7cbb70, end=0x7cbb70)
    u.reg_write(C, settings + 12)
    u.reg_write(SP, sp)
    u.emu_start(0x418f60, 0x419108, count=250000)
    assert u.reg_read(IP) == 0x419108
    u.hook_del(hook)
    for i, (_, _, name) in enumerate(rules):
        first = 443 + 4 * i
        assert key(first + 2) == name
        for j, field in enumerate(("FudgeFactor", "Score")):
            assert key(first + j) == field
            target = get(EXTRA + 12 * (first + j))
            assert target == settings + 0x4d4 + 8 * i + 4 * j
            put(target, int(sam[name + "." + field]))
    # No extra delay group in 0073d290/0073d480.
    for table in (0x9e8eb4, 0x9e8ee8, 0x9e8f0c, 0x9e8f58, 0x9e8f6c, 0x9e8f98):
        while get(table):
            assert get(table) not in range(104, 109)
            table += 4


def park(job, count, excluded, removed, closed):
    # The owner at 00aa1484 is already TILES. Two rides, a shop, sideshow,
    # gardener and a variable number of employees in one real entity chain.
    put(0xade6b0, TILES)
    put(TILES + 0x1eab44, closed)
    put(0xaa071c, excluded)
    put(0xaa0420, 1, "H")
    put(0xa09ac8 + 0x528, 3)
    put(0xa09ac8 + 0x938, 0, "H")
    for category in range(3):
        at = EXTRA + 0x10000 + category * 0x800
        put(0xa09ac8 + 4 * category, at)
        put(at, 1100 + category, "H")
        put(at + 0x600, category)
    put(0xaa116c, 0xaa18b0 + 20)
    entities = [(3, 0), (3, 0), (3, 1), (3, 2), (20, 0)] + [(job, 0)] * count
    for i, (role, category) in enumerate(entities, 1):
        at = EXTRA + 0x20000 + i * 0x300
        item = 0xaa18b0 + i * 20
        put(item, at)
        put(item + 4, i)
        put(item + 8, item + 20 if i < len(entities) else 0)
        put(at, i, "H")
        put(at + 2, role, "B")
        put(at + 3, removed if i == len(entities) else 0, "B")
        put(at + 0x16, 1100 + category, "H")


def score(entry):
    put(sp, STOP)
    u.reg_write(SP, sp)
    u.reg_write(C, settings)
    u.emu_start(entry, STOP, count=10000)
    assert u.reg_read(IP) == STOP
    return u.reg_read(A)


def samples():
    # 0070c22b..0070c390. Two SP IDs and the cue are consecutive push imm32.
    numbers = set()
    for i in range(10):
        row = 0x70c22b + i * 0x26
        for offset, value in ((0, 302 + i), (5, 302 + i), (10, 271 + i)):
            assert u.mem_read(row + offset, 1) == b"\x68" and get(row + offset + 1) == value
        numbers.add("SP_%04d" % (302 + i))
    found = {}
    with (ROOT / "OGData/Data/global/Speech/speechHD.SDT").open("rb") as f:
        n = struct.unpack("<I", f.read(4))[0]
        for offset in struct.unpack("<%dI" % n, f.read(4*n)):
            f.seek(offset)
            _, size, raw = struct.unpack("<2I16s", f.read(24))
            name = raw.split(b"\0")[0].decode("ascii", "ignore").split(".")[0].upper()
            if name in numbers and size:
                found[name] = size
    assert set(found) == numbers
    return found


def main():
    bind()
    results = []
    for index, (_, role, _) in enumerate(rules):
        limit = 3 if index < 2 else 2
        for count, excluded, removed, closed, selection, selected in (
                (limit, 0, 0, 0, 1, 0), (limit+1, 0, 0, 0, 1, 0),
                (limit+1, 0, 0, 1, 1, 0), (limit+1, 0, 1, 0, 1, 0),
                (limit, 1, 0, 0, 1, 0), (limit+1, 0, 0, 0, 0, 0),
                (limit+1, 0, 0, 0, 1, 1)):
            park(role, count, excluded, removed, closed)
            put(settings + 0x28, selection)
            put(0xb20024, selected)
            scores = [score(entry) for entry, _, _ in rules]
            expected = [0] * 5
            if count - removed > limit - excluded and selection and not selected:
                expected[index] = 25
            assert scores == expected, (role, count, excluded, removed, closed, selection, selected, scores)
            results.append([role, count, excluded, removed, closed, selection, selected, scores])
    print(json.dumps(dict(sha256=EXE_SHA256, cases=results, speech=samples()), sort_keys=True))


if __name__ == "__main__":
    main()
