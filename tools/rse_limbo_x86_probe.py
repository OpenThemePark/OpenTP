#!/usr/bin/env python3
"""Replay 006a73a0 opcodes 58..62 with the existing SHA-bound oracle.

Run with Game.exe as the only argument. Only the park clock is a fixture.
The original handlers read and write capacity, count, deadlines and people.
"""
import hashlib
import json
import struct
import sys
from pathlib import Path

import pefile
from rse_native_instruction_x86_oracle import SHA, CTX, VARS, run, check


def trace(pe, name, instructions, size=2):
    # The oracle records CTX and 16 bytes at VARS. Use those bytes for two
    # native slots, and point +1c at four scratch dwords in the captured tail.
    args = CTX + 0xd0
    words, calls = [], []
    for now, opcode, *operands in instructions:
        words.extend([0x80000000 | opcode, *operands])
        calls.append({} if now is None else {'now': now})
    calls[0].update(before={0x1c: args, 0x24: VARS, 0x58: size, 0x60: 0},
                    memory={VARS: 0, args: 31, args + 4: 5})
    case = run(pe, {'name': name, 'words': words, 'calls': calls})
    rows = []
    for row, (now, op, *_) in zip(case['rows'], instructions, strict=True):
        ctx = bytes.fromhex(row['context'])
        read = lambda pos: struct.unpack_from('<i', ctx, pos)[0]
        clocks = [event[1] for event in row['events'] if event[0] == 'clock']
        check(clocks == ([] if now is None else [now]), 'unexpected clock reads')
        rows.append(dict(op=op, clocks=clocks, pc=read(0x3c), result=read(0x48),
                         count=read(0x60), out=read(0xd8),
                         slots=struct.unpack('<4i', bytes.fromhex(row['variables']))))
    return rows


def main():
    data = Path(sys.argv[1]).read_bytes()
    check(hashlib.sha256(data).hexdigest() == SHA, 'unexpected Game.exe')
    pe = pefile.PE(data=data, fast_load=True)
    v0, v1, dest = 0x40000000, 0x40000001, 0x40000002
    cases = {
        'slots': trace(pe, 'limbo slots', [
            (None, 62, 0), (91000, 58, v0, v1), (91000, 58, 42, 1),
            (None, 58, 93, 1), (None, 61, dest), (None, 62, 0),
            (92000, 59, dest), (92001, 59, dest), (None, 60, 0),
            (92001, 58, 53, 5), (None, 60, dest), (None, 61, 0),
            (None, 62, dest), (97002, 59, 0), (None, 60, dest),
        ]),
        'signed': trace(pe, 'limbo signed', [
            (0x7ffffff0, 58, 0xffff, 1), (0x7ffffff0, 59, dest),
            (9000, 58, 77, 0x4100ffff), (9000, 59, dest),
        ]),
        'zero': trace(pe, 'limbo zero person', [
            (1000, 58, 0, 1), (1000, 58, 7, 0), (None, 61, dest),
            (None, 62, dest), (1001, 59, dest), (None, 60, dest),
        ], size=1),
        'empty': trace(pe, 'limbo no slots', [
            (None, 58, 1, 1), (1000, 59, dest), (None, 60, dest),
        ], size=0),
    }
    print(json.dumps({'sha256': SHA, 'cases': cases}, separators=(',', ':')))


if __name__ == '__main__':
    main()
