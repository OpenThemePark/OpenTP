"""World FR. The 11 add-ons shipped with the four islands.
Set E to tp.exe. Only emulate short branches, never open a player profile.
Synthetic inputs stand in for the catalogue and its research entry. The UI
sink, placement service and allocation are stopped before they run.
"""
import hashlib
import os
from pathlib import Path
import struct
import pefile
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32
from unicorn.x86_const import (UC_X86_REG_EAX as AX, UC_X86_REG_EDI as DI,
                               UC_X86_REG_ESI as SI, UC_X86_REG_EBP as BP,
                               UC_X86_REG_EIP as IP, UC_X86_REG_ESP as SP)

exe = Path(os.environ['E']).read_bytes()
sha = hashlib.sha256(exe).hexdigest()
assert sha == 'd0399acfc1bcbdcbe5836814b19e386486bfa06f057646ae7821bc25e9927ac9'
u = Uc(UC_ARCH_X86, UC_MODE_32)
u.mem_map(0x400000, 0xc00000)
for segment in pefile.PE(data=exe, fast_load=True).sections:
    u.mem_write(0x400000 + segment.VirtualAddress, segment.get_data())
definition, entry, stack = 0x2000000, 0x2001000, 0x2003000
u.mem_map(definition, 0x4000)


def put(at, value):
    u.mem_write(at, struct.pack('<I', value))


def word(at):
    return struct.unpack('<I', u.mem_read(at, 4))[0]


def branch(start, *targets):
    u.reg_write(SP, stack)
    u.emu_start(start, targets[0], count=1)
    for i in range(64):
        pc = u.reg_read(IP)
        if pc in targets:
            return pc
        u.emu_start(pc, targets[0], count=1)
    raise AssertionError(hex(u.reg_read(IP)))


def offer(selected, hidden, complete):
    # Stop at the research lookup. Resume with its complete flag in the record.
    put(definition + 0x508, hidden)
    put(stack + 0x30, selected)
    u.reg_write(SI, definition)
    if branch(0x4ae1c0, 0x4ae1ea, 0x4ae23a) == 0x4ae23a:
        return False
    put(entry + 0x10, complete)
    u.reg_write(AX, entry)
    return branch(0x4ae1ef, 0x4ae1f8, 0x4ae236) == 0x4ae1f8


def affordability(price, cash):
    # Cost of the research entry, +4. The comparison is signed.
    put(entry + 4, price)
    u.reg_write(AX, entry)
    u.reg_write(DI, cash & 0xffffffff)
    return branch(0x4af513, 0x4af51c, 0x4af5d6) == 0x4af51c


def placement(kind, track):
    put(definition + 0x288, kind)
    put(definition + 0x9c, track)
    u.reg_write(DI, definition)
    u.reg_write(SI, entry)
    branch(0x46d605, 0x46d61d)
    snap = word(u.reg_read(SP) + 4)
    put(0x8187f8, snap)
    u.reg_write(SI, definition)
    lookup = branch(0x529fec, 0x52a003, 0x52a023) == 0x52a003
    if not lookup:
        assert word(u.reg_read(SP)) & 0xffff == 0
    return snap, lookup


# Info.Id, AddOn.UpgradesId, AddOn.UpgradeType, Bumper.WhichTrackType.
definitions = [(1500, 1150, 1, 1), (1501, 1150, 1, 1), (1502, 1160, 1, 1),
               (2500, 2150, 1, 1), (2501, 2150, 1, 1), (2502, 2160, 1, 1),
               (3500, 3150, 1, 1), (3501, 3160, 1, 1), (3502, 3109, 2, 0),
               (4500, 4150, 1, 1), (4501, 4150, 1, 1)]
for obj, parent, kind, track in definitions:
    put(definition, obj)
    put(definition + 0x284, parent)
    for selected in (parent, parent + 1):
        for hidden in (0, 1):
            for complete in (0, 1):
                assert offer(selected, hidden, complete) == (parent == selected and not hidden and bool(complete))
    assert placement(kind, track) == ((track, True) if kind == 1 else (0, False))
# A nonzero WhichTrackType cannot put a type-2 object on a circuit.
assert placement(2, 1) == (0, False)
for cash in (-1, 0, 799, 800, 801):
    assert affordability(800, cash) == (cash >= 800)
print(sha, '88 offer, 12 placement, 5 price checks passed')
