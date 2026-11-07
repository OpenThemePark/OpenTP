#!/usr/bin/env python3
"""Run bounded original Game.exe x86 helpers in Unicorn; never launch the game.

Requires unicorn==2.1.4, pefile==2024.8.26. All OS APIs remain inaccessible.
Planner RNG, clearance and terrain sampling, plus TOUR engine services, are
DECLARED fixture-controlled boundaries. Original helper instructions execute;
TOUR resolution callbacks can mutate the selected image and replace its table
entry. This is helper-level differential evidence, not a Windows gameplay trace.
"""
from __future__ import annotations
import argparse
import hashlib
import json
import random
import struct
from pathlib import Path
from importlib.metadata import version

import pefile
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE, UC_HOOK_INTR
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_EBX, UC_X86_REG_EDX, UC_X86_REG_EDI, UC_X86_REG_EBP, UC_X86_REG_ESP, UC_X86_REG_EIP, UC_X86_REG_FPCW

ROOT = Path(__file__).resolve().parents[1]
EXE_SHA256 = '6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7'
ISLAND, STACK, STOP, SAMPLE = 0x2000000, 0x3000000, 0x300f000, 0x2002000
SIZE, SLOT_BASE, STRIDE = 0x122c, 0x5c, 0xe4


def signed(n):
    return ((n + 0x80000000) & 0xffffffff) - 0x80000000


def put(buf, offset, value):
    struct.pack_into('<I', buf, offset, value & 0xffffffff)


def initial_image(case):
    image = bytearray((i * 37 + case['fill']) & 255 for i in range(SIZE))
    for offset, value in case['initial']:
        put(image, offset, value)
    return image


def require_runtime_versions():
    for package, expected in [('unicorn', '2.1.4'), ('pefile', '2024.8.26')]:
        installed = version(package)
        if installed != expected:
            raise RuntimeError(f'{package} version {installed}; expected {expected} for this oracle')


