"""Connected native allocation, survivor, expiry and reuse with synthetic owner."""
import hashlib
import json
from pathlib import Path
import struct
import argparse
import pefile
import unicorn as u
from unicorn.x86_const import UC_X86_REG_EIP, UC_X86_REG_ESP, UC_X86_REG_EAX
from decompilation_progress import EXPECTED_SHA256

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('binary', nargs='?', default='OGData/Game.exe', type=Path)
modes = parser.add_mutually_exclusive_group()
modes.add_argument('--outer', action='store_true')
modes.add_argument('--retire', action='store_true')
args = parser.parse_args()
raw = args.binary.read_bytes()
if hashlib.sha256(raw).hexdigest() != EXPECTED_SHA256:
    raise ValueError('wrong Game.exe')
pe = pefile.PE(data=raw, fast_load=True)
CODE, DATA, POOL, STACK = 0x659000, 0xae9000, 0x2000000, 0x3000000
OWNER, END = 0xae9b34 + 3*320, 0x65cff0


def run(life, outer=0, variant="normal", serial=0x1234):
    m = u.Uc(u.UC_ARCH_X86, u.UC_MODE_32)
    m.mem_map(CODE, 0x4000, u.UC_PROT_READ | u.UC_PROT_EXEC)
    m.mem_write(CODE, pe.get_data(CODE - pe.OPTIONAL_HEADER.ImageBase, 0x4000))
    regions = [(DATA, 0xb000), (POOL, 4096)]
    if outer:
        regions.append((0xae0000, 0x9000))
    for base, size in regions + [(STACK, 4096)]:
        m.mem_map(base, size, u.UC_PROT_READ | u.UC_PROT_WRITE)

    def put(a, v, n=2):
        m.mem_write(a, (v % (1 << (8*n))).to_bytes(n, 'little'))

    def get(a, n=2):
        return int.from_bytes(m.mem_read(a,n), 'little', signed=True)

    def image():
        return hashlib.sha256(b''.join(m.mem_read(a,n) for a,n in regions)).hexdigest()

    def record(i):
        return POOL + i*52

    slots = [5, 2, 8]
    put(0xaf3954, -1 if outer else 3)
    put(0xAE9B30, POOL, 4)
    put(0xaf395c, slots[0])
    definition = 0xae0fa8 + 7*320
    target = definition if outer else OWNER
    if outer:
        put(0xaf3978, int(variant != 'off'), 4)
        put(0xaf3958, -1 if variant == 'empty' else 3)
        put(OWNER+0xd2, -1)
        put(0xae9b20, serial)
        if args.retire:
            put(0xaf3956, -1)
            put(definition+0x10, -1)  # disable secondary spawn on expiry
        put(0xae9b28, 512 if variant == 'scaled' else 1024, 4)
        put(0xae9b10, int(variant == 'blocked'), 4)
        put(definition+0xc1, 1, 1)
        put(definition+0x60, 6 if variant == 'scaled' else 3, 4)
        put(definition+0xb0, 513, 4)
        put(definition+0xb4, -1, 4)
        put(definition+0xd0, 23)
        put(definition+0xd2, 24)
    else:
        put(OWNER+6, -1)
    put(OWNER+0xd0, -1)
    put(target+5, 1, 1)
    put(target+0x78, life, 4)
    put(target+0x98, -1, 4)
    for i, slot in enumerate(slots):
        put(record(slot)+0x30, slots[i+1] if i+1<len(slots) else -1)
        put(record(slot)+0x32, slots[i-1] if i else -1)
    events, history = [], []

    def hook(cpu, pc, size, _):
        if pc in (0x65a800, 0x65b610, 0x65bbe0, 0x659d50):
            events.append([hex(pc), get(cpu.reg_read(UC_X86_REG_ESP)+4,4)])

    m.hook_add(u.UC_HOOK_CODE, hook)

    def invoke(pc, arg=3):
        sp = STACK+0xf00
        put(sp, END, 4)
        argv = [arg]
        if outer and pc == outer:
            index = {'negative': -1, 'limit': 105}.get(variant, 7)
            argv = [index, 33, -17, 81] + ([0 if args.retire else 19] if pc == 0x65bd10 else [7, -7, 1024])
        for i, v in enumerate(argv):
            put(sp+4+4*i, v, 4)
        m.reg_write(UC_X86_REG_ESP, sp)
        m.emu_start(pc, END, count=10000)
        if m.reg_read(UC_X86_REG_EIP) != END or m.reg_read(UC_X86_REG_ESP) != sp+4:
            raise ValueError('incomplete return')
        return m.reg_read(UC_X86_REG_EAX)

    def check(action, live, free, ticks):
        if [get(OWNER+6), get(0xaf395c), get(OWNER+8), get(0xae9b08,4)] != [
                live[0] if live else -1, free[0] if free else -1, len(live), len(live)]:
            raise ValueError((action, 'heads/counts'))
        for chain in (live, free):
            for i, slot in enumerate(chain):
                p = record(slot)
                if get(p+0x30) != (chain[i+1] if i+1<len(chain) else -1):
                    raise ValueError((action, 'next', slot))
                if chain is live:
                    actual = (get(p+0x32),get(p+0x24),get(p+0x26),get(p+0x1c,4),get(p+0x20,4))
                    if actual != (chain[i-1] if i else -1, 1 if ticks else 2, 3, max(1,life), life-ticks):
                        raise ValueError((action, slot, actual))
                elif get(p+0x24) != 0:
                    raise ValueError((action, 'free flag'))
        history.append(dict(action=action, live=live, free=free, events=events.copy(), digest=image(),
                            records=[bytes(m.mem_read(record(i),52)).hex() for i in slots]))
        events.clear()

    if outer:
        before = image()
        result = invoke(outer)
        if variant not in ('normal', 'scaled'):
            if result != (0 if variant == 'blocked' else 0xffffffff) or before != image() or events:
                raise ValueError((variant, result, events))
            return dict(entry=hex(outer), variant=variant, result=result, unchanged=before)
        if result != (serial << 16 | 3) or events != [['0x65bbe0',3]] + [['0x65a800',3]]*3:
            raise ValueError((hex(result), events))
        fields = [get(0xaf3954), get(0xaf3958), get(0xae9b20), get(OWNER+0xd0),
                  get(OWNER+0xd2), get(OWNER+0xc), get(OWNER+0x60,4)]
        if fields != [3,-1,((serial+1+32768)%65536)-32768,-1,-1,7,3]:
            raise ValueError(fields)
        xyz = [get(OWNER+off,4) for off in (0x14,0x18,0x1c)]
        vector = [get(OWNER+off,4) for off in (0x38,0x3c,0x40)]
        if xyz != [2,-2,5] or vector != ([3,-3,513] if outer == 0x65b6e0 else [0]*3):
            raise ValueError((xyz,vector))
        if not args.retire and outer == 0x65bd10 and (get(OWNER+0x20,4), get(OWNER+0xd4,4)) != (19,19):
            raise ValueError('override')
        check('spawn',slots[::-1],[],0)
        history[-1].update(result=result, position=xyz, vector=vector)
    else:
        for i, slot in enumerate(slots):
            if invoke(0x659e20) != slot or events != [['0x65a800',3]]:
                raise ValueError('allocation')
            check('allocate',slots[:i+1][::-1],slots[i+1:],0)
    if args.retire:
        old = result
        new = (((serial+1) & 65535) << 16) | 3

        def handles():
            snapshot = image()
            answers = [invoke(0x65c320, h) for h in (old, new, 3, 0, 120)]
            if snapshot != image():
                raise ValueError('handle query wrote data')
            return answers

        def owner_state(active, number):
            expected = (3,-1,1) if active else (-1,3,0)
            actual = (get(0xaf3954), get(0xaf3958), get(OWNER))
            flags = handles()
            if (actual != expected or get(OWNER+0xa) & 65535 != number
                    or get(OWNER+0xd0) != -1 or get(OWNER+0xd2) != -1
                    or flags != [int(number == serial), int(number == ((serial+1)&65535)),
                                 int(number == 0), 0, 0]):
                raise ValueError((actual, flags, number))
            history[-1].update(owner=list(actual), serial=number, valid=flags)

        owner_state(True, serial)
        # First call only increments the admission counter. No direct update calls.
        for step in range(life+3):
            invoke(0x6598b0)
            if get(0xae9b0c,4) != step+1 or get(OWNER+0x20,4) != -step:
                raise ValueError(('tick',step,get(OWNER+0x20,4)))
            wanted = []
            if step == life+1:
                wanted = [['0x65b610',i] for i in slots[::-1]]
            if step == life+2:
                wanted = [['0x659d50',3]]
            if events != wanted:
                raise ValueError((step,events,wanted))
            active = step < life+2
            if step <= life:
                check('warmup' if not step else 'update',slots[::-1],[],step)
            else:
                check('drain' if active else 'retire',[],slots,0)
            owner_state(active,serial if active else 0)
        if invoke(outer) != new or events != [['0x65bbe0',3]] + [['0x65a800',3]]*3:
            raise ValueError('owner reuse')
        check('respawn',slots[::-1],[],0)
        owner_state(True, (serial+1)&65535)
        return dict(entry=hex(outer), lifetime=life, queries=[old,new,3,0,120], history=history)
    full = image()
    if invoke(0x659e20) != 0xffffffff or image()!=full or events != [['0x65a800',3]]:
        raise ValueError('exhaustion')
    check('exhausted',slots[::-1],[],0)
    for tick in range(1,life+1):
        invoke(0x65b140)
        if events:
            raise ValueError('early unlink')
        check('survive',slots[::-1],[],tick)
    invoke(0x65b140)
    if events != [['0x65b610',i] for i in slots[::-1]]:
        raise ValueError(events)
    check('expire',[],slots,0)
    if invoke(0x659e20) != slots[0] or events != [['0x65a800',3]]:
        raise ValueError('reuse')
    check('reuse',slots[:1],slots[1:],0)
    if outer:
        return dict(entry=hex(outer), variant=variant, lifetime=life, history=history)
    return dict(lifetime=life, history=history)


if args.retire:
    cases = [run(life, entry, serial=serial) for entry in (0x65bd10, 0x65b6e0)
             for life in (0, 2) for serial in (0, 0x1234, 0xffff)]
elif args.outer:
    cases = [run(2, entry, variant) for entry in (0x65bd10, 0x65b6e0)
             for variant in ('normal','scaled','off','negative','limit','empty','blocked')]
else:
    cases = [run(i) for i in range(4)]
print(json.dumps(dict(binary=EXPECTED_SHA256, unicorn=u.__version__, cases=cases),indent=2))
