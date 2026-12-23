#!/usr/bin/env python3
"""PE-backed Unicorn oracle for the original token-0x45 reader."""
import argparse
import hashlib
import json
import struct
import sys
from pathlib import Path

import pefile
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE, UC_HOOK_MEM_WRITE, UcError
from unicorn.x86_const import (UC_X86_REG_EAX, UC_X86_REG_EBP, UC_X86_REG_EBX,
    UC_X86_REG_ECX, UC_X86_REG_EDI, UC_X86_REG_EIP, UC_X86_REG_ESI,
    UC_X86_REG_ESP)

EXPECTED = '6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7'
BASE, STACK, STREAM, VMEM = 0x400000, 0x10000000, 0x10010000, 0x10020000
STUB_PAGE, VT, STUB = 0x10030000, 0x10030100, 0x10030000
INDEX = 7
SLOT = 0xA14818 + INDEX * 4
STOPS = {0x41e28f, 0x41e2af, 0x41e300}


def require(ok, message):
    if not ok:
        raise RuntimeError(message)


def mapped_pe(path):
    raw = Path(path).read_bytes()
    digest = hashlib.sha256(raw).hexdigest()
    require(digest == EXPECTED, f'PE SHA256 mismatch: {digest}')
    pe = pefile.PE(data=raw, fast_load=True)
    image = pe.get_memory_mapped_image()
    require(pe.OPTIONAL_HEADER.ImageBase == BASE, 'unexpected PE image base')
    return digest, image


def initialize_class(u, owner):
    # Same constructor boundary as person_replay_table_x86_probe.py. The FS
    # exception chain belongs to this prefix only, not the later dispatcher.
    u.mem_map(0, 0x1000)
    u.mem_write(0, b'\xff' * 4)
    u.mem_write(owner + 0x34, b'\xa5' * 1024)
    sp = STACK + 0x6000
    u.reg_write(UC_X86_REG_ESP, sp)
    u.reg_write(UC_X86_REG_ECX, owner)
    stores, diagnostics = [], []

    def diagnostic(cpu, pc, size, data):
        top = cpu.reg_read(UC_X86_REG_ESP)
        ret, level, msg = struct.unpack('<III', cpu.mem_read(top, 12))
        diagnostics.append((ret, level, msg))
        cpu.reg_write(UC_X86_REG_ESP, top + 4)
        cpu.reg_write(UC_X86_REG_EIP, ret)

    def observe(cpu, access, addr, size, value, data):
        stores.append([cpu.reg_read(UC_X86_REG_EIP), addr-owner, size, value])

    h = u.hook_add(UC_HOOK_CODE, diagnostic, begin=0x403e45, end=0x403e45)
    k = u.hook_add(UC_HOOK_MEM_WRITE, observe, begin=owner+0x148, end=owner+0x14b)
    u.emu_start(0x4097aa, 0x41c419, count=500)
    u.hook_del(h)
    u.hook_del(k)
    u.mem_unmap(0, 0x1000)
    require(u.reg_read(UC_X86_REG_EIP) == 0x41c419 and
            u.reg_read(UC_X86_REG_ESP) == sp-0xb0, 'constructor prefix exit')
    require(diagnostics == [(0x41c327, 2, 0x9a7074)], 'constructor diagnostic')
    require(stores == [[0x41c407, 0x148, 4, 6]], f'class stores: {stores}')
    return stores[0]


