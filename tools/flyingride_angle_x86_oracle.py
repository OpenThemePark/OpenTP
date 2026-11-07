#!/usr/bin/env python3
"""Native x87 differential test. Executes SHA-bound PE arithmetic, not Unicorn/libm.

python3 tools/flyingride_angle_x86_oracle.py --build --output /absolute/evidence
The .so is a deployment artifact in output, never silently built by managed code.
"""
import argparse
import ctypes as C
from decimal import Decimal, localcontext
import hashlib
import json
import math
import mmap
import platform
from pathlib import Path
import random
import struct
import subprocess

SHA = "6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7"
ROOT = Path(__file__).resolve().parents[1]


def require(condition, message):
    """Fail verification even under python -O; arguments always evaluate."""
    if not condition:
        raise RuntimeError(message)


def pe_reader(data):
    pe = struct.unpack_from("<I", data, 0x3c)[0]
    count = struct.unpack_from("<H", data, pe + 6)[0]
    opt_size = struct.unpack_from("<H", data, pe + 20)[0]
    image = struct.unpack_from("<I", data, pe + 24 + 28)[0]
    sections = pe + 24 + opt_size
    def read(va, size):
        for i in range(count):
            off = sections + i * 40
            _, rva, raw_size, raw = struct.unpack_from("<IIII", data, off + 8)
            delta = va - image - rva
            if 0 <= delta and delta + size <= raw_size:
                return data[raw + delta:raw + delta + size]
        raise ValueError(f"Unmapped PE address {va:#x}")
    return read


def original_thunk(read):
    # SysV AMD64 ABI z=EDI,x=ESI,scale=RDX,cw=CX. Address plumbing only
    # is relocated. FILD, FPATAN and complete ftol arithmetic use PE bytes.
    require(read(0x6b2864, 4) == read(0x6b286e, 4) == bytes.fromhex("db442418"), 'Verification failed: read(0x6b2864, 4) == read(0x6b286e, 4) == bytes.fromhex("db442418")')
    require(read(0x6b2872, 2) == bytes.fromhex("d9f3"), 'Verification failed: read(0x6b2872, 2) == bytes.fromhex("d9f3")')
    require(read(0x6b2874, 6) == bytes.fromhex("dc0d80f29300"), 'Verification failed: read(0x6b2874, 6) == bytes.fromhex("dc0d80f29300")')
    require(read(0x6b3947, 4) == read(0x6b3951, 4) == bytes.fromhex("db442420"), 'Verification failed: read(0x6b3947, 4) == read(0x6b3951, 4) == bytes.fromhex("db442420")')
    require(read(0x6b3955, 8) == bytes.fromhex("d9f3dc0d70f29300"), 'Verification failed: read(0x6b3955, 8) == bytes.fromhex("d9f3dc0d70f29300")')
    code = bytearray.fromhex("4881ec48020000 480fae442440 dbe3 66894c2420 d96c2420 897c2418")
    code += read(0x6b2864, 4) + bytes.fromhex("89742418") + read(0x6b286e, 4)
    code += read(0x6b2872, 2) + bytes.fromhex("dc0a")  # FMUL QWORD [RDX]
    call_at = len(code)
    code += bytes.fromhex("e800000000")
    code += bytes.fromhex("480fae4c2440 4881c448020000 c3")  # FXRSTOR64; release; RET
    helper_at = len(code)
    # Original prologue uses 32-bit EBP/ESP: relocate just frame setup for AMD64.
    code += bytes.fromhex("55 4889e5 4883ec10")
    code += read(0x86fab6, 0x21)  # FSTCW through LEAVE; RET, unchanged bytes.
    struct.pack_into("<i", code, call_at + 1, helper_at - call_at - 5)
    page = mmap.mmap(-1, len(code), prot=mmap.PROT_READ | mmap.PROT_WRITE)
    page.write(code)
    address = C.addressof(C.c_char.from_buffer(page))
    libc = C.CDLL(None)
    libc.mprotect.argtypes = [C.c_void_p, C.c_size_t, C.c_int]
    if libc.mprotect(address, mmap.PAGESIZE, mmap.PROT_READ | mmap.PROT_EXEC):
        raise OSError("Cannot mark oracle page RX")
    fn = C.CFUNCTYPE(C.c_int32, C.c_int32, C.c_int32, C.POINTER(C.c_double), C.c_uint16)(address)
    return page, fn, code.hex()