class Oracle:
    def __init__(self, path):
        require_runtime_versions()
        data = path.read_bytes()
        digest = hashlib.sha256(data).hexdigest()
        if digest != EXE_SHA256:
            raise ValueError(f'Wrong Game.exe identity: {digest}; expected {EXE_SHA256}')
        pe = pefile.PE(data=data)
        self.base = pe.OPTIONAL_HEADER.ImageBase
        self.mapped = pe.get_memory_mapped_image()
        self.image_size = (pe.OPTIONAL_HEADER.SizeOfImage + 0xfff) & ~0xfff

    def run(self, case):
        uc = Uc(UC_ARCH_X86, UC_MODE_32)
        uc.mem_map(self.base, self.image_size)
        uc.mem_write(self.base, self.mapped)
        uc.mem_map(ISLAND, 0x3000)
        uc.mem_map(STACK, 0x10000)
        before = initial_image(case)
        uc.mem_write(ISLAND, bytes(before))
        slot = ISLAND + SLOT_BASE + case['slot'] * STRIDE
        owner_index = case.get('owner_index', 1)
        if 1 <= owner_index < 100:
            pointer = ISLAND if case.get('present', True) else 0
            uc.mem_write(0xb8ec24 + owner_index * 4, struct.pack('<I', pointer))
        calls = []
        cursor = {'cost': 0, 'height': 0}
        replacement_before = None
        replacement_address = ISLAND + 0x3000
        mutation = case.get('resolve_mutation')
        if mutation and 'replacement' in mutation:
            uc.mem_map(replacement_address, 0x2000)
            replacement_before = initial_image(mutation['replacement'])
            uc.mem_write(replacement_address, bytes(replacement_before))
        if case.get('family') == 'tour':
            # Distinct entity pointers AND owner handles expose which asset was read.
            for asset in (7, 8, 9):
                entity = ISLAND + 0x2100 + asset * 0x10
                uc.mem_write(0xa327a4 + asset * 4, struct.pack('<I', entity))
                uc.mem_write(entity + 8, struct.pack('<I', 90 + asset))

        def read(address):
            return struct.unpack('<i', uc.mem_read(address, 4))[0]

        def ret(value):
            sp = uc.reg_read(UC_X86_REG_ESP)
            target = struct.unpack('<I', uc.mem_read(sp, 4))[0]
            uc.reg_write(UC_X86_REG_EAX, value & 0xffffffff)
            uc.reg_write(UC_X86_REG_ESP, sp + 4)
            uc.reg_write(UC_X86_REG_EIP, target)

        if case['operation'] == 'planner':
            m = case['map']
            for address, value in [(0x9d94b8, m[0]), (0x9d94b4, m[1]), (0x9d94c0, m[2]),
                                   (0x9d94bc, m[3]), (0xa2abe4, m[4]), (0xa2ac44, m[5])]:
                uc.mem_write(address, struct.pack('<I', value & 0xffffffff))
            # Private emulated memory only: return one exactly representable int
            # via ST(0), then execute the ORIGINAL x87 truncation helper.
            uc.mem_write(0x407c66, b'\xdb\x05' + struct.pack('<I', SAMPLE) + b'\xc3')

        def hook(machine, address, size, data):
            if case.get('family') == 'tour':
                sp = machine.reg_read(UC_X86_REG_ESP)
                if address == 0x4080a8:
                    entity = read(sp + 4)
                    assets = [asset for asset in (7, 8, 9) if read(0xa327a4 + asset * 4) == entity]
                    if len(assets) != 1:
                        raise RuntimeError('Unexpected attachment entity boundary')
                    calls.append(f'resolve:{assets[0]}:{read(sp + 8)}:{read(sp + 12)}')
                    if mutation:
                        for offset, value in mutation['selected_writes']:
                            machine.mem_write(ISLAND + offset, struct.pack('<I', value & 0xffffffff))
                        if replacement_before is not None:
                            machine.mem_write(0xb8ec24 + owner_index * 4, struct.pack('<I', replacement_address))
                    ret(case['attachment'])
                elif address in (0x403e9a, 0x404c9b):
                    owner = read(sp + 4)
                    assets = [asset for asset in (7, 8, 9) if read(read(0xa327a4 + asset * 4) + 8) == owner]
                    if len(assets) != 1:
                        raise RuntimeError('Unexpected attachment owner boundary')
                    asset = assets[0]
                    label = f'detach:{asset}:{read(sp + 8)}' if address == 0x403e9a else f'attach:{asset}:{read(sp + 8)}:{read(sp + 12)}'
                    calls.append(label)
                    ret(0)
                elif address == 0x401ac3:
                    calls.append(f'release:{read(sp + 4)}')
                    ret(0)
                elif address == 0x40a8fd:
                    calls.append('create:' + ':'.join(str(read(sp + j * 4)) for j in range(1, 6)))
                    ret(99)
                elif address == 0x6b2470:
                    calls.append('transition:' + ':'.join(str(read(sp + j * 4)) for j in range(1, 6)))
                    ret(0)
                elif address == 0x402dab:
                    if read(sp + 4) != 0 or read(sp + 12) != 0xbb:
                        raise RuntimeError('Unexpected mode sound boundary')
                    calls.append('sound:' + ':'.join(str(read(sp + j * 4)) for j in range(4, 7)))
                    ret(0)
                elif address == 0x40a92f:
                    calls.append('rng')
                    ret(case['rng'])
            if case['operation'] == 'planner':
                sp = machine.reg_read(UC_X86_REG_ESP)
                if address == 0x40a92f:
                    calls.append('rng')
                    ret(case['rng'])
                elif address == 0x6b4df0:
                    x, z = read(sp + 4), read(sp + 8)
                    calls.append(f'cost:{x}:{z}')
                    i = cursor['cost']; cursor['cost'] += 1
                    ret(case['costs'][i] if i < len(case['costs']) else 0)
                elif address == 0x407c66:
                    x, z = read(sp + 4), read(sp + 8)
                    calls.append(f'height:{x}:{z}')
                    if read(sp + 12) != 0:
                        raise RuntimeError('Unexpected terrain sampler mode')
                    i = cursor['height']; cursor['height'] += 1
                    value = case['heights'][i % len(case['heights'])]
                    machine.mem_write(SAMPLE, struct.pack('<i', value))
            allowed = (0x6b41f0 <= address <= 0x6b42c7 or
                       0x6b4310 <= address <= 0x6b4bb2 or
                       0x469ee0 <= address <= 0x469f80 or
                       0x6b5e60 <= address <= 0x6b5eb7 or
                       0x6b5a80 <= address <= 0x6b5b76 or
                       0x6b5bc0 <= address <= 0x6b5cc4 or
                       0x6b5d20 <= address <= 0x6b5e1b or
                       0x6b5f30 <= address <= 0x6b5f9c or
                       0x6b5ff0 <= address <= 0x6b624f or
                       0x6a963d <= address <= 0x6a9655 or
                       address == 0x408062 or
                       0x86fab0 <= address <= 0x86fad6 or
                       address in (0x40a92f, 0x6b4df0, 0x40377e, 0x407c66, 0x407c6c,
                                   0x4080a8, 0x403e9a, 0x404c9b, 0x401ac3, 0x40a8fd,
                                   0x6b2470, 0x402dab, 0x402d5b))
            if not allowed:
                raise RuntimeError(f'Execution escaped helper whitelist at {address:08x}')

        faults = []

        def interrupt(machine, number, data):
            ip = machine.reg_read(UC_X86_REG_EIP)
            divisor = UC_X86_REG_EDI if ip == 0x6b5dc9 else UC_X86_REG_EBX
            if (case.get('family') != 'tour' or number != 0 or
                    ip not in (0x6b5ae6, 0x6b5c26, 0x6b5dc9) or
                    machine.reg_read(UC_X86_REG_EAX) != 0x80000000 or
                    machine.reg_read(UC_X86_REG_EDX) != 0xffffffff or
                    machine.reg_read(divisor) != 0xffffffff):
                raise RuntimeError(f'Unexpected x86 interrupt {number} at {ip:08x}')
            faults.append({'kind': 'IDIVOverflow', 'address': f'{ip:08x}'})
            machine.emu_stop()

        uc.hook_add(UC_HOOK_INTR, interrupt)
        uc.hook_add(UC_HOOK_CODE, hook)
        operation = case['operation']
        address = {'orbit': 0x6b41f0, 'planner': 0x6b4310, 'speed': 0x6b5e60, 'tour-speed': 0x6a963d,
                   'push': 0x6b5d20, 'pop': 0x6b5a80, 'remove': 0x6b5bc0, 'active': 0x6b5f30, 'mode': 0x6b5ff0}[operation]
        args = [slot]
        stop = STOP
        if operation == 'speed':
            args = [owner_index, case['speed']]
        elif case.get('family') == 'tour':
            args = [owner_index, case['argument']]
        elif operation == 'tour-speed':
            # Begin AFTER VM decoding; execute the real unchecked *1000 caller
            # instructions and real setter. Stop before unrelated VM epilogue.
            context = ISLAND + 0x2000
            uc.mem_write(context + 0x9c, struct.pack('<I', owner_index & 0xffffffff))
            uc.reg_write(UC_X86_REG_EBP, context)
            uc.reg_write(UC_X86_REG_EAX, case['speed'] & 0xffffffff)
            stop = 0x6a9656
        sp = STACK + 0x8000
        uc.mem_write(sp, struct.pack('<' + 'I' * (len(args) + 1), STOP, *[x & 0xffffffff for x in args]))
        uc.reg_write(UC_X86_REG_ESP, sp)
        uc.reg_write(UC_X86_REG_FPCW, 0x037f)
        uc.emu_start(address, stop, count=20000)
        if not faults and uc.reg_read(UC_X86_REG_EIP) != stop:
            raise RuntimeError('Instruction budget exhausted; no result was produced')
        after = bytes(uc.mem_read(ISLAND, SIZE))
        writes = [[offset, struct.unpack_from('<i', after, offset)[0]]
                  for offset in range(0, SIZE, 4) if before[offset:offset+4] != after[offset:offset+4]]
        result = dict(case, expected_writes=writes, expected_sha256=hashlib.sha256(after).hexdigest(), expected_calls=calls)
        if faults:
            result['expected_exception'] = faults[0]['kind']
            result['exception_address'] = faults[0]['address']
        elif operation in ('push', 'pop', 'remove'):
            result['expected_return'] = signed(uc.reg_read(UC_X86_REG_EAX))
        if replacement_before is not None:
            after_replacement = bytes(uc.mem_read(replacement_address, SIZE))
            result['replacement_expected_writes'] = [
                [offset, struct.unpack_from('<i', after_replacement, offset)[0]]
                for offset in range(0, SIZE, 4)
                if replacement_before[offset:offset+4] != after_replacement[offset:offset+4]]
            result['replacement_expected_sha256'] = hashlib.sha256(after_replacement).hexdigest()
            if read(0xb8ec24 + owner_index * 4) != replacement_address:
                raise RuntimeError('Replacement table pointer was not retained')
        return result


