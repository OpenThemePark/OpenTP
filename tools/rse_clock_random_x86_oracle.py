#!/usr/bin/env python3
"""SHA-bound original dispatcher/operand/helper/RNG replay, no game process.

Requires unicorn==2.1.4, pefile==2024.8.26. All validation uses explicit
exceptions (also under python -O). Clock and mutation boundaries are fixtures.
"""
import argparse
import hashlib
import json
from importlib.metadata import version
from pathlib import Path
import struct

import pefile
from unicorn import Uc, UcError, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_EIP, UC_X86_REG_ESP, UC_X86_REG_FPCW

SHA = '6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7'
MAP, CTX, VARS, CODE, STACK, STOP = 0x2000000, 0x2400000, 0x2402000, 0x2404000, 0x3000000, 0x3010000


def require(condition, message):
    if not condition:
        raise RuntimeError(message)


def signed(value):
    return struct.unpack('<i', struct.pack('<I', value & 0xffffffff))[0]


def probe(pe, words, seed=1, clock=0, deadline=0, variables=(123, 456, 789), mutation=None, forced_random=None):
    u = Uc(UC_ARCH_X86, UC_MODE_32)
    u.mem_map(0x400000, (pe.OPTIONAL_HEADER.SizeOfImage + 4095) & ~4095)
    u.mem_write(0x400000, pe.get_memory_mapped_image())
    u.mem_map(MAP, 0x200000)
    u.mem_map(CTX, 0x10000)
    u.mem_map(STACK, 0x20000)

    def put(address, value):
        u.mem_write(address, struct.pack('<I', value & 0xffffffff))

    def get(address):
        return struct.unpack('<I', u.mem_read(address, 4))[0]

    put(0xaa1484, MAP)
    put(MAP + 0x1eab3c, seed)
    for i, value in enumerate(variables):
        put(VARS + i * 4, value)
    for i, word in enumerate(words):
        put(CODE + i * 4, word)
    for offset, value in [(0x18, CODE), (0x1c, VARS), (0x3c, 0), (0x50, len(words)), (0xc4, deadline), (0x48, 0x12345)]:
        put(CTX + offset, value)
    sp = STACK + 0x10000
    put(sp, STOP)
    put(sp + 4, CTX)
    u.reg_write(UC_X86_REG_ESP, sp)
    u.reg_write(UC_X86_REG_FPCW, 0x27f)
    calls = []

    def return_value(value):
        esp = u.reg_read(UC_X86_REG_ESP)
        ret = get(esp)
        u.reg_write(UC_X86_REG_EAX, value & 0xffffffff)
        u.reg_write(UC_X86_REG_ESP, esp + 4)
        u.reg_write(UC_X86_REG_EIP, ret)

    def hook(uc, address, size, data):
        require(0x6a73a0 <= address < 0x6ab5ee or 0x6ad380 <= address < 0x6ad3c0 or
                0x6adb90 <= address < 0x6adbd0 or 0x6493e0 <= address < 0x649415 or
                address in (0x40a92f, 0x40519b, STOP), f'unadmitted instruction {address:x}')
        if address == STOP:
            uc.emu_stop()
        elif address in (0x40519b, 0x40a92f):
            if address == 0x40519b:
                require(uc.reg_read(UC_X86_REG_ECX) == 0xa03bc0, 'wrong clock identity')
                calls.append({'clock': signed(clock), 'ecx': '0x00a03bc0'})
            else:
                calls.append({'rng_map': hex(uc.reg_read(UC_X86_REG_ECX))})
            if mutation:
                for target, value in mutation.items():
                    if target == 'deadline':
                        put(CTX + 0xc4, value)
                    elif target.startswith('variable'):
                        put(VARS + int(target[8:]) * 4, value)
                    elif target.startswith('word'):
                        put(CODE + int(target[4:]) * 4, value)
                    else:
                        raise RuntimeError(f'unknown mutation {target}')
            if address == 0x40519b:
                return_value(clock)
            elif forced_random is not None:
                return_value(forced_random)

    u.hook_add(UC_HOOK_CODE, hook)
    fault = None
    try:
        u.emu_start(0x6a73a0, STOP + 1, count=1000)
    except UcError as ex:
        fault = {'eip': hex(u.reg_read(UC_X86_REG_EIP)), 'error': str(ex)}
    require(fault is not None or u.reg_read(UC_X86_REG_EIP) == STOP, 'instruction limit')
    if fault:
        require(fault['eip'] == '0x6a8c93', f'unexpected fault {fault}')
    return {'words': [f'{w & 0xffffffff:08x}' for w in words], 'seed': seed, 'clock': signed(clock),
            'deadline_before': signed(deadline), 'deadline_after': signed(get(CTX + 0xc4)),
            'variables_before': list(variables), 'variables_after': [signed(get(VARS + i * 4)) for i in range(3)],
            'result': signed(get(CTX + 0x48)), 'pc': signed(get(CTX + 0x3c)),
            'rng_state_after': get(MAP + 0x1eab3c), 'calls': calls, 'fault': fault}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--exe', type=Path, required=True)
    parser.add_argument('--corpus', type=Path, required=True)
    parser.add_argument('--out', type=Path, required=True)
    args = parser.parse_args()
    raw = args.exe.read_bytes()
    require(hashlib.sha256(raw).hexdigest() == SHA, 'PE identity mismatch')
    require(version('unicorn') == '2.1.4' and version('pefile') == '2024.8.26', 'oracle dependency mismatch')
    corpus = json.loads(args.corpus.read_text())
    require(corpus['sha256'] == SHA and len(corpus['rows']) == 62, 'corpus identity/count mismatch')
    pe = pefile.PE(data=raw)
    rows = []
    for row in corpus['rows']:
        actual = probe(pe, [int(w, 16) for w in row['words']], row['seed'], row['clock'], row['deadline_before'], row['variables_before'])
        expected = {k: v for k, v in row.items() if k != 'family'}
        require(actual == expected, f'replay mismatch at row {len(rows)}: {actual}')
        rows.append({'family': row['family'], **actual})
    require(sum(row['fault'] is not None for row in rows) == 5, 'fault count mismatch')
    extras = []
    cases = [
        ('SETTIMER-cached-duration', [0x8000005f, 0x40000001], dict(clock=1000, mutation={'variable1': 999, 'deadline': 888})),
        ('GETTIMER-reload-deadline', [0x80000060, 0x40000000], dict(clock=1000, deadline=1500, mutation={'deadline': 1700, 'word1': 7})),
        ('RAND-cached-raw-words', [0x8000001c, 0x40000000, 5], dict(mutation={'word1': 7, 'word2': 0xffff, 'variable1': 999})),
        ('GETTIME-cached-destination', [0x80000007, 0x40000000], dict(clock=-123, mutation={'word1': 7})),
        ('GETTIME-untagged', [0x80000007, 7], dict(clock=2147483647)),
        ('RAND-logical-shift', [0x8000001c, 0x40000000, 5], dict(forced_random=-2147483648)),
    ]
    for name, words, options in cases:
        extras.append({'name': name, 'options': options, **probe(pe, words, **options)})
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_text(json.dumps({'sha256': SHA, 'scope': 'Original dispatcher/helper/RNG instructions. Clock/mutations and one forced RNG return explicitly synthetic.',
                                    'rows': rows, 'extra_rows': extras}, indent=2) + '\n')
    print(json.dumps({'original_rows_replayed': len(rows), 'expected_divide_faults': 5, 'additional_native_rows': len(extras)}))


if __name__ == '__main__':
    main()