def integer_boundary_vectors():
    # Decimal Taylor + continued fractions select signed-DWORD rational slopes
    # much closer to integer FPATAN*652 cut points than a radius-only sweep.
    # These are INPUTS ONLY, never expected values or a software FPATAN port.
    limit = 2147483647
    with localcontext() as context:
        context.prec = 90
        for k in range(-2048, 2049):
            if k == 0:
                continue
            angle = Decimal(k) / 652
            square = angle * angle
            sine = term_s = angle
            cosine = term_c = Decimal(1)
            for n in range(1, 120):
                term_s *= -square / ((2*n) * (2*n+1))
                term_c *= -square / ((2*n-1) * (2*n))
                sine += term_s
                cosine += term_c
                if abs(term_s) < Decimal("1e-85") and abs(term_c) < Decimal("1e-85"):
                    break
            slope = abs(sine / cosine)
            p0, p1, q0, q1 = 0, 1, 1, 0
            convergents = []
            for _ in range(128):
                coefficient = int(slope)
                p, q = coefficient*p1+p0, coefficient*q1+q0
                if p > limit or q > limit:
                    cap = min((limit-p0)//p1 if p1 else limit,
                              (limit-q0)//q1 if q1 else limit)
                    convergents.append((cap*p1+p0, cap*q1+q0))
                    break
                convergents.append((p, q))
                remainder = slope - coefficient
                if not remainder:
                    break
                p0, p1, q0, q1 = p1, p, q1, q
                slope = 1 / remainder
            for p, q in convergents[-3:]:
                z, x = (-p if sine < 0 else p), (-q if cosine < 0 else q)
                for dz, dx in [(0, 0), (-1, 0), (1, 0), (0, -1), (0, 1)]:
                    if -2147483648 <= z+dz <= limit and -2147483648 <= x+dx <= limit:
                        yield z+dz, x+dx


def corpus():
    values = [-2147483648, -2147483647, -1000000, -1, 0, 1, 1000000, 2147483646, 2147483647]
    vectors = {(z, x) for z in values for x in values}
    vectors.update(integer_boundary_vectors())
    # Dense each-quadrant sweeps plus near-integer scaled angle boundaries.
    # libm here selects INPUTS only. It never supplies expected OUTPUTS.
    for i in range(16384):
        a = (i - 8192) * math.pi / 8192
        vectors.add((round(math.sin(a) * 2147483647), round(math.cos(a) * 2147483647)))
    for k in range(-2048, 2049):
        a = k / 652
        z, x = round(math.sin(a) * 2147483647), round(math.cos(a) * 2147483647)
        for dz, dx in [(0, 0), (-1, 0), (1, 0), (0, -1), (0, 1)]:
            if -2147483648 <= z + dz <= 2147483647 and -2147483648 <= x + dx <= 2147483647:
                vectors.add((z + dz, x + dx))
    rng = random.Random(0x6b25f0)
    for _ in range(4096):
        vectors.add((rng.randrange(-2**31, 2**31), rng.randrange(-2**31, 2**31)))
    return sorted(vectors)


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--output", required=True, type=Path)
    p.add_argument("--build", action="store_true")
    args = p.parse_args()
    if platform.system() != "Linux" or platform.machine() != "x86_64":
        raise SystemExit("Only native Linux x86_64 is admitted; no managed/libm fallback.")
    args.output.mkdir(parents=True, exist_ok=True)
    pe = (ROOT / "OGData/Game.exe").read_bytes()
    require(hashlib.sha256(pe).hexdigest() == SHA, 'Original PE SHA mismatch')
    read = pe_reader(pe)
    scales = {va: C.c_double(struct.unpack("<d", read(va, 8))[0]) for va in [0x93f270, 0x93f280]}
    require([s.value for s in scales.values()] == [-652.0, 652.0], 'Verification failed: [s.value for s in scales.values()] == [-652.0, 652.0]')
    library = args.output / "libopentpi_flyingride_angle.so"
    command = ["cc", "-std=c11", "-O2", "-Wall", "-Wextra", "-Werror", "-fPIC", "-shared", "-o", str(library), str(ROOT / "tools/native/flyingride_angle.c")]
    if args.build:
        subprocess.run(command, check=True)
    native = C.CDLL(str(library))
    native.flyingride_angle_abi.restype = C.c_uint32
    require(native.flyingride_angle_abi() == 1, 'Verification failed: native.flyingride_angle_abi() == 1')
    calc = native.flyingride_angle
    calc.argtypes = [C.c_int32, C.c_int32, C.c_uint32, C.c_uint16, C.POINTER(C.c_int32)]
    calc.restype = C.c_int
    probe = native.flyingride_angle_restore_probe
    disassembly = subprocess.run(["objdump", "-d", "-Mintel", "--disassemble=flyingride_angle", str(library)], check=True, capture_output=True, text=True).stdout
    (args.output / "native-angle-assembly.txt").write_text(disassembly)
    require("fxsave64" in disassembly and "fxrstor64" in disassembly, 'AMD64 must preserve 64-bit x87 pointers, not rely on legacy FNSAVE format')
    probe.argtypes = [C.c_uint16]
    probe.restype = C.c_int
    page, original, thunk_hex = original_thunk(read)
    vectors = corpus()
    rows = []
    cws = [0x007f | pc | rc for pc in [0x200, 0x300] for rc in [0, 0x400, 0x800, 0xc00]]
    for cw in cws:
        require(probe(cw) == 1, f'FPU restore failed: {cw:#x}')
        for z, x in vectors:
            for va, scale in scales.items():
                expected = original(z, x, C.byref(scale), cw)
                result = C.c_int32()
                require(calc(z, x, va, cw, C.byref(result)) == 0, 'Verification failed: calc(z, x, va, cw, C.byref(result)) == 0')
                require(result.value == expected, (z, x, va, cw, result.value, expected))
                rows.append([z, x, va, cw, expected])
    invalid = 0
    for cw in range(65536):
        if cw not in cws:
            result = C.c_int32(123)
            require(calc(1, 1, 0x93f280, cw, C.byref(result)) != 0 and result.value == 123, 'Verification failed: calc(1, 1, 0x93f280, cw, C.byref(result)) != 0 and result.value == 123')
            invalid += 1
    result = C.c_int32(123)
    require(calc(1, 1, 0, 0x37f, C.byref(result)) != 0 and result.value == 123, 'Verification failed: calc(1, 1, 0, 0x37f, C.byref(result)) != 0 and result.value == 123')
    require(calc(1, 1, 0x93f280, 0x37f, None) != 0, 'Verification failed: calc(1, 1, 0x93f280, 0x37f, None) != 0')
    capture = {"pe_sha256": SHA, "thunk_hex": thunk_hex, "columns": ["z", "x", "scaleAddress", "controlWord", "expected"], "cases": rows}
    (args.output / "angle-capture.json").write_text(json.dumps(capture, separators=(",", ":")) + "\n")
    summary = {"vectors": len(vectors), "comparisons": len(rows), "control_words": cws, "fpu_restore_probes": len(cws), "rejected_control_words": invalid, "pe_sha256": SHA, "native_source_sha256": hashlib.sha256((ROOT / "tools/native/flyingride_angle.c").read_bytes()).hexdigest(), "oracle_source_sha256": hashlib.sha256(Path(__file__).read_bytes()).hexdigest(), "library_sha256": hashlib.sha256(library.read_bytes()).hexdigest(), "build_command": command, "platform": platform.platform(), "processor": Path("/proc/cpuinfo").read_text().split("model name\t: ")[-1].splitlines()[0]}
    (args.output / "summary.json").write_text(json.dumps(summary, indent=2) + "\n")
    print(json.dumps(summary, indent=2))
    # Keep the RX mapping alive until after the last function invocation.
    del original
    page.close()


if __name__ == "__main__":
    main()