def run_case(pe_data, *, name, word=0x5678, short_at=0, null_entry=False,
             gate=None, duplicate=False, invoke=True, payload=None, frame=None):
    digest, image = pe_data
    u = Uc(UC_ARCH_X86, UC_MODE_32)
    u.mem_map(BASE, (len(image) + 0xfff) & ~0xfff)
    u.mem_write(BASE, image)
    for address in (STACK, STREAM, VMEM, STUB_PAGE):
        u.mem_map(address, 0x10000)
    entry = 0 if null_entry else VMEM
    flags = 0x8040 if gate is not None else 0x40
    initial_speed = word if duplicate else 0
    u.mem_write(SLOT, struct.pack('<I', entry))
    u.mem_write(VMEM, struct.pack('<I', flags))
    u.mem_write(VMEM + 0x30, struct.pack('<I', initial_speed))
    u.mem_write(0xA03C94, struct.pack('<I', gate or 0))
    u.mem_write(VT + 8, struct.pack('<I', STUB))
    u.mem_write(STREAM, struct.pack('<I', VT))
    # For captured bytes, short_at is an expectation only, never a read override.
    dispatch = frame is not None
    if dispatch:
        require(payload is None, 'frame and payload are mutually exclusive')
        require(not frame or frame[0] == 0x45, 'unexpected token')
        payload = frame
        class_store = initialize_class(u, STREAM + 0x1000)
        # Only the stream vtable is replaced; keep the native class table.
        u.mem_write(STREAM + 0x100c, struct.pack('<I', VT))
        u.reg_write(UC_X86_REG_ECX, STREAM + 0x1000)
    if payload is None:
        payload = struct.pack('<HH', INDEX, word)
        if short_at:
            payload = payload[:2 * short_at - 1]
    if payload:
        u.mem_write(STREAM + 0x100, payload[:5])
    # Function-entry ESP is the native local-frame ESP. Keep all locals poisoned.
    esp = STACK + 0x8000
    u.mem_write(esp, struct.pack('<I', 0xDEADBEEF) + b'\xcc' * 0x200)
    u.reg_write(UC_X86_REG_ESP, esp)
    u.reg_write(UC_X86_REG_EIP, 0x41e277)
    u.reg_write(UC_X86_REG_EDI, 0x45)
    u.reg_write(UC_X86_REG_ESI, STREAM)
    u.reg_write(UC_X86_REG_EBP, 0xEEEEEEEE)
    u.reg_write(UC_X86_REG_EBX, 0xDDDDDDDD)
    reads, calls, visits, writes, stopped = [], [], [], [], {}
    if dispatch:
        u.reg_write(UC_X86_REG_ESP, esp + 0xb8)
        u.reg_write(UC_X86_REG_EDI, 0xcccccccc)
        u.reg_write(UC_X86_REG_ESI, 0xcccccccc)
    empty = dispatch and not frame
    complete = short_at == 0 and not empty

    def on_write(uc, access, address, size, value, data):
        if VMEM <= address < VMEM + 4:
            writes.append({'address': f'{address:08x}', 'size': size, 'value': value & ((1 << (size * 8)) - 1)})

    def on_code(uc, address, size, data):
        if address in STOPS or (dispatch and address == 0x41ddf8):
            stopped.update(address=address, eax=uc.reg_read(UC_X86_REG_EAX))
            uc.emu_stop()
            return
        if address in (0x40454d, 0x48ddc0, 0x40504c, 0x47c690):
            visits.append(address)
        esp_now = uc.reg_read(UC_X86_REG_ESP)
        if address == STUB:
            dst = struct.unpack('<I', uc.mem_read(esp_now + 4, 4))[0]
            count = struct.unpack('<I', uc.mem_read(esp_now + 8, 4))[0]
            idx = len(reads)
            pos = sum(r['returned'] for r in reads)
            field = idx - int(dispatch)
            width = 1 if field == -1 else 2
            result = min(width, max(0, len(payload) - pos))
            reads.append({'dst': dst, 'requested': count, 'returned': result})
            require(count == width, f'{name}: stream read {idx + 1} requested {count}, expected {width}')
            expected_dst = esp + {-1: 0x30, 0: 0x10, 1: 0x20}[field]
            require(dst == expected_dst, f'{name}: read {idx + 1} dst {dst:08x}, expected {expected_dst:08x}')
            require(field < 2 and uc.reg_read(UC_X86_REG_ECX) == (STREAM + 0x100c if dispatch else STREAM), f'{name}: bad stream')
            if result:
                uc.mem_write(dst, bytes(uc.mem_read(STREAM + 0x100 + pos, result)))
            uc.reg_write(UC_X86_REG_EAX, result)
            uc.reg_write(UC_X86_REG_ESP, esp_now + 12)
            uc.reg_write(UC_X86_REG_EIP, struct.unpack('<I', uc.mem_read(esp_now, 4))[0])
            return
        if address == 0x403e45:
            args = [struct.unpack('<I', uc.mem_read(esp_now + 4 + 4*i, 4))[0] for i in range(5)]
            expected = [2, 0x9A7764, 0x45, INDEX, word]
            require(args == expected, f'{name}: diagnostic args {[hex(x) for x in args]} != {[hex(x) for x in expected]}')
            calls.append({'address': '00403e45', 'args': args})
            uc.reg_write(UC_X86_REG_EAX, 0)
            uc.reg_write(UC_X86_REG_ESP, esp_now + 4)
            uc.reg_write(UC_X86_REG_EIP, struct.unpack('<I', uc.mem_read(esp_now, 4))[0])
            return
        if address == 0x47e520:
            args = [struct.unpack('<I', uc.mem_read(esp_now + 4 + 4*i, 4))[0] for i in range(3)]
            require(invoke, f'{name}: unexpected 0047e520 call')
            require(args == [VMEM, word, 0], f'{name}: 0047e520 args {[hex(x) for x in args]}')
            calls.append({'address': '0047e520', 'args': args})
            uc.reg_write(UC_X86_REG_EAX, 1)
            uc.reg_write(UC_X86_REG_ESP, esp_now + 4)
            uc.reg_write(UC_X86_REG_EIP, struct.unpack('<I', uc.mem_read(esp_now, 4))[0])

    u.hook_add(UC_HOOK_MEM_WRITE, on_write)
    u.hook_add(UC_HOOK_CODE, on_code)
    try:
        u.emu_start(0x41ddd0 if dispatch else 0x41e277, 0, count=500)
    except (UcError, RuntimeError) as exc:
        raise RuntimeError(f'{name}: {exc}; EIP={u.reg_read(UC_X86_REG_EIP):08x}') from exc
    require('address' in stopped, f'{name}: execution did not stop at native epilogue')
    expected_stop = 0x41ddf8 if empty else 0x41e300 if complete else (0x41e28f if short_at == 1 else 0x41e2af)
    expected_eax = 1 if complete else 0
    require(stopped == {'address': expected_stop, 'eax': expected_eax}, f'{name}: stop/EAX {stopped}')
    require(len(reads) == int(dispatch) + (0 if empty else 2 if complete or short_at == 2 else 1), f'{name}: read count {len(reads)}')
    expected_calls = (['00403e45'] if complete else []) + (['0047e520'] if invoke else [])
    require([c['address'] for c in calls] == expected_calls, f'{name}: calls {calls}')
    expected_visits = [0x40454d, 0x48ddc0, 0x40504c, 0x47c690] if complete else []
    require(visits == expected_visits, f'{name}: relay/body visits {[hex(x) for x in visits]}')
    final_flags = struct.unpack('<I', u.mem_read(VMEM, 4))[0]
    desired_flags = flags | (0x8000 if complete and entry else 0)
    require(final_flags == desired_flags, f'{name}: final VMEM flags {final_flags:08x}, expected {desired_flags:08x}; visits={[hex(x) for x in visits]}, calls={calls}, reads={reads}, writes={writes}')
    require(writes == ([dict(address=f'{VMEM:08x}', size=4, value=desired_flags)] if complete and entry else []), f'{name}: VMEM write observation {writes}')
    require(struct.unpack('<I', u.mem_read(VMEM + 0x30, 4))[0] == initial_speed, f'{name}: speed field unexpectedly changed')
    return {**({'class_store': class_store} if dispatch else {}), 'initial_flags': flags, 'gate': gate or 0, 'entry': entry, 'initial_speed': initial_speed, 'word': word, 'stop': f'{stopped["address"]:08x}', 'eax': stopped['eax'], 'reads': reads,
            'calls': calls, 'visits': [f'{x:08x}' for x in visits], 'flags': final_flags,
            'writes': writes, 'sha256': digest}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('pe')
    args = parser.parse_args()
    try:
        pe_data = mapped_pe(args.pe)
        results = {}
        specs = [
            ('normal', dict()), ('short_first', dict(short_at=1, invoke=False)),
            ('short_second', dict(short_at=2, invoke=False)),
            ('ffff', dict(word=0xffff)), ('duplicate', dict(duplicate=True, invoke=False)),
            ('null_entry', dict(null_entry=True, invoke=False)),
            ('gate0', dict(gate=0, invoke=False)), ('gate1', dict(gate=1)),
        ]
        for name, cfg in specs:
            results[name] = run_case(pe_data, name=name, **cfg)
        print(json.dumps({'cases': results}, sort_keys=True, separators=(',', ':')))
        return 0
    except Exception as exc:
        print(json.dumps({'error': f'{type(exc).__name__}: {exc}'}, sort_keys=True, separators=(',', ':')))
        return 1


if __name__ == '__main__':
    sys.exit(main())
