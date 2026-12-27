"""Regenerate the signed loop marker fixture for the Inc geometry bench.

Run with the project's x86 oracle environment. By default verify the existing
JSON byte for byte. Pass --write to regenerate it. No game or scene required.
"""
import argparse
import hashlib
import json
from pathlib import Path
import struct
from native_inc_loop_guide import (
    EXE_SHA256, ROOT, Pylon, u, SI, DI, BP, SP, sp, pts, settings, ctrl, pos,
    put, rd, run, call, phases,
)

RIDES = {3185: "kingtut", 4208: "miner", 4500: "power"}


def turn_yaw(yaw, turn):
    # 0049069a adds the original catalogue angle. UI turns run clockwise.
    u.reg_write(SP, sp)
    u.reg_write(SI, 0)
    put(sp + 0x44, "f", yaw)
    put(sp + 0x28, "I", 0)
    put(sp + 0x60, "I", (-turn) % 4 * 90)
    run(0x49069a, 0x4906b7)
    return rd(sp + 0x44, "f")[0]


def factor(yaw, phase, x, z, entry, outer_loop):
    here, other, outer = pts[:3]
    put(here + 0xe0, "f", yaw)
    put(here + 0xf8, "f", phase)
    u.reg_write(SI, here)
    u.reg_write(BP, sp + 0x100)
    u.reg_write(SP, sp)
    run(0x46f689, 0x46f6d4)
    u.reg_write(DI, here)
    u.reg_write(SP, sp)
    run(0x46f1ae, 0x46f1ee)
    put(here + 8, "I", 0xc7 if entry else 0x47)
    put(other + 8, "I", 0x47 if entry else 0xc7)
    put(outer + 8, "I", 0x40 if outer_loop else 0)
    # 0046f4c8..f8 copies tile centres into +4c and +54. Marker positions
    # are only used later, by 00471270, to measure each of the two spans.
    put(here + 0x4c, "3f", 505, 30, 505)
    put(other + 0x4c, "3f", 505 + 10*x, 60, 505 + 10*z)
    put(outer + 0x4c, "3f", 405, 10, 495)
    put(here + 0x64, "II", other if entry else outer, outer if entry else other)
    knot = here + 0x300
    put(knot + 0x10, "I", here)
    put(settings + 8, "f", 1.25)  # 0046df85 and 0046df8d
    put(ctrl, "I", 0x4000)
    # A unit tangent and two unit spans expose the two factors directly.
    put(pos, "3f", 0., 1., 0.)
    call(0x470d40, "IIIffI", settings, pos, knot, 1., 1., ctrl)
    incoming, outgoing = -rd(knot + 0x20, "f")[0], rd(knot + 0x2c, "f")[0]
    inside, outside = (outgoing, incoming) if entry else (incoming, outgoing)
    assert abs(outside - (inside if outer_loop else 1.7)) < 1e-6
    return inside


def generate():
    data = {}
    changed = 0
    for path in sorted((ROOT / "OGData/Data").glob("*[Cc]oasters/*.cos")):
        b = path.read_bytes()
        ride, = struct.unpack_from("<i", b, 140)
        if ride not in RIDES:
            continue
        model = Pylon(RIDES[ride])
        count, = struct.unpack_from("<i", b, 12964)
        at = 12968 + 10*count
        rows = [[], [], [], []]
        for i in range(count):
            flags, kind, yaw, height, phase, dc, links = struct.unpack_from("<IIffffI", b, at)
            at += 28 + links*4
            if not flags & 64:
                continue
            assert not flags & 0x10000000
            entry = bool(flags & 128)
            partner = i + (1 if entry else -1)
            assert 0 <= partner < count
            x, z = struct.unpack_from("<ii", b, 12968 + i*10)
            dx, dz = struct.unpack_from("<ii", b, 12968 + partner*10)
            dx, dz = dx - x, dz - z
            for turn, (cx, cz) in enumerate(((dx, dz), (-dz, dx), (-dx, -dz), (dz, -dx))):
                angle = turn_yaw(yaw, turn)
                _, guide, tangent, _ = model.axes(*phases(angle, phase))
                reach = factor(angle, phase, cx, cz, entry, False)
                assert factor(angle, phase, cx, cz, entry, True) == reach
                changed += abs(reach - 2.1) > 1e-5
                rows[turn].append([i+3, [round(k, 8) for k in guide], [round(k, 8) for k in tangent], reach])
        print(path.name, ride, len(rows[0]) // 2, "loops")
        data[hashlib.sha256(b).hexdigest()] = rows
    count = sum(len(r) for design in data.values() for r in design)
    assert (len(data), count, changed) == (7, 120, 32)
    print(EXE_SHA256, count, "signed markers,", changed, "adjusted factors")
    return json.dumps({"Game.exe": EXE_SHA256, "designs": data}, separators=(",", ":")) + "\n"


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", action="store_true")
    args = parser.parse_args()
    fixture = Path(__file__).with_name("inc_suspended_axes.json")
    result = generate()
    if args.write:
        fixture.write_text(result, encoding="utf-8")
    else:
        assert fixture.read_bytes() == result.encode("utf-8")
