#!/usr/bin/env python3
"""Inc 3150 and 1160. Repeated BUMP 7 midway through a ride, then break and fix.

Use the same Python environment as native_scarab_x86_oracle.py. The two
synthetic tracks and stubs are shared with the existing SHA-bound oracles.
No renderer, scripts, staff or saves are run here. The BUMP sequence is
supplied explicitly, as in gokarts.RSE words 166, 169 and 197.
"""
import contextlib
import io
import json

import native_scarab_x86_oracle as scarab
from native_bumper_x86_oracle import (
    ADD, BOARD, BREAK, DURATION, FIX, LEAVER, OPEN, RIDES,
    SPEED, START, TICK, VEHICLES,
)
from native_path_search_x86_oracle import EXE_SHA256
from native_water_track_x86_oracle import Water

PERSON = 54
AT = 400
PAUSE = 80


def observe(kind):
    if kind == -4:
        native = scarab.N
        with contextlib.redirect_stdout(io.StringIO()):
            handle = scarab.build()
        native.call(OPEN, handle)
    else:
        native = Water()
        native.scenario(0, 1, None, trip=False)
        handle = 0xfffffb00  # Water.station asserts this handle for type -5.
    native.call(SPEED, handle, 60)
    assert native.call(BOARD, handle, PERSON)
    assert native.call(ADD, handle, 0)
    if kind == -4:
        native.call(DURATION, handle, -4)
        native.call(START, handle)

    def state():
        return [native.signed(RIDES + k) for k in (0x50, 0x54, 0x5c, 0x60)]

    def snapshot():
        return (native.seed(), bytes(native.uc.mem_read(RIDES, 0xd0)),
                bytes(native.uc.mem_read(VEHICLES, 0xac)))

    def reopen():
        before = snapshot()
        native.call(OPEN, handle)
        assert before == snapshot(), (kind, '00693810 modified a running ride')

    for _ in range(AT):
        native.call(TICK)
    assert state() == [2, 0, 1, 1], state()
    assert native.state()['vehicles'][0][-2:] == [1, PERSON]
    print(kind, 'midway', native.state())
    # 00693885 / 006938fd both skip initialization if ride +0x50 != 0.
    reopen()
    native.call(BREAK, handle)
    assert state() == [2, 2, 1, 1], state()
    for _ in range(PAUSE):
        native.call(TICK)
    print(kind, 'stopped', native.state())
    reopen()
    native.call(FIX, handle)
    assert state() == [2, 0, 1, 1], state()
    for tick in range(AT + PAUSE + 1, 4001):
        native.call(TICK)
        passenger = native.call(LEAVER, handle)
        if passenger:
            assert passenger == PERSON
            assert not native.call(LEAVER, handle)
            assert state() == [1 if kind == -4 else 2, 0, 0, 0], state()
            return dict(type=kind, tick=tick, passenger=passenger, end=state(), seed=native.seed())
    raise AssertionError((kind, 'no departure after repair', native.state()))


if __name__ == '__main__':
    print('Inc', EXE_SHA256)
    print(json.dumps([observe(-4), observe(-5)]))
