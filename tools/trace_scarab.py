#!/usr/bin/env python3
"""All-tick comparison trace for the -4 port. Reuses the native_scarab_x86_oracle rectangle."""
import contextlib
import gzip
import hashlib
from pathlib import Path
import struct
import sys
import argparse
from native_scarab_x86_oracle import build, N
from native_bumper_x86_oracle import (
    OPEN, SPEED, BOARD, LEAVER, START, ADD, DURATION, TICK, RIDES, VEHICLES, AREAS, EXE_SHA256,
)


def trace(riders, gap, expected, output):
    with contextlib.redirect_stdout(sys.stderr):
        h = build()
    N.call(OPEN, h)
    N.call(SPEED, h, 60)
    records = []

    def step(tag):
        row = [tag, N.seed(), N.dword(RIDES + 0x50), N.dword(RIDES + 0x5c), N.dword(RIDES + 0x60)]
        for slot in range(riders):
            a = VEHICLES + slot * 0xac
            state = struct.unpack('<43i', N.uc.mem_read(a, 0xac))
            if not (state[0] & 1):
                continue
            row.extend([slot, state[0] & ~0x200000, *state[13:24], state[26], *state[27:32],
                        state[34], state[35], (state[38] - AREAS) // 32 if state[38] else -1,
                        N.dword(state[12]) if state[12] else 0])
        row.append(N.call(LEAVER, h))
        records.append(','.join(map(str, row)) + '\n')

    for i in range(riders):
        assert N.call(BOARD, h, 54 + i)
        assert N.call(ADD, h, 0)
        step(-1000 - i)
        for t in range(gap):
            N.call(TICK)
            step(-1 - (i * gap + t))
    N.call(DURATION, h, -4)
    N.call(START, h)
    step(0)
    for t in range(1, 4501):
        N.call(TICK)
        step(t)
        if not N.dword(RIDES + 0x5c):
            break
    assert t == expected
    data = ''.join(records).encode()
    if output is not None:
        (output / ('trace%d.csv.gz' % riders)).write_bytes(gzip.compress(data, mtime=0))
    print(riders, gap, t, len(records), len(data), hashlib.sha256(data).hexdigest())


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--output', type=Path)
    args = parser.parse_args()
    print(EXE_SHA256)
    trace(1, 0, 2130, args.output)
    trace(4, 40, 2871, args.output)