def speed_cases():
    rng = random.Random(0x5350454544)
    edges = [-2147483648, -2147483647, -2147484, -1000, -65, -64, -63, -1,
             0, 1, 63, 64, 65, 1000, 2147484, 2147483647]
    for operation in ['speed', 'tour-speed']:
        for i in range(256):
            index = [1, 99, 50, 0, -1, 100, -2147483648, 2147483647][i % 8] if i < 64 else 1 + i % 99
            initial = [[0xe0 + j * STRIDE, rng.choice(edges) if i < 128 else rng.randrange(-2147483648,2147483648)] for j in range(20)]
            yield {'operation': operation, 'name': f'{operation}-{i}', 'fill': i % 256, 'slot': i % 20,
                   'owner_index': index, 'present': i % 13 != 0, 'initial': initial,
                   'speed': edges[i % len(edges)] if i < 128 else rng.randrange(-2147483648,2147483648)}


def tour_cases():
    rng = random.Random(0x544f5552)
    edges = [-2147483648, 2147483647, -1000, -301, 0, 301, 1000]
    for operation in ['push', 'pop', 'remove', 'active', 'mode']:
        for i in range(192):
            slot = i % 20
            delta = slot * STRIDE
            initial = [[j * STRIDE + offset, 0] for j in range(20)
                       for offset in [0xdc, 0xe8, 0x11c, 0x138]]
            initial += [[0x48, rng.choice(edges)], [0x34, 1 + i % 4], [0, 17], [4, 23],
                        [0x28, rng.choice(edges)], [0xd8, i % 2], [0x114, i % 2], [0x120, 88 if i % 2 else 0]]
            initial += [[0x60 + j * 4, rng.choice(edges)] for j in range(3)]
            # Separate the state sweep from the slot sweep (not i % 10).
            initial += [[delta + 0xdc, (i // 20) % 10], [delta + 0xe8, (i % 19) - 9],
                        [delta + 0x134, rng.choice(edges)], [delta + 0x138, [0, 3, -3][i % 3]],
                        [delta + 0x11c, 7 if i % 3 else 0]]
            initial += [[delta + 0xec + j * 4, rng.choice(edges)] for j in range(10)]
            index = [0, -1, 100, -2147483648, 2147483647][i % 5] if i < 10 else 1 + i % 99
            yield {'family': 'tour', 'operation': operation, 'name': f'{operation}-{i}',
                   'fill': i, 'slot': slot, 'owner_index': index, 'present': i % 17 != 0,
                   'initial': initial, 'attachment': -1 if i % 7 == 0 else 73,
                   'rng': rng.choice(edges),
                   'argument': [-1, 0, 1, 2, 3, 4, 99][i % 7] if operation == 'mode' else rng.choice(edges)}

    # Deliberate successful and reentrant paths at EVERY slot, independent of
    # owner validity, state, phase, modulus, asset and callback return sweeps.
    for operation in ('push', 'pop', 'remove'):
        for slot in range(20):
            delta = slot * STRIDE
            queue_cursor = {'push': 0, 'pop': -2, 'remove': 3}[operation]
            initial = [[j * STRIDE + offset, 0] for j in range(20)
                       for offset in (0xdc, 0xe8, 0x11c, 0x138)]
            initial += [[0x48, 10], [delta + 0xdc, 1], [delta + 0xe8, queue_cursor],
                        [delta + 0x134, 0], [delta + 0x138, 3], [delta + 0x11c, 7]]
            initial += [[delta + 0xec + j * 4, 100 + j] for j in range(10)]
            base = {'family': 'tour', 'operation': operation, 'fill': slot,
                    'slot': slot, 'owner_index': 1 + slot, 'present': True,
                    'initial': initial, 'attachment': 73, 'rng': -101, 'argument': 55}
            yield dict(base, name=f'{operation}-success-slot-{slot}', scenario='successful-attachment')
            for variant in ('selected-only', 'replace-only', 'replace-and-selected', 'replace-and-selected-no-attachment'):
                selected_writes = [[delta + 0xe8, {'push': 4, 'pop': -4, 'remove': -3}[operation]], [0x48, 30]]
                if variant != 'replace-only':
                    selected_writes += [[delta + 0x11c, 9]]
                mutation: dict[str, object] = {'selected_writes': selected_writes}
                if variant != 'selected-only':
                    mutation['replacement'] = {'fill': slot + 91, 'initial': initial + [
                        [delta + 0x11c, 8], [0x48, 40],
                        [delta + 0xe8, {'push': 5, 'pop': -4, 'remove': -3}[operation]]]}
                yield dict(base, name=f'{operation}-{variant}-slot-{slot}', scenario=variant,
                           resolve_mutation=mutation, attachment=-1 if variant.endswith('no-attachment') else 73)
            # All three original IDIVs precede the asset-null gate. These
            # wrapped numerators are INT_MIN / -1: #DE even for remainder use.
            overflow_cursor = {'push': 0, 'pop': -1, 'remove': 1}[operation]
            yield dict(base, name=f'{operation}-idiv-overflow-slot-{slot}', scenario='idiv-overflow',
                       initial=initial + [[delta + 0xe8, overflow_cursor], [delta + 0x134, 2147483647],
                                          [delta + 0x138, -1], [delta + 0x11c, 0]])


def cases(family):
    if family == 'tour':
        yield from tour_cases()
        return
    if family == 'speed':
        yield from speed_cases()
        return
    rng = random.Random(0x545049)
    boundaries = [0, 1, -1, 19999, -19999, 20000, -20000, 39999, -40000, 2147483647, -2147483648]
    for i in range(128):
        slot = i % 20; base = SLOT_BASE + slot * STRIDE
        xyz = [rng.choice(boundaries) if i < 64 else rng.randrange(-100000, 100001) for _ in range(3)]
        owner = 1 + i % 99
        initial = [[0x14 + j*4, v] for j, v in enumerate(xyz)]
        initial += [[base, owner], [base+0x88, rng.choice(boundaries)]]
        initial += [[base+0x4c+j*4, rng.randrange(-1000000, 1000001)] for j in range(3)]
        yield {'operation': 'orbit', 'name': f'orbit-{i}', 'fill': i % 256, 'slot': slot, 'owner_index': owner, 'initial': initial}
    for i in range(256):
        slot = i % 20; base = SLOT_BASE + slot * STRIDE
        def value():
            return rng.choice(boundaries) if i < 80 else rng.randrange(-120000, 120001)
        target = [value(), rng.randrange(-10000, 80000), value()]
        previous = [value(), 0, value()]
        position = [value(), rng.randrange(0, 50001), value()]
        if i == 0:
            target, previous, position = [10000, 500, 10000], [-10000, 0, 10000], [10000, 20000, 10000]
        initial = [[base+offset+j*4, v] for offset, vec in [(4,position),(0x4c,target),(0x58,previous)] for j,v in enumerate(vec)]
        heights = [rng.choice([0, -1, 10, 23, 24, 80, 100, 21474836, -21474836]) for _ in range(3)]
        # Force every fallback probe position and multiple complete rejected laps.
        costs = [100000] * (i % 13) + [0]
        map_bounds = [-90000, 180000, -90000, 180000, 60, 60]
        if i % 11 == 0: map_bounds[4:6] = [0, 0]
        yield {'operation': 'planner', 'name': f'planner-{i}', 'fill': i % 256, 'slot': slot,
               'initial': initial, 'rng': rng.choice([0,1,2,3,4,-1,-4,-2147483648]),
               'costs': costs, 'heights': heights, 'map': map_bounds}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--exe', type=Path, default=ROOT / 'OGData/Game.exe')
    parser.add_argument('--output', type=Path, default=ROOT / 'source/OpenTP.Simulation.Tests/Fixtures/FlyingRideNavigationOracle.json')
    parser.add_argument('--check', action='store_true', help='Regenerate in memory and compare; never rewrite fixture')
    parser.add_argument('--family', choices=['navigation','speed','tour'], default='navigation')
    args = parser.parse_args()
    oracle = Oracle(args.exe)
    output = {'schema': 1, 'source_sha256': EXE_SHA256, 'oracle': 'Unicorn 2.1.4 x86-32',
              'limitations': ['RNG, clearance cost and terrain sampling are fixture-controlled boundaries, not original implementations.',
                              'Executes original helper instructions, not the full game or Windows runtime.'],
              'cases': [oracle.run(c) for c in cases(args.family)]}
    if args.family == 'tour':
        output.update(schema=2, family='tour', limitations=[
            'Attachment resolution, attach/detach, RNG, resource, transition and sound services are fixture-controlled boundaries, not original implementations.',
            'Reentrant resolution callbacks apply declared selected-image writes and optional table replacement; both complete post-images are compared.',
            'Executes original TOUR helper instructions, not the full game or Windows runtime; IDIV overflow records original x86 #DE and its instruction address.'])
    text = json.dumps(output, indent=2) + '\n'
    if args.check:
        if json.loads(args.output.read_text()) != output:
            raise RuntimeError('Fixture does not match original machine-code results')
    else:
        args.output.parent.mkdir(parents=True, exist_ok=True)
        with args.output.open('x') as f: f.write(text)
    counts = {op: sum(c['operation'] == op for c in output['cases']) for op in sorted({c['operation'] for c in output['cases']})}
    print(json.dumps({'verified': args.check, 'cases': len(output['cases']), 'operations': counts, 'output': str(args.output),
                      'fixture_sha256': hashlib.sha256(text.encode()).hexdigest()}))

if __name__ == '__main__':
    main()
