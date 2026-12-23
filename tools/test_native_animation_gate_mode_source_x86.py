#!/usr/bin/env python3
"""Exercise the original FUN_004ddae0 mode-argument call site in bounded x86."""
from __future__ import annotations

import hashlib
import importlib.metadata
import json
import os
import struct
from pathlib import Path

import pefile
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_EAX, UC_X86_REG_EIP, UC_X86_REG_ESP

ROOT = Path(os.environ.get("OPENTPI_ROOT", Path(__file__).resolve().parents[1]))
GAME = ROOT / "OGData" / "Game.exe"
EXPECTED_SHA = "6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7"
ENTRY = 0x004DDAE0
VERTEX_THUNK = 0x004024B4
FTOL = 0x0086FAB0
ENTRY_END = 0x004DE416
STACK = 0x03010000
STOP = 0x0301F000
SCRATCH = 0x02000000


def check(ok: bool, message: str) -> None:
    if not ok:
        raise RuntimeError(message)


def sha(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def f32(value: float) -> int:
    return struct.unpack("<I", struct.pack("<f", value))[0]


def run_case(pe: pefile.PE, model_mode: int, target_mode: int) -> dict:
    uc = Uc(UC_ARCH_X86, UC_MODE_32)
    image_size = (pe.OPTIONAL_HEADER.SizeOfImage + 0xFFF) & ~0xFFF
    uc.mem_map(0x00400000, image_size)
    uc.mem_write(0x00400000, pe.get_memory_mapped_image())
    uc.mem_map(SCRATCH, 0x100000)
    uc.mem_map(0x03000000, 0x20000)

    def put(address: int, value: int) -> None:
        uc.mem_write(address, struct.pack("<I", value & 0xFFFFFFFF))

    def get(address: int) -> int:
        return struct.unpack("<I", uc.mem_read(address, 4))[0]

    context = SCRATCH + 0x1000
    model = SCRATCH + 0x2000
    target = SCRATCH + 0x3000
    descriptor = SCRATCH + 0x4000
    track = SCRATCH + 0x5000
    payload = SCRATCH + 0x6000
    calls: list[dict] = []
    boundaries: list[dict] = []
    unexpected: list[str] = []

    # Satisfy the entry time guard and the arguments read at the vertex-handler call.
    put(context + 0x1C, f32(2.0))
    put(context + 0x20, f32(1.0))
    put(model + 0x30, model_mode)
    put(target + 0x30, target_mode)
    put(descriptor + 0x08, payload + 0x100)
    put(track + 0x04, 0x1000)  # vertex payload, without the 0x4000 alternate path
    put(track + 0x28, payload)

    def hook(uc: Uc, address: int, size: int, _data: object) -> None:
        if address == STOP:
            uc.emu_stop()
            return
        if address == FTOL:
            sp = uc.reg_read(UC_X86_REG_ESP)
            boundaries.append({"address": hex(address), "kind": "fixture-controlled __ftol result", "eax": "0x0"})
            uc.reg_write(UC_X86_REG_EAX, 0)
            uc.reg_write(UC_X86_REG_EIP, get(sp))
            uc.reg_write(UC_X86_REG_ESP, sp + 4)
            return
        if address == VERTEX_THUNK:
            sp = uc.reg_read(UC_X86_REG_ESP)
            args = [get(sp + 4 + 4 * i) for i in range(5)]
            calls.append({"address": hex(address), "arguments": [hex(x) for x in args]})
            # Stop at the call boundary instead of invoking the handler: this probe
            # asserts only how the original caller sources its fifth argument.
            uc.reg_write(UC_X86_REG_EAX, 0)
            uc.reg_write(UC_X86_REG_EIP, get(sp))
            uc.reg_write(UC_X86_REG_ESP, sp + 4)
            return
        if not ENTRY <= address < ENTRY_END:
            unexpected.append(hex(address))
            uc.emu_stop()

    uc.hook_add(UC_HOOK_CODE, hook)
    put(STACK, STOP)
    for i, value in enumerate((context, model, descriptor, target, track)):
        put(STACK + 4 + i * 4, value)
    uc.reg_write(UC_X86_REG_ESP, STACK)
    uc.emu_start(ENTRY, STOP + 1, count=200000)

    check(not unexpected, f"unadmitted instruction addresses executed: {unexpected}")
    check(len(boundaries) == 1, f"expected one fixture-controlled __ftol boundary, observed {len(boundaries)}")
    check(uc.reg_read(UC_X86_REG_EIP) == STOP, "FUN_004ddae0 did not return through the bounded harness")
    check(len(calls) == 1, f"expected one FUN_004dd680 call, observed {len(calls)}")
    observed_mode = int(calls[0]["arguments"][4], 16)
    check(observed_mode == (model_mode & 4), f"mode argument {observed_mode:#x} != modelState+0x30 bit4 {(model_mode & 4):#x}")
    check((get(model + 0x30) & 4) == (model_mode & 4), "post-call flag update changed model mode bit4")
    return {
        "model_state_plus30_before": hex(model_mode),
        "target_state_plus30_before": hex(target_mode),
        "captured_fun_004dd680_arguments": calls[0]["arguments"],
        "captured_mode_argument": hex(observed_mode),
        "fixture_controlled_boundaries": boundaries,
        "model_state_plus30_after": hex(get(model + 0x30)),
        "verified_mode_source": "modelState+0x30 & 4, not targetState+0x30",
    }


def main() -> None:
    raw = GAME.read_bytes()
    check(sha(raw) == EXPECTED_SHA, "Game.exe SHA-256 mismatch")
    check(importlib.metadata.version("unicorn") == "2.1.4", "Unicorn version mismatch")
    check(importlib.metadata.version("pefile") == "2024.8.26", "pefile version mismatch")
    pe = pefile.PE(data=raw)
    cases = [
        run_case(pe, model_mode=0x00, target_mode=0x04),
        run_case(pe, model_mode=0x04, target_mode=0x00),
    ]
    check([int(c["captured_mode_argument"], 16) for c in cases] == [0, 4], "opposed model/mesh sentinel cases did not distinguish the source")
    print(json.dumps({"exe_sha256": sha(raw), "entry": hex(ENTRY), "cases": cases, "verified": True, "scope": "Original FUN_004ddae0 instructions through the FUN_004dd680 call boundary; __ftol and the vertex handler are fixture-controlled boundaries; no renderer executed."}, indent=2))


if __name__ == "__main__":
    main()