#!/usr/bin/env python3
"""SHA-bound, bounded original-instruction RNG oracle (not a game/Windows run).

Generate with --output NEW.json. --check compares the embedded managed-test
corpus (or an explicit --output file) without rewriting it. No handwritten RNG
implementation supplies the expected outputs. Requires the pinned oracle venv.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import struct
from importlib.metadata import version
from pathlib import Path

import pefile
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE, UC_HOOK_MEM_WRITE
from unicorn.x86_const import (
    UC_X86_REG_EAX, UC_X86_REG_EBP, UC_X86_REG_EBX, UC_X86_REG_ECX,
    UC_X86_REG_EDI, UC_X86_REG_EIP, UC_X86_REG_ESI, UC_X86_REG_ESP,
)

ROOT = Path(__file__).resolve().parents[1]
EXE_SHA256 = '6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7'
OFFSET = 0x1eab3c
OBJECTS = (0x2000000, 0x2400000)
STACK, STOP = 0x3000000, 0x300f000
INSTRUCTIONS = {
    0x40a92f, 0x6493e0, 0x6493e1, 0x6493e3, 0x6493e4, 0x6493ea,
    0x6493f0, 0x6493f5, 0x6493f8, 0x6493fe, 0x649402, 0x649405,
    0x649407, 0x64940d, 0x64940f, 0x649411, 0x649413, 0x649414,
    0x648166, STOP,
}
SEEDS = (
    0, 1, 0x7ffffffe, 0x7fffffff, 0x80000000, 0xfffffffe, 0xffffffff,
    # Inverses selected to reach stored 0, 1, INT_MAX, INT_MIN, UINT_MAX.
    # Selection arithmetic is not used to generate expected native results.
    0x25d60fe5, 0x30eeafe5, 0x21696720, 0x2b625fe5, 0x26f5b720,
)


def require(condition, message):
    if not condition:
        raise ValueError(message)


def signed(value):
    return struct.unpack('<i', struct.pack('<I', value & 0xffffffff))[0]


class NativeRandom:
    def __init__(self):
        for package, expected in [('unicorn', '2.1.4'), ('pefile', '2024.8.26')]:
            require(version(package) == expected, f'{package}: expected {expected}')
        data = (ROOT / 'OGData/Game.exe').read_bytes()
        require(hashlib.sha256(data).hexdigest() == EXE_SHA256, 'Game.exe SHA-256 mismatch')
        pe = pefile.PE(data=data)
        self.uc = Uc(UC_ARCH_X86, UC_MODE_32)
        self.uc.mem_map(pe.OPTIONAL_HEADER.ImageBase,
                        (pe.OPTIONAL_HEADER.SizeOfImage + 0xfff) & ~0xfff)
        self.uc.mem_write(pe.OPTIONAL_HEADER.ImageBase, pe.get_memory_mapped_image())
        self.uc.mem_map(STACK, 0x10000)
        self.guards = {}
        for obj in OBJECTS:
            page = (obj + OFFSET) & ~0xfff
            image = bytes((i * 37 + 19) & 255 for i in range(0x1000))
            self.uc.mem_map(page, 0x1000)
            self.uc.mem_write(page, image)
            self.guards[obj] = image
        self.writes = []
        self.uc.hook_add(UC_HOOK_CODE, self._code)
        self.uc.hook_add(UC_HOOK_MEM_WRITE, self._write)

    def _code(self, uc, address, size, data):
        require(address in INSTRUCTIONS, f'Execution outside whitelist: {address:08x}')
        if address == STOP:
            uc.emu_stop()

    def _write(self, uc, access, address, size, value, data):
        if STACK <= address < STACK + 0x10000:
            return
        targets = [obj + OFFSET for obj in OBJECTS]
        require(address in targets and size == 4, f'Unexpected memory write {address:08x}/{size}')
        self.writes.append((uc.reg_read(UC_X86_REG_EIP), address, value & 0xffffffff))

    def state(self, context):
        return struct.unpack('<I', self.uc.mem_read(OBJECTS[context] + OFFSET, 4))[0]

    def verify_guard(self, context):
        obj = OBJECTS[context]
        page = (obj + OFFSET) & ~0xfff
        actual = bytes(self.uc.mem_read(page, 0x1000))
        expected = bytearray(self.guards[obj])
        struct.pack_into('<I', expected, OFFSET & 0xfff, self.state(context))
        require(actual == expected, 'Non-state byte changed in guarded state page')

    def seed(self, context, seed):
        # ORIGINAL direct assignment from level initialization, not a host write.
        self.uc.reg_write(UC_X86_REG_ESI, OBJECTS[context])
        self.uc.reg_write(UC_X86_REG_EAX, seed)
        self.writes = []
        self.uc.emu_start(0x648166, 0x64816c, count=1)
        require(self.uc.reg_read(UC_X86_REG_EIP) == 0x64816c, 'Seed assignment did not complete')
        require(self.writes == [(0x648166, OBJECTS[context] + OFFSET, seed)], 'Seed store mismatch')
        require(self.state(context) == seed, 'Seed bits were normalized')
        self.verify_guard(context)

    def next(self, context):
        uc = self.uc
        obj = OBJECTS[context]
        uc.reg_write(UC_X86_REG_ECX, obj)
        saved = {UC_X86_REG_EBP: 0x12345678, UC_X86_REG_EBX: 0x87654321,
                 UC_X86_REG_ESI: 0x34567890, UC_X86_REG_EDI: 0x45678901,
                 UC_X86_REG_ECX: obj}
        for reg, value in saved.items():
            uc.reg_write(reg, value)
        sp = STACK + 0x8000
        uc.mem_write(sp, struct.pack('<I', STOP))
        uc.reg_write(UC_X86_REG_ESP, sp)
        self.writes = []
        other_before = self.state(1 - context)
        uc.emu_start(0x40a92f, STOP + 1, count=64)
        require(uc.reg_read(UC_X86_REG_EIP) == STOP, 'Native random did not return within 64 instructions')
        require(uc.reg_read(UC_X86_REG_ESP) == sp + 4, 'Unexpected native stack cleanup')
        require(all(uc.reg_read(reg) == val for reg, val in saved.items()), 'Preserved register changed')
        require(len(self.writes) == 2, 'Expected intermediate and rotated state stores')
        require([w[0] for w in self.writes] == [0x6493f8, 0x649407], 'Unexpected state-write order')
        require(all(w[1] == obj + OFFSET for w in self.writes), 'Wrong context mutated')
        require(self.state(1 - context) == other_before, 'Other emulated map context mutated')
        for i in (0, 1):
            self.verify_guard(i)
        return {'state': self.state(context), 'output': signed(uc.reg_read(UC_X86_REG_EAX)),
                'intermediate': self.writes[0][2]}


def generate():
    oracle = NativeRandom()
    # Initialize both cells through native seed stores before guard checking.
    oracle.seed(0, 0)
    oracle.seed(1, 0)
    cases = []
    for seed in SEEDS:
        oracle.seed(0, seed)
        cases.append({'seed': seed, 'steps': [oracle.next(0) for _ in range(16)]})
    oracle.seed(0, 0x2b625fe5)
    oracle.seed(1, 0xffffffff)
    schedule = [0, 1, 0, 0, 1, 1, 0, 1] * 4
    interleaved = []
    for context in schedule:
        step = oracle.next(context)
        interleaved.append({'context': context, **step,
                            'states': [oracle.state(0), oracle.state(1)]})
    return {'sha256': EXE_SHA256, 'offset': OFFSET, 'cases': cases,
            'interleavedSeeds': [0x2b625fe5, 0xffffffff], 'interleaved': interleaved}


def embedded_corpus():
    text = (ROOT / 'source/OpenTP.Simulation.Tests/FlyingRideRandomCoreTests.cs').read_text()
    start = '// BEGIN NATIVE RANDOM CORPUS\n    private const string NativeCorpus = """\n'
    end = '\n""";\n    // END NATIVE RANDOM CORPUS'
    require(start in text and end in text, 'Embedded native corpus markers missing')
    return json.loads(text.split(start, 1)[1].split(end, 1)[0])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--output', type=Path)
    parser.add_argument('--check', action='store_true')
    args = parser.parse_args()
    actual = generate()
    if args.check:
        expected = json.loads(args.output.read_text()) if args.output else embedded_corpus()
        require(actual == expected, 'Native RNG corpus mismatch')
    else:
        require(args.output is not None, 'Generation requires --output NEW.json')
        with args.output.open('x') as stream:
            json.dump(actual, stream, indent=2)
            stream.write('\n')
    print(json.dumps({'mode': 'check' if args.check else 'generate', 'cases': len(actual['cases']),
                      'sequential_calls': sum(len(c['steps']) for c in actual['cases']),
                      'interleaved_calls': len(actual['interleaved']), 'sha256': EXE_SHA256}))


if __name__ == '__main__':
    main()
