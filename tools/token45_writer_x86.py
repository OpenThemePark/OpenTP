#!/usr/bin/env python3
"""PE-backed x86 emulation of the token-0x45 writer path."""
import argparse
import json
import struct
import sys

from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE, UcError
from unicorn.x86_const import (UC_X86_REG_EAX, UC_X86_REG_ECX, UC_X86_REG_EDX,
                               UC_X86_REG_EIP, UC_X86_REG_ESP)
from token45_reader_x86 import mapped_pe, run_case, BASE, STACK, STREAM, VMEM, STUB, VT, INDEX, require

END = STUB + 0xff0
CALLER = 0x48DD90
RELAY = 0x407469
BODY = 0x41CF40
DIAGNOSTIC = 0x403E45
ENABLED = 0xA03C70


def run_writer(pe_data, *, word, enabled=1, gate=0, short_at=0):
    digest, image = pe_data
    u = Uc(UC_ARCH_X86, UC_MODE_32)
    u.mem_map(BASE, (len(image) + 0xfff) & ~0xfff)
    u.mem_write(BASE, image)
    for address in (STACK, STREAM, VMEM, STUB):
        u.mem_map(address, 0x10000)
    u.mem_write(ENABLED, struct.pack('<I', enabled))
    u.mem_write(ENABLED + 0x24, struct.pack('<I', gate))
    u.mem_write(ENABLED + 0x0c, struct.pack('<I', VT))
    u.mem_write(VT + 0x0c, struct.pack('<I', STUB))
    u.mem_write(VMEM + 0x14, struct.pack('<I', INDEX))
    esp = STACK + 0x8000
    u.mem_write(esp, struct.pack('<III', END, VMEM, word & 0xffffffff) + b'\xcc' * 0x100)
    u.reg_write(UC_X86_REG_ESP, esp)
    u.reg_write(UC_X86_REG_EIP, CALLER)
    u.reg_write(UC_X86_REG_ECX, 0xcccccccc)
    u.reg_write(UC_X86_REG_EDX, 0xA5C3D7E9)
    requests, diagnostics, visits, state = [], [], [], {}

    def hook(uc, address, size, data):
        sp = uc.reg_read(UC_X86_REG_ESP)
        if address in (CALLER, RELAY, BODY):
            visits.append(address)
        if address == BODY:
            require(uc.reg_read(UC_X86_REG_ECX) == ENABLED, 'writer receiver')
            require(struct.unpack('<III', uc.mem_read(sp+4, 12)) ==
                    (69, 0xa5c30000 | INDEX, word & 0xffffffff), 'writer arguments')
        if address == STUB:
            src = struct.unpack('<I', uc.mem_read(sp + 4, 4))[0]
            length = struct.unpack('<I', uc.mem_read(sp + 8, 4))[0]
            n = len(requests) + 1
            require(uc.reg_read(UC_X86_REG_ECX) == ENABLED + 0x0c,
                    f'stub request {n}: ECX={uc.reg_read(UC_X86_REG_ECX):08x}')
            expected = [(0x45, 1), (INDEX, 2), (word & 0xffff, 2)]
            require(n <= 3 and length == expected[n-1][1], f'stub request {n}: length {length}')
            require(src == esp - 12 + 4*(n-1), f'wrong source {src:08x}')
            raw = bytes(uc.mem_read(src, length))
            require(raw == struct.pack('<I', expected[n-1][0])[:length],
                    f'stub request {n}: source {src:08x}, bytes {raw.hex()}')
            accepted = length - 1 if n == short_at else length
            requests.append({'number': n, 'source': f'{src:08x}', 'requested': length,
                             'bytes': raw.hex(), 'returned': accepted})
            uc.reg_write(UC_X86_REG_EAX, accepted)
            uc.reg_write(UC_X86_REG_ESP, sp + 12)  # thiscall callee ret 8
            uc.reg_write(UC_X86_REG_EIP, struct.unpack('<I', uc.mem_read(sp, 4))[0])
        elif address == DIAGNOSTIC:
            args = [struct.unpack('<I', uc.mem_read(sp + 4 + 4*i, 4))[0] for i in range(5)]
            expected = [2, 0x9A70E8, 69, INDEX, word & 0xffff]
            require(args == expected, f'diagnostic arguments {[hex(x) for x in args]} != {[hex(x) for x in expected]}')
            diagnostics.append({'address': '00403e45', 'args': args})
            uc.reg_write(UC_X86_REG_EAX, 0)
            uc.reg_write(UC_X86_REG_ESP, sp + 4)
            uc.reg_write(UC_X86_REG_EIP, struct.unpack('<I', uc.mem_read(sp, 4))[0])
        elif address == END:
            state.update(eip=address, esp=sp)
            uc.emu_stop()

    u.hook_add(UC_HOOK_CODE, hook)
    try:
        u.emu_start(CALLER, 0, count=1000)
    except (UcError, RuntimeError) as exc:
        raise RuntimeError(f'{exc}; EIP={u.reg_read(UC_X86_REG_EIP):08x} ESP={u.reg_read(UC_X86_REG_ESP):08x}') from exc
    require(state.get('eip') == END, f'writer did not return to END; EIP={u.reg_read(UC_X86_REG_EIP):08x}')
    require(state['esp'] == esp + 4, f'final ESP={state["esp"]:08x}, expected {esp+4:08x}')
    require(visits == [CALLER, RELAY, BODY], 'writer path')
    blocked = bool(gate) or not bool(enabled)
    require((not requests and not diagnostics) if blocked else len(requests) == 3,
            f'wrong calls with enabled={enabled} gate={gate}: requests={requests}, diagnostic={diagnostics}')
    if blocked:
        require(state['esp'] == esp + 4, 'guard path stack imbalance')
    else:
        require(len(diagnostics) == 1, f'expected one diagnostic, got {diagnostics}')
    payload = b''.join(bytes.fromhex(r['bytes'])[:r['returned']] for r in requests)
    return {'payload': payload.hex(), 'requests': requests, 'diagnostics': diagnostics,
            'visits': [f'{x:08x}' for x in visits], 'eip': f'{state["eip"]:08x}',
            'esp': f'{state["esp"]:08x}', 'sha256': digest}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('pe')
    args = parser.parse_args()
    try:
        pe_data = mapped_pe(args.pe)
        cases = {}
        specs = [('word_5678', dict(word=0x5678)), ('word_ffffffff', dict(word=0xffffffff)),
                 ('short_1', dict(word=0x5678, short_at=1)), ('short_2', dict(word=0x5678, short_at=2)),
                 ('short_3', dict(word=0x5678, short_at=3)), ('guard_disabled', dict(word=0x5678, enabled=0)),
                 ('guard_gate', dict(word=0x5678, gate=1))]
        for name, cfg in specs:
            writer = run_writer(pe_data, **cfg)
            frame = bytes.fromhex(writer['payload'])
            short = cfg.get('short_at', 0)
            blocked = not cfg.get('enabled', 1) or cfg.get('gate', 0)
            row = {'writer': writer}
            if short == 1:
                require(frame == bytes.fromhex('07007856'), 'unexpected missing token frame')
                row['excluded'] = 'missing token; not dispatched as 0x45'
            else:
                complete = not blocked and not short
                require(len(frame) == (0 if blocked else 5 if complete else 4), 'frame size')
                reader = run_case(pe_data, name=name, frame=frame, word=cfg['word'] & 0xffff,
                                  short_at=2 if short else 0, invoke=complete)
                require(sum(x['returned'] for x in reader['reads']) == len(frame), 'consumption')
                require(reader['eax'] == int(complete), 'unexpected reader status')
                row['reader'] = reader
            cases[name] = row
        print(json.dumps({'cases': cases}, sort_keys=True, separators=(',', ':')))
        return 0
    except Exception as exc:
        print(json.dumps({'error': f'{type(exc).__name__}: {exc}'}, sort_keys=True, separators=(',', ':')))
        return 1


if __name__ == '__main__':
    sys.exit(main())
