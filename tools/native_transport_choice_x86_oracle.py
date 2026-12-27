"""Run only Game.exe's 0064fb90 vehicle-choice branch, without executing the game."""

import argparse
import hashlib
from pathlib import Path
from struct import pack, unpack

from unicorn import Uc, UC_ARCH_X86, UC_MODE_32
from unicorn.x86_const import UC_X86_REG_EBP, UC_X86_REG_EDX, UC_X86_REG_EIP


def trace(exe):
    binary = exe.read_bytes()
    if hashlib.sha256(binary).hexdigest() != "6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7":
        raise ValueError("Unexpected Game.exe, instruction addresses apply only to the verified edition")
    machine = Uc(UC_ARCH_X86, UC_MODE_32)
    machine.mem_map(0x64F000, 4096)
    machine.mem_write(0x64F000, binary[0x24F000:0x250000])
    park, bp = 0x1000000, 0x1000400
    seed = park + 0x1EAB3C
    machine.mem_map(park, 4096)
    machine.mem_map(seed & ~4095, 4096)
    machine.reg_write(UC_X86_REG_EBP, bp)
    machine.mem_write(bp - 16, pack("<I", park))
    machine.mem_write(seed, pack("<I", 1))
    for request in [1, 2, 3] + [0] * 8:
        machine.mem_write(bp + 12, pack("<I", request))
        machine.emu_start(0x64FCB1, 0x64FCF6, count=30)
        if machine.reg_read(UC_X86_REG_EIP) != 0x64FCF6:
            raise RuntimeError("Vehicle choice did not reach the dispatch switch")
        value, = unpack("<I", machine.mem_read(seed, 4))
        yield request, machine.reg_read(UC_X86_REG_EDX) + 1, value


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("exe", type=Path, nargs="?", default=Path("OGData/Game.exe"))
    for requested, selected, state in trace(parser.parse_args().exe):
        print(f"request={requested} selected={selected} seed={state:08x}")
